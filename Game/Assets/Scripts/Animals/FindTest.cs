using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Animals
{
    /// <summary>-tg-findtest host|guest: pets sent to find somebody (Pets.Find.cs). The host stands indoors with two crows
    /// and a fox and sends them after the guest, who stands far off down the street with their name hidden; they must get
    /// out of the house by its doors, find the guest by sight, set a waypoint that follows the guest, stay with them, lose
    /// them when they vanish, and come home when called. Silent; nothing of hers read or saved.</summary>
    public partial class FindTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-findtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[FindTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static Vector3 Floor(Vector3 p, float from = 3f) => Physics.Raycast(p + Vector3.up * from, Vector3.down, out var h, from + 8f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
        static bool Open(Vector3 p) => !Physics.Raycast(p + Vector3.up * 0.4f, Vector3.up, 70f, ~0, QueryTriggerInteraction.Ignore);
        /// <summary>A bird: nothing over it at all, from its own feet up (one close under a thin ceiling is not out).</summary>
        static bool Out(Vector3 p) => !Physics.Raycast(p + Vector3.up * 0.02f, Vector3.up, 70f, ~0, QueryTriggerInteraction.Ignore) && !Physics.Raycast(p + new Vector3(0.13f, 0.02f, 0.07f), Vector3.up, 70f, ~0, QueryTriggerInteraction.Ignore);

        /// <summary>Where the one to be found stands: outside the gate of the plot of the street furthest from the big house.</summary>
        static Vector3 FarGate(Vector3 from, out string name)
        {
            name = "nowhere"; var best = from; float bd = 0;
            if (Street.Doc == null) return from;
            foreach (var p in Street.Doc.plots)
            {
                var g = p.Gate + p.Out * 2.5f; var w = PlanDoc.World(g.x, g.y, 0.3f); float d = Vector3.Distance(w, from);
                if (d > bd) { bd = d; best = w; name = p.name + " (" + p.id + ")"; }
            }
            return Floor(best);
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Wildlife.TestQuick = true; Pets.Trace = true; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            var big = StreetDoc.Home; var front = Floor(PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f));
            var far = FarGate(front, out string plot);
            if (_role == "guest") { yield return Guest(front, far); yield break; }
            // (the Pets app's orders, life at home, and what a search does when it has found somebody: FindTest.Orders.cs)
            if (_role == "guest2") { yield return Guest2(front, far); yield break; }
            if (_role == "host2") { yield return Options(front, far, plot); yield break; }
            if (_role == "home") { yield return Home(front, far); yield break; }
            if (_role == "flock") { yield return Flock(front); yield break; }
            if (_role == "high") { yield return High(front); yield break; }
            if (_role == "stairs") { yield return Stairs(front); yield break; }
            if (_role == "hall" || _role == "attic" || _role == "shut" || _role == "replay" || _role == "den" || _role == "denlocked") { yield return Hall(_role == "attic" || _role == "shut", _role == "shut", _role == "replay", _role.StartsWith("den"), _role == "denlocked"); yield break; }
            float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(3f);
            var wl = Wildlife.One; var pets = Pets.One; var bee = net.Others.FirstOrDefault();
            if (pets == null || bee == null) { Say(false, "no pets, or nobody to find"); Debug.Log("[FindTest] done: 1 wrong"); yield break; }
            // (Bee's game is still loading the street for a while: they are where they should be once it has)
            wait = Time.time + 90f; while (Vector3.Distance(bee.transform.position, far) > 6f && Time.time < wait) yield return null; yield return new WaitForSeconds(2f);
            Say(Vector3.Distance(bee.transform.position, far) < 6f, $"Bee stands {Vector3.Distance(bee.transform.position, far):0.0} m from the spot outside {plot}");
            if (wl != null) { Wildlife.OnlyPut = true; wl.Clear(); }

            // ---- indoors: somewhere in the big house with a ceiling over it and room to stand
            Vector3 room = front; bool indoors = false;
            for (int k = 0; k < 400 && !indoors; k++)
            {
                var p = PlanDoc.World(Mathf.Lerp(big.x0 + 2, big.x1 - 2, (k * 0.618f) % 1f), Mathf.Lerp(big.y0 + 2, big.y1 - 2, (k * 0.377f) % 1f), 0f) + Vector3.up * (front.y + 1.2f);
                if (!Physics.Raycast(p, Vector3.down, out var fl, 2.4f, ~0, QueryTriggerInteraction.Ignore) || fl.normal.y < 0.9f) continue;
                if (!Physics.Raycast(fl.point + Vector3.up * 0.3f, Vector3.up, 4.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(fl.point + Vector3.up * 0.9f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                room = fl.point; indoors = true;
            }
            me.Warp(room + Vector3.up * 0.05f); yield return new WaitForSeconds(2f);
            var crow = Species.Get("crow"); var fox = Species.Get("fox");
            pets.Adopt(crow, 11, room + Vector3.up * 1.2f, 0); pets.Adopt(crow, 12, room + Vector3.up * 1.4f, 0); pets.Adopt(fox, 5, room + Vector3.right * 0.6f, 0);
            yield return new WaitForSeconds(4f);
            Say(indoors && Pets.Mine.Count == 3, $"I stand indoors ({room}, {Vector3.Distance(room, far):0} m from where Bee is, outside {plot}) with {Pets.Mine.Count} pets: {string.Join(", ", Pets.Mine.Select(p => p.name))}");

            // ---- Bee's name is hidden from me: the map and an ordinary waypoint refuse them, the pets do not
            System.Func<byte, bool> hide = id => id == bee.id; NameRule.Add("hidden for the test", hide);
            UI.Waypoints.Silent = true;
            Say(UI.Waypoints.OnPerson(bee.id, false) == null, "Bee's name is hidden: an ordinary waypoint on them is refused");
            // (what the phone's Pets app is given to show: the people to pick from)
            var state0 = Phone.PhoneBridge.TestDo("state", new Newtonsoft.Json.Linq.JObject()) as Newtonsoft.Json.Linq.JObject;
            var offered = state0?["pets"]?["people"] as Newtonsoft.Json.Linq.JArray;
            Say(offered != null && offered.Any(x => (int)x["num"] == bee.id && (string)x["name"] == "Bee"), $"the Pets app offers Bee all the same ({(offered != null ? string.Join(", ", offered.Take(8).Select(x => (string)x["name"] + " (" + (string)x["kind"] + ")")) : "nothing")}...)");
            // (sent the way the phone's Pets app sends them: three ticked, "Find someone", Bee picked)
            var sent = Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["find"] = (int)bee.id, ["which"] = new Newtonsoft.Json.Linq.JArray(0, 1, 2), ["after"] = Pets.AfterFollow });
            string said = (string)sent["said"]; var h = pets.Hunts.FirstOrDefault();
            Say(h != null && Pets.Mine.All(p => p.hunt == h) && Pets.TaskOf(Pets.Mine[0]) == "Out looking for Bee", $"sent: '{said}'; each is '{Pets.TaskOf(Pets.Mine[0])}'; {(h != null ? h.places.Count : 0)} places to look");
            if (h == null) { Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }

            // ---- out of the house by its doors, and found by sight
            // (found the moment one of them really sees Bee: from a window too, since glass is seen through. So what lies
            // on that line of sight is looked up here, apart from the game's own reckoning: nothing solid may be on it.)
            float t0 = Time.time; float[] outAt = { -1, -1, -1 }; float low = 99, took = -1; string sight = ""; bool clear = false, seerOut = false; Vector3 from = default, seenAt = default;
            while (Time.time - t0 < 200f && (!h.found || (Time.time - t0 < took + 60f && outAt.Any(x => x < 0))))
            {
                for (int i = 0; i < Pets.Mine.Count && i < 3; i++) if (outAt[i] < 0 && Pets.Mine[i].scout != null && Open(Pets.Mine[i].pos)) outAt[i] = Time.time - t0;
                if (h.found && took < 0)
                {
                    took = Time.time - t0; from = h.seenFrom; seenAt = h.seenAt; seerOut = Open(from); float tall = Mathf.Clamp(bee.transform.lossyScale.y, 0.3f, 3f);
                    foreach (float k in new[] { 1.0f, 1.5f, 0.35f })
                    {
                        var to = h.seenAt + Vector3.up * k * tall; var names = new List<string>(); bool solid = false;
                        foreach (var hit in Physics.RaycastAll(h.seenFrom, (to - h.seenFrom).normalized, Vector3.Distance(h.seenFrom, to), ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                        {
                            var c = hit.collider; if (c.transform.IsChildOf(bee.transform)) continue;
                            if (c is CharacterController || c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<Animator>() != null) continue;      // (a body)
                            var r = c.GetComponent<Renderer>(); bool pane = c.GetComponentInParent<World.Door>() == null && r != null && r.sharedMaterial != null && r.sharedMaterial.name.ToLowerInvariant().Contains("glass");
                            names.Add((pane ? "glass " : "SOLID ") + c.name + (c.GetComponentInParent<World.Door>() != null ? " (a door)" : "")); if (!pane) solid = true;
                        }
                        if (!solid) { clear = true; sight = names.Count == 0 ? "nothing in between" : "through " + string.Join(", ", names.Distinct()); break; }
                        if (sight == "") sight = "through " + string.Join(", ", names.Distinct());
                    }
                }
                yield return null;
            }
            Say(outAt.All(x => x >= 0) && Pets.Ways > 0, $"they got out of the house: under the open sky after {outAt[0]:0.0}, {outAt[1]:0.0} and {outAt[2]:0.0} s ({Pets.Ways} ways worked out, {Pets.NoWays} found none)");
            var mark = UI.Waypoints.All.FirstOrDefault(w => w.watched);
            Say(h.found && clear, $"found after {took:0.0} s, by {h.finder}, by sight: from {from} ({(seerOut ? "out of doors" : "indoors")}) to Bee {Vector3.Distance(from, seenAt):0} m off, {sight}; Bee is {Vector3.Distance(bee.transform.position, room):0} m from where I stand");
            // (a crow that saw them through a window has to fly out and round to them: for those seconds nobody sees them and the
            // waypoint says so, "last seen here"; it has their plain name again as soon as one of the three sees them)
            {
                bool lastSeen = mark != null && mark.name == "Bee (last seen here)";
                Say(mark != null && (mark.name == "Bee" || lastSeen) && Vector3.Distance(mark.spot, bee.transform.position) < 2.5f && UI.Waypoints.Current == mark, $"a waypoint is on Bee ('{mark?.name}', {(mark != null ? Vector3.Distance(mark.spot, bee.transform.position) : -1):0.0} m from them{(UI.Waypoints.Current == mark ? "" : ", not the one the way is drawn to")}), though their name is hidden");
                float w0 = Time.time; while (Time.time - w0 < 25f && !(mark != null && mark.name == "Bee")) yield return null;
                Say(mark != null && mark.name == "Bee", $"{(lastSeen ? $"in sight again after {Time.time - w0:0.0} s" : "in sight all along")}: the waypoint has their name, '{mark?.name}'");
            }
            {
                var st = Phone.PhoneBridge.TestDo("state", new Newtonsoft.Json.Linq.JObject()) as Newtonsoft.Json.Linq.JObject; var hs = st?["pets"]?["hunts"] as Newtonsoft.Json.Linq.JArray; var first = hs != null && hs.Count > 0 ? hs[0] : null;
                Say(first != null && (string)first["name"] == "Bee" && (bool)first["found"] && (first["pets"] as Newtonsoft.Json.Linq.JArray)?.Count == 3, $"the Pets app shows it: out finding {(first != null ? (string)first["name"] : "nobody")}, '{(first != null ? (string)first["said"] : "")}', with {(first != null ? string.Join(", ", first["pets"].Select(x => (string)x)) : "")}");
            }
            if (!h.found) { Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }

            // ---- they all come and stay: the crows up on things or in the air, never on the ground; the fox a few steps off
            float t1 = Time.time; float foxNear = 999; int sat = 0;
            while (Time.time - t1 < 55f)
            {
                yield return null;
                for (int i = 0; i < 2; i++) { var p = Pets.Mine[i]; if (Vector3.Distance(p.pos, bee.transform.position) < 20f && Physics.Raycast(p.pos + Vector3.up * 0.1f, Vector3.down, out var u, 30f, ~0, QueryTriggerInteraction.Ignore) && World.Ground.Is(u.collider)) low = Mathf.Min(low, u.distance); }
                foxNear = Vector3.Distance(Pets.Mine[2].pos, bee.transform.position);
                sat = Pets.Mine.Take(2).Count(p => p.bird != null && p.bird.mode == Pets.Perched);
                if (Time.time - t1 > 25f && foxNear < 6f && Pets.Mine.Take(2).All(p => Vector3.Distance(p.pos, bee.transform.position) < 16f)) break;
            }
            float c0 = Vector3.Distance(Pets.Mine[0].pos, bee.transform.position), c1 = Vector3.Distance(Pets.Mine[1].pos, bee.transform.position);
            Say(c0 < 16f && c1 < 16f && low > 0.4f, $"the crows are with Bee ({c0:0.0} and {c1:0.0} m off, {sat} sitting on something high); near Bee they were never lower than {low:0.00} m over the ground");
            Say(foxNear < 6f && Pets.TaskOf(Pets.Mine[2]) == "Following Bee", $"the fox is {foxNear:0.0} m from Bee ('{Pets.TaskOf(Pets.Mine[2])}', {(Pets.Mine[2].state == Creature.Sit ? "sitting" : "state " + Pets.Mine[2].state)})");

            // ---- Bee walks on: the waypoint goes with them
            var was = bee.transform.position; float t2 = Time.time; bool moved = false;
            while (Time.time - t2 < 80f && !moved) { yield return null; moved = Vector3.Distance(bee.transform.position, was) > 10f; }
            yield return new WaitForSeconds(3f);
            Say(moved && mark != null && Vector3.Distance(mark.spot, bee.transform.position) < 2.5f, $"Bee walked {Vector3.Distance(bee.transform.position, was):0} m: the waypoint is {(mark != null ? Vector3.Distance(mark.spot, bee.transform.position) : -1):0.0} m from them");

            // ---- Bee vanishes (put far away): the waypoint stays where they were last seen
            var last = bee.transform.position; float t3 = Time.time; bool gone = false;
            while (Time.time - t3 < 60f && !gone) { yield return null; gone = Vector3.Distance(bee.transform.position, last) > 150f; }
            float t4 = Time.time; while (Time.time - t4 < 40f && !h.lostSaid && pets.Hunts.Contains(h)) yield return null;
            Say(gone && h.lostSaid && mark != null && mark.name.EndsWith("(last seen here)") && Vector3.Distance(mark.spot, last) < 80f && Vector3.Distance(mark.spot, bee.transform.position) > 250f && Vector3.Distance(mark.spot, h.seenAt) < 0.01f, $"Bee was put {Vector3.Distance(bee.transform.position, last):0} m away: lost after {Time.time - t4:0} s, the waypoint says '{(mark != null ? mark.name : "")}' and is {(mark != null ? Vector3.Distance(mark.spot, last) : -1):0.0} m from where they stood, {(mark != null ? Vector3.Distance(mark.spot, bee.transform.position) : -1):0} m from where they are now; the phone says '{Pets.Said(h)}'");

            // ---- called back: the waypoint goes, they come home on their own wings and feet
            string back = (string)Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["callback"] = (int)bee.id })["said"]; float t5 = Time.time;
            Say(!UI.Waypoints.All.Any(w => w.watched) && pets.Hunts.Count == 0 && Pets.TaskOf(Pets.Mine[0]) == "Coming back to you", $"called back: '{back}'; the waypoint is gone; each is '{Pets.TaskOf(Pets.Mine[0])}'");
            while (Time.time - t5 < 150f && Pets.Mine.Any(p => p.scout != null)) yield return null;
            yield return new WaitForSeconds(4f);
            Say(Pets.Mine.All(p => p.scout == null && Vector3.Distance(p.pos, me.transform.position) < 30f), $"home after {Time.time - t5:0} s: {string.Join(", ", Pets.Mine.Select(p => $"{p.name} {Vector3.Distance(p.pos, me.transform.position):0.0} m from me"))}");
            NameRule.Remove(hide);
            Debug.Log(_bad == 0 ? "[FindTest] done: 0 wrong" : $"[FindTest] done: {_bad} wrong");
        }

        /// <summary>-tg-findtest hall: her report of 2026-12-24 ("I got my crows to go find Count of St Germain and they
        /// flew off and never set a waypoint"): on one of her tries she stood in the downstairs hall of the big house with
        /// her seven crows, and every one of them said it could not get out and stayed. Here: that hall of her own house as
        /// it is saved (read, never written), seven crows, sent after somebody who lives around here. Every one of them
        /// must come out under the open sky; what held any of them up is said.
        /// -tg-findtest attic: the same with every door to the outside locked but the roof terrace's, two floors up (in
        /// this game's memory only: nothing of hers is written), which is where hers were found waiting.</summary>
        /// <summary>Moved along a line at a speed, a step a frame (through whatever is there), with an arc over it if flying.</summary>
        IEnumerator Go(Vector3 to, float speed, float arc = 0f)
        {
            var from = _me.transform.position; float far = Vector3.Distance(from, to), gone = 0;
            while (gone < far)
            {
                gone = Mathf.Min(far, gone + speed * Time.deltaTime); float k = gone / Mathf.Max(far, 1e-3f);
                _me.Warp(Vector3.Lerp(from, to, k) + Vector3.up * (arc * Mathf.Sin(k * Mathf.PI))); yield return null;
            }
        }
        string Crows(Vector3 hallFloor)
        {
            return string.Join("; ", Pets.Mine.Select(p => $"{p.name} {(p.bird == null ? "?" : p.bird.mode == Pets.Perched ? "sits" : p.bird.mode == Pets.ToPerch ? "to a perch" : "flies")} {p.pos.y - hallFloor.y:0.0} m over the hall floor, {Vector3.Distance(p.pos, _me.transform.position):0.0} m from me{(Open(p.pos) ? ", out of doors" : "")}"));
        }

        IEnumerator Hall(bool viaAttic, bool shut = false, bool replay = false, bool den = false, bool denLocked = false)
        {
            // (with -tg-yourhouse it is the house she really plays in; without, the house as it was built)
            var me = _me; var pets = Pets.One; var doc = YourHouse.Doc ?? YourHouse.Editable();
            if (pets == null || doc == null) { Say(false, pets == null ? "no pets" : "no plan of the house"); Debug.Log("[FindTest] done: 1 wrong"); yield break; }
            if (Wildlife.One != null) { Wildlife.OnlyPut = true; Wildlife.One.Clear(); }
            var hall = doc.rooms.FirstOrDefault(r => r.id == "G_HallS") ?? doc.rooms.FirstOrDefault(r => r.kind == "hall" && r.storey == "G") ?? doc.rooms.FirstOrDefault(r => r.kind == "hall");
            if (hall == null) { Say(false, "the house has no hall"); Debug.Log("[FindTest] done: 1 wrong"); yield break; }
            float z = doc.storeys.First(s => s.id == hall.storey).z;
            var over = PlanDoc.World((hall.x0 + hall.x1) / 2, (hall.y0 + hall.y1) / 2, z + 1.2f);
            var at = Physics.Raycast(over, Vector3.down, out var fl, 3f, ~0, QueryTriggerInteraction.Ignore) ? fl.point : over - Vector3.up * 1.2f;
            me.Warp(at + Vector3.up * 0.05f); yield return new WaitForSeconds(2f);
            // the doors of the house: which of them an animal can't push open
            var big = StreetDoc.Home; int doors = 0, shutOnes = 0;
            foreach (var d in World.Door.All)
            {
                if (d == null) continue; var pl = PlanDoc.Plan(d.Doorway);
                if (pl.x < big.x0 || pl.x > big.x1 || pl.y < Mathf.Min(big.y0, big.y1) || pl.y > Mathf.Max(big.y0, big.y1)) continue;
                doors++; string n = d.name.ToLowerInvariant(); bool named = n.Contains("front") || n.Contains("terrace") || n.Contains("balcony") || n.Contains("back") || n.Contains("garden");
                if (!d.WalkThrough && d.worksAnother == null) shutOnes++;
                if (named || (!d.WalkThrough && d.worksAnother == null))
                    Debug.Log($"[FindTest] hall: door {d.name}{(d.gameObject.activeInHierarchy ? "" : " (PUT AWAY)")} ({d.kind}, {d.Width:0.00} m wide) at {d.Doorway}: {(d.locked ? "LOCKED" : "not locked")}{(d.secret ? ", a secret one" : "")}{(d.worksAnother != null ? ", the fixed half of " + d.worksAnother.name : "")}{(d.WalkThrough ? ", opens to a push" : ", does not open to a push")}, state {d.State}");
            }
            if (viaAttic)
            {
                var locked = new List<string>(); World.Door terrace = null;
                foreach (var d in World.Door.All)
                {
                    if (d == null || !d.WalkThrough) continue; var pl = PlanDoc.Plan(d.Doorway);
                    if (pl.x < big.x0 || pl.x > big.x1 || pl.y < Mathf.Min(big.y0, big.y1) || pl.y > Mathf.Max(big.y0, big.y1)) continue;
                    var n = Vector3.Cross(Vector3.up, d.Along); var mid = d.Doorway - Vector3.up * 0.6f;
                    if (!Open(mid + n * 1.2f) && !Open(mid - n * 1.2f)) continue;      // (a door between two rooms)
                    if (d.name.Contains("RoofTerrace")) { terrace = d; if (!shut) continue; }
                    d.SetLocked(true); locked.Add(d.name);
                }
                Say(terrace != null && locked.Count > 0, $"locked for this test, every door to the outside but the roof terrace's: {string.Join(", ", locked)}; the roof terrace's door is {(terrace != null ? terrace.name + " at " + terrace.Doorway : "NOT THERE")}");
            }
            var crow = Species.Get("crow");
            if (replay)
            {
                // her way that afternoon, by her own log: on the roof with them (where they came home to her), off it on her
                // wings down to the street, along the street, back on her wings to her front door, in, and a while with the phone
                var roof = new Vector3(-8.99f, 11.17f, -2.65f); me.Warp(roof); yield return new WaitForSeconds(1.5f);
                for (int i = 0; i < 7; i++) pets.Adopt(crow, 21 + i, roof + Vector3.up * (1.5f + 0.2f * i) + Quaternion.Euler(0, i * 51f, 0) * Vector3.forward * 1.5f, 0);
                yield return new WaitForSeconds(25f);
                Debug.Log($"[FindTest] replay: on the roof at {me.transform.position}: {Crows(at)}");
                yield return Go(new Vector3(4.51f, -0.17f, 15.03f), 9f, 4f); yield return new WaitForSeconds(8f);
                yield return Go(Floor(new Vector3(53.33f, 0.38f, 19.46f)), 4f); yield return new WaitForSeconds(4f);
                yield return Go(new Vector3(-11.92f, -0.17f, 2.20f), 9.6f, 14f); yield return new WaitForSeconds(3f);
                Debug.Log($"[FindTest] replay: landed before the front door at {me.transform.position}: {Crows(at)}");
                yield return Go(new Vector3(-13f, at.y + 0.05f, 1.2f), 1.6f); yield return Go(at + Vector3.up * 0.05f, 1.6f);
                for (int k = 0; k < 6; k++) { yield return new WaitForSeconds(5f); Debug.Log($"[FindTest] replay: {(k + 1) * 5} s in the hall at {me.transform.position}: {Crows(at)}"); }
            }
            else if (den)
            {
                // where hers were: up in the attic den, two floors over my head, by the door to the roof terrace
                var terrace = World.Door.All.FirstOrDefault(d => d != null && d.gameObject.activeInHierarchy && d.name.Contains("RoofTerrace") && d.Width > 0.5f);
                if (terrace == null) { Say(false, "no door to the roof terrace"); Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }
                if (denLocked) terrace.SetLocked(true);
                var inn = Vector3.Cross(Vector3.up, terrace.Along); var spot = terrace.Doorway - Vector3.up * 0.2f; if (Open(spot + inn * 2.5f)) inn = -inn; spot += inn * 3.5f;
                for (int i = 0; i < 7; i++) pets.Adopt(crow, 21 + i, spot + Vector3.up * 0.1f * i + Quaternion.Euler(0, i * 51f, 0) * Vector3.forward * 0.5f, 0);
                for (int i = 0; i < Pets.Mine.Count; i++) pets.Stay(i, true);      // (asked to wait up there until they are sent: nothing is saved in a test)
                yield return new WaitForSeconds(3f);
                Debug.Log($"[FindTest] den: the door to the roof terrace ({terrace.name}) is {(terrace.locked ? "LOCKED" : "not locked")}; they are {spot} in the attic den: {Crows(at)}");
                // (waiting, a bird flies round its spot with no walls to it yet: how many of them are still in the room)
                Debug.Log($"[FindTest] den: {Pets.Mine.Count(p => !Out(p.pos))} of 7 are under the den's ceiling as they are sent; out through it already: {string.Join(", ", Pets.Mine.Where(p => Out(p.pos)).Select(p => $"{p.name} at {p.pos}"))}");
            }
            else
            for (int i = 0; i < 7; i++) pets.Adopt(crow, 21 + i, at + Vector3.up * (1.1f + 0.1f * i) + Quaternion.Euler(0, i * 51f, 0) * Vector3.forward * 0.4f, 0);
            if (!replay) yield return new WaitForSeconds(6f);
            Say(Pets.Mine.Count == 7 && !Open(at), $"I stand in {hall.name} ({hall.id}) of {(YourHouse.Doc != null ? "her own house" : "the house as built")} at {at}, under a roof, with {Pets.Mine.Count} crows; the house has {doors} doors, {shutOnes} of them not opening to a push");
            var who = Pets.People().FirstOrDefault(x => x.kind == "Lives around here");
            if (who.name == null) { Say(false, "nobody lives around here to send them after"); Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }
            string said = pets.Find(Enumerable.Range(0, 7), who.num);
            Debug.Log($"[FindTest] hall: sent after {who.name}: '{said}'");
            float t0 = Time.time; var outAt = new float[7]; var gaveUp = new float[7]; var last = new string[7]; var hadWay = new bool[7]; var heldSaid = new bool[7];
            for (int i = 0; i < 7; i++) { outAt[i] = -1; gaveUp[i] = -1; }
            World.Door watched = null; int wasState = 0; bool wasMoving = false; int lines = 0;
            var prev = new Vector3?[7]; var crossed = new int[7];
            while (Time.time - t0 < 150f)
            {
                bool all = true;
                for (int i = 0; i < 7; i++)
                {
                    var p = Pets.Mine[i]; var s = p.scout;
                    if (outAt[i] >= 0 || gaveUp[i] >= 0) continue;
                    // (on its way out it goes through nothing that stops an animal: every step of it is looked at)
                    if (s != null && !s.waiting && prev[i].HasValue)
                    {
                        string hit = Pets.WallNamed(prev[i].Value + Vector3.up * 0.08f, p.pos + Vector3.up * 0.08f);
                        if (hit != null && crossed[i]++ < 3) Debug.Log($"[FindTest] hall: {p.name} went THROUGH {hit} between {prev[i].Value} and {p.pos} ({Vector3.Distance(prev[i].Value, p.pos) * 100f:0.0} cm) after {Time.time - t0:0.0} s, {(s.finding ? "working out a way" : s.exit != null ? $"at point {s.at} of {s.exit.Count} of its way out" : "no way in hand")}");
                    }
                    prev[i] = p.pos;
                    if (s == null || s.waiting) { gaveUp[i] = Time.time - t0; Debug.Log($"[FindTest] hall: {p.name} {(s == null ? "is off the search" : "is shut in (it waits)")} after {gaveUp[i]:0.0} s at {p.pos}: {last[i]}{(s != null ? ", '" + s.why + "'" : "")}"); continue; }
                    if (Out(p.pos) && s.begun && s.exit == null && !s.finding) { outAt[i] = Time.time - t0; Debug.Log($"[FindTest] hall: {p.name} is out under the open sky after {outAt[i]:0.0} s at {p.pos}"); continue; }
                    all = false;
                    last[i] = $"{(s.why != "" ? "'" + s.why + "', " : "")}{(s.finding ? "working out a way" : s.exit != null ? $"on a way out of {s.exit.Count} points, at point {s.at}" : "no way out in hand")}, held up {s.held:0.0} s";
                    if (s.exit != null && !hadWay[i])
                    {
                        hadWay[i] = true; var end = s.exit[s.exit.Count - 1]; var pe = PlanDoc.Plan(end);
                        Debug.Log($"[FindTest] hall: {p.name} has a way out of {s.exit.Count} points after {Time.time - t0:0.0} s, from {p.pos} to {end} (on the plan {pe.x:0.0}, {pe.y:0.0}; {end.y - at.y:0.0} m over the hall floor)");
                        // (what its last stretches go through: a door's leaf may be there, glass and walls may not)
                        for (int q = Mathf.Max(1, s.exit.Count - 3); q < s.exit.Count; q++)
                        {
                            var a = s.exit[q - 1] + Vector3.up * 0.9f; var b = s.exit[q] + Vector3.up * 0.9f;
                            var through = Physics.RaycastAll(a, (b - a).normalized, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance).Select(x => x.collider.name + (x.collider.GetComponentInParent<World.Door>() != null ? " (a door)" : "")).Distinct().ToList();
                            Debug.Log($"[FindTest] hall:   {a} to {b}: through {(through.Count == 0 ? "nothing" : string.Join(", ", through))}");
                            if (through.Count == 0 && !Open(a) && Open(b))
                            {
                                // (out of the house through nothing: what stands to either side of that line, every 5 cm)
                                var dir = (b - a).normalized; var side = Vector3.Cross(Vector3.up, dir).normalized; var scan = new List<string>();
                                for (int o = -8; o <= 8; o++)
                                {
                                    var off = side * (o * 0.05f); var hits = Physics.RaycastAll(a + off, dir, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance).Select(x => x.collider.name).Distinct().ToList();
                                    var back = Physics.RaycastAll(b + off, -dir, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore).Select(x => x.collider.name).Distinct().ToList();
                                    scan.Add($"{o * 5:+0;-0;0} cm: {(hits.Count == 0 ? "-" : string.Join("+", hits))}{(back.Count != hits.Count ? " (from outside: " + (back.Count == 0 ? "-" : string.Join("+", back)) + ")" : "")}");
                                }
                                Debug.Log($"[FindTest] hall:     to either side of it: {string.Join("; ", scan)}");
                            }
                        }
                    }
                    if (s.held > 0f && !heldSaid[i] && s.exit != null && s.at < s.exit.Count)
                    {
                        heldSaid[i] = true; var vel = (s.exit[s.at] + Vector3.up * 0.9f - p.pos).normalized * 4.5f;
                        foreach (var d in World.Door.All)
                        {
                            if (d == null || d.worksAnother != null || !d.InTheWay(p.pos, vel)) continue;
                            Debug.Log($"[FindTest] hall: {p.name} is held up at {p.pos} after {Time.time - t0:0.0} s by {d.name}{(d.gameObject.activeInHierarchy ? "" : " (PUT AWAY)")} ({d.kind}, {d.Width:0.00} m wide, state {d.State}{(d.Moving ? ", moving" : "")}{(d.locked ? ", LOCKED" : "")}{(d.WalkThrough ? "" : ", does not open to a push")}), its doorway at {d.Doorway}");
                            if (watched == null) { watched = d; wasState = d.State; wasMoving = d.Moving; }
                        }
                    }
                }
                if (watched != null && (watched.State != wasState || watched.Moving != wasMoving) && lines < 60)
                {
                    lines++; wasState = watched.State; wasMoving = watched.Moving;
                    Debug.Log($"[FindTest] hall: {Time.time - t0:0.00} s: {watched.name} is {(wasState == 0 ? "shut" : "open (" + wasState + ")")}{(wasMoving ? ", moving" : ", still")}");
                }
                if (all) break;
                yield return null;
            }
            int got = outAt.Count(x => x >= 0);
            Say(crossed.Sum() == 0, crossed.Sum() == 0 ? "on their way out none of them went through anything that stops an animal (every step looked at)" : $"on their way out {crossed.Count(x => x > 0)} of them went THROUGH something ({crossed.Sum()} steps)");
            // (the doors that are put away with the house as it was built: there, measured as in her own game, and nobody's doors)
            var away = UnityEngine.Object.FindObjectsByType<World.Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => !d.gameObject.activeInHierarchy).ToList();
            Say(World.Door.All.All(d => d != null && d.gameObject.activeInHierarchy) && (YourHouse.Doc == null || away.Count(d => d.Width > 0.5f) >= 5),
                $"{away.Count} doors are put away ({away.Count(d => d.Width > 0.5f)} of them measured, as in her own game): {World.Door.All.Count(d => d == null || !d.gameObject.activeInHierarchy)} of them in the list of doors");
            if (shut)
            {
                // every door to the outside is locked: nobody gets out; each waits, and says so on the phone
                int waits = Pets.Mine.Count(p => p.scout != null && p.scout.shutTold && (p.scout.waiting || p.scout.trying));
                Say(got == 0 && waits == 7 && Pets.Mine.All(p => Pets.TaskOf(p) == "Shut in: goes when a way opens"), $"every door to the outside is locked: {got} of 7 got out, {waits} wait shut in (the phone says '{Pets.TaskOf(Pets.Mine[0])}'); {Pets.Ways} ways worked out, {Pets.NoWays} found none");
                // they stay in while it is locked (one of them looks again every few seconds, in turn)
                float t1 = Time.time; var strays = new List<string>(); var strayed = new bool[7]; int ways1 = Pets.Ways;
                while (Time.time - t1 < 24f)
                {
                    for (int i = 0; i < 7; i++) if (!strayed[i] && Out(Pets.Mine[i].pos)) { strayed[i] = true; var p = Pets.Mine[i]; strays.Add($"{p.name} at {p.pos} after {Time.time - t1:0.0} s ({(p.scout == null ? "off the search" : p.scout.waiting ? "waiting" : "looking for a way")}, {(p.bird == null ? "?" : p.bird.mode == Pets.Perched ? "sitting" : "flying")})"); }
                    yield return null;
                }
                Say(strays.Count == 0 && Pets.Ways > ways1, strays.Count == 0 ? $"for 24 s more with every door locked none of them is out of doors ({Pets.Ways - ways1} more looks for a way)" : $"with every door locked, {strays.Count} got out of doors all the same: {string.Join("; ", strays)}");
                // the front door is unlocked: they set off by themselves
                var frontDoor = World.Door.All.FirstOrDefault(d => d != null && d.name.Contains("Front") && d.Width > 0.5f);
                if (frontDoor != null) frontDoor.SetLocked(false);
                float t2 = Time.time; var freeAt = new float[7]; for (int i = 0; i < 7; i++) freeAt[i] = strayed[i] ? 0f : -1f;
                while (Time.time - t2 < 70f && freeAt.Any(x => x < 0))
                {
                    for (int i = 0; i < 7; i++) { var p = Pets.Mine[i]; if (freeAt[i] < 0 && p.scout != null && !p.scout.waiting && p.scout.begun && p.scout.exit == null && !p.scout.finding && Out(p.pos)) { freeAt[i] = Time.time - t2; Debug.Log($"[FindTest] shut: {p.name} is out under the open sky {freeAt[i]:0.0} s after the front door was unlocked, at {p.pos}"); } }
                    yield return null;
                }
                int freed = freeAt.Count(x => x >= 0);
                Say(frontDoor != null && freed == 7 && strays.Count == 0, $"{(frontDoor != null ? frontDoor.name : "NO FRONT DOOR")} unlocked: {freed} of 7 went out by themselves{(freed > 0 ? $" (the first after {freeAt.Where(x => x >= 0).Min():0.0} s, the last after {freeAt.Max():0.0} s)" : "")}; still in: {string.Join(", ", Pets.Mine.Where((p, i) => freeAt[i] < 0).Select(p => $"{p.name} at {p.pos} ({(p.scout == null ? "off the search" : p.scout.waiting ? "waiting" : p.scout.finding ? "working out a way" : "on its way")}, '{p.scout?.why}')"))}");
            }
            else
            Say(got == 7, $"{got} of 7 came out under the open sky{(got > 0 ? $" (the first after {outAt.Where(x => x >= 0).Min():0.0} s, the last after {outAt.Max():0.0} s)" : "")}; {gaveUp.Count(x => x >= 0)} shut in; {Pets.Ways} ways worked out, {Pets.NoWays} found none");
            pets.CallBack(-1);
            Debug.Log(_bad == 0 ? "[FindTest] done: 0 wrong" : $"[FindTest] done: {_bad} wrong");
        }

        /// <summary>-tg-findtest stairs: two dogs and a fox with me in the attic den of her own house, two floors up, sent
        /// after somebody who lives around here. On foot they must come down the stairs and out by a door that opens to
        /// a push, and no step of theirs may go through anything that stops an animal.</summary>
        IEnumerator Stairs(Vector3 front)
        {
            var me = _me; var pets = Pets.One;
            if (pets == null) { Say(false, "no pets"); Debug.Log("[FindTest] done: 1 wrong"); yield break; }
            if (Wildlife.One != null) { Wildlife.OnlyPut = true; Wildlife.One.Clear(); }
            var terrace = World.Door.All.FirstOrDefault(d => d != null && d.gameObject.activeInHierarchy && d.name.Contains("RoofTerrace") && d.Width > 0.5f);
            if (terrace == null) { Say(false, "no door to the roof terrace"); Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }
            var inn = Vector3.Cross(Vector3.up, terrace.Along); var spot = terrace.Doorway - Vector3.up * 0.2f; if (Open(spot + inn * 2.5f)) inn = -inn; spot = Floor(spot + inn * 3.5f, 1f);
            me.Warp(spot + Vector3.up * 0.05f); yield return new WaitForSeconds(2f);
            var dog = Species.Get("village_dog"); var fox = Species.Get("fox");
            pets.Adopt(dog, 31, spot + Vector3.right * 0.6f, 0); pets.Adopt(dog, 32, spot - Vector3.right * 0.6f, 0); pets.Adopt(fox, 5, spot + Vector3.forward * 0.6f, 0);
            yield return new WaitForSeconds(4f);
            Say(Pets.Mine.Count == 3 && !Open(spot) && spot.y > front.y + 4f, $"I stand in the attic den of {(YourHouse.Doc != null ? "her own house" : "the house as built")} at {spot}, {spot.y - front.y:0.0} m over the street, under a roof, with {string.Join(", ", Pets.Mine.Select(p => p.name + " the " + p.species))}");
            var who = Pets.People().FirstOrDefault(x => x.kind == "Lives around here");
            if (who.name == null) { Say(false, "nobody lives around here to send them after"); Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }
            string said = pets.Find(Enumerable.Range(0, 3), who.num);
            Debug.Log($"[FindTest] stairs: sent after {who.name}: '{said}'");
            float t0 = Time.time; var outAt = new float[] { -1, -1, -1 }; var prev = new Vector3?[3]; var crossed = new int[3]; var lowest = new float[] { 99, 99, 99 }; var said2 = new bool[3];
            while (Time.time - t0 < 150f && outAt.Any(x => x < 0))
            {
                for (int i = 0; i < 3; i++)
                {
                    var p = Pets.Mine[i]; var s = p.scout; if (outAt[i] >= 0) continue;
                    if (s == null || s.waiting) { if (!said2[i]) { said2[i] = true; Debug.Log($"[FindTest] stairs: {p.name} {(s == null ? "is off the search" : "is shut in (it waits)")} after {Time.time - t0:0.0} s at {p.pos}{(s != null ? ", '" + s.why + "'" : "")}"); } continue; }
                    if (prev[i].HasValue)
                    {
                        string hit = Pets.WallNamed(prev[i].Value + Vector3.up * 0.3f, p.pos + Vector3.up * 0.3f);
                        if (hit != null && crossed[i]++ < 3) Debug.Log($"[FindTest] stairs: {p.name} went THROUGH {hit} between {prev[i].Value} and {p.pos} after {Time.time - t0:0.0} s");
                    }
                    prev[i] = p.pos; lowest[i] = Mathf.Min(lowest[i], p.pos.y - front.y);
                    if (Open(p.pos) && p.pos.y < front.y + 1.5f) { outAt[i] = Time.time - t0; Debug.Log($"[FindTest] stairs: {p.name} is out of doors on the ground after {outAt[i]:0.0} s at {p.pos}"); }
                }
                yield return null;
            }
            int got = outAt.Count(x => x >= 0);
            Say(got == 3, $"{got} of 3 came down {spot.y - front.y:0.0} m of stairs and out of doors on foot{(got > 0 ? $" (the first after {outAt.Where(x => x >= 0).Min():0.0} s, the last after {outAt.Max():0.0} s)" : "")}; {Pets.Ways} ways worked out, {Pets.NoWays} found none{(got < 3 ? "; still in: " + string.Join(", ", Pets.Mine.Where((p, i) => outAt[i] < 0).Select(p => $"{p.name} at {p.pos} ({(p.scout == null ? "off the search" : p.scout.waiting ? "waiting" : p.scout.finding ? "working out a way" : "on its way")}, '{p.scout?.why}')")) : "")}");
            Say(crossed.Sum() == 0, crossed.Sum() == 0 ? "no step of theirs went through anything that stops an animal" : $"{crossed.Count(x => x > 0)} of them went THROUGH something ({crossed.Sum()} steps)");
            pets.CallBack(-1);
            Debug.Log(_bad == 0 ? "[FindTest] done: 0 wrong" : $"[FindTest] done: {_bad} wrong");
        }

        IEnumerator Guest(Vector3 front, Vector3 far)
        {
            var me = _me; me.Warp(far + Vector3.up * 0.05f); me.SetLook(90, 0);
            // (joining puts me in the host's house when their street arrives: back out to my spot whenever I am not on it)
            float until = Time.time + 330f, check = 0; int puts = 1;
            while (Time.time < until && Pets.LastTold == null)
            {
                yield return null;
                if (Time.time > check) { check = Time.time + 1f; if (Vector3.Distance(me.transform.position, far) > 3f) { me.Warp(Floor(far) + Vector3.up * 0.05f); puts++; } }
            }
            Debug.Log($"[FindTest] guest: standing at {me.transform.position} (put there {puts} times)");
            Say(Pets.LastTold != null && Pets.LastTold.Contains("watching you"), $"told: '{Pets.LastTold}'");
            int seen = Pets.One != null ? Pets.One.OthersCount(0) : 0;
            yield return new WaitForSeconds(62f);
            // a walk along the street
            var a = me.transform.position; var dir = (front - a); dir.y = 0; dir = dir.normalized; float gone = 0;
            while (gone < 14f) { gone += 2.2f * Time.deltaTime; me.Warp(Floor(a + dir * gone) + Vector3.up * 0.05f); yield return null; }
            yield return new WaitForSeconds(9f);
            // and away: far out of anybody's sight
            me.Warp(Floor(a - dir * 420f + Vector3.up * 60f, 80f) + Vector3.up * 0.05f);
            float t0 = Time.time; while (Time.time - t0 < 60f && (Pets.LastTold == null || !Pets.LastTold.Contains("stopped"))) yield return null;
            Say(seen >= 3 && Pets.LastTold != null && Pets.LastTold.Contains("stopped watching you"), $"saw {seen} of their pets; told at the end: '{Pets.LastTold}'");
            Debug.Log(_bad == 0 ? "[FindTest] guest done: 0 wrong" : $"[FindTest] guest done: {_bad} wrong");
        }
    }
}
