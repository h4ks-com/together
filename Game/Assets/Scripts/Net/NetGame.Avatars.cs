using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Avatars;
using Together.World;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Avatars over the network. Each player picks a VRM file on their own computer; the others are told about it and
    /// ask for it only if they don't already have a copy, then it is sent across in pieces through the relay.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgAvatarOffer = 8, MsgAvatarWant = 9, MsgAvatarChunk = 10;
        const int ChunkSize = FileOut.PieceSize, MaxAvatarBytes = 80 * 1024 * 1024;

        public string avatarPath = "";

        byte[] _myAvatar;
        string _myAvatarHash = "";
        AvatarBody _myBody;
        Vector3 _lastPos;
        FileOut _avatarOut;      // (mine, on its way to whoever asked for it)
        // the one I am wearing, which is not the one the others have been told of while that is still being built
        byte[] _worn;
        string _wornHash = "";
        int _wearing, _wornTurn;      // (which of my choices is the newest, and which one I wear)

        class Incoming
        {
            public string hash;
            public byte[] data;
            public bool[] have;      // which pieces of it came: they come in any order
            public int missing;
            public float at;      // when I asked for it, or the last piece of it came
        }

        readonly Dictionary<byte, Incoming> _incoming = new Dictionary<byte, Incoming>();
        readonly Dictionary<byte, string> _avatarOf = new Dictionary<byte, string>();

        // "avatars" (without the 2) holds files received before the in-place conversion bug was fixed; some are damaged
        static string CacheDir => _cacheArg ?? Path.Combine(Application.persistentDataPath, "avatars2");
        static readonly string _cacheArg = CacheArg();      // (a test keeps what it is sent somewhere else)
        static string CacheArg() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-avatarcache"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        /// <summary>The body of someone in the room is still on its way here (and pieces of it do come).</summary>
        public bool AvatarsComing
        {
            get { foreach (var kv in _incoming) if (Time.unscaledTime - kv.Value.at < AskAgain) return true; return false; }
        }
        const float AskAgain = 20f;
        // for the log: when somebody's avatar was heard of, and when the whole file was here
        readonly Dictionary<byte, (float heard, float here, bool kept)> _avatarTimes = new Dictionary<byte, (float, float, bool)>();

        /// <summary>The folder next to the game where players can drop their .vrm files.</summary>
        public static string AvatarFolder => Path.Combine(Together.Platform.GameFolder, "Avatars");

        public static List<string> AvatarChoices()
        {
            var list = new List<string>();
            try
            {
                Directory.CreateDirectory(AvatarFolder);
                list.AddRange(Directory.GetFiles(AvatarFolder, "*.vrm"));
            }
            catch (Exception) { }
            return list;
        }

        /// <summary>My avatar is being loaded (the menu holds Play until it is here).</summary>
        public bool AvatarLoading => _avatarLoads > 0;
        int _avatarLoads;

        public async void LoadMyAvatar()
        {
            _avatarLoads++;
            try { await LoadMyAvatarNow(); }
            finally { _avatarLoads--; }
        }

        async System.Threading.Tasks.Task LoadMyAvatarNow()
        {
            if (!_settingsFromArgs) PlayerPrefs.SetString("tg.avatar", avatarPath ?? "");
            if (string.IsNullOrWhiteSpace(avatarPath) || !File.Exists(avatarPath))
            {
                if (!string.IsNullOrWhiteSpace(avatarPath)) Status = "That avatar file isn't there: " + avatarPath;
                return;
            }
            byte[] bytes;
            try { bytes = File.ReadAllBytes(avatarPath); }
            catch (Exception e) { Status = "Couldn't read the avatar file: " + e.Message; return; }
            if (bytes.Length > MaxAvatarBytes) { Status = "That avatar is too big to share (over 80 MB)."; return; }

            string hash;
            using (var sha = SHA1.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            // The others are told, and sent the file, at once: they build this body from it themselves, and needn't wait
            // until mine stands here. (That takes a game that is still loading its world most of a minute, and all that
            // time nobody in the room had so much as heard of it.)
            int turn = ++_wearing;
            if (AvatarBody.LooksLikeVrm(bytes)) ShareAvatar(bytes, hash);
            var body = await AvatarBody.LoadAsync(bytes, playerName, AvatarBody.Whose.Mine);
            if (body == null)
            {
                Status = "That file didn't load as a VRM avatar.";
                if (turn == _wearing && _myAvatarHash == hash) ShareAvatar(_worn, _wornHash);      // (I still wear the one from before)
                return;
            }
            if (turn < _wornTurn) { Destroy(body.gameObject); return; }      // (one I chose after it is on already)
            if (_myBody != null) Destroy(_myBody.gameObject);
            _myBody = body;
            _worn = bytes; _wornHash = hash; _wornTurn = turn;
            if (turn == _wearing && _myAvatarHash != hash) ShareAvatar(bytes, hash);
            if (_me != null)
            {
                body.transform.SetParent(_me.transform, false);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                body.hideHeadForOwner = true;
                body.mine = true;
                _ = body.SplitForOwner();
                _me.eyeHeight = body.EyeHeight; _me.FitBody(body.EyeHeight);
                _me.seatedEyeHeight = Mathf.Max(0.45f, body.EyeHeight - (body.HipHeight - 0.1f));
            }
            AvatarProbe.Stage(body.gameObject, playerName, "4 attached to MY player");
            Debug.Log($"[Net] my avatar loaded ({bytes.Length} bytes)");
            RefitJacket((byte)MyId);
        }

        /// <summary>From now on this is the avatar the others see me in.</summary>
        void ShareAvatar(byte[] bytes, string hash)
        {
            if (hash == _myAvatarHash) return;
            _myAvatar = bytes;
            _myAvatarHash = hash;
            _avatarOut?.Stop(); _avatarOut = null;      // (nobody wants the rest of the last one; they ask for this one)
            OfferAvatar();
        }

        void OfferAvatar()
        {
            if (!InRoom || _myAvatar == null) return;
            _w.Reset();
            _w.Put(MsgAvatarOffer);
            _w.Put(_myAvatarHash);
            _w.Put(_myAvatar.Length);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>The way I walk (Settings: WALK). Cappie walks the soft, feminine way.</summary>
        public static int MyWalk => Headless ? 1 : _walkArg >= 0 ? _walkArg : Together.UI.Settings.Walk;
        static readonly int _walkArg = WalkArg();
        static int WalkArg()      // test: -tg-walk N walks that way without touching the saved setting
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-tg-walk");
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int n) ? n : -1;
        }

        void AvatarUpdate()
        {
            // (whether or not I have a body to show: a game whose avatar never loaded still has animals, fish and ponds)
            Together.Tricks.HandstandBoard.Ensure(); Together.Animals.Wildlife.Ensure(); Together.Animals.FishKeep.Ensure(); Together.Build.WildPonds.Ensure();
            // my own body follows how I move
            if (_myBody != null && _me != null)
            {
                var p = _me.transform.position;
                float v = new Vector2(p.x - _lastPos.x, p.z - _lastPos.z).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
                _lastPos = p;
                if (_me.OnRide || _me.Winging || _me.Carried) v = 0;
                if (_me.Aboard != null) v = _me.AboardSpeed;
                _myBody.speed = Mathf.Lerp(_myBody.speed, v / _me.Size, 1f - Mathf.Exp(-10f * Time.deltaTime));
                _myBody.pitch = _me.HeadPitch;                                        // (my own head's, not the camera's when it has come round to look at me)
                _myBody.seated = _me.Seated || _me.Sliding || _me.AboardSeated;
                _myBody.walk = MyWalk;
                _myBody.headYaw = _me.HeadTurn;                                       // the head turns before the feet do
                _myBody.ground = _me.Aboard != null ? _me.Aboard.transform : null;
                _myBody.stepTurns = _me.OnFoot && !_me.Swimming && _me.OnToy == null && !_me.Handstanding;
                _myBody.handstand = _me.HandWeight; _myBody.handWalk = _me.HandWalked;
                _myBody.airborne = _me.Airborne;
                _myBody.swimming = _me.Swimming;
                _myBody.carried = _me.Carried; _myBody.carriedV = _me.CarriedV;
                _myBody.swimSpeed = _me.SwimSpeed;
                _myBody.tumble = _me.Tumble;
                _myBody.tuck = _me.Tuck;
                _myBody.viewTumbles = Together.UI.Settings.FlipView;
                _myBody.ownerCamera = !_me.ThirdPerson ? _me.head : null;
                _myBody.hideHeadForOwner = !_me.ThirdPerson || _me.CameraInMyHead;      // behind the head you see your own face (unless there is no room behind it)
            }
        }

        /// <summary>Somebody wants my avatar: it goes out by itself from here on, whatever my frames are doing.</summary>
        void SendAvatar(bool anyOrder)
        {
            if (_avatarOut == null)
            {
                byte[] file = _myAvatar; string hash = _myAvatarHash; var client = _client; var w = new NetDataWriter();
                _avatarOut = new FileOut(file.Length, (offset, length, channel, how, arrived) =>
                {
                    w.Reset();
                    w.Put(MsgAvatarChunk);
                    w.Put(hash);
                    w.Put(offset);
                    w.Put(length);
                    w.Put(file, offset, length);
                    return client.SendPiece(w, channel, how, arrived);
                });
            }
            _avatarOut.Wanted(anyOrder);
        }

        /// <summary>Someone in the room is being sent my avatar.</summary>
        bool AvatarGoing => _avatarOut != null && !_avatarOut.Idle;

        /// <summary>A file I asked for of which nothing comes any more: I ask again.</summary>
        void AvatarsAskAgain()
        {
            if (!InRoom || _incoming.Count == 0) return;
            foreach (var kv in _incoming)
                if (Time.unscaledTime - kv.Value.at > AskAgain) { kv.Value.at = Time.unscaledTime; WantAvatar(kv.Key, kv.Value.hash); }
        }

        void WantAvatar(byte from, string hash)
        {
            _w.Reset();
            _w.Put(MsgAvatarWant);
            _w.Put(from);
            _w.Put(hash);
            _w.Put(true);      // (in any order; an older game doesn't read this, and sends them one after the other)
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Returns true if the message was an avatar message.</summary>
        bool AvatarData(byte type, byte from, NetDataReader r)
        {
            switch (type)
            {
                case MsgAvatarOffer:
                {
                    string hash = r.GetString(64);
                    int size = r.GetInt();
                    if (size <= 0 || size > MaxAvatarBytes) return true;
                    if (_avatarOf.TryGetValue(from, out var have) && have == hash) return true;
                    if (_incoming.TryGetValue(from, out var busy) && busy.hash == hash) return true;
                    string cached = Path.Combine(CacheDir, hash + ".vrm");
                    float now = Time.unscaledTime;
                    if (File.Exists(cached) && new FileInfo(cached).Length == size)
                    {
                        _incoming.Remove(from);
                        _avatarTimes[from] = (now, now, true);
                        ShowAvatar(from, hash, File.ReadAllBytes(cached));
                        return true;
                    }
                    _avatarTimes[from] = (now, now, false);
                    _incoming[from] = new Incoming { hash = hash, data = new byte[size], have = new bool[(size + ChunkSize - 1) / ChunkSize], missing = (size + ChunkSize - 1) / ChunkSize, at = now };
                    WantAvatar(from, hash);
                    return true;
                }
                case MsgAvatarWant:
                {
                    byte owner = r.GetByte();
                    string hash = r.GetString(64);
                    if (owner == MyId && _myAvatar != null && hash == _myAvatarHash) SendAvatar(r.AvailableBytes > 0 && r.GetBool());
                    return true;
                }
                case MsgAvatarChunk:
                {
                    string hash = r.GetString(64);
                    int offset = r.GetInt();
                    int len = r.GetInt();
                    if (!_incoming.TryGetValue(from, out var inc) || inc.hash != hash) return true;      // not for me, or I have it
                    inc.at = Time.unscaledTime;
                    int piece = offset / ChunkSize;
                    if (offset < 0 || offset % ChunkSize != 0 || piece >= inc.have.Length || inc.have[piece] || len != Mathf.Min(ChunkSize, inc.data.Length - offset) || r.AvailableBytes < len) return true;
                    r.GetBytes(inc.data, offset, len);
                    inc.have[piece] = true;
                    if (--inc.missing == 0)
                    {
                        _incoming.Remove(from);
                        if (_avatarTimes.TryGetValue(from, out var times)) _avatarTimes[from] = (times.heard, Time.unscaledTime, false);
                        try
                        {
                            Directory.CreateDirectory(CacheDir);
                            File.WriteAllBytes(Path.Combine(CacheDir, hash + ".vrm"), inc.data);
                        }
                        catch (Exception) { }
                        ShowAvatar(from, hash, inc.data);
                    }
                    return true;
                }
            }
            return false;
        }

        async void ShowAvatar(byte owner, string hash, byte[] bytes)
        {
            _avatarOf[owner] = hash;
            _showing.Add(owner);
            AvatarBody body;
            try { body = await AvatarBody.LoadAsync(bytes, _names.TryGetValue(owner, out var n) ? n : "Player", AvatarBody.Whose.Player); }
            finally { _showing.Remove(owner); }
            if (body == null) return;
            RemotePlayer p;
            bool Theirs() => _avatarOf.TryGetValue(owner, out var now) && now == hash;
            // (it can be here before they are: then it waits for them a moment)
            for (float until = Time.unscaledTime + 15f; (!_players.TryGetValue(owner, out p) || p == null) && Theirs() && Time.unscaledTime < until;) await System.Threading.Tasks.Task.Delay(100);
            if (p == null || !Theirs())
            {
                if (p == null && Theirs()) _avatarOf.Remove(owner);      // (told of it again, it is made again)
                Destroy(body.gameObject);      // they left, or changed avatar, while this one was loading
                return;
            }
            p.SetAvatar(body);
            string took = _avatarTimes.TryGetValue(owner, out var t) ? $": heard of {t.heard - p.since:0.0} s after they came in, {(t.kept ? "kept from before" : $"here {t.here - t.heard:0.0} s later")}, on them {Time.unscaledTime - t.here:0.0} s after that" : "";
            Debug.Log($"[Net] avatar of {owner} loaded ({bytes.Length} bytes){took}");
            RefitJacket(owner);
        }

        /// <summary>I am out of the room.</summary>
        void AvatarsForget()
        {
            _incoming.Clear(); _avatarOf.Clear(); _avatarTimes.Clear();
            _avatarOut?.Stop(); _avatarOut = null;
        }

        void AvatarForget(byte id)
        {
            _incoming.Remove(id);
            _avatarOf.Remove(id);
            _avatarTimes.Remove(id);
        }

        /// <summary>If this player is wearing a jacket, put it on their (new) body.</summary>
        void RefitJacket(byte who)
        {
            if (Wardrobe.Instance == null) return;
            int wearer = InRoom ? who : 0;
            var j = Wardrobe.Instance.WornBy(wearer);
            if (j == null) return;
            j.HangUp();
            j.PutOn(wearer, BodyOf(who));
        }
    }
}
