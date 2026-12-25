using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>What the host's console can do to a player, done by that player's own game: put them somewhere, make
    /// them any size, let them fly (through walls or not), hold them still, change how fast they go. None of it is
    /// kept: it lasts until the host undoes it, or the game is closed, or the guest leaves the room.</summary>
    public partial class FirstPersonController
    {
        /// <summary>Times the usual, for everyone in the room (the console's shared variables).</summary>
        public static float ConsoleJump = 1f, ConsoleGravity = 1f, ConsoleWalk = 1f, ConsoleRun = 1f;

        /// <summary>The size the console has set (0: none; a mushroom still has its say while it lasts).</summary>
        [System.NonSerialized] public float ConsoleSize;
        /// <summary>Flying as in a builder's game: no falling, up with Jump and down with Swim down. Noclip: through walls too.</summary>
        [System.NonSerialized] public bool ConsoleFly, ConsoleNoclip, ConsoleFrozen;
        [System.NonSerialized] public float ConsoleFlySpeed = 12f;
        /// <summary>Times my own speed (the console's "speed").</summary>
        [System.NonSerialized] public float ConsoleSpeed = 1f;
        /// <summary>Where I was before the console last moved me.</summary>
        public Vector3? ConsoleBack { get; private set; }

        float _conSize = 1f, _walk0 = -1f, _run0 = -1f; bool _conClip, _conSized;

        /// <summary>Puts me somewhere at once, out of whatever I was sitting on or riding. yaw: which way I then face.</summary>
        public void ConsoleWarp(Vector3 to, float? yaw = null)
        {
            ConsoleBack = transform.position;
            if (Seated) StandUp();
            if (OnToy != null) ToyOff();
            if (Soaring) Alight();
            if (Winging) Fold();
            Warp(to);
            if (!_cc.enabled && !_conClip) _cc.enabled = true;
            if (_conClip) { _cc.enabled = false; transform.position = to; }
            _lastSafe = to;
            if (yaw.HasValue) { _yaw = yaw.Value; _bodyYaw = yaw.Value; transform.rotation = Quaternion.Euler(0, _yaw, 0); }
            Debug.Log($"[Console] moved to {to.x:0.0}, {to.y:0.0}, {to.z:0.0}");
        }

        /// <summary>Mushrooms out of me, and my own size again.</summary>
        public void ConsoleSober() { Mushrooms = 0; _growLeft = 0; ConsoleSize = 0; }

        /// <summary>Everything the console did to me is undone.</summary>
        public void ConsoleClear()
        {
            ConsoleSize = 0; ConsoleFly = ConsoleNoclip = ConsoleFrozen = false; ConsoleSpeed = 1f; ConsoleFlySpeed = 12f;
        }

        /// <summary>A frame of what the console has set. True if it has moved me (nothing else should).</summary>
        bool ConsoleStep(Vector3 wish, bool active)
        {
            float dt = Time.deltaTime;
            // how fast I go on my feet
            if (_walk0 < 0f) { _walk0 = walkSpeed; _run0 = runSpeed; }
            float pace = Mathf.Clamp(ConsoleSpeed, 0.05f, 40f);
            walkSpeed = _walk0 * Mathf.Clamp(ConsoleWalk, 0.05f, 40f) * pace; runSpeed = _run0 * Mathf.Clamp(ConsoleRun, 0.05f, 40f) * pace;

            // my size (eased, as a mushroom's is; GrowStep has just taken a little of it back, and this puts it right)
            if (ConsoleSize > 0f && Mushrooms == 0 && _faint <= 0f)
            {
                if (!_conSized) { _conSized = true; _conSize = Size; }
                float to = Mathf.Clamp(ConsoleSize, 0.1f, 64f);
                _conSize = Mathf.Abs(_conSize - to) < 0.002f ? to : Mathf.Exp(Mathf.MoveTowards(Mathf.Log(_conSize), Mathf.Log(to), 1.6f * dt));
                SetSize(_conSize);
                if (_conSize < 1f && !aiDriven && !NetGame.Headless && _near0 > 0f && !Together.Fly.Drone.Full) { var cam = Camera.main; if (cam != null) cam.nearClipPlane = Mathf.Max(0.01f, _near0 * _conSize); }
            }
            else _conSized = false;

            if (ConsoleFrozen && !OnRide && Aboard == null)      // (on a ride or aboard something that moves, they go with it: held still once they are off)
            {
                _velocity = Vector3.zero; _fall = 0; _lastFall = 0;
                PlaceHead(FaceBody(Vector3.zero, active));
                return true;
            }
            bool fly = (ConsoleFly || ConsoleNoclip) && !Seated && !OnRide && Aboard == null && !Down && !Soaring && !Winging && OnToy == null && !Handstanding;
            if (!fly)
            {
                if (_conClip) { _conClip = false; _cc.enabled = true; }
                return false;
            }
            if (Swimming) StopSwim();
            // (flat: the way I mean to go in my own space, as walking has it; go: the same in the world, with up and down)
            Vector3 go, flat = Vector3.zero;
            if (aiDriven) { flat = Vector3.ClampMagnitude(new Vector3(aiMove.x, 0, aiMove.z), 1f); go = Quaternion.Euler(0, _yaw, 0) * flat + Vector3.up * Mathf.Clamp(aiClimb, -1f, 1f); }
            else if (active)
            {
                float x = (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0), z = (Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0);
                float up = (Controls.Held("jump") ? 1 : 0) - (Controls.Held("dive") ? 1 : 0);
                flat = Vector3.ClampMagnitude(new Vector3(x, 0, z), 1f);
                go = Quaternion.Euler(_pitch, _yaw, 0) * flat + Vector3.up * up;
                if (Controls.Held("run")) go *= 3f;
            }
            else go = Vector3.zero;
            var move = go * (Mathf.Clamp(ConsoleFlySpeed, 0.5f, 400f) * Mathf.Max(1f, Pace) * dt);
            if (ConsoleNoclip)
            {
                if (!_conClip) { _conClip = true; _cc.enabled = false; }
                transform.position += move;
            }
            else
            {
                if (_conClip) { _conClip = false; _cc.enabled = true; }
                _cc.Move(move);
            }
            _velocity = Vector3.zero; _fall = 0; _lastFall = 0; _lastSafe = transform.position;
            if (Airborne || Tumble != Quaternion.identity) StopTumbling();
            float headTurn = FaceBody(flat, active);
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt));
            PlaceHead(headTurn);
            return true;
        }
    }
}
