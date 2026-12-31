using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>
    /// The smoke over the towns of the big land. Every chimney with a hearth under it smokes by the hour of the day its people live by: a
    /// thin line from a banked fire at night, thick at breakfast and at supper, from three in the morning at the
    /// baker's. A house that stands empty has a cold hearth, and one can see from the hill which those are.
    /// </summary>
    public sealed class TownSmoke : MonoBehaviour
    {
        public const int Puffs = 28, Most = 256; public const float Far = 1500f;
        sealed class Pot { public Vector3 at; public TownPlan.Building b; public int n; public float seed; }
        readonly List<Pot> _pots = new List<Pot>(); readonly float[] _now = new float[Most]; Material _mat; Mesh _mesh; Bounds _box; float _at; TownLay _lay; bool _ready;
        static readonly int PotId = Shader.PropertyToID("_Pot");
        /// <summary>How many chimneys there are, and how many smoke at this moment (for tests).</summary>
        public int Chimneys => _pots.Count; public int Smoking { get { int n = 0; for (int i = 0; i < _pots.Count; i++) if (_now[i] > 0.01f) n++; return n; } }
        public static readonly List<TownSmoke> All = new List<TownSmoke>();

        public static void Begin(Transform under, TownPlan plan)
        {
            foreach (var l in TownLays.All) { var g = new GameObject("Smoke over " + l.name); g.transform.SetParent(under, false); var me = g.AddComponent<TownSmoke>(); me._lay = l; All.Add(me); me.Find(plan); }
        }
        void OnDestroy() { All.Remove(this); if (_mesh != null) Destroy(_mesh); if (_mat != null) Destroy(_mat); }

        async void Find(TownPlan plan)
        {
            var mine = new List<TownPlan.Building>(); foreach (var b in plan.buildings) if (b.style == TownPlan.Style.shore && TownLays.At(-b.x, -b.y) == _lay) mine.Add(b.Copy());
            var found = await Task.Run(() =>
            {
                var l = new List<Pot>(); foreach (var b in mine)
                    try { var h = ShoreHouse.Make(b, 1, null, new Mason { dry = true }, false); int n = 0; var f = Opened.Frame(b); foreach (var q in h.flues) l.Add(new Pot { b = b, n = n++, at = f.MultiplyPoint3x4(q) + Vector3.down * 0.06f, seed = (b.seed * 37 % 101 + n * 23) % 101 / 101f }); }
                    catch (System.Exception e) { Debug.LogWarning("[Town] the chimneys of " + b.id + ": " + e.Message); }
                return l;
            });
            if (this == null) return; if (found.Count > Most) found.RemoveRange(Most, found.Count - Most); _pots.AddRange(found); _ready = true; Strengths(); Debug.Log($"[Town] {_pots.Count} chimneys over {_lay.name}"); if (Town.Blind || found.Count == 0) return;
            var sh = Resources.Load<Shader>("Shaders/Chimney"); if (sh == null) return; _mat = new Material(sh); int c = found.Count * Puffs; var p = new Vector3[c * 4]; var u = new Vector2[c * 4]; var u1 = new Vector2[c * 4]; var u2 = new Vector2[c * 4]; var col = new Color[c * 4]; var t = new int[c * 6];
            _box = new Bounds(found[0].at, Vector3.one); int k = 0;
            for (int j = Puffs - 1; j >= 0; j--) for (int i = 0; i < found.Count; i++, k++)
            {
                var q = found[i]; if (j == 0) _box.Encapsulate(q.at); var tone = q.b.kind == "bakehouse" ? new Color(0.90f, 0.88f, 0.86f, 1f) : Color.Lerp(new Color(0.74f, 0.75f, 0.80f, 1f), new Color(0.88f, 0.87f, 0.88f, 1f), q.seed);
                for (int e = 0; e < 4; e++) { int v = k * 4 + e; p[v] = q.at; u[v] = new Vector2(e == 0 || e == 3 ? -1 : 1, e < 2 ? -1 : 1); u1[v] = new Vector2(j / (float)Puffs, q.seed); u2[v] = new Vector2(i, 0); col[v] = tone; }
                int a = k * 6, w = k * 4; t[a] = w; t[a + 1] = w + 2; t[a + 2] = w + 1; t[a + 3] = w; t[a + 4] = w + 3; t[a + 5] = w + 2;
            }
            _box.Expand(new Vector3(36, 30, 36)); _mesh = new Mesh { name = "smoke of " + _lay.name, indexFormat = IndexFormat.UInt32 }; _mesh.vertices = p; _mesh.uv = u; _mesh.uv2 = u1; _mesh.uv3 = u2; _mesh.colors = col; _mesh.triangles = t; _mesh.bounds = _box; _mesh.UploadMeshData(true);
        }

        static float Hump(float t, float mid, float wide) { float d = Mathf.Abs(Mathf.Repeat(t - mid + 720f, 1440f) - 720f) / wide; return d >= 1 ? 0 : (1 - d * d) * (1 - d * d); }
        /// <summary>How strongly a chimney smokes at a minute of the day (0: not at all).</summary>
        public static float Much(TownPlan.Building b, float seed, int n, float t)
        {
            var town = Town.One; if (town != null && !town.Lived(b.id)) return 0f; float late = (seed - 0.5f) * 70f;
            switch (b.kind)
            {
                case "bakehouse": return Mathf.Clamp01(0.18f + 0.95f * Mathf.Max(Hump(t, 360 + late * 0.2f, 260), Hump(t, 900, 170) * 0.6f));
                case "inn": return Mathf.Clamp01(0.22f + 0.6f * Hump(t, 480, 150) + 0.75f * Hump(t, 1140, 320));
                case "long": case "hall": case "smithy": return Mathf.Clamp01(0.05f + 0.7f * Hump(t, 1170, 220));
                default:
                    // (a house's first chimney is its kitchen's; a second one warms a room, in the evening and before breakfast)
                    if (n > 0) return Mathf.Clamp01(0.06f + 0.55f * Hump(t, 1200 + late, 190) + 0.3f * Hump(t, 400 + late, 70)); if (seed > 0.9f) return Mathf.Clamp01(0.7f * Hump(t, 1110 + late, 120));
                    return Mathf.Clamp01(0.13f + 0.8f * Hump(t, 405 + late, 95) + 0.45f * Hump(t, 715 + late, 70) + 0.85f * Hump(t, 1090 + late, 130) + 0.3f * Hump(t, 1260 + late, 120));
            }
        }
        void Strengths() { float t = NpcClock.NowMin; for (int i = 0; i < _pots.Count; i++) _now[i] = Much(_pots[i].b, _pots[i].seed, _pots[i].n, t); }

        void LateUpdate() { using (Hitches.Took("smoke")) After(); }
        void After()
        {
            if (!_ready) return; if (Time.time > _at) { _at = Time.time + 2f; Strengths(); if (_mat != null) _mat.SetFloatArray(PotId, _now); } if (_mesh == null) return;
            if (_box.SqrDistance(Together.Fly.Drone.Eye) > Far * Far) return;
            Graphics.RenderMesh(new RenderParams(_mat) { worldBounds = _box, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, _mesh, 0, Matrix4x4.identity);
        }
    }
}
