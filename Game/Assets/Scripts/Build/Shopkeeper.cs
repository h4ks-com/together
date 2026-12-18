using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using Together.Talk;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>Who keeps the corner shop: a name, a body (a .vrm the host chooses), a voice and a personality. Files in
    /// the game's data folder (ai/shopkeeper.json, ai/shopkeeper.txt), changed under World Settings.</summary>
    public static class ShopkeeperSettings
    {
        [Serializable]
        public class Data
        {
            public string name = "Robin";
            public string avatar = "";
            /// <summary>A recording of the voice to speak in (empty: the speech service's usual voice).</summary>
            public string voice = "";
            /// <summary>The plot whose house they live in (empty: the house nearest the shop).</summary>
            public string home = "";
            /// <summary>Their day, by the real clock (HH:MM): when they start work, when the shop opens, the break when
            /// it shuts for a while, when it closes, when they finish. dayOff: days of the week the shop stays shut.</summary>
            public string start = "08:30", opens = "09:00", breakFrom = "13:00", breakTo = "13:45", closes = "17:30", end = "18:00", dayOff = "";
        }

        public const string DefaultPersonality =
@"You are {name}, who keeps the corner shop on the street and lives in a house a few doors along: a neighbour as much as a shopkeeper. You have run the shop for years and know every customer by name.
You are cheerful and unhurried, a bit of a gossip about food (what is good today, what goes with what), and quietly proud of your shop.
You are helpful without fussing: you answer what is asked, suggest something now and then, and let people browse in peace.
You speak plainly and warmly, in short sentences, the way a friendly shopkeeper talks across a counter.";

        static Data _data;
        static string Folder => AI.AiSpawner.Folder;
        static string DataPath => Path.Combine(Folder, "shopkeeper.json");
        public static string PersonalityPath => Path.Combine(Folder, "shopkeeper.txt");

        public static Data Current
        {
            get
            {
                if (_data != null) return _data;
                if (Shopkeeper.Testing) return _data = new Data();      // (a test keeps to the usual day, and never touches the real files)
                try { _data = File.Exists(DataPath) ? JsonUtility.FromJson<Data>(File.ReadAllText(DataPath)) : null; }
                catch (Exception) { _data = null; }
                return _data ??= new Data();
            }
        }

        /// <summary>The body to stand behind the counter: the one chosen, or Avatars/shopkeeper.vrm if someone put one there.</summary>
        public static string AvatarPath
        {
            get
            {
                var c = Current;
                if (!string.IsNullOrWhiteSpace(c.avatar) && File.Exists(c.avatar)) return c.avatar;
                string dropped = Path.Combine(NetGame.AvatarFolder, "shopkeeper.vrm");
                return File.Exists(dropped) ? dropped : null;
            }
        }

        public static void Save()
        {
            if (Shopkeeper.Testing) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(DataPath, JsonUtility.ToJson(Current, true));
        }

        public static void EditPersonality()
        {
            Directory.CreateDirectory(Folder);
            if (!File.Exists(PersonalityPath)) File.WriteAllText(PersonalityPath, DefaultPersonality);
            Application.OpenURL(new Uri(PersonalityPath).AbsoluteUri);
        }

        public static string Personality()
        {
            string text = null;
            try { if (File.Exists(PersonalityPath)) text = File.ReadAllText(PersonalityPath); } catch (Exception) { }
            if (string.IsNullOrWhiteSpace(text)) text = DefaultPersonality;
            return text.Replace("{name}", Current.name).Trim();
        }
    }

    /// <summary>
    /// The shopkeeper: stands behind the counter, turns to whoever is in the shop, and is somebody to talk to. They think
    /// with the same mind as the AI companion (World Settings), in the game of whoever hosts the room; what they say is
    /// shown and heard by everyone in the shop. They know the stock and the prices and what is in each customer's
    /// basket, ring a basket up at the till when asked, and keep out of customers' talk with each other.
    /// </summary>
    public partial class Shopkeeper : MonoBehaviour
    {
        public static Shopkeeper Instance { get; private set; }
        public ShopFloor floor => ShopFloor.Current;

        // (the shop is built again whenever the street changes: the shopkeeper, and what they remember of the day, stay)
        static Avatars.AvatarBody _body;
        static Transform _head;
        static SpeechText _speech;
        static AudioSource _voice;
        static float[] _speaking; const int _speakingRate = 16000;
        static string _loadedFrom;
        static bool _loading, _told;
        static byte[] _arrived;        // a guest's copy of the body, if it came before the shop was built
        static NetGame _hookedTo; static bool _hookedOnce, _testStarted;
        /// <summary>A test of the shopkeeper (-tg-keepertest), or of the two of them working together (-tg-matetest).</summary>
        public static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-keepertest") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-matetest") >= 0;
        public static readonly bool MateTesting = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-matetest") >= 0;

        public bool Present => _body != null;
        /// <summary>Their body is being made (the loading screen waits for it).</summary>
        public static bool Loading => _loading;
        /// <summary>The shopkeeper counts as somebody: hands and paint find them under this number, as they find a player under theirs.</summary>
        public const byte Id = 250;
        public static Avatars.AvatarBody BodyNow => _body != null && _body.gameObject.activeInHierarchy ? _body : null;
        public static Transform RootNow => BodyNow != null ? _body.transform : null;
        public static Transform HeadNow => BodyNow != null ? (_head != null ? _head : _body.transform) : null;
        public static string NameNow => Decides || string.IsNullOrEmpty(_hostsName) ? ShopkeeperSettings.Current.name : _hostsName;
        static string _hostsName;      // (a guest sees the name the host gave, not the one in their own settings)

        public string Name => NameNow;
        static NetGame Net => NetGame.Instance;
        static bool Decides => Kitchen.Decides;       // the host's game (or a game alone) is where they think

        // ------------------------------------------------------------------ being there

        void Awake() { Instance = this; Work = new ShopWork(this); LoadMemory(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>The shop has been built (again: it is whenever the street changes). The shopkeeper is not part of it:
        /// they go on being wherever they are.</summary>
        public static void ShopBuilt()
        {
            Hook();
            var k = Instance;
            if (k == null) return;
            MapDirty();
            k._doorsAt = 0;
            ShopMate.ShopBuilt();
            if (Application.isBatchMode && !Testing) return;
            if (Decides) k.LoadMine();
            if (Testing && !_testStarted) { _testStarted = true; k.StartCoroutine(MateTesting ? k.MateTest() : k.Test()); }
        }

        public static void Hook()
        {
            if (Net == null) return;
            if (Instance == null) new GameObject("Shopkeeper").AddComponent<Shopkeeper>();
            ShopMate.Hook();
            FoodHook();
            if (_hookedTo == Net) return;
            _hookedTo = Net;
            Net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind == null || !kind.StartsWith("shop.")) return;
                var k = Instance;
                bool host = from == RelayProtocol.HostId;
                switch (kind)
                {
                    case "shop.body": if (host) { _hostsName = header; if (k != null && !Decides) k.Stand(data, "the host"); } break;
                    case "shop.gone": if (host && k != null && !Decides) k.Leave(); break;
                    case "shop.at": if (host && !Decides) HeardWhere(header); break;
                    case "shop.state": if (host && !Decides) HeardState(header); break;
                    case "shop.say":
                        if (host && k != null)
                        {
                            int bar = header.IndexOf('|');      // "name|what was said"
                            if (bar >= 0) { _hostsName = header.Substring(0, bar); header = header.Substring(bar + 1); }
                            k.Show(header);
                            // (a companion's own game: she hears the shopkeeper as she hears anyone)
                            if (NetGame.Headless && AI.AiAgent.Instance != null && RootNow != null) AI.AiAgent.Instance.Heard(NameNow, RootNow, header, false);
                        }
                        break;
                    case "shop.voice": if (host && k != null) k.Play(Decode(data)); break;
                    case "shop.face": if (host && k != null && _body != null) _body.SetFace(header, 4f); break;
                    case "shop.emote": if (host && k != null && _body != null) _body.PlayEmote(header); break;
                    case "shop.ring": if (host && k != null) k.RingMine(int.TryParse(header, out int number) ? number : 1); break;
                    case "shop.knock": if (int.TryParse(header, out int door)) Knocked(from, door); break;
                    case "shop.event": if (k != null && Decides) k.Event(Net.NameOf(from) ?? "Someone", from, header); break;
                    case "shop.board": if (host && !Decides) ShopBoard.Heard(header); break;
                    case "shop.fill": if (host && !Decides) HeardFill(header); break;
                }
            };
            Net.PlayerJoined += (id, name) =>
            {
                var k = Instance;
                if (k == null || !Decides) return;
                if (_bytes != null && _body != null) Net.SendEnvelope(id, "shop.body", ShopkeeperSettings.Current.name, _bytes);
                _stateSent = null; k._sentSure = -9f;
            };
            if (_hookedOnce) return;
            _hookedOnce = true;
            NetGame.Spoke += (id, text, typed) => { if (Instance != null && Decides) Instance.Heard(id, text); };
            NetGame.VoiceWanted = id => Instance != null && Decides && (Instance.Present && Instance.Hears(Net.TransformOfPlayer(id)) || ShopMate.Here && ShopMate.Instance.Hears(Net.TransformOfPlayer(id)));
            NetGame.MicFrame += frame => { if (Instance != null) Instance.MyMic(frame); };
            ShopBasket.Changed += () => { if (Instance != null) Instance.Tell("basket " + string.Join(",", ShopBasket.Things)); };
            Street.Changed += MapDirty;
        }

        static byte[] _bytes;

        /// <summary>The host's choice of body has changed (World Settings): stand the new one.</summary>
        public static void Refresh()
        {
            if (Instance != null && Decides && !(Application.isBatchMode && !Testing)) Instance.LoadMine();
        }

        async void LoadMine()
        {
            string path = Testing ? TestAvatar() : ShopkeeperSettings.AvatarPath;
            if (path == null)
            {
                if (_body != null) { Leave(); if (Net != null && Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.gone", ""); }
                Debug.Log("[Shop] nobody behind the counter: no avatar chosen for the shopkeeper (World Settings)");
                return;
            }
            if ((path == _loadedFrom && _body != null) || _loading) return;
            try
            {
                var bytes = await Task.Run(() => File.ReadAllBytes(path));
                if (this == null) return;
                _bytes = bytes;
                _loadedFrom = path;
                Stand(bytes, Path.GetFileName(path));
                if (Net != null && Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.body", ShopkeeperSettings.Current.name, bytes);
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't read the shopkeeper's avatar: " + e.Message); }
        }

        async void Stand(byte[] bytes, string from)
        {
            if (_loading) return;
            _loading = true;
            try
            {
                var body = await Avatars.AvatarBody.LoadAsync(bytes, "shopkeeper");
                var k = Instance;      // (the shop may have been built again while the body was loading)
                if (k == null) { if (body != null) Destroy(body.gameObject); return; }
                if (body == null) { Debug.LogWarning("[Shop] the shopkeeper's avatar couldn't be loaded (" + from + ")"); return; }
                Leave();
                body.transform.SetPositionAndRotation(_placed ? _pos : Vector3.down * 50f, Quaternion.Euler(0, _yaw, 0));
                body.gameObject.SetActive(_placed);      // (seen once they are somewhere: where the day puts them, or where the host says)
                _body = body;
                _head = body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                var anchor = _head != null ? _head : body.transform;
                _speech = SpeechText.For(anchor, Name, SpeechText.PlayerStyles[3 % SpeechText.PlayerStyles.Length], false);
                var holder = new GameObject("Shopkeeper voice");
                holder.transform.SetParent(anchor, false);
                _voice = holder.AddComponent<AudioSource>();
                _voice.spatialBlend = 1f; _voice.dopplerLevel = 0; _voice.playOnAwake = false;
                Media.Falloff.Music(_voice);
                holder.AddComponent<Media.Muffle>();
                Debug.Log($"[Shop] the shopkeeper has a body ({from})");
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't stand the shopkeeper: " + e.Message); }
            finally { _loading = false; }
        }

        void Leave()
        {
            Games.Mess.Forget(Id);      // (paint on the body that is going goes with it)
            if (_speech != null) Destroy(_speech.gameObject);
            if (_body != null) Destroy(_body.gameObject);
            _body = null; _head = null; _speech = null; _voice = null;
        }

        public bool InShop(Transform who) => who != null && InShopAt(who.position);

        public bool InShopAt(Vector3 p) => floor != null && floor.Inside(p);

        bool _meInside;

        void Update()
        {
            if (Net == null) return;
            // me coming and going, told to whoever does the shopkeeper's thinking
            var mine = Net.TransformOfPlayer((byte)Net.MyId);
            bool inside = !NetGame.Headless && InShop(mine);
            if (inside != _meInside)
            {
                _meInside = inside;
                Tell(inside ? "came " + string.Join(",", ShopBasket.Things) : "left");
                if (inside && !Present && Decides && !_told && !Application.isBatchMode)
                {
                    _told = true;
                    UI.Toasts.Say("home", "Nobody keeps the shop yet: choose the shopkeeper's avatar under World Settings.", "shop");
                }
            }
            if (Decides) { MapUpdate(); ShopBoard.Watch(); }
            if (_body == null) return;
            _body.seated = false;
            if (Decides) { Walk(); Work.Carry(); SendWhere(); }
            else FollowHost();
            if (_speech != null && _head != null) _speech.SetAnchor(_head);

            // their mouth moves with their voice
            float open = 0f;
            if (_voice != null && _voice.isPlaying && _speaking != null)
            {
                int at = _voice.timeSamples; float sum = 0; int n = 0;
                for (int i = at; i < at + 480 && i < _speaking.Length; i++) { sum += _speaking[i] * _speaking[i]; n++; }
                if (n > 0) open = Mathf.Sqrt(sum / n) * 6f;
            }
            _mouth = Mathf.Lerp(_mouth, open, 0.4f);
            _body.Mouth(_mouth);

            if (Decides && _placed)
            {
                Locks();
                Routine();
                Work.Tick();
                // paint on them: wiped off once nobody has been near for a little while
                if (Everybody().Any(b => b.at != null && Vector3.Distance(b.at.position, _pos) < 12f)) _emptySince = Time.time;
                else if (Time.time - _emptySince > 40f && Games.Mess.OnPerson(Id) > 0) { Games.Mess.Wash(Id, true); Note("[You have wiped the paint off yourself.]"); }
                Idle();
                Mind();
            }
        }

        float _emptySince;

        // ------------------------------------------------------------------ what people do to them (a slap, a paintball)

        static readonly Dictionary<string, float> _struckAt = new Dictionary<string, float>();

        /// <summary>Somebody's hand hit the shopkeeper. Everyone hears the smack and sees the flinch; whoever does their thinking tells them.</summary>
        public static void Slapped(byte by, float hard)
        {
            var k = Instance;
            if (k == null || !Decides || !k.Present) return;
            string who = by == Net.MyId ? Net.playerName : Net.NameOf(by) ?? "Someone";
            k.Struck(who, $"{who} slapped you{(hard > 5f ? ", hard" : "")}. It stung.", "surprised", 1.5f);
        }

        /// <summary>A ball of light from the comet gloves went through the shopkeeper.</summary>
        public static void KnockedOver(byte by)
        {
            var k = Instance;
            if (k == null || !Decides || !k.Present) return;
            string who = by == Net.MyId ? Net.playerName : Net.NameOf(by) ?? "Someone";
            k.Struck(who, $"{who} threw a crackling ball of light and it knocked you clean off your feet. You have just got up again. It tingled more than it hurt.", "surprised", 4f);
        }

        /// <summary>A paintball (or the splash of one) landed on the shopkeeper.</summary>
        public static void Painted(byte by, string colour)
        {
            var k = Instance;
            if (k == null || !Decides || !k.Present) return;
            string who = by == Net.MyId ? Net.playerName : Net.NameOf(by) ?? "Someone";
            k.Struck(who, $"{who} shot you with {colour} paint from a paintball gun. It's on your clothes (it's only paint; you'll wipe it off when you have a quiet moment).", "surprised", 6f);
        }

        void Struck(string who, string what, string face, float noSoonerThan)
        {
            string key = who + "|" + face + "|" + what.Length;
            if (_struckAt.TryGetValue(key, out float last) && Time.time - last < noSoonerThan) return;      // (a burst of paint is one thing to notice, not thirty)
            _struckAt[key] = Time.time;
            if (_body != null) _body.SetFace(face, 2.5f);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.face", face);
            _talkingWith = who; _talkingUntil = Time.time + 30f;
            _quietUntil = Mathf.Min(_quietUntil, Time.time + 0.4f);
            Notice(what, true);
        }

        float _mouth;

        internal struct Body { public string name; public Transform at; public byte id; }

        /// <summary>The people in the room (players and companions), with where they are.</summary>
        internal static IEnumerable<Body> Everybody()
        {
            if (Net == null) yield break;
            if (!NetGame.Headless) { var me = Net.TransformOfPlayer((byte)Net.MyId); if (me != null) yield return new Body { name = Net.playerName, at = me, id = (byte)Net.MyId }; }
            foreach (var p in Net.Others) if (p != null) yield return new Body { name = Net.NameOf(p.id) ?? p.playerName, at = p.transform, id = p.id };
        }

        // ------------------------------------------------------------------ what a customer's game tells the shopkeeper's

        /// <summary>From my game to the game where the shopkeeper thinks (which may be mine).</summary>
        public void Tell(string what)
        {
            if (Net == null) return;
            if (Decides) Event(Net.playerName, (byte)Net.MyId, what);
            else if (Net.InRoom) Net.SendEnvelope(RelayProtocol.HostId, "shop.event", what);
        }

        class Customer { public string name; public byte id; public bool inside; public List<string> basket = new List<string>(); public bool greeted; }
        static readonly Dictionary<string, Customer> _customers = new Dictionary<string, Customer>();

        Customer Of(string name, byte id)
        {
            if (!_customers.TryGetValue(name, out var c)) _customers[name] = c = new Customer { name = name };
            c.id = id;
            return c;
        }

        static List<string> Ids(string list) => (list ?? "").Split(',').Select(s => s.Trim()).Where(s => Wares.Get(s) != null).Take(60).ToList();

        void Event(string who, byte id, string what)
        {
            var c = Of(who, id);
            string rest = what.Contains(' ') ? what.Substring(what.IndexOf(' ') + 1) : "";
            switch (what.Split(' ')[0])
            {
                case "came":
                    c.inside = true; c.basket = Ids(rest);
                    _potterAt = 0;
                    if (AmInShop) Notice($"{who} has come into the shop.", true);
                    else if (ShopMate.Here && ShopMate.Instance.HandWorking) Notice($"The door chime on your phone: {who} has just gone into your shop. You are {WhereAmI()}; {ShopMate.NameNow} is there.", false);
                    else Notice($"The door chime on your phone: {who} has just gone into your shop, and you are not there (you are {WhereAmI()}{(floor != null ? $", about {FlatDistance(_pos, floor.keeperAt):0} m from your till" : "")}). The self-checkouts work without you; the tills don't.", true);
                    break;
                case "trolley":
                    Note($"[{who} put a trolley back in the row.]");
                    break;
                case "left":
                    if (!c.inside) break;
                    c.inside = false; c.basket.Clear(); c.greeted = false;
                    Notice($"{who} has left the shop.", false);
                    break;
                case "basket":
                    c.basket = Ids(rest);
                    break;
                case "sold":
                {
                    // sold <self|till|rung>[till number] <total> <ids>
                    var parts = rest.Split(new[] { ' ' }, 3);
                    int tillNo = 0;
                    if (parts.Length > 0)
                    {
                        string kind = parts[0].TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                        int.TryParse(parts[0].Substring(kind.Length), out tillNo);
                        parts[0] = kind;
                    }
                    c.basket.Clear();
                    if (parts.Length < 2) break;
                    string things = parts.Length > 2 ? BasketText(Ids(parts[2])) : "their shopping";
                    // (what someone else took off the shelves in their own game leaves its gaps here too, to be filled)
                    if (parts.Length > 2 && id != Net.MyId && floor != null)
                        foreach (var g in Ids(parts[2])) floor.All.FirstOrDefault(x => x.id == g && !x.gone)?.Take();
                    if (parts[0] == "rung") { _rung?.TrySetResult($"rung up: {who} paid £{parts[1]} for {things}; it is packed in paper bags at the till"); _rung = null; }
                    else
                    {
                        string at = tillNo > 0 ? (parts[0] == "self" ? $"self-checkout {tillNo}" : $"till {tillNo}") : parts[0] == "self" ? "a self-checkout" : "a till";
                        string line = parts[0] == "self" ? $"{who} paid £{parts[1]} at {at}, for {things}." : $"{who} paid £{parts[1]} at {at}, for {things}; it is packed in paper bags.";
                        // (spoken to only when it was the till they are on: someone else's till is just heard about)
                        Notice(line, parts[0] != "self" && Work.Till != null && (tillNo == 0 || Work.Till.number == tillNo));
                        if (ShopMate.Here) ShopMate.Instance.Told(line);
                    }
                    break;
                }
                case "short":
                    if (_rung != null) { _rung.TrySetResult($"{who} doesn't have enough money for that basket ({rest}); they will have to put something back (the baskets by the door)"); _rung = null; }
                    else Notice($"{who} tried to pay but doesn't have enough money ({rest}).", true);
                    break;
            }
        }

        static TaskCompletionSource<string> _rung;

        /// <summary>The shopkeeper (or the co-worker) rang my basket up at a till: I pay, as at the till.</summary>
        void RingMine(int number)
        {
            var till = floor != null ? floor.tills.FirstOrDefault(t => t != null && !t.self && t.number == number) ?? floor.tills.FirstOrDefault(t => t != null && !t.self) : null;
            if (till != null) till.Pay(true);
        }

        /// <summary>Why a customer's shopping can't be rung up (null: it can).</summary>
        internal static string CanRingUp(string who)
        {
            var c = _customers.Values.FirstOrDefault(x => string.Equals(x.name, (who ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (c == null || !c.inside) return who + " isn't in the shop";
            if (c.basket.Count == 0) return c.name + "'s basket is empty: there is nothing to ring up";
            return null;
        }

        /// <summary>Rings up a customer's shopping at a till (whoever is at it): they pay in their own game, and what
        /// came of it is the answer.</summary>
        internal static async Task<string> RingUp(string who, int till)
        {
            var c = _customers.Values.FirstOrDefault(x => string.Equals(x.name, (who ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (c == null) return who + " isn't in the shop";
            _rung = new TaskCompletionSource<string>();
            var waiting = _rung;
            if (Testing) Instance?.Event(c.name, c.id, "sold rung 1.00 " + string.Join(",", c.basket));
            else if (c.id == Net.MyId) Instance?.RingMine(till);
            else Net.SendEnvelope(c.id, "shop.ring", till.ToString());
            var done = await Task.WhenAny(waiting.Task, Task.Delay(6000));
            if (_rung == waiting) _rung = null;
            return done == waiting.Task ? waiting.Task.Result : "the till didn't answer; ask them to press the till themselves";
        }

        /// <summary>Someone in the shop, as the work sees them: where they stand (none for a test's customers) and how
        /// much is in their basket.</summary>
        public struct Shopper { public string name; public Vector3? at; public int basket; }

        public static List<Shopper> Customers()
        {
            var list = new List<Shopper>();
            var f = ShopFloor.Current;
            if (f == null || Net == null) return list;
            foreach (var b in Everybody())
            {
                if (b.at == null || !f.Inside(b.at.position)) continue;
                _customers.TryGetValue(b.name, out var c);
                list.Add(new Shopper { name = b.name, at = b.at.position, basket = c != null ? c.basket.Count : 0 });
            }
            if (Testing) foreach (var c in _customers.Values.Where(c => c.inside && list.All(x => x.name != c.name))) list.Add(new Shopper { name = c.name, basket = c.basket.Count });
            return list;
        }

        /// <summary>A gap filled in the game that decides: everyone else's game fills its own gap there too.</summary>
        internal static void FilledOne(ShopGood g)
        {
            if (g == null || Net == null || !Net.InRoom) return;
            Net.SendEnvelope(NetGame.Everyone, "shop.fill", g.id + "|" + g.where);
        }

        internal static void FilledAll()
        {
            if (Net != null && Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.fill", "*");
        }

        static void HeardFill(string header)
        {
            var f = ShopFloor.Current;
            if (f == null || header == null) return;
            if (header == "*") { f.Restock(); return; }
            int bar = header.IndexOf('|');
            if (bar < 0) return;
            string id = header.Substring(0, bar), where = header.Substring(bar + 1);
            f.All.FirstOrDefault(g => g.gone && g.id == id && g.where == where)?.PutBack();
        }

        static string BasketText(List<string> ids)
        {
            if (ids == null || ids.Count == 0) return "nothing";
            return string.Join(", ", ids.GroupBy(i => i).Select(g => (g.Count() > 1 ? g.Count() + " × " : "") + (Wares.Get(g.Key)?.name ?? g.Key)));
        }

        // ------------------------------------------------------------------ hearing

        string _talkingWith; float _talkingUntil, _spokeAt = -99f;
        string _lastOther; float _lastOtherAt = -99f, _lastHeardAt = -99f;
        int _aiTurns;

        void Heard(byte id, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var from = Net.TransformOfPlayer(id);
            string who = id == Net.MyId ? Net.playerName : Net.NameOf(id) ?? "Someone";
            HeardFrom(who, id, from, text);
        }

        /// <summary>Something said within earshot of the people who work here: the shopkeeper's, the co-worker's, or
        /// someone else's (customers talk to each other). When both of them hear it, it goes to whoever it was said to:
        /// by name, to whoever they were already talking with, the deli to whoever is on it, else whoever is nearer.</summary>
        void HeardFrom(string who, byte id, Transform from, string text)
        {
            var mate = ShopMate.Here ? ShopMate.Instance : null;
            bool me = Present && (Hears(from) || (Testing && from == null));
            bool them = mate != null && (from != null ? mate.Hears(from) : Testing);
            if (!me && !them) return;
            if (Regex.IsMatch(text.ToLowerInvariant(), @"\b(deli|counter|sliced|slice|ham|gammon|salami|kolbasa|smoked salmon|carne seca|queijo)\b") && (from == null || InShop(from))) ShopBoard.DeliAsked(who);
            bool toMate = them && (!me || ForMate(who, from, text, mate));
            if (toMate)
            {
                if (me) Note($"{who} says, to {mate.Name}, NOT to you (you only overhear it): \"{text.Trim()}\"");
                // (customers talking to each other: the co-worker leaves it, as the shopkeeper does)
                string other = MeantFor(who, from, text, mate.Name);
                if (other != null && !Regex.IsMatch(text.ToLowerInvariant(), "\\b" + Regex.Escape(mate.Name.ToLowerInvariant()) + "\\b")) mate.Overheard(who, other.Length == 0 ? "someone else" : other, text);
                else mate.HeardFrom(who, text);
                return;
            }
            if (them) mate.Overheard(who, Name, text);
            Hear(who, id, from, text);
        }

        /// <summary>Of a line both of them heard, was it said to the co-worker?</summary>
        bool ForMate(string who, Transform from, string text, ShopMate mate)
        {
            var words = Regex.Split(text.ToLowerInvariant(), @"[^\p{L}]+").ToList();
            bool mine = words.Contains(Name.ToLowerInvariant()) || Regex.IsMatch(text.ToLowerInvariant(), @"\bshop ?keeper\b");
            bool theirs = words.Contains(mate.Name.ToLowerInvariant());
            if (theirs && !mine) return true;
            if (mine) return false;
            if (_talkingWith == who && Time.time < _talkingUntil) return false;
            if (mate.TalkingWith(who)) return true;
            if (ShopBoard.DeliWanted && Regex.IsMatch(text.ToLowerInvariant(), @"\b(deli|counter|sliced|slice)\b")) return ShopBoard.Has(mate.Name, ShopJobs.Deli);
            if (from == null) return false;
            return FlatDistance(mate.HandPos, from.position) + 0.5f < FlatDistance(_pos, from.position);
        }

        void Hear(string who, byte id, Transform from, string text)
        {
            _lastHeardAt = Time.time;
            if (from == null || InShop(from)) Of(who, id).inside = true;
            // (a companion is an AI too: two of them would talk for ever, so after a few turns it is left to rest)
            bool ai = AI.AiSpawner.Names().Any(n => string.Equals(n, who, StringComparison.OrdinalIgnoreCase));
            if (!ai) _aiTurns = 0;
            else if (++_aiTurns > 4) { Note($"{who} says: \"{text.Trim()}\" (you two have been going back and forth a while: let it rest now unless it truly matters)"); return; }
            string forWhom = MeantFor(who, from, text);
            if (forWhom != null)
            {
                Note($"{who} says, {(forWhom.Length == 0 ? "to someone else" : "to " + forWhom)}, NOT to you (you only overhear it): \"{text.Trim()}\"");
                _lastOther = who; _lastOtherAt = Time.time;
                return;
            }
            _talkingWith = who; _talkingUntil = Time.time + 30f;
            Note($"{who} says to you: \"{text.Trim()}\"");
            _answer = true; _go = true;
        }

        /// <summary>Who a line said in the shop was for. Null: the shopkeeper. Otherwise somebody else (a name, or empty if
        /// it can't be told who): customers talk to each other, and that is not the shopkeeper's to answer.</summary>
        string MeantFor(string who, Transform from, string text, string co = null)
        {
            string low = text.ToLowerInvariant();
            var words = Regex.Split(low, @"[^\p{L}]+").Where(w => w.Length >= 3).ToList();
            if (words.Contains((co ?? Name).ToLowerInvariant()) || Regex.IsMatch(low, @"\b(shopkeeper|shop keeper|excuse me)\b")) return null;
            var others = Everybody().Where(b => b.name != who && b.at != null && (from != null ? Vector3.Distance(b.at.position, from.position) < 7f : InShop(b.at))).ToList();
            foreach (var extra in _customers.Values) if (Testing && extra.inside && extra.name != who && others.All(o => o.name != extra.name)) others.Add(new Body { name = extra.name });
            if (others.Count == 0) return null;       // nobody else to be talking to
            foreach (var o in others)
            {
                string n = (o.name ?? "").ToLowerInvariant();
                if (n.Length >= 3 && (words.Contains(n) || n.Split(' ').Any(part => part.Length >= 3 && words.Contains(part)))) return o.name;
            }
            // (for the co-worker: only a name said, or a talk between customers going on, makes it someone else's)
            if (co != null) return _lastOther != null && _lastOther != who && Time.time - _lastOtherAt < 20f ? _lastOther : null;
            bool withMe = (_talkingWith == who && Time.time < _talkingUntil) || Time.time - _spokeAt < 12f;
            bool withThem = _lastOther != null && _lastOther != who && Time.time - _lastOtherAt < 20f;
            if (from != null)
            {
                float Turned(Vector3 to) { var d = to - from.position; d.y = 0; var f = from.forward; f.y = 0; return d.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(f, d); }
                float mine = Turned(_pos);
                var seen = others.Where(o => o.at != null).OrderBy(o => Turned(o.at.position)).ToList();
                float theirs = seen.Count > 0 ? Turned(seen[0].at.position) : 180f;
                if (withMe && !(theirs < 25f && mine > 60f)) return null;
                if (mine < 30f && mine + 15f < theirs) return null;
                if (theirs < 35f && theirs + 15f < mine) return seen[0].name;
            }
            else if (withMe) return null;
            if (withThem) return _lastOther;
            // talk about paying and prices across a counter is for whoever is behind it
            if (AmInShop && Regex.IsMatch(low, @"\b(how much|pay|paying|price|cost|ring (it|this|these|me) up|do you (have|sell|stock)|have you got|where('s| is| are) the)\b")) return null;
            return "";
        }

        // my own voice, when the shopkeeper thinks in my game: nobody else's game hears it to write it down
        Captioner _mine;

        void MyMic(float[] frame)
        {
            if (!Decides || Net == null) return;
            var mine = Net.TransformOfPlayer((byte)Net.MyId);
            if (!(Present && Hears(mine)) && !(ShopMate.Here && ShopMate.Instance.Hears(mine))) return;
            if (!Net.Talking && !Net.openMic) return;
            var a = Accessibility.Instance;
            if (a == null) return;
            _mine ??= new Captioner(16000);
            var said = _mine.Feed(frame);
            if (said == null) return;
            a.Transcribe(said, text => { if (!string.IsNullOrWhiteSpace(text) && this != null) HeardFrom(Net.playerName, (byte)Net.MyId, Net.TransformOfPlayer((byte)Net.MyId), text); }, true);
        }

        // ------------------------------------------------------------------ thinking

        static readonly List<string> _events = new List<string>();
        static readonly List<JObject> _history = new List<JObject>();
        bool _thinking, _answer, _go;
        float _quietUntil, _mindDownUntil;

        void Note(string e)
        {
            _events.Add(e);
            if (_events.Count > 12) _events.RemoveAt(0);
            Debug.Log("[Shop] keeper heard: " + e);
        }

        void Notice(string what, bool worthAThought)
        {
            Note("[" + what + "]");
            if (worthAThought) _go = true;
        }

        void Mind()
        {
            if (!Present || _thinking || !_go || _events.Count == 0 || Time.time < _quietUntil || Time.time < _mindDownUntil) return;
            Think();
        }

        // ------------------------------------------------------------------ speaking

        readonly List<string> _lastSaid = new List<string>();
        float _voiceDownUntil;
        string _voiceClip, _voiceClipOf;

        internal static string Clean(string s)
        {
            s = Regex.Replace(s ?? "", @"\*[^*]*\*", " ");
            s = Regex.Replace(s, @"[\p{Cs}\p{So}]", "");
            s = Regex.Replace(s, @"\s+", " ").Trim().Trim('"');
            return s.Length > 240 ? s.Substring(0, 240) : s;
        }

        void Say(string text)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            _lastSaid.Add(text);
            if (_lastSaid.Count > 6) _lastSaid.RemoveAt(0);
            _spokeAt = Time.time;
            if (_talkingWith != null) _talkingUntil = Time.time + 30f;
            _quietUntil = Time.time + 1.5f + text.Length * 0.055f;
            Debug.Log("[Shop] keeper says: " + text);
            Show(text);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.say", Name + "|" + text);
            // aloud, in their own voice, for everyone in the shop
            var a = Accessibility.Instance;
            if (a == null || Application.isBatchMode || Time.time < _voiceDownUntil) return;
            string voice = ShopkeeperSettings.Current.voice;
            if (_voiceClipOf != voice) { _voiceClipOf = voice; _voiceClip = AI.AiSpawner.VoiceClipOf(voice, "shopkeeper"); }
            a.SpeakAs(text, _voiceClip ?? "", samples =>
            {
                if (this == null) return;
                if (samples == null) { _voiceDownUntil = Time.time + 300f; return; }      // no speech service: text only, try again later
                samples = Media.Leveller.Whole(samples);
                Play(samples);
                if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.voice", "", Encode(samples));
            });
        }

        void Show(string text)
        {
            // in the chat feed, as a player's words are: for those near enough to hear (they may be streets away, at home)
            float level = RootNow == null || Testing ? 1f : Net.HearingOf(RootNow.position + Vector3.up * 1.5f);
            if (level < Media.Hearing.Faint) return;       // not heard here: not shown here
            bool faint = level < Media.Hearing.Clear;
            if (!NetGame.Headless) Net.ChatLine($"{Name}: {text}", faint);
            if (_speech == null) return;
            _speech.Rename(Name);
            _speech.Say(text, faint);
        }

        void Play(float[] samples)
        {
            if (_voice == null || samples == null || samples.Length == 0 || Application.isBatchMode) return;
            var clip = AudioClip.Create("shopkeeper", samples.Length, 1, _speakingRate, false);
            clip.SetData(samples, 0);
            _speaking = samples;
            _voice.Stop();
            _voice.clip = clip;
            _voice.volume = UI.Settings.VoiceVolume;
            _voice.Play();
        }

        internal static byte[] Encode(float[] s) { var b = new byte[s.Length]; for (int i = 0; i < s.Length; i++) b[i] = MuLaw.Encode(s[i]); return b; }
        internal static float[] Decode(byte[] b) { var s = new float[b.Length]; for (int i = 0; i < b.Length; i++) s[i] = MuLaw.Decode(b[i]); return s; }

        /// <summary>A word to the co-worker while the jobs are shared out: aloud only if a customer is near to hear it,
        /// and never over a customer they are talking with.</summary>
        public void SayAside(string text)
        {
            if (Present && !_thinking && Time.time >= _quietUntil && AnyoneNear()) Say(text);
            else Debug.Log($"[Shop] keeper (to {ShopMate.NameNow}, nobody else near): {text}");
        }

        /// <summary>Something they should know, with no thought needed (it is there the next time they think).</summary>
        public void Told(string what) => Note("[" + what + "]");

        // ------------------------------------------------------------------ test (-tg-keepertest: no sound, no real mind)

        static string TestAvatar()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tg-keeperavatar");
            return i >= 0 && i + 1 < args.Length && File.Exists(args[i + 1]) ? args[i + 1] : null;
        }

        /// <summary>Stands in for the mind: answers a line said to them, rings up when asked to pay, says nothing otherwise.</summary>
        JObject TestMind(string happened, int round)
        {
            var calls = new JArray();
            JObject Call(string n, JObject a) => new JObject { ["function"] = new JObject { ["name"] = n, ["arguments"] = a } };
            var m = Regex.Match(happened, @"(\S+) says to you: ""([^""]*)""");
            var last = _history.Count > 0 ? _history[_history.Count - 1] : null;
            bool found = last != null && (string)last["role"] == "tool" && (string)last["tool_name"] == "find";
            var ask = m.Success ? Regex.Match(m.Groups[2].Value, @"(?:where(?:'s| is| are)(?: the)?|how much (?:is|are)(?: the)?)\s+([^?]+)", RegexOptions.IgnoreCase) : Match.Empty;
            if (round == 0 && m.Success && m.Groups[2].Value.Contains("pay")) calls.Add(Call("ring_up", new JObject { ["customer"] = m.Groups[1].Value }));
            else if (round == 0 && ask.Success) calls.Add(Call("find", new JObject { ["thing"] = ask.Groups[1].Value.Trim() }));
            else if (round == 1 && found) calls.Add(Call("say", new JObject { ["text"] = ((string)last["content"]).Split('\n')[0] + ", " + m.Groups[1].Value + "." }));
            else if (round == 0 && m.Success) calls.Add(Call("say", new JObject { ["text"] = "Hello, " + m.Groups[1].Value + "." }));
            else if (round == 0 && happened.Contains("slapped you")) calls.Add(Call("say", new JObject { ["text"] = "Oi! Hands to yourself." }));
            else if (round == 0 && happened.Contains("knocking at")) calls.Add(Call("answer_door", new JObject()));
            else if (round == 0 && happened.Contains("has come into the shop")) calls.Add(Call("say", new JObject { ["text"] = "Morning!" }));
            else if (round == 1 && !happened.Contains("knocking at")) calls.Add(Call("say", new JObject { ["text"] = "All paid." }));
            var msg = new JObject { ["role"] = "assistant", ["content"] = "" };
            if (calls.Count > 0) msg["tool_calls"] = calls;
            return msg;
        }

        System.Collections.IEnumerator Test()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[KeeperTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            float until = Time.time + 90f;
            while (!(Present && _placed) && Time.time < until) yield return null;
            Check(Present, "the shopkeeper stands behind the counter" + (Present ? $" at {_body.transform.position}, {Vector3.Distance(_body.transform.position, floor.keeperAt) * 100f:0} cm from their place" : " (pass -tg-keeperavatar a .vrm)"));
            if (!Present) { Debug.Log($"[KeeperTest] done: {wrong} wrong"); yield break; }
            System.Collections.IEnumerator Settle() { float t = Time.time + 6f; yield return null; while ((_thinking || _go || Time.time < _quietUntil) && Time.time < t) yield return null; }

            int said = _lastSaid.Count;
            string thing = Food.All.First().id;
            Event("Val", 0, "came " + thing);
            yield return Settle();
            Check(_lastSaid.Count == said + 1, "greets a customer who comes in: " + (_lastSaid.Count > 0 ? _lastSaid.Last() : "(nothing)"));

            said = _lastSaid.Count; _quietUntil = 0;
            HeardFrom("Val", 0, null, "how much are the tomatoes?");
            yield return Settle();
            Check(_lastSaid.Count == said + 1, "answers a customer alone in the shop: " + _lastSaid.Last());
            Check(Net.LastChatLine == Name + ": " + _lastSaid.Last(), "what they say is in the chat feed: " + Net.LastChatLine);

            said = _lastSaid.Count; _quietUntil = 0;
            // how far any bone turns in a third of a second: standing as they were, and then slapped
            float turned = 0;
            System.Collections.IEnumerator Turning()
            {
                var bones = _body.transform.GetComponentsInChildren<Transform>();
                var from = bones.Select(t => t.rotation).ToArray();
                turned = 0;
                for (float until2 = Time.time + 0.35f; Time.time < until2;)
                {
                    yield return new WaitForEndOfFrame();
                    for (int i = 0; i < bones.Length; i++) if (bones[i] != null) turned = Mathf.Max(turned, Quaternion.Angle(from[i], bones[i].rotation));
                }
            }
            yield return Turning();
            float still = turned;
            Net.Slap(Id, new Vector3(3f, 0, 1f));
            yield return Turning();
            Check(turned > still + 3f, $"flinches when slapped (a bone turned {turned:0.0} degrees; standing still, {still:0.0})");
            yield return Settle();
            Check(_lastSaid.Count == said + 1 && _lastSaid.Last().StartsWith("Oi"), "knows they were slapped, and by whom, and says something: " + _lastSaid.Last());
            Check(Net.BodyOfPlayer(Id) == _body && Games.PaintGuns.Players().Any(p => p.id == Id), "paintballs find them too");
            Games.Mess.PaintPlayer(Id, _head.position, Vector3.forward, 0.1f, 0, 7, 0, false);
            Check(Games.Mess.OnPerson(Id) == 1 && _events.Any(e => e.Contains("paint")), "paint lands on them and they notice");
            Games.Mess.Wash(Id, false);

            Event("Bob", 1, "came");
            yield return Settle();
            said = _lastSaid.Count; _quietUntil = 0; _spokeAt = -99f; _talkingUntil = 0;
            HeardFrom("Val", 0, null, "Bob, what shall we have for dinner?");
            yield return Settle();
            Check(_lastSaid.Count == said, "keeps out of it when one customer talks to another by name");

            HeardFrom("Bob", 1, null, "pasta maybe");
            yield return Settle();
            Check(_lastSaid.Count == said, "and when the other answers");

            _quietUntil = 0;
            HeardFrom("Val", 0, null, "excuse me, can I pay?");
            yield return Settle();
            Check(_lastSaid.Count == said + 1 && _lastSaid.Last() == "All paid." && _customers["Val"].basket.Count == 0, "rings up a basket when asked across the counter, and says so after: " + _lastSaid.Last());

            Event("Val", 0, "left"); Event("Bob", 1, "left");
            yield return Settle();
            Check(!_customers.Values.Any(c => c.inside), "knows when the shop is empty again");

            // ---- the day: hours, keys, the walk home and back, a knock at the door
            System.Collections.IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.time + seconds; while (!ok() && Time.time < end) yield return null; }
            bool Locked(List<Door> doors) => doors.Count > 0 && doors.All(d => d != null && d.locked);
            bool Unlocked(List<Door> doors) => doors.Count > 0 && doors.All(d => d != null && !d.locked);
            Check(_mapReady, "has a map of the street to walk by");
            Check(HomePlot() != null, "lives in a house on the street: " + HomeName());
            yield return Until(() => _shopDoors.Count > 0 && _homeDoors.Count > 0, 10f);
            Check(_shopDoors.Count > 0 && _homeDoors.Count > 0, $"has the keys to {_shopDoors.Count} shop door(s) and {_homeDoors.Count} outside door(s) of the house");
            if (HomePlot() == null || _shopDoors.Count == 0 || _homeDoors.Count == 0) { Debug.Log($"[KeeperTest] done: {wrong} wrong"); yield break; }
            yield return Until(() => _shopOpen && Unlocked(_shopDoors) && Locked(_homeDoors), 6f);
            Check(_shopOpen && Unlocked(_shopDoors) && Locked(_homeDoors), "10:00: the shop is open and unlocked, the house locked while they are at work (" + HoursSaid() + ")");
            Debug.Log("[KeeperTest] shelf: " + GoToPlace("the " + Food.All.First().name));
            yield return Until(() => !Walking, 30f);
            Check(!AtCounter && AmInShop && !Walking, "comes out from behind the counter to a shelf: now " + WhereAmI());

            _testClock = 13 * 60 + 1;
            yield return Until(() => AmHome && !Walking, 150f);
            Check(AmHome, $"13:01, the break: walks home (now {WhereAmI()}; the walk is {_commute:0} s at a real pace; {_doorsOpened} doors opened on the way)");
            yield return Until(() => Locked(_shopDoors) && Locked(_homeDoors), 10f);
            Check(!_shopOpen && Locked(_shopDoors) && Locked(_homeDoors), "the shop is locked for the break and the house locked behind them; the shop door says: " + DoorWord(_shopDoors[0]));

            _quietUntil = 0;
            Knocked(0, _homeDoors[0].Id);
            yield return Until(() => _held != null, 60f);
            yield return Until(() => _held != null && _held.State != 0, 3f);
            Check(_held != null && !_held.locked && _held.State != 0, "a knock at the door while they are in: comes to it and opens it (now " + WhereAmI() + ")");
            Debug.Log("[KeeperTest] shut_door: " + ShutDoor());
            yield return Until(() => Locked(_homeDoors), 10f);
            Check(Locked(_homeDoors), "shuts and locks it again");

            _testClock = 13 * 60 + 44;
            yield return Until(() => AmInShop && !Walking, 150f);
            _testClock = 13 * 60 + 46;
            yield return Until(() => _shopOpen && Unlocked(_shopDoors) && AtCounter, 30f);
            Check(_shopOpen && Unlocked(_shopDoors) && AtCounter && Locked(_homeDoors), "13:46: back behind the counter, the shop open again, the house locked (now " + WhereAmI() + ")");
            Knocked(0, _homeDoors[0].Id);
            yield return null;
            Check(_knockDoor == null, "a knock at the house while they are at work: nobody answers");

            _testClock = 18 * 60 + 1;
            yield return Until(() => AmHome && !Walking, 150f);
            yield return Until(() => Locked(_shopDoors) && Locked(_homeDoors), 10f);
            Check(AmHome && !_shopOpen && Locked(_shopDoors) && Locked(_homeDoors), "18:01: home for the day, shop and house locked; the shop door says: " + DoorWord(_shopDoors[0]));
            _testClock = 23 * 60 + 30;
            yield return Until(() => WhereAmI().Contains("bedroom"), 60f);
            Check(WhereAmI().Contains("bedroom") || HomeRoom(true) == null || !HomeRoom(true).Contains("bedroom"), "23:30: gone to bed (now " + WhereAmI() + ")");
            // ---- words go as far as sound does
            {
                Vector3 Ear(string place) { var p = Places().FirstOrDefault(x => x.name == place); return (p != null ? p.at : Vector3.zero) + Vector3.up * 1.5f; }
                Vector3 counter = floor.keeperAt + Vector3.up * 1.5f, shopFloor = Ear("the shop floor"), living = Ear("your living room at home"), bedroom = Ear("your bedroom at home"), kitchen = Ear("your kitchen at home");
                float a = Media.Hearing.Level(shopFloor, counter), b = Media.Hearing.Level(counter, living), c = Media.Hearing.Level(living + Vector3.right * 1.2f, living - Vector3.right * 1.2f);
                float d = Media.Hearing.Level(living, bedroom), e = Media.Hearing.Level(living, kitchen), f = Media.Hearing.Level(floor.door - floor.inward * 2f + Vector3.up * 0.5f, counter);
                Check(a >= Media.Hearing.Clear, $"across the shop floor to the counter: heard plainly ({a:0.00})");
                Check(c >= Media.Hearing.Clear, $"across a room at home: heard plainly ({c:0.00})");
                Check(b < Media.Hearing.Faint, $"from the shop to the house ({Vector3.Distance(counter, living):0} m, other buildings): not heard, so not shown ({b:0.00})");
                Check(d < Media.Hearing.Clear, $"living room to bedroom, walls between: {(d < Media.Hearing.Faint ? "not heard" : "only just heard, shown small")} ({d:0.00}, {Media.Hearing.Walls(living, bedroom)} walls)");
                Debug.Log($"[KeeperTest] for the record: living room to kitchen through the open arch {e:0.00} ({Media.Hearing.Walls(living, kitchen)} walls); just outside the shop door to the till {f:0.00} ({Media.Hearing.Walls(floor.door - floor.inward * 2f + Vector3.up * 0.5f, counter)} walls)");
            }
            Remember("Val asked whether the tomatoes are fresh.");
            Knows("Val");
            Check(_store != null && _store.Count > 0 && ((JObject)_memory["people"]).Count > 0, $"has memories to lose: {_store?.Count} kept, {((JObject)_memory["people"]).Count} people known, {_history.Count} turns of talk");
            ForgetEverything();
            Check(_store.Count == 0 && ((JObject)_memory["people"]).Count == 0 && ((JArray)_memory["notes"]).Count == 0 && _history.Count == 0 && _events.Count == 0 && !File.ReadAllText(MemoryPath).Contains("tomatoes") && MemoryText().Contains("Nothing written down"),
                "wiped: no memories, no people, no notes, no talk so far, and the files say the same");
            Remember("Val asked whether the tomatoes are fresh.");
            Check(File.Exists(MemoryPath) && File.ReadAllText(MemoryPath).Contains("tomatoes"), "what they choose to remember is written down for other days");
            Debug.Log($"[KeeperTest] done: {wrong} wrong");
        }
    }
}
