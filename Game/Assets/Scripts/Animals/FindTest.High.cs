using System.Collections;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>-tg-findtest high: everything one flies with goes as high as the balloon does, over the plain as over the
    /// mountains, and holds its height when the ground falls away under it.</summary>
    public partial class FindTest
    {
        IEnumerator High(Vector3 front)
        {
            var me = _me; var net = NetGame.Instance; float tw = Time.time + 150f; while (!Together.Town.Town.Ready && Time.time < tw) yield return null;
            var low = PlanDoc.World(-900f, 700f, 0f); me.scripted = true;
            foreach (var id in new[] { "shoes_comet", "wings_angel", "wings_fairy", "wings_plane", "hat_heli", "bike_swallow" })
            {
                me.Warp(front + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(1f); string key = HouseLayout.NewKey();
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = front + Vector3.back * 1.5f, rot = Quaternion.identity }); yield return new WaitForSeconds(1f);
                var s = Shoes.ByKey(key); var w = Wings.ByKey(key); var r = Ride.ByKey(key); if (s != null) s.Use(me); else if (w != null) w.Use(me); else if (r != null) r.Use(me); else { Say(false, id + " isn't there"); continue; }
                yield return new WaitForSeconds(1.2f); bool plane = id == "wings_plane";
                bool Up() => me.Soaring || me.Winging || r != null && r.InAir;
                float Gap() => s != null ? s.Gap : w != null ? w.Gap : r.Gap;
                // (whoever rides stays in the saddle: warping gets one off)
                void Put(Vector3 to) { if (r != null && me.Riding != null) { var cc = me.GetComponent<CharacterController>(); cc.enabled = false; me.transform.position = to; cc.enabled = true; } else me.Warp(to); }
                // (let go of in the air: they open)
                IEnumerator At(float y, float look) { me.aiDriven = false; Put(new Vector3(low.x, y, low.z)); me.SetLook(140f, look); if (s != null || w != null) { me.aiDriven = true; me.aiFly = true; me.aiClimb = 2f; me.aiMove = new Vector3(0, 0, plane ? 12f : 6f); } else { me.aiDriven = true; me.aiFly = true; me.aiClimb = 2f; me.aiMove = Vector3.forward * 8f; } yield return new WaitForSeconds(2.5f); }
                string said = ""; bool ok = true;
                foreach (float y in new[] { 420f, 1300f })
                {
                    yield return At(y, 0f); bool up = Up(); float y0 = me.transform.position.y; float gap = Gap(); me.aiClimb = 3f; yield return new WaitForSeconds(6f); float rose = me.transform.position.y - y0;
                    me.aiClimb = 0f; yield return new WaitForSeconds(2f); float y1 = me.transform.position.y; yield return new WaitForSeconds(4f); float held = me.transform.position.y - y1;
                    ok &= gap > y * 0.5f;
                    said += $"; at {y:0} m ({gap:0} m over the ground): {(up ? "" : "NOT FLYING, ")}rose {rose:0.0} m in 6 s, then {held:+0.0;-0.0} m in 4 s"; ok &= up && rose > 6f && Mathf.Abs(held) < (plane ? 14f : 6f);
                }
                yield return At(Heights.Top - 12f, 0f); me.aiClimb = 6f; float most = 0; for (float t = Time.time; Time.time - t < 9f;) { most = Mathf.Max(most, me.transform.position.y); yield return null; }
                Say(ok && most < Heights.Top + 6f && most > Heights.Top - 14f, $"{id}{said}; the top of the air holds it at {most:0} m");
                // the same with the keys: let go of high up, opened with Jump, up for a while, and dived for a while
                {
                    me.aiDriven = false; me.aiFly = false; me.aiClimb = 0; me.aiMove = Vector3.zero; Put(front + Vector3.up * 0.05f); yield return new WaitForSeconds(3f);
                    Put(new Vector3(low.x, 1300f, low.z)); me.SetLook(140f, 0f); yield return new WaitForSeconds(0.4f); if (r == null) { Controls.Press("jump"); yield return null; }
                    float t1 = Time.time; while (Time.time - t1 < 2.5f) { Controls.Press("forward"); yield return null; }
                    bool up = Up(); float y0 = me.transform.position.y; me.SetLook(140f, -32f); t1 = Time.time; while (Time.time - t1 < 8f) { Controls.Press("forward"); if (!plane) Controls.Press("jump"); else Controls.Press("run"); yield return null; } float rose = me.transform.position.y - y0;
                    me.SetLook(140f, 45f); y0 = me.transform.position.y; t1 = Time.time; while (Time.time - t1 < 6f) { Controls.Press("forward"); Controls.Press("dive"); yield return null; } float sank = y0 - me.transform.position.y;
                    Say(up && rose > (r != null ? 4f : 9f) && sank > 9f, $"{id} by the keys, let go of at 1300 m: {(up ? "flying" : "NOT FLYING")}, up {rose:0.0} m in 8 s, down {sank:0.0} m in 6 s");
                }
                me.aiClimb = 0; me.aiFly = false; me.aiMove = Vector3.zero; me.aiDriven = false; if (s != null) { me.Warp(front + Vector3.up * 0.05f); yield return new WaitForSeconds(2f); me.ShoesOff(); } else if (w != null) { me.Warp(front + Vector3.up * 0.05f); yield return new WaitForSeconds(2f); me.WingsOff(); } else { me.Warp(front + Vector3.up * 0.05f); yield return new WaitForSeconds(3f); me.GetOff(); }
                yield return new WaitForSeconds(1f);
            }
            Debug.Log($"[FindTest] done: {(_bad == 0 ? "everything as it should be" : _bad + " wrong")}");
        }
    }
}
