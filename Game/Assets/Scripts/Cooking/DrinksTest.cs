using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>Test (-tg-drinktest): drinks made properly, with nobody at the keys and time run fast. Packets that brew
    /// can't be eaten or drunk; a tea bag in a mug, kettle water, milk and sugar, drunk in sips; loose tea in a teapot
    /// poured into a teacup and drunk from the set's own cups; the coffee machine's espresso turned latte; ground coffee
    /// straight in a mug is gritty; orange juice in a glass, a glass of water from the tap; chimarrão from the gourd;
    /// coffee through the cloth filter, into a cup and into the thermos; hot chocolate made in a pan and poured into a
    /// mug; and what the kitchen was given (mugs, cups, glasses, cutlery) lying where it should.</summary>
    public class DrinksTest : MonoBehaviour
    {
        int _bad;
        string _drank; float _how;

        void Say(bool ok, string what)
        {
            if (!ok) _bad++;
            Debug.Log("[DrinkTest] " + (ok ? "ok: " : "WRONG: ") + what);
        }

        static string Make(string id, Vector3 at)
        {
            string key = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }, true);
            return key;
        }

        static bool There(string key) => Placed.All.TryGetValue(key, out var p) && p != null;
        static Vessel V(string key) => Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Vessel>() : null;
        static string Bits(VesselState s) => string.Join(", ", s.bits.Select(b => b.id + (string.IsNullOrEmpty(b.how) ? "" : "/" + b.how) + " " + b.cook.ToString("0.00")));

        IEnumerator Fast(float seconds)
        {
            Time.timeScale = 8f;
            float t0 = Time.time;
            while (Time.time - t0 < seconds) yield return null;
            Time.timeScale = 1f;
        }

        IEnumerator Boil(string kettle)
        {
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "fill" });
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "on" });
            yield return Fast(Kettle.BoilSeconds + 1f);
            Kitchen.Used.TryGetValue("kettle:" + kettle, out int st);
            Say(st == 3, $"the kettle filled, switched on and boiled (state {st})");
        }

        IEnumerator Drink(string cup, int most = 8)
        {
            _drank = null;
            for (int i = 0; i < most && _drank == null; i++) { Kitchen.Do("bite", new JObject { ["k"] = cup }); yield return null; }
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(8f);
            Physics.SyncTransforms();
            System.Action<int, string, string, float, bool, string> heard = (id, who, what, q, burnt, cook) => { _drank = what; _how = q; };
            Kitchen.Finished += heard;

            // ---- what the kitchen was given
            var things = Placed.All.Values.Where(p => p != null && p.catalogueId != null).ToList();
            int cups = things.Count(p => Drinks.Cups.Contains(p.catalogueId)), trays = things.Count(p => p.catalogueId == "cutlery_tray");
            Say(Kitchen.StockedTable && cups >= 5 && trays >= 1, $"the kitchen has its mugs, cups and glasses ({cups}) and a cutlery tray ({trays})");
            int floating = 0, sunk = 0;
            var kitchenAt = Sink.All.FirstOrDefault(s => s != null)?.transform.position ?? Vector3.zero;
            foreach (var p in things.Where(p => p.catalogueId == "kettle" || p.catalogueId == "samovar" || p.catalogueId == "teapot_set" || p.catalogueId == "gzhel_teapot"))
                Debug.Log($"[DrinkTest]   a {p.catalogueId} at {p.transform.position}, {(p.transform.position - kitchenAt).magnitude:0.0} m from the sink");
            foreach (var p in things.Where(p => Drinks.Cups.Contains(p.catalogueId) || p.catalogueId == "cutlery_tray" || p.catalogueId == "tea_towel"))
            {
                var b = p.Bounds;
                // the first surface under its middle that isn't itself
                var own = p.GetComponentsInChildren<Collider>();
                var hits = Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 0.2f, b.center.z), Vector3.down, b.size.y + 0.8f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(x => !own.Contains(x.collider)).OrderBy(x => x.distance).ToList();
                var under = hits.FirstOrDefault(x => x.point.y <= b.min.y + b.size.y * 0.5f);
                float gap = under.collider != null ? b.min.y - under.point.y : 9f;
                string where = Openable.Holding(b.center) is Openable o ? o.Model : "out";
                Debug.Log($"[DrinkTest]   {p.catalogueId} at {p.transform.position} ({where}): its bottom is {gap * 100f:0.0} cm above {(under.collider != null ? under.collider.name : "nothing")}");
                if (gap > 0.04f) floating++;
                if (gap < -0.008f) sunk++;
            }
            Say(floating == 0 && sunk == 0, $"{floating} of them hang in the air, {sunk} are sunk into what they stand on");

            // ---- packets are not drunk or eaten as they are
            foreach (var id in new[] { "tea_bags", "black_tea", "jasmine_tea", "mate_tea", "coffee", "instant_coffee", "hot_chocolate", "mayonnaise", "golden_syrup", "cranberry_sauce", "smetana", "ready_icing", "double_cream", "custard" })
            {
                var i = Food.Get(id);
                Say(i != null && !i.rawOk, $"{id}: {(i == null ? "NOT in the goods" : i.rawOk ? "can be eaten or drunk as it is" : "not eaten or drunk as it is" + (i.Brews ? ", brews" : ""))}");
            }
            foreach (var id in new[] { "milk", "orange_juice", "cola", "apple" }) Say(Food.Get(id)?.rawOk == true, $"{id} can still be had as it is");

            var sink = Sink.All.FirstOrDefault(s => s != null);
            Vector3 P = (sink != null ? sink.Basin : Vector3.zero) + Vector3.up * 1.4f;      // a bench in the air, out of the way
            Vector3 Far(int n) => P + Vector3.up * 2.2f + Vector3.right * n * 0.4f;            // packets: well away from every cup

            string box = Make("food_tea_bags", Far(0));
            yield return null; yield return null;
            var boxItem = Placed.All[box].GetComponent<FoodItem>();
            Say(boxItem != null && boxItem.Word(null) == null, $"the box of tea bags on its own offers nothing to do (\"{boxItem?.Word(null)}\")");
            Kitchen.Do("eatraw", new JObject { ["f"] = box });
            yield return null;
            Kitchen.Used.TryGetValue("use:" + box, out int usedBox);
            Say(There(box) && usedBox == 0, "and eating it does nothing");

            // ---- a mug of tea
            string mug = Make("mug_hearts", P);
            string kettle = Make("kettle", P + Vector3.right * 0.35f);
            string milk = Make("food_milk", Far(1)), sugar = Make("food_sugar", Far(2));
            yield return null; yield return null;
            var mugV = V(mug);
            Say(mugV != null && mugV.kind == Vessel.Kind.Cup && Kitchen.Of(mug).cup == "mug_hearts", $"the mug is a cup ({mugV?.kind}, {Kitchen.Label("mug_hearts")})");
            Kitchen.Do("add", new JObject { ["f"] = box, ["k"] = mug });
            yield return null;
            var ms = Kitchen.Of(mug);
            Say(ms.bits.Count == 1 && There(box) && Food.DishName(ms) == "a tea bag" && !Drinks.Drinkable(ms, "mug_hearts"), $"a tea bag in the mug: \"{Food.DishName(ms)}\", not drinkable yet, the box still there");
            yield return Boil(kettle);
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "pour", ["to"] = mug });
            yield return null;
            Say(ms.water >= 0.99f && ms.warm > 500f, $"kettle water poured on: water {ms.water:0.00}, hot for {ms.warm:0} s");
            yield return Fast(30f);
            Say(Food.DishName(ms) == "tea", $"thirty seconds later it is \"{Food.DishName(ms)}\" ({Bits(ms)})");
            Kitchen.Do("add", new JObject { ["f"] = milk, ["k"] = mug });
            Kitchen.Do("add", new JObject { ["f"] = sugar, ["k"] = mug });
            yield return null;
            Say(Food.DishName(ms) == "tea with milk and sugar" && Food.Quality(ms) >= 0.92f, $"milk and sugar in: \"{Food.DishName(ms)}\" ({Food.Verdict(Food.Quality(ms), false)})");
            yield return Drink(mug);
            Say(_drank == "tea with milk and sugar" && ms.dirty && ms.bits.Count == 0, $"drunk in sips: \"{_drank}\" ({Food.Verdict(_how, false)}); the mug is {(ms.dirty ? "dirty" : "NOT dirty")}");
            for (int i = 0; i < 3; i++) { Kitchen.Do("scrub", new JObject { ["k"] = mug }); yield return null; }
            Say(!ms.dirty, "scrubbed clean");

            // ---- loose tea in a teapot
            string pot = Make("gzhel_teapot", P + Vector3.forward * 0.5f);
            string teacup = Make("teacup", P + Vector3.forward * 0.5f + Vector3.right * 0.35f);
            string loose = Make("food_black_tea", Far(3)), grounds = Make("food_coffee", Far(4));
            yield return null; yield return null;
            var ps = Kitchen.Of(pot);
            Say(V(pot)?.kind == Vessel.Kind.Brewer, $"the Gzhel teapot is a teapot ({V(pot)?.kind})");
            Kitchen.Do("add", new JObject { ["f"] = grounds, ["k"] = pot });
            Kitchen.Do("add", new JObject { ["f"] = loose, ["k"] = pot });
            yield return null;
            Say(ps.bits.Count == 1 && ps.bits[0].id == "black_tea", $"coffee is refused, loose tea goes in ({Bits(ps)})");
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "pour", ["to"] = pot });
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "pour", ["to"] = pot });
            yield return Fast(40f);
            Say(ps.water >= 0.99f && Drinks.Brewed(ps.bits[0]), $"two pours of the kettle fill it and it brews (water {ps.water:0.00}; {Bits(ps)})");
            Kitchen.Do("pourcup", new JObject { ["k"] = pot, ["to"] = teacup });
            yield return null;
            var cs = Kitchen.Of(teacup);
            Say(Food.DishName(cs) == "black tea" && ps.water < 0.8f, $"a cup poured from it: \"{Food.DishName(cs)}\" ({Food.Verdict(Food.Quality(cs), false)}); left in the pot {ps.water:0.00}");
            _drank = null;
            Kitchen.Do("bite", new JObject { ["k"] = pot });
            yield return null;
            Say(_drank == "black tea" && ps.water < 0.55f, $"a cup drunk from the set's own cups: \"{_drank}\"; left in the pot {ps.water:0.00}");

            // ---- the coffee machine
            string machine = Make("coffee_machine", P + Vector3.back * 0.6f);
            string latte = Make("mug_tall", P + Vector3.back * 0.6f + Vector3.right * 0.3f);
            yield return null; yield return null;
            Kitchen.Do("coffee", new JObject { ["k"] = machine, ["do"] = "make", ["to"] = latte });
            yield return null;
            Kitchen.Used.TryGetValue("coffee:" + machine, out int making);
            Say(making == 0, "with an empty tank it makes nothing");
            Kitchen.Do("coffee", new JObject { ["k"] = machine, ["do"] = "grounds", ["f"] = grounds });
            Kitchen.Do("coffee", new JObject { ["k"] = machine, ["do"] = "fill" });
            Kitchen.Do("coffee", new JObject { ["k"] = machine, ["do"] = "make", ["to"] = latte });
            yield return Fast(Kitchen.CoffeeSeconds + 1f);
            var ls = Kitchen.Of(latte);
            Say(Food.DishName(ls) == "espresso", $"grounds in, tank filled, a cup beside it: \"{Food.DishName(ls)}\" ({Bits(ls)})");
            Kitchen.Do("add", new JObject { ["f"] = milk, ["k"] = latte });
            yield return null;
            Say(Food.DishName(ls) == "latte", $"milk in: \"{Food.DishName(ls)}\"");

            // ---- ground coffee straight in a mug
            string gritty = Make("mug", P + Vector3.left * 0.5f);
            yield return null;
            Kitchen.Do("add", new JObject { ["f"] = grounds, ["k"] = gritty });
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "pour", ["to"] = gritty });
            yield return Fast(30f);
            var gs = Kitchen.Of(gritty);
            Say(Food.DishName(gs) == "gritty coffee" && Food.Quality(gs) < 0.5f, $"ground coffee straight in a mug: \"{Food.DishName(gs)}\" ({Food.Verdict(Food.Quality(gs), false)})");

            // ---- cold drinks
            string glass = Make("glass_tall", P + Vector3.left * 0.5f + Vector3.forward * 0.5f);
            string oj = Make("food_orange_juice", Far(5));
            string water = Make("glass_tumbler", P + Vector3.left * 0.5f + Vector3.back * 0.5f);
            yield return null; yield return null;
            Kitchen.Do("add", new JObject { ["f"] = oj, ["k"] = glass });
            yield return null;
            var js = Kitchen.Of(glass);
            Say(Food.DishName(js) == "orange juice" && Drinks.Drinkable(js, "glass_tall"), $"orange juice poured into a glass: \"{Food.DishName(js)}\"");
            yield return Drink(glass);
            Say(_drank == "orange juice", $"drunk: \"{_drank}\" ({Food.Verdict(_how, false)})");
            Kitchen.Do("tapfill", new JObject { ["k"] = water, ["s"] = sink != null ? sink.Key : null });
            yield return null;
            Say(Food.DishName(Kitchen.Of(water)) == "a glass of water", $"a glass filled at the faucet: \"{Food.DishName(Kitchen.Of(water))}\"");

            // ---- chimarrão
            string gourd = Make("chimarrao", P + Vector3.right * 0.9f);
            string erva = Make("food_mate_tea", Far(6));
            yield return null; yield return null;
            Kitchen.Do("add", new JObject { ["f"] = oj, ["k"] = gourd });
            Kitchen.Do("add", new JObject { ["f"] = erva, ["k"] = gourd });
            yield return Boil(kettle);
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "pour", ["to"] = gourd });
            yield return null;
            var gos = Kitchen.Of(gourd);
            Say(gos.bits.Count == 1 && gos.bits[0].id == "mate_tea" && gos.water >= 0.99f, $"juice refused, erva in, the thermos filled from the kettle: \"{Food.DishName(gos)}\"");
            _drank = null;
            Kitchen.Do("bite", new JObject { ["k"] = gourd });
            yield return null;
            Say(_drank == "chimarrão" && gos.water < 0.9f && gos.bits.Count == 1, $"a round: \"{_drank}\" ({Food.Verdict(_how, false)}); the erva stays, the thermos at {gos.water:0.00}");

            // ---- the cloth filter, and the thermos
            yield return Boil(kettle);
            string coador = Make("coador_pano", P + Vector3.right * 0.9f + Vector3.forward * 0.6f);
            string cafe = Make("teacup", P + Vector3.right * 1.3f + Vector3.forward * 0.6f);
            string flask = Make("garrafa_termica", P + Vector3.right * 0.9f + Vector3.back * 0.6f);
            yield return null; yield return null;
            Kitchen.Do("add", new JObject { ["f"] = grounds, ["k"] = coador });
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "pour", ["to"] = coador });
            Kitchen.Do("kettle", new JObject { ["k"] = kettle, ["do"] = "pour", ["to"] = coador });
            yield return Fast(30f);
            var fs = Kitchen.Of(coador);
            Kitchen.Do("pourcup", new JObject { ["k"] = coador, ["to"] = cafe });
            Kitchen.Do("add", new JObject { ["f"] = milk, ["k"] = cafe });
            yield return null;
            Say(Food.DishName(Kitchen.Of(cafe)) == "café com leite", $"coffee through the cloth filter, poured, milk in: \"{Food.DishName(Kitchen.Of(cafe))}\" ({Food.Verdict(Food.Quality(Kitchen.Of(cafe)), false)})");
            Kitchen.Do("pourin", new JObject { ["k"] = coador, ["to"] = flask });
            yield return null;
            var ts = Kitchen.Of(flask);
            Say(ts.water > 0.2f && ts.warm > 7000f && fs.water <= 0.02f, $"the rest into the thermos: {ts.water:0.00} full, hot for {ts.warm / 3600f:0.0} h; the filter's jug is empty");
            _drank = null;
            Kitchen.Do("bite", new JObject { ["k"] = flask });
            yield return null;
            Say(_drank == "coffee", $"a cafezinho from the thermos's own glasses: \"{_drank}\"");

            // ---- hot chocolate made in a pan, poured into a mug
            string pan = Make("cook_pot", P + Vector3.left * 1.0f);
            string choc = Make("food_hot_chocolate", Far(7));
            yield return null; yield return null;
            var pv = V(pan);
            Kitchen.Do("add", new JObject { ["f"] = milk, ["k"] = pan });
            Kitchen.Do("add", new JObject { ["f"] = choc, ["k"] = pan });
            yield return null;
            for (int i = 0; i < 400; i++) { pv.HeatAs(0.25f, "boil"); }
            var pns = Kitchen.Of(pan);
            Say(Drinks.IsDrinkPot(pns), $"milk and hot chocolate warmed in a pan: \"{Food.DishName(pns)}\", a drink to pour");
            Kitchen.Do("serve", new JObject { ["k"] = pan, ["to"] = mug });
            yield return null;
            Say(Food.DishName(ms).Contains("hot chocolate") && ms.warm > 0, $"poured into the clean mug: \"{Food.DishName(ms)}\"");

            Kitchen.Finished -= heard;
            Time.timeScale = 1f;
            Debug.Log($"[DrinkTest] done: {(_bad == 0 ? "everything as it should be" : _bad + " things WRONG")}");
        }
    }
}
