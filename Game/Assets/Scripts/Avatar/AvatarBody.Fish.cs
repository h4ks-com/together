using UnityEngine;

namespace Together.Avatars
{
    public partial class AvatarBody
    {
        byte _rodState; float _rodSince, _rodHit = -9f, _rodPull; 
        /// <summary>Fishing: what the body does behind the rod (the hands are on it already). state: Games.Fishing's (1 casting, 2 waiting, 3 a bite, 4 a fish on); strain: how hard it
        /// pulls (0..1); round: 1 while line is being reeled in.</summary>
        public void Angle(byte state, float strain, bool reels)
        {
            if (!CanWork) return; if (state != _rodState) { if (state == 4 && _rodState != 0) _rodHit = Time.time; _rodState = state; _rodSince = Time.time; } float t = Time.time - _rodSince, sway = Drift(0.12f, 9), dt = Time.deltaTime; var s = new Stance { wide = 0.13f, ahead = 0.16f };
            if (state == 1)
            {
                // back onto the hind foot, and all of it forward behind the rod; then it follows through and stands up
                float back = Ramp(t, 0f, 0.2f) * (1f - Ramp(t, 0.22f, 0.38f)), on = Ramp(t, 0.24f, 0.42f) * (1f - Ramp(t, 0.55f, 1.1f)); s.fore = -0.09f * back + 0.12f * on; s.yaw = 22f * back - 14f * on; s.bend = -8f * back + 14f * on; s.low = 0.05f * back + 0.03f * on; s.side = 0.03f * back; s.ahead = 0.26f;
            }
            else if (state == 2 || state == 3)
            {
                // it waits: from one leg to the other; at a bite it stands ready
                float ready = state == 3 ? Ramp(t, 0f, 0.2f) : 0f; s.side = 0.04f * sway * (1f - ready); s.roll = -2.5f * sway * (1f - ready); s.bend = 3f + Breath(0) * 0.5f + 9f * ready; s.low = 0.01f + 0.06f * ready; s.fore = 0.03f * ready; s.ahead = Mathf.Lerp(0.12f * Mathf.Sign(sway), 0.24f, ready);
            }
            else if (state == 4)
            {
                // struck: up and back at once. Then against the fish: down into the hips as it pulls, forward again while line comes in
                float hit = Ramp(Time.time - _rodHit, 0f, 0.13f) * (1f - Ramp(Time.time - _rodHit, 0.35f, 1f)); _rodPull = Mathf.Lerp(_rodPull, Mathf.Clamp01(strain), 1f - Mathf.Exp(-5f * dt)); float pump = reels ? 0.5f + 0.5f * Mathf.Sin(Time.time * 2.3f + 0.7f * Drift(0.3f, 10)) : 0f;
                s.fore = -0.1f * hit - 0.13f * _rodPull * (1f - 0.35f * pump); s.low = 0.03f + 0.12f * _rodPull; s.bend = -9f * hit - 11f * _rodPull * (1f - 0.7f * pump) + 6f * pump * (1f - _rodPull) + Breath(_rodPull) * 0.6f; s.yaw = 6f * sway + 8f * hit; s.wide = 0.2f + 0.06f * _rodPull; s.ahead = 0.3f + 0.06f * Mathf.Round(_rodPull * 1.4f);
            }
            Stand(s);
        }
    }
}
