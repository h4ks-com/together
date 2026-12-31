using UnityEngine;

namespace Together.Moving
{
    /// <summary>
    /// Somebody else's ride, animal or boat, out of the few places a second that are heard of it. News comes a little early or
    /// late, and taken at its word that is a surge at every message; so the places are laid on an even clock first. Then
    /// either Ahead (where it is by now, for what is steered) or Behind (gliding, a moment late, from one place it really was
    /// to the next, for what must never be shown where it was not).
    /// </summary>
    public sealed class NetGlide
    {
        const int Kept = 7;
        readonly Vector3[] _at = new Vector3[Kept]; readonly float[] _yaw = new float[Kept], _t = new float[Kept];
        int _n; float _heard, _gap; bool _placed;
        Vector3 _fade, _shown; float _fadeT = 1f, _fadeFor = 1f, _fadeYaw; bool _was;      // (heard of again some steps from where it is shown: it goes over there, it doesn't jump)
        Vector3 _x, _v; float _y, _yv, _behind;

        /// <summary>Seconds from one piece of news to the next, as they have been coming.</summary>
        public float Gap => _gap;
        public int Heard => _n;
        /// <summary>How fast it goes and turns, by the last few places.</summary>
        public Vector3 Goes { get; private set; }
        public float Turns { get; private set; }
        /// <summary>How fast what is shown goes.</summary>
        public Vector3 Velocity => _v;

        /// <param name="usual">How often news of it is to be expected (seconds), until it has been seen.</param>
        public NetGlide(float usual = 0.05f) { _gap = usual; }

        public void Forget() { _was = false; _fadeT = 1f; _n = 0; _placed = false; Goes = Vector3.zero; Turns = 0; }
        /// <summary>What is shown stands here now (it goes on from here).</summary>
        public void Place(Vector3 at, float yaw) { _x = at; _y = yaw; _v = Goes; _yv = 0; _placed = true; }

        /// <summary>News: it is here, facing so. far: further than this from one to the next and it was put there, it didn't go.</summary>
        public void Hear(Vector3 at, float yaw, float now, float far = 8f)
        {
            float since = now - _heard; _heard = now;
            float off = _n > 0 ? (at - _at[_n - 1]).sqrMagnitude : 0;
            if (_n > 0 && since > 1.5f && off < 0.36f) { _at[0] = _at[_n - 1]; _yaw[0] = _yaw[_n - 1]; _t[0] = now - Mathf.Max(_gap * 1.3f + 0.02f, 0.15f); _n = 1; since = _gap; }      // (it stood, and nothing was said of it: it sets off from there)
            else if (_n > 0 && (since > 1.5f || off > far * far))
            {
                bool near = _was && since > 1.5f && off < Steps * Steps; var from = _shown; Forget();
                if (near) { _fade = from - at; _fadeT = 0; _fadeFor = Mathf.Clamp(_fade.magnitude / 1.9f, 0.6f, 2.2f); _fadeYaw = Mathf.Atan2(-_fade.x, -_fade.z) * Mathf.Rad2Deg; }
            }
            float t = now;
            if (_n > 0)
            {
                since = Mathf.Max(since, 1e-3f); bool late = since > _gap * 2.2f;
                _gap = Mathf.Lerp(_gap, since, late ? 0.3f : 0.12f);
                if (!late) t = Mathf.Clamp(Mathf.Lerp(_t[_n - 1] + _gap, now, 0.6f), now - _gap * 0.9f, now + _gap * 0.5f);
                t = Mathf.Max(t, _t[_n - 1] + _gap * 0.35f); yaw = _yaw[_n - 1] + Mathf.DeltaAngle(_yaw[_n - 1], yaw);
            }
            if (_n == Kept) { for (int i = 1; i < Kept; i++) { _at[i - 1] = _at[i]; _yaw[i - 1] = _yaw[i]; _t[i - 1] = _t[i]; } _n--; }
            _at[_n] = at; _yaw[_n] = yaw; _t[_n] = t; _n++;
            if (_n < 2) return;
            int a = _n - 1, b = a - 1, c = Mathf.Max(0, a - 5);
            Vector3 one = (_at[a] - _at[b]) / (_t[a] - _t[b]), few = (_at[a] - _at[c]) / (_t[a] - _t[c]);
            float one1 = (_yaw[a] - _yaw[b]) / (_t[a] - _t[b]), few1 = (_yaw[a] - _yaw[c]) / (_t[a] - _t[c]);
            bool stopped = one.sqrMagnitude < few.sqrMagnitude * 0.05f;
            Goes = stopped ? one : Vector3.Lerp(few, one, 0.1f); Turns = Mathf.Clamp(Mathf.Lerp(few1, one1, 0.1f), -540f, 540f);
        }

        /// <summary>Where it is by now. (Never guessed further ahead than the next news is due: silent, it comes to rest.)</summary>
        public Vector3 Ahead(float now, float dt, out float yaw, float hz = 1.7f)
        {
            if (_n == 0) { yaw = _y; return _x; }
            float age = now - _t[_n - 1], most = Mathf.Min(_gap * 1.6f + 0.02f, 0.25f), on = Mathf.Clamp(age, 0, most); bool guess = age < most;
            Vector3 aim = _at[_n - 1] + Goes * on; float aimY = _yaw[_n - 1] + Turns * on;
            if (!_placed || (aim - _x).sqrMagnitude > 64f) { _x = aim; _v = Goes; _y = aimY; _yv = Turns; _placed = true; }
            _x = Follow.To(_x, aim, guess ? Goes : Vector3.zero, ref _v, hz, 1f, dt);
            _y = Follow.ToAngle(_y, aimY, guess ? Turns : 0, ref _yv, hz * 1.15f, 1f, dt);
            yaw = _y; return _x;
        }

        /// <summary>No further than this from where it was last seen, one that is heard of again after a silence walks over.</summary>
        const float Steps = 4.2f;
        /// <summary>Where it was a moment ago. False until two places are known.</summary>
        public bool Behind(float now, float dt, out Vector3 at, out float yaw)
        {
            bool two = Past(now, dt, out at, out yaw); if (_n == 0) return two;
            if (_fadeT < 1f)
            {
                _fadeT = Mathf.Min(1f, _fadeT + dt / _fadeFor); float t = _fadeT; at += _fade * (1f - t * t * (3f - 2f * t));
                yaw = Mathf.LerpAngle(yaw, _fadeYaw, Mathf.Clamp01(Mathf.Min(t, 1f - t) * 5f) * Mathf.Clamp01(_fade.magnitude - 0.3f));      // (facing the way it goes)
            }
            _shown = at; _was = true; return two;
        }
        bool Past(float now, float dt, out Vector3 at, out float yaw)
        {
            float want = _gap * 1.3f + 0.02f; _behind = _behind <= 0 ? want : Mathf.MoveTowards(_behind, want, 0.2f * dt);
            if (_n == 0) { at = _x; yaw = _y; return false; }
            at = _at[_n - 1]; yaw = _yaw[_n - 1]; _v = Vector3.zero; if (_n < 2) return false;
            float t = now - _behind; if (t <= _t[0]) { at = _at[0]; yaw = _yaw[0]; return true; }
            for (int i = _n - 1; i > 0; i--)
            {
                if (t < _t[i - 1]) continue;
                float d = _t[i] - _t[i - 1], u = Mathf.Clamp01((t - _t[i - 1]) / d);
                // through each place at the mean of the speeds before and after it, so there is no corner in its way there; where it stood still, it stands
                Vector3 go = (_at[i] - _at[i - 1]) / d, m0 = i > 1 ? Mean((_at[i - 1] - _at[i - 2]) / (_t[i - 1] - _t[i - 2]), go) : go, m1 = i < _n - 1 ? Mean(go, (_at[i + 1] - _at[i]) / (_t[i + 1] - _t[i])) : go;
                float u2 = u * u, u3 = u2 * u;
                at = _at[i - 1] * (2 * u3 - 3 * u2 + 1) + m0 * (d * (u3 - 2 * u2 + u)) + _at[i] * (3 * u2 - 2 * u3) + m1 * (d * (u3 - u2));
                _v = u >= 1f ? Vector3.zero : go; yaw = Mathf.Lerp(_yaw[i - 1], _yaw[i], u); return true;
            }
            return true;
        }
        /// <summary>The speed through a place: none where it turned back on itself or stood, and never so much that it would pass by.</summary>
        static Vector3 Mean(Vector3 a, Vector3 b)
        {
            float ab = Vector3.Dot(a, b); if (ab <= 0) return Vector3.zero;
            float x = a.magnitude, y = b.magnitude, less = Mathf.Min(x, y); return Vector3.ClampMagnitude((a + b) * 0.5f, less * 2f);
        }
    }
}
