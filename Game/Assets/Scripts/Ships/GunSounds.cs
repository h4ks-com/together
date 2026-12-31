using System.Collections.Generic;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The guns' and the hull's sounds, made in code. A gun is heard as far as three kilometers over the water, after as long as sound takes to get there, and the farther
    /// off the duller and longer it rolls. Nothing sounds in a game with no window (tests, the companions' own copies).</summary>
    public static class GunSounds
    {
        const int Rate = 32000; static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        struct Due { public float at; public Vector3 where; public string what; public float loud, pitch, reach, dull; }
        static readonly List<Due> _due = new List<Due>(); sealed class Voice { public GameObject go; public AudioSource s; public AudioLowPassFilter f; public float until; } static readonly List<Voice> _voices = new List<Voice>(); const int Most = 20;
        static bool Off => NetGame.Headless || Application.isBatchMode;
        /// <summary>How many sounds this game has made (a silent copy: none, ever).</summary>
        public static int Made;

        public static void Boom(Vector3 at, float size)
        {
            if (Off) return; float d = Vector3.Distance(at, Drone.Eye); if (d > 3000) return; float k = Mathf.Clamp01(d / 1200f);
            _due.Add(new Due { at = Time.time + d / 340f, where = at, what = "boom" + Random.Range(0, 3), loud = Mathf.Lerp(0.95f, 0.5f, k), pitch = Random.Range(0.93f, 1.05f) / Mathf.Lerp(1f, size, 0.7f), reach = 3000, dull = Mathf.Lerp(5200, 420, Mathf.Sqrt(k)) });
            if (d > 120) _due.Add(new Due { at = Time.time + d / 340f + 0.5f, where = at + (at - Drone.Eye).normalized * 60f, what = "roll", loud = 0.45f * Mathf.Lerp(0.3f, 1f, k), pitch = Random.Range(0.9f, 1.05f), reach = 3000, dull = 600 });
        }
        public static void Play(string what, Vector3 at, float loud, float pitch = 1f, float reach = 40f) { if (Off) return; float d = Vector3.Distance(at, Drone.Eye); if (d > reach) return; _due.Add(new Due { at = Time.time + (d > 60 ? d / 340f : 0), where = at, what = what, loud = loud, pitch = pitch * Random.Range(0.94f, 1.06f), reach = reach, dull = Mathf.Lerp(16000, 2500, d / 300f) }); }

        public static void Tick()
        {
            if (Off) return; for (int i = _due.Count - 1; i >= 0; i--) { if (Time.time < _due[i].at) continue; var d = _due[i]; _due.RemoveAt(i); Sound(d); }
        }
        static void Sound(Due d)
        {
            var c = Clip(d.what); if (c == null || UI.Settings.Volume <= 0) return; Voice v = null; foreach (var q in _voices) if (q.go != null && Time.time > q.until) { v = q; break; }
            if (v == null) { if (_voices.Count >= Most) return; v = new Voice { go = new GameObject("ship sound") }; Object.DontDestroyOnLoad(v.go); v.s = v.go.AddComponent<AudioSource>(); v.f = v.go.AddComponent<AudioLowPassFilter>(); v.s.spatialBlend = 1; v.s.dopplerLevel = 0; v.s.rolloffMode = AudioRolloffMode.Linear; v.s.playOnAwake = false; _voices.Add(v); }
            v.go.transform.position = d.where; v.s.clip = c; v.s.minDistance = d.reach > 1000 ? 60 : 2.5f; v.s.maxDistance = d.reach; v.s.volume = Mathf.Clamp01(d.loud) * UI.Settings.Volume; v.s.pitch = d.pitch; v.f.cutoffFrequency = d.dull; v.s.Play(); v.until = Time.time + c.length / Mathf.Max(0.3f, d.pitch) + 0.05f; Made++;
        }

        static AudioClip Clip(string what)
        {
            if (_clips.TryGetValue(what, out var c)) return c; int seed = 0; foreach (char q in what) seed = seed * 31 + q; var rnd = new System.Random(seed); float N() => (float)(rnd.NextDouble() * 2 - 1); const float P = Mathf.PI * 2; float a = 0, b = 0, e = 0, ph = 0;
            float len; System.Func<float, float> f; float Hit(float t, float at, float hz, float fall) => t < at ? 0 : Mathf.Sin(P * hz * (t - at)) * Mathf.Exp(-(t - at) * fall) * Mathf.Clamp01((t - at) * 400);
            string k = what.StartsWith("boom") ? "boom" : what; float v = what.Length > 4 && k == "boom" ? what[4] - '0' : 0;
            switch (k)
            {
                // a gun: a soft-edged thump that falls from 75 to 30 Hz with a breath of air, then a long roll dying over the water (no sharp crack in it)
                case "boom": len = 4.2f; f = t => { a += (N() - a) * 0.035f; b += (N() - b) * 0.16f; ph += P * (30 + 45 * Mathf.Exp(-t * 7f)) / Rate; float up = Mathf.SmoothStep(0, 1, t / 0.012f); return up * (Mathf.Sin(ph) * 0.85f * Mathf.Exp(-t * 3.4f) + a * 2.6f * Mathf.Exp(-t * 2.1f) + b * 0.55f * Mathf.Exp(-t * 11f) + a * 0.9f * Mathf.Exp(-Mathf.Pow((t - 1.1f - v * 0.25f) * 1.7f, 2)) * 0.6f); }; break;
                case "roll": len = 5f; f = t => { a += (N() - a) * 0.018f; return a * 4.2f * Mathf.SmoothStep(0, 1, t / 0.7f) * Mathf.Exp(-t * 0.95f) * (0.7f + 0.3f * Mathf.Sin(t * 5.1f + Mathf.Sin(t * 2.3f))); }; break;
                case "wood": len = 0.9f; f = t => { a += (N() - a) * 0.12f; b += (N() - b) * 0.5f; return a * 1.6f * Mathf.Exp(-t * 16) + Hit(t, 0, 118, 13) * 0.6f + Hit(t, 0.004f, 231, 20) * 0.32f + b * 0.24f * Mathf.Exp(-Mathf.Repeat(t * 23f, 1f) * 7f) * Mathf.Exp(-t * 6.5f); }; break;
                case "thud": len = 0.9f; f = t => { a += (N() - a) * 0.06f; return a * 2.4f * Mathf.Exp(-t * 8f) + Hit(t, 0, 62, 9) * 0.6f; }; break;
                case "splash": len = 2.4f; f = t => { a += (N() - a) * 0.10f; b += (N() - b) * 0.45f; return a * 1.7f * Mathf.SmoothStep(0, 1, t / 0.03f) * Mathf.Exp(-t * 3.2f) + (b - a) * 0.42f * Mathf.SmoothStep(0, 1, t / 0.35f) * Mathf.Exp(-t * 2.3f); }; break;
                case "rip": len = 0.7f; f = t => { a += (N() - a) * 0.3f; b += (a - b) * 0.05f; return (a - b) * 0.9f * Mathf.SmoothStep(0, 1, t / 0.04f) * Mathf.Exp(-t * 6f) * (0.7f + 0.3f * Mathf.Sin(t * 260)); }; break;
                case "mast": len = 5.6f; f = t => { a += (N() - a) * 0.08f; e += (N() - e) * 0.4f; float groan = Mathf.Sin(P * (86 + 14 * Mathf.Sin(t * 2.2f)) * t) * 0.12f * Mathf.SmoothStep(0, 1, t / 1.2f) * Mathf.SmoothStep(1, 0, (t - 3.4f) / 1.2f); float cracks = 0; foreach (float q in new[] { 0f, 0.7f, 1.5f, 2.0f, 2.9f, 3.3f }) if (t >= q) cracks += (e * 0.55f + a) * Mathf.Exp(-(t - q) * 24f); return cracks + groan + a * 1.6f * (t > 4.5f ? Mathf.Exp(-(t - 4.5f) * 3f) * Mathf.SmoothStep(0, 1, (t - 4.5f) / 0.05f) : 0); }; break;
                case "lid": len = 0.8f; f = t => { a += (N() - a) * 0.2f; return Mathf.Sin(P * (210 + 50 * t) * t) * 0.10f * Mathf.SmoothStep(0, 1, t / 0.1f) * Mathf.SmoothStep(1, 0, (t - 0.4f) / 0.15f) * (0.6f + 0.4f * Mathf.Sin(t * 90)) + Hit(t, 0.52f, 150, 18) * 0.6f + (t > 0.52f ? a * Mathf.Exp(-(t - 0.52f) * 40) : 0); }; break;
                case "powder": len = 1.5f; f = t => { a += (N() - a) * 0.35f; b += (a - b) * 0.08f; return (a - b) * 0.42f * Mathf.SmoothStep(0, 1, t / 0.15f) * Mathf.SmoothStep(1, 0, (t - 1.0f) / 0.45f) * (0.75f + 0.25f * Mathf.Sin(t * 21)); }; break;
                case "ball": len = 1.3f; f = t => { a += (N() - a) * 0.05f; return a * 1.7f * Mathf.SmoothStep(0, 1, t / 0.1f) * Mathf.SmoothStep(1, 0, (t - 0.8f) / 0.2f) * (0.65f + 0.35f * Mathf.Sin(t * 60)) + Hit(t, 0.05f, 420, 26) * 0.25f + Hit(t, 1.0f, 170, 20) * 0.5f; }; break;
                case "ram": len = 2.2f; f = t => { a += (N() - a) * 0.15f; b += (a - b) * 0.05f; float s = 0; foreach (float q in new[] { 0.55f, 1.2f, 1.85f }) s += Hit(t, q, 132, 19) * 0.6f + (t > q ? a * 0.6f * Mathf.Exp(-(t - q) * 40) : 0); return s + (a - b) * 0.4f * Mathf.Pow(0.5f - 0.5f * Mathf.Cos(P * t / 0.65f), 2); }; break;
                case "runout": len = 1.6f; f = t => { a += (N() - a) * 0.04f; return a * 2.2f * Mathf.SmoothStep(0, 1, t / 0.2f) * Mathf.SmoothStep(1, 0, (t - 1.2f) / 0.15f) * (0.6f + 0.4f * Mathf.Sin(t * 47)) + Hit(t, 1.25f, 98, 15) * 0.7f; }; break;
                case "planks": len = 0.7f; f = t => Hit(t, 0, 310, 24) * 0.4f + Hit(t, 0.09f, 250, 22) * 0.4f + Hit(t, 0.23f, 280, 24) * 0.35f + N() * 0.05f * Mathf.Exp(-t * 20); break;
                case "hammer": len = 0.35f; f = t => { a += (N() - a) * 0.4f; return Hit(t, 0, 340, 26) * 0.5f + Hit(t, 0, 190, 22) * 0.4f + a * 0.5f * Mathf.Exp(-t * 90); }; break;
                case "pump": len = 1.6f; f = t => { a += (N() - a) * 0.09f; b += (N() - b) * 0.4f; return Mathf.Sin(P * (330 + 30 * Mathf.Sin(t * 5)) * t) * 0.035f * Mathf.SmoothStep(0, 1, t / 0.1f) * Mathf.SmoothStep(1, 0, (t - 0.4f) / 0.2f) + a * 1.1f * Mathf.SmoothStep(0, 1, (t - 0.45f) / 0.12f) * Mathf.Exp(-Mathf.Max(0, t - 0.55f) * 3.5f) * (0.7f + 0.3f * Mathf.Sin(t * 38)) + b * 0.05f * Mathf.Exp(-t * 3) + Hit(t, 0.42f, 120, 20) * 0.3f; }; break;
                case "leak": len = 2.6f; f = t => { a += (N() - a) * 0.16f; b += (a - b) * 0.03f; return (a - b) * 0.8f * Mathf.SmoothStep(0, 1, t / 0.4f) * Mathf.SmoothStep(1, 0, (t - 2.1f) / 0.5f) * (0.75f + 0.25f * Mathf.Sin(t * 17 + Mathf.Sin(t * 7))); }; break;
                case "hook": len = 0.9f; f = t => Hit(t, 0, 640, 11) * 0.25f + Hit(t, 0, 905, 14) * 0.15f + Hit(t, 0.1f, 160, 16) * 0.5f; break;
                default: return _clips[what] = null;
            }
            int n = (int)(len * Rate); var data = new float[n]; for (int i = 0; i < n; i++) { float t = i / (float)Rate, x = f(t) * Mathf.Clamp01((len - t) * 25); data[i] = x / (1 + Mathf.Abs(x) * 0.35f); } c = AudioClip.Create("ship " + what, n, 1, Rate, false); c.SetData(data, 0); return _clips[what] = c;
        }
    }
}
