using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>
    /// Where the body faces, kept apart from where the view looks (the wishs of 2026-12-21).
    ///
    /// Behind my head: the mouse swings the camera all round me and I stay as I am; I turn to the camera's way only
    /// when I walk. The wheel brings the camera nearer and further, all the way in to my own eyes and out to a
    /// moderate distance.
    ///
    /// Through my own eyes: turning the view a little turns only my head. Past what a neck does, my feet step my body
    /// round to face it (AvatarBody.TurnSteps makes the steps). Holding the look key, I look over my shoulder and my body
    /// stays as it is, walking on the way it faces; let go, and the view comes back to the front.
    ///
    /// With something in my hands (carried, a tool, a phone, a trolley) my body goes with the view as it always did:
    /// what I hold stays in front of me.
    /// </summary>
    public partial class FirstPersonController
    {
        /// <summary>How far the head turns before the feet must (degrees).</summary>
        public const float NeckRange = 55f;
        /// <summary>Looking over a shoulder, through my own eyes: this far round and no further.</summary>
        public const float ShoulderRange = 150f;
        /// <summary>The camera behind my head, in metres for someone of the usual size: nearest, furthest, and as it starts.</summary>
        public const float ZoomNear = 1.1f, ZoomFar = 7f, ZoomUsual = 2.6f;

        float _bodyYaw, _zoom = ZoomUsual;
        bool _onFoot, _wasOnFoot, _stepping, _lookBack, _zoomRead, _zoomedIn;

        /// <summary>The look key is held: the view turns and my body stays as it is.</summary>
        public bool FreeLook { get; private set; }
        /// <summary>My feet are stepping my body round to where I look.</summary>
        public bool SteppingRound => _stepping;
        /// <summary>How far the view is turned from the way my body faces (degrees, + to the right).</summary>
        public float LookTurn => Mathf.DeltaAngle(transform.eulerAngles.y, _yaw);
        /// <summary>How far the camera is behind my head when it is (metres, for someone of the usual size).</summary>
        public float Zoom => ZoomNow;
        /// <summary>I am on my own feet (not sitting, riding or flying; on a deck, in a tram and in the water too): my body may face another way than I look.</summary>
        public bool OnFoot => _onFoot || _wasOnFoot;

        /// <summary>How far my head (then my shoulders) show that turn. Through my own eyes, as far as a body can. With the
        /// camera behind me and swung round to my front, my face stays to the front: I am not looking that way, the camera is.</summary>
        public float HeadTurn
        {
            get
            {
                float t = LookTurn;
                if (!ThirdPerson) return Mathf.Clamp(t, -115f, 115f);
                return Mathf.Clamp(t, -70f, 70f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(100f, 140f, Mathf.Abs(t))));
            }
        }

        /// <summary>Which way the walking keys go: the way I look, or (looking over my shoulder) the way my body faces.</summary>
        float MoveYaw => FreeLook || _lookBack ? _bodyYaw : _yaw;

        /// <summary>Something has my hands, or my body's facing is part of what I am doing: my body goes with the view.</summary>
        bool BodyWithView()
        {
            if (aiDriven || HandsHeld || Down || _hugFor > 0f || Charge > 0f || OnToy != null) return true;
            if (Together.Games.Holder.Current != null || Together.Build.ShopTrolley.Mine != null) return true;
            var hands = Hands.Instance;
            if (hands != null && (hands.Held != null || hands.FootHeld)) return true;
            var phone = Together.Phone.PhoneDevice.Local;
            return phone != null && phone.Up;
        }

        float? _turnTo;
        /// <summary>Turns my body, never my view, to face a place: for a moment in which the body has something to do
        /// towards somebody (kneeling to them). Only when my body is free to be turned: standing on my own feet, my
        /// hands empty and no phone up; and, through my own eyes, only when I am looking that way already (within what
        /// a neck turns), or my feet would at once step it back round. False when it is left as it was.</summary>
        public bool TurnBodyTo(Vector3 place)
        {
            Vector3 to = place - transform.position; to.y = 0f;
            if (to.sqrMagnitude < 0.01f || aiDriven || Seated || Airborne || !OnFoot || BodyWithView()) return false;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            if (!ThirdPerson && Mathf.Abs(Mathf.DeltaAngle(yaw, _yaw)) > NeckRange - 5f) return false;
            _turnTo = yaw; _stepping = false;
            return true;
        }

        /// <summary>On my feet or in a seat: turns my body as it should go this frame, and says how far the view is turned from it.</summary>
        float FaceBody(Vector3 wish, bool active)
        {
            if (Seated)
            {
                // sitting: the body faces out from the seat and stays put; only the head turns (as far as a neck goes).
                // The camera behind my head goes all the way round.
                FreeLook = _lookBack = _stepping = false;
                float turn = Mathf.DeltaAngle(_seatYaw, _yaw);
                if (!ThirdPerson) { turn = Mathf.Clamp(turn, -115f, 115f); _yaw = _seatYaw + turn; }
                transform.rotation = Quaternion.Euler(0, _seatYaw, 0);
                return turn;
            }
            _onFoot = true;
            if (!_wasOnFoot) { _bodyYaw = transform.eulerAngles.y; _stepping = false; }      // (out of a seat, off a ride, out of the water or the air: as I was left)
            float dt = Time.deltaTime;
            bool strict = BodyWithView();
            bool moving = wish.sqrMagnitude > 0.01f || Airborne;
            FreeLook = !strict && active && Controls.Held("look");
            if (strict) { _bodyYaw = _yaw; _stepping = _lookBack = false; _turnTo = null; }
            else if (FreeLook)
            {
                _stepping = false;
                _lookBack = !ThirdPerson;      // (let go, and the view comes back to the front)
                if (!ThirdPerson) _yaw = _bodyYaw + Mathf.Clamp(Mathf.DeltaAngle(_bodyYaw, _yaw), -ShoulderRange, ShoulderRange);
            }
            else if (_lookBack)
            {
                _yaw = Mathf.MoveTowardsAngle(_yaw, _bodyYaw, 600f * dt);
                if (Mathf.Abs(Mathf.DeltaAngle(_bodyYaw, _yaw)) < 0.5f) { _yaw = _bodyYaw; _lookBack = false; }
            }
            else if (moving)
            {
                // walking: my body comes round to the way I look (the legs are stepping anyway)
                _stepping = false; _turnTo = null;
                _bodyYaw = Mathf.MoveTowardsAngle(_bodyYaw, _yaw, (ThirdPerson ? 540f : 720f) * dt);
            }
            else if (_turnTo.HasValue)
            {
                // a turn asked of my body, not of my view (kneeling to somebody): it comes round to them, and is mine again after
                _stepping = false;
                _bodyYaw = Mathf.MoveTowardsAngle(_bodyYaw, _turnTo.Value, 260f * dt);
                if (Mathf.Abs(Mathf.DeltaAngle(_bodyYaw, _turnTo.Value)) < 0.5f || (!ThirdPerson && Mathf.Abs(Mathf.DeltaAngle(_turnTo.Value, _yaw)) > NeckRange)) _turnTo = null;
            }
            else if (!ThirdPerson)
            {
                // standing, through my own eyes: the head turns first; past what a neck does, the feet step the body round
                float off = Mathf.DeltaAngle(_bodyYaw, _yaw);
                if (Mathf.Abs(off) > NeckRange) _stepping = true;
                if (_stepping)
                {
                    float rate = Mathf.Lerp(200f, 420f, Mathf.InverseLerp(NeckRange, 110f, Mathf.Abs(off)));
                    _bodyYaw = Mathf.MoveTowardsAngle(_bodyYaw, _yaw, rate * dt);
                    off = Mathf.DeltaAngle(_bodyYaw, _yaw);
                    if (Mathf.Abs(off) > 100f) _bodyYaw = _yaw - Mathf.Sign(off) * 100f;      // (a view flung round: the body is never left further behind)
                    if (Mathf.Abs(off) < 3f) _stepping = false;
                }
            }
            else _stepping = false;      // (the camera behind me, standing: it goes all round me and I stay as I am)
            transform.rotation = Quaternion.Euler(0, _bodyYaw, 0);
            return Mathf.DeltaAngle(_bodyYaw, _yaw);
        }

        float _airYaw; bool _airTurning; int _airFrame = -9;
        /// <summary>In the air on wings, in the flying shoes or under the helicopter hat: turns my body as it should go this
        /// frame, and says how far the view is turned from it. Going somewhere, I face the way I look. Hanging still (still), it is as
        /// standing on the ground: the mouse turns my head, and the camera behind me goes round me. With the autopilot holding
        /// my flight my body is locked as it was when I gave it over, and only the view turns: all the way round me with the
        /// camera behind my head, as far as a neck goes through my own eyes. (The wish of 2026-12-24: "the camera being
        /// able to turn while in autopilot is expected... the character should LOCK when autopilot.") Taken back, my body
        /// comes round to the view: it does not jump.</summary>
        float FaceAir(float dt, bool still = false)
        {
            bool lately = _airFrame >= Time.frameCount - 1; _airFrame = Time.frameCount;
            if (AutoOn)
            {
                _airYaw = _autoYaw; _airTurning = true;
                float turn = Mathf.DeltaAngle(_airYaw, _yaw);
                if (!ThirdPerson) { turn = Mathf.Clamp(turn, -115f, 115f); _yaw = _airYaw + turn; }
                transform.rotation = Quaternion.Euler(0, _airYaw, 0);
                return turn;
            }
            if (still && !BodyWithView())
            {
                if (!lately || !_airTurning) { _airYaw = transform.eulerAngles.y; _airTurning = true; _stepping = false; }
                float off = Mathf.DeltaAngle(_airYaw, _yaw);
                if (ThirdPerson) _stepping = false; else if (Mathf.Abs(off) > NeckRange) _stepping = true; else if (Mathf.Abs(off) < 3f) _stepping = false;
                if (_stepping) { _airYaw = Mathf.MoveTowardsAngle(_airYaw, _yaw, Mathf.Lerp(200f, 420f, Mathf.InverseLerp(NeckRange, 110f, Mathf.Abs(off))) * dt); off = Mathf.DeltaAngle(_airYaw, _yaw); if (Mathf.Abs(off) > 100f) { _airYaw = _yaw - Mathf.Sign(off) * 100f; off = Mathf.Sign(off) * 100f; } }
                transform.rotation = Quaternion.Euler(0, _airYaw, 0);
                return off;
            }
            if (_airTurning && lately)
            {
                _airYaw = Mathf.MoveTowardsAngle(_airYaw, _yaw, 540f * dt);
                float left = Mathf.DeltaAngle(_airYaw, _yaw);
                if (Mathf.Abs(left) > 0.5f) { transform.rotation = Quaternion.Euler(0, _airYaw, 0); return left; }
            }
            _airTurning = false;
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            return 0f;
        }

        /// <summary>The wheel: the camera nearer and further. All the way in is my own eyes; from my own eyes, out is behind my head.</summary>
        void ZoomKeys(bool active, bool pointer)
        {
            if (!_zoomRead) { _zoomRead = true; if (!aiDriven && !Together.Net.NetGame.Headless) _zoom = Mathf.Clamp(PlayerPrefs.GetFloat(ZoomKey, ZoomUsual), 0.1f, 100f); }
            var mouse = Mouse.current;
            if (aiDriven || !active || pointer || mouse == null) return;
            float w = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(w) < 0.01f || WheelBusy()) return;
            ZoomStep(w > 0 ? -1 : 1);
        }

        /// <summary>One notch of the wheel: -1 nearer, +1 further.</summary>
        public void ZoomStep(int step)
        {
            if (step == 0) return;
            if (!ThirdPerson)
            {
                if (step > 0) { _zoom = ZoomNearNow; _zoomedIn = false; SetThirdPerson(true); SaveZoom(); }
                return;
            }
            float z = Mathf.Clamp(_zoom, ZoomNearNow, ZoomFarNow) * (step > 0 ? 1.18f : 1f / 1.18f);
            if (z < ZoomNearNow - 0.01f) { _zoomedIn = true; SetThirdPerson(false); return; }      // all the way in: through my own eyes
            _zoom = Mathf.Min(z, ZoomFarNow);
            SaveZoom();
        }

        /// <summary>The camera key: through my own eyes, or behind my head where the wheel last had it (as it starts, if
        /// the wheel was what brought it in to my eyes).</summary>
        void CameraKey()
        {
            if (!ThirdPerson && _zoomedIn) { _zoom = ZoomUsual; _zoomedIn = false; SaveZoom(); }
            SetThirdPerson(!ThirdPerson);
        }

        /// <summary>The nearest the camera comes behind my head: nearer for someone small (for a body 30 cm tall, 20 cm).</summary>
        public float ZoomNearNow => ZoomNear * Mathf.Clamp(eyeHeight / 1.5f, 0.15f, 1.2f);
        /// <summary>The wheel's setting as it is used: between the nearest and the furthest for my size.</summary>
        float ZoomNow => Mathf.Clamp(_zoom, ZoomNearNow, ZoomFarNow);

        /// <summary>(Someone very small may draw the camera back further for their size: 4 metres at least.)</summary>
        public float ZoomFarNow => Mathf.Max(ZoomFar, 4f / Mathf.Max(0.05f, Size));

        /// <summary>(Not "tg.zoom": the camera test of 2026-12-22 left its own last setting under that name. Tests save nothing now.)</summary>
        const string ZoomKey = "tg.camzoom";
        void SaveZoom() { if (!aiDriven && !scripted && !Together.Net.NetGame.Headless && Together.Build.HouseLayout.SaveEnabled) PlayerPrefs.SetFloat(ZoomKey, _zoom); }

        /// <summary>The wheel is doing something else just now: reaching with a hand, moving what I carry, a gun's colour,
        /// a radio's or the TV's loudness, a computer's page, build mode, my drone.</summary>
        bool WheelBusy()
        {
            if (HandsHeld || Together.Build.BuildMode.Active || Together.Games.Holder.Current != null) return true;
            if (Hands.Instance != null && Hands.Instance.Held != null) return true;
            if (Together.Media.Radio.WheelFrame >= Time.frameCount - 1) return true;
            return Together.Phone.WebDisplays.UsingComputer || Together.Fly.Drone.Steering || Together.Fly.Drone.Full;
        }
    }
}
