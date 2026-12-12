using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>Test (-tg-appliancetest): the kitchen's appliances, with nobody at the keys and time run fast. The toaster
    /// and the microwave on the worktop of her real house; bread toasted, popped, served (no cutlery for toast), toasted
    /// twice over and burnt, a tomato refused; rice cooked in the rice cooker until it clicks to keep warm, served into the
    /// rice bowls (four bowls, twice the mouthfuls); cake batter in the mixer, tipped into a dish and baked (better than a
    /// cake that was never mixed), whipped cream; paçoca pounded in the pilão; milk warmed in the microwave, the door
    /// stopping it, a fork making it spark; the cutlery a dinner, soup and Chinese food are given.</summary>
    public class AppliancesTest : MonoBehaviour
    {
        int _bad;

        void Say(bool ok, string what)
        {
            if (!ok) _bad++;
            Debug.Log("[ApplianceTest] " + (ok ? "ok: " : "WRONG: ") + what);
        }

        static string Make(string id, Vector3 at, Quaternion? rot = null)
        {
            string key = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = rot ?? Quaternion.identity }, true);
            return key;
        }

        static Vessel V(string key) => Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Vessel>() : null;
        static string Bits(VesselState s) => string.Join(", ", s.bits.Select(b => b.id + (string.IsNullOrEmpty(b.how) ? "" : "/" + b.how) + " " + b.cook.ToString("0.00")));
        static int Use(string what, string k) { Kitchen.Used.TryGetValue(what + ":" + k, out int n); return n; }

        IEnumerator Fast(float seconds)
        {
            Time.timeScale = 8f;
            float t0 = Time.time;
            while (Time.time - t0 < seconds) yield return null;
            Time.timeScale = 1f;
        }

        IEnumerator Frames(int n = 2) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(8f);
            Physics.SyncTransforms();

            // ---- on her worktop
            var run = Stock.Find("kitchen_run_long");
            foreach (var o in Openable.All.Where(o => o != null && o.Model != null && o.Model.StartsWith("kitchen_")))
                Debug.Log($"[ApplianceTest]   {o.Model}{(o.GetComponent<HouseOpenable>() != null ? " (the house's own)" : "")} at {o.transform.position}{(o == run ? ": the one stocked" : "")}");
            foreach (var s in Sink.All.Where(s => s != null)) Debug.Log($"[ApplianceTest]   a sink at {s.Basin}{(s.isActiveAndEnabled ? "" : " (off)")}");
            foreach (var p in Placed.All.Values.Where(p => p != null && (p.catalogueId == "toaster" || p.catalogueId == "microwave" || p.catalogueId == "kettle")))
                Debug.Log($"[ApplianceTest]   a {p.catalogueId} at {p.transform.position}, {(run != null ? (p.transform.position - run.transform.position).magnitude : -1):0.0} m from the kitchen run");
            Vector3 anchor = run != null ? run.transform.position : Vector3.zero;
            var sink = Sink.All.Where(s => s != null && s.isActiveAndEnabled).OrderBy(s => (s.Basin - anchor).sqrMagnitude).FirstOrDefault();
            Vector3 kitchenAt = sink != null ? sink.Basin : Vector3.zero;
            foreach (var id in new[] { "toaster", "microwave" })
            {
                var p = Placed.All.Values.Where(x => x != null && x.catalogueId == id).OrderBy(x => (x.transform.position - kitchenAt).sqrMagnitude).FirstOrDefault();
                if (p == null) { Say(false, $"there is no {id} in the house"); continue; }
                var b = p.Bounds;
                var own = p.GetComponentsInChildren<Collider>();
                var under = Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 0.2f, b.center.z), Vector3.down, b.size.y + 0.8f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(x => !own.Contains(x.collider) && x.point.y <= b.min.y + b.size.y * 0.5f).OrderBy(x => x.distance).FirstOrDefault();
                float gap = under.collider != null ? b.min.y - under.point.y : 9f;
                string front = "";
                var door = p.GetComponent<Openable>()?.Parts.FirstOrDefault(x => x.kind == "door");
                if (door != null)
                {
                    // the door faces into the room: nothing solid within half a metre in front of it
                    Vector3 dir = door.t.position - b.center; dir.y = 0; dir.Normalize();
                    bool blocked = Physics.Raycast(new Vector3(b.center.x, b.center.y, b.center.z) + dir * (Mathf.Max(b.extents.x, b.extents.z) + 0.02f), dir, out var wall, 0.5f, ~0, QueryTriggerInteraction.Ignore);
                    front = blocked ? $", its door faces {wall.collider.name} {wall.distance:0.00} m away" : ", its door faces into the room";
                    Say(!blocked, $"the microwave's door can be opened from the kitchen{front}");
                }
                Say(Mathf.Abs(gap) < 0.03f && (p.transform.position - kitchenAt).magnitude < 8f, $"a {id} in her kitchen at {p.transform.position}, {(p.transform.position - kitchenAt).magnitude:0.0} m from the sink, its bottom {gap * 100f:0.0} cm above {(under.collider != null ? under.collider.name : "nothing")}");
            }
            Say(Kitchen.StockedAppliances, "the kitchen notes it was given them (once per house)");

            Vector3 P = kitchenAt + Vector3.up * 1.4f;                                     // a bench in the air, out of the way
            Vector3 Far(int n) => P + Vector3.up * 2.2f + Vector3.right * n * 0.4f;       // the food: well away from everything

            // ---- the toaster
            string toaster = Make("toaster", P);
            string plate = Make("cook_plate", P + Vector3.right * 0.4f);
            string bread = Make("food_bread", Far(0)), tomato = Make("food_tomato", Far(1)), butter = Make("food_butter", Far(2));
            yield return Frames();
            var tv = V(toaster);
            Say(tv != null && tv.kind == Vessel.Kind.Toaster, $"the toaster is a toaster ({tv?.kind}, \"{Kitchen.Label("toaster")}\")");
            Kitchen.Do("add", new JObject { ["f"] = tomato, ["k"] = toaster });
            yield return null;
            var ts = Kitchen.Of(toaster);
            Say(ts.bits.Count == 0, "a tomato won't go in");
            Kitchen.Do("add", new JObject { ["f"] = bread, ["k"] = toaster });
            Kitchen.Do("add", new JObject { ["f"] = bread, ["k"] = toaster });
            Kitchen.Do("add", new JObject { ["f"] = bread, ["k"] = toaster });
            yield return null;
            Say(ts.bits.Count == 2, $"two slices of bread go in, a third doesn't fit ({Bits(ts)})");
            Kitchen.Do("toast", new JObject { ["k"] = toaster, ["do"] = "on" });
            yield return null;
            Say(Use("toast", toaster) == 1 && tv.Toasting, "the lever goes down");
            Kitchen.Do("add", new JObject { ["f"] = bread, ["k"] = toaster });
            yield return Fast(Kitchen.ToastSeconds + 1f);
            Say(Use("toast", toaster) == 0 && Food.DishName(ts) == "toast" && Food.Doneness(ts) == 1, $"half a minute later it pops up: \"{Food.DishName(ts)}\" ({Bits(ts)})");
            Kitchen.Do("serve", new JObject { ["k"] = toaster, ["to"] = plate });
            yield return null;
            var ps = Kitchen.Of(plate);
            Say(ts.bits.Count == 0 && ps.bits.Count == 2 && (ps.dish ?? Food.DishName(ps)) == "toast", $"served onto a plate: \"{ps.dish ?? Food.DishName(ps)}\"; the toaster is {(ts.bits.Count == 0 ? "empty" : "NOT empty")}{(ts.dirty ? " and dirty" : "")}");
            Say(Vessel.CutleryFor(ps, V(plate)).Length == 0, $"toast is eaten in the hand: [{string.Join(", ", Vessel.CutleryFor(ps, V(plate)))}]");
            Kitchen.Do("add", new JObject { ["f"] = butter, ["k"] = plate });
            yield return null;
            Say((ps.dish ?? "").Contains("butter"), $"butter on it: \"{ps.dish}\"");
            yield return Fast(1.5f);      // (crumbs fall in the tray: the toaster needs no washing)
            Say(!ts.dirty, "the toaster isn't waiting to be washed");
            Kitchen.Do("add", new JObject { ["f"] = bread, ["k"] = toaster });
            Kitchen.Do("toast", new JObject { ["k"] = toaster, ["do"] = "on" });
            yield return Fast(Kitchen.ToastSeconds + 1f);
            Kitchen.Do("toast", new JObject { ["k"] = toaster, ["do"] = "on" });
            yield return Fast(Kitchen.ToastSeconds + 1f);
            Say(Food.Doneness(ts) == 2 && Food.DishName(ts).Contains("burnt"), $"toasted twice over: \"{Food.DishName(ts)}\" ({Bits(ts)})");
            Kitchen.Do("add", new JObject { ["f"] = bread, ["k"] = toaster });
            Kitchen.Do("toast", new JObject { ["k"] = toaster, ["do"] = "on" });
            yield return Fast(4f);
            Kitchen.Do("toast", new JObject { ["k"] = toaster, ["do"] = "pop" });
            yield return null;
            Say(Use("toast", toaster) == 0, "popped up early by hand");

            // ---- the rice cooker
            string cooker = Make("rice_cooker", P + Vector3.forward * 0.6f);
            string bowls = Make("rice_bowls_set", P + Vector3.forward * 0.6f + Vector3.right * 0.5f);
            string rice = Make("food_rice", Far(3));
            yield return Frames();
            var rv = V(cooker);
            Say(rv != null && rv.kind == Vessel.Kind.RiceCooker, $"the rice cooker is one ({rv?.kind})");
            Kitchen.Do("add", new JObject { ["f"] = rice, ["k"] = cooker });
            Kitchen.Do("add", new JObject { ["f"] = rice, ["k"] = cooker });
            Kitchen.Do("ricecook", new JObject { ["k"] = cooker });
            yield return null;
            var rs = Kitchen.Of(cooker);
            Say(Use("rice", cooker) == 0, "with no water in it, it won't switch on");
            rs.water = 1f;      // (at the sink its tap fills it, as it does a pot)
            Kitchen.Do("ricecook", new JObject { ["k"] = cooker });
            yield return null;
            Say(Use("rice", cooker) == 1 && rv.RiceOn, "water in: it switches on");
            float waited = 0;
            while (Use("rice", cooker) == 1 && waited < 200f) { yield return Fast(5f); waited += 5f; }
            Say(Use("rice", cooker) == 2 && rv.KeepWarm && Food.Doneness(rs) == 1 && rs.water <= 0.02f, $"{waited:0} s later it clicks over to keep warm: \"{Food.DishName(rs)}\" ({Bits(rs)}), water {rs.water:0.00}");
            var bv = V(bowls);
            Say(bv != null && bv.kind == Vessel.Kind.Bowl && bv.Hollows == 4, $"the rice bowls are four bowls ({bv?.kind}, {bv?.Hollows} hollows)");
            Kitchen.Do("serve", new JObject { ["k"] = cooker, ["to"] = bowls });
            yield return null;
            var bs = Kitchen.Of(bowls);
            Say(bs.bits.Count == 2 && rs.bits.Count == 0 && Use("rice", cooker) == 0, $"served into the bowls: \"{bs.dish ?? Food.DishName(bs)}\", {bs.bitesOf} mouthfuls; the cooker is off and {(rs.dirty ? "dirty" : "NOT dirty")}");
            Say(Vessel.CutleryFor(bs, bv).Length == 0, "the set has its own chopsticks: no cutlery laid");

            // ---- the mixer: a cake batter, tipped into a dish and baked
            string mixer = Make("stand_mixer", P + Vector3.back * 0.6f);
            string flour = Make("food_flour", Far(4)), sugar = Make("food_sugar", Far(5));
            string[] eggs = { Make("food_egg", Far(6)), Make("food_egg", Far(7)), Make("food_egg", Far(8)), Make("food_egg", Far(9)) };
            yield return Frames();
            var mv = V(mixer);
            Say(mv != null && mv.kind == Vessel.Kind.Mixer, $"the stand mixer is a mixer ({mv?.kind})");
            Kitchen.Do("add", new JObject { ["f"] = flour, ["k"] = mixer });
            Kitchen.Do("add", new JObject { ["f"] = eggs[0], ["k"] = mixer });
            Kitchen.Do("add", new JObject { ["f"] = sugar, ["k"] = mixer });
            Kitchen.Do("mix", new JObject { ["k"] = mixer });
            yield return null;
            var ms = Kitchen.Of(mixer);
            Say(Use("mix", mixer) == 1 && mv.Mixing, "it runs");
            yield return Fast(Kitchen.MixSeconds + 1f);
            Say(Use("mix", mixer) == 0 && ms.method == "mix" && Food.DishName(ms) == "cake batter", $"and stops: \"{Food.DishName(ms)}\" ({Bits(ms)}; {Food.Verdict(Food.Quality(ms), false)} as it is)");
            string dish = Make("cook_dish", P + Vector3.back * 0.6f + Vector3.right * 0.5f);
            string dish2 = Make("cook_dish", P + Vector3.back * 0.6f + Vector3.left * 0.5f);
            yield return Frames();
            Kitchen.Do("tipin", new JObject { ["k"] = mixer, ["to"] = dish });
            yield return null;
            var ds = Kitchen.Of(dish);
            Say(ds.bits.Count == 3 && ms.bits.Count == 0 && ds.method == "mix", $"tipped into a dish: \"{Food.DishName(ds)}\"; the mixer is empty");
            Kitchen.Do("add", new JObject { ["f"] = flour, ["k"] = dish2 });
            Kitchen.Do("add", new JObject { ["f"] = eggs[1], ["k"] = dish2 });
            Kitchen.Do("add", new JObject { ["f"] = sugar, ["k"] = dish2 });
            yield return null;
            var d2s = Kitchen.Of(dish2);
            for (int i = 0; i < 4000 && Food.Doneness(ds) < 1; i++) V(dish).HeatAs(0.25f, "bake");
            for (int i = 0; i < 4000 && Food.Doneness(d2s) < 1; i++) V(dish2).HeatAs(0.25f, "bake");
            float mixedQ = Food.Quality(ds), plainQ = Food.Quality(d2s);
            Say(Food.DishName(ds).Contains("cake") && mixedQ > plainQ + 0.04f, $"baked: \"{Food.DishName(ds)}\" ({mixedQ:0.00}), and one never mixed: \"{Food.DishName(d2s)}\" ({plainQ:0.00})");
            Say(Vessel.CutleryFor(ds, V(dish)).SequenceEqual(new[] { "fork" }), $"cake gets a fork: [{string.Join(", ", Vessel.CutleryFor(ds, V(dish)))}]");
            string cream = Make("food_double_cream", Far(10));
            yield return Frames();
            for (int i = 0; i < 3; i++) { Kitchen.Do("scrub", new JObject { ["k"] = mixer }); yield return null; }
            Kitchen.Do("add", new JObject { ["f"] = cream, ["k"] = mixer });
            Kitchen.Do("mix", new JObject { ["k"] = mixer });
            yield return Fast(Kitchen.MixSeconds + 1f);
            Say(Food.DishName(ms) == "whipped cream", $"double cream whisked: \"{Food.DishName(ms)}\" ({Food.Verdict(Food.Quality(ms), false)})");
            Kitchen.Do("serve", new JObject { ["k"] = mixer, ["to"] = dish });
            yield return null;
            Say((ds.dish ?? "").Contains("cream"), $"spooned onto the cake: \"{ds.dish}\"");

            // ---- the pilão
            string pilao = Make("pilao", P + Vector3.left * 1.2f);
            string meat = Make("food_carne_seca", Far(11)), farinha = Make("food_cassava_flour", Far(12));
            yield return Frames();
            var pv = V(pilao);
            Say(pv != null && pv.kind == Vessel.Kind.Mortar, $"the pilão is a mortar ({pv?.kind})");
            Kitchen.Do("add", new JObject { ["f"] = meat, ["k"] = pilao });
            Kitchen.Do("add", new JObject { ["f"] = farinha, ["k"] = pilao });
            yield return null;
            var pls = Kitchen.Of(pilao);
            for (int i = 0; i < Kitchen.PoundStrokes - 1; i++) Kitchen.Do("pound", new JObject { ["k"] = pilao });
            yield return null;
            Say(pls.method != "pound", $"{Kitchen.PoundStrokes - 1} strokes: not yet");
            Kitchen.Do("pound", new JObject { ["k"] = pilao });
            yield return null;
            Say(Food.DishName(pls) == "paçoca de carne seca" && Food.Quality(pls) < 0.3f, $"one more: \"{Food.DishName(pls)}\" ({Bits(pls)}; {Food.Verdict(Food.Quality(pls), false)}: the meat was never cooked)");
            Kitchen.Do("serve", new JObject { ["k"] = pilao, ["to"] = plate });
            yield return null;
            Say(pls.bits.Count == 0 && !pls.dirty, "served out, the pilão needs no washing");
            // properly: the carne seca fried first, then pounded with the farinha
            string pan = Make("cook_pan", P + Vector3.left * 1.2f + Vector3.back * 0.6f);
            yield return Frames();
            Kitchen.Do("add", new JObject { ["f"] = meat, ["k"] = pan });
            yield return null;
            for (int i = 0; i < 4000 && Food.Doneness(Kitchen.Of(pan)) < 1; i++) V(pan).HeatAs(0.25f, "fry");
            Kitchen.Do("tipin", new JObject { ["k"] = pan, ["to"] = pilao });
            Kitchen.Do("add", new JObject { ["f"] = farinha, ["k"] = pilao });
            yield return null;
            for (int i = 0; i < Kitchen.PoundStrokes; i++) Kitchen.Do("pound", new JObject { ["k"] = pilao });
            yield return null;
            Say(Food.DishName(pls) == "paçoca de carne seca" && Food.Quality(pls) >= 0.8f, $"fried first, then pounded: \"{Food.DishName(pls)}\" ({Bits(pls)}; {Food.Verdict(Food.Quality(pls), false)})");

            // ---- the microwave
            string micro = Make("microwave", P + Vector3.left * 1.2f + Vector3.forward * 0.8f);
            yield return Frames();
            var mw = Microwave.ByKey(micro);
            var mo = Placed.All[micro].GetComponent<Openable>();
            var doorPart = mo != null ? mo.Parts.FirstOrDefault(x => x.kind == "door") : null;
            var spots = mo != null ? mo.Spots(P) : new System.Collections.Generic.List<Vector3>();
            Say(mw != null && doorPart != null && spots.Count > 0, $"the microwave has a door and a turntable to stand things on ({mo?.Parts.Count} parts, {spots.Count} spaces)");
            if (mw != null && doorPart != null && spots.Count > 0)
            {
                string mug = Make("mug", spots[0]);
                string milk = Make("food_milk", Far(13));
                yield return Frames();
                Kitchen.Do("add", new JObject { ["f"] = milk, ["k"] = mug });
                yield return null;
                Say(mw.VesselsInside().Any(v => v.Key == mug), "a mug of milk stands inside");
                mo.Set(doorPart, true);
                yield return Fast(1f);
                Kitchen.Do("micro", new JObject { ["k"] = micro, ["do"] = "start" });
                yield return null;
                Say(!mw.Running, "with the door open it won't start");
                mo.Set(doorPart, false);
                yield return Fast(1f);
                Kitchen.Do("micro", new JObject { ["k"] = micro, ["do"] = "start" });
                yield return null;
                Say(mw.Running, "door shut: it runs");
                yield return Fast(Kitchen.MicroSeconds + 1f);
                var mgs = Kitchen.Of(mug);
                Say(!mw.Running && mgs.warm > 0, $"thirty seconds later it beeps: \"{Food.DishName(mgs)}\", hot for {mgs.warm:0} s ({Bits(mgs)})");
                Kitchen.Do("micro", new JObject { ["k"] = micro, ["do"] = "start" });
                yield return Fast(3f);
                mo.Set(doorPart, true);
                yield return Fast(1f);
                Say(!mw.Running, "opening the door stops it");
                mo.Set(doorPart, false);
                string fork = Make("fork", spots[0] + Vector3.right * 0.08f);
                yield return Fast(1f);
                Kitchen.Do("micro", new JObject { ["k"] = micro, ["do"] = "start" });
                yield return Fast(2f);
                Say(!mw.Running && mw.MetalInside() == (Kitchen.Label("fork") ?? Placed.All[fork].label ?? "metal thing"), $"a fork inside: it sparks and stops ({mw.MetalInside()})");
            }

            // ---- cutlery for other meals
            string pot = Make("cook_pot", P + Vector3.right * 1.2f);
            string bowl = Make("cook_bowl", P + Vector3.right * 1.2f + Vector3.forward * 0.5f);
            string plate2 = Make("cook_plate", P + Vector3.right * 1.2f + Vector3.back * 0.5f);
            string chicken = Make("food_chicken", Far(14)), potato = Make("food_potato", Far(15)), carrot = Make("food_carrot", Far(16));
            yield return Frames();
            var potS = Kitchen.Of(pot);
            Kitchen.Do("add", new JObject { ["f"] = chicken, ["k"] = pot });
            Kitchen.Do("add", new JObject { ["f"] = potato, ["k"] = pot });
            Kitchen.Do("add", new JObject { ["f"] = carrot, ["k"] = pot });
            yield return null;
            potS.water = 1f;
            for (int i = 0; i < 4000 && Food.Doneness(potS) < 1; i++) V(pot).HeatAs(0.25f, "boil");
            Kitchen.Do("serve", new JObject { ["k"] = pot, ["to"] = bowl });
            yield return null;
            var bowlS = Kitchen.Of(bowl);
            Say(Vessel.CutleryFor(bowlS, V(bowl)).Contains("spoon"), $"\"{bowlS.dish ?? Food.DishName(bowlS)}\" in a bowl gets [{string.Join(", ", Vessel.CutleryFor(bowlS, V(bowl)))}]");
            var dinner = new VesselState { bits = { new Bit { id = "chicken", how = "R", cook = 1f, cut = true }, new Bit { id = "potato", how = "R", cook = 1f, cut = true } }, method = "roast" };
            Say(Vessel.CutleryFor(dinner, V(plate2)).SequenceEqual(new[] { "fork", "table_knife" }), $"\"{Food.DishName(dinner)}\" on a plate gets [{string.Join(", ", Vessel.CutleryFor(dinner, V(plate2)))}]");
            var chow = new VesselState { bits = { new Bit { id = "noodles", how = "F", cook = 1f, cut = true } }, method = "fry", dish = "chow mein" };
            Say(Vessel.CutleryFor(chow, V(plate2)).Contains("chopsticks"), $"chow mein gets [{string.Join(", ", Vessel.CutleryFor(chow, V(plate2)))}]");

            Time.timeScale = 1f;
            Debug.Log($"[ApplianceTest] done: {(_bad == 0 ? "everything as it should be" : _bad + " things WRONG")}");
        }
    }
}
