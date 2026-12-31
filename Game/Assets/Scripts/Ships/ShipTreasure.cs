using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>Buried chests, and the maps that tell of them. The spots are Resources/Ships/treasure.json; the host keeps which have been dug and opened (ShipBook, by the
    /// room's clock) and decides what is in them, everybody sees the chest in its hole and its lid go up. After six of the game's days a spot is filled again.
    /// A spot of the kind "hidden" is a chest that stands somewhere (a cave, a wreck) and is on no map.</summary>
    public static class ShipTreasure
    {
        public class Spot { public string id, isle, hint, kind; public float[] at; public int difficulty = 1; [JsonIgnore] public Vector3 At => ShipPlan.V(at); [JsonIgnore] public bool Hidden => !string.IsNullOrEmpty(kind) && kind != "buried"; }
        public class Isle { public string name; public Vector2 at; public float half; public Isle(string n, float x, float z, float h) { name = n; at = new Vector2(x, z); half = h; } }
        /// <summary>Where the isles lie (as in Art/ships/isles/plan.py), for drawing them on a map.</summary>
        public static readonly Dictionary<string, Isle> Isles = new Dictionary<string, Isle>
        {
            ["nobodys"] = new Isle("Nobody's Isle", -5000, 1500, 1150), ["kaamos"] = new Isle("Kaamos", 6500, 5300, 1600), ["tamsal"] = new Isle("Tamsal", -6750, -6900, 1290), ["moroa"] = new Isle("Moroa", -2150, -6950, 1200), ["kettle"] = new Isle("the Kettle", -6900, -1650, 1290),
            ["hollin"] = new Isle("Hollin", -5800, 6050, 1650), ["scatters"] = new Isle("the Scatters", -4650, -4350, 1290), ["delve"] = new Isle("the Delve", 2300, 5750, 1290), ["farewell"] = new Isle("Farewell", -1800, 4900, 1500),
        };
        const double Again = 6 * 3600; const float Leaves = 900, Reach = 3.2f;
        static List<Spot> _spots; static bool _sure;
        public static List<Spot> Spots
        {
            get
            {
                if (_spots != null) { if (!_sure && World.BigLand.There) { _sure = true; _spots.RemoveAll(s => !ShipHarbor.Land(s.At)); } return _spots; } _spots = new List<Spot>(); var t = Resources.Load<TextAsset>("Ships/treasure"); if (t == null) { Debug.LogWarning("[Harbor] no treasure.json: nothing is buried"); return _spots; }
                try { var j = JToken.Parse(t.text); _spots = ((j is JObject o ? o["spots"] ?? o["treasure"] : j) as JArray)?.ToObject<List<Spot>>() ?? _spots; _spots.RemoveAll(s => s.id == null || s.at == null || s.at.Length < 3); } catch (Exception e) { Debug.LogWarning("[Harbor] treasure.json: " + e.Message); } return _spots;
            }
        }
        internal static void ForTest(List<Spot> l) => _spots = l;
        public static Spot Of(string id) => Spots.Find(s => s.id == id);
        public static string IsleName(string id) => id == null ? "the coast" : Isles.TryGetValue(id, out var i) ? i.name : ShipHarbor.All.Find(h => h.isle == id)?.name ?? char.ToUpper(id[0]) + id.Substring(1).Replace('_', ' ');
        public static string MapName(string spot) { var s = Of(spot); return s == null ? "faded old map" : "old map of " + IsleName(s.isle); }
        public static string Riddle(string spot) { var s = Of(spot); return s == null ? "The ink has run. There's nothing left to read." : $"An old map of {IsleName(s.isle)} with a cross on it. Beside it: \"{s.hint}\""; }

        static double When(string k) => ShipBook.Now.dug.TryGetValue(k, out double t) && t <= Craft.Now + 60 ? t : -1e12;
        static bool Dug(Spot s) => Craft.Now - When(s.id) < Again; static bool Opened(Spot s) => Craft.Now - When("open:" + s.id) < Again;
        /// <summary>Something still lies there for whoever comes.</summary>
        public static bool Full(Spot s) => !Opened(s);
        static bool Buried(Spot s) => !s.Hidden && !Dug(s) && !Opened(s);
        static bool Stands(Spot s) => Opened(s) ? Craft.Now - When("open:" + s.id) < Leaves : s.Hidden || Dug(s);

        // ------------------------------------------------------------------ maps

        /// <summary>The host: a map to somewhere that hasn't been dug, into the hands of whoever that is. What it is, in words; null if there is nothing left to find.</summary>
        public static string GiveMap(string who, string isle = null)
        {
            if (!Kitchen.Decides) return null; var l = Spots.Where(s => Buried(s) && (isle == null || s.isle == isle)).ToList(); if (l.Count == 0) return null; var spot = l[UnityEngine.Random.Range(0, l.Count)]; Give(who, ShipSmall.Map + spot.id); return "an " + MapName(spot.id);
        }
        /// <summary>For the build menu: a map to one of an isle's chests that hasn't been dug (any of them, if all have); null if nothing is buried there.</summary>
        public static string MapOf(string isle) { var l = Spots.Where(s => !s.Hidden && s.isle == isle).ToList(); var full = l.Where(Buried).ToList(); if (full.Count > 0) l = full; return l.Count == 0 ? null : ShipSmall.Map + l[UnityEngine.Random.Range(0, l.Count)].id; }
        /// <summary>The host: something for somebody's inventory (102).</summary>
        internal static void Give(string who, string id) { if (ShipBook.Same(who, ShipBook.Me)) Got(id); else Ship.Say(102, id, w => w.Put(who ?? "")); }
        static void Got(string id)
        {
            string name = ShipSmall.NameOf(id); if (Inventory.Add(new Inventory.Entry { id = id, key = "", label = name })) { if (!NetGame.Headless) UI.Toasts.Say("star", $"In your inventory: {name}.", "ships"); return; }
            var me = Media.Radio.LocalPlayer(); if (me == null) return; ShipAsk.Send("drop", new JObject { ["id"] = id, ["p"] = Arr(me.transform.position + me.transform.forward * 0.8f) }, (_, __) => { }); if (!NetGame.Headless) UI.Toasts.Say("star", $"Your inventory is full: the {name} lies at your feet.", "ships");
        }
        static JArray Arr(Vector3 p) => new JArray(p.x, p.y, p.z); static Vector3 Vec(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);
        public static float MapPrice(ShipHarbor h) => h != null && h.Pirate ? 12f : 15f; public const float ShovelPrice = 6f;

        // ------------------------------------------------------------------ what players ask

        internal static void Register()
        {
            ShipAsk.On["map"] = (who, from, a) =>
            {
                var h = ShipHarbor.Of(a.S("harbor")); if (h?.tavern == null) return (false, "There's no tavern here."); var l = Spots.Where(Buried).ToList(); if (l.Count == 0) return (false, "\"Not a map in the house. Everything there was has been dug up. Ask me again in a few days.\"");
                float cost = MapPrice(h); if (!Wallet.Spend(who, cost, "a treasure map at " + h.name)) return (false, $"\"{Food.Money(cost)}, and not a cent less.\" That is more than you have."); string m = GiveMap(who); return (true, $"\"Careful with the folds.\" You have {m}. Take it out of your inventory and press {ShipTrade.Key("use")} to look at it.");
            };
            ShipAsk.On["shovel"] = (who, from, a) => { if (!Wallet.Spend(who, ShovelPrice, "a shovel")) return (false, $"A shovel is {Food.Money(ShovelPrice)}, and that is more than you have."); Give(who, ShipSmall.Shovel); return (true, null); };
            ShipAsk.On["drop"] = (who, from, a) => { string id = a.S("id"); if (!ShipSmall.Is(id) || id.StartsWith(ShipSmall.Cargo) || id == ShipSmall.Dust) return (false, null); ShipSmall.PutOut(id, 1, Vec(a["p"])); return (true, null); };
            ShipAsk.On["uncork"] = (who, from, a) =>
            {
                string key = a.S("key"); if (key == null || !Placed.All.TryGetValue(key, out var p) || !ShipSmall.Is(p.catalogueId) || !p.catalogueId.StartsWith(ShipSmall.Bottle)) return (false, "It isn't there any more."); ShipRooms.TakeAway(key);
                string m = UnityEngine.Random.value < 0.85f ? GiveMap(who) : null; if (m != null) return (true, $"The paper unrolls by itself. It is {m}."); string[] letters = { "\"To whoever finds this: the weather was lovely, and I regret nothing.\"", "\"If you can read this you are too close to the sea. Best wishes, a crab.\"", "\"One pair of socks, left on the Pebble Pier. If found, please keep them warm.\"" }; return (true, "It's a letter: " + letters[UnityEngine.Random.Range(0, letters.Length)]);
            };
            ShipAsk.On["dig"] = (who, from, a) =>
            {
                var at = Vec(a["p"]); Ship.Say(101, "", w => { w.Put(at.x); w.Put(at.y); w.Put(at.z); }); Heap(at); var s = Spots.Where(Buried).OrderBy(q => ShipHarbor.Flat(q.At, at)).FirstOrDefault(); float d = s == null ? 1e9f : ShipHarbor.Flat(s.At, at);
                if (d > Reach) return (false, d < 9f ? "The ground sounds hollow a few steps from here." : "Only earth and roots."); ShipBook.Now.dug[s.id] = Craft.Now; Told(); return (true, "The shovel knocks on wood!");
            };
            ShipAsk.On["chest"] = (who, from, a) =>
            {
                var s = Of(a.S("spot")); if (s == null || !Stands(s)) return (false, "There's no chest there."); if (Opened(s)) return (false, "It's empty."); ShipBook.Now.dug["open:" + s.id] = Craft.Now; string said = Fill(s, who); Told(); return (true, said);
            };
            Ship.Ears[101] = (from, _, r) => { if (from == RelayProtocol.HostId) Heap(new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat())); };
            Ship.Ears[103] = (from, _, r) => { var to = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); var net = NetGame.Instance; if (net == null || NetGame.Headless) return; foreach (var o in net.Others) if (o != null && o.id == from && o.body != null) { var with = net.CarriedBy(o.body, out bool right); if (with != null) o.body.Dig(to, with.transform, right); } };      // (a spadeful, to be seen)
            Ship.Ears[102] = (from, id, r) => { if (from == RelayProtocol.HostId && ShipBook.Same(r.GetString(), ShipBook.Me)) Got(id); };
        }
        static void Told() { ShipBook.TellMarket(); ShipBook.SaveSoon(); }

        /// <summary>Parts no shipyard sells: they come out of chests, and belong to whoever opened the chest for good.</summary>
        public static readonly (string what, string id, string name)[] Uniques = { ("figurehead", "skeleton", "the Skeleton Captain, a figurehead"), ("stern", "raven", "a stern carved with raven wings and the moon"), ("lantern", "moon", "stern lanterns like small moons"), ("wheel", "star", "a wheel shaped like a compass star"), ("flag", "kraken", "the flag of the Kraken"), ("flag", "wanderer", "the Wanderer's flag"), ("sails", "gold", "a bolt of golden sailcloth") };
        public static bool IsUnique(string what, string id) { foreach (var u in Uniques) if (u.what == what && u.id == id) return true; return false; }
        public static bool Has(string who, string what, string id) => ShipBook.Now.finds.TryGetValue((who ?? "").Trim().ToLowerInvariant(), out var l) && l.Contains(what + ":" + id);

        static string Fill(Spot s, string who)
        {
            int hard = Mathf.Clamp(s.difficulty, 1, 5); float coins = Mathf.Round((10 + 9 * hard) * UnityEngine.Random.Range(0.7f, 1.4f)); Wallet.Earn(who, coins, "a treasure chest"); var said = new List<string> { Food.Money(coins) + " in old coins" }; var near = s.At + Vector3.forward * 1.2f;
            string[] fine = { "jewelry", "silver_plate", "silk", "pearls", "crystals" }; int n = 1 + (hard + 1) / 2; string good = fine[UnityEngine.Random.Range(0, fine.Length)]; if (ShipTrade.Good(good) != null) { ShipSmall.PutOut(ShipSmall.Cargo + good, n, near); said.Add($"{(n == 1 ? "a crate" : n + " crates")} of {ShipTrade.Name(good).ToLowerInvariant()}"); }
            if (UnityEngine.Random.value < 0.35f + 0.12f * hard) { ShipSmall.PutOut(ShipSmall.Dust, 1, near + Vector3.right); said.Add("a canister of Fairy Dust"); }
            if (UnityEngine.Random.value < 0.10f + 0.06f * hard)
            {
                var l = Uniques.Where(u => !Has(who, u.what, u.id) && (!ShipDress.Picks.ContainsKey(u.what) || ShipDress.Have(u.what, u.id) || u.what == "sails")).ToList(); if (l.Count > 0) { var u = l[UnityEngine.Random.Range(0, l.Count)]; string k = (who ?? "").Trim().ToLowerInvariant(); if (!ShipBook.Now.finds.TryGetValue(k, out var has)) ShipBook.Now.finds[k] = has = new List<string>(); has.Add(u.what + ":" + u.id); said.Add(u.name + " (any shipyard will put it on your ship)"); }
            }
            return "In the chest: " + (said.Count == 1 ? said[0] : string.Join(", ", said.Take(said.Count - 1)) + " and " + said[said.Count - 1]) + ".";
        }

        // ------------------------------------------------------------------ digging

        static float _digAt; static int _strokes; static Vector3 _where;
        /// <summary>Use with a shovel in my hand (FirstPersonController). Three strokes in one place make a hole.</summary>
        public static bool DigHeld(FirstPersonController me)
        {
            if (ReadHeld(me)) return true; var h = Hands.Instance != null ? Hands.Instance.Held : null; if (h == null || h.catalogueId != ShipSmall.Shovel || me == null || me.Aboard != null) return false; if (Time.time < _digAt) return true;
            var at = me.transform.position + me.transform.forward * 1.0f; if (!World.BigLand.There || !Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) return false; float land = World.BigLand.At(hit.point.x, hit.point.z);
            if (Mathf.Abs(land - hit.point.y) > 0.7f || land < Ship.World_Sea - 0.3f) { Say("You can't dig here.", me); return true; } _digAt = Time.time + 0.8f; if (ShipHarbor.Flat(_where, hit.point) > 1.6f) _strokes = 0; _where = hit.point; _strokes++; { var b = NetGame.Instance != null ? NetGame.Instance.MyBody : null; if (b != null) b.Dig(hit.point, h.transform, Hands.Instance.HeldRight); var to = hit.point; Ship.Say(103, "", w => { w.Put(to.x); w.Put(to.y); w.Put(to.z); }); } Games.Sounds.Play("chop", hit.point, 0.35f, 0.7f);
            if (_strokes < 3) { Say(_strokes == 1 ? "You dig." : "Deeper.", me); return true; } _strokes = 0; ShipAsk.Send("dig", new JObject { ["p"] = Arr(hit.point) }, (ok, said) => { Say(said, me); if (ok) Games.Sounds.Play("knock", _where, 0.6f, 0.8f); }); return true;
        }
        /// <summary>Use with a map or a bottle in my hand, ashore or aboard: look at it.</summary>
        public static bool ReadHeld(FirstPersonController me) { var h = Hands.Instance != null ? Hands.Instance.Held : null; var m = h != null ? h.GetComponent<MapThing>() : null; if (m == null || me == null) return false; m.Use(me); return true; }
        static void Say(string s, FirstPersonController me) { me.LastUseSaid = s; if (!NetGame.Headless && !string.IsNullOrEmpty(s)) UI.Toasts.Say("star", s, "dig"); }

        // ------------------------------------------------------------------ what is seen of it

        static readonly Dictionary<string, TreasureChest> _up = new Dictionary<string, TreasureChest>(); static readonly List<(GameObject go, float until)> _heaps = new List<(GameObject, float)>(); static readonly Dictionary<string, GameObject> _signs = new Dictionary<string, GameObject>();
        static void Heap(Vector3 at) { if (Town.Town.Blind || NetGame.Headless) return; var go = ShipSmall.Model("dirt"); if (go == null) return; if (_heaps.Count > 12) { UnityEngine.Object.Destroy(_heaps[0].go); _heaps.RemoveAt(0); } go.transform.SetParent(ShipBook.Hub.Root, false); go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, at.x * 57 % 360, 0)); _heaps.Add((go, Time.time + 600)); }
        static float _bottleAt = 60;
        internal static void Tick()
        {
            if (_heaps.Count > 0 && _heaps[0].until < Time.time) { UnityEngine.Object.Destroy(_heaps[0].go); _heaps.RemoveAt(0); }
            var me = Media.Radio.LocalPlayer(); if (me != null)
            {
                var p = me.transform.position; foreach (var s in Spots)
                {
                    float d = ShipHarbor.Flat(s.At, p); _up.TryGetValue(s.id, out var c); bool want = d < 160 && Stands(s); if (want && c == null) _up[s.id] = c = TreasureChest.Make(s); else if (!want && c != null) { UnityEngine.Object.Destroy(c.gameObject); _up.Remove(s.id); c = null; }
                    if (c != null) c.Open = Opened(s);
                    // two bleached sticks, crossed: all that marks the place in the ground
                    _signs.TryGetValue(s.id, out var g); want = d < 60 && Buried(s) && !Town.Town.Blind && !NetGame.Headless; if (want && g == null) { g = ShipSmall.Model("cross"); if (g != null) { g.transform.SetParent(ShipBook.Hub.Root, false); g.transform.SetPositionAndRotation(Ground(s.At), Quaternion.Euler(0, s.id.Length * 67 % 360, 0)); _signs[s.id] = g; } } else if (!want && g != null) { UnityEngine.Object.Destroy(g); _signs.Remove(s.id); }
                }
            }
            if (Kitchen.Decides && HouseLayout.SaveEnabled && Time.timeSinceLevelLoad > _bottleAt) { _bottleAt = Time.timeSinceLevelLoad + 900; WashAshore(); }
        }
        internal static Vector3 Ground(Vector3 at) { if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return hit.point; return at; }
        /// <summary>The host: a bottle comes in with the tide somewhere, if fewer than four lie about. True if one did.</summary>
        internal static bool WashAshore()
        {
            if (!World.BigLand.There || Placed.All.Values.Count(p => p != null && p.catalogueId != null && p.catalogueId.StartsWith(ShipSmall.Bottle)) >= 4) return false; var from = Spots.Count > 0 && UnityEngine.Random.value < 0.6f ? Spots[UnityEngine.Random.Range(0, Spots.Count)].At : ShipHarbor.All.Count > 0 ? ShipHarbor.All[UnityEngine.Random.Range(0, ShipHarbor.All.Count)].At : Vector3.zero;
            for (int k = 0; k < 12; k++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2; for (float r = 10; r < 1600; r += 2f)
                {
                    float x = from.x + Mathf.Cos(a) * r, z = from.z + Mathf.Sin(a) * r, y = World.BigLand.At(x, z) - Ship.World_Sea; if (y < 0.12f || y > 0.55f) continue; if (Mathf.Abs(World.BigLand.At(x + 1, z) - World.BigLand.At(x - 1, z)) + Mathf.Abs(World.BigLand.At(x, z + 1) - World.BigLand.At(x, z - 1)) > 1.2f) break;
                    HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = ShipSmall.Bottle + UnityEngine.Random.Range(1000, 9999), present = true, pos = new Vector3(x, y + Ship.World_Sea + 0.02f, z), rot = Quaternion.Euler(0, a * 57, 0) }, true); return true;
                }
            }
            return false;
        }
    }

    /// <summary>A chest in its hole, or in the cave where somebody left it. Use opens it; its lid goes up slowly in every game.</summary>
    public class TreasureChest : MonoBehaviour, IUsable, IWorded
    {
        public string spot; public bool Open; Transform _lid, _fill; float _t; bool _set, _asked;
        public static TreasureChest Make(ShipTreasure.Spot s)
        {
            var go = new GameObject("chest " + s.id); go.transform.SetParent(ShipBook.Hub.Root, false); var at = ShipTreasure.Ground(s.At); go.transform.SetPositionAndRotation(at + Vector3.down * (s.Hidden ? 0 : 0.10f), Quaternion.Euler(0, Mathf.Abs(s.At.x * 13 + s.At.z * 7) % 360, 0)); var c = go.AddComponent<TreasureChest>(); c.spot = s.id;
            var b = go.AddComponent<BoxCollider>(); b.center = new Vector3(0, 0.33f, 0); b.size = new Vector3(0.95f, 0.66f, 0.6f); var m = ShipSmall.Model("chest"); if (m != null) { m.transform.SetParent(go.transform, false); foreach (var t in m.GetComponentsInChildren<Transform>(true)) { if (t.name == "lid") c._lid = t; if (t.name == "fill") c._fill = t; } if (!s.Hidden) { var hole = ShipSmall.Model("dirt"); if (hole != null) { hole.transform.SetParent(go.transform, false); hole.transform.localPosition = new Vector3(0, 0.08f, -0.55f); } } } return c;
        }
        void Update()
        {
            using var tookHere = Hitches.Took("treasure");
            if (!_set) { _set = true; _t = Open ? 1 : 0; Turn(); } float to = Open ? 1 : 0; if (_t == to) return; _t = Mathf.MoveTowards(_t, to, Time.deltaTime / 1.4f); Turn();
        }
        void Turn() { if (_lid != null) _lid.localRotation = Quaternion.Euler(-105f * Mathf.SmoothStep(0, 1, _t), 0, 0); if (_fill != null && _t >= 1 && _fill.gameObject.activeSelf) Invoke(nameof(Emptied), 5f); }
        void Emptied() { if (_fill != null) _fill.gameObject.SetActive(false); }
        public string Word(FirstPersonController me) => Open ? null : "open the chest";
        public void Use(FirstPersonController by)
        {
            if (Open || _asked) return; _asked = true; ShipAsk.Send("chest", new JObject { ["spot"] = spot }, (ok, said) => { _asked = false; if (by != null) by.LastUseSaid = said; if (ok) Games.Sounds.Play("gate", transform.position, 0.4f, 0.8f); if (!NetGame.Headless) UI.Toasts.Say(ok ? "coin" : "star", said, "chest"); });
        }
    }
}
