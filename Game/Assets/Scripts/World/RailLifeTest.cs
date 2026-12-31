using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Player;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-raillife: the railway's crossings (somebody walks over; a train comes and they wait), the walk from the street to Valeyard Cross, the time boards,
    /// and somebody at work on each train. Silent, nothing saved.</summary>
    public class RailLifeTest : MonoBehaviour
    {
        FirstPersonController _me; int _good, _bad; string _stuck;
        void Say(bool ok, string s) { if (ok) _good++; else _bad++; Debug.Log($"[RailLife] {(ok ? "RIGHT" : "WRONG")}: {s}"); }
        static void Clock(double at) => Craft.ClockHeard(at - 0.04);
        IEnumerator Go(Vector3 to, float within, float near = 0.35f, float pace = 2.8f)
        {
            _stuck = null; float t = Time.time; while (Time.time - t < within) { var d = to - _me.transform.position; d.y = 0; if (d.magnitude < near) { _me.aiMove = Vector3.zero; yield break; } _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); _me.aiMove = new Vector3(0, 0, Mathf.Clamp(d.magnitude * 2.5f, 0.6f, pace)); yield return null; }
            _me.aiMove = Vector3.zero; _stuck = $"stuck at {_me.transform.position:0.00}, wanted {to:0.00}";
        }
        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _me = Media.Radio.LocalPlayer(); while (_me == null) { yield return null; _me = Media.Radio.LocalPlayer(); } Together.Net.NetGame.AutoWalkPaused = true; _me.aiDriven = true; RailStations.Always = true;
            float t0 = Time.realtimeSinceStartup; while ((!Town.Town.Ready || !Ground.HasBig || RailTrack.One == null) && Time.realtimeSinceStartup - t0 < 300) yield return null; yield return new WaitForSeconds(2); var land = Town.Town.One.Land; var lp = Rail.Loops[0];
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-railanimals") >= 0) { yield return Apart(); yield return Creatures(); Debug.Log($"[RailLife] done: {_good} right, {_bad} wrong"); yield break; }
            bool only = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-wayonly") >= 0; if (only) { yield return ToWork(land); Debug.Log($"[RailLife] done: {_good} right, {_bad} wrong"); yield break; }
            // ---- the crossings
            foreach (var (name, s) in Rail.Crossings)
            {
                var at = lp.At(s); var d = lp.Dir(s); var rot = Quaternion.LookRotation(new Vector3(d.x, 0, d.z).normalized); Vector3 W(float x, float z) { var p = at + rot * new Vector3(x, 0, z); p.y = Rail.GroundAt(p.x, p.z); return p; }
                Ground.FirmNow(at); _me.Warp(W(13, 0) + Vector3.up * 0.4f); float t = Time.time; GameObject go = null; while (go == null && Time.time - t < 20) { go = RailCross.Now().First(c => c.name == name).go; yield return null; } if (go == null) { Say(false, name + ": the crossing does not stand"); continue; } yield return new WaitForSeconds(1.5f);
                (bool shut, float angle) Is() { var c = RailCross.Now().First(q => q.name == name); return (c.shut, c.angle); }
                // (no train for a while)
                double T(Round r) => r.route.When(r.route.Near(at)) - r.Clock % r.route.Period; float Next() { float b = 1e9f; foreach (var r in RailTrack.One.trains) { double w = T(r); while (w < 0) w += r.route.Period; b = Mathf.Min(b, (float)w); } return b; }
                for (int k = 0; k < 12 && (Next() < 60 || Is().shut); k++) { Clock(Craft.Now + 45); yield return new WaitForSeconds(0.5f); } t = Time.time; while (Is().angle < 80 && Time.time - t < 8) yield return null;
                float most = -9, least = 9; t = Time.time; yield return Go(W(-13, 0), 30); float took = Time.time - t; Say(_stuck == null && !Is().shut, $"{name}: open, I walk over in {took:0} s {_stuck}");
                // (then one comes)
                yield return new WaitForSeconds(0.5f); foreach (var r in RailTrack.One.trains.GroupBy(q => q.Steam).Select(g => g.OrderBy(q => { double w = T(q); while (w < 0) w += q.route.Period; return w; }).First()).ToList())
                {
                    double w = T(r); while (w < 0) w += r.route.Period; Clock(Craft.Now + w - 14); _me.Warp(W(-13, 0) + Vector3.up * 0.4f); yield return new WaitForSeconds(0.3f); t = Time.time; while (!Is().shut && Time.time - t < 12) yield return null; float shutAt = Time.time - t; bool shut = Is().shut; float down = -1, near = 1e9f; var going = StartCoroutine(Go(W(13, 0), 90)); float wait = Time.time, first = -1;
                    while (Time.time - wait < 80) { near = Mathf.Min(near, (r.transform.position - at).magnitude); if (down < 0 && Is().angle < 1) down = Time.time - t; var l = Quaternion.Inverse(rot) * (_me.transform.position - at); most = Mathf.Max(most, l.x); if (first < 0 && l.x > -5.5f) first = Time.time; if (l.x > 12.4f || !Is().shut && Time.time - wait > 60) break; yield return null; }
                    float over = first < 0 ? -1 : first - wait; Say(shut && down > 0 && near < 60 && first > 0 && Time.time - wait < 79, $"{name}, {r.route.name}: shut {14 - shutAt:0.0} s before it, down after {down:0.0} s, it passes {near:0} m from me at the nearest, I step onto the rails {over:0} s after I set out"); StopCoroutine(going); _me.aiMove = Vector3.zero; yield return new WaitForSeconds(1);
                }
                // (the road on both sides begins where the deck ends)
                foreach (int sd in new[] { 1, -1 }) { var p = W(sd * 7.4f, 0); bool paved = false; foreach (var q in Town.Town.One.Plan.strips) { var c = new Vector2(-p.x, -p.z); var ab = q.b - q.a; float u = Mathf.Clamp01(Vector2.Dot(c - q.a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude)); if ((c - q.a - ab * u).magnitude < q.w / 2) { paved = true; break; } } if (!paved) Say(false, $"{name}: no road at the deck's end on side {sd}"); }
            }
            // ---- nothing paved under the rails, anywhere in the town
            { int bad = 0; string where = ""; foreach (var q in Town.Town.One.Plan.strips) { float l = (q.b - q.a).magnitude; for (float u = 0; u <= l; u += 1.5f) { var p = Vector2.Lerp(q.a, q.b, l < 0.01f ? 0 : u / l); if (!Rail.Near(-p.x, -p.y, 0)) continue; float o = Rail.Off(-p.x, -p.y); if (o > 5f) continue; int i = 0; float b = 1e9f; for (int k = 0; k < lp.p.Length; k++) { float dx = lp.p[k].x + p.x, dz = lp.p[k].z + p.y, e = dx * dx + dz * dz; if (e < b) { b = e; i = k; } } if (lp.p[i].y - Rail.GroundAt(-p.x, -p.y) > 3f) continue; if (bad++ == 0) where = $"({-p.x:0}, {-p.y:0})"; } } Say(bad == 0, $"nothing paved lies under the rails in the town: {bad} places {where}"); }
            // ---- on foot from the street to the station
            {
                var last = StreetWalk.Last; if (last == null || last.Count < 2) Say(false, "the street's own end of the walk is not laid"); else Say(true, $"the street's end of the walk: {last.Count} points from ({-last[0].x:0}, {-last[0].y:0}) to ({-last[last.Count - 1].x:0}, {-last[last.Count - 1].y:0})"); var from = PlanDoc.World((StreetWalk.Mouth ?? Vector2.zero).x, (StreetWalk.Mouth ?? Vector2.zero).y, 0); var st = lp.stops.First(q => q.great); var front = lp.At(st.s) + RailStations.Frame(lp, st) * new Vector3(60, 0, 0); var way = land.Route(PlanDoc.Plan(from), PlanDoc.Plan(front), null); float len = 0; if (way != null) for (int i = 1; i < way.Count; i++) len += (way[i] - way[i - 1]).magnitude;
                Say(way != null && len < 2100, $"there is a way on foot from the street to Valeyard Cross: {len:0} m");
                var walk = Town.Town.One.Plan.trail; if (walk.Count < 5) Say(false, "the trail itself is not there");
                else { int off = 0; float steep = 0; for (int i = 0; i + 1 < walk.Count; i++) { Vector2 a = walk[i], b = walk[i + 1]; float ha = land.At(a), hb = land.At(b); steep = Mathf.Max(steep, Mathf.Abs(ha - hb) / Mathf.Max(0.1f, (a - b).magnitude)); if (!land.Walkable((a + b) / 2)) off++; } Say(off < walk.Count / 20 && steep < 0.5f, $"the Station Walk: {walk.Count} points, {off} of them not to be walked on, steepest {steep:0.00}"); }
            }
            // ---- the time boards
            foreach (var stp in lp.stops)
            {
                var f = RailStations.Frame(lp, stp); var c = lp.At(stp.s); Ground.FirmNow(c + f * new Vector3(30, 0, 5)); _me.Warp(c + f * new Vector3(stp.great ? 36 : 6, 1.6f, stp.great ? 0 : 20)); float t = Time.time; RailTimes b = null; while (Time.time - t < 60 && (b == null || b.Count == 0)) { yield return new WaitForSeconds(0.5f); b = FindObjectsByType<RailTimes>(FindObjectsSortMode.None).FirstOrDefault(q => q.name.StartsWith(stp.name)); }
                yield return new WaitForSeconds(2.5f); Say(b != null && b.Count >= (stp.great ? 4 : 2) && !string.IsNullOrEmpty(b.Said(_me.transform.position)), $"{stp.name}: {(b == null ? 0 : b.Count)} time boards; the nearest says: {b?.Said(_me.transform.position)}");
            }
            // ---- somebody at work on each train, and somebody out for a ride
            { var c = lp.stops.First(q => q.great); _me.Warp(lp.At(c.s) + RailStations.Frame(lp, c) * new Vector3(10, 1.6f, -40)); yield return new WaitForSeconds(3); }
            var folk = Npc.All.Where(n => n != null).ToList(); if (folk.Count == 0) Say(false, "nobody of the street here"); else foreach (var (steam, guest) in new[] { (false, false), (true, false), (false, true) }) yield return Shift(folk[0], steam, guest);
            yield return ToWork(land);
            Debug.Log($"[RailLife] done: {_good} right, {_bad} wrong");
        }
        /// <summary>Animals told to go straight over the rails: in open country, and by a crossing, with trains coming through.</summary>
        IEnumerator Creatures()
        {
            Together.Animals.Wildlife.TestQuick = true; var lp = Rail.Loops[0]; var wl = Together.Animals.Wildlife.One; if (wl == null) { Say(false, "no animals"); yield break; } var ids = new[] { "chihuahua", "village_dog", "fox", "hedgehog", "pigeon", "chihuahua" };
            var cross = Rail.Crossings.First(c => c.name == "Forge Close"); var places = new List<(string name, float s, bool deck)> { ("open country", 2960 * lp.step, false), ("Forge Close", cross.s, true) };
            foreach (var (name, s, deck) in places)
            {
                var at = lp.At(s); var d = lp.Dir(s); var rot = Quaternion.LookRotation(new Vector3(d.x, 0, d.z).normalized); Vector3 W(float x, float z) { var p = at + rot * new Vector3(x, 0, z); p.y = Rail.GroundAt(p.x, p.z); return p; }
                Ground.FirmNow(at); _me.Warp(W(30, 26) + Vector3.up * 0.4f); yield return new WaitForSeconds(6); wl.Clear(); yield return null;
                var mine = new List<(Together.Animals.Wildlife.Wild w, float side)>(); for (int k = 0; k < ids.Length; k++) { float side = k % 2 == 0 ? 1 : -1; var w = wl.Put(Together.Animals.Species.Get(ids[k]), W(side * 11, deck ? -2.5f + k : -8 + 4 * k), "test:rail" + name + k, false); if (w != null) mine.Add((w, side)); }
                int onRails = 0, onDeck = 0, under = 0, waited = 0, met = 0; float near = 1e9f; var over = new HashSet<int>(); var first = mine.Select(m => m.side).ToArray(); string bad = "";
                foreach (bool steam in new[] { false, true, false })
                {
                    var route = RailTrack.One.trains.First(q => q.Steam == steam).route; float rs = route.Near(at); double T(Round r) { double w = r.route.When(rs) - r.Clock % r.route.Period; while (w < 0) w += r.route.Period; return w; }
                    var next = RailTrack.One.trains.Where(q => q.Steam == steam).OrderBy(T).First(); Clock(Craft.Now + T(next) - 14); float t = Time.time; bool passed = false;
                    while (Time.time - t < (deck ? 70 : 32))
                    {
                        float gone = Time.time - t; foreach (var (w, side) in mine)
                        {
                            int k = mine.FindIndex(m => m.w == w); float x = (Quaternion.Inverse(rot) * (w.pos - at)).x; bool there = x * first[k] < -7; if (there) { over.Add(k); }
                            if (!w.air) { w.target = W(over.Contains(k) ? first[k] * -13 : first[k] * -11, deck ? -2.5f + k : -8 + 4 * k); w.hasTarget = true; w.think = Time.time + 5; if (w.state == Together.Animals.Creature.Idle && !RailSafe.Waits(w.pos, w.pos + (W(0, 0) - w.pos).normalized * 0.4f, w.sp.run)) w.state = Together.Animals.Creature.Walk; else if (w.state == Together.Animals.Creature.Idle) waited++; }
                            if (!w.air && RailSafe.On(w.pos)) { if (RailCross.Deck(w.pos)) onDeck++; else { onRails++; bad = $"{w.sp.id} at {x:0.0} up {w.pos.y - at.y:0.0} air {w.air}"; } }
                            foreach (var r in RailTrack.One.trains) { if ((r.transform.position - w.pos).sqrMagnitude > 200f * 200f) continue; var l = r.ToLocal(w.pos); if (Mathf.Abs(l.z) < r.Long + 1f && l.y > -2.5f && l.y < 4.5f) { near = Mathf.Min(near, Mathf.Abs(l.x)); passed = true; if (Mathf.Abs(l.x) < 1.9f) { under++; bad = $"{w.sp.id} under {r.route.name}, {l}"; } } }
                        }
                        yield return null;
                    }
                    if (passed) met++;
                }
                Say(mine.Count == ids.Length && under == 0 && onRails == 0 && met >= 2 && (deck ? over.Count >= 3 : over.Count == 0 || over.All(k => mine[k].w.sp.bird)), $"{name}: {mine.Count} animals told to go over the rails, {met} of 3 trains came by them; under a train {under}, on the rails outside a crossing {onRails}, on the boards of the crossing {onDeck} (moments); waiting for a train {waited}; {over.Count} got over ({string.Join(", ", over.Select(k => mine[k].w.sp.id))}); a train passed {near:0.0} m from the nearest {bad}");
            }
            // ---- a dog of mine: I walk over in open country with a train due
            {
                float s = 2960 * lp.step; var at = lp.At(s); var d = lp.Dir(s); var rot = Quaternion.LookRotation(new Vector3(d.x, 0, d.z).normalized); Vector3 W(float x, float z) { var p = at + rot * new Vector3(x, 0, z); p.y = Rail.GroundAt(p.x, p.z); return p; }
                wl.Clear(); _me.Warp(W(12, 0) + Vector3.up * 0.4f); yield return new WaitForSeconds(3); var pets = Together.Animals.Pets.One; var pet = Together.Animals.Pets.Mine.Count > 0 ? Together.Animals.Pets.Mine[0] : null; if (pet == null) { pets.Adopt(Together.Animals.Species.Get("chihuahua"), 77, _me.transform.position + Vector3.right, 0); yield return null; pet = Together.Animals.Pets.Mine.Last(); } yield return new WaitForSeconds(4);
                var next = RailTrack.One.trains.First(q => !q.Steam); float rs = next.route.Near(at); double w0 = next.route.When(rs) - next.Clock % next.route.Period; while (w0 < 0) w0 += next.route.Period; Clock(Craft.Now + w0 - 12); yield return null; float t = Time.time; _me.Warp(W(-12, 0) + Vector3.up * 0.4f); int under = 0, on = 0; float came = -1, held = 0;
                while (Time.time - t < 45) { float x = (Quaternion.Inverse(rot) * (pet.pos - at)).x; if (x > 4.5f) held = Time.time - t; if (came < 0 && x < -6) came = Time.time - t; if (RailSafe.On(pet.pos)) on++; foreach (var r in RailTrack.One.trains) { if ((r.transform.position - pet.pos).sqrMagnitude > 200f * 200f) continue; var l = r.ToLocal(pet.pos); if (Mathf.Abs(l.z) < r.Long && Mathf.Abs(l.x) < 1.9f && l.y < 4.5f && l.y > -2.5f) under++; } yield return null; }
                Say(under == 0 && held > 10 && came > held, $"my chihuahua, with me over the rails and The Swift 12 s away: waits {held:0} s on its side, is with me after {came:0} s, under a train {under}, on the rails {on} moments");
            }
        }
        /// <summary>The trains of one track keep away from each other: by their times, and when one is held up.</summary>
        IEnumerator Apart()
        {
            foreach (bool steam in new[] { true, false })
            {
                var l = RailTrack.One.trains.Where(q => q.Steam == steam).ToList(); var rt = l[0].route; double T = rt.Period; float least = 1e9f; for (double t = 0; t < T; t += 1) for (int k = 1; k < l.Count; k++) { float g = Mathf.Repeat(rt.S(t + k * T / l.Count, out _, out _, out _) - rt.S(t, out _, out _, out _), rt.length); least = Mathf.Min(least, Mathf.Min(g, rt.length - g)); }
                Say(l.Count == (steam ? 3 : 2) && least > 2500, $"{rt.name}: {l.Count} trains, {T / l.Count / 60:0.0} min apart, never nearer than {least / 1000:0.0} km by their times");
                // (the second one is let come up behind the first, which is late)
                var a = l[0]; var b = l[1]; double behind = T / l.Count, stands = 0; a.LagForTest(0); b.LagForTest(behind + (steam ? 60 : 85)); yield return null; yield return null; float min = 1e9f; float t0 = Time.time; float start = Mathf.Repeat(a.Place - b.Place, rt.length); while (Time.time - t0 < 420 && (min > 400 || b.Velocity.magnitude > 0.05f)) { a.LagForTest(stands += Time.deltaTime); float g = Mathf.Repeat(a.Place - b.Place, rt.length); if (g < rt.length / 2) min = Mathf.Min(min, g - 2 * a.Long); yield return null; }
                Say(min > 60 && min < 400, $"{rt.name}: one {(steam ? 60 : 85)} s behind another that stands still ({start / 1000:0.0} km) stops, {min:0} m off its end"); a.LagForTest(0); b.LagForTest(0); yield return null;
            }
        }
        IEnumerator ToWork(TownLand land)
        {
            // ---- the long way to work, by the underground
            var folk = Npc.All.Where(n => n != null).ToList(); if (folk.Count > 0)
            {
                var who = folk[0]; var goal = Deep.Of("halfway").Front + new Vector3(30, 0, 0); for (int k = 0; k < 24; k++) { var q = Deep.Of("halfway").Front + Quaternion.Euler(0, k * 15, 0) * Vector3.forward * 60f; if (land.Walkable(PlanDoc.Plan(q)) && land.Route(PlanDoc.Plan(Deep.Of("halfway").Front), PlanDoc.Plan(q), null) != null) { goal = q; break; } }
                var trek = new List<string>(); float t = Time.time, skip = 0; string s = who.WayForTest(goal, true); while (s != "there" && s != "lost" && Time.time - t < 900)
                {
                    if (trek.Count == 0 || trek[trek.Count - 1] != s) trek.Add(s); if (s == "train Wait") { yield return new WaitForSeconds(4); var st = Deep.StationAt(who.Position + Vector3.up * 0.5f); if (st != null) { float u = DeepRoad.Next(st, 40).Select(q => q.secs).DefaultIfEmpty(0).Min(); if (u > 22) { Clock(Craft.Now + u - 14); skip += u - 14; } } }
                    yield return null; s = who.WayForTest(goal, false);
                }
                trek.Add(s); string said = string.Join(", ", trek); Say(s == "there" && said.Contains("train Ride"), $"{who.Name} goes to work in Halfway: {said}; {Time.time - t:0} s, {skip:0} s of waiting skipped");
            }
        }
        IEnumerator Shift(Npc who, bool steam, bool guest)
        {
            var r = RailTrack.One.trains.First(q => q.Steam == steam); if (!who.RailForTest(r, guest)) { Say(false, "nobody goes to work on " + r.route.name); yield break; } var trek = new List<string>(); float t = Time.time, jump = 0, off = 0, zmin = 1e9f, zmax = -1e9f; Vector3 was = who.Position; bool over = false; int rode = 0; float skip = 0, last = Time.time;
            while (who.OnRailway && Time.time - t < 700)
            {
                string s = who.RailStep; int cut = s.IndexOf(' '); if (cut > 0) s = s.Substring(0, cut); if (trek.Count == 0 || trek[trek.Count - 1] != s) trek.Add(s); if (who.Train == null && s != "Join" && Time.deltaTime < 0.2f && (trek.Count > 1 && last == Time.time - Time.deltaTime)) jump = Mathf.Max(jump, (who.Position - was).magnitude); if (who.Train == null) last = Time.time; was = who.Position;
                if (s == "Aboard") { var l = r.ToLocal(who.Position); zmin = Mathf.Min(zmin, l.z); zmax = Mathf.Max(zmax, l.z); off = Mathf.Max(off, Mathf.Abs(l.x)); }
                int here = Enumerable.Range(0, r.route.stops.Count).OrderBy(i => r.Until(i)).First(); float until = r.Until(here); if (s == "Wait") { int home = r.route.stops.FindIndex(q => q.name == lpName); float u = r.Until(home); if (u > 14) { Clock(Craft.Now + u - 9); skip += u; } }
                else if (s == "Aboard" && r.AtStop < 0) { rode++; if (Time.time - t > 100 && !guest) { over = true; who.RailOver(); } if ((over || guest) && until > 20) { Clock(Craft.Now + until - 14); skip += until; } }
                yield return null;
            }
            string said = string.Join(" ", trek); Say(!who.OnRailway && said.Contains("Walk Wait In Aboard Out Leave") && jump < 0.8f && off < 1.35f, $"{who.Name} {(guest ? "rides" : "works on")} {r.route.name}: {said}; walks from {zmin:0} to {zmax:0} m along it, never more than {off:0.00} m from its middle; {jump:0.00} m in one step at most; {Time.time - t:0} s and {skip:0} s skipped");
        }
        static string lpName => Rail.Loops[0].stops.First(s => s.great).name;
    }
}
