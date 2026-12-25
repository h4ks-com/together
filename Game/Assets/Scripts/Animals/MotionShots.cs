using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// -tg-motionshots (file) (what,what,...): strips of pictures of animals MOVING, as the game draws them: one row for
    /// each "kind:way" (crow:fly, crow:slow, crow:off, fox:walk, fox:run, mallard:eat, pigeon:walk, robin:walk ...), eight
    /// pictures across one beat of its wings or one stride of its legs (or a couple of seconds of anything else), the eye
    /// going along beside it. With "+front" or "+back" after the way, seen from there and not from the side.
    /// The clock is stepped by hand so every run gives the same pictures. Also says in the log how far each foot slid over
    /// the ground while it was down. For looking at; silent like every test; nothing is saved but the picture.
    /// </summary>
    public class MotionShots : MonoBehaviour
    {
        public static bool Asked() => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-motionshots") >= 0;
        const int TW = 256, TH = 200, N = 8;

        IEnumerator Start()
        {
            var a = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(a, "-tg-motionshots");
            string file = ai + 1 < a.Length ? a[ai + 1] : null;
            string[] rows = ai + 2 < a.Length ? a[ai + 2].Split(',') : new string[0];
            yield return new WaitForSeconds(12f);
            if (file == null || rows.Length == 0) { Debug.Log("[MotionShots] done: no file or nothing named"); yield break; }
            Creature.Always = true; Wildlife.OnlyPut = true; if (Wildlife.One != null) Wildlife.One.Clear(); Together.Net.NetGame.AutoWalkPaused = true;
            Time.captureFramerate = 240;
            var sheet = new Texture2D(TW * N, TH * rows.Length, TextureFormat.RGB24, false);
            Vector3 spot = Together.Build.PlanDoc.World(13, 34, 0f);
            float Ground(Vector3 p) => Physics.Raycast(new Vector3(p.x, spot.y + 30f, p.z), Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : spot.y;
            spot.y = Ground(spot);
            var me = Together.Media.Radio.LocalPlayer(); if (me != null) { me.scripted = true; me.Warp(spot + new Vector3(0, 0.1f, -14f)); }
            yield return new WaitForSeconds(2f);
            for (int r = 0; r < rows.Length; r++)
            {
                var parts = rows[r].Trim().Split(':'); string kind = parts[0], way = parts.Length > 1 ? parts[1] : "walk", view = "side";
                int plus = way.IndexOf('+'); if (plus >= 0) { view = way.Substring(plus + 1); way = way.Substring(0, plus); }
                var sp = Species.Get(kind) ?? Species.All.FirstOrDefault(s => s.model == kind || (s.models != null && s.models.Contains(kind)));
                if (sp == null) { Debug.Log("[MotionShots] no animal called " + kind); continue; }
                int seed = 3; if (sp.id != kind) for (int k = 0; k < 64 && sp.ModelFor(seed) != kind; k++) seed++;
                var c = Creature.Make(sp, seed, 1f); if (c == null) continue;
                // ---- how it goes
                bool air = way == "fly" || way == "slow" || way == "climb" || way == "down" || way == "off" || way == "land";
                float speed = way == "walk" ? sp.walk : way == "run" ? sp.run : way == "fly" || way == "climb" || way == "down" ? sp.fly * 0.7f : way == "slow" ? 1.2f : 0f;
                float vy = way == "climb" ? 2.2f : way == "down" ? -2f : 0f;
                float warm = way == "off" || way == "land" ? 0.6f : way == "turn" ? 0.2f : 2.4f;
                float span = way == "fly" || way == "climb" || way == "slow" ? 1f / Mathf.Max(1f, sp.flap) : way == "down" ? 0.8f : way == "walk" || way == "run" ? Mathf.Max(0.08f, sp.stride * 2f) / Mathf.Max(0.1f, speed) : way == "off" || way == "land" ? 1.4f : 2.4f;
                if (parts.Length > 2 && float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float asked)) span = asked;
                var dir = Vector3.right; var pos = spot - dir * (speed * (warm + span) * 0.5f) + Vector3.up * (air && way != "off" ? 2.2f : 0f); float yaw = 90f;
                if (!air || way == "off") pos.y = Ground(pos);
                c.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                c.state = air && way != "off" ? Creature.Fly : Creature.Idle; c.aloft = c.state == Creature.Fly;
                float tall = Mathf.Max(0.12f, sp.body * 1.25f), far = (sp.bird && air ? Mathf.Max(sp.body * 3.4f, 0.9f) : Mathf.Max(sp.body * 3.6f, 0.75f)) + 0.15f;
                float t = 0, next = warm; int shot = 0; float v = speed, vyNow = vy;
                var slip = new Dictionary<string, float>(); float gone = 0;
                while (shot < N)
                {
                    float dt = Time.deltaTime; t += dt;
                    // what it is doing just now
                    if (way == "off") { bool up = t > warm + 0.15f; c.state = up ? Creature.Fly : Creature.Idle; v = up ? Mathf.MoveTowards(v, sp.fly * 0.5f, dt * 5f) : 0f; vyNow = up ? 1.6f : 0f; }
                    else if (way == "land") { bool downNow = t > warm + 0.7f; c.state = downNow ? Creature.Idle : Creature.Fly; v = downNow ? 0f : Mathf.MoveTowards(v, 0.4f, dt * 6f); if (t < 0.02f) v = 3f; vyNow = downNow ? 0f : -Mathf.Max(0f, pos.y - Ground(pos)) / Mathf.Max(0.05f, warm + 0.7f - t); }
                    else if (way == "eat") c.state = Creature.Eat;
                    else if (way == "idle") c.state = Creature.Idle;
                    else if (way == "sit") c.state = Creature.Sit;
                    else if (way == "sleep") c.state = t > warm * 0.5f ? Creature.Sleep : Creature.Idle;
                    else if (way == "turn") { c.state = Creature.Walk; v = sp.walk; yaw += 90f * dt; dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward; }
                    else if (way == "stopgo") { bool go = Mathf.Repeat(t, 2.4f) < 1.2f; v = Mathf.MoveTowards(v, go ? sp.run : 0f, dt * sp.run * 2.5f); c.state = v > sp.walk * 1.7f ? Creature.Run : v > 0.05f ? Creature.Walk : Creature.Idle; }
                    else if (!air) c.state = way == "run" ? Creature.Run : Creature.Walk;
                    c.aloft = c.state == Creature.Fly;
                    pos += dir * (v * dt) + Vector3.up * (vyNow * dt); gone += v * dt;
                    if (c.state != Creature.Fly) pos.y = Mathf.MoveTowards(pos.y, Ground(pos), dt * 6f);
                    c.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                    yield return new WaitForEndOfFrame();
                    foreach (var f in c.FeetDown()) { slip.TryGetValue(f.Key, out float was); slip[f.Key] = was + f.Value; }
                    if (t < next) continue;
                    next += span / N;
                    var aim = pos + Vector3.up * tall * (air ? 0.2f : 0.45f);
                    var side = Quaternion.Euler(0, yaw + (view == "front" ? 28f : view == "back" ? 152f : view == "top" ? 60f : far > 1.6f ? -90f : 90f), 0) * Vector3.forward;
                    var from = aim + side * far + Vector3.up * far * (view == "top" ? 1.2f : view == "side" ? 0.16f : 0.32f);
                    var cam = Camera.main; var was2 = cam.targetTexture; float fov = cam.fieldOfView; var rt = new RenderTexture(TW * 2, TH * 2, 24);
                    var keepP = cam.transform.position; var keepR = cam.transform.rotation;
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from)); cam.fieldOfView = 34f; cam.targetTexture = rt; cam.Render(); cam.targetTexture = was2; cam.fieldOfView = fov;
                    cam.transform.SetPositionAndRotation(keepP, keepR);
                    RenderTexture.active = rt; var tx = new Texture2D(TW * 2, TH * 2, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, TW * 2, TH * 2), 0, 0); tx.Apply(); RenderTexture.active = null;
                    var big = tx.GetPixels(); var small = new Color[TW * TH];
                    for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++)
                        small[y * TW + x] = (big[(y * 2) * TW * 2 + x * 2] + big[(y * 2) * TW * 2 + x * 2 + 1] + big[(y * 2 + 1) * TW * 2 + x * 2] + big[(y * 2 + 1) * TW * 2 + x * 2 + 1]) * 0.25f;
                    sheet.SetPixels(shot * TW, (rows.Length - 1 - r) * TH, TW, TH, small);
                    Destroy(rt); Destroy(tx); shot++;
                }
                Debug.Log($"[MotionShots] {rows[r].Trim()}: {N} pictures over {span:0.00} s at {speed:0.0} m/s (went {gone:0.0} m); joints: {c.JointsSaid()}; feet slid while down: {(slip.Count == 0 ? "no feet tracked" : string.Join(", ", slip.Select(f => $"{f.Key} {f.Value * 100f:0.0} cm")))}");
                Destroy(c.gameObject);
                yield return null;
            }
            Time.captureFramerate = 0;
            sheet.Apply();
            System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG());
            Debug.Log($"[MotionShots] done: {rows.Length} rows pictured to {file}; limbs given joints {Limb.Made}, refused {Limb.Refused}");
        }
    }
}
