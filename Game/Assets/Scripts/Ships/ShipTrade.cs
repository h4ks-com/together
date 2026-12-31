using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>What the harbors trade in (Resources/Ships/goods.json) and what it costs where: cheap where it is made, dear where it is wanted, drifting a little from day to
    /// day, going down where much was sold and up where much was bought, and coming back by itself. The host's game keeps count; every game works out the same prices.</summary>
    public static class ShipTrade
    {
        public class Kind { public string id, name, kind, people, line; [JsonProperty("base")] public float price; public int size = 1; public bool Loot => string.IsNullOrEmpty(people); }
        class File_ { public List<Kind> goods; }
        static Dictionary<string, Kind> _goods;
        static Dictionary<string, Kind> Book { get { if (_goods != null) return _goods; var t = Resources.Load<TextAsset>("Ships/goods"); var l = t != null ? JsonConvert.DeserializeObject<File_>(t.text)?.goods : null; if (l == null) Debug.LogError("[Harbor] no goods (Resources/Ships/goods.json)"); return _goods = (l ?? new List<Kind>()).ToDictionary(g => g.id); } }
        public static Kind Good(string id) => id != null && Book.TryGetValue(id, out var g) ? g : null;
        public static IEnumerable<Kind> Goods => Book.Values;
        public static string Name(string id) => Good(id)?.name ?? (id ?? "").Replace('_', ' ');

        // ------------------------------------------------------------------ prices

        /// <summary>A day of the world is an hour (DayCycle).</summary>
        public static double Day => Craft.Now / 3600.0;
        const float Back = 0.55f;      // (how much of a glut is left after a day)
        static float Hash(string s, int n) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } h ^= (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xffffff) / 16777215f; }
        static float Drift(string h, string g, double day) { string k = h + "|" + g; int d = (int)Math.Floor(day); float f = (float)(day - d); f = f * f * (3 - 2 * f); return Mathf.Lerp(Hash(k, d), Hash(k, d + 1), f) * 2 - 1; }
        static float Much(string h, string g) { if (!ShipBook.Now.market.TryGetValue(h + "|" + g, out var s)) return 0; return s.much * Mathf.Pow(Back, (float)Math.Max(0, Day - s.at)); }
        static void Add(string h, string g, float by) { ShipBook.Now.market[h + "|" + g] = new ShipBook.Stock { much = Mathf.Clamp(Much(h, g) + by, -0.8f, 1.1f), at = Day }; }
        /// <summary>What a crate is worth there now, before the merchant's cut.</summary>
        public static float Worth(ShipHarbor h, Kind g, float more = 0)
        {
            float k = h.makes.Contains(g.id) ? 0.62f : h.wants.Contains(g.id) ? 1.55f : 0.97f; return g.price * k * (1 + 0.13f * Drift(h.id, g.id, Day)) * Mathf.Exp(-0.75f * (Much(h.id, g.id) + more));
        }
        static float Step(Kind g) => 0.02f * g.size;      // (each crate more or less moves the price by a hundredth and a half)
        static float Round(float p) => Mathf.Max(0.05f, p < 5 ? Mathf.Round(p * 20) / 20 : p < 30 ? Mathf.Round(p * 4) / 4 : Mathf.Round(p));
        /// <summary>For sale there at all: what they make, and a little of what passes through.</summary>
        public static bool Sells(ShipHarbor h, Kind g) => g.id == "fairy_dust" ? h.Pirate && Much(h.id, g.id) > -0.3f : !g.Loot && (h.makes.Contains(g.id) || !h.wants.Contains(g.id) && Hash("stock" + h.id + g.id, (int)Math.Floor(Day / 2)) < 0.22f);
        public static float Buys(ShipHarbor h, Kind g, int n = 1) { float sum = 0; for (int i = 0; i < n; i++) sum += Round(Worth(h, g, -Step(g) * i) * 1.04f); return sum; }
        public static float Pays(ShipHarbor h, Kind g, int n = 1) { float sum = 0; for (int i = 0; i < n; i++) sum += Round(Worth(h, g, Step(g) * i) * 0.95f); return sum; }

        /// <summary>The prices I last saw in each harbor (for the phone): only what I was there for.</summary>
        public class Seen { public double day; public Dictionary<string, float> pays = new Dictionary<string, float>(), asks = new Dictionary<string, float>(); }
        public static readonly Dictionary<string, Seen> Last = new Dictionary<string, Seen>();
        static float _lookAt;
        internal static void Tick()
        {
            if (Time.unscaledTime < _lookAt) return; _lookAt = Time.unscaledTime + 5f; var me = Media.Radio.LocalPlayer(); if (me == null) return; var h = ShipHarbor.Near(me.transform.position); if (h == null) return;
            var s = new Seen { day = Day }; foreach (var g in Goods) { s.pays[g.id] = Pays(h, g); if (Sells(h, g)) s.asks[g.id] = Buys(h, g); } Last[h.id] = s;
        }

        // ------------------------------------------------------------------ what one can ask for

        /// <summary>Loading by the harbor's hands, a crate, when she has no crew of her own.</summary>
        public const float Hands = 0.25f; public const float HandPrice = 12f; public const float LoanShare = 0.25f;
        public static int CrewMost(string plan) => plan == "galleon" ? 16 : 7;
        static ShipState Ship_(JObject a) => ShipBook.Of(a.S("ship"));
        /// <summary>Does she lie in this harbor (and is she hers or his who asks)? Null: yes.</summary>
        internal static string NotHere(ShipState s, ShipHarbor h, string who) => h == null ? "There's no harbor here." : s == null ? "There's no such ship." : !ShipBook.May(s, who) ? "That isn't your ship." : s.sunk ? "She is under water." : ShipHarbor.Flat(PlaceOf(s), h.At) > h.Round + 40f ? $"{Called(s)} doesn't lie in this harbor." : null;
        public static Vector3 PlaceOf(ShipState s) { var ship = Ship.Of(s.key); return ship != null ? ship.transform.position : new Vector3(s.x, Ship.World_Sea, s.z); }
        public static string Called(ShipState s) => string.IsNullOrEmpty(s.name) ? "Your ship" : s.name;
        static string Crates(int n) => n == 1 ? "1 crate" : n + " crates";

        internal static void Register()
        {
            TavernKeeper.Ears();
            ShipAsk.On["buy"] = (who, from, a) =>
            {
                var h = ShipHarbor.Of(a.S("harbor")); var g = Good(a.S("good")); int n = Mathf.Clamp(a.I("n"), 1, 500); if (h == null || g == null) return (false, "They don't have that."); if (!Sells(h, g)) return (false, $"{h.name} has no {g.name.ToLowerInvariant()} to sell just now."); if (g.id == "fairy_dust") n = 1;
                bool hand = (bool?)a["hand"] == true; var s = Ship_(a); float cost;
                if (hand)
                {
                    n = Mathf.Min(n, 6); cost = Buys(h, g, n); if (!Wallet.Spend(who, cost, $"{Crates(n)} of {g.name.ToLowerInvariant()} at {h.name}")) return (false, $"That comes to {Food.Money(cost)}, and that is more than you have.");
                    ShipSmall.PutOut("ship:cargo~" + g.id, n, h.Shop + Quaternion.Euler(0, h.yaw, 0) * new Vector3(-2f, 0, 1.6f)); Add(h.id, g.id, -Step(g) * n); After(); return (true, $"Paid {Food.Money(cost)}. {(n == 1 ? "It stands" : "They stand")} by the board: pick one up with {Key("take")} and carry it aboard.");
                }
                string no = NotHere(s, h, who); if (no != null) return (false, no); int room = Room(s) / g.size; if (room <= 0) return (false, "The hold is full."); n = Mathf.Min(n, room); cost = Buys(h, g, n); float load = s.crew > 0 ? 0 : Hands * n;
                if (!Wallet.Spend(who, cost + load, $"{Crates(n)} of {g.name.ToLowerInvariant()} at {h.name}")) return (false, $"That comes to {Food.Money(cost + load)}, and that is more than you have.");
                Put(s, g.id, n, cost / n); Add(h.id, g.id, -Step(g) * n); After(); ShipBook.Changed(s); return (true, $"{Crates(n)} of {g.name.ToLowerInvariant()} for {Food.Money(cost)}{(load > 0 ? $", and {Food.Money(load)} to the harbor's hands for loading" : ". Your crew carries it aboard")}.");
            };
            ShipAsk.On["sell"] = (who, from, a) =>
            {
                var h = ShipHarbor.Of(a.S("harbor")); var g = Good(a.S("good")); int n = Mathf.Clamp(a.I("n"), 1, 500); if (h == null || g == null) return (false, "They don't buy that."); var s = Ship_(a); int had = 0; string from_;
                if ((bool?)a["hand"] == true) { var near = OnQuay(h, g.id); n = Mathf.Min(n, near.Count); if (n == 0) return (false, $"There's no {g.name.ToLowerInvariant()} standing by the board."); foreach (var p in near.Take(n)) HouseLayout.Apply(new HouseLayout.State { key = p.key, id = p.catalogueId, present = false }, true); from_ = "off the quay"; }
                else { string no = NotHere(s, h, who); if (no != null) return (false, no); had = Count(s, g.id); n = Mathf.Min(n, had); if (n == 0) return (false, "There's none of that aboard."); Take(s, g.id, n); from_ = "out of " + Called(s); }
                float got = Pays(h, g, n), yard = 0; Add(h.id, g.id, Step(g) * n); var debt = s ?? ShipBook.Mine(who).Find(q => q.owed > 0); if (debt != null && debt.owed > 0) { yard = Mathf.Min(debt.owed, Mathf.Round(got * LoanShare * 100) / 100); debt.owed = Mathf.Max(0, debt.owed - yard); if (debt != s) ShipBook.Changed(debt); }
                Wallet.Earn(who, got - yard, $"{Crates(n)} of {g.name.ToLowerInvariant()} at {h.name}"); After(); if (s != null) ShipBook.Changed(s);
                return (true, $"Sold {Crates(n)} of {g.name.ToLowerInvariant()} {from_} for {Food.Money(got)}{(yard > 0 ? $"; {Food.Money(yard)} of it went to the yard" + (debt.owed <= 0 ? $", and {Called(debt)} is all yours now" : "") : "")}.");
            };
            // a crate carried aboard, one taken out of the hold again
            ShipAsk.On["load"] = (who, from, a) =>
            {
                var s = Ship_(a); string key = a.S("key"); if (s == null || !Placed.All.TryGetValue(key ?? "", out var p)) return (false, "It isn't there any more."); string id = p.catalogueId; bool cargo = id.StartsWith("ship:cargo~"); var g = cargo ? Good(id.Substring(11)) : null;
                if (g != null) { if (Room(s) < g.size) return (false, "The hold is full."); Put(s, g.id, 1, 0); }
                else { if (!ShipBook.May(s, who)) return (false, "Only whoever owns her stows things here."); if (p.TryGetComponent<Cooking.Vessel>(out var v) && (v.S.bits.Count > 0 || v.S.water > 0.01f)) return (false, "There is something in it: empty it first."); if (Player.Hands.Inside(p).Count > 0) return (false, "There are things in it: take them out first."); if (Room(s) < 2) return (false, "The hold is full."); s.stowed.Add(id); }
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = false }, true); ShipBook.Changed(s); return (true, g != null ? $"{g.name} is in the hold." : $"The {ShipSmall.NameOf(id)} is stowed in the hold.");
            };
            ShipAsk.On["unload"] = (who, from, a) =>
            {
                var s = Ship_(a); if (s == null || !ShipBook.May(s, who)) return (false, "That isn't yours to take."); string good = a.S("good"), id; if (good != null) { if (Count(s, good) == 0) return (false, "There's none left."); Take(s, good, 1); id = "ship:cargo~" + good; }
                else { int i = a.I("i"); if (i < 0 || i >= s.stowed.Count) return (false, "It isn't there any more."); id = s.stowed[i]; s.stowed.RemoveAt(i); }
                if (a["at"] is JArray at) ShipRooms.PutAboard(s, id, new Vector3((float)at[0], (float)at[1], (float)at[2]), a.F("yaw")); else { var h = ShipHarbor.Near(PlaceOf(s)); if (h == null) { s.stowed.Add(id); return (false, "Only in a harbor."); } ShipSmall.PutOut(id, 1, h.Shop); }
                ShipBook.Changed(s); return (true, good != null ? $"A crate of {Name(good).ToLowerInvariant()}, out of the hold." : $"The {ShipSmall.NameOf(id)} is out of the hold.");
            };
            ShipAsk.On["crew"] = (who, from, a) =>
            {
                var h = ShipHarbor.Of(a.S("harbor")); var s = Ship_(a); int n = a.I("n"); string no = NotHere(s, h, who); if (no != null) return (false, no); if (h.tavern == null) return (false, "There's no tavern here to hire anybody in."); int most = CrewMost(s.plan);
                if (n < 0) { n = Mathf.Min(-n, s.crew); s.crew -= n; ShipBook.Changed(s); return (true, $"{(n == 1 ? "One of your crew stays" : n + " of your crew stay")} ashore, with thanks."); }
                n = Mathf.Min(n, most - s.crew); if (n <= 0) return (false, "She has all the hands she has hammocks for."); float cost = n * HandPrice; if (!Wallet.Spend(who, cost, $"hiring {n} for the crew")) return (false, $"That comes to {Food.Money(cost)}, and that is more than you have."); s.crew += n; ShipBook.Changed(s); return (true, $"{(n == 1 ? "One more hand signs" : n + " hands sign")} on. {Called(s)} has a crew of {s.crew}.");
            };
            ShipAsk.On["plug"] = (who, from, a) =>
            {
                var s = Ship_(a); if (s == null) return (false, "There's no ship here."); string key = a.S("key"); int most = ShipPlan.Get(s.plan)?.Of("dustport").Count() ?? 0; if (most < 3) most = 3; if (s.dust.Count >= most) return (false, "All the sockets have a canister in them already.");
                if (key != null) { if (!Placed.All.TryGetValue(key, out var p) || p.catalogueId != ShipSmall.Dust) return (false, "It isn't there any more."); ShipRooms.TakeAway(key); } else { if (Count(s, "fairy_dust") == 0) return (false, "There's no Fairy Dust aboard. Crook Harbor, the pirate harbor on Nobody's Isle, sells it, and it is in many treasure chests and on some merchant ships."); Take(s, "fairy_dust", 1); }
                s.dust.Add("fairy_dust"); ShipBook.Changed(s); return (true, "The canister clicks into its socket, and the dust begins to swirl.");
            };
            ShipAsk.On["rumor"] = (who, from, a) => (true, Rumor(ShipHarbor.Of(a.S("harbor"))));
        }
        internal static string Key(string a) { try { return Player.Controls.Describe(Player.Controls.Get(a)[0]); } catch (Exception) { return "R"; } }
        static void After() { ShipBook.TellMarket(); ShipBook.SaveSoon(); }
        /// <summary>The crates of it that stand by this harbor's board.</summary>
        public static List<Placed> OnQuay(ShipHarbor h, string good) { string id = "ship:cargo~" + good; return Placed.All.Values.Where(p => p != null && p.catalogueId == id && p.gameObject.activeInHierarchy && !ShipRooms.Aboard(p) && ShipHarbor.Flat(p.transform.position, h.Shop) < 14f).ToList(); }

        // ------------------------------------------------------------------ the hold

        public static int Most(ShipState s) { var p = ShipPlan.Get(s.plan); if (p == null) return 40; float sum = 0; foreach (var c in p.places) if (c.kind == "cargo") sum += c.size > 0 ? c.size : 1; int least = p.id == "galleon" ? 120 : 45; return Mathf.Max(least, Mathf.RoundToInt(sum / 0.6f)); }      // (a crate with the air round it takes 0.6 m³)
        public static int Used(ShipState s) { int n = 0; foreach (var c in s.cargo) n += c.n * (Good(c.id)?.size ?? 1); return n + s.stowed.Count * 2; }
        public static int Room(ShipState s) => Most(s) - Used(s);
        public static int Count(ShipState s, string good) { int n = 0; foreach (var c in s.cargo) if (c.id == good) n += c.n; return n; }
        internal static void Put(ShipState s, string good, int n, float paid) { var c = s.cargo.Find(q => q.id == good); if (c == null) s.cargo.Add(c = new ShipState.Cargo { id = good }); c.paid = (c.paid * c.n + paid * n) / Mathf.Max(1, c.n + n); c.n += n; }
        internal static int Take(ShipState s, string good, int n) { int took = 0; foreach (var c in s.cargo.Where(q => q.id == good).ToList()) { int k = Mathf.Min(n - took, c.n); c.n -= k; took += k; if (c.n <= 0) s.cargo.Remove(c); if (took >= n) break; } return took; }

        // ------------------------------------------------------------------ in words (the keeper, companions, the phone)

        /// <summary>What the keeper has heard: a place that pays well for something made cheaply somewhere. True at this moment, and different every hour or so.</summary>
        public static string Rumor(ShipHarbor here)
        {
            var l = new List<(float gain, ShipHarbor a, ShipHarbor b, Kind g)>(); foreach (var g in Goods) { if (g.Loot) continue; foreach (var a in ShipHarbor.All) { if (!a.makes.Contains(g.id)) continue; float cost = Buys(a, g); foreach (var b in ShipHarbor.All) if (b != a && b.wants.Contains(g.id)) l.Add((Pays(b, g) / cost, a, b, g)); } }
            if (l.Count == 0) return "\"Quiet week. Nobody has told me a thing.\""; l = l.OrderByDescending(q => q.gain).Take(12).ToList(); var r = l[Mathf.Clamp((int)(Hash("rumor" + here?.id, (int)Math.Floor(Day * 3)) * l.Count), 0, l.Count - 1)]; string pays = Food.Money(Pays(r.b, r.g)), what = r.g.name.ToLowerInvariant();
            string[] ways = { $"\"They're paying {pays} a crate for {what} in {r.b.name}. {r.a.name} is where it comes from, if you ask me.\"", $"\"A skipper from {r.b.name} was in here crying for {what}. {pays} a crate, they said.\"", $"\"{r.a.name} has more {what} than it knows what to do with. Now {r.b.name}, there they pay {pays}.\"" }; return ways[(int)(Hash("way", (int)Math.Floor(Day * 3)) * 2.99f)];
        }
        /// <summary>The board, read out.</summary>
        public static string BoardSaid(ShipHarbor h)
        {
            if (h == null) return "There's no harbor here."; string sells = string.Join(", ", Goods.Where(g => Sells(h, g)).OrderBy(g => Buys(h, g) / g.price).Take(9).Select(g => $"{g.name.ToLowerInvariant()} {Food.Money(Buys(h, g))}")), wants = string.Join(", ", h.wants.Select(Good).Where(g => g != null).Select(g => $"{g.name.ToLowerInvariant()} {Food.Money(Pays(h, g))}"));
            return $"{h.name}, a crate each. For sale: {sells}. Wanted most: {wants}.";
        }
    }
}
