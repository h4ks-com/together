using System.Collections.Generic;
using UnityEngine;
using Together.Build;
using Together.Net;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// The weather of the big land. Each country has its own: it snows in the mountains, now and then so hard that they are
    /// gone from sight; warm rain comes and goes over the jungle and leaves mist behind; sand blows along the dunes; embers
    /// rise over the black land; showers pass over the moor, the woods and the fen, and on warm nights fireflies come out
    /// there. It is worked out from the room's clock and the place, so everybody in a room has the same weather and nothing
    /// is sent. The city keeps the weather it always had.
    /// </summary>
    public class Weather : MonoBehaviour
    {
        /// <summary>What is in the air at one place just now, each 0 (none) to 1 (as much as there ever is).</summary>
        public struct Sky { public float snow, rain, sand, ash, pollen, flies, mist, petals, leaves, seeds; }

        public static Weather One { get; private set; }
        /// <summary>What is in the air where the player's eyes are.</summary>
        public static Sky Here { get; private set; }
        /// <summary>How much thicker than usual the air is there (1: as usual), and what color it goes to.</summary>
        public static float Thick { get; private set; } = 1f;
        public static Color Veil { get; private set; } = Color.white; public static float Veiled { get; private set; }
        /// <summary>For tests and pictures: the weather held at this much of everything the place can have (below 0: its own).</summary>
        public static float Hold = -1f;

        static float N(int i, uint seed) { unchecked { uint h = (uint)i * 374761393u + seed * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xffffff) / 16777216f; } }
        /// <summary>Something that comes and goes: 0 to 1, one swell to a period of so many minutes, never twice the same.</summary>
        static float Wave(double seconds, float minutes, uint seed) { double t = seconds / (minutes * 60.0); int i = (int)System.Math.Floor(t); float f = (float)(t - i); f = f * f * (3 - 2 * f); return Mathf.Lerp(N(i, seed), N(i + 1, seed), f); }
        static float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        [System.ThreadStatic] static float[] _w;

        /// <summary>The weather at a spot of the world, by the room's clock.</summary>
        public static Sky At(Vector3 p, float night) => At(p, night, Fly.Craft.Now);
        public static Sky At(Vector3 p, float night, double t)
        {
            var s = new Sky(); if (!BigLand.There) return s; float own = BigLand.Own(p.x, p.z); if (own > 0.98f) return s;
            var w = _w ??= new float[BigLand.Kinds]; BigLand.Shares(p.x, p.z, w); float all = 0; for (int k = 0; k < w.Length; k++) { w[k] = w[k] * w[k]; all += w[k]; } if (all < 1e-5f) return s; for (int k = 0; k < w.Length; k++) w[k] *= (1 - own) / all;
            float W(float minutes, uint seed) => Hold >= 0 ? Hold : Wave(t, minutes, seed);
            float K(BigLand.Kind k) => w[(int)k]; var maker = Makers.Of(t); float full = Makers.Strength(t); float M(Makers.Maker m) => maker == m ? full : 0f;      // (whose day it is shows in the sky)
            float high = S(250f - 140f * M(Makers.Hoar), 600f - 220f * M(Makers.Hoar), p.y); float cold = Mathf.Clamp01(K(BigLand.Kind.frost) + high * 0.8f), day = 1 - night;
            float flurry = W(17f, 11) + 0.3f * M(Makers.Hoar); s.snow = cold * Mathf.Clamp01(0.45f * S(0.22f, 0.5f, flurry) + 0.55f * S(0.72f, 0.92f, flurry) + 0.15f * high);
            float storm = W(12f, 23) + 0.3f * M(Makers.Rain), shower = W(19f, 31) + 0.35f * M(Makers.Rain); s.rain = K(BigLand.Kind.jungle) * S(0.52f, 0.78f, storm) + (K(BigLand.Kind.moor) + K(BigLand.Kind.wood) + K(BigLand.Kind.marsh) + K(BigLand.Kind.isle)) * 0.6f * S(0.68f, 0.88f, shower) + K(BigLand.Kind.farm) * 0.45f * S(0.78f, 0.93f, shower); s.rain *= 1 - cold;
            float wind = W(15f, 47) + 0.2f * M(Makers.Wanderer); s.sand = K(BigLand.Kind.dunes) * (0.12f + 0.88f * S(0.5f, 0.88f, wind)) + (K(BigLand.Kind.canyon) + K(BigLand.Kind.savanna) * 0.3f) * 0.55f * S(0.6f, 0.9f, wind);
            s.ash = K(BigLand.Kind.fire) * (0.35f + 0.65f * S(0.3f, 0.8f, W(9f, 59) + 0.4f * M(Makers.Kiln))) + (K(BigLand.Kind.canyon) + K(BigLand.Kind.jungle) + K(BigLand.Kind.savanna)) * 0.3f * M(Makers.Kiln);
            float dry = 1 - Mathf.Clamp01(s.rain * 2.5f); s.pollen = day * dry * (K(BigLand.Kind.farm) * 0.8f + K(BigLand.Kind.wood) + K(BigLand.Kind.marsh) * 0.7f + K(BigLand.Kind.savanna) * 0.5f + K(BigLand.Kind.city) * 0.4f);
            s.flies = night * dry * (K(BigLand.Kind.marsh) + K(BigLand.Kind.wood) * 0.8f + K(BigLand.Kind.jungle) + K(BigLand.Kind.farm) * 0.35f) * (1 - cold); s.pollen *= 1 + 0.9f * M(Makers.Root); s.flies *= 1 + 0.7f * M(Makers.Root);
            s.mist = Mathf.Clamp01(K(BigLand.Kind.jungle) * (0.35f + 0.45f * S(0.3f, 0.7f, W(12f, 24))) + K(BigLand.Kind.marsh) * (0.25f + 0.6f * S(0.4f, 0.8f, W(14f, 61))) + K(BigLand.Kind.moor) * 0.6f * S(0.55f, 0.85f, W(21f, 67)) + s.rain * 0.45f + M(Makers.Deep) * (0.45f * K(BigLand.Kind.marsh) + 0.3f * K(BigLand.Kind.moor)) + M(Makers.Tide) * (0.4f * K(BigLand.Kind.isle) + 0.4f * S(16f, 3f, p.y) * (1 - own) * (1 - K(BigLand.Kind.dunes))));
            float light = (0.45f + 0.55f * day) * (1 - Mathf.Clamp01(s.rain * 3f)) * (1 - cold); s.petals = light * Mathf.Clamp01(K(BigLand.Kind.farm) * 0.8f + K(BigLand.Kind.isle) * 0.6f + K(BigLand.Kind.wood) * 0.35f + K(BigLand.Kind.jungle) * 0.4f);
            s.leaves = light * Mathf.Clamp01(K(BigLand.Kind.wood) * 0.8f + K(BigLand.Kind.moor) * 0.3f + K(BigLand.Kind.savanna) * 0.4f + K(BigLand.Kind.marsh) * 0.3f); s.seeds = light * Mathf.Clamp01(K(BigLand.Kind.moor) * 0.9f + K(BigLand.Kind.farm) * 0.7f + K(BigLand.Kind.marsh) * 0.6f + K(BigLand.Kind.savanna) * 0.6f);
            float clear = 1 - 0.85f * M(Makers.Lamp); s.snow *= clear; s.rain *= clear; s.sand *= clear; s.mist *= clear; return s;
        }
        public float Night => NightNow; public float Covered => _covered; public void Regrade() { var m = Moods; if (m != null) m.Regrade(); }
        /// <summary>How much thicker than usual the air is in such weather, what color it goes to, and how far.</summary>
        public static float ThickOf(in Sky h) => 1 + h.snow * 2.5f + Mathf.Clamp01((h.snow - 0.45f) / 0.55f) * 26f + h.rain * 4.5f + h.mist * 5f + h.sand * h.sand * 9f + h.ash * 3f;
        public static Color VeilOf(in Sky h, out float veiled)
        {
            float sum = h.snow + h.rain + h.mist + h.sand + h.ash; veiled = Mathf.Clamp01(sum) * 0.55f; const float Fair = 1e-3f;      // (in fair weather a pale nothing in particular)
            return (new Color(0.93f, 0.95f, 1f) * h.snow + new Color(0.74f, 0.80f, 0.86f) * h.rain + new Color(0.86f, 0.92f, 0.90f) * (h.mist + Fair) + new Color(0.98f, 0.86f, 0.68f) * h.sand + new Color(0.50f, 0.42f, 0.44f) * h.ash) / (sum + Fair);
        }
        internal static float NightNow { get { var m = Moods; return m != null ? m.Share("night") : 0; } }
        static MoodController _moods; static MoodController Moods => _moods != null ? _moods : (_moods = FindFirstObjectByType<MoodController>());

        /// <summary>The weather at a spot in words, for whoever talks about it ("it is snowing hard"); null when there is nothing to say.</summary>
        public static string Said(Vector3 p)
        {
            var s = At(p, NightNow); var l = new List<string>();
            if (s.snow > 0.62f) l.Add("it is snowing so hard that the mountains are hidden"); else if (s.snow > 0.12f) l.Add(s.snow > 0.35f ? "it is snowing" : "a little snow is falling");
            if (s.rain > 0.55f) l.Add("it is pouring with warm rain"); else if (s.rain > 0.1f) l.Add("it is raining"); if (s.sand > 0.55f) l.Add("sand is blowing on the wind"); if (s.ash > 0.3f) l.Add("embers from the fire mountain drift through the air");
            if (s.flies > 0.3f) l.Add("fireflies are out"); if (s.mist > 0.5f && s.rain < 0.1f) l.Add("mist hangs over the ground"); return l.Count == 0 ? null : string.Join(", and ", l);
        }

        // ------------------------------------------------------------------ drawn

        sealed class Cloud { public Material mat; public System.Func<Sky, float> much; public Vector3 box, way; public double x, y, z; public float has; public int specks; public bool seen, few, trees; public float gust; }
        readonly List<Cloud> _clouds = new List<Cloud>(); Mesh _specks, _fewSpecks; float _covered, _next; bool _roof; double _last; Sky _to;
        public static void Begin(Transform under) { if (One == null && BigLand.There && !NetGame.Headless) { var g = new GameObject("Weather"); g.transform.SetParent(under, false); One = g.AddComponent<Weather>(); } }

        void Start()
        {
            var sh = Resources.Load<Shader>("Shaders/SkyFall"); if (sh == null || Town.Town.Blind) { enabled = !Town.Town.Blind; if (sh == null) return; }
            Mesh Specks(int N, int seed)
            {
            var v = new Vector3[N * 4]; var c = new Color[N * 4]; var uv = new Vector2[N * 4]; var t = new int[N * 6]; var rnd = new System.Random(seed); float R() => (float)rnd.NextDouble();
            for (int i = 0; i < N; i++) { var p = new Vector3(R(), R(), R()); var q = new Color(R(), R(), R(), (i + 0.5f) / N); for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; c[i * 4 + k] = q; uv[i * 4 + k] = new Vector2(k & 1, k >> 1); } int o = i * 4, s = i * 6; t[s] = o; t[s + 1] = o + 1; t[s + 2] = o + 2; t[s + 3] = o + 1; t[s + 4] = o + 3; t[s + 5] = o + 2; }
            var made = new Mesh { name = "specks in the air", vertices = v, uv = uv, triangles = t }; made.SetColors(c); made.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); return made;
            }
            _specks = Specks(9000, 7); _fewSpecks = Specks(Few, 11);
            Cloud Make(string name, System.Func<Sky, float> much, Vector3 box, Vector3 way, Color tint, Vector4 look, float glow = 0, float blink = 0, float from = -1000, float to = 1000, float gust = 0)
            {
                var m = new Material(sh) { name = name }; m.SetColor("_Tint", tint); m.SetVector("_Box", box); m.SetVector("_Way", way); m.SetVector("_Look", look); m.SetVector("_Much", new Vector4(0, 0.4f, glow, blink)); m.SetVector("_Low", new Vector4(from, to, 0, 0)); var q = new Cloud { mat = m, much = much, box = box, way = way, gust = gust }; _clouds.Add(q); return q;
            }
            Make("snow, fine", s => s.snow, new Vector3(30, 18, 30), new Vector3(0.9f, -1.25f, 0.5f), new Color(1, 1, 1, 0.92f), new Vector4(0.020f, 0, 0.35f, 1), 0.12f, 0, gust: 3.4f);
            Make("snow, driven", s => Mathf.Clamp01((s.snow - 0.5f) * 2f), new Vector3(52, 22, 52), new Vector3(7.5f, -2.6f, 4.2f), new Color(1, 1, 1, 0.75f), new Vector4(0.024f, 2.2f, 0.5f, 0.6f), 0.12f, 0, gust: 4f);
            Make("rain", s => s.rain, new Vector3(26, 16, 26), new Vector3(1.2f, -11.5f, 0.6f), new Color(0.80f, 0.90f, 1f, 0.36f), new Vector4(0.0065f, 34f, 0, 0), 0.1f, 0, gust: 0.8f);
            Make("sand on the wind", s => s.sand, new Vector3(40, 9, 40), new Vector3(8.5f, -0.25f, 4.6f), new Color(0.98f, 0.86f, 0.66f, 0.55f), new Vector4(0.013f, 9f, 0.25f, 0.15f), 0, 0, -2, 5.5f, 3f);
            Make("embers", s => s.ash * 0.35f, new Vector3(34, 20, 34), new Vector3(0.8f, 0.75f, 0.4f), new Color(1f, 0.46f, 0.14f, 0.95f), new Vector4(0.017f, 0, 0.8f, 1), 1.3f, 1);
            Make("ash", s => s.ash * 0.45f, new Vector3(34, 20, 34), new Vector3(0.7f, -0.45f, 0.5f), new Color(0.42f, 0.40f, 0.42f, 0.8f), new Vector4(0.018f, 0, 0.7f, 1));
            // the small things that make a day: each few, soft and painted by itself (SkyFall.shader), none at speed, where they would whip past the window
            Cloud Bits(string name, int shape, System.Func<Sky, float> much, Vector3 box, Vector3 way, Color tint, float size, float sway, float from, float to, float some, float glow = 0, float gust = 0)
            {
                var q = Make(name, s => much(s) * (1f - SunRays.Quiet), box, way, tint, new Vector4(size, 0, sway, 1), glow, 0, from, to, gust); q.few = true; q.mat.SetFloat("_Shape", shape); q.mat.SetFloat("_Some", some); return q;
            }
            var wide = new Vector3(48, 14, 48); float Late() => _hours;      // (more of what hangs in the light at the end of the afternoon and in the first sun)
            Bits("petals", 1, s => s.petals * 0.8f, wide, new Vector3(0.5f, -0.32f, 0.28f), new Color(0.98f, 0.80f, 0.84f, 0.95f), 0.017f, 0.55f, -0.2f, 12f, 1f, 0, 4.2f);
            Bits("leaves", 2, s => s.leaves * 0.5f, wide, new Vector3(0.45f, -0.45f, 0.25f), new Color(0.62f, 0.56f, 0.34f, 0.96f), 0.030f, 0.55f, -0.2f, 12f, 1f, 0, 4.2f);
            Bits("seeds", 3, s => s.seeds * (0.45f + 0.4f * Late()), new Vector3(34, 10, 34), new Vector3(0.6f, 0.02f, 0.33f), new Color(0.95f, 0.94f, 0.88f, 0.85f), 0.034f, 0.6f, 0.2f, 7f, 0.6f, 0, 2.6f);
            Bits("pollen", 4, s => Mathf.Clamp01(s.pollen) * (0.35f + 0.65f * Late()), new Vector3(24, 9, 24), new Vector3(0.22f, 0.03f, 0.14f), new Color(1f, 0.94f, 0.72f, 0.30f), 0.030f, 0.5f, -0.5f, 6f, 1f, 0, 0.6f);
            Bits("fireflies", 5, s => Mathf.Clamp01(s.flies), new Vector3(50, 8, 50), new Vector3(0.10f, 0, 0.07f), new Color(0.80f, 1f, 0.38f, 0.85f), 0.17f, 0.9f, 0.25f, 2.6f, 0.62f, 0.45f);
            Bits("lights of the old woods", 6, s => Wonder.Woods * Wonder.OldHere * (1 - Mathf.Clamp01(s.rain * 2f)), new Vector3(64, 8, 64), new Vector3(0.05f, 0, 0.04f), new Color(1f, 1f, 1f, 0.5f), 0.42f, 1.3f, 0.5f, 3.4f, 0.16f, 0.3f);
            var falls = Bits("petals from the trees", 1, s => 1f, wide, new Vector3(0.5f, 0, 0.28f), new Color(0.98f, 0.80f, 0.84f, 0.95f), 0.019f, 0, -0.2f, 12f, 1f, 0, 1f); falls.mat.SetFloat("_TreeN", 1); falls.trees = true;
            _last = Fly.Craft.Now;
        }
        /// <summary>How many petals (or leaves, or seeds) there are at the very most in the box of air around the player.</summary>
        const int Few = 260;

        void LateUpdate() { using (Hitches.Took("weather")) After(); }
        void After()
        {
            var cam = Camera.main; if (cam == null) return; var eye = Fly.Drone.Eye; double now = Fly.Craft.Now; float dt = Mathf.Clamp((float)(now - _last), 0, 0.2f); _last = now;
            bool wet = WaterEyes.Under || WaterEyes.InDry, turned = wet != _wet; _wet = wet;      // (nothing falls under water, nor in the air down there)
            if (turned || Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.3f; _to = Down.Shut || wet ? new Sky() : At(eye, NightNow); _roof = Under(eye); }
            float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 0.9f); if (Hold >= 0 || turned || wet || (eye - _was).sqrMagnitude > 2500f) k = 1; _was = eye; var h = Here;
            h.snow = Mathf.Lerp(h.snow, _to.snow, k); h.rain = Mathf.Lerp(h.rain, _to.rain, k); h.sand = Mathf.Lerp(h.sand, _to.sand, k); h.ash = Mathf.Lerp(h.ash, _to.ash, k); h.pollen = Mathf.Lerp(h.pollen, _to.pollen, k); h.flies = Mathf.Lerp(h.flies, _to.flies, k); h.mist = Mathf.Lerp(h.mist, _to.mist, k); h.petals = Mathf.Lerp(h.petals, _to.petals, k); h.leaves = Mathf.Lerp(h.leaves, _to.leaves, k); h.seeds = Mathf.Lerp(h.seeds, _to.seeds, k); Here = h;
            // ---- how hard it blows on what grows and hangs (Wind.hlsl; 0: a fair day)
            Shader.SetGlobalFloat(Blow, 1.3f * Mathf.Clamp01(h.rain * 0.55f + Mathf.Max(0, h.snow - 0.35f) * 1.2f + Mathf.Max(0, h.sand - 0.2f) * 0.9f));
            // ---- how far one sees through it
            Thick = ThickOf(h); Veil = VeilOf(h, out float veiled); Veiled = veiled;
            _covered = Mathf.MoveTowards(_covered, _roof ? 1 : 0, Time.unscaledDeltaTime * 2.5f); Noise(h); if (_specks == null) return;
            float ground = Ground.Field != null ? Ground.Field.At(eye.x, eye.z) : 0, gust = 0.5f + 0.5f * Mathf.Sin((float)(now % 1000.0) * 0.42f) * Mathf.Sin((float)(now % 1000.0) * 0.17f + 1.3f), blown = Winds.At(eye.x, eye.z);
            _hours = DayNow(); Blossoms(eye, wet || Down.Shut);
            foreach (var c in _clouds)
            {
                if (c.trees && _blooming < 0.004f) continue;
                var way = c.way + new Vector3(0.88f, 0, 0.48f) * (c.gust * (c.few ? blown : gust)); c.x = (c.x + way.x * dt) % c.box.x; c.y = (c.y + way.y * dt) % c.box.y; c.z = (c.z + way.z * dt) % c.box.z; c.has = c.much(h); if (c.has < 0.004f) continue;
                c.mat.SetVector("_Shift", new Vector4((float)c.x, (float)c.y, (float)c.z, 0)); c.mat.SetVector("_Way", way); var m = c.mat.GetVector("_Much"); m.x = Mathf.Clamp01(c.has); m.y = Mathf.Lerp(0.4f, 5.5f, _covered); c.mat.SetVector("_Much", m); var l = c.mat.GetVector("_Low"); l.z = ground; c.mat.SetVector("_Low", l);
                Graphics.RenderMesh(new RenderParams(c.mat) { worldBounds = new Bounds(eye, Vector3.one * 90f), layer = 0, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false }, c.few ? _fewSpecks : _specks, 0, Matrix4x4.identity);
            }
        }
        // ------------------------------------------------------------------ the cherries let go of their petals

        static readonly int BlossomsId = Shader.PropertyToID("_TgBlossoms"); readonly Vector4[] _bloom = new Vector4[4]; readonly bool[] _bloomOn = new bool[4]; float _blooming, _bloomNext, _hours; const float BloomFar = 38f;
        readonly List<Vector3> _cherries = new List<Vector3>(); int _cherriesOf = -1; TownPlan _cherriesIn; int _wild = -2; readonly List<(float d, Vector3 at)> _bloomNear = new List<(float, Vector3)>(); static readonly System.Comparison<(float d, Vector3 at)> Nearer = (a, b) => a.d.CompareTo(b.d);
        /// <summary>The light that comes low through what hangs in the air: the end of the afternoon and the first of the morning.</summary>
        static float DayNow() { var m = Moods; if (m == null) return 0; if (!m.Cycling) return m.Share("dusk"); float t = DayCycle.Minute; return Mathf.Max(DayCycle.Golden(t), Mathf.Max(DayCycle.Dawn(t), m.Share("dusk"))); }
        void Blossoms(Vector3 eye, bool none)
        {
            if (Time.unscaledTime >= _bloomNext)
            {
                _bloomNext = Time.unscaledTime + 1.3f; _bloomNear.Clear(); var plan = Town.Town.One != null ? Town.Town.One.Plan : null;
                if (plan != null && (plan != _cherriesIn || plan.props.Count != _cherriesOf)) { _cherriesIn = plan; _cherriesOf = plan.props.Count; _cherries.Clear(); foreach (var p in plan.props) if (p.kind == "street_tree_cherry") _cherries.Add(new Vector3(-p.x, 0, -p.y)); }
                void Add(Vector3 at) { float dx = at.x - eye.x, dz = at.z - eye.z, d = dx * dx + dz * dz; if (d < BloomFar * BloomFar) _bloomNear.Add((d, at)); }
                if (!none && Ground.Field != null)
                {
                    foreach (var c in _cherries) Add(c);
                    if (_wild == -2 && Flora.Ready) { _wild = -1; foreach (var sp in Flora.All) if (sp.id == "wild_cherry") _wild = sp.index; }
                    if (_wild >= 0 && BigLand.There) { int i0 = Flora.CellX(eye.x - BloomFar), i1 = Flora.CellX(eye.x + BloomFar), j0 = Flora.CellZ(eye.z - BloomFar), j1 = Flora.CellZ(eye.z + BloomFar); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) foreach (var it in Flora.In(i, j)) if (it.kind == _wild) Add(it.at); }
                    _bloomNear.Sort(Nearer);
                }
                for (int k = 0; k < 4; k++) { _bloomOn[k] = false; for (int n = 0; n < _bloomNear.Count && n < 4; n++) { var at = _bloomNear[n].at; if (Mathf.Abs(at.x - _bloom[k].x) + Mathf.Abs(at.z - _bloom[k].z) < 0.05f) _bloomOn[k] = true; } }
                for (int n = 0; n < _bloomNear.Count && n < 4; n++)
                {
                    var at = _bloomNear[n].at; int free = -1; bool has = false; for (int k = 0; k < 4; k++) { if (Mathf.Abs(at.x - _bloom[k].x) + Mathf.Abs(at.z - _bloom[k].z) < 0.05f) has = true; else if (_bloom[k].w <= 0 && free < 0) free = k; }
                    if (!has && free >= 0) { _bloom[free] = new Vector4(at.x, Ground.Field.At(at.x, at.z), at.z, 0); _bloomOn[free] = true; }      // (a tree gives up its place only when the last of its petals has faded)
                }
            }
            _blooming = 0; for (int k = 0; k < 4; k++) { _bloom[k].w = Mathf.MoveTowards(_bloom[k].w, _bloomOn[k] && !none ? 1 : 0, Time.unscaledDeltaTime / 3f); _blooming = Mathf.Max(_blooming, _bloom[k].w); } Shader.SetGlobalVectorArray(BlossomsId, _bloom);
        }

        Vector3 _was; bool _wet; static readonly int Blow = Shader.PropertyToID("_TgBlow");
        static readonly RaycastHit[] Up = new RaycastHit[8];
        /// <summary>Is there a roof over this place? (The crown of a tree is none.)</summary>
        static bool Under(Vector3 eye)
        {
            int n = Physics.RaycastNonAlloc(eye + Vector3.up * 0.3f, Vector3.up, Up, 30f, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) { var c = Up[i].collider; if (c is CharacterController || c.name == "Wild tree" || c.attachedRigidbody != null) continue; return true; } return false;
        }

        // ------------------------------------------------------------------ heard

        AudioSource _rain, _wind; bool _heard;
        void Noise(Sky h)
        {
            if (Application.isBatchMode || NetGame.Headless) return; float loud = UI.Settings.WeatherVolume;
            if (_rain == null) { if (h.rain < 0.02f && h.snow < 0.3f && h.sand < 0.25f) return; if (!_heard) { _heard = true; _rain = Voice(Hiss(true), "Rain"); _wind = Voice(Hiss(false), "Wind"); } }
            if (_rain == null) return; float under = Mathf.Lerp(1f, 0.35f, _covered), blow = Mathf.Clamp01(Mathf.Max(0, h.snow - 0.35f) * 1.2f + Mathf.Max(0, h.sand - 0.2f) * 0.9f);
            void Go(AudioSource a, float v, float pitch) { a.volume = Mathf.MoveTowards(a.volume, v * loud, Time.unscaledDeltaTime * 0.25f); a.pitch = pitch; if (a.volume > 0.001f && !a.isPlaying) a.Play(); else if (a.volume <= 0.001f && a.isPlaying) a.Pause(); }
            Go(_rain, h.rain * 0.34f * under, 1f); Go(_wind, blow * 0.30f * under, 0.9f + 0.2f * blow);
        }
        AudioSource Voice(AudioClip clip, string name) { var a = gameObject.AddComponent<AudioSource>(); a.clip = clip; a.loop = true; a.spatialBlend = 0; a.volume = 0; a.playOnAwake = false; a.priority = 200; return a; }
        /// <summary>Nine seconds of rain on leaves, or of wind, that run into themselves without a seam.</summary>
        static AudioClip Hiss(bool rain)
        {
            const int Rate = 32000; int n = Rate * 9, over = Rate; var d = new float[n + over]; var rnd = new System.Random(rain ? 3 : 5); float a = 0, b = 0, c = 0, e = 0, drop = 0, tone = 0, ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, w = (float)rnd.NextDouble() * 2 - 1;
                if (rain) { a += (w - a) * 0.55f; b += (a - b) * 0.08f; float hiss = a - b; if (rnd.NextDouble() < 90.0 / Rate) { drop = 0.25f + 0.75f * (float)rnd.NextDouble(); tone = 900f + 2600f * (float)rnd.NextDouble(); ph = 0; } drop *= 0.9962f; ph += tone / Rate; d[i] = hiss * 0.5f + Mathf.Sin(ph * 6.2832f) * drop * drop * 0.16f; }
                else { float cut = 0.018f + 0.016f * Mathf.Sin(t * 0.698f * 2) * Mathf.Sin(t * 0.698f + 1); a += (w - a) * cut; b += (a - b) * cut; c += (b - c) * 0.004f; e = b - c; d[i] = e * (3.2f + 1.8f * Mathf.Sin(t * 0.698f * 3 + 0.6f)); }
            }
            for (int i = 0; i < over; i++) { float f = i / (float)over; d[i] = d[i] * Mathf.Sqrt(f) + d[n + i] * Mathf.Sqrt(1 - f); }
            float peak = 1e-4f; for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i])); var o = new float[n]; for (int i = 0; i < n; i++) o[i] = d[i] / peak * 0.8f; var clip = AudioClip.Create(rain ? "rain on leaves" : "wind", n, 1, Rate, false); clip.SetData(o, 0); return clip;
        }
    }
}
