using UnityEngine;

namespace Together.Avatars
{
    /// <summary>The body on a bicycle, a board or a scooter: hips on the saddle (or over the board), back leaning as far
    /// as it takes to hold the bars, feet on the pedals as they go round, head up and looking ahead.</summary>
    public partial class AvatarBody
    {
        /// <summary>Where a ride wants its rider's body this frame (set by Ride). Points are in the world.</summary>
        public class RidingPose
        {
            /// <summary>The way the ride faces, tipped and leaning as it is.</summary>
            public Quaternion frame = Quaternion.identity;
            public Vector3 seat;
            /// <summary>On their feet: the body turned this far to the right of the way they go, knees bent by so much (metres).</summary>
            public bool standing;
            public float turn, bend;
            /// <summary>The back's lean forward, and whether to lean further if the hands can't reach.</summary>
            public float lean;
            public bool reach;
            /// <summary>Under the ball of each foot, the way each foot faces, and how far its toes point down.</summary>
            public Vector3 left, right;
            public Quaternion leftFrame = Quaternion.identity, rightFrame = Quaternion.identity;
            public float leftToe, rightToe;
        }

        /// <summary>Set while riding (null: not).</summary>
        [System.NonSerialized] public RidingPose riding;
        RidingPose _wasRiding;
        float _rideW, _rideLean, _rideSlide;
        /// <summary>For checking: how far each foot ended up from where it should be, and the back's lean.</summary>
        public Vector2 RideMiss { get; private set; }
        public float RideLean => _rideLean;

        readonly Quaternion[] _footRest = { Quaternion.identity, Quaternion.identity };
        readonly float[] _ankle = { 0.08f, 0.08f }, _ball = { 0.11f, 0.11f };

        /// <summary>How the feet stand flat on the floor on this model (it has just loaded, standing).</summary>
        void RememberFeet()
        {
            if (Animator == null || !Animator.isHuman) return;
            for (int i = 0; i < 2; i++)
            {
                var foot = Bone(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var toes = Bone(i == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                if (foot == null) continue;
                _footRest[i] = Quaternion.Inverse(transform.rotation) * foot.rotation;
                _ankle[i] = Mathf.Clamp(foot.position.y - transform.position.y, 0.03f, 0.22f);
                _ball[i] = toes != null ? Mathf.Clamp(Vector3.Dot(toes.position - foot.position, transform.forward), 0.04f, 0.2f) : 0.11f * HipHeight / 0.85f;
            }
        }

        // how it sat last, by where its owner was then: what it comes out of when it gets off
        readonly RidingPose _keptRide = new RidingPose(), _outRide = new RidingPose(); bool _rideOut;
        void KeepRide(RidingPose r, Transform o)
        {
            var k = _keptRide; var q = Quaternion.Inverse(o.rotation); k.frame = q * r.frame; k.leftFrame = q * r.leftFrame; k.rightFrame = q * r.rightFrame; k.seat = q * (r.seat - o.position); k.left = q * (r.left - o.position); k.right = q * (r.right - o.position);
            k.standing = r.standing; k.turn = r.turn; k.bend = r.bend; k.lean = r.lean; k.leftToe = r.leftToe; k.rightToe = r.rightToe;
        }
        RidingPose LastRide(Transform o)
        {
            var r = _outRide; var k = _keptRide; var q = o.rotation; r.frame = q * k.frame; r.leftFrame = q * k.leftFrame; r.rightFrame = q * k.rightFrame; r.seat = o.position + q * k.seat; r.left = o.position + q * k.left; r.right = o.position + q * k.right;
            r.standing = k.standing; r.turn = k.turn; r.bend = k.bend; r.lean = k.lean; r.leftToe = k.leftToe; r.rightToe = k.rightToe; r.reach = false; return r;
        }
        /// <summary>Work that goes on by itself once begun.</summary>
        void WorkStep() { DigStep(); }

        void RidePose()
        {
            WorkStep(); WorkPose();
            if (_hips == null || Animator == null || !Animator.isHuman) { _wasRiding = null; _rideW = 0; return; }
            var place = transform.parent != null ? transform.parent : transform;
            if (riding == null)
            {
                // off it: the body comes out of the seat as it went into it, taken along by whoever's body it is
                if (_wasRiding == null || _rideW <= 0f || Flopped || seated || _swimW > 0.3f) { _wasRiding = null; _rideW = 0; return; }
                _rideW = Mathf.MoveTowards(_rideW, 0f, Time.deltaTime * 3.8f); _rideOut = true;
            }
            else
            {
                if (_wasRiding != riding || _rideOut) { if (_wasRiding != riding) { _rideW = 0; _rideLean = riding.lean; _rideSlide = 0; } _wasRiding = riding; _rideOut = false; }
                _rideW = Mathf.MoveTowards(_rideW, 1f, Time.deltaTime * 3.5f); KeepRide(riding, place);
            }
            float w = Mathf.SmoothStep(0, 1, _rideW);
            var r = riding ?? LastRide(place);
            float size = HipHeight / 0.85f;
            var body = r.frame * Quaternion.Euler(0, r.turn, 0);
            Vector3 up = r.frame * Vector3.up, across = body * Vector3.right;

            // the hips
            var at = r.standing ? (r.left * 0.58f + r.right * 0.42f) : r.seat + up * (0.12f * size);
            if (r.standing)
            {
                float stand = HipHeight * 0.97f - r.bend * size;
                at += up * stand;
                if (up.y > 0.8f) at.y = Mathf.Max(at.y, r.left.y + stand * 0.9f);      // (a foot down to push doesn't drop the whole body; not on a ramp's wall, where up is not up)
            }
            // short arms: if leaning as far as a back goes still leaves the hands off the bars, they sit further forward
            if (r.reach && !r.standing && _rideW >= 1f && _rideLean > 55f)
                _rideSlide = Mathf.Min(0.15f, _rideSlide + Mathf.Max(0, Mathf.Max(leftHand.miss, rightHand.miss) - 0.015f) * 5f * Time.deltaTime);
            at += r.frame * Vector3.forward * _rideSlide;
            var rel = Quaternion.Inverse(transform.rotation) * _hips.rotation;
            float tilt = r.standing ? 0.15f : 0.35f;
            _hips.position = Vector3.Lerp(_hips.position, at, w);
            _hips.rotation = Quaternion.Slerp(_hips.rotation, body * rel, w);

            // the back: as far forward as it takes for the hands to reach what they hold
            var spine = Bone(HumanBodyBones.Spine);
            var chest = Bone(HumanBodyBones.Chest);
            float lean = r.lean;
            if (r.reach)
                for (int i = 0; i < 2; i++)
                {
                    var c = i == 0 ? leftHand : rightHand;
                    var sh = Bone(i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                    var el = Bone(i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    var palm = HandPosition(i == 1);
                    if (!c.worldTarget.HasValue || sh == null || el == null || !palm.HasValue) continue;
                    float arm = ((el.position - sh.position).magnitude + (palm.Value - el.position).magnitude) * 0.95f;
                    for (; lean < 62f; lean += 2f)
                        if ((_hips.position + Quaternion.AngleAxis(lean, across) * (sh.position - _hips.position) - c.worldTarget.Value).magnitude <= arm) break;
                }
            _rideLean = Mathf.Lerp(_rideLean, lean, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float L = _rideLean * w;
            _hips.rotation = Quaternion.AngleAxis(L * tilt, across) * _hips.rotation;
            float back = L * (1f - tilt), twist = -r.turn * w;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(twist * 0.15f, up) * Quaternion.AngleAxis(back * (chest != null ? 0.6f : 1f), across) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(twist * 0.15f, up) * Quaternion.AngleAxis(back * 0.4f, across) * chest.rotation;
            // the head stays up and looks the way they go
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(twist * 0.3f, up) * Quaternion.AngleAxis(-L * 0.45f, across) * _neck.rotation;
            if (_head != null) _head.rotation = Quaternion.AngleAxis(twist * (_neck != null ? 0.4f : 0.7f), up) * Quaternion.AngleAxis(-L * (_neck != null ? 0.45f : 0.9f), across) * _head.rotation;

            // the legs
            float ml = Leg(0, r.left, r.leftFrame, r.leftToe, body, w), mr = Leg(1, r.right, r.rightFrame, r.rightToe, body, w);
            RideMiss = new Vector2(ml, mr);
        }

        /// <summary>Puts one foot where it should be: thigh and shin bent at the knee (forwards, a little out), the sole on
        /// the spot, heel lifting if the leg is short. Returns how far short it fell.</summary>
        float Leg(int i, Vector3 sole, Quaternion footFrame, float toe, Quaternion body, float w)
        {
            var l = _legs != null ? _legs[i] : null;
            if (l == null || !l.Whole) return 0;
            Vector3 S = l.upper.position, E = l.lower.position, F = l.foot.position;
            float full = (E - S).magnitude + (F - E).magnitude;
            Quaternion turned; Vector3 ankle;
            while (true)
            {
                turned = footFrame * Quaternion.Euler(toe, 0, 0);
                ankle = sole + turned * new Vector3(0, _ankle[i], -_ball[i]);
                if ((ankle - S).magnitude <= full * 0.995f || toe >= 44f) break;
                toe += 4f;
            }
            float miss = Mathf.Max(0, (ankle - S).magnitude - full);
            BendLimb(l.upper, l.lower, F, Vector3.Lerp(F, ankle, w), body * new Vector3(i == 0 ? -0.16f : 0.16f, 0.25f, 1f), body * Vector3.left, body * Vector3.up);
            l.foot.rotation = Quaternion.Slerp(l.foot.rotation, turned * _footRest[i], w);
            return miss;
        }
    }
}
