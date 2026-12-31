using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using Together.Town;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// The whole island on foot. Near the house she has her own map of every step; beyond it she finds her way by the
    /// town's streets and bridges, and goes round what stands in them. The two are joined wherever the street's land can
    /// be left. She knows the places by name, can wait for a tram at its stop, and swims in the sea.
    /// </summary>
    public partial class AiAgent
    {
        string _longWalk; float _walkLimit = 75f; float _dodge, _dodgeUntil;

        static TownLand Isle => Town.Town.Ready ? Town.Town.One.Land : null;
        static bool InTown(Vector3 w) => Isle != null && Street.Doc != null && !FootWays.OnStreet(w);
        static readonly RaycastHit[] Down = new RaycastHit[16];
        /// <summary>The ground (or the bridge) at a spot of the town.</summary>
        static Vector3 TownAt(Vector2 p)
        {
            float g = Mathf.Max(Isle.At(p), TownPlan.Sea); var w = PlanDoc.World(p.x, p.y, g); int n = Physics.RaycastNonAlloc(w + Vector3.up * 4.4f, Vector3.down, Down, 5.5f, ~0, QueryTriggerInteraction.Ignore); float best = g;
            for (int i = 0; i < n; i++) { var c = Down[i].collider; if (c is CharacterController || c.GetComponentInParent<Craft>() != null || c.GetComponentInParent<TownHouse>() != null) continue; if (Down[i].normal.y > 0.6f && Down[i].point.y > best && Down[i].point.y < g + 4f && (c.GetComponentInParent<TownThing>() == null || TownPlan.OnWater(c.GetComponentInParent<TownThing>().id))) best = Down[i].point.y; }
            w.y = best; return w;
        }

        /// <summary>The way from one place to another when either is out in the town: corners, or null and why. Into or out
        /// of an opened building it goes by the step before one of its doors (AiAgent.Opened.cs).</summary>
        Vector3[] TownWay(Vector3 from, Vector3 dest, out string why)
        {
            var sa = StationOf(from); var sb = StationOf(dest); if (sa != null || sb != null) return DeepWay(sa, from, sb, dest, out why);
            why = null; var fb = OpenedAt(from); var db = OpenedAt(dest);
            if (fb == null && db == null) return TownWayOutside(from, dest, out why);
            var path = new NavMeshPath();
            if (fb != null && fb == db)      // (about inside the one building)
            {
                if (NavMesh.SamplePosition(from, out var fa, 1.6f, NavMesh.AllAreas) && NavMesh.SamplePosition(dest, out var da, 1.6f, NavMesh.AllAreas) && NavMesh.CalculatePath(fa.position, da.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return path.corners;
                why = "you can't find a way there inside " + Opened.NameOf(fb); return null;
            }
            List<Vector3> head = null, tail = null;
            if (fb != null) { if (!WayOut(fb, from, dest, out var step, out head)) { why = "you can't find a way out of " + Opened.NameOf(fb); return null; } from = step; }
            if (db != null) { if (!WayOut(db, dest, from, out var step, out tail)) { why = "you can't find a way into " + Opened.NameOf(db); return null; } tail.Reverse(); dest = step; }
            var mid = (from - dest).sqrMagnitude < 0.25f ? new Vector3[0] : TownWayOutside(from, dest, out why);
            if (mid == null) return null;
            var all = new List<Vector3>(); if (head != null) all.AddRange(head); all.AddRange(mid); if (tail != null) all.AddRange(tail);
            return all.ToArray();
        }

        /// <summary>For a place over the sea: the ferry that goes there.</summary>
        static string BySea(Vector3 from, Vector3 dest) => Together.World.SeaLines.Over(new Vector2(from.x, from.z), new Vector2(dest.x, dest.z)) is Together.World.SeaLines.Trip t ? $": it is over the sea. {char.ToUpperInvariant(t.Words[0]) + t.Words.Substring(1)} goes there (take_ferry does all of it)" : "";
        Vector3[] TownWayOutside(Vector3 from, Vector3 dest, out string why)
        {
            why = null; if (Together.World.SeatLand.Under(from) || Together.World.SeatLand.Under(dest)) return Together.World.SeatLand.Between(from, dest, (p, q) => TownWay(p, q, out _), out why); var isle = Isle; bool a = InTown(from), b = InTown(dest); Vector2 pf = PlanDoc.Plan(from), pd = PlanDoc.Plan(dest);
            List<Vector3> Out(Vector2 s, Vector2 g)
            {
                if ((g - s).magnitude < 40) { bool ok = true; int n = Mathf.CeilToInt((g - s).magnitude / 1.5f); for (int i = 0; i <= n && ok; i++) ok = Together.World.FarWays.Plain(isle, Vector2.Lerp(s, g, n == 0 ? 0 : i / (float)n)); if (ok && isle.At(s) > TownPlan.Sea - 0.2f && isle.At(g) > TownPlan.Sea - 0.2f) return new List<Vector3> { TownAt(s), TownAt(g) }; }
                var r = isle.Route(s, g); if (r == null) return null; var l = r.Select(TownAt).ToList(); if (Together.World.FarWays.Plain(isle, g)) l.Add(TownAt(g)); return l;
            }
            // (another island: no way on foot, and known at once; looked for street corner by street corner it held her game up for twenty seconds)
            int la = Together.World.FarWays.Land(from.x, from.z), lb = Together.World.FarWays.Land(dest.x, dest.z); if (la != 0 && lb != 0 && la != lb) { why = "there is no way there on foot" + BySea(from, dest); return null; }
            if (a && b) { var l = Out(pf, pd); if (l == null) why = "there is no way there on foot" + BySea(from, dest); return l?.ToArray(); }
            // across the edge of the street's land: the spot on it nearest the straight way that her own map reaches
            var inside = a ? dest : from; Vector2 pi = a ? pd : pf, po = a ? pf : pd;
            if (!NavMesh.SamplePosition(inside, out var start, 2.6f, NavMesh.AllAreas)) { why = "you can't see a way out of here"; return null; }
            // from the house or its garden it goes by the front gate, like anybody's
            var path = new NavMeshPath(); var yard = new List<Vector3>(); var hm = StreetDoc.Home;
            if (pi.x > Mathf.Min(hm.x0, hm.x1) - 1 && pi.x < Mathf.Max(hm.x0, hm.x1) + 1 && pi.y > Mathf.Min(hm.y0, hm.y1) - 1 && pi.y < Mathf.Max(hm.y0, hm.y1) + 1 && Kitchen.FrontGate(out var gate))
            {
                var mg = (gate - PlanDoc.World((hm.x0 + hm.x1) / 2, (hm.y0 + hm.y1) / 2, gate.y)); mg.y = 0; var outside = Grounded(gate + (Mathf.Abs(mg.z) > Mathf.Abs(mg.x) ? new Vector3(0, 0, Mathf.Sign(mg.z)) : new Vector3(Mathf.Sign(mg.x), 0, 0)) * 1.6f);
                if (NavMesh.SamplePosition(outside, out var og, 1.5f, NavMesh.AllAreas) && NavMesh.CalculatePath(start.position, og.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { yard.AddRange(path.corners); start = og; pi = PlanDoc.Plan(og.position); }
            }
            // (the spots on the street's edge her map reaches, nearest the straight way first: Town/FootWays.cs, which
            // the way shown to a waypoint is joined by too)
            int tried = 0, dead = 0;
            foreach (var x in FootWays.Exits(start.position, pi, po, false))
            {
                if (tried++ > 90) break; if (x == null) continue;
                var beyond = x.Value.beyond; var l = Out(a ? po : beyond, a ? beyond : po); if (l == null) { if (++dead >= 3) break; continue; }      // (three corners of the street with no way there: nor has any other)
                var home = new List<Vector3>(yard); home.AddRange(x.Value.corners); if (a) { home.Reverse(); l.AddRange(home); return l.ToArray(); } home.AddRange(l); return home.ToArray();
            }
            why = dead > 0 ? "there is no way there on foot" + BySea(from, dest) : "you can't find a way between the street and the town"; return null;
        }

        /// <summary>For Plan: a way through the town, if it takes one. True: it did (and corners are set, or why not).</summary>
        bool TownPlanned(Vector3 from, Vector3 dest, Target t, out Vector3[] corners, out string problem)
        {
            corners = null; problem = null; _walkLimit = 75f; if (Isle == null || (!InTown(from) && !InTown(dest))) return false;
            corners = TownWay(from, dest, out var why); if (corners == null) { problem = why + " (" + t.name + ")"; return true; }
            if (corners.Length == 1) corners = new[] { from, corners[0] }; float len = 0; for (int i = 1; i < corners.Length; i++) len += Vector3.Distance(corners[i - 1], corners[i]); _walkLimit = 45f + len / 1.4f; _wayLong = len; return true;
        }
        float _wayLong;

        float _wetFor; bool _climbingOut;
        /// <summary>On her way somewhere and in deep water without having meant to be (a step off a quay, a slip off a bank):
        /// she climbs out and goes on with her walk from there. True while that is what she is doing.</summary>
        bool FellIn(Vector3 pos)
        {
            if (_climbingOut) return true; if (_seaWay != null || Together.World.SeaTown.There && Together.World.SeaTown.Holds(pos)) { _wetFor = 0; return false; }      // (where the water is the way)
            if (_me.Aboard != null || _me.OnRide || _me.InFlight || !Together.World.Water.At(pos, out float top, out _) || !(_me.Swimming || top - pos.y > 0.9f)) { _wetFor = 0; return false; }
            _wetFor += Time.deltaTime; if (_wetFor < 1.2f) return false;
            _wetFor = 0; _climbingOut = true; _me.aiMove = Vector3.zero; OutAndOn(); return true;
        }
        async void OutAndOn()
        {
            var t = _walkTarget; float within = _arrive;
            try
            {
                Debug.Log($"[AI] fell into the water on the way to {(t != null ? t.name : "somewhere")}, at {PlanDoc.Plan(_me.transform.position)}: climbing out");
                bool dry = await OutOfWater();
                if (_walkTarget != t || _corners == null) return;      // (she has been given something else to do meanwhile)
                string problem = !dry ? "you fell into the water on the way to " + (t != null ? t.name : "it") + " and couldn't find a way out: get_out_of_water tries again" : t != null ? Plan(t, within) : "you fell into the water and climbed out";
                if (problem != null) Finish(problem); else Debug.Log($"[AI] out of the water at {PlanDoc.Plan(_me.transform.position)}, and on to {t.name}");
            }
            catch (System.Exception e) { Debug.LogWarning("[AI] couldn't climb out of the water: " + e.Message); }
            finally { _climbingOut = false; }
        }

        /// <summary>How fast, and which way round what stands in front of her (out in the town, where her map shows no furniture).</summary>
        float TownStep(Vector3 pos, Vector3 to, ref float want)
        {
            if (!InTown(pos)) return _me.walkSpeed; float left = 0; for (int i = _corner + 1; i < _corners.Length && left < 60; i++) left += Vector3.Distance(_corners[i - 1], _corners[i]); left += to.magnitude;
            var dir = to.normalized; var chest = pos + Vector3.up * 0.75f; float far = Mathf.Min(1.5f, to.magnitude);
            // (in a house her map knows what stands where; and a shut door is no wall: she goes up to it and opens it)
            if (Build.HousePlan.At(pos + Vector3.up * 0.3f) != null) { _dodge = 0; return left > 25 ? Mathf.Lerp(_me.walkSpeed, _me.RunNow, 0.8f) : _me.walkSpeed; }
            bool Blocked(float by) { var d = Quaternion.Euler(0, by, 0) * dir; int n = Physics.SphereCastNonAlloc(chest, 0.26f, d, Down, far, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (Down[i].distance > 0 && Down[i].collider.transform != _me.transform && Mathf.Abs(Down[i].normal.y) < 0.5f && !(Down[i].collider is CharacterController) && Down[i].collider.GetComponentInParent<Together.World.Door>() == null) return true; return false; }
            // (a step to one side is taken only onto ground: never off a quay into the canal, or over a drop)
            bool Ground(float by) { var d = Quaternion.Euler(0, by, 0) * dir; foreach (float s in new[] { 0.7f, 1.3f }) { var p = pos + d * s; if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var g, 2.1f, ~0, QueryTriggerInteraction.Ignore) || g.point.y < pos.y - 0.7f || (Together.World.Water.At(g.point + Vector3.up * 0.05f, out float top, out _) && top > g.point.y + 0.3f)) return false; } return true; }
            if (Time.time > _dodgeUntil) _dodge = 0;
            if (Blocked(_dodge)) { float sign = _dodge < 0 ? -1 : 1; foreach (float k in new[] { 25f, -25f, 50f, -50f, 80f, -80f, 110f, -110f }) if (!Blocked(k * sign) && Ground(k * sign)) { _dodge = k * sign; _dodgeUntil = Time.time + 0.7f; break; } }
            want += _dodge; return left > 25 ? Mathf.Lerp(_me.walkSpeed, _me.RunNow, 0.8f) : _me.walkSpeed;
        }

        // ------------------------------------------------------------------ places

        static IEnumerable<Target> TownTargets()
        {
            if (Isle == null) yield break; foreach (var t in OpenedTargets()) yield return t; foreach (var p in Town.Town.One.Plan.places) yield return new Target { name = p.name, kind = "place", point = TownAt(p.at), alias = (p.alias + " " + p.name + " town").ToLowerInvariant() };
            foreach (var t in DeepTargets()) yield return t; foreach (var t in SkyTargets()) yield return t; foreach (var t in SeaTargets()) yield return t;
            foreach (var (name, at, alias) in Quarters) yield return new Target { name = name, kind = "place", point = TownAt(at), alias = alias };
            // the big land: its towns, the ferries' piers, and whatever has been found out there
            foreach (var t in Together.World.BigLand.Towns) yield return new Target { name = t.name, kind = "place", point = TownAt(new Vector2(-t.at.x, -t.at.z)), alias = (t.name + " town village").ToLowerInvariant() };
            foreach (var t in PierTargets()) yield return t;
            foreach (var f in Together.World.Finds.Found) if (f.kind != Together.World.Finds.Kind.Station && f.kind != Together.World.Finds.Kind.Town) yield return new Target { name = f.name, kind = "place", point = f.name == Together.World.SkyTown.Name ? Together.World.SkyTown.LandingAt : Together.World.DeepDoor.Holds(f.at) ? Together.World.Shrines.All.Find(s => s.under)?.Foot ?? f.at : TownAt(new Vector2(-f.at.x, -f.at.z)), alias = f.name.ToLowerInvariant() };
        }
        static readonly (string name, Vector2 at, string alias)[] Quarters = { ("the sea front", new Vector2(330, 1640), "beach sand seaside promenade sea"), ("the canal quarter", new Vector2(-262, 1030), "canals canal houses") };
        static TownPlan.Place Nearest(Vector2 p, out float d) { TownPlan.Place b = null; d = 1e9f; foreach (var q in Town.Town.One.Plan.places) { float e = (q.at - p).magnitude; if (e < d) { d = e; b = q; } } return b; }
        static string Quarter(Vector2 p)
        {
            string far = Together.World.Lie.Words(p); if (far != null) return far;
            if (Mathf.Abs(p.x + 560) < 150 && p.y > 380 && Isle.At(p) < TownPlan.Sea) return "on the lagoon"; if (TownPlan.Shore(p) < 0) return "out at sea";
            if (p.x > -100 && p.y > 1400) return "by the beach"; if (p.x > -450 && p.y > 720 && p.y < 1400) return "in the canal quarter"; if (p.x > -450) return "in the fields outside your street"; if (p.y > 1640) return "in the old town on the hill"; if (p.y > 520) return "in the middle of town"; return "by the harbor";
        }
        /// <summary>Where a spot of the town is, in words; null if it isn't in the town.</summary>
        static string TownWhere(Vector3 w)
        {
            string deep = DeepWhere(w); if (deep != null) return deep; if (!InTown(w)) return null; var p = PlanDoc.Plan(w); string q = Quarter(p); if (HarborWhere(w) is string harbor) return $"{harbor}, {q}"; var (n, d) = PlacesNear(w).First(); return d < 14 ? $"at {n}, {q}" : d < 300 ? $"{q}, {(d < 90 ? "near" : $"{d:0} m from")} {n}" : q;
        }
        /// <summary>Whose day it is, what gift she carries, and the shrine she can see from here.</summary>
        static string MakersLine(Vector3 me)
        {
            var d = Together.World.Makers.Today; string s = $" It is {d.day}, the day of {d.name} (a week has eight days, one for each Maker; a day is an hour)."; if (Together.World.Gifts.Carried(out float min) is Together.World.Makers.Maker g) s += $" You carry {g.Of} gift for another {min:0} minutes: {g.does}";
            if (Together.World.Shrines.Near(me, 90f) is Together.World.Shrines.Shrine q) s += $" {char.ToUpperInvariant(q.name[0]) + q.name.Substring(1)} is {Vector3.Distance(q.at, me):0} m from you: {q.maker.name} likes {q.maker.likes} (leave_at_shrine){(Vector3.Distance(q.at, me) < 14f && Together.World.Telling.Words(q) is string cut ? $"; cut into it you read: \"{cut}\"" : "")}."; return s;
        }
        string TownLine()
        {
            if (Isle == null || _me.Aboard != null) return ""; var me = _me.transform.position; var p = PlanDoc.Plan(me);
            if (!InTown(me)) return "Beyond your street lies a whole island town with no cars: the canals, the beach and the big wheel, the towers, the old town, the harbor, the lighthouse, the balloon field, trams, boats and cable cars (walk_to any of them by name; it is a long walk).\n";
            var near = PlacesNear(me).Take(8).Select(q => $"{q.name} ({q.d:0} m)");
            string air = Together.World.Weather.Said(me); if (Together.World.Lie.Wild(p)) return $"You are out in the big land beyond the city, {Quarter(p)}{(air != null ? "; " + air : "")}.{(Together.World.Gather.About(me) is string ripe ? " Ripe near you, for you to gather: " + ripe + "." : "")}{MakersLine(me)} Home is {(StreetDoc.Home is var hm ? (new Vector2((hm.x0 + hm.x1) / 2, (hm.y0 + hm.y1) / 2) - p).magnitude / 1000f : 0):0.0} km away (walk_to the front gate). Places near: " + string.Join(", ", near.Take(6)) + " (walk_to any place by its name, near or far).\n" + Together.World.Telling.Known + "\n";
            return "You are out in the town. Places near here you can walk_to: " + string.Join(", ", near) + ", or home: the front gate.\n" + Together.World.Telling.Known + "\n";
        }

        // ------------------------------------------------------------------ trams, boats and cable cars

        static float HullTo(Craft c, Vector3 p) { float best = 1e9f; foreach (var col in c.GetComponentsInChildren<Collider>()) if (col.enabled && (col is BoxCollider || col is MeshCollider m && m.convex)) best = Mathf.Min(best, Vector3.Distance(Flat(col.ClosestPoint(p + Vector3.up * (c.transform.position.y - p.y))), Flat(p))); return best < 1e8f ? best : Flat(c.transform.position - p).magnitude; }

        /// <summary>Waits at the stop for the next one. Null: none, and why.</summary>
        async Task<(Craft c, string why)> WaitForOne(Craft like)
        {
            if (like is WheelCabin)
            {
                for (int i = 0; i < 40; i++) { var c = Craft.ByKey.Values.OfType<WheelCabin>().Where(x => x != null && x.Wait() == null && x.High < 0.3f).OrderBy(x => x.High).FirstOrDefault(); if (c != null) return Flat(c.transform.position - _me.transform.position).magnitude < 14 ? (c, (string)null) : (null, "the big wheel isn't near you: walk_to it first"); await Wait(1f); } return (null, "no cabin came down");
            }
            if (!(like is Round r)) return (like, null); var me = _me.transform.position; if (r.Wait() == null && HullTo(r, me) < 6f) return (r, null);
            int stop = -1; float bd = 1e9f; TownRoute way = null; foreach (var o in Craft.ByKey.Values.OfType<Round>().Where(x => x != null && x.label == r.label).Select(x => x.route).Distinct()) for (int i = 0; i < o.stops.Count; i++) { float d = Flat(o.At(o.stops[i].s) - me).magnitude; if (d < bd) { bd = d; stop = i; way = o; } }
            if (bd > 25 && r.Ship) return (null, $"the nearest pier of the sea ferries is at {way.stops[stop].name}, {bd:0} meters off: take_ferry goes wherever they go, by yourself"); if (bd > 25) return (null, $"the nearest stop of the {r.label} is {way.stops[stop].name}, {bd:0} meters off: walk_to it first, then get_aboard");
            // (trams and boats keep the clock's time, whatever the game's own is doing: so does the waiting for one)
            float began = Time.unscaledTime; while (Time.unscaledTime - began < 280f) { var c = Craft.ByKey.Values.OfType<Round>().FirstOrDefault(x => x != null && x.route == way && x.AtStop == stop && x.Wait() == null); if (c != null) return (c, null); _lookPoint = way.At(way.stops[stop].s - 15) + Vector3.up; await Wait(0.5f); if (_me.Aboard != null) return (null, "you are aboard already"); if (Flat(way.At(way.stops[stop].s) - _me.transform.position).magnitude > 45f) return (null, $"you left the stop before a {r.label} came"); }
            return (null, $"no {r.label} came");
        }

        int _offAt = -1; string _wordsAt;
        string GetOffAt(string where)
        {
            if (!(_me.Aboard is Round r)) return null; where = where.Trim().ToLowerInvariant(); int i = where.Length < 2 || where.StartsWith("next") ? -2 : r.route.stops.FindIndex(s => s.name.ToLowerInvariant().Contains(where) || where.Contains(s.name.ToLowerInvariant().Replace("the ", "")));
            if (i == -1) return $"the {r.label} doesn't stop at \"{where}\": it stops at {string.Join(", ", r.route.stops.Select(s => s.name))}"; _offAt = i == -2 ? r.route.NextStop(r.Place) : i; return $"you will get off at {r.route.stops[_offAt].name}";
        }
        void RoundTick(Round r)
        {
            if (_offAt < 0 || r.AtStop != _offAt || r.NotOff() != null) return; if (r.Under && _tube == null) { var at = _offAt; _offAt = -1; _tube = new Tube { train = r, step = At.Out, follow = _follow, name = r.route.stops[at].name, to = Together.World.Deep.Stations.FirstOrDefault(q => q.name == r.route.stops[at].name), since = Time.time }; return; } string n = r.route.stops[_offAt].name; if (_me.Disembark(out _)) { _offAt = -1; _yaw = _me.Yaw; Observe($"You got off the {r.label} at {n}. You are {StreetWhere(_me.transform.position)}", 1); }
        }

        float _steerUntil; Vector3 _steerTo; bool _steerSpot; int _steerDir;
        async Task<string> DoSteer(JObject a)
        {
            var c = _me.Aboard; if (!(c is Round) && !(c is RowBoat) && !(c is Together.Ships.SmallCraft)) return c is Together.Ships.Ship ? "ship_sail and ship_go sail a ship" : c is Balloon ? "use fly_balloon" : "you aren't in anything you can steer (get_aboard first)";
            string what = ((string)a["do"] ?? "go").ToLowerInvariant(), to = ((string)a["towards"] ?? "").Trim().ToLowerInvariant(); if (what.Contains("let") || what.Contains("leave")) { if (_me.AtHelm) _me.LeaveSpot(); _steerUntil = 0; return $"you let go of the controls; {(c is Round ? "it finds its own way again" : "it drifts to a stop")}"; }
            if (!_me.AtHelm) { if (c.Steered) return "somebody else has the controls"; if (_me.AboardSpot >= 0) _me.LeaveSpot(); _me.TakeSpot(c.HelmSpot); } if (what.Contains("ring") || what.Contains("bell")) { (c as Round)?.Bell(); return "you rang the bell"; }
            float sec = Mathf.Clamp(float.TryParse(((string)a["seconds"] ?? "").Trim(), out float v) ? v : 20, 3, 90); _steerDir = what.Contains("stop") ? 0 : what.Contains("back") ? -1 : 1; _steerSpot = false; _steerTo = Vector3.zero;
            if (c is RowBoat) { if (to.Length == 0 && _steerDir != 0) _steerTo = c.transform.forward; else if (to.StartsWith("north")) _steerTo = Vector3.back; else if (to.StartsWith("south")) _steerTo = Vector3.forward; else if (to.StartsWith("east")) _steerTo = Vector3.left; else if (to.StartsWith("west")) _steerTo = Vector3.right; else if (to.Length > 0) { var t = Find(to); if (t == null) return $"you don't know where {to} is"; _steerTo = t.point; _steerSpot = true; } }
            _steerUntil = Time.time + sec; var from = c.transform.position; await Wait(Mathf.Min(sec, 20), true); float went = Vector3.Distance(from, c.transform.position); string s = c.Whereabouts(); return _steerDir == 0 ? $"you stopped the {c.label}" : $"you {(c is RowBoat ? "rowed" : "drove")} {went:0} metres" + (c is Round && s != null ? "; " + s : went < 2 ? "; something is in the way" : "");
        }
        void SteerTick(Craft c)
        {
            if (Time.time > _steerUntil) { _me.aiHelm = Vector3.zero; return; }
            if (c is Round) _me.aiHelm = c.transform.forward * _steerDir; else { var d = _steerSpot ? Flat(_steerTo - c.transform.position) : _steerTo; if (_steerSpot && d.magnitude < 3) _steerUntil = 0; _me.aiHelm = _steerDir > 0 ? d.normalized : Vector3.zero; }
        }

        // ------------------------------------------------------------------ the sea

        static bool DeepWater(Vector2 p, float by = 1.75f)
        {
            if (Isle == null) return false; float g = Isle.At(p); if (!Together.World.Lie.Wild(p)) return g < TownPlan.Sea - by;
            // (out on the big land: its lakes and rivers lie as high as the land does; nobody swims in the fire mountain's)
            return Together.World.Water.At(PlanDoc.World(p.x, p.y, g + 0.02f), out float top, out _) && top - g > by && !Together.World.FireMountain.OverHot(-p.x, -p.y, out _);
        }
        /// <summary>Dry ground to climb out on, of today's island or of the big land.</summary>
        static bool Bank(Vector2 p)
        {
            if (Isle == null || !Together.World.FarWays.Plain(Isle, p)) return false; float g = Isle.At(p); return Together.World.Lie.Wild(p) ? !Together.World.Water.At(PlanDoc.World(p.x, p.y, g + 0.02f), out float top, out _) || top < g - 0.1f : g > TownPlan.Sea + 0.1f;
        }
        static Vector2? Look(Vector2 from, float far, System.Func<Vector2, bool> good) { for (float r = 1; r <= far; r += r < 20 ? 1 : 4) for (int k = 0; k < 24; k++) { var p = from + new Vector2(Mathf.Cos(k * Mathf.PI / 12), Mathf.Sin(k * Mathf.PI / 12)) * r; if (good(p)) return p; } return null; }
        bool AtSea => InWater && PoolOf(_me.transform.position) == null;
        bool SeaNear(float far) => Isle != null && InTown(_me.transform.position) && Look(PlanDoc.Plan(_me.transform.position), far, p => DeepWater(p)) != null;

        async Task<string> SeaSwim(string how)
        {
            var me = PlanDoc.Plan(_me.transform.position); var to = Look(me, 130, p => DeepWater(p)); if (to == null) return "there is no deep water near you (walk_to the beach, the sea front or a canal first)"; if (_me.OnRide) StopRiding(); if (_me.Seated) _me.StandUp();
            _inPool = null; _strokes = new Queue<Stroke>(); _strokeFor = 0; void Via(Vector2 a, Vector2 b) { int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 12)); for (int i = 1; i <= n; i++) { var p = Vector2.Lerp(a, b, i / (float)n); _strokes.Enqueue(new Stroke { to = PlanDoc.World(p.x, p.y, TownPlan.Sea) }); } }
            Via(me, to.Value); var at = to.Value; int more = how.Contains("length") || how.Contains("far") ? 4 : 2; for (int i = 0; i < more; i++) { for (int k = 0; k < 20; k++) { var p = at + Random.insideUnitCircle * 18; if (!DeepWater(p) || TownPlan.Shore(p) < -90 && !Together.World.Lie.Wild(p)) continue; Via(at, p); at = p; break; } } if (how.Contains("dive")) _strokes.Enqueue(new Stroke { to = PlanDoc.World(at.x + 4, at.y, TownPlan.Sea), dive = true });
            float began = Time.time; while (_strokes != null && Time.time - began < 100f) await Task.Yield(); _bored = Mathf.Max(0f, _bored - 0.4f); return InWater ? "you are swimming in " + (Together.World.BigLand.LakeAt(_me.transform.position.x, _me.transform.position.z) is Together.World.BigLand.Lake lake && !string.IsNullOrEmpty(lake.name) ? lake.name : Quarter(PlanDoc.Plan(_me.transform.position)) == "on the lagoon" ? "the lagoon" : TownPlan.Shore(PlanDoc.Plan(_me.transform.position)) > 20 ? "a canal" : "the sea") + ". Swim again, or get_out_of_water" : "you didn't manage to get into the water";
        }
        /// <summary>Dry where she stands: on the bank, or on something that stands in the water (a pier, a quay's steps).</summary>
        bool HighAndDry()
        {
            if (_me.Swimming || _me.ClimbingOut || InWater) return false; var at = _me.transform.position; var p = PlanDoc.Plan(at);
            return Bank(p) || at.y > Isle.At(p) + 0.5f && !(Together.World.Water.At(at, out float top, out _) && top > at.y - 0.02f);
        }
        async Task<bool> OutOfSea()
        {
            if (Isle == null) return !_me.Swimming;
            for (int tries = 0; tries < 4; tries++)
            {
                var me = PlanDoc.Plan(_me.transform.position); int skip = tries * 5; var to = Look(me, 400, p => Bank(p) && skip-- <= 0); if (to == null) return false; var over = to.Value + (to.Value - me).normalized * 1.2f; _inPool = null; _strokes = new Queue<Stroke>(); _strokeFor = 0; int n = Mathf.Max(1, Mathf.CeilToInt((over - me).magnitude / 12)); for (int i = 1; i <= n; i++) { var p = Vector2.Lerp(me, over, i / (float)n); _strokes.Enqueue(new Stroke { to = PlanDoc.World(p.x, p.y, 0), climb = true }); }
                float began = Time.time, far = 14 * n + 4; while (Time.time - began < far) { if (HighAndDry()) { _strokes = null; _me.aiMove = Vector3.zero; _me.aiRise = 0; return true; } if (_strokes == null) break; await Task.Yield(); }
            }
            // (out of the water after all, if only just: nothing dry could be reached from here)
            _strokes = null; return !_me.Swimming && !_me.ClimbingOut && !InWater;
        }

        // ------------------------------------------------------------------ for checking (-tg-ai-townprobe)

        static bool _probing;
        IEnumerator TownProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true;
            int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[TownAi] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale) && Time.time - t0 < 90) yield return null; yield return new WaitForSeconds(5); Application.targetFrameRate = 120; Time.timeScale = 3; Time.maximumDeltaTime = 0.05f; _named.Clear();
            bool traceWalks = System.Environment.GetCommandLineArgs().Contains("-tg-ai-trace"); float tracedAt = 0;
            void Trace() { if (!traceWalks || Time.time < tracedAt) return; tracedAt = Time.time + 4f; var p = _me.transform.position; Debug.Log($"[TownAi]   {Time.time:0} s: at {PlanDoc.Plan(p)} {p.y:0.00}, corner {_corner} of {(_corners != null ? _corners.Length : 0)}{(_corners != null && _corner < _corners.Length ? $" (to ({PlanDoc.Plan(_corners[_corner]).x:0.0}, {PlanDoc.Plan(_corners[_corner]).y:0.0}) {_corners[_corner].y:0.0})" : "")}, moving {_me.aiMove}, facing {_yaw:0}{(InWater ? ", in water" : "")}{(_me.Swimming ? ", swimming" : "")}{(_me.Airborne ? ", in the air" : "")}{(_me.Aboard != null ? ", aboard" : "")}{(_hop != null ? ", jumping the " + _hop.name : "")}{(_strokes != null ? ", strokes " + _strokes.Count : "")}, stuck {_stuckFor:0.0}"); }
            IEnumerator Try(string name, JObject a, float limit, System.Action<string> done) { var job = Do(name, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < limit) { Trace(); yield return null; } string r = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; b = Time.time; while (_corners != null && Time.time - b < limit) { Trace(); yield return null; } done(r); }
            float hb = Time.time; while ((_hopFinding != null || _hopLinks.Count == 0) && Time.time - hb < 120) yield return null;
            string said = ""; void Keep(string s) => said = s; var sw = new System.Diagnostics.Stopwatch();
            // (how many stretches of a way go over a bridge, and how many of those go across it instead of along it)
            int Across(Vector3[] way, out int over)
            {
                over = 0; int wrong = 0; if (way == null) return 0;
                for (int i = 1; i < way.Length; i++)
                {
                    Vector2 p = PlanDoc.Plan(way[i - 1]), q = PlanDoc.Plan(way[i]); float len = (q - p).magnitude; if (len < 0.01f) continue; var dir = (q - p) / len; bool on = false, across = false;
                    for (float u = 0; u <= len; u += 0.5f) { var c = p + dir * u; foreach (var b in Town.Town.One.Plan.bridges) { float l = (b.b - b.a).magnitude; if (l < 2) continue; var d = (b.b - b.a) / l; float t = Vector2.Dot(c - b.a, d), off = Mathf.Abs((c - b.a).x * d.y - (c - b.a).y * d.x); if (t > 0.7f && t < l - 0.7f && off < b.w / 2 + 0.2f) { on = true; if (Mathf.Abs(Vector2.Dot(dir, d)) < 0.8f) across = true; } } }
                    if (on) over++; if (across) wrong++;
                }
                return wrong;
            }
            // only the canal bridge (a quick look): over its steps, and once more straight after a jump
            if (System.Environment.GetCommandLineArgs().Contains("-tg-ai-bridge"))
            {
                for (int go = 0; go < 4; go++)
                {
                    Time.timeScale = go % 2 == 0 ? 1 : 3; _me.Warp(PlanDoc.World(-312, 738, 0.1f)); yield return new WaitForSeconds(1); if (go > 1) { _me.JumpNow(); yield return new WaitForSeconds(1.5f); }
                    var cc = _me.GetComponent<CharacterController>(); string was = $"steps up to {cc.stepOffset:0.00} m, {(cc.isGrounded ? "on the ground" : "in the air")}"; yield return Try("walk_to", new JObject { ["target"] = "Lily Quay" }, 40, Keep); var e = PlanDoc.Plan(_me.transform.position);
                    Say(e.y > 755, $"over the bridge (time x{Time.timeScale:0}{(go > 1 ? ", after a jump" : "")}): at {e} {_me.transform.position.y:0.00}, {was}"); if (_walk != null) { var w = _walk; _walk = null; _corners = null; _me.aiMove = Vector3.zero; w.TrySetResult("the test goes on"); } yield return new WaitForSeconds(0.5f);
                }
                Time.timeScale = 1; Debug.Log("[TownAi] done: " + (bad == 0 ? "everything as it should be" : bad + " wrong")); yield break;
            }
            // only the flying bicycle: there and back through the air
            if (System.Environment.GetCommandLineArgs().Contains("-tg-ai-swallow"))
            {
                Time.timeScale = 1; var big = StreetDoc.Home; _me.Warp(PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.3f)); yield return new WaitForSeconds(2);
                var put = _me.transform.position + _me.transform.right * 2f; if (Physics.Raycast(put + Vector3.up * 3, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) put = gh.point;
                string key = HouseLayout.NewKey(); HouseLayout.Apply(new HouseLayout.State { key = key, id = "bike_swallow", present = true, pos = put, rot = Quaternion.identity }, true); yield return new WaitForSeconds(1);
                if (!System.Environment.GetCommandLineArgs().Contains("-tg-ai-wings")) foreach (var to in new[] { "the old bridge", "the front gate" })
                {
                    yield return Try("ride", new JObject { ["thing"] = "flying bicycle" }, 40, Keep); Debug.Log($"[TownAi] \"{said}\""); var ride = _me.Riding; if (ride == null) { Say(false, "not on it"); break; }
                    var t = Find(to); var from = _me.transform.position; float b = Time.time, high = 0, n = 0, air = 0; var job = Do("walk_to", new JObject { ["target"] = to });
                    while ((!job.IsCompleted || _corners != null) && Time.time - b < 220) { if (ride != null) { high = Mathf.Max(high, ride.Gap); n++; if (ride.InAir) air++; } yield return null; }
                    float far = Flat(_me.transform.position - t.point).magnitude; Say(far < 4f && high > 12f && !_me.Flying, $"to {to}, {Flat(t.point - from).magnitude:0} m off, in {Time.time - b:0} s: \"{(job.IsCompleted ? job.Result : "(still going)")}\", ended {far:0.0} m from it, up to {high:0} m high, {100 * air / Mathf.Max(1, n):0}% of the way in the air");
                    yield return Try("get_off", new JObject(), 80, Keep); Say(_me.Riding == null && ride.Gap < 0.3f, $"\"{said}\", it stands {ride.Gap:0.00} m over the ground");
                }
                {      // and on wings
                    var at = _me.transform.position + _me.transform.forward * 3f; if (Physics.Raycast(at + Vector3.up * 3, Vector3.down, out var wh, 9f, ~0, QueryTriggerInteraction.Ignore)) at = wh.point;
                    string wk = HouseLayout.NewKey(); HouseLayout.Apply(new HouseLayout.State { key = wk, id = "wings_dark", present = true, pos = at, rot = Quaternion.identity }, true); yield return new WaitForSeconds(9);
                    yield return Try("wear_wings", new JObject { ["which"] = "dark angel wings" }, 40, Keep); Say(_me.Worn != null, $"\"{said}\"");
                    var t = Find("the old bridge"); var from = _me.transform.position; float b = Time.time, high = 0; var job = Do("walk_to", new JObject { ["target"] = "the old bridge" });
                    while (_me.Worn != null && (!job.IsCompleted || _corners != null) && Time.time - b < 220) { high = Mathf.Max(high, _me.FlyGap); yield return null; }
                    float far = Flat(_me.transform.position - t.point).magnitude; Say(far < 4f && high > 12f && !_me.Winging, $"on wings, {Flat(t.point - from).magnitude:0} m in {Time.time - b:0} s: \"{(job.IsCompleted ? job.Result : "(still going)")}\", ended {far:0.0} m from it, up to {high:0} m high");
                    yield return Try("wear_wings", new JObject { ["which"] = "off" }, 80, Keep); Say(_me.Worn == null, $"\"{said}\"");
                }
                Debug.Log("[TownAi] done: " + (bad == 0 ? "everything as it should be" : bad + " wrong")); yield break;
            }
            // (-tg-ai-jumps: only the jumping, without the long walks before it)
            bool jumpsOnly = System.Environment.GetCommandLineArgs().Contains("-tg-ai-jumps"), backOnly = System.Environment.GetCommandLineArgs().Contains("-tg-ai-back");
            if (backOnly) { _me.Warp(Find("Lily Quay").point + Vector3.up * 0.3f); yield return new WaitForSeconds(2); }      // (-tg-ai-back: only the long walk home from the far quay)
            if (!jumpsOnly) foreach (var (to, limit) in backOnly ? new[] { ("the front gate", 700f) } : new[] { ("Lily Quay", 700f), ("the front gate", 700f) })
            {
                sw.Restart(); var t = Find(to); long ms = sw.ElapsedMilliseconds; var at = _me.transform.position; float b = Time.time;
                { var planned = t != null ? TownWay(at, t.point, out _) : null; int wrong = Across(planned, out int over); Say(planned != null && wrong == 0, $"the way to {to} ({(planned != null ? planned.Length : 0)} corners) goes over a bridge in {over} stretches, and across one sideways in {wrong}"); }
                yield return Try("walk_to", new JObject { ["target"] = to }, limit, Keep); float far = t == null ? -1 : Flat(_me.transform.position - t.point).magnitude; Say(t != null && far < 3f, $"walked to {to}: \"{said}\", {_wayLong:0} m in {Time.time - b:0} s, ended {far:0.0} m from it, {StreetWhere(_me.transform.position)}, stuck {_stuckFor:0.0} ({ms} ms to find)");
                if (far > 3) { var e = _me.transform.position; Debug.Log($"[TownAi] she is at {PlanDoc.Plan(e)} {e.y:0.0}, from {PlanDoc.Plan(at)}"); }
            }
            {      // (the bridge at (-300, 762) comes down onto the quay she walks along: its ramp lies across her path, a wall down each side. The way goes round its foot)
                var north = TownAt(new Vector2(-306, 774)); var south = TownAt(new Vector2(-306, 752)); var round = TownWay(north, south, out _); int wrong = Across(round, out int over); float len = 0; if (round != null) for (int i = 1; i < round.Length; i++) len += Vector3.Distance(round[i - 1], round[i]);
                Say(round != null && wrong == 0 && over == 0 && len < 40f, $"along the quay past the foot of a bridge: {(round == null ? "no way" : $"{len:0} m in {round.Length} corners ({string.Join(" ", round.Select(c => $"({PlanDoc.Plan(c).x:0},{PlanDoc.Plan(c).y:0})"))}), over the bridge in {over} stretches, across it in {wrong}")}");
                float tw = Time.timeScale; Time.timeScale = 3; _me.Warp(north + Vector3.up * 0.3f); yield return new WaitForSeconds(1.5f);
                var spot = new Target { name = "a spot down the quay", kind = "place", point = south }; var job = WalkTo(spot, 1.2f); float b0 = Time.time; while (!job.IsCompleted && Time.time - b0 < 60) { Trace(); yield return null; }
                Say(job.IsCompleted && Flat(_me.transform.position - south).magnitude < 2.5f && !InWater && Time.time - b0 < 25f, $"and walked it: \"{(job.IsCompleted ? job.Result : "(still going)")}\" in {Time.time - b0:0.0} s, ended {Flat(_me.transform.position - south).magnitude:0.0} m from the spot{(InWater ? ", IN THE WATER" : "")}"); if (!job.IsCompleted) { var w = _walk; _walk = null; _corners = null; _me.aiMove = Vector3.zero; w?.TrySetResult("the test goes on"); }
                // (and the bridge at (-300, 890), whose foot fills a quay one square wide: no way in front of it, so round the end of the foot)
                north = TownAt(new Vector2(-306, 902)); south = TownAt(new Vector2(-306, 878)); round = TownWay(north, south, out _); wrong = Across(round, out over); len = 0; if (round != null) for (int i = 1; i < round.Length; i++) len += Vector3.Distance(round[i - 1], round[i]);
                Say(round != null && wrong == 0 && len < 40f, $"along a narrow quay past the foot of a bridge: {(round == null ? "no way" : $"{len:0} m in {round.Length} corners ({string.Join(" ", round.Select(c => $"({PlanDoc.Plan(c).x:0.0},{PlanDoc.Plan(c).y:0.0})"))}), across the bridge in {wrong}")}");
                _me.Warp(north + Vector3.up * 0.3f); yield return new WaitForSeconds(1.5f); spot = new Target { name = "a spot down the narrow quay", kind = "place", point = south }; job = WalkTo(spot, 1.2f); b0 = Time.time; while (!job.IsCompleted && Time.time - b0 < 60) { Trace(); yield return null; }
                Say(job.IsCompleted && Flat(_me.transform.position - south).magnitude < 2.5f && !InWater && Time.time - b0 < 25f, $"and walked it: \"{(job.IsCompleted ? job.Result : "(still going)")}\" in {Time.time - b0:0.0} s, ended {Flat(_me.transform.position - south).magnitude:0.0} m from the spot{(InWater ? ", IN THE WATER" : "")}"); if (!job.IsCompleted) { var w = _walk; _walk = null; _corners = null; _me.aiMove = Vector3.zero; w?.TrySetResult("the test goes on"); } Time.timeScale = tw;
            }
            if (backOnly) { Debug.Log(bad == 0 ? "[TownAi] done: everything as it should be" : $"[TownAi] done: {bad} wrong"); yield break; }
            { Time.timeScale = 1; _me.Warp(PlanDoc.World(19, 22, 0.1f)); yield return new WaitForSeconds(1); Debug.Log("[TownAi]" + HopWords() + " outside " + Ride.Outside(_me.transform.position)); foreach (var h in HopsNear()) Debug.Log($"[TownAi]   {(h.onto ? "onto" : "over")} the {h.name} ({h.thing.name}): {h.high:0.00} m high, from {h.from} to {h.to}");
              // (the bench along the terrace's wall, four meters from her: to a side of it that she can jump from, and up)
              { Survey(out _, out var every, false); var seats = every.Where(q => q.kind == "seat" && q.placed == null && q.col != null).ToList(); Debug.Log("[TownAi] the house's seats she knows: " + string.Join(", ", seats.Select(q => q.name + " = " + q.col.name))); Say(seats.Count > 3 && !seats.Any(q => q.col.name.StartsWith("ToiletRoll")), $"{seats.Count} seats of the house's own, and the toilet roll is not one of them"); }
              Perception(); float floor = _me.transform.position.y; yield return Try("jump", new JObject { ["how"] = "onto", ["thing"] = "balcony bench" }, 60, Keep); { var cushion = FindObjectsByType<Collider>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Balcony_BenchCushion"); float seat = cushion != null ? cushion.bounds.max.y : floor + 0.52f, up = _me.transform.position.y - floor;
                Say(said.Contains("standing on it") && Mathf.Abs(_me.transform.position.y - 0.03f - seat) < 0.08f, $"\"{said}\", {up:0.00} m above the terrace's floor (its seat is {seat - floor + 0.03f:0.00} m up: on the seat, not on its pillows or its back)"); } yield return new WaitForSeconds(1);
              // (and something indoors that she is nowhere near: in through the terrace door to the sofa, and up onto a seat of it.
              // Under both of its names, the piece of furniture ("corner sofa") and the cushion she sits on ("sofa"); the second
              // time from right beside it, where the nearest part of it may be an arm)
              { Vector3 beside = default; bool began = false;
                foreach (string sofa in new[] { "corner sofa", "sofa" })
                {
                    if (sofa == "sofa") { if (!began) { Say(false, "no spot beside the sofa to try its other name from"); break; } _me.Warp(beside + Vector3.up * 0.1f); yield return new WaitForSeconds(1); }
                    Perception(); _hopLast = null; yield return Try("jump", new JObject { ["how"] = "onto", ["thing"] = sofa }, 90, Keep); if (_hopLast != null) { beside = _hopLast.from; began = true; }
                    // (she is to be standing on the sofa itself: a seat of it where one can be landed on. On the sofa as the house is
                    // built none can: the coffee table stands in the middle of its U, there are throw pillows on the two end seats, and
                    // her map has the whole sofa cut out as one block. Then it is its arm, which is as wide as a low wall.)
                    HopUnder(_me.transform.position + Vector3.up * 0.3f, 0.7f, out var under); string on = under.collider != null ? HopWhole(under.collider.name) : "nothing";
                    Say(said.Contains("standing on it") && on.StartsWith("Sofa_", System.StringComparison.Ordinal), $"onto the \"{sofa}\": \"{said}\", standing on its {on} at height {_me.transform.position.y:0.00} ({(on.StartsWith("Sofa_Seat", System.StringComparison.Ordinal) ? "a seat" : "not a seat")}), in the {RoomOf(_me.transform.position)}"); yield return new WaitForSeconds(1);
                } }
              _me.Warp(PlanDoc.World(19, 22, 0.1f)); yield return new WaitForSeconds(1);
              yield return Try("jump", new JObject { ["how"] = "over", ["thing"] = "railing" }, 25, Keep); Say(PlanDoc.Plan(_me.transform.position).y > 22.8f && said.Contains("on your feet"), $"\"{said}\", at {PlanDoc.Plan(_me.transform.position)}"); yield return new WaitForSeconds(1);
              _me.Warp(PlanDoc.World(20.2f, 22, 0.1f)); yield return new WaitForSeconds(1); yield return Try("jump", new JObject { ["how"] = "dive over", ["thing"] = "railing" }, 25, Keep); Say(PlanDoc.Plan(_me.transform.position).y > 22.8f, $"and again: \"{said}\", at {PlanDoc.Plan(_me.transform.position)}"); yield return new WaitForSeconds(4);
              // (from the lawn the terrace is up a step with its railing on top: too high from this side. With a way round through the house she takes it; with the front door locked there is none, and she is told so)
              var round = new UnityEngine.AI.NavMeshPath(); bool way = UnityEngine.AI.NavMesh.SamplePosition(_me.transform.position, out var l0, 1f, UnityEngine.AI.NavMesh.AllAreas) && UnityEngine.AI.NavMesh.SamplePosition(PlanDoc.World(19, 22, 0.05f), out var l1, 1f, UnityEngine.AI.NavMesh.AllAreas) && UnityEngine.AI.NavMesh.CalculatePath(l0.position, l1.position, UnityEngine.AI.NavMesh.AllAreas, round) && round.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
              yield return Try("jump", new JObject { ["how"] = "onto", ["thing"] = "balcony bench" }, 150, Keep); Say(way ? said.Contains("standing on it") || said.Contains("you have set off") : said.Contains("can't get to a side"), $"from the lawn below it ({(way ? "there is a way round through the house" : "no way round: the front door is locked")}): \"{said}\", at height {_me.transform.position.y:0.00}"); }
            if (jumpsOnly) { Debug.Log(bad == 0 ? "[TownAi] done: everything as it should be" : $"[TownAi] done: {bad} wrong"); yield break; }
            Time.timeScale = 1; var stop = Find("Market Street"); _me.Warp(stop.point + Vector3.up * 0.3f); yield return new WaitForSeconds(1.5f); Say(StreetWhere(_me.transform.position).Contains("Market Street"), "knows where she is: " + StreetWhere(_me.transform.position)); Debug.Log("[TownAi] " + TownLine().Trim());
            yield return Try("get_aboard", new JObject { ["what"] = "tram" }, 320, Keep); Say(_me.Aboard is Round, $"waited for a tram and got in: \"{said}\""); yield return Try("get_out", new JObject { ["at"] = "Lagoon Side" }, 30, Keep); Debug.Log($"[TownAi] \"{said}\"; {(_me.Aboard != null ? AboardWords() : "not aboard")}"); t0 = Time.unscaledTime; while (_me.Aboard != null && Time.unscaledTime - t0 < 200) yield return null; Say(_me.Aboard == null && StreetWhere(_me.transform.position).Contains("Lagoon Side"), $"got off by herself: {StreetWhere(_me.transform.position)}"); Time.timeScale = 3;
            _me.Warp(PlanDoc.World(-296, 830, 0.1f) + Vector3.left * 0.6f); yield return new WaitForSeconds(1); yield return Try("swim", new JObject { ["how"] = "get in" }, 120, Keep); Say(_me.Swimming, $"into the canal: \"{said}\""); yield return Try("get_out_of_water", new JObject(), 120, Keep); Say(!_me.Swimming && _me.transform.position.y > -0.5f, $"and out: \"{said}\" at {_me.transform.position.y:0.0}");
            _me.Warp(Find("the sea front").point + Vector3.up * 0.3f); yield return new WaitForSeconds(1); yield return Try("swim", new JObject { ["how"] = "dive" }, 200, Keep); Say(_me.Swimming, $"into the sea: \"{said}\" {SwimLine().Trim()}"); yield return Try("get_out_of_water", new JObject(), 200, Keep); Say(!_me.Swimming && !InWater, $"and out onto the beach: \"{said}\" at {_me.transform.position.y:0.0}");
            // out on the big land: off a far shore, and in the lakes up there
            var wet = new List<(string name, Vector2 at)>(); foreach (var line in Together.World.SeaLines.All) foreach (var q in line.piers) if (Together.World.Lie.Wild(-q.foot)) wet.Add(("the shore at " + q.stop, -q.head)); wet = wet.GroupBy(q => q.name).Select(q => q.First()).Take(3).ToList(); foreach (var q in Together.World.BigLand.Lakes.Where(q => !string.IsNullOrEmpty(q.name) && q.deep > 2.6f && !Together.World.FireMountain.OverHot(q.x, q.z, out _)).OrderByDescending(q => q.y).Take(2)) wet.Add((q.name, new Vector2(-q.x, -q.z)));
            foreach (var (name, spot) in wet)
            {
                var bank = Look(spot, 600, Bank); if (bank == null) { Say(false, $"{name}: no bank to stand on within 600 m"); continue; } var stand = PlanDoc.World(bank.Value.x, bank.Value.y, Isle.At(bank.Value) + 0.3f); Together.World.Ground.FirmNow(stand); _me.Warp(stand); yield return new WaitForSeconds(1.5f);
                yield return Try("swim", new JObject { ["how"] = "lengths" }, 200, Keep); Say(_me.Swimming, $"{name}: \"{said}\""); yield return Try("get_out_of_water", new JObject(), 200, Keep); Say(HighAndDry(), $"{name}, and out: \"{said}\" at {_me.transform.position:0.0}");
            }
            var row = RowBoat.All[0]; _me.Warp(PlanDoc.World(PlanDoc.Plan(row.transform.position).x + 2.9f, PlanDoc.Plan(row.transform.position).y, 0.2f)); yield return new WaitForSeconds(1); yield return Try("get_aboard", new JObject { ["what"] = "rowing boat" }, 30, Keep); string in_ = said; yield return Try("steer", new JObject { ["do"] = "go", ["seconds"] = "15" }, 40, Keep); Say(_me.Aboard is RowBoat, $"\"{in_}\"; \"{said}\"");
            Time.timeScale = 1; Debug.Log(bad == 0 ? "[TownAi] done: everything as it should be" : $"[TownAi] done: {bad} wrong");
        }
    }
}
