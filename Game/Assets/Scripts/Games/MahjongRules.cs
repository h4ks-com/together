using System.Collections.Generic;
using System.Linq;

namespace Together.Games
{
    /// <summary>
    /// Hong Kong mahjong, the rules on their own (no table, no network): the 144 tiles, what a winning hand is, how
    /// many faan it scores, how far a hand is from winning, and how a player who isn't a person (the table itself, or a
    /// companion's hands) chooses what to throw and what to claim.
    ///
    /// Tiles: 144 of them, numbered 0..143. Kinds 0..41: 0-8 characters 1-9, 9-17 dots 1-9, 18-26 bamboo 1-9,
    /// 27-30 the winds east, south, west, north, 31-33 the red, green and white dragons, 34-37 the flowers 1-4,
    /// 38-41 the seasons 1-4. Tiles 0..135 are four of each of kinds 0..33 (tile / 4), 136..143 the eight bonus tiles.
    /// </summary>
    public static class MahjongRules
    {
        public const int Kinds = 34;          // kinds that make hands (not the flowers and seasons)
        public const int Limit = 13;          // the most faan a hand scores
        public const int MinFaan = 3;         // a hand needs this many to win (Hong Kong's usual)

        public static int Kind(int tile) => tile < 136 ? tile / 4 : 34 + (tile - 136);
        public static bool IsBonus(int tile) => tile >= 136;
        public static bool IsHonour(int kind) => kind >= 27 && kind < 34;
        public static bool IsTerminal(int kind) => kind < 27 && (kind % 9 == 0 || kind % 9 == 8);
        public static bool IsOrphan(int kind) => IsHonour(kind) || IsTerminal(kind);
        public static int Suit(int kind) => kind < 27 ? kind / 9 : -1;
        public static readonly string[] WindNames = { "East", "South", "West", "North" };

        static readonly string[] SuitNames = { "characters", "dots", "bamboo" };
        static readonly string[] Nums = { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };
        static readonly string[] FlowerNames = { "plum", "orchid", "chrysanthemum", "bamboo" };
        static readonly string[] SeasonNames = { "spring", "summer", "autumn", "winter" };
        static readonly string[] Short = { "1C", "2C", "3C", "4C", "5C", "6C", "7C", "8C", "9C", "1D", "2D", "3D", "4D", "5D", "6D", "7D", "8D", "9D",
            "1B", "2B", "3B", "4B", "5B", "6B", "7B", "8B", "9B", "E", "S", "W", "N", "RD", "GD", "WD", "F1", "F2", "F3", "F4", "S1", "S2", "S3", "S4" };

        /// <summary>The mesh's name in the catalogue's set of tiles (mahjong_tiles__char_1 and so on).</summary>
        public static string MeshName(int kind)
        {
            if (kind < 27) return new[] { "char_", "dot_", "bam_" }[kind / 9] + (kind % 9 + 1);
            if (kind < 31) return "wind_" + "eswn"[kind - 27];
            if (kind < 34) return new[] { "dragon_red", "dragon_green", "dragon_white" }[kind - 31];
            if (kind < 38) return "flower_" + (kind - 33);
            return "season_" + (kind - 37);
        }

        /// <summary>A tile's name as people say it: "three of dots", "red dragon", "east wind", "flower 2 (orchid)".</summary>
        public static string Name(int kind)
        {
            if (kind < 27) return $"{Nums[kind % 9]} of {SuitNames[kind / 9]}";
            if (kind < 31) return WindNames[kind - 27].ToLowerInvariant() + " wind";
            if (kind < 34) return new[] { "red dragon", "green dragon", "white dragon" }[kind - 31];
            if (kind < 38) return $"flower {kind - 33} ({FlowerNames[kind - 34]})";
            return $"season {kind - 37} ({SeasonNames[kind - 38]})";
        }

        /// <summary>A short code for a kind ("3D", "RD", "E"), and back: what the AI is shown and says.</summary>
        public static string Code(int kind) => Short[kind];
        public static int FromCode(string s)
        {
            s = (s ?? "").Trim().ToUpperInvariant();
            for (int k = 0; k < Short.Length; k++) if (Short[k] == s) return k;
            // also "3 dots", "red dragon", "east"
            for (int k = 0; k < Short.Length; k++) if (Name(k).ToUpperInvariant() == s) return k;
            if (s == "EAST") return 27; if (s == "SOUTH") return 28; if (s == "WEST") return 29; if (s == "NORTH") return 30;
            if (s.Length >= 2 && char.IsDigit(s[0]))
            {
                int n = s[0] - '1';
                string rest = s.Substring(1).Trim();
                if (rest.StartsWith("C")) return n;
                if (rest.StartsWith("D")) return 9 + n;
                if (rest.StartsWith("B")) return 18 + n;
            }
            return -1;
        }

        // ------------------------------------------------------------------ melds

        public enum MeldType { Chow, Pung, Kong, ConcealedKong }

        public class Meld
        {
            public MeldType type;
            public int kind;              // the lowest kind (a chow's first)
            public List<int> tiles = new List<int>();
            public int from = -1;         // the seat it was claimed from (-1: made from my own hand)
            public bool IsKong => type == MeldType.Kong || type == MeldType.ConcealedKong;
            public bool IsPungLike => type != MeldType.Chow;
            public bool Concealed => type == MeldType.ConcealedKong;
        }

        public static int[] Counts(IEnumerable<int> tiles)
        {
            var c = new int[Kinds];
            foreach (var t in tiles) { int k = Kind(t); if (k < Kinds) c[k]++; }
            return c;
        }

        // ------------------------------------------------------------------ how far from winning

        /// <summary>Shanten: how many tiles a hand is from being ready (0 = ready, waiting on a tile; -1 = complete).
        /// `concealed` counts are what's in the hand; `exposedMelds` sets are already on the table.</summary>
        public static int Shanten(int[] concealed, int exposedMelds)
        {
            var c = (int[])concealed.Clone();
            int best = 8;
            Scan(c, 0, exposedMelds, 0, false, ref best);
            if (exposedMelds == 0)
            {
                // thirteen orphans
                int distinct = 0; bool pair = false;
                for (int k = 0; k < Kinds; k++) if (IsOrphan(k) && c[k] > 0) { distinct++; if (c[k] >= 2) pair = true; }
                best = System.Math.Min(best, 13 - distinct - (pair ? 1 : 0));
            }
            return best;
        }

        static void Scan(int[] c, int i, int m, int t, bool pair, ref int best)
        {
            while (i < Kinds && c[i] == 0) i++;
            if (i >= Kinds)
            {
                int tt = System.Math.Min(t, 4 - m);
                int s = 8 - 2 * m - tt - (pair ? 1 : 0);
                if (s < best) best = s;
                return;
            }
            if (m + t > 4) return;
            bool num = i < 27;
            int r = i % 9;
            if (c[i] >= 3) { c[i] -= 3; Scan(c, i, m + 1, t, pair, ref best); c[i] += 3; }
            if (num && r <= 6 && c[i + 1] > 0 && c[i + 2] > 0) { c[i]--; c[i + 1]--; c[i + 2]--; Scan(c, i, m + 1, t, pair, ref best); c[i]++; c[i + 1]++; c[i + 2]++; }
            if (c[i] >= 2)
            {
                c[i] -= 2;
                if (!pair) Scan(c, i, m, t, true, ref best);
                Scan(c, i, m, t + 1, pair, ref best);
                c[i] += 2;
            }
            if (num && r <= 7 && c[i + 1] > 0) { c[i]--; c[i + 1]--; Scan(c, i, m, t + 1, pair, ref best); c[i]++; c[i + 1]++; }
            if (num && r <= 6 && c[i + 2] > 0) { c[i]--; c[i + 2]--; Scan(c, i, m, t + 1, pair, ref best); c[i]++; c[i + 2]++; }
            c[i]--; Scan(c, i, m, t, pair, ref best); c[i]++;
        }

        /// <summary>The kinds that would complete a ready hand (what it is waiting on).</summary>
        public static List<int> Waits(int[] concealed, int exposedMelds)
        {
            var w = new List<int>();
            for (int k = 0; k < Kinds; k++)
            {
                if (concealed[k] >= 4) continue;
                concealed[k]++;
                if (Complete(concealed, exposedMelds)) w.Add(k);
                concealed[k]--;
            }
            return w;
        }

        public static bool Complete(int[] concealed, int exposedMelds) => Decompose(concealed, exposedMelds).Count > 0 || Orphans13(concealed, exposedMelds);

        static bool Orphans13(int[] c, int exposed)
        {
            if (exposed != 0) return false;
            int n = 0; bool pair = false;
            for (int k = 0; k < Kinds; k++)
            {
                if (c[k] == 0) continue;
                if (!IsOrphan(k)) return false;
                n++;
                if (c[k] == 2) { if (pair) return false; pair = true; }
                else if (c[k] > 2) return false;
            }
            return n == 13 && pair;
        }

        /// <summary>A concealed part split into sets and a pair: each split is (pair kind, list of (kind, isPung)).</summary>
        public static List<(int pair, List<(int kind, bool pung)> sets)> Decompose(int[] concealed, int exposedMelds)
        {
            var all = new List<(int, List<(int, bool)>)>();
            int total = 0;
            for (int k = 0; k < Kinds; k++) total += concealed[k];
            if (total != (4 - exposedMelds) * 3 + 2) return all;
            var c = (int[])concealed.Clone();
            for (int p = 0; p < Kinds; p++)
            {
                if (c[p] < 2) continue;
                c[p] -= 2;
                var sets = new List<(int, bool)>();
                Sets(c, 0, sets, p, all);
                c[p] += 2;
            }
            return all;
        }

        static void Sets(int[] c, int i, List<(int, bool)> sets, int pair, List<(int, List<(int, bool)>)> all)
        {
            while (i < Kinds && c[i] == 0) i++;
            if (i >= Kinds) { all.Add((pair, new List<(int, bool)>(sets))); return; }
            if (c[i] >= 3) { c[i] -= 3; sets.Add((i, true)); Sets(c, i, sets, pair, all); sets.RemoveAt(sets.Count - 1); c[i] += 3; }
            if (i < 27 && i % 9 <= 6 && c[i + 1] > 0 && c[i + 2] > 0)
            {
                c[i]--; c[i + 1]--; c[i + 2]--; sets.Add((i, false));
                Sets(c, i, sets, pair, all);
                sets.RemoveAt(sets.Count - 1); c[i]++; c[i + 1]++; c[i + 2]++;
            }
        }

        // ------------------------------------------------------------------ scoring

        public class WinContext
        {
            public int seatWind;          // 0 east .. 3 north
            public int roundWind;
            public bool selfDrawn, lastTile, kongReplacement, robbedKong, heavenly, earthly;
            public List<int> flowers = new List<int>();      // bonus tiles
        }

        public class Score
        {
            public int faan;
            public List<string> why = new List<string>();
            public override string ToString() => $"{faan} faan ({string.Join(", ", why)})";
        }

        /// <summary>The best score a complete hand can make (null if it isn't complete). `concealed` includes the winning tile.</summary>
        public static Score Faan(int[] concealed, List<Meld> melds, WinContext ctx)
        {
            int exposed = melds.Count;
            Score best = null;
            if (Orphans13(concealed, exposed))
            {
                best = new Score { faan = Limit };
                best.why.Add("thirteen orphans");
            }
            foreach (var (pair, sets) in Decompose(concealed, exposed))
            {
                var all = new List<(int kind, bool pung, bool concealedSet)>();
                foreach (var m in melds) all.Add((m.kind, m.IsPungLike, m.Concealed));
                foreach (var s in sets) all.Add((s.kind, s.pung, true));
                var sc = ScoreOne(pair, all, melds, concealed, ctx);
                if (best == null || sc.faan > best.faan) best = sc;
            }
            if (best == null) return null;
            // bonuses that go with any shape
            if (best.faan < Limit)
            {
                if (ctx.heavenly) { best.faan = Limit; best.why.Add("heavenly hand"); }
                else if (ctx.earthly) { best.faan = Limit; best.why.Add("earthly hand"); }
            }
            if (best.faan > Limit) best.faan = Limit;
            return best;
        }

        static Score ScoreOne(int pair, List<(int kind, bool pung, bool concealedSet)> sets, List<Meld> melds, int[] concealed, WinContext ctx)
        {
            var s = new Score();
            void Add(int f, string w) { s.faan += f; s.why.Add(w); }
            bool allConcealed = melds.All(m => m.Concealed);
            var kinds = sets.Select(x => x.kind).Append(pair).ToList();
            var suits = new HashSet<int>(kinds.Where(k => k < 27).Select(Suit));
            bool honours = kinds.Any(IsHonour);
            int kongs = melds.Count(m => m.IsKong);

            // the limit hands
            int dragonPungs = sets.Count(x => x.pung && x.kind >= 31 && x.kind <= 33);
            int windPungs = sets.Count(x => x.pung && x.kind >= 27 && x.kind <= 30);
            bool dragonPair = pair >= 31 && pair <= 33, windPair = pair >= 27 && pair <= 30;
            if (windPungs == 4) { Add(Limit, "great four winds"); return s; }
            if (kongs == 4) { Add(Limit, "all kongs"); return s; }
            if (kinds.All(IsHonour)) { Add(Limit, "all honours"); return s; }
            if (kinds.All(IsTerminal)) { Add(Limit, "all terminals"); return s; }
            if (allConcealed && sets.All(x => x.pung) && ctx.selfDrawn) { Add(Limit, "four concealed pungs"); return s; }
            if (melds.Count == 0 && suits.Count == 1 && !honours && NineGates(concealed)) { Add(Limit, "nine gates"); return s; }
            if (dragonPungs == 3) { Add(8, "great three dragons"); }
            else if (dragonPungs == 2 && dragonPair) { Add(5, "small three dragons"); }
            else for (int k = 31; k <= 33; k++) if (sets.Any(x => x.pung && x.kind == k)) Add(1, Name(k) + " pung");
            if (windPungs == 3 && windPair) Add(10, "small four winds");
            else
            {
                if (sets.Any(x => x.pung && x.kind == 27 + ctx.seatWind)) Add(1, "seat wind");
                if (sets.Any(x => x.pung && x.kind == 27 + ctx.roundWind)) Add(1, "round wind");
            }

            // the shape
            if (sets.All(x => x.pung)) Add(3, "all pungs");
            else if (sets.All(x => !x.pung) && !honours) Add(1, "all chows");
            if (suits.Count == 1 && !honours) Add(7, "pure one suit");
            else if (suits.Count == 1 && honours) Add(3, "mixed one suit");
            if (kinds.All(IsOrphan) && honours) Add(1, "mixed terminals");

            // how it was won
            if (ctx.selfDrawn) Add(1, "self-drawn");
            if (allConcealed) Add(1, "concealed hand");
            if (ctx.kongReplacement) Add(1, "won on a kong's replacement tile");
            if (ctx.robbedKong) Add(1, "robbing a kong");
            if (ctx.lastTile) Add(1, "the last tile");

            // flowers and seasons
            if (ctx.flowers.Count == 0) Add(1, "no flowers");
            else
            {
                var fk = ctx.flowers.Select(Kind).ToList();
                bool allFlowers = Enumerable.Range(34, 4).All(fk.Contains), allSeasons = Enumerable.Range(38, 4).All(fk.Contains);
                if (allFlowers) Add(2, "all four flowers");
                else if (fk.Contains(34 + ctx.seatWind)) Add(1, "own flower");
                if (allSeasons) Add(2, "all four seasons");
                else if (fk.Contains(38 + ctx.seatWind)) Add(1, "own season");
            }
            return s;
        }

        static bool NineGates(int[] c)
        {
            int suit = -1;
            for (int k = 0; k < 27; k++) if (c[k] > 0) { suit = k / 9; break; }
            if (suit < 0) return false;
            int[] need = { 3, 1, 1, 1, 1, 1, 1, 1, 3 };
            int extra = 0;
            for (int r = 0; r < 9; r++)
            {
                int n = c[suit * 9 + r];
                if (n < need[r]) return false;
                extra += n - need[r];
            }
            return extra == 1;
        }

        /// <summary>What a hand of this many faan is worth in points.</summary>
        public static int Points(int faan)
        {
            int[] table = { 1, 2, 4, 8, 16, 24, 32, 48, 64, 96, 128, 192, 192, 256 };
            return table[System.Math.Max(0, System.Math.Min(faan, Limit))];
        }

        // ------------------------------------------------------------------ choosing, for players who aren't people

        /// <summary>Which tile to throw from a hand of 3n+2: the one that leaves it closest to winning, and of those the
        /// one that leaves the most tiles to draw that help; lone honours and terminals go first.</summary>
        public static int ChooseDiscard(List<int> hand, int exposedMelds, int[] seen, int seatWind, int roundWind)
        {
            var c = Counts(hand);
            int bestTile = hand[hand.Count - 1];
            int bestSh = 99; float bestScore = float.MinValue;
            var tried = new HashSet<int>();
            foreach (var t in hand)
            {
                int k = Kind(t);
                if (k >= Kinds || !tried.Add(k)) continue;
                c[k]--;
                int sh = Shanten(c, exposedMelds);
                float score = 0;
                if (sh <= bestSh + 0)
                {
                    // how many tiles could come that help
                    int good = 0;
                    for (int x = 0; x < Kinds; x++)
                    {
                        int left = 4 - c[x] - (seen != null ? seen[x] : 0);
                        if (left <= 0) continue;
                        c[x]++;
                        if (Shanten(c, exposedMelds) < sh) good += left;
                        c[x]--;
                    }
                    score = good;
                    // keep honours that score (dragons, my wind, the round's wind) a little longer
                    if (k >= 31 || k == 27 + seatWind || k == 27 + roundWind) score -= c[k] >= 1 ? 3f : 0.5f;
                    if (IsOrphan(k) && c[k] == 0) score += 0.5f;      // a lone one goes first
                }
                c[k]++;
                if (sh < bestSh || (sh == bestSh && score > bestScore)) { bestSh = sh; bestScore = score; bestTile = t; }
            }
            return bestTile;
        }

        /// <summary>Would a player take this discard for a pung (or kong): only if it brings the hand closer to winning,
        /// or it's a pung that scores (a dragon, their wind, the round's).</summary>
        public static bool WantsPung(List<int> hand, int exposedMelds, int kind, int seatWind, int roundWind)
        {
            var c = Counts(hand);
            if (c[kind] < 2) return false;
            if (kind >= 31 || kind == 27 + seatWind || kind == 27 + roundWind) return true;
            int before = Shanten(c, exposedMelds);
            c[kind] -= 2;
            // after the pung, a tile still has to be thrown: the best it can be
            int after = 99;
            for (int x = 0; x < Kinds; x++) if (c[x] > 0) { c[x]--; after = System.Math.Min(after, Shanten(c, exposedMelds + 1)); c[x]++; }
            return after < before;
        }

        /// <summary>The chow worth making with this discard, if any (the two tiles from the hand), or null.</summary>
        public static int[] WantsChow(List<int> hand, int exposedMelds, int kind)
        {
            if (kind >= 27) return null;
            var c = Counts(hand);
            int before = Shanten(c, exposedMelds);
            int[] best = null; int bestAfter = before;
            foreach (var (a, b) in ChowOptions(hand, kind))
            {
                int ka = Kind(a), kb = Kind(b);
                c[ka]--; c[kb]--;
                int after = 99;
                for (int x = 0; x < Kinds; x++) if (c[x] > 0) { c[x]--; after = System.Math.Min(after, Shanten(c, exposedMelds + 1)); c[x]++; }
                c[ka]++; c[kb]++;
                if (after < bestAfter) { bestAfter = after; best = new[] { a, b }; }
            }
            return best;
        }

        /// <summary>Every chow a hand can make with this discard: the two tiles it would put with it.</summary>
        public static List<(int a, int b)> ChowOptions(List<int> hand, int kind)
        {
            var list = new List<(int, int)>();
            if (kind >= 27) return list;
            int r = kind % 9;
            int Find(int k, int not = -1) { foreach (var t in hand) if (Kind(t) == k && t != not) return t; return -1; }
            void Try(int k1, int k2)
            {
                if (k1 / 9 != kind / 9 || k2 / 9 != kind / 9 || k1 < 0 || k2 < 0) return;
                int a = Find(k1), b = Find(k2, a);
                if (a >= 0 && b >= 0) list.Add((a, b));
            }
            if (r >= 2) Try(kind - 2, kind - 1);
            if (r >= 1 && r <= 7) Try(kind - 1, kind + 1);
            if (r <= 6) Try(kind + 1, kind + 2);
            return list;
        }
    }
}
