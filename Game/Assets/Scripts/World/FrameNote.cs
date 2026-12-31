using System.Globalization;
using System.Text;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// A small note in the game's log, one line every ten seconds at the most: how long a frame took on the processor and on the graphics
    /// card, each for itself, and where that was. So what a view costs is known from ordinary play, without a test. Nothing is kept or
    /// sent; it stops after a few hours' worth of lines. (Hitches.cs asks for the numbers every frame; here they are only read.)
    /// </summary>
    public sealed class FrameNote : MonoBehaviour
    {
        /// <summary>One switch for all of it.</summary>
        public static bool On = true;
        const float Every = 10f; const int Most = 1500;

        readonly FrameTiming[] _t = new FrameTiming[8]; readonly StringBuilder _s = new StringBuilder(200);
        double _cpu, _draw, _card, _cardTop, _cpuTop; int _n, _lines, _frames; float _from, _look; Vector3 _was; float _way;
        // how busy the whole computer was, and how much of that was this game: a slow picture beside other heavy work is another matter than a slow game
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetProcessTimes(System.IntPtr process, out long made, out long ended, out long kernel, out long user);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern System.IntPtr GetCurrentProcess();
        long _idle, _all, _own; int _busy = -1, _ours;
        void Busy()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) return;
            if (!GetSystemTimes(out long i, out long k, out long u) || !GetProcessTimes(GetCurrentProcess(), out _, out _, out long pk, out long pu)) return; long all = k + u, own = pk + pu; _busy = -1;
            if (_all > 0 && all > _all) { _busy = (int)(100 - 100 * (i - _idle) / (all - _all)); _ours = (int)(100 * (own - _own) / (all - _all)); } _idle = i; _all = all; _own = own;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { var g = new GameObject("Frame note"); DontDestroyOnLoad(g); g.AddComponent<FrameNote>(); }

        void Update()
        {
            if (!On || _lines >= Most) return; float now = Time.unscaledTime; _frames++;
            var cam = Camera.main; var at = cam != null ? cam.transform.position : _was; float d = Vector3.Distance(at, _was); if (d < 20f) _way += d; _was = at;
            // (a look every tenth of a second, at the frames since: enough for an average)
            if (now >= _look)
            {
                _look = now + 0.1f; uint n = FrameTimingManager.GetLatestTimings((uint)_t.Length, _t);
                for (int i = 0; i < n; i++)
                {
                    if (_t[i].cpuMainThreadFrameTime <= 0) continue; _n++; _cpu += _t[i].cpuMainThreadFrameTime; _draw += _t[i].cpuRenderThreadFrameTime; _card += _t[i].gpuFrameTime;
                    if (_t[i].cpuMainThreadFrameTime > _cpuTop) _cpuTop = _t[i].cpuMainThreadFrameTime; if (_t[i].gpuFrameTime > _cardTop) _cardTop = _t[i].gpuFrameTime;
                }
            }
            if (now - _from < Every) return; float took = now - _from; _from = now; Busy();
            if (_n > 0 && took < Every * 2 && cam != null && Town.Town.Ready && !UI.LoadingScreen.Up && (Application.isFocused || System.Environment.CommandLine.Contains("-tg-frameparts"))) { _lines++; Debug.Log(Line(at, took)); }
            _cpu = _draw = _card = _cardTop = _cpuTop = 0; _n = _frames = 0; _way = 0;
        }

        string Line(Vector3 at, float took)
        {
            var c = CultureInfo.InvariantCulture; _s.Clear();
            _s.AppendFormat(c, "[Frame] {0:0} a second; processor {1:0.0} ms (worst {2:0}), drawing thread {3:0.0}, graphics card {4:0.0} (worst {5:0}); {6} at {7:0} {8:0} {9:0}, {10:0} m/s",
                _frames / took, _cpu / _n, _cpuTop, _draw / _n, _card / _n, _cardTop, Place(at), at.x, at.y, at.z, _way / took);
            var me = Media.Radio.LocalPlayer(); if (me != null && me.Aboard != null) _s.Append(", aboard ").Append(me.Aboard.label);
            _s.Append(", minute ").Append(DayCycle.Minute.ToString("0", c)); if (_busy >= 0) _s.AppendFormat(c, "; the computer {0}% busy, {1}% with this", _busy, _ours); return _s.ToString();
        }

        static string Place(Vector3 at)
        {
            string best = "the city"; float bd = 1e9f; if (BigLand.Own(at.x, at.z) > 0.5f) return best;
            foreach (var t in BigLand.Towns) { float dx = t.at.x - at.x, dz = t.at.z - at.z, d = dx * dx + dz * dz; if (d < t.reach * t.reach) return t.name; }
            foreach (var r in BigLand.Regions) { float dx = r.at.x - at.x, dz = r.at.z - at.z, d = dx * dx + dz * dz; if (d < bd && !r.under) { bd = d; best = r.name; } }
            return best;
        }
    }
}
