using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Fireworks
{
    // Plays what Synth makes: in its place in the world, heard up to three kilometers off, and the farther the duller and lower. Nothing in a game with no window.
    public static partial class FireSounds
    {
        /// <summary>One kind of sound: how loud, how far it is heard, how many of it at once at most, and which goes first when there are too many.</summary>
        sealed class How { public float loud, reach; public int most, first; public Task<float[]>[] work; public AudioClip[] clip; public int last = -1; }
        static readonly Dictionary<string, How> _how = new Dictionary<string, How>
        {
            ["open"] = H(0.86f, 2400, 14, 9), ["boom"] = H(1f, 3500, 6, 10), ["lift"] = H(0.7f, 900, 6, 4), ["climb"] = H(0.4f, 700, 4, 2), ["rustle"] = H(0.5f, 900, 3, 3), ["fountain"] = H(0.5f, 420, 4, 3), ["water"] = H(0.5f, 500, 4, 3), ["wheel"] = H(0.5f, 420, 3, 3), ["fire"] = H(0.55f, 400, 3, 3), ["wind"] = H(0.5f, 700, 3, 2), ["wings"] = H(0.6f, 700, 4, 3),
            ["dragon"] = H(0.9f, 1800, 2, 8), ["phoenix"] = H(0.7f, 1600, 2, 8), ["crow"] = H(0.6f, 700, 4, 4), ["whale"] = H(0.9f, 1800, 2, 7), ["deep"] = H(0.6f, 900, 3, 4), ["chime"] = H(0.75f, 1200, 8, 7), ["grow"] = H(0.7f, 700, 2, 6), ["train"] = H(0.7f, 700, 3, 4), ["whistle"] = H(0.8f, 1800, 2, 8),
        };
        static How H(float loud, float reach, int most, int first) => new How { loud = loud, reach = reach, most = most, first = first };

        sealed class Voice { public GameObject go; public AudioSource s; public AudioLowPassFilter f; public float until; public string what; }
        static readonly List<Voice> _voices = new List<Voice>(); const int Most = 36; static AnimationCurve _fall; static bool _warm;
        static bool Off => NetGame.Headless || Application.isBatchMode;
        /// <summary>How many sounds were started (a game with no window: none, ever).</summary>
        public static int Started { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Ahead() { _voices.Clear(); _warm = false; foreach (var h in _how.Values) { h.work = null; h.clip = null; } Display.Changed -= Warm; Display.Changed += Warm; }

        /// <summary>As a show starts, all its sounds are worked out on another thread, the boom first; it takes a second or two and is done once.</summary>
        static void Warm()
        {
            if (_warm || Off || Display.Playing == null) return; _warm = true; Task before = Task.CompletedTask;
            foreach (var name in Synth.Names) { var h = _how[name]; int n = Synth.Takes(name); h.clip = new AudioClip[n]; h.work = new Task<float[]>[n]; for (int i = 0; i < n; i++) { int take = i; string what = name; var w = before.ContinueWith(_ => Synth.Render(what, take), TaskScheduler.Default); h.work[i] = w; before = w; } }
        }

        static AudioClip Clip(string what, How h, out int take)
        {
            take = -1; int n = h.work.Length; for (int k = 0; k < n; k++)      // (never the same take twice running, if there is another)
            {
                int i = k == 0 ? Random.Range(0, n) : k; if (i == h.last && n > 1) i = (i + 1) % n; if (h.clip[i] == null) { var w = h.work[i]; if (!w.IsCompleted || w.IsFaulted || w.Result == null) continue; h.clip[i] = AudioClip.Create($"fire {what} {i}", w.Result.Length, 1, Synth.Rate, false); h.clip[i].SetData(w.Result, 0); h.work[i] = Task.FromResult<float[]>(null); }
                take = i; return h.clip[i];
            }
            return null;
        }

        static partial void Sound(Noise n)
        {
            if (Off || n.what == null || !_how.TryGetValue(n.what, out var h)) return; float set = Loud * UI.Settings.Volume; if (set <= 0.001f) return; Warm(); if (h.work == null) return;
            float d = Vector3.Distance(n.at, Drone.Eye); if (d > h.reach) return; float now = Time.unscaledTime; int same = 0, booms = 0; Voice v = null; foreach (var q in _voices) { if (q.go == null) continue; if (now >= q.until) { v ??= q; continue; } if (q.what == n.what) same++; if (q.what == "open" || q.what == "boom") booms++; }
            if (same >= h.most) return; if (v == null) { _voices.RemoveAll(q => q.go == null); if (_voices.Count >= Most || _voices.Count >= Most - 6 && h.first < 7) return; v = Make(); }
            var c = Clip(n.what, h, out int take); if (c == null) return; h.last = take; float k = Mathf.Clamp01(d / 2000f);
            v.what = n.what; v.go.transform.position = n.at; v.s.clip = c; v.s.maxDistance = h.reach; v.s.pitch = Mathf.Clamp(n.pitch * Random.Range(0.96f, 1.04f) * (1f - 0.09f * k), 0.35f, 2.2f);
            v.s.volume = Mathf.Clamp01(n.loud * h.loud * set / Mathf.Sqrt(1f + (n.what == "boom" ? 0.05f : 0.12f) * Mathf.Max(0, booms - 1) + (n.what == "open" || n.what == "boom" ? 0f : 0.25f) * same)); v.f.cutoffFrequency = 650f + 11000f * Mathf.Exp(-d / 420f); v.s.Play(); v.until = now + c.length / v.s.pitch + 0.1f; Started++;
        }

        static Voice Make()
        {
            if (_fall == null) { var keys = new Keyframe[25]; for (int i = 0; i < keys.Length; i++) { float x = Mathf.Pow(i / 24f, 1.8f); keys[i] = new Keyframe(x, 1f / (1f + Mathf.Pow(x / 0.13f, 1.25f)) * (1f - x * x * x * x)); } _fall = new AnimationCurve(keys); for (int i = 0; i < keys.Length; i++) _fall.SmoothTangents(i, 0f); }
            var v = new Voice { go = new GameObject("fireworks sound") }; Object.DontDestroyOnLoad(v.go); v.s = v.go.AddComponent<AudioSource>(); v.f = v.go.AddComponent<AudioLowPassFilter>(); v.s.playOnAwake = false; v.s.spatialBlend = 1; v.s.dopplerLevel = 0; v.s.spread = 50; v.s.minDistance = 1; v.s.rolloffMode = AudioRolloffMode.Custom; v.s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _fall); v.s.priority = 100; _voices.Add(v); return v;
        }
    }
}
