using System;
using System.Collections.Generic;
using System.Text;
using UniVRM10;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// Diagnostic, only active with -tg-probe. Logs everything about how an avatar's visible mesh sits on its skeleton,
    /// at every stage of its life, so one run answers which step turns the mesh or the bones.
    /// The key numbers, all in the avatar root's own space (forward = +z, left = -x):
    ///   bone L/R hand x      : where the skeleton's hands are
    ///   mesh L/R hand x      : where the vertices skinned to those hands actually are
    ///   bone toes z, mesh foot z : which way the skeleton's feet and the foot mesh point
    /// If mesh and bone disagree in sign, the mesh is turned on the skeleton.
    /// </summary>
    public class AvatarProbe : MonoBehaviour
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-probe") >= 0;

        string _label;
        Animator _anim;
        int _frame;
        readonly Dictionary<Transform, Quaternion> _lastLocal = new Dictionary<Transform, Quaternion>();
        static readonly int[] Frames = { 1, 2, 3, 5, 10, 30, 60, 120, 300, 600 };

        public static void Stage(GameObject avatar, string label, string stage)
        {
            if (!On || avatar == null) return;
            var p = avatar.GetComponent<AvatarProbe>();
            if (p == null)
            {
                p = avatar.AddComponent<AvatarProbe>();
                p._label = label;
                p._anim = avatar.GetComponent<Animator>();
            }
            p.Dump(stage);
        }

        void LateUpdate()
        {
            _frame++;
            // report any top-level or spine-chain bone whose local rotation jumps by more than 60 degrees in one frame
            if (_anim != null)
            {
                foreach (var t in Chain())
                {
                    if (_lastLocal.TryGetValue(t, out var was) && Quaternion.Angle(was, t.localRotation) > 60f)
                        Debug.Log($"[Probe] {_label} frame {_frame}: {Path(t)} local rotation JUMPED {Quaternion.Angle(was, t.localRotation):0} deg, now {t.localEulerAngles}");
                    _lastLocal[t] = t.localRotation;
                }
            }
            if (Array.IndexOf(Frames, _frame) >= 0) Dump("frame " + _frame);
        }

        IEnumerable<Transform> Chain()
        {
            yield return transform;
            foreach (Transform c in transform) yield return c;
            if (_anim == null || !_anim.isHuman) yield break;
            foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head })
            {
                var t = _anim.GetBoneTransform(b);
                if (t != null) yield return t;
            }
            var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
            for (var t = hips != null ? hips.parent : null; t != null && t != transform; t = t.parent) yield return t;
        }

        string Path(Transform t)
        {
            var s = t.name;
            for (var p = t.parent; p != null && p != transform.parent; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        Vector3 L(Vector3 world) => transform.InverseTransformPoint(world);
        static string V(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";

        public void Dump(string stage)
        {
            var sb = new StringBuilder();
            sb.Append($"[Probe] {_label} | {stage} | t={Time.time:0.00}\n");
            try
            {
                // where it is in the scene
                sb.Append($"  root '{name}' worldPos={V(transform.position)} worldYaw={transform.eulerAngles.y:0} localEuler={V(transform.localEulerAngles)} lossyScale={V(transform.lossyScale)} parent='{(transform.parent ? transform.parent.name : "none")}' parentYaw={(transform.parent ? transform.parent.eulerAngles.y : 0):0}\n");
                sb.Append("  children: ");
                foreach (Transform c in transform) sb.Append($"[{c.name} euler={V(c.localEulerAngles)} scale={V(c.localScale)}] ");
                sb.Append('\n');

                // the VRM component
                var vrm = GetComponent<Vrm10Instance>();
                if (vrm != null)
                    sb.Append($"  vrm: updateType={vrm.UpdateType} lookAtType={vrm.LookAtTargetType} runtime={(vrm.Runtime != null)} controlRig={(vrm.Runtime != null && vrm.Runtime.ControlRig != null)} specVersion={(vrm.Vrm != null && vrm.Vrm.Meta != null ? "meta ok" : "no meta")}\n");

                // the animator
                if (_anim == null) sb.Append("  animator: NONE\n");
                else
                {
                    sb.Append($"  animator: enabled={_anim.enabled} human={_anim.isHuman} avatar='{(_anim.avatar ? _anim.avatar.name : "none")}' valid={(_anim.avatar && _anim.avatar.isValid)} controller='{(_anim.runtimeAnimatorController ? _anim.runtimeAnimatorController.name : "none")}' initialised={_anim.isInitialized} applyRootMotion={_anim.applyRootMotion} humanScale={_anim.humanScale:0.00}");
                    if (_anim.runtimeAnimatorController != null && _anim.isInitialized)
                    {
                        var st = _anim.GetCurrentAnimatorStateInfo(0);
                        var clips = _anim.GetCurrentAnimatorClipInfo(0);
                        sb.Append($" state={st.shortNameHash} time={st.normalizedTime:0.00} clip='{(clips.Length > 0 ? clips[0].clip.name : "none")}' Speed={_anim.GetFloat("Speed"):0.00} Seated={_anim.GetBool("Seated")} bodyYaw={_anim.bodyRotation.eulerAngles.y:0} rootYaw={_anim.rootRotation.eulerAngles.y:0}");
                    }
                    sb.Append('\n');
                }

                // the skeleton, in root space
                Transform B(HumanBodyBones b) => _anim != null && _anim.isHuman ? _anim.GetBoneTransform(b) : null;
                var hips = B(HumanBodyBones.Hips);
                var head = B(HumanBodyBones.Head);
                var lh = B(HumanBodyBones.LeftHand);
                var rh = B(HumanBodyBones.RightHand);
                var lf = B(HumanBodyBones.LeftFoot);
                var lt = B(HumanBodyBones.LeftToes);
                var rf = B(HumanBodyBones.RightFoot);
                if (hips != null)
                {
                    sb.Append($"  BONES (root space; forward=+z, left=-x): hips={V(L(hips.position))} head={(head ? V(L(head.position)) : "-")} leftHand={(lh ? V(L(lh.position)) : "-")} rightHand={(rh ? V(L(rh.position)) : "-")} leftFoot={(lf ? V(L(lf.position)) : "-")} leftToes={(lt ? V(L(lt.position)) : "-")}\n");
                    sb.Append("  hips ancestors: ");
                    for (var t = hips; t != null && t != transform; t = t.parent) sb.Append($"[{t.name} euler={V(t.localEulerAngles)}] ");
                    sb.Append('\n');
                    if (lh && rh) sb.Append($"  => skeleton says LEFT hand is on the {(L(lh.position).x < 0 ? "LEFT (correct)" : "RIGHT (skeleton faces backwards)")}; toes {(lt && lf ? (L(lt.position).z > L(lf.position).z ? "point FORWARD" : "point BACKWARD") : "n/a")}\n");
                }

                // the visible mesh: where the vertices skinned to each hand and foot really are
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    sb.Append($"  MESH '{r.name}' enabled={r.enabled} rootBone='{(r.rootBone ? r.rootBone.name : "none")}' bones={r.bones.Length} rendererEuler={V(r.transform.localEulerAngles)} worldBoundsCentre={V(L(r.bounds.center))} material='{(r.sharedMaterial ? r.sharedMaterial.shader.name : "none")}' readable={(r.sharedMesh && r.sharedMesh.isReadable)}\n");
                    var mesh = r.sharedMesh;
                    if (mesh == null || !mesh.isReadable) continue;
                    var baked = new Mesh();
                    r.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    var weights = mesh.boneWeights;
                    var bones = r.bones;
                    if (weights.Length != verts.Length) { sb.Append("    (no bone weights to compare)\n"); continue; }
                    var toWorld = r.transform.localToWorldMatrix;
                    string Part(string what, Transform bone, bool wantZ)
                    {
                        if (bone == null) return "";
                        int idx = Array.IndexOf(bones, bone);
                        if (idx < 0) return $" {what}: bone not used by this mesh;";
                        Vector3 sum = Vector3.zero;
                        int n = 0;
                        for (int i = 0; i < verts.Length; i++)
                        {
                            var w = weights[i];
                            if (w.boneIndex0 == idx && w.weight0 > 0.5f) { sum += L(toWorld.MultiplyPoint3x4(verts[i])); n++; }
                        }
                        if (n == 0) return $" {what}: no vertices;";
                        var c = sum / n;
                        var bl = L(bone.position);
                        return $" {what}: mesh={V(c)} bone={V(bl)} apart={(c - bl).magnitude:0.00} ({n} verts);";
                    }
                    sb.Append("   " + Part("LEFT HAND", lh, false) + Part("RIGHT HAND", rh, false) + Part("LEFT FOOT", lf, true) + Part("RIGHT FOOT", rf, true) + Part("HEAD", head, true) + '\n');
                    if (lh != null && Array.IndexOf(bones, lh) >= 0)
                    {
                        int idx = Array.IndexOf(bones, lh);
                        Vector3 sum = Vector3.zero;
                        int n = 0;
                        for (int i = 0; i < verts.Length; i++)
                            if (weights[i].boneIndex0 == idx && weights[i].weight0 > 0.5f) { sum += L(toWorld.MultiplyPoint3x4(verts[i])); n++; }
                        if (n > 0)
                        {
                            float meshX = (sum / n).x, boneX = L(lh.position).x;
                            sb.Append($"    => left-hand MESH is on the {(meshX < 0 ? "LEFT" : "RIGHT")}, left-hand BONE is on the {(boneX < 0 ? "LEFT" : "RIGHT")}: {(Mathf.Sign(meshX) == Mathf.Sign(boneX) ? "mesh and skeleton AGREE" : "MESH IS TURNED ON THE SKELETON")}\n");
                        }
                    }
                    // overall mesh facing, independent of the skeleton: the face side of a head has the eyes; use the
                    // head-bone vertices' centroid against the head bone as a weak hint, and the bind pose as a strong one
                    if (hips != null && Array.IndexOf(bones, hips) >= 0 && lh != null && Array.IndexOf(bones, lh) >= 0)
                    {
                        var bp = mesh.bindposes;
                        var bindHand = bp[Array.IndexOf(bones, lh)].inverse.MultiplyPoint3x4(Vector3.zero);
                        var bindHips = bp[Array.IndexOf(bones, hips)].inverse.MultiplyPoint3x4(Vector3.zero);
                        sb.Append($"    bind pose (mesh space): leftHand={V(bindHand)} hips={V(bindHips)} => in the mesh's own space the left hand is at x {(bindHand.x - bindHips.x):0.00}\n");
                    }
                }

                // what the local player's camera sees
                var cam = Camera.main;
                if (cam != null && head != null)
                {
                    var toCam = cam.transform.position - transform.position;
                    toCam.y = 0;
                    sb.Append($"  CAMERA '{cam.name}' at {V(cam.transform.position)}: avatar's forward is {Vector3.Angle(transform.forward, toCam):0} deg away from pointing at the camera (0 = facing the viewer, 180 = back to the viewer)\n");
                }
                // anything else moving it
                var others = new List<string>();
                foreach (var c in GetComponentsInChildren<MonoBehaviour>(true)) if (c != null && !(c is AvatarProbe)) others.Add(c.GetType().Name + (c.enabled ? "" : "(off)"));
                var counts = new Dictionary<string, int>();
                foreach (var o in others) counts[o] = counts.TryGetValue(o, out var k) ? k + 1 : 1;
                sb.Append("  components: ");
                foreach (var kv in counts) sb.Append($"{kv.Key}x{kv.Value} ");
                sb.Append('\n');
            }
            catch (Exception e)
            {
                sb.Append("  probe error: " + e + "\n");
            }
            Debug.Log(sb.ToString());
        }
    }
}
