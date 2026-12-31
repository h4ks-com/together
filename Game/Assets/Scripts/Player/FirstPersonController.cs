using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>Something the player can look at and use (the Use control): a radio, the TV.</summary>
    public interface IUsable
    {
        void Use(FirstPersonController by);
    }

    /// <summary>
    /// First-person walking: WASD to move, mouse to look, Shift to walk faster, Esc to free the mouse.
    /// Look at a sofa, bed, bench, chair or stool and press E to sit on it (cushions sink under you); E again to
    /// stand. E on a door opens or shuts it; E on a jacket puts it on.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public partial class FirstPersonController : MonoBehaviour
    {
        public Transform head;
        public float walkSpeed = 2.4f;
        public float runSpeed = 8.4f;      // (twice what it was: asked for on 2026-12-21)
        public float lookSensitivity = 0.09f;
        public float eyeHeight = 1.5f;
        public float seatedEyeHeight = 0.72f;
        public float reach = 2.2f;
        public int playerId;

        /// <summary>Set by things that take over the mouse and keyboard (the TV remote, chat box).</summary>
        public bool inputCaptured;
        public bool Seated { get; private set; }
        /// <summary>The hands control is held: the mouse belongs to the hands (Hands reads it).</summary>
        public bool HandsHeld { get; private set; }
        /// <summary>Hands are in use but the mouse is turning the view for the moment (Run held): the hands stay where they are.</summary>
        public bool HandsTurning { get; private set; }
        /// <summary>The view's up/down angle, + looking down.</summary>
        public float Pitch => _pitch;

        /// <summary>Walked by the AI instead of the mouse and keyboard (the AI's own copy of the game).</summary>
        [System.NonSerialized] public bool aiDriven;
        /// <summary>Played by a test as a person plays (keys through Controls.Press, the view through SetLook), with no window to have the mouse.</summary>
        [System.NonSerialized] public bool scripted;
        /// <summary>The AI's wish to move, in the body's own space (x right, z forward), metres a second.</summary>
        [System.NonSerialized] public Vector3 aiMove;
        /// <summary>Lower than this is out of the world (the house's builder moves it down when basements are dug).</summary>
        public static float FallBelow = -12f;
        /// <summary>Out of the world, below everything (the underground line lies deeper than any cellar, and the bottom of the sea deeper still: down there is not out).</summary>
        static bool FellOut(Vector3 at) => at.y < FallBelow && (at.y < -60f || !World.Deep.Under(at)) && !World.SeaTown.OverBottom(at);
        public float Yaw => _yaw;

        CharacterController _cc;
        float _pitch, _yaw, _fall, _eye, _seatYaw;
        Vector3 _velocity, _seat, _standAt, _lastSafe;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.minMoveDistance = 0f;      // (or at a very high frame rate the small steps of setting off are thrown away)
            _lastSafe = transform.position;
            _yaw = transform.eulerAngles.y;
            _eye = eyeHeight;
            SetCursor(true);
            MakeEars();
        }

        Transform _ears;
        /// <summary>My ears are on my own head. They were on the camera, which is the same place through my own eyes; with
        /// the camera behind my head they hung out there with it, as far as 14 m from me: I heard the room from where the
        /// camera was (my own footsteps from far off, a wall between the camera and a radio dulling it), while the words I
        /// am given go by where I stand (her rule: words reach exactly as far as sound). They are still turned as the
        /// camera is, so that what is on the left of the picture is heard on the left.</summary>
        void MakeEars()
        {
            var on = head != null ? head.GetComponent<AudioListener>() : null; if (on == null) return;
            var go = new GameObject("Ears"); go.transform.SetParent(head, false);
            DestroyImmediate(on); go.AddComponent<AudioListener>(); _ears = go.transform;
        }

        /// <summary>Point the view (used by scripted tests and cut-ins).</summary>
        public void SetLook(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = pitch;
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>The phone is up: the mouse points at its screen instead of turning the view (right button or Alt turns).</summary>
        public static bool PointerMode;
        /// <summary>Set while a cue is being drawn back and pushed: the view stops pitching with the mouse.</summary>
        public static bool LookLocked;
        /// <summary>Set while the mouse is turning a carried thing in the hand: the view keeps still.</summary>
        public static bool LookFrozen;
        /// <summary>Where my eyes are (the camera may be behind my head).</summary>
        public Vector3 EyePoint => transform.position + Vector3.up * (_eye * Size);
        /// <summary>Where my own head is, wherever the camera may be: through my own eyes it is the camera's place, behind my
        /// head it is not. Whatever goes by ME (an animal looking at me, birds round my head, somebody's eyes on me) goes by
        /// this and never by <see cref="head"/>, which is the camera. (Her report of 2026-12-24: pets that "react to my
        /// camera... not my character".)</summary>
        public Vector3 HeadPoint
        {
            get
            {
                float lift = _lift + ToyLift;      // (a toy holds me higher than my own feet would)
                var at = transform.TransformPoint(new Vector3(0, _eye, 0));
                // on a ramp I stand out from its surface, not straight up: my head is out there with me
                if (_sk) return transform.position + _skUp * ((at - transform.position).magnitude + lift);
                return Mathf.Abs(lift) > 0.01f ? at + Vector3.up * lift : at;
            }
        }
        /// <summary>The way I myself look: the camera's way through my own eyes. Behind my head the camera can be anywhere
        /// round me while my body is held (in a seat, or with the autopilot flying me); my face then turns with it only as
        /// far as a neck does, and is to the front when the camera has come round to look at it (see HeadTurn).</summary>
        public Quaternion LookFrame => head != null && !ThirdPerson ? head.rotation : transform.rotation * Quaternion.Euler(HeadPitch, HeadTurn, 0);
        /// <summary>How far my head is tipped (+ down): as the view is; but with the camera swung round to my front it is
        /// looking at me, not I with it, and my face comes level as it comes to the front.</summary>
        public float HeadPitch => !ThirdPerson ? _pitch : _pitch * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(100f, 140f, Mathf.Abs(LookTurn))));
        public static bool PointerTurning { get; private set; }
        bool _wasPointer;

        /// <summary>Camera behind the head (third person) rather than through the eyes.</summary>
        public bool ThirdPerson { get; private set; }
        float _camDist;

        public void SetThirdPerson(bool on)
        {
            ThirdPerson = on;
            // (never from a test: on 2026-12-22 the camera test's last view was left as hers)
            if (!aiDriven && !scripted && !Together.Net.NetGame.Headless && Together.Build.HouseLayout.SaveEnabled) PlayerPrefs.SetInt("tg.thirdperson", on ? 1 : 0);
        }

        void Start() => ThirdPerson = !aiDriven && !Together.Net.NetGame.Headless && PlayerPrefs.GetInt("tg.thirdperson", 0) == 1;      // an AI looks out of her own eyes

        void Update() { using (Hitches.Took("moving about")) Every(); }
        void Every()
        {
            var mouse = Mouse.current;
            if (mouse == null && !aiDriven) return;
            GrowStep();
            ToyStep(); SeaStep(Time.deltaTime);
            _wasOnFoot = _onFoot; _onFoot = false;

            // the phone is up: the mouse is a pointer for its screen; holding the right button (or Alt) turns the view
            bool pointer = PointerMode && !aiDriven && !Together.Fly.Drone.Full;
            if (pointer)
            {
                var kbp = Keyboard.current;
                bool turning = mouse.rightButton.isPressed || (kbp != null && (kbp.leftAltKey.isPressed || kbp.rightAltKey.isPressed));
                if (turning != (Cursor.lockState == CursorLockMode.Locked)) SetCursor(turning);
                PointerTurning = turning;
            }
            else
            {
                PointerTurning = false;
                if (_wasPointer && !inputCaptured) SetCursor(true);
                if (!aiDriven && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !inputCaptured) SetCursor(true);
            }
            _wasPointer = pointer;

            bool active = aiDriven || scripted || ((Cursor.lockState == CursorLockMode.Locked || pointer) && !inputCaptured);
            if (!aiDriven) Controls.Suspended = !active;
            CineStep(active, pointer);      // (the cinematic camera: on, off, and its next shot)
            bool flying = !aiDriven && active && Together.Fly.Drone.Steering;      // (my camera drone has the keys; I stand where I am)
            if (!aiDriven) Controls.DroneHasThem = flying;
            if (flying) Together.Fly.DroneHands.Fly(mouse.delta.ReadValue() * lookSensitivity, !pointer || PointerTurning);
            if (!active || aiDriven) HandsHeld = HandsTurning = false;
            Vector3 wish = Vector3.zero;
            if (aiDriven) { if (!Seated && !OnRide && !AtHelm) wish = Vector3.ClampMagnitude(aiMove * Mathf.Min(Pace, 3f), OnPogo ? 3.4f * Pace : RunNow); if (Together.World.RailCross.Waits(transform.position, Quaternion.Euler(0, _yaw, 0) * wish)) wish = Vector3.zero; else if (!Seated && !OnRide && !AtHelm && Aboard == null) { var turned = Quaternion.Euler(0, _yaw, 0); wish = Quaternion.Inverse(turned) * Together.World.RailSafe.Walks(transform.position, turned * wish, RunNow); } }
            else if (active && !flying)
            {
                // using your hands: the mouse moves the hand instead of the view, and E picks a hand instead of using things
                bool hands = Controls.Held("hands") && !Together.Ships.Ship.GunHas && !Down && !Together.Build.BuildMode.Active && !pointer && Together.Games.Holder.Current == null && !Together.Games.Disguise.On;     // (a cue or gun in hand keeps the hand busy)
                HandsHeld = hands;
                // holding Run (Shift) or Alt as well gives the mouse back to the view, so you can turn round with something in your hands
                var kb = Keyboard.current;
                bool alt = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
                HandsTurning = hands && (Controls.Held("run") || alt);
                Vector2 look = (hands && !HandsTurning) || (pointer && !PointerTurning) ? Vector2.zero : mouse.delta.ReadValue() * (lookSensitivity * LookScale);
                if (LookFrozen || (Hands.Instance != null && Hands.Instance.FootHeld)) look = Vector2.zero;      // (a foot held by its key has the mouse, as a hand does)
                if (Balancing) { _balance += look; look = Vector2.zero; }      // (on a unicycle, on my hands: the mouse keeps my balance)
                if (Aboard == null) JumpKeys(true, ref look, mouse.delta.ReadValue());
                if (_hugFor > 0f || Down) look.x = 0f;
                if (LookLocked) look = new Vector2(look.x * 0.12f, 0);      // drawing a cue: the mouse's up and down is the stroke; side to side fine-tunes the aim
                _yaw += look.x * SkateLookGain;      // (in the air off a ramp the mouse turns me further: a whole turn fits in a jump)
                _pitch = Mathf.Clamp(_pitch - look.y, -85f, 85f);
                if (!hands && !Down && Controls.Down("use")) using (Hitches.Took("the use key")) ToggleSeat();
                if (Controls.Down("lock")) using (Hitches.Took("the lock key")) ToggleLock();
                if (Controls.Down("camera") && !CineAteKey) CameraKey();      // (pressed with the cinematic camera on, it gave my own camera back: that is all it did)
                if (Controls.Down("handstand")) HandstandKey();
                if (!WearZooming && !CineAteKey) ZoomKeys(active, pointer);
                if (Controls.Down("inventory")) using (Hitches.Took("the inventory opened")) UI.InventoryMenu.Open();
                if (Controls.Down("stow")) using (Hitches.Took("the put-away key")) Inventory.PutAwayWhatIHave();
                if (Controls.Down("trade")) using (Hitches.Took("the trade key")) Trade.Key(this);
                if (Controls.Down("hang"))      // wings or shoes off, or hang my jacket back up
                {
                    if (TakeWingsOff() || TakeShoesOff() || TakeGlovesOff() || TakeWearOff()) { }
                    else if (Together.Net.NetGame.Instance != null) Together.Net.NetGame.Instance.RequestWear(null);
                    else if (Wardrobe.Instance != null) Wardrobe.Instance.TakeOff(playerId);
                }
                if (!Seated && !OnRide && !AtHelm)
                {
                    float x = (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0);
                    float z = (Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0);
                    wish = Vector3.ClampMagnitude(new Vector3(x, 0, z), 1f) * (Controls.Held("run") ? RunNow : walkSpeed * Pace);
                    if (OnPogo) wish = PogoWish(wish);
                }
            }

            OrbStep(active && !flying);
            if (ConsoleStep(wish, active && !flying)) return;      // (the host's console: held still, flying, my size)
            WearStep(active && !flying, ref wish);      // (Together.Wear.Wearables: the twenty things to wear)
            if (AboardStep(wish, active)) return;
            if (SlipStep()) return;      // (on the way out of the Bell)
            if (aiDriven || !active) { var none = Vector2.zero; JumpKeys(false, ref none, Vector2.zero); }
            if (Seated || OnRide) { if (Airborne || Tumble != Quaternion.identity) StopTumbling(); }
            else if (!Handstanding) Straighten();
            AutopilotStep(active);
            if (DownStep(active)) return;
            if (RideStep(active)) return;
            if (UniStep(active)) return;
            if (HandstandStep(active, wish)) return;
            if (CarriedStep(wish, active && !flying)) return;      // (the air of the sky town has me)
            if (SoarStep(active)) return;
            if (WingStep(active)) return;
            if (HugStep(wish)) return;
            if (SwimStep(ref wish, active)) return;

            // which way my body faces (FirstPersonController.Look): sitting, out from the seat; on my feet, the way I
            // walk, with the head turning first and the camera free to go round me
            float headTurn = FaceBody(wish, active);
            _eye = Mathf.Lerp(_eye, Seated ? seatedEyeHeight : eyeHeight, 1f - Mathf.Exp(-9f * Time.deltaTime));
            PlaceHead(headTurn);

            if (Seated)
            {
                // settle onto the seat, and keep pressing the cushion down while sitting on it
                transform.position = Vector3.Lerp(transform.position, _seat, 1f - Mathf.Exp(-10f * Time.deltaTime));
                if (SoftSeats.Instance != null) SoftSeats.Instance.Press(GetInstanceID(), _seat);
                return;
            }

            // ease in and out so stopping doesn't feel like hitting a wall
            // (in the air you go on the way you were going, more or less)
            _velocity = Vector3.Lerp(_velocity, Quaternion.Euler(0, MoveYaw, 0) * (Airborne || OnPogo ? wish : wish * World.Gifts.Stride(transform.position)), 1f - Mathf.Exp(-(OnPogo ? 2.4f : Airborne ? 1.6f : 12f) * Time.deltaTime));
            JumpStep();
            if (Down) return;
            if (_cc.isGrounded) _lastSafe = transform.position;
            if (FellOut(transform.position))     // fell out of the world somehow (well below the basement floor): put them back where they last stood
            {
                _cc.enabled = false;
                transform.position = _lastSafe + Vector3.up * 0.1f;
                _cc.enabled = true;
                _fall = 0;
                _velocity = Vector3.zero;
                StopTumbling();
            }
            var hit = _cc.Move((_velocity + Vector3.up * _fall) * Time.deltaTime);
            if ((hit & CollisionFlags.Above) != 0) Bumped();
            if (OnPogo) PogoTold();
        }

        /// <summary>The camera: at my eyes, turned this far from the way my body faces, or behind my head.</summary>
        void PlaceHead(float headTurn) { PutHead(headTurn); LeanView(); }
        void PutHead(float headTurn)
        {
            if (head == null) return;
            _lastHeadTurn = headTurn;
            head.localPosition = new Vector3(0, _eye, 0);
            var over = Vector3.zero; if (_over != null && _over.Going) { over = _over.Off; headTurn += _overLook * _over.Left; }      // (stepping onto a saddle, or off it)
            head.localRotation = Quaternion.Euler(_pitch, headTurn, 0);
            float lift = _lift + ToyLift;      // (a toy holds me higher than my own feet would)
            // on a ramp I stand out from its surface, not straight up: my head is out there with me
            var upNow = _sk ? _skUp : Vector3.up;
            if (!ThirdPerson) { _camBase = 0; _shipCam = 0; _camDist = _camRise = 0; _camIn = false; _camClear = 0; if (_sk || Mathf.Abs(lift) > 0.01f) head.position = HeadPoint; float kerb = StepUp(); if (Mathf.Abs(kerb) > 0.0005f) head.position += Vector3.up * (Moving.Springs.Soft(kerb * 0.7f, 0.09f) * Size); if (_ears != null) _ears.localPosition = Vector3.zero; return; }      // (at my own head)
            var back = -(head.rotation * Vector3.forward);
            float far = Soaring ? Mathf.Lerp(4.2f, 7f, Mathf.InverseLerp(6f, Together.Fly.Shoes.Dash, SoarSpeed)) : Winging ? 4.6f : OnRide ? 3.4f : 2.6f;
            if (_camBase <= 0) { _camBase = far; _camBaseV = 0; } float want = _camBase = Moving.Springs.To(_camBase, far, ref _camBaseV, 0.9f, 1f, Time.deltaTime);      // (on a ride, off it, up in the air: the camera goes there, it doesn't jump)
            over += Vector3.up * StepUp(); if (Net.NetGame.Instance != null && Net.NetGame.Instance.MyBody != null) over += Net.NetGame.Instance.MyBody.SeatOff;      // (sitting down, standing up: the camera behind goes with the body)
            want = Mathf.Min(want * (ZoomNow / ZoomUsual), Mathf.Max(14f, ZoomFarNow)) * Size;      // (the wheel: nearer and further)
            head.position = Follow(transform.position + over + upNow * lift, upNow, back, want); ShipView(back);
            if (_ears != null) _ears.position = HeadPoint;
            if (Cine) CinePlace(false);      // (the cinematic camera has the picture: it stands where it stands)
        }

        float _camBase, _camBaseV, _stepV; int _stepAt; Vector3 _stepFrom; float _step;
        /// <summary>On wheels, a kerb lifts me all at once: the camera comes up after. (Metres it is still behind, and up is up.)</summary>
        float StepUp()
        {
            float dt = Time.deltaTime; var at = transform.position; var went = at - _stepFrom; bool next = _stepAt == Time.frameCount - 1; if (_stepAt == Time.frameCount) return _step;
            _stepAt = Time.frameCount; _stepFrom = at; if (!next || dt <= 0) { _step = _stepV = 0; return 0; }
            float up = went.y; went.y = 0; if (OnRide && !_sk && !Flying && Mathf.Abs(up) < 0.5f && Mathf.Abs(up) > 0.02f && Mathf.Abs(up) > went.magnitude * 0.7f + dt) _step -= up;
            return _step = Moving.Springs.To(_step, 0, ref _stepV, 1.8f, 1f, dt);
        }

        /// <summary>Where the camera behind my head stands, for feet that are here: a little above the head and so far back, nearer where a wall, a ceiling or the slope of a
        /// roof is in the way. It is felt for with a ball that begins at the chest, where the body itself has room: first straight up, then back from there. (Begun at the head,
        /// under a slope, the ball would stand in the roof already, and what it stands in it doesn't feel: the camera went out through the tiles.)</summary>
        Vector3 Behind(Vector3 feet, Vector3 up, Vector3 back, float want, float ease, ref float rise, ref float dist)
        {
            float ball = 0.2f * Mathf.Min(Size, 4f), high = (_eye * 0.3f + 0.27f) * Size; var chest = feet + up * (_eye * 0.7f * Size); float r = Free(chest, ball, up, high); if (r < high) r = Mathf.Max(0, r - 0.03f * Size);
            rise = r < rise ? r : Mathf.Lerp(rise, r, ease); var pivot = chest + up * rise; float d = Free(pivot, ball, back, want); if (d < want) d = Mathf.Max(0, d - 0.05f * Size);
            dist = d < dist ? d : Mathf.Lerp(dist, d, ease); return pivot + back * dist;
        }
        // The wish, 2026-12-30: when it hits something, "it should slide smoothly all the way in to first-person view, and remember that I was zoomed out before and by how
        // much, and when the camera can reach that point again without collision, slide back out". So it never goes in and out with every edge it meets: in, it only
        // comes nearer; and out again once there has been room for a moment, to either side of where I look as well. The open ground under it is the one thing it just
        // stays above, as it always did (I look up at the sky, and the camera is low behind me), until that leaves it no room.
        bool _camIn; float _camClear, _camV;
        /// <summary>The camera has slid in to my own eyes because there is no room for it behind me (the wheel's setting is kept, and it goes back there).</summary>
        public bool CameraSlidIn => ThirdPerson && _camIn;
        Vector3 Follow(Vector3 feet, Vector3 up, Vector3 back, float want)
        {
            float dt = Time.deltaTime, ball = 0.2f * Mathf.Min(Size, 4f), high = (_eye * 0.3f + 0.27f) * Size; var chest = feet + up * (_eye * 0.7f * Size); float r = Free(chest, ball, up, high); if (r < high) r = Mathf.Max(0, r - 0.03f * Size);
            if (Aboard is Together.Ships.Ship inShip) r = inShip.Room(chest, up, r);      // (between her decks, by the same grids one walks by)
            _camRise = r < _camRise && !_camIn ? r : Mathf.Lerp(_camRise, r, 1f - Mathf.Exp(-6f * dt)); var pivot = chest + up * Mathf.Min(r, _camRise);
            float d = Free(pivot, ball, back, want, out bool ground); if (Aboard is Together.Ships.Ship onShip) d = Mathf.Min(d, onShip.Room(pivot, back, d)); bool hit = d < want - 0.01f * Size; if (hit) d = Mathf.Max(0, d - 0.05f * Size); bool blocked = hit && !(ground && d > 0.9f * Size);
            if (_camIn)
            {
                bool room = !blocked; for (int k = -1; k <= 1 && room; k += 2) { var side = Quaternion.AngleAxis(14f * k, up) * back; room = Free(pivot, ball * 1.15f, side, want, out bool g) >= want - 0.02f * Size || g; if (room && Aboard is Together.Ships.Ship her) room = her.Room(pivot, side, want) >= want - 0.02f * Size; }
                _camClear = room ? _camClear + dt : 0; if (_camClear > 0.4f) { _camIn = false; _camV = 0; }
            }
            else if (blocked) { _camIn = true; _camClear = 0; _camV = 0; }
            _camDist = _camIn ? Mathf.Min(d, Mathf.SmoothDamp(_camDist, 0, ref _camV, 0.10f, 1e4f, dt)) : d < _camDist ? d : Mathf.SmoothDamp(_camDist, d, ref _camV, 0.16f, 1e4f, dt); if (_camIn && _camDist < 0.01f * Size) _camDist = 0;
            return Vector3.Lerp(HeadPoint, pivot + back * _camDist, Mathf.SmoothStep(0, 1, _camDist / (0.6f * Size)));
        }
        float _camRise; static RaycastHit[] _camHits = new RaycastHit[32];
        /// <summary>How far a ball gets from here until something that isn't me stops it. It feels both sides of things: the walls of a house are made to be met from
        /// the street, and a pane of glass has only the one face; from inside, a camera would go out through the window.</summary>
        float Free(Vector3 from, float ball, Vector3 way, float far) => Free(from, ball, way, far, out _);
        /// <summary>Somebody or some animal walking by behind me: the camera doesn't mind them.</summary>
        static bool Passing(Collider c) => c is CharacterController || c.GetComponentInParent<Together.Animals.Creature>() != null || c.GetComponentInParent<Together.Avatars.AvatarBody>() != null;
        /// <summary>ground: what stops it is the open ground it stands over, and nothing else.</summary>
        float Free(Vector3 from, float ball, Vector3 way, float far, out bool ground)
        {
            ground = false; 
            bool was = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; int n = Physics.SphereCastNonAlloc(from, ball, way, _camHits, far, ~0, QueryTriggerInteraction.Ignore); while (n == _camHits.Length && n < 512) { _camHits = new RaycastHit[n * 2]; n = Physics.SphereCastNonAlloc(from, ball, way, _camHits, far, ~0, QueryTriggerInteraction.Ignore); }
            Physics.queriesHitBackfaces = was; float best = far; for (int i = 0; i < n; i++) { var h = _camHits[i]; if (h.distance < best && !(h.distance <= 0 && h.point == Vector3.zero) && !h.collider.transform.IsChildOf(transform) && !Passing(h.collider)) { best = h.distance; ground = h.normal.y > 0.7f && h.collider is TerrainCollider or MeshCollider && way.y < 0 && !Physics.Raycast(from, Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore); } }
            // (a ball that only grazes a big slope is now and then let through by the physics; a line isn't)
            Physics.queriesHitBackfaces = true; n = Physics.RaycastNonAlloc(from, way, _camHits, best, ~0, QueryTriggerInteraction.Ignore); Physics.queriesHitBackfaces = was; for (int i = 0; i < n; i++) { var h = _camHits[i]; float d = Mathf.Max(0, h.distance - ball); if (d < best - 0.001f && !h.collider.transform.IsChildOf(transform) && !Passing(h.collider)) { best = d; ground &= h.normal.y > 0.7f; } }
            return best;
        }
        /// <summary>The camera is behind me but has no room to be: it is at my head, or in it.</summary>
        public bool CameraInMyHead => ThirdPerson && !Cine && head != null && Vector3.Distance(head.position, HeadPoint) < 0.30f * Size;
        /// <summary>How high my eyes are over my feet as I am now.</summary>
        public float EyeHeightNow => _eye * Size;
        /// <summary>For the test of the houses: where my camera would stand if I stood there and looked that way.</summary>
        public Vector3 CameraIf(Vector3 feet, float yaw, float pitch, out Vector3 pivot) { float r = 1e9f, d = 1e9f; var at = Behind(feet, Vector3.up, -(Quaternion.Euler(pitch, yaw, 0) * Vector3.forward), 2.6f * Size, 1, ref r, ref d); pivot = feet + Vector3.up * (_eye * 0.7f * Size + r); return at; }

        /// <summary>The first thing in my line of sight, within reach, that isn't me.</summary>
        bool LookedAt(out RaycastHit hit, float range = -1f)
        {
            if (_meant.HasValue && range < 0) { hit = _meant.Value; return hit.collider != null; }
            if (range < 0) range = reach * Mathf.Min(Size, 6f);
            hit = default;
            if (head == null || Cine) return false;      // (a camera across the road has the picture: nothing is pointed at from there)
            float nearest = float.MaxValue;
            // behind the head, the ray still starts at the camera (where the player is aiming) but reaches as far past
            // the character as it would from the eyes, and ignores whatever is between the camera and the character
            float skip = ThirdPerson ? _camDist : 0f;
            foreach (var h in Physics.RaycastAll(head.position, head.forward, range + skip, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= nearest || h.distance < skip * 0.85f) continue;
                nearest = h.distance;
                hit = h;
            }
            return hit.collider != null;
        }

        /// <summary>L on a door: the host locks or unlocks it (locking shuts it first). Guests are told only the host can.</summary>
        void ToggleLock()
        {
            if (Seated || !LookedAt(out var hit)) return;
            var lift = hit.collider.GetComponentInParent<Together.Build.LiftCar>();
            if (lift != null) { lift.AskLock(); return; }
            var door = hit.collider.GetComponentInParent<Door>();
            if (door == null || door.secret) return;
            door = door.Target;
            var net = Together.Net.NetGame.Instance;
            if (net != null) net.RequestLock(door);
            else door.SetLocked(!door.locked);
        }

        void ToggleSeat()
        {
            if (OnToy != null) { ToyOff(); return; }
            if (Handstanding) { HandstandKey(); return; }
            if (Seated) { StandUp(); return; }
            if (Aboard != null) { UseAboard(); return; }
            if (Riding != null) { UseRide(); return; }
            if (_hugFor > 0f) { StopHugging(); return; }
            var person = PersonAhead();
            if (person != null) { HugSomeone(person); return; }
            var beast = Together.Animals.Creature.Pointed(this, LookedAt(out var past) ? past.distance : float.MaxValue);
            if (beast != null && beast.use != null) { beast.use(this); return; }
            if (Together.Ships.ShipTreasure.DigHeld(this)) return;      // a shovel in my hand: dig here
            if (Together.Animals.FishKeep.UseHeld(this)) return;      // a caught fish in my hand, water in front of me: into the pond, or let go
            if (Together.Fireworks.FireThings.UseHeld(this)) return;      // a sparkler or a sky lantern in my hand: light it
            // pushing a trolley: Use on something with its own use (goods on a shelf, a till, a door) does that; on
            // anything else (the floor, a wall, nothing) it lets go. (The trolley itself can't be pointed at while it is
            // pushed: it gives up its colliders so it doesn't trip you.)
            var trolley = Together.Build.ShopTrolley.Mine;
            if (trolley != null)
            {
                if (!LookedAt(out var at) || !UseHit(at)) trolley.LetGo();
                return;
            }
            if (!LookingToUse(out var hit)) { Together.Games.Holder.PutDownAhead(this, null); return; }
            bool used; using (Hitches.Took("using a thing", hit.collider != null ? hit.collider.name : null)) used = UseMeant(hit);
            if (!used) Together.Games.Holder.PutDownAhead(this, hit);      // E on nothing in particular with a cue or gun: set it down there
        }

        /// <summary>The first thing in my line of sight within reach (for tools that need to know what I'm looking at).</summary>
        public bool LookingAt(out RaycastHit hit) => LookedAt(out hit);
        /// <summary>Am I pointing at this ball (an animal: they have nothing for a ray to hit), within my reach? How far off it is.</summary>
        public bool PointsAt(Vector3 centre, float radius, out float distance)
        {
            distance = 0; if (head == null || Cine) return false;
            float skip = ThirdPerson ? _camDist : 0f, range = reach * Mathf.Min(Size, 6f) + skip;
            var to = centre - head.position; float along = Vector3.Dot(to, head.forward);
            if (along < skip * 0.85f || along > range + radius) return false;
            if ((to - head.forward * along).sqrMagnitude > radius * radius) return false;
            distance = along; return true;
        }
        /// <summary>The same, as far as this many metres from my eyes.</summary>
        public bool LookingAt(out RaycastHit hit, float range) => LookedAt(out hit, range);

        /// <summary>Puts me somewhere else at once (up a ladder).</summary>
        public void Warp(Vector3 to)
        {
            if (Seated) return;
            if (Riding != null) GetOff();
            if (Aboard != null) { LeaveSpot(); Fallen(); }
            StopSwim(); _climbT = 0; _slip = null;
            StopTumbling();
            _cc.enabled = false;
            transform.position = to;
            _cc.enabled = true;
            _fall = 0;
            _velocity = Vector3.zero;
        }

        /// <summary>Taken along by something moving that I stand in (a lift's car): moved by this much, as is where I
        /// last stood safely and where I'd stand up from a seat. (The lift tells the physics once everything is moved.)</summary>
        public void Carry(Vector3 by)
        {
            transform.position += by;
            _lastSafe += by; _standAt += by; _seat += by;
        }

        /// <summary>What the last thing I used had to say (a companion hears it as her answer).</summary>
        public string LastUseSaid;

        public void StandUp()
        {
            if (!Seated) return;
            Seated = false;
            transform.position = _standAt;
            _cc.enabled = true;
        }

        /// <summary>What pressing Use on this spot does (sit, use a radio, open a door, put a jacket on). The AI uses it
        /// directly, aimed at the thing it chose. True if something happened.</summary>
        public bool UseHit(RaycastHit hit)
        {
            var net = Together.Net.NetGame.Instance;
            var usable = hit.collider.GetComponentInParent<IUsable>();      // radios, the TV, and anything else with its own use
            if (usable != null) { usable.Use(this); return true; }
            var jacket = hit.collider.GetComponentInParent<Jacket>();
            if (jacket != null)
            {
                if (net != null) net.RequestWear(jacket);
                else if (Wardrobe.Instance != null) Wardrobe.Instance.Wear(jacket, playerId, GetComponentInChildren<Animator>());
                return true;
            }
            var door = hit.collider.GetComponentInParent<Door>();
            if (door != null)
            {
                door = door.Target;
                SmallForDoor();
                if (door.secret)
                {
                    // a secret door is only a wall, a bookcase, a mirror: unless you press its one hidden spot
                    var spot = Together.Build.SecretSpot.On(door, hit.point);
                    if (spot == null) return false;
                    spot.Use(this);
                    return true;
                }
                if (door.locked && Together.Build.Npc.IsHers(door)) { Together.Build.Npc.Knock(door); return true; }      // somebody's own door: knock
                if (door.locked) { if (net != null) net.Notice("It's locked."); return false; }
                // doors open by walking into them; Use props one open so it stays, and lets a propped one shut
                if (net != null) net.UseDoor(door, transform.position);
                else door.Set(door.State != 0 && door.Propped ? 0 : door.State != 0 ? door.State : door.StateWanted(transform.position), !(door.State != 0 && door.Propped));
                return true;
            }
            if (Aboard != null) return false;
            if (!Seats.TryFind(hit, transform.position, _yaw, out var seat, out float seatYaw)) return false;
            _standAt = transform.position;
            _seat = seat;
            _seatYaw = seatYaw;
            _yaw = seatYaw + Mathf.Clamp(Mathf.DeltaAngle(seatYaw, _yaw), -115f, 115f);
            _cc.enabled = false;
            Seated = true;
            return true;
        }
    }
}
