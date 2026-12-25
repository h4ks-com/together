using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-editcosttest: two tall town buildings opened up, and what the floor plan tools cost in one of them
    /// (her report of 2026-12-22: "I've opened up two buildings, made them tall, and the lag is unbearable. trying to
    /// drag a lift makes the game unresponsive"). Silent, nothing saved.</summary>
    public class EditCostTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-editcosttest") >= 0 ? "on" : null;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while ((!Town.Ready || Media.Radio.LocalPlayer() == null) && Time.realtimeSinceStartup - t0 < 180 || Time.realtimeSinceStartup - t0 < 14) yield return null;
            if (!Town.Ready) { Debug.Log("[EditCost] done: the island never stood"); yield break; }
            var t = Town.One; var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            var picks = t.Plan.buildings.Where(x => !x.Open && x.floors >= 7 && Opened.Shells(x, t.Hidden(x)) != null).OrderBy(x => (x.Centre - PlanDoc.Plan(me.transform.position)).magnitude).Take(2).ToList();
            if (picks.Count < 2) picks = t.Plan.buildings.Where(x => !x.Open && x.floors >= 5 && Opened.Shells(x, t.Hidden(x)) != null).OrderByDescending(x => x.floors).Take(2).ToList();
            string site = null;
            foreach (var pick in picks)
            {
                var front = pick.Centre + pick.Out * (pick.D / 2 + 2.5f);
                if (site == null) { me.Warp(PlanDoc.World(front.x, front.y, t.Land.At(front) + 0.3f)); yield return new WaitForSeconds(3f); }
                var b = pick.Copy(); b.name = Opened.NameFor(b, t.Plan); b.inside = Opened.Shells(b, t.Hidden(b));
                var w = System.Diagnostics.Stopwatch.StartNew(); bool ok = TownEdits.Commit(TownEdits.With(pick.id, b));
                Debug.Log($"[EditCost] opened {pick.style} building {pick.id}, {pick.floors} stories, {pick.W:0} x {pick.D:0} m ({(ok ? "ok" : "REFUSED")}): {w.Elapsed.TotalMilliseconds:0} ms");
                yield return new WaitForSeconds(4f);
                site = site ?? "town:" + pick.id;
            }
            if (site == null) { Debug.Log("[EditCost] done: no building to open"); yield break; }
            yield return BuildMode.Instance.TestEditCost(site, (what, ms) => Debug.Log(ms < 0 ? $"[EditCost] {what}" : $"[EditCost] {ms,8:0.0} ms  {what}"));
            Debug.Log("[EditCost] done");
        }
    }
}
