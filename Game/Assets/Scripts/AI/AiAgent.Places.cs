using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.Ships;
using Together.Town;
using Together.UI;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Every place with a name, out of the one list the console teleports by (UI/Console.World.cs), so that a place that is built is
    /// known to companions too, with nothing to add here: where they can walk to, and where they are. Then the waypoints
    /// the others share, and buying a ship at a yard.
    /// </summary>
    public partial class AiAgent
    {
        static List<Target> _far; static float _farAt = -99f;
        /// <summary>The places beyond the island's own, but for those nobody has found yet.</summary>
        static List<Target> FarTargets()
        {
            if (_far != null && Time.realtimeSinceStartup - _farAt < 20f) return _far;
            _farAt = Time.realtimeSinceStartup;
            return _far = Together.Console.KnownPlaces().Select(p => new Target { name = p.name, kind = "place", point = new Vector3(p.near.x, Mathf.Max(Together.World.Rail.GroundAt(p.near.x, p.near.z), TownPlan.Sea) + 0.05f, p.near.z), alias = (p.name + " " + p.kind).ToLowerInvariant(), exact = p.at }).ToList();
        }
        static Target FarNamed(string what) => FarTargets().FirstOrDefault(t => Bare(t.name) == what);

        /// <summary>The harbor a spot is in, in words ("at Leftover Dock (a harbor with a shipyard)"); null if in none.</summary>
        static string HarborWhere(Vector3 w) => ShipHarbor.Near(w) is ShipHarbor h ? $"at {h.name} ({(h.shipyard ? "a harbor with a shipyard" : "a harbor")})" : null;

        /// <summary>The named places nearest to a spot, the island's own and all the others, each with how far.</summary>
        static IEnumerable<(string name, float d)> PlacesNear(Vector3 w)
        {
            var p = Together.Build.PlanDoc.Plan(w); var had = new HashSet<string>();
            return Town.Town.One.Plan.places.Select(q => (q.name, d: (q.at - p).magnitude)).Concat(FarTargets().Select(t => (t.name, d: Flat(t.point - w).magnitude))).OrderBy(q => q.d).Where(q => had.Add(Bare(q.name)));
        }

        // ------------------------------------------------------------------ waypoints

        readonly HashSet<Waypoint> _wayTold = new HashSet<Waypoint>();
        static string WayName(Waypoint w) => $"{w.from}'s waypoint";
        /// <summary>The waypoints others have shared with everybody (one on a person is that person: walk_to them by name).</summary>
        static IEnumerable<Target> WaypointTargets() => Enumerable.Reverse(Waypoints.All).Where(w => w.from != null && w.person < 0).Select(w => new Target { name = WayName(w), kind = "place", point = w.follow != null ? w.follow.position : w.spot, alias = ("waypoint the waypoint shared waypoint my waypoint your waypoint marker " + w.name).ToLowerInvariant() });
        void WaypointsHeard()
        {
            Waypoints.Hook();      // (a person's game does this from its map on screen; hers has none)
            _wayTold.RemoveWhere(w => !Waypoints.All.Contains(w));
            foreach (var w in Waypoints.All.Where(w => w.from != null && !_wayTold.Contains(w)).ToList())
            {
                _wayTold.Add(w); float d = Flat(w.spot - _me.transform.position).magnitude;
                Observe(w.person >= 0 ? $"{w.from} shared a waypoint with everyone: it is on {w.name}" : $"{w.from} shared a waypoint with everyone: {w.name}, {Off(d)} from you (walk_to \"{WayName(w)}\" takes you there)", 2);
            }
        }
        string WaypointLine()
        {
            var l = Waypoints.All.Where(w => w.from != null && w.person < 0).ToList(); if (l.Count == 0) return ""; var me = _me.transform.position;
            return "Waypoints shared with you: " + string.Join(", ", l.Select(w => $"{WayName(w)} ({w.name}, {Off(Flat((w.follow != null ? w.follow.position : w.spot) - me).magnitude)} away)")) + " (walk_to one by that name).\n";
        }

        // ------------------------------------------------------------------ a ship of one's own

        static IEnumerable<JObject> YardTools() => new[]
        {
            Fn("buy_ship", "Buy a sailing ship of your own, at a harbor that has a shipyard (you go to the board on its shore by yourself if you are in that harbor). " + Shipyard.Said(), ("kind", string.Join(" or ", Shipyard.Hulls.Select(h => h.id))), ("name", "what she is to be called"), ("pay", "'all' now, or 'part' now and the rest out of what her cargo brings")),
        };
        async Task<string> BuyShip(JObject a)
        {
            string A(string k) => ((string)a[k] ?? "").Trim(); var me = _me.transform.position; var hull = Shipyard.Hulls.FirstOrDefault(h => A("kind").ToLowerInvariant().Contains(h.id));
            if (hull == null) return "say which: " + Shipyard.Said();
            var yard = ShipHarbor.Near(me, 60f); if (yard == null || !yard.shipyard) { var next = ShipHarbor.Nearest(me, h => h.shipyard && h.Takes(hull.id)); return next == null ? "no harbor has a shipyard" : $"there's no shipyard here. The nearest that builds a {hull.name.ToLowerInvariant()} is at {next.name}, {Off(ShipHarbor.Flat(next.At, me))} away (walk_to {next.name})"; }
            if (Flat(yard.Shop - me).magnitude > 7f)
            {
                _follow = null; var went = await WalkTo(new Target { name = "the board of " + yard.name, kind = "place", point = yard.Shop }, 2.5f);
                if (Flat(yard.Shop - _me.transform.position).magnitude > 12f) return went + " (buy_ship again when you are there)";
            }
            var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            ShipAsk.Send("newship", new JObject { ["harbor"] = yard.id, ["plan"] = hull.id, ["loan"] = A("pay").ToLowerInvariant().Contains("part"), ["name"] = A("name") }, (ok, said) => done.TrySetResult((ok ? "" : "you couldn't buy her: ") + said));
            for (float t = 0; t < 14f && !done.Task.IsCompleted; t += 0.25f) await Wait(0.25f);
            return done.Task.IsCompleted ? done.Task.Result : "nobody at the yard answered";
        }

        // ------------------------------------------------------------------ the clock

        float _toldAt = -1f;
        /// <summary>What goes before everything she notices, so that she can tell then from now.</summary>
        string Clock()
        {
            float now = Time.realtimeSinceStartup, d = _toldAt < 0 ? 0 : now - _toldAt; _toldAt = now;
            return $"({DateTime.Now:HH:mm:ss}{(d < 1f ? "" : d < 100f ? $", {d:0} seconds later" : $", {Mathf.RoundToInt(d / 60f)} minutes later")}) ";
        }

        // ------------------------------------------------------------------ the test (-tg-ai-placeprobe)

        /// <summary>Every place is known and has a way to it or a reason why not; she walks from the front gate over the bridge to the
        /// dock with the yard, knows it when she stands there, buys a ship, and goes to a shared waypoint.</summary>
        IEnumerator PlaceProbe()
        {
            if (_probing) yield break; _probing = true; Together.Build.HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true;
            int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[Places] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale) && Time.time - t0 < 90) yield return null; yield return new WaitForSeconds(8); Application.targetFrameRate = 120; Time.maximumDeltaTime = 0.05f; _named.Clear();
            var gate = Find("the front gate"); if (gate == null) { Say(false, "no front gate"); yield break; } var from = gate.point;
            foreach (var h in ShipHarbor.All) { var t = Find(h.name); if (t == null) Say(false, h.name + " isn't known"); else if (Bare(t.name) != Bare(h.name)) Say(false, $"{h.name} is taken for {t.name}, {Flat(t.point - h.Shop).magnitude:0} m from it"); }
            var known = FarTargets(); int found = known.Count(t => Find(t.name) != null); Say(known.Count > 20 && found == known.Count, $"{found} of the {known.Count} places on the console's list are known by name");
            int foot = 0, sea = 0; var none = new List<string>(); float slow = 0; string slowest = ""; foreach (var t in known) { var r = Refresh(t); var sw = System.Diagnostics.Stopwatch.StartNew(); var way = TownWay(from, r.point, out var why); float ms = sw.ElapsedMilliseconds; if (ms > slow) { slow = ms; slowest = t.name; } if (way != null) foot++; else if (why != null && why.Contains("over the sea")) sea++; else none.Add(t.name); yield return null; }
            Debug.Log($"[Places] from the front gate: {foot} on foot, {sea} by ferry, no way to {none.Count}: {string.Join(", ", none)}"); Say(slow < 1500, $"the longest she had to think about a way: {slow:0} ms ({slowest})");
            var yard = ShipHarbor.All.Where(h => h.shipyard).OrderBy(h => ShipHarbor.Flat(h.At, from)).First();
            IEnumerator Go(string name, Vector3 at, float limit)
            {
                Time.timeScale = 3; var job = Do("walk_to", new JObject { ["target"] = name }); float b = Time.time, said = 0; yield return new WaitForSeconds(1);
                while ((!job.IsCompleted || _corners != null) && Time.time - b < limit) { if (Time.time > said) { said = Time.time + 15; Debug.Log($"[Places]   {Time.time - b:0} s: {Together.Build.PlanDoc.Plan(_me.transform.position)}, {Flat(at - _me.transform.position).magnitude:0} m to go, corner {_corner} of {_corners?.Length ?? 0}, detours {_detours}"); } yield return null; }
                Time.timeScale = 1; float off = Flat(at - _me.transform.position).magnitude; Say(off < 6f, $"walk_to {name}: \"{(job.IsCompleted ? job.Result : "(still going)")}\", {Time.time - b:0} s, ends {off:0.0} m from it, {_detours} detours; she is {WhereIs(_me.transform.position)}");
            }
            bool near = System.Environment.GetCommandLineArgs().Contains("-tg-ai-bridgeonly"); _me.Warp((near ? TownAt(new Vector2(-470, -18)) : from) + Vector3.up * 0.2f); yield return new WaitForSeconds(2); var goal = Find(yard.name); yield return Go(yard.name, goal.point, 1500);
            _me.Warp(goal.point + Vector3.up * 0.3f); yield return new WaitForSeconds(2); string here = WhereIs(_me.transform.position); Say(here.Contains(yard.name), $"put down there she knows where she is: \"{here}\""); Say(TownLine().Contains(yard.name) || here.Contains(yard.name), TownLine().Trim());
            Together.Cooking.Wallet.Earn(NetGame.Instance.playerName, 3000, "a test"); yield return new WaitForSeconds(1); var buy = Do("buy_ship", new JObject { ["kind"] = "brig", ["name"] = "Probe's Pride", ["pay"] = "all" }); t0 = Time.time; while (!buy.IsCompleted && Time.time - t0 < 90) yield return null; Say(buy.IsCompleted && ShipBook.Mine(ShipBook.Me).Any(), $"buy_ship: \"{(buy.IsCompleted ? buy.Result : "(still busy)")}\"");
            var way0 = Waypoints.OnSpot(goal.point + (from - goal.point).normalized * 60f, "a test spot", false); if (way0 != null) { way0.from = "Mila"; yield return new WaitForSeconds(2); Say(_events.Any(e => e.Contains("shared a waypoint")) || _wayTold.Contains(way0), "she is told of a shared waypoint; " + WaypointLine().Trim()); foreach (var s in new[] { "Mila's waypoint", "the waypoint", "my waypoint" }) Say(Find(s)?.name == WayName(way0), $"\"{s}\" is {Find(s)?.name}"); }
            Say(Clock().Length > 8, "the clock: " + Clock()); yield return new WaitForSeconds(3); Debug.Log("[Places] the clock again: " + Clock());
            Debug.Log("[Places] done: " + (bad == 0 ? "everything as it should be" : bad + " wrong"));
        }
    }
}
