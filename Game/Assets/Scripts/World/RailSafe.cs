using System.Collections.Generic;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Keeps whoever walks by themselves off the railway round the coast. Wild animals never step on the rails: they go over at a crossing, and only while no
    /// train is due for longer than it takes them. Pets do the same, and where whoever they belong to walked over in open country, with no crossing anywhere near, they
    /// wait at the side until no train is due and then follow over. Whoever is on the rails all the same when a train is coming gets off them first. The trains
    /// themselves never stop for any of this.
    /// </summary>
    public static class RailSafe
    {
        /// <summary>Half as wide as what is kept clear: the rails with their ballast; and, higher up, what a passing train fills.</summary>
        const float Half = 5.2f, HalfHigh = 4.1f, Sq = 32f;
        static Dictionary<long, List<int>> _near; static Rail.Loop _of;
        static long Key(int a, int b) => ((long)a << 32) ^ (uint)b;
        /// <summary>Where by the line a spot is: how far to the right of its middle, how high over the rails, and which of its points is nearest. False: nowhere near.</summary>
        static bool By(Vector3 p, out float side, out float up, out int at, out Vector3 right)
        {
            side = up = 0; at = -1; right = Vector3.right; if (!Rail.Go) return false; var lp = Rail.Loops[0];
            if (_near == null || _of != lp)
            {
                var g = new Dictionary<long, List<int>>(); for (int i = 0; i < lp.p.Length; i++) { int cx = Mathf.FloorToInt(lp.p[i].x / Sq), cz = Mathf.FloorToInt(lp.p[i].z / Sq); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { long k = Key(cx + a, cz + b); if (!g.TryGetValue(k, out var l)) g[k] = l = new List<int>(); l.Add(i); } }
                _near = g; _of = lp; _along.Clear(); _due.Clear();
            }
            if (!_near.TryGetValue(Key(Mathf.FloorToInt(p.x / Sq), Mathf.FloorToInt(p.z / Sq)), out var li)) return false;
            float best = 1e9f; foreach (int i in li)
            {
                Vector3 a = lp.p[i], b = lp.p[(i + 1) % lp.p.Length]; float ex = b.x - a.x, ez = b.z - a.z, len = ex * ex + ez * ez, t = Mathf.Clamp01(((p.x - a.x) * ex + (p.z - a.z) * ez) / Mathf.Max(1e-4f, len)), dx = p.x - a.x - ex * t, dz = p.z - a.z - ez * t, d = dx * dx + dz * dz;
                if (d >= best) continue; best = d; at = i; right = new Vector3(ez, 0, -ex).normalized; side = dx * right.x + dz * right.z; up = p.y - Mathf.Lerp(a.y, b.y, t);
            }
            return best < 24f * 24f;
        }
        static bool In(float side, float up, float more = 0) { side = Mathf.Abs(side); return up > -1.3f && up < 0.8f && side < Half + more || up >= 0.8f && up < 5f && side < HalfHigh + more; }
        /// <summary>On the rails there, or in the room a train takes over them?</summary>
        public static bool On(Vector3 p) => By(p, out float side, out float up, out _, out _) && In(side, up);

        // ---- the trains
        static readonly Dictionary<TownRoute, Dictionary<int, float>> _along = new Dictionary<TownRoute, Dictionary<int, float>>(); static readonly Dictionary<long, (float until, bool due)> _due = new Dictionary<long, (float, bool)>();
        /// <summary>Is a train there now, or will one be within so many seconds?</summary>
        static bool Due(int at, float within)
        {
            var rt = RailTrack.One; if (rt == null) return false; long key = Key(at, Mathf.CeilToInt(within)); if (_due.TryGetValue(key, out var had) && Time.time < had.until) return had.due; if (_due.Count > 4000) _due.Clear();
            bool due = false; foreach (var r in rt.trains)
            {
                if (r == null) continue; if (!_along.TryGetValue(r.route, out var l)) _along[r.route] = l = new Dictionary<int, float>(); if (!l.TryGetValue(at, out float s)) l[at] = s = r.route.Near(Rail.Loops[0].p[at]); if (r.Passes(s, Mathf.Ceil(within) + 0.3f)) { due = true; break; }
            }
            _due[key] = (Time.time + 0.25f, due); return due;
        }

        // ---- wild animals
        /// <summary>May one that goes so fast not take that step? Onto the rails never, but over a crossing when there is time enough; off them always.</summary>
        public static bool Bars(Vector3 from, Vector3 to, float pace)
        {
            if (!By(to, out float side, out float up, out int at, out _) || !In(side, up)) return false; bool was = By(from, out float side0, out float up0, out _, out _) && In(side0, up0);
            if (RailCross.Deck(to)) { if (was) return false; return Due(at, 2 * Half / Mathf.Max(0.15f, pace) + 7f); }
            return !was || Mathf.Abs(side) <= Mathf.Abs(side0) && !RailCross.Deck(from) || RailCross.Deck(from);
        }
        /// <summary>It stands before a crossing and a train is due: it waits there.</summary>
        public static bool Waits(Vector3 from, Vector3 to, float pace) => RailCross.Deck(to) && !On(from) && Bars(from, to, pace);
        /// <summary>The way from here to there goes over the rails: by which spot of a crossing near here it goes first. Null: straight on, or no crossing near.</summary>
        public static Vector3? Round(Vector3 from, Vector3 to, float reach = 70f)
        {
            if (!By(from, out float a, out float up, out _, out _) || up < -3f || up > 3f) return null; if (!Crosses(from, to)) return null; return RailCross.Over(from, a, reach);
        }
        static bool Crosses(Vector3 from, Vector3 to)
        {
            if (!By(from, out float a, out _, out _, out _)) return false; float d = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z)); int n = Mathf.Clamp(Mathf.CeilToInt(d / 6f), 1, 12);
            for (int k = 1; k <= n; k++) if (By(Vector3.Lerp(from, to, k / (float)n), out float b, out _, out _, out _) && a * b < 0) return true; return false;
        }
        /// <summary>One that is on the rails outside a crossing (put there, not walked), or anywhere on them with a train coming: a step off them, to the nearer side.</summary>
        public static bool Off(ref Vector3 pos, float dt, out float yaw)
        {
            yaw = 0; if (!By(pos, out float side, out float up, out int at, out var right) || !In(side, up)) return false; if (RailCross.Deck(pos) && !Due(at, 3f)) return false;
            var go = right * (side >= 0 ? 1 : -1); yaw = Mathf.Atan2(go.x, go.z) * Mathf.Rad2Deg; pos += go * Mathf.Min(6f * dt, Half + 0.3f - Mathf.Abs(side)); if (up < 0.8f) { float y = Rail.GroundAt(pos.x, pos.z); if (Mathf.Abs(y - pos.y) < 1.2f) pos.y = Mathf.MoveTowards(pos.y, y, 3f * dt); } return true;
        }

        /// <summary>How much higher one that flies over the rails goes there, clear of any train.</summary>
        public static float Lift(Vector3 p) { if (!By(p, out float side, out float up, out _, out _) || up < -2f || up > 6.5f) return 0; return (6.5f - up) * Mathf.SmoothStep(1, 0, (Mathf.Abs(side) - Half) / 10f); }

        // ---- pets, and companions
        /// <summary>Where one that follows somebody may be, of where it was and where it would go now. stays: it has no business over there (it waits, or is at home), and is never on the rails.</summary>
        public static Vector3 Keep(Vector3 was, Vector3 now, float dt, bool stays, out bool held)
        {
            held = false; if (!By(now, out float side, out float up, out int at, out var right)) return now;
            bool on = In(side, up), from = By(was, out float side0, out float up0, out int at0, out var right0) && In(side0, up0);
            // (a step too long to have been on the rails in between is over them as well)
            if (!on && !from && !(side * side0 < 0 && (now - was).sqrMagnitude < 40f * 40f && up0 < 5f && up < 5f && up > -1.3f && up0 > -1.3f)) return now;
            if (from)
            {
                if (!stays && !Due(at0, 4f)) return now; if (!on && Mathf.Abs(side) >= Half) return now; held = true; var go = right0 * (side0 >= 0 ? 1 : -1); var p = was + go * Mathf.Min(9f * dt, Half + 0.3f - Mathf.Abs(side0)); return p;
            }
            if (!stays && !Due(at, RailCross.Deck(now) ? 7f : 15f)) return now; held = true; return was;
        }
        /// <summary>A companion who walks somewhere: the way they may go of the way they want to (both in the world's directions). Onto the rails with a train due: they wait; on them with one coming: off, at a run.</summary>
        public static Vector3 Walks(Vector3 pos, Vector3 way, float run)
        {
            if (!By(pos, out float side, out float up, out int at, out var right)) return way; if (In(side, up)) { if (!Due(at, 5f)) return way; return right * ((side >= 0 ? 1 : -1) * Mathf.Max(3f, run)); }
            if (way.sqrMagnitude < 0.01f) return way; var next = pos + way.normalized * 1.3f; return By(next, out float s2, out float u2, out int at2, out _) && In(s2, u2) && !RailCross.Deck(next) && Due(at2, 12f) ? Vector3.zero : way;
        }
    }
}
