using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// What grows and stands on the big land: which tree, bush or rock is at which spot. Worked out from the land itself (its
    /// kind of country, woods, steepness, height, water, roads and towns), the same on every computer and every time, so
    /// nothing of it is sent or saved. The island plants its own (TownPlan). Drawn and made solid by Forest; the grass,
    /// flowers and small things underfoot are Meadow's.
    /// </summary>
    public static class Flora
    {
        /// <summary>One kind of thing that stands on the land.</summary>
        public sealed class Sp
        {
            public string id, stand; /// <summary>Its grown shape's name, if that isn't its own (it has no model of its own then: measured by what stands in for it).</summary>
            public string shape; public float trunk, tall = 4f, wide = 2f; public bool rock, small, giant, lean; public float lo = 0.8f, hi = 1.25f, steep = 0.80f, top = 480f, sink;
            /// <summary>How many of them to a hectare in each kind of country: in the open, and where its woods are thick.</summary>
            public readonly float[] open = new float[BigLand.Kinds], thick = new float[BigLand.Kinds];
            public int index;
            /// <summary>In stands of its own kind: how uneven (0: everywhere alike), and how wide a stand is.</summary>
            public float drift = 0.6f, driftAt = 90f;
        }
        /// <summary>One of them: where its foot is, which way it is turned, how big.</summary>
        public struct Item { public Vector3 at; public byte kind, turn, size, own; /* (own: planted by hand, just this big) */ public float Yaw => turn * (360f / 256f); public float Size(Sp s) => own > 0 ? own / 160f : Mathf.Lerp(s.lo, s.hi, size / 255f); }

        static readonly List<Sp> _all = new List<Sp>(); static readonly int _firA, _firB, _greenA, _greenB;
        public static IReadOnlyList<Sp> All => _all;
        /// <summary>grows: "wood 30 95, farm 1 12": in the open and in the thick, to a hectare.</summary>
        static Sp Add(string id, string stand, string grows, float trunk, Action<Sp> more = null)
        {
            var s = new Sp { id = id, stand = stand, trunk = trunk, index = _all.Count };
            foreach (var part in grows.Split(',')) { var w = part.Trim().Split(' '); int k = (int)Enum.Parse(typeof(BigLand.Kind), w[0]); s.open[k] = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture); s.thick[k] = w.Length > 2 ? float.Parse(w[2], System.Globalization.CultureInfo.InvariantCulture) : s.open[k]; }
            more?.Invoke(s); _all.Add(s); return s;
        }
        static Flora()
        {
            // ---- trees (id, what stands in for it while its model isn't there, how thick it grows, its trunk's half width)
            Add("wild_kapok", "city_pine", "jungle 0.5 3.2", 1.5f, s => { s.giant = true; s.wide = 9; s.tall = 9; });
            Add("wild_greatoak", "street_tree_maple", "wood 0.2 1.0", 1.6f, s => { s.giant = true; s.wide = 8; s.tall = 7; });
            Add("wild_baobab", "street_tree_maple", "savanna 1.4 2.2", 1.5f, s => { s.giant = true; s.wide = 7; s.tall = 8; });
            Add("wild_tor", "", "moor 0.35, farm 0.03", 2.2f, s => { s.rock = true; s.giant = true; s.wide = 6; s.steep = 0.72f; s.sink = 0.4f; });
            Add("wild_hoodoo", "", "canyon 0.7, savanna 0.05", 1.7f, s => { s.rock = true; s.giant = true; s.wide = 6; s.steep = 0.72f; s.lo = 0.55f; s.sink = 0.5f; });
            Add("wild_oak_a", "street_tree_maple", "farm 1.4 45, city 1.2 40, moor 0 6, wood 1 8", 0.42f, s => s.drift = 0.8f);
            Add("wild_oak_b", "street_tree_maple", "farm 0.8 35, city 0.7 30, wood 1 10", 0.5f, s => s.drift = 0.8f);
            Add("wild_hawthorn", "street_tree_maple", "farm 1.6 24, city 1.5 22, moor 0.5 5, isle 0.6 3", 0.16f, s => s.drift = 0.9f);
            Add("wild_poplar", "city_cypress", "farm 0.5 9, city 0.5 9, marsh 0.6 6", 0.26f, s => { s.drift = 1f; s.driftAt = 60; });
            Add("wild_birch", "street_tree_maple", "moor 2.6 48, wood 4 22, frost 0.6 5, marsh 0.6 5", 0.17f, s => s.drift = 0.95f);
            Add("wild_rowan", "street_tree_maple", "moor 1.4 16, wood 0.6 3", 0.14f);
            Add("wild_spruce_a", "city_cypress", "frost 26 95, moor 0.4 6", 0.24f, s => { s.steep = 0.70f; s.top = 430; s.drift = 0.75f; s.driftAt = 140; s.lo = 0.6f; });
            Add("wild_spruce_b", "city_cypress", "frost 12 60", 0.32f, s => { s.steep = 0.74f; s.top = 380; s.drift = 0.75f; s.driftAt = 140; });
            Add("wild_larch_bare", "city_cypress", "frost 4 18", 0.24f, s => { s.steep = 0.72f; s.top = 460; s.drift = 0.95f; });
            Add("wild_juniper", "city_pine", "canyon 3.4 20, savanna 0.6 3", 0.2f, s => { s.steep = 0.72f; s.top = 620; });
            Add("wild_datepalm", "city_palm_a", "dunes 0 85, canyon 0 20, savanna 0 12", 0.2f, s => { s.drift = 0.2f; s.steep = 0.86f; });
            Add("wild_acacia", "city_pine", "savanna 4.5 22", 0.22f, s => s.drift = 0.7f);
            Add("wild_jungle_a", "street_tree_maple", "jungle 24 74", 0.32f, s => { s.steep = 0.7f; s.drift = 0.5f; });
            Add("wild_jungle_b", "street_tree_maple", "jungle 14 46", 0.36f, s => { s.steep = 0.7f; s.drift = 0.7f; });
            Add("wild_treefern", "city_palm_b", "jungle 22 52", 0.16f, s => { s.steep = 0.68f; s.drift = 0.7f; s.driftAt = 40; });
            Add("wild_banana", "city_palm_b", "jungle 9 26", 0.2f, s => { s.drift = 0.95f; s.driftAt = 45; });
            Add("wild_beech_a", "street_tree_maple", "wood 16 66", 0.36f, s => { s.drift = 0.7f; s.driftAt = 150; });
            Add("wild_beech_b", "street_tree_maple", "wood 9 40", 0.44f, s => { s.drift = 0.7f; s.driftAt = 150; });
            Add("wild_scotspine", "city_pine", "wood 5 26, moor 0.5 8", 0.3f, s => { s.drift = 0.98f; s.driftAt = 170; s.steep = 0.74f; });
            Add("wild_willow", "street_tree_maple", "marsh 7 26, farm 0 3", 0.36f, s => s.drift = 0.7f);
            Add("wild_alder", "street_tree_maple", "marsh 10 60", 0.2f, s => s.drift = 0.85f);
            Add("wild_charred", "city_cypress", "fire 7 12", 0.24f, s => { s.drift = 0.9f; s.top = 330; });
            Add("wild_isle_pine", "city_pine", "isle 11 40", 0.2f, s => s.drift = 0.7f);
            // ---- bushes
            Add("wild_hazel", "city_hedge", "wood 5 26, farm 1.2 16, city 1 14", 0f, s => { s.small = true; s.drift = 0.8f; });
            Add("wild_gorse", "city_hedge", "moor 26 26, isle 10 10, farm 0.8 2", 0f, s => { s.small = true; s.drift = 1f; s.driftAt = 55; });
            Add("wild_bramble", "city_hedge", "wood 8 14, farm 2 9, city 2 9", 0f, s => { s.small = true; s.drift = 0.95f; s.driftAt = 40; });
            Add("wild_saguaro", "", "canyon 5, dunes 0.12, savanna 0.4", 0.24f, s => { s.small = true; s.drift = 0.8f; s.steep = 0.84f; });
            Add("wild_pricklypear", "", "canyon 14, savanna 3, dunes 0.4", 0f, s => { s.small = true; s.drift = 0.9f; });
            Add("wild_termites", "", "savanna 2.4", 0.5f, s => { s.small = true; s.rock = true; s.drift = 0.8f; });
            // ---- rocks, logs
            Add("wild_rock_a", "", "farm 1.2, city 1, moor 16, frost 6, wood 7, marsh 1, isle 9", 0f, s => { s.small = true; s.rock = true; s.steep = 0.6f; s.top = 2000; s.lean = true; s.lo = 0.5f; s.hi = 1.5f; s.sink = 0.06f; s.drift = 0.9f; s.driftAt = 50; });
            Add("wild_rock_b", "", "farm 0.6, city 0.5, moor 9, wood 2.5, isle 5", 0.7f, s => { s.small = true; s.rock = true; s.steep = 0.6f; s.top = 2000; s.lean = true; s.sink = 0.1f; s.drift = 0.9f; s.driftAt = 60; });
            Add("wild_rock_c", "", "farm 0.25, city 0.2, moor 4, isle 1.6", 1.2f, s => { s.small = true; s.rock = true; s.steep = 0.62f; s.top = 2000; s.lean = true; s.sink = 0.2f; s.drift = 0.9f; s.driftAt = 80; });
            Add("wild_rock_snow", "", "frost 9", 1.1f, s => { s.small = true; s.rock = true; s.steep = 0.62f; s.top = 2000; s.lean = true; s.sink = 0.2f; s.lo = 0.5f; s.hi = 1.6f; s.drift = 0.8f; });
            Add("wild_ice", "", "frost 1.6", 0.9f, s => { s.small = true; s.rock = true; s.steep = 0.7f; s.top = 2000; s.sink = 0.2f; s.drift = 1f; s.driftAt = 130; });
            Add("wild_rock_red_a", "", "canyon 26, savanna 3, dunes 0.6", 0.8f, s => { s.small = true; s.rock = true; s.steep = 0.6f; s.top = 2000; s.lean = true; s.sink = 0.15f; s.lo = 0.4f; s.hi = 1.4f; s.drift = 0.9f; s.driftAt = 60; });
            Add("wild_rock_red_b", "", "canyon 7, savanna 0.5", 1.6f, s => { s.small = true; s.rock = true; s.steep = 0.62f; s.top = 2000; s.lean = true; s.sink = 0.3f; s.drift = 0.9f; s.driftAt = 80; });
            Add("wild_rock_moss", "", "wood 9, jungle 7, marsh 1", 0.9f, s => { s.small = true; s.rock = true; s.steep = 0.6f; s.top = 2000; s.lean = true; s.sink = 0.2f; s.lo = 0.4f; s.hi = 1.5f; s.drift = 0.85f; });
            Add("wild_basalt", "", "fire 3.2, isle 0.5", 1.7f, s => { s.small = true; s.rock = true; s.steep = 0.66f; s.top = 2000; s.sink = 0.3f; s.lo = 0.5f; s.hi = 1.4f; s.drift = 1f; s.driftAt = 100; });
            Add("wild_lava", "", "fire 16", 1.0f, s => { s.small = true; s.rock = true; s.steep = 0.64f; s.top = 2000; s.lean = true; s.sink = 0.15f; s.lo = 0.5f; s.hi = 1.5f; s.drift = 0.8f; });
            Add("wild_log", "", "wood 3.5 6, jungle 1.5", 0f, s => { s.small = true; s.rock = true; s.steep = 0.88f; s.lean = true; });
            Add("wild_stump", "", "wood 2.5 3, farm 0.1 1.5", 0.4f, s => { s.small = true; s.rock = true; });
            // ---- fruit trees: the orchards of the towns (TownLays), and here and there one that has gone wild. (New sorts go to the end: where
            // the others keep to is worked out from their place in the list.)
            Add("wild_apple", "street_tree_maple", "farm 0.10 1.0, city 0.10 1.0", 0.17f, s => { s.lo = 0.75f; s.hi = 1.1f; });
            Add("wild_pear", "city_cypress", "farm 0.04 0.4", 0.15f, s => { s.lo = 0.8f; s.hi = 1.1f; });
            Add("wild_plum", "street_tree_maple", "farm 0.06 0.6", 0.13f, s => { s.lo = 0.8f; s.hi = 1.1f; });
            Add("wild_cherry", "street_tree_cherry", "farm 0.06 0.8, wood 0.3 1.2", 0.18f, s => { s.lo = 0.8f; s.hi = 1.25f; });
            // ---- the two firs without snow, for below the snow line: never sown by themselves (Try puts them where the snowy ones would stand)
            Add("wild_spruce_c", "wild_spruce_a", "frost 0 0", 0.24f, s => { s.shape = s.id; s.steep = 0.70f; s.top = 430; s.lo = 0.6f; });
            Add("wild_spruce_d", "wild_spruce_b", "frost 0 0", 0.32f, s => { s.shape = s.id; s.steep = 0.74f; s.top = 380; });
            int At(string id) => _all.FindIndex(s => s.id == id); _firA = At("wild_spruce_a"); _firB = At("wild_spruce_b"); _greenA = At("wild_spruce_c"); _greenB = At("wild_spruce_d");
        }

        // ------------------------------------------------------------------ chance, the same everywhere

        static uint Hash(int a, int b, uint c) { unchecked { uint h = (uint)a * 374761393u + (uint)b * 668265263u + c * 2246822519u; h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; h *= 2654435769u; return h ^ (h >> 15); } }
        public static float Rnd(int a, int b, uint c) => (Hash(a, b, c) & 0xffffff) / 16777216f;
        /// <summary>Slow, smooth unevenness, 0 to 1, about even.</summary>
        static float Drift(float x, float z, float wide, uint seed) { float n = 0.5f + 0.5f * BigLand.Noise(x / wide, z / wide, seed) * 1.35f; n = Mathf.Clamp01(n); return n * n * (3 - 2 * n); }

        // ------------------------------------------------------------------ where they stand

        public const float Cell = 64f; public static readonly int Cells = Mathf.RoundToInt(BigLand.Size / Cell);
        const float GiantStep = 32f, TreeStep = 5.8f, SmallStep = 7.4f;
        static Item[][] _cells; static Task _task;
        /// <summary>Every cell is worked out.</summary>
        public static bool Ready => _task != null && _task.IsCompleted && !_task.IsFaulted;
        public static int Count { get; private set; }
        public static float Took { get; private set; }
        /// <summary>Everything placed, on other threads (while the game starts).</summary>
        public static Task Warm()
        {
            if (_task != null || !BigLand.There) return _task;
            Vistas.Look(); return _task = Task.Run(() =>
            {
                BigLand.Warm(); TownLays.Wait(); Vistas.CityThink(); var sw = System.Diagnostics.Stopwatch.StartNew(); var cells = new Item[Cells * Cells][]; int n = 0;
                Parallel.For(0, Cells, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount - 2) }, j => { int m = 0; for (int i = 0; i < Cells; i++) { var c = Place(i, j); cells[j * Cells + i] = c; m += c.Length; } System.Threading.Interlocked.Add(ref n, m); });
                _cells = cells; Count = n; Took = sw.ElapsedMilliseconds; Debug.Log($"[Flora] {n} trees, bushes and rocks stand on the big land, placed in {sw.ElapsedMilliseconds} ms");
            });
        }
        static readonly Item[] None = new Item[0];
        /// <summary>Some cells planted anew (somebody built in the city's gardens: Vistas.City.cs).</summary>
        public static void Again(IEnumerable<(int i, int j)> which) { if (!Ready) return; foreach (var (i, j) in which) if (i >= 0 && j >= 0 && i < Cells && j < Cells) _cells[j * Cells + i] = Place(i, j); }
        /// <summary>What stands in a cell (64 m a side, counted from the land's southwest corner); nothing until it is worked out.</summary>
        public static Item[] In(int i, int j) => !Ready || i < 0 || j < 0 || i >= Cells || j >= Cells ? None : _cells[j * Cells + i];
        public static int CellX(float x) => Mathf.FloorToInt((x - BigLand.X0) / Cell);
        public static int CellZ(float z) => Mathf.FloorToInt((z - BigLand.Z0) / Cell);

        [ThreadStatic] static float[] _w, _d; [ThreadStatic] static List<Item> _list;

        /// <summary>May something stand here? (Its height, how level it is; not in water, on a road, in a town or on the island's own ground.)</summary>
        static bool Free(float x, float z, float room, out float y, out float level)
        {
            y = 0; level = 1; if (BigLand.Own(x, z) > 0.32f) return false; if (Rail.Near(x, z, room + 7.5f)) return false; if (BigLand.InTown(x, z, room) || Shrines.On(x, z, room) || Together.Ships.IslesHarbor.On(x, z, room)) return false;
            if (BigLand.Lined(x, z)) { if (BigLand.RoadOut(x, z) < 1.2f + room || BigLand.TrailOut(x, z) < room - 0.3f || BigLand.RiverOut(x, z) < 0.4f + room * 0.5f || BigLand.UnderBridge(x, z, room)) return false; }
            y = BigLand.At(x, z); if (y < TownPlan.Sea + 1.3f) return false; var lake = BigLand.LakeAt(x, z); if (lake != null && y < lake.y + 0.35f) return false;
            float ex = BigLand.At(x + 1.5f, z) - BigLand.At(x - 1.5f, z), ez = BigLand.At(x, z + 1.5f) - BigLand.At(x, z - 1.5f); level = 3f / Mathf.Sqrt(9f + ex * ex + ez * ez); return true;
        }

        /// <summary>Everything in one cell, by itself (it asks nothing of its neighbors but where their giants are).</summary>
        static Item[] Place(int ci, int cj)
        {
            float x0 = BigLand.X0 + ci * Cell, z0 = BigLand.Z0 + cj * Cell; var list = _list ??= new List<Item>(); list.Clear();
            // (far out at sea, or all the island's: nothing, quickly)
            bool any = false; for (int b = 0; b <= 4 && !any; b++) for (int a = 0; a <= 4 && !any; a++) { float x = x0 + a * Cell / 4, z = z0 + b * Cell / 4; any = BigLand.Own(x, z) < 0.5f && BigLand.Node(Mathf.RoundToInt((x - BigLand.X0) / BigLand.Cell), Mathf.RoundToInt((z - BigLand.Z0) / BigLand.Cell)) > TownPlan.Sea; }
            if (!any && !Vistas.Plants(x0, z0)) return None; if (!any) { Vistas.Plant(list, x0, z0); return list.ToArray(); }
            Layer(list, x0, z0, GiantStep, 0, 71); Layer(list, x0, z0, TreeStep, 1, 137); Layer(list, x0, z0, SmallStep, 2, 211);
            Together.Ships.IslesThings.Plant(list, x0, z0, Cell, id => _all.FindIndex(s => s.id == id));
            // what is planted in a town: its orchards and hedges, the trees between its houses
            foreach (var l in TownLays.All) if (l.Has(x0 + Cell / 2, z0 + Cell / 2, Cell / 2 + 1)) foreach (var t in l.trees)
            {
                if (t.p.x < x0 || t.p.x >= x0 + Cell || t.p.y < z0 || t.p.y >= z0 + Cell) continue; int k = _all.FindIndex(s => s.id == t.id); if (k < 0 || l.LaneOut(t.p.x, t.p.y) < 0.1f || l.Under(t.p.x, t.p.y, 0.3f)) continue; float y = BigLand.At(t.p.x, t.p.y); if (y < l.water + 0.25f || Rail.OnBed(t.p.x, y, t.p.y, 5.5f)) continue;
                list.Add(new Item { at = new Vector3(t.p.x, y - _all[k].sink - 0.05f, t.p.y), kind = (byte)k, turn = (byte)Mathf.RoundToInt(Mathf.Repeat(t.yaw, 360) / 360f * 255f), own = (byte)Mathf.Clamp(Mathf.RoundToInt(t.size * 160f), 1, 255) });
            }
            Vistas.Plant(list, x0, z0); return list.ToArray();
        }
        static int LayerOf(Sp s) => s.giant ? 0 : s.small ? 2 : 1;

        /// <summary>A layer's places in a square: one try to a square of its grid, moved about inside it.</summary>
        static void Layer(List<Item> list, float x0, float z0, float step, int layer, uint seed)
        {
            int i0 = Mathf.CeilToInt((x0 - BigLand.OldX) / step - 1f), i1 = Mathf.FloorToInt((x0 + Cell - BigLand.OldX) / step) + 1, j0 = Mathf.CeilToInt((z0 - BigLand.OldZ) / step - 1f), j1 = Mathf.FloorToInt((z0 + Cell - BigLand.OldZ) / step) + 1;
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                float x = BigLand.OldX + (i + 0.08f + 0.84f * Rnd(i, j, seed)) * step, z = BigLand.OldZ + (j + 0.08f + 0.84f * Rnd(i, j, seed + 1)) * step;
                if (x < x0 || x >= x0 + Cell || z < z0 || z >= z0 + Cell) continue;
                if (Try(layer, i, j, step, seed, x, z, out var it) && Vistas.Stays(it)) list.Add(it);
            }
        }
        static bool Try(int layer, int i, int j, float step, uint seed, float x, float z, out Item it)
        {
            it = default; if (BigLand.Own(x, z) > 0.32f) return false;
            var w = _w ??= new float[BigLand.Kinds]; var d = _d ??= new float[_all.Count]; BigLand.Shares(x, z, w); var cover = BigLand.CoverAt(x, z); float thick = Mathf.Clamp01(cover.y * 1.15f); float sum = 0;
            // (sharper than the ground's own mixing: a kind of country has its own trees up to near its edge)
            float all = 0; for (int q = 0; q < BigLand.Kinds; q++) { w[q] = w[q] * w[q] * w[q]; all += w[q]; } if (all <= 0) return false; for (int q = 0; q < BigLand.Kinds; q++) w[q] /= all;
            // groves in open country: most of it bare, here and there close together
            float grove = Drift(x, z, 210f, 901); { float g = Mathf.Clamp01((grove * 0.62f + Drift(x, z, 68f, 905) * 0.38f - 0.45f) / 0.40f); grove = 0.04f + 3.9f * g * g * (3 - 2 * g); }      // (as many trees as ever, but together, with open land between)
            float glade = thick > 0.25f ? Glade(x, z, w[(int)BigLand.Kind.wood] + w[(int)BigLand.Kind.jungle]) : 1f; if (glade <= 0.002f && layer != 2) return false;
            for (int s = 0; s < _all.Count; s++)
            {
                var sp = _all[s]; if (LayerOf(sp) != layer) { d[s] = 0; continue; } float open = 0, full = 0; for (int q = 0; q < BigLand.Kinds; q++) { open += w[q] * sp.open[q]; full += w[q] * sp.thick[q]; }
                float n = open * (sp.rock ? 1f : grove) * (1 - thick) + full * thick; if (n > 0 && sp.drift > 0) { float r = Drift(x, z, sp.driftAt, 300 + (uint)s * 17); n *= Mathf.Lerp(1f, Mathf.Clamp(r * 5f - 1.4f, 0.03f, 2.6f), sp.drift); }
                if (!sp.rock && glade < 1f) n *= sp.small ? 0.25f + 0.75f * glade : glade; d[s] = n; sum += n;
            }
            float want = sum * step * step / 10000f, roll = Rnd(i, j, seed + 2); if (roll >= want) return false;
            float pick = Rnd(i, j, seed + 3) * sum; int k = -1; for (int s = 0; s < _all.Count; s++) { if (d[s] <= 0) continue; k = s; pick -= d[s]; if (pick <= 0) break; } if (k < 0) return false; var sk = _all[k];
            if (!Free(x, z, layer == 2 ? 0.8f : sk.giant ? 5f : 2.2f, out float y, out float level) || level < sk.steep || y > sk.top * (0.86f + 0.28f * Rnd(i, j, seed + 6))) return false;
            // (woods thin out toward where they stop)
            if (!sk.rock && level < sk.steep + 0.05f && Rnd(i, j, seed + 7) > (level - sk.steep) / 0.05f) return false;
            if (layer == 0) { if (Rnd(i, j, seed + 8) > 0.96f) return false; }
            else if (Crowded(x, z, layer == 1 ? 0.55f : 0.4f)) return false;
            if ((k == _firA || k == _firB) && cover.x < 0.34f + 0.22f * Rnd(i, j, seed + 9)) { k = k == _firA ? _greenA : _greenB; sk = _all[k]; }      // (snow lies on firs only where it lies on the ground)
            it = new Item { at = new Vector3(x, y - sk.sink, z), kind = (byte)k, turn = (byte)(Hash(i, j, seed + 4) & 255), size = (byte)(Hash(i, j, seed + 5) & 255) }; return true;
        }
        /// <summary>In thick woods, here and there, a glade: a round open place some fifteen meters wide, never two alike, where the sun comes down to the ground
        /// (0 in the middle of one, 1 outside).</summary>
        static float Glade(float x, float z, float woods)
        {
            if (woods < 0.35f) return 1f; const float Wide = 140f; int i = Mathf.FloorToInt(x / Wide), j = Mathf.FloorToInt(z / Wide); float gx = (i + 0.14f + 0.72f * Rnd(i, j, 58197)) * Wide - x, gz = (j + 0.14f + 0.72f * Rnd(i, j, 58198)) * Wide - z, far = Mathf.Sqrt(gx * gx + gz * gz); if (far > 22f) return 1f;
            float r = 12f + 5f * Rnd(i, j, 58199) + 3f * BigLand.Noise(x / 9f, z / 9f, 907); float t = Mathf.Clamp01((far - r * 0.86f) / (r * 0.22f)); return t * t * (3 - 2 * t);
        }
        /// <summary>Is a giant's own room here? (Its nearest few squares are looked at, each worked out anew: always the same.)</summary>
        static bool Crowded(float x, float z, float share)
        {
            int ci = Mathf.FloorToInt((x - BigLand.OldX) / GiantStep), cj = Mathf.FloorToInt((z - BigLand.OldZ) / GiantStep); var keepW = _w; var keepD = _d; bool got = false; _w = _w2 ??= new float[BigLand.Kinds]; _d = _d2 ??= new float[_all.Count];
            for (int b = -1; b <= 1 && !got; b++) for (int a = -1; a <= 1 && !got; a++)
            {
                int i = ci + a, j = cj + b; float gx = BigLand.OldX + (i + 0.08f + 0.84f * Rnd(i, j, 71)) * GiantStep, gz = BigLand.OldZ + (j + 0.08f + 0.84f * Rnd(i, j, 72)) * GiantStep; float dx = gx - x, dz = gz - z, d2 = dx * dx + dz * dz;
                if (d2 > 81f) continue; if (Rnd(i, j, 73) > 0.75f) continue; if (Try(0, i, j, GiantStep, 71, gx, gz, out var g)) { float r = _all[g.kind].wide * share; if (d2 < r * r) got = true; }
            }
            _w = keepW; _d = keepD; return got;
        }
        [ThreadStatic] static float[] _w2, _d2;

        /// <summary>Everything standing within a way of a spot (for whoever walks into it, looks for it or talks about it).</summary>
        public static IEnumerable<(Item it, Sp sp)> Near(Vector3 at, float reach)
        {
            if (!Ready) yield break; int i0 = CellX(at.x - reach), i1 = CellX(at.x + reach), j0 = CellZ(at.z - reach), j1 = CellZ(at.z + reach);
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) foreach (var it in In(i, j)) { float dx = it.at.x - at.x, dz = it.at.z - at.z; if (dx * dx + dz * dz <= reach * reach) yield return (it, _all[it.kind]); }
        }
    }
}
