using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Together.Media;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>A sound file of this computer, opened through the game's own ffmpeg: its sound, how loud it is from moment to moment (for drawing it), and where its beats fall.</summary>
    public sealed class Song
    {
        public const int Rate = 44100, Part = 441, MostSeconds = 15 * 60;      // (a hundred parts a second)
        public string path; public volatile bool ready; public volatile string no; public short[] sound; public float[] loud = Array.Empty<float>(); public float[] beats = Array.Empty<float>(); public float seconds;

        static readonly Dictionary<string, Song> _all = new Dictionary<string, Song>();
        /// <summary>The song at this path, opened behind the scenes the first time. One is kept at hand, no more: sound takes room.</summary>
        public static Song Of(string path)
        {
            if (string.IsNullOrEmpty(path)) return null; if (_all.TryGetValue(path, out var s)) return s; _all.Clear(); s = new Song { path = path }; _all[path] = s; Task.Run(s.Open); return s;
        }
        public static void Forget() => _all.Clear();

        void Open()
        {
            try
            {
                if (!Ffmpeg.Available) { no = "This computer has no player for music files."; return; } if (!File.Exists(path)) { no = "The music file isn't there any more."; return; }
                var i = new ProcessStartInfo { FileName = Ffmpeg.Path, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true }; foreach (var a in new[] { "-hide_banner", "-loglevel", "error", "-nostdin", "-protocol_whitelist", "file,pipe", "-i", path, "-vn", "-t", MostSeconds.ToString(), "-f", "s16le", "-ar", Rate.ToString(), "-ac", "2", "pipe:1" }) i.ArgumentList.Add(a);
                using var p = Process.Start(i); var err = p.StandardError.ReadToEndAsync(); var parts = new List<byte[]>(); long all = 0; long most = (long)MostSeconds * Rate * 4 + 65536; var str = p.StandardOutput.BaseStream; while (all < most) { var b = new byte[1 << 20]; int o = 0, n; while (o < b.Length && (n = str.Read(b, o, b.Length - o)) > 0) o += n; if (o == 0) break; if (o < b.Length) Array.Resize(ref b, o); parts.Add(b); all += o; if (o < 1 << 20) break; } if (!p.WaitForExit(4000)) Ffmpeg.Kill(p);
                if (all < Rate) { no = "That file has no sound in it that can be played."; UnityEngine.Debug.Log("[Fireworks] music: " + err.Result); return; }
                var s = new short[all / 2]; long at = 0; foreach (var b in parts) { Buffer.BlockCopy(b, 0, s, (int)at, b.Length & ~1); at += b.Length; } sound = s; seconds = s.Length / 2f / Rate; Measure(); ready = true;
            }
            catch (Exception e) { no = "That music would not open."; UnityEngine.Debug.LogWarning("[Fireworks] music: " + e.Message); }
        }

        void Measure() { loud = Loudness(sound, out var low); beats = Beats(loud, low); }
        public static float[] Loudness(short[] s, out float[] low)
        {
            int n = s.Length / 2 / Part; var l = new float[n]; low = new float[n]; float lp = 0; const float k = 0.02f; float top = 0.01f; for (int i = 0; i < n; i++) { double e = 0, b = 0; int o = i * Part * 2; for (int j = 0; j < Part; j++, o += 2) { float v = (s[o] + s[o + 1]) / 65536f; lp += (v - lp) * k; e += v * v; b += lp * lp; } l[i] = (float)Math.Sqrt(e / Part); low[i] = (float)Math.Sqrt(b / Part); top = Math.Max(top, l[i]); } for (int i = 0; i < n; i++) l[i] /= top; return l;
        }
        /// <summary>Where the beats fall: how the sound swells (the low of it above all), the pace that fits best, then the row of moments that follows both.</summary>
        public static float[] Beats(float[] all, float[] low)
        {
            int n = all.Length; if (n < 400) return Array.Empty<float>(); var on = new float[n]; float mean = 0; for (int i = 2; i < n; i++) { float a = Mathf.Log(1 + 60 * all[i]) - Mathf.Log(1 + 60 * (all[i - 1] + all[i - 2]) * 0.5f), b = Mathf.Log(1 + 200 * low[i]) - Mathf.Log(1 + 200 * (low[i - 1] + low[i - 2]) * 0.5f); on[i] = Mathf.Max(0, a) * 0.6f + Mathf.Max(0, b); mean += on[i]; } mean /= n; if (mean < 1e-5f) return Array.Empty<float>(); double dev = 0; for (int i = 0; i < n; i++) { on[i] /= mean; dev += (on[i] - 1) * (on[i] - 1); } float sd = Mathf.Max(0.1f, (float)Math.Sqrt(dev / n)); for (int i = 0; i < n; i++) on[i] = Mathf.Min(8, on[i] / sd);
            int best = 50; double top = -1; for (int lag = 30; lag <= 110; lag++) { double c = 0; for (int i = lag; i < n; i++) c += on[i] * (Mathf.Max(on[i - lag], Mathf.Max(on[i - lag + 1], i > lag ? on[i - lag - 1] : 0))); c /= n - lag; float w = Mathf.Log(lag / 52f) / 0.55f; c *= Mathf.Exp(-0.5f * w * w); if (c > top) { top = c; best = lag; } }
            var score = new float[n]; var from = new int[n]; for (int i = 0; i < n; i++) { float b = 0; int f = -1; for (int j = Math.Max(0, i - best * 2); j <= i - best / 2; j++) { float r = Mathf.Log((i - j) / (float)best), v = score[j] - 90f * r * r; if (v > b) { b = v; f = j; } } score[i] = on[i] + b; from[i] = f; }
            int end = n - 1; for (int i = Math.Max(0, n - best * 2); i < n; i++) if (score[i] > score[end]) end = i; var l = new List<float>(); for (int i = end; i >= 0; i = from[i]) l.Add(i * Part / (float)Rate); l.Reverse(); return l.ToArray();
        }

        // ---- played: the clip asks for its sound piece by piece, so nothing is held twice
        AudioClip _clip; int _at;
        public AudioClip Clip { get { if (_clip == null && ready) { var s = sound; _clip = AudioClip.Create("show music", s.Length / 2, 2, Rate, true, d => { int o = _at; for (int i = 0; i < d.Length; i++) { int k = o + i; d[i] = k < s.Length ? s[k] / 32768f : 0; } _at = o + d.Length; }, p => _at = p * 2); } return _clip; } }
    }

    /// <summary>Plays a song in step with something that goes on by itself (a show in the sky, or its preview): a small drift is caught up unheard, a large one by going there.</summary>
    public sealed class SongPlayer
    {
        readonly AudioSource _src; Song _song; float _fade; public bool On => _src.isPlaying;
        public SongPlayer(GameObject on) { _src = on.AddComponent<AudioSource>(); _src.spatialBlend = 0; _src.playOnAwake = false; _src.loop = false; _src.priority = 10; World.DeepEcho.Dry(_src); }
        /// <summary>Every frame. at: the second of the song that should sound now; song null (or at outside it): silence, softly.</summary>
        public void Follow(Song song, float at, float loud)
        {
            float dt = Time.unscaledDeltaTime; bool want = song != null && song.ready && at >= 0 && at < song.seconds - 0.05f; if (!want) { _fade = Mathf.MoveTowards(_fade, 0, dt * 2.5f); _src.volume = _fade * _loud; if (_fade <= 0 && _src.isPlaying) _src.Stop(); if (_fade <= 0) _song = null; return; }
            _loud = Mathf.Clamp01(loud) * UI.Settings.Volume; if (_song != song || !_src.isPlaying) { _song = song; _src.clip = song.Clip; _src.timeSamples = (int)(at * Song.Rate); _src.pitch = 1; _src.Play(); _fade = 0; }
            float off = at - _src.timeSamples / (float)Song.Rate; if (Mathf.Abs(off) > 0.3f) { _src.timeSamples = (int)(at * Song.Rate); _src.pitch = 1; _fade = Mathf.Min(_fade, 0.2f); } else _src.pitch = 1 + Mathf.Clamp(off * 0.08f, -0.008f, 0.008f) * (Mathf.Abs(off) > 0.02f ? 1 : 0); _fade = Mathf.MoveTowards(_fade, 1, dt * 3f); _src.volume = _fade * _loud;
        }
        float _loud;
        public void Stop() { _src.Stop(); _fade = 0; _song = null; _src.clip = null; }
    }
}
