using UnityEngine;

namespace Together.Avatars
{
    /// <summary>My body's own arm and hand round my phone, the way Phone/PhoneGrip.cs worked it out for this hand: what mirrors and cameras see.</summary>
    public partial class AvatarBody
    {
        /// <summary>How this body's right hand holds a phone (null: not worked out).</summary>
        public Phone.PhoneGrip grip;

        /// <summary>The hand's own axes now: to the thumb, to the fingers, out of the palm.</summary>
        bool HandAxes(Transform hand, out Vector3 t, out Vector3 l, out Vector3 n)
        {
            t = l = n = default; Transform idx = Bone(HumanBodyBones.RightIndexProximal), mid = Bone(HumanBodyBones.RightMiddleProximal), lit = Bone(HumanBodyBones.RightLittleProximal); if (idx == null || mid == null || lit == null) return false;
            l = (mid.position - hand.position).normalized; t = Vector3.ProjectOnPlane(idx.position - lit.position, l).normalized; n = -Vector3.Cross(t, l); return n.sqrMagnitude > 0.5f;
        }
        bool GripHold(HandControl c, Transform hand, out Quaternion held)
        {
            held = hand.rotation; if (!HandAxes(hand, out _, out var l, out var n)) return false; var (at, rot, size) = c.phoneNow.Value; Vector3 There(Vector3 v) => rot * new Vector3(v.x, v.y, -v.z);
            held = Quaternion.LookRotation(There(grip.turn[1] * new Vector3(0, 0, 1)), There(grip.turn[1] * new Vector3(0, 1, 0))) * Quaternion.Inverse(Quaternion.LookRotation(n, l)) * hand.rotation; c.world = at + There(grip.move[1]) * (size / grip.size); return true;
        }
        void GripFingers(float w)
        {
            var hand = Bone(HumanBodyBones.RightHand); if (!HandAxes(hand, out var t, out var l, out var n)) return;
            for (int f = 0; f < 5; f++) for (int k = 2; k >= 0; k--) { var b = Bone(RightFingers[f][k]); if (b == null) continue; var (a, d) = grip.bend[f * 3 + k].Axis(); b.rotation = Quaternion.AngleAxis(-d * w, t * a.x + l * a.y + n * a.z) * b.rotation; }
        }
    }
}
