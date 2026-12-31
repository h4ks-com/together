using System;

namespace Together.Ships
{
    /// <summary>What the wind does to a ship: every sail pushes square to its own cloth, by how the air meets it, and the hull goes easily ahead and hardly sideways. From
    /// that alone comes all of sailing: none straight into the wind, fastest with it on the quarter, leeway, a sail taken aback, falling off when in irons. Ship's axes:
    /// x to starboard, z ahead; degrees; + turns to starboard. (No engine types in here, so it can be tried by itself: Art/ships/sailtry.)</summary>
    public sealed class SailModel
    {
        public sealed class Sheet { public int mast; public bool fore; public float area, lever, set, whole = 1, brace, back; }      // (area: its share of all she carries; lever: how far before the middle, -1..1; back: how full it stands, -1 aback..1)
        public Sheet[] sheets = new Sheet[0];
        public float vF, vL, turn, rudder, lean;      // (ahead and sideways m/s, degrees a second, -1..1, degrees the wind leans her: + to starboard)
        public float push = 0.45f, drag1 = 0.009f, drag2 = 0.0045f, turnMost = 7f, turnLag = 3.2f, stiff = 7f;
        public float drive, side, aloft;      // (as last worked out; aloft: the air over the deck, m/s)
        const float Rad = MathF.PI / 180f;

        public static SailModel For(float length) { float small = Math.Clamp((50f - length) / 20f, -0.3f, 1.6f); return new SailModel { push = 0.52f + 0.14f * small, drag1 = 0.008f + 0.002f * small, drag2 = 0.0060f - 0.0002f * small, turnMost = 7f + 2.5f * small, turnLag = 3.2f - 0.8f * small, stiff = 7f + 1f * small }; }

        /// <summary>How hard the air pushes a sail it meets at this angle to its cloth (degrees): nothing while it only flaps along it.</summary>
        static float Push(float angle, bool fore) { float from = fore ? 1f : 2f, full = fore ? 9f : 11f; if (angle <= from) return 0; float k = Math.Min(1, (angle - from) / (full - from)); k = k * k * (3 - 2 * k); return angle < 45 ? 1.25f * k : 1.25f - 0.13f * (angle - 45) / 45f; }
        /// <summary>The way the canvas itself stands: its sheets haul a square sail further round than its yard goes (that is what lets her sail to windward at all).</summary>
        static float Cloth(float brace, bool fore) => fore ? brace : brace * 1.3f;
        static float Angle(float ax, float az, float brace, out float sign) { float a = MathF.Sqrt(ax * ax + az * az); if (a < 0.05f) { sign = 1; return 0; } float c = (ax * MathF.Sin(brace * Rad) + az * MathF.Cos(brace * Rad)) / a; sign = c < 0 ? -1 : 1; return MathF.Asin(Math.Min(1, MathF.Abs(c))) / Rad; }
        public static float Most(bool fore) => fore ? 82f : 58f;

        /// <summary>The best way to turn this sail for the air that meets it.</summary>
        public static float Best(float ax, float az, bool fore)
        {
            float to = ax >= 0 ? 1 : -1, best = to * Most(fore), most = -9; for (float b = fore ? 8 : 0; b <= Most(fore); b += 5) { float an = Angle(ax, az, Cloth(b * to, fore), out float s), d = s * Push(an, fore) * MathF.Cos(Cloth(b, fore) * Rad); if (d > most + 0.004f) { most = d; best = b * to; } } return best;
        }

        /// <summary>A fore-and-aft sail comes over to its other side by the middle line of the ship, not square across her.</summary>
        public static float Swing(float b, float to, float by) { if (b * to < 0 && MathF.Abs(b) > 30) { float a = MathF.Abs(b) + by, s = b < 0 ? -1 : 1; return a >= 90 ? -s * (180 - a) : s * a; } return MathF.Abs(to - b) <= by ? to : b + (to > b ? by : -by); }

        /// <summary>Only what is seen of it, for a ship that another game moves: how full every sail stands.</summary>
        public void Seen(float dt, float wx, float wz, System.Collections.Generic.List<Ship.Rigged> rigs)
        {
            float ax = wx - vL, az = wz - vF; aloft = MathF.Sqrt(ax * ax + az * az); foreach (var s in sheets) { var r = rigs[s.mast]; s.set = r.set; s.brace = s.fore ? Swing(s.brace, Best(ax, az, true), 20 * dt) : r.brace; float an = Angle(ax, az, Cloth(s.brace, s.fore), out float sign); s.back += (sign * Push(an, s.fore) / 1.25f - s.back) * (1 - MathF.Exp(-1.4f * dt)); }
        }

        /// <summary>One step. wx, wz: the wind over the sea in the ship's own axes. slowed: 0..1 off her speed; still: she has no way through the water of her own (aground, held).</summary>
        public void Step(float dt, float wx, float wz, float slowed = 0)
        {
            float ax = wx - vL, az = wz - vF, a = MathF.Sqrt(ax * ax + az * az); aloft = a; float q = Math.Min(1.9f, a * a / 81f), fx = 0, fz = 0, m = 0;
            foreach (var s in sheets)
            {
                float cloth = Cloth(s.brace, s.fore), an = Angle(ax, az, cloth, out float sign), f = Push(an, s.fore), want = sign * f / 1.25f; s.back += (want - s.back) * (1 - MathF.Exp(-1.4f * dt)); if (s.set < 0.01f || s.whole < 0.01f) continue;
                f *= sign * q * s.area * s.set * s.whole; float x = f * MathF.Sin(cloth * Rad), z = f * MathF.Cos(cloth * Rad); fx += x; fz += z; m += x * s.lever;
            }
            if (a > 0.1f) { fx += 0.07f * q * ax / a; fz += 0.05f * q * az / a; }      // (what the hull and the masts themselves catch)
            drive = fz; side = fx; float hold = 1 - 0.7f * slowed;
            vF += (fz * push * hold - vF * (drag1 + drag2 * MathF.Abs(vF) * (vF < 0 ? 5f : 1f)) * (1 + 1.5f * slowed) - vF * MathF.Abs(turn) * 0.0011f) * dt; vL += (fx * push * hold - vL * (0.25f + 0.8f * MathF.Abs(vL))) * dt;
            if (vF < 0) vF = 0;      // (she never sails backwards: in the eye of the wind she stands still, and the wheel turns her out of it)
            float way = MathF.Max(0.34f, vF / (MathF.Abs(vF) + 2.2f)), slow = 1 - Math.Clamp((MathF.Abs(vF) - 1f) / 2f, 0, 1);      // (the rudder bites by her way; with hardly any, the sails turn her)
            turn += (rudder * turnMost * way * 1.3f + m * 7f * slow - turn) * Math.Min(1, dt / turnLag);
            float over = Math.Clamp(fx * stiff, -9.5f, 9.5f); lean += (over - lean) * (1 - MathF.Exp(-0.45f * dt));
        }
    }
}
