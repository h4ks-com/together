using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The drifts of heather and meadow flowers along the railway, with bare green between them. Close by they are flowers, every one of them whole (Blossoms),
    /// with a few of other kinds mingled in, thinner and thinner toward the edge; from far off a soft cloth of their colors that lies over the ground, and the
    /// one comes in as the other goes. Where each stands follows from the place alone, so that it is the same for everybody. Never on rails, roads, paths,
    /// water, paving, or in a town.
    /// </summary>
    public static partial class Vistas
    {
        /// <summary>One sort of drift: its flowers, which others mingle with them, how close they stand (meters), and its colors from afar (cover: how much of the green they hide).</summary>
        sealed class Bloom { public string plant; public string[] guests; public float step, tall, cover, gaps = 0.35f, small = 0.80f, big = 1.16f; public Color green, a, b, c; }
        static Bloom Of(string k)
        {
            switch (k)
            {
                case "heather": return new Bloom { plant = "heather", guests = new[] { "heather" }, step = 0.60f, tall = 0.42f, cover = 0.86f, gaps = 0, green = Hex(0x66693f), a = Hex(0x8c5596), b = Hex(0xb077b8), c = Hex(0xd3a0d2) };
                case "lupin": return new Bloom { plant = "lupins", guests = new[] { "daisies", "golds", "buttercups" }, step = 0.54f, tall = 0.86f, cover = 0.66f, green = Hex(0x5f8f44), a = Hex(0x7a70cc), b = Hex(0xa287d4), c = Hex(0xd294c0) };
                case "poppy": return new Bloom { plant = "poppies", guests = new[] { "cornflowers", "daisies", "cornflowers" }, step = 0.47f, tall = 0.50f, cover = 0.50f, gaps = 0.90f, small = 0.58f, big = 1.24f, green = Hex(0x66913f), a = Hex(0xd53f28), b = Hex(0xe6553a), c = Hex(0xf07b57) };
                case "gold": return new Bloom { plant = "golds", guests = new[] { "daisies", "poppies", "cornflowers" }, step = 0.47f, tall = 0.46f, cover = 0.60f, green = Hex(0x6b963f), a = Hex(0xeca526), b = Hex(0xf8c53a), c = Hex(0xfbdc6a) };
                case "daisy": return new Bloom { plant = "daisies", guests = new[] { "buttercups", "cornflowers", "poppies" }, step = 0.47f, tall = 0.42f, cover = 0.56f, green = Hex(0x6a9445), a = Hex(0xf3efdf), b = Hex(0xfaf6ea), c = Hex(0xf3e2a8) };
                default: return new Bloom { plant = "cornflowers", guests = new[] { "daisies", "poppies", "golds" }, step = 0.47f, tall = 0.50f, cover = 0.58f, green = Hex(0x628c48), a = Hex(0x4a6bd8), b = Hex(0x6c8eee), c = Hex(0xa7a2f0) };
            }
        }
        /// <summary>What colors lupins come in; they keep together in patches.</summary>
        static readonly Color32[] Lupins = { new Color32(0x8f, 0x86, 0xf4, 255), new Color32(0xb7, 0x9f, 0xf8, 255), new Color32(0x92, 0xa8, 0xff, 255), new Color32(0xa9, 0x7c, 0xe8, 255), new Color32(0xf3, 0xa4, 0xde, 255), new Color32(0xff, 0xd2, 0xe6, 255) };

        /// <summary>How much of a drift is at a spot: 1 in its heart, uneven toward its edge, 0 outside; it follows no outline one could name.
        /// Where its kind leaves gaps, the green stands between its flowers: open spots of two to seven meters, wider and more of them toward its edge, where only single flowers are left.</summary>
        static float Share(Drift d, float x, float z, Bloom k)
        {
            float dx = x - d.at.x, dz = z - d.at.y, c = Mathf.Cos(d.turn), s = Mathf.Sin(d.turn), u = (dx * c + dz * s) / d.a, v = (-dx * s + dz * c) / d.b, e = Mathf.Sqrt(u * u + v * v); if (e > 1.25f) return 0;
            float n = 0.5f + 0.5f * BigLand.Noise(x / 11f, z / 11f, 5501 + (uint)d.seed), f = 0.5f + 0.5f * BigLand.Noise(x / 4.1f, z / 4.1f, 5601); float s_ = Mathf.Clamp01((1.05f - e + (n - 0.5f) * 1.1f + (f - 0.5f) * 0.35f) * Mathf.Lerp(3.2f, 1.7f, k.gaps)) * d.much; if (k.gaps <= 0 || s_ <= 0) return s_;
            float open = 0.5f + 0.62f * BigLand.Noise(x / 7.3f, z / 7.3f, 5611 + (uint)d.seed) + 0.42f * BigLand.Noise(x / 2.4f, z / 2.4f, 5612) - 0.22f * Mathf.Clamp01(e - 0.35f); return s_ * Mathf.Lerp(1f, 0.04f + 0.96f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.26f, 0.74f, open)), k.gaps);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BeginFields() { if (!On || !There || Fields.One != null || _drifts.Count == 0 || Town.Town.Blind) return; var g = new GameObject("Vista flowers"); UnityEngine.Object.DontDestroyOnLoad(g); g.AddComponent<Fields>(); }

        [DefaultExecutionOrder(9001)]
        public sealed class Fields : MonoBehaviour
        {
            public static Fields One { get; private set; }
            /// <summary>How far the single flowers go; where the cloth comes in under them; how far off it is seen (meters).</summary>
            const float Reach = 80f, From = 24f, To = 58f, Gone = 1100f; const float Sq = 22f;
            sealed class Cloth { public Drift d; public Vector3 foot; public float r; public Mesh mesh; public MaterialPropertyBlock block; public Vector3[] v; public Color32[] c; public int[] t; }
            sealed class Square { public Drift d; public float x0, z0; public Vector3 mid; public Task<Blossoms.Bed> job; public Blossoms.Bed bed; public bool none; }
            readonly List<Cloth> _cloths = new List<Cloth>(); readonly List<Square> _squares = new List<Square>(); Material _mat; Soil _soil; int _busy; bool _ready, _asked, _single; readonly Plane[] _view = new Plane[6]; static readonly int GreenId = Shader.PropertyToID("_Green"), FarId = Shader.PropertyToID("_Far"), HomeId = Shader.PropertyToID("_TgHomeLand");
            /// <summary>As far as this from the eye (m) every flower of the drifts is planted.</summary>
            public static float Held { get; private set; } = 1000f;
            void Awake() { One = this; Held = 0; }

            IEnumerator Start()
            {
                while (!BigLand.There || Town.Town.One == null || !Flora.Ready) yield return null; var sh = Resources.Load<Shader>("Shaders/BlossomFar"); if (sh != null) _mat = new Material(sh) { name = "flowers from afar" };
                _soil = new Soil { town = Town.Town.One, home = Shader.GetGlobalVector(HomeId) };
                foreach (var d in _drifts)
                {
                    var job = Task.Run(() => Weave(d, _soil)); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogError("[Vistas] a drift: " + job.Exception.GetBaseException()); continue; } var q = job.Result; if (q.t.Length == 0) continue;
                    q.mesh = new Mesh { name = "flowers from afar", indexFormat = q.v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = q.v, colors32 = q.c, triangles = q.t }; q.mesh.RecalculateNormals(); q.mesh.RecalculateBounds(); q.r = q.mesh.bounds.extents.magnitude; q.mesh.UploadMeshData(true); q.v = null; q.c = null; q.t = null; q.block = new MaterialPropertyBlock(); q.block.SetColor(GreenId, Of(d.kind).green); _cloths.Add(q);
                    float R = Mathf.Max(d.a, d.b) * 1.25f; for (int j = Mathf.FloorToInt((d.at.y - R) / Sq); j <= Mathf.FloorToInt((d.at.y + R) / Sq); j++) for (int i = Mathf.FloorToInt((d.at.x - R) / Sq); i <= Mathf.FloorToInt((d.at.x + R) / Sq); i++) _squares.Add(new Square { d = d, x0 = i * Sq, z0 = j * Sq, mid = new Vector3(i * Sq + Sq / 2, Rail.GroundAt(i * Sq + Sq / 2, j * Sq + Sq / 2), j * Sq + Sq / 2) }); yield return null;
                }
                _ready = true; Debug.Log($"[Vistas] {_cloths.Count} drifts of flowers in {_squares.Count} squares");
            }
            void OnDestroy() { foreach (var q in _cloths) Destroy(q.mesh); if (_mat != null) Destroy(_mat); if (One == this) { One = null; Held = 1000f; } }

            /// <summary>The color of a drift's flowers in the green round them, no more than a breath of it: they stand there themselves (Sprays). Without those it is one soft cloth over the ground, highest in its heart, sunk under the grass at its edge.</summary>
            static Cloth Weave(Drift d, Soil soil)
            {
                const float Step = 1.1f; var k = Of(d.kind); float R = Mathf.Max(d.a, d.b) * 1.25f; int n = Mathf.CeilToInt(R * 2 / Step) + 1; var q = new Cloth { d = d, foot = new Vector3(d.at.x, Rail.GroundAt(d.at.x, d.at.y), d.at.y) }; var much = new float[n * n]; var v = new List<Vector3>(); var c = new List<Color32>(); var t = new List<int>(); var at = new int[n * n]; var spot = new Vector2[n * n];
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int g = j * n + i; at[g] = -1; var p = spot[g] = new Vector2(d.at.x - R + (i + 0.7f * (Flora.Rnd(i, j, 811 + (uint)d.seed) - 0.5f)) * Step, d.at.y - R + (j + 0.7f * (Flora.Rnd(i, j, 812 + (uint)d.seed) - 0.5f)) * Step); float s = Share(d, p.x, p.y, k); much[g] = s > 0.01f && soil.Free(p.x, p.y, 0.5f, out _) ? s : 0; }
                int V(int g)
                {
                    if (at[g] >= 0) return at[g]; var p = spot[g]; float s = much[g], y = Rail.GroundAt(p.x, p.y), hue = Mathf.Clamp01(0.5f + 0.62f * BigLand.Noise(p.x / 6.3f, p.y / 6.3f, 5701 + (uint)d.seed) + 0.5f * (Flora.Rnd(g, d.seed, 815) - 0.5f)), up = k.tall * (0.30f + 0.42f * s) * (0.82f + 0.36f * Flora.Rnd(g, d.seed, 814));
                    var o = Mix(Mix(k.a, k.b, hue * 1.6f), k.c, hue * 1.6f - 0.85f); o.a = s * k.cover * (Sprays.Works ? 0.36f : 1f); v.Add(new Vector3(p.x, Mathf.Lerp(y - 0.35f, y + up, Mathf.SmoothStep(0, 1, s * 2.4f)), p.y) - q.foot); c.Add(o); return at[g] = v.Count - 1;
                }
                for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++)
                {
                    int a = j * n + i, b = a + 1, e = a + n, f = e + 1; if (much[a] + much[b] + much[e] + much[f] < 0.02f) continue; int A = V(a), B = V(b), E = V(e), F = V(f);
                    if (((i + j) & 1) == 0) { t.Add(A); t.Add(E); t.Add(B); t.Add(B); t.Add(E); t.Add(F); } else { t.Add(A); t.Add(E); t.Add(F); t.Add(A); t.Add(F); t.Add(B); }
                }
                q.v = v.ToArray(); q.c = c.ToArray(); q.t = t.ToArray(); return q;
            }

            /// <summary>The single flowers of one square (on another thread).</summary>
            static Blossoms.Bed Sow(Square q, Soil soil)
            {
                var d = q.d; var k = Of(d.kind); int first = Blossoms.Shapes(k.plant, out int many); if (first < 0) return null; var guests = new (int first, int many)[k.guests.Length]; for (int i = 0; i < guests.Length; i++) { int f = Blossoms.Shapes(k.guests[i], out int m); guests[i] = (f, m); }
                var bed = new Blossoms.Sowing(); int n = Mathf.CeilToInt(Sq / k.step) + 1, i0 = Mathf.FloorToInt(q.x0 / k.step), j0 = Mathf.FloorToInt(q.z0 / k.step); var white = new Color32(255, 255, 255, 255); const float e = 0.6f;
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    int gi = i0 + i, gj = j0 + j; float R(uint w) => Flora.Rnd(gi, gj, w); float x = (gi + R(821)) * k.step, z = (gj + R(822)) * k.step; if (x < q.x0 || z < q.z0 || x >= q.x0 + Sq || z >= q.z0 + Sq) continue; float s = Share(d, x, z, k); if (R(823) > s || !soil.Free(x, z, 0.25f, out float y)) continue;
                    // (other kinds: a few everywhere, more of them toward the edge)
                    bool guest = R(825) < Mathf.Lerp(0.20f, 0.08f, s); var g = guest ? guests[Mathf.Min(guests.Length - 1, (int)(R(826) * guests.Length))] : (first, many); if (g.Item1 < 0) g = (first, many); int shape = g.Item1 + Mathf.Min(g.Item2 - 1, (int)(R(827) * g.Item2));
                    var tint = white; if (!guest && d.kind == "lupin") tint = Lupins[Mathf.Clamp((int)((0.5f + 0.75f * BigLand.Noise(x / 5.5f, z / 5.5f, 5801 + (uint)d.seed) + 0.30f * (R(828) - 0.5f)) * Lupins.Length), 0, Lupins.Length - 1)];
                    float sx = (Rail.GroundAt(x + e, z) - Rail.GroundAt(x - e, z)) / (2 * e), sz = (Rail.GroundAt(x, z + e) - Rail.GroundAt(x, z - e)) / (2 * e), size = Mathf.Lerp(k.small, k.big, R(829)) * Mathf.Lerp(0.84f, 1.03f, s); bed.Add(shape, new Vector3(x, y - 0.012f, z), R(824) * 6.2832f, size, R(830), R(831), tint, 0.93f + 0.14f * R(832), Mathf.Clamp(sx, -1.2f, 1.2f), Mathf.Clamp(sz, -1.2f, 1.2f), Reach);
                }
                return Blossoms.Lay(bed, 5.5f);
            }

            void LateUpdate() { using (Hitches.Took("vista flowers")) After(); }
            void After()
            {
                if (_cloths.Count == 0 || Down.Shut) return; var cam = Camera.main; if (cam == null) return; var eye = Fly.Drone.Eye; bool all = Fly.Drone.Full || Camera.allCamerasCount > 1; if (!all) GeometryUtility.CalculateFrustumPlanes(cam, _view);
                if (!_asked || _single != Blossoms.Works) { _asked = true; _single = Blossoms.Works; if (_mat != null) _mat.SetVector(FarId, new Vector4(_single ? From : -2, _single ? To : -1, Gone * 0.8f, Gone)); }
                if (_mat != null) foreach (var q in _cloths)
                {
                    float d = (q.foot - eye).magnitude; if (d - q.r > Gone || _single && d + q.r < From) continue; if (!all) { bool seen = true; for (int k = 0; k < 6 && seen; k++) seen = _view[k].GetDistanceToPoint(q.foot) > -q.r - 2f; if (!seen) continue; }
                    Graphics.RenderMesh(new RenderParams(_mat) { matProps = q.block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }, q.mesh, 0, Matrix4x4.Translate(q.foot));
                }
                if (!_ready || !Blossoms.Ready) return; float dt = Time.unscaledTime - _wasAt; if (dt > 0.1f) { var v = (eye - _was) / dt; _speed = v.sqrMagnitude > 150f * 150f ? Vector3.zero : Vector3.Lerp(_speed, v, 0.6f); _was = eye; _wasAt = Time.unscaledTime; }
                // (nearest first, three at a time, and ahead of whoever flies: when they land it all stands there already)
                for (int i = _digs.Count - 1; i >= 0; i--) { var q = _digs[i]; if (!q.job.IsCompleted) continue; if (q.job.IsFaulted) { Debug.LogError("[Vistas] " + q.job.Exception.GetBaseException()); q.none = true; } else { q.bed = q.job.Result; if (q.bed == null) q.none = true; else Blossoms.One.Add(q.bed); } q.job = null; _digs.RemoveAt(i); _busy--; }
                var ahead = eye + Vector3.ClampMagnitude(_speed * 2f, 60f); float held = 1000f; Square want = null; float best = Reach + 40f;
                for (int i = 0; i < _squares.Count; i++) { var q = _squares[i]; if (q.none) continue; float d = (q.mid - eye).magnitude - Sq * 0.71f; if (q.bed != null) { if (d > Reach + 130f) { Blossoms.One.Remove(q.bed); q.bed = null; } continue; } if (d < held) held = d; if (q.job != null) continue; d = Mathf.Min(d, (q.mid - ahead).magnitude - Sq * 0.71f); if (d < best) { best = d; want = q; } }
                Held = Mathf.Max(0, held); if (want != null && _busy < 3) { _busy++; want.job = Begin(want, _soil); _digs.Add(want); }
            }
            readonly List<Square> _digs = new List<Square>(); Vector3 _was, _speed; float _wasAt;
            // (by itself, so that asking every frame costs no memory)
            static Task<Blossoms.Bed> Begin(Square q, Soil soil) => Task.Run(() => Sow(q, soil));
        }
    }
}
