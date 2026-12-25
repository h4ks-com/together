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
    /// The ferries of the open sea, for a companion: she walks to the pier of the line that goes there, waits for the next ship,
    /// gets aboard and sits down, gets off at the right pier and walks on to where she was going, all by herself once she has
    /// said where to. And when somebody she follows is on another shore, she comes after them that way. (With somebody who is
    /// aboard, she gets in and out where they do: FollowAboard.)
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> FerryTools() => new[]
        {
            Fn("take_ferry", "Go somewhere over the open sea (the isles, or another coast) by the sea ferries: you walk to the right pier, wait for the ship, get aboard, get off where you must and walk on, by yourself. You are told when you are there. Others can come along.", ("to", "a place, a town, a pier's stop or a person on the other side")),
        };

        enum Sea { ToPier, Wait, Ride }
        sealed class Sailing { public SeaLines.Trip trip; public Target goal, follow; public string name; public Sea step; public bool toPerson, walking; public int fails, spot; public float since, look; public int theirs; }
        Sailing _sail;
        void SailOff(string why) { if (_sail == null) return; Debug.Log($"[AI] the trip over the sea to {_sail.name} is off: {why}"); _sail = null; }
        static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);

        /// <summary>Every pier by its own name (a town has one too: that is the town, and where two lines call each has a pier of its own).</summary>
        static IEnumerable<Target> PierTargets() => SeaLines.All.SelectMany(l => l.piers.Select(p => new Target { name = $"the {l.name}'s pier at {p.stop}", kind = "place", point = OnPier(p, 0), alias = (p.stop + " pier sea ferry ship " + l.name).ToLowerInvariant() }));
        /// <summary>Where to wait on a pier: at its head, beside where the ship lies; several of them next to each other.</summary>
        static Vector3 OnPier(SeaLines.Pier p, int spot) { var along = new Vector2(-p.toShore.y, p.toShore.x); var at = p.head + along * ((spot % 3 - 1) * 1.2f); return new Vector3(at.x, TownPlan.Street + 0.02f, at.y); }

        async Task<string> DoFerry(JObject a)
        {
            await Task.Yield(); if (SeaLines.All.Count == 0) return "there are no sea ferries here"; string want = ((string)a["to"] ?? "").Trim(), low = want.ToLowerInvariant(); string Stops() => string.Join("; ", SeaLines.All.Select(l => $"the {l.name}: {string.Join(", ", l.piers.Select(p => p.stop))}")); if (low.Length == 0) return "say where to. " + Stops();
            if (_me.Aboard is Round on && on.Ship && on.route.stops.Any(s => low.Contains(s.name.ToLowerInvariant()))) return GetOffAt(want); if (_me.Aboard != null) return $"you are in the {_me.Aboard.label}: get_out first";
            var me = XZ(_me.transform.position); SeaLines.Trip trip = null; Target goal = null; string name = want;
            // (a stop by its name; a town or a place with the same name as a stop is meant as that town or place)
            goal = Find(want); if (goal != null && goal.name.Contains("'s pier at ")) goal = null; if (goal != null) { var g = goal.transform != null ? goal.transform.position : goal.point; name = goal.name; trip = SeaLines.Over(me, XZ(g)); }
            if (trip == null && SeaLines.All.SelectMany(l => l.piers).FirstOrDefault(p => low.Contains(p.stop.ToLowerInvariant())) is SeaLines.Pier stop) { if ((trip = SeaLines.To(me, stop.stop)) == null) return $"no ferry goes to {stop.stop} from this shore. {Stops()}"; if ((trip.on.head - me).sqrMagnitude > (stop.head - me).sqrMagnitude) return $"{stop.stop} is nearer than the pier of any ferry there: walk_to it"; goal = null; name = stop.stop; }
            if (trip == null && goal == null) return $"no ferry stops at {want}, and you don't know a place of that name. {Stops()}"; if (trip == null) return $"{name} isn't over the sea from here, or no ferry goes there: walk_to it"; _follow = null; return SailTo(trip, goal, name, false);
        }

        /// <summary>Sets off. In words how.</summary>
        string SailTo(SeaLines.Trip trip, Target goal, string name, bool toPerson)
        {
            _walk?.TrySetResult("you went for the ferry"); _walk = null; _corners = null; _longWalk = null; if (_me.Seated) _me.StandUp(); var r = trip.line.route; float sea = 0; for (int i = 1; i < trip.sea.Count; i++) sea += (trip.sea[i] - trip.sea[i - 1]).magnitude; float foot = (XZ(_me.transform.position) - trip.on.head).magnitude * 1.2f; double gap = r.Period / Mathf.Max(1, trip.line.ships);
            _sail = new Sailing { trip = trip, goal = goal, name = name, follow = _follow, toPerson = toPerson, since = Time.time, spot = Mathf.Abs((Name ?? "").GetHashCode()) }; Debug.Log($"[AI] to {name} by {trip.Words}");
            return $"you set off for {name} by {trip.Words}, whose pier is {foot:0} meters away: about {Mathf.Max(1, Mathf.CeilToInt((float)(foot / 3.2f + gap / 2 + sea / r.speed) / 60f))} minutes with the wait for the ship. You do all of it by yourself, and are told when you are there";
        }

        /// <summary>The ship of this line that lies at the pier and goes the right way round (its stops come twice, out and back).</summary>
        static Round ShipAt(SeaLines.Trip t)
        {
            foreach (var r in Round.All)
            {
                if (r == null || r.route != t.line.route || r.AtStop < 0 || r.route.stops[r.AtStop].name != t.on.stop || r.NotIn() != null || r.LeavesIn < 2.5f) continue; float s = r.route.stops[r.AtStop].s, go = r.route.length; foreach (var (n, e) in r.route.stops) if (n == t.off.stop) go = Mathf.Min(go, Mathf.Repeat(e - s, r.route.length)); if (go < r.route.length * 0.5f + 20f) return r;
            }
            return null;
        }

        /// <summary>One frame of the trip. True: it moves her itself; false: she is walking a way (or not on a trip).</summary>
        bool SailSteer()
        {
            var t = _sail; if (t == null) return false; var pos = _me.transform.position; _lookAt = null;
            if (_walk != null || _follow != t.follow || _me.OnRide || _asleep || _tube != null) { SailOff("something else to do"); return false; }
            switch (t.step)
            {
                case Sea.ToPier:
                {
                    if (_me.Aboard != null) { SailOff("in something else"); return false; } if (t.toPerson && Come(t)) return false;
                    var got = GoTo(OnPier(t.trip.on, t.spot), 0.8f, "the pier", ref t.walking, ref t.fails, out string no); if (got == Way.No) { SailOff(no); Observe($"You couldn't get to the pier for {t.name}: {no}", 2); return false; } if (got == Way.There) { t.step = Sea.Wait; t.since = Time.unscaledTime; t.fails = 0; Debug.Log($"[AI] waits for the ferry at {t.trip.on.stop}"); } return got != Way.Walking;
                }
                case Sea.Wait:
                {
                    // (ships keep the clock's time, whatever the game's own is doing: so does the waiting for one)
                    _me.aiMove = Vector3.zero; if (_me.Aboard != null) { t.step = Sea.Ride; return true; } if (t.toPerson && Come(t)) return false; if (Flat(OnPier(t.trip.on, t.spot) - pos).magnitude > 6f) { t.step = Sea.ToPier; return false; }
                    _lookPoint = new Vector3(t.trip.on.berth.x, pos.y + 1.4f, t.trip.on.berth.y); var ship = ShipAt(t.trip);
                    if (ship == null) { if (Time.unscaledTime - t.since > 1500f) { string n = t.name; SailOff("no ship came"); Observe($"No ferry came for {n}: you gave up waiting", 2); } return true; }
                    if (HullTo(ship, pos) > 5f || !_me.Board(ship, ship.First(pos))) return true; Seat(ship); _helmHigh = -1; t.step = Sea.Ride; t.since = Time.unscaledTime; Observe($"You are aboard {t.trip.line.route.name} at {t.trip.on.stop}, on the way to {t.trip.off.stop}", 1); return true;
                }
                default:
                {
                    _me.aiMove = Vector3.zero; if (_me.Aboard is Round r && r.Ship) { if (r.AtStop < 0 || r.route.stops[r.AtStop].name != t.trip.off.stop || r.NotOff() != null || !_me.Disembark(out _)) return true; _yaw = _me.Yaw; }
                    else if ((XZ(pos) - t.trip.off.head).magnitude > 80f && (FarWays.Land(pos.x, pos.z) is int now && now != FarWays.Land(t.trip.off.foot.x, t.trip.off.foot.y) || now == FarWays.Land(t.trip.on.foot.x, t.trip.on.foot.y))) { t.step = Sea.ToPier; t.walking = false; return false; }      // (over the rail, or put out: from here again)
                    _sail = null; _followPlanAt = 0; if (t.toPerson) return false; if (t.goal == null) { Observe($"You got off the ferry at {t.trip.off.stop}. {OutsideText()}", 2); return false; }
                    string no = Plan(t.goal, 1.8f); if (no != null) Observe($"You are off the ferry at {t.trip.off.stop}, but {no}", 2); else _longWalk = t.goal.name; return false;
                }
            }
        }
        /// <summary>The one she was after has come over to this shore, or gone to another one: looked at every two seconds. True: this trip is off.</summary>
        bool Come(Sailing t)
        {
            if (Time.time < t.look || t.follow?.transform == null) return false; t.look = Time.time + 2f; var rp = t.follow.transform.GetComponent<RemotePlayer>(); if (rp == null || rp.aboard != null) return false; var p = t.follow.transform.position; int land = FarWays.Land(p.x, p.z); if (land == 0 || land == t.theirs) return false;
            SailOff(land == FarWays.Land(_me.transform.position.x, _me.transform.position.z) ? "they are on this shore" : "they are on another shore"); _followPlanAt = 0; return true;
        }

        float _sailLook;
        /// <summary>Somebody she follows stands on another shore, with no way there on foot: after them by ferry. True: dealt with.</summary>
        bool SailFollow(RemotePlayer rp, Craft theirs)
        {
            if (_sail != null) return true; if (theirs != null || _me.Aboard != null || _me.OnRide || _me.OwnWay || _me.InFlight || SeaLines.All.Count == 0 || Time.time < _sailLook) return false; _sailLook = Time.time + 3f; var me = XZ(_me.transform.position); var them = XZ(rp.transform.position); if ((them - me).magnitude < 60f) return false;
            if (rp.transform.position.y > Mathf.Max(TownPlan.Sea, BigLand.At(them.x, them.y)) + 12f) return false; int land = FarWays.Land(them.x, them.y); if (land == 0 || land == FarWays.Land(me.x, me.y)) return false; var trip = SeaLines.Over(me, them); if (trip == null) return false;
            SailTo(trip, null, _follow.name, true); _sail.theirs = land; Observe($"{_follow.name} is over the sea, {(them - me).magnitude:0} meters away: you are going after them by {trip.Words}", 1); return true;
        }

        /// <summary>What she knows about the ferries where she is.</summary>
        string FerryLine()
        {
            if (SeaLines.All.Count == 0 || _me.Aboard != null) return ""; var me = XZ(_me.transform.position); var near = SeaLines.All.SelectMany(l => l.piers).OrderBy(p => (p.head - me).sqrMagnitude).First(); float d = (near.head - me).magnitude; if (d > 700f) return "";
            return $"The nearest pier of the sea ferries is at {near.stop}, {d:0} m away: {string.Join("; ", SeaLines.All.Where(l => l.piers.Any(p => p.stop == near.stop)).Select(l => $"the {l.name} calls at {string.Join(", ", l.piers.Select(p => p.stop))}"))} (take_ferry).\n";
        }

        // ------------------------------------------------------------------ a way on foot that is part of a trip (by train, by ferry)

        enum Way { There, Walking, Stepping, No }
        /// <summary>On foot to a spot, in the middle of a longer trip: asked every frame till she is there. Stepping: the last steps, straight at the very spot.</summary>
        Way GoTo(Vector3 to, float within, string what, ref bool walking, ref int fails, out string no)
        {
            no = null; var pos = _me.transform.position; float d = Flat(to - pos).magnitude; bool level = Mathf.Abs(to.y - pos.y) < 1.3f; if (d < within && level) { _corners = null; walking = false; _me.aiMove = Vector3.zero; return Way.There; }
            if (_corners != null) return Way.Walking; if (d < 3f && level) { StepAt(to, within * 0.7f, 1.6f); return Way.Stepping; }
            if (walking && ++fails > 4) { no = "you didn't get there"; return Way.No; } no = Plan(new Target { name = what, kind = "place", point = to }, within * 0.8f); walking = true; return no != null ? Way.No : Way.Walking;
        }
    }
}
