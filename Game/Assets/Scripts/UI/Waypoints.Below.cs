using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Media;
using Together.Player;
using Together.Town;
using Together.World;
using UnityEngine;

namespace Together.UI
{
    /// <summary>
    /// The way to a waypoint by train and by ferry. When the underground is a good deal quicker than walking, the line goes
    /// to the way down, along the track, and on from where one comes up; where there is no way on foot at all it goes over
    /// the sea. Down there the map can't show which train to take, so the line over the minimap says it: which side, how
    /// long till it comes, how many stops, and when to get off.
    /// </summary>
    public static partial class Waypoints
    {
        /// <summary>One part of a way that isn't on foot: by train, or by ferry.</summary>
        public sealed class Leg { public Deep.Trip train; public SeaLines.Trip ferry; public string Words => train != null ? train.Words : ferry.Words; }

        static volatile List<Leg> _jobLegs; static string _saidTrip;
        /// <summary>The trains and ferries of the way being followed, in order (empty: all of it on foot).</summary>
        public static List<Leg> Legs { get; private set; } = new List<Leg>();

        // how fast I get along by my own strength (running a good part of the way), or on something with wheels
        static float Pace(FirstPersonController me) => me != null && me.OnRide ? 10f : 6f;

        /// <summary>The town's part of a way, in the plan's coordinates: on foot, by train where that is much quicker, over the sea where nothing else goes. Any thread.</summary>
        static List<Vector2> Overland(TownLand land, Vector2 a, Vector2 b, PlanDoc.Rect4? around, float pace, List<Leg> legs, int depth = 0)
        {
            var foot = land.Route(a, b, around); if (foot != null && foot.Count < 2) foot = null; float walk = 1e6f; if (foot != null) { walk = 0; for (int i = 1; i < foot.Count; i++) walk += (foot[i] - foot[i - 1]).magnitude; }
            var t = Deep.Quicker(new Vector3(-a.x, 0, -a.y), new Vector3(-b.x, 0, -b.y), walk, pace, out _);
            if (t != null)
            {
                var to = Bit(land, a, Plan(t.On), around); var on = to == null ? null : Bit(land, Plan(t.Off), b, around);
                if (on != null)
                {
                    legs.Add(new Leg { train = t }); var o = new List<Vector2>(to);
                    foreach (var r in t.rides) for (int k = r.onStop; ; k = (k + 1) % r.line.legs.Length) { var p = Deep.Tracks[r.line.legs[k]]; for (int i = 0; i < p.Length; i += 2) o.Add(new Vector2(-p[i].x, -p[i].z)); if ((k + 1) % r.line.legs.Length == r.offStop) break; }
                    o.AddRange(on); return o;
                }
            }
            if (foot != null || depth > 0) return foot;
            // (no way on foot: to the pier, along the ferry's way, and on from where it lands; to the pier and from it perhaps by train)
            var sea = SeaLines.Over(-a, -b); if (sea == null) return null;
            var first = Overland(land, a, -sea.on.head, around, pace, legs, 1); if (first == null) return null; legs.Add(new Leg { ferry = sea });
            var last = Overland(land, -sea.off.head, b, around, pace, legs, 1); var all = new List<Vector2>(first); foreach (var q in sea.sea) all.Add(-q); if (last != null) all.AddRange(last); return all;
        }
        static Vector2 Plan(Deep.Station s) { var f = s.Front; return new Vector2(-f.x, -f.z); }
        static List<Vector2> Bit(TownLand land, Vector2 a, Vector2 b, PlanDoc.Rect4? around) { if ((a - b).sqrMagnitude < 9f) return new List<Vector2> { a, b }; var r = land.Route(a, b, around); return r == null || r.Count < 2 ? null : r; }

        /// <summary>What the way takes besides feet is told once for each way.</summary>
        static void Tells(Waypoint cur, List<Leg> legs)
        {
            Legs = legs ?? new List<Leg>(); if (Legs.Count == 0) return; string key = cur.Key + string.Join("|", Legs.Select(l => l.Words)); if (key == _saidTrip) return; _saidTrip = key; if (Silent) return;
            var f = Legs.Find(l => l.ferry != null); string words = string.Join(", then ", Legs.Select(l => l.Words)), often = f != null ? $" A ferry comes about every {Mathf.Max(1, Mathf.RoundToInt((float)(f.ferry.line.route.Period / f.ferry.line.ships / 60)))} minutes." : "";
            if (Legs.Any(l => l.train != null)) often += $" A train comes about every {(Deep.Every < 90 ? Mathf.RoundToInt(Deep.Every / 10) * 10 + " seconds" : Mathf.RoundToInt(Deep.Every / 60) + " minutes")}.";
            Toasts.Tell("ring", f != null ? "Over the sea" : "By underground", $"The way to {cur.name} goes by {words}.{often}", "trip", 8f);
        }

        // ------------------------------------------------------------------ down there

        /// <summary>The train I am in (null: none).</summary>
        static Round Train(FirstPersonController me) => me != null && me.Aboard is Round r && r.Under ? r : null;
        /// <summary>The stop it stands at with its doors open, else the one it comes to next.</summary>
        static int StopOf(Round t) => t.AtStop >= 0 && t.Doors > 0.5f ? t.AtStop : t.NextStop;
        /// <summary>The station the way goes on from while I'm under the ground: the one I am in, or the next my train stops at.</summary>
        static Deep.Station Below(Vector3 me, FirstPersonController body)
        {
            if (!Deep.There) return null; var t = Train(body); if (t != null) return Deep.Named(t.route.stops[StopOf(t)].name);
            return Deep.StationAt(me) ?? (Deep.TunnelAt(me, out _, out _) ? Deep.Nearest(me, out _) : null);
        }
        /// <summary>The ride of the way that passes this station (or ends there), and the train ride it belongs to.</summary>
        static bool Passes(Deep.Station s, Round t, out Deep.Ride ride)
        {
            ride = null;
            foreach (var l in Legs)
            {
                if (l.train == null) continue;
                // (in a train: only the ride on that train's own line, going its way; on a platform the ride that starts there before the one that ends there)
                if (t != null) { foreach (var r in l.train.rides) if (t.route.id == "deep-" + r.line.id && r.Step(StopOf(t)) <= r.All) { ride = r; return true; } continue; }
                foreach (var r in l.train.rides) if (r.on == s) { ride = r; return true; }
                foreach (var r in l.train.rides) if (r.Stops(s) > 0) { ride = r; return true; }
            }
            return false;
        }

        static string _guide = ""; static float _guideAt; static Deep.Station _nextTold;
        /// <summary>What to do down there on the way to the waypoint, in a few words ("" when there is nothing to say). For the line over the minimap.</summary>
        public static string Guide(FirstPersonController me, Camera cam)
        {
            if (me == null || Current == null) { _guide = ""; return _guide; } if (Time.unscaledTime < _guideAt) return _guide; _guideAt = Time.unscaledTime + 0.25f; _guide = "";
            var pos = me.transform.position; var t = Train(me); var s = Below(pos, me);
            // (a place in the station itself, or in the old way behind it: down, and then where)
            if (t == null && Deep.StationAt(Current.spot + Vector3.up * 0.5f) is Deep.Station it) { bool behind = DeepDoor.Holds(Current.spot); if (s == it) { if (behind && !DeepDoor.Holds(pos)) _guide = "Behind the pendulum, at the end of the platform"; return _guide; } if (s == null && (it.Front - pos).sqrMagnitude < 45f * 45f) { _guide = $"Down here: {it.name} station"; return _guide; } }
            if (Legs.Count == 0) return _guide;
            if (s == null)
            {
                // (up in the street: at the way down it says so)
                foreach (var l in Legs) if (l.train != null) { var f = l.train.On.Front; if ((f - pos).sqrMagnitude < 45f * 45f) _guide = $"Down here: {l.train.On.name} station"; break; }
                return _guide;
            }
            if (!Passes(s, t, out var r)) { if (t != null && Passes(s, null, out var on) && on.on == s) _guide = t.AtStop >= 0 && t.Doors > 0.5f ? $"Change here: {s.name}" : $"Get off at the next stop and change: {s.name}"; return _guide; }
            bool change = Legs.Any(l => l.train != null && l.train.rides.Contains(r) && l.train.rides[l.train.rides.Count - 1] != r);
            if (t != null)
            {
                bool here = t.AtStop >= 0 && t.Doors > 0.5f; int more = r.All - r.Step(StopOf(t)) + (here ? 0 : 1);
                if (s == r.off) { _guide = here ? $"{(change ? "Change here" : "Your stop")}: {s.name}" : $"Get off at the next stop{(change ? " and change" : "")}: {s.name}"; if (!here && _nextTold != s && !Silent) { _nextTold = s; Toasts.Tell("ring", change ? "Change at the next stop" : "The next stop is yours", s.name, "trip", 6f); } }
                else { _nextTold = null; _guide = $"Get off at {r.off.name}: {(more == 1 ? "the next stop" : more + " stops from here")}"; }
                return _guide;
            }
            if (s == r.off && r.on != s) return _guide;      // (up the stairs, and on)
            int here2 = (r.onStop + r.Stops(s)) % r.line.stops.Length;      // (perhaps out of the train too soon: the next one goes on)
            var next = DeepRoad.Next(s, 60).Where(n => n.train.route.id == "deep-" + r.line.id && n.stop == here2 && (n.secs > 0 || n.train.LeavesIn > 3f || n.train.Driven)).ToList(); if (next.Count == 0) return _guide;
            var side = s.y * (r.Left ? 1 : -1); string where = "";
            if (s.L(pos).z < 3f && cam != null) { var f = cam.transform.forward; f.y = 0; f.Normalize(); float ahead = Vector3.Dot(f, side), right = side.x * f.z - side.z * f.x; where = Mathf.Abs(right) > 0.55f ? right > 0 ? ", track on your right" : ", track on your left" : ahead > 0 ? ", track in front of you" : ", track behind you"; }
            _guide = $"Train to {r.off.name}{where}: {DeepRoad.When(next[0].secs)}"; return _guide;
        }
    }
}
