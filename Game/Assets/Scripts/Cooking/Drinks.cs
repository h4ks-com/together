using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// Drinks, made properly. Tea, coffee, maté and hot chocolate are never drunk or eaten from the packet: they brew in
    /// hot water. A tea bag (or instant coffee, or hot chocolate powder) goes in a mug and the kettle's just-boiled water
    /// goes on it; loose tea goes in a teapot, and the teapot pours cups (or the set's own cups are drunk from); ground
    /// coffee goes in the coffee machine (a cup put beside it) or in the cloth filter, the coador, that kettle water
    /// drips through into its jug; erva-mate fills the chimarrão's gourd, refilled from its thermos round after round.
    /// Milk, sugar, lemon, honey, cream go in after. Juice, milk, lemonade and the rest pour into a glass. What is in a
    /// cup, and how it was made, gives the drink its name ("tea with milk and sugar", "latte", "gritty coffee").
    /// </summary>
    public static class Drinks
    {
        /// <summary>What drinks are drunk from.</summary>
        public static readonly HashSet<string> Cups = new HashSet<string> { "mug", "mug_hearts", "mug_tall", "teacup", "glass_tumbler", "glass_tall", "podstakannik", "chimarrao" };
        /// <summary>What drinks are made in and poured from (teapots, the coffee filter's jug, the thermos).</summary>
        public static readonly HashSet<string> Brewers = new HashSet<string> { "teapot_set", "gzhel_teapot", "gongfu_tea_tray", "coador_pano", "garrafa_termica" };
        public const string Gourd = "chimarrao";
        public const string Filter = "coador_pano";
        public const string Flask = "garrafa_termica";

        public static bool IsGlass(string id) => id == "glass_tumbler" || id == "glass_tall" || id == "podstakannik";

        /// <summary>How many cups a full pot pours.</summary>
        public static int Capacity(string id) => id == "gongfu_tea_tray" ? 6 : id == Flask ? 8 : 4;
        /// <summary>How many cups of its own a set has to drink from (0: pour into a cup of your own).</summary>
        public static int OwnCups(string id) => id == "teapot_set" || id == "gzhel_teapot" ? 2 : id == "gongfu_tea_tray" || id == Flask ? 6 : 0;
        /// <summary>Seconds a drink stays hot: a cup, a teapot, a thermos.</summary>
        public const float CupWarm = 600f, PotWarm = 1200f, FlaskWarm = 7200f, GourdWarm = 3600f;

        static readonly HashSet<string> Extras = new HashSet<string>
        {
            "sugar", "brown_sugar", "honey", "lemon", "lime", "condensed_milk", "cinnamon", "golden_syrup", "varenye", "strawberry_jam",
            "ice_cream", "cocoa", "double_cream", "milk", "soy_milk", "ginger", "mint", "doce_de_leite", "chocolate_sprinkles", "maple_syrup",
        };
        static readonly HashSet<string> Milky = new HashSet<string> { "milk", "soy_milk", "double_cream", "condensed_milk", "kefir", "custard", "ice_cream" };
        static readonly HashSet<string> Sour = new HashSet<string> { "lemon", "lime", "orange_juice", "apple_juice", "cranberry_juice", "lemonade", "cola", "mors", "guarana", "sparkling_water" };
        static readonly HashSet<string> Fizzy = new HashSet<string> { "root_beer", "cola", "guarana", "lemonade" };
        static readonly HashSet<string> Coffees = new HashSet<string> { "coffee", "instant_coffee" };
        static readonly HashSet<string> Teas = new HashSet<string> { "tea_bags", "black_tea", "jasmine_tea", "mate_tea" };

        /// <summary>Can this go in a cup or a glass?</summary>
        public static bool GoesInCup(Ingredient i) => i != null && (i.Brews || i.Drink || Extras.Contains(i.id) || (i.form == "liquid" && (i.kind == "dairy" || i.kind == "drink")));

        /// <summary>Can this go in that teapot, filter or thermos? (null: yes; else why not.)</summary>
        public static string RefuseInBrewer(Ingredient i, string brewer)
        {
            if (i == null) return "That doesn't go in there.";
            if (brewer == Flask) return "The thermos is filled from a teapot or the coffee filter (carry it over and pour), or with hot water from the kettle.";
            if (brewer == Filter) return i.id == "coffee" ? null : "Only ground coffee goes in the cloth filter.";
            if (Coffees.Contains(i.id) || i.id == "hot_chocolate") return i.id == "coffee" ? "Ground coffee goes in the coffee machine or the coador." : "That's made in the mug: put it in a mug and pour on hot water.";
            return Teas.Contains(i.id) ? null : "Only tea goes in the teapot (milk and sugar go in the cup).";
        }

        static Ingredient I(Bit b) => Food.Get(b.id);

        /// <summary>A float: ice cream in something fizzy ("root beer float").</summary>
        static bool IsFloat(List<(Bit b, Ingredient i)> rest, out Ingredient fizz)
        {
            fizz = rest.Select(x => x.i).FirstOrDefault(i => Fizzy.Contains(i.id));
            return fizz != null && rest.Any(x => x.i.id == "ice_cream");
        }

        /// <summary>Milk in something sour has curdled (the ice cream of a float has not: that is the point of it).</summary>
        static bool Curdled(List<(Bit b, Ingredient i)> rest)
        {
            bool isFloat = IsFloat(rest, out _);
            return rest.Any(x => Milky.Contains(x.i.id) && !(isFloat && x.i.id == "ice_cream")) && rest.Any(x => Sour.Contains(x.i.id));
        }
        static bool Has(this string how, char c) => how != null && how.IndexOf(c) >= 0;

        /// <summary>Has this had its hot water (or come out of a teapot, the filter or the machine)?</summary>
        public static bool Brewed(Bit b) => b.cook >= 0.8f || b.Had('K') || b.Had('B') || b.how.Has('T') || b.how.Has('D') || b.how.Has('E');

        /// <summary>Something that brews is in it, but it has had no hot water yet (a dry tea bag, a spoon of powder).</summary>
        public static bool Unmade(VesselState s) => s.bits.Any(b => I(b)?.Brews == true && !Brewed(b)) && (s.water <= 0.05f || s.warm <= 0);

        /// <summary>Is there something to drink in it?</summary>
        public static bool Drinkable(VesselState s, string where)
        {
            if (where == Gourd) return s.bits.Any(b => b.id == "mate_tea") && s.water > 0.05f;
            if (s.bits.Count == 0) return s.water > 0.05f;
            if (s.bits.All(b => I(b)?.Brews == true) && s.water <= 0.05f) return false;      // a dry tea bag
            return true;
        }

        /// <summary>Is what is in this pan a drink (tea, hot chocolate, mulled milk), to be served into cups?</summary>
        public static bool IsDrinkPot(VesselState s)
        {
            if (s.bits.Count == 0) return false;
            bool any = false;
            foreach (var b in s.bits)
            {
                var i = I(b);
                if (i == null) return false;
                if (i.Seasoning && !Extras.Contains(i.id) && i.id != "cocoa") return false;
                if (!(i.Brews || i.Drink || Extras.Contains(i.id) || (i.form == "liquid" && i.kind == "dairy"))) return false;
                if (i.Brews || i.Drink || Milky.Contains(i.id)) any = true;
            }
            return any;
        }

        /// <summary>What a cup of this would be, poured from a teapot, the filter's jug or a thermos.</summary>
        public static VesselState Poured(VesselState pot, string from)
        {
            char strain = from == Filter ? 'D' : 'T';
            var c = new VesselState { cup = "teacup", water = pot.water > 0.02f ? 1f : 0f, warm = pot.warm, cookName = pot.cookName, cookId = pot.cookId };
            foreach (var g in pot.bits.GroupBy(b => b.id))
            {
                var b = g.OrderByDescending(x => x.cook).First().Copy();
                if (I(b)?.Brews == true && !b.how.Has(strain) && !b.how.Has('T') && !b.how.Has('D') && !b.how.Has('E')) b.how = (b.how ?? "") + strain;
                b.p = 0;
                c.bits.Add(b);
            }
            return c;
        }

        // ------------------------------------------------------------------ names

        static string Join(List<string> names)
        {
            names = names.Distinct().ToList();
            if (names.Count == 0) return "";
            if (names.Count == 1) return names[0];
            return string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
        }

        static string ExtraName(Ingredient i)
        {
            switch (i.id)
            {
                case "brown_sugar": return "sugar";
                case "double_cream": return "cream";
                case "strawberry_jam": return "jam";
                case "chocolate_sprinkles": return "sprinkles";
                default: return i.name;
            }
        }

        static string DryName(Ingredient i)
        {
            switch (i.id)
            {
                case "tea_bags": return "a tea bag";
                case "black_tea": return "loose black tea";
                case "jasmine_tea": return "jasmine tea leaves";
                case "mate_tea": return "maté";
                case "coffee": return "ground coffee";
                case "instant_coffee": return "instant coffee granules";
                case "hot_chocolate": return "hot chocolate powder";
                default: return i.name;
            }
        }

        /// <summary>What is in a cup, a teapot, the filter's jug or the gourd ("tea with milk", "latte", "a glass of water").</summary>
        public static string Name(VesselState s, string where)
        {
            var all = s.bits.Select(b => (b, i: I(b))).Where(x => x.i != null).ToList();
            bool hot = s.warm > 0f, water = s.water > 0.05f, glass = IsGlass(where);
            if (where == Gourd)
            {
                bool erva = all.Any(x => x.i.id == "mate_tea");
                if (!erva) return water ? (hot ? "an empty gourd (hot water in the thermos)" : "an empty gourd") : "an empty gourd";
                return !water ? "erva-mate in the gourd" : hot ? "chimarrão" : "tereré";
            }
            if (all.Count == 0) return !water ? "nothing" : hot ? "hot water" : glass ? "a glass of water" : "water";

            var brews = all.Where(x => x.i.Brews).ToList();
            var rest = all.Where(x => !x.i.Brews).ToList();
            if (brews.Count > 0)
            {
                if (!brews.All(x => Brewed(x.b)))
                {
                    string dry = DryName(brews[0].i);
                    if (!water) return rest.Count > 0 ? dry + " with " + Join(rest.Select(x => ExtraName(x.i)).ToList()) : dry;
                    return dry + (hot ? ", brewing" : " in cold water");
                }
                var kinds = brews.Select(x => x.i.id).Distinct().ToList();
                if (kinds.Count > 1 && !(kinds.All(Teas.Contains) && kinds.Count == 2 && kinds.Contains("jasmine_tea")))
                    return (hot ? "" : "cold ") + "a muddle of " + Join(brews.Select(x => x.i.name).ToList());
                var main = brews[0];
                bool milk = rest.Any(x => Milky.Contains(x.i.id));
                string name; bool milkNamed = false;
                switch (main.i.id)
                {
                    case "coffee":
                        if (main.b.how.Has('E')) { name = milk ? "latte" : "espresso"; milkNamed = milk; }
                        else if (main.b.how.Has('D')) { name = milk ? "café com leite" : "coffee"; milkNamed = milk; }
                        else if (main.b.Had('B')) name = "boiled coffee";
                        else name = "gritty coffee";
                        break;
                    case "instant_coffee": name = milk ? "white coffee" : "instant coffee"; milkNamed = milk; break;
                    case "tea_bags": name = "tea"; break;
                    case "black_tea": name = main.b.how.Has('T') || main.b.Had('B') ? (where == "podstakannik" ? "chai" : "black tea") : "leafy black tea"; break;
                    case "jasmine_tea": name = "jasmine tea"; break;
                    case "mate_tea": name = "chá mate"; break;
                    case "hot_chocolate": name = "hot chocolate"; break;
                    default: name = main.i.name; break;
                }
                var withs = rest.Where(x => !(milkNamed && (x.i.id == "milk" || x.i.id == "soy_milk"))).Select(x => ExtraName(x.i)).Distinct().ToList();
                if (milk && rest.Any(x => Sour.Contains(x.i.id))) name = "curdled " + name;
                if (withs.Count > 0) name += " with " + Join(withs);
                return hot ? name : "cold " + name;
            }

            // nothing brewed: a cold drink (or milk, warmed)
            var names = rest.Select(x => x.i.id == "milk" && x.b.cook >= 0.8f ? "hot milk" : x.i.name).Distinct().ToList();
            bool curdled = Curdled(rest);
            string n;
            if (IsFloat(rest, out var fizz))
            {
                var others = rest.Where(x => x.i.id != fizz.id && x.i.id != "ice_cream").Select(x => ExtraName(x.i)).Distinct().ToList();
                n = fizz.name + " float" + (others.Count > 0 ? " with " + Join(others) : "");
            }
            else if (rest.Any(x => x.i.id == "milk") && rest.Any(x => x.i.id == "cocoa" || x.i.id == "chocolate")) n = (hot || rest.Any(x => x.b.cook >= 0.8f) ? "hot" : "cold") + " chocolate milk";
            else if (names.Count == 1) n = names[0];
            else n = Join(names);
            if (curdled) n = "curdled " + n;
            if (water && !names.Any(x => x.Contains("water"))) n = (hot ? "hot " : "watered-down ") + n;
            return n;
        }

        /// <summary>How good it is, 0..1 (Food.Verdict turns it into words).</summary>
        public static float Quality(VesselState s, string where)
        {
            var all = s.bits.Select(b => (b, i: I(b))).Where(x => x.i != null).ToList();
            bool hot = s.warm > 0f, water = s.water > 0.05f;
            if (where == Gourd) return all.Any(x => x.i.id == "mate_tea") && water ? (hot ? 0.93f : 0.88f) : 0f;
            if (all.Count == 0) return water ? (hot ? 0.5f : 0.7f) : 0f;
            var brews = all.Where(x => x.i.Brews).ToList();
            var rest = all.Where(x => !x.i.Brews).ToList();
            bool curdled = Curdled(rest);
            if (brews.Count == 0)
            {
                if (curdled) return 0.1f;
                if (IsFloat(rest, out _)) return water ? 0.7f : 0.9f;
                float q = rest.Select(x => x.i.id).Distinct().Count() == 1 ? 0.8f : 0.65f;
                if (rest.Any(x => x.i.id == "milk") && rest.Any(x => x.i.id == "cocoa" || x.i.id == "chocolate")) q = 0.86f;
                if (water) q -= 0.2f;
                return Mathf.Clamp01(q);
            }
            if (!brews.All(x => Brewed(x.b))) return 0.12f;
            if (brews.Select(x => x.i.id).Distinct().Count() > 1 && !brews.All(x => Teas.Contains(x.i.id))) return 0.25f;
            var main = brews[0];
            float quality = 0.88f;
            if (main.i.id == "coffee" && !main.b.how.Has('E') && !main.b.how.Has('D')) quality = main.b.Had('B') ? 0.6f : 0.4f;      // grounds in the cup
            if (main.i.id == "black_tea" && !main.b.how.Has('T') && !main.b.Had('B')) quality = 0.55f;                                // leaves in the cup
            int extras = rest.Select(x => x.i.id).Distinct().Count();
            if (extras >= 1 && extras <= 2) quality += 0.05f;
            else if (extras >= 4) quality -= 0.15f;
            if (curdled) quality -= 0.45f;
            if (!hot) quality = Mathf.Min(quality, 0.5f);
            return Mathf.Clamp01(quality);
        }

        // ------------------------------------------------------------------ looks

        static readonly Color Water = new Color(0.80f, 0.90f, 0.95f);
        public static readonly Color Erva = new Color(0.43f, 0.61f, 0.20f), ErvaWet = new Color(0.29f, 0.43f, 0.14f);

        /// <summary>The colour of what is in a cup: strong tea, milky coffee, orange juice.</summary>
        public static Color Colour(VesselState s)
        {
            Color sum = Color.black; float w = 0;
            void Add(Color c, float weight) { sum += c * weight; w += weight; }
            if (s.water > 0.05f) Add(Water, 1f);
            foreach (var b in s.bits)
            {
                var i = I(b);
                if (i == null) continue;
                if (i.Brews) { Add(Color.Lerp(Water, i.cooked, Mathf.Clamp01(Brewed(b) ? 1f : b.cook)), 4f); continue; }
                if (Milky.Contains(i.id)) { Add(i.raw, i.id == "double_cream" ? 0.9f : 1.3f); continue; }
                if (i.Seasoning || i.form == "powder" || i.form == "herb") { if (i.id == "cocoa") Add(i.raw, 1f); continue; }
                Add(i.raw, 3f);
            }
            if (w <= 0) return Water;
            var c2 = sum / w;
            c2.a = 1f;
            return c2;
        }
    }
}
