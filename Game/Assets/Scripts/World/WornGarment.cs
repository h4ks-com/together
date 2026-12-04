using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Fits a jacket's small skeleton to an avatar's humanoid bones and keeps it there. The jacket was tailored on a
    /// standard fitting body, so each bone is moved, turned and scaled to the matching bone of whoever wears it.
    /// </summary>
    public class WornGarment : MonoBehaviour
    {
        struct Link
        {
            public Transform garment, body;
            public Quaternion offset;       // garment rotation relative to the body bone, captured at fitting
            public Vector3 scale;
        }

        static readonly (string name, HumanBodyBones bone, string child, HumanBodyBones bodyChild)[] Map =
        {
            ("Hips", HumanBodyBones.Hips, "Spine", HumanBodyBones.Spine),
            ("Spine", HumanBodyBones.Spine, "Chest", HumanBodyBones.Chest),
            ("Chest", HumanBodyBones.Chest, "Neck", HumanBodyBones.Neck),
            ("Neck", HumanBodyBones.Neck, null, HumanBodyBones.Head),
            ("LeftUpperArm", HumanBodyBones.LeftUpperArm, "LeftLowerArm", HumanBodyBones.LeftLowerArm),
            ("LeftLowerArm", HumanBodyBones.LeftLowerArm, null, HumanBodyBones.LeftHand),
            ("RightUpperArm", HumanBodyBones.RightUpperArm, "RightLowerArm", HumanBodyBones.RightLowerArm),
            ("RightLowerArm", HumanBodyBones.RightLowerArm, null, HumanBodyBones.RightHand),
        };

        // lengths of the fitting body's limbs, in metres (see Art/Jackets/fitting_body.json)
        const float FitUpperArm = 0.287f, FitLowerArm = 0.276f, FitShoulderHalf = 0.17f, FitSpine = 0.28f;

        readonly List<Link> _links = new List<Link>();

        /// <summary>Call once, while the avatar is standing in its rest pose (arms out).</summary>
        public void Fit(Animator body)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) bones[t.name] = t;

            float upper = Dist(body, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm);
            float lower = Dist(body, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            float shoulderHalf = Dist(body, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm) * 0.5f;
            float spine = Dist(body, HumanBodyBones.Hips, HumanBodyBones.Neck);
            float torso = shoulderHalf > 0 ? shoulderHalf / FitShoulderHalf : 1f;
            float tall = spine > 0 ? spine / (FitSpine + 0.22f) : torso;

            foreach (var (name, bone, child, bodyChild) in Map)
            {
                if (!bones.TryGetValue(name, out var g)) continue;
                var b = body.GetBoneTransform(bone);
                if (b == null) continue;
                g.SetParent(transform, true);          // flat: every jacket bone is driven on its own

                // turn the jacket bone so it points the way the avatar's bone points (the fitting body's arms sit lower)
                var gc = child != null && bones.TryGetValue(child, out var gct) ? gct : null;
                var bc = body.GetBoneTransform(bodyChild);
                var world = g.rotation;
                if (gc != null && bc != null)
                    world = Quaternion.FromToRotation(gc.position - g.position, bc.position - b.position) * world;

                Vector3 scale;
                if (name.Contains("UpperArm")) scale = Vector3.one * (upper > 0 ? upper / FitUpperArm : 1f);
                else if (name.Contains("LowerArm")) scale = Vector3.one * (lower > 0 ? lower / FitLowerArm : 1f);
                else scale = new Vector3(torso, tall, torso);

                _links.Add(new Link { garment = g, body = b, offset = Quaternion.Inverse(b.rotation) * world, scale = scale });
            }
            LateUpdate();
        }

        static float Dist(Animator a, HumanBodyBones x, HumanBodyBones y)
        {
            var p = a.GetBoneTransform(x);
            var q = a.GetBoneTransform(y);
            return p != null && q != null ? Vector3.Distance(p.position, q.position) : 0f;
        }

        void LateUpdate()
        {
            foreach (var l in _links)
            {
                if (l.body == null) continue;
                l.garment.SetPositionAndRotation(l.body.position, l.body.rotation * l.offset);
                l.garment.localScale = l.scale;
            }
        }
    }
}
