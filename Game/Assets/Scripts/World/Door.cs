using System.Collections.Generic;
using Together.Moving;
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

        /// <summary>Every door there is, in the same order on every player's game. A door that has been put away (its
        /// object switched off: the house as it was built, while the house stands built from a plan) is not in it:
        /// nobody walks into it, asks it to open, locks it or counts it, and it has no number.</summary>
        public static readonly List<Door> All = new List<Door>();
        // (every door made, put away or not; and whether this one is in the list)
        static readonly List<Door> _made = new List<Door>();
        bool _listed;

        /// <summary>Held open on purpose (Use on it): it stays open until Use again. An open door that isn't propped was
        /// opened by someone walking through, and shuts by itself once nobody is at it.</summary>
        public bool Propped { get; private set; }
        /// <summary>The middle of the doorway (where the shut leaf's middle is), and how wide the leaf is.</summary>
        public Vector3 Doorway { get; private set; }
        public float Width { get; private set; }
        /// <summary>Along the shut leaf, level (hinge to latch for a swinging door, the way it travels for a sliding one).</summary>
        public Vector3 Along { get; private set; }
        /// <summary>The leaf is on its way open or shut.</summary>
        public bool Moving => !Mathf.Approximately(_at, State) || _over > 0f;
        /// <summary>For the log: how the leaf stands and who it is held by.</summary>
        public string How()
        {
            string who = "";
            foreach (var p in Bodies) if (p.at != null && (p.at.position - Doorway).magnitude < Width + 1.6f) who += $" {p.at.name} at {p.at.position - Doorway:0.00}";
            foreach (var t in Walkers) if (t != null && (t.position - Doorway).magnitude < Width + 1.6f) who += $" {t.name} at {t.position - Doorway:0.00}";
            return $"{name} (state {State}, at {_at:0.000}, over {_over:0.0}, swung {Swung:0}, {(locked ? "locked" : "unlocked")}{(Propped ? ", propped" : "")}{(oneWay ? ", one way" : "")}, {Width:0.00} m wide along {Along:0.00}; near it:{(who == "" ? " nobody" : who)})";
        }
        /// <summary>Open, or still closing.</summary>
        public bool Ajar => State != 0 || Mathf.Abs(_at) > 0.02f;
        /// <summary>A swinging door: how far round its leaf is right now, in degrees (the sign is the way it went).</summary>
        public float Swung { get; private set; }
        /// <summary>A door of a house that stands only while somebody is near (Town/Town.Indoors.cs). Not every game has it at the
        /// same moment, so it has no number of its own among the doors: it goes by its name (Far).</summary>
        [System.NonSerialized] public bool streamed;
        /// <summary>Set while such a house is being built: every door made is one of those.</summary>
        public static bool Streaming;
        /// <summary>The same number for the same name in every game.</summary>
        public int Far { get { if (_far == 0) { uint h = 2166136261; foreach (char c in name) h = (h ^ c) * 16777619; _far = (int)h; if (_far == 0) _far = 1; } return _far; } }
        int _far;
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
            _ready = true; streamed = Streaming;
            _made.Add(this); _listed = true;
            All.Add(this);
            Order();
        }

        static void Order()
        {
            All.Sort((a, b) => a.streamed != b.streamed ? a.streamed.CompareTo(b.streamed) : string.CompareOrdinal(a.name, b.name));      // (those that come and go last: the others keep their numbers)
            for (int i = 0; i < All.Count; i++) All[i].Id = i;
        }

        /// <summary>Doors have been put away or brought back (their objects switched off or on): the list is made to fit.
        /// Whoever switches a door's object off or on says so here, because nothing tells a door at rest (it has switched
        /// its own Update off, and Unity only tells what is switched on).
        /// Until 2026-12-24 a put-away door stayed in the list, measured, in the same doorway as the door that had taken
        /// its place: asked to open by an animal or a neighbour on their way through, it never moved (nothing that is
        /// switched off does), so it was "opening" for ever and they waited at it for ever; the old front door, locked
        /// as the house was built, stopped them outright.</summary>
        public static void Recount()
        {
            bool changed = false;
            foreach (var d in _made)
            {
                if (d == null) continue;
                bool there = d.gameObject.activeInHierarchy;
                if (there == d._listed) continue;
                d._listed = there; changed = true;
                if (there) All.Add(d); else { All.Remove(d); d.Id = -1; d.Settle(); }
            }
            if (changed) Order();
        }

        /// <summary>Put away: it is not half way through anything (brought back, it stands as it was left).</summary>
        void Settle() { _at = State; _over = 0f; if (_ready) Pose(0f); }

        /// <summary>The house it is in was made at the origin and then set where it stands (a town building's inside,
        /// HouseBuilder.MakeInside): where it shuts, its hinge and its slide go with it.</summary>
        public void Carry(Matrix4x4 m)
        {
            var r = m.rotation;
            _shutPos = m.MultiplyPoint3x4(_shutPos); _shutRot = r * _shutRot;
            hinge = m.MultiplyPoint3x4(hinge); slide = m.MultiplyVector(slide);
        }

        void OnDestroy()
        {
            _made.Remove(this);
            if (!All.Remove(this)) return;
            for (int i = 0; i < All.Count; i++) All[i].Id = i;
        }

        // measured at Start, not Awake: whoever makes a door sets its hinge just after adding it
        void Start() => Measure();

        void Measure()
        {
            Doorway = Middle(); var seen = GetComponent<Renderer>(); var solid = GetComponent<Collider>(); _half = Mathf.Clamp(seen != null ? seen.bounds.extents.y : solid != null ? solid.bounds.extents.y : 1f, 0.6f, 2.5f);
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
        // (anywhere up the doorway counts: somebody small floating through near its top is coming through it as much as somebody walking)
        float _half = 1f;
        public bool InTheWay(Vector3 feet, Vector3 velocity)
        {
            if (feet.y - Doorway.y < -2.3f || feet.y - Doorway.y > Mathf.Max(0.3f, _half)) return false;
            Vector3 d = Doorway - feet; d.y = 0;
            Vector3 normal = Vector3.Cross(Vector3.up, Along);
            float across = Vector3.Dot(d, normal), gap = Mathf.Abs(across);
            velocity.y = 0;
            float coming = Vector3.Dot(velocity, normal * Mathf.Sign(across));
            if (coming <= 0.35f) return false;
            // straight in front of it and near
            if (gap <= 1.15f && Mathf.Abs(Vector3.Dot(d, Along)) <= Width * 0.5f + 0.12f) return true;
            // or coming at it from the side or at a run: it is where they are heading that counts, and someone running is
            // seen from further off (a third of a second's going)
            if (gap > Mathf.Max(1.15f, coming * 0.33f)) return false;
            Vector3 there = feet + velocity * (gap / coming);
            return Mathf.Abs(Vector3.Dot(Doorway - there, Along)) <= Width * 0.5f + 0.12f;
        }

        /// <summary>Does going straight from a to b pass through this doorway (through where its shut leaf stands)? Not
        /// beside it, over it or under it; and not merely towards it.</summary>
        public bool Through(Vector3 a, Vector3 b)
        {
            if (Along == Vector3.zero) return false;
            Vector3 normal = Vector3.Cross(Vector3.up, Along);
            float sa = Vector3.Dot(a - Doorway, normal), sb = Vector3.Dot(b - Doorway, normal);
            if (sa * sb > 0f || Mathf.Abs(sa - sb) < 1e-5f) return false;
            Vector3 at = Vector3.Lerp(a, b, sa / (sa - sb));
            if (Mathf.Abs(at.y - Doorway.y) > _half + 0.25f) return false;
            return Mathf.Abs(Vector3.Dot(at - Doorway, Along)) <= Width * 0.5f + 0.12f;
        }

        /// <summary>How far open the leaf stands just now: 0 shut, 1 as open as it goes.</summary>
        public float Open01 => Mathf.SmoothStep(0f, 1f, Mathf.Abs(_at));

        /// <summary>Is somebody at this spot pushing on the leaf: against it, and going into it this way?</summary>
        public bool Pushed(Vector3 feet, Vector3 moving)
        {
            if (feet.y - Doorway.y < -2.3f || feet.y - Doorway.y > Mathf.Max(0.3f, _half)) return false;
            moving.y = 0; if (moving.sqrMagnitude < 1e-6f) return false;
            Vector3 d = Doorway - feet; d.y = 0;
            Vector3 normal = Vector3.Cross(Vector3.up, Along);
            // (more than a brush along it: at least a fifth of their going is into it)
            return Vector3.Dot(moving.normalized, normal * Mathf.Sign(Vector3.Dot(d, normal))) > 0.2f;
        }

        /// <summary>Everybody whose body a leaf has to go round: where their feet are and how wide they are. A swinging leaf
        /// is never inside one of them: someone going through faster than it opens pushes it ahead of them, and someone
        /// standing where it swings stops it until they move.</summary>
        public static readonly List<(Transform at, float round)> Bodies = new List<(Transform at, float round)>();
        /// <summary>People who are always about (a diner, say), who put themselves on the list and take themselves off.</summary>
        public static readonly HashSet<Transform> Walkers = new HashSet<Transform>();

        /// <summary>For whoever walks by a way of their own (the street's people, a restaurant's customers) and has come to
        /// this door on its way open: must they still wait for it? Not once there is room to go by: the leaf is pushed on
        /// ahead of them. `back`: it opens towards them and they are what stops it, so a step back is what lets it by.
        /// (Whoever waited until it had stopped moving waited for ever at a leaf that stood against themselves.)</summary>
        public bool WaitFor(Vector3 feet, out bool back)
        {
            back = false;
            if (!Moving) return false;
            if (kind == Kind.Slide) return Mathf.Abs(_at) < 0.8f;
            if (Mathf.Abs(Swung) >= 65f) return false;
            float way = State != 0 ? State : Mathf.Sign(_at);
            Vector3 b = feet - hinge; b.y = 0; float r = b.magnitude, round = 0.30f;
            if (r > round * 0.6f && r - round <= Width)
            {
                float at = Mathf.Atan2(Vector3.Dot(b, Quaternion.AngleAxis(90f * way, Vector3.up) * Along), Vector3.Dot(b, Along)) * Mathf.Rad2Deg, wide = Mathf.Asin(Mathf.Min(1f, round / r)) * Mathf.Rad2Deg, now = Mathf.Abs(Swung);
                back = at > now && now > at - wide - 4f;
            }
            return true;
        }

        // the leaf eases in and out (SmoothStep): how far along it must be to stand this much of the way open
        static float Along01(float open) { open = Mathf.Clamp01(open); return 0.5f - Mathf.Sin(Mathf.Asin(1f - 2f * open) / 3f); }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("doors");
            if (!_ready || kind != Kind.Swing || secret || worksAnother != null || Width < 0.05f || openAngle < 1f) return;      // (a bookcase or a hatch is worked by its hidden spot, and stays solid)
            float way = State != 0 ? State : Mathf.Sign(_at); if (Mathf.Abs(_at) < 1e-4f && State == 0) return;
            float now = Mathf.Abs(Swung), push = -1f, hold = 999f; bool any = false;
            Vector3 swingSide = Quaternion.AngleAxis(90f * way, Vector3.up) * Along;      // (where its latch points when it stands square open)
            void Body(Vector3 feet, float round)
            {
                if (feet.y - Doorway.y < -2.6f || feet.y - Doorway.y > Mathf.Max(0.6f, _half + 0.3f)) return;
                Vector3 b = feet - hinge; b.y = 0; float r = b.magnitude; round += 0.05f;      // (half the leaf's own thickness, and a finger's width)
                if (r <= round * 0.6f || r - round > Width) return;      // (standing on the hinge, or out of its reach)
                any = true;
                float at = Mathf.Atan2(Vector3.Dot(b, swingSide), Vector3.Dot(b, Along)) * Mathf.Rad2Deg, wide = Mathf.Asin(Mathf.Min(1f, round / r)) * Mathf.Rad2Deg;
                if (now <= at - wide || now >= at + wide) return;      // (the leaf isn't in them)
                if (at <= now) push = Mathf.Max(push, at + wide); else hold = Mathf.Min(hold, at - wide);
            }
            void Everybody()
            {
                push = -1f; hold = 999f;
                foreach (var p in Bodies) if (p.at != null) Body(p.at.position, p.round);
                foreach (var t in Walkers) if (t != null) Body(t.position, 0.25f);
            }
            Everybody();
            if (push < 0f && hold > 900f)
            {
                // nobody in it. Pushed round past where it stands open, it comes back, as far as whoever is still there lets it
                if (_over <= 0f) return;
                float back = Mathf.Max(0f, _over - 150f * Time.deltaTime);
                if (any) { now = openAngle + back; Everybody(); if (push >= 0f) back = Mathf.Min(_over, push - openAngle); }
                _over = Mathf.Max(0f, back); Pose(0f);
                return;
            }
            if (push >= 0f && State == 0) return;      // (shutting, and someone has walked into its path: the game that decides opens it again)
            // (somebody pushing through wins over somebody in the way of it; pushed, it goes on round past where it stands
            // open, as far as the wall or whatever else is behind it)
            float to = push >= 0f ? Mathf.Min(push, Mathf.Max(openAngle, Stop(way))) : Mathf.Max(0f, hold);
            if (to >= openAngle) { _at = way; _over = to - openAngle; }
            else { _at = way * Along01(to / openAngle); _over = 0f; }
            enabled = true;
            Pose(0f);      // (against somebody it is exactly where they let it be)
        }

        float _over;                                  // degrees round past where it stands open (pushed there by somebody)
        readonly float[] _stop = { -1f, -1f }; readonly float[] _stopAt = { -99f, -99f };
        static readonly Collider[] _found = new Collider[24];
        /// <summary>For a test: say in the log what stops a leaf that is pushed round, and every word a door is given.</summary>
        public static bool Tell;

        /// <summary>How far round the leaf can be pushed this way before it meets a wall or a piece of furniture (looked
        /// at again every few seconds: furniture moves).</summary>
        float Stop(float way)
        {
            int k = way > 0 ? 1 : 0;
            if (Time.time - _stopAt[k] < 4f) return _stop[k];
            _stopAt[k] = Time.time; float can = openAngle;
            for (float a = openAngle + 6f; a <= 174f; a += 6f)
            {
                var turn = Quaternion.AngleAxis(a * way, Vector3.up); Vector3 dir = turn * Along;
                var mid = hinge + dir * (Width * 0.5f + 0.12f); mid.y = Doorway.y;
                int n = Physics.OverlapBoxNonAlloc(mid, new Vector3(Width * 0.5f - 0.12f, _half * 0.7f, 0.02f), _found, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up), ~0, QueryTriggerInteraction.Ignore);
                bool met = false;
                for (int i = 0; i < n && !met; i++)
                {
                    var c = _found[i];
                    if (c == null || c is CharacterController || c.transform.IsChildOf(transform)) continue;
                    if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;      // (something loose: it is pushed aside)
                    met = true; if (Tell) Debug.Log($"[Door] {name} pushed round: stops before {a:0} degrees at {c.name}");
                }
                if (met || n >= _found.Length) break;
                can = a;
            }
            return _stop[k] = can;
        }

        /// <summary>Is someone standing in or right at the doorway (so it must not shut on them)?</summary>
        public bool SomeoneAt(Vector3 feet)
        {
            if (feet.y - Doorway.y < -2.6f || feet.y - Doorway.y > Mathf.Max(0.6f, _half + 0.3f)) return false;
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
            if (Tell) Debug.Log($"[Door] told {state}: {How()}");
            clearSince = -1f;
            enabled = true;
            if (!_listed) Settle();      // (a door that has been put away does not swing: it is as it was told to be, at once)
        }

        /// <summary>Locking a door shuts it.</summary>
        public void SetLocked(bool value)
        {
            locked = value;
            if (locked) { State = 0; Propped = false; }
            enabled = true;
            if (!_listed) Settle();
        }

        void Update()
        {
            using var tookHere = Hitches.Took("doors");
            if (!_ready) return;
            float before = _at;
            _at = Mathf.MoveTowards(_at, State, Time.deltaTime / Mathf.Max(0.05f, time));
            if (Mathf.Approximately(before, _at) && Mathf.Approximately(_at, State) && _over <= 0f && Still) { enabled = false; }
            if (State == 0 && _over > 0f) _over = Mathf.Max(0f, _over - 150f * Time.deltaTime);
            Pose(Time.deltaTime);
        }

        // The leaf has weight: it is carried after where it is wanted, goes a degree or two past as it stands open and comes
        // back once; turned round half way it slows first. Shut, it is shut: the latch holds it, it never swings through.
        Spring _leaf; float _aim;
        bool Still => Mathf.Abs(_leaf.x - _aim) < 0.0004f && Mathf.Abs(_leaf.v) < 0.004f;

        /// <param name="dt">0: it stands there at once.</param>
        void Pose(float dt)
        {
            float s = Mathf.Sign(_at) * Mathf.SmoothStep(0f, 1f, Mathf.Abs(_at));      // ease in and out
            _aim = kind == Kind.Slide ? Mathf.Abs(s) : s + (openAngle > 1f ? _over * Mathf.Sign(s) / openAngle : 0f);
            if (dt <= 0f) _leaf.Set(_aim);
            else
            {
                float was = _leaf.x, quick = 1.75f / Mathf.Clamp(time, 0.3f, 3f); _leaf.To(_aim, quick, kind == Kind.Slide ? 0.95f : 0.6f, dt);
                if (State == 0 && _aim == 0f && was * _leaf.x <= 0f) _leaf.Set(0f);
                if (kind == Kind.Slide && (_leaf.x < 0f || _leaf.x > 1f)) _leaf.Set(Mathf.Clamp01(_leaf.x));
                if (Still) _leaf.Set(_aim);
            }
            if (kind == Kind.Slide)
            {
                transform.position = _shutPos + slide * _leaf.x;
            }
            else
            {
                Swung = openAngle > 1f ? openAngle * _leaf.x : openAngle * s + _over * Mathf.Sign(s);
                var turn = Quaternion.AngleAxis(Swung, Vector3.up);
                transform.SetPositionAndRotation(hinge + turn * (_shutPos - hinge), turn * _shutRot);
            }
        }
    }
}
