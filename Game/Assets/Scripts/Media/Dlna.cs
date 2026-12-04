using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Together.Media
{
    /// <summary>
    /// Makes the game a TV on the local network that phones and computers can cast to (UPnP/DLNA "media renderer"):
    /// Windows' "Cast to device", VLC, BubbleUPnP, many Android apps and media servers. It announces itself, answers
    /// the questions casting apps ask, takes what they send (an address of a video, song or photo), and reports back
    /// what is playing and how far in.
    /// Commands arrive on a background thread and are queued; the game takes them with TryTake on the main thread.
    /// </summary>
    public class DlnaRenderer : IDisposable
    {
        public class Command
        {
            public string kind;      // "load", "play", "pause", "stop", "seek", "volume", "mute"
            public string url, title, mime;
            public double seconds;
            public int volume;
            public bool mute;
        }

        public readonly ConcurrentQueue<Command> Commands = new ConcurrentQueue<Command>();

        // what the game tells us, for the casting app to read
        public volatile string State = "NO_MEDIA_PRESENT";      // PLAYING, PAUSED_PLAYBACK, STOPPED, TRANSITIONING
        public double Position, Duration;
        public string CurrentUrl = "", CurrentMeta = "";
        public int Volume = 60;
        public bool Muted;

        readonly Func<string> _nameNow;
        readonly string _uuid;
        string _name => _nameNow();
        TcpListener _http;
        UdpClient _ssdp;
        Thread _httpThread, _ssdpThread, _notifyThread;
        volatile bool _stop;
        int _port;
        readonly List<(string sid, string callback, int seq)> _subscribers = new List<(string, string, int)>();

        static readonly string[] Types =
        {
            "upnp:rootdevice", "urn:schemas-upnp-org:device:MediaRenderer:1", "urn:schemas-upnp-org:service:AVTransport:1",
            "urn:schemas-upnp-org:service:RenderingControl:1", "urn:schemas-upnp-org:service:ConnectionManager:1",
        };

        public DlnaRenderer(Func<string> friendlyName, string persistentId)
        {
            _nameNow = friendlyName;
            // the same TV keeps the same identity between runs, so casting apps remember it
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                var h = md5.ComputeHash(Encoding.UTF8.GetBytes("together-tv-" + persistentId));
                _uuid = new Guid(h).ToString();
            }
        }

        public void Start()
        {
            _http = new TcpListener(IPAddress.Any, 0);
            _http.Start();
            _port = ((IPEndPoint)_http.LocalEndpoint).Port;
            _httpThread = new Thread(ServeHttp) { IsBackground = true, Name = "dlna http" };
            _httpThread.Start();
            try
            {
                _ssdp = new UdpClient();
                _ssdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _ssdp.ExclusiveAddressUse = false;
                _ssdp.Client.Bind(new IPEndPoint(IPAddress.Any, 1900));
                foreach (var ip in LocalAddresses())
                    try { _ssdp.JoinMulticastGroup(IPAddress.Parse("239.255.255.250"), ip); } catch (Exception) { }
                _ssdpThread = new Thread(ServeSsdp) { IsBackground = true, Name = "dlna ssdp" };
                _ssdpThread.Start();
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[DLNA] can't listen for casting apps (port 1900): " + e.Message); }
            _notifyThread = new Thread(Announce) { IsBackground = true, Name = "dlna notify" };
            _notifyThread.Start();
            UnityEngine.Debug.Log($"[DLNA] '{_name}' ready on port {_port}, addresses {string.Join(", ", LocalAddresses())}");
        }

        public void Dispose()
        {
            _stop = true;
            try { SendNotify("ssdp:byebye"); } catch (Exception) { }
            try { _http?.Stop(); } catch (Exception) { }
            try { _ssdp?.Close(); } catch (Exception) { }
        }

        static List<IPAddress> LocalAddresses()
        {
            var list = new List<IPAddress>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address)) list.Add(a.Address);
            }
            return list;
        }

        static IPAddress AddressFacing(IPAddress remote)
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(remote, 1900);
                    return ((IPEndPoint)s.LocalEndPoint).Address;
                }
            }
            catch (Exception) { return LocalAddresses().FirstOrDefault() ?? IPAddress.Loopback; }
        }

        string Location(IPAddress me) => $"http://{me}:{_port}/description.xml";

        // ------------------------------------------------------------------ discovery (SSDP)

        void ServeSsdp()
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (!_stop)
            {
                try
                {
                    var data = _ssdp.Receive(ref from);
                    var msg = Encoding.UTF8.GetString(data);
                    if (!msg.StartsWith("M-SEARCH", StringComparison.OrdinalIgnoreCase)) continue;
                    var st = Header(msg, "ST");
                    var targets = st == "ssdp:all" ? Types.Concat(new[] { "uuid:" + _uuid }).ToArray()
                        : Types.Contains(st) || st == "uuid:" + _uuid ? new[] { st } : new string[0];
                    var me = AddressFacing(from.Address);
                    foreach (var t in targets)
                    {
                        string usn = t.StartsWith("uuid:") ? t : $"uuid:{_uuid}::{t}";
                        var reply = "HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=1800\r\nEXT:\r\n" +
                                    $"LOCATION: {Location(me)}\r\nSERVER: Windows/10 UPnP/1.0 Together/1.0\r\nST: {t}\r\nUSN: {usn}\r\n" +
                                    "BOOTID.UPNP.ORG: 1\r\nCONFIGID.UPNP.ORG: 1\r\n\r\n";
                        var bytes = Encoding.UTF8.GetBytes(reply);
                        using (var u = new UdpClient()) u.Send(bytes, bytes.Length, from);
                    }
                }
                catch (Exception) { if (_stop) return; Thread.Sleep(50); }
            }
        }

        void Announce()
        {
            while (!_stop)
            {
                try { SendNotify("ssdp:alive"); } catch (Exception) { }
                for (int i = 0; i < 300 && !_stop; i++) Thread.Sleep(100);      // every 30 seconds
            }
        }

        void SendNotify(string nts)
        {
            var group = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            foreach (var ip in LocalAddresses())
            {
                using (var u = new UdpClient(new IPEndPoint(ip, 0)))
                {
                    foreach (var t in Types.Concat(new[] { "uuid:" + _uuid }))
                    {
                        string usn = t.StartsWith("uuid:") ? t : $"uuid:{_uuid}::{t}";
                        var msg = "NOTIFY * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nCACHE-CONTROL: max-age=1800\r\n" +
                                  $"LOCATION: {Location(ip)}\r\nNT: {t}\r\nNTS: {nts}\r\nSERVER: Windows/10 UPnP/1.0 Together/1.0\r\nUSN: {usn}\r\n\r\n";
                        var b = Encoding.UTF8.GetBytes(msg);
                        u.Send(b, b.Length, group);
                    }
                }
            }
        }

        static string Header(string msg, string name)
        {
            var m = Regex.Match(msg, "^" + Regex.Escape(name) + @":\s*(.*?)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "";
        }

        // ------------------------------------------------------------------ the web side (descriptions, control, events)

        void ServeHttp()
        {
            while (!_stop)
            {
                TcpClient c;
                try { c = _http.AcceptTcpClient(); }
                catch (Exception) { return; }
                ThreadPool.QueueUserWorkItem(_ => Handle(c));
            }
        }

        void Handle(TcpClient c)
        {
            try
            {
                using (c)
                using (var s = c.GetStream())
                {
                    s.ReadTimeout = 5000;
                    var head = new StringBuilder();
                    var buf = new byte[1];
                    while (!head.ToString().EndsWith("\r\n\r\n") && head.Length < 16384)
                    {
                        if (s.Read(buf, 0, 1) <= 0) return;
                        head.Append((char)buf[0]);
                    }
                    var h = head.ToString();
                    var first = h.Split('\n')[0].Trim().Split(' ');
                    string method = first[0], path = first.Length > 1 ? first[1] : "/";
                    int.TryParse(Header(h, "Content-Length"), out int len);
                    var body = new byte[len];
                    int got = 0;
                    while (got < len) { int n = s.Read(body, got, len - got); if (n <= 0) break; got += n; }
                    var text = Encoding.UTF8.GetString(body, 0, got);
                    var remote = ((IPEndPoint)c.Client.RemoteEndPoint).Address;

                    if (method == "GET" && path.StartsWith("/description.xml")) Reply(s, 200, "text/xml", DeviceXml());
                    else if (method == "GET" && path.StartsWith("/AVTransport.xml")) Reply(s, 200, "text/xml", Scpd.AVTransport);
                    else if (method == "GET" && path.StartsWith("/RenderingControl.xml")) Reply(s, 200, "text/xml", Scpd.RenderingControl);
                    else if (method == "GET" && path.StartsWith("/ConnectionManager.xml")) Reply(s, 200, "text/xml", Scpd.ConnectionManager);
                    else if (method == "POST" && path.EndsWith("/control")) Control(s, path, Header(h, "SOAPACTION"), text);
                    else if (method == "SUBSCRIBE") Subscribe(s, path, h);
                    else if (method == "UNSUBSCRIBE") { lock (_subscribers) _subscribers.RemoveAll(x => x.sid == Header(h, "SID")); Reply(s, 200, null, ""); }
                    else Reply(s, 404, "text/plain", "not here");
                }
            }
            catch (Exception) { }
        }

        static void Reply(Stream s, int code, string type, string body, string extra = "")
        {
            var b = Encoding.UTF8.GetBytes(body ?? "");
            var head = $"HTTP/1.1 {code} {(code == 200 ? "OK" : code == 500 ? "Internal Server Error" : "Not Found")}\r\n" +
                       (type != null ? $"Content-Type: {type}; charset=\"utf-8\"\r\n" : "") +
                       $"Content-Length: {b.Length}\r\nServer: Windows/10 UPnP/1.0 Together/1.0\r\nConnection: close\r\n{extra}\r\n";
            var hb = Encoding.UTF8.GetBytes(head);
            s.Write(hb, 0, hb.Length);
            s.Write(b, 0, b.Length);
        }

        string DeviceXml() =>
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root xmlns=\"urn:schemas-upnp-org:device-1-0\" xmlns:dlna=\"urn:schemas-dlna-org:device-1-0\">" +
            "<specVersion><major>1</major><minor>0</minor></specVersion><device>" +
            "<deviceType>urn:schemas-upnp-org:device:MediaRenderer:1</deviceType>" +
            $"<friendlyName>{Esc(_name)}</friendlyName><manufacturer>Together</manufacturer><modelName>Together TV</modelName>" +
            "<modelDescription>The TV in the Together house</modelDescription><modelNumber>1</modelNumber>" +
            $"<UDN>uuid:{_uuid}</UDN><dlna:X_DLNADOC>DMR-1.50</dlna:X_DLNADOC><serviceList>" +
            Service("AVTransport") + Service("RenderingControl") + Service("ConnectionManager") +
            "</serviceList></device></root>";

        static string Service(string n) =>
            $"<service><serviceType>urn:schemas-upnp-org:service:{n}:1</serviceType><serviceId>urn:upnp-org:serviceId:{n}</serviceId>" +
            $"<SCPDURL>/{n}.xml</SCPDURL><controlURL>/{n}/control</controlURL><eventSubURL>/{n}/event</eventSubURL></service>";

        static string Esc(string s) => System.Security.SecurityElement.Escape(s ?? "");

        static string Arg(string xml, string name)
        {
            var m = Regex.Match(xml, $"<{name}[^>]*>(.*?)</{name}>", RegexOptions.Singleline);
            return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value) : "";
        }

        static string Clock(double s)
        {
            if (s < 0 || double.IsNaN(s)) s = 0;
            var t = TimeSpan.FromSeconds(s);
            return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        }

        static double ParseClock(string s)
        {
            var parts = s.Split(':');
            double total = 0;
            foreach (var p in parts) total = total * 60 + double.Parse(p, CultureInfo.InvariantCulture);
            return total;
        }

        void Control(Stream s, string path, string soapAction, string body)
        {
            string action = soapAction.Trim('"');
            action = action.Substring(action.LastIndexOf('#') + 1);
            string service = path.Split('/')[1];
            string ns = $"urn:schemas-upnp-org:service:{service}:1";
            string outArgs = "";
            switch (action)
            {
                case "SetAVTransportURI":
                    CurrentUrl = Arg(body, "CurrentURI");
                    CurrentMeta = Arg(body, "CurrentURIMetaData");
                    var title = Arg(CurrentMeta, "dc:title");
                    var res = Regex.Match(CurrentMeta, "protocolInfo=\"([^\"]*)\"");
                    string mime = res.Success ? res.Groups[1].Value.Split(':').ElementAtOrDefault(2) : "";
                    State = "STOPPED";
                    Commands.Enqueue(new Command { kind = "load", url = CurrentUrl, title = title, mime = mime });
                    Notify();
                    break;
                case "SetNextAVTransportURI": break;
                case "Play": Commands.Enqueue(new Command { kind = "play" }); State = "TRANSITIONING"; Notify(); break;
                case "Pause": Commands.Enqueue(new Command { kind = "pause" }); State = "PAUSED_PLAYBACK"; Notify(); break;
                case "Stop": Commands.Enqueue(new Command { kind = "stop" }); State = "STOPPED"; Notify(); break;
                case "Seek":
                    var unit = Arg(body, "Unit");
                    var target = Arg(body, "Target");
                    if (unit == "REL_TIME" || unit == "ABS_TIME") Commands.Enqueue(new Command { kind = "seek", seconds = ParseClock(target) });
                    break;
                case "GetTransportInfo":
                    outArgs = $"<CurrentTransportState>{State}</CurrentTransportState><CurrentTransportStatus>OK</CurrentTransportStatus><CurrentSpeed>1</CurrentSpeed>";
                    break;
                case "GetPositionInfo":
                    outArgs = $"<Track>1</Track><TrackDuration>{Clock(Duration)}</TrackDuration><TrackMetaData>{Esc(CurrentMeta)}</TrackMetaData>" +
                              $"<TrackURI>{Esc(CurrentUrl)}</TrackURI><RelTime>{Clock(Position)}</RelTime><AbsTime>{Clock(Position)}</AbsTime>" +
                              "<RelCount>2147483647</RelCount><AbsCount>2147483647</AbsCount>";
                    break;
                case "GetMediaInfo":
                    outArgs = $"<NrTracks>{(string.IsNullOrEmpty(CurrentUrl) ? 0 : 1)}</NrTracks><MediaDuration>{Clock(Duration)}</MediaDuration>" +
                              $"<CurrentURI>{Esc(CurrentUrl)}</CurrentURI><CurrentURIMetaData>{Esc(CurrentMeta)}</CurrentURIMetaData>" +
                              "<NextURI></NextURI><NextURIMetaData></NextURIMetaData><PlayMedium>NETWORK</PlayMedium><RecordMedium>NOT_IMPLEMENTED</RecordMedium><WriteStatus>NOT_IMPLEMENTED</WriteStatus>";
                    break;
                case "GetDeviceCapabilities":
                    outArgs = "<PlayMedia>NETWORK</PlayMedia><RecMedia>NOT_IMPLEMENTED</RecMedia><RecQualityModes>NOT_IMPLEMENTED</RecQualityModes>";
                    break;
                case "GetTransportSettings":
                    outArgs = "<PlayMode>NORMAL</PlayMode><RecQualityMode>NOT_IMPLEMENTED</RecQualityMode>";
                    break;
                case "GetCurrentTransportActions":
                    outArgs = "<Actions>Play,Pause,Stop,Seek</Actions>";
                    break;
                case "GetVolume": outArgs = $"<CurrentVolume>{Volume}</CurrentVolume>"; break;
                case "SetVolume":
                    int.TryParse(Arg(body, "DesiredVolume"), out Volume);
                    Commands.Enqueue(new Command { kind = "volume", volume = Volume });
                    Notify();
                    break;
                case "GetMute": outArgs = $"<CurrentMute>{(Muted ? 1 : 0)}</CurrentMute>"; break;
                case "SetMute":
                    Muted = Arg(body, "DesiredMute") == "1" || Arg(body, "DesiredMute").ToLowerInvariant() == "true";
                    Commands.Enqueue(new Command { kind = "mute", mute = Muted });
                    Notify();
                    break;
                case "GetProtocolInfo":
                    outArgs = "<Source></Source><Sink>" + Esc(string.Join(",", new[]
                    {
                        "video/mp4", "video/x-matroska", "video/webm", "video/quicktime", "video/x-msvideo", "video/mpeg", "video/mp2t", "video/x-flv",
                        "video/3gpp", "video/x-ms-wmv", "audio/mpeg", "audio/mp4", "audio/aac", "audio/x-flac", "audio/flac", "audio/wav", "audio/x-wav",
                        "audio/ogg", "audio/L16", "image/jpeg", "image/png", "image/gif", "image/webp", "application/vnd.apple.mpegurl", "application/x-mpegURL",
                    }.Select(m => "http-get:*:" + m + ":*"))) + "</Sink>";
                    break;
                case "GetCurrentConnectionIDs": outArgs = "<ConnectionIDs>0</ConnectionIDs>"; break;
                case "GetCurrentConnectionInfo":
                    outArgs = "<RcsID>0</RcsID><AVTransportID>0</AVTransportID><ProtocolInfo></ProtocolInfo><PeerConnectionManager></PeerConnectionManager>" +
                              "<PeerConnectionID>-1</PeerConnectionID><Direction>Input</Direction><Status>OK</Status>";
                    break;
                default:
                    Reply(s, 500, "text/xml", "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><s:Fault><faultcode>s:Client</faultcode><faultstring>UPnPError</faultstring><detail><UPnPError xmlns=\"urn:schemas-upnp-org:control-1-0\"><errorCode>401</errorCode><errorDescription>Invalid Action</errorDescription></UPnPError></detail></s:Fault></s:Body></s:Envelope>");
                    return;
            }
            Reply(s, 200, "text/xml",
                "<?xml version=\"1.0\" encoding=\"utf-8\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                $"<s:Body><u:{action}Response xmlns:u=\"{ns}\">{outArgs}</u:{action}Response></s:Body></s:Envelope>", "EXT:\r\n");
        }

        // ------------------------------------------------------------------ events (some casting apps, like Windows, need them)

        void Subscribe(Stream s, string path, string h)
        {
            string sid = Header(h, "SID");
            if (string.IsNullOrEmpty(sid))
            {
                var cb = Regex.Match(Header(h, "CALLBACK"), "<([^>]+)>");
                sid = "uuid:" + Guid.NewGuid();
                if (cb.Success) lock (_subscribers) _subscribers.Add((sid, cb.Groups[1].Value + "|" + path.Split('/')[1], 0));
            }
            Reply(s, 200, null, "", $"SID: {sid}\r\nTIMEOUT: Second-1800\r\n");
            ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(200); Notify(); });
        }

        /// <summary>Tells subscribed casting apps the state changed (call after updating State, Position...).</summary>
        public void Notify()
        {
            List<(string sid, string callback, int seq)> subs;
            lock (_subscribers) subs = _subscribers.ToList();
            for (int i = 0; i < subs.Count; i++)
            {
                var (sid, cb, seq) = subs[i];
                var parts = cb.Split('|');
                string url = parts[0], service = parts.Length > 1 ? parts[1] : "AVTransport";
                string change = service == "RenderingControl"
                    ? $"<Event xmlns=\"urn:schemas-upnp-org:metadata-1-0/RCS/\"><InstanceID val=\"0\"><Volume channel=\"Master\" val=\"{Volume}\"/><Mute channel=\"Master\" val=\"{(Muted ? 1 : 0)}\"/></InstanceID></Event>"
                    : $"<Event xmlns=\"urn:schemas-upnp-org:metadata-1-0/AVT/\"><InstanceID val=\"0\"><TransportState val=\"{State}\"/><CurrentTrackDuration val=\"{Clock(Duration)}\"/>" +
                      $"<AVTransportURI val=\"{Esc(CurrentUrl)}\"/><CurrentTransportActions val=\"Play,Pause,Stop,Seek\"/></InstanceID></Event>";
                string xml = "<?xml version=\"1.0\"?><e:propertyset xmlns:e=\"urn:schemas-upnp-org:event-1-0\"><e:property><LastChange>" + Esc(change) +
                             "</LastChange></e:property></e:propertyset>";
                int n = seq;
                lock (_subscribers)
                {
                    int k = _subscribers.FindIndex(x => x.sid == sid);
                    if (k >= 0) _subscribers[k] = (sid, cb, seq + 1);
                }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        var u = new Uri(url);
                        using (var c = new TcpClient())
                        {
                            c.Connect(u.Host, u.Port);
                            using (var st = c.GetStream())
                            {
                                var b = Encoding.UTF8.GetBytes(xml);
                                var head = $"NOTIFY {u.PathAndQuery} HTTP/1.1\r\nHOST: {u.Host}:{u.Port}\r\nCONTENT-TYPE: text/xml; charset=\"utf-8\"\r\nNT: upnp:event\r\nNTS: upnp:propchange\r\n" +
                                           $"SID: {sid}\r\nSEQ: {n}\r\nCONTENT-LENGTH: {b.Length}\r\nConnection: close\r\n\r\n";
                                var hb = Encoding.UTF8.GetBytes(head);
                                st.Write(hb, 0, hb.Length);
                                st.Write(b, 0, b.Length);
                                st.ReadTimeout = 2000;
                                try { st.ReadByte(); } catch (Exception) { }
                            }
                        }
                    }
                    catch (Exception) { }
                });
            }
        }

        /// <summary>The service descriptions casting apps download to learn what the TV can do.</summary>
        static class Scpd
        {
            static string Doc(string actions, string vars) =>
                "<?xml version=\"1.0\"?><scpd xmlns=\"urn:schemas-upnp-org:service-1-0\"><specVersion><major>1</major><minor>0</minor></specVersion>" +
                $"<actionList>{actions}</actionList><serviceStateTable>{vars}</serviceStateTable></scpd>";

            static string A(string name, params string[] args)
            {
                var sb = new StringBuilder($"<action><name>{name}</name><argumentList>");
                foreach (var a in args)
                {
                    var p = a.Split(':');     // in/out:Name:RelatedStateVariable
                    sb.Append($"<argument><name>{p[1]}</name><direction>{p[0]}</direction><relatedStateVariable>{p[2]}</relatedStateVariable></argument>");
                }
                return sb.Append("</argumentList></action>").ToString();
            }

            static string V(string name, string type, bool events = false, params string[] allowed)
            {
                var list = allowed.Length == 0 ? "" : "<allowedValueList>" + string.Join("", allowed.Select(x => $"<allowedValue>{x}</allowedValue>")) + "</allowedValueList>";
                return $"<stateVariable sendEvents=\"{(events ? "yes" : "no")}\"><name>{name}</name><dataType>{type}</dataType>{list}</stateVariable>";
            }

            const string I = "in:InstanceID:A_ARG_TYPE_InstanceID";

            public static readonly string AVTransport = Doc(
                A("SetAVTransportURI", I, "in:CurrentURI:AVTransportURI", "in:CurrentURIMetaData:AVTransportURIMetaData") +
                A("SetNextAVTransportURI", I, "in:NextURI:NextAVTransportURI", "in:NextURIMetaData:NextAVTransportURIMetaData") +
                A("GetMediaInfo", I, "out:NrTracks:NumberOfTracks", "out:MediaDuration:CurrentMediaDuration", "out:CurrentURI:AVTransportURI",
                    "out:CurrentURIMetaData:AVTransportURIMetaData", "out:NextURI:NextAVTransportURI", "out:NextURIMetaData:NextAVTransportURIMetaData",
                    "out:PlayMedium:PlaybackStorageMedium", "out:RecordMedium:RecordStorageMedium", "out:WriteStatus:RecordMediumWriteStatus") +
                A("GetTransportInfo", I, "out:CurrentTransportState:TransportState", "out:CurrentTransportStatus:TransportStatus", "out:CurrentSpeed:TransportPlaySpeed") +
                A("GetPositionInfo", I, "out:Track:CurrentTrack", "out:TrackDuration:CurrentTrackDuration", "out:TrackMetaData:CurrentTrackMetaData",
                    "out:TrackURI:CurrentTrackURI", "out:RelTime:RelativeTimePosition", "out:AbsTime:AbsoluteTimePosition",
                    "out:RelCount:RelativeCounterPosition", "out:AbsCount:AbsoluteCounterPosition") +
                A("GetDeviceCapabilities", I, "out:PlayMedia:PossiblePlaybackStorageMedia", "out:RecMedia:PossibleRecordStorageMedia", "out:RecQualityModes:PossibleRecordQualityModes") +
                A("GetTransportSettings", I, "out:PlayMode:CurrentPlayMode", "out:RecQualityMode:CurrentRecordQualityMode") +
                A("Stop", I) + A("Play", I, "in:Speed:TransportPlaySpeed") + A("Pause", I) +
                A("Seek", I, "in:Unit:A_ARG_TYPE_SeekMode", "in:Target:A_ARG_TYPE_SeekTarget") +
                A("GetCurrentTransportActions", I, "out:Actions:CurrentTransportActions"),
                V("TransportState", "string", false, "STOPPED", "PLAYING", "PAUSED_PLAYBACK", "TRANSITIONING", "NO_MEDIA_PRESENT") +
                V("TransportStatus", "string", false, "OK", "ERROR_OCCURRED") + V("PlaybackStorageMedium", "string") + V("RecordStorageMedium", "string") +
                V("PossiblePlaybackStorageMedia", "string") + V("PossibleRecordStorageMedia", "string") + V("CurrentPlayMode", "string", false, "NORMAL") +
                V("TransportPlaySpeed", "string", false, "1") + V("RecordMediumWriteStatus", "string") + V("CurrentRecordQualityMode", "string") +
                V("PossibleRecordQualityModes", "string") + V("NumberOfTracks", "ui4") + V("CurrentTrack", "ui4") + V("CurrentTrackDuration", "string") +
                V("CurrentMediaDuration", "string") + V("CurrentTrackMetaData", "string") + V("CurrentTrackURI", "string") + V("AVTransportURI", "string") +
                V("AVTransportURIMetaData", "string") + V("NextAVTransportURI", "string") + V("NextAVTransportURIMetaData", "string") +
                V("RelativeTimePosition", "string") + V("AbsoluteTimePosition", "string") + V("RelativeCounterPosition", "i4") + V("AbsoluteCounterPosition", "i4") +
                V("CurrentTransportActions", "string") + V("LastChange", "string", true) + V("A_ARG_TYPE_SeekMode", "string", false, "REL_TIME", "ABS_TIME", "TRACK_NR") +
                V("A_ARG_TYPE_SeekTarget", "string") + V("A_ARG_TYPE_InstanceID", "ui4"));

            public static readonly string RenderingControl = Doc(
                A("GetVolume", I, "in:Channel:A_ARG_TYPE_Channel", "out:CurrentVolume:Volume") +
                A("SetVolume", I, "in:Channel:A_ARG_TYPE_Channel", "in:DesiredVolume:Volume") +
                A("GetMute", I, "in:Channel:A_ARG_TYPE_Channel", "out:CurrentMute:Mute") +
                A("SetMute", I, "in:Channel:A_ARG_TYPE_Channel", "in:DesiredMute:Mute"),
                V("Volume", "ui2") + V("Mute", "boolean") + V("LastChange", "string", true) + V("A_ARG_TYPE_Channel", "string", false, "Master") + V("A_ARG_TYPE_InstanceID", "ui4"));

            public static readonly string ConnectionManager = Doc(
                A("GetProtocolInfo", "out:Source:SourceProtocolInfo", "out:Sink:SinkProtocolInfo") +
                A("GetCurrentConnectionIDs", "out:ConnectionIDs:CurrentConnectionIDs") +
                A("GetCurrentConnectionInfo", "in:ConnectionID:A_ARG_TYPE_ConnectionID", "out:RcsID:A_ARG_TYPE_RcsID", "out:AVTransportID:A_ARG_TYPE_AVTransportID",
                    "out:ProtocolInfo:A_ARG_TYPE_ProtocolInfo", "out:PeerConnectionManager:A_ARG_TYPE_ConnectionManager", "out:PeerConnectionID:A_ARG_TYPE_ConnectionID",
                    "out:Direction:A_ARG_TYPE_Direction", "out:Status:A_ARG_TYPE_ConnectionStatus"),
                V("SourceProtocolInfo", "string", true) + V("SinkProtocolInfo", "string", true) + V("CurrentConnectionIDs", "string", true) +
                V("A_ARG_TYPE_ConnectionStatus", "string", false, "OK", "ContentFormatMismatch", "InsufficientBandwidth", "UnreliableChannel", "Unknown") +
                V("A_ARG_TYPE_ConnectionManager", "string") + V("A_ARG_TYPE_Direction", "string", false, "Input", "Output") + V("A_ARG_TYPE_ProtocolInfo", "string") +
                V("A_ARG_TYPE_ConnectionID", "i4") + V("A_ARG_TYPE_AVTransportID", "i4") + V("A_ARG_TYPE_RcsID", "i4"));
        }
    }
}
