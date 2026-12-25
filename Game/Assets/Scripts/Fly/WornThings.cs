using System.Collections.Generic;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>What goes for everything that is worn (shoes, gloves, wings): nobody can take it, knock it or set it down while it is
    /// on someone, and what is hidden of it stays hidden, whatever else shows and hides things meanwhile.</summary>
    public static class WornThings
    {
        /// <summary>Somebody has this on.</summary>
        public static bool On(Placed p)
        {
            if (p == null) return false; if (p.TryGetComponent<Together.Wear.Wearable>(out var x)) return x.Taken; if (p.TryGetComponent<Shoes>(out var s)) return s.Taken; if (p.TryGetComponent<Gloves>(out var g)) return g.Taken; if (p.TryGetComponent<Together.Tricks.Toy>(out var t)) return t.Taken; return p.TryGetComponent<Wings>(out var w) && w.Taken;
        }

        /// <summary>It has just been put on: whatever was carrying it, or letting it fall, lets it be.</summary>
        public static void PutOn(Placed p) { if (p == null) return; if (Hands.Instance != null) Hands.Instance.LeaveBe(p); Net.NetGame.Instance?.CarriedNoMore(p.key); }

        static readonly List<Renderer> _rs = new List<Renderer>(); static readonly List<Collider> _cs = new List<Collider>();
        /// <summary>Each frame that it is on: what something has shown again goes out again, and comes back when it is taken off.</summary>
        public static void Keep(Component worn, List<Renderer> hid, List<Collider> off)
        {
            if (hid != null) { worn.GetComponentsInChildren(false, _rs); foreach (var r in _rs) if (r.enabled) { r.enabled = false; if (!hid.Contains(r)) hid.Add(r); } }
            worn.GetComponentsInChildren(false, _cs); foreach (var c in _cs) if (c.enabled) { c.enabled = false; if (!off.Contains(c)) off.Add(c); }
        }
    }
}
