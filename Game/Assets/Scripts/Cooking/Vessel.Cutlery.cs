using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// A served plate or bowl has its cutlery laid beside it: a knife and fork for a dinner, a spoon for soup, porridge
    /// or pudding, a fork for cake or pasta, chopsticks for Chinese food (and a spoon if it's soupy), nothing for what is
    /// eaten in the hand (toast, sandwiches, pizza, biscuits). The fork lies to the left, the knife and spoon to the right
    /// (as the plate faces); with no room there (a wall, the table's edge) they rest on the plate instead. When it has
    /// been eaten the knife and fork lie together on the dirty plate until it is washed. A set with its own spoons or
    /// chopsticks (the rice bowls, the Khokhloma bowl) needs none. They are only drawn (nothing new to pick up or lose).
    /// </summary>
    public partial class Vessel
    {
        static readonly string[] ByHand =
        {
            "toast", "sandwich", "buterbrod", "pizza", "biscuit", "cookie", "fries", "shortbread", "scone", "flatbread", "bread roll", "pão de queijo",
            "pirozhki", "spring roll", "gingerbread", "bread and butter", "paçoca", "sushki", "pryaniki", "croissant", "char siu bao", "mince pie",
            "hot dog", "chili dog", "corn dog", "s'mores", "cornbread", "bagel", "toasted bun", "tater tots", "grilled cheese", "marshmallow", "graham cracker",
        };
        static readonly string[] Chinese =
        {
            "fried rice", "chow mein", "lo mein", "dumpling", "jiaozi", "siu mai", "har gow", "congee", "tangyuan", "ho fun", "kung pao",
            "mapo", "dan dan", "udon", "yakisoba", "ramen", "noodle soup", "singapore", "wonton", "char siu", "lo mai gai", "ants climbing",
            "potsticker", "glass noodles", "rice vermicelli", "in oyster sauce", "in black bean sauce", "hoisin", "sweet and sour", "tofu",
            "steamed fish", "sticky rice", "stir-fry", "egg custard",
        };
        static readonly string[] Spooned =
        {
            "soup", "stew", "broth", "curry", "congee", "porridge", "oatmeal", "kasha", "borscht", "shchi", "ukha", "solyanka", "feijoada", "feijão",
            "custard", "pudding", "compote", "crumble", "trifle", "jam", "cream", "brigadeiro", "doce de leite", "beijinho", "pudim",
            "chilli", "rice pudding", "fool", "açaí", "tvorog with", "sweet milk", "gravy", "meringue", "grits",
        };
        static readonly string[] Forked = { "cake", "pasta", "spaghetti", "carbonara", "bolognese", "lasagne", "lasagna", "macaroni", "mac and cheese", "penne", "salad", "pie", "pancakes", "blini", "syrniki", "oladyi", "medovik", "zapekanka", "omelette" };

        static bool Says(string dish, string[] words) => words.Any(w => dish.Contains(w));

        /// <summary>The cutlery for what is on this plate or in this bowl (catalogue ids), none for what is eaten by hand.</summary>
        public static string[] CutleryFor(VesselState s, Vessel v)
        {
            if (v == null || v.Id == "rice_bowls_set" || v.Id == "khokhloma_set") return new string[0];
            if (s.bits.Count == 0) return s.dirty ? (v.kind == Kind.Bowl ? new[] { "spoon" } : new[] { "fork", "table_knife" }) : new string[0];
            string dish = (s.dish ?? Food.DishName(s)).ToLowerInvariant();
            bool pudding = dish.Contains("mince pie") && (dish.Contains("cream") || dish.Contains("custard") || dish.Contains("brandy butter"));
            if (pudding) return new[] { "spoon" };
            if (Says(dish, ByHand) && !Says(dish, new[] { "french toast", "beans on toast", "egg on toast", "carne seca" })) return new string[0];
            // a piece of fruit, a bar of chocolate, an apple: in the hand
            var body = Food.Body(s).Select(b => Food.Get(b.id)).Where(i => i != null).ToList();
            if ((s.portions == null || s.portions.Count <= 1) && body.Count > 0 && body.All(i => i.kind == "fruit" || i.kind == "snack" || i.kind == "sweet") && Food.Doneness(s) < 0 && !Says(dish, Spooned)) return new string[0];
            bool soupy = s.water > 0.05f || Says(dish, Spooned);
            bool china = Says(dish, Chinese) || body.Count(i => i.origin == "china") * 2 > body.Count;
            if (china) return soupy ? new[] { "chopsticks", "spoon" } : new[] { "chopsticks" };
            if (soupy) return new[] { "spoon" };
            if (Says(dish, Forked)) return new[] { "fork" };
            if (v.kind == Kind.Bowl) return new[] { "spoon" };
            return new[] { "fork", "table_knife" };
        }

        /// <summary>Which way along its length a piece of cutlery's tip lies in its model (+1: +x). The knife's blade is
        /// much thinner than its handle, which tells us; all the cutlery is modelled the same way.</summary>
        static int _tipSign;
        internal static int TipSign
        {
            get
            {
                if (_tipSign != 0) return _tipSign;
                _tipSign = 1;
                var knife = Resources.Load<GameObject>("Catalogue/table_knife");
                var mf = knife != null ? knife.GetComponentInChildren<MeshFilter>() : null;
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
                {
                    float plusMin = float.MaxValue, plusMax = float.MinValue, minusMin = float.MaxValue, minusMax = float.MinValue;
                    foreach (var p in mf.sharedMesh.vertices)
                    {
                        if (p.x > 0.04f) { plusMin = Mathf.Min(plusMin, p.y); plusMax = Mathf.Max(plusMax, p.y); }
                        else if (p.x < -0.04f) { minusMin = Mathf.Min(minusMin, p.y); minusMax = Mathf.Max(minusMax, p.y); }
                    }
                    if (plusMax > plusMin && minusMax > minusMin && plusMax - plusMin > minusMax - minusMin) _tipSign = -1;      // (the thick end is the handle)
                }
                return _tipSign;
            }
        }

        /// <summary>What this is eaten with (the fork, else the chopsticks or the spoon), and how it lies when nobody has it.</summary>
        internal Transform EatWith { get; private set; }
        internal Vector3 EatRestAt; internal Quaternion EatRestRot;
        void ToEatWith(string id, Transform t) { if (id == "table_knife" || EatWith != null) return; EatWith = t; EatRestAt = t.localPosition; EatRestRot = t.localRotation; }
        /// <summary>How wide its hollow is.</summary>
        internal float Wide => Radius * Mathf.Abs(transform.lossyScale.x);

        /// <summary>The cutlery beside (or on) this plate or bowl, drawn as part of it.</summary>
        void LayCutlery(VesselState s)
        {
            var ids = CutleryFor(s, this);
            if (ids.Length == 0 || _food == null || _placed == null) return;
            Physics.SyncTransforms();
            var pb = _placed.Bounds;
            float scale = Mathf.Max(1e-4f, transform.lossyScale.y);
            float baseLocal = (pb.min.y - transform.position.y) / scale;
            float rimR = Mathf.Max(_radius, 0.06f) * 1.15f;
            float yaw = TipSign > 0 ? -90f : 90f;          // (its tip away from whoever sits at the plate)

            if (s.bits.Count == 0)
            {
                // eaten: knife and fork together on the plate, handles to the right; a spoon left in the bowl
                for (int i = 0; i < ids.Length; i++)
                {
                    var go = Shapes.Copy(ids[i], _food);
                    if (go == null) continue;
                    go.transform.localPosition = _floor + new Vector3(_radius * 0.2f + i * 0.018f, 0.006f + i * 0.003f, -_radius * 0.15f + i * 0.01f);
                    go.transform.localRotation = Quaternion.Euler(0, (TipSign > 0 ? 180f : 0f) + 35f, kind == Kind.Bowl ? 30f : 0f);      // (a spoon leans in a bowl)
                    ToEatWith(ids[i], go.transform);
                }
                return;
            }

            // beside it: fork on the left, knife then spoon on the right, chopsticks on the right
            var spots = new List<(string id, Vector3 at)>();
            float right = rimR + 0.03f;
            foreach (var id in ids)
            {
                if (id == "fork") spots.Add((id, new Vector3(-(rimR + 0.03f), 0, 0)));
                else { spots.Add((id, new Vector3(right, 0, 0))); right += id == "chopsticks" ? 0.045f : 0.032f; }
            }
            foreach (var (id, side) in spots)
            {
                var go = Shapes.Copy(id, _food);
                if (go == null) continue;
                Vector3 local = new Vector3(side.x, baseLocal + 0.002f / scale, _floor.z + side.z);
                Vector3 world = transform.TransformPoint(local);
                // room for it on the table there? (a level surface at the plate's foot, nothing standing in the way)
                bool room = Physics.Raycast(world + Vector3.up * 0.12f, Vector3.down, out var hit, 0.2f, ~0, QueryTriggerInteraction.Ignore)
                            && Mathf.Abs(hit.point.y - pb.min.y) < 0.02f && !hit.collider.transform.IsChildOf(transform);
                if (room)
                    foreach (var c in Physics.OverlapBox(world + Vector3.up * 0.016f, new Vector3(0.016f, 0.008f, 0.1f), transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (c == hit.collider || c.transform.IsChildOf(transform)) continue;      // (the table, the plate)
                        room = false;
                        break;
                    }
                if (room)
                {
                    go.transform.localPosition = local;
                    go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                }
                else
                {
                    // on the plate's rim instead, slanting across its right side
                    go.transform.localPosition = _floor + new Vector3(_radius * (side.x < 0 ? -0.35f : 0.35f), 0.012f, -_radius * 0.1f);
                    go.transform.localRotation = Quaternion.Euler(0, yaw + (side.x < 0 ? -25f : 25f), 0);
                }
                ToEatWith(id, go.transform);
            }
        }
    }
}
