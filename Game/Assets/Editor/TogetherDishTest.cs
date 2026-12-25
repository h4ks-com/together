using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using UnityEngine;

/// <summary>Test of the dish names and how good things are (no game, no sound): run_unity.sh TogetherDishTest.Run.
/// Fried rice (boiled first, or not; rested, or not), fried noodles of every kind, and a Christmas dinner on a plate.</summary>
public static class TogetherDishTest
{
    static int _fails;

    static void Say(bool ok, string what)
    {
        if (!ok) _fails++;
        Debug.Log("[Together] dish test " + (ok ? "PASS " : "FAIL ") + what);
    }

    /// <summary>What a pan holds: bits as "id:how:m:cook" (how = the ways before, m = the way now).</summary>
    static VesselState Pan(string method, params string[] bits)
    {
        var s = new VesselState { method = method };
        foreach (var b in bits)
        {
            var p = b.Split(':');
            s.bits.Add(new Bit { id = p[0], how = p.Length > 1 ? p[1] : "", m = p.Length > 2 ? p[2] : "", cook = p.Length > 3 ? float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture) : 1f, cut = true });
        }
        return s;
    }

    static string Named(VesselState s) => Dishes.Name(s);

    public static void Run()
    {
        _fails = 0;
        Debug.Log($"[Together] dish test: {Food.All.Count()} kinds of food, {Dishes.Known} dishes known by name");

        // ---- fried rice: boiled first, then fried
        var good = Pan("fry", "rice:B:F", "egg::F", "light_soy::F", "spring_onion::F");
        var raw = Pan("fry", "rice::F", "egg::F", "light_soy::F", "spring_onion::F");
        Say(Named(good) == "egg fried rice", $"boiled rice fried with egg, soy and spring onion: \"{Named(good)}\", how good {Food.Quality(good):0.00}");
        Say(Named(raw) == "scorched raw rice", $"raw rice fried: \"{Named(raw)}\", how good {Food.Quality(raw):0.00}");
        Say(Food.Quality(raw) < Food.Quality(good) - 0.2f, "frying raw rice is much worse than boiling it first");
        var rested = Pan("fry", "rice:B:F", "egg::F", "light_soy::F", "spring_onion::F");
        rested.bits[0].rest = 300;
        Say(Food.Quality(rested) > Food.Quality(good), $"rice boiled and left to cool before frying is better: {Food.Quality(rested):0.00} against {Food.Quality(good):0.00}");
        var special = Pan("fry", "rice:B:F", "egg::F", "prawns::F", "chicken::F");
        Say(Named(special) == "special fried rice", $"with prawns and chicken: \"{Named(special)}\"");

        // ---- noodles fried: dried ones boiled (or soaked) first, fresh ones straight in
        var chowMein = Pan("fry", "egg_noodles:B:F", "beansprouts::F", "chicken::F", "light_soy::F");
        Say(Named(chowMein).Contains("chow mein"), $"egg noodles boiled then fried with chicken and beansprouts: \"{Named(chowMein)}\", how good {Food.Quality(chowMein):0.00}");
        var fresh = Pan("fry", "fresh_egg_noodles::F", "pak_choi::F", "oyster_sauce::F");
        Say(Named(fresh).Contains("mein"), $"fresh egg noodles straight into the wok with oyster sauce: \"{Named(fresh)}\", how good {Food.Quality(fresh):0.00}");
        var singapore = Pan("fry", "rice_vermicelli:K:F", "curry_powder::F", "prawns::F", "egg::F");
        Say(Named(singapore) == "Singapore noodles", $"soaked vermicelli fried with curry powder: \"{Named(singapore)}\"");
        var dryFried = Pan("fry", "egg_noodles::F", "light_soy::F");
        Say(Food.Quality(dryFried) < Food.Quality(chowMein), $"dried noodles fried without boiling first are worse ({Food.Quality(dryFried):0.00})");
        var kinds = Food.All.Where(i => i.kind == "noodle" || i.id.Contains("noodle") || i.id == "udon" || i.id == "ho_fun" || i.id == "soba" || i.id == "ramen" || i.id == "rice_vermicelli").Select(i => i.id).Distinct().ToList();
        Say(kinds.Count >= 5, $"{kinds.Count} kinds of noodle sold: {string.Join(", ", kinds)}");
        foreach (var k in kinds)
        {
            var i = Food.Get(k);
            var s = Pan("fry", k + (i.FreshNoodle ? "::F" : i.Soaks ? ":K:F" : ":B:F"), "light_soy::F", "spring_onion::F");
            Debug.Log($"[Together] dish test   {k} ({(i.FreshNoodle ? "fresh" : "dried")}) fried: \"{Named(s)}\", how good {Food.Quality(s):0.00}");
        }

        // ---- a Christmas dinner, a helping at a time onto one plate
        var plate = new VesselState { method = "" };
        void Helping(VesselState from)
        {
            int p = plate.portions.Count;
            plate.portions.Add(new Portion { dish = Dishes.Name(from), quality = Food.Quality(from), method = from.method, n = from.bits.Count });
            foreach (var b in from.bits) { var c = b.Copy(); c.p = p; plate.bits.Add(c); }
        }
        var turkey = Pan("bake", "turkey::R"); turkey.bastes = 3; turkey.carved = true;
        Helping(turkey);
        Helping(Pan("bake", "potato:B:R", "goose_fat::R"));
        Helping(Pan("boil", "sprouts::B"));
        Helping(Pan("boil", "carrot::B"));
        var gravy = Pan("boil", "gravy_granules::B"); gravy.water = 0.5f; gravy.juice = 0.3f;
        Helping(gravy);
        Debug.Log("[Together] dish test   helpings: " + string.Join("; ", plate.portions.Select(x => $"{x.dish} ({x.quality:0.00})")));
        string dinner = Dishes.PlateName(plate);
        Say(dinner == "Christmas dinner", $"turkey, roast potatoes, sprouts, carrots and gravy on a plate: \"{dinner}\", how good {Dishes.PlateQuality(plate):0.00}");
        Helping(Pan("bake", "pigs_in_blankets::R"));
        Helping(Pan("bake", "stuffing_mix::R"));
        Helping(Pan("raw", "cranberry_sauce"));
        dinner = Dishes.PlateName(plate);
        Say(dinner == "Christmas dinner with all the trimmings", $"with pigs in blankets, stuffing and cranberry sauce too: \"{dinner}\", how good {Dishes.PlateQuality(plate):0.00}, name on the plate \"{Dishes.Name(plate)}\"");

        // ---- pudding
        var pud = new VesselState();
        plate = pud;
        Helping(Pan("steam", "christmas_pudding::S"));
        Helping(Pan("raw", "brandy_butter"));
        Say(Dishes.PlateName(pud).StartsWith("Christmas pudding with"), $"pudding with brandy butter: \"{Dishes.PlateName(pud)}\"");

        // ---- from America (her list of 2026-12-23: the goods, and PB&J, mac and cheese, hot dog, s'mores, pancakes,
        // grilled cheese, cornbread)
        void Is(string want, VesselState pan, string what) => Say(Named(pan) == want, $"{what}: \"{Named(pan)}\"");
        foreach (var id in new[] { "peanut_butter", "grape_jelly", "mac_and_cheese", "ranch_dressing", "yellow_mustard", "hot_dogs", "hot_dog_buns", "bagels", "cream_cheese", "pancake_mix",
                     "maple_syrup", "cornbread_mix", "grits", "bbq_sauce", "marshmallows", "graham_crackers", "root_beer", "american_cheese", "tater_tots", "cranberry_sauce", "pumpkin_pie_filling" })
            Say(Food.Get(id) != null, $"sold: {id}" + (Food.Get(id) != null ? $" (\"{Food.Get(id).name}\", {Food.Money(Food.Get(id).price)}, {Food.AisleName(Food.Get(id).aisle)})" : ""));
        Is("hot dog", Pan("fry", "hot_dogs::F", "hot_dog_buns::F"), "a hot dog and a bun in the frying pan");
        Is("hot dog", Pan("boil", "hot_dogs::B", "hot_dog_buns::B"), "the same in a pot");
        Is("hot dogs", Pan("fry", "hot_dogs::F"), "hot dogs fried with no bun");
        Is("mac and cheese", Pan("boil", "mac_and_cheese::B"), "the box of mac and cheese boiled");
        Is("mac and cheese", Pan("boil", "pasta::B", "cheese::B", "milk::B"), "pasta, cheese and milk boiled (it was 'macaroni cheese')");
        Is("cornbread", Pan("bake", "cornbread_mix::R"), "cornbread mix in the oven");
        Is("grilled cheese", Pan("fry", "bread::F", "american_cheese::F"), "bread and American cheese fried");
        Is("pancakes with maple syrup", Pan("fry", "pancake_mix::F", "maple_syrup::F"), "pancake mix and maple syrup fried");
        Is("pancakes with maple syrup", Pan("fry", "flour::F", "egg::F", "milk::F", "maple_syrup::F"), "flour, egg, milk and maple syrup fried");
        Is("pancakes", Pan("fry", "pancake_mix::F"), "pancake mix on its own");
        Is("pancakes", Pan("fry", "flour::F", "egg::F", "milk::F"), "pancakes from flour, egg and milk are still pancakes");
        Is("s'mores", Pan("bake", "graham_crackers::R", "marshmallows::R", "chocolate::R"), "graham crackers, marshmallows and chocolate in the oven");
        Is("s'mores", Pan("fry", "graham_crackers::F", "marshmallows::F", "chocolate::F"), "the same in the pan");
        Is("PB&J sandwich", Pan("raw", "bread:::0", "peanut_butter:::0", "grape_jelly:::0"), "bread, peanut butter and grape jelly");
        Is("PB&J sandwich", Pan("raw", "bread:::0", "peanut_butter:::0", "strawberry_jam:::0"), "with strawberry jam for the jelly");
        Is("jam sandwich", Pan("raw", "bread:::0", "strawberry_jam:::0"), "a jam sandwich is still a jam sandwich");
        Is("peanut butter sandwich", Pan("raw", "bread:::0", "peanut_butter:::0"), "a peanut butter sandwich is still one");
        Is("toast", Pan("fry", "bread::F"), "bread toasted is still toast");
        Is("toasted bagel", Pan("bake", "bagels::R"), "a bagel toasted");
        Is("bagel with cream cheese", Pan("raw", "bagels:::0", "cream_cheese:::0"), "a bagel and cream cheese");
        Is("grits", Pan("boil", "grits::B"), "grits boiled");
        Is("shrimp and grits", Pan("boil", "grits::B", "prawns::B"), "grits with shrimp");
        Is("tater tots", Pan("bake", "tater_tots::R"), "tater tots in the oven");
        Is("pumpkin pie", Pan("bake", "pumpkin_pie_filling::R", "flour::R"), "pumpkin pie filling and flour in the oven");
        Is("corn dogs", Pan("fry", "hot_dogs::F", "cornbread_mix::F"), "hot dogs fried in cornbread mix");
        Is("sausages", Pan("fry", "sausage::F"), "sausages are still sausages");
        Is("BBQ chicken", Pan("fry", "chicken::F", "bbq_sauce::F"), "chicken fried with BBQ sauce");
        Debug.Log($"[Together] dish test   hot dogs in fried rice: \"{Named(Pan("fry", "rice:B:F", "hot_dogs::F"))}\"; a bagel fried with cheese: \"{Named(Pan("fry", "bagels::F", "cheese::F"))}\"; blueberry pancakes from the mix: \"{Named(Pan("fry", "pancake_mix::F", "blueberries::F"))}\"; ribs: \"{Named(Pan("bake", "pork_belly::R", "bbq_sauce::R"))}\"");

        // put together on a plate, a thing at a time (each is a helping of its own there)
        string Plated(params VesselState[] helpings) { plate = new VesselState { method = "" }; foreach (var h in helpings) Helping(h); return Dishes.PlateName(plate); }
        string got = Plated(Pan("fry", "hot_dogs::F"), Pan("raw", "hot_dog_buns:::0"));
        Say(got == "hot dog", $"a fried hot dog on a plate, a bun put with it: \"{got}\"");
        got = Plated(Pan("boil", "hot_dogs::B"), Pan("raw", "hot_dog_buns:::0"), Pan("raw", "yellow_mustard:::0"), Pan("raw", "onion:::0"));
        Say(got == "hot dog with mustard and onion", $"with mustard and onion on it: \"{got}\"");
        got = Plated(Pan("raw", "hot_dogs:::0"), Pan("raw", "hot_dog_buns:::0"));
        Say(got != "hot dog", $"a raw hot dog in a bun is not one: \"{got}\"");
        got = Plated(Pan("raw", "bread:::0"), Pan("raw", "peanut_butter:::0"), Pan("raw", "grape_jelly:::0"));
        Say(got == "PB&J sandwich", $"bread, then peanut butter, then grape jelly on a plate: \"{got}\"");
        got = Plated(Pan("bake", "bagels::R"), Pan("raw", "cream_cheese:::0"));
        Say(got == "toasted bagel with cream cheese", $"a toasted bagel, cream cheese on it: \"{got}\"");
        got = Plated(Pan("raw", "bagels:::0"), Pan("raw", "cream_cheese:::0"), Pan("raw", "smoked_salmon:::0"));
        Say(got == "bagel with cream cheese and smoked salmon", $"a bagel, cream cheese and smoked salmon: \"{got}\"");
        got = Plated(Pan("bake", "bagels::R"), Pan("fry", "egg::F"));
        Say(got == "toasted bagel with egg", $"an egg on a toasted bagel is not 'egg on toast': \"{got}\"");
        got = Plated(Pan("fry", "bread::F"), Pan("fry", "egg::F"));
        Say(got == "egg on toast", $"and egg on toast is still egg on toast: \"{got}\"");
        got = Plated(Pan("fry", "bread::F"), Pan("raw", "baked_beans:::0"));
        Say(got == "beans on toast", $"beans on toast still: \"{got}\"");
        got = Plated(Pan("fry", "flour::F", "egg::F", "milk::F"), Pan("raw", "maple_syrup:::0"));
        Say(got == "pancakes with maple syrup", $"pancakes on a plate, maple syrup poured on: \"{got}\"");
        got = Plated(Pan("fry", "flour::F", "egg::F", "milk::F"), Pan("raw", "smetana:::0"));
        Say(got == "blini with smetana", $"and with smetana they are still blini: \"{got}\"");
        got = Plated(Pan("raw", "graham_crackers:::0"), Pan("fry", "marshmallows::F"), Pan("raw", "chocolate:::0"));
        Say(got == "s'mores", $"a graham cracker, a toasted marshmallow and chocolate on a plate: \"{got}\"");
        var bird = Pan("bake", "turkey::R"); bird.bastes = 3; bird.carved = true;
        got = Plated(bird, Pan("bake", "cornbread_mix::R"), Pan("raw", "cranberry_sauce"));
        Say(got == "Thanksgiving dinner", $"roast turkey, cornbread and cranberry sauce: \"{got}\", how good {Dishes.PlateQuality(plate):0.00}");
        Helping(Pan("boil", "mac_and_cheese::B")); Helping(Pan("bake", "sweet_potato::R")); Helping(gravy);
        got = Dishes.PlateName(plate);
        Say(got == "Thanksgiving dinner with all the fixings", $"with mac and cheese, sweet potato and gravy too: \"{got}\", how good {Dishes.PlateQuality(plate):0.00}");
        got = Plated(turkey, Pan("bake", "potato:B:R", "goose_fat::R"), Pan("boil", "sprouts::B"), Pan("boil", "carrot::B"), gravy);
        Say(got == "Christmas dinner", $"and the Christmas plate is still Christmas dinner: \"{got}\"");

        // in a glass
        VesselState Glass(params string[] ids) { var g = new VesselState { cup = "glass_tall" }; foreach (var id in ids) g.bits.Add(new Bit { id = id, how = "", m = "", cook = 0f }); return g; }
        var rbf = Glass("root_beer", "ice_cream");
        Say(Food.DishName(rbf) == "root beer float" && Food.Quality(rbf) > 0.8f, $"root beer and ice cream in a glass: \"{Food.DishName(rbf)}\", how good {Food.Quality(rbf):0.00}");
        var sour = Glass("orange_juice", "milk");
        Say(Food.DishName(sour).StartsWith("curdled"), $"milk in orange juice is still curdled: \"{Food.DishName(sour)}\"");
        Say(Food.DishName(Glass("root_beer")) == "root beer", $"root beer on its own: \"{Food.DishName(Glass("root_beer"))}\"");

        Debug.Log(_fails == 0 ? "[Together] dish test finished: all passed" : $"[Together] dish test finished: {_fails} FAILED");
        if (Application.isBatchMode) EditorApplicationExit(_fails == 0 ? 0 : 1);
    }

    static void EditorApplicationExit(int code) => UnityEditor.EditorApplication.Exit(code);
}
