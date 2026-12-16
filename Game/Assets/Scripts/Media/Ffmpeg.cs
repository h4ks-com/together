using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;

namespace Together.Media
{
    /// <summary>
    /// ffmpeg, which ships with the game (Tools/ffmpeg), does all the media work: turning whatever is cast (a video,
    /// a song, a photo, a stream) into one steady MPEG-TS stream, and turning that stream back into pictures and sound.
    /// Everyone in the room plays the same MPEG-TS stream, which is what keeps them in step.
    /// </summary>
    public static class Ffmpeg
    {
        public const int Width = 960, Height = 540, Rate = 48000;

        static string _path;
        public static string Path => _path ??= Platform.FindTool(System.IO.Path.Combine("Tools", "ffmpeg"), "ffmpeg");
        public static bool Available => Path != null;

        public class Info
        {
            public bool video, audio, image;
            public bool live;          // a camera's pictures one after another, as they happen: no start, no end, no sound
            public double seconds;     // 0 when unknown or live
            public string title;
        }

        /// <summary>What is at this address: video, sound, a still picture, how long. Blocking (call off the main thread).</summary>
        public static Info Probe(string url)
        {
            var info = new Info();
            if (!Available) return info;
            try
            {
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = Path, Arguments = $"-hide_banner -i \"{url}\"",
                    RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                });
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit(15000);
                var d = Regex.Match(err, @"Duration: (\d+):(\d+):(\d+(?:\.\d+)?)");
                if (d.Success)
                    info.seconds = int.Parse(d.Groups[1].Value) * 3600 + int.Parse(d.Groups[2].Value) * 60 + double.Parse(d.Groups[3].Value, CultureInfo.InvariantCulture);
                foreach (Match m in Regex.Matches(err, @"Stream #\S+.*?: (Video|Audio): (\w+)"))
                {
                    if (m.Groups[1].Value == "Audio") info.audio = true;
                    else if (m.Value.Contains("attached pic")) { }
                    else
                    {
                        info.video = true;
                        string codec = m.Groups[2].Value;
                        if (codec == "mjpeg" || codec == "png" || codec == "bmp" || codec == "gif" || codec == "webp" || codec == "tiff")
                            info.image = !info.audio && info.seconds < 0.5;
                    }
                }
                if (info.image && info.audio) info.image = false;
                // (a camera's stream has no length and is made of JPEGs, like a photo: it is not one)
                if (err.Contains("Input #0, mpjpeg")) { info.live = true; info.image = false; info.video = true; }
                var t = Regex.Match(err, @"^\s+title\s*:\s*(.+)$", RegexOptions.Multiline);
                if (t.Success) info.title = t.Groups[1].Value.Trim();
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Media] probe failed: " + e.Message); }
            return info;
        }

        static string Clock(double s) => s.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Starts turning a cast address into a live MPEG-TS stream (H.264 + AAC, about 2.5 Mbit/s), played at
        /// its own speed from a given point. Read the stream from StandardOutput.</summary>
        public static Process StartSource(string url, Info info, double from)
        {
            string input, map;
            string video = $"scale={Width}:{Height}:force_original_aspect_ratio=decrease,pad={Width}:{Height}:(ow-iw)/2:(oh-ih)/2:color=0x1a1022,fps=30,format=yuv420p";
            if (info.live)
            {
                input = $"-use_wallclock_as_timestamps 1 -fflags nobuffer -probesize 200000 -analyzeduration 300000 -f mpjpeg -i \"{url}\" -f lavfi -i anullsrc=r={Rate}:cl=stereo";
                map = $"-map 0:v:0 -map 1:a:0 -vf \"{video}\"";
            }
            else if (info.image)
            {
                input = $"-loop 1 -framerate 30 -re -i \"{url}\" -f lavfi -i anullsrc=r={Rate}:cl=stereo";
                map = $"-map 0:v:0 -map 1:a:0 -vf \"{video}\"";
            }
            else if (!info.video && info.audio)
            {
                // a song: a gentle moving picture of the sound while it plays
                input = $"-re -ss {Clock(from)} -i \"{url}\"";
                map = $"-filter_complex \"[0:a]asplit[a][w];[w]showwaves=s={Width}x{Height}:mode=cline:rate=30:colors=0xffb3e1|0xb3d9ff,format=yuv420p[v]\" -map [v] -map [a]";
            }
            else
            {
                input = $"-re -ss {Clock(from)} -i \"{url}\"";
                map = $"-map 0:v:0 -map 0:a:0? -vf \"{video}\"";
            }
            string args = $"-hide_banner -loglevel error {input} {map} -c:v libx264 -preset veryfast -tune zerolatency -b:v 2200k -maxrate 2400k -bufsize 1200k -g 60 " +
                          $"-c:a aac -b:a 128k -ar {Rate} -ac 2 -f mpegts -muxdelay 0 pipe:1";
            return Process.Start(new ProcessStartInfo
            {
                FileName = Path, Arguments = args,
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            });
        }

        public static void Kill(Process p)
        {
            try { if (p != null && !p.HasExited) p.Kill(); } catch (Exception) { }
        }
    }

    /// <summary>
    /// Turns an MPEG-TS stream (bytes fed in with Feed) into pictures and sound for a TV. ffmpeg reads the stream from
    /// its input and sends raw frames and raw sound back over two local connections.
    /// </summary>
    public class StreamDecoder : IDisposable
    {
        public readonly ConcurrentQueue<(byte[] frame, double at)> Frames = new ConcurrentQueue<(byte[], double)>();      // at = the picture's time in the stream, seconds
        readonly float[] _ring = new float[Ffmpeg.Rate * 2 * 4];     // 4 seconds of stereo sound
        int _write, _read, _count;
        readonly object _lock = new object();
        Process _p;
        TcpListener _vl, _al;
        Thread _vt, _at;
        volatile bool _stop;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        public long SamplesPlayed { get; private set; }
        public int FramesIn;
        public int Buffered { get { lock (_lock) return _count; } }
        public bool Running => _p != null && !_p.HasExited;

        public StreamDecoder()
        {
            _vl = new TcpListener(IPAddress.Loopback, 0);
            _al = new TcpListener(IPAddress.Loopback, 0);
            _vl.Start();
            _al.Start();
            int vp = ((IPEndPoint)_vl.LocalEndpoint).Port, ap = ((IPEndPoint)_al.LocalEndpoint).Port;
            string args = $"-hide_banner -loglevel error -fflags nobuffer -probesize 200000 -analyzeduration 500000 -f mpegts -i pipe:0 " +
                          $"-map 0:v:0? -f rawvideo -pix_fmt rgb24 -s {Ffmpeg.Width}x{Ffmpeg.Height} tcp://127.0.0.1:{vp} " +
                          $"-map 0:a:0? -f s16le -ar {Ffmpeg.Rate} -ac 2 tcp://127.0.0.1:{ap}";
            _p = Process.Start(new ProcessStartInfo
            {
                FileName = Ffmpeg.Path, Arguments = args,
                RedirectStandardInput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            });
            _p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) UnityEngine.Debug.Log("[Media] ffmpeg: " + e.Data); };
            _p.BeginErrorReadLine();
            _vt = new Thread(ReadVideo) { IsBackground = true, Name = "tv video" };
            _at = new Thread(ReadAudio) { IsBackground = true, Name = "tv sound" };
            _vt.Start();
            _at.Start();
        }

        /// <summary>More of the MPEG-TS stream.</summary>
        public void Feed(byte[] data, int offset, int count)
        {
            try { if (Running) { _p.StandardInput.BaseStream.Write(data, offset, count); _p.StandardInput.BaseStream.Flush(); } }
            catch (Exception) { }
        }

        void ReadVideo()
        {
            try
            {
                using (var c = _vl.AcceptTcpClient())
                using (var s = c.GetStream())
                {
                    int size = Ffmpeg.Width * Ffmpeg.Height * 3;
                    while (!_stop)
                    {
                        var frame = new byte[size];
                        int got = 0;
                        while (got < size)
                        {
                            int n = s.Read(frame, got, size - got);
                            if (n <= 0) return;
                            got += n;
                        }
                        Frames.Enqueue((frame, FramesIn / 30.0));      // the stream is always 30 pictures a second
                        Interlocked.Increment(ref FramesIn);
                        while (Frames.Count > 24) Frames.TryDequeue(out _);
                    }
                }
            }
            catch (Exception) { }
        }

        void ReadAudio()
        {
            try
            {
                using (var c = _al.AcceptTcpClient())
                using (var s = c.GetStream())
                {
                    var buf = new byte[8192];
                    while (!_stop)
                    {
                        int n = s.Read(buf, 0, buf.Length);
                        if (n <= 0) return;
                        lock (_lock)
                        {
                            for (int i = 0; i + 1 < n; i += 2)
                            {
                                float v = (short)(buf[i] | (buf[i + 1] << 8)) / 32768f;
                                if (_count == _ring.Length) { _read = (_read + 1) % _ring.Length; _count--; }      // too far behind: drop the oldest
                                _ring[_write] = v;
                                _write = (_write + 1) % _ring.Length;
                                _count++;
                            }
                        }
                    }
                }
            }
            catch (Exception) { }
        }

        bool _primed;

        /// <summary>Fills an audio buffer (interleaved stereo) from the decoded sound; silence while starting or starved.
        /// Called on the audio thread.</summary>
        public void Read(float[] data)
        {
            lock (_lock)
            {
                if (!_primed && _count < Ffmpeg.Rate / 5) { Array.Clear(data, 0, data.Length); return; }      // wait for 0.1 s of sound
                _primed = true;
                for (int i = 0; i < data.Length; i++)
                {
                    if (_count == 0) { data[i] = 0; _primed = false; continue; }
                    data[i] = _ring[_read];
                    _read = (_read + 1) % _ring.Length;
                    _count--;
                }
                SamplesPlayed += data.Length / 2;
                _lastBlock = data.Length / 2;
                _lastReadAt = _clock.Elapsed.TotalSeconds;
            }
        }

        /// <summary>Seconds of sound waiting to be played (how far the picture should wait to stay in step).</summary>
        public double SoundDelay { get { lock (_lock) return _count / 2.0 / Ffmpeg.Rate; } }
        public double Now => _clock.Elapsed.TotalSeconds;
        /// <summary>How far into the stream the sound has played, in seconds (the clock the pictures follow).</summary>
        public double SoundClock
        {
            get
            {
                lock (_lock)
                {
                    // the sound system takes sound in blocks; between blocks, move the clock on smoothly
                    double block = _lastBlock / (double)Ffmpeg.Rate;
                    double since = Math.Min(_clock.Elapsed.TotalSeconds - _lastReadAt, block);
                    return (SamplesPlayed - _lastBlock) / (double)Ffmpeg.Rate + Math.Max(0, since);
                }
            }
        }
        double _lastReadAt;
        long _lastBlock;

        public void Dispose()
        {
            _stop = true;
            try { _p?.StandardInput.Close(); } catch (Exception) { }
            Ffmpeg.Kill(_p);
            try { _vl.Stop(); } catch (Exception) { }
            try { _al.Stop(); } catch (Exception) { }
        }
    }
}
