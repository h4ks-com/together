using System.Collections.Generic;
using Together.Build;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// Pets that have been sent home (Pets.Orders.cs). Her answer of 2026-12-24 to what "home" is: once home they "stay in
    /// and around the house as they please until she calls them". Not one spot by the door, not a spot each.
    /// One that walks wanders: it picks a spot of floor in a room of the house or of ground in its garden, goes there by a
    /// real way (through the doors that open, up and down the stairs, never through a wall or a locked door), rests a
    /// while (stands, sits, lies down for a long rest), and goes on to another. A spot it can't get to it gives up on.
    /// The birds keep together out of doors: they gather round a spot of the garden that moves every few minutes, and do
    /// there what they do round me (Pets.Perch.cs): up on the roof's edge, a fence, a lamp, flapping on to another.
    /// One that knows me looks at me when I come near. None of them follows me: that is what Come to me is for.
    /// </summary>
    public partial class Pets
    {
        public class Roam
        {
            public Vector3 spot; public bool going; public float until, pace, tryAt; public int fails; public byte rest = Creature.Idle;
            public Scout walk = new Scout();
            /// <summary>Which room the spot it is going to is in (-1: the garden; -2: a spot near where it is).</summary>
            public int room = -2;
            /// <summary>The rooms (-1: the garden) it found no way to, and until when it does not try them again. (Her own
            /// house has attic dens no dog gets into: until 2026-12-24 each was looked for again and again, a second of
            /// working out every time.)</summary>
            public Dictionary<int, float> no;
            /// <summary>Three in a row it could not get to: until then it keeps near where it is (it is shut in there).</summary>
            public float nearUntil;
            /// <summary>A bird that can't get out to the others: it does as they do round where it is.</summary>
            public Focus own; public float ownUntil;
        }
        /// <summary>For tests: rests are this many times as long (0.1: a tenth).</summary>
        public static float HomeRests = 1f;
        /// <summary>For tests: how many journeys from spot to spot the ones at home have ended, and how many of them got there;
        /// and how many times one set out for a room it had already found no way to (never).</summary>
        public static int HomeWalks, HomeArrived, HomeAgain;

        /// <summary>A place in or round my house for an animal to be: a spot of floor in one of its rooms, or of the
        /// ground of its plot under the open sky (outdoors: only that).</summary>
        static bool HomeSpot(bool outdoors, out Vector3 at) => HomeSpot(outdoors, out at, out _, null);
        /// <summary>The same for one that roams: room says which room the spot is in (-1: the garden), and it is never in
        /// one that this animal found no way to a while ago.</summary>
        static bool HomeSpot(bool outdoors, out Vector3 at, out int room, Roam skip)
        {
            at = default; room = -1; var home = StreetDoc.Home; var rooms = HousePlan.Rooms;
            float x0 = Mathf.Min(home.x0, home.x1) + 1.2f, x1 = Mathf.Max(home.x0, home.x1) - 1.2f, y0 = Mathf.Min(home.y0, home.y1) + 1.2f, y1 = Mathf.Max(home.y0, home.y1) - 1.2f;
            var no = outdoors ? null : skip?.no; bool noGarden = no != null && no.TryGetValue(-1, out float gu) && Time.time < gu;
            for (int tries = 0; tries < 10; tries++)
            {
                if (!outdoors && rooms != null && rooms.Count > 0 && (noGarden || Random.value < 0.45f))
                {
                    int k = Random.Range(0, rooms.Count); var r = rooms[k];
                    if (r.house != null || r.turned || r.kind == "locked" || r.box.size.x < 1.6f || r.box.size.z < 1.6f) continue;
                    if (no != null && no.TryGetValue(k, out float ru) && Time.time < ru) continue;
                    var from = new Vector3(Random.Range(r.box.min.x + 0.6f, r.box.max.x - 0.6f), r.box.min.y + 0.7f, Random.Range(r.box.min.z + 0.6f, r.box.max.z - 0.6f));
                    if (!FloorAt(from, 1.3f, out var fl) || fl.normal.y < 0.7f || Solid(fl.point + Vector3.up * 0.45f, 0.14f)) continue;
                    at = fl.point; room = k; return true;
                }
                if (noGarden) continue;
                var plan = new Vector2(Random.Range(x0, x1), Random.Range(y0, y1)); float gy = Ground.Height(plan);
                if (float.IsNaN(gy)) continue;
                var over = PlanDoc.World(plan.x, plan.y, gy + 2.2f);
                // (not where the house itself stands, built yet or not: its rooms are known before its walls are up. Only
                // the rooms that stand above the ground: a cellar may run out under the lawn, and in her own house the
                // lower basement is one room under the whole plot. Until 2026-12-24 it counted, and her garden had no spot
                // at all: crows sent home hovered indoors for good.)
                bool under = false;
                if (rooms != null) foreach (var r in rooms) if (r.house == null && r.kind != "outdoor" && r.box.max.y > gy + 0.5f && over.x > r.box.min.x - 0.4f && over.x < r.box.max.x + 0.4f && over.z > r.box.min.z - 0.4f && over.z < r.box.max.z + 0.4f) { under = true; break; }
                if (under) continue;
                // (the lawn, a path, a deck: at the height of the ground, with the sky over it; not a table's top, a roof, the pond)
                if (!FloorAt(over, 3.2f, out var g) || g.normal.y < 0.7f || Mathf.Abs(g.point.y - gy) > 0.4f) continue;
                if (Water.Over(g.point + Vector3.up * 0.3f, out _, out _)) continue;
                if (!Sky(g.point + Vector3.up * 0.35f) || Solid(g.point + Vector3.up * 0.45f, 0.14f)) continue;
                at = g.point; return true;
            }
            return false;
        }

        /// <summary>A spot of floor near where it is, on its own level, with nothing between: for one that is shut in
        /// where it is (three spots in a row it found no way to).</summary>
        static bool NearSpot(Vector3 from, out Vector3 at)
        {
            at = default;
            for (int tries = 0; tries < 8; tries++)
            {
                var q = from + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(1.2f, 6f);
                if (!FloorAt(q + Vector3.up * 0.6f, 1.4f, out var fl) || fl.normal.y < 0.7f || Mathf.Abs(fl.point.y - from.y) > 0.5f) continue;
                if (Solid(fl.point + Vector3.up * 0.45f, 0.14f) || Wall(from + Vector3.up * 0.3f, fl.point + Vector3.up * 0.3f)) continue;
                if (!AtHome(fl.point) || Water.Over(fl.point + Vector3.up * 0.3f, out _, out _)) continue;
                at = fl.point; return true;
            }
            return false;
        }

        /// <summary>Put at home now (the game has just been opened, or no way home was found in a long while).</summary>
        bool HomePlace(Pet p, Species sp)
        {
            bool flier = Perches(sp);
            if (!HomeSpot(flier, out var at)) return false;
            p.pos = flier ? at + Vector3.up * 3f : at; p.yaw = Random.Range(0f, 360f); p.put = true; p.roam = null; p.still = 0;
            if (p.bird != null) { p.bird.mode = Following; p.bird.vel = Vector3.zero; p.bird.lost = 0; }
            return true;
        }

        // ------------------------------------------------------------------ the birds' spot in the garden

        readonly Focus _home = new Focus { strict = true, plot = true, reach = 14f, leave = 19f, outBy = 3f, upBy = 2.5f };
        float _homeMoveAt; bool _homeHas;
        /// <summary>For tests: where the birds at home gather just now (null: none are at home).</summary>
        public Vector3? HomeGather => _homeHas ? _home.feet : (Vector3?)null;

        void HomeTick(float dt)
        {
            bool birds = false;
            foreach (var p in Mine)
            {
                if (!p.home || p.scout != null || p.away || p.body == null) continue;
                var sp = Species.Get(p.species); if (sp != null && Perches(sp)) { birds = true; break; }
            }
            if (!birds) { _homeHas = false; return; }
            var f = _home;
            if (!_homeHas || Time.time > _homeMoveAt)
            {
                if (HomeSpot(true, out var at)) { f.feet = at; f.head = at + Vector3.up * 1.6f; _homeHas = true; _homeMoveAt = Time.time + Random.Range(70f, 200f) * Mathf.Max(0.05f, HomeRests); }
                else { _homeMoveAt = Time.time + 3f; if (!_homeHas) return; }
            }
            f.skip = null; f.vel = Vector3.zero; f.speed = 0f; f.aloft = 0f; f.aboard = false;
            Look(f, true, dt);
        }

        // ------------------------------------------------------------------ one of them, every frame

        void HomeStep(FirstPersonController me, Pet p, Species sp, int i, float dt)
        {
            var r = p.roam ?? (p.roam = new Roam { until = Time.time + Random.Range(1.5f, 7f) * Mathf.Max(0.05f, HomeRests) });
            // (it knows me when I come near: a look, no more. It is at home, not at heel)
            var to = me.HeadPoint - p.pos;
            p.body.lookAt = to.sqrMagnitude < 7f * 7f && !r.going ? me.HeadPoint : (Vector3?)null;
            if (Time.time < p.happy && (!Perches(sp) || (p.bird != null && p.bird.mode == Perched))) { p.state = Creature.Happy; return; }
            if (Perches(sp)) { HomeBird(p, sp, r, i, dt); return; }

            if (r.going)
            {
                int went = Go(null, p, sp, r.walk, r.spot, 0.5f, r.pace, dt);
                if (went == 0 && Time.time < r.until) return;
                r.going = false; HomeWalks++; float span = Mathf.Max(0.05f, HomeRests);
                if (went == 1) { r.fails = 0; HomeArrived++; }
                else
                {
                    // (no way there from where it is: not that room again for a good while; and after three in a row it
                    // keeps near where it is, on its own side of whatever shuts it in)
                    r.fails++;
                    if (r.room >= -1) (r.no ?? (r.no = new Dictionary<int, float>()))[r.room] = Time.time + (went == 2 ? 600f : 180f) * span;
                    if (r.fails >= 3) r.nearUntil = Time.time + 300f * span;
                }
                if (Trace)
                {
                    var rooms = HousePlan.Rooms; string where = r.room == -1 ? "the garden" : r.room >= 0 && rooms != null && r.room < rooms.Count ? rooms[r.room].name : "a spot near it";
                    Debug.Log($"[Pets] at home, {p.name} {(went == 1 ? "is at" : "gave up on")} {r.spot} in {where}{(went == 1 ? "" : " (" + (went == 0 ? "too long on the way" : r.walk.why) + (r.fails >= 3 ? "; it keeps near where it is for a while" : "") + ")")}: now at {p.pos}");
                }
                float rest = went == 1 ? Random.Range(sp.dog ? 12f : 22f, sp.dog ? 70f : 140f) : Random.Range(3f, 7f) * Mathf.Min(5, r.fails);
                r.rest = went != 1 || rest < 20f || sp.hog && rest < 60f ? Creature.Idle : rest > 75f || sp.hog ? Creature.Sleep : Creature.Sit;
                r.until = Time.time + rest * Mathf.Max(0.05f, HomeRests); p.still = 0;
                return;
            }
            // ---- resting where it is
            p.still += dt; p.state = p.still < 1.2f ? Creature.Idle : r.rest;
            if (p.state != Creature.Sleep && to.sqrMagnitude < 7f * 7f)
            {
                var flat = new Vector3(to.x, 0, to.z);
                if (flat.sqrMagnitude > 0.04f) p.yaw = Mathf.SmoothDampAngle(p.yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, ref p.spin, 0.3f, 200f, dt);
            }
            if (Time.time < r.until) return;
            Vector3 next; int room = -2;
            if (Time.time < r.nearUntil) { if (!NearSpot(p.pos, out next)) { r.until = Time.time + 4f; return; } }
            else if (!HomeSpot(false, out next, out room, r)) { r.until = Time.time + 4f; return; }
            if (room >= -1 && r.no != null && r.no.TryGetValue(room, out float barred) && Time.time < barred) HomeAgain++;
            r.spot = next; r.room = room; r.going = true; r.walk = new Scout { was = p.pos, wasAt = Time.time }; r.pace = sp.walk * Random.Range(0.95f, 1.5f);
            r.until = Time.time + 150f;      // (the longest it keeps at one journey)
        }

        /// <summary>A bird at home: with the others round the garden's spot; if it can't get out to them (it was indoors
        /// when it was sent, and no door opens for it), it does the same round where it is, and tries again in a while.</summary>
        void HomeBird(Pet p, Species sp, Roam r, int i, float dt)
        {
            var b = p.bird ?? (p.bird = new Bird { faces = (i * 47) % 70 - 35 });
            if (r.own != null)
            {
                if (Time.time > r.ownUntil) { r.own = null; r.walk = new Scout { was = p.pos, wasAt = Time.time }; b.mode = Following; b.lost = 0; }
                else { var o = r.own; o.speed = 0f; o.vel = Vector3.zero; Look(o, true, dt); BirdStep(o, p, sp, i, dt); return; }
            }
            if (!_homeHas) { Hover(p, sp, dt); return; }
            var f = _home; var s = r.walk; var over = f.head + Vector3.up * (3f + f.upBy); float flat = Flat(over - p.pos);
            if (!s.reach && Time.time > s.restUntil && (flat > f.leave + 7f || (b.mode == Following && b.lost > 5f && flat > 6f))) { s.reach = true; Begin(s); b.mode = Following; }
            if (s.reach)
            {
                int went = Go(null, p, sp, s, over, Mathf.Max(9f, f.outBy + 6f), sp.fly * 0.9f, dt);
                if (went == 0) return;
                s.reach = false; b.lost = 0; Begin(s);
                if (went == 2)
                {
                    // (no way out to them: it keeps to where it is for a while)
                    if (Trace) Debug.Log($"[Pets] at home, {p.name} can't get out to the others ({s.why}): it keeps to where it is, at {p.pos}");
                    float floorY = FloorAt(p.pos + Vector3.up * 0.2f, 30f, out var fl) ? fl.point.y : p.pos.y - 1f;
                    r.own = new Focus { strict = true, plot = true, feet = new Vector3(p.pos.x, floorY, p.pos.z), head = p.pos, trail = new List<Vector3>() };
                    r.ownUntil = Time.time + 25f;
                }
                return;
            }
            BirdStep(f, p, sp, i, dt);
        }
    }
}
