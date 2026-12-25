using UnityEngine;

namespace Together.Avatars
{
    /// <summary>Turning on the spot (her ask of 2026-12-21: "a proper stepping motion to turn the body instead of sliding around
    /// in a circle"). Standing still, each foot stays where it is put down while the body turns over it; a foot left
    /// behind is lifted and set down again facing the new way, one at a time, the weight going over the other. It works
    /// from how the body's owner turns, so it is the same for me, for other players, for companions and the shop's people.</summary>
    public partial class AvatarBody
    {
        /// <summary>How far the owner's look is turned from the way the body faces (degrees, + to the right). The neck and
        /// head take the first 70; past that the shoulders come round.</summary>
        [System.NonSerialized] public float headYaw;
        /// <summary>The owner stands on their own feet, on ground that isn't turning under them.</summary>
        [System.NonSerialized] public bool stepTurns = true;

        readonly float[] _plant = new float[2], _lift = new float[2];
        readonly Vector3[] _footWas = new Vector3[2];
        float _plantW, _stepT = -1f, _stepFrom, _yawWas, _yawRate;
        int _stepFoot;
        bool _planted;

        /// <summary>For checking: steps taken turning on the spot.</summary>
        public int TurnStepsTaken { get; private set; }
        /// <summary>For checking: the furthest a foot that was down has moved over the ground in one frame, since asked last (metres).</summary>
        public float PlantedSlip { get; private set; }
        public void ForgetSlip() => PlantedSlip = 0f;
        /// <summary>For checking: how far each foot is turned from the body now (degrees; left, right).</summary>
        public Vector2 FeetBehind => new Vector2(Mathf.DeltaAngle(_yawWas, _plant[0]), Mathf.DeltaAngle(_yawWas, _plant[1]));

        void TurnSteps()
        {
            if (Animator == null || !Animator.isHuman) return;
            var owner = transform.parent != null ? transform.parent : transform;
            float yaw = owner.eulerAngles.y, dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float turned = _planted ? Mathf.DeltaAngle(_yawWas, yaw) : 0f;
            _yawWas = yaw;
            _yawRate = Mathf.Lerp(_yawRate, turned / dt, 1f - Mathf.Exp(-14f * dt));
            var st = Animator.GetCurrentAnimatorStateInfo(0);
            bool can = stepTurns && !seated && !airborne && !swimming && !flying && riding == null && !Rising && speed < 0.4f && _swimW < 0.05f
                       && st.IsName("Move") && !leftFoot.on && !rightFoot.on && tumble == Quaternion.identity;
            _plantW = Mathf.MoveTowards(_plantW, can ? 1f : 0f, dt * 8f);
            // put somewhere else at a stroke, or walking, sitting, in the air: the feet are wherever the body has them
            if (!_planted || Mathf.Abs(turned) >= 60f || (!can && _plantW <= 0f))
            {
                _plant[0] = _plant[1] = yaw; _lift[0] = _lift[1] = 0f; _stepT = -1f; _planted = true; _footWas[0] = _footWas[1] = Vector3.zero;
                if (!can) return;
            }
            float size = HipHeight / 0.85f;
            if (can && _stepT < 0f)
            {
                float off0 = Mathf.DeltaAngle(yaw, _plant[0]), off1 = Mathf.DeltaAngle(yaw, _plant[1]), a0 = Mathf.Abs(off0), a1 = Mathf.Abs(off1);
                bool turning = Mathf.Abs(_yawRate) > 25f;
                // while the body is coming round a foot goes once it is 14 degrees behind; once it has stopped, they square up
                if (Mathf.Max(a0, a1) > (turning ? 14f : 5f))
                {
                    // the foot left further behind goes; from standing square, the one on the side turned towards (it opens the way)
                    _stepFoot = a0 > a1 + 2f ? 0 : a1 > a0 + 2f ? 1 : off0 + off1 < 0f ? 1 : 0;
                    _stepT = 0f; _stepFrom = _plant[_stepFoot]; TurnStepsTaken++;
                }
            }
            if (_stepT >= 0f)
            {
                int f = _stepFoot;
                _stepT += dt / Mathf.Lerp(0.22f, 0.12f, Mathf.InverseLerp(120f, 420f, Mathf.Abs(_yawRate)));
                float to = yaw + Mathf.Clamp(_yawRate * 0.07f, -20f, 20f);      // set down a little ahead, while the body is still coming round
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stepT));
                _plant[f] = _stepFrom + Mathf.DeltaAngle(_stepFrom, to) * u;
                _lift[f] = Mathf.Sin(Mathf.PI * Mathf.Clamp01(_stepT)) * 0.055f * size;
                if (_stepT >= 1f) { _plant[f] = to; _lift[f] = 0f; _stepT = -1f; }
            }
            // a body flung round faster than feet can go: they are dragged along, never left more than this far behind
            for (int i = 0; i < 2; i++)
            {
                float o = Mathf.DeltaAngle(yaw, _plant[i]);
                if (Mathf.Abs(o) > 62f) _plant[i] = yaw + Mathf.Sign(o) * 62f;
            }
            if (_plantW <= 0.001f) return;
            bool stepping = _stepT >= 0f;
            if (!stepping && Mathf.Abs(Mathf.DeltaAngle(yaw, _plant[0])) < 0.3f && Mathf.Abs(Mathf.DeltaAngle(yaw, _plant[1])) < 0.3f) { _footWas[0] = _footWas[1] = Vector3.zero; return; }

            float w = Mathf.SmoothStep(0f, 1f, _plantW);
            var feet = new (Transform upper, Transform lower, Transform foot, Vector3 pos, Quaternion rot)[2];
            for (int i = 0; i < 2; i++)
            {
                var foot = Animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                feet[i] = (Animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                           Animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), foot,
                           foot != null ? foot.position : Vector3.zero, foot != null ? foot.rotation : Quaternion.identity);
            }
            // the weight goes over the foot that stays down
            if (stepping && _hips != null)
                _hips.position += owner.right * ((_stepFoot == 0 ? 1f : -1f) * 0.022f * size * Mathf.Sin(Mathf.PI * Mathf.Clamp01(_stepT)) * w);
            for (int i = 0; i < 2; i++)
            {
                var (upper, lower, foot, pos, rot) = feet[i];
                if (upper == null || lower == null || foot == null) continue;
                float o = Mathf.DeltaAngle(yaw, _plant[i]) * w;
                var q = Quaternion.AngleAxis(o, owner.up);
                // where the body's own standing has this foot, turned back about the body's middle to where it was put down
                Vector3 at = owner.position + q * (pos - owner.position) + owner.up * (_lift[i] * w);
                PutFoot(upper, lower, foot, at, q * rot, Quaternion.AngleAxis(o * 0.6f, owner.up) * owner.forward, owner);
                bool down = !(stepping && _stepFoot == i) && _plantW >= 1f;
                if (down && _footWas[i] != Vector3.zero) PlantedSlip = Mathf.Max(PlantedSlip, Vector3.ProjectOnPlane(foot.position - _footWas[i], owner.up).magnitude);
                _footWas[i] = down ? foot.position : Vector3.zero;
            }
        }

        /// <summary>Bends a leg so its foot is at this place, turned this way, the knee pointing this way. (Each bone is turned
        /// with its hinge kept in hand, as in Crouch: the shortest way round leaves a bone's roll to chance.)</summary>
        static void PutFoot(Transform upper, Transform lower, Transform foot, Vector3 at, Quaternion turned, Vector3 kneeWay, Transform owner)
        {
            Vector3 S = upper.position, E = lower.position, F = foot.position;
            float a = (E - S).magnitude, b = (F - E).magnitude;
            if (a < 1e-4f || b < 1e-4f) return;
            var to = at - S;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.003f);
            var dir = to.sqrMagnitude > 1e-8f ? to.normalized : -owner.up;
            var knee = Vector3.ProjectOnPlane(kneeWay, dir);
            if (knee.sqrMagnitude < 1e-6f) knee = owner.forward;
            knee.Normalize();
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var kneeAt = S + dir * (a * cosA) + knee * (a * Mathf.Sqrt(1f - cosA * cosA));
            var hinge = Vector3.Cross(dir, knee).normalized;
            if (hinge.sqrMagnitude < 0.5f) hinge = -owner.right;
            upper.rotation = Quaternion.LookRotation(kneeAt - S, hinge) * Quaternion.Inverse(Quaternion.LookRotation(E - S, -owner.right)) * upper.rotation;
            E = lower.position; F = foot.position;
            var toFoot = S + dir * d - E;
            if (toFoot.sqrMagnitude > 1e-8f && (F - E).sqrMagnitude > 1e-8f)
                lower.rotation = Quaternion.LookRotation(toFoot, hinge) * Quaternion.Inverse(Quaternion.LookRotation(F - E, hinge)) * lower.rotation;
            foot.rotation = turned;
        }
    }
}
