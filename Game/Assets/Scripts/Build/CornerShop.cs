using System.Collections.Generic;
using System.IO;
using System.Linq;
using Together.Cooking;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The corner shop on its plot of the street: a one-room shop with a big window under a striped awning and its name
    /// over the door; inside, shelves along the walls with every ingredient on them, baskets by the door, a counter
    /// with a brass till and a self-checkout. Use on something on a shelf puts one in your basket; Use on the till or
    /// the self-checkout pays for the basket from your wallet, and your shopping is set down there in a crate to carry
    /// home. A shopkeeper stands behind the counter when there is a body for one (Avatars/shopkeeper.vrm).
    /// </summary>
    public static class CornerShop
    {
        const float W = 9, D = 6, H = 3.0f;

        static Vector2 M(StreetDoc.Plot p, float u, float v)
        {
            bool ns = p.face == 'N' || p.face == 'S';
            float across = ns ? p.W : p.D, deep = ns ? p.D : p.W;
            v += Mathf.Clamp((deep - D) * 0.3f, 1.5f, 4f);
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
            d.storeys.Add(new PlanDoc.Storey { id = p.id + "_G", name = "Shop", z = 0, h = H });
            Vector2 a = M(p, 0, 0), b = M(p, W, D);
            d.rooms.Add(new PlanDoc.Room
            {
                id = d.NewId("R"), name = "Corner shop", storey = d.storeys[0].id, x0 = PlanDoc.Snap(Mathf.Min(a.x, b.x)), y0 = PlanDoc.Snap(Mathf.Min(a.y, b.y)), x1 = PlanDoc.Snap(Mathf.Max(a.x, b.x)), y1 = PlanDoc.Snap(Mathf.Max(a.y, b.y)),
                wall = "wall_butter", floor = "floor_honey",
            });
            void Open(string kind, bool alongU, float line, float at, float w, float zb, float zt, int mullions)
            {
                Vector2 c = alongU ? M(p, at, line) : M(p, line, at);
                bool wallAlongX = alongU == ns;
                d.openings.Add(new PlanDoc.Opening { id = d.NewId(kind + "_"), storey = d.storeys[0].id, kind = kind, axis = wallAlongX ? 'y' : 'x', pos = PlanDoc.Snap(wallAlongX ? c.y : c.x), at = wallAlongX ? c.x : c.y, w = w, zb = zb, zt = zt, mullions = mullions });
            }
            Open("door", true, 0, 1.6f, 1.0f, 0, 2.1f, 0);
            Open("window", true, 0, 5.6f, 3.4f, 0.55f, 2.15f, 3);
            Open("window", false, W, 3f, 1.4f, 1.0f, 2.15f, 1);
            return d;
        }

        static GameObject Put(Transform parent, string id, Vector3 at, float yaw, string name = null)
        {
            var prefab = StreetBuilder.Prefab(id);
            if (prefab == null) return null;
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

        public static void Build(StreetDoc.Plot p, Transform parent)
        {
            var holder = new GameObject("Corner shop").transform;
            holder.SetParent(parent, false);
            Vector2 U = M(p, 1, 0) - M(p, 0, 0), V = M(p, 0, 1) - M(p, 0, 0), front = -V;
            Vector3 At(float u, float v, float z) { var m = M(p, u, v); return PlanDoc.World(m.x, m.y, z); }
            var shop = holder.gameObject.AddComponent<ShopFloor>();
            shop.centre = At(W / 2, D / 2, 1f);

            // outside: the name over the door and window, the awning over the window
            float ft = HouseBuilder.FT;
            Level(Put(holder, "shop_sign", At(4.5f, -ft - 0.005f, 2.6f), FrontYaw("shop_sign", front)), 2.93f, true);
            Level(Put(holder, "shop_awning", At(5.6f, -ft - 0.005f, 2.3f), FrontYaw("shop_awning", front)), 2.32f, true);

            // shelves: four along the back wall, two along the wall by the door
            var bays = new List<(Vector3 at, Vector2 face, Vector2 along)>();
            foreach (float u in new[] { 0.95f, 2.65f, 4.35f, 6.05f }) bays.Add((At(u, D - PlanDoc.T - 0.02f, 0), front, U));
            foreach (float v in new[] { 2.3f, 4.0f }) bays.Add((At(PlanDoc.T + 0.02f, v, 0), U, V));
            var goods = Food.All.Select(f => f.id).ToList();
            float[] levels = { 0.27f, 0.67f, 1.07f, 1.44f };
            int slot = 0;
            foreach (var (at, face, along) in bays)
            {
                var shelf = Put(holder, "shop_shelf", at, FrontYaw("shop_shelf", face), "Shelf");
                if (shelf != null)
                {
                    // (solid as its boards, not as the box round it: what is on its shelves can be reached)
                    foreach (var c in shelf.GetComponents<Collider>()) Object.DestroyImmediate(c);
                    foreach (var mf in shelf.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null && !mf.name.Contains("__at_")) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
                Vector3 f3 = PlanDoc.World(face.x, face.y, 0), a3 = PlanDoc.World(along.x, along.y, 0);
                for (int level = 2; level >= 0 && slot < goods.Count; level--)
                    for (int k = -1; k <= 1 && slot < goods.Count; k += 2, slot++)
                    {
                        // (two kinds to a shelf, three of each in a row)
                        var item = Food.Get(goods[slot]);
                        for (int n = 0; n < 3; n++)
                        {
                            var pos = at + a3 * (k * 0.37f + (n - 1) * 0.2f) + f3 * 0.2f + Vector3.up * levels[level];
                            var g = Put(holder, "food_" + item.id, pos, FrontYaw("food_" + item.id, face) + (n - 1) * 9f, "Good_" + item.id);
                            if (g == null) continue;
                            Level(g, levels[level] + 0.002f, false);
                            g.AddComponent<ShopGood>().id = item.id;
                        }
                    }
            }
            shop.kinds = slot;

            // baskets by the door
            for (int i = 0; i < 3; i++)
            {
                var b = Put(holder, "shop_basket", At(0.55f, 0.75f, 0.01f + i * 0.13f), FrontYaw("shop_basket", front) + i * 4f, "Baskets");
                if (b != null) b.AddComponent<ShopBaskets>();
            }

            // the counter with its till; whoever keeps shop stands behind it
            var counterAt = At(7.1f, 4.1f, 0);
            Put(holder, "shop_counter", counterAt, FrontYaw("shop_counter", front), "Counter");
            var till = Put(holder, "shop_till", At(7.55f, 4.1f, 0.95f), FrontYaw("shop_till", front), "Till");
            if (till != null) { var t = till.AddComponent<ShopTill>(); t.self = false; t.bag = At(6.5f, 4.1f, 0.96f); }
            var self = Put(holder, "shop_selfcheckout", At(W - PlanDoc.T - 0.4f, 1.7f, 0), FrontYaw("shop_selfcheckout", -U), "Self-checkout");
            if (self != null)
            {
                var t = self.AddComponent<ShopTill>(); t.self = true;
                var mark = self.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name.EndsWith("__at_bag"));
                t.bag = mark != null ? mark.position + Vector3.up * 0.02f : self.transform.position + Vector3.up * 1f;
            }
            shop.keeperAt = At(7.1f, 4.85f, 0);
            shop.keeperFaces = PlanDoc.World(front.x, front.y, 0);
            shop.door = At(1.6f, 0, 1f);
            Debug.Log($"[Shop] the corner shop is open on {p.name}: {slot} kinds of food on {bays.Count} shelves, a till and a self-checkout");
        }
    }

    /// <summary>What you have taken off the shelves and not paid for yet (yours alone; nobody else's game knows).</summary>
    public static class ShopBasket
    {
        public static readonly List<string> Things = new List<string>();
        public static float Total => Things.Select(Food.Get).Where(i => i != null).Sum(i => i.price);
        public static string Said => Things.Count == 0 ? "Your basket is empty." : $"Basket: {Things.Count} thing{(Things.Count == 1 ? "" : "s")}, {Food.Money(Total)}";

        public static void Add(string id)
        {
            var item = Food.Get(id);
            if (item == null) return;
            if (Things.Count >= 24) { UI.Toasts.Say("coin", "Your basket is full: pay for these first.", "shop"); return; }
            Things.Add(id);
            UI.Toasts.Say("coin", $"{char.ToUpperInvariant(item.name[0]) + item.name.Substring(1)} in your basket. {Said}", "shop");
        }

        public static void Empty(string why)
        {
            if (Things.Count == 0) return;
            Things.Clear();
            if (why != null) UI.Toasts.Say("coin", why, "shop");
        }
    }

    /// <summary>One thing on a shop shelf.</summary>
    public class ShopGood : MonoBehaviour, IUsable, IWorded
    {
        public string id;
        public string Word(FirstPersonController me)
        {
            var item = Food.Get(id);
            return item == null ? null : $"{char.ToUpperInvariant(item.name[0]) + item.name.Substring(1)} · {Food.Money(item.price)} · {Controls.Describe(Controls.Get("use")[0])}: put one in your basket";
        }
        public void Use(FirstPersonController by)
        {
            ShopBasket.Add(id);
            Games.Sounds.Play("plop", transform.position, 0.35f, 1.2f);
        }
    }

    /// <summary>The baskets by the door: Use puts everything in yours back on the shelves.</summary>
    public class ShopBaskets : MonoBehaviour, IUsable, IWorded
    {
        public string Word(FirstPersonController me) => ShopBasket.Things.Count == 0 ? "Baskets · take things off the shelves; they go in yours" : $"{ShopBasket.Said} · {Controls.Describe(Controls.Get("use")[0])}: put it all back";
        public void Use(FirstPersonController by) => ShopBasket.Empty("Everything is back on the shelves.");
    }

    /// <summary>The till on the counter, or the self-checkout: Use pays for your basket.</summary>
    public class ShopTill : MonoBehaviour, IUsable, IWorded
    {
        public bool self;
        public Vector3 bag;
        public string Word(FirstPersonController me)
        {
            string name = self ? "Self-checkout" : "The till";
            if (ShopBasket.Things.Count == 0) return name + " · your basket is empty";
            return $"{name} · {ShopBasket.Said} · {Controls.Describe(Controls.Get("use")[0])}: pay (you have {Food.Money(Wallet.Mine)})";
        }
        public void Use(FirstPersonController by)
        {
            if (ShopBasket.Things.Count == 0) { UI.Toasts.Say("coin", "Your basket is empty: take what you want off the shelves first.", "shop"); return; }
            float total = ShopBasket.Total;
            if (Wallet.Mine < total - 0.001f) { UI.Toasts.Say("coin", $"That comes to {Food.Money(total)}, and you have {Food.Money(Wallet.Mine)}. Put something back (the baskets by the door).", "shop"); return; }
            Shop.BuyMine(new List<string>(ShopBasket.Things), bag, transform.rotation);
            Games.Sounds.Play(self ? "tap" : "ding", transform.position, 0.6f, self ? 1.6f : 1f);
            var floor = GetComponentInParent<ShopFloor>();
            if (floor != null) floor.Sold(ShopBasket.Things.Count, total, self);
            ShopBasket.Things.Clear();
        }
    }

    /// <summary>The shop as a place: greets whoever comes in, forgets a basket carried off, and stands the shopkeeper.</summary>
    public class ShopFloor : MonoBehaviour
    {
        public Vector3 centre, keeperAt, keeperFaces, door;
        public int kinds;
        bool _inside; float _next;
        Avatars.AvatarBody _keeper; bool _asked;

        static readonly string[] Hello = { "Morning! Baskets are by the door.", "Hello, love. Shout if you can't find something.", "Come in, come in. The strawberries are good today.", "Welcome back. Take your time." };
        static readonly string[] Thanks = { "There you go. Mind how you carry it.", "Lovely. See you again soon.", "All yours. Something nice for supper, I hope?", "Thank you! The crate's on the counter." };

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            var cam = Camera.main;
            if (cam == null || Net.NetGame.Headless) return;
            float d = Vector3.Distance(cam.transform.position, centre);
            if (!_asked && d < 40f && !Application.isBatchMode) { _asked = true; Keeper(); }
            bool inside = d < 5.2f && Mathf.Abs(cam.transform.position.y - centre.y) < 2.5f;
            if (inside && !_inside && _keeper != null) UI.Toasts.Say("home", "Shopkeeper: " + Hello[Random.Range(0, Hello.Length)], "shop");
            _inside = inside;
            if (d > 16f && ShopBasket.Things.Count > 0) ShopBasket.Empty("You left the shop without paying: your basket is back on the shelves.");
        }

        public void Sold(int things, float total, bool self)
        {
            if (!self && _keeper != null) UI.Toasts.Say("home", $"Shopkeeper: That's {Food.Money(total)}. " + Thanks[Random.Range(0, Thanks.Length)], "shop");
        }

        async void Keeper()
        {
            try
            {
                string path = Path.Combine(Net.NetGame.AvatarFolder, "shopkeeper.vrm");
                if (!File.Exists(path)) { Debug.Log("[Shop] nobody behind the counter: no Avatars/shopkeeper.vrm"); return; }
                var body = await Avatars.AvatarBody.LoadAsync(File.ReadAllBytes(path), "shopkeeper");
                if (body == null || this == null) return;
                body.transform.SetParent(transform, true);
                body.transform.SetPositionAndRotation(keeperAt, Quaternion.LookRotation(keeperFaces, Vector3.up));
                _keeper = body;
                Debug.Log("[Shop] the shopkeeper is behind the counter");
            }
            catch (System.Exception e) { Debug.LogWarning("[Shop] couldn't stand the shopkeeper: " + e.Message); }
        }
    }
}
