using System;
using System.Collections;
using System.Linq;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-undertowtest [doors,swim,bell,stalls,air,cap,build,found,tail]: the town under the sea. It is there when one comes near; one can swim into every home that has a door; from the
    /// top of the cliff to the market and home to home without getting stuck; the Bell goes up and down by the clock, its air is dry, one comes up into
    /// it and steps out again. Silent; nothing of hers read or saved.</summary>
    public partial class UndertowTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-undertowtest") >= 0;
        static readonly string Part = ((Func<string>)(() => { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-undertowtest"); return i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : ""; }))(); static bool Does(string part) => Part == "" || Part.Split(',').Contains(part);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Ahead() { if (Asked) GameScene.WhenIn(() => { var g = new GameObject("Undertow test"); DontDestroyOnLoad(g); g.AddComponent<UndertowTest>(); }); }
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[Undertow] {(ok ? "ok" : "WRONG")}: {s}"); }
        FirstPersonController _me; Transform T => _me.transform; static string S(Vector3 p) { p -= SeaTown.At; return $"({p.x:0.0}, {p.y:0.0}, {p.z:0.0})"; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Finds.TestFresh(); while ((_me = Media.Radio.LocalPlayer()) == null) yield return null; Net.NetGame.AutoWalkPaused = true; _me.aiDriven = true; _me.scripted = true; float t0 = Time.time; while ((!Town.Town.Ready || !SeaTown.There) && Time.time - t0 < 200) yield return null; if (!SeaTown.There) { Say(false, "no town under the sea"); Done(); yield break; } Application.targetFrameRate = 60; DayCycle.TestMinute = 24;
            if (Does("athome")) yield return AtHome(); var top = SeaTown.Homes[2].door + SeaTown.Homes[2].way * 9f; _me.ConsoleFrozen = true; _me.Warp(top); float t1 = Time.realtimeSinceStartup; while (!SeaTown.Up && Time.realtimeSinceStartup - t1 < 90) yield return null; Say(SeaTown.Up, $"it stands {Time.realtimeSinceStartup - t1:0.0} s after somebody came"); _me.ConsoleFrozen = false; if (!SeaTown.Up) { Done(); yield break; } yield return new WaitForSeconds(1);
            Say(_me.Swimming, $"swimming before {SeaTown.Homes[2].Called} at {S(T.position)}"); float floor = BigLand.At(top.x, top.z); Say(floor < -70, $"the ground under it at {floor:0.0} m"); { int over = 0; foreach (var b in SeaTown.Told["brink"]) { float x = SeaTown.At.x + (float)b[0], z = SeaTown.At.z + (float)b[2]; if (x < SeaTown.At.x - 262 || x > SeaTown.At.x + 60) continue; if (BigLand.At(x, z) > (float)b[1] - 2f) over++; } Say(over == 0, $"the ground comes over the brink at {over} places"); }
            if (Does("doors")) Doors(); if (Does("swim")) yield return Swim(); if (Does("bell")) yield return TheBell(); if (Does("out")) yield return Out(); yield return Things(); Done();
        }
        void Done() => Debug.Log($"[Undertow] done: {_bad} wrong");

        void Doors()
        {
            int ok = 0, tight = 0; foreach (var h in SeaTown.Homes)
            {
                if (h.into.Length == 0) { tight++; if (h.empty || h.size > 7f && h.kind != "turret") Say(false, $"no way into {h.n} {h.kind} ({h.Called}, {h.size:0.0} m)"); continue; } var from = h.into[0]; var to = from; var d = to; bool hit = false; RaycastHit w = default; for (int i = 1; i < h.into.Length && !hit; i++) { from = h.into[i - 1]; to = h.into[i]; d = to - from; hit = Physics.CheckSphere(from, 0.3f, 1, QueryTriggerInteraction.Ignore) || Physics.SphereCast(from, 0.31f, d.normalized, out w, d.magnitude, 1, QueryTriggerInteraction.Ignore); } if (!hit) ok++; else Say(w.collider != null && w.distance > d.magnitude - 0.1f, $"into {h.n} {h.kind} ({h.Called}, {h.size:0.0} m, door {h.wide:0.00}): a {(w.collider != null ? w.collider.name : string.Join(", ", Physics.OverlapSphere(from, 0.3f, 1, QueryTriggerInteraction.Ignore).Select(q => q.name + " " + S(q.transform.position)).Append("thing at its corner " + S(from))))} in the way after {w.distance:0.0} of {d.magnitude:0.0} m");
            }
            Say(ok > 60, $"{ok} homes one swims straight into; {tight} have a door only for the small");
        }
        void Aim(Vector3 d) { var f = new Vector3(d.x, 0, d.z); float yaw = f.sqrMagnitude > 1e-4f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : T.eulerAngles.y; _me.SetLook(yaw, -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg); _me.aiMove = new Vector3(0, 0, 3f); }
        IEnumerator Go(string what, Vector3 to, float near, float most)
        {
            float t = Time.time, left = float.MaxValue, best = float.MaxValue, bestAt = t; var stuck = Vector3.zero;
            while (Time.time - t < most)
            {
                var d = to - (T.position + Vector3.up * _me.eyeHeight); left = d.magnitude; if (left < near) break; if (left < best - 0.2f) { best = left; bestAt = Time.time; } if (Time.time - bestAt > 7) { stuck = T.position; break; } Aim(d.normalized); _me.aiDive = true; yield return null;
            }
            _me.aiMove = Vector3.zero; _me.aiDive = false; Say(left < near, $"{what}: {(left < near ? $"there after {Time.time - t:0} s" : $"{left:0.0} m short{(stuck != Vector3.zero ? ", stuck at " + S(stuck) : "")}")}");
        }
        IEnumerator Swim()
        {
            foreach (int n in new[] { 3, 1, 8, 17, 20 }) { var h = SeaTown.Homes.First(q => q.n == n); _me.Warp(h.door + h.way * 6f); yield return new WaitForSeconds(0.4f); for (int i = 0; i < h.into.Length; i++) yield return Go(i == 0 ? "up to the door of " + h.Called : i == h.into.Length - 1 ? "and in" : "corner " + i, h.into[i], 0.5f, 20); Say(SeaTown.HomeAt(T.position + Vector3.up) == h, "that is " + (SeaTown.HomeAt(T.position + Vector3.up)?.Called ?? "nobody's home")); for (int i = h.into.Length - 2; i >= 0; i--) yield return Go(i == 0 ? "and out again" : "back round corner " + i, h.into[i], 0.5f, 20); }
            foreach (var w in SeaTown.Told["ways"]) { var pts = w["line"].Select(p => SeaTown.At + new Vector3((float)p[0], (float)p[1], (float)p[2])).ToList(); int bad = 0; string where = ""; for (int i = 1; i < pts.Count; i++) { var d = pts[i] - pts[i - 1]; if (Physics.SphereCast(pts[i - 1], 0.4f, d.normalized, out var hit, d.magnitude, 1, QueryTriggerInteraction.Ignore)) { bad++; where = S(hit.point); } } Say(bad == 0, $"the way of lamp jellies from {S(pts[0])} to {S(pts[pts.Count - 1])} is free{(bad > 0 ? $": not at {bad} places, {where}" : "")}"); }
        }
        IEnumerator TheBell()
        {
            Say(SeaTown.BellHigh(24) == 0 && SeaTown.BellHigh(45) == 1 && SeaTown.BellHigh(38.5f) > 0.3f, "down by day, up at night"); DayCycle.TestMinute = 24; yield return null; yield return null; var b = SeaTown.BellNow; Say(Vector3.Distance(b, SeaTown.BellDown) < 0.4f, $"by day at {S(b)}"); Say(SeaTown.InBell(b + new Vector3(4, 1.5f, 0)) && !Water.At(b + new Vector3(4, 1.5f, 0), out _, out _) && Water.At(b + new Vector3(4, -2f, 0), out _, out _), "dry inside, wet under it");
            var from = b + Quaternion.Euler(0, 40, 0) * new Vector3(0, -5f, 10.6f); _me.Warp(from); yield return new WaitForSeconds(0.5f); float t = Time.time; while (_me.Aboard == null && Time.time - t < 12) { _me.aiRise = 1; _me.aiMove = Vector3.zero; yield return null; } _me.aiRise = 0; Say(_me.Aboard == SeaTown.Bell, $"up under its rim and in it after {Time.time - t:0.0} s, at {S(T.position)}"); if (_me.Aboard == null) yield break;
            yield return new WaitForSeconds(1.5f); Say(!_me.Swimming && Mathf.Abs(T.position.y - SeaTown.BellNow.y - 0.09f) < 0.25f, $"standing on its floor ({T.position.y - SeaTown.BellNow.y:0.00} over it)"); DayCycle.TestMinute = 38.5f; yield return new WaitForSeconds(1f); DayCycle.TestMinute = 45f; yield return new WaitForSeconds(1.5f); Say(_me.Aboard == SeaTown.Bell && Mathf.Abs(T.position.y - SeaTown.BellUp.y) < 0.6f, $"at night up with it, at {T.position.y:0.0} m"); string why = null; bool off = _me.Disembark(out why); yield return new WaitForSeconds(4f); Say(off && _me.Swimming && _me.Aboard == null, $"stepped out under its rim, swimming at {S(T.position)} {why}"); DayCycle.TestMinute = 24;
        }
    }
}
