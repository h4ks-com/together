using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// What the floors of a building are called. They are counted from the street: the one you walk in on is the First
    /// floor, the one above it the Second, and an elevator's buttons say 1, 2, 3. (Until 2026-12-22 the game counted
    /// the British way: Ground, First, Second, with a G on the button. Plans saved then are carried over when read.)
    /// </summary>
    public static class Floors
    {
        static readonly string[] Words = { "First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Tenth", "Eleventh", "Twelfth" };

        /// <summary>The name of a floor that is this many floors above the one at street level (0: the one at street level).</summary>
        public static string Name(int above)
        {
            int n = Mathf.Max(0, above) + 1;
            return (n <= Words.Length ? Words[n - 1] : Nth(n)) + " floor";
        }

        static string Nth(int n) { int t = n % 100; return n + (t >= 11 && t <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" }); }

        /// <summary>A storey's short name for an elevator's button, its display and the floor plan: 1, 2, 3..., B, B2..., A for the attic.</summary>
        public static string Short(PlanDoc.Storey s)
        {
            string n = s?.name ?? "";
            for (int i = Words.Length - 1; i >= 0; i--) if (n.StartsWith(Words[i])) return (i + 1).ToString();
            var digits = new string(n.TakeWhile(char.IsDigit).ToArray());
            if (digits.Length > 0) return digits;                       // ("13th floor", or a floor somebody named "2")
            if (n.StartsWith("Ground")) return "G";                     // (a floor somebody named that themselves)
            if (n.StartsWith("Attic") || n.StartsWith("Top")) return "A";
            if (n.StartsWith("Lower")) return "B2";
            if (n.StartsWith("Basement level")) return "B" + new string(n.Where(char.IsDigit).ToArray());
            if (n.StartsWith("Deep")) return "B5";
            if (n.Contains("asement")) return "B";
            return n.Length > 0 ? n.Substring(0, 1).ToUpperInvariant() : "?";
        }

        /// <summary>What the game used to call the floor this many above the street, for carrying saved plans over.</summary>
        static string Was(int above) => above == 0 ? "Ground floor" : above <= 10 ? Words[above - 1] + " floor" : Nth(above) + " floor";

        /// <summary>A plan saved when floors were counted from Ground: each floor still carrying the name the game gave
        /// it then gets the name the game gives it now (Ground floor to First floor, First floor to Second floor...), and
        /// so does a room named after its floor. A name somebody typed is left as it is. Run once on a plan, when it is
        /// read from text that doesn't yet say how its floors are counted. Returns how many names changed.</summary>
        public static int CarryOver(PlanDoc d)
        {
            int street = d.storeys.FindIndex(s => Mathf.Abs(s.z) < 0.01f);
            if (street < 0) street = d.storeys.FindIndex(s => !d.Underground(s));
            if (street < 0) return 0;
            int changed = 0;
            for (int i = street; i < d.storeys.Count; i++)
            {
                var s = d.storeys[i]; string was = Was(i - street), now = Name(i - street);
                if (s.name == was) { s.name = now; changed++; }
                foreach (var r in d.rooms) if (r.storey == s.id && r.name == was) { r.name = now; changed++; }
            }
            return changed;
        }
    }
}
