using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;

namespace Together.Net
{
    /// <summary>The host mutes someone (her words of 2026-12-04: "admin actions like kicking or banning someone or muting
    /// them"): from then on nobody hears their voice or reads what they type, and their phone messages and calls don't
    /// arrive, until the host unmutes them. The host tells every game who is muted and each game does the dropping
    /// itself, so a game that keeps sending is still not heard. It goes by the computer: leaving and coming back in,
    /// under any name, doesn't lift it while the room is open.</summary>
    public partial class NetGame
    {
        const byte MsgMuted = 44;
        readonly HashSet<byte> _muted = new HashSet<byte>();
        /// <summary>Host: the computers muted in this room, and the name each was muted under.</summary>
        readonly Dictionary<string, string> _mutedPrints = new Dictionary<string, string>();

        public bool IsMuted(byte id) => _muted.Contains(id);
        public bool IAmMuted => InRoom && _muted.Contains((byte)MyId) && !TestIgnoreMute;
        public IEnumerable<string> MutedNames => _muted.Where(i => _names.ContainsKey(i)).Select(i => _names[i]).ToList();

        /// <summary>Host only: mutes or unmutes a player. False if there is nobody of that id (or it is me).</summary>
        public bool Mute(byte id, bool on)
        {
            if (!IsHost || id == MyId || !_names.TryGetValue(id, out var name)) return false;
            string print = PrintOfPlayer(id);
            if (on) { _muted.Add(id); if (print != null) _mutedPrints[print] = name; }
            else { _muted.Remove(id); if (print != null) _mutedPrints.Remove(print); }
            Together.UI.Toasts.Tell("person", name, on ? "is muted: nobody hears or reads them until you unmute them" : "can be heard and read again", "mute:" + name);
            Debug.Log($"[Mute] {name} {(on ? "muted" : "unmuted")}");
            SendMuted(null);
            return true;
        }

        /// <summary>Host only: mutes if they aren't, unmutes if they are. What it did, in words.</summary>
        public string ToggleMute(byte id)
        {
            bool on = !_muted.Contains(id);
            return Mute(id, on) ? null : "they aren't here";
        }

        void SendMuted(byte? to)
        {
            if (!IsHost || !InRoom) return;
            var w = new NetDataWriter();
            w.Put(MsgMuted);
            w.Put((byte)Mathf.Min(255, _muted.Count));
            foreach (var id in _muted.Take(255)) w.Put(id);
            if (to.HasValue) _client.SendToPeer(to.Value, w, DeliveryMethod.ReliableOrdered);
            else _client.SendToOthers(w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Host: someone came in. A muted computer is still muted; the newcomer learns who is.</summary>
        void MuteOnJoined(byte id)
        {
            if (!IsHost) return;
            string print = PrintOfPlayer(id);
            if (print != null && _mutedPrints.ContainsKey(print)) { _muted.Add(id); SendMuted(null); }
            else if (_muted.Count > 0) SendMuted(id);
        }

        /// <summary>For tests: type a line as a hand would; and a game that sends in spite of being muted.</summary>
        public void TestType(string text) => SendTyped(text);
        public bool TestIgnoreMute;

        void MuteOnLeft(byte id) { _muted.Remove(id); }
        void MuteForget() { _muted.Clear(); _mutedPrints.Clear(); }

        /// <summary>True: handled here (the host's list of who is muted), or dropped (voice or a typed line from
        /// someone muted).</summary>
        bool MuteData(byte type, byte from, NetDataReader r)
        {
            if (type == MsgMuted)
            {
                if (IsHost || from != RelayProtocol.HostId) return true;
                bool was = IAmMuted;
                _muted.Clear();
                int n = r.GetByte();
                for (int i = 0; i < n && r.AvailableBytes > 0; i++) _muted.Add(r.GetByte());
                if (IAmMuted != was)
                    Together.UI.Toasts.Tell("person", IAmMuted ? "The host has muted you" : "The host has unmuted you",
                        IAmMuted ? "Nobody hears your voice or reads what you type until the host unmutes you." : "People hear and read you again.", "muted");
                return true;
            }
            return _muted.Contains(from) && (type == MsgVoice || type == MsgChat);
        }
    }
}
