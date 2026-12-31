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
        /// <summary>Did it come with a house (hers as it was built, or one of the big land's towns), so that nobody put it there?</summary>
        public bool CameWith => CameWithAHouse(key);
        public static bool CameWithAHouse(string key) => key != null && key.Length > 1 && key[1] == ':' && (key[0] == 'F' || key[0] == 'V');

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

        Bounds _kept; Vector3 _keptAt, _keptSize; Quaternion _keptTurn; int _keptFrame = -100000;
        /// <summary>Set to the frame's number to have every BoundsKept of that frame measured afresh (a frame on which
        /// something is decided: a click, a key, a button let go).</summary>
        public static int MeasureAfresh = -1;
        /// <summary>The same bounds as last measured: measured again once it has moved, turned or changed size, every
        /// second or two anyway (a door of it may have swung open), and on a frame marked with MeasureAfresh. For checks
        /// made every frame over everything in the world (the floor plan tools): measuring walks every part a thing is
        /// made of, and a thousand things measured several times a frame was most of a frame.</summary>
        public Bounds BoundsKept
        {
            get
            {
                var t = transform; int f = Time.frameCount; Vector3 p = t.position, s = t.lossyScale; Quaternion r = t.rotation;
                bool old = f - _keptFrame > 90 + (GetInstanceID() & 63) || (MeasureAfresh == f && _keptFrame != f);
                if (old || p.x != _keptAt.x || p.y != _keptAt.y || p.z != _keptAt.z || s.x != _keptSize.x || s.y != _keptSize.y || s.z != _keptSize.z
                    || r.x != _keptTurn.x || r.y != _keptTurn.y || r.z != _keptTurn.z || r.w != _keptTurn.w)
                { _kept = Bounds; _keptAt = p; _keptSize = s; _keptTurn = r; _keptFrame = f; }
                return _kept;
            }
        }
    }
}
