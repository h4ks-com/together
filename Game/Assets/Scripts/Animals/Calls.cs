using System;
using System.Collections.Generic;
using Together.Net;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// The noise every animal makes, made in code (no files): a duck's run of quacks, a goose's honk, a pigeon's coo, a
    /// crow's caw, an owl's hoot, a robin's and a blackbird's song, a gull's cry, a cat's meow and purr, a dog's bark, a
    /// frog's croak, the rush of a flock's wings. Each has several ways it can go, so no animal says the same thing
    /// twice running, and each is heard as far as that noise carries (a goose overhead from a long way, a hedgehog only
    /// from beside it), quieter and duller through a wall. Nothing plays in a game with no window (tests and the AI's own
    /// copy): there it is only counted.
    ///
    /// A real recording can stand in for any of them: a sound saved as Resources/AnimalCalls/(name)_(number from 0)
    /// is played instead of the made one.
    /// </summary>
    public static class Calls
    {
        public const int Rate = 44100;

        public class Voice
        {
            public string name;
            /// <summary>How many metres it carries; how loud it is beside it (0 to 1); how many ways it can go.</summary>
            public float reach, loud; public int ways;
            /// <summary>It goes round and round with no join (a flock's wings).</summary>
            public bool loop;
            /// <summary>Where most of its sound should be (lowest and highest pitch, for the test).</summary>
            public float lo, hi;
            internal Action<Pen> make;
        }

        static readonly Dictionary<string, Voice> _voices = new Dictionary<string, Voice>();
        public static IEnumerable<Voice> All => _voices.Values;
        public static Voice Get(string name) => name != null && _voices.TryGetValue(name, out var v) ? v : null;

        // ------------------------------------------------------------------ what a noise is drawn with

        internal class Pen
        {
            public float[] d = new float[Rate * 8]; public System.Random r; public int way; public float end; public int wrapN, loopN;
            public float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            public int Ri(int a, int b) => a + r.Next(b - a + 1);
            public bool Chance(float p) => r.NextDouble() < p;
            float White() => (float)(r.NextDouble() * 2 - 1);

            /// <summary>Everything drawn from here on goes round: what runs off the end comes in at the start.</summary>
            public void Wrap(float secs) { wrapN = loopN = (int)(secs * Rate); }
            /// <summary>One long sound made to go round: its tail is laid under its start.</summary>
            public void Fold(float secs, float over)
            {
                int n = (int)(secs * Rate), o = (int)(over * Rate);
                for (int i = 0; i < o && n + i < d.Length; i++) { float u = i / (float)o; d[i] = d[i] * Mathf.Sqrt(u) + d[n + i] * Mathf.Sqrt(1f - u); }
                loopN = n;
            }

            int Start(float at, float dur) { if (at + dur > end) end = at + dur; return (int)(at * Rate); }
            void Add(int i, float x) { if (wrapN > 0) d[i % wrapN] += x; else if (i >= 0 && i < d.Length) d[i] += x; }
            static float Glide(float a, float b, float u) => a <= 0 || b <= 0 ? a : a * Mathf.Pow(b / a, u);
            static float Env(float u, float attack, float release) => (attack <= 0 ? 1f : Mathf.SmoothStep(0f, 1f, u / attack)) * (release <= 0 ? 1f : Mathf.SmoothStep(0f, 1f, (1f - u) / release));
            static float Blep(float t, float dt) { if (t < dt) { t /= dt; return t + t - t * t - 1f; } if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; } return 0f; }

            /// <summary>A whistled note: from one pitch to another (by way of a third in the middle, if given), with a wobble
            /// of pitch (vib) or of loudness (trem), a little of the octave above (h2), a little breath.</summary>
            public void Whistle(float at, float dur, float f0, float f1, float amp, float vib = 0f, float vibDepth = 0f, float h2 = 0f, float attack = 0.2f, float release = 0.35f, float fmid = 0f, float breath = 0f, float trem = 0f, float tremDepth = 0f)
            {
                int a = Start(at, dur), n = (int)(dur * Rate); double ph = 0; float lp = 0;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n, t = i / (float)Rate;
                    float f = fmid > 0 ? (u < 0.5f ? Glide(f0, fmid, u * 2f) : Glide(fmid, f1, u * 2f - 1f)) : Glide(f0, f1, u);
                    if (vib > 0) f *= 1f + vibDepth * Mathf.Sin(2f * Mathf.PI * vib * t);
                    ph += f / Rate; if (ph > 1e6) ph -= 1e6;
                    float s = Mathf.Sin((float)(2 * Math.PI * ph)) + h2 * Mathf.Sin((float)(4 * Math.PI * ph));
                    if (breath > 0) { float w = White(); lp += (w - lp) * 0.35f; s += (w - lp) * breath; }
                    float e = Env(u, attack, release); if (trem > 0) e *= 1f - tremDepth * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * trem * t));
                    Add(a + i, s * e * amp);
                }
            }

            /// <summary>A voiced note: a throat's buzz at a pitch that moves (pitch, by how far through the note it is) sent
            /// through the hollows of a mouth or a bill (fm: for each, its pitch, how sharp it is, how strong). bright: how
            /// harsh the buzz is; rough: how much it rattles, and how fast; breath: air in it; move: how each hollow shifts
            /// through the note (times its pitch).</summary>
            public void Voiced(float at, float dur, Func<float, float> pitch, float amp, float[] fm, float bright = 0.7f, float rough = 0f, float roughHz = 60f, float breath = 0f, float attack = 0.1f, float release = 0.35f, Func<float, int, float> move = null, float vib = 0f, float vibDepth = 0f)
            {
                int a = Start(at, dur), n = (int)(dur * Rate), nf = fm.Length / 3;
                var lo = new float[nf]; var bd = new float[nf]; var fc = new float[nf];
                double ph = r.NextDouble(); float rn = 0, k = Mathf.Min(1f, 2f * Mathf.PI * roughHz / Rate), norm = 1f / Mathf.Sqrt(k / (2f - k) / 3f);
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    if ((i & 31) == 0) for (int j = 0; j < nf; j++) fc[j] = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(6500f, fm[j * 3] * (move != null ? move(u, j) : 1f)) / Rate);
                    rn += (White() - rn) * k; float rr = Mathf.Clamp(rn * norm, -2f, 2f) * 0.5f;
                    float f = pitch(u) * (1f + rough * 0.06f * rr); if (vib > 0) f *= 1f + vibDepth * Mathf.Sin(2f * Mathf.PI * vib * i / Rate);
                    double dp = f / Rate; ph += dp; if (ph >= 1) ph -= 1;
                    float pp = (float)ph;
                    float saw = 2f * pp - 1f - Blep(pp, (float)dp);
                    float glot = (pp < 0.4f ? 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * pp / 0.4f) : 0f) * 2f - 0.4f;
                    float src = Mathf.Lerp(glot, saw, bright) * (1f + rough * rr) + breath * White();
                    float y = src * 0.03f;
                    for (int j = 0; j < nf; j++)
                    {
                        float q = 1f / fm[j * 3 + 1];
                        lo[j] += fc[j] * bd[j]; float hi = src - lo[j] - q * bd[j]; bd[j] += fc[j] * hi;
                        y += bd[j] * q * fm[j * 3 + 2];
                    }
                    Add(a + i, y * Env(u, attack, release) * amp);
                }
            }

            /// <summary>Air: a hiss, a puff, a click, a wing's swish, round a pitch that can move, sharp (q high) or wide.</summary>
            public void Hiss(float at, float dur, float f0, float f1, float q, float amp, float attack = 0.15f, float release = 0.5f, float flutter = 0f, float flutterDepth = 0f)
            {
                int a = Start(at, dur), n = (int)(dur * Rate); float lo = 0, bd = 0, damp = 1f / Mathf.Max(0.5f, q), fc = 0.1f, level = 1f;
                float ph = R(0f, 6.28f);
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    if ((i & 31) == 0) { fc = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(6500f, Glide(f0, f1, u)) / Rate); level = 0.8f / Mathf.Sqrt(fc / damp + 1e-4f); }
                    lo += fc * bd; float hi = White() - lo - damp * bd; bd += fc * hi;
                    float e = Env(u, attack, release); if (flutter > 0) e *= 1f - flutterDepth * (0.5f + 0.5f * Mathf.Sin(ph + 2f * Mathf.PI * flutter * i / Rate));
                    Add(a + i, bd * level * e * amp);
                }
            }

            /// <summary>A low knock that dies away (a foot on the ground).</summary>
            public void Thud(float at, float f0, float f1, float decay, float amp)
            {
                float dur = 6f / decay; int a = Start(at, dur), n = (int)(dur * Rate); double ph = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate; ph += Glide(f0, f1, i / (float)n) / Rate;
                    Add(a + i, Mathf.Sin((float)(2 * Math.PI * ph)) * Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 500f) * amp);
                }
            }
        }

        static float[] F(params float[] x) => x;
        /// <summary>How much of each noise there is (the wish of 2026-12-22, when she had heard them: 'those birds are
        /// loud and annoying', and her choice: much quieter and rarer). Each is a quarter as loud as it was first made,
        /// carries about a quarter as far (never more than 60 m: a robin 15 m, a goose 60 m; the smallest noises keep up
        /// to 5 m so a cat being stroked is still heard), and an animal takes one in ten of the moments it used to call at
        /// (Creature.CallChance, Flocks). The numbers written by each noise below are how far and how loud a real one is.</summary>
        public const float Quiet = 0.25f, Near = 0.27f, NearMost = 60f, NearLeast = 5f; public static float Rare = 0.1f;      // (Rare: the console's animals.rare can change it)
        static void V(string name, float reach, float loud, int ways, float lo, float hi, Action<Pen> make, bool loop = false) => _voices[name] = new Voice { name = name, reach = Mathf.Clamp(reach * Near, Mathf.Min(reach, NearLeast), NearMost), loud = loud * Quiet, ways = ways, lo = lo, hi = hi, make = make, loop = loop };

        // ------------------------------------------------------------------ every noise

        static Calls()
        {
            // ---- on the water
            V("quack", 70f, 0.8f, 4, 600f, 3400f, p =>      // a hen mallard's run of quacks, the first the longest and loudest
            {
                int n = p.way == 0 ? 5 : p.way == 1 ? 3 : p.way == 2 ? 1 : 7; float t = 0, f = p.R(250f, 300f);
                for (int i = 0; i < n; i++)
                {
                    float dur = (i == 0 ? 0.26f : 0.2f) * Mathf.Lerp(1f, 0.72f, i / 6f), f0 = f * (1f - 0.03f * i);
                    p.Voiced(t, dur, u => f0 * (1.08f - 0.28f * u), Mathf.Lerp(1f, 0.5f, i / 6f), F(950, 5, 1f, 1900, 6, 0.7f, 2900, 7, 0.35f), bright: 0.85f, rough: 0.3f, roughHz: 75f, breath: 0.08f, attack: 0.08f, release: 0.45f);
                    t += dur + 0.07f + 0.012f * i;
                }
            });
            V("peep", 16f, 0.35f, 3, 2600f, 5400f, p =>     // a duckling, a cygnet: thin rising whistles
            {
                int n = 2 + p.way; float t = 0;
                for (int i = 0; i < n; i++) { float f = p.R(3300f, 3900f); p.Whistle(t, 0.085f, f, f * 1.28f, 1f - 0.1f * i, h2: 0.15f, attack: 0.25f, release: 0.4f); t += p.R(0.13f, 0.2f); }
            });
            V("honk", 300f, 1f, 3, 700f, 3300f, p =>        // a goose: a-HONK, the second half jumping up
            {
                int n = 1 + p.way; float t = 0;
                for (int i = 0; i < n; i++)
                {
                    float f = p.R(400f, 450f);
                    p.Voiced(t, 0.13f, u => f * (0.9f + 0.1f * u), 0.6f, F(900, 4, 1f, 1700, 5, 0.6f, 2700, 6, 0.3f), bright: 0.9f, rough: 0.12f, roughHz: 60f, attack: 0.15f, release: 0.3f);
                    p.Voiced(t + 0.12f, 0.3f, u => f * (1.32f - 0.12f * u * u), 1f, F(1100, 4, 1f, 1900, 5, 0.7f, 2900, 6, 0.35f), bright: 0.9f, rough: 0.15f, roughHz: 60f, attack: 0.08f, release: 0.5f);
                    t += p.R(0.55f, 0.8f);
                }
            });
            V("swan", 40f, 0.5f, 3, 350f, 6500f, p =>       // a mute swan: a snorting grunt, or a hiss
            {
                if (p.way == 2) { p.Hiss(0f, 0.9f, 5200f, 4300f, 1.2f, 1f, attack: 0.25f, release: 0.5f); return; }
                float f = p.R(190f, 230f);
                p.Voiced(0f, 0.42f, u => f * (1.1f - 0.25f * u), 1f, F(520, 4, 1f, 1150, 5, 0.6f, 2300, 6, 0.2f), bright: 0.7f, rough: 0.5f, roughHz: 40f, breath: 0.3f, attack: 0.2f, release: 0.5f);
                if (p.way == 1) p.Voiced(0.55f, 0.3f, u => f * (1f - 0.2f * u), 0.7f, F(520, 4, 1f, 1150, 5, 0.6f, 2300, 6, 0.2f), bright: 0.7f, rough: 0.5f, roughHz: 40f, breath: 0.3f, attack: 0.2f, release: 0.5f);
            });
            V("heron", 200f, 0.9f, 2, 700f, 4000f, p =>     // a heron: one harsh fraaank
            {
                float f = p.R(300f, 350f);
                p.Voiced(0f, p.way == 0 ? 0.55f : 0.4f, u => f * (1.05f - 0.25f * u), 1f, F(1100, 3, 1f, 2300, 4, 0.7f, 3400, 5, 0.3f), bright: 1f, rough: 0.85f, roughHz: 55f, breath: 0.35f, attack: 0.06f, release: 0.4f);
            });
            V("croak", 45f, 0.55f, 3, 400f, 2200f, p =>     // a frog: slow beats ringing in its throat, rising
            {
                int n = 2 + p.way * 2; float t = 0, rate = p.R(26f, 34f);
                for (int i = 0; i < n; i++)
                {
                    float dur = p.R(0.28f, 0.4f);
                    p.Voiced(t, dur, u => rate * (0.85f + 0.4f * u), 1f, F(620, 9, 1f, 1350, 10, 0.8f, 2400, 8, 0.25f), bright: 1f, rough: 0.1f, attack: 0.1f, release: 0.25f, move: (u, k) => 1f + 0.25f * u);
                    t += dur + p.R(0.18f, 0.35f);
                }
            });
            V("kingfisher", 90f, 0.45f, 2, 5200f, 8200f, p =>   // a kingfisher: one piercing whistle, or two
            {
                float f = p.R(6600f, 7200f);
                p.Whistle(0f, 0.11f, f, f * 0.97f, 1f, h2: 0.08f, attack: 0.1f, release: 0.3f);
                if (p.way == 1) p.Whistle(0.17f, 0.2f, f * 1.04f, f * 0.95f, 0.9f, h2: 0.08f, attack: 0.1f, release: 0.4f);
            });
            V("seal", 180f, 0.85f, 3, 300f, 2400f, p =>     // a seal: a hoarse moaning bark
            {
                float f = p.R(140f, 175f), t = 0; int n = 1 + p.way;
                for (int i = 0; i < n; i++)
                {
                    float dur = p.R(0.5f, 0.8f);
                    p.Voiced(t, dur, u => f * (1.1f - 0.25f * u + 0.05f * Mathf.Sin(u * 9f)), 1f, F(480, 3, 1f, 980, 4, 0.7f, 2100, 5, 0.2f), bright: 1f, rough: 0.6f, roughHz: 32f, breath: 0.3f, attack: 0.12f, release: 0.45f);
                    t += dur + 0.3f;
                }
            });
            V("click", 4f, 0.25f, 2, 2200f, 6500f, p =>     // a crab: its claws and mouth ticking
            {
                int n = p.Ri(3, 7); float t = 0;
                for (int i = 0; i < n; i++) { p.Hiss(t, 0.012f, p.R(3000f, 5200f), 2500f, 4f, p.R(0.5f, 1f), attack: 0.05f, release: 0.7f); t += p.R(0.07f, 0.3f); }
            });

            // ---- song birds
            V("robin", 55f, 0.5f, 5, 2200f, 8200f, p =>     // a robin: a thin, wistful run of high notes, slurs and ripples
            {
                float t = 0; int n = p.Ri(9, 14);
                for (int i = 0; i < n; i++)
                {
                    float f, dur;
                    switch (p.r.Next(4))
                    {
                        case 0: f = p.R(5200f, 7400f); dur = p.R(0.14f, 0.26f); p.Whistle(t, dur, f, f * p.R(0.9f, 1.06f), p.R(0.6f, 1f), attack: 0.25f, release: 0.4f); break;
                        case 1: f = p.R(4500f, 7000f); dur = p.R(0.06f, 0.12f); p.Whistle(t, dur, f, f * p.R(0.5f, 0.7f), p.R(0.6f, 1f)); break;
                        case 2: f = p.R(3200f, 5200f); dur = p.R(0.18f, 0.32f); p.Whistle(t, dur, f, f * p.R(0.9f, 1.15f), 0.8f, vib: p.R(28f, 45f), vibDepth: p.R(0.08f, 0.2f)); break;
                        default: f = p.R(2800f, 4500f); dur = p.R(0.08f, 0.15f); p.Whistle(t, dur, f, f * p.R(0.8f, 1f), p.R(0.6f, 0.9f), fmid: f * p.R(1.3f, 1.7f)); break;
                    }
                    t += dur + (p.Chance(0.2f) ? p.R(0.12f, 0.25f) : p.R(0.015f, 0.06f));
                }
            });
            V("blackbird", 85f, 0.6f, 5, 1300f, 8400f, p =>     // a blackbird: slow mellow flute notes, then a squeaky scribble
            {
                float t = 0; int n = p.Ri(4, 6);
                for (int i = 0; i < n; i++)
                {
                    float f = p.R(1700f, 2900f), dur = p.R(0.16f, 0.34f);
                    p.Whistle(t, dur, f, f * p.R(0.85f, 1.2f), p.R(0.75f, 1f), vib: 6f, vibDepth: 0.01f, h2: 0.12f, attack: 0.2f, release: 0.35f, fmid: p.Chance(0.5f) ? f * p.R(1.1f, 1.35f) : 0f);
                    t += dur + p.R(0.02f, 0.09f);
                }
                int m = p.Ri(3, 6);
                for (int i = 0; i < m; i++) { float f = p.R(4200f, 7200f), dur = p.R(0.04f, 0.09f); p.Whistle(t, dur, f, f * p.R(0.7f, 1.15f), 0.3f); t += dur + 0.02f; }
            });
            V("tit", 40f, 0.4f, 3, 3800f, 8800f, p =>       // a blue tit: tsee-tsee, then a quick trill lower down
            {
                float t = 0, f = p.R(7200f, 8000f), g = p.R(4600f, 5400f); int n = 2 + p.way % 2, m = p.Ri(6, 10);
                for (int i = 0; i < n; i++) { p.Whistle(t, 0.11f, f, f * 0.96f, 0.8f, attack: 0.2f, release: 0.4f); t += 0.17f; }
                for (int i = 0; i < m; i++) { p.Whistle(t, 0.04f, g * 1.08f, g * 0.94f, 1f, attack: 0.2f, release: 0.4f); t += 0.062f; }
            });
            V("starling", 45f, 0.45f, 4, 1200f, 8000f, p =>     // a starling: a falling whistle, clicks, a wheeze, odd notes
            {
                float t = 0;
                if (p.way != 1) { float f = p.R(3600f, 4400f); p.Whistle(t, p.R(0.35f, 0.55f), f, f * 0.38f, 0.9f, h2: 0.1f, attack: 0.1f, release: 0.3f); t += 0.6f; }
                int n = p.Ri(6, 12);
                for (int i = 0; i < n; i++) { p.Hiss(t, 0.018f, p.R(2500f, 5500f), 3000f, 3f, 0.7f, attack: 0.1f, release: 0.6f); t += p.R(0.05f, 0.09f); }
                float b = p.R(150f, 210f);
                p.Voiced(t, p.R(0.2f, 0.35f), u => b, 0.5f, F(2800, 4, 1f, 4200, 5, 0.6f), bright: 1f, rough: 0.3f, roughHz: 80f); t += 0.4f;
                int m = p.Ri(3, 6);
                for (int i = 0; i < m; i++) { float f = p.R(2500f, 6000f), dur = p.R(0.05f, 0.1f); p.Whistle(t, dur, f, f * p.R(0.6f, 1.3f), 0.7f); t += dur + 0.03f; }
            });
            V("chirp", 35f, 0.45f, 4, 2500f, 6500f, p =>    // a sparrow: cheep, cheep
            {
                int n = 1 + p.way; float t = 0;
                for (int i = 0; i < n; i++) { float f = p.R(3400f, 4200f); p.Whistle(t, p.R(0.07f, 0.1f), f, f * 0.82f, 1f, h2: 0.3f, attack: 0.15f, release: 0.35f, fmid: f * p.R(1.25f, 1.45f), breath: 0.08f); t += p.R(0.16f, 0.3f); }
            });
            V("twitter", 45f, 0.4f, 4, 1700f, 8600f, p =>   // swallows: a hurried warble, sometimes ending in a dry rattle
            {
                int n = p.Ri(12, 22); float t = 0;
                for (int i = 0; i < n; i++) { float f = p.R(3000f, 6500f), dur = p.R(0.03f, 0.07f); p.Whistle(t, dur, f, f * p.R(0.6f, 1.3f), p.R(0.5f, 1f)); t += dur + p.R(0.01f, 0.04f); }
                if (p.way % 2 == 0) for (int i = 0; i < 10; i++) { p.Hiss(t, 0.012f, 4500f, 4000f, 3f, 0.6f, attack: 0.05f, release: 0.7f); t += 0.026f; }
            });

            // ---- bigger birds
            V("coo", 30f, 0.45f, 3, 280f, 1000f, p =>       // a pigeon: coo-ROO-coo, the middle one rolling
            {
                float f = p.R(400f, 460f), t = 0;
                if (p.way != 1) { p.Whistle(t, 0.22f, f * 0.95f, f, 0.6f, h2: 0.12f, attack: 0.3f, release: 0.4f, breath: 0.03f); t += 0.3f; }
                p.Whistle(t, p.way == 2 ? 0.8f : 0.5f, f, f * 0.98f, 1f, h2: 0.12f, attack: 0.25f, release: 0.35f, fmid: f * 1.12f, breath: 0.03f, trem: 24f, tremDepth: 0.45f); t += p.way == 2 ? 0.9f : 0.6f;
                p.Whistle(t, 0.32f, f, f * 0.9f, 0.7f, h2: 0.12f, attack: 0.25f, release: 0.5f, breath: 0.03f);
            });
            V("caw", 170f, 0.9f, 4, 800f, 4200f, p =>       // a crow: caw, caw
            {
                int n = 1 + p.way; float t = 0, f = p.R(480f, 560f);
                for (int i = 0; i < n; i++)
                {
                    float dur = p.R(0.24f, 0.32f);
                    p.Voiced(t, dur, u => f * (1.02f + 0.1f * Mathf.Sin(u * 3.1f) - 0.18f * u), 1f, F(1350, 3, 1f, 2500, 4, 0.75f, 3600, 5, 0.3f), bright: 1f, rough: 0.7f, roughHz: 120f, breath: 0.25f, attack: 0.08f, release: 0.35f);
                    t += dur + p.R(0.14f, 0.22f);
                }
            });
            V("kronk", 230f, 0.9f, 3, 450f, 3000f, p =>     // a raven: a deep rattling kronk
            {
                int n = 1 + p.way; float t = 0, f = p.R(210f, 250f);
                for (int i = 0; i < n; i++)
                {
                    float dur = p.R(0.3f, 0.38f);
                    p.Voiced(t, dur, u => f * (1.05f - 0.2f * u), 1f, F(750, 3, 1f, 1500, 4, 0.7f, 2600, 5, 0.25f), bright: 1f, rough: 0.8f, roughHz: 42f, breath: 0.2f, attack: 0.08f, release: 0.4f);
                    t += dur + p.R(0.2f, 0.3f);
                }
            });
            V("gull", 300f, 1f, 4, 1000f, 4800f, p =>       // a gull: one long keow, or the laughing run of them
            {
                float f = p.R(850f, 1000f);
                void Kyow(float at, float dur, float amp, float up) => p.Voiced(at, dur, u => f * (0.9f + up * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)) - 0.15f * u), amp, F(1700, 4, 1f, 2900, 5, 0.8f, 4200, 5, 0.3f), bright: 0.9f, rough: 0.12f, roughHz: 70f, breath: 0.08f, attack: 0.1f, release: 0.4f);
                if (p.way == 0) { Kyow(0f, 0.5f, 1f, 0.3f); return; }
                if (p.way == 1) { Kyow(0f, 0.4f, 1f, 0.3f); Kyow(0.55f, 0.35f, 0.9f, 0.3f); return; }
                Kyow(0f, 0.45f, 0.8f, 0.2f); Kyow(0.6f, 0.45f, 0.9f, 0.25f);
                float t = 1.2f; int n = p.Ri(5, 8);
                for (int i = 0; i < n; i++) { Kyow(t, 0.22f, 1f - 0.05f * i, 0.38f); t += 0.27f - 0.008f * i; }
            });
            V("hoot", 320f, 0.8f, 3, 450f, 4200f, p =>      // a tawny owl: hooo ... hu, hu-hu-hooooo; or the hen's kee-wick
            {
                if (p.way == 2)
                {
                    p.Voiced(0f, 0.16f, u => 1900f * (1f + 0.25f * u), 0.8f, F(2200, 4, 1f, 3400, 5, 0.5f), bright: 0.5f, rough: 0.1f, attack: 0.1f, release: 0.3f);
                    p.Voiced(0.2f, 0.22f, u => 2500f * (1f + 0.2f * u - 0.15f * u * u), 1f, F(2700, 4, 1f, 3900, 5, 0.5f), bright: 0.5f, rough: 0.1f, attack: 0.08f, release: 0.4f);
                    return;
                }
                float f = p.R(560f, 660f), t = p.way == 0 ? 2.1f : 1.5f;
                p.Whistle(0f, 1f, f * 1.03f, f * 0.97f, 1f, h2: 0.08f, attack: 0.15f, release: 0.35f, breath: 0.03f);
                p.Whistle(t, 0.16f, f, f * 0.98f, 0.6f, h2: 0.08f); t += 0.42f;
                p.Whistle(t, 1.35f, f * 1.02f, f * 0.93f, 1f, vib: 13f, vibDepth: 0.02f, h2: 0.08f, attack: 0.1f, release: 0.5f, breath: 0.03f, trem: 13f, tremDepth: 0.5f);
            });
            V("mew", 500f, 0.9f, 2, 1400f, 5000f, p =>      // a buzzard, high up: a long falling pee-yaah
            {
                float f = p.R(1900f, 2200f);
                p.Voiced(0f, p.R(0.7f, 1f), u => f * (1f + 0.12f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 4f)) - 0.32f * u), 1f, F(2300, 4, 1f, 3300, 5, 0.7f, 4600, 5, 0.25f), bright: 0.7f, rough: 0.1f, roughHz: 60f, breath: 0.06f, attack: 0.06f, release: 0.5f);
            });

            // ---- on four legs
            V("woof", 220f, 0.8f, 3, 300f, 2600f, p =>        // a dog: woof
            {
                int n = 1 + p.way; float t = 0, f = p.R(170f, 220f);
                for (int i = 0; i < n; i++)
                {
                    p.Hiss(t, 0.05f, 900f, 500f, 1f, 0.5f, attack: 0.05f, release: 0.7f);
                    p.Voiced(t, 0.17f, u => f * (1f + 0.3f * Mathf.Sin(Mathf.PI * u * 0.8f) - 0.3f * u), 1f, F(520, 3, 1f, 1050, 4, 0.8f, 2200, 5, 0.3f), bright: 0.9f, rough: 0.45f, roughHz: 60f, breath: 0.3f, attack: 0.04f, release: 0.45f);
                    t += p.R(0.32f, 0.5f);
                }
            });
            V("yip", 100f, 0.8f, 3, 900f, 4400f, p =>       // a small dog: sharp yips
            {
                int n = 2 + p.way; float t = 0, f = p.R(650f, 800f);
                for (int i = 0; i < n; i++)
                {
                    p.Voiced(t, 0.085f, u => f * (1f + 0.35f * Mathf.Sin(Mathf.PI * u) - 0.15f * u), 1f, F(1500, 4, 1f, 2900, 5, 0.6f, 4000, 5, 0.2f), bright: 0.75f, rough: 0.2f, roughHz: 90f, breath: 0.1f, attack: 0.05f, release: 0.4f);
                    t += p.R(0.12f, 0.2f);
                }
            });
            V("fox", 320f, 0.85f, 2, 800f, 3800f, p =>      // a fox: three or four hoarse barks
            {
                int n = 3 + p.way; float t = 0, f = p.R(620f, 720f);
                for (int i = 0; i < n; i++)
                {
                    p.Voiced(t, 0.15f, u => f * (1f + 0.28f * Mathf.Sin(Mathf.PI * u) - 0.2f * u), 1f, F(1300, 3, 1f, 2400, 4, 0.7f, 3500, 5, 0.3f), bright: 1f, rough: 0.5f, roughHz: 95f, breath: 0.25f, attack: 0.05f, release: 0.4f);
                    t += 0.31f;
                }
            });
            V("meow", 60f, 0.65f, 4, 350f, 3600f, p =>      // a cat: mi-a-ow, its mouth opening and closing through it
            {
                float f = p.R(430f, 560f), dur = p.way == 3 ? 0.35f : p.R(0.6f, 0.9f);
                p.Voiced(0f, dur, u => f * (0.85f + 0.5f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f)) * (1f - 0.25f * u)), 1f, F(700, 5, 1f, 1900, 6, 0.8f, 3100, 6, 0.35f), bright: 0.6f, rough: 0.06f, roughHz: 50f, breath: 0.05f, attack: 0.18f, release: 0.4f,
                    move: (u, k) => k == 0 ? Mathf.Lerp(0.6f, 1.45f, Mathf.Sin(Mathf.PI * u)) : k == 1 ? Mathf.Lerp(1.2f, 0.55f, u) : 1f, vib: 5.5f, vibDepth: 0.012f);
            });
            V("purr", 6f, 0.5f, 1, 80f, 1200f, p =>         // a cat that is glad: breathing in, breathing out
            {
                for (int b = 0; b < 2; b++)
                {
                    float beat = b == 0 ? 27f : 23f;
                    p.Voiced(b * 0.85f, 0.8f, u => beat, b == 0 ? 0.8f : 1f, F(160, 2, 1f, 420, 3, 0.5f, 900, 3, 0.12f), bright: 1f, rough: 0.15f, roughHz: 20f, breath: 0.15f, attack: 0.2f, release: 0.2f);
                }
            });
            V("snuffle", 9f, 0.3f, 2, 700f, 4200f, p =>     // a hedgehog: snuffling along
            {
                int n = p.Ri(4, 8); float t = 0;
                for (int i = 0; i < n; i++) { p.Hiss(t, p.R(0.05f, 0.08f), p.R(1400f, 2600f), 1200f, 1.3f, p.R(0.6f, 1f), attack: 0.3f, release: 0.5f); t += p.R(0.11f, 0.17f); }
            });
            V("chatter", 60f, 0.5f, 2, 1200f, 6000f, p =>   // a red squirrel: chuk-chuk-chuk, scolding
            {
                int n = p.Ri(4, 9); float t = 0;
                for (int i = 0; i < n; i++)
                {
                    p.Hiss(t, 0.03f, 3200f, 1800f, 2f, 0.8f, attack: 0.05f, release: 0.7f);
                    p.Voiced(t, 0.05f, u => 900f * (1.2f - 0.4f * u), 0.7f, F(2200, 4, 1f, 3600, 5, 0.5f), bright: 0.9f, rough: 0.3f, roughHz: 100f, attack: 0.05f, release: 0.6f);
                    t += p.R(0.1f, 0.16f);
                }
                if (p.way == 1) p.Whistle(t + 0.05f, 0.3f, 3800f, 2600f, 0.6f, h2: 0.2f, vib: 30f, vibDepth: 0.05f);
            });
            V("thump", 28f, 0.6f, 2, 30f, 500f, p =>        // a rabbit: a hind foot on the ground, to warn the others
            {
                for (int k = 0; k <= p.way; k++) { p.Thud(k * 0.35f, 75f, 55f, 28f, 1f); p.Hiss(k * 0.35f, 0.05f, 300f, 150f, 0.8f, 0.3f, attack: 0.05f, release: 0.8f); }
            });
            V("bark", 320f, 0.9f, 2, 500f, 3200f, p =>      // a deer that has seen something: a gruff bark, and again
            {
                int n = 1 + p.way * 2; float t = 0, f = p.R(330f, 400f);
                for (int i = 0; i < n; i++)
                {
                    p.Voiced(t, 0.22f, u => f * (1.1f - 0.3f * u), 1f, F(850, 3, 1f, 1700, 4, 0.7f, 2800, 5, 0.25f), bright: 1f, rough: 0.65f, roughHz: 70f, breath: 0.3f, attack: 0.04f, release: 0.5f);
                    t += p.R(0.7f, 1.1f);
                }
            });
            V("bleat", 50f, 0.5f, 2, 700f, 3600f, p =>      // a fawn: a thin bleat for its mother
            {
                float f = p.R(820f, 950f);
                for (int i = 0; i <= p.way; i++) p.Voiced(i * 0.6f, p.R(0.3f, 0.42f), u => f * (0.95f + 0.12f * Mathf.Sin(Mathf.PI * u)), 1f, F(1500, 5, 1f, 2900, 6, 0.6f), bright: 0.5f, rough: 0.1f, roughHz: 40f, attack: 0.15f, release: 0.4f);
            });
            V("grunt", 25f, 0.5f, 2, 150f, 2000f, p =>      // a badger: low grunts as it roots about
            {
                int n = p.Ri(2, 4); float t = 0, f = p.R(95f, 125f);
                for (int i = 0; i < n; i++)
                {
                    float dur = p.R(0.12f, 0.2f);
                    p.Voiced(t, dur, u => f * (1.1f - 0.2f * u), 1f, F(380, 3, 1f, 900, 4, 0.6f, 1800, 4, 0.15f), bright: 1f, rough: 0.7f, roughHz: 30f, breath: 0.35f, attack: 0.1f, release: 0.4f);
                    t += dur + p.R(0.1f, 0.25f);
                }
            });

            // ---- on the farm
            V("baa", 160f, 0.7f, 3, 400f, 3200f, p =>       // a ewe: a flat shaking baa, through the nose
            {
                float f = p.R(175f, 215f), dur = p.way == 2 ? 0.6f : p.R(0.8f, 1.1f);
                p.Voiced(0f, dur, u => f * (1.04f - 0.1f * u + 0.05f * Mathf.Sin(Mathf.PI * u)), 1f, F(720, 5, 1f, 1650, 6, 0.75f, 2700, 6, 0.4f), bright: 0.95f, rough: 0.25f, roughHz: 45f, breath: 0.06f, attack: 0.12f, release: 0.4f, move: (u, k) => u < 0.12f ? 0.6f + u * 3.3f : 1f, vib: p.R(7.5f, 9f), vibDepth: 0.055f);
            });
            V("lamb", 90f, 0.5f, 3, 700f, 4200f, p =>       // a lamb: the same, high and thin, and in a hurry
            {
                float t = 0; for (int i = 0; i <= p.way; i++) { float f = p.R(400f, 480f), dur = p.R(0.35f, 0.55f); p.Voiced(t, dur, u => f * (0.96f + 0.1f * Mathf.Sin(Mathf.PI * u)), 1f, F(1150, 5, 1f, 2500, 6, 0.7f, 3600, 6, 0.3f), bright: 0.85f, rough: 0.12f, roughHz: 45f, attack: 0.12f, release: 0.4f, vib: p.R(9f, 11f), vibDepth: 0.06f); t += dur + p.R(0.15f, 0.4f); }
            });
            V("moo", 260f, 0.9f, 3, 110f, 1500f, p =>       // a cow: closed lips first, then it opens and carries, and falls
            {
                float f = p.R(98f, 122f), dur = p.way == 1 ? 1.1f : p.R(1.6f, 2.1f);
                p.Voiced(0f, dur, u => f * (0.86f + 0.3f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f))), 1f, F(300, 4, 1f, 720, 5, 0.7f, 1500, 5, 0.18f), bright: 0.75f, rough: 0.16f, roughHz: 30f, breath: 0.08f, attack: 0.18f, release: 0.35f, move: (u, k) => 0.62f + 0.55f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.15f)));
            });
            V("calf", 120f, 0.6f, 2, 220f, 2400f, p =>      // a calf: shorter, and it cracks
            {
                float f = p.R(190f, 230f); p.Voiced(0f, p.R(0.7f, 0.95f), u => f * (0.9f + 0.25f * Mathf.Sin(Mathf.PI * u)) * (u > 0.62f && p.way == 1 ? 1.22f : 1f), 1f, F(480, 4, 1f, 1050, 5, 0.7f, 2200, 5, 0.25f), bright: 0.75f, rough: 0.12f, roughHz: 40f, breath: 0.06f, attack: 0.15f, release: 0.4f, move: (u, k) => 0.7f + 0.4f * Mathf.Sin(Mathf.PI * u));
            });
            V("heehaw", 320f, 0.9f, 2, 250f, 3600f, p =>    // a donkey: in with a squeak, out with a roar, in again, each a little less
            {
                int n = 3 + p.way; float t = 0;
                for (int i = 0; i < n; i++)
                {
                    float less = Mathf.Lerp(1f, 0.55f, i / 4f), a = p.R(560f, 640f), b = p.R(190f, 225f);
                    p.Voiced(t, 0.34f, u => a * (0.85f + 0.3f * u), 0.55f * less, F(1300, 4, 1f, 2500, 5, 0.8f, 3500, 5, 0.3f), bright: 0.8f, rough: 0.35f, roughHz: 60f, breath: 0.45f, attack: 0.2f, release: 0.25f); t += 0.37f;
                    p.Voiced(t, 0.52f, u => b * (1.1f - 0.22f * u), less, F(620, 3, 1f, 1350, 4, 0.8f, 2600, 5, 0.3f), bright: 1f, rough: 0.6f, roughHz: 45f, breath: 0.16f, attack: 0.08f, release: 0.35f); t += 0.6f;
                }
            });
            V("oink", 70f, 0.6f, 3, 150f, 2400f, p =>       // a pig: a run of grunts down its nose
            {
                int n = 2 + p.way; float t = 0, f = p.R(105f, 130f);
                for (int i = 0; i < n; i++) { float dur = p.R(0.14f, 0.24f), g = f * p.R(0.92f, 1.12f); p.Voiced(t, dur, u => g * (0.9f + 0.3f * u), p.R(0.7f, 1f), F(420, 3, 1f, 1100, 4, 0.7f, 2100, 5, 0.2f), bright: 1f, rough: 0.8f, roughHz: 34f, breath: 0.25f, attack: 0.08f, release: 0.35f); t += dur + p.R(0.07f, 0.22f); }
            });
            V("piglet", 60f, 0.45f, 2, 600f, 4800f, p =>    // a piglet: small squeaky grunts, and now and then a squeal
            {
                int n = 3 + p.way * 2; float t = 0; for (int i = 0; i < n; i++) { float f = p.R(330f, 420f); p.Voiced(t, 0.07f, u => f * (0.9f + 0.35f * u), 0.8f, F(900, 3, 1f, 2300, 5, 0.6f), bright: 0.9f, rough: 0.4f, roughHz: 50f, attack: 0.1f, release: 0.4f); t += p.R(0.11f, 0.2f); }
                if (p.way == 1) { float f = p.R(900f, 1050f); p.Voiced(t, 0.28f, u => f * (0.8f + 0.5f * Mathf.Sin(Mathf.PI * u)), 0.6f, F(1800, 4, 1f, 3400, 5, 0.8f), bright: 0.9f, rough: 0.2f, roughHz: 60f, attack: 0.15f, release: 0.4f); }
            });
            V("cluck", 40f, 0.5f, 4, 400f, 3000f, p =>      // a hen talking to herself: soft low clucks, uneven, one drawn out
            {
                int n = 3 + p.way * 2; float t = 0; for (int i = 0; i < n; i++) { bool last = i == n - 1 && p.way > 0; float f = p.R(360f, 430f), dur = last ? 0.36f : 0.055f; p.Voiced(t, dur, u => f * (last ? 0.9f + 0.45f * u : 1.12f - 0.3f * u), last ? 0.75f : p.R(0.6f, 1f), F(900, 4, 1f, 1900, 5, 0.5f), bright: 0.65f, rough: last ? 0.35f : 0.1f, roughHz: 45f, attack: 0.1f, release: 0.5f); t += dur + p.R(0.12f, 0.34f); }
            });
            V("cackle", 120f, 0.7f, 2, 600f, 3400f, p =>    // a hen put out: buk buk buk bu-KAWK
            {
                int n = 4 + p.way * 2; float t = 0; for (int i = 0; i < n; i++) { bool up = i == n - 1; float f = up ? p.R(620f, 700f) : p.R(430f, 480f); p.Voiced(t, up ? 0.4f : 0.075f, u => f * (up ? 0.8f + 0.5f * Mathf.Sin(Mathf.PI * u * 0.8f) : 1.1f - 0.25f * u), up ? 1f : 0.7f, F(1150, 4, 1f, 2300, 5, 0.7f, 3200, 6, 0.3f), bright: 0.85f, rough: 0.3f, roughHz: 60f, attack: 0.08f, release: 0.45f); t += up ? 0.5f : p.R(0.13f, 0.18f); }
            });
            V("cheep", 20f, 0.3f, 3, 2400f, 5600f, p =>     // chicks: quick falling cheeps
            {
                int n = 2 + p.way; float t = 0; for (int i = 0; i < n; i++) { float f = p.R(3900f, 4600f); p.Whistle(t, 0.07f, f, f * 0.72f, 1f - 0.12f * i, h2: 0.12f, attack: 0.18f, release: 0.45f); t += p.R(0.11f, 0.24f); }
            });
            V("crow", 420f, 0.95f, 2, 500f, 3600f, p =>     // a rooster: four notes, the third the highest, the last let down slowly
            {
                float f = p.R(520f, 580f); var fm = F(1100, 4, 1f, 2100, 5, 0.75f, 3100, 6, 0.35f);
                p.Voiced(0f, 0.15f, u => f * (0.9f + 0.2f * u), 0.75f, fm, bright: 0.9f, rough: 0.12f, roughHz: 60f, attack: 0.12f, release: 0.25f); p.Voiced(0.18f, 0.15f, u => f * (1.15f + 0.1f * u), 0.8f, fm, bright: 0.9f, rough: 0.1f, roughHz: 60f, attack: 0.12f, release: 0.25f);
                p.Voiced(0.36f, 0.42f, u => f * (1.42f + 0.22f * Mathf.Sin(Mathf.PI * u)), 1f, fm, bright: 0.95f, rough: 0.14f, roughHz: 70f, attack: 0.08f, release: 0.2f); p.Voiced(0.8f, p.way == 0 ? 0.95f : 0.7f, u => f * (1.5f - 0.65f * Mathf.Pow(u, 1.4f)), 0.95f, fm, bright: 0.95f, rough: 0.26f, roughHz: 55f, attack: 0.06f, release: 0.55f);
            });

            // ---- wings
            V("wings", 24f, 0.5f, 3, 200f, 2400f, p =>      // one bird getting up: a clatter of wing beats, slowing
            {
                int n = p.Ri(7, 11); float t = 0, gap = 0.085f;
                for (int i = 0; i < n; i++) { p.Hiss(t, 0.06f, p.R(700f, 1100f), 400f, 0.7f, 1f - 0.06f * i, attack: 0.25f, release: 0.5f); t += gap; gap *= 1.04f; }
            });
            V("flutter", 48f, 0.55f, 1, 200f, 2600f, p =>   // a flock going by: many wings, none in time with another
            {
                p.Wrap(2.4f);
                for (int i = 0; i < 90; i++) p.Hiss(p.R(0f, 2.4f), p.R(0.04f, 0.07f), p.R(600f, 1400f), 400f, 0.7f, p.R(0.3f, 1f), attack: 0.3f, release: 0.5f);
            }, loop: true);
            V("rush", 210f, 0.7f, 1, 150f, 3000f, p =>      // hundreds of starlings turning: a soft roar that swells and thins
            {
                p.Hiss(0f, 4.7f, 420f, 420f, 0.5f, 1f, attack: 0f, release: 0f, flutter: 0.5f, flutterDepth: 0.3f);
                p.Hiss(0f, 4.7f, 1600f, 1600f, 0.6f, 0.35f, attack: 0f, release: 0f, flutter: 11f, flutterDepth: 0.5f);
                p.Fold(4f, 0.6f);
            }, loop: true);
        }

        // ------------------------------------------------------------------ making one

        static readonly Dictionary<string, float[]> _data = new Dictionary<string, float[]>();
        static int Stable(string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h; } }

        /// <summary>One way of one noise, as numbers (the same every time it is asked for).</summary>
        public static float[] Data(string name, int way)
        {
            var v = Get(name); if (v == null) return null;
            way = ((way % v.ways) + v.ways) % v.ways;
            string key = name + "_" + way;
            if (_data.TryGetValue(key, out var d)) return d;
            var p = new Pen { r = new System.Random(Stable(name) * 31 + way * 7919), way = way };
            v.make(p);
            int n = p.loopN > 0 ? p.loopN : Mathf.Min(p.d.Length, (int)((p.end + 0.03f) * Rate));
            d = new float[n]; Array.Copy(p.d, d, n);
            double sum = 0; for (int i = 0; i < n; i++) sum += d[i];
            float mean = (float)(sum / n), peak = 1e-6f;
            for (int i = 0; i < n; i++) { d[i] -= mean; float a = Mathf.Abs(d[i]); if (a > peak) peak = a; }
            float g = 0.9f / peak; int fade = p.loopN > 0 ? 0 : (int)(0.004f * Rate);
            for (int i = 0; i < n; i++) { float e = fade > 0 ? Mathf.Clamp01(i / (float)fade) * Mathf.Clamp01((n - 1 - i) / (float)fade) : 1f; d[i] *= g * e; }
            return _data[key] = d;
        }

        static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        static AudioClip Clip(Voice v, int way)
        {
            way = ((way % v.ways) + v.ways) % v.ways;
            string key = v.name + "_" + way;
            if (_clips.TryGetValue(key, out var clip)) return clip;
            clip = Resources.Load<AudioClip>("AnimalCalls/" + key);      // (a real recording, if one has been put there)
            if (clip == null)
            {
                var d = Data(v.name, way);
                clip = AudioClip.Create("call " + key, d.Length, 1, Rate, false);
                clip.SetData(d, 0);
            }
            return _clips[key] = clip;
        }

        // ------------------------------------------------------------------ hearing one

        static AudioListener _ear; static float _earAt = -9f;
        /// <summary>For tests: where the ears are taken to be.</summary>
        public static Vector3? EarForTest;
        /// <summary>Where the ears of this game are (nothing if there are none yet).</summary>
        public static Vector3? Ear
        {
            get
            {
                if (EarForTest != null) return EarForTest;
                if (_ear == null || !_ear.isActiveAndEnabled)
                {
                    if (Time.unscaledTime - _earAt < 1f) return null;
                    _earAt = Time.unscaledTime; _ear = null;
                    foreach (var l in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled) { _ear = l; break; }
                    if (_ear == null) return null;
                }
                return _ear.transform.position;
            }
        }

        /// <summary>How a noise thins with distance: full beside it, nothing at the end of its reach (x: how far, as a part of its reach).</summary>
        public static float Fall(float x) => x <= 0.05f ? 1f : x >= 1f ? 0f : Mathf.Pow(1f - (x - 0.05f) / 0.95f, 2.2f);
        static AnimationCurve _fall;
        static AnimationCurve FallCurve
        {
            get
            {
                if (_fall != null) return _fall;
                _fall = new AnimationCurve();
                for (int i = 0; i <= 16; i++) _fall.AddKey(new Keyframe(i / 16f, Fall(i / 16f)));
                for (int i = 0; i <= 16; i++) _fall.SmoothTangents(i, 0f);
                return _fall;
            }
        }

        /// <summary>How loud a noise made at one place is at another (0 to 1, before its own loudness): by distance, and by
        /// the walls, floors and roofs between, as a voice is.</summary>
        public static float Gain(Voice v, Vector3 at, Vector3 ear, out int walls)
        {
            walls = 0;
            float d = Vector3.Distance(at, ear); if (v == null || d >= v.reach) return 0f;
            float g = Fall(d / v.reach); if (g < 0.004f) return 0f;
            walls = Media.Hearing.Walls(at, ear);
            return g * Media.Hearing.WallGain(walls);
        }

        /// <summary>How many times each noise has been made, heard or not (for tests), and the last one that reached the ears.</summary>
        public static readonly Dictionary<string, int> Made = new Dictionary<string, int>();
        public static int MadeAll, HeardAll; public static string LastHeard = ""; public static float LastGain; public static int LastWalls;
        public static int MadeOf(string name) => Made.TryGetValue(name, out int n) ? n : 0;

        class Player { public AudioSource s; public AudioLowPassFilter dull; }
        static readonly List<Player> _pool = new List<Player>();
        static GameObject _root;
        const int Most = 14;

        static Player Free()
        {
            if (_root == null) { _pool.Clear(); _root = new GameObject("Animal calls"); UnityEngine.Object.DontDestroyOnLoad(_root); }
            foreach (var p in _pool) if (p.s != null && !p.s.isPlaying) return p;
            if (_pool.Count >= Most) return null;
            var go = new GameObject("call"); go.transform.SetParent(_root.transform, false);
            var s = go.AddComponent<AudioSource>(); Set(s);
            var made = new Player { s = s, dull = go.AddComponent<AudioLowPassFilter>() };
            made.dull.enabled = false;
            _pool.Add(made);
            return made;
        }
        static void Set(AudioSource s)
        {
            s.playOnAwake = false; s.spatialBlend = 1f; s.dopplerLevel = 0f; s.spread = 20f; s.priority = 170;
            s.rolloffMode = AudioRolloffMode.Custom; s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, FallCurve);
        }

        /// <summary>An animal makes its noise at a place. which: any number of the animal's own (it picks the way the noise
        /// goes). Heard only within its reach; quieter and duller through walls. True if it reached the ears here.</summary>
        public static bool Play(string name, int which, Vector3 at, float loud = 1f, float pitch = 1f)
        {
            var v = Get(name); if (v == null) return false;
            Made[name] = MadeOf(name) + 1; MadeAll++;
            var ear = Ear; if (ear == null) return false;
            float g = Gain(v, at + Vector3.up * 0.2f, ear.Value, out int walls);
            if (g <= 0f) return false;
            HeardAll++; LastHeard = name; LastGain = g; LastWalls = walls;
            if (NetGame.Headless || Application.isBatchMode) return true;
            var p = Free(); if (p == null) return true;
            p.s.transform.position = at;
            p.s.clip = Clip(v, which);
            p.s.minDistance = v.reach * 0.05f; p.s.maxDistance = v.reach;
            p.s.pitch = Mathf.Clamp(pitch, 0.5f, 2.4f);
            p.s.volume = Mathf.Clamp01(v.loud * loud * Media.Hearing.WallGain(walls)) * UI.Settings.Volume;
            p.dull.enabled = walls > 0; if (walls > 0) p.dull.cutoffFrequency = walls > 1 ? 700f : 1500f;
            p.s.Play();
            return true;
        }

        /// <summary>A noise that goes round and round (a flock's wings), for its owner to move about and turn up and down.
        /// Nothing in a game with no window.</summary>
        public static AudioSource Loop(string name)
        {
            var v = Get(name); if (v == null || NetGame.Headless || Application.isBatchMode) return null;
            if (_root == null) { _pool.Clear(); _root = new GameObject("Animal calls"); UnityEngine.Object.DontDestroyOnLoad(_root); }
            var go = new GameObject("loop " + name); go.transform.SetParent(_root.transform, false);
            var s = go.AddComponent<AudioSource>(); Set(s);
            s.clip = Clip(v, 0); s.loop = true; s.minDistance = v.reach * 0.05f; s.maxDistance = v.reach; s.volume = 0f;
            return s;
        }
    }
}
