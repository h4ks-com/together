using UnityEngine;

namespace Together.Moving
{
    /// <summary>
    /// What everything that leans, sways, bobs and settles is moved by: a weight on a spring. It keeps its speed from one
    /// frame to the next, so nothing starts or stops with a jerk. Worked out exactly for the time that has gone by, not in
    /// little steps, so it comes out the same at 20 frames a second as at 200, and can never blow up.
    ///
    /// hz:     how quick it is (full swings in a second if nothing held it back). 1 a big boat, 3 a body, 8 a hand.
    /// damp:   1 comes to rest without passing by; 0.7 passes by once, a little, and settles; under 0.45 is a wobble: don't.
    /// </summary>
    public static class Springs
    {
        const float Turn = Mathf.PI * 2f;

        /// <summary>The four numbers by which where-it-is (away from its aim) and how-fast go over into those after dt.</summary>
        public static void Over(float hz, float damp, float dt, out float xx, out float xv, out float vx, out float vv)
        {
            float w = Mathf.Max(1e-4f, hz) * Turn; damp = Mathf.Max(0, damp);
            if (dt <= 0) { xx = vv = 1; xv = vx = 0; return; }
            if (damp < 0.9999f)
            {
                float d = w * Mathf.Sqrt(1 - damp * damp), a = damp * w, e = Mathf.Exp(-a * dt), c = Mathf.Cos(d * dt), s = Mathf.Sin(d * dt);
                xx = e * (c + a / d * s); xv = e * s / d; vx = -e * s * w * w / d; vv = e * (c - a / d * s);
            }
            else if (damp <= 1.0001f) { float e = Mathf.Exp(-w * dt); xx = e * (1 + w * dt); xv = e * dt; vx = -e * w * w * dt; vv = e * (1 - w * dt); }
            else
            {
                float r = w * Mathf.Sqrt(damp * damp - 1), a = -damp * w + r, b = -damp * w - r, ea = Mathf.Exp(a * dt), eb = Mathf.Exp(b * dt), k = 1 / (a - b);
                xx = (a * eb - b * ea) * k; xv = (ea - eb) * k; vx = a * b * (eb - ea) * k; vv = (a * ea - b * eb) * k;
            }
        }

        public static float To(float x, float aim, ref float v, float hz, float damp, float dt) { Over(hz, damp, dt, out float xx, out float xv, out float vx, out float vv); float d = x - aim, n = d * xx + v * xv; v = d * vx + v * vv; return aim + n; }
        public static Vector3 To(Vector3 x, Vector3 aim, ref Vector3 v, float hz, float damp, float dt) { Over(hz, damp, dt, out float xx, out float xv, out float vx, out float vv); Vector3 d = x - aim, n = d * xx + v * xv; v = d * vx + v * vv; return aim + n; }
        /// <summary>A direction in degrees: round the short way.</summary>
        public static float ToAngle(float x, float aim, ref float v, float hz, float damp, float dt) => To(aim + Mathf.DeltaAngle(aim, x), aim, ref v, hz, damp, dt);
        /// <summary>A turn (v: how fast it is turning, about which axis, in degrees a second, in the same space as the turns).</summary>
        public static Quaternion To(Quaternion q, Quaternion aim, ref Vector3 v, float hz, float damp, float dt) => Turned(To(Axis(q * Quaternion.Inverse(aim)), Vector3.zero, ref v, hz, damp, dt)) * aim;

        /// <summary>A turn as an axis as long as its degrees, the short way round.</summary>
        public static Vector3 Axis(Quaternion q) { if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); var a = new Vector3(q.x, q.y, q.z); float s = a.magnitude; return s < 1e-6f ? a * (2 * Mathf.Rad2Deg) : a / s * (2 * Mathf.Atan2(s, q.w) * Mathf.Rad2Deg); }
        public static Quaternion Turned(Vector3 axis) { float d = axis.magnitude; return d < 1e-5f ? Quaternion.identity : Quaternion.AngleAxis(d, axis / d); }

        /// <summary>A bound that is come up against softly: half way there it is itself, and it never quite reaches the most.</summary>
        public static float Soft(float x, float most) { if (most <= 0) return 0; float a = Mathf.Abs(x), h = most * 0.5f; return a <= h ? x : Mathf.Sign(x) * (h + h * (1 - Mathf.Exp(-(a - h) / h))); }
    }

    /// <summary>One number on a spring.</summary>
    public struct Spring
    {
        public float x, v;
        public Spring(float at) { x = at; v = 0; }
        public float To(float aim, float hz, float damp, float dt) => x = Springs.To(x, aim, ref v, hz, damp, dt);
        public float ToAngle(float aim, float hz, float damp, float dt) => x = Springs.ToAngle(x, aim, ref v, hz, damp, dt);
        /// <summary>A knock: that much speed at once.</summary>
        public void Push(float dv) => v += dv;
        public void Set(float at) { x = at; v = 0; }
        public static implicit operator float(Spring s) => s.x;
    }

    /// <summary>A place, or any three numbers, on a spring.</summary>
    public struct Spring3
    {
        public Vector3 x, v;
        public Spring3(Vector3 at) { x = at; v = Vector3.zero; }
        public Vector3 To(Vector3 aim, float hz, float damp, float dt) => x = Springs.To(x, aim, ref v, hz, damp, dt);
        public void Push(Vector3 dv) => v += dv;
        public void Set(Vector3 at) { x = at; v = Vector3.zero; }
        public static implicit operator Vector3(Spring3 s) => s.x;
    }

    /// <summary>A turn on a spring. (Set it before its first use: a turn of all noughts is none.)</summary>
    public struct SpringTurn
    {
        public Quaternion x; public Vector3 v;
        public SpringTurn(Quaternion at) { x = at; v = Vector3.zero; }
        public Quaternion To(Quaternion aim, float hz, float damp, float dt) { if (x.x == 0 && x.y == 0 && x.z == 0 && x.w == 0) x = aim; return x = Springs.To(x, aim, ref v, hz, damp, dt); }
        public void Push(Vector3 dv) => v += dv;
        public void Set(Quaternion at) { x = at; v = Vector3.zero; }
        public static implicit operator Quaternion(SpringTurn s) => s.x;
    }

    /// <summary>
    /// What somebody aboard would feel: how hard the thing is being sped up, slowed and swung round, out of nothing but where
    /// it is (so it works alike for what is steered here and for what a friend steers). Being put somewhere else is not felt.
    /// </summary>
    public struct Felt
    {
        Vector3 _at, _vel; Spring3 _acc; int _seen;
        /// <summary>Speed (m/s) and what is felt of its change (m/s²), both in the world.</summary>
        public Vector3 Velocity => _vel; public Vector3 Acc => _acc.x;
        /// <param name="most">More than this (m/s²) is a jolt, and felt as so much and no more.</param>
        public Vector3 Step(Vector3 at, float dt, float most = 25f, float hz = 3f)
        {
            if (dt <= 1e-5f) return _acc.x; if (_seen == 0) { _at = at; _seen = 1; return _acc.x; }
            var vel = (at - _at) / dt; float far = (at - _at).magnitude; _at = at;
            if (far > 3f && (vel - _vel).magnitude > 60f) { _vel = Vector3.zero; _acc.Set(Vector3.zero); _seen = 1; return _acc.x; }      // (put somewhere else)
            if (_seen == 1) { _vel = vel; _seen = 2; return _acc.x; }
            var was = _vel; _vel = Vector3.Lerp(_vel, vel, 1 - Mathf.Exp(-12f * dt)); return _acc.To(Vector3.ClampMagnitude((_vel - was) / dt, most), hz, 1f, dt);
        }
        public void Forget() { _seen = 0; _vel = Vector3.zero; _acc.Set(Vector3.zero); }
    }
}
