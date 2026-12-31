using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Animals;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Love;
using Together.Net;
using Together.Player;
using Together.Ships;
using Together.Town;
using Together.UI;
using Together.World;
using UnityEngine;

namespace Together
{
    /// <summary>
    /// The console and the wide world: every place there is outside the first island, where somebody is in words, and the commands for what came with
    /// them (ships, wind and weather, the Makers, the railway, treasure), and for pets, the street's people, closeness and homes. The places are read from the
    /// world's own lists (BigLand, Finds, ShipHarbor, Rail, the sky town and the sea town), so what is added to those is known here by itself.
    /// </summary>
    public static partial class Console
    {
        // ------------------------------------------------------------------ places

        /// <summary>A name as it is compared: small letters, no "the", _ for a space.</summary>
        static string Plain(string s) { s = (s ?? "").Trim().ToLowerInvariant().Replace('_', ' ').Replace('’', '\''); return s.StartsWith("the ") ? s.Substring(4) : s; }

        /// <summary>The nearest dry, open, fairly level ground to a spot (from: at least so far from it): no water, no house, no track.</summary>
        static Vector3 Dry(Vector3 p, float from = 0f)
        {
            if (!BigLand.There) return new Vector3(p.x, GroundAt(p.x, p.z, p.y) + 0.15f, p.z);
            var town = Together.Town.Town.One; var plan = town != null ? town.Plan : null; Vector3? fair = null;
            for (float r = from; r < 1200f; r += r < 40f ? 2f : r < 200f ? 8f : 25f)
            {
                int n = r < 0.5f ? 1 : Mathf.Clamp((int)(r * 0.8f), 8, 32);
                for (int k = 0; k < n; k++)
                {
                    float a = k * 2f * Mathf.PI / n, x = p.x + Mathf.Sin(a) * r, z = p.z + Mathf.Cos(a) * r, y = Rail.GroundAt(x, z);
                    if (y < TownPlan.Sea + 0.45f || BigLand.LakeAt(x, z) != null || BigLand.RiverAt(x, z, out _, out _, out _) || Rail.Near(x, z, 7f) || Shrines.On(x, z, 1f)) continue;
                    if (BigLand.HotLakes.Any(h => new Vector2(h.at.x - x, h.at.z - z).magnitude < h.r + 3f) || plan != null && plan.At(new Vector2(-x, -z), 1f) != null) continue;
                    var at = new Vector3(x, y + 0.15f, z);
                    if (Mathf.Abs(Rail.GroundAt(x + 1f, z) - y) < 0.6f && Mathf.Abs(Rail.GroundAt(x, z + 1f) - y) < 0.6f) return at;
                    if (fair == null) fair = at;
                }
            }
            return fair ?? new Vector3(p.x, Mathf.Max(Rail.GroundAt(p.x, p.z), TownPlan.Sea) + 0.15f, p.z);
        }

        static List<(string name, Vector3 at)> _small;
        /// <summary>The small islands of the ferries' sea (the land's own file has their names).</summary>
        static List<(string name, Vector3 at)> SmallIsles
        {
            get
            {
                if (_small != null) return _small; _small = new List<(string, Vector3)>(); var t = Resources.Load<TextAsset>("World/places"); if (t == null) return _small;
                try { foreach (var i in JObject.Parse(t.text)["isles"] as JArray ?? new JArray()) _small.Add(((string)i["name"], new Vector3((float)i["x"], 0, (float)i["z"]))); } catch (Exception e) { Debug.LogWarning("[Console] the small islands: " + e.Message); }
                Resources.UnloadAsset(t); return _small;
            }
        }

        static string KindSaid(Finds.Kind k) => k switch { Finds.Kind.Country => "country", Finds.Kind.Top => "mountain top", Finds.Kind.Water => "lake or river", Finds.Kind.Seat => "Maker's Seat", Finds.Kind.Shrine => "shrine", Finds.Kind.Stone => "border stone", Finds.Kind.Tower => "watchtower", Finds.Kind.Station => "underground station", _ => "town" };

        /// <summary>Every place with a name beyond the first island, each once: the isles, the towns, the harbors, the stations, the countries and what there is in them, the ships.</summary>
        static List<(string name, string kind, Func<Vector3> at, Vector3 near)> FarPlaces()
        {
            var l = new List<(string name, string kind, Func<Vector3> at, Vector3 near)>(); var had = new HashSet<string>();
            void Put(string name, string kind, Vector3 near, Func<Vector3> at) { if (!string.IsNullOrWhiteSpace(name) && had.Add(Plain(name))) l.Add((name, kind, at, near)); }
            if (BigLand.There)
            {
                foreach (var s in BigLand.Isles) { var i = s; var h = ShipHarbor.All.Find(q => q.isle == i.id); var c = h != null ? h.Shop : new Vector3(i.land.center.x, 0, i.land.center.y); Put(i.name, "isle", c, () => Dry(c)); }
                if (SkyTown.There) Put(SkyTown.Name, "town", SkyTown.Middle, () => SkyTown.LandingAt != Vector3.zero ? SkyTown.LandingAt + Vector3.up * 0.3f : SkyTown.Middle);
                if (SeaTown.There) Put(SeaTown.Name, "town", SeaTown.Market, () => SeaTown.Market + Vector3.up * 0.5f);
                foreach (var t in BigLand.Towns) { var q = t; Put(q.name, TownLays.All.Any(y => y.name == q.name) ? "town" : "town that isn't built yet", q.at, () => Dry(q.at)); }
                foreach (var h in ShipHarbor.All) { var q = h; Put(q.name, "harbor", q.Shop, () => Dry(q.Shop)); }
                foreach (var y in Rail.Loops) foreach (var s in y.stops) { var c = RailStations.StreetOf(s.name); Put(s.name + " railway station", "railway station", c, () => Dry(c)); Put(s.name, "railway station", c, () => Dry(c)); }
                foreach (var p in Finds.All)
                {
                    var q = p; Func<Vector3> at = () => Dry(q.at);
                    if (q.kind == Finds.Kind.Station) at = () => q.at + Vector3.up * 0.1f;
                    else if (q.kind == Finds.Kind.Seat) { var s = Shrines.All.Find(x => x.seat && x.name == q.name); at = () => DeepDoor.Holds(q.at) ? DeepDoor.Called(q.name, q.at) + Vector3.up * 0.1f : Dry(s != null ? s.Foot : q.at, 2f); }
                    else if (q.kind == Finds.Kind.Shrine || q.kind == Finds.Kind.Stone || q.kind == Finds.Kind.Tower) at = () => Dry(q.at, 3f);
                    Put(q.name, KindSaid(q.kind), q.at, at);
                }
                foreach (var f in BigLand.Ferries) foreach (var s in f.stops) { var c = new Vector3(s.x, 0, s.z); Put(s.name, "ferry stop", c, () => Dry(c)); }
                foreach (var (name, c) in SmallIsles) Put(name, "small island", c, () => Dry(c));
            }
            foreach (var s in Ship.All) { var q = s; if (q != null && q.state != null && !string.IsNullOrEmpty(q.state.name)) Put(q.state.name, "ship", q.transform.position, () => q.ToWorld(DeckSpot(q))); }
            return l;
        }

        /// <summary>The same list for whoever lives here (companions): without the ships, towns that aren't built, and what nobody has found yet.</summary>
        public static List<(string name, string kind, Func<Vector3> at, Vector3 near)> KnownPlaces()
        {
            var open = new HashSet<string> { "isle", "harbor", "railway station", "ferry stop", "small island", "town" }; var found = new HashSet<string>(Finds.Found.Select(f => f.name));
            return FarPlaces().Where(p => found.Contains(p.name) || open.Contains(p.kind) && p.name != SkyTown.Name && p.name != SeaTown.Name).ToList();
        }

        /// <summary>The ship whose deck, cabins or hold a spot is in (null: none).</summary>
        static Ship ShipAt(Vector3 p)
        {
            foreach (var s in Ship.All) { if (s == null || s.plan == null) continue; var l = s.ToLocal(p); if (Mathf.Abs(l.x) < s.plan.beam / 2 + 0.5f && Mathf.Abs(l.z) < s.plan.length / 2 + 1f && l.y > -s.plan.draft - 1f && l.y < 45f) return s; }
            return null;
        }
        /// <summary>Where somebody is put aboard her: a step behind the wheel (in her own space).</summary>
        static Vector3 DeckSpot(Ship s) { var h = s.plan.Of("helm").FirstOrDefault(); return h != null ? h.At + new Vector3(0, 0.1f, -1.1f) : new Vector3(0, 3f, 0); }
        static string ShipName(ShipState s) => string.IsNullOrEmpty(s.name) ? (string.IsNullOrEmpty(s.owner) ? "a merchant ship" : $"{s.owner}'s {KindOf(s)}") : s.name;
        static string KindOf(ShipState s) => (Shipyard.Of(s.plan)?.name ?? "ship").ToLowerInvariant();

        /// <summary>Where a spot is, in words, anywhere in the world: the room, the ship, the town, the country, the sea; and the named place nearest to it.</summary>
        public static string Whereabouts(Vector3 p, bool nearest = false)
        {
            string s = Here(p); if (!nearest) return s; string best = null; float bd = 1e18f; var said = Plain(s);
            void Try(string name, Vector3 at) { float d = new Vector2(at.x - p.x, at.z - p.z).sqrMagnitude; if (d < bd && !string.IsNullOrEmpty(name) && !said.Contains(Plain(name))) { bd = d; best = name; } }
            var town = Together.Town.Town.One; if (town != null && town.Plan != null) foreach (var q in town.Plan.places) Try(q.name, new Vector3(-q.at.x, 0, -q.at.y));
            foreach (var q in FarPlaces()) if (q.kind != "ship" && q.kind != "country") Try(q.name, q.near);
            return best == null ? s : $"{s}, {Units.Distance(Mathf.Sqrt(bd))} from {best}";
        }
        static string Here(Vector3 p)
        {
            var ship = ShipAt(p); if (ship != null) return $"aboard {ShipName(ship.state)}, {(ship.Flying ? $"{Units.Length(ship.High)} up in the air, " : "")}{ShipHarbor.Said(p)}";
            var room = HousePlan.At(p); if (room != null) return room.FullName;
            if (!BigLand.There) return "Outside";
            if (SkyTown.Holds(p)) return "in " + SkyTown.Name + ", the town in the clouds"; if (SeaTown.Holds(p)) return "in " + SeaTown.Name + ", the town under the sea";
            if (Deep.There) { var st = Deep.StationAt(p); if (st != null) return "in the underground, at " + st.name; if (Deep.TunnelAt(p, out _, out _)) return "in an underground tunnel"; }
            float ground = Rail.GroundAt(p.x, p.z), foot = Mathf.Max(ground, TownPlan.Sea); string up = p.y > foot + 30f ? $"{Units.Length(p.y - foot)} up in the air, over " : "";
            if (BigLand.Own(p.x, p.z) > 0.3f && ground > TownPlan.Sea - 0.5f) return (up.Length > 0 ? up : "Outside, ") + Waypoints.Where(p);
            var t = BigLand.TownAt(p.x, p.z); string isle = BigLand.IsleNameAt(p.x, p.z);
            if (ground < TownPlan.Sea - 0.3f && t == null) return up + (isle != null ? $"the water by {isle}" : ShipHarbor.Said(p));
            string land = isle; if (land == null) { var flat = new Vector3(p.x, foot, p.z); land = Finds.At(flat).FirstOrDefault(q => q.kind == Finds.Kind.Country)?.name; }
            if (land == null && t == null) return up + "the open country"; string on = t == null ? "" : isle != null ? " on " : " in "; if (up.Length > 0) return up + (t != null ? t.name + on + land : land); return "Outside, in " + (t != null ? t.name + (land != null ? "," + on + land : "") : land);
        }

        /// <summary>Somebody's own game: put aboard a ship.</summary>
        static void BoardHere(JObject h)
        {
            var me = MyBody; var ship = Ship.Of((string)h["k"]); if (me == null || ship == null) return; var at = DeckSpot(ship);
            me.ConsoleWarp(ship.ToWorld(at)); me.LandAboard(ship, at); if (h["say"] != null && !NetGame.Headless) Toasts.Say("star", (string)h["say"], "console");
        }

        // ------------------------------------------------------------------ after being put somewhere far off: held there until there is something to stand on

        static Vector3? _hold; static float _holdTill; static int _holdFrames;
        static void HoldAt(Vector3 at) { Ground.FirmNow(at); _hold = at; _holdTill = Time.unscaledTime + 12f; _holdFrames = 0; }
        static void HoldStep()
        {
            if (!_hold.HasValue) return; var me = MyBody; var at = _hold.Value; if (me == null || me.Aboard != null || me.Seated || me.ConsoleNoclip || Time.unscaledTime > _holdTill || (me.transform.position - at).sqrMagnitude > 20f * 20f) { _hold = null; return; }
            if (SeaTown.Holds(at)) { if (SeaTown.Up) _hold = null; else me.Warp(at); return; }
            bool sky = SkyTown.Holds(at); _holdFrames++; float deep = sky ? 40f : 4f;
            if ((!sky || SkyTown.Up) && _holdFrames > 2)
            {
                foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.2f, Vector3.down, deep, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance)) { if (h.collider.transform.IsChildOf(me.transform)) continue; me.Warp(h.point + Vector3.up * 0.05f); _hold = null; return; }
            }
            if (!sky && _holdFrames > 2 && at.y > Rail.GroundAt(at.x, at.z) + 6f && HousePlan.At(at) == null) { _hold = null; return; }      // (put down in the air, beside somebody who flies: nothing will come to stand on)
            if ((me.transform.position - at).sqrMagnitude > 0.04f) me.Warp(at);
        }

        // ------------------------------------------------------------------ things

        /// <summary>The things of the ships and the treasure, as the build menu has them (their ids begin with "ship:"; that needn't be typed).</summary>
        static List<(string id, string name, string cat)> _shipItems; static float _shipItemsAt = -99f;
        static List<(string id, string name, string cat)> ShipItems
        {
            get
            {
                if (_shipItems != null && Time.unscaledTime - _shipItemsAt < 20f) return _shipItems; _shipItemsAt = Time.unscaledTime;
                return _shipItems = BuildMode.ShipThings().Select(q => (q.id, q.name.Split(':')[0], q.id.StartsWith(ShipSmall.Cargo) ? "cargo" : "ship")).ToList();
            }
        }
        static string Short(string id) => id.StartsWith("ship:") ? id.Substring(5) : id;

        /// <summary>A thing put aboard a ship where somebody stands on her deck. False: they aren't on one.</summary>
        static bool Stow(byte who, string id, Vector3 spot, float yaw)
        {
            var body = BodyOf(who); var ship = body != null ? ShipAt(body.position) : null; if (ship == null || ship.Merchant) return false; ShipRooms.PutAboard(ship.state, id, ship.ToLocal(spot), yaw - ship.Yaw); return true;
        }

        // ------------------------------------------------------------------ ships

        static readonly string[] ShipVerbs = { "bring", "harbor", "mend", "dust", "crew", "cargo", "spares", "paid", "name", "order", "remove" };

        static List<ShipState> ShipsInOrder => ShipBook.All.OrderBy(s => string.IsNullOrEmpty(s.owner) ? 1 : 0).ToList();
        static ShipState ShipNamed(string word, out string why)
        {
            why = null; var all = ShipsInOrder; string w = Plain(word); if (w.StartsWith("#")) w = w.Substring(1);
            if (int.TryParse(w, out int n)) { if (n >= 1 && n <= all.Count) return all[n - 1]; why = $"There is no ship number {n}. ships lists them."; return null; }
            var f = all.Where(s => Plain(ShipName(s)) == w).ToList(); if (f.Count == 0) f = all.Where(s => Plain(ShipName(s)).StartsWith(w) || w.Length > 2 && Plain(ShipName(s)).Contains(w)).ToList();
            if (f.Count == 1) return f[0]; why = f.Count == 0 ? $"There is no ship called '{word}'. ships lists them." : $"'{word}' could be: {List(f.Select(ShipName))}. Their numbers (in ships) tell them apart."; return null;
        }
        static ShipState ShipMine(byte by) { var b = BodyOf(by); var at = b != null ? ShipAt(b.position) : null; return at != null ? at.state : ShipBook.Mine(NameOf(by)).FirstOrDefault(); }
        static bool Crowded(ShipState s) { var ship = Ship.Of(s.key); return ship != null && People().Any(p => { var b = BodyOf(p.id); return b != null && ShipAt(b.position) == ship; }); }

        static void ShipDo(Call c)
        {
            ShipState s; int i = 0; string first = (c.Arg(0) ?? "").ToLowerInvariant();
            if (ShipVerbs.Contains(first)) { s = ShipMine(c.by); if (s == null) { c.Fail("Which ship? You have none, and stand on none. ships lists them; shipgive gives one."); return; } }
            else { s = ShipNamed(c.Arg(0), out string why); if (s == null) { c.Fail(why); return; } i = 1; }
            string verb = (c.Arg(i) ?? "").ToLowerInvariant(), rest = c.Rest(i + 1), called = ShipName(s); var ship = Ship.Of(s.key);
            if (verb == "") { c.Say(ShipSaid(s)); return; }
            switch (verb)
            {
                case "bring":
                {
                    var b = BodyOf(c.by); if (b == null) return; if (Crowded(s)) { c.Fail($"There is somebody aboard {called}. She can't be moved under their feet."); return; }
                    if (!ShipChart.Ready) { c.Fail("The sea's chart isn't drawn yet. Again in a moment."); return; }
                    var p = ShipChart.Out(b.position + b.forward * 30f); float need = (ShipPlan.Get(s.plan)?.draft ?? 4f) + 1f; if (ShipChart.Least(p.x, p.z) < need) { c.Fail($"There is no water deep enough for {called} near here."); return; }
                    ShipState near = ShipBook.All.FirstOrDefault(q => q != s && !q.sunk && ShipHarbor.Flat(ShipTrade.PlaceOf(q), p) < 45f); if (near != null) { c.Fail($"{ShipName(near)} lies there already."); return; }
                    if (s.sunk) Ship.MendState(s); s.harbor = null; s.anchored = true; s.x = p.x; s.z = p.z; s.yaw = b.eulerAngles.y; ShipBook.Remake(s); c.Say($"{called} lies at anchor {Units.Distance(ShipHarbor.Flat(p, b.position))} from you. tp {Tidy(called)} puts you aboard."); return;
                }
                case "harbor": case "harbour": case "dock":
                {
                    var b = BodyOf(c.by); var h = rest.Length > 0 ? HarborNamed(rest) : ShipHarbor.Nearest(b != null ? b.position : ShipTrade.PlaceOf(s), q => q.Takes(s.plan)); if (h == null) { c.Fail($"There is no harbor called '{rest}'. harbors lists them."); return; }
                    if (!h.Takes(s.plan)) { c.Fail($"The water at {h.name} is too shallow for her."); return; } if (Crowded(s)) { c.Fail($"There is somebody aboard {called}. She can't be moved under their feet."); return; } if (s.sunk) Ship.MendState(s); s.harbor = h.id; ShipBook.Home(s, false); c.Say($"{called} lies at {h.name}."); return;
                }
                case "mend": if (ship != null) ship.Mend(); else Ship.MendState(s); ShipBook.Changed(s); c.Say($"{called} is whole and dry."); return;
                case "dust": case "fuel":
                {
                    int most = Mathf.Max(3, ShipPlan.Get(s.plan)?.Of("dustport").Count() ?? 0), n = c.Int(i + 1, out int k) ? Mathf.Clamp(k, 0, most) : most; s.dust.Clear(); for (int q = 0; q < n; q++) s.dust.Add("fairy_dust"); s.dustLeft = n > 0 ? Ship.DustEach : 0; ShipBook.Changed(s);
                    c.Say(n == 0 ? $"No Fairy Dust in {called}." : $"{n} full {(n == 1 ? "canister" : "canisters")} of Fairy Dust in {called}: {n * Ship.DustEach / 60f:0} minutes in the air."); return;
                }
                case "crew": { int most = ShipTrade.CrewMost(s.plan); s.crew = c.Int(i + 1, out int k) ? Mathf.Clamp(k, 0, most) : most; ShipBook.Changed(s); c.Say($"{called} has a crew of {s.crew} (she has room for {most})."); return; }
                case "spares": { int n = c.Int(i + 1, out int k) ? Mathf.Clamp(k, 0, 60) : 20; foreach (var q in Shipyard.Spares) s.spares[q.id] = n; ShipBook.Changed(s); c.Say($"{n} each aboard: {List(Shipyard.Spares.Select(q => q.name.ToLowerInvariant()))}."); return; }
                case "paid": s.owed = 0; ShipBook.Changed(s); c.Say($"Nothing is owed on {called}."); return;
                case "name": { string n = new string(rest.Replace("\"", "").Where(ch => !char.IsControl(ch) && ch != '<' && ch != '>').ToArray()).Trim(); if (n.Length == 0) { c.Fail("What is she to be called?"); return; } s.name = n.Length > 24 ? n.Substring(0, 24).Trim() : n; ShipBook.Changed(s); c.Say($"She is called {s.name}."); return; }
                case "cargo":
                {
                    if (rest.Length == 0) { c.Say(s.cargo.Count == 0 ? $"Nothing in the hold of {called}." : $"In the hold of {called}: {List(s.cargo.Select(q => $"{q.n} {ShipTrade.Name(q.id).ToLowerInvariant()}"))}. {ShipTrade.Used(s)} of {ShipTrade.Most(s)} crates."); return; }
                    if (rest.ToLowerInvariant() == "none") { s.cargo.Clear(); ShipBook.Changed(s); c.Say("The hold is empty."); return; }
                    int n = 10; int last = c.Count - 1; string word = rest; if (last > i + 1 && c.Int(last, out int k)) { n = Mathf.Clamp(k, 1, 500); word = string.Join(" ", c.args, i + 1, last - i - 1); }
                    string w = Plain(word); var g = ShipTrade.Goods.FirstOrDefault(q => q.id == w.Replace(' ', '_') || Plain(q.name) == w) ?? ShipTrade.Goods.FirstOrDefault(q => Plain(q.name).Contains(w)); if (g == null) { c.Fail("Which? " + List(ShipTrade.Goods.Select(q => q.id), 60) + "."); return; }
                    n = Mathf.Min(n, ShipTrade.Room(s) / Mathf.Max(1, g.size)); if (n <= 0) { c.Fail("The hold is full."); return; } ShipTrade.Put(s, g.id, n, 0); ShipBook.Changed(s); c.Say($"{n} {g.name.ToLowerInvariant()} in the hold of {called}."); return;
                }
                case "order": { if (ship == null) { c.Fail("She isn't out there."); return; } if (rest.Length == 0) { c.Fail("sails full|half|furled, anchor up|down, heading north, harbor Fernmouth, waypoint, stop, tie up, cast off, gate open|shut, plank out|in, bell"); return; } string said = ship.Order(rest); c.Say(string.IsNullOrEmpty(said) ? "Aye." : said); return; }
                case "remove":
                    if (c.by != Me) { c.Fail("Only the host themselves can do that."); return; }
                    if ((c.Arg(i + 1) ?? "").ToLowerInvariant() != "confirm") { c.Say($"That takes {called} ({KindOf(s)}, {(string.IsNullOrEmpty(s.owner) ? "a merchant's" : s.owner + "'s")}) out of the world with everything aboard, and it can't be undone. To do it: ship {Tidy(called)} remove confirm"); return; }
                    if (Crowded(s)) { c.Fail("There is somebody aboard."); return; } ShipBook.Remove(s); c.Say($"{called} is gone."); return;
            }
            c.Fail("What with her? " + string.Join(", ", ShipVerbs) + ".");
        }
        static ShipHarbor HarborNamed(string word) { string w = Plain(word.Replace("\"", "")); return ShipHarbor.All.Find(h => h.id == w || Plain(h.name) == w) ?? ShipHarbor.All.Find(h => Plain(h.name).StartsWith(w)) ?? ShipHarbor.All.Find(h => Plain(ShipTreasure.IsleName(h.isle ?? h.id)) == w); }
        static string ShipSaid(ShipState s)
        {
            var ship = Ship.Of(s.key); var l = new List<string>(); if (s.sunk) l.Add("sunk"); else l.Add(ShipHarbor.Said(ShipTrade.PlaceOf(s)) + (ship != null && ship.Flying ? ", flying" : s.harbor != null ? ", tied up" : s.anchored ? ", at anchor" : ", under way"));
            if (s.holes.Count > 0) l.Add($"{s.holes.Count} {(s.holes.Count == 1 ? "hole" : "holes")}"); if (s.water > 0.02f) l.Add($"{s.water * 100:0}% full of water"); l.Add($"crew {s.crew} of {ShipTrade.CrewMost(s.plan)}"); l.Add($"cargo {ShipTrade.Used(s)} of {ShipTrade.Most(s)}"); if (s.dust.Count > 0) l.Add($"{s.dust.Count} Fairy Dust{(ship != null ? $" ({ship.DustLeft / 60f:0.0} minutes)" : "")}"); if (s.owed > 0) l.Add($"{Food.Money(s.owed)} owed");
            return $"{ShipName(s)}: {KindOf(s)}{(string.IsNullOrEmpty(s.owner) ? ", a merchant's" : ", " + s.owner + "'s")}. {string.Join(", ", l)}.";
        }

        // ------------------------------------------------------------------ wind, weather and whose day it is, the same for everyone

        static string _dayHeld = "auto";
        static string WindSet { get { if (!ShipWind.Fixed.HasValue) return "auto"; var v = ShipWind.Fixed.Value; return $"{Num(Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 360f))} {Num(v.magnitude)}"; } }
        static readonly string[] Points = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };
        static float? Way(string s) { s = (s ?? "").ToLowerInvariant().Replace("-", ""); int k = Array.IndexOf(Points, s); if (k >= 0) return k * 45f; return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) && !float.IsInfinity(f) ? Mathf.Repeat(f, 360f) : (float?)null; }
        static void WindPut(string v)
        {
            var p = (v ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (p.Length == 0 || p[0] == "auto") { ShipWind.Fixed = null; return; } var a = Way(p[0]); if (a == null) throw new ArgumentException("a point of the compass (or degrees) and a speed, or auto");
            float s = 9f; if (p.Length > 1 && (!float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s) || float.IsNaN(s))) throw new ArgumentException("a speed in meters a second is wanted"); ShipWind.Fixed = Quaternion.Euler(0, a.Value, 0) * Vector3.forward * Mathf.Clamp(s, 0f, 20f);
        }
        static void DayPut(string v) { if ((v ?? "auto") == "auto") { _dayHeld = "auto"; Makers.TestDay = -1; return; } var m = MakerNamed(v); if (m == null) throw new ArgumentException("a Maker, or auto"); _dayHeld = m.id; Makers.TestDay = m.index; }
        static Makers.Maker MakerNamed(string s) { string w = Plain(s); return Makers.All.FirstOrDefault(m => m.id == w || Plain(m.name) == w || m.day.ToLowerInvariant() == w) ?? (w.Length > 2 ? Makers.All.FirstOrDefault(m => m.id.StartsWith(w)) : null); }

        // ------------------------------------------------------------------ pets

        static readonly string[] PetOrders = { "come", "home", "wait", "find", "name" };
        static List<int> PetsNamed(string word)
        {
            string w = Plain(word); var mine = Pets.Mine; if (int.TryParse(w, out int n)) return n >= 1 && n <= mine.Count ? new List<int> { n - 1 } : new List<int>();
            var one = Enumerable.Range(0, mine.Count).Where(i => Plain(mine[i].name) == w).ToList(); if (one.Count > 0) return one;
            foreach (var g in Pets.Groups()) if (Plain(g.label) == w) return g.which; var kind = Enumerable.Range(0, mine.Count).Where(i => mine[i].species == w.Replace(' ', '_') || Species.Get(mine[i].species) is Species sp && (sp.name.ToLowerInvariant() == w || sp.plural.ToLowerInvariant() == w)).ToList(); if (kind.Count > 0) return kind;
            one = Enumerable.Range(0, mine.Count).Where(i => Plain(mine[i].name).StartsWith(w)).ToList(); return one.Count == 1 ? one : new List<int>();
        }
        static Species KindNamed(string word) { string w = Plain(word), id = w.Replace(' ', '_'); return Species.All.FirstOrDefault(s => s.id == id || s.name.ToLowerInvariant() == w || s.plural.ToLowerInvariant() == w) ?? Species.All.FirstOrDefault(s => s.id.StartsWith(id)); }

        static Npc PersonNamed(string word) { string w = Plain(word); return Npc.Named(word) ?? (w.Length < 2 ? null : Npc.All.Where(n => n != null && n.who != null && n.Here && Plain(n.Name).StartsWith(w)).Take(2).ToList() is var l && l.Count == 1 ? l[0] : null); }
        /// <summary>The name of a player, a companion or one of the street's people a word means (null: nobody).</summary>
        static string Somebody(string word, byte by) { var t = Targets(word, by); if (t.Count == 1) return NameOf(t[0]); var n = PersonNamed(word); if (n != null) return n.Name; return Together.AI.AiSpawner.Names().FirstOrDefault(x => Plain(x) == Plain(word)); }
        static IEnumerable<string> StreetNames() => Npc.All.Where(n => n != null && n.who != null && n.Here).Select(n => Tidy(n.Name));

        static string Clock(float secs) { int s = Mathf.Max(0, Mathf.RoundToInt(secs)); return s < 60 ? $"{s} seconds" : $"{s / 60}:{s % 60:00} minutes"; }

        // ------------------------------------------------------------------ the commands

        static void WorldCommands()
        {
            _group = "Ships";
            Register("ships", "ships", "Every ship there is: its number, whose it is, where it lies and what is aboard.", c => { var l = ShipsInOrder; if (l.Count == 0) c.Say("There are no ships yet. shipgive gives somebody one."); for (int i = 0; i < l.Count; i++) c.Say($"  #{i + 1} {ShipSaid(l[i])}"); }, Where.Host, NoWords);
            Register("ship", "ship [which] [bring|harbor|mend|dust|crew|cargo|spares|paid|name|order|remove] ...", "One ship, by name or number (or nobody named: the one you stand on, or your own). bring: to the water nearest you. harbor [name]: tied up there. mend: whole and dry. dust [canisters]. crew [how many]. cargo good [how many]. spares [how many]. paid: nothing owed. name words. order words: what her crew is told (sails full, harbor Fernmouth). remove: out of the world; it asks first.", c => { if (c.Need(1)) ShipDo(c); }, Where.Host,
                (a, t) => a == 0 ? ShipVerbs.Concat(ShipsInOrder.Select(s => Tidy(ShipName(s)))) : ShipVerbs.Concat(ShipHarbor.All.Select(h => Tidy(h.name))).Concat(ShipTrade.Goods.Select(g => g.id)).Concat(new[] { "sails", "anchor", "heading", "waypoint", "stop", "tie", "cast", "gate", "plank", "bell", "confirm" }));
            Register("shipgive", "shipgive who brig|galleon [harbor]", "Gives somebody a ship, paid for, at a harbor (the nearest deep enough, if none is named).", c =>
            {
                if (!c.Need(2)) return; var who = c.Who(0, false); if (who.Count == 0) return; var hull = Shipyard.Hulls.FirstOrDefault(q => q.id.StartsWith(c.Arg(1).ToLowerInvariant())); if (hull == null) { c.Fail("Which? " + string.Join(" or ", Shipyard.Hulls.Select(q => q.id)) + "."); return; }
                foreach (var id in who)
                {
                    var b = BodyOf(id); var h = c.Count > 2 ? HarborNamed(c.Rest(2)) : ShipHarbor.Nearest(b != null ? b.position : Vector3.zero, q => q.Takes(hull.id)); if (h == null) { c.Fail("There is no such harbor. harbors lists them."); return; } if (!h.Takes(hull.id)) { c.Fail($"The water at {h.name} is too shallow for a {hull.name.ToLowerInvariant()}."); return; }
                    var s = ShipBook.New(hull.id, NameOf(id), h.id); if (s == null) { c.Fail("She couldn't be launched."); return; } c.Say($"A {hull.name.ToLowerInvariant()} for {NameOf(id)}, at {h.name}."); if (id != c.by) Toast(id, $"The host gave you a {hull.name.ToLowerInvariant()}. She lies at {h.name}.");
                }
            }, Where.Host, (a, t) => a == 0 ? PlayerWords() : a == 1 ? Shipyard.Hulls.Select(h => h.id) : ShipHarbor.All.Select(h => Tidy(h.name)));
            Register("merchant", "merchant [brig|galleon]", "A merchant ship comes sailing on the water ahead of you.", c =>
            {
                var b = BodyOf(c.by); if (b == null) return; if (!ShipChart.Ready) { c.Fail("The sea's chart isn't drawn yet. Again in a moment."); return; } var p = ShipChart.Out(b.position + new Vector3(b.forward.x, 0, b.forward.z).normalized * 320f); string plan = c.Count > 0 ? Shipyard.Hulls.FirstOrDefault(q => q.id.StartsWith(c.Arg(0).ToLowerInvariant()))?.id : null;
                var t = Merchants.Begin(p, plan); if (t == null) c.Fail("None could be sent."); else c.Say($"{t.ship.state.name}, {Units.Distance(ShipHarbor.Flat(p, b.position))} from you, bound for {ShipHarbor.Of(t.to)?.name ?? "the sea"}.");
            }, Where.Host, Words("brig", "galleon"));
            Register("harbors", "harbors", "The harbors: what each has, and how far off it is.", c => { var b = BodyOf(c.by); foreach (var h in ShipHarbor.All.OrderBy(h => b != null ? ShipHarbor.Flat(h.At, b.position) : 0)) c.Say($"  {h.name}{(h.isle != null ? $" ({ShipTreasure.IsleName(h.isle)})" : "")}: {(b != null ? Units.Distance(ShipHarbor.Flat(h.At, b.position)) + " off" : "")}{(h.shipyard ? ", builds ships" : "")}{(h.tavern != null ? ", has a tavern" : "")}{(h.Pirate ? ", sells Fairy Dust" : "")}{(h.Takes("galleon") ? "" : ", too shallow for a galleon")}"); }, Where.Host, NoWords).Also("harbours", "docks");
            Register("prices", "prices [harbor]", "What a harbor buys and sells today, and for how much.", c => { var b = BodyOf(c.by); var h = c.Count > 0 ? HarborNamed(c.Rest(0)) : b != null ? ShipHarbor.Nearest(b.position) : null; if (h == null) { c.Fail("There is no such harbor. harbors lists them."); return; } c.Say(ShipTrade.BoardSaid(h)); }, Where.Host, (a, t) => ShipHarbor.All.Select(h => Tidy(h.name)));
            Register("treasure", "treasure [isle|refill]", "The buried and hidden chests: how many on each isle; with an isle, where each one is (the numbers tp takes). refill: every chest is full and buried again.", c =>
            {
                string w = Plain(c.Rest(0)); if (w == "refill") { ShipBook.Now.dug.Clear(); ShipBook.TellMarket(); ShipBook.SaveSoon(); c.Say("Every chest is full and in its place again."); return; }
                if (w == "") { foreach (var g in ShipTreasure.Spots.GroupBy(s => s.isle)) c.Say($"  {ShipTreasure.IsleName(g.Key)}: {g.Count(ShipTreasure.Full)} of {g.Count()} still full"); return; }
                var l = ShipTreasure.Spots.Where(s => Plain(ShipTreasure.IsleName(s.isle)) == w || s.isle == w).ToList(); if (l.Count == 0) { c.Fail("Which isle? " + List(ShipTreasure.Spots.Select(s => ShipTreasure.IsleName(s.isle)).Distinct()) + "."); return; }
                foreach (var s in l) c.Say($"  {s.At.x:0} {s.At.y:0} {s.At.z:0}: {(s.Hidden ? "hidden" : "buried")}, {(ShipTreasure.Full(s) ? "full" : "empty")}. \"{s.hint}\"");
            }, Where.Host, (a, t) => ShipTreasure.Isles.Values.Select(i => Tidy(i.name)).Append("refill"));
            Register("map", "map who [isle]", "Puts a treasure map in somebody's inventory: to a chest that hasn't been dug up, on that isle or on any.", c =>
            {
                if (!c.Need(1)) return; var who = c.Who(0, false); string isle = null; if (c.Count > 1) { string w = Plain(c.Rest(1)); isle = ShipTreasure.Isles.Where(i => i.Key == w || Plain(i.Value.name) == w || Plain(i.Value.name).StartsWith(w)).Select(i => i.Key).FirstOrDefault(); if (isle == null) { c.Fail("Which isle? " + List(ShipTreasure.Isles.Values.Select(i => i.name)) + "."); return; } }
                foreach (var id in who) { string got = ShipTreasure.GiveMap(NameOf(id), isle); if (got == null) { c.Fail("There is nothing left to dig up there. treasure refill puts it all back."); return; } c.Say($"{NameOf(id)} has {got}."); }
            }, Where.Host, (a, t) => a == 0 ? PlayerWords() : ShipTreasure.Isles.Values.Select(i => Tidy(i.name)));

            _group = "Wind, weather and the Makers";
            Var("wind.held", () => WindSet, WindPut, "The wind over the sea: auto, or the way it blows (a point of the compass or degrees) and its speed in meters a second.", true);
            Var("weather.held", () => Weather.Hold, v => Weather.Hold = v < 0 ? -1f : v, "How much of its rain, snow, sand and mist the air has everywhere: 0 none, 1 all a place can have, -1 as it comes.", true, -1f, 1f);
            Var("maker.held", () => _dayHeld, DayPut, "Whose day it is: a Maker, or auto (the clock's).", true);
            Register("wind", "wind [auto | toward speed]", "How the wind blows where you are; or holds it for everyone (wind northeast 12: toward the northeast, 12 meters a second); auto lets it go its own way again.", c =>
            {
                if (c.Count > 0) { string why = SetVar("wind.held", c.Rest(0).ToLowerInvariant()); if (why != null) { c.Fail(why); return; } }
                var b = BodyOf(c.by); var v = ShipWind.At(b != null ? b.position : Vector3.zero); c.Say($"{Inventory.Cap(ShipWind.Said(v.magnitude))} toward the {Points[Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 360f) / 45f) % 8]}, {v.magnitude:0.0} meters a second{(ShipWind.Fixed.HasValue ? ", held. 'wind auto' lets it go" : "")}.");
            }, Where.Host, (a, t) => a == 0 ? Points.Append("auto") : Enumerable.Empty<string>());
            Register("weather", "weather [clear|full|auto|0 to 1]", "What the weather is where you are; or holds it for everyone: clear, or all the rain, snow, sand or mist each country can have. auto: as it comes.", c =>
            {
                if (c.Count > 0) { string w = c.Arg(0).ToLowerInvariant(); w = w == "clear" || w == "none" || w == "off" ? "0" : w == "full" || w == "all" ? "1" : w == "auto" ? "-1" : w; string why = SetVar("weather.held", w); if (why != null) { c.Fail(why); return; } }
                var b = BodyOf(c.by); string said = b != null ? Weather.Said(b.position) : null; c.Say($"{(string.IsNullOrEmpty(said) ? "The air is clear here" : Inventory.Cap(said).TrimEnd('.'))}{(Weather.Hold >= 0 ? $". The weather is held at {Weather.Hold * 100:0}%: 'weather auto' lets it go" : "")}.");
            }, Where.Host, Words("clear", "full", "auto"));
            Register("maker", "maker [name|auto]", "Whose day it is of the eight Makers, or makes it one's day for everyone until 'maker auto'.", c =>
            {
                if (c.Count > 0) { string why = SetVar("maker.held", Plain(c.Rest(0))); if (why != null) { c.Fail(why + " " + List(Makers.All.Select(m => m.id)) + "."); return; } }
                var t = Makers.Today; c.Say($"It is {t.day}, {t.Of} day{(Makers.TestDay >= 0 ? ", and held there" : $"; tomorrow is {Makers.Tomorrow.day}")}. {Inventory.Cap(t.name)} likes {t.likes}, and gives {t.gift.ToLowerInvariant()}: {t.does}");
            }, Where.Host, (a, t) => Makers.All.Select(m => m.id).Append("auto"));
            Register("gift", "gift who maker|none [days]", "Gives somebody a Maker's gift for a day (an hour), as if they had left the right thing at a shrine. none: takes it away.", c =>
            {
                if (!c.Need(2)) return; bool none = c.Arg(1).ToLowerInvariant() == "none"; var m = none ? null : MakerNamed(c.Arg(1)); if (!none && m == null) { c.Fail("Whose? " + List(Makers.All.Select(q => $"{q.id} ({q.gift.ToLowerInvariant()})")) + "."); return; }
                int days = c.Int(2, out int k) ? Mathf.Clamp(k, 1, 24) : 1; var who = c.Who(0, false); foreach (var id in who) Act(id, new JObject { ["op"] = "gift", ["m"] = m?.id, ["d"] = days }); if (who.Count > 0) c.Say(none ? $"{Names(who)}: no gift." : $"{Names(who)}: {m.gift}. {m.does}");
            }, Where.Host, Then(Players, (a, t) => Makers.All.Select(m => m.id).Append("none")));

            _group = "Getting around";
            Register("trains", "trains [station]", "The next trains at a station of the railway (the nearest, if none is named).", c =>
            {
                var stops = Rail.Loops.SelectMany(l => l.stops.Select(s => s.name)).Distinct().ToList(); if (stops.Count == 0) { c.Fail("There is no railway in this game."); return; } var b = BodyOf(c.by); string w = Plain(c.Rest(0));
                string at = w == "" ? stops.OrderBy(s => b != null ? ShipHarbor.Flat(RailStations.StreetOf(s), b.position) : 0).First() : stops.FirstOrDefault(s => Plain(s) == w) ?? stops.FirstOrDefault(s => Plain(s).Contains(w)); if (at == null) { c.Fail("Which station? " + List(stops) + "."); return; }
                var next = RailTimes.Next(at, 6); c.Say(at + ":"); if (next.Count == 0) c.Say("  No train is due."); foreach (var q in next) c.Say($"  platform {q.platform}, in {Clock(q.secs)}: the {(q.train.Under ? "underground" : q.train.Steam ? "steam train" : "bullet train")} toward {q.toward}");
            }, Where.Host, (a, t) => Rail.Loops.SelectMany(l => l.stops.Select(s => Tidy(s.name))).Distinct());
            Register("waypoint", "waypoint [place | player | x y z | clear]", "Marks a place, somebody, or a spot on your map, and shows the way. Alone it lists your waypoints; clear takes them all off.", c =>
            {
                if (c.Count == 0) { c.Say(Waypoints.All.Count == 0 ? "You have no waypoints." : List(Waypoints.All.Select(q => q.name)) + "."); return; } if (c.Rest(0).ToLowerInvariant() == "clear") { Waypoints.Clear(false); c.Say("No waypoints."); return; }
                if (c.Count == 1) { var who = Targets(c.Arg(0), c.by); if (who.Count == 1 && who[0] != c.by) { c.Say(Waypoints.OnPerson(who[0], false) != null ? $"A waypoint on {NameOf(who[0])}: it follows them." : "They can't be marked just now."); return; } }
                if (!Dest(c, 0, c.by, out var at, out _, out string name, out _)) return; Waypoints.OnSpot(at, name, false); c.Say($"A waypoint on {name}.");
            }, Where.Here, (a, t) => PlaceWords(a, t).Append("clear")).Also("mark");
            Register("finds", "finds [left | place]", "How much of the land you have found; left: what you haven't yet. With the name of a place: it is on your map from now on.", c =>
            {
                var all = Finds.All; string w = Plain(c.Rest(0)); if (all.Count == 0) { c.Fail("There is nothing to find in this game."); return; }
                if (w == "" || w == "left") { foreach (var g in all.GroupBy(p => p.kind)) { var left = g.Where(p => !Finds.Has(p)).ToList(); c.Say($"  {Inventory.Cap(KindSaid(g.Key))}: {g.Count() - left.Count} of {g.Count()} found{(w == "left" && left.Count > 0 ? ". Left: " + List(left.Select(p => p.name), 40) : "")}"); } return; }
                var one = all.Find(p => Plain(p.name) == w) ?? all.Find(p => Plain(p.name).StartsWith(w)); if (one == null) { c.Fail($"There is no place to find called '{c.Rest(0)}'."); return; } if (Finds.Has(one)) { c.Say($"You have found {one.name} already."); return; } Finds.Came(one.name); c.Say($"{Inventory.Cap(one.name)} is on your map.");
            }, Where.Here, (a, t) => a == 0 ? Finds.All.Select(p => Tidy(p.name)).Append("left") : Enumerable.Empty<string>());
            Register("drone", "drone [launch|steer|return|land|stop|follow [who]|sport]", "Your drone, as the phone's app has it.", c =>
            {
                string act = (c.Arg(0) ?? "launch").ToLowerInvariant(); if (!new[] { "launch", "steer", "return", "land", "stop", "follow", "sport" }.Contains(act)) { c.Fail("launch, steer, return, land, stop, follow or sport?"); return; } string what = act == "follow" && c.Count > 1 && Targets(c.Arg(1), c.by) is var f && f.Count == 1 && f[0] != c.by ? NameOf(f[0]) : act == "follow" ? "" : c.Arg(1) == "off" ? "0" : "1";
                c.Say(Inventory.Cap(Drone.Do(act, what) ?? "done") + ".");
            }, Where.Here, (a, t) => a == 0 ? new[] { "launch", "steer", "return", "land", "stop", "follow", "sport" } : PlayerWords());

            _group = "Pets";
            Register("pets", "pets", "Your pets: the number, name and kind of each, and what it is doing.", c => { var l = Pets.Mine; if (l.Count == 0) c.Say("You have no pets. adopt gives you one."); for (int i = 0; i < l.Count; i++) c.Say($"  {i + 1} {l[i].name} ({Species.Get(l[i].species)?.name ?? l[i].species}): {Pets.ShortOf(l[i]).ToLowerInvariant()}"); }, Where.Here, NoWords);
            Register("pet", "pet which come|home|wait|find who|name words", "Tells pets what to do: one by name or number, or several (all, crows, dogs, waiting). find: they look for somebody and stay near them.", c =>
            {
                if (!c.Need(2)) return; var pets = Pets.One; if (pets == null) { c.Fail("The game isn't up yet."); return; } int v = 1; while (v < c.Count && !PetOrders.Contains(c.Arg(v).ToLowerInvariant())) v++; if (v >= c.Count) { c.Fail("What are they to do? come, home, wait, find somebody, or name and a new name."); return; }
                string word = string.Join(" ", c.args, 0, v); var which = PetsNamed(word); if (which.Count == 0) { c.Fail($"You have no pet called '{word}'. pets lists them."); return; }
                switch (c.Arg(v).ToLowerInvariant())
                {
                    case "come": c.Say(pets.Come(which)); break; case "home": c.Say(pets.GoHome(which)); break; case "wait": c.Say(pets.WaitHere(which)); break;
                    case "find": { var who = c.Who(v + 1, false); if (who.Count != 1) { if (who.Count > 1) c.Fail("One person at a time."); break; } c.Say(pets.Find(which, who[0])); break; }
                    case "name": { string n = c.Rest(v + 1).Trim(); if (which.Count != 1 || n.Length == 0) { c.Fail("One pet, and its new name."); break; } string was = Pets.Mine[which[0]].name; pets.Rename(which[0], n); c.Say($"{was} is called {Pets.Mine[which[0]].name} now."); break; }
                }
            }, Where.Here, (a, t) => a == 0 ? Pets.Mine.Select(p => Tidy(p.name)).Concat(Pets.Groups().Select(g => Tidy(g.label.ToLowerInvariant()))) : PetOrders.Concat(PlayerWords()));
            Register("adopt", "adopt kind [how many] [name]", "A new pet of your own, beside you (adopt crow 3; adopt fox Ember).", c =>
            {
                if (!c.Need(1)) return; var me = MyBody; if (Pets.One == null || me == null) { c.Fail("The game isn't up yet."); return; } var sp = KindNamed(c.Arg(0)); if (sp == null) { c.Fail("Which? " + List(Species.All.Select(s => s.id), 80) + "."); return; }
                int from = 1, n = 1; if (c.Int(1, out int k)) { n = Mathf.Clamp(k, 1, 12); from = 2; } string name = c.Rest(from).Trim(); var made = new List<string>();
                for (int i = 0; i < n; i++) { var p = Pets.One.Adopt(sp, UnityEngine.Random.Range(1, int.MaxValue), me.transform.position + Quaternion.Euler(0, me.Yaw + (i - n / 2) * 28f, 0) * Vector3.forward * 1.4f + Vector3.up * 0.1f, me.Yaw + 180f); if (name.Length > 0 && n == 1) Pets.One.Rename(Pets.Mine.IndexOf(p), name); made.Add(p.name); } c.Say($"{List(made)}: yours.");
            }, Where.Here, (a, t) => a == 0 ? Species.All.Select(s => s.id) : Enumerable.Empty<string>());

            _group = "The street's people";
            Register("people", "people", "The people who live on the street: what each does, and where they are now. tp and where take their names.", c => { var l = Npc.All.Where(n => n != null && n.who != null).OrderBy(n => n.Name).ToList(); if (l.Count == 0) c.Say("Nobody lives here yet: the People screen makes them."); foreach (var n in l) c.Say($"  {n.Name} ({n.Title}): {(n.Here ? n.WhereNow.Replace("your ", "their ") : "has no body yet")}"); }, Where.Host, NoWords).Also("npcs");
            Register("close", "close who whom [0 to 100]", "How close two are, or makes them so: players, companions and the street's people.", c =>
            {
                if (!c.Need(2)) return; string a = Somebody(c.Arg(0), c.by), b = Somebody(c.Arg(1), c.by); if (a == null || b == null) { c.Fail($"There is nobody called '{(a == null ? c.Arg(0) : c.Arg(1))}'."); return; } if (Hearts.Same(a, b)) { c.Fail("Two different people."); return; }
                if (c.Count > 2) { if (!c.Float(2, out float v)) { c.Fail("A number from 0 to 100."); return; } Hearts.SetClose(a, b, v); } float now = Hearts.Close(a, b); c.Say($"{a} and {b}: {now:0} of 100, {Hearts.Tier(now)}.");
            }, Where.Host, (a, t) => a < 2 ? PlayerWords().Concat(StreetNames()) : Enumerable.Empty<string>());
            Register("couples", "couples", "Who is engaged and who is married.", c => { if (Hearts.Couples.Count == 0) c.Say("Nobody yet."); foreach (var q in Hearts.Couples) c.Say($"  {q.a} and {q.b}: {(q.Married ? "married" : "engaged")}"); }, Where.Host, NoWords);
            Register("homes", "homes [who give|take place]", "Which rooms and houses you have given to friends; or gives one, or takes it back (homes Ann give kitchen).", c =>
            {
                var all = Property.Places(); if (c.Count == 0) { var t = Property.Table(); if (t.Count == 0) c.Say("You have given nothing away."); foreach (var o in t) { bool Has(string list, string id) => o[list] is JArray l && l.Any(x => (string)x == id); c.Say($"  {(string)o["name"]}: {List(all.Where(p => Has(p.id.StartsWith("plot:") ? "plots" : p.id.StartsWith("town:") ? "towns" : "rooms", p.id.Substring(p.id.IndexOf(':') + 1))).Select(p => p.name))}"); } return; }
                if (!c.Need(3)) return; string act = c.Arg(1).ToLowerInvariant(); if (act != "give" && act != "take") { c.Fail("give or take?"); return; } var who = c.Who(0, false); if (who.Count != 1) { if (who.Count > 1) c.Fail("One person at a time."); return; } string w = Plain(c.Rest(2));
                var f = all.Where(p => Plain(p.name) == w).ToList(); if (f.Count == 0) f = all.Where(p => Plain(p.name).StartsWith(w)).ToList(); if (f.Count == 0) f = all.Where(p => Plain(p.name).Contains(w)).ToList(); if (f.Count != 1) { c.Fail(f.Count == 0 ? $"There is no room or house called '{c.Rest(2)}'." : $"'{c.Rest(2)}' could be: {List(f.Select(p => p.name), 12)}."); return; }
                var net = Net; string print = net != null ? net.PrintOfPlayer(who[0]) : null; string why = Property.Set(print, NameOf(who[0]), f[0].id, act == "give"); if (why != null) c.Fail(why); else c.Say(act == "give" ? $"{f[0].name} is {NameOf(who[0])}'s." : $"{f[0].name} is yours again.");
            }, Where.Host, (a, t) => a == 0 ? PlayerWords() : a == 1 ? new[] { "give", "take" } : Property.Places().Select(p => Tidy(p.name))).Owner();
            Register("restaurant", "restaurant [open [rush]|close]", "The restaurant: how it stands, or opens the one whose Open sign is nearest you, or closes it.", c =>
            {
                var r = Together.Restaurant.Restaurants.Instance; string act = (c.Arg(0) ?? "").ToLowerInvariant(); if (r == null) { c.Fail("There is no restaurant in this game."); return; }
                if (act == "close") { string said = r.CloseShift(NameOf(c.by) + " closed up"); if (said != null) c.Fail(said); else c.Say("It is closing: those eating finish."); return; }
                if (act == "open")
                {
                    var b = BodyOf(c.by); var sign = Placed.All.Values.Where(p => p != null && p.catalogueId != null && p.catalogueId.StartsWith(Together.Restaurant.Site.SignId) && p.gameObject.activeInHierarchy).OrderBy(p => b != null ? (p.transform.position - b.position).sqrMagnitude : 0).FirstOrDefault(); if (sign == null) { c.Fail("There is no Open sign anywhere: put one up in build mode."); return; }
                    string said = r.OpenShift(sign.key, (c.Arg(1) ?? "").ToLowerInvariant() == "rush" ? Together.Restaurant.Shift.Rush : Together.Restaurant.Shift.Relaxed, NameOf(c.by)); if (said != null) c.Fail(said); else c.Say("Open."); return;
                }
                var v = Together.Restaurant.Restaurants.View; c.Say(Together.Restaurant.Restaurants.Open ? $"{(string)v["place"]} is open." : "No restaurant is open.");
            }, Where.Host, (a, t) => a == 0 ? new[] { "open", "close" } : new[] { "rush", "relaxed" });
            _group = "More";
        }

        /// <summary>What this file's commands have a player's own game do.</summary>
        static void ObeyWorld(string op, JObject h)
        {
            switch (op)
            {
                case "board": BoardHere(h); break;
                case "gift": { var m = Makers.All.FirstOrDefault(q => q.id == (string)h["m"]); if (m == null) Gifts.Drop(); else { Gifts.Give(m, Mathf.Clamp((int?)h["d"] ?? 1, 1, 24)); if (!NetGame.Headless) Toasts.Say("star", $"{Gifts.Cap(m.Of)} gift: {m.gift}. {m.does}", "console"); } break; }
            }
        }
    }
}
