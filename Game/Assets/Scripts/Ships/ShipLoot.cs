using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Fly;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    public partial class Ship
    {
        /// <summary>The ship she is held alongside to by grappling hooks (null: none). A merchant is then placed by ShipLoot.Hold; the other hardly moves.</summary>
        public Ship Grappled;
        /// <summary>The outermost spot of her open deck on a side (1 starboard, -1 port) near this place along her: where one steps across. False: no deck there.</summary>
        public bool Edge(int side, float z, out Vector3 at)
        {
            at = default; bool any = false; for (int k = 0; k < 9 && !any; k++) { float zz = z + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * 0.7f; for (float x = plan.beam / 2; x > plan.beam * 0.12f && !any; x -= 0.15f) { float best = -99; foreach (var l in plan.levels) if (l.At(side * x, zz, out float y) && y > best && y < plan.height * 0.45f) best = y; if (best > 0.6f) { at = new Vector3(side * x, best, zz); any = true; } } } return any;
        }
    }

    /// <summary>
    /// What one takes from a merchant that has struck, and how: hooks hold the two ships together, planks go across, and over one walks. A stack in her hold is swung across to
    /// the robbers' own hold (Use on it, or the crew does it all on "plunder"), her strongbox holds money and now and then a treasure map. And what floats up when a ship goes
    /// down: barrels and crates that anybody can fish out.
    /// </summary>
    public static class ShipLoot
    {
        const byte NHold = 43, NFloat = 46, NFished = 47, NBoat = 48; public const float Hooks = 15f;

        // ------------------------------------------------------------------ side by side

        /// <summary>How far there is between two hulls (m).</summary>
        public static float Gap(Ship a, Ship b) { if (a == null || b == null) return 9999; Vector3 pa = a.transform.position, pb = b.transform.position, u = Quaternion.Euler(0, a.Yaw, 0) * Vector3.forward, w = Quaternion.Euler(0, b.Yaw, 0) * Vector3.forward; pa.y = pb.y = 0; float la = (a.plan.length - a.plan.beam) / 2, lb = (b.plan.length - b.plan.beam) / 2; Ship.Nearest(pa - u * la, pa + u * la, pb - w * lb, pb + w * lb, out var p, out var q); return Mathf.Max(0, (p - q).magnitude - (a.plan.beam + b.plan.beam) / 2); }
        /// <summary>A ship close by that hooks could be thrown to, and why not yet (null: throw them).</summary>
        public static Ship Beside(Ship s, out string why)
        {
            why = "There's no ship close enough for the hooks."; Ship best = null; float bd = 60; foreach (var o in Ship.All) { if (o == null || o == s || o.Sinking || (o.transform.position - s.transform.position).sqrMagnitude > 140 * 140) continue; float g = Gap(s, o); if (g < bd) { bd = g; best = o; } }
            if (best == null) return null; if (best.Merchant && !Merchants.Struck(best)) { why = $"{ShipFights.Cap(ShipFights.NameOf(best))} won't have that while she can still sail."; return null; } if (s.Flying || best.Flying) { why = "Not in the air."; return null; } if (!string.IsNullOrEmpty(s.state.harbor) || !string.IsNullOrEmpty(best.state.harbor)) { why = "Not at a berth."; return null; }
            if (bd > Hooks) { why = $"{UI.Units.Text($"{bd:0} m")} between you still. Bring her closer."; return best; } var v = s.Velocity - best.Velocity; v.y = 0; if (v.magnitude > 3.2f) { why = "Too fast for the hooks. Take in sail first."; return best; } why = null; return best;
        }
        /// <summary>The hooks fly over and she is held (the game that decides). What is said.</summary>
        public static string Grapple(Ship s)
        {
            if (s.Grappled != null) return "She is held already."; var o = Beside(s, out var why); if (why != null) return why; Set(s, o); s.Do("stop"); s.Do("sails", "furled"); Debug.Log($"[Ships] {s.key} throws her hooks to {o.key}, crew {s.state.crew}"); GunSounds.Play("hook", (s.transform.position + o.transform.position) / 2 + Vector3.up * 3, 0.8f, 1, 80); TellHold(s); return $"Hooks across! {ShipFights.Cap(ShipFights.NameOf(o))} is held alongside. Planks are out: walk to them and step across.";
        }
        public static string CastOff(Ship s, string why = "by order") { var o = s.Grappled; if (o == null) return null; Debug.Log($"[Ships] {s.key} and {o.key} part, {why}"); Set(s, null); TellHold(s); TellHold(o); return "Hooks in, planks in. She is free."; }
        static void Set(Ship a, Ship b) { if (a.Grappled != null && a.Grappled != b) { a.Grappled.Grappled = null; } a.Grappled = b; if (b != null) { if (b.Grappled != null && b.Grappled != a) b.Grappled.Grappled = null; b.Grappled = a; } }
        public static void TellHold(Ship s) { string o = s.Grappled != null ? s.Grappled.key : ""; Ship.Say(NHold, s.key, w => w.Put(o)); }

        /// <summary>Every frame, once sailing has placed her: a merchant on the hooks comes gently alongside and stays there.</summary>
        public static void Hold(Ship s, float dt)
        {
            var o = s.Grappled; if (ReferenceEquals(o, null)) return; if (o == null || o.Sinking || s.Sinking || o.Flying || s.Flying || o.Grappled != s) { if (o != null && o.Grappled == s) o.Grappled = null; s.Grappled = null; if (Kitchen.Decides) TellHold(s); return; }
            if (Kitchen.Decides && !s.Merchant && s.SailWant > 0.3f && s.SailSet > 0.2f) { s.SayAboard("Hooks in: she makes sail."); CastOff(s, $"{s.key} makes sail{(s.PilotOn ? " (autopilot)" : "")}"); return; }      // (setting sail is casting off)
            if (!s.Merchant) return; var l = o.transform.InverseTransformPoint(s.transform.position); int side = l.x >= 0 ? 1 : -1; float far = (o.plan.beam + s.plan.beam) / 2 + 0.7f, z = Mathf.Clamp(l.z, -o.plan.length * 0.18f, o.plan.length * 0.18f); var to = o.transform.position + Quaternion.Euler(0, o.Yaw, 0) * new Vector3(side * far, 0, z); var p = s.transform.position; to.y = p.y; p = Vector3.MoveTowards(p, to, dt * Mathf.Clamp((to - p).magnitude * 0.5f, 0.25f, 1.8f));
            float off = Mathf.DeltaAngle(s.Yaw, o.Yaw), aim = Mathf.Abs(off) > 90 ? o.Yaw + 180 : o.Yaw, yaw = Mathf.MoveTowardsAngle(s.Yaw, aim, dt * Mathf.Clamp(Mathf.Abs(Mathf.DeltaAngle(s.Yaw, aim)) * 0.4f, 0.3f, 4f)); var e = s.transform.eulerAngles; s.Yaw = Mathf.Repeat(yaw, 360); s.transform.SetPositionAndRotation(p, Quaternion.Euler(e.x, yaw, e.z));
        }

        // ------------------------------------------------------------------ the planks across, and stepping over

        /// <summary>At the rail towards a ship alongside: throws the hooks, or steps over.</summary>
        public sealed class Across : MonoBehaviour, IUsable, IWorded
        {
            public Ship on; public Ship to; public Vector3 land;
            public string Word(FirstPersonController me) => on == null || to == null ? null : on.Grappled == to ? $"step across to {ShipFights.NameOf(to)}" : "throw the grappling hooks";
            public void Use(FirstPersonController by) { if (on == null || to == null) return; if (on.Grappled == to) by.StepOver(to, land); else { string a = on.GunOrder("grapple"); if (!string.IsNullOrEmpty(a)) ShipFights.Words(a); } }
        }
        static Across _across; static Transform _planks; static float _look; static Ship _pa, _pb; static Vector3 _la, _lb; static readonly List<Transform> _ropes = new List<Transform>();

        /// <summary>Where one crosses between two ships held together: a spot at each rail, in their own spaces.</summary>
        public static bool Crossing(Ship a, Ship b, out Vector3 la, out Vector3 lb)
        {
            la = lb = default; if (a == null || b == null) return false; int sa = a.transform.InverseTransformPoint(b.transform.position).x >= 0 ? 1 : -1, sb = b.transform.InverseTransformPoint(a.transform.position).x >= 0 ? 1 : -1; float best = 1e9f;
            for (int i = -6; i <= 6; i++) { if (!a.Edge(sa, i * a.plan.length * 0.045f, out var p)) continue; var w = a.transform.TransformPoint(p); float z = b.transform.InverseTransformPoint(w).z; if (Mathf.Abs(z) > b.plan.length * 0.36f || !b.Edge(sb, z, out var q)) continue; var d = b.transform.TransformPoint(q) - w; float s = d.magnitude + Mathf.Abs(d.y) * 1.5f + Mathf.Abs(i) * 0.05f; if (s < best) { best = s; la = p; lb = q; } }
            return best < 14;
        }

        public static void Tick(float dt)
        {
            Wrap(); Crew(); Drift(); var me = Media.Radio.LocalPlayer(); var u = me != null ? me.Aboard as Ship : null;
            if (Time.time > _look)
            {
                _look = Time.time + 0.4f; Ship to = null; Vector3 a = default, b = default; bool cross = false; if (u != null && !me.aiDriven) { to = u.Grappled; if (to == null) { to = Beside(u, out var why); if (why != null) to = null; } if (to != null) cross = Crossing(u, to, out a, out b); }
                if (_across == null && cross) { var go = new GameObject("across"); _across = go.AddComponent<Across>(); var x = go.AddComponent<BoxCollider>(); x.size = new Vector3(1.1f, 1.5f, 1.6f); x.center = new Vector3(0, 0.9f, 0); }
                if (_across != null) { _across.gameObject.SetActive(cross); if (cross) { _across.on = u; _across.to = to; _across.land = b; _across.transform.SetParent(u.transform, false); _across.transform.localPosition = a + new Vector3(Mathf.Sign(a.x) * 0.75f, 0, 0); } else _across.transform.SetParent(null, false); }
                Planks();
            }
            Lay();
        }
        // the planks and ropes between the nearest pair of ships that hold each other
        static void Planks()
        {
            if (NetGame.Headless || Town.Town.Blind) return; Ship a = null; float bd = 300 * 300; foreach (var s in Ship.All) if (s != null && s.Grappled != null && !s.Merchant) { float d = (s.transform.position - Drone.Eye).sqrMagnitude; if (d < bd) { bd = d; a = s; } } var b = a != null ? a.Grappled : null;
            if (b == null || !Crossing(a, b, out _la, out _lb)) { _pa = _pb = null; if (_planks != null) _planks.gameObject.SetActive(false); foreach (var r in _ropes) r.gameObject.SetActive(false); return; } _pa = a; _pb = b;
            if (_planks == null) { var wood = GunView.Plain(new Color(0.55f, 0.38f, 0.22f)); _planks = new GameObject("boarding planks").transform; for (int i = 0; i < 2; i++) { var g = new GameObject("plank"); g.transform.SetParent(_planks, false); g.transform.localPosition = new Vector3((i - 0.5f) * 0.36f, i * 0.004f, 0); g.AddComponent<MeshFilter>().sharedMesh = GunView.Plank(); g.AddComponent<MeshRenderer>().sharedMaterial = wood; } for (int i = 0; i < 3; i++) { var g = new GameObject("grappling rope"); g.AddComponent<MeshFilter>().sharedMesh = GunView.Rope(); g.AddComponent<MeshRenderer>().sharedMaterial = GunView.Plain(new Color(0.62f, 0.52f, 0.36f)); _ropes.Add(g.transform); } }
            _planks.gameObject.SetActive(true); foreach (var r in _ropes) r.gameObject.SetActive(true);
        }
        static void Lay()
        {
            if (_pa == null || _pb == null || _planks == null) return; Vector3 p = _pa.transform.TransformPoint(_la + Vector3.up * 0.95f), q = _pb.transform.TransformPoint(_lb + Vector3.up * 0.95f); Between(_planks, p, q, 0.9f);      // (from rail to rail)
            for (int i = 0; i < _ropes.Count; i++) { float o = (i - 1) * 4.5f + 1.7f; Between(_ropes[i], _pa.transform.TransformPoint(_la + new Vector3(0, 0.9f, o)), _pb.transform.TransformPoint(_lb + new Vector3(0, 0.75f, Mathf.Abs(Mathf.DeltaAngle(_pa.Yaw, _pb.Yaw)) > 90 ? -o : o)), 0); }
        }
        static void Between(Transform t, Vector3 p, Vector3 q, float more) { var d = q - p; float l = d.magnitude; if (l < 0.05f) return; t.SetPositionAndRotation((p + q) / 2, Quaternion.LookRotation(d / l, Vector3.up)); t.localScale = new Vector3(1, 1, l + more); }

        // ------------------------------------------------------------------ taking it

        /// <summary>May they help themselves aboard this merchant: she has struck and a ship holds her.</summary>
        public static bool MayTake(ShipState s) { var m = Ship.Of(s?.key); return m != null && m.Merchant && Merchants.Struck(m) && m.Grappled != null; }
        static System.Func<string, byte, JObject, (bool, string)> _mine;
        static void Wrap()
        {
            if (!ShipAsk.On.TryGetValue("unload", out var old) || old == _mine) return; _mine = (who, from, a) =>
            {
                var s = ShipBook.Of(a.S("ship")); var m = s != null ? Ship.Of(s.key) : null; if (m == null || !m.Merchant) return old(who, from, a); if (!Merchants.Struck(m)) return (false, "Hands off! Her crew is watching."); if (m.Grappled == null) return (false, "There's no ship alongside to swing it over to. Grapple her first."); string good = a.S("good"); if (good == null) return (false, "That's of no use to anybody.");
                int n = Swing(m, m.Grappled, good, 999); return n > 0 ? (true, $"{(n == 1 ? "A crate" : n + " crates")} of {ShipTrade.Name(good).ToLowerInvariant()}, swung across into your hold.") : (false, "Your own hold is full.");
            }; ShipAsk.On["unload"] = _mine;
            ShipAsk.On["strongbox"] = (who, from, a) => { var m = Ship.Of(a.S("ship")); return m == null || !MayTake(m.state) ? (false, "It's locked, and her crew is watching.") : Strongbox(m, who); };
            ShipAsk.On["fish"] = (who, from, a) => Fished(a.I("id"), who);
        }
        /// <summary>So many crates of a good from one hold into the other. How many went.</summary>
        static int Swing(Ship from, Ship to, string good, int most) { int have = ShipTrade.Count(from.state, good); int n = to.AddCargo(good, Mathf.Min(have, most)); if (n > 0) { from.TakeCargo(good, n); Merchants.Of(from)?.shy.TryAdd(to.key, Craft.Now + 3 * 3600); } return n; }
        /// <summary>Her strongbox: the money goes to whoever opens it, a map to them too.</summary>
        public static (bool, string) Strongbox(Ship m, string who)
        {
            var k = m.state.look.more; bool any = false; string said = ""; if (k.TryGetValue("purse", out var p) && float.TryParse(p, out float money) && money > 0) { Wallet.Earn(who, money, $"out of {ShipFights.NameOf(m)}'s strongbox"); k.Remove("purse"); said = $"{Food.Money(money)} in coins"; any = true; }
            if (k.Remove("map")) { string map = ShipTreasure.GiveMap(who); if (map != null) { said += (any ? ", and " : "") + map; any = true; } }
            if (!any) return (false, "Empty. Not even a button."); ShipBook.Changed(m.state); return (true, "In her strongbox: " + said + ".");
        }
        public sealed class Box_ : MonoBehaviour, IUsable, IWorded { public Ship ship; public string Word(FirstPersonController me) => Merchants.Struck(ship) && ship.state.look.more.ContainsKey("purse") ? "open her strongbox" : null; public void Use(FirstPersonController by) => ShipAsk.Send("strongbox", new JObject { ["ship"] = ship.key }); }
        /// <summary>Puts the strongbox's lid under a merchant's captain's hand (in every game).</summary>
        public static void BoxFor(Ship s) { if (!s.Merchant) return; var c = s.plan.Of("chest").FirstOrDefault() ?? s.plan.Of("map_table").FirstOrDefault() ?? s.plan.Of("helm").FirstOrDefault(); if (c == null) return; var go = new GameObject("strongbox"); go.transform.SetParent(s.transform, false); go.transform.localPosition = c.At; var b = go.AddComponent<BoxCollider>(); b.size = new Vector3(1f, 0.8f, 0.8f); b.center = new Vector3(0, 0.4f, 0); go.AddComponent<Box_>().ship = s; }

        // the crew carries everything over, a crate at a time, the best first
        static readonly Dictionary<string, (float next, int n)> _plunder = new Dictionary<string, (float, int)>();
        public static string Plunder(Ship s) { var o = s.Grappled; if (o == null || !o.Merchant) return "There's nobody alongside to rob, Captain."; if (s.state.crew < 1) return "There's no hired crew aboard to carry it. Step across and use the stacks in her hold."; _plunder[s.key] = (Time.time + 2, 0); return "Aye! Over they go, the best of it first."; }
        static void Crew()
        {
            if (!Kitchen.Decides || _plunder.Count == 0) return; foreach (var k in _plunder.Keys.ToList())
            {
                var (next, n) = _plunder[k]; if (Time.time < next) continue; var s = Ship.Of(k); var o = s != null ? s.Grappled : null; if (o == null) { _plunder.Remove(k); if (s != null && n > 0) s.SayAboard($"{n} crates taken over in all."); continue; }
                var c = o.state.cargo.Where(q => q.n > 0).OrderByDescending(q => (ShipTrade.Good(q.id)?.price ?? 0) / Mathf.Max(1, ShipTrade.Good(q.id)?.size ?? 1)).ToList(); int went = 0; foreach (var q in c) { went = Swing(o, s, q.id, 1); if (went > 0) break; }
                if (went == 0) { _plunder.Remove(k); s.SayAboard(c.Count == 0 ? $"Her hold is empty now. {n} crates in all." : $"Our hold is full, Captain. {n} crates in all."); continue; } _plunder[k] = (Time.time + 2.6f / Mathf.Clamp(s.state.crew * 0.35f, 1, 4), n + 1);
            }
        }

        // ------------------------------------------------------------------ what floats up

        sealed class Float { public int id; public string good; public Vector3 at; public float until; public GameObject go; public float seed; }
        static readonly Dictionary<int, Float> _afloat = new Dictionary<int, Float>(); static int _n; static float _fish; public static int Afloat => _afloat.Count;
        public sealed class FloatUse : MonoBehaviour, IUsable, IWorded { public int id; public string good; public string Word(FirstPersonController me) => $"fish out ({ShipTrade.Name(good).ToLowerInvariant()})"; public void Use(FirstPersonController by) => ShipAsk.Send("fish", new JObject { ["id"] = id }); }

        /// <summary>She goes down: some of what she carried comes up again, and her own small boat waits for whoever is swimming (the game that decides).</summary>
        public static void Spill(Ship s)
        {
            var l = new List<string>(); foreach (var c in s.state.cargo) for (int i = 0; i < c.n; i++) if (Random.value < 0.4f) l.Add(c.id); foreach (var g in l.OrderBy(_ => Random.value).Take(12)) { var o = Random.insideUnitCircle * (s.plan.beam + 9f); var p = s.transform.TransformPoint(new Vector3(Mathf.Sign(o.x) * (s.plan.beam * 0.6f + Mathf.Abs(o.x)), 0, o.y * 2)); p.y = Ship.World_Sea; Put(++_n, g, p, 2400); }
            var b = s.transform.TransformPoint(new Vector3(s.plan.beam / 2 + 8, 0, 0)); if (s.Aboard().Any() || !s.Merchant) { MakeBoat(s.key, b, s.Yaw); float yaw = s.Yaw; Ship.Say(NBoat, s.key, w => { w.Put(b.x); w.Put(b.z); w.Put(yaw); }); } TellAfloat();
        }
        public static void Put(int id, string good, Vector3 at, float secs)
        {
            if (_afloat.ContainsKey(id)) return; var f = new Float { id = id, good = good, at = at, until = Time.time + secs, seed = id * 1.7f % 6.28f }; f.go = new GameObject("afloat " + good); var b = f.go.AddComponent<BoxCollider>(); b.size = new Vector3(1.0f, 0.9f, 1.0f); var u = f.go.AddComponent<FloatUse>(); u.id = id; u.good = good; f.go.transform.position = at;
            if (!NetGame.Headless && !Town.Town.Blind) { var m = ShipSmall.Model(ShipTrade.Good(good)?.kind ?? "crate"); if (m != null) { m.transform.SetParent(f.go.transform, false); m.transform.localPosition = new Vector3(0, -0.3f, 0); m.transform.localRotation = Quaternion.Euler(0, id * 47, good.Length % 2 == 0 ? 74 : 8); } } _afloat[id] = f;
        }
        static void Drift()
        {
            if (_afloat.Count == 0) return; var me = Media.Radio.LocalPlayer(); int gone = -1, reach = -1; foreach (var f in _afloat.Values)
            {
                if (Time.time > f.until) { gone = f.id; continue; } var w = ShipFights.Wind(f.at); w.y = 0; f.at += w * 0.012f * Time.deltaTime; var p = f.at; if (World.Water.Over(new Vector3(p.x, Ship.World_Sea, p.z), out float top, out _)) p.y = top; float t = Time.time + f.seed * 3; p.y += Mathf.Sin(t * 0.8f) * 0.05f; f.go.transform.SetPositionAndRotation(p, Quaternion.Euler(Mathf.Sin(t * 0.7f) * 5, f.seed * 57, Mathf.Sin(t * 0.55f) * 6));
                // (gliding past in a boat, one leans out and has it; a ship that goes slowly takes it up with a boathook)
                if (me == null || me.Aboard == null || Time.time < _fish) continue; if (me.Aboard is Ship s) { var l = s.transform.InverseTransformPoint(p); if (!s.Merchant && s.Speed < 3.5f && !s.Sinking && s.High < 1 && Mathf.Abs(l.x) < s.plan.beam / 2 + 3 && Mathf.Abs(l.z) < s.plan.length / 2 + 1) reach = f.id; } else if ((me.transform.position - p).sqrMagnitude < 2.6f * 2.6f) reach = f.id;
            }
            if (gone >= 0) Take(gone); if (reach >= 0) { _fish = Time.time + 1.2f; ShipAsk.Send("fish", new JObject { ["id"] = reach }); }
        }
        static void Take(int id) { if (_afloat.TryGetValue(id, out var f)) { if (f.go != null) Object.Destroy(f.go); _afloat.Remove(id); } }
        static (bool, string) Fished(int id, string who)
        {
            if (!_afloat.TryGetValue(id, out var f)) return (false, "Somebody else was quicker."); var g = ShipTrade.Good(f.good); string name = (g?.name ?? f.good).ToLowerInvariant(); Ship to = null; float bd = 400 * 400; foreach (var s in Ship.All) if (s != null && !s.Merchant && !s.Sinking && ShipBook.May(s.state, who) && (s.transform.position - f.at).sqrMagnitude < bd) { bd = (s.transform.position - f.at).sqrMagnitude; to = s; }
            // (whose ship they are aboard of, if they have none of their own near)
            if (to == null) foreach (var s in Ship.All) if (s != null && !s.Merchant && !s.Sinking && s.Aboard().Any(a => (a.name ?? ShipBook.Me) == who)) to = s;
            string said; if (to != null && to.AddCargo(f.good, 1) > 0) said = $"Fished out: {name}. It goes into {ShipFights.NameOf(to)}'s hold."; else { float pay = Mathf.Max(1, Mathf.Round((g?.price ?? 4) * 0.5f)); Wallet.Earn(who, pay, "salvage: " + name); said = $"Fished out: {name}. The salvage is worth {Food.Money(pay)}."; }
            Take(id); Ship.Say(NFished, "", w => w.Put(id)); return (true, said);
        }
        public static void TellAfloat() { if (!Kitchen.Decides) return; foreach (var f in _afloat.Values.ToList()) Ship.Say(NFloat, "", w => { w.Put(f.id); w.Put(f.good); w.Put(f.at.x); w.Put(f.at.z); w.Put(f.until - Time.time); }); }

        static readonly Dictionary<string, (Town.RowBoat b, float until)> _boats = new Dictionary<string, (Town.RowBoat, float)>();
        /// <summary>The ship's own rowing boat beside a wreck, for whoever swims there.</summary>
        static void MakeBoat(string key, Vector3 at, float yaw)
        {
            string k = "wreck:" + key; if (Craft.Find(k) != null) return; Town.RowBoat.Make(k, new Vector2(-at.x, -at.z), 0, null); if (Craft.Find(k) is Town.RowBoat b) _boats[k] = (b, Time.time + 1800);
            foreach (var o in _boats.Where(q => q.Value.b == null || Time.time > q.Value.until && !q.Value.b.Aboard().Any()).ToList()) { if (o.Value.b != null) Object.Destroy(o.Value.b.gameObject); _boats.Remove(o.Key); }
        }
        internal static void Ears()
        {
            Ship.Ears[NHold] = (from, k, r) => { string o = r.GetString(80); var s = Ship.Of(k); if (s != null && !Kitchen.Decides && ShipFights.FromHost(from)) Set(s, Ship.Of(o)); };
            Ship.Ears[NFloat] = (from, k, r) => { int id = r.GetInt(); string g = r.GetString(40); var p = new Vector3(r.GetFloat(), Ship.World_Sea, 0); p.z = r.GetFloat(); float t = r.GetFloat(); if (!Kitchen.Decides && ShipFights.FromHost(from)) Put(id, g, p, t); };
            Ship.Ears[NFished] = (from, k, r) => { int id = r.GetInt(); if (ShipFights.FromHost(from)) Take(id); };
            Ship.Ears[NBoat] = (from, k, r) => { float x = r.GetFloat(), z = r.GetFloat(), y = r.GetFloat(); if (ShipFights.FromHost(from)) MakeBoat(k, new Vector3(x, 0, z), y); };
        }
    }
}
