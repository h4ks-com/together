using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Ships;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// What isn't in the shops and so was in no list of the build menu. The wish, 2026-12-30: "I as an admin should be able to find it and everything else that's currently an item which is not in the
    /// build menu". The host finds all of it, by its category and by the search; whoever only furnishes rooms of their own doesn't (none of it is for sale).
    /// Left out: animals (they are creatures, not things), the parts elevators are put together from (the floor plan has the elevators), the plainer models drawn from far off.
    /// </summary>
    public partial class BuildMode
    {
        const string CatShip = "rest_ship", CatCargo = "rest_cargo", CatChopped = "rest_chopped", CatLand = "rest_land";
        static string RestCat(string c) => c == CatShip ? "Ships and treasure" : c == CatCargo ? "Ship's cargo" : c == CatChopped ? "Chopped food" : c == CatLand ? "Landmarks" : null;
        readonly HashSet<string> _rest = new HashSet<string>(); JArray _restBook;
        static readonly Dictionary<string, string> LandNames = new Dictionary<string, string>
        {
            ["border_stone"] = "Border stone", ["ferry_board"] = "Ferry timetable board", ["sock_tree"] = "Sock tree", ["watchtower"] = "Watchtower", ["way_sign"] = "Signpost", ["way_sign_arm"] = "Signpost arm", ["deep_door_way"] = "Doorway of the Deep", ["sea_ferry"] = "Ferry: only to look at, it doesn't sail",
        };

        /// <summary>What there is of the ships' and the treasure's things, by id, with a name each: the build menu and the console (items, spawn, give) both go by this one list.</summary>
        internal static List<(string id, string cat, string name, Vector3 size)> ShipThings()
        {
            var l = new List<(string id, string cat, string name, Vector3 size)>(); void Small(string id, string cat, string name) { var b = ShipSmall.SizeOf(id); if (b.HasValue) l.Add((id, cat, name, b.Value)); }
            Small(ShipSmall.Dust, CatShip, "Fairy Dust canister: plug it into a socket aboard a ship. Five minutes in the air");
            Small(ShipSmall.Shovel, CatShip, "Shovel: hold it and press Use to dig for treasure");
            foreach (var i in ShipTreasure.Isles) { string map = ShipTreasure.MapOf(i.Key); if (map != null) Small(map, CatShip, "Treasure map of " + i.Value.name + ": to a chest that is really buried there"); }
            Small(ShipSmall.Bottle + "1", CatShip, "Message in a bottle: take the paper out, it may be a map");
            Small("ship:speedboat", CatShip, "Speedboat: set it down in a ship's pool and it floats there, yours to drive");
            Small("ship:waterbike", CatShip, "Waterbike: set it down in a ship's pool and it floats there, yours to pedal");
            foreach (var (id, name) in new[] { ("chest", "Treasure chest: to look at, it holds nothing"), ("chest_small", "Small chest: to look at, it holds nothing"), ("coins", "Heap of gold coins: to look at"), ("bell", "Ship's bell"), ("barrel", "Barrel"), ("barrel_small", "Small barrel"), ("crate", "Wooden crate"), ("sack", "Sack"), ("coil", "Coil of rope"), ("board", "Harbor notice board"), ("board_yard", "Shipyard board"), ("cross", "Treasure cross: X marks the spot"), ("dirt", "Heap of dug earth") }) Small("ship:" + id, CatShip, name);
            foreach (var g in ShipTrade.Goods.OrderBy(g => g.name)) if (g.id != "fairy_dust") { string said = ShipSmall.Label(ShipSmall.Cargo + g.id); Small(ShipSmall.Cargo + g.id, CatCargo, char.ToUpper(said[0]) + said.Substring(1) + ": cargo, to stow in a hold or sell in a harbor"); }
            return l;
        }
        void MergeRest()
        {
            _catalogue.RemoveAll(c => _rest.Contains(c.id)); _rest.Clear(); var net = Net.NetGame.Instance; if (net != null && net.InRoom && !net.IsHost) return;
            var have = new HashSet<string>(_catalogue.Select(c => c.id)); var top = new List<(string id, string cat, string name)>(); var end = new List<(string id, string cat, string name)>();
            void Put(List<(string id, string cat, string name)> to, string id, string cat, string name, Vector3 size = default) { if (id == null || !have.Add(id)) return; _rest.Add(id); to.Add((id, cat, name)); if (size != default) _meta[id] = new Meta { about = name, size = new Vector3(size.x, size.z, size.y) }; }
            foreach (var q in ShipThings()) Put(top, q.id, q.cat, q.name, q.size);

            foreach (var i in Food.All.Where(i => i.chops).OrderBy(i => i.name)) Put(end, "food_bits~" + i.id, CatChopped, "Chopped " + i.name);
            if (_restBook == null) { var t = Resources.Load<TextAsset>("catalogue"); _restBook = t != null ? (JArray)JObject.Parse(t.text)["items"] : new JArray(); }
            foreach (var it in _restBook)
            {
                string id = (string)it["id"], cat = (string)it["cat"], name = (string)it["name"] ?? id; if (have.Contains(id) || id == "cook_kit" || id == "food_bits" || id.EndsWith("_mid") || id.StartsWith("lift_") || id.StartsWith("animal_")) continue;
                if (cat == "landmarks") { cat = CatLand; name = LandNames.TryGetValue(id, out var n) ? n : id.StartsWith("shrine_") ? "Shrine, " + Maker(id) + ": to look at" : id.StartsWith("seat_") ? "Maker's Seat, " + Maker(id) + ": very big, to look at" : char.ToUpper(id[0]) + id.Substring(1).Replace('_', ' '); }
                if (id.StartsWith("trade_")) cat = "decor"; Put(end, id, cat, name); if (_rest.Contains(id)) { ReadMeta(it); if ((bool?)it["recolour"] == true) _recolourable.Add(id); }
            }
            _catalogue.InsertRange(0, top); _catalogue.AddRange(end);
        }
        static string Maker(string id) { string m = id.Substring(id.IndexOf('_') + 1); return char.ToUpper(m[0]) + m.Substring(1); }

        // ------------------------------------------------------------------ their pictures (the catalog's things have theirs from the build)

        static readonly Dictionary<string, Texture2D> _restPics = new Dictionary<string, Texture2D>(); static readonly Queue<(string id, Texture2D to)> _toDraw = new Queue<(string, Texture2D)>(); static bool _drawing;
        /// <summary>A thing's picture, if it has none of its own yet: drawn in the next moments into the texture given here. Null: not one of these.</summary>
        internal static Texture RestThumb(string id)
        {
            if (id == null) return null; if (id.StartsWith("food_bits~")) return Resources.Load<Texture2D>("CatalogueThumbs/food_" + id.Substring(10)) ?? Resources.Load<Texture2D>("CatalogueThumbs/food_bits");
            string of = ShipSmall.Is(id) ? "ship:" + ShipSmall.ModelOf(id) : World.Standing.Has(id) ? id : null; if (of == null) return null; if (_restPics.TryGetValue(of, out var t) && t != null) return t;
            t = new Texture2D(192, 192, TextureFormat.RGBA32, false) { name = "picture of " + of, wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(new Color32[192 * 192]); t.Apply(); _restPics[of] = t; _toDraw.Enqueue((of, t)); if (!_drawing && Instance != null) { _drawing = true; Instance.StartCoroutine(DrawRest()); } return t;
        }
        static IEnumerator DrawRest()
        {
            while (_toDraw.Count > 0) { yield return null; var (id, to) = _toDraw.Dequeue(); try { DrawOne(id, to); } catch (System.Exception e) { Debug.LogWarning("[Build] no picture of " + id + ": " + e.Message); } }
            _drawing = false;
        }
        static void DrawOne(string id, Texture2D to)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return; GameObject go = null, eye = null; RenderTexture rt = null;
            try
            {
                if (ShipSmall.Is(id)) go = ShipSmall.Model(id.Substring(5)); else { var p = Resources.Load<GameObject>("Catalogue/" + id); if (p != null) go = Instantiate(p); } if (go == null) return;
                go.transform.SetPositionAndRotation(new Vector3(-1500, 3000, 0), Quaternion.identity); var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                eye = new GameObject("picture camera"); var cam = eye.AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.fieldOfView = 28; float far = b.extents.magnitude / Mathf.Sin(14f * Mathf.Deg2Rad);
                cam.transform.position = b.center + new Vector3(0.55f, 0.45f, 1f).normalized * far; cam.transform.LookAt(b.center); cam.nearClipPlane = Mathf.Max(0.01f, far - b.extents.magnitude * 1.5f); cam.farClipPlane = far + b.extents.magnitude * 1.5f;
                // (some daylight of its own, for this one picture: the menu may be opened at night. It is gone again before the frame is drawn)
                var lamp = new GameObject("picture light").AddComponent<Light>(); lamp.transform.SetParent(eye.transform, false); lamp.transform.localRotation = Quaternion.Euler(28, -32, 0); lamp.type = LightType.Directional; lamp.intensity = 0.9f; lamp.shadows = LightShadows.None;
                rt = RenderTexture.GetTemporary(192, 192, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var was = RenderTexture.active; RenderTexture.active = rt; to.ReadPixels(new Rect(0, 0, 192, 192), 0, 0); to.Apply(); RenderTexture.active = was;
            }
            finally { if (eye != null) { eye.SetActive(false); Destroy(eye); } if (rt != null) RenderTexture.ReleaseTemporary(rt); if (go != null) { go.SetActive(false); Destroy(go); } }
        }
    }
}
