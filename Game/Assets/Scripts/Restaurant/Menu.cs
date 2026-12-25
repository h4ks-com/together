using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// What the restaurant serves: dishes the kitchen really makes (each one is cooked in a pretend pan at start-up and
    /// kept only if the cooking calls it by its menu name), offered when the kitchen has what it takes (a pan on a cooker
    /// for fried dishes, a pot and a tap for boiled ones, an oven for baked). Prices follow what goes in at the shop's
    /// prices. A plate set before a diner is judged by what the cooking says is on it and how well it turned out.
    /// </summary>
    public static class Menu
    {
        public class Dish
        {
            public string name, way, about;
            public string[] goes;          // what goes in (ingredient ids; one entry a measure)
            public float price;            // on the menu
            public float cost;             // what goes in, at the shop
            public bool ok;                // the cooking names it so
        }

        /// <summary>Everything the restaurant knows how to serve, before the kitchen is looked at.</summary>
        public static readonly List<Dish> All = new List<Dish>
        {
            new Dish { name = "bacon and eggs", way = "fry", goes = new[] { "egg", "bacon" }, about = "eggs and bacon in the frying pan" },
            new Dish { name = "sausage and eggs", way = "fry", goes = new[] { "egg", "sausage" }, about = "eggs and a sausage in the frying pan" },
            new Dish { name = "full breakfast", way = "fry", goes = new[] { "egg", "bacon", "sausage", "tomato" }, about = "egg, bacon, sausage and tomato in the frying pan" },
            new Dish { name = "cheese omelette", way = "fry", goes = new[] { "egg", "egg", "cheese" }, about = "two eggs and cheese in the frying pan" },
            new Dish { name = "mushroom omelette", way = "fry", goes = new[] { "egg", "egg", "mushroom" }, about = "two eggs and chopped mushroom in the frying pan" },
            new Dish { name = "steak and fries", way = "fry", goes = new[] { "steak", "potato" }, about = "steak and chopped potato in the frying pan" },
            new Dish { name = "fish and chips", way = "fry", goes = new[] { "fish", "potato" }, about = "fish and chopped potato in the frying pan" },
            new Dish { name = "chicken stir-fry", way = "fry", goes = new[] { "chicken", "pepper", "onion" }, about = "chopped chicken, pepper and onion in the frying pan" },
            new Dish { name = "pancakes", way = "fry", goes = new[] { "flour", "egg", "milk" }, about = "flour, an egg and milk in the frying pan" },
            new Dish { name = "fries", way = "fry", goes = new[] { "potato" }, about = "chopped potato in the frying pan" },
            new Dish { name = "hot dog", way = "fry", goes = new[] { "hot_dogs", "hot_dog_buns" }, about = "a hot dog and a bun in the frying pan" },
            new Dish { name = "grilled cheese", way = "fry", goes = new[] { "bread", "american_cheese" }, about = "bread and American cheese in the frying pan" },
            new Dish { name = "pancakes with maple syrup", way = "fry", goes = new[] { "pancake_mix", "maple_syrup" }, about = "pancake mix and maple syrup in the frying pan" },
            new Dish { name = "mac and cheese", way = "boil", goes = new[] { "mac_and_cheese" }, about = "a box of mac and cheese in a pot of water" },
            new Dish { name = "tomato pasta", way = "boil", goes = new[] { "pasta", "tomato" }, about = "pasta and chopped tomato in a pot of water" },
            new Dish { name = "bolognese", way = "boil", goes = new[] { "pasta", "tomato", "beef_mince" }, about = "pasta, tomato and mince in a pot of water" },
            new Dish { name = "tomato soup", way = "boil", goes = new[] { "tomato", "onion" }, about = "chopped tomato and onion in a pot of water" },
            new Dish { name = "mushroom soup", way = "boil", goes = new[] { "mushroom", "onion" }, about = "chopped mushroom and onion in a pot of water" },
            new Dish { name = "jacket potato with cheese", way = "bake", goes = new[] { "potato", "cheese" }, about = "a potato and cheese in the oven dish, in the oven" },
        };

        static bool _checked;

        /// <summary>Cooks each dish in a pretend pan and keeps those the cooking calls by their menu name; prices them.</summary>
        public static void Check()
        {
            if (_checked) return;
            _checked = true;
            int good = 0;
            foreach (var d in All)
            {
                var s = new VesselState { method = d.way, water = d.way == "boil" ? 0.6f : 0f };
                foreach (var id in d.goes) s.bits.Add(new Bit { id = id, cut = true, cook = 1.05f, m = Cooking.Vessel.Way(d.way).ToString() });
                string named = Food.DishName(s);
                d.ok = named == d.name;
                if (!d.ok) Debug.LogWarning($"[Restaurant] '{d.name}' cooks as '{named}': left off the menu");
                d.cost = d.goes.Select(Food.Get).Where(i => i != null).Sum(i => i.price / Mathf.Max(1, i.uses));
                // about three times what goes in, and a little for the work, to the nearest 50p
                d.price = Mathf.Max(4.5f, Mathf.Round((d.cost * 3f + 2.5f) * 2f) / 2f);
                if (d.ok) good++;
            }
            Debug.Log($"[Restaurant] the menu: {good} of {All.Count} dishes cook as named; " + string.Join(", ", All.Where(d => d.ok).Select(d => $"{d.name} {Food.Money(d.price)}")));
        }

        public static Dish Get(string name) { Check(); return All.FirstOrDefault(d => d.name == name); }

        /// <summary>The dishes this kitchen can make now (the ways it can cook).</summary>
        public static List<Dish> For(Site site)
        {
            Check();
            var ways = site != null ? site.Ways() : new HashSet<string>();
            return All.Where(d => d.ok && ways.Contains(d.way)).ToList();
        }

        /// <summary>Every ingredient the menu needs, with how many of each a full fridge keeps.</summary>
        public static Dictionary<string, int> Needs(List<Dish> menu, int servings)
        {
            var n = new Dictionary<string, int>();
            foreach (var d in menu)
                foreach (var g in d.goes.GroupBy(x => x))
                {
                    var i = Food.Get(g.Key);
                    if (i == null) continue;
                    int want = Mathf.CeilToInt(g.Count() * servings / (float)Mathf.Max(1, i.uses));
                    n[g.Key] = Mathf.Max(n.GetValueOrDefault(g.Key), want);
                }
            return n;
        }

        // ------------------------------------------------------------------ judging a plate

        public enum Verdict { Right, Poor, Burnt, Wrong, Empty }

        static readonly string[] Seasoned = { "spicy ", "garlic ", "five-spice ", "herby ", "bbq " };

        /// <summary>What a plate is, as the cooking names it.</summary>
        public static string NameOf(VesselState s) => s.dish ?? (s.bits.Count > 0 ? Food.DishName(s) : null);

        /// <summary>Is a plate what was ordered, and how good? (q: the quality, 0..1.)</summary>
        public static Verdict Judge(VesselState s, string ordered, out float q, out string named)
        {
            q = 0; named = NameOf(s);
            if (s == null || s.bits.Count == 0 || named == null) return Verdict.Empty;
            q = s.quality > 0 ? s.quality : Food.Quality(s);
            string n = named.ToLowerInvariant().Trim();
            bool burnt = n.StartsWith("burnt "), half = n.StartsWith("half-cooked ");
            if (burnt) n = n.Substring(6); else if (half) n = n.Substring(12);
            foreach (var w in Seasoned) if (n.StartsWith(w)) n = n.Substring(w.Length);
            string want = ordered.ToLowerInvariant();
            // (a plate with more on it: "steak and fries with peas" is still the steak and fries)
            bool same = n == want || n.StartsWith(want + " with ") || (n.StartsWith("strawberry ") || n.StartsWith("banana ") || n.StartsWith("apple ")) && n.EndsWith(" " + want) && want == "pancakes";
            if (!same) return Verdict.Wrong;
            if (burnt || Food.Doneness(s) == 2) return Verdict.Burnt;
            if (half || q < 0.55f) return Verdict.Poor;
            return Verdict.Right;
        }
    }
}

