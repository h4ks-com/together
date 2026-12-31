using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together
{
    /// <summary>
    /// Frames that took too long, and what they were spent on. Whatever does a lot of work at once says so (using Hitches.Took("...")); when
    /// one frame takes much longer than those before it, one line goes into the game's log: how long, where somebody was and how fast, which
    /// work, whether memory was being tidied, and how much of it was the main thread, the drawing thread or the picture card. So a stutter
    /// somebody tells of can be looked up afterwards. It costs next to nothing as long as nothing is wrong.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class Hitches : MonoBehaviour
    {
        /// <summary>Longer than this (milliseconds), and at least twice as long as frames have been lately.</summary>
        const double Long = 42;
        sealed class Part { public double ms; public int n; public string last; }
        /// <summary>What every kind of work has taken since somebody last emptied this (milliseconds; World/FrameParts does, twice a minute).</summary>
        public static readonly Dictionary<string, double> Sums = new Dictionary<string, double>();
        static readonly Dictionary<string, Part> _parts = new Dictionary<string, Part>(); static double _inner; static int _main = -1, _deep;
        /// <summary>What everything with a name has taken so far, however deep it stood in something else (milliseconds, counted on and on).</summary>
        public static double Named { get; private set; }
        // (memory: how much each kind of work asks for, looked at in one frame of eight; and in the middle of what it was tidied)
        static bool _weigh; static string _tidiedIn; static double _tidiedMs; public static readonly Dictionary<string, long> Asked = new Dictionary<string, long>(); public static int Weighed;
        static long _lighter; static readonly double Tick = 1000.0 / Stopwatch.Frequency;

        /// <summary>A piece of work on the main thread: from here to the end of the using. What other pieces inside it took is theirs.</summary>
        public static Span Took(string what, string which = null) => new Span(what, which);
        public readonly struct Span : IDisposable
        {
            readonly string _what, _which; readonly long _from, _held, _lighterOut; readonly double _outer; readonly int _gcs;
            public Span(string what, string which) { bool on = _main == System.Threading.Thread.CurrentThread.ManagedThreadId; _what = on ? what : null; _which = which; _outer = _inner; _held = _lighterOut = 0; _gcs = 0; if (on) { _inner = 0; _deep++; _gcs = GC.CollectionCount(0); if (_weigh) { _lighterOut = _lighter; _lighter = 0; _held = GC.GetTotalMemory(false); } } _from = Stopwatch.GetTimestamp(); }
            public void Dispose()
            {
                if (_what == null) return; double ms = (Stopwatch.GetTimestamp() - _from) * Tick; if (!_parts.TryGetValue(_what, out var p)) _parts[_what] = p = new Part(); double own = Math.Max(0, ms - _inner); p.ms += own; p.n++; if (_which != null && own > 3) p.last = _which; _inner = _outer + ms;
                if (--_deep <= 0) { _deep = 0; Named += ms; } if (_tidiedIn == null && GC.CollectionCount(0) != _gcs) { _tidiedIn = _what; _tidiedMs = own; }
                if (_held > 0) { long more = Math.Max(0, GC.GetTotalMemory(false) - _held), mine = Math.Max(0, more - _lighter); if (mine > 0) Asked[_what] = (Asked.TryGetValue(_what, out long had) ? had : 0) + mine; _lighter = _lighterOut + more; }
            }
        }

        /// <summary>A coroutine whose every step goes through a span of its own.</summary>
        public static System.Collections.IEnumerator Each(string what, System.Collections.IEnumerator work, string which = null)
        {
            while (true) { object now; using (Took(what, which)) { if (!work.MoveNext()) yield break; now = work.Current; } yield return now; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (_main >= 0) return; _main = System.Threading.Thread.CurrentThread.ManagedThreadId; var g = new GameObject("Hitches"); DontDestroyOnLoad(g); g.AddComponent<Hitches>(); g.AddComponent<BeforeClicks>(); g.AddComponent<AfterClicks>();
            Debug.Log($"[Hitches] memory is tidied {(UnityEngine.Scripting.GarbageCollector.isIncremental ? $"a little at a time, {UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds / 1e6:0.0} ms a frame" : "ALL AT ONCE")}");
            // (a development copy records everything it does, for the editor's profiler to read: TogetherProfile.Read)
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-record"); if (i >= 0 && i + 1 < a.Length && Debug.isDebugBuild) { UnityEngine.Profiling.Profiler.maxUsedMemory = 768 * 1024 * 1024; UnityEngine.Profiling.Profiler.logFile = a[i + 1]; UnityEngine.Profiling.Profiler.enableBinaryLog = true; if (Array.IndexOf(a, "-tg-record-later") < 0) UnityEngine.Profiling.Profiler.enabled = true; Debug.Log("[Hitches] recording into " + a[i + 1]); }
        }

        sealed class Told { public double ms; public string words; public int frames; }
        long _last; double _usual = 16; int _gc, _left = 400, _more; float _next; readonly List<Told> _waiting = new List<Told>(); readonly FrameTiming[] _times = new FrameTiming[12]; Vector3 _was; float _speed;
        /// <summary>Frames of the last stretch, for tests.</summary>
        public static readonly List<float> Frames = new List<float>(); public static bool Keep; public static int Count { get; private set; }

        void Update()
        {
            long now = Stopwatch.GetTimestamp(); double ms = _last == 0 ? 0 : (now - _last) * Tick; _last = now; int gc = GC.CollectionCount(0); bool tidied = gc != _gc; _gc = gc; FrameTimingManager.CaptureFrameTimings();
            var me = Media.Radio.LocalPlayer(); var at = me != null ? me.transform.position : _was; if (Time.unscaledDeltaTime > 0) _speed = Mathf.Lerp(_speed, Vector3.Distance(at, _was) / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.3f); _was = at; if (Keep && ms > 0) Frames.Add((float)ms);
            // what was waiting for the numbers of its frame, which come some frames later
            for (int i = 0; i < _waiting.Count; i++) { var w = _waiting[i]; if (++w.frames < 6) continue; uint n = FrameTimingManager.GetLatestTimings((uint)_times.Length, _times); FrameTiming best = default; for (int k = 0; k < n; k++) if (_times[k].cpuFrameTime > best.cpuFrameTime) best = _times[k]; Debug.Log(w.words + (best.cpuFrameTime > w.ms * 0.5 ? $"; main thread {best.cpuMainThreadFrameTime:0}, drawing thread {best.cpuRenderThreadFrameTime:0}, picture card {best.gpuFrameTime:0}" : "")); _waiting.RemoveAt(i--); }
            if (me != null && Town.Town.Ready && !UI.LoadingScreen.Up && ms > Long && ms > _usual * 2 && Time.timeSinceLevelLoad > 8)
            {
                Count++; if (_left > 0 && Time.unscaledTime >= _next)
                {
                    var s = new StringBuilder($"[Hitch] {ms:0} ms (usually {_usual:0}) at {at.x:0} {at.y:0} {at.z:0}, {_speed:0} m/s"); double known = 0; foreach (var p in _parts.OrderByDescending(p => p.Value.ms)) { if (p.Value.ms < 1.5) break; s.Append($"{(known == 0 ? ": " : ", ")}{p.Key}{(p.Value.last != null ? " (" + p.Value.last + ")" : "")} {p.Value.ms:0}{(p.Value.n > 1 ? $" in {p.Value.n}" : "")}"); known += p.Value.ms; } if (known == 0) s.Append(": nothing that says what it does"); World.FrameParts.Rest(s); if (tidied) s.Append(_tidiedIn != null ? $"; memory tidied (in the middle of {_tidiedIn}, {_tidiedMs:0} ms)" : "; memory tidied"); s.Append($"; {GC.GetTotalMemory(false) / 1048576} MB of its own"); if (_more > 0) s.Append($"; {_more} more since the last line"); if (!Application.isFocused) s.Append("; another window is in front");
                    _more = 0; _left--; _next = Time.unscaledTime + 0.4f; _waiting.Add(new Told { ms = ms, words = s.ToString() });
                }
                else _more++;
            }
            if (ms > 0 && ms < 400) _usual = _usual * 0.97 + Math.Min(ms, _usual * 3) * 0.03; if (_parts.Count > 0) { foreach (var p in _parts) Sums[p.Key] = (Sums.TryGetValue(p.Key, out var had) ? had : 0) + p.Value.ms; _parts.Clear(); } _inner = 0; _deep = 0; _tidiedIn = null; _lighter = 0; World.FrameParts.NextFrame(); _weigh = Time.frameCount % 8 == 0; if (_weigh) Weighed++;
        }

        // What a click or a key on a screen sets off (a page put together, a picture drawn, a file read) is done inside Unity's own EventSystem, at -1000: just before it and just after it.
        static long _clicks; static double _clicksNamed; static GameObject _clicked;
        [DefaultExecutionOrder(-1001)] sealed class BeforeClicks : MonoBehaviour { void Update() { var e = UnityEngine.EventSystems.EventSystem.current; _clicked = e != null ? e.currentSelectedGameObject : null; _clicksNamed = Named; _clicks = Stopwatch.GetTimestamp(); } }
        [DefaultExecutionOrder(-999)] sealed class AfterClicks : MonoBehaviour
        {
            void Update()
            {
                double ms = (Stopwatch.GetTimestamp() - _clicks) * Tick - (Named - _clicksNamed); if (ms < 1.5) return; Named += ms; var e = UnityEngine.EventSystems.EventSystem.current; var at = e != null && e.currentSelectedGameObject != null ? e.currentSelectedGameObject : _clicked;
                if (!_parts.TryGetValue("a click or a key on a screen", out var p)) _parts["a click or a key on a screen"] = p = new Part(); p.ms += ms; p.n++; if (at != null) { string on = at.name; var up = at.GetComponentInParent<Canvas>(); p.last = (on.Length > 40 ? on.Substring(0, 40) : on) + (up != null ? " of " + up.rootCanvas.name : ""); }
            }
        }
    }
}
