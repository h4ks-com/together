using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib.Utils;
using Together.Cooking;
using Together.Fly;
using Together.Games;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>What shot does to a ship and what people do about it: holes and the water that comes in by them, torn sails, masts that go over the side, patching, pumping,
    /// going down slowly, and lying at her dock again afterwards as if nothing had been. The game that decides keeps it all in ShipState and tells the others.</summary>
    public partial class Ship
    {
        const byte NHarm = 34, NPatch = 35, NPump = 36;
        public const float PatchTakes = 6f, GoesIn = 95f, PumpsOut = 0.0042f;      // (seconds with planks held to a hole; seconds from too much water to nothing left above it; part of her taken out by one person in a second)

        // ------------------------------------------------------------------ what sailing asks

        float _water, _going; public float Going => _going;
        /// <summary>She is past saving and going down.</summary>
        public bool Sinking => state != null && state.sunk;
        /// <summary>How much deeper she lies than she should (m): by the water in her, and at last because she goes down.</summary>
        public float Settle { get { float deep = plan.height > 1 ? Mathf.Max(plan.height, 20) + 6 : 40; float g = _going; return _water * plan.draft * 0.34f + (g <= 0 ? 0 : g < 0.62f ? Mathf.Lerp(0, plan.draft * 1.15f, Mathf.SmoothStep(0, 1, g / 0.62f)) : Mathf.Lerp(plan.draft * 1.15f, deep, Mathf.Pow((g - 0.62f) / 0.38f, 1.6f))); } }
        /// <summary>What is left of her speed with the water in her (1: all of it).</summary>
        public float Slowed => Sinking ? 0.1f : Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(_water * 1.2f));
        /// <summary>What is left of a sail's pull: 1 whole, 0 in rags or gone with its mast.</summary>
        public float SailWhole(string id)
        {
            var s = plan.sails.Find(q => q.id == id); if (s == null) return 1; if (state.fallen.Contains(s.mast)) return 0; return state.torn.TryGetValue(id, out float t) ? Mathf.Clamp01(1 - t) : 1f;
        }
        /// <summary>How she stands altogether, 0..1.</summary>
        public float Soundness { get { float sail = plan.sails.Count == 0 ? 1 : plan.sails.Average(s => SailWhole(s.id)); return Mathf.Clamp01(Mathf.Min(state.hull, 1 - state.water) * 0.6f + sail * 0.4f); } }
        /// <summary>A good spot to aim at: along her side for the hull, up in the sails for chain.</summary>
        public Vector3 AimSpot(int n, ShipGuns.Load k) { float along = ((n * 0.37f) % 1f - 0.5f) * plan.length * 0.6f; float up = k.hull >= k.sail ? 1.1f : Mathf.Max(6f, plan.height * 0.4f); return transform.TransformPoint(new Vector3(0, up, along)); }

        // ------------------------------------------------------------------ a ball strikes (the game that decides)

        readonly Dictionary<string, float> _mast = new Dictionary<string, float>(); float _toldHarm, _savedHarm, _wasTold = -1; bool _dirty;
        float Tough => Mathf.Clamp(plan.length * plan.beam / 420f, 0.45f, 1.4f);      // (the galleon takes twice what the brig does)
        public struct Struck { public string part, id; public Vector3 at; }

        /// <summary>One ball into her. What came of it, in a few words (null: nothing worth telling).</summary>
        internal string Hurt(string part, string id, Vector3 at, ShipGuns.Kind gun, ShipGuns.Load load)
        {
            if (Sinking || !load.ball) return null; string said = null;
            if (part == "sail" && plan.sails.Any(s => s.id == id)) { state.torn.TryGetValue(id, out float t); float was = t; t = Mathf.Clamp01(t + 0.16f * gun.harm * load.sail / Mathf.Sqrt(Tough)); state.torn[id] = t; if (was < 0.95f && t >= 0.95f) said = "a sail in rags"; }
            else if (part == "mast" && plan.masts.Any(m => m.id == id) && !state.fallen.Contains(id))
            {
                _mast.TryGetValue(id, out float t); t += 0.17f * gun.harm * load.mast / Mathf.Sqrt(Tough); _mast[id] = t;
                if (t >= 1) { state.fallen.Add(id); foreach (var s in plan.sails) if (s.mast == id) state.torn[s.id] = 1; said = "a mast over the side"; } else if (t >= 0.6f) said = "a mast cracked";
            }
            else
            {
                float d = gun.harm * load.hull / Tough; state.hull = Mathf.Clamp01(state.hull - 0.035f * d); if (d < 0.2f) { HarmChanged(); return null; }
                var h = plan.holes.Where(q => !state.holes.Contains(q.id)).OrderBy(q => (ShipPlan.V(q.at) - at).sqrMagnitude).FirstOrDefault();
                bool opens = h != null && (ShipPlan.V(h.at) - at).magnitude < Mathf.Max(3.2f, plan.length * 0.11f) && !plan.holes.Any(q => state.holes.Contains(q.id) && (ShipPlan.V(q.at) - at).magnitude < 0.8f);
                if (opens) { state.holes.Add(h.id); state.patched.Remove(h.id); said = h.below ? "a hole at the waterline" : "a hole in her side"; }
            }
            HarmChanged(); return said;
        }

        // ------------------------------------------------------------------ mending

        /// <summary>What a shipyard asks to put all of it right (¢).</summary>
        public int MendPrice { get { float p = state.holes.Count * 4f + state.patched.Count * 2.5f + (1 - state.hull) * 60f + state.fallen.Count * 35f + state.torn.Where(t => !state.fallen.Contains(plan.sails.Find(s => s.id == t.Key)?.mast)).Sum(t => t.Value * 6f) + state.water * 5f; return Mathf.CeilToInt(p * Mathf.Clamp(plan.length / 50f, 0.5f, 1f)); } }
        /// <summary>Everything whole again (the game that decides).</summary>
        public void Mend() { MendState(state); _mast.Clear(); _water = _going = 0; _dirty = true; HandsPatch = HandsPump = 0; HarmChanged(); }
        public static void MendState(ShipState s) { s.water = 0; s.hull = 1; s.holes.Clear(); s.patched.Clear(); s.fallen.Clear(); s.torn.Clear(); s.sunk = false; }

        /// <summary>A hole made good with planks (the game that decides). It is tight; a shipyard makes it as new.</summary>
        public bool Patch(string hole) { if (!state.holes.Remove(hole)) return false; if (!state.patched.Contains(hole)) state.patched.Add(hole); HarmChanged(); return true; }
        public void AskPatch(string hole) { if (Kitchen.Decides) Patch(hole); else Say(NPatch, key, w => w.Put(hole)); }
        /// <summary>So much water out of her over the side (a part of her whole hold).</summary>
        public void Pumped(float part) { state.water = Mathf.Max(0, state.water - part * PumpScale); }
        float PumpScale => Mathf.Clamp(50f / Mathf.Max(10, plan.length), 0.8f, 1.8f);

        /// <summary>How much water comes in in a second, as a part of her hold: by every hole that is under water, more the deeper it lies and the faster she goes.</summary>
        public float Leaks(out int under)
        {
            float sum = 0; under = 0; float sea = World_Sea; float push = 1 + Mathf.Clamp(Mathf.Abs(Speed), 0, 12) * 0.07f;
            foreach (var id in state.holes)      // (one that is patched lets nothing in)
            {
                var h = plan.holes.Find(q => q.id == id); if (h == null) continue; var w = transform.TransformPoint(ShipPlan.V(h.at)); float deep = sea - w.y; if (Flying) { continue; }
                if (deep <= 0) { deep = 0.18f - Mathf.Abs(deep) * 0.5f; if (!h.below || deep <= 0) continue; }      // (a hole just above the water ships some with every wave)
                under++; sum += Mathf.Sqrt(Mathf.Min(deep, 4f));
            }
            return sum * 0.0019f * PumpScale * push;
        }

        void Leak(float dt)
        {
            if (state.harbor != null && state.water <= 0) return;
            if (Flying) { if (state.water > 0 && state.holes.Count > 0) state.water = Mathf.Max(0, state.water - dt * 0.004f * state.holes.Count); }
            else state.water = Mathf.Clamp01(state.water + Leaks(out _) * dt);
            if (Merchant && state.water > 0.86f && !Merchants.MaySink(key)) state.water = 0.86f;      // (they nearly always limp on)
            if (state.water >= 1 && !Sinking) Sink();
        }

        // the crew with planks and at the pumps
        float _patching;
        void CrewHands(float dt)
        {
            if (HandsPatch > 0)
            {
                if (state.holes.Count == 0) { HandsPatch = 0; _dirty = true; SayAboard("The last hole is closed, Captain."); }
                else { _patching += dt * HandsPatch / 2f / (PatchTakes * 1.7f); if (_patching >= 1) { _patching = 0; Patch(state.holes.OrderBy(i => { var h = plan.holes.Find(q => q.id == i); return h == null ? 0 : transform.TransformPoint(ShipPlan.V(h.at)).y; }).First()); } }
            }
            if (HandsPump > 0) { Pumped(dt * PumpsOut * 0.5f * HandsPump); if (state.water <= 0.002f && Leaks(out _) < 1e-5f) { state.water = 0; HandsPump = 0; SayAboard("All the water is pumped out of her, Captain."); HarmChanged(); } }
        }

        // ------------------------------------------------------------------ going down, and back

        double _sankAt; public static event Action<Ship> Sank;
        /// <summary>She can't be saved: she goes down slowly (the game that decides).</summary>
        public void Sink()
        {
            if (Sinking) return; state.sunk = true; state.water = 1; _volley = null; HandsPatch = HandsPump = 0; SayAboard("She's going down! Leave the ship: there is plenty of time. Jump over the side."); HarmChanged(); Tell_Now();
            ShipLoot.Spill(this); try { Sank?.Invoke(this); } catch (Exception e) { Debug.LogException(e); }
        }
        /// <summary>Down she is: the same ship lies at her dock again, whole, with everything of hers but the cargo.</summary>
        void Back()
        {
            state.cargo.Clear(); MendState(state); state.blackFlag = false; state.anchored = true; _mast.Clear(); _going = 0; _water = 0;
            if (Merchant) { Merchants.Lost(this); return; }
            ShipFights.Home(this);
        }

        partial void HarmTick(float dt) { using (ShipCost.Took(ShipCost.Of.Harm)) HarmNow(dt); }
        void HarmNow(float dt)
        {
            if (Kitchen.Decides)
            {
                if (!Sinking) { Leak(dt); CrewHands(dt); } else if (_going >= 1) { Back(); return; }
                if (_dirty && Time.time > _toldHarm + 0.25f || Mathf.Abs(state.water - _wasTold) > 0.01f && Time.time > _toldHarm + 1f) Tell_Now();
                if (_savedHarm > 0 && Time.time > _savedHarm) { _savedHarm = 0; if (!Merchant) ShipFights.Keep(state); }
            }
            _water = Mathf.MoveTowards(_water, state.water, dt * 0.05f); _going = Sinking ? Mathf.Min(1, _going + dt / GoesIn) : Mathf.MoveTowards(_going, 0, dt); WarnTick(); PumpTick(dt); PatchTick(dt); Leaving();
            if (NetGame.Headless) return; ShowHarm(dt);
        }
        /// <summary>For a test: the clock of her going down run on.</summary>
        internal void GoingForTest(float g) => _going = g;
        partial void HarmGone() { foreach (var h in _holes.Values) if (h.at != null) Destroy(h.at.gameObject); _holes.Clear(); if (PumpShip == this) PumpShip = null; }

        void HarmChanged() { _dirty = true; if (_savedHarm <= 0) _savedHarm = Time.time + 3f; }
        void Tell_Now()
        {
            _dirty = false; _toldHarm = Time.time; _wasTold = state.water; if (NetGame.Instance == null || !NetGame.Instance.InRoom) return; Say(NHarm, key, WriteHarm);
        }
        /// <summary>How she fares, for a game that has just come in.</summary>
        public void TellHarm() { if (Kitchen.Decides) Tell_Now(); }
        internal void WriteHarm(NetDataWriter w)
        {
            w.Put(state.water); w.Put(state.hull); w.Put(state.sunk); w.Put(state.blackFlag); w.Put(_going); w.Put((byte)Mathf.Clamp(HandsPatch, 0, 255)); w.Put((byte)Mathf.Clamp(HandsPump, 0, 255)); void L(List<string> l) { w.Put((byte)Mathf.Min(255, l.Count)); foreach (var s in l.Take(255)) w.Put(s); }
            L(state.holes); L(state.patched); L(state.fallen); w.Put((byte)Mathf.Min(255, state.torn.Count)); foreach (var t in state.torn.Take(255)) { w.Put(t.Key); w.Put((byte)Mathf.RoundToInt(Mathf.Clamp01(t.Value) * 255)); }
        }
        internal void ReadHarm(NetDataReader r)
        {
            state.water = Mathf.Clamp01(r.GetFloat()); state.hull = Mathf.Clamp01(r.GetFloat()); state.sunk = r.GetBool(); state.blackFlag = r.GetBool(); float g = r.GetFloat(); HandsPatch = r.GetByte(); HandsPump = r.GetByte(); if (state.sunk && Mathf.Abs(g - _going) > 0.05f) _going = g;
            void L(List<string> l) { l.Clear(); int n = r.GetByte(); for (int i = 0; i < n; i++) l.Add(r.GetString(60)); } L(state.holes); L(state.patched); L(state.fallen); state.torn.Clear(); int k = r.GetByte(); for (int i = 0; i < k; i++) { string id = r.GetString(60); state.torn[id] = r.GetByte() / 255f; }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void HarmEars()
        {
            Ears[NHarm] = (from, k, r) => { var s = Of(k); if (s != null && !Kitchen.Decides && ShipFights.FromHost(from)) s.ReadHarm(r); };
            Ears[NPatch] = (from, k, r) => { string h = r.GetString(60); var s = Of(k); if (s != null && Kitchen.Decides) s.Patch(h); };
            Ears[NPump] = (from, k, r) => { byte i = r.GetByte(); float secs = Mathf.Clamp(r.GetFloat(), 0, 2.5f); var s = Of(k); if (s == null) return; if (i < s._pumps.Count) s._pumps[i].until = Time.time + 1.6f; if (Kitchen.Decides) s.Pumped(secs * PumpsOut); };
        }

        float _warned = 0; bool _warnSunk;
        void WarnTick()
        {
            var me = Media.Radio.LocalPlayer(); if (me == null || me.Aboard != this) { _warned = state.water; return; }
            if (state.water < _warned - 0.1f) _warned = state.water;
            foreach (float at in new[] { 0.02f, 0.25f, 0.5f, 0.75f }) if (_warned < at && state.water >= at) { _warned = state.water; ShipFights.Words(at < 0.1f ? $"Water is coming in below. Planks to the holes: hold {Controls.Name("use")} on one, and there are pumps in the hold." : $"She is {state.water * 100:0}% full of water.{(at > 0.6f ? " Patch and pump, or she will go down." : "")}"); break; }
        }

        /// <summary>How far she goes down before the sea is over the heads of those below decks: some 38 seconds, half as long again as the longest way up to the open deck takes at a walk.</summary>
        const float FillsAt = 0.4f;
        /// <summary>From here on the sea is seen to stand in her (until then her hull still keeps it out, while people climb up).</summary>
        public bool Flooded => Sinking && _going > 0.2f;
        bool Below(Vector3 at) { var n = ShipPath.Ready(plan); int c = n == null ? -1 : n.Near(at, 0.9f); return c >= 0 && !n.sky[c]; }
        /// <summary>Whoever is still aboard when the sea comes over the floor they stand on swims, safe and sound. The hold always lies under the sea outside: down there it is the clock that counts.</summary>
        void Leaving()
        {
            if (!Sinking && _water < 0.97f) return; var me = Media.Radio.LocalPlayer(); if (me == null || me.Aboard != this) return; float sea = World_Sea; if (!Sinking || _going < 0.9f && (transform.TransformPoint(me.AboardAt).y > sea - 0.55f || _going < FillsAt && Below(me.AboardAt))) return;
            var l = me.AboardAt; float side = l.x >= 0 ? 1 : -1; var to = transform.TransformPoint(new Vector3(side * (plan.beam / 2 + 2.6f), 0, l.z)); to.y = sea - 0.9f; me.Overboard(to); ShipFights.Words("The ship is gone from under you. You're swimming, safe and sound: her small boat is close by.");
        }

        // ------------------------------------------------------------------ the pumps

        sealed class PumpAt { public ShipPlan.Place p; public int spot; public Transform node; public Quaternion rest; public float until, phase; public bool Going => Time.time < until; }
        readonly List<PumpAt> _pumps = new List<PumpAt>(); float _pumpOwed, _pumpTold;
        void PumpsMade() { foreach (var p in plan.Of("pump")) { var n = Node(p.node); _pumps.Add(new PumpAt { p = p, spot = spots.Count, node = n, rest = n != null ? n.localRotation : Quaternion.identity }); spots.Add(new Spot { at = p.At, yaw = p.yaw }); } }
        public int Pumps => _pumps.Count; public int PumpSpot(int i) => _pumps[i].spot; public bool AtPump(int spot) => _pumps.Any(p => p.spot == spot);
        public static bool AiPump;
        void PumpTick(float dt)
        {
            var me = Media.Radio.LocalPlayer(); PumpAt mine = null; if (me != null && me.Aboard == this && me.AboardSpot >= 0) foreach (var p in _pumps) if (p.spot == me.AboardSpot) mine = p;
            if (mine != null && PumpShip != this) { PumpShip = this; if (!me.aiDriven) GamesHub.Hint($"Hold {Controls.Name("forward")} to pump. {Controls.Name("use")} lets go of the handle.", 4f); } else if (mine == null && PumpShip == this) PumpShip = null;
            if (mine != null && (me.aiDriven ? AiPump : Free(me) && (Controls.Held("forward") || Controls.Held("fire"))) && !Sinking)
            {
                mine.until = Time.time + 0.4f; _pumpOwed += dt; if (Time.time > _pumpTold) { _pumpTold = Time.time + 0.7f; float o = _pumpOwed; _pumpOwed = 0; if (Kitchen.Decides) Pumped(o * PumpsOut); byte i = (byte)_pumps.IndexOf(mine); Say(NPump, key, w => { w.Put(i); w.Put(o); }); }
            }
            foreach (var p in _pumps) { bool on = p.Going || HandsPump > _pumps.IndexOf(p); if (!on) continue; float was = p.phase; p.phase += dt * 3.4f; if (p.node != null) p.node.localRotation = p.rest * Quaternion.Euler(Mathf.Sin(p.phase) * 16f, 0, 0); if (Mathf.FloorToInt(was / (Mathf.PI * 2)) != Mathf.FloorToInt(p.phase / (Mathf.PI * 2))) GunSounds.Play("pump", transform.TransformPoint(p.p.At), 0.45f); }
        }

        // ------------------------------------------------------------------ the holes, and planks held to them

        public sealed class HoleAt : MonoBehaviour, IUsable, IWorded { public Ship ship; public string id; public string Word(FirstPersonController me) => ship.state.holes.Contains(id) ? "hold planks to it" : null; public void Use(FirstPersonController by) { if (ship.state.holes.Contains(id)) ship.BeginPatch(id); } }
        struct HoleSeen { public Transform at, open, patch; public bool wasOpen, wasPatched; }
        readonly Dictionary<string, HoleSeen> _holes = new Dictionary<string, HoleSeen>(); public static Ship PatchShip; public static string PatchHole; public static float PatchPart;
        partial void HarmMade()
        {
            _water = state.water; foreach (var h in plan.holes)
            {
                var n = Node(h.node); var p = Node(h.patch); if (n != null) n.gameObject.SetActive(false); if (p != null) p.gameObject.SetActive(false); var go = new GameObject("hole " + h.id); go.transform.SetParent(transform, false); var inward = h.normal != null ? ShipPlan.V(h.normal) : new Vector3(Mathf.Sign(h.at[0]), 0, 0);
                go.transform.localPosition = ShipPlan.V(h.at) - inward.normalized * 0.45f; var b = go.AddComponent<BoxCollider>(); b.size = Vector3.one * 0.95f; var u = go.AddComponent<HoleAt>(); u.ship = this; u.id = h.id; go.SetActive(false); _holes[h.id] = new HoleSeen { at = go.transform, open = n, patch = p };
            }
            foreach (var m in plan.masts) { var b = Node(m.broken); if (b != null) b.gameObject.SetActive(false); if (state.fallen.Contains(m.id)) Felled(m, true); }
            HolesShown();
        }
        public Vector3 HoleIn(string id) => _holes.TryGetValue(id, out var h) ? h.at.localPosition : Vector3.zero;
        public void BeginPatch(string id) { if (PatchHole == id) return; PatchShip = this; PatchHole = id; PatchPart = 0; GunSounds.Play("planks", transform.TransformPoint(HoleIn(id)), 0.6f); var me = Media.Radio.LocalPlayer(); if (me != null && !me.aiDriven) GamesHub.Hint($"Keep holding {Controls.Name("use")}: planks against the hole", 2.5f); }
        public static bool AiPatch;
        void PatchTick(float dt)
        {
            HolesShown(); if (PatchShip != this || PatchHole == null) return; var me = Media.Radio.LocalPlayer(); var at = HoleIn(PatchHole); bool gone = me == null || me.Aboard != this || !state.holes.Contains(PatchHole) || new Vector2(me.AboardAt.x - at.x, me.AboardAt.z - at.z).magnitude > 2.8f;
            bool hold = !gone && (me.aiDriven ? AiPatch : Free(me) && Controls.Held("use")); float was = PatchPart; int others = 0; if (!gone) foreach (var a in Aboard()) if (a.name != null && (a.local - at).sqrMagnitude < 4f) others++;
            if (hold) { PatchPart += dt / PatchTakes * (1 + 0.6f * Mathf.Min(2, others)); if (Mathf.FloorToInt(was * 5) != Mathf.FloorToInt(PatchPart * 5)) GunSounds.Play("hammer", transform.TransformPoint(at), 0.5f); } else PatchPart -= dt * 0.5f;
            if (gone || PatchPart < 0) { PatchHole = null; PatchShip = null; PatchPart = 0; return; }
            if (PatchPart >= 1) { AskPatch(PatchHole); PatchHole = null; PatchShip = null; PatchPart = 0; if (!me.aiDriven) GamesHub.Hint(state.holes.Count > 1 ? $"Tight. {state.holes.Count - 1} more to go" : "Tight. That was the last one", 2.5f); }
        }
        int _holesSeen = -1;
        void HolesShown()
        {
            int sum = state.holes.Count * 1000 + state.patched.Count; foreach (var i in state.holes) sum = sum * 31 + i.GetHashCode(); if (sum == _holesSeen) return; _holesSeen = sum;
            foreach (var id in _holes.Keys.ToList())
            {
                var h = _holes[id]; bool o = state.holes.Contains(id), p = !o && state.patched.Contains(id); h.at.gameObject.SetActive(o); if (h.open != null) h.open.gameObject.SetActive(o || p); if (h.patch != null) h.patch.gameObject.SetActive(p); h.wasOpen = o; h.wasPatched = p; _holes[id] = h;
            }
        }

        // ------------------------------------------------------------------ masts

        sealed class Falling { public ShipPlan.Mast m; public Transform t; public Vector3 pos; public Quaternion rot; public float age, side, gone; public Vector3 flag; public bool wet; }
        readonly List<Falling> _falls = new List<Falling>(); readonly HashSet<string> _felled = new HashSet<string>();
        void Felled(ShipPlan.Mast m, bool atOnce)
        {
            _felled.Add(m.id); var t = Node(m.node); var b = Node(m.broken); if (b != null) b.gameObject.SetActive(true); if (t == null) return; if (atOnce) { t.gameObject.SetActive(false); return; }
            _falls.Add(new Falling { m = m, t = t, pos = t.localPosition, rot = t.localRotation, side = Heel >= 0 ? 1 : -1, gone = m.breaks + plan.beam * 1.6f + 2, flag = _clothAt != null ? t.InverseTransformPoint(_clothAt.position) : Vector3.zero }); GunSounds.Play("mast", transform.TransformPoint(ShipPlan.V(m.foot) + Vector3.up * m.breaks), 1f, 1f, 260f);
        }
        /// <summary>How far over a mast has come, 0 to 1: it leans slowly, goes on at one calm pace (some 7 degrees a second, so that yards and canvas never sweep by) and comes to rest on the water.</summary>
        internal const float FallTakes = 22f; const float FallsTo = 108f, Settles = 0.35f, Rests = 0.25f;
        internal static float Fallen(float age) { float t = Mathf.Clamp01(age / FallTakes), v = 1 / (1 - (Settles + Rests) / 2); return t < Settles ? v * t * t / (2 * Settles) : t < 1 - Rests ? v * (t - Settles / 2) : 1 - v * (1 - t) * (1 - t) / (2 * Rests); }
        void ShowHarm(float dt)
        {
            foreach (var m in plan.masts)
            {
                bool f = state.fallen.Contains(m.id), w = _felled.Contains(m.id); if (f && !w) Felled(m, false);
                else if (!f && w) { _felled.Remove(m.id); var t = Node(m.node); var x = _falls.Find(q => q.m == m); if (x != null) { t.localPosition = x.pos; t.localRotation = x.rot; _falls.Remove(x); } if (t != null) t.gameObject.SetActive(true); var b = Node(m.broken); if (b != null) b.gameObject.SetActive(false); }
            }
            for (int i = _falls.Count - 1; i >= 0; i--)
            {
                // it leans, slowly at first, goes over the side and slides under, all of it as one piece
                var x = _falls[i]; x.age += dt; float k = Fallen(x.age), under = Mathf.Max(0, x.age - FallTakes * 0.9f), down = 1.2f * (under - 2 * (1 - Mathf.Exp(-under / 2))); x.t.localRotation = Quaternion.AngleAxis(-x.side * FallsTo * k, Vector3.forward) * x.rot; x.t.localPosition = x.pos + new Vector3(x.side * (plan.beam * 0.42f * k + down * 0.2f), -down, 0);
                if (!x.wet && k >= 0.72f) { x.wet = true; var at = transform.TransformPoint(new Vector3(x.side * (plan.beam * 0.5f + 6f), 0, x.m.foot[2])); at.y = World_Sea; for (int q = 0; q < 3; q++) World.Water.Splash(at + transform.right * x.side * q * 3f, ShipShot.Drops); ShipSmoke.Spray(at, 1.4f); GunSounds.Play("splash", at, 1f, 0.8f, 260f); }
                if (down > x.gone) { x.t.gameObject.SetActive(false); x.t.localPosition = x.pos; x.t.localRotation = x.rot; _falls.RemoveAt(i); }
            }
            // water one can see running in: a slow stream and a wet sound by each hole under water (only from aboard)
            if (Under == this && Time.time > _drip) { _drip = Time.time + 2.6f; string near = null; float bd = 90; var e = Drone.Eye; foreach (var id in state.holes) { var p = transform.TransformPoint(HoleIn(id)); float d = (p - e).sqrMagnitude; if (p.y < World_Sea + 0.2f && d < bd) { bd = d; near = id; } } if (near != null) GunSounds.Play("leak", transform.TransformPoint(HoleIn(near)), 0.45f, 1f, 12f); }
        }
        float _drip;
    }
}
