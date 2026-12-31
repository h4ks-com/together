using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Items
{
    /// <summary>
    /// Sends things' files to whoever in the room needs one (a thing placed in the house whose file they haven't got),
    /// in envelopes, which go in pieces (NetGame.Phone.cs). Who may send what to whom:
    ///  - Anyone missing a file asks for it by its hash ("item.want"): a guest asks the host; the host asks everyone.
    ///  - The host answers anyone in the room with a file it has (its Items folder or its cache). If it hasn't got it,
    ///    it asks the room and passes the file on when it comes.
    ///  - A guest answers only the host, and only with files it has.
    ///  - A file ("item.file") is taken only if this game asked for that hash in the last two minutes; a guest takes
    ///    files only from the host. Its bytes must hash to what was asked for, be at most 24 MB, and pass GlbCheck;
    ///    it is kept in the cache under its hash alone.
    ///  - Sending is limited per person asking: at most 20 files and 64 MB a minute; the same file to the same person
    ///    at most once in 30 seconds. Asking again for the same file waits 20 seconds.
    /// </summary>
    public static class ItemShare
    {
        const float AskAgain = 20f, Forget = 120f, ResendGap = 30f;
        const int FilesPerMinute = 20;
        const long BytesPerMinute = 64L * 1024 * 1024;

        static NetGame _net;
        static readonly Dictionary<string, float> _asked = new Dictionary<string, float>();
        static readonly Dictionary<string, HashSet<byte>> _passOn = new Dictionary<string, HashSet<byte>>();
        static readonly Dictionary<byte, (float since, int files, long bytes)> _budget = new Dictionary<byte, (float, int, long)>();
        static readonly Dictionary<string, float> _lastSent = new Dictionary<string, float>();

        /// <summary>For tests and the log: files sent and taken, and the last refusal.</summary>
        public static int Sent, Taken, RefusedCount;
        public static string LastRefusal = "";

        public static void Tick()
        {
            var net = NetGame.Instance;
            if (net == _net) return;
            if (_net != null) _net.EnvelopeReceived -= Heard;
            _net = net;
            if (_net != null) _net.EnvelopeReceived += Heard;
        }

        static bool InRoom => _net != null && _net.InRoom;

        /// <summary>This game needs a file: ask the room for it.</summary>
        public static void Want(string hash)
        {
            Tick();
            if (!UserItems.IsHash(hash)) return;
            if (!InRoom) return;      // (asked again once in a room: UserItems keeps asking for what stand-ins wait for)
            if (_asked.TryGetValue(hash, out float at) && Time.unscaledTime - at < AskAgain) return;
            _asked[hash] = Time.unscaledTime;
            var h = new JObject { ["h"] = hash }.ToString(Newtonsoft.Json.Formatting.None);
            _net.SendEnvelope(_net.IsHost ? NetGame.Everyone : RelayProtocol.HostId, "item.want", h);
            Debug.Log($"[Items] asked the room for {hash}");
        }

        static void Heard(byte from, string kind, string header, byte[] data)
        {
            if (kind != "item.want" && kind != "item.file") return;
            string hash = null;
            try { hash = (string)JObject.Parse(header ?? "{}")["h"]; } catch (Exception) { }
            if (!UserItems.IsHash(hash)) return;
            if (kind == "item.want") OnWant(from, hash);
            else OnFile(from, hash, data);
        }

        static void OnWant(byte from, string hash)
        {
            if (!InRoom || from == _net.MyId) return;
            if (!_net.IsHost && from != RelayProtocol.HostId) return;      // a guest answers the host only
            var bytes = UserItems.BytesOf(hash);
            if (bytes != null) { Send(from, hash, bytes); return; }
            if (_net.IsHost)
            {
                // the host hasn't got it either: ask the room, and pass it on when it comes
                if (!_passOn.TryGetValue(hash, out var who)) _passOn[hash] = who = new HashSet<byte>();
                who.Add(from);
                Want(hash);
            }
        }

        static void Send(byte to, string hash, byte[] bytes)
        {
            string k = to + ":" + hash;
            if (_lastSent.TryGetValue(k, out float last) && Time.unscaledTime - last < ResendGap) return;
            _budget.TryGetValue(to, out var b);
            if (Time.unscaledTime - b.since > 60f) b = (Time.unscaledTime, 0, 0);
            if (b.files + 1 > FilesPerMinute || b.bytes + bytes.Length > BytesPerMinute) { Debug.Log($"[Items] not sending {hash} to {to} yet: they have had enough this minute"); return; }
            _budget[to] = (b.since, b.files + 1, b.bytes + bytes.Length);
            _lastSent[k] = Time.unscaledTime;
            _net.SendEnvelope(to, "item.file", new JObject { ["h"] = hash }.ToString(Newtonsoft.Json.Formatting.None), bytes, big: true);
            Sent++;
            Debug.Log($"[Items] sending {hash} to {to}: {bytes.Length} bytes in {(bytes.Length + 14999) / 15000} pieces");
        }

        static void OnFile(byte from, string hash, byte[] data) => Take(from, hash, data);

        /// <summary>A file arrived (also called by the test with made-up ones).</summary>
        public static bool Take(byte from, string hash, byte[] data)
        {
            if (!_asked.TryGetValue(hash, out float at) || Time.unscaledTime - at > Forget) return Refuse(hash, "it wasn't asked for");
            if (InRoom && !_net.IsHost && from != RelayProtocol.HostId) return Refuse(hash, "only the host sends files to a guest");
            if (!UserItems.Receive(hash, data, out string why)) return Refuse(hash, why);
            _asked.Remove(hash);
            Taken++;
            Debug.Log($"[Items] took {hash} from {from}: {data.Length} bytes");
            if (_passOn.TryGetValue(hash, out var who))
            {
                _passOn.Remove(hash);
                foreach (var to in who) if (InRoom) Send(to, hash, data);
            }
            return true;
        }

        /// <summary>For the test: mark a hash as asked for without telling anyone.</summary>
        public static void PretendAsked(string hash) => _asked[hash] = Time.unscaledTime;

        static bool Refuse(string hash, string why)
        {
            RefusedCount++;
            LastRefusal = why;
            Debug.Log($"[Items] refused a file sent as {hash}: {why}");
            return false;
        }
    }
}
