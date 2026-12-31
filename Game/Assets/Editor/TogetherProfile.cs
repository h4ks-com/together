using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

/// <summary>Reads what a development copy of the game recorded of itself (-tg-record &lt;file&gt;, see Hitches) and says of its slowest frames what
/// took the time: on the main thread, and on the one that draws. Unity.exe -batchmode -executeMethod TogetherProfile.Read -tg-raw &lt;file&gt; [-tg-over 30]</summary>
public static class TogetherProfile
{
    static string Arg(string name, string other) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : other; }

    public static void Read()
    {
        string file = Arg("-tg-raw", null); float over = float.Parse(Arg("-tg-over", "30"), System.Globalization.CultureInfo.InvariantCulture); ProfilerDriver.LoadProfile(file, false); int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex; Debug.Log($"[Profile] {file}: frames {first} to {last}");
        var times = new List<(int frame, float ms)>(); for (int f = Mathf.Max(0, first); f <= last; f++) using (var v = ProfilerDriver.GetRawFrameDataView(f, 0)) if (v.valid) times.Add((f, v.frameTimeMs)); if (times.Count == 0) { Debug.Log("[Profile] nothing in it"); return; }
        var sorted = times.Select(t => t.ms).OrderBy(t => t).ToList(); Debug.Log($"[Profile] {times.Count} frames: middle {sorted[sorted.Count / 2]:0.0} ms, one in twenty over {sorted[(int)(sorted.Count * 0.95f)]:0.0}, one in a hundred over {sorted[(int)(sorted.Count * 0.99f)]:0.0}, worst {sorted[sorted.Count - 1]:0.0}; {times.Count(t => t.ms > over)} over {over:0}");
        var all = new Dictionary<string, (double ms, int frames)>(); int told = 0;
        foreach (var (frame, ms) in times.Where(t => t.ms > over).OrderByDescending(t => t.ms))
        {
            var s = new StringBuilder(); s.Append($"[Profile] frame {frame}: {ms:0.0} ms");
            for (int th = 0; th < 200; th++)
            {
                using var v = ProfilerDriver.GetRawFrameDataView(frame, th); if (!v.valid) break; bool main = th == 0, draws = v.threadName == "Render Thread" || v.threadName.StartsWith("GfxDevice") || v.threadName.Contains("RenderThread") || v.threadName.Contains("Submission"); if (!main && !draws) continue;
                var own = new Dictionary<string, (float ms, int n)>(); var path = new Dictionary<string, float>(); int i = 0; while (i < v.sampleCount) i = Walk(v, i, "", own, path, 0);
                var top = own.Where(o => o.Value.ms > 0.8f && !Waits(o.Key)).OrderByDescending(o => o.Value.ms).Take(main ? 9 : 5).ToList(); if (top.Count == 0) continue;
                if (told < 60) s.Append($"\n    {(main ? "main" : v.threadName)}: {string.Join(", ", top.Select(o => $"{o.Key} {o.Value.ms:0.0}{(o.Value.n > 1 ? " (" + o.Value.n + "x)" : "")}"))}"); if (main && told < 60) s.Append($"\n      by whom: {string.Join(" | ", path.Where(p => p.Value > ms * 0.12f && p.Value > 4).OrderByDescending(p => p.Value).Take(7).Select(p => $"{p.Key} {p.Value:0.0}"))}");
                foreach (var o in own) if (o.Value.ms > 0.5f && !Waits(o.Key)) { string k = (main ? "" : "[" + v.threadName + "] ") + o.Key; all.TryGetValue(k, out var a); all[k] = (a.ms + o.Value.ms, a.frames + 1); }
            }
            if (told++ < 60) Debug.Log(s.ToString());
        }
        Debug.Log("[Profile] all slow frames together: " + string.Join("; ", all.OrderByDescending(a => a.Value.ms).Take(45).Select(a => $"{a.Key} {a.Value.ms:0} ms in {a.Value.frames}")));
    }
    static bool Waits(string n) => n.StartsWith("Gfx.WaitFor") || n.StartsWith("WaitFor") || n == "Idle" || n.StartsWith("Semaphore.Wait") || n == "EditorLoop" || n.StartsWith("GfxDeviceD3D12.WaitFor") || n.StartsWith("Gfx.PresentFrame");
    /// <summary>One sample with all under it: what it took itself goes by its name, what it took with all under it by its way down.</summary>
    static int Walk(RawFrameDataView v, int i, string way, Dictionary<string, (float, int)> own, Dictionary<string, float> path, int deep)
    {
        string n = v.GetSampleName(i); float ms = v.GetSampleTimeMs(i), under = 0; int kids = v.GetSampleChildrenCount(i), at = i + 1; string here = deep < 1 || n == "PlayerLoop" ? "" : (way.Length > 0 ? way + " > " : "") + n; for (int k = 0; k < kids; k++) { under += v.GetSampleTimeMs(at); at = Walk(v, at, here.Length > 160 ? way : here, own, path, deep + 1); }
        own.TryGetValue(n, out var o); own[n] = (o.Item1 + Mathf.Max(0, ms - under), o.Item2 + 1); if (here.Length > 0 && ms > 3) { path.TryGetValue(here, out float p); path[here] = p + ms; } return at;
    }
}
