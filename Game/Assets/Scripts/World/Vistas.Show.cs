using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Fly;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    public static partial class Vistas
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { if (!On || !There || Show.One != null) return; var g = new GameObject("Vistas"); Object.DontDestroyOnLoad(g); g.AddComponent<Show>(); }

        /// <summary>
        /// Draws the great sights: each has a full shape, a plainer one and one of a few hundred triangles that is there from any distance; one gives
        /// way to the next in a fine dither (the plants' own shader does it). Loaded one shape a frame, read on another thread; solid from the start.
        /// Steam is a few slow puffs reckoned from the room's clock, the same for everybody.
        /// </summary>
        [DefaultExecutionOrder(9001)]
        public sealed class Show : MonoBehaviour
        {
            public static Show One { get; private set; }
            sealed class Shape { public Mesh[] looks = new Mesh[3]; public Mesh solid; public Bounds box; public bool flow, lit; public string grown; /* its near and middle shapes are a grown tree (TreeShapes) */ }
            sealed class Stand { public Thing t; public Shape s; public Vector3 foot; public Matrix4x4 at; public float near, far, gone, r; public Material flow; public MaterialPropertyBlock a, b, c; }
            readonly Dictionary<string, Shape> _shapes = new Dictionary<string, Shape>(); readonly List<Stand> _stands = new List<Stand>(); Material _mat, _plume; bool _ready;
            static readonly int BandId = Shader.PropertyToID("_Band"), SwayId = Shader.PropertyToID("_Sway"), LitId = Shader.PropertyToID("_Lit");
            /// <summary>For tests: how many stand, how many triangles the last picture had of them.</summary>
            public int Count => _stands.Count; public int Drawn { get; private set; } public bool Ready => _ready;

            void Awake() { One = this; }

            IEnumerator Start()
            {
                while (!BigLand.There || Town.Town.One == null || !Flora.Ready) yield return null;
                bool blind = Town.Town.Blind; var sw = System.Diagnostics.Stopwatch.StartNew(); if (!blind) { _mat = Town.Town.Instanced("Shaders/FloraInstanced", "Shaders/Flora"); _mat.name = "vistas"; }
                foreach (var t in Things)
                {
                    if (!_shapes.ContainsKey(t.model)) yield return Learn(t.model, t.flow != null, blind); var s = _shapes[t.model];
                    if (s.box.size == Vector3.zero) continue; float y = float.IsNaN(t.y) ? Rail.GroundAt(t.x, t.z) - t.sink : t.y; var foot = new Vector3(t.x, y, t.z); var turn = Quaternion.Euler(0, t.turn, 0);
                    if (s.solid != null && t.flow == null) { var g = new GameObject(t.model); g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(foot, turn); g.transform.localScale = Vector3.one * t.size; Solids.Now(s.solid); g.AddComponent<MeshCollider>().sharedMesh = s.solid; g.isStatic = true; }
                    if (blind) continue; var d = new Stand { t = t, s = s, foot = foot, at = Matrix4x4.TRS(foot, turn, Vector3.one * t.size), r = s.box.extents.magnitude * t.size }; _stands.Add(d);
                    if (t.flow == "panes") { d.flow = _mat; d.a = new MaterialPropertyBlock(); d.a.SetVector(BandId, new Vector4(-2, -1, 1e7f, 2e7f)); d.a.SetFloat(SwayId, 0); d.a.SetColor(LitId, Color.clear); continue; }
                    if (t.flow != null) { d.flow = Flow(t.flow, s.box.size * t.size); continue; }
                    d.near = 45f + d.r * 2.6f; d.far = Mathf.Clamp(d.r * 17f, 160f, 1500f); MaterialPropertyBlock P(float a, float b, float c, float e) { var p = new MaterialPropertyBlock(); p.SetVector(BandId, new Vector4(a, b, c, e)); p.SetFloat(SwayId, t.sway); p.SetColor(LitId, Color.clear); return p; }
                    d.a = P(-2, -1, d.near, d.near * 1.18f); d.b = P(d.near, d.near * 1.18f, d.far, d.far * 1.15f); if (s.grown != null) { TreeShapes.Dress(s.grown, d.a); TreeShapes.Dress(s.grown, d.b); } d.gone = d.r < 30f ? d.r * 240f : 1e7f; d.c = P(d.far, d.far * 1.15f, d.gone, d.gone * 1.2f);
                }
                if (!blind) { var sh = Resources.Load<Shader>("Shaders/Plume"); if (sh != null && Steams.Count > 0) { _plume = new Material(sh) { name = "vista steam" }; Puffs(); } foreach (var l in Lamps) Hang(l); foreach (var b in Boats) { if (!_shapes.ContainsKey(b.model)) yield return Learn(b.model, false, false); var s = _shapes[b.model]; if (s.looks[0] != null) Launch(b, s); } }
                _ready = true; yield return Ground(blind); Debug.Log($"[Vistas] {_shapes.Count} shapes, {Things.Count} things, {Steams.Count} steams, {Lamps.Count} lamps, {Boats.Count} boats, {_pieces.Count} pieces of wall and flowers; ready after {sw.ElapsedMilliseconds} ms");
            }

            IEnumerator Learn(string model, bool flow, bool blind)
            {
                var ask = Resources.LoadAsync<TextAsset>("Vistas/" + model); yield return ask; var s = _shapes[model] = new Shape(); if (!(ask.asset is TextAsset ta)) { Debug.LogWarning("[Vistas] no shape " + model); yield break; }
                var bytes = ta.bytes; Resources.UnloadAsset(ta); var job = Task.Run(() => Open1(bytes)); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogError("[Vistas] " + model + ": " + job.Exception.GetBaseException().Message); yield break; }
                var r = job.Result; s.box = r.box; if (!blind) for (int l = 0; l < (flow ? 1 : 3); l++) { s.looks[l] = Up(model, r, l); yield return null; }
                if (!blind && !flow && TreeShapes.Has(model))
                {
                    var c = TreeShapes.Ask(model); while (c != null && !c.Done) yield return null; var t = c != null ? TreeShapes.Finish(c) : null;
                    if (t != null) { Destroy(s.looks[0]); Destroy(s.looks[1]); s.looks[0] = t.full; s.looks[1] = t.mid; s.grown = model; }      // (from far off, and to walk against, it stays what it was)
                }
                if (r.hull != null) { s.solid = new Mesh { name = model + " solid", indexFormat = r.hull.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; s.solid.vertices = r.hull; s.solid.triangles = r.hullT; var bake = Solids.Ready(s.solid); while (!bake.IsCompleted) yield return null; }
            }

            static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4) };
            static Mesh Up(string name, Read1 r, int l)
            {
                const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers; var v = r.rows[l]; int n = r.few[l] != null ? r.few[l].Length : r.many[l].Length; var m = new Mesh { name = name + " " + l };
                m.SetVertexBufferParams(v.Length, Layout); m.SetVertexBufferData(v, 0, 0, v.Length, 0, Fast); if (r.few[l] != null) { m.SetIndexBufferParams(n, IndexFormat.UInt16); m.SetIndexBufferData(r.few[l], 0, 0, n, Fast); } else { m.SetIndexBufferParams(n, IndexFormat.UInt32); m.SetIndexBufferData(r.many[l], 0, 0, n, Fast); }
                m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, n), Fast); m.bounds = r.box; m.UploadMeshData(true); return m;
            }

            // ------------------------------------------------------------------ what runs: lava, falls of water
            readonly Dictionary<string, Material> _flows = new Dictionary<string, Material>();
            Material Flow(string kind, Vector3 size)
            {
                if (_flows.TryGetValue(kind, out var m)) return m; var sh = Resources.Load<Shader>("Shaders/VistaFall"); if (sh == null) return _flows[kind] = null; m = new Material(sh) { name = "vista " + kind };
                if (kind == "lava") { m.SetFloat("_Hot", 1); m.SetVector("_Size", new Vector4(6, 38, 0.10f, 0.6f)); m.SetFloat("_Src", (float)BlendMode.One); m.SetFloat("_Dst", (float)BlendMode.Zero); m.renderQueue = (int)RenderQueue.AlphaTest + 1; }
                else if (kind == "pool") { m.SetFloat("_Still", 1); m.SetVector("_Size", new Vector4(1, 1, 0.12f, 1)); }
                else m.SetVector("_Size", new Vector4(16, 62, 3.4f, 1)); return _flows[kind] = m;
            }

            // ------------------------------------------------------------------ every picture
            float _panes, _was = -1;

            void LateUpdate()
            {
                using var tookHere = Hitches.Took("places");
                if (!_ready || !On || _mat == null) return; Drawn = 0; if (Down.Shut) { Dark(); return; }
                using (Hitches.Took("vistas"))
                {
                    // (windows of houses far out: lit when the lamps of the land are, and as slowly)
                    var eye = Drone.Eye; float even = Town.HomeLights.Now; if (Mathf.Abs(even - _panes) > 0.004f || even <= 0 && _panes > 0) _panes = Mathf.MoveTowards(_panes, even, Mathf.Max(0.004f, Time.deltaTime * 0.3f));
                    foreach (var s in _stands)
                    {
                        float d = (s.foot - eye).magnitude; if (d > 11000f) continue;
                        if (s.t.flow != null) { if (s.flow != null && s.s.looks[0] != null && d < 5000f) { if (s.a != null && _panes != _was) s.a.SetColor(LitId, new Color(1f, 0.66f, 0.30f) * (1.25f * _panes)); Graphics.RenderMesh(new RenderParams(s.flow) { matProps = s.a, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }, s.s.looks[0], 0, s.at); Drawn += (int)(s.s.looks[0].GetIndexCount(0) / 3); } continue; }
                        if (d < s.near * 1.18f) Put(s, 0, s.a, d); if (d > s.near && d < s.far * 1.15f) Put(s, 1, s.b, d); if (d > s.far && d < s.gone * 1.2f) Put(s, 2, s.c, d);
                    }
                    _was = _panes; Sail(eye); Lie(eye); Smoke(eye); Glow(eye);
                }
            }
            void Put(Stand s, int l, MaterialPropertyBlock p, float d)
            {
                var m = s.s.looks[l]; if (m == null) return; Graphics.RenderMesh(new RenderParams(_mat) { matProps = p, shadowCastingMode = d < s.r + 260f ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true }, m, 0, s.at); Drawn += (int)(m.GetIndexCount(0) / 3);
            }

            // ------------------------------------------------------------------ small boats under sail
            sealed class Sailing { public Boat b; public Shape s; public MaterialPropertyBlock near, far, glow; }
            readonly List<Sailing> _sails = new List<Sailing>(); const float Plain = 420f;
            void Launch(Boat b, Shape s)
            {
                MaterialPropertyBlock P(float x, float y, float z, float w) { var p = new MaterialPropertyBlock(); p.SetVector(BandId, new Vector4(x, y, z, w)); p.SetFloat(SwayId, 0); p.SetColor(LitId, Color.clear); return p; }
                var glow = new MaterialPropertyBlock(); var c = new Color(1f, 0.80f, 0.52f); glow.SetColor("_Color", c * 0.9f); glow.SetColor("_Second", Color.Lerp(c, Color.white, 0.25f)); glow.SetFloat("_Rays", 0); _sails.Add(new Sailing { b = b, s = s, near = P(-2, -1, Plain, Plain * 1.18f), far = P(Plain, Plain * 1.18f, 3600f, 4400f), glow = glow });
            }
            /// <summary>Where they are follows from the room's clock alone, so that everybody sees the same boat in the same place. They lean a little, and rise and sink with the swell as slowly as a breath.</summary>
            void Sail(Vector3 eye)
            {
                double now = Craft.Now; float even = Town.HomeLights.Now;
                for (int i = 0; i < _sails.Count; i++)
                {
                    var q = _sails[i]; var b = q.b; float dx = b.x - eye.x, dz = b.z - eye.z; if (dx * dx + dz * dz > 4900f * 4900f) continue;
                    double turn = now / (b.minutes * 60.0) + b.phase; float a = (float)(turn - System.Math.Floor(turn)) * Mathf.PI * 2f, u = Mathf.Sin(a) * b.a, v = Mathf.Cos(a) * b.b, du = Mathf.Cos(a) * b.a, dv = -Mathf.Sin(a) * b.b, co = Mathf.Cos(b.turn), si = Mathf.Sin(b.turn);
                    float Wave(double speed, float from) => (float)System.Math.Sin(now * speed + from); float swell = Wave(0.8, i * 1.7f); var at = new Vector3(b.x + u * co + v * si, Town.TownPlan.Sea + 0.05f + swell * 0.06f, b.z - u * si + v * co); var ahead = new Vector3(du * co + dv * si, 0, -du * si + dv * co);
                    var m = Matrix4x4.TRS(at, Quaternion.LookRotation(ahead) * Quaternion.Euler(Wave(0.7, i) * 0.9f, 0, -5f + swell * 0.8f), Vector3.one * b.size); float d = (at - eye).magnitude;
                    if (d < Plain * 1.18f) { Graphics.RenderMesh(new RenderParams(_mat) { matProps = q.near, shadowCastingMode = d < 150f ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true }, q.s.looks[0], 0, m); Drawn += (int)(q.s.looks[0].GetIndexCount(0) / 3); }
                    if (d > Plain && d < 4400f) { Graphics.RenderMesh(new RenderParams(_mat) { matProps = q.far, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }, q.s.looks[2], 0, m); Drawn += (int)(q.s.looks[2].GetIndexCount(0) / 3); }
                    if (even < 0.01f || _halo == null || d > 3600f) continue; float size = 1.5f * (1f + d / 420f); q.glow.SetFloat(SizeId, size); q.glow.SetFloat(StrengthId, even * 0.45f * Mathf.SmoothStep(0, 1, (d - 6f) / 30f) * (1 - Mathf.SmoothStep(0, 1, (d - 2400f) / 1200f))); var lamp = m.MultiplyPoint3x4(new Vector3(0, 2.1f, 0.6f));
                    Graphics.RenderMesh(new RenderParams(_halo) { matProps = q.glow, worldBounds = new Bounds(lamp, Vector3.one * (size * 2.2f)), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, _card, 0, Matrix4x4.Translate(lamp));
                }
            }

            // ------------------------------------------------------------------ walls and drifts (Vistas.Ground.cs)
            List<Piece> _pieces = new List<Piece>(); readonly Plane[] _view = new Plane[6]; Piece _busy; const float Fade = 18f; static readonly int HomeId = Shader.PropertyToID("_TgHomeLand");
            IEnumerator Ground(bool blind)
            {
                var soil = new Soil { town = Town.Town.One, home = Shader.GetGlobalVector(HomeId) }; var job = Task.Run(() => Pieces(soil)); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogError("[Vistas] " + job.Exception.GetBaseException()); yield break; } var all = job.Result;
                foreach (var p in all)
                {
                    p.r = (p.plain.hi - p.plain.lo).magnitude / 2; var m = Up("ground", p.plain, p.wall); p.plain = null; if (p.wall) { p.solid = m; var bake = Solids.Ready(m); while (!bake.IsCompleted) yield return null; var g = new GameObject("old wall"); g.transform.SetParent(transform, false); g.transform.position = p.foot; Solids.Now(m); g.AddComponent<MeshCollider>().sharedMesh = m; g.isStatic = true; }
                    if (!blind) { p.far = m; p.a = new MaterialPropertyBlock(); p.b = new MaterialPropertyBlock(); foreach (var q in new[] { p.a, p.b }) { q.SetFloat(SwayId, p.sway); q.SetColor(LitId, Color.clear); } _pieces.Add(p); } yield return null;
                }
            }
            static Mesh Up(string name, Heap h, bool keep)
            {
                const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers; var m = new Mesh { name = name }; int n = h.t.Count; m.SetVertexBufferParams(h.v.Count, Layout); m.SetVertexBufferData(h.v, 0, 0, h.v.Count, 0, Fast);
                if (h.v.Count < 65000) { var few = new ushort[n]; for (int i = 0; i < n; i++) few[i] = (ushort)h.t[i]; m.SetIndexBufferParams(n, IndexFormat.UInt16); m.SetIndexBufferData(few, 0, 0, n, Fast); } else { m.SetIndexBufferParams(n, IndexFormat.UInt32); m.SetIndexBufferData(h.t, 0, 0, n, Fast); }
                m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, n), Fast); var b = new Bounds(); b.SetMinMax(h.lo, h.hi); m.bounds = b; if (!keep) m.UploadMeshData(true); return m;
            }
            void Lie(Vector3 eye)
            {
                var cam = Camera.main; if (cam == null || _pieces.Count == 0) return; bool all = Drone.Full; if (!all) GeometryUtility.CalculateFrustumPlanes(cam, _view); Piece want = null; float best = 1e9f;
                if (_busy != null && _busy.job.IsCompleted) { if (_busy.job.IsFaulted) Debug.LogError("[Vistas] " + _busy.job.Exception.GetBaseException()); else if (_busy.job.Result.t.Count > 0) _busy.close = Up("ground, near", _busy.job.Result, false); if (_busy.close == null) _busy.near = 0; _busy.job = null; _busy = null; }
                for (int i = 0; i < _pieces.Count; i++)
                {
                    var p = _pieces[i]; float d = (p.foot - eye).magnitude; if (d > p.gone * 1.2f) continue;
                    if (p.close != null && d > p.near + 90f) { Destroy(p.close); p.close = null; p.reach = 0; } else if (p.close == null && p.job == null && p.near > 0 && d < p.near + 45f && d < best) { best = d; want = p; }
                    // (what has only just been made comes in over half a second, however near one is)
                    if (p.close != null && p.reach < p.near) p.reach = Mathf.Min(p.near, p.reach + Time.deltaTime * 110f); if (d > 60f && !all) { var at = p.foot; bool seen = true; for (int k = 0; k < 6 && seen; k++) seen = _view[k].GetDistanceToPoint(at) > -p.r - 2f; if (!seen) continue; }
                    if (p.wrote != p.reach) { p.wrote = p.reach; p.a.SetVector(BandId, new Vector4(-2, -1, p.reach, p.reach + Fade)); p.b.SetVector(BandId, p.close != null ? new Vector4(p.reach, p.reach + Fade, p.gone * 0.8f, p.gone) : new Vector4(-2, -1, p.gone * 0.8f, p.gone)); }
                    if (p.close != null && d < p.reach + Fade) { Graphics.RenderMesh(new RenderParams(_mat) { matProps = p.a, shadowCastingMode = p.wall ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true }, p.close, 0, Matrix4x4.Translate(p.foot)); Drawn += (int)(p.close.GetIndexCount(0) / 3); }
                    if ((p.close == null || d > p.reach) && d < p.gone) { Graphics.RenderMesh(new RenderParams(_mat) { matProps = p.b, shadowCastingMode = p.wall && d < 120f ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true }, p.far, 0, Matrix4x4.Translate(p.foot)); Drawn += (int)(p.far.GetIndexCount(0) / 3); }
                }
                if (want != null && _busy == null) { _busy = want; want.job = Task.Run(want.make); }
            }

            // ------------------------------------------------------------------ steam
            const int Most = 96; Mesh _puffs; Vector3[] _v; Color[] _c; Vector2[] _u1, _u2; readonly Puff[] _p = new Puff[Most];
            struct Puff { public Vector3 at; public float d, size, a, thick, seed, glow; }
            void Puffs()
            {
                _v = new Vector3[Most * 4]; _c = new Color[Most * 4]; _u1 = new Vector2[Most * 4]; _u2 = new Vector2[Most * 4]; var uv = new Vector2[Most * 4]; var tri = new int[Most * 6];
                for (int i = 0; i < Most; i++) { int a = i * 4, t = i * 6; uv[a] = new Vector2(-1, -1); uv[a + 1] = new Vector2(1, -1); uv[a + 2] = new Vector2(1, 1); uv[a + 3] = new Vector2(-1, 1); tri[t] = a; tri[t + 1] = a + 2; tri[t + 2] = a + 1; tri[t + 3] = a; tri[t + 4] = a + 3; tri[t + 5] = a + 2; }
                _puffs = new Mesh { name = "vista steam" }; _puffs.MarkDynamic(); _puffs.vertices = _v; _puffs.uv = uv; _puffs.normals = new Vector3[Most * 4]; _puffs.colors = _c; _puffs.triangles = tri;
            }
            static float Rnd(int n) { uint h = (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xffffff) / 16777216f; }
            void Smoke(Vector3 eye)
            {
                if (_plume == null) return; var cam = Camera.main; if (cam == null) return; double now = Craft.Now; int n = 0; float day = 0, dusk = 0, night = 0; if (DayCycle.On) DayCycle.Weights(DayCycle.Minute, out day, out dusk, out night);
                for (int k = 0; k < Steams.Count; k++)
                {
                    var s = Steams[k]; float d = (s.at - eye).magnitude, here = 1 - Mathf.SmoothStep(0, 1, (d - 3600f) / 900f); if (here <= 0.001f) continue; float climb = s.high * 0.55f;      // (seconds to the top: a little under two meters a second)
                    for (int i = 0; i < s.n && n < Most; i++)
                    {
                        double turn = now / climb + i / (double)s.n; float a = (float)(turn - System.Math.Floor(turn)); int which = (int)(System.Math.Floor(turn) % 997) * 24 + i + k * 7919; float seed = Rnd(which), side = Rnd(which + 7) - 0.5f, h = s.high * Mathf.Pow(a, 0.85f);
                        // (it leans with the wind, more the higher it is, and thins out slowly)
                        var at = s.at + Vector3.up * (h + s.wide * 0.18f) + new Vector3(0.86f, 0, 0.50f) * (s.high * 0.42f * Mathf.Pow(a, 1.7f)) + new Vector3(Mathf.Sin(seed * 40 + a * 3), 0, Mathf.Cos(seed * 31 + a * 2.6f)) * (s.wide * 0.35f * (0.5f + a)) + new Vector3(-0.50f, 0, 0.86f) * (side * s.wide * 0.9f * (0.4f + a));
                        _p[n++] = new Puff { at = at, d = (at - eye).sqrMagnitude, size = s.wide * Mathf.Lerp(0.42f, 1.55f, Mathf.Pow(a, 0.7f)) * (0.8f + 0.4f * Rnd(which + 3)), a = a, seed = seed, thick = Mathf.SmoothStep(0, 1, a / 0.14f) * Mathf.Pow(1 - a, 1.15f) * 0.62f * s.much * here, glow = s.glow * Mathf.Exp(-a * 9f) * (0.25f + 0.55f * dusk + 0.65f * night) };
                    }
                }
                if (n == 0) return; for (int i = 1; i < n; i++) { var q = _p[i]; int j = i - 1; while (j >= 0 && _p[j].d < q.d) { _p[j + 1] = _p[j]; j--; } _p[j + 1] = q; }      // (the furthest first)
                var right = cam.transform.right; var up = cam.transform.up; Vector3 lo = _p[0].at, hi = lo;
                for (int k = 0; k < Most; k++)
                {
                    int v = k * 4; if (k >= n) { _v[v] = _v[v + 1] = _v[v + 2] = _v[v + 3] = _p[0].at; for (int q = 0; q < 4; q++) _c[v + q] = Color.clear; continue; }
                    var p = _p[k]; float turn = (p.seed - 0.5f) * 1.2f + p.a * (p.seed - 0.5f) * 0.8f, co = Mathf.Cos(turn), si = Mathf.Sin(turn); var r = (right * co + up * si) * p.size; var u = (up * co - right * si) * p.size; _v[v] = p.at - r - u; _v[v + 1] = p.at + r - u; _v[v + 2] = p.at + r + u; _v[v + 3] = p.at - r + u; lo = Vector3.Min(lo, p.at - Vector3.one * p.size); hi = Vector3.Max(hi, p.at + Vector3.one * p.size);
                    var c = new Color(0.94f, 0.95f, 0.97f, p.thick); for (int q = 0; q < 4; q++) { _c[v + q] = c; _u1[v + q] = new Vector2(p.seed * 13f, p.size); _u2[v + q] = new Vector2(p.glow, 0); }
                }
                _puffs.vertices = _v; _puffs.colors = _c; _puffs.uv2 = _u1; _puffs.uv3 = _u2; var b = new Bounds(); b.SetMinMax(lo, hi); _puffs.bounds = b; Graphics.RenderMesh(new RenderParams(_plume) { worldBounds = b, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, _puffs, 0, Matrix4x4.identity);
            }

            // ------------------------------------------------------------------ lamps, all of them steady
sealed class Lit { public Lamp l; public Light g; public MaterialPropertyBlock p; public float on; }
            readonly List<Lit> _lamps = new List<Lit>(); Mesh _card; Material _halo; static readonly int SizeId = Shader.PropertyToID("_Size"), StrengthId = Shader.PropertyToID("_Strength");
            void Hang(Lamp l)
            {
                var g = new GameObject("lamp").AddComponent<Light>(); g.transform.SetParent(transform, false); g.transform.position = l.at; g.type = LightType.Point; g.range = l.range; g.color = l.color; g.shadows = LightShadows.None; g.intensity = 0; g.enabled = false; var q = new Lit { l = l, g = g }; _lamps.Add(q); if (l.halo <= 0) return;
                if (_halo == null) { var sh = Resources.Load<Shader>("Shaders/Halo"); if (sh == null) return; _halo = new Material(sh) { name = "vista lamps" }; _halo.SetFloat("_Rays", 0); _card = new Mesh { name = "card" }; _card.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }; _card.triangles = new[] { 0, 1, 2, 0, 2, 3 }; }
                q.p = new MaterialPropertyBlock(); q.p.SetColor("_Color", l.color * 0.9f); q.p.SetColor("_Second", Color.Lerp(l.color, Color.white, 0.25f)); q.p.SetFloat("_Rays", 0);
            }
            void Glow(Vector3 eye)
            {
                float even = Town.HomeLights.Now;
                for (int i = 0; i < _lamps.Count; i++)
                {
                    var q = _lamps[i]; var l = q.l; var g = q.g; float d = (l.at - eye).magnitude; q.on = Mathf.MoveTowards(q.on, l.always ? 1f : even, Time.deltaTime * 0.4f); float now = (1 - Mathf.SmoothStep(0, 1, (d - 160f - l.range) / 120f)) * q.on * l.power;
                    if (Mathf.Abs(now - g.intensity) > 0.002f) g.intensity = now; bool lit = now > 0.004f; if (g.enabled != lit) g.enabled = lit;
                    // (a soft round glow about the lamp that carries far over the water: it neither turns nor trembles, and grows a little with the distance so that it stays a glow and never a point)
                    if (q.p == null || q.on < 0.01f || d > 6000f) continue; float size = l.halo * (1f + d / 420f); q.p.SetFloat(SizeId, size); q.p.SetFloat(StrengthId, q.on * 0.55f * Mathf.Exp(-d / 3200f) * Mathf.SmoothStep(0, 1, (d - 6f) / 30f) * (1 - Mathf.SmoothStep(0, 1, (d - 4800f) / 1200f)));
                    Graphics.RenderMesh(new RenderParams(_halo) { matProps = q.p, worldBounds = new Bounds(l.at, Vector3.one * (size * 2.2f)), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, _card, 0, Matrix4x4.Translate(l.at));
                }
            }
            void Dark() { for (int i = 0; i < _lamps.Count; i++) if (_lamps[i].g.enabled) _lamps[i].g.enabled = false; }
        }
    }
}
