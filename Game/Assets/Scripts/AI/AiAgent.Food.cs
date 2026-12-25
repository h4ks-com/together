using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Player;
using Together.Cooking;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Food, for her: she notices what is cooked and served near her, eats what she is given (a plate of something, or
    /// anything that can be eaten as it is), says how it was, and keeps what she loved and what she couldn't stand in
    /// her memory, so another day she can ask for it, or wince when it's put in front of her again.
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> FoodTools() => new[]
        {
            Fn("eat", "Eat or drink: a meal on a plate or in a bowl, a drink in a mug, cup or glass (tea, coffee, juice...), a cup from a teapot or thermos set, a round of chimarrão, or something that can be eaten as it is (fruit, bread, cheese, chocolate...). A moonring mushroom, raw or in a meal, makes whoever eats it four times their size for half a minute out of doors, and each one more doubles it, up to five; a sixth makes them faint. You walk to it and eat or drink it, and learn how it tasted. Leave the name empty for what has been served nearest you.", ("food", "the plate's, cup's, drink's or food's name, or empty")),
            Fn("kitchen_look", "See what food there is: what is on the stove and how it is doing, what is on plates, what is lying about, what is in the fridge, the pantry and the cupboards, and how full the trash cans are."),
        };

        float _kitchenNoteAt = -100;

        void FoodStart()
        {
            Kitchen.Happened += OnKitchen;
            Kitchen.Finished += OnAte; GrowHook();
        }

        void FoodEnd()
        {
            Kitchen.Happened -= OnKitchen;
            Kitchen.Finished -= OnAte;
        }

        void OnKitchen(string kind, string key, string words)
        {
            if (this == null || _me == null || _asleep || words == null) return;
            if (key == null || !Placed.All.TryGetValue(key, out var p) || p == null) return;
            float d = Vector3.Distance(p.transform.position, _me.transform.position);
            if (d > 9f) return;
            string room = RoomOf(p.transform.position);
            switch (kind)
            {
                case "serve": Notice($"{words}: it is on a plate in the {room} (the eat tool eats it, if it is for you)"); break;
                case "ready": Notice($"From the {room}: {words} It smells good."); break;
                case "burning": Notice($"From the {room}: {words} You can smell burning."); break;
                case "binned": case "bagged": case "poured":
                    if (words.StartsWith(Name + " ")) return;      // (her own doing: she was told already)
                    if (d < 6f) Notice($"In the {room}: {words}");
                    break;
                default:
                    // chopping, things going into pans: the sounds of someone cooking, noted now and then
                    if (Time.time - _kitchenNoteAt < 45f) return;
                    _kitchenNoteAt = Time.time;
                    Notice($"Someone is cooking in the {room} ({words})");
                    break;
            }
        }

        bool _growHooked;
        /// <summary>She grew, shrank or fainted herself.</summary>
        void GrowHook()
        {
            if (_growHooked) return; _growHooked = true;
            FirstPersonController.Grew += (who, what) =>
            {
                if (this == null || who != _me) return;
                if (what == "grew") Notice($"the moonring works on you: {(FirstPersonController.SizeFor(_me.Mushrooms)):0} times your size{(Together.Build.Ride.Outside(_me.transform.position) ? "" : " as soon as you are out of doors")}, for half a minute ({_me.Mushrooms} of at most {FirstPersonController.MostMushrooms} in you)");
                else if (what == "small") Notice("the moonring has worn off: you are your own size again");
                else Notice("you ate one moonring too many and fainted; you are your own size again");
            };
        }
        void OnAte(int by, string who, string dish, float quality, bool burnt, string cook)
        {
            if (this == null || _me == null || _asleep || _net == null || by == _net.MyId) return;
            if (cook != null && cook == Name && who != Name) Notice($"{who} ate all of the {dish} you cooked ({Food.Verdict(quality, burnt)})");
        }

        static string HowItIs(VesselState s)
        {
            int d = Food.Doneness(s);
            return d == 2 ? "burnt" : d == 1 ? "cooked" : d == 0 ? "half-cooked" : "not cooked";
        }

        /// <summary>What she'd see looking at a thing that is food, or has food in it (added to what examine says).</summary>
        string FoodWords(Placed p)
        {
            if (p == null) return "";
            var v = p.GetComponent<Vessel>();
            if (v != null)
            {
                var s = v.S;
                string made = string.IsNullOrEmpty(s.cookName) ? "" : $", made by {(s.cookName == Name ? "you" : s.cookName)}";
                if (v.ForDrink)
                {
                    if (s.bits.Count == 0 && s.water <= 0.05f) return s.dirty ? "It is dirty: it wants washing at the sink. " : "It is empty and clean. ";
                    string drink = Food.DishName(s);
                    if (!Drinks.Drinkable(s, v.Id) || (v.kind == Vessel.Kind.Brewer && Drinks.OwnCups(v.Id) == 0)) return $"In it: {drink}{made}. ";
                    return $"In it: {drink}{made}. It can be drunk (the eat tool). ";
                }
                if (s.bits.Count == 0) return s.dirty ? "It is dirty: it wants washing at the sink. " : s.water > 0.05f ? "There is water in it. " : "It is empty and clean. ";
                string what = s.dish ?? Food.DishName(s);
                return v.Cooks || v.Prepares ? $"In it: {what} ({HowItIs(s)}{(v.Hot ? ", on the heat" : "")}{made}). " : $"On it: {what}{made}. It can be eaten (the eat tool). ";
            }
            var f = p.GetComponent<FoodItem>();
            if (f != null && f.Ing != null) return f.Ing.rawOk ? "It is food, and can be eaten as it is (the eat tool). " : "It is food, but needs cooking before anyone would eat it. ";
            return "";
        }

        string KitchenLook()
        {
            var lines = new List<string>();
            foreach (var v in Vessel.All)
            {
                if (v == null || !v.gameObject.activeInHierarchy || v.Key == null) continue;
                var s = v.S;
                if (s.bits.Count == 0 && !s.dirty) continue;
                var p = v.GetComponent<Placed>();
                string name = Kitchen.Label(p != null ? p.catalogueId : null) ?? "pan";
                string room = RoomOf(v.transform.position);
                if (s.bits.Count == 0) { lines.Add($"a dirty {name} in the {room}"); continue; }
                string what = s.dish ?? Food.DishName(s);
                if (v.ForDrink) { lines.Add($"a {name} of {Food.DishName(s)} in the {room}"); continue; }
                lines.Add(v.Cooks || v.Prepares ? $"a {name} in the {room} with {what} in it ({HowItIs(s)}{(v.Hot ? ", on the heat" : "")})" : $"a {name} of {what} in the {room}, ready to eat");
            }
            var loose = Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && p.GetComponent<FoodItem>() != null && Openable.Holding(p.Bounds.center) == null)
                .GroupBy(p => Kitchen.Label(p.catalogueId) ?? "food").Select(g => g.Count() > 1 ? $"{g.Count()} x {g.Key}" : g.Key).Take(14).ToList();
            if (loose.Count > 0) lines.Add("lying about (not put away): " + string.Join(", ", loose));
            var liked = Tastes();
            string kept = StorageText();
            return (lines.Count == 0 ? "Nothing is cooking and nothing is served." : "Food in the house: " + string.Join("; ", lines) + ".") + (kept.Length > 0 ? " " + kept : "") + (liked.Length > 0 ? " " + liked : "");
        }

        /// <summary>What her memory holds about food she has eaten.</summary>
        string Tastes()
        {
            if (_memory == null || !(_memory["notes"] is JArray notes)) return "";
            var about = notes.Select(n => (string)n["text"]).Where(t => t != null && (t.StartsWith("You loved the ") || t.StartsWith("You didn't like the "))).Reverse().Take(4).ToList();
            return about.Count == 0 ? "" : "You remember: " + string.Join(" ", about);
        }

        async Task<string> Eat(string what)
        {
            Placed target = null;
            if (!string.IsNullOrWhiteSpace(what))
            {
                var t = Find(what);
                target = t != null ? t.placed : null;
                // "the bacon and eggs": a plate by what is on it
                if (target == null || (target.GetComponent<Vessel>() == null && target.GetComponent<FoodItem>() == null))
                {
                    string low = what.ToLowerInvariant();
                    var byDish = Vessel.All.Where(v => v != null && v.Key != null && v.gameObject.activeInHierarchy && !v.Cooks && !v.Prepares && v.S.bits.Count > 0 && (v.S.dish ?? Food.DishName(v.S)).ToLowerInvariant().Contains(low.Replace("the ", "").Trim()))
                        .OrderBy(v => (v.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (byDish != null) target = byDish.GetComponent<Placed>();
                    else if (target == null || target.GetComponent<Vessel>() == null) return $"there is nothing to eat called \"{what}\"";
                }
            }
            if (target == null)
            {
                var near = Vessel.All.Where(v => v != null && v.Key != null && v.gameObject.activeInHierarchy && !v.Cooks && !v.Prepares && v.S.bits.Count > 0)
                    .OrderBy(v => (v.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                if (near == null) return "nothing has been served. (Fruit, bread, cheese and chocolate can be eaten as they are: name one.)";
                target = near.GetComponent<Placed>();
            }
            var vessel = target.GetComponent<Vessel>();
            var food = target.GetComponent<FoodItem>();
            if (vessel != null && vessel.S.bits.Count == 0) return "that is empty";
            if (vessel != null && vessel.Cooks && vessel.Hot) return "that is still on the heat: it has to be served onto a plate first";
            if (vessel != null && vessel.Prepares) return "that is still in the " + (Kitchen.Label(target.catalogueId) ?? "bowl") + ": it has to be served onto a plate first";
            if (food != null && (food.Ing == null || !food.Ing.rawOk)) return $"nobody would eat {(food.Ing != null ? food.Ing.name : "that")} as it is: it needs cooking";

            var col = target.GetComponentInChildren<Collider>();
            var tt = new Target { name = Kitchen.Label(target.catalogueId) ?? "food", kind = "thing", transform = target.transform, point = target.Bounds.center, col = col, placed = target };
            var walked = await WalkTo(tt, 0.6f);
            if (walked.StartsWith("you are")) await StepIn(tt, 2.2f);
            if (!walked.StartsWith("you are") || !Close(tt, 2.4f)) return walked.StartsWith("you are") ? "you couldn't get close enough to it" : walked;
            _lookAt = target.transform; _lookPoint = target.Bounds.center;

            string key = target.key;
            if (food != null)
            {
                string name = food.Ing.name;
                for (int i = 0; i < 3 && Placed.All.ContainsKey(key); i++) { Kitchen.Do("eatraw", new JObject { ["f"] = key }); await Wait(1.1f); }
                return $"you ate {(food.Ing.uses > 1 ? "some of the " : "the ")}{name}. Simple and nice.";
            }
            var s = vessel.S;
            if (vessel.ForDrink) return await DrinkFrom(vessel, key);
            string dish = s.dish ?? Food.DishName(s);
            string cook = s.cookName;
            bool burnt = Food.Doneness(s) == 2;
            float q = s.dish != null ? s.quality : Food.Quality(s);
            for (int i = 0; i < 9 && vessel != null && vessel.S.bits.Count > 0; i++) { Kitchen.Do("bite", new JObject { ["k"] = key }); await Wait(1.3f); }
            if (vessel != null && vessel.S.bits.Count > 0) return $"you ate some of the {dish}";
            string verdict = Food.Verdict(q, burnt);
            string by = string.IsNullOrEmpty(cook) || cook == Name ? "" : $" {cook} made";
            string result = $"you ate all of the {dish}{(by.Length > 0 ? " that" + by : "")}. {verdict}";
            if (q >= 0.72f && !burnt) { Remember($"You loved the {dish}{(by.Length > 0 ? " that" + by : "")}."); result += " You'll remember you loved it. Tell them, if you like!"; }
            else if (burnt || q < 0.3f) { Remember($"You didn't like the {dish}{(by.Length > 0 ? " that" + by : "")}{(burnt ? ": it was burnt" : "")}."); result += " You'll remember that one, and not fondly. (Be kind about it, or tease them.)"; }
            result += " The plate is dirty now: it wants washing at the sink.";
            return result;
        }

        /// <summary>A mug drunk in four sips; one cup from a tea set or thermos; one round of chimarrão.</summary>
        async Task<string> DrinkFrom(Vessel vessel, string key)
        {
            var s = vessel.S;
            if (!Drinks.Drinkable(s, vessel.Id)) return Drinks.Unmade(s) ? "it isn't made yet: it wants hot water from the kettle" : "there is nothing in it to drink";
            if (vessel.kind == Vessel.Kind.Brewer && Drinks.OwnCups(vessel.Id) == 0) return "that is the pot: it is poured into a mug or a cup to drink";
            string drink = vessel.kind == Vessel.Kind.Brewer ? Drinks.Name(Drinks.Poured(s, vessel.Id), "teacup") : Food.DishName(s);
            float q = vessel.kind == Vessel.Kind.Brewer ? Drinks.Quality(Drinks.Poured(s, vessel.Id), "teacup") : Food.Quality(s);
            string cook = s.cookName;
            bool once = vessel.kind == Vessel.Kind.Brewer || vessel.Id == Drinks.Gourd;
            for (int i = 0; i < (once ? 1 : 6) && vessel != null && Drinks.Drinkable(vessel.S, vessel.Id); i++) { Kitchen.Do("bite", new JObject { ["k"] = key }); await Wait(1.4f); }
            string verdict = Food.Verdict(q, false);
            string by = string.IsNullOrEmpty(cook) || cook == Name ? "" : $" {cook} made";
            string result = vessel.Id == Drinks.Gourd ? $"you drank a round of the {drink}{(by.Length > 0 ? " that" + by : "")} through the bomba. {verdict} (Pass it on: it goes around.)"
                          : once ? $"you drank a cup of the {drink}{(by.Length > 0 ? " that" + by : "")}. {verdict}"
                          : $"you drank the {drink}{(by.Length > 0 ? " that" + by : "")}. {verdict}";
            if (q < 0.3f) { Remember($"You didn't like the {drink}{(by.Length > 0 ? " that" + by : "")}."); result += " You'll remember that one, and not fondly."; }
            if (!once && vessel != null && vessel.S.dirty) result += " The cup wants washing at the sink now.";
            return result;
        }
    }
}
