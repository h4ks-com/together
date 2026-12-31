using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// The phone's brain, one per game. It keeps this player's phone (chats, photos, settings), runs the two little web
    /// servers on this computer (the phone's own screens, with a secret key; and the in-game websites), and carries the
    /// phone's traffic through the room: texts, photos, videos, voice notes, reactions, calls, video frames, website
    /// requests, printed photos. The phone's screen (a web page) and the AI companion both use it through the same calls.
    /// </summary>
    public partial class PhoneHub : MonoBehaviour
    {
        public static PhoneHub Instance { get; private set; }
        /// <summary>The phone's screen has the keyboard (typing in it): the game's keys stand aside.</summary>
        public static bool KeyboardTaken;

        public PhoneData Data { get; private set; }
        public string Me => _net != null ? _net.playerName : "Player";
        public int OsPort => _os != null ? _os.Port : 0;
        public int SitesPort => _sites != null ? _sites.Port : 0;
        public string Token { get; } = Guid.NewGuid().ToString("N");
        public string SitesBase => $"http://127.0.0.1:{SitesPort}";
        public string OsUrl => $"http://127.0.0.1:{OsPort}/os/index.html?t={Token}";

        NetGame _net;
        HttpServer _os, _sites;
        readonly SiteStore _store = new SiteStore();
        long _version;
        TaskCompletionSource<bool> _changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly ConcurrentDictionary<string, TaskCompletionSource<(int status, string type, string headers, byte[] body)>> _webWaits =
            new ConcurrentDictionary<string, TaskCompletionSource<(int, string, string, byte[])>>();
        readonly List<JObject> _notes = new List<JObject>();       // notifications not yet seen by the screen

        /// <summary>Things the AI companion should hear about (a text, a call...), as plain sentences.</summary>
        public event Action<string> Notice;
        /// <summary>A text/photo/voice note arrived: (thread, message).</summary>
        public event Action<PhoneData.Thread, PhoneData.Message> MessageArrived;

        public static PhoneHub Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Phone");
            DontDestroyOnLoad(go);
            return go.AddComponent<PhoneHub>();
        }

        void Awake()
        {
            Instance = this;
            MainThread.Init();
        }

        void Start()
        {
            _net = NetGame.Instance;
            Data = new PhoneData(Me);
            _sites = new HttpServer("in-game sites", SiteRequest);
            _sites.Start();
            _os = new HttpServer("phone screens", OsRequest);
            _os.Start();
            AppsStart();
            if (!WebSafety.NoBrowser) { WebSafety.Changed += Changed; WebSafety.Check(); }      // is the web safety lock on? (no prompt)
            if (_net != null)
            {
                _net.EnvelopeReceived += OnEnvelope;
                _net.PlayerJoined += (id, name) => { Changed(); OnJoined(id, name); };
                _net.PlayerLeft += (id, name) => { if (Call.with == name) EndCall("they left", false); Changed(); };
            }
            Debug.Log($"[Phone] ready: screens on {OsPort}, sites on {SitesPort}");
            // automated tests drive the phone's screens through their API, which needs its key (test copies only)
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0) Debug.Log($"[Phone] test key {Token}");
        }

        void OnDestroy()
        {
            _os?.Stop();
            _sites?.Stop();
            Data?.SaveIfDirty(true);
            _store.SaveSoon(true);
        }

        void Update() { using (Hitches.Took("phone")) Every(); }
        void Every()
        {
            using (Hitches.Took("what the phone's pages asked for")) MainThread.Pump();
            Data?.SaveIfDirty();
            using (Hitches.Took("saving", "what the phone's pages keep")) _store.SaveSoon();
            using (Hitches.Took("calls")) CallUpdate();
            // the owner's name can change (menu): the phone follows the player's name
            if (Data != null && Data.Owner != Me && !string.IsNullOrWhiteSpace(Me)) { Data.SaveIfDirty(true); Data = new PhoneData(Me); Changed(); }
        }

        /// <summary>Something the screen should redraw changed.</summary>
        public void Changed()
        {
            Interlocked.Increment(ref _version);
            var old = Interlocked.Exchange(ref _changed, new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
            old.TrySetResult(true);
        }

        // where the phone should open next time its screen looks (a toast was clicked, or the phone key pressed on one)
        JObject _openAt;
        public void OpenAt(JObject at) { _openAt = at; Changed(); }
        public JObject TakeOpenAt() { var a = _openAt; _openAt = null; return a; }

        /// <summary>The same news as a toast on the game's own screen, unless the phone is already in your hand (its
        /// screen shows it there) or it is set not to disturb (calls still come through).</summary>
        void ToastFor(string kind, string title, string body, string thread, string icon)
        {
            if (PhoneDevice.Local != null && PhoneDevice.Local.Up) return;
            if (Data != null && Data.S.settings.doNotDisturb && kind != "call") return;
            Together.UI.Toasts.Show(new Together.UI.Toasts.Toast
            {
                icon = icon ?? (kind == "call" ? "call" : "message"), title = title, body = body,
                group = "phone:" + (thread ?? kind + ":" + title), phone = true, seconds = 8f,
                phoneAt = thread != null ? new JObject { ["thread"] = thread } : kind == "call" ? new JObject { ["screen"] = "phoneapp" } : null,
            });
        }

        void Note(string kind, string title, string body, string thread = null, string icon = null)
        {
            ToastFor(kind, title, body, thread, icon);
            lock (_notes)
            {
                _notes.Add(new JObject { ["kind"] = kind, ["title"] = title, ["body"] = body, ["thread"] = thread, ["time"] = PhoneData.Now });
                if (_notes.Count > 20) _notes.RemoveAt(0);
            }
            Changed();
        }

        // ================================================================== in-game websites (this computer's side)

        static readonly string Csp =
            "default-src 'self' data: blob:; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; " +
            "media-src 'self' data: blob:; connect-src 'self'; font-src 'self' data:; frame-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'";

        async Task<HttpResponse> SiteRequest(HttpRequest req)
        {
            // without the web safety lock, this computer's browser gets no site at all (a game with no screen, like the
            // AI's, has no browser: its own tools read the sites)
            if (!WebSafety.NoBrowser && !WebSafety.Safe)
            {
                var locked = HttpResponse.Text(WebSafety.Why, 403);
                locked.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
                return locked;
            }
            if (req.Path == "/" || req.Path == "") return HttpResponse.Redirect("/search/");
            HttpResponse res;
            bool host = _net == null || !_net.InRoom || _net.IsHost;
            if (host) res = await _store.Handle(req, Me, true, () => RoomNames());
            else res = ServeCached(req) ?? await AskHost(req);      // (a guest's own copy of an app it has, first)
            // these rules come from this computer, whatever the host sent: pages may only load from here
            res.Headers["Content-Security-Policy"] = Csp + $"; frame-ancestors 'self' http://127.0.0.1:{OsPort}";
            res.Headers["X-Content-Type-Options"] = "nosniff";
            res.Headers["Referrer-Policy"] = "same-origin";
            res.Headers["X-DNS-Prefetch-Control"] = "off";
            if (res.Headers.TryGetValue("Location", out var loc) && !WebDisplays.SafeSitePath(loc)) { res.Headers.Remove("Location"); res.Status = 400; }
            if (res.Body != null && (res.Type ?? "").StartsWith("text/html", StringComparison.OrdinalIgnoreCase)) res.Body = WithGuard(res.Body);
            return res;
        }

        // A second layer under the firewall rule: pages lose the browser's peer-to-peer connections (WebRTC), the one way
        // to reach other addresses that the page rules above don't cover. It runs before any of the page's own code, in
        // the page and in any frame it makes. (A determined page might find a way round this; the firewall rule is the
        // lock that can't be got round, which is why sites need it.)
        const string Guard = "<script>(()=>{const N=['RTCPeerConnection','webkitRTCPeerConnection','RTCDataChannel','RTCIceCandidate','RTCSessionDescription','RTCRtpSender','RTCRtpReceiver','RTCRtpTransceiver','RTCCertificate'];" +
            "const kill=w=>{if(!w)return w;for(const n of N){try{Object.defineProperty(w,n,{value:undefined,writable:false,configurable:false})}catch(e){}}return w};kill(window);" +
            "const f=Object.getOwnPropertyDescriptor(HTMLIFrameElement.prototype,'contentWindow');Object.defineProperty(HTMLIFrameElement.prototype,'contentWindow',{get(){return kill(f.get.call(this))},configurable:false});" +
            "const g=Object.getOwnPropertyDescriptor(HTMLIFrameElement.prototype,'contentDocument');Object.defineProperty(HTMLIFrameElement.prototype,'contentDocument',{get(){const d=g.get.call(this);if(d)kill(d.defaultView);return d},configurable:false});" +
            "})();</script>";

        static byte[] WithGuard(byte[] html)
        {
            string s = Encoding.UTF8.GetString(html);
            int head = s.IndexOf("<head", StringComparison.OrdinalIgnoreCase);
            int at = head >= 0 ? s.IndexOf('>', head) + 1 : 0;
            if (at <= 0)
            {
                int doc = s.IndexOf("<!doctype", StringComparison.OrdinalIgnoreCase);
                at = doc >= 0 ? s.IndexOf('>', doc) + 1 : 0;
            }
            return Encoding.UTF8.GetBytes(s.Substring(0, at) + Guard + s.Substring(at));
        }

        public List<string> RoomNames()
        {
            if (_net == null || !_net.InRoom) return new List<string> { Me };
            return _net.Players.Select(p => p.Value).ToList();
        }

        /// <summary>A guest's site request goes to the host's game, which answers it.</summary>
        async Task<HttpResponse> AskHost(HttpRequest req)
        {
            string rid = Guid.NewGuid().ToString("N");
            var tcs = new TaskCompletionSource<(int, string, string, byte[])>(TaskCreationOptions.RunContinuationsAsynchronously);
            _webWaits[rid] = tcs;
            var header = new JObject
            {
                ["rid"] = rid, ["method"] = req.Method, ["path"] = req.Path, ["query"] = req.Query,
                ["type"] = req.Header("Content-Type") ?? "", ["page"] = req.Header("Referer") ?? "",
            }.ToString(Formatting.None);
            await MainThread.Run(() => _net.SendEnvelope(RelayProtocol.HostId, "webreq", header, req.Body));
            var done = await Task.WhenAny(tcs.Task, Task.Delay(40000));
            _webWaits.TryRemove(rid, out _);
            if (done != tcs.Task) return HttpResponse.Text("The host's game didn't answer.", 503);
            var (status, type, headers, body) = tcs.Task.Result;
            var res = new HttpResponse { Status = status, Type = type, Body = body };
            try { foreach (var p in JObject.Parse(headers).Properties()) if (p.Name == "Location") res.Headers[p.Name] = (string)p.Value; } catch (Exception) { }
            return res;
        }

        /// <summary>The host answers a guest's site request.</summary>
        async void AnswerGuest(byte from, string header, byte[] body)
        {
            JObject h;
            try { h = JObject.Parse(header); } catch (Exception) { return; }
            var req = new HttpRequest { Method = (string)h["method"] ?? "GET", Path = (string)h["path"] ?? "/", Query = (string)h["query"] ?? "", Body = body ?? Array.Empty<byte>() };
            if (!string.IsNullOrEmpty((string)h["type"])) req.Headers["Content-Type"] = (string)h["type"];
            if (!string.IsNullOrEmpty((string)h["page"])) req.Headers["X-Page"] = (string)h["page"];
            string who = _net.NameOf(from) ?? "someone";
            HttpResponse res;
            try { res = await Task.Run(() => _store.Handle(req, who, false, () => RoomNames())); }
            catch (Exception e) { res = HttpResponse.Text("Something went wrong: " + e.Message, 500); }
            var rh = new JObject();
            foreach (var kv in res.Headers) rh[kv.Key] = kv.Value;
            var reply = new JObject { ["rid"] = h["rid"], ["status"] = res.Status, ["type"] = res.Type, ["headers"] = rh.ToString(Formatting.None) }.ToString(Formatting.None);
            await MainThread.Run(() => _net.SendEnvelope(from, "webres", reply, res.Body));
        }

        /// <summary>Fetches an in-game page or API answer as this player (for the AI, which has no screen).</summary>
        public async Task<(int status, string type, byte[] body, string location)> Fetch(string method, string pathAndQuery, string contentType = null, byte[] body = null)
        {
            int q = pathAndQuery.IndexOf('?');
            var req = new HttpRequest { Method = method, Path = Uri.UnescapeDataString(q < 0 ? pathAndQuery : pathAndQuery.Substring(0, q)), Query = q < 0 ? "" : pathAndQuery.Substring(q + 1), Body = body ?? Array.Empty<byte>() };
            if (contentType != null) req.Headers["Content-Type"] = contentType;
            var res = await SiteRequest(req);
            res.Headers.TryGetValue("Location", out var loc);
            return (res.Status, res.Type, res.Body, loc);
        }

        // ================================================================== envelopes from the room

        void OnEnvelope(byte from, string kind, string header, byte[] data)
        {
            string who = _net.NameOf(from) ?? (from == _net.MyId ? Me : "someone");
            JObject h = null;
            try { h = string.IsNullOrEmpty(header) || header[0] != '{' ? null : JObject.Parse(header); } catch (Exception) { }
            switch (kind)
            {
                case "webreq": if (_net.IsHost) AnswerGuest(from, header, data); break;
                case "webres":
                    if (h != null && _webWaits.TryRemove((string)h["rid"] ?? "", out var w))
                        w.TrySetResult(((int?)h["status"] ?? 500, (string)h["type"] ?? "text/plain", (string)h["headers"] ?? "{}", data));
                    break;
                case "msg": if (!_net.IsMuted(from)) ReceiveMessage(who, h, data); break;      // (someone the host has muted: their messages and calls don't arrive)
                case "react": ReceiveReaction(who, h); break;
                case "read": ReceiveRead(who, h); break;
                case "typing": _typing[who + "|" + (string)h?["thread"]] = Time.unscaledTime; Changed(); break;
                case "call": if (!_net.IsMuted(from) || (string)h?["what"] != "ring") ReceiveCall(from, who, h); break;
                case "vframe": if (Call.with == who && data != null) { _remoteFrame = data; _remoteFrameAt = Time.unscaledTime; } break;
                case "print": PrintArrived(from, who, h, data); break;
                case "frame": PhotoFrame.Arrived(from, who, h, data); break;
                case "snapreq": StartCoroutine(SnapRequested(from, who, h)); break;
                case "lookreq": StartCoroutine(LookRequested(from, h)); break;
                case "lookpic": _lookWait?.TrySetResult(data); break;
                case "tvweb": if (_net.IsHost) _net.SetTvWeb(header); break;
                case "appnote": case "appschanged": AppEnvelope(kind, h); break;
                case "kick": break;
            }
        }

        // ================================================================== messages

        readonly Dictionary<string, float> _typing = new Dictionary<string, float>();

        /// <summary>The thread id as seen by the other side ("group:..." stays; a person's thread is named after me).</summary>
        string IdFor(PhoneData.Thread t) => t.IsGroup ? t.id : Me;

        IEnumerable<string> Recipients(PhoneData.Thread t) => t.IsGroup ? t.members.Where(m => m != Me) : new[] { t.id };

        public PhoneData.Message SendText(string threadId, string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return null;
            if (text.Length > 4000) text = text.Substring(0, 4000);
            var t = ThreadFor(threadId);
            var m = new PhoneData.Message { from = Me, kind = "text", text = text, time = PhoneData.Now, read = true };
            Data.Add(t, m);
            Broadcast(t, m, null);
            Changed();
            return m;
        }

        /// <summary>Sends a photo, video or voice note from the gallery into a chat.</summary>
        public PhoneData.Message SendMedia(string threadId, string file, string caption = "")
        {
            var path = Data.MediaPath(file);
            if (path == null) return null;
            var item = Data.S.gallery.FirstOrDefault(g => g.file == file);
            string kind = item?.kind ?? KindOf(file);
            var t = ThreadFor(threadId);
            var m = new PhoneData.Message { from = Me, kind = kind, text = caption ?? "", media = file, seconds = item?.seconds ?? 0, time = PhoneData.Now, read = true };
            Data.Add(t, m);
            Broadcast(t, m, File.ReadAllBytes(path));
            Changed();
            return m;
        }

        static string KindOf(string file)
        {
            var e = Path.GetExtension(file).ToLowerInvariant();
            return e == ".mp4" || e == ".webm" ? "video" : e == ".wav" || e == ".ogg" || e == ".mp3" ? "voice" : "photo";
        }

        PhoneData.Thread ThreadFor(string threadId)
        {
            var t = Data.Find(threadId);
            if (t != null) return t;
            return threadId.StartsWith("group:") ? Data.Group(threadId, "Group", new[] { Me }) : Data.ThreadWith(threadId);
        }

        void Broadcast(PhoneData.Thread t, PhoneData.Message m, byte[] media)
        {
            if (_net == null || !_net.InRoom) return;
            foreach (var r in Recipients(t))
            {
                byte id = _net.IdOf(r);
                if (id == 0xFE) continue;      // not in the room now (they'll see only what's sent while they're here)
                var header = new JObject
                {
                    ["thread"] = IdFor(t), ["title"] = t.title, ["members"] = new JArray(t.members),
                    ["id"] = m.id, ["kind"] = m.kind, ["text"] = m.text, ["time"] = m.time, ["seconds"] = m.seconds,
                    ["ext"] = string.IsNullOrEmpty(m.media) ? "" : Path.GetExtension(m.media),
                }.ToString(Formatting.None);
                _net.SendEnvelope(id, "msg", header, media);
            }
        }

        void ReceiveMessage(string who, JObject h, byte[] media)
        {
            if (h == null) return;
            string threadId = (string)h["thread"] ?? who;
            PhoneData.Thread t = threadId.StartsWith("group:")
                ? Data.Group(threadId, (string)h["title"], ((JArray)h["members"])?.Select(x => (string)x))
                : Data.ThreadWith(who);
            var m = new PhoneData.Message
            {
                id = (string)h["id"] ?? Guid.NewGuid().ToString("N"), from = who, kind = (string)h["kind"] ?? "text",
                text = (string)h["text"] ?? "", time = (double?)h["time"] ?? PhoneData.Now, seconds = (float?)h["seconds"] ?? 0,
            };
            if (media != null && media.Length > 0)
            {
                string ext = (string)h["ext"];
                if (string.IsNullOrEmpty(ext) || ext.Length > 6) ext = m.kind == "voice" ? ".wav" : m.kind == "video" ? ".mp4" : ".jpg";
                m.media = Data.StoreMedia(media, ext, m.kind, who, m.seconds);
            }
            if (Data.Add(t, m) == null) return;
            _typing.Remove(who + "|" + threadId);
            string preview = m.kind == "text" ? m.text : m.kind == "photo" ? "📷 Photo" + (m.text.Length > 0 ? ": " + m.text : "") : m.kind == "video" ? "🎬 Video" : "🎤 Voice note";
            Note("message", t.IsGroup ? $"{who} in {t.title}" : who, m.kind == "text" ? m.text : m.kind == "photo" ? "Sent a photo" + (m.text.Length > 0 ? ": " + m.text : "") : m.kind == "video" ? "Sent a video" : "Sent a voice note", t.id,
                m.kind == "photo" ? "photo" : m.kind == "video" ? "video" : m.kind == "voice" ? "voice" : "message");
            PhoneDevice.Buzz();
            Notice?.Invoke(t.IsGroup ? $"{who} texted the group \"{t.title}\": {Describe(m)}" : $"{who} texted you: {Describe(m)}");
            MessageArrived?.Invoke(t, m);
        }

        static string Describe(PhoneData.Message m) => m.kind == "text" ? "\"" + m.text + "\"" : m.kind == "photo" ? "a photo" + (m.text.Length > 0 ? " (\"" + m.text + "\")" : "") : m.kind == "video" ? "a video" : "a voice note";

        public void React(string messageId, string emoji)
        {
            var m = Data.FindMessage(messageId, out var t);
            if (m == null) return;
            if (m.reactions.TryGetValue(Me, out var had) && had == emoji) m.reactions.Remove(Me); else m.reactions[Me] = emoji;
            Data.Dirty();
            foreach (var r in Recipients(t))
            {
                byte id = _net?.IdOf(r) ?? 0xFE;
                if (id != 0xFE) _net.SendEnvelope(id, "react", new JObject { ["id"] = messageId, ["emoji"] = m.reactions.TryGetValue(Me, out var e) ? e : "" }.ToString(Formatting.None));
            }
            Changed();
        }

        void ReceiveReaction(string who, JObject h)
        {
            var m = Data.FindMessage((string)h?["id"] ?? "", out _);
            if (m == null) return;
            string e = (string)h["emoji"] ?? "";
            if (e.Length == 0) m.reactions.Remove(who); else m.reactions[who] = e;
            Data.Dirty();
            Changed();
            if (e.Length > 0 && m.from == Me)
            {
                var rt = Data.S.threads.FirstOrDefault(x => x.messages.Contains(m));
                ToastFor("message", who, "Reacted to " + Describe(m), rt?.id, "heart");
            }
            if (e.Length > 0 && m.from == Me) Notice?.Invoke($"{who} reacted {e} to your message {Describe(m)}");
        }

        public void MarkRead(string threadId)
        {
            var t = Data.Find(threadId);
            if (t == null) return;
            bool any = false;
            foreach (var m in t.messages) if (!m.read && m.from != Me) { m.read = true; any = true; }
            if (!any) return;
            Data.Dirty();
            if (!t.IsGroup && _net != null && _net.InRoom)
            {
                byte id = _net.IdOf(t.id);
                if (id != 0xFE) _net.SendEnvelope(id, "read", new JObject { ["thread"] = Me, ["time"] = PhoneData.Now }.ToString(Formatting.None));
            }
            Changed();
        }

        readonly Dictionary<string, double> _seenBy = new Dictionary<string, double>();
        void ReceiveRead(string who, JObject h) { _seenBy[who] = (double?)h?["time"] ?? PhoneData.Now; Changed(); }

        public void Typing(string threadId)
        {
            var t = Data.Find(threadId);
            if (t == null || _net == null || !_net.InRoom) return;
            foreach (var r in Recipients(t))
            {
                byte id = _net.IdOf(r);
                if (id != 0xFE) _net.SendEnvelope(id, "typing", new JObject { ["thread"] = IdFor(t) }.ToString(Formatting.None));
            }
        }

        public PhoneData.Thread NewGroup(string title, IEnumerable<string> members)
        {
            var all = new List<string> { Me };
            all.AddRange(members.Where(x => !string.IsNullOrWhiteSpace(x) && x != Me));
            var t = Data.Group("group:" + Guid.NewGuid().ToString("N").Substring(0, 10), string.IsNullOrWhiteSpace(title) ? string.Join(", ", all) : title.Trim(), all);
            var m = new PhoneData.Message { from = Me, kind = "system", text = $"{Me} made the group", time = PhoneData.Now, read = true };
            Data.Add(t, m);
            Broadcast(t, m, null);
            Changed();
            return t;
        }

        // ================================================================== calls

        public class CallState
        {
            public string with;            // the other person (null: no call)
            public string state = "idle";  // idle, ringing-out, ringing-in, talking
            public bool video, muted, theirVideo;
            public bool drawThem;          // their game can't draw (an AI's): this game draws their side of the video
            public bool rear, theirRear;   // the camera flipped round to show what's in front (mine, theirs)
            public float since;
        }
        public CallState Call { get; } = new CallState();
        byte[] _remoteFrame;
        float _remoteFrameAt, _frameClock;
        public byte[] RemoteFrame => Time.unscaledTime - _remoteFrameAt < 2f ? _remoteFrame : null;

        /// <summary>The voice of the person I'm talking to on the phone is heard in my ear, not from where they stand.</summary>
        public bool InCallWith(string name) => Call.state == "talking" && Call.with == name;
        public bool InCall => Call.state == "talking";

        public string StartCall(string person, bool video)
        {
            if (Call.state != "idle") return "you're already on a call";
            if (_net == null || !_net.InRoom || _net.IdOf(person) == 0xFE) return $"{person} isn't here to call";
            Call.with = person; Call.state = "ringing-out"; Call.video = video; Call.since = Time.unscaledTime;
            SendCall("ring", video);
            PhoneDevice.Tone("dialling");
            Changed();
            return "ringing " + person;
        }

        public void AnswerCall()
        {
            if (Call.state != "ringing-in") return;
            Call.state = "talking"; Call.since = Time.unscaledTime;
            if (CantDraw) Call.video = Call.theirVideo;      // an AI answers a video call on video (drawn by the caller's game)
            SendCall("accept", Call.video);
            PhoneDevice.Tone(null);
            LogCall("in");
            Changed();
        }

        public void DeclineCall() { if (Call.state == "ringing-in") { SendCall("decline", false); LogCall("missed"); Reset(); } }

        public void HangUp() => EndCall(null, true);

        void EndCall(string why, bool tell)
        {
            if (Call.state == "idle") return;
            if (tell) SendCall("end", false);
            if (Call.state == "talking") LogCall("ended");
            Reset();
            if (why != null) Note("call", "Call ended", why);
        }

        void Reset()
        {
            Call.with = null; Call.state = "idle"; Call.video = Call.theirVideo = Call.muted = Call.drawThem = Call.rear = Call.theirRear = false;
            _remoteFrame = null;
            StopDrawingThem();
            PhoneDevice.Tone(null);
            PhoneCamera.Use(PhoneCamera.Mode.Off, "call");
            Changed();
        }

        public void SetCallVideo(bool on)
        {
            if (Call.state != "talking") return;
            Call.video = on;
            SendCall("video", on);
            Changed();
        }

        public void MuteCall(bool on) { Call.muted = on; Changed(); }

        /// <summary>Turns the camera round on a video call: the back camera shows what's in front of me, the front one my face.</summary>
        public void FlipCallCamera(bool rear)
        {
            if (Call.state != "talking") return;
            Call.rear = rear;
            SendCall("flip", rear);
            Changed();
        }

        void SendCall(string what, bool video)
        {
            byte id = _net.IdOf(Call.with ?? "");
            if (id != 0xFE) _net.SendEnvelope(id, "call", new JObject { ["what"] = what, ["video"] = video, ["draw"] = CantDraw }.ToString(Formatting.None));
        }

        void ReceiveCall(byte from, string who, JObject h)
        {
            string what = (string)h?["what"] ?? "";
            bool video = (bool?)h?["video"] ?? false;
            bool draw = (bool?)h?["draw"] ?? false;
            switch (what)
            {
                case "ring":
                    if (Call.state != "idle" || Data.S.settings.doNotDisturb)
                    {
                        _net.SendEnvelope(from, "call", new JObject { ["what"] = Call.state != "idle" ? "busy" : "decline" }.ToString(Formatting.None));
                        Note("call", "Missed call", who);
                        LogCallWith(who, "missed");
                        return;
                    }
                    Call.with = who; Call.state = "ringing-in"; Call.video = false; Call.theirVideo = video; Call.since = Time.unscaledTime;
                    Call.drawThem = draw; _drawFrom = from;
                    PhoneDevice.Tone("ring");
                    PhoneDevice.Buzz();
                    if (PhoneDevice.Local == null || !PhoneDevice.Local.Up)
                        Together.UI.Toasts.Show(new Together.UI.Toasts.Toast
                        {
                            icon = video ? "video" : "call", title = who, body = video ? "is video calling you" : "is calling you", group = "ringing", phone = true,
                            stay = () => Call.state == "ringing-in" && Call.with == who && (PhoneDevice.Local == null || !PhoneDevice.Local.Up),
                        });
                    Notice?.Invoke($"{who} is calling you{(video ? " (video)" : "")}. Answer with phone_answer, or decline.");
                    Changed();
                    break;
                case "accept":
                    if (Call.with == who && Call.state == "ringing-out") { Call.drawThem = draw; _drawFrom = from; Call.state = "talking"; Call.since = Time.unscaledTime; Call.theirVideo = video; PhoneDevice.Tone(null); LogCall("out"); Changed(); Notice?.Invoke($"{who} picked up your call. You're talking now (say things aloud)."); }
                    break;
                case "decline": if (Call.with == who) { Note("call", who, "declined the call"); Notice?.Invoke($"{who} didn't take your call."); Reset(); } break;
                case "busy": if (Call.with == who) { Note("call", who, "is on another call"); Reset(); } break;
                case "end": if (Call.with == who) { if (Call.state == "ringing-in") { Note("call", "Missed call", who); LogCall("missed"); } else LogCall("ended"); Notice?.Invoke($"{who} hung up."); Reset(); } break;
                case "flip": if (Call.with == who) { Call.theirRear = video; Changed(); } break;
                case "video": if (Call.with == who) { Call.theirVideo = video; Call.drawThem = draw; _drawFrom = from; Changed(); } break;
            }
        }

        void LogCall(string how) => LogCallWith(Call.with, how);
        void LogCallWith(string who, string how)
        {
            Data.S.callLog.Add($"{PhoneData.Now:0}|{who}|{how}|{(Call.state == "talking" ? Time.unscaledTime - Call.since : 0):0}");
            if (Data.S.callLog.Count > 200) Data.S.callLog.RemoveAt(0);
            Data.Dirty();
        }

        void CallUpdate()
        {
            if (Call.state == "ringing-out" && Time.unscaledTime - Call.since > 35f) { Note("call", Call.with, "didn't answer"); Notice?.Invoke($"{Call.with} didn't answer."); SendCall("end", false); Reset(); }
            if (Call.state == "ringing-in" && Time.unscaledTime - Call.since > 35f) { Note("call", "Missed call", Call.with); LogCall("missed"); Reset(); }
            // my side of a video call: small pictures from the front camera, about eight a second
            if (Call.state == "talking" && Call.theirVideo && Call.drawThem && !CantDraw) DrawThem();
            else StopDrawingThem();
            if (Call.state == "talking" && Call.video && !CantDraw)
            {
                PhoneCamera.Use(Call.rear ? PhoneCamera.Mode.Rear : PhoneCamera.Mode.Selfie, "call");
                _frameClock += Time.unscaledDeltaTime;
                if (_frameClock >= 0.125f && _net.PhoneBacklog < 4)
                {
                    _frameClock = 0;
                    var jpg = PhoneCamera.Frame(256, 192, 55);
                    byte id = _net.IdOf(Call.with);
                    if (jpg != null && id != 0xFE) _net.SendEnvelope(id, "vframe", "", jpg, true);
                }
            }
            else if (Call.state != "talking") PhoneCamera.Use(PhoneCamera.Mode.Off, "call");
        }

        // ------------------------------------------------------------------ the AI's side of a video call, drawn here

        byte _drawFrom = 0xFE;
        Together.Avatars.AvatarBody _posed;
        float _drawClock;
        bool _toldDrawing;

        /// <summary>This game can't make pictures for a video call (an AI's game; -tg-cantdraw stands in for one in tests).</summary>
        public static bool CantDraw => NetGame.Headless || _cantDrawArg;
        static readonly bool _cantDrawArg = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-cantdraw") >= 0;

        /// <summary>Where a phone held up for a selfie is, and how it faces: at arm's length, a little above and to one
        /// side, looking back at the face.</summary>
        static void SelfieAt(Together.Avatars.AvatarBody body, Transform root, out Vector3 pos, out Quaternion rot)
        {
            Vector3 eyes = body != null ? body.EyesWorld : root.position + Vector3.up * 1.45f;
            var fwd = root.forward; fwd.y = 0; fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
            pos = eyes + fwd * 0.55f + Vector3.up * 0.08f + Vector3.Cross(Vector3.up, fwd) * 0.12f;
            rot = Quaternion.LookRotation(eyes - pos + Vector3.down * 0.03f, Vector3.up);
        }

        // ------------------------------------------------------------------ what the AI sees, drawn for her

        TaskCompletionSource<byte[]> _lookWait;

        /// <summary>The AI's game (which draws nothing) asks the host's game for a picture of what's in front of her eyes
        /// (turned toward a point, if given). Null if nobody can draw it in time.</summary>
        public async Task<byte[]> LookThroughMyEyes(Vector3? at)
        {
            if (_net == null || !_net.InRoom || _net.IsHost) return null;
            var tcs = new TaskCompletionSource<byte[]>();
            _lookWait = tcs;
            var h = new JObject();
            if (at.HasValue) { h["x"] = at.Value.x; h["y"] = at.Value.y; h["z"] = at.Value.z; }
            _net.SendEnvelope(RelayProtocol.HostId, "lookreq", h.ToString(Formatting.None));
            var done = await Task.WhenAny(tcs.Task, Task.Delay(8000));
            if (_lookWait == tcs) _lookWait = null;
            return done == tcs.Task && tcs.Task.Result != null && tcs.Task.Result.Length > 0 ? tcs.Task.Result : null;
        }

        System.Collections.IEnumerator LookRequested(byte from, JObject h)
        {
            if (NetGame.Headless || h == null) yield break;
            var root = _net.TransformOfPlayer(from);
            var body = _net.BodyOfPlayer(from);
            if (root == null) yield break;
            yield return new WaitForEndOfFrame();
            Vector3 eyes = body != null ? body.EyesWorld : root.position + Vector3.up * 1.5f;
            var fwd = root.forward; fwd.y = 0; fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
            Vector3 dir = h["x"] != null ? new Vector3((float)h["x"], (float)h["y"], (float)h["z"]) - eyes : fwd + Vector3.down * 0.18f;
            if (dir.sqrMagnitude < 0.01f) dir = fwd;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            var hidden = HideBody(root);
            byte[] jpg = null;
            try { jpg = PhoneCamera.FrameAt(eyes, rot, 1024, 768, 82); }
            catch (Exception e) { Debug.LogWarning("[Phone] couldn't draw what they see: " + e.Message); }
            finally { ShowBody(hidden); }
            _net.SendEnvelope(from, "lookpic", "{}", jpg ?? new byte[0]);
            Debug.Log($"[Phone] drew what {_net.NameOf(from)} sees ({(jpg != null ? jpg.Length / 1024 : 0)} KB)");
        }

        /// <summary>Hides everything drawn of a person (for a picture taken from their own eyes); ShowBody puts it back.</summary>
        static List<Renderer> HideBody(Transform root)
        {
            var list = new List<Renderer>();
            if (root == null) return list;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; list.Add(r); }
            return list;
        }

        static void ShowBody(List<Renderer> hidden)
        {
            if (hidden == null) return;
            foreach (var r in hidden) if (r != null) r.enabled = true;
        }

        /// <summary>She holds the phone up and looks into it.</summary>
        static void PoseForPhone(Together.Avatars.AvatarBody body, Vector3 pos)
        {
            if (body == null) return;
            body.photoFocus = pos;
            body.photoHand = pos - (pos - body.EyesWorld).normalized * 0.04f + Vector3.down * 0.03f;
        }

        /// <summary>Their game draws nothing, so this one films them: she holds her phone up to her face for the whole
        /// call, and about eight small pictures a second come in as if her phone had sent them.</summary>
        void DrawThem()
        {
            var root = _net.TransformOfPlayer(_drawFrom);
            if (root == null) return;
            var body = _net.BodyOfPlayer(_drawFrom);
            if (_posed != body) StopDrawingThem();
            _posed = body;
            Vector3 pos; Quaternion rot;
            if (Call.theirRear)
            {
                // her phone turned round: held out at chest height, its back camera on what's in front of her
                Vector3 eyes = body != null ? body.EyesWorld : root.position + Vector3.up * 1.45f;
                var fwd = root.forward; fwd.y = 0; fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
                pos = eyes + fwd * 0.42f + Vector3.down * 0.22f + Vector3.Cross(Vector3.up, fwd) * 0.08f;
                rot = Quaternion.LookRotation(fwd + Vector3.down * 0.12f, Vector3.up);
                if (body != null)
                {
                    body.photoHand = pos + Vector3.down * 0.03f;
                    body.photoFocus = pos + fwd * 2.5f + Vector3.down * 0.3f;      // looking past the phone at what it shows
                }
            }
            else
            {
                SelfieAt(body, root, out pos, out rot);
                PoseForPhone(body, pos);
            }
            if (!_toldDrawing) { _toldDrawing = true; Debug.Log($"[Phone] filming {Call.with}'s side of the video call here (their game can't draw)"); }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;     // (a test copy with no graphics)
            _drawClock += Time.unscaledDeltaTime;
            if (_drawClock < 0.125f) return;
            _drawClock = 0;
            var label = root.Find("Name");
            var tag = label != null ? label.GetComponent<Renderer>() : null;
            bool tagWas = tag != null && tag.enabled;
            if (tag != null) tag.enabled = false;
            try { _remoteFrame = PhoneCamera.FrameAt(pos, rot, 256, 192, 60); }
            finally { if (tag != null) tag.enabled = tagWas; }
            if (_remoteFrame != null) _remoteFrameAt = Time.unscaledTime;
        }

        void StopDrawingThem()
        {
            if (_posed != null) { _posed.photoFocus = null; _posed.photoHand = null; }
            _posed = null;
            _toldDrawing = false;
        }

        // ================================================================== photos, videos, voice notes

        public string TakePhoto(bool selfie)
        {
            var jpg = PhoneCamera.Photo(selfie);
            if (jpg == null) return null;
            PhoneDevice.Tone("shutter");
            var f = Data.StoreMedia(jpg, ".jpg", "photo", Me);
            Changed();
            return f;
        }

        public void StartVideo(bool selfie) => PhoneCamera.StartRecording(selfie);

        /// <summary>Stops filming; the video lands in the gallery a moment later, when its sound has been put with it.</summary>
        public async Task<string> StopVideo()
        {
            var (bytes, seconds) = await PhoneCamera.StopRecording();
            if (bytes == null) return null;
            return await MainThread.Run(() =>
            {
                var f = Data.StoreMedia(bytes, ".webm", "video", Me, seconds);
                Changed();
                return f;
            });
        }

        public void StartVoiceNote() => VoiceNotes.Start();

        public string StopVoiceNote()
        {
            var (wav, seconds) = VoiceNotes.Stop();
            if (wav == null) return null;
            var f = Data.StoreMedia(wav, ".wav", "voice", Me, seconds);
            Changed();
            return f;
        }

        /// <summary>Stores a voice note made elsewhere (the AI's spoken words) and returns its file.</summary>
        public string StoreVoice(byte[] wav, float seconds)
        {
            var f = Data.StoreMedia(wav, ".wav", "voice", Me, seconds);
            Changed();
            return f;
        }

        // ================================================================== photos taken for someone who can't (an AI's game has no graphics)

        /// <summary>The AI's photos: asks a game that can draw (the person it's for, or the host) to take the picture of
        /// her (a selfie) or of what she sees, and deliver it as a message from her, or post it on a site as her.</summary>
        public string SnapFor(string person, string kind, string caption, string site = null)
        {
            if (_net == null || !_net.InRoom) return "you aren't in a room";
            byte to = site != null ? RelayProtocol.HostId : _net.IdOf(person ?? "");
            if (to == 0xFE) return $"{person} isn't here";
            var header = new JObject { ["kind"] = kind == "view" ? "view" : "selfie", ["caption"] = caption ?? "", ["site"] = site, ["thread"] = Me }.ToString(Formatting.None);
            _net.SendEnvelope(to, "snapreq", header);
            if (site == null)
            {
                var t = Data.ThreadWith(person);
                Data.Add(t, new PhoneData.Message { from = Me, kind = "text", text = $"[{(kind == "view" ? "a photo of what you see" : "a selfie")}]" + (string.IsNullOrEmpty(caption) ? "" : " " + caption), time = PhoneData.Now, read = true });
            }
            return site != null ? "posted" : "sent";
        }

        System.Collections.IEnumerator SnapRequested(byte from, string who, JObject h)
        {
            if (h == null || NetGame.Headless) yield break;
            var body = _net.BodyOfPlayer(from);
            var root = _net.TransformOfPlayer(from);
            if (root == null) yield break;
            bool selfie = (string)h["kind"] != "view";
            Vector3 pos = default; Quaternion rot = default;
            void Frame()
            {
                if (selfie) { SelfieAt(body, root, out pos, out rot); return; }
                Vector3 eyes = body != null ? body.EyesWorld : root.position + Vector3.up * 1.45f;
                var fwd = root.forward; fwd.y = 0; fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
                pos = eyes + fwd * 0.08f; rot = Quaternion.LookRotation(fwd, Vector3.up);
            }
            Frame();
            // a selfie: she poses first (looks into the lens, holds the phone up, smiles), and her name tag isn't in it
            Renderer tag = null;
            if (selfie)
            {
                var label = root.Find("Name");
                tag = label != null ? label.GetComponent<Renderer>() : null;
                PoseForPhone(body, pos);
                if (body != null) body.SetFace("happy", 2f);
                for (float waited = 0; waited < 0.8f && root != null; waited += Time.deltaTime)
                {
                    Frame();
                    PoseForPhone(body, pos);
                    yield return null;
                }
                if (root == null) yield break;
                Frame();
                yield return new WaitForEndOfFrame();      // the head and arm as they were just drawn (turned after the animation)
            }
            bool tagWas = tag != null && tag.enabled;
            if (tag != null) tag.enabled = false;
            // a photo of what she sees is taken from her eyes: her own head, hair and arms mustn't be in the way
            var hidden = selfie ? null : HideBody(root);
            byte[] jpg;
            try { jpg = PhoneCamera.PhotoAt(pos, rot, selfie); }
            finally
            {
                ShowBody(hidden);
                if (tag != null) tag.enabled = tagWas;
                if (body != null) { body.photoFocus = null; body.photoHand = null; }
            }
            string caption = (string)h["caption"] ?? "";
            string site = (string)h["site"];
            if (!string.IsNullOrEmpty(site))
            {
                if (_net.IsHost) PostPhotoAs(who, site, caption, jpg);
                yield break;
            }
            // delivered here as a message from her
            var t = Data.ThreadWith(who);
            var m = new PhoneData.Message { from = who, kind = "photo", text = caption, time = PhoneData.Now, media = Data.StoreMedia(jpg, ".jpg", "photo", who) };
            Data.Add(t, m);
            Note("message", who, "📷 Photo" + (caption.Length > 0 ? ": " + caption : ""), t.id);
            PhoneDevice.Buzz();
            MessageArrived?.Invoke(t, m);
            Changed();
        }

        /// <summary>The host posts a photo on a site in someone's name (the AI's posts on the photo feed).</summary>
        async void PostPhotoAs(string who, string site, string caption, byte[] jpg)
        {
            var up = new HttpRequest { Method = "POST", Path = $"/{site}/api/upload", Body = jpg };
            up.Headers["Content-Type"] = "image/jpeg";
            var r = await _store.Handle(up, who, false, () => RoomNames());
            string url;
            try { url = (string)JObject.Parse(Encoding.UTF8.GetString(r.Body))["url"]; } catch (Exception) { return; }
            var add = new HttpRequest { Method = "POST", Path = $"/{site}/api/list/posts", Body = Encoding.UTF8.GetBytes(new JObject { ["caption"] = caption, ["media"] = url, ["video"] = false }.ToString(Formatting.None)) };
            add.Headers["Content-Type"] = "application/json";
            await _store.Handle(add, who, false, () => RoomNames());
        }

        // ================================================================== the TV: casting, slideshows, live camera, web pages

        public string Cast(string file)
        {
            var p = Data.MediaPath(file);
            if (p == null || _net == null) return "that isn't on your phone";
            if (KindOf(file) == "photo") return Slideshow(new[] { file }, 3600);
            _net.PlayOnTv(p);
            return "playing on the TV";
        }

        /// <summary>Photos (and video clips) shown on the TV one after another, round and round, for everyone.</summary>
        public string Slideshow(IEnumerable<string> files, float secondsEach)
        {
            var paths = files.Select(f => Data.MediaPath(f)).Where(p => p != null && KindOf(p) == "photo").ToList();
            if (paths.Count == 0) return "pick some photos first";
            if (!Together.Media.Ffmpeg.Available) return "the TV's player (ffmpeg) isn't with the game";
            secondsEach = Mathf.Clamp(secondsEach, 1.5f, 3600f);
            string list = Path.Combine(Data.Folder, "slideshow.txt");
            string outFile = Path.Combine(Data.Folder, "slideshow.mp4");
            var sb = new StringBuilder();
            // round several times so it carries on looping for a good while (the TV plays a file once)
            int rounds = Mathf.Clamp(Mathf.CeilToInt(1800f / (secondsEach * paths.Count)), 1, 60);
            for (int r = 0; r < rounds; r++)
                foreach (var p in paths) sb.Append("file '").Append(p.Replace("\\", "/").Replace("'", "")).Append("'\nduration ").Append(secondsEach.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("file '").Append(paths[paths.Count - 1].Replace("\\", "/")).Append("'\n");
            File.WriteAllText(list, sb.ToString());
            var net = _net;
            Task.Run(() =>
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = Together.Media.Ffmpeg.Path,
                    Arguments = $"-hide_banner -loglevel error -y -f concat -safe 0 -i \"{list}\" -vf \"scale=1280:720:force_original_aspect_ratio=decrease,pad=1280:720:(ow-iw)/2:(oh-ih)/2:color=black,format=yuv420p\" -r 15 -c:v libx264 -preset veryfast -tune stillimage \"{outFile}\"",
                    UseShellExecute = false, CreateNoWindow = true,
                };
                using (var proc = System.Diagnostics.Process.Start(psi)) proc.WaitForExit(120000);
                if (File.Exists(outFile)) MainThread.Run(() => net.PlayOnTv(outFile));
            });
            return $"making a slideshow of {paths.Count} photo{(paths.Count == 1 ? "" : "s")} for the TV";
        }

        public string LiveToTv(bool on)
        {
            if (_net == null) return "no TV";
            if (!on) { _net.StopTv(); PhoneCamera.Use(PhoneCamera.Mode.Off, "live"); return "stopped"; }
            bool drone = PhoneCamera.FromDrone;
            PhoneCamera.Use(drone ? PhoneCamera.Mode.Drone : PhoneCamera.Mode.Rear, "live");
            _net.PlayOnTv($"http://127.0.0.1:{OsPort}/live.mjpg?t={Token}", Me + (drone ? "'s drone, live" : "'s camera, live"));
            return drone ? "the drone's picture is live on the TV" : "your camera is live on the TV";
        }

        // ================================================================== printing a photo into a frame

        /// <summary>Prints a photo into a picture frame: on the wall you're looking at (or standing in front of you).</summary>
        public string Print(string file, string frame = "frame_wall_portrait")
        {
            var p = Data.MediaPath(file);
            if (p == null || KindOf(file) != "photo") return "that isn't a photo on your phone";
            var jpg = PhotoPrints.Prepare(File.ReadAllBytes(p));      // (the frame crops it to its own shape)
            if (jpg == null) return "that photo wouldn't open";
            string hash = PhotoPrints.Hash(jpg);
            PhotoPrints.Store(hash, jpg);
            if (!Where(out var pos, out var rot)) return "there's nowhere to put it here";
            var header = new JObject { ["hash"] = hash, ["frame"] = frame, ["pos"] = new JArray(pos.x, pos.y, pos.z), ["rot"] = new JArray(rot.x, rot.y, rot.z, rot.w) }.ToString(Formatting.None);
            if (_net == null || !_net.InRoom) { PlacePrint(hash, frame, pos, rot); return "printed"; }
            _net.SendEnvelope(NetGame.Everyone, "print", header, jpg);       // everyone keeps the photo; the host places the frame
            if (_net.IsHost) PlacePrint(hash, frame, pos, rot);
            return "printed: it's on the wall";
        }

        bool Where(out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = Quaternion.identity;
            var cam = Camera.main;
            if (cam == null) return false;
            // (what I am looking at, as far from ME as that: with the camera behind my head a plain ray from it met my own
            // back first, or fell short of the wall)
            var holder = Together.Media.Radio.LocalPlayer();
            RaycastHit hit; bool met = holder != null ? holder.LookingAt(out hit, 3.5f) : Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out hit, 3.5f, ~0, QueryTriggerInteraction.Ignore);
            if (met && Mathf.Abs(hit.normal.y) < 0.3f)
            {
                // flat against the wall, facing out of it (catalogue things face their own +z)
                rot = Quaternion.LookRotation(hit.normal, Vector3.up);
                // (frames stand on their bottom edge: lower it so its middle is where I'm looking)
                pos = hit.point + hit.normal * 0.02f - Vector3.up * 0.22f;
                return true;
            }
            // nothing to hang it on: stood upright on the floor in front of me
            var f = cam.transform.forward; f.y = 0; f = f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
            var at = (holder != null ? holder.HeadPoint : cam.transform.position) + f * 1.2f;
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var floor, 4f)) at = floor.point; else at.y = 0;
            pos = at;
            rot = Quaternion.LookRotation(-f, Vector3.up);
            return true;
        }

        void PrintArrived(byte from, string who, JObject h, byte[] jpg)
        {
            if (h == null) return;
            string hash = (string)h["hash"];
            PhotoPrints.Store(hash, jpg);
            if (!_net.IsHost) return;
            var pa = (JArray)h["pos"]; var ra = (JArray)h["rot"];
            if (pa == null || ra == null) return;
            PlacePrint(hash, (string)h["frame"] ?? "frame_wall_portrait", new Vector3((float)pa[0], (float)pa[1], (float)pa[2]), new Quaternion((float)ra[0], (float)ra[1], (float)ra[2], (float)ra[3]));
            if (from != _net.MyId) Together.UI.Toasts.Tell("photo", who, "printed a photo and hung it up", "print:" + who);
        }

        static void PlacePrint(string hash, string frame, Vector3 pos, Quaternion rot)
        {
            if (string.IsNullOrEmpty(frame) || frame.Contains("#") || Resources.Load<GameObject>("Catalogue/" + frame.Split('@')[0]) == null) frame = "frame_wall_portrait";
            Together.Build.HouseLayout.Do(new Together.Build.HouseLayout.State { key = Together.Build.HouseLayout.NewKey(), id = frame + "#photo=" + hash, present = true, pos = pos, rot = rot });
        }

        /// <summary>Someone has just come in: they need the printed photos that are hanging in the house.</summary>
        void OnJoined(byte id, string name)
        {
            if (_net == null || !_net.IsHost) return;
            foreach (var s in Together.Build.HouseLayout.All())
            {
                if (!s.present || s.id == null) continue;
                PhotoPrints.Split(s.id, out var hashes);
                if (hashes == null) continue;
                foreach (var hash in hashes.Split(','))
                {
                    var bytes = PhotoPrints.Bytes(hash);
                    if (bytes != null) _net.SendEnvelope(id, "print", new JObject { ["hash"] = hash }.ToString(Formatting.None), bytes, big: true);
                }
            }
        }

        // ================================================================== the phone's own screens (OS server)

        async Task<HttpResponse> OsRequest(HttpRequest req)
        {
            if (req.Path.StartsWith("/os/"))
            {
                string root = Path.Combine(Together.Platform.GameFolder, "Web", "PhoneOS");
                if (!Directory.Exists(root)) root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Web_src", "PhoneOS"));
                string rel = req.Path.Substring(4);
                if (rel.Length == 0) rel = "index.html";
                var full = Path.GetFullPath(Path.Combine(root, rel));
                if (!full.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar) || !File.Exists(full)) return HttpResponse.NotFound();
                var res = HttpResponse.Bytes(File.ReadAllBytes(full), HttpServer.MimeOf(full));
                res.Headers["Content-Security-Policy"] = $"default-src 'self' data: blob:; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: http://127.0.0.1:{SitesPort}; media-src 'self' data: blob:; connect-src 'self'; frame-src http://127.0.0.1:{SitesPort}; object-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
                res.Headers["X-DNS-Prefetch-Control"] = "off";
                res.Headers["X-Content-Type-Options"] = "nosniff";
                return res;
            }
            // where the in-game sites are on this computer (for the TV's frame page; the sites know it anyway)
            if (req.Path == "/sites-address") return HttpResponse.Text(SitesBase);
            // everything else needs the phone's key (the in-game sites are on another address and never see it)
            if (req.Param("t") != Token && req.Header("X-Phone") != Token) return HttpResponse.Forbidden();
            if (req.Path == "/live.mjpg") return PhoneCamera.MjpegResponse("live", 12);
            if (req.Path == "/preview.mjpg") return PhoneCamera.MjpegResponse("preview", 15);
            if (req.Path == "/remote.mjpg") return RemoteMjpeg();
            // one picture at a time, for a video call: a stream never let go of its connection when the call screen
            // was redrawn, and enough of them left the phone's own requests (hang up, messages) waiting behind them
            if (req.Path == "/remote.jpg") { var f = Call.state == "talking" ? _remoteFrame : null; return f != null ? HttpResponse.Bytes(f, "image/jpeg") : HttpResponse.Text("", 204); }
            if (req.Path == "/preview.jpg") { var f = PhoneCamera.Snapshot("preview"); return f != null ? HttpResponse.Bytes(f, "image/jpeg") : HttpResponse.Text("", 204); }
            if (req.Path.StartsWith("/media/"))
            {
                var p = Together.Media.Playable.For(Data.MediaPath(req.Path.Substring(7)));
                return p == null ? HttpResponse.NotFound() : HttpResponse.Bytes(File.ReadAllBytes(p), HttpServer.MimeOf(p));
            }
            if (req.Path.StartsWith("/bridge/")) return await PhoneBridge.Handle(this, req.Path.Substring(8), req);
            if (req.Path.StartsWith("/appicon/")) return await AppIcon(req.Path.Substring(9));
            if (req.Path.StartsWith("/thumb/"))
            {
                // a catalogue thing's picture, for the Home store (made readable on the main thread, then kept)
                string id = req.Path.Substring(7);
                if (id.EndsWith(".png")) id = id.Substring(0, id.Length - 4);
                if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-z0-9_]+$")) return HttpResponse.NotFound();
                // (trim: cut down to the thing in it, for a pet's face in the Pets app)
                bool trim = req.Param("trim") == "1";
                var png = await Together.Cooking.Thumbs.PngSoon(id, trim);
                if (png == null) return HttpResponse.NotFound();
                var res = HttpResponse.Bytes(png, "image/png");
                res.Headers["Cache-Control"] = "max-age=86400";
                return res;
            }
            return HttpResponse.NotFound();
        }

        HttpResponse RemoteMjpeg()
        {
            return new HttpResponse
            {
                Type = "multipart/x-mixed-replace; boundary=frame",
                Stream = s =>
                {
                    byte[] last = null;
                    var end = DateTime.UtcNow.AddMinutes(30);
                    while (DateTime.UtcNow < end && Call.state == "talking")
                    {
                        var f = _remoteFrame;
                        if (f != null && f != last)
                        {
                            last = f;
                            var head = Encoding.ASCII.GetBytes($"--frame\r\nContent-Type: image/jpeg\r\nContent-Length: {f.Length}\r\n\r\n");
                            s.Write(head, 0, head.Length); s.Write(f, 0, f.Length);
                            s.Write(new byte[] { 13, 10 }, 0, 2);
                            s.Flush();
                        }
                        Thread.Sleep(60);
                    }
                },
            };
        }

        public long Version => Interlocked.Read(ref _version);
        public Task WaitChange() => _changed.Task;

        public JArray TakeNotes()
        {
            lock (_notes) { var a = new JArray(_notes); _notes.Clear(); return a; }
        }

        public IEnumerable<string> TypingIn(string threadId)
        {
            var t = Data.Find(threadId);
            if (t == null) yield break;
            foreach (var kv in _typing.ToList())
            {
                if (Time.unscaledTime - kv.Value > 4f) continue;
                var parts = kv.Key.Split('|');
                if (parts.Length == 2 && (parts[1] == t.id || (!t.IsGroup && parts[0] == t.id && parts[1] == Me))) yield return parts[0];
            }
        }

        public double SeenBy(string person) => _seenBy.TryGetValue(person, out var t) ? t : 0;
    }
}
