using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib.Utils;
using Together.Cooking;
using Together.Fly;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The kinds of cannon there are, and what they throw.</summary>
    public static class ShipGuns
    {
        public class Kind { public string id, name, words; public int price; public float speed, harm = 1, load = 1, turn = 1, size = 1, spread = 0.35f, weight = 1, mouth = 1.3f; public Color metal; }
        /// <summary>Speed is the ball's (m/s), harm what one ball does, load how long loading takes, turn how quickly she is trained,
        /// size how big her smoke and her boom are, mouth how far before the trunnions she ends (m). The ids are those of the models Ships/parts/cannon_{id} (Art/ships/parts.py).</summary>
        public static readonly List<Kind> Kinds = new List<Kind>
        {
            new Kind { id = "iron", name = "Iron nine-pounder", words = "The honest ship's gun: does everything well enough.", price = 60, speed = 88, mouth = 1.30f, weight = 1.5f, metal = new Color(0.17f, 0.18f, 0.21f) },
            new Kind { id = "bronze", name = "Long bronze", words = "Handsome, quick to load and to turn, and it throws far; its ball is a little smaller.", price = 120, speed = 100, harm = 0.85f, load = 0.8f, turn = 1.25f, spread = 0.26f, size = 0.95f, mouth = 1.55f, weight = 1.2f, metal = new Color(0.62f, 0.43f, 0.20f) },
            new Kind { id = "long", name = "Long eighteen", words = "Reaches furthest and shoots truest. Heavy, and slow to load.", price = 180, speed = 116, harm = 1.2f, load = 1.3f, turn = 0.75f, size = 1.12f, spread = 0.18f, mouth = 1.75f, weight = 2.3f, metal = new Color(0.14f, 0.15f, 0.18f) },
            new Kind { id = "carronade", name = "Carronade", words = "Short and fat: a huge ball, but only from close by.", price = 140, speed = 64, harm = 2f, load = 0.9f, turn = 1.15f, spread = 0.7f, mouth = 0.78f, weight = 1.4f, metal = new Color(0.22f, 0.23f, 0.25f) },
            new Kind { id = "swivel", name = "Swivel gun", words = "Small, on a post. Loaded in no time and turned with one hand; it pecks more than it bites.", price = 35, speed = 72, harm = 0.35f, load = 0.5f, turn = 2.2f, size = 0.55f, spread = 0.6f, mouth = 0.96f, weight = 0.3f, metal = new Color(0.66f, 0.50f, 0.24f) },
            new Kind { id = "dragon", name = "Dragon mouth", words = "Bronze, scaled and toothed. Shoots a little harder than iron and looks a great deal better.", price = 240, speed = 94, harm = 1.15f, turn = 1.1f, spread = 0.3f, mouth = 1.32f, weight = 1.4f, metal = new Color(0.60f, 0.42f, 0.20f) },
        };
        public class Load { public string id, name, words; public float speed = 1, hull = 1, sail = 1, mast = 1; public bool ball = true; }
        public static readonly List<Load> Shots = new List<Load>
        {
            new Load { id = "round", name = "round shot", words = "for the hull", hull = 1, sail = 0.7f, mast = 0.8f },
            new Load { id = "chain", name = "chain shot", words = "for sails and masts", speed = 0.86f, hull = 0.12f, sail = 2.4f, mast = 2.1f },
            new Load { id = "salute", name = "salute", words = "powder only: a boom and smoke, for greeting", ball = false },
        };
        public static Kind Of(string id) => Kinds.FirstOrDefault(k => k.id == id) ?? Kinds[0];
        public static Load Shot(string id) => Shots.FirstOrDefault(k => k.id == id) ?? Shots[0];
        /// <summary>Which way to throw something this fast from here so that it comes down on a target that moves (the lower of the two arcs). False: out of reach.</summary>
        public static bool Solve(Vector3 from, Vector3 to, Vector3 going, float speed, out Vector3 dir, out float secs)
        {
            float g = -Physics.gravity.y; dir = (to - from).normalized; secs = (to - from).magnitude / Mathf.Max(1, speed); bool can = false;
            for (int k = 0; k < 6; k++)
            {
                var d = to + going * secs - from; float x = new Vector2(d.x, d.z).magnitude, y = d.y, v2 = speed * speed, under = v2 * v2 - g * (g * x * x + 2 * y * v2); if (x < 0.5f) return false;
                can = under >= 0; float up = can ? Mathf.Atan((v2 - Mathf.Sqrt(under)) / (g * x)) : Mathf.PI / 4; var flat = new Vector3(d.x, 0, d.z) / x; dir = flat * Mathf.Cos(up) + Vector3.up * Mathf.Sin(up); secs = x / Mathf.Max(1f, speed * Mathf.Cos(up));
            }
            return can;
        }
    }

    /// <summary>The cannons of a ship: worked by hand from their place, or by the crew on an order.</summary>
    public partial class Ship
    {
        public const float ArcSide = 26f, ArcUp = 14f, ArcDown = 8f, Slide = 0.95f, PivotUp = 0.92f;      // (degrees; meters: how far she runs in, how high her barrel turns, as the models are made: Art/ships/parts.py; its mouth)
        /// <summary>One cannon, as it is just now. stage: 0 empty, 1 powder in, 2 ball in, 3 ready.</summary>
        public sealed class Gun
        {
            public ShipPlan.Cannon c; public int i, spot = -1; public string kind = "iron", shot = "round"; public byte stage = 3; public float work, yaw, pitch, wantYaw, wantPitch, open, run, puffed = -99; public bool ports, kicked, manned, crew;
            public Transform lid; public Quaternion lidRest; public GunView view; public float toldYaw, toldPitch, toldAt;
            public ShipGuns.Kind K => ShipGuns.Of(kind); public bool None => string.IsNullOrEmpty(kind); public bool Lid => !string.IsNullOrEmpty(c.port);
            public bool Ready => !None && stage == 3 && run > 0.9f && open > 0.9f; public string Side => c.side;
        }
        public readonly List<Gun> guns = new List<Gun>();
        /// <summary>The ship rocks a little, slowly, from her own guns (degrees of heel; put on here, after sailing has placed her).</summary>
        public float Shudder; float _shudderV;
        public static readonly float[] StageTakes = { 1.8f, 1.5f, 2.4f };      // (seconds for powder, ball, ram)
        public static readonly string[] StageWords = { "Powder", "Ball", "Ram" };
        const byte NGun = 30, NAim = 31, NShot = 32, NOrder = 37, NSaid = 38;

        partial void GunsMade()
        {
            for (int i = 0; i < plan.cannons.Count; i++)
            {
                var c = plan.cannons[i]; var g = new Gun { c = c, i = i, spot = spots.Count, lid = Node(c.port) }; if (g.lid != null) g.lidRest = g.lid.localRotation; if (!g.Lid) g.open = 1;
                spots.Add(new Spot { at = Vector3.zero, yaw = c.yaw }); guns.Add(g);
            }
            ShipPath.Ready(plan); GunsAgain(); PumpsMade(); ShipLoot.BoxFor(this);
        }
        partial void GunsGone() { DeckGone(); foreach (var g in guns) g.view?.Gone(); guns.Clear(); if (_sightShip == this) SightOff(); }

        /// <summary>The kinds of cannon she carries were changed: puts them as ShipLook says.</summary>
        public void GunsAgain()
        {
            foreach (var g in guns)
            {
                string kind = state.look.guns != null && state.look.guns.TryGetValue(g.c.id, out var k) ? k : state.look.cannon; if (kind == "none") kind = "";
                bool changed = kind != g.kind || g.view == null; g.kind = kind; spots[g.spot].at = g.None ? new Vector3(0, -500, 0) : StandBy(g); if (!changed) continue; g.view?.Gone(); g.view = null; if (!g.None) g.view = GunView.Make(this, g);
            }
        }
        /// <summary>Where one stands to work her: behind and to a side, on a floor.</summary>
        Vector3 StandBy(Gun g)
        {
            var at = ShipPlan.V(g.c.at); var q = Quaternion.Euler(0, g.c.yaw, 0);
            foreach (var o in new[] { new Vector3(0.62f, 0, -1.45f), new Vector3(-0.62f, 0, -1.45f), new Vector3(0, 0, -2.1f), new Vector3(0.9f, 0, -0.9f), new Vector3(-0.9f, 0, -0.9f), new Vector3(0, 0, -1.4f) })
            { var p = at + q * o; if (plan.Floor(p.x, at.y, p.z, out float y, 0.6f)) { p.y = y; return p; } }
            return at + q * new Vector3(0, 0, -1.6f);
        }

        /// <summary>How big her cannons are made: whole on a galleon, smaller on a brig.</summary>
        public float GunScale => plan.length > 40 ? 1f : 0.8f; public float SizeOf(Gun g) => g.K.size * GunScale;      // (of her smoke)
        /// <summary>The mouth of a gun that is run out, and which way it looks, in the world.</summary>
        public void Muzzle(Gun g, out Vector3 at, out Vector3 dir) { var q = Quaternion.Euler(0, g.c.yaw + g.yaw, 0) * Quaternion.Euler(-g.pitch, 0, 0); var p = ShipPlan.V(g.c.at) + Vector3.up * PivotUp * GunScale + q * Vector3.forward * (g.K.mouth * GunScale + 0.12f); at = transform.TransformPoint(p); dir = transform.TransformDirection(q * Vector3.forward); }
        /// <summary>A direction of the world as this gun's own turn and height, held within what the port lets her do. False: she can't point there.</summary>
        public bool Point(Gun g, Vector3 world, out float yaw, out float pitch)
        {
            var d = Quaternion.Inverse(Quaternion.Euler(0, g.c.yaw, 0)) * transform.InverseTransformDirection(world.normalized); float y = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, p = Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg;
            yaw = Mathf.Clamp(y, -ArcSide, ArcSide); pitch = Mathf.Clamp(p, -ArcDown, ArcUp); return Mathf.Abs(y) <= ArcSide + 0.5f && p <= ArcUp + 0.5f && p >= -ArcDown - 0.5f;
        }

        partial void GunsTick(float dt) { using (ShipCost.Took(ShipCost.Of.Guns)) GunsNow(dt); }
        void GunsNow(float dt)
        {
            Shudder = Moving.Springs.To(Shudder, 0, ref _shudderV, 0.39f, 0.5f, dt); if (Mathf.Abs(Shudder) > 0.001f) transform.rotation *= Quaternion.Euler(0, 0, -Shudder);      // (a slow roll of some two and a half seconds, back once, and still)
            ShipLoot.Hold(this, dt);
            FlagTick(); DeckTick(); ManTick(dt); if (Kitchen.Decides) CrewTick(dt);
            bool near = !NetGame.Headless && (Drone.Eye - transform.position).sqrMagnitude < 420f * 420f;
            foreach (var g in guns)
            {
                if (g.None) continue; if (g.lid == null && !g.Lid) g.open = 1;
                bool wantOut = g.ports && g.stage == 3 && !g.kicked && g.open > 0.95f; if (g.kicked && g.run <= 0.02f) g.kicked = false;
                g.run = Mathf.MoveTowards(g.run, wantOut ? 1 : 0, dt * (g.kicked ? 2.6f * Mathf.Max(0.12f, g.run) : wantOut ? 0.75f : 0.55f));
                if (g.Lid) g.open = Mathf.MoveTowards(g.open, g.ports || g.run > 0.08f ? 1 : 0, dt * 0.9f);
                float turn = 13f * g.K.turn; g.yaw = Mathf.MoveTowards(g.yaw, g.ports ? g.wantYaw : 0, turn * dt); g.pitch = Mathf.MoveTowards(g.pitch, g.ports ? g.wantPitch : 0, turn * 0.7f * dt);
                if (near) { if (g.lid != null) { float a = Mathf.SmoothStep(0, 1, g.open); g.lid.localRotation = g.lidRest * Quaternion.Euler(-98f * a, 0, 0); } g.view?.Show(g); }
            }
        }

        // ------------------------------------------------------------------ working one by hand

        /// <summary>What a companion's hands do at a gun (a person's come from the mouse).</summary>
        public class GunHand { public bool hold; public Vector3 look; public bool want; }
        public static readonly GunHand AiHand = new GunHand();
        public static Ship ManShip; public static Gun ManGun; public static Ship PumpShip;
        /// <summary>My hands are at a cannon: the mouse is hers.</summary>
        public static bool GunHas => ManGun != null || PumpShip != null;
        /// <summary>Looking along the barrel, 0..1 (eased).</summary>
        public static float Sighting; static Ship _sightShip; bool _held, _fresh;

        public Gun GunAt(int spot) { if (guns.Count == 0 || spot < guns[0].spot || spot >= guns[0].spot + guns.Count) return null; var g = guns[spot - guns[0].spot]; return g.None ? null : g; }
        static bool Free(FirstPersonController me) => me.scripted || Cursor.lockState == CursorLockMode.Locked && !me.inputCaptured && !FirstPersonController.PointerMode && !Build.BuildMode.Active && !Drone.Steering;

        /// <summary>Another pair of hands by this gun: somebody aboard who stands near and isn't at a gun of their own, or a hand of the crew.</summary>
        public float Helped(Gun g)
        {
            var at = spots[g.spot].at; int n = 0; foreach (var a in Aboard()) if (a.spot != g.spot && (a.local - at).sqrMagnitude < 2.4f * 2.4f && GunAt(a.spot) == null) n++; return n > 0 ? 1.6f : state.crew > 1 ? 1.35f : 1f;
        }

        void ManTick(float dt)
        {
            var me = Media.Radio.LocalPlayer(); var g = me != null && me.Aboard == this && me.AboardSpot >= 0 ? GunAt(me.AboardSpot) : null;
            if (ManShip == this && ManGun != g) { if (ManGun != null) { ManGun.manned = false; Tell(ManGun); } ManGun = null; ManShip = null; }
            if (g == null) { if (_sightShip == this) SightOff(); return; }
            if (ManGun != g)
            {
                ManGun = g; ManShip = this; g.manned = true; g.crew = false; _held = _fresh = true; if (!g.ports) { g.ports = true; GunSounds.Play("lid", transform.TransformPoint(ShipPlan.V(g.c.at)), 0.5f); } Tell(g);
                if (!me.aiDriven) GamesHub.Hint($"{Controls.Name("fire")}: hold to load, then fire. Hold {Controls.Name("aim")} to look along the barrel. The wheel changes the shot.", 6f);
            }
            bool free = me.aiDriven || Free(me), hold = me.aiDriven ? AiHand.hold : free && Controls.Held("fire"), press = hold && !_held; _held = hold; if (!hold) _fresh = false;
            var look = me.aiDriven ? AiHand.look : me.head != null ? me.head.forward : transform.forward; if ((free || me.aiDriven) && look.sqrMagnitude > 0.1f) Point(g, look, out g.wantYaw, out g.wantPitch);
            if (!me.aiDriven)
            {
                Sight(me, g, free && Controls.Held("aim"), dt);
                if (free && Controls.Down("paint_colour") && g.stage < 2) { int k = ShipGuns.Shots.FindIndex(s => s.id == g.shot), way = UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y < 0 ? ShipGuns.Shots.Count - 1 : 1; g.shot = ShipGuns.Shots[(k + way) % ShipGuns.Shots.Count].id; Tell(g); GamesHub.Hint($"{PaintGuns.Cap(ShipGuns.Shot(g.shot).name)}: {ShipGuns.Shot(g.shot).words}", 2.5f); }
                else if (free && Controls.Down("paint_colour") && g.stage >= 2) GamesHub.Hint($"There is {ShipGuns.Shot(g.shot).name} in her already. Fire it first.", 2.2f);
            }
            if (g.stage < 3) { if (hold && !_fresh) LoadBy(g, dt * Helped(g)); }
            else if (press) { if (!g.Ready) { if (!me.aiDriven) GamesHub.Hint("She is still running out", 1.4f); } else { Fire(g, me.aiDriven, out string why); if (why != null && !me.aiDriven) GamesHub.Hint(why, 3f); _fresh = true; } }
            if (Time.time > g.toldAt && (Mathf.Abs(g.wantYaw - g.toldYaw) > 0.4f || Mathf.Abs(g.wantPitch - g.toldPitch) > 0.3f))
            { g.toldAt = Time.time + 0.2f; g.toldYaw = g.wantYaw; g.toldPitch = g.wantPitch; Say(NAim, key, w => { w.Put((byte)g.i); w.Put((short)(g.wantYaw * 100)); w.Put((short)(g.wantPitch * 100)); }); }
        }

        /// <summary>Some of the work of loading done; at the end of each step the next one asks for a fresh hold.</summary>
        void LoadBy(Gun g, float secs)
        {
            if (g.work <= 0) GunSounds.Play(g.stage == 0 ? "powder" : g.stage == 1 ? "ball" : "ram", transform.TransformPoint(ShipPlan.V(g.c.at)), 0.55f);
            g.work += secs / (StageTakes[g.stage] * g.K.load); if (g.work < 1) return; g.work = 0; g.stage++; if (g.shot == "salute" && g.stage == 1) g.stage = 2; _fresh = true;
            if (g.stage == 3) GunSounds.Play("runout", transform.TransformPoint(ShipPlan.V(g.c.at)), 0.6f); Tell(g);
        }

        static void SightOff() { Sighting = 0; _sightShip = null; var me = Media.Radio.LocalPlayer(); if (me != null) me.AimView(false); FirstPersonController.LookScale = 1f; }
        void Sight(FirstPersonController me, Gun g, bool on, float dt)
        {
            if (on && _sightShip != this) { _sightShip = this; me.AimView(true); FirstPersonController.LookScale = 0.55f; }
            Sighting = Mathf.MoveTowards(Sighting, on ? 1 : 0, dt * 2.2f); if (!on && Sighting <= 0 && _sightShip == this) SightOff();
        }
        /// <summary>After everybody has moved: my eyes go to the gun's own line while I look along her.</summary>
        public static void SightLate()
        {
            var me = Media.Radio.LocalPlayer(); if (Sighting <= 0 || _sightShip == null || ManGun == null || me == null || me.head == null || me.Cine) return; var g = ManGun;
            var q = _sightShip.transform.rotation * Quaternion.Euler(0, g.c.yaw + g.yaw, 0) * Quaternion.Euler(-g.pitch, 0, 0); var at = _sightShip.transform.TransformPoint(ShipPlan.V(g.c.at) + Vector3.up * PivotUp * _sightShip.GunScale) + q * new Vector3(0, 0.34f, Mathf.Max(0.55f, g.K.mouth - 0.5f)) * _sightShip.GunScale;
            me.head.position = Vector3.Lerp(me.head.position, at, Mathf.SmoothStep(0, 1, Sighting));
        }

        // ------------------------------------------------------------------ firing

        static int _shots; static uint NewShot() { var n = NetGame.Instance; return ((uint)(n != null && n.InRoom ? n.MyId : 0) << 24) | (uint)(++_shots & 0xffffff); }
        /// <summary>Lets a gun off that is ready (by whoever's game works her). why: why not, in words.</summary>
        public bool Fire(Gun g, bool rough, out string why, float scatter = 0)
        {
            why = null; if (g.None || g.stage != 3) { why = "She isn't loaded."; return false; } if (Sinking) { why = "The ship is going down."; return false; }
            var load = ShipGuns.Shot(g.shot); if (load.ball && ShipFights.InHarbor(this)) { why = "No shooting in a harbor. Only a salute: change the shot with the wheel before you load."; if (rough || g.crew) return false; return false; }
            Muzzle(g, out var at, out var dir); float s = g.K.spread + scatter; if (s > 0) { var r = UnityEngine.Random.insideUnitCircle * s; dir = Quaternion.AngleAxis(r.x, transform.up) * Quaternion.AngleAxis(r.y, Vector3.Cross(dir, Vector3.up).normalized) * dir; }
            var vel = dir * (g.K.speed * load.speed) + Velocity; uint id = NewShot(); string shot = g.shot, kind = g.kind;
            Say(NShot, key, w => { w.Put((byte)g.i); w.Put(id); w.Put(shot); w.Put(kind); w.Put(at.x); w.Put(at.y); w.Put(at.z); w.Put(vel.x); w.Put(vel.y); w.Put(vel.z); });
            ShipShot.Launch(id, this, g, shot, kind, at, vel, true); return true;
        }
        /// <summary>What everybody sees and hears of a shot, in every game: she kicks back, smoke, a boom, the ship leans a little.</summary>
        public void Went(Gun g, Vector3 at, Vector3 dir)
        {
            g.stage = 0; g.work = 0; g.kicked = true; g.run = 1; g.puffed = Time.time; float side = Vector3.Dot(dir, transform.right); _shudderV -= side * 0.32f * g.K.weight * Mathf.Clamp(18000f / 50f / Mathf.Max(60f, plan.length * plan.beam), 0.4f, 2.2f);
            ShipSmoke.Cannon(at, dir, Velocity, SizeOf(g)); GunSounds.Boom(at, SizeOf(g) * (g.kind == "carronade" ? 1.15f : 1f));
        }

        static string Side(string s) => s == "port" ? "left side" : s == "starboard" ? "right side" : s == "bow" ? "front" : s == "stern" ? "back" : s;
        void Tell(Gun g) => Say(NGun, key, w => { w.Put((byte)g.i); w.Put(g.stage); w.Put(g.shot); w.Put(g.ports); w.Put(g.manned); });
        public void TellGuns() { foreach (var g in guns) if (!g.None) Tell(g); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void GunEars()
        {
            Ears[NGun] = (from, k, r) => { int i = r.GetByte(); byte st = r.GetByte(); string sh = r.GetString(20); bool p = r.GetBool(), m = r.GetBool(); var s = Of(k); if (s == null || i >= s.guns.Count) return; var g = s.guns[i]; if (ManGun == g) return; if (g.ports != p) GunSounds.Play("lid", s.transform.TransformPoint(ShipPlan.V(g.c.at)), 0.4f); g.stage = (byte)Mathf.Min((int)st, 3); g.work = 0; g.shot = ShipGuns.Shot(sh).id; g.ports = p; g.manned = m; };
            Ears[NAim] = (from, k, r) => { int i = r.GetByte(); float y = r.GetShort() / 100f, p = r.GetShort() / 100f; var s = Of(k); if (s == null || i >= s.guns.Count || ManGun == s.guns[i]) return; s.guns[i].wantYaw = Mathf.Clamp(y, -ArcSide, ArcSide); s.guns[i].wantPitch = Mathf.Clamp(p, -ArcDown, ArcUp); };
            Ears[NShot] = (from, k, r) =>
            {
                int i = r.GetByte(); uint id = r.GetUInt(); string shot = r.GetString(20), kind = r.GetString(20); var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); var vel = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); var s = Of(k);
                if (s == null || i >= s.guns.Count || float.IsNaN(at.sqrMagnitude + vel.sqrMagnitude) || vel.sqrMagnitude > 250f * 250f || (at - s.transform.position).sqrMagnitude > 150f * 150f) return; ShipShot.Launch(id, s, s.guns[i], ShipGuns.Shot(shot).id, ShipGuns.Of(kind).id, at, vel, false, from);
            };
            Ears[NOrder] = (from, k, r) => { string what = r.GetString(24), arg = r.GetString(60); var s = Of(k); if (s == null || !Kitchen.Decides || !ShipFights.AboardOrOwner(from, s)) return; string a = s.Ordered(what, arg); if (a != null) Say(NSaid, k, w => { w.Put(from); w.Put(a); }); };
            Ears[NSaid] = (from, k, r) => { byte to = r.GetByte(); string a = r.GetString(200); var n = NetGame.Instance; var me = Media.Radio.LocalPlayer(); if (me != null && (to == 255 ? me.Aboard is Ship u && u.key == k : n != null && n.MyId == to)) ShipFights.Words(a); };
        }

        // ------------------------------------------------------------------ the crew at the guns (the host's game)

        /// <summary>How many hands of the crew are at what: patching and pumping on order, the rest at the guns.</summary>
        public int HandsPatch, HandsPump; public int HandsGuns => Mathf.Max(0, state.crew - HandsPatch - HandsPump);
        sealed class Volley { public List<Gun> guns; public Ship at; public float next, scatter, until; }
        Volley _volley; public bool Firing => _volley != null; public string CrewShot = "round"; float _portsTill;

        partial void GunsOrder(string what, string arg, ref string answer)
        {
            if (answer != null || !IsMine(what, arg)) return;
            if (!Kitchen.Decides) { Say(NOrder, key, w => { w.Put(what); w.Put(arg ?? ""); }); answer = ""; return; }      // (the host's game answers in a moment)
            answer = Ordered(what, arg ?? "");
        }
        static bool IsMine(string what, string arg) => what == "fire" || what == "hold" && arg != null && arg.StartsWith("fire") || what == "load" || what == "patch" || what == "pump" || what == "ports" || what == "flag" || what == "grapple" || what == "plunder" || what == "cast";
        /// <summary>One line to the crew as the captain says it ("fire port", "patch"), wherever this game stands.</summary>
        public string GunOrder(string line) { line = (line ?? "").Trim().ToLowerInvariant(); int sp = line.IndexOf(' '); string answer = null; GunsOrder(sp < 0 ? line : line.Substring(0, sp), sp < 0 ? "" : line.Substring(sp + 1), ref answer); return answer; }

        /// <summary>An order carried out, in the game that decides. What the crew answers.</summary>
        string Ordered(string what, string arg)
        {
            string none = "There's no hired crew aboard to do it. Hire hands at a shipyard, or do it yourself.";
            switch (what)
            {
                case "fire": { if (state.crew < 1) return none; string side = arg.StartsWith("star") ? "starboard" : arg.StartsWith("bow") || arg.StartsWith("for") ? "bow" : arg.StartsWith("stern") || arg.StartsWith("aft") ? "stern" : "port"; int n = Broadside(side, ShipFights.Target(this, side), 0.5f, out string why); return n > 0 ? $"{PaintGuns.Cap(side)} guns: {n} firing, one after another." : why; }
                case "hold": _volley = null; return "Holding fire.";
                case "load": { var s = ShipGuns.Shots.FirstOrDefault(q => arg.StartsWith(q.id)); if (s == null) return "Load what? Round, chain or salute."; CrewShot = s.id; foreach (var g in guns) if (!g.None && !g.manned && g.stage < 2) { g.shot = s.id; Tell(g); } return state.crew < 1 ? none : $"{PaintGuns.Cap(s.name)} it is, from the next loading on."; }
                case "ports": { bool on = arg.StartsWith("open"); foreach (var g in guns) if (!g.None && !g.manned && g.ports != on) { g.ports = on; Tell(g); } _portsTill = on ? Time.time + 600 : 0; GunSounds.Play("lid", transform.position, 0.6f); return on ? "Gun ports open." : "Gun ports shut."; }
                case "patch": if (state.crew < 1) return none; if (state.holes.Count == 0) return "There's no hole to patch."; HandsPatch = Mathf.Min(state.crew, Mathf.Max(2, state.crew / 2)); HarmChanged(); return $"{HandsPatch} hands with planks to the holes.";
                case "pump": if (state.crew < 1) return none; if (state.water < 0.005f) return "There's no water in her to pump."; HandsPump = Mathf.Clamp(state.crew - HandsPatch, 1, 6); HarmChanged(); return $"{HandsPump} hands to the pumps.";
                case "flag": { bool black = arg.StartsWith("black"); if (state.blackFlag == black) return black ? "The black flag is up already." : "Your own flag is up already."; if (black && Merchant) return null; state.blackFlag = black; HarmChanged(); return black ? "Up goes the black flag. From now on ships that fly it may fire on you, and you on them." : $"The black flag comes down. In {FlagDown:0} seconds nobody may fire on you any more."; }
                case "grapple": return ShipLoot.Grapple(this);
                case "plunder": return ShipLoot.Plunder(this);
                case "cast": return ShipLoot.CastOff(this) ?? "She isn't held by anything.";
            }
            return null;
        }

        /// <summary>The guns of one side, one after another. How many will fire (0: why not). In the game that decides.</summary>
        public int Broadside(string side, Ship at, float scatter, out string why)
        {
            why = null; if (_volley != null) { why = "The guns are firing already."; return 0; } if (Sinking) { why = "The ship is going down."; return 0; }
            var l = guns.Where(g => !g.None && !g.manned && g.stage == 3 && g.Side == side).OrderByDescending(g => g.c.at[2]).ToList(); if (l.Any(g => ShipGuns.Shot(g.shot).ball) && ShipFights.InHarbor(this)) { why = "No shooting in a harbor, Captain. Have salutes loaded if you want to greet somebody."; return 0; }
            if (l.Count == 0) { why = guns.Any(g => !g.None && g.Side == side) ? $"The guns on the {Side(side)} are still being loaded." : $"There are no guns on the {Side(side)}."; return 0; }
            foreach (var g in l) { g.crew = true; if (!g.ports) { g.ports = true; Tell(g); } } GunSounds.Play("lid", transform.position, 0.7f);
            _volley = new Volley { guns = l, at = at, scatter = scatter, until = Time.time + 9f + l.Count * Ripple }; _portsTill = Time.time + 90; return l.Count;
        }
        public const float Ripple = 0.4f;
        void CrewTick(float dt)
        {
            if (state.crew < 1 || Sinking) { _volley = null; return; }
            var v = _volley;
            if (v != null)
            {
                bool shot = false; for (int i = 0; i < v.guns.Count; i++)
                {
                    var g = v.guns[i]; if (g.manned || g.stage != 3) { v.guns.RemoveAt(i--); continue; } var flat = transform.TransformDirection(Quaternion.Euler(0, g.c.yaw, 0) * Vector3.forward); flat.y = 0; Point(g, flat.normalized + Vector3.up * 0.045f, out float yaw, out float pitch); bool can = true;      // (with nothing to aim at: level over the sea, however she leans)
                    if (v.at != null && !v.at.Sinking) { Muzzle(g, out var m, out _); var k = ShipGuns.Shot(g.shot); can = ShipGuns.Solve(m, v.at.AimSpot(i, k), v.at.Velocity - Velocity, g.K.speed * k.speed, out var d, out _); can &= Point(g, d, out yaw, out pitch); }
                    g.wantYaw = yaw; g.wantPitch = Mathf.Clamp(pitch, -ArcDown, ArcUp); if (shot || !can || !g.Ready || Time.time < v.next || Mathf.Abs(g.yaw - g.wantYaw) > 0.6f || Mathf.Abs(g.pitch - g.wantPitch) > 0.5f) continue;
                    if (v.at != null && !Merchant && !ShipFights.Fair(this, v.at) && ShipGuns.Shot(g.shot).ball) { v.guns.Clear(); break; }
                    if (Fire(g, true, out _, v.scatter)) { v.next = Time.time + Ripple; shot = true; v.guns.RemoveAt(i--); }
                }
                if (v.guns.Count == 0 || Time.time > v.until) { if (v.guns.Count > 0 && !Merchant) SayAboard($"{v.guns.Count} guns couldn't turn far enough to hit her."); _volley = null; }
            }
            else if (_portsTill > 0 && Time.time > _portsTill) { _portsTill = 0; foreach (var g in guns) if (g.ports && !g.manned && !g.None) { g.ports = false; Tell(g); } }
            // loading: two hands a gun, as many guns at once as there are hands
            int teams = Mathf.Max(HandsGuns > 0 ? 1 : 0, HandsGuns / 2); foreach (var g in guns)
            {
                if (teams <= 0) break; if (g.None || g.manned || g.stage == 3) continue; teams--; if (g.stage == 0) g.shot = CrewShot;
                g.work += dt / (StageTakes[g.stage] * g.K.load * 1.9f); if (g.work >= 1) { g.work = 0; g.stage++; if (g.shot == "salute" && g.stage == 1) g.stage = 2; Tell(g); }
            }
        }
        /// <summary>Something said to everybody who is aboard (the host's game tells).</summary>
        public void SayAboard(string words) { var me = Media.Radio.LocalPlayer(); if (me != null && me.Aboard == this) ShipFights.Words(words); Say(NSaid, key, w => { w.Put((byte)255); w.Put(words); }); }

        // ------------------------------------------------------------------ the black flag

        public const float FlagUp = 5f, FlagDown = 45f; bool _flagWas, _flagSet; float _flagAt; bool _flagNow;
        /// <summary>Whether she counts as flying the black flag: a little after it went up, and still a while after it came down.</summary>
        public bool BlackNow => _flagNow;
        void FlagTick()
        {
            if (!_flagSet) { _flagSet = true; _flagWas = _flagNow = state.blackFlag; return; }
            if (state.blackFlag != _flagWas) { _flagWas = state.blackFlag; _flagAt = Time.time + (_flagWas ? FlagUp : FlagDown); }
            if (_flagNow != _flagWas && Time.time >= _flagAt) { _flagNow = _flagWas; if (!_flagNow && Under == this) ShipFights.Words("Your black flag is down and counts no more: nobody may fire on you, nor you on them."); }
        }
        public void FlagForTest() { _flagNow = _flagWas = state.blackFlag; _flagSet = true; }
        /// <summary>For a test: how long till the flag counts as it hangs (s).</summary>
        public float FlagLeft => _flagNow == state.blackFlag ? 0 : Mathf.Max(0, _flagAt - Time.time);
    }
}
