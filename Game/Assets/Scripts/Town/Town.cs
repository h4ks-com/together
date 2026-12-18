using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>
    /// The island, standing: its ground, the sea round it, its buildings and everything along its streets. Worked out on
    /// another thread while the game starts, then put up a little each frame. What is near is whole (real things to sit
    /// on, mouldings, lamps that light the street), what is further is plainer, and what is furthest is its shape with its
    /// windows drawn on.
    /// </summary>
    public partial class Town : MonoBehaviour, Water.IBody
    {
        public static Town One { get; private set; }
        public static bool Ready { get; private set; }
        public static event Action Changed;
        public static bool Off => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-notown") >= 0;
        public TownPlan Plan { get; private set; }
        public TownLand Land { get; private set; }
        public const float Swell = 0.11f;
        /// <summary>It is being looked at as a map, from straight above: no haze.</summary>
        public static bool Map;

        public static void Ensure()
        {
            if (One != null || Off) return;
            var go = new GameObject("Town"); DontDestroyOnLoad(go); One = go.AddComponent<Town>();
        }
        public static bool Blind => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

        Material _town, _dress, _ground, _quay, _sea; PlanDoc.Rect4 _hole; Transform _groundRoot, _bodies;
        readonly Dictionary<(int, int), GameObject> _tiles = new Dictionary<(int, int), GameObject>();
        class House { public TownPlan.Building b; public GameObject go; public BoxCollider box; public MeshFilter mf; public MeshRenderer mr; public Mesh mid, near; public bool midAsked, nearAsked, hidden; public Vector3 at; public float seen; public Mesh[] lod; public bool[] ask; public List<Spot> spots; public GameObject extras; public MeshFilter shade; }
        readonly Dictionary<string, House> _houses = new Dictionary<string, House>(); List<House> _list = new List<House>();
        readonly Dictionary<(int, int), GameObject> _far = new Dictionary<(int, int), GameObject>();
        const float FarTile = 256f;
        public static float NearAt = 130f, MidAt = 560f, ShadowAt = 230f;      // (high things throw long shadows: from further off than they are cast on)

        /// <summary>Where the street's own lawn is: next to it the island's grass is that very grass (TownGround.shader).</summary>
        void HomeLand() => Shader.SetGlobalVector("_TgHomeLand", new Vector4(_hole.x0, _hole.y0, _hole.x1, _hole.y1));
        static PlanDoc.Rect4 StreetGround() => StreetBuilder.LastLand != null ? StreetBuilder.LastLand.ext : new PlanDoc.Rect4(-72, -96, 120, 72);
        static Matrix4x4 Where(TownPlan.Building b) { var o = b.Out; return Matrix4x4.TRS(PlanDoc.World(b.x, b.y, b.z), Quaternion.LookRotation(new Vector3(-o.x, 0, -o.y)), Vector3.one); }
        static (int, int) FarOf(TownPlan.Building b) => (Mathf.FloorToInt(b.x / FarTile), Mathf.FloorToInt(b.y / FarTile));

        // ------------------------------------------------------------------ putting it up

        /// <summary>How far putting it up has got (0 to 1), and what it is doing, in words (UI/LoadingScreen.cs shows both).</summary>
        public static float Progress { get; private set; }
        public static string Doing { get; private set; } = "Planning the island";
        /// <summary>How long a frame may go on putting it up: much longer while nobody can see the world (the start menu or
        /// the loading screen is over it), so it stands sooner; a few milliseconds once people are walking about in it.</summary>
        static float SliceMs => Together.UI.LoadingScreen.Covered ? 45f : Together.UI.LoadingScreen.WorldHidden ? 20f : 6f;      // (the start menu still wants to move smoothly)
        static readonly System.Diagnostics.Stopwatch _slice = new System.Diagnostics.Stopwatch();
        /// <summary>This frame's share is used up (then yield, and _slice starts again).</summary>
        static bool Spent => _slice.Elapsed.TotalMilliseconds >= SliceMs;
        void Step(string doing, float from, float to, int i, int n) { Doing = doing; Progress = Mathf.Lerp(from, to, n > 0 ? Mathf.Clamp01(i / (float)n) : 1f); }

        Task<(TownPlan, TownLand)> _think; System.Diagnostics.Stopwatch _clock;
        /// <summary>The island is thought out on a thread from the moment there is a town at all (before the first frame is over).</summary>
        void Awake()
        {
            Together.UI.StartupClock.Mark("the island is begun"); _clock = System.Diagnostics.Stopwatch.StartNew();
            TownEdits.Path(); TownKit.Colours();
            _think = Task.Run(() => { var p = TownPlan.Make(); TownEdits.Apply(p); var l = new TownLand(p); l.Walks(); return (p, l); });
        }

        IEnumerator Start()
        {
            var clock = _clock; var took = new System.Text.StringBuilder(); long last = 0;
            void Took(string what) { took.Append($"{what} {clock.ElapsedMilliseconds - last} ms, "); last = clock.ElapsedMilliseconds; }
            Step("Planning the island", 0, 0.08f, 0, 1);
            var think = _think;
            while (!think.IsCompleted) { Progress = Mathf.Min(0.08f, Progress + Time.unscaledDeltaTime * 0.025f); yield return null; }
            if (think.IsFaulted) { Debug.LogError("[Town] couldn't be thought out: " + think.Exception.InnerException); Doing = null; Progress = 1; yield break; }
            (Plan, Land) = think.Result; long thought = clock.ElapsedMilliseconds; Took("thinking");
            // the steps and landings inside the canal houses and churches, worked out alongside everything below
            var steps = new Dictionary<string, List<Spot>>(); var walk = Task.Run(() => { var got = new List<Spot>[Plan.buildings.Count]; var list = Plan.buildings.ToArray(); Parallel.For(0, list.Length, i => { if (Built(list[i])) got[i] = StepsOf(list[i]); }); for (int i = 0; i < list.Length; i++) if (got[i] != null) steps[list[i].id] = got[i]; });
            while (Street.Root == null) yield return null; Took("waiting for the street");
            _slice.Restart();
            if (!Blind)
            {
                Materials(); yield return null; _slice.Restart(); var ids = TownKit.Ids().ToList();
                for (int i = 0; i < ids.Count; i++) { TownKit.Read(ids[i]); Step("Getting the town's shapes ready", 0.08f, 0.12f, i, ids.Count); if (Spent) { yield return null; _slice.Restart(); } }
            }
            Took("shapes");
            _groundRoot = new GameObject("Ground").transform; _groundRoot.SetParent(transform, false); _bodies = new GameObject("Buildings").transform; _bodies.SetParent(transform, false);
            _hole = StreetGround(); HomeLand();
            yield return LayGround(null); Took("ground");
            foreach (var b in Plan.buildings) Stand(b);
            Step($"Building the island: 0 of {_list.Count:N0} houses", 0.4f, 0.4f, 0, 1);
            while (!walk.IsCompleted) yield return null; Took("steps and stairs"); _slice.Restart();
            for (int i = 0; i < _list.Count; i++) { Solid(_list[i], steps.TryGetValue(_list[i].b.id, out var st) ? st : null); if (Spent || i == _list.Count - 1) { Step($"Building the island: {i + 1:N0} of {_list.Count:N0} houses", 0.4f, 0.62f, i + 1, _list.Count); yield return null; _slice.Restart(); } }
            Took("houses");
            if (!Blind)
            {
                // every tile's far-off shapes thought out side by side, each put up as soon as it is ready
                var jobs = Plan.buildings.GroupBy(FarOf).Select(g => { var l = g.ToList(); return (k: g.Key, job: Task.Run(() => FarMesh(l))); }).ToList(); int all = jobs.Count;
                while (jobs.Count > 0)
                {
                    for (int i = jobs.Count - 1; i >= 0 && !Spent; i--) if (jobs[i].job.IsCompleted) { SetFar(jobs[i].k, jobs[i].job.Result.body, jobs[i].job.Result.dress); jobs.RemoveAt(i); }
                    Step($"Building the island: the far-off streets, {all - jobs.Count} of {all}", 0.62f, 0.9f, all - jobs.Count, all);
                    if (jobs.Count > 0) { yield return null; _slice.Restart(); }
                }
                Sea();
            }
            Deep(); Took("far-off streets");
            Step("Putting out the trees, lamps and benches", 0.9f, 0.97f, 0, 1); yield return null;
            things = gameObject.AddComponent<TownThings>(); things.Begin(this, _town); Took("trees, lamps and benches");
            Water.Bodies.Add(this); Street.Changed += StreetMoved; Ready = true; TownEdits.Ready(); ClearHills();
            Shader.SetGlobalFloat("_TgIsland", 1);
            gameObject.AddComponent<TownRounds>().Begin(this);
            Debug.Log($"[Town] the island stands: {Plan.buildings.Count} buildings, {Plan.props.Count} things; thought out in {thought} ms, up after {clock.ElapsedMilliseconds} ms ({took}while {(Together.UI.LoadingScreen.WorldHidden ? "hidden" : "in view")}), {Time.realtimeSinceStartup:0.0} s after the game started");
            Changed?.Invoke();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-loading") >= 0) Task.Run(() => StepsCheck(steps));      // (off to the side: the loading itself is being timed)
            Step("Painting the far-off trees and lamps", 0.97f, 1f, 0, 1);
            while (things != null && !things.Baked) yield return null;
            Progress = 1; Doing = null; Together.UI.StartupClock.Mark("the island stands, far-off pictures and all");
        }
        public TownThings things;

        /// <summary>For checking: the steps worked out the quick way (nothing made, Mason.dry) are the very ones the whole house has.</summary>
        void StepsCheck(Dictionary<string, List<Spot>> quick)
        {
            int n = 0, same = 0, spots = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); string first = null;
            foreach (var b in Plan.buildings.Where(Built).Take(80))
            {
                n++; var full = BuildOne(b, b.style == TownPlan.Style.church ? 1 : 2, null, new Mason(), true); quick.TryGetValue(b.id, out var q); q ??= new List<Spot>();
                bool ok = q.Count == full.Count; for (int i = 0; ok && i < q.Count; i++) ok = q[i].what == full[i].what && (q[i].at - full[i].at).sqrMagnitude < 1e-8f && (q[i].size - full[i].size).sqrMagnitude < 1e-8f && q[i].text == full[i].text;
                if (ok) same++; else first ??= $"{b.id}: {q.Count} quick, {full.Count} whole"; spots += full.Count;
            }
            Debug.Log($"[Town] steps the quick way: {(same == n ? "the same" : "NOT THE SAME")} as the whole house's for {same} of {n} houses ({spots} spots{(first != null ? "; first unlike: " + first : "")}; the whole way took {sw.ElapsedMilliseconds} ms for these)");
        }

        void Materials()
        {
            _town = Instanced("Shaders/TownInstanced", "Shaders/Town"); HouseMaterials();
            _dress = new Material(_town) { name = "far-off dress" }; _dress.EnableKeyword("TG_DRESS");
            var sh = Resources.Load<Shader>("Shaders/TownGround"); _ground = new Material(sh);
            var t = new Texture2D(TownLand.MW, TownLand.MH, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "where the paving is" };
            t.SetPixels32(Land.map); t.Apply(false, false); _ctl = t;
            _ground.SetTexture("_Ctl", t); _ground.SetTexture("_Flag", StreetBuilder.Flagstones.GetTexture("_CoverMap")); _ground.SetTexture("_Cob", StreetBuilder.Cobbles.GetTexture("_CoverMap"));
            _ground.SetVector("_Area", new Vector4(TownPlan.X0, TownPlan.Y0, TownPlan.X1, TownPlan.Y1));
            _quay = new Material(_ground); _quay.SetFloat("_Wall", 1);
            _sea = Water.Make(new Color(0.42f, 0.80f, 0.80f), new Color(0.08f, 0.36f, 0.50f), 5.5f, 0.5f); _sea.SetFloat("_Wave", Swell); _sea.SetFloat("_Foam", 0.22f); _sea.SetFloat("_Net", 0.45f); _sea.SetFloat("_Max", 0.94f);
        }
        Texture2D _ctl;
        /// <summary>A material for things drawn many at once (Graphics.RenderMeshInstanced), made from a saved one: a build keeps a
        /// shader's many-at-once version only when a saved material asks for it, and these are otherwise only made in play (so
        /// until 2026-12-18 nothing of the town's beyond 42 m was drawn at all).</summary>
        public static Material Instanced(string saved, string shader)
        {
            var m = Resources.Load<Material>(saved); if (m == null) Debug.LogWarning("[Town] no saved material " + saved + ": far-off things may not show");
            return m != null ? new Material(m) { enableInstancing = true } : new Material(Resources.Load<Shader>(shader)) { enableInstancing = true };
        }
        public void Repaint() { if (_ctl == null) return; _ctl.SetPixels32(Land.map); _ctl.Apply(false, false); }

        IEnumerator LayGround(HashSet<(int, int)> only)
        {
            var hole = _hole;
            if (only == null)
            {      // the whole island: every tile thought out side by side, each put up as soon as it is ready
                var jobs = new List<(int x, int y, Task<TownLand.Piece> job)>(); for (int ty = 0; ty < Land.TY; ty++) for (int tx = 0; tx < Land.TX; tx++) { int x = tx, y = ty; jobs.Add((x, y, Task.Run(() => Land.Mesh(x, y, hole)))); }
                int all = jobs.Count; _slice.Restart();
                while (jobs.Count > 0)
                {
                    for (int i = 0; i < jobs.Count && !Spent; i++) if (jobs[i].job.IsCompleted) { var j = jobs[i]; jobs.RemoveAt(i--); Tile(j.x, j.y, j.job.Result); }
                    Step("Laying the island's land", 0.12f, 0.36f, all - jobs.Count, all);
                    if (jobs.Count > 0) { yield return null; _slice.Restart(); }
                }
                yield break;
            }
            for (int ty = 0; ty < Land.TY; ty++) for (int tx = 0; tx < Land.TX; tx++) if (only.Contains((tx, ty))) Tile(tx, ty, Land.Mesh(tx, ty, hole));
        }

        /// <summary>One tile of ground put up (in place of what stood there).</summary>
        void Tile(int x, int y, TownLand.Piece p)
        {
            if (_tiles.TryGetValue((x, y), out var old)) { if (old != null) Destroy(old); _tiles.Remove((x, y)); }
            if (p.deep && p.wt.Length == 0) return;
            var go = new GameObject($"Land {x} {y}") { isStatic = false }; go.transform.SetParent(_groundRoot, false); _tiles[(x, y)] = go;
            void Part(GameObject on, Vector3[] v, Vector3[] n, int[] t, Material m) { if (t.Length == 0) return; var me = new Mesh { name = on.name, vertices = v, normals = n, triangles = t }; me.RecalculateBounds(); on.AddComponent<MeshFilter>().sharedMesh = me; if (m != null) { var r = on.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; } on.AddComponent<MeshCollider>().sharedMesh = me; }
            Part(go, p.v, p.n, p.t, _ground); var q = new GameObject("Quay"); q.transform.SetParent(go.transform, false); Part(q, p.wv, p.wn, p.wt, _quay);
        }

        /// <summary>A tile's far-off shapes: every kit building's plain shape, and its dress (TownKit.Far.cs).</summary>
        (TownMesh body, TownMesh dress) FarMesh(List<TownPlan.Building> bs)
        {
            var m = new TownMesh(); var d = new TownMesh { d = new List<Vector4>() };
            foreach (var b in bs) if (!Built(b)) { var at = Where(b); TownKit.Body(m, b, at); TownKit.Dress(d, b, at, Hidden(b)); }
            d.Pack(); return (m, d);
        }
        void SetFar((int, int) k, TownMesh m, TownMesh dress)
        {
            if (!_far.TryGetValue(k, out var go))
            {
                go = new GameObject($"Far {k}"); go.transform.SetParent(_bodies, false); go.AddComponent<MeshFilter>(); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _town; r.shadowCastingMode = ShadowCastingMode.Off; _far[k] = go;
                var dg = new GameObject("Dress"); dg.transform.SetParent(go.transform, false); dg.AddComponent<MeshFilter>(); var dr = dg.AddComponent<MeshRenderer>(); dr.sharedMaterial = _dress; dr.shadowCastingMode = ShadowCastingMode.Off;
            }
            var mf = go.GetComponent<MeshFilter>(); if (mf.sharedMesh != null) Destroy(mf.sharedMesh); mf.sharedMesh = m.Make("far");
            var df = go.transform.GetChild(0).GetComponent<MeshFilter>(); if (df.sharedMesh != null) Destroy(df.sharedMesh); var dm = dress.Make("far dress"); dm.UploadMeshData(true); df.sharedMesh = dm;
        }

        House Stand(TownPlan.Building b)
        {
            var h = new House { b = b, at = PlanDoc.World(b.x, b.y, b.z) }; _houses[b.id] = h; _list.Add(h); return h;
        }
        void Solid(House h, List<Spot> steps = null)
        {
            var b = h.b; var go = new GameObject("Building " + b.id); go.transform.SetParent(_bodies, false); var m = Where(b); go.transform.SetPositionAndRotation(m.GetPosition(), m.rotation); h.go = go;
            h.box = go.AddComponent<BoxCollider>(); float top = TownKit.RoofHigh(b); h.box.center = new Vector3(0, top / 2 - 2, 0); h.box.size = new Vector3(b.W, top + 4, b.D); go.AddComponent<TownHouse>().b = b; bool built = Built(b); if (built) { steps ??= StepsOf(b); Solids(go, steps); } bool kirk = b.style == TownPlan.Style.church; if (kirk) { h.box.center = new Vector3(0, b.Height / 2 - 6, Church.TowerAt(b)); h.box.size = new Vector3(3.6f, b.Height - 8, 3.6f); }
            if (Blind) return;
            h.mf = go.AddComponent<MeshFilter>(); h.mr = go.AddComponent<MeshRenderer>(); h.mr.sharedMaterial = built ? _house : _town; h.mr.shadowCastingMode = ShadowCastingMode.Off; h.mr.enabled = false; if (built) { h.lod = new Mesh[4]; h.ask = new bool[4]; } if (kirk) go.AddComponent<ChurchBells>().Begin(steps, _house);
        }

        // ------------------------------------------------------------------ the sea

        void Sea()
        {
            // sixteen metre squares wherever there is ground under the water, and big ones beyond
            const int S = 4; var v = new List<Vector3>(); var t = new List<int>(); var ids = new Dictionary<(int, int), int>(); int cx = Land.nx / S, cy = Land.ny / S;
            int At(int i, int j) { if (!ids.TryGetValue((i, j), out int k)) { ids[(i, j)] = k = v.Count; v.Add(PlanDoc.World(TownPlan.X0 + i * S * TownLand.C, TownPlan.Y0 + j * S * TownLand.C, TownPlan.Sea)); } return k; }
            for (int j = 0; j < cy; j++) for (int i = 0; i < cx; i++)
            {
                float x = TownPlan.X0 + (i + 0.5f) * 16, y = TownPlan.Y0 + (j + 0.5f) * 16; if (x > _hole.x0 - 8 && x < _hole.x1 + 8 && y > _hole.y0 - 8 && y < _hole.y1 + 8) continue;
                bool wet = false; for (int b = 0; b <= S && !wet; b++) for (int a = 0; a <= S && !wet; a++) { int gi = i * S + a, gj = j * S + b; wet = Land.z[gj * (Land.nx + 1) + gi] < TownPlan.Sea + 0.2f || (a < S && b < S && Land.cut[gj * Land.nx + gi]); }
                if (!wet) continue;
                int p = At(i, j), q = At(i + 1, j), r = At(i + 1, j + 1), s = At(i, j + 1); t.AddRange(new[] { p, r, q, p, s, r });
            }
            Surface("Sea", v, t);
            v = new List<Vector3>(); t = new List<int>(); float[] xs = { -9000, -5000, -3000, TownPlan.X0, -1200, -600, 0, TownPlan.X1, 2000, 4500, 8000 }, ys = { -8000, -4500, -2000, TownPlan.Y0, 200, 1050, 1900, TownPlan.Y1, 4200, 7000, 10000 };
            for (int i = 0; i + 1 < xs.Length; i++) for (int j = 0; j + 1 < ys.Length; j++)
            {
                if (xs[i] >= TownPlan.X0 && xs[i + 1] <= TownPlan.X1 && ys[j] >= TownPlan.Y0 && ys[j + 1] <= TownPlan.Y1) continue;
                int k = v.Count; foreach (var (a, b) in new[] { (i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1) }) v.Add(PlanDoc.World(xs[a], ys[b], TownPlan.Sea)); t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            Surface("Open sea", v, t);
            // what shows under clear water that has no drawn ground below it: the dark bottom, far down
            var bed = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(bed.GetComponent<Collider>()); bed.name = "Deep"; bed.transform.SetParent(transform, false); bed.transform.SetPositionAndRotation(PlanDoc.World(-600, 1050, TownPlan.Sea - 6.3f), Quaternion.Euler(90, 0, 0)); bed.transform.localScale = new Vector3(18000, 18000, 1); bed.GetComponent<Renderer>().sharedMaterial = _ground; bed.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            bed.SetActive(false);      // (the water hides everything that far down by itself)
        }
        void Surface(string name, List<Vector3> v, List<int> t)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); var b = m.bounds; b.Expand(2); m.bounds = b;
            go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _sea; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
        // the bottom far out, where no ground was laid
        void Deep()
        {
            foreach (var (x0, y0, x1, y1) in new[] { (-9000f, -8000f, TownPlan.X0, 10000f), (TownPlan.X1, -8000f, 8000f, 10000f), (TownPlan.X0, -8000f, TownPlan.X1, TownPlan.Y0), (TownPlan.X0, TownPlan.Y1, TownPlan.X1, 10000f) })
            { var go = new GameObject("Sea bed"); go.transform.SetParent(transform, false); go.transform.position = PlanDoc.World((x0 + x1) / 2, (y0 + y1) / 2, TownPlan.Sea - 6.7f); go.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, 1, y1 - y0); }
        }

        public Color Tint => new Color(0.16f, 0.50f, 0.58f);
        public Color Glow => Color.black;
        bool Water.IBody.At(Vector3 p, out float surface, out float bed)
        {
            surface = bed = 0; var m = PlanDoc.Plan(p);
            if (m.x > _hole.x0 && m.x < _hole.x1 && m.y > _hole.y0 && m.y < _hole.y1) return false;
            bed = Land.At(m); if (bed > TownPlan.Sea - 0.02f) return false;
            surface = TownPlan.Sea + Water.Swell(p, Swell); return surface > bed;
        }

        // ------------------------------------------------------------------ the street's own ground moved

        static void ClearHills() { if (Street.Root == null) return; var h = Street.Root.transform.Find("Hills"); if (h != null) Destroy(h.gameObject); }
        void StreetMoved()
        {
            ClearHills(); var now = StreetGround(); if (now.x0 == _hole.x0 && now.x1 == _hole.x1 && now.y0 == _hole.y0 && now.y1 == _hole.y1) return;
            var was = _hole; _hole = now; HomeLand(); var only = new HashSet<(int, int)>(); float T = TownLand.Tile * TownLand.C;
            foreach (var r in new[] { was, now }) for (float x = r.x0 - 1; x <= r.x1 + T; x += T) for (float y = r.y0 - 1; y <= r.y1 + T; y += T) only.Add((Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(x, r.x1) - TownPlan.X0) / T), 0, Land.TX - 1), Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(y, r.y1) - TownPlan.Y0) / T), 0, Land.TY - 1)));
            var e = LayGround(only); while (e.MoveNext()) { }
        }

        // ------------------------------------------------------------------ near and far

        float _next; int _making; readonly Queue<(House h, bool near, TownMesh m)> _done = new Queue<(House, bool, TownMesh)>(); readonly object _gate = new object();
        void Update()
        {
            if (!Ready || Blind) return;
            var eye = Together.Fly.Drone.Eye; Air(eye);
            if (Time.unscaledTime > _next)
            {
                _next = Time.unscaledTime + 0.2f;
                foreach (var h in _list)
                {
                    float d = Distance(h, eye); if (h.lod != null) { House4(h, d); continue; } bool near = d < NearAt, mid = d < MidAt, soon = d < MidAt + 60;      // (soon: made ahead, so the far dress hands over without a bare moment)
                    if (soon) h.seen = Time.unscaledTime;
                    if (near && h.near == null && !h.nearAsked && _making < (d < 60 ? 14 : 8)) Ask(h, true);
                    if (soon && h.mid == null && !h.midAsked && _making < 24) Ask(h, false);
                    var want = near && h.near != null ? h.near : mid ? h.mid : null; if (want == null && near) want = h.near;
                    if (h.mf != null && h.mf.sharedMesh != want) h.mf.sharedMesh = want; if (h.mr != null) { if (h.mr.enabled != (want != null)) h.mr.enabled = want != null; var sh = d < ShadowAt ? ShadowCastingMode.On : ShadowCastingMode.Off; if (h.mr.shadowCastingMode != sh) h.mr.shadowCastingMode = sh; }
                    if (d > NearAt + 30 && h.near != null) { Destroy(h.near); h.near = null; }
                    if (h.mid != null && Time.unscaledTime - h.seen > 25) { Destroy(h.mid); h.mid = null; }
                }
            }
            float t0 = Time.realtimeSinceStartup; TakeHouses(t0 + 0.003f); t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.002f)
            {
                (House h, bool near, TownMesh m) j; lock (_gate) { if (_done.Count == 0) break; j = _done.Dequeue(); }
                _making--; if (j.near) j.h.nearAsked = false; else j.h.midAsked = false;
                if (j.m == null || j.h.go == null) continue; var me = j.m.Make("walls"); me.UploadMeshData(true);
                if (j.near) { if (j.h.near != null) Destroy(j.h.near); j.h.near = me; } else { if (j.h.mid != null) Destroy(j.h.mid); j.h.mid = me; } _next = 0;
            }
        }
        /// <summary>How far up each side (front, left as you face it, back, right) a joined neighbour hides it.</summary>
        float[] Hidden(TownPlan.Building b)
        {
            var hid = new float[4]; Vector2 o = b.Out, s = b.Side;
            for (int k = 0; k < 4; k++)
            {
                Vector2 v = k == 0 ? o : k == 1 ? -s : k == 2 ? -o : s, along = k % 2 == 0 ? s : o; float far = (k % 2 == 0 ? b.D : b.W) / 2 + 0.5f, len = k % 2 == 0 ? b.W : b.D, low = 1e6f;
                foreach (float t in new[] { -0.45f, -0.15f, 0.15f, 0.45f }) { var q = Plan.At(b.Centre + v * far + along * (t * len)); low = q == null || q == b ? 0 : Mathf.Min(low, q.z + q.Height - b.z); if (low <= 0) break; }
                hid[k] = low;
            }
            return hid;
        }
        static float Distance(House h, Vector3 eye) { var d = eye - h.at; float flat = Mathf.Max(0, Mathf.Sqrt(d.x * d.x + d.z * d.z) - h.b.Reach), up = Mathf.Max(0, d.y - h.b.Height); return Mathf.Sqrt(flat * flat + up * up); }
        void Ask(House h, bool near)
        {
            _making++; if (near) h.nearAsked = true; else h.midAsked = true; var b = h.b; var hid = Hidden(b);
            Task.Run(() => { TownMesh m = null; try { m = TownKit.Walls(b, near, hid); } catch (Exception e) { Debug.LogWarning("[Town] " + b.id + ": " + e.Message); } lock (_gate) _done.Enqueue((h, near, m)); });
        }

        /// <summary>For the test: how many buildings are drawn at each level, and their triangles.</summary>
        public string Shown() { int n = 0, m = 0; long t = 0; foreach (var h in _list) if (h.mf != null && h.mf.sharedMesh != null) { if (h.mf.sharedMesh == h.near || h.lod != null && (h.mf.sharedMesh == h.lod[3] || h.mf.sharedMesh == h.lod[2])) n++; else m++; t += h.mf.sharedMesh.GetIndexCount(0) / 3; } long f = 0, dt = 0, dv = 0; foreach (var g in _far.Values) { f += g.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3; var dm = g.transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh; if (dm != null) { dt += dm.GetIndexCount(0) / 3; dv += dm.vertexCount; } } return $"{n} whole, {m} plain ({t / 1000}k triangles), shapes {f / 1000}k, their dress {dt / 1000}k triangles ({dv * 36 / 1048576} MB), waiting {_making + _building}"; }

        // the air, and how many windows are lit, go with the sky of the moment
        static void Air(Vector3 eye)
        {
            Shader.SetGlobalVector("_TgTownEye", eye); Shader.SetGlobalFloat("_TgDressAt", MidAt);      // (the far dress shows only beyond where the middle walls are drawn: the same eye, the same reach)
            var sky = RenderSettings.skybox; if (sky == null || !sky.HasProperty("_Horizon")) return;
            var look = Together.World.Looks.Now;      // (the air of the look on this computer: Painted's is the horizon's colour, as always)
            float lit = sky.GetFloat("_WindowLit"); Shader.SetGlobalColor("_TgTownFar", Together.World.Looks.Far(sky.GetColor("_Horizon"), sky.GetColor("_Zenith"))); Shader.SetGlobalColor("_TgTownSky", sky.GetColor("_Zenith")); Shader.SetGlobalFloat("_TgTownHaze", Map ? 0 : 0.00033f * look.haze); Shader.SetGlobalFloat("_TgTownLit", lit * 0.75f); Shader.SetGlobalColor("_TgTownGlow", lit > 0.01f ? new Color(1.25f, 0.88f, 0.46f) : Color.black);
        }

        // ------------------------------------------------------------------ changing it

        /// <summary>One building put up, changed (same id) or taken down (null).</summary>
        public void SetBuilding(string id, TownPlan.Building b) => SetBuildings(new[] { (id, b) });
        public void SetBuildings(IEnumerable<(string id, TownPlan.Building b)> all)
        {
            var tiles = new HashSet<(int, int)>(); float T = TownLand.Tile * TownLand.C; var fars = new HashSet<(int, int)>();
            void Touch(TownPlan.Building q) { fars.Add(FarOf(q)); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) tiles.Add((Mathf.Clamp(Mathf.FloorToInt((q.x + i * (q.Reach + 8) - TownPlan.X0) / T), 0, Land.TX - 1), Mathf.Clamp(Mathf.FloorToInt((q.y + j * (q.Reach + 8) - TownPlan.Y0) / T), 0, Land.TY - 1))); }
            foreach (var (id, b) in all)
            {
            if (_houses.TryGetValue(id, out var h)) { Touch(h.b); Plan.buildings.Remove(h.b); _houses.Remove(id); _list.Remove(h); if (h.go != null) Destroy(h.go); if (h.near != null) Destroy(h.near); if (h.mid != null) Destroy(h.mid); if (h.lod != null) foreach (var q in h.lod) if (q != null) Destroy(q); }
            if (b != null) { Plan.buildings.Add(b); Land.Level(b); Touch(b); Solid(Stand(b)); }
            }
            Plan.Reindex();
            var e = LayGround(tiles); while (e.MoveNext()) { }
            if (!Blind) foreach (var f in fars) { var fm = FarMesh(Plan.buildings.Where(q => FarOf(q) == f).ToList()); SetFar(f, fm.body, fm.dress); }
            _walksAt = Time.unscaledTime + 2f; _next = 0;
        }
        public void WalksChanged() => _walksAt = Time.unscaledTime + 2f;
        Task _paving; bool _paveAgain;
        /// <summary>The paving changed: one strip more, or (null) all of it thought out again.</summary>
        public void Pave(TownPlan.Strip? one) { if (one != null && _paving == null) { Land.Lay(one.Value); Repaint(); } else if (_paving != null) _paveAgain = true; else _paving = Task.Run(() => Land.Paint()); _walksAt = Time.unscaledTime + 2f; }
        float _walksAt = -1;
        void LateUpdate() { if (_paving != null && _paving.IsCompleted) { _paving = null; if (_paveAgain) { _paveAgain = false; Pave(null); } else Repaint(); }
             if (_walksAt > 0 && Time.unscaledTime > _walksAt) { _walksAt = -1; Task.Run(() => Land.Walks()); } }
        public TownPlan.Building Building(string id) => _houses.TryGetValue(id, out var h) ? h.b : null;
        void OnDestroy() { Water.Bodies.Remove(this); Street.Changed -= StreetMoved; }
    }

    /// <summary>On a building's solid shape: which one it is.</summary>
    public class TownHouse : MonoBehaviour { public TownPlan.Building b; }
    /// <summary>On a real bench, lamp or stall of the town's.</summary>
    public class TownThing : MonoBehaviour { public TownPlan.Prop p; public string id; }
}
