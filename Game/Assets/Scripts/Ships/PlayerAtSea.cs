using Together.Fly;
using Together.Ships;
using UnityEngine;

namespace Together.Player
{
    /// <summary>Over the side of a sinking ship, and across a plank from one ship to another.</summary>
    public partial class FirstPersonController
    {
        /// <summary>Out of what carries me and into the water here, whatever it is doing.</summary>
        public void Overboard(Vector3 to)
        {
            if (Aboard == null) return; Debug.Log($"[Craft] over the side of {Aboard.key} at {to}"); LeaveSpot(); Aboard = null; AboardSpeed = 0; _abEase = Vector3.zero; transform.position = to; _cc.enabled = true; _velocity = Vector3.zero; _fall = 0; _lastSafe = to;
        }
        /// <summary>For the tests: to a spot of what I am in.</summary>
        public void PlaceAboard(Vector3 local) { if (Aboard == null) return; LeaveSpot(); AboardAt = local; _abEase = Vector3.zero; _velocity = Vector3.zero; }
        /// <summary>From the ship I am in over to another, at a spot of hers.</summary>
        public void StepOver(Craft c, Vector3 local)
        {
            if (c == null || Aboard == null || c == Aboard) return; var was = Aboard.ToWorld(AboardAt) + _abEase; LeaveSpot(); Aboard = c; AboardSpot = -1; AboardAt = c.Walkable(local, true); _abYaw = c.TurnAt(AboardAt); _velocity = Vector3.zero; _fall = 0; _abEase = was - c.ToWorld(AboardAt); Debug.Log($"[Craft] stepped across to {c.key}");
        }
    }
}
