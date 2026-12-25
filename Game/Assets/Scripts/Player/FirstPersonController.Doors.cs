using System.Collections.Generic;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>Doors give way to a body that pushes on them: walking, running, floating, pedalling or bouncing into the
    /// leaf of an unlocked door opens it away from me, from any angle, whether or not it saw me coming.</summary>
    public partial class FirstPersonController
    {
        static readonly Dictionary<Collider, Door> _doorOf = new Dictionary<Collider, Door>();

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var c = hit.collider; if (c == null) return;
            if (!_doorOf.TryGetValue(c, out var door))
            {
                if (_doorOf.Count > 400) _doorOf.Clear();      // (things come and go as the house is built on)
                _doorOf[c] = door = c.GetComponentInParent<Door>();
            }
            if (door == null) return;
            var net = Together.Net.NetGame.Instance;
            if (net != null) net.PushDoor(door, transform.position, hit.moveDirection);
        }
    }
}
