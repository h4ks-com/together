using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// What the walls, floors and ceilings are covered with. The builder's catalogue of coverings (paints, cute
    /// patterns, florals and classics, panels and materials; floors; plain ceilings), each in several colourways; which
    /// surface of the house wears which; and keeping that the same for everyone and saved with the host's house.
    /// A surface is any piece of the house's shell: one side's wall of a room, a room's floor, its ceiling.
    /// </summary>
    public static class Coverings
    {
        public enum Kind { Wall, Floor, Ceiling }

        public class Way { public string id, name; public Color paper, ink, ink2; }

        public class Covering
        {
            public string id, name, group;
            public Kind kind;
            public string pattern;                 // a drawing from CoverPatterns, or null for plain colour
            public int builtin; public float builtinScale = 0.14f, builtinStrength = 1f, checker;      // or one of the painted shader's own patterns
            public float paint = 0.018f, paintScale = 1.2f;                                           // brushwork
            public List<Way> ways = new List<Way>();
        }

        public static readonly string[] Groups = { "Paints", "Cute", "Classics", "Panels", "Floors", "Ceilings" };
        static List<Covering> _all;
        public static List<Covering> All { get { if (_all == null) Define(); return _all; } }
        public static Covering Find(string id) => All.FirstOrDefault(c => c.id == id);

        static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        // ------------------------------------------------------------------ the catalogue

        static Covering Add(string group, Kind kind, string id, string name, string pattern, params string[] ways)
        {
            var c = new Covering { id = id, name = name, group = group, kind = kind, pattern = pattern };
            foreach (var w in ways)
            {
                // "Name:paper:ink:ink2" (inks optional)
                var p = w.Split(':');
                var paper = H(p[1]);
                c.ways.Add(new Way { id = p[0].ToLowerInvariant().Replace(' ', '_'), name = p[0].Replace("Grey", "Gray").Replace("grey", "gray"), paper = paper, ink = p.Length > 2 ? H(p[2]) : paper, ink2 = p.Length > 3 ? H(p[3]) : (p.Length > 2 ? H(p[2]) : paper) });
            }
            _all.Add(c);
            return c;
        }

        static readonly string[] Plain =
        {
            "Blush:FBD5DA", "Rose:F2A9BA", "Peach:FBDCC4", "Butter:F8ECC2", "Cream:F3E9D7", "White:F7F4F0", "Mint:D6ECD9", "Sage:B9CDB4",
            "Sky:D5E7F5", "Lilac:E4D9F2", "Lavender:BBA8E2", "Dove:CFCFD6", "Teal:6FB7B0", "Plum:5B3A5E", "Navy:2F3A5F", "Charcoal:3E3A40",
        };

        static void Define()
        {
            _all = new List<Covering>();
            const string P = "Paints", C = "Cute", K = "Classics", M = "Panels", F = "Floors", T = "Ceilings";

            // ---- plain paints
            Add(P, Kind.Wall, "paint", "Matt paint", null, Plain);
            Add(P, Kind.Wall, "paint_brushed", "Brushed paint", null, Plain).paint = 0.06f;
            Add(P, Kind.Wall, "two_tone", "Two colors and a rail", "two_tone",
                "Blush over rose:FBD5DA:F2A9BA:FFF8F4", "Cream over sage:F3E9D7:B9CDB4:FFFBF2", "White over sky:F7F4F0:A9CDE8:FFFFFF", "Butter over peach:F8ECC2:F5C2A0:FFF8EC",
                "Lilac over plum:E4D9F2:6A4670:F6EEFA", "Mint over teal:D6ECD9:6FB7B0:F5FFF8", "Cream over navy:F3E9D7:2F3A5F:FFF8EA", "Dove over charcoal:CFCFD6:3E3A40:ECECF0");
            Add(P, Kind.Wall, "ombre", "Ombré", "ombre",
                "Blush to rose:FDE6E8:F29DB2", "Sky to lilac:DCEBF7:C3A9E6", "Butter to peach:FAF0CC:F5B994", "Mint to teal:E2F3E4:78BDB4", "Cream to gold:F6EDDC:E3B768", "Lilac to plum:EBE1F5:7A5383", "Dusk:F7C9B8:54497F");
            Add(P, Kind.Wall, "wash", "Cloud wash", "wash",
                "Blush:FBD9DE:F7BFCB", "Sky:DCEAF6:BCD8EF", "Mint:DDEFDF:C0E0C7", "Lilac:E8DFF4:D3C2EC", "Butter:F9EFCB:F3DFA2", "Peach:FBE0CB:F6C6A6", "Storm:B9BDCB:9A9FB3");

            // ---- cute
            Add(C, Kind.Wall, "dots", "Polka dots", "dots", "Pink on cream:F7EEE2:F2A0B6", "White on blush:FAD3D9:FFFFFF", "White on mint:CFE9D4:FFFFFF", "Navy on white:F7F4F0:2F3A5F", "Gold on plum:5B3A5E:E8C56B", "White on sky:CFE3F4:FFFFFF", "Lilac on white:F7F4F0:BBA8E2");
            Add(C, Kind.Wall, "hearts", "Hearts", "hearts", "Red on cream:F7EEE2:E5536C", "Pink on white:F9F5F2:F5A3B8", "White on rose:F2A9BA:FFF6F7", "Rose on blush:FBD9DE:EC7F9B", "Lilac on white:F7F4F0:BBA8E2", "Pink on plum:5B3A5E:F5A3B8");
            Add(C, Kind.Wall, "stars", "Stars", "stars", "Gold on navy:2F3A5F:F1CE6E:F6E6B4", "White on sky:CFE3F4:FFFFFF:FFFFFF", "Gold on cream:F6EEDD:E7BE5A:F0D58E", "Pink on lilac:E4D9F2:F29DB8:FFFFFF", "White on blush:FAD3D9:FFFFFF:FFF2F5", "Silver on charcoal:3E3A40:D9D9E3:A9A9BA");
            Add(C, Kind.Wall, "moons", "Moons and stars", "moons", "Night sky:2F3A5F:F6E7AE:F1CE6E", "Dusk:5B3A5E:F8DDE4:F1CE6E", "Dreamy:E4D9F2:FFFFFF:F1CE6E", "Morning:CFE3F4:FFFFFF:F5C96B", "Blush:FAD3D9:FFFFFF:F2C46A");
            Add(C, Kind.Wall, "bows", "Bows", "bows", "Pink on cream:F7EEE2:F29DB8:E26F92", "Red on white:F9F5F2:E5536C:C23A53", "White on blush:FAD3D9:FFFFFF:F6BBC8", "Lilac on white:F7F4F0:BBA8E2:9C84D1", "Black on pink:F7BFCB:3A3238:1E1A1D", "Blue on white:F7F4F0:9DC3E6:77A6D2");
            Add(C, Kind.Wall, "strawberries", "Strawberries", "strawberries", "On cream:F7EEE2:E5536C:6FAE6A", "On blush:FAD3D9:E44E69:5EA35F", "On mint:D6ECD9:E5536C:4F9455", "On white:F9F5F2:EC6C82:79B873", "On sky:D5E7F5:E5536C:5EA35F");
            Add(C, Kind.Wall, "cherries", "Cherries", "cherries", "On cream:F7EEE2:D9374F:5E9C5B", "On blush:FAD3D9:D9374F:5E9C5B", "On white:F9F5F2:E0475E:6FAE6A", "On mint:D6ECD9:D9374F:4F9455", "On black:2E2A2E:E5536C:7FBF79");
            Add(C, Kind.Wall, "paws", "Paw prints", "paws", "Pink on cream:F7EEE2:F2A0B6", "Brown on butter:F8ECC2:A77B5A", "White on lilac:D9CCF0:FFFFFF", "Grey on white:F7F4F0:B9B9C4", "White on blush:FAD3D9:FFFFFF", "Black on white:F7F4F0:3E3A40");
            Add(C, Kind.Wall, "clouds", "Clouds", "clouds", "Blue sky:BFDCF2:FFFFFF", "Pink sky:F8C9D4:FFFFFF", "Lilac sky:D9CCF0:FFFFFF", "Sunset:F8D2B8:FFF4EA", "Night:39456E:D7DDF0", "Mint sky:CBE8D6:FFFFFF");
            Add(C, Kind.Wall, "rainbows", "Rainbows", "rainbows", "Pastel on cream:F7EEE2:F2A0B6:F3CE7A", "On sky:D5E7F5:F29DB8:FFFFFF", "On white:F9F5F2:B9A4E0:8FCBE0", "On blush:FAD3D9:FFFFFF:F3CE7A", "On mint:D6ECD9:F2A0B6:F5D98A");
            Add(C, Kind.Wall, "daisies", "Daisies", "daisies", "On sky:BFDCF2:FFFFFF:F3C84E", "On blush:FAD3D9:FFFFFF:F3C84E", "On mint:CFE9D4:FFFFFF:F3C84E", "On lilac:D9CCF0:FFFFFF:F3C84E", "On butter:F8ECC2:FFFFFF:EFAE3E", "On sage:A9C2A4:FFFFFF:F3C84E", "On navy:2F3A5F:FFFFFF:F3C84E");
            Add(C, Kind.Wall, "gingham", "Gingham", "gingham", "Pink:FBF3F1:F0889F", "Red:FBF3F1:D9475C", "Blue:F4F7FB:7FA9DA", "Mint:F3FAF4:7FC29A", "Lilac:F7F3FB:A98FD9", "Yellow:FCF9EC:EBC554", "Black:F7F4F0:4A454B");
            Add(C, Kind.Wall, "candy", "Candy stripes", "candy", "Pink:FBF3F1:F5B4C3:E97F9A", "Mint:F3FAF4:B5E0C4:7FC29A", "Blue:F4F7FB:B9D5F0:7FA9DA", "Lilac:F7F3FB:D2C2EF:A98FD9", "Peppermint:FBF3F1:E5536C:6FAE6A", "Butter:FCF9EC:F5E3A0:E9C35E", "Circus:F7EEE2:E5536C:2F3A5F");
            Add(C, Kind.Wall, "scallops", "Scallops", "scallops", "Mermaid:BFE3DD:6FB7B0", "Blush:FBD9DE:F29DB2", "Lilac:E4D9F2:B39CDD", "Sky:D5E7F5:8DB9E0", "Cream and gold:F6EEDD:D9B25A", "White on navy:2F3A5F:C9D2EC");
            Add(C, Kind.Wall, "sprinkles", "Sprinkles", "sprinkles", "On white:F9F5F2:F2A0B6:8FCBE0", "On blush:FAD3D9:FFFFFF:E5718F", "On mint:D6ECD9:F2A0B6:F3CE7A", "On lilac:E4D9F2:FFFFFF:F29DB8", "On chocolate:6B4A3C:F5B4C3:F6E7AE", "On butter:F8ECC2:F2A0B6:8FCBE0");
            Add(C, Kind.Wall, "bunnies", "Bunnies", "bunnies", "White on blush:FAD3D9:FFFFFF:F5A3B8", "White on sky:CFE3F4:FFFFFF:F5A3B8", "White on mint:CFE9D4:FFFFFF:F5A3B8", "White on lilac:D9CCF0:FFFFFF:F5A3B8", "Cream on sage:A9C2A4:FBF3E4:F2A9BA", "Pink on cream:F7EEE2:F5B4C3:E97F9A");
            Add(C, Kind.Wall, "kitties", "Kitties", "kitties", "White on blush:FAD3D9:FFFFFF:F5A3B8", "Black on pink:F7BFCB:3A3238:F5A3B8", "White on lilac:D9CCF0:FFFFFF:F5A3B8", "Ginger on cream:F7EEE2:E8A565:F5A3B8", "Grey on white:F7F4F0:A9A9B6:F5A3B8", "White on sky:CFE3F4:FFFFFF:F5A3B8");

            // ---- florals and classics
            Add(K, Kind.Wall, "damask", "Damask", "damask", "Rose:F6D5DB:EFBFC9", "Gold on cream:F3E9D7:E3CB9A", "Sage:C9D8C4:B4C8AE", "Duck egg:CFE4E2:B5D3D0", "Lilac:E4D9F2:D2C2EC", "Plum:5B3A5E:71497A", "Navy and gold:2F3A5F:C9A85A", "Black:38333A:4A444D");
            Add(K, Kind.Wall, "trellis", "Trellis", "trellis", "Green on cream:F6EEDD:8FB58A:5E9C5B", "White on blush:FAD3D9:FFFFFF:F5A3B8", "White on sky:CFE3F4:FFFFFF:FFFFFF", "Gold on white:F9F5F2:DDBB66:C9A14A", "White on sage:B9CDB4:FFFFFF:FFFFFF", "Pink on white:F9F5F2:F2A0B6:E5718F");
            Add(K, Kind.Wall, "quatrefoil", "Quatrefoil", "quatrefoil", "White on blush:F7BFCB:FFFFFF", "White on mint:BFE3CC:FFFFFF", "White on sky:BCD8EF:FFFFFF", "Gold on cream:F6EEDD:D9B25A", "White on lilac:CDBDEB:FFFFFF", "White on teal:6FB7B0:FFFFFF", "Gold on navy:2F3A5F:D9B25A");
            Add(K, Kind.Wall, "ditsy", "Ditsy flowers", "ditsy", "Pink on cream:F7EEE2:F2A0B6:7FB07A", "Blue on white:F9F5F2:8FB6E3:7FB07A", "White on sage:B9CDB4:FFFFFF:F3C84E", "Lilac on butter:F8ECC2:B39CDD:7FB07A", "Red on white:F9F5F2:E5536C:5E9C5B", "White on blush:FAD3D9:FFFFFF:F3C84E", "White on navy:2F3A5F:FFFFFF:F2A0B6");
            Add(K, Kind.Wall, "rosebuds", "Rose sprigs", "rosebuds", "Pink on cream:F7EEE2:EE8FA8:7FB07A", "Red on white:F9F5F2:DC4660:5E9C5B", "Pink on mint:D6ECD9:F29DB8:5E9C5B", "Peach on butter:F8ECC2:F2A27E:7FB07A", "Pink on sky:D5E7F5:EE8FA8:6FA86C", "White on rose:F2A9BA:FFF4F6:6FA86C", "Pink on black:2E2A2E:F29DB8:7FBF79");
            Add(K, Kind.Wall, "vines", "Leafy vine", "vines", "Green on cream:F6EEDD:8FBF87:6FA86C", "Sage on white:F9F5F2:A9C2A4:8FAE8A", "Green on blush:FAD3D9:7FB07A:5E9C5B", "Gold on navy:2F3A5F:D9B25A:C9A14A", "White on sage:B9CDB4:FFFFFF:F3F8F1", "Teal on mint:D6ECD9:6FB7B0:4F9A93");
            Add(K, Kind.Wall, "pinstripe", "Pinstripe", "pinstripe", "Pink on white:F9F5F2:F2A0B6", "Blue on white:F9F5F2:8FB6E3", "Gold on cream:F6EEDD:D9B25A", "White on navy:2F3A5F:D9DFF0", "White on blush:FAD3D9:FFFFFF", "Green on cream:F6EEDD:8FB58A", "Grey on white:F7F4F0:B9B9C4", "White on charcoal:3E3A40:CFCFD6");
            Add(K, Kind.Wall, "regency", "Regency stripe", "regency", "Rose:F9E4E7:F2C1CB:E79CB0", "Duck egg:E3F0EE:BFDCD8:D9B25A", "Butter:FBF4DC:F3E2A8:D9B25A", "Lilac:EFE8F8:D6C7EE:B39CDD", "Sage:E3EBDF:C2D2BC:FFFFFF", "Burgundy:7A2E45:8E3A52:D9B25A", "Navy:2F3A5F:3B4874:D9B25A");
            Add(K, Kind.Wall, "harlequin", "Harlequin", "harlequin", "Pink and cream:F7EEE2:F5B4C3:D9B25A", "Black and white:F7F4F0:3E3A40:D9B25A", "Lilac and white:F7F4F0:CDBDEB:FFFFFF", "Mint and cream:F7EEE2:B5E0C4:D9B25A", "Sky and white:F7F4F0:B9D5F0:FFFFFF", "Jester:F7EEE2:E5536C:2F3A5F");
            Add(K, Kind.Wall, "fans", "Deco fans", "fans", "Gold on black:2E2A2E:D9B25A:9A7C3A", "Gold on navy:2F3A5F:D9B25A:9A7C3A", "Rose gold on blush:FAD3D9:E39AA8:F0BFC8", "Gold on teal:3F8F8A:E3C678:B79C52", "Silver on plum:5B3A5E:D9D9E3:A692AE", "Gold on cream:F6EEDD:D9B25A:E8D29C");
            Add(K, Kind.Wall, "tartan", "Tartan", "tartan", "Pink:FBF0F2:F0889F:FFFFFF", "Red:C8354B:8E2235:F3CE7A", "Green:4F8A5B:2F5F3C:F3CE7A", "Blue:5E86C4:2F3A5F:FFFFFF", "Lilac:E9E0F6:A98FD9:FFFFFF", "Grey:D9D9DF:8D8D9B:E5536C", "Butter:FBF4DC:E9C35E:E5718F");
            Add(K, Kind.Wall, "fleur", "Fleur-de-lis", "fleur", "Gold on cream:F6EEDD:D9B25A", "Gold on navy:2F3A5F:D9B25A", "Gold on burgundy:7A2E45:D9B25A", "White on blush:F7BFCB:FFFFFF", "Silver on lilac:CDBDEB:F4F2FA", "Gold on sage:A9C2A4:E8D29C", "Gold on black:2E2A2E:D9B25A");

            // ---- panels and materials
            Add(M, Kind.Wall, "wainscot", "Panelled below", "wainscot", "White under blush:FBD5DA:FBF8F4", "White under sage:B9CDB4:FBF8F4", "White under sky:D5E7F5:FBF8F4", "White under lilac:E4D9F2:FBF8F4", "White under butter:F8ECC2:FBF8F4", "Cream under rose:F2A9BA:F6EEDD", "Navy under cream:F3E9D7:2F3A5F", "Sage under cream:F3E9D7:9FB89A", "Plum under lilac:E4D9F2:6A4670", "Wood under cream:F3E9D7:A8764E");
            Add(M, Kind.Wall, "beadboard", "Beadboard below", "beadboard", "White under blush:FBD5DA:FBF8F4", "White under mint:D6ECD9:FBF8F4", "White under sky:D5E7F5:FBF8F4", "White under butter:F8ECC2:FBF8F4", "Mint under cream:F3E9D7:BFE3CC", "Pink under white:F7F4F0:F5B4C3", "Blue under white:F7F4F0:A9CDE8", "Sage under cream:F3E9D7:9FB89A");
            Add(M, Kind.Wall, "wood_panel", "Wood panelling", "wood_panel", "Honey:D9AA74", "Oak:C29A6B", "Walnut:7B5540", "Cherry:A4614A", "White-washed:EDE6DA", "Pink-washed:F2CBD0", "Sage-painted:A9C2A4", "Blue-painted:A9C3DC", "Ebony:3A3032");
            Add(M, Kind.Wall, "shiplap", "Shiplap", "shiplap", "White:F7F4F0", "Cream:F3E9D7", "Blush:FBD5DA", "Mint:D6ECD9", "Sky:D5E7F5", "Lilac:E4D9F2", "Sage:B9CDB4", "Navy:2F3A5F", "Charcoal:3E3A40");
            Add(M, Kind.Wall, "brick", "Bare brick", "brick", "Red:B5624B:E2D6C8", "Old London:C08A5A:DDD2C2", "Pale:D9B9A0:EFE6DA", "Dark:6E4A40:B9ADA2", "Blue-grey:7F8794:CFCFD2");
            Add(M, Kind.Wall, "brick_painted", "Painted brick", "brick", "White:F4F0EA:E2DDD5", "Cream:F1E6D2:DFD3BD", "Blush:F8CCD3:E7B7BF", "Mint:CFE7D3:BAD6BF", "Sky:CDE1F1:B7CEE2", "Lilac:DDD1EE:C8BADD", "Black:3A3538:2A2629", "Sage:B4C9AF:9FB69A");
            Add(M, Kind.Wall, "subway", "Subway tiles", "subway", "White:F8F6F2:CFCBC5", "White, dark grout:F8F6F2:6E6A70", "Blush:F8CCD3:FFFFFF", "Mint:C6E5CF:FFFFFF", "Sky:C4DDF1:FFFFFF", "Lilac:D9CCF0:FFFFFF", "Sage:A9C2A4:F1EEE6", "Navy:2F3A5F:D9DFF0", "Black:2E2A2E:8D8990", "Butter:F8ECC2:FFFFFF");
            Add(M, Kind.Wall, "square_tile", "Square tiles", "square_tile", "White:F8F6F2:CFCBC5", "Blush:F8CCD3:FFFFFF", "Mint:C6E5CF:FFFFFF", "Sky:C4DDF1:FFFFFF", "Lilac:D9CCF0:FFFFFF", "Butter:F8ECC2:FFFFFF", "Teal:6FB7B0:E6F4F2", "Rose:F2A9BA:FFFFFF", "Black:2E2A2E:8D8990");
            Add(M, Kind.Wall, "mosaic", "Little mosaic tiles", "mosaic", "Sea:9FD3CE:F1F6F4:5FA7A0", "Blush:F8CCD3:FFFFFF:EE8FA8", "Sky:C4DDF1:FFFFFF:7FA9DA", "Lilac:D9CCF0:FFFFFF:A98FD9", "Pearl:F4F0EA:DDD8D0:E3CB9A", "Mint:C6E5CF:FFFFFF:7FC29A", "Midnight:2F3A5F:1F2740:D9B25A");
            Add(M, Kind.Wall, "stone", "Stone blocks", "stone", "Sandstone:DCC7A6:B9A587", "Limestone:E4DED2:BDB7AB", "Grey:B4B4B8:8E8E94", "Rose stone:E3C2BD:BF9F9A", "Castle:8C8A8E:66646A", "Mossy:AEB8A2:86907C");
            Add(M, Kind.Wall, "plaster", "Plaster", "plaster", "Cream:F1E6D2", "Blush:F5CDD2", "Terracotta:D99A7C", "Ochre:E3C078", "Sage:B4C9AF", "Sky:C9DDEE", "Lilac:DACFEB", "White:F4F0EA", "Concrete:B9B9BD", "Dark concrete:6F6E74");
            Add(M, Kind.Wall, "quilted", "Quilted velvet", "quilted", "Blush:F5B4C3:FBE0E6", "Rose:E5718F:F8C4D0", "Lilac:BBA8E2:E9E0F6", "Plum:5B3A5E:D9B25A", "Navy:2F3A5F:D9B25A", "Cream:F1E6D2:D9B25A", "Mint:A9D9BC:F1FAF4", "Black:2E2A2E:D9B25A", "Red:C8354B:F3CE7A");
            Add(M, Kind.Wall, "tile_half", "Tiled below", "tile_half", "White under blush:FBD5DA:F8F6F2:E1DDD6", "White under mint:D6ECD9:F8F6F2:E1DDD6", "White under sky:D5E7F5:F8F6F2:E1DDD6", "Pink under white:F7F4F0:F5B4C3:FFFFFF", "Mint under white:F7F4F0:B5E0C4:FFFFFF", "Blue under white:F7F4F0:A9CDE8:FFFFFF", "Black under white:F7F4F0:2E2A2E:8D8990", "Lilac under white:F7F4F0:CDBDEB:FFFFFF");

            // ---- floors
            var boards = Add(F, Kind.Floor, "boards", "Floorboards", null, "Honey:D9AA74", "Oak:C8A078", "Redwood:A47460", "Walnut:7B5540", "White-washed:E9E0D2", "Grey-washed:B9B2AA", "Pink-washed:EFC9CC", "Ebony:3F3336");
            boards.builtin = 1; boards.builtinScale = 0.14f; boards.paint = 0.05f; boards.paintScale = 1.5f;
            var wide = Add(F, Kind.Floor, "boards_wide", "Wide boards", null, "Honey:D9AA74", "Oak:C8A078", "Walnut:7B5540", "White-washed:E9E0D2", "Grey-washed:B9B2AA", "Ebony:3F3336", "Painted white:F4F0EA", "Painted sage:A9C2A4");
            wide.builtin = 1; wide.builtinScale = 0.24f; wide.paint = 0.05f; wide.paintScale = 1.5f;
            Add(F, Kind.Floor, "herringbone", "Herringbone", "herringbone", "Honey:D9AA74", "Oak:C8A078", "Walnut:7B5540", "White-washed:E9E0D2", "Grey:B9B2AA", "Pink-washed:EFC9CC", "Ebony:3F3336");
            Add(F, Kind.Floor, "chevron", "Chevron", "chevron", "Honey:D9AA74", "Oak:C8A078", "Walnut:7B5540", "White-washed:E9E0D2", "Grey:B9B2AA", "Ebony:3F3336");
            Add(F, Kind.Floor, "basket", "Basket-weave parquet", "basket", "Honey:D9AA74", "Oak:C8A078", "Redwood:A47460", "Walnut:7B5540", "White-washed:E9E0D2");
            Add(F, Kind.Floor, "checker", "Checkered tiles", "checker", "Black and white:F4F1EC:2E2A2E", "Pink and white:F8F4F2:F5B4C3", "Mint and white:F4F8F4:B5E0C4", "Lilac and cream:F6EEDD:CDBDEB", "Red and white:F8F4F2:D9475C", "Blue and white:F4F7FB:A9CDE8", "Butter and white:F9F6EC:F3E2A0", "Sage and cream:F6EEDD:A9C2A4");
            var tiles = Add(F, Kind.Floor, "floor_tiles", "Floor tiles", null, "Cream:F1D5B2", "Terracotta:CC7F5E", "Seafoam:BFD8D2", "White:F1EEE8", "Blush:F2C6CC", "Slate:7F838C", "Sand:E0CBA6", "Sky:BCD3E6");
            tiles.builtin = 2; tiles.builtinScale = 0.3f; tiles.paint = 0.03f; tiles.paintScale = 2f;
            Add(F, Kind.Floor, "hex", "Honeycomb tiles", "hex", "White and grey:F4F1EC:CFCBC5:D9D5CE", "White and pink:F8F4F2:E1DDD6:F5B4C3", "White and mint:F4F8F4:DDE3DD:B5E0C4", "White and black:F4F1EC:CFCBC5:3E3A40", "Blush:F8CCD3:FFFFFF:F2A9BA", "Sage:B4C9AF:E9EEE4:9FB89A", "Navy and gold:2F3A5F:1F2740:D9B25A", "Terracotta:CC7F5E:E9D9C8:B56A4B");
            Add(F, Kind.Floor, "penny", "Penny rounds", "penny", "White:F8F6F2:BDB9B3", "Blush:F8CCD3:E79CB0", "Mint:C6E5CF:8FC2A0", "Sky:C4DDF1:8DB5D8", "Black:3A3538:8D8990", "Lilac:D9CCF0:A98FD9", "Butter:F8ECC2:DDBB66");
            Add(F, Kind.Floor, "marble", "Marble", "marble", "White:F4F1EC:B9B5BD", "Pink:F6D9DC:D49AA6", "Green:5E8C78:DDEBE2", "Black:2E2A2E:D9D5CE", "Cream and gold:F3E9D7:D2AE66", "Lilac:E4D9F2:A892CC", "Blue:C9DDEE:7F9FC2");
            Add(F, Kind.Floor, "terrazzo", "Terrazzo", "terrazzo", "Confetti:F4EFE8:F2A0B6:8FCBE0", "Peach:F8E3D2:E98F6E:7FB5A8", "Mint:E2F1E6:6FB7B0:F3CE7A", "Grey:D9D7D4:6E6A70:E8B4A0", "Night:3A3840:F2A0B6:F3CE7A", "Lilac:ECE4F6:A98FD9:F5B4C3", "Cream:F6EEDD:C98F5A:7F8FA8");
            Add(F, Kind.Floor, "flags", "Stone flags", "flags", "Sandstone:DCC7A6:B39F82", "Limestone:E4DED2:B7B1A5", "Slate:6F747C:4E5258", "Grey:B4B4B8:8E8E94", "Rose stone:E3C2BD:BF9F9A");
            var carpet = Add(F, Kind.Floor, "carpet", "Carpet", null, "Plum:6E5C80", "Blush:F2C1CB", "Rose:E58FA6", "Cream:EDE2CF", "Mint:BFE0CA", "Sky:BCD8EF", "Lilac:CDBDEB", "Sage:A9C2A4", "Navy:36426B", "Grey:B4B4BC", "Red:B8374C", "Butter:F3E2A8", "Charcoal:45414A", "White:F1EEE8");
            carpet.builtin = 3; carpet.builtinScale = 0.14f; carpet.paint = 0.06f; carpet.paintScale = 3f;
            var concrete = Add(F, Kind.Floor, "concrete", "Polished concrete", "plaster", "Pale:C9C8CA", "Grey:A9A8AC", "Dark:6F6E74", "Warm:C9BFB2", "Blush:E3C6C6");
            concrete.paint = 0.03f;

            // ---- ceilings: plain colours
            Add(T, Kind.Ceiling, "ceiling", "Ceiling paint", null,
                "White:F9F4ED", "Cream:F6EEDD", "Blush:FBE3E5", "Peach:FBE6D5", "Butter:FAF2D6", "Mint:E2F2E5", "Sky:E1EEF8", "Lilac:ECE4F6", "Dove:DCDCE2", "Rose:F2B9C6", "Sage:C6D6C2", "Night blue:3A4670", "Plum:4B3A56", "Charcoal:3E3A40");
        }

        // ------------------------------------------------------------------ the house's surfaces

        public class Surface
        {
            public string name;
            public Kind kind;
            public List<Renderer> renderers = new List<Renderer>();
            public List<Material[]> built = new List<Material[]>();      // each renderer's materials as the house was built
            public Bounds Bounds
            {
                get
                {
                    Bounds b = default; bool any = false;
                    foreach (var r in renderers)
                    {
                        if (r == null) continue;
                        if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                    }
                    return b;
                }
            }
        }

        static readonly Dictionary<string, Surface> Surfaces = new Dictionary<string, Surface>();
        static readonly Dictionary<Renderer, Surface> ByRenderer = new Dictionary<Renderer, Surface>();
        static bool _found;

        static bool SlotKind(Material m, out Kind k)
        {
            k = Kind.Wall;
            if (m == null) return false;
            string n = m.name;
            if (n.StartsWith("wall_")) { k = Kind.Wall; return true; }
            if (n.StartsWith("floor_")) { k = Kind.Floor; return true; }
            if (n.StartsWith("ceiling")) { k = Kind.Ceiling; return true; }
            return false;
        }

        /// <summary>Finds every wall, floor and ceiling of the house (anything of the shell drawn with a wall, floor or
        /// ceiling material; never furniture). Call again after the house has been rebuilt.</summary>
        public static void FindSurfaces(bool again = false)
        {
            if (_found && !again) return;
            _found = true;
            Surfaces.Clear(); ByRenderer.Clear();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.gameObject.activeInHierarchy) Register(r);      // (the built house's shell, put away while your own is shown, isn't a surface)
        }

        /// <summary>A newly made piece of shell (the house editor's walls and floors) joins the surfaces.</summary>
        public static void Register(Renderer r)
        {
            if (r == null || ByRenderer.ContainsKey(r) || r.GetComponentInParent<Placed>() != null) return;
            var mats = r.sharedMaterials;
            Kind kind = Kind.Wall; bool any = false;
            foreach (var m in mats) if (SlotKind(m, out var k)) { kind = k; any = true; break; }
            if (!any) return;
            if (!Surfaces.TryGetValue(r.name, out var s)) Surfaces[r.name] = s = new Surface { name = r.name, kind = kind };
            s.renderers.Add(r); s.built.Add(mats);
            ByRenderer[r] = s;
            if (_worn.TryGetValue(r.name, out var id)) Dress(s, id);
        }

        /// <summary>What was part of a house that is taken down again is no surface any more.</summary>
        public static void Forget(IEnumerable<Renderer> gone)
        {
            foreach (var r in gone) if (r != null && ByRenderer.TryGetValue(r, out var s)) { ByRenderer.Remove(r); int i = s.renderers.IndexOf(r); if (i >= 0) { s.renderers.RemoveAt(i); s.built.RemoveAt(i); } if (s.renderers.Count == 0) Surfaces.Remove(s.name); }
        }
        public static Surface SurfaceOf(Collider c)
        {
            FindSurfaces();
            if (c == null) return null;
            var r = c.GetComponent<Renderer>();
            return r != null && ByRenderer.TryGetValue(r, out var s) ? s : null;
        }

        /// <summary>The ceiling over a point on a floor.</summary>
        public static Surface CeilingAbove(Vector3 p)
        {
            FindSurfaces();
            Surface best = null; float low = float.MaxValue;
            foreach (var s in Surfaces.Values)
            {
                if (s.kind != Kind.Ceiling) continue;
                var b = s.Bounds;
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z || b.min.y < p.y + 1f) continue;
                if (b.min.y < low) { low = b.min.y; best = s; }
            }
            return best;
        }

        public static Surface SurfaceNamed(string name) { FindSurfaces(); return name != null && Surfaces.TryGetValue(name, out var s) ? s : null; }

        /// <summary>The walls of the same room as this wall (its name up to "_wall_"), or just itself.</summary>
        public static List<Surface> RoomOf(Surface s)
        {
            FindSurfaces();
            int at = s.name.IndexOf("_wall_", StringComparison.Ordinal);
            if (s.kind != Kind.Wall || at < 0) return new List<Surface> { s };
            string room = s.name.Substring(0, at + 6);
            return Surfaces.Values.Where(x => x.kind == Kind.Wall && x.name.StartsWith(room)).ToList();
        }

        // ------------------------------------------------------------------ materials

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static Shader _painted;

        public static bool Split(string id, out Covering c, out Way w)
        {
            c = null; w = null;
            if (string.IsNullOrEmpty(id)) return false;
            int at = id.IndexOf('@');
            c = Find(at < 0 ? id : id.Substring(0, at));
            if (c == null) return false;
            string way = at < 0 ? "" : id.Substring(at + 1);
            w = c.ways.FirstOrDefault(x => x.id == way) ?? c.ways[0];
            return true;
        }

        /// <summary>Is it measured from the floor up (a rail, paneling below)?</summary>
        public static bool FromFloor(string id) { if (!Split(id, out var c, out _)) return false; var p = CoverPatterns.Get(c.pattern); return p != null && p.h > 1.9f; }
        /// <summary>The material for a covering in a colourway ("hearts@red_on_cream"), for a wall standing on a floor
        /// at this height.</summary>
        public static Material MaterialFor(string id, float floorY, bool turned = false)
        {
            if (!Split(id, out var c, out var w)) return null;
            string key = c.id + "@" + w.id + "@" + Mathf.RoundToInt(floorY * 100) + (turned ? "@t" : "");
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            if (_painted == null) _painted = Shader.Find("Together/Painted");
            // (named after what it covers, so it is still found as a wall, floor or ceiling)
            m = new Material(_painted) { name = (c.kind == Kind.Wall ? "wall_" : c.kind == Kind.Floor ? "floor_" : "ceiling_") + c.id + "_" + w.id };
            m.SetColor("_BaseColor", w.paper);
            m.SetFloat("_Paint", c.paint);
            m.SetFloat("_PaintScale", c.paintScale);
            m.SetFloat("_Pattern", c.builtin);
            m.SetFloat("_PatternScale", c.builtinScale);
            m.SetFloat("_PatternStrength", c.builtinStrength);
            m.SetFloat("_Checker", c.checker);
            var p = CoverPatterns.Get(c.pattern);
            if (p != null)
            {
                m.SetFloat("_Cover", 1f);
                m.SetTexture("_CoverMap", p.Texture);
                m.SetVector("_CoverSize", new Vector4(p.w, p.h, floorY, 0));
                m.SetColor("_Ink", w.ink);
                m.SetColor("_Ink2", w.ink2);
            }
            Matters.Cover(m, c.id);      // (what it is made of: grain, glaze, plaster, paper)
            m.enableInstancing = false; if (turned) m.SetFloat("_Turned", 1f);
            Mats[key] = m;
            return m;
        }

        /// <summary>Draws the pattern of a covering ahead of time, on whichever thread asks (Material shows it at once then).</summary>
        public static void Ahead(string id) { if (Split(id, out var c, out _)) CoverPatterns.Get(c.pattern)?.Drawn(); }

        /// <summary>A little picture of a covering in a colourway, for the builder's lists.</summary>
        public static Texture2D Thumb(Covering c, Way w, int size = 96)
        {
            string key = c.id + "@" + w.id + "#" + size;
            if (Thumbs.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "thumb " + key, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            var p = CoverPatterns.Get(c.pattern);
            // how much wall the picture shows: enough for a couple of repeats, or the whole height for rails and panels
            float span = p == null ? 1f : p.h > 2.5f ? 2.4f : Mathf.Clamp(Mathf.Max(p.w, p.h) * 1.6f, 0.3f, 1.2f);
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float x = (i + 0.5f) / size * span, y = (j + 0.5f) / size * span;
                    Color col = w.paper; float shade = 0.5f;
                    if (p != null)
                    {
                        var m = p.draw(Mathf.Repeat(x, p.w), Mathf.Repeat(y, p.h), span / size * 1.2f);
                        col = Color.Lerp(Color.Lerp(col, w.ink, Mathf.Clamp01(m.a)), w.ink2, Mathf.Clamp01(m.b));
                        shade = m.s;
                    }
                    else if (c.builtin == 1) { float v = Mathf.Repeat(y, c.builtinScale) / c.builtinScale; shade = v < 0.06f ? 0.4f : 0.5f + (Mathf.PerlinNoise(x * 3, Mathf.Floor(y / c.builtinScale) * 7.3f) - 0.5f) * 0.12f; }
                    else if (c.builtin == 2) { float u = Mathf.Repeat(x, c.builtinScale) / c.builtinScale, v = Mathf.Repeat(y, c.builtinScale) / c.builtinScale; shade = u < 0.05f || v < 0.05f ? 0.4f : 0.5f; }
                    else if (c.builtin == 3) shade = 0.5f + (Mathf.PerlinNoise(x * 60, y * 60) - 0.5f) * 0.08f;
                    col *= shade * 2f; col.a = 1f;
                    px[j * size + i] = col;
                }
            t.SetPixels32(px); t.Apply();
            Thumbs[key] = t;
            return t;
        }
        static readonly Dictionary<string, Texture2D> Thumbs = new Dictionary<string, Texture2D>();

        // ------------------------------------------------------------------ what wears what

        static readonly Dictionary<string, string> _worn = new Dictionary<string, string>();      // surface name -> covering id ("" = as built)
        public static IReadOnlyDictionary<string, string> Worn => _worn;
        public static string WornBy(string surface) => _worn.TryGetValue(surface, out var id) ? id : "";

        static void Dress(Surface s, string id)
        {
            for (int i = 0; i < s.renderers.Count; i++)
            {
                var r = s.renderers[i];
                if (r == null) continue;
                var built = s.built[i];
                if (string.IsNullOrEmpty(id) || !Split(id, out var c, out _) || c.kind != s.kind) { r.sharedMaterials = built; continue; }
                // a wall stands on its room's floor: the lowest point of the piece (the builder's walls start at the floor)
                float floorY = s.kind == Kind.Wall ? FloorUnder(r) : 0f;
                var mat = MaterialFor(id, floorY, Turned(r.transform));
                var mats = (Material[])built.Clone();
                for (int k = 0; k < mats.Length; k++) if (SlotKind(built[k], out var kind) && kind == s.kind) mats[k] = mat;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Does it stand at an angle to the map (a house of a town, turned to its lane)?</summary>
        static bool Turned(Transform t) { var f = t.forward; return Mathf.Min(Mathf.Abs(f.x), Mathf.Abs(f.z)) > 0.002f && Mathf.Abs(t.up.y) > 0.999f; }
        static float FloorUnder(Renderer r)
        {
            var b = r.bounds;
            var room = HousePlan.At(new Vector3(b.center.x, b.center.y, b.center.z)) ?? HousePlan.At(b.center + Vector3.up * 0.5f);
            if (room != null && Mathf.Abs(room.Floor - b.min.y) < 1.2f) return room.Floor;
            return b.min.y;
        }

        /// <summary>The host paints surfaces by name (an owner's, checked).</summary>
        public static bool PaintNamed(IEnumerable<string> names, string id) { FindSurfaces(); return Paint(names.Where(Surfaces.ContainsKey).Select(n => Surfaces[n]).ToList(), id); }
        public static Vector3? Centre(string name) { FindSurfaces(); return name != null && Surfaces.TryGetValue(name, out var s) ? s.Bounds.center : (Vector3?)null; }

        /// <summary>Puts a covering on a surface here (no telling anyone): "" puts it back as the house was built.</summary>
        public static void Set(string surface, string id)
        {
            FindSurfaces();
            if (string.IsNullOrEmpty(id)) _worn.Remove(surface); else _worn[surface] = id;
            if (Surfaces.TryGetValue(surface, out var s)) Dress(s, id);
        }

        // undo, for the host's own painting (each step is one click: a wall, or a whole room at once)
        static readonly List<List<(string surface, string before, string after)>> _undo = new List<List<(string, string, string)>>();
        static readonly List<List<(string surface, string before, string after)>> _redo = new List<List<(string, string, string)>>();

        /// <summary>The host paints: these surfaces get this covering, everyone is told, and it is saved with the house.</summary>
        public static bool Paint(IEnumerable<Surface> surfaces, string id)
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return Property.AskPaint(surfaces.Select(s => s.name).ToList(), id);      // an owner: the host checks
            var step = new List<(string, string, string)>();
            foreach (var s in surfaces)
            {
                string before = WornBy(s.name);
                if (before == (id ?? "")) continue;
                step.Add((s.name, before, id ?? ""));
            }
            if (step.Count == 0) return false;
            _undo.Add(step); if (_undo.Count > 200) _undo.RemoveAt(0);
            _redo.Clear();
            Do(step, false);
            return true;
        }

        static void Do(List<(string surface, string before, string after)> step, bool back)
        {
            var net = NetGame.Instance;
            var told = new JObject();
            foreach (var (surface, before, after) in step)
            {
                string id = back ? before : after;
                Set(surface, id);
                told[surface] = id;
            }
            if (net != null && net.InRoom && net.IsHost) net.SendEnvelope(NetGame.Everyone, "covers", told.ToString(Newtonsoft.Json.Formatting.None));
            Together.Games.GamesHub.SaveSoon();
        }

        public static bool Undo()
        {
            if (_undo.Count == 0) return false;
            var step = _undo[_undo.Count - 1]; _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(step); Do(step, true);
            return true;
        }

        public static bool Redo()
        {
            if (_redo.Count == 0) return false;
            var step = _redo[_redo.Count - 1]; _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(step); Do(step, false);
            return true;
        }

        /// <summary>The host said some surfaces changed.</summary>
        public static void Heard(JObject told)
        {
            foreach (var p in told.Properties()) { Set(p.Name, (string)p.Value ?? ""); Painted?.Invoke(p.Name, (string)p.Value ?? ""); }
        }

        /// <summary>The host has just painted a surface (heard by a guest; not raised when a whole house is handed over).</summary>
        public static event Action<string, string> Painted;

        /// <summary>Everything painted, to save or to hand to someone arriving.</summary>
        public static JObject ToJson()
        {
            var j = new JObject();
            foreach (var kv in _worn) j[kv.Key] = kv.Value;
            return j;
        }

        /// <summary>The whole house's coverings at once (loading mine, or arriving in someone's house): anything not
        /// named goes back to how the house was built.</summary>
        public static void ReadAll(JObject j)
        {
            FindSurfaces();
            foreach (var name in _worn.Keys.ToList()) if (j == null || j[name] == null) Set(name, "");
            if (j != null) foreach (var p in j.Properties()) Set(p.Name, (string)p.Value ?? "");
            _undo.Clear(); _redo.Clear();
        }
    }
}
