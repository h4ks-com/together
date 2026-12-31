using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>What the shipyard does and what it costs. Everything is asked of the host and paid out of the wallet; a new ship may be paid off out of what her cargo brings.</summary>
    public static class Shipyard
    {
        public class Hull { public string id, name, words; public float price; }
        public static readonly Hull[] Hulls =
        {
            new Hull { id = "brig", name = "Brig", price = 450, words = "Two masts, quick on her feet, a cozy cabin and a hold that fills a purse. Two can sail her." },
            new Hull { id = "galleon", name = "Galleon", price = 2400, words = "Three masts, cabins and a hall below, a deep hold and her own pool for a boat. She likes a crew." },
        };
        public static Hull Of(string id) => Hulls.FirstOrDefault(h => h.id == id);
        public static readonly (string id, string name, float price)[] Spares = { ("plank", "Plank", 4), ("canvas", "Roll of canvas", 5), ("spar", "Spar", 25), ("tar", "Pot of tar", 3) };
        /// <summary>The first payment on a ship that is paid off out of her cargo.</summary>
        public static float Down(Hull h) => Mathf.Round(h.price * 0.09f);
        static readonly string[] Parts = { "wood", "paint", "trim", "deck", "sails", "figurehead", "stern", "lantern", "wheel", "nest" };
        public const float PatternPrice = 10, FlagPrice = 4, NamePrice = 3;

        public static string Get(ShipLook k, string what) => what switch { "wood" => k.wood, "paint" => k.paint, "trim" => k.trim, "deck" => k.deck, "sails" => k.sails, "sails2" => k.more.GetValueOrDefault("sails2"), "nest" => k.more.GetValueOrDefault("nest") ?? "barrel", "figurehead" => k.figurehead, "stern" => k.stern, "lantern" => k.lantern, "wheel" => k.wheel, "flag" => k.flag, "pattern" => k.pattern, "cannon" => k.cannon, _ => null };
        public static void Set(ShipLook k, string what, string id) { switch (what) { case "wood": k.wood = id; break; case "paint": k.paint = id; break; case "trim": k.trim = id; break; case "deck": k.deck = id; break; case "sails": k.sails = id; break; case "sails2": case "nest": k.more[what] = id; break; case "figurehead": k.figurehead = id; break; case "stern": k.stern = id; break; case "lantern": k.lantern = id; break; case "wheel": k.wheel = id; break; case "flag": k.flag = id; break; case "pattern": k.pattern = id; break; } }
        public static ShipLook Copy(ShipLook k) => JObject.FromObject(k).ToObject<ShipLook>();
        public static string GunAt(ShipLook k, string place) => k.guns.TryGetValue(place, out var g) ? g : k.cannon;

        /// <summary>What it costs to make one look into the other on this kind of ship, and what isn't to be had (null: everything is).</summary>
        public static float Cost(string plan, ShipLook a, ShipLook b, string who, out string no)
        {
            no = null; float sum = 0, big = plan == "galleon" ? 2 : 1; foreach (var w in Parts)
            {
                string id = Get(b, w); if (Get(a, w) == id) continue; var pick = ShipDress.Picks[w].FirstOrDefault(p => p.id == id); if (pick == null) { no = "The yard doesn't have that."; return 0; } if (ShipTreasure.IsUnique(w, id)) { if (!ShipTreasure.Has(who, w, id)) { no = $"{pick.name} is only found in a treasure chest. Choose another {(w == "sails" ? "sailcloth" : w == "lantern" ? "stern lantern" : w)}, and the yard can go ahead."; return 0; } continue; } if (w != "sails" && !(w == "wood" || w == "paint" || w == "trim" || w == "deck") && !ShipDress.Have(w, id)) { no = "The yard doesn't have that."; return 0; } sum += pick.price * big;
            }
            if (a.pattern != b.pattern || (b.pattern == "own" && a.sailPicture != b.sailPicture) || Get(a, "sails2") != Get(b, "sails2")) sum += b.pattern == "plain" ? 0 : PatternPrice * big;
            if (a.flag != b.flag || (b.flag == "own" && a.flagPicture != b.flagPicture)) { if (ShipTreasure.IsUnique("flag", b.flag)) { if (!ShipTreasure.Has(who, "flag", b.flag)) { no = "That flag is only found in a treasure chest. Choose another flag, and the yard can go ahead."; return 0; } } else sum += FlagPrice; }
            var pl = ShipPlan.Get(plan); if (pl != null) foreach (var c in pl.cannons) { string was = GunAt(a, c.id), now = GunAt(b, c.id); if (was != now) sum += Gun(now) - Gun(was) * 0.5f; } return Mathf.Round(sum * 100) / 100;
        }
        static float Gun(string id) => string.IsNullOrEmpty(id) ? 0 : ShipGuns.Kinds.FirstOrDefault(k => k.id == id)?.price ?? 0;
        /// <summary>A look read from the net: only what a look can be.</summary>
        static ShipLook Clean(JToken t, ShipPlan plan)
        {
            var k = t?.ToObject<ShipLook>() ?? new ShipLook(); k.guns = k.guns ?? new Dictionary<string, string>(); k.more = k.more ?? new Dictionary<string, string>(); k.wear = Mathf.Clamp01(k.wear); k.tatters = Mathf.Clamp01(k.tatters); if (!string.IsNullOrEmpty(k.cannon) && ShipGuns.Kinds.All(g => g.id != k.cannon)) k.cannon = "iron"; foreach (var g in k.guns.Keys.ToList()) if (plan.cannons.All(c => c.id != g) || (k.guns[g] != "" && ShipGuns.Kinds.All(q => q.id != k.guns[g]))) k.guns.Remove(g);
            if (ShipPictures.Patterns.All(p => p.id != k.pattern)) k.pattern = "plain"; if (k.flag != "own" && ShipPictures.Flags.All(p => p.id != k.flag)) k.flag = "skull"; if (!Phone.PhotoPrints.Good(k.sailPicture ?? "")) k.sailPicture = null; if (!Phone.PhotoPrints.Good(k.flagPicture ?? "")) k.flagPicture = null; return k;
        }
        static string Named(string n) { n = new string((n ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim(); return n.Length > 24 ? n.Substring(0, 24).Trim() : n; }
        /// <summary>Does she lie in this harbor, with a yard in it? Null: yes.</summary>
        static string No(ShipState s, ShipHarbor h, string who) => h == null || !h.shipyard ? "There's no shipyard here." : ShipTrade.NotHere(s, h, who);

        internal static void Register()
        {
            ShipAsk.On["newship"] = (who, from, a) =>
            {
                var h = ShipHarbor.Of(a.S("harbor")); var hull = Of(a.S("plan")); var plan = hull == null ? null : ShipPlan.Get(hull.id); if (h == null || !h.shipyard) return (false, "There's no shipyard here."); if (plan == null) return (false, "The yard can't build that one."); if (!h.Takes(hull.id)) return (false, $"The water at {h.name} is too shallow for a {hull.name.ToLowerInvariant()}. Another yard builds them."); if (ShipBook.Mine(who).Count >= 6) return (false, "Six ships are enough for one captain.");
                bool loan = (bool?)a["loan"] == true; if (loan && ShipBook.Mine(who).Any(q => q.owed > 0)) return (false, "\"Pay off the first one, then we'll talk about a second.\""); var look = Clean(a["look"], plan); look.more.Remove("purse"); look.more.Remove("map"); float extra = Cost(hull.id, new ShipLook(), look, who, out string no); if (no != null) return (false, no); extra = Mathf.Max(0, extra);
                float now = (loan ? Down(hull) : hull.price) + extra; if (!Wallet.Spend(who, now, $"a {hull.name.ToLowerInvariant()}{(loan ? ", first payment" : "")}")) return (false, $"That comes to {Food.Money(now)}, and that is more than you have.");
                var s = ShipBook.New(hull.id, who, h.id); if (s == null) { Wallet.Earn(who, now, "the shipyard gave it back"); return (false, "The yard couldn't launch her."); } s.look = look; s.name = Named(a.S("name")); s.owed = loan ? hull.price - Down(hull) : 0; ShipBook.Remake(s); ShipAsk.More = new JObject { ["ship"] = s.key };
                return (true, $"{(s.name.Length > 0 ? s.name : "She")} is yours. She lies at the pier{(loan ? $"; {Food.Money(s.owed)} is still owed, and a quarter of what her cargo brings goes to it by itself" : "")}.");
            };
            ShipAsk.On["look"] = (who, from, a) =>
            {
                var s = ShipBook.Of(a.S("ship")); string not = No(s, ShipHarbor.Of(a.S("harbor")), who); if (not != null) return (false, not); var look = Clean(a["look"], ShipPlan.Get(s.plan)); foreach (var k in look.more.Keys.ToList()) if (k != "sails2" && k != "nest") look.more.Remove(k); foreach (var k in s.look.more) if (k.Key != "sails2" && k.Key != "nest") look.more[k.Key] = k.Value;
                float cost = Cost(s.plan, s.look, look, who, out string no); if (no != null) return (false, no); string name = Named(a.S("name")); bool named = a["name"] != null && name != (s.name ?? ""); if (named) cost += NamePrice; if (cost > 0 && !Wallet.Spend(who, cost, "work on " + ShipTrade.Called(s))) return (false, $"That comes to {Food.Money(cost)}, and that is more than you have."); if (cost < 0) { float off = Mathf.Min(s.owed, -cost); s.owed -= off; if (-cost - off > 0) Wallet.Earn(who, -cost - off, "cannons sold to the yard"); }      // (what the yard is still owed comes first)
                bool guns = s.look.cannon != look.cannon || !Same(s.look.guns, look.guns); s.look = look; if (named) s.name = name; ShipBook.Changed(s); var ship = Ship.Of(s.key); if (guns && ship != null) ship.GunsAgain(); return (true, cost > 0 ? $"Done, for {Food.Money(cost)}. She looks it." : "Done.");
            };
            ShipAsk.On["spares"] = (who, from, a) =>
            {
                var s = ShipBook.Of(a.S("ship")); string not = No(s, ShipHarbor.Of(a.S("harbor")), who); if (not != null) return (false, not); string what = a.S("what"); int n = Mathf.Clamp(a.I("n"), 1, 50); var q = Spares.FirstOrDefault(p => p.id == what); if (q.id == null) return (false, "The yard doesn't have that."); int have = s.spares.GetValueOrDefault(what); n = Mathf.Min(n, 60 - have); if (n <= 0) return (false, "There's no room for more of those.");
                if (!Wallet.Spend(who, n * q.price, "spares: " + q.name.ToLowerInvariant())) return (false, $"That comes to {Food.Money(n * q.price)}, and that is more than you have."); s.spares[what] = have + n; ShipBook.Changed(s); return (true, $"{n} more aboard: {q.name.ToLowerInvariant()}.");
            };
            ShipAsk.On["mend"] = (who, from, a) =>
            {
                var s = ShipBook.Of(a.S("ship")); string not = No(s, ShipHarbor.Of(a.S("harbor")), who); if (not != null) return (false, not); var ship = Ship.Of(s.key); if (ship == null) return (false, "She isn't here."); float cost = ship.MendPrice; if (cost <= 0) return (false, "There's nothing to mend. She is sound.");
                if (!Wallet.Spend(who, cost, "repairs on " + ShipTrade.Called(s))) return (false, $"That comes to {Food.Money(cost)}, and that is more than you have."); ship.Mend(); ShipBook.Changed(s); return (true, $"Every plank sound, every sail whole, for {Food.Money(cost)}.");
            };
            ShipAsk.On["payoff"] = (who, from, a) =>
            {
                var s = ShipBook.Of(a.S("ship")); if (s == null || !ShipBook.May(s, who)) return (false, "That isn't your ship."); if (s.owed <= 0) return (false, "Nothing is owed on her."); float n = Mathf.Min(s.owed, Mathf.Max(1, a.F("n"))); if (!Wallet.Spend(who, n, "paying off " + ShipTrade.Called(s))) return (false, $"You don't have {Food.Money(n)}."); s.owed = Mathf.Max(0, Mathf.Round((s.owed - n) * 100) / 100); ShipBook.Changed(s); return (true, s.owed <= 0 ? $"That was the last of it. {ShipTrade.Called(s)} is all yours." : $"{Food.Money(s.owed)} to go.");
            };
        }
        static bool Same(Dictionary<string, string> a, Dictionary<string, string> b) => a.Count == b.Count && a.All(q => b.TryGetValue(q.Key, out var v) && v == q.Value);
        /// <summary>The yard in words, for companions.</summary>
        public static string Said() => "The shipyard builds: " + string.Join("; ", Hulls.Select(h => $"a {h.name.ToLowerInvariant()} for {Food.Money(h.price)} (or {Food.Money(Down(h))} now and the rest out of her cargo)")) + ". It also paints, rigs, arms and mends the ships that lie here.";
    }
}
