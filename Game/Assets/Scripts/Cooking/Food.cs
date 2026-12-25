using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>One thing you can cook with (or drink, or eat as it is), as the supermarket sells it.</summary>
    public class Ingredient
    {
        public string id, name;
        public string kind;          // veg fruit herb meat fish egg dairy carb noodle bean tofu sauce spice oil sweet snack drink nut
        public string form;          // chunk slice strand grain egg liquid powder melt leaf pea whole herb sauce dumpling
        public Color raw, cooked;
        public float seconds;        // on the heat until it is done (chopped; whole takes longer)
        public bool chops;           // a knife does something to it
        public bool rawOk;           // can be eaten as it is
        public bool needsWater;      // must be boiled before anything else (rice, dried noodles, dried beans)
        public int uses = 1;         // a bag or a bottle gives several measures
        public float price;          // at the store, in coins (shown as ¢1.49)
        public string aisle = "", origin = "", pack = "", flags = "", native, brand;
        /// <summary>The shop's own thing it can stand in for in a dish (wild blueberries: blueberries), or null.</summary>
        public string like;

        public bool Seasoning => flags.IndexOf('s') >= 0;      // a splash or a pinch: flavours a dish, takes no room
        public bool Soaks => flags.IndexOf('k') >= 0;          // soaks soft in just-boiled water
        public bool FreshNoodle => flags.IndexOf('f') >= 0;     // fresh noodles: straight into the wok
        public bool Steams => flags.IndexOf('t') >= 0;
        public bool Joint => flags.IndexOf('o') >= 0;          // roasts whole, rests, is carved
        public bool Drink => flags.IndexOf('d') >= 0;
        public bool Snack => flags.IndexOf('e') >= 0;
        public bool Christmassy => flags.IndexOf('x') >= 0;
        /// <summary>Tea, coffee, maté, cocoa: made into a drink with hot water (in a cup, a teapot, the coffee machine),
        /// never drunk or eaten as it is.</summary>
        public bool Brews => flags.IndexOf('b') >= 0;
        /// <summary>What it is called in a dish's name ("chicken" for breasts and thighs, "beef" for strips and mince).</summary>
        public string tag;
    }

    /// <summary>
    /// What there is to cook with (everything the supermarket sells: Resources/Food/goods.json, made from
    /// Art/catalogue_gen/goods.py), and how a pan of it is doing. What a pan is called: Dishes.
    /// </summary>
    public static class Food
    {
        static readonly Dictionary<string, Ingredient> _all = new Dictionary<string, Ingredient>();
        public static IEnumerable<Ingredient> All => _all.Values;
        public static readonly List<(string id, string name)> Aisles = new List<(string, string)>();

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        static readonly Dictionary<string, string> Tags = new Dictionary<string, string>
        {
            ["chicken"] = "chicken", ["chicken_thighs"] = "chicken", ["whole_chicken"] = "chicken",
            ["steak"] = "beef", ["beef_strips"] = "beef", ["beef_mince"] = "beef", ["beef_joint"] = "beef", ["carne_seca"] = "beef",
            ["pork_mince"] = "pork", ["pork_belly"] = "pork", ["gammon"] = "ham", ["kolbasa"] = "kolbasa", ["calabresa"] = "calabresa",
            ["bacon"] = "bacon", ["sausage"] = "sausage", ["chipolatas"] = "sausage", ["pigs_in_blankets"] = "pigs in blankets",
            ["turkey"] = "turkey", ["turkey_crown"] = "turkey", ["lamb_leg"] = "lamb", ["duck"] = "duck",
            ["prawns"] = "shrimp", ["fish"] = "salmon", ["cod"] = "cod", ["smoked_salmon"] = "smoked salmon", ["tuna"] = "tuna",
            ["herring"] = "herring", ["sprats"] = "sprat", ["fish_fingers"] = "fish stick",
            ["jasmine_rice"] = "rice", ["basmati_rice"] = "rice", ["short_rice"] = "rice", ["sticky_rice"] = "sticky rice",
            ["fresh_egg_noodles"] = "egg noodles", ["egg_noodles"] = "egg noodles", ["instant_noodles"] = "noodles",
            ["spaghetti_wholewheat"] = "penne", ["pasta"] = "spaghetti", ["cheese"] = "cheese", ["queijo_coalho"] = "cheese",
            ["sprouts"] = "sprouts", ["peas_fresh"] = "peas", ["chinese_cabbage"] = "napa cabbage", ["red_cabbage"] = "red cabbage",
            ["sweet_potato"] = "sweet potato", ["oven_chips"] = "fries", ["roast_potatoes_frozen"] = "roast potatoes",
            ["hot_dogs"] = "hot dog", ["hot_dog_buns"] = "hot dog bun", ["bagels"] = "bagel", ["marshmallows"] = "marshmallow",
            ["graham_crackers"] = "graham cracker", ["american_cheese"] = "cheese", ["mac_and_cheese"] = "macaroni",
            ["pumpkin_pie_filling"] = "pumpkin", ["ranch_dressing"] = "ranch", ["yellow_mustard"] = "mustard",
        };

        static Food()
        {
            var ta = Resources.Load<TextAsset>("Food/goods");
            if (ta == null) { Debug.LogWarning("[Cook] the list of goods (Resources/Food/goods.json) is missing"); return; }
            var j = JObject.Parse(ta.text);
            foreach (var a in (JArray)j["aisles"]) Aisles.Add(((string)a["id"], (string)a["name"]));
            foreach (JObject g in (JArray)j["goods"])
            {
                string flags = (string)g["flags"] ?? "";
                var i = new Ingredient
                {
                    id = (string)g["id"], name = (string)g["name"], kind = (string)g["kind"], form = (string)g["form"],
                    raw = C((string)g["raw"]), cooked = C((string)g["cooked"]), seconds = (float)g["seconds"],
                    chops = flags.IndexOf('c') >= 0, rawOk = flags.IndexOf('r') >= 0 || flags.IndexOf('e') >= 0 || flags.IndexOf('d') >= 0,
                    needsWater = flags.IndexOf('w') >= 0, uses = (int)g["uses"], price = (float)g["price"],
                    aisle = (string)g["aisle"] ?? "", origin = (string)g["origin"] ?? "", pack = (string)g["pack"] ?? "", flags = flags,
                    native = (string)g["native"], brand = (string)g["brand"],
                };
                i.tag = Tags.TryGetValue(i.id, out var t) ? t : i.name;
                _all[i.id] = i;
            }
        }

        /// <summary>"food_tomato" or "food_bits~tomato" or "tomato": the ingredient, or null.</summary>
        public static Ingredient Get(string id)
        {
            if (id == null) return null;
            int t = id.IndexOf('~');
            if (t >= 0) id = id.Substring(t + 1);
            int at = id.IndexOf('@');
            if (at >= 0) id = id.Substring(0, at);
            if (id.StartsWith("food_")) id = id.Substring(5);
            // (a fish from the rod and what grows wild are food too, though no shop sells them)
            return _all.TryGetValue(id, out var i) ? i : Together.Games.Fish.AsFood(id) ?? Together.World.WildFood.Get(id);
        }

        public static string AisleName(string id) { foreach (var a in Aisles) if (a.id == id) return a.name; return id; }

        public static bool IsChopped(string catalogueId) => catalogueId != null && catalogueId.StartsWith("food_bits~");

        public static readonly Color Burnt = new Color(0.09f, 0.07f, 0.06f);

        /// <summary>The colour of an ingredient that has had this much heat (0 raw, 1 done, 1.6 and over burnt).</summary>
        public static Color Shade(Ingredient i, float cook)
        {
            if (cook <= 1f) return Color.Lerp(i.raw, i.cooked, Mathf.Clamp01(cook));
            return Color.Lerp(i.cooked, Burnt, Mathf.Clamp01((cook - 1.1f) / 0.6f));
        }

        /// <summary>Bits that are the food itself (not a splash of sauce or a pinch of spice).</summary>
        public static IEnumerable<Bit> Body(VesselState s) => s.bits.Where(b => { var i = Get(b.id); return i == null || !i.Seasoning; });

        /// <summary>How the whole pan is doing: -1 nothing cooked, 0 half-cooked, 1 done, 2 burnt.</summary>
        public static int Doneness(VesselState s)
        {
            var body = Body(s).ToList();
            if (body.Count == 0) body = s.bits;
            if (body.Count == 0) return -1;
            float mean = body.Average(b => b.cook);
            if (body.Count(b => b.cook >= 1.6f) * 2 >= body.Count && body.Max(b => b.cook) >= 1.6f) return 2;
            if (mean < 0.15f && body.All(b => !b.HadHeat)) return -1;
            if (mean < 0.8f) return 0;
            return 1;
        }

        /// <summary>The name of what is in a pan, a dish, a bowl or on a plate.</summary>
        public static string DishName(VesselState s) => s.cup != null ? Drinks.Name(s, s.cup) : Dishes.Name(s);

        /// <summary>How well cooked through counts for, before what makes a dish better (seasoning, a proper mix,
        /// cooled rice for frying, a basted roast, gravy from the roast's juices): those lift it to "Perfect!".</summary>
        public const float CookedThrough = 0.88f;

        /// <summary>How good it turned out, 0..1: everything cooked through and nothing burnt is "Delicious!"; the right
        /// seasoning, rice boiled and cooled before it was fried, a basted and rested roast make it "Perfect!".</summary>
        public static float Quality(VesselState s)
        {
            if (s.cup != null) return Drinks.Quality(s, s.cup);
            if (s.portions != null && s.portions.Count > 1) return Dishes.PlateQuality(s);
            if (s.method == "mix" || s.method == "pound") return Dishes.BlendQuality(s);
            var body = Body(s).ToList();
            if (body.Count == 0) body = s.bits.ToList();         // (a sauce, gravy, tea: all of it counts)
            if (body.Count == 0) return 0;
            if (Doneness(s) < 0) return body.All(b => Get(b.id) != null && Get(b.id).rawOk) ? 0.8f : 0.3f;      // served raw
            float sum = 0;
            bool unboiled = false;
            foreach (var b in body)
            {
                float c = b.cook;
                float q = c < 0.85f ? Mathf.InverseLerp(0.2f, 0.85f, c) * 0.7f
                        : c <= 1.35f ? CookedThrough
                        : Mathf.Lerp(0.75f, 0f, Mathf.InverseLerp(1.35f, 1.9f, c));
                var i = Get(b.id);
                if (i != null && i.needsWater && !b.Had('B') && !b.Had('S') && s.method != "boil" && s.method != "steam") { q *= 0.35f; unboiled = true; }      // rice and dried noodles want water first
                if (i != null && i.Soaks && !b.Had('K') && !b.Had('B') && s.method != "boil" && s.method != "soak") q *= 0.5f;
                sum += q;
            }
            float quality = sum / body.Count;
            if (unboiled) quality *= 0.75f;                                                         // (and it spoils the whole pan: hard, scorched grains)
            if (s.juice > 0.05f && s.method == "boil") quality += 0.06f;                            // gravy made with the roast's juices
            int kinds = body.Select(b => Get(b.id)?.kind).Distinct().Count();
            if (kinds >= 3) quality += 0.05f;                                                       // a proper meal
            quality += Dishes.SeasoningBonus(s);
            if (s.method == "fry" && body.Any(b => b.Had('B') && b.rest > 90f && Get(b.id)?.form == "grain")) quality += 0.08f;      // yesterday's rice fries best
            if (s.method == "bake" && s.bits.Any(b => b.how != null && b.how.IndexOf('X') >= 0 && Get(b.id)?.form == "powder")) quality += 0.06f;      // a batter beaten in the mixer bakes light
            if (body.Any(b => Get(b.id)?.Joint == true))
            {
                if (s.bastes >= 2) quality += 0.06f;
                if (s.carvedEarly) quality -= 0.08f;
            }
            return Mathf.Clamp01(quality);
        }

        public static string Verdict(float quality, bool burnt)
        {
            if (burnt) return "Burnt to a crisp.";
            if (quality >= 0.92f) return "Perfect!";
            if (quality >= 0.85f) return "Delicious!";
            if (quality >= 0.6f) return "Pretty good.";
            if (quality >= 0.35f) return "Edible.";
            return "Awful.";
        }

        public static string Money(float pounds) => Money((double)pounds);
        /// <summary>"¢1,000,033.50" (her choice of 2026-12-23: coins, a cent sign in front, the numbers as they were): thousands grouped once there are any.</summary>
        public static string Money(double pounds) => "¢" + System.Math.Round(pounds, 2, System.MidpointRounding.AwayFromZero).ToString(System.Math.Abs(pounds) >= 1000 ? "#,0.00" : "0.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    [System.Serializable]
    public class Bit
    {
        public string id;      // the ingredient ("tomato")
        public bool cut;
        public float cook;     // 0 raw .. 1 done .. 1.6 burnt, under the way it is being cooked now
        public string how = "";  // the ways it was cooked before this one, in order: B boiled, F fried, R roasted/baked, S steamed, K soaked (and, not heat: X mixed in the mixer, P pounded in the pilão)
        public string m = "";    // the way it is being cooked now (the same letters)
        public float rest;     // seconds since it last had heat
        public int p;          // on a plate: which helping it came with

        public bool Had(char way) => (how != null && how.IndexOf(way) >= 0) || (m == way.ToString() && cook >= 0.8f);
        /// <summary>Was it cooked one way before the way it is cooked now (mixed or pounded doesn't count)?</summary>
        public bool HadHeat => how != null && how.Any(c => c != 'X' && c != 'P');
        /// <summary>Mixed in the mixer or pounded in the pilão.</summary>
        public bool Blended => how != null && (how.IndexOf('X') >= 0 || how.IndexOf('P') >= 0);
        public Bit Copy() => new Bit { id = id, cut = cut, cook = cook, how = how, m = m, rest = rest, p = p };
    }

    /// <summary>One helping put on a plate: what it was called, how good, how many of the plate's bits are it.</summary>
    [System.Serializable]
    public class Portion
    {
        public string dish;
        public float quality;
        public string method;
        public int n;
    }

    /// <summary>Everything about what a pan, pot, oven dish, plate or bowl has in it.</summary>
    [System.Serializable]
    public class VesselState
    {
        public List<Bit> bits = new List<Bit>();
        public float water;            // 0..1, pots (and bowls of hot water)
        public float warm;             // seconds the water stays just-boiled (from the kettle): soaks noodles, makes tea
        public float sinceStir;
        public int stirs;
        public string method = "";     // fry, boil, bake, steam, soak (the last heat it had)
        public string dish;            // what it was called when served (plates and bowls)
        public float quality;
        public int bites, bitesOf;     // left to eat (plates); helpings left (pans, once the first is served)
        public bool dirty;
        public int scrubs;
        public int cookId = -1;        // who cooked it
        public string cookName;
        public bool rang;              // the "it's ready" moment has been marked
        public float juice;            // what a roast left in the tin (for gravy)
        public int bastes;             // a roast basted while it cooked
        public bool carvedEarly;       // carved before it had rested
        public bool carved;
        public List<Portion> portions = new List<Portion>();      // plates: the helpings on it
        public string cup;             // a cup, a glass, a teapot, the coffee filter, the gourd: its catalogue id (what is in it is a drink, named by Drinks)

        public VesselState Copy()
        {
            var c = (VesselState)MemberwiseClone();
            c.bits = bits.Select(b => b.Copy()).ToList();
            c.portions = portions == null ? new List<Portion>() : portions.Select(p => new Portion { dish = p.dish, quality = p.quality, method = p.method, n = p.n }).ToList();
            return c;
        }
    }
}
