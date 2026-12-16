using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Media;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.Net
{
    /// <summary>
    /// The TV, shared. Each player's game is a TV that phones and computers on that player's own network can cast to
    /// (DLNA). Whoever's game receives a cast becomes the source: it turns the cast into one live stream and sends it
    /// to everyone in the room through the relay (about 2.5 Mbit/s), and everyone, the source included, plays that
    /// same stream on the TV, so you all see and hear the same moment. A new cast from anyone takes over.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgTvBegin = 16, MsgTvChunk = 17, MsgTvEnd = 18, MsgTvVolume = 19;
        const byte TvChannel = 3;

        DlnaRenderer _dlna;
        // being the source
        Process _source;
        Thread _sourceReader;
        readonly ConcurrentQueue<byte[]> _sourceChunks = new ConcurrentQueue<byte[]>();
        int _streamId;                  // the stream the TV is showing (mine or someone else's)
        bool _iAmSource;
        string _castUrl, _castTitle;
        Ffmpeg.Info _castInfo;
        bool _probing, _playWhenReady;
        double _castFrom, _castStartedAt;
        bool _castPaused;
        float _beginAgain;
        float _tvVolume = 0.6f;

        public string TvStatus { get; private set; } = "";
        /// <summary>What the TV page of the menu last had typed or pasted into it.</summary>
        public string tvAddress = "";
        public bool TvPlaying => _iAmSource && _source != null && !_castPaused;

        /// <summary>Plays a video file from this computer, or a link straight to a video or stream, on the TV for
        /// everyone, exactly as if it had been cast.</summary>
        public void PlayOnTv(string what, string called = null)
        {
            what = (what ?? "").Trim().Replace("\"", "");      // no quotes: it goes on a command line
            if (what.Length == 0) { TvStatus = "Give the TV a file or a link first."; return; }
            if (!Ffmpeg.Available) { TvStatus = "The TV's player (ffmpeg) isn't with the game."; return; }
            bool link = what.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || what.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || what.StartsWith("rtmp", StringComparison.OrdinalIgnoreCase) || what.StartsWith("rtsp", StringComparison.OrdinalIgnoreCase);
            if (!link && !System.IO.File.Exists(what)) { TvStatus = "There's no file at that path."; return; }
            string title = called ?? (link ? what : System.IO.Path.GetFileNameWithoutExtension(what));
            if (title.Length > 60) title = title.Substring(0, 59) + "…";
            Debug.Log("[TV] asked to play " + (link ? "a link" : "a file"));
            TvCommand(new DlnaRenderer.Command { kind = "load", url = what, title = title, mime = link ? "link" : "file" });
            TvCommand(new DlnaRenderer.Command { kind = "play" });
            TvStatus = "Playing: " + title;
        }

        public void StopTv()
        {
            TvCommand(new DlnaRenderer.Command { kind = "stop" });
            TvStatus = "";
        }

        void TvStart()
        {
            if (!Ffmpeg.Available) { Debug.Log("[TV] no ffmpeg with the game: casting is off"); return; }
            try
            {
                _dlna = new DlnaRenderer(() => $"Together TV ({playerName})", SystemInfo.deviceUniqueIdentifier);
                _dlna.Start();
            }
            catch (Exception e) { Debug.LogWarning("[TV] couldn't start the cast receiver: " + e.Message); }
        }

        void TvStop()
        {
            StopSource();
            _dlna?.Dispose();
            _dlna = null;
        }

        void TvUpdate()
        {
            if (_dlna != null)
            {
                while (_dlna.Commands.TryDequeue(out var c)) TvCommand(c);
                _dlna.Position = CastPosition();
                _dlna.Duration = _castInfo?.seconds ?? 0;
            }
            // my stream: show it here and send it to the others
            var tv = TvScreen.Main;
            while (_sourceChunks.TryDequeue(out var chunk))
            {
                if (tv != null) tv.Feed(chunk, 0, chunk.Length);
                if (InRoom)
                {
                    _w.Reset();
                    _w.Put(MsgTvChunk);
                    _w.Put(_streamId);
                    _w.PutBytesWithLength(chunk);
                    _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered, TvChannel);
                }
            }
            if (_iAmSource && _source != null)
            {
                if (_source.HasExited)      // reached the end
                {
                    Debug.Log("[TV] cast finished");
                    StopSource();
                    EndStream(true);
                    if (_dlna != null) { _dlna.State = "STOPPED"; _dlna.Notify(); }
                }
                else if (InRoom && Time.unscaledTime > _beginAgain)      // anyone who arrived since sees it too
                {
                    _beginAgain = Time.unscaledTime + 5f;
                    SendBegin();
                }
            }
            if (tv != null) tv.Volume = _tvVolume;
        }

        double CastPosition()
        {
            if (!_iAmSource || _castPaused || _source == null) return _castFrom;
            return _castFrom + (Time.realtimeSinceStartupAsDouble - _castStartedAt);
        }

        void TvCommand(DlnaRenderer.Command c)
        {
            switch (c.kind)
            {
                case "load":
                    StopSource();
                    ChooseScreen();
                    _castUrl = c.url;
                    _castTitle = string.IsNullOrWhiteSpace(c.title) ? "Something cast to the TV" : c.title;
                    _castFrom = 0;
                    _castPaused = false;
                    _castInfo = null;
                    _probing = true;
                    _playWhenReady = false;
                    var url = c.url;
                    Task.Run(() => Ffmpeg.Probe(url)).ContinueWith(t =>
                    {
                        _castInfo = t.Result;
                        _probing = false;
                    });
                    TvStatus = "Casting: " + _castTitle;
                    Debug.Log($"[TV] cast received: {_castTitle} ({c.mime}) {c.url}");
                    break;
                case "play":
                    if (_castUrl == null) break;
                    _playWhenReady = true;
                    StartCoroutine(PlayWhenProbed());
                    break;
                case "pause":
                    if (!_iAmSource) break;
                    _castFrom = CastPosition();
                    _castPaused = true;
                    StopSourceProcess();
                    if (_dlna != null) { _dlna.State = "PAUSED_PLAYBACK"; _dlna.Notify(); }
                    break;
                case "stop":
                    StopSource();
                    EndStream(true);
                    _castFrom = 0;
                    break;
                case "seek":
                    _castFrom = Math.Max(0, c.seconds);
                    if (_iAmSource && !_castPaused) StartSource();
                    break;
                case "volume":
                    SetTvVolume(c.volume / 100f, true);
                    break;
                case "mute":
                    SetTvVolume(c.mute ? 0f : (_dlna?.Volume ?? 60) / 100f, true);
                    break;
            }
        }

        System.Collections.IEnumerator PlayWhenProbed()
        {
            while (_probing) yield return null;
            if (!_playWhenReady || _castUrl == null) yield break;
            _playWhenReady = false;
            _castPaused = false;
            StartSource();
        }

        /// <summary>Starts (or restarts, after a pause or seek) turning the cast into the shared stream.</summary>
        void StartSource()
        {
            StopSourceProcess();
            var info = _castInfo ?? new Ffmpeg.Info { video = true, audio = true };
            _source = Ffmpeg.StartSource(_castUrl, info, _castFrom);
            if (_source == null) { TvStatus = "The TV couldn't play that."; return; }
            _castStartedAt = Time.realtimeSinceStartupAsDouble;
            _iAmSource = true;
            _streamId = UnityEngine.Random.Range(1, int.MaxValue);
            YtYield();
            var tv = TvScreen.Main;
            if (tv != null) tv.Begin();
            if (InRoom) SendBegin();
            _beginAgain = Time.unscaledTime + 5f;
            var p = _source;
            _sourceReader = new Thread(() =>
            {
                var s = p.StandardOutput.BaseStream;
                var buf = new byte[16000];
                try
                {
                    while (true)
                    {
                        int n = s.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        var chunk = new byte[n];
                        Buffer.BlockCopy(buf, 0, chunk, 0, n);
                        _sourceChunks.Enqueue(chunk);
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true, Name = "tv source" };
            _sourceReader.Start();
            p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Debug.Log("[TV] ffmpeg: " + e.Data); };
            p.BeginErrorReadLine();
            if (_dlna != null) { _dlna.State = "PLAYING"; _dlna.Notify(); }
            TvStatus = "On the TV: " + _castTitle;
            Debug.Log($"[TV] playing {_castTitle} from {_castFrom:0.0}s (video {info.video}, sound {info.audio}, picture {info.image})");
        }

        void StopSourceProcess()
        {
            Ffmpeg.Kill(_source);
            _source = null;
            while (_sourceChunks.TryDequeue(out _)) { }
        }

        void StopSource()
        {
            StopSourceProcess();
            _iAmSource = false;
        }

        const byte MsgTvScreen = 29;

        /// <summary>Something is starting: it plays on the screen nearest me, for everyone.</summary>
        void ChooseScreen()
        {
            var at = _me != null ? _me.transform.position : Vector3.zero;
            ScreenMirror.Chosen = ScreenMirror.Nearest(at);
            if (ScreenMirror.Chosen == null) { Debug.Log("[TV] there is no screen in the house to play on"); Notice("There's no screen in the house to play that on."); return; }
            Debug.Log("[TV] playing on the nearest screen: " + ScreenMirror.Chosen.name);
            SendTvScreen();
        }

        void SendTvScreen()
        {
            if (!InRoom || ScreenMirror.Chosen == null) return;
            _w.Reset();
            _w.Put(MsgTvScreen);
            _w.Put(ScreenMirror.Chosen.Key);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        bool TvScreenData(byte type, NetDataReader r)
        {
            if (type != MsgTvScreen) return false;
            var found = ScreenMirror.Find(r.GetString());
            if (found != null) ScreenMirror.Chosen = found;
            return true;
        }

        void SendBegin()
        {
            SendTvScreen();
            _w.Reset();
            _w.Put(MsgTvBegin);
            _w.Put(_streamId);
            _w.Put(_castTitle ?? "");
            _w.Put(_tvVolume);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered, TvChannel);
        }

        /// <summary>The TV goes back to its home screen (here, and for everyone if this was my stream).</summary>
        void EndStream(bool tellOthers)
        {
            var tv = TvScreen.Main;
            if (tv != null) tv.Stop();
            if (tellOthers && InRoom && _streamId != 0)
            {
                _w.Reset();
                _w.Put(MsgTvEnd);
                _w.Put(_streamId);
                _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered, TvChannel);
            }
            _streamId = 0;
            TvStatus = "";
        }

        /// <summary>How loud the TV is turned up (0..1), the same for everyone.</summary>
        public float TvVolume => _tvVolume;

        /// <summary>Someone has just arrived: the host tells them how loud the TV is.</summary>
        void SendTvVolumeTo(byte to)
        {
            _w.Reset();
            _w.Put(MsgTvVolume);
            _w.Put(_tvVolume);
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }

        public void SetTvVolume(float v, bool share)
        {
            _tvVolume = Mathf.Clamp01(v);
            Together.Phone.PhoneHub.Instance?.Changed();
            if (share && InRoom)
            {
                _w.Reset();
                _w.Put(MsgTvVolume);
                _w.Put(_tvVolume);
                _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered, TvChannel);
            }
        }

        bool TvData(byte type, byte from, NetDataReader r)
        {
            var tv = TvScreen.Main;
            switch (type)
            {
                case MsgTvBegin:
                {
                    int id = r.GetInt();
                    string title = r.GetString();
                    float vol = r.GetFloat();
                    if (id == _streamId) return true;      // already showing it
                    if (_iAmSource) { StopSource(); if (_dlna != null) { _dlna.State = "STOPPED"; _dlna.Notify(); } }      // someone else's cast takes over
                    _streamId = id;
                    _tvVolume = vol;
                    YtYield();
                    if (tv != null && !Headless) tv.Begin();      // (an AI's copy only needs to know what is on)
                    string who = _names.TryGetValue(from, out var n) ? n : "Someone";
                    TvStatus = $"On the TV: {title} (from {who})";
                    Together.UI.Toasts.Tell("tv", who, $"is casting {title} to the TV", "tv");
                    return true;
                }
                case MsgTvChunk:
                {
                    int id = r.GetInt();
                    var data = r.GetBytesWithLength();
                    if (id == _streamId && !_iAmSource && tv != null) tv.Feed(data, 0, data.Length);
                    return true;
                }
                case MsgTvEnd:
                {
                    int id = r.GetInt();
                    if (id == _streamId && !_iAmSource) EndStream(false);
                    return true;
                }
                case MsgTvVolume:
                    _tvVolume = r.GetFloat();
                    Together.Phone.PhoneHub.Instance?.Changed();
                    return true;
            }
            return false;
        }
    }
}
