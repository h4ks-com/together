using System.Collections.Generic;
using Together.Net;
using UnityEngine;

namespace Together.Games
{
    /// <summary>The games' little sounds, made in code (no files): ball clicks, cushion thuds, a ball dropping into a
    /// pocket, paintball shots and splats, confetti pops, an empty gun's click. Played where they happen, in 3D.
    /// Nothing plays in a game with no window (tests and the AI's own copy).</summary>
    public static class Sounds
    {
        static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        const int Rate = 44100;

        public static void Play(string what, Vector3 at, float volume, float pitch = 1f, float reach = 20f)
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (!_clips.TryGetValue(what, out var clip)) _clips[what] = clip = Make(what);
            if (clip == null) return;
            var go = new GameObject("Sound " + what);
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.spatialBlend = 1f;
            s.minDistance = 1.2f;
            s.maxDistance = reach;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0;
            s.pitch = pitch * Random.Range(0.94f, 1.06f);
            s.volume = Mathf.Clamp01(volume) * UI.Settings.Volume;
            s.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.3f, s.pitch) + 0.1f);
        }

        /// <summary>One of the sounds, to loop or play by hand (null in a game with no window).</summary>
        public static AudioClip Clip(string what)
        {
            if (NetGame.Headless || Application.isBatchMode) return null;
            if (!_clips.TryGetValue(what, out var clip)) _clips[what] = clip = Make(what);
            return clip;
        }

        static AudioClip Make(string what)
        {
            var rng = new System.Random(what.GetHashCode());
            float Noise() => (float)(rng.NextDouble() * 2 - 1);
            float len; System.Func<float, float> f;
            float lp = 0;
            switch (what)
            {
                case "click":       // ivory on ivory: a bright, very short tock
                    len = 0.05f; f = t => (Mathf.Sin(2 * Mathf.PI * 2900 * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 4700 * t) * 0.3f + Noise() * 0.2f) * Mathf.Exp(-t * 160f); break;
                case "cushion":     // a soft rubbery thud
                    len = 0.09f; f = t => { lp += (Noise() - lp) * 0.08f; return (lp * 2.5f + Mathf.Sin(2 * Mathf.PI * 160 * t) * 0.5f) * Mathf.Exp(-t * 55f); }; break;
                case "pocket":      // a drop into leather, then a little roll
                    len = 0.35f; f = t => { lp += (Noise() - lp) * 0.12f; return (Mathf.Sin(2 * Mathf.PI * 210 * t) * Mathf.Exp(-t * 30f) * 0.7f + lp * 1.5f * Mathf.Exp(-t * 9f) * (0.6f + 0.4f * Mathf.Sin(t * 70f))); }; break;
                case "strike":      // the cue's tip on the ball
                    len = 0.06f; f = t => (Mathf.Sin(2 * Mathf.PI * 1300 * t) * 0.5f + Noise() * 0.35f) * Mathf.Exp(-t * 110f); break;
                case "shot":        // a paintball marker's air pop
                    len = 0.12f; f = t => { lp += (Noise() - lp) * 0.3f; return (lp * 1.6f + Noise() * 0.25f) * Mathf.Exp(-t * 45f) + Mathf.Sin(2 * Mathf.PI * 90 * t) * 0.4f * Mathf.Exp(-t * 60f); }; break;
                case "squirt":      // the hose
                    len = 0.08f; f = t => { lp += (Noise() - lp) * 0.5f; return lp * 0.6f * Mathf.Sin(Mathf.PI * t / 0.08f); }; break;
                case "splat":       // wet
                    len = 0.16f; f = t => { lp += (Noise() - lp) * 0.2f; return lp * 1.8f * Mathf.Exp(-t * 28f) * (1 + 0.5f * Mathf.Sin(t * 400f)); }; break;
                case "pop":         // a party popper
                    len = 0.25f; f = t => Noise() * Mathf.Exp(-t * 40f) * 0.9f + Mathf.Sin(2 * Mathf.PI * 600 * t) * 0.2f * Mathf.Exp(-t * 30f); break;
                case "boom":        // the confetti cannon
                    len = 0.6f; f = t => { lp += (Noise() - lp) * 0.06f; return lp * 3f * Mathf.Exp(-t * 7f) + Noise() * 0.3f * Mathf.Exp(-t * 25f); }; break;
                case "burst":       // a paint grenade
                    len = 0.4f; f = t => { lp += (Noise() - lp) * 0.1f; return lp * 2.4f * Mathf.Exp(-t * 10f); }; break;
                case "toss":
                    len = 0.15f; f = t => Noise() * 0.15f * Mathf.Sin(Mathf.PI * t / 0.15f); break;
                case "rack":        // balls clattering into the triangle
                    len = 0.7f; f = t => { float k = Mathf.Repeat(t * 23f, 1f); return (Mathf.Sin(2 * Mathf.PI * 2600 * t) * 0.4f + Noise() * 0.2f) * Mathf.Exp(-k * 9f) * Mathf.Exp(-t * 3f); }; break;
                case "chop":        // a knife through something and onto the board
                    len = 0.09f; f = t => { lp += (Noise() - lp) * 0.35f; return lp * 1.2f * Mathf.Exp(-t * 70f) + Mathf.Sin(2 * Mathf.PI * 240 * t) * 0.6f * Mathf.Exp(-t * 90f); }; break;
                case "stir":        // a wooden spoon round a pan
                    len = 0.5f; f = t => { lp += (Noise() - lp) * 0.2f; return lp * 0.9f * Mathf.Sin(Mathf.PI * t / 0.5f) * (0.6f + 0.4f * Mathf.Sin(t * 38f)); }; break;
                case "sizzle":      // fat spitting
                    len = 0.9f; f = t => { float n = Noise(); lp += (n - lp) * 0.6f; return (n - lp) * 0.5f * Mathf.Sin(Mathf.PI * t / 0.9f) * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 53f) * Mathf.Sin(t * 17f))); }; break;
                case "bubble":      // a pot on the boil
                    len = 0.9f; f = t => { lp += (Noise() - lp) * 0.05f; float k = Mathf.Repeat(t * 9f, 1f); return (lp * 2.2f + Mathf.Sin(2 * Mathf.PI * (180 + 240 * k) * t) * 0.18f * Mathf.Exp(-k * 6f)) * Mathf.Sin(Mathf.PI * t / 0.9f); }; break;
                case "plop":        // something dropped into a cold pan
                    len = 0.12f; f = t => { lp += (Noise() - lp) * 0.1f; return (lp * 2f + Mathf.Sin(2 * Mathf.PI * 190 * t) * 0.5f) * Mathf.Exp(-t * 40f); }; break;
                case "plate":       // china set down
                    len = 0.18f; f = t => (Mathf.Sin(2 * Mathf.PI * 1850 * t) * 0.4f + Mathf.Sin(2 * Mathf.PI * 3120 * t) * 0.25f + Noise() * 0.1f) * Mathf.Exp(-t * 38f); break;
                case "bite":        // a crunch
                    len = 0.16f; f = t => { float k = Mathf.Repeat(t * 34f, 1f); return Noise() * 0.7f * Mathf.Exp(-k * 7f) * Mathf.Exp(-t * 14f); }; break;
                case "ring":        // gas catching
                    len = 0.4f; f = t => { lp += (Noise() - lp) * 0.18f; return lp * 1.6f * Mathf.Exp(-t * 9f) + (t < 0.03f ? Noise() * 0.5f : 0f); }; break;
                case "ding":        // the oven's bell, the doorbell
                    len = 1.1f; f = t => (Mathf.Sin(2 * Mathf.PI * 1568 * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 3136 * t) * 0.2f + Mathf.Sin(2 * Mathf.PI * 4704 * t) * 0.08f) * Mathf.Exp(-t * 4.5f); break;
                case "tap":         // water running into a sink
                    len = 0.5f; f = t => { float n = Noise(); lp += (n - lp) * 0.45f; return lp * 0.5f * Mathf.Sin(Mathf.PI * t / 0.5f); }; break;
                case "wash":
                    len = 1.2f; f = t => { lp += (Noise() - lp) * 0.25f; return lp * 0.7f * Mathf.Sin(Mathf.PI * t / 1.2f); }; break;
                case "soft":        // a cushion, a towel, a plush landing: a muffled whump, no knock in it
                    len = 0.2f; f = t => { lp += (Noise() - lp) * 0.018f; return lp * 9f * Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 26f); }; break;
                case "knock":       // wood on a floor or a table
                    len = 0.12f; f = t => { lp += (Noise() - lp) * 0.25f; return Mathf.Sin(2 * Mathf.PI * 410 * t) * 0.6f * Mathf.Exp(-t * 65f) + Mathf.Sin(2 * Mathf.PI * 960 * t) * 0.25f * Mathf.Exp(-t * 110f) + lp * 0.9f * Mathf.Exp(-t * 95f); }; break;
                case "clang":       // a pan, a kettle, a dumbbell
                    len = 0.55f; f = t => Mathf.Sin(2 * Mathf.PI * 820 * t) * 0.35f * Mathf.Exp(-t * 9f) + Mathf.Sin(2 * Mathf.PI * 1930 * t) * 0.25f * Mathf.Exp(-t * 12f) + Mathf.Sin(2 * Mathf.PI * 3170 * t) * 0.15f * Mathf.Exp(-t * 17f) + Mathf.Sin(2 * Mathf.PI * 4410 * t) * 0.08f * Mathf.Exp(-t * 24f) + Noise() * 0.35f * Mathf.Exp(-t * 150f); break;
                case "clink":       // glass
                    len = 0.24f; f = t => (Mathf.Sin(2 * Mathf.PI * 2650 * t) * 0.4f + Mathf.Sin(2 * Mathf.PI * 4330 * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 6140 * t) * 0.12f) * Mathf.Exp(-t * 30f) + Noise() * 0.15f * Mathf.Exp(-t * 200f); break;
                case "tock":        // plastic: short and hollow
                    len = 0.08f; f = t => { lp += (Noise() - lp) * 0.3f; return Mathf.Sin(2 * Mathf.PI * 690 * t) * 0.55f * Mathf.Exp(-t * 85f) + lp * 0.7f * Mathf.Exp(-t * 110f); }; break;
                case "flap":        // a book, a box, paper
                    len = 0.11f; f = t => { float n = Noise(); lp += (n - lp) * 0.35f; return ((n - lp) * 0.5f + lp * 0.9f) * Mathf.Exp(-t * 42f); }; break;
                case "rustle":      // leaves
                    len = 0.3f; f = t => { float n = Noise(); lp += (n - lp) * 0.5f; return (n - lp) * 0.45f * Mathf.Exp(-t * 11f) * (0.5f + 0.5f * Mathf.Abs(Mathf.Sin(t * 61f))); }; break;
                case "thud":        // stone, something really heavy
                    len = 0.16f; f = t => { lp += (Noise() - lp) * 0.06f; return Mathf.Sin(2 * Mathf.PI * 105 * t) * 0.8f * Mathf.Exp(-t * 38f) + lp * 2.2f * Mathf.Exp(-t * 50f); }; break;
                case "sip":         // a little slurp off the top of a hot drink
                    len = 0.32f; f = t => { float n = Noise(); lp += (n - lp) * 0.22f; float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.32f)); return (lp * 1.1f + Mathf.Sin(2 * Mathf.PI * (620 + 900 * t) * t) * 0.06f) * env * env; }; break;
                case "pour":        // liquid running into a cup: a gurgle that rises as it fills
                    len = 0.8f; f = t => { float n = Noise(); lp += (n - lp) * 0.3f; float k = Mathf.Repeat(t * 13f, 1f); return (lp * 0.55f + Mathf.Sin(2 * Mathf.PI * (300 + 420 * t) * t) * 0.12f * Mathf.Exp(-k * 5f)) * Mathf.Sin(Mathf.PI * t / 0.8f); }; break;
                case "hiss":        // the coffee machine: steam and a pump
                    len = 1.2f; f = t => { float n = Noise(); lp += (n - lp) * 0.7f; return ((n - lp) * 0.35f + Mathf.Sin(2 * Mathf.PI * 50 * t) * 0.12f * (0.6f + 0.4f * Mathf.Sin(t * 90f))) * Mathf.Sin(Mathf.PI * t / 1.2f); }; break;
                case "whirr":       // a motor: the mixer, the microwave's turntable
                    len = 1.0f; f = t => (Mathf.Sin(2 * Mathf.PI * 118 * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 236 * t) * 0.14f + Noise() * 0.05f) * Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((1f - t) / 0.05f); break;
                case "crack":       // hard plastic against something harder
                    len = 0.22f; f = t => { float n = Noise(); lp += (n - lp) * 0.6f; return lp * 1.1f * Mathf.Exp(-t * 60f) + (Mathf.Sin(2 * Mathf.PI * 1850 * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 3120 * t) * 0.2f) * Mathf.Exp(-t * 34f) + n * 0.3f * Mathf.Exp(-Mathf.Abs(t - 0.07f) * 90f); }; break;
                case "splash":      // somebody going in: a slap, a deep gulp, then the water falling back
                    len = 1.3f; f = t => { float n = Noise(); lp += (n - lp) * (0.12f + 0.35f * Mathf.Exp(-t * 6f)); float gulp = Mathf.Sin(2 * Mathf.PI * (70f + 60f * Mathf.Exp(-t * 14f)) * t) * Mathf.Exp(-t * 9f) * 0.6f; float fall = (n - lp) * 0.16f * Mathf.Clamp01((t - 0.12f) * 5f) * Mathf.Exp(-(t - 0.12f) * 3.4f); return lp * 1.9f * Mathf.Exp(-t * 5f) + gulp + fall; }; break;
                case "plash":       // a hand or a foot through the surface
                    len = 0.5f; f = t => { float n = Noise(); lp += (n - lp) * 0.22f; return lp * 1.5f * Mathf.Clamp01(t * 40f) * Mathf.Exp(-t * 11f) + Mathf.Sin(2 * Mathf.PI * (420f + 900f * t) * t) * 0.12f * Mathf.Exp(-Mathf.Abs(t - 0.12f) * 40f); }; break;
                case "board":       // a diving board let go: a thump and a shudder
                    len = 0.7f; f = t => { float shake = Mathf.Sin(2 * Mathf.PI * 26f * t); return (Mathf.Sin(2 * Mathf.PI * 120 * t) * 0.5f + Noise() * 0.08f) * Mathf.Exp(-t * 18f) + Mathf.Sin(2 * Mathf.PI * 88 * t) * 0.4f * Mathf.Abs(shake) * Mathf.Exp(-t * 6f); }; break;
                // ---- lifts
                case "chime":       // a lift arriving: two soft bell notes, the second lower
                    len = 1.6f; f = t =>
                    {
                        float a = t < 0f ? 0f : (Mathf.Sin(2 * Mathf.PI * 1319 * t) * 0.45f + Mathf.Sin(2 * Mathf.PI * 2638 * t) * 0.1f) * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 400f);
                        float u = t - 0.34f;
                        float b = u < 0f ? 0f : (Mathf.Sin(2 * Mathf.PI * 1047 * u) * 0.45f + Mathf.Sin(2 * Mathf.PI * 2094 * u) * 0.1f) * Mathf.Exp(-u * 3.6f) * Mathf.Clamp01(u * 400f);
                        return a + b;
                    }; break;
                case "press":       // a lift button: a small, firm click
                    len = 0.05f; f = t => (Mathf.Sin(2 * Mathf.PI * 2300 * t) * 0.35f + Noise() * 0.25f) * Mathf.Exp(-t * 150f); break;
                case "slide":       // lift doors running on their track, meeting with a soft bump
                    len = 1.3f; f = t => { float n = Noise(); lp += (n - lp) * 0.04f; float run = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.15f)); return lp * 1.6f * run + Mathf.Sin(2 * Mathf.PI * 140 * t) * 0.05f * run + (t > 1.12f ? Mathf.Sin(2 * Mathf.PI * 95 * (t - 1.12f)) * 0.35f * Mathf.Exp(-(t - 1.12f) * 40f) : 0f); }; break;
                case "gate":        // a folding iron gate drawn across: a run of light clanks and a latch
                    len = 0.9f; f = t =>
                    {
                        float k = Mathf.Repeat(t * 15f + 0.3f * Mathf.Sin(t * 23f), 1f);
                        float clank = (Mathf.Sin(2 * Mathf.PI * 1730 * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 2870 * t) * 0.2f + Noise() * 0.15f) * Mathf.Exp(-k * 14f) * (t < 0.7f ? 1f : 0f);
                        float latch = t > 0.72f ? (Mathf.Sin(2 * Mathf.PI * 820 * t) * 0.5f + Noise() * 0.3f) * Mathf.Exp(-(t - 0.72f) * 35f) : 0f;
                        return clank * 0.8f + latch;
                    }; break;
                case "alarm":       // a lift's alarm: an electric bell ringing hard
                    len = 2.2f; f = t => (Mathf.Sin(2 * Mathf.PI * 1210 * t) * 0.45f + Mathf.Sin(2 * Mathf.PI * 2980 * t) * 0.2f + Mathf.Sin(2 * Mathf.PI * 4310 * t) * 0.08f) * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 9f * t))) * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((2.2f - t) * 4f); break;
                case "hum":         // a lift's motor, to loop: a steady electric hum with a little air in it
                    len = 2f; f = t => { float n = Noise(); lp += (n - lp) * 0.03f; return Mathf.Sin(2 * Mathf.PI * 100 * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 200 * t) * 0.12f + Mathf.Sin(2 * Mathf.PI * 350 * t) * 0.04f + lp * 0.9f; }; break;
                case "hum_old":     // the old cage lift's motor and cables: lower, with the gears ticking over
                    len = 2f; f = t => { float n = Noise(); lp += (n - lp) * 0.05f; float tick = Mathf.Exp(-Mathf.Repeat(t * 6f, 1f) * 18f); return Mathf.Sin(2 * Mathf.PI * 75 * t) * 0.28f + Mathf.Sin(2 * Mathf.PI * 150 * t) * 0.1f * (0.7f + 0.3f * Mathf.Sin(2 * Mathf.PI * 3 * t)) + lp * 1.1f + (Mathf.Sin(2 * Mathf.PI * 1400 * t) * 0.06f + n * 0.05f) * tick; }; break;
                case "deep_hum":    // the Deep, humming under the ground: a low note that swells and dies
                    len = 3.2f; f = t => { float swell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 3.2f)); return (Mathf.Sin(2 * Mathf.PI * 98 * t) * 0.4f + Mathf.Sin(2 * Mathf.PI * 147 * t) * 0.22f + Mathf.Sin(2 * Mathf.PI * 196.7f * t) * 0.12f) * swell * swell * (0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * 4.5f * t)); }; break;
                case string shrine when shrine.StartsWith("shrine_"):      // a Maker's bell: a low note and two over it, each Maker's own
                {
                    int who = System.Array.FindIndex(World.Makers.All, m => shrine.EndsWith("_" + m.id)); float low = 196f * Mathf.Pow(2f, new[] { 12, 7, 9, 0, 4, 2, -5, 14 }[Mathf.Max(0, who)] / 12f);
                    float Bell(float t, float hz) => t < 0 ? 0 : (Mathf.Sin(2 * Mathf.PI * hz * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * hz * 2.76f * t) * 0.14f * Mathf.Exp(-t * 3f) + Mathf.Sin(2 * Mathf.PI * hz * 5.4f * t) * 0.05f * Mathf.Exp(-t * 8f)) * Mathf.Exp(-t * 1.5f) * Mathf.Clamp01(t * 200f);
                    len = 3.6f; f = t => (Bell(t, low) + Bell(t - 0.22f, low * 1.5f) * 0.7f + Bell(t - 0.44f, low * 2f) * 0.55f) * 0.55f * Mathf.Clamp01((3.6f - t) * 2f); break;
                }
                default: return null;
            }
            int n = Mathf.CeilToInt(len * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create("games " + what, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
