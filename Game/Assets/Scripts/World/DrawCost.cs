using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Together.Build;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace Together.World
{
    /// <summary>-tg-drawcost [part,part]: what a frame's drawing is made of, at a few places: how many calls and how long the camera takes as it is,
    /// and without each kind of thing and each pass in turn; and which scripts cost the most. A silent copy that draws into a picture of its own
    /// (never while the game is being played: see Art/overhaul/test_drawcost.sh). Nothing of the player's is read or saved.</summary>
    public sealed class DrawCost : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-drawcost") >= 0;
        static readonly string Part = ((Func<string>)(() => { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-drawcost"); return i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("-") ? "," + a[i + 1] + "," : ""; }))();
        static bool Only(string p) => Part == "" || Part.Contains("," + p + ",");
        static readonly double Tick = 1000.0 / Stopwatch.Frequency; static readonly CultureInfo C = CultureInfo.InvariantCulture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { if (!Asked) return; var g = new GameObject("Draw cost"); DontDestroyOnLoad(g); g.AddComponent<DrawCost>(); }

        // ------------------------------------------------------------------ measuring

        long _from; double _cam, _others; int _camN; Camera _main;
        readonly Dictionary<string, ProfilerRecorder> _count = new Dictionary<string, ProfilerRecorder>();
        static readonly string[] Counted = { "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count", "Batches Count" };
        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After;
            foreach (var n in Counted) { var r = ProfilerRecorder.StartNew(ProfilerCategory.Render, n); if (r.Valid) _count[n] = r; }
        }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; foreach (var r in _count.Values) r.Dispose(); }
        void Before(ScriptableRenderContext c, Camera cam) { _from = Stopwatch.GetTimestamp(); }
        void After(ScriptableRenderContext c, Camera cam) { double ms = (Stopwatch.GetTimestamp() - _from) * Tick; if (cam == _main) { _cam += ms; _camN++; } else _others += ms; }

        struct Got { public double frame, cam, others, draw, card, main; public double calls, sets, tris, casters; public float busy; }
        Got _got; readonly FrameTiming[] _t = new FrameTiming[40];
        IEnumerator Measure(int frames = 40, int settle = 8)
        {
            for (int i = 0; i < settle; i++) yield return null;
            Busy(); _cam = _others = 0; _camN = 0; var g = new Got(); long a = Stopwatch.GetTimestamp();
            for (int i = 0; i < frames; i++)
            {
                yield return null; FrameTimingManager.CaptureFrameTimings();
                g.calls += V("Draw Calls Count"); g.sets += V("SetPass Calls Count"); g.tris += V("Triangles Count"); g.casters += V("Shadow Casters Count");
            }
            g.frame = (Stopwatch.GetTimestamp() - a) * Tick / frames; g.cam = _cam / Math.Max(1, _camN); g.others = _others / frames; g.calls /= frames; g.sets /= frames; g.tris /= frames; g.casters /= frames;
            uint n = FrameTimingManager.GetLatestTimings((uint)Math.Min(frames, _t.Length), _t); for (int i = 0; i < n; i++) { g.main += _t[i].cpuMainThreadFrameTime; g.draw += _t[i].cpuRenderThreadFrameTime; g.card += _t[i].gpuFrameTime; }
            g.busy = Busy(); if (n > 0) { g.main /= n; g.draw /= n; g.card /= n; } _got = g;
        }
        double V(string n) => _count.TryGetValue(n, out var r) ? r.LastValue : 0;
        static string Say(Got g) => string.Format(C, "frame {0:0.0} ms (main {1:0.0}, drawing thread {2:0.0}, card {3:0.0}), camera {4:0.0} + others {5:0.0}; {6:0} calls, {7:0} sets, {8:0.00} M triangles, {9:0} casters; the computer {10:0}% busy, {11:0} s in", g.frame, g.main, g.draw, g.card, g.cam, g.others, g.calls, g.sets, g.tris / 1e6, g.casters, g.busy, Time.realtimeSinceStartup);
        static string Less(Got a, Got b) => string.Format(C, "camera {0:+0.0;-0.0} ms, frame {1:+0.0;-0.0}, card {2:+0.0;-0.0}, {3:+0;-0} calls, {4:+0;-0} sets, {5:+0.00;-0.00} M", b.cam - a.cam, b.frame - a.frame, b.card - a.card, b.calls - a.calls, b.sets - a.sets, (b.tris - a.tris) / 1e6);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        long _idle, _all; float Busy() { try { GetSystemTimes(out long i, out long k, out long u); long all = k + u; float b = all > _all ? 1f - (i - _idle) / (float)(all - _all) : 0; _idle = i; _all = all; return b * 100f; } catch { return -1; } }
        static void Tell(string s) => Debug.Log("[DrawCost] " + s);

        // ------------------------------------------------------------------ the kinds of things

        static string Clean(string n) { var s = new StringBuilder(); foreach (char c in n) { if (char.IsDigit(c) || c == '(') break; s.Append(c); } return s.ToString().Trim(' ', '_', '-', '.', ':', ','); }
        /// <summary>Which kind of thing a renderer is: the two topmost names over it.</summary>
        static string Kind(Renderer r)
        {
            var t = r.transform; Transform top = t, second = t; while (top.parent != null) { second = top; top = top.parent; }
            string a = Clean(top.name), b = second == top || second == t && r.transform.parent == top && top.childCount > 60 ? "" : Clean(second.name); if (r is SkinnedMeshRenderer) b += " (skinned)"; else if (!(r is MeshRenderer)) b += " (" + r.GetType().Name + ")";
            return b == "" ? a : a + "/" + b;
        }

        sealed class Group { public string name; public readonly List<Renderer> all = new List<Renderer>(); public int seen, parts, shadow, block, batched, lit; public double tris; public readonly HashSet<Material> mats = new HashSet<Material>(); public readonly HashSet<Mesh> meshes = new HashSet<Mesh>(); public readonly HashSet<string> shaders = new HashSet<string>(); }
        List<Group> Groups(Camera cam, bool say, string place)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam); var by = new Dictionary<string, Group>(); int all = 0, on = 0;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                all++; if (!r.enabled || r.forceRenderingOff) continue; on++; if (!r.isVisible) continue; string k = Kind(r); if (!by.TryGetValue(k, out var g)) by[k] = g = new Group { name = k }; g.all.Add(r);
                bool seen = GeometryUtility.TestPlanesAABB(planes, r.bounds); if (seen) g.seen++; var ms = r.sharedMaterials; g.parts += ms.Length; foreach (var m in ms) if (m != null) { g.mats.Add(m); g.shaders.Add(m.shader.name); }
                if (r.shadowCastingMode != ShadowCastingMode.Off) g.shadow += ms.Length; if (r.HasPropertyBlock()) g.block++; if (r.isPartOfStaticBatch) g.batched++; if (r.lightmapIndex >= 0 && r.lightmapIndex < 65534) g.lit++;
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; if (mesh != null) { g.meshes.Add(mesh); for (int i = 0; i < mesh.subMeshCount; i++) g.tris += mesh.GetIndexCount(i) / 3; }
            }
            var list = by.Values.OrderByDescending(g => g.parts).ToList(); if (!say) return list;
            Tell($"{place}: {all} renderers stand, {on} on, {list.Sum(g => g.all.Count)} drawn by some camera or shadow");
            foreach (var g in list.Take(45)) Tell(string.Format(C, "{0}:   {1}: {2} drawn ({3} in view), {4} parts, {5} of them cast; {6:0} K triangles; {7} materials, {8} meshes; own block {9}, batched {10}, lightmapped {11}; {12}", place, g.name, g.all.Count, g.seen, g.parts, g.shadow, g.tris / 1000, g.mats.Count, g.meshes.Count, g.block, g.batched, g.lit, string.Join(" ", g.shaders.Take(4))));
            return list;
        }

        // ------------------------------------------------------------------ the run

        void Update() { AudioListener.volume = 0f; }
        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Player.FirstPersonController me; while ((me = Media.Radio.LocalPlayer()) == null) yield return null; Net.NetGame.AutoWalkPaused = true; me.scripted = true;
            while (!Town.Town.Ready || UI.LoadingScreen.Up) yield return null; DayCycle.TestMinute = 49f; _main = Camera.main; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            if (Application.isBatchMode) _main.targetTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 4 };
            if (Part.Contains(",early,")) for (int k = 0; k < 12; k++) { yield return new WaitForSeconds(k == 0 ? 2f : 6f); yield return Measure(60, 0); Tell($"early {k}: {Say(_got)}"); if (Debug.isDebugBuild && (k == 0 || k == 3)) yield return Record("early" + k); }
            yield return new WaitForSeconds(Part.Contains(",late,") ? 240f : 20f); var home = me.transform.position; float yaw = me.Yaw; Tell($"home at {home}; {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.renderingThreadingMode}, development {Debug.isDebugBuild}");
            Vector3 door = home, outward = Vector3.forward; Cooking.Kitchen.FrontDoor(out door, out outward);
            var places = new List<(string name, Vector3 at, float yaw)> { ("home", home, yaw), ("home2", home, yaw + 180), ("front", door + outward * 14f, Quaternion.LookRotation(-outward).eulerAngles.y), ("grass", new Vector3(0, 0, -150), 0), ("town", new Vector3(-300, 0, -200), 45) };
            foreach (var (name, at, y) in places)
            {
                if (!Only(name) && Part.Split(',').Any(p => places.Any(q => q.name == p))) continue;
                var to = at; if (name != "home" && name != "home2") to = Down(at); me.Warp(to + Vector3.up * 0.1f); me.SetLook(y, 2f); yield return new WaitForSeconds(6f); me.SetLook(y, 2f); yield return new WaitForSeconds(2f);
                yield return Measure(80); var b = _got; Tell($"{name} at {me.transform.position} looking {y:0}: {Say(b)}"); if (Part.Contains(",markers,") && Debug.isDebugBuild) yield return Markers(name);
                if (Only("groups") || Only("list")) { var groups = Groups(_main, true, name); if (Only("groups")) yield return Without(name, groups); }
                if (Debug.isDebugBuild && Part.Contains(",record,")) yield return Record(name);
                if (Only("passes")) yield return Passes(name);
                if (Only("scripts")) yield return Scripts(name);
            }
            Tell("done");
        }
        static Vector3 Down(Vector3 p) => Physics.Raycast(new Vector3(p.x, 400f, p.z), Vector3.down, out var h, 800f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;

        IEnumerator Without(string place, List<Group> groups)
        {
            yield return Measure(); var a = _got; var said = new List<(double by, string s)>();
            foreach (var g in groups.Take(26))
            {
                foreach (var r in g.all) if (r != null) r.forceRenderingOff = true; yield return Measure(24, 5); said.Add((_got.calls - a.calls, $"{place}: without {g.name}: {Less(a, _got)}")); foreach (var r in g.all) if (r != null) r.forceRenderingOff = false;
            }
            foreach (var x in said.OrderBy(x => x.by)) Tell(x.s);
            yield return Measure(24, 5); Tell($"{place}: everything back: {Less(a, _got)}");
            foreach (var g in groups) foreach (var r in g.all) if (r != null) r.forceRenderingOff = true; yield return Measure(24, 5); Tell($"{place}: without all of these: {Say(_got)}"); foreach (var g in groups) foreach (var r in g.all) if (r != null) r.forceRenderingOff = false;
        }

        IEnumerator Passes(string place)
        {
            yield return Measure(); var a = _got; var sun = RenderSettings.sun; var was = sun != null ? sun.shadows : LightShadows.None; var data = _main.GetUniversalAdditionalCameraData(); var pipe = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            if (sun != null) { sun.shadows = LightShadows.None; yield return Measure(24, 5); Tell($"{place}: without the sun's shadows: {Less(a, _got)}"); sun.shadows = was; }
            float far = pipe.shadowDistance; foreach (var d in new[] { 90f, 40f }) { pipe.shadowDistance = d; yield return Measure(24, 5); Tell($"{place}: shadows to {d:0} m: {Less(a, _got)}"); } pipe.shadowDistance = far;
            var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l != sun && l.isActiveAndEnabled && l.shadows != LightShadows.None).Select(l => (l, l.shadows)).ToList(); foreach (var (l, _) in lamps) l.shadows = LightShadows.None; yield return Measure(24, 5); Tell($"{place}: without {lamps.Count} lamps' shadows: {Less(a, _got)}"); foreach (var (l, s) in lamps) if (l != null) l.shadows = s;
            var feats = Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>().Where(f => f.isActive).ToList(); foreach (var f in feats) { f.SetActive(false); yield return Measure(24, 5); Tell($"{place}: without {f.name}: {Less(a, _got)}"); f.SetActive(true); }
            foreach (var f in feats) f.SetActive(false); yield return Measure(24, 5); Tell($"{place}: without all of {feats.Count} features: {Less(a, _got)}"); foreach (var f in feats) f.SetActive(true);
            bool post = data.renderPostProcessing; data.renderPostProcessing = false; yield return Measure(24, 5); Tell($"{place}: without the grade: {Less(a, _got)}"); data.renderPostProcessing = post;
            // what draws by itself, without renderers: each kind of script that is switched off, the drawing it does goes
            foreach (var n in new[] { "Grass", "Meadow", "Flora", "Forest", "Air", "Clouds", "Sways", "TownThings", "TownSmoke", "Gather", "Flocks", "Vistas", "Mirrors", "FarWays", "BigWater", "Water", "Weather", "SkyTown", "SeaTown", "Crossings" })
            {
                var on = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.GetType().Name == n && m.isActiveAndEnabled && m.GetType().Namespace != null && m.GetType().Namespace.StartsWith("Together")).ToList(); if (on.Count == 0) continue;
                foreach (var m in on) m.enabled = false; yield return Measure(24, 5); Tell($"{place}: with {on.Count} {n} standing still: {Less(a, _got)}"); foreach (var m in on) if (m != null) m.enabled = true;
            }
            yield return Measure(24, 5); Tell($"{place}: everything back: {Less(a, _got)}");
        }

        /// <summary>Every script's own work once more, on the clock, three frames' worth (the smallest counts).</summary>
        IEnumerator Scripts(string place)
        {
            var best = new Dictionary<string, (double ms, int n)>();
            for (int round = 0; round < 3; round++)
            {
                yield return null; yield return new WaitForEndOfFrame();
                foreach (var g in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(x => x.isActiveAndEnabled && x != this).GroupBy(x => x.GetType())) foreach (var what in new[] { "Update", "LateUpdate", "FixedUpdate" })
                {
                    MethodInfo mi = null; for (var ty = g.Key; ty != null && ty != typeof(MonoBehaviour) && mi == null; ty = ty.BaseType) mi = ty.GetMethod(what, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null); if (mi == null) continue;
                    long t = Stopwatch.GetTimestamp(); int n = 0; foreach (var x in g) if (x != null) { n++; try { mi.Invoke(x, null); } catch { } } double ms = (Stopwatch.GetTimestamp() - t) * Tick; string k = g.Key.Name + "." + what; if (!best.TryGetValue(k, out var b) || ms < b.ms) best[k] = (ms, n);
                }
            }
            Tell($"{place}: scripts together {best.Values.Sum(b => b.ms):0.0} ms: " + string.Join(", ", best.OrderByDescending(b => b.Value.ms).Take(28).Where(b => b.Value.ms > 0.04).Select(b => string.Format(C, "{0} {1:0.00} ({2})", b.Key, b.Value.ms, b.Value.n))));
        }

        /// <summary>In a development copy: everything Unity marks, for 60 frames, into a file beside the log (read by Art/overhaul/profile).</summary>
        IEnumerator Record(string place)
        {
            string log = Application.consoleLogPath; UnityEngine.Profiling.Profiler.maxUsedMemory = 1024 * 1024 * 1024; UnityEngine.Profiling.Profiler.logFile = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(log), place + ".raw"); UnityEngine.Profiling.Profiler.enableBinaryLog = true; UnityEngine.Profiling.Profiler.enabled = true;
            for (int i = 0; i < 60; i++) yield return null; UnityEngine.Profiling.Profiler.enabled = false; UnityEngine.Profiling.Profiler.enableBinaryLog = false; UnityEngine.Profiling.Profiler.logFile = ""; yield return null; Tell(place + ": recorded");
        }

        /// <summary>In a development copy: every one of Unity's own marks, what it takes a frame on the main thread (with all that is under it).</summary>
        IEnumerator Markers(string place)
        {
            var handles = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(handles); var on = new List<(string name, ProfilerRecorder r)>();
            foreach (var h in handles) { var d = ProfilerRecorderHandle.GetDescription(h); if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue; on.Add((d.Name, new ProfilerRecorder(h, 1, ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.KeepAliveDuringDomainReload | ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread))); }
            var sum = new double[on.Count]; for (int i = 0; i < 5; i++) yield return null; const int N = 40; for (int i = 0; i < N; i++) { yield return null; for (int k = 0; k < on.Count; k++) sum[k] += on[k].r.LastValue; }
            Tell($"{place}: marks: " + string.Join(", ", Enumerable.Range(0, on.Count).OrderByDescending(k => sum[k]).Take(110).Where(k => sum[k] / N > 6e4).Select(k => string.Format(C, "{0} {1:0.00}", on[k].name, sum[k] / N / 1e6)))); foreach (var x in on) x.r.Dispose();
        }
    }
}
