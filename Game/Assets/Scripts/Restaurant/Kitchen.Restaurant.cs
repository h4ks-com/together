using UnityEngine;

namespace Together.Cooking
{
    /// <summary>The kitchen's side of the restaurant: a diner eating what was set before them (in the game that decides).
    /// Like a bite at home, except that nobody is paid for cooking it (the restaurant pays its workers itself).</summary>
    public partial class Kitchen
    {
        /// <summary>A diner takes a bite of what is on this plate. True when that was the last of it (the plate is empty
        /// and dirty now).</summary>
        public static bool Dine(string k, int by, string who)
        {
            if (!Decides || k == null) return false;
            var s = Of(k);
            if (s.bits.Count == 0) return true;
            if (s.dish == null || s.bitesOf == 0)
            {
                s.dish = Food.DishName(s);
                s.quality = Food.Quality(s);
                s.bites = s.bitesOf = Mathf.Clamp(2 + s.bits.Count, 3, 6);
            }
            s.bites--;
            if (s.bites <= 0)
            {
                Empty(s);
                Changed(k);
                Fx("bite", k, null, by);
                return true;
            }
            Changed(k);
            Fx("bite", k, null, by);
            return false;
        }

        /// <summary>Tells everyone how this pan or plate stands now (after the restaurant changed it).</summary>
        public static void Touched(string k) => Changed(k);
    }
}

