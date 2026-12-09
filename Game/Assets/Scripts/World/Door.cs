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

        /// <summary>Held open on purpose (Use on it): it stays open until Use again. An open door that isn't propped was
        /// opened by someone walking through, and shuts by itself once nobody is at it.</summary>
        public bool Propped { get; private set; }
        /// <summary>The middle of the doorway (where the shut leaf's middle is), and how wide the leaf is.</summary>
        public Vector3 Doorway { get; private set; }
        public float Width { get; private set; }
        /// <summary>Along the shut leaf, level (hinge to latch for a swinging door, the way it travels for a sliding one).</summary>
        public Vector3 Along { get; private set; }
        /// <summary>The leaf is on its way open or shut.</summary>
        public bool Moving => !Mathf.Approximately(_at, State);
        /// <summary>Open, or still closing.</summary>
        public bool Ajar => State != 0 || Mathf.Abs(_at) > 0.02f;
        [System.NonSerialized] public float clearSince = -1f, askedAt = -10f;
        [System.NonSerialized] public bool passable;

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

        // measured at Start, not Awake: whoever makes a door sets its hinge just after adding it
        void Start() => Measure();

        void Measure()
        {
            Doorway = Middle();
            Vector3 along;
            if (kind == Kind.Slide) { along = slide; along.y = 0; }
            else { along = Doorway - hinge; along.y = 0; }
            float len = along.magnitude;
            Along = len > 0.01f ? along / len : Vector3.zero;
            if (kind == Kind.Swing) Width = len * 2f;
            else
            {
                var r = GetComponent<Renderer>();
                var size = r != null ? r.bounds.size : Vector3.one;
                Width = Mathf.Abs(Vector3.Dot(size, new Vector3(Mathf.Abs(Along.x), 0, Mathf.Abs(Along.z))));
            }
        }

        /// <summary>A door people simply walk through: it opens ahead of them and shuts behind. Not a locked one, not a
        /// secret one (a bookcase, a hatch), not the fixed half of a pair.</summary>
        public bool WalkThrough => !secret && !locked && worksAnother == null && Along != Vector3.zero;

        /// <summary>Is someone at this spot (feet), moving this way, about to walk into the shut leaf?</summary>
        public bool InTheWay(Vector3 feet, Vector3 velocity)
        {
            if (Mathf.Abs(feet.y + 1f - Doorway.y) > 1.3f) return false;
            Vector3 d = Doorway - feet; d.y = 0;
            Vector3 normal = Vector3.Cross(Vector3.up, Along);
            float across = Vector3.Dot(d, normal);
            if (Mathf.Abs(across) > 1.15f || Mathf.Abs(Vector3.Dot(d, Along)) > Width * 0.5f + 0.12f) return false;
            velocity.y = 0;
            return Vector3.Dot(velocity, normal * Mathf.Sign(across)) > 0.35f;
        }

        /// <summary>Is someone standing in or right at the doorway (so it must not shut on them)?</summary>
        public bool SomeoneAt(Vector3 feet)
        {
            if (Mathf.Abs(feet.y + 1f - Doorway.y) > 1.6f) return false;
            Vector3 d = Doorway - feet; d.y = 0;
            // the leaf swings through a quarter circle on one side; nobody may be inside its reach either
            float reach = kind == Kind.Swing ? Width + 0.45f : Width * 0.5f + 0.9f;
            Vector3 h = hinge - feet; h.y = 0;
            return d.magnitude < Mathf.Max(1.2f, Width * 0.5f + 0.75f) || (kind == Kind.Swing && h.magnitude < reach && Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, Along))) < Width + 0.3f);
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

        public void Set(int state, bool propped = false)
        {
            State = locked ? 0 : Mathf.Clamp(state, -1, 1);
            Propped = State != 0 && (propped || secret);
            clearSince = -1f;
            enabled = true;
        }

        /// <summary>Locking a door shuts it.</summary>
        public void SetLocked(bool value)
        {
            locked = value;
            if (locked) { State = 0; Propped = false; }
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
