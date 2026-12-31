using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Animals;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-flytest [meters a second]: from the city over the villages with ten birds, the picture drawn as in the game (into a picture of
    /// its own when there is no window), and how long the frames took: the usual one, the slowest in a hundred, every halt. What each halt was
    /// spent on is in the log beside it ([Hitch]); with -tg-record in a development copy, everything (TogetherProfile.Read). Nothing of hers read or saved.</summary>
    public class FlyTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-flytest") >= 0;
        static float Arg(string name, float other) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : other; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Finds.TestFresh(); FirstPersonController me; while ((me = Media.Radio.LocalPlayer()) == null) yield return null; Net.NetGame.AutoWalkPaused = true; me.scripted = true; float t0 = Time.time; while (!Town.Town.Ready && Time.time - t0 < 200) yield return null; me.ConsoleFrozen = false;
            float speed = Arg("-tg-flytest", 45); int birds = (int)Arg("-tg-birds", 10); if (Application.isBatchMode && Camera.main != null) Camera.main.targetTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 4 };
            var home = me.transform.position; for (int i = 0; i < birds; i++) { var sp = Species.Get(i % 2 == 0 ? "raven" : "crow"); if (sp != null && Pets.One != null) Pets.One.Adopt(sp, 40 + i, home + Vector3.up * (1f + 0.1f * i), 0); }
            yield return new WaitForSeconds(4f); me.ConsoleFly = true; me.ConsoleFlySpeed = speed; me.Warp(home + Vector3.up * 70); yield return new WaitForSeconds(6f);
            var legs = new List<(string name, Vector2 to)> { ("a round over the city", new Vector2(-700, -500)), ("back over it", new Vector2(120, 60)) }; foreach (var n in new[] { "Goosegreen", "Halfway", "Mill Hollow", "Orchard Rise", "Stillmere" }) { var l = TownLays.All.FirstOrDefault(q => q.name == n); if (l != null) legs.Add(("to " + n, l.at)); } legs.Add(("to the mountain", new Vector2(3912, -112)));
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-record-later") >= 0) UnityEngine.Profiling.Profiler.enabled = true; var all = new List<float>(); int halts = 0;
            foreach (var (name, to) in legs)
            {
                Hitches.Frames.Clear(); Hitches.Keep = true; float t1 = Time.realtimeSinceStartup; var from = me.transform.position; int was = Hitches.Count;
                while (Time.realtimeSinceStartup - t1 < 150)
                {
                    var p = me.transform.position; var d = new Vector2(to.x - p.x, to.y - p.z); if (d.magnitude < 40) break; d.Normalize(); float high = 0; for (int k = 0; k <= 4; k++) high = Mathf.Max(high, BigLand.At(p.x + d.x * k * 40, p.z + d.y * k * 40)); me.SetLook(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, Mathf.Clamp(Mathf.Atan2(p.y - (high + 48), 90) * Mathf.Rad2Deg, -60, 60)); Controls.Press("forward"); yield return null;
                }
                Hitches.Keep = false; var f = Hitches.Frames.ToList(); all.AddRange(f); f.Sort(); int slow = f.Count(x => x > 42); halts += slow; if (f.Count > 0) Debug.Log($"[FlyTest] {name}: {(me.transform.position - from).magnitude / Mathf.Max(0.1f, Time.realtimeSinceStartup - t1):0} m/s, {f.Count} frames; the middle one {f[f.Count / 2]:0.0} ms, one in a hundred over {f[(int)(f.Count * 0.99f)]:0}, the worst {f[f.Count - 1]:0}; {slow} over 42 ms, together {f.Where(x => x > 42).Sum():0} ms");
            }
            all.Sort(); Debug.Log($"[FlyTest] done: {all.Count} frames, the middle one {all[all.Count / 2]:0.0} ms, one in a hundred over {all[(int)(all.Count * 0.99f)]:0}, one in a thousand over {all[(int)(all.Count * 0.999f)]:0}, the worst {all[all.Count - 1]:0}; {halts} over 42 ms"); UnityEngine.Profiling.Profiler.enabled = false;
        }
    }
}
