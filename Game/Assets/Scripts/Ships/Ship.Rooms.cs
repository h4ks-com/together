using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Ships
{
    /// <summary>
    /// Furniture aboard. What stands in a ship is kept in her own space (ShipState.things) and hangs on her in every game, so it goes where she goes and leans as she leans.
    /// The house's builder (Build/BuildMode) works on her too, in a copy of her that lies still and level high over the sea: there every tool of it holds, whatever the
    /// ship herself is doing meanwhile. Each change goes to the host, and from there to everybody.
    /// </summary>
    public partial class ShipRooms
    {
        public class Line { public string key, id; public Vector3 at; public Quaternion rot; }
        static string N(float f) => f.ToString("0.####", CultureInfo.InvariantCulture); static float P(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        public static string Write(Line l) => $"{l.key}|{l.id.Replace("|", "/")}|{N(l.at.x)},{N(l.at.y)},{N(l.at.z)}|{N(l.rot.x)},{N(l.rot.y)},{N(l.rot.z)},{N(l.rot.w)}";
        public static Line Read(string s) { try { var p = s.Split('|'); var a = p[2].Split(','); var r = p[3].Split(','); return new Line { key = p[0], id = p[1], at = new Vector3(P(a[0]), P(a[1]), P(a[2])), rot = new Quaternion(P(r[0]), P(r[1]), P(r[2]), P(r[3])).normalized }; } catch (Exception) { return null; } }
        /// <summary>The key of a thing aboard in the game's book of things: "S:{ship}+{its own}".</summary>
        public static string Key(string ship, string k) => "S:" + ship + "+" + k;      // (no "/": that marks the pieces of a board)
        static bool Split(string key, out ShipState s, out string k) { s = null; k = null; if (key == null || !key.StartsWith("S:")) return false; int i = key.LastIndexOf('+'); if (i < 3) return false; s = ShipBook.Of(key.Substring(2, i - 2)); k = key.Substring(i + 1); return s != null; }
        public static bool Aboard(Placed p) => p != null && p.key != null && p.key.StartsWith("S:");

        // ------------------------------------------------------------------ the host's side

        // (a key is never used twice: what was in a pot is remembered by the pot's key)
        static string Fresh(ShipState s) { int n = s.things.Count; string k; do k = "t" + ++n + "x" + UnityEngine.Random.Range(1000, 9999); while (s.things.Any(t => t.StartsWith(k + "|"))); return k; }
        internal static string PutAboard(ShipState s, string id, Vector3 at, float yaw) { string k = Fresh(s); s.things.Add(Write(new Line { key = k, id = id, at = at, rot = Quaternion.Euler(0, yaw, 0) })); ShipBook.Changed(s); return Key(s.key, k); }
        static void Set(ShipState s, Line l) { s.things.RemoveAll(t => t.StartsWith(l.key + "|")); s.things.Add(Write(l)); }
        static bool Del(ShipState s, string k) => s.things.RemoveAll(t => t.StartsWith(k + "|") || t.StartsWith(k + "/")) > 0;      // (a chess board's pieces go with it)
        // a chess piece leaves its board's ship or house: it goes back into the box (a board that comes aboard or ashore is set out afresh)
        static bool Piece(string key) => key.Contains("/") && Placed.All.TryGetValue(key, out var p) && p != null && p.GetComponent<Games.ChessPiece>() != null;
        /// <summary>The host: a thing goes out of the world, aboard or ashore.</summary>
        internal static void TakeAway(string key) { if (Split(key, out var s, out var k)) { if (Del(s, k)) ShipBook.Changed(s); return; } HouseLayout.Apply(new HouseLayout.State { key = key, present = false }, true); }

        /// <summary>Beds and hammocks: the same ones the builder has, standing where the plan has them. A ship gets them once.</summary>
        internal static void Beds(ShipState s)
        {
            if (s == null || s.beds || !Kitchen.Decides) return; var plan = ShipPlan.Get(s.plan); if (plan == null) return; s.beds = true;
            foreach (var p in plan.places)
            {
                bool net = p.kind == "hammock"; if (!net && p.kind != "bunk") continue; string id = net ? "rede_hammock" : p.id == "bunk_captain" ? "gothicbed_01" : p.id == "bunk_mate" || p.id == "bunk_officer" ? "bed_single" : "bed_bunk";
                var at = p.At; if (net) at.y -= 0.52f; if (s.things.Select(Read).Any(l => l != null && Mathf.Abs(l.at.y - at.y) < 1.5f && new Vector2(l.at.x - at.x, l.at.z - at.z).magnitude < 1.1f)) continue;      // (something of the owner's stands there already)
                s.things.Add(Write(new Line { key = Fresh(s), id = id, at = at, rot = Quaternion.Euler(0, net ? 90 : p.yaw, 0) }));
            }
        }

        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]); static Quaternion Q(JToken t) => new Quaternion((float)t[0], (float)t[1], (float)t[2], (float)t[3]).normalized;
        internal static void Register()
        {
            // the builder: a thing set down, moved or taken away
            ShipAsk.On["furnish"] = (who, from, a) =>
            {
                var s = ShipBook.Of(a.S("ship")); string k = a.S("k"), id = a.S("id") ?? ""; if (s == null || !ShipBook.May(s, who)) return (false, "Only whoever owns her can furnish her."); if (string.IsNullOrEmpty(k) || k.Contains("|") || k.Contains("/") || k.Contains("+")) return (false, "That can't be changed.");
                bool had = s.things.Any(t => t.StartsWith(k + "|")); if ((bool?)a["on"] != true) { if (had) { Del(s, k); ShipBook.Changed(s); } return (true, null); }
                if (id.StartsWith("clone:") || PoolSpec.Is(id)) return (false, "That can't be put aboard a ship."); if (s.things.Count >= 600 && !had) return (false, "She can't take more things than she has.");
                if (!had && from != 255) { string model = Phone.PhotoPrints.Split(id, out _).Split('@')[0]; bool made = Items.UserItems.Is(model); if (!made && !Wares.Sold(model)) return (false, "That isn't for sale."); float price = made ? 0 : Wares.PriceOf(model); if (price > 0 && !Wallet.Spend(who, price, "the builder: " + (Wares.NameOf(model) ?? model))) return (false, $"Not enough money: the {Wares.NameOf(model)} is {Food.Money(price)}."); }
                if (!had) _settle.Add(Key(s.key, k)); Set(s, new Line { key = k, id = id, at = V(a["p"]), rot = Q(a["r"]) }); ShipBook.Changed(s); return (true, null);
            };
            // set down by hand aboard: something of hers, or something carried aboard
            ShipAsk.On["aboard"] = (who, from, a) =>
            {
                var s = ShipBook.Of(a.S("ship")); string key = a.S("key"), id = a.S("id"); if (s == null || id == null) return (false, null); string k; bool other = !Split(key, out var was, out k) || was != s; if (other && Piece(key)) { TakeAway(key); return (true, null); } if (was != null) { if (other) { Del(was, k); ShipBook.Changed(was); k = Fresh(s); } } else { k = Fresh(s); HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = false }, true); }
                if (other) Kitchen.Renamed(key, Key(s.key, k)); _settle.Add(Key(s.key, k)); Set(s, new Line { key = k, id = id, at = V(a["p"]), rot = Q(a["r"]) }); ShipBook.Changed(s); return (true, null);
            };
            // carried ashore (or over the side)
            ShipAsk.On["ashore"] = (who, from, a) =>
            {
                string key = a.S("key"), id = a.S("id"); if (Piece(key)) { TakeAway(key); return (true, null); } if (!Split(key, out var s, out var k) || !Del(s, k)) return (false, null); ShipBook.Changed(s); string now = HouseLayout.NewKey(); Kitchen.Renamed(key, now); HouseLayout.Apply(new HouseLayout.State { key = now, id = id, present = true, pos = V(a["p"]), rot = Q(a["r"]) }, true); return (true, null);
            };
        }

        // ------------------------------------------------------------------ hands (NetGame.SendHandPlace, HouseLayout.Apply)

        /// <summary>What is made just now comes out of an inventory and into a hand (or onto a body): it lies nowhere, so no ship keeps it under a key of her own.
        /// (Until 2026-12-30 she did: the inventory didn't find what it had made, kept its own as well, and each try left one more on the deck.)</summary>
        internal static bool ToHand;

        /// <summary>Something came to rest out of my hands. True: it is seen to here (it lies aboard, or came off a ship).</summary>
        public static bool SetDown(HouseLayout.State s)
        {
            if (ToHand || s == null || !s.present || s.key == null) return false; var me = Media.Radio.LocalPlayer(); var ship = me != null ? me.Aboard as Ship : null; bool hers = s.key.StartsWith("S:"); if (ship == null && !hers) return false; Placed.All.TryGetValue(s.key, out var p); string id = s.id ?? p?.catalogueId; if (string.IsNullOrEmpty(id)) return false;
            if (ship != null)
            {
                var at = ship.ToLocal(s.pos); if (!Over(ship, ref at)) { if (!hers) return false; ship = null; }
                else
                {
                    if (!hers && p != null && p.IsHouseFurniture) return false;      // (a piece of the house itself stays the house's)
                    if (id.StartsWith(ShipSmall.Cargo) && ship.InHold(at)) { string key = s.key; if (hers) { ShipAsk.Send("aboard", Of(ship.key, s.key, id, at, Quaternion.identity), (_, __) => ShipAsk.Send("load", new JObject { ["ship"] = ship.key, ["key"] = key })); return true; } HouseLayout.ApplyBy(HouseLayout.Nobody, new HouseLayout.State { key = s.key, id = id, present = true, pos = s.pos, rot = s.rot }, false); ShipAsk.Send("load", new JObject { ["ship"] = ship.key, ["key"] = key }); return true; }
                    var up = ship.transform.rotation; ShipAsk.Send("aboard", Of(ship.key, s.key, id, at, Quaternion.Inverse(up) * s.rot), (_, __) => { }); return true;
                }
            }
            var o = Of(null, s.key, id, s.pos, s.rot); ShipAsk.Send("ashore", o, (_, __) => { }); return true;
        }
        static JObject Of(string ship, string key, string id, Vector3 p, Quaternion r) => new JObject { ["ship"] = ship, ["key"] = key, ["id"] = id, ["p"] = new JArray(p.x, p.y, p.z), ["r"] = new JArray(r.x, r.y, r.z, r.w) };
        /// <summary>Over a floor of hers? Then not lower than that floor (it may stand on a table).</summary>
        static bool Over(Ship ship, ref Vector3 at)
        {
            float best = float.MaxValue, f0 = 0; foreach (var l in ship.plan.levels) for (int k = 0; k < 9; k++) { float dx = (k % 3 - 1) * 0.35f, dz = (k / 3 - 1) * 0.35f; if (!l.At(at.x + dx, at.z + dz, out float f)) continue; float d = at.y - f; if (d > -0.6f && d < 2.4f && Mathf.Abs(d) < best) { best = Mathf.Abs(d); f0 = f; } } if (best > 9f) return false; if (at.y < f0) at.y = f0; return true;
        }
        // (what was let go of aboard just now: once it lies there, the kitchen looks whether it lies over a pot, on a ring, in a bin)
        static readonly HashSet<string> _settle = new HashSet<string>(); internal static bool Settles(string key) => _settle.Remove(key);
        // (what the game made aboard under a key of the house: its key aboard)
        static readonly Dictionary<string, string> _as = new Dictionary<string, string>();
        /// <summary>HouseLayout.Apply: true if it is a ship's thing and seen to here. That is what lies aboard already, and what comes into the world over a deck of hers (chopped food, what was in a
        /// box, a cracker's paper crown): it would stay behind over the sea otherwise.</summary>
        public static bool Keeps(HouseLayout.State st, bool share)
        {
            if (st.key == null || ToHand && !st.key.StartsWith("S:")) return false; if (st.key.StartsWith("S:")) { Kept(st); return true; }
            if (_as.Count > 0 && _as.TryGetValue(st.key, out var known)) { Kept(new HouseLayout.State { key = known, id = st.id, present = st.present, pos = st.pos, rot = st.rot }); if (!st.present) _as.Remove(st.key); return true; }
            if (!share || !st.present || string.IsNullOrEmpty(st.id) || !Kitchen.Decides || Ship.All.Count == 0 || BuildMode.Active || !st.key.StartsWith("P:") || HouseLayout.Has(st.key) || st.id.StartsWith("clone:") || PoolSpec.Is(st.id)) return false;
            foreach (var ship in Ship.All)
            {
                if (ship == null || ship.state == null) continue; var at = ship.ToLocal(st.pos); if (Mathf.Abs(at.x) > ship.plan.beam / 2 || Mathf.Abs(at.z) > ship.plan.length / 2 || !Over(ship, ref at)) continue;
                if (Placed.All.TryGetValue(st.key, out var p)) HouseLayout.Gone(p); string k = Fresh(ship.state); if (_as.Count > 400) _as.Clear(); _as[st.key] = Key(ship.key, k); _settle.Add(_as[st.key]);
                Set(ship.state, new Line { key = k, id = st.id, at = at, rot = Quaternion.Inverse(ship.transform.rotation) * st.rot }); ShipBook.Changed(ship.state); return true;
            }
            return false;
        }
        /// <summary>A free spot of floor beside a thing aboard, and the way there over her decks.</summary>
        internal static bool Beside(Ship ship, Placed p, Vector3 from, out Vector3 at, out List<Vector3> way)
        {
            at = default; way = null; var b = p.Bounds; var c = ship.ToLocal(b.center); float low = c.y - b.extents.y; int tries = 0;
            foreach (float more in new[] { 0.45f, 0.9f, 1.5f })
            {
                float r = Mathf.Max(b.extents.x, b.extents.z) + more; var round = new List<Vector3>(); for (int i = 0; i < 12; i++) round.Add(c + Quaternion.Euler(0, i * 30, 0) * new Vector3(0, 0, r));
                foreach (var q in round.OrderBy(q => (q - from).sqrMagnitude))
                {
                    if (!ship.plan.Floor(q.x, low, q.z, out float f, 1.4f)) continue; var foot = new Vector3(q.x, f, q.z); if (ship.WalkBlocks.Any(w => Mathf.Abs(foot.x - w.center.x) < w.extents.x + 0.25f && Mathf.Abs(foot.z - w.center.z) < w.extents.z + 0.25f && f + 1.5f > w.min.y && f + 0.12f < w.max.y)) continue;
                    way = ShipPath.Find(ship, from, foot); if (way != null) { at = foot; return true; } if (++tries > 7) return false;
                }
            }
            return false;
        }
        /// <summary>Use, aboard: what I look at, if it stands in her and has a use of its own (a pan, a stove, a radio), comes before the chair beside it.</summary>
        public static bool UseSeen(FirstPersonController me)
        {
            if (!(me.Aboard is Ship ship) || !me.LookingAt(out var hit) || !hit.collider.transform.IsChildOf(ship.transform)) return false; var p = hit.collider.GetComponentInParent<Placed>(); if (!Aboard(p)) return false;
            var use = hit.collider.GetComponentInParent<IUsable>(); if (use == null || use is Craft) return false; use.Use(me); return true;
        }
        /// <summary>Anything the game changes about a thing aboard by its key (eaten, put in an inventory, a photo in its frame): the host keeps it in the ship's list.</summary>
        public static void Kept(HouseLayout.State st)
        {
            if (!Split(st.key, out var s, out var k)) return; Placed.All.TryGetValue(st.key, out var p);
            if (!st.present) { if (p != null) p.gameObject.SetActive(false); if (Kitchen.Decides && Del(s, k)) ShipBook.Changed(s); return; } var ship = Ship.Of(s.key); if (ship == null) return; var l = s.things.Select(Read).FirstOrDefault(q => q != null && q.key == k);
            if (!Kitchen.Decides) return; Set(s, new Line { key = k, id = string.IsNullOrEmpty(st.id) ? l?.id ?? p?.catalogueId : st.id, at = ship.ToLocal(st.pos), rot = Quaternion.Inverse(ship.transform.rotation) * st.rot }); ShipBook.Changed(s);
        }
        /// <summary>She is taken apart: whoever sits in her chairs stands up, what is in my hands stays in them no longer.</summary>
        internal static void Leaving(Ship ship) { if (_studio != null && _studio.ship == ship) { if (BuildMode.Active) BuildMode.Instance.Toggle(); Shut(); } }

        // ------------------------------------------------------------------ the builder at work

        static ShipStudio _studio; static bool _building; public static bool Building => _building && _studio != null; public const float Wide = 6.5f;
        /// <summary>I stand aboard a ship that I may furnish.</summary>
        public static bool MayHere(FirstPersonController me) => me != null && me.Aboard is Ship s && ShipBook.May(s.state, ShipBook.Me);
        /// <summary>The builder opens: if I am aboard, it is on her still copy, looking at the floor I stand on.</summary>
        public static bool Open(FirstPersonController me, out Vector3 pivot)
        {
            pivot = default; if (me == null || !(me.Aboard is Ship ship)) return false; if (!ShipBook.May(ship.state, ShipBook.Me)) { NetGame.Instance?.Notice("Only whoever owns this ship can furnish her."); return false; }
            Shut(); _studio = ShipStudio.Make(ship.plan, ship.state, true); _studio.ship = ship; _building = true; pivot = _studio.transform.position + me.AboardAt; _studio.Lamp(pivot); return true;
        }
        public static void Shut() { _building = false; if (_studio != null) { _studio.Clear(); UnityEngine.Object.Destroy(_studio.gameObject); _studio = null; } }
        /// <summary>Page Up and Page Down: the next floor of hers over or under where one looks.</summary>
        public static float Deck(Vector3 pivot, int way)
        {
            var p = pivot - _studio.transform.position; float best = float.MaxValue, to = p.y; foreach (var l in _studio.plan.levels) for (int k = 0; k < 25; k++) { if (!l.At(p.x + (k % 5 - 2) * 0.6f, p.z + (k / 5 - 2) * 0.6f, out float f)) continue; float d = (f - p.y) * way; if (d > 1.2f && d < best) { best = d; to = f; } }
            _studio.Lamp(new Vector3(pivot.x, _studio.transform.position.y + to, pivot.z)); return _studio.transform.position.y + to;
        }
        /// <summary>What the builder does (Build/Property.AskHost): aboard, all of it comes here.</summary>
        public static bool Take(HouseLayout.State s)
        {
            if (!Building || s == null) return false; var st = _studio; var ship = st.ship; string k = s.key.Substring(2); if (s.key.StartsWith("P:")) k = "p" + k.Replace("_", "x"); Placed.All.TryGetValue(s.key, out var p); var o = st.transform.position;
            if (s.present) { if (p == null && !string.IsNullOrEmpty(s.id)) p = HouseLayout.Spawn(s.id, s.key); if (p != null) { p.transform.SetParent(st.things, true); p.gameObject.SetActive(true); p.transform.SetPositionAndRotation(s.pos, s.rot); ShipDress.Own(p.gameObject); st.Has(s.key); } } else if (p != null) st.Drop(p);
            var a = Of(ship.key, null, s.id ?? p?.catalogueId, s.pos - o, s.rot); a["k"] = k; a["on"] = s.present; string key = s.key; var mine = _studio;
            ShipAsk.Send("furnish", a, (ok, said) => { if (ok) return; ShipAsk.Say(said); if (mine != null && Placed.All.TryGetValue(key, out var no) && !ship.state.things.Any(t => t.StartsWith(k + "|"))) mine.Drop(no); }); return true;
        }
    }

    /// <summary>A copy of a ship that lies still and level high over the sea, where nobody comes: for the builder, and to look at her in the shipyard.</summary>
    public class ShipStudio : MonoBehaviour
    {
        public ShipPlan plan; public Ship ship; public Transform model, things; Light _lamp; ShipDress.Slots _slots; readonly HashSet<string> _keys = new HashSet<string>(); public float High = 0;
        const float Up = 3000f; static int _n;
        public static ShipStudio Make(ShipPlan plan, ShipState st, bool furnish)
        {
            var go = new GameObject("ship standing still"); go.transform.position = new Vector3(400 * (_n++ % 3), Up, 0); var s = go.AddComponent<ShipStudio>(); s.plan = plan; var pre = Resources.Load<GameObject>("Ships/" + plan.id); s.model = pre != null ? Instantiate(pre, go.transform).transform : new GameObject("model").transform; s.model.SetParent(go.transform, false); s.model.localPosition = Vector3.zero;
            foreach (var c in s.model.GetComponentsInChildren<Collider>(true)) Destroy(c); s.things = new GameObject("things").transform; s.things.SetParent(go.transform, false); s.Dress(st); s.Hide("water_mask"); if (furnish) { s.Hide("outside_fill"); foreach (var m in plan.masts) s.Hide(m.node); s.Furnish(st); } else foreach (var t in s.model.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("inside_")) t.gameObject.SetActive(false); return s;
        }
        public void Dress(ShipState st)
        {
            _slots = ShipDress.Dress(model, plan, st, _slots);
            // what is only there when she is harmed or furled isn't shown twice
            foreach (var h in plan.holes) { Hide(h.node); Hide(h.patch); } foreach (var m in plan.masts) Hide(m.broken); foreach (var q in plan.sails) Hide(q.furled);
        }
        void Hide(string n) { if (string.IsNullOrEmpty(n)) return; foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == n) { t.gameObject.SetActive(false); return; } }
        void Furnish(ShipState st)
        {
            // floors by the walking grids, walls and beams by the model where its shape can be read
            foreach (var l in plan.levels) ShipDecks.Make(l, transform); foreach (var mf in model.GetComponentsInChildren<MeshFilter>()) { if (mf.sharedMesh == null) continue; var r = mf.GetComponent<Renderer>(); if (r != null) r.shadowCastingMode = ShadowCastingMode.Off; if (mf.sharedMesh.isReadable && !Rig(mf.transform)) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; }
            foreach (Transform t in model) if (Rig(t)) t.gameObject.SetActive(false);
            foreach (var line in st.things) { var l = ShipRooms.Read(line); if (l == null) continue; string key = "T:" + l.key; var p = HouseLayout.Spawn(l.id, key); if (p == null) continue; p.transform.SetParent(things, false); p.transform.localPosition = l.at; p.transform.localRotation = l.rot; ShipDress.Own(p.gameObject); _keys.Add(key); }
            var under = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(under.GetComponent<Collider>()); under.name = "ground"; under.transform.SetParent(transform, false); under.transform.localPosition = new Vector3(0, -plan.draft - 6f, 0); under.transform.localRotation = Quaternion.Euler(90, 0, 0); under.transform.localScale = Vector3.one * 900f; var m = new Material(ShipDress.ShipShader) { name = "plum ground" }; m.SetColor("_BaseColor", new Color(0.34f, 0.16f, 0.33f)); m.SetFloat("_Paint", 0); under.GetComponent<Renderer>().sharedMaterial = m;
        }
        bool Rig(Transform t) { while (t != null && t != model) { if (t.name.StartsWith("rig_")) return true; t = t.parent; } return false; }
        public void Has(string key) => _keys.Add(key);
        public void Drop(Placed p) { _keys.Remove(p.key); if (Placed.All.TryGetValue(p.key, out var q) && q == p) Placed.All.Remove(p.key); p.gameObject.SetActive(false); Destroy(p.gameObject); }
        public void Clear() { foreach (var k in _keys.ToList()) if (Placed.All.TryGetValue(k, out var p) && p != null) Drop(p); _keys.Clear(); }
        /// <summary>A lamp over the floor one looks at: it is dark below decks.</summary>
        public void Lamp(Vector3 at) { if (_lamp == null) { _lamp = new GameObject("builder's lamp").AddComponent<Light>(); _lamp.transform.SetParent(transform, false); _lamp.type = LightType.Point; _lamp.range = 16; _lamp.intensity = 2.2f; _lamp.color = new Color(1f, 0.90f, 0.76f); _lamp.shadows = LightShadows.None; } _lamp.transform.position = at + Vector3.up * 1.7f; }
    }

    /// <summary>Her floors as something solid, out of the walking grids: what is let go of aboard comes to rest on them, and the pointer finds them.</summary>
    public static class ShipDecks
    {
        static readonly Dictionary<ShipPlan.Level, Mesh> _made = new Dictionary<ShipPlan.Level, Mesh>();
        static Mesh Of(ShipPlan.Level l)
        {
            if (_made.TryGetValue(l, out var m) && m != null) return m; var v = new List<Vector3>(); var t = new List<int>(); float c = l.cell; const float Grow = 0.27f;      // (the grids stop a quarter of a meter from the walls: the floor itself doesn't)
            for (int j = 0; j < l.nz; j++) for (int i = 0; i < l.nx;)
            {
                short h = l.h[j * l.nx + i]; if (h == ShipPlan.Level.None) { i++; continue; } int e = i + 1; while (e < l.nx && l.h[j * l.nx + e] == h) e++; float x0 = l.x0 + i * c, x1 = l.x0 + e * c, z0 = l.z0 + j * c, z1 = z0 + c, y = h / 100f; if (i == 0 || l.h[j * l.nx + i - 1] == ShipPlan.Level.None) x0 -= Grow; if (e == l.nx || l.h[j * l.nx + e] == ShipPlan.Level.None) x1 += Grow;
                int n = v.Count; v.Add(new Vector3(x0, y, z0)); v.Add(new Vector3(x0, y, z1)); v.Add(new Vector3(x1, y, z1)); v.Add(new Vector3(x1, y, z0)); t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); i = e;
            }
            m = new Mesh { name = "floor " + l.id, indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); return _made[l] = m;
        }
        public static GameObject Make(ShipPlan.Level l, Transform under) { var go = new GameObject("floor " + l.id); go.transform.SetParent(under, false); var m = Of(l); if (m.vertexCount > 0) go.AddComponent<MeshCollider>().sharedMesh = m; return go; }
    }

    public partial class Ship
    {
        Transform _rooms; class Stood { public string line; public Placed p; public Spot seat; public Bounds block; public bool blocks; }
        readonly Dictionary<string, Stood> _things = new Dictionary<string, Stood>(); readonly Queue<string> _toPut = new Queue<string>(); GameObject _decks; float _roomsAt; Dictionary<string, string> _wantAll = new Dictionary<string, string>();

        partial void RoomsMade() { _rooms = new GameObject("things aboard").transform; _rooms.SetParent(transform, false); RoomsTold(); }
        internal void RoomsTold()
        {
            if (_rooms == null) return; _wantAll.Clear(); foreach (var t in state.things) { int i = t.IndexOf('|'); if (i > 0) _wantAll[t.Substring(0, i)] = t; } bool any = false; _put = null; if (HasPool) foreach (var t in state.things) if (t.Contains(SmallCraft.Swan) || t.Contains("|ship:")) { var q = ShipRooms.Read(t); if (Swims(q)) _put = Floats(q.id); }
            foreach (var k in _things.Keys.ToList()) if (!_wantAll.ContainsKey(k)) { Away(k); any = true; }
            foreach (var w in _wantAll) if ((!_things.TryGetValue(w.Key, out var has) || has.line != w.Value) && !_toPut.Contains(w.Key)) _toPut.Enqueue(w.Key); if (any) Blocks();
        }
        void Away(string k) { var s = _things[k]; _things.Remove(k); Off(s); if (s.p != null) { Player.Hands.Instance?.LeaveBe(s.p); if (Placed.All.TryGetValue(s.p.key, out var q) && q == s.p) Placed.All.Remove(s.p.key); s.p.gameObject.SetActive(false); Destroy(s.p.gameObject); } }
        void Off(Stood s) { if (s.seat == null) return; int i = spots.IndexOf(s.seat); if (i >= 0) { Unseat(i); spots.RemoveAt(i); } s.seat = null; }
        void Unseat(int from) { var me = Media.Radio.LocalPlayer(); if (me != null && me.Aboard == this && me.AboardSpot >= from) me.LeaveSpot(); }

        partial void RoomsTick(float dt)
        {
            if (state.owner == "" && !_seen) return;      // (a merchant is furnished when somebody comes near her)
            for (int n = 0; n < 2 && _toPut.Count > 0; n++) { string k = _toPut.Dequeue(); if (_wantAll.TryGetValue(k, out var line)) PutThing(k, line); if (_toPut.Count == 0) Blocks(); }
            if (_hideAgain) { _hideAgain = false; if (!_seen) RoomsSeen(false); } if (_laid.Count > 0) { foreach (var key in _laid) { Kitchen.SettleAboard(key, this); if (Kitchen.Decides && Placed.All.TryGetValue(key, out var p) && p != null && p.TryGetComponent<Games.ChessBoard>(out var board) && !board.Pieces().Any()) ShipBook.AtOnce(state, board.Stock); } _laid.Clear(); }
            if (_things.Count > 0 && Under == this) Physics.SyncTransforms();      // (she has just moved: what I point at in her is where I see it)
            if (Time.unscaledTime < _roomsAt) return; _roomsAt = Time.unscaledTime + 0.3f;
            // the floors are solid for whoever is aboard (what they let go of), and only then
            var me = Media.Radio.LocalPlayer(); bool on = me != null && me.Aboard == this; if (on && _decks == null) { _decks = new GameObject("floors"); _decks.transform.SetParent(transform, false); foreach (var l in plan.levels) ShipDecks.Make(l, _decks.transform); var rb = _decks.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; }
            if (_decks != null && _decks.activeSelf != on) _decks.SetActive(on);
            // my chairs come last among her places, in every game
            int mine = _things.Values.Count(s => s.seat != null); if (mine > 0) for (int i = spots.Count - mine; i < spots.Count; i++) if (i >= 0 && !_things.Values.Any(s => s.seat == spots[i])) { SeatsLast(); break; }
        }
        readonly List<string> _laid = new List<string>(); bool _seen = true, _hideAgain; readonly List<Light> _dark = new List<Light>();
        /// <summary>Her furniture is drawn only while one can see it. In the game that decides it stays at work all the same: a pan on her stove goes on cooking.</summary>
        void RoomsSeen(bool on)
        {
            _seen = on; if (_rooms == null) return; if (!on) { if (Kitchen.Decides) HideRooms(); else _rooms.gameObject.SetActive(false); return; }
            _rooms.gameObject.SetActive(true); foreach (var r in _rooms.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false; foreach (var l in _dark) if (l != null) l.enabled = true; _dark.Clear();
        }
        void HideRooms() { foreach (var r in _rooms.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true; foreach (var l in _rooms.GetComponentsInChildren<Light>()) if (l.enabled) { l.enabled = false; _dark.Add(l); } }
        void SeatsLast() { var l = _things.Where(q => q.Value.seat != null).OrderBy(q => q.Key, StringComparer.Ordinal).Select(q => q.Value.seat).ToList(); int first = l.Count == 0 ? spots.Count : l.Min(q => { int i = spots.IndexOf(q); return i < 0 ? spots.Count : i; }); Unseat(first); foreach (var q in l) spots.Remove(q); spots.AddRange(l); }

        void PutThing(string k, string line)
        {
            var l = ShipRooms.Read(line); if (l == null) return; string key = ShipRooms.Key(this.key, k); _things.TryGetValue(k, out var s); if (Swims(l)) { if (s != null) Away(k); _things[k] = new Stood { line = line }; return; }      // (it swims in the pool: SmallCraft)
            if (s != null && s.p != null && s.p.catalogueId != l.id) { Away(k); s = null; }
            if (s == null || s.p == null) { var p = HouseLayout.Spawn(l.id, key); if (p == null) { _things[k] = new Stood { line = line }; return; } p.transform.SetParent(_rooms, false); ShipDress.Own(p.gameObject); foreach (var rb in p.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true; if (s == null) _things[k] = s = new Stood(); s.p = p; }
            NetGame.Instance?.HandLet(key); s.line = line; _hideAgain |= !_seen; if (ShipRooms.Settles(key)) _laid.Add(key); if (s.p.transform.parent != _rooms) s.p.transform.SetParent(_rooms, false); s.p.gameObject.SetActive(true); s.p.transform.localPosition = l.at; s.p.transform.localRotation = l.rot;
            // sitting: a place aboard, like the seats of any boat
            bool sit = World.Seats.CanSitOn(l.id); if (!sit) Off(s); else { if (s.seat == null) { s.seat = new Spot { seat = true }; spots.Add(s.seat); SeatsLast(); } var sh = World.Seats.Read(s.p.transform); if (!sh.ok) sh.seat = new Vector3(0, 0.45f, 0); s.seat.at = l.at + l.rot * Vector3.Scale(sh.seat, s.p.transform.localScale); var f = l.rot * (sh.hasBack ? sh.front : Vector3.forward); s.seat.yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
            // standing: nobody walks through it, unless it is flat, high up or small
            var b = Games.Tool.LocalBounds(s.p.transform); var min = Vector3.one * 1e9f; var max = -min; for (int i = 0; i < 8; i++) { var c = l.at + l.rot * (b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))); min = Vector3.Min(min, c); max = Vector3.Max(max, c); }
            float floor = min.y; if (plan.Floor((min.x + max.x) / 2, min.y, (min.z + max.z) / 2, out float fl, 1.2f)) floor = fl; s.block = new Bounds((min + max) / 2, max - min); s.blocks = max.y - floor > 0.32f && min.y - floor < 1.5f && Mathf.Max(max.x - min.x, max.z - min.z) > 0.28f;
        }
        /// <summary>Does such a thing still stand (or hang) there?</summary>
        internal bool Stands(string what, Vector3 at) { foreach (var s in _things.Values) if (s.p != null && s.p.catalogueId != null && s.p.catalogueId.Contains(what) && new Vector2(s.p.transform.localPosition.x - at.x, s.p.transform.localPosition.z - at.z).magnitude < 0.7f && Mathf.Abs(s.p.transform.localPosition.y - at.y) < 1.5f) return true; return false; }
        void Blocks() { WalkBlocks.Clear(); foreach (var s in _things.Values) if (s.blocks && s.p != null) WalkBlocks.Add(s.block); }
        partial void RoomsGone() { foreach (var s in _things.Values) { Off(s); if (s.p != null && s.p.key != null && Placed.All.TryGetValue(s.p.key, out var q) && q == s.p) Placed.All.Remove(s.p.key); } _things.Clear(); }
        /// <summary>For the test: how much stands aboard, and how many of it can be sat on.</summary>
        public (int things, int seats, int blocks) Furnished => (_things.Values.Count(s => s.p != null), _things.Values.Count(s => s.seat != null), WalkBlocks.Count);
    }
}
