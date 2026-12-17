using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.LowLevel;

namespace Together.AI
{
    // For checking (-tg-ai-cost): what a companion's copy of the game spends each frame on, before and after the city
    // stands, while she follows someone about. Every stage of Unity's frame is
    // timed, then every script's own per-frame work, by kind.
    public partial class AiAgent
    {
        static bool _costing;
        IEnumerator CostProbe()
        {
            if (_costing) yield break; _costing = true;
            Debug.Log("[Cost] waiting for the city");
            yield return Spend("before the city", 120);
            float t0 = Time.realtimeSinceStartup;
            while (!Town.Town.Ready && Time.realtimeSinceStartup - t0 < 240) yield return null;
            Debug.Log($"[Cost] the city stands: {Town.Town.Ready} ({Time.realtimeSinceStartup - t0:0} s)");
            yield return new WaitForSecondsRealtime(20);
            yield return Spend("the city standing, idle", 120);
            var who = People().FirstOrDefault();
            if (who != null) { _follow = who; _followFails = 0; _followPlanAt = 0; yield return new WaitForSecondsRealtime(5); yield return Spend("following " + who.name, 120); }
            yield return new WaitForSecondsRealtime(40);
            yield return Spend("a while later", 120);
            Debug.Log("[Cost] done");
        }

        static IEnumerator Spend(string when, int frames)
        {
            float a = Time.realtimeSinceStartup, worst = 0; int n = 0;
            while (n < frames && Time.realtimeSinceStartup - a < 40) { yield return null; n++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            float span = Time.realtimeSinceStartup - a;
            Debug.Log($"[Cost] == {when}: {n / span:0.0} frames a second, worst {worst * 1000:0} ms; {FindObjectsByType<Collider>(FindObjectsSortMode.None).Length} solids, {FindObjectsByType<Transform>(FindObjectsSortMode.None).Length} objects, {FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length} bodies");
            // the stages of a frame
            var was = PlayerLoop.GetCurrentPlayerLoop(); var loop = was; var sw = System.Diagnostics.Stopwatch.StartNew(); double last = 0; var took = new Dictionary<string, double>(); string now = "between frames";
            void Mark(string next) { double t = sw.Elapsed.TotalMilliseconds; took[now] = (took.TryGetValue(now, out var q) ? q : 0) + t - last; last = t; now = next; }
            loop.subSystemList = loop.subSystemList.Select(top =>
            {
                var inner = new List<PlayerLoopSystem>();
                foreach (var sub in top.subSystemList ?? new PlayerLoopSystem[0]) { string nm = top.type.Name + "." + sub.type.Name; inner.Add(new PlayerLoopSystem { type = typeof(AiAgent), updateDelegate = () => Mark(nm) }); inner.Add(sub); }
                inner.Add(new PlayerLoopSystem { type = typeof(AiAgent), updateDelegate = () => Mark("after " + top.type.Name) });
                top.subSystemList = inner.ToArray(); return top;
            }).ToArray();
            PlayerLoop.SetPlayerLoop(loop); yield return null; yield return null; took.Clear(); int m = 0; float fixedWas = Time.fixedTime; a = Time.realtimeSinceStartup;
            while (m < 30 && Time.realtimeSinceStartup - a < 15) { yield return null; m++; }
            PlayerLoop.SetPlayerLoop(was);
            Debug.Log($"[Cost]    physics steps in a frame: {(Time.fixedTime - fixedWas) / Time.fixedDeltaTime / m:0.0}");
            foreach (var kv in took.OrderByDescending(x => x.Value).Take(9)) if (kv.Value / m > 0.3) Debug.Log($"[Cost]    {kv.Value / m:0.0} ms  {kv.Key}");
            // the scripts: each one's work done once more, on the clock
            var all = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(x => x.isActiveAndEnabled && !(x is AiAgent)).GroupBy(x => x.GetType()).ToList(); var said = new List<(double ms, string s)>();
            foreach (var g in all) foreach (var what in new[] { "Update", "LateUpdate", "FixedUpdate" })
            {
                MethodInfo mi = null; for (var ty = g.Key; ty != null && ty != typeof(MonoBehaviour) && mi == null; ty = ty.BaseType) mi = ty.GetMethod(what, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, System.Type.EmptyTypes, null);
                if (mi == null) continue;
                double t = sw.Elapsed.TotalMilliseconds; int c = 0; foreach (var x in g) if (x != null) { c++; try { mi.Invoke(x, null); } catch { } }
                said.Add((sw.Elapsed.TotalMilliseconds - t, $"{g.Key.Name}.{what}, {c} of them"));
            }
            foreach (var x in said.OrderByDescending(x => x.ms).Take(12)) if (x.ms > 0.5) Debug.Log($"[Cost]    {x.ms:0.0} ms  {x.s}");
            foreach (var (nm, act) in new (string, System.Action)[] { ("SecretsTick", () => { One0()._secretsAt = 0; One0().SecretsTick(); }), ("Sense", () => One0().Sense()), ("LifeUpdate", () => One0().LifeUpdate()), ("Steer", () => One0().Steer()), ("Look", () => One0().Look()) })
            { double t = sw.Elapsed.TotalMilliseconds; try { act(); } catch { } t = sw.Elapsed.TotalMilliseconds - t; if (t > 0.5) Debug.Log($"[Cost]    {t:0.0} ms  her own {nm}"); }
        }
        static AiAgent One0() => Instance;
    }
}
