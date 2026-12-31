using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Who is who in the room. Someone coming in is asked by the host to show their computer's key (Identity): the host
    /// sends a fresh number, their game signs it with their name. The host's book (People) ties each name to the first
    /// computer that used it, so a second "Ann" from another computer is turned away, and so is anyone using the
    /// host's own name. Until the host vouches for someone, nothing they send is acted on (it is kept, and acted on
    /// the moment they are vouched for; live movement and voice are just dropped); someone turned away is ignored by
    /// every game in the room, even if theirs doesn't leave. The host tells everyone who it vouches for.
    /// A room hosted by an older game never asks: after a few seconds without being asked, everyone there is taken at
    /// their word, as before.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgIdAsk = 36, MsgIdProof = 37, MsgIdTrust = 38;
        /// <summary>How long the host waits for someone to show their key (an older game never does).</summary>
        const float ProofWait = 20f;
        /// <summary>How long a guest waits to be asked before taking the host for an older game.</summary>
        const float OldHostWait = 5f;
        const int MostHeld = 6000, MostHeldBytes = 24 * 1024 * 1024;

        /// <summary>Who the host vouches for (on the host: who has shown their key).</summary>
        readonly HashSet<byte> _vouched = new HashSet<byte>();
        /// <summary>Turned away: everything from them is ignored.</summary>
        readonly HashSet<byte> _turnedAway = new HashSet<byte>();
        /// <summary>In the room but not vouched for yet: their name, and since when.</summary>
        readonly Dictionary<byte, (string name, float since)> _waiting = new Dictionary<byte, (string, float)>();
        /// <summary>Host: the number each newcomer was asked to sign.</summary>
        readonly Dictionary<byte, byte[]> _askedToSign = new Dictionary<byte, byte[]>();
        /// <summary>Host: each player's computer (their key's short name).</summary>
        readonly Dictionary<byte, string> _printOf = new Dictionary<byte, string>();
        /// <summary>What someone not yet vouched for has sent, kept until they are.</summary>
        readonly Dictionary<byte, List<byte[]>> _held = new Dictionary<byte, List<byte[]>>();
        readonly Dictionary<byte, int> _heldBytes = new Dictionary<byte, int>();
        /// <summary>Banned computers (by key) and the name each was banned under.</summary>
        readonly Dictionary<string, string> _bannedNames = new Dictionary<string, string>();
        /// <summary>Guest: let in before the host was known to check people, and not yet named by the host.</summary>
        readonly HashSet<byte> _atTheirWord = new HashSet<byte>();
        bool _askedWhoIAm, _oldHost, _knownToHost, _hostNoted;
        /// <summary>Tests only: play an older game (-tg-noproof: never show my key; -tg-noask: as host, never ask).</summary>
        static readonly bool NoProofForTest = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-noproof") >= 0;
        static readonly bool NoAskForTest = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-noask") >= 0;
        float _joinedAt;

        /// <summary>The host's game is too old to check who people are (everyone there is taken at their word).</summary>
        public bool HostChecksNoOne => _oldHost;
        /// <summary>The host has checked who I am and let me in.</summary>
        public bool KnownToHost => IsHost || _knownToHost;

        /// <summary>Host: the computer (key's short name) of a player in the room.</summary>
        public string PrintOfPlayer(byte id) => id == MyId ? Identity.Print : _printOf.TryGetValue(id, out var p) ? p : null;

        void IdentityStart(string[] args)
        {
            int i = Array.IndexOf(args, "-tg-idfile");
            string file = i >= 0 && i + 1 < args.Length ? args[i + 1]
                : _autoTest ? null                                   // a test copy: a key for the run only
                : Headless ? Identity.CompanionFile(playerName)
                : Identity.ComputerFile;
            Identity.Begin(file);
        }

        void IdentityReset()
        {
            MuteForget();
            _vouched.Clear(); _atTheirWord.Clear(); _turnedAway.Clear(); _waiting.Clear(); _askedToSign.Clear(); _printOf.Clear(); _held.Clear(); _heldBytes.Clear();
            _askedWhoIAm = _oldHost = _knownToHost = _hostNoted = false;
            _joinedAt = Time.unscaledTime;
        }

        /// <summary>Someone came into the room (the relay says): straight in if the host has vouched for them (or the
        /// host's game is an older one that never checks); otherwise they wait, and the host asks them who they are.</summary>
        bool IdLetIn(byte id, string name)
        {
            _turnedAway.Remove(id);      // (a newcomer given the number of someone who has gone)
            if (IsHost && NoAskForTest) { _vouched.Add(id); return true; }
            if (!IsHost && (id == RelayProtocol.HostId || _oldHost || _vouched.Contains(id))) return true;      // (the host is the host)
            _waiting[id] = (name, Time.unscaledTime);
            if (IsHost) AskWhoTheyAre(id);
            return false;
        }

        /// <summary>Someone left (the relay says). True: there's nothing of theirs to tidy away (they were never let in,
        /// or were turned away and tidied away already).</summary>
        bool IdGone(byte id)
        {
            bool turnedAway = _turnedAway.Remove(id);
            _vouched.Remove(id); _atTheirWord.Remove(id); _printOf.Remove(id); _askedToSign.Remove(id); _held.Remove(id); _heldBytes.Remove(id);
            if (_waiting.Remove(id)) return true;
            return turnedAway && !_names.ContainsKey(id);
        }

        void AskWhoTheyAre(byte id)
        {
            var nonce = Identity.Nonce();
            _askedToSign[id] = nonce;
            var w = new NetDataWriter();
            w.Put(MsgIdAsk);
            w.PutBytesWithLength(nonce);
            _client.SendToPeer(id, w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>The host checks who people are after all: its question came late (this game stood still while it loaded, and
        /// took the host for an older one). Whoever was taken at their word meanwhile stays until the host says otherwise (what they
        /// sent has been acted on); anyone who comes in from now on waits for the host's word.</summary>
        void HostDoesCheck()
        {
            _askedWhoIAm = true;
            if (!_oldHost) return;
            _oldHost = false;
            Debug.Log("[Identity] the host does check who people are: its question came late");
            foreach (var id in _names.Keys) if (id != RelayProtocol.HostId && id != MyId) { _atTheirWord.Add(id); _vouched.Add(id); }
        }

        /// <summary>The host asked who I am: sign its number with my computer's key.</summary>
        async void ShowWhoIAm(byte[] nonce)
        {
            HostDoesCheck();
            var client = _client;
            byte[] sig;
            try { sig = await Identity.Sign(playerName, nonce); }
            catch (Exception e) { Debug.LogWarning("[Identity] couldn't sign the host's number: " + e.Message); return; }
            if (_client != client || !InRoom) return;
            var w = new NetDataWriter();
            w.Put(MsgIdProof);
            w.Put(Identity.Public);
            w.PutBytesWithLength(sig);
            w.Put(playerName);
            _client.SendToHost(w, DeliveryMethod.ReliableOrdered);
            Debug.Log($"[Identity] showed the host who I am ({Identity.Print})");
        }

        /// <summary>Host: someone showed their key. In, or turned away (and why).</summary>
        void CheckWhoTheyAre(byte id, string key, byte[] sig, string name)
        {
            if (!_waiting.TryGetValue(id, out var w) || !_askedToSign.TryGetValue(id, out var nonce)) return;
            _askedToSign.Remove(id);
            string claimed = w.name;
            if (!string.Equals((name ?? "").Trim(), (claimed ?? "").Trim(), StringComparison.Ordinal) || !Identity.Verify(key, claimed, nonce, sig))
            {
                TurnAway(id, "Your game couldn't show it is who it says it is.", $"{claimed} couldn't show who they are: turned away");
                return;
            }
            string print = Identity.PrintOf(key);
            if (_bannedNames.ContainsKey(print))
            {
                TurnAway(id, "The host has banned you from this room.", $"{claimed} is banned from this room: turned away");
                return;
            }
            if (_names.Values.Any(n => string.Equals(n.Trim(), claimed.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                TurnAway(id, $"Someone called {claimed} is already in this room. Choose another name (in the menu) and come in again.", $"a second {claimed} was turned away");
                return;
            }
            string companionKey = Together.AI.AiSpawner.Brought(claimed) ? Identity.PublicOfFile(Identity.CompanionFile(claimed)) : null;
            string why = People.Check(claimed, key, playerName, companionKey);
            if (why != null)
            {
                TurnAway(id, why, $"someone came in as {claimed} from another computer: turned away");
                return;
            }
            _printOf[id] = print;
            Debug.Log($"[Identity] {claimed} is who they say (computer {print})");
            Vouch(id);
        }

        /// <summary>Lets someone waiting in: everyone is told, and what they sent meanwhile is acted on.</summary>
        void Vouch(byte id)
        {
            if (!_waiting.TryGetValue(id, out var w)) return;
            _waiting.Remove(id);
            _vouched.Add(id);
            if (IsHost) SendVouched();
            OnPeerJoinedNow(id, w.name);
            Replay(id);
        }

        /// <summary>Host: sends someone away (they couldn't show who they are, their name is someone else's, they're
        /// banned, or the host sent them out). Their game is told why and leaves; every game ignores them from now on,
        /// even if theirs doesn't go.</summary>
        void TurnAway(byte id, string why, string note)
        {
            if (!IsHost || id == MyId) return;
            bool wasIn = _names.ContainsKey(id);
            _waiting.Remove(id); _askedToSign.Remove(id); _held.Remove(id); _heldBytes.Remove(id); _vouched.Remove(id);
            _turnedAway.Add(id);
            var w = new NetDataWriter();
            w.Put(MsgKick);
            w.Put(why);
            _client.SendToPeer(id, w, DeliveryMethod.ReliableOrdered);
            SendVouched();
            if (wasIn) OnPeerLeftNow(id);
            _printOf.Remove(id);
            if (note != null)
            {
                Debug.Log("[Identity] " + note + " (" + why + ")");
                Together.UI.Toasts.Tell("door", "Turned away", note.Substring(0, 1).ToUpperInvariant() + note.Substring(1) + ".", "turnedaway", 10f);
            }
        }

        /// <summary>Host: tells everyone who is vouched for, and who is turned away.</summary>
        void SendVouched()
        {
            if (!IsHost || !InRoom) return;
            var w = new NetDataWriter();
            w.Put(MsgIdTrust);
            w.Put((byte)_vouched.Count);
            foreach (var id in _vouched) w.Put(id);
            w.Put((byte)_turnedAway.Count);
            foreach (var id in _turnedAway) w.Put(id);
            _client.SendToOthers(w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>A guest hears from the host who is vouched for and who is turned away.</summary>
        void HeardVouched(NetDataReader r)
        {
            var now = new HashSet<byte>();
            for (int n = r.GetByte(); n > 0; n--) now.Add(r.GetByte());
            var away = new List<byte>();
            for (int n = r.GetByte(); n > 0; n--) away.Add(r.GetByte());
            HostDoesCheck();      // (a host that vouches is one that checks)
            _vouched.Clear();
            foreach (var id in now) _vouched.Add(id);
            _atTheirWord.RemoveWhere(id => now.Contains(id) || away.Contains(id));
            _vouched.UnionWith(_atTheirWord);
            if (!_knownToHost && now.Contains((byte)MyId)) { _knownToHost = true; Debug.Log("[Identity] the host knows who I am"); }
            foreach (var id in away)
            {
                if (id == MyId) continue;      // (the host's word to me says why, and I leave)
                if (_waiting.Remove(id)) { _held.Remove(id); _heldBytes.Remove(id); }
                else if (_names.ContainsKey(id) && !_turnedAway.Contains(id)) OnPeerLeftNow(id);
                _turnedAway.Add(id);
            }
            foreach (var id in _waiting.Keys.Where(k => now.Contains(k)).ToList()) Vouch(id);
        }

        /// <summary>Before a message is acted on: identity messages are handled here; anything from someone turned away is
        /// dropped; from someone not vouched for yet, kept for later. True: handled (don't act on it).</summary>
        bool IdData(byte type, byte from, NetDataReader r)
        {
            switch (type)
            {
                case MsgIdAsk:
                    if (!IsHost && from == RelayProtocol.HostId && !NoProofForTest) ShowWhoIAm(r.GetBytesWithLength());
                    return true;
                case MsgIdProof:
                    if (IsHost) { string key = r.GetString(4096); var sig = r.GetBytesWithLength(); string name = r.GetString(); CheckWhoTheyAre(from, key, sig, name); }
                    return true;
                case MsgIdTrust:
                    if (!IsHost && from == RelayProtocol.HostId) HeardVouched(r);
                    return true;
            }
            if (_turnedAway.Contains(from)) return true;
            if (Vouched(from)) return false;
            // not vouched for yet: their movement and voice would be stale by then; the rest is kept
            if (type == MsgState || type == MsgVoice) return true;
            var rest = r.GetRemainingBytes();
            if (!_held.TryGetValue(from, out var list)) { _held[from] = list = new List<byte[]>(); _heldBytes[from] = 0; }
            if (list.Count >= MostHeld || _heldBytes[from] + rest.Length > MostHeldBytes) return true;
            var m = new byte[rest.Length + 1];
            m[0] = type;
            Buffer.BlockCopy(rest, 0, m, 1, rest.Length);
            list.Add(m);
            _heldBytes[from] += m.Length;
            return true;
        }

        bool Vouched(byte id) => IsHost ? _vouched.Contains(id) : id == RelayProtocol.HostId || _oldHost || _vouched.Contains(id);

        /// <summary>Acts on what someone sent while they waited, in the order it came.</summary>
        void Replay(byte id)
        {
            if (!_held.TryGetValue(id, out var list)) return;
            _held.Remove(id); _heldBytes.Remove(id);
            foreach (var m in list) OnData(id, new NetDataReader(m));
        }

        void IdentityUpdate()
        {
            if (!InRoom) return;
            if (IsHost)
            {
                // the host's own name is the host's (once its key is read)
                if (!_hostNoted && Identity.Ready && !NoAskForTest) { _hostNoted = true; People.Mine(playerName); }
                foreach (var kv in _waiting.ToList())
                    if (Time.unscaledTime - kv.Value.since > ProofWait)
                        TurnAway(kv.Key, "This house needs a newer Together: update the game and come in again.", $"{kv.Value.name}'s game didn't show who they are (an older Together?): turned away");
            }
            else if (!_askedWhoIAm && !_oldHost && Time.unscaledTime - _joinedAt > OldHostWait)
            {
                _oldHost = true;
                Debug.Log("[Identity] the host's game doesn't check who people are (an older Together): everyone here is taken at their word");
                foreach (var id in _waiting.Keys.ToList()) Vouch(id);
            }
        }
    }
}
