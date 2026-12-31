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
        public static IReadOnlyList<Show> All => _all ??= new List<Show> { NewYear(), QuietGold(), SakuraNight(), UnderTheSea(), DragonOverTheTown(), FirstDate(), GrandFinale(), OneOfEach() };
        public static Show Of(string id) { foreach (var s in All) if (s.id == id) return s; return null; }

        /// <summary>The year that begins at the New Year nearest ahead (on its first days: the one that has just begun).</summary>
        public static int Year => DateTime.Now.AddDays(180).Year;

        /// <summary>Writes a show down: what opens when, and on which side.</summary>
        sealed class Score
        {
            public readonly Show show; int _seed = 1000;
            public Score(string id, string name) { show = new Show { id = "ready-" + id, name = name, made = 0, boxes = new List<BoxOf> { new BoxOf { name = "Middle" }, new BoxOf { name = "Right" }, new BoxOf { name = "Left" } } }; }
            Item Put(string kind, float at, float side) { var i = new Item { id = $"{show.id.Substring(6)}{show.items.Count}", kind = kind, at = Mathf.Max(0, at), box = Mathf.Abs(side) < 0.3f ? 0 : side > 0 ? 1 : 2, seed = _seed += 37 }; show.items.Add(i); return i; }
            static void Paint(Item i, string colors) { if (string.IsNullOrEmpty(colors)) return; var c = colors.Split(' '); i.a = c[0]; if (c.Length > 1) i.b = c[1]; if (c.Length > 2) i.c = c[2]; }
            /// <summary>Something that climbs: "open" is the second in which it opens. side: -1 far left, 1 far right.</summary>
            public Item Up(string kind, float open, float side = 0, float size = 1, float height = 1, string colors = "") { var i = Put(kind, open - Kinds.Of(kind).rise, side); i.lean = Mathf.Abs(side) * 24f; i.way = side < 0 ? 270 : 90; i.size = size; i.height = height; Paint(i, colors); return i; }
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
