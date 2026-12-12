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

        Debug.Log(_fails == 0 ? "[Together] dish test finished: all passed" : $"[Together] dish test finished: {_fails} FAILED");
        if (Application.isBatchMode) EditorApplicationExit(_fails == 0 ? 0 : 1);
    }

    static void EditorApplicationExit(int code) => UnityEditor.EditorApplication.Exit(code);
}
