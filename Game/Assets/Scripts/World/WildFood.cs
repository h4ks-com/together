using System.Collections.Generic;
using Together.Cooking;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What the food picked out in the land is to the kitchen. No shop sells it (it isn't in Food.All), and the ones that
    /// have a brother on the shelves can stand in for it (like): wild blueberries make blueberry pancakes.
    /// </summary>
    public static class WildFood
    {
        static Dictionary<string, Ingredient> _all;
        /// <summary>id, name, kind, form, measures in it, raw and cooked color, seconds on the heat, flags (Food's own: c chops, r good raw, s seasoning, t steams), the shop's thing it can stand in for, what it is worth.</summary>
        static void F(string id, string name, string kind, string form, int uses, string raw, string cooked, float seconds, string flags, string like = null, float price = 1f)
        {
            ColorUtility.TryParseHtmlString(raw, out var a); ColorUtility.TryParseHtmlString(cooked, out var b);
            _all[id] = new Ingredient { id = id, name = name, tag = name, kind = kind, form = form, raw = a, cooked = b, seconds = seconds, uses = uses, price = price, flags = flags, chops = flags.IndexOf('c') >= 0, rawOk = flags.IndexOf('r') >= 0, like = like };
        }
        public static Ingredient Get(string id)
        {
            if (_all == null)
            {
                _all = new Dictionary<string, Ingredient>();
                F("blackberries", "blackberries", "fruit", "pea", 2, "#33203F", "#3E1A3A", 15, "r");
                F("wild_blueberries", "wild blueberries", "fruit", "pea", 2, "#3A4A8A", "#3A3A7A", 15, "r", "blueberries");
                F("wild_cranberries", "wild cranberries", "fruit", "pea", 2, "#B8202E", "#8E1826", 18, "r", "cranberries");
                F("wild_strawberries", "wild strawberries", "fruit", "pea", 2, "#D82A36", "#B02030", 12, "r", "strawberry", 1.5f);
                F("cloudberries", "cloudberries", "fruit", "pea", 2, "#F0A03A", "#D8862A", 14, "r", null, 2.5f);
                F("prickly_pear", "prickly pear", "fruit", "chunk", 1, "#C8306A", "#A82458", 15, "cr");
                F("plum", "plums", "fruit", "chunk", 2, "#7A4A8A", "#8A2E4E", 18, "cr");
                F("dates", "dates", "fruit", "chunk", 3, "#7A4A22", "#6A3C1A", 20, "cr");
                F("cocoa_pod", "cocoa pod", "fruit", "chunk", 2, "#F2E6D8", "#7A4A2A", 40, "c", "cocoa", 2f);
                F("coconut", "coconut", "fruit", "chunk", 3, "#FBF8F0", "#E8D8B8", 20, "cr", "desiccated_coconut", 1.5f);
                F("baobab_fruit", "baobab fruit", "fruit", "powder", 2, "#EADFC4", "#D8C8A0", 15, "cr", null, 1.5f);
                F("hazelnuts", "hazelnuts", "nut", "chunk", 2, "#D8B88A", "#B8864A", 25, "cr");
                F("sweet_chestnuts", "sweet chestnuts", "nut", "chunk", 2, "#8A5A34", "#A8743E", 40, "c", "chestnuts");
                F("chanterelles", "chanterelles", "veg", "chunk", 2, "#F0B03A", "#D8902A", 28, "c", "mushroom", 2f);
                F("penny_bun", "penny bun mushrooms", "veg", "slice", 3, "#D8C4A0", "#A87C4A", 35, "c", "mushroom", 2.5f);
                F("morels", "morels", "veg", "chunk", 2, "#B89A6A", "#8A6A40", 35, "c", "mushroom", 3f);
                F("samphire", "samphire", "veg", "strand", 2, "#6E9A4A", "#5E8A3A", 12, "crt");
                F("kelp", "kelp", "veg", "slice", 2, "#5A5A2A", "#3E5A2E", 30, "ct");
                // (what the market under the sea has to eat)
                F("sea_grapes", "sea grapes", "veg", "pea", 2, "#7FB04A", "#6A9A3E", 10, "re", null, 2.4f);
                F("kelp_chips", "kelp chips", "snack", "leaf", 3, "#3F6A3A", "#345A30", 6, "re", null, 1.9f);
                F("watercress", "watercress", "veg", "leaf", 2, "#3E8A3A", "#357A34", 8, "crt");
                F("cockles", "cockles", "fish", "chunk", 2, "#F0C89A", "#E8A86A", 25, "t");
                F("ember_pepper", "ember pepper", "veg", "herb", 3, "#E8541A", "#B8380E", 8, "cs", "chilli", 1.5f);
                F("wild_garlic", "wild garlic", "herb", "leaf", 4, "#4A8A3E", "#3E7434", 6, "csr", "garlic");
                F("wild_thyme", "wild thyme", "herb", "herb", 5, "#6A7A4A", "#5A6A3E", 3, "cs", "thyme");
                F("wild_sage", "wild sage", "herb", "leaf", 5, "#8A9A7A", "#74845E", 4, "cs", "sage");
                F("juniper_berries", "juniper berries", "spice", "herb", 6, "#34406A", "#2A3050", 6, "s");
                F("honeycomb", "wild honeycomb", "sweet", "sauce", 4, "#F0A82A", "#E0921A", 6, "r", "honey", 3f);
                F("rock_salt", "rock salt", "spice", "herb", 30, "#F2C8C0", "#F2C8C0", 3, "s", "salt");
            }
            return id != null && _all.TryGetValue(id, out var i) ? i : null;
        }
        public static IEnumerable<string> Ids { get { Get(null); return _all.Keys; } }
    }
}
