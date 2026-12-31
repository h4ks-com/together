using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// What grows underfoot on the big land, round whoever looks: meadow grass and its flowers, heather, ferns, reeds by the
    /// water, mushrooms under the trees, dry stalks through the snow. By the kind of country and in drifts, never evenly;
    /// the same ones in the same places every time and on every computer. A square of 16 m is one mesh, made on another
    /// thread as you come; at the edge of what is there it grows up out of the ground, so nothing pops in. (Where the graphics card can draw them, the
    /// flowers, ferns, reeds and the rest are whole plants out of Blossoms, planted in the same places; only grass is still in these meshes, and only while
    /// it isn't drawn blade by blade.)
    /// </summary>
    [DefaultExecutionOrder(9001)]
    public sealed class Meadow : MonoBehaviour
    {
        public static Meadow One { get; private set; }
        public static void Begin(Transform under) { if (One != null || !BigLand.There || Town.Town.Blind) return; var go = new GameObject("Meadows"); go.transform.SetParent(under, false); One = go.AddComponent<Meadow>(); }

        /// <summary>One kind of plant: how many to a square metre in each kind of country, how it keeps to patches, where it may be.</summary>
        sealed class Sp { public string id; public float[] n = new float[BigLand.Kinds]; public float drift, wide = 14f, lo = 0.75f, hi = 1.3f, shade = -1; public float row; public bool wet, afloat, snow, sand, grass; public Forest.Part part; public float tall; public int index, shape = -1, many, spray = -1; }
        static readonly List<Sp> _all = new List<Sp>();
        static Sp Add(string id, string grows, float drift = 0.5f, Action<Sp> more = null)
        {
            var s = new Sp { id = id, drift = drift, index = _all.Count, grass = id.StartsWith("wild_grass") }; foreach (var part in grows.Split(',')) { var w = part.Trim().Split(' '); s.n[(int)Enum.Parse(typeof(BigLand.Kind), w[0])] = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture); }
            more?.Invoke(s); _all.Add(s); return s;
        }
        static Meadow()
        {
            Add("wild_grass_a", "farm 0.95, city 0.95, isle 0.9, wood 0.28, moor 0.16, marsh 0.5, jungle 0.14", 0.35f);
            Add("wild_grass_b", "farm 0.75, city 0.75, isle 0.5, wood 0.22, marsh 0.6, jungle 0.2", 0.45f);
            Add("wild_grass_tall", "savanna 1.35, farm 0.05, canyon 0.05", 0.45f, s => s.wide = 22);
            Add("wild_grass_dune", "dunes 0.05, isle 0.2", 0.9f, s => { s.sand = true; s.wide = 18; });
            Add("wild_grass_snow", "frost 0.22", 0.85f, s => s.snow = true);
            Add("wild_grass_moor", "moor 0.95, frost 0.05", 0.4f);
            Add("wild_buttercups", "farm 0.42, city 0.4, marsh 0.1", 1f, s => s.wide = 11);
            Add("wild_cowparsley", "farm 0.13, city 0.12, wood 0.03", 1f, s => s.wide = 16);
            Add("wild_poppies", "farm 0.26, city 0.18", 1f, s => s.wide = 26);
            Add("wild_foxglove", "wood 0.07, moor 0.012", 1f, s => s.wide = 12);
            Add("wild_bluebells", "wood 0.85", 1f, s => s.wide = 24);
            Add("wild_heather", "moor 1.25", 0.95f, s => s.wide = 19);
            Add("wild_thrift", "isle 0.5", 1f, s => s.wide = 9);
            Add("wild_iris", "marsh 0.7, farm 0.5, jungle 0.2", 0.9f, s => { s.wet = true; s.wide = 7; });
            Add("wild_reeds", "marsh 1.5, farm 0.9, wood 0.5, savanna 0.9, jungle 0.4", 0.7f, s => { s.wet = true; s.wide = 9; });
            Add("wild_bulrush", "marsh 0.9, farm 0.6, savanna 0.4", 0.9f, s => { s.wet = true; s.wide = 8; });
            Add("wild_waterlily", "marsh 0.16, farm 0.05, wood 0.05, jungle 0.12", 0.9f, s => { s.afloat = true; s.wide = 10; });
            Add("wild_emberflower", "fire 0.075", 1f, s => s.wide = 15);
            Add("wild_bracken", "wood 0.17, moor 0.10", 1f, s => s.wide = 20);
            Add("wild_fern", "wood 0.26, jungle 0.42, marsh 0.05", 0.8f, s => s.wide = 12);
            Add("wild_sage", "canyon 0.11, savanna 0.03, dunes 0.006", 0.7f);
            Add("wild_dryshrub", "canyon 0.05, savanna 0.035, dunes 0.006, fire 0.004", 0.6f);
            Add("wild_broadleaf", "jungle 0.17", 0.8f, s => s.wide = 15);
            Add("wild_heliconia", "jungle 0.06", 1f, s => s.wide = 16);
            Add("wild_mushrooms", "wood 0.05, moor 0.004", 1f, s => { s.wide = 8; s.shade = 0.4f; });
            Add("wild_mushrooms_glow", "wood 0.016, jungle 0.03", 1f, s => { s.wide = 10; s.shade = 0.5f; });
            foreach (var (id, gap) in new[] { ("cabbage", 0.60f), ("chard", 0.42f), ("carrot", 0.40f), ("leek", 0.42f), ("beans", 1.45f) }) Add("wild_crop_" + id, "farm 0", 0f, s => { s.row = gap; s.lo = id == "cabbage" ? 0.62f : 0.86f; s.hi = 1.14f; });      // (in rows, only in gardens)
            foreach (var s in _all) if (s.row <= 0 && !s.grass) s.spray = Sprays.Of(s.id.Substring(5));
            _blooms = Array.ConvertAll(Colors, c => { var s = _all.Find(a => a.id == c.id); return (s, 700 + (uint)s.index * 13, c.color); });
        }

        // (what colors a meadow from far off, and its number among the grass's own colors: Grass.shader)
        static readonly (string id, int color)[] Colors = { ("wild_buttercups", 1), ("wild_poppies", 2), ("wild_bluebells", 3), ("wild_heather", 4), ("wild_thrift", 5), ("wild_cowparsley", 6) };
        static readonly (Sp s, uint seed, int color)[] _blooms;
        /// <summary>How full of flowers a spot is (0 to 1), and which: the very drifts that stand there when one comes near. w: its kinds of country.</summary>
        public static float Bloom(float x, float z, float[] w, out int color)
        {
            color = 0; float best = 0; foreach (var (s, seed, c) in _blooms) { float n = 0; for (int q = 0; q < BigLand.Kinds; q++) n += w[q] * s.n[q]; if (n < 0.02f) continue; n *= Mathf.Clamp(Drift(x, z, s.wide, seed) * 4.6f - 1.6f, 0f, 2.4f); if (n > best) { best = n; color = c; } }
            return Mathf.Clamp01(best * 0.7f) * (Sprays.Works ? 0.40f : 1f);      // (the flowers stand there themselves, as far as one sees them: of the paint only a breath of their color in the green)
        }

        // ------------------------------------------------------------------ squares

        public const float Cell = 16f; public static float Reach = 62f; const float Close = 27f, Step = 0.60f; const int Try = 27;      // (27 x 0.5926 m = 16 m)
        sealed class Square { public GameObject go; public Mesh mesh; public bool far, building; public float seen; public int tris; public bool none; }
        readonly Dictionary<(int, int, bool), Square> _sq = new Dictionary<(int, int, bool), Square>(); Material _mat; bool _ready; int _jobs; Vector3 _eye = Vector3.one * 1e7f; float _next;

        IEnumerator Start()
        {
            while (Blossoms.Works && !Blossoms.Ready) yield return null;
            foreach (var s in _all) { if (Blossoms.Works) s.shape = Blossoms.Shapes(Named(s.id), out s.many); if (s.shape >= 0) continue; s.part = Forest.Read(s.id) ?? Blades(s); s.tall = s.part != null ? s.part.tall : 0; yield return null; }
            _mat = new Material(Resources.Load<Shader>("Shaders/Meadow")) { name = "meadows" }; while (!BigWater.Lend(_mat)) yield return null; _mat.SetVector("_Reach", new Vector4(Reach - 14f, Reach - 1.5f, 15f, Close - 1.5f)); _ready = true;
        }
        static string Named(string id) => id.Substring(5);      // (wild_poppies: Blossoms' poppies)
        /// <summary>Plain grass while a plant's own model isn't there: nine curved blades.</summary>
        static Forest.Part Blades(Sp s)
        {
            if (!s.id.StartsWith("wild_grass")) return null; var rnd = new System.Random(s.index); float R() => (float)rnd.NextDouble(); float h = s.id.EndsWith("tall") ? 0.85f : s.id.EndsWith("snow") ? 0.25f : 0.36f;
            var tip = s.id.EndsWith("tall") ? new Color(0.86f, 0.78f, 0.55f) : s.id.EndsWith("dune") ? new Color(0.70f, 0.74f, 0.50f) : s.id.EndsWith("snow") ? new Color(0.74f, 0.68f, 0.55f) : s.id.EndsWith("moor") ? new Color(0.62f, 0.64f, 0.44f) : new Color(0.58f, 0.78f, 0.47f);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color32>(); var t = new List<int>();
            for (int b = 0; b < 9; b++)
            {
                float a = R() * 6.2832f, r = R() * 0.13f, tall = h * (0.6f + 0.5f * R()), bend = tall * (0.15f + 0.45f * R()), wide = 0.008f + 0.007f * R(); var foot = new Vector3(Mathf.Cos(a) * r, -0.03f, Mathf.Sin(a) * r); float o = a + (R() - 0.5f) * 1.5f; var outw = new Vector3(Mathf.Cos(o), 0, Mathf.Sin(o)); var side = new Vector3(-outw.z, 0, outw.x) * wide; int k = v.Count; var col = tip * (0.88f + 0.2f * R());
                void P(Vector3 p, float f) { v.Add(p); n.Add((Vector3.up * 1.5f + outw * 0.5f).normalized); uv.Add(new Vector2(1, f)); c.Add(col); }
                var mid = foot + Vector3.up * (tall * 0.55f) + outw * (bend * 0.3f); P(foot - side, 0); P(foot + side, 0); P(mid - side * 0.8f, 0.55f); P(mid + side * 0.8f, 0.55f); P(foot + Vector3.up * tall + outw * bend, 1); t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2, k + 2, k + 3, k + 4 });
            }
            return new Forest.Part { v = v.ToArray(), n = n.ToArray(), uv = uv.ToArray(), c = c.ToArray(), t = t.ToArray(), tall = h * 1.1f };
        }

        static readonly int EyeId = Shader.PropertyToID("_TgFloraEye");
        void LateUpdate() { using (Hitches.Took("meadow")) After(); }
        void After()
        {
            if (!_ready || Ground.Field == null || !Ground.HasBig) return; var eye = Together.Fly.Drone.Eye; Shader.SetGlobalVector(EyeId, eye);
            if ((eye - _eye).sqrMagnitude < 4f && Time.unscaledTime < _next) return; _eye = eye; _next = Time.unscaledTime + 0.25f; float now = Time.unscaledTime;
            // (high up in the air there is no seeing it)
            float dt = now - _wasAt; if (dt > 0.05f) { var v = (eye - _was) / dt; _speed = v.sqrMagnitude > 150f * 150f ? Vector3.zero : Vector3.Lerp(_speed, v, 0.6f); _was = eye; _wasAt = now; }
            // (sown ahead of whoever flies, and while they are still coming down: when they land it all stands there already)
            var ahead = Vector3.ClampMagnitude(new Vector3(_speed.x, 0, _speed.z) * 1.6f, 48f); float up = eye.y - Ground.Field.At(eye.x, eye.z); int r = up > 170f || Down.Shut ? -1 : Mathf.CeilToInt((Reach + ahead.magnitude) / Cell), ci = Mathf.FloorToInt((eye.x - BigLand.OldX) / Cell), cj = Mathf.FloorToInt((eye.z - BigLand.OldZ) / Cell);
            var want = _want; want.Clear();
            for (int j = cj - r; j <= cj + r; j++) for (int i = ci - r; i <= ci + r; i++)
            {
                float x0 = BigLand.OldX + i * Cell, z0 = BigLand.OldZ + j * Cell, dx = Mathf.Max(0, Mathf.Abs(eye.x - x0 - Cell / 2) - Cell / 2), dz = Mathf.Max(0, Mathf.Abs(eye.z - z0 - Cell / 2) - Cell / 2), d = Mathf.Sqrt(dx * dx + dz * dz); if (d > Reach) { dx = Mathf.Max(0, Mathf.Abs(eye.x + ahead.x - x0 - Cell / 2) - Cell / 2); dz = Mathf.Max(0, Mathf.Abs(eye.z + ahead.z - z0 - Cell / 2) - Cell / 2); if (!(Blossoms.Works && Grass.Works) || dx * dx + dz * dz > Reach * Reach) continue; }
                if (!(Blossoms.Works && Grass.Works) && BigLand.Own(x0, z0) > 0.65f && BigLand.Own(x0 + Cell, z0 + Cell) > 0.65f) continue; want.Add((d, i, j, d > Close));
            }
            want.Sort(Nearer);
            if (Blossoms.Works) Plant(want, now);
            // (with the grass drawn blade by blade and the rest planted, there is nothing left for these)
            if (!(Blossoms.Works && Grass.Works)) foreach (var (d, i, j, far) in want)
            {
                var key = (i, j, far); if (!_sq.TryGetValue(key, out var s)) { if (_jobs >= 6) continue; s = new Square { far = far, building = true }; _sq[key] = s; _jobs++; StartCoroutine(Hitches.Each("meadow", Make(s, i, j))); }
                s.seen = now; if (s.building) { if (_sq.TryGetValue((i, j, !far), out var o) && !o.building) { o.seen = now; Show(o, true); } continue; }
                Show(s, true); if (_sq.TryGetValue((i, j, !far), out var other)) Show(other, false);
            }
            List<(int, int, bool)> gone = null; foreach (var kv in _sq) if (kv.Value.seen < now) { Show(kv.Value, false); if (!kv.Value.building && now - kv.Value.seen > 6f) (gone ??= new List<(int, int, bool)>()).Add(kv.Key); }
            if (gone != null) foreach (var k in gone) { var s = _sq[k]; if (s.go != null) Destroy(s.go); if (s.mesh != null) Destroy(s.mesh); _sq.Remove(k); }
        }
        readonly List<(float d, int i, int j, bool far)> _want = new List<(float, int, int, bool)>(); static readonly Comparison<(float d, int i, int j, bool far)> Nearer = (a, b) => a.d.CompareTo(b.d);

        // ---- whole plants, a bed to a square
        /// <summary>As far as this from the eye (m) every whole plant is planted.</summary>
        public static float Held { get; private set; }
        Vector3 _was, _speed; float _wasAt;
        internal static int Many => _all.Count;
        sealed class Plot { public Blossoms.Bed bed; public Task<Blossoms.Bed> job; public float seen; public bool stale; }
        /// <summary>Somebody put something down here, or took it away: what grows there is sown anew (it stands as it was until then).</summary>
        internal static void Again(float x, float z, float r) { if (One == null) return; foreach (var kv in One._plots) { float a = BigLand.OldX + (kv.Key.Item1 + 0.5f) * Cell - x, b = BigLand.OldZ + (kv.Key.Item2 + 0.5f) * Cell - z, m = r + Cell * 0.71f; if (a * a + b * b < m * m) kv.Value.stale = true; } }
        readonly Dictionary<(int, int), Plot> _plots = new Dictionary<(int, int), Plot>(); readonly List<(int, int)> _old = new List<(int, int)>(); int _digging;
        void Plant(List<(float d, int i, int j, bool far)> want, float now)
        {
            Vistas.LookUnder(); foreach (var kv in _plots) { var p = kv.Value; if (p.job == null || !p.job.IsCompleted) continue; _digging--; if (p.job.IsFaulted) Debug.LogError("[Meadow] " + p.job.Exception.GetBaseException()); else { if (p.bed != null) Blossoms.One.Remove(p.bed); p.bed = p.job.Result; if (p.bed != null) Blossoms.One.Add(p.bed); } p.job = null; }
            float held = want.Count == 0 ? 0 : 1000f; foreach (var (d, i, j, _) in want) { if (!_plots.TryGetValue((i, j), out var p)) { if (_digging >= 5) { held = Mathf.Min(held, d); continue; } p = new Plot(); _plots[(i, j)] = p; _digging++; p.job = Dig(Ground.Field, i, j); } else if (p.stale && p.job == null && _digging < 5) { p.stale = false; _digging++; p.job = Dig(Ground.Field, i, j); } p.seen = now; if (p.job != null) held = Mathf.Min(held, d); Blossoms.One.Show(p.bed, true); } Held = Blossoms.Ready ? held : 0;
            _old.Clear(); foreach (var kv in _plots) if (kv.Value.seen < now) { Blossoms.One.Show(kv.Value.bed, false); if (kv.Value.job == null && now - kv.Value.seen > 6f) _old.Add(kv.Key); } foreach (var k in _old) { Blossoms.One.Remove(_plots[k].bed); _plots.Remove(k); }
        }
        static Task<Blossoms.Bed> Dig(GroundField F, int i, int j) => Task.Run(() => { var s = new Blossoms.Sowing(); Grow(F, i, j, false, s); Vistas.Underfoot(F, BigLand.OldX + i * Cell, BigLand.OldZ + j * Cell, Cell, Reach, s); return Blossoms.Lay(s, Cell / 2); });
        void OnDisable() { foreach (var p in _plots.Values) if (Blossoms.One != null) Blossoms.One.Show(p.bed, false); }

        static void Show(Square s, bool on) { if (s.go != null && s.go.activeSelf != on) s.go.SetActive(on); }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct Vx { public Vector3 p; public uint n; public Color32 c; public ushort u, v; }
        static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2) };

        IEnumerator Make(Square s, int i, int j)
        {
            bool far = s.far; var F = Ground.Field; var job = Task.Run(() => Grow(F, i, j, far)); while (!job.IsCompleted) yield return null; _jobs--; s.building = false;
            if (job.IsFaulted) { Debug.LogError("[Meadow] " + job.Exception.GetBaseException()); s.none = true; yield break; }
            var (v, t, box) = job.Result; if (v.Length == 0) { s.none = true; yield break; }
            var m = new Mesh { name = "meadow" }; m.SetVertexBufferParams(v.Length, Layout); m.SetVertexBufferData(v, 0, 0, v.Length, 0, MeshUpdateFlags.DontRecalculateBounds); m.SetIndexBufferParams(t.Length, IndexFormat.UInt32); m.SetIndexBufferData(t, 0, 0, t.Length); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, t.Length), MeshUpdateFlags.DontRecalculateBounds); m.bounds = box; m.UploadMeshData(true);
            s.mesh = m; s.tris = t.Length / 3; s.go = new GameObject("meadow"); s.go.transform.SetParent(transform, false); s.go.transform.position = new Vector3(BigLand.OldX + i * Cell, 0, BigLand.OldZ + j * Cell); s.go.AddComponent<MeshFilter>().sharedMesh = m; var r = s.go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; s.go.SetActive(false); _next = 0;
        }
        static uint Pack(Vector3 n) { uint B(float f) => (uint)(sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1, 1) * 127) & 0xff; return B(n.x) | B(n.y) << 8 | B(n.z) << 16; }
        static float Drift(float x, float z, float wide, uint seed) { float n = Mathf.Clamp01(0.5f + 0.68f * BigLand.Noise(x / wide, z / wide, seed)); return n * n * (3 - 2 * n); }

        /// <summary>One square's plants as one mesh (on another thread).</summary>
        /// <param name="sown">Given: the whole plants of the square go in here, near ones and far ones together, and nothing into the mesh. Not given: the mesh, of all that has no such shape.</param>
        static (Vx[], int[], Bounds) Grow(GroundField F, int ci, int cj, bool far, Blossoms.Sowing sown = null)
        {
            float x0 = BigLand.OldX + ci * Cell, z0 = BigLand.OldZ + cj * Cell; var v = new List<Vx>(sown != null ? 0 : 16000); var t = new List<int>(sown != null ? 0 : 40000); var w = new float[BigLand.Kinds]; var d = new float[_all.Count]; var town = TownLays.At(x0 + Cell / 2, z0 + Cell / 2, Cell / 2); Vector3 lo = Vector3.one * 1e9f, hi = -lo; bool lined = BigLand.Lined(x0 + 1, z0 + 1) || BigLand.Lined(x0 + Cell - 1, z0 + Cell - 1) || BigLand.Lined(x0 + 1, z0 + Cell - 1) || BigLand.Lined(x0 + Cell - 1, z0 + 1);
            bool rails = Rail.Near(x0 + Cell / 2, z0 + Cell / 2, Cell);
            void Set(Sp sp, float x, float y, float z, float size, float yaw, float shade, bool fewer, float sx, float sz)
            {
                if (rails && Rail.OnBed(x, y, z)) return;      // (nothing grows where the trains go)
                if (sp.shape >= 0)
                {
                    // (fewer: one of those that are only there close by)
                    if (sown == null) return; float luck = Mathf.Repeat(yaw * 7.13f + size * 3.7f, 1f), last = Mathf.Repeat(yaw * 3.31f + size * 11.9f, 1f); sown.Add(sp.shape + Mathf.Min(sp.many - 1, (int)(last * sp.many)), new Vector3(x, y - (sp.afloat ? 0 : 0.01f), z), yaw, size, fewer ? 0.38f + 0.62f * luck : 0.36f * luck, Mathf.Repeat(luck * 5.7f + last, 1f), new Color32(255, 255, 255, 255), shade, Mathf.Clamp(sx / 1.2f, -1.2f, 1.2f), Mathf.Clamp(sz / 1.2f, -1.2f, 1.2f), Reach, sp.afloat); return;
                }
                if (sown != null || sp.part == null) return;
                const float e = 0.6f; var part = sp.part; float sn = Mathf.Sin(yaw), cs = Mathf.Cos(yaw), ky = sp.afloat ? 0 : 1; byte mark = 0; var foot = new Vector3(x - x0, y, z - z0); ushort high = Mathf.FloatToHalf(part.tall * size); int k0 = v.Count;
                for (int q = 0; q < part.v.Length; q++)
                {
                    var p = part.v[q] * size; var r = new Vector3(p.x * cs + p.z * sn, p.y, -p.x * sn + p.z * cs); r.y -= ky * (r.x * -sx + r.z * -sz) / (2 * e); var n = part.n[q]; var c = part.c[q]; mark = c.a == 255 ? (byte)255 : fewer ? (byte)100 : (byte)0; var o = foot + r;
                    v.Add(new Vx { p = o, n = Pack(new Vector3(n.x * cs + n.z * sn, n.y, -n.x * sn + n.z * cs)), c = new Color32((byte)Mathf.Min(255, c.r * shade), (byte)Mathf.Min(255, c.g * shade), (byte)Mathf.Min(255, c.b * shade), mark), u = Mathf.FloatToHalf(part.uv[q].y), v = high }); lo = Vector3.Min(lo, o); hi = Vector3.Max(hi, o);
                }
                foreach (int q in part.t) t.Add(k0 + q);
            }
            const float step = Cell / Try; bool bladed = Grass.Works;      // (the grass itself is drawn blade by blade then: only its flowers, ferns and reeds are planted here)
            for (int b = 0; b < Try; b++) for (int a = 0; a < Try; a++)
            {
                int gi = ci * Try + a, gj = cj * Try + b; float keep = Flora.Rnd(gi, gj, 41); bool few = keep > 0.36f; if (far && few) continue;
                float x = x0 + (a + Flora.Rnd(gi, gj, 42)) * step, z = z0 + (b + Flora.Rnd(gi, gj, 43)) * step; if (BigLand.Own(x, z) > 0.5f) continue;
                float river = lined ? BigLand.RiverOut(x, z) : 99f; if (lined && (BigLand.RoadOut(x, z) < 0.12f + 0.5f * Flora.Rnd(gi, gj, 44) || BigLand.TrailOut(x, z) < -0.75f + 0.8f * Flora.Rnd(gi, gj, 44) || BigLand.UnderBridge(x, z))) continue; if (Shrines.On(x, z, -0.9f)) continue; bool mown = false, bed = false; if (town != null && town.Has(x, z)) { if (!TownLays.Green(x, z)) continue; var use = town.UseAt(x, z); bed = use == TownLay.Use.Flowers; mown = use == TownLay.Use.Green || use == TownLay.Use.Lawn || use == TownLay.Use.Hay; if (mown && Flora.Rnd(gi, gj, 40) > 0.4f) continue; }
                float y = F.At(x, z), e = 0.6f; if (y < TownPlan.Sea + 0.5f) continue; float sx = F.At(x + e, z) - F.At(x - e, z), sz = F.At(x, z + e) - F.At(x, z - e), level = 2 * e / Mathf.Sqrt(4 * e * e + sx * sx + sz * sz); if (level < 0.79f) continue;
                // water: how high it stands over this spot (under 0: how far below)
                float over = -9f, top = 0; var lake = BigLand.LakeAt(x, z); if (lake != null) { over = lake.y - y; top = lake.y; } if (river < 0.3f && BigLand.RiverAt(x, z, out float rs, out _, out _)) { over = Mathf.Max(over, rs - y); top = Mathf.Max(top, rs); } bool edge = over > -0.45f && over < 0.55f || river < 1.6f && over < 0.55f;
                BigLand.Shares(x, z, w); float all = 0; for (int q = 0; q < BigLand.Kinds; q++) { w[q] = w[q] * w[q] * w[q]; all += w[q]; } if (all <= 0) continue; for (int q = 0; q < BigLand.Kinds; q++) w[q] /= all; var cover = BigLand.CoverAt(x, z); float sum = 0;
                for (int k = 0; k < _all.Count; k++)
                {
                    var s = _all[k]; d[k] = 0; if (s.part == null && s.shape < 0 || s.row > 0 || bladed && s.grass) continue; if (bed) { if (s.id == "wild_poppies" || s.id == "wild_buttercups" || s.id == "wild_foxglove" || s.id == "wild_thrift" || s.id == "wild_heather" || s.id == "wild_bluebells" || s.id == "wild_grass_b") { d[k] = 0.42f; sum += 0.42f; } continue; } if (s.afloat ? over < 0.3f || over > 1.8f : s.wet ? !edge : over > 0.02f) continue; if (s.snow != cover.x > 0.42f && !(s.snow && cover.x > 0.15f)) continue; if (!s.sand && cover.z > 0.45f && !s.afloat) continue; if (s.shade > 0 && cover.y < s.shade) continue;
                    float n = 0; for (int q = 0; q < BigLand.Kinds; q++) n += w[q] * s.n[q]; if (n <= 0) continue; if (s.drift > 0) n *= Mathf.Lerp(1f, Mathf.Clamp(Drift(x, z, s.wide, 700 + (uint)k * 13) * 4.6f - 1.6f, 0f, 2.4f), s.drift); d[k] = n; sum += n;
                }
                if (Flora.Rnd(gi, gj, 45) >= sum * step * step) continue; float pick = Flora.Rnd(gi, gj, 46) * sum; int got = -1; for (int k = 0; k < _all.Count; k++) { if (d[k] <= 0) continue; got = k; pick -= d[k]; if (pick <= 0) break; } if (got < 0) continue;
                var sp = _all[got]; Set(sp, x, sp.afloat ? top + 0.02f : y, z, Mathf.Lerp(sp.lo, sp.hi, Flora.Rnd(gi, gj, 47)) * (far ? 1.18f : 1f) * (mown ? 0.55f : 1f), Flora.Rnd(gi, gj, 48) * 6.2832f, 0.92f + 0.14f * Flora.Rnd(gi, gj, 49), few && !far, sx, sz);
            }
            if (town != null) Gardens(F, town, x0, z0, far, Set);
            var box = new Bounds(); if (v.Count > 0) box.SetMinMax(lo - Vector3.one * 0.6f, hi + Vector3.one * 0.6f); return (v.ToArray(), t.ToArray(), box);
        }
        delegate void Setter(Sp sp, float x, float y, float z, float size, float yaw, float shade, bool fewer, float sx, float sz);
        /// <summary>The rows of a town's kitchen gardens and allotments in one square: on the ridges the ground is painted with (TownFloor.hlsl), a row or two of each kind.</summary>
        static void Gardens(GroundField F, TownLay l, float x0, float z0, bool far, Setter set)
        {
            var beds = new HashSet<(TownLay.Use, float)>(); for (float z = z0 + 0.5f; z < z0 + Cell; z += 1f) for (float x = x0 + 0.5f; x < x0 + Cell; x += 1f) { var u = l.UseAt(x, z); if (u == TownLay.Use.Kitchen || u == TownLay.Use.Allotments || u == TownLay.Use.Cabbages) beds.Add((u, l.TurnAt(x, z))); } if (beds.Count == 0) return;
            var crops = _all.FindAll(s => s.row > 0 && (s.part != null || s.shape >= 0)); if (crops.Count == 0) return; float cx = x0 + Cell / 2, cz = z0 + Cell / 2; const float R = Cell * 0.72f, Row = 1.5f;
            foreach (var (use, turn) in beds)
            {
                float c = Mathf.Cos(turn), s = Mathf.Sin(turn), a0 = cx * c + cz * s, b0 = -cx * s + cz * c; int mark = Mathf.RoundToInt(turn * 1000);
                for (int k = Mathf.CeilToInt((a0 - R) / Row - 0.25f); (k + 0.25f) * Row < a0 + R; k++)
                {
                    var sp = use == TownLay.Use.Cabbages ? crops[0] : crops[Mathf.Min(crops.Count - 1, (int)(Flora.Rnd(k >> 1, mark, 61) * (crops.Count - 0.4f)))]; float gap = sp.row, along = (k + 0.25f) * Row;
                    for (int q = Mathf.CeilToInt((b0 - R) / gap); q * gap < b0 + R; q++)
                    {
                        float r = Flora.Rnd(k, q, 62 + (uint)mark % 7); if (r > 0.93f) continue; bool few = Flora.Rnd(k, q, 66) > 0.4f; if (far && few) continue; float at = (q + 0.16f * (r - 0.5f)) * gap, al = along + 0.08f * (Flora.Rnd(k, q, 63) - 0.5f), x = al * c - at * s, z = al * s + at * c;
                        if (x < x0 || z < z0 || x >= x0 + Cell || z >= z0 + Cell || l.UseAt(x, z) != use || l.TurnAt(x, z) != turn || l.EdgeAt(x, z) < 0.55f || l.LaneOut(x, z) < 0.35f || l.Under(x, z, 0.55f)) continue;
                        const float e = 0.6f; float sx = F.At(x + e, z) - F.At(x - e, z), sz = F.At(x, z + e) - F.At(x, z - e); set(sp, x, F.At(x, z) + 0.02f, z, Mathf.Lerp(sp.lo, sp.hi, Flora.Rnd(k, q, 64)), sp.row > 0.3f && (sp.id.EndsWith("carrot") || sp.id.EndsWith("leek")) ? -turn + 1.5708f + (r - 0.5f) * 0.3f : r * 43f, 0.93f + 0.12f * Flora.Rnd(k, q, 65), few && !far, sx, sz);
                    }
                }
            }
        }
        /// <summary>How many square meters of petals (or of leaves, for what has no flowers) stand on a square meter at a spot of the open country, and of which kind (Sprays): the same sums as Grow. sandy: too much sand there for a meadow.</summary>
        internal static float Petals(GroundField F, float x, float z, float dice, float[] w, float[] d, out int kind, out bool sandy)
        {
            kind = -1; sandy = false; float y = F.At(x, z), e = 1.2f; if (y < TownPlan.Sea + 0.5f || Shrines.On(x, z, -0.9f) || Rail.Near(x, z, 5f)) return 0; float much = 1; bool lined = BigLand.Lined(x, z); float river = lined ? BigLand.RiverOut(x, z) : 99f; if (lined && (BigLand.RoadOut(x, z) < 0.4f || BigLand.TrailOut(x, z) < -0.2f || BigLand.UnderBridge(x, z))) return 0;
            var town = TownLays.At(x, z, 1f); if (town != null && town.Has(x, z)) { if (!TownLays.Green(x, z)) return 0; var use = town.UseAt(x, z); if (use == TownLay.Use.Green || use == TownLay.Use.Lawn || use == TownLay.Use.Hay) much = 0.16f; else if (use == TownLay.Use.Kitchen || use == TownLay.Use.Allotments || use == TownLay.Use.Cabbages || use == TownLay.Use.Flowers) return 0; }
            float sx = F.At(x + e, z) - F.At(x - e, z), sz = F.At(x, z + e) - F.At(x, z - e); if (2 * e / Mathf.Sqrt(4 * e * e + sx * sx + sz * sz) < 0.79f) return 0;
            float over = -9f; var lake = BigLand.LakeAt(x, z); if (lake != null) over = lake.y - y; if (river < 0.3f && BigLand.RiverAt(x, z, out float rs, out _, out _)) over = Mathf.Max(over, rs - y); bool edge = over > -0.45f && over < 0.55f || river < 1.6f && over < 0.55f;
            BigLand.Shares(x, z, w); float all = 0; for (int q = 0; q < BigLand.Kinds; q++) { w[q] = w[q] * w[q] * w[q]; all += w[q]; } if (all <= 0) return 0; for (int q = 0; q < BigLand.Kinds; q++) w[q] /= all; var cover = BigLand.CoverAt(x, z); sandy = cover.z > 0.45f; if (sandy) return 0; float sum = 0;
            for (int k = 0; k < _all.Count; k++)
            {
                var s = _all[k]; d[k] = 0; if (s.spray < 0 || s.shape < 0 || s.afloat || s.snow != cover.x > 0.42f || (s.wet ? !edge : over > 0.02f) || s.shade > 0 && cover.y < s.shade) continue; float n = 0; for (int q = 0; q < BigLand.Kinds; q++) n += w[q] * s.n[q]; if (n <= 0) continue;
                if (s.drift > 0) n *= Mathf.Lerp(1f, Mathf.Clamp(Drift(x, z, s.wide, 700 + (uint)k * 13) * 4.6f - 1.6f, 0f, 2.4f), s.drift); n *= Sprays.Area(s.spray); d[k] = n; sum += n;
            }
            if (sum <= 0) return 0; float pick = dice * sum; for (int k = 0; k < _all.Count; k++) { if (d[k] <= 0) continue; kind = _all[k].spray; pick -= d[k]; if (pick <= 0) break; } return sum * much;
        }
        /// <summary>For the tests.</summary>
        public string Shown() { int n = 0; long t = 0; foreach (var s in _sq.Values) if (s.go != null && s.go.activeSelf) { n++; t += s.tris; } return $"{n} squares of meadow, {t / 1000}k triangles, {_jobs + _digging} being made, {_sq.Count + _plots.Count} kept" + (Blossoms.One != null ? "; " + Blossoms.One.Shown() : ""); }
    }
}
