using System.Collections.Generic;
using LiteNetLib.Utils;
using Together.Build;
using Together.Fly;
using Together.Media;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// A tram, a canal boat, the lagoon's ferry or a cable car. It keeps to its timetable by itself; anybody can take its
    /// controls, go faster, slower, back, ring the bell and stop where they like; and when they let go it comes to rest,
    /// sets off again and little by little makes up the time. It waits for people in its way and for the one in front.
    /// </summary>
    public partial class Round : Craft
    {
        internal static readonly List<Round> All = new List<Round>();
        public TownRoute route; int _i, _n; float _half, _lead, _floorUp;
        float _s, _v, _lat, _latV, _rate = 1; double _lag; bool _driven; int _at = -1, _nextStop; float _left; bool _blocked; float _rang = -9;
        Transform _model; readonly List<Transform> _wheels = new List<Transform>(); AudioSource _hum; Light _light; Vector3 _was; bool _set; int _told = -2; float _bob, _swing, _swingV; float _keepS;
        public int AtStop => _at; /// <summary>How long it stands there yet.</summary>
        public float LeavesIn => _at >= 0 ? _left : 0; public float Place => _s; public bool Driven => _driven; public bool Blocked => _blocked; public double Lag => _lag;
        public bool Tram => route.kind == "tram"; public bool Boat => route.kind == "boat" || Ship; /// <summary>A ferry of the open sea.</summary>
        public bool Ship => route.kind == "ship"; public bool Cable => route.kind == "cable";

        public static Round Make(TownRoute r, int i, int n, Transform parent)
        {
            var go = new GameObject(r.name + " " + (i + 1)); go.transform.SetParent(parent, false); var c = go.AddComponent<Round>(); c.route = r; c._i = i; c._n = n; c.Begin(); return c;
        }

        void Begin()
        {
            if (Under) BeginUnder(); else
            label = Ship ? "sea ferry" : Tram ? "tram" : Cable ? "cable car" : route.id == "ferry" ? "ferry" : "canal boat";
            // (a model's front is its -x here; turned a quarter it looks along +z)
            if (!Under) _model = TownRounds.Dress(gameObject, Tram ? "city_tram" : Cable ? "city_cablecar" : Ship && Resources.Load<GameObject>("Catalogue/sea_ferry") != null ? "sea_ferry" : "city_canalboat", 0.05f, 0.0025f, false, 90);
            void Seat(float ahead, float left, float up, float yaw) => spots.Add(new Spot { at = new Vector3(-left, up, ahead), yaw = yaw, seat = true });
            if (Under) { }
            else if (Tram)
            {
                _half = 7.1f; _lead = 3.7f; floor = 0.92f; deck = new Rect(-0.92f, -6.2f, 1.84f, 12.4f); spots.Add(new Spot { at = new Vector3(0, floor, 6.3f), helm = true });
                foreach (float x in new[] { 3.7f, 1f, -1f, -3.7f }) { Seat(x, 0.93f, 1.32f, 90); Seat(x, -0.93f, 1.32f, -90); }
                if (_model != null) foreach (var t in _model.GetComponentsInChildren<Transform>()) if (t.name.Contains("wheelset")) _wheels.Add(t);
            }
            else if (Cable)
            {
                _half = 1.45f; _lead = 0.8f; floor = -3.65f; deck = new Rect(-0.5f, -1.15f, 1f, 2.3f); spots.Add(new Spot { at = new Vector3(0, floor, 1.0f), helm = true });
                foreach (float x in new[] { 0.8f, 0f, -0.8f }) { Seat(x, 0.85f, -3.14f, 90); Seat(x, -0.85f, -3.14f, -90); }
            }
            else if (Ship)
            {
                // (Art/catalogue_gen/travel.py: 18 m by 5.2, the deck 1.05 m over the water, the deckhouse in its after half, the wheel before it)
                _half = SeaLines.ShipLong / 2; _lead = 5.5f; floor = 1.05f; deck = new Rect(-2.05f, -7.4f, 4.1f, 14.6f); spots.Add(new Spot { at = new Vector3(0, floor, 0.75f), helm = true });
                foreach (float x in new[] { 5.6f, 4.3f, 3.0f }) { Seat(x, 1.45f, 1.5f, 0); Seat(x, 0.75f, 1.5f, 0); Seat(x, -0.75f, 1.5f, 0); Seat(x, -1.45f, 1.5f, 0); } Seat(-6.9f, 0.9f, 1.5f, 180); Seat(-6.9f, 0, 1.5f, 180); Seat(-6.9f, -0.9f, 1.5f, 180);
            }
            else
            {
                _half = 4.5f; _lead = 2.6f; floor = 0.1f; deck = new Rect(-0.62f, -3.7f, 1.24f, 7.1f); spots.Add(new Spot { at = new Vector3(0, floor, -3.75f), helm = true });
                foreach (float x in new[] { 3f, 1.6f, 0.2f, -1.2f, -2.6f }) { Seat(x, 0.45f, 0.4f, 0); Seat(x, -0.45f, 0.4f, 0); }
            }
            _light = new GameObject("light").AddComponent<Light>(); _light.transform.SetParent(transform, false); _light.transform.localPosition = new Vector3(0, Cable ? -1.8f : Tram ? 2.8f : Ship ? 3.6f : 1.9f, Ship ? 1.5f : 0); _light.type = LightType.Point; _light.range = Ship ? 14 : 8; _light.color = new Color(1, 0.82f, 0.56f); _light.intensity = 1.6f; _light.shadows = LightShadows.None; _light.enabled = false;
            if (!NetGame.Headless && !Application.isBatchMode) { _hum = gameObject.AddComponent<AudioSource>(); _hum.clip = TownRounds.Clip(Under ? "deep" : Tram ? "tram" : Cable ? "cable" : "boat"); _hum.loop = true; _hum.spatialBlend = 1; _hum.minDistance = 3; _hum.maxDistance = Ship ? 90 : Under ? 75 : Tram ? 55 : Cable ? 25 : 40; _hum.rolloffMode = AudioRolloffMode.Linear; _hum.dopplerLevel = 0; _hum.volume = 0; _hum.time = _i * 0.5f; }
            All.Add(this); Register("town:" + route.id + (_i + 1));
            _s = route.S(Clock, out _at, out _nextStop, out _left); Stand(0);
        }
        protected override void OnDestroy() { All.Remove(this); base.OnDestroy(); }

        public double Clock => Now + route.phase + _i * route.Period / _n - _lag;

        // ------------------------------------------------------------------ being in it

        public override int First(Vector3 from)
        {
            if (!Boat || Ship) return -1; int best = -1; float bd = 1e9f; var l = transform.InverseTransformPoint(from);      // (in a boat you sit down)
            for (int i = 0; i < spots.Count; i++) if (spots[i].seat && !Taken(i)) { float d = (spots[i].at - l).sqrMagnitude; if (d < bd) { bd = d; best = i; } } return best;
        }
        public override Vector3 Walkable(Vector3 p, bool me)
        {
            if (Under) return WalkableUnder(p, me); p = base.Walkable(p, me);
            if (Tram) { bool door = Mathf.Abs(Mathf.Abs(p.z) - 2.1f) < 0.5f || Mathf.Abs(Mathf.Abs(p.z) - 5.3f) < 0.5f; if (!door) p.x = Mathf.Clamp(p.x, -0.4f, 0.4f); }
            // (round the deckhouse, by the side one is on; the benches forward leave the middle free)
            if (Ship) { if (p.z < 0.25f && p.z > -5.1f && Mathf.Abs(p.x) < 1.55f) { if (p.z > -0.25f) p.z = 0.25f; else if (p.z < -4.6f) p.z = -5.1f; else p.x = p.x < 0 ? -1.55f : 1.55f; } if (p.z > 2.55f && p.z < 6.1f) p.x = Mathf.Clamp(p.x, -0.4f, 0.4f); return p; }
            if (Boat) { float up = 0; for (int i = 1; i < spots.Count; i += 2) up = Mathf.Max(up, 1 - Mathf.SmoothStep(0, 1, (Mathf.Abs(p.z - spots[i].at.z) - 0.2f) / 0.35f)); p.y = floor + up * 0.3f; }      // (over the benches)
            return p;
        }
        protected override float Reach => Ship ? 1.7f : Boat ? 1.3f : Cable ? 1.35f : 0.75f;
        string Moving => $"The {label} is going. It stops at {route.stops[_nextStop].name}{(_driven ? "" : $" in {Mathf.CeilToInt(_left)} seconds")}.";
        public override string NotIn() => Velocity.magnitude > 1.2f ? Moving : Under && _doors < 0.6f ? "Its doors are shut." : null;
        public override string NotOff()
        {
            if (Under && Velocity.magnitude <= 1.2f && _doors < 0.6f) return "Its doors are shut.";
            if (Velocity.magnitude > 1.2f) return Moving;
            if (Cable && (!Ground(transform.TransformPoint(new Vector3(0, floor + 0.6f, 0)), 2.2f, out _))) return $"You're up in the air. It stops at {route.stops[_nextStop].name}.";
            return null;
        }
        public override string Help(bool helm)
        {
            if (helm) return $"{Key("forward")} goes, {Key("back")} brakes and backs up, {Key("run")} is quicker, {Key("jump")} {(Ship || Under ? "sounds the horn" : "rings the bell")}{(Boat ? $", {Key("left")} and {Key("right")} steer" : "")}. Let go with {Key("use")} and it finds its own way again.";
            if (Under) return _at >= 0 ? $"This is {route.stops[_at].name}. Next: {route.stops[_nextStop].name}. Walk out by the doors, or {Key("use")} at a seat sits down." : $"Next stop: {route.stops[_nextStop].name}. {Key("use")} at a seat sits down; the doors open by themselves.";
            return _at >= 0 ? $"This is {route.stops[_at].name}. Next: {route.stops[_nextStop].name}. {Key("use")} at a seat sits down, at the controls takes over, looking out gets off." : $"Next stop: {route.stops[_nextStop].name}.";
        }
        public override string Whereabouts()
        {
            int here = _at >= 0 ? _at : _v == 0 || _driven ? route.StopHere(_s, 6) : -1;
            return here >= 0 ? $"standing at {route.stops[here].name}, next stop {route.stops[_nextStop].name}" : $"on the way to {route.stops[_nextStop].name}" + (_driven ? "" : $", there in about {Mathf.CeilToInt(_left / 5) * 5} seconds");
        }

        // ------------------------------------------------------------------ going

        Vector3 Spot3(float s) { var p = route.At(s); if (_lat != 0) { var f = route.At(s + 1) - route.At(s - 1); f.y = 0; p += Vector3.Cross(Vector3.up, f.normalized) * _lat; } return p; }
        void Stand(float dt)
        {
            if (Under) { StandUnder(); return; }
            Vector3 a = Spot3(_s + _lead), b = Spot3(_s - _lead), p = Cable ? Spot3(_s) : (a + b) / 2, f = a - b; if (!Tram) f.y = 0;
            var q = Quaternion.LookRotation(f.normalized);
            if (Boat) { float t = Time.time + _i * 3; p.y += Mathf.Sin(t * 0.9f) * (Ship ? 0.05f : 0.02f); q *= Quaternion.Euler(Mathf.Sin(t * 0.7f) * 0.3f, _latV * 9f, Mathf.Sin(t * 0.8f) * 0.7f - _latV * 1.5f); }
            if (Cable) { _swingV += (-_swing * 4f - _swingV * 0.9f + (Velocity.magnitude - _bob) / Mathf.Max(dt, 0.005f) * 0.55f) * dt; _bob = Velocity.magnitude; _swing = Mathf.Clamp(_swing + _swingV * dt, -4, 4); q *= Quaternion.Euler(-_swing, 0, Mathf.Sin(Time.time * 0.6f + _i) * 0.35f); }
            transform.SetPositionAndRotation(p, q);
        }

        // the first thing in the way ahead: another of the line, or (trams and boats) somebody on foot or swimming, or a rowing boat
        bool InWay(int dir, out bool person)
        {
            person = false; if (Under) return InWayUnder(dir, out person); float stop = _v * _v / 2.2f + 1.5f;
            foreach (var o in All) { if (o == this || o.route != route) continue; float d = Mathf.Repeat((o._s - _s) * dir, route.length); if (d < _half * 2 + 2.5f + stop && d > 0.01f) return true; }
            if (Cable) return false; float wide = Ship ? 2.7f : 1.35f;
            bool Near(Vector3 p, float r)
            {
                if ((p - transform.position).sqrMagnitude > 900) return false; var l = transform.InverseTransformPoint(p); if (Mathf.Abs(l.y) > 3 || l.z * dir < _half * 0.6f) return false;
                for (float k = _half + 0.4f; k < _half + 2.2f + stop; k += 1.2f) { var q = Spot3(_s + k * dir) - p; if (Mathf.Abs(q.y) < 2.4f && q.x * q.x + q.z * q.z < (wide + r) * (wide + r)) return true; } return false;
            }
            var me = Radio.LocalPlayer(); if (me != null && me.Aboard == null && Near(me.transform.position, 0.2f)) return person = true;
            var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null && o.aboard == null && Near(o.transform.position, 0.2f)) return person = true;
            // (what is small gives way to a ship; ships of two lines, the one whose name comes later)
            if (Boat) foreach (var o in All) if (o != this && o.route != route && o.Ship && (!Ship || string.CompareOrdinal(o.route.id, route.id) < 0) && Near(o.transform.position, 4f)) return true;
            if (Boat) foreach (var b in RowBoat.All) if (Near(b.transform.position, 1.2f)) return person = true;
            return false;
        }
        public void Bell() { if (Time.time - _rang < 1.2f) return; _rang = Time.time; if (_hum != null) { var v = UI.Settings.Volume; AudioSource.PlayClipAtPoint(TownRounds.Clip(Under ? "deep horn" : Tram ? "tram bell" : Ship ? "ship horn" : "boat bell"), transform.position + Vector3.up * 2, 0.5f * v); } _ringing = true; }
        bool _ringing;

        void Drive(float dt)
        {
            _driven = true; _at = -1; float top = route.speed * (Fast ? Under ? 1.15f : 1.6f : 1f), w = Keys.y; int dir = _v < -0.05f || (_v < 0.3f && w < 0) ? -1 : 1; _blocked = InWay(dir, out bool person);
            float want = w > 0.1f ? top : w < -0.1f ? (_v > 0.3f ? 0 : -route.speed * 0.4f) : 0, rate = w > 0.1f ? (_v < 0 ? 2f : route.pull * 1.5f) : w < -0.1f ? (_v > 0 ? 2.2f : 0.7f) : 0.35f;
            if (_blocked && want * dir > 0) { want = 0; rate = 3.2f; if (person && Tram) Bell(); }
            _v = Mathf.MoveTowards(_v, want, rate * dt); if (_blocked && Mathf.Abs(_v) < 0.05f) _v = 0;
            if (Boat)
            {
                float side = Keys.x * Mathf.Clamp(Mathf.Abs(_v) * 0.5f, 0, 1.6f); if (Keys.x == 0) side = 0; _latV = Mathf.MoveTowards(_latV, side, 1.2f * dt); float l = _lat + _latV * dt;
                var ahead = Spot3(_s + dir * (_half + 0.8f)); var across = transform.right * (Mathf.Sign(_latV) * 1.5f);
                bool Clear(Vector3 at) { if (!World.Water.Over(at + Vector3.up * 0.3f, out float top2, out float bed) || top2 - bed < (Ship ? 1.3f : 0.55f)) return false; foreach (var c in Physics.OverlapBox(at + Vector3.up * 1.1f, new Vector3(Ship ? 2.6f : 1.15f, 0.8f, 0.5f), transform.rotation, ~0, QueryTriggerInteraction.Ignore)) if (!Own(c) && !(c is TerrainCollider)) return false; return true; }
                if (_latV != 0 && !(Clear(ahead + across) && Clear(transform.position + across) && Clear(Spot3(_s - _half) + across))) { l = _lat; _latV = 0; }
                if (Mathf.Abs(_lat) > 0.05f && Mathf.Abs(_v) > 0.02f && !Clear(ahead + transform.forward * dir * Mathf.Abs(_v))) { _v = Mathf.MoveTowards(_v, 0, 3f * dt); l = Mathf.MoveTowards(_lat, 0, 0.8f * dt); _blocked = true; }      // (the middle of its way is always clear)
                _lat = Mathf.Clamp(l, -30, 30);
            }
            _s = Mathf.Repeat(_s + _v * dt, route.length); _nextStop = route.NextStop(_s);
            if (Lift > 0.1f) Bell();
        }

        void Alone(float dt)
        {
            if (_driven)
            {
                // let go of: it comes to rest, then takes up its round from here
                _v = Mathf.MoveTowards(_v, 0, 1.1f * dt); _s = Mathf.Repeat(_s + _v * dt, route.length); _latV = Mathf.MoveTowards(_latV, 0, dt); if (_v != 0) return;
                double lag = Now + _i * route.Period / _n - route.When(_s), T = route.Period; lag %= T; if (lag > T / 2) lag -= T; if (lag < -T / 2) lag += T; _lag = lag; _rate = 0; _driven = false;
            }
            bool mine = Mine; if (mine) { bool was = _blocked; _blocked = InWay(1, out bool person) && _at < 0; if (_blocked && !was && person) Bell(); if (InWay(1, out _) && _at >= 0 && _left < 1.5f) _blocked = true; }
            _rate = Mathf.MoveTowards(_rate, _blocked ? 0 : 1, dt * (Under ? (_blocked ? 2f / Mathf.Max(3f, Mathf.Abs(_v) / Mathf.Max(0.05f, _rate)) : 1f / route.speed) : _blocked ? 1.4f : 0.22f)); _lag += (1 - _rate) * dt;
            if (_rate >= 1 && _lag != 0) _lag = _lag > 0 ? System.Math.Max(0, _lag - dt * 0.12f) : System.Math.Min(0, _lag + dt * 0.12f);
            if (_lat != 0) { _lat = Mathf.MoveTowards(_lat, 0, 0.5f * _rate * dt); _latV = 0; }
            float s = route.S(Clock, out int at, out _nextStop, out _left), ds = Mathf.Repeat(s - _s + route.length / 2, route.length) - route.length / 2; _v = Mathf.Abs(ds) > 60f ? 0 : Mathf.Clamp(ds / Mathf.Max(dt, 1e-4f), -route.speed * 1.7f, route.speed * 1.7f); _s = s;      // (the clock put right: it is somewhere else, not quick)
            if (_at >= 0 && at < 0 && !Cable && !Under) Bell(); _at = at;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f); bool manned = Steered;
            if (manned && Mine) Drive(dt); else if (manned) { _s = Mathf.Repeat(_s + _v * dt, route.length); _nextStop = route.NextStop(_s); _at = -1; } else Alone(dt);
            Stand(dt);
            if (_set && dt > 0) Velocity = Vector3.Lerp(Velocity, (transform.position - _was) / Mathf.Max(Time.deltaTime, 1e-4f), 0.35f); if (Velocity.sqrMagnitude > (Under ? 1600 : 900)) Velocity = Vector3.zero; _was = transform.position; _set = true;
            if (Under) UpdateUnder(dt);
            if (Mine) Share(); _ringing = false;
            var me = Radio.LocalPlayer();
            if (me != null && me.Aboard == this && !me.AtHelm) { int now = _at >= 0 ? _at : -1; if (now != _told) { if (_told != -2) Tell(me, now >= 0 ? $"{Cap(route.stops[now].name)}." : $"Next stop: {route.stops[_nextStop].name}."); _told = now; } } else _told = -2;
            foreach (var w in _wheels) w.Rotate(0, 0, _v * dt / 0.36f * Mathf.Rad2Deg, Space.Self);
            float near = (transform.position - Drone.Eye).sqrMagnitude; bool lit = !Under && near < 70 * 70 && Shader.GetGlobalFloat("_TgTownLit") > 0.05f; if (_light.enabled != lit) _light.enabled = lit;
            if (_hum != null) { float v = near > 70 * 70 ? 0 : Mathf.Clamp01(Mathf.Abs(_v) / route.speed) * (Cable ? 0.35f : 0.6f) + (Boat ? 0.08f : 0); _hum.pitch = Mathf.Lerp(0.7f, 1.1f, Mathf.Abs(_v) / route.speed); _hum.volume = Mathf.MoveTowards(_hum.volume, v * UI.Settings.Volume, dt); if (_hum.volume > 0.004f && !_hum.isPlaying) _hum.Play(); else if (_hum.volume <= 0.004f && _hum.isPlaying) _hum.Stop(); }
        }
        static string Cap(string s) => char.ToUpper(s[0]) + s.Substring(1);

        // ------------------------------------------------------------------ the others' games

        protected override bool Changed => _driven || _blocked || _rate < 1 || _ringing;
        protected override void Write(NetDataWriter w) { w.Put((byte)((_driven ? 1 : 0) | (_ringing ? 2 : 0) | (_blocked ? 4 : 0))); w.Put(_s); w.Put(_v); w.Put(_lag); w.Put(_rate); w.Put(_lat); w.Put(_latV); }
        protected override void Read(NetDataReader r)
        {
            byte b = r.GetByte(); float s = r.GetFloat(), v = r.GetFloat(); double lag = r.GetDouble(); float rate = r.GetFloat(), lat = r.GetFloat(); _latV = r.GetFloat(); _driven = (b & 1) != 0; _blocked = (b & 4) != 0; if ((b & 2) != 0) Bell();
            if (_driven) { float ds = Mathf.Repeat(s - _s + route.length / 2, route.length) - route.length / 2; _s = Mathf.Repeat(Mathf.Abs(ds) > 12 ? s : _s + ds * 0.4f, route.length); _v = v; _lat = Mathf.Abs(lat - _lat) > 5 ? lat : Mathf.Lerp(_lat, lat, 0.5f); }
            else { _lag = System.Math.Abs(lag - _lag) > 3 ? lag : _lag + (lag - _lag) * 0.4; _rate = rate; _lat = lat; }
        }
    }
}
