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
    /// thread as you come; at the edge of what is there it grows up out of the ground, so nothing pops in.
    /// </summary>
    [DefaultExecutionOrder(9001)]
    public sealed class Meadow : MonoBehaviour
    {
        public static Meadow One { get; private set; }
        public static void Begin(Transform under) { if (One != null || !BigLand.There || Town.Town.Blind) return; var go = new GameObject("Meadows"); go.transform.SetParent(under, false); One = go.AddComponent<Meadow>(); }

        /// <summary>One kind of plant: how many to a square metre in each kind of country, how it keeps to patches, where it may be.</summary>
        sealed class Sp { public string id; public float[] n = new float[BigLand.Kinds]; public float drift, wide = 14f, lo = 0.75f, hi = 1.3f, shade = -1; public bool wet, afloat, snow, sand; public Forest.Part part; public float tall; public int index; }
        static readonly List<Sp> _all = new List<Sp>();
        static Sp Add(string id, string grows, float drift = 0.5f, Action<Sp> more = null)
        {
            var s = new Sp { id = id, drift = drift, index = _all.Count }; foreach (var part in grows.Split(',')) { var w = part.Trim().Split(' '); s.n[(int)Enum.Parse(typeof(BigLand.Kind), w[0])] = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture); }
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
        }

        // ------------------------------------------------------------------ squares

        public const float Cell = 16f; public static float Reach = 62f; const float Close = 27f, Step = 0.60f; const int Try = 27;      // (27 x 0.5926 m = 16 m)
        sealed class Square { public GameObject go; public Mesh mesh; public bool far, building; public float seen; public int tris; public bool none; }
        readonly Dictionary<(int, int, bool), Square> _sq = new Dictionary<(int, int, bool), Square>(); Material _mat; bool _ready; int _jobs; Vector3 _eye = Vector3.one * 1e7f; float _next;

        IEnumerator Start()
        {
            foreach (var s in _all) { s.part = Forest.Read(s.id) ?? Blades(s); s.tall = s.part != null ? s.part.tall : 0; yield return null; }
            _mat = new Material(Resources.Load<Shader>("Shaders/Meadow")) { name = "meadows" }; while (!BigWater.Lend(_mat)) yield return null; _mat.SetVector("_Reach", new Vector4(Reach - 14f, Reach - 1.5f, 15f, Close - 1.5f)); _ready = true;
        }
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
        void LateUpdate()
        {
            if (!_ready || Ground.Field == null || !Ground.HasBig) return; var eye = Together.Fly.Drone.Eye; Shader.SetGlobalVector(EyeId, eye);
            if ((eye - _eye).sqrMagnitude < 4f && Time.unscaledTime < _next) return; _eye = eye; _next = Time.unscaledTime + 0.25f; float now = Time.unscaledTime;
            // (high up in the air there is no seeing it)
            float up = eye.y - Ground.Field.At(eye.x, eye.z); int r = up > Reach || Down.Shut ? -1 : Mathf.CeilToInt(Reach / Cell), ci = Mathf.FloorToInt((eye.x - BigLand.X0) / Cell), cj = Mathf.FloorToInt((eye.z - BigLand.Z0) / Cell);
            var want = new List<(float d, int i, int j, bool far)>();
            for (int j = cj - r; j <= cj + r; j++) for (int i = ci - r; i <= ci + r; i++)
            {
                float x0 = BigLand.X0 + i * Cell, z0 = BigLand.Z0 + j * Cell, dx = Mathf.Max(0, Mathf.Abs(eye.x - x0 - Cell / 2) - Cell / 2), dz = Mathf.Max(0, Mathf.Abs(eye.z - z0 - Cell / 2) - Cell / 2), d = Mathf.Sqrt(dx * dx + dz * dz); if (d > Reach) continue;
                if (BigLand.Own(x0, z0) > 0.65f && BigLand.Own(x0 + Cell, z0 + Cell) > 0.65f) continue; want.Add((d, i, j, d > Close));
            }
            want.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var (d, i, j, far) in want)
            {
                var key = (i, j, far); if (!_sq.TryGetValue(key, out var s)) { if (_jobs >= 6) continue; s = new Square { far = far, building = true }; _sq[key] = s; _jobs++; StartCoroutine(Make(s, i, j)); }
                s.seen = now; if (s.building) { if (_sq.TryGetValue((i, j, !far), out var o) && !o.building) { o.seen = now; Show(o, true); } continue; }
                Show(s, true); if (_sq.TryGetValue((i, j, !far), out var other)) Show(other, false);
            }
            List<(int, int, bool)> gone = null; foreach (var kv in _sq) if (kv.Value.seen < now) { Show(kv.Value, false); if (!kv.Value.building && now - kv.Value.seen > 6f) (gone ??= new List<(int, int, bool)>()).Add(kv.Key); }
            if (gone != null) foreach (var k in gone) { var s = _sq[k]; if (s.go != null) Destroy(s.go); if (s.mesh != null) Destroy(s.mesh); _sq.Remove(k); }
        }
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
            s.mesh = m; s.tris = t.Length / 3; s.go = new GameObject("meadow"); s.go.transform.SetParent(transform, false); s.go.transform.position = new Vector3(BigLand.X0 + i * Cell, 0, BigLand.Z0 + j * Cell); s.go.AddComponent<MeshFilter>().sharedMesh = m; var r = s.go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; s.go.SetActive(false); _next = 0;
        }
        static uint Pack(Vector3 n) { uint B(float f) => (uint)(sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1, 1) * 127) & 0xff; return B(n.x) | B(n.y) << 8 | B(n.z) << 16; }
        static float Drift(float x, float z, float wide, uint seed) { float n = Mathf.Clamp01(0.5f + 0.68f * BigLand.Noise(x / wide, z / wide, seed)); return n * n * (3 - 2 * n); }

        /// <summary>One square's plants as one mesh (on another thread).</summary>
        static (Vx[], int[], Bounds) Grow(GroundField F, int ci, int cj, bool far)
        {
            float x0 = BigLand.X0 + ci * Cell, z0 = BigLand.Z0 + cj * Cell; var v = new List<Vx>(16000); var t = new List<int>(40000); var w = new float[BigLand.Kinds]; var d = new float[_all.Count]; Vector3 lo = Vector3.one * 1e9f, hi = -lo; bool lined = BigLand.Lined(x0 + 1, z0 + 1) || BigLand.Lined(x0 + Cell - 1, z0 + Cell - 1) || BigLand.Lined(x0 + 1, z0 + Cell - 1) || BigLand.Lined(x0 + Cell - 1, z0 + 1);
            const float step = Cell / Try;
            for (int b = 0; b < Try; b++) for (int a = 0; a < Try; a++)
            {
                int gi = ci * Try + a, gj = cj * Try + b; float keep = Flora.Rnd(gi, gj, 41); bool few = keep > 0.36f; if (far && few) continue;
                float x = x0 + (a + Flora.Rnd(gi, gj, 42)) * step, z = z0 + (b + Flora.Rnd(gi, gj, 43)) * step; if (BigLand.Own(x, z) > 0.5f) continue;
                float river = lined ? BigLand.RiverOut(x, z) : 99f; if (lined && (BigLand.RoadOut(x, z) < 0.12f + 0.5f * Flora.Rnd(gi, gj, 44) || BigLand.TrailOut(x, z) < -0.75f + 0.8f * Flora.Rnd(gi, gj, 44) || BigLand.UnderBridge(x, z))) continue; if (Shrines.On(x, z, -0.9f)) continue;
                float y = F.At(x, z), e = 0.6f; if (y < TownPlan.Sea + 0.5f) continue; float sx = F.At(x + e, z) - F.At(x - e, z), sz = F.At(x, z + e) - F.At(x, z - e), level = 2 * e / Mathf.Sqrt(4 * e * e + sx * sx + sz * sz); if (level < 0.79f) continue;
                // water: how high it stands over this spot (under 0: how far below)
                float over = -9f, top = 0; var lake = BigLand.LakeAt(x, z); if (lake != null) { over = lake.y - y; top = lake.y; } if (river < 0.3f && BigLand.RiverAt(x, z, out float rs, out _, out _)) { over = Mathf.Max(over, rs - y); top = Mathf.Max(top, rs); } bool edge = over > -0.45f && over < 0.55f || river < 1.6f && over < 0.55f;
                BigLand.Shares(x, z, w); float all = 0; for (int q = 0; q < BigLand.Kinds; q++) { w[q] = w[q] * w[q] * w[q]; all += w[q]; } if (all <= 0) continue; for (int q = 0; q < BigLand.Kinds; q++) w[q] /= all; var cover = BigLand.CoverAt(x, z); float sum = 0;
                for (int k = 0; k < _all.Count; k++)
                {
                    var s = _all[k]; d[k] = 0; if (s.part == null) continue; if (s.afloat ? over < 0.3f || over > 1.8f : s.wet ? !edge : over > 0.02f) continue; if (s.snow != cover.x > 0.42f && !(s.snow && cover.x > 0.15f)) continue; if (!s.sand && cover.z > 0.45f && !s.afloat) continue; if (s.shade > 0 && cover.y < s.shade) continue;
                    float n = 0; for (int q = 0; q < BigLand.Kinds; q++) n += w[q] * s.n[q]; if (n <= 0) continue; if (s.drift > 0) n *= Mathf.Lerp(1f, Mathf.Clamp(Drift(x, z, s.wide, 700 + (uint)k * 13) * 4.6f - 1.6f, 0f, 2.4f), s.drift); d[k] = n; sum += n;
                }
                if (Flora.Rnd(gi, gj, 45) >= sum * step * step) continue; float pick = Flora.Rnd(gi, gj, 46) * sum; int got = -1; for (int k = 0; k < _all.Count; k++) { if (d[k] <= 0) continue; got = k; pick -= d[k]; if (pick <= 0) break; } if (got < 0) continue;
                var sp = _all[got]; var part = sp.part; float size = Mathf.Lerp(sp.lo, sp.hi, Flora.Rnd(gi, gj, 47)) * (far ? 1.18f : 1f), yaw = Flora.Rnd(gi, gj, 48) * 6.2832f, sn = Mathf.Sin(yaw), cs = Mathf.Cos(yaw), tall = part.tall * size; float ky = sp.afloat ? 0 : 1; byte mark = 0; var foot = new Vector3(x - x0, sp.afloat ? top + 0.02f : y, z - z0);
                float shade = 0.92f + 0.14f * Flora.Rnd(gi, gj, 49); bool fewer = few && !far; ushort high = Mathf.FloatToHalf(tall); int k0 = v.Count;
                for (int q = 0; q < part.v.Length; q++)
                {
                    var p = part.v[q] * size; var r = new Vector3(p.x * cs + p.z * sn, p.y, -p.x * sn + p.z * cs); r.y -= ky * (r.x * -sx + r.z * -sz) / (2 * e); var n = part.n[q]; var c = part.c[q]; mark = c.a == 255 ? (byte)255 : fewer ? (byte)100 : (byte)0; var o = foot + r;
                    v.Add(new Vx { p = o, n = Pack(new Vector3(n.x * cs + n.z * sn, n.y, -n.x * sn + n.z * cs)), c = new Color32((byte)Mathf.Min(255, c.r * shade), (byte)Mathf.Min(255, c.g * shade), (byte)Mathf.Min(255, c.b * shade), mark), u = Mathf.FloatToHalf(part.uv[q].y), v = high }); lo = Vector3.Min(lo, o); hi = Vector3.Max(hi, o);
                }
                foreach (int q in part.t) t.Add(k0 + q);
            }
            var box = new Bounds(); if (v.Count > 0) box.SetMinMax(lo - Vector3.one * 0.6f, hi + Vector3.one * 0.6f); return (v.ToArray(), t.ToArray(), box);
        }
        /// <summary>For the tests.</summary>
        public string Shown() { int n = 0; long t = 0; foreach (var s in _sq.Values) if (s.go != null && s.go.activeSelf) { n++; t += s.tris; } return $"{n} squares of meadow, {t / 1000}k triangles, {_jobs} being made, {_sq.Count} kept"; }
    }
}
