using System.Collections.Generic;
using Together.Moving;
using UniVRM10;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// Hair, skirts and coat tails, as the body moves about. A model's own springs (VRM) either go rigidly along with the model wherever it goes,
    /// so that hair hangs as if indoors in a full run and in every turn, or they are left behind in the world, and stream straight back at speed
    /// and whip about when somebody is put somewhere else. Here they are carried along by something in between: it goes where the body goes, less a
    /// little that is felt, more in a run than at a walk but never more than a breeze. What the body itself does (the head
    /// turning, the hips swaying) moves them as it always did. The springs themselves are the model's and are not touched, except that
    /// one that nothing ever slows gets a little drag, for it would swing forever.
    /// </summary>
    [DefaultExecutionOrder(10990)]      // (after everything that moves a body, before the springs)
    public sealed class Strands : MonoBehaviour
    {
        class Carrier { public Transform t; public Vector3 v; public Vector3 turn; public float share, most, fall, turnMost; }
        Carrier _hair, _cloth; AvatarBody _body; Vector3 _at, _on; Quaternion _as, _onAs; Transform _ground; bool _been;

        /// <summary>Gives a body's springs something to be carried by. Bodies without any are left alone.</summary>
        public static void On(AvatarBody body, Transform head, Transform hips)
        {
            var vrm = body.Vrm; if (vrm == null || head == null || hips == null || vrm.Runtime == null || body.GetComponent<Strands>() != null) return; var springs = vrm.SpringBone.Springs; if (springs == null || springs.Count == 0) return;
            var s = body.gameObject.AddComponent<Strands>(); s._body = body; bool any = false; var legs = new List<Transform> { body.Bone(HumanBodyBones.LeftUpperLeg), body.Bone(HumanBodyBones.RightUpperLeg) }; var trunk = body.Bone(HumanBodyBones.Spine);
            foreach (var sp in springs)
            {
                if (sp.Joints == null || sp.Joints.Count < 2 || sp.Joints[0] == null) continue; var root = sp.Joints[0].transform;
                bool hair = root.IsChildOf(head), cloth = !hair && root.IsChildOf(hips) && (trunk == null || !root.IsChildOf(trunk) || Low(root, legs, trunk));
                if (!hair && !cloth) { if (sp.Center == null) { sp.Center = body.transform; any = true; } continue; }      // (what sits on the chest and the arms goes with the body)
                var c = hair ? s._hair ??= s.Make("hair", 0.22f, 0.9f, 0.6f, 220f) : s._cloth ??= s.Make("cloth", 0.20f, 0.45f, 0.25f, 90f); sp.Center = c.t; any = true;
                foreach (var j in sp.Joints) if (j != null && j.m_dragForce < 0.06f) j.m_dragForce = 0.06f;
            }
            if (!any) { Destroy(s); return; }
            try { if (!vrm.Runtime.SpringBone.ReconstructSpringBone()) Debug.Log("[Strands] the springs were still being made"); } catch (System.Exception e) { Debug.LogWarning("[Strands] " + e.Message); }
        }
        // (coat tails often hang from the spine: those that end below the hips are skirts too)
        static bool Low(Transform root, List<Transform> legs, Transform trunk) { var end = root; while (end.childCount > 0) end = end.GetChild(0); return legs[0] != null && end.position.y < legs[0].position.y; }
        Carrier Make(string what, float share, float most, float fall, float turnMost) { var t = new GameObject("carries " + what).transform; t.gameObject.hideFlags = HideFlags.HideInHierarchy; t.SetPositionAndRotation(transform.position, transform.rotation); return new Carrier { t = t, share = share, most = most, fall = fall, turnMost = turnMost }; }

        void OnDestroy() { if (_hair != null && _hair.t != null) Destroy(_hair.t.gameObject); if (_cloth != null && _cloth.t != null) Destroy(_cloth.t.gameObject); }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("hair");
            float dt = Time.deltaTime; Vector3 at = transform.position; var turned = transform.rotation;
            if (!_been) { _been = true; _at = at; _as = turned; }
            // the way of the body itself, not that of the deck it stands on
            var g = _body.ground; bool same = g != null && g == _ground; var went = same ? at - g.TransformPoint(_on) : at - _at; var spun = Springs.Axis(turned * Quaternion.Inverse(same ? g.rotation * _onAs : _as));
            float size = Mathf.Clamp(_body.HipHeight / 0.85f, 0.4f, 3f); bool put = dt < 1e-4f || went.sqrMagnitude > Mathf.Max(size * size, 1600f * dt * dt);      // (put somewhere else: no wind in that)
            if (g != _ground && !put) { went = Vector3.zero; spun = Vector3.zero; }      // (on to a deck, or off it: for a frame nobody knows whose way was whose)
            var d = turned * Quaternion.Inverse(_as); bool inside = _body.seated && _body.riding == null || _body.Lying > 0.5f;
            Carry(_hair, at, d, put, went, spun, size, inside, dt); Carry(_cloth, at, d, put, went, spun, size, inside, dt);
            _at = at; _as = turned; _ground = g; if (g != null) { _on = g.InverseTransformPoint(at); _onAs = Quaternion.Inverse(g.rotation) * turned; }
        }

        void Carry(Carrier c, Vector3 at, Quaternion d, bool put, Vector3 went, Vector3 spun, float size, bool inside, float dt)
        {
            if (c == null || c.t == null) return; var to = at + d * (c.t.position - _at); var turn = d * c.t.rotation;
            // (cloth is slowed by its own springs once a frame: with few frames it would swing wide, so there it is told of a start more gently)
            if (put) { c.v = c.turn = Vector3.zero; }
            else
            {
                float e = 1f - Mathf.Exp(-(c == _cloth ? Mathf.Clamp(0.133f / dt, 3.5f, 8f) : 12f) * dt), k = inside ? 0.25f : 1f; Vector3 v = went / (dt * size), w = spun / dt; v.y *= c.fall; c.v = Vector3.Lerp(c.v, Felt(v, c.share, c.most) * k, e); c.turn = Vector3.Lerp(c.turn, Felt(w, 0.75f, c.turnMost) * k, e);
                var back = Springs.Turned(-c.turn * dt); to = at + back * (to - at) - c.v * (size * dt); turn = back * turn;
            }
            c.t.SetPositionAndRotation(to, turn.normalized);
        }
        /// <summary>How much of a speed is felt: a share of it, and never more than so much.</summary>
        public static Vector3 Felt(Vector3 v, float share, float most) { float m = v.magnitude; return m < 1e-4f ? Vector3.zero : v * (most * (1f - Mathf.Exp(-m * share / most)) / m); }
    }
}
