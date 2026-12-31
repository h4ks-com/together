using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>Test (-tg-cooktest): a meal from start to finish with nobody at the keys. What the kitchen was stocked
    /// with is counted; a tomato and an onion are chopped on the board, put in the pan with an egg, fried on a lit ring
    /// (time is run fast), stirred, served, eaten bite by bite, and the plate is scrubbed at the sink. A second pan is
    /// left to burn. Pasta is boiled in a pot of water. Every step says what it found.</summary>
    public class KitchenTest : MonoBehaviour
    {
        int _bad;

        void Say(bool ok, string what)
        {
            if (!ok) _bad++;
            Debug.Log("[CookTest] " + (ok ? "ok: " : "WRONG: ") + what);
        }

        static string Make(string id, Vector3 at)
        {
            string key = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }, true);
            return key;
        }

        static void Move(string key, Vector3 at)
        {
            if (Placed.All.TryGetValue(key, out var p) && p != null)
                HouseLayout.Apply(new HouseLayout.State { key = key, id = p.catalogueId, present = true, pos = at, rot = Quaternion.identity }, true);
        }

        static bool There(string key) => Placed.All.TryGetValue(key, out var p) && p != null;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(8f);
            Physics.SyncTransforms();

            // ---- the house's own pieces that open: each should have room in front of it and a wall (or nothing to walk in) behind
            foreach (var h in Object.FindObjectsByType<HouseOpenable>(FindObjectsSortMode.None))
            {
                var rs = h.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var hb = rs[0].bounds; foreach (var r in rs) hb.Encapsulate(r.bounds);
                Vector3 f = h.transform.forward;      // (their front is +z)
                float half = Mathf.Abs(f.x) * hb.extents.x + Mathf.Abs(f.z) * hb.extents.z;
                bool frontFree = !Physics.CheckSphere(hb.center + f * (half + 0.45f), 0.1f, ~0, QueryTriggerInteraction.Ignore);
                bool backFree = !Physics.CheckSphere(hb.center - f * (half + 0.3f), 0.1f, ~0, QueryTriggerInteraction.Ignore);
                var ho = h.GetComponent<Openable>();
                bool ok = frontFree || !backFree;
                if (!ok) _bad++;
                Debug.Log($"[CookTest] {(ok ? "ok" : "WRONG")}: {h.name} ({h.model}) at {h.transform.position}: in front of it {(frontFree ? "clear" : "something")}, behind it {(backFree ? "clear" : "something")}; {(ho != null ? ho.Parts.Count + " parts, " + ho.Spaces.Count + " spaces, key " + ho.Key : "NO moving parts")}");
            }

            // ---- what the house started with
            var things = Placed.All.Values.Where(p => p != null && p.catalogueId != null).ToList();
            int food = things.Count(p => p.catalogueId.StartsWith("food_")), ware = things.Count(p => p.catalogueId.StartsWith("cook_"));
            Say(food >= 30, $"the kitchen was stocked with {food} ingredients and {ware} pans, plates and bowls");
            foreach (var o in Openable.All.Where(o => o != null && o.GetComponent<HouseOpenable>() != null))
            {
                int inside = things.Count(p => (p.catalogueId.StartsWith("food_") || p.catalogueId.StartsWith("cook_")) && o.Holds(p.Bounds.center));
                if (inside > 0) Debug.Log($"[CookTest]   {o.name} ({o.Model}): {inside} things inside it, {o.Parts.Count} parts, {o.Spaces.Count} spaces");
            }
            // nothing that was put away hangs in the air or sits inside a wall: each rests on something within 3 cm
            int floating = 0;
            foreach (var p in things.Where(p => p.catalogueId.StartsWith("food_") || p.catalogueId.StartsWith("cook_")))
            {
                var b = p.Bounds;
                bool rests = Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.03f, b.center.z), Vector3.down, out var h, 0.5f, ~0, QueryTriggerInteraction.Ignore);
                float gap = rests ? b.min.y - h.point.y : 9f;
                if (!rests || gap > 0.04f) { floating++; Debug.Log($"[CookTest]   {p.catalogueId} at {p.transform.position} has {(rests ? gap.ToString("0.00") + " m of air" : "nothing")} under it"); }
            }
            Say(floating == 0, $"{floating} stocked things are not resting on a shelf");

            var cooker = Cooker.All.FirstOrDefault(c => c != null && c.GetComponent<HouseOpenable>() != null) ?? Cooker.All.FirstOrDefault(c => c != null);
            Say(cooker != null, cooker != null ? $"the stove is {cooker.name}, key {cooker.Key}, {cooker.RingCount} rings" : "there is no stove");
            Say(Sink.All.Count(s => s != null) > 0, $"{Sink.All.Count(s => s != null)} sinks");
            if (cooker == null) { Done(); yield break; }

            var board = ChopBoard.All.FirstOrDefault(b => b != null);
            Say(board != null, board != null ? $"the chopping board is at {board.transform.position}" : "there is no chopping board");
            Vector3 top = board != null ? board.transform.position : cooker.RingPoint(0) + cooker.transform.right * 0.8f;
            if (board == null) { Make("cook_board", top); yield return null; board = ChopBoard.All.FirstOrDefault(b => b != null); }

            // ---- chopping
            float boardTop = board != null ? board.GetComponent<Placed>().Bounds.max.y : top.y;
            string tomato = Make("food_tomato", new Vector3(top.x, boardTop + 0.005f, top.z));
            yield return null; yield return null;
            Placed.All.TryGetValue(tomato, out var tp);
            Say(tp != null, "a tomato is on the board");
            Say(tp != null && board != null && board.Holds(tp), "the board knows the tomato is on it");
            int before = Placed.All.Values.Count(p => p != null && p.catalogueId == "food_bits~tomato");
            for (int i = 0; i < 4; i++) { Kitchen.Do("chop", new JObject { ["f"] = tomato }); yield return new WaitForSeconds(0.2f); }
            yield return null;
            var bits = Placed.All.Values.FirstOrDefault(p => p != null && p.catalogueId == "food_bits~tomato" && (p.transform.position - top).magnitude < 0.5f);
            Say(!There(tomato) && bits != null, $"four strokes of the knife: the tomato is gone and chopped tomato lies there ({Kitchen.Label(bits != null ? bits.catalogueId : null)})");

            string bread = Make("food_bread", new Vector3(top.x, boardTop + 0.005f, top.z));
            yield return null;
            for (int i = 0; i < 4; i++) Kitchen.Do("chop", new JObject { ["f"] = bread });
            yield return null; yield return null;
            Say(There(bread) && Placed.All.Values.Any(p => p != null && p.catalogueId == "food_bits~bread"), "a slice is cut from the loaf and the loaf is still there");

            // ---- into the pan
            var pan = Vessel.All.FirstOrDefault(v => v != null && v.kind == Vessel.Kind.Pan && v.Key != null);
            Say(pan != null, pan != null ? $"the frying pan is at {pan.transform.position}; ring 0 is at {cooker.RingPoint(0)}" : "there is no frying pan");
            if (pan == null) { Done(); yield break; }
            string panKey = pan.Key;
            Say((pan.transform.position - cooker.RingPoint(0)).magnitude < 0.05f, $"the pan stands on the ring ({(pan.transform.position - cooker.RingPoint(0)).magnitude:0.000} m off)");
            if (bits != null) Kitchen.Do("add", new JObject { ["f"] = bits.key, ["k"] = panKey });
            string egg = Make("food_egg", pan.FloorPoint + Vector3.up * 0.06f);      // let go over the pan: goes in by itself
            yield return null; yield return null; yield return null;
            var s = Kitchen.Of(panKey);
            Say(s.bits.Count == 2 && !There(egg), $"chopped tomato was put in and an egg let go over the pan fell in: {s.bits.Count} things in the pan ({string.Join(", ", s.bits.Select(b => b.id))})");
            Say(Food.DishName(s).Length > 0, $"cold, it is called \"{Food.DishName(s)}\"");

            // ---- heat
            Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = 0, ["on"] = true });
            yield return null;
            Say(cooker.Lit(0), "ring 0 is lit");
            Time.timeScale = 8f;
            float t0 = Time.time;
            bool rang = false;
            while (Time.time - t0 < 240f && !rang) { rang = s.rang; if (Mathf.Repeat(Time.time - t0, 12f) < 0.2f) Kitchen.Do("stir", new JObject { ["k"] = panKey }); yield return null; }
            Time.timeScale = 1f;
            Say(rang, $"after {Time.time - t0:0} s on the ring, stirred now and then, it is ready: \"{Food.DishName(s)}\", how good {Food.Quality(s):0.00}, cooked {string.Join(", ", s.bits.Select(b => b.cook.ToString("0.00")))}");
            Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = 0, ["on"] = false });
            yield return null;
            Say(!cooker.Lit(0), "the ring is off");

            // ---- serve, eat
            var plate = Vessel.All.FirstOrDefault(v => v != null && v.kind == Vessel.Kind.Plate && v.Key != null);
            Say(plate != null, plate != null ? "there is a plate" : "there is no plate");
            if (plate == null) { Done(); yield break; }
            string plateKey = plate.Key;
            string dish = Food.DishName(s);
            Kitchen.Do("serve", new JObject { ["k"] = panKey, ["to"] = plateKey });
            yield return null;
            var ps = Kitchen.Of(plateKey);
            Say(ps.bits.Count == 2 && ps.dish == dish, $"served: the plate has \"{ps.dish}\" on it, {ps.bites} bites");
            string eaten = null; float how = 0;
            System.Action<int, string, string, float, bool, string> heard = (id, who, what, q, burnt, cook) => { eaten = what; how = q; };
            Kitchen.Finished += heard;
            int bites = 0;
            while (ps.bits.Count > 0 && bites < 12) { Kitchen.Do("bite", new JObject { ["k"] = plateKey }); bites++; yield return null; }
            Kitchen.Finished -= heard;
            Say(eaten == dish && ps.dirty, $"eaten in {bites} bites: \"{eaten}\" ({Food.Verdict(how, false)}); the plate is {(ps.dirty ? "dirty" : "NOT dirty")}");

            // ---- washing up
            double had = Wallet.Mine;
            for (int i = 0; i < 3; i++) { Kitchen.Do("scrub", new JObject { ["k"] = plateKey }); yield return null; }
            Say(!ps.dirty && Wallet.Mine > had, $"three scrubs: the plate is clean, and washing dishes earned {Food.Money(Wallet.Mine - had)} (now {Food.Money(Wallet.Mine)})");

            // ---- left to burn
            string pan2 = Make("cook_pan", cooker.RingPoint(1));
            yield return null;
            string bacon = Make("food_bacon", cooker.RingPoint(1) + Vector3.up * 0.3f);
            yield return null;
            Kitchen.Do("add", new JObject { ["f"] = bacon, ["k"] = pan2 });
            Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = 1, ["on"] = true });
            var s2 = Kitchen.Of(pan2);
            Time.timeScale = 8f; t0 = Time.time;
            while (Time.time - t0 < 400f && Food.Doneness(s2) != 2) yield return null;
            Time.timeScale = 1f;
            Say(Food.Doneness(s2) == 2, $"bacon left alone for {Time.time - t0:0} s: \"{Food.DishName(s2)}\"");
            Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = 1, ["on"] = false });

            // ---- boiling
            string pot = Make("cook_pot", cooker.RingPoint(2));
            yield return null;
            var s3 = Kitchen.Of(pot);
            s3.water = 0.7f;
            string pasta = Make("food_pasta", cooker.RingPoint(2) + Vector3.up * 0.4f);
            yield return null;
            Kitchen.Do("add", new JObject { ["f"] = pasta, ["k"] = pot });
            yield return null;
            Say(There(pasta), "a measure of pasta went in and the bag is still there");
            Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = 2, ["on"] = true });
            Time.timeScale = 8f; t0 = Time.time;
            while (Time.time - t0 < 300f && !s3.rang) yield return null;
            Time.timeScale = 1f;
            Say(s3.rang && s3.method == "boil", $"pasta in water for {Time.time - t0:0} s: \"{Food.DishName(s3)}\" ({s3.method}), water left {s3.water:0.00}");
            Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = 2, ["on"] = false });

            // ---- the shop
            had = Wallet.Mine;
            string answer = Shop.OrderMine(new System.Collections.Generic.List<string> { "tomato", "egg", "bread" });
            Say(answer != null && answer.StartsWith("Paid") && Wallet.Mine < had, $"three things ordered: \"{answer}\", cost {Food.Money(had - Wallet.Mine)}");
            Time.timeScale = 8f;
            yield return new WaitForSeconds(12f);
            Time.timeScale = 1f;
            var crate = Placed.All.Values.FirstOrDefault(p => p != null && p.catalogueId == "delivery_crate");
            Say(crate != null, crate != null ? $"the crate was left at {crate.transform.position}" : "no crate came");
            if (crate != null)
            {
                var cb = crate.Bounds; cb.Expand(0.1f);
                int inCrate = Placed.All.Values.Count(p => p != null && p.catalogueId != null && p.catalogueId.StartsWith("food_") && cb.Contains(p.Bounds.center));
                Say(inCrate == 3, $"{inCrate} of the 3 things ordered are in it");
            }
            Done();
        }

        void Done()
        {
            Debug.Log($"[CookTest] done: {(_bad == 0 ? "everything as it should be" : _bad + " things WRONG")}");
        }
    }
}
