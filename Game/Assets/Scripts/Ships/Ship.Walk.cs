using System;
using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>Walking about in her while she goes: every deck by the height grids of her marks, the stairs between them, ladders up to the nests, the gangway to a pier, the
    /// plank (out along it and off its end), over the rail into the sea and up her side out of it again.</summary>
    public partial class Ship
    {
        /// <summary>Boxes (in her own space) where nobody can stand: furniture, a mast that has come down.</summary>
        public readonly List<Bounds> WalkBlocks = new List<Bounds>();
        /// <summary>A way out over the side: from her deck (a) to its outer end (b). The gangway leads to a pier, the plank to nothing.</summary>
        sealed class Ramp { public Vector3 a, b; public float wide; public bool plank; public ShipPlan.Place place; public Part_ part, door; public Transform board; public bool on; public float out_, sill, drop, run; public Vector3 to; public Mesh mesh; }      // (sill: level, from her deck out over the rail; drop, run: as its stairs were made)
        readonly List<Ramp> _ramps = new List<Ramp>(); public bool PlankOut; Ramp _onRamp; float _rampT;
        sealed class DoorNode { public ShipPlan.Door d; public Transform t; public Quaternion rest; public Vector3 at; public float open, held; public Vector3 axis, slide; }
        readonly List<DoorNode> _doorNodes = new List<DoorNode>(); readonly List<Vector3> _people = new List<Vector3>(); float _peopleAt, _rampAt, _outAt = -9; readonly List<Collider> _hullBoxes = new List<Collider>(); bool _boxesOn = true; Vector3 _meWas; bool _meNear;
        /// <summary>People aboard besides the one at the wheel: hands to help with the sails.</summary>
        public int Helpers { get; private set; }

        // ------------------------------------------------------------------ her shape, worked out once from the grids

        sealed class Form { public float z0; public float[] deck; public float top; }
        static readonly Dictionary<string, Form> Forms = new Dictionary<string, Form>(); Form _form;
        Form Shape()
        {
            if (Forms.TryGetValue(plan.id, out var f)) return f; f = new Form { z0 = -plan.length / 2 - 1 }; int n = Mathf.CeilToInt(plan.length + 2) + 1; f.deck = new float[n]; f.top = -99;
            foreach (var l in plan.levels) for (int j = 0; j < l.nz; j++) for (int i = 0; i < l.nx; i++)
            {
                short h = l.h[j * l.nx + i]; if (h == ShipPlan.Level.None) continue; float y = h / 100f, x = Mathf.Abs(l.x0 + (i + 0.5f) * l.cell), z = l.z0 + (j + 0.5f) * l.cell; int k = Mathf.Clamp(Mathf.RoundToInt(z - f.z0), 0, n - 1); f.top = Mathf.Max(f.top, y); f.deck[k] = Mathf.Max(f.deck[k], x + 0.45f);
            }
            for (int k = 0; k < n; k++) if (f.deck[k] <= 0) { float u = Mathf.Abs(f.z0 + k) / (plan.length / 2); f.deck[k] = u >= 1 ? 0.4f : plan.beam / 2 * Mathf.Sqrt(1 - u * u); } return Forms[plan.id] = f;
        }
        /// <summary>No deck of hers over this spot (its floor at y): the sky is.</summary>
        bool Sky(float x, float y, float z)
        {
            foreach (var l in plan.levels) { if (l.id != null && (l.id.StartsWith("stair") || l.id.StartsWith("nest"))) continue; for (int k = 0; k < 5; k++) if (l.At(x + (k == 1 ? 0.7f : k == 2 ? -0.7f : 0), z + (k == 3 ? 0.7f : k == 4 ? -0.7f : 0), out float f) && f > y + 1.6f && f < y + 4f) return false; } return true;
        }
        /// <summary>From her middle line to her side at this place along her.</summary>
        public float HalfAt(float z) { var d = _form.deck; float u = Mathf.Clamp(z - _form.z0, 0, d.Length - 1.001f); int k = (int)u; return Mathf.Lerp(d[k], d[k + 1], u - k); }

        // ------------------------------------------------------------------ the floor under a foot

        /// <summary>The floor at a spot for feet that were at that height, evened out between the squares of the grid.</summary>
        bool FloorAt(Vector3 p, out float y, out ShipPlan.Level on)
        {
            y = p.y; on = null; float best = 0.46f; foreach (var l in plan.levels) if (l.At(p.x, p.z, out float f) && Mathf.Abs(f - p.y) <= best) { best = Mathf.Abs(f - p.y); y = f; on = l; }
            if (on == null) return Nest(p, out y); float mid = y, sum = 0, w = 0, u = (p.x - on.x0) / on.cell - 0.5f, v = (p.z - on.z0) / on.cell - 0.5f; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v); u -= i; v -= j;
            for (int b = 0; b < 2; b++) for (int a = 0; a < 2; a++) { int x = i + a, z = j + b; if (x < 0 || z < 0 || x >= on.nx || z >= on.nz) continue; short h = on.h[z * on.nx + x]; if (h == ShipPlan.Level.None || Mathf.Abs(h / 100f - mid) > 0.3f) continue; float q = (a == 0 ? 1 - u : u) * (b == 0 ? 1 - v : v); sum += q * h / 100f; w += q; }
            if (w > 0.01f) y = sum / w; return true;
        }
        bool Nest(Vector3 p, out float y) { y = p.y; foreach (var n in _nests) { var a = n.At; if (Mathf.Abs(a.y - p.y) < 0.6f && (new Vector2(p.x - a.x, p.z - a.z)).sqrMagnitude < 0.6f * 0.6f) { y = a.y; return true; } } return false; }
        readonly List<ShipPlan.Place> _nests = new List<ShipPlan.Place>();
        bool InNest(Vector3 p) => _nests.Count > 0 && Nest(p, out _);
        bool Blocked(Vector3 p) { foreach (var b in WalkBlocks) { var c = b.center; var e = b.extents; if (Mathf.Abs(p.x - c.x) < e.x + 0.18f && Mathf.Abs(p.z - c.z) < e.z + 0.18f && p.y + 1.5f > c.y - e.y && p.y + 0.12f < c.y + e.y) return true; } return false; }
        bool OnRamp(Vector3 p, out Ramp ramp, out float t, out float y)
        {
            ramp = null; t = 0; y = 0; foreach (var r in _ramps)
            {
                if (!r.on || r.out_ < 0.95f) continue; var d = r.b - r.a; float len = new Vector2(d.x, d.z).magnitude; if (len < 0.1f) continue; float ux = d.x / len, uz = d.z / len, s = (p.x - r.a.x) * ux + (p.z - r.a.z) * uz, side = Mathf.Abs((p.x - r.a.x) * uz - (p.z - r.a.z) * ux); if (s < -0.5f - r.sill || s > len + 0.15f || side > (r.plank ? r.wide / 2 : r.wide / 2 - 0.12f)) continue; t = Mathf.Max(0, s / len); y = Mathf.Lerp(r.a.y, r.b.y, t); if (Mathf.Abs(y - p.y) > 0.75f) continue; ramp = r; return true;
            }
            return false;
        }
        /// <summary>Can one stand there, and how high is it?</summary>
        bool StandsAt(Vector3 p, out float y, out Ramp ramp, out float t) { t = 0; ramp = null; if (FloorAt(p, out y, out _) && !Blocked(new Vector3(p.x, y, p.z))) return true; return OnRamp(p, out ramp, out t, out y); }

        /// <summary>The nearest floor to a spot, whichever deck it is on.</summary>
        public Vector3 Floor(Vector3 p)
        {
            if (StandsAt(p, out float y0, out _, out _)) return new Vector3(p.x, y0, p.z); float best = 1e9f; var at = p; bool got = false;
            foreach (var l in plan.levels) { int ci = Mathf.FloorToInt((p.x - l.x0) / l.cell), cj = Mathf.FloorToInt((p.z - l.z0) / l.cell); for (int b = Mathf.Max(0, cj - 20); b <= Mathf.Min(l.nz - 1, cj + 20); b++) for (int a = Mathf.Max(0, ci - 20); a <= Mathf.Min(l.nx - 1, ci + 20); a++) { short h = l.h[b * l.nx + a]; if (h == ShipPlan.Level.None) continue; var q = new Vector3(l.x0 + (a + 0.5f) * l.cell, h / 100f, l.z0 + (b + 0.5f) * l.cell); float d = new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude + 4f * (q.y - p.y) * (q.y - p.y); if (d < best && !Blocked(q)) { best = d; at = q; got = true; } } }
            return got ? at : Gangway(p).At;
        }
        static readonly ShipPlan.Place Nowhere = new ShipPlan.Place { id = "", kind = "gangway", at = new float[] { 0, 1, 0 } };
        ShipPlan.Place Gangway(Vector3 near) { ShipPlan.Place g = null; float bd = 1e9f; foreach (var p in plan.places) if (p.kind == "gangway") { float d = (p.At - near).sqrMagnitude; if (d < bd) { bd = d; g = p; } } return g ?? Nowhere; }

        // ------------------------------------------------------------------ steps

        static readonly float[] Slip = { 0, 25, -25, 50, -50, 74, -74 };
        public override Vector3 Walkable(Vector3 p, bool me)
        {
            var who = me ? Media.Radio.LocalPlayer() : null; if (who == null || who.Aboard != this) return Floor(p); var from = who.AboardAt; var d = p - from; d.y = 0; if ((p - from).sqrMagnitude > 1.5f * 1.5f) { _ladder = null; return Floor(p); }
            if (_ladder != null) return Climbing(who); if (Working(who, d, out var held)) return held;
            // (people give each other room)
            foreach (var q in _people) { var o = from - q; if (Mathf.Abs(o.y) > 1.2f) continue; o.y = 0; float l = o.magnitude; if (l > 0.02f && l < 0.42f) d += o / l * (0.42f - l) * 0.3f; }
            float far = d.magnitude; var at = from; _onRamp = null; int n = Mathf.Max(1, Mathf.CeilToInt(far / 0.14f));
            for (int i = 0; i < n; i++)
            {
                bool went = false; foreach (float a in Slip) { var s = Quaternion.Euler(0, a, 0) * (d / n) * Mathf.Cos(a * Mathf.Deg2Rad); if (!StandsAt(at + s, out float y, out var r, out float t)) { if (far < 1e-5f) break; continue; } at += s; at.y = y; _onRamp = r; _rampT = t; went = true; break; }
                if (!went) { if (i == 0 && !StandsAt(at, out _, out _, out _)) at = Floor(at); break; }
            }
            at.y = Mathf.MoveTowards(from.y, at.y, Mathf.Max(7f * Time.deltaTime, Mathf.Abs(at.y - from.y) * 0.35f)); return at;
        }
        public override bool WalkedOut(Vector3 local) { if (_onRamp == null || _rampT < 0.985f) return false; _outAt = Time.time; if (_onRamp.plank) _saidPlank = Time.time; _onRamp = null; return true; }
        float _saidPlank = -99; /// <summary>When I last walked off the end of the plank.</summary>
        public float WalkedPlankAt => _saidPlank;
        public override float TurnAt(Vector3 local) => Yaw;

        /// <summary>Aboard from outside, by Use: from the pier or the water up her side to the gangway; from a deck beside hers straight across.</summary>
        public override Vector3 Enter(Vector3 local) { _ladder = null; _job = null; if (StandsAt(local, out float y, out _, out _)) return new Vector3(local.x, y, local.z); return local.y > 0.8f && Mathf.Abs(local.x) < plan.beam ? Floor(local) : Floor(Gangway(local).At); }
        public override string NotIn() => Sinking ? "She is going down." : null;
        public override string Wait() => NotIn() ?? (Velocity.magnitude > 2f ? $"The {label} is under way." : null);
        public override string Word(FirstPersonController me) => me.Aboard != null ? null : me.Swimming ? "climb aboard" : "go aboard";
        public override string Whereabouts()
        {
            string s = Flying ? $"flying, {High:0} m over the sea" : Tied ? $"tied up at {ShipHarbor.Of(state.harbor)?.name ?? "a pier"}" : Aground ? "run aground" : Anchored ? "at anchor" : Mathf.Abs(Air.vF) < 0.4f ? "lying still on the water" : $"under way, heading {FirstPersonController.Heading(Forward)}"; if (!Tied && !Flying) s += ", " + ShipHarbor.Said(transform.position); return s;
        }
        public override string Help(bool helm) => helm ? Flying ? $"{Key("forward")} gives her dust, {Key("back")} slows her, {Key("left")} and {Key("right")} bank, {Key("jump")} climbs, {Key("dive")} goes down. {Key("power")} is the list of orders." : $"{Key("left")} and {Key("right")} turn the wheel, {Key("forward")} and {Key("back")} open and close the sails, {Key("autopilot")} turns the autopilot on, {Key("power")} is the list of orders. {Key("use")} lets go." : null;

        // ------------------------------------------------------------------ off her

        public override string NotOff()
        {
            var me = Media.Radio.LocalPlayer(); if (Way(out var r) && (me == null || (me.AboardAt - r.a).magnitude < 6f)) return null; return Way(out _) ? "The ramp to the pier is on the main deck." : High > 3 ? "You're up in the air." : $"There's no pier beside her. {Key("jump")} at the rail jumps overboard.";
        }
        bool Way(out Ramp ramp) { ramp = null; foreach (var r in _ramps) if (!r.plank && r.on && r.out_ > 0.9f) { ramp = r; return true; } return false; }
        /// <summary>The gangway is down to a pier or a quay; its inner and outer end (the world).</summary>
        public bool GangwayDown(out Vector3 inner, out Vector3 outer) { bool ok = Way(out var r); inner = ok ? transform.TransformPoint(r.a) : default; outer = ok ? transform.TransformPoint(r.b) : default; return ok; }
        public override Vector3? Off(Vector3 local, float yaw) { if (!Way(out var r)) return null; _outAt = Time.time; var w = transform.TransformPoint(r.b); if (Ground(w + Vector3.up * 1.2f, 2.6f, out var g)) w = g; return w + Vector3.up * 0.04f; }
        /// <summary>At the rail of an open deck, in a nest or on the plank one can jump; anywhere else there is something overhead or no edge near.</summary>
        public override bool Leapable
        {
            get { var me = Media.Radio.LocalPlayer(); if (me == null || me.Aboard != this || me.AboardSpot >= 0 || _ladder != null) return false; var p = me.AboardAt; if (_onRamp != null || InNest(p)) return true; if (!FloorAt(p, out _, out _) || !Sky(p.x, p.y, p.z)) return false; return HalfAt(p.z) - Mathf.Abs(p.x) < 1.9f || Mathf.Abs(p.z) > plan.length / 2 - 4.5f; }
        }
        public override Vector3 Over(Vector3 from, float yaw)
        {
            _outAt = Time.time; var l = ToLocal(from); var look = Quaternion.Euler(0, yaw - Yaw, 0) * Vector3.forward; bool end = Mathf.Abs(l.z) > plan.length / 2 - 4.5f && Mathf.Abs(look.z) > Mathf.Abs(look.x) && look.z * l.z > 0; float s = Mathf.Abs(look.x) > 0.5f && HalfAt(l.z) < 3 || Mathf.Abs(l.x) < 0.3f ? Mathf.Sign(look.x) : Mathf.Sign(l.x);
            var o = end ? new Vector3(l.x * 0.5f, l.y + 1.1f, Mathf.Sign(l.z) * (plan.length / 2 + 1.4f)) : new Vector3(s * Mathf.Max(HalfAt(l.z) + 1.1f, Mathf.Abs(l.x) + 0.6f), l.y + 1.1f, l.z); return ToWorld(o);
        }

        // ------------------------------------------------------------------ ladders up to the nests

        ShipPlan.Place _ladder, _nestUp; float _ladT; int _ladWay; Moving.Spring _ladV; Avatars.Rungs _cleats; bool _cleatsMade;
        /// <summary>On the ladder: how far up, 0..1 (else -1).</summary>
        public float LadderAt => _ladder == null ? -1 : _ladT;
        bool TakeLadder(ShipPlan.Place at, FirstPersonController me)
        {
            bool top = at.kind == "nest"; var foot = top ? Closest("ladder", at) : at; var nest = top ? at : Closest("nest", at); if (foot == null || nest == null) return false; _ladder = foot; _nestUp = nest; _ladT = top ? 1 : 0; _ladV.Set(0); _ladWay = top ? -1 : 1; Tell(me, top ? $"Down the ladder: {Key("back")} down, {Key("forward")} up." : $"Up the ladder: {Key("forward")} up, {Key("back")} down."); return true;
        }
        ShipPlan.Place Closest(string kind, ShipPlan.Place to) { ShipPlan.Place b = null; float bd = 1e9f; foreach (var p in plan.places) if (p.kind == kind && (p.mast == null || to.mast == null || p.mast == to.mast)) { var d = p.At - to.At; d.y = 0; if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; b = p; } } return b; }
        // the after side of the main mast, up to her nest (Art/ships/layout.py, ship_rig.py: steps): height and place of the cleats' front, each part of the mast by itself
        static readonly float[] BigMast = { 5.5f, -2.27f, 20.5f, -2.53f, 20.5f, -1.98f, 33.5f, -2.20f, 33.5f, -1.86f, 39.4f, -1.94f }, SmallMast = { 2.9f, -2.22f, 13.5f, -2.49f, 13.5f, -2.11f, 22.3f, -2.33f, 22.3f, -2.11f, 26.7f, -2.21f };
        float CleatAt(float y) { var m = plan.length > 40 ? BigMast : SmallMast; int i = 0; while (i + 4 < m.Length && y > m[i + 2]) i += 4; return Mathf.Lerp(m[i + 1], m[i + 3], Mathf.InverseLerp(m[i], m[i + 2], y)); }
        /// <summary>Where a climber hangs at this height: where the next part of the mast begins one comes over to it bit by bit.</summary>
        float Beside(float y) { float z = 0; for (int i = -3; i <= 3; i++) z += CleatAt(y + 0.8f + i * 0.4f); return z / 7 - 0.32f; }
        /// <summary>Is somebody who stands here on her ladder, clear of the deck and of the nest? And by what they hold on.</summary>
        internal bool OnLadder(Vector3 local, out Avatars.Rungs rungs)
        {
            rungs = null;
            if (!_cleatsMade)
            {
                _cleatsMade = true; var foot = plan.places.Find(p => p.kind == "ladder"); var nest = foot != null ? Closest("nest", foot) : null; if (nest == null) return false;
                float y0 = foot.At.y, joint = plan.masts.Find(m => m.id == foot.mast)?.breaks ?? 0; var at = new List<Vector3>(); for (float y = y0 + 0.35f; y < joint; y += 0.36f) at.Add(new Vector3(0, y, CleatAt(y))); for (float y = Mathf.Max(joint, y0 + 0.35f); y < nest.At.y; y += 0.36f) at.Add(new Vector3(0, y, CleatAt(y)));
                if (at.Count > 3) _cleats = new Avatars.Rungs { at = at.ToArray(), space = transform, floor = foot.At, hold = new Vector3(0, nest.At.y + 0.1f, CleatAt(nest.At.y)), step = 0.36f, half = 0.2f };
            }
            if (_cleats == null) return false; var c = _cleats; float top = c.at[c.at.Length - 1].y; if (local.y < c.floor.y + 0.12f || local.y > top - 0.1f || Mathf.Abs(local.x) > 0.4f) return false;
            float d = CleatAt(local.y) - local.z; if (d < 0.02f || d > 1.1f) return false; rungs = c; return true;
        }
        Vector3 Climbing(FirstPersonController me)
        {
            Vector3 a = Floor(_ladder.At), b = _nestUp.At; float high = Mathf.Max(1, b.y - a.y), pace = me.aiDriven && !me.scripted ? _ladWay * 2f : ((Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0)) * (Controls.Held("run") ? 3.4f : 2f);
            if (OnLadder(me.AboardAt, out var by)) { float most = by.Pace(me.Size, Mathf.Abs(pace) > 2.1f ? 4.8f : 2.9f); pace = Mathf.Clamp(pace, -most, most); }      // (short legs take it a rung at a time)
            _ladV.To(pace, 4.5f, 1f, Time.deltaTime); _ladT += _ladV.x * Time.deltaTime / high;      // (one gets going, and one comes to a stop)
            if (_ladT <= 0 && pace < 0) { _ladder = null; return a; } if (_ladT >= 1 && pace > 0) { _ladder = null; return b; } _ladT = Mathf.Clamp01(_ladT); float k = Mathf.SmoothStep(0, 1, (_ladT - 0.92f) / 0.08f), j = Mathf.SmoothStep(0, 1, _ladT / 0.05f), y = a.y + high * _ladT;
            // (up along the mast, an arm's length from its cleats: it leans aft, and its upper parts stand before the lower)
            var foot = Vector3.Lerp(a, new Vector3(_ladder.At.x, a.y, Beside(y)), j); return new Vector3(Mathf.Lerp(foot.x, b.x, k), y, Mathf.Lerp(foot.z, b.z, k));
        }

        // ------------------------------------------------------------------ every frame

        void WalkMade()
        {
            _form = Shape(); foreach (var p in plan.places) { if (p.kind == "nest") _nests.Add(p); if (p.kind != "plank" && p.kind != "gangway") continue; var r = new Ramp { place = p, plank = p.kind == "plank", wide = p.kind == "plank" ? 0.62f : plan.length > 40 ? 1.02f : 0.84f, a = p.At }; var o = Quaternion.Euler(0, p.yaw, 0) * Vector3.forward; r.part = PartOf(p.node, 100); r.door = r.plank ? PartOf("plank_door", 100) : null; if (r.plank) { r.a += Vector3.up * 0.13f; var m = Lines.Of(p.node); r.b = r.a + o * ((m?.slide != null ? m.Slide.magnitude : 3f) + (plan.length > 40 ? 0.9f : 0.8f)); } else { r.sill = plan.length > 40 ? 0.95f : 0.8f; r.a += o * r.sill; r.b = r.a + o * 3.6f; r.board = Board(r); } _ramps.Add(r); }
            foreach (var d in plan.doors) { var t = Node(d.node); if (t == null) continue; var up = t.parent.InverseTransformDirection(transform.up); _doorNodes.Add(new DoorNode { d = d, t = t, rest = t.localRotation, at = t.localPosition, axis = up, slide = d.slide != null && d.slide.Length >= 3 ? t.parent.InverseTransformVector(transform.TransformVector(ShipPlan.V(d.slide))) : Vector3.zero }); }
            var box = new GameObject("hull to bump into").transform; box.SetParent(transform, false); foreach (var b in plan.hull) { if (b.c == null || b.s == null) continue; var go = new GameObject("side"); go.transform.SetParent(box, false); go.transform.localPosition = ShipPlan.V(b.c); go.transform.localRotation = Quaternion.Euler(0, b.yaw, 0); var c = go.AddComponent<BoxCollider>(); c.size = ShipPlan.V(b.s); _hullBoxes.Add(c); }
        }
        void WalkGone() { foreach (var r in _ramps) if (r.mesh != null) Destroy(r.mesh); }

        void WalkTick(float dt)
        {
            var me = Media.Radio.LocalPlayer(); bool here = me != null && me.Aboard == this; if (_boxesOn == here) { _boxesOn = !here; foreach (var b in _hullBoxes) b.enabled = _boxesOn; }      // (whoever is in her sees nothing of the boxes that others bump into)
            if (Time.time > _peopleAt) { _peopleAt = Time.time + 0.12f; _people.Clear(); Helpers = 0; foreach (var a in Aboard()) { if (a.name != null) _people.Add(a.local); if (a.spot < 0 || !spots[Mathf.Min(a.spot, spots.Count - 1)].helm) Helpers++; } if (here) _people.Add(me.AboardAt); Doorways(); if (here) _people.RemoveAt(_people.Count - 1); }
            foreach (var d in _doorNodes) { float to = Time.time < d.held ? 1 : 0; if (Mathf.Abs(d.open - to) < 0.0005f) continue; d.open = Mathf.MoveTowards(d.open, to, dt * 1.8f); float k = Mathf.SmoothStep(0, 1, d.open); if (d.slide != Vector3.zero) d.t.localPosition = d.at + d.slide * k; else d.t.localRotation = Quaternion.AngleAxis(d.d.angle * k, d.axis) * d.rest; }
            Ramps(dt); if (me != null && me.Aboard == null) Caught(me); else _meNear = false;
        }
        void Doorways() { foreach (var d in _doorNodes) { var at = ShipPlan.V(d.d.at); foreach (var p in _people) if (Mathf.Abs(p.y - at.y) < 2.4f && (new Vector2(p.x - at.x, p.z - at.z)).sqrMagnitude < 1.5f * 1.5f) { d.held = Time.time + 1.6f; break; } } }

        /// <summary>The gangway goes out where there is a pier to put it on, the plank when it is ordered out.</summary>
        void Ramps(float dt)
        {
            if (Time.time > _rampAt)
            {
                _rampAt = Time.time + 0.4f; bool still = High < 0.5f && (Tied || Mathf.Abs(Air.vF) < 0.3f && Mathf.Abs(Air.vL) < 0.3f) && !_warping; var me = Media.Radio.LocalPlayer(); bool near = me != null && (me.transform.position - transform.position).sqrMagnitude < 120 * 120;
                foreach (var r in _ramps)
                {
                    if (r.plank) { r.on = PlankOut; continue; } if (!still) { r.on = false; continue; } if (!near) continue; if (r.on && r.out_ > 0.5f && !Pier(r, out _)) r.on = false; if (!r.on && Pier(r, out var b)) { r.b = b; r.on = true; }
                }
            }
            foreach (var r in _ramps)
            {
                float was = r.out_; r.out_ = Mathf.MoveTowards(r.out_, r.on ? 1 : 0, dt * (r.plank ? 0.45f : 0.6f)); if (was == r.out_ && !(r.on && !r.plank)) continue; float k = Mathf.SmoothStep(0, 1, r.out_);
                if (r.plank) { r.door?.Set(Mathf.Clamp01(k * 4)); r.part?.Set(Mathf.Clamp01((k - 0.2f) / 0.8f)); continue; } r.part?.Set(Mathf.Clamp01(k * 3)); if (r.board == null) continue;
                bool show = r.out_ > 0.3f; if (r.board.gameObject.activeSelf != show) r.board.gameObject.SetActive(show); if (!show) continue; r.to = r.to == Vector3.zero || was < 0.31f ? r.b : Vector3.Lerp(r.to, r.b, 1 - Mathf.Exp(-4 * dt)); float s = Mathf.Clamp01((k - 0.2f) / 0.8f); var way = r.to - r.a; float run = new Vector2(way.x, way.z).magnitude, drop = -way.y; if (r.mesh.vertexCount == 0 || Mathf.Abs(run - r.run) > 0.35f || Mathf.Abs(drop - r.drop) > 0.2f) Stairs(r, run, drop);
                s = Mathf.Max(s, 0.06f); r.board.localPosition = r.a; r.board.localRotation = Quaternion.Euler(0, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0); r.board.localScale = new Vector3(1, Mathf.Abs(r.drop) > 0.4f ? s * drop / r.drop : 1, s * run / r.run);
            }
        }
        // the gangway itself: a sill over the rail, then stairs with level treads (or, where it hardly goes down, planks with cleats across them), a handrail on both sides. It is
        // made for the pier it finds, and drawn out from her side to it
        Transform Board(Ramp r)
        {
            if (Town.Town.Blind || NetGame.Headless) return null; var go = new GameObject("gangway board"); go.transform.SetParent(transform, false); r.mesh = new Mesh { name = "gangway" }; go.AddComponent<MeshFilter>().sharedMesh = r.mesh; go.AddComponent<MeshRenderer>().sharedMaterial = ShipDress.Mat("deck", state.look); go.SetActive(false); return go.transform;
        }
        static void Stairs(Ramp r, float run, float drop)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); r.run = run; r.drop = drop; var c = new Vector3[8]; int[] faces = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 1, 5, 4, 2, 3, 7, 6, 1, 2, 6, 5, 0, 3, 7, 4 };
            float Y(float z) => z <= 0 ? 0 : -drop * z / run;
            // a beam from z0 to z1 whose ends stand at the heights h0 and h1 (upright ends, so that it follows the slope)
            void Beam(float x0, float x1, float z0, float z1, float h0, float h1, float thick)
            {
                c[0] = new Vector3(x0, h0 - thick, z0); c[1] = new Vector3(x1, h0 - thick, z0); c[2] = new Vector3(x1, h0, z0); c[3] = new Vector3(x0, h0, z0); c[4] = new Vector3(x0, h1 - thick, z1); c[5] = new Vector3(x1, h1 - thick, z1); c[6] = new Vector3(x1, h1, z1); c[7] = new Vector3(x0, h1, z1); var mid = (c[0] + c[6]) / 2; bool along = z1 - z0 > x1 - x0;
                for (int f = 0; f < 24; f += 4)
                {
                    Vector3 p = c[faces[f]], q = c[faces[f + 1]], s = c[faces[f + 2]], t = c[faces[f + 3]], d = Vector3.Cross(q - p, s - p).normalized; bool turn = Vector3.Dot(d, (p + s) / 2 - mid) < 0; if (turn) { d = -d; (q, t) = (t, q); } int k = v.Count;
                    v.Add(p); v.Add(q); v.Add(s); v.Add(t); for (int i = 0; i < 4; i++) { n.Add(d); var w = v[k + i]; uv.Add(along ? new Vector2(w.z, w.x + w.y) : new Vector2(w.x, w.z + w.y)); } tri.Add(k); tri.Add(k + 1); tri.Add(k + 2); tri.Add(k); tri.Add(k + 2); tri.Add(k + 3);
                }
            }
            float half = r.wide / 2; Beam(-half, half, -r.sill, 0.04f, 0.012f, 0.012f, 0.05f);
            if (drop > 0.4f) { int steps = Mathf.Max(2, Mathf.RoundToInt(drop / 0.19f)); float deep = run / steps; for (int i = 1; i < steps; i++) { float z = i * deep; Beam(-half + 0.045f, half - 0.045f, z - deep * 0.56f, z + deep * 0.56f, Y(z), Y(z), 0.036f); } foreach (int s in new[] { -1, 1 }) Beam(s * (half - 0.025f) - 0.022f, s * (half - 0.025f) + 0.022f, 0, run, 0.03f, Y(run) + 0.03f, 0.22f); }
            else { Beam(-half, -0.008f, 0, run, 0, Y(run), 0.05f); Beam(0.008f, half, 0, run, 0, Y(run), 0.05f); for (float z = 0.3f; z < run - 0.1f; z += 0.34f) Beam(-half + 0.05f, half - 0.05f, z - 0.02f, z + 0.02f, Y(z) + 0.02f, Y(z) + 0.02f, 0.03f); }
            int posts = Mathf.Max(2, Mathf.CeilToInt(run / 1.25f)); foreach (int s in new[] { -1, 1 })
            {
                float x = s * (half - 0.022f); for (int i = 0; i <= posts; i++) { float z = Mathf.Lerp(0.03f, run - 0.06f, i / (float)posts); Beam(x - 0.024f, x + 0.024f, z - 0.024f, z + 0.024f, Y(z) + 0.94f, Y(z) + 0.94f, 1.0f); }
                Beam(x - 0.034f, x + 0.034f, 0, run - 0.02f, 0.985f, Y(run - 0.02f) + 0.985f, 0.05f); Beam(x - 0.014f, x + 0.014f, 0, run - 0.02f, 0.52f, Y(run - 0.02f) + 0.52f, 0.035f);
            }
            r.mesh.Clear(); r.mesh.SetVertices(v); r.mesh.SetNormals(n); r.mesh.SetUVs(0, uv); r.mesh.SetTriangles(tri, 0); r.mesh.RecalculateBounds();
        }
        /// <summary>Is there something to put the gangway's far end on: a pier, a quay, a flat bank, not too far down?</summary>
        static readonly float[] Steep = { 0.77f, 0.95f };      // (as house stairs if the pier reaches far enough, else as steep as a ship's own)
        bool Pier(Ramp r, out Vector3 b)
        {
            b = r.b; var o = Quaternion.Euler(0, r.place.yaw, 0) * Vector3.forward; foreach (float most in Steep) for (float s = 1.8f; s <= 7.6f; s += 0.45f) { var w = transform.TransformPoint(r.a + o * s); if (!Ground(w + Vector3.up * 1.5f, 8f, out var g) || g.y < World_Sea + 0.25f) continue; float down = w.y - g.y; if (down > s * most || down < -s * 0.4f) continue; var w2 = transform.TransformPoint(r.a + o * (s + 0.7f)); if (!Ground(w2 + Vector3.up * 1.5f, 8f, out var g2) || Mathf.Abs(g2.y - g.y) > 0.4f) continue; b = transform.InverseTransformPoint(g2 + Vector3.up * 0.05f); return true; } return false;
        }

        // out of the air: down onto a deck is landing on it (the wings fold, the shoes set one down), and so is flying in under one
        bool Lands(FirstPersonController me, Vector3 was, Vector3 l)
        {
            if (Mathf.Abs(l.x) > plan.beam || Mathf.Abs(l.z) > plan.length / 2 + 2 || l.y < -plan.draft) return false; float best = -99;
            foreach (var f in plan.levels) if (f.At(l.x, l.z, out float h)) { bool down = l.y < was.y - 1e-4f && was.y >= h - 0.05f && l.y <= h + 0.12f, under = l.y > h && l.y < h + Mathf.Min(f.roof, 2.6f) && !Sky(l.x, h, l.z); if ((down || under) && h > best) best = h; }
            if (best < -50 && me.OnSomething && l.y > 0.8f && Mathf.Abs(l.x) < HalfAt(l.z) + 0.15f) { var to = Floor(l); if (Mathf.Abs(to.y - l.y) < 2.6f) { me.LandAboard(this, to); return true; } }
            if (best < -50) return false; me.LandAboard(this, new Vector3(l.x, best, l.z)); return true;
        }
        // out of the sea: swimming on against her side is climbing up it
        float _climbs;
        bool Climbs(FirstPersonController me, Vector3 l)
        {
            if (!me.Swimming || me.aiDriven && !me.scripted || High > 0.5f || Mathf.Abs(l.z) > plan.length / 2 || Mathf.Abs(l.x) > HalfAt(l.z) + 1.5f || !Controls.Held("forward") || transform.InverseTransformDirection(me.transform.forward).x * -Mathf.Sign(l.x) < 0.35f) { _climbs = 0; return false; }
            _climbs += Time.deltaTime; if (_climbs < 0.5f) return false; _climbs = 0; return me.Board(this, -1);
        }
        /// <summary>Whoever comes onto her on their own feet (by the gangway, off a pier, down out of the air) goes with her from there on.</summary>
        void Caught(FirstPersonController me)
        {
            var w = me.transform.position; if ((w - transform.position).sqrMagnitude > plan.length * plan.length) { _meNear = false; return; } var l = ToLocal(w); var was = _meNear ? _meWas : l; _meWas = l; _meNear = true; if (Time.time - _outAt < 0.8f || me.Seated || me.Down || me.Riding != null || Climbs(me, l) || me.Swimming || me.InFlight && !Lands(me, was, l) || !me.InFlight && High > 0.5f && !me.Airborne && l.y < 0) return;
            if (me.OnSomething && !me.InFlight && l.y > 0.8f && Mathf.Abs(l.z) < plan.length / 2 && Mathf.Abs(l.x) < HalfAt(l.z) + 0.15f && !OnRamp(l, out _, out _, out _)) { var to = Floor(l); if (Mathf.Abs(to.y - l.y) < 2.6f) { me.LandAboard(this, to); return; } }      // (come down on her rail or against her side: onto the deck beside it)
            if (OnRamp(l, out var r, out float t, out float y) && !r.plank && t > 0.02f && t < 0.93f && Mathf.Abs(y - l.y) < 0.6f) { me.WalkAboard(this, new Vector3(l.x, y, l.z)); return; }
            if (Mathf.Abs(l.x) > plan.beam || Mathf.Abs(l.z) > plan.length / 2 + 2 || l.y < -plan.draft) return; float best = -99; foreach (var f in plan.levels) if (f.At(l.x, l.z, out float h) && h <= Mathf.Max(was.y, l.y) + 0.15f && h >= l.y - (me.Airborne ? 0.05f : 0.75f) && h > best) best = h; if (best > -50) me.WalkAboard(this, new Vector3(l.x, best, l.z));
        }

        // ------------------------------------------------------------------ room for the camera behind my head

        /// <summary>How far one can go from here (the world) that way before a wall, a deck or a side of hers is in between: by the same grids one walks by.</summary>
        public float Room(Vector3 from, Vector3 way, float far) { for (float s = 0.12f; s < far; s += 0.12f) if (!Air_(ToLocal(from + way * s))) return Mathf.Max(0, s - 0.24f); return far; }
        bool Air_(Vector3 p)
        {
            if (p.y > _form.top + 1.2f || Mathf.Abs(p.z) > plan.length / 2 + 0.5f || Mathf.Abs(p.x) > HalfAt(p.z) + 0.25f) return true;
            foreach (var l in plan.levels) { bool on = l.At(p.x, p.z, out float f); if (!on && !Beside(l, p, 0.18f, out f)) { if (Beside(l, p, 0.7f, out f) && p.y > f + 0.3f && Sky(p.x, f, p.z)) return true; continue; } if (p.y > f + 0.12f && (p.y < f + Mathf.Min(l.roof, 2.6f) - 0.1f || Sky(p.x, f, p.z))) return true; } return false;
        }
        static bool Beside(ShipPlan.Level l, Vector3 p, float r, out float f) => l.At(p.x + r, p.z, out f) || l.At(p.x - r, p.z, out f) || l.At(p.x, p.z + r, out f) || l.At(p.x, p.z - r, out f);

        /// <summary>Inside a hull, where there is no sea.</summary>
        public static bool Dry(Vector3 p) { foreach (var s in All) if (s.Holds(p)) return true; return false; }
        bool Holds(Vector3 p)
        {
            var t = transform.position; float dx = p.x - t.x, dz = p.z - t.z; if (_form == null || dx * dx + dz * dz > plan.length * plan.length * 0.3f || Flooded) return false; var l = ToLocal(p); if (l.y < -plan.draft || l.y > 3.2f || Mathf.Abs(l.x) > Lines.Half(l.z, l.y)) return false; return !(GateOpen && InWell(l));
        }
    }
}
