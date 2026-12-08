using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// A door that opens. Room doors swing on their hinge, away from whoever opens them; the balcony door slides along
    /// its track. A locked door stays shut. In a room, the host's game decides and everyone sees the same thing
    /// (see NetGame.Doors).
    /// </summary>
    public class Door : MonoBehaviour
    {
        public enum Kind { Swing, Slide }

        public Kind kind = Kind.Swing;
        public bool locked;
        [Tooltip("Swing: where the hinge is (world), with the door shut.")]
        public Vector3 hinge;
        [Tooltip("Swing: how far it opens, in degrees.")]
        public float openAngle = 96f;
        [Tooltip("Slide: how far and which way it travels (world).")]
        public Vector3 slide;
        [Tooltip("Pressing E on this leaf works another one instead (the fixed half of a sliding pair).")]
        public Door worksAnother;
        [Tooltip("Seconds to open or close.")]
        public float time = 0.55f;
        [Tooltip("A secret door: pressing Use on it does nothing; only its hidden spot works it.")]
        public bool secret;
        [Tooltip("Swing: it only opens one way, towards this point (a bookcase swings out into its room).")]
        public bool oneWay;
        public Vector3 opensToward;

        /// <summary>0 = shut. +1 or -1 = open (a swinging door can open either way).</summary>
        public int State { get; private set; }
        public int Id { get; private set; }

        /// <summary>Every door in the flat, in the same order on every player's game.</summary>
        public static readonly List<Door> All = new List<Door>();

        Vector3 _shutPos;
        Quaternion _shutRot;
        float _at;          // -1..1, where the leaf is right now
        bool _ready;

        void Awake()
        {
            _shutPos = transform.position;
            _shutRot = transform.rotation;
            _ready = true;
            All.Add(this);
            All.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < All.Count; i++) All[i].Id = i;
        }

        void OnDestroy()
        {
            All.Remove(this);
            for (int i = 0; i < All.Count; i++) All[i].Id = i;
        }

        Vector3 Middle()
        {
            var r = GetComponent<Renderer>();
            if (r != null) return r.bounds.center;
            var c = GetComponent<Collider>();
            return c != null ? c.bounds.center : transform.position;
        }

        /// <summary>The leaf that really moves when this one is used.</summary>
        public Door Target => worksAnother != null ? worksAnother : this;

        /// <summary>What pressing E from this spot should do: shut it if open, else open it away from the person.</summary>
        public int StateWanted(Vector3 from)
        {
            if (State != 0) return 0;
            if (kind == Kind.Slide) return 1;
            var b = Middle();
            Vector3 along = b - hinge; along.y = 0;
            if (oneWay)
            {
                Vector3 plus = hinge + Quaternion.AngleAxis(90, Vector3.up) * along, minus = hinge + Quaternion.AngleAxis(-90, Vector3.up) * along, to = opensToward;
                plus.y = minus.y = to.y = 0;
                return (plus - to).sqrMagnitude <= (minus - to).sqrMagnitude ? 1 : -1;
            }
            Vector3 push = b - from; push.y = 0;
            return Vector3.Cross(along, push).y >= 0 ? 1 : -1;
        }

        public void Set(int state)
        {
            State = locked ? 0 : Mathf.Clamp(state, -1, 1);
            enabled = true;
        }

        /// <summary>Locking a door shuts it.</summary>
        public void SetLocked(bool value)
        {
            locked = value;
            if (locked) State = 0;
            enabled = true;
        }

        void Update()
        {
            if (!_ready) return;
            float before = _at;
            _at = Mathf.MoveTowards(_at, State, Time.deltaTime / Mathf.Max(0.05f, time));
            if (Mathf.Approximately(before, _at) && Mathf.Approximately(_at, State)) { enabled = false; }
            float s = Mathf.Sign(_at) * Mathf.SmoothStep(0f, 1f, Mathf.Abs(_at));      // ease in and out
            if (kind == Kind.Slide)
            {
                transform.position = _shutPos + slide * Mathf.Abs(s);
            }
            else
            {
                var turn = Quaternion.AngleAxis(openAngle * s, Vector3.up);
                transform.SetPositionAndRotation(hinge + turn * (_shutPos - hinge), turn * _shutRot);
            }
        }
    }
}
