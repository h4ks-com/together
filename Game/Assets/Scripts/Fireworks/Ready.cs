using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// Shows that are ready to play, each from three boxes (the middle, right and left of it; boxes that aren't placed stand beside the first). Take a Copy of one before
    /// changing anything in it. To be asked for on the main thread.
    /// Paced as a display is: something that opens it, one thing at a time to look at, pauses to breathe, a build, and an end that is a fuller sky and not a brighter one.
    /// </summary>
    public static class Ready
    {
        static List<Show> _all;
        public static IReadOnlyList<Show> All => _all ??= new List<Show> { NewYear(), OverTheLagoon(), QuietGold(), SakuraNight(), UnderTheSea(), DragonOverTheTown(), FirstDate(), GrandFinale(), OneOfEach() };
        public static Show Of(string id) { foreach (var s in All) if (s.id == id) return s; return null; }

        /// <summary>The year that begins at the New Year nearest ahead (on its first days: the one that has just begun).</summary>
        public static int Year => DateTime.Now.AddDays(180).Year;

        /// <summary>Writes a show down: what opens when, and on which side.</summary>
        sealed class Score
        {
            public readonly Show show; int _seed = 1000;
            public Score(string id, string name) { show = new Show { id = "ready-" + id, name = name, made = 0, boxes = new List<BoxOf> { new BoxOf { name = "Middle" }, new BoxOf { name = "Right" }, new BoxOf { name = "Left" } } }; }
            /// <summary>A front of so many boxes, so many meters from one to the next, instead of the three close together.</summary>
            public void Wide(int boxes, float apart) { _wide = boxes / 2; show.boxes.Clear(); for (int i = 0; i < boxes; i++) { int n = (i + 1) / 2 * (i % 2 == 1 ? 1 : -1); show.boxes.Add(new BoxOf { name = i == 0 ? "Middle" : (n > 0 ? "Right " : "Left ") + Mathf.Abs(n), aside = n * apart }); } }
            int _wide = 0; int BoxAt(float side) { if (_wide == 0) return Mathf.Abs(side) < 0.3f ? 0 : side > 0 ? 1 : 2; int n = Mathf.RoundToInt(Mathf.Clamp(side, -1, 1) * _wide); return n == 0 ? 0 : n > 0 ? n * 2 - 1 : -n * 2; }
            Item Put(string kind, float at, float side) { var i = new Item { id = $"{show.id.Substring(6)}{show.items.Count}", kind = kind, at = Mathf.Max(0, at), box = BoxAt(side), seed = _seed += 37 }; show.items.Add(i); return i; }
            /// <summary>One of the game's own pictures, that opens (or, gliding, begins to come out of the one before) in this second.</summary>
            public Item Pic(string frame, float open, float hold, bool glide, float size = 1f, float height = 1f) { var i = Put("picture", glide ? open : open - Kinds.Of("picture").rise, 0); i.frame = frame; i.glide = glide; i.hold = hold; i.size = size; i.height = height; return i; }
            /// <summary>From one end of the front to the other (from: -1 or 1 to begin with), one after another.</summary>
            public void Sweep(string kind, float open, float step, float from, float size, float height, params string[] colors) { int n = _wide * 2 + 1; for (int k = 0; k < n; k++) { float side = from * (1 - 2f * k / (n - 1)); string c = colors.Length == 0 ? "" : colors[k % colors.Length]; if (Kinds.Of(kind).ground) On(kind, open + k * step, side, size, c, height); else Up(kind, open + k * step, side, size, height, c); } }
            /// <summary>Both halves of the front at once, from the middle outward (or from the ends inward).</summary>
            public void Part(string kind, float open, float step, float size, float height, bool outward, params string[] colors) { for (int k = 0; k <= _wide; k++) { int n = outward ? k : _wide - k; float side = (float)n / Mathf.Max(1, _wide); string c = colors.Length == 0 ? "" : colors[k % colors.Length]; foreach (float s in n == 0 ? new[] { 0f } : new[] { -side, side }) { float at = open + k * step + (s > 0 ? 0.12f : 0f); if (Kinds.Of(kind).ground) On(kind, at, s, size, c, height); else Up(kind, at, s, size, height, c); } } }
            static void Paint(Item i, string colors) { if (string.IsNullOrEmpty(colors)) return; var c = colors.Split(' '); i.a = c[0]; if (c.Length > 1) i.b = c[1]; if (c.Length > 2) i.c = c[2]; }
            /// <summary>Something that climbs: "open" is the second in which it opens. side: -1 far left, 1 far right.</summary>
            public Item Up(string kind, float open, float side = 0, float size = 1, float height = 1, string colors = "") { var i = Put(kind, open - Kinds.Of(kind).rise, side); i.lean = Mathf.Abs(side) * (_wide > 0 ? 7f : 24f); i.way = side < 0 ? 270 : 90; i.size = size; i.height = height; Paint(i, colors); return i; }
            /// <summary>The same on both sides, the right a moment after the left.</summary>
            public void Pair(string kind, float open, float side, float size = 1, float height = 1, string colors = "", float after = 0.35f) { Up(kind, open, -side, size, height, colors); Up(kind, open + after, side, size, height, colors); }
            /// <summary>Something that stands on the ground or goes its own road.</summary>
            public Item On(string kind, float at, float side = 0, float size = 1, string colors = "", float height = 1) { var i = Put(kind, at, side); i.size = size; i.height = height; Paint(i, colors); return i; }
            public Item Say(string kind, float open, string words, float hold = 4, float size = 1, string colors = "", float height = 1) { var i = Up(kind, open, 0, size, height, colors); i.words = words; i.hold = hold; return i; }
            /// <summary>Moves single things a little (which one in the list, by how many tenths of a second), so that what comes up and what goes out pass into one another and the light of all
            /// of it never dips and rises again within a second. Worked out by "fire_check.sh ease"; to be done again when something in the show is changed.</summary>
            public Show Eased(string by = "") { foreach (var q in by.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { var p = q.Split(':'); int i = int.Parse(p[0]); if (i < show.items.Count) show.items[i].at = Mathf.Max(0, show.items[i].at + int.Parse(p[1]) * 0.1f); } return show; }
            /// <summary>Small rounds here and there: "count" of them from second a to b, by turns of these kinds and colors.</summary>
            public void Scatter(float a, float b, int count, float size, string[] kinds, string[] colors, float wide = 0.9f, float low = 0.8f, float high = 1.15f) { for (int i = 0; i < count; i++) { float f = i * 0.618034f + 0.21f, g = i * 0.754878f + 0.4f; f -= Mathf.Floor(f); g -= Mathf.Floor(g); Up(kinds[i % kinds.Length], a + (b - a) * i / Mathf.Max(1, count - 1), (f * 2 - 1) * wide, size * (0.9f + 0.2f * g), low + (high - low) * g, colors[i % colors.Length]); } }
        }

        // ------------------------------------------------------------------

        /// <summary>The last minutes of the old year, the count, and midnight on the nought.</summary>
        static Show NewYear()
        {
            var s = new Score("newyear", "New Year"); const float Zero = 78f; s.show.midnight = Zero; string next = Year.ToString(), was = (Year - 1).ToString();
            s.On("fountainrow", 0, 0, 0.9f); s.Up("ring", 8, -0.5f, 0.8f); s.Up("ring", 11, 0.5f, 0.8f, 1, "#FF9AD5 #B48CFF #FFE08A"); s.Up("dahlia", 15.5f); s.Up("palm", 21.5f, -0.6f); s.Up("palm", 24, 0.6f);
            s.Say("words", 31, "GOODBYE " + was, 5, 1, "#BFD0FF #FFC2E2 #FFE9B0"); s.Up("golddust", 41, 0, 0.9f); s.On("clock", 45.5f); s.Pair("willow", 53.5f, 0.85f, 0.75f);
            s.On("countdown", Zero - Kinds.ToZero);
            // midnight
            s.Up("crown", Zero + 2.2f, 0, 1.15f, 1.05f); s.Pair("peony", Zero + 5.2f, 0.9f, 0.7f, 0.9f); s.Say("newyear", Zero + 9.5f, next, 6, 1.1f);
            s.On("fan", Zero + 19); s.Up("rainbow", Zero + 24.5f, 0, 1.1f); s.Up("blossoms", Zero + 29, -0.6f); s.Up("blossoms", Zero + 32.5f, 0.6f); s.Up("heart", Zero + 38); s.On("crossing", Zero + 41); s.Up("goldbranches", Zero + 46.5f, 0, 1.1f); s.Pair("lateheart", Zero + 51.5f, 0.7f, 0.85f);
            s.On("dragon", Zero + 58); s.Up("chrysanthemum", Zero + 64, -0.7f, 0.8f); s.Up("chrysanthemum", Zero + 69, 0.7f, 0.8f, 1, "#8AD8FF #6C7BFF"); s.On("peacock", Zero + 74); s.Up("planet", Zero + 84, 0.55f); s.Up("galaxy", Zero + 91, -0.35f, 0.9f); s.Up("shooting", Zero + 100);
            // the end of it: small ones close together, then gold over everything
            s.On("waterfall", Zero + 106); s.Scatter(Zero + 112, Zero + 128, 20, 0.52f, new[] { "peony", "dahlia", "halves", "chrysanthemum" }, new[] { "", "#7FE0FF #5C7BFF #FFFFFF", "#FFB04A #FF5F86 #FFE9B0", "#9CFF9A #5CC8FF #FFF0B8", "#C79CFF #FF8AD0 #FFE08A" });
            s.On("volcano", Zero + 113, 0, 1.1f); s.Pair("goldtips", Zero + 130.5f, 0.75f, 0.75f); s.Pair("crown", Zero + 135, 0.9f, 0.8f); s.Up("crown", Zero + 138.5f, 0, 1.3f, 1.1f); s.Up("golddust", Zero + 145.5f, 0, 1.1f); return s.Eased("5:-10 12:6 15:-6 18:16 19:-12 54:-4 57:4");
        }

        /// <summary>
        /// Ten minutes for a whole town, from a front of three hundred meters: to be seen from two or three hundred meters off, over water if there is any. A minute and a half of the old year,
        /// the count with a drum on every second, the deepest booms on the nought, and then eight and a half minutes of the new one.
        /// </summary>
        static Show OverTheLagoon()
        {
            var s = new Score("lagoon", "Over the Lagoon"); s.Wide(7, 50f); const float Z = 100f, Far = 0.77f; s.show.midnight = Z; string next = Year.ToString(), was = (Year - 1).ToString();
            const string Ice = "#7FE0FF #5C7BFF #FFFFFF", Fire = "#FF7A5C #FFC85A #FFF2D0", Rose = "#FF8AC0 #C79CFF #FFE9F4", Leaf = "#9CFF9A #5CC8FF #FFF0B8", Gold = "#FFD27A #FF9A4A #FFF2D0", Violet = "#B48CFF #FF8AD0 #FFE08A"; var any = new[] { Ice, Fire, Rose, Leaf, Violet, Gold }; var small = new[] { "peony", "dahlia", "chrysanthemum", "halves" };
            // the last of the old year
            s.On("fountainrow", 0); s.On("fountainrow", 2, -0.66f, 0.8f, Ice); s.On("fountainrow", 3, 0.66f, 0.8f, Rose); s.On("lanterns", 5, 0.33f, 0.9f); s.Pair("ring", 9, 0.5f, 0.9f); s.Up("dahlia", 14, 0, 1.15f); s.Pair("palm", 19, 1f, 1f);
            s.Say("words", 25, "GOODBYE " + was, 5, 1.1f, "#BFD0FF #FFC2E2 #FFE9B0"); s.Pair("willow", 34, 1f, 0.95f, 1, "", 0.6f); s.Up("crossedrings", 38.5f, 0, 1.15f); s.Pair("chrysanthemum", 43, 0.66f, 0.9f, 1, Ice); s.Up("clock", 47, 0, 1.1f); s.Pair("horsetail", 56, 1f, 1f, 1, "", 0.6f);
            s.Pair("comet", 63, 0.66f); s.Say("words", Z - 30, "30 SECONDS", 3, 1f, "#FFE9B0 #FFC2E2 #FFFFFF"); s.Pair("comet", Z - 22, 1f); s.Pair("comet", Z - 19, 0.33f); s.Pair("golddust", Z - 16, 1f, 0.8f, 0.9f); s.On("peacock", Z - 36, -1f, 0.9f, Ice); s.On("peacock", Z - 35, 1f, 0.9f, Rose); s.Scatter(12, 62, 14, 0.5f, small, any, 1f, 0.7f, 1f);
            // the count: a drum on every second, from one side and the other, louder and louder. Each is lit as much sooner as its sound is on its way
            s.On("countdown", Z - Kinds.ToZero, 0, 1.2f); for (int k = 10; k >= 1; k--) s.On("drum", Z - k - Far, k % 2 == 0 ? -0.33f : 0.33f, 0.35f + 0.065f * (10 - k));
            // the moment itself
            s.On("thunder", Z - Far, 0, 1.25f); s.On("thunder", Z - Far - 0.04f, -0.33f, 1f); s.On("thunder", Z - Far - 0.04f, 0.33f, 1f); s.On("thunder", Z + 0.5f, -0.66f, 1.1f); s.On("thunder", Z + 1.1f, 0.66f, 1.1f); s.On("thunder", Z + 1.8f, -1f, 1.2f); s.On("thunder", Z + 2.5f, 1f, 1.2f);
            s.Pair("crown", Z + 1.2f, 0.85f, 1.7f, 0.95f, "", 0.7f); s.Up("crown", Z + 3.8f, 0, 2.5f, 1.05f); s.Part("peacock", Z + 0.6f, 0.7f, 1.1f, 1, true, Gold, Fire, Rose, Ice); s.Scatter(Z + 5, Z + 12.5f, 16, 0.6f, small, any, 1f, 0.75f, 1.2f); s.Part("mine", Z + 7.5f, 0.6f, 1f, 1, true, Gold, Fire, Rose, Ice);
            s.Say("newyear", Z + 14, next, 7, 1.25f); s.Pair("silver", Z + 16.5f, 1f, 1f, 0.95f, "", 0.8f); s.Say("words", Z + 28, "FROHES NEUES JAHR", 6, 1.2f, "#FF6A5C #FFC83C #FFF2D0"); s.Pair("goldtips", Z + 31, 1f, 0.95f, 0.95f, "", 0.8f); s.Part("comet", Z + 23, 0.5f, 1f, 1, true, Gold, Fire); s.On("fountainrow", Z + 24, -0.66f, 1f, Fire); s.On("fountainrow", Z + 25, 0.66f, 1f, Fire);
            // color, from end to end
            s.Sweep("peony", Z + 41, 0.55f, -1, 0.75f, 0.95f, any); s.Sweep("dahlia", Z + 47, 0.55f, 1, 0.75f, 1.1f, any); s.Up("rainbow", Z + 50.5f, 0, 2f, 1.1f); s.Scatter(Z + 56, Z + 118, 34, 0.52f, small, any, 1f, 0.7f, 1.15f); s.On("fountainrow", Z + 44, 0, 1.2f, Rose); s.On("peacock", Z + 60, -1f, 1f, Violet); s.On("peacock", Z + 61, 1f, 1f, Leaf); s.On("volcano", Z + 82, 0, 1.1f, Fire); s.Pair("blossoms", Z + 58.5f, 0.75f, 1.1f, 1, "", 0.8f); s.Part("chrysanthemum", Z + 64, 0.9f, 0.8f, 1, true, Violet, Ice, Rose, Leaf);
            s.On("dragon", Z + 70, 0, 1.25f); s.Pair("spider", Z + 80, 1f, 1f, 0.9f, Fire, 1.2f); s.Pair("lateheart", Z + 88, 1f, 1f, 0.9f, "", 1.5f); s.Pair("nested", Z + 96, 1f, 1f, 1f, "", 1.2f);
            s.On("peacock", Z + 103, -0.66f, 1.1f); s.On("peacock", Z + 104, 0.66f, 1.1f); s.Up("diadem", Z + 104.5f, 0, 1.8f, 1.1f); s.Part("ring", Z + 113, 0.6f, 0.75f, 0.95f, false, Leaf, Rose, Ice, Gold); s.Up("goldbranches", Z + 119, 0, 2f, 1.1f);
            // pictures, each gliding out of the one before, over quiet water
            s.On("candleboats", Z + 122, 0, 1.1f); s.Pic("ready_ship", Z + 129, 5, false, 1.25f, 0.84f); s.Pic("ready_raven", Z + 138, 5, true, 1.3f, 0.84f); s.Pic("ready_glasses", Z + 147, 5, true, 1.15f, 0.84f); s.Pic("ready_heart", Z + 156, 5, true, 1.1f, 0.84f); s.Pic("ready_2027", Z + 165, 7, true, 1.3f, 0.84f);
            s.On("lilies", Z + 130, -1f); s.On("lilies", Z + 131.5f, 1f); s.Pair("willow", Z + 146, 1f, 0.8f, 0.8f, "", 1f); s.On("dancingwater", Z + 153, 1f, 0.9f); s.On("dancingwater", Z + 154, -1f, 0.9f);
            // what lives up there
            s.On("whale", Z + 180, 0, 1.3f); s.On("jellyfish", Z + 188, 0.66f, 1.1f); s.On("jellyfish", Z + 190, -0.66f, 1.1f, Rose); s.Pair("petals", Z + 200, 1f, 1f, 1, "", 1.4f); s.On("phoenix", Z + 212, 0, 1.3f); s.Pair("embers", Z + 221, 1f, 1f, 0.9f, "", 1f); s.Pair("willow", Z + 230, 0.9f, 1f, 1f, "", 1f);
            s.Scatter(Z + 184, Z + 280, 34, 0.5f, small, any, 1f, 0.65f, 1.05f); s.On("fountainrow", Z + 205, 0, 1.2f, Ice); s.On("peacock", Z + 236, -0.66f, 1f, Rose); s.On("peacock", Z + 237, 0.66f, 1f, Violet); s.On("train", Z + 240, 0, 1.25f); s.On("crows", Z + 250, 0, 1.2f); s.Pair("planet", Z + 262, 0.9f, 1.1f, 1.15f, "", 1.5f); s.Up("galaxy", Z + 272, 0, 1.15f, 1.15f);
            // gold
            s.On("volcano", Z + 284, 0, 1.3f); s.On("volcano", Z + 285, -0.66f, 1.1f); s.On("volcano", Z + 286, 0.66f, 1.1f); s.Pair("crown", Z + 293, 1f, 1.2f, 1.05f, "", 0.7f); s.On("waterfall", Z + 299, 0, 1.3f); s.On("waterfall", Z + 300, -1f, 1.1f); s.On("waterfall", Z + 301, 1f, 1.1f);
            s.Up("willow", Z + 306, 0, 2.1f, 1.1f); s.Scatter(Z + 290, Z + 331, 18, 0.55f, new[] { "goldtips", "dahlia", "palm", "chrysanthemum" }, new[] { Gold, Fire, "#FFE09A #FFC070 #FFFFFF" }, 1f, 0.7f, 1.1f); s.Part("palm", Z + 313, 0.9f, 0.85f, 1f, true); s.Pair("goldtips", Z + 322.5f, 0.66f, 1.2f, 1.15f, "", 0.8f); s.Up("golddust", Z + 327, 0, 1.8f, 1.2f);
            // the whole front at play
            s.On("fan", Z + 332, 0, 1.2f); s.On("fan", Z + 333, -1f, 1.1f, Ice); s.On("fan", Z + 334, 1f, 1.1f, Rose); s.Scatter(Z + 338, Z + 378, 62, 0.62f, new[] { "peony", "dahlia", "halves", "chrysanthemum", "ring", "crossette" }, any, 1f, 0.8f, 1.3f);
            s.Up("nested", Z + 345, 0, 1.9f, 1.1f); s.Up("sunset", Z + 355, -0.5f, 1.8f, 1.1f); s.Up("rainbow", Z + 365, 0.5f, 1.9f, 1.1f); s.On("peacock", Z + 350, -0.66f, 1.1f, Leaf); s.On("peacock", Z + 351, 0.66f, 1.1f, Fire); s.On("fountainrow", Z + 368, 0, 1.2f, Violet); s.Pair("heart", Z + 383, 0.66f, 1.2f, 1.05f, "", 0.8f);
            // a breath, before the end of it
            s.Say("words", Z + 392, "MAKE A WISH", 5, 1.1f, "#D9E6FF #FFC2E2 #FFFFFF"); s.On("fireflies", Z + 388, -0.33f); s.On("fireflies", Z + 389, 0.33f); s.Up("shooting", Z + 396, 0, 1.3f, 1.2f); s.Up("shooting", Z + 402, 0.33f, 1.2f, 1.3f);
            // the end: small ones close together over the whole width, thunder that runs from end to end, and then gold over everything
            s.On("volcano", Z + 410, -1f, 1.2f, Ice); s.On("volcano", Z + 411, 1f, 1.2f, Rose); s.On("fountainrow", Z + 412, 0, 1.3f); s.Scatter(Z + 414, Z + 452, 104, 0.55f, new[] { "peony", "dahlia", "crossette", "chrysanthemum", "nested", "halves", "spider" }, any, 1f, 0.75f, 1.4f);
            s.Part("peacock", Z + 415, 0.7f, 1.1f, 1, false, Ice, Rose, Fire, Gold); s.Part("peacock", Z + 434, 0.7f, 1.2f, 1, true, Gold, Rose, Violet, Ice); s.Up("blossoms", Z + 420, 0, 1.9f, 1.1f); s.Sweep("mine", Z + 425, 0.4f, -1, 1.1f, 1, any); s.Up("rainbow", Z + 430, 0, 2.1f, 1.1f); s.Sweep("mine", Z + 434, 0.7f, 1, 1.1f, 1, any); s.Up("goldbranches", Z + 443f, 0, 2.2f, 1.1f); s.Sweep("thunder", Z + 444, 0.5f, -1, 1f, 1); s.Sweep("thunder", Z + 449, 0.45f, 1, 1.1f, 1);
            s.Pair("crown", Z + 454, 1f, 1.8f, 0.95f, "", 0.5f); s.Pair("crown", Z + 457, 0.45f, 2f, 1.1f, "", 0.5f); s.Up("crown", Z + 460.5f, 0, 2.9f, 1.15f); s.Part("thunder", Z + 459f, 0.6f, 1.25f, 1, true); s.Up("silver", Z + 470f, 0, 2.2f, 1.1f); s.Pair("golddust", Z + 474, 0.6f, 1.6f, 1.15f, "", 1f);
            s.Say("newyear", Z + 484, next, 8, 1.2f); return s.Eased("6:-12 9:16 12:-28 13:4 17:6 37:6 60:-24 62:-20 85:-18 95:12 108:16 114:-4 121:14 122:-4 128:4 130:2 132:-8 140:30 145:2 146:2 148:-4 154:14 166:-20 172:-24 176:6 188:-18 204:6 225:-22 228:20 239:-26 253:12 265:10 273:4 311:8 338:10 347:14 357:-6 374:22 392:-6 435:16 437:4 458:-6 462:4 472:-6 495:-28 530:8");
        }

        static Show QuietGold()
        {
            var s = new Score("quietgold", "Quiet Gold"); s.On("fountain", 0, 0, 0.8f); s.Up("golddust", 11, 0, 0.85f); s.Pair("horsetail", 20, 0.6f, 0.8f, 0.95f, "", 2.2f); s.Up("willow", 31, 0, 1.05f); s.On("comet", 38, -1, 0.9f); s.On("comet", 40.5f, 1, 0.9f); s.Up("goldbranches", 46);
            s.On("lanterns", 50, 0, 0.9f); s.Up("palm", 58, -0.5f, 0.9f); s.Up("palm", 62.5f, 0.5f, 0.9f); s.Up("embers", 71); s.On("waterfall", 78, 0, 0.95f); s.Up("crown", 90, -0.6f, 0.85f); s.Up("crown", 95, 0.6f, 0.85f); s.Up("willow", 101.5f, 0, 1.2f, 1.1f); s.Up("golddust", 109.5f, 0, 1.1f); return s.Eased("9:-16");
        }

        static Show SakuraNight()
        {
            const string Pink = "#FFB7D5 #FF86B4 #FFE4EF", Cool = "#E4D4FF #FF9AC8 #FFF0F6", Green = "#C8F0B0 #FFB7D5 #FFF0D0"; var s = new Score("sakuranight", "Sakura Night"); s.On("tree", 0); s.Up("petals", 17, 0, 0.9f); s.Up("peony", 27, -0.6f, 0.8f, 1, Pink); s.Up("peony", 30.5f, 0.6f, 0.8f, 1, Cool); s.Up("flower", 37);
            s.On("butterflies", 43); s.Up("ring", 50, -0.7f, 0.75f, 0.9f, Pink); s.Up("ring", 53.5f, 0.7f, 0.75f, 0.9f, Green); s.Up("blossoms", 60, 0, 1, 1, "#FFB7D5 #FFE4EF #FF86B4"); s.On("fountainrow", 66, 0, 0.85f, "#FFD6E6 #FF9AC4 #FFFFFF"); s.Up("lateheart", 76, 0, 1, 1, "#FFE4EF #D9A6FF #FF6FA8"); s.Up("dandelion", 84, -0.4f, 0.9f); s.On("lilies", 88, 0, 0.9f);
            s.Pair("willow", 98, 0.75f, 0.8f, 0.95f, "#FFC2DC #C86A94", 1.4f); s.Scatter(106, 115, 10, 0.5f, new[] { "peony", "dahlia" }, new[] { Pink, Cool, Green }, 0.8f); s.Up("chrysanthemum", 119, 0, 1.15f, 1.05f, Pink); s.Pair("petals", 124, 0.55f, 0.95f, 1, "", 1.2f); return s.Eased("2:-16 15:12 19:6");
        }

        static Show UnderTheSea()
        {
            const string Sea = "#6FE8E0 #4F7CFF #E0FBFF", Coral = "#FF8A7A #FF5FA8 #FFE0B0"; var s = new Score("underthesea", "Under the Sea"); s.On("ripples", 0); s.On("fish", 8); s.On("lilies", 14, 0, 0.9f); s.On("jellyfish", 24); s.Up("octopus", 38, -0.6f, 0.9f); s.Up("ghost", 44.5f, 0.5f, 0.85f, 1, "#6FE8E0 #6F8CFF #C79CFF"); s.On("whale", 52); s.On("dancingwater", 58);
            s.Up("ring", 72, -0.7f, 0.7f, 0.9f, Sea); s.Up("ring", 75, 0.7f, 0.7f, 0.9f, Coral); s.On("koi", 86); s.On("halfdomes", 96, 0, 1, "#7FE8E0 #6FA8FF #FF9AC8"); s.On("manta", 108); s.Up("silver", 116, 0, 1, 1); s.On("turtle", 124); s.On("fish", 128); s.Up("peony", 134, -0.7f, 0.75f, 1, Sea); s.Up("peony", 138, 0.7f, 0.75f, 1, Coral); s.On("ripples", 143); s.On("candleboats", 146); s.Scatter(147.5f, 156, 9, 0.38f, new[] { "dahlia", "peony", "chrysanthemum" }, new[] { Sea, Coral }, 0.85f); s.On("halfdomes", 161.5f, 0, 1.1f, "#FFD98A #7FE8E0 #6FA8FF"); s.Up("silver", 168.5f, 0, 1.25f, 1.05f); return s.Eased("16:-12 24:2 27:2");
        }

        static Show DragonOverTheTown()
        {
            const string Red = "#FF5A3C #FFC85A #FFE9B0", Jade = "#6FF0A8 #FFD27A #F0FFD8"; var s = new Score("dragon", "Dragon over the Town"); s.On("bonfire", 0); s.On("mine", 4, 0, 0.9f, Red); s.On("mine", 8, 1, 0.8f, Jade); s.On("mine", 11.5f, -1, 0.8f, Jade); s.On("crossing", 15, 0, 1, Red); s.On("dragon", 20); s.Up("willow", 34, -0.8f, 0.8f); s.Up("willow", 39, 0.8f, 0.8f); s.On("candle", 46, 1, 1, Red); s.On("candle", 46.6f, -1, 1, Jade); s.Up("dahlia", 57, 0, 1, 1, Red); s.Up("goldtips", 63, 0, 1, 1, "#FFC870 #6FF0A8 #FF6A4A");
            s.On("wheel", 68, 0, 1.1f); s.On("phoenix", 74); s.Up("spider", 84, -0.7f, 0.85f); s.Up("spider", 87, 0.7f, 0.85f); s.On("crows", 96); s.On("volcano", 104, 0, 1.1f, "#FF5A3C #FFB04A #FFE9A0"); s.Up("palm", 109, -0.8f, 0.75f); s.Up("palm", 113, 0.8f, 0.75f); s.Scatter(116, 128, 11, 0.5f, new[] { "dahlia", "peony", "crossette" }, new[] { Red, Jade, "#FFB04A #FF5F5F #FFF0C0" }); s.Up("goldbranches", 131, 0, 1.1f); s.Pair("crown", 135, 0.85f, 0.85f); s.Up("crown", 137.5f, 0, 1.25f, 1.05f); return s.Eased("2:-12 20:8 21:-10 25:6 27:-6 30:20");
        }

        static Show FirstDate()
        {
            const string Rose = "#FF6F9C #FFB3C8 #FFE9D6", Dusk = "#8C9CFF #D9A6FF #FFE0F0"; var s = new Score("firstdate", "First Date"); s.On("fireflies", 0); s.On("candleboats", 3); s.Up("shooting", 9); s.Up("moon", 19, 0.35f); s.Up("ring", 28, -0.5f, 0.75f, 1, Rose); s.Up("ring", 29.2f, 0.5f, 0.75f, 1, Dusk); s.Up("note", 36); s.Up("flower", 45.5f, -0.35f); s.On("fountain", 50, 0, 0.75f, "#FFC2D8 #FF7FA8 #FFF0F4"); s.Up("smile", 58);
            s.Up("butterfly", 67, 0.35f); s.Up("peony", 75, -0.6f, 0.8f, 1, Dusk); s.Up("peony", 78.5f, 0.6f, 0.8f, 1, Rose); s.Up("doublering", 85, 0, 1, 1, "#FF8AB0 #FFD6A0 #FFFFFF"); s.On("wheel", 87, 0, 0.9f, "#FFC2A0 #FF7FA8 #BFD4FF"); s.Up("lateheart", 95, 0, 1, 1, "#D9D0FF #A08CFF #FF6F9C"); s.Up("petals", 102, 0, 0.9f); s.On("lanterns", 106, 0, 0.9f); s.Up("heart", 116, 0, 1.25f); s.Pair("willow", 122.5f, 0.85f, 0.8f); s.Up("golddust", 129, 0, 1.05f); return s.Eased("7:16 12:14 13:16 18:-16");
        }

        /// <summary>Just the last minute and a bit of a big evening.</summary>
        static Show GrandFinale()
        {
            var any = new[] { "", "#7FE0FF #5C7BFF #FFFFFF", "#FFB04A #FF5F86 #FFE9B0", "#9CFF9A #5CC8FF #FFF0B8", "#C79CFF #FF8AD0 #FFE08A", "#FF7A6B #FFC85A #FFF2D0" }; var s = new Score("grandfinale", "Grand Finale"); s.On("fan", 0); s.On("peacock", 3); s.Up("peony", 7.5f, 0, 1); s.Pair("chrysanthemum", 11.5f, 0.8f, 0.8f); s.Up("rainbow", 16, 0, 1.1f); s.Pair("blossoms", 21, 0.7f, 0.8f); s.Up("nested", 25.5f, 0, 1, 1.05f);
            s.On("fountainrow", 26); s.Scatter(30, 44, 20, 0.4f, new[] { "peony", "dahlia", "halves", "ring", "chrysanthemum" }, any); s.On("volcano", 35, 0, 1.2f); s.Pair("goldtips", 46, 0.75f, 0.8f); s.Up("sunset", 49.5f, 0, 0.95f); s.On("waterfall", 50, 0, 1.1f); s.Scatter(54, 66, 21, 0.42f, new[] { "dahlia", "peony", "crossette", "spider", "nested" }, any, 1f, 0.7f, 1.2f); s.On("fan", 61, 0, 1.1f);
            s.Pair("crown", 68.5f, 0.95f, 0.8f); s.Pair("crown", 70.5f, 0.45f, 0.9f, 1.05f); s.Up("crown", 72.5f, 0, 1.35f, 1.1f); s.Up("golddust", 79.5f, 0, 1.2f, 1.05f); return s.Eased("3:-16 4:-12 8:-8 17:4 30:-8 31:-12 44:6 60:4");
        }

        /// <summary>Every kind there is, one after another, group by group: to see what there is.</summary>
        static Show OneOfEach()
        {
            var s = new Score("test", "Test: one of each"); float at = 0; foreach (var k in Kinds.All) { if (k.picture) continue; var i = s.On(k.id, at); i.hold = 3; at += Mathf.Max(5f, Kinds.Lasts(i) * 0.66f); } return s.Eased("");
        }
    }
}
