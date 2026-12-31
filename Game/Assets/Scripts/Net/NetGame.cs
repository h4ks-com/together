using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Net
{
    /// <summary>
    /// The multiplayer session: hosting or joining through the relay, showing the other players, and keeping the shared
    /// things in step (where everyone is, the time of day, who is wearing which jacket, chat).
    /// The host's game is the one that decides; guests ask the host and show what it tells them.
    /// </summary>
    public partial class NetGame : MonoBehaviour
    {
        public static NetGame Instance { get; private set; }

        const byte MsgState = 1, MsgMood = 3, MsgJacketRequest = 4, MsgJacketState = 5, MsgChat = 6, MsgSnapshot = 7;
        const float SendRate = 1f / 20f;

        public string relayAddress = "127.0.0.1";
        public int relayPort = RelayProtocol.DefaultPort;
        public string relayKey = "";
        public string playerName = "Player";
        public string joinCode = "";

        public bool InRoom => _client != null && _client.Connected;
        public bool IsHost => _client != null && _client.IsHost;
        public int MyId => InRoom ? _client.MyId : 0;
        public string Status { get; private set; } = "Not connected. Playing alone.";

        RelayClient _client;
        readonly Dictionary<byte, RemotePlayer> _players = new Dictionary<byte, RemotePlayer>();
        readonly Dictionary<byte, string> _names = new Dictionary<byte, string>();
        readonly NetDataWriter _w = new NetDataWriter();
        readonly List<(string text, float until, bool faint)> _chat = new List<(string, float, bool)>();
        FirstPersonController _me;
        MoodController _moods;
        float _sendTimer, _logTimer;
        bool _typing, _autoTest, _settingsFromArgs;
        bool _menu => Together.UI.MainMenu.Instance != null && Together.UI.MainMenu.Instance.IsOpen;
        public string InviteCode => _client != null ? _client.Code : "";
        string _chatLine = "";

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            Instance = this;
            Headless = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-ai") >= 0;
            if (Headless) Application.targetFrameRate = 60;      // no window: no need to run flat out (but steady, for her voice)
            relayAddress = PlayerPrefs.GetString("tg.relay", relayAddress);
            relayPort = PlayerPrefs.GetInt("tg.port", relayPort);
            relayKey = PlayerPrefs.GetString("tg.key", relayKey);
            playerName = PlayerPrefs.GetString("tg.name", Environment.UserName);
            avatarPath = PlayerPrefs.GetString("tg.avatar", "");
        }

        void Start()
        {
            Together.UI.StartupClock.Mark("the game's own start (before this, Unity loading itself)");
            _me = FindFirstObjectByType<FirstPersonController>();
            _moods = FindFirstObjectByType<MoodController>();
            MoodController.UserChanged += OnMoodChangedHere;
            VoiceStart();
            TalkStart();

            // Command line, for starting straight into a room (and for automated tests):
            //   -tg-relay <address> -tg-port <n> -tg-key <key> -tg-name <name>   then  -tg-host   or   -tg-join <code>
            var args = Environment.GetCommandLineArgs();
            string Arg(string flag)
            {
                int i = Array.IndexOf(args, flag);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
            bool fromArgs = false;
            if (Arg("-tg-relay") != null) { relayAddress = Arg("-tg-relay"); fromArgs = true; }
            if (Arg("-tg-port") != null) int.TryParse(Arg("-tg-port"), out relayPort);
            if (Arg("-tg-key") != null) relayKey = Arg("-tg-key");
            if (Arg("-tg-name") != null) playerName = Arg("-tg-name");
            if (Arg("-tg-avatar") != null) avatarPath = Arg("-tg-avatar") == "none" ? "" : Arg("-tg-avatar");
            _autoTest = Array.IndexOf(args, "-tg-autotest") >= 0;
            // (decided before the avatar loads: a run started with settings on the command line, an AI's for one, must
            // never save them as this computer's player's own)
            _settingsFromArgs = fromArgs || _autoTest || Headless;
            IdentityStart(args);      // this computer's key (made the first time, on a thread)
            Together.Town.Town.Ensure();      // (the island is thought out on a thread from now, while the house and the street go up)
            if (!string.IsNullOrWhiteSpace(avatarPath)) LoadMyAvatar();
            // an AI's copy, or a test copy, is no screen to cast to (and the YouTube player's browser plays its sound outside the
            // game's own volume, so a test copy must never start it)
            if (!Headless && !_autoTest) { TvStart(); YtStart(); }
            RadioStart();
            BuildStart();
            HandsStart();
            // the phone: everyone's game has one (an AI's too, without a screen); the key only where someone plays
            Together.Phone.PhoneHub.Ensure();
            PhoneShown += Together.Phone.PhoneDevice.OnShown;
            Together.Phone.PhoneDevice.StartWatching();
            Together.Phone.WebDisplays.Begin(this);
            if (_autoTest) AudioListener.volume = 0f;      // automated runs must never make a sound on the computer
            if (Array.IndexOf(args, "-tg-host") >= 0) Host();
            else if (Arg("-tg-join") != null) { joinCode = Arg("-tg-join"); Join(); }
            if (Together.Avatars.AvatarLineup.Requested(out _, out _)) { gameObject.AddComponent<Together.Avatars.AvatarLineup>(); return; }
            if (Together.UI.MainMenu.Instance == null) Together.UI.MainMenu.Create();
            Together.UI.Settings.Apply();
            // automated runs never make a sound on the computer (after the saved volume is applied, or it would win)
            if (_autoTest) AudioListener.volume = 0f;
            AiStart();
            if (Array.IndexOf(args, "-tg-actingtest") >= 0) StartCoroutine(ActingTest());
            if (Array.IndexOf(args, "-tg-emojitype") >= 0) StartCoroutine(EmojiTypeTest());
            if (Array.IndexOf(args, "-tg-emojipick") >= 0) StartCoroutine(EmojiPickTest());
            if (Array.IndexOf(args, "-tg-loading") >= 0) StartCoroutine(LoadingForTest());
            if (GameScene.Asked != null) StartCoroutine(AskedFor(GameScene.Asked, GameScene.Code));      // (what was pressed at the start menu)
            else if (!_autoTest && !InRoom && Array.IndexOf(args, "-tg-host") < 0 && Arg("-tg-join") == null) Together.UI.MainMenu.Instance.Open(false);
        }

        void OnDestroy()
        {
            MoodController.UserChanged -= OnMoodChangedHere;
            VoiceStop();
            TvStop();
            _client?.Stop();
        }

        void OnApplicationQuit()
        {
            _client?.Stop();
            Together.AI.AiSpawner.Stop();      // an AI I brought in goes when I do
        }

        // ------------------------------------------------------------------ hosting and joining

        public void Host() { _reopening = 0; _wasIn = null; Connect(true); }
        public void Join() { _reopening = 0; _wasIn = null; Connect(false); }

        void Connect(bool host)
        {
            Leave(false);
            IdentityReset();
            HouseComingReset();
            if (!_settingsFromArgs)      // settings given on the command line (tests, shortcuts) are for that run only
            {
                PlayerPrefs.SetString("tg.relay", relayAddress);
                PlayerPrefs.SetInt("tg.port", relayPort);
                PlayerPrefs.SetString("tg.key", relayKey);
                PlayerPrefs.SetString("tg.name", playerName);
                PlayerPrefs.Save();
            }

            _client = new RelayClient();
            _client.RoomCreated += code =>
            {
                Status = "Hosting. Invite code: " + code;
                Debug.Log("[Net] room code " + code);
                if (_reopening > 0 && !Headless) Reopened(code);
                _wasIn = code; _reopening = 0;
                OfferAvatar();
                if (_moods != null) _moods.keysEnabled = true;
            };
            _client.Joined += (id, hostName) =>
            {
                Status = $"In {hostName}'s room as player {id + 1}.";
                Debug.Log($"[Net] joined as {id}, host is {hostName}");
                HostName = hostName;
                if (_me != null) _me.playerId = id;
                OfferAvatar();
                if (Wardrobe.Instance != null)      // start from the host's picture of who wears what
                    foreach (var j in Wardrobe.Instance.jackets)
                        if (!j.OnRail && j.Wearer != Jacket.GirlId) j.HangUp();
                if (_moods != null) _moods.keysEnabled = false;     // the host sets the time of day
            };
            _client.PeerJoined += OnPeerJoined;
            _client.PeerLeft += OnPeerLeft;
            _client.Data += OnData;
            _client.Disconnected += why =>
            {
                Status = _goneWhy = why;
                Debug.Log("[Net] disconnected: " + why);
                ClearRoom();
                if (Headless) AiLostRoom(why); else LostRoom(host, why);
            };
            _client.Joined += (_, __) => { if (_reopening > 0 && !Headless) Together.UI.Toasts.Say("person", "Back in the room."); _wasIn = joinCode; _reopening = 0; _rejoinTries = 0; _joinedAt = Time.unscaledTime; };
            Status = host ? "Opening a room on the relay…" : "Joining…";
            _client.Start(relayAddress, relayPort, relayKey, playerName, host, host ? _reopening > 0 ? _wasIn : "" : joinCode);
        }

        string _wasIn; int _reopening;
        const int ReopenTries = 24;

        /// <summary>My own connection dropped while I was in a room (nobody chose to leave): the host opens the room again,
        /// and a guest goes back in, trying every few seconds for about two minutes.</summary>
        void LostRoom(bool host, string why)
        {
            bool final = why == RelayProtocol.Describe(RelayProtocol.ReasonHostLeft) || why == RelayProtocol.Describe(RelayProtocol.ReasonBadKey)
                      || why == RelayProtocol.Describe(RelayProtocol.ReasonBadVersion) || why == RelayProtocol.Describe(RelayProtocol.ReasonNoSuchRoom) && _reopening > 8;      // (the host may still be opening it again)
            if (string.IsNullOrEmpty(_wasIn) || final || _reopening >= ReopenTries)
            {
                if (_reopening > 0) Together.UI.Toasts.Say("person", host ? "Couldn't open the room again. You can host from the menu." : "Couldn't get back into the room.");
                _wasIn = null; _reopening = 0; return;
            }
            if (_reopening++ == 0) Together.UI.Toasts.Say("person", host ? "The connection dropped. Opening your room again…" : "The connection dropped. Going back in…");
            Debug.Log($"[Net] the connection dropped ({why}): {(host ? "opening the room again" : "going back in")}, try {_reopening} of {ReopenTries}");
            StartCoroutine(ReopenSoon(host, _client));
        }

        System.Collections.IEnumerator ReopenSoon(bool host, RelayClient was)
        {
            yield return new WaitForSecondsRealtime(_reopening == 1 ? 1f : 5f);
            if (_client == was && !InRoom && _reopening > 0) Connect(host);      // (unless they have left, or gone somewhere else, meanwhile)
        }

        /// <summary>The room is open again: the companions who were here come back, under its code of now.</summary>
        void Reopened(string code)
        {
            Debug.Log($"[Net] the room is open again: {code}{(code == _wasIn ? " (the same code)" : " (it was " + _wasIn + ")")}");
            Together.UI.Toasts.Say("person", code == _wasIn ? "Your room is open again." : "Your room is open again, with a new code: " + code);
            for (int i = 0; i < Together.AI.AiSpawner.Slots; i++)
                if (Together.AI.AiSpawner.RunningSlot(i)) { Together.AI.AiSpawner.Stop(i); Together.AI.AiSpawner.Start(this, i); }
        }

        int _rejoinTries;
        const int RejoinTries = 12;

        /// <summary>An AI companion's connection dropped. She goes for good only when the room really is gone (the host
        /// closed it, or the relay no longer knows the code); a dropped connection (a network blip, a timeout, the relay
        /// forgetting her) is retried every few seconds, about a minute in all. Her own game quits anyway the moment the
        /// game that brought her in closes (WatchParent).</summary>
        void AiLostRoom(string why)
        {
            bool final = why == RelayProtocol.Describe(RelayProtocol.ReasonHostLeft)
                      || why == RelayProtocol.Describe(RelayProtocol.ReasonNoSuchRoom)
                      || why == RelayProtocol.Describe(RelayProtocol.ReasonBadKey)
                      || why == RelayProtocol.Describe(RelayProtocol.ReasonBadVersion);
            if (final || string.IsNullOrEmpty(joinCode) || ++_rejoinTries > RejoinTries)
            {
                Debug.Log("[AI] the room is gone: leaving (" + why + ")");
                Application.Quit();
                return;
            }
            Debug.Log($"[AI] lost the room ({why}); rejoining, try {_rejoinTries} of {RejoinTries}");
            StartCoroutine(RejoinSoon());
        }

        System.Collections.IEnumerator RejoinSoon()
        {
            yield return new WaitForSecondsRealtime(_rejoinTries == 1 ? 1f : 5f);
            if (!InRoom) Join();
        }

        public void Leave(bool say = true)
        {
            if (say) { _wasIn = null; _reopening = 0; }
            if (_client != null)
            {
                _client.Stop();
                _client = null;
                if (say) Status = "Left the room. Playing alone.";
            }
            ClearRoom();
        }

        /// <summary>The host of the room I joined as a guest (null when alone or hosting).</summary>
        public string HostName { get; private set; }

        void ClearRoom()
        {
            HostName = null;
            // Everybody is gone from here, as if each had left: what was kept of them must not outlive the room. (Their
            // numbers are given out again in the next one, and coming back into this one they'd be taken for people whose
            // body I already have, and stand there as plain stand-ins.)
            foreach (var id in _players.Keys.Union(_names.Keys).ToList())
                try { Forget(id, _names.TryGetValue(id, out var name) ? name : null); }
                catch (System.Exception e) { Debug.LogException(e); }
            AvatarsForget();
            foreach (var p in _players.Values)
                if (p != null) Destroy(p.gameObject);
            foreach (var id in new List<byte>(_speech.Keys)) TalkForget(id);
            _players.Clear();
            _names.Clear();
            IdentityReset();
            if (_moods != null) _moods.keysEnabled = true;
            if (_me != null) _me.playerId = 0;
            if (_myStations != null && Stations != _myStations) RadioLeftRoom();
            BuildLeftRoom();      // and to their own house
            if (Wardrobe.Instance != null)      // leaving the room puts every player's jacket back on the rail (hers stays on her)
                foreach (var j in Wardrobe.Instance.jackets)
                    if (!j.OnRail && j.Wearer != Jacket.GirlId) j.HangUp();
        }

        /// <summary>The relay says someone came in: they are let in once the host has checked who they are
        /// (NetGame.Identity).</summary>
        void OnPeerJoined(byte id, string name)
        {
            if (IdLetIn(id, name)) OnPeerJoinedNow(id, name);
        }

        void OnPeerJoinedNow(byte id, string name)
        {
            _names[id] = name;
            if (!_players.TryGetValue(id, out var was) || was == null) _players[id] = RemotePlayer.Create(id, name);
            else if (was.playerName != name) { was.playerName = name; was.gameObject.name = $"Player {id} ({name})"; }      // (where they were came first: they were "Player" till now)
            Together.UI.Toasts.Tell("person", name, "has come in", "join:" + name);
            AiNotice($"{name} has come into the house.");
            Debug.Log($"[Net] peer joined {id} {name}");
            OfferAvatar();
            if (IsHost) { SendSnapshot(id); SendRadios(id); SendTvVolumeTo(id); SendHouse(id); }
            MuteOnJoined(id);
            PhoneOnJoined(id, name);
        }

        void OnPeerLeft(byte id)
        {
            if (IdGone(id)) return;
            OnPeerLeftNow(id);
        }

        /// <summary>What was kept of someone who is no longer in the room with me.</summary>
        void Forget(byte id, string name)
        {
            AvatarForget(id);
            VoiceForget(id);
            TalkForget(id);
            HandsForget(id);
            PhoneOnLeft(id, name);
        }

        void OnPeerLeftNow(byte id)
        {
            MuteOnLeft(id);
            if (_players.TryGetValue(id, out var p) && p != null) Destroy(p.gameObject);
            _players.Remove(id);
            if (Together.Animals.Pets.One != null) Together.Animals.Pets.One.Left(id);
            if (Together.Games.Fishing.One != null) Together.Games.Fishing.One.Left(id);
            if (_names.TryGetValue(id, out var name)) { Together.UI.Toasts.Tell("person", name, "has left", "join:" + name); AiNotice($"{name} has left the house."); }
            _names.Remove(id);
            Debug.Log($"[Net] peer left {id}");
            Forget(id, name);
            if (IsHost && Wardrobe.Instance != null)
            {
                var j = Wardrobe.Instance.WornBy(id);
                if (j != null) { j.HangUp(); BroadcastJacket(j); }
            }
        }

        // ------------------------------------------------------------------ every frame

        void Update() { using (Hitches.Took("the others")) Every(); }
        void Every()
        {
            _client?.Poll();
            IdentityUpdate();
            HandleKeys();
            ActionsUpdate();
            TvUpdate();
            YtUpdate();
            if (_autoTest) { AutoTestWalk(); if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-nojacket") < 0) AutoTestActions(); }
            AvatarUpdate();
            AvatarsAskAgain();
            HandsUpdate();
            VoiceUpdate();
            AwayUpdate();
            TalkUpdate();
            PhoneNetUpdate();
            DoorsUpdate();
            Together.Fly.Craft.Tick();
            if (!InRoom) return;

            _sendTimer += Time.unscaledDeltaTime;
            if (_sendTimer >= SendRate && _me != null)
            {
                _sendTimer = 0;
                _w.Reset();
                _w.Put(MsgState);
                var p = _me.transform.position;
                _w.Put(p.x); _w.Put(p.y); _w.Put(p.z);
                _w.Put(_me.transform.eulerAngles.y);
                _w.Put(_me.HeadPitch);      // signed: + is looking down
                _w.Put((byte)((_me.Seated || _me.Sliding || _me.AboardSeated ? 1 : 0) | (MyWalk << 1)));      // sitting, and the way I walk
                PutHands();
                PutRide();
                PutMoves();
                PutWings();
                _client.SendToOthers(_w, DeliveryMethod.Sequenced);
            }

            _logTimer += Time.unscaledDeltaTime;
            if (_autoTest && _logTimer > 2f)
            {
                _logTimer = 0;
                var parts = new List<string>();
                foreach (var kv in _players)
                {
                    parts.Add($"{kv.Key}@{kv.Value.transform.position.x:0.0},{kv.Value.transform.position.z:0.0}");
                }
                var worn = new List<string>();
                if (Wardrobe.Instance != null) foreach (var j in Wardrobe.Instance.jackets) if (!j.OnRail) worn.Add($"{j.id}:{j.Wearer}");
                Debug.Log($"[Net] sees {_players.Count} other player(s): {string.Join(" ", parts)} mood={(_moods != null ? _moods.Current : "?")} worn=[{string.Join(",", worn)}] hears=[{VoiceLevels()}]");
            }
        }

        float _testClock, _shotClock;
        int _shotsTaken;
        int _testStep;

        /// <summary>Scripted actions for the automated test: the host changes the time of day and takes a jacket; the
        /// first guest then asks for the same jacket (must be refused) and a different one (must be given).</summary>
        void AutoTestActions()
        {
            if (!InRoom || Wardrobe.Instance == null || Wardrobe.Instance.jackets.Count < 2) return;
            _testClock += Time.unscaledDeltaTime;
            var js = Wardrobe.Instance.jackets;
            if (IsHost && _testStep == 0 && _testClock > 12f) { _testStep = 1; if (_moods != null) { _moods.Set("night"); OnMoodChangedHere("night"); } }
            if (IsHost && _testStep == 1 && _testClock > 15f) { _testStep = 2; RequestWear(js[0]); }
            if (!IsHost && MyId == 1 && _testStep == 0 && _testClock > 14f) { _testStep = 1; RequestWear(js[0]); }
            if (!IsHost && MyId == 1 && _testStep == 1 && _testClock > 16f) { _testStep = 2; RequestWear(js[1]); }
            if (!IsHost && MyId == 2 && _testStep == 0 && _testClock > 18f) { _testStep = 1; SendTyped("This is my typed line, spoken."); }
            if (!IsHost && MyId == 1 && _testStep == 2 && _testClock > 24f) { _testStep = 3; SendTyped("Has anyone seen the remote? It was on the table a minute ago."); }
        }

        /// <summary>A test script moving the player itself (the games test) stops the walking round.</summary>
        public static bool AutoWalkPaused;

        void AutoTestWalk()
        {
            if (_me == null || AutoWalkPaused) return;
            var cc = _me.GetComponent<CharacterController>();
            if (cc != null && cc.enabled) cc.enabled = false;
            {
                if (_scriptPose.HasValue)      // test script: stand where the script last said
                {
                    var sp = _scriptPose.Value;
                    _me.transform.position = new Vector3(sp.x, _scriptY, sp.y);
                    _me.SetLook(sp.z, sp.w);
                    return;
                }
                var pa = System.Environment.GetCommandLineArgs();
                int pi = System.Array.IndexOf(pa, "-tg-pose");      // test: hold a fixed spot, facing and look angle
                if (pi >= 0 && pi + 1 < pa.Length)
                {
                    var v = pa[pi + 1].Split(',');
                    float F(int k) => float.Parse(v[k], System.Globalization.CultureInfo.InvariantCulture);
                    _me.transform.position = new Vector3(F(0), 0.05f, F(1));
                    _me.SetLook(F(2), F(3));
                    _shotClock += Time.unscaledDeltaTime;
                    int si = System.Array.IndexOf(pa, "-tg-shot");
                    if (si >= 0 && _shotsTaken == 0 && _shotClock > 20f) { ScreenCapture.CaptureScreenshot(pa[si + 1]); _shotsTaken = 1; }
                    return;
                }
            }
            if (InRoom && MyId == 2)      // the third player stands back and watches the other two, and takes a picture
            {
                _me.transform.position = new Vector3(-13f, 0.05f, -1.2f);
                _me.SetLook(180f, 8f);
                _shotClock += Time.unscaledDeltaTime;
                var shot = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-shot");
                if (shot >= 0 && _shotsTaken < 2 && _shotClock > (_shotsTaken == 0 ? 18.9f : 25.4f))
                {
                    var path = System.Environment.GetCommandLineArgs()[shot + 1];
                    ScreenCapture.CaptureScreenshot(_shotsTaken == 0 ? path : path.Replace(".png", "_2.png"));
                    _shotsTaken++;
                    Debug.Log("[Net] screenshot taken");
                }
                return;
            }
            if (InRoom && MyId == 1 && _testClock > 22f)      // stand still facing the watcher while saying a line
            {
                _me.transform.position = new Vector3(-13.4f, 0.05f, -3.2f);
                _me.SetLook(0f, 0f);
                return;
            }
            float t = Time.time * 0.6f + (IsHost ? 0f : 2f);
            _me.transform.position = new Vector3(-13f + Mathf.Cos(t) * 0.5f, 0.05f, -4.2f + Mathf.Sin(t) * 0.9f);
            _me.SetLook(Mathf.Atan2(-Mathf.Sin(t), Mathf.Cos(t) * 1.8f) * Mathf.Rad2Deg + 90f, 0f);
        }

        // ------------------------------------------------------------------ messages

        /// <summary>One message that goes wrong is one message lost, not everything that arrived along with it.</summary>
        void OnData(byte from, NetDataReader r)
        {
            try { Received(from, r); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        void Received(byte from, NetDataReader r)
        {
            if (r.AvailableBytes < 1) return;
            byte type = r.GetByte();
            if (IdData(type, from, r) || AheadData(type, from, r) || MuteData(type, from, r)) return;
            if (AvatarData(type, from, r) || VoiceData(type, from, r) || DoorData(type, from, r) || ActionData(type, from, r) || TvData(type, from, r) || YtData(type, from, r) || RadioData(type, from, r) || BuildData(type, from, r) || HandsData(type, from, r) || TvScreenData(type, r) || AiData(type, from, r) || PhoneNetData(type, from, r) || MovesData(type, from, r) || LiftData(type, from, r) || AnimalData(type, from, r) || FishingData(type, from, r)) return;
            switch (type)
            {
                case MsgState:
                {
                    if (!_players.TryGetValue(from, out var p))
                    {
                        _players[from] = p = RemotePlayer.Create(from, _names.TryGetValue(from, out var n) ? n : "Player");
                    }
                    var pos = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
                    float syaw = r.GetFloat(), spitch = r.GetFloat();
                    byte sbits = r.GetByte();
                    p.SetTarget(pos, syaw, spitch, (sbits & 1) != 0);
                    p.Walk = sbits >> 1;
                    ReadHands(p, r, syaw);
                    ReadRide(p, r);
                    ReadMoves(p, r);
                    ReadWings(p, r);
                    break;
                }
                case MsgMood:
                    if (from == RelayProtocol.HostId && _moods != null) _moods.Set(r.GetString());
                    break;
                case MsgSnapshot:
                    if (from != RelayProtocol.HostId) break;
                    if (_moods != null) _moods.Set(r.GetString());
                    for (int n = r.GetInt(); n > 0; n--) ApplyJacket(r.GetString(), r.GetInt());
                    break;
                case MsgJacketRequest:
                    if (IsHost) HostWear(from, r.GetString());
                    break;
                case MsgJacketState:
                    if (from == RelayProtocol.HostId) ApplyJacket(r.GetString(), r.GetInt());
                    break;
                case MsgChat:
                    ChatReceived(from, r);
                    break;
            }
        }

        void SendSnapshot(byte to)
        {
            _w.Reset();
            _w.Put(MsgSnapshot);
            _w.Put(_moods != null && _moods.Current != null ? _moods.Wire : "day");      // (the look held, or "auto": the clock turns the day)
            var js = Wardrobe.Instance != null ? Wardrobe.Instance.jackets : new List<Jacket>();
            _w.Put(js.Count);
            foreach (var j in js) { _w.Put(j.id); _w.Put(j.Wearer); }
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
            SendDoors(to);
            SendLifts(to);
        }

        void OnMoodChangedHere(string mood)
        {
            if (!InRoom || !IsHost) return;
            _w.Reset();
            _w.Put(MsgMood);
            _w.Put(mood);
            _client.SendToPeer(RelayProtocol.Everyone, _w, DeliveryMethod.ReliableOrdered);
        }

        // ------------------------------------------------------------------ jackets

        /// <summary>The local player wants to put this jacket on (or, with null, hang theirs back up).</summary>
        public void RequestWear(Jacket jacket)
        {
            string id = jacket != null ? jacket.id : "";
            if (Wardrobe.Instance == null) return;
            if (!InRoom)
            {
                if (jacket == null) Wardrobe.Instance.TakeOff(0);
                else Wardrobe.Instance.Wear(jacket, 0, _me != null ? _me.GetComponentInChildren<Animator>() : null);
                return;
            }
            if (IsHost) { HostWear(RelayProtocol.HostId, id); return; }
            _w.Reset();
            _w.Put(MsgJacketRequest);
            _w.Put(id);
            _client.SendToHost(_w, DeliveryMethod.ReliableOrdered);
        }

        void HostWear(byte who, string jacketId)
        {
            var wardrobe = Wardrobe.Instance;
            if (wardrobe == null) return;
            var before = wardrobe.WornBy(who);
            if (string.IsNullOrEmpty(jacketId))
            {
                wardrobe.TakeOff(who);
                if (before != null) BroadcastJacket(before);
                return;
            }
            var jacket = wardrobe.jackets.Find(j => j.id == jacketId);
            if (jacket == null || !jacket.OnRail) return;        // someone (maybe her) already has it
            wardrobe.Wear(jacket, who, BodyOf(who));
            if (before != null) BroadcastJacket(before);
            BroadcastJacket(jacket);
        }

        void BroadcastJacket(Jacket j)
        {
            _w.Reset();
            _w.Put(MsgJacketState);
            _w.Put(j.id);
            _w.Put(j.Wearer);
            _client.SendToPeer(RelayProtocol.Everyone, _w, DeliveryMethod.ReliableOrdered);
        }

        void ApplyJacket(string jacketId, int wearer)
        {
            var wardrobe = Wardrobe.Instance;
            if (wardrobe == null) return;
            var j = wardrobe.jackets.Find(x => x.id == jacketId);
            if (j == null || j.Wearer == wearer) return;
            if (!j.OnRail) j.HangUp();
            if (wearer >= 0) j.PutOn(wearer, wearer == Jacket.GirlId ? null : BodyOf((byte)wearer));
            if (wearer >= 0 && wearer != MyId && wearer < 100) AiSaw((byte)wearer, "put on the " + jacketId.Replace('_', ' ').ToLowerInvariant(), 1);
        }

        Animator BodyOf(byte who)
        {
            if (who == MyId) return _me != null ? _me.GetComponentInChildren<Animator>() : null;
            return _players.TryGetValue(who, out var p) && p != null ? p.GetComponentInChildren<Animator>() : null;
        }

        // ------------------------------------------------------------------ chat, keys and the session panel

        /// <summary>A line in the chat feed that didn't come from a player (the shopkeeper's words).</summary>
        public void ChatLine(string line, bool faint = false) => Say(line, faint);

        /// <summary>How well I hear something said at this spot (Hearing.Level, from where my head is).</summary>
        public float HearingOf(Vector3 mouth) => _me == null ? 1f : Together.Media.Hearing.Level(mouth, Together.Media.Hearing.Head(_me.transform));
        public string LastChatLine => _chat.Count > 0 ? _chat[_chat.Count - 1].text : null;

        /// <summary>faint: only just heard (small and pale in the feed).</summary>
        void Say(string line, bool faint = false)
        {
            _chat.Add((line, Time.unscaledTime + 9f, faint));
            if (_chat.Count > 8) _chat.RemoveAt(0);
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            ListenForPictures(kb);
            if (kb == null) return;
            if (_typing && !_menu && kb.escapeKey.wasPressedThisFrame) { ChatEsc(); return; }
            if (_typing) LookForMatches();
            if (Controls.DownAlways("chat") && !Together.Console.HasKeys && !_menu && !Together.UI.FramePicker.IsOpen && !Together.Phone.PhoneHub.KeyboardTaken)
            {
                if (_typing)
                {
                    if (ChatEnterTakes()) return;
                    Together.Talk.EmojiList.Sent(Together.Talk.Emoji.Unpack(_chatLine));
                    SendTyped(Together.Talk.Emoji.Unpack(_chatLine));      // (the box holds each emoji as one private character: sent as ordinary writing)
                    _chatLine = "";
                    _caretAt = _caretFrom = 0; _setCaret = -1; _half = '\0';
                    CloseChat();
                }
                else OpenChat();
            }
        }

        GUIStyle _faintStyle;

        void OnGUI()
        {
            float s = Screen.height / 720f;
            // (the chat stands over the minimap, when that is showing)
            GUI.matrix = Matrix4x4.TRS(new Vector3(0, -Together.UI.MiniMap.ChatLift * s, 0), Quaternion.identity, new Vector3(s, s, 1));
            float w = Screen.width / s;
            // (the game's one look: its own hand for chat and the emoji picker too, not the engine's plain letters)
            if (GUI.skin.font != Together.UI.Look.Font) { GUI.skin.font = Together.UI.Look.Font; GUI.skin.settings.cursorColor = Together.UI.Look.Bright; GUI.skin.settings.selectionColor = new Color(Together.UI.Look.Hot.r, Together.UI.Look.Hot.g, Together.UI.Look.Hot.b, 0.6f); }

            // chat lines, bottom left, on a panel of the game's look (writing alone was lost against light walls and sky)
            _faintStyle ??= new GUIStyle(GUI.skin.label);
            _faintStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt((GUI.skin.label.fontSize > 0 ? GUI.skin.label.fontSize : 13) * 0.72f));
            var shown = new List<(string text, bool faint, float alpha)>();
            float panelAlpha = 0, widest = 0;
            for (int i = _chat.Count - 1; i >= 0 && shown.Count < 12; i--)
            {
                float left = _chat[i].until - Time.unscaledTime;
                if (left < 0 && !_typing) continue;
                float a = _typing ? 1f : Mathf.Clamp01(left / 1f);      // the last second fades out
                var style = _chat[i].faint ? _faintStyle : GUI.skin.label;
                var rows = ChatRows(_chat[i].text, _chat[i].faint, style);
                for (int k = rows.Count - 1; k >= 0 && shown.Count < 12; k--)
                {
                    shown.Add((rows[k], _chat[i].faint, a));
                    widest = Mathf.Max(widest, ChatWidth(rows[k], style));
                }
                panelAlpha = Mathf.Max(panelAlpha, a);
            }
            float y = 720 - 70 - PickerHeight;
            if (shown.Count > 0)
            {
                float h = shown.Sum(l => l.faint ? 17f : 22f);
                var was = GUI.color;
                GUI.color = new Color(1, 1, 1, panelAlpha);
                GUI.Box(new Rect(12, y + 24 - h - 8, widest + 22, h + 12), GUIContent.none, ChatPanel);
                GUI.color = was;
            }
            foreach (var l in shown)
            {
                var style = l.faint ? _faintStyle : GUI.skin.label;
                var r = l.faint ? new Rect(22, y + 4, 700, 20) : new Rect(22, y, 700, 24);
                var was = GUI.color;
                // a slight shadow under each line, then the line (only-just-heard lines smaller and paler)
                var ink = Together.UI.Look.Bright; var shade = Together.UI.Look.Shade;
                DrawChat(new Rect(r.x + 1, r.y + 1, r.width, r.height), l.text, style, new Color(shade.r, shade.g, shade.b, l.alpha * 0.55f), true);
                DrawChat(r, l.text, style, new Color(ink.r, ink.g, ink.b, l.alpha * (l.faint ? 0.7f : 1f)), false);
                GUI.color = was;
                y -= l.faint ? 17 : 22;
            }
            if (_typing && !PickerKeys())
            {
                GUI.Box(new Rect(14, 720 - 48, 532, 34), GUIContent.none, ChatPanel);
                ChatField(new Rect(20, 720 - 44, 520, 26));
                if (_autoTest && Event.current.type == EventType.Repaint)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    DrawPicker();
                    if (_full) { _pickMs += clock.Elapsed.TotalMilliseconds; _pickDraws++; }
                    TestEvents();
                }
                else DrawPicker();
            }
        }

        GUIStyle _chatPanel;
        /// <summary>A rounded panel of the game's look (made once: a small rounded square, stretched by its corners).</summary>
        GUIStyle ChatPanel
        {
            get
            {
                if (_chatPanel != null) return _chatPanel;
                const int n = 32, rad = 10;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int py = 0; py < n; py++)
                    for (int px = 0; px < n; px++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(rad - px - 0.5f, px + 0.5f - (n - rad))), dy = Mathf.Max(0, Mathf.Max(rad - py - 0.5f, py + 0.5f - (n - rad)));
                        float edge = Mathf.Clamp01(rad - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                        t.SetPixel(px, py, new Color(Together.UI.Look.Plate.r, Together.UI.Look.Plate.g, Together.UI.Look.Plate.b, Together.UI.Look.Plate.a * edge));      // (the game's one look: plum, never black)
                    }
                t.Apply();
                _chatPanel = new GUIStyle { normal = { background = t }, border = new RectOffset(rad, rad, rad, rad) };
                return _chatPanel;
            }
        }

        static void Row(string label, ref string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(120));
            value = GUILayout.TextField(value ?? "", GUILayout.Width(270));
            GUILayout.EndHorizontal();
        }
    }
}
