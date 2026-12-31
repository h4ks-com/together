using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The flowers beyond the whole plants, out to a kilometer: they stand there one by one, as the plants themselves do (BlossomSpray.shader), and are the same kinds in the
    /// same drifts, as thick as they grow there: what a spot has is asked of what plants it (Meadow, Vistas). Small sprays to a quarter of a kilometer, wide ones beyond.
    /// Squares are worked out on other threads, nearest first and ahead of whoever flies; each keeps its place in one list on the graphics card, and is one draw while it is in view.
    /// Where the whole plants are not planted yet (one has just landed) the sprays stay until they are.
    /// </summary>
    [DefaultExecutionOrder(9004)]
    public sealed class Sprays : MonoBehaviour
    {
        /// <summary>THE SWITCH.</summary>
        public static bool On = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-nosprays") < 0;
        public static bool Works { get; private set; }
        public static Sprays One { get; private set; }

        // ---- the kinds, measured from the plants themselves (flowers/kinds.py, the shape for across a field): how tall, how high its heads are, the square meters of petals one plant has, how much higher than wide a head is, its green's width; petals, green
        sealed class Kind { public string name; public float tall, at, area, high, green; public Color petals, leaf; public Kind(string name, float tall, float at, float area, float high, float green, int petals, int leaf) { this.name = name; this.tall = tall; this.at = at; this.area = area; this.high = high; this.green = green; this.petals = Hex(petals); this.leaf = Hex(leaf); } }
        static Color Hex(int h) => new Color((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f);
        static readonly Kind[] Kinds =
        {
            new Kind("poppies", 0.52f, 0.44f, 0.0224f, 0.75f, 0.75f, 0xd8462f, 0x6b8147), new Kind("daisies", 0.44f, 0.37f, 0.0220f, 0.60f, 0.75f, 0xfdfbf5, 0x72863d), new Kind("cornflowers", 0.54f, 0.46f, 0.0170f, 0.80f, 0.75f, 0x7190eb, 0x789072), new Kind("lupins", 0.90f, 0.55f, 0.0750f, 3.2f, 1.5f, 0xf0e8f4, 0x77975d),
            new Kind("golds", 0.48f, 0.40f, 0.0171f, 0.65f, 0.75f, 0xf8c13b, 0x67853f), new Kind("heather", 0.42f, 0.27f, 0.0900f, 1.5f, 1.0f, 0xbd83c3, 0x6b6446), new Kind("buttercups", 0.34f, 0.27f, 0.0080f, 0.65f, 0.9f, 0xfcdd4e, 0x668940), new Kind("cowparsley", 0.86f, 0.79f, 0.0420f, 0.62f, 0.6f, 0xf3f4e1, 0x769751),
            new Kind("foxglove", 1.18f, 0.62f, 0.0900f, 3.6f, 1.4f, 0xd089bd, 0x547141), new Kind("bluebells", 0.36f, 0.22f, 0.0160f, 1.6f, 1.2f, 0x7880e1, 0x546f51), new Kind("thrift", 0.22f, 0.19f, 0.0142f, 0.85f, 1.1f, 0xed98ba, 0x808161), new Kind("iris", 0.92f, 0.84f, 0.0404f, 1.0f, 1.0f, 0xf7d24f, 0x5d8343),
            new Kind("reeds", 2.05f, 1.75f, 0.2000f, 3.0f, 1.3f, 0xb79a78, 0x879357), new Kind("bulrush", 1.95f, 1.55f, 0.0800f, 3.4f, 1.8f, 0x8a583b, 0x76874f), new Kind("emberflower", 0.44f, 0.39f, 0.0169f, 0.7f, 0.75f, 0xf6863c, 0x716565), new Kind("bracken", 1.05f, 0.62f, 0.3000f, 0.8f, 0.7f, 0x6d9948, 0x4f7a38),
            new Kind("fern", 0.62f, 0.36f, 0.0900f, 0.8f, 0.7f, 0x64904a, 0x486c36), new Kind("sage", 0.62f, 0.36f, 0.0836f, 0.8f, 0.5f, 0xaebda6, 0x6b5a50), new Kind("dryshrub", 0.74f, 0.42f, 0.0600f, 0.9f, 0.4f, 0x85725e, 0x635244), new Kind("broadleaf", 1.55f, 0.95f, 0.3500f, 0.9f, 0.6f, 0x67a36a, 0x44774c),
            new Kind("heliconia", 1.98f, 1.32f, 0.2000f, 1.8f, 1.5f, 0xee9945, 0x649458), new Kind("marram", 0.92f, 0.52f, 0.0700f, 2.0f, 0.9f, 0xb3b685, 0x8b9464), new Kind("clover", 0.19f, 0.17f, 0.0061f, 0.90f, 1.0f, 0xeccfd0, 0x5f9250),
        };
        /// <summary>The number of a kind (-1: nothing of it is seen from far off), and the square meters of petals on one plant of it.</summary>
        public static int Of(string name) => Array.FindIndex(Kinds, k => k.name == name);
        public static float Area(int kind) => Kinds[kind].area;

        [StructLayout(LayoutKind.Sequential)] public struct Spray { public Vector3 at; public uint own, tint, slope; public float need, wide; }
        /// <param name="need">Square meters of petals that grow there.</param>
        /// <param name="near">How far the whole plants of this place reach.</param>
        public static Spray Make(int kind, Vector3 at, float need, float wide, bool big, float near, float luck, float sx, float sz, Color32 tint)
        {
            uint B(float f) => (uint)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255); uint H(float f) => (uint)Mathf.Clamp(Mathf.RoundToInt((f * 0.125f + 0.5f) * 65535f), 0, 65535);
            return new Spray { at = at, own = (uint)kind | B(luck) << 8 | B(near / 100f) << 16 | (big ? 255u << 24 : 0), tint = (uint)(tint.r | tint.g << 8 | tint.b << 16) | B(0.5f * (0.95f + 0.1f * luck)) << 24, slope = H(sx) | H(sz) << 16, need = need, wide = wide };
        }

        // ---- the squares: small sprays and wide ones
        const float Turn = 190f, TurnOver = 50f, End = 1000f; const int Heads = 16, HeadsFar = 12;
        sealed class Ring { public float cell, step, from, to; public int side, cap, slots, first; public bool big; public readonly Stack<int> free = new Stack<int>(); public readonly Dictionary<(int, int), Square> all = new Dictionary<(int, int), Square>(); }
        sealed class Square { public Ring ring; public int i, j, n, slot = -1; public Vector3 mid; public float r, d, seen; public Spray[] made; public Task job; public bool there; }
        static readonly Ring[] Rings = { new Ring { cell = 64, step = 2.4f, from = 0, to = Turn + TurnOver + 12, slots = 104 }, new Ring { cell = 224, step = 7f, from = Turn - 10, to = End + 30, slots = 132, big = true } };
        readonly List<Square> _want = new List<Square>(), _old = new List<Square>(); readonly Stack<Spray[]> _spare = new Stack<Spray[]>(); int _busy; Vector3 _at = Vector3.one * 1e7f, _was, _speed; float _next, _wasAt, _held; int _calls; readonly Plane[] _view = new Plane[6];
        Material _mat; Mesh _mesh; GraphicsBuffer _list, _args; GraphicsBuffer.IndirectDrawIndexedArgs[] _go; RenderParams _rp; static readonly int HeldId = Shader.PropertyToID("_SpHeld"), EyeId = Shader.PropertyToID("_TgFloraEye"); static readonly Comparison<Square> Nearer = (a, b) => a.d.CompareTo(b.d);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!On || One != null || !Blossoms.On || Town.Town.Blind || !SystemInfo.supportsIndirectArgumentsBuffer || SystemInfo.maxComputeBufferInputsVertex < 1) return; var sh = Resources.Load<Shader>("Shaders/BlossomSpray"); if (sh == null || !sh.isSupported) { Debug.LogWarning("[Sprays] the shader is missing or not for this graphics card: no flowers from afar"); return; }
            var g = new GameObject("Flowers from afar"); DontDestroyOnLoad(g); Works = true; One = g.AddComponent<Sprays>(); One.Ready(sh);
        }
        void Ready(Shader sh)
        {
            int at = 0; foreach (var r in Rings) { r.side = Mathf.CeilToInt(r.cell / r.step); r.cap = r.side * r.side; r.first = at; at += r.cap * r.slots; r.free.Clear(); r.all.Clear(); for (int i = r.slots - 1; i >= 0; i--) r.free.Push(i); }
            _list = new GraphicsBuffer(GraphicsBuffer.Target.Structured, at, 32); int most = Rings[0].slots + Rings[1].slots; _args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, most, GraphicsBuffer.IndirectDrawIndexedArgs.size); _go = new GraphicsBuffer.IndirectDrawIndexedArgs[most];
            // (a head and its stem, two triangles each; first the heads the wide ones have too)
            var v = new List<Vector3>(); var t = new List<int>(); for (int j = 0; j < Heads; j++) for (int s = 0; s < 2; s++) { int k = v.Count; float z = j + 32 * s; v.Add(new Vector3(-1, -1, z)); v.Add(new Vector3(1, -1, z)); v.Add(new Vector3(1, 1, z)); v.Add(new Vector3(-1, 1, z)); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            _mesh = new Mesh { name = "flowers from afar" }; _mesh.SetVertices(v); _mesh.SetTriangles(t, 0); _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f); _mesh.UploadMeshData(true);
            var kinds = new Vector4[72]; for (int i = 0; i < Kinds.Length; i++) { var k = Kinds[i]; kinds[i * 3] = new Vector4(k.tall, k.at, k.high, k.green); kinds[i * 3 + 1] = new Vector4(k.petals.r, k.petals.g, k.petals.b, 1); kinds[i * 3 + 2] = new Vector4(k.leaf.r, k.leaf.g, k.leaf.b, 1); }
            _mat = new Material(sh) { name = "flowers from afar" }; _mat.SetBuffer("_Sprays", _list); Shader.SetGlobalVectorArray("_SpKind", kinds); Shader.SetGlobalVector("_SpRange", new Vector4(Turn, TurnOver, End - 130, End)); Shader.SetGlobalVector(HeldId, Vector4.zero);
            _rp = new RenderParams(_mat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off };
        }
        void OnDestroy() { _list?.Dispose(); _args?.Dispose(); if (_mesh != null) Destroy(_mesh); if (_mat != null) Destroy(_mat); if (One == this) { One = null; Works = false; } }

        void LateUpdate() { using (Hitches.Took("flowers from afar")) After(); }
        void After()
        {
            if (Down.Shut || !BigLand.There || Ground.Field == null || !Ground.HasBig || Town.Town.One == null) return; var cam = Camera.main; if (cam == null) return; var eye = Fly.Drone.Eye; float now = Time.unscaledTime;
            // (as far as every whole plant is there the sprays may go; when that shrinks they are back at once, when it grows the new plants have a moment to come up first)
            float held = !Blossoms.Ready ? 0 : Mathf.Min(Meadow.Held, Vistas.Fields.Held); _held = held < _held ? held : Mathf.MoveTowards(_held, held, Time.unscaledDeltaTime * 90f); Shader.SetGlobalVector(HeldId, new Vector4(_held, 0, 0, 0)); Shader.SetGlobalVector(EyeId, eye);
            Take(); if ((eye - _at).sqrMagnitude > 36f || now > _next) { _at = eye; _next = now + 0.25f; Want(eye, now); }
            Draw(cam, eye);
        }
        void Want(Vector3 eye, float now)
        {
            float dt = now - _wasAt; if (dt > 0.05f) { var s = (eye - _was) / dt; _speed = s.sqrMagnitude > 150f * 150f ? Vector3.zero : Vector3.Lerp(_speed, s, 0.6f); _was = eye; _wasAt = now; } var ahead = eye + _speed * 2f; _want.Clear(); Vistas.LookUnder();
            foreach (var r in Rings)
            {
                int ci = Mathf.FloorToInt(eye.x / r.cell), cj = Mathf.FloorToInt(eye.z / r.cell), q = Mathf.CeilToInt(r.to / r.cell) + 1; float up = Mathf.Max(0, eye.y - Ground.Field.At(eye.x, eye.z) - 60f);
                for (int j = cj - q; j <= cj + q; j++) for (int i = ci - q; i <= ci + q; i++)
                {
                    float x0 = i * r.cell, z0 = j * r.cell; float D(Vector3 p) { float dx = Mathf.Max(0, Mathf.Abs(p.x - x0 - r.cell / 2) - r.cell / 2), dz = Mathf.Max(0, Mathf.Abs(p.z - z0 - r.cell / 2) - r.cell / 2); return Mathf.Sqrt(dx * dx + dz * dz + up * up); } float d = Mathf.Min(D(eye), D(ahead)); if (d > r.to) continue;
                    if (r.from > 0) { float fx = Mathf.Abs(eye.x - x0 - r.cell / 2) + r.cell / 2, fz = Mathf.Abs(eye.z - z0 - r.cell / 2) + r.cell / 2; if (fx * fx + fz * fz < (r.from - 60) * (r.from - 60) && up < 1) continue; }
                    if (!r.all.TryGetValue((i, j), out var s)) { s = new Square { ring = r, i = i, j = j, mid = new Vector3(x0 + r.cell / 2, 0, z0 + r.cell / 2), r = r.cell * 0.75f }; r.all[(i, j)] = s; } s.seen = now; s.d = d; if (!s.there && s.job == null) _want.Add(s);
                }
                _old.Clear(); foreach (var s in r.all.Values) if (now - s.seen > 4f && s.job == null) _old.Add(s); foreach (var s in _old) { if (s.slot >= 0) r.free.Push(s.slot); r.all.Remove((s.i, s.j)); }
            }
            _want.Sort(Nearer); Dig();
        }
        // (three at a time; the nearest that isn't there yet)
        void Dig() { int k = 0; while (_busy < 3 && k < _want.Count) { var s = _want[k++]; if (s.there || s.job != null) continue; _busy++; s.made = _spare.Count > 0 ? _spare.Pop() : new Spray[Math.Max(Rings[0].cap, Rings[1].cap)]; s.job = Begin(s, Ground.Field); _jobs.Add(s); } }
        readonly List<Square> _jobs = new List<Square>();
        static Task Begin(Square s, GroundField F) => Task.Run(() => s.n = Vistas.Sprinkle(F, s.i * s.ring.cell, s.j * s.ring.cell, s.ring.cell, s.ring.step, s.ring.big, s.made, out s.mid.y, out s.r));
        void Take()
        {
            bool some = false; for (int k = _jobs.Count - 1; k >= 0; k--)
            {
                var s = _jobs[k]; if (!s.job.IsCompleted) continue; _jobs.RemoveAt(k); _busy--; some = true; if (s.job.IsFaulted) { Debug.LogError("[Sprays] " + s.job.Exception.GetBaseException()); s.n = 0; } s.job = null; s.there = true;
                if (s.n > 0 && s.ring.free.Count > 0) { s.slot = s.ring.free.Pop(); _list.SetData(s.made, 0, s.ring.first + s.slot * s.ring.cap, s.n); } else s.n = 0; _spare.Push(s.made); s.made = null;
            }
            if (some) Dig();
        }
        void Draw(Camera cam, Vector3 eye)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, _view); bool all = Fly.Drone.Full || Camera.allCamerasCount > 1; _calls = 0;
            foreach (var r in Rings) foreach (var s in r.all.Values)
            {
                if (s.slot < 0) continue; float d = (s.mid - eye).magnitude; if (d - s.r > r.to || d + s.r < r.from) continue; if (!all) { bool seen = true; for (int k = 0; k < 4 && seen; k++) seen = _view[k].GetDistanceToPoint(s.mid) > -s.r - 3f; if (!seen) continue; }
                _go[_calls++] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = (uint)((r.big ? HeadsFar : Heads) * 12), instanceCount = (uint)s.n, startIndex = 0, baseVertexIndex = 0, startInstance = (uint)(r.first + s.slot * r.cap) };
            }
            if (_calls == 0) return; _args.SetData(_go, 0, 0, _calls); _rp.worldBounds = new Bounds(eye, Vector3.one * 2300f); Graphics.RenderMeshIndirect(_rp, _mesh, _args, _calls);
        }
        /// <summary>For the tests.</summary>
        public string Shown() { int n = 0, k = 0; foreach (var r in Rings) foreach (var s in r.all.Values) { k++; n += s.n; } return $"{n} sprays of flowers in {k} squares, {_calls} drawn, {_busy} being made, whole plants as far as {_held:0} m"; }
    }

    public static partial class Vistas
    {
        /// <summary>The sprays of one square (on another thread): how many. At every spot: how many square meters of petals the plants have that stand there when one comes near, and which are they.</summary>
        internal static int Sprinkle(GroundField F, float x0, float z0, float wide, float step, bool big, Sprays.Spray[] into, out float mid, out float r)
        {
            // (a little more than there is: from low down one sees them from the side, one behind the other)
            const float More = 1.35f, MoreDrift = 3f; int side = Mathf.CeilToInt(wide / step), n = 0; float cell = wide / side, room = cell * cell, low = 1e9f, high = -1e9f; uint seed = big ? 40u : 0; var w = new float[BigLand.Kinds]; var d = new float[Meadow.Many]; var white = new Color32(255, 255, 255, 255);
            var near = _drifts.FindAll(q => { float R = Mathf.Max(q.a, q.b) * 1.3f; return q.at.x + R > x0 && q.at.x - R < x0 + wide && q.at.y + R > z0 && q.at.y - R < z0 + wide; }); int marram = Sprays.Of("marram"), clover = Sprays.Of("clover");
            for (int j = 0; j < side; j++) for (int i = 0; i < side; i++)
            {
                int gi = Mathf.FloorToInt(x0 / cell + 0.5f) + i, gj = Mathf.FloorToInt(z0 / cell + 0.5f) + j; float R(uint k) => Flora.Rnd(gi, gj, k + seed); float x = x0 + (i + R(901)) * cell, z = z0 + (j + R(902)) * cell, y, need = 0, reach = 62f; int kind = -1; var tint = white; bool own = BigLand.Own(x, z) > 0.5f;
                // a drift
                Drift best = null; float most = 0.03f; Bloom look = null; foreach (var q in near) { float dx = x - q.at.x, dz = z - q.at.y, R1 = Mathf.Max(q.a, q.b) * 1.3f; if (dx * dx + dz * dz > R1 * R1) continue; var k = Of(q.kind); float s = Share(q, x, z, k); if (s > most) { most = s; best = q; look = k; } }
                y = own ? Rail.GroundAt(x, z) : F.At(x, z); if (y < TownPlan.Sea + 0.6f && !(own && TownPlan.Inland(new Vector2(-x, -z)))) continue;
                if (best != null && _under != null && _under.Free(x, z, 0.3f, out _))
                {
                    bool guest = R(903) < Mathf.Lerp(0.20f, 0.08f, most); kind = Sprays.Of(guest ? look.guests[Mathf.Min(look.guests.Length - 1, (int)(R(904) * look.guests.Length))] : look.plant); if (kind >= 0) need = most / (look.step * look.step) * Sprays.Area(kind) * 0.9f; reach = 80f;
                    if (!guest && best.kind == "lupin") tint = Lupins[Mathf.Clamp((int)((0.5f + 0.75f * BigLand.Noise(x / 5.5f, z / 5.5f, 5801 + (uint)best.seed) + 0.30f * (R(905) - 0.5f)) * Lupins.Length), 0, Lupins.Length - 1)];
                }
                else if (own) { if (_under == null) continue; float p = CityPetals(x, z, out string plant, out tint); if (p > 0.04f && _under.Free(x, z, 0.4f, out _)) { kind = Sprays.Of(plant); need = p * CityThick * Sprays.Area(kind); reach = 55f; } }
                else
                {
                    need = Meadow.Petals(F, x, z, R(906), w, d, out kind, out bool sandy);
                    if (sandy && kind < 0) { float up = y - TownPlan.Sea; if (up > 1.25f && up < 7f) { float dune = Dune(x, z, up); if (dune > 0.05f && Bare(x, z, out _, out _, F)) { kind = marram; need = 0.34f * dune / (0.62f * 0.62f) * Sprays.Area(marram); } } }
                }
                if (!big && need < 0.004f && (kind < 0 || need <= 0)) { float c = CloverAt(x, z); if (c > 0.15f && _under != null) { if (!own) { BigLand.Shares(x, z, w); if (w[(int)BigLand.Kind.farm] + w[(int)BigLand.Kind.city] + 0.8f * w[(int)BigLand.Kind.isle] < 0.5f) continue; } if (_under.Free(x, z, 0.2f, out _)) { kind = clover; need = 1.6f * c * Sprays.Area(clover); reach = 38f; tint = white; } } }
                if (kind < 0 || need < 0.0008f) continue; const float e = 1.2f; float H(float a, float b) => own ? Rail.GroundAt(a, b) : F.At(a, b); float sx = (H(x + e, z) - H(x - e, z)) / (2 * e), sz = (H(x, z + e) - H(x, z - e)) / (2 * e);
                into[n++] = Sprays.Make(kind, new Vector3(x, y, z), Mathf.Min(need * (best != null ? MoreDrift : More), 0.55f) * room, cell * 0.60f, big, reach, R(907), Mathf.Clamp(sx, -1.5f, 1.5f), Mathf.Clamp(sz, -1.5f, 1.5f), tint); low = Mathf.Min(low, y); high = Mathf.Max(high, y);
            }
            mid = n > 0 ? (low + high) / 2 : 0; r = n > 0 ? Mathf.Sqrt(wide * wide / 2 + (high - low) * (high - low) / 4) + cell + 2f : 0; return n;
        }
    }
}
