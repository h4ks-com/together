using UnityEngine;

namespace Together.Avatars
{
    public partial class AvatarBody
    {
        float _digAt = -9f, _digFor = 1.35f; Vector3 _digSpot; Transform _digWith; bool _digRight;
        /// <summary>One spadeful there: the shovel goes up, in with the weight behind it, and the earth goes over the shoulder. with: the shovel, as it is held (its blade along its own z).</summary>
        public void Dig(Vector3 spot, Transform with, bool right)
        {
            float t = Time.time - _digAt; if (t > _digFor * 0.75f) { _digAt = Time.time - (t < _digFor + 0.3f ? 0.12f : 0f); _digFor = 1.25f + 0.25f * Chance(); } _digSpot = spot; _digWith = with; _digRight = right;
        }
        /// <summary>Each frame while a spadeful is under way (from WorkStep).</summary>
        void DigStep()
        {
            float t = (Time.time - _digAt) / _digFor; if (t >= 1f || t < 0f || _digWith == null || !CanWork) return; float size = Size; var q = Stands; Vector3 o = transform.position, spot = _digSpot; var d = Quaternion.Inverse(q) * (spot - o); d.x = Mathf.Clamp(d.x, -0.3f, 0.3f); d.z = Mathf.Clamp(d.z, 0.55f * size, 1.1f * size); spot = o + q * d;
            float lift = Ramp(t, 0f, 0.2f) * (1f - Ramp(t, 0.24f, 0.36f)), inIt = Ramp(t, 0.24f, 0.38f) * (1f - Ramp(t, 0.52f, 0.66f)), pry = Ramp(t, 0.42f, 0.56f) * (1f - Ramp(t, 0.6f, 0.7f)), toss = Ramp(t, 0.54f, 0.74f) * (1f - Ramp(t, 0.82f, 1f));
            // the blade: drawn back, straight in, the shaft down, and round to the side
            var foot = Vector3.Lerp(o + q * new Vector3(0.05f, 0.35f, 0.75f) * size, spot + Vector3.up * (0.4f * size), lift); foot = Vector3.Lerp(foot, spot - Vector3.up * (0.13f * size), inIt); foot = Vector3.Lerp(foot, o + q * new Vector3(-0.62f, 0.72f, 0.55f) * size, toss);
            var shaft = Vector3.Slerp(q * new Vector3(0.1f, 0.62f, -0.78f), q * new Vector3(0.05f, 0.95f, -0.32f), Mathf.Max(lift, inIt) * (1f - 0.6f * pry)); shaft = Vector3.Slerp(shaft, q * new Vector3(0.72f, 0.5f, -0.35f), toss).normalized;
            var low = foot + shaft * (0.52f * size); var high = foot + shaft * (0.98f * size);      // (the hand that holds it stays by the blade, the other at its end)
            // how it is turned in the palm, from the way it is carried
            var carry = Quaternion.Inverse(HeldTurn(_digRight)) * _digWith.rotation; var blade = Quaternion.LookRotation(-shaft, Vector3.Slerp(q * Vector3.forward, Vector3.up, 0.5f));
            Send(_digRight, low, 0.95f, along: shaft, turn: blade * Quaternion.Inverse(carry), bend: false); Send(!_digRight, high, 0.95f, along: shaft, bend: false);
            Stand(new Stance { low = 0.04f + 0.03f * lift + 0.15f * inIt - 0.03f * toss, bend = 13f - 6f * lift + 27f * inIt - 9f * toss, fore = -0.03f * lift + 0.07f * inIt - 0.02f * toss, yaw = 9f * lift - 30f * toss, side = -0.05f * toss + 0.02f * inIt, roll = -5f * toss, wide = 0.2f, ahead = _digRight ? 0.3f : -0.3f, nod = 8f * inIt });
        }
    }
}
