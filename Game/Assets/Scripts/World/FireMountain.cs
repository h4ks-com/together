using System.Collections.Generic;
using UnityEngine;
using Together.Fly;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// The Kiln's smoke, seen from all over the land: a column that leans the way the wind blows, the fire on its underside
    /// at night, and at dawn (all day long on Kilnday, now and then) a ring of smoke that rises and widens. Reckoned from the
    /// room's clock, so everybody sees the same puff in the same place. And the hot lake in the crater, where the land's
    /// files have one: it hurts nobody; whoever steps in hops straight back out with hot feet.
    /// </summary>
    public sealed class FireMountain : MonoBehaviour
    {
        public static FireMountain One { get; private set; }
        public const int Puffs = 30; const float Climb = 190f, High = 640f; const float RingFor = 74f, RingEvery = 52f;
        static readonly Vector3 Wind = new Vector3(0.88f, 0, 0.48f);
        Vector3 _vent; Mesh _smoke, _ringMesh; Material _mat; readonly Vector3[] _v = new Vector3[Puffs * 4]; readonly Color[] _c = new Color[Puffs * 4]; readonly Vector2[] _uv1 = new Vector2[Puffs * 4], _uv2 = new Vector2[Puffs * 4];
        Light _glow; readonly List<(Vector3 at, float r, Vector2[] shore)> _lakes = new List<(Vector3, float, Vector2[])>();
        /// <summary>How many rings are in the air (tests), and where the smoke comes out.</summary>
        public int Rings { get; private set; } public Vector3 Vent => _vent; public int Lakes => _lakes.Count;

        public static void Begin(Transform under)
        {
            if (One != null || !BigLand.There || !(BigLand.Fire is Vector3 f)) return; var g = new GameObject("The Kiln's smoke"); g.transform.SetParent(under, false); One = g.AddComponent<FireMountain>(); One._vent = f; One.Make();
        }

        void Make()
        {
            foreach (var h in BigLand.HotLakes) Lake(h); if (Town.Town.Blind) return;
            var sh = Resources.Load<Shader>("Shaders/Plume"); if (sh == null) return; _mat = new Material(sh);
            var uv = new Vector2[Puffs * 4]; var tri = new int[Puffs * 6]; for (int i = 0; i < Puffs; i++) { int a = i * 4; uv[a] = new Vector2(-1, -1); uv[a + 1] = new Vector2(1, -1); uv[a + 2] = new Vector2(1, 1); uv[a + 3] = new Vector2(-1, 1); int t = i * 6; tri[t] = a; tri[t + 1] = a + 2; tri[t + 2] = a + 1; tri[t + 3] = a; tri[t + 4] = a + 3; tri[t + 5] = a + 2; }
            _smoke = new Mesh { name = "smoke" }; _smoke.MarkDynamic(); _smoke.vertices = _v; _smoke.uv = uv; _smoke.uv2 = _uv1; _smoke.uv3 = _uv2; _smoke.normals = new Vector3[Puffs * 4]; _smoke.colors = _c; _smoke.triangles = tri; _smoke.bounds = new Bounds(_vent + Vector3.up * High * 0.5f, new Vector3(2400, 1800, 2400)); _ringMesh = new Mesh { name = "smoke rings" }; _ringMesh.MarkDynamic();
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("places");
            Feet(); if (_mat == null) return; var cam = Camera.main; if (cam == null) return; double now = Craft.Now; float day = 0, dusk = 0, night = 0; if (DayCycle.On) DayCycle.Weights(DayCycle.Minute, out day, out dusk, out night); bool feast = Makers.Today == Makers.Kiln;
            var right = cam.transform.right; var up = cam.transform.up; var eye = cam.transform.position; if ((eye - _vent).sqrMagnitude > 11000f * 11000f) return;
            // (the furthest first, so the near ones lie over them)
            var order = _order; order.Clear();
            for (int i = 0; i < Puffs; i++)
            {
                double turn = now / Climb + i / (double)Puffs; float a = (float)(turn - System.Math.Floor(turn)); int which = (int)(System.Math.Floor(turn) % 997) * Puffs + i; float seed = Rnd(which), side = Rnd(which + 7) - 0.5f, h = High * Mathf.Pow(a, 0.78f) * (feast ? 1.15f : 1f);
                var at = _vent + Vector3.up * (h - 6f) + Wind * (430f * Mathf.Pow(a, 1.55f)) + new Vector3(Mathf.Sin(seed * 40 + a * 5) * 26f, 0, Mathf.Cos(seed * 31 + a * 4) * 26f) * (0.3f + a * 1.6f) + new Vector3(-Wind.z, 0, Wind.x) * (side * 150f * a); float size = Mathf.Lerp(30f, 175f, Mathf.Pow(a, 0.75f)) * (0.8f + 0.45f * Rnd(which + 3));
                order.Add(((at - eye).sqrMagnitude, i, at, size, a, seed));
            }
            order.Sort((x, y) => y.d.CompareTo(x.d));
            for (int k = 0; k < Puffs; k++)
            {
                var (_, i, at, size, a, seed) = order[k]; int v = k * 4; float turn = (seed - 0.5f) * 1.4f + a * (seed - 0.5f) * 2f, co = Mathf.Cos(turn), si = Mathf.Sin(turn); var r = (right * co + up * si) * size; var u = (up * co - right * si) * size; _v[v] = at - r - u; _v[v + 1] = at + r - u; _v[v + 2] = at + r + u; _v[v + 3] = at - r + u;
                var col = Color.Lerp(new Color(0.30f, 0.26f, 0.30f), new Color(0.80f, 0.77f, 0.80f), Mathf.Pow(a, 0.6f)); col.a = Mathf.SmoothStep(0, 1, a / 0.05f) * Mathf.Pow(1 - a, 0.85f) * 0.92f; float glow = Mathf.Exp(-a * 11f) * (0.35f + 0.9f * night + 0.35f * dusk) * (feast ? 1.4f : 1f); for (int q = 0; q < 4; q++) { _c[v + q] = col; _uv1[v + q] = new Vector2(seed * 13f, size); _uv2[v + q] = new Vector2(glow, 0); }
            }
            _smoke.vertices = _v; _smoke.colors = _c; _smoke.uv2 = _uv1; _smoke.uv3 = _uv2; var rp = new RenderParams(_mat) { worldBounds = _smoke.bounds, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false }; Graphics.RenderMesh(rp, _smoke, 0, Matrix4x4.identity); Ring(now, feast, rp, (eye - _vent).sqrMagnitude > 1500f * 1500f);
        }
        static float Rnd(int n) { uint h = (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xffffff) / 16777216f; }

        // ------------------------------------------------------------------ the rings

        /// <summary>Is a ring blown in that stretch of the clock? At dawn one after another; on Kilnday every few of them.</summary>
        static bool Blown(long n, bool feast) { float m = Mathf.Repeat((float)(n * RingEvery / 60.0 % 60.0), 60f); return m >= 55.5f || m < 4.5f || feast && n % 5 == 0; }
        // (kept: two rings made anew at every frame were two hundred thousand bytes each time, and memory was tidied all the oftener. From far off a ring, which rises slower than one walks up a hill, is shaped ten times a second)
        readonly List<(float d, int i, Vector3 at, float size, float a, float seed)> _order = new List<(float, int, Vector3, float, float, float)>(Puffs);
        readonly List<Vector3> _rv = new List<Vector3>(), _rn = new List<Vector3>(); readonly List<Vector2> _ru = new List<Vector2>(), _ru1 = new List<Vector2>(), _ru2 = new List<Vector2>(); readonly List<Color> _rc = new List<Color>(); readonly List<int> _rt = new List<int>(); float _ringAt = -9f;
        void Ring(double now, bool feast, RenderParams rp, bool far)
        {
            if (far && Time.time - _ringAt < 0.1f && Time.time >= _ringAt) { if (Rings > 0) Graphics.RenderMesh(rp, _ringMesh, 0, Matrix4x4.identity); return; }
            _ringAt = Time.time; Rings = 0; long n0 = (long)System.Math.Floor(now / RingEvery); var v = _rv; var no = _rn; var uv = _ru; var u1 = _ru1; var u2 = _ru2; var c = _rc; var t = _rt; v.Clear(); no.Clear(); uv.Clear(); u1.Clear(); u2.Clear(); c.Clear(); t.Clear();
            for (long n = n0; n > n0 - 2; n--)
            {
                float age = (float)(now - n * RingEvery) / RingFor; if (age < 0 || age >= 1 || !Blown(n, feast)) continue; Rings++; int from = v.Count; const int A = 40, B = 10; float seed = Rnd((int)(n % 100000)), R = Mathf.Lerp(20f, 92f, Mathf.Pow(age, 0.7f)), tube = Mathf.Lerp(8f, 15f, age), al = Mathf.SmoothStep(0, 1, age / 0.06f) * Mathf.SmoothStep(1, 0, (age - 0.45f) / 0.55f) * 0.95f;
                var mid = _vent + Vector3.up * (12f + 520f * Mathf.Pow(age, 0.72f)) + Wind * (150f * age * age); var tip = Quaternion.Euler((seed - 0.5f) * 16f, 0, (Rnd((int)(n % 100000) + 5) - 0.5f) * 16f);
                for (int i = 0; i <= A; i++) for (int j = 0; j <= B; j++)
                {
                    float a = i * Mathf.PI * 2 / A, b = j * Mathf.PI * 2 / B, wob = 1 + 0.05f * Mathf.Sin(a * 3 + seed * 20) * age * 2, th = tube * (1 + 0.16f * Mathf.Sin(a * 5 + seed * 9)); var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var nn = o * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b); v.Add(mid + tip * (o * (R * wob) + nn * th)); no.Add(tip * nn); uv.Add(new Vector2(a / 6.2832f, b / 6.2832f)); u1.Add(new Vector2(seed * 7, tube)); u2.Add(new Vector2(Mathf.Exp(-age * 9) * 0.5f, 1)); c.Add(new Color(0.86f, 0.83f, 0.86f, al));
                }
                for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { int p = from + i * (B + 1) + j, q = p + B + 1; t.Add(p); t.Add(p + 1); t.Add(q); t.Add(q); t.Add(p + 1); t.Add(q + 1); }
            }
            if (Rings == 0) return; _ringMesh.Clear(); _ringMesh.SetVertices(v); _ringMesh.SetNormals(no); _ringMesh.SetUVs(0, uv); _ringMesh.SetUVs(1, u1); _ringMesh.SetUVs(2, u2); _ringMesh.SetColors(c); _ringMesh.SetTriangles(t, 0); _ringMesh.bounds = _smoke.bounds; Graphics.RenderMesh(rp, _ringMesh, 0, Matrix4x4.identity);
        }

        // ------------------------------------------------------------------ the hot lake

        void Lake(BigLand.Hot h)
        {
            _lakes.Add((h.at, h.r, h.shore)); if (Town.Town.Blind) return; var sh = Resources.Load<Shader>("Shaders/Lava"); if (sh == null) return;
            // (rings from the shore to the middle; uv.x: metres from the shore, for its bright edge)
            int n = h.shore.Length; float[] inn = { 0f, 0.012f, 0.06f, 0.3f, 0.65f }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); foreach (float k in inn) for (int i = 0; i < n; i++) { var p = Vector2.Lerp(h.shore[i], new Vector2(h.at.x, h.at.z), k); v.Add(new Vector3(p.x, h.at.y, p.y)); uv.Add(new Vector2((h.shore[i] - p).magnitude, 0)); }
            v.Add(h.at); uv.Add(new Vector2(h.r, 0)); for (int k = 0; k < inn.Length; k++) for (int i = 0; i < n; i++) { int a = k * n + i, b = k * n + (i + 1) % n; if (k == inn.Length - 1) { t.Add(a); t.Add(b); t.Add(v.Count - 1); } else { t.Add(a); t.Add(b); t.Add(a + n); t.Add(b); t.Add(b + n); t.Add(a + n); } }
            var m = new Mesh { name = h.name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); var g = new GameObject(h.name); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(sh); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _glow = new GameObject("its light").AddComponent<Light>(); _glow.transform.SetParent(g.transform, false); _glow.transform.position = h.at + Vector3.up * 9f; _glow.type = LightType.Point; _glow.range = h.r * 2.2f + 20f; _glow.intensity = 30f; _glow.color = new Color(1f, 0.50f, 0.20f); _glow.shadows = LightShadows.None;
        }
        /// <summary>Is a spot over the hot lake?</summary>
        public static bool OverHot(float x, float z, out float level)
        {
            level = 0; if (One == null) return false; foreach (var (at, r, s) in One._lakes) { if ((at.x - x) * (at.x - x) + (at.z - z) * (at.z - z) > r * r * 1.7f) continue; bool inside = false; for (int i = 0, j = s.Length - 1; i < s.Length; j = i++) if (s[i].y > z != s[j].y > z && x < (s[j].x - s[i].x) * (z - s[i].y) / (s[j].y - s[i].y) + s[i].x) inside = !inside; if (inside) { level = at.y; return true; } } return false;
        }
        float _hopped; public int Hops { get; private set; }
        void Feet()
        {
            if (_lakes.Count == 0) return; var me = Media.Radio.LocalPlayer(); if (me == null || me.Aboard != null || Time.time - _hopped < 0.5f) return; var p = me.transform.position; if (!OverHot(p.x, p.z, out float y) || p.y > y + 0.15f) return;
            // (back toward the nearest shore, as many hops as it takes)
            Vector2 best = default; float d = 1e9f; foreach (var (_, _, s) in _lakes) foreach (var q in s) { float e = (q - new Vector2(p.x, p.z)).sqrMagnitude; if (e < d) { d = e; best = q; } } var way = new Vector3(best.x - p.x, 0, best.y - p.z); way = way.sqrMagnitude > 0.01f ? way.normalized : -me.transform.forward; bool first = Time.time - _hopped > 6f; _hopped = Time.time; Hops++; me.HotFeet(way * Mathf.Clamp(Mathf.Sqrt(d) + 2f, 5f, 16f), y);
            if (first) UI.Toasts.Tell("sparkle", "Hot feet!", "The Kiln's lake is not for wading. (It does no harm.)", "hotfeet", 5f);
        }
    }
}
