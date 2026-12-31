using System;

namespace Together.Ships
{
    /// <summary>How she flies on Fairy Dust: the plane wings' own rules (FirstPersonController.Plane.cs) at a ship's size. Speed carries her, going up costs it and coming down gives
    /// it back, the bend follows from the bank. (No engine types in here, so it can be tried by itself: Art/ships/sailtry.)</summary>
    public sealed class FlyModel
    {
        /// <summary>m/s: below this the air doesn't carry her; what she holds level on Forward; and on Run. (The plane wings: 7, 14, 22.) A canister's seconds in the air.</summary>
        public const float Stall = 9f, Easy = 17f, Most = 26f, Drag = 0.0075f, EasyPower = Easy * Easy / (Most * Most), Each = 300f, Bend = 60f;
        const float Rad = MathF.PI / 180f, G = 9.81f;
        public float v, bank, angle, climb, throttle, turn; public bool slack;

        /// <summary>The run over the water: what the dust adds to her speed (m/s each second), and when she lifts.</summary>
        public static float Run(float v) => v < Stall * 1.35f ? 1.35f : 0.3f;
        public const float Off = Stall * 1.18f;
        public void Lift(float speed, float lean) { v = speed; bank = lean; angle = 2; climb = 0.4f; throttle = 1; slack = false; }

        /// <summary>Uses up dust; gives back how many canisters are left, and in left what the first of them still holds.</summary>
        public static int Burn(ref float left, int count, float seconds) { left -= seconds; while (left <= 0 && count > 0) { count--; left = count > 0 ? left + Each : 0; } return count; }

        /// <summary>One step. thr 0..1; wantBank, wantUp in degrees; high: meters over the sea; floor: how high she has to be here (0 over open water).</summary>
        public void Step(float dt, float thr, bool brake, float wantBank, float wantUp, float high, float floor)
        {
            throttle += Math.Clamp(thr - throttle, -0.8f * dt, 0.8f * dt); if (!slack && v < Stall) slack = true; else if (slack && v > Stall * 1.2f) slack = false;
            // with no dust pushing she trims herself into a glide; with it she goes up only as steeply as her speed bears
            if (throttle < 0.05f) { if (wantUp < 8 && wantUp > -7) wantUp = -7 + (wantUp + 7) * Math.Clamp((v / Stall - 1.2f) / 0.4f, 0, 1); } else if (wantUp > 1.5f) wantUp = Math.Min(wantUp, Math.Max(1.5f, (v - Stall * 1.05f) * 3f)); if (slack) wantUp = -9;
            float most = MathF.Atan(v * v / (Bend * G)) / Rad; wantBank = Math.Clamp(wantBank, -most, most);      // (fifty meters of ship don't turn on the spot)
            bank += Math.Clamp((wantBank - bank) * 1.1f, -15, 15) * dt; angle += Math.Clamp((wantUp - angle) * 1.1f, -9, slack ? 2 : 8) * dt; float s = MathF.Sin(angle * Rad), hill = s;
            if (s < 0 && climb > v * s) hill = Math.Min(0, climb / Math.Max(v, 1));      // (held up, she gets no speed out of falling)
            v = Math.Max(3.5f, v + (throttle * Drag * Most * Most - Drag * v * v * (brake ? 4 : 1) - G * hill) * dt); turn = G * MathF.Tan(bank * Rad) / Math.Max(v, 6) / Rad;
            float up = v * s; if (slack) up = Math.Min(up, -1.4f); up = Math.Max(up, -7);
            if (floor > 0) { float under = floor - high; if (under > -25) up = Math.Max(up, under > 0 ? Math.Min(under * 0.5f + 1, 14) : under * 0.12f); } else if (high < 24) up = Math.Max(up, -(0.6f + high * 0.25f));      // (over land she is held up; near the water she comes down softly)
            climb += (up - climb) * (1 - MathF.Exp(-1.6f * dt));
        }
    }

    /// <summary>How a small craft goes: gas or pedals against the water, a rudder that needs way, and no bend tighter than the hull bears.</summary>
    public static class CraftModel
    {
        public static void Step(float dt, ref float v, ref float turn, float ahead, float side, float top, float gain, float turnMost, float grip)
        {
            float to = ahead * top, a = MathF.Abs(v), slow = 0.35f + 0.16f * a;
            if (ahead == 0) v -= Math.Clamp(v, -slow * dt, slow * dt); else if (to * v < 0) v += Math.Sign(to) * gain * 1.6f * dt; else if (a > MathF.Abs(to)) v -= Math.Sign(v) * Math.Min(slow * dt, a - MathF.Abs(to)); else { float k = v / to; v += Math.Sign(to) * gain * (1.02f - k * k) * dt; }
            float bite = Math.Clamp(a / 2.2f + (ahead != 0 ? 0.35f : 0.12f), 0, 1), want = side * turnMost * bite / (1 + a * 0.05f), most = grip / Math.Max(a, 0.1f) * 180f / MathF.PI; want = Math.Clamp(want, -most, most) * (v < -0.1f ? -1 : 1); float by = (side != 0 ? 90 : 60) * dt; turn += Math.Clamp(want - turn, -by, by);
        }
    }
}
