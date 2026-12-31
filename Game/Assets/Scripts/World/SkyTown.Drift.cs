using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// What hovers in the sky town: the umbrellas over the lane, balloons, paper lanterns, paper planes, by the hundred, each with its own
    /// slow way of bobbing about (Shaders/OmDrift.shader). And the models of the catalogue that stand about in it, and its counter.
    /// </summary>
    public sealed partial class SkyTown
    {
        [StructLayout(LayoutKind.Sequential)] struct Hung { public Vector3 at; public float yaw; public Vector3 look; public float print, tilt, size, wide, seed; }
        sealed class Floaters { public Hung[] all; public GraphicsBuffer rows; public readonly Mesh[] mesh = new Mesh[2]; public readonly GraphicsBuffer[] which = new GraphicsBuffer[2], args = new GraphicsBuffer[2]; public readonly uint[][] list = new uint[2][]; public readonly int[] n = new int[2]; public readonly RenderParams[] rp = new RenderParams[2]; }
        readonly List<Floaters> _floating = new List<Floaters>(); Material _drift; float _driftSorted = -9; readonly GraphicsBuffer.IndirectDrawIndexedArgs[] _driftArgs = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        /// <summary>From here on out they are drawn with fewer corners, and throw no shadow.</summary>
        const float DriftFar = 46f;

        void SetDrift()
        {
            var shader = Resources.Load<Shader>("Shaders/OmDrift"); if (shader == null || !(_told["drift"] is JArray told) || !SystemInfo.supportsIndirectArgumentsBuffer) return;
            _drift = new Material(shader) { name = "drift" }; _drift.SetTexture("_Prints", Resources.Load<Texture2D>("World/sky/umbrellas")); _drift.SetTexture("_Wishes", Resources.Load<Texture2D>("World/sky/wishes"));
            for (int kind = 0; kind < 4; kind++)
            {
                var mine = told.Where(q => (int)q[0] == kind).ToList(); int n = mine.Count; if (n == 0) continue; var f = new Floaters { all = new Hung[n] };
                for (int i = 0; i < n; i++)
                {
                    var q = mine[i]; var h = new Hung { at = At + new Vector3((float)q[2], (float)q[3], (float)q[4]), yaw = (float)q[5], tilt = (float)q[6], size = (float)q[7], wide = (float)q[8], seed = i * 0.61803f % 1f * 50f, look = Vector3.one };
                    if (q[1].Type == JTokenType.String && ColorUtility.TryParseHtmlString((string)q[1], out var c)) { c = c.linear; h.look = new Vector3(c.r, c.g, c.b); h.print = -1 - kind - (kind == 2 ? i % 32 / 100f : 0); }      // (a lantern: whose wish it carries)
                     else h.print = (float)q[1]; f.all[i] = h;
                }
                f.rows = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, Marshal.SizeOf<Hung>()); f.rows.SetData(f.all);
                for (int g = 0; g < 2; g++)
                {
                    f.mesh[g] = kind == 0 ? UmbrellaMesh(g == 1) : kind == 1 ? BalloonMesh(g == 1) : kind == 2 ? LanternMesh(g == 1) : PlaneMesh(); f.which[g] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, 4); f.args[g] = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size); f.list[g] = new uint[n];
                    var block = new MaterialPropertyBlock(); block.SetBuffer("_Rows", f.rows); block.SetBuffer("_Which", f.which[g]); f.rp[g] = new RenderParams(_drift) { worldBounds = new Bounds(At, Vector3.one * 700f), matProps = block, shadowCastingMode = g == 0 && kind < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, layer = 0 };
                }
                _floating.Add(f);
            }
        }
        void DriftStep(Vector3 eye)
        {
            DuckStep(); if (_floating.Count == 0) return; bool sort = Mathf.Abs(Time.unscaledTime - _driftSorted) > 0.25f; if (sort) _driftSorted = Time.unscaledTime;
            foreach (var f in _floating)
            {
                if (sort)
                {
                    f.n[0] = f.n[1] = 0; for (int i = 0; i < f.all.Length; i++) { float r = DriftFar + f.all[i].wide; int g = (f.all[i].at - eye).sqrMagnitude < r * r ? 0 : 1; f.list[g][f.n[g]++] = (uint)i; }
                    for (int g = 0; g < 2; g++) { if (f.n[g] > 0) f.which[g].SetData(f.list[g], 0, 0, f.n[g]); _driftArgs[0] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = f.mesh[g].GetIndexCount(0), instanceCount = (uint)f.n[g] }; f.args[g].SetData(_driftArgs); }
                }
                for (int g = 0; g < 2; g++) if (f.n[g] > 0) Graphics.RenderMeshIndirect(f.rp[g], f.mesh[g], f.args[g], 1);
            }
        }
        readonly List<Transform> _ducks = new List<Transform>(); Vector3 _water; float _waterR;
        void DuckStep()
        {
            float t = Time.time; for (int i = 0; i < _ducks.Count; i++)
            {
                Vector3 On(float w) { float s = i * 2.4f; return Quaternion.Euler(Mathf.Sin(w * 0.043f + s * 1.7f) * 66f, (w * (i % 2 == 0 ? 2.6f : -2.1f)) + s * 57f, 0) * Vector3.forward; }
                var up = On(t); var way = On(t + 0.6f) - up; if (way.sqrMagnitude < 1e-8f) continue; var o = _ducks[i]; o.localPosition = _water + up * (_waterR - 0.02f + Mathf.Sin(t * 1.7f + i) * 0.015f); o.localRotation = Quaternion.LookRotation(way, up) * Quaternion.Euler(Mathf.Sin(t * 1.3f + i * 2) * 4f, 0, Mathf.Sin(t * 1.1f + i) * 5f);
            }
        }
        void FreeDrift() { SpillBall(); _ducks.Clear(); foreach (var f in _floating) { f.rows.Dispose(); for (int g = 0; g < 2; g++) { f.which[g].Dispose(); f.args[g].Dispose(); Destroy(f.mesh[g]); } } _floating.Clear(); if (_drift != null) Destroy(_drift); _drift = null; _driftSorted = -9; }

        // ------------------------------------------------------------------ their shapes. uv: the place in the print (x below 0: plain, in its own color); color: how bright, alpha how much it glows

        sealed class Shaper
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> u = new List<Vector2>(); readonly List<Color> c = new List<Color>(); readonly List<int> t = new List<int>();
            public int P(Vector3 p, Vector3 nn, Vector2 uv, Color k) { v.Add(p); n.Add(nn.normalized); u.Add(uv); c.Add(k); return v.Count - 1; }
            public void Quad(int a, int b, int d, int e) { t.Add(a); t.Add(b); t.Add(d); t.Add(a); t.Add(d); t.Add(e); }
            public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
            /// <summary>A round stick along places, as thick as asked.</summary>
            public void Stick(Vector3[] p, float r, Color k, int sides = 6)
            {
                int last = -1; for (int i = 0; i < p.Length; i++)
                {
                    var d = (p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(0, i - 1)]).normalized; var x = Vector3.Cross(d, Mathf.Abs(d.z) < 0.9f ? Vector3.forward : Vector3.right).normalized; var y = Vector3.Cross(d, x); int first = v.Count;
                    for (int j = 0; j < sides; j++) { float a = j * Mathf.PI * 2 / sides; var o = x * Mathf.Cos(a) + y * Mathf.Sin(a); P(p[i] + o * r, o, new Vector2(-1, 0), k); }
                    if (last >= 0) for (int j = 0; j < sides; j++) { int q = (j + 1) % sides; Quad(last + j, last + q, first + q, first + j); } last = first;
                }
            }
            /// <summary>A shape turned round its middle: (how wide, how high), a color a ring.</summary>
            public void Turned(Vector2[] prof, Color[] k, int sides, bool wish = false)
            {
                int last = -1, round = wish ? sides + 1 : sides;      // (a wish: written twice round it, so it has a seam)
                 for (int i = 0; i < prof.Length; i++)
                {
                    var d = (prof[Mathf.Min(i + 1, prof.Length - 1)] - prof[Mathf.Max(0, i - 1)]).normalized; int first = v.Count;
                    for (int j = 0; j < round; j++) { float a = j * Mathf.PI * 2 / sides, x = Mathf.Cos(a), z = Mathf.Sin(a); P(new Vector3(x * prof[i].x, prof[i].y, z * prof[i].x), new Vector3(x * d.y, -d.x, z * d.y), wish ? new Vector2(2 + 2f * j / sides, Mathf.InverseLerp(-0.36f, 0.40f, prof[i].y)) : new Vector2(-1, 0), k[i]); }
                    if (last >= 0) for (int j = 0; j < sides; j++) { int q = (j + 1) % round; Quad(last + j, last + q, first + q, first + j); } last = first;
                }
            }
            public Mesh Done(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m; }
        }
        static readonly Color Steel = new Color(0.62f, 0.63f, 0.68f, 0), Wood = new Color(0.42f, 0.24f, 0.13f, 0);
        static Mesh UmbrellaMesh(bool few)
        {
            var s = new Shaper(); const int Gores = 8; int Rings = few ? 3 : 6, Per = few ? 2 : 4; var white = new Color(1, 1, 1, 0);
            Vector3 At(float r, float a)      // (between two ribs the cloth is pulled in and hangs a little lower)
            { float g = Mathf.Repeat(a * Gores / (Mathf.PI * 2), 1f) - 0.5f, k = 1 - 4 * g * g; float rr = r * (1 - 0.115f * k * r); return new Vector3(Mathf.Cos(a) * rr, 0.43f * (1 - Mathf.Pow(r, 1.85f)) - 0.045f * k * r * r, Mathf.Sin(a) * rr); }
            int last = -1; int round = Gores * Per; for (int i = 0; i <= Rings; i++)
            {
                float r = Mathf.Max(0.02f, i / (float)Rings); int first = -1; for (int j = 0; j <= round; j++)
                { float a = j * Mathf.PI * 2 / round; var p = At(r, a); var n = Vector3.Cross(At(r, a + 0.02f) - At(r, a - 0.02f), At(Mathf.Min(1, r + 0.02f), a) - At(r - 0.015f, a)); if (n.y < 0) n = -n; int k = s.P(p, n, new Vector2(0.5f + 0.495f * r * Mathf.Cos(a), 0.5f + 0.495f * r * Mathf.Sin(a)), white); if (j == 0) first = k; }
                if (last >= 0) for (int j = 0; j < round; j++) s.Quad(last + j, last + j + 1, first + j + 1, first + j); last = first;
            }
            if (few) { s.Stick(new[] { new Vector3(0, 0.52f, 0), new Vector3(0, -0.90f, 0) }, 0.014f, Steel, 3); return s.Done("umbrella far off"); }
            for (int g = 0; g < Gores; g++)      // the ribs under the cloth, and the stretchers that hold them up
            { float a = g * Mathf.PI * 2 / Gores; s.Stick(new[] { 0.03f, 0.35f, 0.7f, 1f }.Select(r => At(r, a) - Vector3.up * 0.012f).ToArray(), 0.0065f, Steel, 3); s.Stick(new[] { new Vector3(0, 0.12f, 0), At(0.5f, a) - Vector3.up * 0.015f }, 0.0055f, Steel, 3); }
            s.Stick(new[] { new Vector3(0, 0.52f, 0), new Vector3(0, 0, 0), new Vector3(0, -0.72f, 0) }, 0.012f, Steel); s.Stick(Enumerable.Range(0, 9).Select(i => { float a = i * Mathf.PI / 8; return i == 0 ? new Vector3(0, -0.70f, 0) : new Vector3(0.075f - 0.075f * Mathf.Cos(a), -0.86f - 0.075f * Mathf.Sin(a), 0); }).ToArray(), 0.023f, Wood);
            return s.Done("umbrella");
        }
        static Mesh BalloonMesh(bool few)
        {
            var s = new Shaper(); var p = new List<Vector2>(); var k = new List<Color>(); int rings = few ? 6 : 12; for (int i = 0; i <= rings; i++) { float a = i * Mathf.PI / rings, y = -Mathf.Cos(a); p.Add(new Vector2(Mathf.Max(0.004f, 0.47f * Mathf.Sin(a) * (1 + 0.10f * y)), 0.56f * y * (y < 0 ? 1.08f : 1f))); k.Add(new Color(0.86f + 0.14f * i / rings, 0.86f + 0.14f * i / rings, 0.86f + 0.14f * i / rings, 0)); }
            s.Turned(p.ToArray(), k.ToArray(), few ? 9 : 18); if (!few) s.Turned(new[] { new Vector2(0.055f, -0.675f), new Vector2(0.012f, -0.61f), new Vector2(0.03f, -0.585f) }, new[] { Color.gray, Color.gray, Color.gray }, 8); return s.Done("balloon");
        }
        static Mesh LanternMesh(bool few)
        {
            var s = new Shaper(); Color G(float b, float g) => new Color(b, b, b, g);      // (paper, brightest low down where the flame is)
            s.Turned(new[] { new Vector2(0.24f, -0.42f), new Vector2(0.29f, -0.25f), new Vector2(0.345f, 0.0f), new Vector2(0.36f, 0.2f), new Vector2(0.31f, 0.36f), new Vector2(0.18f, 0.45f), new Vector2(0.004f, 0.475f) }, new[] { G(1f, 1f), G(1f, 0.95f), G(0.98f, 0.72f), G(0.95f, 0.5f), G(0.92f, 0.36f), G(0.9f, 0.28f), G(0.9f, 0.25f) }, few ? 8 : 14, true); if (few) return s.Done("paper lantern far off");
            s.Turned(new[] { new Vector2(0.236f, -0.44f), new Vector2(0.262f, -0.43f), new Vector2(0.25f, -0.40f) }, new[] { Wood, Wood, Wood }, 14); s.Turned(new[] { new Vector2(0.004f, -0.43f), new Vector2(0.045f, -0.36f), new Vector2(0.004f, -0.22f) }, new[] { G(1.2f, 1.6f), G(1.2f, 1.6f), G(1.2f, 1.6f) }, 7); return s.Done("paper lantern");
        }
        static Mesh PlaneMesh()
        {
            var s = new Shaper(); var w = new Color(1, 1, 1, 0.1f); void F(Vector3 a, Vector3 b, Vector3 c) { var n = Vector3.Cross(b - a, c - a); if (n.y < 0) n = -n; s.Tri(s.P(a, n, new Vector2(-1, 0), w), s.P(b, n, new Vector2(-1, 0), w), s.P(c, n, new Vector2(-1, 0), w)); }
            var nose = new Vector3(0, 0, 0.24f); var keel = new Vector3(0, -0.07f, -0.14f); foreach (float x in new[] { -1f, 1f }) { F(nose, new Vector3(0.012f * x, 0.01f, -0.16f), new Vector3(0.15f * x, 0.035f, -0.17f)); F(nose, new Vector3(0.012f * x, 0.01f, -0.16f), keel); } return s.Done("paper plane");
        }

        // ------------------------------------------------------------------ the homes

        /// <summary>The homes up there: number, what is written over the door, the middle of the floor, how far the floor goes.</summary>
        public static IEnumerable<(int n, string name, Vector3 at, float r)> Homes()
        {
            if (!There || !(_told["homes"] is JArray l)) yield break; int n = 0; foreach (var h in l) { n++; yield return (n, (string)h["sign"] ?? $"Home {n}", At + V(h["stand"]), (float)h["r"]); }
        }
        /// <summary>Which of them a place is in (0: none).</summary>
        public static int HomeAt(Vector3 at)
        {
            if (!There || (at - At).sqrMagnitude > 90000f) return 0; foreach (var h in Homes()) { var d = at - h.at; if (d.y > -0.8f && d.y < 4.5f && new Vector2(d.x, d.z).magnitude < h.r * 1.25f) return h.n; } return 0;
        }

        /// <summary>How much night it is up there, 0 to 1.</summary>
        public static float Night => _one != null ? _one._night : 0;

        /// <summary>The ball of water: it holds together by itself, one swims in it, and a jump at its skin throws one well out of it.</summary>
        sealed class BallOfWater : Water.IBody
        {
            public Vector3 mid; public float r;
            public bool At(Vector3 p, out float surface, out float bed) { float dx = p.x - mid.x, dz = p.z - mid.z, h = r * r - dx * dx - dz * dz; surface = bed = mid.y; if (h <= 0.01f) return false; h = Mathf.Sqrt(h); surface += h; bed -= h; return true; }
            public Color Tint => new Color(0.42f, 0.72f, 0.80f); public Color Glow => new Color(0.05f, 0.07f, 0.08f);
        }
        static BallOfWater _swum;
        public static bool InBall(Vector3 p) => _swum != null && (p - _swum.mid).sqrMagnitude < (_swum.r + 1.2f) * (_swum.r + 1.2f);
        void FillBall() { SpillBall(); if (_told["pool"] is JObject w) { _swum = new BallOfWater { mid = At + V(w["at"]), r = (float)w["r"] }; Water.Bodies.Add(_swum); } }
        static void SpillBall() { if (_swum != null) Water.Bodies.Remove(_swum); _swum = null; }

        // ------------------------------------------------------------------ models that stand about, and the counter

        IEnumerator Stand(Transform under)
        {
            if (!(_told["things"] is JArray told)) yield break;
            foreach (var id in told.Select(q => (string)q["id"]).Distinct().ToList()) if (!StreetBuilder.Known(id)) { var q = Resources.LoadAsync<GameObject>("Catalogue/" + id); while (!q.isDone) yield return null; if (!StreetBuilder.Known(id)) StreetBuilder.Keep(id, q.asset as GameObject); }
            int done = 0, sold = 0; foreach (var b in told)
            {
                var p = StreetBuilder.Prefab((string)b["id"]); if (p == null) continue; var o = Instantiate(p, under); o.name = (string)b["id"]; o.transform.localPosition = V(b["at"]); o.transform.localRotation = Quaternion.Euler(0, (float)b["yaw"], 0); o.transform.localScale = p.transform.localScale * (float)b["size"];
                foreach (var r in o.GetComponentsInChildren<Rigidbody>()) Destroy(r); _drawn.AddRange(o.GetComponentsInChildren<Renderer>());
                if (b["sell"] != null && SkyGood.WareOf(o.name) is string ware)      // (it is for sale; with something round it for the pointer to find)
                {
                    o.AddComponent<SkyGood>().id = ware; sold++; if (o.GetComponentInChildren<Collider>() == null) { var box = o.AddComponent<BoxCollider>(); var rs = o.GetComponentsInChildren<Renderer>(); if (rs.Length > 0) { var l = o.transform; var lo = Vector3.positiveInfinity; var hi = Vector3.negativeInfinity; foreach (var f in o.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) for (int c = 0; c < 8; c++) { var q = l.InverseTransformPoint(f.transform.TransformPoint(f.sharedMesh.bounds.center + Vector3.Scale(f.sharedMesh.bounds.extents, new Vector3(c % 2 * 2 - 1, c / 2 % 2 * 2 - 1, c / 4 * 2 - 1)))); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); } box.center = (lo + hi) / 2; box.size = hi - lo; } }
                }
                if (++done % 6 == 0) yield return null;
            }
            if (_told["goods"] is JArray goods) foreach (var q in goods) { var g = new GameObject("for sale: " + q["id"]); g.transform.SetParent(under, false); g.transform.localPosition = V(q["at"]); var box = g.AddComponent<BoxCollider>(); box.size = V(q["size"]); box.isTrigger = false; g.AddComponent<SkyGood>().id = (string)q["id"]; sold++; }      // (heaps that are part of a shop)
            Debug.Log($"[SkyTown] {done} models stand about, {sold} of them for sale");
            if (_told["pool"] is JObject water)      // ducks, on every side of the ball of water
            {
                if (!StreetBuilder.Known("rubber_duck_toy")) { var q = Resources.LoadAsync<GameObject>("Catalogue/rubber_duck_toy"); while (!q.isDone) yield return null; if (!StreetBuilder.Known("rubber_duck_toy")) StreetBuilder.Keep("rubber_duck_toy", q.asset as GameObject); }
                _water = V(water["at"]); _waterR = (float)water["r"]; var p = StreetBuilder.Prefab("rubber_duck_toy"); if (p != null) for (int i = 0; i < 9; i++)
                {
                    var o = new GameObject("duck"); o.transform.SetParent(under, false); var d = Instantiate(p, o.transform); d.transform.localPosition = Vector3.zero; d.transform.localRotation = Quaternion.identity; foreach (var r in d.GetComponentsInChildren<Rigidbody>()) Destroy(r); foreach (var c in d.GetComponentsInChildren<Collider>()) Destroy(c);
                    var rs = d.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); o.transform.localScale = Vector3.one * ((i == 0 ? 0.95f : 0.34f + 0.05f * (i % 4)) / Mathf.Max(0.02f, Mathf.Max(b.size.x, b.size.z))); _drawn.AddRange(rs); _ducks.Add(o.transform);
                }
            }
            FillBall(); int hn = 0; foreach (var h in _told["homes"])      // each home's own small cloud, and its window
            {
                hn++; float fr = (float)h["r"], a = (float)h["yaw"] * Mathf.Deg2Rad, flip = (hn - 1) % 2 == 1 ? 1 : -1; Vector3 Of(float x, float y, float up) => under.TransformPoint(V(h["stand"]) + new Vector3(x * Mathf.Cos(a) - y * Mathf.Sin(a), up, x * Mathf.Sin(a) + y * Mathf.Cos(a)));
                SkyMist.Make(under, hn, Of(-flip * fr * 0.55f, -fr * 0.25f, 2.26f), Of(0, -fr * 0.80f, 1.75f), (Of(0, -1, 0) - Of(0, 0, 0)).normalized, fr);
            }
            var c0 = under.Find("counter"); if (c0 != null && _told["counter"] is JObject k) { var l = c0.gameObject.AddComponent<LostCounter>(); l.desk = under.TransformPoint(V(k["desk"])); l.yaw = (float)k["yaw"]; }
        }
    }
}
