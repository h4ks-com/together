using System.Collections.Generic;
using Newtonsoft.Json;
using Together.Player;
using Together.Ships;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// My birds while I am aboard a sailing ship. The wish, 2026-12-30: "that they fly around the whole ship, each circling in a different direction etc, spookily, around the
    /// whole ship instead of my head, just while I'm on the ship. if I'm inside the interior, they should land on the railings and masts of the ship".
    /// On deck: each has a ring of its own round all of her, every other one the other way round, some high over the mastheads (ShipCourse.cs). In a cabin or below: one after
    /// another they come in and sit on her rails, her yards and the tops of her masts, at places measured on her model (Art/ships/perches.py), and stay there till I come up.
    /// </summary>
    public partial class Pets
    {
        sealed class ShipPerch { public string node, kind, mast, sail; public float[] at, face, inner, outer; public bool rolled; }
        sealed class ShipPerches
        {
            public float half, back, front, top, outside; public List<ShipPerch> perches = new List<ShipPerch>();
            /// <summary>Each place, its way in and its facing in the space of the part it is on (a yard swings round with its sail).</summary>
            [JsonIgnore] public Vector3[] at, inner, face; [JsonIgnore] public ShipCourse.Size size;
            static readonly Dictionary<string, ShipPerches> _all = new Dictionary<string, ShipPerches>();
            public static ShipPerches Of(string plan)
            {
                if (_all.TryGetValue(plan, out var s)) return s; var t = Resources.Load<TextAsset>("Ships/" + plan + "_perches"); var pre = Resources.Load<GameObject>("Ships/" + plan);
                if (t == null || pre == null) { Debug.LogWarning("[Pets] no places for birds are known on a " + plan); return _all[plan] = null; }
                s = JsonConvert.DeserializeObject<ShipPerches>(t.text); s.size = new ShipCourse.Size { half = s.half, back = s.back, front = s.front, top = s.top, outside = s.outside };
                var parts = new Dictionary<string, Transform>(); foreach (var q in pre.GetComponentsInChildren<Transform>(true)) parts[q.name] = q; s.perches.RemoveAll(p => !parts.ContainsKey(p.node)); int n = s.perches.Count; s.at = new Vector3[n]; s.inner = new Vector3[n]; s.face = new Vector3[n];
                for (int i = 0; i < n; i++) { var p = s.perches[i]; var on = parts[p.node]; Vector3 In(Vector3 l) => on.InverseTransformPoint(pre.transform.TransformPoint(l)); var at = ShipPlan.V(p.at); s.at[i] = In(at); s.inner[i] = In(ShipPlan.V(p.inner)); s.face[i] = In(at + new Vector3(p.face[0], 0, p.face[1])); }
                return _all[plan] = s;
            }
        }
        /// <summary>What one bird is doing about a ship.</summary>
        public sealed class AtShip { public Ship ship; public ShipCourse go; public int perch = -1, frame; public float side = 1, turn, until, tryAt, feelAt, came; public Vector3 was; }

        Ship _ship; bool _below; float _belowFor;
        /// <summary>For tests: how many of my birds go round the ship I am on, and how many sit on her.</summary>
        public (int round, int sit) ShipBirds { get { int a = 0, b = 0; foreach (var p in Mine) if (p.bird?.ship != null && p.bird.ship.frame >= Time.frameCount - 1) { if (p.bird.ship.go.phase == ShipCourse.Sitting) b++; else a++; } return (a, b); } }
        public bool ShipBelow => _below;

        /// <summary>Is there a deck of hers over this spot (in her own space)? A cabin, the hold, a stair down: not the open deck, and not the crow's nest.</summary>
        static bool UnderDeck(Ship s, Vector3 l)
        {
            foreach (var r in s.plan.rooms) if (l.x > r.min[0] && l.x < r.max[0] && l.z > r.min[2] && l.z < r.max[2] && l.y > r.min[1] - 0.4f && l.y < r.max[1]) return true; int over = 0;
            for (int k = 0; k < 5; k++) foreach (var d in s.plan.levels) { if (d.id != null && (d.id.StartsWith("stair") || d.id.StartsWith("nest"))) continue; if (d.At(l.x + (k == 1 ? 0.6f : k == 2 ? -0.6f : 0), l.z + (k == 3 ? 0.6f : k == 4 ? -0.6f : 0), out float y) && y > l.y + 1.6f && y < l.y + 4f) { over++; break; } }
            return over >= 4;
        }

        /// <summary>Which ship I am on, and whether I am inside her: once a frame. (It counts when I have been in, or out, for a moment: not at every step in a doorway.)</summary>
        void ShipLook(FirstPersonController me, float dt)
        {
            var s = me.Aboard as Ship; if (s != null && (s.plan == null || s.state == null || s.Sinking || ShipPerches.Of(s.plan.id) == null)) s = null;
            bool now = s != null && UnderDeck(s, me.AboardAt); if (s != _ship) { _ship = s; _below = now; _belowFor = 0; if (s != null) Debug.Log($"[Pets] aboard {s.key}: the birds go round her ({(now ? "I am inside" : "I am on deck")})"); return; }
            if (now == _below) { _belowFor = 0; return; } _belowFor += dt; if (_belowFor < 0.8f) return; _below = now; _belowFor = 0; Debug.Log($"[Pets] {(now ? "inside the ship: the birds come in to her rails and masts" : "on deck again: the birds go up round her")}");
        }

        static ShipCourse.Frame ShipFrame(Ship s) => new ShipCourse.Frame { pos = s.transform.position, rot = s.transform.rotation, yaw = s.Yaw, sea = Ship.World_Sea + s.High };

        /// <summary>That place as it is now, in her space. False: it is not to be had (the mast is gone, its sail has been set or rolled up since).</summary>
        static bool PerchNow(Ship s, ShipPerches all, int i, out Vector3 at, out Vector3 inner, out Vector3 outer, out Vector3 face)
        {
            at = inner = outer = face = default; if (i < 0 || i >= all.perches.Count) return false; var p = all.perches[i]; var on = s.Node(p.node); if (on == null || !on.gameObject.activeInHierarchy || p.mast != null && s.state.fallen.Contains(p.mast)) return false;
            if (p.sail != null) { var f = s.Node(p.sail); if (f != null && f.gameObject.activeSelf != p.rolled) return false; }
            var w = on.TransformPoint(all.at[i]); at = s.ToLocal(w); inner = s.ToLocal(on.TransformPoint(all.inner[i])); face = on.TransformPoint(all.face[i]) - w; outer = new Vector3(p.outer[0], p.outer[1], inner.z); return true;
        }

        bool PerchFree(Ship s, ShipPerches all, int i, Pet mine, Vector3 at)
        {
            foreach (var p in Mine) { var q = p.bird?.ship; if (p == mine || q == null || q.ship != s || q.perch < 0 || q.frame < Time.frameCount - 2) continue; if (q.perch == i || (ShipPlan.V(all.perches[q.perch].at) - at).sqrMagnitude < 0.75f * 0.75f) return false; }
            var w = s.ToWorld(at); foreach (var o in _others.Values) foreach (var t in o.pets) if (t.body != null && t.body.gameObject.activeSelf && (t.body.transform.position - w).sqrMagnitude < 0.6f * 0.6f) return false; return true;
        }
        /// <summary>A free place for this one: a rail for some, a yard for others, a mast top for a few; after a while anything. from: only those it can go in to from there.</summary>
        int PickPerch(Ship s, ShipPerches all, Pet p, int n, Vector3? from, bool any)
        {
            string like = n % 5 == 0 ? "top" : n % 2 == 1 ? "yard" : "rail"; int best = -1; float bd = float.MaxValue;
            for (int k = 0; k < 40; k++)
            {
                int i = Random.Range(0, all.perches.Count); var q = all.perches[i]; if (!any && q.kind != like) { if (like != "top") continue; i = all.perches.FindLastIndex(x => x.kind == "top") - Random.Range(0, s.plan.masts.Count); if (i < 0) continue; q = all.perches[i]; if (q.kind != "top") continue; }
                if (!PerchNow(s, all, i, out var at, out _, out var outer, out _) || !PerchFree(s, all, i, p, ShipPlan.V(q.at))) continue; if (from == null) return i; if (Mathf.Abs(outer.x) < all.half) continue; if (q.kind == "top") outer.x = Mathf.Abs(outer.x) * Mathf.Sign(from.Value.x); if (!ShipCourse.Beside(all.size, from.Value, outer)) continue;
                float d = Mathf.Abs(outer.y - from.Value.y) + Random.value * 12f; if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>One bird, while I am on a ship. False: this one goes as it always does.</summary>
        bool ShipStep(FirstPersonController me, Pet p, Species sp, int n, float dt)
        {
            var b = p.bird ?? (p.bird = new Bird { faces = (n * 47) % 70 - 35 }); var s = _ship;
            if (s == null) { if (b.ship != null) { if (b.ship.frame >= Time.frameCount - 2) { b.vel = b.ship.go.phase == ShipCourse.Round ? b.ship.go.vel : Vector3.up; b.mode = Following; b.until = Time.time + 2f; b.offShip = Time.time; } b.ship = null; } return false; }
            var all = ShipPerches.Of(s.plan.id); var f = ShipFrame(s); float fast = sp.fly * (0.64f + 0.24f * Mathf.Repeat(n * 0.73f, 1f)), now = Time.time; var x = b.ship; b.mode = Following; b.with = 0; if (n == 0) How = "ship";
            // ---- I have just come aboard (or it has just come back to me)
            if (x == null || x.ship != s || x.frame < Time.frameCount - 2)
            {
                b.ship = x = new AtShip { ship = s, go = new ShipCourse(n), was = f.Middle, until = now + 0.3f * n }; var l = s.ToLocal(p.pos); bool far = (p.pos - f.pos).sqrMagnitude > 150f * 150f, under = UnderDeck(s, l) || l.y < 0.3f && Mathf.Abs(l.x) < s.plan.beam / 2 && Mathf.Abs(l.z) < s.plan.length / 2;
                if (_below && (far || under) && (x.perch = PickPerch(s, all, p, n, null, false)) >= 0 && PerchNow(s, all, x.perch, out var there, out _, out _, out _)) { x.go.Sit(there); Settled(x); }
                else if (far || under) p.pos = x.go.Put(f, all.size, now);
                else if (Mathf.Abs(l.x) > all.half || l.y > all.top || l.z < all.back || l.z > all.front) x.go.ToRing(f, all.size, p.pos, now);
                else { x.go.at = l; float side = l.x < 0 ? -1 : 1, up = l.y + 1.8f; x.go.Leave(new Vector3(l.x, up, l.z), new Vector3(side * all.outside, up + 1f, l.z)); }
            }
            x.frame = Time.frameCount;
            // ---- round her
            if (x.go.phase == ShipCourse.Round)
            {
                if (now > x.feelAt) { x.feelAt = now + 0.22f + 0.01f * (n % 7); x.go.over = Over(s, p.pos, x.go.vel) - f.sea; }
                p.pos = x.go.Fly(f, x.was, all.size, p.pos, fast, now, dt);
                if (_below && now > x.until && now > x.tryAt)
                {
                    x.tryAt = now + 0.3f; if (x.came <= 0) x.came = now; var l = s.ToLocal(p.pos); int i = PickPerch(s, all, p, n, l, now - x.came > 14f); if (i >= 0) { x.perch = i; x.side = l.x < 0 ? -1 : 1; x.go.Come(f, p.pos); }
                }
                if (!_below) { x.came = 0; x.until = Mathf.Max(x.until, now + Mathf.Repeat(n * 0.61f, 1f) * 3f); }
            }
            // ---- in to its place, on it, or off it
            else
            {
                bool there = PerchNow(s, all, x.perch, out var at, out var inner, out var outer, out var face); if (there && all.perches[x.perch].kind == "top") outer.x = Mathf.Abs(outer.x) * x.side;
                if (x.go.phase == ShipCourse.Sitting)
                {
                    if (there && !_below && x.until > now + 6f) x.until = now + 0.3f + Mathf.Repeat(n * 0.618f + 0.2f, 1f) * 4.5f;      // (I am up again: off they go, one after another)
                    if (!there || now > x.until) { var l = x.go.at; if (!there) { inner = l + new Vector3(0, 1.5f, -1.5f); outer = new Vector3((l.x < 0 ? -1 : 1) * all.outside, l.y + 2f, l.z - 1.5f); } x.go.Leave(inner, outer); x.perch = -1; }
                    else
                    {
                        x.go.at = at; p.pos = s.ToWorld(at); p.state = now < p.happy ? Creature.Happy : Creature.Idle; p.still += dt; b.vel = Vector3.zero;
                        p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(face.x * x.turn, face.z * x.turn) * Mathf.Rad2Deg + b.faces * 0.6f, 160f * dt); x.was = f.Middle; return true;
                    }
                }
                else if (x.go.phase == ShipCourse.Coming && (!there || !_below)) { var l = x.go.at; x.go.Leave(l + Vector3.up * 0.8f, new Vector3((l.x < 0 ? -1 : 1) * all.outside, l.y + 1.5f, l.z)); x.perch = -1; }
                bool done = x.go.Legs(at, inner, outer, fast, dt); p.pos = s.ToWorld(x.go.at);
                if (done && x.go.phase == ShipCourse.Sitting) Settled(x);
                else if (done) { x.go.Loose(f); x.go.ToRing(f, all.size, p.pos, now); x.until = now + (_below ? 9f : 0f); x.came = 0; }
            }
            x.was = f.Middle; var way = x.go.phase == ShipCourse.Round ? x.go.vel : f.rot * x.go.vel; way.y = 0; p.state = Creature.Fly; p.still = 0; b.vel = Vector3.zero;
            if (way.sqrMagnitude > 0.2f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 260f * dt); return true;
        }
        /// <summary>It has sat down: which way it looks (mostly in over her), and when it next takes a turn in the air and comes back.</summary>
        static void Settled(AtShip x) { x.until = Time.time + Random.Range(50f, 200f); x.turn = Random.value < 0.7f ? 1 : -1; }

        /// <summary>How high it has to be over what is in its way: a pier's houses, a lighthouse, a hill she flies over, another ship.</summary>
        static float Over(Ship s, Vector3 at, Vector3 vel)
        {
            float need = -1000; for (int k = 0; k < 3; k++)
            {
                var q = at + vel * (0.9f * k); int n = Physics.RaycastNonAlloc(new Vector3(q.x, at.y + 60f, q.z), Vector3.down, _hits, 160f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) { var c = _hits[i].collider; if (_hits[i].point.y + 3f <= need || c is CharacterController || c.transform.IsChildOf(s.transform) || c.GetComponentInParent<SmallCraft>() != null || c.GetComponentInParent<FirstPersonController>() != null || c.GetComponentInParent<Creature>() != null) continue; need = _hits[i].point.y + 3f; }
            }
            return need;
        }

        // ------------------------------------------------------------------ told to the others

        /// <summary>Where one of mine is on or round the ship I am on, in her own space (so that it sits still on her in a friend's game too).</summary>
        public static bool ShipPlace(Pet p, out Vector3 local) { local = default; var x = p.bird?.ship; if (x == null || x.ship == null || x.frame < Time.frameCount - 2) return false; local = x.ship.ToLocal(p.pos); return Mathf.Abs(local.x) < 300f && Mathf.Abs(local.y) < 300f && Mathf.Abs(local.z) < 300f; }
        public void HeardPetAboard(byte from, int i, Vector3 local) { if (_others.TryGetValue(from, out var o) && i >= 0 && i < o.pets.Count) { o.pets[i].onShip = true; o.pets[i].local = local; } }
        bool ShowOnShip(Together.Net.RemotePlayer who, Theirs t, float dt)
        {
            var s = t.onShip && who != null && who.aboard != null ? Together.Fly.Craft.Find(who.aboard) as Ship : null; if (s == null) { t.shownOn = null; return false; } var tr = t.body.transform;
            if (t.shownOn != s) { t.shownOn = s; t.shown = s.ToLocal(tr.position); } t.shown = (t.local - t.shown).sqrMagnitude > 20f * 20f ? t.local : Moving.Springs.To(t.shown, t.local, ref t.shownV, 1.6f, 1f, dt);
            tr.SetPositionAndRotation(s.ToWorld(t.shown), Quaternion.Euler(0, Mathf.LerpAngle(tr.eulerAngles.y, t.yaw, 1f - Mathf.Exp(-10f * dt)), 0)); return true;
        }
    }
}
