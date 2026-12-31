using System.Collections.Generic;
using Together.Moving;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>A lilo, a swimming ring, a beach ball: put down over water they float on it, rocking, and drift slowly off
    /// when somebody swims into them. (Everyone's game rocks its own; where they were put stays the same.)</summary>
    public class Floater : MonoBehaviour
    {
        Placed _p;
        Vector3 _off, _v; float _turn, _spin, _seed;
        Vector3 _at; Quaternion _rot; bool _floating; Spring _high, _tipX, _tipZ;

        public static void Attach(GameObject go, string id)
        {
            string m = id.Split('@')[0];
            if (m == "pool_lilo" || m == "pool_ring" || m == "pool_ball") go.AddComponent<Floater>();
            else if (m == "pool_slide") go.AddComponent<PoolSlide>();
        }

        void Start() { _p = GetComponent<Placed>(); _seed = Random.value * 10f; _at = transform.position; _rot = transform.rotation; }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("gardens and pools");
            if (_p == null) return;
            // put somewhere else: from there
            if ((transform.position - (_floating ? _last : _at)).sqrMagnitude > 0.0004f) { _at = transform.position; _rot = transform.rotation; _off = _v = Vector3.zero; _turn = _spin = 0; _floating = false; }
            var here = _at + _off;
            if (!Water.Over(here + Vector3.up * 0.5f, out float top, out float bed) || here.y > top + 1.2f || (Hands.Instance != null && Hands.Instance.Held == _p) || (transform.parent != null && transform.parent.GetComponentInParent<CharacterController>() != null)) { _floating = false; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            var had = _v; Swimmers(); foreach (var who in _swim)
            {
                var d = here - who; d.y = 0; float l = d.magnitude;
                if (l < 0.75f && l > 0.01f) { _v += d / l * (0.75f - l) * 6f * dt; _spin += (Mathf.PerlinNoise(_seed, Time.time) - 0.5f) * 200f * dt; _high.Push((0.75f - l) * 0.5f * dt); }
            }
            _v *= Mathf.Exp(-0.7f * dt); _spin *= Mathf.Exp(-0.6f * dt);
            var next = _off + _v * dt;
            // it stays in its water
            if (Water.Over(_at + next + _v.normalized * 0.5f + Vector3.up * 0.5f, out _, out _)) _off = next; else _v = -_v * 0.5f;
            _turn += (_spin + 3f * Mathf.Sin(Time.time * 0.13f + _seed)) * dt;
            float t = Time.time + _seed;
            // (light and full of air: pushed, it tips back on the water, and rocks itself level again)
            float yaw = _rot.eulerAngles.y + _turn, y = top - 0.03f + Mathf.Sin(t * 1.4f) * 0.012f; if (!_floating || Mathf.Abs(_high.x - y) > 0.5f) { _high.Set(y); _tipX.Set(0); _tipZ.Set(0); }
            var pushed = dt > 0 ? Quaternion.Euler(0, -yaw, 0) * ((_v - had) / dt + _v * 0.8f) : Vector3.zero;
            _high.To(y, 1.3f, 0.5f, dt); _tipX.To(Mathf.Sin(t * 1.1f) * 2.2f - Mathf.Clamp(pushed.z * 3f, -8f, 8f), 1f, 0.5f, dt); _tipZ.To(Mathf.Sin(t * 1.3f + 1f) * 2.4f + Mathf.Clamp(pushed.x * 3f, -8f, 8f), 1f, 0.5f, dt);
            transform.SetPositionAndRotation(new Vector3(here.x, _high.x, here.z), Quaternion.Euler(_tipX.x, yaw, _tipZ.x));
            _last = transform.position; _floating = true;
        }
        Vector3 _last;

        // (looked for once a frame, for all that floats)
        static readonly List<Vector3> _swim = new List<Vector3>(); static int _swimAt = -1;
        static void Swimmers()
        {
            if (_swimAt == Time.frameCount) return; _swimAt = Time.frameCount; _swim.Clear();
            var net = NetGame.Instance; if (net == null) return;
            var me = Media.Radio.LocalPlayer();
            if (me != null && me.Swimming) _swim.Add(me.transform.position);
            foreach (var o in net.Others) if (o != null && o.swimming) _swim.Add(o.transform.position);
        }
    }

    /// <summary>The pool slide: Use it and you climb to the top and go down, off the end into the water.</summary>
    public class PoolSlide : MonoBehaviour, IUsable
    {
        /// <summary>Every slide there is.</summary>
        public static readonly List<PoolSlide> All = new List<PoolSlide>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        Together.Avatars.Rungs _steps; Vector3 _stepsAt; Quaternion _stepsRot;
        /// <summary>The steps at its back, for hands and feet (Art/catalogue_gen/flykit.py: pool_slide).</summary>
        public Together.Avatars.Rungs Steps
        {
            get
            {
                if (_steps != null && _stepsAt == transform.position && _stepsRot == transform.rotation) return _steps; _stepsAt = transform.position; _stepsRot = transform.rotation;
                var at = new Vector3[8]; for (int k = 0; k < 8; k++) { float t = (k + 0.6f) / 8.6f; at[k] = transform.TransformPoint(Local(0, 1.45f - 0.4f * t, 2f * t)); }
                var face = transform.TransformDirection(Local(0, -1f, 0)); face.y = 0;
                return _steps = new Together.Avatars.Rungs { at = at, floor = transform.TransformPoint(Local(0, 1.8f, 0)), hold = transform.TransformPoint(Local(0, 1.04f, 2.5f)), face = face.normalized, step = 2f / 8.6f, half = 0.25f, lean = 11f };
            }
        }
        /// <summary>Is somebody whose feet are here on its steps?</summary>
        public bool Holds(Vector3 p)
        {
            if ((p - transform.position).sqrMagnitude > 16f) return false; var l = transform.InverseTransformPoint(p); float y = -l.z;
            return l.y > 0.12f && l.y < 1.75f && Mathf.Abs(l.x) < 0.35f && y > 1.25f && y < 1.95f;
        }
        public void Use(FirstPersonController by)
        {
            // round to the steps at the back, from whichever side I stand on
            var l = transform.InverseTransformPoint(by.transform.position); float x = -l.x, y = -l.z; var foot = transform.TransformPoint(Local(0, 1.78f, 0)); bool behind = y > 1.35f; float side = x < 0 ? -1f : 1f;
            var round = behind ? new[] { foot } : y > 0.6f ? new[] { transform.TransformPoint(Local(side * 0.85f, 1.45f, 0)), foot } : new[] { transform.TransformPoint(Local(side * 1.0f, 0.3f, 0)), transform.TransformPoint(Local(side * 0.85f, 1.45f, 0)), foot };
            // (the model's front is the way down: its platform 2 m up, the chute's end 3.45 m out and 0.37 m up)
            by.SlideDown(new[]
            {
                transform.TransformPoint(Local(0, 0.75f, 2.0f)), transform.TransformPoint(Local(0, 0.1f, 2.0f)), transform.TransformPoint(Local(0, -1.0f, 1.35f)),
                transform.TransformPoint(Local(0, -2.2f, 0.72f)), transform.TransformPoint(Local(0, -3.0f, 0.42f)), transform.TransformPoint(Local(0, -3.5f, 0.4f)),
            }, Steps, round);
        }
        // (from the model's own measures, where the front is -y, to the game's)
        static Vector3 Local(float x, float y, float z) => new Vector3(-x, z, -y);
    }
}
