using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>One thing that can be bought: food (its id is the ingredient's, "milk") or anything else in the catalogue
    /// (its id is "home:" and the catalogue id, "home:mug").</summary>
    public class Ware
    {
        public string id, name, model, cat, dept;
        public float price;
        /// <summary>Its size as modelled (x across, y up, z deep), metres.</summary>
        public Vector3 size;
        public bool Food => dept == "food";
        /// <summary>Fits in a paper bag (a mug, a candle, a cushion); otherwise it is carried out as it is (a chair).</summary>
        public bool Bagged => Food || Mathf.Max(size.x, size.y, size.z) <= 0.42f && size.x * size.y * size.z < 0.03f;
    }

    /// <summary>
    /// What is sold, food or not, by one id: its name, price and the model it is. Food is priced in goods.py; everything
    /// else in the catalogue is priced here, like a budget homeware store (a mug ¢1.49, a stool ¢9.99, a sofa ¢249), by
    /// what sort of thing it is and how big, cheapest to dearest within its sort. The host's building stays free; these are
    /// the prices at the supermarket's Home section and in the phone's online store.
    /// </summary>
    public static class Wares
    {
        public const string Home = "home:";

        class Item { public string id, name, cat, set; public Vector3 size; }
        static Dictionary<string, Item> _items;
        static Dictionary<string, float> _prices;
        static readonly Dictionary<string, Ware> _wares = new Dictionary<string, Ware>();

        /// <summary>Price ranges by sort (cheapest, dearest).</summary>
        static readonly Dictionary<string, (float lo, float hi)> Range = new Dictionary<string, (float, float)>
        {
            ["kitchen"] = (1.49f, 79f), ["decor"] = (1.99f, 59f), ["seating"] = (7.99f, 249f), ["storage"] = (4.99f, 179f),
            ["tables"] = (14.99f, 189f), ["electronics"] = (7.99f, 349f), ["lights"] = (2.99f, 79f), ["games"] = (2.99f, 449f),
            ["outdoor"] = (2.99f, 299f), ["toys"] = (2.99f, 119f), ["frames"] = (1.99f, 39f), ["plants"] = (1.99f, 39f),
            ["bathroom"] = (1.99f, 299f), ["beds"] = (69f, 279f), ["fitness"] = (4.99f, 99f), ["seasonal"] = (2.99f, 49f),
            ["street"] = (9.99f, 199f),
        };

        /// <summary>A few things priced by hand (where size says the wrong thing).</summary>
        static readonly Dictionary<string, float> Fixed = new Dictionary<string, float>
        {
            ["mug"] = 1.49f, ["mug_hearts"] = 1.99f, ["mug_tall"] = 1.99f, ["teacup"] = 2.49f, ["glass_tumbler"] = 0.99f, ["glass_tall"] = 1.29f,
            ["fork"] = 0.49f, ["table_knife"] = 0.49f, ["spoon"] = 0.49f, ["teaspoon"] = 0.39f, ["chopsticks"] = 0.99f, ["cutlery_tray"] = 3.49f,
            ["cook_plate"] = 1.99f, ["cook_bowl"] = 1.79f, ["tea_towel"] = 1.49f, ["cook_pan"] = 7.99f, ["cook_pot"] = 8.99f, ["cook_dish"] = 6.99f,
            ["cook_board"] = 3.99f, ["kettle"] = 12.99f, ["toaster"] = 11.99f, ["microwave"] = 39f, ["rice_cooker"] = 19.99f, ["stand_mixer"] = 59f,
            ["coffee_machine"] = 49f, ["samovar"] = 69f, ["pool_table"] = 449f, ["hot_tub"] = 299f, ["arcade_cabinet"] = 349f, ["piano"] = 299f,
            ["tv_wall_75"] = 349f, ["tv_wall_55"] = 249f, ["cinema_screen_wall"] = 299f, ["gaming_pc_glass"] = 299f, ["rubber_duck"] = 0.99f,
            ["bicycle"] = 149f, ["bike_road"] = 279f, ["bike_mountain"] = 249f, ["bike_bmx"] = 129f, ["bike_kids"] = 69f, ["bike_tandem"] = 289f, ["bike_cargo"] = 299f, ["bike_swallow"] = 649f, ["wings_angel"] = 499f, ["shoes_comet"] = 799f, ["gloves_comet"] = 899f, ["shoes_swift"] = 119f, ["wings_dark"] = 499f, ["wings_dragon"] = 459f, ["wings_fairy"] = 379f, ["wings_plane"] = 899f, ["hat_heli"] = 349f, ["pogo_stick"] = 59f, ["fishing_rod"] = 24.99f, ["fish_tank"] = 49f, ["fish_tank_big"] = 189f, ["unicycle"] = 119f,
            ["fireworks_box"] = 24.99f, ["fireworks_crate"] = 149f, ["fireworks_tube"] = 4.99f, ["fireworks_wheel"] = 19.99f, ["fireworks_fountain"] = 5.99f, ["sky_lantern"] = 3.99f, ["sparkler"] = 1.49f, ["long_match"] = 2.49f,
            ["skateboard"] = 34.99f, ["longboard"] = 49.99f, ["penny_board"] = 27.99f, ["hoverboard"] = 149.99f, ["scooter_kick"] = 39.99f,
            ["plant_succulent"] = 1.99f, ["candles_set"] = 2.99f, ["paper_bag"] = 0.10f,
            ["pond_rock_a"] = 45f, ["pond_rock_b"] = 39f, ["pond_rock_c"] = 35f, ["pond_pebbles"] = 9.99f, ["sea_lamp_shell"] = 64.99f, ["sea_lamp_jar"] = 34.99f, ["sea_coral_pot"] = 22.99f, ["sea_pearl_dish"] = 27.99f, ["sea_sheep_plush"] = 24.99f, ["pond_reeds"] = 14.99f, ["pond_iris"] = 12.99f,
        };

        /// <summary>Never sold: the shop's own fittings, the cooking shapes, the street's road furniture, what crackers hold.</summary>
        public static bool Sold(string catalogueId)
        {
            if (string.IsNullOrEmpty(catalogueId)) return false;
            if (catalogueId.StartsWith("food_") || catalogueId.StartsWith("sm_") || catalogueId.StartsWith("trade_") || catalogueId.StartsWith("shop_") || catalogueId.StartsWith("lift_") || catalogueId.StartsWith("pond_lily")) return false;      // (lift_: the parts lifts are built from)
            switch (catalogueId)
            {
                case "cook_kit": case "food_bits": case "delivery_crate": case "flatpack_box": case "cracker": case "cracker_half":
                case "paper_crown": case "bin_bag": case "paper_bag": case Together.Wear.Wearables.RedCap:
                    return false;
            }
            Load();
            return _items.TryGetValue(catalogueId, out var it) && it.cat != "food";
        }

        static void Load()
        {
            if (_items != null) return;
            _items = new Dictionary<string, Item>();
            var text = Resources.Load<TextAsset>("catalogue");
            if (text != null)
                foreach (var it in (JArray)JObject.Parse(text.text)["items"])
                {
                    var s = it["size"] as JArray;
                    // (the catalogue's sizes are Blender's: x across, y deep, z up)
                    var size = s != null && s.Count == 3 ? new Vector3((float)s[0], (float)s[2], (float)s[1]) : Vector3.one * 0.3f;
                    _items[(string)it["id"]] = new Item { id = (string)it["id"], name = (string)it["name"], cat = (string)it["cat"], set = (string)it["set"], size = size };
                }
            // each sort, cheapest to dearest by how much of a thing it is
            _prices = new Dictionary<string, float>();
            foreach (var g in _items.Values.Where(i => i.cat != "food" && !Fireworks(i.id)).GroupBy(i => i.cat))
            {
                var r = Range.TryGetValue(g.Key, out var rr) ? rr : (2.99f, 99f);
                var list = g.OrderBy(i => Bulk(i.size)).ToList();
                for (int k = 0; k < list.Count; k++)
                {
                    float t = list.Count == 1 ? 0.5f : k / (float)(list.Count - 1);
                    _prices[list[k].id] = Nice(r.Item1 * Mathf.Pow(r.Item2 / r.Item1, t));
                }
            }
            foreach (var kv in Fixed) _prices[kv.Key] = kv.Value;
            foreach (var kv in Together.Wear.Wearables.Prices) _prices[kv.Key] = kv.Value;
            foreach (var d in Together.Park.ParkPiece.Defs.Values) _prices[d.id] = d.price;      // (the skate park's pieces say their own: Art/catalogue_gen/park.py)
        }

        // (the fireworks have prices of their own above, and don't move the other games' prices)
        static bool Fireworks(string id) => id.StartsWith("fireworks_") || id == "sky_lantern" || id == "sparkler" || id == "long_match";

        // (a flat rug is not as much as a wardrobe: what it holds and how far it reaches both count)
        static float Bulk(Vector3 s) => Mathf.Log(s.x * s.y * s.z + 0.0005f) + 1.5f * Mathf.Log(Mathf.Max(s.x, s.y, s.z) + 0.05f);

        /// <summary>A shop's kind of price: 1.49, 7.99, 24.99, 149.</summary>
        static float Nice(float p)
        {
            if (p < 1f) return Mathf.Round(p * 10f) / 10f - 0.01f;
            if (p < 10f) return Mathf.Max(0.99f, Mathf.Round(p * 2f) / 2f - 0.01f);
            if (p < 100f) return Mathf.Round(p) - 0.01f;
            return Mathf.Round(p / 10f) * 10f - 1f;
        }

        /// <summary>A catalogue thing's price (sold or not; 0 when it isn't in the catalogue).</summary>
        public static float PriceOf(string catalogueId)
        {
            Load();
            return catalogueId != null && _prices.TryGetValue(catalogueId, out var p) ? p : 0f;
        }

        /// <summary>What a catalogue thing is called in a shop: short, in lower case ("dining chair", "snake plant in a pot").</summary>
        public static string NameOf(string catalogueId)
        {
            Load();
            string label = Kitchen.Label(catalogueId);
            if (label != null) return label;
            if (catalogueId == null || !_items.TryGetValue(catalogueId, out var it) || string.IsNullOrEmpty(it.name) || it.name == catalogueId)
                return catalogueId == null ? null : System.Text.RegularExpressions.Regex.Replace(catalogueId.Replace('_', ' '), @"\s+\d+$", "");
            string n = it.name.Trim();
            int cut = n.IndexOf(": ", System.StringComparison.Ordinal);
            if (cut > 2) n = n.Substring(0, cut);                                                  // "Esteira: woven straw mat": the name, not what it is
            cut = n.IndexOf(", ", System.StringComparison.Ordinal);
            if (cut > 3) n = n.Substring(0, cut);
            n = System.Text.RegularExpressions.Regex.Replace(n, @"\s+\d+$", "");                  // "Wooden Table 1"
            if (n.Length > 34) { cut = n.IndexOf(" with ", System.StringComparison.Ordinal); if (cut > 3) n = n.Substring(0, cut); }
            // "Plastic Monobloc Chair": title case is lowered; a name that starts a proper noun keeps it
            var words = n.Split(' ');
            bool title = words.Length > 1 && words.All(w => w.Length == 0 || !char.IsLetter(w[0]) || char.IsUpper(w[0]));
            if (title) n = n.ToLowerInvariant();
            else if (n.Length > 1 && char.IsUpper(n[0]) && !char.IsUpper(n[1]) && words[0].Length > 1 && !Proper(words[0])) n = char.ToLowerInvariant(n[0]) + n.Substring(1);
            return n;
        }

        static bool Proper(string w) => w == "Russian" || w == "Brazilian" || w == "Festa" || w == "Chinese" || w == "Belfast" || w == "Gzhel" || w == "Khokhloma" || w == "Ming" || w == "Chesterfield" || w == "Palekh" || w == "Dymkovo";

        public static string Category(string catalogueId) { Load(); return catalogueId != null && _items.TryGetValue(catalogueId, out var it) ? it.cat : null; }
        public static Vector3 Size(string catalogueId) { Load(); return catalogueId != null && _items.TryGetValue(catalogueId, out var it) ? it.size : Vector3.one * 0.3f; }

        /// <summary>Every catalogue thing that is sold, by sort.</summary>
        public static IEnumerable<string> AllSold() { Load(); return _items.Keys.Where(id => Sold(id) && !Elsewhere(id)); }
        /// <summary>Only its own shop has it (World/SkyGood.cs): the hoverboard in the clouds, what the clams under the sea sell.</summary>
        public static bool Elsewhere(string id) => id == "hoverboard" || id == "sea_lamp_shell" || id == "sea_lamp_jar" || id == "sea_coral_pot" || id == "sea_pearl_dish" || id == "sea_sheep_plush" || Together.Wear.Wearables.IsTail(id);

        /// <summary>A ware by id: an ingredient id, or "home:" and a catalogue id.</summary>
        public static Ware Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_wares.TryGetValue(id, out var w)) return w;
            if (id.StartsWith(Home))
            {
                string cid = id.Substring(Home.Length);
                if (!Sold(cid)) return null;
                w = new Ware { id = id, model = cid, name = NameOf(cid), price = PriceOf(cid), cat = Category(cid), dept = "home", size = Size(cid) };
            }
            else
            {
                var i = Cooking.Food.Get(id);
                if (i == null) return null;
                w = Of(i);
            }
            _wares[id] = w;
            return w;
        }

        public static Ware Of(Ingredient i)
        {
            if (i == null) return null;
            if (_wares.TryGetValue(i.id, out var w)) return w;
            return _wares[i.id] = new Ware { id = i.id, model = "food_" + i.id, name = i.name, price = i.price, cat = "food", dept = "food", size = Vector3.one * 0.12f };
        }

        /// <summary>The ware a catalogue thing is ("mug" → home:mug, "food_milk" → milk).</summary>
        public static Ware ForModel(string catalogueId)
        {
            if (string.IsNullOrEmpty(catalogueId)) return null;
            if (catalogueId.StartsWith("food_")) return Of(Cooking.Food.Get(catalogueId));
            return Get(Home + catalogueId);
        }

        public static string IdOf(string catalogueId) => ForModel(catalogueId)?.id;

        // ------------------------------------------------------------------ the supermarket's Home section

        /// <summary>For the homeware shelves: kitchen and table things, candles, clocks, small lamps and plants, frames,
        /// cushions, toys; everything small enough for a shelf and a paper bag.</summary>
        public static List<Ware> Shelves()
        {
            Load();
            var ok = new HashSet<string> { "kitchen", "decor", "lights", "plants", "frames", "toys", "bathroom", "seasonal", "electronics", "fitness", "games" };
            return _items.Values.Where(i => ok.Contains(i.cat) && Sold(i.id) && !Elsewhere(i.id) && !Fitted(i.id) && !Weapon(i.id) && !FoodShaped(i.id) && !i.id.StartsWith("chess_")
                    && Mathf.Max(i.size.x, i.size.y, i.size.z) <= 0.62f && i.size.y <= 0.55f && i.size.x * i.size.y * i.size.z < 0.06f)
                .Select(i => Get(Home + i.id)).Where(w => w != null).OrderBy(w => Order(w.cat)).ThenBy(w => w.name).ToList();
        }

        /// <summary>For the furniture corner: what one person carries home (a chair, a stool, a side table, a small shelf,
        /// a floor lamp, a rug, a big plant, a mirror).</summary>
        public static List<Ware> Floor()
        {
            Load();
            var ok = new HashSet<string> { "seating", "tables", "storage", "lights", "plants", "frames", "decor", "bathroom" };
            return _items.Values.Where(i => ok.Contains(i.cat) && Sold(i.id) && !Elsewhere(i.id) && !Fitted(i.id) && !Hanging(i.id) && !Heavy(i.id) && !FoodShaped(i.id)
                    && (Mathf.Max(i.size.x, i.size.y, i.size.z) > 0.62f || i.size.y > 0.55f || i.size.x * i.size.y * i.size.z >= 0.06f)
                    && Carried(i))
                .Select(i => Get(Home + i.id)).Where(w => w != null).OrderBy(w => Order(w.cat)).ThenBy(w => w.name).ToList();
        }

        // (one person can carry it: not much more than a chair, or flat like a rug or a mat)
        static bool Carried(Item i)
        {
            var s = i.size;
            bool flat = s.y < 0.05f && Mathf.Max(s.x, s.z) < 3.1f;
            return flat || s.x * s.y * s.z <= 0.36f && Mathf.Max(s.x, s.y, s.z) <= 1.95f && Mathf.Max(s.x, s.z) <= 1.25f;
        }

        static bool Fitted(string id) => id.Contains("_fitted") || id.StartsWith("kitchen_") || id == "pantry_tall" || id == "cooker_house" || id.StartsWith("curtains_")
            || id == "scandinavian_masonry_heater" || id == "pechka" || id == "fogao_lenha" || id == "kamenka" || id == "shower_cubicle" || id.StartsWith("toilet") || id == "sink_pedestal" || id == "range_iron"
            || id.StartsWith("bathtub") || id == "ceiling_fan" || id.StartsWith("chandelier") || id.Contains("pendant") || id == "modern_ceiling_lamp_01" || id == "nalichnik";
        static bool Hanging(string id) => id.Contains("hanging") || id.StartsWith("wall_light") || id == "phone_corded" || id.StartsWith("frame_wall") || id.Contains("_wall") && !id.Contains("wall_shelf") || id == "dreamcatcher" || id == "azulejo_panel" || id == "spring_couplets" || id == "scroll_landscape";
        /// <summary>Food made as a model to look at (a cake on a stand, a lemon, a basket of loaves): not homeware.</summary>
        static bool FoodShaped(string id) => id == "carrot_cake" || id == "croissant" || id == "hamburger_buns" || id == "strawberry_chocolate_cake" || id == "lemon"
            || id == "yellow_onion" || id == "russian_food_cans_01" || id == "bread_basket" || id == "fruit_bowl" || id == "karavai" || id == "kadka_cabbage" || id == "fruteira_tropical";
        /// <summary>Too heavy for one person to carry home from a shop: sold online.</summary>
        static bool Heavy(string id) => id == "washing_machine" || id == "metal_tool_chest" || id == "barrel_01" || id == "wine_barrel_01" || id == "banya_bucket";
        static bool Weapon(string id) => id.StartsWith("paint_") || id == "gun_rack" || id.StartsWith("confetti_");

        static int Order(string cat)
        {
            switch (cat)
            {
                case "kitchen": return 0; case "lights": return 1; case "decor": return 2; case "frames": return 3; case "plants": return 4;
                case "bathroom": return 5; case "toys": return 6; case "games": return 7; case "electronics": return 8; case "fitness": return 9;
                case "seating": return 10; case "tables": return 11; case "storage": return 12; default: return 13;
            }
        }
    }
}
