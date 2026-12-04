using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// One jacket on the hall rail. It is a real item with one copy: whoever takes it is wearing it, and nobody else can
    /// until they hang it back up. While worn, the hung mesh is hidden and the fitted mesh follows the wearer's body.
    /// </summary>
    public class Jacket : MonoBehaviour
    {
        public string id;
        [Tooltip("The fitted, skinned version of this jacket (Jacket_X_Worn).")]
        public GameObject wornPrefab;

        /// <summary>Who is wearing it: a player id (0-3), GirlId for her, or -1 when it is on the rail.</summary>
        public int Wearer { get; private set; } = -1;
        public const int GirlId = 100;

        GameObject _worn;

        public bool OnRail => Wearer < 0;

        /// <summary>Put it on `wearerId`, whose humanoid body is `body` (may be null if they have no avatar yet).</summary>
        public bool PutOn(int wearerId, Animator body)
        {
            if (!OnRail) return false;
            Wearer = wearerId;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            if (wornPrefab != null && body != null)
            {
                _worn = Instantiate(wornPrefab);
                _worn.name = id + " (worn)";
                var fit = _worn.AddComponent<WornGarment>();
                fit.Fit(body);
            }
            return true;
        }

        /// <summary>Hang it back on its peg.</summary>
        public void HangUp()
        {
            if (OnRail) return;
            Wearer = -1;
            if (_worn != null) Destroy(_worn);
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = true;
        }
    }
}
