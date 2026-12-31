using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>Shop fronts: their woodwork, the window with its stepped shelves, the board with the name, the awning and the sign
    /// that hangs out over the street. What lies in the window is real (Town puts it there from each shelf's spot).</summary>
    public abstract partial class Fitter
    {
        public class Trade { public string id; public string[] names, goods; public byte room; }
        static Trade Tr(string id, byte room, string names, string goods) => new Trade { id = id, room = room, names = names.Split('|'), goods = goods.Split(' ') };
        public static readonly Trade[] Trades =
        {
            Tr("cheese", 8, "The Cheese Barge|Goudewijn Cheese|Round & Ripe", "food_cheese food_cheese wine_bottles_01 food_rye_bread food_cheese wooden_bowl_01 food_bread"),
            Tr("bakery", 9, "The Warm Crust|Halfmoon Bakery|Butter & Rye", "food_bread strawberry_chocolate_cake food_bread_rolls croissant food_rye_bread carrot_cake food_croissants cake_stand bread_basket"),
            Tr("flowers", 10, "Tulip & Thistle|The Flower Boat|Petal Lane", "flowers_tulips flowers_sunflowers flowers_vase_roses plant_succulent planter_pot_clay plant_cactus_set flowers_tulips plant_bonsai"),
            Tr("books", 11, "North Star Maps|The Paper Lantern|Seven Bridges Books", "globe books_stack book_encyclopedia_set_01 lamp_desk books_stack standing_picture_frame_01 books_stack globe"),
            Tr("clocks", 12, "Tick & Daughter|The Patient Hour|Quarter Past", "mantel_clock_01 clock_alarm alarm_clock_01 globe mantel_clock_01 clock_alarm brass_candleholders"),
            Tr("coffee", 13, "The Copper Kettle|Lock Keeper's Coffee|Second Cup", "teapot_set mug tea_set_01 cake_stand mug_tall coffee_machine teacup gzhel_teapot food_coffee"),
            Tr("china", 12, "Blue & White|The Delft Cupboard|Old Glaze", "vase_meiping antique_ceramic_vase_01 ceramic_vase_01 brass_vase_02 ceramic_vase_03 gzhel_teapot ceramic_vase_04 brass_vase_04 vase_ceramic"),
            Tr("toys", 14, "The Tin Whale|Button & Bear|Upstairs Toys", "plush_bear dollhouse plush_bunny rubber_duck_toy plush_cat dymkovo_toys plush_bear plush_bunny"),
            Tr("music", 15, "Six Strings|The Humming Store|Low Note Music", "ukulele record_player radio_retro guitar_acoustic ukulele_01 vintage_radio_transceiver record_player"),
            Tr("lamps", 12, "Glow|The Lamplighter|Evening Light", "lamp_table_ceramic lamp_table_mushroom lamp_moon lamp_lava vintage_oil_lamp lantern_01 lamp_desk"),
            Tr("sweets", 9, "Sugar Lock|The Lemon Drop|Kisses & Caramel", "food_chocolate strawberry_chocolate_cake food_milk_candy cake_stand food_chocolate_coins food_christmas_cake food_mince_pies"),
            Tr("pictures", 11, "The Crooked Frame|Canal Light Gallery|Wet Paint", "standing_picture_frame_02 bronze_whale_statue easel_painting horse_statue_01 standing_picture_frame_01 bronze_ray_statue frame_desk_small"),
        };
        /// <summary>What came to the villages later than the canal city's twelve (their number goes on after those).</summary>
        public static readonly Trade[] Later =
        {
            Tr("store", 8, "General Store", "vintage_oil_lamp food_honey wicker_basket_01 jug_01 food_black_tea brass_pot_01 coal_scuttle food_bread pot_enamel_01 food_sugar metal_jug food_cocoa"),
            Tr("market", 8, "Market", "fruit_bowl food_cola food_pineapple food_orange_juice food_crisps food_banana food_milk food_baked_beans food_grapes food_bread food_ketchup food_lemonade food_tomato"),
            Tr("barber", 12, "Barber", "perfume_set metal_jug cook_bowl brass_candleholders perfume_set jug_01"),
            Tr("hair", 13, "Hair", "perfume_set flowers_vase_roses plant_succulent perfume_set diffuser vase_ceramic plant_cactus_set"),
            Tr("post", 11, "Post Office", "cardboard_box_01 globe gift_boxes books_stack cardboard_box_01 mantel_clock_01 gift_boxes standing_picture_frame_01"),
            Tr("tea", 13, "Tea Room", "teapot_set tea_set_01 cake_stand food_black_tea gzhel_teapot food_honey teacup strawberry_chocolate_cake"),
            Tr("diner", 13, "Diner", "cake_stand food_cola mug strawberry_chocolate_cake fruit_bowl food_root_beer mug_tall carrot_cake radio_kitchen"),
            Tr("laundry", 12, "Laundry", "laundry_basket plant_succulent throw_blanket_folded laundry_basket rubber_duck_toy plant_cactus_set"),
            Tr("video", 14, "Video", "tv_retro vintage_video_camera food_popcorn filmstrip_projector_8mm game_console projector food_popcorn"),
            Tr("electronics", 15, "TV & Radio", "tv_retro radio_boombox radio_retro cassette_player speaker_bookshelf record_player microwave clock_alarm"),
            Tr("phones", 15, "Phones", "smart_speaker laptop camera_01 game_console router_plant smart_speaker laptop"),
            Tr("bikes", 12, "Bikes", "penny_board skateboard hat_heli metal_tool_chest penny_board"),
            Tr("noodles", 13, "Noodles", "bamboo_steamer rice_bowls_set food_ramen lucky_bamboo teapot_set food_chilli_oil wok food_udon"),
            Tr("pharmacy", 12, "Pharmacy", "diffuser perfume_set plant_succulent food_honey perfume_set plant_cactus_set food_jasmine_tea"),
            Tr("vintage", 12, "Vintage", "record_player vintage_suitcase phone_rotary globe radio_retro sewing_machine camera_01 tea_set_01 clock_alarm birdcage"),
        };
        /// <summary>The trade with this number (below nought: the repair shop).</summary>
        public static Trade TradeAt(int t) => t < 0 ? Mending : t < Trades.Length ? Trades[t] : Later[(t - Trades.Length) % Later.Length];
        public static Trade TradeBy(string id) { foreach (var q in Trades) if (q.id == id) return q; foreach (var q in Later) if (q.id == id) return q; return id == Mending.id ? Mending : null; }
        /// <summary>What stands in the window of a village's repair shop: mended, and waiting to be fetched.</summary>
        public static readonly Trade Mending = Tr("repairs", 12, "Repairs", "radio_retro lamp_desk alarm_clock_01 sewing_machine clock_alarm vintage_radio_transceiver record_player lamp_table_ceramic radio_retro kettle");
        static readonly (string paint, string trim, string words, string cloth)[] ShopPaints = { ("1F4A44", "E8DFC8", "F0D48A", "2F6B60"), ("7C2A2C", "F1E6D0", "F3DDA0", "A93B3A"), ("22395A", "EDE6D6", "F0D48A", "34588A"), ("3A3430", "D9C7A0", "E8C673", "C8A04A"), ("E9DCC2", "FBF6EA", "6A3B2E", "C9724E"), ("5F7F6C", "F1EAD8", "FFF3D2", "7FA088"), ("B9572F", "F3E6CF", "FFEFC6", "D07A44"), ("5C3A5E", "EFE3DC", "F2CFE0", "8A5A8E") };

        /// <summary>A whole shop front between x0 and x1, from the pavement up to top (where the wall above begins). Returns where its door is.</summary>
        protected float Shopfront(float x0, float x1, float top, int trade, int seed, byte id)
        {
            var p = new Dice(seed * 13 + 5); var T = Trades[trade % Trades.Length]; var c = ShopPaints[p.I(ShopPaints.Length)]; var wood = S(c.paint, Stuff.Wood); var trim = S(c.trim, Stuff.Wood); float W = x1 - x0, dw = 1.12f, fasc = top - 0.62f, light = fasc - 0.58f;
            int where = W > 5.2f ? p.I(3) : p.I(2); float da = where == 0 ? x0 + 0.16f : where == 1 ? x1 - 0.16f - dw : (x0 + x1 - dw) / 2, db = da + dw; string name = T.names[p.I(T.names.Length)]; byte lit = (byte)(id | 1);
            if (det <= 1)
            {
                Solid(x0 - 0.12f, x1 + 0.12f, 0, top, 0, 0.14f); Solid(da - 0.1f, db + 0.1f, -0.2f, 0.15f, 0, 0.34f); m.Box(x0, x1, 0, fasc, 0, 0.02f, wood); void P(float a, float b) { if (b - a < 0.3f) return; int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 0.95f)); m.Quad(new Vector3(a, 0.62f, 0.03f), new Vector3(a, fasc - 0.04f, 0.03f), new Vector3(b, fasc - 0.04f, 0.03f), new Vector3(b, 0.62f, 0.03f), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 1), new Vector2(n, 1), new Vector2(n, 0), new Stuff(trim.c, Stuff.Glass, (byte)(Mathf.Min(n, 7) | 1 << 3), lit)); }
                P(x0 + 0.1f, da - 0.05f); P(db + 0.05f, x1 - 0.1f); m.Quad(new Vector3(da + 0.1f, 0.15f, 0.03f), new Vector3(da + 0.1f, light, 0.03f), new Vector3(db - 0.1f, light, 0.03f), new Vector3(db - 0.1f, 0.15f, 0.03f), Out, Out, Out, Out, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Stuff(wood.c, Stuff.Glass, 1 | 1 << 3, lit));
                m.Box(x0 - 0.1f, x1 + 0.1f, fasc, top, 0, 0.16f, wood); if (det == 1) m.Cornice(x0 - 0.12f, x1 + 0.12f, top, 0.12f, Mason.Cut(0, 0, 0.18f, 0.1f, 0.2f, 0.16f, -0.12f, 0.2f), trim, 0.12f, 0.12f);
            }
            else
            {
                // the opening lined, the windows either side of the door, the door
                Solid(x0 - 0.12f, x1 + 0.12f, 0, top, 0, 0.14f); m.Reveal(new Hole(x0, x1, 0, fasc + 0.05f), 0, 0.12f, wood, 2); Glasses(x0 + 0.06f, da, fasc, light, wood, trim, T, lit, 0); Glasses(db, x1 - 0.06f, fasc, light, wood, trim, T, lit, 1);
                for (int s = 0; s < 2; s++) { float x = s == 0 ? da : db; m.Box(x - 0.05f, x + 0.05f, 0, fasc, -0.14f, 0.015f, wood, 0.012f, Mason.L | Mason.R); }
                var lk = new Look { frame = wood, sash = trim, wall = wood }; float z = -0.10f; m.Box(da + 0.05f, db - 0.05f, light, light + 0.07f, -0.14f, 0.0f, wood, 0.01f, Mason.Up | Mason.Dn); Sash(new Hole(da + 0.05f, db - 0.05f, light + 0.07f, fasc), -0.03f, 3, 1, trim, 2); Portal(new Hole(da + 0.05f, db - 0.05f, light + 0.05f, fasc), -0.16f, new Hole(x0, x1, 0.05f, 3.3f), T.room, lit);
                Leaf(da + 0.05f, db - 0.05f, 0.15f, light, z, -2, wood, true, lit); m.Box(da - 0.1f, db + 0.1f, 0, 0.15f, -0.18f, 0.34f, Blue, 0.015f, Mason.L | Mason.R | Mason.Up); Solid(da - 0.1f, db + 0.1f, -0.2f, 0.15f, 0, 0.34f); m.Box(da + 0.2f, db - 0.2f, 0.15f, 0.162f, -0.06f, 0.28f, S("6E5A48", Stuff.Cloth), 0.006f);
                if (det == 3) { var card = new Vector3((da + db) / 2, light - 0.42f, z + 0.022f); m.Box(card.x - 0.13f, card.x + 0.13f, card.y - 0.07f, card.y + 0.07f, card.z - 0.01f, card.z, Inner, 0.004f); spots.Add(new Spot { what = Spot.Is.Words, at = m.At(card + Out * 0.004f), text = "Closed", size = new Vector3(0.22f, 0.075f, 0), c = Stuff.Hex("8E2F2A"), n = 1 }); }
                // pillars, the board, its cornice
                foreach (float x in new[] { x0, x1 }) { float a = x - 0.13f, b = x + 0.13f; m.Box(a - 0.02f, b + 0.02f, 0, 0.34f, 0, 0.145f, wood, 0.012f, Mason.L | Mason.R | Mason.Up); m.Box(a, b, 0.34f, fasc - 0.02f, 0, 0.115f, wood, 0.012f, Mason.L | Mason.R); if (det == 3) for (int i = 0; i < 3; i++) m.Box(a + 0.045f + i * 0.065f, a + 0.085f + i * 0.065f, 0.46f, fasc - 0.36f, 0.115f, 0.126f, wood, 0.005f); m.Cornice(a, b, fasc - 0.2f, 0.115f, Mason.Ledge(0.09f, 0.05f), trim, 0.115f, 0.115f); Console(x, top - 0.02f, 0.24f, 0.60f, 0.24f, wood); }
                m.Box(x0 - 0.02f, x1 + 0.02f, fasc, top, 0, 0.13f, wood, 0.006f, Mason.Dn); m.Run(new Hole(x0 + 0.2f, x1 - 0.2f, fasc + 0.07f, top - 0.07f).Edge(2, 0, 0.13f, true), Out, Mason.Cut(0.03f, 0, 0.026f, 0.014f, 0.008f, 0.014f, 0, 0), trim, false, true);
                m.Cornice(x0 - 0.16f, x1 + 0.16f, top, 0.13f, det == 3 ? Mason.Crown(0.17f, 0.20f) : Mason.Cut(0, 0, 0.17f, 0.08f, 0.2f, 0.17f, 0, 0.18f), trim, 0.13f, 0.13f); m.Box(x0 - 0.16f, x1 + 0.16f, top, top + 0.178f, 0, 0.131f, trim, 0, Mason.Up | Mason.L | Mason.R); if (det == 3) for (float x = x0 - 0.1f; x < x1 + 0.1f; x += 0.135f) m.Box(x, x + 0.07f, top + 0.005f, top + 0.06f, 0.13f, 0.185f, trim, 0.004f, Mason.L | Mason.R | Mason.Dn);
                spots.Add(new Spot { what = Spot.Is.Words, at = m.At(new Vector3((x0 + x1) / 2, (fasc + top) / 2, 0.140f)), text = name, size = new Vector3(W - 0.7f, 0.33f, 0), c = Stuff.Hex(c.words), n = 0 });
                if (p.P(0.6f)) for (int i = 0; i < (W > 5 ? 3 : 2); i++) { float x = Mathf.Lerp(x0 + 0.7f, x1 - 0.7f, i / (W > 5 ? 2f : 1f)); Swan(new Vector3(x, top + 0.22f, 0.1f)); }
            }
            if (p.P(0.55f)) Awning(x0 + 0.05f, x1 - 0.05f, fasc - 0.03f, 0.135f, S(c.cloth, Stuff.Cloth), S("F4EBD9", Stuff.Cloth));
            HangSign(where == 1 ? x0 - 0.02f : x1 + 0.02f, top + 1.05f, trade % Trades.Length, wood, S(c.words, Stuff.Metal)); return (da + db) / 2;
        }
        /// <summary>One side's shop window: panels below, big panes, small ones above, and the shelves inside.</summary>
        void Glasses(float a, float b, float y1, float light, in Stuff wood, in Stuff trim, Trade t, byte id, int side)
        {
            if (b - a < 0.35f) return; const float y0 = 0.60f, back = -0.86f; int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 1.15f)); float w = (b - a) / n;
            m.Box(a, b, 0, 0.14f, -0.1f, 0.05f, Blue, 0.01f, Mason.Up); m.Box(a, b, 0.14f, y0 - 0.06f, -0.1f, -0.005f, wood, 0, 0); for (int i = 0; i < n; i++) { var h = new Hole(a + i * w + 0.1f, a + (i + 1) * w - 0.1f, 0.22f, y0 - 0.14f); m.Run(h.Edge(2, 0, -0.005f, true), Out, PanelCut, wood, false, true); if (det == 3) m.Box(h.x0 + 0.035f, h.x1 - 0.035f, h.y0 + 0.035f, h.y1 - 0.035f, -0.005f, 0.006f, wood, 0.015f); }
            m.Box(a, b, y0 - 0.06f, y0, -0.1f, 0.055f, wood, 0.012f, Mason.Up | Mason.Dn); m.Box(a, b, light, light + 0.06f, -0.06f, 0.012f, wood, 0.01f, Mason.Up | Mason.Dn);
            for (int i = 0; i <= n; i++) { float x = Mathf.Clamp(a + i * w, a + 0.025f, b - 0.025f); m.Box(x - 0.025f, x + 0.025f, y0, y1, -0.06f, 0.008f, wood, 0.01f, Mason.L | Mason.R); }
            for (int i = 0; i < n; i++)
            {
                float p = a + i * w + 0.025f, q = a + (i + 1) * w - 0.025f; Clear(new Hole(p, q, y0, light), -0.03f, 1, 1); Clear(new Hole(p, q, light + 0.06f, y1), -0.035f, 4, 1);
                if (det == 3) { for (int k = 1; k < 4; k++) { float x = Mathf.Lerp(p, q, k / 4f); m.Box(x - 0.008f, x + 0.008f, light + 0.06f, y1, -0.037f, -0.02f, trim, 0, Mason.L | Mason.R); } float ym = (light + 0.06f + y1) / 2; m.Box(p, q, ym - 0.007f, ym + 0.007f, -0.037f, -0.0205f, trim, 0, Mason.Up | Mason.Dn); }
            }
            // inside: a floor with two steps under cloth, side walls, a low back with the shop beyond it, small lamps along the top
            var cloth = S("EFE6D2", Stuff.Cloth); var drape = new Stuff(wood.c, Stuff.Cloth); m.Quad(new Vector3(a, y0, -0.10f), new Vector3(b, y0, -0.10f), new Vector3(b, y0, back), new Vector3(a, y0, back), Upw, S("8A6A4C", Stuff.Boards));
            m.Box(a + 0.04f, b - 0.04f, y0, y0 + 0.17f, back, -0.50f, drape, 0.012f, Mason.L | Mason.R | Mason.Up); m.Box(a + 0.04f, b - 0.04f, y0 + 0.17f, y0 + 0.38f, back, -0.70f, cloth, 0.012f, Mason.L | Mason.R | Mason.Up);
            m.Quad(new Vector3(a, y0, -0.06f), new Vector3(a, y1, -0.06f), new Vector3(a, y1, back), new Vector3(a, y0, back), Rt, Inner, 0.85f); m.Quad(new Vector3(b, y0, -0.06f), new Vector3(b, y1, -0.06f), new Vector3(b, y1, back), new Vector3(b, y0, back), Vector3.left, Inner, 0.85f); m.Quad(new Vector3(a, y1, -0.06f), new Vector3(b, y1, -0.06f), new Vector3(b, y1, back), new Vector3(a, y1, back), Vector3.down, Inner, 0.9f);
            float low = y0 + 0.75f; m.Box(a, b, y0, low, back - 0.04f, back, wood, 0.01f, Mason.Up); Portal(new Hole(a, b, low, y1), back - 0.02f, new Hole(-2.9f, 2.9f, 0.05f, 3.35f), t.room, id);
            var bulb = new Stuff(Stuff.Hex("FFE7B8"), Stuff.Lamp); if (det == 3) { m.Bar(new Vector3(a, y1 - 0.05f, -0.14f), new Vector3(b, y1 - 0.05f, -0.14f), 0.009f, 5, Brass); for (int i = 0; i < n * 3; i++) { float x = Mathf.Lerp(a, b, (i + 0.5f) / (n * 3)); m.Turned(new Vector3(x, y1 - 0.125f, -0.14f), Mason.Cut(0.034f, 0, 0.012f, 0.065f), 8, Brass); m.Ball(new Vector3(x, y1 - 0.118f, -0.14f), 0.017f, bulb, 6, 4); } }
            void Shelf(float y, float z, float deep, float high, int n2) => spots.Add(new Spot { what = Spot.Is.Goods, at = m.At(new Vector3((a + b) / 2, y, z)), size = new Vector3(b - a - 0.16f, high, deep), text = t.id, n = n2 });
            Shelf(y0 + 0.002f, -0.28f, 0.36f, 0.75f, side * 3); Shelf(y0 + 0.172f, -0.60f, 0.18f, 0.80f, side * 3 + 1); Shelf(y0 + 0.382f, -0.78f, 0.14f, 1.1f, side * 3 + 2); spots.Add(new Spot { what = Spot.Is.Light, at = m.At(new Vector3((a + b) / 2, y1 - 0.2f, -0.2f)), c = bulb.c, n = 2, yaw = Facing });
        }
        /// <summary>A swan-necked lamp over a shop's name.</summary>
        protected void Swan(Vector3 p)
        {
            var q = new List<Vector3>(); for (int i = 0; i <= 9; i++) { float a = i / 9f * 2.7f; q.Add(p + new Vector3(0, 0.02f + 0.20f * Mathf.Sin(a) , 0.16f * (1 - Mathf.Cos(a)))); } m.Bar(q, 0.010f, 5, Iron); var e = q[q.Count - 1]; m.Turned(e + Vector3.down * 0.10f, Mason.Cut(0.095f, 0, 0.085f, 0.03f, 0.03f, 0.08f, 0.014f, 0.11f), 10, Iron); m.Ball(e + Vector3.down * 0.085f, 0.03f, new Stuff(Stuff.Hex("FFE7B8"), Stuff.Lamp), 7, 5);
        }
        protected void Awning(float x0, float x1, float y, float z, in Stuff a, in Stuff b)
        {
            float reach = 1.22f, drop = 0.60f; int n = Mathf.Max(6, Mathf.RoundToInt((x1 - x0) / 0.24f)); if (n % 2 == 0) n++; int k = det == 3 ? 5 : det == 2 ? 3 : 1; float w = (x1 - x0) / n, ye = y - drop, ze = z + reach;
            for (int i = 0; i < n; i++)
            {
                var s = i % 2 == 0 ? a : b; float p = x0 + i * w, q = p + w; Vector3 P(float x, float t) => new Vector3(x, y - drop * t - 0.05f * Mathf.Sin(t * Mathf.PI) , z + reach * t); for (int j = 0; j < k; j++) { float t0 = j / (float)k, t1 = (j + 1f) / k; m.Free(P(p, t0), P(p, t1), P(q, t1), P(q, t0), new Vector3(0, 1, 0.5f), s); m.Free(P(p, t0), P(p, t1), P(q, t1), P(q, t0), new Vector3(0, -1, -0.5f), s.Dark(0.8f), 0.8f); }
                int e = det == 3 ? 6 : 2; for (int f = 0; f < 2; f++) { var nn = f == 0 ? Out : Vector3.back; var c = f == 0 ? s : s.Dark(0.8f); for (int j = 0; j < e; j++) { float u0 = j / (float)e, u1 = (j + 1f) / e; float D(float u) => det == 1 ? 0.2f : 0.12f + 0.085f * Mathf.Sin(u * Mathf.PI); m.Quad(new Vector3(p + u0 * w, ye, ze), new Vector3(p + u0 * w, ye - D(u0), ze), new Vector3(p + u1 * w, ye - D(u1), ze), new Vector3(p + u1 * w, ye, ze), nn, c); } }
            }
            if (det < 2) return; m.Bar(new Vector3(x0, ye, ze - 0.015f), new Vector3(x1, ye, ze - 0.015f), 0.016f, 6, Iron, true); foreach (float x in new[] { x0 + 0.05f, x1 - 0.05f }) { m.Bar(new Vector3(x, ye, ze - 0.02f), new Vector3(x, ye - 0.15f, 0.12f), 0.012f, 5, Iron, true); m.Ball(new Vector3(x, ye - 0.15f, 0.12f), 0.028f, Iron, 6, 4); } m.Bar(new Vector3(x0, y + 0.02f, z + 0.02f), new Vector3(x1, y + 0.02f, z + 0.02f), 0.035f, 8, Iron, true);
        }

        // ------------------------------------------------------------------ the sign over the street

        protected void HangSign(float x, float y, int trade, in Stuff board, in Stuff gold)
        {
            if (det == 0) return; float reach = 0.98f; if (det == 1) { m.Box(x - 0.02f, x + 0.02f, y - 0.62f, y - 0.06f, 0.30f, 0.86f, board, 0, Mason.All | Mason.Bk); return; }
            m.Bar(new Vector3(x, y, 0), new Vector3(x, y, reach), 0.014f, 6, Iron, true); m.Ball(new Vector3(x, y, reach + 0.02f), 0.03f, gold, 8, 5); m.Box(x - 0.035f, x + 0.035f, y - 0.42f, y + 0.12f, 0, 0.014f, Iron, 0.004f);
            var q = new List<Vector3>(); for (int i = 0; i <= 16; i++) { float a = i / 16f * 5.4f, r = 0.165f * (1 - i / 24f); q.Add(new Vector3(x, y - 0.02f - 0.165f + r * Mathf.Cos(a), 0.19f + r * Mathf.Sin(a) * -1f)); } if (det == 3) m.Bar(q, 0.009f, 5, Iron); m.Bar(new[] { new Vector3(x, y - 0.40f, 0.012f), new Vector3(x, y - 0.24f, 0.14f), new Vector3(x, y - 0.03f, 0.30f) }, 0.011f, 5, Iron);
            float cz = 0.60f, cy = y - 0.40f, r0 = 0.29f; for (int e = -1; e <= 1; e += 2) m.Bar(new Vector3(x, y, cz + e * 0.16f), new Vector3(x, cy + r0 * 0.80f, cz + e * 0.16f), 0.005f, 4, Iron);
            var was = m.Here; for (int s = -1; s <= 1; s += 2)
            {
                m.Onto(new Vector3(x, cy, cz), new Vector3(0, 0, -s), Upw); int n = det == 3 ? 28 : 14; var e = new Vector2[n]; for (int i = 0; i < n; i++) { float a = -i / (float)n * Mathf.PI * 2; e[i] = new Vector2(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0); } m.Plate(e, 0, 0.022f, board);
                var ring = new List<Vector3>(); for (int i = 0; i < n; i++) { float a = -i / (float)n * Mathf.PI * 2; ring.Add(new Vector3(Mathf.Cos(a) * (r0 - 0.035f), Mathf.Sin(a) * (r0 - 0.035f), 0.022f)); } m.Run(ring, Out, Mason.Cut(0.035f, 0, 0.033f, 0.012f, 0.006f, 0.012f, 0, 0), gold, false, true); Emblem(trade, r0 * 0.66f, 0.024f, gold, board); m.Here = was;
            }
        }
        /// <summary>The gilded picture on a trade's sign (r: half its size; t below nought: the repair shop's).</summary>
        protected void Emblem(int t, float r, float z, in Stuff g, in Stuff back)
        {
            Vector2 V(float x, float y) => new Vector2(x * r, y * r); var gg = g; void L(float w, params float[] a) { var p = new Vector2[a.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = V(a[i * 2], a[i * 2 + 1]); m.Curl(p, w * r, w * r, z, z + 0.012f, gg); } void Pl(params float[] a) { var p = new Vector2[a.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = V(a[i * 2], a[i * 2 + 1]); m.Plate(p, z, z + 0.012f, gg); }
            void Arcs(float cx, float cy, float rx, float ry, float a0, float a1, float w, int n = 14) { var p = new List<Vector2>(); for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad; p.Add(V(cx + Mathf.Sin(a) * rx, cy + Mathf.Cos(a) * ry)); } m.Curl(p, w * r, w * r, z, z + 0.012f, gg); }
            void Disc(float cx, float cy, float rr, Stuff s, float up, int n = 14) { var p = new Vector2[n]; for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.PI * 2; p[i] = V(cx + Mathf.Sin(a) * rr, cy + Mathf.Cos(a) * rr); } m.Plate(p, z, z + up, s); }
            // the repair shop's: a spanner across a cogwheel
            if (t < 0) { Arcs(0, 0, 0.56f, 0.56f, 0, 360, 0.20f, 24); for (int i = 0; i < 8; i++) { float a = (i * 45 + 22) * Mathf.Deg2Rad; L(0.22f, Mathf.Sin(a) * 0.62f, Mathf.Cos(a) * 0.62f, Mathf.Sin(a) * 0.86f, Mathf.Cos(a) * 0.86f); } L(0.40f, -0.80f, -0.80f, 0.55f, 0.55f); L(0.22f, -0.74f, -0.74f, 0.55f, 0.55f); Arcs(0.72f, 0.72f, 0.24f, 0.24f, 85, 365, 0.20f, 12); Disc(-0.72f, -0.72f, 0.20f, g, 0.02f, 12); Disc(-0.72f, -0.72f, 0.09f, back, 0.026f, 10); return; }
            switch (TradeAt(t).id)
            {
                case "cheese": Pl(-0.95f, -0.5f, 0.95f, -0.5f, 0.95f, 0.05f, -0.95f, 0.05f); Pl(-0.95f, 0.12f, 0.95f, 0.12f, 0.1f, 0.75f, -0.5f, 0.6f); Disc(-0.4f, -0.25f, 0.13f, back, 0.015f, 10); Disc(0.2f, -0.1f, 0.1f, back, 0.015f, 10); Disc(0.6f, -0.32f, 0.12f, back, 0.015f, 10); break;
                case "bakery": { var p = new List<Vector2>(); for (int i = 0; i <= 34; i++) { float a = Mathf.Lerp(-0.62f, 3.76f, i / 34f); p.Add(V(0.92f * Mathf.Cos(a) * (0.55f + 0.45f * Mathf.Abs(Mathf.Cos(a * 0.5f - 0.785f))) , 0.15f + 0.75f * Mathf.Sin(a) - 0.1f * Mathf.Cos(2 * a))); } m.Curl(p, 0.19f * r, 0.19f * r, z, z + 0.014f, gg); L(0.17f, -0.75f, -0.35f, 0.05f, 0.1f, 0.5f, 0.75f); L(0.17f, 0.75f, -0.35f, -0.05f, 0.1f, -0.5f, 0.75f); break; }
                case "flowers": Pl(0, -0.05f, -0.42f, 0.25f, -0.45f, 0.85f, -0.2f, 0.55f, 0, 0.95f, 0.2f, 0.55f, 0.45f, 0.85f, 0.42f, 0.25f); L(0.1f, 0, 0, 0, -0.95f); L(0.16f, 0, -0.85f, -0.3f, -0.45f, -0.55f, 0.05f); L(0.16f, 0, -0.85f, 0.3f, -0.5f, 0.5f, -0.05f); break;
                case "books": Pl(-0.06f, -0.55f, -0.9f, -0.35f, -0.9f, 0.55f, -0.06f, 0.35f); Pl(0.06f, -0.55f, 0.9f, -0.35f, 0.9f, 0.55f, 0.06f, 0.35f); L(0.07f, -0.95f, -0.55f, 0, -0.78f, 0.95f, -0.55f); break;
                case "clocks": Arcs(0, 0, 0.82f, 0.82f, 0, 360, 0.14f, 22); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6; L(0.07f, Mathf.Sin(a) * 0.58f, Mathf.Cos(a) * 0.58f, Mathf.Sin(a) * 0.72f, Mathf.Cos(a) * 0.72f); } L(0.1f, 0, 0, 0.34f, 0.2f); L(0.08f, 0, 0, -0.18f, 0.55f); Disc(0, 0, 0.09f, g, 0.018f, 8); break;
                case "coffee": Pl(-0.7f, 0.2f, 0.45f, 0.2f, 0.35f, -0.3f, 0.12f, -0.55f, -0.37f, -0.55f, -0.6f, -0.3f); Arcs(0.5f, -0.08f, 0.28f, 0.24f, 0, 180, 0.11f, 8); L(0.08f, -0.85f, -0.72f, 0.62f, -0.72f); for (int i = 0; i < 3; i++) L(0.07f, -0.42f + i * 0.28f, 0.34f, -0.5f + i * 0.28f, 0.52f, -0.34f + i * 0.28f, 0.70f, -0.42f + i * 0.28f, 0.88f); break;
                case "china": Pl(-0.2f, 0.9f, 0.2f, 0.9f, 0.15f, 0.6f, 0.5f, 0.2f, 0.42f, -0.35f, 0.2f, -0.85f, -0.2f, -0.85f, -0.42f, -0.35f, -0.5f, 0.2f, -0.15f, 0.6f); Disc(0, 0.02f, 0.2f, back, 0.015f, 10); break;
                case "toys": Disc(0, 0.35f, 0.4f, g, 0.014f); Disc(-0.34f, 0.72f, 0.17f, g, 0.012f, 10); Disc(0.34f, 0.72f, 0.17f, g, 0.012f, 10); Disc(0, -0.4f, 0.5f, g, 0.010f); Disc(-0.14f, 0.42f, 0.055f, back, 0.018f, 7); Disc(0.14f, 0.42f, 0.055f, back, 0.018f, 7); Disc(0, 0.26f, 0.08f, back, 0.018f, 7); break;
                case "music": Disc(-0.45f, -0.5f, 0.25f, g, 0.012f, 12); Disc(0.4f, -0.35f, 0.25f, g, 0.012f, 12); L(0.1f, -0.23f, -0.5f, -0.23f, 0.6f); L(0.1f, 0.62f, -0.35f, 0.62f, 0.78f); Pl(-0.28f, 0.45f, -0.28f, 0.7f, 0.67f, 0.9f, 0.67f, 0.65f); break;
                case "lamps": Pl(-0.6f, -0.05f, 0.6f, -0.05f, 0.3f, 0.75f, -0.3f, 0.75f); L(0.12f, 0, -0.05f, 0, -0.6f); Pl(-0.4f, -0.75f, 0.4f, -0.75f, 0.3f, -0.58f, -0.3f, -0.58f); break;
                case "sweets": { var p = new List<Vector2>(); for (int i = 0; i <= 30; i++) { float a = i / 30f * 12.5f, q = 0.06f + 0.52f * i / 30f; p.Add(V(Mathf.Cos(a) * q, 0.3f + Mathf.Sin(a) * q)); } m.Curl(p, 0.10f * r, 0.12f * r, z, z + 0.012f, gg); L(0.1f, 0, -0.28f, 0, -0.95f); break; }
                case "store": L(0.11f, 0, 0.88f, 0, -0.72f); L(0.10f, -0.78f, 0.56f, 0.78f, 0.56f); Pl(-0.42f, -0.88f, 0.42f, -0.88f, 0.26f, -0.70f, -0.26f, -0.70f); foreach (int e in new[] { -1, 1 }) { L(0.045f, e * 0.76f, 0.54f, e * 0.50f, -0.12f); L(0.045f, e * 0.76f, 0.54f, e * 1.0f, -0.12f); Arcs(e * 0.75f, -0.10f, 0.27f, 0.24f, 90, 270, 0.11f, 8); } Disc(0, 0.86f, 0.11f, g, 0.016f, 10); break;
                case "market": Pl(-0.86f, 0.02f, 0.86f, 0.02f, 0.62f, -0.76f, -0.62f, -0.76f); Arcs(0, 0.02f, 0.62f, 0.80f, -90, 90, 0.11f, 12); for (int i = 0; i < 3; i++) { gg = back; L(0.055f, -0.46f + i * 0.46f, -0.12f, -0.38f + i * 0.38f, -0.60f); gg = g; } break;
                case "barber": Pl(0, 0.16f, -0.14f, 0.34f, -0.42f, 0.38f, -0.68f, 0.16f, -0.95f, 0.30f, -0.88f, -0.08f, -0.56f, -0.26f, -0.18f, -0.14f, 0, 0.0f); Pl(0, 0.0f, 0.18f, -0.14f, 0.56f, -0.26f, 0.88f, -0.08f, 0.95f, 0.30f, 0.68f, 0.16f, 0.42f, 0.38f, 0.14f, 0.34f, 0, 0.16f); break;
                case "hair": L(0.13f, -0.46f, 0.90f, 0.30f, -0.34f); L(0.13f, 0.46f, 0.90f, -0.30f, -0.34f); Arcs(-0.44f, -0.60f, 0.24f, 0.28f, 0, 360, 0.12f, 14); Arcs(0.44f, -0.60f, 0.24f, 0.28f, 0, 360, 0.12f, 14); Disc(0, 0.16f, 0.075f, back, 0.018f, 8); break;
                case "post": Pl(-0.90f, -0.58f, 0.90f, -0.58f, 0.90f, 0.58f, -0.90f, 0.58f); { var was = gg; gg = back; L(0.075f, -0.90f, 0.54f, 0, -0.10f, 0.90f, 0.54f); L(0.05f, -0.88f, -0.54f, -0.30f, 0.06f); L(0.05f, 0.88f, -0.54f, 0.30f, 0.06f); gg = was; } break;
                case "tea": { var p = new Vector2[18]; for (int i = 0; i < 18; i++) { float a = i / 18f * Mathf.PI * 2; p[i] = V(-0.04f + Mathf.Sin(a) * 0.54f, -0.18f + Mathf.Cos(a) * 0.46f); } m.Plate(p, z, z + 0.012f, gg); Pl(-0.32f, -0.72f, 0.24f, -0.72f, 0.18f, -0.56f, -0.26f, -0.56f); Arcs(-0.56f, -0.12f, 0.28f, 0.30f, 180, 360, 0.11f, 10); L(0.17f, 0.40f, -0.30f, 0.66f, -0.02f, 0.88f, 0.34f); Pl(-0.36f, 0.26f, 0.28f, 0.26f, 0.12f, 0.42f, -0.20f, 0.42f); Disc(-0.04f, 0.52f, 0.10f, g, 0.014f, 10); break; }
                case "diner": { var p = new List<Vector2>(); for (int i = 0; i <= 12; i++) { float a = Mathf.PI * i / 12; p.Add(V(Mathf.Cos(a) * 0.84f, 0.16f + Mathf.Sin(a) * 0.60f)); } m.Plate(p.ToArray(), z, z + 0.012f, gg); L(0.15f, -0.88f, 0.0f, -0.45f, -0.08f, 0, 0.0f, 0.45f, -0.08f, 0.88f, 0.0f); L(0.17f, -0.80f, -0.26f, 0.80f, -0.26f); Pl(-0.84f, -0.44f, 0.84f, -0.44f, 0.70f, -0.74f, -0.70f, -0.74f); foreach (var (x, y) in new[] { (-0.36f, 0.46f), (0.06f, 0.58f), (0.42f, 0.42f) }) Disc(x, y, 0.055f, back, 0.018f, 6); break; }
                case "laundry": Pl(-0.68f, -0.88f, 0.68f, -0.88f, 0.68f, 0.88f, -0.68f, 0.88f); Disc(0, -0.18f, 0.50f, back, 0.016f, 20); Arcs(0, -0.18f, 0.36f, 0.36f, 0, 360, 0.07f, 18); for (int i = 0; i < 3; i++) Disc(-0.44f + i * 0.24f, 0.64f, 0.075f, back, 0.016f, 8); L(0.07f, -0.22f, -0.20f, -0.08f, -0.12f, 0.08f, -0.24f, 0.22f, -0.16f); break;
                case "video": Pl(-0.92f, -0.56f, 0.92f, -0.56f, 0.92f, 0.56f, -0.92f, 0.56f); Pl(-0.70f, -0.56f, -0.62f, -0.70f, 0.62f, -0.70f, 0.70f, -0.56f); foreach (int e in new[] { -1, 1 }) { Disc(e * 0.40f, 0.04f, 0.25f, back, 0.016f, 14); Disc(e * 0.40f, 0.04f, 0.10f, g, 0.020f, 10); } gg = back; L(0.06f, -0.10f, 0.10f, 0.10f, 0.10f); L(0.06f, -0.10f, -0.04f, 0.10f, -0.04f); break;
                case "electronics": Pl(0.18f, 0.95f, -0.52f, -0.12f, -0.06f, -0.12f, -0.26f, -0.95f, 0.54f, 0.24f, 0.06f, 0.24f, 0.44f, 0.95f); break;
                case "phones": Pl(-0.46f, -0.92f, 0.46f, -0.92f, 0.52f, -0.86f, 0.52f, 0.86f, 0.46f, 0.92f, -0.46f, 0.92f, -0.52f, 0.86f, -0.52f, -0.86f); { var p = new[] { V(-0.42f, -0.62f), V(0.42f, -0.62f), V(0.42f, 0.74f), V(-0.42f, 0.74f) }; m.Plate(p, z, z + 0.016f, back); } L(0.13f, -0.20f, 0.06f, 0.20f, 0.06f); L(0.13f, 0, -0.14f, 0, 0.26f); Disc(0, -0.77f, 0.07f, back, 0.018f, 8); break;
                case "bikes": foreach (int e in new[] { -1, 1 }) Arcs(e * 0.56f, -0.36f, 0.38f, 0.38f, 0, 360, 0.085f, 18); L(0.075f, -0.56f, -0.36f, -0.24f, 0.26f, 0.36f, 0.26f, 0.0f, -0.36f, -0.56f, -0.36f); L(0.075f, 0.0f, -0.36f, -0.30f, 0.46f); L(0.075f, 0.56f, -0.36f, 0.30f, 0.52f, 0.56f, 0.62f); L(0.11f, -0.46f, 0.48f, -0.14f, 0.48f); break;
                case "noodles": { var p = new List<Vector2>(); for (int i = 0; i <= 12; i++) { float a = -Mathf.PI * i / 12; p.Add(V(Mathf.Cos(a) * 0.86f, -0.10f + Mathf.Sin(a) * 0.62f)); } m.Plate(p.ToArray(), z, z + 0.012f, gg); Pl(-0.34f, -0.84f, 0.34f, -0.84f, 0.28f, -0.68f, -0.28f, -0.68f); L(0.07f, -0.10f, 0.0f, 0.62f, 0.92f); L(0.07f, 0.12f, 0.0f, 0.86f, 0.80f); for (int i = 0; i < 3; i++) L(0.075f, -0.66f + i * 0.22f, 0.02f, -0.60f + i * 0.22f, 0.20f, -0.44f + i * 0.22f, 0.20f, -0.38f + i * 0.22f, 0.02f); break; }
                case "pharmacy": Pl(-0.28f, -0.84f, 0.28f, -0.84f, 0.28f, -0.28f, 0.84f, -0.28f, 0.84f, 0.28f, 0.28f, 0.28f, 0.28f, 0.84f, -0.28f, 0.84f, -0.28f, 0.28f, -0.84f, 0.28f, -0.84f, -0.28f, -0.28f, -0.28f); break;
                case "vintage": Arcs(0.02f, 0.60f, 0.17f, 0.18f, -100, 150, 0.085f, 10); L(0.085f, 0.0f, 0.42f, 0.0f, 0.22f); L(0.11f, 0.0f, 0.22f, -0.90f, -0.36f, 0.90f, -0.36f, 0.0f, 0.22f); break;
                default: Arcs(0, 0, 0.9f, 0.9f, 45, 405, 0.16f, 4); Pl(-0.45f, -0.35f, 0.45f, -0.35f, 0.15f, 0.1f, -0.1f, -0.1f); Disc(0.2f, 0.28f, 0.11f, g, 0.012f, 8); break;
            }
        }
    }
}
