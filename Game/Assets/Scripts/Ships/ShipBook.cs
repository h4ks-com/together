using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using LiteNetLib.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The book of ships: whose they are, how they look, what they carry, where they lie. The room's host keeps it (ships.json, never in a test), tells
    /// everybody, and lets nobody else write in it; in a friend's room their ships are there and mine lie at home. An owner is known by name, as in the bank.</summary>
    public static class ShipBook
    {
        /// <summary>What a harbor has too much or too little of, of one good: 0 as ever, above 0 it is sated and pays less.</summary>
        public class Stock { public float much; public double at; }
        public class Page
        {
            public List<ShipState> ships = new List<ShipState>(); public int next = 1;
            public Dictionary<string, Stock> market = new Dictionary<string, Stock>();
            /// <summary>Treasure dug up, by spot, and when (the room's clock); where bottles lie.</summary>
            public Dictionary<string, double> dug = new Dictionary<string, double>();
            /// <summary>Ship parts found in chests, by the finder's name in small letters: "figurehead:dragon".</summary>
            public Dictionary<string, List<string>> finds = new Dictionary<string, List<string>>();
        }
        static Page _page; static bool _guest;
        internal static Page Now => _page ?? (_page = Load());

        public static IEnumerable<ShipState> All => Now.ships;
        public static List<ShipState> Mine(string owner) => Now.ships.Where(s => !string.IsNullOrEmpty(owner) && Same(s.owner, owner)).ToList();
        public static ShipState Of(string key) => key == null ? null : Now.ships.Find(s => s.key == key);
        public static bool Same(string a, string b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        public static string Me => NetGame.Instance != null ? NetGame.Instance.playerName : "Player";
        /// <summary>May this one order things about her (furnish her, sell her cargo)? Her owner, and whoever they are married to and live with.</summary>
        public static bool May(ShipState s, string who) => s != null && !string.IsNullOrEmpty(s.owner) && (Same(s.owner, who) || Mate(s.owner, who));
        static bool Mate(string a, string b) { try { var w = Wallet.PartnerOf(a); return w != null && Same(w, b); } catch (Exception) { return false; } }
        /// <summary>Somebody's ship has changed in the book (in every game).</summary>
        public static event Action<ShipState> Told;

        // ------------------------------------------------------------------ on this computer

        static string FilePath => Path.Combine(Application.persistentDataPath, "ships.json");
        static Page Load()
        {
            Page p = null; try { if (HouseLayout.SaveEnabled && File.Exists(FilePath)) p = JsonConvert.DeserializeObject<Page>(File.ReadAllText(FilePath)); }
            catch (Exception e)
            {
                // (never written over by an empty book: what couldn't be read is kept beside it)
                Debug.LogWarning("[Ships] couldn't read the book of ships: " + e.Message); try { File.Copy(FilePath, FilePath + ".unread", true); } catch (Exception) { }
            }
            p = p ?? new Page(); p.ships = p.ships ?? new List<ShipState>(); p.market = p.market ?? new Dictionary<string, Stock>(); p.dug = p.dug ?? new Dictionary<string, double>(); p.finds = p.finds ?? new Dictionary<string, List<string>>(); p.ships.RemoveAll(s => s == null || string.IsNullOrEmpty(s.key)); foreach (var s in p.ships) Whole(s); return p;
        }
        static void Whole(ShipState s)
        {
            s.look = s.look ?? new ShipLook(); s.look.guns = s.look.guns ?? new Dictionary<string, string>(); s.look.more = s.look.more ?? new Dictionary<string, string>(); s.cargo = s.cargo ?? new List<ShipState.Cargo>(); s.dust = s.dust ?? new List<string>(); s.holes = s.holes ?? new List<string>(); s.patched = s.patched ?? new List<string>();
            s.fallen = s.fallen ?? new List<string>(); s.torn = s.torn ?? new Dictionary<string, float>(); s.things = s.things ?? new List<string>(); s.spares = s.spares ?? new Dictionary<string, int>(); s.stowed = s.stowed ?? new List<string>();
        }
        static float _saveAt = -1;
        public static void SaveSoon(float within = 1f) { if (_guest) return; float t = Time.unscaledTime + within; if (_saveAt < 0 || t < _saveAt) _saveAt = t; }
        internal static void Save()
        {
            _saveAt = -1; if (_guest || !HouseLayout.SaveEnabled || _page == null) return;
            using var savingHere = Hitches.Took("saving", "the ships"); try
            {
                var keep = new Page { ships = _page.ships.Where(s => !string.IsNullOrEmpty(s.owner)).ToList(), next = _page.next, market = _page.market, dug = _page.dug, finds = _page.finds }; string tmp = FilePath + ".new"; File.WriteAllText(tmp, JsonConvert.SerializeObject(keep, Formatting.Indented));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch (Exception e) { Debug.LogWarning("[Ships] couldn't save the book of ships: " + e.Message); }
        }

        // ------------------------------------------------------------------ changes (the host's game)

        /// <summary>A new ship at a harbor's berth. owner "": a merchant (never saved).</summary>
        public static ShipState New(string plan, string owner, string harbor)
        {
            if (!Kitchen.Decides || ShipPlan.Get(plan) == null) return null;
            var s = new ShipState { key = "ship:" + (string.IsNullOrEmpty(owner) ? "m" : "") + Now.next++ + "_" + UnityEngine.Random.Range(1000, 9999), plan = plan, owner = owner ?? "", harbor = harbor }; Berth(s, harbor); ShipRooms.Beds(s); Now.ships.Add(s); Ship.Make(s, Hub.Root); Changed(s); Debug.Log($"[Ships] new {plan} {s.key} for {(s.owner == "" ? "nobody (a merchant)" : s.owner)} at {harbor}"); return s;
        }
        /// <summary>Something in her state was changed: everybody is told, and it is saved.</summary>
        public static void Changed(ShipState s)
        {
            if (s == null || !Kitchen.Decides || _hush) return; Tell(s); if (!string.IsNullOrEmpty(s.owner)) SaveSoon(); Here(s);
        }
        static bool _hush;
        /// <summary>Many changes to her at once (32 chess pieces), told as one.</summary>
        public static void AtOnce(ShipState s, Action what) { _hush = true; try { what(); } finally { _hush = false; } Changed(s); }
        /// <summary>Taken apart and put up again where the book has her (she went down, she was moved to another harbor).</summary>
        public static void Remake(ShipState s)
        {
            if (s == null || !Kitchen.Decides) return; Unmake(s.key); Ship.Make(s, Hub.Root); Changed(s); Ship.Say(73, s.key);
        }
        public static void Remove(ShipState s) { if (s == null || !Kitchen.Decides) return; Now.ships.Remove(s); Unmake(s.key); Ship.Say(74, s.key); SaveSoon(); }
        static void Unmake(string key) { var ship = Ship.Of(key); if (ship == null) return; ShipRooms.Leaving(ship); UnityEngine.Object.DestroyImmediate(ship.gameObject); }
        /// <summary>Back at her dock, whole and dry, the cargo lost (she sank).</summary>
        public static void Home(ShipState s, bool lost = true)
        {
            if (s == null || !Kitchen.Decides) return; var at = Ship.Of(s.key); var p = at != null ? at.transform.position : new Vector3(s.x, 0, s.z);
            string to = s.harbor ?? s.look.more.GetValueOrDefault("home") ?? ShipHarbor.Nearest(p)?.id; if (lost) { s.cargo.Clear(); s.water = 0; s.hull = 1; s.holes.Clear(); s.patched.Clear(); s.torn.Clear(); s.fallen.Clear(); }
            s.sunk = false; s.anchored = true; Berth(s, to); Remake(s);
        }
        static void Berth(ShipState s, string harbor)
        {
            var h = ShipHarbor.Of(harbor) ?? ShipHarbor.All.FirstOrDefault(); s.harbor = h?.id; s.anchored = true; if (h == null) return; float need = ShipPlan.Get(s.plan)?.length ?? 30; var b = h.Free(need, s.key); s.x = b.at.x; s.z = b.at.z; s.yaw = b.yaw;
        }
        /// <summary>The bank's name for somebody has changed: so has the book's.</summary>
        public static void Rename(string from, string to) { if (!Kitchen.Decides) return; foreach (var s in Now.ships.Where(q => Same(q.owner, from)).ToList()) { s.owner = to; Changed(s); } }
        /// <summary>In this game: whatever shows something of her looks again.</summary>
        static void Here(ShipState s) { var ship = Ship.Of(s.key); if (ship != null) ship.StateTold(); try { Told?.Invoke(s); } catch (Exception e) { Debug.LogException(e); } Together.Phone.PhoneHub.Instance?.Changed(); }

        // ------------------------------------------------------------------ between the games: 70 a ship, 71 a guest asks for all, 72 the market, 73 put up again, 74 gone

        static byte[] Pack(object o)
        {
            using (var m = new MemoryStream()) { using (var z = new GZipStream(m, System.IO.Compression.CompressionLevel.Fastest)) { var b = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(o)); z.Write(b, 0, b.Length); } return m.ToArray(); }
        }
        static string Unpack(NetDataReader r)
        {
            int n = r.GetInt(); if (n <= 0 || n > r.AvailableBytes) return null; var b = new byte[n]; r.GetBytes(b, n);
            using (var z = new GZipStream(new MemoryStream(b), CompressionMode.Decompress)) using (var o = new MemoryStream()) { var buf = new byte[8192]; int k; while ((k = z.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, k); if (o.Length > 4000000) return null; } return Encoding.UTF8.GetString(o.ToArray()); }
        }
        static void Put(NetDataWriter w, object o) { var b = Pack(o); w.Put(b.Length); w.Put(b, 0, b.Length); }
        static void Tell(ShipState s) => Ship.Say(70, s.key, w => Put(w, s));
        internal static void TellMarket() => Ship.Say(72, "", w => { Put(w, Now.market); Put(w, Now.dug); Put(w, Now.finds); });
        static readonly JsonSerializerSettings Over = new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace };

        static void HeardShip(byte from, string key, NetDataReader r)
        {
            if (Kitchen.Decides || from != RelayProtocol.HostId) return; string j = Unpack(r); if (j == null) return; _guest = true; var s = Of(key);
            if (s == null) { s = JsonConvert.DeserializeObject<ShipState>(j); if (s == null) return; Whole(s); Now.ships.Add(s); } else { JsonConvert.PopulateObject(j, s, Over); Whole(s); }
            if (Ship.Of(key) == null) Ship.Make(s, Hub.Root); Here(s);
        }
        internal static void Ears()
        {
            Ship.Ears[70] = HeardShip;
            Ship.Ears[71] = (from, _, r) => { if (!Kitchen.Decides) return; foreach (var s in Now.ships) { Where(s); Tell(s); } TellMarket(); };
            Ship.Ears[72] = (from, _, r) => { if (Kitchen.Decides || from != RelayProtocol.HostId) return; Now.market = JsonConvert.DeserializeObject<Dictionary<string, Stock>>(Unpack(r) ?? "{}"); Now.dug = JsonConvert.DeserializeObject<Dictionary<string, double>>(Unpack(r) ?? "{}"); Now.finds = JsonConvert.DeserializeObject<Dictionary<string, List<string>>>(Unpack(r) ?? "{}"); };
            Ship.Ears[73] = (from, key, r) => { if (Kitchen.Decides || from != RelayProtocol.HostId) return; var s = Of(key); if (s == null) return; Unmake(key); Ship.Make(s, Hub.Root); Here(s); };
            Ship.Ears[74] = (from, key, r) => { if (Kitchen.Decides || from != RelayProtocol.HostId) return; Now.ships.RemoveAll(q => q.key == key); Unmake(key); };
            ShipAsk.Ears();
        }
        /// <summary>Where she really lies now goes into the book.</summary>
        static bool Where(ShipState s)
        {
            var ship = Ship.Of(s.key); if (ship == null || s.sunk) return false; var p = ship.transform.position; if (Mathf.Abs(p.x - s.x) + Mathf.Abs(p.z - s.z) < 0.5f && Mathf.Abs(Mathf.DeltaAngle(ship.Yaw, s.yaw)) < 2f) return false; s.x = p.x; s.z = p.z; s.yaw = ship.Yaw; return true;
        }

        /// <summary>What runs all along: the book's ships put up, the file, the harbors, the buried treasure.</summary>
        public class Hub : MonoBehaviour
        {
            static Hub _one; public static Transform Root => _one != null ? _one.transform : null;
            public static Hub One => _one;
            bool _up, _wasGuest; int _room; float _next, _askAt, _where; readonly HashSet<string> _failed = new HashSet<string>();
            internal static void Ensure() { if (_one != null) return; _one = new GameObject("Ships").AddComponent<Hub>(); if (ShipTradeTest.On) _one.gameObject.AddComponent<ShipTradeTest>(); }
            void Awake() { _one = this; Ears(); ShipTrade.Register(); ShipTreasure.Register(); Shipyard.Register(); ShipRooms.Register(); ShipPictures.Register(); }
            void OnDestroy() { if (_one == this) _one = null; if (_saveAt > 0) Save(); }
            void OnApplicationQuit() { if (!_guest && _page != null) { foreach (var s in _page.ships) Where(s); Save(); } }
            /// <summary>The land and the water are there: ships can lie on it.</summary>
            static bool Ready => Together.Town.Town.Ready || !World.BigLand.There;
            void Update()
            {
                using var tookHere = Hitches.Took("ship book");
                float t = Time.unscaledTime; bool guest = !Kitchen.Decides;
                if (guest != _wasGuest)
                {
                    // into a friend's room, or back home: the ships there are other ships
                    if (guest) { if (!_guest) { foreach (var s in Now.ships) Where(s); Save(); } Clear(); _page = new Page(); _guest = true; _askAt = 0; }
                    else { Clear(); _page = null; _guest = false; _up = false; }
                    _wasGuest = guest;
                }
                if (guest) { if (t > _askAt && NetGame.Instance != null && NetGame.Instance.InRoom) { _askAt = t + (Now.ships.Count == 0 ? 6f : 45f); Ship.Say(71, ""); } }
                else if (!_up && Ready && Time.timeSinceLevelLoad > 2f) { _up = true; StartCoroutine(PutUp()); }
                if (t < _next) { ShipTrade.Tick(); return; } _next = t + 0.5f;
                if (_saveAt > 0 && t > _saveAt) Save();
                if (!guest && t > _where) { _where = t + 10f; bool moved = false; foreach (var s in Now.ships) if (!string.IsNullOrEmpty(s.owner)) moved |= Where(s); if (moved) SaveSoon(20f); }
                ShipHarbor.Tick(); ShipTreasure.Tick();
            }
            void Clear() { foreach (var s in Ship.All.ToList()) if (s != null) Unmake(s.key); }
            System.Collections.IEnumerator PutUp()
            {
                foreach (var s in Now.ships.ToList())
                {
                    if (Ship.Of(s.key) != null || ShipPlan.Get(s.plan) == null) continue; ShipRooms.Beds(s); if (s.sunk) Berth(s, s.harbor);
                    // (she can't lie on land: the coast was made over, or she came down there)
                    if (World.BigLand.There && World.BigLand.At(s.x, s.z) > Ship.World_Sea - 1.5f) { Debug.Log($"[Ships] {s.key} would lie on land: back to a berth"); Berth(s, s.harbor ?? ShipHarbor.Nearest(new Vector3(s.x, 0, s.z))?.id); }
                    Ship.Make(s, transform); Here(s); yield return null;
                }
                Debug.Log($"[Ships] {Now.ships.Count} ships in the book");
            }
        }
    }

    /// <summary>What a player asks of the host about ships, trade and treasure, and the answer: at once where this game decides, else over the net (75 asks, 76 answers).</summary>
    public static class ShipAsk
    {
        /// <summary>what -> (who asks, the id of their game or 255, what exactly) -> done?, in words.</summary>
        public static readonly Dictionary<string, Func<string, byte, JObject, (bool ok, string said)>> On = new Dictionary<string, Func<string, byte, JObject, (bool, string)>>();
        static readonly Dictionary<int, (Action<bool, string> then, float until)> _wait = new Dictionary<int, (Action<bool, string>, float)>(); static int _n;
        /// <summary>For answers that say more than words (a chest's contents): set by whoever answers, sent along.</summary>
        internal static JObject More; public static JObject Got { get; private set; }

        public static void Send(string what, JObject a, Action<bool, string> then = null)
        {
            a = a ?? new JObject(); if (Kitchen.Decides) { More = null; var (ok, said) = Do(what, ShipBook.Me, 255, a); Got = More; then?.Invoke(ok, said); if (then == null) Say(said); return; }
            foreach (var old in _wait.Where(q => q.Value.until < Time.unscaledTime).Select(q => q.Key).ToList()) { var w = _wait[old]; _wait.Remove(old); w.then?.Invoke(false, "The host's game didn't answer."); }
            int id = ++_n; _wait[id] = (then ?? ((_, s) => Say(s)), Time.unscaledTime + 10f); string j = a.ToString(Formatting.None); Ship.Say(75, what, w => { w.Put(id); w.Put(j); });
        }
        public static void Say(string s) { if (!string.IsNullOrEmpty(s) && !NetGame.Headless) UI.Toasts.Say("coin", s, "ships"); }
        public static (bool ok, string said) Do(string what, string who, byte from, JObject a)
        {
            if (!On.TryGetValue(what, out var f)) return (false, "Nobody here knows how to do that."); try { var r = f(who, from, a); Debug.Log($"[Ships] {who}: {what} {a.ToString(Formatting.None)} -> {(r.ok ? "done" : "no")}: {r.said}"); return r; } catch (Exception e) { Debug.LogException(e); return (false, "That went wrong. Nothing was taken from you."); }
        }
        internal static void Ears()
        {
            Ship.Ears[75] = (from, what, r) =>
            {
                if (!Kitchen.Decides) return; int id = r.GetInt(); string j = r.GetString(); JObject a; try { a = JObject.Parse(j); } catch (Exception) { return; } More = null; string who = NetGame.Instance?.NameOf(from); if (who == null) return; var (ok, said) = Do(what, who, from, a); string more = More?.ToString(Formatting.None) ?? "";
                Ship.Say(76, what, w => { w.Put(from); w.Put(id); w.Put(ok); w.Put(said ?? ""); w.Put(more); });
            };
            Ship.Ears[76] = (from, what, r) =>
            {
                if (from != RelayProtocol.HostId || NetGame.Instance == null || r.GetByte() != NetGame.Instance.MyId) return; int id = r.GetInt(); bool ok = r.GetBool(); string said = r.GetString(), more = r.GetString(); if (!_wait.TryGetValue(id, out var w)) return; _wait.Remove(id); Got = more.Length > 0 ? JObject.Parse(more) : null; w.then?.Invoke(ok, said);
            };
        }
        public static string S(this JObject a, string k) => (string)a[k]; public static int I(this JObject a, string k) => (int?)a[k] ?? 0; public static float F(this JObject a, string k) => (float?)a[k] ?? 0f;
    }
}
