using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// What a body does when it does nothing: it breathes (faster and deeper after a run or a climb, and slowly calm again),
    /// lets its weight sink onto one leg and after a while onto the other, looks about with the eyes first and the head a
    /// moment after, lets its arms hang and swing with how it moves, and never holds a hand flat. Everybody has a pace of
    /// their own, so no two are ever in time. Of my own body the head and the face are left to me.
    /// </summary>
    public partial class AvatarBody
    {
        // ------------------------------------------------------------------ a pace of one's own

        uint _luck; float _own = 1f; bool _living;
        /// <summary>This body's own dice (0 to 1): the same for nobody else, and nothing else in the game is rolled with them.</summary>
        float Roll01() { _luck ^= _luck << 13; _luck ^= _luck >> 17; _luck ^= _luck << 5; return (_luck & 0xFFFFFF) / 16777216f; }
        float Roll(float a, float b) => a + (b - a) * Roll01();
        /// <summary>A slow wandering between -1 and 1, each its own (lane) and each body's its own.</summary>
        float Wander(float lane, float hz) => Mathf.Clamp(Mathf.PerlinNoise(_wander + lane * 17.3f, Time.time * hz * _own + lane * 5.1f) * 2.4f - 1.2f, -1f, 1f);
        float _wander;

        /// <summary>How fast this body's animations go while it stands or sits (walking, everybody's feet have to keep up with the ground).</summary>
        float OwnPace => Mathf.Lerp(_own, 1f, Mathf.InverseLerp(0.1f, 0.6f, seated ? 0f : speed));

        void Begin()
        {
            _living = true; _luck = (uint)GetInstanceID() * 2654435761u ^ 0x9E3779B9u; if (_luck == 0) _luck = 7; for (int i = 0; i < 4; i++) Roll01();
            _own = Roll(0.88f, 1.13f); _wander = Roll(0f, 900f); _breath = Roll01(); _weightAt = Time.time + Roll(1f, 7f); _weight = Roll01() < 0.5f ? -1f : 1f; _glanceAt = Time.time + Roll(0.5f, 3f);
            var p = GetComponentInParent<Together.Net.RemotePlayer>(); _person = false;
            if (p != null) { _person = true; foreach (var n in Together.AI.AiSpawner.Names()) if (string.Equals((n ?? "").Trim(), (p.playerName ?? "").Trim(), System.StringComparison.OrdinalIgnoreCase)) _person = false; }
            Strands.On(this, _head, _hips);
            // (everybody stands by the same animation: each begins it somewhere else)
            if (Animator != null && Animator.runtimeAnimatorController != null && Animator.GetCurrentAnimatorStateInfo(0).IsName("Move") && speed < 0.1f) Animator.Play("Move", 0, Roll01());
        }

        // ------------------------------------------------------------------ how it moves over the ground

        Vector3 _wasAt, _gone, _gone0; Transform _groundWas; float _goes; bool _been; Felt _felt;
        /// <summary>How far its owner has gone since the last frame, how fast that is, and what of it is felt.</summary>
        void Moved(Transform owner, float dt)
        {
            var at = ground != null ? ground.InverseTransformPoint(owner.position) : owner.position; if (ground != _groundWas) { _groundWas = ground; _been = false; }
            _gone = _been ? at - _wasAt : Vector3.zero; _wasAt = at; _been = true; if (ground != null) _gone = ground.TransformVector(_gone); _gone0 = _gone;
            float far = new Vector2(_gone.x, _gone.z).magnitude; if (far > 0.6f * Size + 14f * dt) { _gone = Vector3.zero; far = 0f; _felt.Forget(); _here = false; }
            _goes = Mathf.Lerp(_goes, far / dt / Size, 1f - Mathf.Exp(-22f * dt));
            if (stepTurns) _felt.Step(owner.position, dt, 16f, 2.6f); else _felt.Forget();
        }

        // ------------------------------------------------------------------ breath

        float _breath, _effort;
        /// <summary>How out of breath: 0 calm, 1 after a long run.</summary>
        public float Effort => _effort;

        void Breathe(Transform owner, float dt)
        {
            float work = _climbW > 0.3f || _clingW > 0.3f || _haulT >= 0f ? 0.75f : _swimW > 0.4f ? 0.3f + 0.4f * _swimGo : handstand > 0.3f ? 0.65f : airborne || flying || seated || riding != null ? 0f : Mathf.Clamp01((speed - 1.6f) / 3.4f);
            _effort = Mathf.MoveTowards(_effort, work, dt * (work > _effort ? 0.09f : 0.035f));
            _breath += dt * _own * Mathf.Lerp(0.23f, 0.7f, _effort); if (_breath >= 1f) _breath -= 1f;
            if (_detail <= 0.01f || _spine == null || Flopped) return;
            // in over two fifths, out over the rest, with a rest at the bottom of it (none of that when out of breath)
            float turn = 0.42f, end = Mathf.Lerp(0.86f, 1f, _effort);
            float air = _breath < turn ? Mathf.SmoothStep(0f, 1f, _breath / turn) : 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_breath - turn) / (end - turn)));
            float deep = Mathf.Lerp(1f, 2.6f, _effort) * _detail * (1f - 0.6f * _swimW) * (0.92f + 0.16f * Wander(1, 0.05f)), a = (air - 0.4f) * deep; Vector3 r = owner.right, f = owner.forward;
            // (what the chest leans back the small of the back gives forward: the head stays where it is)
            Quaternion n0 = _neck != null ? _neck.rotation : default, h0 = _head != null ? _head.rotation : default;
            float roll = Wander(2, 0.07f) * 0.7f * _detail, nod = Wander(3, 0.09f) * 0.5f * _detail;
            Lean(_spine, r, 0.55f * a + nod); Lean(_spine, f, roll); if (_chest != null) { Lean(_chest, r, -1.5f * a - nod * 0.8f); Lean(_chest, f, -roll * 1.3f); }
            for (int i = 0; i < 2; i++)
            {
                var m = _arms[i]; if (m.shoulder == null || m.upper == null || _lie > 0.3f) continue; var hang = m.upper.rotation;
                Lean(m.shoulder, f, (i == 0 ? -1f : 1f) * 1.7f * a); m.upper.rotation = hang;
            }
            if (_neck != null) _neck.rotation = Quaternion.Slerp(_neck.rotation, n0, 0.6f); if (_head != null) _head.rotation = h0;
        }
        static void Lean(Transform t, Vector3 axis, float degrees) { if (t != null) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation; }

        // ------------------------------------------------------------------ the weight on one leg, then the other

        float _weight = 1f, _weightAt; Spring _shift;
        /// <summary>Which leg it stands on just now: -1 the left, 1 the right, in between while it goes over.</summary>
        public float StandsOn => _shift.x;

        /// <summary>The hips go over one foot, the free side sinks a little, and the back curves back, so that the head stays where it was. (The feet are put back down after this.)</summary>
        void Weigh(Transform owner, float dt, bool rest, float push)
        {
            if (Time.time > _weightAt) { _weightAt = Time.time + Roll(5f, 15f); _weight = Roll01() < 0.16f ? Roll(-0.25f, 0.25f) : (_weight > 0f ? -1f : 1f) * Roll(0.55f, 1f); }
            _shift.To(rest ? _weight + 0.08f * Wander(4, 0.13f) : 0f, rest ? 0.42f : 1.5f, 1f, dt);
            float s = _shift.x * _detail * _plantW * (1f - Mathf.Clamp01(_squat.x / (0.2f * Size))); if (Mathf.Abs(s) < 0.002f && Mathf.Abs(push) < 1e-4f || _spine == null || _hips == null) return;
            Vector3 f = owner.forward; Quaternion n0 = _neck != null ? _neck.rotation : default, h0 = _head != null ? _head.rotation : default, c0 = _chest != null ? _chest.rotation : default; Vector3 was = _head != null ? _head.position : default;
            _hips.position += owner.right * (0.027f * Size * s + push) - owner.up * (0.004f * Size * Mathf.Abs(s)); Lean(_hips, f, 2.4f * s); Lean(_spine, f, 1.1f * s);
            if (_chest != null) { _chest.rotation = c0; Lean(_chest, f, -1.6f * s); }
            if (_neck != null) _neck.rotation = Quaternion.Slerp(_neck.rotation, n0, 0.7f); if (_head == null) return; _head.rotation = h0;
            // (what is left of it the back takes: nobody's view goes to and fro with their hips)
            float off = Vector3.Dot(_head.position - was, owner.right), high = Mathf.Max(0.1f, Vector3.Dot(_head.position - _spine.position, owner.up)); Lean(_spine, f, Mathf.Atan2(off, high) * Mathf.Rad2Deg); _head.rotation = h0;
        }

        // ------------------------------------------------------------------ arms that hang

        Spring _swingF; float _stride; Spring _swingL, _swingR;
        /// <summary>Arms that nobody is using hang from their shoulders: they stay behind a little as the body goes off, come on as it stops, and
        /// go out as it turns; the shoulders go against the hips in a walk; an elbow is never locked, a hand never flat.</summary>
        void Loose(Transform owner, float dt)
        {
            bool onFeet = !seated && !airborne && !swimming && !flying && riding == null && !carried && _climbW <= 0f && _clingW <= 0f && handstand <= 0f && _gesture == null;
            float k = onFeet ? 1f : 0f, turn = Mathf.Clamp(_yawRate, -400f, 400f); Vector3 acc = _felt.Acc / Mathf.Max(0.4f, Size);
            _swingF.To(k * Mathf.Clamp(Vector3.Dot(acc, owner.forward) * 1.5f, -15f, 15f), 1.25f, 0.5f, dt);
            float side = Mathf.Clamp(-Vector3.Dot(acc, owner.right) * 1.1f, -8f, 8f), wide = Mathf.Abs(turn) * 0.016f;
            _swingL.To(k * Mathf.Clamp(-side * 0.5f + wide - Mathf.Min(0f, side) * 0.5f, 0f, 9f), 1.3f, 0.6f, dt); _swingR.To(k * Mathf.Clamp(side * 0.5f + wide + Mathf.Max(0f, side) * 0.5f, 0f, 9f), 1.3f, 0.6f, dt);
            if (_detail <= 0.01f || _arms == null) return; float d = _detail; Vector3 r = owner.right, f = owner.forward;
            // against the legs: the foot in front, the other shoulder in front
            float apart = _legs[0].foot != null && _legs[1].foot != null && onFeet ? Vector3.Dot(_legs[1].foot.position - _legs[0].foot.position, f) / (0.5f * Size) : 0f;
            _stride = Mathf.Lerp(_stride, Mathf.Clamp(apart, -1f, 1f) * Mathf.Clamp01(speed / 1.2f), 1f - Mathf.Exp(-16f * dt));
            if (Mathf.Abs(_stride) > 0.01f && _chest != null) { var h0 = _head != null ? _head.rotation : default; var n0 = _neck != null ? _neck.rotation : default; Lean(_chest, owner.up, 2.6f * _stride * d); if (_neck != null) _neck.rotation = n0; if (_head != null) _head.rotation = h0; }
            for (int i = 0; i < 2; i++)
            {
                var a = _arms[i]; float free = (1f - Mathf.SmoothStep(0f, 1f, Taken(i))) * d; if (!a.Whole || free <= 0.01f) continue;
                float sg = i == 0 ? -1f : 1f, still = 1f - Mathf.Clamp01(speed / 0.8f), swing = _swingF.x + still * k * Wander(6 + i, 0.16f) * 1.2f, open = (i == 0 ? _swingL.x : _swingR.x) + still * k * (0.6f + 0.6f * Wander(8 + i, 0.11f));
                if (Mathf.Abs(swing) > 0.02f) { Lean(a.upper, r, swing * free); Lean(a.lower, r, swing * -0.35f * free); }
                if (open > 0.02f) Lean(a.upper, f, sg * open * free);
                if (airborne || handstand > 0f || flying) continue;
                // the elbow gives
                Vector3 u = a.lower.position - a.upper.position, l = a.hand.position - a.lower.position; float bent = Vector3.Angle(u, l), least = 9f + 2f * Wander(10 + i, 0.1f);
                if (bent < least) a.lower.rotation = Quaternion.AngleAxis(-(least - bent) * free, a.upper.rotation * a.hinge) * a.lower.rotation;
                // and the fingers
                if (_fine <= 0.01f || a.Middle == null || a.joints[4] == null) continue;
                float curl = Vector3.Angle(a.Middle.position - a.hand.position, a.joints[4].position - a.Middle.position), flat = Mathf.Clamp01((22f - curl) / 14f) + 0.18f + 0.18f * Wander(12 + i, 0.12f);
                CurlFingers(i == 1, free * _fine * flat * 1.25f, null, null, 0f);
            }
        }

        // ------------------------------------------------------------------ looking about

        float _glanceAt, _headAt, _headTo, _headToUp; Vector2 _glance; bool _away, _person; Spring _meetYaw, _meetUp; float _lookNow; bool _here;

        /// <summary>Where the eyes go beside what they are looking at (degrees, right and down): they jump, stay, and jump again.
        /// The head comes after, a moment later and only for a real look. Somebody with a face before them looks away now and then,
        /// as anybody does; a friend's eyes stay where the friend looks, but for the little jumps no eye is without.</summary>
        void Glances(bool meeting, bool busy)
        {
            if (mine || _face == "sleep" || !_living) { _glance = Vector2.zero; _headTo = _headToUp = 0f; return; }
            if (Time.time >= _glanceAt)
            {
                float r = Roll01(); var small = new Vector2(Roll(-2f, 2f), Roll(-1.4f, 1.4f)); float stay = Roll(0.6f, 2.2f); bool far = false;
                if (busy || _person || _inMirror) _away = false;
                else if (meeting) { _away = !_away && r > 0.72f; if (_away) { small = new Vector2((r > 0.86f ? 1f : -1f) * Roll(8f, 17f), Roll(-5f, 9f)); stay = Roll(0.5f, 1.2f); } else stay = Roll(1f, 3.2f); }
                else if (r < 0.5f) { small = new Vector2((r < 0.25f ? 1f : -1f) * Roll(7f, 27f), Roll(-7f, 9f)); far = true; stay = Roll(0.9f, 3.6f); }
                _glance = small; _glanceAt = Time.time + stay; _headAt = Time.time + Roll(0.07f, 0.2f); _goesAlong = far ? Roll(0.35f, 0.65f) : 0.12f;
            }
            if (Time.time >= _headAt) { _headTo = _glance.x * _goesAlong; _headToUp = _glance.y * _goesAlong; }
        }
        float _goesAlong;
    }
}
