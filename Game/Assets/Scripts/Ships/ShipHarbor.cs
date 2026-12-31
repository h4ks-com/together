using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>A harbor (Resources/Ships/harbors.json, written with the islands): where it is, its berths, what its people make and want, and whether there is a yard
    /// and a tavern. Its board (goods and prices), the shipwright and the tavern's keeper stand there to be used.</summary>
    public class ShipHarbor
    {
        public class BerthSpot { public float[] at; public float yaw; public string size; }
        public string id, name, kind, isle, town; public bool planned; public float[] at, shop, tavern, yard; public float yaw, depth = 6; public bool shipyard;
        public List<BerthSpot> berths = new List<BerthSpot>(); public List<string> makes = new List<string>(), wants = new List<string>();
        [JsonIgnore] public Vector3 At => ShipPlan.V(at); [JsonIgnore] public Vector3 Shop => shop != null ? ShipPlan.V(shop) : At; [JsonIgnore] public Vector3? Tavern => tavern != null && tavern.Length >= 3 ? ShipPlan.V(tavern) : (Vector3?)null;
        [JsonIgnore] public bool Pirate => kind == "pirate";
        /// <summary>How far round it is "in the harbor": her berths and the water between them.</summary>
        [JsonIgnore] public float Round { get { float r = 90; foreach (var b in berths) r = Mathf.Max(r, Flat(ShipPlan.V(b.at), At) + 60f); return r; } }
        public static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        class File_ { public List<ShipHarbor> harbors = new List<ShipHarbor>(); }
        static List<ShipHarbor> _all; static bool _sure;
        public static List<ShipHarbor> All
        {
            get
            {
                if (_all != null) { if (!_sure && World.BigLand.There) { _sure = true; int n = _all.RemoveAll(h => h.planned && !Land(h.Shop)); if (n > 0) Debug.Log($"[Harbor] {n} harbors wait for their isles to rise"); } return _all; } _all = new List<ShipHarbor>(); var t = Resources.Load<TextAsset>("Ships/harbors"); if (t == null) { Debug.LogWarning("[Harbor] there are no harbors (Resources/Ships/harbors.json)"); return _all; }
                try { _all = JsonConvert.DeserializeObject<File_>(t.text)?.harbors ?? _all; } catch (Exception e) { Debug.LogError("[Harbor] harbors.json: " + e.Message); }
                foreach (var h in _all) { h.makes = h.makes ?? new List<string>(); h.wants = h.wants ?? new List<string>(); h.berths = h.berths ?? new List<BerthSpot>(); foreach (var g in h.makes.Concat(h.wants)) if (ShipTrade.Good(g) == null) Debug.LogWarning($"[Harbor] {h.id}: no such good as {g}"); }
                // (the first ship must be to be had without a ship: the city's dock has a yard too)
                if (_all.All(h => h.kind != "town" || !h.shipyard)) { var c = _all.Find(h => h.id == "leftover") ?? _all.Find(h => h.kind == "town"); if (c != null) c.shipyard = true; } return All;
            }
        }
        /// <summary>Is there ground above the sea hereabouts? (Isles that are planned but not risen yet.)</summary>
        public static bool Land(Vector3 p) { if (!World.BigLand.There) return true; for (int k = 0; k < 25; k++) if (World.BigLand.At(p.x + (k % 5 - 2) * 40f, p.z + (k / 5 - 2) * 40f) > Ship.World_Sea + 0.3f) return true; return false; }
        /// <summary>Has it a berth long and deep enough for this kind of ship?</summary>
        public bool Takes(string plan) { var p = ShipPlan.Get(plan); return p != null && (berths.Count == 0 || berths.Any(b => Fits(b, p.length) && (!World.BigLand.There || World.BigLand.At(b.at[0], b.at[2]) < Ship.World_Sea - p.draft - 0.6f))); }
        static bool Fits(BerthSpot b, float length) => length <= 36f || !(b.size == "small" || b.size == "brig");
        internal static void ForTest(List<ShipHarbor> l) { _all = l; _sure = true; }
        public static ShipHarbor Of(string id) => id == null ? null : All.Find(h => h.id == id) ?? All.Find(h => string.Equals(h.name, id, StringComparison.OrdinalIgnoreCase));
        public static ShipHarbor Nearest(Vector3 p, Func<ShipHarbor, bool> which = null) => All.Where(h => which == null || which(h)).OrderBy(h => Flat(h.At, p)).FirstOrDefault();
        /// <summary>The harbor this spot is in (r: that much further out counts too), or null.</summary>
        public static ShipHarbor Near(Vector3 p, float r = 0) { ShipHarbor best = null; float bd = 1e9f; foreach (var h in All) { float d = Flat(h.At, p) - h.Round - r; if (d < 0 && d < bd) { bd = d; best = h; } } return best; }
        /// <summary>A spot on the coast in words: "off Freeport", "in the harbor of Isel".</summary>
        public static string Said(Vector3 p) { var h = Near(p); if (h != null) return "in the harbor of " + h.name; h = Nearest(p); if (h == null) return "at sea"; float d = Flat(h.At, p); return d < 900 ? "off " + h.name : $"at sea, {UI.Units.Text($"{d / 1000f:0.0} km")} from {h.name}"; }

        public (Vector3 at, float yaw) BerthAt(int i) { if (berths.Count == 0) return (At + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 60), yaw); var b = berths[Mathf.Clamp(i, 0, berths.Count - 1)]; return (ShipPlan.V(b.at), b.yaw); }
        public Vector3 berth(int i) => BerthAt(i).at;
        /// <summary>A berth where no ship lies, one that fits her length if there is one.</summary>
        public (Vector3 at, float yaw) Free(float length, string but = null)
        {
            bool Empty(Vector3 p) { foreach (var s in ShipBook.All) if (s.key != but && !s.sunk && Flat(new Vector3(s.x, 0, s.z), p) < 16f) return false; return true; }
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < berths.Count; i++) if ((pass == 1 && length <= 36f || Fits(berths[i], length)) && Empty(ShipPlan.V(berths[i].at))) return BerthAt(i);
            // (all taken: at anchor off the piers)
            var b0 = BerthAt(0); for (int k = 1; k < 20; k++) for (int side = -1; side <= 1; side += 2) { var p = b0.at + Quaternion.Euler(0, b0.yaw, 0) * new Vector3(side * 22f * k, 0, 0); if (Empty(p) && World.BigLand.There && World.BigLand.At(p.x, p.z) < Ship.World_Sea - (length > 36f ? 6.5f : 4.5f)) return (p, b0.yaw); } return b0;
        }

        // ------------------------------------------------------------------ what stands there to be used (made when somebody comes near)

        static readonly Dictionary<string, GameObject> _up = new Dictionary<string, GameObject>();
        internal static void Tick()
        {
            var me = Media.Radio.LocalPlayer(); if (me == null) return; var p = me.transform.position;
            foreach (var h in All)
            {
                float d = Flat(h.At, p) - h.Round; bool has = _up.TryGetValue(h.id, out var go) && go != null; if (!has && d < 120f) _up[h.id] = h.Stand(); else if (has && d > 220f) { UnityEngine.Object.Destroy(go); _up.Remove(h.id); }
            }
        }
        static Vector3 OnFloor(Vector3 p) => Physics.Raycast(p + Vector3.up * 1.6f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : p;
        GameObject Stand()
        {
            var root = new GameObject("Harbor " + id); root.transform.SetParent(ShipBook.Hub.Root, false); var turn = Quaternion.Euler(0, yaw, 0);
            HarborPost.Make(root.transform, this, "board", OnFloor(Shop), turn, "Goods of " + name); if (shipyard) HarborPost.Make(root.transform, this, "yard", OnFloor(yard != null && yard.Length == 3 ? ShipPlan.V(yard) : Shop + turn * new Vector3(2.6f, 0, 0)), turn, "Shipyard");
            if (Tavern is Vector3 tv) { var keep = HarborPost.Make(root.transform, this, "tavern", tv, turn, "Tavern"); keep.gameObject.AddComponent<TavernKeeper>().post = keep; } return root;
        }
    }

    /// <summary>A board on two posts (or the tavern's keeper): pressing Use at it opens the harbor's screen at that page.</summary>
    public class HarborPost : MonoBehaviour, IUsable, Cooking.IWorded
    {
        public ShipHarbor harbor; public string what;
        public static HarborPost Make(Transform under, ShipHarbor h, string what, Vector3 at, Quaternion turn, string words)
        {
            var go = new GameObject("harbor " + what); go.transform.SetParent(under, false); go.transform.SetPositionAndRotation(at, turn); var p = go.AddComponent<HarborPost>(); p.harbor = h; p.what = what;
            var box = go.AddComponent<BoxCollider>();
            if (what == "tavern") { box.center = new Vector3(0, 0.9f, 0); box.size = new Vector3(0.7f, 1.8f, 0.6f); return p; }
            box.center = new Vector3(0, 1.15f, 0); box.size = new Vector3(1.5f, 1.3f, 0.16f); if (Town.Town.Blind || NetGame.Headless) return p;
            var m = ShipSmall.Model("board_" + what) ?? ShipSmall.Model("board"); if (m != null) m.transform.SetParent(go.transform, false); return p;
        }
        public string Word(FirstPersonController me) => what == "yard" ? "see the shipwright" : what == "tavern" ? "talk to the keeper" : "see what is traded here";
        public void Use(FirstPersonController by)
        {
            if (by.aiDriven || NetGame.Headless) { by.LastUseSaid = what == "board" ? ShipTrade.BoardSaid(harbor) : what == "tavern" ? ShipTrade.Rumor(harbor) : Shipyard.Said(); return; }
            HarborScreen.Open(harbor, what);
        }
    }

    /// <summary>The keeper behind the counter: a body in one of the looks put out for the people who come and go (Restaurant/Looks.cs). With none put out, the bell on the counter does.</summary>
    public class TavernKeeper : MonoBehaviour
    {
        public HarborPost post; Avatars.AvatarBody _body; string _look; float _next; GameObject _bell;
        void Update()
        {
            using var tookHere = Hitches.Took("harbors");
            if (Time.time < _next || !Restaurant.Looks.Shown) return; _next = Time.time + 0.7f; if (_body != null) return;
            if (_look == null && Cooking.Kitchen.Decides) { if (Restaurant.Looks.Pool.Count == 0) Restaurant.Looks.Choose(); else { int k = Mathf.Abs(post.harbor.id.GetHashCode() / 7) % Restaurant.Looks.Pool.Count; _look = Restaurant.Looks.Pool[k]; } }
            if (_look == null) { if (Cooking.Kitchen.Decides || Told.TryGetValue(post.harbor.id, out _look)) { } else Ship.Say(78, post.harbor.id); }
            _body = _look == null ? null : Restaurant.Looks.BodyFor(_look, "the keeper of the tavern");
            if (_body != null) { _body.transform.SetParent(transform, false); _body.transform.localPosition = Vector3.zero; _body.transform.localRotation = Quaternion.identity; if (_bell != null) Destroy(_bell); if (Cooking.Kitchen.Decides) Tell(post.harbor.id, _look); }
            else if (_bell == null) { _bell = ShipSmall.Model("bell"); if (_bell != null) { _bell.transform.SetParent(transform, false); _bell.transform.localPosition = new Vector3(0, 1.08f, 0.55f); } }
        }
        static readonly Dictionary<string, string> Told = new Dictionary<string, string>(); static readonly Dictionary<string, string> Mine = new Dictionary<string, string>();
        static void Tell(string harbor, string look) { Mine[harbor] = look; Ship.Say(77, harbor, w => w.Put(look)); }
        internal static void Ears()
        {
            Ship.Ears[77] = (from, h, r) => { if (from == RelayProtocol.HostId) Told[h] = r.GetString(); };
            Ship.Ears[78] = (from, h, r) =>
            {
                if (!Cooking.Kitchen.Decides) return; if (!Mine.TryGetValue(h, out var look) && Restaurant.Looks.Pool.Count > 0) look = Restaurant.Looks.Pool[Mathf.Abs(h.GetHashCode() / 7) % Restaurant.Looks.Pool.Count]; if (look != null) Tell(h, look);
            };
        }
    }
}
