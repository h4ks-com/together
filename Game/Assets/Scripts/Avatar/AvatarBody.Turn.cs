using UnityEngine;

namespace Together.Avatars
{
    /// <summary>Turning on the spot (asked for on 2026-12-21: "a proper stepping motion to turn the body instead of sliding around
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
            if (Animator == null || !Animator.isHuman || _legs == null) return;
            var owner = transform.parent != null ? transform.parent : transform; Vector3 up = owner.up, here = owner.position;
            float yaw = owner.eulerAngles.y - (ground != null ? ground.eulerAngles.y : 0f), dt = Mathf.Max(Time.deltaTime, 1e-4f), size = Size;
            float turned = _planted ? Mathf.DeltaAngle(_yawWas, yaw) : 0f;
            _yawWas = yaw;
            _yawRate = Mathf.Lerp(_yawRate, turned / dt, 1f - Mathf.Exp(-14f * dt));
            var st = Animator.GetCurrentAnimatorStateInfo(0);
            // (it stands once it really has come to a stop, and is off again the moment it moves: not when the speed told has caught up)
            bool can = stepTurns && !seated && _sitT >= 1f && !airborne && !swimming && !flying && !carried && riding == null && !Rising && _climbW <= 0f && _clingW <= 0f && _haulT < 0f && handstand <= 0f && _goes < (_plantW > 0f ? 0.55f : 0.3f) && _swimW < 0.05f
                       && st.IsName("Move") && !leftFoot.on && !rightFoot.on && tumble == Quaternion.identity;
            bool whole = _legs[0].Whole && _legs[1].Whole; if (!whole) can = false;
            float was = _plantW; _plantW = Mathf.MoveTowards(_plantW, can ? 1f : 0f, dt * (can ? 11f : 7f));
            // put somewhere else at a stroke, or walking, sitting, in the air: the feet are wherever the body has them
            if (!_planted || !_here || Mathf.Abs(turned) >= 60f || (!can && _plantW <= 0f))
            {
                _plant[0] = _plant[1] = yaw; _lift[0] = _lift[1] = 0f; _stepT = -1f; _planted = true; _footWas[0] = _footWas[1] = Vector3.zero;
                if (whole) for (int i = 0; i < 2; i++) _put[i] = _legs[i].foot.position - here;
                _here = true; _shift.Set(0f); if (!can || was > 0f) return;
            }
            // where the body's own standing has each foot, and where it was put down (in the world: the body may move over it)
            var gone = Vector3.ProjectOnPlane(_gone, up);
            for (int i = 0; i < 2; i++) { var l = _legs[i]; l.at = l.foot.position; l.rot = l.foot.rotation; _put[i] -= gone; }
            Weigh(owner, dt, can && _stepT < 0f && Mathf.Abs(_yawRate) < 25f && _goes < 0.1f,
                _stepT >= 0f ? (_stepFoot == 0 ? 1f : -1f) * 0.022f * size * Mathf.Sin(Mathf.PI * Mathf.Clamp01(_stepT)) * Mathf.SmoothStep(0f, 1f, _plantW) : 0f);      // (stepping, it goes over the foot that stays down)
            for (int i = 0; i < 2; i++)
            {
                Vector3 home = _legs[i].at - here, off = _put[i] - home; float high = Vector3.Dot(off, up); var flat = off - up * high;
                if (!(_stepT >= 0f && _stepFoot == i)) high *= Mathf.Exp(-13f * dt);      // (caught in the middle of a step: down it comes)
                float most = 0.5f * size; if (flat.magnitude > most) flat *= most / flat.magnitude;
                _put[i] = home + flat + up * high;
            }
            if (can && _stepT < 0f)
            {
                float off0 = Mathf.DeltaAngle(yaw, _plant[0]), off1 = Mathf.DeltaAngle(yaw, _plant[1]), a0 = Mathf.Abs(off0), a1 = Mathf.Abs(off1);
                bool turning = Mathf.Abs(_yawRate) > 25f; float far0 = Off(0, here, up) / size, far1 = Off(1, here, up) / size;
                // while the body is coming round a foot goes once it is 14 degrees behind; once it has stopped, they square up
                bool round = Mathf.Max(a0, a1) > (turning ? 14f : 5f);
                if (round || Mathf.Max(far0, far1) > 0.055f)
                {
                    // the foot left further behind goes; from standing square, the one on the side turned towards (it opens the way)
                    if (round) _stepFoot = a0 > a1 + 2f ? 0 : a1 > a0 + 2f ? 1 : off0 + off1 < 0f ? 1 : 0; else _stepFoot = far0 > far1 ? 0 : 1;
                    _stepT = 0f; _stepFrom = _plant[_stepFoot]; _putFrom = _put[_stepFoot]; if (round) TurnStepsTaken++;
                }
            }
            if (_stepT >= 0f)
            {
                int f = _stepFoot; Vector3 home = _legs[f].at - here; float far = Vector3.ProjectOnPlane(_putFrom - home, up).magnitude / size;
                _putFrom -= gone; _stepT += dt / (Mathf.Lerp(0.22f, 0.12f, Mathf.InverseLerp(120f, 420f, Mathf.Abs(_yawRate))) + 0.16f * far);
                float to = yaw + Mathf.Clamp(_yawRate * 0.07f, -20f, 20f);      // set down a little ahead, while the body is still coming round
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stepT));
                _plant[f] = _stepFrom + Mathf.DeltaAngle(_stepFrom, to) * u; _put[f] = Vector3.Lerp(_putFrom, home, u);
                _lift[f] = Mathf.Sin(Mathf.PI * Mathf.Clamp01(_stepT)) * (0.045f + 0.07f * far) * size;
                if (_stepT >= 1f) { _plant[f] = to; _put[f] = home; _lift[f] = 0f; _stepT = -1f; }
            }
            // a body flung round faster than feet can go: they are dragged along, never left more than this far behind
            for (int i = 0; i < 2; i++)
            {
                float o = Mathf.DeltaAngle(yaw, _plant[i]);
                if (Mathf.Abs(o) > 62f) _plant[i] = yaw + Mathf.Sign(o) * 62f;
            }
            if (_plantW <= 0.001f || _detail <= 0.01f && _stepT < 0f && Mathf.Abs(Mathf.DeltaAngle(yaw, _plant[0])) < 0.3f && Mathf.Abs(Mathf.DeltaAngle(yaw, _plant[1])) < 0.3f) { _footWas[0] = _footWas[1] = Vector3.zero; return; }
            bool stepping = _stepT >= 0f;

            float w = Mathf.SmoothStep(0f, 1f, _plantW);
            for (int i = 0; i < 2; i++)
            {
                var l = _legs[i];
                float o = Mathf.DeltaAngle(yaw, _plant[i]) * w;
                var q = Quaternion.AngleAxis(o, up);
                // about the body's middle as far as it has turned over the foot, and from there to where the foot was put
                Vector3 at = Vector3.Lerp(l.at, here + _put[i], w) + up * (_lift[i] * w);
                var hinge = l.upper.rotation * l.hinge;      // (the knee goes on pointing as the body's own standing has it, taken round with the foot)
                BendLimb(l.upper, l.lower, l.foot.position, at, Quaternion.AngleAxis(o * 0.6f, up) * Vector3.Cross(hinge, l.foot.position - l.upper.position), hinge, owner.forward, 1e-5f);
                l.foot.rotation = q * l.rot;
                bool down = !(stepping && _stepFoot == i) && _plantW >= 1f;
                if (down && _footWas[i] != Vector3.zero) PlantedSlip = Mathf.Max(PlantedSlip, Vector3.ProjectOnPlane(l.foot.position - _footWas[i], up).magnitude);
                _footWas[i] = down ? l.foot.position : Vector3.zero;
            }
        }
        /// <summary>How far a foot stands from where the body would have it (its turning apart, which is stepped by itself).</summary>
        float Off(int i, Vector3 here, Vector3 up) { var home = _legs[i].at - here; return Vector3.ProjectOnPlane(_put[i] - Quaternion.AngleAxis(Mathf.DeltaAngle(_yawWas, _plant[i]), up) * home, up).magnitude; }
        readonly Vector3[] _put = new Vector3[2]; Vector3 _putFrom;
    }
}
