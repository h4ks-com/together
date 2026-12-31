using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using LiteNetLib;
using LiteNetLib.Utils;

namespace Together.Net
{
    /// <summary>
    /// The game's connection to the relay. The host opens a room and gets an invite code; guests join with it.
    /// Everything the players say to each other goes through the relay as opaque packets.
    /// </summary>
    public class RelayClient : INetEventListener, IDeliveryEventListener
    {
        public bool Connected { get; private set; }
        public bool IsHost { get; private set; }
        public byte MyId { get; private set; } = 255;
        public string Code { get; private set; } = "";
        public int PingMs { get; private set; }

        public event Action<string> RoomCreated;            // invite code
        public event Action<byte, string> Joined;           // my id, host's name
        public event Action<byte, string> PeerJoined;       // id, name
        public event Action<byte> PeerLeft;
        public event Action<byte, NetDataReader> Data;      // sender id, payload
        public event Action<string> Disconnected;           // why, in words

        NetManager _net;
        NetPeer _relay;
        readonly NetDataWriter _w = new NetDataWriter();

        public void Start(string address, int port, string key, string playerName, bool host, string code)
        {
            Stop();
            IsHost = host;
            MyId = host ? RelayProtocol.HostId : (byte)255;
            Code = host ? "" : (code ?? "").Trim().ToUpperInvariant();
            _net = new NetManager(this) { AutoRecycle = true, ChannelsCount = 4, DisconnectTimeout = 15000, UpdateTime = 10, UnsyncedDeliveryEvent = true };
            _net.Start();

            var w = new NetDataWriter();
            w.Put(RelayProtocol.Version);
            using (var sha = SHA256.Create()) w.Put(sha.ComputeHash(Encoding.UTF8.GetBytes(key ?? "")));
            w.Put(host ? RelayProtocol.ModeHost : RelayProtocol.ModeJoin);
            w.Put((code ?? "").Trim().ToUpperInvariant());      // (hosting: the code the room had before, if it can have it again)
            w.Put(string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName.Trim());
            try
            {
                _relay = _net.Connect(Steady(address.Trim(), port), w);
            }
            catch (Exception e)
            {
                Stop();
                Disconnected?.Invoke("That relay address doesn't work: " + e.Message);
            }
        }

        /// <summary>The relay's IPv4 address where it has one. Home computers are lent IPv6 addresses for as little as a few
        /// minutes and change over to a new one while we play; the relay then no longer knows who is talking, and everybody
        /// is thrown out of the room. Behind IPv4 the address stays.</summary>
        static IPEndPoint Steady(string address, int port)
        {
            if (!IPAddress.TryParse(address, out _))
                foreach (var ip in Dns.GetHostAddresses(address))
                    if (ip.AddressFamily == AddressFamily.InterNetwork) return new IPEndPoint(ip, port);
            return NetUtils.MakeEndPoint(address, port);
        }

        public void Poll() => _net?.PollEvents();

        public void Stop()
        {
            if (_net != null)
            {
                _net.Stop(true);
                _net = null;
            }
            _relay = null;
            Connected = false;
        }

        // ---------------------------------------------------------------- sending

        /// <summary>To everyone else in the room.</summary>
        public void SendToOthers(NetDataWriter payload, DeliveryMethod method, byte channel = 0)
        {
            if (!Connected) return;
            _w.Reset();
            _w.Put(RelayProtocol.SendToOthers);
            _w.Put(payload.Data, 0, payload.Length);
            _relay.Send(_w, channel, method);
        }

        /// <summary>To the host only (guests asking the host to do something).</summary>
        public void SendToHost(NetDataWriter payload, DeliveryMethod method, byte channel = 0)
        {
            if (!Connected || IsHost) return;
            _w.Reset();
            _w.Put(RelayProtocol.SendToHost);
            _w.Put(payload.Data, 0, payload.Length);
            _relay.Send(_w, channel, method);
        }

        /// <summary>Host only: to one guest, or RelayProtocol.Everyone.</summary>
        public void SendToPeer(byte target, NetDataWriter payload, DeliveryMethod method, byte channel = 0)
        {
            if (!Connected || !IsHost) return;
            _w.Reset();
            _w.Put(RelayProtocol.SendToPeer);
            _w.Put(target);
            _w.Put(payload.Data, 0, payload.Length);
            _relay.Send(_w, channel, method);
        }

        readonly NetDataWriter _pw = new NetDataWriter();
        /// <summary>To everyone else in the room, a piece of a file. arrived is called on the network's thread once the relay
        /// has it. Can be called on any thread. False: there is no line any more.</summary>
        public bool SendPiece(NetDataWriter payload, byte channel, DeliveryMethod method, Action arrived)
        {
            var relay = _relay;
            if (!Connected || relay == null) return false;
            lock (_pw)
            {
                _pw.Reset();
                _pw.Put(RelayProtocol.SendToOthers);
                _pw.Put(payload.Data, 0, payload.Length);
                relay.SendWithDeliveryEvent(_pw, channel, method, arrived);
            }
            return true;
        }

        public void OnMessageDelivered(NetPeer peer, object userData)
        {
            try { (userData as Action)?.Invoke(); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }

        /// <summary>How many packets sent for certain and in order on this channel are still waiting for their turn to go out.</summary>
        public int Waiting(byte channel) => Connected ? _relay.GetPacketsCountInReliableQueue(channel, true) : 0;

        // ---------------------------------------------------------------- receiving

        public void OnNetworkReceive(NetPeer peer, NetPacketReader r, byte channel, DeliveryMethod method)
        {
            if (r.AvailableBytes < 1) return;
            switch (r.GetByte())
            {
                case RelayProtocol.RoomCreated:
                    Code = r.GetString();
                    Connected = true;
                    RoomCreated?.Invoke(Code);
                    break;
                case RelayProtocol.Joined:
                    MyId = r.GetByte();
                    Connected = true;
                    Joined?.Invoke(MyId, r.GetString());
                    break;
                case RelayProtocol.PeerJoined:
                {
                    byte id = r.GetByte();
                    PeerJoined?.Invoke(id, r.GetString());
                    break;
                }
                case RelayProtocol.PeerLeft:
                    PeerLeft?.Invoke(r.GetByte());
                    break;
                case RelayProtocol.Data:
                {
                    byte from = r.GetByte();
                    Data?.Invoke(from, r);
                    break;
                }
            }
        }

        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
        {
            bool was = Connected;
            Connected = false;
            string why;
            if (info.AdditionalData != null && info.AdditionalData.AvailableBytes > 0)
                why = RelayProtocol.Describe(info.AdditionalData.GetByte());
            else if (info.Reason == DisconnectReason.ConnectionFailed || info.Reason == DisconnectReason.HostUnreachable || info.Reason == DisconnectReason.NetworkUnreachable)
                why = "Couldn't reach the relay. Check the address and port, and that the relay is running.";
            else if (info.Reason == DisconnectReason.Timeout)
                why = "Lost the connection to the relay.";
            else if (info.Reason == DisconnectReason.DisconnectPeerCalled)
                why = was ? "Left the room." : "Disconnected.";
            else
                why = "Disconnected (" + info.Reason + ").";
            Disconnected?.Invoke(why);
        }

        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) => PingMs = latency;
        public void OnPeerConnected(NetPeer peer) { }
        public void OnConnectionRequest(ConnectionRequest request) => request.Reject();
        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) { }
    }
}
