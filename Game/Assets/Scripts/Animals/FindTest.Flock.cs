using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>-tg-findtest flock: my birds in the air with me, far and fast over the land, with the game stopping for
    /// a moment now and then as it does when a new stretch of land comes up. How far each is from me every frame, how
    /// often one is put somewhere else, how often one is left behind.</summary>
    public partial class FindTest
    {
        IEnumerator Flock(Vector3 front)
        {
            var me = _me; var pets = Pets.One; Wildlife.OnlyPut = true; if (Wildlife.One != null) Wildlife.One.Clear();
            float tw = Time.time + 150f; while (!Together.Town.Town.Ready && Time.time < tw) yield return null;
            me.Warp(front + Vector3.up * 0.05f); yield return new WaitForSeconds(1f);
            string[] kinds = { "raven", "crow", "raven", "crow", "raven", "crow", "raven", "crow", "raven", "crow", "duck", "corgi" };
            for (int i = 0; i < kinds.Length; i++) { var sp = Species.Get(kinds[i]); if (sp != null) pets.Adopt(sp, 40 + i, front + Vector3.up * (1f + 0.1f * i), 0); }
            yield return new WaitForSeconds(4f);
            foreach (var (speed, stops, wait) in new[] { (12f, false, 8f), (51f, false, 14f), (51f, true, 22f), (90f, true, 12f) })
            {
                var start = PlanDoc.World(-900f, 700f, 0f) + Vector3.up * 330f; me.Warp(start); me.SetLook(140f, 0f); me.ConsoleFly = true; me.ConsoleFlySpeed = speed;
                yield return new WaitForSeconds(3f);
                var last = new Dictionary<Pets.Pet, Vector3>(); var mine = Pets.Mine.Where(p => p.body != null).ToList(); float t0 = Time.time, worst = 0, sum = 0, slow = 0, rough = 0; int n = 0, put = 0, left = 0, held = 0; string who = "";
                var gone = new HashSet<Pets.Pet>(); float nextStop = Time.time + 5f; var from = me.transform.position; var wasOff = new Dictionary<Pets.Pet, Vector3>();
                while (Time.time - t0 < wait)
                {
                    Controls.Press("forward");
                    if (stops && Time.time > nextStop) { nextStop = Time.time + 2.3f; System.Threading.Thread.Sleep(280); held++; }
                    yield return new WaitForEndOfFrame();
                    float dt = Mathf.Max(Time.deltaTime, 1e-4f); if (dt > 0.1f) slow++;
                    if (Time.time - t0 < 3f) { foreach (var p in mine) { last[p] = p.body.transform.position; wasOff[p] = p.body.transform.position - me.transform.position; } continue; }
                    foreach (var p in mine)
                    {
                        var at = p.body.transform.position; float d = Vector3.Distance(at, me.HeadPoint); sum += d; n++;
                        if (d > worst) { worst = d; who = p.species; }
                        var off = at - me.transform.position; float jump = Vector3.Distance(off, wasOff[p]); wasOff[p] = off; rough = Mathf.Max(rough, jump / Mathf.Max(dt, 1f / 60f));
                        if (jump > 20f) put++;
                        if (d > 10f) { if (gone.Add(p)) left++; } else if (d < 7f) gone.Remove(p);
                    }
                }
                float real = Vector3.Distance(from, me.transform.position) / (Time.time - t0);
                Say(left == 0 && put == 0 && worst < 10f, $"flying at {real:0} m/s{(stops ? $" with {held} short stops ({slow} slow frames)" : "")}: {mine.Count} pets, {sum / Mathf.Max(1, n):0.0} m from me on average, furthest {worst:0.0} m ({who}); left behind {left} times, put back {put} times; the most one moves against me {rough:0} m/s");
            }
            // coming to a stop, a sharp turn, and down again
            me.ConsoleFlySpeed = 40f; float w2 = 0, tt = Time.time; while (Time.time - tt < 9f) { me.SetLook(140f + 160f * Mathf.Sin((Time.time - tt) * 1.4f), 0); Controls.Press("forward"); yield return new WaitForEndOfFrame(); if (Time.time - tt > 1f) foreach (var p in Pets.Mine) if (p.body != null) w2 = Mathf.Max(w2, Vector3.Distance(p.body.transform.position, me.HeadPoint)); }
            Say(w2 < 12f, $"swinging from side to side at 40 m/s: none further off than {w2:0.0} m");
            tt = Time.time; w2 = 0; while (Time.time - tt < 4f) { yield return new WaitForEndOfFrame(); if (Time.time - tt > 0.1f) foreach (var p in Pets.Mine) if (p.body != null) w2 = Mathf.Max(w2, Vector3.Distance(p.body.transform.position, me.HeadPoint)); }
            Say(w2 < 14f, $"stopping dead from 40 m/s: none further off than {w2:0.0} m");
            me.ConsoleFly = false; me.Warp(front + Vector3.up * 0.05f); yield return new WaitForSeconds(5f);
            Say(Pets.Mine.All(p => p.body != null && Vector3.Distance(p.body.transform.position, me.HeadPoint) < 14f), "back on the ground they are all with me");
            Debug.Log($"[FindTest] done: {(_bad == 0 ? "everything as it should be" : _bad + " wrong")}");
        }
    }
}
