using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// The phones' traffic. Everything private (texts, photos, voice notes, calls, video frames, website requests) goes
    /// in an envelope addressed to one player (or everyone): a guest hands it to the host, and the host passes it on to
    /// that player only, after checking the sender is who the envelope says (so nobody can send as someone else).
    /// Big things are sent in pieces, a few each frame, so they never crowd out movement and voice.
    /// Also here: whether each player's phone is out (others see it in their hand), the TV showing a web page, and the
    /// host's kick and ban.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgEnvelope = 31, MsgPhoneUp = 32, MsgTvWeb = 33, MsgKick = 34;
        public const byte Everyone = 255;
        const int PieceSize = 15000;

        /// <summary>A delivered envelope: (from, kind, header JSON, bytes). On the main thread.</summary>
        public event Action<byte, string, string, byte[]> EnvelopeReceived;
        public event Action<byte, string> PlayerJoined, PlayerLeft;
        /// <summary>Someone's phone came out or went away: (player, out, case colour).</summary>
        public event Action<byte, bool, string> PhoneShown;
        /// <summary>The host put a web page on the TV (null = took it off).</summary>
        public event Action<string> TvWebChanged;

        class Piece { public byte to; public byte[] data; public bool unreliable; }
        readonly Queue<Piece> _phoneOut = new Queue<Piece>(), _bigOut = new Queue<Piece>();
        /// <summary>The lane of the big files that nobody stands waiting for (what the neighbors look like, things made from
        /// files, printed photos): in one line with the rest, tens of megabytes held up everything said and done after them.</summary>
        const byte BigLane = 2;
        class Assembly { public string kind, header; public byte[] data; public int got; public float at; }
        readonly Dictionary<string, Assembly> _assemblies = new Dictionary<string, Assembly>();
        readonly Dictionary<byte, (bool up, string colour)> _phonesUp = new Dictionary<byte, (bool, string)>();
        string _tvWebUrl;

        /// <summary>How many pieces are waiting to go out (live video skips a frame while this is high).</summary>
        public int PhoneBacklog => _phoneOut.Count;

        public IEnumerable<KeyValuePair<byte, string>> Players
        {
            get
            {
                if (InRoom) yield return new KeyValuePair<byte, string>((byte)MyId, playerName);
                foreach (var kv in _names) yield return kv;
            }
        }

        public byte IdOf(string name)
        {
            if (string.Equals(name, playerName, StringComparison.OrdinalIgnoreCase)) return (byte)MyId;
            foreach (var kv in _names) if (string.Equals(kv.Value, name, StringComparison.OrdinalIgnoreCase)) return kv.Key;
            return 0xFE;      // nobody
        }

        public Together.Avatars.AvatarBody BodyOfPlayer(byte id) => Together.Build.NpcDoc.IsPerson(id) ? Together.Build.Npc.ByNum(id)?.BodyNow : id == MyId ? _myBody : (_players.TryGetValue(id, out var p) && p != null ? p.body : null);
        public Transform TransformOfPlayer(byte id) => Together.Build.NpcDoc.IsPerson(id) ? Together.Build.Npc.TransformOf(id) : id == MyId ? (_me != null ? _me.transform : null) : (_players.TryGetValue(id, out var p) && p != null ? p.transform : null);

        // ------------------------------------------------------------------ sending

        /// <summary>Sends an envelope to one player (or Everyone). Unreliable is for live video frames (late ones are useless).
        /// big: a file that may take its time; it goes by a lane of its own (so it can arrive later than what is sent after it),
        /// and after my avatar if somebody is being sent that.</summary>
        public void SendEnvelope(byte to, string kind, string header, byte[] data = null, bool unreliable = false, bool big = false)
        {
            data ??= Array.Empty<byte>();
            if (!InRoom || to == MyId) { if (to == MyId) Deliver((byte)MyId, kind, header, data); return; }
            byte me = (byte)MyId;
            var line = big ? _bigOut : _phoneOut;
            if (data.Length <= PieceSize || unreliable)
            {
                if (unreliable && data.Length > 60000) return;      // a frame that big would never arrive whole
                line.Enqueue(new Piece { to = to, data = Pack(to, me, kind, header, data, null, 0, 1), unreliable = unreliable });
                return;
            }
            string tid = Guid.NewGuid().ToString("N");
            int n = (data.Length + PieceSize - 1) / PieceSize;
            for (int i = 0; i < n; i++)
            {
                int len = Math.Min(PieceSize, data.Length - i * PieceSize);
                var part = new byte[len];
                Buffer.BlockCopy(data, i * PieceSize, part, 0, len);
                line.Enqueue(new Piece { to = to, data = Pack(to, me, i == 0 ? kind : "", i == 0 ? header : "", part, tid, i, n, data.Length) });
            }
        }

        static byte[] Pack(byte to, byte from, string kind, string header, byte[] data, string tid, int index, int count, int total = 0)
        {
            var w = new NetDataWriter();
            w.Put(MsgEnvelope);
            w.Put(to);
            w.Put(from);
            w.Put(kind ?? "");
            w.Put(header ?? "");
            w.Put(tid ?? "");
            w.Put(index);
            w.Put(count);
            w.Put(total);
            w.PutBytesWithLength(data);
            return w.CopyData();
        }

        void PhoneNetUpdate()
        {
            if (!InRoom) { _phoneOut.Clear(); _bigOut.Clear(); return; }
            for (int n = 0; n < 10 && _phoneOut.Count > 0; n++)
            {
                var p = _phoneOut.Dequeue();
                Route(p.to, p.data, p.unreliable);
            }
            while (_bigOut.Count > 0 && !AvatarGoing && _client.Waiting(BigLane) < 500)      // (packets; some two seconds' worth)
            {
                var p = _bigOut.Dequeue();
                Route(p.to, p.data, p.unreliable, BigLane);
            }
            // give up on pieces that stopped arriving
            if (_assemblies.Count > 0)
            {
                var stale = new List<string>();
                foreach (var kv in _assemblies) if (Time.unscaledTime - kv.Value.at > 60f) stale.Add(kv.Key);
                foreach (var k in stale) _assemblies.Remove(k);
            }
        }

        void Route(byte to, byte[] packed, bool unreliable, byte lane = 0)
        {
            var w = new NetDataWriter();
            w.Put(packed);
            var method = unreliable ? DeliveryMethod.ReliableUnordered : DeliveryMethod.ReliableOrdered;
            if (IsHost)
            {
                if (to == Everyone) _client.SendToOthers(w, method, lane);
                else if (to != MyId) _client.SendToPeer(to, w, method, lane);
            }
            else _client.SendToHost(w, method, lane);      // (what isn't for the host it passes on, in the lane of the rest)
        }

        // ------------------------------------------------------------------ receiving

        bool PhoneNetData(byte type, byte from, NetDataReader r)
        {
            switch (type)
            {
                case MsgEnvelope: ReadEnvelope(from, r); return true;
                case MsgPhoneUp:
                {
                    bool up = r.GetBool();
                    string colour = r.GetString(16);
                    _phonesUp[from] = (up, colour);
                    PhoneShown?.Invoke(from, up, colour);
                    return true;
                }
                case MsgTvWeb:
                    if (from != RelayProtocol.HostId) return true;
                    _tvWebUrl = r.GetString();
                    if (_tvWebUrl.Length == 0) _tvWebUrl = null;
                    TvWebChanged?.Invoke(_tvWebUrl);
                    return true;
                case MsgKick:
                    if (from != RelayProtocol.HostId) return true;
                    string why = r.GetString();
                    Together.UI.Toasts.Tell("door", "You're out of the room", why, "kicked", 14f);
                    Debug.Log("[Net] the host removed me: " + why);
                    Leave(false);
                    Status = why;
                    return true;
            }
            return false;
        }

        void ReadEnvelope(byte sender, NetDataReader r)
        {
            var rest = r.GetRemainingBytes();      // (the type byte has been read already)
            var e = new NetDataReader(rest);
            byte to = e.GetByte();
            byte from = e.GetByte();
            if (sender != RelayProtocol.HostId && from != sender) return;            // not who it says it is
            string kind = e.GetString(), header = e.GetString(), tid = e.GetString();
            int index = e.GetInt(), count = e.GetInt(), total = e.GetInt();
            var data = e.GetBytesWithLength();

            // the host passes on what isn't for it (and also keeps what is for everyone)
            if (IsHost && sender != MyId && to != MyId)
            {
                var w = new NetDataWriter();
                w.Put(MsgEnvelope);
                w.Put(rest);
                var method = kind == "vframe" ? DeliveryMethod.ReliableUnordered : DeliveryMethod.ReliableOrdered;
                if (to == Everyone) _client.SendToOthers(w, method, 0);
                else if (_names.ContainsKey(to)) _client.SendToPeer(to, w, method, 0);
                if (to != Everyone) return;
            }
            if (to != Everyone && to != MyId) return;

            if (count <= 1) { Deliver(from, kind, header, data); return; }
            if (total <= 0 || total > 200 * 1024 * 1024) return;
            string key = from + ":" + tid;
            if (!_assemblies.TryGetValue(key, out var a))
            {
                if (index != 0) return;
                _assemblies[key] = a = new Assembly { kind = kind, header = header, data = new byte[total] };
            }
            int at = index * PieceSize;
            if (at + data.Length > a.data.Length) { _assemblies.Remove(key); return; }
            Buffer.BlockCopy(data, 0, a.data, at, data.Length);
            a.got += data.Length;
            a.at = Time.unscaledTime;
            if (a.got >= a.data.Length) { _assemblies.Remove(key); Deliver(from, a.kind, a.header, a.data); }
        }

        void Deliver(byte from, string kind, string header, byte[] data)
        {
            try { EnvelopeReceived?.Invoke(from, kind, header, data); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        // ------------------------------------------------------------------ phone out, TV web page, kick and ban

        public void ShowPhone(bool up, string colour)
        {
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgPhoneUp);
            _w.Put(up);
            _w.Put(colour ?? "#1d2333");
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        public bool PhoneUpOf(byte id, out string colour)
        {
            colour = null;
            if (_phonesUp.TryGetValue(id, out var s)) { colour = s.colour; return s.up; }
            return false;
        }

        public string TvWebUrl => _tvWebUrl;

        /// <summary>Host only: puts a page from an in-game site on the TV for everyone (null takes it off).</summary>
        public void SetTvWeb(string url)
        {
            if (InRoom && !IsHost) { SendEnvelope(RelayProtocol.HostId, "tvweb", url ?? ""); return; }
            _tvWebUrl = string.IsNullOrEmpty(url) ? null : url;
            TvWebChanged?.Invoke(_tvWebUrl);
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgTvWeb);
            _w.Put(_tvWebUrl ?? "");
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Host only: sends a player out of the room (ban: and keeps their computer out, whatever name it comes
        /// back with, while this room is open). Every game ignores them from then on, even if theirs doesn't leave.</summary>
        public bool Kick(byte id, bool ban)
        {
            if (!IsHost || id == MyId || !_names.TryGetValue(id, out var name)) return false;
            if (ban && PrintOfPlayer(id) is string print) _bannedNames[print] = name;
            Together.UI.Toasts.Tell("person", name, ban ? "was banned from this room" : "was sent out", "join:" + name);
            TurnAway(id, ban ? "The host has banned you from this room." : "The host has asked you to leave.", null);
            return true;
        }

        /// <summary>Lets a banned computer back in (by the name it was banned under).</summary>
        public void Unban(string name)
        {
            foreach (var print in _bannedNames.Where(kv => string.Equals(kv.Value, name, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList())
                _bannedNames.Remove(print);
        }
        public IEnumerable<string> Banned => _bannedNames.Values;

        void PhoneOnJoined(byte id, string name)
        {
            if (IsHost && _tvWebUrl != null)
            {
                _w.Reset();
                _w.Put(MsgTvWeb);
                _w.Put(_tvWebUrl);
                _client.SendToPeer(id, _w, DeliveryMethod.ReliableOrdered);
            }
            PlayerJoined?.Invoke(id, name);
        }

        void PhoneOnLeft(byte id, string name)
        {
            _phonesUp.Remove(id);
            PhoneShown?.Invoke(id, false, null);
            PlayerLeft?.Invoke(id, name);
        }
    }
}
