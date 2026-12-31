using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib.Utils;
using Together.Cooking;
using Together.Fly;
using Together.Moving;
using Together.Net;
using Together.Player;
using Together.Town;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>How she goes: sails, yards, rudder and anchor, the wind in them (SailModel), the sea under her, land, piers and other ships in her way, and the same on
    /// everybody's screen. Whoever has the wheel moves her, else the room's host. The other parts of sailing: Ship.Walk (on her decks), Ship.Crew (orders, the pilot, work by
    /// hand), Ship.Fly (Fairy Dust), Ship.Pool (the boat pool), Ship.Rig (what is seen of it).</summary>
    public partial class Ship
    {
        public SailModel Air = new SailModel();
        /// <summary>A mast and the sails on it: how much is set and should be (0 furled, 0.5 half, 1 full), and how far its yards are turned (+ to starboard).</summary>
        public sealed class Rigged { public ShipPlan.Mast m; public int i; public float set, want, brace, braceWant; public bool square, hand; }
        public readonly List<Rigged> rigs = new List<Rigged>();
        /// <summary>The yards are kept turned right for the wind by those who see to it (off: turned by hand, till somebody orders "trim").</summary>
        public bool AutoTrim = true;
        /// <summary>The wheel, -1 (port)..1 (starboard); how much of the anchor's cable is out, 0..1.</summary>
        public float Rudder, Cable;
        /// <summary>The wind over the sea where she is.</summary>
        public Vector3 Wind { get; private set; }
        /// <summary>Somebody is there to work her sails: hired hands, or others aboard.</summary>
        public int Hands => (state?.crew ?? 0) + Helpers;
        Vector3 _sea; bool _placed; float _leaned, _tipped, _heave, _tipV, _leanV, _heaveV, _netX, _netT, _netH, _windAt, _sailLook, _keysWas, _struck, _stuck, _saidShoal, _bumpAt; Vector3 _anchorAt; bool _nearLand; readonly Collider[] _touch = new Collider[48];
        /// <summary>Tied up at a berth of this harbor.</summary>
        public bool Tied => !string.IsNullOrEmpty(state?.harbor);
        public bool Anchored => state != null && state.anchored && !Tied;
        public bool Aground { get; private set; }
        /// <summary>What she does, sideways and ahead (m/s): for whoever predicts her.</summary>
        public float Ahead => Air.vF; public float Drift => Air.vL;
        /// <summary>How much of her canvas is set, 0..1.</summary>
        public float SailSet { get { float s = 0; foreach (var r in rigs) s += r.set; return rigs.Count == 0 ? 0 : s / rigs.Count; } }
        public float SailWant { get { float s = 0; foreach (var r in rigs) s += r.want; return rigs.Count == 0 ? 0 : s / rigs.Count; } }

        // ------------------------------------------------------------------ made and gone

        static bool _earsSet;
        partial void SailMade()
        {
            if (!_earsSet) { _earsSet = true; SailEars(); }
            label = (plan.name ?? plan.id).ToLowerInvariant(); _sea = new Vector3(state.x, 0, state.z); _placed = true; Air = SailModel.For(plan.length); FullEyes = 0; float half = Mathf.Max(1, plan.length / 2); float all = 0; foreach (var s in plan.sails) all += Mathf.Max(1, s.area);
            for (int i = 0; i < plan.masts.Count; i++) rigs.Add(new Rigged { m = plan.masts[i], i = i }); if (rigs.Count == 0) rigs.Add(new Rigged { i = 0 });
            var l = new List<SailModel.Sheet>(); foreach (var s in plan.sails) { int k = Mathf.Max(0, plan.masts.FindIndex(m => m.id == s.mast)); bool fore = Fore(s.kind); if (!fore) rigs[k].square = true; float z = plan.masts.Count > k && plan.masts[k].foot != null ? plan.masts[k].foot[2] : 0; if (fore) z += (s.kind ?? "").Contains("jib") || (s.kind ?? "").Contains("stay") && k == 0 ? half * 0.3f : -half * 0.12f; l.Add(new SailModel.Sheet { mast = k, fore = fore, area = Mathf.Max(1, s.area) / all, lever = Mathf.Clamp(z / half, -1, 1) }); }
            if (l.Count == 0) l.Add(new SailModel.Sheet { mast = 0, area = 1 }); Air.sheets = l.ToArray();
            WaypointNow ??= () => UI.Waypoints.Current is UI.Waypoint w ? w.spot : (Vector3?)null; ShipHud.Ensure(); Cable = state.anchored ? 1 : 0; _anchorAt = _sea; SendEvery = 0.1f; WalkMade(); JobsMade(); RigMade(); FlyMade(); PoolMade(); SoundsMade(); Stand(0);
        }
        internal static bool Fore(string kind) { kind = (kind ?? "").ToLowerInvariant(); return kind.Contains("jib") || kind.Contains("stay") || kind.Contains("span") || kind.Contains("gaff") || kind.Contains("lateen") || kind.Contains("fore-and-aft") || kind.Contains("driver"); }
        partial void SailGone() { PoolGone(); RigGone(); SoundsGone(); WalkGone(); }

        // ------------------------------------------------------------------ every frame

        partial void SailTick(float dt)
        {
            if (!_placed) return; bool mine = Mine; var was = transform.position; _moved = false;
            if (Time.time > _windAt) { _windAt = Time.time + 0.25f; Wind = ShipWind.At(transform.position); ShipChart.Draw(); _nearLand = High < 4 && (ShipChart.Least(_sea.x, _sea.z) < plan.draft + 7f); }
            if (Merchant && Grappled != null) { var p = transform.position; _sea = new Vector3(p.x, 0, p.z); Yaw = transform.eulerAngles.y; Air.vF = Air.vL = Air.turn = 0; _heard = false; }
            else if (mine) { if (_heard) Took(); Work(dt); if (Flying) FlyStep(dt); else Go(dt); Share(); }
            else if (_heard) Follow(dt);
            JobsTick(dt); FlyTick(dt, mine); Stand(dt); Speed = Air.vF; if (dt > 0) { var v = (transform.position - was) / Mathf.Max(Time.deltaTime, 1e-4f); Velocity = v.sqrMagnitude > 3600 ? Vector3.zero : Vector3.Lerp(Velocity, v, 1 - Mathf.Exp(-26f * dt)); }
            using (Hitches.Took("ships: decks")) { WalkTick(dt); PoolTick(dt); } using (Hitches.Took("ships: sails and wake")) RigTick(dt); SoundsTick(dt);
        }

        /// <summary>Put somewhere (a berth, a test): there she lies, with no way on her.</summary>
        public void PutAt(Vector3 at, float yaw) { _sea = new Vector3(at.x, 0, at.z); Yaw = yaw; Air.vF = Air.vL = Air.turn = 0; High = 0; Flying = false; _kedge = Aground = false; _stuck = _fastFor = 0; _fastLast = -99; _anchorAt = _sea; Stand(0); }

        /// <summary>Where she stands in the world: on the swell, a little asleep on it, leaning as the wind has it.</summary>
        void Stand(float dt)
        {
            float calm = World.BigWater.One != null ? World.BigWater.One.Calm(_sea.x, _sea.z) : 1f; var fwd = Quaternion.Euler(0, Yaw, 0) * Vector3.forward; float half = plan.length * 0.4f; Vector3 b = _sea + fwd * half, s = _sea - fwd * half;
            float amp = Town.Town.Swell * calm, hb = World.Water.Swell(b, amp), hs = World.Water.Swell(s, amp), hm = World.Water.Swell(_sea, amp), air = Mathf.Clamp01(1 - High / 3f), rough = calm * Mathf.Clamp(Wind.magnitude / 9f, 0.4f, 1.35f) * (Tied ? 0.25f : 1f) * air; double t = Craft.Now + (key != null ? key.Length * 3.1 : 0);
            // (long and slow: nothing that would trouble anybody's stomach)
            float tip = Mathf.Atan2(hb - hs, half * 2) * Mathf.Rad2Deg * 2.2f * air + 0.55f * rough * Sin(t, 9.7) + 0.2f * rough * Sin(t, 6.1), roll = 0.9f * rough * Sin(t, 8.3) + 0.35f * rough * Sin(t, 13.1), heave = ((hb + hs + hm) / 3f + 0.12f * rough * Sin(t, 11.3)) * air;
            // (in a turn her weight goes to the outside, on the water; in the air she lies into it. Each is a slow heavy weight that goes once a little past and stays.)
            float outward = Flying ? 0 : -Mathf.Clamp(Air.vF * Air.turn * Mathf.Deg2Rad * 3f, -1.6f, 1.6f) * air, leanTo = Flying ? _bank : outward + Air.lean * (Tied || Aground ? 0.3f : 1f) + (Going > 0 ? 7f * Going : 0), tipTo = Flying ? _nose : -Mathf.Clamp(Air.vF * 0.06f, 0, 0.8f) * 0.5f - (Going > 0 ? 9f * Mathf.Pow(Going, 1.5f) : 0);
            if (dt <= 0) { _leaned = leanTo; _tipped = tipTo; _heave = heave; _leanV = _tipV = _heaveV = 0; }
            else { _leaned = Springs.To(_leaned, leanTo, ref _leanV, Flying ? 0.75f : 0.2f, Flying ? 0.8f : 0.65f, dt); _tipped = Springs.To(_tipped, tipTo, ref _tipV, Flying ? 0.75f : 0.24f, Flying ? 0.8f : 0.6f, dt); _heave = Springs.To(_heave, heave, ref _heaveV, 0.45f, 0.6f, dt); } Heel = _leaned + roll; Pitch = _tipped + tip;
            transform.SetPositionAndRotation(new Vector3(_sea.x, World_Sea + High + _heave - Settle, _sea.z), Quaternion.Euler(-Pitch, Yaw, -Heel));
        }
        static float Sin(double t, double period) => (float)Math.Sin(t / period % 1.0 * Math.PI * 2);

        // ------------------------------------------------------------------ the one who moves her: the wheel, the sails, the anchor

        void Work(float dt)
        {
            var me = Media.Radio.LocalPlayer(); bool wheel = me != null && me.Aboard == this && me.AtHelm; float turnTo = 0;
            if (wheel && !me.aiDriven && !me.inputCaptured && !Drone.Steering)
            {
                if (Controls.Down("autopilot")) Tells(me, Order(PilotOn ? "stop" : "hold")); if (Controls.Down("power") && !ShipOrders.IsOpen) ShipOrders.Open(me, this);
            }
            if (wheel && !Flying)
            {
                if (me.aiDriven && !me.scripted) { if (Want.sqrMagnitude > 0.01f) { PilotOff(); turnTo = Toward(Mathf.Atan2(Want.x, Want.z) * Mathf.Rad2Deg); } }
                else
                {
                    bool takes = TakesOver(true, Mathf.Abs(Keys.x) > 0.1f);
                    if (Fast && Mathf.Abs(Keys.x) > 0.1f && Lift < 0.1f) { if (AutoTrim) SayMe(ByHand); AutoTrim = false; foreach (var r in rigs) r.braceWant = Mathf.Clamp(r.braceWant + Keys.x * 22f * dt, -58, 58); }      // (with Run held the same keys haul the yards round)
                    else if (Mathf.Abs(Keys.x) > 0.1f && (takes || !PilotOn)) { if (PilotOn) PilotOff("The wheel is yours."); turnTo = Keys.x; }
                    if (Mathf.Abs(Keys.y) > 0.5f && Mathf.Abs(_keysWas) <= 0.5f && Lift < 0.1f) { float w = SailWant, to = Keys.y > 0 ? w < 0.45f ? 0.5f : 1f : w > 0.55f ? 0.5f : 0f; SetSails(to); if (to == 0 && PilotOn) PilotOff("The wheel is yours."); Tell(me, to == 0 ? "The sails are rolled up." : to < 1 ? "The sails are half open." : Anchored ? "The sails are fully open, but the anchor is still down." : Tied ? "The sails are fully open, but she is still tied to the pier." : "The sails are fully open."); }
                    _keysWas = Keys.y;
                }
            }
            PilotStep(dt, ref turnTo); Rudder = Mathf.MoveTowards(Rudder, turnTo, dt * (Mathf.Abs(turnTo) > 0.02f ? 0.9f : 1.3f));
            // sails set and furled, yards hauled round: slowly by one alone, quicker with hands to help, quickest at the ropes themselves
            float hands = Mathf.Clamp(Hands, 0, 10), rate = 0.055f + 0.012f * hands, haul = 7f + 1.3f * hands; float yawR = Yaw * Mathf.Deg2Rad, wx = Wind.x * Mathf.Cos(yawR) - Wind.z * Mathf.Sin(yawR), wz = Wind.x * Mathf.Sin(yawR) + Wind.z * Mathf.Cos(yawR);
            bool look = Time.time > _sailLook; if (look) _sailLook = Time.time + 0.3f;
            foreach (var r in rigs)
            {
                float q = HandsAt("halyard", r) ? 3.2f : 1f; r.set = Mathf.MoveTowards(r.set, r.want, rate * q * dt); if (AutoTrim && look) r.braceWant = SailModel.Best(wx - Air.vL, wz - Air.vF, false); r.brace = Mathf.MoveTowards(r.brace, r.braceWant, haul * (HandsAt("brace", r) ? 2.2f : 1f) * dt);
            }
            for (int i = 0; i < Air.sheets.Length; i++)
            {
                var s = Air.sheets[i]; var r = rigs[s.mast]; s.set = r.set; if (look) s.whole = i < plan.sails.Count ? SailWhole(plan.sails[i].id) : 1; s.brace = s.fore ? SailModel.Swing(s.brace, look ? _sheetTo[i] = SailModel.Best(wx - Air.vL, wz - Air.vF, true) : _sheetTo[i], 20f * dt) : r.brace;
            }
            // the anchor: down fast, up with work
            bool down = state.anchored; Cable = Mathf.MoveTowards(Cable, down ? 1 : 0, dt * (down ? 0.22f : 0.03f + 0.006f * hands + 0.045f * HandsOn("capstan")));
        }
        readonly float[] _sheetTo = new float[64];
        /// <summary>How hard to turn the wheel to come to this heading.</summary>
        internal float Toward(float heading) { float off = Mathf.DeltaAngle(Yaw, heading); float w = Mathf.Clamp(off * 0.06f - Air.turn * 0.22f, -1, 1); return Air.vF < -0.4f ? -w : w; }
        /// <summary>So much sail (0, 0.5, 1) on one mast, or on all (null).</summary>
        public void SetSails(float to, Rigged only = null) { foreach (var r in rigs) if (only == null || r == only) r.want = Mathf.Clamp01(to); }

        /// <summary>Through the water.</summary>
        void Go(float dt)
        {
            High = Mathf.MoveTowards(High, 0, dt * 3); Air.rudder = Rudder; if (Sinking) { Air.vF *= Mathf.Exp(-0.3f * dt); Air.vL = 0; Air.turn = 0; _sea += Forward * Air.vF * dt; return; }
            if (Tied) { Berth(dt); return; } if (_leave.Count > 0 && Grappled == null) { Leaving(dt); return; } if (InTow && Grappled == null) { Towing(dt); return; }
            float r = Yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); Air.Step(dt, Wind.x * c - Wind.z * s, Wind.x * s + Wind.z * c, Mathf.Clamp01(1 - Slowed + 0.18f * Laden)); if (Grappled != null) { Air.vF *= Mathf.Exp(-1.5f * dt); Air.vL *= Mathf.Exp(-1.5f * dt); Air.turn *= Mathf.Exp(-2f * dt); }
            if (Waits) { float k = Mathf.Exp(-1.5f * dt); Air.vF *= k; Air.vL *= k; Air.turn *= k; if (Mathf.Abs(Air.vF) + Mathf.Abs(Air.vL) < 0.15f) Air.vF = Air.vL = Air.turn = 0; }
            if (_boost > 0) Air.vF += _boost * dt;
            if (Cable > 0.4f && state.anchored) AtAnchor(dt);
            if (_kedge && !_warping && Grappled == null) { Kedging(dt); return; } _kedge = false; if (_warping) Aside(dt); else Move(dt); Berthing(dt);
        }
        /// <summary>Everybody has left her with her sails rolled up and no course set: the hired crew keeps her where she is until somebody comes back.</summary>
        bool Waits => !Merchant && state.crew > 0 && !PilotOn && !_kedge && !_warping && SailWant < 0.05f && !Aboard().Any();
        Vector3 Forward => Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
        Vector3 Flow => Quaternion.Euler(0, Yaw, 0) * new Vector3(Air.vL, 0, Air.vF);

        void AtAnchor(float dt)
        {
            var d = _sea - _anchorAt; d.y = 0; float l = d.magnitude, deep = Mathf.Max(3, ShipChart.Depth(_anchorAt.x, _anchorAt.z)), scope = Mathf.Max(plan.length * 0.7f, deep * 1.8f); float k = Mathf.Exp(-(0.10f + 0.25f * Mathf.Clamp01(l / scope)) * dt); Air.vF *= k; Air.vL *= k;
            if (l > scope)
            {
                // the cable comes taut: she is held, and brings her bow round into the wind. With much sail set the anchor drags
                var to = -d / l; var v = Flow; float out_ = Vector3.Dot(v, -to); if (out_ > 0) { v += to * out_ * Mathf.Min(1, 2.5f * dt); } v += to * Mathf.Min(0.6f, (l - scope) * 0.05f) * dt; var back = Quaternion.Inverse(Quaternion.Euler(0, Yaw, 0)) * v; Air.vF = back.z; Air.vL = back.x; if (Mathf.Abs(Air.drive) > 0.35f && SailSet > 0.3f) _anchorAt -= to * 0.35f * dt;
            }
            if (SailSet < 0.3f && Wind.sqrMagnitude > 1) { float off = Mathf.DeltaAngle(Yaw, Mathf.Atan2(-Wind.x, -Wind.z) * Mathf.Rad2Deg); Air.turn = Mathf.Lerp(Air.turn, Mathf.Clamp(off * 0.03f, -1.1f, 1.1f), 1 - Mathf.Exp(-0.5f * dt)); }
        }

        // ------------------------------------------------------------------ what is in her way

        /// <summary>How badly she would stand there (0: free): on the ground, in a pier, in a wall.</summary>
        float Bad(Vector3 at, float yaw, bool solid)
        {
            float bad = 0; var q = Quaternion.Euler(0, yaw, 0); float L = plan.length, B = plan.beam, need = plan.draft * 0.55f;      // (her keel slips through soft sand; only the real shallows stop her)
           
            if (_nearLand) for (int i = 0; i < 9; i++) { float z = i == 8 ? 0.48f : -0.42f + 0.24f * (i / 2), x = i == 8 ? 0 : (i % 2 == 0 ? -0.33f : 0.33f); var p = at + q * new Vector3(x * B, 0, z * L); float d = ShipChart.Depth(p.x, p.z); if (d < need) bad += Mathf.Min(6, need - d); }
            if (!solid) return bad; int n = 0;
            foreach (var b in plan.hull) { if (b.c == null || b.s == null) continue; var c = ShipPlan.V(b.c); var h = ShipPlan.V(b.s) * 0.5f; n = Mathf.Max(n, 0) + Hits(at + q * c + Vector3.up * World_Sea, h, q * Quaternion.Euler(0, b.yaw, 0)); }
            foreach (var m in plan.masts) if (m.foot != null && m.top != null && !state.fallen.Contains(m.id)) { float up = m.top[1] - 6f; if (up > 4) n += Hits(at + q * new Vector3(m.foot[0], 6f + up / 2, m.foot[2]) + Vector3.up * World_Sea, new Vector3(0.4f, up / 2, 0.4f), q); }      // (her masts don't go under a bridge)
            return bad + n;
        }
        int Hits(Vector3 c, Vector3 half, Quaternion q)
        {
            int n = Physics.OverlapBoxNonAlloc(c, half, _touch, q, ~0, QueryTriggerInteraction.Ignore), k = 0;
            for (int i = 0; i < n; i++) { var o = _touch[i]; if (o is CharacterController || o is TerrainCollider || Own(o)) continue; var craft = o.GetComponentInParent<Craft>(); if (craft is Ship || craft is RowBoat || craft is SmallCraft || craft is Round || craft is Balloon) continue; if (o.GetComponentInParent<FirstPersonController>() != null || o.GetComponentInParent<Animals.Creature>() != null || o.name.StartsWith("Sea bed") || o.name.StartsWith("Ground")) continue; k++; } return k;
        }
        float _solidAt; bool _solidNear;
        void Move(float dt)
        {
            Aside(dt); var by = Flow * dt; float yaw = Yaw + Air.turn * dt; if (by.sqrMagnitude < 1e-10f && Mathf.Abs(yaw - Yaw) < 1e-5f) return;
            // (what one can bump into is only there near somebody: far out, and with nobody near, the chart alone keeps her off)
            if (Time.time > _solidAt) { _solidAt = Time.time + 1f; var me = Media.Radio.LocalPlayer(); _solidNear = me != null && (me.transform.position - transform.position).sqrMagnitude < 200 * 200 && ShipChart.Least(_sea.x, _sea.z) < 16f; }
            if (!_nearLand && !_solidNear) { _sea += by; Yaw = Mathf.Repeat(yaw, 360); _stuck = 0; Aground = false; return; }
            float now = Bad(_sea, Yaw, _solidNear);
            bool Try(Vector3 p, float y) { float b = Bad(p, y, _solidNear); if (b > 0 && b >= now - 1e-4f) return false; _sea = p; Yaw = Mathf.Repeat(y, 360); return true; }
            var fwd = Forward * Air.vF * dt; var side = by - fwd;
            if (Try(_sea + by, yaw)) { if (now <= 0) { _stuck = Mathf.Max(0, _stuck - dt); if (_stuck <= 0) Aground = false; } return; }
            float hit = Mathf.Abs(Air.vF); if (hit > 1.2f && Time.time > _bumpAt) { _bumpAt = Time.time + 4; Bump(hit); }
            if (Try(_sea + by, Yaw)) { Air.turn *= 0.5f; return; } if (Try(_sea + side, yaw) || Try(_sea, yaw)) { Air.vF *= Mathf.Exp(-6f * dt); Slow(dt); return; } Air.vF *= Mathf.Exp(-9f * dt); Air.vL *= Mathf.Exp(-9f * dt); Air.turn *= Mathf.Exp(-6f * dt); Slow(dt);
        }
        // held fast somewhere: she may be worked off with wheel and sails for a while; is she still there after that, she is hauled off, and lies in open water within the minute
        float _fastFor, _fastFrom, _fastLast = -99; Vector3 _fastAt;
        void Slow(float dt)
        {
            _stuck = Mathf.Min(_stuck + dt, 3); Aground = _stuck > 1.5f; if (_warping || Grappled != null) return; if (Time.time - _fastLast > 30 || Flat(_sea - _fastAt) > 40) { _fastFor = 0; _fastFrom = Time.time; _fastAt = _sea; } _fastLast = Time.time; _fastFor += dt;
            if (Aground && !_kedge && Time.time > _saidShoal) { _saidShoal = Time.time + 25; SayHere("The ship is touching the bottom: the water is too shallow here. Turn toward deeper water."); } if (_fastFor > 8 && Time.time - _fastFrom > 14) Kedge();
        }
        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        // ------------------------------------------------------------------ hauled off the ground

        bool _kedge; Vector3 _kTo; float _kYaw, _kFar, _kFor; /// <summary>She is being hauled off the ground.</summary>
        public bool HauledOff => _kedge;
        /// <summary>Where she floats free whichever way she turns, as near as there is such a place; and from there a bow to open water.</summary>
        void Kedge()
        {
            float need = plan.draft + 1.2f, now = Bad(_sea, Yaw, _solidNear); bool Round_(Vector3 p) { for (int k = 0; k < 12; k++) { var q = p + Quaternion.Euler(0, k * 30, 0) * Vector3.forward * (plan.length * 0.5f); if (ShipChart.Depth(q.x, q.z) < need) return false; } if (ShipChart.Depth(p.x, p.z) < need) return false; if (_solidNear) for (int k = 0; k < 4; k++) if (Bad(p, k * 45, true) > 0) return false; return true; }
            bool found = false, clean = false; _kTo = ShipChart.Out(_sea); _kTo.y = 0; for (float far = 10; far <= 170 && !clean; far += 16) for (int i = 0; i < 16 && !clean; i++) { var p = _sea + Quaternion.Euler(0, Yaw + 180 + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 22.5f, 0) * Vector3.forward * far; if (!Round_(p)) continue; bool way = true; for (int k = 1; k < 8 && way; k++) way = Bad(Vector3.Lerp(_sea, p, k / 8f), Yaw, _solidNear) <= now + 0.3f; if (way || !found) { _kTo = p; found = true; } clean = way; }      // (straight back the way she came first, then to either side)
            float like = PilotOn ? _heading : Yaw, from = Mathf.Atan2(-Wind.x, -Wind.z) * Mathf.Rad2Deg, best = 1e9f; var o = _kTo - _sea; _kYaw = o.sqrMagnitude > 1 ? Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg : Yaw + 180;
            for (int i = 0; i < 24; i++) { float h = i * 15, sc = Mathf.Abs(Mathf.DeltaAngle(h, like)) + (Mathf.Abs(Mathf.DeltaAngle(h, from)) < Close ? 120 : 0); if (sc >= best) continue; var f = Quaternion.Euler(0, h, 0) * Vector3.forward; bool open = true; for (float d = 40; d <= 340 && open; d += 25) { var q = _kTo + f * d; open = ShipChart.Depth(q.x, q.z) > need; } if (open) { best = sc; _kYaw = h; } }
            _kFar = Mathf.Max(1, Flat(_kTo - _sea)); _kFor = 0; _kedge = true; if (!PilotOn) SetSails(0); SayHere(Hands > 0 ? $"She is stuck fast.{(PilotOn ? " The" : " Sails in: the")} crew rows the anchor out and hauls her off." : $"She is stuck fast.{(PilotOn ? " The" : " Sails in: the")} tide is rising, and it lifts her off."); Debug.Log($"[Ships] {key} is hauled off: {_kFar:0} m, then to heading {Mathf.Repeat(_kYaw, 360):0}{(found ? "" : ", by the chart alone")}");
        }
        void Kedging(float dt)
        {
            Aside(dt); _kFor += dt; float k = Mathf.Exp(-1.5f * dt); Air.vF *= k; Air.vL *= k; Air.turn *= k; var d = _kTo - _sea; d.y = 0; float l = Flat(d), pace = Mathf.Min(Mathf.Clamp(l * 0.25f, 0.4f, 4f), 0.3f + _kFor * 0.35f); if (l > 0.02f) _sea += d / l * Mathf.Min(l, pace * dt);
            float off = Mathf.DeltaAngle(Yaw, _kYaw); if (l < 4 || l < _kFar * 0.6f && Bad(_sea, Yaw + Mathf.Sign(off) * 8, _solidNear) <= 0) { _kTurn = Mathf.MoveTowards(_kTurn, Mathf.Clamp(Mathf.Abs(off) * 0.25f, 0.6f, 6f), dt * 1.5f); Yaw = Mathf.Repeat(Mathf.MoveTowardsAngle(Yaw, _kYaw, _kTurn * dt), 360); } else _kTurn = 0;
            if (l < 0.6f && Mathf.Abs(off) < 3 || _kFor > 110) { _kedge = false; _kTurn = 0; _fastFor = _stuck = 0; _fastLast = -99; Aground = false; _anchorAt = _sea; Debug.Log($"[Ships] {key} floats again after {_kFor:0} s"); SayHere("She is floating again, with open water ahead."); }
        }
        float _kTurn;
        /// <summary>The least water under her keel, over all her length (below 0: she would be on the ground).</summary>
        internal float UnderKeel() { float least = 99; var q = Quaternion.Euler(0, Yaw, 0); for (int i = 0; i < 9; i++) { var p = _sea + q * new Vector3(i == 8 ? 0 : i % 2 == 0 ? -0.33f * plan.beam : 0.33f * plan.beam, 0, (i == 8 ? 0.48f : -0.42f + 0.24f * (i / 2)) * plan.length); least = Mathf.Min(least, ShipChart.Depth(p.x, p.z)); } return least - plan.draft; }
        void Bump(float hard) { ThudAt = Time.time; ThudHard = Mathf.Clamp01(hard / 8f); _tipV -= (0.8f + 1.6f * ThudHard); }      // (her bow goes down a degree or so, and comes back)
        internal float ThudAt = -99, ThudHard;

        /// <summary>Clear of other ships: hulls side by side never go into each other, they rub along.</summary>
        void Aside(float dt)
        {
            foreach (var o in All) if (o != this && o.High < 6 && Mathf.Abs(o.High - High) < 8 && o._placed && !(Grappled == o)) Part(dt, o._sea, o.Forward, o.plan.length, o.plan.beam, o.Flow, o.Tied || o.Anchored);
            foreach (var f in Round.All) if (f != null && f.Ship) { var p = f.transform.position; if ((p - transform.position).sqrMagnitude < 120 * 120) Part(dt, new Vector3(p.x, 0, p.z), f.transform.forward, World.SeaLines.ShipLong, World.SeaLines.ShipWide, f.Velocity, true); }
        }
        void Part(float dt, Vector3 at, Vector3 way, float length, float beam, Vector3 going, bool heavy)
        {
            var d = at - _sea; float far = (length + plan.length) / 2 + 4; if (d.x * d.x + d.z * d.z > far * far) return; float a = (plan.length - plan.beam) / 2, b = (length - beam) / 2; Vector3 u = Forward, w = way; w.y = 0; w.Normalize(); Nearest(_sea - u * a, _sea + u * a, at - w * b, at + w * b, out var p, out var q); var gap = p - q; gap.y = 0; float l = gap.magnitude, want = (plan.beam + beam) / 2 + 0.25f; if (l >= want) return;
            var n = l > 0.05f ? gap / l : Vector3.Cross(Vector3.up, u); _sea += n * Mathf.Min(want - l, 1.6f * dt) * (heavy ? 1f : 0.6f); var v = Flow; float closing = Vector3.Dot(v - going, -n); if (closing > 0) { if (closing > 1.5f && Time.time > _bumpAt) { _bumpAt = Time.time + 4; Bump(closing); } v += n * closing * Mathf.Min(1, 6 * dt); var back = Quaternion.Inverse(Quaternion.Euler(0, Yaw, 0)) * v; Air.vF = back.z; Air.vL = back.x; }
            float arm = Vector3.Dot(p - _sea, u) / plan.length; Air.turn += Mathf.Clamp(Vector3.Dot(Vector3.Cross(Vector3.up, u), n) * arm, -1, 1) * 4f * dt;      // (touched at the bow, the bow gives way)
        }
        /// <summary>Nine points along her middle, for a ferry that looks whether she is in its way (one that lies still is no reason to wait: she is nudged aside).</summary>
        public bool Passing => High < 5 && Velocity.sqrMagnitude > 0.3f; public Vector3 PointAlong(int k) => new Vector3(_sea.x, World_Sea, _sea.z) + Forward * ((k / 8f - 0.5f) * (plan.length - plan.beam * 0.8f));
        internal static void Nearest(Vector3 a, Vector3 b, Vector3 c, Vector3 d, out Vector3 p, out Vector3 q)
        {
            Vector3 u = b - a, v = d - c, r = a - c; float uu = Vector3.Dot(u, u), vv = Vector3.Dot(v, v), uv = Vector3.Dot(u, v), ur = Vector3.Dot(u, r), vr = Vector3.Dot(v, r), den = uu * vv - uv * uv, s = den > 1e-4f ? Mathf.Clamp01((uv * vr - ur * vv) / den) : 0.5f, t = vv > 1e-4f ? (uv * s + vr) / vv : 0; if (t < 0 || t > 1) { t = Mathf.Clamp01(t); s = uu > 1e-4f ? Mathf.Clamp01((uv * t - ur) / uu) : 0; } p = a + u * s; q = c + v * t;
        }

        // ------------------------------------------------------------------ at a berth

        ShipHarbor _to; Vector3 _berthAt; float _berthYaw; bool _warping;
        /// <summary>Tied up: she lies where the ropes have her.</summary>
        void Berth(float dt) { Air.vF = Air.vL = Air.turn = 0; Air.lean *= Mathf.Exp(-0.5f * dt); var to = AtPier(new Vector3(state.x, 0, state.z)); if ((to - _sea).sqrMagnitude > 0.01f) _sea = (to - _sea).magnitude > 30 ? to : Vector3.MoveTowards(_sea, to, dt); Yaw = Mathf.MoveTowardsAngle(Yaw, state.yaw, 2f * dt); _anchorAt = _sea; }
        /// <summary>A berth's spot is given for the ship's middle, but it is her gangway that has to lie at the pier: how far along her it is from the middle.</summary>
        float GangwayOff() { foreach (var p in plan.places) if (p.kind == "gangway") return p.At.z + 1f; return 0; }      // (a meter beside the berth's middle: there stands the bollard)
        Vector3 _pierOf = new Vector3(0, -1e9f, 0), _pierAt; float _pierYaw;
        Vector3 AtPier(Vector3 spot) { if (_pierOf != spot || _pierYaw != state.yaw) { _pierOf = spot; _pierYaw = state.yaw; _pierAt = PierSpot(spot); } return _pierAt; }
        Vector3 PierSpot(Vector3 spot)
        {
            float off = GangwayOff(); if (Mathf.Abs(off) < 0.5f) return spot; var h = ShipHarbor.Of(state.harbor); if (h == null) return spot;
            for (int i = 0; i < h.berths.Count; i++) { float x = h.berths[i].at[0] - spot.x, z = h.berths[i].at[2] - spot.z; if (x * x + z * z < 0.16f) return spot - Quaternion.Euler(0, state.yaw, 0) * Vector3.forward * off; } return spot;
        }
        /// <summary>The nearest free berth she could be hauled in to from here, or why not.</summary>
        internal string TieUp(int berth = -1)
        {
            if (Tied) return "She is tied to the pier already."; if (Flying) return "Bring her down on the water first."; var h = ShipHarbor.Near(_sea, 40); if (h == null) return "There's no harbor here to tie up in."; if (Mathf.Abs(Air.vF) > 4.5f) return "She is going too fast to tie up. Roll up the sails first."; var b = berth >= 0 ? h.BerthAt(berth) : h.Free(plan.length, key); if (ShipHarbor.Flat(b.at, _sea) > (PilotOn ? 260 : 170)) return $"Her place at the pier is {ShipHarbor.Flat(b.at, _sea):0} meters away. Bring her closer."; _to = h; _berthAt = new Vector3(b.at.x, 0, b.at.z); _berthYaw = b.yaw; if (Mathf.Abs(Mathf.DeltaAngle(Yaw, _berthYaw + 180)) < 80) _berthYaw = Mathf.Repeat(_berthYaw + 180, 360); _berthAt -= Quaternion.Euler(0, _berthYaw, 0) * Vector3.forward * GangwayOff(); _warping = true; _warpFor = 0; RoundPier(); SetSails(0); Raise(true); return $"She is being pulled in to her place at the pier in {h.name}.";
        }
        float _warpFor; readonly List<Vector3> _round = new List<Vector3>();
        /// <summary>The way in to the berth goes round the head of its pier, never through it: first out beyond the head, then across, then in. (A pier's head reaches 9 m to each side.)</summary>
        void RoundPier()
        {
            _round.Clear(); Vector2 at = new Vector2(_berthAt.x, _berthAt.z), foot = default, head = default; float bd = 60; foreach (var (f, h, _, _) in IslesHarbor.Ways()) if ((h - at).magnitude < bd) { bd = (h - at).magnitude; foot = f; head = h; } if (bd >= 60) return;
            Vector2 o = (head - foot).normalized, r = new Vector2(o.y, -o.x), me = new Vector2(_sea.x, _sea.z) - head, to = at - head; float u0 = Vector2.Dot(me, o), v0 = Vector2.Dot(me, r), u1 = Vector2.Dot(to, o), v1 = Vector2.Dot(to, r), free = plan.length * 0.5f + 8f;
            Vector3 P(float u, float v) { var q = head + o * u + r * v; return new Vector3(q.x, 0, q.y); }
            if (u1 >= 0 ? u0 >= u1 - 1 : v0 * v1 > 0 && Mathf.Abs(v0) >= Mathf.Abs(v1) - 1 && u0 < 0) return;      // (nothing in between)
            if (u0 < free - 2) { if (Mathf.Abs(v0) < free) v0 = v0 < 0 ? -free : free; _round.Add(P(Mathf.Min(u0, free), v0)); _round.Add(P(free, v0)); } if (u1 < 0) { float wide = (v1 < 0 ? -1 : 1) * (Mathf.Abs(v1) + plan.beam); _round.Add(P(free, wide)); _round.Add(P(u1, wide)); }      // (beside a pier: past its broad head first, then sideways in)
            Debug.Log($"[Ships] {key}: in to her berth round the pier's head, by {_round.Count} points");
        }
        void Berthing(float dt)
        {
            if (!_warping) return; _warpFor += dt; bool via = _round.Count > 0; var d = (via ? _round[0] : _berthAt) - _sea; d.y = 0; float l = d.magnitude; if (via && l < 3) { _round.RemoveAt(0); return; } float off = Mathf.DeltaAngle(Yaw, _berthYaw); Air.vF *= Mathf.Exp(-0.5f * dt); Air.vL *= Mathf.Exp(-0.5f * dt); Air.turn = 0; float pace = Mathf.Clamp(l * 0.12f, via ? 1.4f : 0.35f, 2.2f); if (l > 0.02f) _sea += d / l * Mathf.Min(l, pace * dt); Yaw = Mathf.MoveTowardsAngle(Yaw, _berthYaw, Mathf.Clamp(Mathf.Abs(off) * 0.12f, 0.6f, 4f) * dt);
            if (!via && l < 0.15f && Mathf.Abs(off) < 0.6f || _warpFor > 330) { _warping = false; PilotOff(); state.x = _sea.x; state.z = _sea.z; state.yaw = Yaw; string id = _to.id; state.harbor = id; state.anchored = true; TellHost("tied", id); SayHere($"She is tied up at {_to.name}."); }
        }
        internal string CastOff() { if (!Tied) { if (_warping) { _warping = false; return "Stopped. She stays untied."; } return null; } string h = ShipHarbor.Of(state.harbor)?.name ?? "the pier"; state.harbor = null; state.anchored = false; Cable = 0; TellHost("free", ""); return $"Lines in. She is free of {h}."; }
        /// <summary>The anchor up (true) or down.</summary>
        internal void Raise(bool up) { if (state.anchored == !up) return; state.anchored = !up; if (!up) _anchorAt = _sea; TellHost("anchor", up ? "up" : "down"); }

        // ------------------------------------------------------------------ told to the others

        protected override bool Changed => Mathf.Abs(Air.vF) > 0.05f || Mathf.Abs(Air.turn) > 0.05f || Flying || _warping || _leave.Count > 0 || Mathf.Abs(Rudder) > 0.02f || _moving > Time.time;
        float _moving; Vector3 _netAt; float _wantYaw, _wantHigh, _heardAt; bool _heard, _moved;
        protected override void Write(NetDataWriter w)
        {
            w.Put((byte)((Flying ? 1 : 0) | (AutoTrim ? 2 : 0) | (PlankOut ? 4 : 0) | (GateOpen ? 8 : 0) | (_warping ? 16 : 0) | (Aground ? 32 : 0) | (PilotOn ? 64 : 0))); w.Put(_sea.x); w.Put(_sea.z); w.Put(High); w.Put(Yaw); w.Put(Air.vF); w.Put(Air.vL); w.Put(Air.turn); w.Put(_climb);
            w.Put(B(Rudder)); w.Put((sbyte)Mathf.Clamp(Flying ? _bank * 3 : Air.lean * 10, -127, 127)); w.Put((sbyte)Mathf.Clamp(_nose * 4, -127, 127)); w.Put((byte)(Cable * 255)); w.Put((byte)rigs.Count); foreach (var r in rigs) { w.Put((byte)(r.set * 255)); w.Put((byte)(r.want * 200)); w.Put((sbyte)r.brace); }
            w.Put(_pilot ?? ""); w.Put(_heading); w.Put(_goal.x); w.Put(_goal.z); if (_warping) { w.Put(_berthAt.x); w.Put(_berthAt.z); w.Put(_berthYaw); w.Put(_to?.id ?? ""); } if (state.anchored) { w.Put(_anchorAt.x); w.Put(_anchorAt.z); }
        }
        static sbyte B(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 127);
        protected override void Read(NetDataReader r)
        {
            byte b = r.GetByte(); Flying = (b & 1) != 0; AutoTrim = (b & 2) != 0; PlankOut = (b & 4) != 0; GateOpen = (b & 8) != 0; _warping = (b & 16) != 0; Aground = (b & 32) != 0; _netAt = new Vector3(r.GetFloat(), 0, 0); _netAt.z = r.GetFloat(); _wantHigh = r.GetFloat(); _wantYaw = r.GetFloat(); Air.vF = r.GetFloat(); Air.vL = r.GetFloat(); Air.turn = r.GetFloat(); _climb = r.GetFloat();
            Rudder = r.GetSByte() / 127f; float l = r.GetSByte(); if (Flying) _bank = l / 3f; else Air.lean = l / 10f; _nose = r.GetSByte() / 4f; Cable = r.GetByte() / 255f; int n = r.GetByte(); for (int i = 0; i < n; i++) { float set = r.GetByte() / 255f, want = r.GetByte() / 200f, br = r.GetSByte(); if (i >= rigs.Count) continue; rigs[i].set = set; rigs[i].want = want; rigs[i].braceWant = br; }
            _pilot = r.GetString(80); if (_pilot.Length == 0) _pilot = null; _heading = r.GetFloat(); _goal = new Vector3(r.GetFloat(), 0, 0); _goal.z = r.GetFloat(); if (_warping) { _berthAt = new Vector3(r.GetFloat(), 0, 0); _berthAt.z = r.GetFloat(); _berthYaw = r.GetFloat(); _to = ShipHarbor.Of(r.GetString(80)); } if (r.AvailableBytes >= 8) { _anchorAt = new Vector3(r.GetFloat(), 0, 0); _anchorAt.z = r.GetFloat(); }
            if (!_heard) { _heard = true; if ((_netAt - _sea).sqrMagnitude > 400) { _sea = _netAt; Yaw = _wantYaw; High = _wantHigh; } } _heardAt = Time.time;
        }
        /// <summary>Moved by another game: on as she was going, with a soft hand towards where that game has her.</summary>
        void Follow(float dt)
        {
            if (Time.time - _heardAt < 3f) { var by = Flow * dt; _sea += by; _netAt += Quaternion.Euler(0, _wantYaw, 0) * new Vector3(Air.vL, 0, Air.vF) * dt; Yaw += Air.turn * dt; _wantYaw += Air.turn * dt; High += _climb * dt; _wantHigh += _climb * dt; }
            var off = _netAt - _sea; float k = 1 - Mathf.Exp(-2.2f * dt); _sea = off.sqrMagnitude > 60 * 60 ? _netAt : _sea + off * k; Yaw = Mathf.Repeat(Mathf.LerpAngle(Yaw, _wantYaw, k), 360); High = Mathf.Max(0, Mathf.Lerp(High, _wantHigh, k)); foreach (var r in rigs) r.brace = Mathf.MoveTowards(r.brace, r.braceWant, 25 * dt);
            float yawR = Yaw * Mathf.Deg2Rad, wx = Wind.x * Mathf.Cos(yawR) - Wind.z * Mathf.Sin(yawR), wz = Wind.x * Mathf.Sin(yawR) + Wind.z * Mathf.Cos(yawR); Air.Seen(dt, wx, wz, rigs);
        }
        /// <summary>She is mine to move from now on: on from where the last game had her.</summary>
        void Took() { _heard = false; foreach (var r in rigs) r.brace = r.braceWant; _way = null; _wayJob = null; _leave.Clear(); _pm.Fresh(); _pm.line = _sea; _pmSails = -1; }

        // ------------------------------------------------------------------ news

        const byte NDo = 1, NHost = 2, NSee = 3;
        void SailEars()
        {
            Ears[NDo] = (from, k, r) => { string what = r.GetString(80), arg = r.GetString(120); var s = Of(k); if (s != null && s.Mine) s.DoHere(what, arg); };
            Ears[NHost] = (from, k, r) => { string what = r.GetString(40), arg = r.GetString(120); float x = r.GetFloat(), z = r.GetFloat(), yaw = r.GetFloat(); var s = Of(k); if (s != null && Kitchen.Decides) s.Hosted(what, arg, x, z, yaw); };
            Ears[NSee] = (from, k, r) => { string what = r.GetString(40), arg = r.GetString(200); var s = Of(k); if (s != null) s.Seen(what, arg); };
        }
        /// <summary>Something of the ship's state is different now: the host writes it down and tells everybody.</summary>
        void TellHost(string what, string arg) { if (Kitchen.Decides) Hosted(what, arg, _sea.x, _sea.z, Yaw); else Say(NHost, key, w => { w.Put(what); w.Put(arg ?? ""); w.Put(_sea.x); w.Put(_sea.z); w.Put(Yaw); }); }
        void Hosted(string what, string arg, float x, float z, float yaw)
        {
            switch (what)
            {
                case "tied": state.harbor = arg; state.anchored = true; state.x = x; state.z = z; state.yaw = yaw; break;
                case "free": state.harbor = null; state.anchored = false; break;
                case "anchor": state.anchored = arg != "up"; break;
                case "boat": state.boat = arg.Length == 0 ? null : arg; break;
                default: return;
            }
            ShipBook.Changed(state);
        }
        /// <summary>Everybody sees or hears it (the bell).</summary>
        void ShowAll(string what, string arg) { Seen(what, arg); Say(NSee, key, w => { w.Put(what); w.Put(arg ?? ""); }); }
        void Seen(string what, string arg) { if (what == "bell") RingBell(); else if (what == "say") SayMe(arg); }
        /// <summary>Said to everybody aboard.</summary>
        internal void SayHere(string words) => ShowAll("say", words);
        void SayMe(string words) { var me = Media.Radio.LocalPlayer(); if (me == null || me.Aboard != this) return; if (me.aiDriven) me.LastUseSaid = words; else Tell(me, words); }
    }
}
