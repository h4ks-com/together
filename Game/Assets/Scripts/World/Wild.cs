using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What can be picked and gathered out in the land, and where each one grows or lies: berries on their bushes, mushrooms
    /// in the woods, shells at the tide line, stones in the mountains. Worked out from the land itself, the same on every
    /// computer (so only what has been picked is ever told or kept: Gather). Which kinds of country a thing belongs to, and
    /// what it keeps to there, is all written in the list below.
    /// </summary>
    public static class Wild
    {
        public enum Where { Ground, Shore, Stream, Afloat, Road }
        /// <summary>One sort of thing: what you have in your hand (item, a catalogue id), what it grows on (look, null: it lies there as it is).</summary>
        public sealed class Sort
        {
            public string item, look, name; public int index, tries; public Where where; public string[] by; public float chance, off = 0.8f, up;
            /// <summary>In-game days until it has grown back (a day is an hour of real time).</summary>
            public float days = 2; public readonly float[] per = new float[BigLand.Kinds]; public float most, drift = 0.8f, wide = 40f, lo = 0.85f, hi = 1.2f; public bool snow, any, shade, steep;
            /// <summary>It grows out of a trunk (a low bough): as big as its tree, at its tree's foot, and in a town's orchard too.</summary>
            public bool limb;
            public bool Lies => look == null;
        }
        /// <summary>One of them in its place. id is the same for everybody.</summary>
        public struct Spot { public int id; public byte sort; public Vector3 at; public float yaw, size; public Sort Sort => _all[sort]; }

        static readonly List<Sort> _all = new List<Sort>(); public static IReadOnlyList<Sort> All => _all;

        /// <summary>grows: "wood 6, farm 1": how many to a hectare where it does well.</summary>
        static Sort On(string item, string look, string name, string grows, float days, Action<Sort> more = null)
        {
            var s = new Sort { item = item, look = look, name = name, days = days, index = _all.Count };
            foreach (var part in grows.Split(',')) { var w = part.Trim().Split(' '); int k = (int)Enum.Parse(typeof(BigLand.Kind), w[0]); s.per[k] = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture); s.most = Mathf.Max(s.most, s.per[k]); }
            more?.Invoke(s); if (s.Lies) { s.lo = s.hi = 1; } s.tries = Mathf.Clamp(Mathf.CeilToInt(s.most * 0.41f * 1.6f), 1, 60); _all.Add(s); return s;
        }
        /// <summary>By something that stands on the land (Flora): on a brambles' edge, under a palm.</summary>
        static Sort By(string item, string look, string name, string plants, float chance, float days, Action<Sort> more = null)
        {
            var s = new Sort { item = item, look = look, name = name, by = plants.Split('|'), chance = chance, days = days, index = _all.Count }; more?.Invoke(s); if (s.Lies) s.lo = s.hi = 1; _all.Add(s); return s;
        }

        static Wild()
        {
            // ---- to eat
            By("food_blackberries", "grow_blackberry", "blackberries", "wild_bramble", 0.45f, 2, s => s.off = 0.95f);
            By("food_hazelnuts", "grow_hazelnut", "hazelnuts", "wild_hazel", 0.40f, 3, s => s.off = 1.1f);
            By("food_sweet_chestnuts", null, "sweet chestnuts", "wild_beech_a|wild_beech_b", 0.07f, 3, s => s.off = 2.4f);
            By("food_juniper_berries", "grow_juniper", "juniper berries", "wild_juniper", 0.35f, 3, s => s.off = 0.9f);
            By("food_prickly_pear", "grow_prickly_pear", "prickly pears", "wild_pricklypear", 0.35f, 2, s => s.off = 0.8f);
            By("food_dates", null, "dates", "wild_datepalm", 0.30f, 2, s => s.off = 1.3f);
            By("food_banana", null, "bananas", "wild_banana", 0.25f, 2, s => s.off = 1.0f);
            By("food_mango", null, "mango", "wild_jungle_a", 0.05f, 2, s => s.off = 2.2f);
            By("food_cocoa_pod", null, "cocoa pod", "wild_jungle_b", 0.06f, 3, s => s.off = 1.4f);
            By("food_coconut", null, "coconut", "wild_treefern", 0.02f, 3, s => s.off = 1.6f);
            By("food_baobab_fruit", null, "baobab fruit", "wild_baobab", 0.8f, 3, s => s.off = 4.5f);
            By("food_honeycomb", null, "wild honeycomb", "wild_greatoak|wild_log|wild_kapok", 0.10f, 4, s => s.off = 2.6f);
            On("food_wild_blueberries", "grow_blueberry", "wild blueberries", "moor 14, frost 1.5, wood 3", 2, s => { s.drift = 1; s.wide = 34; });
            On("food_wild_cranberries", "grow_cranberry", "wild cranberries", "marsh 14, moor 2", 2, s => { s.drift = 1; s.wide = 28; });
            On("food_wild_strawberries", "grow_strawberry", "wild strawberries", "farm 7, city 7, wood 5", 1.5f, s => { s.drift = 1; s.wide = 24; });
            On("food_cloudberries", "grow_cloudberry", "cloudberries", "moor 5, frost 5, marsh 2", 3, s => { s.drift = 1; s.wide = 40; s.any = true; });
            On("food_mushroom", "grow_mushroom", "field mushrooms", "farm 5, city 5, savanna 1", 1, s => { s.drift = 1; s.wide = 18; });
            On("food_chanterelles", "grow_chanterelle", "chanterelles", "wood 9, frost 1", 1.5f, s => { s.drift = 1; s.wide = 20; s.shade = true; });
            On("food_penny_bun", "grow_penny_bun", "penny bun mushrooms", "wood 6, moor 0.6", 1.5f, s => { s.drift = 1; s.wide = 26; s.shade = true; });
            On("food_morels", "grow_morel", "morels", "fire 7, wood 0.6", 2, s => { s.drift = 1; s.wide = 24; });
            On("food_ember_pepper", "grow_ember_pepper", "ember peppers", "fire 5", 2, s => { s.drift = 1; s.wide = 45; });
            On("food_pineapple", "grow_pineapple", "pineapple", "jungle 2.4", 3, s => { s.drift = 1; s.wide = 30; });
            On("food_papaya", null, "papaya", "jungle 1.6", 2, s => s.drift = 0.8f);
            On("food_wild_thyme", "grow_thyme", "wild thyme", "farm 5, moor 3, isle 5, canyon 1", 1, s => { s.drift = 1; s.wide = 22; });
            On("food_wild_sage", "grow_sage", "wild sage", "canyon 8, savanna 4", 1, s => { s.drift = 0.9f; s.wide = 30; });
            On("food_wild_garlic", "grow_wild_garlic", "wild garlic", "wood 9", 1, s => { s.drift = 1; s.wide = 26; s.shade = true; });
            On("food_watercress", "grow_watercress", "watercress", "farm 60, city 50, wood 24, marsh 40", 1, s => { s.where = Where.Afloat; s.drift = 0.7f; s.wide = 30; });
            On("food_samphire", "grow_samphire", "samphire", "city 40, farm 40, marsh 60, isle 40, wood 30, moor 20", 1, s => { s.where = Where.Shore; s.drift = 1; s.wide = 40; });
            On("food_kelp", "grow_kelp", "kelp", "city 40, farm 40, isle 60, wood 40, moor 40, frost 40, dunes 20, fire 20, jungle 20", 1, s => { s.where = Where.Shore; s.drift = 0.9f; s.wide = 34; });
            On("food_cockles", null, "cockles", "city 50, farm 50, isle 40, marsh 60, wood 40, dunes 30, jungle 30", 1, s => { s.where = Where.Shore; s.drift = 0.9f; s.wide = 36; });
            On("food_rock_salt", null, "rock salt", "canyon 2.2, dunes 0.5", 4, s => s.wide = 60);

            // ---- flowers
            On("pick_poppies", "grow_poppies", "poppies", "farm 8, city 6", 1, s => { s.drift = 1; s.wide = 40; });
            On("pick_oxeye", "grow_oxeye", "daisies", "farm 8, city 8, isle 3", 1, s => { s.drift = 1; s.wide = 32; });
            On("pick_bluebells", "grow_bluebells", "bluebells", "wood 12", 1, s => { s.drift = 1; s.wide = 30; });
            On("pick_heather", "grow_heather", "heather", "moor 12", 1, s => { s.drift = 0.9f; s.wide = 26; });
            On("pick_snowbells", "grow_snowbells", "snowbells", "frost 7", 2, s => { s.drift = 1; s.wide = 40; s.snow = true; });
            On("pick_marigolds", "grow_marigolds", "desert marigolds", "canyon 6, savanna 5, dunes 0.8", 1, s => { s.drift = 1; s.wide = 34; });
            On("pick_orchids", "grow_orchids", "orchids", "jungle 7", 2, s => { s.drift = 1; s.wide = 24; });
            On("pick_marsh_iris", "grow_marsh_iris", "marsh irises", "marsh 60, farm 24, city 20, wood 14", 1, s => { s.where = Where.Stream; s.drift = 0.9f; s.wide = 26; });
            On("pick_emberflowers", "grow_emberflowers", "emberflowers", "fire 7", 2, s => { s.drift = 1; s.wide = 30; });
            On("pick_sea_thrift", "grow_sea_thrift", "sea thrift", "isle 16", 1, s => { s.drift = 1; s.wide = 20; });

            // ---- shells and what the sea brings
            const string coast = "city 50, farm 50, isle 50, wood 40, moor 30, marsh 24, dunes 50, savanna 40, jungle 50, canyon 40";
            On("pick_shell_scallop", null, "scallop shell", coast, 1, s => { s.where = Where.Shore; s.drift = 0.7f; });
            On("pick_shell_top", null, "top shells", coast, 1, s => { s.where = Where.Shore; s.drift = 0.7f; });
            On("pick_shell_whelk", null, "whelk shell", "city 18, farm 18, isle 26, wood 18, moor 20, frost 20", 2, s => { s.where = Where.Shore; s.drift = 0.8f; });
            On("pick_shell_cowrie", null, "cowrie", "jungle 40, dunes 34, savanna 20, isle 6", 2, s => { s.where = Where.Shore; s.drift = 0.8f; });
            On("pick_sand_dollar", null, "sand dollar", "city 14, dunes 30, savanna 24, jungle 16", 2, s => { s.where = Where.Shore; s.drift = 0.9f; });
            On("pick_sea_glass", null, "sea glass", "city 30, farm 16, isle 20, wood 14, marsh 8, fire 20", 1, s => { s.where = Where.Shore; s.drift = 0.8f; });
            On("pick_driftwood", null, "driftwood", coast + ", frost 40", 1, s => { s.where = Where.Shore; s.drift = 0.6f; });
            On("pick_amber", null, "amber", "frost 14, moor 12, wood 5", 5, s => { s.where = Where.Shore; s.drift = 1; });

            // ---- stones
            On("pick_pebble", null, "striped pebble", "farm 40, city 40, moor 50, wood 50, frost 40, marsh 10, canyon 40", 2, s => { s.where = Where.Stream; s.drift = 0.7f; });
            By("pick_quartz", null, "quartz", "wild_rock_snow|wild_ice", 0.10f, 6, s => s.off = 1.7f);
            By("pick_geode", null, "geode", "wild_rock_red_a", 0.035f, 6, s => s.off = 1.4f);
            By("pick_obsidian", null, "obsidian", "wild_basalt|wild_lava", 0.07f, 6, s => s.off = 1.9f);
            By("pick_ammonite", null, "ammonite", "wild_rock_a|wild_rock_b", 0.02f, 6, s => s.off = 1.3f);
            On("pick_desert_rose", null, "desert rose", "dunes 1.6", 4, s => s.wide = 70);
            On("pick_lightning_glass", null, "lightning glass", "dunes 0.5", 6, s => s.wide = 120);

            // ---- what animals and trees leave
            By("pick_feather_macaw", null, "macaw feather", "wild_kapok|wild_jungle_b", 0.05f, 3, s => s.off = 2.6f);
            By("pick_feather_owl", null, "owl feather", "wild_beech_b|wild_scotspine|wild_greatoak", 0.025f, 3, s => s.off = 2.4f);
            On("pick_feather_gull", null, "gull feather", "city 10, farm 10, isle 24, wood 10, moor 12, frost 10, dunes 8", 1, s => { s.where = Where.Shore; s.drift = 0.6f; });
            By("pick_antler", null, "shed antler", "wild_beech_a|wild_birch", 0.004f, 6, s => s.off = 3.2f);
            By("pick_pine_cone", null, "pine cone", "wild_scotspine|wild_spruce_a|wild_isle_pine|wild_spruce_c", 0.05f, 1, s => s.off = 1.8f);
            By("pick_acorns", null, "acorns", "wild_oak_a|wild_oak_b|wild_greatoak", 0.10f, 1, s => s.off = 2.8f);
            By("pick_wool", null, "tuft of wool", "wild_gorse|wild_hawthorn", 0.035f, 2, s => { s.off = 0.9f; });

            // ---- (new ones at the end: a sort's number is part of what is written down) for the Makers' shrines; what people lose lies beside the ways
            On("pick_clay", null, "red clay", "fire 5, canyon 5, savanna 1.5", 2, s => { s.drift = 0.8f; s.wide = 44; });
            On("pick_bead", null, "glass bead", "dunes 9, canyon 5, savanna 4, farm 1, city 1", 3, s => { s.where = Where.Road; s.drift = 0; });
            On("pick_watch", null, "stopped watch", "moor 0.10, marsh 0.06, wood 0.03", 6, s => s.drift = 0);
            On("pick_sock", null, "odd sock", "farm 4, moor 5, wood 4, frost 5, marsh 3, savanna 3, canyon 3, dunes 2, jungle 3, fire 2, isle 3, city 3", 3, s => { s.where = Where.Road; s.drift = 0; s.any = true; });
            // ---- from the trees of an orchard: a low bough of each, with fruit on it (new sorts always go here, at the end: what was picked is
            // remembered by a sort's number). off: where the model has its trunk (picks_grow.py, ROOT_Y).
            By("food_apple", "grow_apple", "apple", "wild_apple", 0.62f, 2, s => { s.off = 0.85f; s.limb = true; });
            By("food_pear", "grow_pear", "pear", "wild_pear", 0.62f, 2, s => { s.off = 0.85f; s.limb = true; });
            By("food_plum", "grow_plum", "plums", "wild_plum", 0.62f, 2, s => { s.off = 0.85f; s.limb = true; });
        }

        static readonly Dictionary<string, Sort> _by = new Dictionary<string, Sort>();
        /// <summary>The sort whose picked thing this is (a catalogue id), or null.</summary>
        public static Sort Of(string item)
        {
            if (string.IsNullOrEmpty(item)) return null; if (_by.Count == 0) foreach (var s in _all) _by[s.item] = s; return _by.TryGetValue(item, out var got) ? got : null;
        }
        /// <summary>By what somebody calls it ("some blackberries", "shell").</summary>
        public static Sort Called(string words)
        {
            words = (words ?? "").ToLowerInvariant().Trim(); if (words.Length < 3) return null; Sort best = null; int score = 0;
            foreach (var s in _all)
            {
                int n = 0; if (s.name == words) n = 100; else foreach (var w in words.Split(' ')) { if (w.Length < 3) continue; string stem = w.EndsWith("ies") ? w.Substring(0, w.Length - 3) : w.TrimEnd('s'); if (stem.Length > 2 && s.name.Contains(stem)) n += stem.Length; }
                if (n > score) { score = n; best = s; }
            }
            return best;
        }

        // ------------------------------------------------------------------ where

        /// <summary>Which sorts have their models in this build (told once, by Gather, on the game's own thread).</summary>
        public static bool[] Here;
        static readonly ConcurrentDictionary<int, Spot[]> _cells = new ConcurrentDictionary<int, Spot[]>(); static readonly ConcurrentDictionary<int, bool> _coming = new ConcurrentDictionary<int, bool>();
        static readonly Spot[] None = new Spot[0];
        static bool Go => Here != null && BigLand.There && Flora.Ready && Ground.Field != null && Ground.HasBig;

        /// <summary>What there is in a cell (Flora's: 64 m a side), worked out on another thread: nothing yet the first time it is asked.</summary>
        public static Spot[] In(int i, int j)
        {
            if (!Go || i < 0 || j < 0 || i >= Flora.Cells || j >= Flora.Cells) return None; int k = j * Flora.Cells + i; if (_cells.TryGetValue(k, out var got)) return got;
            if (_coming.TryAdd(k, true)) { var F = Ground.Field; Task.Run(() => { try { _cells[k] = Place(F, i, j); } catch (Exception e) { _cells[k] = None; Debug.LogError("[Wild] " + e); } finally { _coming.TryRemove(k, out _); } }); }
            return None;
        }
        /// <summary>The same, now.</summary>
        public static Spot[] InNow(int i, int j)
        {
            if (!Go || i < 0 || j < 0 || i >= Flora.Cells || j >= Flora.Cells) return None; int k = j * Flora.Cells + i; if (_cells.TryGetValue(k, out var got)) return got; return _cells[k] = Place(Ground.Field, i, j);
        }
        /// <summary>Forgets cells far from where anybody looks.</summary>
        public static void Trim(Vector3 eye)
        {
            if (_cells.Count < 500) return; int ci = Flora.CellX(eye.x), cj = Flora.CellZ(eye.z); foreach (var k in _cells.Keys) if (Mathf.Abs(k % Flora.Cells - ci) > 6 || Mathf.Abs(k / Flora.Cells - cj) > 6) _cells.TryRemove(k, out _);
        }
        /// <summary>The ground was changed or the test wants it again.</summary>
        public static void Forget() => _cells.Clear();

        /// <summary>All of them within a way of a spot.</summary>
        public static IEnumerable<Spot> Near(Vector3 at, float reach)
        {
            int i0 = Flora.CellX(at.x - reach), i1 = Flora.CellX(at.x + reach), j0 = Flora.CellZ(at.z - reach), j1 = Flora.CellZ(at.z + reach);
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) foreach (var s in InNow(i, j)) { float dx = s.at.x - at.x, dz = s.at.z - at.z; if (dx * dx + dz * dz <= reach * reach) yield return s; }
        }

        static float Drift(float x, float z, float wide, uint seed) { float n = Mathf.Clamp01(0.5f + 0.68f * BigLand.Noise(x / wide, z / wide, seed)); return n * n * (3 - 2 * n); }
        static int Id(int cell, int sort, int n) => cell * 128 * 512 + sort * 512 + n;      // (25,600 cells, 128 sorts, 512 of one sort in a cell)

        static Spot[] Place(GroundField F, int ci, int cj)
        {
            float x0 = BigLand.X0 + ci * Flora.Cell, z0 = BigLand.Z0 + cj * Flora.Cell; int cell = BigLand.CellNo(ci, cj); if (cell < 0) return None; var list = new List<Spot>(); var w = new float[BigLand.Kinds];
            var stand = Flora.In(ci, cj); bool wild = false, coast = false;
            for (int b = 0; b <= 4; b++) for (int a = 0; a <= 4; a++) { float x = x0 + a * Flora.Cell / 4, z = z0 + b * Flora.Cell / 4; if (BigLand.Own(x, z) < 0.5f) wild = true; float y = F.At(x, z); if (y > TownPlan.Sea - 3f && y < TownPlan.Sea + 4f) coast = true; }
            foreach (var s in _all)
            {
                if (!Here[s.index]) continue; uint seed = 5000 + (uint)s.index * 31;
                if (s.by != null)
                {
                    for (int k = 0; k < stand.Length && k < 512; k++)
                    {
                        var it = stand[k]; var sp = Flora.All[it.kind]; if (Array.IndexOf(s.by, sp.id) < 0 || Flora.Rnd(cell, k, seed) >= s.chance) continue;
                        if (s.limb)
                        {
                            float big = it.Size(sp), out_ = s.off * big, at = Flora.Rnd(cell, k, seed + 1) * 6.2832f; bool ok = false; float lx = 0, lz = 0; var town = TownLays.At(it.at.x, it.at.z);
                            // (over open ground: not into a wall, across a lane or into a bank)
                            for (int a = 0; a < 8 && !ok; a++) { float t = at + a * 0.7854f; lx = it.at.x + Mathf.Cos(t) * out_; lz = it.at.z + Mathf.Sin(t) * out_; float ex = it.at.x + Mathf.Cos(t) * out_ * 1.8f, ez = it.at.z + Mathf.Sin(t) * out_ * 1.8f; ok = Mathf.Abs(F.At(ex, ez) - it.at.y) < 0.5f && (town == null ? Dry(lx, lz, F.At(lx, lz)) : town.LaneOut(ex, ez) > 0.3f && !town.Under(ex, ez, 0.4f) && !town.Under(lx, lz, 0.4f)); }
                            if (ok) list.Add(new Spot { id = Id(cell, s.index, k), sort = (byte)s.index, at = new Vector3(lx, it.at.y + 0.05f, lz), yaw = Mathf.Atan2(lx - it.at.x, lz - it.at.z) * Mathf.Rad2Deg, size = big });
                            continue;
                        }
                        // (beside it, on the side where the ground is most level, so it is not under a root or in the air)
                        float r = s.off * (sp.giant ? 1f : it.Size(sp)), turn = Flora.Rnd(cell, k, seed + 1) * 6.2832f, bestRise = 9, bx = 0, bz = 0, by = 0;
                        for (int a = 0; a < 5; a++) { float t = turn + a * 1.2566f, x = it.at.x + Mathf.Cos(t) * r, z = it.at.z + Mathf.Sin(t) * r, y = F.At(x, z), rise = Mathf.Abs(y - F.At(it.at.x, it.at.z)); if (rise < bestRise - 0.05f) { bestRise = rise; bx = x; bz = z; by = y; } }
                        if (bestRise > 0.6f * r || !Dry(bx, bz, by)) continue;
                        // (what grows on a bush leans on it: its back to the middle)
                        float yaw = s.Lies ? Flora.Rnd(cell, k, seed + 2) * 360f : Mathf.Atan2(bx - it.at.x, bz - it.at.z) * Mathf.Rad2Deg;
                        list.Add(new Spot { id = Id(cell, s.index, k), sort = (byte)s.index, at = new Vector3(bx, by, bz), yaw = yaw, size = Mathf.Lerp(s.lo, s.hi, Flora.Rnd(cell, k, seed + 3)) });
                    }
                    continue;
                }
                if (s.where == Where.Shore ? !coast : !wild) continue;
                for (int t = 0; t < s.tries; t++)
                {
                    float x = x0 + Flora.Rnd(cell, t, seed) * Flora.Cell, z = z0 + Flora.Rnd(cell, t, seed + 1) * Flora.Cell; BigLand.Shares(x, z, w); float n = 0, all = 0; for (int q = 0; q < BigLand.Kinds; q++) { float c = w[q] * w[q] * w[q]; all += c; n += c * s.per[q]; }
                    if (all <= 0) continue; n /= all; if (s.drift > 0) n *= Mathf.Lerp(1f, Mathf.Clamp(Drift(x, z, s.wide, seed + 7) * 4.6f - 1.6f, 0f, 1.6f), s.drift); if (Flora.Rnd(cell, t, seed + 2) * s.tries >= n * 0.41f) continue;
                    if (!Right(F, s, ref x, ref z, out float y)) continue;
                    list.Add(new Spot { id = Id(cell, s.index, t), sort = (byte)s.index, at = new Vector3(x, y, z), yaw = Flora.Rnd(cell, t, seed + 3) * 360f, size = Mathf.Lerp(s.lo, s.hi, Flora.Rnd(cell, t, seed + 4)) });
                }
            }
            return list.Count == 0 ? None : list.ToArray();
        }

        static bool Dry(float x, float z, float y)
        {
            if (BigLand.Own(x, z) > 0.32f || BigLand.InTown(x, z, 0.5f) || Shrines.On(x, z) || y < TownPlan.Sea + 0.5f || Rail.OnBed(x, y, z, 3.6f)) return false; var lake = BigLand.LakeAt(x, z); if (lake != null && y < lake.y + 0.08f) return false;
            return !BigLand.Lined(x, z) || BigLand.RoadOut(x, z) > 0.4f && BigLand.RiverOut(x, z) > 0.2f && !BigLand.UnderBridge(x, z, 0.5f);
        }
        static float Level(GroundField F, float x, float z) { float ex = F.At(x + 0.5f, z) - F.At(x - 0.5f, z), ez = F.At(x, z + 0.5f) - F.At(x, z - 0.5f); return 1f / Mathf.Sqrt(1f + ex * ex + ez * ez); }

        /// <summary>Is this a spot for it? (It may be moved: down a beach to the tide line, over to the water's edge.)</summary>
        static bool Right(GroundField F, Sort s, ref float x, ref float z, out float y)
        {
            y = F.At(x, z); var lake = BigLand.LakeAt(x, z);
            if (s.where == Where.Shore)
            {
                // on a beach: the sea a little way down an even slope, no wall and no step on the way
                float sea = TownPlan.Sea; if (y < sea + 0.22f || y > sea + 2.2f || lake != null) return false; if (BigLand.Own(x, z) <= 0.32f && !Dry(x, z, sea + 1)) return false;
                for (int a = 0; a < 8; a++)
                {
                    float dx = Mathf.Cos(a * 0.7854f), dz = Mathf.Sin(a * 0.7854f), was = y; bool ok = false; for (int q = 1; q <= 8; q++) { float h = F.At(x + dx * q * 2f, z + dz * q * 2f); if (was - h > 1.0f || h - was > 0.35f) break; was = h; if (h < sea - 0.05f) { ok = true; break; } }
                    if (ok) return Level(F, x, z) > 0.90f;
                }
                return false;
            }
            if (BigLand.Own(x, z) > 0.32f) return false;
            if (s.where == Where.Stream || s.where == Where.Afloat)
            {
                bool lined = BigLand.Lined(x, z); float river = lined ? BigLand.RiverOut(x, z) : 99f; if (lined && (BigLand.RoadOut(x, z) < 0.5f || BigLand.UnderBridge(x, z, 1f)) || BigLand.InTown(x, z, 1f) || Rail.OnBed(x, y, z, 3.6f)) return false;
                if (s.where == Where.Stream) { if (lake != null ? y < lake.y + 0.04f || y > lake.y + 0.5f : river < 0.1f || river > 2.2f) return false; return y > TownPlan.Sea + 0.5f && Level(F, x, z) > 0.8f; }
                // (floating, rooted in the shallows)
                float top; if (lake != null && y < lake.y) top = lake.y; else if (river < 0.3f && BigLand.RiverAt(x, z, out float rs, out _, out _)) top = rs; else return false; if (top - y < 0.05f || top - y > 0.55f || top < TownPlan.Sea + 0.4f) return false; y = top; return true;
            }
            // (lost along a way: on its verge)
            if (s.where == Where.Road) { if (!BigLand.Lined(x, z)) return false; float o = BigLand.RoadOut(x, z); if (o < 0.5f || o > 3.5f) return false; }
            if (!Dry(x, z, y) || BigLand.InTown(x, z, 2f)) return false; if (lake != null && y < lake.y + 0.3f) return false; float level = Level(F, x, z); if (level < (s.steep ? 0.62f : 0.80f)) return false;
            var cover = BigLand.CoverAt(x, z); if (!s.any && s.snow != cover.x > 0.42f) return false; if (s.shade && cover.y < 0.3f) return false;
            // (not in a trunk or a rock)
            foreach (var (it, sp) in Flora.Near(new Vector3(x, y, z), 3f)) { float r = (sp.trunk > 0 ? sp.trunk : sp.rock ? 1f : 0.6f) * it.Size(sp) + 0.25f, dx = it.at.x - x, dz = it.at.z - z; if (dx * dx + dz * dz < r * r) return false; }
            return true;
        }
    }
}
