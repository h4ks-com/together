using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEngine;
using VoltstroStudios.UnityWebBrowser.Core;
using VoltstroStudios.UnityWebBrowser.Core.Engines;
using VoltstroStudios.UnityWebBrowser.Communication;
using VoltstroStudios.UnityWebBrowser.Shared;
using VoltstroStudios.UnityWebBrowser.Shared.Events;
using Debug = UnityEngine.Debug;

namespace Together.Media
{
    /// <summary>
    /// YouTube on the TV. A small helper (Tools/ytcast, run with the bundled Node) makes the game show up in the YouTube
    /// app's Cast menu, like a smart TV; what the phone asks for arrives here. The video plays in YouTube's own embedded
    /// player, in a Chromium browser built into the game, drawn onto the TV's screen. The sound comes from that
    /// browser, so instead of true 3D it gets quieter the further you are from the TV.
    /// </summary>
    public class YouTubeTv : BaseUwbClientManager
    {
        public static YouTubeTv Instance { get; private set; }

        /// <summary>Commands from the phone: (event, video id, seconds, volume).</summary>
        public readonly ConcurrentQueue<JObject> PhoneCommands = new ConcurrentQueue<JObject>();
        public bool Ready { get; private set; }
        public bool Showing { get; private set; }
        public string VideoId { get; private set; }
        public float Position { get; private set; }
        public float Duration { get; private set; }
        public string PlayerState { get; private set; } = "idle";     // what the page says: playing, paused, ended, buffering
        public float BaseVolume = 0.6f;

        Process _helper;
        TcpListener _page;
        int _pagePort;
        string _pendingJs;
        float _clickAt = -1, _volumeAt;

        public static YouTubeTv Create(string tvName)
        {
            var go = new GameObject("YouTube TV");
            DontDestroyOnLoad(go);
            var yt = go.AddComponent<YouTubeTv>();      // Awake (and Start, from the base class) run after the fields below are set
            yt.StartHelper(tvName);
            return yt;
        }

        void Awake()
        {
            Instance = this;
            browserClient.engine = Resources.Load<Engine>("Cef Engine Configuration");
            // its own pair of ports, so two copies of the game on one computer don't collide
            var tcp = ScriptableObject.CreateInstance<TCPCommunicationLayer>();
            tcp.inPort = FreePort();
            tcp.outPort = FreePort();
            browserClient.communicationLayer = tcp;
            browserClient.cache = false;
            // each copy of the game gets its own browser folder (Chromium locks the one it uses)
            var cache = Path.Combine(Application.temporaryCachePath, "browser-" + Process.GetCurrentProcess().Id);
            Directory.CreateDirectory(cache);
            browserClient.CachePath = new FileInfo(cache);
            browserClient.backgroundColor = new Color32(0, 0, 0, 255);
            browserClient.jsMethodManager.jsMethodsEnable = true;
            browserClient.engineStartupTimeout = 30000;      // Chromium can take a while to start the first time
            StartPage();
            browserClient.initialUrl = $"http://127.0.0.1:{_pagePort}/tv.html";
        }

        protected override void OnStart()
        {
            browserClient.RegisterJsMethod<string, double, double>("ytState", (state, pos, dur) =>
            {
                PlayerState = state;
                Position = (float)pos;
                Duration = (float)dur;
            });
            browserClient.OnLoadFinish += url =>
            {
                Ready = true;
                Debug.Log("[YouTube] player page ready");
                if (_pendingJs != null) { browserClient.ExecuteJs(_pendingJs); _pendingJs = null; }
            };
        }

        protected override void OnDestroyed()
        {
            try { _helper?.StandardInput.Close(); } catch (Exception) { }
            Ffmpeg.Kill(_helper);
            try { _page?.Stop(); } catch (Exception) { }
        }

        public Texture2D Texture => browserClient.BrowserTexture;

        // ------------------------------------------------------------------ the page the browser shows

        const string Page = @"<!doctype html><html><head><meta charset='utf-8'><style>html,body{margin:0;background:#000;overflow:hidden;width:100%;height:100%}#p{position:absolute;inset:0;width:100%;height:100%}</style></head>
<body><div id='p'></div><script src='https://www.youtube.com/iframe_api'></script><script>
var player, ready=false, queued=null;
function onYouTubeIframeAPIReady(){ player = new YT.Player('p',{width:'100%',height:'100%',playerVars:{autoplay:1,controls:0,disablekb:1,fs:0,rel:0,modestbranding:1,playsinline:1,iv_load_policy:3},
  events:{onReady:function(){ready=true; if(queued){queued();queued=null;} report();},onStateChange:function(){report();}}}); }
function when(f){ if(ready) f(); else queued=f; }
function report(){ try{ var s=player.getPlayerState(); var names={'-1':'unstarted',0:'ended',1:'playing',2:'paused',3:'buffering',5:'cued'};
  uwb.ExecuteJsMethod('ytState', names[s]||'idle', (player.getCurrentTime()||0)+1e-6, (player.getDuration()||0)+1e-6);}catch(e){} }
setInterval(report, 500);
function tvLoad(id,at){ when(function(){ player.loadVideoById({videoId:id,startSeconds:at}); }); }
function tvPlay(){ when(function(){ player.playVideo(); }); }
function tvPause(){ when(function(){ player.pauseVideo(); }); }
function tvSeek(t){ when(function(){ player.seekTo(t,true); }); }
function tvStop(){ when(function(){ player.stopVideo(); }); }
function tvVolume(v){ when(function(){ player.unMute(); player.setVolume(v); }); }
</script></body></html>";

        /// <summary>Serves the player page from this computer (YouTube's embedded player needs a real web address).</summary>
        void StartPage()
        {
            _page = new TcpListener(IPAddress.Loopback, 0);
            _page.Start();
            _pagePort = ((IPEndPoint)_page.LocalEndpoint).Port;
            new Thread(() =>
            {
                while (true)
                {
                    TcpClient c;
                    try { c = _page.AcceptTcpClient(); } catch (Exception) { return; }
                    try
                    {
                        using (c)
                        using (var s = c.GetStream())
                        {
                            var buf = new byte[4096];
                            s.Read(buf, 0, buf.Length);
                            var body = Encoding.UTF8.GetBytes(Page);
                            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                            s.Write(head, 0, head.Length);
                            s.Write(body, 0, body.Length);
                        }
                    }
                    catch (Exception) { }
                }
            }) { IsBackground = true, Name = "youtube page" }.Start();
        }

        // ------------------------------------------------------------------ the YouTube app's cast helper

        void StartHelper(string tvName)
        {
            string node = Platform.FindTool(Path.Combine("Tools", "node"), "node");
            string script = Path.Combine(Platform.GameFolder, "Tools", "ytcast", "receiver.js");
            if (node == null || !File.Exists(script)) { Debug.Log("[YouTube] the cast helper isn't with the game; YouTube casting is off"); return; }
            int port = FreePort();
            try
            {
                var dataDir = Path.Combine(Application.persistentDataPath, "ytcast");
                Directory.CreateDirectory(dataDir);
                _helper = Process.Start(new ProcessStartInfo
                {
                    FileName = node, Arguments = $"\"{script}\" \"{tvName}\" {port}", WorkingDirectory = dataDir,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    UseShellExecute = false, CreateNoWindow = true,
                });
                _helper.OutputDataReceived += (s, e) =>
                {
                    if (string.IsNullOrEmpty(e.Data)) return;
                    try { PhoneCommands.Enqueue(JObject.Parse(e.Data)); } catch (Exception) { Debug.Log("[YouTube] " + e.Data); }
                };
                _helper.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Debug.Log("[YouTube] helper: " + e.Data); };
                _helper.BeginOutputReadLine();
                _helper.BeginErrorReadLine();
            }
            catch (Exception e) { Debug.LogWarning("[YouTube] couldn't start the cast helper: " + e.Message); }
        }

        static int FreePort()
        {
            var l = new TcpListener(IPAddress.Any, 0);
            l.Start();
            int p = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return p;
        }

        /// <summary>Tells the phone what the player is doing (so its progress bar and play button are right).</summary>
        public void ReportToPhone(string state)
        {
            if (_helper == null || _helper.HasExited) return;
            try
            {
                _helper.StandardInput.WriteLine(new JObject { ["state"] = state, ["pos"] = Position, ["dur"] = Duration }.ToString(Newtonsoft.Json.Formatting.None));
                _helper.StandardInput.Flush();
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ controlling the player

        void Js(string js)
        {
            if (Ready) browserClient.ExecuteJs(js);
            else _pendingJs = (_pendingJs ?? "") + js + ";";
        }

        public void Load(string videoId, float at)
        {
            VideoId = videoId;
            Showing = true;
            Js($"tvLoad('{Escape(videoId)}',{at.ToString(System.Globalization.CultureInfo.InvariantCulture)})");
            _clickAt = Time.unscaledTime + 2.5f;      // one click on the page: the go-ahead browsers want before playing sound
        }

        public void Play() => Js("tvPlay()");
        public void Pause() => Js("tvPause()");
        public void Seek(float t) => Js($"tvSeek({t.ToString(System.Globalization.CultureInfo.InvariantCulture)})");

        public void Stop()
        {
            Js("tvStop()");
            Showing = false;
            VideoId = null;
        }

        static string Escape(string s) => s.Replace("\\", "").Replace("'", "");

        // (not Update: the browser package uses Update itself to copy each new picture onto the screen)
        protected override void OnFixedUpdate()
        {
            if (_clickAt > 0 && Time.unscaledTime > _clickAt && Ready)
            {
                _clickAt = -1;
                var centre = new Vector2(960, 540);      // the middle of the page, in its pixels
                browserClient.SendMouseClick(centre, 1, MouseClickType.Left, MouseEventType.Down);
                browserClient.SendMouseClick(centre, 1, MouseClickType.Left, MouseEventType.Up);
                Js("tvPlay()");
            }
            // quieter the further the listener is from the TV (the browser's sound isn't placed in 3D)
            if (Showing && Time.unscaledTime > _volumeAt && Ready)
            {
                _volumeAt = Time.unscaledTime + 0.3f;
                var tv = TvScreen.Main;
                var ear = FindFirstObjectByType<AudioListener>();
                float d = tv != null && ear != null ? Vector3.Distance(tv.transform.position, ear.transform.position) : 3f;
                float fall = Mathf.Clamp01(1f - (d - 2f) / 14f);
                int v = Mathf.RoundToInt(100f * BaseVolume * fall * UI.Settings.Volume);
                Js($"tvVolume({v})");
            }
        }
    }
}
