using System.Collections.Generic;
using Together.Build;
using Together.Net;
using Together.Wear;
using UnityEngine;

namespace Together.Player
{
    /// <summary>What two of the things to wear do with loose things: the magnet bracelet brings one to my hand from far
    /// off, the thunder torc pushes those in front of me away.</summary>
    public partial class Hands
    {
        /// <summary>The loose thing I look at (or the one nearest this point), up to as far as the bracelet reaches, comes to
        /// my hand. Null: it is on its way; otherwise why not.</summary>
        public string MagnetTake(FirstPersonController me, Vector3? at)
        {
            if (me == null) return "nobody to bring it to";
            if (_held != null || _quick) return "your hand is full";
            if (BuildMode.Active || Together.Games.Holder.Current != null) return "your hands are busy";
            float far = Wearables.MagnetFar; Placed p = null; Vector3 touch = default, eye = me.EyePoint;
            if (at.HasValue)
            {
                if ((at.Value - eye).magnitude > far + 0.5f) return $"that is {(at.Value - eye).magnitude:0} m away: the bracelet reaches {far:0} m";
                touch = at.Value; p = Smallest(at.Value, 0.45f, null, ref touch);
            }
            else
            {
                if (!me.LookingAt(out var hit, far)) return $"look at a loose thing within {far:0} m";
                touch = hit.point; p = Takeable(hit.collider);
                if (p != null && BagOf(p) is Placed bag && CanTake(bag)) p = bag;
                if (p == null || IsHeavy(p.Bounds)) { var beside = Smallest(hit.point, 0.22f, p, ref touch); p = beside ?? (p != null && IsHeavy(p.Bounds) ? null : p); }
            }
            if (p == null) return "that isn't a loose thing a hand can hold";
            if (IsHeavy(p.Bounds)) return "that is too big to fly to a hand";
            if (p.GetComponent<Wearable>() is Wearable w && w.Taken) return "somebody is wearing that";
            var net = NetGame.Instance; if (net != null && net.HeldByOther(p.key)) return "somebody has hold of it";
            // not through a wall: there has to be a clear line from my eyes to it
            var mid = p.Bounds.center;
            foreach (var h in Physics.RaycastAll(eye, mid - eye, (mid - eye).magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(p.transform)) continue;
                var other = h.collider.GetComponentInParent<Placed>(); if (other != null && !IsHeavy(other.Bounds)) continue;      // (past a cup, not past a wardrobe)
                if (h.collider.GetComponentInParent<RemotePlayer>() != null) continue;
                return "something is in the way";
            }
            Debug.Log($"[Wear] the bracelet pulls {p.key} ({p.label}) from {(mid - eye).magnitude:0.0} m");
            WearHub.Fx("pull", mid, eye - Vector3.up * 0.4f);
            if (me.aiDriven) { TestHold(p); return _held == p ? null : "it slipped away"; }
            Begin(p, touch);
            return null;
        }

        Placed Smallest(Vector3 at, float within, Placed not, ref Vector3 touch)
        {
            Placed small = null; float smallest = float.MaxValue;
            foreach (var col in Physics.OverlapSphere(at, within, ~0, QueryTriggerInteraction.Ignore))
            {
                var q = Takeable(col); if (q == null || q == not || q == small) continue;
                var qb = q.Bounds; if (IsHeavy(qb)) continue;
                float size = qb.size.x * qb.size.y * qb.size.z;
                if (size < smallest) { smallest = size; small = q; touch = qb.ClosestPoint(at); }
            }
            return small;
        }

        /// <summary>The loose things in front of this shout are pushed away (as a thrown thing knocks them): how many.</summary>
        public int ThunderPush(Vector3 from, Vector3 dir)
        {
            int n = 0; var seen = new HashSet<Placed>(); var net = NetGame.Instance;
            foreach (var col in Physics.OverlapSphere(from + dir * (Wearables.ThunderFar * 0.5f), Wearables.ThunderFar * 0.62f, ~0, QueryTriggerInteraction.Ignore))
            {
                var p = col != null ? col.GetComponentInParent<Placed>() : null; if (p == null || !seen.Add(p) || p == _held) continue;
                if (p.GetComponent<Wearable>() is Wearable w && w.Taken) continue;
                if (net != null && net.HeldByOther(p.key)) continue;
                var c = p.Bounds.center; var to = c - from; float d = to.magnitude;
                if (d > Wearables.ThunderFar || d < 0.05f || Vector3.Angle(dir, to) > Wearables.ThunderHalfAngle) continue;
                if (WearHub.Walled(from, c, p.transform)) continue;
                var v = (to.normalized + Vector3.up * 0.4f).normalized * Mathf.Lerp(8.5f, 2.5f, d / Wearables.ThunderFar);
                if (Knock(p, v, "thunder") != null) n++;
            }
            return n;
        }
    }
}
