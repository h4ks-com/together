using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>The people who work at the store, as its jobs board and its doors see them; and the words they have
    /// for a customer with no thought needed.</summary>
    public partial class Npc : IShopHand
    {
        /// <summary>Is this body someone who works at the shop (the doors open for them out of hours)?</summary>
        public static bool IsStaff(GameObject go)
        {
            if (go == null) return false;
            foreach (var n in All)
            {
                if (n == null || !n.StoreStaff) continue;
                if (go == n.gameObject || go.transform.IsChildOf(n.transform)) return true;
            }
            return false;
        }

        /// <summary>Their share of the store's work, from the board.</summary>
        public ShopWork Work { get; private set; }

        bool _working;
        string _away;

        /// <summary>At work in the shop and not on a break: someone another can leave the shop to.</summary>
        public bool CoversFor => Present && _working;

        /// <summary>Their tea break (a quarter of an hour, in the stock room), while somebody else is at work to cover.</summary>
        bool TeaNow(int t, Part part)
        {
            if (!StoreStaff || part != Part.Open) return false;
            int from = Minutes(who.tea, -1);
            if (from < 0 || t < from || t >= from + 15) return false;
            foreach (var n in All) if (n != null && n != this && n.StoreStaff && n.CoversFor) return true;
            return false;
        }

        /// <summary>Where they go when they get to work: their place on the board (a till, the deli), else the till for
        /// whoever keeps the store and the stock room for anyone else.</summary>
        string WorkPlace()
        {
            // (before opening with gaps on the shelves, the day starts with stock from the stock room)
            if (PartNow == DayPart.BeforeOpen && floor != null && floor.GapCount > 0) return "the stock room";
            if (ShopBoard.Has(Name, ShopJobs.Till2) && !ShopBoard.Has(Name, ShopJobs.Till1)) return "till 2";
            if (ShopBoard.Has(Name, ShopJobs.Deli) && !ShopBoard.Has(Name, ShopJobs.Till1)) return "the deli counter";
            if (who.job != NpcDoc.Jobs.Keeper && !ShopBoard.Has(Name, ShopJobs.Till1)) return "the stock room";
            return "register 1 (behind the counter)";
        }

        public string HandName => Name;
        public bool HandHere => Present;
        public Vector3 HandPos => _pos;
        public float HandYaw => _yaw;
        public bool HandWalking => Walking;
        public bool HandWorking => _placed && !_offStreet && _working;
        public bool HandFree => !_thinking && !Engaged && !RiteHolds && Time.time > _ownUntil && Time.time - _mindSpokeAt > 20f && _following == null && _held == null && !(_knockDoor != null && Time.time - _knockAt < 60f) && _goingTo == null;
        public string HandAway => _away;
        /// <summary>Whoever keeps the store has the first say in who does what.</summary>
        public bool HandLeads => who.job == NpcDoc.Jobs.Keeper;

        public bool HandGo(Vector3 at, Vector3? look, bool exact, string what)
        {
            if (!Route(at, exact, out _, out _)) return false;
            _goingTo = null; _errand = what; _lookAfter = look; _station = null; _following = null;
            return true;
        }

        public void HandLook(Vector3 at) => _lookAfter = at;

        /// <summary>A word to somebody they work with as the jobs change hands: aloud, if anyone is near enough to hear.</summary>
        public void SayAside(string text, float after = 0f)
        {
            if (after > 0f) { StartCoroutine(AsideLater(after, text)); return; }
            if (Present && !_thinking && !Engaged && Time.time >= _quietUntil && AnyoneNear()) Say(text, true);
        }

        System.Collections.IEnumerator AsideLater(float seconds, string text)
        {
            yield return new WaitForSeconds(seconds / Hurry);
            if (this != null) SayAside(text);
        }

        // ------------------------------------------------------------------ a word without a thought

        float _servedAt;
        readonly Dictionary<string, float> _waiting = new Dictionary<string, float>();

        /// <summary>Someone waiting at their till or the deli counter for a while with nobody talking to them gets the
        /// usual word (no thought needed; their mind wakes if the customer answers).</summary>
        void Serve()
        {
            if (Time.time - _servedAt < 20f || !_working || Walking || _thinking || Engaged || Time.time - _spokeAt < 15f || floor == null) return;
            var till = Work.Till;
            foreach (var c in Customers())
            {
                if (!c.at.HasValue) continue;
                bool atTill = till != null && FlatDistance(c.at.Value, till.customer) < 1.6f && c.basket > 0;
                bool atDeli = !atTill && ShopBoard.Has(Name, ShopJobs.Deli) && FlatDistance(c.at.Value, floor.counterCustomer) < 1.6f && FlatDistance(_pos, floor.counter) < 1f;
                if (!atTill && !atDeli) { _waiting.Remove(c.name); continue; }
                if (!_waiting.TryGetValue(c.name, out float since)) { _waiting[c.name] = Time.time; continue; }
                if (Time.time - since < 6f) continue;
                _waiting[c.name] = Time.time + 600f;     // (once a visit to the till)
                _servedAt = Time.time;
                _talkingWith = c.name; _talkingUntil = Time.time + 20f;
                Line(atTill ? "next" : "deli", 0f, c.name);
                Note($"[{c.name} is waiting at {(atTill ? "your register with their shopping" : "the deli counter")}; you said the usual word.]");
                break;
            }
        }
    }
}
