using Together.Avatars;
using UnityEngine;

namespace Together.Moving
{
    /// <summary>
    /// Somebody getting on or off something. They ARE on it at once, and steer it at once; what is seen of them, their body and
    /// their view, comes over from where they stood in about a third of a second. (On whoever's root: my own or another's.)
    /// </summary>
    [DefaultExecutionOrder(10)]      // (after the bodies have been posed, before what hangs on them)
    public sealed class Slide : MonoBehaviour
    {
        public const float Usual = 0.35f;
        Vector3 _off; float _turn, _t = 1f, _time = Usual;
        AvatarBody _body; Vector3 _was, _put; Quaternion _wasTurn, _putTurn; bool _moved;

        /// <summary>How much of the way is still to go: 1 to 0.</summary>
        public float Left => _t >= 1f ? 0 : 1f - _t * _t * _t * (_t * (_t * 6f - 15f) + 10f);
        /// <summary>How far from their place they are still seen (metres, in the world).</summary>
        public Vector3 Off => _off * Left;
        /// <summary>How far they are still turned from the way they face now (degrees, + to the right).</summary>
        public float Turn => _turn * Left;
        public bool Going => _t < 1f;

        /// <summary>They have just been put where they are now; they were seen here before, facing so.</summary>
        public static Slide From(GameObject who, Vector3 was, float wasYaw, float time = Usual)
        {
            var s = who.GetComponent<Slide>(); if (s == null) s = who.AddComponent<Slide>();
            var off = was - who.transform.position + (s.Going ? s.Off : Vector3.zero); float turn = Mathf.DeltaAngle(who.transform.eulerAngles.y, wasYaw);
            if (off.sqrMagnitude > 9f) { s._t = 1f; return s; }      // (from further off they were put there, they didn't step over)
            s._off = off; s._turn = turn; s._t = 0; s._time = time * (1f + 0.4f * Mathf.Abs(turn) / 180f);
            s._body = who.GetComponentInChildren<AvatarBody>(); s.enabled = true;
            return s;
        }

        void Back()
        {
            if (!_moved) return; _moved = false; if (_body == null) return;
            var b = _body.transform;
            // (whoever else has moved it since, keeps what they did)
            b.localPosition = b.localPosition == _put ? _was : b.localPosition - (_put - _was);
            b.localRotation = b.localRotation == _putTurn ? _wasTurn : b.localRotation * Quaternion.Inverse(_putTurn) * _wasTurn;
        }

        void Update() { using var tookHere = Hitches.Took("things that slide"); Back(); if (_t >= 1f) enabled = false; }
        void OnDisable() => Back();

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("things that slide");
            if (_t >= 1f || _body == null || _body.Flopped || _body.transform.parent == null) { _t = Mathf.Min(1f, _t + Time.deltaTime / _time); return; }
            var b = _body.transform; var off = Off;
            _was = b.localPosition; _wasTurn = b.localRotation;
            b.SetPositionAndRotation(b.position + off, Quaternion.AngleAxis(Turn, Vector3.up) * b.rotation);
            _put = b.localPosition; _putTurn = b.localRotation; _moved = true;
            if (_body.ownerCamera != null) _body.ownerCamera.position += off;      // (its turn is the player's own: FirstPersonController.PlaceHead)
            _t = Mathf.Min(1f, _t + Time.deltaTime / _time);
        }
    }
}
