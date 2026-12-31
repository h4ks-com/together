using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-housetest: along the canals, silent: the houses come up at every distance, their shops have goods and names, nobody
    /// is stuck on a stoop, no neighbours alike, and how long it all takes. With -tg-gentle it draws few frames (somebody is playing).</summary>
    public class HouseTest : MonoBehaviour
    {
        int _bad, _errors; readonly HashSet<string> _said = new HashSet<string>();
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[HouseTest] " + (ok ? "ok: " : "WRONG: ") + what); }
        static bool Arg(string a) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), a) >= 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin() { if (Arg("-tg-housetest")) new GameObject("House test").AddComponent<HouseTest>(); }
        void Heard(string a, string b, LogType t) { if (t == LogType.Log || a.StartsWith("[HouseTest]")) return; bool mine = a.Contains("[Town]") || a.Contains("[Street] no model") || b.Contains("Together.Town"); if (t == LogType.Warning && !mine) return; _errors++; string s = a.Length > 160 ? a.Substring(0, 160) : a; if (_said.Add(s) && _said.Count < 14) Debug.Log($"[HouseTest] heard ({t}): {s} | {b.Split('\n').FirstOrDefault(x => x.Contains("Together."))}"); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Application.logMessageReceived += Heard; float t0 = Time.realtimeSinceStartup; bool gentle = Arg("-tg-gentle"); while (!Town.Ready || Media.Radio.LocalPlayer() == null || Time.realtimeSinceStartup - t0 < 14) yield return null;
            var t = Town.One; var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true; if (gentle) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = 15; }
            var canal = t.Plan.buildings.Where(b => b.style == TownPlan.Style.canal).ToList();
            // neighbours
            int pairs = 0, same = 0; foreach (var b in canal) { var q = t.Plan.At(b.Centre - b.Side * (b.W / 2 + 0.5f)); if (q == null || q == b || q.style != b.style || Mathf.Abs(Mathf.DeltaAngle(q.ang, b.ang)) > 1) continue; pairs++; var x = CanalHouse.Fronts(b); var y = CanalHouse.Fronts(q); if (x[x.Count - 1].gable == y[0].gable || x[x.Count - 1].tint == y[0].tint) same++; }
            Say(pairs > 50 && same == 0, $"{canal.Count} canal houses, {pairs} times next to each other, {same} with the same gable or color as the one beside it");
            if (!Town.Blind) foreach (var (x, y, look) in new[] { (-112f, 780f, 0f), (-84f + 7, 890f, 0f), (-156f - 7, 950f, 180f), (-12f + 7, 1030f, 90f), (60f - 7, 1200f, 180f), (-120f, 741f, -90f) })
            {
                me.Warp(t.Land.On(new Vector2(x, y), 0.4f)); me.SetLook(look, 0); float t1 = Time.realtimeSinceStartup; yield return new WaitForSeconds(0.5f); while (t.Waiting > 0 && Time.realtimeSinceStartup - t1 < 20) yield return null; float took = Time.realtimeSinceStartup - t1; yield return new WaitForSeconds(1.5f);
                string ms = ""; if (!gentle) { float t2 = Time.realtimeSinceStartup, worst = 0, last = t2; int f = Time.frameCount; while (Time.realtimeSinceStartup - t2 < 2.5f) { yield return null; worst = Mathf.Max(worst, Time.realtimeSinceStartup - last); last = Time.realtimeSinceStartup; } ms = $", {(last - t2) * 1000 / (Time.frameCount - f):0.0} ms a frame, worst {worst * 1000:0}"; }
                Say(took < 12 && t.HouseCount(3) > 3, $"at {x:0} {y:0}: all there after {took:0.0} s{ms}; {t.Shown()}; whole {t.HouseCount(3)}, good {t.HouseCount(2)}, plain {t.HouseCount(1)}, shapes {t.HouseCount(0)}; {t.InWindows()}");
            }
            // up every kind of stoop, and the way along the quay open
            int tried = 0, up = 0; string stuck = ""; foreach (var b in canal.Where((b, i) => i % 41 == 0))
            {
                var o = b.Out; var steps = new List<BoxCollider>(); foreach (var h in FindObjectsByType<TownHouse>(FindObjectsSortMode.None)) if (h.b == b) steps.AddRange(h.GetComponents<BoxCollider>().Skip(1).Where(c => c.size.y < 1.95f && Mathf.Min(c.size.x, c.size.z) > 0.5f && Mathf.Max(c.size.x, c.size.z) > 1.1f)); if (steps.Count == 0) continue;
                var top = steps.OrderByDescending(c => c.bounds.max.y).ThenBy(c => c.bounds.size.magnitude).First(); float ty = top.bounds.max.y; if (ty - b.z < 0.2f) continue; tried++; var outd = (PlanDoc.World(o.x, o.y, 0) - PlanDoc.World(0, 0, 0)).normalized; var land = new Vector3(top.bounds.center.x, ty + 0.2f, top.bounds.center.z); { var wall = PlanDoc.World(b.x + o.x * b.D / 2, b.y + o.y * b.D / 2, 0); float off = Vector3.Dot(land - wall, outd); if (off < 0.42f) land += outd * (0.42f - off); } me.Warp(land); yield return new WaitForSeconds(0.5f); float stand = me.transform.position.y - ty;
                var outw = PlanDoc.World(b.x + o.x, b.y + o.y, 0) - PlanDoc.World(b.x, b.y, 0); bool on = Mathf.Abs(stand) < 0.2f; me.SetLook(Quaternion.LookRotation(outw).eulerAngles.y, 0); me.aiMove = new Vector3(0, 0, 2.5f); float t3 = Time.time; var from = me.transform.position; while (Time.time - t3 < 2.2f) yield return null; me.aiMove = Vector3.zero; float went = (me.transform.position - from).magnitude; yield return null;
                if (on && went > 1.0f) up++; else if (stuck.Length < 200) { stuck += $"{b.id} stands {stand:0.00} goes {went:0.0}; "; Debug.Log($"[HouseTest] {b.id}: door side {outd}, stood at {from}, put at {land}, ground {b.z:0.00}, solids " + string.Join(" | ", steps.Select(c => $"{c.bounds.center} {c.bounds.size} {(c.enabled ? "" : "off")}"))); }
            }
            Say(tried > 4 && up >= tried * 0.8f, $"stood on {up} of {tried} stoops and walked off them {stuck}");
            int narrow = 0; string at = ""; foreach (var b in canal) { var p = b.Centre + b.Out * (b.D / 2 + 3.4f); var w = t.Land.On(p, 1f); if (Physics.CheckCapsule(w + Vector3.up * 0.2f, w + Vector3.up * 0.9f, 0.5f, ~0, QueryTriggerInteraction.Ignore)) { narrow++; if (at.Length < 120) at += b.id + " "; } } Say(narrow < canal.Count / 6, $"the quay 3.4 m out from the fronts is free, but at {narrow} of {canal.Count} {at}");
            Say(_errors == 0, $"{_errors} errors or warnings heard"); Debug.Log(_bad == 0 ? "[HouseTest] done: everything as it should be" : $"[HouseTest] done: {_bad} wrong");
        }
    }
}
