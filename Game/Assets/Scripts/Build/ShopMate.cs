using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using Together.Talk;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    /// <summary>The shopkeeper's co-worker: a name, a body (a .vrm the host chooses), a voice, a personality, a house on
    /// the street, and when they take their tea break. Files in the game's data folder (ai/shopmate.json,
    /// ai/shopmate.txt), changed under World Settings > The shop > Co-worker.</summary>
    public static class ShopMateSettings
    {
        [Serializable]
        public class Data
        {
            public string name = "Sam";
            public string avatar = "";
            public string voice = "";
            /// <summary>The plot whose house they live in (empty: the house nearest the shop that isn't the shopkeeper's).</summary>
            public string home = "";
            /// <summary>Tea breaks (HH:MM, a quarter of an hour, taken in the stock room while the other keeps the shop):
            /// the co-worker's, and the shopkeeper's. Each only when the other is at work to cover.</summary>
            public string tea = "15:30", keeperTea = "11:00";
        }

        public const string DefaultPersonality =
@"You are {name}, who works at the shop on the street alongside {keeper}, who keeps it. You live a few doors along.
You are friendly, quick and practical, a bit dry, and you know the shop inside out: where everything is, what it costs, what came in today.
You like customers but don't chat for the sake of it; you help, point the way, and get back to work.
You speak plainly, in short sentences.";

        static Data _data;
        static string Folder => AI.AiSpawner.Folder;
        static string DataPath => Path.Combine(Folder, "shopmate.json");
        public static string PersonalityPath => Path.Combine(Folder, "shopmate.txt");

        public static Data Current
        {
            get
            {
                if (_data != null) return _data;
                if (Shopkeeper.Testing) return _data = new Data();      // (a test never touches the real files)
                try { _data = File.Exists(DataPath) ? JsonUtility.FromJson<Data>(File.ReadAllText(DataPath)) : null; }
                catch (Exception) { _data = null; }
                return _data ??= new Data();
            }
        }

        /// <summary>The body: the one chosen, or Avatars/coworker.vrm if someone put one there. None: no co-worker.</summary>
        public static string AvatarPath
        {
            get
            {
                var c = Current;
                if (!string.IsNullOrWhiteSpace(c.avatar) && File.Exists(c.avatar)) return c.avatar;
                string dropped = Path.Combine(NetGame.AvatarFolder, "coworker.vrm");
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
            return text.Replace("{name}", Current.name).Replace("{keeper}", ShopkeeperSettings.Current.name).Trim();
        }
    }

    /// <summary>
    /// The shopkeeper's co-worker. A leaner person than the shopkeeper, built from the same parts: a body chosen in
    /// settings, a house of their own on the street with its own key (they walk to work and home on the shop's hours,
    /// the shop's break and a tea break of their own; they lock up behind them, and answer a knock if they are in),
    /// the same map to walk by, floating words and a voice, hearing by the same reckoning as anyone. At work they do
    /// their jobs from the board (ShopBoard, ShopWork) without a thought; they think only when somebody speaks to them,
    /// with a short personality and a memory of their own.
    ///
    /// What they don't have that the shopkeeper does: they can't be slapped or painted (hands and paintballs only know
    /// the shopkeeper), they don't open or close the shop or keep its hours and locks (the shopkeeper does), they don't
    /// eat, look with their eyes, follow people or invite anyone in, they aren't given idle moments to think of their
    /// own accord, and their memory keeps notes and people (no diary of the day).
    /// </summary>
    public partial class ShopMate : MonoBehaviour, IShopHand
    {
        public static ShopMate Instance { get; private set; }
        static NetGame Net => NetGame.Instance;
        static bool Decides => Kitchen.Decides;
        static bool Testing => Shopkeeper.Testing;

        Avatars.AvatarBody _body;
        Transform _head;
        SpeechText _speech;
        AudioSource _voice;
        float[] _speaking;
        byte[] _bytes;
        string _loadedFrom, _hostsName;
        bool _loading, _hookedOnce;
        NetGame _hookedTo;

        public bool Present => _body != null;
        /// <summary>Their body is being made (the loading screen waits for it).</summary>
        public static bool Loading => Instance != null && Instance._loading;
        public static Avatars.AvatarBody BodyNow => Instance != null && Instance._body != null && Instance._body.gameObject.activeInHierarchy ? Instance._body : null;
        public static Transform RootNow => BodyNow != null ? BodyNow.transform : null;
        public static string NameNow => Decides || Instance == null || string.IsNullOrEmpty(Instance._hostsName) ? ShopMateSettings.Current.name : Instance._hostsName;
        /// <summary>Where they stand (as this game last heard), and whether they are anywhere.</summary>
        public static Vector3 Position => Instance != null ? Instance._pos : Vector3.zero;
        public static bool Here => Instance != null && Instance.Present && Instance._placed && BodyNow != null;
        public string Name => NameNow;
        public ShopWork Work { get; private set; }

        void Awake() { Instance = this; Work = new ShopWork(this); LoadMemory(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ------------------------------------------------------------------ being there

        public static void Hook()
        {
            if (Net == null) return;
            if (Instance == null) new GameObject("Shop co-worker").AddComponent<ShopMate>();
            var m = Instance;
            if (m._hookedTo == Net) return;
            m._hookedTo = Net;
            Net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind == null || !kind.StartsWith("mate.")) return;
                var me = Instance;
                if (me == null || from != RelayProtocol.HostId || Decides) return;
                switch (kind)
                {
                    case "mate.body": me._hostsName = header; me.Stand(data, "the host"); break;
                    case "mate.gone": me.Leave(); break;
                    case "mate.at": me.HeardWhere(header); break;
                    case "mate.state": HeardState(header); break;
                    case "mate.say":
                    {
                        int bar = header.IndexOf('|');
                        if (bar >= 0) { me._hostsName = header.Substring(0, bar); header = header.Substring(bar + 1); }
                        me.Show(header);
                        if (NetGame.Headless && AI.AiAgent.Instance != null && RootNow != null) AI.AiAgent.Instance.Heard(NameNow, RootNow, header, false);
                        break;
                    }
                    case "mate.voice": me.Play(Shopkeeper.Decode(data)); break;
                    case "mate.face": if (me._body != null) me._body.SetFace(header, 4f); break;
                    case "mate.emote": if (me._body != null) me._body.PlayEmote(header); break;
                }
            };
            Net.PlayerJoined += (id, name) =>
            {
                var me = Instance;
                if (me == null || !Decides) return;
                if (me._bytes != null && me._body != null) Net.SendEnvelope(id, "mate.body", ShopMateSettings.Current.name, me._bytes);
                me._stateSent = null; me._sentSure = -9f;
            };
            if (m._hookedOnce) return;
            m._hookedOnce = true;
        }

        /// <summary>The shop has been built (again).</summary>
        public static void ShopBuilt()
        {
            Hook();
            var m = Instance;
            if (m == null) return;
            m._doorsAt = 0;
            if (Application.isBatchMode && !Testing) return;
            if (Decides) m.LoadMine();
        }

        /// <summary>The host's choice of body has changed (World Settings).</summary>
        public static void Refresh()
        {
            if (Instance != null && Decides && !(Application.isBatchMode && !Testing)) Instance.LoadMine();
        }

        static string TestAvatar()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tg-mateavatar");
            return i >= 0 && i + 1 < args.Length && File.Exists(args[i + 1]) ? args[i + 1] : null;
        }

        async void LoadMine()
        {
            string path = Testing ? TestAvatar() : ShopMateSettings.AvatarPath;
            if (path == null)
            {
                if (_body != null) { Leave(); if (Net != null && Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "mate.gone", ""); }
                Debug.Log("[Shop] no co-worker: no avatar chosen for them (World Settings > The shop > Co-worker)");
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
                if (Net != null && Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "mate.body", ShopMateSettings.Current.name, bytes);
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't read the co-worker's avatar: " + e.Message); }
        }

        async void Stand(byte[] bytes, string from)
        {
            if (_loading) return;
            _loading = true;
            try
            {
                var body = await Avatars.AvatarBody.LoadAsync(bytes, "shop co-worker");
                if (this == null) { if (body != null) Destroy(body.gameObject); return; }
                if (body == null) { Debug.LogWarning("[Shop] the co-worker's avatar couldn't be loaded (" + from + ")"); return; }
                Leave();
                body.transform.SetPositionAndRotation(_placed ? _pos : Vector3.down * 50f, Quaternion.Euler(0, _yaw, 0));
                body.gameObject.SetActive(_placed && !_offStreet);
                _body = body;
                _head = body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                var anchor = _head != null ? _head : body.transform;
                _speech = SpeechText.For(anchor, Name, SpeechText.PlayerStyles[5 % SpeechText.PlayerStyles.Length], false);
                var holder = new GameObject("Co-worker voice");
                holder.transform.SetParent(anchor, false);
                _voice = holder.AddComponent<AudioSource>();
                _voice.spatialBlend = 1f; _voice.dopplerLevel = 0; _voice.playOnAwake = false;
                Media.Falloff.Music(_voice);
                holder.AddComponent<Media.Muffle>();
                Debug.Log($"[Shop] the co-worker, {Name}, has a body ({from})");
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't stand the co-worker: " + e.Message); }
            finally { _loading = false; }
        }

        void Leave()
        {
            Work?.Stop();
            if (_speech != null) Destroy(_speech.gameObject);
            if (_body != null) Destroy(_body.gameObject);
            _body = null; _head = null; _speech = null; _voice = null;
        }

        float _mouth;

        void Update()
        {
            if (Net == null || _body == null) return;
            _body.seated = false;
            if (Decides) { Walk(); Work.Carry(); SendWhere(); }
            else FollowHost();
            if (_speech != null && _head != null) _speech.SetAnchor(_head);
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
                Day();
                Work.Tick();
                Mind();
                HoldDoors();
                Serve();
            }
        }

        // ------------------------------------------------------------------ what the board sees of them

        public string HandName => Name;
        public bool HandHere => Present && _placed && !_offStreet;
        public Vector3 HandPos => _pos;
        public float HandYaw => _yaw;
        public bool HandWalking => Walking;
        public bool HandWorking => _working;
        public bool HandFree => !_thinking && Time.time > _ownUntil && Time.time - _spokeAt > 20f && _knockDoor == null;
        public string HandAway => _away;
        public bool HandGo(Vector3 at, Vector3? look, bool exact, string what)
        {
            if (!Route(at, exact, out _)) return false;
            _goingTo = null; _errand = what; _lookAfter = look;
            return true;
        }
        public void HandLook(Vector3 at) => _lookAfter = at;

        /// <summary>Something they should know, with no thought needed.</summary>
        public void Told(string what) => Note("[" + what + "]");

        // ------------------------------------------------------------------ where things are

        public bool InShop => _placed && ShopFloor.Current != null && ShopFloor.Current.Inside(_pos);

        /// <summary>The house they live in: the one chosen, else the house nearest the shop that isn't the shopkeeper's.</summary>
        public static StreetDoc.Plot HomePlot()
        {
            var doc = Street.Doc;
            if (doc == null) return null;
            var keeper = Shopkeeper.HomePlot();
            var houses = doc.plots.Where(p => !p.shop && p.Doc != null && p.Doc.rooms.Count > 0 && p != keeper).ToList();
            var chosen = houses.FirstOrDefault(p => p.id == ShopMateSettings.Current.home);
            if (chosen != null) return chosen;
            var shop = doc.plots.FirstOrDefault(p => p.shop);
            return houses.OrderBy(p => shop != null ? (p.Centre - shop.Centre).sqrMagnitude : 0f).FirstOrDefault();
        }

        public static string HomeName()
        {
            var p = HomePlot();
            return p != null ? p.name : "Off the street (no other house)";
        }

        /// <summary>World Settings: the next house along (not the shopkeeper's) becomes theirs.</summary>
        public static void NextHome()
        {
            var doc = Street.Doc;
            if (doc == null) return;
            var keeper = Shopkeeper.HomePlot();
            var houses = doc.plots.Where(p => !p.shop && p.Doc != null && p.Doc.rooms.Count > 0 && p != keeper).ToList();
            if (houses.Count == 0) return;
            int at = houses.IndexOf(HomePlot());
            ShopMateSettings.Current.home = houses[(at + 1) % houses.Count].id;
            ShopMateSettings.Save();
            if (Instance != null) Instance._homeDoors.Clear();
        }

        bool InHomeAt(Vector3 world)
        {
            var home = HomePlot();
            return home != null && Mathf.Abs(world.y - 0.5f) < 3f && Shopkeeper.RoomIn(home, world) != null;
        }

        bool AmHome => _placed && InHomeAt(_pos);
        // (for the test)
        internal bool AtHome => AmHome;
        internal List<Door> HomeDoors => _homeDoors;
        internal Door HeldDoor => _held;
        internal bool InStockroom => _placed && ShopFloor.Current != null && Vector3.Dot(_pos - ShopFloor.Current.door, ShopFloor.Current.inward) > CornerShop.Sales + 0.3f;
        internal string WhereNow => WhereAmI();

        string WhereIs(Vector3 p)
        {
            var floor = ShopFloor.Current;
            if (floor != null && floor.Inside(p)) return Shopkeeper.ShopSpot(p, true);
            var home = HomePlot();
            if (home != null)
            {
                var room = Shopkeeper.RoomIn(home, p);
                if (room != null) return "at home, in your " + room.name.ToLowerInvariant();
            }
            return "out on the street";
        }

        string WhereAmI() => _offStreet ? "away from the street (at home, off it)" : _placed ? WhereIs(_pos) : "nowhere yet";

        List<Shopkeeper.Place> Places()
        {
            var list = Shopkeeper.ShopPlaces();
            foreach (var b in Shopkeeper.Everybody())
            {
                if (b.at == null) continue;
                var from = Flat(_pos - b.at.position);
                list.Add(new Shopkeeper.Place { name = b.name, at = b.at.position + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.2f, look = b.at.position, listed = false });
            }
            var keeper = Shopkeeper.Instance;
            if (keeper != null && Shopkeeper.RootNow != null)
            {
                var k = Shopkeeper.RootNow.position;
                var from = Flat(_pos - k);
                list.Add(new Shopkeeper.Place { name = Shopkeeper.NameNow, at = k + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.2f, look = k, listed = false });
            }
            var home = HomePlot();
            if (home != null && home.Doc != null && home.Doc.storeys.Count > 0)
            {
                var ground = home.Doc.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
                foreach (var r in home.Doc.RoomsOn(ground.id).Where(r => !r.Outdoor).OrderBy(r => r.kind == "hall" ? 1 : 0))
                    list.Add(new Shopkeeper.Place { name = "your " + r.name.ToLowerInvariant() + " at home", at = PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, ground.z + 0.05f) });
            }
            return list;
        }

        Shopkeeper.Place FindPlace(string what) => Shopkeeper.FindIn(Places(), what);

        string HomeRoom(bool bed)
        {
            var places = Places().Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal)).ToList();
            if (places.Count == 0) return null;
            var p = bed ? places.FirstOrDefault(x => x.name.Contains("bedroom")) : null;
            return (p ?? places[0]).name;
        }

        // ------------------------------------------------------------------ walking (on the shopkeeper's map)

        Vector3 _pos;
        float _yaw, _speedNow;
        bool _placed, _offStreet;
        List<Vector3> _route;
        int _routeAt;
        string _goingTo, _errand;
        Vector3? _lookAfter;
        bool Walking => _route != null;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static float FlatDistance(Vector3 a, Vector3 b) => Vector3.Distance(Flat(a), Flat(b));

        /// <summary>Where they are when the world starts: at work in working hours, else at home.</summary>
        void PlaceAtStart()
        {
            var floor = ShopFloor.Current;
            if (_placed || floor == null || !Shopkeeper.MapReady) return;
            bool work = WorkNow(out _);
            Vector3 at;
            if (work) at = Shopkeeper.StockSpot(floor, 0.8f);
            else
            {
                var p = FindPlace(HomeRoom(Shopkeeper.Night(Shopkeeper.NowMinute)) ?? "");
                if (p == null) { _offStreet = true; at = OutsideShop(floor); }
                else at = p.at;
            }
            if (!NavMesh.SamplePosition(at, out var hit, 3f, NavMesh.AllAreas)) return;
            _pos = hit.position; _yaw = 0; _placed = true;
            if (_body != null) _body.gameObject.SetActive(!_offStreet);
            Debug.Log($"[Shop] the co-worker, {Name}, starts {WhereAmI()}; home is {HomeName()}");
        }

        static Vector3 OutsideShop(ShopFloor floor) => new Vector3(floor.door.x, floor.trolleyBay.y, floor.door.z) - floor.inward * 2.5f;

        bool Route(Vector3 target, bool exact, out float length)
        {
            length = 0;
            if (!Shopkeeper.MapReady) return false;
            if (!NavMesh.SamplePosition(_pos, out var a, 3f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(target, out var b, 3f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid || path.corners.Length == 0) return false;
            var corners = path.corners.ToList();
            if (exact && path.status == NavMeshPathStatus.PathComplete && FlatDistance(corners[corners.Count - 1], target) < 1.5f) corners.Add(target);
            for (int i = 1; i < corners.Count; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            _route = corners; _routeAt = 0;
            return true;
        }

        string GoToPlace(string what)
        {
            if (!_placed) return "you aren't anywhere yet";
            var p = FindPlace(what);
            if (p == null) return "you don't know anywhere called that. Places you know: " + string.Join("; ", Places().Where(x => x.listed).Select(x => x.name)) + "; the shelf of anything the shop sells; anyone near you by name";
            if (FlatDistance(_pos, p.at) < 0.45f) { _lookAfter = p.look; return "you are already there"; }
            if (!Route(p.at, p.exact, out float len)) return "there is no way to walk there from where you are";
            _goingTo = p.name; _errand = null; _lookAfter = p.look;
            return $"you set off for {p.name}: about {len:0} m. You will be told when you arrive; you can talk as you walk.";
        }

        void Arrived()
        {
            string where = _goingTo;
            _route = null; _goingTo = null; _errand = null;
            if (where == null) return;
            Debug.Log($"[Shop] {Name} arrived at {where}: {WhereAmI()}");
            if (_quietArrival) { _quietArrival = false; return; }
            Notice($"You have arrived at {where}: you are now {WhereAmI()}.", false);
        }

        bool _quietArrival;
        readonly List<Door> _homeDoors = new List<Door>();
        static readonly HashSet<int> _homeIds = new HashSet<int>();

        /// <summary>One of their own doors (the outside doors of their house).</summary>
        public static bool IsHomeDoor(Door d) => d != null && (Decides ? Instance != null && Instance._homeDoors.Contains(d) : _homeIds.Contains(d.Id));
        bool HasKey(Door d) => _homeDoors.Contains(d) || Shopkeeper.IsShopDoor(d);
        /// <summary>Are they on their way through this door just now (it mustn't be locked on them)?</summary>
        public static bool Through(Door d) => Instance != null && Instance.Walking && d != null && FlatDistance(Instance._pos, d.Doorway) < 2.4f;

        void Walk()
        {
            if (!_placed)
            {
                PlaceAtStart();
                if (!_placed) { if (_body.gameObject.activeSelf) _body.gameObject.SetActive(false); return; }
            }
            if (_body.gameObject.activeSelf == _offStreet) _body.gameObject.SetActive(!_offStreet);
            float dt = Time.deltaTime, pace = Shopkeeper.WalkSpeed * Shopkeeper.Hurry, speed = 0f;
            if (_route != null)
            {
                var target = _route[_routeAt];
                var flat = Flat(target - _pos);
                if (flat.magnitude < 0.06f)
                {
                    _pos.y = target.y;
                    if (++_routeAt >= _route.Count) Arrived();
                }
                else
                {
                    var dir = flat.normalized;
                    var want = dir * Shopkeeper.WalkSpeed;
                    bool hold = false;
                    foreach (var d in Door.All)
                    {
                        if (d == null || d.worksAnother != null || !d.InTheWay(_pos, want)) continue;
                        if (d.State != 0) { if (d.Moving) hold = true; continue; }
                        if (d.locked && HasKey(d)) Net.SetDoorLock(d, false);
                        if (d.locked || !d.WalkThrough)
                        {
                            _route = null; _goingTo = null; _errand = null;
                            Debug.Log($"[Shop] {Name} found a locked door in the way, {WhereAmI()}");
                            break;
                        }
                        if (Time.time - d.askedAt > 0.6f) Net.RequestDoor(d, d.StateWanted(_pos));
                        hold = true;
                    }
                    if (_route != null && !hold)
                    {
                        float step = Mathf.Min(pace * dt, flat.magnitude);
                        _pos += dir * step;
                        _pos.y = Mathf.MoveTowards(_pos.y, target.y, pace * dt);
                        speed = Shopkeeper.WalkSpeed;
                        _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(dir).eulerAngles.y, 1f - Mathf.Exp(-10f * dt));
                    }
                }
            }
            if (_route == null)
            {
                // standing: turned to whoever they are talking with, else whoever is close, else the way their work faces
                Transform to = null; float best = 99f;
                foreach (var t in Shopkeeper.Everybody())
                {
                    if (t.at == null) continue;
                    float d = FlatDistance(t.at.position, _pos);
                    bool with = t.name == _talkingWith && Time.time < _talkingUntil;
                    if (d > (with ? 9f : 3f)) continue;
                    if (with) d -= 50f;
                    if (d < best) { best = d; to = t.at; }
                }
                Vector3? look = to != null ? to.position : _lookAfter;
                if (look.HasValue)
                {
                    var d = Flat(look.Value - _pos);
                    if (d.sqrMagnitude > 0.04f) _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(d).eulerAngles.y, 1f - Mathf.Exp(-3f * dt));
                }
            }
            _speedNow = Mathf.Lerp(_speedNow, speed, 1f - Mathf.Exp(-12f * dt));
            _body.speed = _speedNow;
            _body.transform.SetPositionAndRotation(_pos, Quaternion.Euler(0, _yaw, 0));
        }

        /// <summary>A door they are standing in is not shut on them (the game that decides shuts doors nobody is at).</summary>
        void HoldDoors()
        {
            foreach (var d in Door.All)
                if (d != null && d.State != 0 && d.SomeoneAt(_pos)) d.clearSince = -1f;
        }

        // ------------------------------------------------------------------ everyone else's game is told where they are

        Vector3 _sentPos, _tPos; float _sentYaw, _sentAt = -9f, _sentSure = -9f, _tYaw, _tSpeed; bool _tHave;
        string _stateSent;

        void SendWhere()
        {
            if (!_placed || Net == null || !Net.InRoom) return;
            bool moved = (_pos - _sentPos).sqrMagnitude > 0.0001f || Mathf.Abs(Mathf.DeltaAngle(_yaw, _sentYaw)) > 0.5f;
            bool sure = Time.time - _sentSure > 1.5f;
            if (!(moved && Time.time - _sentAt > 0.1f) && !sure) return;
            _sentPos = _pos; _sentYaw = _yaw; _sentAt = Time.time;
            if (sure) _sentSure = Time.time;
            var c = CultureInfo.InvariantCulture;
            Net.SendEnvelope(NetGame.Everyone, "mate.at", string.Join(",", _pos.x.ToString("0.00", c), _pos.y.ToString("0.00", c), _pos.z.ToString("0.00", c), _yaw.ToString("0", c), _speedNow.ToString("0.0", c), _offStreet ? "1" : "0"), null, !sure);
        }

        void HeardWhere(string header)
        {
            var p = (header ?? "").Split(',');
            var c = CultureInfo.InvariantCulture;
            if (p.Length < 5 || !float.TryParse(p[0], NumberStyles.Float, c, out float x) || !float.TryParse(p[1], NumberStyles.Float, c, out float y) || !float.TryParse(p[2], NumberStyles.Float, c, out float z)
                || !float.TryParse(p[3], NumberStyles.Float, c, out float yaw) || !float.TryParse(p[4], NumberStyles.Float, c, out float speed)) return;
            _tPos = new Vector3(x, y, z); _tYaw = yaw; _tSpeed = Mathf.Clamp(speed, 0f, 3f);
            _offStreet = p.Length > 5 && p[5] == "1";
            if (!_tHave) { _tHave = true; _pos = _tPos; _yaw = _tYaw; }
        }

        void FollowHost()
        {
            bool show = _tHave && !_offStreet;
            if (_body.gameObject.activeSelf != show) _body.gameObject.SetActive(show);
            if (!_tHave) return;
            float dt = Time.deltaTime;
            _placed = true;
            _pos = (_tPos - _pos).sqrMagnitude > 25f ? _tPos : Vector3.Lerp(_pos, _tPos, 1f - Mathf.Exp(-10f * dt));
            _yaw = Mathf.LerpAngle(_yaw, _tYaw, 1f - Mathf.Exp(-10f * dt));
            _body.speed = Mathf.Lerp(_body.speed, _tSpeed, 1f - Mathf.Exp(-12f * dt));
            _body.transform.SetPositionAndRotation(_pos, Quaternion.Euler(0, _yaw, 0));
        }

        static void HeardState(string header)
        {
            try
            {
                var h = JObject.Parse(header);
                _homeIds.Clear();
                foreach (var i in h["home"] as JArray ?? new JArray()) _homeIds.Add((int)i);
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ their day (the shop's hours)

        bool _working;
        string _away;
        float _dayAt, _ownUntil, _commute = 60f, _commuteAt = -999f, _potterAt, _doorsAt, _locksAt;
        bool _bedDone;
        Shopkeeper.DayPart _part = (Shopkeeper.DayPart)(-1);

        static int TeaFrom => Shopkeeper.Minutes(ShopMateSettings.Current.tea, 15 * 60 + 30);
        /// <summary>Is it their tea break (a quarter of an hour, while the shopkeeper is at work to cover)?</summary>
        bool TeaNow(int t) => Shopkeeper.PartNow == Shopkeeper.DayPart.Open && t >= TeaFrom && t < TeaFrom + 15 && Shopkeeper.Instance != null && Shopkeeper.Instance.Present && Shopkeeper.Instance.CoversFor;

        bool WorkNow(out Shopkeeper.DayPart part)
        {
            part = Shopkeeper.PartNow;
            bool hasHome = HomePlot() != null;
            if (part == Shopkeeper.DayPart.Off) return false;
            if (part != Shopkeeper.DayPart.Break) return true;
            return Shopkeeper.BreakAtWork(_commute, hasHome);
        }

        void MeasureCommute()
        {
            var floor = ShopFloor.Current;
            if (!Shopkeeper.MapReady || floor == null || Time.time - _commuteAt < 60f) return;
            _commuteAt = Time.time;
            var home = HomeRoom(false);
            var p = home != null ? FindPlace(home) : null;
            if (p == null) return;
            if (!NavMesh.SamplePosition(p.at, out var a, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(floor.stockroom, out var b, 3f, NavMesh.AllAreas)) return;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return;
            float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            _commute = len / Shopkeeper.WalkSpeed + 6f;
        }

        bool Busy => _thinking || Time.time < _ownUntil || Time.time - _spokeAt < 30f || _knockDoor != null;

        bool SetOff(string place, string why)
        {
            string said = GoToPlace(place);
            if (!said.StartsWith("you set off", StringComparison.Ordinal)) return false;
            _quietArrival = true;
            if (why != null) Note("[" + why + "]");
            return true;
        }

        void Day()
        {
            var floor = ShopFloor.Current;
            if (Time.time < _dayAt || !_placed || !Shopkeeper.MapReady || floor == null) return;
            _dayAt = Time.time + 1f;
            MeasureCommute();
            int t = Shopkeeper.NowMinute;
            bool work = WorkNow(out var part);
            bool tea = work && TeaNow(t);
            if (part != _part)
            {
                bool first = (int)_part < 0;
                _part = part;
                if (part != Shopkeeper.DayPart.Off) _bedDone = false;
                if (!first) Debug.Log($"[Shop] {Name}'s day: {part} ({Shopkeeper.Clock(t)})");
            }
            bool inStock = Vector3.Dot(_pos - floor.door, floor.inward) > CornerShop.Sales + 0.3f;
            // (out of the shop on its business, a trolley, is still at work)
            bool atWork = InShop || Work.Out;
            _working = work && !tea && atWork && part != Shopkeeper.DayPart.Break && !_offStreet;
            _away = !work ? (part == Shopkeeper.DayPart.Break ? "is on the shop's break" : "has gone home") : tea ? "is on a tea break" : part == Shopkeeper.DayPart.Break ? "is on the shop's break" : !atWork ? "is on the way in" : null;
            if (Walking) return;

            if (work && _offStreet)
            {
                // (no house on the street: they come along it from elsewhere, and are seen from the shop door)
                _offStreet = false; _pos = OutsideShop(floor);
                if (NavMesh.SamplePosition(_pos, out var hit, 3f, NavMesh.AllAreas)) _pos = hit.position;
                SetOff("the stock room", $"It is {Shopkeeper.Clock(t)}: you have come in to work.");
                return;
            }
            if (tea)
            {
                if (!inStock && !Busy) SetOff("the stock room", $"It is {Shopkeeper.Clock(t)}: your tea break, a quarter of an hour in the stock room. {Shopkeeper.NameNow} keeps the shop.");
                return;
            }
            if (work && !atWork)
            {
                if (Busy) return;
                SetOff("the stock room", $"It is {Shopkeeper.Clock(t)}: you lock up and set off for work.");
                return;
            }
            if (!work && !AmHome)
            {
                if (Busy && !InShop) return;
                var room = HomeRoom(false);
                if (room == null)
                {
                    // no house of theirs on the street: out of the door and away
                    if (FlatDistance(_pos, OutsideShop(floor)) > 1f) { Route(OutsideShop(floor), false, out _); _goingTo = null; _quietArrival = true; }
                    else { _offStreet = true; Debug.Log($"[Shop] {Name} has gone home (off the street)"); }
                    return;
                }
                SetOff(room, part == Shopkeeper.DayPart.Break ? "The shop's break: you go home for it." : "Your day at work is over: you go home.");
                return;
            }
            if (Busy) return;
            if (!work && AmHome && Shopkeeper.Night(t))
            {
                if (!_bedDone) { _bedDone = true; var bed = HomeRoom(true); if (bed != null && !WhereAmI().Contains("bedroom")) SetOff(bed, "Bedtime."); }
                return;
            }
            if (!work && AmHome && !Testing)
            {
                if (_potterAt <= 0) _potterAt = Time.time + UnityEngine.Random.Range(150f, 320f);
                if (Time.time < _potterAt) return;
                _potterAt = Time.time + UnityEngine.Random.Range(150f, 320f);
                var rooms = Places().Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal) && FlatDistance(p.at, _pos) > 1.5f).ToList();
                if (rooms.Count > 0) SetOff(rooms[UnityEngine.Random.Range(0, rooms.Count)].name, null);
            }
        }

        // ------------------------------------------------------------------ their doors at home, and a knock

        void Locks()
        {
            if (Time.time < _locksAt) return;
            _locksAt = Time.time + 0.4f;
            if (Time.time > _doorsAt)
            {
                _doorsAt = Time.time + 3f;
                var home = HomePlot();
                int before = _homeDoors.Count;
                Shopkeeper.DoorsOf(home, home?.Doc, _homeDoors);
                if (before != _homeDoors.Count) Debug.Log($"[Shop] {Name}'s doors: {_homeDoors.Count} at home ({HomeName()})");
            }
            var people = Shopkeeper.Everybody().Where(b => b.at != null).ToList();
            bool othersHome = people.Any(b => InHomeAt(b.at.position));
            if (_held != null && FlatDistance(_pos, _held.Doorway) > 3.5f) _held = null;
            if (_held != null && Time.time - _heldAt > 90f && !people.Any(b => FlatDistance(b.at.position, _held.Doorway) < 4f)) { if (_held.State != 0) Net.RequestDoor(_held, 0); _held = null; }
            foreach (var d in _homeDoors)
            {
                if (d == null) continue;
                bool want = !othersHome && d != _held;
                if (d.locked == want) continue;
                if (want && (Walking && FlatDistance(_pos, d.Doorway) < 2.4f || people.Any(b => d.SomeoneAt(b.at.position)) && d.State != 0)) continue;
                Net.SetDoorLock(d, want);
            }
            if (Net != null && Net.InRoom)
            {
                var state = new JObject { ["home"] = new JArray(_homeDoors.Where(d => d != null).Select(d => d.Id)) }.ToString(Formatting.None);
                if (state != _stateSent) { _stateSent = state; Net.SendEnvelope(NetGame.Everyone, "mate.state", state); }
            }
        }

        Door _held, _knockDoor;
        float _heldAt, _knockAt;

        /// <summary>Someone knocked at their front (or back) door. If they are in and awake, they go and open it.</summary>
        public void HeardKnock(string who, Door door)
        {
            if (!Present || !_placed) return;
            Debug.Log($"[Shop] {who} knocked at {Name}'s door; {Name} is {WhereAmI()}");
            if (!AmHome) return;
            if (Shopkeeper.Night(Shopkeeper.NowMinute)) { Note($"[Knocking at your door in the night: you don't get up for it.]"); return; }
            if (_knockDoor != null) return;
            _knockDoor = door; _knockAt = Time.time;
            AnswerDoor(who, door);
        }

        async void AnswerDoor(string who, Door door)
        {
            Vector3 n = Vector3.Cross(Vector3.up, door.Along);
            Vector3 foot = door.Doorway; foot.y = _pos.y;
            Vector3 inner = Vector3.Dot(Flat(_pos - foot), n) >= 0 ? n : -n;
            if (FlatDistance(_pos, foot + inner * 1.0f) > 0.5f && Route(foot + inner * 1.0f, false, out _))
            {
                _goingTo = null; _errand = "the door"; _lookAfter = foot - inner * 2f;
                float until = Time.time + 40f;
                while (Walking && Time.time < until) await Task.Delay(100);
                if (this == null) return;
            }
            _held = door; _heldAt = Time.time;
            Net.SetDoorLock(door, false);
            Net.RequestDoor(door, door.StateWanted(_pos), true);
            _knockDoor = null;
            var there = Shopkeeper.Everybody().Where(b => b.at != null && FlatDistance(b.at.position, foot) < 4f).Select(b => b.name).ToList();
            Notice($"{who} knocked at your door; you have opened it: {(there.Count == 0 ? "nobody is there now" : "it is " + string.Join(" and ", there))}.", there.Count > 0);
            _ownUntil = Time.time + 90f;
        }

        // ------------------------------------------------------------------ a word without a thought

        float _servedAt;
        readonly Dictionary<string, float> _waiting = new Dictionary<string, float>();
        static readonly string[] Next = { "Next, please.", "I can take you here.", "Over here, I'm free." };
        static readonly string[] DeliLines = { "What can I get you?", "Hello. What would you like from the counter?" };

        /// <summary>Someone waiting at their till or the deli counter for a while with nobody talking to them gets the
        /// usual word (no thought needed; their mind takes over when they answer).</summary>
        void Serve()
        {
            if (Time.time - _servedAt < 20f || !_working || Walking || _thinking || Time.time - _spokeAt < 15f) return;
            var floor = ShopFloor.Current;
            var till = Work.Till;
            foreach (var c in Shopkeeper.Customers())
            {
                if (!c.at.HasValue) continue;
                bool atTill = till != null && FlatDistance(c.at.Value, till.customer) < 1.6f && c.basket > 0;
                bool atDeli = !atTill && ShopBoard.Has(Name, ShopJobs.Deli) && FlatDistance(c.at.Value, floor.counterCustomer) < 1.6f && FlatDistance(_pos, floor.counter) < 1f;
                if (!atTill && !atDeli) { _waiting.Remove(c.name); continue; }
                if (!_waiting.TryGetValue(c.name, out float since)) { _waiting[c.name] = Time.time; continue; }
                if (Time.time - since < 6f) continue;
                _waiting[c.name] = Time.time + 600f;     // (once a visit to the till)
                _servedAt = Time.time;
                var lines = atTill ? Next : DeliLines;
                Say(lines[UnityEngine.Random.Range(0, lines.Length)]);
                Note($"[{c.name} is waiting at {(atTill ? "your till with their shopping" : "the deli counter")}; you said the usual word.]");
                break;
            }
        }
    }
}
