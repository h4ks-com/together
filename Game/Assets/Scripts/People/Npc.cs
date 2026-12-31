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
    /// <summary>
    /// One of the host's people (NpcDoc): somebody with a body, a voice, a home, a job and a day of their own. They live
    /// that day by themselves, with no mind running: they walk to work and home again, do their job, keep their doors,
    /// answer a knock, and say a stock line of their own at the moments one fits. Only when someone speaks to them does
    /// the mind wake (the same one the AI companion thinks with, in the host's game), and it can end the talk itself and
    /// hand them back to their day. What they say is shown and heard by everyone near enough to hear it. Their body is
    /// only made while someone is near enough to see it; their day goes on regardless.
    /// </summary>
    public partial class Npc : MonoBehaviour
    {
        // ------------------------------------------------------------------ everyone

        public static readonly List<Npc> All = new List<Npc>();
        public static Npc Of(string id) => id == null ? null : All.FirstOrDefault(n => n != null && n.who != null && n.who.id == id);
        public static Npc ByNum(int num) => NpcDoc.IsPerson(num) ? All.FirstOrDefault(n => n != null && n.who != null && n.who.num == num) : null;
        public static Npc Named(string name) => All.FirstOrDefault(n => n != null && n.who != null && string.Equals(n.who.name, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        /// <summary>The body a thing belongs to (a hand hit it, paint landed on it), or null.</summary>
        public static Npc OfBody(GameObject go) => go == null ? null : All.FirstOrDefault(n => n != null && (go == n.gameObject || go.transform.IsChildOf(n.transform)));

        /// <summary>Who they are: everything the host chose about them (the newest copy of it).</summary>
        public NpcData who;
        public ShopFloor floor => ShopFloor.Current;

        Avatars.AvatarBody _body;
        Transform _head;
        SpeechText _speech;
        AudioSource _voice;
        float[] _speaking; const int _speakingRate = 16000;
        string _lookWorn, _tintWorn; float _sizeWorn, _bodyAskedAt;
        static bool _told;
        static NetGame _hookedTo; static bool _hookedOnce, _testStarted;
        /// <summary>A test of the people (-tg-keepertest), or of two of them working together (-tg-matetest).</summary>
        public static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-keepertest") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-matetest") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-stafftest") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-peopletest") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-heartstest") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-bighometest") >= 0;
        public static readonly bool HeartsTesting = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-heartstest") >= 0;
        public static readonly bool BigHomeTesting = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-bighometest") >= 0;
        public static readonly bool MateTesting = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-matetest") >= 0;
        public static readonly bool StaffTesting = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-stafftest") >= 0;
        public static readonly bool PeopleTesting = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-stafftest") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-peopletest") >= 0 || StaffTesting || HeartsTesting || BigHomeTesting;

        /// <summary>They are in the world: they have a body to wear (nobody is, until an avatar is chosen for them).</summary>
        public bool Here => who != null && !string.IsNullOrEmpty(who.look);
        /// <summary>Here, and standing somewhere on the street (in the game that decides: once the map is drawn; in a
        /// guest's: once told), not away off the end of it.</summary>
        public bool Present => Here && _placed && !_offStreet;
        /// <summary>A body is being fetched or made for someone near enough to be seen (the loading screen waits for it).</summary>
        public static bool Loading => LoadingOne != null;
        static Npc LoadingOne => All.FirstOrDefault(n => n != null && n.Present && n._body == null && n.Near(ShowWithin * 0.5f) && Time.time - n._bodyAskedAt < 20f && Restaurant.Looks.Shown);
        /// <summary>Whose body the loading screen is waiting for (null: nobody's).</summary>
        public static string LoadingName => LoadingOne?.Name;
        /// <summary>Whoever keeps the store (the first, if the host gave the job to more than one).</summary>
        public static Npc Keeper => All.FirstOrDefault(n => n != null && n.who != null && n.who.job == NpcDoc.Jobs.Keeper);
        /// <summary>Everyone whose body is made in this game just now (near enough to be seen).</summary>
        public static IEnumerable<Npc> Bodies => All.Where(n => n != null && n.Present && n._body != null && n._body.gameObject.activeInHierarchy);
        /// <summary>Where one of them stands, by their number (null: not one of them, or not on the street).</summary>
        public static Transform TransformOf(int num) { var n = ByNum(num); return n != null && n.Present ? n.transform : null; }

        static string Listed(List<string> names) => names.Count == 0 ? "" : names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

        /// <summary>What someone is told who tries to lock or unlock one of their doors.</summary>
        public static string KeyLine(Door d)
        {
            if (IsShopDoor(d))
            {
                var staff = Staff.Select(n => n.Name).ToList();
                return staff.Count == 0 ? "That is the store's door: nobody has its key yet." : $"That is the store's door: only {Listed(staff)} {(staff.Count == 1 ? "has the key" : "have the keys")}.";
            }
            var living = All.Where(n => n != null && n.Here && n.HomeDoors.Contains(d)).Select(n => n.Name).ToList();
            return living.Count == 0 ? "That is somebody's own door: only they have the key." : $"That is {Listed(living)}'s door: only {(living.Count == 1 ? living[0] + " has" : "they have")} the key.";
        }

        /// <summary>The street's people, as a companion is told of them: who keeps the store and works there, and who
        /// else lives and works around the street.</summary>
        public static string StreetPeopleSaid(string shopName)
        {
            var sb = new System.Text.StringBuilder();
            var here = All.Where(n => n != null && n.Here).ToList();
            var keepers = here.Where(n => n.who.job == NpcDoc.Jobs.Keeper).Select(n => n.Name).ToList();
            var clerks = here.Where(n => n.who.job == NpcDoc.Jobs.Clerk).Select(n => n.Name).ToList();
            if (shopName != null)
                sb.Append(keepers.Count + clerks.Count == 0 ? $"{shopName} is a supermarket; nobody works there just now (its self-checkouts still do). "
                    : $"{shopName} is a supermarket" + (keepers.Count > 0 ? $" kept by {Listed(keepers)}" : "") + (clerks.Count > 0 ? (keepers.Count > 0 ? "; " : ", where ") + $"{Listed(clerks)} work{(clerks.Count == 1 ? "s" : "")} there" + (keepers.Count > 0 ? " too" : "") : "") + ". It keeps store hours. ");
            var others = here.Where(n => !n.StoreStaff).ToList();
            if (others.Count > 0)
                sb.Append("Other people of the street: " + string.Join("; ", others.Take(12).Select(n => n.Name + (n.Title.Length > 0 ? ", the " + n.Title : "") + (n.HomePlot() != null ? " (lives at " + n.HomePlot().name + ")" : ""))) + (others.Count > 12 ? "; and more" : "") + ". ");
            if (here.Count > 0) sb.Append("They go about their own days; you can talk to any of them like anyone else when they are near. ");
            return sb.ToString();
        }
        /// <summary>The number hands, paint and doors know them by, as they know a player by theirs.</summary>
        public byte Id => (byte)who.num;
        public string Name => who.name;
        public Avatars.AvatarBody BodyNow => _body != null && _body.gameObject.activeInHierarchy ? _body : null;
        /// <summary>Where their head is (their own spot, a head's height up, while no body is made).</summary>
        public Transform Head => _body != null && _head != null ? _head : transform;
        public Vector3 Mouth => _pos + Vector3.up * 1.5f * (who != null ? who.size : 1f);
        public bool StoreStaff => who != null && NpcDoc.Jobs.AtStore(who.job);

        static NetGame Net => NetGame.Instance;
        static bool Decides => Kitchen.Decides;       // the host's game (or a game alone) is where they live their days and think

        /// <summary>The people who work at the store and are in the world.</summary>
        public static IEnumerable<Npc> Staff => All.Where(n => n != null && n.Here && n.StoreStaff);
        static IEnumerable<Npc> StaffIn => Staff.Where(n => n.AmInShop);

        // ------------------------------------------------------------------ being there

        void Awake() { All.Add(this); Work = new ShopWork(this); }
        void OnDestroy() { All.Remove(this); Leave(); }

        /// <summary>The one thing that stands for all of them: keeps who there is in step with the host's list, and does
        /// what is the store's or the street's rather than any one person's.</summary>
        class Town : MonoBehaviour
        {
            public static Town One;
            bool _meInside;
            void Awake() { One = this; }
            void Update()
            {
                using var tookHere = Hitches.Took("neighbors");
                if (Net == null) return;
                // me coming into the store and going, told to the game where its people live
                var mine = Net.TransformOfPlayer((byte)Net.MyId);
                bool inside = !NetGame.Headless && InShop(mine);
                if (inside != _meInside)
                {
                    _meInside = inside;
                    Tell(inside ? "came " + string.Join(",", ShopBasket.Things) : "left");
                    if (inside && Decides && !_told && !Application.isBatchMode && !Staff.Any())
                    {
                        _told = true;
                        UI.Toasts.Say("home", "Nobody keeps the store yet: give somebody the job in the People screen (World Settings).", "shop");
                    }
                }
                if (!Decides) return;
                using (Hitches.Took("the neighbors' map of the street")) { MapUpdate(); SpotsGo(1.5f); }
                using (Hitches.Took("the neighbors' maps of houses")) TownMaps();
                ShopBoard.Watch();
                StoreTick();
                SendWhere();
            }
        }

        /// <summary>The shop has been built (again: it is whenever the street changes). The people are not part of it:
        /// they go on being wherever they are.</summary>
        public static void ShopBuilt()
        {
            Hook();
            if (Town.One == null) return;
            MapDirty();
            _shopDoorsAt = 0;
            Roster();
            var keeper = All.FirstOrDefault(n => n != null && n.who != null && n.who.job == NpcDoc.Jobs.Keeper);
            if (Testing && !_testStarted && !PeopleTesting && keeper != null) { _testStarted = true; keeper.StartCoroutine(MateTesting ? keeper.MateTest() : keeper.Test()); }
            if (PeopleTesting && !_testStarted) { _testStarted = true; Town.One.StartCoroutine(BigHomeTesting ? BigHomeTest() : HeartsTesting ? HeartsTest() : StaffTesting ? StaffTest() : PeopleTest()); }
        }

        public static void Hook()
        {
            if (Net == null) return;
            if (Town.One == null) { var go = new GameObject("People"); DontDestroyOnLoad(go); go.AddComponent<Town>(); }
            FoodHook();
            if (_hookedTo == Net) return;
            _hookedTo = Net;
            Net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind == null) return;
                bool host = from == RelayProtocol.HostId;
                if (kind.StartsWith("npc."))
                {
                    if (!host || Decides) return;
                    switch (kind)
                    {
                        case "npc.doc": NpcDoc.Heard(header); break;
                        case "npc.at": HeardWhere(header); break;
                        case "npc.state": HeardState(header); break;
                        default:
                        {
                            // (about one of them: their number first)
                            int bar = (header ?? "").IndexOf('|');
                            string rest = bar >= 0 ? header.Substring(bar + 1) : "";
                            var n = ByNum(int.TryParse(bar >= 0 ? header.Substring(0, bar) : header, out int num) ? num : -1);
                            if (n == null) break;
                            switch (kind)
                            {
                                case "npc.float": n.Float(rest, 0f); break;      // (no voice came after all: the words, as written)
                                case "npc.say":
                                case "npc.told":      // (told: a voice is coming, and the words float as it says them)
                                    n.Show(rest, kind == "npc.say");
                                    // (a companion's own game: she hears them as she hears anyone)
                                    if (NetGame.Headless && AI.AiAgent.Instance != null && n._placed) AI.AiAgent.Instance.Heard(n.Name, n.transform, rest, false);
                                    break;
                                case "npc.voice": { var heard = Decode(data); n.Play(heard); if (rest.Length > 0) n.Float(rest, heard.Length / (float)_speakingRate); break; }
                                case "npc.face": if (n._body != null) n._body.SetFace(rest, 4f); break;
                                case "npc.emote": if (n._body != null) n._body.PlayEmote(rest); break;
                            }
                            break;
                        }
                    }
                    return;
                }
                if (!kind.StartsWith("shop.")) return;
                switch (kind)
                {
                    case "shop.ring": if (host) RingMine(int.TryParse(header, out int number) ? number : 1); break;
                    case "shop.knock": if (int.TryParse(header, out int door)) Knocked(from, door); break;
                    case "shop.event": if (Decides) Event(Net.NameOf(from) ?? "Someone", from, header); break;
                    case "shop.board": if (host && !Decides) ShopBoard.Heard(header); break;
                    case "shop.fill": if (host && !Decides) HeardFill(header); break;
                }
            };
            Net.PlayerJoined += (id, name) =>
            {
                if (!Decides) return;
                NpcDoc.Share(id);
                _stateSent = null; _sentSure = -9f;
            };
            if (_hookedOnce) return;
            _hookedOnce = true;
            NetGame.Spoke += (id, text, typed) => { if (Decides) HeardBy(id, text); };
            NetGame.VoiceWanted = id => { if (!Decides) return false; var t = Net.TransformOfPlayer(id); return All.Any(n => n != null && n.Present && n.Hears(t)); };
            NetGame.MicFrame += MyMic;
            ShopBasket.Changed += () => Tell("basket " + string.Join(",", ShopBasket.Things));
            Street.Changed += MapDirty;
            NpcDoc.Changed += Roster;
            Roster();
        }

        /// <summary>Whoever is on the host's list has someone walking about for them here, and nobody else does.</summary>
        static void Roster()
        {
            if (Net == null || Town.One == null) return;
            if (NetGame.Headless || (Application.isBatchMode && !Testing)) { /* (a companion's own game and a silent test keep the list too: where they are is still told) */ }
            var doc = NpcDoc.Now;
            foreach (var n in All.ToList()) if (n == null || n.who == null || doc.people.All(p => p.id != n.who.id)) { if (n != null) Destroy(n.gameObject); All.Remove(n); }
            foreach (var p in doc.people)
            {
                var n = Of(p.id);
                if (n == null)
                {
                    var go = new GameObject("Person " + p.name);
                    DontDestroyOnLoad(go);
                    n = go.AddComponent<Npc>();
                    n.who = p;
                }
                else
                {
                    if (Decides && n.who.home != p.home) n.Note($"[You live at {NpcDoc.PlaceName(p.home)} now.]");
                    n.who = p;
                    n._homeAt = 0;
                }
                n.name = "Person " + p.name;
                if (Decides) n.Fingerprint();
            }
        }

        string _printOf; bool _printing;

        /// <summary>The host's game: which body their file is (its fingerprint, which is what everyone is told).</summary>
        async void Fingerprint()
        {
            string path = who.avatar ?? "";
            if (_printing || path == _printOf) return;
            _printing = true;
            try
            {
                string hash = path.Length > 0 && File.Exists(path) ? await Restaurant.Looks.Register(path) : "";
                if (this == null || who == null) return;
                _printOf = path;
                if ((hash ?? "") != who.look)
                {
                    who.look = hash ?? "";
                    Debug.Log(who.look.Length > 0 ? $"[People] {Name} wears {Path.GetFileName(path)}" : $"[People] {Name} has no body yet: no avatar chosen for them (the People screen)");
                    NpcDoc.Commit();
                }
            }
            finally { _printing = false; }
            if (this != null && who != null && (who.avatar ?? "") != _printOf) Fingerprint();
        }

        /// <summary>How near this game's own player has to be for their body to be made, and how far before it is put away.</summary>
        public const float ShowWithin = 70f, HideBeyond = 85f;

        bool Near(float within)
        {
            if (Testing) return true;
            var cam = Camera.main;
            return cam != null && (cam.transform.position - _pos).sqrMagnitude < within * within;
        }

        /// <summary>Their body: made (a copy of their look) when someone here could see it, put away when nobody could.</summary>
        void Wear()
        {
            bool shown = Restaurant.Looks.Shown || Testing;
            bool want = shown && Present && Near(_body != null ? HideBeyond : ShowWithin);
            if (_body != null && (!want || _lookWorn != who.look)) Leave();
            if (!want) return;
            if (_body == null)
            {
                if (Time.time - _bodyAskedAt < 0.5f && !Restaurant.Looks.Coming(who.look)) return;
                if (_bodyAskedAt <= 0) _bodyAskedAt = Time.time;
                var body = Restaurant.Looks.BodyFor(who.look, Name, Testing);
                if (body == null) return;
                _bodyAskedAt = 0;
                body.transform.SetParent(transform, false);
                body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity;
                body.gameObject.SetActive(true);
                _body = body; _lookWorn = who.look; _sizeWorn = -1f; _tintWorn = null;
                _head = body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                var anchor = _head != null ? _head : body.transform;
                _speech = SpeechText.For(anchor, Name, SpeechText.PlayerStyles[(3 + who.num) % SpeechText.PlayerStyles.Length], false);
                var holder = new GameObject("Person's voice");
                holder.transform.SetParent(anchor, false);
                _voice = holder.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_voice);
                _voice.spatialBlend = 1f; _voice.dopplerLevel = 0; _voice.playOnAwake = false;
                Media.Falloff.Music(_voice);
                holder.AddComponent<Media.Muffle>();
                Debug.Log($"[People] {Name} has a body here");
            }
            if (!Mathf.Approximately(_sizeWorn, who.size)) { _sizeWorn = who.size; _body.transform.localScale = Vector3.one * who.size; }
            if (_tintWorn != (who.tint ?? "")) { _tintWorn = who.tint ?? ""; Tint(); }
        }

        static readonly int[] TintProps = { Shader.PropertyToID("_Color"), Shader.PropertyToID("_BaseColor"), Shader.PropertyToID("_ShadeColor") };

        /// <summary>A wash of color over the whole body. Their look's materials are shared with everyone else who wears
        /// it, so the color is given to this body's own renderers, not to the materials.</summary>
        void Tint() { if (_body != null) TintBody(_body.gameObject, _tintWorn); }

        /// <summary>The same wash for any body (the People screen's own copy of them).</summary>
        public static void TintBody(GameObject body, string hex)
        {
            if (body == null) return;
            hex ??= "";
            bool on = ColorUtility.TryParseHtmlString("#" + hex, out var tint) && hex.Length > 0;
            var block = new MaterialPropertyBlock();
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    block.Clear();
                    if (on) foreach (int p in TintProps) if (mats[i].HasProperty(p)) block.SetColor(p, mats[i].GetColor(p) * tint);
                    r.SetPropertyBlock(on ? block : null, i);
                }
            }
        }

        void Leave()
        {
            if (who != null) Games.Mess.Forget(Id);      // (paint on the body that is going goes with it)
            if (_speech != null) Destroy(_speech.gameObject);
            if (_body != null) Destroy(_body.gameObject);
            _body = null; _head = null; _speech = null; _voice = null;
        }

        public static bool InShop(Transform t) => t != null && InShopAt(t.position);
        public static bool InShopAt(Vector3 p) => ShopFloor.Current != null && ShopFloor.Current.Inside(p);

        void Update() { using (Hitches.Took("neighbors")) Every(); }
        void Every()
        {
            if (Net == null || who == null) return;
            if (!Here) { if (_body != null) Leave(); _placed = false; return; }
            if (Decides) { if (_atTable) Dine(); else Walk(); if (StoreStaff) Work.Carry(); HeartTick(); BigTick(); }
            else FollowHost();
            transform.SetPositionAndRotation(_placed && (!_offStreet || FarHeld) ? _pos : Vector3.down * 50f, Quaternion.Euler(0, _yaw, 0));
            using (Hitches.Took("neighbors' bodies")) Wear();
            if (_body != null)
            {
                _body.seated = _seated;
                _body.speed = _speedNow;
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
            }
            if (Decides && _placed)
            {
                using (Hitches.Took("neighbors' day")) { Locks(); Routine(); }
                if (_offStreet) return;
                if (StoreStaff) { Work.Tick(); Serve(); }
                // paint on them: wiped off once nobody has been near for a little while
                if (Everybody().Any(b => b.at != null && Vector3.Distance(b.at.position, _pos) < 12f)) _emptySince = Time.time;
                else if (Time.time - _emptySince > 40f && Games.Mess.OnPerson(Id) > 0) { Games.Mess.Wash(Id, true); Note("[You have wiped the paint off yourself.]"); }
                Greet();
                Mind();
            }
        }

        float _emptySince, _mouth;
        bool _seated;

        // ------------------------------------------------------------------ what people do to them (a slap, a paintball)

        readonly Dictionary<string, float> _struckAt = new Dictionary<string, float>();

        static string By(byte by) => by == Net.MyId ? Net.playerName : Net.NameOf(by) ?? "Someone";

        /// <summary>Somebody's hand hit them. Everyone hears the smack and sees the flinch; the game where they live tells them.</summary>
        public void Slapped(byte by, float hard)
        {
            if (!Decides || !Present) return;
            string w = By(by);
            Struck(w, $"{w} slapped you{(hard > 5f ? ", hard" : "")}. It stung.", "surprised", 1.5f);
        }

        /// <summary>A ball of light from the comet gloves went through them.</summary>
        public void KnockedOver(byte by)
        {
            if (!Decides || !Present) return;
            string w = By(by);
            Struck(w, $"{w} threw a crackling ball of light and it knocked you clean off your feet. You have just got up again. It tingled more than it hurt.", "surprised", 4f);
        }

        /// <summary>A paintball (or the splash of one) landed on them.</summary>
        public void Painted(byte by, string colour)
        {
            if (!Decides || !Present) return;
            string w = By(by);
            Struck(w, $"{w} shot you with {colour} paint from a paintball gun. It's on your clothes (it's only paint; you'll wipe it off when you have a quiet moment).", "surprised", 6f);
        }

        void Struck(string w, string what, string face, float noSoonerThan)
        {
            string key = w + "|" + face + "|" + what.Length;
            if (_struckAt.TryGetValue(key, out float last) && Time.time - last < noSoonerThan) return;      // (a burst of paint is one thing to notice, not thirty)
            _struckAt[key] = Time.time;
            if (_body != null) _body.SetFace(face, 2.5f);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "npc.face", who.num + "|" + face);
            _talkingWith = w; _talkingUntil = Time.time + 30f;
            _quietUntil = Mathf.Min(_quietUntil, Time.time + 0.4f);
            Notice(what, true);
            // (by themselves: the word anyone says. In the middle of a talk their mind hears of it instead.)
            if (!Engaged) Line("ouch", 4f);
        }

        internal struct Body { public string name; public Transform at; public byte id; }

        /// <summary>The players in the room (people and companions), with where they are.</summary>
        internal static IEnumerable<Body> Everybody()
        {
            if (Net == null) yield break;
            if (!NetGame.Headless) { var me = Net.TransformOfPlayer((byte)Net.MyId); if (me != null) yield return new Body { name = Net.playerName, at = me, id = (byte)Net.MyId }; }
            foreach (var p in Net.Others) if (p != null) yield return new Body { name = Net.NameOf(p.id) ?? p.playerName, at = p.transform, id = p.id };
        }

        // ------------------------------------------------------------------ the store's desk: what a customer's game tells the game where its people live

        /// <summary>From my game to the game where the store's people live (which may be mine).</summary>
        public static void Tell(string what)
        {
            if (Net == null) return;
            if (Decides) Event(Net.playerName, (byte)Net.MyId, what);
            else if (Net.InRoom) Net.SendEnvelope(RelayProtocol.HostId, "shop.event", what);
        }

        class Customer { public string name; public byte id; public bool inside; public List<string> basket = new List<string>(); public bool greeted; }
        static readonly Dictionary<string, Customer> _customers = new Dictionary<string, Customer>();

        static Customer Of(string name, byte id)
        {
            if (!_customers.TryGetValue(name, out var c)) _customers[name] = c = new Customer { name = name };
            c.id = id;
            return c;
        }

        static List<string> Ids(string list) => (list ?? "").Split(',').Select(s => s.Trim()).Where(s => Wares.Get(s) != null).Take(60).ToList();

        /// <summary>Whoever of the staff is best placed for a customer: on a register, else nearest the door.</summary>
        static Npc Front()
        {
            var f = ShopFloor.Current;
            return StaffIn.Where(n => n._working).OrderBy(n => n.Work.Till != null ? 0 : 1).ThenBy(n => f != null ? FlatDistance(n._pos, f.door) : 0f).FirstOrDefault();
        }

        static void Event(string w, byte id, string what)
        {
            var c = Of(w, id);
            string rest = what.Contains(' ') ? what.Substring(what.IndexOf(' ') + 1) : "";
            var floor = ShopFloor.Current;
            switch (what.Split(' ')[0])
            {
                case "came":
                {
                    c.inside = true; c.basket = Ids(rest);
                    var greeter = Front();
                    foreach (var n in Staff)
                    {
                        n._potterAt = 0;
                        if (n.AmInShop) n.Notice($"{w} has come into the store.", true);
                        else n.Notice($"The door chime on your phone: {w} has just gone into the store{(greeter != null ? $"; {greeter.Name} is there" : ", and nobody is there")}. You are {n.WhereAmI()}.", false);
                    }
                    // (a customer is greeted once a visit, by whoever is at the front, with no thought needed)
                    if (greeter != null && !c.greeted && !greeter.Engaged) { c.greeted = true; greeter.Line("hello", 1.5f, w); }
                    break;
                }
                case "trolley":
                    foreach (var n in StaffIn) n.Note($"[{w} put a cart back in the row.]");
                    break;
                case "left":
                    if (!c.inside) break;
                    c.inside = false; c.basket.Clear();
                    foreach (var n in StaffIn) n.Notice($"{w} has left the store.", false);
                    if (c.greeted) { var by = Front(); if (by != null && !by.Engaged && UnityEngine.Random.value < 0.6f) by.Line("bye", 0f, w); }
                    c.greeted = false;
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
                    if (parts[0] == "rung") { _rung?.TrySetResult($"rung up: {w} paid ¢{parts[1]} for {things}; it is packed in paper bags at the register"); _rung = null; }
                    else
                    {
                        string at = tillNo > 0 ? (parts[0] == "self" ? $"self-checkout {tillNo}" : $"till {tillNo}") : parts[0] == "self" ? "a self-checkout" : "a register";
                        string line = parts[0] == "self" ? $"{w} paid ¢{parts[1]} at {at}, for {things}." : $"{w} paid ¢{parts[1]} at {at}, for {things}; it is packed in paper bags.";
                        foreach (var n in StaffIn)
                        {
                            // (theirs to answer only when it was the till they are on: someone else's till is just heard about)
                            bool mine = parts[0] != "self" && n.Work.Till != null && (tillNo == 0 || n.Work.Till.number == tillNo);
                            n.Notice(line, mine);
                            if (mine && !n.Engaged) n.Line("sale", 0.6f, w);
                        }
                    }
                    break;
                }
                case "short":
                    if (_rung != null) { _rung.TrySetResult($"{w} doesn't have enough money for that basket ({rest}); they will have to put something back (the baskets by the door)"); _rung = null; }
                    else foreach (var n in StaffIn) n.Notice($"{w} tried to pay but doesn't have enough money ({rest}).", n.Work.Till != null);
                    break;
            }
        }

        static TaskCompletionSource<string> _rung;

        /// <summary>Someone at the store rang my basket up at a till: I pay, as at the till.</summary>
        static void RingMine(int number)
        {
            var floor = ShopFloor.Current;
            var till = floor != null ? floor.tills.FirstOrDefault(t => t != null && !t.self && t.number == number) ?? floor.tills.FirstOrDefault(t => t != null && !t.self) : null;
            if (till != null) till.Pay(true);
        }

        /// <summary>Why a customer's shopping can't be rung up (null: it can).</summary>
        internal static string CanRingUp(string w)
        {
            var c = _customers.Values.FirstOrDefault(x => string.Equals(x.name, (w ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (c == null || !c.inside) return w + " isn't in the store";
            if (c.basket.Count == 0) return c.name + "'s basket is empty: there is nothing to ring up";
            return null;
        }

        /// <summary>Rings up a customer's shopping at a till (whoever is at it): they pay in their own game, and what
        /// came of it is the answer.</summary>
        internal static async Task<string> RingUp(string w, int till)
        {
            var c = _customers.Values.FirstOrDefault(x => string.Equals(x.name, (w ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (c == null) return w + " isn't in the store";
            _rung = new TaskCompletionSource<string>();
            var waiting = _rung;
            if (Testing) Event(c.name, c.id, "sold rung 1.00 " + string.Join(",", c.basket));
            else if (c.id == Net.MyId) RingMine(till);
            else Net.SendEnvelope(c.id, "shop.ring", till.ToString());
            var done = await Task.WhenAny(waiting.Task, Task.Delay(6000));
            if (_rung == waiting) _rung = null;
            return done == waiting.Task ? waiting.Task.Result : "the register didn't answer; ask them to press the register themselves";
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

        string _talkingWith; float _talkingUntil, _spokeAt = -99f, _mindSpokeAt = -99f;      // (_mindSpokeAt: the last thing their mind said, not a stock line)
        string _lastOther; float _lastOtherAt = -99f, _lastHeardAt = -99f;
        int _aiTurns;

        static void HeardBy(byte id, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            HeardFrom(By(id), id, Net.TransformOfPlayer(id), text);
        }

        static bool Said(string low, string name) => name.Length >= 2 && Regex.IsMatch(low, @"(?<!\p{L})" + Regex.Escape(name.ToLowerInvariant()) + @"(?!\p{L})");

        /// <summary>Something said within earshot of some of them. However many hear it, it is one person's to answer at
        /// most: whoever was named, whoever the speaker was already talking with, the deli to whoever is on it, else
        /// whoever is nearest; and that one still judges whether it was said to them at all (people talk to each other).
        /// The rest only overhear it.</summary>
        static void HeardFrom(string w, byte id, Transform from, string text)
        {
            var heard = All.Where(n => n != null && n.Present && (from != null ? n.Hears(from) : Testing && n.StoreStaff)).ToList();
            if (heard.Count == 0) return;
            string low = text.ToLowerInvariant();
            bool deli = Regex.IsMatch(low, @"\b(deli|counter|sliced|slice|ham|gammon|salami|kolbasa|smoked salmon|carne seca|queijo)\b");
            if (deli && heard.Any(n => n.StoreStaff) && (from == null || InShop(from))) ShopBoard.DeliAsked(w);
            float Far(Npc n) => from != null ? FlatDistance(n._pos, from.position) : n.who.job == NpcDoc.Jobs.Keeper ? 0f : 1f;
            Npc to = heard.Where(n => Said(low, n.Name)).OrderBy(Far).FirstOrDefault()
                ?? (Regex.IsMatch(low, @"\bshop ?keeper\b") ? heard.Where(n => n.who.job == NpcDoc.Jobs.Keeper).OrderBy(Far).FirstOrDefault() : null)
                ?? heard.Where(n => n._talkingWith == w && Time.time < n._talkingUntil).OrderBy(Far).FirstOrDefault()
                ?? (ShopBoard.DeliWanted && Regex.IsMatch(low, @"\b(deli|counter|sliced|slice)\b") ? heard.FirstOrDefault(n => ShopBoard.Has(n.Name, ShopJobs.Deli)) : null)
                ?? heard.OrderBy(Far).First();
            foreach (var n in heard) if (n != to) n.Note($"{w} says, to {to.Name}, NOT to you (you only overhear it): \"{text.Trim()}\"");
            to.Hear(w, id, from, text, heard.Count > 1);
        }

        void Hear(string w, byte id, Transform from, string text, bool chosen)
        {
            _lastHeardAt = Time.time;
            if (StoreStaff && (from == null || InShop(from))) Of(w, id).inside = true;
            // (a companion is an AI too: two of them would talk for ever, so after a few turns it is left to rest)
            bool ai = AI.AiSpawner.Names().Any(n => string.Equals(n, w, StringComparison.OrdinalIgnoreCase));
            if (!ai) _aiTurns = 0;
            else if (++_aiTurns > 4) { Note($"{w} says: \"{text.Trim()}\" (you two have been going back and forth a while: let it rest now unless it truly matters)"); return; }
            string forWhom = MeantFor(w, from, text);
            if (forWhom != null)
            {
                Note($"{w} says, {(forWhom.Length == 0 ? "to someone else" : "to " + forWhom)}, NOT to you (you only overhear it): \"{text.Trim()}\"");
                _lastOther = w; _lastOtherAt = Time.time;
                return;
            }
            _talkingWith = w; _talkingUntil = Time.time + 30f;
            Note($"{w} says to you: \"{text.Trim()}\"");
            if (!who.talks) { if (Time.time - _spokeAt > 12f) Line("hello", 0.4f, w); return; }      // (no mind for them, ever: the host's choice)
            // spoken to: this is the one thing that wakes their mind
            if (!Engaged) Debug.Log($"[People] {Name}: {w} has spoken to them: their mind wakes");
            _engagedWith = w; _engagedUntil = Time.time + EngagedFor;
            _answer = true; _go = true;
        }

        /// <summary>Who a line was for. Null: this person. Otherwise somebody else (a name, or empty if it can't be told
        /// who): people talk to each other, and that is not theirs to answer.</summary>
        string MeantFor(string w, Transform from, string text)
        {
            string low = text.ToLowerInvariant();
            var words = Regex.Split(low, @"[^\p{L}]+").Where(x => x.Length >= 3).ToList();
            if (Said(low, Name) || Regex.IsMatch(low, @"\bexcuse me\b") || (who.job == NpcDoc.Jobs.Keeper && Regex.IsMatch(low, @"\b(shopkeeper|shop keeper)\b"))) return null;
            var others = Everybody().Where(b => b.name != w && b.at != null && (from != null ? Vector3.Distance(b.at.position, from.position) < 7f : InShop(b.at))).ToList();
            foreach (var extra in _customers.Values) if (Testing && extra.inside && extra.name != w && others.All(o => o.name != extra.name)) others.Add(new Body { name = extra.name });
            if (others.Count == 0) return null;       // nobody else to be talking to
            foreach (var o in others)
            {
                string n = (o.name ?? "").ToLowerInvariant();
                if (n.Length >= 3 && (words.Contains(n) || n.Split(' ').Any(part => part.Length >= 3 && words.Contains(part)))) return o.name;
            }
            bool withMe = (_talkingWith == w && Time.time < _talkingUntil) || Time.time - _spokeAt < 12f;
            bool withThem = _lastOther != null && _lastOther != w && Time.time - _lastOtherAt < 20f;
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
            if (StoreStaff && AmInShop && Regex.IsMatch(low, @"\b(how much|pay|paying|price|cost|ring (it|this|these|me) up|do you (have|sell|stock)|have you got|where('s| is| are) the)\b")) return null;
            return "";
        }

        // my own voice, when they live in my game: nobody else's game hears it to write it down
        static Captioner _mine;

        static void MyMic(float[] frame)
        {
            if (!Decides || Net == null) return;
            var mine = Net.TransformOfPlayer((byte)Net.MyId);
            if (!All.Any(n => n != null && n.Present && n.Hears(mine))) return;
            if (!Net.Talking && !Net.openMic) return;
            var a = Accessibility.Instance;
            if (a == null) return;
            _mine ??= new Captioner(16000);
            var said = _mine.Feed(frame);
            if (said == null) return;
            a.Transcribe(said, text => { if (!string.IsNullOrWhiteSpace(text)) HeardFrom(Net.playerName, (byte)Net.MyId, Net.TransformOfPlayer((byte)Net.MyId), text); }, true);
        }

        // ------------------------------------------------------------------ by themselves, or in a talk

        /// <summary>How long a talk lasts after the last word of it, before they are back to their day without a word.</summary>
        static float EngagedFor => 45f / Hurry;
        string _engagedWith; float _engagedUntil;
        /// <summary>Someone has spoken to them and the talk is still going: the only time their mind runs.</summary>
        public bool Engaged => _engagedWith != null && Time.time < _engagedUntil;
        /// <summary>For a test: how many times their mind has been asked anything.</summary>
        public int Thoughts { get; private set; }

        readonly List<string> _events = new List<string>();
        readonly List<JObject> _history = new List<JObject>();
        bool _thinking, _answer, _go;
        float _quietUntil, _mindDownUntil;

        void Note(string e)
        {
            _events.Add(e);
            if (_events.Count > 12) _events.RemoveAt(0);
            if (Engaged || Testing) Debug.Log($"[Shop] {Name} heard: {e}");
        }

        /// <summary>Something that happens to them. It is only ever worth a thought in the middle of a talk; by
        /// themselves they do what the day and their job have them do, and their mind stays asleep.</summary>
        void Notice(string what, bool worthAThought)
        {
            Note("[" + what + "]");
            if (worthAThought && Engaged) _go = true;
        }

        void Mind()
        {
            if (_engagedWith != null && !_thinking && Time.time >= _engagedUntil)
            {
                Debug.Log($"[People] {Name}: the talk with {_engagedWith} has lapsed: back to their day");
                _engagedWith = null; _go = false; _answer = false;
            }
            if (!Engaged) { _go = false; return; }
            if (_thinking || !_go || _events.Count == 0 || Time.time < _quietUntil || Time.time < _mindDownUntil) return;
            Thoughts++;
            Think();
        }

        /// <summary>The mind's own way out of a talk: a parting word, and they are back to their day.</summary>
        string EndTalk(string parting, bool saidAlready = false)
        {
            string with = _engagedWith ?? _talkingWith ?? "them";
            parting = Clean(parting);
            if (saidAlready) { }       // (they have just spoken: that was the parting word)
            else if (parting.Length > 0) Say(parting);
            else Line("later", 0f, with);
            _engagedWith = null; _engagedUntil = 0; _go = false; _answer = false; _ownUntil = 0; _following = null;
            _talkingUntil = Mathf.Min(_talkingUntil, Time.time + 4f);
            Debug.Log($"[People] {Name} ended the talk with {with}: back to their day");
            return "you have ended the talk and gone back to your day";
        }

        // a hello to someone who comes up to them, once in a while
        readonly Dictionary<string, float> _greeted = new Dictionary<string, float>();
        float _greetAt;

        void Greet()
        {
            if (Time.time < _greetAt) return;
            _greetAt = Time.time + 0.7f;
            if (Engaged || _thinking || Testing || Time.time - _spokeAt < 20f || Asleep) return;
            foreach (var b in Everybody())
            {
                if (b.at == null) continue;
                float d = Vector3.Distance(b.at.position, _pos);
                if (d > 3.2f || Mathf.Abs(b.at.position.y - _pos.y) > 1.6f) continue;
                if (_greeted.TryGetValue(b.name, out float at) && Time.time - at < 600f) continue;
                // (someone walking straight past isn't greeted: they have to be turned this way)
                var to = Flat(_pos - b.at.position); var f = Flat(b.at.forward);
                if (to.sqrMagnitude > 0.04f && Vector3.Angle(f, to) > 70f) continue;
                if (Media.Hearing.Walls(Media.Hearing.Head(b.at), Mouth) > 0) continue;
                _greeted[b.name] = Time.time;
                _talkingWith = b.name; _talkingUntil = Time.time + 12f;
                Line("hello", 0.3f, b.name);
                Note($"[{b.name} came up to you; you said hello.]");
                break;
            }
        }

        // ------------------------------------------------------------------ speaking

        readonly List<string> _lastSaid = new List<string>();
        int _said;      // (everything they have said, counted: a test counts on it)
        float _voiceDownUntil;
        string _voiceClip, _voiceClipOf;
        readonly Dictionary<string, int> _lineAt = new Dictionary<string, int>();

        internal static string Clean(string s)
        {
            s = Regex.Replace(s ?? "", @"\*[^*]*\*", " ");
            s = Regex.Replace(s, @"[\p{Cs}\p{So}]", "");
            s = Regex.Replace(s, @"\s+", " ").Trim().Trim('"');
            return s.Length > 240 ? s.Substring(0, 240) : s;
        }

        /// <summary>One of their own stock lines for a moment (NpcDoc.Moments), said with no mind running: the next of
        /// the set each time, in their voice (each line's sound is made once and kept). Nothing if they have none.</summary>
        internal void Line(string moment, float after = 0f, string toName = null, string dish = null)
        {
            if (!Present) return;
            List<string> set = null;
            who.lines?.TryGetValue(moment, out set);
            if (set == null && (moment == "tickets" || moment == "stop" || moment == "board")) set = NpcDoc.Usual(moment).ToList();      // (somebody made before there were conductors)
            set = (set ?? new List<string>()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            // (a hello to the one they married is its own kind of hello: Npc.Hearts.cs)
            if (moment == "hello" && toName != null && Together.Love.Hearts.Same(Together.Love.Hearts.SpouseOf(Name), toName)) { set = Together.Love.Lore.Hello.ToList(); _spouseHelloAt = Time.time; }
            if (set.Count == 0) return;
            _lineAt.TryGetValue(moment, out int at);
            if (at == 0) at = UnityEngine.Random.Range(0, set.Count);
            _lineAt[moment] = at + 1;
            string text = set[at % set.Count].Replace("{name}", toName ?? "").Replace("{dish}", dish ?? "that").Replace("{place}", dish ?? "the next station").Replace("  ", " ").Trim();
            if (after > 0f) StartCoroutine(Later(after, text)); else Say(text, true);
        }

        System.Collections.IEnumerator Later(float seconds, string text)
        {
            yield return new WaitForSeconds(seconds / Hurry);
            if (this != null && Present && !_thinking) Say(text, true);
        }

        static string LinesFolder => Path.Combine(AI.AiSpawner.Folder, "people-lines");

        void Say(string text, bool stock = false)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            _lastSaid.Add(text);
            _said++;
            if (_lastSaid.Count > 6) _lastSaid.RemoveAt(0);
            _spokeAt = Time.time;
            if (!stock) _mindSpokeAt = Time.time;
            if (_talkingWith != null) _talkingUntil = Time.time + 30f;
            if (Engaged) _engagedUntil = Time.time + EngagedFor;
            _quietUntil = Time.time + 1.5f + text.Length * 0.055f;
            Debug.Log($"[Shop] {Name} says: {text}");
            if (Decides) Together.Love.Hearts.Spoke(Name, text);      // (whoever hears them is a little closer to them)
            // aloud, in their own voice, for everyone near (nobody near enough to hear: no voice is made at all)
            var a = Accessibility.Instance;
            bool aloud = !(a == null || Application.isBatchMode || Time.time < _voiceDownUntil || !AnyoneNear());
            Show(text, !aloud);      // (with a voice coming, the words float as it says them)
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, aloud ? "npc.told" : "npc.say", who.num + "|" + text);
            if (!aloud) return;
            string voice = who.voice ?? "";
            if (_voiceClipOf != voice) { _voiceClipOf = voice; _voiceClip = AI.AiSpawner.VoiceClipOf(voice, VoiceKey); }
            string kept = null;
            if (stock)
            {
                using (var sha = System.Security.Cryptography.SHA1.Create())
                    kept = Path.Combine(LinesFolder, who.id + "-" + BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(voice + "\n" + text))).Replace("-", "").Substring(0, 20) + ".ulaw");
                try
                {
                    if (File.Exists(kept)) { Aloud(Decode(File.ReadAllBytes(kept)), text); return; }
                }
                catch (Exception) { }
            }
            if (kept == null)
            {
                // their own words, thought of just now: a sentence at a time, the first heard while the next is being made
                a.SpeakParts(text, (samples, words, i, n) =>
                {
                    if (this == null) return;
                    if (samples == null) { if (i == 0) _voiceDownUntil = Time.time + 300f; Unvoiced(words); return; }      // no speech service: text only, try again later
                    StartCoroutine(PlayPart(Media.Leveller.Whole(samples), words, i > 0));
                }, 1, null, _voiceClip ?? "");
                return;
            }
            a.SpeakAs(text, _voiceClip ?? "", samples =>
            {
                if (this == null) return;
                if (samples == null) { _voiceDownUntil = Time.time + 300f; Unvoiced(text); return; }      // no speech service: text only, try again later
                samples = Media.Leveller.Whole(samples);
                if (kept != null && HouseLayout.SaveEnabled) { try { Directory.CreateDirectory(LinesFolder); File.WriteAllBytes(kept, Encode(samples)); } catch (Exception) { } }
                Aloud(samples, text);
            });
        }

        /// <summary>Their voice saying these words, here and for everyone else: heard, and the words floating by them
        /// as they are said.</summary>
        void Aloud(float[] samples, string words)
        {
            Play(samples);
            Float(words, samples.Length / (float)_speakingRate);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "npc.voice", who.num + "|" + words, Encode(samples));
        }

        /// <summary>A voice was promised for these words and couldn't be made: they float as written, for everyone.</summary>
        void Unvoiced(string words)
        {
            Float(words, 0f);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "npc.float", who.num + "|" + words);
        }

        /// <summary>Their words by their head, for those near enough to hear: over these seconds as a voice says them,
        /// or (0) as written.</summary>
        void Float(string words, float seconds)
        {
            if (_speech == null || string.IsNullOrWhiteSpace(words)) return;
            float level = !_placed || Testing ? 1f : Net.HearingOf(Mouth);
            if (level < Media.Hearing.Faint) return;
            _speech.Rename(Name);
            _speech.SayTimed(words, seconds, level < Media.Hearing.Clear);
        }

        float _voiceFreeAt;      // when what they are saying now ends

        /// <summary>One sentence of what they are saying, when the one before it is over (with a breath between): here,
        /// and at the same moment for everyone else.</summary>
        System.Collections.IEnumerator PlayPart(float[] samples, string words, bool breath)
        {
            while (Time.unscaledTime < _voiceFreeAt + (breath ? 0.25f : 0f)) yield return null;
            _voiceFreeAt = Time.unscaledTime + samples.Length / (float)_speakingRate;
            Aloud(samples, words);
        }

        /// <summary>floating: also by their head, as written (false when a voice is about to say it: see Float).</summary>
        void Show(string text, bool floating = true)
        {
            // in the chat feed, as a player's words are: for those near enough to hear (they may be streets away, at home)
            float level = !_placed || Testing ? 1f : Net.HearingOf(Mouth);
            if (level < Media.Hearing.Faint) return;       // not heard here: not shown here
            bool faint = level < Media.Hearing.Clear;
            if (!NetGame.Headless) Net.ChatLine($"{Name}: {text}", faint);
            if (!floating || _speech == null) return;
            _speech.Rename(Name);
            _speech.Say(text, faint);
        }

        void Play(float[] samples)
        {
            if (_voice == null || samples == null || samples.Length == 0 || Application.isBatchMode) return;
            var clip = AudioClip.Create("person", samples.Length, 1, _speakingRate, false);
            clip.SetData(samples, 0);
            _speaking = samples;
            _voice.Stop();
            _voice.clip = clip;
            _voice.volume = UI.Settings.VoiceVolume;
            _voice.Play();
        }

        /// <summary>The People screen: a line in somebody's voice, for the host alone to hear (null: no speech service).</summary>
        public static void Sample(NpcData p, string text, Action<float[], int> got)
        {
            var a = Accessibility.Instance;
            if (a == null || p == null) { got(null, 0); return; }
            string key = p.was == "shopkeeper" || p.was == "shopmate" ? p.was : "person-" + (string.IsNullOrEmpty(p.id) ? "new" : p.id);
            string clip = AI.AiSpawner.VoiceClipOf(p.voice ?? "", key);
            a.SpeakAs(Clean(text), clip ?? "", samples => got(samples == null ? null : Media.Leveller.Whole(samples), _speakingRate));
        }

        internal static byte[] Encode(float[] s) { var b = new byte[s.Length]; for (int i = 0; i < s.Length; i++) b[i] = MuLaw.Encode(s[i]); return b; }
        internal static float[] Decode(byte[] b) { var s = new float[b.Length]; for (int i = 0; i < b.Length; i++) s[i] = MuLaw.Decode(b[i]); return s; }

        /// <summary>Something they should know, with no thought needed (it is there the next time they think).</summary>
        public void Told(string what) => Note("[" + what + "]");
    }
}
