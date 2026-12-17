using UnityEngine;

namespace Together.Avatars
{
    /// <summary>The body flying on wings: upright with the legs trailing when it hovers or goes slowly, laid out along the way it
    /// goes when fast, leaning into bends, rising and falling a little with each beat. The eyes stay where they are.</summary>
    public partial class AvatarBody
    {
        /// <summary>Set by the wings (Fly/Wings.cs) every frame they are worn.</summary>
        [System.NonSerialized] public bool flying;
        [System.NonSerialized] public Vector3 flyVelocity;
        [System.NonSerialized] public float flyFlat, flyTurn, flyBeat;
        float _flyW, _flyTilt, _flyRoll;
        /// <summary>For checking: how far the body is tipped forward.</summary>
        public float FlyTilt => _flyTilt * _flyW;

        void FlyPose()
        {
            _flyW = Mathf.MoveTowards(_flyW, flying ? 1f : 0f, Time.deltaTime * (flying ? 3f : 2.6f));
            if (_flyW <= 0f || _hips == null || _head == null || Animator == null || !Animator.isHuman) { _flyTilt = _flyRoll = 0; return; }
            var owner = transform.parent != null ? transform.parent : transform; float w = Mathf.SmoothStep(0, 1, _flyW), ease = 1f - Mathf.Exp(-5f * Time.deltaTime);
            var v = flyVelocity; float ahead = Vector3.Dot(v, owner.forward), across = new Vector2(v.x, v.z).magnitude, rise = Mathf.Atan2(v.y, Mathf.Max(across, 0.5f)) * Mathf.Rad2Deg;
            _flyTilt = Mathf.Lerp(_flyTilt, Mathf.Lerp(Mathf.Clamp(ahead * 3.2f, -14f, 18f), Mathf.Clamp(80f - rise, 18f, 132f), flyFlat), ease);
            _flyRoll = Mathf.Lerp(_flyRoll, Mathf.Clamp(-flyTurn * 0.32f, -42f, 42f) * Mathf.Lerp(0.2f, 1f, flyFlat), ease);
            var turn = Quaternion.AngleAxis(_flyRoll * w, owner.forward) * Quaternion.AngleAxis(_flyTilt * w, owner.right);
            _hips.rotation = turn * _hips.rotation;
            Vector3 up = turn * owner.up, fwd = turn * owner.forward, rt = turn * owner.right; float t = Time.time, up_ = 1f - flyFlat, sway = Mathf.Sin(t * 1.7f) * 0.05f + flyBeat * 0.07f;

            // legs: one a little bent when upright, both trailing when laid out
            FlyLimb(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, -up + fwd * (0.12f * up_ + sway * 0.6f) - rt * 0.05f, -up - fwd * (0.22f * up_ + 0.04f - sway) - rt * 0.02f, w);
            FlyLimb(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, -up + fwd * (0.42f * up_ - sway * 0.6f) + rt * 0.05f, -up - fwd * (0.72f * up_ + 0.04f + sway) + rt * 0.02f, w);
            FlyPoint(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, -up + fwd * 0.45f, w); FlyPoint(HumanBodyBones.RightFoot, HumanBodyBones.RightToes, -up + fwd * 0.45f, w);
            // arms: open a little when upright, back along the body when fast (whatever a hand is doing comes first)
            if (!leftHand.on) FlyLimb(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -up - rt * Mathf.Lerp(0.62f, 0.3f, flyFlat) - fwd * (0.1f + flyBeat * 0.06f), -up - rt * Mathf.Lerp(0.4f, 0.2f, flyFlat) + fwd * Mathf.Lerp(0.5f, 0.05f, flyFlat), w);
            if (!rightHand.on) FlyLimb(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, -up + rt * Mathf.Lerp(0.62f, 0.3f, flyFlat) - fwd * (0.1f + flyBeat * 0.06f), -up + rt * Mathf.Lerp(0.4f, 0.2f, flyFlat) + fwd * Mathf.Lerp(0.5f, 0.05f, flyFlat), w);
            // the face looks ahead, not at the ground
            float lift = Mathf.Clamp(_flyTilt, 0, 88f) * w * 0.82f;
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(-lift * 0.5f, rt) * _neck.rotation;
            _head.rotation = Quaternion.AngleAxis(-lift * (_neck != null ? 0.5f : 1f), rt) * _head.rotation;
            var want = owner.position + Vector3.up * (EyeHeight - 0.07f * EyeHeight / 1.45f + (ownerCamera != null ? 0f : -flyBeat * 0.05f));
            _hips.position += (want - _head.position) * w;
        }

        void FlyLimb(HumanBodyBones a, HumanBodyBones b, HumanBodyBones c, Vector3 upper, Vector3 lower, float w) { FlyPoint(a, b, upper, w); FlyPoint(b, c, lower, w); }
        void FlyPoint(HumanBodyBones bone, HumanBodyBones child, Vector3 way, float w)
        {
            var b = Animator.GetBoneTransform(bone); var c = Animator.GetBoneTransform(child); if (b == null || c == null) return;
            b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(c.position - b.position, way), w) * b.rotation;
        }
    }
}
