using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// Cups, glasses, teapots, the coffee filter, the thermos and the chimarrão's gourd: what Use does with them (drink,
    /// pour a cup, scrub), and how what is in them looks (the drink's surface in each of a set's cups, a tea bag
    /// floating, the erva heaped in the gourd).
    /// </summary>
    public partial class Vessel
    {
        readonly List<Renderer> _drinkLiquids = new List<Renderer>();

        /// <summary>The ingredient in my hand, if I am holding one.</summary>
        static FoodItem HeldFood()
        {
            var held = Hands.Instance != null ? Hands.Instance.Held : null;
            return held != null ? held.GetComponent<FoodItem>() : null;
        }

        /// <summary>The nearest clean cup or glass with no drink in it yet (milk or sugar waiting is fine).</summary>
        public Vessel CupNear(float range)
        {
            Vessel best = null;
            float bestD = range * range;
            foreach (var v in All)
            {
                if (v == null || v == this || v.Key == null || !v.gameObject.activeInHierarchy || v.kind != Kind.Cup || v.Id == Drinks.Gourd) continue;
                var st = v.S;
                if (st.dirty || st.water > 0.05f || st.bits.Count > 2 || st.bits.Any(b => { var i = Food.Get(b.id); return i == null || i.Brews || i.kind == "drink"; })) continue;
                Vector3 d = v.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 0.6f) continue;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = v; }
            }
            return best;
        }

        static void Hint(string words, float seconds = 3.5f) => Games.GamesHub.Hint(words, seconds);

        bool HasPot(VesselState s, string id) => s.water > 0.05f && (s.bits.Count > 0 || id == Drinks.Flask);

        string DrinkWord(FirstPersonController me)
        {
            var s = S;
            string id = Id;
            var held = HeldFood();
            if (held != null && held.Ing != null)
            {
                if (kind == Kind.Cup) return id == Drinks.Gourd ? (held.Ing.id == "mate_tea" ? "fill" : null) : Drinks.GoesInCup(held.Ing) ? (held.Ing.form == "liquid" && !held.Ing.Brews ? "pour" : "add") : null;
                return Drinks.RefuseInBrewer(held.Ing, id) == null ? "add" : null;
            }
            var carried = CarriedFull(out var cs);
            if (carried != null && carried != this)
            {
                if (kind == Kind.Cup && id != Drinks.Gourd && (carried.kind == Kind.Brewer || Drinks.IsDrinkPot(cs))) return "pour";
                if (kind == Kind.Brewer && id == Drinks.Flask && carried.kind == Kind.Brewer) return "pour";
                return null;
            }
            if (kind == Kind.Cup)
            {
                if (Drinks.Drinkable(s, id)) return "drink";
                if (s.bits.Count == 0 && s.water <= 0.05f && s.dirty && AtSink(out _)) return "scrub";
                return null;
            }
            if (HasPot(s, id)) return CupNear(0.7f) != null ? "pour" : Drinks.OwnCups(id) > 0 ? "drink" : null;
            if (s.bits.Count == 0 && s.dirty && AtSink(out _)) return "scrub";
            return null;
        }

        void DrinkUse(FirstPersonController by)
        {
            var s = S;
            string key = Key, id = Id;
            if (key == null) return;
            var held = HeldFood();
            if (held != null && held.Ing != null) { Kitchen.Do("add", new JObject { ["f"] = held.GetComponent<Placed>().key, ["k"] = key }); return; }
            var carried = CarriedFull(out var cs);
            if (carried != null && carried != this)
            {
                if (kind == Kind.Cup && id != Drinks.Gourd && carried.kind == Kind.Brewer) { Kitchen.Do("pourcup", new JObject { ["k"] = carried.Key, ["to"] = key }); return; }
                if (kind == Kind.Cup && id != Drinks.Gourd && Drinks.IsDrinkPot(cs)) { Kitchen.Do("serve", new JObject { ["k"] = carried.Key, ["to"] = key }); return; }
                if (kind == Kind.Brewer && id == Drinks.Flask && carried.kind == Kind.Brewer) { Kitchen.Do("pourin", new JObject { ["k"] = carried.Key, ["to"] = key }); return; }
                Hint("Put it down first.", 2f);
                return;
            }
            if (kind == Kind.Cup)
            {
                if (Drinks.Drinkable(s, id)) { Kitchen.Do("bite", new JObject { ["k"] = key }); return; }
                if (s.bits.Count == 0 && s.water <= 0.05f)
                {
                    if (s.dirty) { if (AtSink(out var sink)) { Kitchen.Do("scrub", new JObject { ["k"] = key }); sink.Splash(); } else Hint("It's dirty. Take it to the sink to wash it."); }
                    else Hint(id == Drinks.Gourd ? "Fill the gourd with erva-mate (hold the maté and press E on it), then fill its thermos with hot water from the kettle."
                            : Drinks.IsGlass(id) ? "It's empty: pour something into it (hold the carton and press E on it), or fill it at the faucet." : "It's empty: put a tea bag in (hold the box and press E on it), then pour on hot water from the kettle.");
                    return;
                }
                if (id == Drinks.Gourd) { Hint(s.bits.Count == 0 ? "Fill the gourd with erva-mate first." : "Its thermos is empty: pour in hot water from the kettle."); return; }
                if (Drinks.Unmade(s)) Hint("Now pour on just-boiled water from the kettle.");
                return;
            }
            // a teapot, the filter's jug, the thermos
            if (HasPot(s, id))
            {
                var cup = CupNear(0.7f);
                if (cup != null) { Kitchen.Do("pourcup", new JObject { ["k"] = key, ["to"] = cup.Key }); return; }
                if (Drinks.OwnCups(id) > 0) { Kitchen.Do("bite", new JObject { ["k"] = key }); return; }
                Hint("Put a mug or a cup beside it to pour into.");
                return;
            }
            if (s.bits.Count == 0 && s.dirty)
            {
                if (AtSink(out var sk)) { Kitchen.Do("scrub", new JObject { ["k"] = key }); sk.Splash(); }
                else Hint("It wants washing at the sink.");
                return;
            }
            if (s.bits.Count > 0) { Hint(id == Drinks.Filter ? "Now pour just-boiled water from the kettle through the coffee." : "Now pour on just-boiled water from the kettle."); return; }
            Hint(id == Drinks.Filter ? "Put ground coffee in the cloth filter (hold the coffee and press E on it)."
                : id == Drinks.Flask ? "Fill it from a teapot or the coffee filter (carry that to it and press E), or with hot water from the kettle."
                : "Put tea in it (hold the tea and press E on the teapot), then pour on hot water from the kettle.");
        }

        // ------------------------------------------------------------------ looks

        Renderer DrinkSurface(Vector3 floor, float radius, float depth, float fill)
        {
            float y = Mathf.Max(0.002f, depth * fill);
            float rad = radius * Mathf.Lerp(0.72f, 0.97f, fill);
            return Piece("liquid", floor + new Vector3(0, y, 0), new Vector3(rad / 0.1f, 1f, rad / 0.1f), 0, -2);
        }

        static readonly Color TeaBag = new Color(0.9f, 0.85f, 0.74f);

        void RebuildDrink(VesselState s)
        {
            _drinkLiquids.Clear();
            string id = Id;
            float left = s.bitesOf > 0 ? Mathf.Clamp01(s.bites / (float)s.bitesOf) : 1f;
            if (id == Drinks.Gourd)
            {
                if (s.bits.Any(b => b.id == "mate_tea"))
                {
                    var m = Piece("mound", _floor + Vector3.up * _depth * 0.55f, new Vector3(_radius * 0.85f / 0.05f, 1.3f, _radius * 0.85f / 0.05f), 0, -2);
                    Paint(m, Drinks.Erva);
                    if (s.water > 0.05f)
                    {
                        var w = Piece("liquid", _floor + new Vector3(-_radius * 0.35f, _depth * 0.82f, 0), new Vector3(_radius * 0.45f / 0.1f, 1f, _radius * 0.55f / 0.1f), 0, -2);
                        Paint(w, Drinks.ErvaWet);
                    }
                }
                return;
            }
            if (s.bits.Count == 0 && s.water <= 0.02f)
            {
                // drunk: a ring left at the bottom of the cup
                if (s.dirty && kind == Kind.Cup) Paint(DrinkSurface(_floor, _radius * 0.6f, _depth, 0.02f), new Color(0.62f, 0.48f, 0.34f));
                return;
            }
            bool showMain = kind == Kind.Cup || id == Drinks.Filter;
            bool wet = s.water > 0.02f || s.bits.Any(b => { var i = Food.Get(b.id); return i != null && !i.Brews && (i.form == "liquid" || i.form == "sauce" || i.form == "melt"); });
            if (wet)
            {
                float fill = kind == Kind.Cup ? Mathf.Lerp(0.12f, 0.85f, left) : Mathf.Lerp(0.2f, 0.8f, Mathf.Clamp01(s.water));
                if (showMain) _drinkLiquids.Add(DrinkSurface(_floor, _radius, _depth, fill));
                // a set's own cups show a cup of what the pot pours
                if (_cups.Count > 0 && (kind == Kind.Cup || s.bits.Count > 0 || id == Drinks.Flask))
                    foreach (var c in _cups) _drinkLiquids.Add(DrinkSurface(c, _cupRadius, _cupDepth, kind == Kind.Cup ? fill : 0.7f));
                // the tea bag floats in it
                if (kind == Kind.Cup && s.bits.Any(b => b.id == "tea_bags" && b.how.IndexOf('T') < 0))
                    Paint(Piece("teabag", _floor + Vector3.up * (_depth * fill + 0.002f) + new Vector3(_radius * 0.2f, 0, 0), Vector3.one * Mathf.Clamp(_radius / 0.04f, 0.6f, 1.2f), 30f, -2), TeaBag);
                return;
            }
            if (!showMain) return;
            // dry: a tea bag, a spoonful of powder or grounds on the bottom
            int k = 0;
            foreach (var b in s.bits)
            {
                var i = Food.Get(b.id);
                if (i == null) continue;
                Vector3 at = _floor + Vector3.up * 0.002f + new Vector3((k % 2) * _radius * 0.3f, 0.002f * k, 0);
                var r = b.id == "tea_bags" ? Piece("teabag", at, Vector3.one * Mathf.Clamp(_radius / 0.04f, 0.6f, 1.2f), 20f + k * 40f, -2)
                                           : Piece("mound", at, new Vector3(_radius * 0.55f / 0.05f, 0.45f, _radius * 0.55f / 0.05f), 0, -2);
                Paint(r, b.id == "tea_bags" ? TeaBag : i.raw);
                k++;
            }
        }

        void TintDrink(VesselState s)
        {
            if (_drinkLiquids.Count == 0) return;
            Color c = Drinks.Colour(s);
            foreach (var r in _drinkLiquids) if (r != null) Paint(r, c);
        }
    }
}
