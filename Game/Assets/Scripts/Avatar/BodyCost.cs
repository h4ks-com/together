using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>-tg-bodycost (with -tg-avatar a model): twelve people of that model, a third of them standing, a third walking and turning, a third sitting, near, some way off and far off; what the working out
    /// of their bodies costs a frame, together, and what it leaves for the garbage collector. Silent, nothing saved.</summary>
    public sealed class BodyCost : MonoBehaviour
    {
        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Application.targetFrameRate = 60; yield return new WaitForSeconds(9f); var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true;
            var args = System.Environment.GetCommandLineArgs(); int at = System.Array.IndexOf(args, "-tg-avatar"); if (me == null || at < 0 || at + 1 >= args.Length || !System.IO.File.Exists(args[at + 1])) { Debug.Log("[BodyCost] done: no model given"); yield break; }
            var load = AvatarBody.LoadAsync(System.IO.File.ReadAllBytes(args[at + 1]), "cost", AvatarBody.Whose.Mine); while (!load.IsCompleted) yield return null; if (load.IsFaulted) { Debug.Log("[BodyCost] done: " + load.Exception); yield break; }
            var pattern = load.Result; pattern.KeepAsPattern(); var all = new List<AvatarBody>(); var cam = Camera.main; for (int i = 0; i < 12; i++) { var holder = new GameObject("cost " + i).transform; var b = pattern.Copy("cost " + i); b.transform.SetParent(holder, false); b.transform.localPosition = Vector3.zero; all.Add(b); }
            var o = me.transform.position; var way = Vector3.ProjectOnPlane(cam != null ? cam.transform.forward : Vector3.forward, Vector3.up).normalized; var side = Vector3.Cross(Vector3.up, way);
            foreach (float far in new[] { 5f, 33f, 60f })
            {
                float t = 0f; int n = 0; double worst = 0, sum = 0; long rubbish = 0; var each = new List<double>();
                while (n < 420)
                {
                    float dt = Time.deltaTime; t += dt; for (int i = 0; i < 12; i++)
                    {
                        var h = all[i].transform.parent; var mid = o + way * (far + i / 4 * 1.6f) + side * ((i % 4 - 1.5f) * 1.7f); all[i].stepTurns = true; int does = i % 3;
                        if (does == 1) { float a = t * 1.6f + i; h.SetPositionAndRotation(mid + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.8f, Quaternion.Euler(0, a * Mathf.Rad2Deg + 90f, 0)); all[i].speed = 1.28f; }
                        else { h.position = mid + (does == 2 ? Vector3.up * 0.45f : Vector3.zero); all[i].speed = 0f; all[i].seated = does == 2; }
                    }
                    if (n == 60) { AvatarBody.Took = 0; AvatarBody.Timed = true; sum = worst = 0; }
                    long before = System.GC.GetAllocatedBytesForCurrentThread(); yield return new WaitForEndOfFrame(); rubbish = System.GC.GetAllocatedBytesForCurrentThread() - before;
                    if (n > 60) { double ms = AvatarBody.Took * 1000.0 / System.Diagnostics.Stopwatch.Frequency; sum += ms; worst = System.Math.Max(worst, ms); each.Add(ms); } AvatarBody.Took = 0; n++; yield return null;
                }
                AvatarBody.Timed = false; each.Sort(); Debug.Log($"[BodyCost] twelve people {far:0} m off: {sum / each.Count:0.00} ms a frame together, half of the frames under {each[each.Count / 2]:0.00}, the worst {worst:0.00}; the whole last frame left {rubbish} bytes");
            }
            Debug.Log("[BodyCost] done");
        }
    }
}
