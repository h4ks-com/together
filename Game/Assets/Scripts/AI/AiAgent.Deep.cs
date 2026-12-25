using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Fly;
using Together.Net;
using Together.Town;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// The underground, for a companion: she goes down by a station's stairs, waits on the right side of the platform, walks in by
    /// a door of the train, sits down, changes where she must, walks out by the door and up into the street, all by herself
    /// once she has said where to. With somebody she follows she gets in where they get in and out where they get out; and
    /// when they are far away and the train is quicker, she comes after them by train.
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> DeepTools() => new[]
        {
            Fn("take_underground", "Go somewhere by the underground trains (much quicker than walking for anywhere more than half a mile away): you walk to the nearest station, go down, take the right trains, change if it takes that, and come up at the other end, by yourself. You are told when you are there. Others can come along.", ("to", "a station, a town, a place or a person")),
        };

        enum At { ToStation, Wait, In, Ride, Out, Up }
        sealed class Tube { public List<Deep.Ride> rides = new List<Deep.Ride>(); public int leg, fails, wait; public At step; public Deep.Station to; public Target goal; public string name; public Target follow; public Round train; public float since; public bool walking, with, toPerson; public Vector3 theirs; public float look; public Deep.Ride Now => leg < rides.Count ? rides[leg] : null; }
        Tube _tube;
        static Deep.Station StationOf(Vector3 p) => Deep.StationAt(p + Vector3.up * 0.6f);

        void TubeOff(string why = null) { if (_tube == null) return; Debug.Log($"[AI] the underground trip to {_tube.name} is off{(why != null ? ": " + why : "")}"); _tube = null; }

        /// <summary>A place on foot into, out of or about a station: corners, or null and why.</summary>
        Vector3[] DeepWay(Deep.Station sa, Vector3 from, Deep.Station sb, Vector3 dest, out string why)
        {
            why = null; if (sa != null && sa == sb) return Deep.Inside(sa, from, dest).ToArray(); var l = new List<Vector3>(); Vector3 a = from, b = dest;
            if (sa != null) { l.AddRange(Deep.Inside(sa, from, sa.Front)); a = sa.Front; } if (sb != null) b = sb.Front;
            if (Flat(a - b).magnitude > 1.5f) { var mid = TownWay(a, b, out why); if (mid == null) return null; l.AddRange(mid); } if (sb != null) l.AddRange(Deep.Inside(sb, sb.Front, dest)); else if (l.Count == 0) l.Add(dest); return l.ToArray();
        }

        /// <summary>The stations she can name: their platforms.</summary>
        static IEnumerable<Target> DeepTargets() => Deep.Stations.Select(s => new Target { name = s.name + " station", kind = "place", point = s.W(15f, -2.5f, Deep.Platform + 0.02f), alias = (s.name + " underground station subway metro tube train platform").ToLowerInvariant() });

        async Task<string> DoUnderground(JObject a)
        {
            await Task.Yield(); if (!Deep.There) return "there is no underground here"; string want = ((string)a["to"] ?? "").Trim(); if (want.Length == 0) return "say where to: " + string.Join(", ", Deep.Stations.Select(s => s.name)); string low = want.ToLowerInvariant();
            var to = Deep.Stations.FirstOrDefault(s => low.Contains(s.name.ToLowerInvariant()) || s.name.ToLowerInvariant().Contains(low.Replace(" station", ""))); Target goal = null;
            if (to == null) { goal = Find(want); if (goal == null) return $"you don't know where {want} is. The stations are {string.Join(", ", Deep.Stations.Select(s => s.name))}"; to = Deep.Nearest(goal.transform != null ? goal.transform.position : goal.point, out _); }
            if (_me.Aboard != null && !(_me.Aboard is Round u && u.Under)) return $"you are in the {_me.Aboard.label}: get_out first"; _follow = null; return TubeTo(to, goal, goal != null ? goal.name : to.name, false) ?? "that is no way to go by train: you are as near as the train gets you. walk_to it";
        }

        /// <summary>Sets off. In words how; null when the train is of no use for it.</summary>
        string TubeTo(Deep.Station to, Target goal, string name, bool toPerson)
        {
            var me = _me.transform.position; var riding = _me.Aboard as Round; Deep.Station from; if (riding != null && riding.Under) { int next = riding.AtStop >= 0 && riding.Doors > 0.6f ? riding.AtStop : riding.route.NextStop(riding.Place); from = Deep.Stations.FirstOrDefault(s => s.name == riding.route.stops[next].name); } else from = StationOf(me) ?? Deep.Nearest(me, out _);
            if (from == null || from == to && riding == null && StationOf(me) == null) return null; var trip = Deep.Between(from, to); if (trip == null && from != to) return null;
            _walk?.TrySetResult("you went for the train"); _walk = null; _corners = null; _longWalk = null; if (_me.Seated) _me.StandUp(); var t = new Tube { to = to, goal = goal, name = name, follow = _follow, since = Time.time, toPerson = toPerson, wait = Mathf.Abs((Name ?? "").GetHashCode()) % 5 }; if (trip != null) t.rides.AddRange(trip.rides);
            if (riding != null && riding.Under)
            {
                // (in a train already: on in this one when it is the one, else out at the next stop and over to the other)
                if (t.Now != null && riding.route.id == "deep-" + t.Now.line.id) { t.train = riding; t.step = At.Ride; } else { t.rides.Insert(0, new Deep.Ride { on = from, off = from, offStop = riding.route.stops.FindIndex(q => q.name == from.name), line = Deep.Services.First(v => "deep-" + v.id == riding.route.id) }); t.train = riding; t.step = At.Ride; }
            }
            _tube = t; string words = trip != null ? trip.Words : "the stairs up at " + from.name; Debug.Log($"[AI] to {name} by {words}"); return $"you set off for {name} by {words}: about {Mathf.Max(1, Mathf.CeilToInt(((trip != null ? trip.takes : 0) + (StationOf(me) == from ? 0 : Flat(from.Front - me).magnitude / 3.2f) + 90f) / 60f))} minutes. You do all of it by yourself, and are told when you are there";
        }

        /// <summary>She walks straight at a spot (true: she is there).</summary>
        bool StepAt(Vector3 to, float near, float pace)
        {
            var d = Flat(to - _me.transform.position); if (d.magnitude < near) { _me.aiMove = Vector3.zero; return true; } float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; _yaw = Mathf.MoveTowardsAngle(_yaw, want, 420f * Time.deltaTime); float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, want)); _pitch = Mathf.MoveTowards(_pitch, 4f, 60f * Time.deltaTime);
            _me.aiMove = new Vector3(0, 0, off < 50f ? Mathf.Min(pace, 0.5f + d.magnitude * 2f) : 0f); return false;
        }

        /// <summary>The one she is after has gone somewhere else in the meantime (looked at every two seconds, also while she rides): she goes there instead. True: her trip is a new one.</summary>
        bool Gone(Tube t, Vector3 pos)
        {
            if (Time.time < t.look || t.step == At.In || t.step == At.Out || t.follow?.transform == null) return false; t.look = Time.time + 2f; var rp = t.follow.transform.GetComponent<RemotePlayer>(); if (rp == null || rp.aboard != null) return false; var them = t.follow.transform.position; if (t.theirs == default) t.theirs = them; if (Flat(them - t.theirs).magnitude < 300f) return false; t.theirs = them;
            if (_me.Aboard == null && Flat(them - pos).magnitude < 600f) { TubeOff("they are near again"); _followPlanAt = 0; return false; }
            var near = StationOf(them) ?? Deep.Nearest(them, out _); if (near == null || near == t.to) return false; string n = t.name; _tube = null; if (TubeTo(near, null, n, true) == null) { _tube = t; return false; } _tube.theirs = them; Debug.Log($"[AI] {n} is at {near.name} now: there instead"); Observe($"{n} has gone on to {near.name}: you are going there now", 1); return true;
        }

        /// <summary>One frame of the trip. True: it moves her itself; false: she is walking a way (or not on a trip).</summary>
        bool TubeSteer()
        {
            var t = _tube; if (t == null) return false; var pos = _me.transform.position; _lookAt = null; float dt = Time.deltaTime;
            // (told to do something else: off with it)
            if (_walk != null || _follow != t.follow || _me.OnRide || _asleep) { TubeOff("something else to do"); return false; }
            if (t.toPerson && !t.with && Gone(t, pos)) return true; if (_tube != t) return false;
            bool stepping = false;
            bool Walk(Vector3 to, float within)      // (a way on foot; true when she is there)
            {
                var got = GoTo(to, within, "the underground", ref t.walking, ref t.fails, out string no); stepping = got == Way.Stepping; if (got == Way.No) { string n = t.name; TubeOff(no); Observe($"You couldn't go to {n} by train: {no}", 2); } return got == Way.There;
            }
            var r = t.Now;
            switch (t.step)
            {
                case At.ToStation:
                    if (_me.Aboard != null) { TubeOff("in something else"); return false; }
                    if (r == null) { t.step = At.Up; return false; }
                    if (Walk(r.Wait(t.wait), 0.7f)) { t.step = At.Wait; t.since = Time.time; t.fails = 0; Debug.Log($"[AI] waits for the train at {r.on.name}"); } return stepping;
                case At.Wait:
                {
                    _me.aiMove = Vector3.zero; if (Flat(r.Wait(t.wait) - pos).magnitude > 6f) { t.step = At.ToStation; return false; } var way = DeepRoad.One?.routes.FirstOrDefault(q => q.id == "deep-" + r.line.id); if (way == null) { TubeOff("no trains"); return false; }
                    var one = Round.All.FirstOrDefault(q => q != null && q.route == way && q.AtStop == r.onStop && q.Doors > 0.8f && q.LeavesIn > 4.5f); if (one != null) { t.train = one; t.step = At.In; t.since = Time.time; return true; }
                    _lookPoint = way.At(way.stops[r.onStop].s + (r.Left ? 12 : 12)) + Vector3.up * 1.6f; if (Time.time - t.since > 900f) { string n = t.name; TubeOff("no train came"); Observe($"No train came for {n}: you gave up waiting", 2); } return true;
                }
                case At.In:
                {
                    var c = t.train; if (_me.Aboard == c && c != null) { t.step = At.Ride; t.since = Time.time; _me.aiMove = Vector3.zero; Seat(c); if (!t.with) Debug.Log($"[AI] in the train at {(r != null ? r.on.name : "?")}"); return true; }
                    if (c == null || c.Doors < 0.6f || Time.time - t.since > 14f) { if (t.with) { TubeOff("the doors shut"); return false; } t.step = At.ToStation; return false; }
                    var l = c.ToLocal(pos); var door = c.DoorOut(l); var dl = c.ToLocal(door); if (l.x < -1.4f && Mathf.Abs(l.z - dl.z) > 0.42f) { StepAt(c.ToWorld(new Vector3(-2.35f, l.y, dl.z)), 0.15f, 2.2f); return true; } StepAt(c.ToWorld(new Vector3(0.1f, l.y, dl.z)), 0.1f, 1.9f); return true;
                }
                case At.Ride:
                {
                    _me.aiMove = Vector3.zero; var c = t.train; if (c == null || _me.Aboard != c) { if (t.with) { TubeOff("out again"); return false; } t.step = At.ToStation; return false; }
                    if (t.with)
                    {
                        // (with somebody: out where they get out)
                        var rp = _follow?.transform != null ? _follow.transform.GetComponent<RemotePlayer>() : null; if (rp == null || Craft.Find(rp.aboard) == c) return true; if (c.Doors < 0.6f) return true; t.step = At.Out; return true;
                    }
                    if (c.AtStop == r.offStop && c.Doors > 0.7f) { t.step = At.Out; t.since = Time.time; } return true;
                }
                case At.Out:
                {
                    var c = t.train; if (_me.Aboard == null) { t.leg++; t.walking = false; t.fails = 0; if (t.with) { TubeOff("we are out"); _followPlanAt = 0; return false; } t.step = t.Now != null ? At.ToStation : At.Up; return false; }
                    if (_me.AboardSpot >= 0) { _me.LeaveSpot(); _yaw = _me.Yaw; return true; } if (c.Doors < 0.45f) { if (t.with) { t.step = At.Ride; return true; } if (Time.time - t.since > 6f) { string n = t.name; var to = t.to; var g = t.goal; bool person = t.toPerson; TubeOff("missed the stop"); TubeTo(to, g, n, person); } _me.aiMove = Vector3.zero; return true; }
                    var l = _me.AboardAt; var dl = c.ToLocal(c.DoorOut(l)); if (Mathf.Abs(l.z - dl.z) > 0.35f && l.x > -1f) StepAt(c.ToWorld(new Vector3(0, l.y, dl.z)), 0.1f, 1.9f); else StepAt(c.ToWorld(new Vector3(-2.7f, l.y, dl.z)), 0.1f, 1.9f); return true;
                }
                default:
                {
                    // up into the street, and on to where she was going
                    var here = StationOf(pos); var g = t.goal; bool under = g != null && StationOf(g.transform != null ? g.transform.position : g.point) == t.to; if (!Walk(t.to.Front, 2.2f) && here != null && !under) return stepping; string n = t.name; bool person = t.toPerson; _tube = null; if (person) { _followPlanAt = 0; return false; }
                    if (g == null) { Observe($"You have come up into the street at {n}. {OutsideText()}", 2); return false; } string no = Plan(g, 1.8f); if (no != null) Observe($"You are out of the train at {t.to.name}, but {no}", 2); else _longWalk = g.name; return false;
                }
            }
        }
        void Seat(Round c)
        {
            int best = -1; float d = 3.2f; for (int i = 0; i < c.spots.Count; i++) if (c.spots[i].seat && !c.Taken(i)) { float e = Mathf.Abs(c.spots[i].at.z - _me.AboardAt.z); if (e < d) { d = e; best = i; } } if (best >= 0) { _me.TakeSpot(best); _yaw = _me.Yaw; }
        }

        /// <summary>Somebody she follows, and the trains. True: dealt with (nothing else to do for it now).</summary>
        bool DeepFollow(RemotePlayer rp, Craft theirs)
        {
            if (!Deep.There) return false; if (_tube != null) return true; var me = _me.transform.position; var mine = _me.Aboard as Round; if (mine != null && !mine.Under) mine = null;
            if (mine != null) { _tube = new Tube { train = mine, step = At.Ride, with = true, follow = _follow, name = "the company of " + _follow.name, since = Time.time }; return true; }      // (however she came to be in it)
            if (theirs is Round u && u.Under)
            {
                if (u.Doors > 0.7f && u.LeavesIn > 2.5f && StationOf(me) != null && HullTo(u, me) < 40f) { _corners = null; if (_me.Seated) _me.StandUp(); _tube = new Tube { train = u, step = At.In, with = true, follow = _follow, name = "the company of " + _follow.name, since = Time.time }; Observe($"You are getting into the train with {_follow.name}", 1); return true; }
                _lookAt = _follow.transform; return u.Velocity.magnitude > 1f || (rp.transform.position - me).sqrMagnitude > 60 * 60;      // (gone without her: when they get out somewhere she comes after them)
            }
            if (theirs != null || _me.Aboard != null || _me.OnRide || _me.OwnWay) return false; var them = rp.transform.position; float far = Flat(them - me).magnitude; if (far < 600f) return false; var trip = Deep.Quicker(me, them, far * 1.25f, 3.4f, out _); if (trip == null) return false;
            if (TubeTo(trip.Off, null, _follow.name, true) == null) return false; _tube.theirs = them; Observe($"{_follow.name} is {far:0} meters away: you are going after them by {trip.Words}", 1); return true;
        }

        /// <summary>Where a spot under the ground is, in words, and when the next trains come; null above it.</summary>
        static string DeepWhere(Vector3 w)
        {
            var s = StationOf(w); if (s != null) return s.L(w).z < 2f ? $"on the platform of {s.name}, an underground station" : $"on the stairs of {s.name}, an underground station"; return Deep.TunnelAt(w + Vector3.up * 0.6f, out _, out _) ? "in a tunnel of the underground" : null;
        }
        string DeepLine()
        {
            if (!Deep.There) return ""; var me = _me.transform.position; if (_me.Aboard is Round r && r.Under) return $"You are in a train of the underground: {r.Whereabouts()}.\n"; var s = StationOf(me);
            if (s != null) return $"You are {DeepWhere(me)}. Its board says: " + string.Join("; ", DeepRoad.Next(s, 4).Select(n => $"{n.toward} {(n.secs < 2 ? "is here" : "in " + DeepRoad.When(n.secs))}")) + ". (take_underground goes anywhere on the line.)\n";
            var near = Deep.Nearest(me, out float d); return near != null && d < 1500f && InTown(me) ? $"The nearest underground station is {near.name}, {d:0} m away (take_underground: stations {string.Join(", ", Deep.Stations.Select(q => q.name))}).\n" : "";
        }
    }
}
