using System;

namespace Together.Fireworks
{
    /// <summary>The fireworks' sounds as sums, worked out away from the main thread. The booms begin at once, as a blow does; everything else begins soft (some 15 ms at the least, twice that for most). All of it ends in silence, and nothing goes over 0.9.
    /// Each has several takes: the same thing, never quite the same.</summary>
    internal sealed class Synth
    {
        public const int Rate = 24000; const float Tau = 6.2831853f; readonly Random _r; readonly float[] _d; readonly int _n;
        Synth(int seed, float len) { _r = new Random(seed); _n = (int)(len * Rate); _d = new float[_n]; }

        public static readonly string[] Names = { "open", "boom", "lift", "climb", "rustle", "fountain", "water", "wheel", "fire", "wind", "wings", "dragon", "phoenix", "crow", "whale", "deep", "chime", "grow", "train", "whistle" };
        public static int Takes(string what) => what switch { "open" => 6, "boom" => 3, "lift" => 4, "climb" => 4, "rustle" => 3, "water" => 3, "crow" => 4, "whale" => 3, "chime" => 3, _ => 2 };

        float Any(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        float N() => (float)(_r.NextDouble() * 2 - 1);
        static float Sin(float x) => (float)Math.Sin(x); static float Exp(float x) => (float)Math.Exp(x);
        static float Up(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0f, 1f); return x * x * (3 - 2 * x); }
        /// <summary>In and out: rises over "a" seconds, falls over the last "b".</summary>
        float Hold(float t, float a, float b) => Up(0, a, t) * (1 - Up((float)_n / Rate - b, (float)_n / Rate, t));
        /// <summary>A noise with the highs taken off above so many hertz, twice over.</summary>
        sealed class Low { float _a, _b; public float Do(float x, float hz) { float k = 1 - Exp(-Tau * hz / Rate); _a += (x - _a) * k; _b += (_a - _b) * k; return _b; } }
        /// <summary>A noise about one pitch: how narrow, 0 to 1.</summary>
        sealed class Band { float _l, _b; public float Do(float x, float hz, float narrow) { float f = 2 * Sin((float)Math.PI * Math.Min(hz, Rate / 6.5f) / Rate), q = 1.1f - narrow; float h = x - _l - q * _b; _b += f * h; _l += f * _b; return _b * q; } }
        /// <summary>A slow wander between 0 and 1.</summary>
        sealed class Wander { readonly Synth _s; float _a, _b, _t, _every; public Wander(Synth s, float every) { _s = s; _every = every; _a = s.Any(0, 1); _b = s.Any(0, 1); } public float Next() { _t += 1f / Rate / _every; if (_t >= 1) { _t -= 1; _a = _b; _b = _s.Any(0, 1); } return _a + (_b - _a) * _t * _t * (3 - 2 * _t); } }

        void Add(Func<float, float> f) { for (int i = 0; i < _n; i++) _d[i] += f((float)i / Rate); }
        /// <summary>A soft struck or plucked tone from second "at" on.</summary>
        void Tone(float at, float hz, float loud, float fall, float attack = 0.018f, float bend = 0f) { int i0 = (int)(at * Rate); float ph = Any(0, Tau); for (int i = Math.Max(0, i0); i < _n; i++) { float t = (float)(i - i0) / Rate, e = Up(0, attack, t) * Exp(-t * fall); if (t > attack && e < 0.0004f) break; ph += Tau * hz * (1 + bend * Exp(-t * 6)) / Rate; _d[i] += Sin(ph) * e * loud; } }
        /// <summary>One blow at second "at": a crack of air, a drum that falls quickly to "hz" and is driven so hard that small loudspeakers have something of it to play, and the air it pushes aside.</summary>
        void Blow(float hz, float loud, float attack, float at = 0f)
        {
            float ph = 0; var a = new Low(); var b = new Low(); var c = new Low(); int i0 = (int)(at * Rate);
            for (int i = i0; i < _n; i++)
            {
                float t = (float)(i - i0) / Rate; ph += Tau * (hz + hz * 2.6f * Exp(-t * 17f) + hz * 0.5f * Exp(-t * 3f)) / Rate; float x = N();
                float drum = (float)Math.Tanh(Sin(ph) * 2.8f * Exp(-t * 3.4f)) * Exp(-t * 2.4f), crack = a.Do(x, 3400) * 1.9f * Exp(-t * 34f), air = b.Do(x, 900) * 2.4f * Exp(-t * 11f), body = c.Do(x, 260) * 4.2f * Exp(-t * 5f);
                _d[i] += Up(0, attack, t) * loud * (drum * 0.95f + crack + air + body);
            }
        }
        /// <summary>What was there comes back: after so many seconds, so loud, with the highs above so many hertz taken off on the way.</summary>
        void Echoes((float at, float loud, float hz)[] back)
        {
            var dry = (float[])_d.Clone(); foreach (var (at, loud, hz) in back) { var l = new Low(); int o = (int)(at * Any(0.93f, 1.07f) * Rate); float g = loud * Any(0.88f, 1.12f); for (int i = o; i < _n; i++) _d[i] += l.Do(dry[i - o], hz) * g; }
        }
        /// <summary>The roll after it, as of thunder far off: it swells within half a second, wanders, and dies away by "fall".</summary>
        void Roll(float loud, float fall) { var a = new Low(); var b = new Low(); var w = new Wander(this, 0.23f); var v = new Wander(this, 0.6f); Add(t => { float x = N(); return loud * Up(0.1f, 0.6f, t) * Exp(-t * fall) * (0.3f + 0.7f * w.Next()) * (0.5f + 0.5f * v.Next()) * (a.Do(x, 190) * 5f + b.Do(x, 520) * 1.1f); }); }
        /// <summary>The open country's answer: what was heard again, softer, duller, and running together.</summary>
        void Room(float wet, float lasts, float dull)
        {
            var dry = (float[])_d.Clone(); var sum = new float[_n]; foreach (float ms in new[] { 71.3f, 83.9f, 97.1f, 113.7f, 131.9f }) { int l = (int)(ms * Any(0.96f, 1.04f) * Rate / 1000); float g = (float)Math.Pow(0.001, ms / 1000 / lasts), low = 0; var b = new float[l]; int j = 0; for (int i = 0; i < _n; i++) { float o = b[j]; low += (o - low) * dull; b[j] = dry[i] + low * g; j = (j + 1) % l; sum[i] += o * 0.2f; } }
            foreach (float ms in new[] { 13.7f, 29.3f }) { int l = (int)(ms * Rate / 1000); var b = new float[l]; int j = 0; for (int i = 0; i < _n; i++) { float o = b[j], x = sum[i] + o * 0.6f; b[j] = x; sum[i] = o - x * 0.6f; j = (j + 1) % l; } } for (int i = 0; i < _n; i++) _d[i] = dry[i] + sum[i] * wet;
        }
        /// <summary>To the same loudness, rounded off where it is loudest, with a soft start and a silent end.</summary>
        float[] Done(float peak = 0.86f, float attack = 0.015f, float end = 0.4f) { float m = 1e-6f, mean = 0; foreach (float x in _d) mean += x; mean /= _n; for (int i = 0; i < _n; i++) { float t = (float)i / Rate; _d[i] = (_d[i] - mean) * Up(0, attack, t) * (1 - Up((float)_n / Rate - end, (float)_n / Rate, t)); m = Math.Max(m, Math.Abs(_d[i])); } for (int i = 0; i < _n; i++) _d[i] = (float)Math.Tanh(_d[i] / m * 1.25f) / (float)Math.Tanh(1.25f) * peak; return _d; }

        /// <summary>One take of one sound, as numbers from -1 to 1 at Rate.</summary>
        public static float[] Render(string what, int take)
        {
            int seed = take * 7919 + 17; foreach (char c in what) seed = unchecked(seed * 31 + c); switch (what)
            {
                // a boom: the crack of it, the blow one feels, then the same again from the houses, the hills and the far shore, each time later, softer and duller, and a long roll that dies away
                case "open": { var s = new Synth(seed, 8.5f); s.Blow(s.Any(52, 62), 1f, 0.004f); s.Echoes(new[] { (0.31f, 0.42f, 1500f), (0.57f, 0.34f, 1050f), (0.94f, 0.3f, 760f), (1.46f, 0.23f, 560f), (2.2f, 0.17f, 430f), (3.1f, 0.11f, 340f) }); s.Roll(0.34f, 0.62f); s.Room(0.3f, 3.4f, 0.2f); return s.Done(0.92f, 0.003f, 1.8f); }
                // the great one: three blows that run into one, deeper, and an answer from all round that takes its time
                case "boom": { var s = new Synth(seed, 12.5f); s.Blow(s.Any(40, 46), 1f, 0.004f); s.Blow(s.Any(54, 62), 0.6f, 0.004f, s.Any(0.05f, 0.08f)); s.Blow(s.Any(34, 38), 0.55f, 0.006f, s.Any(0.13f, 0.17f)); s.Echoes(new[] { (0.43f, 0.5f, 1300f), (0.81f, 0.42f, 900f), (1.35f, 0.36f, 680f), (2.1f, 0.29f, 520f), (3.05f, 0.21f, 420f), (4.3f, 0.15f, 340f), (5.9f, 0.09f, 280f) }); s.Roll(0.5f, 0.42f); s.Room(0.38f, 4.6f, 0.18f); return s.Done(0.97f, 0.003f, 2.6f); }
                case "lift": { var s = new Synth(seed, 1.8f); float ph = 0, f = s.Any(42, 52); var a = new Low(); var b = new Low(); s.Add(t => { ph += Tau * (f + 48 * Exp(-t * 13)) / Rate; float x = s.N(); return Up(0, 0.055f, t) * (Sin(ph) * 0.9f * Exp(-t * 7f) + a.Do(x, 260) * 2.2f * Exp(-t * 9) + b.Do(x, 1100) * 0.35f * Up(0, 0.08f, t) * Exp(-t * 5)); }); s.Room(0.25f, 1.2f, 0.25f); return s.Done(0.8f, 0.018f); }
                case "climb": { var s = new Synth(seed, 2.7f); var a = new Band(); var b = new Low(); var w = new Wander(s, 0.12f); float ph = 0, f = s.Any(820, 1050), g = s.Any(1.25f, 1.6f); s.Add(t => { float k = t / 2.7f, e = Up(0, 0.35f, t) * (1 - Up(1.5f, 2.6f, t)); ph += Tau * f * (1 + (g - 1) * k + 0.006f * Sin(t * 31)) / Rate; return e * (a.Do(s.N(), 900 + 900 * k, 0.75f) * (0.75f + 0.25f * w.Next()) + b.Do(s.N(), 700) * 0.35f + Sin(ph) * 0.05f * (0.6f + 0.4f * w.Next())); }); s.Room(0.3f, 1.4f, 0.4f); return s.Done(0.6f, 0.05f); }
                // gold: a dry, fine rustle, like a great silk curtain let go
                case "rustle": { var s = new Synth(seed, 7f); var a = new Band(); var b = new Band(); var fine = new Wander(s, 0.022f); var slow = new Wander(s, 0.5f); s.Add(t => { float e = Up(0, 1.1f, t) * (1 - Up(2.5f, 6.9f, t)), g = fine.Next(); return e * (0.5f + 0.5f * slow.Next()) * (a.Do(s.N(), 2600, 0.45f) * g * g * 1.4f + b.Do(s.N(), 1300, 0.4f) * 0.4f); }); s.Room(0.35f, 1.6f, 0.5f); return s.Done(0.6f, 0.05f, 1); }
                case "fountain": { var s = new Synth(seed, 8f); var a = new Band(); var b = new Low(); var fine = new Wander(s, 0.05f); var slow = new Wander(s, 0.7f); s.Add(t => s.Hold(t, 1.2f, 1.6f) * (a.Do(s.N(), 2300 + 500 * slow.Next(), 0.35f) * (0.72f + 0.28f * fine.Next()) + b.Do(s.N(), 380) * 0.8f)); return s.Done(0.6f, 0.05f, 1.6f); }
                case "water": { var s = new Synth(seed, 8f); var a = new Low(); var b = new Band(); var slow = new Wander(s, 0.45f); var fine = new Wander(s, 0.04f); s.Add(t => s.Hold(t, 0.5f, 2.5f) * (a.Do(s.N(), 620 + 500 * slow.Next()) * 1.5f + b.Do(s.N(), 1700, 0.4f) * 0.4f * fine.Next())); for (int i = 0; i < 46; i++) s.Tone(s.Any(0.1f, 6.4f), s.Any(320, 860), s.Any(0.03f, 0.1f), s.Any(14, 28), 0.04f, s.Any(-0.35f, -0.1f)); s.Room(0.25f, 1.1f, 0.4f); return s.Done(0.6f, 0.05f, 1.8f); }
                case "wheel": { var s = new Synth(seed, 8f); var a = new Band(); var b = new Low(); float o = s.Any(0, 6); s.Add(t => { float turn = 0.72f + 0.28f * Sin(t * 1.9f + o) * Sin(t * 1.9f + o); return s.Hold(t, 1.2f, 1.6f) * (a.Do(s.N(), 1500 + 700 * turn, 0.5f) * turn + b.Do(s.N(), 240) * 1.1f + Sin(Tau * 74 * t + 0.6f * Sin(t * 1.9f)) * 0.05f); }); return s.Done(0.6f, 0.05f, 1.6f); }
                case "fire": { var s = new Synth(seed, 8f); var a = new Low(); var b = new Low(); var slow = new Wander(s, 0.28f); s.Add(t => s.Hold(t, 1.2f, 1.6f) * (a.Do(s.N(), 170) * 3f * (0.6f + 0.4f * slow.Next()) + b.Do(s.N(), 900) * 0.3f)); for (int i = 0; i < 40; i++) s.Tone(s.Any(0.6f, 6.8f), s.Any(140, 420), s.Any(0.04f, 0.13f), s.Any(16, 30), 0.045f, 0.3f); return s.Done(0.6f, 0.05f, 1.6f); }
                case "wind": { var s = new Synth(seed, 8f); var a = new Band(); var b = new Band(); var w = new Wander(s, 1.1f); var v = new Wander(s, 0.8f); s.Add(t => s.Hold(t, 2f, 2.6f) * (a.Do(s.N(), 260 + 420 * w.Next(), 0.86f) + b.Do(s.N(), 700 + 700 * v.Next(), 0.9f) * 0.45f)); s.Room(0.4f, 2f, 0.35f); return s.Done(0.55f, 0.1f, 2f); }
                // great wings: one slow stroke after another
                case "wings": { var s = new Synth(seed, 6.6f); var a = new Low(); var b = new Band(); float every = 1.5f; s.Add(t => { float k = t / every - (float)Math.Floor(t / every), e = Up(0, 0.35f, k) * (1 - Up(0.35f, 0.95f, k)); return s.Hold(t, 0.4f, 1f) * e * (a.Do(s.N(), 230 + 260 * e) * 2.6f + b.Do(s.N(), 640, 0.6f) * 0.4f); }); s.Room(0.3f, 1.6f, 0.3f); return s.Done(0.7f, 0.05f, 0.9f); }
                case "dragon": { var s = new Synth(seed, 5.6f); var a = new Band(); var b = new Band(); var n = new Low(); var w = new Wander(s, 0.3f); float ph = 0, f = s.Any(50, 60); s.Add(t => { float e = Up(0, 0.55f, t) * (1 - Up(1.9f, 3.9f, t)), bend = 1 + 0.45f * Up(0.1f, 1.2f, t) - 0.5f * Up(1.6f, 3.8f, t); ph += Tau * f * bend * (1 + 0.03f * w.Next()) / Rate; float v = 0; for (int h = 1; h < 9; h++) v += Sin(ph * h + h * h) / h; v *= 0.7f + 0.3f * Sin(t * Tau * 19); float x = v + s.N() * 0.5f; return e * (a.Do(x, 260 + 240 * bend, 0.6f) * 1.2f + b.Do(x, 820, 0.7f) * 0.35f + Sin(ph) * 0.4f + n.Do(s.N(), 420) * 1.2f); }); s.Room(0.6f, 2.8f, 0.25f); return s.Done(0.82f, 0.08f, 1.2f); }
                case "phoenix": { var s = new Synth(seed, 5.5f); float ph = 0, f = s.Any(640, 720); var n = new Band(); s.Add(t => { float v = 0; foreach (var (at, len, from, to) in new[] { (0f, 1.1f, 0.9f, 1.5f), (1.05f, 1.7f, 1.62f, 1.05f) }) if (t >= at && t < at + len) { float k = (t - at) / len, e = Up(0, 0.18f, k) * (1 - Up(0.45f, 1, k)), hz = f * (from + (to - from) * Up(0, 1, k)) * (1 + 0.012f * Sin(t * 34) * k); ph += Tau * hz / Rate; v += e * (Sin(ph) + 0.28f * Sin(ph * 2 + 1) + 0.1f * Sin(ph * 3) + n.Do(s.N(), hz, 0.9f) * 0.25f); } return v; }); s.Room(0.8f, 3f, 0.4f); return s.Done(0.6f, 0.05f, 1.4f); }
                case "crow": { var s = new Synth(seed, 2.4f); var a = new Band(); var b = new Band(); float ph = 0, f = s.Any(330, 400), gap = s.Any(0.5f, 0.62f); int calls = 1 + _pick(s, 3); s.Add(t => { int i = (int)(t / gap); if (i >= calls) return 0; float k = t / gap - i, e = Up(0, 0.14f, k) * (1 - Up(0.4f, 0.75f, k)); ph += Tau * f * (1.12f - 0.3f * k) / Rate; float v = 0; for (int h = 1; h < 8; h++) v += Sin(ph * h + h) / (float)Math.Sqrt(h); v = v * 0.6f + s.N() * 0.8f; return e * (a.Do(v, 1050, 0.75f) + b.Do(v, 1750, 0.8f) * 0.45f); }); s.Room(0.45f, 1.8f, 0.35f); return s.Done(0.5f, 0.03f, 0.6f); }
                case "whale": { var s = new Synth(seed, 9f); float ph = 0, f = s.Any(120, 150); var w = new Wander(s, 1.3f); float u = s.Any(1.7f, 2.3f), v0 = s.Any(0.7f, 1f); s.Add(t => { float hz = f * (1 + (u - 1) * Up(0.4f, 2.8f, t) - (u - v0) * Up(3.4f, 6.4f, t)) * (1 + 0.02f * w.Next() + 0.006f * Sin(t * 26)); ph += Tau * hz / Rate; float e = Up(0, 0.9f, t) * (1 - 0.6f * Up(2.8f, 3.4f, t) * (1 - Up(3.4f, 4f, t))) * (1 - Up(5f, 7f, t)); return e * (Sin(ph) + 0.35f * Sin(ph * 2 + 0.4f) + 0.16f * Sin(ph * 3) + 0.06f * Sin(ph * 5)); }); s.Room(0.9f, 4f, 0.25f); return s.Done(0.7f, 0.1f, 1.6f); }
                case "deep": { var s = new Synth(seed, 9f); float root = take % 2 == 0 ? 98 : 110; foreach (float k in new[] { 1f, 1.5f, 2f, 2.52f, 3f }) { float o = s.Any(0, 6), slow = s.Any(0.5f, 1.1f), hz = root * k * s.Any(0.997f, 1.003f); s.Add(t => s.Hold(t, 2.4f, 3.4f) * Sin(Tau * hz * t + o) * (0.65f + 0.35f * Sin(t * slow + o)) / (0.6f + k)); } s.Room(0.6f, 3.5f, 0.3f); return s.Done(0.5f, 0.1f, 2f); }
                // one soft bell; its overtones die before it does
                case "chime": { var s = new Synth(seed, 6f); const float f = 523.25f; foreach (var (k, l, d) in new[] { (0.5f, 0.35f, 0.9f), (1f, 1f, 1.1f), (2f, 0.4f, 1.9f), (2.76f, 0.2f, 3.2f), (4.07f, 0.09f, 5f) }) { float hz = f * k * s.Any(0.999f, 1.001f); s.Tone(0, hz, l * s.Any(0.8f, 1.2f), d, 0.05f); s.Tone(0.004f, hz * 1.0022f, l * 0.6f, d * 1.1f, 0.055f); } s.Room(0.7f, 3.2f, 0.45f); return s.Done(0.55f, 0.02f, 1.6f); }
                case "grow": { var s = new Synth(seed, 7f); var scale = new[] { 1f, 1.125f, 1.25f, 1.5f, 1.6875f }; int at = 0; for (int i = 0; i < 15; i++) { float hz = 196 * scale[at % 5] * (1 << at / 5); s.Tone(0.05f + i * 0.27f + s.Any(0, 0.04f), hz, 0.5f - 0.015f * i, 2.4f, 0.045f); s.Tone(0.05f + i * 0.27f, hz * 2, 0.12f, 4f, 0.045f); at += s.Any(0, 1) < 0.72f ? 1 : s.Any(0, 1) < 0.5f ? 2 : 0; at = Math.Min(at, 14); } s.Room(0.7f, 3f, 0.4f); return s.Done(0.5f, 0.02f, 1.6f); }
                case "train": { var s = new Synth(seed, 8f); var a = new Low(); var b = new Band(); var c = new Low(); const float beat = 0.38f; s.Add(t => { int i = (int)(t / beat); float k = t / beat - i, e = Up(0, 0.16f, k) * (1 - Up(0.16f, 0.85f, k)) * (i % 4 == 0 ? 1f : 0.72f); return s.Hold(t, 0.8f, 1.6f) * (e * (a.Do(s.N(), 520) * 2f + b.Do(s.N(), 1350, 0.5f) * 0.5f) + c.Do(s.N(), 110) * 1.6f); }); s.Room(0.3f, 1.4f, 0.3f); return s.Done(0.65f, 0.05f, 1.5f); }
                case "whistle": { var s = new Synth(seed, 4.2f); var n = new Band(); foreach (float hz in new[] { 311.1f, 370f, 466.2f, 622.3f }) { float ph = 0, l = hz > 600 ? 0.3f : 0.8f; s.Add(t => { float e = Up(0, 0.22f, t) * (1 - Up(1.5f, 2.3f, t)); ph += Tau * hz * (0.94f + 0.06f * Up(0, 0.35f, t) - 0.05f * Up(1.5f, 2.3f, t)) / Rate; return e * l * (Sin(ph) + 0.2f * Sin(ph * 2)); }); } s.Add(t => Up(0, 0.15f, t) * (1 - Up(1.5f, 2.4f, t)) * n.Do(s.N(), 1100, 0.5f) * 0.5f); s.Room(0.7f, 2.8f, 0.35f); return s.Done(0.55f, 0.05f, 1.2f); }
            }
            return null;
        }
        static int _pick(Synth s, int n) => s._r.Next(n);
    }
}
