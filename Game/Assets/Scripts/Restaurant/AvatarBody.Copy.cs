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
            bool was = gameObject.activeSelf;
            if (was) gameObject.SetActive(false);      // (the copy starts put away too, so nothing of it runs before it is set up)
            var go = Instantiate(gameObject, transform.position, Quaternion.identity);
            if (was) gameObject.SetActive(true);
            go.name = "Avatar (" + label + ")";
            // what the loader left on the pattern is the pattern's: the copy owns none of it (else taking a diner away
            // would destroy the textures every copy shares), and its eyes and face are found again for itself
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && (mb.GetType().Name == "RuntimeGltfInstance" || mb is AvatarEyes || mb is AvatarMeasure || mb is AvatarFace)) DestroyImmediate(mb);
            go.SetActive(true);
            var body = go.GetComponent<AvatarBody>();
            body.Vrm = go.GetComponent<Vrm10Instance>();
            body.Animator = go.GetComponent<Animator>();
            body._openFingers.Clear(); body._rest.Clear();
            body._eyesMove = false; body._lookByFace = false; body._eyeNote = "";
            BindPose(go.transform);
            if (body.Animator != null && body.Animator.avatar != null && body.Animator.avatar.isHuman)
            {
                var head = body.Animator.GetBoneTransform(HumanBodyBones.Head);
                var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
                body._head = head; body._hips = hips;
                body._neck = body.Animator.GetBoneTransform(HumanBodyBones.Neck);
                foreach (var set in new[] { RightFingers, LeftFingers })
                    foreach (var finger in set)
                        foreach (var joint in finger)
                        {
                            var t = body.Animator.GetBoneTransform(joint);
                            if (t != null) body._openFingers[t] = t.localRotation;
                        }
                if (head != null) body.EyeHeight = head.position.y - go.transform.position.y + 0.07f;
                body.RememberRest();
                body.RememberFeet();
                body.Face = AvatarFace.Build(body.Vrm, head, body._eyesMove);
                if (!body._eyesMove && body.Face.CanLook) { body._eyesMove = true; body._lookByFace = true; }
                if (hips != null) body.HipHeight = hips.position.y - go.transform.position.y;
                if (_motion == null) _motion = Resources.Load<RuntimeAnimatorController>("AvatarMotion");
                body.Animator.runtimeAnimatorController = _motion;
                body.Animator.applyRootMotion = false;
                body.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                body.Animator.Rebind();
                Together.Media.Footsteps.On(body);
            }
            return body;
        }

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

