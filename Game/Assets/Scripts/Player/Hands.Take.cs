using System.Collections.Generic;
using Together.Build;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>
    /// Picking things up the quick way. Look at a thing and press the pick-up control (R): the hand goes to it by
    /// itself (the body bends for something low) and closes on it; a thing a little way off comes to the hand. It is
    /// then carried in the hand, held out where you are looking, so turning the view moves it; the wheel brings it
    /// nearer or pushes it further. Press again to let go: looking at somewhere it could stand (a table, a shelf,
    /// inside a cupboard, the floor) the hand sets it down there, upright; otherwise it drops, or flies if the view was
    /// moving. The grab control throws it where you look. Holding the turn control lets the mouse turn it in the
    /// hand. Holding the hands control while carrying gives the hand back to the mouse, as before, until it is let
    /// go of. Big furniture is dragged the same way: it keeps its place in front of you as you walk and turn.
    /// Held like a key too: keep the control down, and letting go of it puts the thing down.
    /// </summary>
    public partial class Hands
    {
        /// <summary>How far away a thing can be taken from (it comes to the hand).</summary>
        public const float TakeReach = 3.0f;
        /// <summary>Big things are dragged only from where a hand can really be put on them.</summary>
        public const float DragReach = 1.7f;

        bool _quick;                // a pick-up is going on: reaching for it, or carrying it
        bool _quickClosed;          // the hand has shut on it
        bool _quickManual;          // the hands control is held meanwhile: the mouse moves the hand
        Placed _quickWant;          // reaching for this
        Vector3 _quickTouch;        // the point on it the hand goes to, in its own turned space (from its position)
        float _quickT, _quickLimit;
        Vector3 _quickAt;           // where the hand is being sent (world), eased
        float _quickDist = 0.5f, _quickLow = 0.12f;
        Vector3 _quickGripFromMid;  // from its middle to the point the hand has it by, in my space
        float _quickBegan;
        bool _quickKeyStill;        // the control has been down since it was taken
        bool _turned;               // it was turned in the hand: it is set down as it is, not stood upright
        Vector3? _quickThrow;
        Vector3 _dragRel;           // dragging: where the thing is, in my space
        Vector3 _boxC, _boxE;       // its box (middle and half size, metres) in its own turned space
        bool _setting; Vector3 _setPos; Quaternion _setRot; float _setT;
        bool _spotOk; Vector3 _spotPos; Quaternion _spotRot; Vector3 _spotAt;

        // what the pointer is on, that the pick-up control would take
        Placed _aimed; Vector3 _aimTouch; bool _aimFar, _aimHeavy;
        Placed _aimSized; bool _aimSizedHeavy;

        // tests: looking this way, pressing the control, turning the wheel
        Vector3? _testDir; bool _testPress, _testThrow; int _testWheel;

        /// <summary>For the tests: look this way (null: as the view looks), and press the control.</summary>
        public void TestAim(Vector3? dir, bool press) { _testDir = dir; _testPress = press; }

        /// <summary>Carrying something taken with the pick-up control.</summary>
        public bool QuickHolding => _quick && _quickClosed && _held != null;

        /// <summary>What the pick-up control would do now, for the pointer's label (null: nothing).</summary>
        public string TakeWord
        {
            get
            {
                if (_quick && _quickClosed && _held != null)
                    return _setting ? null : !_heavy && _spotOk ? "place" : "drop";
                if (!_quick && _held == null && World.Gather.Aimed is World.Wild.Spot wild) return World.Gather.Word(wild);
                if (_quick || _aimed == null || _aimFar) return null;
                return _aimHeavy ? "drag" : "take";
            }
        }

        /// <summary>The other controls worth knowing while carrying, for the pointer's label.</summary>
        public bool TakeCanThrow => QuickHolding && !_heavy && !_setting;

        void View(out Vector3 eye, out Vector3 dir)
        {
            eye = _me.EyePoint;
            dir = _testDir ?? (_me.head != null ? _me.head.forward : transform.forward);
        }

        bool LookRay(out RaycastHit hit, float range)
        {
            if (!_testDir.HasValue) return _me.LookingAt(out hit, range);
            hit = default;
            float nearest = float.MaxValue;
            foreach (var h in Physics.RaycastAll(_me.EyePoint, _testDir.Value, range, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= nearest) continue;
                nearest = h.distance; hit = h;
            }
            return hit.collider != null;
        }

        Together.Avatars.AvatarBody Body => Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.MyBody : null;

        /// <summary>About where my right shoulder is, standing straight (measured from the eyes, not from the bones:
        /// the bones move as the body bends to reach, and a limit taken from them would chase itself).</summary>
        Vector3 ShoulderPoint => _me.EyePoint - Vector3.up * 0.2f + transform.right * 0.16f;

        float ArmMetres
        {
            get
            {
                var b = Body;
                return b != null ? Mathf.Max(0.3f, (b.HandTargetWorld(Vector3.forward) - b.HandTargetWorld(Vector3.zero)).magnitude * Together.Avatars.AvatarBody.StandardArm) : 0.55f;
            }
        }

        /// <summary>The hand control position for a point in the world, within what an arm and a bent back can do.</summary>
        Vector3 OffsetFor(Vector3 world)
        {
            var b = Body;
            var o = b != null ? b.HandOffsetFor(world) : transform.InverseTransformPoint(world) - new Vector3(0, Shoulders, 0);
            return new Vector3(Mathf.Clamp(o.x, -0.6f, 0.9f), Mathf.Clamp(o.y, -2.0f, 0.8f), Mathf.Clamp(o.z, 0.05f, 1.1f));
        }

        static readonly Dictionary<int, bool> _fixed = new Dictionary<int, bool>();
        static readonly HashSet<string> FixedWords = new HashSet<string>
        {
            "bed", "sofa", "couch", "kitchen", "counter", "island", "worktop", "hatch", "wallcab", "fridge", "freezer", "cooker", "stove", "oven",
            "wardrobe", "sink", "bath", "bathtub", "toilet", "vanity", "shower", "piano", "fitted", "washer", "bookcase", "cabinet", "cupboard",
            "chest", "dresser", "pool", "sill", "fireplace", "stairs", "tv", "range", "icebox", "mangle",
        };

        /// <summary>Too big or too built-in for a hand to move at all (a bed, a sofa, a kitchen island, a wardrobe, the
        /// fridge): build mode moves those. Chairs, stools, tables and desks are dragged.</summary>
        public static bool Fixed(Placed p)
        {
            if (p == null) return false;
            int id = p.GetInstanceID();
            if (_fixed.TryGetValue(id, out bool known)) return known;
            var b = p.Bounds;
            bool big = b.size.x * b.size.y * b.size.z > 1.3f || Mathf.Max(b.size.x, b.size.y, b.size.z) > 1.95f;
            bool isFixed = false;
            if (IsHeavy(b))
            {
                var words = ((p.catalogueId ?? "") + " " + (p.key ?? "") + " " + (p.label ?? "") + " " + p.name).ToLowerInvariant().Split(' ', '_', ':', '-', '.', '~', '@');
                // a table, a desk, a chair, a stool is dragged whatever else it is called (a kitchen table, a bedside table)
                bool seatOrTable = false;
                bool pool = false;
                foreach (var word in words)
                {
                    if (word.EndsWith("table") || word.EndsWith("desk") || word.EndsWith("chair") || word.EndsWith("stool") || word == "bench" || word == "kotatsu") seatOrTable = true;
                    if (word == "pool") pool = true;
                }
                if (seatOrTable && !pool) isFixed = b.size.x * b.size.y * b.size.z > 4.5f || Mathf.Max(b.size.x, b.size.y, b.size.z) > 3.2f;
                else
                {
                    isFixed = big || p.GetComponentInChildren<Openable>() != null;
                    foreach (var word in words) if (FixedWords.Contains(word)) { isFixed = true; break; }
                }
                // hung on a wall or from the ceiling (a towel rail, a big picture, a hanging plant): nothing under it to slide on
                if (!isFixed && !Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), Vector3.down, 0.25f, ~0, QueryTriggerInteraction.Ignore)) isFixed = true;
                if ((p.catalogueId ?? "").StartsWith("chess_") || (p.catalogueId ?? "").StartsWith("delivery_crate") || (p.catalogueId ?? "").StartsWith("wheelie_bin")) isFixed = false;
            }
            _fixed[id] = isFixed;
            return isFixed;
        }

        static bool Tooled(Placed p) => p.GetComponentInParent<Together.Games.Tool>() != null || p.GetComponentInChildren<Together.Games.CueBall>() != null;

        Placed Takeable(Collider col)
        {
            if (col == null || col.transform.IsChildOf(transform)) return null;
            var p = col.GetComponentInParent<Placed>();
            if (p == null || !CanTake(p) || Tooled(p) || Fixed(p)) return null;      // (a cue, a gun, the cue ball: Use takes those)
            return p;
        }

        bool HeavyOne(Placed p)
        {
            if (p != _aimSized)
            {
                _aimSized = p;
                string id = p.catalogueId ?? "";
                bool weight = id.StartsWith("dumbbell_neoprene") || id.StartsWith("dumbbell_iron") || id.StartsWith("kettlebell") || id.StartsWith("barbell") || id.StartsWith("weight_plate");
                _aimSizedHeavy = !weight && (!Together.Wear.Wearables.Strong && IsHeavy(p.Bounds) || id.StartsWith("chess_") || id.StartsWith("delivery_crate") || id.StartsWith("wheelie_bin"));
            }
            return _aimSizedHeavy;
        }

        /// <summary>What I am looking at that the pick-up control would take, and the point on it my hand would go to.</summary>
        void FindAim()
        {
            _aimed = null; _aimFar = false; _aimHeavy = false;
            if (!LookRay(out var hit, TakeReach)) return;
            var p = Takeable(hit.collider);
            if (p != null && BagOf(p) is Placed bagHeld && CanTake(bagHeld)) p = bagHeld;      // (a hand on shopping in a bag takes the bag)
            Vector3 touch = hit.point;
            if (p == null || HeavyOne(p))
            {
                // looking at the table right beside the knife: it is the knife that is meant
                Placed small = null; float smallest = float.MaxValue;
                foreach (var col in Physics.OverlapSphere(hit.point, 0.09f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var q = Takeable(col);
                    if (q == null || q == p || q == small) continue;
                    var qb = q.Bounds;
                    if (IsHeavy(qb)) continue;
                    float size = qb.size.x * qb.size.y * qb.size.z;
                    if (size < smallest) { smallest = size; small = q; touch = qb.ClosestPoint(hit.point); }
                }
                if (small != null) p = small; else touch = hit.point;
            }
            if (p == null) return;
            _aimed = p;
            _aimTouch = touch;
            _aimHeavy = HeavyOne(p);
            _aimFar = _aimHeavy && (touch - _me.EyePoint).magnitude > DragReach;
        }

        /// <summary>Something ripe, or lying there to be taken, out in the land (World/Gather.cs): what I look at, if nothing nearer is in the way.</summary>
        World.Wild.Spot? FindWild()
        {
            if (World.Gather.One == null) return null; Vector3 from, dir; if (_testDir.HasValue) { from = _me.EyePoint; dir = _testDir.Value; } else { if (_me.head == null || _me.Cine) return null; from = _me.head.position; dir = _me.head.forward; }
            float near = 60f; if (LookRay(out var hit, TakeReach + 1f)) near = Vector3.Dot(hit.point - from, dir); var w = World.Gather.Pointed(from, dir, _me.EyePoint, near); if (w == null || _aimed == null) return w;
            // (a thing of somebody's right there is meant before the bush behind it)
            return Vector3.Dot(_aimTouch - from, dir) < Vector3.Dot(w.Value.at - from, dir) - 0.05f || hit.collider != null && hit.collider.GetComponentInParent<Placed>() == _aimed ? null : w;
        }
        readonly List<Renderer> _wildLit = new List<Renderer>(); GameObject _wildOn;
        /// <summary>What simply lies there, lit a little (as Glow does for things of the house).</summary>
        void GlowWild(GameObject go)
        {
            if (go == _wildOn) return; foreach (var r in _wildLit) if (r != null) r.SetPropertyBlock(null); _wildLit.Clear(); _wildOn = go; if (go == null) return; if (_glowBlock == null) _glowBlock = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(Emission)) continue; _glowBlock.Clear(); _glowBlock.SetColor(Emission, r.sharedMaterial.GetColor(Emission) + GlowAdd); r.SetPropertyBlock(_glowBlock); _wildLit.Add(r); }
        }

        // ------------------------------------------------------------------ each frame, before the hands are placed

        /// <summary>Runs the pick-up. Gives the point in the world the right hand is sent to (null: not mine to say).</summary>
        Vector3? QuickStep(bool using_)
        {
            bool mine = !_me.aiDriven;
            bool testing = _testDir.HasValue;
            bool can = mine && !BuildMode.Active && !FirstPersonController.PointerMode && Together.Games.Holder.Current == null;
            bool down = (can && Controls.Down("take")) || _testPress;
            bool held = can && Controls.Held("take");
            _testPress = false;
            float dt = Time.deltaTime;

            if (!_quick)
            {
                FirstPersonController.LookFrozen = false;
                bool looking = can && !using_ && _held == null && !_aiPose
                    && (testing || (Cursor.lockState == CursorLockMode.Locked && !_me.inputCaptured && !Controls.Suspended));
                if (looking) FindAim(); else _aimed = null;
                var wild = looking ? FindWild() : null; World.Gather.Aimed = wild; if (wild != null) { _aimed = null; GlowWild(World.Gather.LyingOne(wild.Value)); } else GlowWild(null);
                Glow(_aimed != null && !_aimFar ? _aimed : null);
                Mark(false);
                if (down && wild != null)
                {
                    // picked: from now on it is a thing like any other, and the hand closes on it
                    GlowWild(null); World.Gather.Aimed = null; var picked = World.Gather.Pick(wild.Value); if (picked == null) return null; Physics.SyncTransforms(); Begin(picked, picked.Bounds.center);
                }
                else { if (!down || _aimed == null || _aimFar) return null; Begin(_aimed, _aimTouch); }
            }
            Glow(null);
            _aimed = null;

            // ---- reaching for it
            if (!_quickClosed)
            {
                var net = Together.Net.NetGame.Instance;
                if (_quickWant == null || (net != null && net.HeldByOther(_quickWant.key)) || BuildMode.Active) { QuickOver(); return null; }
                _quickT += dt;
                if (!held) _quickKeyStill = false;      // a tap: it stays in the hand until the control is pressed again
                var touch = _quickWant.transform.position + _quickWant.transform.rotation * _quickTouch;
                Ease(Within(touch, 0.45f), 4.8f, 1f);
                _offset = OffsetFor(_quickAt);
                return _quickAt;
            }

            // ---- carrying it
            if (_held == null) { QuickOver(); return null; }
            bool wasManual = _quickManual;
            _quickManual = using_;
            if (_quickManual && !wasManual && _heavy) { _dragOffset = _held.transform.position - _lastHand; _dragOffset.y = 0; }
            if (!_quickManual && wasManual)
            {
                EaseFrom(_lastHand);
                if (_heavy) _dragRel = transform.InverseTransformPoint(_held.transform.position);
            }

            bool letGo = false;
            if (_quickKeyStill && !held)
            {
                _quickKeyStill = false;
                if (Time.time - _quickBegan > 0.45f) letGo = true;      // held like a key: letting go of it puts the thing down
            }
            else if (down && Time.time - _quickBegan > 0.12f) letGo = true;
            if (BuildMode.Active) letGo = true;

            var mouse = Mouse.current;
            bool turning = can && !_quickManual && !_setting && Controls.Held("turn_held");
            FirstPersonController.LookFrozen = turning;
            if (turning && mouse != null) Turn(mouse.delta.ReadValue() * 0.3f);

            if (!_quickManual && !_setting)
            {
                float wheel = mouse != null && can && !Controls.Suspended ? mouse.scroll.ReadValue().y : 0f;
                int steps = (Mathf.Abs(wheel) > 0.01f ? (int)Mathf.Sign(wheel) : 0) + _testWheel;
                _testWheel = 0;
                if (steps != 0)
                {
                    if (_heavy)
                    {
                        var flat = new Vector3(_dragRel.x, 0, _dragRel.z);
                        float len = Mathf.Clamp(flat.magnitude + steps * 0.06f, 0.45f, DragReach + 0.4f);
                        if (flat.sqrMagnitude > 1e-4f) { flat = flat.normalized * len; _dragRel = new Vector3(flat.x, _dragRel.y, flat.z); }
                    }
                    else _quickDist = Mathf.Clamp(_quickDist + steps * 0.05f, 0.28f, 1.0f);
                }
                if (!_heavy && ((can && Controls.Down("grab")) || _testThrow))
                {
                    View(out _, out var dir);
                    _quickThrow = dir * (_weight ? 2.5f : 7.5f) + Vector3.up * 1.2f;
                    _testThrow = false;
                    _quickClosed = false;      // (the hand opens: Release sends it off)
                    Mark(false);
                    return _quickAt;
                }
            }

            // setting it down: the hand takes it to the spot, then leaves it standing there
            if (_setting)
            {
                _setT += dt;
                var grip = _setPos + _setRot * (_weight ? _gripLocal : _gripAt);
                Ease(grip, 4.2f, 1f);
                _offset = OffsetFor(_quickAt);
                if (_setT > 0.55f || (_setT > 0.12f && Vector3.Distance(_lastHand, grip) < 0.015f)) SetDown();
                Mark(false);
                return _quick ? _quickAt : (Vector3?)null;
            }

            _spotOk = !_heavy && !_quickManual && Spot(out _spotPos, out _spotRot, out _spotAt);
            Mark(_spotOk);
            if (letGo)
            {
                if (_spotOk) { _setting = true; _setT = 0; _setPos = _spotPos; _setRot = _spotRot; }
                else { _quickClosed = false; Mark(false); }      // dropped (or thrown, if the hand was moving)
            }
            if (_quickManual) return null;

            Vector3 want;
            if (_heavy) want = Within(_held.transform.position + _held.transform.rotation * _quickTouch, 0.3f);
            else
            {
                View(out var eye, out var dir);
                float radius = Mathf.Min(0.14f, Mathf.Max(_boxE.x, _boxE.y, _boxE.z));
                float dist = _quickDist;
                // not through a wall or a shut door: it stops short of whatever is in the way
                foreach (var h in Physics.SphereCastAll(eye, radius, dir, _quickDist + radius, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(transform) || h.distance <= 0f) continue;
                    dist = Mathf.Min(dist, Mathf.Max(0.22f, h.distance - 0.02f));
                }
                var side = Vector3.Cross(Vector3.up, dir);
                var up = side.sqrMagnitude > 1e-6f ? Vector3.Cross(dir, side.normalized) : Vector3.up;
                var mid = eye + dir * dist - up * _quickLow;
                want = Within(mid + transform.TransformDirection(_quickGripFromMid), 0.25f);
            }
            // (it passes by a little as I swing round and settles, as a thing does that weighs something)
            Ease(want, 4.2f, 0.82f);
            _offset = OffsetFor(_quickAt);
            return _quickAt;
        }

        /// <summary>That point, or as near to it as my arm (and a lean of this much more) gets.</summary>
        Vector3 Within(Vector3 world, float lean)
        {
            var s = ShoulderPoint;
            var d = world - s;
            // (downwards the back and the knees do the rest: the floor is in reach)
            float max = ArmMetres + lean + Mathf.Clamp01(-d.y / 1.2f) * 0.9f;
            return d.magnitude > max ? s + d.normalized * max : world;
        }

        void Begin(Placed p, Vector3 touch)
        {
            _quick = true; _quickClosed = false; _quickManual = false; _setting = false; _turned = false; _spotOk = false;
            _quickThrow = null;
            FlightOn();
            _quickWant = p;
            _quickTouch = Quaternion.Inverse(p.transform.rotation) * (touch - p.transform.position);
            _quickT = 0;
            // within reach, the hand goes all the way to it first; further off, the hand goes out and it comes over
            bool near = (touch - ShoulderPoint).magnitude < ArmMetres + 0.5f || touch.y < transform.position.y + 0.5f && (touch - _me.EyePoint).magnitude < DragReach;
            _quickLimit = near ? 0.45f : 0.28f;
            _useRight = true; _useLeft = false;
            var b = Body;
            var hand = b != null ? b.HandPosition(true) : null;
            EaseFrom(hand ?? Aim(new Vector3(0.2f, -0.45f, 0.15f)));
            var toMid = p.Bounds.center - touch; _toMid = transform.InverseTransformDirection(toMid.sqrMagnitude > 1e-6f ? toMid.normalized : Vector3.down);
            _quickBegan = Time.time;
            _quickKeyStill = true;
            Debug.Log($"[Take] reaching for {p.key} ({p.label}), {(touch - _me.EyePoint).magnitude:0.00} m away{(near ? "" : " (it comes to the hand)")}");
        }

        /// <summary>Something I threw is still in the air and my hand is wanted again: it flies on by itself, and where
        /// it comes to rest is told to everyone then (as with things it knocks over).</summary>
        void FlightOn()
        {
            if (_flying == null) return;
            var p = _flying.GetComponent<Placed>();
            if (p != null)
            {
                var k = new Knocked { p = p, rb = _flying, box = _flyingBox, knocker = p.GetComponent<Knocker>(), from = _grabPos, fromRot = _grabRot };
                k.off.AddRange(_offColliders);
                k.riders.AddRange(_riders); _riders.Clear();      // (what is inside it flies on with it)
                _knocked.Add(k);
            }
            _flying = null; _flyingBox = null;
            _offColliders.Clear();
            Carried = null;
        }

        /// <summary>Once the hand is placed this frame: has it got there? Then it closes on the thing.</summary>
        void QuickHand(Vector3 hand)
        {
            if (!_quick || _quickClosed) return;
            if (_quickWant == null) { QuickOver(); return; }
            var touch = _quickWant.transform.position + _quickWant.transform.rotation * _quickTouch;
            if (Vector3.Distance(hand, touch) > 0.1f && _quickT < _quickLimit) return;
            var p = _quickWant;
            Take(p, hand, true, touch);
            if (_held != p) { QuickOver(); return; }
            _quickClosed = true;
            _quickWant = null;
            var me = transform;
            var bounds = p.Bounds;
            _gapTime = 0.22f + Vector3.Distance(hand, touch) * 0.14f;
            Box(p, out _boxC, out _boxE);
            if (_weight) _quickGripFromMid = Vector3.zero;
            else
            {
                _hang = 0;      // held firm, as it stood: it goes back down the way it came up
                _quickGripFromMid = me.InverseTransformDirection(p.transform.position + p.transform.rotation * _gripAt - bounds.center);
            }
            float big = Mathf.Max(bounds.extents.x, bounds.extents.z);
            _quickDist = Mathf.Clamp(0.42f + big * 0.7f, 0.4f, 0.8f);
            _quickLow = 0.05f + Mathf.Min(bounds.extents.y, 0.3f);
            _dragRel = me.InverseTransformPoint(p.transform.position);
            if (_twoHands) { _useRight = _useLeft = true; }
            if (!_tipped && !_me.aiDriven && !_testDir.HasValue)
            {
                _tipped = true;
                string K(string id) => Controls.Describe(Controls.Get(id)[0]);
                Together.UI.Toasts.Tell("hand", _heavy ? "Dragging it" : "In your hand",
                    _heavy ? $"It follows as you walk and turn. The wheel pushes it away or pulls it in, hold {K("turn_held")} and move the mouse to turn it, {K("take")} lets go."
                           : $"It follows where you look. {K("take")} sets it down where the outline shows, {K("grab")} throws it, the wheel brings it nearer or further, hold {K("turn_held")} to turn it. Hold {K("hands")} to move the hand yourself.",
                    "take-tip", 11f);
            }
        }
        bool _tipped;

        /// <summary>The pick-up is over (let go, set down, lost): the hand is its own again.</summary>
        void QuickOver()
        {
            _quick = _quickClosed = _quickManual = _setting = _spotOk = false;
            _quickWant = null;
            FirstPersonController.LookFrozen = false;
            Mark(false);
        }

        /// <summary>The mouse turns the thing in the hand (about its middle); furniture turns on the floor.</summary>
        void Turn(Vector2 by)
        {
            if (_held == null || by.sqrMagnitude < 1e-6f) return;
            _both = false;      // (turned about in one hand)
            if (_heavy)
            {
                var b = _held.Bounds;
                _held.transform.RotateAround(b.center, Vector3.up, by.x);
                _dragRel = transform.InverseTransformPoint(_held.transform.position);
                return;
            }
            var q = Quaternion.AngleAxis(by.x, Vector3.up) * Quaternion.AngleAxis(by.y, Vector3.right);      // in my space
            _holdRot = q * _holdRot;
            _armRest = q * _armRest;
            _quickGripFromMid = q * _quickGripFromMid;
            if (Mathf.Abs(by.y) > 0.01f) _turned = true;      // (turned round on the spot it still stands upright; tipped, it is left as tipped)
        }

        // ------------------------------------------------------------------ setting down

        /// <summary>A thing's box in its own turned space: its middle from its position, and its half size, in metres.</summary>
        static void Box(Placed p, out Vector3 centre, out Vector3 half)
        {
            var frame = Matrix4x4.TRS(p.transform.position, p.transform.rotation, Vector3.one).inverse;
            bool any = false;
            var b = new Bounds();
            void Add(Matrix4x4 toWorld, Bounds local)
            {
                var m = frame * toWorld;
                for (int i = 0; i < 8; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var at = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(at, Vector3.zero); any = true; } else b.Encapsulate(at);
                }
            }
            foreach (var r in p.GetComponentsInChildren<Renderer>())
            {
                if (r is SkinnedMeshRenderer skin) { Add(skin.transform.localToWorldMatrix, skin.localBounds); continue; }
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) Add(r.transform.localToWorldMatrix, mf.sharedMesh.bounds);
            }
            if (!any)
            {
                var w = p.Bounds;
                centre = Quaternion.Inverse(p.transform.rotation) * (w.center - p.transform.position);
                half = w.extents;
                return;
            }
            centre = b.center; half = b.extents;
        }

        /// <summary>Am I looking at somewhere the thing in my hand could stand, that my hand can get to? Where it would
        /// then be (its position and turn), and the point on the surface under its middle.</summary>
        bool Spot(out Vector3 pos, out Quaternion rot, out Vector3 at)
        {
            pos = default; rot = Quaternion.identity; at = default;
            if (_held == null) return false;
            if (!LookRay(out var hit, TakeReach) || hit.normal.y < 0.7f) return false;
            if (hit.collider.GetComponentInParent<Together.Net.RemotePlayer>() != null) return false;
            at = hit.point;
            var s = ShoulderPoint;
            var flat = at - s; flat.y = 0;
            if (flat.magnitude > ArmMetres + 0.6f || at.y > s.y + ArmMetres * 0.9f) return false;
            var t = _held.transform;
            Vector3 centre, half;
            if (_turned)
            {
                // left as it is turned: its lowest point comes to rest on the spot
                rot = t.rotation;
                var w = _held.Bounds;
                half = w.extents;
                centre = new Vector3(at.x, at.y + half.y + 0.002f, at.z);
                pos = t.position + (centre - w.center);
                if (Blocked(centre, half, Quaternion.identity)) return false;
                _markSize = new Vector2(half.x, half.z); _markRot = Quaternion.identity;
                return true;
            }
            rot = Quaternion.Euler(0, t.eulerAngles.y, 0);
            half = _boxE;
            _markSize = new Vector2(half.x, half.z); _markRot = rot;
            // right where I look; or, if a wall or a neighbour is in the way there, a little nearer to me on the same surface
            var towards = -flat.normalized;
            for (int i = 0; i <= 5; i++)
            {
                var on = at + towards * (i * 0.04f);
                if (i > 0 && (!Physics.Raycast(on + Vector3.up * 0.05f, Vector3.down, out var under, 0.09f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(under.point.y - at.y) > 0.015f)) break;
                centre = new Vector3(on.x, at.y + half.y + 0.002f, on.z);
                if (Blocked(centre, half, rot)) continue;
                pos = centre - rot * _boxC;
                at = new Vector3(on.x, at.y, on.z);
                return true;
            }
            return false;
        }

        static readonly Collider[] _overlap = new Collider[24];
        bool Blocked(Vector3 centre, Vector3 half, Quaternion rot)
        {
            // (a little smaller than it is, and clear of the surface it stands on: touching a neighbour is not being in it)
            var h = new Vector3(Mathf.Max(0.004f, half.x * 0.86f), Mathf.Max(0.004f, half.y - 0.012f), Mathf.Max(0.004f, half.z * 0.86f));
            int n = Physics.OverlapBoxNonAlloc(centre + Vector3.up * 0.012f, h, _overlap, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _overlap[i];
                if (c == null || c.transform.IsChildOf(transform) || (_held != null && c.transform.IsChildOf(_held.transform))) continue;
                return true;
            }
            return false;
        }

        void SetDown()
        {
            var p = _held;
            if (p == null) { QuickOver(); return; }
            _held = null;
            _weight = _twoHands = false;
            foreach (var c in _offColliders) if (c != null) c.enabled = true;
            p.transform.SetPositionAndRotation(_setPos, _setRot);
            Physics.SyncTransforms();
            QuickOver();
            Commit(p);
            DropRiders(_riders, true);      // (what is inside it is set down in it)
            var b = p.Bounds;
            var foot = new Vector3(b.center.x, b.min.y, b.center.z);
            Placed onto = Physics.Raycast(foot + Vector3.up * 0.03f, Vector3.down, out var under, 0.1f, ~0, QueryTriggerInteraction.Ignore) ? under.collider.GetComponentInParent<Placed>() : null;
            Stuff.Thud(p, onto == p ? null : onto, foot, 1.3f);      // set down, not dropped: quietly
        }

        // ------------------------------------------------------------------ the outline where it will stand

        Transform _mark; Mesh _markMesh; Vector2 _markSize, _markBuilt; Quaternion _markRot = Quaternion.identity;

        void Mark(bool on)
        {
            if (!on) { if (_mark != null && _mark.gameObject.activeSelf) _mark.gameObject.SetActive(false); return; }
            if (_mark == null)
            {
                var go = new GameObject("Put-down outline");
                _mark = go.transform;
                _markMesh = new Mesh { name = "outline" };
                _markMesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = _markMesh;
                var r = go.AddComponent<MeshRenderer>();
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "put-down outline" };
                m.SetColor("_BaseColor", new Color(1f, 0.62f, 0.84f));
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            if ((_markSize - _markBuilt).sqrMagnitude > 0.00004f) { Outline(_markMesh, _markSize.x, _markSize.y); _markBuilt = _markSize; }
            if (!_mark.gameObject.activeSelf) _mark.gameObject.SetActive(true);
            _mark.SetPositionAndRotation(_spotAt + Vector3.up * 0.004f, _markRot);
        }

        /// <summary>A thin line round a rectangle with rounded corners, lying flat: where the thing's foot will be.</summary>
        static void Outline(Mesh mesh, float hx, float hz)
        {
            hx += 0.012f; hz += 0.012f;
            float r = Mathf.Min(0.03f, Mathf.Min(hx, hz) * 0.6f), w = Mathf.Clamp(Mathf.Min(hx, hz) * 0.12f, 0.004f, 0.009f);
            var v = new List<Vector3>(); var tri = new List<int>();
            const int per = 6;
            for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 3 ? 1 : -1, sz = c < 2 ? 1 : -1;
                var corner = new Vector3(sx * (hx - r), 0, sz * (hz - r));
                for (int i = 0; i <= per; i++)
                {
                    float a = (c * 90f + i * 90f / per) * Mathf.Deg2Rad;
                    // quarter turns in order round the rectangle: +x+z, -x+z, -x-z, +x-z
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(corner + d * r);
                    v.Add(corner + d * (r - w));
                }
            }
            int n = v.Count / 2;
            for (int i = 0; i < n; i++)
            {
                int a = i * 2, b = ((i + 1) % n) * 2;
                tri.Add(a); tri.Add(b); tri.Add(a + 1);
                tri.Add(b); tri.Add(b + 1); tri.Add(a + 1);
                tri.Add(a); tri.Add(a + 1); tri.Add(b);      // (seen from above and from below)
                tri.Add(b); tri.Add(a + 1); tri.Add(b + 1);
            }
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
        }

        // ------------------------------------------------------------------ the thing the pointer is on, lit a little

        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly Color GlowAdd = new Color(0.16f, 0.07f, 0.12f);
        static MaterialPropertyBlock _glowBlock;
        Placed _glowOn;
        readonly List<(Renderer r, Color was)> _glowed = new List<(Renderer, Color)>();

        void Glow(Placed p)
        {
            if (p == _glowOn) return;
            if (_glowBlock == null) _glowBlock = new MaterialPropertyBlock();
            // (what was there is put back by writing the old value, never by clearing: other things keep colours in these)
            foreach (var (r, was) in _glowed)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_glowBlock);
                _glowBlock.SetColor(Emission, was);
                r.SetPropertyBlock(_glowBlock);
            }
            _glowed.Clear();
            _glowOn = p;
            if (p == null) return;
            foreach (var r in p.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                if (mats.Length == 0 || mats[0] == null || !mats[0].HasProperty(Emission)) continue;
                Color own = mats[0].GetColor(Emission);
                bool mixed = false;      // (a lamp's shade and its stand glow differently: left alone)
                for (int i = 1; i < mats.Length; i++) if (mats[i] != null && mats[i].HasProperty(Emission) && mats[i].GetColor(Emission) != own) mixed = true;
                if (mixed) continue;
                r.GetPropertyBlock(_glowBlock);
                Color was = _glowBlock.HasColor(Emission) ? _glowBlock.GetColor(Emission) : own;
                _glowBlock.SetColor(Emission, was + GlowAdd);
                r.SetPropertyBlock(_glowBlock);
                _glowed.Add((r, was));
            }
        }

        void OnDisable()
        {
            Glow(null);
            Mark(false);
            FirstPersonController.LookFrozen = false;
        }

        // ------------------------------------------------------------------ self-test (-tg-taketest), checked from the log

        System.Collections.IEnumerator TakeTest()
        {
            yield return new WaitForSeconds(10f);
            Together.Net.NetGame.AutoWalkPaused = true;      // this test stands the player where it needs her
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[Take] test {(ok ? "ok" : "WRONG")}: {what}"); }
            Placed light = null, heavy = null;
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                if (light == null && p.key.StartsWith("F:Radio_1")) light = p;
                if (p.label != null && IsHeavy(p.Bounds) && !Fixed(p) && Mathf.Abs(p.Bounds.min.y) < 0.1f && p.Bounds.size.y > 0.4f && (heavy == null || Vol(p) < Vol(heavy))) heavy = p;
            }
            var body = Body;
            var cc = GetComponent<CharacterController>();
            Debug.Log($"[Take] test: light {(light != null ? light.key : "none")}, heavy {(heavy != null ? heavy.key + " " + heavy.label : "none")}, avatar {(body != null ? "loaded" : "none")}, arm {ArmMetres:0.00} m");
            Vector3 Hand() => (body != null ? body.HandPosition(true) : null) ?? Aim(rightLocal);
            Vector3 Mid(Placed p) => p.Bounds.center;

            if (light != null)
            {
                var b0 = light.Bounds;
                var home = new Vector3(b0.center.x, b0.min.y, b0.center.z);
                var homePos = light.transform.position;
                yield return TestReach(b0.center, b0);
                _testUsing = false;
                yield return new WaitForSeconds(0.5f);

                // looking at it: the pointer has it
                _testDir = (b0.center - _me.EyePoint).normalized;
                yield return null; yield return null;
                Check(_aimed == light && !_aimHeavy, $"looking at the radio from {(b0.center - _me.EyePoint).magnitude:0.00} m: the pointer says \"{TakeWord}\"");
                { int nFixed = 0, nDrag = 0; var fixedNames = new List<string>(); var dragNames = new List<string>();
                  foreach (var q in Placed.All.Values) { if (q == null || !q.gameObject.activeInHierarchy || !IsHeavy(q.Bounds)) continue; if (Fixed(q)) { nFixed++; if (fixedNames.Count < 400) fixedNames.Add(q.label ?? q.key); } else { nDrag++; dragNames.Add(q.label ?? q.key); } }
                  Debug.Log($"[Take] test: big things a hand cannot move ({nFixed}): {string.Join(", ", new HashSet<string>(fixedNames))}");
                  Debug.Log($"[Take] test: big things that can be dragged ({nDrag}): {string.Join(", ", new HashSet<string>(dragNames))}"); }

                // the control: the hand goes to it and closes
                _testPress = true;
                yield return new WaitForSeconds(1.6f);
                View(out var eye, out var dir);
                Vector3 gripAt = light.transform.position + light.transform.rotation * _gripAt;
                Check(_held == light && QuickHolding, $"picked up: holding {(_held != null ? _held.key : "nothing")}, hand closed {grip:0.00}");
                Check(Vector3.Distance(Hand(), gripAt) < 0.07f, $"it is in the hand: the palm is {Vector3.Distance(Hand(), gripAt):0.000} m from where it has it");
                Check(Vector3.Angle(Mid(light) - eye, dir) < 25f, $"held out where I look: {Vector3.Angle(Mid(light) - eye, dir):0} degrees off the view, {Vector3.Distance(Mid(light), eye):0.00} m from the eyes");
                Check(Quaternion.Angle(light.transform.rotation, Quaternion.Euler(0, light.transform.eulerAngles.y, 0)) < 2f, "it is still upright in the hand");

                // the view turns: it follows
                var dir0 = dir;
                _testDir = Quaternion.AngleAxis(35f, Vector3.up) * new Vector3(dir0.x, 0, dir0.z).normalized;
                yield return new WaitForSeconds(1.0f);
                View(out eye, out dir);
                gripAt = light.transform.position + light.transform.rotation * _gripAt;
                Check(Vector3.Angle(Mid(light) - eye, dir) < 30f && Vector3.Distance(Hand(), gripAt) < 0.07f, $"view turned 35 degrees: it is {Vector3.Angle(Mid(light) - eye, dir):0} degrees off the view, palm {Vector3.Distance(Hand(), gripAt):0.000} m from it");

                // the wheel: further, then nearer
                // (a short arm may already be at its full stretch, so nearer first)
                float d0 = Vector3.Distance(Mid(light), eye);
                _testWheel = -4;
                yield return new WaitForSeconds(0.7f);
                float d1 = Vector3.Distance(Mid(light), eye);
                _testWheel = 3;
                yield return new WaitForSeconds(0.7f);
                float d2 = Vector3.Distance(Mid(light), eye);
                Check(d1 < d0 - 0.05f && d2 > d1 + 0.05f, $"the wheel: from {d0:0.00} m in to {d1:0.00}, out to {d2:0.00}");

                // the hands control meanwhile: the mouse moves the hand, it stays held; and back
                float y0 = light.transform.position.y;
                _testUsing = true;
                yield return new WaitForSeconds(0.3f);
                _offset.y += 0.25f;
                yield return new WaitForSeconds(0.7f);
                float rise = light.transform.position.y - y0;
                bool heldThen = _held == light;
                _testUsing = false;
                yield return new WaitForSeconds(0.6f);
                Check(heldThen && rise > 0.08f && _held == light && QuickHolding, $"hands control while carrying: the hand lifted it {rise:0.00} m, still held {heldThen}; let go of the hands control, still held {_held == light}");

                // turned round in the hand
                float yaw0 = light.transform.eulerAngles.y;
                Turn(new Vector2(60f, 0));
                yield return new WaitForSeconds(0.4f);
                Check(Mathf.Abs(Mathf.DeltaAngle(yaw0, light.transform.eulerAngles.y)) > 50f && _held == light, $"turned in the hand: {Mathf.DeltaAngle(yaw0, light.transform.eulerAngles.y):0} degrees round");
                Turn(new Vector2(-60f, 0));

                // looking at where it stood: set down there
                _testDir = (home - _me.EyePoint).normalized;
                yield return new WaitForSeconds(0.5f);
                bool spot = _spotOk; string word = TakeWord;
                var spotAt = _spotAt;
                _testPress = true;
                yield return new WaitForSeconds(1.3f);
                var b1 = light.Bounds;
                var foot = new Vector3(b1.center.x, b1.min.y, b1.center.z);
                int on = 0; foreach (var c in light.GetComponentsInChildren<Collider>()) if (c.enabled) on++;
                Check(spot, $"looking at where it stood: the pointer says \"{word}\"");
                Check(_held == null && !_quick && _flying == null && Carried == null, $"set down: holding {(_held != null ? _held.key : "nothing")}, in the air {_flying != null}");
                Check(Vector3.Distance(foot, spotAt) < 0.03f, $"it stands {Vector3.Distance(foot, spotAt):0.000} m from the spot looked at ({Vector3.Distance(light.transform.position, homePos):0.00} m from where it was)");
                Check(Quaternion.Angle(light.transform.rotation, Quaternion.Euler(0, light.transform.eulerAngles.y, 0)) < 1f && on > 0, $"upright, {on} collider(s) back on, no rigidbody {light.GetComponent<Rigidbody>() == null}");

                // from across the room: it comes to the hand
                if (cc != null) cc.enabled = false;
                var away = transform.position - light.Bounds.center; away.y = 0; away = away.normalized;
                transform.position += away * 1.5f;
                yield return null;
                _testDir = (light.Bounds.center - _me.EyePoint).normalized;
                yield return null; yield return null;
                float from = (light.Bounds.center - _me.EyePoint).magnitude;
                if (_aimed != light) Debug.Log($"[Take] test: from {from:0.00} m the line to the radio is not clear (looking at {(_aimed != null ? _aimed.key : "nothing")}): taking from afar not tried");
                else
                {
                    _testPress = true;
                    yield return new WaitForSeconds(1.8f);
                    gripAt = light.transform.position + light.transform.rotation * _gripAt;
                    Check(_held == light && Vector3.Distance(Hand(), gripAt) < 0.08f && Vector3.Distance(Mid(light), _me.EyePoint) < 1.2f, $"taken from {from:0.00} m: it came to the hand (palm {Vector3.Distance(Hand(), gripAt):0.000} m from it, {Vector3.Distance(Mid(light), _me.EyePoint):0.00} m from the eyes)");
                    // thrown where I look
                    var was = light.transform.position;
                    _testDir = Quaternion.AngleAxis(120f, Vector3.up) * away;
                    yield return new WaitForSeconds(0.6f);
                    _testThrow = true;
                    yield return new WaitForSeconds(5.5f);
                    Check(_held == null && !_quick && _flying == null && light.GetComponent<Rigidbody>() == null && Vector3.Distance(light.transform.position, was) > 0.8f, $"thrown: it came to rest {Vector3.Distance(light.transform.position, was):0.00} m away, in the air {_flying != null}");
                }
                if (cc != null) cc.enabled = true;
            }
            if (heavy != null)
            {
                var b = heavy.Bounds;
                float graspY = Mathf.Clamp(transform.position.y + 0.95f, b.min.y + 0.05f, b.max.y - 0.03f);
                _testDir = null;
                yield return TestReach(new Vector3(b.center.x, graspY, b.center.z), b);
                _testUsing = false;
                yield return new WaitForSeconds(0.5f);
                var near = b.ClosestPoint(new Vector3(transform.position.x, graspY, transform.position.z));
                _testDir = (near - _me.EyePoint).normalized;
                yield return null; yield return null;
                Check(_aimed == heavy && _aimHeavy && !_aimFar, $"looking at the big thing from {(near - _me.EyePoint).magnitude:0.00} m: the pointer says \"{TakeWord}\"");
                _testPress = true;
                yield return new WaitForSeconds(1.2f);
                Check(_held == heavy && _heavy && QuickHolding, $"took hold of it: holding {(_held != null ? _held.key + (_heavy ? " (dragging)" : " (lifted)") : "nothing")}");
                var start = heavy.transform.position;
                if (cc != null) cc.enabled = false;
                var back = transform.position - near; back.y = 0; back = back.normalized;
                for (float t = 0; t < 1.2f; t += Time.deltaTime) { transform.position += back * (0.5f * Time.deltaTime); yield return null; }
                yield return new WaitForSeconds(1.0f);
                float moved = Vector3.Distance(heavy.transform.position, start);
                Check(moved > 0.4f && Mathf.Abs(heavy.transform.position.y - start.y) < 0.01f, $"walked back 0.6 m: it came {moved:0.00} m along the floor");
                _testPress = true;
                yield return new WaitForSeconds(0.6f);
                Check(_held == null && !_quick && heavy.GetComponent<Rigidbody>() == null, $"let go: holding {(_held != null ? _held.key : "nothing")}; it stays at {heavy.transform.position}");
                // too far to put a hand on
                transform.position += back * 2.2f;
                yield return null;
                _testDir = (heavy.Bounds.ClosestPoint(_me.EyePoint) - _me.EyePoint).normalized;
                yield return null; yield return null;
                Check((_aimed != heavy || _aimFar) && TakeWord == null, $"from {(heavy.Bounds.ClosestPoint(_me.EyePoint) - _me.EyePoint).magnitude:0.00} m: the pointer says nothing ({TakeWord ?? "nothing"})");
                _testPress = true;
                yield return new WaitForSeconds(0.5f);
                Check(_held == null && !_quick, "and the control does not take hold of it from there");
                if (cc != null) cc.enabled = true;
            }
            _testDir = null;
            Debug.Log($"[Take] test finished: {wrong} wrong");
        }
    }
}
