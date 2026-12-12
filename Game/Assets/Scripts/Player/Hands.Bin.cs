using Together.Build;
using UnityEngine;

namespace Together.Player
{
    public partial class Hands
    {
        /// <summary>Lets go of what is held just over an opening (a bin's), without throwing it: what becomes of it
        /// (in the bin, or beside it if the bin is full) is the kitchen's to say. Returns what was let go of.</summary>
        public Placed LetGoOver(Vector3 mouth)
        {
            var p = _held;
            if (p == null) return null;
            _held = null;
            QuickOver();
            _weight = _twoHands = false;
            foreach (var c in _offColliders) if (c != null) c.enabled = true;
            DropRiders(_riders, true);      // (only the thing itself goes over the bin: what was inside it is let go of where it is)
            var b = p.Bounds;
            p.transform.position += mouth - b.center;
            _testGrip = false;
            return p;
        }
    }
}
