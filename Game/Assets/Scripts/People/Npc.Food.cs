using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The street's people eat. A meal served onto a plate or into a bowl near one of them, or held out to them, and anything
    /// somebody is holding that can be eaten as it is: they see it, can walk up to it and eat it, learn how it
    /// tasted and remember. It counts exactly as anyone else eating it does, so whoever cooked it is paid.
    /// </summary>
    public partial class Npc
    {
        class Edible { public Placed p; public Vessel v; public string name, cook, holder; public float far; }

        const float SeesFood = 10f;

        /// <summary>What there is to eat within her sight: served plates and bowls, and food in somebody's hand.</summary>
        List<Edible> Edibles()
        {
            var list = new List<Edible>();
            if (!_placed || Testing) return list;
            // who is holding what
            var held = new Dictionary<string, string>();
            foreach (var b in Everybody())
            {
                if (b.at == null) continue;
                var rp = b.at.GetComponent<RemotePlayer>();
                string key = rp != null ? rp.carrying : (Player.Hands.Instance != null && Player.Hands.Instance.Held != null ? Player.Hands.Instance.Held.key : null);
                if (!string.IsNullOrEmpty(key)) held[key] = b.name;
            }
            foreach (var v in Vessel.All)
            {
                if (v == null || v.Key == null || !v.gameObject.activeInHierarchy || v.Cooks || v.Prepares) continue;
                var s = v.S;
                if (s == null || s.bits.Count == 0) continue;
                float d = Vector3.Distance(v.transform.position, _pos);
                if (d > SeesFood) continue;
                held.TryGetValue(v.Key, out string holder);
                list.Add(new Edible { p = v.GetComponent<Placed>(), v = v, name = s.dish ?? Food.DishName(s), cook = s.cookName, holder = holder, far = d });
            }
            foreach (var h in held)
            {
                if (!Placed.All.TryGetValue(h.Key, out var p) || p == null) continue;
                var f = p.GetComponent<FoodItem>();
                if (f == null || f.Ing == null || !f.Ing.rawOk) continue;
                float d = Vector3.Distance(p.transform.position, _pos);
                if (d > SeesFood) continue;
                list.Add(new Edible { p = p, name = f.Ing.name, holder = h.Value, far = d });
            }
            return list.Where(e => e.p != null).OrderBy(e => e.far).ToList();
        }

        string FoodNow()
        {
            var all = Edibles();
            if (all.Count == 0) return "";
            var lines = all.Select(e => "- " + e.name
                + (e.v != null ? (e.v.kind == Vessel.Kind.Bowl ? " in a bowl" : " on a plate") : "")
                + (!string.IsNullOrEmpty(e.cook) && e.cook != Name ? ", made by " + e.cook : "")
                + (e.holder != null ? $", in {e.holder}'s hands" : $", put down {e.far:0} m from you"));
            return "Food you could eat (the eat tool; nothing else here is yours to eat):\n" + string.Join("\n", lines) + "\n";
        }

        static bool _foodHooked;
        static void FoodHook()
        {
            if (_foodHooked) return;
            _foodHooked = true;
            Kitchen.Happened += (kind, key, words) =>
            {
                if (kind != "serve" || key == null || !Kitchen.Decides || Testing) return;
                if (!Placed.All.TryGetValue(key, out var p) || p == null) return;
                foreach (var k in All)
                {
                    if (k == null || !k.Present || Vector3.Distance(p.transform.position, k._pos) > SeesFood) continue;
                    k.Notice(words + " near you (it can be eaten: the eat tool, if it is meant for you)", false);
                }
            };
        }

        async Task<string> Eat(string what)
        {
            if (!Kitchen.Decides) return "you can't just now";
            var all = Edibles();
            if (all.Count == 0) return "there is nothing to eat near you: nobody has put a plate of food down near you or is holding any out. (If someone says they have food for you, ask them to bring it over.)";
            Edible e = null;
            string low = (what ?? "").ToLowerInvariant().Replace("the ", "").Trim();
            if (low.Length > 0)
                e = all.FirstOrDefault(x => x.name.ToLowerInvariant().Contains(low) || low.Contains(x.name.ToLowerInvariant()))
                    ?? all.FirstOrDefault(x => x.holder != null && low.Contains(x.holder.ToLowerInvariant()))
                    ?? all.FirstOrDefault(x => x.cook != null && low.Contains(x.cook.ToLowerInvariant()));
            if (e == null) e = all.FirstOrDefault(x => x.holder != null) ?? all[0];

            // walk up to it
            Vector3 Flat(Vector3 v) { v.y = 0; return v; }
            float Far() => e.p != null ? Flat(e.p.transform.position - _pos).magnitude : 99f;
            if (Far() > 1.7f)
            {
                var at = e.p.transform.position;
                var back = Flat(_pos - at).normalized;
                if (!Route(at + back * 1.0f, false, out _, out _) && !Route(at, false, out _, out _)) return $"you can't get to the {e.name} from where you are";
                _goingTo = null; _lookAfter = at; _quietArrival = true; _ownUntil = Time.time + 120f;
                float until = Time.time + 45f;
                while (Walking && Time.time < until) await Task.Delay(100);
                if (this == null) return "";
                if (e.p == null) return $"the {e.name} is gone";
                if (Far() > 3f) return $"you didn't get close enough to the {e.name}" + (e.holder != null ? $": ask {e.holder} to hold still or put it down" : "");
            }
            _ownUntil = Time.time + 60f;
            string key = e.p.key;

            if (e.v == null)
            {
                for (int i = 0; i < 3 && Placed.All.ContainsKey(key); i++)
                {
                    Kitchen.DoAs("eatraw", new JObject { ["f"] = key }, Id, Name);
                    await Task.Delay(1100);
                    if (this == null) return "";
                }
                return $"you ate {(Placed.All.ContainsKey(key) ? "some of the " : "the ")}{e.name}" + (e.holder != null ? $" {e.holder} gave you" : "") + ". Simple and nice.";
            }

            var s = e.v.S;
            string dish = s.dish ?? Food.DishName(s);
            string cook = s.cookName;
            bool burnt = Food.Doneness(s) == 2;
            float q = s.dish != null ? s.quality : Food.Quality(s);
            for (int i = 0; i < 9 && e.v != null && e.v.S.bits.Count > 0; i++)
            {
                Kitchen.DoAs("bite", new JObject { ["k"] = key }, Id, Name);
                await Task.Delay(1300);
                if (this == null) return "";
            }
            if (e.v != null && e.v.S.bits.Count > 0) return $"you ate some of the {dish}";
            string by = string.IsNullOrEmpty(cook) || cook == Name ? "" : $" that {cook} made";
            string result = $"you ate all of the {dish}{by}. {Food.Verdict(q, burnt)}";
            if (q >= 0.72f && !burnt) { Remember($"You loved the {dish}{by}."); result += " You'll remember you loved it. Tell them, if you like."; }
            else if (burnt || q < 0.3f) { Remember($"You didn't like the {dish}{by}{(burnt ? ": it was burnt" : "")}."); result += " You'll remember that one, and not fondly (be kind about it, or be honest: as you would)."; }
            else Remember($"You ate the {dish}{by}: it was all right.");
            result += " The plate is empty and dirty now" + (e.holder != null ? $", still in {e.holder}'s hands." : ".");
            return result;
        }
    }
}
