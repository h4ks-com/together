using Together.Build;
using Together.Moving;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// The view leans with me: a little of a bicycle's lean, of a plane's bank, about my line of sight, so where I aim and
    /// where I steer are left alone. And it gives once, a few centimeters, when I come down hard. Slower than the thing itself
    /// and never past the middle and back: it is felt, not seen to swing. (Settings: CAMERA LEAN, Gentle or Off.)
    /// Level always: at a ship's wheel and aboard boats, on my feet, building, aiming, with the drone, in the cinematic camera.
    /// </summary>
    public partial class FirstPersonController
    {
        Spring _viewLean, _viewDip; float _viewFell; Vector3 _viewAt; int _viewSeen;
        /// <summary>For checking: how far the view is leaning (degrees, + to the right) and how far it has given (meters).</summary>
        public float ViewLean => _viewLean.x;
        public float ViewDip => _viewDip.x;

        void LeanView()
        {
            float dt = Time.deltaTime; if (dt <= 0 || head == null) return;
            bool may = !aiDriven && !Cine && Aboard == null && UI.Settings.CameraLean && !BuildMode.Active && !Together.Fly.Drone.Steering && !HandsHeld && Together.Games.Holder.Current == null;
            float want = !may ? 0 : OnRide ? Springs.Soft(Riding.LeanNow * 0.24f, 4.5f) : Winging && Worn != null ? Springs.Soft(Worn.Bank * (Worn.kind.plane ? 0.13f : 0.2f), 6f) : Soaring && Feet != null ? Springs.Soft(Feet.Bank * 0.13f, 5f) : 0;
            _viewLean.To(want, 1.2f, 1f, dt);

            // coming down on wheels, in a seat, on a pogo stick: by how suddenly the fall ended
            bool next = _viewSeen == Time.frameCount - 1; _viewSeen = Time.frameCount; var at = transform.position; float fell = next ? Mathf.Clamp((at.y - _viewAt.y) / dt, -20f, 20f) : 0; _viewAt = at;
            bool give = may && ThirdPerson && (OnRide || Winging);
            if (give && _viewFell < -1.8f && fell > _viewFell * 0.4f) { _viewDip.Push(-Mathf.Min(1.1f, -_viewFell * 0.14f)); _viewFell = 0; } else _viewFell = Mathf.Min(0, Mathf.Lerp(_viewFell, fell, 1f - Mathf.Exp(-20f * dt)));
            _viewDip.To(0, 1.9f, 0.9f, dt);
            if (Cine) return;

            if (Mathf.Abs(_viewLean.x) > 0.005f) head.rotation *= Quaternion.Euler(0, 0, -_viewLean.x);
            if (ThirdPerson && Mathf.Abs(_viewDip.x) > 0.0002f) head.position += Vector3.up * (Mathf.Clamp(_viewDip.x, -0.045f, 0.03f) * Size);
        }
    }
}
