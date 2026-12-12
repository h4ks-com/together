using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>Who works at the shop (the shopkeeper, and the co-worker when there is one), and the shopkeeper as the
    /// jobs board sees them.</summary>
    public partial class Shopkeeper : IShopHand
    {
        /// <summary>Is this body someone who works at the shop (the doors open for them out of hours)?</summary>
        public static bool IsStaff(GameObject go)
        {
            if (go == null) return false;
            foreach (var body in new[] { BodyNow, ShopMate.BodyNow })
                if (body != null && (go == body.gameObject || go.transform.IsChildOf(body.transform))) return true;
            return false;
        }

        /// <summary>Their share of the work, from the board.</summary>
        public ShopWork Work { get; private set; }

        bool _working;
        string _away;

        /// <summary>At work in the shop and not on a break: someone the co-worker can leave the shop to.</summary>
        public bool CoversFor => Present && _placed && _working;

        /// <summary>Their tea break (a quarter of an hour, in the stock room), while the co-worker is at work to cover.</summary>
        bool TeaNow(int t)
        {
            int from = Minutes(ShopMateSettings.Current.keeperTea, 11 * 60);
            var mate = ShopMate.Here ? ShopMate.Instance : null;
            return PartAt(t, HoursOn(Today)) == Part.Open && t >= from && t < from + 15 && mate != null && mate.HandWorking;
        }

        /// <summary>Where they go when they get to work: their place on the board (a till, the deli), else till 1.</summary>
        string WorkPlace()
        {
            // (before opening with gaps on the shelves, the day starts with stock from the stock room)
            if (PartNow == DayPart.BeforeOpen && floor != null && floor.GapCount > 0) return "the stock room";
            if (ShopBoard.Has(Name, ShopJobs.Till2) && !ShopBoard.Has(Name, ShopJobs.Till1)) return "till 2";
            if (ShopBoard.Has(Name, ShopJobs.Deli) && !ShopBoard.Has(Name, ShopJobs.Till1)) return "the deli counter";
            return "till 1 (behind the counter)";
        }

        public string HandName => Name;
        public bool HandHere => Present && _placed;
        public Vector3 HandPos => _pos;
        public float HandYaw => _yaw;
        public bool HandWalking => Walking;
        public bool HandWorking => _placed && _working;
        public bool HandFree => !_thinking && Time.time > _ownUntil && Time.time - _spokeAt > 20f && _following == null && _held == null && !(_knockDoor != null && Time.time - _knockAt < 60f) && _goingTo == null;
        public string HandAway => _away;

        public bool HandGo(Vector3 at, Vector3? look, bool exact, string what)
        {
            if (!Route(at, exact, out _, out _)) return false;
            _goingTo = null; _errand = what; _lookAfter = look; _station = null; _following = null;
            return true;
        }

        public void HandLook(Vector3 at) => _lookAfter = at;
    }
}
