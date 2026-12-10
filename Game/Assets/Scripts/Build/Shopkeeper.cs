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
        }

        public const string DefaultPersonality =
@"You are {name}, who keeps the corner shop on the street. You have run it for years and know every customer by name.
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
    public class Shopkeeper : MonoBehaviour
    {
        public static Shopkeeper Instance { get; private set; }
        public ShopFloor floor;

        // (the shop is built again whenever the street changes: the shopkeeper, and what they remember of the day, stay)
        static Avatars.AvatarBody _body;
        static Transform _head;
        static SpeechText _speech;
        static AudioSource _voice;
        static float[] _speaking; const int _speakingRate = 16000;
        static string _loadedFrom;
        static bool _loading, _told;
        static byte[] _arrived;        // a guest's copy of the body, if it came before the shop was built
        static bool _hooked;
        public static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-keepertest") >= 0;

        public bool Present => _body != null;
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

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }
        // (a shop too far off to be drawn is put away, and its keeper with it)
        void OnEnable() { if (_body != null) _body.gameObject.SetActive(true); }
        void OnDisable() { if (_body != null && Instance == this) _body.gameObject.SetActive(false); }

        void Start()
        {
            Hook();
            if (Application.isBatchMode && !Testing) return;
            if (Decides) LoadMine();
            else if (_arrived != null) Stand(_arrived, "the host");
            if (Testing) StartCoroutine(Test());
        }

        public static void Hook()
        {
            if (_hooked || Net == null) return;
            _hooked = true;
            Net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind == null || !kind.StartsWith("shop.")) return;
                var k = Instance;
                switch (kind)
                {
                    case "shop.body": if (from == RelayProtocol.HostId) { _arrived = data; _hostsName = header; if (k != null && !Decides) k.Stand(data, "the host"); } break;
                    case "shop.gone": if (from == RelayProtocol.HostId) { _arrived = null; if (k != null && !Decides) k.Leave(); } break;
                    case "shop.say":
                        if (from == RelayProtocol.HostId && k != null)
                        {
                            int bar = header.IndexOf('|');      // "name|what was said"
                            if (bar >= 0) { _hostsName = header.Substring(0, bar); header = header.Substring(bar + 1); }
                            k.Show(header);
                        }
                        break;
                    case "shop.voice": if (from == RelayProtocol.HostId && k != null) k.Play(Decode(data)); break;
                    case "shop.face": if (from == RelayProtocol.HostId && k != null && _body != null) _body.SetFace(header, 4f); break;
                    case "shop.ring": if (from == RelayProtocol.HostId && k != null) k.RingMine(); break;
                    case "shop.event": if (k != null && Decides) k.Event(Net.NameOf(from) ?? "Someone", from, header); break;
                }
            };
            Net.PlayerJoined += (id, name) =>
            {
                var k = Instance;
                if (k != null && Decides && _bytes != null) Net.SendEnvelope(id, "shop.body", ShopkeeperSettings.Current.name, _bytes);
            };
            NetGame.Spoke += (id, text, typed) => { if (Instance != null && Decides) Instance.Heard(id, text); };
            NetGame.VoiceWanted = id => Instance != null && Decides && Instance.Present && Instance.InShop(Net.TransformOfPlayer(id));
            NetGame.MicFrame += frame => { if (Instance != null) Instance.MyMic(frame); };
            ShopBasket.Changed += () => { if (Instance != null) Instance.Tell("basket " + string.Join(",", ShopBasket.Things)); };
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
            if (path == _loadedFrom || _loading) return;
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
                if (k == null || k.floor == null) { if (body != null) Destroy(body.gameObject); return; }
                var floor = k.floor;
                if (body == null) { Debug.LogWarning("[Shop] the shopkeeper's avatar couldn't be loaded (" + from + ")"); return; }
                Leave();
                body.transform.SetPositionAndRotation(floor.keeperAt, Quaternion.LookRotation(floor.keeperFaces, Vector3.up));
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
                Debug.Log($"[Shop] the shopkeeper is behind the counter ({from})");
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

        public bool InShop(Transform who)
        {
            if (who == null || floor == null) return false;
            var p = who.position;
            return Vector3.Distance(new Vector3(p.x, floor.centre.y, p.z), floor.centre) < 5.4f && Mathf.Abs(p.y - floor.centre.y) < 2.5f;
        }

        float _yaw; bool _yawSet; bool _meInside;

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
                    UI.Toasts.Say("home", "Nobody is behind the counter yet: choose the shopkeeper's avatar under World Settings.", "shop");
                }
            }
            if (_body == null) return;
            _body.speed = 0f; _body.seated = false;

            // turned to whoever they are dealing with: the one last spoken with, else the nearest customer
            Transform to = null; float best = 99f;
            foreach (var t in Everybody())
            {
                if (!InShop(t.at)) continue;
                float d = Vector3.Distance(t.at.position, floor.keeperAt) - (t.name == _talkingWith && Time.time < _talkingUntil ? 50f : 0f);
                if (d < best) { best = d; to = t.at; }
            }
            float home = Quaternion.LookRotation(floor.keeperFaces, Vector3.up).eulerAngles.y;
            float want = home;
            if (to != null)
            {
                var d = to.position - floor.keeperAt; d.y = 0;
                if (d.sqrMagnitude > 0.04f) want = home + Mathf.Clamp(Mathf.DeltaAngle(home, Quaternion.LookRotation(d).eulerAngles.y), -75f, 75f);
            }
            if (!_yawSet) { _yaw = home; _yawSet = true; }
            _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-3f * Time.deltaTime));
            _body.transform.SetPositionAndRotation(floor.keeperAt, Quaternion.Euler(0, _yaw, 0));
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

            if (Decides)
            {
                // paint on them: wiped off once the shop has stood empty a little while
                if (Everybody().Any(b => InShop(b.at))) _emptySince = Time.time;
                else if (Time.time - _emptySince > 40f && Games.Mess.OnPerson(Id) > 0) { Games.Mess.Wash(Id, true); Note("[You have wiped the paint off yourself.]"); }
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
            k.Struck(who, $"{who} slapped you{(hard > 5f ? ", hard" : "")}, across the counter. It stung.", "surprised", 1.5f);
        }

        /// <summary>A paintball (or the splash of one) landed on the shopkeeper.</summary>
        public static void Painted(byte by, string colour)
        {
            var k = Instance;
            if (k == null || !Decides || !k.Present) return;
            string who = by == Net.MyId ? Net.playerName : Net.NameOf(by) ?? "Someone";
            k.Struck(who, $"{who} shot you with {colour} paint from a paintball gun, in your own shop. It's on your clothes (it's only paint; you'll wipe it off when the shop is quiet).", "surprised", 6f);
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

        struct Body { public string name; public Transform at; public byte id; }

        IEnumerable<Body> Everybody()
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

        static List<string> Ids(string list) => (list ?? "").Split(',').Select(s => s.Trim()).Where(s => Food.Get(s) != null).Take(24).ToList();

        void Event(string who, byte id, string what)
        {
            var c = Of(who, id);
            string rest = what.Contains(' ') ? what.Substring(what.IndexOf(' ') + 1) : "";
            switch (what.Split(' ')[0])
            {
                case "came":
                    c.inside = true; c.basket = Ids(rest);
                    Notice($"{who} has come into the shop.", true);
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
                    // sold <self|till|rung> <total> <ids>
                    var parts = rest.Split(new[] { ' ' }, 3);
                    c.basket.Clear();
                    if (parts.Length < 2) break;
                    string things = parts.Length > 2 ? BasketText(Ids(parts[2])) : "their shopping";
                    if (parts[0] == "rung") { _rung?.TrySetResult($"rung up: {who} paid £{parts[1]} for {things}; it is in the crate on the counter"); _rung = null; }
                    else Notice(parts[0] == "self" ? $"{who} paid £{parts[1]} at the self-checkout, for {things}." : $"{who} paid £{parts[1]} at your till, for {things}. It is in the crate on the counter.", parts[0] != "self");
                    break;
                }
                case "short":
                    if (_rung != null) { _rung.TrySetResult($"{who} doesn't have enough money for that basket ({rest}); they will have to put something back (the baskets by the door)"); _rung = null; }
                    else Notice($"{who} tried to pay but doesn't have enough money ({rest}).", true);
                    break;
            }
        }

        TaskCompletionSource<string> _rung;

        /// <summary>The shopkeeper rang my basket up: I pay, as at the till.</summary>
        void RingMine()
        {
            var till = floor != null ? floor.GetComponentsInChildren<ShopTill>().FirstOrDefault(t => !t.self) : null;
            if (till != null) till.Pay(true);
        }

        static string BasketText(List<string> ids)
        {
            if (ids == null || ids.Count == 0) return "nothing";
            return string.Join(", ", ids.GroupBy(i => i).Select(g => (g.Count() > 1 ? g.Count() + " × " : "") + Food.Get(g.Key).name));
        }

        // ------------------------------------------------------------------ hearing

        string _talkingWith; float _talkingUntil, _spokeAt = -99f;
        string _lastOther; float _lastOtherAt = -99f;

        void Heard(byte id, string text)
        {
            if (!Present || string.IsNullOrWhiteSpace(text)) return;
            var from = Net.TransformOfPlayer(id);
            if (!InShop(from) && !(Testing && from == null)) return;
            string who = id == Net.MyId ? Net.playerName : Net.NameOf(id) ?? "Someone";
            HeardFrom(who, id, from, text);
        }

        void HeardFrom(string who, byte id, Transform from, string text)
        {
            var c = Of(who, id);
            c.inside = true;
            string forWhom = MeantFor(who, from, text);
            if (forWhom != null)
            {
                Note($"{who} says, {(forWhom.Length == 0 ? "to another customer" : "to " + forWhom)}, NOT to you (you only overhear it): \"{text.Trim()}\"");
                _lastOther = who; _lastOtherAt = Time.time;
                return;
            }
            _talkingWith = who; _talkingUntil = Time.time + 30f;
            Note($"{who} says to you: \"{text.Trim()}\"");
            _answer = true; _go = true;
        }

        /// <summary>Who a line said in the shop was for. Null: the shopkeeper. Otherwise somebody else (a name, or empty if
        /// it can't be told who): customers talk to each other, and that is not the shopkeeper's to answer.</summary>
        string MeantFor(string who, Transform from, string text)
        {
            string low = text.ToLowerInvariant();
            var words = Regex.Split(low, @"[^\p{L}]+").Where(w => w.Length >= 3).ToList();
            if (words.Contains(Name.ToLowerInvariant()) || Regex.IsMatch(low, @"\b(shopkeeper|shop keeper|excuse me)\b")) return null;
            var others = Everybody().Where(b => b.name != who && InShop(b.at)).ToList();
            foreach (var extra in _customers.Values) if (Testing && extra.inside && extra.name != who && others.All(o => o.name != extra.name)) others.Add(new Body { name = extra.name });
            if (others.Count == 0) return null;       // nobody else to be talking to
            foreach (var o in others)
            {
                string n = (o.name ?? "").ToLowerInvariant();
                if (n.Length >= 3 && (words.Contains(n) || n.Split(' ').Any(part => part.Length >= 3 && words.Contains(part)))) return o.name;
            }
            bool withMe = (_talkingWith == who && Time.time < _talkingUntil) || Time.time - _spokeAt < 12f;
            bool withThem = _lastOther != null && _lastOther != who && Time.time - _lastOtherAt < 20f;
            if (from != null)
            {
                float Turned(Vector3 to) { var d = to - from.position; d.y = 0; var f = from.forward; f.y = 0; return d.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(f, d); }
                float mine = Turned(floor.keeperAt);
                var seen = others.Where(o => o.at != null).OrderBy(o => Turned(o.at.position)).ToList();
                float theirs = seen.Count > 0 ? Turned(seen[0].at.position) : 180f;
                if (withMe && !(theirs < 25f && mine > 60f)) return null;
                if (mine < 30f && mine + 15f < theirs) return null;
                if (theirs < 35f && theirs + 15f < mine) return seen[0].name;
            }
            else if (withMe) return null;
            if (withThem) return _lastOther;
            // talk about paying and prices across a counter is for whoever is behind it
            if (Regex.IsMatch(low, @"\b(how much|pay|paying|price|cost|ring (it|this|these|me) up|do you (have|sell|stock)|have you got|where('s| is| are) the)\b")) return null;
            return "";
        }

        // my own voice, when the shopkeeper thinks in my game: nobody else's game hears it to write it down
        Captioner _mine;

        void MyMic(float[] frame)
        {
            if (!Decides || !Present || !_meInside || Net == null) return;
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

        static JObject Fn(string name, string what, params (string name, string what)[] args)
        {
            var props = new JObject();
            foreach (var a in args) props[a.name] = new JObject { ["type"] = "string", ["description"] = a.what };
            return new JObject
            {
                ["type"] = "function",
                ["function"] = new JObject
                {
                    ["name"] = name, ["description"] = what,
                    ["parameters"] = new JObject { ["type"] = "object", ["properties"] = props, ["required"] = new JArray(args.Select(a => a.name)) },
                },
            };
        }

        static readonly string[] Feelings = { "happy", "sad", "angry", "surprised", "relaxed", "neutral" };

        JArray Tools() => new JArray
        {
            Fn("say", "Say something aloud to whoever is in the shop.", ("text", "one or two short sentences")),
            Fn("ring_up", "Ring up a customer's basket at your till: they pay and their shopping goes in the crate on the counter. Only when they ask to pay or say they are done.", ("customer", "their name")),
            Fn("face", "Show a feeling on your face.", ("feeling", string.Join(", ", Feelings))),
        };

        string SystemPrompt()
        {
            var stock = Food.All.OrderBy(f => f.name).Select(f => $"{f.name} {Food.Money(f.price)}");
            var inside = _customers.Values.Where(c => c.inside).ToList();
            string people = inside.Count == 0 ? "Nobody is in the shop."
                : "In the shop: " + string.Join("; ", inside.Select(c => $"{c.name} (basket: {BasketText(c.basket)}{(c.basket.Count > 0 ? ", " + Food.Money(c.basket.Select(Food.Get).Sum(i => i.price)) : "")})")) + ".";
            return ShopkeeperSettings.Personality() + @"

WHO AND WHERE YOU ARE
- You are " + Name + @", really here: behind the counter of your corner shop on the street, by the till. You stay behind the counter. You act only through your actions.
- Customers take things off the shelves into their basket and then pay: at your till (you ring it up with ring_up when they ask to pay or say that's everything), or by themselves at the self-checkout by the wall. Baskets are by the door; putting a basket back there empties it onto the shelves.
- Everything the shop sells, with its price: " + string.Join(", ", stock) + @". Nothing else is sold here: no offers, no discounts, no credit, nothing from out the back. You cannot change a price, give things away, or take things out of a basket.
- How people take in what you say: your words are heard aloud in your voice, they appear as floating writing beside your head as you speak, and they are written in the chat feed in the corner of each customer's view under your name. Customers can also type to you there. If someone mentions your writing, your text or the chat, that is what they mean.
- You have a body like theirs. A customer can reach across the counter and slap you, or shoot you with a paintball gun; you are told when it happens and who did it, and you may take it however your character would.
- The only people here are the ones listed under Right now. Never speak of anyone else, and never invent things about the customers, their house or the street: if you don't know, say so or ask.

HOW TO BE
- Lines in [square brackets] are things you notice. 'Name says' lines are customers speaking (spoken words are written down for you and may be slightly off).
- Customers talk to each other as well as to you. A line marked NOT to you is their conversation: do not answer it and do not chime in. Join in only if they bring you in.
- To talk, use say: one or two short natural sentences, like talking across a counter. No emojis, no asterisks, no lists, no narrating what you do.
- Greet someone who comes in once, briefly, and not again that visit. Don't comment on everything they pick up. Silence is fine: a customer browsing wants to be left to it.
- After ring_up, look at what came of it before you say it is paid.

RIGHT NOW (" + DateTime.Now.ToString("dddd HH:mm") + @")
" + people;
        }

        async void Think()
        {
            _thinking = true;
            bool answering = _answer;
            _answer = false; _go = false;
            string happened = string.Join("\n", _events);
            _events.Clear();
            if (answering) happened += "\n(A customer spoke to you: answer them, or do what they asked.)";
            _history.Add(new JObject { ["role"] = "user", ["content"] = happened });
            try
            {
                var ai = AI.AiSpawner.Current;
                var tools = Tools();
                bool said = false;
                for (int round = 0; round < 3; round++)
                {
                    var messages = new JArray { new JObject { ["role"] = "system", ["content"] = SystemPrompt() } };
                    foreach (var m in _history) messages.Add(m);
                    float asked = Time.realtimeSinceStartup;
                    JObject msg = Testing ? TestMind(happened, round) : await AI.AiAgent.AskAs(ai.mind, ai.model, ai.ollama, messages, tools, 0.8, "shopkeeper-mind.txt");
                    if (this == null) return;
                    string words = ((string)msg["content"] ?? "").Trim();
                    var calls = msg["tool_calls"] as JArray;
                    Debug.Log($"[Shop] keeper thought for {Time.realtimeSinceStartup - asked:0.0}s: {(calls != null ? string.Join(", ", calls.Select(c => (string)c["function"]?["name"] + c["function"]?["arguments"]?.ToString(Formatting.None))) : "no actions")}{(words.Length > 0 ? " | \"" + words + "\"" : "")}");
                    var keep = new JObject { ["role"] = "assistant", ["content"] = "" };
                    if (calls != null && calls.Count > 0) keep["tool_calls"] = calls;
                    // plain words are an answer when someone spoke to them (once); otherwise a private thought
                    if ((calls == null || calls.Count == 0) && words.Length > 0 && answering && !said) { keep["content"] = words; _history.Add(keep); Say(words); break; }
                    if (calls == null || calls.Count == 0) break;
                    _history.Add(keep);
                    bool again = false;
                    foreach (var c in calls)
                    {
                        string name = (string)c["function"]?["name"] ?? "";
                        var a = c["function"]?["arguments"] as JObject ?? new JObject();
                        string result;
                        try { result = await Do(name, a, said); }
                        catch (Exception e) { result = "that didn't work (" + e.Message + ")"; }
                        if (this == null) return;
                        if (name == "say") said = true;
                        if (name == "ring_up") again = true;
                        Debug.Log($"[Shop] keeper {name}: {result}");
                        _history.Add(new JObject { ["role"] = "tool", ["tool_name"] = name, ["content"] = result });
                    }
                    if (!again) break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Shop] the shopkeeper couldn't think: " + e.Message);
                _mindDownUntil = Time.time + 30f;
                if (!_toldMind && !Application.isBatchMode) { _toldMind = true; UI.Toasts.Say("home", "The shopkeeper can't think just now (" + (AI.AiSpawner.Current.mind == "claude" ? "Claude Code" : "Ollama") + " isn't answering). The till and the self-checkout still work.", "shop"); }
            }
            finally
            {
                while (_history.Count > 24) _history.RemoveAt(0);
                while (_history.Count > 0 && (string)_history[0]["role"] != "user") _history.RemoveAt(0);
                _thinking = false;
                _quietUntil = Mathf.Max(_quietUntil, Time.time + 1f);
            }
        }

        bool _toldMind;

        async Task<string> Do(string name, JObject a, bool saidAlready)
        {
            switch (name)
            {
                case "say":
                {
                    if (saidAlready) return "you have just spoken; that is enough for now";
                    string text = ((string)a["text"] ?? "").Trim();
                    if (text.Length == 0) return "you said nothing";
                    if (!_customers.Values.Any(c => c.inside)) return "nobody is in the shop to hear, so you kept it to yourself";
                    if (_lastSaid.Any(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase))) return "you have already said that";
                    Say(text);
                    return "said";
                }
                case "face":
                {
                    string f = ((string)a["feeling"] ?? "").Trim().ToLowerInvariant();
                    if (!Feelings.Contains(f)) return "no such feeling";
                    if (_body != null) _body.SetFace(f, 4f);
                    if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.face", f);
                    return "done";
                }
                case "ring_up":
                {
                    string who = ((string)a["customer"] ?? "").Trim();
                    var c = _customers.Values.FirstOrDefault(x => string.Equals(x.name, who, StringComparison.OrdinalIgnoreCase));
                    if (c == null || !c.inside) return who + " isn't in the shop";
                    if (c.basket.Count == 0) return c.name + "'s basket is empty: there is nothing to ring up";
                    _rung = new TaskCompletionSource<string>();
                    var waiting = _rung;
                    if (Testing) Event(c.name, c.id, "sold rung 1.00 " + string.Join(",", c.basket));
                    else if (c.id == Net.MyId) RingMine();
                    else Net.SendEnvelope(c.id, "shop.ring", "");
                    var done = await Task.WhenAny(waiting.Task, Task.Delay(6000));
                    if (_rung == waiting) _rung = null;
                    return done == waiting.Task ? waiting.Task.Result : "the till didn't answer; ask them to press the till themselves";
                }
            }
            return "you can't do that";
        }

        // ------------------------------------------------------------------ speaking

        readonly List<string> _lastSaid = new List<string>();
        float _voiceDownUntil;
        string _voiceClip, _voiceClipOf;

        static string Clean(string s)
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
            if (!NetGame.Headless) Net.ChatLine($"{Name}: {text}");      // in the chat feed, as a player's words are
            if (_speech == null) return;
            _speech.Rename(Name);
            _speech.Say(text);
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

        static byte[] Encode(float[] s) { var b = new byte[s.Length]; for (int i = 0; i < s.Length; i++) b[i] = MuLaw.Encode(s[i]); return b; }
        static float[] Decode(byte[] b) { var s = new float[b.Length]; for (int i = 0; i < b.Length; i++) s[i] = MuLaw.Decode(b[i]); return s; }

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
            if (round == 0 && m.Success && m.Groups[2].Value.Contains("pay")) calls.Add(Call("ring_up", new JObject { ["customer"] = m.Groups[1].Value }));
            else if (round == 0 && m.Success) calls.Add(Call("say", new JObject { ["text"] = "Tomatoes are forty pence, " + m.Groups[1].Value + "." }));
            else if (round == 0 && happened.Contains("slapped you")) calls.Add(Call("say", new JObject { ["text"] = "Oi! Hands to yourself." }));
            else if (round == 0 && happened.Contains("has come into the shop")) calls.Add(Call("say", new JObject { ["text"] = "Morning!" }));
            else if (round == 1) calls.Add(Call("say", new JObject { ["text"] = "All paid." }));
            var msg = new JObject { ["role"] = "assistant", ["content"] = "" };
            if (calls.Count > 0) msg["tool_calls"] = calls;
            return msg;
        }

        System.Collections.IEnumerator Test()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[KeeperTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            float until = Time.time + 40f;
            while (!Present && Time.time < until) yield return null;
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
            Debug.Log($"[KeeperTest] done: {wrong} wrong");
        }
    }
}
