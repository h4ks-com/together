using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Together.Fly;
using Together.Media;
using Together.Net;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.Build
{
    /// <summary>
    /// A lift's music, as chosen in the house editor: off, lift music (the game's own easy-listening tune, the same bar
    /// in every game), one of the room's radio stations, or the host's own songs from a folder on their computer (the
    /// host's game plays them one after another and sends the sound to everyone). Heard in the car, and out on the
    /// landing near its open doors; nowhere else.
    /// </summary>
    public class LiftMusic : MonoBehaviour
    {
        static readonly Dictionary<string, LiftMusic> _byKey = new Dictionary<string, LiftMusic>();
        static readonly string[] SongKinds = { ".mp3", ".m4a", ".flac", ".ogg", ".wav", ".opus", ".aac", ".wma" };

        LiftCar _car;
        string _mode = "off", _station, _folder;
        AudioSource _src;
        float _base = 0.35f, _awayFor;
        RadioStream _radio;
        SongStream _songs;            // (here: what is heard)
        Thread _send;                 // (the host's game: the songs read and sent out)
        volatile bool _stop;
        readonly ConcurrentQueue<byte[]> _out = new ConcurrentQueue<byte[]>();
        float _syncAt;

        public static void Attach(LiftCar car)
        {
            var m = car.plan.music ?? "off";
            if (m == "off") return;
            if (NetGame.Headless || Application.isBatchMode) { Debug.Log($"[Lift] {car.Key}: music '{m}' (not played: no window)"); return; }
            var lm = car.gameObject.AddComponent<LiftMusic>();
            lm._car = car;
            lm._mode = m.StartsWith("radio:") ? "radio" : m;
            lm._station = m.StartsWith("radio:") ? m.Substring(6) : null;
            lm._folder = car.plan.songs;
            _byKey[car.Key] = lm;
            lm.Begin();
        }

        void Begin()
        {
            var holder = new GameObject("Lift_music");
            holder.transform.SetParent(_car.Car, false);
            holder.transform.localPosition = new Vector3(0, _car.spec.height - 0.15f, 0);
            _src = holder.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_src);
            _src.spatialBlend = 1f; _src.dopplerLevel = 0f;
            _src.rolloffMode = AudioRolloffMode.Linear; _src.minDistance = 3f; _src.maxDistance = 12f;
            _src.loop = true; _src.volume = 0f; _src.playOnAwake = false;
            if (_mode == "lift")
            {
                _src.clip = Resources.Load<AudioClip>("Audio/lift_music");
                _base = 0.32f;
                if (_src.clip == null) { Debug.LogWarning("[Lift] the elevator music isn't in this game"); return; }
                _src.Play();
                Sync(true);
            }
            else if (_mode == "radio")
            {
                _base = 0.42f;
                _src.clip = AudioClip.Create("lift radio", Ffmpeg.Rate * 10, 2, Ffmpeg.Rate, true, d => { var s = _radio; if (s == null) Array.Clear(d, 0, d.Length); else s.Read(d); });
            }
            else if (_mode == "playlist")
            {
                _base = 0.42f;
                _src.clip = AudioClip.Create("elevator songs", SongStream.Rate * 10, 1, SongStream.Rate, true, d => { var s = _songs; if (s == null) Array.Clear(d, 0, d.Length); else s.Read(d); });
                var net = NetGame.Instance;
                bool host = net == null || !net.InRoom || net.IsHost;
                if (host) StartSending();
            }
            Debug.Log($"[Lift] {_car.Key}: music {(_mode == "radio" ? "radio " + _station : _mode == "playlist" ? "from " + _folder : _mode)}");
        }

        /// <summary>The lift music plays at the same point in every game (the room's clock, round and round).</summary>
        void Sync(bool now)
        {
            if (_src.clip == null) return;
            double len = _src.clip.length;
            double at = Craft.Now % len;
            if (now || Math.Abs(_src.time - at) > 0.4) _src.time = (float)at;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("elevators");
            if (_car == null) return;
            float hear = Heard();
            bool near = hear > 0f;
            _awayFor = near ? 0f : _awayFor + Time.deltaTime;

            if (_mode == "lift" && _src.clip != null && Time.unscaledTime > _syncAt) { _syncAt = Time.unscaledTime + 5f; Sync(false); }
            if (_mode == "radio")
            {
                // the station is listened to only while somebody here could hear it
                if (near && _radio == null)
                {
                    var net = NetGame.Instance;
                    var st = net != null ? net.Stations.FirstOrDefault(s => s.name == _station) : null;
                    if (st != null && !string.IsNullOrWhiteSpace(st.url) && Ffmpeg.Available) { _radio = new RadioStream(st.url); _src.Play(); Debug.Log($"[Lift] {_car.Key}: tuned to {_station}"); }
                }
                else if (_radio != null && _awayFor > 12f) { _radio.Dispose(); _radio = null; _src.Stop(); }
            }
            if (_mode == "playlist")
            {
                if (near && _songs == null && Ffmpeg.Available) { _songs = new SongStream(); _src.Play(); }
                else if (_songs != null && _awayFor > 15f) { _songs.Dispose(); _songs = null; _src.Stop(); }
                // what the host's game has read: heard here, and sent to everyone
                var net = NetGame.Instance;
                while (_out.TryDequeue(out var chunk))
                {
                    _songs?.Feed(chunk, chunk.Length);
                    if (net != null) net.SendLiftSong(_car.Key, chunk, chunk.Length);
                }
            }
            _src.volume = Mathf.MoveTowards(_src.volume, _base * hear * Together.UI.Settings.Volume, Time.deltaTime * 1.5f);
        }

        /// <summary>How much of it reaches this player: all of it in the car, some of it near the open doors, else none.</summary>
        float Heard()
        {
            var me = Radio.LocalPlayer();
            if (me == null) return 0f;
            var p = me.transform.position;
            if (_car.InCar(p)) return 1f;
            if (_car.Moving || _car.DoorOpen < 0.05f) return 0f;
            var at = _car.LandingPoint(_car.At);
            if (Mathf.Abs(p.y - at.y) > 1.5f) return 0f;
            float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(at.x, 0, at.z));
            return _car.DoorOpen * Mathf.Clamp01(1f - (d - 0.8f) / 6f);
        }

        /// <summary>A piece of the songs, sent by the host's game.</summary>
        public static void Heard(string key, byte[] data)
        {
            if (data == null || data.Length == 0) return;
            if (_byKey.TryGetValue(key, out var m) && m != null && m._songs != null) m._songs.Feed(data, data.Length);
        }

        // ------------------------------------------------------------------ the host's game: reading the songs

        void StartSending()
        {
            if (string.IsNullOrEmpty(_folder) || !Directory.Exists(_folder) || !Ffmpeg.Available) { Debug.Log($"[Lift] {_car.Key}: no songs to play (folder '{_folder}')"); return; }
            string folder = _folder, key = _car.Key;
            _send = new Thread(() =>
            {
                var songs = Directory.GetFiles(folder).Where(f => SongKinds.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
                if (songs.Count == 0) { Debug.Log($"[Lift] {key}: no songs in {folder}"); return; }
                Debug.Log($"[Lift] {key}: {songs.Count} songs from {folder}");
                int i = 0, failed = 0;
                while (!_stop && failed < songs.Count)
                {
                    string song = songs[i % songs.Count];
                    i++;
                    Process p = null;
                    try
                    {
                        // one song at its own speed, as AAC frames that any game can begin hearing part-way through
                        p = Process.Start(new ProcessStartInfo
                        {
                            FileName = Ffmpeg.Path,
                            Arguments = $"-hide_banner -loglevel error -re -i \"{song}\" -vn -ac 1 -ar {SongStream.Rate} -c:a aac -b:a 64k -f adts pipe:1",
                            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                        });
                        p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Debug.Log("[Lift] ffmpeg: " + e.Data); };
                        p.BeginErrorReadLine();
                        var s2 = p.StandardOutput.BaseStream;
                        var buf = new byte[2048];
                        int n, total = 0;
                        while (!_stop && (n = s2.Read(buf, 0, buf.Length)) > 0)
                        {
                            var c = new byte[n];
                            Buffer.BlockCopy(buf, 0, c, 0, n);
                            _out.Enqueue(c);
                            total += n;
                            while (_out.Count > 400 && !_stop) Thread.Sleep(20);      // (nobody taking it: the game is paused)
                        }
                        failed = total > 0 ? 0 : failed + 1;
                    }
                    catch (Exception e) { Debug.Log("[Lift] song problem: " + e.Message); failed++; }
                    Ffmpeg.Kill(p);
                }
            }) { IsBackground = true, Name = "elevator songs" };
            _send.Start();
        }

        void OnDestroy()
        {
            _stop = true;
            _radio?.Dispose();
            _songs?.Dispose();
            if (_car != null && _byKey.TryGetValue(_car.Key, out var m) && m == this) _byKey.Remove(_car.Key);
        }
    }

    /// <summary>Songs sent as AAC frames, turned back into sound (mono) by ffmpeg here.</summary>
    public class SongStream : IDisposable
    {
        public const int Rate = 44100;
        readonly float[] _ring = new float[Rate * 8];
        int _write, _read, _count;
        bool _primed;
        readonly object _lock = new object();
        readonly Process _p;
        volatile bool _stop;

        public SongStream()
        {
            try
            {
                _p = Process.Start(new ProcessStartInfo
                {
                    FileName = Ffmpeg.Path,
                    Arguments = $"-hide_banner -loglevel error -probesize 32768 -analyzeduration 0 -f aac -i pipe:0 -f s16le -ar {Rate} -ac 1 pipe:1",
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                });
                _p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Debug.Log("[Lift] ffmpeg: " + e.Data); };
                _p.BeginErrorReadLine();
                new Thread(ReadOut) { IsBackground = true, Name = "elevator songs in" }.Start();
            }
            catch (Exception e) { Debug.Log("[Lift] couldn't start the song player: " + e.Message); }
        }

        public void Feed(byte[] data, int count)
        {
            try { if (_p != null && !_p.HasExited) { _p.StandardInput.BaseStream.Write(data, 0, count); _p.StandardInput.BaseStream.Flush(); } }
            catch (Exception) { }
        }

        void ReadOut()
        {
            try
            {
                var s = _p.StandardOutput.BaseStream;
                var buf = new byte[8192];
                int n;
                while (!_stop && (n = s.Read(buf, 0, buf.Length)) > 0)
                    lock (_lock)
                        for (int i = 0; i + 1 < n; i += 2)
                        {
                            if (_count == _ring.Length) { _read = (_read + 1) % _ring.Length; _count--; }
                            _ring[_write] = (short)(buf[i] | (buf[i + 1] << 8)) / 32768f;
                            _write = (_write + 1) % _ring.Length;
                            _count++;
                        }
            }
            catch (Exception) { }
        }

        public void Read(float[] data)
        {
            lock (_lock)
            {
                if (!_primed && _count < Rate / 2) { Array.Clear(data, 0, data.Length); return; }      // half a second in hand first
                _primed = true;
                for (int i = 0; i < data.Length; i++)
                {
                    if (_count == 0) { data[i] = 0; _primed = false; continue; }
                    data[i] = _ring[_read];
                    _read = (_read + 1) % _ring.Length;
                    _count--;
                }
            }
        }

        public void Dispose()
        {
            _stop = true;
            try { _p?.StandardInput.Close(); } catch (Exception) { }
            Ffmpeg.Kill(_p);
        }
    }
}
