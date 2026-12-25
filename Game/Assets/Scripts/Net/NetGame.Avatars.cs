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
        const int ChunkSize = 16000, MaxAvatarBytes = 80 * 1024 * 1024;

        public string avatarPath = "";

        byte[] _myAvatar;
        string _myAvatarHash = "";
        AvatarBody _myBody;
        Vector3 _lastPos;
        int _sendOffset = -1;
        bool _sendAgain;

        class Incoming
        {
            public string hash;
            public byte[] data;
            public int received;
        }

        readonly Dictionary<byte, Incoming> _incoming = new Dictionary<byte, Incoming>();
        readonly Dictionary<byte, string> _avatarOf = new Dictionary<byte, string>();

        // "avatars" (without the 2) holds files received before the in-place conversion bug was fixed; some are damaged
        static string CacheDir => Path.Combine(Application.persistentDataPath, "avatars2");

        /// <summary>The folder next to the game where players can drop their .vrm files.</summary>
        public static string AvatarFolder => Path.Combine(Together.Platform.GameFolder, "Avatars");

        public List<string> AvatarChoices()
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
            var body = await AvatarBody.LoadAsync(bytes, playerName, mine: true);
            if (body == null) { Status = "That file didn't load as a VRM avatar."; return; }
            if (_myBody != null) Destroy(_myBody.gameObject);
            _myBody = body;
            _myAvatar = bytes;
            _myAvatarHash = hash;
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
                if (_me.OnRide || _me.Winging) v = 0;
                if (_me.Aboard != null) v = _me.AboardSpeed;
                _myBody.speed = Mathf.Lerp(_myBody.speed, v / _me.Size, 1f - Mathf.Exp(-10f * Time.deltaTime));
                _myBody.pitch = _me.HeadPitch;                                        // (my own head's, not the camera's when it has come round to look at me)
                _myBody.seated = _me.Seated || _me.Sliding || _me.AboardSeated;
                _myBody.walk = MyWalk;
                _myBody.headYaw = _me.HeadTurn;                                       // the head turns before the feet do
                _myBody.stepTurns = _me.OnFoot && _me.Aboard == null && _me.OnToy == null && !_me.Handstanding;
                _myBody.handstand = _me.HandWeight; _myBody.handWalk = _me.HandWalked;
                _myBody.airborne = _me.Airborne;
                _myBody.swimming = _me.Swimming;
                _myBody.swimSpeed = _me.SwimSpeed;
                _myBody.tumble = _me.Tumble;
                _myBody.tuck = _me.Tuck;
                _myBody.viewTumbles = Together.UI.Settings.FlipView;
                _myBody.ownerCamera = !_me.ThirdPerson ? _me.head : null;
                _myBody.hideHeadForOwner = !_me.ThirdPerson;      // behind the head you see your own face
            }

            // keep sending my avatar while someone is waiting for it
            if (_sendOffset >= 0 && InRoom && _myAvatar != null)
            {
                for (int n = 0; n < 6 && _sendOffset < _myAvatar.Length; n++)
                {
                    int len = Mathf.Min(ChunkSize, _myAvatar.Length - _sendOffset);
                    _w.Reset();
                    _w.Put(MsgAvatarChunk);
                    _w.Put(_myAvatarHash);
                    _w.Put(_sendOffset);
                    _w.Put(len);
                    _w.Put(_myAvatar, _sendOffset, len);
                    _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered, 1);
                    _sendOffset += len;
                }
                if (_sendOffset >= _myAvatar.Length)
                {
                    _sendOffset = _sendAgain ? 0 : -1;
                    _sendAgain = false;
                }
            }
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
                    if (File.Exists(cached) && new FileInfo(cached).Length == size)
                    {
                        ShowAvatar(from, hash, File.ReadAllBytes(cached));
                        return true;
                    }
                    _incoming[from] = new Incoming { hash = hash, data = new byte[size] };
                    _w.Reset();
                    _w.Put(MsgAvatarWant);
                    _w.Put(from);
                    _w.Put(hash);
                    _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
                    return true;
                }
                case MsgAvatarWant:
                {
                    byte owner = r.GetByte();
                    string hash = r.GetString(64);
                    if (owner == MyId && hash == _myAvatarHash)
                    {
                        if (_sendOffset < 0) _sendOffset = 0;
                        else _sendAgain = true;      // already part-way through for someone else: go round again for this one
                    }
                    return true;
                }
                case MsgAvatarChunk:
                {
                    string hash = r.GetString(64);
                    int offset = r.GetInt();
                    int len = r.GetInt();
                    if (!_incoming.TryGetValue(from, out var inc) || inc.hash != hash) return true;      // not for me, or I have it
                    if (offset != inc.received || len <= 0 || offset + len > inc.data.Length || r.AvailableBytes < len) return true;
                    r.GetBytes(inc.data, offset, len);
                    inc.received += len;
                    if (inc.received >= inc.data.Length)
                    {
                        _incoming.Remove(from);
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
            try { body = await AvatarBody.LoadAsync(bytes, _names.TryGetValue(owner, out var n) ? n : "Player"); }
            finally { _showing.Remove(owner); }
            if (body == null) return;
            if (!_players.TryGetValue(owner, out var p) || p == null || _avatarOf.TryGetValue(owner, out var now) && now != hash)
            {
                Destroy(body.gameObject);      // they left, or changed avatar, while this one was loading
                return;
            }
            p.SetAvatar(body);
            Debug.Log($"[Net] avatar of {owner} loaded ({bytes.Length} bytes)");
            RefitJacket(owner);
        }

        void AvatarForget(byte id)
        {
            _incoming.Remove(id);
            _avatarOf.Remove(id);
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
