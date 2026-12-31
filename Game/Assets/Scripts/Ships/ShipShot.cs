using System.Collections.Generic;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>
    /// The balls in the air. Every game flies every ball itself, from where and how fast it left; only the game of whoever fired it finds what it strikes and proposes that
    /// to the game that decides, which looks whether it is fair and could be, and does the harm (Ship.Harm.cs). A ball harms ships that may be fought and nothing else: at a
    /// house, on the land or by a rowing boat it lands with a thud and a puff of dust, and it goes past people and animals.
    /// </summary>
    public static class ShipShot
    {
        public sealed class Ball { public uint id; public Ship by; public string byKey, shot, kind; public int gun; public Vector3 at, vel, from; public float age; public bool mine; public byte who; public Transform view; public bool chain; public float wide; }
        public static readonly List<Ball> Flying = new List<Ball>();
        /// <summary>Shots of the last while as this game knows them (the one that decides checks a proposed hit by them).</summary>
        struct Known { public string by, shot, kind; public byte who; public float at; public bool used; }
        static readonly Dictionary<uint, Known> _known = new Dictionary<uint, Known>(); static readonly List<uint> _old = new List<uint>();
        const byte NHit = 33; static readonly Stack<Transform> _spare = new Stack<Transform>(); static Mesh _ball; static Material _iron; static readonly RaycastHit[] Hits = new RaycastHit[24];
        public static int Splashes, Thuds, Struck, Refused;      // (counted for the test)

        public static void Launch(uint id, Ship by, Ship.Gun g, string shot, string kind, Vector3 at, Vector3 vel, bool mine, byte who = 0)
        {
            by.Went(g, at, (vel - by.Velocity).normalized); if (mine) { var n = NetGame.Instance; who = (byte)(n != null && n.InRoom ? n.MyId : 0); }
            _known[id] = new Known { by = by.key, shot = shot, kind = kind, who = who, at = Time.time }; Forget(); if (!ShipGuns.Shot(shot).ball) return;
            Flying.Add(new Ball { id = id, by = by, byKey = by.key, gun = g.i, shot = shot, kind = kind, at = at, from = at, vel = vel, mine = mine, who = who, view = View(ShipGuns.Of(kind).size), wide = 0.17f * ShipGuns.Of(kind).size, chain = shot == "chain" });
        }
        static void Forget() { _old.Clear(); foreach (var k in _known) if (Time.time - k.Value.at > 40) _old.Add(k.Key); foreach (var i in _old) _known.Remove(i); }

        static Transform View(float size)
        {
            if (NetGame.Headless || Application.isBatchMode && !ShipFlashTest.On) return null; Transform t = _spare.Count > 0 ? _spare.Pop() : null;
            if (t == null) { if (_ball == null) _ball = GunView.Ball(); if (_iron == null) _iron = GunView.Iron(new Color(0.13f, 0.13f, 0.15f)); var go = new GameObject("cannonball"); go.AddComponent<MeshFilter>().sharedMesh = _ball; go.AddComponent<MeshRenderer>().sharedMaterial = _iron; t = go.transform; }
            t.gameObject.layer = ShipSmoke.Layer; t.gameObject.SetActive(true); t.localScale = Vector3.one * 0.05f * size; return t;
        }

        /// <summary>A ball that goes by close to the eye stays a small dot in the picture, never a dark blot from one picture to the next (its width by its distance).</summary>
        const float Near = 0.0045f;
        public static void Tick(float dt)
        {
            var eye = Flying.Count > 0 ? Fly.Drone.Eye : default;
            for (int i = Flying.Count - 1; i >= 0; i--)
            {
                var b = Flying[i]; float left = dt; bool done = false; while (left > 0 && !done) { float s = Mathf.Min(left, 0.034f); left -= s; done = Step(b, s); }
                if (b.view != null) { b.view.position = b.at; b.view.localScale = Vector3.one * Mathf.Min(b.wide, Near * (b.at - eye).magnitude); if (b.chain) b.view.Rotate(0, 220 * dt, 0, Space.World); }
                if (!done && b.age < 25f) continue; if (b.view != null) { b.view.gameObject.SetActive(false); _spare.Push(b.view); } Flying.RemoveAt(i);
            }
        }
        static bool Step(Ball b, float dt)
        {
            var pull = Physics.gravity; var to = b.at + b.vel * dt + pull * (0.5f * dt * dt); b.vel += pull * dt; b.age += dt; var d = to - b.at; float len = d.magnitude; if (len < 1e-5f) return false;
            float best = len; Ship ship = null; Ship.Struck what = default; foreach (var s in Ship.All) if (s != null && s != b.by && (s.transform.position - b.at).sqrMagnitude < 90f * 90f && s.Going < 0.8f && Strikes(s, b.at, to, b.id, out var st, out float k) && k * len < best) { best = k * len; ship = s; what = st; }
            // the land, a house, another boat: a thud
            int n = Physics.RaycastNonAlloc(b.at, d / len, Hits, best, ~0, QueryTriggerInteraction.Ignore); bool land = false; Vector3 on = to, up = Vector3.up;
            for (int i = 0; i < n; i++) { var h = Hits[i]; if (h.distance >= best || Passes(h.collider)) continue; best = h.distance; land = true; on = h.point; up = h.normal; }
            // the sea or any water one falls into
            float sea = Ship.World_Sea; bool wet = false; Vector3 inTo = to; if (Water.Over(to, out float top, out float bed) && top > bed + 0.1f && to.y < top && b.at.y >= top - 0.6f) { wet = true; inTo.y = top; } else if (to.y < sea - 1.5f) { wet = true; inTo.y = sea; }
            if (wet) { float k = Mathf.Clamp01((b.at.y - inTo.y) / Mathf.Max(0.01f, b.at.y - to.y)); if (k * len < best || !land && ship == null) { inTo = Vector3.Lerp(b.at, to, k); inTo.y = Mathf.Max(inTo.y, to.y); Splash(inTo); b.at = inTo; return true; } }
            if (land) { b.at = on; Thuds++; ShipSmoke.Dust(on + up * 0.2f, up, 0.9f); GunSounds.Play("thud", on, 0.7f, 1f, 180f); return true; }
            if (ship != null)
            {
                b.at = b.at + d * (best / len); var side = (b.at - ship.transform.position); side.y = 0; ship.Folk?.Shake(ship.transform.InverseTransformPoint(b.at)); ShipSmoke.Dust(b.at, side.normalized, what.part == "sail" ? 0.35f : 0.8f); GunSounds.Play(what.part == "sail" ? "rip" : "wood", b.at, 0.9f, 1f, 320f);
                if (b.mine) Propose(b, ship, what); return what.part != "sail" || true;
            }
            b.at = to; return false;
        }
        internal const float Drops = 0.45f;      // (few of the bright drops, which are there all at once: the height of it is the spray's, which comes up slowly)
        internal static void Splash(Vector3 at) { Splashes++; Water.Splash(at, Drops); if (ShipFlashTest.On) WaterEyes.Drops(at, Drops); ShipSmoke.Spray(at, 1f); GunSounds.Play("splash", at, 0.8f, 1f, 260f); }
        /// <summary>What a ball goes by as if it weren't there: people, animals, and ships' own colliders (their planks are reckoned with by Strikes).</summary>
        static bool Passes(Collider c) => c is CharacterController || c.GetComponentInParent<RemotePlayer>() != null || c.GetComponentInParent<FirstPersonController>() != null || c.GetComponentInParent<Ship>() != null || c.GetComponentInParent<Build.Npc>() != null || c.GetComponentInParent<Animator>() != null;

        /// <summary>Does this stretch of a ball's way strike the ship, and what of her: the hull, a mast, a sail? k: how far along it does.</summary>
        public static bool Strikes(Ship s, Vector3 a, Vector3 b, uint seed, out Ship.Struck what, out float k)
        {
            what = default; k = 2; var p = s.plan; var la = s.transform.InverseTransformPoint(a); var lb = s.transform.InverseTransformPoint(b); var d = lb - la;
            foreach (var x in p.hull)
            {
                var c = ShipPlan.V(x.c); var h = ShipPlan.V(x.s) * 0.5f; var q = Quaternion.Inverse(Quaternion.Euler(0, x.yaw, 0)); if (Box(q * (la - c), q * d, h, out float t) && t < k) { k = t; what = new Ship.Struck { part = "hull", id = "", at = la + d * t }; }
            }
            if (p.hull.Count == 0 && Box(la - new Vector3(0, 1.2f, 0), d, new Vector3(p.beam / 2, p.draft * 0.5f + 1.8f, p.length / 2), out float t0)) { k = t0; what = new Ship.Struck { part = "hull", id = "", at = la + d * t0 }; }
            foreach (var m in p.masts)
            {
                if (s.state.fallen.Contains(m.id)) continue; var f = ShipPlan.V(m.foot); var top = ShipPlan.V(m.top); if (Pole(la, d, f, top, 0.55f, out float t) && t < k) { k = t; what = new Ship.Struck { part = "mast", id = m.id, at = la + d * t }; }
            }
            foreach (var l in p.sails)
            {
                if (s.SailWhole(l.id) <= 0.02f || s.SailSet < 0.12f) continue; var m = p.masts.Find(q => q.id == l.mast); float high = l.high - l.low; if (m == null || high < 0.5f || l.area <= 0) continue; float wide = l.area / high; float zm = Mathf.Lerp(m.foot[2], m.top[2], 0.5f) + (l.kind == "jib" ? wide * 0.6f : l.kind == "spanker" ? -wide * 0.55f : 1f);
                // (square sails stand across the ship, the others along her; a ball that crosses goes through and is gone with its strength)
                bool square = l.kind == null || l.kind.StartsWith("square") || l.kind.StartsWith("top") || l.kind.StartsWith("course") || l.kind.StartsWith("royal"); var half = square ? new Vector3(wide / 2, high / 2, 1.3f) : new Vector3(0.7f, high / 2, wide / 2); if (Box(la - new Vector3(0, (l.low + l.high) / 2, zm), d, half, out float t) && t < k) { k = t; what = new Ship.Struck { part = "sail", id = l.id, at = la + d * t }; }
            }
            return k <= 1;
        }
        static bool Box(Vector3 a, Vector3 d, Vector3 h, out float t)
        {
            t = 0; float t0 = 0, t1 = 1; for (int i = 0; i < 3; i++) { if (Mathf.Abs(d[i]) < 1e-7f) { if (Mathf.Abs(a[i]) > h[i]) return false; continue; } float x = (-h[i] - a[i]) / d[i], y = (h[i] - a[i]) / d[i]; if (x > y) { float z = x; x = y; y = z; } t0 = Mathf.Max(t0, x); t1 = Mathf.Min(t1, y); if (t0 > t1) return false; } t = t0; return true;
        }
        static bool Pole(Vector3 a, Vector3 d, Vector3 lo, Vector3 hi, float r, out float t)
        {
            var u = hi - lo; var w = a - lo; float A = Vector3.Dot(d, d), B = Vector3.Dot(d, u), C = Vector3.Dot(u, u), D = Vector3.Dot(d, w), E = Vector3.Dot(u, w), den = A * C - B * B; t = den < 1e-6f ? 0 : Mathf.Clamp01((B * E - C * D) / den); float q = Mathf.Clamp01(C < 1e-6f ? 0 : (B * t + E) / C); return (w + d * t - u * q).sqrMagnitude < r * r;
        }

        // ------------------------------------------------------------------ a hit: proposed by whoever fired, decided by one

        static void Propose(Ball b, Ship at, Ship.Struck w)
        {
            if (Kitchen.Decides) { Decide(b.who, b.id, b.byKey, at, w.part, w.id, w.at); return; }
            Ship.Say(NHit, at.key, x => { x.Put(b.id); x.Put(b.byKey); x.Put(w.part ?? ""); x.Put(w.id ?? ""); x.Put(w.at.x); x.Put(w.at.y); x.Put(w.at.z); });
        }
        /// <summary>The game that decides looks at a proposed hit: a shot it knows of, not used before, from that person, in reach, and fair. What came of it (null: nothing).</summary>
        public static string Decide(byte who, uint id, string by, Ship at, string part, string partId, Vector3 local)
        {
            if (!Kitchen.Decides || at == null || !_known.TryGetValue(id, out var k) || k.used || k.by != by || k.who != who) { Refused++; return null; }
            var s = Ship.Of(by); k.used = true; _known[id] = k; if (s == null || Mathf.Abs(local.x) > at.plan.beam + 3 || Mathf.Abs(local.z) > at.plan.length * 0.5f + 8 || local.y > at.plan.height + 8 || local.y < -at.plan.draft - 3) { Refused++; return null; }
            float reach = ShipGuns.Of(k.kind).speed + 40; if ((s.transform.position - at.transform.position).magnitude > reach * reach / 9.81f + 60) { Refused++; return null; }
            if (!ShipFights.Fair(s, at)) { Refused++; ShipFights.NotFair(s, at); return null; }
            Struck++; ShipFights.Provoked(s, at); string said = at.Hurt(part, partId, local, ShipGuns.Of(k.kind), ShipGuns.Shot(k.shot)); if (said != null) { s.SayAboard($"A hit on {ShipFights.NameOf(at)}: {said}."); at.SayAboard($"We're hit: {said}."); } return said;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Ear() => Ship.Ears[NHit] = (from, k, r) => { uint id = r.GetUInt(); string by = r.GetString(80), part = r.GetString(12), pid = r.GetString(60); var l = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); if (Kitchen.Decides) Decide(from, id, by, Ship.Of(k), part, pid, l); };
    }
}
