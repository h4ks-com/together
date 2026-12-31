using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Fly;
using Together.Moving;
using Together.Net;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Ships
{
    /// <summary>What the marks say beyond ShipPlan: how each moving part is turned or slid (moves), and how wide she is at the water (Resources/Ships/{id}_water.json, by Art/ships/waterline.py).</summary>
    public sealed class ShipLines
    {
        public sealed class Move { public float[] axis, slide; public float angle; public Vector3 Axis => axis != null ? ShipPlan.V(axis) : Vector3.up; public Vector3 Slide => ShipPlan.V(slide); }
        public Dictionary<string, Move> moves = new Dictionary<string, Move>(); public float z0, step = 1; public float[] low, mid, high;
        static readonly Dictionary<string, ShipLines> _all = new Dictionary<string, ShipLines>();
        public static ShipLines Of(ShipPlan p)
        {
            if (_all.TryGetValue(p.id, out var l)) return l; l = null; var w = Resources.Load<TextAsset>("Ships/" + p.id + "_water"); if (w != null) l = JsonConvert.DeserializeObject<ShipLines>(w.text);
            if (l == null || l.mid == null) { const int N = 48; l = new ShipLines { z0 = -p.length / 2, step = p.length / (N - 1), low = new float[N], mid = new float[N], high = new float[N] }; for (int i = 0; i < N; i++) { float u = Mathf.Abs(i * 2f / (N - 1) - 1); l.low[i] = l.mid[i] = l.high[i] = p.beam / 2 * Mathf.Sqrt(Mathf.Max(0, 1 - u * u * u)) * 0.95f; } }
            var t = Resources.Load<TextAsset>("Ships/" + p.id + "_marks"); if (t != null && JObject.Parse(t.text)["moves"] is JObject m) l.moves = m.ToObject<Dictionary<string, Move>>(); return _all[p.id] = l;
        }
        public Move Of(string node) => node != null && moves.TryGetValue(node, out var m) ? m : null;
        /// <summary>From her middle line to the inside of her planking, at this height by the waterline.</summary>
        public float Half(float z, float y) { float u = (z - z0) / step; if (u < 0 || u >= mid.Length - 1) return 0; int k = (int)u; float f = u - k; var o = y < 0 ? low : high; float a = Mathf.Lerp(mid[k], mid[k + 1], f), b = Mathf.Lerp(o[k], o[k + 1], f); return Mathf.Lerp(a, b, Mathf.Abs(y) / 1.6f); }
    }

    /// <summary>What is seen of her sailing: canvas that is let down, fills and slowly luffs, yards that come round, wheel, rudders and capstan turning, the wake and the white
    /// at her bow, the dust she leaves in the air; and the sea kept out of her.</summary>
    public partial class Ship
    {
        ShipLines _lines; public ShipLines Lines => _lines ??= ShipLines.Of(plan);
        /// <summary>A part that turns or slides, by how far it is open.</summary>
        sealed class Part_ { public Transform t; public Quaternion rest; public Vector3 at, axis, slide; public float angle, last = -9; public void Set(float k) { if (Mathf.Abs(k - last) < 0.0004f) return; last = k; if (slide != Vector3.zero) t.localPosition = at + slide * k; else t.localRotation = Quaternion.AngleAxis(angle * k, axis) * rest; } }
        Part_ PartOf(string node, float angle = 0, Vector3? axis = null)
        {
            var t = Node(node); if (t == null || t.parent == null) return null; var m = Lines.Of(node); var p = t.parent; return new Part_ { t = t, rest = t.localRotation, at = t.localPosition, angle = m != null && m.axis != null ? m.angle : angle, axis = p.InverseTransformDirection(transform.TransformDirection(axis ?? m?.Axis ?? Vector3.up)).normalized, slide = m?.slide != null ? p.InverseTransformVector(transform.TransformVector(m.Slide)) : Vector3.zero };
        }
        sealed class Cloth { public ShipPlan.Sail s; public SailModel.Sheet sheet; public Rigged r; public Transform[] t; public Vector3[] size; public Transform furled; public Part_ yard; public bool fore, jib; public float full, seed, fullV; public Spring boom, turned; public bool begun; public int which = -1; }
        readonly List<Cloth> _cloths = new List<Cloth>(); Part_ _wheelPart, _rudS, _rudP, _capPart, _bellPart, _gatePart, _leverPart; float _wheelAt, _wheelV, _rudV, _capAt, _cableWas, _rudAt; bool _drawn; double _bellAt = -99; GameObject _pool;

        void RigMade()
        {
            _drawn = !Town.Town.Blind && !NetGame.Headless; _gatePart = plan.well != null ? PartOf(plan.well.gate) : null; if (!_drawn || model == null) return;
            foreach (var n in new[] { "water_mask" }) { var m = Node(n); if (m != null) foreach (var r in m.GetComponentsInChildren<Renderer>()) r.enabled = false; }      // (the sea is kept out by the water's own shader)
            for (int i = 0; i < plan.sails.Count; i++)
            {
                var s = plan.sails[i]; var t = Node(s.node); if (t == null) continue; var a = Air.sheets[i]; bool fore = a.fore; var c = new Cloth { s = s, sheet = a, r = rigs[a.mast], t = new[] { t, Node(s.node + "_torn"), Node(s.node + "_rags") }, furled = Node(s.furled), fore = fore, jib = (s.kind ?? "").Contains("jib"), seed = i * 1.7f };
                c.size = Array.ConvertAll(c.t, q => q != null ? q.localScale : Vector3.one); c.yard = s.yard != null ? PartOf(s.yard, 1, Vector3.up) : null; if (c.yard != null) c.yard.angle = 1; _cloths.Add(c);
            }
            var wheel = plan.places.Find(p => p.kind == "wheel")?.node ?? plan.places.Find(p => p.kind == "helm")?.node; _wheelPart = PartOf(wheel, 1, Vector3.forward); if (_wheelPart != null) { _wheelPart.angle = 1; _wheelPart.slide = Vector3.zero; } _rudS = PartOf("rudder_starboard", 35); _rudP = PartOf("rudder_port", 35); _capPart = PartOf("capstan", 360); _bellPart = PartOf("bell", 25, Vector3.right); _leverPart = PartOf("gate_lever", 70, Vector3.right);
            if (plan.well != null && plan.well.min != null) Pond(); _wake = new ShipWake(key, transform.parent, plan.length, plan.beam); _trail = new ShipDust(this);
        }
        void RigGone() { _wake?.Gone(); _trail?.Gone(); _wake = null; _trail = null; }
        ShipWake _wake; ShipDust _trail;

        // the sea standing in the boat pool: a sheet of its own, always level
        void Pond()
        {
            Vector3 a = ShipPlan.V(plan.well.min), b = ShipPlan.V(plan.well.max); float w = (b.x - a.x) / 2 + 0.12f, l = (b.z - a.z) / 2 + 0.06f; _pool = new GameObject("pool water"); _pool.transform.SetParent(transform, false); _pool.transform.localPosition = new Vector3((a.x + b.x) / 2, 0, (a.z + b.z) / 2); var m = new Mesh { name = "pool water" };
            m.vertices = new[] { new Vector3(-w, 0, -l), new Vector3(-w, 0, l), new Vector3(w, 0, l), new Vector3(w, 0, -l) }; m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; m.colors = new[] { Color.white, Color.white, Color.white, Color.white }; m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; _pool.AddComponent<MeshFilter>().sharedMesh = m;
            var mat = World.Water.Make(new Color(0.42f, 0.74f, 0.76f), new Color(0.07f, 0.30f, 0.40f), 2.2f, 0.22f); mat.SetFloat("_Flow", -1); var r = _pool.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;      // (_Flow -1: this one is not cut out of the hull)
        }

        void RigTick(float dt)
        {
            _gatePart?.Set(_gateAt); if (!_drawn || model == null) return; HullCut.Ensure(); float far = (Drone.Eye - transform.position).magnitude; bool see = far < 520 || Under == this; _wake?.Tick(transform.position, Yaw, High < 0.6f && !Tied ? Air.vF : 0, far); _trail?.Tick(dt, far); if (!see) return;
            float t = (float)(Now % 3600); float air = Air.aloft;
            foreach (var c in _cloths)
            {
                if (state.fallen.Contains(c.s.mast)) continue; float set = c.r.set, torn = state.torn.TryGetValue(c.s.id, out float tt) ? tt : 0; bool show = set > 0.03f; int which = !show ? 3 : torn < 0.3f ? 0 : torn < 0.72f ? 1 : 2; if (which < 3 && c.t[which] == null) which = 0;
                if (which != c.which) { c.which = which; for (int k = 0; k < 3; k++) if (c.t[k] != null) c.t[k].gameObject.SetActive(k == which); if (c.furled != null) c.furled.gameObject.SetActive(which == 3); }
                // the yard comes round with its sail; the spanker's boom swings out to leeward
                if (c.yard != null) { if (!c.begun) { c.begun = true; c.turned.Set(c.sheet.brace); } if (!c.fore) c.yard.Set(c.turned.To(c.sheet.brace, 0.6f, 0.65f, dt)); else { float to = c.sheet.brace - 90f * Mathf.Sign(c.sheet.brace); c.yard.Set(c.boom.To(to, 0.3f, 0.65f, dt)); } }
                if (!show) continue;
                // the cloth: full, slack, aback; slack cloth moves in long slow folds
                float want = c.sheet.back, slack = Mathf.Clamp01(1 - Mathf.Abs(want) * 2.4f) * Mathf.Clamp01(air / 4f); c.full = Springs.To(c.full, want, ref c.fullV, 0.42f, 0.6f, dt); float wave = slack * (0.07f * Mathf.Sin(t * 1.9f + c.seed) + 0.05f * Mathf.Sin(t * 1.27f + c.seed * 2.3f)), belly; var z = c.size[which];
                if (c.fore) { belly = c.full * Mathf.Sign(c.sheet.brace == 0 ? 1 : c.sheet.brace); belly = Mathf.Sign(belly) * (0.14f + 0.86f * Mathf.Abs(belly)) * Mathf.Clamp01(Mathf.Abs(belly) * 12) + wave; if (Mathf.Abs(belly) < 0.03f) belly = belly < 0 ? -0.03f : 0.03f; c.t[which].localScale = c.jib ? new Vector3(z.x * belly, z.y * Mathf.Max(0.06f, set), z.z * Mathf.Max(0.06f, set)) : new Vector3(z.x * belly, z.y, z.z * Mathf.Max(0.08f, set)); }
                else { belly = c.full >= 0 ? 0.13f + 0.87f * c.full : 0.13f + 0.4f * c.full; belly = belly * Mathf.Lerp(0.6f, 1, set) + wave; if (Mathf.Abs(belly) < 0.03f) belly = 0.03f; c.t[which].localScale = new Vector3(z.x, z.y * (0.05f + 0.95f * set), z.z * belly); }
            }
            float steer = Flying ? _bank / 24f : Rudder; _wheelAt = Springs.To(_wheelAt, steer * -260f, ref _wheelV, 0.8f, 0.65f, dt); _wheelPart?.Set(_wheelAt); _rudAt = Springs.To(_rudAt, steer, ref _rudV, 0.8f, 1f, dt); _rudS?.Set(-_rudAt * 0.85f); _rudP?.Set(-_rudAt * 0.85f);
            if (_capPart != null) { float d = Cable - _cableWas; _cableWas = Cable; if (Mathf.Abs(d) < 0.1f) _capAt = Mathf.Repeat(_capAt + ((HandsOn("capstan") > 0 || state.crew > 0 && !state.anchored) && Cable > 0.02f ? 38f / 360f * dt : d * 7f), 1); _capPart.Set(_capAt); }
            if (_bellPart != null) { float b = (float)(Now - _bellAt); _bellPart.Set(b < 0 || b > 9 ? 0 : Mathf.Sin(b * Mathf.PI * 2 / 1.5f) * Mathf.Exp(-b / 1.8f)); } _leverPart?.Set(Mathf.SmoothStep(0, 1, Mathf.Clamp01(_gateAt * 4)) * (GateOpen ? 1 : 0) + (GateOpen ? 0 : Mathf.Clamp01(_gateAt)));
            if (_pool != null && far < 90) { _pool.transform.rotation = Quaternion.Euler(0, Yaw, 0); if (!_pool.activeSelf) _pool.SetActive(true); } else if (_pool != null && _pool.activeSelf) _pool.SetActive(false);
        }

        // ------------------------------------------------------------------ no sea inside a hull (the other half is in Water.shader, put there by Art/ships/shader_patch.py)

        const int CutShips = 3, CutAt = 48; static readonly Matrix4x4[] _cutM = new Matrix4x4[CutShips]; static readonly Vector4[] _cutS = new Vector4[CutShips], _cutW = new Vector4[CutShips * CutAt]; static readonly Ship[] _cut = new Ship[CutShips], _cutWas = new Ship[CutShips];
        static readonly int CutN = Shader.PropertyToID("_TgHullN"), CutMs = Shader.PropertyToID("_TgHullM"), CutSs = Shader.PropertyToID("_TgHullS"), CutWs = Shader.PropertyToID("_TgHullW");
        /// <summary>Said to the water after everything has moved this frame, so the hull and the hole in the sea are never apart.</summary>
        sealed class HullCut : MonoBehaviour { static HullCut _it; public static void Ensure() { if (_it != null) return; _it = new GameObject("Hulls in the sea").AddComponent<HullCut>(); DontDestroyOnLoad(_it.gameObject); } void LateUpdate() { using (Hitches.Took("ships: sails and wake")) CutSea(); } }
        static void CutSea()
        {
            for (int i = 0; i < CutShips; i++) _cut[i] = null; var eye = Drone.Eye; int n = 0;
            for (int i = 0; i < CutShips; i++) { Ship best = null; float bd = 160 * 160; foreach (var s in All) { if (s.High > 6 || s.Flooded || Array.IndexOf(_cut, s) >= 0) continue; float d = (s.transform.position - eye).sqrMagnitude; if (d < bd) { bd = d; best = s; } } if (best == null) break; _cut[n++] = best; }
            bool widths = false;
            for (int i = 0; i < n; i++)
            {
                var s = _cut[i]; var l = s.Lines; _cutM[i] = s.transform.worldToLocalMatrix; _cutS[i] = new Vector4(l.z0, 1f / l.step, -s.plan.draft, 3.2f); if (_cutWas[i] == s) continue; _cutWas[i] = s; widths = true; for (int k = 0; k < CutAt; k++) _cutW[i * CutAt + k] = k < l.mid.Length ? new Vector4(l.low[k], l.mid[k], l.high[k], 0) : Vector4.zero;
            }
            Shader.SetGlobalFloat(CutN, n); if (n == 0) return; Shader.SetGlobalMatrixArray(CutMs, _cutM); Shader.SetGlobalVectorArray(CutSs, _cutS); if (widths) Shader.SetGlobalVectorArray(CutWs, _cutW);
        }
    }

    /// <summary>A strip of soft cloud lying on the sea or hanging in the air, that is laid down behind something and fades (no engine objects made while it runs).</summary>
    abstract class Ribbon
    {
        readonly GameObject _go; readonly Mesh _mesh; protected readonly Vector3[] v; protected readonly Color32[] c; protected readonly Vector2[] uv; readonly MeshRenderer _r; bool _on = true, _empty;
        protected Ribbon(string key, Transform parent, string name, string shader, int points, int strips, int queue)
        {
            _go = new GameObject(key + " " + name); _go.transform.SetParent(parent, false); _go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); int n = points * strips * 2; v = new Vector3[n]; c = new Color32[n]; uv = new Vector2[n]; var tri = new int[(points - 1) * strips * 6]; int k = 0; for (int q = 0; q < strips; q++) for (int i = 0; i < points - 1; i++) { int a = (q * points + i) * 2; tri[k++] = a; tri[k++] = a + 1; tri[k++] = a + 2; tri[k++] = a + 1; tri[k++] = a + 3; tri[k++] = a + 2; }
            _mesh = new Mesh { name = name }; _mesh.MarkDynamic(); _mesh.vertices = v; _mesh.colors32 = c; _mesh.uv = uv; _mesh.triangles = tri; _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60000f); _go.AddComponent<MeshFilter>().sharedMesh = _mesh; _r = _go.AddComponent<MeshRenderer>(); _r.shadowCastingMode = ShadowCastingMode.Off; _r.receiveShadows = false; var sh = Resources.Load<Shader>("Shaders/" + shader); if (sh == null) { Debug.LogWarning("[Ships] no shader " + shader); _r.enabled = false; } else _r.sharedMaterial = new Material(sh) { name = name, renderQueue = queue };
        }
        protected void Show(bool on) { if (_on == on || _r == null) return; _on = on; _go.SetActive(on); }
        protected void Send(bool any) { if (!any && _empty) return; _empty = !any; _mesh.SetVertices(v); _mesh.SetColors(c); _mesh.SetUVs(0, uv); }
        public void Gone() { if (_r != null) UnityEngine.Object.Destroy(_r.sharedMaterial); if (_go != null) UnityEngine.Object.Destroy(_go); UnityEngine.Object.Destroy(_mesh); }
        protected static Color32 White(float a) => new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
    }

    /// <summary>The wake: a pale road behind her and two long lines of foam running out from her bow, all of it slowly fading.</summary>
    sealed class ShipWake : Ribbon
    {
        const int N = 44; const float Every = 3.2f; readonly Vector3[] _mid = new Vector3[N], _bow = new Vector3[N], _side = new Vector3[N]; readonly float[] _v = new float[N], _born = new float[N]; int _n; Vector3 _last; readonly float _gap, L, B;
        public ShipWake(string key, Transform parent, float length, float beam) : base(key, parent, "wake", "ShipFoam", N + 1, 3, 2985) { L = length; B = beam; _gap = length > 40 ? 4.2f : length > 12 ? Every : 1.6f; }
        /// <summary>ahead: how fast she goes (backwards below nothing); 0 while she makes no wake.</summary>
        public void Tick(Vector3 here, float yaw, float ahead, float far)
        {
            bool near = far < 650; Show(near); if (!near) { _n = 0; return; } float now = Time.time, v = Mathf.Abs(ahead); var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var r = new Vector3(f.z, 0, -f.x); here.y = 0; float dir = ahead < 0 ? -1 : 1;
            Vector3 stern = here - f * (L * 0.43f * dir), bow = here + f * (L * 0.40f * dir);
            if (v > 0.5f && (_n == 0 || (here - _last).sqrMagnitude > _gap * _gap)) { _last = here; int m = Mathf.Min(_n, N - 1); for (int i = m; i > 0; i--) { _mid[i] = _mid[i - 1]; _bow[i] = _bow[i - 1]; _side[i] = _side[i - 1]; _v[i] = _v[i - 1]; _born[i] = _born[i - 1]; } _mid[0] = stern; _bow[0] = bow; _side[0] = r; _v[0] = v; _born[0] = now; _n = Mathf.Min(N, _n + 1); }
            while (_n > 0 && now - _born[_n - 1] > 34) _n--; float calm = World.BigWater.One != null ? World.BigWater.One.Calm(here.x, here.z) : 1, amp = Town.Town.Swell * calm;
            for (int i = 0; i <= N; i++)
            {
                bool live = i == 0 || i - 1 < _n; int k = Mathf.Clamp(i - 1, 0, Mathf.Max(0, _n - 1)); Vector3 mid = i == 0 ? stern : _mid[k], b = i == 0 ? bow : _bow[k], s = i == 0 ? r : _side[k]; float vv = i == 0 ? v : _v[k], age = i == 0 ? 0 : now - _born[k]; if (!live || _n == 0) { vv = 0; mid = stern; b = bow; }
                float end = Mathf.Clamp01((_n - i) / 6f), go = Mathf.Clamp01((vv - 0.5f) / 6f), w = B * (0.30f + 0.04f * Mathf.Sqrt(age)) + age * 0.05f, y = Ship.World_Sea + 0.05f; Put(0, i, mid, s, -w, w, y, go * 0.75f * Mathf.Exp(-age / 11f) * end, age, amp, vv);
                float o = B * 0.36f + age * vv * 0.17f, half = 0.03f * B + 0.10f * age; for (int q = 0; q < 2; q++) { float g = q == 0 ? 1 : -1; Put(1 + q, i, b, s, g * (o - half), g * (o + half * 1.3f), y, go * 0.8f * Mathf.Exp(-age / 6.5f) * end, age, amp, vv); }
            }
            Send(_n > 0);
        }
        void Put(int strip, int i, Vector3 p, Vector3 s, float a, float b, float y, float alpha, float age, float amp, float speed)
        {
            int k = (strip * (N + 1) + i) * 2; Vector3 l = p + s * a, r = p + s * b; l.y = y + World.Water.Swell(l, amp); r.y = y + World.Water.Swell(r, amp); v[k] = l; v[k + 1] = r; c[k] = c[k + 1] = White(alpha); uv[k] = new Vector2(0, age); uv[k + 1] = new Vector2(1, age);
        }
    }

    /// <summary>The dust she flies on: a long soft veil of pale gold and rose behind her keel, steady, thinning out over some seconds.</summary>
    sealed class ShipDust : Ribbon
    {
        const int N = 40; readonly Ship ship; readonly Vector3[] _p = new Vector3[N], _s = new Vector3[N]; readonly float[] _born = new float[N]; int _n; Vector3 _last; float _on; ParticleSystem _motes; Material _mote;
        public ShipDust(Ship s) : base(s.key, s.transform.parent, "dust", "ShipDust", N + 1, 3, 3010) { ship = s; }
        public void Tick(float dt, float far)
        {
            bool fly = ship.Flying && ship.DustLeft > 0 || ship.RunningUp; _on = Mathf.MoveTowards(_on, fly ? 1 : 0, dt / 2.5f); bool any = (_on > 0 || _n > 0) && far < 1500; Show(any); Motes(fly && far < 260); if (!any) { _n = 0; return; }
            var t = ship.transform; float now = Time.time, L = ship.plan.length, B = ship.plan.beam; Vector3 at = t.TransformPoint(new Vector3(0, -ship.plan.draft * 0.25f, -L * 0.44f)), side = t.right; if (fly && (_n == 0 || (at - _last).sqrMagnitude > 25)) { _last = at; for (int i = Mathf.Min(_n, N - 1); i > 0; i--) { _p[i] = _p[i - 1]; _s[i] = _s[i - 1]; _born[i] = _born[i - 1]; } _p[0] = at; _s[0] = side; _born[0] = now; _n = Mathf.Min(N, _n + 1); } while (_n > 0 && now - _born[_n - 1] > 13) _n--; float last = _n == N ? Mathf.Clamp01((at - _last).magnitude / 5f) : 0;      // (it begins as nothing at her keel and ends as nothing: no edge of it anywhere, and none that jumps as it is laid down)
            for (int i = 0; i <= N; i++)
            {
                bool live = i == 0 || i - 1 < _n; int k = Mathf.Clamp(i - 1, 0, Mathf.Max(0, _n - 1)); Vector3 p = i == 0 || !live ? at : _p[k], s = i == 0 || !live ? side : _s[k]; float age = i == 0 || !live ? 0 : now - _born[k], a = live && _n > 0 ? _on * Mathf.Exp(-age / 4.5f) * Mathf.Clamp01((_n - i - last) / 5f) * Mathf.Clamp01((12.5f - age) / 3f) * Mathf.SmoothStep(0, 1, age / 2.2f) : 0; p += Vector3.down * age * 0.18f;
                for (int q = 0; q < 3; q++) { float o = (q - 1) * B * 0.30f, w = B * 0.16f + age * 0.22f; var up = q == 1 ? Vector3.down * 0.4f : Vector3.zero; int j = (q * (N + 1) + i) * 2; v[j] = p + s * (o - w) + up; v[j + 1] = p + s * (o + w) + up; c[j] = c[j + 1] = Tint(q, a * (q == 1 ? 0.55f : 0.42f)); uv[j] = new Vector2(0, age); uv[j + 1] = new Vector2(1, age); }
            }
            Send(true);
        }
        static Color32 Tint(int q, float a) { var c = q == 1 ? new Color32(255, 226, 158, 0) : new Color32(255, 196, 214, 0); c.a = (byte)(Mathf.Clamp01(a) * 255); return c; }
        // soft motes that hang where she has been: each comes and goes over seconds, and is as bright all the while as it ever is
        void Motes(bool on)
        {
            if (_motes == null)
            {
                if (!on) return; var sh = Resources.Load<Shader>("Shaders/ShipDust"); if (sh == null) return; var go = new GameObject("motes"); go.transform.SetParent(ship.transform, false); go.transform.localPosition = new Vector3(0, -ship.plan.draft * 0.4f, -ship.plan.length * 0.12f); _motes = go.AddComponent<ParticleSystem>(); _motes.Stop(); var m = _motes.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.30f); m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 0.88f, 0.60f, 0.42f), new Color(1, 0.76f, 0.86f, 0.42f)); m.maxParticles = 500; m.gravityModifier = 0.012f;
                var e = _motes.emission; e.rateOverTime = 60; var s = _motes.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(ship.plan.beam * 0.75f, 1.2f, ship.plan.length * 0.65f); var c = _motes.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) }); c.color = g; var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = _mote = new Material(sh) { renderQueue = 3011 }; _mote.SetFloat("_Round", 1); r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (on && !_motes.isEmitting) _motes.Play(); else if (!on && _motes.isEmitting) _motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
