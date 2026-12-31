using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The Deep Road, the underground line, as it was laid out for this land (Art/world/deep.py; Resources/World/rail.json):
    /// where its stations stand, every meter of its tracks, which trains go over them and when. Only the numbers, and
    /// what others ask of them: is this spot under the ground, how level must the ground be here, which way is quickest.
    /// A station has its own frame: along its platform (the stairs are at the far end of that), to the left, and up from
    /// the top of the rails.
    /// </summary>
    public static class Deep
    {
        public const float Platform = 0.95f, Half = 24f, Side = 5.1f, Edge = 3.5f, TubeHalf = 2.2f, Spring = 2.14f, Crown = 4.34f, Bed = -0.26f, CarLong = 14f, Low = 8.6f, Turn = 6.8f;
        public const int Cars = 3;

        public sealed class Station
        {
            public string id, name; public Vector3 at, x, y; public float ground; public int turns, index; public Quaternion rot;
            /// <summary>A station in the open (Valeyard Cross, at the railway's great station): no hall, no stairs; its platforms are outside its two tracks and trains keep left there. level: so far either way from its middle the rails are level; then they go down, `ramp` in one, through a tunnel mouth `mouthA` meters out toward +x (`mouthB` toward -x) and `barrel` meters of built mouth; from `cutA`/`cutB` meters out the bed lies under the ground (a cutting).</summary>
            public bool open; public float level, ramp, barrel, mouthA, cutA, mouthB, cutB;
            /// <summary>How high the rails are, so far along x from an open station's middle.</summary>
            public float Rails(float along) => at.y - ramp * Mathf.Max(0, Mathf.Abs(along) - level); /// <summary>How long the big hand of each clock in its hall is, by the clock's mark.</summary>
            public Dictionary<string, float> clocks = new Dictionary<string, float>();
            /// <summary>How far its rails lie under the ground outside.</summary>
            public float Depth => ground - at.y;
            /// <summary>A place of its own frame (along, to the left, up from the rails) in the world.</summary>
            public Vector3 W(float along, float left, float up) => at + x * along + y * left + Vector3.up * up;
            /// <summary>A place of the world in its frame: x along, y to the left, z up from the rails.</summary>
            public Vector3 L(Vector3 w) { var d = w - at; return new Vector3(d.x * x.x + d.z * x.z, d.x * y.x + d.z * y.z, d.y); }
            /// <summary>Outside, before the two hoods: where to walk to when going down.</summary>
            public Vector3 Front => open ? RailStations.StreetOf(name) : W(31.2f, -1.1f, Depth + 0.03f);
        }
        /// <summary>One way of going round: which stations, over which tracks, how long a train waits, how many go on it, how its clock is set.</summary>
        public sealed class Service { public string id, name; public string[] stops, legs; public float wait; public int trains; public double phase; }

        public static bool There { get; private set; }
        public static Station[] Stations { get; private set; } = new Station[0];
        /// <summary>The stations in the open: trains call there, but nothing that is about halls, stairs or ways down knows of them.</summary>
        public static Station[] OpenStations { get; private set; } = new Station[0];
        public static Service[] Services { get; private set; } = new Service[0];
        /// <summary>Every track, points five meters apart along the top of its rails, the way its trains go.</summary>
        public static readonly Dictionary<string, Vector3[]> Tracks = new Dictionary<string, Vector3[]>();
        public static string[] TrackNames { get; private set; } = new string[0];
        public static float Every, Speed = 27f, Pull = 1f;
        public static Station Named(string name) { foreach (var s in Stations) if (s.name == name) return s; foreach (var s in OpenStations) if (s.name == name) return s; return null; }
        public static Station Of(string id) { foreach (var s in Stations) if (s.id == id) return s; foreach (var s in OpenStations) if (s.id == id) return s; return null; }

        // how many points of each track, from its start and to its end, lie in the open
        static int[] _openStart = new int[0], _openEnd = new int[0];
        /// <summary>How many meters of a track, from its start (to its end), lie in the open: no tunnel is made there, and who is there is not under the ground.</summary>
        public static float OpenStart(int t) => t < _openStart.Length ? _openStart[t] * 5f : 0;
        public static float OpenEnd(int t) => t < _openEnd.Length ? _openEnd[t] * 5f : 0;
        public static bool OpenPoint(int t, int i) => t < _openStart.Length && (i < _openStart[t] || i >= _pts[t].Length - _openEnd[t]);
        /// <summary>How far into its tunnel from a mouth in the open a spot of a track is (so many points along it); very far when the track has no such mouth.</summary>
        public static float FromMouth(int t, float along) { float best = 1e9f; if (t < 0 || t >= _openStart.Length) return best; if (_openStart[t] > 0) best = Mathf.Min(best, (along - _openStart[t]) * 5f); if (_openEnd[t] > 0) best = Mathf.Min(best, (_pts[t].Length - _openEnd[t] - along) * 5f); return Mathf.Max(0, best); }
        /// <summary>Is a spot at an open station, on its ramps or in its cuttings (near enough: for what should be drawn there by daylight)?</summary>
        public static bool InOpen(Vector3 p) { foreach (var s in OpenStations) { float dx = p.x - s.at.x, dz = p.z - s.at.z, far = Mathf.Max(s.mouthA, s.mouthB) + 60f; if (dx * dx + dz * dz < far * far && p.y > s.at.y - 16f) return true; } return false; }

        // the squares of 24 m that have any of it in or next to them: which points of which tracks
        const float Sq = 24f; static readonly Dictionary<long, List<(int t, int i)>> _near = new Dictionary<long, List<(int, int)>>(); static Vector3[][] _pts = new Vector3[0][];
        static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

        public static void Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return; var j = JObject.Parse(text); float F(JToken t) => (float)t; Every = F(j["every"]); Speed = F(j["speed"]); Pull = F(j["pull"]);
            var l = new List<Station>();
            foreach (var s in j["stations"])
            {
                float a = F(s["yaw"]) * Mathf.Deg2Rad; var x = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var y = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                // (a model's own x runs the other way, as with everything that comes from the modeling tool)
                l.Add(new Station { id = (string)s["id"], name = (string)s["name"], at = new Vector3(F(s["x"]), F(s["rails"]), F(s["z"])), x = x, y = y, ground = F(s["y"]), turns = (int)s["turns"], index = l.Count, rot = Quaternion.LookRotation(-y, Vector3.up) }); if (s["clocks"] is JObject c) foreach (var q in c) l[l.Count - 1].clocks[q.Key] = F(q.Value);
                if ((bool?)s["open"] == true) { var o = l[l.Count - 1]; o.open = true; o.level = F(s["level"]); o.ramp = F(s["ramp"]); o.barrel = F(s["barrel"]); o.mouthA = F(s["mouths"]["north"][0]); o.cutA = F(s["mouths"]["north"][1]); o.mouthB = F(s["mouths"]["south"][0]); o.cutB = F(s["mouths"]["south"][1]); }
            }
            Stations = l.Where(s => !s.open).ToArray(); OpenStations = l.Where(s => s.open).ToArray(); for (int i = 0; i < Stations.Length; i++) Stations[i].index = i; for (int i = 0; i < OpenStations.Length; i++) OpenStations[i].index = Stations.Length + i; Tracks.Clear(); _near.Clear();
            foreach (var p in (JObject)j["tracks"]) Tracks[p.Key] = ((JArray)p.Value).Select(q => new Vector3(F(q[0]), F(q[2]), F(q[1]))).ToArray();
            TrackNames = Tracks.Keys.ToArray(); _pts = TrackNames.Select(n => Tracks[n]).ToArray(); _openStart = new int[_pts.Length]; _openEnd = new int[_pts.Length];
            if (j["open"] is JObject op) foreach (var kv in op) { int t = System.Array.IndexOf(TrackNames, kv.Key); if (t < 0) continue; foreach (var r in kv.Value) { int a = (int)r[0], b = (int)r[1]; if (a == 0) _openStart[t] = b + 1; else _openEnd[t] = _pts[t].Length - a; } }
            for (int t = 0; t < _pts.Length; t++) for (int i = 0; i < _pts[t].Length; i++) { var p = _pts[t][i]; long k = Key(Mathf.FloorToInt(p.x / Sq), Mathf.FloorToInt(p.z / Sq)); if (!_near.TryGetValue(k, out var q)) _near[k] = q = new List<(int, int)>(); q.Add((t, i)); }
            Services = j["services"].Select(s => new Service { id = (string)s["id"], name = (string)s["name"], stops = s["stops"].Select(q => (string)q).ToArray(), legs = s["legs"].Select(q => (string)q).ToArray(), wait = F(s["wait"]), trains = (int)s["trains"], phase = (double)s["phase"] }).ToArray();
            There = Stations.Length > 0;
        }

        // ------------------------------------------------------------------ where the ground has to give way to it

        /// <summary>The ground round a way down is level: how high it is there. (The land's own shape comes in, and this
        /// goes out: level all over the slab and before it, back to the land within some meters.)</summary>
        public static float Level(float x, float z, float y)
        {
            foreach (var s in Stations)
            {
                float dx = x - s.at.x, dz = z - s.at.z; if (dx * dx + dz * dz > 66f * 66f) continue; float a = dx * s.x.x + dz * s.x.z, b = dx * s.y.x + dz * s.y.z;
                float o = Mathf.Max(Mathf.Max(24f - a, a - 44.2f), Mathf.Max(-7.4f - b, b - 4.7f)); if (o >= 11f) continue; if (o <= 0) return s.ground;
                float wide = Mathf.Clamp(Mathf.Abs(y - s.ground) * 2.2f, 3f, 11f); if (o < wide) { float t = o / wide; y += (s.ground - y) * (1 - t * t * (3 - 2 * t)); }
            }
            return y;
        }
        /// <summary>The slab before and round a way down (nothing grows or lies there).</summary>
        public static bool Slab(float x, float z, float room = 0)
        {
            foreach (var s in Stations) { float dx = x - s.at.x, dz = z - s.at.z; if (dx * dx + dz * dz > 60f * 60f) continue; float a = dx * s.x.x + dz * s.x.z, b = dx * s.y.x + dz * s.y.z; if (a > 26.5f - room && a < 42.5f + room && b > -5.8f - room && b < 4.7f + room) return true; }
            return false;
        }
        /// <summary>The holes in the ground its stairs and lifts come up by (corners in the world's x and z).</summary>
        public static IEnumerable<Vector2[]> GroundHoles()
        {
            foreach (var s in Stations)
            {
                Vector2 P(float a, float b) { var w = s.W(a, b, 0); return new Vector2(w.x, w.z); }
                yield return new[] { P(34.5f, -3.7f), P(40.5f, -3.7f), P(40.5f, -0.7f), P(34.5f, -0.7f) }; yield return new[] { P(34.5f, 0.5f), P(36.7f, 0.5f), P(36.7f, 2.7f), P(34.5f, 2.7f) };
            }
        }

        // ------------------------------------------------------------------ is this under the ground

        /// <summary>The station whose hall or stairs a spot is in (under the ground), or the old way that begins in one of them; or null.</summary>
        public static Station StationAt(Vector3 p)
        {
            foreach (var s in Stations)
            {
                float dx = p.x - s.at.x, dz = p.z - s.at.z, far = dx * dx + dz * dz; if (s == DeepDoor.At && far < DeepDoor.Far * DeepDoor.Far && p.y < s.at.y + 6f && DeepDoor.In(s.L(p))) return s; if (far > 48f * 48f || p.y > s.ground + 0.5f || p.y < s.at.y - 3f) continue; var l = s.L(p);
                if (Mathf.Abs(l.x) < 24.8f && Mathf.Abs(l.y) < 11f && l.z < 14f) return s;
                if (l.x > 24f && l.x < 44f && l.y > -7.3f && l.y < 3.2f && l.z > 0.4f && l.z < s.Depth - 0.06f) return s;
            }
            return null;
        }
        /// <summary>The nearest point of any track to a spot in one of its tunnels (how far along it, in points), or false.</summary>
        public static bool TunnelAt(Vector3 p, out int track, out float along)
        {
            track = -1; along = 0; if (!There) return false; int ci = Mathf.FloorToInt(p.x / Sq), cj = Mathf.FloorToInt(p.z / Sq); float best = (TubeHalf + 0.3f) * (TubeHalf + 0.3f);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
            {
                if (!_near.TryGetValue(Key(ci + a, cj + b), out var l)) continue;
                foreach (var (t, i) in l)
                {
                    var q = _pts[t]; if (Mathf.Abs(q[i].y - p.y) > 9f || i + 1 >= q.Length || OpenPoint(t, i)) continue; Vector3 u = q[i], d = q[i + 1] - u; float k = Mathf.Clamp01(((p.x - u.x) * d.x + (p.z - u.z) * d.z) / Mathf.Max(1e-4f, d.x * d.x + d.z * d.z)); var c = u + d * k; float up = p.y - c.y; if (up < -1.6f || up > Crown + 0.5f) continue;
                    float o = (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z); if (o < best) { best = o; track = t; along = i + k; }
                }
            }
            return track >= 0;
        }
        /// <summary>Is this spot down there: in a hall, on its stairs, in a tunnel?</summary>
        public static bool Under(Vector3 p) => There && (StationAt(p) != null || TunnelAt(p, out _, out _));

        /// <summary>The tracks (and which of their points) near a spot of the map, whatever the height.</summary>
        public static IEnumerable<(int t, int i)> Near(Vector3 p, int squares = 1)
        {
            int ci = Mathf.FloorToInt(p.x / Sq), cj = Mathf.FloorToInt(p.z / Sq);
            for (int a = -squares; a <= squares; a++) for (int b = -squares; b <= squares; b++) if (_near.TryGetValue(Key(ci + a, cj + b), out var l)) foreach (var q in l) yield return q;
        }
        public static Vector3[] Points(int track) => _pts[track];

        // ------------------------------------------------------------------ going somewhere by it

        /// <summary>Part of a trip: get on here, get off there, on this line.</summary>
        public sealed class Ride
        {
            public Service line; public Station on, off; public float takes; public int onStop, offStop;
            /// <summary>How many stops it is to where one gets off.</summary>
            public int All => Step(offStop);
            /// <summary>How many stops from where one gets on to another of its line's stops, going its way.</summary>
            public int Step(int stop) { int n = line.stops.Length; return ((stop - onStop) % n + n) % n; }
            /// <summary>The same for a station: 0 when this ride does not come through it.</summary>
            public int Stops(Station s) { for (int k = 1; k <= All; k++) if (line.stops[(onStop + k) % line.stops.Length] == s.id) return k; return 0; }
            /// <summary>Is its track on the left of the platform one gets on at (as one looks toward the stairs)?</summary>
            public bool Left => on.L(Tracks[line.legs[onStop]][0]).y > 0;
            /// <summary>Where to wait for it: before one of its six doors, a step to the side of who comes out.</summary>
            public Vector3 Wait(int who) { float[] x = { -3.5f, 3.5f, -10.5f, 10.5f, 17.5f, -17.5f }; int k = ((who % 6) + 6) % 6; return on.W(x[k] + (who % 2 == 0 ? 1.15f : -1.15f), (Left ? 1 : -1) * (Edge - 1.1f + 0.3f * (who / 6 % 2)), Platform + 0.02f); }
        }
        public sealed class Trip
        {
            public readonly List<Ride> rides = new List<Ride>(); public Station On => rides[0].on; public Station Off => rides[rides.Count - 1].off; public float takes;
            public string Words => "the underground from " + On.name + (rides.Count > 1 ? ", change at " + string.Join(" and ", rides.Skip(1).Select(r => r.on.name)) + "," : "") + " to " + Off.name;
        }
        static float Takes(Service s, int leg) { float d = 0; var p = Tracks[s.legs[leg]]; for (int i = 1; i < p.Length; i++) d += (p[i] - p[i - 1]).magnitude; float up = Speed * Speed / Pull; return (d < up ? 2 * Mathf.Sqrt(d / Pull) : 2 * Speed / Pull + (d - up) / Speed) + s.wait; }
        static readonly Dictionary<(int, int), Trip> _trips = new Dictionary<(int, int), Trip>();      // (with the station in the open, asked for as such: its number is one of its own)
        /// <summary>The quickest way from one station to another, with a change of trains if it takes one.</summary>
        public static Trip Between(Station a, Station b, bool cross = false)
        {
            if (a == null || b == null || a == b || !cross && (a.open || b.open)) return null; lock (_trips) if (_trips.TryGetValue((a.index, b.index), out var had)) return had; Trip best = null;
            var rides = new List<Ride>();
            foreach (var s in Services)
            {
                int n = s.stops.Length;
                for (int i = 0; i < n; i++) { float t = 0; var on = Of(s.stops[i]); for (int k = 0; k < n; k++) { int leg = (i + k) % n; if (leg == 0 && k > 0 && s.id.StartsWith("outer") && !on.open) break; t += Takes(s, leg); var off = Of(s.stops[(leg + 1) % n]); if (off == on) break; if (on.open && on != a || off.open && off != b) continue; rides.Add(new Ride { line = s, on = on, off = off, takes = t, onStop = i, offStop = (leg + 1) % n }); } }
            }
            foreach (var r in rides.Where(r => r.on == a && r.off == b)) if (best == null || r.takes + Every / 2 < best.takes) { best = new Trip { takes = r.takes + Every / 2 }; best.rides.Add(r); }
            foreach (var r in rides.Where(r => r.on == a && r.off != b)) foreach (var q in rides.Where(q => q.on == r.off && q.off == b && q.line != r.line)) { float t = r.takes + q.takes + Every; if (best == null || t < best.takes - 20f) { best = new Trip { takes = t }; best.rides.Add(r); best.rides.Add(q); } }
            lock (_trips) _trips[(a.index, b.index)] = best; return best;
        }
        /// <summary>The quickest trip from near one spot of the map to near another, and how long it takes door to door for somebody
        /// who walks so fast (meters a second); null when walking there (so many meters) is as quick or not much slower.</summary>
        public static Trip Quicker(Vector3 from, Vector3 to, float walk, float pace, out float secs, bool cross = false)
        {
            secs = walk / pace; if (!There || walk < 700f) return null; Trip best = null; float least = secs * (cross ? 0.97f : 0.62f);      // (the people who live here ride whenever it saves them anything)
            float Off(Station s, Vector3 p) { var f = s.Front; return Mathf.Sqrt((f.x - p.x) * (f.x - p.x) + (f.z - p.z) * (f.z - p.z)) * 1.3f; }
            var all0 = cross ? Stations.Concat(OpenStations).ToArray() : Stations; var near = all0.OrderBy(s => Off(s, from)).Take(3).ToArray(); var there = all0.OrderBy(s => Off(s, to)).Take(3).ToArray();
            foreach (var a in near) foreach (var b in there) { if (a == b) continue; var t = Between(a, b, cross); if (t == null) continue; float all = (Off(a, from) + Off(b, to) + StairsLong(a) + StairsLong(b)) / pace + t.takes; if (all < least) { least = all; best = t; } }
            if (best != null) secs = least; return best;
        }

        // ------------------------------------------------------------------ on foot in a station

        /// <summary>How long the way from its platform to the street is.</summary>
        public static float StairsLong(Station s) => s.open ? 58f : 62f + s.turns * 26f;
        /// <summary>The way up its stairs in its own frame, from the platform (first) to the street before the hoods (last).</summary>
        public static List<Vector3> Stairs(Station s)
        {
            var l = new List<Vector3> { new Vector3(19.5f, -1.3f, Platform), new Vector3(25.4f, -1.3f, Platform), new Vector3(33.9f, -1.3f, 5.2f), new Vector3(34.8f, -5.4f, 5.2f), new Vector3(41.9f, -5.4f, 5.2f), new Vector3(41.9f, -2.2f, 5.2f), new Vector3(33.4f, -2.2f, Low) }; float d = Low;
            for (int k = 0; k < s.turns; k++, d += Turn) { l.Add(new Vector3(33.2f, -5.4f, d)); l.Add(new Vector3(41.9f, -5.4f, d + 3.4f)); l.Add(new Vector3(41.9f, -2.2f, d + 3.4f)); l.Add(new Vector3(33.4f, -2.2f, d + Turn)); }
            var f = s.L(s.Front); l.Add(new Vector3(f.x, f.y, s.Depth)); return l;
        }
        // how far up the stairs a spot of its frame is: 0 on the platform, else the number of the point before it and a part
        static float Up(List<Vector3> n, Vector3 l)
        {
            if (l.z < 1.7f && l.x < 24.8f) return 0; if (l.z > n[n.Count - 1].z - 0.6f && (l.x < 34.4f || l.z > n[n.Count - 1].z + 0.4f)) return n.Count - 1; float best = 1e9f, at = 0;
            for (int i = 0; i + 1 < n.Count; i++) { Vector3 a = n[i], d = n[i + 1] - a, w = l - a; float t = Mathf.Clamp01(Vector3.Dot(w, d) / Mathf.Max(0.01f, d.sqrMagnitude)); var o = w - d * t; o.z *= 2.5f; if (o.sqrMagnitude < best) { best = o.sqrMagnitude; at = i + t; } } return Mathf.Max(0.01f, at);
        }
        /// <summary>The way on foot inside a station from one spot of the world to another: round the benches of the platform
        /// (across it only at the foot of the stairs: the one line where nothing stands in any of the eleven halls),
        /// up or down the stairs (a spot outside is taken for the street before its hoods). Spots on the floor, first to last.</summary>
        public static List<Vector3> Inside(Station s, Vector3 a, Vector3 b)
        {
            if (DeepDoor.Inside(s, a, b) is List<Vector3> old) return old; var n = Stairs(s); Vector3 p = s.L(a), q = s.L(b); float u = Up(n, p), v = Up(n, q); var l = new List<Vector3> { p }; const float lane = 2.5f, over = 20f, mid = 1.6f; float Sgn(float y) => y < 0 ? -1 : 1;
            void Down(Vector3 from, Vector3 to)      // (both on the platform)
            {
                if ((from - to).magnitude < 2.2f || Mathf.Abs(from.y) > mid && Mathf.Abs(to.y) > mid && Sgn(from.y) == Sgn(to.y)) return; if (Mathf.Abs(from.y) < mid && from.x < over) l.Add(new Vector3(from.x, Sgn(from.y) * lane, Platform));
                float s0 = Sgn(from.y), s1 = Sgn(to.y); if (to.x > over - 1) { if (from.x < over) l.Add(new Vector3(over, s0 * lane, Platform)); return; } if (from.x > over - 1) l.Add(new Vector3(over, s1 * lane, Platform)); else if (s0 != s1) { l.Add(new Vector3(over, s0 * lane, Platform)); l.Add(new Vector3(over, s1 * lane, Platform)); } if (Mathf.Abs(to.y) < mid) l.Add(new Vector3(to.x, s1 * lane, Platform));
            }
            if (u == 0 && v == 0) Down(p, q); else if (u <= v) { if (u == 0) { Down(p, n[0]); l.Add(n[0]); } for (int i = Mathf.FloorToInt(u) + 1; i < n.Count && i < v; i++) l.Add(n[i]); if (v >= n.Count - 1) l.Add(n[n.Count - 1]); }
            else { for (int i = Mathf.CeilToInt(u) - 1; i > v || i == 0; i--) l.Add(n[i]); if (v == 0) Down(n[0], q); }
            if (v < n.Count - 1) l.Add(q); var o = new List<Vector3>(); foreach (var k in l) { var w = s.W(k.x, k.y, Mathf.Max(k.z, Platform)); if (o.Count == 0 || (o[o.Count - 1] - w).sqrMagnitude > 0.04f) o.Add(w); } return o;
        }

        /// <summary>The way down nearest to a spot of the map.</summary>
        public static Station Nearest(Vector3 p, out float far) { Station best = null; far = 1e9f; foreach (var s in Stations) { var f = s.Front; float d = Mathf.Sqrt((f.x - p.x) * (f.x - p.x) + (f.z - p.z) * (f.z - p.z)); if (d < far) { far = d; best = s; } } return best; }
    }
}
