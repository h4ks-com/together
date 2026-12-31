using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The air that carries: streams from the Landing round the homes, on to the far ones, down to the mountain, and on Wanderday the great
    /// wind up from the mountain's top; the air in the Hall, that goes up along the glass and down in the middle; and the air under the town,
    /// that brings back whoever falls. Where the streams run and where one can step out comes with the town (town.json). Being carried itself
    /// is FirstPersonController.Carried.
    /// </summary>
    public sealed partial class SkyTown
    {
        /// <summary>Where one can step out of a stream: its ledge, and how many meters along the stream that is.</summary>
        public sealed class Stop { public string name; public Vector3 at; public float along, yaw; }
        /// <summary>One stream: its line in the town's own measures, a point about every two meters.</summary>
        public sealed class Stream { public string name; public Vector3[] at; public float[] far; public float r, speed, length; public bool socks; public Makers.Maker day; public readonly List<Stop> stops = new List<Stop>(); public Way way; public bool Blows => !socks && (day == null || Makers.Today == day); }

        /// <summary>A line somebody is carried along, in the world's measures.</summary>
        public sealed class Way
        {
            public Stream stream; public Vector3[] at; public float[] far; public float length, speed, r = 1.5f; public string to;
            public Way(IList<Vector3> points, float speed, string to)
            {
                at = points.ToArray(); this.speed = speed; this.to = to; far = new float[at.Length]; for (int i = 1; i < at.Length; i++) far[i] = far[i - 1] + (at[i] - at[i - 1]).magnitude; length = far[far.Length - 1];
            }
            Vector3 Point(float m)
            {
                if (m <= 0) return at[0]; if (m >= length) return at[at.Length - 1]; int a = 0, b = far.Length - 1; while (b - a > 1) { int c = (a + b) / 2; if (far[c] <= m) a = c; else b = c; }
                float t = (m - far[a]) / Mathf.Max(1e-4f, far[a + 1] - far[a]); Vector3 p1 = at[a], p2 = at[a + 1], p0 = a > 0 ? at[a - 1] : p1 * 2 - p2, p3 = a + 2 < at.Length ? at[a + 2] : p2 * 2 - p1; return 0.5f * (p1 * 2 + (p2 - p0) * t + (p0 * 2 - p1 * 5 + p2 * 4 - p3) * (t * t) + (p1 * 3 - p0 - p2 * 3 + p3) * (t * t * t));
            }
            /// <summary>Where one is after so many meters: the line, its corners taken wide.</summary>
            public Vector3 At(float m) { float w = Mathf.Min(3.2f, Mathf.Min(m, length - m) * 0.9f); return w < 0.05f ? Point(m) : (Point(m - w) + Point(m) * 2 + Point(m + w)) / 4f; }
            public Vector3 Along(float m) { var d = At(Mathf.Min(length, m + 0.6f)) - At(Mathf.Max(0, m - 0.6f)); return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up; }
            /// <summary>The next place to step out, from here on.</summary>
            public Stop Next(float m) => stream?.stops.Where(s => s.along > m - 1f).OrderBy(s => s.along).FirstOrDefault();
        }

        readonly List<Stream> _streams = new List<Stream>();      // (empty: not read yet, or no such town)
        static readonly List<Stream> None = new List<Stream>();
        public static IReadOnlyList<Stream> Streams => _one != null ? _one._streams : None;
        /// <summary>The wind up from the mountain blows today.</summary>
        public static bool WindDay => BigLand.There && Makers.Today == Makers.Wanderer;

        // ---- the Hall: a spindle of glass; how wide it is at forty heights, a floor in its middle, a ring of open air round that
        public static Vector3 HallAt { get; private set; } static float _hallHigh, _hallFloor, _hallDisc; static float[] _hallR;
        public static Vector3 LandingAt { get; private set; }

        void ReadStreams()
        {
            foreach (var j in _told["streams"])
            {
                var s = new Stream { name = (string)j["name"], r = (float)j["r"], speed = (float)j["speed"], at = j["pts"].Select(V).ToArray(), socks = (string)j["only"] == "socks", day = j["day"] != null ? Makers.All.FirstOrDefault(m => m.day == (string)j["day"]) : null }; s.far = new float[s.at.Length]; for (int i = 1; i < s.at.Length; i++) s.far[i] = s.far[i - 1] + (s.at[i] - s.at[i - 1]).magnitude; s.length = s.far[s.far.Length - 1];
                if (j["stops"] != null) foreach (var q in j["stops"]) s.stops.Add(new Stop { name = (string)q["name"], at = At + V(q["at"]), along = s.far[Mathf.Clamp(Mathf.RoundToInt((float)q["t"] * (s.at.Length - 1)), 0, s.at.Length - 1)], yaw = q["yaw"] != null ? (float)q["yaw"] : 0 });
                if (s.stops.Count > 0 && s.stops[s.stops.Count - 1].name == "the summit") Set(s);
                s.way = new Way(s.at.Select(p => p + At).ToArray(), s.speed, s.stops.Count > 0 ? s.stops[s.stops.Count - 1].name : "") { stream = s, r = s.r }; _streams.Add(s);
            }
            var h = _told["hall"]; HallAt = At + V(h["at"]); _hallHigh = (float)h["high"]; _hallFloor = At.y + (float)h["floor"]; _hallDisc = (float)h["disc"]; _hallR = h["r"].Select(q => (float)q).ToArray(); LandingAt = At + V(_told["landing"]["at"]);
        }

        /// <summary>The stream that comes down on the mountain ends where one can stand: the most level spot by its top, far enough from the place
        /// where the wind goes up on its day not to be taken along again at once.</summary>
        static void Set(Stream s)
        {
            var top = At + V(_told["summit"]); float best = 1e9f; Vector3 to = s.stops[s.stops.Count - 1].at; float H(float x, float z) => BigLand.At(x, z);
            for (int i = 0; i < 32; i++) foreach (float far in new[] { 5.6f, 7f, 9f, 11.5f, 14f }) { float a = i * Mathf.PI / 16, x = top.x + Mathf.Cos(a) * far, z = top.z + Mathf.Sin(a) * far, h = H(x, z), slope = 0; for (int k = 0; k < 8; k++) foreach (float w in new[] { 0.7f, 1.5f }) slope = Mathf.Max(slope, Mathf.Abs(H(x + Mathf.Cos(k * 0.785f) * w, z + Mathf.Sin(k * 0.785f) * w) - h) / w); float bad = slope + far * 0.015f; if (bad < best) { best = bad; to = new Vector3(x, h + 0.05f, z); } }
            var by = to - At - s.at[s.at.Length - 1]; float all = s.far[s.far.Length - 1]; for (int i = 0; i < s.at.Length; i++) s.at[i] += by * Mathf.SmoothStep(0, 1, (s.far[i] - (all - 260f)) / 220f); s.stops[s.stops.Count - 1].at = to; Debug.Log($"[SkyTown] the way down ends {Vector3.Distance(to, top):0.0} m from the top, on ground that rises {Mathf.Atan(best) * Mathf.Rad2Deg:0} degrees at most");
        }
        /// <summary>The stream whose beginning is right here, if one blows.</summary>
        public static Stream Begins(Vector3 feet, float size)
        {
            if (!Up) return null; foreach (var s in _one._streams) { if (!s.Blows) continue; var d = feet + Vector3.up * size - (s.way.at[0] + Vector3.up * 0.8f); if (Mathf.Abs(d.y) < 2.6f && d.x * d.x + d.z * d.z < s.r * s.r * 0.7f) return s; } return null;
        }

        /// <summary>In the glass of the Hall: how far from its middle line, how much room there is out to the glass, how high up it (0 to 1). False: not in it.</summary>
        public static bool InHall(Vector3 p, out Vector3 from, out float room, out float high)
        {
            from = p - HallAt; from.y = 0; room = high = 0; if (!Up || _hallR == null) return false; high = (p.y - HallAt.y) / _hallHigh; if (high < 0.06f || high > 0.94f) return false; float q = high * (_hallR.Length - 1); int i = Mathf.Min((int)q, _hallR.Length - 2); room = Mathf.Lerp(_hallR[i], _hallR[i + 1], q - i) - from.magnitude; return room > 0;
        }
        public static float HallFloor => _hallFloor;
        public static float HallDisc => _hallDisc;
        /// <summary>How fast the Hall's air goes at so many meters from its middle: up along the glass, down in the middle; still under the roof.</summary>
        public static float HallAir(float out_, float high) => out_ > _hallDisc * 0.72f ? 3.2f * Mathf.Clamp01((0.86f - high) / 0.06f) : -2.4f;

        /// <summary>Somebody falls through the clear air of the hollow, or already in the white under it, with nothing of the town below: the air has them.</summary>
        public static bool Falls(Vector3 p, float down)
        {
            if (!Up || down < 6.5f) return false; var q = p - At; if (q.y < -330f || q.y > 70f || new Vector2(q.x, q.z + 20f).sqrMagnitude > 260f * 260f) return false; if (q.y < -66f) return true;
            return down > 11f && !Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 46f, ~0, QueryTriggerInteraction.Ignore);
        }
        /// <summary>The way back for somebody who falls: slower and slower into the white, round the outside in it, and up over the Landing's rim.</summary>
        public static Way Catch(Vector3 p, Vector3 v)
        {
            var q = p - At; var l = LandingAt - At; float low = Mathf.Min(q.y - Mathf.Clamp(-v.y, 5f, 30f) * 0.7f, -74f); var flat = new Vector3(v.x, 0, v.z); var side = new Vector3(q.x - l.x, 0, q.z - l.z); if (side.sqrMagnitude < 1) side = Vector3.back;
            var knots = new List<Vector3> { q, new Vector3(q.x + flat.x * 0.7f, Mathf.Lerp(q.y, low, 0.65f), q.z + flat.z * 0.7f), new Vector3(Mathf.Lerp(q.x, l.x, 0.35f), low, Mathf.Lerp(q.z, l.z - 24f, 0.35f)), new Vector3(Mathf.Lerp(q.x, l.x, 0.85f), low + 12f, Mathf.Lerp(q.z, l.z - 26f, 0.85f)), new Vector3(l.x, -30f, l.z - 27f), new Vector3(l.x, l.y - 6f, l.z - 24f), new Vector3(l.x, l.y + 6.5f, l.z - 15f), new Vector3(l.x, l.y + 4.2f, l.z - 4f), new Vector3(l.x, l.y + 0.1f, l.z) };
            return new Way(Curve(knots).Select(c => c + At).ToArray(), 21f, "the Landing");
        }
        /// <summary>Out of a stream onto a ledge: on a little the way one was going, and down onto it from just above.</summary>
        public static Way Out(Vector3 p, Vector3 v, Stop s) { var over = s.at + Vector3.up * 1.6f; float d = Vector3.Distance(p, over); return new Way(Curve(new List<Vector3> { p, p + v.normalized * Mathf.Min(3.5f, d * 0.35f), Vector3.Lerp(p, over, 0.72f) + Vector3.up * 0.5f, over, s.at + Vector3.up * 0.06f }), 7f, s.name); }

        /// <summary>Points about a meter apart on a smooth line through these.</summary>
        static List<Vector3> Curve(List<Vector3> k)
        {
            var o = new List<Vector3>(); for (int i = 0; i + 1 < k.Count; i++) { Vector3 p1 = k[i], p2 = k[i + 1], p0 = i > 0 ? k[i - 1] : p1 * 2 - p2, p3 = i + 2 < k.Count ? k[i + 2] : p2 * 2 - p1; int n = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude)); for (int j = 0; j < n; j++) { float t = j / (float)n; o.Add(0.5f * (p1 * 2 + (p2 - p0) * t + (p0 * 2 - p1 * 5 + p2 * 4 - p3) * (t * t) + (p1 * 3 - p0 - p2 * 3 + p3) * (t * t * t))); } } o.Add(k[k.Count - 1]); return o;
        }
    }
}
