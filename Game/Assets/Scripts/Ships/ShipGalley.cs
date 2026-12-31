using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Ships;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// The kitchen aboard. All a kitchen knows it knows by a thing's key (what is in a pot, which rings burn, how much is left in a bag), and a thing gets another key when it is carried aboard
    /// or ashore: what was known goes along. And what is let go of aboard does what it does at home: food over a pot goes in, a pan beside a ring sits on it, trash over a bin is thrown away.
    /// </summary>
    public partial class Kitchen
    {
        /// <summary>The game that decides: a thing goes under another key from now on.</summary>
        public static void Renamed(string from, string to)
        {
            if (!Decides || from == null || to == null || from == to) return; bool others = false;
            if (States.TryGetValue(from, out var s)) { States.Remove(from); States[to] = s; Changed(to); }
            foreach (var k in Used.Keys.Where(k => k.EndsWith(":" + from)).ToList()) { Used[k.Substring(0, k.Length - from.Length) + to] = Used[k]; Used.Remove(k); others = true; }
            if (Rings.TryGetValue(from, out int lit)) { Rings.Remove(from); Rings[to] = lit; others = true; } if (Taps.Remove(from)) { Taps.Add(to); others = true; }
            foreach (var k in Cooker.LitAt.Keys.Where(k => k.StartsWith(from + "/")).ToList()) { Cooker.LitAt[to + k.Substring(from.Length)] = Cooker.LitAt[k]; Cooker.LitAt.Remove(k); }
            Move(Sink.RunningSince, from, to); var i = Instance;
            if (i != null)
            {
                Move(i._lastBaste, from, to); Move(i._kettleOn, from, to); Move(i._kettleBoiled, from, to); Move(i._toastLeft, from, to); Move(i._mixLeft, from, to); Move(i._microLeft, from, to); Move(i._startedBy, from, to); Move(i._coffeeOn, from, to); Move(i._coffeeBy, from, to);
                foreach (var k in i._coffeeOn.Where(q => q.Value.cup == from).Select(q => q.Key).ToList()) i._coffeeOn[k] = (i._coffeeOn[k].at, to);
            }
            if (others) OthersChanged();
        }
        static void Move<T>(Dictionary<string, T> d, string from, string to) { if (d.TryGetValue(from, out var v)) { d.Remove(from); d[to] = v; } }

        /// <summary>Let go of aboard: as OnApplied does it for the house, but at once and in her own space, as she may be under way.</summary>
        internal static void SettleAboard(string key, Ship ship)
        {
            var i = Instance; if (i == null || !Decides || !Placed.All.TryGetValue(key, out var p) || p == null) return; var t = p.transform; string id = p.catalogueId;
            if (i.IntoBin(p, new HouseLayout.State { key = key, id = id, present = true, pos = t.position, rot = t.rotation })) return;
            if (p.GetComponent<FoodItem>() != null)
            {
                var c = p.Bounds.center; foreach (var v in Vessel.All) if (v != null && v.gameObject.activeInHierarchy && v.Key != null && v.Catches(c)) { i.StartCoroutine(Later(() => i.AddTo(key, v.Key, v.LastBy, v.LastWho))); return; }
            }
            var pan = p.GetComponent<Vessel>(); if (pan == null || !pan.OnHob) return;
            foreach (var cooker in Cooker.All)
            {
                if (cooker == null) continue; int ring = cooker.RingNear(t.position, 0.16f); if (ring < 0) continue; var on = cooker.RingPoint(ring); if ((on - t.position).sqrMagnitude < 0.0004f) return; var up = ship.transform.rotation;
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = on, rot = up * Quaternion.Euler(0, (Quaternion.Inverse(up) * t.rotation).eulerAngles.y, 0) }, true); return;
            }
        }
    }
}

namespace Together.AI
{
    public partial class AiAgent
    {
        Vector3 _shipBeside;
        /// <summary>Aboard, told to walk to a thing that stands in the same ship (a plate, a stove, a chest of drawers): to a free spot of floor beside it. True: seen to this frame.</summary>
        bool ShipThing(Ship s, Target t)
        {
            if (t.transform == null || t.transform.GetComponentInParent<Placed>() is not Placed p || !ShipRooms.Aboard(p) || !p.transform.IsChildOf(s.transform)) return false;
            if (_shipFor != t)
            {
                _shipFor = t; _shipWay = null; if (!ShipRooms.Beside(s, p, _me.AboardAt, out _shipBeside, out _shipWay)) { _shipFor = null; Finish($"you couldn't find the way to {t.name} through the ship"); return true; }
            }
            if ((_shipBeside - _me.AboardAt).magnitude < 0.8f || _shipWay == null || _shipWay.Count == 0) { _shipWay = null; _shipFor = null; Finish(Arrived(t)); return true; }
            return ShipStep(s);
        }
    }
}
