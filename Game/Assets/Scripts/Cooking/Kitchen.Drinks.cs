using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// Drinks, decided by the game that decides the kitchen: putting things in cups and teapots, drinking, pouring a cup
    /// from a teapot, filling the thermos, the coffee machine, the chimarrão's rounds. (Drinks says what they are.)
    /// </summary>
    public partial class Kitchen
    {
        /// <summary>Is this key a cup, a glass, a teapot, the filter, the thermos or the gourd?</summary>
        static bool DrinkVessel(string key, out Vessel v)
        {
            v = null;
            if (!Thing(key, out var p)) return false;
            v = p.GetComponent<Vessel>();
            return v != null && v.ForDrink;
        }

        static string NameOf(Vessel v) => Label(v.Id) ?? "cup";

        void AddToDrink(Placed food, Ingredient ing, Placed vp, Vessel v, int by, string who)
        {
            string k = vp.key, id = v.Id;
            var s = Of(k);
            s.cup = id;
            if (v.kind == Vessel.Kind.Cup)
            {
                if (id == Drinks.Gourd)
                {
                    if (ing.id != "mate_tea") { Fx("hint", k, "Only erva-mate goes in the gourd.", by); return; }
                    if (s.bits.Any(b => b.id == "mate_tea")) { Fx("hint", k, Used.TryGetValue("mate:" + k, out int r) && r >= 12 ? "That erva is washed out: tip it into the trash can first." : "The gourd is full of erva already.", by); return; }
                    s.bits.Add(new Bit { id = ing.id, cut = true });
                    Used["mate:" + k] = 0; OthersChanged();
                    s.cookId = by; s.cookName = who; s.dirty = false;
                    UseUp(food, ing);
                    Changed(k); Fx("add", k, ing.name, by);
                    Fx("hint", k, s.water > 0.05f ? "Ready: drink it (E), and pass it round." : "Now fill its thermos with hot water from the kettle.", by);
                    Happened?.Invoke("add", k, who + " filled the chimarrão's gourd with erva");
                    return;
                }
                if (!Drinks.GoesInCup(ing)) { Fx("hint", k, "That doesn't go in a " + NameOf(v) + ".", by); return; }
                if (s.dirty) { Fx("hint", k, "It's dirty: wash it at the sink first.", by); return; }
                if (s.bits.Count(b => Food.Get(b.id)?.Seasoning != true) >= v.Room && !ing.Seasoning) { Fx("full", k, null, by); return; }
                if (s.bits.Count(b => Food.Get(b.id)?.Seasoning == true) >= 4 && ing.Seasoning) { Fx("full", k, null, by); return; }
                s.bits.Add(new Bit { id = ing.id, cut = true });
                s.dish = null; s.bites = s.bitesOf = 0;
                if (ing.Brews || s.cookName == null || s.bits.Count == 1) { s.cookId = by; s.cookName = who; }
                UseUp(food, ing);
                Changed(k);
                Fx("add", k, ing.name, by);
                if (ing.id == "coffee") Fx("hint", k, "Ground coffee wants a filter: the coffee machine or the coador. In a cup it's gritty.", by);
                else if (ing.id == "black_tea") Fx("hint", k, "Loose tea is best made in a teapot: in a cup you get the leaves too.", by);
                else if (ing.Brews && s.water <= 0.05f) Fx("hint", k, "Now pour on just-boiled water from the kettle.", by);
                else if (ing.Brews && s.warm <= 0) Fx("hint", k, "That water's cold: it won't brew. Pour it away and use the kettle.", by);
                Happened?.Invoke("add", k, who + " put " + ing.name + " in the " + NameOf(v));
                return;
            }
            // a teapot or the coffee filter
            string why = Drinks.RefuseInBrewer(ing, id);
            if (why != null) { Fx("hint", k, why, by); return; }
            if (s.dirty && s.bits.Count == 0) { Fx("hint", k, "It wants washing at the sink first.", by); return; }
            if (s.bits.Count >= v.Room) { Fx("full", k, null, by); return; }
            s.bits.Add(new Bit { id = ing.id, cut = true });
            s.dirty = false; s.dish = null;
            s.cookId = by; s.cookName = who;
            UseUp(food, ing);
            Changed(k);
            Fx("add", k, ing.name, by);
            if (s.water <= 0.05f) Fx("hint", k, id == Drinks.Filter ? "Now pour just-boiled water from the kettle through it." : "Now pour on just-boiled water from the kettle.", by);
            Happened?.Invoke("add", k, who + " put " + ing.name + " in the " + NameOf(v));
        }

        /// <summary>A sip from a cup; a cup drunk from a tea set's own cups; a round of chimarrão.</summary>
        void Sip(string k, Vessel v, int by, string who)
        {
            var s = Of(k);
            string id = v.Id;
            s.cup = id;
            if (id == Drinks.Gourd) { MateRound(k, s, by, who); return; }
            if (v.kind == Vessel.Kind.Brewer)
            {
                if (Drinks.OwnCups(id) == 0) { Fx("hint", k, "Put a mug or a cup beside it to pour into.", by); return; }
                if (s.water <= 0.05f || (s.bits.Count == 0 && id != Drinks.Flask)) return;
                var cup = Drinks.Poured(s, id);
                string drink = Drinks.Name(cup, "teacup");
                float q = Drinks.Quality(cup, "teacup");
                if (s.cookName != null && s.cookName != who && q >= 0.6f) Wallet.Earn(s.cookName, 0.5f, "making " + drink + " for " + who);
                string maker = s.cookName;
                s.water -= 1f / Drinks.Capacity(id);
                if (s.water < 0.03f) Empty(s);
                Changed(k);
                Fx("drank", k, drink + ". " + Food.Verdict(q, false), by);
                Finished?.Invoke(by, who, drink, q, false, maker);
                return;
            }
            if (!Drinks.Drinkable(s, id)) { if (Drinks.Unmade(s)) Fx("hint", k, "Now pour on just-boiled water from the kettle.", by); return; }
            if (s.dish == null || s.bitesOf == 0)
            {
                s.dish = Drinks.Name(s, id);
                s.quality = Drinks.Quality(s, id);
                s.bites = s.bitesOf = 4;
            }
            if (s.bites == s.bitesOf && s.cookName != null && s.cookName != who && s.quality >= 0.6f) Wallet.Earn(s.cookName, 0.5f, "making " + s.dish + " for " + who);
            s.bites--;
            if (s.bites <= 0)
            {
                string dish = s.dish, cook = s.cookName;
                float q = s.quality;
                Empty(s);
                Changed(k);
                Fx("drank", k, dish + ". " + Food.Verdict(q, false), by);
                Finished?.Invoke(by, who, dish, q, false, cook);
            }
            else { Changed(k); Fx("sip", k, null, by); }
        }

        /// <summary>The gourd is drunk dry through the bomba and filled again from its thermos; after a dozen rounds the
        /// erva is washed out.</summary>
        void MateRound(string k, VesselState s, int by, string who)
        {
            if (!s.bits.Any(b => b.id == "mate_tea")) { Fx("hint", k, "Fill the gourd with erva-mate first.", by); return; }
            if (s.water <= 0.05f) { Fx("hint", k, "Its thermos is empty: pour in hot water from the kettle.", by); return; }
            Used.TryGetValue("mate:" + k, out int n);
            n++;
            Used["mate:" + k] = n; OthersChanged();
            bool cold = s.warm <= 0;
            string drink = n > 12 ? "washed-out chimarrão" : cold ? "tereré" : "chimarrão";
            float q = n > 12 ? 0.4f : cold ? 0.88f : 0.93f;
            s.water = Mathf.Max(0f, s.water - 0.125f);
            if (s.cookName != null && s.cookName != who && n <= 12 && (n == 1 || n % 4 == 0)) Wallet.Earn(s.cookName, 0.25f, "a round of " + drink + " for " + who);
            Changed(k);
            Fx("drank", k, drink + ". " + Food.Verdict(q, false), by);
            Finished?.Invoke(by, who, drink, q, false, s.cookName);
            if (n == 12) Fx("hint", k, "The erva is washed out now (lavado): tip it into the trash can and fill the gourd again.", by);
            else if (s.water <= 0.05f) Fx("hint", k, "The thermos is empty: fill it from the kettle.", by);
        }

        /// <summary>A cup poured from a teapot, the filter's jug or the thermos.</summary>
        void PourCup(string k, string to, int by, string who)
        {
            if (k == null || to == null || k == to || !DrinkVessel(k, out var pot) || !DrinkVessel(to, out var cupV)) return;
            var s = Of(k); var d = Of(to);
            string id = pot.Id;
            s.cup = id; d.cup = cupV.Id;
            if (s.water <= 0.05f) { Fx("hint", k, "It's empty.", by); return; }
            if (d.dirty) { Fx("hint", to, "That cup's dirty: wash it at the sink first.", by); return; }
            if (d.water > 0.05f || d.bits.Any(b => { var i = Food.Get(b.id); return i == null || i.Brews || i.kind == "drink"; })) { Fx("hint", to, "There's a drink in that one already.", by); return; }
            var cup = Drinks.Poured(s, id);
            var extras = d.bits;
            d.bits = cup.bits.Concat(extras).ToList();
            d.water = 1f; d.warm = Mathf.Max(d.warm, s.warm);
            d.dish = null; d.bites = d.bitesOf = 0; d.dirty = false;
            d.cookId = s.cookId; d.cookName = s.cookName ?? who;
            s.water -= 1f / Drinks.Capacity(id);
            if (s.water < 0.03f) Empty(s);
            Changed(k); Changed(to);
            Fx("kettle", to, "pour", by);
            Happened?.Invoke("serve", to, who + " poured a cup of " + Drinks.Name(cup, "teacup"));
        }

        /// <summary>A teapot or the filter's jug tipped into the thermos: it keeps hot for hours.</summary>
        void PourIn(string k, string to, int by, string who)
        {
            if (k == null || to == null || k == to || !DrinkVessel(k, out var from) || !DrinkVessel(to, out var flask)) return;
            var s = Of(k); var d = Of(to);
            if (s.water <= 0.05f) { Fx("hint", k, "It's empty.", by); return; }
            if (d.dirty && d.bits.Count == 0 && d.water <= 0.05f) { Fx("hint", to, "It wants washing at the sink first.", by); return; }
            var cup = Drinks.Poured(s, from.Id);
            foreach (var b in cup.bits) if (!d.bits.Any(x => x.id == b.id)) d.bits.Add(b);
            float cups = s.water * Drinks.Capacity(from.Id);
            d.water = Mathf.Min(1f, d.water + cups / Drinks.Capacity(flask.Id));
            if (s.warm > 0) d.warm = Drinks.FlaskWarm;
            d.dirty = false; d.cup = flask.Id; d.cookId = s.cookId; d.cookName = s.cookName ?? who;
            Empty(s);
            Changed(k); Changed(to);
            Fx("kettle", to, "pour", by);
            Fx("hint", to, "In the thermos: it keeps hot for hours.", by);
        }

        /// <summary>A pan of tea, hot chocolate or warm milk poured into a cup.</summary>
        void ServeCup(string k, string to, Vessel cupV, int by, string who)
        {
            var s = Of(k); var d = Of(to);
            d.cup = cupV.Id;
            if (cupV.kind != Vessel.Kind.Cup || cupV.Id == Drinks.Gourd) return;
            if (d.dirty) { Fx("hint", to, "That cup's dirty: wash it at the sink first.", by); return; }
            if (d.water > 0.05f || d.bits.Any(b => { var i = Food.Get(b.id); return i == null || i.Brews || i.kind == "drink"; })) { Fx("hint", to, "There's a drink in that one already.", by); return; }
            if (s.bitesOf == 0) { s.bitesOf = Mathf.Clamp(Food.Body(s).Count() + 2, 3, 6); s.bites = s.bitesOf; }
            var extras = d.bits;
            d.bits = s.bits.GroupBy(b => b.id).Select(g => { var c = g.OrderByDescending(x => x.cook).First().Copy(); c.p = 0; return c; }).Concat(extras).ToList();
            bool justHot = s.bits.Any(b => b.rest < 120f && b.cook > 0.3f);
            d.water = s.water > 0.05f ? 1f : 0f;
            d.warm = justHot ? Drinks.CupWarm : 0f;
            d.dish = null; d.bites = d.bitesOf = 0; d.dirty = false;
            d.cookId = s.cookId; d.cookName = s.cookName ?? who;
            s.bites--;
            if (s.bites <= 0) Empty(s);
            Changed(k); Changed(to);
            Fx("kettle", to, "pour", by);
            Happened?.Invoke("serve", to, who + " poured " + Drinks.Name(d, cupV.Id));
        }

        /// <summary>A cup, a teapot or the gourd tipped out: a drink down the sink; used leaves, grounds or the
        /// washed-out erva into the bin.</summary>
        void TipDrink(string k, VesselState s, Vessel v, string to, int by, string who)
        {
            string id = v.Id;
            s.cup = id;
            var sink = Sink.All.FirstOrDefault(x => x != null && x.Key == to);
            if (sink != null)
            {
                if (s.bits.Count == 0 && s.water <= 0.02f) { Fx("hint", k, "There's nothing in it.", by); return; }
                string what = Food.DishName(s);
                if (id == Drinks.Gourd) { s.bits.Clear(); s.water = 0; s.warm = 0; s.dish = null; s.bites = s.bitesOf = 0; Used.Remove("mate:" + k); OthersChanged(); }
                else Empty(s);
                Changed(k);
                Fx("pour", to, null, by);
                Happened?.Invoke("poured", k, who + " poured the " + what + " down the sink");
                return;
            }
            if (!Thing(to, out var bin) || !IsBin(bin.catalogueId)) return;
            if (s.bits.Count == 0) { Fx("hint", k, "There's nothing in it to tip out.", by); return; }
            if (id != Drinks.Gourd && s.water > 0.05f) { Fx("hint", k, "A drink goes down the sink, not in the trash can.", by); return; }
            if (Full(bin)) { Fx("hint", to, IsWheelie(bin.catalogueId) ? "The wheeled trash can is full." : "The trash can is full. Take the bag out first (Use on the trash can).", by); return; }
            string old = id == Drinks.Gourd ? "old erva" : Food.DishName(s);
            if (id == Drinks.Gourd) { s.bits.Clear(); s.dish = null; s.bites = s.bitesOf = 0; Used.Remove("mate:" + k); OthersChanged(); }
            else Empty(s);
            Changed(k);
            Add(bin, 1);
            Fx("binin", to, null, by);
            Happened?.Invoke("binned", to, who + " tipped the " + old + " into the " + NameOfBin(bin));
        }

        // ------------------------------------------------------------------ the coffee machine

        readonly Dictionary<string, (float at, string cup)> _coffeeOn = new Dictionary<string, (float, string)>();
        public const float CoffeeSeconds = 12f;

        /// <summary>Its tank (Used "coffeew:key", cups of water), its basket (Used "coffeeg:key", cups of grounds), and
        /// whether it is making one ("coffee:key").</summary>
        void CoffeeDo(JObject a, int by, string who)
        {
            string k = (string)a["k"], what = (string)a["do"];
            if (k == null) return;
            Used.TryGetValue("coffeew:" + k, out int water);
            Used.TryGetValue("coffeeg:" + k, out int grounds);
            switch (what)
            {
                case "fill":
                    Used["coffeew:" + k] = 6; OthersChanged(); Fx("coffee", k, "fill", by);
                    break;
                case "grounds":
                {
                    if (!Thing((string)a["f"], out var food) || Food.Get(food.catalogueId)?.id != "coffee") { Fx("hint", k, "Only ground coffee goes in the coffee machine.", by); break; }
                    if (grounds >= 6) { Fx("hint", k, "There's coffee enough in it for six cups.", by); break; }
                    Used["coffeeg:" + k] = Mathf.Min(6, grounds + 2); OthersChanged();
                    UseUp(food, Food.Get("coffee"));
                    Fx("coffee", k, "grounds", by);
                    if (water == 0) Fx("hint", k, "Now its water tank: take it to the sink to fill it.", by);
                    break;
                }
                case "make":
                {
                    string to = (string)a["to"];
                    if (_coffeeOn.ContainsKey(k)) break;
                    if (water <= 0) { Fx("hint", k, "Its water tank is empty: take it to the sink to fill it.", by); break; }
                    if (grounds <= 0) { Fx("hint", k, "Put ground coffee in it first (hold the coffee and press E on the machine).", by); break; }
                    if (!DrinkVessel(to, out var cupV) || cupV.kind != Vessel.Kind.Cup) { Fx("hint", k, "Put a mug or a cup beside it first.", by); break; }
                    _coffeeOn[k] = (Time.time, to);
                    Used["coffee:" + k] = 1; OthersChanged();
                    Fx("coffee", k, "on", by);
                    Happened?.Invoke("add", k, who + " is making coffee");
                    _coffeeBy[k] = (by, who);
                    break;
                }
            }
        }

        readonly Dictionary<string, (int by, string who)> _coffeeBy = new Dictionary<string, (int, string)>();

        void DrinksTick()
        {
            if (_coffeeOn.Count == 0) return;
            foreach (var k in _coffeeOn.Keys.ToList())
            {
                var (at, cupKey) = _coffeeOn[k];
                if (Time.time - at < CoffeeSeconds) continue;
                _coffeeOn.Remove(k);
                Used.Remove("coffee:" + k);
                _coffeeBy.TryGetValue(k, out var maker);
                Used.TryGetValue("coffeew:" + k, out int water);
                Used.TryGetValue("coffeeg:" + k, out int grounds);
                Used["coffeew:" + k] = Mathf.Max(0, water - 1);
                Used["coffeeg:" + k] = Mathf.Max(0, grounds - 1);
                OthersChanged();
                Fx("coffee", k, "done", maker.by);
                // the cup must still be under it
                if (!Thing(k, out var machine) || !DrinkVessel(cupKey, out var cupV) || (cupV.transform.position - machine.transform.position).sqrMagnitude > 0.7f * 0.7f)
                { Fx("hint", k, "The cup was taken away: the coffee went in the drip tray.", maker.by); continue; }
                var d = Of(cupKey);
                d.cup = cupV.Id;
                d.bits.Insert(0, new Bit { id = "coffee", cut = true, cook = 1f, how = "E" });
                d.water = 1f; d.warm = Drinks.CupWarm;
                d.dish = null; d.bites = d.bitesOf = 0; d.dirty = false;
                d.cookId = maker.by; d.cookName = maker.who;
                Changed(cupKey);
                Fx("hint", cupKey, "Your espresso is ready.", maker.by);
            }
        }
    }
}
