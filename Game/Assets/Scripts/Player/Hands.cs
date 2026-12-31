using System.Collections.Generic;
using Together.Build;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>
    /// Your hands, moved with the mouse. Hold the hands control (right mouse button): the view stops turning and the
    /// mouse moves the chosen hand up, down and side to side in front of you; the wheel reaches out or pulls in.
    /// Q picks the left hand, E the right, one while holding the other picks both (the left mirrors the right, for
    /// waving both arms). Hold the grab control (left mouse button) to close the hand: anything it closes on is held.
    /// Small things are carried in the hand and fall or fly when you let go (thrown if your hand was moving); big,
    /// heavy furniture is dragged along the floor, slowly, and stays where you leave it. Every move is saved and seen
    /// by everyone, like build mode's. A fast hand that hits another player is a slap: a smack and a flinch.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public partial class Hands : MonoBehaviour
    {
        public static Hands Instance { get; private set; }

        public bool rightOn, leftOn;
        /// <summary>While the phone is up: where the right hand holds it (from the shoulders, standard-arm units).</summary>
        public static Vector3? PhonePose;
        /// <summary>Is the phone in my right hand just now (nothing else is in it, and the hands are not in use)?</summary>
        public static bool PhoneHeld { get; private set; }
        /// <summary>While a tool is held (Together.Games.Holder): where each hand holds it, in the world (null: that hand is free).</summary>
        public static Vector3? ToolRight, ToolLeft;
        public static float ToolGrip = 0.85f, ToolLeftGrip = 0.85f;
        /// <summary>Which way the tool runs through each fist (towards the thumb), and whether reaching for it may bend
        /// the body (not while carrying it at the side: walking with it bent her over and shook).</summary>
        public static Vector3? ToolRightAlong, ToolLeftAlong;
        public static bool ToolNoBend;
        public Vector3 rightLocal, leftLocal;      // from the middle of my shoulders, in my own space and standard-arm units (see AvatarBody.HandControl)
        public float grip;

        /// <summary>What a hand is holding (or what is still flying after a throw), for others to see.</summary>
        public Placed Carried { get; private set; }

        FirstPersonController _me;
        bool _useRight = true, _useLeft;
        Vector3 _offset = new Vector3(0.24f, -0.12f, 0.38f);      // the moved hand, from the shoulders (right-hand side)
        Vector3 _lastHand;
        Vector3 _handVelocity;
        bool _hadHand;
        float _slapCooldown;

        // what is held
        Placed _held;
        bool _heavy, _heldRight;
        Vector3 _grabPos;
        Quaternion _grabRot;
        Vector3 _holdOffset;            // light things: where the thing is, seen from the hand (in my space)
        Quaternion _holdRot;
        Vector3 _dragOffset;            // heavy things: from the hand to the thing, along the floor
        readonly List<(Placed p, Transform parent)> _riders = new List<(Placed, Transform)>();
        readonly List<Collider> _offColliders = new List<Collider>();

        // a thrown thing in the air
        Rigidbody _flying;
        BoxCollider _flyingBox;
        float _flyT, _stillT;

        void Awake()
        {
            Instance = this;
            _me = GetComponent<FirstPersonController>();
            if (GetComponent<HandsLate>() == null) gameObject.AddComponent<HandsLate>();
            if (GetComponent<Climbers>() == null) gameObject.AddComponent<Climbers>();
        }

        void Start()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-handtest") >= 0) StartCoroutine(SelfTest());
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-taketest") >= 0) StartCoroutine(TakeTest());
        }

        /// <summary>Where a hand position (from the shoulders, standard-arm units) is in the world, for my body.</summary>
        Vector3 Aim(Vector3 fromShoulders)
        {
            var body = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;
            return body != null ? body.HandTargetWorld(fromShoulders) : transform.TransformPoint(new Vector3(0, Shoulders, 0) + fromShoulders);
        }

        float Shoulders => (_me.Seated ? _me.seatedEyeHeight : _me.eyeHeight) - 0.25f;

        void Update() { using (Hitches.Took("hands")) Every(); }
        void Every()
        {
            bool using_ = _me.HandsHeld || _testUsing;
            if (using_)
            {
                bool q = Controls.Down("hand_left"), e = Controls.Down("hand_right");
                if (q) { _useLeft = true; _useRight = Controls.Held("hand_right"); }
                if (e) { _useRight = true; _useLeft = Controls.Held("hand_left"); }
                if (_held != null && _twoHands) { _useRight = _useLeft = true; }           // a barbell takes both
                else if (_held != null) { _useRight = _heldRight; _useLeft = !_heldRight; }     // the holding hand stays chosen

                var mouse = Mouse.current;
                if (mouse != null && !_me.HandsTurning)      // (Shift held: the mouse is turning the view, the hands keep still)
                {
                    var d = mouse.delta.ReadValue() * 0.0016f;
                    if (_held != null && _weight) d *= _twoHands ? 0.35f : 0.55f;      // a weight in the hand moves like a weight
                    float side = _useRight || !_useLeft ? 1f : -1f;      // moving the left hand alone: mouse right still moves it right
                    _offset.x += d.x * side;
                    _offset.y += d.y;
                    float wheel = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(wheel) > 0.01f) _offset.z += Mathf.Sign(wheel) * 0.05f;
                }
                _offset.x = Mathf.Clamp(_offset.x, -0.45f, 0.8f);
                _offset.y = Mathf.Clamp(_offset.y, -2.0f, 0.65f);      // low enough to reach the floor (the body bends forward for it)
                _offset.z = Mathf.Clamp(_offset.z, 0.08f, 0.8f);
            }
            // picked up with the pick-up key: the hand goes to the thing, then holds it out where I am looking
            Vector3? quickWorld = QuickStep(using_);
            rightOn = (using_ && _useRight) || _quick;
            var other = OtherSide();
            leftOn = (using_ && _useLeft) || (_quick && _twoHands && _held != null) || other.HasValue;
            rightLocal = _offset;
            leftLocal = other.HasValue ? OffsetFor(other.Value) : new Vector3(-_offset.x, _offset.y, _offset.z);
            if (_aiPose && _held == null)      // the AI holds her arms in a pose (pointing, cheering, clapping)
            {
                rightOn = _aiRight.HasValue; leftOn = _aiLeft.HasValue;
                if (_aiRight.HasValue) rightLocal = _aiRight.Value;
                if (_aiLeft.HasValue) leftLocal = _aiLeft.Value;
            }
            if (PhonePose.HasValue && !using_ && _held == null && !_aiPose)      // holding the phone up in the right hand
            {
                rightOn = true;
                rightLocal = PhonePose.Value;
            }
            // holding a tool (a cue, a paint gun): the hands go where the tool says (world positions), closed round it
            bool toolInHand = (ToolRight.HasValue || ToolLeft.HasValue) && !using_ && _held == null;
            if (toolInHand)
            {
                var b = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;
                Vector3 Off(Vector3 w) => b != null ? b.HandOffsetFor(w) : transform.InverseTransformPoint(w) - new Vector3(0, Shoulders, 0);
                rightOn = ToolRight.HasValue; leftOn = ToolLeft.HasValue;
                if (ToolRight.HasValue) rightLocal = Off(ToolRight.Value);
                if (ToolLeft.HasValue) leftLocal = Off(ToolLeft.Value);
            }
            bool closing = (using_ && (Controls.Held("grab") || _testGrip)) || _quickClosed;
            bool phoneInHand = PhonePose.HasValue && !using_ && _held == null && !_aiPose && !toolInHand; PhoneHeld = phoneInHand;
            // holding the phone: fingers wrapped round its sides, not a flat hand
            grip = Mathf.MoveTowards(grip, closing ? (_held != null ? _closeTo : 1f) : toolInHand ? ToolGrip : phoneInHand ? 0.55f : 0f, Time.deltaTime * 8f);

            var body = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;
            if (body != null)
            {
                Set(body.rightHand, rightOn, rightLocal, grip);
                Set(body.leftHand, leftOn, leftLocal, toolInHand ? Mathf.Min(grip, ToolLeftGrip) : grip);
                // a tool: the palms go to exact points on it (local above is still what the others are sent)
                body.rightHand.worldTarget = toolInHand ? ToolRight : quickWorld;
                body.leftHand.worldTarget = toolInHand ? ToolLeft : other;
                body.rightHand.along = toolInHand ? ToolRightAlong : null;
                body.leftHand.along = toolInHand ? ToolLeftAlong : null;
                body.rightHand.noBend = body.leftHand.noBend = toolInHand && ToolNoBend;
                Palms(body, toolInHand);
            }

            // where the working hand really is (the model's hand once it has moved there; the aim point without a model)
            bool right = _useRight || !_useLeft;
            Vector3 hand = Aim(right ? rightLocal : leftLocal);
            if (body != null && (rightOn || leftOn)) { var real = body.HandPosition(right); if (real.HasValue) hand = real.Value; }
            if (_hadHand) _handVelocity = Vector3.Lerp(_handVelocity, (hand - _lastHand) / Mathf.Max(Time.deltaTime, 1e-4f), 0.5f);
            _lastHand = hand;
            _hadHand = rightOn || leftOn;
            if (!_hadHand) _handVelocity = Vector3.zero;

            if (closing && !_quick && _held == null && grip > 0.6f && _flying == null) TryGrab(hand, right);
            QuickHand(hand);
            if (_quickClosed) closing = true;      // (it has just closed on what it reached for)
            if (_held != null)
            {
                if (!closing) Release();
                else { _carryNow = true; _workRight = right; }      // (put into the palm once the arm is where it goes: Late)
            }
            Fly();
            _slapCooldown -= Time.deltaTime;
            if (_hadHand && _slapCooldown <= 0f && _held == null && _handVelocity.magnitude > 2.2f) TrySlap(hand, _handVelocity, false);
            HandsPush(body, using_);
            FeetUpdate(body);
        }

        static void Set(Together.Avatars.AvatarBody.HandControl c, bool on, Vector3 local, float g)
        {
            c.on = on;
            c.local = local;
            c.grip = g;
        }

        // ------------------------------------------------------------------ holding things

        // ------------------------------------------------------------------ the AI's hands

        /// <summary>What is in the hand now (its label), or null.</summary>
        public string HeldLabel => _held != null ? _held.label : null;
        public Placed Held => _held;

        /// <summary>The AI reaches for a thing and closes the hand on it. Calls back with whether it is now held.</summary>
        Placed _aiWant;
        bool _aiPose;
        Vector3? _aiRight, _aiLeft;

        /// <summary>The AI's arms held where she wants them (from the shoulders, standard-arm units). Both null: arms down.</summary>
        public void AiPose(Vector3? right, Vector3? left)
        {
            _aiRight = right; _aiLeft = left;
            _aiPose = right.HasValue || left.HasValue;
        }

        /// <summary>The AI sets what she holds down at a spot she can reach (on a table, a shelf, the floor).</summary>
        public System.Collections.IEnumerator AiPlace(Vector3 world, System.Action done)
        {
            var body = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;
            for (float t = 0; t < 1.3f && _held != null; t += Time.deltaTime)
            {
                _offset = Vector3.Lerp(_offset, body != null ? body.HandOffsetFor(world) : _offset, 1f - Mathf.Exp(-6f * Time.deltaTime));
                yield return null;
            }
            _handVelocity = Vector3.zero;
            _testGrip = false;
            yield return new WaitForSeconds(0.4f);
            _testUsing = false;
            done?.Invoke();
        }

        /// <summary>The AI sets what she holds down exactly there (its underside at that point): reaching to the spot, then
        /// leaving it standing, upright, without letting it drop and tumble.</summary>
        public System.Collections.IEnumerator AiSetDown(Vector3 restOn, System.Action done)
        {
            var body = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;
            var p = _held;
            if (p == null) { done?.Invoke(); yield break; }
            float half = p.Bounds.extents.y;
            for (float t = 0; t < 1.3f && _held != null; t += Time.deltaTime)
            {
                _offset = Vector3.Lerp(_offset, body != null ? body.HandOffsetFor(restOn + Vector3.up * half) : _offset, 1f - Mathf.Exp(-6f * Time.deltaTime));
                if (body != null) body.lookAt = restOn;
                yield return null;
            }
            if (body != null) body.lookAt = null;
            if (_held == p)
            {
                _held = null;
                _weight = _twoHands = false;
                foreach (var c in _offColliders) if (c != null) c.enabled = true;
                // upright where it was put: its middle over the spot, its underside on it
                p.transform.rotation = Quaternion.Euler(0, p.transform.eulerAngles.y, 0);
                var b = p.Bounds;
                p.transform.position += new Vector3(restOn.x - b.center.x, restOn.y - b.min.y, restOn.z - b.center.z);
                Commit(p);
                DropRiders(_riders, true);      // (what is inside it is put down in it)
            }
            _testGrip = false;
            yield return new WaitForSeconds(0.3f);
            _testUsing = false;
            done?.Invoke();
        }

        /// <summary>The AI lifts what she holds up and down a number of times (weights).</summary>
        public System.Collections.IEnumerator AiReps(int reps, System.Action done)
        {
            for (int i = 0; i < reps && _held != null; i++)
            {
                for (float t = 0; t < 1.6f && _held != null; t += Time.deltaTime)
                {
                    float up = Mathf.Sin(t / 1.6f * Mathf.PI);      // up and back down
                    _offset = new Vector3(0.24f, Mathf.Lerp(-0.42f, 0.12f, up), Mathf.Lerp(0.3f, 0.2f, up));
                    yield return null;
                }
            }
            _offset = new Vector3(0.22f, -0.38f, 0.32f);
            done?.Invoke();
        }

        public System.Collections.IEnumerator AiGrab(Placed p, System.Action<bool> done)
        {
            _aiWant = p;
            var body = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;
            _useRight = true; _useLeft = false; _testUsing = true; _testGrip = false;
            // reach until the hand is on it (a thing on the floor takes a moment: the back bends, the knees fold)
            for (float t = 0; t < 3.2f && p != null; t += Time.deltaTime)
            {
                var at = p.Bounds.center;
                _offset = body != null ? body.HandOffsetFor(at) : transform.InverseTransformPoint(at) - new Vector3(0, Shoulders, 0);
                if (body != null) body.lookAt = at;
                yield return null;
                var hand = body != null ? body.HandPosition(true) : null;
                if (t > 0.8f && hand.HasValue && Vector3.Distance(hand.Value, p.Bounds.ClosestPoint(hand.Value)) < 0.12f) break;
            }
            _testGrip = true;
            yield return new WaitForSeconds(0.5f);
            if (body != null) body.lookAt = null;
            _aiWant = null;
            if (_held == null)
            {
                var hand = body != null ? body.HandPosition(true) : null;
                Debug.Log($"[Hands] AI grab missed {p?.label}: hand at {(hand.HasValue ? hand.Value.ToString() : "?")}, it at {(p != null ? p.Bounds.center.ToString() : "?")}, {(hand.HasValue && p != null ? Vector3.Distance(hand.Value, p.Bounds.ClosestPoint(hand.Value)) : -1f):0.00} m apart; body bent {(body != null ? body.BendNow : 0):0}, knees {(body != null ? body.CrouchNow : 0):0.00}");
                _testGrip = false; _testUsing = false; done?.Invoke(false); yield break;
            }
            _offset = new Vector3(0.22f, -0.38f, 0.32f);      // carried in front, at the waist
            done?.Invoke(true);
        }

        /// <summary>The AI lets go of what it holds (it drops where it is).</summary>
        public System.Collections.IEnumerator AiDrop()
        {
            _aiGentle = true;      // (put down, not thrown: the hand opening must not count as a swing)
            _testGrip = false;
            yield return new WaitForSeconds(0.4f);
            _testUsing = false; _aiGentle = false;
        }
        bool _aiGentle;

        bool _weight, _twoHands;
        Vector3 _gripLocal;

        // A light thing hangs from where the hand has it. Held near its middle it stays as it was taken; held by an
        // end, its weight swings round under the hand (taken by the bottom, it tips over and hangs upside down), it
        // sways as the hand moves, and let go it falls turning as it was.
        Vector3 _gripAt;            // where the hand has it, in the thing's own turned space (from its position)
        Vector3 _armRest;           // from that point to its middle, as it was when taken, in my space
        float _armLen, _hang;       // how far its middle is from the hand; how freely it hangs (0 held firm, 1 dangling)
        Vector3 _weightAt, _weightV;      // its middle, as a weight on that arm (world)
        Vector3 _gap;               // from the hand to where it was touched, in my space (closes in a moment)
        float _gapTime = 0.25f;     // how long that moment is (longer for a thing that comes to the hand from across the room)
        float _heldFor;
        /// <summary>How far the held thing has turned from how it was taken, in degrees (tests read it).</summary>
        public float HangTurn { get; private set; }

        void TryGrab(Vector3 hand, bool right)
        {
            var net = Together.Net.NetGame.Instance;
            // of everything the hand touches, the smallest: a hand on a radio on a counter takes the radio, not the counter
            Placed best = null;
            float bestSize = float.MaxValue;
            foreach (var col in Physics.OverlapSphere(hand, 0.16f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (col.transform.IsChildOf(transform)) continue;
                var p = col.GetComponentInParent<Placed>();
                if (p == null || p == best || (net != null && net.HeldByOther(p.key)) || Together.Fly.WornThings.On(p)) continue;
                if (p.GetComponent<Together.Games.DiscoBall>() != null) continue;      // fixed to the ceiling (the builder moves it)
                if (Fixed(p)) continue;      // a bed, a kitchen island: not for hands
                var pb = p.Bounds;
                float size = pb.size.x * pb.size.y * pb.size.z;
                if (size < bestSize) { bestSize = size; best = p; }
            }
            if (_aiWant != null)
            {
                // the AI reaches for one particular thing: her hand closes on that or on nothing
                best = _aiWant != null && Vector3.Distance(hand, _aiWant.Bounds.ClosestPoint(hand)) < 0.38f ? _aiWant : null;
            }
            if (best != null && BagOf(best) is Placed bagOf && CanTake(bagOf)) best = bagOf;      // (the bag, not what sticks out of it)
            if (best == null || best.GetComponent<Together.Games.DiscoBall>() != null) return;
            Take(best, hand, right, null);
        }

        /// <summary>The hand has this now. touchAt: the point on it the hand has it by (null: the nearest to the hand).</summary>
        void Take(Placed best, Vector3 hand, bool right, Vector3? touchAt)
        {
            var net = Together.Net.NetGame.Instance;
            _held = best;
            Carried = best;
            _heldRight = right; _weight = _twoHands = false;
            var b = best.Bounds;
            _heavy = !Together.Wear.Wearables.Strong && IsHeavy(b) || (best.catalogueId ?? "").StartsWith("chess_") || (best.catalogueId ?? "").StartsWith("delivery_crate") || (best.catalogueId ?? "").StartsWith("wheelie_bin");      // (a crate of shopping is dragged, and what is in it goes with it)      // giant chess pieces are pushed and dragged, not lifted
            _grabPos = best.transform.position;
            _grabRot = best.transform.rotation;
            var me = transform;
            _holdOffset = me.InverseTransformPoint(best.transform.position) - me.InverseTransformPoint(hand);
            _holdRot = Quaternion.Inverse(me.rotation) * best.transform.rotation;
            _dragOffset = best.transform.position - hand;
            _dragOffset.y = 0;
            _dragSpeed = Mathf.Lerp(1.9f, 0.85f, Mathf.Clamp01((b.size.x * b.size.y * b.size.z - 0.15f) / 0.9f));
            // weights are held by the handle: the bar lies across the body, its middle in the palm (a kettlebell hangs
            // from its loop; a barbell is taken in both hands)
            string what = best.catalogueId ?? "";
            _weight = what.StartsWith("dumbbell_neoprene") || what.StartsWith("dumbbell_iron") || what.StartsWith("kettlebell") || what.StartsWith("barbell") || what.StartsWith("weight_plate");
            _twoHands = what.StartsWith("barbell");
            Fit(b);
            // where the hand has it, and how far that is from its middle
            {
                Vector3 touch = touchAt ?? Together.Items.UserItems.Grip(best) ?? b.ClosestPoint(hand);
                if (_both) touch = b.center + me.right * _halfWide;      // (a wide thing is taken by its sides)
                _gripAt = Quaternion.Inverse(best.transform.rotation) * (touch - best.transform.position);
                Vector3 arm = b.center - touch;
                _armLen = arm.magnitude;
                _armRest = me.InverseTransformDirection(_armLen > 1e-4f ? arm / _armLen : Vector3.down);
                float longest = Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
                _hang = Mathf.SmoothStep(0f, 1f, (_armLen / longest - 0.12f) / 0.18f);
                _weightAt = b.center; _weightV = Vector3.zero;
                _gap = me.InverseTransformDirection(touch - hand);
                _gapTime = 0.25f;
                _heldFor = 0; HangTurn = 0;
            }
            if (_weight)
            {
                _heavy = false;
                _gripLocal = Quaternion.Inverse(best.transform.rotation) * (b.center - best.transform.position);
                if (what.StartsWith("kettlebell")) _gripLocal += Vector3.up * (b.extents.y * 0.82f);
                _holdRot = Quaternion.identity;
                if (_twoHands) { _useRight = _useLeft = true; _offset.x = Mathf.Max(_offset.x, 0.28f); }
            }
            _offColliders.Clear();
            if (_heavy) TakeRiders(best, _riders);
            else
            {
                foreach (var c in best.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; _offColliders.Add(c); }
                TakeContents(best, _riders, _offColliders);
            }
            if (net != null) net.SendHandGrab(best.key, true, _riders);
            Debug.Log($"[Hands] holding {best.key} ({best.label}){(_heavy ? ", dragging (heavy)" : "")}");
        }

        float _dragSpeed = 1f;

        /// <summary>As much of this step along the floor as a dragged thing can take before it meets a wall or other
        /// furniture; it slides along what it meets. Small things on the floor don't stop it.</summary>
        Vector3 Unblocked(Placed p, Vector3 step)
        {
            var b = p.Bounds;
            var half = new Vector3(Mathf.Max(0.02f, b.extents.x - 0.02f), Mathf.Max(0.02f, b.extents.y - 0.1f), Mathf.Max(0.02f, b.extents.z - 0.02f));
            var centre = b.center + Vector3.up * 0.08f;      // (clear of rugs and door sills)
            float Free(Vector3 way)
            {
                float dist = way.magnitude;
                if (dist < 1e-6f) return 0;
                float free = dist;
                foreach (var h in Physics.BoxCastAll(centre, half, way / dist, Quaternion.identity, dist + 0.01f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(p.transform) || h.collider.transform.IsChildOf(transform)) continue;
                    if (h.distance <= 0f) continue;      // (already touching it: it can always be pulled away)
                    var other = h.collider.GetComponentInParent<Placed>();
                    if (other != null && !IsHeavy(other.Bounds)) continue;
                    free = Mathf.Min(free, Mathf.Max(0f, h.distance - 0.01f));
                }
                return free / dist;
            }
            float all = Free(step);
            if (all > 0.98f) return step;
            var alongX = new Vector3(step.x, 0, 0); var alongZ = new Vector3(0, 0, step.z);
            var slid = alongX * Free(alongX);
            centre += slid;
            slid += alongZ * Free(alongZ);
            return slid.sqrMagnitude > (step * all).sqrMagnitude ? slid : step * all;
        }

        /// <summary>Big things (a sofa, a bed, a wardrobe, a table) are dragged, not lifted.</summary>
        /// <summary>A hand could close on this (the centre pointer says so).</summary>
        public static bool CanTake(Placed p)
        {
            if (p == null || p.GetComponent<Together.Games.DiscoBall>() != null || Together.Fly.WornThings.On(p)) return false;
            var net = Together.Net.NetGame.Instance;
            return net == null || !net.HeldByOther(p.key);
        }

        public static bool IsHeavy(Bounds b) => b.size.x * b.size.y * b.size.z > 0.25f || Mathf.Max(b.size.x, b.size.y, b.size.z) > 1.15f;

        void Carry(Vector3 hand)
        {
            var t = _held.transform;
            if (_weight)
            {
                var body = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;
                Vector3 at = hand;
                if (_twoHands && body != null)
                {
                    var r = body.HandPosition(true); var l = body.HandPosition(false);
                    if (r.HasValue && l.HasValue) at = (r.Value + l.Value) / 2f;
                }
                var rot = transform.rotation * _holdRot;
                var to = at - rot * _gripLocal;
                if (_quick && _heldFor < _gapTime)      // picked up from a little way off: it comes to the hand
                {
                    _heldFor += Time.deltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_heldFor / _gapTime));
                    to = Vector3.Lerp(t.position, to, k); rot = Quaternion.Slerp(t.rotation, rot, k);
                }
                t.SetPositionAndRotation(to, rot);
                return;
            }
            if (_heavy)
            {
                // slid along the floor behind the hand, no faster than a heavy thing would go
                var want = _quick && !_quickManual ? transform.TransformPoint(_dragRel) : hand + _dragOffset;
                want.y = t.position.y;
                // a chair comes along at a walk, a table slowly; and nothing goes through a wall or another big thing
                var step = Vector3.MoveTowards(t.position, want, _dragSpeed * Time.deltaTime) - t.position;
                if (step.sqrMagnitude > 1e-10f) t.position += Unblocked(_held, step);
            }
            else
            {
                var me = transform;
                float dt = Mathf.Min(Time.deltaTime, 0.04f);
                _heldFor += dt;
                // the point it is held by comes into the hand over a moment
                Vector3 pivot = hand + me.TransformDirection(_gap) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - _heldFor / _gapTime));
                Quaternion firm = me.rotation * _holdRot;                  // as it was taken, turning with me
                Vector3 firmArm = me.TransformDirection(_armRest);        // where its middle would be, held firm
                Vector3 arm = firmArm;
                if (_hang > 0.01f && _armLen > 0.01f)
                {
                    // its middle is a weight on an arm from the hand: gravity pulls it, the hand drags it, it settles underneath
                    _weightV += Physics.gravity * dt;
                    _weightAt += _weightV * dt;
                    Vector3 d = _weightAt - pivot;
                    if (d.sqrMagnitude < 1e-8f) d = Vector3.down;
                    d.Normalize();
                    // (balanced dead upright it would never start to fall: the smallest lean towards me decides it)
                    if (Vector3.Dot(d, Vector3.up) > 0.999f) d = (d - me.forward * 0.02f).normalized;
                    Vector3 on = pivot + d * _armLen;

                    _weightAt = on;
                    _weightV -= d * Vector3.Dot(_weightV, d);              // the arm doesn't stretch
                    _weightV *= Mathf.Exp(-2.2f * dt);                     // the wrist and the air take the swing out
                    arm = Vector3.Slerp(firmArm, d, _hang).normalized;
                }
                else { _weightAt = pivot + firmArm * _armLen; _weightV = Vector3.zero; }
                Quaternion turn = Quaternion.FromToRotation(firmArm, arm);
                HangTurn = Quaternion.Angle(Quaternion.identity, turn);
                Quaternion rot = turn * firm;
                if (_setting) rot = Quaternion.Slerp(rot, _setRot, Mathf.SmoothStep(0f, 1f, _setT / 0.22f));      // (stood upright on the way down)
                t.SetPositionAndRotation(pivot - rot * _gripAt, rot);
            }
        }

        void Release()
        {
            var p = _held;
            _held = null;
            QuickOver();
            if (_heavy)
            {
                DropRiders(_riders, true);
                Commit(p);
                return;
            }
            // light things drop and tumble, or fly if the hand was moving
            foreach (var c in _offColliders) if (c != null) c.enabled = true;
            // nobody throws a dumbbell far, or a cast-iron pan as far as a cushion
            float heft = Stuff.Mass(p, p.Bounds);
            StartFlight(p, Together.Wear.Wearables.Throw * Vector3.ClampMagnitude(_aiGentle ? Vector3.zero : _quickThrow ?? _handVelocity, _weight ? 2.5f : Mathf.Lerp(12f, 3.5f, Mathf.Clamp01((heft - 1f) / 11f))));
            if (!_weight && _flying != null && Together.Net.NetGame.Instance != null && Together.Net.NetGame.Instance.MyBody != null) Together.Net.NetGame.Instance.Threw(HeldRight, _flying.linearVelocity);      // (the arm goes on after it)
            _quickThrow = null;
            // let go mid-swing, it goes on turning the way it was swinging
            if (_flying != null && !_weight && _hang > 0.01f && _armLen > 0.01f)
            {
                Vector3 d = (_weightAt - (p.transform.position + p.transform.rotation * _gripAt)).normalized;
                _flying.angularVelocity = Vector3.ClampMagnitude(Vector3.Cross(d, _weightV) / _armLen * _hang, 12f);
            }
            _weight = _twoHands = false;
        }

        /// <summary>Tests: a thing let fall, taken in the hand, let go.</summary>
        public void TestDrop(Placed p) { StartFlight(p, Vector3.up); Carried = p; }
        public void TestHold(Placed p) { Take(p, p.transform.position, true, null); _testUsing = _testGrip = true; }
        public void TestLet() { _testUsing = _testGrip = false; if (_held != null) Release(); }

        /// <summary>Somebody has put this on: if my hand had it, or it was still falling from me or knocked by me, that is over,
        /// and I say nothing about where it is.</summary>
        public void LeaveBe(Placed p)
        {
            if (p == null) return; if (_quickWant == p) QuickOver(); if (_held == p) Unhand();
            void Still(Rigidbody rb, BoxCollider box) { if (box != null) { box.enabled = false; Destroy(box); } if (rb != null) { rb.isKinematic = true; Destroy(rb); } if (p.TryGetComponent<Knocker>(out var kn)) Destroy(kn); }
            if (_flying != null && _flying.GetComponent<Placed>() == p) { Still(_flying, _flyingBox); _flying = null; _flyingBox = null; foreach (var c in _offColliders) if (c != null) c.enabled = true; _offColliders.Clear(); DropRiders(_riders, true); }
            for (int i = _knocked.Count - 1; i >= 0; i--) if (_knocked[i].p == p) { var k = _knocked[i]; Still(k.rb, k.box); foreach (var c in k.off) if (c != null) c.enabled = true; DropRiders(k.riders, true); _knocked.RemoveAt(i); }
            if (Carried == p) Carried = null;
        }

        void StartFlight(Placed p, Vector3 velocity)
        {
            var cols = new List<Collider>();
            foreach (var c in p.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; cols.Add(c); }
            _offColliders.Clear();
            _offColliders.AddRange(cols);
            var b = p.Bounds;
            _flyingBox = p.gameObject.AddComponent<BoxCollider>();
            _flyingBox.center = p.transform.InverseTransformPoint(b.center);
            var s = p.transform.InverseTransformVector(b.size);
            _flyingBox.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            var cc = GetComponent<CharacterController>();
            if (cc != null) Physics.IgnoreCollision(_flyingBox, cc);
            _flying = p.gameObject.AddComponent<Rigidbody>();
            Stuff.Give(p, _flying, _flyingBox, b);      // (a cushion is light, flops and doesn't bounce; a pan is none of those)
            _flying.interpolation = RigidbodyInterpolation.Interpolate;
            _flying.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _flying.linearVelocity = velocity;
            _flyT = 0; _stillT = 0;
            p.gameObject.AddComponent<Knocker>().hands = this;
        }

        // ------------------------------------------------------------------ what a thrown thing hits

        /// <summary>On a thing in the air: tells the hands what it hits.</summary>
        class Knocker : MonoBehaviour
        {
            public Hands hands;
            void OnCollisionEnter(Collision c) { if (hands != null) hands.Hit(this, c); }
        }

        // Light things a thrown thing hits are knocked: they fall, slide and roll in their turn (and knock what they
        // hit), and where each comes to rest is where it now is, for everyone. Big furniture stands firm.
        class Knocked { public Placed p; public Rigidbody rb; public BoxCollider box; public Knocker knocker; public List<Collider> off = new List<Collider>(); public float t, still; public Vector3 from; public Quaternion fromRot; public List<(Placed p, Transform parent)> riders = new List<(Placed, Transform)>(); }
        readonly List<Knocked> _knocked = new List<Knocked>();
        float _thudAt;
        /// <summary>How many things thrown things have knocked over since the game began (tests read it).</summary>
        public int KnockedCount { get; private set; }

        void Hit(Knocker by, Collision c)
        {
            float speed = c.relativeVelocity.magnitude;
            if (speed > 0.8f && Time.time - _thudAt > 0.08f)
            {
                _thudAt = Time.time;
                // what it is made of decides the sound: a cushion whumps, a pan clangs, a plate clinks
                Stuff.Thud(by.GetComponent<Placed>(), c.collider.GetComponentInParent<Placed>(), c.contactCount > 0 ? c.GetContact(0).point : by.transform.position, speed);
            }
            if (speed < 1.2f) return;
            var other = c.collider.GetComponentInParent<Placed>();
            var mine = by.GetComponent<Placed>();
            var flyer = by.GetComponent<Rigidbody>();
            if (other == null || other == mine || flyer == null) return;
            var k = Knock(other, Vector3.zero, mine != null ? mine.key : "?");
            // it takes its share of the blow
            if (k != null) k.rb.linearVelocity = flyer.linearVelocity * (flyer.mass / (flyer.mass + k.rb.mass)) * 0.9f;
        }

        /// <summary>Sets a light thing loose, moving this fast: it falls, slides and rolls, and where it comes to rest is
        /// where it now is. Null: it stays where it is (too big, fixed to a wall, or somebody has it).</summary>
        Knocked Knock(Placed other, Vector3 velocity, string by)
        {
            if (_knocked.Count >= 12 || other == null || other == _held || other.GetComponent<Rigidbody>() != null || !other.isActiveAndEnabled) return null;
            var ob = other.Bounds;
            if (IsHeavy(ob) || (other.catalogueId ?? "").StartsWith("chess_") || !CanTake(other)) return null;
            if (Together.Games.Holder.CurrentPlaced == other || Together.Build.Ride.ByKey(other.key) != null) return null;
            // fixed to a wall or a ceiling (a picture, a wall shelf, a lamp overhead): nothing under it within a hand's width, so it stays
            if (!Physics.Raycast(ob.center, Vector3.down, ob.extents.y + 0.12f, ~0, QueryTriggerInteraction.Ignore)) return null;

            var k = new Knocked { p = other, from = other.transform.position, fromRot = other.transform.rotation };
            foreach (var col in other.GetComponentsInChildren<Collider>()) if (col.enabled) { col.enabled = false; k.off.Add(col); }
            k.box = other.gameObject.AddComponent<BoxCollider>();
            k.box.center = other.transform.InverseTransformPoint(ob.center);
            var s = other.transform.InverseTransformVector(ob.size);
            k.box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            var cc = GetComponent<CharacterController>();
            if (cc != null) Physics.IgnoreCollision(k.box, cc);
            k.rb = other.gameObject.AddComponent<Rigidbody>();
            Stuff.Give(other, k.rb, k.box, ob);
            k.rb.interpolation = RigidbodyInterpolation.Interpolate;
            k.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            k.rb.linearVelocity = velocity;
            k.knocker = other.gameObject.AddComponent<Knocker>(); k.knocker.hands = this;
            _knocked.Add(k);
            KnockedCount++;
            Debug.Log($"[Hands] {by} knocked {other.key} ({other.label})");
            return k;
        }

        void KnockedSettle()
        {
            for (int i = _knocked.Count - 1; i >= 0; i--)
            {
                var k = _knocked[i];
                if (k.p == null || k.rb == null) { _knocked.RemoveAt(i); continue; }
                k.t += Time.deltaTime;
                bool still = k.rb.linearVelocity.magnitude < 0.06f && k.rb.angularVelocity.magnitude < 0.15f;
                k.still = still ? k.still + Time.deltaTime : 0f;
                bool lost = k.rb.position.y < -15f && !World.SeaTown.OverBottom(k.rb.position);
                if (!lost && k.still < 0.3f && k.t < 6f) continue;
                Destroy(k.rb); Destroy(k.box); if (k.knocker != null) Destroy(k.knocker);
                foreach (var col in k.off) if (col != null) col.enabled = true;
                if (lost) k.p.transform.SetPositionAndRotation(k.from, k.fromRot);
                else if (Together.Build.Flush.Unbury(k.p)) Debug.Log($"[Hands] {k.p.key} had gone into the floor: brought back up");
                var carried = Carried == k.p ? null : Carried;
                Commit(k.p);
                DropRiders(k.riders, true);      // (a thrown bag's shopping lands with it)
                Carried = carried;      // (what is in the hand, or still in the air, is still that)
                _knocked.RemoveAt(i);
            }
        }

        void Fly()
        {
            KnockedSettle();
            if (_flying == null) return;
            _flyT += Time.deltaTime;
            var p = _flying.GetComponent<Placed>();
            // (gone into a floor on the way: straight back up onto it)
            if (p != null && Time.frameCount % 10 == 0 && Together.Build.Flush.Unbury(p))
            {
                var fv = _flying.linearVelocity; if (fv.y < 0) fv.y = 0; _flying.linearVelocity = fv;
                Debug.Log($"[Hands] {p.key} went into the floor in the air: brought back up");
            }
            bool still = _flying.linearVelocity.magnitude < 0.06f && _flying.angularVelocity.magnitude < 0.15f;
            _stillT = still ? _stillT + Time.deltaTime : 0f;
            bool lost = _flying.position.y < -15f && !World.SeaTown.OverBottom(_flying.position);
            if (!lost && _stillT < 0.3f && _flyT < 6f) return;
            Destroy(_flying);
            Destroy(_flyingBox);
            { var kn = p != null ? p.GetComponent<Knocker>() : null; if (kn != null) Destroy(kn); }
            _flying = null;
            _flyingBox = null;
            foreach (var c in _offColliders) if (c != null) c.enabled = true;
            _offColliders.Clear();
            if (p == null) { Carried = null; DropRiders(_riders, false); return; }
            if (lost) p.transform.SetPositionAndRotation(_grabPos, _grabRot);       // fell out of the world: back where it was
            else if (Together.Build.Flush.Unbury(p)) Debug.Log($"[Hands] {p.key} had gone into the floor: brought back up");
            Commit(p);
            DropRiders(_riders, true);      // (what was inside it landed with it)
        }

        /// <summary>Where it ended up becomes where it is, for everyone (and saved, like a build-mode move).</summary>
        void Commit(Placed p)
        {
            Carried = null;
            var net = Together.Net.NetGame.Instance;
            var s = new HouseLayout.State { key = p.key, id = p.catalogueId, present = true, pos = p.transform.position, rot = p.transform.rotation };
            if (net != null) net.SendHandPlace(s);
            else HouseLayout.Apply(s, true);
            Debug.Log($"[Hands] put {p.key} at {s.pos}");
        }

        /// <summary>Things resting on top of a big piece (a lamp on a table, books on a shelf) go with it.</summary>
        public static void TakeRiders(Placed p, List<(Placed p, Transform parent)> riders)
        {
            riders.Clear();
            var b = p.Bounds;
            foreach (var other in Placed.All.Values)
            {
                if (other == p || !other.gameObject.activeInHierarchy) continue;
                var ob = other.Bounds;
                var c = ob.center;
                bool above = ob.min.y >= b.min.y + 0.05f && ob.min.y <= b.max.y + 0.06f;
                bool over = c.x > b.min.x && c.x < b.max.x && c.z > b.min.z && c.z < b.max.z;
                if (!above || !over || ob.size.y > b.size.y * 1.5f) continue;
                riders.Add((other, other.transform.parent));
                other.transform.SetParent(p.transform, true);
            }
        }

        /// <summary>What is inside a light thing that holds things (the shopping in a paper bag, what is in a box or a
        /// basket: anything in one of its spaces) goes with it, in the hand and through the air. (A pan keeps its own
        /// contents.)</summary>
        public static void TakeContents(Placed p, List<(Placed p, Transform parent)> riders, List<Collider> off)
        {
            if (p == null || p.GetComponent<Together.Cooking.Vessel>() != null) return;
            foreach (var other in Inside(p))
            {
                if (other.transform.IsChildOf(p.transform)) continue;
                riders.Add((other, other.transform.parent));
                other.transform.SetParent(p.transform, true);
                foreach (var c in other.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; off.Add(c); }
            }
            if (riders.Count > 0) Debug.Log($"[Hands] {riders.Count} thing(s) inside {p.key} ({p.label}) go with it");
        }

        /// <summary>What is in a thing that holds things (in one of its spaces, or riding in it in a hand).</summary>
        public static List<Placed> Inside(Placed p)
        {
            var list = new List<Placed>();
            if (p == null) return list;
            var spaces = Supermarket.Spaces(p.gameObject);
            foreach (var other in Placed.All.Values)
            {
                if (other == null || other == p || !other.gameObject.activeInHierarchy) continue;
                if (other.transform.IsChildOf(p.transform)) { list.Add(other); continue; }
                if (spaces.Count == 0) continue;
                var l = p.transform.InverseTransformPoint(other.Bounds.center);
                foreach (var s in spaces) { var b = s.box; b.Expand(0.03f); if (b.Contains(l)) { list.Add(other); break; } }
            }
            return list;
        }

        /// <summary>This is about to be taken out of the house: what goes along with it in my hands stays behind.</summary>
        public void Leaving(Placed p) { Together.Cooking.Doing.Vanishing(p); if (p != null && Carried == p && _riders.Count > 0) DropRiders(_riders, true); }

        /// <summary>Lets riders go where they now are; commit: tell everyone where each one is now.</summary>
        public void DropRiders(List<(Placed p, Transform parent)> riders, bool commit)
        {
            foreach (var (r, parent) in riders)
            {
                if (r == null) continue;
                r.transform.SetParent(parent, true);
                if (commit) Commit(r);
            }
            riders.Clear();
        }

        // ------------------------------------------------------------------ slaps

        void TrySlap(Vector3 hand, Vector3 velocity, bool foot)
        {
            var net = Together.Net.NetGame.Instance;
            if (net == null) return;
            var people = new System.Collections.Generic.List<(byte id, Vector3 head, Vector3 feet)>();
            foreach (var other in net.Others) if (other != null) people.Add((other.id, other.HeadAnchor.position, other.transform.position));
            // the street's people can be slapped like anyone else
            foreach (var n in Together.Build.Npc.Bodies) people.Add((n.Id, n.Head.position, n.transform.position));
            foreach (var (id, head, feet) in people)
            {
                // the head, or anywhere on the body (a line from the hips to the neck)
                var hips = feet + Vector3.up * 0.9f;
                var neck = new Vector3(feet.x, head.y - 0.15f, feet.z);
                if (foot) hips = feet + Vector3.up * 0.25f;      // (a kick lands lower: the legs count)
                var nearest = hips + Vector3.Project(hand - hips, neck - hips);
                float t = Vector3.Dot(nearest - hips, neck - hips) / Mathf.Max((neck - hips).sqrMagnitude, 1e-4f);
                if (t < 0 || t > 1) nearest = t < 0 ? hips : neck;
                if ((hand - head).magnitude > 0.2f && (hand - nearest).magnitude > 0.24f) continue;
                _slapCooldown = 0.45f;
                net.Slap(id, velocity, foot);
                return;
            }
        }

        // ------------------------------------------------------------------ self-test (-tg-handtest), checked from the log

        bool _testUsing, _testGrip;

        System.Collections.IEnumerator SelfTest()
        {
            yield return new WaitForSeconds(10f);
            Together.Net.NetGame.AutoWalkPaused = true;      // this test stands the player where it needs her
            Placed light = null, heavy = null;
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                if (light == null && p.key.StartsWith("F:Radio_1")) light = p;
                if (p.label != null && IsHeavy(p.Bounds) && Mathf.Abs(p.Bounds.min.y) < 0.1f && p.Bounds.size.y > 0.4f && (heavy == null || Vol(p) < Vol(heavy))) heavy = p;      // the smallest big thing
            }
            Debug.Log($"[Hands] test: light {(light != null ? light.key : "none")}, heavy {(heavy != null ? heavy.key + " " + heavy.label : "none")}, avatar {(Together.Net.NetGame.Instance.MyBody != null ? "loaded, eyes at " + Together.Net.NetGame.Instance.MyBody.EyeHeight.ToString("0.00") + " m" : "none")}");
            // reach: in open space, the hand goes where it's sent (a few places in front, to the side, high and low)
            {
                _useRight = true; _useLeft = false; _testUsing = true;
                var body0 = Together.Net.NetGame.Instance.MyBody;
                foreach (var o in new[] { new Vector3(0.2f, -0.1f, 0.35f), new Vector3(0.4f, 0.2f, 0.2f), new Vector3(0.05f, -0.35f, 0.3f), new Vector3(0.25f, 0.45f, 0.15f) })
                {
                    _offset = o;
                    yield return new WaitForSeconds(0.8f);
                    var real0 = body0 != null ? body0.HandPosition(true) : null;
                    Debug.Log($"[Hands] test reach {o}: model hand {(real0.HasValue ? (real0.Value - Aim(rightLocal)).magnitude.ToString("0.000") + " m from the aim point" : "n/a")}");
                    if (body0 != null) { var rh = body0.rightHand; Debug.Log($"[Hands]   arm {rh.armLength:0.000} m, target {rh.targetDistance:0.000} m from the shoulder, elbow off by {rh.missMid:0.000}, wrist off by {rh.miss:0.000} right after reaching, weight {rh.weight:0.00}"); }
                }
                if (body0 != null)
                {
                    // fingers: resting (the animation's own), open in hands mode, closed by the grab; then as high as it goes
                    _testUsing = false;
                    yield return new WaitForSeconds(0.6f);
                    float resting = body0.FingerSpread(true);
                    _testUsing = true; _offset = new Vector3(0.2f, -0.1f, 0.35f);
                    yield return new WaitForSeconds(0.8f);
                    float open = body0.FingerSpread(true);
                    _testGrip = true;
                    yield return new WaitForSeconds(0.8f);
                    float closed = body0.FingerSpread(true);
                    _testGrip = false;
                    Debug.Log($"[Hands] test fingers (fingertip from wrist, in palm lengths): resting {resting:0.00}, hands mode open {open:0.00}, grab closed {closed:0.00}");
                    _offset = new Vector3(0.3f, 0.65f, 0.8f);
                    yield return new WaitForSeconds(1.0f);
                    Debug.Log($"[Hands] test reaching as high and far as it goes: body bent {body0.BendNow:0.0} degrees");
                    _offset = new Vector3(0.2f, -2.0f, 0.5f);
                    yield return new WaitForSeconds(1.2f);
                    yield return new WaitForSeconds(0.8f);
                    var palmLow = body0.HandPosition(true);
                    Debug.Log($"[Hands] test reaching to the floor: body bent {body0.BendNow:0.0} degrees, knees lowered the hips {body0.CrouchNow:0.00} m ({body0.LegsNow}), the hand is {(palmLow.HasValue ? palmLow.Value.y - transform.position.y : -1f):0.00} m above the floor");
                    _offset = new Vector3(0.2f, -0.1f, 0.35f);
                    yield return new WaitForSeconds(0.8f);
                }
                _useRight = false; _useLeft = true;
                yield return new WaitForSeconds(0.8f);
                var realL = body0 != null ? body0.HandPosition(false) : null;
                Debug.Log($"[Hands] test reach left hand: {(realL.HasValue ? (realL.Value - Aim(leftLocal)).magnitude.ToString("0.000") + " m from the aim point" : "n/a")}");
                _testUsing = false;
                yield return new WaitForSeconds(0.5f);
            }
            if (light != null)
            {
                var start = light.transform.position;
                yield return TestReach(light.Bounds.center, light.Bounds);
                _testGrip = true;
                yield return new WaitForSeconds(0.6f);
                Debug.Log($"[Hands] test: after closing on the radio, holding {(_held != null ? _held.key : "nothing")}");
                for (float t = 0; t < 0.5f; t += Time.deltaTime) { _offset.y += Time.deltaTime * 0.5f; yield return null; }
                Debug.Log($"[Hands] test: lifted the radio from {start} to {light.transform.position}");
                // a quick swing to the left, letting go halfway: a throw
                for (float t = 0; t < 0.2f; t += Time.deltaTime) { _offset.x -= Time.deltaTime * 4f; if (t > 0.1f) _testGrip = false; yield return null; }
                _testGrip = false;
                yield return new WaitForSeconds(5f);
                Debug.Log($"[Hands] test: thrown radio came to rest at {light.transform.position} ({(light.transform.position - start).magnitude:0.00} m from where it was), still flying {_flying != null}, rigidbody left on it {light.GetComponent<Rigidbody>() != null}");
            }
            if (heavy != null)
            {
                var start = heavy.transform.position;
                var b = heavy.Bounds;
                var eyes = Together.Net.NetGame.Instance.MyBody != null ? Together.Net.NetGame.Instance.MyBody.EyeHeight : 1.45f;
                float graspY = Mathf.Clamp(transform.position.y + eyes * 0.62f, b.min.y + 0.05f, b.max.y - 0.03f);      // about hand height, standing
                yield return TestReach(new Vector3(b.center.x, graspY, b.center.z), b);
                _testGrip = true;
                yield return new WaitForSeconds(0.6f);
                Debug.Log($"[Hands] test: after closing on the big thing, holding {(_held != null ? _held.key + (_heavy ? " (dragging)" : " (lifted)") : "nothing")}");
                for (float t = 0; t < 1.5f; t += Time.deltaTime) { _offset.z = Mathf.Max(0.08f, _offset.z - Time.deltaTime * 0.3f); yield return null; }
                _testGrip = false;
                yield return new WaitForSeconds(0.5f);
                Debug.Log($"[Hands] test: dragged it from {start} to {heavy.transform.position} ({(heavy.transform.position - start).magnitude:0.00} m)");
            }
            if (light != null)
            {
                // taken by one end and lifted: it should swing round to hang under the hand
                // (set in the air in front of me, where the hand can get to it: on its counter it is out of this test's reach)
                _testUsing = false;
                yield return new WaitForSeconds(0.4f);
                light.transform.position += transform.position + transform.forward * 0.42f + transform.right * 0.2f + Vector3.up * 1.15f - light.Bounds.center;
                Physics.SyncTransforms();
                _useRight = true; _useLeft = false; _testUsing = true;
                var b = light.Bounds;
                Vector3 along = Mathf.Abs(Vector3.Dot(transform.right, Vector3.right)) > 0.7f ? Vector3.right : Vector3.forward;      // (the end to my side)
                if (Vector3.Dot(along, transform.right) < 0) along = -along;
                Vector3 end = b.center + along * (Mathf.Abs(Vector3.Dot(along, b.extents)) * 0.92f);
                var body1 = Together.Net.NetGame.Instance.MyBody;
                _offset = (body1 != null ? body1.HandOffsetFor(end) : transform.InverseTransformPoint(end) - new Vector3(0, Shoulders, 0));
                yield return new WaitForSeconds(1.0f);
                { var real = body1 != null ? body1.HandPosition(true) : null; Debug.Log($"[Hands] test hang: the radio is {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m; hand {(real.HasValue ? (real.Value - end).magnitude.ToString("0.00") : "?")} m from its end"); }
                _testGrip = true;
                yield return new WaitForSeconds(0.6f);
                // (the hand closes on that end whether or not the arm got all the way there: this checks the hanging, not the reach)
                if (_held == null) TryGrab(end, true);
                bool got = _held == light;
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { _offset.y += Time.deltaTime * 0.5f; yield return null; }
                yield return new WaitForSeconds(2.5f);
                Vector3 pivot = light.transform.position + light.transform.rotation * _gripAt;
                float off = Vector3.Angle(light.Bounds.center - pivot, Vector3.down);
                Debug.Log($"[Hands] test hang: taken by its end {(got ? "yes" : "NO (holding " + (_held != null ? _held.key : "nothing") + ")")}; its middle is {_armLen:0.00} m from the hand, hangs {_hang:0.00} freely; it has turned {HangTurn:0} degrees and its middle is {off:0} degrees off straight down");
                _testGrip = false;
                yield return new WaitForSeconds(4f);
                Debug.Log($"[Hands] test hang: let go, it came to rest at {light.transform.position}, turned {Quaternion.Angle(light.transform.rotation, light.homeRotation):0} degrees from how it stood");

                // thrown at another small thing: that one is knocked
                _testUsing = false;
                yield return new WaitForSeconds(0.5f);
                Placed target = null; float best = float.MaxValue;
                foreach (var p in Placed.All.Values)
                {
                    if (p == null || p == light || !p.gameObject.activeInHierarchy || IsHeavy(p.Bounds) || !CanTake(p) || (p.catalogueId ?? "").StartsWith("chess_")) continue;
                    var pb = p.Bounds;
                    if (!Physics.Raycast(pb.center, Vector3.down, pb.extents.y + 0.12f, ~0, QueryTriggerInteraction.Ignore)) continue;      // (hung on a wall)
                    if (Physics.Raycast(pb.center, Vector3.right, pb.extents.x + 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;      // (room beside it to throw from)
                    float d = (pb.center - transform.position).sqrMagnitude;
                    if (d < best) { best = d; target = p; }
                }
                if (target == null) Debug.Log("[Hands] test knock: nothing small with room beside it to throw at");
                else
                {
                    var tb = target.Bounds; var was = target.transform.position; int before = KnockedCount;
                    _grabPos = light.transform.position; _grabRot = light.transform.rotation;
                    light.transform.position += tb.center + Vector3.right * (tb.extents.x + 0.6f) + Vector3.up * 0.05f - light.Bounds.center;
                    Physics.SyncTransforms();
                    StartFlight(light, Vector3.left * 5f);
                    Carried = light;
                    yield return new WaitForSeconds(7f);
                    Debug.Log($"[Hands] test knock: threw the radio at {target.key} ({target.label}): knocked {KnockedCount - before} thing(s); it moved {(target.transform.position - was).magnitude:0.00} m and turned {Quaternion.Angle(target.transform.rotation, target.homeRotation):0} degrees; still in the air {_knocked.Count}");
                }
            }
            // open furniture: a cube shelf from the catalogue gets its real shape, and a line into a cubby goes in
            {
                var at = transform.position + transform.forward * 1.5f;
                var shelf = HouseLayout.Spawn("cube_shelf", "P:test_shelf");
                if (shelf == null) Debug.Log("[Hands] test shelf: no cube_shelf in the catalog");
                else
                {
                    shelf.transform.position = at + Vector3.up * 30f;      // (out of everything's way)
                    Physics.SyncTransforms();
                    yield return null;
                    var sb = shelf.Bounds;
                    int n = 0, through = 0, boxes = shelf.GetComponentsInChildren<BoxCollider>().Length, meshes = shelf.GetComponentsInChildren<MeshCollider>().Length;
                    foreach (var axis in new[] { Vector3.forward, Vector3.back })
                        for (int i = 0; i < 7; i++)
                            for (int j = 0; j < 7; j++)
                            {
                                Vector3 from = sb.center + Vector3.right * sb.extents.x * ((i + 0.5f) / 7f * 2 - 1) * 0.9f + Vector3.up * sb.extents.y * ((j + 0.5f) / 7f * 2 - 1) * 0.9f - axis * (sb.extents.z + 0.3f);
                                n++;
                                float depth = sb.size.z;
                                if (!Physics.Raycast(from, axis, out var hit, depth + 0.6f, ~0, QueryTriggerInteraction.Ignore) || hit.distance > 0.3f + depth * 0.4f) through++;
                            }
                    Debug.Log($"[Hands] test shelf: cube_shelf {sb.size.x:0.00} x {sb.size.y:0.00} x {sb.size.z:0.00} m has {meshes} shaped collider(s) and {boxes} box(es); {through} of {n} lines from front and back go well into it");
                    Placed.All.Remove("P:test_shelf");
                    Destroy(shelf.gameObject);
                }
            }
            _testUsing = false;
            Debug.Log("[Hands] test finished");
        }

        static float Vol(Placed p) { var b = p.Bounds; return b.size.x * b.size.y * b.size.z; }

        /// <summary>Test: stand on open floor near a thing, facing it, and put the right hand on its nearest point.</summary>
        System.Collections.IEnumerator TestReach(Vector3 point, Bounds? around)
        {
            var cc = GetComponent<CharacterController>();
            Vector3 stand = point;
            string floorSeen = "not found";
            var box = around ?? new Bounds(point, Vector3.one * 0.2f);
            var dirs = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, new Vector3(1, 0, 1).normalized, new Vector3(-1, 0, 1).normalized, new Vector3(1, 0, -1).normalized, new Vector3(-1, 0, -1).normalized };
            bool found = false;
            foreach (float extra in new[] { 0.15f, 0.25f, 0.35f, 0.5f, 0.7f })
            {
                foreach (var dir in dirs)
                {
                    var c = box.center + new Vector3(dir.x * (box.extents.x + extra), 0, dir.z * (box.extents.z + extra));
                    if (!Physics.Raycast(new Vector3(c.x, box.max.y + 0.3f, c.z), Vector3.down, out var floor, 5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (floor.point.y > Mathf.Min(box.min.y + 0.3f, point.y - 0.5f)) continue;      // landed on furniture, not the floor
                    var feet = floor.point + Vector3.up * 0.05f;
                    if (Physics.CheckCapsule(feet + Vector3.up * 0.4f, feet + Vector3.up * 1.5f, 0.25f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    // (not from the other side of a wall)
                    var eyeAt = feet + Vector3.up * 1.4f; var seen = box.ClosestPoint(eyeAt);
                    if (Physics.Linecast(eyeAt, seen, out var between, ~0, QueryTriggerInteraction.Ignore) && Vector3.Distance(between.point, seen) > 0.25f) continue;
                    stand = feet;
                    floorSeen = floor.point.y.ToString("0.00");
                    found = true;
                    break;
                }
                if (found) break;
            }
            if (around.HasValue)       // aim at the nearest point of it, a little in from the edge
            {
                var near = around.Value.ClosestPoint(new Vector3(stand.x, point.y, stand.z));
                point = Vector3.MoveTowards(near, new Vector3(around.Value.center.x, point.y, around.Value.center.z), 0.06f);
            }
            Debug.Log($"[Hands] test: standing at {stand} (floor {floorSeen}) to reach {point}");
            if (cc != null) cc.enabled = false;
            transform.position = stand;
            var to = point - stand;
            to.y = 0;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _me.SetLook(yaw, 20f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);      // (with no mouse, as in a headless test, the walker doesn't turn itself)
            yield return null;
            if (cc != null) cc.enabled = true;
            _useRight = true; _useLeft = false;
            _testUsing = true;
            yield return null;
            var myBody = Together.Net.NetGame.Instance.MyBody;
            var asked = myBody != null ? myBody.HandOffsetFor(point) : transform.InverseTransformPoint(point) - new Vector3(0, Shoulders, 0);
            _offset = asked;
            yield return new WaitForSeconds(1.2f);
            var body = Together.Net.NetGame.Instance.MyBody;
            var real = body != null ? body.HandPosition(true) : null;
            string where = real.HasValue ? (real.Value - Aim(rightLocal)).magnitude.ToString("0.000") + " m from the aim point" : "not there (no avatar)";
            Debug.Log($"[Hands] test: aiming the hand at {point} (asked {asked}, kept {_offset} after limits); the model hand is {where}");
            if (body != null) { var rh = body.rightHand; Debug.Log($"[Hands]   solver: arm {rh.armLength:0.000} m, target {rh.targetDistance:0.000} m from the shoulder, palm off by {rh.miss:0.000}; palm to the thing {(real.HasValue ? (real.Value - point).magnitude.ToString("0.000") : "?")} m"); }
        }
    }
}
