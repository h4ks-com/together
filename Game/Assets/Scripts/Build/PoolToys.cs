using System.Collections.Generic;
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
        Vector3 _at; Quaternion _rot; bool _floating;

        public static void Attach(GameObject go, string id)
        {
            string m = id.Split('@')[0];
            if (m == "pool_lilo" || m == "pool_ring" || m == "pool_ball") go.AddComponent<Floater>();
            else if (m == "pool_slide") go.AddComponent<PoolSlide>();
        }

        void Start() { _p = GetComponent<Placed>(); _seed = Random.value * 10f; _at = transform.position; _rot = transform.rotation; }

        void LateUpdate()
        {
            if (_p == null) return;
            // put somewhere else: from there
            if ((transform.position - (_floating ? _last : _at)).sqrMagnitude > 0.0004f) { _at = transform.position; _rot = transform.rotation; _off = _v = Vector3.zero; _turn = _spin = 0; _floating = false; }
            var here = _at + _off;
            if (!Water.Over(here + Vector3.up * 0.5f, out float top, out float bed) || here.y > top + 1.2f || (Hands.Instance != null && Hands.Instance.Held == _p) || (transform.parent != null && transform.parent.GetComponentInParent<CharacterController>() != null)) { _floating = false; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (var who in Swimmers())
            {
                var d = here - who; d.y = 0; float l = d.magnitude;
                if (l < 0.75f && l > 0.01f) { _v += d / l * (0.75f - l) * 6f * dt; _spin += (Mathf.PerlinNoise(_seed, Time.time) - 0.5f) * 200f * dt; }
            }
            _v *= Mathf.Exp(-0.7f * dt); _spin *= Mathf.Exp(-0.6f * dt);
            var next = _off + _v * dt;
            // it stays in its water
            if (Water.Over(_at + next + _v.normalized * 0.5f + Vector3.up * 0.5f, out _, out _)) _off = next; else _v = -_v * 0.5f;
            _turn += (_spin + 3f * Mathf.Sin(Time.time * 0.13f + _seed)) * dt;
            float t = Time.time + _seed;
            transform.SetPositionAndRotation(new Vector3(here.x, top - 0.03f + Mathf.Sin(t * 1.4f) * 0.012f, here.z),
                Quaternion.Euler(Mathf.Sin(t * 1.1f) * 2.2f, _rot.eulerAngles.y + _turn, Mathf.Sin(t * 1.3f + 1f) * 2.4f));
            _last = transform.position; _floating = true;
        }
        Vector3 _last;

        static IEnumerable<Vector3> Swimmers()
        {
            var net = NetGame.Instance; if (net == null) yield break;
            var me = Media.Radio.LocalPlayer();
            if (me != null && me.Swimming) yield return me.transform.position;
            foreach (var o in net.Others) if (o != null && o.swimming) yield return o.transform.position;
        }
    }

    /// <summary>The pool slide: Use it and you climb to the top and go down, off the end into the water.</summary>
    public class PoolSlide : MonoBehaviour, IUsable
    {
        public void Use(FirstPersonController by)
        {
            // (the model's front is the way down: its platform 2 m up, the chute's end 3.45 m out and 0.37 m up)
            by.SlideDown(new[]
            {
                transform.TransformPoint(Local(0, 0.75f, 2.0f)), transform.TransformPoint(Local(0, 0.1f, 2.0f)), transform.TransformPoint(Local(0, -1.0f, 1.35f)),
                transform.TransformPoint(Local(0, -2.2f, 0.72f)), transform.TransformPoint(Local(0, -3.0f, 0.42f)), transform.TransformPoint(Local(0, -3.5f, 0.4f)),
            });
        }
        // (from the model's own measures, where the front is -y, to the game's)
        static Vector3 Local(float x, float y, float z) => new Vector3(-x, z, -y);
    }
}
