using System;
using System.Collections.Generic;
using System.Linq;
using Together.Town;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// A pet whose way leads under the ground: down a station's stairs to whoever is there, up out of one again, and, for one
    /// on foot with a long way to go, by train: it waits on the right side of the platform, walks in by a door, sits on
    /// the car's floor, changes where it must and walks up into the street. By the same trains and the same clock as anybody;
    /// what it takes does not count toward the time it has for its way. (A bird uses the stairs, and flies the rest.)
    /// </summary>
    public partial class Pets
    {
        /// <summary>One journey: over the land to a station, along its stairs and platform, and in trains, one after the other.</summary>
        public sealed class Below { public readonly List<Part> parts = new List<Part>(); public int at; public Vector3 goal, last; public bool begun, under, anew; public float looked; public string words = ""; }
        public sealed class Part { public Vector3? land; public Deep.Station inside; public Vector3 to; public List<Vector3> way; public Deep.Ride ride; public Scout leg; public int i, step; public Round train; public Vector3 seat; }

        static Deep.Station StationOf(Vector3 p) => Deep.StationAt(p + Vector3.up * 0.5f);
        static int Rank(Pet p) => Mathf.Max(0, Mine.IndexOf(p));

        /// <summary>The journey for it, or null when nothing of its way is under the ground. trip: the trains to take, if any.</summary>
        static Below Journey(Pet p, Vector3 goal, Deep.Trip trip)
        {
            var a = StationOf(p.pos); var b = StationOf(goal); var end = goal;
            // (whoever it is after is in a train on its way: to the platform nearest to them, and there it waits)
            if (b == null && Deep.TunnelAt(goal + Vector3.up * 0.7f, out _, out _)) { b = Deep.Stations.OrderBy(s => (s.at - goal).sqrMagnitude).First(); end = b.W(15f - Rank(p) % 4, -2.5f, Deep.Platform + 0.02f); if (a == b && (p.pos - end).sqrMagnitude < 9f) return null; }
            if (a == null && b == null && trip == null) return null; var x = new Below { goal = goal, last = p.pos, under = b != null }; void Land(Vector3 q) => x.parts.Add(new Part { land = q }); void Way(Deep.Station s, Vector3 q) => x.parts.Add(new Part { inside = s, to = q });
            if (trip == null) { if (a != b) { if (a != null) Way(a, a.Front); if (b != null) { Land(b.Front); Way(b, end); } } else Way(a, end); return x; }
            x.words = trip.Words; if (a == null) Land(trip.On.Front); else if (a != trip.On) { Way(a, a.Front); Land(trip.On.Front); }
            foreach (var r in trip.rides) { Way(r.on, r.Wait(Rank(p))); x.parts.Add(new Part { ride = r }); } if (b == trip.Off) Way(b, end); else { Way(trip.Off, trip.Off.Front); if (b != null) { Land(b.Front); Way(b, end); } } return x;
        }

        /// <summary>Along spots on the floor of a station, up and down its stairs. True: at the end.</summary>
        static bool Stroll(Pet p, Species sp, List<Vector3> way, ref int i, float pace, float dt)
        {
            bool flies = Perches(sp); float lift = flies && i < way.Count - 1 ? 1.5f : 0f; if (i >= way.Count) return true; var to = way[i] + Vector3.up * lift; var d = to - p.pos; float fd = Flat(d); if (fd < 0.18f && (!flies || Mathf.Abs(d.y) < 0.5f)) { i++; if (!flies) p.pos.y = way[i - 1].y; return i >= way.Count; }
            float step = Mathf.Min(pace * dt, flies ? d.magnitude : fd); if (flies) p.pos += d.normalized * step; else { float k = step / fd; p.pos += new Vector3(d.x * k, d.y * k, d.z * k); if (FloorAt(p.pos + Vector3.up * 0.9f, 1.9f, out var f)) p.pos.y = f.point.y; }
            if (fd > 0.05f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 540f * dt); p.state = flies ? Creature.Fly : pace > sp.walk * 1.7f ? Creature.Run : Creature.Walk; p.still = 0; return false;
        }

        /// <summary>One frame of it. 0: still under way; 1: over; 2: no way.</summary>
        int GoBelow(Hunt h, Pet p, Species sp, Scout s, Vector3 goal, float pace, float dt)
        {
            var x = p.below; if (x.at >= x.parts.Count) { Done(); return 1; } var q = x.parts[x.at]; bool last = x.at == x.parts.Count - 1; pace = Mathf.Min(pace, 6.5f);
            void Done() { p.below = null; s.begun = false; s.stages.Clear(); s.stage = 0; s.path = null; s.job = null; s.direct = s.finding = s.wallAhead = false; s.fails = 0; s.planAt = 0; }
            // (its own time stands still meanwhile, and it is not stuck)
            if (q.land == null) { if (s.limit > 0) s.limit += dt; if (h != null) h.began += dt; } s.was = p.pos; s.wasAt = Time.time; s.stuck = 0;
            // (whoever it goes to has gone on: the rest of the way anew, but nobody gets out of a train between stations)
            bool Elsewhere() => (goal - x.goal).sqrMagnitude > 300f * 300f && Deep.Nearest(goal, out _) != Deep.Nearest(x.goal, out _); if (q.ride != null && q.step == 0 && Time.time > x.looked) { x.looked = Time.time + 0.7f; if (Elsewhere()) { Done(); return 1; } }
            if (q.ride == null && Time.time > x.looked) { x.looked = Time.time + 0.7f; var now = StationOf(goal); bool under = now != null || Deep.TunnelAt(goal + Vector3.up * 0.7f, out _, out _); if (under != x.under || under && (goal - x.goal).sqrMagnitude > (last ? 2f : 900f) || !under && Elsewhere()) { Done(); return 1; } }
            if (q.land != null) { int r = GoOn(h, p, sp, q.leg ??= new Scout { homeAt = Time.time, inner = true }, q.land.Value, 1.5f, pace, dt, false); if (r == 0) return 0; if (r == 2) { s.why = "no way to the station" + (q.leg.why.Length > 0 ? ": " + q.leg.why : ""); s.shut = q.leg.shut; p.below = null; return 2; } Next(); return 0; }
            if (q.inside != null) { if (q.way == null) { q.way = Deep.Inside(q.inside, p.pos, q.to); q.i = 0; } if (Stroll(p, sp, q.way, ref q.i, pace, dt)) Next(); x.last = p.pos; return 0; }
            void Next() { x.at++; if (x.at < x.parts.Count && x.parts[x.at].ride != null && Trace) Debug.Log($"[Pets] {p.name} waits for {x.words}"); }
            // ---- the train
            var way = DeepRoad.One?.routes.FirstOrDefault(o => o.id == "deep-" + q.ride.line.id); int n = Rank(p);
            switch (q.step)
            {
                case 0:
                    p.state = Perches(sp) ? Creature.Idle : Creature.Sit; { var to = way != null ? way.At(way.stops[q.ride.onStop].s) - p.pos : Vector3.forward; p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 200f * dt); }
                    q.train = Round.All.FirstOrDefault(o => o != null && o.route == way && o.AtStop == q.ride.onStop && o.Doors > 0.8f && o.LeavesIn > 4f); if (q.train == null) return 0;
                    { var d = q.train.ToLocal(q.train.DoorOut(q.train.ToLocal(p.pos))); q.seat = new Vector3((n % 2 == 0 ? 0.32f : -0.32f), d.y, d.z + (d.z > 0 ? -1 : 1) * (1.25f + 0.6f * (n / 2 % 3))); q.i = 0; q.step = 1; } return 0;
                case 1: case 3:
                {
                    // (in at the door and to its place, or out again)
                    if (q.train == null) { q.step = 0; return 0; } var d = q.train.ToLocal(q.train.DoorOut(q.seat)); var on = q.train.ToLocal(p.pos); Vector3[] w = q.step == 1 ? new[] { new Vector3(-2.3f, d.y, d.z), new Vector3(0, d.y, d.z), q.seat } : new[] { new Vector3(0, d.y, d.z), new Vector3(-2.4f, d.y, d.z) };
                    if (q.step == 1 && q.train.Doors < 0.4f && on.x < -1.1f) { q.step = 0; return 0; }
                    var e = w[q.i] - on; e.y = 0; float f = e.magnitude; if (f < 0.08f) { if (++q.i < w.Length) return 0; q.i = 0; if (q.step == 1) { q.step = 2; if (Trace) Debug.Log($"[Pets] {p.name} is in the train at {q.ride.on.name}"); } else { if (Trace) Debug.Log($"[Pets] {p.name} is out of the train at {(x.anew ? "a stop on the way: its goal has moved" : q.ride.off.name)}"); if (x.anew) { Done(); return 1; } Next(); } return 0; }
                    on += e / f * Mathf.Min(f, Mathf.Min(pace, 3.2f) * dt); on.y = Mathf.MoveTowards(on.y, d.y, dt); p.pos = q.train.ToWorld(on); var g = q.train.ToWorld(on + e) - p.pos; p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(g.x, g.z) * Mathf.Rad2Deg, 540f * dt); p.state = Creature.Walk; return 0;
                }
                default:
                    if (q.train == null) { Done(); return 1; } p.pos = x.last = q.train.ToWorld(q.seat); p.yaw = q.train.TurnAt(q.seat) + 40f + n * 47f; p.state = Perches(sp) ? Creature.Idle : Creature.Sit; if (q.train.AtStop == q.ride.offStop && q.train.Doors > 0.8f) { q.step = 3; q.i = 0; } else if (q.train.AtStop >= 0 && q.train.AtStop != q.ride.onStop && q.train.Doors > 0.8f && q.train.LeavesIn > 4f && Elsewhere()) { x.anew = true; q.step = 3; q.i = 0; } return 0;
            }
        }

        /// <summary>Is its way (or a part of it) under the ground from here? Then it is on its journey.</summary>
        static bool Descend(Pet p, Vector3 goal)
        {
            if (!Deep.There) return false; if (p.below != null) return true; if (StationOf(p.pos) == null && StationOf(goal) == null && !Deep.TunnelAt(goal + Vector3.up * 0.7f, out _, out _)) return false;
            p.below = Journey(p, goal, null); if (p.below != null && Trace) Debug.Log($"[Pets] {p.name}: a way under the ground, {p.below.parts.Count} parts"); return p.below != null;
        }
        /// <summary>A long way over land on foot: is it quicker by train?</summary>
        static bool ByTrain(Pet p, Scout s, Vector3 goal, List<Vector2> way, float pace)
        {
            if (s.inner || p.below != null || way == null || !Deep.There) return false; float l = 0; for (int i = 1; i < way.Count; i++) l += (way[i] - way[i - 1]).magnitude; var t = Deep.Quicker(p.pos, goal, l, Mathf.Clamp(pace, 2f, 8f), out _); if (t == null) return false; p.below = Journey(p, goal, t); if (Trace) Debug.Log($"[Pets] {p.name}: {l:0} m on foot, so by {t.Words}"); return true;
        }
        /// <summary>Where it is on its way under the ground, for the phone; null when it isn't.</summary>
        static string BelowSaid(Pet p)
        {
            var x = p.below; if (x == null || x.at >= x.parts.Count) return null; var q = x.parts[x.at]; if (q.ride != null) return q.step == 0 ? $"Waiting for the train at {q.ride.on.name}" : $"In the train to {q.ride.off.name}"; return q.inside != null ? $"In {q.inside.name} station" : x.words.Length > 0 ? "On the way to the train" : null;
        }
    }
}
