using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Net;

namespace Together.Relay;

static class Log
{
    public static void Info(string msg) => Console.WriteLine($"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z  {msg}");
}

sealed class Room
{
    public required string Code;
    public required NetPeer Host;
    public required string HostName;
    public readonly NetPeer?[] Slots = new NetPeer?[RelayProtocol.MaxPlayers];   // index = player id, 0 = host
    public DateTime Created = DateTime.UtcNow;

    public int Count => Slots.Count(s => s != null);
}

sealed class Member
{
    public required Room Room;
    public required byte Id;
    public required string Name;
}

/// <summary>
/// Forwards packets between the players of a room. It never reads game data: it only checks the envelope
/// (who the packet is for) and adds the sender's id. One host and up to three guests per room.
/// </summary>
sealed class RelayServer : INetEventListener
{
    // No 0/O, 1/I/L: invite codes get read out loud.
    const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    const int CodeLength = 6;
    const int MaxPacket = 64 * 1024;

    readonly byte[] _keyHash;
    readonly int _port;
    readonly int _maxRooms;
    readonly NetManager _net;
    readonly Dictionary<string, Room> _rooms = new();
    readonly NetDataWriter _w = new();

    public RelayServer(string key, int port, int maxRooms)
    {
        _keyHash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        _port = port;
        _maxRooms = maxRooms;
        _net = new NetManager(this)
        {
            AutoRecycle = true,
            DisconnectTimeout = 15000,
            UpdateTime = 5,
            ChannelsCount = 4,
            UnsyncedEvents = false,
            AllowPeerAddressChange = true,      // a player's internet address may change while they play (IPv6, or wifi to cable)
        };
    }

    public bool Start() => _net.Start(_port);

    public void Run(CancellationToken stop)
    {
        var lastReport = DateTime.UtcNow;
        while (!stop.IsCancellationRequested)
        {
            try { _net.PollEvents(); }
            catch (Exception e) { Log.Info("A message could not be passed on: " + e.Message); }      // one bad message must not close every room
            Thread.Sleep(2);
            if ((DateTime.UtcNow - lastReport).TotalMinutes >= 10)
            {
                lastReport = DateTime.UtcNow;
                Log.Info($"{_rooms.Count} room(s), {_net.ConnectedPeersCount} player(s) connected.");
            }
        }
        _net.Stop(true);
    }

    // ---------------------------------------------------------------- connecting

    public void OnConnectionRequest(ConnectionRequest request)
    {
        try
        {
            var r = request.Data;
            int version = r.GetInt();
            var keyHash = new byte[32];
            r.GetBytes(keyHash, 32);
            byte mode = r.GetByte();
            string code = r.GetString(16).Trim().ToUpperInvariant();
            string name = Clean(r.GetString(32));

            if (version != RelayProtocol.Version) { Reject(request, RelayProtocol.ReasonBadVersion); return; }
            if (!CryptographicOperations.FixedTimeEquals(keyHash, _keyHash)) { Reject(request, RelayProtocol.ReasonBadKey); return; }

            if (mode == RelayProtocol.ModeHost)
            {
                if (_rooms.Count >= _maxRooms) { Reject(request, RelayProtocol.ReasonServerFull); return; }
                var peer = request.Accept();
                var room = new Room { Code = Wanted(code) ?? NewCode(), Host = peer, HostName = name };
                room.Slots[RelayProtocol.HostId] = peer;
                _rooms[room.Code] = room;
                peer.Tag = new Member { Room = room, Id = RelayProtocol.HostId, Name = name };
                Log.Info($"Room {room.Code} opened by '{name}'.");
            }
            else
            {
                if (!_rooms.TryGetValue(code, out var room)) { Reject(request, RelayProtocol.ReasonNoSuchRoom); return; }
                int slot = Array.IndexOf(room.Slots, null);
                if (slot < 0) { Reject(request, RelayProtocol.ReasonRoomFull); return; }
                var peer = request.Accept();
                room.Slots[slot] = peer;
                peer.Tag = new Member { Room = room, Id = (byte)slot, Name = name };
                Log.Info($"'{name}' joined room {room.Code} as player {slot} ({room.Count}/{RelayProtocol.MaxPlayers}).");
            }
        }
        catch (Exception)
        {
            request.RejectForce();   // malformed request
        }
    }

    public void OnPeerConnected(NetPeer peer)
    {
        if (peer.Tag is not Member me) return;
        var room = me.Room;
        if (me.Id == RelayProtocol.HostId)
        {
            _w.Reset();
            _w.Put(RelayProtocol.RoomCreated);
            _w.Put(room.Code);
            peer.Send(_w, DeliveryMethod.ReliableOrdered);
            return;
        }

        _w.Reset();
        _w.Put(RelayProtocol.Joined);
        _w.Put(me.Id);
        _w.Put(room.HostName);
        peer.Send(_w, DeliveryMethod.ReliableOrdered);

        // tell the newcomer who is already here, and tell everyone else about the newcomer
        for (byte id = 0; id < room.Slots.Length; id++)
        {
            var other = room.Slots[id];
            if (other == null || other == peer || other.Tag is not Member om) continue;
            _w.Reset();
            _w.Put(RelayProtocol.PeerJoined);
            _w.Put(id);
            _w.Put(om.Name);
            peer.Send(_w, DeliveryMethod.ReliableOrdered);

            _w.Reset();
            _w.Put(RelayProtocol.PeerJoined);
            _w.Put(me.Id);
            _w.Put(me.Name);
            other.Send(_w, DeliveryMethod.ReliableOrdered);
        }
    }

    public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
    {
        if (peer.Tag is not Member me) return;
        var room = me.Room;
        if (room.Slots[me.Id] != peer) return;
        room.Slots[me.Id] = null;

        if (me.Id == RelayProtocol.HostId)
        {
            _rooms.Remove(room.Code);
            foreach (var other in room.Slots)
                other?.Disconnect(new[] { RelayProtocol.ReasonHostLeft });
            Log.Info($"Room {room.Code} closed ({info.Reason}).");
            return;
        }

        Log.Info($"'{me.Name}' left room {room.Code} ({info.Reason}).");
        _w.Reset();
        _w.Put(RelayProtocol.PeerLeft);
        _w.Put(me.Id);
        foreach (var other in room.Slots)
            other?.Send(_w, DeliveryMethod.ReliableOrdered);
    }

    // ---------------------------------------------------------------- forwarding

    public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        if (peer.Tag is not Member me || reader.AvailableBytes < 1 || reader.AvailableBytes > MaxPacket) return;
        var room = me.Room;
        byte kind = reader.GetByte();
        switch (kind)
        {
            case RelayProtocol.SendToHost:
                if (me.Id != RelayProtocol.HostId) Forward(room.Host, me.Id, reader, channel, method);
                break;

            case RelayProtocol.SendToPeer:
                if (me.Id != RelayProtocol.HostId || reader.AvailableBytes < 1) break;   // only the host addresses guests
                byte target = reader.GetByte();
                if (target == RelayProtocol.Everyone)
                    ForwardToOthers(room, peer, me.Id, reader, channel, method);
                else if (target < room.Slots.Length && room.Slots[target] is { } t && t != peer)
                    Forward(t, me.Id, reader, channel, method);
                break;

            case RelayProtocol.SendToOthers:
                ForwardToOthers(room, peer, me.Id, reader, channel, method);
                break;
        }
    }

    void ForwardToOthers(Room room, NetPeer sender, byte senderId, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        Wrap(senderId, reader);
        foreach (var other in room.Slots)
            if (other != null && other != sender)
                other.Send(_w, channel, method);
    }

    void Forward(NetPeer to, byte senderId, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        Wrap(senderId, reader);
        to.Send(_w, channel, method);
    }

    void Wrap(byte senderId, NetPacketReader reader)
    {
        _w.Reset();
        _w.Put(RelayProtocol.Data);
        _w.Put(senderId);
        _w.Put(reader.RawData, reader.Position, reader.AvailableBytes);
    }

    // ---------------------------------------------------------------- helpers

    static void Reject(ConnectionRequest request, byte reason) => request.Reject(new[] { reason });

    /// <summary>A host whose connection dropped asks for the code the room had, so everyone's invitation still works.</summary>
    string? Wanted(string code) => code.Length == CodeLength && code.All(c => CodeAlphabet.Contains(c)) && !_rooms.ContainsKey(code) ? code : null;

    string NewCode()
    {
        while (true)
        {
            var chars = new char[CodeLength];
            for (int i = 0; i < CodeLength; i++)
                chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
            var code = new string(chars);
            if (!_rooms.ContainsKey(code)) return code;
        }
    }

    static string Clean(string name)
    {
        var s = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length == 0 ? "Player" : s;
    }

    public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) => Log.Info($"Network error from {endPoint}: {socketError}");
    public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) { }
    public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
}
