using System;
using System.Collections.Generic;

namespace Together.Net
{
    /// <summary>
    /// Whose name is not to be seen in my game right now. The ONE place that says so: the name over a head
    /// (RemotePlayer), the dots on the map, and waypoints on people all ask here and nowhere else, so whatever hides a
    /// name also takes its owner off the map and makes a waypoint on them go quiet (asked for on 2026-12-24: "which
    /// doesn't work when in a gun fight or anything else that makes the name invisible, now or in future").
    /// Anything new that hides a name is added HERE (NameRule.Add, or a line in the list below), never at the label.
    /// </summary>
    public static class NameRule
    {
        static readonly List<(string why, Func<byte, bool> hides)> _rules = new List<(string, Func<byte, bool>)>
        {
            // everyone in a paint fight, to everyone in it (a teammate's name stays)
            ("in the paint fight", Together.Games.Fight.HidesName),
            // wearing the fox ring: nothing of them is drawn at all
            ("not to be seen", id => Together.Wear.Wearables.Unseen(id)),
        };

        /// <summary>One more thing that hides names (why: a few words for the player, "in the paint fight").</summary>
        public static void Add(string why, Func<byte, bool> hides) { if (hides != null) _rules.Add((why, hides)); }
        public static void Remove(Func<byte, bool> hides) => _rules.RemoveAll(r => r.hides == hides);

        public static bool Hidden(byte id) => Why(id) != null;
        /// <summary>Why this person's name is hidden; null when it is not.</summary>
        public static string Why(byte id)
        {
            foreach (var r in _rules)
            {
                try { if (r.hides(id)) return r.why; }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
            return null;
        }
    }
}
