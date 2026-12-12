using System.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// Shopping bags: a hand on a bag takes the bag, with what is in it (the hand used to close on whatever stuck out of
    /// the top, so a bag could never be picked up). Use on a bag takes what is in it out, set down beside it; Use on a
    /// bag with something in the hand puts that in.
    /// </summary>
    public partial class Hands
    {
        public static bool IsBag(Placed p) => p != null && (p.catalogueId ?? "") == "paper_bag";

        /// <summary>The bag this thing is in, if it is in one.</summary>
        public static Placed BagOf(Placed p)
        {
            if (p == null || IsBag(p)) return null;
            var c = p.Bounds.center;
            foreach (var bag in Placed.All.Values)
            {
                if (!IsBag(bag) || !bag.gameObject.activeInHierarchy) continue;
                if ((bag.transform.position - c).sqrMagnitude > 0.6f * 0.6f) continue;
                if (p.transform.IsChildOf(bag.transform) || Inside(bag).Contains(p)) return bag;
            }
            return null;
        }

        /// <summary>Where the next thing goes in a bag: two by two, then a layer above.</summary>
        public static void Slot(Placed bag, int i, out Vector3 pos, out Quaternion rot)
        {
            var box = bag.GetComponent<BoxCollider>();
            Vector3 size = box != null ? box.size : new Vector3(0.3f, 0.36f, 0.17f);
            var t = bag.transform;
            int layer = (i / 4) % 3, cell = i % 4;
            pos = t.position + t.right * ((cell % 2) - 0.5f) * size.x * 0.45f + t.forward * ((cell / 2) - 0.5f) * size.z * 0.4f + Vector3.up * (0.012f + layer * size.y * 0.35f);
            rot = t.rotation * Quaternion.Euler(0, (i * 37) % 30 - 15, 0);
        }

        /// <summary>Puts what is in my hand into this bag. False if there is nothing light in it.</summary>
        public bool PutIn(Placed bag)
        {
            var p = _held;
            if (p == null || _heavy || p == bag || IsBag(p)) return false;
            _held = null;
            QuickOver();
            foreach (var c in _offColliders) if (c != null) c.enabled = true;
            _offColliders.Clear();
            DropRiders(_riders, true);
            _weight = _twoHands = false;
            Slot(bag, Inside(bag).Count(x => x != p), out var pos, out var rot);
            p.transform.SetPositionAndRotation(pos, rot);
            Commit(p);
            Together.Games.Sounds.Play("flap", pos, 0.4f, 0.9f);
            Debug.Log($"[Hands] put {p.key} ({p.label}) in the bag {bag.key}");
            return true;
        }

        /// <summary>Takes everything out of a bag, set down beside it (on the table or floor it stands on).</summary>
        public void Unpack(Placed bag)
        {
            var things = Inside(bag);
            if (things.Count == 0) return;
            var taken = new System.Collections.Generic.List<(Vector3 at, float r)>();
            foreach (var p in things)
            {
                var b = p.Bounds;
                Physics.SyncTransforms();
                // (the bag itself doesn't count as in the way: what is in it is going)
                var spot = Together.Cooking.Shop.FreeFloor(bag.transform.position, b.size, taken);
                taken.Add((spot, Mathf.Max(b.extents.x, b.extents.z) + 0.03f));
                p.transform.SetPositionAndRotation(spot + (p.transform.position - new Vector3(b.center.x, b.min.y, b.center.z)), p.transform.rotation);
                Commit(p);
            }
            Together.Games.Sounds.Play("flap", bag.transform.position, 0.4f, 0.7f);
            Debug.Log($"[Hands] unpacked {things.Count} things from the bag {bag.key}");
        }
    }

    /// <summary>A paper bag: Use takes things out, or puts in what is in the hand.</summary>
    public class PaperBag : MonoBehaviour, IUsable, Together.Cooking.IWorded
    {
        Placed _p;
        void Start() { _p = GetComponent<Placed>(); if (_p != null) _p.label = "paper bag"; }
        public string Word(FirstPersonController me)
        {
            var h = Hands.Instance;
            if (h != null && h.Held != null && h.Held != _p && !Hands.IsHeavy(h.Held.Bounds) && !Hands.IsBag(h.Held)) return "pack";
            return _p != null && Hands.Inside(_p).Count > 0 ? "unpack" : null;
        }
        public void Use(FirstPersonController by)
        {
            var h = Hands.Instance;
            if (h == null || _p == null) return;
            if (h.Held != null && h.Held != _p) { h.PutIn(_p); return; }
            h.Unpack(_p);
        }
    }
}
