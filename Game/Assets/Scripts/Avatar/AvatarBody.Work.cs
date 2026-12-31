using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// The body at work. The hands are sent to what is worked on (AvatarBody.Act.cs); this is the rest of it: the hips go over the foot that carries, down and back
    /// into a pull, the back comes round with the arms, the feet step to where the work wants them and stay there. Whatever is worked on says each frame how the
    /// body should stand into it (Stand), and springs take it there and let it go again. Everybody has a pace of their own, no stroke is quite as long as the last,
    /// and after some they get their breath back: no two people are ever in time.
    /// </summary>
    public partial class AvatarBody
    {
        /// <summary>How somebody stands into their work. Meters, for a body of ordinary size: the hips to the right, forward and down; the feet further apart, and the left
        /// one ahead of the right (- the right one). Degrees: the back forward, turned to the right, over to the right; the face down.</summary>
        public struct Stance
        {
            public float side, fore, low, bend, yaw, roll, wide, ahead, nod;
            public static Stance Mix(in Stance a, in Stance b, float t) => new Stance { side = Mathf.Lerp(a.side, b.side, t), fore = Mathf.Lerp(a.fore, b.fore, t), low = Mathf.Lerp(a.low, b.low, t), bend = Mathf.Lerp(a.bend, b.bend, t), yaw = Mathf.Lerp(a.yaw, b.yaw, t), roll = Mathf.Lerp(a.roll, b.roll, t), wide = Mathf.Lerp(a.wide, b.wide, t), ahead = Mathf.Lerp(a.ahead, b.ahead, t), nod = Mathf.Lerp(a.nod, b.nod, t) };
        }
        Stance _stance; int _stanceFrame = -10; float _standW, _feetW; Spring _sSide, _sFore, _sLow, _sBend, _sYaw, _sRoll, _sNod; readonly Vector2[] _stepAt = new Vector2[2], _stepWas = new Vector2[2]; readonly float[] _stepU = { 1f, 1f };
        /// <summary>How much of the body is at work (0..1), and for checking how its hips are shifted (meters: right, up, forward).</summary>
        public float WorkNow => _standW;
        public Vector3 WorkShift => new Vector3(_sSide.x, -_sLow.x, _sFore.x) * (Size * _standW);

        /// <summary>Stands so, for this frame: call it every frame it is at that work, before the bodies are posed.</summary>
        public void Stand(in Stance s) { _stance = s; _stanceFrame = Time.frameCount; }
        /// <summary>Can it be put to work: on its feet or in a seat, awake, and not on something that has the body already?</summary>
        public bool CanWork => !HandsBusy && !Rising && !airborne && !swimming && !flying && !carried && tumble == Quaternion.identity;

        // ---- a pace of one's own
        float _beat, _beatPace = 1f, _beatRest, _beatEase; int _beatN, _beatOf = -1, _beatFrame = -10; uint _beatSeed;
        float Chance() { if (_beatSeed == 0) _beatSeed = (uint)GetInstanceID() * 2654435761u | 1u; _beatSeed ^= _beatSeed << 13; _beatSeed ^= _beatSeed >> 17; _beatSeed ^= _beatSeed << 5; return (_beatSeed & 0xffffff) / 16777216f; }
        /// <summary>How far through this stroke it is (0..1), at so many seconds a stroke; after some strokes there is a rest of so many seconds (0: never), and rest goes to 1.
        /// job: what it is at (another job begins afresh). hold: no stroke begins (nothing to do just now).</summary>
        float Beat(int job, float seconds, int strokes, float restFor, out float rest, bool hold = false)
        {
            float dt = Time.deltaTime; if (_beatOf != job || Time.frameCount - _beatFrame > 2) { _beatOf = job; _beat = Chance() * 0.35f; _beatN = (int)(Chance() * strokes * 0.6f); _beatPace = 0.88f + 0.26f * Chance(); _beatRest = 0; _beatEase = 0; }
            if (_beatFrame != Time.frameCount)
            {
                _beatFrame = Time.frameCount; if (_beatRest > 0) { _beatRest -= dt; if (hold) _beatRest = Mathf.Max(_beatRest, 0.05f); }
                else
                {
                    _beat += dt / Mathf.Max(0.1f, seconds * _beatPace);
                    if (_beat >= 1f) { _beat -= 1f; _beatN++; _beatPace = 0.88f + 0.26f * Chance(); if (hold) { _beatRest = 0.2f; _beat = 0; } else if (restFor > 0 && _beatN >= strokes) { _beatN = (int)(Chance() * strokes * 0.45f); _beatRest = restFor * (0.6f + 0.8f * Chance()); _beat = 0; } }
                }
                _beatEase = Mathf.MoveTowards(_beatEase, _beatRest > 0 ? 1f : 0f, dt * 2.6f);
            }
            rest = Mathf.SmoothStep(0, 1, _beatEase); return _beat;
        }
        /// <summary>Which stroke since the last rest.</summary>
        int BeatCount => _beatN;
        /// <summary>A slow thing of its own, -1 to 1, never the same: the weight going from the one foot to the other.</summary>
        float Drift(float pace, float which) { if (_beatSeed == 0) Chance(); return Mathf.Clamp(Mathf.PerlinNoise(Time.time * pace, (_beatSeed0 == 0 ? _beatSeed0 = (_beatSeed & 1023) + 1 : _beatSeed0) + which * 7.3f) * 2.6f - 1.3f, -1f, 1f); }
        float _beatSeed0;
        /// <summary>Breath: deeper when it rests after work.</summary>
        float Breath(float hard) => Mathf.Sin(Time.time * (1.5f + 0.9f * hard) + _beatSeed0) * (0.6f + 1.5f * hard);
        /// <summary>Up slowly, over quickly, as a pull or a push is.</summary>
        static float Ramp(float x, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>The hips, the back and the feet, after the animation and before the arms (from RidePose).</summary>
        void WorkPose()
        {
            float dt = Time.deltaTime; bool on = Time.frameCount - _stanceFrame <= 1 && CanWork && _climbW <= 0.01f;
            if (!on && _standW <= 0f) return;
            if (_standW <= 0f) { _sSide = _sFore = _sLow = _sBend = _sYaw = _sRoll = _sNod = default; for (int i = 0; i < 2; i++) { _stepAt[i] = _stepWas[i] = Vector2.zero; _stepU[i] = 1f; } }
            _standW = Mathf.MoveTowards(_standW, on ? 1f : 0f, dt * (on ? 3.6f : 2.8f)); if (_hips == null || _legs == null || Animator == null || !Animator.isHuman) return;
            var s = on ? _stance : default; float size = Size, w = Mathf.SmoothStep(0, 1, _standW), own = mine && hideHeadForOwner ? 0.4f : 1f;      // (in my own eyes the view goes with the head: less of it)
            _sSide.To(s.side * own, 1.5f, 0.85f, dt); _sFore.To(s.fore * own, 1.7f, 0.85f, dt); _sLow.To(s.low * own, 1.8f, 0.85f, dt); _sBend.To(s.bend * own, 2f, 0.85f, dt); _sYaw.To(s.yaw * own, 2f, 0.8f, dt); _sRoll.To(s.roll * own, 1.6f, 0.85f, dt); _sNod.To(s.nod, 1.4f, 1f, dt);
            var owner = transform.parent != null ? transform.parent : transform; Vector3 right = owner.right, up = owner.up, fwd = owner.forward;
            // walking, the feet go where walking puts them
            _feetW = Mathf.MoveTowards(_feetW, on && !seated && speed < 0.3f ? 1f : 0f, dt * 4f); float feet = Mathf.SmoothStep(0, 1, _feetW) * w;
            for (int i = 0; i < 2; i++)
            {
                // one at a time, lifted and set down; a foot that is nearly right stays where it is
                float sg = i == 0 ? -1f : 1f; var to = new Vector2(sg * s.wide * 0.5f, -sg * s.ahead * 0.5f);
                if (_stepU[i] >= 1f && _stepU[1 - i] >= 1f && _feetW > 0f && (to - _stepAt[i]).magnitude > (on ? 0.055f : 0.02f) && (i == 1 || (to - _stepAt[0]).magnitude >= (new Vector2(s.wide * 0.5f, -s.ahead * 0.5f) - _stepAt[1]).magnitude)) { _stepU[i] = 0f; _stepWas[i] = _stepAt[i]; }
                if (_stepU[i] < 1f) { _stepU[i] = Mathf.Min(1f, _stepU[i] + dt / 0.32f); _stepAt[i] = Vector2.Lerp(_stepWas[i], to, Mathf.SmoothStep(0, 1, _stepU[i])); }
                var l = _legs[i]; if (l.foot != null) { l.at = l.foot.position; l.rot = l.foot.rotation; }
            }
            var f = new Stoop { bend = _sBend.x * w, yaw = _sYaw.x * w, roll = _sRoll.x * w, crouch = Mathf.Max(-0.02f, _sLow.x) * size * w };
            Quaternion h0 = _hips.rotation, s0 = _spine != null ? _spine.rotation : default, c0 = _chest != null ? _chest.rotation : default, n0 = _neck != null ? _neck.rotation : default, f0 = _head != null ? _head.rotation : default;
            Trunk(f, owner, out var qh, out var qs, out var qc);
            if (!seated) _hips.position += Hips(f, owner) + (right * _sSide.x + fwd * _sFore.x) * (size * w);
            // (a step lifts the weight over the other foot)
            for (int i = 0; i < 2; i++) if (_stepU[i] < 1f && !seated) _hips.position += right * ((i == 0 ? 0.02f : -0.02f) * size * Mathf.Sin(Mathf.PI * _stepU[i]) * feet);
            _hips.rotation = qh * h0; if (_spine != null) _spine.rotation = qs * s0; if (_chest != null) _chest.rotation = qc * c0;
            var face = Quaternion.AngleAxis(_sYaw.x * 0.25f * w, up) * Quaternion.AngleAxis(_sNod.x * w + Mathf.Max(0f, f.bend) * 0.25f, right);
            if (_neck != null) _neck.rotation = Quaternion.Slerp(_neck.rotation, face * n0, 0.5f); if (_head != null) _head.rotation = face * f0;
            for (int i = 0; i < 2; i++)
            {
                var l = _legs[i]; if (!l.Whole) continue; float sg = i == 0 ? -1f : 1f; var to = l.at; var rot = l.rot;
                if (feet > 0.001f)
                {
                    var o = _stepAt[i]; to += (right * o.x + fwd * o.y) * (size * feet) + up * (Mathf.Sin(Mathf.PI * Mathf.Clamp01(_stepU[i])) * (_stepU[i] < 1f ? 0.05f : 0f) * size * feet);
                    // (the hind foot stands turned out, its heel a little up when it is far back)
                    float back = Mathf.Clamp01(-o.y / 0.3f); rot = Quaternion.AngleAxis((sg * 6f * Mathf.Clamp01(s.wide * 4f) + sg * 16f * back) * feet, up) * rot; float heel = Mathf.Clamp01((back - 0.55f) * 2.2f) * feet;
                    if (heel > 0.01f) { rot = Quaternion.AngleAxis(14f * heel, right) * rot; to += up * (0.026f * heel * size); }
                }
                var hinge = l.upper.rotation * l.hinge; var dir = (l.at - l.upper.position).normalized; var way = fwd + right * (sg * (0.12f + s.wide * 0.6f)); float bent = seated ? 0f : Mathf.Clamp01(Mathf.Abs(_sLow.x) * 8f + _stepAt[i].magnitude * 3f * feet) * w;      // (kneeling, or standing as they were, the knees are where they were)
                BendLimb(l.upper, l.lower, l.foot.position, to, Vector3.Slerp(Vector3.Cross(hinge, dir), way.normalized, bent), hinge, fwd); l.foot.rotation = rot; l.at = to;
            }
        }
    }
}
