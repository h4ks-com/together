using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Town;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// A pet on foot whose way leads over the sea: it goes to the ferry's pier, waits there for the ship that goes the
    /// shorter way round, hops aboard, sits on deck, hops off at the other pier and goes on from there. By the same ships
    /// and the same clock as anybody else, and however long it takes: none of it counts toward the time it has for its way.
    /// </summary>
    public partial class Pets
    {
        /// <summary>One journey by ferry. It stays with the pet whatever becomes of its errand: nobody gets off in the middle of the sea.</summary>
        public sealed class Crossing { public SeaLines.Trip trip; public int step, on, off, seat; public Scout leg; public Round ship; public Vector3 deck, from, last; public float t; }

        // (where they sit: on the open deck before the house and behind it, out of the way of the benches)
        static readonly Vector2[] DeckSpots = { new Vector2(0.95f, 1.3f), new Vector2(-0.95f, 1.3f), new Vector2(0, 2.0f), new Vector2(0.95f, -5.7f), new Vector2(-0.95f, -5.7f), new Vector2(0, -6.4f), new Vector2(1.7f, -3f), new Vector2(-1.7f, -3f) };

        static Crossing CrossBy(SeaLines.Trip trip)
        {
            var r = trip.line.route; float least = 1e9f; var c = new Crossing { trip = trip, on = -1 };
            for (int i = 0; i < r.stops.Count; i++) if (r.stops[i].name == trip.on.stop) for (int k = 0; k < r.stops.Count; k++) if (r.stops[k].name == trip.off.stop) { float d = Mathf.Repeat(r.stops[k].s - r.stops[i].s, r.length); if (d < least) { least = d; c.on = i; c.off = k; } }
            c.seat = Mine.Count(p => p.sea != null) % DeckSpots.Length; return c.on < 0 ? null : c;
        }

        /// <summary>One frame of it. 0: still under way; 1: over, on the other side; 2: no way to the pier.</summary>
        int AtSea(Hunt h, Pet p, Species sp, Scout s, float pace, float dt)
        {
            var x = p.sea; Vector3 Head(SeaLines.Pier q) { var side = new Vector2(-q.toShore.y, q.toShore.x) * ((x.seat % 3 - 1) * 0.8f); return new Vector3(q.head.x + side.x, TownPlan.Street + 0.02f, q.head.y + side.y); }
            Vector3 Foot(SeaLines.Pier q) { var f = q.foot + q.toShore * 1.6f; float y = Ground.Field != null ? Ground.Field.At(f.x, f.y) : TownPlan.Street; return new Vector3(f.x, y, f.y); }
            // (the pier itself, straight along its deck: there is nothing on it but whoever walks there)
            bool Deck(Vector3 to, bool ashore) { var d = to - p.pos; float fd = Flat(d); if (fd < 0.12f) return true; d.y = 0; p.pos += d / fd * Mathf.Min(pace * dt, fd); float deck = TownPlan.Street + 0.02f; if (ashore && fd < 3f) deck = Mathf.Lerp(to.y, deck, fd / 3f); p.pos.y = Mathf.MoveTowards(p.pos.y, deck, 3f * dt); p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 540f * dt); p.state = pace > sp.walk * 1.7f ? Creature.Run : Creature.Walk; return false; }
            // (its own time stands still meanwhile, and it is not stuck)
            if (x.step > 0) { if (s.limit > 0) s.limit += dt; if (h != null) h.began += dt; } s.was = p.pos; s.wasAt = Time.time; s.stuck = 0;
            switch (x.step)
            {
                case 0:
                {
                    int r = GoOn(h, p, sp, x.leg ??= new Scout { homeAt = Time.time }, Foot(x.trip.on), 1.4f, pace, dt, false); if (r == 0) return 0; if (r == 2) { s.why = "no way to the ferry" + (x.leg.why.Length > 0 ? ": " + x.leg.why : ""); s.shut = x.leg.shut; p.sea = null; return 2; }
                    x.step = 1; x.leg = null; if (Trace) Debug.Log($"[Pets] {p.name} waits for {x.trip.Words}"); return 0;
                }
                case 1:
                {
                    if (!Deck(Head(x.trip.on), false)) return 0;
                    p.state = Creature.Sit; x.ship = Round.All.FirstOrDefault(r => r != null && r.route == x.trip.line.route && r.AtStop == x.on && r.Velocity.magnitude < 0.5f); if (x.ship == null) return 0;
                    var d = DeckSpots[x.seat]; x.deck = x.ship.Walkable(new Vector3(d.x, 0, d.y), false); x.from = p.pos; x.t = 0; x.step = 2; return 0;
                }
                case 2: case 4:
                {
                    // (a hop over the gap, onto the deck or off it)
                    if (x.ship == null) { p.pos = Head(x.step == 2 ? x.trip.on : x.trip.off); x.step = x.step == 2 ? 1 : 5; return 0; }
                    var to = x.step == 2 ? x.ship.transform.TransformPoint(x.deck) : Head(x.trip.off); x.t += dt / Mathf.Clamp((to - x.from).magnitude / 4.5f, 0.45f, 2f); p.pos = Vector3.Lerp(x.from, to, x.t) + Vector3.up * (Mathf.Sin(Mathf.Clamp01(x.t) * Mathf.PI) * 0.55f); var way = to - x.from; if (Flat(way) > 0.1f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 540f * dt); p.state = Creature.Run;
                    if (x.t < 1f) return 0; p.pos = x.last = to; x.step++; if (x.step == 3 && Trace) Debug.Log($"[Pets] {p.name} is aboard {x.trip.Words}"); return 0;
                }
                case 3:
                {
                    if (x.ship == null) { x.step = 5; p.pos = Head(x.trip.off); return 0; }
                    p.pos = x.last = x.ship.transform.TransformPoint(x.deck); p.yaw = x.ship.transform.eulerAngles.y + x.seat * 47f; p.state = Creature.Sit; if (x.ship.AtStop == x.off && x.ship.Velocity.magnitude < 0.5f) { x.from = p.pos; x.t = 0; x.step = 4; } return 0;
                }
                case 5: if (Deck(Foot(x.trip.off), true)) x.step = 6; return 0;
                default:
                    if (Trace) Debug.Log($"[Pets] {p.name} is off at {x.trip.off.stop}"); p.sea = null; s.begun = false; s.stages.Clear(); s.stage = 0; s.path = null; s.job = null; s.direct = s.finding = s.wallAhead = false; s.fails = 0; s.planAt = 0; return 1;
            }
        }
        /// <summary>Where it is on its way over the sea, for the phone; null when it isn't.</summary>
        static string SeaSaid(Pet p) => p.sea == null || p.sea.step == 0 ? null : p.sea.step == 1 ? $"Waiting for the ferry at {p.sea.trip.on.stop}" : $"On the ferry to {p.sea.trip.off.stop}";
    }
}
