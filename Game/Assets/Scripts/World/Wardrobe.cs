using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>Keeps track of who wears what. One jacket per wearer; a jacket someone is wearing is not on offer.</summary>
    public class Wardrobe : MonoBehaviour
    {
        public static Wardrobe Instance { get; private set; }
        public List<Jacket> jackets = new List<Jacket>();

        void Awake() => Instance = this;

        public Jacket WornBy(int wearerId)
        {
            foreach (var j in jackets)
                if (j.Wearer == wearerId) return j;
            return null;
        }

        /// <summary>Take a jacket off the rail. Fails if someone (the AI girl included) is already wearing it.
        /// If the wearer already has one on, that one goes back on its peg first.</summary>
        public bool Wear(Jacket jacket, int wearerId, Animator body)
        {
            if (jacket == null || !jacket.OnRail) return false;
            var current = WornBy(wearerId);
            if (current != null) current.HangUp();
            return jacket.PutOn(wearerId, body);
        }

        public void TakeOff(int wearerId)
        {
            var current = WornBy(wearerId);
            if (current != null) current.HangUp();
        }

        /// <summary>Jackets still on the rail, for the AI girl to choose from.</summary>
        public List<Jacket> Available()
        {
            var free = new List<Jacket>();
            foreach (var j in jackets)
                if (j.OnRail) free.Add(j);
            return free;
        }
    }
}
