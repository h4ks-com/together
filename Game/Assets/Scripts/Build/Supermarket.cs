using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The supermarket on the shop's plot: a 16 m wide shop with
    /// sliding doors under its name board and a trolley bay out front. Inside, from the door: two staffed tills and
    /// three self-checkouts, a basket stand and trolleys, an island of fruit and veg on wooden crates, the bakery racks
    /// and drinks fridges, five aisles (rice and noodles; China; Brazil; Russia; tins, jars, baking and spices) with
    /// displays on their ends (snacks, Christmas, drinks; offers at the back), a deli counter, chest and upright
    /// freezers, and chillers along the back wall (meat and fish; dairy and eggs; fresh noodles, tofu and wrappers);
    /// behind them the stock room. Everything the shop sells (Food, from goods.json) is out on show, its price on the
    /// shelf edge, and the aisles are signed overhead. Use on something puts one in your basket (or the trolley you
    /// push); a till or a self-checkout pays, and the shopping is packed into paper bags. Who works here: Npc.
    /// (Models face +z here: the front of a shelf space is its max z.)
    /// </summary>
    public static class Supermarket
    {
        public const float W = 16f, H = 3.6f, HomeDeep = 10f, Sales = 23.5f + HomeDeep, Back = 6f, D = Sales + Back;
        const float AisleV0 = 9.9f, DoorU = 3.3f, StockDoorU = 12.8f;
        const int Bays = 5;

        public static readonly string[] AisleIds = { "rice", "china", "brazil", "russia", "larder" };
        public static string AisleTitle(int k) => (k + 1) + "  " + Food.AisleName(AisleIds[k]);

        static Vector2 M(StreetDoc.Plot p, float u, float v)
        {
            bool ns = p.face == 'N' || p.face == 'S';
            float across = ns ? p.W : p.D, deep = ns ? p.D : p.W;
            v += Mathf.Clamp(deep - D - 1.5f, 1.5f, 5f);
            u += PlanDoc.Snap((across - W) / 2);
            switch (p.face)
            {
                case 'S': return new Vector2(p.x0 + u, p.y0 + v);
                case 'N': return new Vector2(p.x1 - u, p.y1 - v);
                case 'W': return new Vector2(p.x0 + v, p.y1 - u);
                default: return new Vector2(p.x1 - v, p.y0 + u);
            }
        }

        /// <summary>The shop as a floor plan (worked out from the plot, not kept in the map).</summary>
        public static PlanDoc Plan(StreetDoc.Plot p)
        {
            bool ns = p.face == 'N' || p.face == 'S';
            var d = new PlanDoc { shaftStoreys = 0, shaft = new float[] { 0, 0, 0, 0 }, tag = p.id + "_", next = 1 };
            d.storeys.Add(new PlanDoc.Storey { id = p.id + "_G", name = "Store", z = 0, h = H });
            void Room(string name, float v0, float v1, string wall, string floor)
            {
                Vector2 a = M(p, 0, v0), b = M(p, W, v1);
                d.rooms.Add(new PlanDoc.Room
                {
                    id = d.NewId("R"), name = name, storey = d.storeys[0].id, x0 = PlanDoc.Snap(Mathf.Min(a.x, b.x)), y0 = PlanDoc.Snap(Mathf.Min(a.y, b.y)), x1 = PlanDoc.Snap(Mathf.Max(a.x, b.x)), y1 = PlanDoc.Snap(Mathf.Max(a.y, b.y)),
                    wall = wall, floor = floor,
                });
            }
            Room("Supermarket", 0, Sales, "wall_cream", "floor_tiles");
            Room("Stock room", Sales, D, "wall_butter", "floor_honey");
            void Open(string kind, float line, float at, float w, float zb, float zt, int mullions)
            {
                Vector2 c = M(p, at, line);
                d.openings.Add(new PlanDoc.Opening { id = d.NewId(kind + "_"), storey = d.storeys[0].id, kind = kind, axis = ns ? 'y' : 'x', pos = PlanDoc.Snap(ns ? c.y : c.x), at = ns ? c.x : c.y, w = w, zb = zb, zt = zt, mullions = mullions });
            }
            Open("open", 0, DoorU, 2.6f, 0, 2.4f, 0);            // the sliding doors stand in this
            Open("window", 0, 8.6f, 4.4f, 0.3f, 2.8f, 3);
            Open("window", 0, 13.3f, 4.4f, 0.3f, 2.8f, 3);
            Open("open", Sales, StockDoorU, 1.6f, 0, 2.1f, 0);   // the stock room's swing doors
            Open("door", D, 2.0f, 1.0f, 0, 2.1f, 0);             // the stock room's back door
            return d;
        }

        // ------------------------------------------------------------------ putting things in

        static GameObject Put(Transform parent, string id, Vector3 at, float yaw, string name = null)
        {
            var prefab = StreetBuilder.Prefab(id);
            if (prefab == null) { Debug.LogWarning("[Shop] no model for " + id); return null; }
            var go = Object.Instantiate(prefab, at, Quaternion.Euler(0, yaw, 0), parent);
            go.name = name ?? id;
            return go;
        }

        static float FrontYaw(string id, Vector2 mapDir)
        {
            var prefab = StreetBuilder.Prefab(id);
            float own = 0;
            if (prefab != null)
                foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith("__at_front")) { var l = prefab.transform.InverseTransformPoint(t.position); l.y = 0; if (l.sqrMagnitude > 1e-6f) own = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; }
            var w = new Vector3(-mapDir.x, 0, -mapDir.y);
            return Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg - own;
        }

        /// <summary>Moves a thing up or down so the top (or bottom) of what can be seen of it is at a height.</summary>
        static void Level(GameObject go, float y, bool top)
        {
            if (go == null) return;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += Vector3.up * (y - (top ? b.max.y : b.min.y));
        }

        /// <summary>Solid as its own shape (shelves, boards, glass), not as the box round it: what is on its shelves can be reached.</summary>
        static void Solid(GameObject go)
        {
            if (go == null) return;
            foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.sharedMesh.isReadable && !mf.name.Contains("__at_") && !mf.name.Contains("__in_") && mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        /// <summary>A named space (a shelf, a crate, a freezer well) of a fitting, in the fitting's own space: x along
        /// it, y up, z from its back (min) to its front (max).</summary>
        public struct Space { public string name; public Bounds box; }

        public static List<Space> Spaces(GameObject go)
        {
            var list = new List<Space>();
            if (go == null) return list;
            var byName = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
            foreach (var kv in byName)
            {
                string n = kv.Key;
                if (!n.Contains("__in_") || !n.EndsWith("__lo")) continue;
                if (!byName.TryGetValue(n.Substring(0, n.Length - 4) + "__hi", out var hi)) continue;
                string rest = n.Substring(n.IndexOf("__in_", System.StringComparison.Ordinal) + 5);
                rest = rest.Substring(0, rest.Length - 4);
                int of = rest.IndexOf("__of_", System.StringComparison.Ordinal);
                if (of >= 0) rest = rest.Substring(0, of);
                Vector3 a = go.transform.InverseTransformPoint(kv.Value.position), b = go.transform.InverseTransformPoint(hi.position);
                list.Add(new Space { name = rest, box = new Bounds((a + b) / 2f, new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z))) });
            }
            return list;
        }

        public static Vector3 Mark(GameObject go, string name, Vector3 otherwise)
        {
            if (go == null) return otherwise;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("__at_" + name)) return t.position;
            return otherwise;
        }

        /// <summary>A model's size in its own space (x across, y up, z back to front), or a guess.</summary>
        static Vector3 Size(string id, Vector3 otherwise)
        {
            var prefab = StreetBuilder.Prefab(id);
            if (prefab == null) return otherwise;
            var box = prefab.GetComponent<BoxCollider>();
            if (box != null) return box.size;
            bool first = true; var b = new Bounds();
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var c = prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(mb.center));
                var e = Vector3.Scale(mb.size, mf.transform.lossyScale);
                if (first) { b = new Bounds(c, e); first = false; } else b.Encapsulate(new Bounds(c, e));
            }
            return first ? otherwise : b.size;
        }

        static readonly Dictionary<string, Vector3> _sizes = new Dictionary<string, Vector3>();
        static Vector3 GoodSize(string id)
        {
            if (!_sizes.TryGetValue(id, out var s)) _sizes[id] = s = Size(id, Vector3.one * 0.12f);
            return s;
        }

        // ------------------------------------------------------------------ the goods

        static List<Ingredient> Goods(System.Func<Ingredient, bool> which) => Food.All.Where(which).OrderBy(g => g.name).ToList();

        static readonly HashSet<string> Loose = new HashSet<string> { "loose", "bunch", "net", "punnet", "existing" };
        static bool OnCrates(Ingredient i) => i.aisle == "fresh" && Loose.Contains(i.pack);
        static readonly HashSet<string> ColdDrinks = new HashSet<string> { "orange_juice", "apple_juice", "soy_milk", "cola", "guarana", "mors", "lemonade", "milk", "kefir", "cranberry_juice", "sparkling_water", "root_beer" };

        static int _made;

        /// <summary>Stands goods in rows along these spaces, several of each side by side (as many as share the shelves
        /// out, up to a limit), each with its price on the shelf edge. back: these spaces are on the fitting's back
        /// (a gondola's other side), so the goods face its -z.</summary>
        static void Stock(GameObject fitting, List<Space> spaces, List<Ingredient> goods, ShopFloor shop, string where, int maxFacings = 8, bool back = false)
            => Stock(fitting, spaces, goods.Select(Wares.Of).ToList(), shop, where, maxFacings, back);

        static void Stock(GameObject fitting, List<Space> spaces, List<Ware> goods, ShopFloor shop, string where, int maxFacings = 8, bool back = false)
        {
            if (fitting == null || spaces.Count == 0 || goods.Count == 0) return;
            goods = goods.Where(g => StreetBuilder.Prefab(g.model) != null).ToList();
            if (goods.Count == 0) return;
            float room = spaces.Sum(s => s.box.size.x) * 0.9f;
            float need = goods.Sum(g => GoodSize(g.model).x + 0.012f);
            int facings = Mathf.Clamp(Mathf.FloorToInt(room / Mathf.Max(0.05f, need)), 1, maxFacings);
            int si = 0;
            float x = spaces[0].box.min.x + 0.02f;
            foreach (var g in goods)
            {
                string id = g.model;
                var size = GoodSize(id);
                float pitch = size.x + 0.012f;
                // the next shelf with room (and height) for at least one
                for (int tries = 0; tries < spaces.Count; tries++)
                {
                    var b0 = spaces[si % spaces.Count].box;
                    bool tall = size.y > b0.size.y + 0.03f;
                    bool full = x + pitch > b0.max.x - 0.005f;
                    if (!tall && !full) break;
                    si++;
                    x = spaces[si % spaces.Count].box.min.x + 0.02f;
                }
                var b = spaces[si % spaces.Count].box;
                if (size.y > b.size.y + 0.03f && !g.Food) continue;      // (a lamp too tall for any shelf here: not crammed in)
                int n = Mathf.Clamp(Mathf.FloorToInt((b.max.x - 0.005f - x) / pitch), 1, g.Food ? facings : Mathf.Min(facings, 2));
                float startX = x;
                // rows go back from the front edge while they fit (two deep on a deep shelf)
                int deep = Mathf.Clamp(Mathf.FloorToInt((b.size.z - 0.02f) / Mathf.Max(0.04f, size.z + 0.01f)), 1, 2);
                for (int k = 0; k < n; k++)
                {
                    for (int r = 0; r < deep; r++)
                    {
                        float off = 0.015f + size.z / 2f + r * (size.z + 0.01f);
                        float lz = back ? b.min.z + off : b.max.z - off;
                        One(shop, fitting.transform, id, g.id, new Vector3(x + size.x / 2f, b.min.y + 0.003f, lz), back ? Quaternion.Euler(0, 180, 0) : Quaternion.identity, where, back);
                    }
                    x += pitch;
                }
                Price(fitting.transform, g, new Vector3((startX + x) / 2f, b.min.y - 0.025f, back ? b.min.z - 0.012f : b.max.z + 0.012f), back);
                x += 0.025f;
            }
        }

        /// <summary>Things heaped in crates (or freezer wells): each holds one kind, or is shared by two or three side by
        /// side when there are more kinds than crates.</summary>
        static void Heap(List<(GameObject go, Space s)> crates, List<Ingredient> goods, ShopFloor shop, string where)
        {
            goods = goods.Where(g => StreetBuilder.Prefab("food_" + g.id) != null).ToList();
            if (crates.Count == 0 || goods.Count == 0) return;
            int gi = 0;
            for (int c = 0; c < crates.Count && gi < goods.Count; c++)
            {
                // (the kinds left share out over the crates left)
                int here = Mathf.CeilToInt((goods.Count - gi) / (float)(crates.Count - c));
                var (go, s) = crates[c];
                var b = s.box;
                float w = b.size.x / here;
                for (int j = 0; j < here && gi < goods.Count; j++, gi++)
                {
                    var g = goods[gi];
                    string id = "food_" + g.id;
                    var size = GoodSize(id);
                    float x0 = b.min.x + j * w;
                    int perRow = Mathf.Max(1, Mathf.FloorToInt(w / Mathf.Max(0.03f, size.x + 0.008f)));
                    int rows = Mathf.Max(1, Mathf.FloorToInt(b.size.z / Mathf.Max(0.03f, size.z + 0.008f)));
                    int layers = size.y * 1.6f < b.size.y ? 2 : 1;
                    int n = Mathf.Clamp(perRow * rows * layers - (layers > 1 ? perRow * rows / 2 : 0), 1, 14);
                    for (int k = 0; k < n; k++)
                    {
                        int layer = k / (perRow * rows), cell = k % (perRow * rows);
                        float lx = x0 + (cell % perRow + 0.5f) * (w / perRow) + Mathf.Sin(k * 7.1f) * 0.008f + layer * 0.02f;
                        float lz = b.min.z + (cell / perRow + 0.5f) * (b.size.z / rows) + layer * 0.015f;
                        float ly = b.min.y + 0.003f + layer * size.y * 0.75f;
                        One(shop, go.transform, id, g.id, new Vector3(lx, ly, lz), Quaternion.Euler(0, (k * 47f) % 50f - 25f, 0), where, false);
                    }
                    Price(go.transform, Wares.Of(g), new Vector3(x0 + w / 2f, b.min.y - 0.03f, b.max.z + 0.015f), false);
                }
            }
        }

        static void One(ShopFloor shop, Transform fitting, string id, string good, Vector3 local, Quaternion turn, string where, bool back)
        {
            var prefab = StreetBuilder.Prefab(id);
            if (prefab == null) return;
            var at = fitting.TransformPoint(local);
            var go = Object.Instantiate(prefab, at, fitting.rotation * turn, shop.goodsRoot);
            go.name = "Good_" + good;
            var rs = go.GetComponentsInChildren<Renderer>();
            foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // (stood with the bottom of what shows on the shelf: not every model's middle is at its bottom)
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                go.transform.position += Vector3.up * (at.y - b.min.y);
            }
            var sg = go.AddComponent<ShopGood>();
            sg.id = good; sg.where = where;
            var outward = (back ? -1f : 1f) * fitting.forward;
            sg.stand = go.transform.position + outward * 0.75f;
            sg.stand.y = fitting.position.y;
            shop.Add(sg);
            _made++;
        }

        // ------------------------------------------------------------------ printed words

        static Material _ink;
        static Font _font;

        /// <summary>Words in the world (a TextMesh is read from its -z side), hidden by what is in front of them.</summary>
        public static TextMesh Words(Transform parent, string text, Vector3 at, Quaternion facing, float height, Color ink, string name = "Words", TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (_font == null)
            {
                _font = Resources.Load<Font>("Fredoka");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var sh = Resources.Load<Shader>("Shaders/WorldText");
                if (sh == null) sh = Shader.Find("Together/WorldText");
                if (sh != null)
                {
                    _ink = new Material(sh) { name = "Store words", mainTexture = _font.material.mainTexture };
                    Font.textureRebuilt += f => { if (f == _font && _ink != null) _ink.mainTexture = f.material.mainTexture; };
                }
                else _ink = _font.material;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, facing);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.fontSize = 64;
            tm.characterSize = height / 6.4f;       // (a line is about fontSize × characterSize / 10 tall)
            tm.anchor = anchor; tm.alignment = TextAlignment.Center;
            tm.color = ink;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _ink;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return tm;
        }

        static readonly Color Ink = new Color(0.16f, 0.13f, 0.12f), Red = new Color(0.72f, 0.12f, 0.16f), Green = new Color(0.2f, 0.32f, 0.22f);

        /// <summary>A shelf-edge label: the price big, the name small under it.</summary>
        static void Price(Transform fitting, Ware g, Vector3 local, bool back)
        {
            var at = fitting.TransformPoint(local);
            var outward = (back ? -1f : 1f) * fitting.forward;
            var face = Quaternion.LookRotation(-outward, Vector3.up);
            Words(fitting, Food.Money(g.price), at + Vector3.up * 0.009f + outward * 0.002f, face, 0.024f, Red, "Price " + g.id);
            Words(fitting, Shorten(g.name), at - Vector3.up * 0.011f + outward * 0.002f, face, 0.011f, Ink, "Label " + g.id);
        }

        static string Shorten(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            return s.Length <= 24 ? s : s.Substring(0, 22) + "…";
        }

        /// <summary>A hanging sign with the same words on both faces; its front looks along `faces` (on the map).</summary>
        static void Hang(Transform parent, string words, Vector3 floorAt, Vector2 faces)
        {
            var go = Put(parent, "sm_aisle_sign", floorAt, FrontYaw("sm_aisle_sign", faces), "Sign " + words);
            if (go != null) Level(go, H - 0.02f, true);
            var f3 = PlanDoc.World(faces.x, faces.y, 0).normalized;
            Vector3 fallback = floorAt + Vector3.up * (H - 0.85f);
            Vector3 f = Mark(go, "text_front", fallback + f3 * 0.02f), b = Mark(go, "text_back", fallback - f3 * 0.02f);
            float size = words.Length > 24 ? 0.075f : 0.11f;
            var on = go != null ? go.transform : parent;
            Words(on, words, f + f3 * 0.004f, Quaternion.LookRotation(-f3, Vector3.up), size, Ink, "Sign words");
            Words(on, words, b - f3 * 0.004f, Quaternion.LookRotation(f3, Vector3.up), size, Ink, "Sign words");
        }

        /// <summary>A lamp hung from the ceiling, its length along a line on the map.</summary>
        static void Hanging(Transform parent, string id, Vector3 floorAt, Vector2 along)
        {
            var go = Put(parent, id, floorAt, FrontYaw(id, new Vector2(-along.y, along.x)));
            if (go != null) { Level(go, H - 0.01f, true); foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c); }
        }

        /// <summary>Cardboard cases of spare stock on a top shelf.</summary>
        static void Cases(GameObject fitting, Space s)
        {
            if (fitting == null) return;
            var size = Size("sm_stock_box", new Vector3(0.4f, 0.3f, 0.3f));
            if (size.y > s.box.size.y + 0.02f) return;
            int n = Mathf.Clamp(Mathf.FloorToInt(s.box.size.x / (size.x + 0.03f)), 1, 4);
            for (int i = 0; i < n; i++)
            {
                var local = new Vector3(s.box.min.x + (i + 0.5f) * s.box.size.x / n, s.box.min.y + 0.002f, s.box.center.z);
                var go = Put(fitting.transform, "sm_stock_box", fitting.transform.TransformPoint(local), fitting.transform.eulerAngles.y + (i % 2) * 3f, "Case");
                if (go != null) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static int Digit(string name, int at) => at < name.Length && char.IsDigit(name[at]) ? name[at] - '0' : -1;

        // ------------------------------------------------------------------ building it

        public static void Build(StreetDoc.Plot p, Transform parent)
        {
            _made = 0;
            var holder = new GameObject("Supermarket").transform;
            holder.SetParent(parent, false);
            Vector2 U = M(p, 1, 0) - M(p, 0, 0), V = M(p, 0, 1) - M(p, 0, 0), front = -V;
            Vector3 At(float u, float v, float z) { var m = M(p, u, v); return PlanDoc.World(m.x, m.y, z); }
            Vector3 W3(Vector2 dir) => PlanDoc.World(dir.x, dir.y, 0).normalized;
            Vector3 u3 = W3(U), v3 = W3(V);
            float floorY = At(0, 0, 0).y;
            var shop = holder.gameObject.AddComponent<ShopFloor>();
            ShopFloor.Current = shop;
            shop.goodsRoot = new GameObject("Goods").transform;
            shop.goodsRoot.SetParent(holder, false);
            shop.centre = At(W / 2, Sales / 2, 1f);
            shop.door = At(DoorU, 0, 1f);
            shop.inward = v3;
            shop.corners = new[] { At(0, 0, 0), At(W, Sales, 0), At(0, D, 0), At(W, D, 0) };
            float T = PlanDoc.T;
            GameObject Fit(string id, float u, float v, Vector2 faces, string name = null, bool solid = true)
            {
                var go = Put(holder, id, At(u, v, 0), FrontYaw(id, faces), name);
                if (go != null && solid) Solid(go);
                return go;
            }

            // the sizes of the fittings (as modelled)
            var gondolaSize = Size("sm_gondola", new Vector3(1.25f, 1.65f, 1.1f));
            var wallSize = Size("sm_wall_bay", new Vector3(1.25f, 2.1f, 0.55f));
            var endSize = Size("sm_gondola_end", new Vector3(1.1f, 1.6f, 0.45f));
            var chillerSize = Size("sm_chiller", new Vector3(1.9f, 2.1f, 1.05f));
            var uprightSize = Size("sm_freezer_upright", new Vector3(2.3f, 2.1f, 0.85f));
            var chestSize = Size("sm_freezer_chest", new Vector3(1.9f, 0.9f, 0.9f));
            var standSize = Size("sm_produce_stand", new Vector3(1.8f, 1.0f, 1.0f));
            var rackSize = Size("sm_bread_rack", new Vector3(1.2f, 1.9f, 0.5f));
            var fridgeSize = Size("sm_drinks_fridge", new Vector3(0.7f, 2.05f, 0.75f));
            var deliSize = Size("sm_deli_counter", new Vector3(2.5f, 1.3f, 1.1f));
            float bay = Mathf.Clamp(gondolaSize.x, 0.9f, 1.4f), gd = Mathf.Clamp(gondolaSize.z, 0.6f, 1.3f), wb = Mathf.Clamp(wallSize.z, 0.35f, 0.7f);
            float aw = (W - 2 * T - 2 * wb - 4 * gd) / 5f;
            float aisleV1 = AisleV0 + Bays * bay;
            float GondolaU(int g) => T + wb + aw * (g + 1) + gd * g + gd / 2f;
            float AisleU(int k) => T + wb + aw * k + gd * k + aw / 2f;

            // ---- outside: the name board over the front, the trolley bay
            float ft = HouseBuilder.FT;
            var fascia = Put(holder, "sm_fascia", At(W / 2, -ft - 0.02f, 2.62f), FrontYaw("sm_fascia", front), "Name board");
            Level(fascia, H - 0.05f, true);
            {
                var at = Mark(fascia, "text", At(W / 2, -ft - 0.1f, 3.15f));
                Words(fascia != null ? fascia.transform : holder, p.name, at - v3 * 0.012f, Quaternion.LookRotation(v3, Vector3.up), 0.5f, Green, "Store name");
            }
            var bayGo = Fit("sm_trolley_bay", DoorU + 3.4f, -2.6f, front, "Cart bay");
            Vector3 railA = Mark(bayGo, "rail_start", At(DoorU + 2.2f, -2.6f, 0)), railB = Mark(bayGo, "rail_end", At(DoorU + 4.6f, -2.6f, 0));
            railA.y = railB.y = floorY;
            shop.trolleyBay = (railA + railB) / 2f;
            var trolleyYaw = FrontYaw("sm_trolley", V);
            for (int i = 0; i < 5; i++) AddTrolley(shop, holder, Vector3.Lerp(railA, railB, 0.1f + i * 0.2f), trolleyYaw);
            var doors = Put(holder, "sm_sliding_doors", At(DoorU, 0, 0), FrontYaw("sm_sliding_doors", front), "Sliding doors");
            if (doors != null) { Solid(doors); Openable.Attach(doors, "sm_sliding_doors"); doors.AddComponent<SlidingDoors>(); }

            // ---- the front: baskets and trolleys by the door, the tills, the self-checkouts
            var stand = Fit("sm_basket_stand", 0.75f, 1.1f, U, "Basket stand", false);
            Vector3 basketAt = Mark(stand, "top", At(0.75f, 1.1f, 0.35f));
            for (int i = 0; i < 4; i++)
            {
                var b = Put(holder, "shop_basket", basketAt + Vector3.up * (0.01f + i * 0.11f), FrontYaw("shop_basket", U) + i * 4f, "Baskets");
                if (b != null) b.AddComponent<ShopBaskets>();
            }
            for (int i = 0; i < 2; i++) AddTrolley(shop, holder, At(0.75f, 2.4f + i * 0.32f, 0), FrontYaw("sm_trolley", V));
            for (int i = 0; i < 2; i++)
            {
                float u = 7.4f + i * 2.6f;
                var desk = Fit("sm_checkout", u, 2.4f, -U, "Till " + (i + 1));
                if (desk == null) continue;
                var till = desk.AddComponent<ShopTill>();
                till.self = false; till.number = i + 1;
                till.bag = Mark(desk, "bag", At(u, 1.2f, 0.88f));
                till.cashier = Mark(desk, "cashier", At(u + 0.6f, 2.8f, 0));
                till.customer = Mark(desk, "customer", At(u - 0.6f, 2.8f, 0));
                till.cashier.y = till.customer.y = floorY;
                till.faces = till.customer - till.cashier; till.faces.y = 0;
                till.faces = till.faces.sqrMagnitude > 0.01f ? till.faces.normalized : -u3;
                shop.tills.Add(till);
                // the number on both faces of the lamp (it faces along the belt: up the shop and down it)
                var lamp = Mark(desk, "lamp", At(u + 0.5f, 3.6f, 2.0f));
                var along = desk.transform.right;
                Words(desk.transform, (i + 1).ToString(), lamp + along * 0.037f, Quaternion.LookRotation(-along, Vector3.up), 0.13f, Ink, "Register number");
                Words(desk.transform, (i + 1).ToString(), lamp - along * 0.037f, Quaternion.LookRotation(along, Vector3.up), 0.13f, Ink, "Register number");
            }
            for (int i = 0; i < 3; i++)
            {
                float u = 12.5f + i * 1.15f;
                var self = Fit("shop_selfcheckout", u, 3.5f, V, "Self-checkout");
                if (self == null) continue;
                var t = self.AddComponent<ShopTill>(); t.self = true; t.number = 3 + i;
                t.bag = Mark(self, "bag", self.transform.position + Vector3.up * 0.9f) + Vector3.up * 0.02f;
                t.customer = self.transform.position + v3 * 0.75f;
                t.faces = -v3;
                shop.tills.Add(t);
            }
            Hang(holder, "Registers · pay here", At(8.7f, 2.4f, 0), front);

            // ---- fruit and veg: crate stands back to back in an island
            var crates = new List<(GameObject go, Space s)>();
            float standPitch = Mathf.Max(standSize.x + 0.15f, 1.6f);
            foreach (int row in new[] { 0, 1 })
                for (int i = 0; i < 3; i++)
                {
                    float u = 9.0f + (i - 1) * standPitch;
                    var st = Fit("sm_produce_stand", u, row == 0 ? 6.3f - standSize.z / 2f : 6.3f + standSize.z / 2f, row == 0 ? front : V, "Produce stand");
                    if (st != null) foreach (var s in Spaces(st).Where(s => s.name.StartsWith("crate")).OrderByDescending(s => s.box.center.y).ThenBy(s => s.name)) crates.Add((st, s));
                }
            // (veg first, then fruit, then herbs: things that go together side by side)
            var fresh = Goods(OnCrates).OrderBy(g => g.kind == "fruit" ? 1 : g.kind == "herb" || g.pack == "bunch" ? 2 : 0).ThenBy(g => g.origin).ThenBy(g => g.name).ToList();
            Heap(crates, fresh, shop, "fresh");
            Hang(holder, Food.AisleName("fresh"), At(9.0f, 6.3f, 0), front);

            // ---- bakery racks and drinks fridges along the right wall
            var bakery = Goods(g => g.aisle == "bakery" || g.id == "panettone" || g.id == "christmas_cake" || g.id == "mince_pies");
            float rackU = W - T - rackSize.z / 2f - 0.02f, rackPitch = Mathf.Max(rackSize.x + 0.05f, 0.8f);
            var racks = new List<GameObject>();
            for (int i = 0; i < 2; i++) { var r = Fit("sm_bread_rack", rackU, 5.0f + rackPitch / 2f + i * rackPitch, -U, "Bread rack"); if (r != null) racks.Add(r); }
            for (int i = 0; i < racks.Count; i++)
                Stock(racks[i], Spaces(racks[i]).OrderBy(s => Mathf.Abs(s.box.center.y - 1.0f)).ToList(), bakery.Where((g, k) => k % racks.Count == i).ToList(), shop, "bakery", 4);
            Hang(holder, Food.AisleName("bakery"), At(W - 1.6f, 5.0f + rackPitch, 0), -U);
            var cold = Goods(g => ColdDrinks.Contains(g.id));
            float fridgeU = W - T - fridgeSize.z / 2f - 0.02f, fridgeV0 = 5.0f + 2 * rackPitch + 0.2f;
            int fridges = Mathf.Clamp(Mathf.FloorToInt((AisleV0 - 0.5f - fridgeV0) / (fridgeSize.x + 0.02f)), 1, 3);
            for (int i = 0; i < fridges; i++)
            {
                var f = Fit("sm_drinks_fridge", fridgeU, fridgeV0 + (i + 0.5f) * (fridgeSize.x + 0.02f), -U, "Drinks fridge");
                if (f == null) continue;
                if (shop.drinksAt == Vector3.zero || i == fridges / 2) shop.drinksAt = f.transform.position - u3 * 0.95f;
                Openable.Attach(f, "sm_drinks_fridge");
                Stock(f, Spaces(f).Where(s => s.name.StartsWith("shelf")).OrderBy(s => Mathf.Abs(s.box.center.y - 1.2f)).ToList(), cold.Where((g, k) => k % fridges == i).ToList(), shop, "drinks", 5);
            }

            // ---- the five aisles: gondolas (two-sided, their fronts facing -U) and the wall bays
            var aisleGoods = new List<List<Ingredient>>
            {
                Goods(g => g.aisle == "rice"),
                Goods(g => g.aisle == "china"),
                Goods(g => g.aisle == "brazil"),
                Goods(g => g.aisle == "russia"),
                Goods(g => g.aisle == "larder"),
            };
            foreach (var g in Goods(g => g.aisle == "snacks"))
                aisleGoods[g.origin == "china" ? 1 : g.origin == "brazil" ? 2 : g.origin == "russia" ? 3 : 0].Add(g);
            var gondolas = new List<GameObject>[4];
            for (int g = 0; g < 4; g++)
            {
                gondolas[g] = new List<GameObject>();
                for (int b = 0; b < Bays; b++) gondolas[g].Add(Fit("sm_gondola", GondolaU(g), AisleV0 + (b + 0.5f) * bay, -U, "Gondola"));
            }
            var leftWall = new List<GameObject>(); var rightWall = new List<GameObject>();
            for (int b = 0; b < Bays; b++)
            {
                leftWall.Add(Fit("sm_wall_bay", T + wb / 2f + 0.01f, AisleV0 + (b + 0.5f) * bay, U, "Wall bay"));
                rightWall.Add(Fit("sm_wall_bay", W - T - wb / 2f - 0.01f, AisleV0 + (b + 0.5f) * bay, -U, "Wall bay"));
            }
            for (int k = 0; k < 5; k++)
            {
                // the aisle's two sides: on its left the wall (aisle 1) or the back of a gondola, on its right the front
                // of the next gondola (or the wall, aisle 5)
                var left = (k == 0 ? leftWall : gondolas[k - 1]).Where(x => x != null).ToList();
                var right = (k == 4 ? rightWall : gondolas[k]).Where(x => x != null).ToList();
                string lp = k == 0 ? "shelf_" : "shelf_b", rp = k == 4 ? "shelf_" : "shelf_f";
                // (sorted so that what goes together sits together: by kind, then name)
                var goods = aisleGoods[k].OrderBy(g => g.kind).ThenBy(g => g.name).ToList();
                int half = (goods.Count + 1) / 2;
                Side(left, lp, k > 0, goods.Take(half).ToList(), "aisle " + (k + 1), shop);
                Side(right, rp, false, goods.Skip(half).ToList(), "aisle " + (k + 1), shop);
                shop.aisles.Add(new ShopFloor.Aisle { number = k + 1, id = AisleIds[k], name = Food.AisleName(AisleIds[k]), start = At(AisleU(k), AisleV0 - 0.6f, 0), end = At(AisleU(k), aisleV1 + 0.6f, 0) });
                Hang(holder, AisleTitle(k), At(AisleU(k), AisleV0 + 0.35f, 0), front);
            }

            // ---- the displays on the ends: snacks, Christmas (two) and drinks at the front; offers at the back
            var xmas = Goods(g => g.aisle == "xmas");
            var shelfDrinks = Goods(g => g.aisle == "drinks" && !ColdDrinks.Contains(g.id));
            var snacks = Goods(g => g.aisle == "snacks" && (g.origin == "" || g.origin == "usa"));
            int half2 = (xmas.Count + 1) / 2;
            var ends = new (string title, List<Ingredient> list, string where)[]
            {
                (Food.AisleName("snacks"), snacks, "the snacks display at the front of aisle 1"),
                ("Christmas", xmas.Take(half2).ToList(), "the Christmas displays at the front of the aisles"),
                ("Christmas", xmas.Skip(half2).ToList(), "the Christmas displays at the front of the aisles"),
                (Food.AisleName("drinks"), shelfDrinks, "the drinks display at the front of aisle 4"),
            };
            for (int g = 0; g < 4; g++)
            {
                var end = Fit("sm_gondola_end", GondolaU(g), AisleV0 - endSize.z / 2f - 0.01f, front, "End display");
                if (end != null)
                {
                    Stock(end, Spaces(end).Where(s => s.name.StartsWith("shelf")).OrderBy(s => Mathf.Abs(s.box.center.y - 1.1f)).ToList(), ends[g].list, shop, ends[g].where, 6);
                    var sign = Mark(end, "sign", end.transform.position + Vector3.up * (endSize.y + 0.1f));
                    Words(end.transform, ends[g].title, sign - v3 * 0.015f, Quaternion.LookRotation(v3, Vector3.up), 0.12f, ends[g].title == "Christmas" ? Red : Ink, "End sign");
                }
                var back = Fit("sm_gondola_end", GondolaU(g), aisleV1 + endSize.z / 2f + 0.01f, V, "End display");
                if (back != null)
                {
                    var offers = aisleGoods[g].Concat(aisleGoods[g + 1]).Where((x, i) => i % 5 == 2).Take(8).ToList();
                    Stock(back, Spaces(back).Where(s => s.name.StartsWith("shelf")).OrderBy(s => Mathf.Abs(s.box.center.y - 1.1f)).ToList(), offers, shop, "the offers at the back of the aisles", 5);
                    var bs = Mark(back, "sign", back.transform.position + Vector3.up * (endSize.y + 0.1f));
                    Words(back.transform, "Offers", bs + v3 * 0.015f, Quaternion.LookRotation(-v3, Vector3.up), 0.12f, Red, "End sign");
                }
            }

            HomeSection(shop, holder, Fit, At, aisleV1 + endSize.z + 1.5f, aisleV1 + HomeDeep - 0.2f, bay, gd, front, U, V, floorY);

            // ---- the back of the shop: deli counter, freezers, chillers along the wall
            float backWallV = Sales - T;
            float backV = aisleV1 + HomeDeep;      // (where the aisles ended before there was a Home section)
            var deli = Fit("sm_deli_counter", T + deliSize.z / 2f + 0.02f, backV + 0.5f + deliSize.x / 2f, U, "Deli counter");
            if (deli != null)
            {
                Openable.Attach(deli, "sm_deli_counter");
                var deliGoods = Goods(g => g.id == "gammon" || g.id == "beef_joint" || g.id == "pork_belly" || g.id == "smoked_salmon" || g.id == "kolbasa" || g.id == "queijo_coalho" || g.id == "lamb_leg" || g.id == "carne_seca");
                Stock(deli, Spaces(deli).ToList(), deliGoods, shop, "the deli counter (back left)", 2);
                shop.counter = Mark(deli, "server", deli.transform.position - u3 * 0.5f);
                shop.counter.y = floorY;
                shop.counterFaces = u3;
                shop.counterCustomer = Mark(deli, "customer", deli.transform.position + u3 * 1.0f);
                shop.counterCustomer.y = floorY;
            }
            Hang(holder, "Deli counter", At(T + 1.2f, backV + 0.5f + deliSize.x / 2f, 0), U);
            var frozen = Goods(g => g.aisle == "frozen");
            float upU = W - T - uprightSize.z / 2f - 0.02f;
            const int uprights = 2;
            for (int i = 0; i < uprights; i++)
            {
                var f = Fit("sm_freezer_upright", upU, backV + 0.6f + (i + 0.5f) * (uprightSize.x + 0.02f), -U, "Freezer");
                if (f == null) continue;
                if (shop.freezersAt == Vector3.zero) shop.freezersAt = f.transform.position - u3 * 0.95f;
                Openable.Attach(f, "sm_freezer_upright");
                Stock(f, Spaces(f).Where(s => s.name.StartsWith("shelf")).OrderBy(s => Mathf.Abs(s.box.center.y - 1.2f)).ToList(), frozen.Where((g, k) => k % uprights == i).ToList(), shop, "the freezers (back right)", 4);
            }
            Hang(holder, Food.AisleName("frozen"), At(W - 1.8f, backV + 0.6f + uprightSize.x, 0), -U);
            var chestGoods = Goods(g => g.id == "peas_fresh" || g.id == "oven_chips" || g.id == "ice_cream" || g.id == "roast_potatoes_frozen" || g.id == "yorkshire_puddings" || g.id == "dumplings_frozen" || g.id == "pelmeni" || g.id == "fish_fingers" || g.id == "tater_tots");
            var wells = new List<(GameObject, Space)>();
            float chestV = (backV + endSize.z + backWallV - chillerSize.z) / 2f + 0.2f;
            float cw = chestSize.x + 0.03f;
            foreach (float u in new[] { 7.0f - cw * 1.5f, 7.0f - cw * 0.5f, 9.6f + cw * 0.5f, 9.6f + cw * 1.5f })
            {
                var c = Fit("sm_freezer_chest", u, chestV, front, "Chest freezer");
                if (c == null) continue;
                Openable.Attach(c, "sm_freezer_chest");
                foreach (var w in Spaces(c).Where(s => s.name.StartsWith("well")).OrderBy(s => s.name)) wells.Add((c, w));
            }
            Heap(wells, chestGoods, shop, "the chest freezers (at the back)");
            var chilled = new[] { Goods(g => g.aisle == "meat"), Goods(g => g.aisle == "dairy"), Goods(g => g.aisle == "chill" || g.aisle == "fresh" && !OnCrates(g)) };
            int[] chillBays = { 3, 2, 1 };
            string[] chillNames = { Food.AisleName("meat"), Food.AisleName("dairy"), Food.AisleName("chill") };
            float chW = chillerSize.x + 0.02f;
            int fit = Mathf.FloorToInt((StockDoorU - 0.9f - T) / chW);
            if (fit < 6) chillBays = fit >= 5 ? new[] { 2, 2, 1 } : fit == 4 ? new[] { 2, 1, 1 } : new[] { 1, 1, 1 };
            int bayNo = 0;
            for (int z = 0; z < 3; z++)
            {
                var list = chilled[z];
                int per = Mathf.CeilToInt(list.Count / (float)chillBays[z]);
                float u0 = T + 0.05f + (bayNo + 0.5f) * chW;
                for (int b = 0; b < chillBays[z]; b++, bayNo++)
                {
                    float u = T + 0.05f + (bayNo + 0.5f) * chW;
                    var c = Fit("sm_chiller", u, backWallV - chillerSize.z / 2f - 0.02f, front, "Chiller");
                    if (c == null) continue;
                    Openable.Attach(c, "sm_chiller");
                    var shelves = Spaces(c).Where(s => s.name.StartsWith("shelf")).OrderBy(s => Mathf.Abs(s.box.center.y - 1.1f)).ToList();
                    Stock(c, shelves, list.Skip(b * per).Take(per).ToList(), shop, "the chillers along the back wall (" + chillNames[z].ToLowerInvariant() + ")", 4);
                }
                float u1 = T + 0.05f + (bayNo - 0.5f) * chW;
                Hang(holder, chillNames[z], At((u0 + u1) / 2f, backWallV - chillerSize.z - 0.9f, 0), front);
            }
            var swing = Put(holder, "sm_swing_doors", At(StockDoorU, Sales, 0), FrontYaw("sm_swing_doors", front), "Stock room doors");
            if (swing != null) { Solid(swing); Openable.Attach(swing, "sm_swing_doors"); var o = swing.GetComponent<Openable>(); if (o != null) o.SetMask(~0, true); }

            // ---- the stock room
            for (int i = 0; i < 3; i++) Fit("sm_roll_cage", 4.0f + i * 1.0f, Sales + 2.4f, i == 1 ? U : front, "Roll cage");
            for (int i = 0; i < 4; i++)
            {
                var wbGo = Fit("sm_wall_bay", 6.6f + i * (wallSize.x + 0.02f), D - T - wb / 2f - 0.01f, front, "Stock shelves");
                foreach (var s in Spaces(wbGo).Where(s => s.name.StartsWith("shelf"))) Cases(wbGo, s);
            }
            shop.stockroom = At(9.0f, Sales + 3.0f, 0);

            // ---- lights: long lamps down the aisles and across the front and back, and a few lights that light
            for (int k = 0; k < 5; k++)
                for (int i = 0; i < 2; i++) Hanging(holder, "sm_light_linear", At(AisleU(k), AisleV0 + Bays * bay * (0.25f + 0.5f * i), 0), V);
            foreach (float u in new[] { 4f, 8f, 12f })
            {
                Hanging(holder, "sm_light_linear", At(u, 3.8f, 0), U);
                Hanging(holder, "sm_light_linear", At(u, 7.0f, 0), U);
                Hanging(holder, "sm_light_linear", At(u, (backV + backWallV) / 2f, 0), U);
            }
            Hanging(holder, "sm_light_linear", At(8f, Sales + 3f, 0), U);
            foreach (var (u, v) in new[] { (4f, 3f), (12f, 3f), (8f, 6.5f), (4f, 12.5f), (12f, 12.5f), (5f, 19.5f + HomeDeep), (11f, 19.5f + HomeDeep), (4f, 20.5f), (12f, 20.5f), (8f, 23.5f), (8f, Sales + 3f) })
            {
                var l = new GameObject("Store light").AddComponent<Light>();
                l.transform.SetParent(holder, false);
                l.transform.position = At(u, v, H - 0.45f);
                l.type = LightType.Point; l.range = 8.5f; l.intensity = 1.1f; l.color = new Color(1f, 0.97f, 0.92f);
                l.shadows = LightShadows.None;
            }

            // ---- where the people who work here stand: Robin's till first
            var staffed = shop.tills.FirstOrDefault(t => !t.self);
            shop.keeperAt = staffed != null ? staffed.cashier : At(8.0f, 2.8f, 0);
            shop.keeperFaces = staffed != null ? staffed.faces : -u3;
            Npc.ShopBuilt();
            Debug.Log($"[Shop] the supermarket is open on {p.name}: {shop.All.Where(g => !g.id.StartsWith(Wares.Home)).Select(g => g.id).Distinct().Count()} of {Food.All.Count()} kinds of food and {shop.All.Where(g => g.id.StartsWith(Wares.Home)).Select(g => g.id).Distinct().Count()} kinds of homeware and furniture on show ({_made} things), {shop.aisles.Count} aisles, {shop.tills.Count} registers, {shop.trolleys.Count} carts");
            Together.UI.StartupClock.Mark("the supermarket is stocked");
            var missing = Food.All.Where(g => shop.Showing(g.id) == 0).Select(g => g.id).ToList();
            if (missing.Count > 0) Debug.Log($"[Shop] not on show ({missing.Count}): {string.Join(", ", missing)}");
        }

        /// <summary>The Home section, across the shop between the aisles and the back (v0 to v1): aisle 6, two runs of
        /// shelving with the homeware aisle between them (kitchen and table things on the aisle's sides, lamps, candles,
        /// clocks, frames, small plants and toys on the outer sides), on the left; the furniture corner on the right, in rows
        /// back to back with walkways between (chairs, stools, side tables, small shelves, floor lamps, big plants); rugs
        /// laid on the floor behind the shelving; mirrors, pictures and wall rugs hung on the right-hand wall.</summary>
        static void HomeSection(ShopFloor shop, Transform holder, System.Func<string, float, float, Vector2, string, bool, GameObject> fit, System.Func<float, float, float, Vector3> at,
            float v0, float v1, float bay, float gd, Vector2 front, Vector2 U, Vector2 V, float floorY)
        {
            float T = PlanDoc.T;
            var shelfWares = Wares.Shelves().Where(w => StreetBuilder.Prefab(w.model) != null).ToList();
            var floorWares = Wares.Floor().Where(w => StreetBuilder.Prefab(w.model) != null).ToList();
            var hung = floorWares.Where(w => w.size.z < 0.13f && w.size.y > 0.2f).ToList();      // thin and upright: frames, mirrors, wall rugs
            var rugs = floorWares.Where(w => w.size.y < 0.07f && !hung.Contains(w)).ToList();     // flat: rugs and mats
            // (like a shop's displays: the chairs and stools together, then the tables, the shelves and storage, the lamps,
            //  the big plants, a little decor; a few of each when there isn't room for all, low ones in front)
            var quota = new Dictionary<string, int> { ["seating"] = 10, ["tables"] = 8, ["storage"] = 7, ["lights"] = 6, ["plants"] = 6, ["decor"] = 4, ["bathroom"] = 2, ["frames"] = 1 };
            string[] order = { "seating", "tables", "storage", "lights", "plants", "decor", "bathroom", "frames" };
            var standing = floorWares.Except(hung).Except(rugs).GroupBy(w => w.cat).OrderBy(g => System.Array.IndexOf(order, g.Key) < 0 ? 99 : System.Array.IndexOf(order, g.Key))
                .SelectMany(g => g.OrderBy(w => Stable(w.id)).Take(quota.TryGetValue(g.Key, out int qn) ? qn : 2).OrderBy(w => w.size.y)).ToList();

            // ---- aisle 6: two runs of shelving across the shop, the homeware aisle between them
            float runU0 = T + 0.9f;
            int bays = Mathf.Clamp(Mathf.FloorToInt((W / 2f - runU0 - 0.1f) / bay), 2, 6);
            float rowA = v0 + gd / 2f, rowB = v0 + gd + 1.9f + gd / 2f;
            var runA = new List<GameObject>(); var runB = new List<GameObject>();
            for (int b = 0; b < bays; b++)
            {
                float u = runU0 + (b + 0.5f) * bay;
                var a = fit("sm_gondola", u, rowA, front, "Home shelving", true); if (a != null) runA.Add(a);
                var c = fit("sm_gondola", u, rowB, front, "Home shelving", true); if (c != null) runB.Add(c);
            }
            // (kitchen and table things first: they face each other across the aisle; the rest on the outer sides)
            int q = (shelfWares.Count + 3) / 4;
            Side(runA, "shelf_b", true, shelfWares.Take(q).ToList(), "aisle 6", shop);
            Side(runB, "shelf_f", false, shelfWares.Skip(q).Take(q).ToList(), "aisle 6", shop);
            Side(runA, "shelf_f", false, shelfWares.Skip(2 * q).Take(q).ToList(), "aisle 6", shop);
            Side(runB, "shelf_b", true, shelfWares.Skip(3 * q).ToList(), "aisle 6", shop);
            float midV = (rowA + rowB) / 2f;
            shop.aisles.Add(new ShopFloor.Aisle { number = 6, id = "home", name = "Home", start = at(runU0 - 0.7f, midV, 0), end = at(runU0 + bays * bay + 0.7f, midV, 0) });
            Hang(holder, "6  Home", at(runU0 + bays * bay / 2f, v0 - 0.5f, 0), front);

            // ---- the furniture corner: rows across, back to back in twos, a walkway between each pair
            var areas = new List<(float u0, float u1, float v0, float v1)>
            {
                (W / 2f + 0.4f, W - T - 1.3f, v0, v1),                                              // the right half (a walkway left along the wall)
                (T + 0.3f, W / 2f - 0.1f, rowB + gd / 2f + 1.3f + 1.6f, v1),                       // behind the shelving, behind the rugs
            };
            int placed = 0, row = 0, ai = 0;
            float rv = areas[0].v0, ru = areas[0].u0, depth = 0;
            var rowItems = new List<(Ware w, float u)>();
            void Flush()
            {
                if (rowItems.Count == 0) return;
                bool facesFront = row % 2 == 0;      // (the first of a pair faces the walkway in front of it, the second the one behind)
                Vector2 faces = facesFront ? front : V;
                foreach (var (w, u) in rowItems)
                {
                    float vc = facesFront ? rv + w.size.z / 2f : rv + depth - w.size.z / 2f;
                    var go = Put(holder, w.model, at(u, vc, 0), FrontYaw(w.model, faces), "Good_" + w.id);
                    if (go == null) continue;
                    Level(go, floorY, false);
                    var sg = go.AddComponent<ShopGood>();
                    sg.id = w.id; sg.where = "the furniture corner (Home, at the back)";
                    var out3 = PlanDoc.World(faces.x, faces.y, 0).normalized;
                    sg.stand = go.transform.position + out3 * (w.size.z / 2f + 0.6f); sg.stand.y = floorY;
                    shop.Add(sg);
                    _made++;
                    Ticket(holder, w, go.transform.position + out3 * (w.size.z / 2f + 0.03f), out3);
                    placed++;
                }
                rowItems.Clear();
                rv += depth + (row % 2 == 0 ? 0.15f : 1.4f);
                row++;
                depth = 0;
                ru = areas[ai].u0;
            }
            foreach (var w in standing)
            {
                float wid = Mathf.Max(w.size.x, 0.25f), dep = Mathf.Min(Mathf.Max(w.size.z, 0.25f), 1.3f);
                if (ru + wid > areas[ai].u1) Flush();
                if (rv + Mathf.Max(depth, dep) > areas[ai].v1)
                {
                    Flush();
                    if (++ai >= areas.Count) break;
                    rv = areas[ai].v0; ru = areas[ai].u0; row = 0;
                }
                rowItems.Add((w, ru + wid / 2f));
                ru += wid + 0.42f;
                depth = Mathf.Max(depth, dep);
            }
            if (ai < areas.Count) Flush();
            Hang(holder, "Furniture", at((areas[0].u0 + areas[0].u1) / 2f, v0 - 0.5f, 0), front);

            // ---- rugs and mats laid on the floor behind the shelving, fanned out on top of each other
            float rugV = rowB + gd / 2f + 1.3f + 0.8f;
            for (int i = 0; i < rugs.Count; i++)
            {
                var w = rugs[i];
                float u = T + 0.3f + Mathf.Max(w.size.x, w.size.z) / 2f + i * Mathf.Min(1.3f, (W / 2f - T - 2.8f) / Mathf.Max(1, rugs.Count - 1));
                var go = Put(holder, w.model, at(u, rugV, 0), FrontYaw(w.model, front) + (i % 2 == 0 ? 0f : -7f), "Good_" + w.id);
                if (go == null) continue;
                Level(go, floorY + 0.004f + i * 0.012f, false);
                foreach (var c in go.GetComponentsInChildren<Collider>()) if (c is BoxCollider bc) { bc.size = new Vector3(bc.size.x, Mathf.Max(bc.size.y, 0.03f), bc.size.z); }
                var sg = go.AddComponent<ShopGood>();
                sg.id = w.id; sg.where = "the rugs laid out in the Home section (behind aisle 6)";
                sg.stand = go.transform.position - PlanDoc.World(V.x, V.y, 0).normalized * 1.2f; sg.stand.y = floorY;
                shop.Add(sg); _made++; placed++;
            }

            // ---- mirrors, pictures and wall rugs on the right-hand wall
            Vector3 inward = -PlanDoc.World(U.x, U.y, 0).normalized;      // (off the right-hand wall, into the shop)
            float hv = v0 + 0.3f;
            foreach (var w in hung)
            {
                if (hv + w.size.x > v1) break;
                float vc = hv + w.size.x / 2f;
                var go = Put(holder, w.model, at(W - T - w.size.z / 2f - 0.02f, vc, 0), FrontYaw(w.model, -U), "Good_" + w.id);
                if (go == null) continue;
                Level(go, w.size.y > 1.3f ? floorY : floorY + 1.55f - w.size.y / 2f, false);
                var sg = go.AddComponent<ShopGood>();
                sg.id = w.id; sg.where = "on the right-hand wall of the Home section";
                sg.stand = go.transform.position + inward * 0.9f; sg.stand.y = floorY;
                shop.Add(sg); _made++; placed++;
                Ticket(holder, w, new Vector3(go.transform.position.x, floorY + 0.95f, go.transform.position.z) + inward * (w.size.z / 2f + 0.03f), inward);
                hv += w.size.x + 0.35f;
            }

            // ---- its lights
            foreach (float u in new[] { 4f, 12f })
                foreach (float v in new[] { v0 + 1.8f, v1 - 1.8f }) Hanging(holder, "sm_light_linear", at(u, v, 0), U);
            Debug.Log($"[Shop] the Home section: {shelfWares.Count} kinds on the shelves of aisle 6, {placed} pieces of furniture, rugs and wall things ({standing.Count} standing, {rugs.Count} rugs, {hung.Count} for the wall)");
        }

        /// <summary>The same number for the same words in every game (string.GetHashCode may differ between runs).</summary>
        static int Stable(string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h & 0x7fffffff; } }

        /// <summary>A price ticket standing in front of a piece of furniture: the price, and its name under it.</summary>
        static void Ticket(Transform parent, Ware w, Vector3 at, Vector3 outward)
        {
            var face = Quaternion.LookRotation(-outward, Vector3.up);
            Words(parent, Food.Money(w.price), at + Vector3.up * 0.16f, face, 0.05f, Red, "Price " + w.id);
            Words(parent, Shorten(w.name), at + Vector3.up * 0.1f, face, 0.022f, Ink, "Label " + w.id);
        }

        /// <summary>One side of an aisle, a bay at a time: its goods on the shelves from eye level out; the top shelf holds
        /// cases of spare stock.</summary>
        static void Side(List<GameObject> bays, string prefix, bool back, List<Ingredient> list, string where, ShopFloor shop)
            => Side(bays, prefix, back, list.Select(Wares.Of).ToList(), where, shop);

        static void Side(List<GameObject> bays, string prefix, bool back, List<Ware> list, string where, ShopFloor shop)
        {
            if (bays.Count == 0 || list.Count == 0) return;
            int per = Mathf.CeilToInt(list.Count / (float)bays.Count);
            for (int bi = 0; bi < bays.Count; bi++)
            {
                var go = bays[bi];
                var all = Spaces(go).Where(s => s.name.StartsWith(prefix) && Digit(s.name, prefix.Length) >= 0).ToList();
                if (all.Count == 0) continue;
                int top = all.Max(s => Digit(s.name, prefix.Length));
                var shelves = all.Where(s => Digit(s.name, prefix.Length) < top || all.Count == 1).OrderBy(s => Mathf.Abs(s.box.center.y - 1.15f)).ToList();
                Stock(go, shelves, list.Skip(bi * per).Take(per).ToList(), shop, where, 8, back);
                if (all.Count > 1) foreach (var s in all.Where(s => Digit(s.name, prefix.Length) == top)) Cases(go, s);
            }
        }

        static void AddTrolley(ShopFloor shop, Transform holder, Vector3 at, float yaw)
        {
            var tr = Put(holder, "sm_trolley", at, yaw, "Cart");
            if (tr == null) return;
            Solid(tr);
            var st = tr.AddComponent<ShopTrolleyStand>();
            st.index = shop.trolleys.Count;
            shop.trolleys.Add(st);
        }
    }

    /// <summary>What you have taken off the shelves and not paid for yet (yours alone; nobody else's game knows).</summary>
    public static class ShopBasket
    {
        public static readonly List<string> Things = new List<string>();
        static readonly List<ShopGood> _taken = new List<ShopGood>();
        public static int Max => ShopTrolley.Mine != null ? 60 : 24;
        public static float Total => Things.Select(Wares.Get).Where(i => i != null).Sum(i => i.price);
        static string Holder => ShopTrolley.Mine != null ? "cart" : "basket";
        public static string Said => Things.Count == 0 ? $"Your {Holder} is empty." : $"{char.ToUpperInvariant(Holder[0]) + Holder.Substring(1)}: {Things.Count} thing{(Things.Count == 1 ? "" : "s")}, {Food.Money(Total)}";

        public static event System.Action Changed;

        public static void Add(string id, ShopGood from = null)
        {
            var item = Wares.Get(id);
            if (item == null) return;
            if (Things.Count >= Max) { UI.Toasts.Say("coin", ShopTrolley.Mine != null ? "Your cart is full: pay for these first." : "Your basket is full: pay for these first, or take a cart (by the door).", "shop"); return; }
            Things.Add(id);
            if (from != null && from.Take()) _taken.Add(from);
            if (ShopTrolley.Mine != null) ShopTrolley.Mine.ShowUnpaid(id);
            Changed?.Invoke();
            UI.Toasts.Say("coin", $"{char.ToUpperInvariant(item.name[0]) + item.name.Substring(1)} in your {Holder}. {Said}", "shop");
        }

        public static void Empty(string why)
        {
            if (Things.Count == 0) return;
            Things.Clear();
            foreach (var g in _taken) if (g != null) g.PutBack();
            _taken.Clear();
            if (ShopTrolley.Mine != null) ShopTrolley.Mine.ClearUnpaid();
            Changed?.Invoke();
            if (why != null) UI.Toasts.Say("coin", why, "shop");
        }

        /// <summary>Paid for: the gaps stay on the shelves until they are filled again.</summary>
        public static void Paid()
        {
            Things.Clear();
            _taken.Clear();
            if (ShopTrolley.Mine != null) ShopTrolley.Mine.ClearUnpaid();
            Changed?.Invoke();
        }
    }

    /// <summary>One thing on a shop shelf.</summary>
    public class ShopGood : MonoBehaviour, IUsable, IWorded
    {
        public string id;
        /// <summary>Where it is in the shop, in words ("aisle 2", "the chillers along the back wall (dairy and eggs)").</summary>
        public string where;
        /// <summary>Where to stand to reach it (on the floor in front of its shelf).</summary>
        public Vector3 stand;
        public bool gone;

        public string Word(FirstPersonController me)
        {
            var item = Wares.Get(id);
            return item == null ? null : $"{item.name} · {Food.Money(item.price)}";
        }

        public void Use(FirstPersonController by)
        {
            ShopBasket.Add(id, this);
            Games.Sounds.Play("plop", transform.position, 0.35f, 1.2f);
        }

        /// <summary>Taken off the shelf (it leaves a gap), unless it is the last of its kind on show: nothing runs out.</summary>
        public bool Take()
        {
            var floor = ShopFloor.Current;
            if (floor == null || gone || floor.Showing(id) <= 1) return false;
            Show(false);
            return true;
        }

        public void PutBack() => Show(true);

        public void Show(bool on)
        {
            gone = !on;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = on;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = on;
        }
    }

    /// <summary>The baskets by the door: Use puts everything in yours back on the shelves.</summary>
    public class ShopBaskets : MonoBehaviour, IUsable, IWorded
    {
        public string Word(FirstPersonController me) => ShopBasket.Things.Count == 0 ? null : "return";
        public void Use(FirstPersonController by) => ShopBasket.Empty("Everything is back on the shelves.");
    }

    /// <summary>A staffed till on a checkout, or a self-checkout: Use pays for your basket (or trolley).</summary>
    public class ShopTill : MonoBehaviour, IUsable, IWorded
    {
        public bool self;
        public int number;
        public Vector3 bag, cashier, customer, faces;
        /// <summary>Who is on this till just now (a name), or null.</summary>
        public string staffed;

        public string Word(FirstPersonController me)
        {
            if (ShopBasket.Things.Count == 0) return null;
            return $"pay · {Food.Money(ShopBasket.Total)}";
        }
        public void Use(FirstPersonController by) => Pay(false);

        /// <summary>Near where what doesn't go in a bag is stood when it's paid for (the free floor nearest the customer's
        /// side of the till, or the trolley): see Shop.FreeFloor.</summary>
        public Vector3 FloorSpot(ShopTrolley trolley)
        {
            Vector3 p = trolley != null ? trolley.transform.position : customer;
            p.y = ShopFloor.Current != null ? ShopFloor.Current.centre.y - 1f : customer.y;
            return p;
        }

        /// <summary>Pays for my basket here. rung: whoever is on the till rang it up (I didn't press the till myself).</summary>
        public void Pay(bool rung)
        {
            if (ShopBasket.Things.Count == 0) { UI.Toasts.Say("coin", "Your basket is empty: take what you want off the shelves first.", "shop"); return; }
            float total = ShopBasket.Total;
            if (Wallet.Mine < total - 0.001f)
            {
                UI.Toasts.Say("coin", $"That comes to {Food.Money(total)}, and you have {Food.Money(Wallet.Mine)}. Put something back (the baskets by the door).", "shop");
                if (!self) Npc.Tell($"short it comes to {Food.Money(total)} and they have {Food.Money(Wallet.Mine)}");
                return;
            }
            var things = new List<string>(ShopBasket.Things);
            // into the trolley I push, else bagged up here; furniture stands on the floor beside me, to carry out as it is
            var trolley = ShopTrolley.Mine;
            Vector3 at = trolley != null ? trolley.BagSpot : bag;
            Quaternion rot = trolley != null ? trolley.transform.rotation : Quaternion.LookRotation(faces.sqrMagnitude > 0.01f ? faces : transform.forward, Vector3.up);
            Shop.BuyMine(things, at, rot, FloorSpot(trolley));
            if (trolley != null) trolley.Loading();
            Games.Sounds.Play(self ? "tap" : "ding", transform.position, 0.6f, self ? 1.6f : 1f);
            ShopBasket.Paid();
            // (which till: "till2", "self4"; a game that doesn't say still reads as plain "till")
            Npc.Tell($"sold {(self ? "self" : rung ? "rung" : "till")}{(rung ? "" : number.ToString())} {total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} {string.Join(",", things)}");
        }
    }

    /// <summary>The shop as a place: where its middle, door, tills, counter, aisles and stock room are; which goods are on
    /// show, where, and where the gaps are; a basket carried out of the door is forgotten. (Who works here: Npc.)</summary>
    public class ShopFloor : MonoBehaviour
    {
        /// <summary>The shop as it stands now (it is built again whenever the street changes).</summary>
        public static ShopFloor Current;
        public Vector3 centre, keeperAt, keeperFaces, door, inward, counter, counterFaces, counterCustomer, stockroom, trolleyBay;
        /// <summary>Where a customer stands at the drinks fridges, and at the freezers (zero: the store has none).</summary>
        public Vector3 drinksAt, freezersAt;
        public Vector3[] corners;
        public Transform goodsRoot;
        public int kinds;
        public readonly List<ShopTill> tills = new List<ShopTill>();
        public readonly List<ShopTrolleyStand> trolleys = new List<ShopTrolleyStand>();
        public readonly List<Aisle> aisles = new List<Aisle>();
        readonly Dictionary<string, List<ShopGood>> _goods = new Dictionary<string, List<ShopGood>>();
        float _next;

        public class Aisle { public int number; public string id, name; public Vector3 start, end; }

        public void Add(ShopGood g)
        {
            if (!_goods.TryGetValue(g.id, out var l)) _goods[g.id] = l = new List<ShopGood>();
            l.Add(g);
            kinds = _goods.Count;
        }

        public int Showing(string id) => _goods.TryGetValue(id, out var l) ? l.Count(g => g != null && !g.gone) : 0;
        public IEnumerable<ShopGood> All => _goods.Values.SelectMany(l => l).Where(g => g != null);
        public ShopGood First(string id) => _goods.TryGetValue(id, out var l) ? l.FirstOrDefault(g => g != null) : null;

        /// <summary>The gaps on the shelves, by where they are.</summary>
        public Dictionary<string, int> Gaps() => All.Where(g => g.gone).GroupBy(g => g.where).ToDictionary(x => x.Key, x => x.Count());
        public int GapCount => All.Count(g => g.gone);

        /// <summary>The shelves filled again (all of them, or one place: "aisle 3", "fresh", "the freezers (back right)").</summary>
        public int Restock(string where = null)
        {
            int n = 0;
            foreach (var g in All) if (g.gone && (where == null || g.where == where)) { g.PutBack(); n++; }
            return n;
        }

        /// <summary>Where something is sold, in words.</summary>
        public string WhereIs(string id)
        {
            var g = First(id);
            return g == null ? null : Describe(g.where);
        }

        public string Describe(string w)
        {
            if (w == null) return null;
            if (w.StartsWith("aisle ") && int.TryParse(w.Substring(6), out int k))
            {
                var a = aisles.FirstOrDefault(x => x.number == k);
                return a != null ? $"aisle {k} ({a.name})" : w;
            }
            if (w == "fresh") return "on the fruit and veg crates just inside the door";
            if (w.StartsWith("the furniture corner")) return "in the furniture corner of the Home section (behind the aisles, on the right; carried out as it is)";
            if (w == "bakery") return "on the bakery racks on the right as you come in";
            if (w == "drinks") return "in the drinks fridges on the right as you come in";
            return w;
        }

        /// <summary>The aisles and the other places, one line each (for whoever works here or is asked the way).</summary>
        public string Guide()
        {
            var lines = new List<string>();
            foreach (var a in aisles) lines.Add($"aisle {a.number}: {a.name}");
            lines.Add("by the door: fruit and veg on crates; bakery racks and drinks fridges on the right; registers 1 and 2 and three self-checkouts");
            lines.Add("on the ends of the aisles: snacks, Christmas things, drinks; offers at the back ends");
            lines.Add("behind the aisles, the Home section: aisle 6 on the left (two runs of shelving across the store: kitchen and table things, pans, mugs, glasses, cutlery, small appliances, lamps, candles, clocks, frames, small plants, toys); the furniture corner on the right (chairs, stools, side tables, small shelves, floor lamps, big plants), rugs laid on the floor behind aisle 6, mirrors and pictures on the right-hand wall. Furniture isn't bagged: it stands by the register to be carried home. Bigger furniture is sold online, on the phone.");
            lines.Add("at the back, past the Home section: deli counter (left), chest freezers (middle), upright freezers (right), chillers along the back wall (meat and fish, dairy and eggs, fresh noodles and tofu)");
            lines.Add("the stock room: through the swing doors at the back right");
            return string.Join("\n", lines);
        }

        /// <summary>Is this where trolleys are put back: the bay out front, just inside the door, or beside any of the
        /// rows of them (the ones kept inside too)?</summary>
        public bool ByTrolleys(Vector3 at)
        {
            float F(Vector3 d) { d.y = 0; return d.magnitude; }
            if (F(at - trolleyBay) < 3f || F(at - door) < 2.5f) return true;
            foreach (var s in trolleys) if (s != null && F(at - s.transform.position) < 2f) return true;
            return false;
        }

        public bool Inside(Vector3 p)
        {
            if (corners == null || corners.Length < 2) return (p - centre).sqrMagnitude < 18f * 18f;
            float x0 = corners.Min(c => c.x), x1 = corners.Max(c => c.x), z0 = corners.Min(c => c.z), z1 = corners.Max(c => c.z);
            return p.x > x0 - 0.3f && p.x < x1 + 0.3f && p.z > z0 - 0.3f && p.z < z1 + 0.3f && p.y < centre.y + 3f && p.y > centre.y - 3f;
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            if (NetGame.Headless) return;
            // as many trolleys stand in the shop as are not out (being pushed, or left somewhere)
            // (the ones already gone stay gone; others go from the end of the row; one comes back when one is returned)
            int hide = ShopTrolley.All.Count(x => x != null && x.gameObject.activeInHierarchy);
            foreach (var t in trolleys.Where(t => t != null).OrderByDescending(t => !t.gameObject.activeSelf).ThenByDescending(t => t.index).ToList())
                t.gameObject.SetActive(hide-- <= 0);
            var cam = Camera.main;
            if (cam == null) return;
            var me = Together.Media.Radio.LocalPlayer();
            var pos = me != null ? me.transform.position : cam.transform.position;
            if (ShopBasket.Things.Count > 0 && !Inside(pos) && (pos - door).sqrMagnitude > 4f * 4f)
                ShopBasket.Empty("You left the store without paying: everything is back on the shelves.");
        }
    }
}
