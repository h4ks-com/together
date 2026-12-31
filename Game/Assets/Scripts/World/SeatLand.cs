using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What the Makers' Seats are to the land they stand in. Two of them are holes in the ground with their model in it: the
    /// hollow of Rain's Bowl (walls, bed, steps and brooks are the model's; its pool is one of the land's lakes) and the floor
    /// of the Lamp's Dial. Where nothing grows because the Seat stands there, how deep its floor lies, and where one stands
    /// in front of its shelf. All of it in the Seat's own measure: u to the right of whoever comes to it, v straight on, z up
    /// from its place (Art/world/towns/seats_out.py has the same). Only where there is a model of it in this build.
    /// </summary>
    public static class SeatLand
    {
        // (Rain's: the jungle floor, the water and the pool's bed, from the pool's own nought)
        const float Rim = 9.48f, Bed = -1.92f, Pit = 13.6f, Dial = 11.15f; static Vector3 _rain; static float _cos = 1, _sin; static bool _hollow, _asked;

        public static string Model(string maker) => "seat_" + maker;
        static Shrines.Shrine Of(string maker) => Shrines.All.Find(s => s.seat && s.maker.id == maker);

        /// <summary>From the Seat's own measure to the world.</summary>
        public static Vector3 Out(Shrines.Shrine s, float u, float v, float z) => s.at + Quaternion.Euler(0, s.yaw, 0) * new Vector3(-u, z, -v);
        /// <summary>And back.</summary>
        public static Vector2 In(Shrines.Shrine s, float x, float z) { float a = (s.yaw + 180) * Mathf.Deg2Rad, dx = x - s.at.x, dz = z - s.at.z, c = Mathf.Cos(a), n = Mathf.Sin(a); return new Vector2(dx * c - dz * n, dx * n + dz * c); }

        /// <summary>Where one stands to leave something there.</summary>
        public static Vector3 Foot(Shrines.Shrine s) { var f = Feet.TryGetValue(s.maker.id, out var q) ? q : new Vector3(0, -1.2f, 0); return Out(s, f.x, f.y, f.z); }
        static readonly Dictionary<string, Vector3> Feet = new Dictionary<string, Vector3> { ["hoar"] = new Vector3(0, -0.7f, 0), ["lamp"] = new Vector3(0, -1.3f, 0.06f), ["rain"] = new Vector3(0, -2.65f, 0.72f - Rim), ["kiln"] = new Vector3(0, -3.9f, 0), ["tide"] = new Vector3(0, -0.3f, 0), ["root"] = new Vector3(0, 0.1f, 0), ["deep"] = new Vector3(0, 1.9f, 0) };
        /// <summary>Its shelf: middle of its top, how wide, how deep. Near it one can leave something or read; the rest of the Seat is a place, not a thing to use.</summary>
        public static (Vector3 at, float wide, float deep)? Shelf(string maker) => Shelves.TryGetValue(maker, out var q) ? q : ((Vector3, float, float)?)null;
        static readonly Dictionary<string, (Vector3, float, float)> Shelves = new Dictionary<string, (Vector3, float, float)> { ["hoar"] = (new Vector3(0, 0.72f, 1.0f), 4.3f, 1.4f), ["lamp"] = (new Vector3(0, 0.55f, 1.0f), 4.5f, 2.1f), ["rain"] = (new Vector3(0, -1.35f, 1.72f - Rim), 2.8f, 1.25f), ["kiln"] = (new Vector3(0, -2.5f, 0.98f), 4.8f, 1.1f), ["tide"] = (new Vector3(0, 1.6f, 1.0f), 4.5f, 2.0f), ["root"] = (new Vector3(0, 2.0f, 1.25f), 2.4f, 1.8f), ["deep"] = (new Vector3(0, 3.05f, 1.0f), 4.2f, 0.8f) };

        // ------------------------------------------------------------------ holes in the ground

        /// <summary>The holes they stand in (corners in the world's x and z).</summary>
        public static IEnumerable<Vector2[]> GroundHoles()
        {
            if (!BigLand.There) yield break; var rain = Of("rain"); _hollow = rain != null && Standing.Has(Model("rain")); if (rain != null) { _rain = rain.at; float a = (rain.yaw + 180) * Mathf.Deg2Rad; _cos = Mathf.Cos(a); _sin = Mathf.Sin(a); }
            if (_hollow) yield return Ring(rain, 0, Pit, 56); var lamp = Of("lamp"); if (lamp != null && Standing.Has(Model("lamp"))) yield return Ring(lamp, 3.2f, Dial, 48);
        }
        static Vector2[] Ring(Shrines.Shrine s, float v, float r, int n) => Enumerable.Range(0, n).Select(i => { float a = i * Mathf.PI * 2 / n; var p = Out(s, Mathf.Cos(a) * r, v + Mathf.Sin(a) * r, 0); return new Vector2(p.x, p.z); }).ToArray();

        /// <summary>Down in Rain's Bowl: how high its floor is there (the pool's bed, the islet, the stones over the water, the steps along its wall).</summary>
        public static bool Hollow(float x, float z, out float y)
        {
            y = 0; if (!_hollow) return false; float dx = x - _rain.x, dz = z - _rain.z, d2 = dx * dx + dz * dz; if (d2 > 12.9f * 12.9f) return false; float u = dx * _cos - dz * _sin, v = dx * _sin + dz * _cos, r = Mathf.Sqrt(d2), h = Bed + 2.7f * Mathf.Pow(Mathf.Max(0, r / 12.9f - 0.72f), 1.5f);
            float isle = Mathf.Sqrt(u * u + (v + 0.55f) * (v + 0.55f)); if (isle < 4.6f) h = Mathf.Max(h, isle < 2.9f ? 0.72f : Mathf.Lerp(0.72f, Bed, (isle - 2.9f) / 1.7f));
            foreach (var q in Stones) if ((u - q.x) * (u - q.x) + (v - q.y) * (v - q.y) < q.z * q.z * 0.8f) h = Mathf.Max(h, 0.5f);
            if (r > 9.98f && r < 12.12f) { float a = Mathf.Atan2(v, u) * Mathf.Rad2Deg; if (a > StepsLow - 1 && a < StepsHigh + 1) h = Mathf.Max(h, Mathf.Lerp(0.55f, Rim + 0.03f, (a - StepsLow) / (StepsHigh - StepsLow))); else if (a >= StepsHigh + 1 && a < StepsHigh + 14) h = Rim + 0.04f; }
            y = _rain.y + h - Rim; return true;
        }
        static readonly Vector3[] Stones = { new Vector3(2.45f, -9.35f, 1.05f), new Vector3(1.3f, -7.85f, 0.7f), new Vector3(0.3f, -6.5f, 0.72f), new Vector3(-0.2f, -5.15f, 0.7f), new Vector3(-0.05f, -4.12f, 0.62f) }; const float StepsLow = -72, StepsHigh = 30;

        /// <summary>Down in the hollow (not in the air over it).</summary>
        public static bool Under(Vector3 p) => Hollow(p.x, p.z, out _) && p.y < _rain.y - 0.6f;
        /// <summary>The way down for feet: from the open ground at the head of the steps, down along the wall and over the stones to the islet.</summary>
        public static List<Vector3> Down()
        {
            var s = Of("rain"); var l = new List<Vector3>(); Vector3 P(float a, float r, float z) => Out(s, Mathf.Cos(a * Mathf.Deg2Rad) * r, Mathf.Sin(a * Mathf.Deg2Rad) * r, z - Rim);
            l.Add(P(38, 15.6f, Rim)); l.Add(P(35.2f, 11.5f, Rim + 0.04f)); for (int k = 0; k <= 17; k++) { float t = k / 17f; l.Add(P(Mathf.Lerp(StepsHigh, StepsLow, t), 11.0f, Mathf.Lerp(Rim + 0.03f, 0.55f, t))); }
            foreach (var q in Stones) l.Add(Out(s, q.x, q.y, 0.5f - Rim)); l.Add(Foot(s)); return l;
        }
        /// <summary>A way that begins or ends down there; `over` finds the part of it over open ground.</summary>
        public static Vector3[] Between(Vector3 from, Vector3 to, System.Func<Vector3, Vector3, Vector3[]> over, out string why)
        {
            why = null; var way = Down(); int Near(Vector3 p) { int best = 0; for (int i = 1; i < way.Count; i++) if ((way[i] - p).sqrMagnitude < (way[best] - p).sqrMagnitude) best = i; return best; }
            bool a = Under(from), b = Under(to); var l = new List<Vector3>(); if (a) { l.Add(from); int i = Near(from), j = b ? Near(to) : 0; for (int k = i; ; k += j > i ? 1 : -1) { l.Add(way[k]); if (k == j) break; } }
            if (a != b) { var rest = a ? over(way[0], to) : over(from, way[0]); if (rest == null) { why = "you can't see a way to get there"; return null; } l.AddRange(rest); if (b) { int j = Near(to); for (int k = 0; k <= j; k++) l.Add(way[k]); } }
            if (b) l.Add(to); return l.ToArray();
        }

        // ------------------------------------------------------------------ what doesn't grow there

        /// <summary>Is a spot on ground that a Seat stands on? (Boxes and rounds in its own measure: grass and flowers keep out of them. Trees keep 24 m off anyway.)</summary>
        public static bool On(Shrines.Shrine s, float x, float z, float room)
        {
            float dx = x - s.at.x, dz = z - s.at.z; if (dx * dx + dz * dz > 48f * 48f) return false; var p = In(s, x, z); float u = p.x, v = p.y; bool Box(float a, float b, float c, float d) => u > a - room && u < b + room && v > c - room && v < d + room; bool Round(float a, float b, float r) => (u - a) * (u - a) + (v - b) * (v - b) < (r + room) * (r + room);
            switch (s.maker.id)
            {
                case "hoar": return Box(-31, 31, 1, 29) || Box(-28, 28, -14, 1);
                case "lamp": return Round(0, 3.2f, 12.2f);
                case "rain": if (Round(0, 0, 15.8f)) return true; foreach (float a in new[] { 122f, 72f, 166f }) { float c = Mathf.Cos(a * Mathf.Deg2Rad), n = Mathf.Sin(a * Mathf.Deg2Rad), along = u * c + v * n, off = Mathf.Abs(v * c - u * n); if (along > 12 && along < 21.2f + room && off < 2.6f + room) return true; } return false;
                case "kiln": return Box(-14.5f, 14.5f, -8, 7);
                case "tide": return Box(-14.5f, 16, -1.5f, 24);
                case "root": return Round(0, 6, 5.2f) || Round(0, 1.5f, 1.6f);
            }
            return false;
        }
    }
}
