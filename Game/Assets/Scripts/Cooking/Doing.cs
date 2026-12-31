using System.Collections.Generic;
using Together.Avatars;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// What somebody is seen to do with their hands in a kitchen or at a table: a finger on a switch, a handful into the pan, a jug
    /// tipped, a fork to the mouth, a cup lifted and drunk from, a plate scrubbed, a tray carried. Told of each thing once, when it
    /// happens (Kitchen.Shown), in every game alike; the hands are then sent along their way a frame at a time. Nothing here
    /// decides anything: a cup in the air is only drawn there, and is where it always was again before anybody asks.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public partial class Doing : MonoBehaviour
    {
        enum Kind { Press, Drop, Tip, Fill, Eat, Drink, Raw, Scrub, Carry, Wash }

        sealed class One
        {
            public Kind kind; public AvatarBody body; public bool right, held, grabbed, again, leaving; public int bites;
            public float t0, bite0, until, pause; public Vector3 at, from, tip, rel, grab; public float wide, tall;
            public Placed thing; public Vessel vessel; public Sink sink; public Vector3 dir, fromDir, mid;
        }
        /// <summary>A thing drawn in somebody's hands while it really stands where it stood.</summary>
        internal sealed class Lift
        {
            public Placed p; public AvatarBody body; public bool byPalm, right; public Vector3 rel, at, mid; public Quaternion turn = Quaternion.identity, rot = Quaternion.identity; public float up; public int frame; public bool taken;
            public Vector3 wasAt; public Quaternion wasRot, lastRot = Quaternion.identity; public bool off;
        }
        /// <summary>A fork or a spoon off the table, in a hand.</summary>
        internal sealed class Fork { public Vessel v; public AvatarBody body; public bool right; public Vector3 dir; public float up; public int frame; }

        static Doing _one;
        readonly List<One> _all = new List<One>(); readonly Stack<One> _spare = new Stack<One>();
        internal readonly List<Lift> lifts = new List<Lift>(); internal readonly List<Fork> forks = new List<Fork>();

        static Doing It
        {
            get
            {
                if (_one == null)
                {
                    var go = new GameObject("Doing"); DontDestroyOnLoad(go);
                    _one = go.AddComponent<Doing>(); go.AddComponent<DoingAfter>().doing = _one; go.AddComponent<DoingBefore>().doing = _one;
                }
                return _one;
            }
        }

        // ------------------------------------------------------------------ told of something

        static One Begin(Kind kind, AvatarBody body, Vector3 at)
        {
            if (body == null || NetGame.Headless || body.HandsBusy || !body.CanReach(at)) return null;
            var it = It; One g = null;
            foreach (var x in it._all) if (x.body == body) { g = x; break; }
            if (g == null) { g = it._spare.Count > 0 ? it._spare.Pop() : new One(); it._all.Add(g); }
            g.kind = kind; g.body = body; g.at = at; g.t0 = g.bite0 = Time.time; g.held = g.grabbed = g.again = g.leaving = false; g.bites = 0; g.pause = 0f; g.thing = null; g.vessel = null; g.sink = null; g.until = 0f; g.right = true;
            return g;
        }
        /// <summary>The thing it is done with: measured once, when it begins.</summary>
        static Bounds Take(One g, Placed thing) { var b = thing.Bounds; g.thing = thing; g.mid = Quaternion.Inverse(thing.transform.rotation) * (b.center - thing.transform.position); g.wide = Mathf.Min(b.extents.x, b.extents.z); g.tall = b.extents.y; return b; }
        static Vector3 Middle(One g) => g.thing.transform.position + g.thing.transform.rotation * g.mid;
        static One Now(AvatarBody body, Kind kind, Placed thing)
        {
            if (_one == null || body == null) return null;
            foreach (var x in _one._all) if (x.body == body && x.kind == kind && x.thing == thing && !x.leaving) return x;
            return null;
        }
        static void Cancel(One g) { if (g == null) return; g.body = null; }

        /// <summary>What a body has in a hand, and in which.</summary>
        static Placed InHand(AvatarBody body, out bool right)
        {
            right = true; var net = NetGame.Instance;
            if (net == null || body == null) return null;
            if (body == net.MyBody) { var h = Hands.Instance; if (h == null || h.Held == null) return null; right = h.HeldRight; return h.Held; }
            return net.CarriedBy(body, out right);
        }

        /// <summary>A finger on a switch, a hand on a tap or a knob.</summary>
        public static void Press(AvatarBody body, Vector3 at)
        {
            if (body == null) return; var free = body.FreeHand(Side(body, at)); if (free == null) return;
            var g = Begin(Kind.Press, body, at); if (g != null) g.right = free.Value;
        }
        static bool Side(AvatarBody b, Vector3 at) => Vector3.Dot(at - b.transform.position, b.Stands * Vector3.right) > -0.12f * b.Grown;

        /// <summary>Something goes into this: tipped out of what they hold if they still hold it, else dropped in from the hand.</summary>
        public static void Give(AvatarBody body, Vector3 top, Placed into = null)
        {
            if (body == null) return; var thing = InHand(body, out bool right); if (thing == into || thing != null && (!thing.gameObject.activeInHierarchy || !Placed.All.ContainsKey(thing.key))) thing = null;
            if (thing == null || Hands.IsHeavy(thing.Bounds))
            {
                bool hand = body.Holding(true) || !body.Holding(false);      // (what was in it has just gone: the same hand)
                var d = Begin(Kind.Drop, body, top); if (d != null) { d.right = hand; Claim(body, top); }
                return;
            }
            var g = Begin(Kind.Tip, body, top); if (g == null) return;
            g.right = right; Hold(g, thing);
        }

        /// <summary>What they hold is put under the tap.</summary>
        public static void Fill(AvatarBody body, Vector3 spout)
        {
            var thing = InHand(body, out bool right); if (thing == null || Hands.IsHeavy(thing.Bounds)) { Press(body, spout); return; }
            var g = Begin(Kind.Fill, body, spout); if (g == null) return;
            g.right = right; Hold(g, thing);
        }

        /// <summary>How the thing lies in the hand: its middle from the palm, how wide and how tall it is.</summary>
        static void Hold(One g, Placed thing)
        {
            g.held = g.grabbed = true; var b = Take(g, thing);
            g.rel = Vector3.ClampMagnitude(Quaternion.Inverse(g.body.Stands) * (b.center - (g.body.HandPosition(g.right) ?? b.center)), 0.3f);
        }

        /// <summary>A bite from a plate or a bowl.</summary>
        public static void Eat(AvatarBody body, Vessel v, Placed plate)
        {
            if (body == null || v == null) return;
            var g = Now(body, Kind.Eat, plate);
            if (g != null)
            {
                float t = Time.time - g.bite0;
                if (t > 0.8f) Next(g); else if (t > 0.3f) g.again = true;
                return;
            }
            var free = body.FreeHand(v.EatWith == null || Side(body, v.EatWith.position)); if (free == null) return;      // (the hand the fork lies by)
            g = Begin(Kind.Eat, body, v.FloorPoint); if (g == null) return;
            g.vessel = v; g.thing = plate; g.right = free.Value; g.bite0 = Time.time + 0.24f;
            g.grab = v.EatWith != null ? v.EatWith.position : v.FloorPoint + Vector3.up * 0.06f; g.tip = g.from = g.grab; g.dir = g.fromDir = body.Stands * new Vector3(free.Value ? -0.9f : 0.9f, -0.2f, 0.35f).normalized;      // (the hand comes down over it)
        }
        static void Next(One g) { g.bite0 = Time.time; g.from = g.tip; g.fromDir = g.dir; g.again = false; g.bites++; }

        /// <summary>A sip from a cup, or a bite of something held in the hand (raw).</summary>
        public static void Sip(AvatarBody body, Placed cup, bool raw)
        {
            if (body == null || cup == null) return;
            var kind = raw ? Kind.Raw : Kind.Drink; var g = Now(body, kind, cup);
            if (g != null) { if (Time.time - g.t0 > 0.5f) g.again = true; return; }
            var had = InHand(body, out bool right); bool held = had == cup;
            if (!held) { var free = body.FreeHand(Side(body, cup.Bounds.center)); if (free == null) return; right = free.Value; }
            var b = cup.Bounds; if (Mathf.Max(b.size.x, b.size.z) > 0.6f) return;
            g = Begin(kind, body, b.center); if (g == null) return;
            g.right = right;
            if (held) { Hold(g, cup); g.t0 = Time.time - 0.24f; } else Take(g, cup);
        }

        /// <summary>A dish rubbed clean, round and round, for as long as it goes on.</summary>
        public static void Scrub(AvatarBody body, Placed dish)
        {
            if (body == null || dish == null) return;
            var g = Now(body, Kind.Scrub, dish);
            if (g == null)
            {
                var free = body.FreeHand(true); if (free == null) return;
                g = Begin(Kind.Scrub, body, dish.Bounds.center); if (g == null) return;
                g.right = free.Value; Take(g, dish);
            }
            g.until = Time.time + 0.75f;
        }

        /// <summary>Carried before them in both hands (staff with a plate or a pan), until it is put down.</summary>
        public static void Carry(AvatarBody body, Placed thing, bool on)
        {
            var g = Now(body, Kind.Carry, thing);
            if (!on) { if (g != null) { g.leaving = true; g.until = Time.time + 0.34f; } return; }
            if (g != null || body == null || thing == null) return;
            g = Begin(Kind.Carry, body, body.transform.position + body.Stands * new Vector3(0, 1f, 0.3f)); if (g == null) return;
            Take(g, thing); g.wide = Mathf.Clamp(g.wide, 0.06f, 0.2f); g.until = Time.time + 60f;
        }

        /// <summary>Washed up at the sink: held over the bowl in one hand, rubbed with the other.</summary>
        public static void Wash(AvatarBody body, Placed plate, Sink sink, float secs)
        {
            if (body == null || plate == null || sink == null) return;
            var g = Begin(Kind.Wash, body, sink.Basin); if (g == null) return;
            Take(g, plate); g.sink = sink; g.until = Time.time + secs; g.wide = Mathf.Clamp(g.wide, 0.05f, 0.14f);
        }

        // ------------------------------------------------------------------ a frame of it

        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("kitchen");
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var g = _all[i];
                if (g.body != null && !g.body.HandsBusy && Go(g)) continue;
                g.body = null; g.thing = null; g.vessel = null; g.sink = null; _all.RemoveAt(i); _spare.Push(g);
            }
        }

        /// <summary>Sends the hands along; false once it is over.</summary>
        bool Go(One g)
        {
            var b = g.body; float now = Time.time, t = now - g.t0, size = b.Grown, sg = g.right ? 1f : -1f;
            var q = b.Stands; Vector3 fwd = q * Vector3.forward, side = q * Vector3.right * sg, up = Vector3.up;
            switch (g.kind)
            {
                case Kind.Press:
                {
                    if (t > 0.42f || !b.CanReach(g.at)) return false;
                    // (the fingertips are a hand's length before the palm)
                    var back = (b.transform.position + up * (1.15f * size) + side * (0.12f * size) - g.at).normalized;
                    b.Send(g.right, g.at + back * ((0.085f + 0.05f * (1f - S(0.12f, 0.24f, t) + S(0.3f, 0.42f, t))) * size), 0.3f);
                    b.Watch(g.at); return true;
                }
                case Kind.Drop:
                {
                    if (t > 0.55f || !b.CanReach(g.at)) return false;
                    b.Send(g.right, g.at + up * (0.1f * size) + side * (0.02f * size), 0.75f * (1f - S(0.2f, 0.36f, t)), Vector3.down);
                    b.Watch(g.at); return true;
                }
                case Kind.Tip:
                case Kind.Fill:
                {
                    if (g.thing == null) { g.kind = Kind.Drop; g.t0 = now - Mathf.Min(t, 0.15f); return true; }      // (that was the last of it)
                    if (t > 1.05f || !b.CanReach(g.at)) return false;
                    bool tip = g.kind == Kind.Tip; var turn = tip ? Quaternion.AngleAxis(sg * 88f * S(0.2f, 0.5f, t) * (1f - S(0.8f, 1.05f, t)), fwd) : Quaternion.identity;
                    var mid = tip ? g.at + up * (0.09f + g.wide) + side * (g.tall * 0.9f + 0.02f) : g.at - up * (g.tall + 0.03f);
                    b.Send(g.right, mid - turn * (q * g.rel), 0.8f, null, null, turn);
                    b.Watch(g.at); return true;
                }
                case Kind.Eat: return Eating(g, b, now, size, fwd, side, up);
                case Kind.Drink: case Kind.Raw: return Drinking(g, b, q, now, size, fwd, side, up);
                case Kind.Scrub:
                {
                    if (now > g.until || g.thing == null) return false;
                    var mid = Middle(g); if (!b.CanReach(mid)) return false;
                    float a = t * 6.6f; var on = mid + up * (g.tall + 0.012f * size) + (q * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * 0.8f)) * (Mathf.Clamp(g.wide * 0.45f, 0.02f, 0.065f) * S(0.1f, 0.5f, t));
                    b.Send(g.right, on, 0.25f, Vector3.down); b.Watch(mid);
                    if (!b.Holding(!g.right)) b.Send(!g.right, mid - side * (g.wide * 0.95f), 0.5f, (side + up * 0.3f).normalized);
                    return true;
                }
                case Kind.Carry:
                {
                    if (now > g.until || g.thing == null) return false;
                    var l = Up(g.thing, b); l.byPalm = false; if (!g.leaving) l.frame = Time.frameCount;
                    l.at = b.transform.position + q * (new Vector3(0f, 1.0f, 0.3f) * size); l.rot = q;
                    Sides(b, l, g.wide, g.tall, q); return true;
                }
                default:
                {
                    if (now > g.until + 0.3f || g.thing == null || g.sink == null || !b.CanReach(g.sink.Basin)) return false;
                    var l = Up(g.thing, b); l.byPalm = false; bool on = now < g.until; if (on) l.frame = Time.frameCount;
                    var basin = g.sink.Basin; float a = t * 6.2f;
                    l.at = new Vector3(basin.x, Mathf.Max(basin.y + 0.13f, b.transform.position.y + 0.86f * size), basin.z) - fwd * 0.04f + up * (Mathf.Sin(t * 2.1f) * 0.006f); l.rot = Quaternion.AngleAxis(-24f, q * Vector3.right) * q;
                    var mid = Shown(l); var face = l.rot * Vector3.up;
                    b.Send(!g.right, mid - side * g.wide, 0.55f, (side + up * 0.3f).normalized);
                    if (on) b.Send(g.right, mid + face * (g.tall + 0.012f * size) + l.rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (g.wide * 0.5f), 0.25f, -face);
                    b.Watch(mid); return true;
                }
            }
        }

        static void Sides(AvatarBody b, Lift l, float wide, float tall, Quaternion q)
        {
            var mid = Shown(l) + Vector3.up * (tall * 0.4f); Vector3 r = q * Vector3.right;
            b.Send(true, mid + r * wide, 0.45f, (-r + Vector3.up * 0.5f).normalized, null, null);
            b.Send(false, mid - r * wide, 0.45f, (r + Vector3.up * 0.5f).normalized);
        }

        bool Eating(One g, AvatarBody b, float now, float size, Vector3 fwd, Vector3 side, Vector3 up)
        {
            var v = g.vessel; if (v == null) return false;
            var plate = v.FloorPoint; if (!b.CanReach(plate)) return false;
            float t = now - g.bite0; bool tool = v.EatWith != null; float len = tool ? 0.115f : 0.03f;
            Vector3 dPlate = (Vector3.down * 0.55f + fwd * 0.3f - side * 0.75f).normalized, dMouth = (fwd * -0.5f - side * 0.85f + up * 0.08f).normalized, dRest = (Vector3.down * 0.25f + fwd * 0.45f - side * 0.8f).normalized;
            // each forkful from somewhere else on the plate
            float a = 1.3f + g.bites * 2.4f, r = v.Wide * 0.4f; var food = plate + new Vector3(Mathf.Cos(a) * r, 0.012f, Mathf.Sin(a) * r);
            var rest = plate + up * (0.09f * size) + side * (0.09f * size) - fwd * (0.05f * size); var mouth = b.Mouth();
            if (t < 0f) { g.tip = g.grab; g.dir = g.fromDir; }
            else if (t < 0.3f) { float k = S(0f, 0.28f, t); g.tip = Vector3.Lerp(g.from, food, k) + up * (Mathf.Sin(k * Mathf.PI) * 0.03f); g.dir = Vector3.Slerp(g.fromDir, dPlate, k); }
            else if (t < 0.86f) { float k = S(0.36f, 0.74f, t); g.tip = Vector3.Lerp(food, mouth, k) + fwd * (Mathf.Sin(k * Mathf.PI) * 0.04f * size); g.dir = Vector3.Slerp(dPlate, dMouth, k); if (t > 0.8f && g.again) Next(g); }
            else if (t < 2.7f) { float k = S(0.86f, 1.25f, t); g.tip = Vector3.Lerp(mouth, rest, k) + fwd * (Mathf.Sin(k * Mathf.PI) * 0.05f * size); g.dir = Vector3.Slerp(dMouth, dRest, k); }
            else
            {
                // the fork is laid down again, and the hand comes away
                g.leaving = true; if (t > 3.0f || !tool) return false;
                g.tip = Vector3.Lerp(rest, v.EatWith.parent.TransformPoint(v.EatRestAt), S(2.7f, 3f, t)); g.dir = Vector3.Slerp(dRest, fwd, S(2.7f, 3f, t));
            }
            b.Send(g.right, g.tip - g.dir * (t < 0f ? 0f : len * S(0f, 0.2f, t)), tool ? 0.85f : 0.5f, null, g.dir, null, true, 9f * S(0.2f, 0.7f, t) * (1f - S(0.86f, 1.3f, t)));
            if (tool && b.Sent(g.right) > 0.85f && t < 2.75f)
            {
                Fork f = null; foreach (var x in forks) if (x.v == v) { f = x; break; }
                if (f == null) { f = new Fork { v = v }; forks.Add(f); }
                f.body = b; f.right = g.right; f.dir = g.dir; f.frame = Time.frameCount;
            }
            return true;
        }

        bool Drinking(One g, AvatarBody b, Quaternion q, float now, float size, Vector3 fwd, Vector3 side, Vector3 up)
        {
            float t = now - g.t0; bool raw = g.kind == Kind.Raw;
            if (g.thing == null && raw && g.grabbed && t < 0.8f) return Chew(g, b, t);
            if (g.held && (g.thing == null || t > 1.4f)) return false;
            if (g.thing == null) return false;
            if (!g.held)
            {
                if (t > 1.62f) return false;
                if (g.thing == Hands.Instance?.Held || NetGame.Instance != null && NetGame.Instance.HeldByOther(g.thing.key)) return false;      // (somebody took it)
            }
            var centre = g.held ? g.at : Middle(g); if (!g.held && !b.CanReach(centre)) return false;
            var hold = centre + side * (g.wide + 0.012f * size);
            // another sip while the cup is up: it stays there, lowered a little and tipped again
            if (g.again && t > 0.8f && t < 0.95f) { g.again = false; g.pause = 0.5f; }
            float dip = 0f;
            if (g.pause > 0f) { float dt = Mathf.Min(Time.deltaTime, g.pause); g.pause -= dt; g.t0 += dt; t -= dt; dip = Mathf.Sin((1f - g.pause / 0.5f) * Mathf.PI); }
            float upK = S(0.26f, 0.62f, t) * (1f - S(1.06f, 1.42f, t)), tilt = raw ? 0f : S(0.5f, 0.76f, t) * (1f - S(0.96f, 1.14f, t));
            var turn = Quaternion.AngleAxis(-38f * tilt * (1f - 0.5f * dip), q * Vector3.right);
            if (!g.grabbed && t > 0.24f)
            {
                g.grabbed = true; g.rel = Quaternion.Inverse(q) * (centre - hold);
                if (g.thing.GetComponentInParent<Rigidbody>() is Rigidbody rb && !rb.isKinematic) g.leaving = true;      // (one that is rolling about is left to it)
            }
            // the rim to the lips, wherever in the hand the cup is; tipped, the rim stays there
            var rim = q * g.rel + (raw ? Vector3.zero : up * (g.tall * 0.86f) - fwd * (g.wide * 0.9f));
            var palm = g.grabbed ? Vector3.Lerp(g.held ? b.HandTargetWorld(new Vector3(0.12f * (g.right ? 1f : -1f), -0.25f, 0.3f)) : hold, b.Mouth() - turn * rim, upK) : hold;
            if (g.held && t > 1.1f) return false;      // (it goes back to how it was held)
            b.Send(g.right, palm, 0.7f, g.held ? (Vector3?)null : (up * 0.15f - side).normalized, null, turn, true, 5f * upK);
            if (g.grabbed && !g.held && !g.leaving && t < 1.5f)
            {
                var l = Up(g.thing, b); l.byPalm = true; l.right = g.right; l.rel = g.rel; l.turn = turn; l.up = 1f; l.frame = Time.frameCount;
                if (!l.taken) { l.taken = true; l.mid = g.mid; l.rot = Quaternion.Inverse(q) * g.thing.transform.rotation; }
            }
            return true;
        }
        /// <summary>The last of it has gone from the hand: the hand goes on to the mouth with it.</summary>
        static bool Chew(One g, AvatarBody b, float t) { b.Send(g.right, b.Mouth() + b.Stands * new Vector3(0, -0.02f, 0.03f), 0.6f); return true; }

        // ------------------------------------------------------------------ things in the air

        Lift Up(Placed p, AvatarBody b)
        {
            foreach (var x in lifts) if (x.p == p) { x.body = b; return x; }
            var l = new Lift { p = p, body = b }; lifts.Add(l); return l;
        }
        /// <summary>Where it is drawn: on its way between where it stands and the hands.</summary>
        static Vector3 Shown(Lift l) { var t = l.p.transform; return Vector3.Lerp(t.position, l.at, Mathf.SmoothStep(0f, 1f, l.up)); }

        /// <summary>Everything is where it really is again.</summary>
        internal void Back()
        {
            foreach (var l in lifts)
            {
                if (!l.off) continue; l.off = false;
                if (l.p != null) l.p.transform.SetPositionAndRotation(l.wasAt, l.wasRot);
            }
        }

        /// <summary>Once every arm is where it goes: what is in the hands is drawn in them.</summary>
        internal void Draw()
        {
            float dt = Time.deltaTime; int frame = Time.frameCount; Husks(dt);
            for (int i = lifts.Count - 1; i >= 0; i--)
            {
                var l = lifts[i]; bool on = frame - l.frame <= 1 && l.body != null;
                if (l.p == null) { lifts.RemoveAt(i); continue; }
                l.up = Mathf.MoveTowards(l.up, on ? 1f : 0f, dt / 0.26f);
                if (l.up <= 0f && !on) { lifts.RemoveAt(i); continue; }
                var t = l.p.transform; l.wasAt = t.position; l.wasRot = t.rotation;
                if (l.byPalm && on)
                {
                    // (the way it was taken, turned as the hand turns)
                    var q = l.turn * l.body.Stands; l.lastRot = q * l.rot; l.at = (l.body.HandPosition(l.right) ?? t.position) + q * l.rel - l.lastRot * l.mid;
                }
                float w = Mathf.SmoothStep(0f, 1f, l.up); l.off = true;
                t.SetPositionAndRotation(Vector3.Lerp(l.wasAt, l.at, w), Quaternion.Slerp(l.wasRot, l.byPalm ? l.lastRot : l.rot, w));
            }
            for (int i = forks.Count - 1; i >= 0; i--)
            {
                var f = forks[i]; bool on = frame - f.frame <= 1 && f.body != null;
                f.up = Mathf.MoveTowards(f.up, on ? 1f : 0f, dt / 0.16f);
                var x = f.v != null ? f.v.EatWith : null;
                if (x == null) { if (!on || f.v == null) forks.RemoveAt(i); continue; }
                Vector3 at = x.parent.TransformPoint(f.v.EatRestAt); var rot = x.parent.rotation * f.v.EatRestRot;
                if (f.up <= 0f && !on) { x.SetPositionAndRotation(at, rot); forks.RemoveAt(i); continue; }
                var palm = f.body != null ? f.body.HandPosition(f.right) : null;
                if (palm.HasValue)
                {
                    var along = f.dir * Vessel.TipSign; var over = Vector3.ProjectOnPlane(Vector3.up, along); if (over.sqrMagnitude < 1e-3f) over = Vector3.ProjectOnPlane(f.body.Stands * Vector3.forward, along);
                    float k = Mathf.SmoothStep(0f, 1f, f.up);
                    at = Vector3.Lerp(at, palm.Value + f.dir * 0.02f, k); rot = Quaternion.Slerp(rot, Quaternion.LookRotation(Vector3.Cross(along, over.normalized), over.normalized), k);
                }
                x.SetPositionAndRotation(at, rot);
            }
        }
    }

    /// <summary>After the arms (and after what the hands hold): draws the cup and the fork in the hand.</summary>
    [DefaultExecutionOrder(41)]
    public class DoingAfter : MonoBehaviour { internal Doing doing; void LateUpdate() { if (doing != null) doing.Draw(); } }

    /// <summary>Before anything else looks: puts them back where they stand.</summary>
    [DefaultExecutionOrder(-300)]
    public class DoingBefore : MonoBehaviour
    {
        internal Doing doing;
        void FixedUpdate() { using var tookHere = Hitches.Took("kitchen"); if (doing != null) doing.Back(); }
        void Update() { using var tookHere = Hitches.Took("kitchen"); if (doing != null) doing.Back(); }
        void OnApplicationQuit() { if (doing != null) doing.Back(); }
        void OnDisable() { if (doing != null) doing.Back(); }
    }
}
