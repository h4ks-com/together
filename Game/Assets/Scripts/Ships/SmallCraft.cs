using System;
using System.Collections.Generic;
using LiteNetLib.Utils;
using Together.Avatars;
using Together.Cooking;
using Together.Fly;
using Together.Media;
using Together.Moving;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>A speedboat or a waterbike that lives in a ship's pool: in and out by the gate, rides along, and goes anywhere there is water enough. (The rowing boat is Town/RowBoat.cs.)</summary>
    [DefaultExecutionOrder(-190)]      // (after the ship it may be lying in)
    public class SmallCraft : Craft
    {
        /// <summary>What a model says of itself, if it does (Resources/Ships/small_marks.json, by Art/ships/small.py).</summary>
        public class Marks { public float length, beam, draft; public class Seat { public float[] at; public float yaw; public bool helm; } public List<Seat> seats; public List<float[]> grips; }
        sealed class Kind { public string id, name; public float length, beam, draft, most, back, gain, turn, grip; public bool pedals; public Vector3[] seats; }
        /// <summary>The swan pedal boat of the builder's town things, by its id there.</summary>
        public const string Swan = "shore_pedalo_swan";
        static readonly Kind[] Kinds =
        {
            new Kind { id = "speedboat", name = "speedboat", length = 4.2f, beam = 1.76f, draft = 0.35f, most = 13f, back = 2.6f, gain = 3.2f, turn = 52, grip = 5.5f, seats = new[] { new Vector3(0.42f, 0.36f, -0.25f), new Vector3(-0.42f, 0.36f, -0.25f), new Vector3(0.42f, 0.36f, -1.35f), new Vector3(-0.42f, 0.36f, -1.35f) } },
            new Kind { id = "waterbike", name = "waterbike", length = 3.05f, beam = 1.33f, draft = 0.15f, most = 3.4f, back = 1.1f, gain = 1.1f, turn = 60, grip = 1.6f, pedals = true, seats = new[] { new Vector3(0, 1.27f, -0.28f) } },
            // the builder's own swan, set down in the pool: two sit in it, side by side, and pedal
            new Kind { id = Swan, name = "swan boat", length = 2.65f, beam = 1.39f, draft = 0.16f, most = 2.8f, back = 0.9f, gain = 0.9f, turn = 50, grip = 1.6f, pedals = true, seats = new[] { new Vector3(-0.244f, 0.23f, -0.2f), new Vector3(0.244f, 0.23f, -0.2f) } },
        };
        /// <summary>What a shipyard asks for one; it takes the old one back for half.</summary>
        public static float Price(string kind) => kind == "speedboat" ? 140 : 45;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AtTheYard() => ShipAsk.On["boat"] = (who, from, a) =>
        {
            var s = ShipBook.Of(a.S("ship")); var h = ShipHarbor.Of(a.S("harbor")); string kind = a.S("what"); if (h == null || !h.shipyard) return (false, "There's no shipyard here."); string not = ShipTrade.NotHere(s, h, who); if (not != null) return (false, not); if (!Known(kind) || kind == Swan) return (false, "The yard doesn't have that."); if (Ship.Of(s.key)?.PutIn is string put) return (false, $"There is a {Array.Find(Kinds, k => k.id == put).name} in her pool already. Take it out with the build menu first.");
            if (s.boat == kind) return (false, $"She has a {kind} already."); var ship = Ship.Of(s.key); if (ship != null && !ship.HasPool) return (false, "She has no boat pool."); if (ship != null && ship.Boat != null && !ship.Boat.docked) return (false, $"Bring the {ship.Boat.label} into the pool first.");
            float back = string.IsNullOrEmpty(s.boat) ? 0 : Price(s.boat) / 2, cost = Price(kind) - back; if (cost > 0 && !Wallet.Spend(who, cost, "a " + kind)) return (false, $"That comes to {Food.Money(cost)}, and that is more than you have."); if (cost < 0) Wallet.Earn(who, -cost, "a " + s.boat + " given back"); s.boat = kind; ShipBook.Changed(s);
            return (true, $"The {kind} lies in her pool." + (cost < 0 ? $" You get {Food.Money(-cost)} back." : ""));
        };
        public static bool Known(string kind) => Array.Exists(Kinds, k => k.id == kind);
        public static IEnumerable<string> AllKinds { get { foreach (var k in Kinds) if (k.id != Swan) yield return k.id; } }
        public static readonly List<SmallCraft> All = new List<SmallCraft>();

        public string kind; public Ship home; /// <summary>In the pool, going where the ship goes.</summary>
        public bool docked = true; /// <summary>On its way in or out by the gate.</summary>
        public bool Between => _glide != 0; bool _hinted; float _hintAt; int _glide; float _slide; bool _away;
        Kind _k; Marks _m; float _v, _yaw, _turn, _wantYaw, _crank, _askAt, _toldAt, _vWas, _acc, _netTurn, _weighAt, _low, _side; Floats _lies; Spring _lean, _nose, _steer; Vector3 _netV; Vector3 _want; bool _heard; Transform _model, _pedL, _pedR, _crankT, _bar, _wheel, _prop, _helmPart; Quaternion _helmRest, _barRest, _wheelRest, _propRest, _crankRest, _plRest; AudioSource _engine, _wash; ShipWake _wake; readonly AvatarBody.RidingPose _pose = new AvatarBody.RidingPose(); AvatarBody _posed; float _wide, _long;

        public static SmallCraft Make(Ship home, string kind)
        {
            var go = new GameObject("Small craft " + home.key); go.transform.SetParent(home.transform.parent, false); var c = go.AddComponent<SmallCraft>(); c.home = home; c.kind = kind; c.Set(); return c;
        }
        void Set()
        {
            _k = Array.Find(Kinds, q => q.id == kind); label = _k.name; helmFirst = true; var t = Resources.Load<TextAsset>("Ships/small_marks"); if (t != null) try { _m = Newtonsoft.Json.Linq.JObject.Parse(t.text)[kind]?.ToObject<Marks>(); } catch (Exception e) { Debug.LogWarning("[Ships] small_marks, " + kind + ": " + e.Message); }
            _long = _m != null && _m.length > 0.5f ? _m.length : _k.length; _wide = _m != null && _m.beam > 0.3f ? _m.beam : _k.beam; floor = _k.pedals ? 0.12f : 0.02f; deck = new Rect(-_wide * 0.22f, -_long * 0.28f, _wide * 0.44f, _long * 0.5f);
            if (_m?.seats != null && _m.seats.Count > 0) { bool any = _m.seats.Exists(s => s.helm); for (int i = 0; i < _m.seats.Count; i++) { var s = _m.seats[i]; spots.Add(new Spot { at = ShipPlan.V(s.at), yaw = s.yaw, seat = true, helm = any ? s.helm : i == 0 }); } int h = spots.FindIndex(s => s.helm); if (h > 0) { var s = spots[h]; spots.RemoveAt(h); spots.Insert(0, s); } }
            else for (int i = 0; i < _k.seats.Length; i++) spots.Add(new Spot { at = _k.seats[i], seat = true, helm = i == 0 });
            var box = gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(0, 0.28f, 0); box.size = new Vector3(_wide * 0.9f, 0.7f, _long * 0.92f);
            var pre = Town.Town.Blind || NetGame.Headless ? null : kind == Swan ? Bird() : ShipSmall.Model(kind); if (pre != null)
            {
                _model = pre.transform; _model.SetParent(transform, false); _model.localPosition = kind == Swan ? new Vector3(0, -_k.draft, 0) : Vector3.zero; _model.localRotation = Quaternion.identity; ShipDress.Own(pre); Transform N(params string[] names) { foreach (var q in _model.GetComponentsInChildren<Transform>(true)) foreach (var n in names) if (q.name == n) return q; return null; }
                _crankT = N("crank", "pedals"); _pedL = N("pedal_l", "pedal_left"); _pedR = N("pedal_r", "pedal_right"); _bar = N("handlebar"); _wheel = N("wheel"); _prop = N("propeller"); _helmPart = N("motor", "rudder"); if (_helmPart) _helmRest = _helmPart.localRotation; if (_bar) _barRest = _bar.localRotation; if (_wheel) _wheelRest = _wheel.localRotation; if (_prop) _propRest = _prop.localRotation; if (_crankT) _crankRest = _crankT.localRotation; if (_pedL) _plRest = _pedL.localRotation;
                _wake = new ShipWake(home.key + ":boat", transform.parent, _long, _wide);
            }
            if (!NetGame.Headless && !Application.isBatchMode) { AudioSource S(AudioClip c, float reach) { var a = gameObject.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.spatialBlend = 1; a.minDistance = 2; a.maxDistance = reach; a.rolloffMode = AudioRolloffMode.Linear; a.volume = 0; a.playOnAwake = false; return a; } _wash = S(World.LandSounds.Recorded("wash"), 30); if (!_k.pedals) _engine = S(ShipSounds.Motor(), 110); }
            All.Add(this); Register(home.key + ":boat"); Lie(0);
        }
        static GameObject Bird() { var p = Resources.Load<GameObject>("Catalogue/" + Swan); if (p == null) return null; var go = Instantiate(p); go.name = Swan; foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c); return go; }
        protected override void OnDestroy() { Unpose(); _wake?.Gone(); All.Remove(this); base.OnDestroy(); }

        // ------------------------------------------------------------------ getting in and out

        public override int First(Vector3 from) { int best = -1; float bd = 1e9f; var l = transform.InverseTransformPoint(from); for (int i = 1; i < spots.Count; i++) if (!Taken(i)) { float d = (spots[i].at - l).sqrMagnitude; if (d < bd) { bd = d; best = i; } } return best; }
        public override string NotIn() { for (int i = 0; i < spots.Count; i++) if (!Taken(i)) return base.NotIn(); return $"The {label} is full."; }
        public override string NotOff() => _v > 3 ? $"The {label} is going too fast to step off. {Key("jump")} jumps." : null;
        public override string Word(FirstPersonController me) => me.Aboard != null ? null : me.Swimming ? "climb in" : "get in";
        public override string Help(bool helm) => helm ? docked ? $"{Key("forward")} or {Key("back")} takes the {label} out by the gate." : _k.pedals ? $"{Key("forward")} pedals, {Key("run")} harder, {Key("left")} and {Key("right")} turn, {Key("back")} pedals back. Come up behind the ship to bring it in. {Key("use")} lets go." : $"{Key("forward")} gives gas, {Key("run")} all of it, {Key("left")} and {Key("right")} turn, {Key("back")} slows and backs. Come up slowly behind the ship to bring it in. {Key("use")} lets go of the wheel." : $"{Key("use")} gets out; looking at the driver's seat, it takes it.";
        public override string Whereabouts() => docked ? $"in the pool of the {home.label}" : Mathf.Abs(_v) > 0.3f ? "going along over the water" : "lying still on the water";
        protected override float Reach => 1.2f;
        /// <summary>In the pool one steps out into the ship.</summary>
        public override bool UseIn(FirstPersonController me)
        {
            if (!docked || home == null || me.AboardSpot >= 0) return false; var look = me.head != null ? me.head.forward : me.transform.forward; for (int i = 0; i < spots.Count; i++) if (!Taken(i) && Vector3.Dot((ToWorld(spots[i].at) + Vector3.up * 0.1f - me.EyePoint).normalized, look) > 0.92f) return false;      // (looking down at a free seat: that is where one wants to go; over it: out)
            me.StepOver(home, home.PoolSide(home.ToLocal(me.transform.position + look))); return true;
        }

        // ------------------------------------------------------------------ in the pool, and through the gate

        void Lie(float dt)
        {
            float s = Mathf.SmoothStep(0, 1, _slide); var l = Vector3.Lerp(home.PoolIn + Vector3.forward * (_k.pedals ? 0 : 0.12f), home.PoolOut, Mathf.Clamp01(s / 0.85f)); float turned = 100f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.72f, 1f, _slide)); var p = home.ToWorld(l); if (s > 0.3f) p.y = Mathf.Lerp(p.y, Top(p), Mathf.InverseLerp(0.3f, 0.6f, s)); _yaw = Mathf.Repeat(home.Yaw + turned, 360); transform.SetPositionAndRotation(p, Quaternion.Euler(0, _yaw, 0) * Quaternion.Euler(-home.Pitch * (1 - s), 0, -home.Heel * (1 - s) * 0.4f)); _v = 0; _turn = 0;
        }
        static float Top(Vector3 p) { float calm = World.BigWater.One != null ? World.BigWater.One.Calm(p.x, p.z) : 1; return Ship.World_Sea + World.Water.Swell(p, Town.Town.Swell * calm); }

        void Drive(float dt)
        {
            var me = Radio.LocalPlayer(); bool on = me != null && me.Aboard == this && me.AtHelm; float ahead = 0, side = 0; bool run = Fast; if (on) { ahead = Keys.y; side = Keys.x; if (me.aiDriven && Want.sqrMagnitude > 0.01f) { float off = Mathf.DeltaAngle(_yaw, Quaternion.LookRotation(Want).eulerAngles.y); side = Mathf.Clamp(off / 25f, -1, 1); ahead = Mathf.Abs(off) < 70 ? Want.magnitude : 0.35f; } }
            if (on && !_hinted && !me.aiDriven && Time.unscaledTime > _hintAt) { _hintAt = Time.unscaledTime + 3; _hinted = UI.Hints.Once("ship-boat", $"The {label}", docked ? $"{UI.Hints.K("forward")} opens the gate and takes you out; the ship has to go slowly or lie still. Come back slowly up to her stern and it goes in by itself." : $"{UI.Hints.K("left")} and {UI.Hints.K("right")} steer, {UI.Hints.K("run")} goes faster. Come back slowly up to the ship's stern and it goes in by itself.", "shipboat"); }
            if (docked)
            {
                if (!on || Mathf.Abs(ahead) < 0.1f) return; string no = home.Flying ? "Not up here in the air." : Mathf.Abs(home.Speed) > 3.2f ? "She is going too fast to put the boat out." : null; if (no != null) { Once(me, no); return; }
                if (!home.GateOpen) { if (Time.time > _askAt) { _askAt = Time.time + 2.5f; home.Order("gate", "open"); Once(me, "The gate is opening."); } } else if (home.GateAt > 0.92f) { docked = false; _glide = 1; _away = false; } return;
            }
            if (_glide != 0)
            {
                _slide = Mathf.MoveTowards(_slide, _glide > 0 ? 1 : 0, dt * (_glide > 0 ? 0.20f : 0.17f)); if (home.GateAt < 0.85f && _glide > 0 && _slide < 0.5f) _slide = Mathf.Max(0, _slide - dt * 0.2f); if (_glide > 0 && _slide >= 1) _glide = 0; else if (_glide < 0 && _slide <= 0) { _glide = 0; docked = true; home.Order("gate", "shut"); if (on) Tell(me, $"The {label} is in the pool. {Key("use")} lets go, and again steps out into the ship."); } Lie(dt); return;
            }
            // home again: slowly up behind her, and the gate and the rest are seen to
            var o = home.ToWorld(home.PoolOut); var d = o - transform.position; d.y = 0; float l = d.magnitude; if (l > 13) _away = true;
            if (!on) { if (l > 700 && !Somebody()) { docked = true; _slide = 0; return; } }      // (left far behind: somebody brings it back to her)
            else if (_away && l < 24 && home.High < 0.5f && Mathf.Abs(home.Speed) < 2.2f) { if (!home.GateOpen && l < 18 && Time.time > _askAt) { _askAt = Time.time + 3; home.Order("gate", "open"); Once(me, "The gate is opening. In you go, slowly."); } if (l < 4.5f && home.GateAt > 0.8f && Mathf.Abs(_v) < 6) { _glide = -1; _slide = 1; _enter = transform.position; _enterYaw = _yaw; _ease = 1; return; } }
            float top = ahead > 0 ? (_k.pedals ? run ? _k.most : _k.most * 0.65f : run ? _k.most : _k.most * 0.55f) : _k.back; CraftModel.Step(dt, ref _v, ref _turn, ahead, side, top, _k.gain, _k.turn, _k.grip); if (_v == 0 && _turn == 0) return;
            float yaw = _yaw + _turn * dt; var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var to = transform.position + f * _v * dt; if (Fits(to, yaw)) { _yaw = yaw; transform.position = to; } else if (Fits(to, _yaw)) { transform.position = to; _turn = 0; } else if (Fits(transform.position, yaw)) { _yaw = yaw; _v *= Mathf.Exp(-8 * dt); } else if (!Fits(transform.position, _yaw)) transform.position += (Free() ?? f * Mathf.Clamp(_v, -1, 1)) * dt; else { _v *= -0.2f; _turn *= -0.3f; }
        }
        Vector3 _enter; float _enterYaw, _ease;
        Vector3? Free() { for (int r = 1; r <= 3; r++) for (int i = 0; i < 12; i++) { var d = Quaternion.Euler(0, i * 30, 0) * Vector3.forward; if (Fits(transform.position + d * r, _yaw)) return d; } return null; }
        bool Somebody() { foreach (var a in Aboard()) return true; return false; }
        void Once(FirstPersonController me, string s) { if (Time.time < _toldAt) return; _toldAt = Time.time + 5; Tell(me, s); }
        static readonly Collider[] Touch = new Collider[24];
        bool Fits(Vector3 at, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0); float L = _long * 0.42f, W = _wide * 0.42f; for (int i = 0; i < 4; i++) { var p = at + q * new Vector3(i == 2 ? W : i == 3 ? -W : 0, 0, i == 0 ? L : i == 1 ? -L : 0); if (!World.Water.Over(new Vector3(p.x, Ship.World_Sea + 0.3f, p.z), out float top, out float bed) || top - bed < _k.draft + 0.25f) return false; }
            int n = Physics.OverlapBoxNonAlloc(at + Vector3.up * 0.7f, new Vector3(W, 0.4f, L), Touch, q, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (!Own(Touch[i])) return false; return true;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("small boats");
            if (home == null) { Destroy(gameObject); return; } float dt = Mathf.Min(Time.deltaTime, 0.05f); var was = transform.position;
            if (Mine) { _heard = false; _netV = Quaternion.Euler(0, _yaw, 0) * Vector3.forward * _v; _netTurn = _turn; Drive(dt); if (docked) { _slide = 0; Lie(dt); } Share(); }
            else if (docked || _glide != 0) { if (_glide != 0) _slide = Mathf.Clamp01(_slide + _glide * dt * 0.18f); else _slide = 0; Lie(dt); }
            else if (_heard) { _want += Quaternion.Euler(0, _wantYaw, 0) * Vector3.forward * _v * dt; _wantYaw += _turn * dt; var p = transform.position; _want.y = p.y; var go = Quaternion.Euler(0, _wantYaw, 0) * Vector3.forward * _v; if ((p - _want).sqrMagnitude > 625) { transform.position = _want; _yaw = _wantYaw; _netV = go; _netTurn = _turn; } else { transform.position = Springing(p, go, dt); _yaw = Follow.ToAngle(_yaw, _wantYaw, _turn, ref _netTurn, 1f, 0.9f, dt); } }
            bool free = !docked && _glide == 0; if (free) Lies(dt); else { _lies.Forget(); _lean.Set(0); _nose.Set(0); _acc = 0; _vWas = 0; _steer.To(0, 1.5f, 0.8f, dt); }
            if (_ease > 0) { _ease = Mathf.Max(0, _ease - dt / 1.6f); float k = Mathf.SmoothStep(0, 1, _ease); transform.SetPositionAndRotation(Vector3.Lerp(transform.position, _enter, k), Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, _enterYaw, 0), k)); }
            var vel = (transform.position - was) / Mathf.Max(Time.deltaTime, 1e-4f); Velocity = vel.sqrMagnitude > 2500 ? Vector3.zero : vel; Looks(dt, free);
        }

        Vector3 Springing(Vector3 p, Vector3 go, float dt) => Follow.To(p, _want, go, ref _netV, 1f, 0.9f, dt);

        /// <summary>How she lies on the water: a motorboat lifts her bow as she gathers way, comes down again onto the plane and leans into her turns; under pedals
        /// it is all gentler; and either dips and rocks once when somebody gets in.</summary>
        void Lies(float dt)
        {
            var p = transform.position; float a = Mathf.Abs(_v), top = Top(p); _acc = Mathf.Lerp(_acc, Mathf.Clamp((_v - _vWas) / Mathf.Max(dt, 1e-3f), -6f, 6f), 1 - Mathf.Exp(-6 * dt)); _vWas = _v;
            if (Time.time > _weighAt) { _weighAt = Time.time + 0.2f; int n = 0; float ends = 0, side = 0; foreach (var w in Aboard()) { n++; ends += w.local.z; side += w.local.x; } _low = ends; _side = side; _lies.Weights(n, ends, side, _k.pedals ? 0.8f : 0.6f); }
            float nose, lean, round = _v * _turn * Mathf.Deg2Rad;      // (m/s² to the side: + to the right)
            if (_k.pedals) { nose = Mathf.Clamp(_acc * 1.2f, -2f, 2f); lean = _turn * 0.05f * Mathf.Clamp01(a / 2f); }
            else { float plane = Mathf.Clamp01((a - 4) / 7), hump = Mathf.Clamp01(a / 5.5f) * (1 - 0.55f * Mathf.SmoothStep(0, 1, plane)); top += plane * 0.12f; nose = Mathf.Sign(_v) * hump * 6f + Mathf.Clamp(_acc * 0.7f, -3f, 3f); lean = Springs.Soft(round * 2.2f, 12f); }
            nose = _nose.To(nose - _low * 0.5f, 0.6f, 0.65f, dt); lean = _lean.To(lean + _side * 1.2f, 1f, 0.7f, dt); if (dt <= 0) return; var q = _lies.Step(ref p, _yaw, top, _long * 0.4f, _wide * 0.42f, nose, lean, _k.pedals ? 1f : 0.85f + a * 0.05f, dt); transform.SetPositionAndRotation(p, q);
            _steer.To(Mathf.Clamp(_turn / _k.turn, -1, 1), 1.8f, 0.8f, dt);
        }

        // ------------------------------------------------------------------ what is seen and heard

        void Looks(float dt, bool free)
        {
            float far = (Drone.Eye - transform.position).magnitude; _wake?.Tick(transform.position, _yaw, free ? _v : 0, far);
            if (_k.pedals) { if (free && Mathf.Abs(_v) > 0.15f && Steered) _crank = Mathf.Repeat(_crank + _v * 115f * dt, 360); if (kind != Swan) Rider(dt); }
            else if (Steered && far < 60 && _wheel != null) { var b = Town.WhoSits.In(this, HelmSpot); if (b != null) { var ax = _wheel.parent.TransformDirection(_wheelRest * Vector3.forward); var mid = _wheel.position; var rt = transform.right; if (_wheelWide <= 0) { _wheelWide = 0.17f; var mf = _wheel.GetComponentInChildren<MeshFilter>(); if (mf != null && mf.sharedMesh != null) { var e = Vector3.Scale(mf.sharedMesh.bounds.extents, mf.transform.lossyScale); _wheelWide = Mathf.Clamp(Mathf.Max(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z)) - 0.012f, 0.1f, 0.3f); } } var q = Quaternion.AngleAxis(Mathf.Clamp(-_steer.x * 110, -40, 40), ax); b.Helm(mid - q * rt * _wheelWide, mid + q * rt * _wheelWide, ax, _steer.x); } }
            if (_model != null && far < 150) { if (_crankT) _crankT.localRotation = Quaternion.AngleAxis(_crank, Vector3.right) * _crankRest; if (_pedL && _pedL.IsChildOf(_crankT ? _crankT : transform)) { _pedL.localRotation = Quaternion.AngleAxis(-_crank, Vector3.right) * _plRest; if (_pedR) _pedR.localRotation = Quaternion.AngleAxis(-_crank, Vector3.right) * _plRest; } float s = _steer.x; if (_bar) _bar.localRotation = Quaternion.AngleAxis(s * 28, Vector3.up) * _barRest; if (_helmPart) _helmPart.localRotation = Quaternion.AngleAxis(-s * 26, Vector3.up) * _helmRest; if (_wheel) _wheel.localRotation = _wheelRest * Quaternion.AngleAxis(-s * 110, Vector3.forward); if (_prop) _prop.localRotation = Quaternion.AngleAxis(_crank * (_k.pedals ? 1 : 0), Vector3.forward) * _propRest; }
            void Vol(AudioSource a, float v, float pitch) { if (a == null) return; a.volume = Mathf.MoveTowards(a.volume, v * UI.Settings.Volume, dt * 0.8f); a.pitch = Mathf.Lerp(a.pitch, pitch, 1 - Mathf.Exp(-3 * dt)); if (a.volume > 0.004f && !a.isPlaying) a.Play(); else if (a.volume <= 0.004f && a.isPlaying) a.Stop(); }
            bool go = free && Steered; Vol(_engine, go ? 0.14f + Mathf.Abs(_v) * 0.022f : 0, 0.75f + Mathf.Abs(_v) * 0.07f); Vol(_wash, free ? Mathf.Clamp01(Mathf.Abs(_v) * 0.06f) * 0.6f : 0, 0.7f + Mathf.Abs(_v) * 0.02f);
        }
        float _wheelWide;
        void Unpose() { if (_posed == null) return; if (_posed.riding == _pose) _posed.riding = null; foreach (var h in new[] { _posed.leftHand, _posed.rightHand }) { h.on = false; h.worldTarget = null; h.along = null; h.noBend = false; } _posed = null; }
        // whoever pedals: feet round with the pedals, hands on the bar (in every game, on everybody)
        void Rider(float dt)
        {
            AvatarBody body = null; var net = NetGame.Instance; var me = Radio.LocalPlayer(); int h = HelmSpot; if (me != null && me.Aboard == this && me.AboardSpot == h) body = net != null ? net.MyBody : null; else if (net != null) foreach (var o in net.Others) if (o != null && o.aboard == key && o.aboardSpot == h) { body = o.body; break; }
            if (body != _posed) Unpose(); _posed = body; if (body == null) return; body.riding = _pose; var f = transform.rotation; Vector3 fw = f * Vector3.forward, rt = f * Vector3.right, up = f * Vector3.up, seat = ToWorld(spots[h].at);
            Vector3 mid = _crankT != null ? _crankT.position : seat + fw * 0.42f - up * 0.52f; float a = _crank * Mathf.Deg2Rad; var arm = (fw * Mathf.Sin(a) + up * Mathf.Cos(a)) * 0.15f; _pose.frame = f; _pose.seat = seat; _pose.standing = false; _pose.turn = 0; _pose.lean = 14; _pose.reach = true; _pose.leftToe = _pose.rightToe = 0; _pose.leftFrame = _pose.rightFrame = f; _pose.left = _pedL != null ? _pedL.position + up * 0.015f : mid + arm - rt * 0.14f; _pose.right = _pedR != null ? _pedR.position + up * 0.015f : mid - arm + rt * 0.14f;
            Vector3 bar = _bar != null ? _bar.position + up * 0.02f : seat + fw * 0.56f + up * 0.26f; var side = _bar != null ? _bar.rotation * Quaternion.Inverse(_barRest) * Vector3.right : rt; if (Vector3.Dot(side, rt) < 0.3f) side = rt; void Hand(AvatarBody.HandControl c, Vector3 at, Vector3 along) { c.on = true; c.worldTarget = at; c.along = along; c.grip = 0.8f; c.noBend = true; } Vector3 gl = bar - side * 0.22f, gr = bar + side * 0.22f; if (_m?.grips != null && _m.grips.Count > 1) { var turn = Quaternion.AngleAxis(_steer.x * 28, up); Vector3 a0 = ToWorld(ShipPlan.V(_m.grips[0])), a1 = ToWorld(ShipPlan.V(_m.grips[1])); gl = bar + turn * (a0 - bar); gr = bar + turn * (a1 - bar); } Hand(body.leftHand, gl, rt); Hand(body.rightHand, gr, -rt);
        }

        // ------------------------------------------------------------------ the others' games

        protected override bool Changed => Steered || Mathf.Abs(_v) > 0.02f || _glide != 0;
        protected override void Write(NetDataWriter w) { var p = transform.position; w.Put(docked); w.Put((sbyte)_glide); w.Put(_slide); w.Put(p.x); w.Put(p.z); w.Put(_yaw); w.Put(_v); w.Put(_turn); }
        protected override void Read(NetDataReader r) { docked = r.GetBool(); int g = r.GetSByte(); float s = r.GetFloat(); if (g != _glide || Mathf.Abs(s - _slide) > 0.12f) _slide = s; _glide = g; _want = new Vector3(r.GetFloat(), Ship.World_Sea, 0); _want.z = r.GetFloat(); _wantYaw = r.GetFloat(); _v = r.GetFloat(); _turn = r.GetFloat(); if (!_heard && !docked && _glide == 0) { transform.position = _want; _yaw = _wantYaw; } _heard = true; }
    }
}
