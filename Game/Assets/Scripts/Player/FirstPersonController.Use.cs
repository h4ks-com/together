using Together.Build;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>What Use is meant for. The wish, 2026-12-30: "I've gotta seem to look at a particular pixel on each thing". So: what the middle of the screen is on, if Use does something with it; and
    /// else the nearest thing close round it that has a use, as long as I can see it (never through a wall, a floor or a door). The pointer shows it just as if I looked straight at it.</summary>
    public partial class FirstPersonController
    {
        RaycastHit? _meant;
        /// <summary>While this is set, "what I look at" is this (a cooker asks which of its rings; a cupboard, which door).</summary>
        public void Means(RaycastHit? hit) => _meant = hit;
        static readonly (float off, int n)[] Round = { (1.3f, 8), (2.7f, 10), (4.4f, 14) };      // (degrees from the middle, and how many looks round it)
        static readonly RaycastHit[] _near = new RaycastHit[24];

        public bool LookingToUse(out RaycastHit hit)
        {
            bool any = LookedAt(out hit);
            if (_meant.HasValue || aiDriven || head == null || Cine || Together.Games.Holder.Current != null || ShopTrolley.Mine != null || any && HasUse(hit, true)) return any;
            float skip = ThirdPerson ? _camDist : 0f, far = reach * Mathf.Min(Size, 6f) + skip;
            foreach (var (off, n) in Round) for (int i = 0; i < n; i++)
            {
                var way = head.rotation * Quaternion.Euler(0, 0, i * 360f / n) * Quaternion.Euler(off, 0, 0) * Vector3.forward; int found = Physics.RaycastNonAlloc(head.position, way, _near, far, ~0, QueryTriggerInteraction.Ignore); int best = -1;
                for (int k = 0; k < found; k++) if (!(_near[k].distance < skip * 0.85f) && !_near[k].collider.transform.IsChildOf(transform) && (best < 0 || _near[k].distance < _near[best].distance)) best = k;
                if (best < 0) continue; var h = _near[best]; if (HasUse(h, false)) { hit = h; return true; }
            }
            return any;
        }

        /// <summary>Would Use do something with it? straight: I look right at it (a chair, a door, a wall that is a secret door count only then).</summary>
        bool HasUse(RaycastHit h, bool straight)
        {
            var c = h.collider; if (c == null) return false; if (c.GetComponentInParent<SecretSpot>() != null) return straight;
            var worded = c.GetComponentInParent<Together.Cooking.IWorded>();
            if (worded != null) { var was = _meant; _meant = h; try { return worded.Word(this) != null; } finally { _meant = was; } }
            if (c.GetComponentInParent<IUsable>() != null || c.GetComponentInParent<Jacket>() != null) return true;
            return straight && (c.GetComponentInParent<Door>() != null || Together.World.Seats.TryFind(h, transform.position, Yaw, out _, out _));
        }

        /// <summary>Uses what LookingToUse found: whatever asks in the meantime what I look at is told the same.</summary>
        bool UseMeant(RaycastHit hit) { _meant = hit; try { return UseHit(hit); } finally { _meant = null; } }
    }
}
