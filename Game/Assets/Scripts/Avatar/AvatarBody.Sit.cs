using Together.Moving;
using Together.World;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// Sitting down, lying down, and getting up again. Whoever owns the body is in the seat (or out of it) at once; the body goes
    /// there through its hips: it turns its back to the seat, steps up to it, a hand feels for it, the back comes forward and
    /// the hips go back and down; up again the weight comes forward over the feet first. To lie down one sits on the
    /// edge, swings the legs up and lets the back down. Seated, the feet stand on whatever floor there is. The owner's view rides
    /// with the head, as always, and is turned by nobody but them.
    /// </summary>
    public partial class AvatarBody
    {
        /// <summary>How a body rests: where its hips are and how it is turned (as its owner would have to be turned for it), and where its ankles are.</summary>
        struct Rest { public Vector3 hips, left, right; public Quaternion turn, feet; }

        bool _sat, _settling, _toLie, _gotUp; float _sitT = 1f, _sitTakes = 1f, _lie, _lieWant; Rest _was0, _last0; bool _lastKnown; Beds.Place _bed; int _seatHold; Vector3 _steadyGone;
        float _seatFloor, _floorNow; bool _hasSeatFloor; float _seatFloorAt; Spring _seatFeet; Vector3 _prop; bool _hasProp, _propRight;
        /// <summary>What the body stands on that moves by itself (a ship's deck), or null: feet are planted on that, not on the world.</summary>
        [System.NonSerialized] public Transform ground;
        /// <summary>Where this one rests is a hammock (or a bunk), and so wide from the middle to its edge: for owners who know that (a ship's crew). Null: it is looked for.</summary>
        [System.NonSerialized] public float? hammock;
        bool Given() { _bed = new Beds.Place { yaw = 0f, side = hammock.Value, sag = 1f }; return true; }
        /// <summary>Lying down: 0 not, 1 flat.</summary>
        public float Lying => _lie;
        /// <summary>On the way into a seat or a bed, or out of it.</summary>
        public bool Settling => _sitT < 1f;
        /// <summary>How far the body still is from where its owner is (in the world): for a camera that follows the owner from behind.</summary>
        public Vector3 SeatOff => _sitT < 1f ? (_was0.hips + _wentOff) * (1f - Smooth(0f, 0.85f, _sitT)) : Vector3.zero;
        Vector3 _wentOff;

        // the back's bow forward and up again: 0, 1 in the middle, 0
        static float Bow(float t) { float b = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)); return b * b; }
        // from start to end without a jolt at either
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * t * (t * (t * 6f - 15f) + 10f); }

        /// <summary>Once a frame, before anything else poses the body: has it sat down or got up? (All places are kept from the owner's own, in the world's directions.)</summary>
        void SitWatch(Transform owner, float dt)
        {
            // (some owners are moved out of the seat a frame before it is known that they got up)
            var jolt = _gone0 - _steadyGone; var along = _steadyGone; _steadyGone = Vector3.Lerp(_steadyGone, _gone0, 0.3f);
            if (seated && _sat && _sitT >= 1f && jolt.magnitude > 0.12f * Size) _seatHold = 3; else if (_seatHold > 0) _seatHold--;
            bool sat = seated && riding == null && _seatHold == 0, apart = airborne || swimming || flying || carried || riding != null || _rideW > 0f || _swimW > 0.1f || _climbW > 0f || handstand > 0f;
            if (sat != _sat)
            {
                _sat = sat; float tall = EyeHeight * 1.07f; bool lay = _lie > 0.5f;
                _lieWant = sat && (hammock.HasValue ? Given() : Beds.Here(owner.position, owner.eulerAngles.y, tall, out _bed)) ? 1f : 0f;
                // where it was seen last, from where its owner is now
                _was0 = _last0; var by = _stood ? _gone0 : _gone0 - along; _was0.hips -= by; _was0.left -= by; _was0.right -= by;
                bool near = _lastKnown && !apart && Vector3.ProjectOnPlane(_was0.hips, Vector3.up).magnitude < 2.6f * Size && Mathf.Abs(_was0.hips.y) < 2.2f * Size;
                _toLie = _lieWant > 0f || lay; _gotUp = !sat; 
                float far = Vector3.ProjectOnPlane(_was0.hips, Vector3.up).magnitude / Size, about = Mathf.Abs(Mathf.DeltaAngle(owner.eulerAngles.y, _was0.turn.eulerAngles.y)) / 180f;
                _sitTakes = (_toLie ? sat ? 2.3f : 1.8f : sat ? Mathf.Clamp(0.65f + 0.75f * far + 0.2f * about, 0.85f, 1.8f) : Mathf.Clamp(0.55f + 0.6f * far, 0.8f, 1.4f)) * Mathf.Sqrt(Mathf.Clamp(Size, 0.3f, 2f)); _sitT = near ? 0f : 1f; if (!near) _lie = _lieWant;
                _wentOff = -owner.up * (sat ? HipHeight * 0.98f : 0.11f * Size); _seatFloorAt = 0f; if (sat) { _hasSeatFloor = near; _seatFeet.Set(0f); if (near) _seatFloor = _floorNow = Mathf.Min(_was0.left.y - _ankle[0], _was0.right.y - _ankle[1]); }      // (the floor one stood on, until the one before the seat is known)
                if (near && !_toLie) Props(owner, sat);
            }
            if (_sitT < 1f)
            {
                if (apart || Flopped) { _sitT = 1f; _lie = _lieWant; return; }
                // (off at once: the body hurries after)
                float haste = _gotUp && speed > 0.5f ? 1.45f : _goes > 1.5f && _sat && _sitT > 0.5f ? 2.5f : 1f; if (_stood && _was0Fresh) { var by = _gone * (_gotUp && !_toLie ? 1f - 0.8f * Smooth(0.08f, 0.5f, _sitT) : 1f); _was0.hips -= by; _was0.left -= by; _was0.right -= by; }      // (off the seat, the body is already on its way with them)
                _haste = Mathf.Lerp(_haste, haste, 1f - Mathf.Exp(-7f * dt)); _was0Fresh = true; _sitT = Mathf.Min(1f, _sitT + dt * _haste / _sitTakes);
            }
            else { _was0Fresh = false; _haste = 1f; }
            if (!seated && riding == null) _stood = stepTurns || ground != null;      // (on a deck that carries it off, where it was goes along with it)
        }
        bool _stood = true, _was0Fresh; float _haste = 1f;

        static readonly RaycastHit[] SeatHits = new RaycastHit[10];
        /// <summary>Straight down from here: the first thing that isn't somebody. NaN: nothing.</summary>
        float Under(Vector3 from, float far)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, SeatHits, far, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue, y = float.NaN; var me = transform.root;
            for (int i = 0; i < n; i++)
            {
                var h = SeatHits[i]; if (h.distance >= best || h.normal.y < 0.5f || h.collider is CharacterController || h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;
                if (h.collider.transform.IsChildOf(transform) || transform.parent != null && transform.parent.parent == null && h.collider.transform.IsChildOf(transform.parent)) continue;
                best = h.distance; y = h.point.y;
            }
            return y;
        }

        /// <summary>A hand goes to the seat beside the hip, or to an arm rest if there is one: whichever hand is free.</summary>
        void Props(Transform owner, bool sat)
        {
            _hasProp = false; if (_detail < 0.3f || HandsBusy) return; var which = FreeHand(Roll01() < 0.5f); if (!which.HasValue) return; _propRight = which.Value; float s = Size;
            var seat = sat ? owner.position : owner.position + _was0.hips - Vector3.up * 0.11f * s; var turn = sat ? owner.rotation : _was0.turn; var at = seat + turn * new Vector3((_propRight ? 0.24f : -0.24f) * s, 0f, 0.02f * s);
            float y = Under(at + Vector3.up * 0.36f * s, 0.5f * s); if (float.IsNaN(y) || y < seat.y - 0.08f * s) return; at.y = y + 0.012f; _prop = at - owner.position; _hasProp = true;
        }

        /// <summary>The body in its seat, on its bed, or on the way there or back. After the animation, before the reaching.</summary>
        void SitPose(Transform owner, float dt)
        {
            if (_hips == null || _legs == null || !_legs[0].Whole || !_legs[1].Whole) { _lastKnown = false; return; }
            float s = Size; Vector3 up = Vector3.up, o = owner.position; bool still = _sat && riding == null;
            if (still || _sitT < 1f)
            {
                // where it is going: the seat, the bed, or its own feet
                Rest to; var clip = _hips.position - o;
                if (still) to = _lieWant > 0f ? Flat(owner, s) : Seat(owner, clip, s, dt); else to = new Rest { hips = clip, left = _legs[0].foot.position - o, right = _legs[1].foot.position - o, turn = owner.rotation, feet = owner.rotation };
                var at = to; float t = _sitT, lean = 0f; bool lifts = false;
                if (t < 1f && _toLie)
                {
                    var bed = still ? to : _was0; var side = _bedSide; if (t <= dt / _sitTakes * 3f + 0.001f) side = _bedSide = EdgeOf(owner, still, bed);
                    var edge = new Rest { hips = bed.hips + side * Mathf.Max(0.05f, _bed.side - 0.16f * s), turn = Quaternion.LookRotation(side, up) }; edge.feet = edge.turn; float down = (still ? _was0.left.y + _was0.right.y : to.left.y + to.right.y) * 0.5f;
                    edge.left = edge.hips + edge.turn * new Vector3(-0.09f, 0f, 0.4f) * s; edge.right = edge.hips + edge.turn * new Vector3(0.09f, 0f, 0.4f) * s; edge.left.y = edge.right.y = Mathf.Max(down, edge.hips.y - 0.52f * s);
                    if (still) { float a = Ease(t / 0.45f), b = Ease((t - 0.36f) / 0.64f); at = Between(Between(_was0, edge, a), to, b, s); lean = 14f * Bow(t / 0.45f); }
                    else { float a = Ease(t / 0.55f), b = Ease((t - 0.45f) / 0.55f); at = Between(Between(_was0, edge, a, s), to, b); lean = 20f * Bow((t - 0.4f) / 0.6f); }
                    lifts = true;
                }
                else if (t < 1f)
                {
                    if (still)
                    {
                        // turned, and up to it; then back and down
                        at.turn = Quaternion.Slerp(_was0.turn, to.turn, Ease(t / 0.62f)); var flat = Vector3.Lerp(_was0.hips, to.hips, Ease(t / 0.86f)); flat.y = Mathf.Lerp(_was0.hips.y, to.hips.y, Ease((t - 0.16f) / 0.84f)); at.hips = flat;
                        lean = (mine ? 9f : 15f) * Bow((t - 0.12f) / 0.88f);
                        bool first = (to.left - _was0.left).sqrMagnitude > (to.right - _was0.right).sqrMagnitude; at.left = Tread(_was0.left, to.left, first ? t / 0.42f : (t - 0.3f) / 0.42f, s); at.right = Tread(_was0.right, to.right, first ? (t - 0.3f) / 0.42f : t / 0.42f, s); at.feet = at.turn;
                    }
                    else
                    {
                        // the weight forward over the feet, then up; the feet go where they stand after
                        at.turn = Quaternion.Slerp(_was0.turn, to.turn, Ease(t / 0.9f)); var flat = Vector3.Lerp(_was0.hips, to.hips, Ease(t / 0.8f)); flat.y = Mathf.Lerp(_was0.hips.y, to.hips.y, Ease((t - 0.14f) / 0.86f)); at.hips = flat;
                        lean = (mine ? 12f : 22f) * Bow(t < 0.4f ? t / 0.8f : 0.5f + (t - 0.4f) / 1.14f); at.left = Tread(_was0.left, to.left, (t - 0.3f) / 0.45f, s); at.right = Tread(_was0.right, to.right, (t - 0.55f) / 0.45f, s); at.feet = at.turn;
                    }
                    if (_hasProp && (still ? t > 0.55f && t < 0.95f : t < 0.5f)) Send(_propRight, o + (_stood ? _prop - _propWent : _prop), 0.15f, Vector3.down, null, null, false);
                }
                if (_stood && t < 1f) _propWent += _gone; else _propWent = Vector3.zero;
                Put(owner, at, lean, still && _lieWant <= 0f ? t >= 1f ? _seatFeet.x : 1f : 1f, lifts, s);
                _lie = Mathf.Clamp01(Vector3.Angle(at.turn * up, up) / Mathf.Max(20f, 90f - 11f - 14f * _bed.sag));
            }
            else _lie = 0f;
            if (_lie > 0.001f) LieArms(owner, Smooth(0.3f, 1f, _lie), s);
            // how it was seen
            _last0.hips = _hips.position - o; _last0.left = _legs[0].foot.position - o; _last0.right = _legs[1].foot.position - o; if (!still && _sitT >= 1f) _last0.turn = _last0.feet = owner.rotation; _lastKnown = true;
        }
        Vector3 _bedSide = Vector3.right, _propWent;

        /// <summary>Which side of the bed one comes from, or gets out on.</summary>
        Vector3 EdgeOf(Transform owner, bool still, in Rest bed)
        {
            var across = Vector3.ProjectOnPlane((still ? owner.rotation : Quaternion.LookRotation(Vector3.ProjectOnPlane(-(bed.turn * Vector3.up), Vector3.up), Vector3.up)) * Vector3.right, Vector3.up).normalized; var from = still ? _was0.hips - bed.hips : -bed.hips;
            return across * (Vector3.Dot(from, across) >= 0f ? 1f : -1f);
        }

        /// <summary>One foot's step from here to there: lifted, set down.</summary>
        static Vector3 Tread(Vector3 from, Vector3 to, float t, float s) { t = Mathf.Clamp01(t); var p = Vector3.Lerp(from, to, Ease(t)); p.y += Mathf.Sin(Mathf.PI * t) * Mathf.Min(0.07f * s, 0.25f * (to - from).magnitude); return p; }
        /// <summary>From one way of resting to another; s: the legs swing round the hips and over the edge, they don't go through it.</summary>
        static Rest Between(in Rest a, in Rest b, float t, float s = 0f)
        {
            var r = new Rest { hips = Vector3.Lerp(a.hips, b.hips, t), turn = Quaternion.Slerp(a.turn, b.turn, t), feet = Quaternion.Slerp(a.feet, b.feet, t) };
            r.left = Leg(a.left - a.hips, b.left - b.hips, t, s) + r.hips; r.right = Leg(a.right - a.hips, b.right - b.hips, t, s) + r.hips; return r;
            Vector3 Leg(Vector3 p, Vector3 q, float k, float size) { if (size <= 0f) return Vector3.Lerp(p, q, k) + Vector3.up * (Mathf.Sin(Mathf.PI * k) * Mathf.Min(0.06f, 0.2f * (p - q).magnitude)); float l = Mathf.Lerp(p.magnitude, q.magnitude, k); return Vector3.Slerp(p, q, k).normalized * l + Vector3.up * (Mathf.Sin(Mathf.PI * k) * 0.13f * size); }
        }

        /// <summary>Seated: the hips on the seat, the feet on whatever floor is before it (or hanging, if it is too far down).</summary>
        Rest Seat(Transform owner, Vector3 clip, float s, float dt)
        {
            var r = new Rest { turn = owner.rotation, feet = owner.rotation, hips = clip }; r.hips.y = 0.11f * s; var o = owner.position; var moved = r.hips - clip;
            if (_stood) { _seatFloor -= _gone0.y; _floorNow -= _gone0.y; } _floorNow = Mathf.Lerp(_floorNow, _seatFloor, 1f - Mathf.Exp(-7f * dt));
            if (Time.time >= _seatFloorAt)
            {
                _seatFloorAt = Time.time + (_sitT < 1f ? 0.12f : _detail > 0.5f ? 1.1f : 5f); var from = o + owner.rotation * new Vector3(0f, 0f, 0.5f * s) + Vector3.up * 0.04f * s; float y = _detail > 0.05f ? Under(from, 1.25f * s) : float.NaN;
                bool found = !float.IsNaN(y) && y < o.y - 0.12f * s; if (found) { if (!_hasSeatFloor) _floorNow = y - o.y; _seatFloor = y - o.y; } if (found || _sitT >= 1f) _hasSeatFloor = found;
            }
            _seatFeet.To(_hasSeatFloor || _sitT < 1f ? 1f : 0f, 1.6f, 1f, dt);
            for (int i = 0; i < 2; i++)
            {
                var l = _legs[i]; var p = l.foot.position - o + moved; float length = (l.lower.position - l.upper.position).magnitude + (l.foot.position - l.lower.position).magnitude;
                var hip = l.upper.position - o + moved; if (_hasSeatFloor) { var d = p - hip; d.y = 0f; p.y = Mathf.Max(_floorNow + _ankle[i], hip.y - Mathf.Sqrt(Mathf.Max(0.01f, length * length * 0.93f - d.sqrMagnitude))); }
                // (on a low seat the feet go further out, or the knees come up to the chin)
                if (_hasSeatFloor) { float low = Mathf.Clamp(0.3f * s - (hip.y - p.y), 0f, 0.3f * s); p += owner.forward * (low * 0.9f); }
                if (i == 0) r.left = p; else r.right = p;
            }
            return r;
        }

        /// <summary>Flat on the back, the shoulders a little up on the pillow, the legs out; in a hammock both ends higher.</summary>
        Rest Flat(Transform owner, float s)
        {
            float back = 79f - 14f * _bed.sag, legs = (_legs[0].lower.position - _legs[0].upper.position).magnitude + (_legs[0].foot.position - _legs[0].lower.position).magnitude;
            var r = new Rest { hips = Vector3.up * (0.095f - 0.02f * _bed.sag) * s, turn = owner.rotation * Quaternion.AngleAxis(-back, Vector3.right), feet = owner.rotation * Quaternion.AngleAxis(-64f, Vector3.right) };
            float apart = 0.085f + 0.02f * _own, rise = (0.05f + 0.26f * _bed.sag) * s; r.left = owner.rotation * new Vector3(-apart * s, rise, legs * 0.982f); r.right = owner.rotation * new Vector3(apart * 1.2f * s, rise, legs * 0.995f); return r;
        }

        void Put(Transform owner, in Rest at, float lean, float feet, bool lifts, float s)
        {
            var o = owner.position; var q = at.turn * Quaternion.Inverse(owner.rotation); Vector3 across = at.turn * Vector3.right, fwd = at.turn * Vector3.forward;
            for (int i = 0; i < 2; i++) _legs[i].rot = _legs[i].foot.rotation;
            _hips.SetPositionAndRotation(o + at.hips, q * _hips.rotation); _last0.turn = at.turn; _last0.feet = at.feet;
            if (Mathf.Abs(lean) > 0.05f) { Lean(_hips, across, lean * 0.4f); Lean(_spine, across, lean * 0.6f); Lean(_neck, across, -lean * 0.45f); Lean(_head, across, -lean * 0.45f); }
            if (feet <= 0.001f) return;
            for (int i = 0; i < 2; i++)
            {
                var l = _legs[i]; var to = o + (i == 0 ? at.left : at.right); var hinge = l.upper.rotation * l.hinge; float sg = i == 0 ? -1f : 1f; var way = (Quaternion.Slerp(at.turn, at.feet, 0.3f) * new Vector3(sg * 0.14f, 0.25f, 1f)).normalized;
                BendLimb(l.upper, l.lower, l.foot.position, Vector3.Lerp(l.foot.position, to, feet), Vector3.Slerp(Vector3.Cross(hinge, l.foot.position - l.upper.position).normalized, way, feet), hinge, fwd, 0.002f);
                l.foot.rotation = Quaternion.Slerp(q * l.rot, at.feet * Quaternion.Euler(0f, sg * (6f + 10f * _lie), 0f) * _footRest[i], feet);
            }
        }

        /// <summary>Lying: one hand on the belly, the other beside one, the head on its pillow. (Which hand is one's own habit.)</summary>
        void LieArms(Transform owner, float w, float s)
        {
            Lean(_neck, owner.right, 9f * w); Lean(_head, owner.right, 8f * w); if (_spine == null) return; bool left = _own < 1f;
            for (int i = 0; i < 2; i++)
            {
                var a = _arms[i]; float free = (1f - Mathf.SmoothStep(0f, 1f, Taken(i))) * w; if (!a.Whole || free <= 0.01f) continue; Vector3 side = i == 0 ? -owner.right : owner.right, up = owner.up, f = owner.forward; var palm = a.Palm;
                var to = (i == 0) == left ? _spine.position + up * (0.115f * s) + f * (0.0f * s) + side * (0.03f * s) : _hips.position + side * (0.24f * s) - up * (0.05f * s) + f * (0.02f * s);
                BendArm(a, palm, Way(a.upper.position, palm, to, free, up + side), side + up * 0.15f, free);
            }
        }
    }
}
