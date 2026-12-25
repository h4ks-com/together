using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>The Pets app's orders and what a search does when it has found somebody (Pets.Orders.cs, Pets.Home.cs;
    /// her words of 2026-12-24: "how can I send one or more pets home? how can I select all dogs? ... options to
    /// follow/stalk, keep waypoint updated, options to make lots of noise around them").
    /// -tg-findtest home: one game, in the house as she has it (read, never written). Two dogs and three crows are sent
    /// home through the phone's own bridge, live there for a while, are called from far off, told to wait, sent home
    /// again, and looked at from a friend's world. Every step of the dogs is looked at for going through a wall.
    /// -tg-findtest host2 / guest2: two games. Two crows and a fox are sent after the guest to stalk them; then the
    /// waypoint is told to stay where they were found, they are told to follow, one is called back, and the rest are
    /// told to come back and say where the guest is. Then two are sent again only to say where.
    /// Silent; nothing of hers is saved.</summary>
    public partial class FindTest
    {
        static JToken Pets_(JObject a) => Phone.PhoneBridge.TestDo("pets", a);
        static JToken PetsState() => Phone.PhoneBridge.TestState()["pets"];
        static string Buttons(JToken st, int row) => string.Join(", ", (st?["groups"] as JArray ?? new JArray()).Where(g => (int)g["row"] == row).Select(g => $"{(string)g["label"]} {(g["which"] as JArray)?.Count}"));
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        IEnumerator Home(Vector3 front, Vector3 far)
        {
            var me = _me; var pets = Pets.One; var doc = YourHouse.Doc ?? YourHouse.Editable();
            if (pets == null || doc == null) { Say(false, pets == null ? "no pets" : "no plan of the house"); Debug.Log("[FindTest] done: 1 wrong"); yield break; }
            if (Wildlife.One != null) { Wildlife.OnlyPut = true; Wildlife.One.Clear(); }
            Pets.HomeRests = 0.05f; Pets.HomeAfter = 0.5f;
            var hall = doc.rooms.FirstOrDefault(r => r.id == "G_HallS") ?? doc.rooms.FirstOrDefault(r => r.kind == "hall" && r.storey == "G") ?? doc.rooms.FirstOrDefault(r => r.kind == "hall");
            if (hall == null) { Say(false, "the house has no hall"); Debug.Log("[FindTest] done: 1 wrong"); yield break; }
            float z = doc.storeys.First(s => s.id == hall.storey).z;
            var over = PlanDoc.World((hall.x0 + hall.x1) / 2, (hall.y0 + hall.y1) / 2, z + 1.2f);
            var at = Physics.Raycast(over, Vector3.down, out var fl, 3f, ~0, QueryTriggerInteraction.Ignore) ? fl.point : over - Vector3.up * 1.2f;
            me.Warp(at + Vector3.up * 0.05f); yield return new WaitForSeconds(2f);
            var dog = Species.Get("village_dog"); var crow = Species.Get("crow");
            pets.Adopt(dog, 31, at + Vector3.right * 0.6f, 0); pets.Adopt(dog, 32, at - Vector3.right * 0.6f, 0);
            for (int i = 0; i < 3; i++) pets.Adopt(crow, 21 + i, at + Vector3.up * (1.1f + 0.1f * i) + Quaternion.Euler(0, i * 51f, 0) * Vector3.forward * 0.4f, 0);
            yield return new WaitForSeconds(5f);
            Say(Pets.Mine.Count == 5 && !Open(at), $"I stand in {hall.name} of {(YourHouse.Doc != null ? "her own house" : "the house as built")} at {at}, under a roof, with {string.Join(", ", Pets.Mine.Select(p => p.name + " the " + p.species))}");

            // ---- what the phone is given to draw: the pick buttons, the orders, a picture and a place for each
            {
                var st = PetsState(); string kinds = Buttons(st, 0), where = Buttons(st, 1);
                string orders = string.Join(", ", (st["orders"] as JArray).Select(o => (string)o["name"])), ways = string.Join(", ", (st["ways"] as JArray).Select(o => (string)o["name"]));
                var first = st["mine"][0]; var third = st["mine"][2];
                Say(kinds == "All 5, Dogs 2, Crows 3" && where == "With you 5", $"the pick buttons are made from the pets there are: [{kinds}] and [{where}]");
                Say(orders == "Come to me, Go home, Wait here" && ways == "Follow, Stalk, Come back", $"the orders it offers: {orders}; when they have found somebody: {ways}");
                Say((string)first["pic"] == "animal_village_dog" && (string)third["pic"] == "animal_crow" && (string)first["state"] == "with" && (string)first["line"] == "With you" && (string)first["tone"] == "with",
                    $"a tile each: {(string)first["name"]} has the picture {(string)first["pic"]}, '{(string)first["line"]}'; {(string)third["name"]} has {(string)third["pic"]}");
            }

            // ---- sent home from inside the house: they are at home there and then, and live in and round it
            string said = (string)Pets_(new JObject { ["order"] = "home", ["which"] = new JArray(0, 1, 2, 3, 4) })["said"]; yield return null; yield return null;
            Say(Pets.Mine.All(p => p.home && !p.stay && p.scout == null && Pets.StateOf(p) == "home" && Pets.TaskOf(p) == "At home"), $"sent home from the hall: '{said}'; each is '{Pets.TaskOf(Pets.Mine[0])}'");
            Say(JsonUtility.ToJson(Pets.Mine[0]).Contains("\"home\":true"), "that it is at home is in what is written of it (so it is at home when the game is opened again)");
            float t0 = Time.time; var prev = new Vector3?[5]; var crossed = new int[5]; int offPlot = 0; float low = 99; var outAt = new float[] { 0, 0, -1, -1, -1 }; int sat = 0, satOff = 0; var did = new HashSet<byte>(); float farthest = 0;
            while (Time.time - t0 < 90f)
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = Pets.Mine[i]; if (p.body == null) continue;
                    if (i < 2)
                    {
                        did.Add(p.state);
                        // (every 5 cm of its going, as one line: a shuffle of a hair's width where it stands against something is no step)
                        if (!prev[i].HasValue) prev[i] = p.pos;
                        else if ((p.pos - prev[i].Value).sqrMagnitude > 0.05f * 0.05f) { string hit = Pets.WallNamed(prev[i].Value + Vector3.up * 0.3f, p.pos + Vector3.up * 0.3f); if (hit != null && crossed[i]++ < 3) Debug.Log($"[FindTest] home: {p.name} went THROUGH {hit} between {prev[i].Value} and {p.pos} after {Time.time - t0:0.0} s"); prev[i] = p.pos; }
                        if (!Pets.OnMyPlot(p.pos) && offPlot++ < 3) Debug.Log($"[FindTest] home: {p.name} is OFF my plot at {p.pos} after {Time.time - t0:0.0} s");
                    }
                    else
                    {
                        if (outAt[i] < 0 && Out(p.pos)) { outAt[i] = Time.time - t0; Debug.Log($"[FindTest] home: {p.name} is out under the open sky after {outAt[i]:0.0} s at {p.pos}"); }
                        if (Physics.Raycast(p.pos + Vector3.up * 0.1f, Vector3.down, out var u, 30f, ~0, QueryTriggerInteraction.Ignore) && World.Ground.Is(u.collider)) low = Mathf.Min(low, u.distance);
                        // (how far outside my plot it is, in the air or sitting; and it never sits off it)
                        var pl = PlanDoc.Plan(p.pos); var h = Together.Build.StreetDoc.Home;
                        float ox = Mathf.Max(Mathf.Min(h.x0, h.x1) - pl.x, 0f, pl.x - Mathf.Max(h.x0, h.x1)), oy = Mathf.Max(Mathf.Min(h.y0, h.y1) - pl.y, 0f, pl.y - Mathf.Max(h.y0, h.y1));
                        if (outAt[i] >= 0) farthest = Mathf.Max(farthest, Mathf.Sqrt(ox * ox + oy * oy));
                        if (p.bird != null && p.bird.mode == Pets.Perched && !Pets.OnMyPlot(p.pos) && satOff++ < 3) Debug.Log($"[FindTest] home: {p.name} SITS OFF my plot at {p.pos} after {Time.time - t0:0.0} s");
                    }
                }
                sat = Mathf.Max(sat, Pets.Mine.Skip(2).Count(p => p.bird != null && p.bird.mode == Pets.Perched));
                if (Time.time - t0 > 60f && Pets.HomeArrived >= 4 && outAt.All(x => x >= 0) && sat > 0) break;
                yield return null;
            }
            string states = string.Join(", ", did.OrderBy(x => x).Select(x => x == Creature.Idle ? "standing" : x == Creature.Walk ? "walking" : x == Creature.Run ? "running" : x == Creature.Sit ? "sitting" : x == Creature.Sleep ? "asleep" : "state " + x));
            Say(Pets.HomeWalks >= 3 && Pets.HomeArrived >= 2 && did.Contains(Creature.Walk), $"at home for {Time.time - t0:0} s (rests a twentieth as long as in play) the two dogs set out for {Pets.HomeWalks} spots in the house and its garden and got to {Pets.HomeArrived} of them; they were seen {states}");
            Say(crossed.Sum() == 0 && offPlot == 0, crossed.Sum() == 0 && offPlot == 0 ? "no step of the dogs went through anything that stops an animal, and none left my plot" : $"the dogs went THROUGH something on {crossed.Sum()} steps, and were off my plot on {offPlot} looks");
            Say(Pets.HomeAgain == 0, $"a room it found no way to is not set out for again ({Pets.HomeWalks - Pets.HomeArrived} given up, {Pets.HomeAgain} set out for a second time)");
            Say(outAt.Skip(2).All(x => x >= 0) && low > 0.4f && farthest < 15f && satOff == 0 && pets.HomeGather.HasValue, $"the crows went out to the garden by themselves (under the open sky after {outAt[2]:0.0}, {outAt[3]:0.0} and {outAt[4]:0.0} s), at most {sat} at a time sitting on something high, never lower than {low:0.00} m over the ground, never further than {farthest:0.0} m outside my plot in the air, sitting off it on {satOff} looks{(pets.HomeGather.HasValue ? "" : " (NO GATHERING SPOT)")}");

            // ---- I go far off: none of them follows
            me.Warp(far + Vector3.up * 0.05f); yield return new WaitForSeconds(12f);
            Say(Pets.Mine.Take(2).All(p => Pets.OnMyPlot(p.pos)) && Pets.Mine.All(p => Vector3.Distance(p.pos, me.transform.position) > 25f && Pets.StateOf(p) == "home"),
                $"I am {Vector3.Distance(me.transform.position, at):0} m from the hall: none of them came after me ({string.Join(", ", Pets.Mine.Select(p => $"{p.name} {Vector3.Distance(p.pos, me.transform.position):0} m off"))})");

            // ---- Come to me: a dog and a crow, from home, by a real way
            said = (string)Pets_(new JObject { ["order"] = "come", ["which"] = new JArray(0, 2) })["said"]; yield return null;
            Say(Pets.TaskOf(Pets.Mine[0]) == "Coming back to you" && Pets.StateOf(Pets.Mine[0]) == "way" && !Pets.Mine[0].home && Pets.Mine[1].home, $"called from {Vector3.Distance(Pets.Mine[0].pos, me.transform.position):0} m off: '{said}'; {Pets.Mine[0].name} is '{Pets.TaskOf(Pets.Mine[0])}'");
            float t1 = Time.time; prev[0] = null; int cross1 = 0;
            while (Time.time - t1 < 150f && (Pets.Mine[0].scout != null || Pets.Mine[2].scout != null))
            {
                var p = Pets.Mine[0];
                if (p.scout == null || !prev[0].HasValue) prev[0] = p.pos;
                else if ((p.pos - prev[0].Value).sqrMagnitude > 0.05f * 0.05f) { string hit = Pets.WallNamed(prev[0].Value + Vector3.up * 0.3f, p.pos + Vector3.up * 0.3f); if (hit != null && cross1++ < 3) Debug.Log($"[FindTest] home: coming to me, {p.name} went THROUGH {hit} between {prev[0].Value} and {p.pos}"); prev[0] = p.pos; }
                yield return null;
            }
            yield return new WaitForSeconds(3f);
            Say(Pets.Mine[0].scout == null && Pets.Mine[2].scout == null && Vector3.Distance(Pets.Mine[0].pos, me.transform.position) < 6f && Vector3.Distance(Pets.Mine[2].pos, me.transform.position) < 25f && Pets.StateOf(Pets.Mine[0]) == "with" && cross1 == 0,
                $"with me after {Time.time - t1 - 3f:0} s: {Pets.Mine[0].name} {Vector3.Distance(Pets.Mine[0].pos, me.transform.position):0.0} m off, {Pets.Mine[2].name} {Vector3.Distance(Pets.Mine[2].pos, me.transform.position):0.0} m off; the dog went through {(cross1 == 0 ? "nothing" : cross1 + " things")} on its way");
            Say(new[] { 1, 3, 4 }.All(i => Pets.StateOf(Pets.Mine[i]) == "home" && Vector3.Distance(Pets.Mine[i].pos, me.transform.position) > 25f), "the three that were not called are still at home");

            // ---- Wait here: the other dog comes from home to where I stand, and waits there
            said = (string)Pets_(new JObject { ["order"] = "wait", ["which"] = new JArray(1) })["said"]; yield return null;
            Say(Pets.Mine[1].stay && Pets.Mine[1].stayIn == "mine" && !Pets.Mine[1].home && Pets.TaskOf(Pets.Mine[1]) == "Coming to wait", $"told to wait here, from home: '{said}'; {Pets.Mine[1].name} is '{Pets.TaskOf(Pets.Mine[1])}'");
            float t2 = Time.time; while (Time.time - t2 < 150f && Pets.Mine[1].scout != null) yield return null; yield return new WaitForSeconds(2f);
            Say(Pets.Mine[1].scout == null && Flat(Pets.Mine[1].pos, me.transform.position) < 2.5f && Vector3.Distance(Pets.Mine[1].stayAt, Pets.Mine[1].pos) < 0.05f && Pets.StateOf(Pets.Mine[1]) == "wait",
                $"it waits {Flat(Pets.Mine[1].pos, me.transform.position):0.0} m from me after {Time.time - t2 - 2f:0} s (its spot is where it stopped: {Vector3.Distance(Pets.Mine[1].stayAt, Pets.Mine[1].pos):0.00} m off)");

            // ---- Go home, from far off: on its own feet, in at the gate
            said = (string)Pets_(new JObject { ["order"] = "home", ["which"] = new JArray(0) })["said"]; yield return null;
            Say(Pets.Mine[0].home && Pets.Mine[0].scout != null && Pets.TaskOf(Pets.Mine[0]) == "Going home", $"sent home from {Vector3.Distance(Pets.Mine[0].pos, at):0} m off: '{said}'; {Pets.Mine[0].name} is '{Pets.TaskOf(Pets.Mine[0])}'");
            float t3 = Time.time; prev[0] = null; int cross3 = 0;
            while (Time.time - t3 < 200f && Pets.Mine[0].scout != null)
            {
                var p = Pets.Mine[0];
                if (!prev[0].HasValue) prev[0] = p.pos;
                else if ((p.pos - prev[0].Value).sqrMagnitude > 0.05f * 0.05f) { string hit = Pets.WallNamed(prev[0].Value + Vector3.up * 0.3f, p.pos + Vector3.up * 0.3f); if (hit != null && cross3++ < 3) Debug.Log($"[FindTest] home: going home, {p.name} went THROUGH {hit} between {prev[0].Value} and {p.pos}"); prev[0] = p.pos; }
                yield return null;
            }
            Say(Pets.Mine[0].scout == null && Pets.OnMyPlot(Pets.Mine[0].pos) && Pets.StateOf(Pets.Mine[0]) == "home" && cross3 == 0, $"at home after {Time.time - t3:0} s, on my plot at {Pets.Mine[0].pos}, through {(cross3 == 0 ? "nothing" : cross3 + " things")} on its way");

            // ---- in a friend's world: the ones at home, and the one that waits in mine, are not here and can't be called
            Pets.TestWorld = "room:somebody"; yield return null; yield return null; yield return null;
            Say(Pets.Mine[0].body == null && Pets.TaskOf(Pets.Mine[0]) == "At home, in your own world" && Pets.Mine[1].body == null && Pets.Mine[2].body != null && Pets.StateOf(Pets.Mine[0]) == "away",
                $"in somebody else's world: {Pets.Mine[0].name} is '{Pets.TaskOf(Pets.Mine[0])}' (no body here), {Pets.Mine[1].name} is '{Pets.TaskOf(Pets.Mine[1])}', {Pets.Mine[2].name} is with me");
            said = (string)Pets_(new JObject { ["order"] = "come", ["which"] = new JArray(0) })["said"];
            Say(said.Contains("in another world and can't hear you from here") && Pets.Mine[0].home, $"called from there: '{said}'");
            said = (string)Pets_(new JObject { ["order"] = "home", ["which"] = new JArray(2) })["said"]; yield return null;
            float t4 = Time.time; while (Time.time - t4 < 100f && Pets.Mine[2].scout != null) yield return null; yield return null; yield return null;
            Say(said.Contains("to your own world") && Pets.Mine[2].scout == null && Pets.Mine[2].home && Pets.Mine[2].body == null, $"the crow sent home from there: '{said}'; gone from this world after {Time.time - t4:0} s ('{Pets.TaskOf(Pets.Mine[2])}')");
            Pets.TestWorld = null; yield return new WaitForSeconds(2.5f);
            Say(Pets.Mine[0].body != null && Pets.OnMyPlot(Pets.Mine[0].pos) && Pets.Mine[2].body != null && Pets.OnMyPlot(Pets.Mine[2].pos) && Pets.Mine[1].body != null && Vector3.Distance(Pets.Mine[1].pos, Pets.Mine[1].stayAt) < 0.05f,
                $"back in my own world: {Pets.Mine[0].name} and {Pets.Mine[2].name} are at home (on my plot), {Pets.Mine[1].name} waits where it was left");

            // ---- the pick buttons keep up; and more kinds make more of them
            {
                string where = Buttons(PetsState(), 1);
                Say(where == "At home 4, Waiting 1", $"where they are now: [{where}]");
                pets.Adopt(Species.Get("chihuahua"), 41, me.transform.position + Vector3.right, 0); pets.Adopt(Species.Get("fox"), 5, me.transform.position - Vector3.right, 0); pets.Adopt(Species.Get("pigeon"), 51, me.transform.position + Vector3.up * 2f, 0);
                yield return null;
                string kinds = Buttons(PetsState(), 0);
                Say(kinds == "All 8, Dogs 3, Village dogs 2, Chihuahuas 1, Birds 4, Crows 3, Pigeons 1, Foxes 1", $"with a chihuahua, a fox and a pigeon as well: [{kinds}]");
            }
            Debug.Log(_bad == 0 ? "[FindTest] done: 0 wrong" : $"[FindTest] done: {_bad} wrong");
        }

        /// <summary>-tg-findtest host2: what a search does when it has found somebody, and its two switches.</summary>
        IEnumerator Options(Vector3 front, Vector3 far, string plot)
        {
            var me = _me; var net = NetGame.Instance; var big = StreetDoc.Home;
            float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(3f);
            var wl = Wildlife.One; var pets = Pets.One; var bee = net.Others.FirstOrDefault();
            if (pets == null || bee == null) { Say(false, "no pets, or nobody to find"); Debug.Log("[FindTest] done: 1 wrong"); yield break; }
            wait = Time.time + 90f; while (Vector3.Distance(bee.transform.position, far) > 6f && Time.time < wait) yield return null; yield return new WaitForSeconds(2f);
            if (wl != null) { Wildlife.OnlyPut = true; wl.Clear(); }
            UI.Waypoints.Silent = true;
            // (out of doors before the house, so that this is about what they do with the one they find, not about getting out)
            me.Warp(front + Vector3.up * 0.05f); yield return new WaitForSeconds(2f);
            var crow = Species.Get("crow"); var fox = Species.Get("fox");
            pets.Adopt(crow, 11, front + Vector3.up * 1.2f, 0); pets.Adopt(crow, 12, front + Vector3.up * 1.4f, 0); pets.Adopt(fox, 5, front + Vector3.right * 0.6f, 0);
            yield return new WaitForSeconds(4f);
            Say(Pets.Mine.Count == 3 && Vector3.Distance(bee.transform.position, far) < 6f, $"I stand before my house with {string.Join(", ", Pets.Mine.Select(p => p.name))}; Bee is {Vector3.Distance(bee.transform.position, me.transform.position):0} m off, outside {plot}");

            // ---- sent with nothing said about what to do then: they stalk (her word for it)
            string said = (string)Pets_(new JObject { ["find"] = (int)bee.id, ["which"] = new JArray(0, 1, 2) })["said"]; var h = pets.Hunts.FirstOrDefault();
            if (h == null) { Say(false, $"not sent: '{said}'"); Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }
            float t0 = Time.time; while (Time.time - t0 < 200f && !h.found) yield return null;
            Say(h.found && h.after == Pets.AfterStalk && h.keep && !h.noise, $"sent: '{said}'; found after {Time.time - t0:0} s by {h.finder}");
            if (!h.found) { Debug.Log($"[FindTest] done: {_bad} wrong"); yield break; }
            float tf = Time.time; var mark = UI.Waypoints.All.FirstOrDefault(w => w.watched); var foundAt = h.foundAt;
            // (hanging back, up high and out of the way: looked at from 18 to 38 s after they were found)
            float foxLeast = 999, foxMost = 0, birdsNear = 999, birdsLow = 999; int calls0 = 0;
            while (Time.time - tf < 38f)
            {
                yield return null; if (Time.time - tf < 18f) continue;
                var b = bee.transform.position; float f = Flat(Pets.Mine[2].pos, b); foxLeast = Mathf.Min(foxLeast, f); foxMost = Mathf.Max(foxMost, f);
                for (int i = 0; i < 2; i++) { var p = Pets.Mine[i]; float flat = Flat(p.pos, b), up = p.pos.y - b.y; if (flat < 5f && up < 4f) { birdsNear = Mathf.Min(birdsNear, flat); birdsLow = Mathf.Min(birdsLow, up); } }
            }
            calls0 = Pets.Mine.Sum(p => p.body != null ? p.body.Said : 0);
            Say(foxLeast > 6f && foxMost < 22f && Pets.TaskOf(Pets.Mine[2]) == "Stalking Bee", $"stalking: the fox kept {foxLeast:0.0} to {foxMost:0.0} m from Bee ('{Pets.TaskOf(Pets.Mine[2])}')");
            Say(birdsNear > 900f, birdsNear > 900f ? $"stalking: neither crow was ever both within 5 m of Bee and less than 4 m over their feet ({string.Join(", ", Pets.Mine.Take(2).Select(p => $"{p.name} {Flat(p.pos, bee.transform.position):0.0} m off, {p.pos.y - bee.transform.position.y:0.0} m up, {(p.bird != null && p.bird.mode == Pets.Perched ? "sitting" : "flying")}"))})" : $"stalking, a crow came as near as {birdsNear:0.0} m to Bee, {birdsLow:0.0} m over their feet");

            // ---- the waypoint told to stay where they were found: Bee walks on, it does not
            said = (string)Pets_(new JObject { ["hunt"] = (int)bee.id, ["keep"] = false })["said"]; yield return null; yield return null;
            Say(mark != null && mark.name == "Bee (found here)" && Vector3.Distance(mark.spot, foundAt) < 0.01f, $"keep the waypoint updated, off: '{said}'; it says '{mark?.name}', {(mark != null ? Vector3.Distance(mark.spot, foundAt) : -1):0.00} m from where they were found");
            var was = bee.transform.position; float t1 = Time.time; bool moved = false;
            while (Time.time - t1 < 60f && !moved) { yield return null; moved = Vector3.Distance(bee.transform.position, was) > 10f; }
            yield return new WaitForSeconds(3f);
            Say(moved && mark != null && Vector3.Distance(mark.spot, foundAt) < 0.01f && Vector3.Distance(mark.spot, bee.transform.position) > 8f, $"Bee walked {Vector3.Distance(bee.transform.position, was):0} m: the waypoint is still where they were found, {(mark != null ? Vector3.Distance(mark.spot, bee.transform.position) : -1):0.0} m from them");
            said = (string)Pets_(new JObject { ["hunt"] = (int)bee.id, ["keep"] = true })["said"]; yield return new WaitForSeconds(2f);
            Say(mark != null && mark.name == "Bee" && Vector3.Distance(mark.spot, bee.transform.position) < 2.5f, $"on again: '{said}'; the waypoint is {(mark != null ? Vector3.Distance(mark.spot, bee.transform.position) : -1):0.0} m from Bee ('{mark?.name}')");

            // ---- told to follow: right beside them, in plain view
            said = (string)Pets_(new JObject { ["hunt"] = (int)bee.id, ["after"] = Pets.AfterFollow })["said"];
            float t2 = Time.time; float foxNear = 999, c0 = 999, c1 = 999;
            while (Time.time - t2 < 40f)
            {
                yield return null; var b = bee.transform.position; foxNear = Flat(Pets.Mine[2].pos, b); c0 = Vector3.Distance(Pets.Mine[0].pos, b); c1 = Vector3.Distance(Pets.Mine[1].pos, b);
                if (Time.time - t2 > 12f && foxNear < 3.5f && c0 < 12f && c1 < 12f) break;
            }
            Say(foxNear < 3.5f && c0 < 12f && c1 < 12f && Pets.TaskOf(Pets.Mine[2]) == "Following Bee", $"told to follow: '{said}'; after {Time.time - t2:0} s the fox is {foxNear:0.0} m from Bee, the crows {c0:0.0} and {c1:0.0} m ('{Pets.TaskOf(Pets.Mine[2])}')");

            // ---- noise: every one of them calls every second or two, at its full voice, until it is switched off
            int quiet = Pets.Mine.Sum(p => p.body.Said) - calls0; float quietFor = Time.time - tf - 38f;
            said = (string)Pets_(new JObject { ["hunt"] = (int)bee.id, ["noise"] = true })["said"];
            var had = Pets.Mine.Select(p => p.body.Said).ToArray(); yield return new WaitForSeconds(10f);
            var made = Pets.Mine.Select((p, i) => p.body.Said - had[i]).ToArray(); bool rowdy = Pets.Mine.All(p => p.rowdy && p.body.rowdy);
            Say(made.All(x => x >= 4 && x <= 8) && rowdy && (bool)PetsState()["hunts"][0]["noise"], $"make noise, on: '{said}'; in 10 s they called {string.Join(", ", made)} times (the {quietFor:0} s before: {quiet} calls between them)");
            said = (string)Pets_(new JObject { ["hunt"] = (int)bee.id, ["noise"] = false })["said"]; yield return null; yield return null;
            had = Pets.Mine.Select(p => p.body.Said).ToArray(); yield return new WaitForSeconds(6f);
            made = Pets.Mine.Select((p, i) => p.body.Said - had[i]).ToArray();
            Say(made.Sum() <= 2 && Pets.Mine.All(p => !p.rowdy && !p.body.rowdy), $"off: '{said}'; in the 6 s after, {made.Sum()} calls between them");

            // ---- one of them called back: the others stay on
            said = (string)Pets_(new JObject { ["callback"] = (int)bee.id, ["which"] = new JArray(0) })["said"]; yield return null;
            Say(Pets.Mine[0].hunt == null && Pets.TaskOf(Pets.Mine[0]) == "Coming back to you" && Pets.Mine[1].hunt == h && Pets.Mine[2].hunt == h && pets.Hunts.Contains(h) && UI.Waypoints.All.Contains(mark), $"one called back: '{said}'; {Pets.Mine[0].name} is '{Pets.TaskOf(Pets.Mine[0])}', the other two stay on Bee, the waypoint is still there");

            // ---- the rest told to come back and say where: the waypoint is an ordinary one where Bee was seen
            var seenAt = h.seenAt;
            said = (string)Pets_(new JObject { ["hunt"] = (int)bee.id, ["after"] = Pets.AfterBack })["said"]; yield return null;
            var spot = UI.Waypoints.All.FirstOrDefault(w => !w.watched && w.name == "Bee (seen here)");
            Say(pets.Hunts.Count == 0 && !UI.Waypoints.All.Any(w => w.watched) && spot != null && Vector3.Distance(spot.spot, seenAt) < 0.5f && Pets.Mine.All(p => p.hunt == null && Pets.TaskOf(p) == "Coming back to you"),
                $"told to come back: '{said}'; no search is left, the watched waypoint is gone, and an ordinary one ('{spot?.name}') marks where Bee was seen ({(spot != null ? Vector3.Distance(spot.spot, bee.transform.position) : -1):0.0} m from them)");
            float t3 = Time.time; while (Time.time - t3 < 150f && Pets.Mine.Any(p => p.scout != null)) yield return null; yield return new WaitForSeconds(3f);
            Say(Pets.Mine.All(p => p.scout == null && Vector3.Distance(p.pos, me.transform.position) < 30f), $"back with me after {Time.time - t3 - 3f:0} s: {string.Join(", ", Pets.Mine.Select(p => $"{p.name} {Vector3.Distance(p.pos, me.transform.position):0.0} m off"))}");

            // ---- sent only to say where: no watching at any time
            if (spot != null) UI.Waypoints.Remove(spot, null);
            said = (string)Pets_(new JObject { ["find"] = (int)bee.id, ["which"] = new JArray(1, 2), ["after"] = Pets.AfterBack })["said"];
            float t4 = Time.time; bool watched = false;
            while (Time.time - t4 < 200f && pets.Hunts.Count > 0) { watched |= UI.Waypoints.All.Any(w => w.watched); yield return null; }
            spot = UI.Waypoints.All.FirstOrDefault(w => !w.watched && w.name == "Bee (seen here)");
            Say(pets.Hunts.Count == 0 && !watched && spot != null && Vector3.Distance(spot.spot, bee.transform.position) < 3f && (Pets.TaskOf(Pets.Mine[1]) == "Coming back to you" || Pets.StateOf(Pets.Mine[1]) == "with") && Pets.Mine[1].hunt == null && Pets.Mine[0].scout == null,
                $"two sent only to say where: '{said}'; they saw Bee after {Time.time - t4:0} s and turned back; {(watched ? "A WATCHED WAYPOINT WAS SET" : "no watched waypoint at any time")}; '{spot?.name}' is {(spot != null ? Vector3.Distance(spot.spot, bee.transform.position) : -1):0.0} m from Bee; the one not sent stayed with me");
            Debug.Log(_bad == 0 ? "[FindTest] done: 0 wrong" : $"[FindTest] done: {_bad} wrong");
        }

        /// <summary>-tg-findtest guest2: the one they are sent after. Stands, walks on a little when the test has had
        /// time to stalk them, and is told when they have gone back to say where.</summary>
        IEnumerator Guest2(Vector3 front, Vector3 far)
        {
            var me = _me; me.Warp(far + Vector3.up * 0.05f); me.SetLook(90, 0);
            float until = Time.time + 330f, check = 0; int puts = 1;
            while (Time.time < until && Pets.LastTold == null)
            {
                yield return null;
                if (Time.time > check) { check = Time.time + 1f; if (Vector3.Distance(me.transform.position, far) > 3f) { me.Warp(Floor(far) + Vector3.up * 0.05f); puts++; } }
            }
            Say(Pets.LastTold != null && Pets.LastTold.Contains("watching you"), $"told: '{Pets.LastTold}' (put on my spot {puts} times)");
            yield return new WaitForSeconds(46f);
            var a = me.transform.position; var dir = (front - a); dir.y = 0; dir = dir.normalized; float gone = 0;
            while (gone < 14f) { gone += 2.2f * Time.deltaTime; me.Warp(Floor(a + dir * gone) + Vector3.up * 0.05f); yield return null; }
            float t0 = Time.time; while (Time.time - t0 < 200f && !Pets.LastTold.Contains("gone back")) yield return null;
            Say(Pets.LastTold.Contains("seen you, and gone back to say where you are"), $"told when they left: '{Pets.LastTold}'");
            // (and stands there for the rest of it: they are sent after me once more)
            t0 = Time.time; while (Time.time - t0 < 400f) yield return null;
            Debug.Log(_bad == 0 ? "[FindTest] guest done: 0 wrong" : $"[FindTest] guest done: {_bad} wrong");
        }
    }
}
