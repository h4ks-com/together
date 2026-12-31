using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Together.World
{
    /// <summary>
    /// Which part of a frame the processor's time goes to, one line in the game's log twice a minute: scripts, physics, animation, skins,
    /// and each camera's drawing by its name. A look at the clock between Unity's own steps, some hundred a frame, is all it costs.
    /// It changes nothing of what is done or in which order. (FrameNote says how long a frame takes; this says with what.)
    /// </summary>
    public sealed class FrameParts : MonoBehaviour
    {
        /// <summary>One switch for all of it (read once, at the start).</summary>
        public static bool On = true;
        static readonly bool Always = Environment.CommandLine.Contains("-tg-frameparts");      // (for a silent copy, which no one looks at)
        const float Every = 30f; const int Most = 600; static readonly double Tick = 1000.0 / Stopwatch.Frequency;

        sealed class Part { public string name, why; public bool gap; public double ms, now, known; public int n; }
        static readonly List<Part> _parts = new List<Part>(); static readonly Dictionary<int, Part> _cams = new Dictionary<int, Part>();
        static Part _now; static long _at, _camFrom; static bool _set; static double _named;
        int _frames, _lines; float _next;
        static readonly string[] Counted = { "SetPass Calls Count", "Draw Calls Count", "Triangles Count", "Shadow Casters Count", "Visible Skinned Meshes Count" }; readonly List<(string name, Unity.Profiling.ProfilerRecorder of)> _counts = new List<(string, Unity.Profiling.ProfilerRecorder)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { if (!On || _set) return; var g = new GameObject("Frame parts"); DontDestroyOnLoad(g); g.AddComponent<FrameParts>(); }

        void OnEnable()
        {
            if (_set) return; _set = true; var loop = PlayerLoop.GetCurrentPlayerLoop(); if (loop.subSystemList == null) return;
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                var top = loop.subSystemList[i]; if (top.subSystemList == null || top.type == null) continue; var inner = new List<PlayerLoopSystem>(top.subSystemList.Length * 2 + 1);
                foreach (var sub in top.subSystemList) { inner.Add(Mark(top.type.Name + "." + (sub.type != null ? sub.type.Name : "?"))); inner.Add(sub); }
                inner.Add(Mark("after " + top.type.Name)); top.subSystemList = inner.ToArray(); loop.subSystemList[i] = top;
            }
            PlayerLoop.SetPlayerLoop(loop);
            foreach (var n in Counted) { var r = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n); if (r.Valid) _counts.Add((n, r)); else r.Dispose(); }
            foreach (var n in new[] { "GarbageCollector.CollectIncremental", "GC.Collect" }) { var r = new Unity.Profiling.ProfilerRecorder(n); if (r.Valid) { r.Start(); _tidying.Add(r); } else r.Dispose(); }
            RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After;
        }

        void OnDestroy() { foreach (var c in _counts) c.of.Dispose(); _counts.Clear(); foreach (var r in _tidying) r.Dispose(); _tidying.Clear(); RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; }

        static PlayerLoopSystem Mark(string name)
        {
            var p = new Part { name = name, gap = name.StartsWith("after ", StringComparison.Ordinal) }; _parts.Add(p);
            return new PlayerLoopSystem { type = typeof(FrameParts), updateDelegate = () => { long t = Stopwatch.GetTimestamp(); double named = Hitches.Named; if (_now != null) { double ms = (t - _at) * Tick; _now.ms += ms; _now.n++; _now.now += ms; _now.known += named - _named; if (_now.gap && ms > 3) _now.why = Why(ms, name); } _now = p; _at = t; _named = named; if (p.gap) { _gapGcs = GC.CollectionCount(0); _gapHeld = GC.GetTotalMemory(false); _gapWork = Worked(); } } };
        }

        // ------------------------------------------------------------------ between one group of Unity's steps and the next, where nothing of anybody's should run
        // (seen in play: 23 to 30 ms between TimeUpdate and what follows it. Was memory tidied there, was the processor at work, or did it wait?)
        static int _gapGcs; static long _gapHeld; static ulong _gapWork; static bool _noWork = Application.platform != RuntimePlatform.WindowsPlayer;
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        static ulong Worked() { if (_noWork) return 0; try { return QueryThreadCycleTime(GetCurrentThread(), out ulong c) ? c : 0; } catch (Exception) { _noWork = true; return 0; } }
        // Unity's own count of the time its tidying took in the frame before, where this build has it (thousandths of a second; under 0: it has not)
        static readonly List<Unity.Profiling.ProfilerRecorder> _tidying = new List<Unity.Profiling.ProfilerRecorder>();
        static double Tidying() { if (_tidying.Count == 0) return -1; double ns = 0; foreach (var r in _tidying) ns += r.LastValue; return ns / 1e6; }
        static string Why(double ms, string next)
        {
            ulong work = Worked() - _gapWork; long less = _gapHeld - GC.GetTotalMemory(false); int gcs = GC.CollectionCount(0) - _gapGcs; var c = CultureInfo.InvariantCulture;
            string did = _noWork ? "" : work > ms * 1e6 ? "at work" : work > ms * 2e5 ? "partly at work" : "waiting";      // (a processor counts some three million to a thousandth of a second)
            return $" ({did}{(gcs > 0 ? ", memory tidied to the end" : "")}{(Math.Abs(less) > 262144 ? string.Format(c, ", memory {0:+0.0;-0.0} MB", -less / 1048576.0) : "")}, before {next})";
        }

        // ------------------------------------------------------------------ one frame, for a line about a hitch (Hitches.cs)

        /// <summary>What Unity calls its steps, in words.</summary>
        static readonly Dictionary<string, string> Words = new Dictionary<string, string>
        {
            ["after TimeUpdate"] = "Unity's own work at the start of the frame", ["EarlyUpdate.UpdatePreloading"] = "models and pictures coming in", ["EarlyUpdate.UpdateAsyncReadbackManager"] = "read back from the picture card", ["Initialization.AsyncUploadTimeSlicedUpdate"] = "pictures going to the picture card", ["Initialization.XREarlyUpdate"] = "waiting for the picture card", ["TimeUpdate.WaitForLastPresentationAndUpdateTime"] = "waiting for the picture before",
            ["Update.ScriptRunBehaviourUpdate"] = "scripts", ["Update.ScriptRunDelayedDynamicFrameRate"] = "scripts that go on over frames", ["Update.ScriptRunDelayedTasks"] = "work handed back by other threads", ["PreLateUpdate.ScriptRunBehaviourLateUpdate"] = "scripts, late", ["EarlyUpdate.ScriptRunDelayedStartupFrame"] = "scripts starting", ["FixedUpdate.ScriptRunBehaviourFixedUpdate"] = "scripts of the physics step",
            ["FixedUpdate.PhysicsFixedUpdate"] = "physics", ["PreUpdate.PhysicsUpdate"] = "physics", ["PreLateUpdate.DirectorUpdateAnimationBegin"] = "animation", ["PreLateUpdate.DirectorUpdateAnimationEnd"] = "animation", ["PreUpdate.AIUpdate"] = "maps to walk by", ["PostLateUpdate.UpdateAllSkinnedMeshes"] = "skins", ["PostLateUpdate.UpdateAllRenderers"] = "things to draw told anew",
            ["PostLateUpdate.PlayerUpdateCanvases"] = "screens laid out", ["PostLateUpdate.PlayerEmitCanvasGeometry"] = "screens drawn", ["PostLateUpdate.FinishFrameRendering"] = "drawing", ["PostLateUpdate.ScriptRunDelayedDynamicFrameRate"] = "end of the frame", ["PostLateUpdate.TriggerEndOfFrameCallbacks"] = "end of the frame", ["PostLateUpdate.PresentAfterDraw"] = "showing the picture", ["PostLateUpdate.ShaderHandleErrors"] = "shaders", ["PreLateUpdate.ConstraintManagerUpdate"] = "constraints",
        };
        /// <summary>Of the frame that is just over: the steps that took long beyond what the named scripts in them took.</summary>
        internal static void Rest(StringBuilder s)
        {
            bool first = true; foreach (var p in _parts.OrderByDescending(p => p.now - p.known).Take(4)) { double ms = p.now - p.known; if (ms < 3) break; s.Append(first ? "; without a name: " : ", ").Append(Words.TryGetValue(p.name, out var w) ? w : p.name).Append(' ').Append(ms.ToString("0", CultureInfo.InvariantCulture)).Append(p.why); first = false; }
            double tidy = Tidying(); if (tidy >= 3) s.Append("; Unity says it tidied memory for ").Append(tidy.ToString("0", CultureInfo.InvariantCulture)).Append(" ms");
        }
        internal static void NextFrame() { foreach (var p in _parts) { p.now = p.known = 0; p.why = null; } if (_now != null && _at != 0) { _at0 = Stopwatch.GetTimestamp(); _now.ms += (_at0 - _at) * Tick; _at = _at0; _named = Hitches.Named; } }
        static long _at0;
        static void Before(ScriptableRenderContext c, Camera cam) { _camFrom = Stopwatch.GetTimestamp(); }
        static void After(ScriptableRenderContext c, Camera cam)
        {
            if (_camFrom == 0 || cam == null) return; int id = cam.GetInstanceID(); if (!_cams.TryGetValue(id, out var p)) { if (_cams.Count > 200) return; _cams[id] = p = new Part { name = cam.name }; }
            p.ms += (Stopwatch.GetTimestamp() - _camFrom) * Tick; p.n++; _camFrom = 0;
        }

        void Update()
        {
            _frames++; float now = Time.unscaledTime; if (now < _next) return; bool say = _next > 0 && _lines < Most && _frames > 30 && Town.Town.Ready && !UI.LoadingScreen.Up && (Application.isFocused || Always); _next = now + Every;
            if (say)
            {
                _lines++; var c = CultureInfo.InvariantCulture; var s = new StringBuilder(400); s.AppendFormat(c, "[Parts] of a frame, over {0} frames:", _frames);
                foreach (var p in _parts.OrderByDescending(p => p.ms).Take(14)) { double ms = p.ms / _frames; if (ms < 0.25) break; s.AppendFormat(c, " {0} {1:0.0},", p.name, ms); }
                s.Append(" | cameras:"); foreach (var p in _cams.Values.OrderByDescending(p => p.ms).Take(6)) { double ms = p.ms / _frames; if (ms < 0.1) break; s.AppendFormat(c, " {0} {1:0.0} ({2:0.0} a frame),", p.name, ms, p.n / (double)_frames); }
                s.Append(" | of the scripts:"); foreach (var p in Hitches.Sums.OrderByDescending(p => p.Value).Take(16)) { double ms = p.Value / _frames; if (ms < 0.08) break; s.AppendFormat(c, " {0} {1:0.00},", p.Key, ms); }
                if (Hitches.Weighed > 0) { s.Append(" | memory asked for, KB a frame:"); foreach (var p in Hitches.Asked.OrderByDescending(p => p.Value).Take(14)) { double kb = p.Value / 1024.0 / Hitches.Weighed; if (kb < 0.5) break; s.AppendFormat(c, " {0} {1:0.0},", p.Key, kb); } }
                s.Append(" |"); foreach (var k in _counts) s.Append(' ').Append(k.name.Replace(" Count", "")).Append(' ').Append(k.of.LastValue.ToString(c)).Append(',');
                Debug.Log(s.ToString().TrimEnd(',', ' ', '|'));
            }
            foreach (var p in _parts) { p.ms = 0; p.n = 0; } _cams.Clear(); Hitches.Sums.Clear(); Hitches.Asked.Clear(); Hitches.Weighed = 0; _frames = 0;
        }
    }
}
