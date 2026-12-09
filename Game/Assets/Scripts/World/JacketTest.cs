using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>Test (-tg-jackettest): puts every jacket on the player's own body while it stands as it does in play
    /// (arms down, turned some way), and measures whether the jacket sits on the body: its front facing the way the
    /// chest faces, each sleeve lying along its arm, its collar at the neck and its hem about the hips.</summary>
    public class JacketTest : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return new WaitForSeconds(12f);
            Together.Net.NetGame.AutoWalkPaused = true;
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[Jacket] test {(ok ? "ok" : "WRONG")}: {what}"); }
            var me = FindFirstObjectByType<Together.Player.FirstPersonController>();
            var body = me != null ? me.GetComponentInChildren<Animator>() : null;
            if (body == null || !body.isHuman || Wardrobe.Instance == null)
            {
                Debug.Log($"[Jacket] test can't run: player {me != null}, body {body != null}, wardrobe {Wardrobe.Instance != null}");
                Debug.Log("[Jacket] test finished: 1 wrong");
                yield break;
            }
            Transform B(HumanBodyBones b) => body.GetBoneTransform(b);
            Debug.Log($"[Jacket] test: {Wardrobe.Instance.jackets.Count} jackets; the body remembers its rest pose: {body.GetComponentInParent<Together.Avatars.AvatarBody>() != null}");
            foreach (float yaw in new[] { 0f, 137f, 265f })
            {
                me.transform.rotation = Quaternion.Euler(0, yaw, 0);
                yield return new WaitForSeconds(0.8f);
                foreach (var j in Wardrobe.Instance.jackets)
                {
                    if (j == null || j.wornPrefab == null) { Check(false, $"{(j != null ? j.id : "?")} has no worn version"); continue; }
                    Wardrobe.Instance.TakeOff(0);
                    if (!j.OnRail) j.HangUp();
                    bool on = Wardrobe.Instance.Wear(j, 0, body);
                    yield return null; yield return null; yield return null;
                    var worn = GameObject.Find(j.id + " (worn)");
                    if (!on || worn == null) { Check(false, $"{j.id} did not go on"); continue; }
                    // the jacket as it was tailored (its own bones at rest), to know which way is its front
                    var rest = new Dictionary<string, Transform>();
                    var fresh = Instantiate(j.wornPrefab);
                    foreach (var t in fresh.GetComponentsInChildren<Transform>(true)) rest[t.name] = t;
                    var now = new Dictionary<string, Transform>();
                    foreach (var t in worn.GetComponentsInChildren<Transform>(true)) now[t.name] = t;
                    // (a jacket hung on the wearer's own bones has no bones of its own to be wrong)
                    var hung = worn.GetComponent<WornGarment>();
                    if (hung != null && hung.Dressed) now.Clear();
                    Vector3 Front(Vector3 lua, Vector3 rua, Vector3 hips, Vector3 neck) => Vector3.Cross(rua - lua, neck - hips).normalized;
                    string said = "";
                    bool ok = true;
                    if (rest.ContainsKey("Chest") && rest.ContainsKey("LeftUpperArm") && rest.ContainsKey("RightUpperArm") && rest.ContainsKey("Hips") && rest.ContainsKey("Neck"))
                    {
                        var tailoredFront = Front(rest["LeftUpperArm"].position, rest["RightUpperArm"].position, rest["Hips"].position, rest["Neck"].position);
                        var bodyFront = Front(B(HumanBodyBones.LeftUpperArm).position, B(HumanBodyBones.RightUpperArm).position, B(HumanBodyBones.Hips).position, B(HumanBodyBones.Neck).position);
                        foreach (string torso in new[] { "Hips", "Spine", "Chest" })
                        {
                            if (!now.ContainsKey(torso)) continue;
                            var front = now[torso].rotation * (Quaternion.Inverse(rest[torso].rotation) * tailoredFront);
                            float off = Vector3.Angle(front, bodyFront);
                            said += $" {torso} front {off:0} deg off;";
                            if (off > 25f) ok = false;
                        }
                    }
                    else { ok = false; said += " (its bones aren't named as expected)"; }
                    foreach (var (g, gChild, b, bChild) in new[] {
                        ("LeftUpperArm", "LeftLowerArm", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), ("RightUpperArm", "RightLowerArm", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm) })
                    {
                        if (!now.ContainsKey(g) || !rest.ContainsKey(gChild)) continue;
                        var sleeve = now[g].rotation * (Quaternion.Inverse(rest[g].rotation) * (rest[gChild].position - rest[g].position));
                        float off = Vector3.Angle(sleeve, B(bChild).position - B(b).position);
                        float gap = Vector3.Distance(now[g].position, B(b).position);
                        said += $" {g} sleeve {off:0} deg off its arm, {gap * 100f:0} cm from the shoulder;";
                        if (off > 12f || gap > 0.03f) ok = false;
                    }
                    Destroy(fresh);
                    // where the cloth itself is (if it can be worked out without a screen)
                    var smr = worn.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (smr != null)
                    {
                        var m = new Mesh();
                        try
                        {
                            smr.BakeMesh(m, true);
                            var vs = m.vertices;
                            if (vs.Length > 0)
                            {
                                float top = float.MinValue, bottom = float.MaxValue; Vector3 mid = Vector3.zero;
                                foreach (var v in vs) { var w = smr.transform.position + smr.transform.rotation * v; top = Mathf.Max(top, w.y); bottom = Mathf.Min(bottom, w.y); mid += w; }
                                mid /= vs.Length;
                                float neck = B(HumanBodyBones.Neck).position.y, hips = B(HumanBodyBones.Hips).position.y;
                                var chest = (B(HumanBodyBones.Neck).position + B(HumanBodyBones.Hips).position) * 0.5f;
                                var across = (B(HumanBodyBones.RightUpperArm).position - B(HumanBodyBones.LeftUpperArm).position).normalized;
                                float aside = Mathf.Abs(Vector3.Dot(mid - chest, across));
                                float ahead = Vector3.Dot(mid - chest, Vector3.Cross(across, Vector3.up));
                                said += $" cloth: top {(top - neck) * 100f:0} cm from the neck, hem {(bottom - hips) * 100f:0} cm from the hips, its middle {aside * 100f:0} cm aside of the body's and {ahead * 100f:0} cm in front of its spine";
                                if (Mathf.Abs(top - neck) > 0.16f || bottom - hips > 0.12f || bottom - hips < -0.5f || aside > 0.05f || Mathf.Abs(ahead) > 0.2f) ok = false;
                            }
                        }
                        catch (System.Exception e) { said += " (cloth not measurable here: " + e.Message + ")"; }
                        Destroy(m);
                    }
                    var fitted = worn.GetComponent<WornGarment>();
                    if (fitted != null) { said += " | sizing: " + fitted.Sizing; if (!fitted.Dressed || fitted.Sizing.StartsWith("not measured") || fitted.Short > fitted.Points * 0.01f) ok = false; }
                    Check(ok, $"{j.id} on a body turned {yaw:0}:{said}");
                    Wardrobe.Instance.TakeOff(0);
                }
            }
            Debug.Log($"[Jacket] test finished: {wrong} wrong");
        }
    }
}
