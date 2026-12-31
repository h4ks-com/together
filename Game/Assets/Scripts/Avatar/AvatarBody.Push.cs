using UnityEngine;

namespace Together.Avatars
{
    public partial class AvatarBody
    {
        float _pushV, _pushAcc, _pushEff;
        /// <summary>Behind something on wheels: both hands on its bar, leaning into it as it is got going and up a slope, sitting back against it as it is stopped. weight: 0 empty .. 1 full.</summary>
        public void Push(Vector3 left, Vector3 right, float weight)
        {
            if (!CanWork) return; float dt = Mathf.Max(1e-3f, Time.deltaTime), v = speed; _pushAcc = Mathf.Lerp(_pushAcc, Mathf.Clamp((v - _pushV) / dt, -6f, 6f), 1f - Mathf.Exp(-5f * dt)); _pushV = v; float go = Mathf.Clamp01(v / 2.4f), heave = Mathf.Clamp(_pushAcc / 4f, -1f, 1f) * (0.6f + 0.6f * weight); var across = (left - right).normalized;
            Send(true, right, 0.85f, along: across, bend: false); Send(false, left, 0.85f, along: -across, bend: false);
            Stand(new Stance { bend = 4f + 7f * go * (0.7f + weight) + 11f * Mathf.Max(0, heave) - 6f * Mathf.Max(0, -heave) + Breath(0) * 0.4f, fore = 0.02f - 0.05f * heave * 0.4f, low = 0.01f + 0.03f * Mathf.Abs(heave) + 0.015f * weight * go, side = 0.02f * Drift(0.15f, 11) * (1f - go), wide = 0.08f, ahead = 0.1f });
        }
    }
}
