using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>
    /// The cinematic camera (asked for on 2026-12-24: "please also add a cinematic camera option, you know the type I
    /// mean?"). What she said yes to on the card: the film view where the game films ME and changes shot by itself;
    /// black bars at the top and bottom; the map, hints and everything else on the screen hidden while it is on; I keep
    /// walking and steering as normal; moving the mouse gives my own camera straight back; and it comes on by itself
    /// when the autopilot has held a course for a while. And in the wish on that card: "make sure each cinematic
    /// camera is from a fixed point, changing direction to point at the player, like you'd imagine the cameras at a
    /// racetrack".
    ///
    /// So every shot is a camera that STANDS STILL: low by the way I am going, at head height beside it, up on a roof
    /// or a pole, far off with a long lens, in the air beside a flight, in a corner of the room I am in. It only turns
    /// to keep me in its picture, and closes and opens its lens as I come and go, as the cameras round a racetrack do.
    /// None of them travels with me. The next one ahead takes over, with a cut, when I am past this one and getting
    /// small, when something comes between us, or when it has had the picture for a few seconds.
    ///
    /// While it is on I am what I am with the camera behind my head (my own head is drawn, my face and body go by the
    /// way I look, never by where this camera is), my ears stay on my own head, and whatever goes by ME goes on going
    /// by me. Its key again gives my own camera back; so does the mouse (moved, a button, the wheel) and every key
    /// that is not for moving, flying, talking, typing a line or an emote: that key then does what it always does,
    /// with my own view.
    /// Nothing that needs my own eyes can be on with it: the phone, my hands, a scope, building, my drone, a menu.
    /// </summary>
    public partial class FirstPersonController
    {
        /// <summary>The cinematic camera has the picture.</summary>
        public bool Cine { get; private set; }

        public const int CineLow = 0, CineEye = 1, CineHigh = 2, CineFar = 3, CineOnWay = 4, CineAloft = 5, CineRoom = 6, CineBehind = 7;
        public static readonly string[] CineNames = { "low beside my way", "at head height beside my way", "up high", "far off with a long lens", "low, right by my way", "in the air beside my flight", "in the room with me", "behind me" };

        /// <summary>One camera: where it stands (it never moves), how many of my own heights fit in its picture, how
        /// far its lens closes and opens (degrees), how far off I may get before the next takes over, and how long it
        /// has the picture at most.</summary>
        public struct CineShot { public Vector3 at; public int kind; public float frame, fovMin, fovMax, far, until; }

        /// <summary>The camera that has the picture now, how many there have been since it came on, and why the last cut was made.</summary>
        public CineShot CineNow => _shot;
        public int CineShots { get; private set; }
        public string CineWhy { get; private set; } = "";
        /// <summary>How wide its lens is just now (degrees).</summary>
        public float CineFov => _cineFov;
        /// <summary>For tests: every cut is written in the log.</summary>
        public static bool CineTrace;
        /// <summary>How long the autopilot holds my course before the cinematic camera comes on by itself, and how long
        /// the mouse must have been left alone by then: at first, and after I have taken my own camera back.</summary>
        public static float CineAutoAfter = 12f, CineAutoQuiet = 8f, CineAutoAgain = 25f;
        /// <summary>For tests: the setting, without what is saved being touched.</summary>
        public static bool? CineAutoForTest;
        /// <summary>A silent test run flies on autopilot for minutes and measures where the camera is: it never comes
        /// on by itself there unless the test asks (it did, in the middle of the older camera test's measuring).</summary>
        static readonly bool CineTestRun = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        static bool CineAuto => CineAutoForTest ?? (!CineTestRun && UI.Settings.CineAuto);

        CineShot _shot;
        Vector3 _cineAt, _cineAim, _cineV, _cineWas;
        Quaternion _cineRot = Quaternion.identity;
        float _cineFov = 60f, _cineBaseFov = 60f, _cineSince, _cineLost, _cineMouse, _cineQuiet, _cineAutoSince, _cineHudAt, _cineGrace, _lastHeadTurn;
        bool _cineWasFirst, _cineFresh, _cineHidHud, _cineAutoWas, _cineAutoOff, _cineTookBack, _cineVKnown, _cineJumped, _cineByItself;
        int _cineSide = 1, _cineEndFrame = -9, _cineLastKind = -1, _cineTold;
        Camera _cineCam; CineFirst _cineFirst; Transform _cineCarrier;

        /// <summary>What a camera looks at: my chest, a little under my head.</summary>
        Vector3 CineTarget => HeadPoint - Vector3.up * (0.2f * CineTall);
        float CineTall => Mathf.Max(0.25f, eyeHeight * Size * 1.1f);

        // ------------------------------------------------------------------ on and off

        /// <summary>Why it can't come on just now (null: it can).</summary>
        string CineCant(bool active, bool pointer)
        {
            if (head == null) return "not now";
            // (typing a line needs no eyes of mine: the picture stays while I type, and what I type is drawn over it.
            // A menu, the console, another window in front of the game: not then)
            if (!active && !(Together.Net.NetGame.ChatHasKeys && !Together.Console.HasKeys)) return "not now";
            var phone = Together.Phone.PhoneDevice.Local;
            if (pointer || (phone != null && phone.Up)) return "Put your phone away first: you could not see it from out there.";
            if (HandsHeld) return "Let go of your hands first.";
            if (WearZooming || Together.Games.Aim.Part > 0.01f) return "Not while you are looking through a lens of your own.";
            if (Together.Build.BuildMode.Active) return "Not while you are building.";
            if (Together.Fly.Drone.Steering || Together.Fly.Drone.Full) return "Not while you are flying your drone.";
            if (Together.Phone.WebDisplays.UsingComputer) return "Not while you are at the computer.";
            return null;
        }

        /// <summary>The cinematic camera takes the picture. False when it can't (no camera to take).</summary>
        public bool CineOn(bool byItself = false)
        {
            if (Cine) return true;
            var cam = head != null ? head.GetComponent<Camera>() : null;
            if (cam == null) return false;
            _cineCam = cam; _cineBaseFov = cam.fieldOfView;
            // (I am seen from outside: my own head is drawn, and my face goes by my body, as with the camera behind me.
            // Not written down as my choice of view: it is given back as it was.)
            _cineWasFirst = !ThirdPerson; ThirdPerson = true;
            Cine = true; _cineByItself = byItself; _cineLastKind = -1; _cineMouse = 0; _cineGrace = Time.unscaledTime + 0.35f; CineShots = 0; _cineJumped = false;
            if (_cineFirst == null) { _cineFirst = gameObject.AddComponent<CineFirst>(); _cineFirst.me = this; gameObject.AddComponent<CineLast>().me = this; }
            CineCut(byItself ? "the autopilot has held my course for a while" : "its key");
            _cineHidHud = Together.Console.HudShown;
            if (_cineHidHud) Together.Console.ShowHud(false, true);
            _cineHudAt = Time.unscaledTime + 0.7f;
            // (how to get out of it is said in the lower bar for a few seconds: the first few times, and whenever it came on by itself)
            bool say = byItself || _cineTold < 3; if (say) _cineTold++;
            UI.CineBars.Show(true, say ? $"{Controls.Name("cine")} or the mouse gives your own camera back" : null);
            Debug.Log($"[Cine] on ({(byItself ? "by itself, on autopilot" : "by its key")}) at {transform.position}");
            return true;
        }

        /// <summary>My own camera again, at once.</summary>
        public void CineOff(string why = null)
        {
            if (!Cine) return;
            Cine = false; _cineEndFrame = Time.frameCount;
            _cineQuiet = 0f;      // (how long the mouse has been left alone counts from now: it came on again at once)
            if (_cineWasFirst) ThirdPerson = false;
            if (_cineCam != null) _cineCam.fieldOfView = _cineBaseFov;
            if (_cineHidHud && !Together.Console.HudShown) Together.Console.ShowHud(true);
            UI.CineBars.Show(false, null);
            PlaceHead(_lastHeadTurn);      // (now: whatever asked for my own camera reads it this very frame)
            Debug.Log($"[Cine] off{(why != null ? ": " + why : "")} after {CineShots} cameras");
        }

        void OnDisable() { if (Cine) CineOff("I am gone"); }

        /// <summary>The keys that do not give my own camera back: moving, flying, talking, typing a line, an emote, the time of day.</summary>
        static bool CineKeeps(string id) => id == "forward" || id == "back" || id == "left" || id == "right" || id == "run" || id == "jump" || id == "dive"
            || id == "autopilot" || id == "talk" || id == "mic" || id == "chat" || id == "cine" || id.StartsWith("emote_") || id.StartsWith("mood_");

        /// <summary>Before anything else in the frame (CineFirst): the mouse or a key gives my own camera back, so that
        /// whatever that key does, it does with my own view and not with a camera across the road.</summary>
        internal void CineEarly()
        {
            if (!Cine) return;
            var mouse = Mouse.current;
            if (mouse != null && Time.unscaledTime > _cineGrace)
            {
                // (a real move of the hand, not the mouse settling: what it moved lately, fading in a sixth of a second)
                _cineMouse = _cineMouse * Mathf.Exp(-6f * Time.unscaledDeltaTime) + mouse.delta.ReadValue().magnitude;
                if (_cineMouse > 26f || mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame || Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f)
                { _cineTookBack = true; CineOff("the mouse"); return; }
            }
            if (Controls.Down("cine")) { _cineAutoOff = true; CineOff("its key"); return; }
            foreach (var a in Controls.All)
                if (!CineKeeps(a.id) && Controls.Down(a.id)) { _cineTookBack = true; CineOff("the key for " + a.id); return; }
        }
        /// <summary>For tests: the mouse moved this many dots.</summary>
        public void CineMouseForTest(float dots) { _cineMouse += dots; _cineGrace = 0f; }

        /// <summary>Every frame, when the keys are known: on by its key, on by itself, off when something needs my own
        /// eyes; and while it is on, the cut to the next camera when it is due.</summary>
        void CineStep(bool active, bool pointer)
        {
            float dt = Time.deltaTime;
            if (aiDriven && !_autoTest) { if (Cine) CineOff(); return; }      // (a companion films nobody; a test flies as one does, and says so)
            // how I am moving, whatever carries me: where the next camera stands goes by it
            var p = transform.position;
            if (_cineVKnown && dt > 1e-5f)
            {
                var v = (p - _cineWas) / dt;
                if (v.sqrMagnitude < 150f * 150f) _cineV = Vector3.Lerp(_cineV, v, 1f - Mathf.Exp(-5f * dt)); else { _cineJumped = true; _cineV = Vector3.zero; }
            }
            _cineWas = p; _cineVKnown = true;
            bool auto = AutoOn;
            if (auto && !_cineAutoWas) { _cineAutoSince = Time.time; _cineAutoOff = false; _cineTookBack = false; }
            _cineAutoWas = auto;
            string cant = CineCant(active, pointer);
            if (Cine)
            {
                if (cant != null) { CineOff("something needs my own eyes"); return; }
                // (the one the autopilot brought goes with it: let go, landed, or flown into something, I steer
                // again and see where. One brought on by its key is mine, and stays)
                if (_cineByItself && !auto) { CineOff("the autopilot let go"); return; }
                CineShotStep(dt);
                // (what comes up on the screen while it is on is put away too: a new hint, the autopilot's line)
                if (_cineHidHud && Time.unscaledTime > _cineHudAt) { _cineHudAt = Time.unscaledTime + 0.7f; Together.Console.ShowHud(false, true); }
                return;
            }
            if (_cineEndFrame == Time.frameCount) return;      // (the key that gave my camera back does not take it again)
            if (active && Controls.Down("cine"))
            {
                if (cant == null) CineOn(false); else UI.Toasts.Say("star", cant, "cine");
                return;
            }
            // by itself: the autopilot has held my course for a while, and I have left the mouse alone
            var mouse = Mouse.current;
            bool quiet = mouse == null || (mouse.delta.ReadValue().sqrMagnitude < 4f && !mouse.leftButton.isPressed && !mouse.rightButton.isPressed && Mathf.Abs(mouse.scroll.ReadValue().y) < 0.01f);
            _cineQuiet = quiet && cant == null ? _cineQuiet + Time.unscaledDeltaTime : 0f;
            if (auto && cant == null && !_cineAutoOff && CineAuto && Time.time - _cineAutoSince > CineAutoAfter && _cineQuiet > (_cineTookBack ? CineAutoAgain : CineAutoQuiet)) CineOn(true);
        }

        /// <summary>The camera key, pressed in the frame the cinematic camera was given up: that press was for giving it up.</summary>
        bool CineAteKey => _cineEndFrame == Time.frameCount;

        // ------------------------------------------------------------------ the camera that has the picture

        static readonly RaycastHit[] _cineHits = new RaycastHit[24];
        static readonly Collider[] _cineIn = new Collider[12];

        /// <summary>Part of me, or of what carries me (my ride, my wings, the craft or lift I am in, the toy I am on):
        /// no wall between a camera and me. A tram is filmed from outside with me in it.</summary>
        bool CineMine(Collider c)
        {
            var t = c.transform;
            if (t.IsChildOf(transform)) return true;
            if (_cineCarrier != null && t.IsChildOf(_cineCarrier)) return true;
            if (Riding != null && t.IsChildOf(Riding.transform)) return true;
            if (Aboard != null && t.IsChildOf(Aboard.transform)) return true;
            if (OnToy != null && t.IsChildOf(OnToy.transform)) return true;
            return Worn != null && t.IsChildOf(Worn.transform);
        }

        /// <summary>Nothing between a camera's place and a point but air (and me, and what carries me).</summary>
        bool CineSees(Vector3 from, Vector3 to)
        {
            var d = to - from; float far = d.magnitude; if (far < 0.25f) return false;
            int n = Physics.RaycastNonAlloc(from, d / far, _cineHits, Mathf.Max(0.05f, far - 0.12f), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!CineMine(_cineHits[i].collider)) return false;
            return n < _cineHits.Length;
        }

        /// <summary>Room for a camera here: it is not in a wall, a tree, a car.</summary>
        bool CineRoomFor(Vector3 at, float round)
        {
            int n = Physics.OverlapSphereNonAlloc(at, round, _cineIn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!CineMine(_cineIn[i])) return false;
            return n < _cineIn.Length;
        }

        /// <summary>The top of whatever is on this spot of the map, under a height: the ground, a roof, the water.</summary>
        bool CineSurface(float x, float z, float from, out float y)
        {
            y = 0; bool any = false;
            int n = Physics.RaycastNonAlloc(new Vector3(x, from, z), Vector3.down, _cineHits, 600f, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue;
            for (int i = 0; i < n; i++) if (_cineHits[i].distance < best && !CineMine(_cineHits[i].collider)) { best = _cineHits[i].distance; y = _cineHits[i].point.y; any = true; }
            foreach (var b in Water.Bodies) if (b.At(new Vector3(x, from, z), out float s, out _) && s < from && (!any || s > y)) { y = s; any = true; }
            return any;
        }

        /// <summary>While it has the picture: is it time for the next camera?</summary>
        void CineShotStep(float dt)
        {
            float age = Time.time - _cineSince, S = Mathf.Clamp(Size, 0.25f, 8f);
            var chest = CineTarget; var to = chest - _cineAt; float dist = to.magnitude;
            _cineLost = CineSees(_cineAt, chest) ? 0f : _cineLost + dt;
            float away = dist > 0.01f ? Vector3.Dot(_cineV, to / dist) : 0f, speed = _cineV.magnitude;      // (how fast I am leaving it)
            string why = null;
            if (_cineJumped) why = "I was put somewhere else";
            else if (_cineLost > 0.5f && age > 0.7f) why = "something came between us";
            else if (age > _shot.until) why = "it had had the picture long enough";
            else if (age > 1.5f && dist > _shot.far) why = "I was too far off for its lens";
            // (past it: it has turned with me as I went by, and now sees my back going away. As round a racetrack,
            // the next one ahead takes over. It was: only when I was half its lens's reach away, which for a camera
            // up high is 58 m: one camera had a whole 90 m run)
            else if (age > 2.6f && speed > 1f && away > 0.82f * speed && dist > 4f * S) why = "I was past it and going away";
            else if (age > 0.4f && dist < 0.5f * S) why = "I was on top of it";
            if (why != null) CineCut(why);
        }

        /// <summary>The next camera: the best of a couple of dozen places looked at, or (none of them any good, in a
        /// cupboard) where the camera behind my head would be, standing still.</summary>
        void CineCut(string why)
        {
            _cineJumped = false;
            // what carries me, if I only stand in it: a lift's car, a tram's floor
            _cineCarrier = null;
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var under, 1.2f, ~0, QueryTriggerInteraction.Ignore) && !under.collider.transform.IsChildOf(transform))
            {
                var craft = under.collider.GetComponentInParent<Together.Fly.Craft>(); var car = under.collider.GetComponentInParent<Together.Build.LiftCar>(); var ride = under.collider.GetComponentInParent<Together.Build.Ride>();
                _cineCarrier = craft != null ? craft.transform : car != null ? car.transform : ride != null ? ride.transform : null;
            }
            if (!CineFind(out var s))
            {
                float S = Mathf.Clamp(Size, 0.25f, 8f); var chest = CineTarget;
                var pivot = chest + Vector3.up * (0.3f * S); var back = -(Quaternion.Euler(12f, _yaw, 0) * Vector3.forward); float d = 3.6f * S;
                int n = Physics.SphereCastNonAlloc(pivot, 0.2f * Mathf.Min(S, 4f), back, _cineHits, d, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (!CineMine(_cineHits[i].collider)) d = Mathf.Min(d, Mathf.Max(0.35f, _cineHits[i].distance - 0.05f));
                s = new CineShot { at = pivot + back * d, kind = CineBehind, frame = 3f, fovMin = 30f, fovMax = 66f, until = 3.5f };
            }
            s.far = s.frame * CineTall * 0.5f / Mathf.Tan(s.fovMin * 0.5f * Mathf.Deg2Rad) * 1.25f;
            _shot = s; _cineAt = s.at; _cineSince = Time.time; _cineLost = 0f; _cineFresh = true; _cineLastKind = s.kind; CineShots++; CineWhy = why;
            var side = Vector3.Cross(Vector3.up, new Vector3(_cineV.x, 0, _cineV.z));
            if (side.sqrMagnitude > 0.2f) _cineSide = Vector3.Dot(side, s.at - transform.position) >= 0f ? 1 : -1;
            CineAim(0f);
            if (CineTrace) Debug.Log($"[Cine] camera {CineShots}: {CineNames[s.kind]}, at {s.at}, {Vector3.Distance(s.at, CineTarget):0.0} m from me ({why}); I go {_cineV.magnitude:0.0} m/s");
        }

        /// <summary>Looks at a couple of dozen places a camera could stand for the way I am going, and takes the best.</summary>
        bool CineFind(out CineShot best)
        {
            best = default; float bestScore = float.NegativeInfinity;
            float S = Mathf.Clamp(Size, 0.25f, 8f), tall = CineTall;
            Vector3 me = transform.position, chest = CineTarget, v = _cineV; float speed = v.magnitude;
            var flat = new Vector3(v.x, 0, v.z); bool moving = flat.magnitude > 0.7f || Mathf.Abs(v.y) > 1.5f;
            // under a roof (a room, a tunnel, under a bridge): the cameras are in there with me. Up in the air: beside my flight, and on the ground and the roofs under it.
            bool roofed = false; int n = Physics.RaycastNonAlloc(chest, Vector3.up, _cineHits, 14f * S, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!CineMine(_cineHits[i].collider)) { roofed = true; break; }
            float aloft = CineSurface(me.x, me.z, me.y + 0.5f * S, out float groundY) ? me.y - groundY : 0f;
            bool flying = !roofed && aloft > 7f * S;

            for (int k = 0; k < 26; k++)
            {
                int kind = roofed ? (k % 3 == 0 ? (k % 2 == 0 ? CineLow : CineEye) : CineRoom)
                    : flying ? (k % 5 < 2 ? CineAloft : k % 5 == 2 ? CineFar : k % 5 == 3 ? CineHigh : CineLow)
                    : (k % 6 == 0 ? CineFar : k % 6 == 1 || k % 6 == 4 ? CineLow : k % 6 == 2 ? CineEye : k % 6 == 3 ? CineHigh : CineOnWay);
                var dir = flat.magnitude > 0.7f ? flat.normalized : Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
                var right = new Vector3(dir.z, 0, -dir.x);
                int side = Random.value < 0.68f ? -_cineSide : _cineSide;      // (mostly from the other side than the last one)
                float T = Random.Range(1.5f, 4.2f), ahead = moving ? Mathf.Clamp(flat.magnitude * T, 0f, 260f) : 0f;
                float quick = 1f + speed / 14f, lateral, h; var c = new CineShot { kind = kind, until = Random.Range(6.5f, 11f) };
                switch (kind)
                {
                    case CineLow: lateral = Random.Range(2.2f, 6.5f) * S * quick; h = Random.Range(0.3f, 0.8f) * S; c.frame = 3.4f; c.fovMin = 16f; c.fovMax = 62f; break;
                    case CineEye: lateral = Random.Range(4f, 11f) * S * quick; h = Random.Range(1.4f, 1.8f) * S; c.frame = 4.6f; c.fovMin = 11f; c.fovMax = 55f; break;
                    case CineHigh: lateral = Random.Range(8f, 30f) * Mathf.Max(1f, S) * quick; h = Random.Range(1.5f, 7f); c.frame = 6.5f; c.fovMin = 7f; c.fovMax = 48f; break;
                    case CineFar: lateral = Random.Range(45f, 130f) * Mathf.Max(1f, S); h = Random.Range(2f, 12f); ahead *= 0.6f; c.frame = 5.5f; c.fovMin = 3f; c.fovMax = 26f; break;
                    case CineOnWay: lateral = Random.Range(0.9f, 1.6f) * S; h = Random.Range(0.35f, 1f) * S; ahead = moving ? Mathf.Max(5f * S, flat.magnitude * Random.Range(2.5f, 5f)) : Random.Range(3f, 6f) * S; c.frame = 2.8f; c.fovMin = 22f; c.fovMax = 66f; break;
                    case CineAloft: lateral = Random.Range(7f, 28f) * Mathf.Max(1f, S) * (1f + speed / 20f); h = Random.Range(-7f, 6f); c.frame = 4.6f; c.fovMin = 9f; c.fovMax = 55f; break;
                    default: lateral = Random.Range(1.8f, 6.5f) * S; h = Random.Range(0.35f, 2.3f) * S; ahead = moving ? Mathf.Min(ahead, flat.magnitude * 1.5f) : 0f; c.frame = 2.6f; c.fovMin = 28f; c.fovMax = 68f; break;
                }
                // (standing still: all round me. In a room: any way from where I shall be)
                Vector3 off = moving && kind != CineRoom ? right * (side * lateral) : Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * lateral;
                var spot = me + dir * ahead + off;
                if (kind == CineAloft) c.at = new Vector3(spot.x, chest.y + v.y * T + h, spot.z);
                else if (kind == CineRoom) c.at = new Vector3(spot.x, me.y + h, spot.z);
                else
                {
                    // on whatever is there: the ground, a roof, the water (low ones not on something over my head)
                    float from = kind == CineHigh || kind == CineFar ? chest.y + 60f : chest.y + 2.5f * S;
                    if (!CineSurface(spot.x, spot.z, from, out float sy)) continue;
                    if ((kind == CineLow || kind == CineEye || kind == CineOnWay) && sy > chest.y + 1.5f * S) continue;
                    c.at = new Vector3(spot.x, sy + h, spot.z);
                }
                if (kind == CineAloft && CineSurface(c.at.x, c.at.z, c.at.y + 1f, out float below) && c.at.y - below < 3f) continue;
                if (!CineRoomFor(c.at, 0.28f)) continue;
                // it can frame me from there: not on top of me, not so far that its longest lens leaves me a dot
                float reach = c.frame * tall * 0.5f / Mathf.Tan(c.fovMin * 0.5f * Mathf.Deg2Rad), d0 = Vector3.Distance(c.at, chest);
                if (d0 < 1.3f * S || d0 > reach * 1.5f) continue;
                if (!CineSees(c.at, chest)) continue;
                // and it will go on seeing me: where I shall be in half a second, one, two, three, four and a half
                int seen = 0; float nearest = d0;
                if (moving)
                {
                    foreach (float t in CineAheads) { var at = chest + v * t; float d = Vector3.Distance(c.at, at); nearest = Mathf.Min(nearest, d); if (d < reach * 1.3f && CineSees(c.at, at)) seen++; }
                    if (seen < 2) continue;
                    if (kind != CineOnWay && nearest < 0.8f * S) continue;      // (I would run it down)
                }
                else seen = CineAheads.Length;
                float score = 2.5f * seen / CineAheads.Length + (kind != _cineLastKind ? 1.2f : 0f) + (side != _cineSide ? 0.4f : 0f) + Random.Range(0f, 0.6f);
                if (moving && Vector3.Dot(dir, c.at - me) > 0f) score += 0.8f;      // (ahead of me: I come to it)
                if (score > bestScore) { bestScore = score; best = c; }
            }
            return bestScore > float.NegativeInfinity;
        }
        static readonly float[] CineAheads = { 0.5f, 1f, 2f, 3f, 4.5f };

        /// <summary>The camera's turn of the head and its lens this frame: it keeps me in its picture a moment late, as
        /// a hand on a camera does, and I fill the same share of the picture as I come and go, within what its lens does.</summary>
        void CineAim(float dt)
        {
            var want = CineTarget + _cineV * 0.1f;
            _cineAim = _cineFresh || dt <= 0f ? want : Vector3.Lerp(_cineAim, want, 1f - Mathf.Exp(-9f * dt));
            var to = _cineAim - _cineAt; if (to.sqrMagnitude < 0.01f) to = transform.forward;
            var up = Mathf.Abs(Vector3.Dot(to.normalized, Vector3.up)) > 0.995f ? transform.forward : Vector3.up;      // (right under me, or over me: no way up to go by)
            _cineRot = Quaternion.LookRotation(to, up);
            float fov = Mathf.Clamp(2f * Mathf.Atan(_shot.frame * CineTall * 0.5f / Mathf.Max(0.3f, to.magnitude)) * Mathf.Rad2Deg, _shot.fovMin, _shot.fovMax);
            _cineFov = _cineFresh || dt <= 0f ? fov : Mathf.Lerp(_cineFov, fov, 1f - Mathf.Exp(-3.2f * dt));
            _cineFresh = false;
        }

        /// <summary>Puts the picture's camera where the cinematic one stands. Asked for whenever my own camera has just
        /// been placed, first thing after everybody has moved, and last thing before the picture is drawn (the camera
        /// is a part of me, and moves when I am moved: it is put back).</summary>
        internal void CinePlace(bool aim)
        {
            if (!Cine || head == null) return;
            if (aim) CineAim(Time.deltaTime);
            head.SetPositionAndRotation(_cineAt, _cineRot);
            if (_cineCam != null) _cineCam.fieldOfView = _cineFov;
            if (_ears != null) _ears.position = HeadPoint;      // (my ears are on my own head, turned as the picture is)
        }

        /// <summary>For tests: why it could not be on just now, were the keys mine (active) or not (null: it could).</summary>
        public string CineCantForTest(bool active) => CineCant(active, false);
        /// <summary>For tests: as the key does, and how I am going (a test may fly me by script).</summary>
        public bool CineForTest(bool on) { if (on) return CineOn(false); CineOff("the test"); return true; }
        public Vector3 CineVelocity => _cineV;
    }

    /// <summary>First thing in a frame, before any other script: a key or the mouse that gives my own camera back has
    /// given it back before anything reads where the camera is. And first thing after everybody has moved: the
    /// cinematic camera is where it stands before anything turns to face the camera.</summary>
    [DefaultExecutionOrder(-900)]
    public class CineFirst : MonoBehaviour
    {
        public FirstPersonController me;
        void Update() { using var tookHere = Hitches.Took("camera"); if (me != null) me.CineEarly(); }
        void LateUpdate() { using var tookHere = Hitches.Took("camera"); if (me != null) me.CinePlace(false); }
    }

    /// <summary>Last thing before the picture is drawn: the cinematic camera turns to where I am now, and stands where it stands.</summary>
    [DefaultExecutionOrder(20000)]
    public class CineLast : MonoBehaviour
    {
        public FirstPersonController me;
        void LateUpdate() { using var tookHere = Hitches.Took("camera"); if (me != null) me.CinePlace(true); }
    }
}
