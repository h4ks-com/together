using Together.Fly;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The wind over the sea, the same in every game in the room (it is worked out from the room's clock): it turns and freshens slowly, is a little different from
    /// one part of the map to another, and is soft in a harbor.</summary>
    public static class ShipWind
    {
        /// <summary>For the tests: this wind everywhere.</summary>
        public static Vector3? Fixed;
        const double Tau = System.Math.PI * 2;
        static float Wave(double t, double period, double phase) => (float)System.Math.Sin((t / period + phase) % 1.0 * Tau);

        /// <summary>Which way it blows and how hard (m/s across the sea).</summary>
        public static Vector3 At(Vector3 p)
        {
            if (Fixed.HasValue) return Fixed.Value * Shelter(p); double t = Craft.Now;
            // (it goes slowly round, back and forth by a good deal in half an hour or so, and by a little in some minutes)
            float a = 55f + 70f * Wave(t, 4100, 0.13) + 38f * Wave(t, 1730, 0.51) + 9f * Wave(t, 410, 0.2) + 24f * Mathf.Sin(p.x * 0.00071f + p.z * 0.00043f + 1.3f) + 16f * Mathf.Sin(p.z * 0.00093f - p.x * 0.00037f);
            float s = 9f + 2.3f * Wave(t, 2300, 0.77) + 1.2f * Wave(t, 660, 0.35) + 0.5f * Wave(t, 97, 0) + 1.1f * Mathf.Sin(p.x * 0.00057f - p.z * 0.00081f + 0.6f);
            return Quaternion.Euler(0, a, 0) * Vector3.forward * (Mathf.Clamp(s, 4.5f, 13.5f) * Shelter(p));
        }
        static float Shelter(Vector3 p)
        {
            float k = 1; foreach (var h in ShipHarbor.All) { var at = h.At; float dx = at.x - p.x, dz = at.z - p.z, r = h.Round; float d2 = dx * dx + dz * dz; if (d2 > (r + 160) * (r + 160)) continue; k = Mathf.Min(k, Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0, 1, (Mathf.Sqrt(d2) - r) / 160f))); } return k;
        }
        /// <summary>In sailors' words.</summary>
        public static string Said(float mps) => mps < 5.5f ? "a light breeze" : mps < 8f ? "a gentle breeze" : mps < 10.5f ? "a fresh breeze" : "a strong breeze";
    }
}
