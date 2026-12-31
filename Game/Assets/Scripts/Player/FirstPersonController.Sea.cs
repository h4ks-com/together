using Together.Net;
using Together.Wear;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>Down in Undertow (World/SeaTown.cs): the red cap that hangs in the Bell, and how long somebody without it can hold their breath. Any other
    /// water is as it always was: nobody runs out of breath there.</summary>
    public partial class FirstPersonController
    {
        /// <summary>The red cap from the Bell is on my head: I breathe under water, see further in it and hang still where I stop.</summary>
        public bool RedCap { get; private set; }
        public const float Breath = 27f; /// <summary>For the test: nobody puts a cap on by themselves.</summary>
        public static bool TestBreath; float _air = Breath, _capFar, _risen, _riseFrom; static bool _toldOfAir;
        /// <summary>How much breath I have left (1: all of it).</summary>
        public float Air => _air / Breath;
        /// <summary>Out of breath: the water carries me up.</summary>
        public bool CarriedUp { get; private set; }
        /// <summary>In water I can only be in holding my breath.</summary>
        public bool HoldingBreath => Swimming && !RedCap && SeaTown.Holds(EyePoint) && !SeaTown.InBell(EyePoint) && (aiDriven || !Together.Build.BuildMode.Active);      // (furnishing a shell takes as long as it takes)

        /// <summary>On my head, or back on its hook.</summary>
        public void Cap(bool on)
        {
            if (RedCap == on) return; RedCap = on; WearChanges++; _capFar = 0; if (on) { _air = Breath; CarriedUp = false; }
            if (aiDriven || NetGame.Headless || WornSave.Quiet) return; if (on) UI.Toasts.Say("star", Wearables.Keys(Wearables.KindOf(Wearables.RedCap).how), "wear:" + Wearables.RedCap); else UI.Toasts.Say("star", "The red cap hangs in the Bell again.", "wear:" + Wearables.RedCap);
        }

        /// <summary>Every frame, wet or dry.</summary>
        void SeaStep(float dt)
        {
            if (!aiDriven) SeaTown.Clear = RedCap || Wears(Wearables.Pearl) || Together.Build.BuildMode.Active;
            if (RedCap) { bool near = SeaTown.InBell(EyePoint) || SeaTown.Away(transform.position) < 170f; _capFar = near ? 0 : _capFar + dt; if (_capFar > 12f) Cap(false); }      // (borrowed: it goes back by itself once one is well away)
            else if (aiDriven && !TestBreath && (SeaTown.Holds(EyePoint) || SeaTown.InBell(EyePoint))) Cap(true);      // (a companion who comes along takes one too)
            if (!HoldingBreath) { _air = Mathf.Min(Breath, _air + dt * 6f); if (CarriedUp) { CarriedUp = false; if (!_cc.enabled) _cc.enabled = true; } return; }
            _air -= dt; if (!_toldOfAir && !NetGame.Headless) { _toldOfAir = true; UI.Toasts.Say("star", "You're holding your breath. It lasts about half a minute, then the water carries you up. With a red cap from the Bell you can breathe down here.", "sea:breath"); }
            if (_air <= 0 && !CarriedUp) { CarriedUp = true; _risen = 0; _riseFrom = transform.position.y; }
            if (CarriedUp) _risen += dt;
        }
        // ------------------------------------------------------------------ out of the Bell

        Vector3[] _slip; float _slipAt, _slipLong, _slipUp, _edge; SeaBell _slipBell;
        /// <summary>On my way out of the Bell: over the edge of its floor, under its rim, into open water.</summary>
        public bool SlippingOut => _slip != null;
        /// <summary>What leads out of it: walking on over the edge of its floor, Jump (out and up), Dive (out and down). Use does as well.</summary>
        bool LeavesBell(SeaBell bell, Vector3 wish)
        {
            var at = new Vector3(AboardAt.x, 0, AboardAt.z); var go = Quaternion.Inverse(bell.transform.rotation) * (Quaternion.Euler(0, _yaw, 0) * wish); bool over = at.magnitude > 7.2f && Vector3.Dot(go, at.normalized) > 0.5f; _edge = over ? _edge + Time.deltaTime : 0;
            float up = Controls.Down("jump") ? 1 : Controls.Down("dive") ? -1 : 0; if (up == 0 && _edge < 0.1f) return false; SlipOut(bell, up, up == 0 ? Mathf.Atan2(go.x, go.z) * Mathf.Rad2Deg + bell.transform.eulerAngles.y : _yaw); return true;
        }
        /// <summary>Out of it, and then on: up (1), down (-1) or just out (0).</summary>
        void SlipOut(SeaBell bell, float up, float yaw)
        {
            _slip = bell.WayOut(AboardAt, yaw); _slipBell = bell; _slipUp = up; _slipAt = 0; _edge = 0; _slipLong = 0; for (int i = 1; i < _slip.Length; i++) _slipLong += (_slip[i] - _slip[i - 1]).magnitude;
            LeaveSpot(); Debug.Log($"[Craft] off {bell.key}, {(up > 0 ? "up" : up < 0 ? "down" : "out")}, at {bell.ToWorld(_slip[_slip.Length - 1])}"); Aboard = null; AboardSpeed = 0; _abEase = Vector3.zero; _cc.enabled = false; _velocity = Vector3.zero; _fall = 0;
        }
        /// <summary>The way out of the Bell: true while it has me.</summary>
        bool SlipStep()
        {
            if (_slip == null) return false; if (_slipBell == null || Seated || OnRide || Aboard != null || Down) { _slip = null; if (Aboard == null) _cc.enabled = true; return false; }
            float dt = Time.deltaTime; _slipAt = Mathf.Min(_slipLong, _slipAt + Mathf.Lerp(3.4f, 7f, Mathf.Clamp01(_slipAt / 3f)) * dt); int i = 1; float left = _slipAt; while (i < _slip.Length - 1 && left > (_slip[i] - _slip[i - 1]).magnitude) { left -= (_slip[i] - _slip[i - 1]).magnitude; i++; }
            // (round the corners, not in straight lines)
            float k = Mathf.Clamp01(left / Mathf.Max(0.01f, (_slip[i] - _slip[i - 1]).magnitude)); Vector3 p1 = _slip[i - 1], p2 = _slip[i], p0 = i > 1 ? _slip[i - 2] : p1 * 2 - p2, p3 = i < _slip.Length - 1 ? _slip[i + 1] : p2 * 2 - p1; var at = 0.5f * (2 * p1 + (p2 - p0) * k + (2 * p0 - 5 * p1 + 4 * p2 - p3) * (k * k) + (3 * p1 - p0 - 3 * p2 + p3) * (k * k * k)); if (i <= _slip.Length - 3) at.y = Mathf.Max(at.y, _slipBell.floor);
            var was = transform.position; transform.position = _slipBell.ToWorld(at); transform.rotation = Quaternion.Euler(0, _yaw, 0); _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(0); if (!Swimming && at.y < -0.5f) { Water.Splash(_slipBell.ToWorld(new Vector3(at.x, -0.4f, at.z)), 0.3f); StartSwim(float.NaN); }
            if (dt > 0) _swimV = Vector3.ClampMagnitude((transform.position - was) / dt, 6f); if (_slipAt < _slipLong) return true;
            _slip = null; if (!Swimming) StartSwim(float.NaN); _cc.enabled = true; _lastSafe = transform.position; _swimV = Vector3.ClampMagnitude(_swimV, 3f) + Vector3.up * (_slipUp * 2.2f); SeaTown.LeftBell(); return true;
        }

        /// <summary>Out of breath: up, whatever I had in mind. Under a roof that doesn't let me by for some seconds: out through it.</summary>
        Vector3 UpForAir(Vector3 go)
        {
            if (!CarriedUp) return go; if (_risen > 3f && transform.position.y - _riseFrom < 1.2f * (_risen - 1.5f) && _cc.enabled) _cc.enabled = false; if (!_cc.enabled) transform.position += Vector3.up * (2.8f * Time.deltaTime); return new Vector3(go.x * 0.25f, 2.9f, go.z * 0.25f);
        }
    }
}
