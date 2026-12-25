using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Together.Build;
using Together.Net;

namespace Together.World
{
    /// <summary>
    /// The land's story (WorkLog/world_2026-12-25/world.html, the lore she said yes to), cut into the wayside shrines a line
    /// or two at each and in no order. Whoever reads one with empty hands has it written down in its place in the Telling, a
    /// page of the help book. Everybody collects their own (telling.json, beside the other things of the game).
    /// </summary>
    public static class Telling
    {
        public sealed class Verse { public int n; public Makers.Maker maker; public string words; }
        static readonly List<Verse> _all = new List<Verse>(); public static IReadOnlyList<Verse> All => _all;
        static readonly (int from, string title)[] Parts = { (1, "The eight"), (16, "What they made"), (24, "The Long Apart"), (31, "Leftover"), (40, "The Mending") };
        // which of a Maker's lines are cut first, when that Maker has fewer shrines than lines
        static readonly Dictionary<Makers.Maker, int[]> First = new Dictionary<Makers.Maker, int[]>
        {
            [Makers.Hoar] = new[] { 33, 35, 6, 16, 42, 11 }, [Makers.Lamp] = new[] { 34, 36, 17, 3, 47, 25, 13 }, [Makers.Rain] = new[] { 38, 18, 7, 43, 26 }, [Makers.Kiln] = new[] { 40, 37, 19, 2, 30, 14 },
            [Makers.Tide] = new[] { 31, 1, 8, 21, 32, 29 }, [Makers.Root] = new[] { 39, 4, 20, 48, 12, 27 }, [Makers.Deep] = new[] { 24, 28, 41, 46, 5, 22 }, [Makers.Wanderer] = new[] { 9, 10, 45, 44, 15, 23 },
        };
        static void V(Makers.Maker m, string words) => _all.Add(new Verse { n = _all.Count + 1, maker = m, words = words });

        static Telling()
        {
            // ---- the eight
            V(Makers.Tide, "In the beginning there was one shore, flat and gray, and nothing on it but eight who could not agree.");
            V(Makers.Kiln, "The Kiln wanted it warm. Hoar wanted it quiet. They argued so long that it made the first thunder, and neither would take the blame.");
            V(Makers.Lamp, "The Lamp said: let it be seen. Rain said: let it be drunk. That was the second quarrel. It is still going on, along the edge of the desert.");
            V(Makers.Root, "The Root did not quarrel. The Root put one acorn in the ground and waited for the rest to finish. By the time they had finished, it was a tree.");
            V(Makers.Deep, "Nobody asked the Deep. The Deep took what was under everybody's feet, and only said so afterward.");
            V(Makers.Hoar, "So it was cut in seven. Hoar took the high part, so there would be one place quiet enough to hear yourself breathe.");
            V(Makers.Rain, "Rain took the low hot part that nobody else could stand, and painted everything in it, and then painted it again.");
            V(Makers.Tide, "Tide would not take a piece. Tide took the edge of everybody else's.");
            V(Makers.Wanderer, "There were eight. Count the shares.");
            V(Makers.Wanderer, "One of them asked for nothing but a place to sit down. By then there was no place left to sit down.");
            V(Makers.Hoar, "It snowed on the night the eighth was sent away. Hoar says that was not on purpose.");
            V(Makers.Root, "The Root would have given up a corner of the Wood. The Root was still thinking of how to say it when the others went home.");
            V(Makers.Lamp, "The Lamp turned its light the other way, so as not to see who was leaving. That was the first night.");
            V(Makers.Kiln, "The Kiln said good riddance and banked the fire. It has smoked on that side of the mountain ever since.");
            V(Makers.Wanderer, "Walk barefoot over all seven shares, and you will know what the wind thinks about doors.");
            // ---- what they made
            V(Makers.Hoar, "Hoar made the Lumi out of new snow, and gave them long ears to hear the mountain think.");
            V(Makers.Lamp, "The Lamp made the Zerda out of sand and blew on them, as you do with glass. That is why they cannot sit still at night.");
            V(Makers.Rain, "Rain made the Ara out of what was left in the paint pots. Nobody told Rain when to stop.");
            V(Makers.Kiln, "The Kiln made the Brasa twice. The first lot turned out to be bread.");
            V(Makers.Root, "The Root made the Cerva slowly. One of them is said to be not quite finished yet, and does not mind.");
            V(Makers.Tide, "Tide made the Lutra on a day when the surf was good. They have never gotten over it.");
            V(Makers.Deep, "The Deep made the Talpa in the dark, by feel. That is why the hands came out so well.");
            V(Makers.Wanderer, "The eighth made nobody, they say. But ask anyone who can never stay home where they get it from.");
            // ---- the Long Apart
            V(Makers.Deep, "Then came the border stones. Eight marks were cut into each of them, and the next day there were seven. Nobody will tell you who had the chisel.");
            V(Makers.Lamp, "The rule of the stones was short: give nothing across, take nothing across. It held so long that people forgot it had ever been made.");
            V(Makers.Rain, "In all that time nobody in the Steam had seen snow. They had a song about it. The song had the color wrong.");
            V(Makers.Root, "A deer stepped over the stones every morning of the Long Apart. Nobody had told the deer.");
            V(Makers.Deep, "The Talpa kept the rule. No Talpa ever crossed a border. They went under.");
            V(Makers.Tide, "The water did not keep the rule either. Things washed up: a red shoe, a bell, a loaf in a tin. People kept them in a drawer and did not say.");
            V(Makers.Kiln, "In Dornhal they baked one loaf too many every day and set it out on the border wall. In the morning it was always gone.");
            // ---- Leftover
            V(Makers.Tide, "Then there were sails, out of the west. No ears to speak of, no tail, no horns, and no Maker. They asked where they might stay, and were shown the gray strip nobody had wanted.");
            V(Makers.Tide, "The oldest song of the Shorefolk is about a shore they left. They know how it goes. They do not know where it was.");
            V(Makers.Hoar, "Ilva of Kello had forty goats and knitted while she walked, so she was always looking down. That is how she came to see a pair of bare feet, blue with cold, on the wrong side of the stones.");
            V(Makers.Lamp, "Tarin of Mirra was following a star to see where it went down. It went down behind the snow. He had not packed for snow.");
            V(Makers.Hoar, "The rule was to give nothing across. She thought about that for as long as it takes to pull off two socks.");
            V(Makers.Lamp, "He came back the next winter with a glass bead, and the winter after that with another. She had eleven of them when she told him he might as well stay.");
            V(Makers.Kiln, "Neither of their lands would have them. So they walked down the middle until they came to the gray strip, and the people with no Maker moved up on the bench.");
            V(Makers.Rain, "After them came an Ara who could not sing, a Brasa who was afraid of fire, and a Talpa who liked the sun. It turned out there were a great many who did not fit.");
            V(Makers.Root, "They called the place Leftover, for a joke. Nobody has thought of a better name, and by now nobody wants one.");
            // ---- the Mending
            V(Makers.Kiln, "The last great quarrel was between two bakers, and there was paint at hand. When both of them had been every color there is, they could not remember what it was about. It has been done that way ever since.");
            V(Makers.Deep, "When the stones no longer counted, the Talpa opened a door in the ground and said: by the way, there is a railroad.");
            V(Makers.Hoar, "Marry the one who keeps your feet warm. Every people in the land will tell you that saying is theirs.");
            V(Makers.Rain, "Go well, and go warm. One half of it comes from the Steam and the other from the snow, and each of them thinks they gave the better half.");
            V(Makers.Wanderer, "When one sock is gone from the wash, do not go looking for it. Somebody had cold feet.");
            V(Makers.Wanderer, "A mark was cut out of every old stone. But a stone does not forget a mark. Look again when the sun is low.");
            V(Makers.Deep, "There is a door underneath everything, with the shapes of eight hands in it. It has had one hand on it, and three, and once, at a wedding, seven.");
            V(Makers.Lamp, "The Lamp says it turns the sun. The Kiln says the Kiln does. Both of them are pulling, and neither will slow down first. That is why the days are so short.");
            V(Makers.Root, "Nothing has been given back to the eighth, not yet. But there is an empty shelf beside every long road, and it is never empty for long.");
        }

        static readonly Dictionary<Makers.Maker, string> Seats = new Dictionary<Makers.Maker, string>
        {
            [Makers.Hoar] = "The chair is empty, and it is warm. Nobody has ever been seen getting up from it.",
            [Makers.Lamp] = "The shadow goes once around the stone in a day. The Zerda say the Dial is right, and that everything else is slow.",
            [Makers.Rain] = "Three falls come down into the Bowl: one for what grows, one for what drinks, and one, says Rain, just for the look of it.",
            [Makers.Kiln] = "When a pot comes out perfect, it is thrown in here. The Kiln only sends back the cracked ones. People have learned to be fond of a crack.",
            [Makers.Tide] = "When the swell is right the caves play the first line of the Shorefolk's oldest song. They were playing it before the Shorefolk came.",
            [Makers.Root] = "This is the one acorn. It has not finished yet. Lay your ear on it: the bees have been told everything, and they are bad at secrets.",
            [Makers.Deep] = "Eight hands are pressed into the stone, no two alike. They are all the same height from the ground.",
        };

        /// <summary>The line cut into a shrine (null for a Seat: those have words of their own).</summary>
        public static Verse Of(Shrines.Shrine s)
        {
            if (s == null || s.seat || s.tree || !First.TryGetValue(s.maker, out var l)) return null; int k = 0; foreach (var o in Shrines.All) { if (o == s) break; if (!o.seat && o.maker == s.maker) k++; } return _all[l[k % l.Length] - 1];
        }
        public static string Words(Shrines.Shrine s) => s == null ? null : s.tree ? "Hang up one sock, for luck in love. Nobody takes one down but whoever hung it." : s.seat ? Seats.TryGetValue(s.maker, out var w) ? w : null : Of(s)?.words;

        /// <summary>What everybody in the land knows, for the minds of companions and of the street's people.</summary>
        public const string Known = "The land's old story, which everybody here knows: eight Makers made it. Seven took a share each (Hoar the snow mountains, the Lamp the desert, Rain the jungle, the Kiln the fire mountain, Tide the coasts and isles, the Root the Great Wood, the Deep all that is underneath) and each made a people. The eighth, the Wanderer, got nothing, and walks as the wind with cold feet. The peoples kept apart behind border stones, the Long Apart, until Ilva, a goat girl from the snow, gave her socks to Tarin, a glassmaker's boy from the desert, whose feet were freezing. They married on the strip nobody had wanted, among the Shorefolk who had come by sea; that is this city, Leftover. So wedding bands are socks, people say \"go well, and go warm\", quarrels are settled with paint, and a sock lost in the wash has gone to the Wanderer. Bring it up only where it fits, in your own words.";

        // ------------------------------------------------------------------ what I have read

        static readonly HashSet<int> _read = new HashSet<int>(); static bool _loaded, _testing; static int _shown = -1; public static int Version { get; private set; }
        static string FilePath => Path.Combine(Application.persistentDataPath, "telling.json"); static bool Kept => !_testing && !NetGame.Headless && !Application.isBatchMode && HouseLayout.SaveEnabled;
        public static void TestFresh() { _testing = _loaded = true; _read.Clear(); _stones.Clear(); Version++; }
        const int SeatBase = 100;
        static void Load()
        {
            if (_loaded) return; _loaded = true; if (!Kept) return;
            try { if (File.Exists(FilePath)) { var o = JObject.Parse(File.ReadAllText(FilePath)); foreach (var n in o["read"] as JArray ?? new JArray()) _read.Add((int)n); foreach (var n in o["stones"] as JArray ?? new JArray()) _stones.Add((int)n); } } catch (Exception e) { Debug.LogWarning("[Telling] couldn't read what was read: " + e.Message); }
        }
        // ---- the eighth mark: one line of it from each border stone gone to in a low sun
        static readonly HashSet<int> _stones = new HashSet<int>(); public const int Strokes = 8;
        /// <summary>How many lines of it I have, and whether I know the whole of it.</summary>
        public static int Lines { get { Load(); return Mathf.Min(Strokes, _stones.Count); } } public static bool Whole => Lines >= Strokes;
        public static bool Traced(int stone) { Load(); return _stones.Contains(stone); }
        /// <summary>The line this stone has, drawn after. False: I had it, or have them all.</summary>
        public static bool Trace(int stone, out int have) { Load(); bool got = !Whole && _stones.Add(stone); have = Lines; if (got) { Version++; Write(); } return got; }
        /// <summary>One line of the mark, -1..1 across and up: the sole of a bare foot in three, and then the toes.</summary>
        public static Vector2[] Stroke(int i)
        {
            Vector2[] Bend(params float[] q) { var c = new List<Vector2>(); int n = q.Length / 2; Vector2 P(int k) { k = Mathf.Clamp(k, 0, n - 1); return new Vector2(q[k * 2], q[k * 2 + 1]); } for (int k = 0; k + 1 < n; k++) for (int s = 0; s < 6; s++) { float t = s / 6f; Vector2 a = P(k - 1), b = P(k), d = P(k + 1), e = P(k + 2); c.Add(0.5f * (2 * b + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t * t * t)); } c.Add(P(n - 1)); return c.ToArray(); }
            Vector2[] Toe(float x, float y, float r) { var c = new Vector2[13]; for (int k = 0; k < 13; k++) c[k] = new Vector2(x + Mathf.Sin(k * 0.5236f) * r * 0.82f, y + Mathf.Cos(k * 0.5236f) * r); return c; }
            switch (i) { case 0: return Bend(-0.27f, -0.62f, -0.17f, -0.86f, 0.02f, -0.94f, 0.20f, -0.85f, 0.28f, -0.62f); case 1: return Bend(-0.27f, -0.55f, -0.17f, -0.28f, -0.12f, 0.02f, -0.30f, 0.25f, -0.34f, 0.42f); case 2: return Bend(0.28f, -0.55f, 0.32f, -0.15f, 0.40f, 0.20f, 0.30f, 0.42f, 0.02f, 0.53f, -0.26f, 0.50f); case 3: return Toe(-0.29f, 0.74f, 0.17f); case 4: return Toe(-0.05f, 0.83f, 0.12f); case 5: return Toe(0.13f, 0.79f, 0.105f); case 6: return Toe(0.28f, 0.70f, 0.09f); default: return Toe(0.40f, 0.57f, 0.08f); }
        }
        static void Write() { if (Kept) try { File.WriteAllText(FilePath, new JObject { ["read"] = new JArray(_read.OrderBy(q => q)), ["stones"] = new JArray(_stones.OrderBy(q => q)) }.ToString()); } catch (Exception e) { Debug.LogWarning("[Telling] couldn't write it down: " + e.Message); } }

        static int Number(Shrines.Shrine s) => s.seat ? SeatBase + Makers.All.ToList().IndexOf(s.maker) : Of(s)?.n ?? 0;
        /// <summary>I have read it. True: for the first time.</summary>
        public static bool Read(Shrines.Shrine s)
        {
            Load(); int n = s == null ? 0 : Number(s); if (n == 0 || !_read.Add(n)) return false; Version++; Write(); return true;
        }
        /// <summary>The lines that are cut somewhere in this land, and how many of them I have.</summary>
        public static (int have, int all) Count() { Load(); var l = Shrines.All.Select(Number).Where(n => n > 0).Distinct().ToList(); return (l.Count(_read.Contains), l.Count); }

        // ------------------------------------------------------------------ the page

        /// <summary>The help book's page of it, made again when there is something new.</summary>
        public static void Keep(UI.HelpBook.Topic page) { Load(); int now = Version * 1000 + Shrines.All.Count; if (page == null || _shown == now) return; _shown = now; page.body = Page(); }
        public static string Page()
        {
            Load(); var sb = new StringBuilder("The land's story is cut into the wayside shrines, a line or two at each, and nobody ever put it in order. Look at a shrine with empty hands and press {k:use}: what it says there is written down here, in its place.\n");
            var there = new HashSet<int>(Shrines.All.Select(Number)); var (have, all) = Count(); if (all == 0) return sb.ToString(); sb.Append($"\nYou have {have} of {all}{(have == all ? ". That is all of it" : "")}.\n");
            for (int p = 0; p < Parts.Length; p++)
            {
                int to = p + 1 < Parts.Length ? Parts[p + 1].from : _all.Count + 1; var l = _all.Where(v => v.n >= Parts[p].from && v.n < to && there.Contains(v.n)).ToList(); if (l.Count == 0) continue; sb.Append($"\n# {Parts[p].title}\n"); int gap = 0;
                void Gap() { if (gap > 0) sb.Append(gap == 1 ? "- . . . (a line you have not read yet)\n" : $"- . . . ({gap} lines you have not read yet)\n"); gap = 0; }
                foreach (var v in l) { if (!_read.Contains(v.n)) { gap++; continue; } Gap(); sb.Append("- " + v.words + "\n"); } Gap();
            }
            var seats = Shrines.All.Where(s => s.seat).ToList(); if (seats.Count > 0) { sb.Append("\n# At the Makers' Seats\n"); int left = 0; foreach (var s in seats) if (_read.Contains(Number(s))) sb.Append($"- {Gifts.Cap(s.name)}: {Words(s)}\n"); else left++; if (left > 0) sb.Append($"- . . . ({left} you have not stood at yet)\n"); }
            if (Lines > 0 || _read.Contains(24) || _read.Contains(45)) sb.Append("\n# The eighth mark\n").Append(Whole ? "- You have all eight lines of the mark that was cut out of the border stones. It is a footprint, of a bare foot. The wind knows you now: you always run a little faster.\n" : $"- One mark was cut out of every border stone. While the sun is low there is a line of it to be seen in the scar, another at each stone: press {{k:use}} at one in that light. You have {Lines} of {Strokes}.\n");
            return sb.ToString();
        }
    }
}
