using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Net;

namespace Together.Relay;

/// <summary>`together-relay --selftest`: runs a relay plus one host and two guests in this process and checks every route.</summary>
static class SelfTest
{
    sealed class Client : INetEventListener
    {
        public readonly NetManager Net;
        public readonly List<string> Events = new();
        public NetPeer? Peer;
        public string Code = "";
        public byte Id = 255;
        public byte RejectReason;
        readonly string _name;

        public Client(string name)
        {
            _name = name;
            Net = new NetManager(this) { AutoRecycle = true, ChannelsCount = 4 };
            Net.Start();
        }

        public void Connect(int port, string key, byte mode, string code)
        {
            var w = new NetDataWriter();
            w.Put(RelayProtocol.Version);
            w.Put(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            w.Put(mode);
            w.Put(code);
            w.Put(_name);
            Peer = Net.Connect("127.0.0.1", port, w);
        }

        public void Send(byte kind, string text, byte? target = null)
        {
            var w = new NetDataWriter();
            w.Put(kind);
            if (target.HasValue) w.Put(target.Value);
            w.Put(text);
            Peer!.Send(w, DeliveryMethod.ReliableOrdered);
        }

        public void OnNetworkReceive(NetPeer peer, NetPacketReader r, byte channel, DeliveryMethod method)
        {
            switch (r.GetByte())
            {
                case RelayProtocol.RoomCreated: Code = r.GetString(); Events.Add("created"); break;
                case RelayProtocol.Joined: Id = r.GetByte(); Events.Add("joined:" + r.GetString()); break;
                case RelayProtocol.PeerJoined: Events.Add($"peer+{r.GetByte()}:{r.GetString()}"); break;
                case RelayProtocol.PeerLeft: Events.Add($"peer-{r.GetByte()}"); break;
                case RelayProtocol.Data: Events.Add($"data:{r.GetByte()}:{r.GetString()}"); break;
            }
        }

        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
        {
            if (info.AdditionalData is { AvailableBytes: > 0 } d) RejectReason = d.GetByte();
            Events.Add("disconnected");
        }

        public void OnPeerConnected(NetPeer peer) { }
        public void OnConnectionRequest(ConnectionRequest request) => request.Reject();
        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) { }
        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
    }

    public static int Run()
    {
        const int port = 47811;
        const string key = "selftest-key";
        var server = new RelayServer(key, port, 4);
        if (!server.Start()) { Console.Error.WriteLine("selftest: could not open port"); return 1; }
        using var cts = new CancellationTokenSource();
        var thread = new Thread(() => server.Run(cts.Token));
        thread.Start();

        var all = new List<Client>();
        Client New(string n) { var c = new Client(n); all.Add(c); return c; }
        void Pump(int ms = 400)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < until) { foreach (var c in all) c.Net.PollEvents(); Thread.Sleep(5); }
        }

        int failures = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) failures++;
        }

        var host = New("Host");
        host.Connect(port, key, RelayProtocol.ModeHost, "");
        Pump();
        Check("host gets a 6-character invite code", host.Code.Length == 6);

        var a = New("Ann");
        var b = New("Bea");
        a.Connect(port, key, RelayProtocol.ModeJoin, host.Code.ToLowerInvariant());   // codes are case-insensitive
        Pump();
        b.Connect(port, key, RelayProtocol.ModeJoin, host.Code);
        Pump();
        Check("guests get ids 1 and 2", a.Id == 1 && b.Id == 2);
        Check("guest is told the host's name", a.Events.Contains("joined:Host"));
        Check("host hears about both guests", host.Events.Contains("peer+1:Ann") && host.Events.Contains("peer+2:Bea"));
        Check("guests hear about each other", a.Events.Contains("peer+2:Bea") && b.Events.Contains("peer+1:Ann"));

        a.Send(RelayProtocol.SendToHost, "hello host");
        host.Send(RelayProtocol.SendToPeer, "just for Bea", 2);
        host.Send(RelayProtocol.SendToPeer, "for everyone", RelayProtocol.Everyone);
        b.Send(RelayProtocol.SendToOthers, "voice frame");
        a.Send(RelayProtocol.SendToPeer, "guests may not address peers", 2);
        Pump();
        Check("guest -> host", host.Events.Contains("data:1:hello host"));
        Check("host -> one guest only", b.Events.Contains("data:0:just for Bea") && !a.Events.Contains("data:0:just for Bea"));
        Check("host -> everyone", a.Events.Contains("data:0:for everyone") && b.Events.Contains("data:0:for everyone"));
        Check("guest -> all others, not back to sender", host.Events.Contains("data:2:voice frame") && a.Events.Contains("data:2:voice frame") && !b.Events.Contains("data:2:voice frame"));
        Check("guests cannot target a peer directly", !b.Events.Any(e => e.Contains("guests may not")));

        var wrongKey = New("Mallory");
        wrongKey.Connect(port, "not-the-key", RelayProtocol.ModeJoin, host.Code);
        var wrongCode = New("Lost");
        wrongCode.Connect(port, key, RelayProtocol.ModeJoin, "ZZZZZZ");
        var c3 = New("Cat");
        c3.Connect(port, key, RelayProtocol.ModeJoin, host.Code);
        Pump();
        var c4 = New("Dee");
        c4.Connect(port, key, RelayProtocol.ModeJoin, host.Code);
        Pump();
        Check("wrong key is refused", wrongKey.RejectReason == RelayProtocol.ReasonBadKey);
        Check("unknown code is refused", wrongCode.RejectReason == RelayProtocol.ReasonNoSuchRoom);
        Check("fourth player fits, fifth is refused", c3.Id == 3 && c4.RejectReason == RelayProtocol.ReasonRoomFull);

        a.Net.DisconnectAll();
        Pump();
        Check("others hear a guest leave", host.Events.Contains("peer-1") && b.Events.Contains("peer-1"));

        host.Net.DisconnectAll();
        Pump();
        Check("guests are dropped when the host leaves", b.Events.Contains("disconnected") && b.RejectReason == RelayProtocol.ReasonHostLeft);

        foreach (var c in all) c.Net.Stop();
        cts.Cancel();
        thread.Join();
        Console.WriteLine(failures == 0 ? "selftest passed" : $"selftest FAILED ({failures})");
        return failures == 0 ? 0 : 1;
    }
}
