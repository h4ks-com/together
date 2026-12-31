using System.Collections.Generic;
using Together.Fly;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Ships
{
    /// <summary>
    /// The smoke of the guns: a soft gray cloud that rolls out over the water, slows, swells and drifts off with the wind over a quarter of a minute. No fire in it and no light:
    /// each puff comes up out of nothing in most of a second and thins away over many, so a whole side of guns going off one after another stays as calm as fog coming in. Also
    /// the dust where a ball lands and the spray it throws up. One mesh and one draw for all of it, always in the order it was made (nothing jumps in front of anything).
    /// </summary>
    public static class ShipSmoke
    {
        struct Puff { public Vector3 at, vel; public float age, life, size0, size1, seed, thick, rise, soft; public Color tone; }
        public const int Most = 900; public const float Rises = 1.3f;      // (seconds a puff takes to be there: never sudden)
        static readonly List<Puff> _puffs = new List<Puff>(Most); static Mesh _mesh; static Material _mat; static readonly System.Random Rng = new System.Random(11);
        static readonly Vector3[] _v = new Vector3[Most * 4]; static readonly Color[] _c = new Color[Most * 4]; static readonly Vector2[] _uv1 = new Vector2[Most * 4], _uv2 = new Vector2[Most * 4]; static int _drawn;
        static float R() => (float)Rng.NextDouble(); static float R(float a, float b) => Mathf.Lerp(a, b, R()); static Vector3 Ball() { var v = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); return v.sqrMagnitude > 1 ? v.normalized : v; }
        static bool Off => NetGame.Headless || Application.isBatchMode && !ShipFlashTest.On || Town.Town.Blind; public static int Count => _puffs.Count; internal static int Layer; internal static void Clear() => _puffs.Clear();
        static void Add(Puff p) { if (_puffs.Count < Most) _puffs.Add(p); }

        /// <summary>A gun went off here, that way, from a ship that goes so.</summary>
        public static void Cannon(Vector3 at, Vector3 dir, Vector3 ship, float size)
        {
            if (Off || (at - Drone.Eye).sqrMagnitude > 1500f * 1500f) return; int n = (at - Drone.Eye).sqrMagnitude > 400f * 400f ? 9 : 22;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n; var v = dir * Mathf.Lerp(8f, 1.2f, Mathf.Sqrt(k)) + Ball() * Mathf.Lerp(0.8f, 1.5f, k); float g = R(0.74f, 0.88f);
                Add(new Puff { at = at + dir * R(0.1f, 1.1f) + Ball() * 0.2f, vel = v + ship * 0.35f, life = R(9f, 17f), size0 = R(0.3f, 0.55f) * size, size1 = R(2.4f, 4.6f) * size, seed = R() * 10, thick = Mathf.Lerp(0.42f, 0.30f, k), rise = R(0.10f, 0.34f), tone = new Color(g, g * 0.985f, g * 0.97f, 1), soft = R(0.9f, 1.4f) });
            }
        }
        /// <summary>Dust and splinters' powder where a ball lands.</summary>
        public static void Dust(Vector3 at, Vector3 up, float size)
        {
            if (Off || (at - Drone.Eye).sqrMagnitude > 700f * 700f) return; for (int i = 0; i < 9; i++) { float g = R(0.52f, 0.66f); Add(new Puff { at = at + Ball() * 0.3f, vel = up * R(0.6f, 2.6f) + Ball() * 1.1f, life = R(3.5f, 7f), size0 = 0.3f * size, size1 = R(1.2f, 2.2f) * size, seed = R() * 10, thick = 0.42f, rise = 0.05f, tone = new Color(g, g * 0.92f, g * 0.80f, 1), soft = 1.8f }); }
        }
        /// <summary>The white spray of something heavy going into the sea: up, and slowly down again as mist.</summary>
        public static void Spray(Vector3 at, float size)
        {
            if (Off || (at - Drone.Eye).sqrMagnitude > 900f * 900f) return; for (int i = 0; i < 12; i++) { float g = R(0.80f, 0.90f); Add(new Puff { at = at + new Vector3(R(-0.4f, 0.4f), 0.1f, R(-0.4f, 0.4f)) * size, vel = Vector3.up * R(1.5f, 6.0f) * Mathf.Sqrt(size) + Ball() * 0.7f, life = R(2.6f, 4.4f), size0 = 0.35f * size, size1 = R(1.0f, 1.9f) * size, seed = R() * 10, thick = 0.38f, rise = -1.1f, tone = new Color(g * 0.95f, g * 0.99f, g, 1), soft = 1.3f }); }
        }

        static Vector3 _wind; static float _windAt;
        public static void Tick(float dt)
        {
            if (_puffs.Count == 0) { return; } if (Time.time > _windAt) { _windAt = Time.time + 1f; _wind = ShipFights.Wind(Drone.Eye); }
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i]; p.age += dt; if (p.age > p.life) { _puffs.RemoveAt(i); continue; } var drift = _wind * 0.55f + Vector3.up * p.rise; float f = 1 - Mathf.Exp(-dt * p.soft); p.vel += (drift - p.vel) * f; p.at += p.vel * dt; float low = Ship.World_Sea + 0.25f; if (p.at.y < low) { p.at.y = low; if (p.vel.y < 0) p.vel.y = 0; } _puffs[i] = p;
            }
        }
        public static void Draw()
        {
            int n = _puffs.Count; if (n == 0 || Off) return; var cam = Camera.main; if (cam == null) return;
            if (_mat == null) { var sh = Resources.Load<Shader>("Shaders/ShipSmoke"); if (sh == null) return; _mat = new Material(sh) { name = "gun smoke" }; }
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "gun smoke", indexFormat = IndexFormat.UInt32 }; _mesh.MarkDynamic(); var uv = new Vector2[Most * 4]; var t = new int[Most * 6]; for (int i = 0; i < Most; i++) { int a = i * 4, b = i * 6; uv[a] = new Vector2(-1, -1); uv[a + 1] = new Vector2(1, -1); uv[a + 2] = new Vector2(1, 1); uv[a + 3] = new Vector2(-1, 1); t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 1; t[b + 3] = a; t[b + 4] = a + 3; t[b + 5] = a + 2; }
                _mesh.vertices = _v; _mesh.uv = uv; _mesh.uv2 = _uv1; _mesh.uv3 = _uv2; _mesh.normals = new Vector3[Most * 4]; _mesh.colors = _c; _mesh.triangles = t;
            }
            Vector3 r = cam.transform.right, u = cam.transform.up, lo = _puffs[0].at, hi = lo;
            for (int i = 0; i < n; i++)
            {
                var p = _puffs[i]; float k = p.age / p.life, s = Mathf.Lerp(p.size0, p.size1, 1 - (1 - k) * (1 - k) * (1 - k)), a = p.thick * Mathf.SmoothStep(0, 1, p.age / Rises) * (1 - Mathf.SmoothStep(0.30f, 1f, k)), turn = p.seed + p.age * (p.seed > 5 ? 0.07f : -0.07f), c = Mathf.Cos(turn) * s, d = Mathf.Sin(turn) * s; var x = r * c + u * d; var y = u * c - r * d; int q = i * 4;
                _v[q] = p.at - x - y; _v[q + 1] = p.at + x - y; _v[q + 2] = p.at + x + y; _v[q + 3] = p.at - x + y; var col = new Color(p.tone.r, p.tone.g, p.tone.b, a); var w = new Vector2(p.seed, s); for (int e = 0; e < 4; e++) { _c[q + e] = col; _uv1[q + e] = w; } lo = Vector3.Min(lo, p.at); hi = Vector3.Max(hi, p.at);
            }
            for (int q = n * 4; q < _drawn * 4; q++) _v[q] = Vector3.zero; _drawn = n; var box = new Bounds((lo + hi) / 2, hi - lo + Vector3.one * 12); _mesh.vertices = _v; _mesh.colors = _c; _mesh.uv2 = _uv1; _mesh.bounds = box;
            Graphics.RenderMesh(new RenderParams(_mat) { worldBounds = box, layer = Layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, _mesh, 0, Matrix4x4.identity);
        }
        /// <summary>For the test: the most any one puff's thickness changes in a second (it must stay slow).</summary>
        public static float Quickest() { float most = 0; for (float life = 2.6f; life < 17; life += 1.2f) for (float a = 0; a < life - 0.05f; a += 0.05f) { float T(float t) => Mathf.SmoothStep(0, 1, t / Rises) * (1 - Mathf.SmoothStep(0.30f, 1f, t / life)); most = Mathf.Max(most, Mathf.Abs(T(a + 0.05f) - T(a)) / 0.05f); } return most * 0.5f; }
    }
}
