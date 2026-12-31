using UnityEngine;

namespace Together.Moving
{
    /// <summary>
    /// A spring after something that is itself on the move. A plain spring trails behind whatever goes along steadily; this one
    /// is told how fast its aim goes and keeps level with it, and only what changes is softened.
    /// aim: where it is to be at the end of this frame. going: how fast the aim itself moves (a second).
    /// </summary>
    public static class Follow
    {
        public static float To(float x, float aim, float going, ref float v, float hz, float damp, float dt)
        {
            float r = v - going; x = Springs.To(x + going * dt, aim, ref r, hz, damp, dt); v = r + going; return x;
        }
        public static Vector3 To(Vector3 x, Vector3 aim, Vector3 going, ref Vector3 v, float hz, float damp, float dt)
        {
            var r = v - going; x = Springs.To(x + going * dt, aim, ref r, hz, damp, dt); v = r + going; return x;
        }
        public static float ToAngle(float x, float aim, float going, ref float v, float hz, float damp, float dt) => To(aim + Mathf.DeltaAngle(aim, x), aim, going, ref v, hz, damp, dt);
    }

    /// <summary>
    /// Something that goes from 0 to 1 and back (a wing unfolding, a stand swinging up, a door). It gathers speed, slows down
    /// before its end and stands there exactly at 0 or 1; turned round half way it slows, stops and goes back, with no jerk.
    /// </summary>
    public struct Ease01
    {
        public float x, v;
        /// <param name="time">How long the whole way takes, from standing to standing (seconds).</param>
        public float To(float aim, float time, float dt)
        {
            if (dt <= 0 || x == aim && v == 0) return x;
            float hard = 4f / Mathf.Max(1e-4f, time * time), far = Mathf.Abs(aim - x), q = hard * dt * 0.5f;      // (half the time gathering speed, half losing it)
            float want = Mathf.Sign(aim - x) * (Mathf.Sqrt(q * q + 2f * hard * far) - q);      // the most it can go and still stop there
            v = v * want > 0 && Mathf.Abs(v) > Mathf.Abs(want) ? want : Mathf.MoveTowards(v, want, hard * dt);
            float was = x; x += v * dt;
            if ((aim - was) * (aim - x) <= 0 || Mathf.Abs(aim - x) < 1e-4f && Mathf.Abs(v) < 0.05f) { x = aim; v = 0; }
            return x;
        }
        public void Set(float at) { x = at; v = 0; }
        public static implicit operator float(Ease01 e) => e.x;
    }
}
