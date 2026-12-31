using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-towertest: the old watchtowers on the high places. Somebody tall (who can't jump) walks up to each one's door over the ground that is there,
    /// in through it, round and up the whole stair to the walk at the top, and down and out again; no ground comes up through its floor; the doorway is as
    /// high and as wide as it was built, whatever the hill does before it. Silent; nothing of hers read or saved.</summary>
    public class TowerTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-towertest") >= 0;
        const float Tall = 1.85f, Broad = 0.26f, Rise = 0.19f, Per = 37, First = -52f, At = 2.24f; const int Steps = 57;
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[TowerTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Finds.TestFresh(); var me = Media.Radio.LocalPlayer(); while (me == null) { yield return null; me = Media.Radio.LocalPlayer(); } Net.NetGame.AutoWalkPaused = true; me.scripted = true;
            float t0 = Time.time; while ((!Town.Town.Ready || !Ground.HasBig || Landmarks.One == null) && Time.time - t0 < 240) yield return null; yield return new WaitForSeconds(2);
            var all = Landmarks.All.Where(m => m.tower).ToList(); Say(all.Count >= 5, $"{all.Count} watchtowers");
            var go = new GameObject("Somebody tall"); go.SetActive(false); var cc = go.AddComponent<CharacterController>(); cc.height = Tall; cc.radius = Broad; cc.center = Vector3.up * (Tall / 2 + 0.02f); cc.stepOffset = 0.25f; cc.slopeLimit = 45; cc.skinWidth = 0.02f; go.SetActive(true); foreach (var c in me.GetComponentsInChildren<Collider>()) if (c.enabled) Physics.IgnoreCollision(cc, c);
            foreach (var m in all)
            {
                var turn = Quaternion.Euler(0, m.yaw, 0); Vector3 W(float x, float y, float z) => m.at + turn * new Vector3(x, y, z); /* (z: out of its door) */ Vector3 Step(float deg, float up) { float a = deg * Mathf.Deg2Rad; return W(-Mathf.Cos(a) * At, up, -Mathf.Sin(a) * At); }
                me.Warp(W(0, 1.5f, 12)); float t = Time.time; bool there = false; while (!there && Time.time - t < 40) { yield return new WaitForSeconds(0.25f); Physics.SyncTransforms(); there = Physics.OverlapSphere(W(0, 5, -3.3f), 0.8f, ~0, QueryTriggerInteraction.Ignore).Any(c => c.GetComponentInParent<Landmarks>() != null) && Physics.Raycast(W(0, 30, 8), Vector3.down, 60, ~0, QueryTriggerInteraction.Ignore); }
                if (!there) { Say(false, m.name + ": doesn't stand"); continue; }
                float Land(float x, float z) { var p = W(x, 0, z); return Ground.Field.At(p.x, p.z) - m.at.y; }
                float inside = -9; for (float x = -2.6f; x <= 2.6f; x += 0.4f) for (float z = -2.6f; z <= 2.6f; z += 0.4f) if (x * x + z * z < 2.7f * 2.7f) inside = Mathf.Max(inside, Land(x, z)); float door = Mathf.Max(Land(0, 3.3f), Mathf.Max(Land(-0.6f, 3.8f), Land(0.6f, 3.8f))), before = Land(0, 6.5f);
                Say(inside < 0.03f, $"{m.name}: the ground stays under its floor (at the most {inside:+0.00;-0.00} m)"); Say(door < 0.10f, $"{m.name}: the ground in its doorway lies {door:+0.00;-0.00} m, six meters out {before:+0.00;-0.00} m");
                // as high and as wide as it is: a grid of rays straight in
                int held = 0; string by = null; for (float x = -0.7f; x <= 0.71f; x += 0.2f) for (float y = 0.25f; y <= 2.4f; y += 0.3f) { if (y > 1.9f && x * x + (y - 1.9f) * (y - 1.9f) > 0.72f * 0.72f) continue; if (Physics.Linecast(W(x, y, 5.2f), W(x, y, 2.3f), out var h, ~0, QueryTriggerInteraction.Ignore)) { held++; var l = Quaternion.Inverse(turn) * (h.point - m.at); by ??= $"{h.collider.name} at {l.x:0.00} {l.y:0.00} {l.z:0.00}"; } }
                Say(held == 0, $"{m.name}: its doorway is {(held == 0 ? "clear, 1.4 m wide and 2.6 m high" : $"in part shut: {held} looks held up by {by}")}");
                // on foot: in, up, down, out
                cc.enabled = false; var from = W(0, 0, 7.5f); from.y = Mathf.Max(Ground.Field.At(from.x, from.z), m.at.y - 3) + 0.1f; go.transform.position = from; cc.enabled = true; Physics.SyncTransforms(); string stuck = null;
                bool Go(Vector3 to, float near, string what) { if (stuck != null) return false; for (int n = 0; n < 900; n++) { var d = to - go.transform.position; float up = d.y; d.y = 0; if (d.magnitude < near) return true; cc.Move(d.normalized * 0.04f + Vector3.down * 0.06f); } var l = Quaternion.Inverse(turn) * (go.transform.position - m.at); stuck = $"{what}: got to {l.x:0.00} {l.y:0.00} {l.z:0.00}"; return false; }
                var climb = new List<Vector3>(); for (int k = 0; k < Steps; k++) climb.Add(Step(First + k * 360f / Per, Rise * (k + 1)));
                Go(W(0, 0, 4.6f), 0.15f, "to its door"); Go(W(0, 0, 2.2f), 0.15f, "in through its door"); Go(Step(First - 16, 0), 0.2f, "to the foot of its stair"); foreach (var (p, k) in climb.Select((p, k) => (p, k))) Go(p, 0.12f, $"up its stair, step {k + 1}"); bool top = stuck == null && Mathf.Abs(go.transform.position.y - m.at.y - Rise * Steps) < 0.2f;
                for (int k = Steps - 1; k >= 0; k--) Go(climb[k], 0.12f, $"down its stair, step {k + 1}"); Go(Step(First - 16, 0), 0.2f, "off its stair"); Go(W(0, 0, 2.2f), 0.15f, "to its door from inside"); Go(W(0, 0, 6.5f), 0.2f, "out through its door"); Say(stuck == null && top, $"{m.name}: somebody {Tall:0.00} m tall walks in, up {Steps} steps to the top, down and out again{(stuck != null ? " NOT: " + stuck : top ? "" : " NOT: wasn't at the top")}");
            }
            Destroy(go); Debug.Log($"[TowerTest] done: {_bad} wrong");
        }
    }
}
