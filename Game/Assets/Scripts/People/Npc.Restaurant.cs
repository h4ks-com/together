using System;
using System.Collections.Generic;
using System.Linq;
using Together.Net;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    // Eating out. A restaurant's customers are the street's own people: someone free walks there, and while they are
    // inside the restaurant walks them (to a seat, through the meal, out again) while they stay themselves: their own
    // body and voice, and a mind that wakes if someone at the table speaks to them.
    public partial class Npc
    {
        Restaurant.Diner _dining; bool _atTable; Vector3 _dinePos;
        bool _goingToEat; Action<Npc> _eatArrived; float _eatBy, _ateAt = -999f, _noEatUntil;

        /// <summary>Inside a restaurant as a customer.</summary>
        public bool Dining => _atTable;
        public bool GoingToEat => _goingToEat;

        /// <summary>The host: somebody free to go out to eat (not working, not in a talk, not just fed; by night only a
        /// rush brings them out). Nearer ones sooner, with some chance in it. Null: nobody is.</summary>
        public static Npc FreeToEat(Vector3 near, float again, bool rush)
        {
            if (!Decides || !_mapReady) return null;
            int t = NpcClock.NowMin;
            bool night = t >= 22 * 60 + 30 || t < 7 * 60;
            Npc best = null; float bestScore = float.MaxValue;
            foreach (var n in All)
            {
                if (n == null || n.who == null || !n.Here || !n._placed) continue;
                if (n._atTable || n._goingToEat || n.Engaged || n._thinking || n._held != null) continue;
                if (n._town != null || n._outing != null || n._rail != null || n._coast || n._far != null || Time.time < n._townDueAt) continue;      // (in the town, or on the way: too far to come for dinner)
                if (Time.time - n._ateAt < again || Time.time < n._noEatUntil) continue;
                if (n._shouldWork) continue;
                if (!rush && (night || n.Asleep)) continue;
                float score = (n._offStreet ? 120f : FlatDistance(n._pos, near)) + UnityEngine.Random.Range(0f, 80f);
                if (score < bestScore) { best = n; bestScore = score; }
            }
            return best;
        }

        /// <summary>Sets off for the sidewalk outside a restaurant. False if they can't get there.</summary>
        public bool GoEat(Vector3 street, string placeName, Action<Npc> arrived)
        {
            if (_offStreet && !ComeOn()) { _noEatUntil = Time.time + 60f; return false; }
            bool way = Route(street, false, out float len, out bool part);
            // (a long way round is called "part of the way" even when it ends at the very spot: where it ends is what counts)
            if (way && part && _route != null && _route.Count > 0 && FlatDistance(_route[_route.Count - 1], street) < 1.5f) part = false;
            if (!way || part)
            {
                bool a = NavMesh.SamplePosition(_pos, out var ha, 3f, NavMesh.AllAreas), b = NavMesh.SamplePosition(street, out var hb, 3f, NavMesh.AllAreas);
                Debug.Log($"[People] {Name} can't walk to {placeName}: from {_pos} ({(a ? "on the map at " + ha.position : "not on the map")}) to {street} ({(b ? "on the map at " + hb.position : "not on the map")}); {(part ? "only part of the way: " + (_route != null && _route.Count > 0 ? "as far as " + _route[_route.Count - 1] : "") : "no path")}");
                _route = null; _noEatUntil = Time.time + 90f; return false;
            }
            _goingTo = null; _following = null; _station = null; _errand = null;
            _goingToEat = true; _eatArrived = arrived;
            _eatBy = Time.time + Mathf.Max(60f, len / WalkSpeed * 2f + 20f) / Hurry; _ownUntil = _eatBy;
            Note($"[You are going out to eat at {placeName}.]");
            Debug.Log($"[People] {Name} sets off to eat at {placeName}: {len:0} m");
            return true;
        }

        /// <summary>Not going after all (it shut before they got there, or there was no way in).</summary>
        public void EatOff()
        {
            _goingToEat = false; _eatArrived = null; _ownUntil = 0; _noEatUntil = Time.time + 60f;
        }

        /// <summary>At the restaurant's door: from here until they are back on the sidewalk it walks them.</summary>
        public void BeginDining(Restaurant.Diner d)
        {
            _dining = d; _atTable = true; _dinePos = _pos;
            _route = null; _goingTo = null; _following = null; _seated = false; _goingToEat = false; _eatArrived = null;
        }

        /// <summary>Each frame at a restaurant: where its diner is, they are. When it has gone, they are back out on
        /// the street where it left off, and their day carries on.</summary>
        void Dine()
        {
            if (_dining == null)
            {
                _atTable = false; _pos = _dinePos; _seated = false; _speedNow = 0; _ateAt = Time.time; _ownUntil = 0; _routineAt = Time.time + 1.5f;
                if (NavMesh.SamplePosition(_pos, out var hit, 3f, NavMesh.AllAreas)) _pos = hit.position;
                return;
            }
            _pos = _dinePos = _dining.Position; _yaw = _dining.Yaw; _speedNow = _dining.Speed; _seated = _dining.Seated;
        }

        /// <summary>Something a customer says (the restaurant's words for the moment), in their own voice.</summary>
        internal void SayAtTable(string text) => Say(text, true);

        /// <summary>One of their own lines for a moment at the table ("order", "thanks"). False: they have none.</summary>
        internal bool TableLine(string moment, string dish)
        {
            List<string> set = null;
            who.lines?.TryGetValue(moment, out set);
            if (set == null || !set.Any(l => !string.IsNullOrWhiteSpace(l)) || Engaged) return false;
            Line(moment, 0f, null, dish);
            return true;
        }

        internal void TableFace(string face, float secs)
        {
            if (_body != null) _body.SetFace(face, secs);
            if (Net != null && Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "npc.face", who.num + "|" + face);
        }

        /// <summary>What happened to them there, for the next time they think.</summary>
        internal void AtTable(string what) => Note("[" + what + "]");

        // ------------------------------------------------------------------ working at one (Restaurant.Staff runs the work)

        /// <summary>It is their working time and they are about (not at a table themselves).</summary>
        public bool OnShift => Present && _placed && !_atTable && _shouldWork;
        /// <summary>The place they work at is in its opening hours.</summary>
        public bool PlaceOpen => _part == Part.Open;
        /// <summary>Not in a talk: someone speaking to them has their attention, and the work waits.</summary>
        public bool StaffFree => !Engaged && !_thinking;
        public bool StaffWalking => Walking;

        /// <summary>Walks to a spot in the place they work. False if there is no way.</summary>
        public bool StaffGo(Vector3 to)
        {
            if (!Route(to, true, out _, out _)) return false;
            _goingTo = null; _errand = Title; _station = null; _following = null; _lookAfter = null; _arriveEmote = null;
            StaffHold(30f);
            return true;
        }

        /// <summary>The work has them for a while: no pottering about meanwhile.</summary>
        public void StaffHold(float seconds) { _potterAt = Mathf.Max(_potterAt, Time.time + seconds); }

        /// <summary>Turned to what their hands are doing, for a few seconds.</summary>
        public void StaffFace(Vector3 at) { _workAt = at; _workUntil = Time.time + 3f; }
        Vector3 _workAt; float _workUntil = -1f;

        public void StaffLine(string moment, string toName = null) { if (!Engaged) Line(moment, 0f, toName); }
    }
}
