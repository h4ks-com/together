using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using Together.Net;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What a place sounds like when nobody says a word: a brook beside you and where it is, a waterfall long before you
    /// see it, waves along whatever shore is nearest, leaves in the wood, the thin air of the high moor, crickets on a warm
    /// night, the fire mountain grumbling. Worked out from the land itself about your own head (never the camera), so
    /// it is right wherever the land is changed. All of it soft, under everything else; a roof takes the edge off it.
    /// Water is recorded (Resources/Sounds/Water, all free for any use: see THIRD_PARTY.md); the rest is made here when the game starts.
    /// </summary>
    public sealed class LandSounds : MonoBehaviour
    {
        /// <summary>How much of each there is at a spot (0 to 1), and where it comes from.</summary>
        public struct Heard { public float brook, fall, fall2, surf, lap, leaves, air, crickets, insects, lava, cloth, stream, deep, reef, bell; public Vector3 bellAt, brookAt, fallAt, fall2At, surfAt, lavaAt, streamAt; }

        struct Fall { public Vector3 at; public float much, far; }
        struct Box { public float x0, x1, z0, z1; }
        static List<Fall> _falls; static Box[] _boxes;
        /// <summary>Where the rivers come down steeply for more than a couple of meters.</summary>
        public static int Falls { get { Water(); return _falls.Count; } }
        /// <summary>The foot of the biggest of them (for the test).</summary>
        public static Vector3 Biggest { get { Water(); Fall b = default; foreach (var f in _falls) if (f.much > b.much) b = f; return b.at; } }
        static void Water()
        {
            if (_falls != null) return; var l = new List<Fall>(); _boxes = new Box[BigLand.Rivers.Length];
            for (int r = 0; r < BigLand.Rivers.Length; r++)
            {
                var v = BigLand.Rivers[r]; var b = new Box { x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f }; int from = -1;
                for (int k = 0; k < v.x.Length; k++)
                {
                    b.x0 = Mathf.Min(b.x0, v.x[k]); b.x1 = Mathf.Max(b.x1, v.x[k]); b.z0 = Mathf.Min(b.z0, v.z[k]); b.z1 = Mathf.Max(b.z1, v.z[k]);
                    bool steep = k + 1 < v.x.Length && v.y[k] - v.y[k + 1] > 0.55f * new Vector2(v.x[k + 1] - v.x[k], v.z[k + 1] - v.z[k]).magnitude; if (steep) { if (from < 0) from = k; continue; } if (from < 0) continue;
                    float drop = v.y[from] - v.y[k], wide = v.half[k]; if (drop > 2.2f) l.Add(new Fall { at = new Vector3(v.x[k], v.y[k] + Mathf.Min(drop * 0.3f, 6f), v.z[k]), much = Mathf.Clamp01(0.25f + drop / 40f) * Mathf.Clamp(0.55f + wide / 5f, 0.6f, 1f), far = Mathf.Clamp(70f + drop * 6f, 80f, 340f) }); from = -1;
                }
                _boxes[r] = b;
            }
            _falls = l;
        }

        [System.ThreadStatic] static float[] _w;
        /// <summary>What there is to hear at a spot. night: 0 by day to 1; wet: how hard it rains.</summary>
        public static Heard At(Vector3 ear, float night, float wet)
        {
            var h = new Heard(); if (!BigLand.There) return h; Water(); float x = ear.x, z = ear.z;
            // ---- running water: the nearest stretch, and the two falls that are loudest from here
            float best = 0; for (int r = 0; r < _boxes.Length; r++)
            {
                var b = _boxes[r]; if (x < b.x0 - 80 || x > b.x1 + 80 || z < b.z0 - 80 || z > b.z1 + 80) continue; var v = BigLand.Rivers[r];
                for (int k = 0; k + 1 < v.x.Length; k++)
                {
                    float ex = v.x[k + 1] - v.x[k], ez = v.z[k + 1] - v.z[k], l2 = ex * ex + ez * ez, t = l2 < 1e-6f ? 0 : Mathf.Clamp01(((x - v.x[k]) * ex + (z - v.z[k]) * ez) / l2), px = v.x[k] + ex * t, pz = v.z[k] + ez * t, py = Mathf.Lerp(v.y[k], v.y[k + 1], t), d2 = (px - x) * (px - x) + (pz - z) * (pz - z) + (py - ear.y) * (py - ear.y); if (d2 > 6400f) continue;
                    float slope = Mathf.Max(0, v.y[k] - v.y[k + 1]) / Mathf.Max(0.5f, Mathf.Sqrt(l2)), much = Mathf.Clamp01(0.22f + slope * 3.2f + Mathf.Min(v.half[k], 6f) * 0.03f), here = much / (1f + d2 / 150f); if (here > best) { best = here; h.brook = much; h.brookAt = new Vector3(px, py, pz); }
                }
            }
            float a1 = 0, a2 = 0; foreach (var f in _falls) { float d = (f.at - ear).magnitude; if (d > f.far) continue; float much = f.much * Mathf.Pow(1f - d / f.far, 1.6f); if (much > a1) { a2 = a1; h.fall2At = h.fallAt; a1 = much; h.fallAt = f.at; } else if (much > a2) { a2 = much; h.fall2At = f.at; } } h.fall = a1; h.fall2 = a2;
            // ---- the sea: the nearest of it, and how open it lies there
            bool Sea(float r, float a, out Vector3 at) { at = new Vector3(x + Mathf.Cos(a) * r, TownPlan.Sea, z + Mathf.Sin(a) * r); return (Ground.Field != null ? Ground.Field.At(at.x, at.z) : BigLand.At(at.x, at.z)) < TownPlan.Sea - 0.25f; }
            if (ear.y < 130f)
            {
                float near = 1e9f; int open = 0, afloat = 0; Vector3 shore = default; for (int k = 0; k < 16; k++)
                {
                    float a = k * 0.3927f; if (Sea(230f, a, out _)) open++; if (Sea(24f, a, out _)) afloat++; float was = 0; foreach (float r in Rings) { if (r > near) break; if (!Sea(r, a, out var at) || BigLand.LakeAt(at.x, at.z) != null) { was = r; continue; } float lo = was, hi = r; for (int q = 0; q < 4; q++) { float m = (lo + hi) / 2; if (Sea(m, a, out _)) hi = m; else lo = m; } if (hi < near) { near = hi; Sea(hi, a, out shore); } break; }
                }
                float wide = Mathf.InverseLerp(1.5f, 6f, open); if (near < 230f) { if (afloat < 16) { h.surf = Mathf.Lerp(0.12f, 1f, wide); h.surfAt = shore; } h.lap = afloat >= 12 ? 0.5f : 0f; }
            }
            // ---- what the country itself sounds like
            var w = _w ??= new float[BigLand.Kinds]; BigLand.Shares(x, z, w); float own = BigLand.Own(x, z), up = Mathf.InverseLerp(160f, 520f, ear.y), low = Mathf.Clamp01(1 - (ear.y - Mathf.Max(TownPlan.Sea, BigLand.At(x, z)) - 12f) / 60f); float K(BigLand.Kind k) => w[(int)k]; var cover = BigLand.CoverAt(x, z); float cold = Mathf.Clamp01(Mathf.Max(cover.x, K(BigLand.Kind.frost))), dry = 1 - Mathf.Clamp01(wet * 2f);
            h.leaves = low * Mathf.Clamp01(Mathf.Clamp01(cover.y) * 0.75f + 0.25f * (K(BigLand.Kind.wood) + K(BigLand.Kind.jungle) * 0.8f + (K(BigLand.Kind.farm) + K(BigLand.Kind.marsh) + K(BigLand.Kind.isle)) * 0.5f) + 0.12f * own) * (1 - 0.6f * cold);
            h.air = Mathf.Clamp01(K(BigLand.Kind.moor) * 0.55f + K(BigLand.Kind.frost) * 0.6f + K(BigLand.Kind.dunes) * 0.45f + K(BigLand.Kind.canyon) * 0.4f + K(BigLand.Kind.isle) * 0.35f + K(BigLand.Kind.fire) * 0.4f + up * 0.6f) * (1 - own);
            h.crickets = low * night * dry * (1 - cold) * Mathf.Clamp01((K(BigLand.Kind.farm) * 0.9f + K(BigLand.Kind.savanna) + K(BigLand.Kind.marsh) * 0.7f + K(BigLand.Kind.wood) * 0.6f + K(BigLand.Kind.jungle) * 0.7f + K(BigLand.Kind.canyon) * 0.3f + K(BigLand.Kind.moor) * 0.2f) * (1 - own) + own * 0.3f);
            h.insects = low * dry * (1 - own) * Mathf.Clamp01(K(BigLand.Kind.jungle) * (0.9f - 0.3f * night) + (1 - night) * (K(BigLand.Kind.savanna) * 0.55f + K(BigLand.Kind.marsh) * 0.25f + K(BigLand.Kind.wood) * 0.15f));
            if (BigLand.Fire is Vector3 fire) { float d = (fire - ear).magnitude; h.lava = Mathf.Pow(Mathf.Clamp01(1 - d / 1300f), 2f); h.lavaAt = fire; }
            SkyTown.Hear(ear, ref h); SeaTown.Hear(ear, ref h);
            return h;
        }
        static readonly float[] Rings = { 5, 10, 18, 30, 48, 75, 110, 160, 230 };

        // ------------------------------------------------------------------ played

        public static LandSounds One { get; private set; }
        /// <summary>For the test: played as in the game, but muted.</summary>
        public static bool TestOn; public float LoudOf(string what, out Vector3 at) { at = default; if (!_v.TryGetValue(what, out var v)) return 0; at = v.a.transform.position; return v.a.isPlaying ? v.a.volume : 0; }
        public static void Begin(Transform under) { if (One != null || !BigLand.There || !TestOn && (NetGame.Headless || Application.isBatchMode)) return; var g = new GameObject("Sounds of the land"); g.transform.SetParent(under, false); One = g.AddComponent<LandSounds>(); }

        /// <summary>One of these sounds, for something small that sounds like it (null: not made yet).</summary>
        /// <summary>Water as it was recorded, running round without a seam: "brook", "fall", "surf", "lap" (small waves on a shore or a hull), "wash" (water along a hull that goes).</summary>
        public static AudioClip Recorded(string what) => Resources.Load<AudioClip>("Sounds/Water/" + what); static readonly string[] Waters = { "brook", "fall", "surf", "lap" };
        public static AudioClip Clip(string what) => _clips.TryGetValue(what, out var c) ? c : null; static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        sealed class Voice { public string what; public AudioSource a; public AudioLowPassFilter low; public float want, loud; public Vector3 at; public bool placed; }
        readonly Dictionary<string, Voice> _v = new Dictionary<string, Voice>(); Task<Dictionary<string, float[]>> _made; float _next; Heard _h;
        // (what each may be at its loudest, before the slider: under talk, footsteps and the animals)
        static readonly (string what, float loud, float near, float far)[] Beds = { ("brook", 0.55f, 3f, 85f), ("fall", 0.95f, 14f, 0), ("fall2", 0.8f, 14f, 0), ("surf", 0.6f, 9f, 240f), ("lap", 0.25f, 0, 0), ("leaves", 0.22f, 0, 0), ("air", 0.20f, 0, 0), ("crickets", 0.12f, 0, 0), ("insects", 0.10f, 0, 0), ("lava", 0.8f, 60f, 0), ("cloth", 0.20f, 0, 0), ("stream", 0.5f, 3f, 45f), ("deep", 0.42f, 0, 0), ("reef", 0.13f, 0, 0), ("bell", 0.45f, 9f, 85f) };
        void Start() { _made = Task.Run(() => { var d = new Dictionary<string, float[]>(); foreach (var what in new[] { "leaves", "air", "crickets", "insects", "lava", "cloth", "stream", "deep", "reef", "bell" }) d[what] = Make(what); return d; }); }
        void Update() { using (Hitches.Took("sounds of the land")) Every(); }
        void Every()
        {
            if (_made != null)
            {
                if (!_made.IsCompleted) return; if (_made.IsFaulted) { Debug.LogWarning("[LandSounds] " + _made.Exception); enabled = false; return; } var clips = new Dictionary<string, AudioClip>();
                foreach (var (what, d) in _made.Result) { var c = AudioClip.Create("land " + what, d.Length / 2, 2, Rate, false); c.SetData(d, 0); clips[what] = c; _clips[what] = c; } _made = null; foreach (var what in Waters) clips[what] = _clips[what] = Recorded(what);
                foreach (var (what, loud, near, far) in Beds)
                {
                    var g = new GameObject(what); g.transform.SetParent(transform, false); var a = g.AddComponent<AudioSource>(); a.clip = clips[what == "fall2" ? "fall" : what]; a.loop = true; a.volume = 0; a.playOnAwake = false; a.mute = Application.isBatchMode; a.priority = 210; a.dopplerLevel = 0; bool here = near > 0; a.spatialBlend = here ? 1 : 0; a.spread = here ? 70 : 0;
                    // (how it falls off with the way to it: running water and waves here; the falls' and the mountain's own reach is worked out with how loud they are)
                    if (here) { a.minDistance = near; a.maxDistance = far > 0 ? far : 5000f; if (far > 0) a.rolloffMode = AudioRolloffMode.Linear; else { a.rolloffMode = AudioRolloffMode.Custom; a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1)); } if (what == "brook") { a.rolloffMode = AudioRolloffMode.Custom; a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.06f, 0.75f), new Keyframe(0.2f, 0.28f), new Keyframe(0.5f, 0.07f), new Keyframe(1, 0))); } }
                    a.time = what == "fall2" ? 3.1f : 0; var low = g.AddComponent<AudioLowPassFilter>(); low.cutoffFrequency = 22000; _v[what] = new Voice { what = what, a = a, low = low, loud = loud };
                }
            }
            var me = Media.Radio.LocalPlayer(); if (me == null || _v.Count == 0) return; float dt = Time.unscaledDeltaTime, covered = Weather.One != null ? Weather.One.Covered : 0, loudAll = UI.Settings.WeatherVolume * 1.5f;
            if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.4f; var ear = me.HeadPoint; _h = loudAll <= 0 || Down.Shut ? new Heard() : At(ear, Weather.One != null ? Weather.One.Night : 0, Weather.Here.rain); var h = _h; Put("brook", h.brook, h.brookAt); Put("fall", h.fall, h.fallAt); Put("fall2", h.fall2, h.fall2At); Put("surf", h.surf, h.surfAt); Put("lava", h.lava, h.lavaAt); Put("lap", h.lap, null); Put("leaves", h.leaves, null); Put("air", h.air, null); Put("crickets", h.crickets, null); Put("insects", h.insects, null); Put("cloth", h.cloth, null); Put("stream", h.stream, h.streamAt); Put("deep", h.deep, null); Put("reef", h.reef, null); Put("bell", h.bell, h.bellAt); }
            float gust = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 0.31f) * Mathf.Sin(Time.unscaledTime * 0.113f + 1f);
            foreach (var v in _v.Values)
            {
                // (one that has moved on to another brook or another bay fades out where it was and in where it is now; along the same one it goes with you)
                float want = v.want; var tr = v.a.transform; if (v.a.spatialBlend > 0) { float off = (tr.position - v.at).magnitude; if (!v.placed || v.a.volume < 0.002f) { tr.position = v.at; v.placed = true; } else if (off > 30f) want = 0; else tr.position = Vector3.MoveTowards(tr.position, v.at, dt * Mathf.Max(6f, off * 2.5f)); }
                want *= v.loud * loudAll * Mathf.Lerp(1f, 0.3f, covered); if (v.what == "leaves" || v.what == "air" || v.what == "cloth") want *= gust; v.a.volume = Mathf.MoveTowards(v.a.volume, Mathf.Min(1, want), dt * 0.22f); v.low.cutoffFrequency = Mathf.Lerp(20000f, 850f, Mathf.Sqrt(covered)); if (v.a.volume > 0.0015f) { if (!v.a.isPlaying) v.a.Play(); } else if (v.a.isPlaying) v.a.Pause();
            }
            void Put(string what, float much, Vector3? at) { var v = _v[what]; v.want = much; if (at.HasValue && much > 0) v.at = at.Value; }
        }

        // ------------------------------------------------------------------ made

        const int Rate = 32000;
        /// <summary>Some seconds of it for two ears, running into itself without a seam.</summary>
        public static float[] Make(string what)
        {
            int seconds = what == "crickets" || what == "insects" ? 11 : 13, n = Rate * seconds, over = Rate * 3 / 2; var o = new float[n * 2];
            for (int ear = 0; ear < 2; ear++)
            {
                var d = One_(what, n + over, ear); for (int i = 0; i < over; i++) { float f = i / (float)over; d[i] = d[i] * Mathf.Sqrt(f) + d[n + i] * Mathf.Sqrt(1 - f); } for (int i = 0; i < n; i++) o[i * 2 + ear] = d[i];
            }
            float sum = 0, peak = 1e-5f; for (int i = 0; i < o.Length; i++) { sum += o[i] * o[i]; peak = Mathf.Max(peak, Mathf.Abs(o[i])); } float to = Mathf.Min(0.95f / peak, 0.16f / Mathf.Sqrt(sum / o.Length + 1e-9f)); for (int i = 0; i < o.Length; i++) o[i] *= to; return o;
        }
        static float[] One_(string what, int n, int ear)
        {
            var d = new float[n]; var rnd = new System.Random(what.Length * 131 + what[0] * 7 + ear * 977); float W() => (float)rnd.NextDouble() * 2 - 1; float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble(); float a1 = 0, a2 = 0, b1 = 0, b2 = 0, c1 = 0; const float Tau = 6.2831853f;
            // (a short tone that starts at once and dies away, its pitch going up as a bubble's does)
            void Blip(int at, float tone, float rise, float life, float loud) { float ph = 0; int m = (int)(life * 6 * Rate); for (int i = 0; i < m && at + i < n; i++) { float t = i / (float)Rate; ph += tone * (1 + rise * t / life) / Rate; d[at + i] += Mathf.Sin(ph * Tau) * Mathf.Exp(-t / life) * loud * Mathf.Min(1, i / 24f); } }
            switch (what)
            {
                case "leaves":
                    for (int i = 0; i < n; i++) { float w = W(), t = i / (float)Rate, g = 0.45f + 0.35f * Mathf.Sin(t * 0.48f + ear * 0.9f) * Mathf.Sin(t * 0.97f + 2) + 0.2f * Mathf.Sin(t * 2.9f + ear * 2.2f) * Mathf.Sin(t * 0.7f); a1 += (w - a1) * 0.5f; a2 += (a1 - a2) * 0.16f; b1 += ((float)rnd.NextDouble() < 0.02f ? 1f - b1 : -b1) * 0.01f; d[i] = (a1 - a2) * Mathf.Max(0.06f, g) * (0.7f + 3f * b1); } break;
                case "air":
                    for (int i = 0; i < n; i++) { float w = W(), t = i / (float)Rate, cut = 0.02f + 0.013f * Mathf.Sin(t * 0.483f + ear * 0.7f) * Mathf.Sin(t * 0.967f + 1); a1 += (w - a1) * cut; a2 += (a1 - a2) * cut; b1 += (a2 - b1) * 0.004f; d[i] = (a2 - b1) * (3f + 1.5f * Mathf.Sin(t * 0.967f + 0.6f + ear)); } break;
                case "cloth":
                    // (cloth stretched over ribs, a lot of it: every gust sets it fluttering, and now and then a loose edge slaps)
                    for (int i = 0; i < n; i++) { float w = W(), t = i / (float)Rate, g = 0.35f + 0.35f * Mathf.Sin(t * 0.483f + ear * 0.8f) * Mathf.Sin(t * 0.967f + 1) + 0.3f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 1.45f + ear * 2.1f), 3); c1 += (7.3f + 2.1f * Mathf.Sin(t * 0.9f + ear)) / Rate; a1 += (w - a1) * 0.16f; a2 += (a1 - a2) * 0.02f; b1 += (w - b1) * 0.045f; d[i] = ((a1 - a2) * 0.5f + b1 * 0.9f * (0.55f + 0.45f * Mathf.Sin(c1 * Tau))) * Mathf.Max(0.08f, g); }
                    for (double t = 0; t < n / (double)Rate; t += -System.Math.Log(1 - rnd.NextDouble()) / 1.6) { int s0 = (int)(t * Rate), m = (int)(R(0.03f, 0.07f) * Rate); float loud = R(0.05f, 0.2f), soft = 0; for (int i = 0; i < m * 2 && s0 + i < n; i++) { soft += (W() - soft) * 0.25f; d[s0 + i] += soft * Mathf.Exp(-i * 4f / m) * loud * Mathf.Min(1, i / 60f); } } break;
                case "stream":
                    // (air on its way somewhere: a rush that leans from one ear to the other)
                    for (int i = 0; i < n; i++) { float w = W(), t = i / (float)Rate, cut = 0.07f + 0.035f * Mathf.Sin(t * 0.967f + ear * 1.1f) * Mathf.Sin(t * 1.93f + 0.4f); a1 += (w - a1) * cut; a2 += (a1 - a2) * cut * 0.35f; b1 += (w - b1) * 0.3f; d[i] = (a1 - a2) * (0.8f + 0.2f * Mathf.Sin(t * 2.9f + ear * 1.6f)) + (b1 - a1) * 0.07f; } break;
                case "deep":
                    // (far down: a hum lower than any voice that comes and goes, and the weight of the water over it)
                    for (int i = 0; i < n; i++) { float w = W(), t = i / (float)Rate, s1 = 0.5f + 0.5f * Mathf.Sin(t * 0.483f + ear * 0.6f), s2 = 0.5f + 0.5f * Mathf.Sin(t * 0.967f + 2.1f - ear * 0.5f); a1 += (w - a1) * 0.014f; a2 += (a1 - a2) * 0.014f; b1 += (a2 - b1) * 0.001f; d[i] = (a2 - b1) * 4.5f + 0.034f * s1 * s1 * Mathf.Sin(t * Tau * 57f + ear * 0.3f) + 0.024f * s2 * s2 * Mathf.Sin(t * Tau * 85f - ear * 0.4f) + 0.008f * s1 * s2 * Mathf.Sin(t * Tau * 171f); } break;
                case "reef":
                    // (small things that snap and tick among the corals, some near and most far off)
                    for (double t = 0; t < n / (double)Rate; t += -System.Math.Log(1 - rnd.NextDouble()) / 15.0) { int s0 = (int)(t * Rate); float tone = R(1700, 5200), loud = Mathf.Pow(R(0, 1), 3) * 0.5f + 0.02f, life = R(0.0012f, 0.0045f) * Rate, soft = R(0.25f, 0.8f); for (int i = 0; i < life * 6 && s0 + i < n; i++) d[s0 + i] += (W() * soft + Mathf.Sin(i / (float)Rate * tone * Tau) * (1 - soft)) * Mathf.Exp(-i / life) * loud * Mathf.Min(1, i / 5f); }
                    for (int i = 0; i < n; i++) { a1 += (W() - a1) * 0.18f; d[i] += a1 * 0.004f; } break;
                case "bell":
                    // (the great jelly breathes, twice in a round: a chord as if rubbed on glasses, that swells and lets go)
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; float In(float late) => Mathf.Pow(0.5f - 0.5f * Mathf.Cos(t * Tau * 2f / 13f - late), 1.7f); float wave = 1 + 0.12f * Mathf.Sin(t * Tau * 5f + ear); d[i] = (0.10f * In(0) * Mathf.Sin(t * Tau * 196f + ear * 0.5f) + 0.075f * In(0.35f) * Mathf.Sin(t * Tau * 294f - ear * 0.4f) + 0.05f * In(0.7f) * Mathf.Sin(t * Tau * 392f + ear * 0.9f) + 0.022f * In(1.1f) * Mathf.Sin(t * Tau * 588f) + 0.010f * In(1.3f) * Mathf.Sin(t * Tau * 882f + ear)) * wave; a1 += (W() - a1) * 0.05f; d[i] += a1 * 0.02f * In(0.2f); } break;
                case "crickets":
                    // (a few of them, near and far, each at its own pitch and its own pace, some more to one side)
                    for (int c = 0; c < 9; c++)
                    {
                        var own = new System.Random(500 + c); float tone = 3700f + 1500f * (float)own.NextDouble(), pace = 0.42f + 0.5f * (float)own.NextDouble(), side = (float)own.NextDouble(), loud = (0.03f + 0.07f * (float)own.NextDouble()) * (ear == 0 ? 1 - side * 0.85f : 0.15f + side * 0.85f), beat = 1f / (26f + 12f * (float)own.NextDouble()); int pulses = 2 + own.Next(4); double t = own.NextDouble();
                        while (t < n / (double)Rate) { if (own.NextDouble() < 0.86) for (int p = 0; p < pulses; p++) { int s0 = (int)((t + p * beat) * Rate), m = (int)(beat * 0.62f * Rate); for (int i = 0; i < m && s0 + i < n; i++) { float e = Mathf.Sin(i / (float)m * Mathf.PI); d[s0 + i] += Mathf.Sin(i / (float)Rate * tone * Tau) * e * e * loud; } } t += pace * (0.92 + 0.16 * own.NextDouble()); }
                    }
                    for (int i = 0; i < n; i++) { a1 += (W() - a1) * 0.4f; d[i] += a1 * 0.0015f; } break;
                case "insects":
                    for (int i = 0; i < n; i++) { float w = W(), t = i / (float)Rate, sw = 0.5f + 0.5f * Mathf.Sin(t * 0.57f + ear * 1.3f) * Mathf.Sin(t * 0.29f + 0.5f), buzz = 0.55f + 0.45f * Mathf.Sin(t * Tau * (62f + 9f * ear)); float f = 2f * Mathf.Sin(Mathf.PI * (4300f + 350f * ear) / Rate); a2 += f * a1; float hi = w - a2 - 0.09f * a1; a1 += f * hi; d[i] = a1 * buzz * (0.2f + 0.8f * sw * sw); } break;
                case "lava":
                    for (int i = 0; i < n; i++) { float w = W(), t = i / (float)Rate; a1 += (w - a1) * 0.012f; a2 += (a1 - a2) * 0.012f; b1 += (w - b1) * 0.09f; d[i] = a2 * 7f * (0.75f + 0.25f * Mathf.Sin(t * 1.1f + ear)) + b1 * 0.05f; }
                    for (double t = 0; t < n / (double)Rate; t += -System.Math.Log(1 - rnd.NextDouble()) / 2.4) Blip((int)(t * Rate), R(70, 190), R(0.2f, 0.9f), R(0.03f, 0.09f), R(0.1f, 0.42f)); break;
            }
            return d;
        }
    }
}
