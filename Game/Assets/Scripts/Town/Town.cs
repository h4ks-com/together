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

        Material _town, _dress, _ground, _quay, _sea; Transform _bodies;
        class House { public TownPlan.Building b; public GameObject go; public BoxCollider box; public MeshFilter mf; public MeshRenderer mr; public Mesh mid, near; public bool midAsked, nearAsked, hidden; public Vector3 at; public float seen; public Mesh[] lod; public bool[] ask; public List<Spot> spots; public GameObject extras; public MeshFilter shade; public bool home; public Opened.Made open; public Mesh farWalls; public Indoor indoor; public bool coming, noRooms; public float nearAt; }
        readonly Dictionary<string, House> _houses = new Dictionary<string, House>(); List<House> _list = new List<House>();
        readonly Dictionary<(int, int), GameObject> _far = new Dictionary<(int, int), GameObject>();
        const float FarTile = 256f;
        /// <summary>Ink lines round the marked panels of the plain wall pieces, their windows, shutters, doors and bands
        /// (off only for the test that measures what the marks add).</summary>
        public static bool WallMarks = true;
        public static float NearAt = 130f, MidAt = 560f, ShadowAt = 230f;      // (high things throw long shadows: from further off than they are cast on)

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
            TownEdits.Path(); Together.World.Rail.Load(); TownPlan.LoadGrown(); TownKit.Colours(); Opened.Hook(); BigLand.Load(); Ground.LoadKept(); Together.UI.StartupClock.Mark("the big land is read");
            _think = Task.Run(() => { BigLand.Warm(); var p = TownPlan.Make(); if (Together.World.Deep.There) p.props.RemoveAll(q => Together.World.Deep.Slab(-q.x, -q.y, 0.6f)); TownEdits.Apply(p); Together.World.TownLays.Make(p); var l = new TownLand(p); Together.World.SeaLines.Plan(p, l); l.Walks(); return (p, l); });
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
            _bodies = new GameObject("Buildings").transform; _bodies.SetParent(transform, false);
            // the ground: one for the island and the street together (World/Ground.cs), standing before anything on it
            Step("Laying the island's land", 0.12f, 0.36f, 0, 1);
            var lay = Ground.TakeIsland(Land, _ground, _quay, f => Step("Laying the island's land", 0.12f, 0.36f, Mathf.RoundToInt(f * 100), 100));
            while (lay.MoveNext()) { yield return lay.Current; _slice.Restart(); }
            Took("ground");
            foreach (var b in Plan.buildings) Stand(b);
            Step($"Building the island: 0 of {_list.Count:N0} houses", 0.4f, 0.4f, 0, 1);
            while (!walk.IsCompleted) yield return null; Took("steps and stairs"); _slice.Restart();
            for (int i = 0; i < _list.Count; i++) { Solid(_list[i], steps.TryGetValue(_list[i].b.id, out var st) ? st : null); if (Spent || i == _list.Count - 1) { Step($"Building the island: {i + 1:N0} of {_list.Count:N0} houses", 0.4f, 0.62f, i + 1, _list.Count); yield return null; _slice.Restart(); } }
            Took("houses");
            if (Ground.HasBig) { var calm = BigWater.Think(Land); while (!calm.IsCompleted) yield return null; if (calm.IsFaulted) Debug.LogError("[Water] " + calm.Exception.InnerException); } else Shallows();
            _slice.Restart();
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
                if (Ground.HasBig)
                {
                    Step("Letting the sea and the rivers in", 0.88f, 0.9f, 0, 1);
                    var pictures = BigWater.Pictures(_ground); while (pictures.MoveNext()) yield return pictures.Current;
                    var draw = BigWater.One.Draw(_sea); while (draw.MoveNext()) yield return draw.Current; _slice.Restart();
                }
                else Sea();
            }
            Deep(); Took("far-off streets");
            Step("Putting out the trees, lamps and benches", 0.9f, 0.97f, 0, 1); yield return null;
            things = gameObject.AddComponent<TownThings>(); things.Begin(this, _town); Took("trees, lamps and benches"); Together.World.Forest.Begin(transform); Together.World.Standing.Begin(transform); Together.World.Grass.Begin(transform); Together.World.Meadow.Begin(transform); Together.World.FarWays.Warm(); Together.World.FarOff.Begin(transform); Together.World.Gather.Begin(transform); Together.World.Crossings.Begin(transform, _town); Together.World.SeaLines.Begin(transform); Together.Ships.IslesHarbor.Begin(transform); Together.Ships.IslesThings.Begin(transform); Together.World.Weather.Begin(transform); Together.World.LandSounds.Begin(transform); Together.World.FireMountain.Begin(transform); Together.World.Shrines.Begin(transform); Together.World.DeepRoad.Begin(transform); Together.World.WaySigns.Begin(transform); Together.World.TownPaint.Begin(transform); Together.World.TownYards.Begin(transform, Blind ? null : _house); RoadSigns.Begin(this, Blind ? null : _house); Together.World.RailTrack.Begin(transform, Blind ? null : _house); Together.World.RailCross.Begin(transform); Together.World.RailStations.Begin(transform, Blind ? null : _house); Together.World.Landmarks.Begin(transform); Together.World.Finds.Begin(transform);
            Water.Bodies.Add(this); if (BigWater.One != null) Water.Bodies.Add(BigWater.One); Ready = true; TownEdits.Ready();
            Shader.SetGlobalFloat("_TgIsland", 1);
            gameObject.AddComponent<TownRounds>().Begin(this); TownSmoke.Begin(transform, Plan);
            Debug.Log($"[Town] the island stands: {Plan.buildings.Count} buildings, {Plan.props.Count} things; thought out in {thought} ms, up after {clock.ElapsedMilliseconds} ms ({took}while {(Together.UI.LoadingScreen.WorldHidden ? "hidden" : "in view")}), {Time.realtimeSinceStartup:0.0} s after the game started");
            Changed?.Invoke();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-loading") >= 0) Task.Run(() => StepsCheck(steps));      // (off to the side: the loading itself is being timed)
            Step("Painting the far-off trees and lamps", 0.97f, 1f, 0, 1);
            while (things != null && !things.Baked) yield return null;
            while (Together.World.Forest.One != null && !Together.World.Forest.One.Baked) { Step("Growing the woods", 0.98f, 1f, 0, 1); yield return null; }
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
            _sea = Water.Make(new Color(0.50f, 0.87f, 0.82f), new Color(0.05f, 0.31f, 0.52f), 5.5f, 0.5f); _sea.SetFloat("_Wave", Swell); _sea.SetFloat("_Foam", 0.22f); _sea.SetFloat("_Net", 0.45f); _sea.SetFloat("_Max", 0.94f);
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
            bool opened = b.Open && !Built(b), shore = b.style == TownPlan.Style.shore;      // (opened up: its walls, roof and doorways are solid, and its rooms: Opened.cs)
            if (!opened && !shore) { h.box = go.AddComponent<BoxCollider>(); float top = TownKit.RoofHigh(b); h.box.center = new Vector3(0, top / 2 - 2, 0); h.box.size = new Vector3(b.W, top + 4, b.D); }
            go.AddComponent<TownHouse>().b = b; bool built = Built(b); if (built && !shore) { steps ??= StepsOf(b); Solids(go, steps); } bool kirk = b.style == TownPlan.Style.church; if (kirk) { h.box.center = new Vector3(0, b.Height / 2 - 6, Church.TowerAt(b)); h.box.size = new Vector3(3.6f, b.Height - 8, 3.6f); }
            if (opened) h.open = Opened.Build(b, go, Hidden(b), _town);
            if (Blind) { if (shore) Shore(h, go); return; }
            h.mf = go.AddComponent<MeshFilter>(); h.mr = go.AddComponent<MeshRenderer>(); h.mr.sharedMaterial = built ? _house : _town; h.mr.shadowCastingMode = ShadowCastingMode.Off; h.mr.enabled = false; if (built) { h.lod = new Mesh[4]; h.ask = new bool[4]; } if (kirk) go.AddComponent<ChurchBells>().Begin(steps, _house); if (shore) Shore(h, go);
        }

        // ------------------------------------------------------------------ the sea

        /// <summary>How much of the swell reaches each corner of the sea's squares (worked out whether or not the sea is drawn: a game
        /// with no picture still has swimmers and boats on it).</summary>
        void Shallows()
        {
            // The swell dies away towards the shore, as it does in shallows: where the land comes up to the sea's height it lies
            // nearly level, and a swell of two hand's breadths there slid the water's edge metres up the land and back (her
            // "puddle that rises up and goes back down"). Each corner of the sea's squares takes the shallowest water within
            // a square of it: none of the swell at 25 cm deep or less, all of it from 2 m. What rides the water asks the same (Calm).
            const int S = 4; int cx = Land.nx / S, cy = Land.ny / S;
            _calmS = S * TownLand.C; _calmW = cx + 1; _calmH = cy + 1; _calm = new float[_calmW * _calmH];
            for (int j = 0; j <= cy; j++) for (int i = 0; i <= cx; i++)
            {
                float top = float.MinValue;
                for (int b = -S; b <= S; b++) for (int a = -S; a <= S; a++) { int gi = i * S + a, gj = j * S + b; if (gi < 0 || gj < 0 || gi > Land.nx || gj > Land.ny) continue; top = Mathf.Max(top, Land.z[gj * (Land.nx + 1) + gi]); }
                bool edge = i == 0 || j == 0 || i == cx || j == cy;      // (the open sea beyond, in big squares, has all of it)
                _calm[j * _calmW + i] = edge ? 1f : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 2f, TownPlan.Sea - top));
            }
        }

        void Sea()
        {
            // sixteen metre squares wherever there is ground under the water, and big ones beyond
            const int S = 4; var v = new List<Vector3>(); var t = new List<int>(); var ids = new Dictionary<(int, int), int>(); int cx = Land.nx / S, cy = Land.ny / S;
            var col = new List<Color>();
            int At(int i, int j) { if (!ids.TryGetValue((i, j), out int k)) { ids[(i, j)] = k = v.Count; v.Add(PlanDoc.World(TownPlan.X0 + i * S * TownLand.C, TownPlan.Y0 + j * S * TownLand.C, TownPlan.Sea)); float f = _calm[j * _calmW + i]; col.Add(new Color(f, f, f, 1)); } return k; }
            for (int j = 0; j < cy; j++) for (int i = 0; i < cx; i++)
            {
                bool wet = false; for (int b = 0; b <= S && !wet; b++) for (int a = 0; a <= S && !wet; a++) { int gi = i * S + a, gj = j * S + b; wet = Land.z[gj * (Land.nx + 1) + gi] < TownPlan.Sea + 0.2f || (a < S && b < S && Land.cut[gj * Land.nx + gi]); }
                if (!wet) continue;
                int p = At(i, j), q = At(i + 1, j), r = At(i + 1, j + 1), s = At(i, j + 1); t.AddRange(new[] { p, r, q, p, s, r });
            }
            Surface("Sea", v, t, col);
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
        float[] _calm; int _calmW, _calmH; float _calmS;
        /// <summary>How much of the swell reaches this spot of the map (0 by the shore to 1 in open water): the same as is drawn.</summary>
        public float Calm(Vector2 map)
        {
            if (BigWater.One != null) return BigWater.One.Calm(-map.x, -map.y);
            if (_calm == null) return 1f; float x = (map.x - TownPlan.X0) / _calmS, y = (map.y - TownPlan.Y0) / _calmS;
            if (x < 0 || y < 0 || x >= _calmW - 1 || y >= _calmH - 1) return 1f;
            int i = (int)x, j = (int)y; float fx = x - i, fy = y - j;
            float a = _calm[j * _calmW + i], b = _calm[j * _calmW + i + 1], c = _calm[(j + 1) * _calmW + i + 1], d = _calm[(j + 1) * _calmW + i];
            // (as the square is drawn: two triangles, split from its first corner to the one across)
            return fx >= fy ? a + (b - a) * fx + (c - b) * fy : a + (c - d) * fx + (d - a) * fy;
        }
        void Surface(string name, List<Vector3> v, List<int> t, List<Color> col = null)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0); if (col != null) m.SetColors(col); m.RecalculateBounds(); var b = m.bounds; b.Expand(2); m.bounds = b;
            go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _sea; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
        // the bottom far out, where no ground was laid
        void Deep()
        {
            if (Ground.HasBig)
            {
                // (inside the big land's square its own ground is the bottom of the sea: only what lies beyond it, as deep as its edge)
                float a0 = BigLand.X0, a1 = a0 + BigLand.Size, b0 = BigLand.Z0, b1 = b0 + BigLand.Size; const float R = 16000f, Y = -47.5f;
                foreach (var (x0, z0, x1, z1) in new[] { (a0 - R, b0 - R, a0, b1 + R), (a1, b0 - R, a1 + R, b1 + R), (a0, b0 - R, a1, b0), (a0, b1, a1, b1 + R) })
                { var go = new GameObject("Sea bed"); go.transform.SetParent(transform, false); go.transform.position = new Vector3((x0 + x1) / 2, Y - 0.5f, (z0 + z1) / 2); go.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, 1, z1 - z0); }
                return;
            }
            foreach (var (x0, y0, x1, y1) in new[] { (-9000f, -8000f, TownPlan.X0, 10000f), (TownPlan.X1, -8000f, 8000f, 10000f), (TownPlan.X0, -8000f, TownPlan.X1, TownPlan.Y0), (TownPlan.X0, TownPlan.Y1, TownPlan.X1, 10000f) })
            { var go = new GameObject("Sea bed"); go.transform.SetParent(transform, false); go.transform.position = PlanDoc.World((x0 + x1) / 2, (y0 + y1) / 2, TownPlan.Sea - 6.7f); go.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, 1, y1 - y0); }
        }

        public Color Tint => new Color(0.16f, 0.50f, 0.58f);
        public Color Glow => Color.black;
        bool Water.IBody.At(Vector3 p, out float surface, out float bed)
        {
            surface = bed = 0; var m = PlanDoc.Plan(p);
            bed = Land.At(m); if (bed > TownPlan.Sea - 0.02f) return false;
            surface = TownPlan.Sea + Water.Swell(p, Swell) * Calm(m); return surface > bed;
        }

        // ------------------------------------------------------------------ near and far

        float _next; int _making, _at; readonly Queue<(House h, bool near, TownMesh m)> _done = new Queue<(House, bool, TownMesh)>(); readonly object _gate = new object();
        void Update() { using (Hitches.Took("houses of the towns")) Every(); }
        void Every()
        {
            if (!Ready) return; Indoors(); if (Blind) return;
            var eye = Together.Fly.Drone.Eye; Air(eye); Lights(eye);
            // (every house within a fifth of a second, some at each frame: all of them in one frame made five frames a second six thousandths longer. All at once only when the plan was changed)
            int all = _list.Count, some = _next == 0 ? all : Mathf.Min(all, Mathf.CeilToInt(all * Mathf.Min(1f, Time.unscaledDeltaTime * 5f))); _next = 1;
            for (int i = 0; i < some; i++) { if (_at >= _list.Count) _at = 0; Turn(_list[_at++], eye); }
            // (three thousandths of a second a frame for all of it together; more behind the loading screen, where nobody sees the frames)
            float until = Time.realtimeSinceStartup + (Together.UI.LoadingScreen.Up ? 0.012f : 0.003f); TakeHouses(until);
            while (Time.realtimeSinceStartup < until)
            {
                (House h, bool near, TownMesh m) j; lock (_gate) { if (_done.Count == 0) break; j = _done.Dequeue(); }
                _making--; if (j.near) j.h.nearAsked = false; else j.h.midAsked = false;
                if (j.m == null || j.h.go == null) continue; var me = j.m.Make("walls"); me.UploadMeshData(true);
                if (j.near) { if (j.h.near != null) Destroy(j.h.near); j.h.near = me; } else { if (j.h.mid != null) Destroy(j.h.mid); j.h.mid = me; } Turn(j.h, eye);
            }
            DressWindows(until, eye);
        }
        /// <summary>One house, as far off as it is now: which of its shapes is drawn, and which are to be made or thrown away.</summary>
        void Turn(House h, Vector3 eye)
        {
            float d = Distance(h, eye); if (h.open != null) Seen(h, d); if (h.lod != null) { House4(h, d); return; } bool near = d < NearAt, mid = d < MidAt, soon = d < MidAt + 60;      // (soon: made ahead, so the far dress hands over without a bare moment)
            if (soon) h.seen = Time.unscaledTime;
            if (near && h.near == null && !h.nearAsked && _making < (d < 60 ? 14 : 8)) Ask(h, true);
            if (soon && h.mid == null && !h.midAsked && _making < 24) Ask(h, false);
            var want = near && h.near != null ? h.near : mid ? h.mid : null; if (want == null && near) want = h.near;
            if (want == null && h.b.Open) want = FarWalls(h);      // (opened up: far off, its painted walls, which the far shape leaves out for it)
            if (h.mf != null && h.mf.sharedMesh != want) h.mf.sharedMesh = want; if (h.mr != null) { if (h.mr.enabled != (want != null)) h.mr.enabled = want != null; var sh = d < ShadowAt ? ShadowCastingMode.On : ShadowCastingMode.Off; if (h.mr.shadowCastingMode != sh) h.mr.shadowCastingMode = sh; }
            if (d > NearAt + 30 && h.near != null) { Destroy(h.near); h.near = null; }
            if (h.mid != null && Time.unscaledTime - h.seen > 25) { Destroy(h.mid); h.mid = null; }
        }
        /// <summary>How far up each side (front, left as you face it, back, right) a joined neighbour hides it.</summary>
        public float[] Hidden(TownPlan.Building b)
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
            Shader.SetGlobalVector("_TgTownEye", eye); Shader.SetGlobalFloat("_TgDressAt", MidAt); Shader.SetGlobalFloat("_TgWallMarks", WallMarks ? 1f : 0f);      // (the far dress shows only beyond where the middle walls are drawn: the same eye, the same reach)
            var sky = RenderSettings.skybox; if (sky == null || !sky.HasProperty("_Horizon")) { HomeLights.Now = 0; return; }
            var look = Together.World.Looks.Now;      // (the air of the look on this computer: Painted's is the horizon's colour, as always)
            float lit = sky.GetFloat("_WindowLit") * (DayCycle.On ? HomeLights.Through(DayCycle.Minute) : 1f); HomeLights.Now = lit * 0.75f; var far = Together.World.Looks.Far(sky.GetColor("_Horizon"), sky.GetColor("_Zenith")); if (Together.World.Weather.Veiled > 0.001f) { var veil = Together.World.Weather.Veil * Mathf.Max(0.05f, far.maxColorComponent); far = Color.Lerp(far, veil, Together.World.Weather.Veiled); } FarAir.Set(sky, Together.World.Weather.Veil, Together.World.Weather.Veiled, Together.World.Weather.Thick, Map); Shader.SetGlobalColor("_TgTownFar", far); Shader.SetGlobalColor("_TgTownSky", sky.GetColor("_Zenith")); Shader.SetGlobalFloat("_TgTownHaze", Map ? 0 : 0.00033f * look.haze * Together.World.Weather.Thick); Shader.SetGlobalFloat("_TgTownLit", lit * 0.75f); Shader.SetGlobalColor("_TgTownGlow", lit > 0.01f ? new Color(1.25f, 0.88f, 0.46f) : Color.black);
        }

        // ------------------------------------------------------------------ changing it

        /// <summary>One building put up, changed (same id) or taken down (null).</summary>
        public void SetBuilding(string id, TownPlan.Building b) => SetBuildings(new[] { (id, b) });
        public void SetBuildings(IEnumerable<(string id, TownPlan.Building b)> all)
        {
            var fars = new HashSet<(int, int)>(); var moved = new List<PlanDoc.Rect4>(); bool opens = false;
            void Touch(TownPlan.Building q) { fars.Add(FarOf(q)); float r = q.Reach + 12; moved.Add(new PlanDoc.Rect4(q.x - r, q.y - r, q.x + r, q.y + r)); }
            foreach (var (id, b) in all)
            {
            if (b != null && _houses.TryGetValue(id, out var same) && Opened.SameOutside(same.b, b)) { Plan.buildings.Remove(same.b); Plan.buildings.Add(b); b.z = same.b.z; same.b = b; if (same.go != null) same.go.GetComponent<TownHouse>().b = b; Inside(same); continue; }      // (only what is inside changed)
            opens |= b != null && b.Open || _houses.TryGetValue(id, out var was) && was.b.Open;
            if (_houses.TryGetValue(id, out var h)) { Touch(h.b); if (h.indoor != null) RoomsDown(h, true); Opened.Gone(h.b, h.open); Plan.buildings.Remove(h.b); _houses.Remove(id); _list.Remove(h); LightsGone(h); if (h.go != null) DestroyImmediate(h.go); if (h.farWalls != null) Destroy(h.farWalls); if (h.near != null) Destroy(h.near); if (h.mid != null) Destroy(h.mid); if (h.lod != null) foreach (var q in h.lod) if (q != null) Destroy(q); }
            if (b != null) { Plan.buildings.Add(b); Land.Level(b); Touch(b); Solid(Stand(b)); }
            }
            Plan.Reindex();
            foreach (var r in moved) Ground.Relevel(r);      // (the ground worked out again: level where they stand now, the land's own where they went)
            if (!Blind) foreach (var f in fars) { var fm = FarMesh(Plan.buildings.Where(q => FarOf(q) == f).ToList()); SetFar(f, fm.body, fm.dress); }
            _walksAt = Time.unscaledTime + 2f; _next = 0;
            if (opens) OpenedChanged?.Invoke();
        }
        /// <summary>What is inside an opened building, made again (its plan changed, or it was opened or closed).</summary>
        void Inside(House h)
        {
            if (h.b.style == TownPlan.Style.shore) { RoomsAgain(h); _walksAt = Time.unscaledTime + 2f; OpenedChanged?.Invoke(); return; }
            if (h.open != null) { foreach (var k in h.open.keys) Together.Build.HousePlan.Also(k, null, null); if (h.open.root != null) DestroyImmediate(h.open.root); h.open = null; }
            if (h.b.Open && h.go != null && !Built(h.b)) h.open = Opened.Build(h.b, h.go, Hidden(h.b), _town); else Opened.Gone(h.b, null);
            _walksAt = Time.unscaledTime + 2f; OpenedChanged?.Invoke();
        }
        /// <summary>An opened building was built, changed inside, or closed (the companions draw their maps again).</summary>
        public static event Action OpenedChanged;
        /// <summary>Its rooms show only near enough to be seen into, and are lit only near enough to matter.</summary>
        static void Seen(House h, float d)
        {
            var m = h.open; bool seen = d < 190f, lit = d < 45f;
            if (seen != m.seen) { m.seen = seen; foreach (var r in m.shown) if (r != null) r.enabled = seen; }
            if (lit != m.lit) { m.lit = lit; foreach (var l in m.lights) if (l != null) l.enabled = lit; }
        }
        Mesh FarWalls(House h)
        {
            if (h.farWalls != null) return h.farWalls;
            var m = new TownMesh(); TownKit.Body(m, h.b, Matrix4x4.identity, true); h.farWalls = m.Make("far walls"); return h.farWalls;
        }
        /// <summary>The rooms of every opened building, as Opened made them.</summary>
        public IEnumerable<(TownPlan.Building b, Opened.Made m)> OpenedUp() { foreach (var h in _list) if (h.open != null) yield return (h.b, h.open); }
        public Opened.Made OpenedOf(string id) => _houses.TryGetValue(id, out var h) ? h.open : null;

        public void WalksChanged() => _walksAt = Time.unscaledTime + 2f;
        Task _paving; bool _paveAgain;
        /// <summary>The paving changed: one strip more, or (null) all of it thought out again.</summary>
        public void Pave(TownPlan.Strip? one) { if (one != null && _paving == null) { Land.Lay(one.Value); Repaint(); } else if (_paving != null) _paveAgain = true; else _paving = Task.Run(() => Land.Paint()); _walksAt = Time.unscaledTime + 2f; }
        float _walksAt = -1;
        void LateUpdate() { if (_paving != null && _paving.IsCompleted) { _paving = null; if (_paveAgain) { _paveAgain = false; Pave(null); } else Repaint(); }
             if (_walksAt > 0 && Time.unscaledTime > _walksAt) { _walksAt = -1; Task.Run(() => Land.Walks()); } }
        public TownPlan.Building Building(string id) => _houses.TryGetValue(id, out var h) ? h.b : null;
        void OnDestroy() { Water.Bodies.Remove(this); }
    }

    /// <summary>On a building's solid shape: which one it is.</summary>
    public class TownHouse : MonoBehaviour { public TownPlan.Building b; internal Mesh shape; void OnDestroy() { if (shape != null) Destroy(shape); } }
    /// <summary>On a real bench, lamp or stall of the town's.</summary>
    public class TownThing : MonoBehaviour { public TownPlan.Prop p; public string id; }
}
