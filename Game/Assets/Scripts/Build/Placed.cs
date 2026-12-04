using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Something build mode can pick up, move, turn, copy or remove: a piece of the house's own furniture (key "F:...",
    /// one Blender furniture group, like the sofa with its cushions) or something placed from the catalogue
    /// (key "P:...", with its catalogue id).
    /// </summary>
    public class Placed : MonoBehaviour
    {
        public static readonly Dictionary<string, Placed> All = new Dictionary<string, Placed>();

        public string key;
        public string catalogueId;
        public string label;

        [System.NonSerialized] public Vector3 homePosition;
        [System.NonSerialized] public Quaternion homeRotation;
        bool _lit;

        public bool IsHouseFurniture => key != null && key.StartsWith("F:");

        void Awake()
        {
            homePosition = transform.position;
            homeRotation = transform.rotation;
            if (!string.IsNullOrEmpty(key)) All[key] = this;
        }

        void OnDestroy()
        {
            if (key != null && All.TryGetValue(key, out var p) && p == this) All.Remove(key);
        }

        public void Register(string k)
        {
            key = k;
            All[k] = this;
        }

        /// <summary>The house's furniture had its light baked where it stood. Once it moves, light it live from the
        /// light probes around it instead, so it doesn't carry its old light (or shadow) with it.</summary>
        public void LightWhereItIs()
        {
            // For now it keeps the light baked where it stood: the house's baked furniture can't switch to live light
            // while the game runs (it went black). Live light for moved furniture comes with the lighting step.
            _lit = true;
        }

        /// <summary>World-space bounds of everything it is made of.</summary>
        public Bounds Bounds
        {
            get
            {
                var rs = GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return new Bounds(transform.position, Vector3.one * 0.2f);
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
        }
    }
}
