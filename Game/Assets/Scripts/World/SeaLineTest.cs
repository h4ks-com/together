using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-sealinetest: the ferries over the open sea. Deep water all the way and nothing in the way of the ship; no two
    /// ships near each other at any second of the timetable; every pier walked from the shore to its head; a ship boarded
    /// there, its deck walked round, ridden, and left at the next stop; a way on foot from each pier into its country.
    /// Silent; nothing of hers read or saved.</summary>
    public class SeaLineTest : MonoBehaviour
    {
        public static bool Asked() => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-sealinetest") >= 0;
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[SeaTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        /// <summary>Where a way that isn't there breaks off.</summary>
        static string Why(SeaLines.Pier p, Vector2 goal)
        {
            string s = $"; foot ({p.foot.x:0.0}, {p.foot.y:0.0}) own {BigLand.Own(p.foot.x, p.foot.y):0.00}, head ({p.head.x:0.0}, {p.head.y:0.0}) own {BigLand.Own(p.head.x, p.head.y):0.00}"; foreach (float d in new[] { 0f, 3, 6, 12, 25 }) { var q = p.foot + p.toShore * d; s += $"; {d:0} m on ({Ground.Field.At(q.x, q.y):0.0} high): {(Town.Town.One.Land.Route(-q, -goal, null) != null ? "a way" : "none")}, from the head {(Town.Town.One.Land.Route(-p.head, -q, null) != null ? "a way" : "none")}"; } return s;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Finds.TestFresh(); var me = Media.Radio.LocalPlayer(); while (me == null) { yield return null; me = Media.Radio.LocalPlayer(); } NetGame.AutoWalkPaused = true; me.aiDriven = true;
            float t0 = Time.time; while ((!Town.Town.Ready || !Ground.HasBig) && Time.time - t0 < 240) yield return null; yield return new WaitForSeconds(2); var lines = SeaLines.All;
            Say(lines.Count == BigLand.Ferries.Length && lines.Count > 0, $"{lines.Count} of {BigLand.Ferries.Length} lines: " + string.Join("; ", lines.Select(l => $"{l.name} ({string.Join(", ", l.route.stops.Select(s => s.name))}) {l.route.length / 1000:0.0} km, round in {l.route.Period / 60:0.0} min, {l.ships} ships, waits {l.route.wait:0} s"))); if (lines.Count == 0) { Debug.Log($"[SeaTest] done: {_bad} wrong"); yield break; }

            // ---- the way
            foreach (var l in lines)
            {
                float least = 1e9f, sharp = 1e9f; Vector3 where = default; var hits = new Dictionary<string, Vector3>(); float began = Time.realtimeSinceStartup;
                for (float s = 0; s < l.route.length; s += 2f)
                {
                    var p = l.route.At(s); var f = l.route.At(s + 1) - l.route.At(s - 1); f.y = 0; f.Normalize(); var o = Vector3.Cross(Vector3.up, f); foreach (float a in new[] { -2.6f, 0, 2.6f }) { var q = p + o * a; float d = TownPlan.Sea - Ground.Field.At(q.x, q.z); if (d < least) { least = d; where = q; } }
                    var g = l.route.At(s + 9) - l.route.At(s + 7); g.y = 0; float turn = Vector3.Angle(f, g) * Mathf.Deg2Rad; if (turn > 0.01f) sharp = Mathf.Min(sharp, 8f / turn);
                    foreach (var c in Physics.OverlapBox(p + Vector3.up * 3.2f, new Vector3(2.5f, 2.6f, 1.2f), Quaternion.LookRotation(f), ~0, QueryTriggerInteraction.Ignore)) { if (c.GetComponentInParent<Craft>() != null || c is CharacterController) continue; hits[c.transform.root.name + "/" + (c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name] = p; }
                    if (Time.realtimeSinceStartup - began > 0.05f) { yield return null; began = Time.realtimeSinceStartup; }
                }
                Say(least > SeaLines.Draft + 0.2f, $"{l.name}: the shallowest water under a ship is {least:0.0} m, at {where}"); Say(sharp > 14f, $"{l.name}: its tightest turn has a radius of {sharp:0} m"); Say(hits.Count == 0, $"{l.name}: nothing stands in its way{(hits.Count > 0 ? ": " + string.Join(", ", hits.Take(6).Select(h => h.Key + " at " + h.Value)) : "")}"); Say(l.route.Apart() > 8f || l.ships * l.route.stops.Count <= 2, $"{l.name}: at least {l.route.Apart():0} s between two ships at any berth");
            }
            {
                float least = 1e9f; string who = ""; float began = Time.realtimeSinceStartup; double from = Craft.Now; for (int t = 0; t < 3600 * 2; t += 2) { var at = new List<(Vector3 p, string n)>(); foreach (var l in lines) for (int i = 0; i < l.ships; i++) at.Add((l.route.At(l.route.S(from + l.route.phase + t + i * l.route.Period / l.ships, out _, out _, out _)), l.name + " " + (i + 1))); for (int a = 0; a < at.Count; a++) for (int b = a + 1; b < at.Count; b++) { float d = (at[a].p - at[b].p).magnitude; if (d < least) { least = d; who = $"{at[a].n} and {at[b].n} at {at[a].p}"; } } if (Time.realtimeSinceStartup - began > 0.05f) { yield return null; began = Time.realtimeSinceStartup; } }
                Say(least > 15f, $"in two hours no two ships come nearer than {least:0} m ({who})");
            }

            // ---- the piers
            foreach (var l in lines) Say(l.shallow == 0, $"{l.name}: it comes in and turns away in deep water ({l.shallow} shallow spots)");
            foreach (var l in lines) foreach (var p in l.piers)
            {
                var foot = new Vector3(p.foot.x, 0, p.foot.y); Ground.FirmNow(foot); foot.y = Ground.Field.At(p.foot.x, p.foot.y); me.Warp(foot + Vector3.up * 0.3f); yield return new WaitForSeconds(0.7f); var u = new Vector3(p.toShore.x, 0, p.toShore.y); float was = 1e9f, step = 0, len = (p.head - p.foot).magnitude + 1f; int holes = 0; string gap = "", high = "";
                for (float s = -4; s <= len; s += 0.4f) { var q = new Vector3(p.foot.x, 6, p.foot.y) - u * s; float y = -99; string what = ""; foreach (var h in Physics.SphereCastAll(q, 0.15f, Vector3.down, 12, ~0, QueryTriggerInteraction.Ignore)) if (!(h.collider is CharacterController) && h.point.y > y) { y = h.point.y; what = h.collider.name + " of " + h.collider.transform.root.name; } if (y < TownPlan.Sea) { holes++; gap = $"{s:0.0} m out"; continue; } if (was < 1e8f && Mathf.Abs(y - was) > step) { step = Mathf.Abs(y - was); high = $" ({s:0.0} m out, {what})"; } was = y; }
                Say(holes == 0 && step < 0.42f, $"{p.stop} ({l.name}): the pier is {(p.head - p.foot).magnitude + SeaLines.HeadDeep / 2:0} m long, highest step {step:0.00} m{(step < 0.42f ? "" : high)}{(holes > 0 ? $", {holes} gaps ({gap})" : "")}");
                var town = BigLand.Towns.OrderBy(t => (new Vector2(t.at.x, t.at.z) - p.foot).sqrMagnitude).First(); var goal = p.foot + p.toShore * 60f; if ((new Vector2(town.at.x, town.at.z) - p.foot).magnitude < 900) goal = new Vector2(town.at.x, town.at.z); if (BigLand.Own(p.foot.x, p.foot.y) > 0.5f) { goal = Vector2.zero; town = new BigLand.TownSite { name = "the street" }; } var way = Town.Town.One.Land.Route(-(p.head), -goal, null);
                Say(way != null, $"{p.stop}: {(way == null ? "no way" : "a way")} on foot from the pier's head to {(goal == p.foot + p.toShore * 60f ? "the land behind it" : town.name)} ({(goal - p.foot).magnitude:0} m){(way != null ? "" : Why(p, goal))}"); yield return null;
            }

            // ---- a journey
            {
                var l = lines[0]; var ship = Craft.ByKey.Values.OfType<Round>().First(r => r.route == l.route); int stop = 1 % l.route.stops.Count; void Clock(double at) { Craft.ClockHeard(at - 0.04); } double Till(int s, double after) { double T = l.route.Period, now = ((Craft.Now + l.route.phase) % T + T) % T, want = l.route.Arrives(s) + after; double d = want - now; return Craft.Now + (d < 0 ? d + T : d); }
                var pier = l.piers.First(p => p.stop == l.route.stops[stop].name); var head = new Vector3(pier.head.x, 0.3f, pier.head.y); Ground.FirmNow(head); me.Warp(head); yield return new WaitForSeconds(1); Say(Mathf.Abs(me.transform.position.y - TownPlan.Street) < 0.35f, $"I stand on the pier at {pier.stop}, at height {me.transform.position.y:0.00} (the deck is at {TownPlan.Street:0.00})");
                Clock(Till(stop, 6)); yield return new WaitForSeconds(1.5f); float off = Vector3.Distance(new Vector3(ship.transform.position.x, 0, ship.transform.position.z), new Vector3(pier.berth.x, 0, pier.berth.y)); Say(ship.AtStop == stop && off < 0.6f, $"a ship lies there ({ship.Whereabouts()}), {off:0.00} m from its berth"); var side = me.transform.position; float air = 1e9f; foreach (var c in ship.GetComponentsInChildren<Collider>()) air = Mathf.Min(air, 0); 
                ship.Use(me); yield return new WaitForSeconds(0.5f); Say(me.Aboard == ship, $"I step aboard{(me.Aboard == ship ? $" at {me.AboardAt}" : ": " + ship.NotIn())}"); if (me.Aboard == ship) { bool through = false; for (float z = -7; z <= 7; z += 0.25f) for (float x = -2; x <= 2; x += 0.25f) { var w = ship.Walkable(new Vector3(x, 0, z), false); if (Mathf.Abs(w.x) < 1.5f && w.z < 0.2f && w.z > -5.05f) through = true; } Say(!through, "nobody walks through the deckhouse"); }
                Clock(Till(stop, l.route.wait + 40)); yield return new WaitForSeconds(2f); Say(ship.AtStop < 0 && ship.Velocity.magnitude > 6f && me.Aboard == ship && (me.transform.position - ship.transform.position).magnitude < 10f, $"at sea: {ship.Velocity.magnitude:0.0} m/s, {ship.Whereabouts()}, aboard {me.Aboard == ship}, {(me.transform.position - ship.transform.position).magnitude:0.0} m from its middle"); Say(ship.NotOff() != null, "no stepping off on the way: " + ship.NotOff());
                int next = (stop + 1) % l.route.stops.Count; Clock(Till(next, 8)); yield return new WaitForSeconds(2f); float away = Vector3.Distance(ship.transform.position, new Vector3(l.piers.First(p => p.stop == l.route.stops[next].name).berth.x, ship.transform.position.y, l.piers.First(p => p.stop == l.route.stops[next].name).berth.y)); bool out_ = me.Disembark(out string no); yield return new WaitForSeconds(1.5f); Say(out_ && me.Aboard == null && me.transform.position.y > TownPlan.Sea + 0.6f, $"off at {l.route.stops[next].name}: {(out_ ? $"I stand at {me.transform.position}" : no)}, the ship {away:0.0} m from its berth, turned {ship.transform.eulerAngles.y:0}, the pier {l.piers.First(p => p.stop == l.route.stops[next].name).yaw:0}");
            }
            // ---- a dog that is called from over the sea: to the pier, aboard, off at the other side, and on to me
            {
                var pets = Animals.Pets.One; if (pets == null) { float w0 = Time.time; while ((pets = Animals.Pets.One) == null && Time.time - w0 < 20) yield return null; }
                var l = lines[0]; SeaLines.Pier a = l.piers[0], b = l.piers.First(p => FarWays.Land(p.foot.x, p.foot.y) != FarWays.Land(a.foot.x, a.foot.y)); int bi = l.piers.IndexOf(b); a = l.piers[bi - 1]; Animals.Pets.Trace = true; void Clock(double at) { Craft.ClockHeard(at - 0.04); } double Till(int s, double after) { double T = l.route.Period, now = ((Craft.Now + l.route.phase) % T + T) % T, want = l.route.Arrives(s) + after; double d = want - now; return Craft.Now + (d < 0 ? d + T : d); }
                Vector3 On(SeaLines.Pier p, float d) { var q = p.foot + p.toShore * d; return new Vector3(q.x, Mathf.Max(TownPlan.Street, Ground.Field.At(q.x, q.y)) + 0.1f, q.y); }
                Ground.FirmNow(On(a, 5)); me.Warp(On(a, 5)); yield return new WaitForSeconds(1.5f); Animals.Pets.Mine.Clear(); pets.Adopt(Animals.Species.Get("village_dog"), 31, On(a, 6), 0); yield return new WaitForSeconds(1f); var dog = Animals.Pets.Mine[0]; pets.WaitHere(new[] { 0 }); yield return new WaitForSeconds(1.5f);
                Ground.FirmNow(On(b, 5)); me.Warp(On(b, 5)); yield return new WaitForSeconds(1.5f); string said = pets.Come(new[] { 0 }); float t1 = Time.time; int most = -1; bool early = false; string trail = ""; while (Time.time - t1 < 150 && !((dog.pos - me.transform.position).magnitude < 7f && dog.sea == null))
                {
                    int st = dog.sea == null ? -1 : dog.sea.step; if (st > most) { most = st; trail += $" {st} at {Time.time - t1:0} s;"; if (st == 1) { yield return new WaitForSeconds(1); Clock(Till(dog.sea.on, 3)); } else if (st == 3) { yield return new WaitForSeconds(1); Clock(Till(dog.sea.off, 3)); } } if (dog.sea == null && most >= 0 && most < 5) early = true; yield return null;
                }
                Say(!early && most >= 5 && (dog.pos - me.transform.position).magnitude < 7f, $"called from {a.stop} to {b.stop} ('{said}'), the dog comes by the ferry:{trail} now {(dog.pos - me.transform.position).magnitude:0.0} m from me at {dog.pos}, {(dog.scout != null ? "on its way (" + dog.scout.why + ")" : "with me")}"); Animals.Pets.Mine.Clear(); Animals.Pets.Trace = false;
            }
            Debug.Log($"[SeaTest] done: {_bad} wrong");
        }
    }
}
