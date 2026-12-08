using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// Brings speech up to a steady, full level, about as loud as the music and videos in the game, whatever the
    /// microphone or voice it came from. It works out the speaking level 20 ms at a time and turns it up (or down)
    /// smoothly toward a target; quiet stretches between words keep the gain they had (so room noise isn't pumped
    /// up), and a soft limiter rounds off peaks so a shout doesn't crackle. (An AudioSource can't go above 100%, so
    /// without this a quiet microphone stays quiet however far the VOICES slider is turned up.)
    /// </summary>
    public class Leveller
    {
        const float Target = 0.2f;        // speaking level (RMS) to aim for: about -14 dB, music loudness
        const float MaxGain = 12f, MinGain = 0.5f;
        float _gain = 3f;
        public float Gain => _gain;

        /// <summary>Levels a run of samples in place (call with consecutive chunks of one voice).</summary>
        public void Process(float[] s, int start = 0, int count = -1)
        {
            if (count < 0) count = s.Length - start;
            const int Block = 320;
            for (int b = start; b < start + count; b += Block)
            {
                int n = Mathf.Min(Block, start + count - b);
                float sum = 0;
                for (int i = 0; i < n; i++) sum += s[b + i] * s[b + i];
                float rms = Mathf.Sqrt(sum / Mathf.Max(1, n));
                if (rms > 0.006f)      // someone speaking: steer toward the target (quicker down than up)
                {
                    float want = Mathf.Clamp(Target / rms, MinGain, MaxGain);
                    float rate = want < _gain ? 0.35f : 0.08f;
                    _gain = Mathf.Exp(Mathf.Lerp(Mathf.Log(_gain), Mathf.Log(want), rate));
                }
                for (int i = 0; i < n; i++) s[b + i] = Soft(s[b + i] * _gain);
            }
        }

        /// <summary>Leaves quiet sound alone and rounds loud peaks smoothly toward ±1.</summary>
        static float Soft(float x)
        {
            float a = Mathf.Abs(x);
            if (a <= 0.6f) return x;
            float over = a - 0.6f;
            return Mathf.Sign(x) * (0.6f + 0.4f * (over / (over + 0.4f)));
        }

        /// <summary>A whole clip at once (a voice note, my own typed words read out).</summary>
        public static float[] Whole(float[] samples)
        {
            var copy = (float[])samples.Clone();
            var l = new Leveller();
            // settle the gain on the clip's own speaking level first, so its start isn't quieter than the rest
            float sum = 0; int voiced = 0;
            for (int b = 0; b + 320 <= copy.Length; b += 320)
            {
                float s2 = 0;
                for (int i = 0; i < 320; i++) s2 += copy[b + i] * copy[b + i];
                float rms = Mathf.Sqrt(s2 / 320f);
                if (rms > 0.006f) { sum += rms; voiced++; }
            }
            if (voiced > 0) l._gain = Mathf.Clamp(Target / (sum / voiced), MinGain, MaxGain);
            l.Process(copy);
            return copy;
        }
    }
}
