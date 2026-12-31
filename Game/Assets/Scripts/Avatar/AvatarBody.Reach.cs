using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// Reaching for things with the whole body. The hand goes to its place exactly; what brings it there is worked out from how
    /// far away the place is: first the shoulder goes with the arm, then the chest turns and leans, then the hips fold and go
    /// back over the heels, then the knees bend into a real squat, one foot back with its heel up. High up it is the shoulder
    /// and then the toes. How much of each is wanted is worked out afresh each frame from the body as the animation has it
    /// (never from last frame's result: that chases itself and shakes), and is then followed by springs, so nothing starts or
    /// stops with a jerk and the body settles once after the hand has arrived.
    /// </summary>
    public partial class AvatarBody
    {
        /// <summary>How a body is folded to bring its hands somewhere: the back forward, the hips down, the chest turned (+ to its right)
        /// and leaning over (+ to its right), and up on its toes. Degrees and metres.</summary>
        struct Stoop { public float bend, crouch, yaw, roll, tip; }

        bool _sneak; Spring _low;
        /// <summary>Going about crouched.</summary>
        public bool Sneaking => _sneak;
        Spring _bend, _squat, _twist, _side, _toes, _back, _hang, _kneeRest, _give;
        int _backFoot = 1; bool _kneeRoom = true;
        Vector3 _mid; float _armNow; bool _hasMid;      // the middle of the shoulders as the animation has them (in the owner's space), and an arm's length
        /// <summary>For checking: how far the body is bent forward to reach (degrees), and how far the hips are let down (metres).</summary>
        public float BendNow => Mathf.Max(0f, _bend.x);
        public float CrouchNow => Mathf.Max(0f, _squat.x);

        /// <summary>For checking: how the legs stand in a squat.</summary>
        public string LegsNow
        {
            get
            {
                if (_legs == null || !_legs[0].Whole || !_legs[1].Whole) return "";
                LegBones l = _legs[0], r = _legs[1]; var across = (transform.parent != null ? transform.parent : transform).right;
                return $"across the body, left to right: hips {Vector3.Dot(r.upper.position - l.upper.position, across):0.00} m apart, knees {Vector3.Dot(r.lower.position - l.lower.position, across):0.00}, feet {Vector3.Dot(r.foot.position - l.foot.position, across):0.00}; feet off where they were put {(l.foot.position - l.at).magnitude:0.000} and {(r.foot.position - r.at).magnitude:0.000}";
            }
        }

        // ------------------------------------------------------------------ how near it is looked at

        static int _camFrame = -1; static Vector3 _camAt; static float _camZoom = 1f;
        float _detail = 1f, _fine = 1f;      // (_fine: idle fingers, seen from a few steps away)
        /// <summary>How much of the small things is worth doing: 1 near by, 0 far away (fingers, collarbones, a free hand). My own body always.</summary>
        float Detail()
        {
            if (mine) { _fine = 1f; return 1f; }
            if (_camFrame != Time.frameCount)
            {
                _camFrame = Time.frameCount; var cam = Camera.main;
                if (cam != null) { _camAt = cam.transform.position; _camZoom = Mathf.Max(0.05f, Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 0.6f); }
            }
            float far = (_camAt - transform.position).magnitude * _camZoom / Mathf.Max(0.5f, Size); _fine = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 14f, far));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 34f, far));
        }

        // ------------------------------------------------------------------ the whole of it, once a frame

        void ArmsAndHands()
        {
            if (_hips == null || Animator == null || !Animator.isHuman) return;
            var owner = transform.parent != null ? transform.parent : transform;
            float dt = Time.deltaTime;
            // posing for a selfie: the right hand holds the phone up where the picture is taken from
            if (photoHand.HasValue) { rightHand.on = true; rightHand.worldTarget = photoHand; rightHand.grip = 0.55f; rightHand.noBend = true; }
            else if (_hadPhotoHand) { rightHand.on = false; rightHand.worldTarget = null; rightHand.noBend = false; }
            _hadPhotoHand = photoHand.HasValue;
            _detail = Detail();
            // where each hand is going, measured from the shoulders as they stand (before any bending)
            RememberShoulders(owner);
            Target(rightHand, owner, dt);
            Target(leftHand, owner, dt);
            HaulHands(owner, dt); ThrowOn(owner, dt);
            Errands(owner, dt);

            var want = new Stoop(); bool reaching = false;
            if (!seated && riding == null)
                for (int i = 1; i >= 0; i--)
                {
                    var sent = _errands[i].hand;
                    Plan(i == 1 ? rightHand : leftHand, i == 1, 1f - Mathf.SmoothStep(0, 1, sent.weight), owner, ref want, ref reaching);
                    Plan(sent, i == 1, 1f, owner, ref want, ref reaching);
                }
            else if (riding == null && !mine) want.bend = _seatLean;
            // going along crouched: low, the back over the knees, dipping a little with each step
            _low.To(_sneak ? 1f : 0f, _sneak ? 1.6f : 1.25f, 1f, dt); if (_low.x > 0.001f) { want.crouch = Mathf.Max(want.crouch, (0.26f + 0.012f * Mathf.Abs(_stride)) * Size * _low.x); want.bend = Mathf.Max(want.bend, 26f * _low.x); }
            want.yaw = Mathf.Clamp(want.yaw, -34f, 34f); want.roll = Mathf.Clamp(want.roll, -18f, 18f);
            float give = _dipFor > 0 && !seated ? _dip : 0f;      // (the knees give on landing)
            // the trunk is quicker than the legs, and both pass by a little and settle; and nobody comes up as fast as they went down
            float down = Mathf.Max(want.crouch, give);
            _bend.To(want.bend, want.bend < _bend.x - 1f ? 1.8f : 2.4f, 0.84f, dt); _squat.To(down, down < _squat.x - 0.01f && _give.x < 0.01f ? 1.5f : 2.2f, 0.88f, dt);
            _twist.To(want.yaw, 2.6f, 0.8f, dt); _side.To(want.roll, 2.4f, 0.8f, dt); _toes.To(want.tip, 2.4f, 1f, dt); _give.To(give, 2.2f, 0.8f, dt);
            _hang.To(_bend.x, 1.6f, 0.6f, dt);
            if (seated) { _squat.Set(0f); _toes.Set(0f); }
            Fold(owner, dt);
            OnRungs(owner, dt); OnTheWall(owner, dt); HaulLegs(owner);
            Free(owner, reaching, dt);
            Arm(rightHand, true, owner);
            Arm(leftHand, false, owner);
            // (an errand goes over what the hand was doing: a hand that holds a jug pours it)
            Arm(_errands[1].hand, true, owner);
            Arm(_errands[0].hand, false, owner);
        }

        void RememberShoulders(Transform owner)
        {
            var r = _arms[1]; var l = _arms[0]; if (!r.Whole || l.upper == null) return;
            _mid = Quaternion.Inverse(owner.rotation) * ((r.upper.position + l.upper.position) * 0.5f - owner.position);
            _armNow = (r.lower.position - r.upper.position).magnitude + (r.hand.position - r.lower.position).magnitude; _hasMid = true;
        }

        /// <summary>The other way round: the hand control position that would put the hand at this point.</summary>
        public Vector3 HandOffsetFor(Vector3 world)
        {
            var owner = transform.parent != null ? transform.parent : transform;
            var zero = HandTargetWorld(Vector3.zero);
            var unit = (HandTargetWorld(Vector3.forward) - zero).magnitude;
            return Quaternion.Inverse(owner.rotation) * (world - zero) / Mathf.Max(unit, 1e-4f);
        }

        /// <summary>Where a hand control position is in the world, on this avatar. (Measured from where the shoulders are
        /// before the body bends to reach: measured from the bent shoulders, what a friend was sent put the hand elsewhere.)</summary>
        public Vector3 HandTargetWorld(Vector3 fromShoulders)
        {
            var owner = transform.parent != null ? transform.parent : transform;
            if (!_hasMid && _arms != null) RememberShoulders(owner);
            if (!_hasMid) return owner.TransformPoint(new Vector3(0, EyeHeight - 0.25f, 0) + fromShoulders);
            return owner.position + owner.rotation * (_mid + fromShoulders * (_armNow / StandardArm));
        }

        // ------------------------------------------------------------------ how much of what

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>How far a hand's shoulder is from where the hand is going, with the body folded like this.</summary>
        float Short(ArmBones a, Vector3 to, in Stoop s, Transform owner)
        {
            Trunk(s, owner, out var qh, out var qs, out var qc);
            Vector3 h = _hips.position, p = _spine != null ? _spine.position : h, c = _chest != null ? _chest.position : p;
            var at = h + Hips(s, owner);
            at += qh * (p - h); at += qs * (c - p); at += qc * (a.upper.position - c);
            return (to - at).magnitude;
        }

        /// <summary>The hips: down, and back over the heels as the back comes forward, as anybody's do who doesn't want to fall over.</summary>
        Vector3 Hips(in Stoop s, Transform owner) => owner.up * (s.tip - s.crouch) + owner.forward * (s.tip * 0.8f - s.crouch * 0.03f - Mathf.Sin(Mathf.Clamp(s.bend, 0f, 90f) * Mathf.Deg2Rad) * 0.09f * Size);

        /// <summary>How the hips, the lower back and the chest are turned, each from how the animation has it. A back folds at the hips first and rounds after.</summary>
        void Trunk(in Stoop s, Transform owner, out Quaternion hips, out Quaternion spine, out Quaternion chest)
        {
            Vector3 r = owner.right, u = owner.up, f = owner.forward;
            hips = Folded(s.bend * 0.38f, s.yaw * 0.2f, s.roll * 0.25f, r, u, f); chest = Folded(s.bend, s.yaw, s.roll, r, u, f);
            spine = _chest != null ? Folded(s.bend * 0.72f, s.yaw * 0.6f, s.roll * 0.65f, r, u, f) : chest;
        }
        static Quaternion Folded(float bend, float yaw, float roll, Vector3 right, Vector3 up, Vector3 forward) =>
            Quaternion.AngleAxis(bend, right) * Quaternion.AngleAxis(-roll, forward) * Quaternion.AngleAxis(yaw, up);

        void Plan(HandControl c, bool right, float share, Transform owner, ref Stoop all, ref bool reaching)
        {
            if (share <= 0.001f || c.weight <= 0.001f || !c.on || c.noBend || c.phoneNow.HasValue) return;
            // (in the air nobody bends at the waist or squats to reach: there is no floor to reach down to. Down again, at once: a hand goes to the ground in a hard landing)
            float ground = (flying || carried ? 1f - Mathf.SmoothStep(0, 1, _flyW) : 1f) * (1f - _swimW);
            if (ground <= 0.001f) return;
            var a = _arms[right ? 1 : 0]; if (!a.Whole) return;
            float size = Size, sg = right ? 1f : -1f, k = Mathf.SmoothStep(0, 1, c.weight) * ground * share;
            Vector3 S = a.upper.position, T = c.world, palm = a.Palm;
            float full = (a.lower.position - S).magnitude + (palm - a.lower.position).magnitude, reach = full * 0.92f;
            Vector3 t = Quaternion.Inverse(owner.rotation) * (T - owner.position); float y = t.y / Mathf.Max(0.05f, size), over = T.y - S.y;
            var s = new Stoop();
            // the chest turns to face it, and brings the reaching shoulder forward
            float ext = Smooth(0.72f, 1.25f, (T - S).magnitude / reach), side = Vector3.Dot(T - S, owner.right) / reach;
            float az = Mathf.Clamp(Mathf.Atan2(t.x, Mathf.Max(t.z, 0.02f)) * Mathf.Rad2Deg, -80f, 80f);
            s.yaw = ext * Mathf.Clamp(az * 0.42f - sg * 15f, -34f, 34f);
            s.roll = ext * Mathf.Clamp(side, -1f, 1f) * Mathf.Lerp(10f, 18f, 1f - Smooth(0.32f, 0.86f, y));
            // folded no further than it takes: a little of the way down it is the back, further down more and more the knees
            float low = 1f - Smooth(0.32f, 0.86f, y), level = 1f - Smooth(0f, 0.3f * size, over);
            float most = Mathf.Lerp(52f, 76f, low) * level, hipsUp = Vector3.Dot(_hips.position - owner.position, owner.up), down = hipsUp * 0.5f * low;
            Stoop At(float u) { var p = s; p.bend = most * (1f - (1f - u) * (1f - u)); p.crouch = down * u * Mathf.Sqrt(u); return p; }
            float was = Short(a, T, s, owner), least = was, best = 0f;
            if (was > reach && most > 0.5f)
            {
                const int N = 12; float before = was;
                for (int i = 1; i <= N; i++)
                {
                    float d = Short(a, T, At(i / (float)N), owner);
                    if (d <= reach) { best = (i - 1 + (before - reach) / Mathf.Max(1e-5f, before - d)) / N; least = reach; break; }
                    if (d < least) { least = d; best = i / (float)N; }
                    before = d;
                }
            }
            s = At(best);
            if (low > 0f && least > reach) s.crouch = Mathf.Min(hipsUp * 0.66f, s.crouch + (least - reach) * low);
            // high up: on one's toes for the last of it
            s.tip = Mathf.Clamp(was - full - 0.02f * size, 0f, 0.085f * size) * Smooth(0.1f * size, 0.4f * size, over) * _plantW;
            all.bend = Mathf.Max(all.bend, s.bend * k); all.crouch = Mathf.Max(all.crouch, s.crouch * k); all.tip = Mathf.Max(all.tip, s.tip * k);
            all.yaw += s.yaw * k; all.roll += s.roll * k;
            if (s.crouch > 0.12f * size && _back.x < 0.03f) _backFoot = right ? 1 : 0;      // (the foot on the reaching side goes back, the other knee comes up in front)
            reaching |= s.crouch > 0.02f * size;
        }

        // ------------------------------------------------------------------ the trunk and the legs

        void Fold(Transform owner, float dt)
        {
            float size = Size, hipsUp = Vector3.Dot(_hips.position - owner.position, owner.up);
            var s = new Stoop { bend = Mathf.Max(0f, _bend.x), crouch = Mathf.Clamp(_squat.x, 0f, Mathf.Max(0f, hipsUp * 0.78f)), yaw = _twist.x, roll = _side.x, tip = Mathf.Max(0f, _toes.x) };
            if (seated) { s.bend = riding == null && !mine ? Mathf.Min(s.bend, 14f) : 0f; s.yaw = s.roll = 0f; }      // (at a table one comes forward to one's fork)
            _back.To(s.crouch > 0.17f * size && _give.x < 0.02f && _plantW > 0.9f ? 1f : s.crouch < 0.1f * size || _plantW < 0.5f ? 0f : _back.x > 0.5f ? 1f : 0f, 1.9f, 1f, dt);
            float land = Mathf.Max(0f, _give.x) / size * 60f;      // (landing, the back comes forward over the knees; the view stays level)
            if (s.bend + land < 0.02f && s.crouch < 0.0005f && s.tip < 0.0005f && Mathf.Abs(s.yaw) < 0.02f && Mathf.Abs(s.roll) < 0.02f && _back.x < 0.002f) return;

            bool legs = _legs[0].Whole && _legs[1].Whole && riding == null && !seated;
            for (int i = 0; i < 2; i++) { var l = _legs[i]; if (l.foot != null) { l.at = l.foot.position; l.rot = l.foot.rotation; } if (l.toes != null) { l.toesAt = l.toes.position; l.toesRot = l.toes.rotation; } }
            Quaternion h0 = _hips.rotation, s0 = _spine != null ? _spine.rotation : default, c0 = _chest != null ? _chest.rotation : default;
            Quaternion n0 = _neck != null ? _neck.rotation : default, f0 = _head != null ? _head.rotation : default;
            var fold = s; fold.bend += land;
            Trunk(fold, owner, out var qh, out var qs, out var qc);
            if (legs) { _hips.position += Hips(s, owner); _hips.rotation = qh * h0; }
            if (_spine != null) _spine.rotation = qs * s0;
            if (_chest != null) _chest.rotation = qc * c0;
            // the face doesn't go down with the back: it goes on looking at what the hand is after
            float nod = Mathf.Min(s.bend * 0.38f, Mathf.Max(0f, 78f - Mathf.Clamp(pitch, -70f, 70f)));
            var face = Quaternion.AngleAxis(nod, owner.right);
            if (_neck != null) _neck.rotation = Quaternion.Slerp(_neck.rotation, face * n0, 0.5f);
            if (_head != null) _head.rotation = face * f0;
            if (!legs) return;

            float deep = Mathf.Clamp01(s.crouch / Mathf.Max(0.05f, hipsUp * 0.78f)), bent = Smooth(0f, 0.12f * size, s.crouch), step = Mathf.Clamp01(_back.x);
            for (int i = 0; i < 2; i++)
            {
                var l = _legs[i]; float sg = i == 0 ? -1f : 1f; bool back = i == _backFoot;
                // on the ball of the foot: both on tiptoe, the hind one in a squat (it is lifted and set down there), and in the deepest squat the other a little
                float heel = Mathf.Asin(Mathf.Clamp(s.tip / Mathf.Max(0.05f, _ball[i]), 0f, 0.8f)) * Mathf.Rad2Deg + (back ? 38f * step : 0f) + 14f * Smooth(0.62f, 0.95f, deep);
                var to = l.at; var rot = l.rot;
                if (heel > 0.05f)
                {
                    var ball = l.toes != null ? l.toesAt : l.at + owner.forward * _ball[i] - owner.up * (_ankle[i] * 0.8f);
                    var q = Quaternion.AngleAxis(heel, l.rot * Quaternion.Inverse(_footRest[i]) * Vector3.right);
                    to = ball + q * (l.at - ball); rot = q * l.rot;
                }
                if (back && step > 0.001f) to += owner.forward * (-0.24f * size * step) + owner.up * (0.16f * size * step * (1f - step));
                // the knees go out over the toes, further the deeper; from however the animation has them
                var hinge = l.upper.rotation * l.hinge; var dir = (l.at - l.upper.position).normalized;
                var asIs = Vector3.Cross(hinge, dir); var way = owner.forward + owner.right * (sg * Mathf.Lerp(0.3f, back ? 0.35f : 0.62f, deep));
                BendLimb(l.upper, l.lower, l.foot.position, to, Vector3.Slerp(asIs, way.normalized, bent), hinge, owner.forward, 0.003f * bent + 1e-5f);
                l.foot.rotation = rot; l.at = to;
                if (l.toes != null && heel > 0.05f) l.toes.rotation = l.toesRot;      // (the toes stay flat on the floor)
            }
        }

        // ------------------------------------------------------------------ an arm that has nothing to do

        /// <summary>When the back folds, an arm hangs down from it (it doesn't stick out behind), swinging a little; and in a
        /// deep squat the hand that isn't reaching rests on its knee.</summary>
        void Free(Transform owner, bool reaching, float dt)
        {
            float hang = _hang.x * 0.82f, size = Size;
            _kneeRest.To(reaching && _squat.x > 0.2f * size && _plantW > 0.9f && _kneeRoom && _detail > 0.01f ? 1f : 0f, reaching ? 1.7f : 2.6f, 0.9f, dt);
            for (int i = 0; i < 2; i++)
            {
                var c = i == 0 ? leftHand : rightHand; var a = _arms[i]; float free = 1f - Mathf.SmoothStep(0, 1, Taken(i));
                if (!a.Whole || free <= 0.001f) continue;
                if (Mathf.Abs(hang) > 0.05f) a.upper.rotation = Quaternion.AngleAxis(-hang * free, owner.right) * a.upper.rotation;
                float rest = Mathf.Clamp01(_kneeRest.x) * free;
                if (c.on || _errands[i].hand.on || i == _backFoot || !_legs[i].Whole || _squat.x < 0.05f * size && rest <= 0.001f) continue;
                var l = _legs[i]; var side = i == 0 ? -owner.right : owner.right; Vector3 palm = a.Palm;
                var knee = l.lower.position + owner.up * (0.075f * size) - owner.forward * (0.05f * size);
                // (the further it is folded, the nearer the knee is to the shoulder: the hand goes down the shin; with no room even for that the arm goes on hanging)
                float arm = (a.lower.position - a.upper.position).magnitude + (palm - a.lower.position).magnitude;
                knee = Vector3.Lerp(Vector3.Lerp(l.lower.position, l.foot.position, 0.62f) + side * (0.06f * size), knee, Smooth(0.5f, 0.95f, (knee - a.upper.position).magnitude / arm));
                _kneeRoom = (knee - a.upper.position).magnitude > (_kneeRoom ? 0.42f : 0.55f) * arm;
                if (rest <= 0.001f) continue;
                BendArm(a, palm, Way(a.upper.position, palm, knee, rest, owner.forward + side * 0.5f), side - owner.up * 0.4f - owner.forward * 0.3f, rest);
                CurlFingers(i == 1, 0.22f * rest);
            }
        }

        // ------------------------------------------------------------------ a hand's way there

        void Target(HandControl c, Transform owner, float dt)
        {
            c.weight = Mathf.MoveTowards(c.weight, c.on ? 1f : 0f, dt * (c.on ? 5f : c.leave));
            c.gripNow = Mathf.Lerp(c.gripNow, c.on ? c.grip : 0f, 1f - Mathf.Exp(-20f * dt));
            if (c.weight <= 0.001f) { c.started = false; c.phoneNow = null; return; }
            c.phoneNow = c.on && !c.worldTarget.HasValue ? c.phone?.Invoke() : null;
            if (c.phoneNow.HasValue) { c.world = c.phoneNow.Value.at; c.rel.Set(owner.InverseTransformPoint(c.world)); c.started = true; return; }
            if (!c.on && c.started) { c.world = owner.TransformPoint(c.rel.x); return; }      // (let go: the arm sinks from where it is)
            var want = c.worldTarget ?? HandTargetWorld(c.local);
            bool phone = !c.worldTarget.HasValue && (c.local - PhoneLocal).sqrMagnitude < 0.0009f;
            // the phone is held the way I look: where my head is turned from my body (in a seat, or with the autopilot
            // flying me) the hand takes it round with my face, as far as an arm does
            var round = phone ? Quaternion.Euler(0, Mathf.Clamp(headYaw, -75f, 75f), 0) : Quaternion.identity;
            if (phone && Mathf.Abs(headYaw) > 0.5f) want = HandTargetWorld(round * c.local);
            // flying with the phone out: it is held before the face, wherever the body's tip has put the face
            if (phone && _flyW > 0.001f && _head != null)
            {
                float scale = (HandTargetWorld(Vector3.forward) - HandTargetWorld(Vector3.zero)).magnitude;
                want = Vector3.Lerp(want, _head.position + _flyFace * (round * PhoneFromHead * scale), Mathf.SmoothStep(0, 1, _flyW));
            }
            // The hand eases to where it is going, and the easing rides with the body. (Eased in the world, the point trailed
            // behind by a twelfth of a second of travel: at 30 m/s in the flying shoes the arm reached back through the body
            // for it, and the body bent and squatted after it.)
            var rel = owner.InverseTransformPoint(want);
            if (!c.started || c.worldTarget.HasValue) c.rel.Set(rel); else c.rel.To(rel, 4f, 1f, dt);
            c.world = c.worldTarget.HasValue ? want : owner.TransformPoint(c.rel.x);
            c.started = true;
        }

        void Arm(HandControl c, bool right, Transform owner)
        {
            if (c.weight <= 0.001f) return;
            float w = Mathf.SmoothStep(0, 1, c.weight);
            var a = _arms[right ? 1 : 0];
            if (!a.Whole) return;
            Transform lower = a.lower, hand = a.hand;
            var side = right ? owner.right : -owner.right;

            // two-bone reach: the elbow goes where a real elbow would (down, out to the side, a little back), the
            // forearm then points the palm at the target (the palm, not the wrist: that's what you reach with).
            Quaternion held = default; bool phone = c.phoneNow.HasValue && PhoneInPalm(c, right, hand, out held);
            Vector3 Tip() => phone ? hand.position : a.Palm;
            if (!phone) Shoulder(a, c.world, w * _detail, owner);
            Vector3 S = a.upper.position, H = Tip();
            float len = (lower.position - S).magnitude + (H - lower.position).magnitude;
            var to = w >= 1f ? c.world : Way(S, H, c.world, w, owner.forward + side * 0.5f + owner.up * 0.2f);
            BendArm(a, H, to, c.around ? side * 1.5f - owner.up * 0.35f : -owner.up + side * 0.6f - owner.forward * 0.25f, w);
            if (phone)
            {
                // the hand turned round the phone; the forearm takes its share of the turn, or the wrist would be wrung
                ForearmShare(lower, hand, held * Quaternion.Inverse(hand.rotation), 0.6f * w);
                hand.rotation = Quaternion.Slerp(hand.rotation, held, w);
            }
            else
            {
                bool turned = false;
                if (a.Index != null && a.Little != null && a.Middle != null)
                {
                    var length = (a.Middle.position - hand.position).normalized; var thumb = a.Index.position - a.Little.position;
                    if (c.along.HasValue)
                    {
                        // holding something: the hand rolls about its own length (as a forearm turns, which takes half of it) so
                        // the thing runs through the fist the way it should: thumb towards `along`
                        // (a thing that runs nearly along the hand itself gives no way to roll to: then it stays as it is)
                        float say = Smooth(0.12f, 0.45f, Vector3.ProjectOnPlane(c.along.Value.normalized, length).magnitude);
                        if (Roll(thumb, c.along.Value, length, out float roll))
                        {
                            // (half way round there are two ways to turn: a forearm goes over from the one to the other, it doesn't jump)
                            c.rolled = w < 0.05f ? roll * say : Mathf.MoveTowards(c.rolled, roll * say, 720f * Time.deltaTime);
                            lower.rotation = Quaternion.AngleAxis(c.rolled * 0.5f * w, (hand.position - lower.position).normalized) * lower.rotation;
                            length = (a.Middle.position - hand.position).normalized;
                            if (Roll(a.Index.position - a.Little.position, c.along.Value, length, out float left)) hand.rotation = Quaternion.AngleAxis(left - roll + c.rolled * w, length) * hand.rotation;
                            turned = true;
                        }
                    }
                    else if (c.face.HasValue)
                    {
                        // the palm turned to what it is laid on or pressed against (a wrist bends so far and no further)
                        var palm = Vector3.Cross(length, thumb).normalized * (right ? 1f : -1f);
                        var turn = Springs.Turned(Vector3.ClampMagnitude(Springs.Axis(Quaternion.FromToRotation(palm, c.face.Value)), 95f) * w); var goal = turn * hand.rotation;
                        ForearmShare(lower, hand, turn, 0.6f); hand.rotation = Quaternion.RotateTowards(hand.rotation, goal, 62f); turned = true;
                    }
                }
                // turning the hand has moved the palm off the spot: the arm brings it back
                if (turned && (to - a.Palm).sqrMagnitude > 1e-6f)
                {
                    var keep = hand.rotation; var elbow = Vector3.ProjectOnPlane(lower.position - S, hand.position - S);
                    BendArm(a, hand.position, hand.position + (to - a.Palm), elbow, 0f); hand.rotation = keep;
                }
            }
            c.armLength = len; c.targetDistance = (c.world - S).magnitude; c.miss = c.missMid = (Tip() - c.world).magnitude;

            // the fingers: open (as the model was made, whatever the animation is doing with them), then closed by the grip
            if (_detail <= 0.01f) return;
            float f = w * _detail;
            OpenFingers(right, f);
            if (phone && right && grip != null) GripFingers(f); else if (phone) CurlFingers(right, f, PhoneFingers, PhoneThumb); else CurlFingers(right, f, null, null, c.gripNow);
        }

        /// <summary>A hand's way from one place to another goes round its shoulder, in front of the body: straight across, it
        /// would go through the body or right past the shoulder, and the arm would fly round.</summary>
        static Vector3 Way(Vector3 shoulder, Vector3 from, Vector3 to, float w, Vector3 round)
        {
            Vector3 a = from - shoulder, b = to - shoulder; float la = a.magnitude, lb = b.magnitude; if (la < 1e-4f || lb < 1e-4f) return Vector3.Lerp(from, to, w);
            a /= la; b /= lb; var d = a * (1f - w) + b * w + round * (w * (1f - w) * 1.4f * (1f - Vector3.Dot(a, b)));
            return d.sqrMagnitude < 1e-6f ? Vector3.Lerp(from, to, w) : shoulder + d.normalized * Mathf.Lerp(la, lb, w);
        }

        /// <summary>The collarbone: the shoulder goes some of the way with a hand that reaches far or high.</summary>
        void Shoulder(ArmBones a, Vector3 to, float w, Transform owner)
        {
            if (a.shoulder == null || w <= 0.001f) return;
            Vector3 S = a.upper.position, now = S - a.shoulder.position, want = to - a.shoulder.position;
            float len = (a.lower.position - S).magnitude + (a.Palm - a.lower.position).magnitude, far = Smooth(0.7f, 1.15f, (to - S).magnitude / Mathf.Max(0.01f, len));
            if (far <= 0.001f || now.sqrMagnitude < 1e-6f || want.sqrMagnitude < 1e-6f) return;
            var turn = Vector3.ClampMagnitude(Springs.Axis(Quaternion.FromToRotation(now, want)) * 0.4f, 19f) * (far * w);
            if (Vector3.Dot(want.normalized - now.normalized, owner.up) < 0f) turn *= 0.55f;      // (a shoulder goes up further than it goes down)
            a.shoulder.rotation = Springs.Turned(turn) * a.shoulder.rotation;
        }

        /// <summary>Bends an arm so that its end (the palm, or the wrist) comes to a place, the elbow going this way; w is how
        /// far it is taken from how the animation has it (0: only as much as it takes).</summary>
        static void BendArm(ArmBones a, Vector3 end, Vector3 to, Vector3 way, float w)
        {
            Transform upper = a.upper, lower = a.lower;
            Vector3 S = upper.position, se = lower.position - S, ef = end - S - se;
            float la = se.magnitude, lb = ef.magnitude; if (la < 1e-4f || lb < 1e-4f) return;
            var off = to - S; float far = off.magnitude; if (far < 1e-4f) return;
            var dir = off / far; float d = Mathf.Clamp(far, Mathf.Abs(la - lb) + 0.01f, la + lb - 0.005f * w - 1e-5f);
            // where the elbow is now, out from the line to the hand: by itself if it is bent, by its hinge if it is straight
            var hinge = upper.rotation * a.hinge; var was = (end - S).normalized;
            var outNow = Vector3.ProjectOnPlane(se, was); var byHinge = Vector3.Cross(hinge, was);
            float bent = Smooth(0.02f, 0.12f, outNow.magnitude / la);
            var pole = Vector3.Slerp(byHinge.sqrMagnitude > 1e-6f ? byHinge.normalized : way.normalized, outNow.sqrMagnitude > 1e-8f ? outNow.normalized : way.normalized, bent);
            pole = Quaternion.FromToRotation(was, dir) * pole;      // (taken along as the arm swings to the new line)
            var wanted = Vector3.ProjectOnPlane(way, dir); if (wanted.sqrMagnitude < 1e-6f) wanted = Vector3.ProjectOnPlane(Vector3.down, dir); if (wanted.sqrMagnitude < 1e-6f) return;
            var bend = Vector3.ProjectOnPlane(w <= 0f ? way : Vector3.Slerp(pole, wanted.normalized, w), dir); if (bend.sqrMagnitude < 1e-6f) bend = wanted; bend.Normalize();
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            var elbow = dir * (la * cosA) + bend * (la * Mathf.Sqrt(1f - cosA * cosA));
            var q = Quaternion.FromToRotation(se, elbow);
            // the upper arm rolls most of the way to where the elbow's own hinge folds it (the rest is give in the joint)
            var h = Vector3.Cross(dir, bend);
            if (w > 0f) { var axis = elbow / la; var hn = Vector3.ProjectOnPlane(q * hinge, axis); if (hn.sqrMagnitude > 1e-4f) q = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(hn, h, axis), -75f, 75f) * 0.6f * w, axis) * q; }
            upper.rotation = q * upper.rotation;
            // the forearm about the elbow's hinge first, then whatever little is left: the shortest way, a forearm folding nearly
            // back on itself has no settled way to turn, and the arm flaps from frame to frame
            AimHinged(lower, q * ef, (dir * d - elbow).normalized, h, 1f);
        }

        /// <summary>Of a turn of the hand, the part that is about the forearm's length: the forearm takes this share of it.</summary>
        static void ForearmShare(Transform lower, Transform hand, Quaternion turn, float share)
        {
            var bone = (hand.position - lower.position).normalized; float along = Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), bone);
            lower.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0, 2f * Mathf.Atan2(along, turn.w) * Mathf.Rad2Deg) * share, bone) * lower.rotation;
        }

        /// <summary>How far to roll about this line for one direction to come round to the other.</summary>
        static bool Roll(Vector3 from, Vector3 to, Vector3 about, out float degrees)
        {
            from = Vector3.ProjectOnPlane(from, about); to = Vector3.ProjectOnPlane(to, about); degrees = 0f;
            if (from.sqrMagnitude <= 1e-6f || to.sqrMagnitude <= 1e-6f) return false;
            degrees = Vector3.SignedAngle(from, to, about); return true;
        }
    }
}
