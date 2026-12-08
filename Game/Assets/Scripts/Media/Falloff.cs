using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// How music (radios, the TV) gets quieter with distance. It sits at a fair level up close (it doesn't blare at
    /// arm's length) and carries across a room and down a hall, fading gently (roughly how sound thins out in a real
    /// house) rather than dropping away in a few steps. Walls and floors are still handled separately by Muffle.
    /// Full level within 1.5 m, about 60% at 5 m, 40% at 10 m, a quarter at 20 m, then gone by 32 m.
    /// </summary>
    public static class Falloff
    {
        public const float Reach = 32f;
        static AnimationCurve _curve;

        public static float GainAt(float d)
        {
            if (d <= 1.5f) return 1f;
            float g = 1f / (1f + 0.17f * (d - 1.5f));
            float edge = Mathf.InverseLerp(Reach, 24f, d);      // the last few metres ease out to silence
            return g * Mathf.SmoothStep(0f, 1f, edge);
        }

        public static void Music(AudioSource s)
        {
            if (_curve == null)
            {
                _curve = new AnimationCurve();
                for (int i = 0; i <= 40; i++)
                {
                    float x = i / 40f;
                    _curve.AddKey(new Keyframe(x, GainAt(x * Reach)));
                }
                for (int i = 0; i < _curve.length; i++) _curve.SmoothTangents(i, 0f);
            }
            s.rolloffMode = AudioRolloffMode.Custom;
            s.maxDistance = Reach;
            s.minDistance = 1.5f;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _curve);
        }
    }
}
