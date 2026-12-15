using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Net
{
    /// <summary>Who is really at their game. A game left running with nobody at it says so to the others, so the
    /// companions know when there is nobody to stay up for (they only ever get sleepy then).</summary>
    public partial class NetGame
    {
        /// <summary>Nobody has touched the game, talked, or had a film on in front of them for this long: away.</summary>
        const float AwayAfter = 600f;
        const float AwaySayEvery = 60f;

        float _lastActive, _awaySaidAt = -999f, _awayAfter = AwayAfter;
        bool _away, _awaySetUp, _awayTest;
        readonly Dictionary<byte, float> _awayHeard = new Dictionary<byte, float>();

        void AwayUpdate()
        {
            if (!_awaySetUp)
            {
                _awaySetUp = true;
                _lastActive = Time.unscaledTime;
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-tg-away-test");      // test: "here" until this many seconds in, then away for as long again
                if (i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], out var s)) { _awayTest = true; _awayAfter = s; }
                EnvelopeReceived += (from, kind, header, data) =>
                {
                    if (kind != "life.away") return;
                    if (header == "1") _awayHeard[from] = Time.unscaledTime; else _awayHeard.Remove(from);
                };
            }
            if (Headless || !InRoom) return;
            float now = Time.unscaledTime;
            if (_awayTest) { if (_roomSince <= 0f) _roomSince = now; float t = now - _roomSince; _lastActive = t > _awayAfter && t < _awayAfter * 2f ? now - _awayAfter - 1f : now; }
            else if (_autoTest || Touched()) _lastActive = now;
            bool away = now - _lastActive > _awayAfter;
            if (away == _away && !(away && now - _awaySaidAt > AwaySayEvery)) return;
            if (away != _away) Debug.Log(away ? "[Net] nobody is at this game: saying so" : "[Net] somebody is at this game again");
            _away = away; _awaySaidAt = now;
            SendEnvelope(Everyone, "life.away", away ? "1" : "0");
        }

        float _roomSince;

        bool Touched()
        {
            if (Talking) return true;
            var k = Keyboard.current; if (k != null && k.anyKey.isPressed) return true;
            var m = Mouse.current;
            if (m != null && (m.delta.ReadValue().sqrMagnitude > 0.5f || m.scroll.ReadValue().sqrMagnitude > 0f || m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed)) return true;
            foreach (var g in Gamepad.all)
                if (g.leftStick.ReadValue().magnitude > 0.25f || g.rightStick.ReadValue().magnitude > 0.25f || g.allControls.Any(c => c is UnityEngine.InputSystem.Controls.ButtonControl b && !b.synthetic && b.isPressed)) return true;
            // sitting still in front of a film is not being away
            return Application.isFocused && (YtNow != null || (TvStatus != null && (TvStatus.StartsWith("Playing") || TvStatus.StartsWith("On the TV") || TvStatus.StartsWith("Casting"))));
        }

        /// <summary>Has this person's game said nobody is at it? (Said again every minute while it is so. A version that
        /// never says counts as someone there.)</summary>
        public bool IsAway(byte id) => _awayHeard.TryGetValue(id, out var at) && Time.unscaledTime - at < AwaySayEvery * 2.5f;
    }
}
