using System.Collections.Generic;
using LiteNetLib.Utils;
using Together.Build;
using Together.Fly;
using Together.Media;
using Together.Moving;
using Together.Net;
using UnityEngine;

namespace Together.Town
{
    /// <summary>A rowing boat: whoever takes the middle seat rows it, facing forward; two more can sit along. It goes
    /// anywhere there is water enough, and stays where it is left.</summary>
    public class RowBoat : Craft
    {
        public static readonly List<RowBoat> All = new List<RowBoat>();
        float _v, _yaw, _turn, _stroke, _pull; Vector3 _want; float _wantYaw; bool _heard; Transform _l, _r; AudioSource _wash; bool _splashed; Floats _lies; Spring _heel, _trim, _pulls; Vector3 _netV, _oarL, _oarR; Spring _rows; float _pace = 1f;      // (_rows: the oars held out before whoever rows)
        float _netTurn, _weighAt, _low;

        public static void Make(string key, Vector2 at, float rot, Transform parent)
        {
            var go = new GameObject("Rowing boat"); go.transform.SetParent(parent, false); float a = rot * Mathf.Deg2Rad; go.transform.SetPositionAndRotation(PlanDoc.World(at.x, at.y, TownPlan.Sea), Quaternion.LookRotation(new Vector3(-Mathf.Cos(a), 0, -Mathf.Sin(a)))); go.AddComponent<RowBoat>().Set(key);
        }
        void Set(string key)
        {
            label = "rowing boat"; helmFirst = true; floor = -0.08f; deck = new Rect(-0.2f, -0.9f, 0.4f, 1.8f); _yaw = transform.eulerAngles.y;
            TownRounds.Dress(gameObject, "city_rowboat", 0.05f, 0.004f, false, 90);
            spots.Add(new Spot { at = new Vector3(0, 0.14f, 0), seat = true, helm = true }); spots.Add(new Spot { at = new Vector3(0, 0.14f, -0.9f), seat = true }); spots.Add(new Spot { at = new Vector3(0, 0.14f, 0.85f), seat = true, yaw = 180 });
            Transform Oar(int s)
            {
                var p = new GameObject("oar").transform; p.SetParent(transform, false); p.localPosition = new Vector3(s * 0.68f, 0.47f, 0); var f = StreetBuilder.Prefab("city_oar"); if (f == null) return p;
                var o = Instantiate(f, p).transform; o.localPosition = Vector3.zero; o.localRotation = Quaternion.Euler(0, s > 0 ? 180 : 0, 0); foreach (var c in o.GetComponentsInChildren<Collider>()) Destroy(c); return p;
            }
            _l = Oar(-1); _r = Oar(1);
            if (!NetGame.Headless && !Application.isBatchMode) { _wash = gameObject.AddComponent<AudioSource>(); _wash.clip = World.LandSounds.Recorded("wash"); _wash.loop = true; _wash.spatialBlend = 1; _wash.minDistance = 1.5f; _wash.maxDistance = 18; _wash.rolloffMode = AudioRolloffMode.Linear; _wash.volume = 0; _wash.pitch = 0.6f; }
            All.Add(this); Register(key);
        }
        protected override void OnDestroy() { All.Remove(this); base.OnDestroy(); }

        // (once the rower has it, others sit down too)
        public override int First(Vector3 from) { int best = -1; float bd = 1e9f; var l = transform.InverseTransformPoint(from); for (int i = 1; i < spots.Count; i++) if (!Taken(i)) { float d = (spots[i].at - l).sqrMagnitude; if (d < bd) { bd = d; best = i; } } return best; }
        public override string NotIn() => Taken(0) && Taken(1) && Taken(2) ? "The rowing boat is full." : base.NotIn();
        public override string Help(bool helm) => helm ? $"{Key("forward")} rows, {Key("left")} and {Key("right")} turn, {Key("back")} backs water, {Key("run")} pulls harder. {Key("use")} lets go of the oars, then again to get out." : $"{Key("use")} gets out; looking at the oars' seat, it takes them.";
        public override string Whereabouts() => Steered ? "being rowed along" : "lying still on the water";

        protected override float Reach => 1.3f;
        bool Afloat(Vector3 p) => World.Water.Over(p + Vector3.up * 0.3f, out float top, out float bed) && top - bed > 0.4f;
        bool Fits(Vector3 at, float yaw, Vector3 going)
        {
            var q = Quaternion.Euler(0, yaw, 0); foreach (var o in new[] { new Vector3(0, 0, 1.7f), new Vector3(0, 0, -1.6f), new Vector3(0.6f, 0, 0), new Vector3(-0.6f, 0, 0) }) if (!Afloat(at + q * o)) return false;
            foreach (var c in Physics.OverlapBox(at + Vector3.up * 0.75f, new Vector3(0.62f, 0.4f, 1.65f), q, ~0, QueryTriggerInteraction.Ignore)) if (!Own(c)) return false; return true;
        }
        void Row(float dt)
        {
            float ahead = 0, side = 0;
            if (Steered)
            {
                ahead = Keys.y; side = Keys.x; var me = Radio.LocalPlayer();
                if (me != null && me.aiDriven && me.Aboard == this && Want.sqrMagnitude > 0.01f) { float off = Mathf.DeltaAngle(_yaw, Quaternion.LookRotation(Want).eulerAngles.y); side = Mathf.Clamp(off / 25f, -1, 1); ahead = Mathf.Abs(off) < 60 ? Want.magnitude : 0; }
            }
            _pull = Mathf.Max(Mathf.Abs(ahead), Mathf.Abs(side)); float top = ahead > 0 ? (Fast ? 3.4f : 2.2f) : 1.1f, beat = 0.75f + 0.5f * Mathf.Max(0, Mathf.Sin(_stroke));      // (it goes in strokes)
            _v = Mathf.MoveTowards(_v, ahead * top * beat, (ahead != 0 ? 1.1f : 0.35f) * dt); _turn = Mathf.MoveTowards(_turn, side * 42f, (side != 0 ? 70 : 40) * dt);
            if (_v == 0 && _turn == 0) return;
            float yaw = _yaw + _turn * dt; var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var to = transform.position + fwd * _v * dt; to.y = transform.position.y;
            if (Fits(to, yaw, fwd)) { _yaw = yaw; transform.position = to; }
            else if (Fits(to, _yaw, fwd)) { transform.position = to; _turn = 0; }
            else if (Fits(transform.position, yaw, fwd)) { _yaw = yaw; _v *= -0.25f; }
            else { if (!Fits(transform.position, _yaw, fwd)) { transform.position += fwd * Mathf.Clamp(_v, -0.6f, 0.6f) * dt; } else { _v *= -0.25f; _turn *= -0.3f; } }      // (never stuck for good where it already lies)
        }
        void Update()
        {
            using var tookHere = Hitches.Took("small boats");
            float dt = Mathf.Min(Time.deltaTime, 0.05f); var was = transform.position;
            if (Mine) { Row(dt); Share(); _heard = false; _netV = Quaternion.Euler(0, _yaw, 0) * Vector3.forward * _v; _netTurn = _turn; }
            else if (_heard) { _wantYaw += _turn * dt; var go = Quaternion.Euler(0, _wantYaw, 0) * Vector3.forward * _v; _want += go * dt; var h = transform.position; _want.y = h.y; if ((h - _want).sqrMagnitude > 225) { h = _want; _netV = go; _yaw = _wantYaw; _netTurn = 0; } else { h = Follow.To(h, _want, go, ref _netV, 0.9f, 0.9f, dt); _yaw = Follow.ToAngle(_yaw, _wantYaw, _turn, ref _netTurn, 0.9f, 0.9f, dt); } transform.position = h; }
            Velocity = (transform.position - was) / Mathf.Max(Time.deltaTime, 1e-4f);
            // (how she lies: the bow up a little at each pull, over a little in a turn, down by whoever sits at an end)
            var p = transform.position; if (!World.Water.Over(p + Vector3.up * 0.3f, out float y, out _)) y = p.y; float hard = Mathf.Clamp01(_pulls.To(_pull, 1.2f, 1f, dt)), beat01 = Mathf.Sin(_stroke);
            if (Time.time > _weighAt) { _weighAt = Time.time + 0.2f; int n = 0; float ends = 0; foreach (var a in Aboard()) { n++; ends += a.local.z; } _low = ends; _lies.Weights(n, ends, 0, 1f); }
            float nose = _trim.To(hard * beat01 * 0.9f - _low * 0.7f, 0.9f, 0.8f, dt), heel = _heel.To(_turn * 0.07f, 0.8f, 0.8f, dt); var lies = _lies.Step(ref p, _yaw, y, 1.6f, 0.6f, nose, heel, 0.9f, dt); transform.SetPositionAndRotation(p, lies);
            // the oars: in the water going back, out of it coming forward
            if (_pull > 0.05f) { if (Mathf.Sin(_stroke) < 0 && Mathf.Sin(_stroke + dt * 3f) >= 0) _pace = 0.9f + 0.2f * Random.value; _stroke += dt * (Fast ? 4.2f : 3f) * _pace; } float c = Mathf.Cos(_stroke), s = Mathf.Sin(_stroke), k = hard; float dip = Mathf.Lerp(-7, s > 0 ? 13 : -9, k), sweep = c * 25 * k, fore = 31f * _rows.To(Steered ? 1f : 0f, 0.9f, 1f, dt); bool back = _v < -0.1f;
            float L = back ? -1 : 1, Rr = L; if (Mathf.Abs(_v) < 0.4f && Mathf.Abs(_turn) > 8) { if (_turn > 0) Rr = -1; else L = -1; }      // (turning on the spot: one pulls, the other pushes)
            _r.localRotation = Springs.To(_r.localRotation, Quaternion.Euler(0, fore - sweep * Rr, -dip), ref _oarR, 2.6f, 0.9f, dt); _l.localRotation = Springs.To(_l.localRotation, Quaternion.Euler(0, sweep * L - fore, dip), ref _oarL, 2.6f, 0.9f, dt);
            bool wet = s > 0 && k > 0.3f; if (wet && !_splashed && (p - Drone.Eye).sqrMagnitude < 1600) foreach (int q in new[] { -1, 1 }) World.Water.Ring(transform.TransformPoint(new Vector3(q * 2.5f, 0, -0.2f)), 0.35f); _splashed = wet;
            // whoever rows has a hand on each oar, and their back goes with them (the oars reach in before them: they sit facing the way they go)
            if (Steered && (p - Drone.Eye).sqrMagnitude < 3600f) { var body = WhoSits.In(this, 0); if (body != null) { Vector3 hl = _l.TransformPoint(new Vector3(0.58f, 0, 0)), hr = _r.TransformPoint(new Vector3(-0.58f, 0, 0)); float z = (transform.InverseTransformPoint(hl).z + transform.InverseTransformPoint(hr).z) * 0.5f; body.Oars(hl, hr, Mathf.InverseLerp(0.05f, 0.48f, z), k); } }
            if (_wash != null) { float v = Mathf.Clamp01(Mathf.Abs(_v) * 0.12f + (wet ? 0.1f : 0)) * UI.Settings.Volume; _wash.volume = Mathf.MoveTowards(_wash.volume, v, dt * 0.6f); if (_wash.volume > 0.004f && !_wash.isPlaying) _wash.Play(); else if (_wash.volume <= 0.004f && _wash.isPlaying) _wash.Stop(); }
        }
        protected override bool Changed => Steered || Mathf.Abs(_v) > 0.02f;
        protected override void Write(NetDataWriter w) { var p = transform.position; w.Put(p.x); w.Put(p.z); w.Put(_yaw); w.Put(_v); w.Put(_turn); w.Put(_pull); w.Put(Fast); }
        protected override void Read(NetDataReader r) { _want = new Vector3(r.GetFloat(), transform.position.y, 0); _want.z = r.GetFloat(); _wantYaw = r.GetFloat(); _v = r.GetFloat(); _turn = r.GetFloat(); _pull = r.GetFloat(); Fast = r.GetBool(); _heard = true; }
    }

    /// <summary>The big wheel by the beach: always turning, slowly; a cabin can be got into while it goes by the platform.
    /// It follows its stand if that is moved, and goes if the stand is taken away.</summary>
    [DefaultExecutionOrder(-210)]
    public class BigWheel : MonoBehaviour
    {
        public const float Radius = 12.06f, Turn = 330f; public const int Cabins = 24;      // (the stand's axle is 15.4 m up and its platform 0.78: so the cabins' floors pass just above it)
        static readonly Vector3 Axle = new Vector3(0, 15.4f, -2.75f);
        public readonly List<WheelCabin> cabins = new List<WheelCabin>(); Transform _rim; float _next; TownPlan.Prop _p; GameObject _rimGo;
        void Start()
        {
            _rimGo = new GameObject("rim"); _rim = _rimGo.transform; _rim.SetParent(transform, false); TownRounds.Dress(_rimGo, "city_ferris_wheel", 0.12f, 0.002f, false); foreach (var c in _rimGo.GetComponentsInChildren<Collider>()) { c.enabled = false; Destroy(c); } _rim.localScale = new Vector3(Radius / 14f, Radius / 14f, 1);
            for (int i = 0; i < Cabins; i++) { var go = new GameObject("cabin"); go.transform.SetParent(transform, false); cabins.Add(go.AddComponent<WheelCabin>()); cabins[i].Set(this, i); }
            Place();
        }
        void Place()
        {
            _p = Town.One.Plan.props.Find(x => x.kind == "city_ferris"); bool on = _p != null; if (_rimGo.activeSelf != on) { _rimGo.SetActive(on); foreach (var c in cabins) c.gameObject.SetActive(on); }
            if (on) { var q = TownThings.Turn(_p); transform.SetPositionAndRotation(Town.One.Land.On(_p.P, _p.up) + q * Axle, q); }
        }
        void Update()
        {
            using var tookHere = Hitches.Took("small boats");
            if (Town.One == null) return; if (Time.unscaledTime > _next) { _next = Time.unscaledTime + 0.5f; Place(); } if (_p == null) return;
            double a = Craft.Now / Turn * 360 % 360; _rim.localRotation = Quaternion.Euler(0, 0, (float)a);
            for (int i = 0; i < cabins.Count; i++) { float t = ((float)a + i * 360f / Cabins) * Mathf.Deg2Rad; cabins[i].Go(new Vector3(-Mathf.Cos(t), -Mathf.Sin(t), 0) * Radius, t); }
        }
    }

    public class WheelCabin : Craft
    {
        BigWheel _wheel; int _i; float _high; Spring _swing; Felt _felt; Vector3 _was; float _weighAt; int _in; Light _light;
        public void Set(BigWheel w, int i)
        {
            _wheel = w; _i = i; label = "big wheel"; floor = -2.51f; deck = new Rect(-0.35f, -0.1f, 0.7f, 0.8f); TownRounds.Dress(gameObject, "city_ferris_cabin", 0.05f, 0.0025f, false);
            foreach (var p in new[] { new Vector3(-0.68f, -2.05f, -0.25f), new Vector3(-0.25f, -2.05f, -0.68f), new Vector3(0.36f, -2.05f, -0.62f), new Vector3(0.71f, -2.05f, -0.13f) }) spots.Add(new Spot { at = p, seat = true, yaw = Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg });
            Register("town:wheel" + (i + 1));
        }
        public void Go(Vector3 at, float t)
        {
            // (it hangs from its axle: a breath of wind, the slow turning, and one swing when somebody steps in or out)
            float dt = Mathf.Min(Time.deltaTime, 0.05f); _high = at.y + BigWheel.Radius; transform.localPosition = at; if (Time.time > _weighAt) { _weighAt = Time.time + 0.25f; int n = 0; float side = 0; foreach (var a in Aboard()) { n++; side += a.local.x; } if (n != _in) { _swing.Push(side >= 0 ? 6f : -6f); _in = n; } _lean = Mathf.Clamp(side * 0.8f, -1.2f, 1.2f); }
            float up = Mathf.Clamp01(_high / (2 * BigWheel.Radius)), wind = (Mathf.Sin(Time.time * 0.8f + _i) * 0.5f + Mathf.Sin(Time.time * 0.47f + _i * 2.3f) * 0.5f) * (0.5f + 0.7f * up), acc = Vector3.Dot(_felt.Step(transform.position, dt, 3f), transform.parent.right);
            _swing.To(wind - _lean * up - Mathf.Clamp(acc * 4f, -2.5f, 2.5f), 0.45f, 0.5f, dt); transform.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(_swing.x, -4f, 4f));
            Velocity = (transform.position - _was) / Mathf.Max(Time.deltaTime, 1e-4f); if (Velocity.sqrMagnitude > 25) Velocity = Vector3.zero; _was = transform.position;
        }
        float _lean;
        public float High => _high;
        public override int First(Vector3 from) => 1;
        /// <summary>Seconds till this cabin is at the bottom again.</summary>
        float Till { get { double a = (Now / BigWheel.Turn + _i / (double)BigWheel.Cabins) % 1; double d = 0.25 - a; if (d < 0) d += 1; return (float)(d * BigWheel.Turn); } }
        public override string NotIn() => Taken(0) && Taken(1) && Taken(2) && Taken(3) ? "That cabin is full." : null;
        public override string Wait() => _high > 0.5f ? "That cabin is too high up. Wait for one to come down to the platform." : NotIn();
        public override string NotOff() => _high > 0.5f ? $"You're {_high:0} m up. It comes around to the platform in {Till:0} seconds." : null;
        public override string Help(bool helm) => $"Once round takes {BigWheel.Turn / 60:0.0} minutes. {Key("use")} gets out when it's down at the platform.";
        public override string Whereabouts() => _high > 1 ? $"{_high:0} m up" + (_high > 22 ? ", at the very top, the whole lagoon below" : "") : "down at the platform";
        public override Vector3? Off(Vector3 local, float yaw)
        {
            for (int k = 0; k < 8; k++) { var w = transform.TransformPoint(new Vector3(0, floor, 1.6f + k * 0.35f)); if (Ground(w + Vector3.up * 1f, 1.5f, out var g)) return g + Vector3.up * 0.04f; } return base.Off(local, yaw);
        }
        protected override void Write(NetDataWriter w) { }
        protected override void Read(NetDataReader r) { }
    }
}
