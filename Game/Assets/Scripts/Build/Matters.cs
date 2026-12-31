using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// What a material is made of, by its name (fabric_velvet_rose, wood_oak, metal_copper): the painted shader (Shaders/Matter.hlsl)
    /// gives it that matter's grain, thread, glaze or brushwork. Editor/TogetherMatter.cs writes it into every material of the game once;
    /// what is mixed while playing is told by Say, or by Cover for walls and floors.
    /// </summary>
    public static class Matters
    {
        /// <summary>Goes up when the rules below change, so that the materials are gone over again.</summary>
        public const int Version = 1;

        // the numbers are Matter.hlsl's
        public const int None = 0, Wood = 1, PaintedWood = 2, Weave = 3, Knit = 4, Velvet = 5, Pile = 6, Leather = 7, Brushed = 8, Hammered = 9, Polished = 10, Plaster = 11, Paper = 12, Glaze = 13,
            Stone = 14, Wicker = 15, Fur = 16, Curly = 17, Satin = 18, Plastic = 19, Rubber = 20, Enamel = 21, Grown = 22, Glass = 23, Felt = 24;

        /// <summary>Which matter; its grain or thread against life size; how much of it; how glossy against its matter's own.</summary>
        public readonly struct Matter { public readonly int id; public readonly float size, depth, gloss; public Matter(int id, float size = 1, float depth = 1, float gloss = 1) { this.id = id; this.size = size; this.depth = depth; this.gloss = gloss; } }

        static bool Any(string n, string words) { foreach (var w in words.Split(' ')) if (n.IndexOf(w, StringComparison.Ordinal) >= 0) return true; return false; }
        static bool Starts(string n, string words) { foreach (var w in words.Split(' ')) if (n.StartsWith(w, StringComparison.Ordinal)) return true; return false; }

        public static Matter Of(string name)
        {
            if (string.IsNullOrEmpty(name)) return default; string n = name.ToLowerInvariant();
            // living creatures, their eyes and coats, and what glows by itself, are left as they are
            if (Starts(n, "eye_ beak_ leg_ nose_ fin_ scale_ whisker_ insect_ skin_ hair_ feather_ fur_ dolphin_ duck_ wing_ seal_ label_animal label_wild _ tail mirror photo_slot tv_ pc_screen pc_art rgb_ fairy_ collider")) return default;
            if (n.StartsWith("lamp_")) return n.Contains("shade") || n.Contains("lantern") ? new Matter(Paper, 1.2f, 0.8f) : new Matter(Glass, 1, 0);
            // things that came with a painted picture: it shows the grain already, only the shine is wanting (and a breath of relief)
            if (n.StartsWith("cc0_")) return Pictured(n);
            if (n.StartsWith("label_")) return new Matter(Paper, 1, 0.25f, 3f);

            if (Starts(n, "wall_ ceiling")) return n == "wall_bath" ? new Matter(Glaze) : n == "wall_blush" || n == "wall_hall" ? new Matter(Paper, 1.4f, 0.8f) : n == "ceiling_attic" ? new Matter(Wood, 1, 0.8f, 0.4f) : new Matter(Plaster, 1, n.StartsWith("ceiling") ? 0.7f : 1);
            if (n.StartsWith("floor_")) return Any(n, "carpet") ? new Matter(Pile) : Any(n, "honey redwood attic wood boards") ? new Matter(Wood) : Any(n, "basement concrete") ? new Matter(Stone, 1.4f, 0.8f, 1.6f) : new Matter(Glaze);
            if (Starts(n, "tile_")) return new Matter(Glaze);
            if (Starts(n, "facade_render city_wall")) return new Matter(Plaster, 1.3f, 1.2f);
            if (Starts(n, "facade_ roof_ ground_ brick tiles_ stone_ soil lift_shaft")) return Any(n, "marble polish agate obsidian ice granite lift_pale") ? new Matter(Stone, 1, 0.7f, 5f) : new Matter(Stone);
            if (Starts(n, "door_ trim_wood cab_"))
                return n == "trim_wood" || n == "cab_caramel" ? new Matter(Wood) : new Matter(PaintedWood);
            if (Starts(n, "trim_ city_trim city_accent")) return new Matter(PaintedWood);

            if (n.StartsWith("wood_"))
            {
                if (Any(n, "wicker rattan cane palhinha weave basket bamboo_weave straw thatch")) return new Matter(Wicker, Any(n, "cane palhinha straw thatch") ? 0.5f : 0.7f, Any(n, "thatch") ? 0.6f : 0.9f);
                if (Any(n, "bark trunk root stalk vine xaxim gourd cuia cabaca")) return new Matter(Stone, 0.8f, 1.1f, 0.6f);
                if (Any(n, "white lift_home painted ivory")) return new Matter(PaintedWood, 1, 0.8f);
                if (Any(n, "hole shadow gap groove crack")) return new Matter(Wood, 1, 0.4f, 0.3f);
                if (Any(n, "worn drift old weathered crate pallet pole deck plank adze log fire scorched")) return new Matter(Wood, 1, 1.2f, 0.35f);
                if (Any(n, "lacquer ebon polish piano mahogany rosewood hongmu huanghuali veneer")) return new Matter(Wood, 0.9f, 0.9f, 1.35f);
                if (Any(n, "inside pine beech birch bamboo ply board")) return new Matter(Wood, 0.8f, 0.9f, 0.7f);
                return new Matter(Wood);
            }
            if (Starts(n, "metal_ own_mon_metal own_pc_metal"))
            {
                if (Any(n, "heat soot shadow slot grout")) return new Matter(Brushed, 1, 0.5f, 0.5f);
                if (Any(n, "enamel painted lid_1 lid_2 lid_4 lid_8 lid_c anthracite mint rose red green blue white plane_grey heli gutter")) return new Matter(Enamel);
                if (Any(n, "copper bronze brass_old brass_chased samovar cast_iron forged iron wok beast thunder titan patina verdigris teapot pewter ash_tin score")) return new Matter(Hammered, Any(n, "iron wok") ? 0.7f : 1, Any(n, "land deep street") ? 1.2f : 1, Any(n, "iron wok patina verdigris") ? 0.55f : 1);
                if (Any(n, "chrome gold mirror foil silver jewel polish gilt coin ring cutlery bright nickel knife teacup bell")) return new Matter(Polished);
                if (Any(n, "brass")) return new Matter(Polished, 0.8f, 1.6f, 0.86f);
                if (Any(n, "dark black charcoal gunmetal grille wire net chain spring")) return new Matter(Brushed, 0.8f, 0.7f, 0.7f);
                return new Matter(Brushed);
            }
            if (Starts(n, "fabric_ cloth_ jacket_ shoe_ plush_ rope_ mat_ umbrella_ straw_ balloon_ pick_sock pick_wool"))
            {
                if (Any(n, "leather hide goatskin gecko python cuff_l bellows")) return new Matter(Leather, Any(n, "gecko python") ? 0.6f : 1);
                if (Any(n, "plush bear bunny _fur horsehair beard brush_hair ushanka")) return new Matter(Fur, Any(n, "brush_hair beard horsehair") ? 0.6f : 0.75f);
                if (Any(n, "velvet stage_curtain cinema quilted cloak_lining")) return new Matter(Velvet);
                if (Any(n, "fringe tassel cord thread string rope twine tape wick strap webbing lace macrame net fuse sling stitch hem piping trim edge ribbon_e")) return Any(n, "lace net") ? new Matter(Weave, 0.6f, 0.7f) : new Matter(Weave, Any(n, "rope macrame") ? 1.6f : 0.9f, 0.9f);
                if (Any(n, "knit yarn wool sock scarf pouf cardigan crochet")) return new Matter(Knit, Any(n, "crochet sock") ? 0.6f : 0.9f);
                if (Any(n, "rug kovyor carpet tapete bath_mat coir")) return new Matter(Pile, Any(n, "kovyor") ? 0.6f : 1, 1);
                if (Any(n, "towel robe boucle sheep fleece poodle")) return new Matter(Curly, Any(n, "towel robe") ? 0.55f : 1, Any(n, "towel robe") ? 0.8f : 1);
                if (Any(n, "satin silk brocade ribbon jewel wing_ banner fan_ comet swift")) return new Matter(Satin, 1, 1);
                if (Any(n, "felt baize valenki coat top_hat gnome cap_ hat pixie moss magnet")) return new Matter(Felt);
                if (Any(n, "wicker straw sisal raffia reed cane")) return new Matter(Wicker, 0.45f, 0.9f);
                if (Any(n, "paper lantern lid_ tissue")) return new Matter(Paper);
                if (Any(n, "rubber balloon yoga foam rain galosh inflatable lining_pvc umbrella parasol grille_line")) return new Matter(Rubber, 1, 1, 2);
                if (Any(n, "feather hawk")) return new Matter(Fur, 0.5f, 0.6f);
                if (Any(n, "burlap sack canvas linen flax homespun oatmeal hammock rede jute swing deck bag denim webbing cross_stitch tapestry")) return new Matter(Weave, Any(n, "burlap sack jute") ? 1.5f : Any(n, "denim linen_w") ? 0.6f : 0.95f);
                if (Any(n, "sheet pillow duvet curtain sheer shower blouse shirt quilt teatowel gingham chita cotton patch lining")) return new Matter(Weave, 0.5f, 0.75f);
                if (Any(n, "speaker grille mesh")) return new Matter(Weave, 0.8f, 1.1f);
                if (n.StartsWith("mat_")) return new Matter(Pile, 0.7f);
                return new Matter(Weave, 0.8f);
            }
            if (n.StartsWith("leather_") || n.StartsWith("vinyl")) return new Matter(Leather);
            if (n.StartsWith("wicker_")) return new Matter(Wicker);
            if (n.StartsWith("rubber_")) return new Matter(Rubber);
            if (Starts(n, "enamel_")) return new Matter(Enamel);
            if (Starts(n, "glass_ bottle_")) return new Matter(Glass);
            if (n.StartsWith("cork")) return new Matter(Stone, 0.4f, 1, 0.3f);
            if (n.StartsWith("ceramic_"))
            {
                if (Any(n, "granite rock gabbro terracotta brick fireclay clay mortar grout slate inkstone panela bone stone roof t75_egg river gnome beast claw urchin sea_shell plinth stand")) return new Matter(Stone, 0.6f, 0.8f, Any(n, "granite inkstone river") ? 2.5f : 1);
                if (Any(n, "white porcelain plate cup mug tooth pearl milk face famille")) return new Matter(Glaze, 0.8f, 0.55f);      // fine white ware: even, thin, no rough clay at its rim
                return new Matter(Glaze);
            }
            if (Starts(n, "ivory_ shell_ button_ antler")) return new Matter(Glaze, 0.5f, 0.5f, 0.7f);
            if (n.StartsWith("paint_"))
            {
                if (Any(n, "candle wax sugar salt jam tea_ coffee cinnamon toast carrot carp goldfish blossom tulip rose_p rose_r rose_d hydrangea flower plum_b plum_c plum_p plum_w leaf bark sunflower feather quill peony fur fox snow")) return new Matter(Grown);
                if (Any(n, "ink label icon matr eye mouth cheek line decal sticker scale print hole keyhole nail pupil teeth star_ dot")) return new Matter(Enamel, 1, 0.4f, 0.7f);
                if (Any(n, "lacquer khokhloma palekh enamel cobalt porcelain gzhel azulejo tile jug fridge bike ride_ skate crt machine tractor engine uni_ pogo mailbox postbox kettlebell cherry milk turquoise payphone lamp chrome dial cream_dark offwhite park_ sewing boombox keyboard arcade")) return new Matter(Enamel);
                if (Any(n, "gilt gold")) return new Matter(Hammered, 0.5f, 0.8f, 0.9f);
                if (Any(n, "whitewash city_ wall")) return new Matter(PaintedWood, 1.2f, 1.1f, 0.4f);
                return new Matter(PaintedWood);
            }
            if (Starts(n, "paper card_ book_ art_ ink_")) return new Matter(Paper, 1, Starts(n, "ink_ art_") ? 0.6f : 1);
            if (Starts(n, "plastic_ own_")) return Any(n, "vinyl") ? new Matter(Leather, 0.8f, 0.6f, 1.2f) : new Matter(Plastic, 1, 1, Any(n, "black dark rubber grip foot") ? 0.7f : 1);
            if (Starts(n, "food_ fruit_ pastry_ toast wax_ tea_")) return Any(n, "crust bread bun croissant cookie rye bagel baguette pao") ? new Matter(Stone, 0.35f, 0.7f, 1.2f) : new Matter(Grown);
            if (n.StartsWith("plant_flora")) return default; if (Starts(n, "plant_ flower_ leaf_ grow_ pick_")) return Any(n, "bark soil mud drift cone") ? new Matter(Stone, 0.6f) : Any(n, "glass amber quartz obsidian") ? new Matter(Glass) : new Matter(Grown, 1, 0.8f, 0.7f);
            return default;
        }

        static Matter Pictured(string n)
        {
            if (Any(n, "brass bronze metal steel copper pot_enamel goblet candlehold chandelier lantern pan_01 lamp industrial thermos trophy safe")) return new Matter(Hammered, 0.8f, 0.3f, 0.75f);
            if (Any(n, "vase ceramic porcelain bust jug wine_bottle tea_set")) return new Matter(Glaze, 1, 0.3f);
            if (Any(n, "sofa armchair arm_chair pillow ottoman bed blanket")) return new Matter(Weave, 0.6f, 0.35f);
            if (Any(n, "wood table cabinet shelf shelves chair stool drawer commode console bench bookshelf nightstand guitar barrel desk clock frame crate chest")) return new Matter(Wood, 1, 0.25f, 0.7f);
            if (Any(n, "book cardboard")) return new Matter(Paper, 1, 0.4f);
            if (Any(n, "stone concrete rock")) return new Matter(Stone, 1, 0.4f);
            if (Any(n, "television camera boombox radio laptop telephone microwave kettle")) return new Matter(Plastic, 1, 0.3f);
            return default;
        }

        static readonly int MatterId = Shader.PropertyToID("_Matter"), Size = Shader.PropertyToID("_MatterSize"), Depth = Shader.PropertyToID("_MatterDepth"), Gloss = Shader.PropertyToID("_MatterGloss"), Lay = Shader.PropertyToID("_CoverLay"), CoverSize = Shader.PropertyToID("_CoverSize");

        /// <summary>Writes into a painted material what it is made of. True if that changed anything.</summary>
        public static bool Say(Material m) => m != null && Say(m, Of(m.name));
        public static bool Say(Material m, Matter a)
        {
            if (m == null || !m.HasProperty(MatterId)) return false; if (a.id == 0) a = new Matter(0);
            if (Same(m, MatterId, a.id) && Same(m, Size, a.size) && Same(m, Depth, a.depth) && Same(m, Gloss, a.gloss)) return false;
            m.SetFloat(MatterId, a.id); m.SetFloat(Size, a.size); m.SetFloat(Depth, a.depth); m.SetFloat(Gloss, a.gloss); return true;
        }
        static bool Same(Material m, int p, float v) => Mathf.Abs(m.GetFloat(p) - v) < 0.0005f;

        // ------------------------------------------------------------------ walls and floors (Coverings.cs)

        // the covering; its matter; how its boards are laid; how far its first ink stands up from the rest (in metres, below nought: sunk)
        static readonly Dictionary<string, (Matter of, int lay, float rise)> Covers = new Dictionary<string, (Matter, int, float)>
        {
            ["paint"] = (new Matter(Plaster), 0, 0), ["paint_brushed"] = (new Matter(Plaster, 0.8f, 1.5f), 0, 0), ["two_tone"] = (new Matter(Plaster), 0, 0.0008f), ["ombre"] = (new Matter(Plaster), 0, 0), ["wash"] = (new Matter(Plaster, 1.2f, 1.3f), 0, 0),
            ["wainscot"] = (new Matter(PaintedWood), 0, 0.0012f), ["beadboard"] = (new Matter(PaintedWood), 0, 0.0012f),
            ["wood_panel"] = (new Matter(Wood), 4, 0), ["shiplap"] = (new Matter(PaintedWood), 5, 0),
            ["brick"] = (new Matter(Stone), 0, -0.0032f), ["brick_painted"] = (new Matter(Stone, 1, 0.6f, 1.6f), 0, -0.0032f), ["stone"] = (new Matter(Stone, 1.5f, 1.2f), 0, -0.0034f), ["plaster"] = (new Matter(Plaster, 1.3f, 1.8f), 0, 0),
            ["subway"] = (new Matter(Glaze), 0, -0.0018f), ["square_tile"] = (new Matter(Glaze), 0, -0.0018f), ["mosaic"] = (new Matter(Glaze, 0.6f), 0, -0.0014f), ["tile_half"] = (new Matter(Glaze), 0, 0.0014f), ["quilted"] = (new Matter(Velvet), 0, 0),
            ["boards"] = (new Matter(Wood), 0, 0), ["boards_wide"] = (new Matter(Wood), 0, 0), ["herringbone"] = (new Matter(Wood), 1, 0), ["chevron"] = (new Matter(Wood), 2, 0), ["basket"] = (new Matter(Wood), 3, 0),
            ["checker"] = (new Matter(Glaze), 0, 0), ["floor_tiles"] = (new Matter(Glaze), 0, 0), ["hex"] = (new Matter(Glaze, 0.8f), 0, -0.0016f), ["penny"] = (new Matter(Glaze, 0.6f), 0, -0.0014f), ["marble"] = (new Matter(Glaze, 2f, 0.4f, 1.05f), 0, 0),
            ["terrazzo"] = (new Matter(Stone, 0.6f, 0.4f, 5f), 0, 0), ["flags"] = (new Matter(Stone, 1.4f, 1.2f), 0, -0.0034f), ["carpet"] = (new Matter(Pile), 0, 0), ["concrete"] = (new Matter(Stone, 1.6f, 0.6f, 3.5f), 0, 0), ["ceiling"] = (new Matter(Plaster, 1, 0.7f), 0, 0),
        };

        /// <summary>The same for a covering of the builder's, by its id. Any that isn't in the list is a printed paper: its print stands up a hair.</summary>
        public static void Cover(Material m, string id)
        {
            if (m == null || !m.HasProperty(MatterId)) return; var c = Covers.TryGetValue(id ?? "", out var k) ? k : (of: new Matter(Paper, 1.4f, 0.9f), lay: 0, rise: 0.00035f);
            Say(m, c.of); m.SetFloat(Lay, c.lay); var s = m.GetVector(CoverSize); s.w = c.rise; m.SetVector(CoverSize, s);
        }
    }
}
