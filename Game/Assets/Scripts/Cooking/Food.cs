using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>One thing you can cook with.</summary>
    public class Ingredient
    {
        public string id, name;
        public string kind;          // veg, fruit, meat, egg, dairy, carb, sweet
        public string form;          // chunk, slice, strand, grain, egg, liquid, powder, melt
        public Color raw, cooked;
        public float seconds;        // on the heat until it is done (chopped; whole takes longer)
        public bool chops;           // a knife does something to it
        public bool rawOk;           // can be eaten as it is
        public bool needsWater;      // pasta, rice
        public int uses = 1;         // a bag or a bottle gives several measures
        public float price;          // at the shop, in pounds
    }

    /// <summary>
    /// What there is to cook with, and what a pan of it is called. There is no list of recipes to follow: whatever
    /// goes in decides what comes out (eggs, flour and sugar in the oven are a cake; add chocolate and it is a
    /// chocolate cake; mushrooms in water are mushroom soup), how long it had decides whether it is half-cooked, done or
    /// burnt, and anything not known by a name of its own is named after what is in it.
    /// </summary>
    public static class Food
    {
        static readonly Dictionary<string, Ingredient> _all = new Dictionary<string, Ingredient>();
        public static IEnumerable<Ingredient> All => _all.Values;

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        static void Add(string id, string name, string kind, string form, string raw, string cooked, float seconds, bool chops, bool rawOk, float price, int uses = 1, bool needsWater = false)
            => _all[id] = new Ingredient { id = id, name = name, kind = kind, form = form, raw = C(raw), cooked = C(cooked), seconds = seconds, chops = chops, rawOk = rawOk, price = price, uses = uses, needsWater = needsWater };

        static Food()
        {
            Add("tomato", "tomato", "veg", "chunk", "#E8493F", "#C63A2E", 30, true, true, 0.4f);
            Add("onion", "onion", "veg", "chunk", "#F1E3C8", "#D9A865", 35, true, false, 0.3f);
            Add("carrot", "carrot", "veg", "chunk", "#F28A2E", "#E07A1F", 55, true, true, 0.2f);
            Add("pepper", "pepper", "veg", "chunk", "#F2C230", "#E0A21F", 35, true, true, 0.6f);
            Add("mushroom", "mushroom", "veg", "chunk", "#E9DCC8", "#A88463", 30, true, false, 0.5f);
            Add("potato", "potato", "veg", "chunk", "#E9D49A", "#E0B45C", 70, true, false, 0.3f);
            Add("broccoli", "broccoli", "veg", "chunk", "#5FA052", "#4E8A3F", 40, true, false, 0.7f);
            Add("egg", "egg", "egg", "egg", "#FFF7E8", "#FFF3D6", 25, false, false, 0.3f);
            Add("chicken", "chicken", "meat", "slice", "#F4C7B8", "#E9C896", 70, true, false, 2.5f);
            Add("bacon", "bacon", "meat", "slice", "#E58C86", "#B5523F", 35, true, false, 1.8f);
            Add("fish", "salmon", "meat", "slice", "#F4A27C", "#F3C9AE", 45, true, false, 3.0f);
            Add("sausage", "sausage", "meat", "chunk", "#E8A69A", "#A8653F", 60, true, false, 1.5f);
            Add("steak", "steak", "meat", "slice", "#C2423F", "#7A4A36", 50, true, false, 4.0f);
            Add("cheese", "cheese", "dairy", "melt", "#F7C948", "#F2B93B", 15, true, true, 1.6f, 3);
            Add("butter", "butter", "dairy", "melt", "#F8E08A", "#F2D36B", 6, false, false, 1.2f, 6);
            Add("milk", "milk", "dairy", "liquid", "#FBF8F0", "#F6EEDC", 20, false, false, 0.9f, 4);
            Add("pasta", "pasta", "carb", "strand", "#F0D58A", "#F4E2A8", 60, false, false, 1.0f, 4, true);
            Add("rice", "rice", "carb", "grain", "#F3EEDF", "#FBF8EE", 70, false, false, 1.2f, 4, true);
            Add("bread", "bread", "carb", "slice", "#E9C78F", "#C98F4A", 20, true, true, 1.1f, 6);
            Add("flour", "flour", "carb", "powder", "#F8F3E6", "#E8C98F", 60, false, false, 0.8f, 5);
            Add("sugar", "sugar", "sweet", "powder", "#FDFBF5", "#D9A050", 30, false, false, 0.7f, 6);
            Add("chocolate", "chocolate", "sweet", "melt", "#6B4226", "#5A3620", 15, true, true, 1.4f, 3);
            Add("strawberry", "strawberries", "fruit", "chunk", "#E63950", "#C22E44", 25, true, true, 2.0f, 3);
            Add("banana", "banana", "fruit", "chunk", "#F6E27A", "#E3BE5A", 25, true, true, 0.25f);
            Add("apple", "apple", "fruit", "chunk", "#D94F45", "#E0B36B", 25, true, true, 0.35f);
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
            return _all.TryGetValue(id, out var i) ? i : null;
        }

        public static bool IsChopped(string catalogueId) => catalogueId != null && catalogueId.StartsWith("food_bits~");

        public static readonly Color Burnt = new Color(0.09f, 0.07f, 0.06f);

        /// <summary>The colour of an ingredient that has had this much heat (0 raw, 1 done, 1.6 and over burnt).</summary>
        public static Color Shade(Ingredient i, float cook)
        {
            if (cook <= 1f) return Color.Lerp(i.raw, i.cooked, Mathf.Clamp01(cook));
            return Color.Lerp(i.cooked, Burnt, Mathf.Clamp01((cook - 1.1f) / 0.6f));
        }

        // ------------------------------------------------------------------ what it is called

        static string Join(List<string> names)
        {
            if (names.Count == 0) return "";
            if (names.Count == 1) return names[0];
            if (names.Count == 2) return names[0] + " and " + names[1];
            return names[0] + ", " + names[1] + " and " + names[2];
        }

        /// <summary>How the whole pan is doing: -1 nothing cooked, 0 half-cooked, 1 done, 2 burnt.</summary>
        public static int Doneness(VesselState s)
        {
            if (s.bits.Count == 0) return -1;
            float mean = s.bits.Average(b => b.cook), worst = s.bits.Max(b => b.cook);
            if (worst >= 1.6f && s.bits.Count(b => b.cook >= 1.6f) * 2 >= s.bits.Count) return 2;
            if (mean < 0.15f) return -1;
            if (mean < 0.8f) return 0;
            return 1;
        }

        /// <summary>The name of what is in a pan, a dish or on a plate, from what went in and how it was cooked.</summary>
        public static string DishName(VesselState s)
        {
            var has = new HashSet<string>(s.bits.Select(b => Get(b.id)?.id).Where(x => x != null));
            if (has.Count == 0) return s.water > 0.05f ? "water" : "nothing";
            bool H(params string[] ids) => ids.All(has.Contains);
            bool Any(params string[] ids) => ids.Any(has.Contains);
            var veg = has.Where(x => Get(x).kind == "veg").ToList();
            var fruit = has.Where(x => Get(x).kind == "fruit").ToList();
            var meat = has.Where(x => Get(x).kind == "meat").ToList();
            string Name(string id) => Get(id).name;
            int done = Doneness(s);
            string method = done < 0 ? "raw" : string.IsNullOrEmpty(s.method) ? "fry" : s.method;
            string flavour = has.Contains("chocolate") ? "chocolate" : fruit.Count > 0 ? (fruit[0] == "strawberry" ? "strawberry" : Name(fruit[0])) : null;
            string topping = veg.Count > 0 ? Name(veg[0]) : meat.Count > 0 ? Name(meat[0]) : null;
            string name = null;

            if (method == "raw")
            {
                if (H("bread", "cheese")) name = Any("tomato") ? "cheese and tomato sandwich" : "cheese sandwich";
                else if (H("bread", "butter")) name = fruit.Count > 0 || has.Contains("chocolate") ? "sweet sandwich" : "bread and butter";
                else if (has.Contains("bread") && fruit.Contains("banana")) name = "banana sandwich";
                else if (fruit.Count >= 2) name = "fruit salad";
                else if (veg.Count >= 2) name = "salad";
                else if (fruit.Count == 1 && Any("sugar", "milk")) name = Name(fruit[0]) + (has.Contains("milk") ? " and cream" : " with sugar");
                else if (has.Count == 1) name = Name(has.First());
                else name = Join(has.Select(Name).Take(3).ToList()) + " platter";
            }
            else if (method == "bake")
            {
                if (H("flour", "egg", "sugar")) name = has.Contains("banana") ? "banana bread" : flavour != null ? flavour + " cake" : "sponge cake";
                else if (H("flour", "butter") && fruit.Count > 0) name = Name(fruit[0]) + " pie";
                else if (H("flour", "sugar", "butter")) name = has.Contains("chocolate") ? "chocolate biscuits" : "shortbread";
                else if (H("flour", "cheese", "tomato")) name = (meat.Count > 0 ? Name(meat[0]) + " " : veg.Count > 1 ? Name(veg.First(v => v != "tomato")) + " " : "") + "pizza";
                else if (H("flour", "cheese")) name = "cheese scones";
                else if (has.Contains("flour")) name = Any("milk", "egg", "butter") ? "bread rolls" : "flatbread";
                else if (H("pasta", "cheese")) name = has.Contains("milk") ? "macaroni cheese" : "pasta bake";
                else if (H("potato", "cheese")) name = has.Contains("milk") ? "potato gratin" : "cheesy potatoes";
                else if (H("bread", "cheese")) name = "cheese on toast";
                else if (meat.Count > 0 && has.Contains("potato")) name = "roast " + Name(meat[0]) + " and potatoes";
                else if (meat.Count > 0) name = (meat[0] == "fish" ? "baked " : "roast ") + Name(meat[0]) + (veg.Count > 0 ? " with " + Join(veg.Select(Name).Take(2).ToList()) : "");
                else if (has.Contains("potato")) name = veg.Count > 1 ? "roast vegetables" : "roast potatoes";
                else if (veg.Count > 0) name = veg.Count > 1 ? "roast vegetables" : "roast " + Name(veg[0]);
                else if (fruit.Count > 0) name = "baked " + Name(fruit[0]);
                else if (has.Contains("bread")) name = "toast";
                else if (has.Contains("egg")) name = "baked eggs";
                else name = "baked " + Join(has.Select(Name).Take(2).ToList());
            }
            else if (method == "boil")
            {
                if (has.Contains("pasta"))
                {
                    if (H("bacon", "egg")) name = "carbonara";
                    else if (has.Contains("tomato") && Any("steak", "sausage")) name = "bolognese";
                    else if (H("cheese", "milk")) name = "macaroni cheese";
                    else if (has.Contains("tomato")) name = "tomato pasta";
                    else if (has.Contains("cheese")) name = "cheesy pasta";
                    else if (meat.Count > 0) name = Name(meat[0]) + " pasta";
                    else if (veg.Count > 0) name = Name(veg[0]) + " pasta";
                    else name = has.Contains("butter") ? "buttered pasta" : "plain pasta";
                }
                else if (has.Contains("rice"))
                {
                    if (H("milk", "sugar")) name = "rice pudding";
                    else if (meat.Count > 0) name = Name(meat[0]) + " and rice";
                    else if (veg.Count > 0) name = veg.Count > 1 ? "vegetable rice" : Name(veg[0]) + " rice";
                    else name = "boiled rice";
                }
                else if (H("milk", "chocolate")) name = "hot chocolate";
                else if (has.Contains("potato") && Any("milk", "butter") && veg.Count == 1 && meat.Count == 0) name = "mashed potato";
                else if (meat.Count > 0 && veg.Count > 0) name = Name(meat[0]) + " stew";
                else if (meat.Count > 0) name = meat[0] == "sausage" ? "boiled sausages" : "poached " + Name(meat[0]);
                else if (veg.Count >= 3) name = "vegetable soup";
                else if (veg.Count > 0) name = veg.Count == 1 && veg[0] == "potato" ? "boiled potatoes" : Name(veg[0]) + " soup";
                else if (has.Contains("egg") && has.Count == 1) name = "boiled egg";
                else if (fruit.Count > 0) name = has.Contains("sugar") ? Name(fruit[0]) + " jam" : "stewed " + Name(fruit[0]);
                else if (H("milk", "sugar")) name = "sweet milk";
                else name = Join(has.Select(Name).Take(2).ToList()) + " broth";
            }
            else
            {
                if (H("flour", "egg", "milk")) name = (flavour != null ? flavour + " " : "") + "pancakes";
                else if (H("bread", "egg") && Any("milk", "sugar")) name = "french toast";
                else if (has.Contains("egg") && has.Contains("rice")) name = "egg fried rice";
                else if (has.Contains("egg") && Any("bacon", "sausage")) name = has.Count >= 4 ? "full breakfast" : has.Contains("bacon") ? "bacon and eggs" : "sausage and eggs";
                else if (has.Contains("egg") && has.Contains("cheese")) name = (veg.Count > 0 ? Name(veg[0]) + " and cheese" : "cheese") + " omelette";
                else if (has.Contains("egg") && veg.Count > 0) name = Name(veg[0]) + " omelette";
                else if (has.Contains("egg") && has.Contains("bread")) name = "eggy bread";
                else if (has.Contains("egg") && has.Count <= 2) name = s.stirs > 0 ? "scrambled eggs" : "fried egg";
                else if (H("bread", "cheese")) name = "grilled cheese";
                else if (has.Contains("rice")) name = (meat.Count > 0 ? Name(meat[0]) + " " : veg.Count > 0 ? "vegetable " : "") + "fried rice";
                else if (has.Contains("pasta")) name = "fried pasta";
                else if (has.Contains("steak")) name = has.Contains("onion") ? "steak and onions" : has.Contains("potato") ? "steak and chips" : veg.Count > 0 ? "steak with " + Name(veg[0]) : "steak";
                else if (has.Contains("fish")) name = has.Contains("potato") ? "fish and chips" : "pan-fried fish";
                else if (meat.Count > 0 && veg.Count > 0) name = Name(meat[0]) + (veg.Count == 1 && veg[0] == "potato" ? " hash" : " stir-fry");
                else if (meat.Count > 0) name = meat[0] == "bacon" ? "crispy bacon" : meat[0] == "sausage" ? "sausages" : "fried " + Name(meat[0]);
                else if (veg.Count == 1 && veg[0] == "potato") name = "chips";
                else if (veg.Count >= 3) name = "vegetable stir-fry";
                else if (veg.Count > 0) name = "fried " + Join(veg.Select(Name).ToList());
                else if (fruit.Count > 0) name = Any("sugar", "butter") ? "caramelised " + Name(fruit[0]) : "fried " + Name(fruit[0]);
                else if (has.Contains("bread")) name = has.Contains("butter") ? "fried bread" : "toast";
                else if (H("sugar", "butter")) name = "caramel";
                else if (has.Contains("cheese")) name = "melted cheese";
                else name = "fried " + Join(has.Select(Name).Take(2).ToList());
            }
            if (done == 2) return "burnt " + name;
            if (done == 0) return "half-cooked " + name;
            return name;
        }

        /// <summary>How good it turned out, 0..1: everything cooked through and nothing burnt is 1.</summary>
        public static float Quality(VesselState s)
        {
            if (s.bits.Count == 0) return 0;
            if (Doneness(s) < 0) return s.bits.All(b => Get(b.id) != null && Get(b.id).rawOk) ? 0.8f : 0.3f;      // served raw
            float sum = 0;
            foreach (var b in s.bits)
            {
                float q = b.cook < 0.85f ? Mathf.InverseLerp(0.2f, 0.85f, b.cook) * 0.7f
                        : b.cook <= 1.35f ? 1f
                        : Mathf.Lerp(0.8f, 0f, Mathf.InverseLerp(1.35f, 1.9f, b.cook));
                var i = Get(b.id);
                if (i != null && i.needsWater && s.method != "boil") q *= 0.4f;      // pasta and rice want water
                sum += q;
            }
            float quality = sum / s.bits.Count;
            int kinds = s.bits.Select(b => Get(b.id)?.kind).Distinct().Count();
            if (kinds >= 3) quality = Mathf.Min(1f, quality + 0.05f);      // a proper meal
            return Mathf.Clamp01(quality);
        }

        public static string Verdict(float quality, bool burnt)
        {
            if (burnt) return "Burnt to a crisp.";
            if (quality >= 0.85f) return "Delicious!";
            if (quality >= 0.6f) return "Pretty good.";
            if (quality >= 0.35f) return "Edible.";
            return "Awful.";
        }

        public static string Money(float pounds) => "£" + pounds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    [System.Serializable]
    public class Bit
    {
        public string id;      // the ingredient ("tomato")
        public bool cut;
        public float cook;     // 0 raw .. 1 done .. 1.6 burnt
    }

    /// <summary>Everything about what a pan, pot, oven dish, plate or bowl has in it.</summary>
    [System.Serializable]
    public class VesselState
    {
        public List<Bit> bits = new List<Bit>();
        public float water;            // 0..1, pots
        public float sinceStir;
        public int stirs;
        public string method = "";     // fry, boil, bake (the last heat it had)
        public string dish;            // what it was called when served (plates and bowls)
        public float quality;
        public int bites, bitesOf;     // left to eat (plates); helpings left (pans, once the first is served)
        public bool dirty;
        public int scrubs;
        public int cookId = -1;        // who cooked it
        public string cookName;
        public bool rang;              // the "it's ready" moment has been marked

        public VesselState Copy()
        {
            var c = (VesselState)MemberwiseClone();
            c.bits = bits.Select(b => new Bit { id = b.id, cut = b.cut, cook = b.cook }).ToList();
            return c;
        }
    }
}
