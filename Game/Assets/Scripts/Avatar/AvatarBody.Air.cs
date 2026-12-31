using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// A jump, as a body does one: the feet stay down while the legs stretch and push, one knee comes up and the arms swing up with
    /// it; over the top the knees hang loose; coming down the legs reach for the ground and the arms go out. A long fall
    /// has the arms going round, and in a tuck the knees are held. The owner has left the ground at once all the while.
    /// </summary>
    public partial class AvatarBody
    {
        float _airT, _airV, _armsUp; bool _wasUp; int _leadFoot; readonly Vector3[] _pushOff = new Vector3[2];

        void AirPose()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f); var owner = transform.parent != null ? transform.parent : transform; Vector3 up = owner.up, fwd = owner.forward, right = owner.right, o = owner.position; float size = Size, k;
            if (airborne && !_wasUp) _airV = Mathf.Max(0f, _gone0.y / dt); else if (airborne && Mathf.Abs(_gone0.y) < 3f * size) _airV = Mathf.Lerp(_airV, _gone0.y / dt, 1f - Mathf.Exp(-22f * dt));
            if (airborne && !_wasUp)
            {
                _airT = 0f;
                if (_legs != null && _legs[0].Whole && _legs[1].Whole)
                {
                    _leadFoot = Vector3.Dot(_legs[0].foot.position - _legs[1].foot.position, fwd) > 0f ? 0 : 1;
                    for (int i = 0; i < 2; i++) _pushOff[i] = _legs[i].foot.position + fwd * _ball[i] - up * _ankle[i] - o;
                }
            }
            if (!airborne && _wasUp && !mine && _airT > 0.12f) Landed(-_airV);      // (nobody tells of others how hard they came down: it is seen)
            _wasUp = airborne; if (airborne) _airT += dt;
            _airW = Mathf.MoveTowards(_airW, airborne ? 1f : 0f, dt * (airborne ? 11f : 12f)); _armsUp = Mathf.MoveTowards(_armsUp, airborne ? 1f : 0f, dt * (airborne ? 6.5f : 3.6f));
            _tuckNow = Mathf.Lerp(_tuckNow, tuck, 1f - Mathf.Exp(-11f * dt)); k = _tuckNow; _dipFor -= dt;
            if (_airW < 0.001f && _armsUp < 0.001f || _hips == null || _legs == null || Animator == null || !Animator.isHuman) return;
            float w = Mathf.SmoothStep(0, 1, _airW), wa = Mathf.SmoothStep(0, 1, _armsUp), rise = Smooth(0.2f, 2.6f, _airV) * (1f - k), fall = Smooth(0.2f, 2.7f, -_airV) * (1f - k), hard = Smooth(3f, 7f, -_airV), far = Smooth(0.75f, 1.3f, _airT) * Smooth(3.5f, 7.5f, -_airV) * (1f - k), push = airborne ? 1f - Smooth(0.05f, 0.2f, _airT) : 0f;
            // the back rounds into the tuck; pushing off it is long, coming down it bows a little
            float bow = -5f * rise + 8f * fall; Turn(HumanBodyBones.Spine, right, (26f * k + bow * 0.6f) * w); Turn(HumanBodyBones.Chest, right, (18f * k + bow * 0.4f) * w); Turn(HumanBodyBones.Neck, right, (22f * k - bow) * w);
            _windmill += dt * (6f + 3.5f * far) * _own;
            for (int i = 0; i < 2 && w > 0.001f; i++)
            {
                float s = i == 0 ? -1f : 1f; var thigh = _legs[i].upper; if (thigh == null) continue; bool lead = i == _leadFoot;
                // (how far down, how far forward) going up, over the top, coming down
                Vector2 r = lead ? new Vector2(0.60f, 0.20f) : new Vector2(0.83f, -0.15f), t = lead ? new Vector2(0.62f, 0.17f) : new Vector2(0.70f, -0.12f), f = lead ? new Vector2(0.91f, 0.15f) : new Vector2(0.90f, 0.04f);
                var p = Vector2.Lerp(Vector2.Lerp(t, r, rise), f, fall); p.y += far * 0.13f * Mathf.Sin(_windmill * 0.8f + (lead ? 0f : 3.1f)); p.x -= far * 0.05f * (1f + Mathf.Cos(_windmill * 0.8f + (lead ? 0f : 3.1f)));
                var loose = thigh.position - up * (p.x * HipHeight) + fwd * (p.y * size) + right * (s * 0.035f * size); var tight = thigh.position - up * (0.26f * size) + fwd * (0.24f * size) + right * (s * 0.03f * size);
                var sole = Vector3.Lerp(loose, tight, k); float toe = Mathf.Lerp(Mathf.Lerp(26f, lead ? 14f : 38f, rise), 12f, fall); toe = Mathf.Lerp(toe, 38f, k);
                if (push > 0f) { _pushOff[i] -= _gone0; sole = Vector3.Lerp(sole, o + _pushOff[i], push); toe = Mathf.Lerp(toe, 30f * (1f - push), push); }
                Leg(i, sole, owner.rotation, toe, owner.rotation, w);
            }
            for (int i = 0; i < 2 && wa > 0.001f; i++)
            {
                bool isRight = i == 1; var a = _arms[i]; float free = wa * (1f - Taken(i)) * (1f - Mathf.Clamp01(handstand)); if (!a.Whole || free < 0.001f) continue;      // (a hand that is holding something keeps hold of it)
                var side = isRight ? right : -right; float at = _windmill + (isRight ? 0f : 2.1f), odd = (isRight ? 1f : -1f) * 0.1f, other = (isRight ? 1 : 0) == _leadFoot ? -1f : 1f;      // (against the leg in front)
                Vector3 u1 = fwd * (0.42f + 0.42f * other) - up * (0.5f - 0.2f * other) + side * 0.36f, l1 = fwd * 0.8f + up * (0.3f + 0.3f * other) - side * 0.05f, u2 = side * 0.6f - up * (0.75f + odd) + fwd * (0.05f + 0.2f * other), l2 = side * 0.25f - up * 0.25f + fwd * 0.8f, u3 = side * (0.66f + 0.3f * hard) - up * (0.6f + odd - 0.6f * hard) + fwd * (0.12f + 0.15f * other), l3 = side * (0.35f + 0.3f * hard) + up * (0.05f + 0.35f * hard) + fwd * 0.75f;
                Vector3 upper = Vector3.Slerp(Vector3.Slerp(u2.normalized, u1.normalized, rise), u3.normalized, fall), lower = Vector3.Slerp(Vector3.Slerp(l2.normalized, l1.normalized, rise), l3.normalized, fall);
                if (far > 0f) { upper = Vector3.Slerp(upper, (side * 1.1f + up * (0.35f + 0.45f * Mathf.Sin(at)) + fwd * (0.45f * Mathf.Cos(at))).normalized, far); lower = Vector3.Slerp(lower, (side * 0.8f + up * (0.75f + 0.4f * Mathf.Sin(at + 0.8f)) + fwd * 0.25f).normalized, far); }
                upper = Vector3.Slerp(upper, (fwd * 0.9f - up * 0.5f + side * 0.32f).normalized, k); lower = Vector3.Slerp(lower, (fwd * 0.5f - up * 0.5f - side * 0.7f).normalized, k);      // (tucked: round the shins, the way an elbow bends)
                Aim(a.upper, a.lower.position - a.upper.position, upper, free); Aim(a.lower, a.hand.position - a.lower.position, lower, free);
                if (isRight) TrueElbow(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Vector3.down, free * k); else TrueElbow(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, Vector3.up, free * k);
            }
        }

        // ------------------------------------------------------------------ throwing

        float _threwT = 9f, _threwHard; Vector3 _threwWay, _threwFrom; bool _threwRight;
        /// <summary>A thing has just been thrown from this hand, this way, this fast: the arm goes on after it and the body with the arm.</summary>
        public void Threw(bool right, Vector3 velocity)
        {
            float v = velocity.magnitude; if (v < 2f || Flopped || HandsBusy || _arms == null || !_arms[right ? 1 : 0].Whole) return; var owner = transform.parent != null ? transform.parent : transform;
            _threwT = 0f; _threwRight = right; _threwWay = owner.InverseTransformDirection(velocity / v); _threwHard = Mathf.Clamp01(v / 8f); _threwFrom = owner.InverseTransformPoint(_arms[right ? 1 : 0].Palm);
            // (the springs that bend and turn it do the rest: it goes over a little and comes back)
            float sg = right ? 1f : -1f; if (!seated) { _twist.Push(-sg * 210f * _threwHard); _bend.Push(120f * _threwHard); }
        }
        void ThrowOn(Transform owner, float dt)
        {
            if (_threwT > 0.5f) return; _threwT += dt; var a = _arms[_threwRight ? 1 : 0]; if ((_threwRight ? rightHand : leftHand).on) { if (_threwT > (mine ? 0.15f : 0.25f)) _threwT = 9f; return; }      // (still steered: it is the player's own swing)
            float sg = _threwRight ? 1f : -1f, t = _threwT; var way = owner.TransformDirection(_threwWay); Vector3 S = a.upper.position, from = owner.TransformPoint(_threwFrom), end = S + way * (0.52f * Size) + owner.up * (0.04f * Size), over = S + owner.forward * (0.3f * Size) - owner.right * (sg * 0.26f * Size) - owner.up * (0.34f * Size);
            var at = t < 0.12f ? Way(S, from, end, Mathf.Sin(t / 0.12f * Mathf.PI * 0.5f), owner.up) : Way(S, end, over, Ease((t - 0.1f) / 0.36f) * _threwHard, owner.forward); Send(_threwRight, at, 0.12f, null, null, null, false);
        }
    }
}
