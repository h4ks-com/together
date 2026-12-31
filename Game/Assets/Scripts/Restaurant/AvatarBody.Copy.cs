using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>More than one person in the same body (the restaurant's diners): a loaded avatar kept out of sight as a
    /// pattern, and copies made from it that share its meshes, materials and textures, each set up as a freshly loaded
    /// body is (standing in the pose it was made in, its face, its eyes, its walk).</summary>
    public partial class AvatarBody
    {
        /// <summary>Keeps this body as a pattern to copy: put away out of sight, and never animated.</summary>
        public void KeepAsPattern()
        {
            gameObject.SetActive(false);
            transform.SetPositionAndRotation(new Vector3(0, -200f, 0), Quaternion.identity);
        }

        /// <summary>A new body like this one (a pattern: KeepAsPattern). The pattern must outlive its copies: they share
        /// what it is made of.</summary>
        public AvatarBody Copy(string label)
        {
            AvatarBody got = null; var work = CopySteps(b => got = b); while (work.MoveNext()) { }
            got.WakeCopy(label); return got;
        }

        /// <summary>The same, a step at a time, for whoever makes it while the game goes on (Restaurant/Looks.cs): all of it in one frame held the
        /// game up for a tenth of a second whenever somebody came into sight. The body is asleep, far under the world, till WakeCopy.</summary>
        internal IEnumerator CopySteps(System.Action<AvatarBody> done)
        {
            bool was = gameObject.activeSelf;
            if (was) gameObject.SetActive(false);      // (the copy starts put away too, so nothing of it runs before it is set up)
            var go = Instantiate(gameObject, transform.position, Quaternion.identity);
            if (was) gameObject.SetActive(true);
            go.name = "Avatar (being made)"; var body = go.GetComponent<AvatarBody>(); body.enabled = false; body.Vrm = go.GetComponent<Vrm10Instance>(); if (body.Vrm != null) body.Vrm.enabled = false;
            yield return null; if (go == null) { done(null); yield break; }
            // what the loader left on the pattern is the pattern's: the copy owns none of it (else taking a diner away
            // would destroy the textures every copy shares), and its eyes and face are found again for itself
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && (mb.GetType().Name == "RuntimeGltfInstance" || mb is AvatarEyes || mb is AvatarMeasure || mb is AvatarFace || mb is Strands)) DestroyImmediate(mb);
            // (without its movements till the end, so that it stands as it was made while its bones and face are being learned)
            body.Animator = go.GetComponent<Animator>(); if (body.Animator != null) body.Animator.runtimeAnimatorController = null;
            go.SetActive(true); yield return null; if (go == null) { done(null); yield break; }
            body.ForgetBones(); body._rest.Clear();
            body._eyesMove = false; body._lookByFace = false; body._eyeNote = "";
            BindPose(go.transform); yield return null; if (go == null) { done(null); yield break; }
            if (body.Animator != null && body.Animator.avatar != null && body.Animator.avatar.isHuman)
            {
                var head = body.Bone(HumanBodyBones.Head);
                var hips = body.Bone(HumanBodyBones.Hips);
                body._head = head; body._hips = hips;
                body._neck = body.Bone(HumanBodyBones.Neck);
                body.RememberMade();
                if (head != null) body.EyeHeight = head.position.y - go.transform.position.y + 0.07f;
                body.RememberRest();
                body.RememberFeet(); yield return null; if (go == null) { done(null); yield break; }
                body.Face = AvatarFace.Build(body.Vrm, head, body._eyesMove);
                if (!body._eyesMove && body.Face.CanLook) { body._eyesMove = true; body._lookByFace = true; }
                if (hips != null) body.HipHeight = hips.position.y - go.transform.position.y;
                yield return null; if (go == null) { done(null); yield break; }
                // (its springs and expressions: the model's own part would make them all when it first wakes)
                if (body.Vrm != null && body.Vrm.Vrm != null) { var _ = body.Vrm.Runtime; }
                yield return null; if (go == null) { done(null); yield break; }
                if (_motion == null) _motion = Resources.Load<RuntimeAnimatorController>("AvatarMotion");
                body.Animator.runtimeAnimatorController = _motion;
                body.Animator.applyRootMotion = false;
                body.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                body.Animator.Rebind();
                Together.Media.Footsteps.On(body);
            }
            done(body);
        }

        /// <summary>A copy that is ready goes to whoever wears it.</summary>
        internal void WakeCopy(string label) { gameObject.name = "Avatar (" + label + ")"; if (Vrm != null) Vrm.enabled = true; enabled = true; }

        /// <summary>Stands a model's bones as its skin was made on them (the pose it loads in), whatever pose it was copied in.</summary>
        static void BindPose(Transform root)
        {
            var at = new Dictionary<Transform, Matrix4x4>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null) continue;
                var binds = mesh.bindposes; var bones = smr.bones;
                var parent = smr.transform.localToWorldMatrix;
                for (int i = 0; i < bones.Length && i < binds.Length; i++)
                    if (bones[i] != null && !at.ContainsKey(bones[i])) at[bones[i]] = parent * binds[i].inverse;
            }
            // parents first, so a child set afterwards stays where it is put
            foreach (var kv in at.OrderBy(kv => Depth(kv.Key)))
            {
                var m = kv.Value;
                kv.Key.SetPositionAndRotation(m.GetColumn(3), m.rotation);
            }
        }

        static int Depth(Transform t) { int d = 0; while (t.parent != null) { d++; t = t.parent; } return d; }
    }
}

