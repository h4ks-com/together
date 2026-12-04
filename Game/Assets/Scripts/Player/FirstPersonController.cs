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
    public class FirstPersonController : MonoBehaviour
    {
        public Transform head;
        public float walkSpeed = 2.4f;
        public float runSpeed = 4.2f;
        public float lookSensitivity = 0.09f;
        public float eyeHeight = 1.5f;
        public float seatedEyeHeight = 0.72f;
        public float reach = 2.2f;
        public int playerId;

        /// <summary>Set by things that take over the mouse and keyboard (the TV remote, chat box).</summary>
        public bool inputCaptured;
        public bool Seated { get; private set; }

        CharacterController _cc;
        float _pitch, _yaw, _fall, _eye, _seatYaw;
        Vector3 _velocity, _seat, _standAt, _lastSafe;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _lastSafe = transform.position;
            _yaw = transform.eulerAngles.y;
            _eye = eyeHeight;
            SetCursor(true);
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

        /// <summary>Camera behind the head (third person) rather than through the eyes.</summary>
        public bool ThirdPerson { get; private set; }
        float _camDist;

        public void SetThirdPerson(bool on)
        {
            ThirdPerson = on;
            PlayerPrefs.SetInt("tg.thirdperson", on ? 1 : 0);
        }

        void Start() => ThirdPerson = PlayerPrefs.GetInt("tg.thirdperson", 0) == 1;

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !inputCaptured) SetCursor(true);

            bool active = Cursor.lockState == CursorLockMode.Locked && !inputCaptured;
            Controls.Suspended = !active;
            Vector3 wish = Vector3.zero;
            if (active)
            {
                Vector2 look = mouse.delta.ReadValue() * lookSensitivity;
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, -85f, 85f);
                if (Controls.Down("use")) ToggleSeat();
                if (Controls.Down("lock")) ToggleLock();
                if (Controls.Down("camera")) SetThirdPerson(!ThirdPerson);
                if (Controls.Down("hang"))      // hang my jacket back up
                {
                    if (Together.Net.NetGame.Instance != null) Together.Net.NetGame.Instance.RequestWear(null);
                    else if (Wardrobe.Instance != null) Wardrobe.Instance.TakeOff(playerId);
                }
                if (!Seated)
                {
                    float x = (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0);
                    float z = (Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0);
                    wish = Vector3.ClampMagnitude(new Vector3(x, 0, z), 1f) * (Controls.Held("run") ? runSpeed : walkSpeed);
                }
            }

            // sitting: the body faces out from the seat and stays put; only the head turns (as far as a neck goes)
            float headTurn = 0;
            if (Seated)
            {
                headTurn = Mathf.Clamp(Mathf.DeltaAngle(_seatYaw, _yaw), -115f, 115f);
                _yaw = _seatYaw + headTurn;
            }
            transform.rotation = Quaternion.Euler(0, Seated ? _seatYaw : _yaw, 0);
            _eye = Mathf.Lerp(_eye, Seated ? seatedEyeHeight : eyeHeight, 1f - Mathf.Exp(-9f * Time.deltaTime));
            if (head != null)
            {
                head.localPosition = new Vector3(0, _eye, 0);
                head.localRotation = Quaternion.Euler(_pitch, headTurn, 0);
                if (ThirdPerson)
                {
                    // behind and a little above the head, pulled in when a wall or ceiling is in the way
                    var pivot = transform.position + Vector3.up * (_eye + 0.12f);
                    var back = -(head.rotation * Vector3.forward);
                    const float want = 2.6f;
                    float dist = want;
                    if (Physics.SphereCast(pivot, 0.2f, back, out var hitBack, want, ~0, QueryTriggerInteraction.Ignore) && !hitBack.collider.transform.IsChildOf(transform))
                        dist = Mathf.Max(0.35f, hitBack.distance - 0.05f);
                    _camDist = dist < _camDist ? dist : Mathf.Lerp(_camDist, dist, 1f - Mathf.Exp(-6f * Time.deltaTime));
                    head.position = pivot + back * _camDist + Vector3.up * 0.15f;
                }
                else _camDist = 0;
            }

            if (Seated)
            {
                // settle onto the seat, and keep pressing the cushion down while sitting on it
                transform.position = Vector3.Lerp(transform.position, _seat, 1f - Mathf.Exp(-10f * Time.deltaTime));
                if (SoftSeats.Instance != null) SoftSeats.Instance.Press(GetInstanceID(), _seat);
                return;
            }

            // ease in and out so stopping doesn't feel like hitting a wall
            _velocity = Vector3.Lerp(_velocity, transform.TransformDirection(wish), 1f - Mathf.Exp(-12f * Time.deltaTime));
            _fall = _cc.isGrounded ? -1f : _fall - 9.81f * Time.deltaTime;
            if (_cc.isGrounded) _lastSafe = transform.position;
            if (transform.position.y < -12f)     // fell out of the world somehow (well below the basement floor): put them back where they last stood
            {
                _cc.enabled = false;
                transform.position = _lastSafe + Vector3.up * 0.1f;
                _cc.enabled = true;
                _fall = 0;
                _velocity = Vector3.zero;
            }
            _cc.Move((_velocity + Vector3.up * _fall) * Time.deltaTime);
        }

        /// <summary>The first thing in my line of sight, within reach, that isn't me.</summary>
        bool LookedAt(out RaycastHit hit)
        {
            hit = default;
            if (head == null) return false;
            float nearest = float.MaxValue;
            // behind the head, the ray still starts at the camera (where the player is aiming) but reaches as far past
            // the character as it would from the eyes, and ignores whatever is between the camera and the character
            float skip = ThirdPerson ? _camDist : 0f;
            foreach (var h in Physics.RaycastAll(head.position, head.forward, reach + skip, ~0, QueryTriggerInteraction.Ignore))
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
            var door = hit.collider.GetComponentInParent<Door>();
            if (door == null) return;
            door = door.Target;
            var net = Together.Net.NetGame.Instance;
            if (net != null) net.RequestLock(door);
            else door.SetLocked(!door.locked);
        }

        void ToggleSeat()
        {
            if (Seated)
            {
                Seated = false;
                transform.position = _standAt;
                _cc.enabled = true;
                return;
            }
            if (!LookedAt(out var hit)) return;
            var net = Together.Net.NetGame.Instance;
            var usable = hit.collider.GetComponentInParent<IUsable>();      // radios, the TV, and anything else with its own use
            if (usable != null) { usable.Use(this); return; }
            var jacket = hit.collider.GetComponentInParent<Jacket>();
            if (jacket != null)
            {
                if (net != null) net.RequestWear(jacket);
                else if (Wardrobe.Instance != null) Wardrobe.Instance.Wear(jacket, playerId, GetComponentInChildren<Animator>());
                return;
            }
            var door = hit.collider.GetComponentInParent<Door>();
            if (door != null)
            {
                door = door.Target;
                if (door.locked) { if (net != null) net.Notice("It's locked."); return; }
                int want = door.StateWanted(transform.position);
                if (net != null) net.RequestDoor(door, want);
                else door.Set(want);
                return;
            }
            if (!Seats.TryFind(hit, transform.position, _yaw, out var seat, out float seatYaw)) return;
            _standAt = transform.position;
            _seat = seat;
            _seatYaw = seatYaw;
            _yaw = seatYaw + Mathf.Clamp(Mathf.DeltaAngle(seatYaw, _yaw), -115f, 115f);
            _cc.enabled = false;
            Seated = true;
        }
    }
}
