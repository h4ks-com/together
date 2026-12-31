using UnityEngine;

namespace Together.Avatars
{
    /// <summary>The body's bones, looked up once, and the one way a limb of two bones is bent so that its end is where it
    /// should be. Everything that poses this body by hand goes through here.</summary>
    public partial class AvatarBody
    {
        internal sealed class LegBones
        {
            public Transform upper, lower, foot, toes;
            /// <summary>The knee's hinge, seen from the thigh (to its left as the leg stands straight).</summary>
            public Vector3 hinge = Vector3.left;
            /// <summary>Where the foot was, and how it was turned, before what is above it was moved.</summary>
            public Vector3 at, toesAt; public Quaternion rot = Quaternion.identity, toesRot = Quaternion.identity;
            public bool Whole;
        }
        internal sealed class ArmBones
        {
            public Transform shoulder, upper, lower, hand;
            /// <summary>The elbow's hinge, seen from the upper arm.</summary>
            public Vector3 hinge = Vector3.up;
            /// <summary>Index, middle, ring, little, thumb: three joints each (first to last), and each as the model was made (the hand open).</summary>
            public readonly Transform[] joints = new Transform[15];
            public readonly Quaternion[] open = new Quaternion[15];
            public bool Whole;
            public Transform Index => joints[0]; public Transform Middle => joints[3]; public Transform Little => joints[9];
            /// <summary>The palm: some way from the wrist to the knuckles.</summary>
            public Vector3 Palm => joints[3] != null ? Vector3.Lerp(hand.position, joints[3].position, 0.6f) : hand.position;
        }

        Transform[] _bones;
        /// <summary>The left (0) and the right (1).</summary>
        LegBones[] _legs; ArmBones[] _arms; Transform _spine, _chest;

        /// <summary>One of this body's bones, or null if the model has none such.</summary>
        public Transform Bone(HumanBodyBones b)
        {
            if (_bones == null) { if (Animator == null || !Animator.isHuman) return null; FindBones(); }
            return _bones[(int)b];
        }

        /// <summary>The body's size against a grown-up's of ordinary height.</summary>
        float Size => HipHeight / 0.85f;

        void FindBones()
        {
            _bones = new Transform[(int)HumanBodyBones.LastBone];
            for (int i = 0; i < _bones.Length; i++) _bones[i] = Animator.GetBoneTransform((HumanBodyBones)i);
            _spine = _bones[(int)HumanBodyBones.Spine]; _chest = _bones[(int)HumanBodyBones.Chest];
            _legs = new LegBones[2]; _arms = new ArmBones[2];
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                var l = _legs[i] = new LegBones
                {
                    upper = _bones[(int)(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg)],
                    lower = _bones[(int)(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg)],
                    foot = _bones[(int)(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot)],
                    toes = _bones[(int)(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes)],
                };
                l.Whole = l.upper != null && l.lower != null && l.foot != null;
                var a = _arms[i] = new ArmBones
                {
                    shoulder = _bones[(int)(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder)],
                    upper = _bones[(int)(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm)],
                    lower = _bones[(int)(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm)],
                    hand = _bones[(int)(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand)],
                };
                a.Whole = a.upper != null && a.lower != null && a.hand != null;
                var set = left ? LeftFingers : RightFingers;
                for (int f = 0; f < 5; f++) for (int j = 0; j < 3; j++) a.joints[f * 3 + j] = _bones[(int)set[f][j]];
            }
        }

        void ForgetBones() { _bones = null; _legs = null; _arms = null; }

        /// <summary>The model arrives standing with its arms out and its hands flat and open: each finger is remembered like
        /// that, as "open", and which way its elbows and knees fold.</summary>
        void RememberMade()
        {
            if (_arms == null) { Bone(HumanBodyBones.Hips); if (_arms == null) return; }
            for (int i = 0; i < 2; i++)
            {
                var a = _arms[i]; var l = _legs[i];
                for (int k = 0; k < 15; k++) if (a.joints[k] != null) a.open[k] = a.joints[k].localRotation;
                if (a.upper != null) a.hinge = Quaternion.Inverse(a.upper.rotation) * (transform.up * (i == 0 ? -1f : 1f));
                if (l.upper != null) l.hinge = Quaternion.Inverse(l.upper.rotation) * -transform.right;
            }
        }

        // ------------------------------------------------------------------ a limb of two bones

        /// <summary>Bends a limb (hip, knee, ankle; or shoulder, elbow, palm) so that its end comes to a place, the joint in
        /// its middle going this way. Each bone is turned with its hinge kept in hand: the upper one to point at the knee with
        /// the knee's hinge square to the leg's plane, then the lower one to point at the end about that same hinge. (Turning
        /// a bone "the shortest way" leaves its roll to chance, and near a fully bent knee the shin flipped round the inside:
        /// the legs looked crossed.) Returns how far short of the place it fell.</summary>
        /// <param name="end">Where the limb's end is now.</param>
        /// <param name="hinge">The joint's hinge as the limb is now.</param>
        /// <param name="spare">Which way the joint goes if the way asked is along the limb itself.</param>
        static float BendLimb(Transform upper, Transform lower, Vector3 end, Vector3 to, Vector3 way, Vector3 hinge, Vector3 spare, float slack = 0.003f)
        {
            Vector3 S = upper.position, se = lower.position - S, ef = end - S - se;
            float a = se.magnitude, b = ef.magnitude;
            if (a < 1e-4f || b < 1e-4f) return 0f;
            var off = to - S; float far = off.magnitude;
            float d = Mathf.Clamp(far, Mathf.Abs(a - b) + 0.01f, a + b - slack);
            var dir = far > 1e-4f ? off / far : (end - S).normalized;
            var knee = Vector3.ProjectOnPlane(way, dir);
            if (knee.sqrMagnitude < 1e-6f) knee = Vector3.ProjectOnPlane(spare, dir);
            if (knee.sqrMagnitude < 1e-6f) return 0f;
            knee.Normalize();
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var kneeAt = dir * (a * cosA) + knee * (a * Mathf.Sqrt(1f - cosA * cosA));
            var h = Vector3.Cross(dir, knee);
            var q = Quaternion.LookRotation(kneeAt, h) * Quaternion.Inverse(Quaternion.LookRotation(se, hinge));
            upper.rotation = q * upper.rotation;
            var toEnd = dir * d - q * se; var now = q * ef;
            if (toEnd.sqrMagnitude > 1e-8f)
                lower.rotation = Quaternion.LookRotation(toEnd, h) * Quaternion.Inverse(Quaternion.LookRotation(now, h)) * lower.rotation;
            return Mathf.Max(0f, far - (a + b));
        }

        // ------------------------------------------------------------------ fingers

        static readonly HumanBodyBones[][] RightFingers =
        {
            new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
            new[] { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal },
        };
        static readonly HumanBodyBones[][] LeftFingers =
        {
            new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
            new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
            new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
            new[] { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
            new[] { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal },
        };
        static readonly float[] FistFingers = { 75f, 95f, 65f }, FistThumb = { 30f, 25f, 45f };

        /// <summary>The fingers open, as the model was made, whatever the animation is doing with them (by weight w).</summary>
        void OpenFingers(bool right, float w)
        {
            var a = _arms[right ? 1 : 0];
            for (int k = 0; k < 15; k++) { var t = a.joints[k]; if (t != null) t.localRotation = Quaternion.Slerp(t.localRotation, a.open[k], w); }
        }

        /// <summary>Closes the fingers towards the palm, joint by joint, by g (0 open, 1 a fist). The palm's facing is
        /// worked out from the knuckles, so it works whatever way the model's finger bones are set up.</summary>
        void CurlFingers(bool right, float g, float[] folds = null, float[] thumbFolds = null, float grip = -1f)
        {
            var h = _arms[right ? 1 : 0];
            Transform index = h.Index, middle = h.Middle, little = h.Little;
            if (h.hand == null || index == null || middle == null || little == null) return;
            var along = (middle.position - h.hand.position).normalized;      // wrist to knuckles
            var thumbward = (index.position - little.position).normalized;
            var palm = Vector3.Cross(along, thumbward).normalized * (right ? 1f : -1f);
            // Each finger folds about its own knuckle line: one axis per finger, worked out once from the open hand
            // (across the finger, in the plane of the palm), and used for all three of its joints, so the finger rolls
            // up on itself the way a real one does. The thumb folds across the front of the palm.
            // (With a grip given: a hand never closes all at once, the little finger is last; and open it is never flat,
            // the fingers lie a little curled, each more than the one before.)
            float[] angles = folds ?? FistFingers, thumbAngles = thumbFolds ?? FistThumb;
            for (int f = 0; f < 5; f++)
            {
                Transform first = h.joints[f * 3], second = h.joints[f * 3 + 1];
                if (first == null || second == null) continue;
                var axis = Vector3.Cross((second.position - first.position).normalized, palm);
                if (axis.sqrMagnitude < 1e-6f) continue;
                axis.Normalize();
                float by = grip < 0f ? g : g * Mathf.Max(Mathf.Clamp01(grip * 1.2f - 0.2f * (f == 4 ? 0.6f : f / 3f)), (f == 4 ? 0.05f : 0.09f + 0.035f * f) * (1f - grip));
                for (int j = 0; j < 3; j++)
                {
                    var bone = h.joints[f * 3 + j];
                    if (bone != null) bone.rotation = Quaternion.AngleAxis((f == 4 ? thumbAngles[j] : angles[j]) * by, axis) * bone.rotation;
                }
            }
        }
    }
}
