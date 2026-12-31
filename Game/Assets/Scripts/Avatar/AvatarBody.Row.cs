using UnityEngine;

namespace Together.Avatars
{
    public partial class AvatarBody
    {
        /// <summary>At the oars, facing the way the boat goes: both hands on their handles, wherever the oars have them, and the back goes after them. reach: how far out before the body the
        /// handles are now, from 0 (nearest) to 1; pull: how hard they are worked.</summary>
        public void Oars(Vector3 left, Vector3 right, float reach, float pull)
        {
            if (HandsBusy) return; var across = (left - right).normalized; Send(true, right, 0.95f, along: across, bend: false); Send(false, left, 0.95f, along: -across, bend: false);
            Stand(new Stance { bend = Mathf.Lerp(3f, Mathf.Lerp(-7f, 25f, reach), Mathf.Clamp01(pull * 1.4f)) + Breath(pull) * 0.5f, nod = -6f * reach * pull, yaw = 2.5f * Drift(0.2f, 7), roll = 1.5f * Drift(0.17f, 8) });
        }
        /// <summary>Seated at a small wheel: both hands on it, a shoulder into the turn.</summary>
        public void Helm(Vector3 left, Vector3 right, Vector3 axis, float turn)
        {
            if (HandsBusy) return; Send(true, right, 0.9f, along: Vector3.Cross(axis, right - left).normalized, bend: false); Send(false, left, 0.9f, along: Vector3.Cross(axis, right - left).normalized, bend: false);
            Stand(new Stance { bend = 7f + Breath(0) * 0.4f, roll = 6f * turn, yaw = 4f * turn });
        }
    }
}
