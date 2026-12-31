using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The ferries over the open sea. The land's own data say which places a line calls at and where deep water leads from
    /// one to the next; everything else is worked out here, the same on every computer: where the pier stands at each stop,
    /// how a ship comes in, lies alongside it and turns away again, its two lanes (each keeps to its own right), and a
    /// timetable by which two ships never want the same berth. The ships themselves go like the trams and the canal boats
    /// (Town/Round.cs): by the room's clock.
    /// </summary>
    public sealed class SeaLines : MonoBehaviour
    {
        /// <summary>A pier: from its foot on the shore out to its head, where a ship lies along the far side.</summary>
        public sealed class Pier { public string stop, line; public Vector2 foot, head, toShore, berth; public float yaw, cost; public int shallow; }
        public sealed class Line { public string id, name; public TownRoute route; public int ships; public readonly List<Pier> piers = new List<Pier>(); public List<Vector2> pts; public List<(string name, float s)> stops; public float shallow, lane = Lane; }

        public const float ShipLong = 18f, ShipWide = 5.2f, Draft = 1.0f, Lane = 16f, Turn = 24f, HeadDeep = 2.84f, HeadWide = 6.1f, SpanLong = 6f; const float Deck = TownPlan.Street;
        /// <summary>The lines there are (none before the island has been thought out).</summary>
        public static List<Line> All { get; private set; } = new List<Line>();
        static TownLand _land; static TownPlan _plan;

        /// <summary>Thought out with the island, on its thread: before the ways on foot are, so that they lead out onto the piers.</summary>
        public static void Plan(TownPlan plan, TownLand land)
        {
            if (!BigLand.There || BigLand.Ferries.Length == 0) return; var clock = System.Diagnostics.Stopwatch.StartNew(); _plan = plan; _land = land; try { All = Make(); } catch (Exception e) { Debug.LogError("[Sea] couldn't be thought out: " + e); All = new List<Line>(); }
            foreach (var l in All) foreach (var p in l.piers) { if (BigLand.Own(p.head.x, p.head.y) < 0.5f && BigLand.Own(p.foot.x, p.foot.y) < 0.5f) continue; if (p.head != p.foot) plan.bridges.Add(new TownPlan.Bridge { a = -(p.head - p.toShore * 1f), b = -p.foot, deck = Deck }); plan.places.Add(new TownPlan.Place { name = p.stop.StartsWith("the ") ? p.stop.Substring(4) + " Ferry" : p.stop + " Ferry", alias = "sea ferry ship " + l.name + " landing pier", at = -(p.foot + p.toShore * 2f) }); }
            Together.Ships.IslesHarbor.Bridges(plan); Debug.Log($"[Sea] the ferries' ways in {clock.ElapsedMilliseconds} ms");
        }

        // ------------------------------------------------------------------ where they go

        static float High(Vector2 p) { BigLand.Undug = true; float y = _land.At(-p); BigLand.Undug = false; return y; }      // (the ferries go by the sea as it was before the channel was dug for the big ships)
        static bool Deep(Vector2 p, float by = 0.6f) => High(p) < TownPlan.Sea - Draft - by && !Stands(p);
        /// <summary>Is something of the city's standing in the water there (a landing, a bridge)?</summary>
        static bool Stands(Vector2 p)
        {
            return _stands.Contains((Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y)));
        }
        /// <summary>The square metres of water that something stands in or over (world).</summary>
        static readonly HashSet<(int, int)> _stands = new HashSet<(int, int)>();
        static void Mark()
        {
            _stands.Clear(); void Round(Vector2 m, float r) { int k = Mathf.CeilToInt(r); for (int i = -k; i <= k; i++) for (int j = -k; j <= k; j++) if (i * i + j * j <= r * r) _stands.Add((Mathf.FloorToInt(-m.x) + i, Mathf.FloorToInt(-m.y) + j)); }
            foreach (var q in _plan.props) if (q.afloat && !q.kind.Contains("bridge")) Round(new Vector2(q.x, q.y), 5f);
            foreach (var b in _plan.bridges) { var e = b.b - b.a; int n = Mathf.CeilToInt(e.magnitude / 2f); for (int i = 0; i <= n; i++) Round(b.a + e * i / Mathf.Max(1, n), 3.5f); }
        }
        static Vector2 Right(Vector2 d) => new Vector2(d.y, -d.x);

        static List<Line> Make()
        {
            BigLand.Warm(); _clear.Clear(); var l = new List<Line>(); var piers = new List<Pier>(); int n = 0; Mark();
            foreach (var f0 in BigLand.Ferries)
            {
                var f = FromHarbor(f0, out var side);
                var line = new Line { id = "sea" + ++n, name = f.name }; int at = 0; var ok = true;
                line.lane = Lane + 22f * l.Count(q => q.piers[0].stop == f.stops[0].name); var (visits, legs) = Lanes(line, f); var turns = new Dictionary<int, List<(List<Vector2> into, List<Vector2> away, int cutIn, int cutOut)>>();
                foreach (var s in f.stops)
                {
                    // (of the spots a pier could stand at, the first that a ship gets in to and away from, on every one of its calls there)
                    var spots = Spots(s.name, new Vector2(s.x, s.z), piers, at == 0 ? side : null, out string none); Pier p = null; List<(List<Vector2>, List<Vector2>, int, int)> how = null, second = null; Pier spare = null;
                    foreach (var q in spots) { how = Calls(q, at, visits, legs, out int bad); if (bad == 0) { p = q; break; } if (spare == null || bad < spare.shallow) { q.shallow = bad; spare = q; second = how; } }
                    if (p == null) { p = spare; how = second; } if (p == null) { Debug.LogWarning($"[Sea] no room for a pier at {s.name}: {none}"); ok = false; break; }
                    if (p.shallow > 0) Debug.LogWarning($"[Sea] {s.name}: no way in and out over deep water at any of {spots.Count} spots; the best has {p.shallow} shallow"); line.shallow += p.shallow; p.line = f.name; piers.Add(p); line.piers.Add(p); turns[at] = how; at++;
                }
                if (!ok) { foreach (var p in line.piers) piers.Remove(p); continue; }
                Lay(line, visits, legs, turns); line.route = TownRoute.Ship(line); line.ships = line.route.ships; l.Add(line);
            }
            // (lines that begin at one place share their first stretch: they go at the same intervals, set apart so that their ships never come near each other)
            foreach (var g in l.GroupBy(q => q.piers[0].stop)) if (g.Count() > 1) TownRoute.InStep(g.Select(q => q.route).ToList());
            return l;
        }

        /// <summary>A line of the city's begins outside the channel bridge, on the harbor's side of the channel, and not down in the
        /// lagoon behind the footbridges: no ship goes under those.</summary>
        static BigLand.Ferry FromHarbor(BigLand.Ferry f, out Func<Vector2, bool> side)
        {
            side = null; if (f.stops[0].name != "Harbor Landing") return f; int from = -1;
            // (the first of its way, past that bridge, with open water nearly all round)
            for (int i = 0; i < f.stops[1].at; i++) { if (f.pts[i].y < MouthZ) continue; int open = 0; for (int a = 0; a < 16; a++) if (Deep(f.pts[i] + new Vector2(Mathf.Cos(a * 0.3927f), Mathf.Sin(a * 0.3927f)) * 90f)) open++; if (open >= 11) { from = i; break; } }
            if (from < 0) return f; side = p => p.x > 590f && p.y > MouthZ - 25f; var stops = f.stops.Select(s => (s.name, s.x, s.z, Mathf.Max(0, s.at - from))).ToArray(); stops[0] = ("Harbor Mouth", f.pts[from].x, f.pts[from].y, 0); return new BigLand.Ferry { name = f.name, pts = f.pts.Skip(from).ToArray(), stops = stops };
        }
        const float MouthZ = 66f;

        /// <summary>The spots for a pier near where the line comes in, the best first: short, on a shore one can walk up, a ship's length of deep water before it, clear of the others and of what stands on the shore.</summary>
        static List<Pier> Spots(string name, Vector2 near, List<Pier> others, Func<Vector2, bool> side, out string none)
        {
            var found = new List<Pier>(); float least = 1e9f; int far = 0, steep = 0, cut = 0, full = 0, flat = 0;
            var goes = Reach(near); for (int ring = 0; ring < 22; ring++)
            {
                for (int a = 0; a < (ring == 0 ? 1 : 12); a++)
                {
                    var c = near + (ring == 0 ? Vector2.zero : new Vector2(Mathf.Cos(a * 0.5236f), Mathf.Sin(a * 0.5236f)) * ring * 26f); if (ring > 0 && !Deep(c, 0)) continue;
                    for (int k = 0; k < 24; k++)
                    {
                        var u = new Vector2(Mathf.Cos(k * 0.2618f), Mathf.Sin(k * 0.2618f)); float d = 0; while (d < 130f && High(c + u * d) < Deck) d += 1.5f; if (d >= 130f) { far++; continue; } float lo = Mathf.Max(0, d - 1.5f); for (int q = 0; q < 7; q++) { float m = (lo + d) / 2; if (High(c + u * m) < Deck) lo = m; else d = m; } d += 0.35f;
                        var foot = c + u * d; if (side != null && !side(foot)) continue; if (High(foot + u * 7f) > Deck + 4.2f || High(foot + u * 7f) < Deck - 0.35f || High(foot + u * 3f) < Deck - 0.35f || High(foot + u * 1.5f) > Deck + 0.9f) { steep++; continue; } if (!goes(foot + u * 6f)) { cut++; continue; } var along = Right(u); var was = found.Count;
                        // out from the foot in whole bays until a ship can lie across its end
                        for (int bays = 0; bays <= 20; bays++)
                        {
                            // (at a quay a ship lies right against it)
                            float head = bays == 0 ? 0 : bays * SpanLong + HeadDeep / 2, off = bays == 0 ? 1.45f + ShipWide / 2 : head + HeadDeep / 2 + 0.3f + ShipWide / 2; if (bays == 0) for (int m = 0; m < 4 && !Deep(foot - u * (off - ShipWide / 2)); m++) off += 0.25f; var berth = foot - u * off; bool lies = true;
                            for (int i = -3; i <= 3 && lies; i++) for (int j = -1; j <= 1 && lies; j++) if (!Deep(berth + along * (i * (ShipLong / 6f + 0.8f)) + u * (j * ShipWide / 2f))) lies = false;
                            if (!lies) continue; var h = foot - u * head; if (others.Any(o => (o.berth - berth).magnitude < 46f || (o.head - h).magnitude < 40f) || Busy(berth, along) || !Free(foot, h, u)) { full++; was = -1; break; }
                            float cost = bays * 6f + ring * 14f + Mathf.Abs(High(foot + u * 7f) - Deck) * 5f + Mathf.Min(NoRoom(berth, along, u), NoRoom(berth, -along, u)) * 9f; for (float q = 0; q < 1f; q += 0.04f) if (!Deep(Vector2.Lerp(berth - u * 12f, near, q), 0)) cost += 25f; least = Mathf.Min(least, cost); found.Add(new Pier { stop = name, foot = foot, head = h, toShore = u, berth = berth, yaw = Mathf.Atan2(u.x, u.y) * Mathf.Rad2Deg, cost = cost }); break;
                        }
                        if (found.Count == was) flat++;
                    }
                }
                if (found.Count > 0 && ring >= 1 && ring * 14f > least + 60f) break;
            }
            // (not a dozen that are all but the same one)
            found.Sort((a, b) => a.cost.CompareTo(b.cost)); var l = new List<Pier>(); foreach (var p in found) { if (l.Count >= 14) break; if (!l.Any(o => (o.berth - p.berth).magnitude < 14f && Vector2.Dot(o.toShore, p.toShore) > 0.8f)) l.Add(p); }
            none = $"{far} ways with no shore within 130 m, {steep} up too steep or too low a shore, {cut} onto land that leads nowhere, {flat} with no deep water at the end of the longest pier, {full} with something there already"; return l;
        }
        /// <summary>Does nothing stand where the pier comes ashore, and for a few steps on (the city's own things; world)?</summary>
        static bool Free(Vector2 foot, Vector2 head, Vector2 u)
        {
            if (_plan == null || BigLand.Own(foot.x, foot.y) < 0.02f) return true; Vector2 a = -head, b = -(foot + u * 9f), e = b - a; float len = e.magnitude; e /= len;
            foreach (var q in _plan.props) { if (q.afloat) continue; var d = q.P - a; float t = Mathf.Clamp(Vector2.Dot(d, e), 0, len); if ((d - e * t).sqrMagnitude < 3.6f * 3.6f) return false; }
            for (float t = 0; t <= len; t += 2f) { var p = a + e * t; if (TownPlan.Ours(p, -3f)) return false; foreach (var w in _plan.buildings) if ((w.Centre - p).sqrMagnitude < 2500f && w.Contains(p, 2.5f)) return false; foreach (var q in _plan.pads) if (q.Out(p) < 2.5f) return false; }
            return true;
        }
        /// <summary>Of a full turn away from the shore, going on that way from the berth: how many of its spots are too shallow.</summary>
        static int NoRoom(Vector2 berth, Vector2 way, Vector2 toShore)
        {
            var c = berth + way * 14f - toShore * Turn; int n = 0; for (int a = 0; a < 14; a++) if (!Deep(c + new Vector2(Mathf.Cos(a * 0.4488f), Mathf.Sin(a * 0.4488f)) * (Turn + ShipWide / 2f + 1f), 0.25f)) n++; return n;
        }

        /// <summary>Which spots of the shore lead somewhere on foot: to the town the stop is for, or, where there is none, onto
        /// more land than a rock's.</summary>
        static Func<Vector2, bool> Reach(Vector2 near)
        {
            const float C = 8f; int N0 = Mathf.RoundToInt(BigLand.Size / C); var firm = new Dictionary<int, bool>(); int At(Vector2 p) { int i = Mathf.FloorToInt((p.x - BigLand.X0) / C), j = Mathf.FloorToInt((p.y - BigLand.Z0) / C); return i < 0 || j < 0 || i >= N0 || j >= N0 ? -1 : j * N0 + i; }
            bool Firm(int k)
            {
                if (firm.TryGetValue(k, out var f)) return f; int i = k % N0, j = k / N0; var m = new Vector2(BigLand.X0 + (i + 0.5f) * C, BigLand.Z0 + (j + 0.5f) * C); if (BigLand.Own(m.x, m.y) >= 0.5f) f = High(m) > Deck - 0.5f;
                else { float a = BigLand.Node(i, j), b = BigLand.Node(i + 1, j), c = BigLand.Node(i, j + 1), d = BigLand.Node(i + 1, j + 1), gx = (b + d - a - c) / (2 * C), gz = (c + d - a - b) / (2 * C); f = (a + b + c + d) / 4 > TownPlan.Sea - 0.1f && gx * gx + gz * gz < 0.7f; } return firm[k] = f;
            }
            HashSet<int> Flood(int from, int most, Vector2 mid, float far) { var had = new HashSet<int>(); if (from < 0 || !Firm(from)) return had; var q = new Queue<int>(); q.Enqueue(from); had.Add(from); while (q.Count > 0 && had.Count < most) { int k = q.Dequeue(); foreach (int e in new[] { k - 1, k + 1, k - N0, k + N0 }) { if (e < 0 || e >= N0 * N0 || had.Contains(e) || !Firm(e)) continue; if (Mathf.Abs(BigLand.X0 + (e % N0) * C - mid.x) > far || Mathf.Abs(BigLand.Z0 + (e / N0) * C - mid.y) > far) continue; had.Add(e); q.Enqueue(e); } } return had; }
            HashSet<int> town = null; foreach (var t in BigLand.Towns.OrderBy(t => (new Vector2(t.at.x, t.at.z) - near).sqrMagnitude).Take(1)) if ((new Vector2(t.at.x, t.at.z) - near).magnitude < 900f) { town = Flood(At(new Vector2(t.at.x, t.at.z)), 200000, near, 1100f); if (town.Count < 40) town = null; }
            var known = new Dictionary<int, bool>(); return p => { int k = At(p); if (k < 0) return false; if (town != null) return town.Contains(k); if (known.TryGetValue(k, out var g)) return g; var l = Flood(k, 60, p, 600f); g = l.Count >= 60; foreach (int e in l) known[e] = g; return known[k] = g; };
        }

        /// <summary>Is there something of the city's in the way there (its own piers and bridges)?</summary>
        static bool Busy(Vector2 berth, Vector2 along)
        {
            var plan = _plan; if (plan == null || BigLand.Own(berth.x, berth.y) < 0.02f) return false; var m = new Vector2(-berth.x, -berth.y);
            foreach (var b in plan.bridges) { var e = b.b - b.a; float t = Mathf.Clamp01(Vector2.Dot(m - b.a, e) / Mathf.Max(1e-3f, e.sqrMagnitude)); if ((b.a + e * t - m).magnitude < 26f) return true; } return false;
        }

        // ---- the ships' way: from berth to berth in two lanes, with a turn no tighter than a ship makes

        static (List<int> visits, List<List<Vector2>> legs) Lanes(Line line, BigLand.Ferry f)
        {
            int n = f.stops.Length; var visits = Enumerable.Range(0, n).Concat(Enumerable.Range(1, Mathf.Max(0, n - 2)).Reverse()).ToList(); var legs = new List<List<Vector2>>();
            for (int v = 0; v < visits.Count; v++)
            {
                int a = visits[v], b = visits[(v + 1) % visits.Count]; int i0 = f.stops[a].at, i1 = f.stops[b].at, step = i1 > i0 ? 1 : -1; var way = new List<Vector2>(); for (int i = i0; ; i += step) { way.Add(f.pts[i]); if (i == i1) break; }
                var lane = new List<Vector2>();
                for (int i = 0; i < way.Count; i++)
                {
                    var d = (way[Mathf.Min(way.Count - 1, i + 2)] - way[Mathf.Max(0, i - 2)]).normalized; float o = line.lane; while (o > 0 && !(Deep(way[i] + Right(d) * o) && Deep(way[i] + Right(d) * (o + 4f)))) o -= 1f; lane.Add(way[i] + Right(d) * o);
                }
                // (drawn smooth, and pushed off whatever is shallow near it)
                var ring = new Vector2[8]; for (int e = 0; e < 8; e++) ring[e] = new Vector2(Mathf.Cos(e * 0.7854f), Mathf.Sin(e * 0.7854f)); var near = new bool[lane.Count]; for (int i = 0; i < lane.Count; i++) for (int e = 0; e < 8; e++) if (!Deep(lane[i] + ring[e] * 26f)) near[i] = true;
                for (int pass = 0; pass < 24; pass++) for (int i = 1; i < lane.Count - 1; i++)
                {
                    lane[i] = (lane[i - 1] + 2 * lane[i] + lane[i + 1]) / 4; if (!near[i]) continue; var off = Vector2.zero; foreach (var r in ring) { if (!Deep(lane[i] + r * 5f)) off -= r * 1.6f; if (!Deep(lane[i] + r * 10f)) off -= r * 0.9f; if (!Deep(lane[i] + r * 16f)) off -= r * 0.4f; } lane[i] += Vector2.ClampMagnitude(off, 2.4f);
                }
                legs.Add(Mend(lane));
            }
            return (visits, legs);
        }
        /// <summary>A lane with every stretch that comes too near a shallow steered anew round it.</summary>
        static List<Vector2> Mend(List<Vector2> lane)
        {
            bool Good(Vector2 a, Vector2 b) { for (float t = 0; t < 1f; t += 0.25f) if (!Clear(Vector2.Lerp(a, b, t))) return false; return true; }
            for (int turn = 0, from = 3; turn < 12; turn++)
            {
                int bad = -1; for (int i = from; i < lane.Count - 4; i++) if (!Good(lane[i], lane[i + 1])) { bad = i; break; } if (bad < 0) return lane; int next = bad + 1; while (next < lane.Count - 4 && !(Good(lane[next], lane[next + 1]) && Good(lane[next + 1], lane[next + 2]))) next++;
                // (from a little before it to somewhere after it)
                List<Vector2> round = null; int back = 0, on = 0; for (int more = 2; more <= 14 && round == null; more += 4) { back = Mathf.Max(1, bad - more); if (!Clear(lane[back])) continue; round = Steer(lane[back], (lane[back + 1] - lane[back - 1]).normalized, lane, next + 1, Mathf.Min(lane.Count - 2, next + 4 + more), false, out on); }
                if (round == null) { from = next + 1; continue; } var l = lane.Take(back).ToList(); l.AddRange(round); from = l.Count; l.AddRange(lane.Skip(on + 1)); lane = l;
            }
            return lane;
        }

        /// <summary>How a ship comes in to a pier, lies there and goes, for each time the line calls at that stop; and how many shallow spots there are in the best way.</summary>
        static List<(List<Vector2>, List<Vector2>, int, int)> Calls(Pier pier, int stop, List<int> visits, List<List<Vector2>> legs, out int shallow)
        {
            var turns = new List<(List<Vector2>, List<Vector2>, int, int)>(); int all = visits.Count; shallow = 0;
            for (int v = 0; v < all; v++)
            {
                if (visits[v] != stop) continue; var into = legs[(v + all - 1) % all]; var outOf = legs[v]; var t = Right(pier.toShore);
                List<Vector2> bi = null, bo = null; float least = 1e9f, bad = 0; int cutIn = 0, cutOut = 0;
                // (it lies straight at its berth for its own length, and leaves or meets its lane wherever that makes the best turn)
                foreach (var way in new[] { t, -t })
                {
                    List<Vector2> i0 = null, o0 = null; float ci = 1e9f, co = 1e9f, si = 0, so = 0; int ki = 0, ko = 0;
                    for (int k = 2; k < Mathf.Min(16, into.Count / 2); k++) { var e = into[into.Count - 1 - k]; var c = Curve(e, (into[into.Count - k] - into[into.Count - 2 - k]).normalized, pier.berth - way * 9f, way, out float cost, out float dry, ci + k * 10.8f); cost -= k * 10.8f; if (cost < ci) { ci = cost; i0 = c; si = dry; ki = k; } }
                    for (int k = 2; k < Mathf.Min(16, outOf.Count / 2); k++) { var s = outOf[k]; var c = Curve(pier.berth + way * 9f, way, s, (outOf[k + 1] - outOf[k - 1]).normalized, out float cost, out float dry, co + k * 10.8f); cost -= k * 10.8f; if (cost < co) { co = cost; o0 = c; so = dry; ko = k; } }
                    // (no single turn does it: steered round what is in the way, coming in the same as going, looked at backwards)
                    if (i0 == null || si > 0) { var back = Enumerable.Reverse(into).ToList(); var c = Steer(pier.berth - way * 9f, -way, back, 2, Mathf.Min(70, back.Count / 2), true, out int on); if (c != null) { c.Reverse(); i0 = c; si = 0; ki = on; ci = Long(c) - on * 10.8f; } }
                    if (o0 == null || so > 0) { var c = Steer(pier.berth + way * 9f, way, outOf, 2, Mathf.Min(70, outOf.Count / 2), true, out int on); if (c != null) { o0 = c; so = 0; ko = on; co = Long(c) - on * 10.8f; } }
                    if (i0 != null && o0 != null && ci + co < least) { least = ci + co; bi = i0; bo = o0; bad = si + so; cutIn = ki; cutOut = ko; }
                }
                if (bi == null) { bi = new List<Vector2> { pier.berth - t * 9f }; bo = new List<Vector2> { pier.berth + t * 9f }; bad = 99; }
                turns.Add((bi, bo, cutIn, cutOut)); shallow += (int)bad;
            }
            return turns;
        }
        static float Long(List<Vector2> l) { float s = 0; for (int i = 1; i < l.Count; i++) s += (l[i] - l[i - 1]).magnitude; return s; }

        static void Lay(Line line, List<int> visits, List<List<Vector2>> legs, Dictionary<int, List<(List<Vector2> into, List<Vector2> away, int cutIn, int cutOut)>> calls)
        {
            var pts = new List<Vector2>(); var stops = new List<(string, int)>(); int all = visits.Count; var turns = new List<(List<Vector2>, Vector2, List<Vector2>, int, int)>(); var had = new Dictionary<int, int>();
            foreach (int stop in visits) { had.TryGetValue(stop, out int k); had[stop] = k + 1; var c = calls[stop][k]; turns.Add((c.into, line.piers[stop].berth, c.away, c.cutIn, c.cutOut)); }
            for (int v = 0; v < all; v++)
            {
                var (bi, berth, bo, _, cutOut) = turns[v]; pts.AddRange(bi); pts.Add(berth); stops.Add((line.piers[visits[v]].stop, pts.Count - 1)); pts.AddRange(bo); var leg = legs[v]; int cutNext = turns[(v + 1) % all].Item4; for (int i = cutOut + 1; i < leg.Count - 1 - cutNext; i++) pts.Add(leg[i]);
            }
            // (it begins at the first stop: the timetable counts from there)
            int first = stops[0].Item2; pts = pts.Skip(first).Concat(pts.Take(first)).ToList(); var clean = new List<Vector2> { pts[0] }; var map = new Dictionary<int, int> { [0] = 0 }; for (int i = 1; i < pts.Count; i++) { if ((pts[i] - clean[clean.Count - 1]).sqrMagnitude > 0.01f) clean.Add(pts[i]); map[i] = clean.Count - 1; }
            var gone = new float[clean.Count + 1]; for (int i = 1; i <= clean.Count; i++) gone[i] = gone[i - 1] + (clean[i % clean.Count] - clean[i - 1]).magnitude;
            line.pts = clean; line.stops = stops.Select(q => (q.Item1, gone[map[(q.Item2 - first + pts.Count) % pts.Count]])).ToList();
        }

        /// <summary>Deep water for a ship whichever way it lies: at a spot and all round it.</summary>
        static bool Clear(Vector2 p)
        {
            int k = Mathf.FloorToInt((p.x - BigLand.X0) / 2f) * 8192 + Mathf.FloorToInt((p.y - BigLand.Z0) / 2f); if (_clear.TryGetValue(k, out var c)) return c;
            c = Deep(p, 0.35f); for (int e = 0; e < 8 && c; e++) c = Deep(p + new Vector2(Mathf.Cos(e * 0.7854f), Mathf.Sin(e * 0.7854f)) * (ShipWide / 2f + 1.6f), 0.35f); return _clear[k] = c;
        }
        static readonly Dictionary<int, bool> _clear = new Dictionary<int, bool>();

        /// <summary>
        /// Steered from a spot and heading onto a lane (somewhere between two of its points, going its way), round whatever is
        /// shallow: a search over places and headings in steps a ship can make, so that what comes out can be sailed. Null if
        /// there is no such way in the water about there. It starts at a berth, where the ship lies nearer the shore than it sails.
        /// </summary>
        static List<Vector2> Steer(Vector2 a, Vector2 da, List<Vector2> lane, int first, int last, bool berth, out int on)
        {
            on = -1; if (last < first) return null; const int Turns = 24; const float Bend = Mathf.PI * 2 / Turns, Step = Turn * Bend; float a0 = Mathf.Atan2(da.y, da.x);
            var from = new List<(Vector2 p, int h, float g, int prev, int way)>(); var best = new Dictionary<(int, int, int), float>(); var open = new SortedSet<(float f, int i)>(); var goal = lane[Mathf.Min(last, first + 6)]; float room = 260f + (goal - a).magnitude;
            Vector2 Dir(int h) { float t = a0 + h * Bend; return new Vector2(Mathf.Cos(t), Mathf.Sin(t)); }
            float Left(Vector2 p) { float d = 1e9f; for (int i = first; i <= last; i += 2) d = Mathf.Min(d, (lane[i] - p).sqrMagnitude); return Mathf.Sqrt(d); }
            void Add(Vector2 p, int h, float g, int prev, int way) { var k = (Mathf.RoundToInt(p.x / 4f), Mathf.RoundToInt(p.y / 4f), h); if (best.TryGetValue(k, out float was) && was <= g) return; best[k] = g; from.Add((p, h, g, prev, way)); open.Add((g + Left(p), from.Count - 1)); }
            Add(a, 0, 0, -1, 0); int seen = 0;
            while (open.Count > 0 && seen++ < 60000)
            {
                var top = open.Min; open.Remove(top); var (p, h, g, _, _) = from[top.i]; var k0 = (Mathf.RoundToInt(p.x / 4f), Mathf.RoundToInt(p.y / 4f), h); if (best[k0] < g) continue; var d = Dir(h);
                // (from here straight onto the lane, if one turn does it)
                if (seen % 4 == 1 || seen < 40)
                {
                    int near = first; float nd = 1e9f; for (int i = first; i <= last; i++) { float q = (lane[i] - p).sqrMagnitude; if (q < nd) { nd = q; near = i; } }
                    if (nd < 170f * 170f) for (int i = Mathf.Max(first, near - 1); i <= Mathf.Min(last, near + 13); i += 2)
                    {
                        var end = Curve(p, d, lane[i], (lane[Mathf.Min(lane.Count - 1, i + 1)] - lane[Mathf.Max(0, i - 1)]).normalized, out float cost, out float dry, (lane[i] - p).magnitude * 1.7f + 60f); if (cost > 1e8f || dry > 0 || end.Count < 2) continue; bool ok = true; for (int q = 0; q < end.Count && ok; q++) if (!Clear(end[q]) && !(berth && (end[q] - a).sqrMagnitude < 32f * 32f)) ok = false; if (!ok) continue;
                        // (found: back along it)
                        var way = new List<Vector2>(); for (int at = top.i; from[at].prev >= 0; at = from[at].prev) { var e = from[at]; var s = from[e.prev]; for (int q = 2; q >= 1; q--) way.Add(Go(s.p, Dir(s.h), e.way, q / 2f)); } way.Reverse(); way.Insert(0, a); way.AddRange(end.Skip(1)); on = i; return way;
                    }
                }
                foreach (int way in new[] { 0, 1, -1 })
                {
                    var mid = Go(p, d, way, 0.5f); var to = Go(p, d, way, 1f); if ((to - goal).magnitude > room) continue; bool by = berth && (to - a).sqrMagnitude < 32f * 32f; if (by ? !Fits(mid, d) || !Fits(to, Dir(h - way)) : !Clear(mid) || !Clear(to)) continue;
                    float cost = Step * (way == 0 ? 1f : 1.12f); if (!Deep(to + d * 14f, 0.35f) || !Deep(to - Right(d) * 10f, 0.35f) || !Deep(to + Right(d) * 10f, 0.35f)) cost += Step * 0.6f; Add(to, ((h - way) % Turns + Turns) % Turns, g + cost, top.i, way);
                }
            }
            return null;
            // (one step on: straight, or round to the right (1) or the left (-1))
            Vector2 Go(Vector2 p, Vector2 d, int way, float part) { if (way == 0) return p + d * (Step * part); var c = p + Right(d) * (Turn * way); float t = Bend * part; return c + (p - c) * Mathf.Cos(t) + d * (Turn * Mathf.Sin(t)); }
            // (beside its own pier: as wide as it is, and no wider)
            bool Fits(Vector2 p, Vector2 d) { var w = Right(d) * (ShipWide / 2); return Deep(p, 0.25f) && Deep(p + w, 0.25f) && Deep(p - w, 0.25f); }
        }

        /// <summary>The shortest way a ship can turn from one spot and heading to another (arc, straight, arc), over deep water if any is.</summary>
        static List<Vector2> Curve(Vector2 a, Vector2 da, Vector2 b, Vector2 db, out float cost, out float shallow, float limit = 1e9f)
        {
            List<Vector2> best = null; cost = limit; shallow = 0;
            foreach (float r in new[] { Turn, Turn * 0.75f }) foreach (int sa in new[] { 1, -1 }) foreach (int sb in new[] { 1, -1 })
            {
                // (sa, sb: 1 turning right, -1 turning left)
                Vector2 ca = a + Right(da) * r * sa, cb = b + Right(db) * r * sb, c = cb - ca; float d = c.magnitude; if (d < 1e-3f) continue; Vector2 ta, tb;
                if (sa == sb) { var n = Right(c / d) * -sa; ta = ca + n * r; tb = cb + n * r; }
                else { if (d < 2 * r) continue; float cos = 2 * r / d, sin = Mathf.Sqrt(1 - cos * cos); Vector2 x = c / d, y = Right(x) * -sa, n = x * cos + y * sin; ta = ca + n * r; tb = cb - n * r; }
                var l = new List<Vector2>(); Arc(l, ca, a, ta, r, sa); var mid = tb - ta; int k = Mathf.Max(1, Mathf.CeilToInt(mid.magnitude / 3f)); for (int i = 1; i < k; i++) l.Add(ta + mid * i / k); Arc(l, cb, tb, b, r, sb);
                float len = 0, dry = 0; for (int i = 1; i < l.Count; i++) len += (l[i] - l[i - 1]).magnitude; if (r < Turn) len += 20f; if (len >= cost) continue;      // (longer than one that is good already: not looked at further)
                for (int i = 1; i < l.Count && len + dry * 400f < cost; i++) { var w = Right((l[i] - l[i - 1]).normalized) * (ShipWide / 2); if (!Deep(l[i], 0.25f) || !Deep(l[i] + w, 0.25f) || !Deep(l[i] - w, 0.25f)) dry++; }
                float cst = len + dry * 400f; if (cst < cost) { cost = cst; best = l; shallow = dry; }
            }
            if (best == null) cost = 1e9f; return best ?? new List<Vector2> { a, b };
        }
        static void Arc(List<Vector2> l, Vector2 c, Vector2 from, Vector2 to, float r, int turn)
        {
            float a0 = Mathf.Atan2(from.y - c.y, from.x - c.x), a1 = Mathf.Atan2(to.y - c.y, to.x - c.x), sweep = turn > 0 ? Mathf.Repeat(a0 - a1, Mathf.PI * 2) : Mathf.Repeat(a1 - a0, Mathf.PI * 2); if (sweep > Mathf.PI * 2 - 0.01f) sweep = 0; int n = Mathf.Max(1, Mathf.CeilToInt(sweep * r / 2.5f));
            for (int i = 0; i <= n; i++) { float a = a0 + (turn > 0 ? -1 : 1) * sweep * i / n; l.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
        }

        // ------------------------------------------------------------------ getting somewhere by them

        /// <summary>A way over the sea: on at one pier, off at another, and the water between.</summary>
        public sealed class Trip { public Line line; public Pier on, off; public List<Vector2> sea = new List<Vector2>(); public string Words => $"the {line.name} from {on.stop} to {off.stop}"; }
        /// <summary>Between two spots with no way on foot from one to the other (world x, z): the ferry to take, or null. Safe on any thread.</summary>
        public static Trip Over(Vector2 from, Vector2 to) { int a = FarWays.Land(from.x, from.y), b = FarWays.Land(to.x, to.y); return a == 0 || b == 0 || a == b ? null : By(from, to, a, q => FarWays.Land(q.foot.x, q.foot.y) == b); }
        /// <summary>By ferry to a stop somebody asked for by its name, also when one could walk there. Null: none calls there, or none from this shore.</summary>
        public static Trip To(Vector2 from, string stop) { int a = FarWays.Land(from.x, from.y); var at = All.SelectMany(l => l.piers).FirstOrDefault(p => p.stop == stop); return a == 0 || at == null ? null : By(from, at.foot, a, q => q.stop == stop); }
        /// <summary>The pier at this spot (on it, or at its foot), or null.</summary>
        public static Pier PierAt(Vector2 w) { foreach (var l in All) foreach (var p in l.piers) { var d = p.foot - p.head; float t = Mathf.Clamp01(Vector2.Dot(w - p.head, d) / Mathf.Max(1f, d.sqrMagnitude)); if ((p.head + d * t - w).sqrMagnitude < 3.6f * 3.6f) return p; } return null; }
        static Trip By(Vector2 from, Vector2 to, int a, System.Func<Pier, bool> there)
        {
            Trip best = null; float least = 1e9f;
            foreach (var l in All) foreach (var p in l.piers) { if (FarWays.Land(p.foot.x, p.foot.y) != a) continue; foreach (var q in l.piers) { if (q.stop == p.stop || !there(q)) continue; float d = (from - p.foot).magnitude + (to - q.foot).magnitude + (p.berth - q.berth).magnitude * 0.35f; if (d < least) { least = d; best = new Trip { line = l, on = p, off = q }; } } }
            if (best == null) return null;
            // (its stops come round twice, out and back: the shorter of the two ways between them)
            var ps = best.line.pts; var at = new List<float> { 0 }; for (int i = 1; i <= ps.Count; i++) at.Add(at[i - 1] + (ps[i % ps.Count] - ps[i - 1]).magnitude); float all = at[ps.Count], s0 = 0, go = 1e9f; foreach (var (n, s) in best.line.stops) if (n == best.on.stop) foreach (var (m, e) in best.line.stops) if (m == best.off.stop) { float d = Mathf.Repeat(e - s, all); if (d < go) { go = d; s0 = s; } }
            best.sea.Add(best.on.berth); for (int turn = 0; turn < 2; turn++) for (int i = 0; i < ps.Count; i++) { float s = at[i] + turn * all; if (s > s0 + 6 && s < s0 + go - 6 && (ps[i] - best.sea[best.sea.Count - 1]).sqrMagnitude > 64f) best.sea.Add(ps[i]); } best.sea.Add(best.off.berth); return best;
        }

        // ------------------------------------------------------------------ standing there

        public static SeaLines One { get; private set; }
        public static void Begin(Transform under)
        {
            if (One != null || !BigLand.There || All.Count == 0) return; var g = new GameObject("Sea ferries"); g.transform.SetParent(under, false); One = g.AddComponent<SeaLines>();
            foreach (var l in All) { for (int i = 0; i < l.ships; i++) Round.Make(l.route, i, l.ships, g.transform); foreach (var p in l.piers) One.Stand(p); }
            Debug.Log("[Sea] " + string.Join("; ", All.Select(l => $"{l.name}: {string.Join(", ", l.piers.Select(p => p.stop))}, {l.route.length / 1000f:0.0} km there and back in {l.route.Period / 60:0} min, {l.ships} ships")));
        }
        void Stand(Pier p)
        {
            var go = new GameObject("Pier: " + p.stop); go.transform.SetParent(transform, false); float up = Deck - 0.4f; void Put(string id, Vector2 at, float yaw) { var q = new GameObject(id); q.transform.SetParent(go.transform, false); q.transform.SetPositionAndRotation(new Vector3(at.x, up, at.y), Quaternion.Euler(0, yaw, 0)); TownRounds.Dress(q, id, 0.05f, 0.003f, true); }
            // (as the lagoon's landings are put together: the head with the boat side outward, then bays to the shore)
            int bays = Mathf.RoundToInt(((p.foot - p.head).magnitude - HeadDeep / 2) / SpanLong); if (bays < 1) return; Put("city_landing", p.head, p.yaw + 180f); for (int i = 0; i < bays; i++) Put("city_footbridge_span", p.head + p.toShore * (HeadDeep / 2 + SpanLong * (i + 0.5f)), p.yaw + 90f);
            FerryBoard.Make(p, All.First(l => l.piers.Contains(p)), go.transform);
        }
    }
}
