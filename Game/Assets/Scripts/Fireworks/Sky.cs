using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Fireworks
{
    /// <summary>One star of a burst, in the burst's own space (metres, y up). It leaves "from" with speed "way", slows by "drag" (so it comes to
    /// rest at from + way / drag), sinks by "fall" (1: as a stone does, against that drag), and can glide on by "glide" from second "glideAt",
    /// taking "glideFor" seconds. In a burst with a road (a creature), from.x is how far behind the head it rides, y and z beside the road.</summary>
    public struct Star
    {
        public Vector3 from, way, glide; public float drag, fall, delay, life, size, tail, glideAt, glideFor; public Color a, b;
    }

    /// <summary>One thing in the sky, drawn in one go: a rocket's climb, a round of stars, a picture, a dragon.</summary>
    public sealed class Burst
    {
        /// <summary>Where it opens, and when, in seconds from its show's start.</summary>
        public Vector3 at; public float start;
        /// <summary>Turned to whoever looks (each to their own eyes), once, as it opens: for pictures and words. Else "turn" is how it stands.</summary>
        public bool faces; public Quaternion turn = Quaternion.identity;
        /// <summary>Seconds in which a star comes up to its full light. Never under Softest: nothing in this sky starts with a bang.</summary>
        public float open = 1f; public const float Softest = 0.7f;
        /// <summary>Seconds before stars begin to sink (pictures hang first).</summary>
        public float hang;
        /// <summary>How bright its stars are (1 is ordinary), and how much light it gives to the land (0: none, a rocket's spark; 1: a large round).</summary>
        public float bright = 1f, light = 1f; public Color glow = Color.white;
        /// <summary>The road a creature takes (points beside "at", up to 32), how fast (metres a second); wings: how far, how quick, and how much later toward the tail.</summary>
        public Vector3[] road; public float speed = 20f; public Vector3 beat;
        /// <summary>Carried by the wind (metres a second).</summary>
        public Vector3 drift;
        public readonly List<Star> stars = new List<Star>();
        /// <summary>What share of its life a star keeps its full light before it begins to fade (0.5 for a round; near 1 for what flies on or hangs as a picture).</summary>
        public float keep = 0.5f;
        /// <summary>The whole thing turns slowly about its own middle: round this axis (its own), so many radians a second; spinFor above 0: it eases to rest after so many seconds.</summary>
        public Vector3 spin; public float spinFor;
        /// <summary>Swaying as leaves do: how far (metres), how quick (radians a second); stars near each other sway together. On a road: a tail that wags, so far sideways for each metre behind the head.</summary>
        public Vector2 sway;
        /// <summary>Growing and shrinking gently, as a jellyfish swims or a heart beats: by what share, how quick (radians a second).</summary>
        public Vector2 pulse;
        /// <summary>Its stars are drawn out along the way they travel, soft at both ends: so many seconds of their way before and behind their place (0: round dots). Drawn as long as the gap from one to
        /// the next, a row passes any place in the sky as one even line and not as beads. Below 0: each star by its own "tail", which then is no tail: for creatures, letters and wheels.</summary>
        public float drawn;
        /// <summary>For stars that glide from one picture into the next: how far their paths bow aside (a share of the way, all to the same hand, so those that would meet pass each other) and how much
        /// dimmer they are half way (0 to 1); their color turns with the way they have come. Such a burst takes over the light of the one before: it comes up exactly as that one fades (see hands).</summary>
        public Vector2 flow;
        /// <summary>Hands its light over to the next: goes out between the share "keep" of its life and its end, by the measure the next comes up by, so that the two together stay as bright as one.</summary>
        public bool hands;
        /// <summary>How much light it gives the land at second t of its own.</summary>
        public float Gives(float t, float life) { if (t <= 0 || light <= 0) return 0; float S(float a, float b) { float x = Mathf.Clamp01((t - a) / Mathf.Max(0.0001f, b - a)); return x * x * (3 - 2 * x); } return light * S(0, Opens) * (1 - (hands ? S(life * keep, life) : S(life * 0.9f * keep, life * 0.95f))); }
        /// <summary>In a crowd: how much longer than its own "open" its stars take to come up, how much wider and softer each is (the same light on more of the sky: a full sky stays full), and how much fainter what climbs through it. Settled once, as it begins (Settle), by what stands in the same part of the sky already;
        /// 1 when it has its place to itself. So quick young stars don't cut through the ones that hang there, however many are fired together and from however many boxes.</summary>
        public float slow = 1f, faint = 1f, wide = 1f;
        /// <summary>Seconds its stars really take to come up.</summary>
        public float Opens => Mathf.Max(Softest, open) * slow;
        /// <summary>What opens within so many seconds after it counts as well, the sooner the more.</summary>
        public const float Near = 2f;
        float _lasts = -1, _wide; Vector3 _mid;
        void Size() { if (_lasts >= 0) return; float r = 0, l = 0; Vector3 lo = Vector3.one * 1e6f, hi = -lo; if (road != null) foreach (var p in road) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); } foreach (var s in stars) { if (road != null) { l = Mathf.Max(l, s.delay + s.life); continue; } var p = s.from + s.way * ((1 - Mathf.Exp(-Mathf.Max(s.drag, 0.01f) * s.life)) / Mathf.Max(s.drag, 0.01f)); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); l = Mathf.Max(l, s.delay + s.life); } r = stars.Count > 0 ? (hi - lo).magnitude * 0.3f : 0; _mid = at + (stars.Count > 0 ? turn * ((lo + hi) * 0.5f) : Vector3.zero); _wide = r; _lasts = l; }
        /// <summary>there: what else is in the sky, and how many seconds ago each began when this one begins. eye: where one looks from.</summary>
        public void Settle(IEnumerable<(Burst b, float ago)> there, Vector3 eye)
        {
            if (faces || stars.Count == 0) return; Size(); float crowd = 0; var to = _mid - eye; float far = Mathf.Max(20f, to.magnitude), mine = _wide / far;
            foreach (var (o, ago) in there)
            {
                if (o == this || ago < -Near || o.stars.Count == 0 || (light > 0 || road != null) && o.light <= 0) continue; o.Size(); if (ago >= o._lasts) continue; var too = o._mid - eye; float off = Mathf.Max(20f, too.magnitude), apart = (to / far - too / off).magnitude / Mathf.Max(0.02f, mine + o._wide / off), near = 1 - Mathf.Clamp01((apart - 0.4f) / 0.7f); if (near <= 0) continue;
                crowd += near * (o.light > 0 ? Mathf.Min(1f, ago < 0 ? o.light : o.Gives(ago + Softest, o._lasts)) : 1 - Mathf.Clamp01(ago / o._lasts)) * (ago < 0 ? 1 + ago / Near : 1);
            }
            if (road != null) { wide = 1 + 0.8f * (1 - Mathf.Exp(-0.5f * crowd)); faint = 1 / (1 + 0.1f * crowd); } else if (light > 0) { slow = 1 + (1 - Mathf.Exp(-1.2f * crowd)); slow = Mathf.Max(1, Mathf.Min(slow, _lasts * 0.4f / Mathf.Max(Softest, open))); wide = 1 + 0.9f * (1 - Mathf.Exp(-0.5f * crowd)); } else faint = 1 / (1 + 0.8f * crowd);
        }
        /// <summary>A place on the road (0 its start, 1 its end), as the shader has it; its length in metres, straight from point to point.</summary>
        public Vector3 On(float q)
        {
            int n = road.Length; float x = Mathf.Clamp(q, 0f, 0.9999f) * (n - 1); int i = (int)x; float f = x - i; var p0 = road[Mathf.Max(i - 1, 0)]; var p1 = road[i]; var p2 = road[Mathf.Min(i + 1, n - 1)]; var p3 = road[Mathf.Min(i + 2, n - 1)];
            return 0.5f * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * (f * f) + (3 * p1 - p0 - 3 * p2 + p3) * (f * f * f));
        }
        public float Long { get { float l = 0; for (int j = 1; j < road.Length; j++) l += Vector3.Distance(road[j - 1], road[j]); return l; } }
        /// <summary>Joints of the tails; more for the long ones that bend (willows).</summary>
        public int joints = 5;

        public float Life { get { float m = 0; foreach (var s in stars) m = Mathf.Max(m, s.delay + s.life); return m; } }

        // ---- worked out beforehand, away from the main thread
        internal sealed class Made { public Vector3[] v; public Color[] a; public Vector4[] way, glide, times, corner, b; public int[] t; public float life, reach, road; }
        internal Made made;
        internal void Work()
        {
            Size();
            int nv = 0, nt = 0; foreach (var s in stars) { nv += 4; nt += 6; if (s.tail > 0.01f && drawn >= 0) { nv += (joints + 1) * 2; nt += joints * 6; } }
            var m = new Made { v = new Vector3[nv], a = new Color[nv], way = new Vector4[nv], glide = new Vector4[nv], times = new Vector4[nv], corner = new Vector4[nv], b = new Vector4[nv], t = new int[nt] }; int i = 0, k = 0;
            foreach (var s in stars)
            {
                var way = new Vector4(s.way.x, s.way.y, s.way.z, s.drag); var gl = new Vector4(s.glide.x, s.glide.y, s.glide.z, s.glideAt); var ti = new Vector4(s.delay, s.life, s.size, s.tail); var b = (Vector4)s.b;
                void Point(float x, float y) { m.v[i] = s.from; m.a[i] = s.a; m.way[i] = way; m.glide[i] = gl; m.times[i] = ti; m.b[i] = b; m.corner[i] = new Vector4(x, y, s.fall, s.glideFor); i++; }
                if (s.tail > 0.01f && drawn >= 0)
                {
                    int o = i; for (int j = 0; j <= joints; j++) { float f = (float)j / joints; Point(-1, f); Point(1, f); }
                    for (int j = 0; j < joints; j++) { int q = o + j * 2; m.t[k++] = q; m.t[k++] = q + 1; m.t[k++] = q + 2; m.t[k++] = q + 1; m.t[k++] = q + 3; m.t[k++] = q + 2; }
                }
                { int o = i; Point(-1, -4); Point(1, -4); Point(-1, -2); Point(1, -2); m.t[k++] = o; m.t[k++] = o + 2; m.t[k++] = o + 1; m.t[k++] = o + 1; m.t[k++] = o + 2; m.t[k++] = o + 3; }
                m.life = Mathf.Max(m.life, s.delay + s.life); m.reach = Mathf.Max(m.reach, s.from.magnitude + s.way.magnitude / Mathf.Max(0.05f, s.drag) + s.glide.magnitude + s.fall * 12f * s.life);
            }
            if (road != null) { for (int j = 1; j < road.Length; j++) m.road += Vector3.Distance(road[j - 1], road[j]); foreach (var p in road) m.reach = Mathf.Max(m.reach, p.magnitude + 60f); }
            m.reach = m.reach * (1 + Mathf.Abs(pulse.x)) + drift.magnitude * m.life + Mathf.Abs(sway.x) * 2f; made = m;
        }
    }

    /// <summary>
    /// Draws what is in the sky and looks after its light. Two rules hold for everything that comes through here, whatever a show asks for:
    /// a star takes at least Burst.Softest seconds to come up, and all the light together stays under one measure (Full): when much is up at
    /// once each thing is dimmer, eased over a second or so, so that a finale is a fuller sky, not a brighter one.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class Sky : MonoBehaviour
    {
        /// <summary>The light of this many large rounds is all there is at once.</summary>
        const float Full = 2.4f;
        /// <summary>The player's own setting: everything dimmer and slower still (0 as made, 1 calmest).</summary>
        public static float Calm { get => PlayerPrefs.GetFloat("tg.fireworks.calm", 0f); set => PlayerPrefs.SetFloat("tg.fireworks.calm", Mathf.Clamp01(value)); }

        sealed class Up { public Burst b; public bool settled; public Mesh mesh; public Quaternion turn; public MaterialPropertyBlock p; public double zero; public float bright, life, road; }
        static Sky _me; static readonly List<Up> _up = new List<Up>(); static Material _mat; static float _gain = 1f;
        static readonly int T = Shader.PropertyToID("_T"), Open = Shader.PropertyToID("_Open"), Hang = Shader.PropertyToID("_Hang"), Bright = Shader.PropertyToID("_Bright"), Drift = Shader.PropertyToID("_Drift"), Flap = Shader.PropertyToID("_Flap"), PathIs = Shader.PropertyToID("_PathIs"), Keep = Shader.PropertyToID("_Keep"), Drawn_ = Shader.PropertyToID("_Drawn"), Flow = Shader.PropertyToID("_Flow"), Wide = Shader.PropertyToID("_Wide"), Spin = Shader.PropertyToID("_Spin"), SpinFor = Shader.PropertyToID("_SpinFor"), Sway = Shader.PropertyToID("_Sway"), Path = Shader.PropertyToID("_Path"),
            Gain = Shader.PropertyToID("_TgFireGain"), FireN = Shader.PropertyToID("_TgFireN"), FireAt = Shader.PropertyToID("_TgFireAt"), FireColor = Shader.PropertyToID("_TgFireColor");
        const int Lamps = 6; static readonly Vector4[] _at = new Vector4[Lamps], _color = new Vector4[Lamps]; static readonly List<(Burst b, float ago)> _there = new List<(Burst, float)>(); static readonly List<(float l, Up u)> _lit = new List<(float, Up)>(); static bool _wasLit;

        public static int Count => _up.Count;
        /// <summary>For tests: how much light there is, before and after it is held.</summary>
        public static float Asked { get; private set; } public static float Held => _gain;

        /// <summary>Works a burst out on another thread; put it Up once that is done.</summary>
        public static Task Ready(Burst b) => Task.Run(b.Work);

        /// <summary>Into the sky. zero: the clock (Craft.Now) at its show's start; it opens at zero + b.start, which may be past or still to come.</summary>
        public static void Put(Burst b, double zero, float bright)
        {
            if (NetGame.Headless || Application.isBatchMode && !Drawn) return; if (b.made == null) b.Work(); if (b.made.v.Length == 0) return;
            if (_me == null) { var g = new GameObject("Fireworks sky"); DontDestroyOnLoad(g); _me = g.AddComponent<Sky>(); }
            if (_mat == null) _mat = new Material(Resources.Load<Shader>("Shaders/FireStar")) { name = "fire stars" };
            var m = b.made; var mesh = new Mesh { name = "burst", indexFormat = m.v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = m.v; mesh.colors = m.a; mesh.SetUVs(0, m.way); mesh.SetUVs(1, m.glide); mesh.SetUVs(2, m.times); mesh.SetUVs(3, m.corner); mesh.SetUVs(4, m.b); mesh.SetTriangles(m.t, 0, false); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (m.reach * 2f + 10f)); mesh.UploadMeshData(true);
            var p = new MaterialPropertyBlock(); p.SetFloat(Open, b.Opens * (b.flow == Vector2.zero ? 1f + Calm * 0.6f : 1f)); p.SetFloat(Hang, b.hang); p.SetFloat(Drawn_, b.drawn); p.SetFloat(Wide, b.wide); p.SetVector(Flow, b.flow); p.SetFloat(Keep, Mathf.Clamp(b.keep, 0f, 0.98f)); p.SetVector(Sway, new Vector4(b.sway.x, b.sway.y, b.pulse.x, b.pulse.y)); if (b.spin != Vector3.zero) { var ax = b.spin.normalized; p.SetVector(Spin, new Vector4(ax.x, ax.y, ax.z, b.spin.magnitude)); p.SetFloat(SpinFor, b.spinFor); } p.SetVector(Drift, Quaternion.Inverse(b.faces ? Quaternion.identity : b.turn) * b.drift);
            if (b.road != null && b.road.Length > 1) { var r = new Vector4[32]; int n = Mathf.Min(32, b.road.Length); for (int i = 0; i < n; i++) r[i] = b.road[i]; p.SetVectorArray(Path, r); p.SetVector(PathIs, new Vector4(n, b.speed, m.road, 0)); p.SetVector(Flap, b.beat); }
            _up.Add(new Up { b = b, mesh = mesh, turn = b.turn, p = p, zero = zero, bright = bright * b.bright, road = m.road }); b.made = null; m = null;
        }
        /// <summary>For tests that do draw.</summary>
        public static bool Drawn;

        /// <summary>Everything away. Softly: what is up fades within a second or two.</summary>
        public static void Clear() { _ending = _up.Count > 0; }
        static bool _ending; static float _fade = 1f;

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a)); return x * x * (3 - 2 * x); }

        void LateUpdate()
        {
            if (_up.Count == 0) { if (_wasLit) { _wasLit = false; Shader.SetGlobalFloat(FireN, 0); } _gain = 1f; _ending = false; _fade = 1f; return; }
            double now = Display.Now; float dt = Display.TestNow != null ? 1f / 30f : Mathf.Min(Time.unscaledDeltaTime, 0.1f); var cam = Camera.main; _fade = _ending ? Mathf.MoveTowards(_fade, 0f, dt / 1.6f) : 1f;
            float sum = 0; _lit.Clear();
            // (just before it begins, each takes its measure from what stands around its place)
            foreach (var u in _up) { double from = u.zero + u.b.start; if (u.settled || now < from - 0.9) continue; u.settled = true; _there.Clear(); foreach (var o in _up) if (o != u && o.zero + o.b.start <= from + Burst.Near) _there.Add((o.b, (float)(from - o.zero - o.b.start))); u.b.Settle(_there, cam != null ? cam.transform.position : new Vector3(0, 2, -230)); u.bright *= u.b.faint; u.p.SetFloat(Wide, u.b.wide); u.p.SetFloat(Open, u.b.Opens * (u.b.flow == Vector2.zero ? 1f + Calm * 0.6f : 1f)); }
            for (int i = _up.Count - 1; i >= 0; i--)
            {
                var u = _up[i]; float t = (float)(now - u.zero - u.b.start), life = u.mesh.bounds.size.x > 0 ? Life(u) : 0;
                if (t > life + 0.2f || _fade <= 0f) { Destroy(u.mesh); _up.RemoveAt(i); continue; }
                if (t < 0) continue;
                float l = u.b.Gives(t, life); sum += l; if (l > 0.02f) _lit.Add((l, u));
            }
            // (the light that will be there in a moment counts already, so it is held before it comes and not after)
            float soon = 0; foreach (var u in _up) { float t = (float)(now + 0.8 - u.zero - u.b.start); if (t > 0) { float life = Life(u); soon += u.b.Gives(t, life); } }
            Asked = sum; float want = Mathf.Min(1f, Full / Mathf.Max(0.01f, Mathf.Max(sum, soon))); _gain += (want - _gain) * (1 - Mathf.Exp(-dt * (want < _gain ? 3f : 0.7f)));
            float calm = 1f - Calm * 0.55f, g = _gain * calm * _fade; Shader.SetGlobalFloat(Gain, g);
            foreach (var u in _up)
            {
                float t = (float)(now - u.zero - u.b.start); if (t < 0) continue;
                if (u.b.faces && cam != null) { var look = u.b.at - cam.transform.position; look.y *= 0.35f; if (look.sqrMagnitude > 1f) { var q = Quaternion.LookRotation(look); u.turn = t < 0.1f ? q : Quaternion.Slerp(u.turn, q, 1 - Mathf.Exp(-dt * 0.5f)); } }
                u.p.SetFloat(T, t); u.p.SetFloat(Bright, u.bright);
                Graphics.RenderMesh(new RenderParams(_mat) { matProps = u.p, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(u.b.at, u.mesh.bounds.size), lightProbeUsage = LightProbeUsage.Off }, u.mesh, 0, Matrix4x4.TRS(u.b.at, u.turn, Vector3.one));
            }
            // what the land and the water take of it: the six that give most
            _lit.Sort((x, y) => y.l.CompareTo(x.l)); int nl = Mathf.Min(Lamps, _lit.Count); float cut = _lit.Count > Lamps ? _lit[Lamps].l : 0f;      // (what the seventh gives is taken off each: so one takes another's place without a jump)
            for (int i = 0; i < nl; i++) { var (l, u) = _lit[i]; var from = u.b.at; if (u.b.road != null && u.b.road.Length > 1) from += u.turn * u.b.On(((float)(now - u.zero - u.b.start) * u.b.speed) / Mathf.Max(1f, u.road)); _at[i] = new Vector4(from.x, from.y, from.z, 1); var c = u.b.glow.linear * ((l - cut) * g * Mathf.Min(1.2f, u.bright)); _color[i] = new Vector4(c.r, c.g, c.b, 0); }
            for (int i = nl; i < Lamps; i++) _color[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(FireAt, _at); Shader.SetGlobalVectorArray(FireColor, _color); Shader.SetGlobalFloat(FireN, nl); _wasLit = true;
        }
       
        static float Life(Up u) { if (u.life <= 0) u.life = u.b.Life; return u.life; }
    }
}
