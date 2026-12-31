using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>
    /// The merchant ships: a few at a time on the whole sea, going from harbor to harbor with a hold full of what one makes and the next one wants. The host's game sails them
    /// (their own crew and the autopilot do the work); the others see them like any ship. They mind their own business. Fired on by a ship under the black flag they turn
    /// away and fire back, not very well; beaten, they strike their colors and heave to, and whoever comes alongside may help themselves. Then they limp on, and give
    /// that ship a wide berth for some days. They nearly never sink.
    /// </summary>
    public static class Merchants
    {
        public const int Most = 4; public const float Beaten = 0.64f; 
        public sealed class Trip { public Ship ship; public string key, from, to; public float stay, look, order, fire, struckAt, calm, mendAt; public string enemy; public float enemyAt; public bool struck, robbed; public Dictionary<string, double> shy = new Dictionary<string, double>(); public string doing = ""; }
        public static readonly List<Trip> All = new List<Trip>(); static float _next, _born; static int _n; public static bool Off, Testing;
        static readonly string[] Names = { "Marigold", "Honest Penny", "Slow Tide", "Buttercup", "Second Breakfast", "Patience", "Gray Goose", "Lantern Bay", "Kind Regards", "Morning Bread", "Blue Kettle", "Long Way Round", "Fair Copy", "Sunday Best", "Plain Sailing", "Thistledown", "Dry Biscuit", "Even Keel", "Good Measure", "Warm Mittens" };
        static readonly string[] Paints = { "none", "white", "green", "navy", "red" };
        public static Trip Of(Ship s) => s == null ? null : All.Find(t => t.key == s.key);
        public static bool MaySink(string key) { int h = 7; foreach (char c in key ?? "") h = h * 31 + c; return Mathf.Abs(h % 12) == 0; }
        /// <summary>She has given up and lets people come aboard (known in every game).</summary>
        public static bool Struck(Ship s) => s != null && s.Merchant && s.state.look.more.ContainsKey("struck");

        public static void Tick()
        {
            if (Time.time < _next) return; _next = Time.time + 0.5f; if (!Kitchen.Decides) { if (All.Count > 0) All.Clear(); return; }
            All.RemoveAll(t => t.ship == null && Ship.Of(t.key) == null || ShipBook.Of(t.key) == null); foreach (var t in All.ToList()) { t.ship = Ship.Of(t.key); if (t.ship != null) Go(t); }
            if (Off || !Testing && (!Town.Town.Ready || !ShipChart.Ready && !ShipChart.Draw()) || All.Count >= Most || Time.time < _born) return; _born = Time.time + (All.Count < 2 ? 12f : 240f); Begin();
        }

        // ------------------------------------------------------------------ setting out

        static List<ShipHarbor> Ports => ShipHarbor.All;
        /// <summary>A new merchant, out at sea on her way somewhere (null: there's nowhere to go).</summary>
        public static Trip Begin(Vector3? at = null, string plan = null)
        {
            if (Ports.Count < 2) return null; plan = plan ?? (Random.value < 0.22f && ShipPlan.Get("galleon") != null ? "galleon" : "brig"); var from = Ports[Random.Range(0, Ports.Count)]; var to = Next(from.id); if (to == null) return null;
            Vector3 p; if (at.HasValue) p = at.Value; else if (!OnTheWay(from, to, out p)) return null;
            var s = ShipBook.New(plan, "", from.id); if (s == null) return null; s.harbor = null; s.anchored = false; s.x = p.x; s.z = p.z; var d = to.At - p; s.yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; s.crew = plan == "galleon" ? 10 : 6; s.name = Name();
            var k = s.look; k.paint = Paints[_n % Paints.Length]; k.sails = new[] { "cream", "white", "tan", "cream" }[_n % 4]; k.pattern = "plain"; k.flag = "merchant"; k.figurehead = new[] { "otter", "none", "hare", "lantern" }[_n % 4]; k.cannon = "iron"; k.wear = 0.3f; _n++;
            Arm(s); Fill(s, from, to); ShipBook.Remake(s); var t = new Trip { key = s.key, ship = Ship.Of(s.key), from = from.id, to = to.id }; All.Add(t); Debug.Log($"[Merchants] {s.name}, a {plan}, from {from.name} to {to.name} with {ShipTrade.Used(s)} crates"); return t;
        }
        static string Name() { for (int i = 0; i < 40; i++) { string n = Names[Random.Range(0, Names.Length)]; if (Ship.All.All(s => s.state.name != n)) return n; } return "Marigold"; }
        /// <summary>A trader carries fewer guns: two or three a side, the other ports are only painted on.</summary>
        static void Arm(ShipState s) { var p = ShipPlan.Get(s.plan); int keep = s.plan == "galleon" ? 5 : 3; foreach (var side in p.cannons.GroupBy(c => c.side)) { var l = side.OrderBy(c => Mathf.Abs(c.at[2])).ToList(); for (int i = 0; i < l.Count; i++) if (i >= keep) s.look.guns[l[i].id] = ""; } }
        static ShipHarbor Next(string from) { var l = Ports.Where(h => h.id != from).ToList(); return l.Count == 0 ? null : l[Random.Range(0, l.Count)]; }
        static bool OnTheWay(ShipHarbor a, ShipHarbor b, out Vector3 p)
        {
            for (int i = 0; i < 30; i++) { p = Vector3.Lerp(a.At, b.At, Random.Range(0.15f, 0.8f)) + Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward * Random.Range(0, 700f); p.y = 0; if (ShipChart.Ready) p = ShipChart.Out(p); var q = p; if (ShipChart.Least(p.x, p.z) > 9f && ShipHarbor.Near(p, 150) == null && Ship.All.All(s => (s.transform.position - q).sqrMagnitude > 250f * 250f) && Clear(p)) return true; } p = default; return false;
        }
        static bool Clear(Vector3 p) { var me = Media.Radio.LocalPlayer(); return me == null || (me.transform.position - p).sqrMagnitude > 500f * 500f; }      // (never out of nothing before somebody's eyes)
        /// <summary>What she carries: what the harbor she comes from makes, for the one she goes to; a money chest; now and then something better.</summary>
        static void Fill(ShipState s, ShipHarbor from, ShipHarbor to)
        {
            s.cargo.Clear(); int room = Mathf.RoundToInt(ShipTrade.Most(s) * Random.Range(0.3f, 0.55f)); var l = from.makes.Where(m => ShipTrade.Good(m) != null).OrderBy(m => to.wants.Contains(m) ? 0 : 1).ThenBy(_ => Random.value).Take(4).ToList(); if (l.Count == 0) l = ShipTrade.Goods.Where(g => !g.Loot).OrderBy(_ => Random.value).Take(3).Select(g => g.id).ToList();
            for (int i = 0; i < l.Count; i++) { int n = Mathf.Max(2, Mathf.RoundToInt(room * (i == 0 ? 0.45f : 0.55f / Mathf.Max(1, l.Count - 1)) / ShipTrade.Good(l[i]).size)); ShipTrade.Put(s, l[i], n, 0); }
            void Rare(string id, float p, int most) { if (ShipTrade.Good(id) != null && Random.value < p) ShipTrade.Put(s, id, Random.Range(1, most + 1), 0); } Rare("silk", 0.25f, 3); Rare("silver_plate", 0.18f, 2); Rare("jewelry", 0.10f, 1); Rare("fairy_dust", 0.33f, 1);
            var m2 = s.look.more; m2["purse"] = (Random.Range(18, 75) * (s.plan == "galleon" ? 2 : 1)).ToString(); if (Random.value < 0.22f) m2["map"] = "1"; else m2.Remove("map"); m2.Remove("struck");
        }

        // ------------------------------------------------------------------ on her way

        static void Say(Trip t, string what, string arg) { t.ship.Do(what, arg); }
        static void Go(Trip t)
        {
            var s = t.ship; var st = s.state; if (s.Sinking) return; if (t.struck) { Lying(t); return; }
            var foe = t.enemy != null && Time.time - t.enemyAt < 150 ? Ship.Of(t.enemy) : null; if (foe != null && (foe.transform.position - s.transform.position).sqrMagnitude > 1100f * 1100f) foe = null; if (foe == null && t.enemy != null) { t.enemy = null; t.to = t.to ?? Next(t.from)?.id; t.order = 0; t.doing = ""; }
            if (foe != null) { Fights(t, foe); return; }
            // a ship she has met before and would rather not again
            Ship bad = null; foreach (var k in t.shy) if (Craft.Now < k.Value && Ship.Of(k.Key) is Ship q && (q.transform.position - s.transform.position).sqrMagnitude < 800f * 800f && !ShipFights.InHarbor(q)) bad = q;
            if (bad != null) { if (Time.time > t.order) { t.order = Time.time + 20; t.doing = "away"; Away(t, bad); } return; }
            if (t.doing == "away") { t.doing = ""; t.order = 0; }
            var to = ShipHarbor.Of(t.to); if (to == null) { t.to = Next(t.from)?.id; return; }
            if (!string.IsNullOrEmpty(st.harbor))
            {
                // in port: unload, load, mend, and out again after a while
                if (t.stay <= 0) { t.stay = Time.time + (Testing ? 3f : Random.Range(200f, 420f)); t.from = st.harbor; var next = Next(t.from); t.to = next?.id; s.Mend(); if (next != null) Fill(st, ShipHarbor.Of(t.from), next); t.robbed = false; ShipBook.Changed(st); return; }
                if (Time.time < t.stay) return; t.stay = 0; t.order = 0; t.doing = "";
            }
            if (Time.time > t.order) { t.order = Time.time + (t.doing == "sail" ? 90 : 5); if (t.doing != "sail" || s.Speed < 0.3f) { t.doing = "sail"; if (st.anchored) Say(t, "anchor", "up"); Say(t, "sails", "full"); Say(t, "harbor", t.to); } }
            if (!st.sunk && string.IsNullOrEmpty(st.harbor) && ShipHarbor.Flat(s.transform.position, to.At) < to.Round && s.Speed < 0.4f) { t.calm += 0.5f; if (t.calm > 40) { t.calm = 0; var b = to.Free(s.plan.length, s.key); st.harbor = to.id; st.x = b.at.x; st.z = b.at.z; st.yaw = b.yaw; st.anchored = true; ShipBook.Changed(st); } } else t.calm = 0;      // (she lies there and nobody ties her up: she is in)
        }
        static void Away(Trip t, Ship from)
        {
            var d = t.ship.transform.position - from.transform.position; float h = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, best = h, score = -1e9f; var p = t.ship.transform.position; for (int k = -4; k <= 4; k++) { float y = h + k * 22; var w = Quaternion.Euler(0, y, 0) * Vector3.forward; float sc = -Mathf.Abs(k) * 0.4f + Vector3.Dot(w, ShipFights.Wind(p).normalized) * 0.8f; for (int j = 1; j < 4; j++) if (ShipChart.Least(p.x + w.x * j * 130, p.z + w.z * j * 130) < 8) sc -= 5f / j; if (sc > score) { score = sc; best = y; } }
            Say(t, "heading", Mathf.RoundToInt(Mathf.Repeat(best, 360)).ToString()); Say(t, "sails", "full");
        }

        // ------------------------------------------------------------------ under fire

        /// <summary>A shot of theirs has struck her.</summary>
        public static void Attacked(Ship at, Ship by)
        {
            var t = Of(at); if (t == null) return; if (t.enemy != by.key) { t.order = 0; t.fire = Time.time + 6; if (!t.struck) by.SayAboard($"{ShipFights.Cap(ShipFights.NameOf(at))} beats to quarters and turns away."); } t.enemy = by.key; t.enemyAt = Time.time; t.shy[by.key] = Craft.Now + 3 * 3600;      // (three days of the game's)
        }
        static void Fights(Trip t, Ship foe)
        {
            var s = t.ship; var st = s.state; if (st.holes.Count > 0) { s.HandsPatch = Mathf.Min(2, st.crew); s.HandsPump = st.water > 0.05f ? 2 : 0; }
            if (s.Soundness < Beaten || st.hull < 0.5f || st.water > 0.5f || st.fallen.Count > 0) { Strike(t, foe); return; }
            if (Time.time > t.order) { t.order = Time.time + 16; t.doing = "flees"; Away(t, foe); }
            if (Time.time < t.fire || s.Firing) return; foreach (var side in new[] { "port", "starboard", "stern" }) if (ShipFights.Target(s, side, 330) == foe) { if (s.Broadside(side, foe, 2.4f, out _) > 0) { t.fire = Time.time + 17; return; } }
        }
        static void Strike(Trip t, Ship foe)
        {
            t.struck = true; t.struckAt = Time.time; t.enemy = null; var s = t.ship; s.state.look.more["struck"] = "1"; ShipBook.Changed(s.state); Say(t, "stop", "autopilot"); Say(t, "sails", "furled"); s.HandsPump = 2; s.HandsPatch = 2; if (foe != null) foe.SayAboard($"{ShipFights.Cap(ShipFights.NameOf(s))} strikes her colors! Come slowly alongside and say \"grapple\" (or use the hooks at the rail).");
        }
        /// <summary>Beaten, sails in: she waits, while she is being robbed or for a good while; then she limps on.</summary>
        static void Lying(Trip t)
        {
            var s = t.ship; if (s.Grappled != null) t.robbed = true; if (s.Aboard().Any()) { t.calm = Time.time; return; }      // (not with somebody of the other ship still aboard her)
            if (s.Grappled != null) { t.calm = Time.time; if (Time.time - t.struckAt < 1500) return; ShipLoot.CastOff(s, "the merchant has waited long enough"); }
            if (Time.time - t.struckAt < (t.robbed ? 0 : 420) || Time.time - t.calm < 45) return;
            Debug.Log($"[Merchants] {t.key} mends herself and sails on"); t.struck = false; t.enemy = null; t.doing = ""; t.order = Time.time + 8; var st = s.state; st.look.more.Remove("struck"); foreach (var h in st.holes.ToList()) s.Patch(h); st.water = Mathf.Min(st.water, 0.05f); st.hull = Mathf.Max(st.hull, 0.6f); s.HandsPatch = s.HandsPump = 0;
            // (a jury rig: enough sail to get home by)
            st.fallen.Clear(); foreach (var k in st.torn.Keys.ToList()) st.torn[k] = Mathf.Min(st.torn[k], 0.45f); s.TellHarm(); ShipBook.Changed(st); Say(t, "sails", "full");
        }
        /// <summary>She is gone, down to the bottom: another one will come along some time.</summary>
        public static void Lost(Ship s) { All.RemoveAll(t => t.key == s.key); _born = Time.time + 300; ShipBook.Remove(s.state); }
    }
}
