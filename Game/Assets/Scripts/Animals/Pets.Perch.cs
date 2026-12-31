using System.Collections.Generic;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// A pet bird that perches (a crow, a raven, a pigeon...; not a duck or a heron) is never on the floor. The wish,
    /// 2026-12-24: "I don't want the birds to be resting at my feet when I land, I want them to be flapping around like
    /// actual crows would be, landing on high things around me, never the floor."
    /// While I go somewhere they fly loosely round and above me, each on a way of its own. When I stop, each picks a high
    /// thing in sight of me for itself (a roof's edge, a fence, a lamp post, a hedge, a railing; indoors the top of a
    /// wardrobe, a shelf, the fridge, a chair's back, a banister), flies to it and sits there, and after a while flaps to
    /// another or takes a turn round me first. With nothing high about they keep flying round. When I go on, they
    /// leave their perches and come. Asked to wait, one waits on the nearest high thing.
    /// The one they gather round is a <see cref="Focus"/>: me, or somebody they were sent to find and are watching
    /// (Pets.Find.cs), and then they do all of this round that person.
    /// </summary>
    public partial class Pets
    {
        public class Bird
        {
            public int mode; public Vector3 perch, vel, via; public float until, lost, viaAt, checkAt, unseen, faces, tried, with, along = -1; public bool hasVia;
            /// <summary>What it is doing about the ship I am on (Pets.Ship.cs), and when I last left one.</summary>
            public AtShip ship; public float offShip = -99f;
        }
        public const int Following = 0, ToPerch = 1, Perched = 2;
        public struct Spot { public Vector3 at; public float found; }

        /// <summary>Whoever some birds gather round, and what is true of them this frame.</summary>
        public class Focus
        {
            /// <summary>Their own body (rays don't count it); may be null.</summary>
            public Transform skip;
            public Vector3 feet, head, vel, step, sway; public float speed, stopped, ceil = float.PositiveInfinity, floorY, aloft; public bool inside, aboard;
            /// <summary>Somebody being watched, not me: the birds never go through a wall to get to them, and are never
            /// put beside them from far off.</summary>
            public bool strict;
            /// <summary>How the birds keep to whoever this is: how far off a high place may be for them (reach) and how
            /// near it may not be (least); how far from their person a bird leaves its perch (leave); how much further
            /// out and higher they fly round them than round me (outBy, upBy); how far over their person's head a perch
            /// must be (high). As given here: round me, as it always was. Set by whoever the focus belongs to: a search
            /// (Pets.Find.cs: her two ways, Follow and Stalk) or home (Pets.Home.cs).</summary>
            public float reach = 9f, least, leave = 11f, outBy, upBy, high;
            /// <summary>Only high places on my own plot (the birds at home: the roof, the fence, the shed; not next door's).</summary>
            public bool plot;
            /// <summary>Their person is off the ground for a reason that is no flying (bouncing on a pogo stick, swimming).</summary>
            public bool bobbing;
            /// <summary>Their person is flying: in the air, well over whatever is under them. Then a high place far
            /// under their feet is no place to sit (FlownOver): the birds stay up in the air with them.</summary>
            public bool flying;
            /// <summary>With their person flying, is this high place too far under their feet to sit on? (A little
            /// further for one already sat on than for one to choose: no going off and on at the edge.)</summary>
            public bool FlownOver(Vector3 at, bool sitting) => flying && feet.y - at.y > (sitting ? 3.5f : 2.5f);
            public List<Vector3> trail = new List<Vector3>(); public readonly List<Spot> spots = new List<Spot>();
        }
        readonly Focus _near = new Focus();
        Vector3 _myVel;
        /// <summary>For tests: how many high places it knows round me just now, and how many of my birds sit on one.</summary>
        public int PerchesKnown => _near.spots.Count;
        public int Sitting { get { int n = 0; foreach (var p in Mine) if (p.bird != null && p.bird.mode == Perched) n++; return n; } }
        /// <summary>For tests: how long I have stood still.</summary>
        public float Stopped => _near.stopped;
        /// <summary>For tests: the head my birds gather round.</summary>
        public Vector3 GatherAt => _near.head;

        /// <summary>How much of my own way what flies with me is taken along (0 to 1). On foot nothing is: it flies after me.
        /// The faster I go, the more it goes with me as one flock does, and what is left to it is its own place in it.</summary>
        static float With(float speed) => Mathf.SmoothStep(0f, 1f, (speed - 5f) / 7f);

        static bool Perches(Species sp) => sp.FliesItself && !sp.swims && !sp.wader;

        /// <summary>What is true of me this frame that every bird of mine with me goes by.</summary>
        void BirdsLook(FirstPersonController me, float dt)
        {
            // (my own head: the camera may be anywhere round me, and the birds gather round ME)
            var f = _near; f.skip = me.transform; f.feet = me.transform.position; f.head = me.HeadPoint;
            f.sway = _myVel - f.vel; f.step = _myStep; f.vel = _myVel; f.speed = _mySpeed; f.aloft = _aloft; f.aboard = me.Aboard != null; f.trail = _trail;
            f.bobbing = me.OnPogo || me.Swimming;
            bool any = false; foreach (var p in Mine) { var sp = Species.Get(p.species); if (sp != null && Perches(sp) && !p.stay && !p.home && p.scout == null) { any = true; break; } }
            Look(f, any && _ship == null, dt);      // (on a ship they go by her own places: Pets.Ship.cs)
        }

        /// <summary>How long they have stood, what is over their head, and the high places round them: forgotten as they
        /// leave them, looked for while they stand.</summary>
        void Look(Focus f, bool any, float dt)
        {
            f.stopped = f.speed < 0.45f ? f.stopped + dt : 0f;
            f.ceil = float.PositiveInfinity;
            int n = Physics.RaycastNonAlloc(f.head, Vector3.up, _hits, 4.6f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (f.skip == null || !_hits[i].collider.transform.IsChildOf(f.skip)) f.ceil = Mathf.Min(f.ceil, _hits[i].point.y);
            f.inside = !f.aboard && !float.IsPositiveInfinity(f.ceil);
            f.floorY = f.aloft <= 0f ? f.feet.y : FloorBelow(f.feet + Vector3.up * 0.3f, 60f, f.skip, out var under) ? under.point.y : f.feet.y - 60f;
            f.flying = f.aloft > 0.35f && !f.bobbing && f.feet.y - f.floorY > 2.5f;
            for (int i = f.spots.Count - 1; i >= 0; i--)
            {
                var d = f.spots[i].at - f.feet; d.y = 0;
                if (d.sqrMagnitude > (f.leave + 0.5f) * (f.leave + 0.5f) || Time.time - f.spots[i].found > 50f || !any) f.spots.RemoveAt(i);
            }
            if (!any || f.stopped < 0.25f || f.spots.Count >= 28) return;
            for (int k = 0; k < 4; k++)
                if (HighPlace(f.feet, f.floorY, f.head, f.inside, f.ceil, 0.3f, f.skip, f.reach, out var at))
                {
                    // (hanging back: not near them, and well over their head)
                    if (f.least > 0f || f.high > 0f) { var off = at - f.feet; off.y = 0; if (off.sqrMagnitude < f.least * f.least || at.y < f.head.y + f.high) continue; }
                    if (f.plot && !AtHome(at)) continue;
                    if (f.FlownOver(at, false)) continue;
                    bool known = false; foreach (var s in f.spots) if ((s.at - at).sqrMagnitude < 0.4f * 0.4f) { known = true; break; }
                    if (!known) f.spots.Add(new Spot { at = at, found = Time.time });
                }
        }

        /// <summary>Whether anything stands between two points (the one given, and what is only a trigger, do not count).</summary>
        static bool Blocked(Vector3 a, Vector3 b, Transform skip, out float free)
        {
            var d = b - a; float far = d.magnitude; free = far; if (far < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(a, d / far, _hits, far, ~0, QueryTriggerInteraction.Ignore); bool any = false;
            for (int i = 0; i < n; i++)
            {
                if (skip != null && _hits[i].collider.transform.IsChildOf(skip)) continue;
                any = true; free = Mathf.Min(free, _hits[i].distance);
            }
            return any;
        }

        /// <summary>Somewhere high a bird could sit, near a point: the top of something that is not a floor people walk on,
        /// not the ground, not a person, a door or a loose thing, with room over it, and in sight of <paramref name="eye"/>.</summary>
        static bool HighPlace(Vector3 around, float floorY, Vector3 eye, bool inside, float ceil, float room, Transform skip, float reach, out Vector3 at)
        {
            at = default;
            // (a village's wires: nothing one can bump into, and just what a crow is looking for)
            if (!inside && Random.value < 0.45f && Together.World.TownLays.OnWire(around, reach, out var wire)) { if (wire.y < floorY + 2.5f || Blocked(eye, wire + Vector3.up * 0.2f, skip, out _)) return false; at = wire; return true; }
            float ang = Random.value * Mathf.PI * 2f, far = Mathf.Lerp(1.1f, reach, Mathf.Sqrt(Random.value));
            float top = inside ? ceil - 0.05f : Mathf.Max(floorY, around.y) + 11f, least = floorY + 1f;
            if (top <= least) return false;
            var from = new Vector3(around.x + Mathf.Cos(ang) * far, top, around.z + Mathf.Sin(ang) * far);
            if (!FloorBelow(from, top - least, skip, out var hit) || hit.normal.y < 0.5f) return false;
            var c = hit.collider;
            if (Together.World.Ground.Is(c) || (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)) return false;
            if (c.GetComponentInParent<Together.World.Door>() != null || c.GetComponentInParent<CharacterController>() != null || c.GetComponentInParent<FirstPersonController>() != null
                || c.GetComponentInParent<Animator>() != null || c.GetComponentInParent<Ride>() != null || c.GetComponentInParent<Npc>() != null) return false;
            var p = hit.point;
            // room for it to sit, and something under more than one toe
            if (Physics.Raycast(p + Vector3.up * 0.02f, Vector3.up, room, ~0, QueryTriggerInteraction.Ignore)) return false;
            int under = 0, level = 0;
            for (int k = 0; k < 4; k++)
            {
                var side = k == 0 ? Vector3.right : k == 1 ? Vector3.left : k == 2 ? Vector3.forward : Vector3.back;
                if (Physics.Raycast(p + side * 0.05f + Vector3.up * 0.1f, Vector3.down, out var near, 0.16f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(near.point.y - p.y) < 0.05f) under++;
                if (Physics.Raycast(p + side * 0.45f + Vector3.up * 0.4f, Vector3.down, out var wide, 0.8f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(wide.point.y - p.y) < 0.36f) level++;
            }
            if (under < 2) return false;
            // a floor (broad, about level, room to stand up on it) is not a perch: only a roof, well over my head, under the open sky
            if (level >= 3 && !Physics.Raycast(p + Vector3.up * 0.05f, Vector3.up, 1.75f, ~0, QueryTriggerInteraction.Ignore))
            {
                bool sky = !Physics.Raycast(p + Vector3.up * 0.05f, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore);
                if (!sky || p.y < floorY + 2.3f) return false;
            }
            if (Blocked(eye, p + Vector3.up * 0.2f, skip, out _)) return false;
            at = p; return true;
        }

        /// <summary>That high place is still there (what it was the top of has not gone or moved).</summary>
        static bool StillThere(Vector3 perch) => Together.World.TownLays.WireWay(perch) >= 0 || FloorBelow(perch + Vector3.up * 0.25f, 0.4f, null, out var hit) && Mathf.Abs(hit.point.y - perch.y) < 0.06f;

        bool Taken(Pet mine, Vector3 at, float apart)
        {
            foreach (var p in Mine) if (p != mine && p.bird != null && p.bird.mode != Following && (p.bird.perch - at).sqrMagnitude < apart * apart) return true;
            return false;
        }

        /// <summary>A place for this one from those known round its person: free, and one it can fly straight to.</summary>
        bool Choose(Focus f, Pet p, Species sp, out Vector3 at)
        {
            at = default; float apart = Mathf.Max(0.36f, sp.body * 1.5f); int from = f.spots.Count > 0 ? Random.Range(0, f.spots.Count) : 0; bool found = false; float best = float.MinValue;
            for (int k = 0, seen = 0; k < f.spots.Count && seen < 4; k++)
            {
                var s = f.spots[(from + k) % f.spots.Count].at;
                if (p.bird.mode != Following && (s - p.bird.perch).sqrMagnitude < 0.8f * 0.8f) continue;      // (not the one it is leaving, nor one right beside it)
                if (f.FlownOver(s, false) || Taken(p, s, apart) || !StillThere(s) || Blocked(p.pos + Vector3.up * 0.1f, s + Vector3.up * 0.3f, f.skip, out _)) continue;
                seen++; float like = s.y + Random.value * 1.5f;      // (higher is better, but not always the very highest)
                if (like > best) { best = like; at = s; found = true; }
            }
            return found;
        }

        void Wing(Pet p, Bird b, Vector3 target, float top, float dt, bool landing, Vector3 carried, Focus of = null)
        {
            // (with somebody flying: carried along by just as far as they went this frame, however long the frame was; its
            // own speed is then what it does against them. Neither coming into that nor leaving it changes how fast it goes)
            float with = of == null ? 0f : of.strict || landing ? 0f : With(of.speed), had = b.with; var along = of != null ? of.vel : Vector3.zero;
            b.with = Mathf.MoveTowards(b.with, with, 2.5f * dt); b.vel -= along * (b.with - had);
            if (b.with > 0f) { p.pos += of != null ? of.step * b.with : Vector3.zero; b.vel -= Vector3.ClampMagnitude(of != null ? of.sway : Vector3.zero, 3f) * (0.3f * b.with); }      // (as they turn or speed up it swings out a little)
            var d = target - p.pos; float dist = d.magnitude;
            var want = dist > 1e-3f ? d / dist * Mathf.Min(top, landing ? dist * 3.2f + 0.3f : dist * 2.2f + 0.5f) : Vector3.zero;
            if (!landing) want += carried * (0.9f * (1f - b.with));
            b.vel = Vector3.MoveTowards(b.vel, want, (landing ? 16f : 8f + top) * dt);
            p.pos += b.vel * dt;
            var flat = new Vector3(b.vel.x + along.x * b.with, 0, b.vel.z + along.z * b.with);
            if (flat.sqrMagnitude > 0.25f * 0.25f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 400f * dt);
            p.state = Creature.Fly; p.still = 0;
        }

        void BirdStep(Focus f, Pet p, Species sp, int i, float dt)
        {
            var b = p.bird ?? (p.bird = new Bird { faces = (i * 47) % 70 - 35 });
            var feet = f.feet; var head = f.head;
            bool stay = p.stay, settled = stay || f.stopped > 0.6f + 0.33f * i;
            var around = stay ? p.stayAt + Vector3.up * 1.2f : head;
            float top = Mathf.Max(sp.fly, f.speed * 1.3f + 2f);
            if (i == 0 && f == _near) How = b.mode == Perched ? "perch" : "fly";

            // ---- sitting on its high place
            if (b.mode == Perched)
            {
                p.pos = b.perch; p.state = Creature.Idle; p.still += dt; b.vel = Vector3.zero; b.with = 0f;
                var to = feet - p.pos; to.y = 0; float away = to.magnitude;
                // (on a wire it sits across it, looking to their side of it)
                if (b.along >= 0) { float over = Mathf.DeltaAngle(b.along, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) > 0 ? 90f : -90f; p.yaw = Mathf.MoveTowardsAngle(p.yaw, b.along + over + b.faces * 0.3f, 90f * dt); }
                else if (away > 0.3f && away < f.leave + 3f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + b.faces, 90f * dt);
                if (away > f.leave + 1f) p.body.lookAt = null;
                bool leave = false;
                if (Time.time > b.checkAt)
                {
                    b.checkAt = Time.time + 0.5f + 0.07f * i;
                    if (!StillThere(b.perch)) leave = true;
                    b.unseen = !stay && Blocked(head, b.perch + Vector3.up * 0.2f, f.skip, out _) ? b.unseen + 0.55f : 0f;
                }
                if (!stay && (away > f.leave || (away > f.leave * 0.6f && f.speed > 1.2f) || Mathf.Abs(b.perch.y - feet.y) > 14f + f.upBy * 2f || b.unseen > 3f || f.FlownOver(b.perch, true))) leave = true;
                if (leave) { b.mode = Following; b.until = 0; b.vel = Vector3.up * 1.2f; return; }
                if (!stay && Time.time > b.until)
                {
                    // on to another, or a turn round them first
                    if (Random.value < 0.6f && Choose(f, p, sp, out var next)) { b.mode = ToPerch; b.perch = next; b.lost = 0; b.vel = Vector3.up * 1.2f; }
                    else { b.mode = Following; b.until = Time.time + Random.Range(3f, 7f); b.vel = Vector3.up * 1.2f; }
                }
                return;
            }

            // ---- on its way to one
            if (b.mode == ToPerch)
            {
                var to = b.perch - p.pos; float flat = new Vector2(to.x, to.z).magnitude;
                // (it comes in over the place and drops onto it, not up at it from below)
                var aim = b.perch + Vector3.up * (flat > 0.35f ? Mathf.Min(0.5f, 0.15f + flat * 0.25f) : 0.01f);
                b.lost = Blocked(p.pos, aim, f.skip, out float free) && free < (aim - p.pos).magnitude - 0.12f ? b.lost + dt : 0f;
                Wing(p, b, aim, Mathf.Min(top, sp.fly * 0.8f), dt, true, f.vel, f);
                var d = feet - b.perch; d.y = 0;
                if (b.lost > 1.2f || (!stay && (d.sqrMagnitude > (f.leave + 1f) * (f.leave + 1f) || f.FlownOver(b.perch, true))) || Taken(p, b.perch, 0.2f)) { b.mode = Following; b.until = Time.time + 1f; b.lost = 0; return; }
                if ((b.perch - p.pos).sqrMagnitude < 0.07f * 0.07f)
                {
                    b.mode = Perched; p.pos = b.perch; b.vel = Vector3.zero; b.until = Time.time + Random.Range(7f, 22f); b.checkAt = Time.time + 0.5f; b.unseen = 0;
                    b.faces = Random.Range(-40f, 40f); b.along = Together.World.TownLays.WireWay(b.perch);
                }
                return;
            }

            // ---- flying round them (or round where it was asked to wait)
            float lost = Time.time - b.offShip < 20f ? 140f : 35f;      // (I have just left a ship they were going round: they come after me from there)
            if (!stay && !f.strict && (p.pos - head).sqrMagnitude > lost * lost)
            {
                // (left behind, it is simply there. With me flying, from a little way behind and above: it comes up to me)
                float w = With(f.speed); var back = f.speed > 0.5f ? -f.vel / Mathf.Max(f.vel.magnitude, 0.1f) : Vector3.zero;
                p.pos = head + Quaternion.Euler(0, i * 51f, 0) * Vector3.forward * (1.5f + 2f * w) + Vector3.up * (0.8f + 1.2f * w) + back * (14f * w); b.with = w; b.vel = Vector3.zero;
            }
            float tt = Time.time * (0.55f + 0.07f * (i % 4)) * (i % 2 == 0 ? 1f : -1f) + i * 2.1f;
            bool inside = f.inside && !stay;
            // (round somebody being watched, or the garden's spot at home, they keep further off and higher than round
            // me: by as much as that focus says)
            float r = inside ? 0.75f + 0.27f * (i % 4) : 1.7f + 0.55f * (i % 4) + (settled ? 1.1f : 0f) + Mathf.Sin(Time.time * 0.31f + i) * 0.4f + f.outBy;
            float h = inside ? Mathf.Min(0.3f + 0.2f * (i % 3), f.ceil - head.y - 0.4f) : 0.9f + 0.5f * (i % 5) + (f.aboard ? 1.4f : 0f) + Mathf.Sin(Time.time * 0.9f + i * 1.7f) * 0.25f + f.upBy;
            var target = around + new Vector3(Mathf.Cos(tt) * r, h, Mathf.Sin(tt) * r);
            if (Blocked(around, target, f.skip, out float open)) target = around + (target - around).normalized * Mathf.Max(0.15f, open - 0.3f);      // (not the other side of a wall from them)
            // (something passes between it and there as they fly: it draws in to where they went through)
            if (b.with > 0.5f) { b.lost = 0; b.hasVia = false; if (Blocked(p.pos, target, f.skip, out _)) target = head - f.vel / Mathf.Max(f.vel.magnitude, 0.1f) * (1.2f + 0.3f * (i % 5)) + Vector3.up * 0.5f; }
            // (a wall between it and there: by the way they came)
            else if (Blocked(p.pos, target, f.skip, out _))
            {
                b.lost += dt;
                if (Time.time > b.viaAt)
                {
                    b.viaAt = Time.time + 0.25f; b.hasVia = false; float up = Mathf.Max(0.4f, (head.y - feet.y) * 0.85f);
                    for (int k = f.trail.Count - 1; k >= Mathf.Max(0, f.trail.Count - 90); k -= 2)
                        if (!Blocked(p.pos, f.trail[k] + Vector3.up * up, f.skip, out _)) { b.via = f.trail[k] + Vector3.up * up; b.hasVia = true; break; }
                }
                if (b.hasVia && (b.lost < 6f || f.strict)) target = b.via;
                else if (f.strict) target = p.pos + new Vector3(Mathf.Cos(tt), 0.1f, Mathf.Sin(tt)) * 0.6f;      // (no way to them that it can see: it stays this side)
            }
            else { b.lost = 0; b.hasVia = false; }
            Wing(p, b, target, top, dt, false, f.vel, f);
            // never down on the floor
            if (FloorBelow(p.pos + Vector3.up * 0.15f, 0.75f, f.skip, out var floor) && p.pos.y < floor.point.y + 0.6f) p.pos.y = Mathf.MoveTowards(p.pos.y, floor.point.y + 0.6f, 4f * dt);
            if (!settled || Time.time < b.until || Time.time < b.tried) return;
            b.tried = Time.time + 0.3f;
            if (stay)
            {
                float roof = Physics.Raycast(p.stayAt + Vector3.up * 0.5f, Vector3.up, out var over, 4.6f, ~0, QueryTriggerInteraction.Ignore) ? over.point.y : float.PositiveInfinity;
                if (HighPlace(p.stayAt, FloorBelow(p.stayAt + Vector3.up * 0.2f, 30f, f.skip, out var fl) ? fl.point.y : p.stayAt.y - 1f, p.pos, !float.IsPositiveInfinity(roof), roof, 0.3f, f.skip, 7f, out var at)
                    && !Taken(p, at, Mathf.Max(0.36f, sp.body * 1.5f)) && !Blocked(p.pos, at + Vector3.up * 0.3f, f.skip, out _)) { b.mode = ToPerch; b.perch = at; b.lost = 0; }
            }
            else if (Choose(f, p, sp, out var place)) { b.mode = ToPerch; b.perch = place; b.lost = 0; }
        }
    }
}
