using UnityEngine;

namespace Together.Avatars
{
    /// <summary>The body flying on wings: upright with the legs trailing when it hovers or goes slowly, laid out along the way it
    /// goes when fast, leaning into bends, rising and falling a little with each beat. The eyes stay where they are.</summary>
    public partial class AvatarBody
    {
        /// <summary>Set by the wings (Fly/Wings.cs) every frame they are worn.</summary>
        [System.NonSerialized] public bool flying;
        /// <summary>Taken along by the air of the sky town, and how fast: laid out along the way it goes, like flying, with nothing to fly by.</summary>
        [System.NonSerialized] public bool carried; [System.NonSerialized] public Vector3 carriedV;
        [System.NonSerialized] public Vector3 flyVelocity;
        [System.NonSerialized] public float flyFlat, flyTurn, flyBeat;
        /// <summary>In flying shoes, not on wings: 1, one fist ahead when fast; 2, both.</summary>
        [System.NonSerialized] public float flySoar;
        /// <summary>On plane wings: banked this far over (degrees, + the right side down), said every frame it holds.</summary>
        [System.NonSerialized] public float flyBank; [System.NonSerialized] public int flyBankFrame = -9;
        float _hero;
        /// <summary>Down hard out of the sky: on one knee, a hand to the ground.</summary>
        public void Hero() { _hero = 0.95f; _dip = 0.40f * HipHeight / 0.85f; _dipFor = 0.55f; }
        float _flyW, _flyTilt, _flyRoll;
        /// <summary>Which way the face is turned in flight (the body's tip and lean, less what the neck lifts the head back).</summary>
        Quaternion _flyFace = Quaternion.identity;
        /// <summary>Where the phone is held, from the shoulders (Player/Hands.cs holds it there; Phone/PhoneDevice.cs says when).</summary>
        public static readonly Vector3 PhoneLocal = new Vector3(0.13f, -0.14f, 0.3f);
        /// <summary>In flight the phone is held before the face, from the head: the body may be laid out flat, head down in
        /// a dive or anything between, and "in front of the chest of somebody standing" is then inside it or behind it
        /// (her report of 2026-12-24: the avatar folding up, pushing the phone into itself).</summary>
        static readonly Vector3 PhoneFromHead = new Vector3(0.13f, -0.12f, 0.26f);
        /// <summary>For checking: how far the flying pose is on (0 to 1).</summary>
        public float FlyWeight => _flyW;
        /// <summary>For checking: how far the body is tipped forward.</summary>
        public float FlyTilt => _flyTilt * _flyW;

        void FlyPose()
        {
            if (carried && !flying) { flyVelocity = carriedV; flyFlat = Mathf.InverseLerp(3f, 12f, carriedV.magnitude) * 0.86f; flyTurn = flyBeat = flySoar = 0; }
            _flyW = Mathf.MoveTowards(_flyW, flying || carried ? 1f : 0f, Time.deltaTime * (flying || carried ? 3f : 2.6f));
            if (_flyW <= 0f || _hips == null || _head == null || Animator == null || !Animator.isHuman) { _flyTilt = _flyRoll = 0; return; }
            var owner = transform.parent != null ? transform.parent : transform; float w = Mathf.SmoothStep(0, 1, _flyW), ease = 1f - Mathf.Exp(-5f * Time.deltaTime);
            var v = flyVelocity; float ahead = Vector3.Dot(v, owner.forward), across = new Vector2(v.x, v.z).magnitude, rise = Mathf.Atan2(v.y, Mathf.Max(across, 0.5f)) * Mathf.Rad2Deg;
            _flyTilt = Mathf.Lerp(_flyTilt, Mathf.Lerp(Mathf.Clamp(ahead * 3.2f, -14f, 18f), flySoar > 0 ? Mathf.Clamp(84f - rise, 6f, 160f) : Mathf.Clamp(80f - rise, 18f, 132f), flyFlat), ease);
            bool banked = Time.frameCount - flyBankFrame <= 1;
            _flyRoll = Mathf.Lerp(_flyRoll, banked ? Mathf.Clamp(-flyBank, -80f, 80f) : Mathf.Clamp(-flyTurn * 0.32f, -42f, 42f) * Mathf.Lerp(0.2f, 1f, flyFlat), banked ? 1f - Mathf.Exp(-12f * Time.deltaTime) : ease);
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
            // in flying shoes a fist goes ahead, and both when bursting away
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 1f, flyFlat)) * w;
            if (flySoar > 0 && !rightHand.on) Fist(true, up, fwd, rt, reach * Mathf.Clamp01(flySoar)); if (flySoar > 1 && !leftHand.on) Fist(false, up, fwd, -rt, reach * Mathf.Clamp01(flySoar - 1));
            // the face looks ahead, not at the ground
            float lift = Mathf.Clamp(_flyTilt, 0, 88f) * w * 0.82f;
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(-lift * 0.5f, rt) * _neck.rotation;
            _head.rotation = Quaternion.AngleAxis(-lift * (_neck != null ? 0.5f : 1f), rt) * _head.rotation;
            _flyFace = Quaternion.AngleAxis(-lift, rt) * turn * owner.rotation;
            var want = owner.position + Vector3.up * (EyeHeight - 0.07f * EyeHeight / 1.45f + (ownerCamera != null ? 0f : -flyBeat * 0.05f));
            _hips.position += (want - _head.position) * w;
        }

        /// <summary>On its hands: 0 on its feet, 1 upside down; and how far it has walked on them (metres). Set by whoever
        /// owns the body every frame. The turning over itself is in tumble.</summary>
        [System.NonSerialized] public float handstand, handWalk;
        /// <summary>For checking: how far the palms are from the ground point they stand on, and how high the feet are over it.</summary>
        public float PalmsOff { get; private set; }
        public float FeetUp { get; private set; }

        /// <summary>Still upright here: the arms straight up past the ears, the legs together and straight, toes pointed, the head
        /// back to look at the floor between the hands. (Turned over next, in Tumble.)</summary>
        void HandstandArms()
        {
            if (handstand <= 0.001f || Animator == null || !Animator.isHuman) return;
            var o = transform.parent != null ? transform.parent : transform; Vector3 up = o.up, fwd = o.forward, rt = o.right; float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(handstand));
            // up it goes one leg first, the other after it; and down again the same way
            float split = 0.62f * Bow(handstand);
            float ph = handWalk * 9f, sway = Mathf.Sin(ph) * 0.05f * w;      // (walking: the weight goes from hand to hand)
            if (!leftHand.on) FlyLimb(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, up - rt * (0.1f + sway) + fwd * 0.04f, up - rt * 0.03f, w);
            if (!rightHand.on) FlyLimb(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, up + rt * (0.1f - sway) + fwd * 0.04f, up + rt * 0.03f, w);
            FlyLimb(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, -up - rt * 0.03f + fwd * (sway + split), -up - rt * 0.02f + fwd * (split * 0.55f), w);
            FlyLimb(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, -up + rt * 0.03f - fwd * (sway + split), -up + rt * 0.02f - fwd * (split * 1.5f), w);
            FlyPoint(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, -up + fwd * 0.12f, w); FlyPoint(HumanBodyBones.RightFoot, HumanBodyBones.RightToes, -up + fwd * 0.12f, w);
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(-14f * w, rt) * _neck.rotation;
            if (_head != null) _head.rotation = Quaternion.AngleAxis(-16f * w, rt) * _head.rotation;
        }

        /// <summary>Turned over: the palms go to the ground under where the body stands, so it turns and leans about its hands.
        /// Only as far as it really is turned over: somebody upright with their arms still up would be pulled into the
        /// ground by them. (And only what Tumble has moved is put back upright by the next frame: Untumble.)</summary>
        void HandstandPlant()
        {
            float over = _tumbled ? Mathf.Clamp01(Vector3.Angle(tumble * Vector3.up, Vector3.up) / 180f * 1.25f) : 0f, on = Mathf.Min(handstand, over);
            if (on <= 0.3f) { PalmsOff = 0; FeetUp = 0; return; }
            var pl = HandPosition(false); var pr = HandPosition(true); if (!pl.HasValue || !pr.HasValue) return;
            var o = transform.parent != null ? transform.parent : transform; float k = Mathf.InverseLerp(0.3f, 0.85f, on);
            var shift = (o.position - (pl.Value + pr.Value) / 2f) * k;
            transform.position += shift;
            if (ownerCamera != null && viewTumbles) ownerCamera.position += shift;
            PalmsOff = Mathf.Abs(((pl.Value + pr.Value) / 2f + shift - o.position).y);
            var lf = Bone(HumanBodyBones.LeftFoot); var rf = Bone(HumanBodyBones.RightFoot);
            if (lf != null && rf != null) FeetUp = (lf.position.y + rf.position.y) / 2f - o.position.y;
        }

        void Fist(bool right, Vector3 up, Vector3 fwd, Vector3 side, float k)
        {
            if (k <= 0) return; Vector3 rest = (-up + side * 0.3f).normalized, half = (side + fwd * 0.5f).normalized, ahead = (up + side * 0.14f + fwd * 0.2f).normalized;
            var way = k < 0.5f ? Vector3.Slerp(rest, half, k * 2) : Vector3.Slerp(half, ahead, k * 2 - 1);
            FlyLimb(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm, right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm, right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand, way, Vector3.Slerp(way, ahead, 0.5f), 1f);
        }

        /// <summary>The landing on one knee (the knees themselves are bent by Crouch).</summary>
        void HeroPose()
        {
            if (_hero <= 0 || Animator == null || !Animator.isHuman) return; _hero -= Time.deltaTime; float w = Mathf.SmoothStep(0, 1, Mathf.Min(Mathf.Clamp01((0.95f - _hero) * 9f), Mathf.Clamp01(_hero / 0.35f)));
            var o = transform.parent != null ? transform.parent : transform; Vector3 up = o.up, fwd = o.forward, rt = o.right;
            Turn(HumanBodyBones.Spine, rt, 34f * w); Turn(HumanBodyBones.Chest, rt, 16f * w); Turn(HumanBodyBones.Neck, rt, -24f * w);
            if (!rightHand.on) FlyLimb(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, -up + fwd * 0.25f + rt * 0.12f, -up + fwd * 0.1f, w);
            if (!leftHand.on) FlyLimb(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -rt * 0.8f - fwd * 0.75f + up * 0.15f, -rt * 0.5f - fwd * 0.9f + up * 0.3f, w);
        }

        void FlyLimb(HumanBodyBones a, HumanBodyBones b, HumanBodyBones c, Vector3 upper, Vector3 lower, float w) { FlyPoint(a, b, upper, w); FlyPoint(b, c, lower, w); }
        void FlyPoint(HumanBodyBones bone, HumanBodyBones child, Vector3 way, float w)
        {
            var b = Bone(bone); var c = Bone(child); if (b == null || c == null) return;
            b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(c.position - b.position, way), w) * b.rotation;
        }
    }
}
