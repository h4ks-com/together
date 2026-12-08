using LiteNetLib;
using LiteNetLib.Utils;
using Together.Media;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// YouTube on the TV, shared. Whoever's phone casts becomes the source; everyone's game plays the same video in
    /// its own built-in YouTube player and follows the source's position (only that position travels through the
    /// relay, never the video). Casting something else (YouTube or anything over DLNA) takes the TV over.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgYtState = 20, MsgYtStop = 21;

        YouTubeTv _yt;
        bool _ytSource, _ytPlaying;
        float _ytSendAt, _ytTellPhoneAt, _ytFollowLog;
        string _ytLastPageState;

        void YtStart()
        {
            if (Platform.FindTool(System.IO.Path.Combine("Tools", "node"), "node") == null) { Debug.Log("[YouTube] no Node with the game: YouTube casting is off"); return; }
            _yt = YouTubeTv.Create($"Together TV ({playerName})");
            // test: -tg-ytplay <video id> acts as if a phone cast that video
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-tg-ytplay");
            if (i >= 0 && i + 1 < a.Length) _yt.PhoneCommands.Enqueue(new Newtonsoft.Json.Linq.JObject { ["ev"] = "play", ["id"] = a[i + 1], ["pos"] = 0f });
        }

        void YtUpdate()
        {
            if (_yt == null) return;
            while (_yt.PhoneCommands.TryDequeue(out var c))
            {
                string ev = (string)c["ev"];
                switch (ev)
                {
                    case "ready": Debug.Log("[YouTube] the YouTube app can now cast to this game"); break;
                    case "sender": Together.UI.Toasts.Tell("tv", (string)c["name"], (bool)c["connected"] ? "connected to the TV" : "left the TV", "tvsender"); break;
                    case "error": Debug.LogWarning("[YouTube] " + (string)c["message"]); break;
                    case "play":
                        YtTakeOver();
                        _yt.Load((string)c["id"], (float)c["pos"]);
                        _ytPlaying = true;
                        Debug.Log($"[YouTube] playing {(string)c["id"]} from {(float)c["pos"]:0}s");
                        YtShare();
                        break;
                    case "pause": if (_ytSource) { _yt.Pause(); _ytPlaying = false; YtShare(); } break;
                    case "resume": if (_ytSource) { _yt.Play(); _ytPlaying = true; YtShare(); } break;
                    case "seek": if (_ytSource) { _yt.Seek((float)c["pos"]); YtShare((float)c["pos"]); } break;
                    case "stop": if (_ytSource) YtEnd(true); break;
                    case "volume":
                        _yt.BaseVolume = (bool)c["muted"] ? 0f : (int)c["level"] / 100f;
                        if (_ytSource) YtShare();
                        break;
                }
            }

            // the TV shows the YouTube player while a video is on
            var tv = TvScreen.Main;
            if (tv != null && _yt.Showing && _yt.Texture != null && !tv.Playing) tv.ShowTexture(_yt.Texture, true);

            if (!_ytSource && _yt.Showing && Time.unscaledTime > _ytFollowLog)
            {
                _ytFollowLog = Time.unscaledTime + 3f;
                Debug.Log($"[YouTube] following: page says {_yt.PlayerState} at {_yt.Position:0.0}s of {_yt.Duration:0.0}s");
            }
            if (_ytSource && _yt.Showing)
            {
                if (InRoom && Time.unscaledTime > _ytSendAt) { _ytSendAt = Time.unscaledTime + 2f; YtShare(); }
                // keep the phone's progress bar and play/pause button right
                if (_yt.PlayerState != _ytLastPageState || Time.unscaledTime > _ytTellPhoneAt)
                {
                    _ytTellPhoneAt = Time.unscaledTime + 3f;
                    string s = _yt.PlayerState;
                    _yt.ReportToPhone(s == "playing" ? "playing" : s == "paused" ? "paused" : s == "ended" && _ytLastPageState != "ended" ? "ended" : "tick");
                    _ytLastPageState = s;
                    Debug.Log($"[YouTube] page says {s} at {_yt.Position:0.0}s of {_yt.Duration:0.0}s");
                }
            }
        }

        /// <summary>This game's phone now controls the TV: anything else on it stops.</summary>
        void YtTakeOver()
        {
            if (_iAmSource) { StopSource(); if (_dlna != null) { _dlna.State = "STOPPED"; _dlna.Notify(); } }
            EndStream(true);
            _ytSource = true;
            ChooseScreen();
        }

        void YtShare(float? pos = null)
        {
            SendTvScreen();
            if (!InRoom || _yt == null || _yt.VideoId == null) return;
            _w.Reset();
            _w.Put(MsgYtState);
            _w.Put(_yt.VideoId);
            _w.Put(pos ?? _yt.Position);
            _w.Put(_ytPlaying);
            _w.Put(_yt.BaseVolume);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered, TvChannel);
        }

        void YtEnd(bool tellOthers)
        {
            _yt?.Stop();
            _ytSource = false;
            _ytPlaying = false;
            TvScreen.Main?.ShowTexture(null, false);
            if (tellOthers && InRoom)
            {
                _w.Reset();
                _w.Put(MsgYtStop);
                _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered, TvChannel);
            }
            if (_ytSource || tellOthers) _yt?.ReportToPhone("stopped");
        }

        /// <summary>Something else (a DLNA cast) is going on the TV: YouTube steps aside.</summary>
        void YtYield()
        {
            if (_yt == null || !_yt.Showing) return;
            bool wasSource = _ytSource;
            YtEnd(wasSource);
        }

        bool YtData(byte type, byte from, NetDataReader r)
        {
            if (type == MsgYtStop) { YtNow = null; if (!_ytSource) YtEnd(false); return true; }
            if (type != MsgYtState) return false;
            string id = r.GetString();
            float pos = r.GetFloat();
            bool playing = r.GetBool();
            float vol = r.GetFloat();
            YtNow = playing ? id : null;
            YtFrom = _names.TryGetValue(from, out var ytWho) ? ytWho : "Someone";
            if (_yt == null) return true;
            if (_ytSource && id != _yt.VideoId) _ytSource = false;      // someone else's phone took over
            if (_ytSource) return true;
            if (_iAmSource) StopSource();
            if (TvScreen.Main != null && TvScreen.Main.Playing) TvScreen.Main.Stop();
            _yt.BaseVolume = vol;
            float target = pos + (playing ? 0.15f : 0f);      // a little ahead for the trip through the relay
            if (_yt.VideoId != id)
            {
                _yt.Load(id, target);
                Debug.Log($"[YouTube] following someone else's cast: {id} from {target:0.0}s");
                string who = _names.TryGetValue(from, out var n) ? n : "Someone";
                Together.UI.Toasts.Tell("tv", who, "is playing a YouTube video on the TV", "tv");
            }
            else if (Mathf.Abs(_yt.Position - target) > 1.5f) _yt.Seek(target);
            if (playing && _yt.PlayerState != "playing") _yt.Play();
            if (!playing && _yt.PlayerState == "playing") _yt.Pause();
            return true;
        }
    }
}
