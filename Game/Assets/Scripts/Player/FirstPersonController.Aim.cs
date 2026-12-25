using UnityEngine;

namespace Together.Player
{
    /// <summary>Aiming a paint gun: the view comes to my own eyes while I aim (and goes back behind my head after),
    /// the mouse turns me more slowly the further in a scope looks, and a shot kicks the view up a little.</summary>
    public partial class FirstPersonController
    {
        /// <summary>How much of the mouse's turning reaches the view (1 usually; a scope at eight times gives an eighth).</summary>
        public static float LookScale = 1f;
        bool _aimWasBehind;

        /// <summary>While aiming the camera is at my eyes; it goes back to where it was when I stop. Nothing is saved.</summary>
        public void AimView(bool on)
        {
            if (on && ThirdPerson) { _aimWasBehind = true; ThirdPerson = false; }
            else if (!on && _aimWasBehind) { _aimWasBehind = false; ThirdPerson = true; }
        }

        bool _behindWasEyes;
        /// <summary>Looking like a thing, the camera is behind me so I can see what I am; it goes back to my eyes after. Nothing is saved.</summary>
        public void BehindView(bool on)
        {
            if (on && !ThirdPerson) { _behindWasEyes = true; ThirdPerson = true; }
            else if (!on && _behindWasEyes) { _behindWasEyes = false; ThirdPerson = false; }
        }

        /// <summary>Turns the view by this much (degrees: to the right, and upward): a gun's kick, a scope's sway.</summary>
        public void Nudge(float right, float up)
        {
            _yaw += right;
            _pitch = Mathf.Clamp(_pitch - up, -85f, 85f);
        }

        /// <summary>Turns me to face this way at once (arriving somewhere in a paint fight).</summary>
        /// <summary>How fast I am going over the ground (metres a second).</summary>
        public float GroundSpeed => new Vector3(_velocity.x, 0f, _velocity.z).magnitude;

        public void Face(float yaw) { _yaw = _bodyYaw = yaw; _pitch = 0f; _lookBack = false; }
    }
}
