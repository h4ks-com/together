using Together.Build;
using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// Feet and the ground they are on. The animations walk on a level floor; here each foot finds what is really under it, a
    /// tread, a kerb, a hillside, and goes there, tilted as the ground is; the hips come down as far as the lower foot needs and
    /// ride the climb evenly. And the whole body leans into what it does: forward as it sets off and while it runs, back as it stops,
    /// into a bend.
    /// </summary>
    public partial class AvatarBody
    {
        readonly float[] _footUp = new float[2], _footAlong = new float[2], _trod = new float[2]; readonly bool[] _trodOn = new bool[2]; readonly Vector3[] _seenAt = new Vector3[2], _seenN = new Vector3[2]; readonly float[] _seenFrom = new float[2], _seenUp = new float[2], _seenTill = new float[2]; readonly Vector3[] _slope = { Vector3.up, Vector3.up }; float _onGround, _hipsAim; Spring _hipsUp, _leanF, _leanS;
        static readonly RaycastHit[] GroundHits = new RaycastHit[12];
        readonly Flight[] _flights = new Flight[2]; int _flightN; float _flightsAt;
        /// <summary>For checking: how far each foot is lifted or let down from the animation's level floor (metres; left, right), and the hips.</summary>
        public Vector3 GroundNow => new Vector3(_footUp[0], _footUp[1], _hipsUp.x);

        /// <summary>What is under a foot here: its height over (or under) the owner's own feet, and how it slopes. False: nothing near.</summary>
        bool GroundAt(Vector3 at, float floor, float s, out float up, out Vector3 normal)
        {
            up = 0f; normal = Vector3.up; for (int i = 0; i < _flightN; i++) if (_flights[i] != null && _flights[i].Tread(at, out float t) && Mathf.Abs(t - floor) < 0.5f * s) { up = t - floor; return true; }
            var from = new Vector3(at.x, floor + 0.42f * s, at.z); int n = Physics.RaycastNonAlloc(from, Vector3.down, GroundHits, 0.88f * s, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue; bool hidden = false; var mine0 = transform.parent;
            for (int pass = 0; pass < 2; pass++)
            {
                float after = hidden ? best : -1f, limit = hidden ? best + 0.3f * s : float.MaxValue; int found = -1; float near = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var h = GroundHits[i]; if (h.distance >= near || h.distance <= after || h.distance > limit || h.normal.y < 0.55f || h.distance <= 0f) continue; var c = h.collider;
                    if (c is CharacterController || c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic || mine0 != null && c.transform.IsChildOf(mine0) || c.transform.IsChildOf(transform)) continue;
                    if (hidden && !c.TryGetComponent<Renderer>(out _)) continue; near = h.distance; found = i;
                }
                if (found < 0) break; best = near; up = GroundHits[found].point.y - floor; normal = GroundHits[found].normal;
                // (an unseen slope over steps: it is the step under it that a foot goes on)
                if (hidden || normal.y > 0.985f || GroundHits[found].collider.TryGetComponent<Renderer>(out _)) break; hidden = true;
            }
            return best < float.MaxValue;
        }

        void Ground(Transform owner, float dt)
        {
            float s = Size; bool feet = !seated && _sitT >= 1f && !airborne && !swimming && !flying && !carried && riding == null && _rideW <= 0f && !Rising && _climbW <= 0f && _clingW <= 0f && _haulT < 0f && handstand <= 0f && _swimW < 0.05f && _airW < 0.6f && tumble == Quaternion.identity;
            bool on = feet && (stepTurns || ground != null) && _detail > 0.02f && _gone0.sqrMagnitude < 1f;
            _onGround = Mathf.MoveTowards(_onGround, on ? 1f : 0f, dt * (on ? 7f : 9f));
            // leaning: into the start, against the stop, into a bend, and forward in a run
            float slip = feet && !leftFoot.on && !rightFoot.on ? 1f : 0f; Vector3 acc = _felt.Acc / Mathf.Max(0.4f, s); float run = Mathf.InverseLerp(2.4f, 6f, speed);
            _leanF.To(slip * (Mathf.Clamp(Vector3.Dot(acc, owner.forward) * 0.62f, -6f, 7f) + 6.5f * run), 1.5f, 0.75f, dt); _leanS.To(slip * Mathf.Clamp(speed * _yawRate * Mathf.Deg2Rad * 0.1f * Mathf.Rad2Deg * 0.35f + Vector3.Dot(acc, owner.right) * 0.4f, -9f, 9f), 1.5f, 0.85f, dt);
            float most = (mine && ownerCamera != null ? 0.45f : 1f) * _detail, lf = _leanF.x * most, ls = _leanS.x * most; bool leans = Mathf.Abs(lf) + Mathf.Abs(ls) > 0.05f;
            if (_onGround <= 0f) { _footUp[0] = _footUp[1] = 0f; _hipsUp.Set(0f); _hipsAim = 0f; _slope[0] = _slope[1] = Vector3.up; if (!leans) return; }
            if (_legs == null || !_legs[0].Whole || !_legs[1].Whole) return; Vector3 up = owner.up, o = owner.position;
            for (int i = 0; i < 2; i++) { var l = _legs[i]; l.at = l.foot.position; l.rot = l.foot.rotation; }
            float hips = 0f;
            if (_onGround > 0f)
            {
                if (Time.time >= _flightsAt) { _flightsAt = Time.time + 0.25f + 0.1f * _own; _flightN = 0; foreach (var f in Flight.All) if (_flightN < 2 && f.Near(o, 0.7f * s)) _flights[_flightN++] = f; }
                // (lifted over a kerb at one stroke, the feet are where they were and the body comes up after)
                float jolt = _gone0.y - _steadyGone.y; bool step = Mathf.Abs(jolt) > 0.03f * s && Mathf.Abs(jolt) > 1.3f * new Vector2(_gone0.x, _gone0.z).magnitude;
                bool walks = _goes > 0.25f;      // (climbing by its own feet, a foot that is down stays where it is as the body goes up; standing in a lift it goes along)
                float least = 9f, reach = 9f; var way = Vector3.ProjectOnPlane(_felt.Velocity, up).normalized;
                for (int i = 0; i < 2; i++)
                {
                    var l = _legs[i]; var toe = l.rot * Quaternion.Inverse(_footRest[i]) * Vector3.forward; toe.y = 0f; toe = toe.sqrMagnitude > 0.01f ? toe.normalized : owner.forward; var ball = l.at + toe * (_ball[i] * 0.55f); float high = Vector3.Dot(l.at - o, up) - _ankle[i], y = 0f; var n = Vector3.up;
                    // (standing about, what is under a foot is looked at again four times a second, not every frame)
                    if (on && !walks && Time.time < _seenTill[i] && (ball - _seenAt[i]).sqrMagnitude < 4e-6f * s * s && Mathf.Abs(o.y - _seenFrom[i]) < 0.002f * s) { y = _seenUp[i]; n = _seenN[i]; }
                    else if (on && GroundAt(ball, o.y, s, out float g, out n)) { y = g; _seenAt[i] = ball; _seenFrom[i] = o.y; _seenUp[i] = g; _seenN[i] = n; _seenTill[i] = Time.time + 0.25f; }
                    float along = Vector3.Dot(l.at - o, way), goes = (along - _footAlong[i]) / dt; _footAlong[i] = along; bool swing = walks && speed > 0.35f && (goes > -0.5f * _felt.Velocity.magnitude || high > 0.06f * s);      // (a foot that is down goes back under its owner as fast as they go on)
                    // (a foot in the air is already on its way over the next step)
                    // (down on a step it stays on that step, though its toes come over the edge)
                    if (_trodOn[i]) { _trod[i] -= _gone0.y; if (swing || !on || !walks) _trodOn[i] = false; else if (Mathf.Abs(y - _trod[i]) > 0.02f * s) { if (GroundAt(ball - way * (0.1f * s), o.y, s, out float b1, out _) && Mathf.Abs(b1 - _trod[i]) < 0.03f * s || GroundAt(ball + way * (0.1f * s), o.y, s, out b1, out _) && Mathf.Abs(b1 - _trod[i]) < 0.03f * s) y = _trod[i]; else _trodOn[i] = false; } }
                    else if (on && walks && !swing && high < 0.035f * s) { _trodOn[i] = true; _trod[i] = y; }
                    float pace = Mathf.Max(0f, goes) + _felt.Velocity.magnitude, here = y;
                    if (on && swing) for (int k = 0; k < 2; k++) if (GroundAt(ball + way * Mathf.Min(0.07f * s + (k == 0 ? 0.05f : 0.12f) * pace, 0.55f * s), o.y, s, out float g2, out _) && g2 > y + 0.01f * s) y = g2 + 0.03f * s;
                    y = Mathf.Clamp(y, -0.4f * s, 0.34f * s); float slack = 0.012f * s; y -= Mathf.Clamp(y, -slack, slack);
                    if (stepTurns || ground != null) _footUp[i] -= Mathf.Abs(_gone0.y) > 0.4f * s ? 0f : walks ? _gone0.y : jolt; _footUp[i] = Mathf.Lerp(_footUp[i], y, 1f - Mathf.Exp(-(y > _footUp[i] ? 30f : 22f) * dt));
                    // (and never through the edge of the one it is over)
                    if (on && here > 0.03f * s && high + _footUp[i] < here) _footUp[i] = Mathf.Min(here - Mathf.Max(0f, high), _footUp[i] + 2.6f * s * dt);
                    _slope[i] = Vector3.Slerp(_slope[i], n, 1f - Mathf.Exp(-14f * dt));
                    least = Mathf.Min(least, _footUp[i]); if (swing) continue;
                    // (no further from a foot that is down than its leg is long)
                    float length = (l.lower.position - l.upper.position).magnitude + (l.at - l.lower.position).magnitude; var d = l.upper.position - l.at; var flat = d - up * Vector3.Dot(d, up); reach = Mathf.Min(reach, _footUp[i] + Mathf.Sqrt(Mathf.Max(0f, length * length * 0.985f - flat.sqrMagnitude)) - Vector3.Dot(d, up));
                }
                if (step && Mathf.Abs(jolt) < 0.45f * s) _hipsUp.x -= jolt;
                
                // going down, the hips stay as low as the lowest step of a stride needs: the knees do the rest
                float need = Mathf.Clamp(Mathf.Min(least, reach), -0.36f * s, 0.2f * s); _hipsAim = !walks || need < _hipsAim ? need : Mathf.MoveTowards(_hipsAim, need, 0.16f * s * dt);
                _hipsUp.To(_hipsAim, walks ? 1.1f : 1.7f, 1f, dt);      // (walking it is an even climb: nobody's eyes go up and down with every step)
                 hips = _hipsUp.x * _onGround;
            }
            float w = Mathf.SmoothStep(0f, 1f, _onGround); bool any = leans || Mathf.Abs(hips) > 0.0008f || Mathf.Abs(_footUp[0]) + Mathf.Abs(_footUp[1]) > 0.0008f || _slope[0].y < 0.9995f || _slope[1].y < 0.9995f; if (!any) return;
            Quaternion h0 = _head != null ? _head.rotation : default, n0 = _neck != null ? _neck.rotation : default;
            if (leans)
            {
                // the whole body, over its feet
                var q = Quaternion.AngleAxis(lf, owner.right) * Quaternion.AngleAxis(-ls, owner.forward); var at = _hips.position - o; at = q * at; _hips.SetPositionAndRotation(o + at, Quaternion.Slerp(Quaternion.identity, q, 0.55f) * _hips.rotation); if (_spine != null) _spine.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.6f) * _spine.rotation;
            }
            _hips.position += up * hips; if (leans) { if (_neck != null) _neck.rotation = Quaternion.Slerp(_neck.rotation, n0, 0.6f); if (_head != null) _head.rotation = h0; }
            for (int i = 0; i < 2; i++)
            {
                var l = _legs[i]; var hinge = l.upper.rotation * l.hinge; float high = Vector3.Dot(l.at - o, up) - _ankle[i], flat = w * (1f - Smooth(0.02f * s, 0.12f * s, high));
                BendLimb(l.upper, l.lower, l.foot.position, l.at + up * (_footUp[i] * w), Vector3.Cross(hinge, l.foot.position - l.upper.position), hinge, owner.forward, 1e-5f);
                l.foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, _slope[i]), flat) * l.rot;
            }
        }
    }
}
