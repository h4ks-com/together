using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The way to the Deep's Door, the one Seat that is under the ground: behind the great pendulum of Tockhollow station a
    /// narrow passage, two flights of stairs down under the tracks, the old tunnel that was dug before the line was, and at
    /// its broken end the hall of rock. All of it in the station's own frame (along the platform, to the left, up from the
    /// rails), with the numbers its models were made by (Art/world/towns/deep_door.py). It counts as part of the station:
    /// whoever asks Deep whether a spot is under the ground, or for the way there on foot, is answered from here as well.
    /// </summary>
    public static class DeepDoor
    {
        public const string Way = "deep_door_way", Hall = "seat_deep";
        /// <summary>The lamps of the old tunnel: how far under the bulb their light comes from (or it would all be on the bricks right over it), and how bright.</summary>
        public const float LampLow = 1.5f, LampLight = 7f;
        public const float Floor = -8.05f, Far = 112f; const float X0 = -24.58f, XA = -28f, XB = -35.2f, XC = -36.8f, XD = -44.6f, XE = -46.5f, R = 24f, Straight = 2.5f, Bend = 70f * Mathf.Deg2Rad, Long = Straight + R * Bend;

        /// <summary>Its station, when this build has the models of it; else null. (Asked for once the models are known: DeepRoad.Build.)</summary>
        public static Deep.Station At { get; private set; }
        public static void Begin() { At = Standing.Has(Way) && Standing.Has(Hall) ? Deep.Of("tockhollow") : null; _way = null; }

        // ------------------------------------------------------------------ its shape

        /// <summary>The middle of the passage, which starts beside the pendulum and swings over to the middle of the platform.</summary>
        static float Middle(float x) => Mathf.Lerp(-0.72f, 0, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(25.4f, 31.5f, -x)));
        /// <summary>The line over the edges of its steps.</summary>
        static float Nose(float x) => x >= XA ? Deep.Platform : x >= XB ? Deep.Platform - 0.6f * (XA - x) : x >= XC ? Deep.Platform - 0.6f * (XA - XB) : x >= XD ? Deep.Platform - 0.6f * (XA - XB) - 0.6f * (XC - x) : Floor;
        /// <summary>A place in the old tunnel: how far along it, how far to the right, how high over its floor.</summary>
        static Vector3 Tube(float s, float x, float up = 0) { if (s <= Straight) return new Vector3(XE - s, x, Floor + up); float a = Mathf.PI + (s - Straight) / R, q = R + x; return new Vector3(XE - Straight + Mathf.Sin(a) * q, -R - Mathf.Cos(a) * q, Floor + up); }
        static readonly Vector2 Ahead = new Vector2(-Mathf.Cos(Bend), -Mathf.Sin(Bend)), Right = new Vector2(-Mathf.Sin(Bend), Mathf.Cos(Bend));
        static Vector2 Seat { get { var e = Tube(Long, 0); return new Vector2(e.x, e.y) + Ahead * 22f; } }
        /// <summary>A place in the hall, in the Seat's own measure (to the right, on into it, up).</summary>
        static Vector3 InHall(float u, float v, float up = 0) { var p = Seat + Right * u + Ahead * v; return new Vector3(p.x, p.y, Floor + up); }
        /// <summary>Where the Seat stands and which way its front looks, in the world (what places.json has to say as well).</summary>
        public static (Vector3 at, float yaw) Place(Deep.Station s) { var p = InHall(0, 0); var d = s.x * -Ahead.x + s.y * -Ahead.y; return (s.W(p.x, p.y, p.z), Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360)); }

        /// <summary>Is a spot of the station's frame in any of it?</summary>
        public static bool In(Vector3 l)
        {
            if (l.x > XE + 0.02f) return l.x < X0 + 0.1f && Mathf.Abs(l.y - Middle(l.x)) < 0.95f && l.z > Nose(l.x) - 0.5f && l.z < Nose(l.x) + 2.5f;
            float s, x; if (l.x > XE - Straight && l.y > -5f) { s = XE - l.x; x = l.y; } else { float qx = l.x - XE + Straight, qy = l.y + R, a = Mathf.Atan2(qx, -qy); if (a < 0) a += Mathf.PI * 2; s = Straight + (a - Mathf.PI) * R; x = Mathf.Sqrt(qx * qx + qy * qy) - R; }
            if (s > -0.1f && s < Long + 0.2f && Mathf.Abs(x) < 4.3f) return l.z > Floor - 0.5f && l.z < Floor + 5.8f;
            var d = new Vector2(l.x, l.y) - Seat; float u = Vector2.Dot(d, Right), v = Vector2.Dot(d, Ahead) ; if (v < -7f) return v > -22.3f && Mathf.Abs(u) < 4.3f && l.z > Floor - 0.5f && l.z < Floor + 5.8f; return u * u / (13.6f * 13.6f) + (v - 1) * (v - 1) / (12.3f * 12.3f) < 1 && l.z > Floor - 0.6f && l.z < Floor + 13.5f;
        }
        /// <summary>Is a place of the world in it?</summary>
        public static bool Holds(Vector3 p) => At != null && new Vector2(p.x - At.at.x, p.z - At.at.z).sqrMagnitude < Far * Far && In(At.L(p));

        /// <summary>What it is called on the map; and a place by its name, as deep as it lies (a map only knows where, not how deep).</summary>
        public const string Name = "the Deep's Door";
        public static Vector3 Called(string name, Vector3 spot) => At != null && string.Equals(name, Name, System.StringComparison.OrdinalIgnoreCase) ? Place(At).at : spot;
        /// <summary>Where to head for a place in here: down the station's stairs from outside, to the door behind the pendulum from its platform, else straight there.</summary>
        public static Vector3 Toward(Vector3 to, Vector3 me) => !Holds(to) || Holds(me) ? to : Deep.StationAt(me + Vector3.up * 0.5f) == At ? At.W(Walk[1].x, Walk[1].y, Walk[1].z) : At.Front;

        // ------------------------------------------------------------------ on foot

        static List<Vector3> _way;
        /// <summary>The way there on foot in the station's frame, from the platform's end to before the Seat's shelf.</summary>
        public static List<Vector3> Walk
        {
            get
            {
                if (_way != null) return _way; var l = new List<Vector3> { new Vector3(-22.3f, -0.78f, Deep.Platform) }; foreach (float x in new[] { -24.7f, -26.4f, XA, -29.6f, -31.4f, XB, XC, XD, -45.8f }) l.Add(new Vector3(x, Middle(x), Nose(x)));
                foreach (var (s, x) in new[] { (1.0f, 0.4f), (4f, 0.9f), (9f, 0.9f), (14f, 0.9f), (19f, 0.9f), (24f, 0.9f), (29f, 0.9f) }) l.Add(Tube(s, x)); foreach (var (u, v) in new[] { (0.9f, -19f), (0.7f, -12f), (0.4f, -5f), (0f, 1.9f) }) l.Add(InHall(u, v)); return _way = l;
            }
        }
        // how far along it a spot of the station's frame is (the number of the point before it and a part), or -1: not in it
        static float Along(Vector3 l)
        {
            if (!In(l)) return -1; var w = Walk; float best = 1e9f, at = 0; for (int i = 0; i + 1 < w.Count; i++) { Vector3 a = w[i], d = w[i + 1] - a; float t = Mathf.Clamp01(Vector3.Dot(l - a, d) / Mathf.Max(0.01f, d.sqrMagnitude)); float o = (l - a - d * t).sqrMagnitude; if (o < best) { best = o; at = i + t; } } return Mathf.Max(0.01f, at);
        }
        /// <summary>The way on foot between two spots of the station of which one at least is in here; null when neither is.</summary>
        public static List<Vector3> Inside(Deep.Station s, Vector3 a, Vector3 b)
        {
            if (s == null || s != At) return null; float i = Along(s.L(a)), j = Along(s.L(b)); if (i < 0 && j < 0) return null; var w = Walk; Vector3 W(int k) => s.W(w[k].x, w[k].y, w[k].z + 0.02f); var l = new List<Vector3>();
            if (i < 0) { l.AddRange(Deep.Inside(s, a, W(0))); i = 0; } else l.Add(a); float to = Mathf.Max(0, j);
            if (to >= i) for (int k = Mathf.FloorToInt(i) + 1; k < w.Count && k < to; k++) l.Add(W(k)); else for (int k = Mathf.CeilToInt(i) - 1; k >= 0 && (k > to || j < 0); k--) l.Add(W(k));
            if (j >= 0) l.Add(b); else l.AddRange(Deep.Inside(s, W(0), b)); return l;
        }
    }
}
