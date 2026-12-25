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
        public struct Sky { public float snow, rain, sand, ash, pollen, flies, mist; }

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
            float clear = 1 - 0.85f * M(Makers.Lamp); s.snow *= clear; s.rain *= clear; s.sand *= clear; s.mist *= clear; return s;
        }
        public float Night => NightNow; public float Covered => _covered; public void Regrade() { var m = Moods; if (m != null) m.Regrade(); }
        static float NightNow { get { var m = Moods; return m != null ? m.Share("night") : 0; } }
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

        sealed class Cloud { public Material mat; public System.Func<Sky, float> much; public Vector3 box, way; public double x, y, z; public float has; public int specks; public bool seen; public float gust; }
        readonly List<Cloud> _clouds = new List<Cloud>(); Mesh _specks; float _covered, _next; bool _roof; double _last; Sky _to;
        public static void Begin(Transform under) { if (One == null && BigLand.There && !NetGame.Headless) { var g = new GameObject("Weather"); g.transform.SetParent(under, false); One = g.AddComponent<Weather>(); } }

        void Start()
        {
            var sh = Resources.Load<Shader>("Shaders/SkyFall"); if (sh == null || Town.Town.Blind) { enabled = !Town.Town.Blind; if (sh == null) return; }
            const int N = 9000; var v = new Vector3[N * 4]; var c = new Color[N * 4]; var uv = new Vector2[N * 4]; var t = new int[N * 6]; var rnd = new System.Random(7); float R() => (float)rnd.NextDouble();
            for (int i = 0; i < N; i++) { var p = new Vector3(R(), R(), R()); var q = new Color(R(), R(), R(), (i + 0.5f) / N); for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; c[i * 4 + k] = q; uv[i * 4 + k] = new Vector2(k & 1, k >> 1); } int o = i * 4, s = i * 6; t[s] = o; t[s + 1] = o + 1; t[s + 2] = o + 2; t[s + 3] = o + 1; t[s + 4] = o + 3; t[s + 5] = o + 2; }
            _specks = new Mesh { name = "specks in the air", vertices = v, uv = uv, triangles = t }; _specks.SetColors(c); _specks.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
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
            Make("pollen", s => s.pollen * 0.14f, new Vector3(26, 12, 26), new Vector3(0.35f, 0.05f, 0.22f), new Color(1f, 0.98f, 0.82f, 0.85f), new Vector4(0.0095f, 0, 0.5f, 1), 0.35f, 0, -1, 7f);
            Make("fireflies", s => s.flies * 0.035f, new Vector3(44, 8, 44), new Vector3(0.12f, 0, 0.1f), new Color(0.86f, 1f, 0.42f, 1f), new Vector4(0.028f, 0, 1.1f, 1), 1.8f, 1, 0.15f, 3.4f);
            _last = Fly.Craft.Now;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return; var eye = Fly.Drone.Eye; double now = Fly.Craft.Now; float dt = Mathf.Clamp((float)(now - _last), 0, 0.2f); _last = now;
            if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.3f; _to = Down.Shut ? new Sky() : At(eye, NightNow); _roof = Under(eye); }
            float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 0.9f); if (Hold >= 0 || (eye - _was).sqrMagnitude > 2500f) k = 1; _was = eye; var h = Here;
            h.snow = Mathf.Lerp(h.snow, _to.snow, k); h.rain = Mathf.Lerp(h.rain, _to.rain, k); h.sand = Mathf.Lerp(h.sand, _to.sand, k); h.ash = Mathf.Lerp(h.ash, _to.ash, k); h.pollen = Mathf.Lerp(h.pollen, _to.pollen, k); h.flies = Mathf.Lerp(h.flies, _to.flies, k); h.mist = Mathf.Lerp(h.mist, _to.mist, k); Here = h;
            // ---- how far one sees through it
            float hard = Mathf.Clamp01((h.snow - 0.45f) / 0.55f); Thick = 1 + h.snow * 2.5f + hard * 26f + h.rain * 4.5f + h.mist * 5f + h.sand * h.sand * 9f + h.ash * 3f; float sum = h.snow + h.rain + h.mist + h.sand + h.ash + 1e-4f;
            var veil = (new Color(0.93f, 0.95f, 1f) * h.snow + new Color(0.74f, 0.80f, 0.86f) * h.rain + new Color(0.86f, 0.92f, 0.90f) * h.mist + new Color(0.98f, 0.86f, 0.68f) * h.sand + new Color(0.50f, 0.42f, 0.44f) * h.ash) / sum; Veil = veil; Veiled = Mathf.Clamp01(sum) * 0.55f;
            _covered = Mathf.MoveTowards(_covered, _roof ? 1 : 0, Time.unscaledDeltaTime * 2.5f); Noise(h); if (_specks == null) return;
            float ground = Ground.Field != null ? Ground.Field.At(eye.x, eye.z) : 0, gust = 0.5f + 0.5f * Mathf.Sin((float)(now % 1000.0) * 0.42f) * Mathf.Sin((float)(now % 1000.0) * 0.17f + 1.3f);
            foreach (var c in _clouds)
            {
                var way = c.way + new Vector3(0.88f, 0, 0.48f) * (c.gust * gust); c.x = (c.x + way.x * dt) % c.box.x; c.y = (c.y + way.y * dt) % c.box.y; c.z = (c.z + way.z * dt) % c.box.z; c.has = c.much(h); if (c.has < 0.004f) continue;
                c.mat.SetVector("_Shift", new Vector4((float)c.x, (float)c.y, (float)c.z, 0)); c.mat.SetVector("_Way", way); var m = c.mat.GetVector("_Much"); m.x = Mathf.Clamp01(c.has); m.y = Mathf.Lerp(0.4f, 5.5f, _covered); c.mat.SetVector("_Much", m); var l = c.mat.GetVector("_Low"); l.z = ground; c.mat.SetVector("_Low", l);
                Graphics.RenderMesh(new RenderParams(c.mat) { worldBounds = new Bounds(eye, Vector3.one * 90f), layer = 0, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false }, _specks, 0, Matrix4x4.identity);
            }
        }
        Vector3 _was;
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
