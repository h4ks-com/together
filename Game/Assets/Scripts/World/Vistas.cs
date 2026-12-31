using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The great sights along the coast line: the arch and the stones in the sea of the fire coast, lava that meets the water, falls of ice
    /// and of water, a lone lighthouse, groves, old walls. What stands where is in Resources/Vistas/places.json (Art/vistas/place.py reckons
    /// it out, clear of rails, roads, boats and towns); the shapes beside it are made by the scripts in Art/vistas. Everything takes its
    /// height from the land as it is. Here: the places, and the rule by which woods stand open where there is something to see
    /// (Vistas.Show.cs draws it all). With On at false the land is what it was before.
    /// </summary>
    public static partial class Vistas
    {
        /// <summary>The one switch (also: -tg-novistas when the game is started). It counts from the start of the game: woods are planted once.</summary>
        public static bool On = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-novistas") < 0;

        public sealed class Thing { public string model, flow; public float x, z, turn, size, sink, y = float.NaN; public float[] bar; public float bare, sway; }
        public sealed class Steam { public Vector3 at; public float high, wide, much, glow; public int n; }
        public sealed class Lamp { public Vector3 at; public float range, power, halo; public Color color; public bool always; }
        /// <summary>A small sailing boat that goes round and round, very slowly, on a long loop of its own: a half length, b half width, one round in that many minutes.</summary>
        public sealed class Boat { public string model; public float x, z, a, b, turn, minutes, phase, size; }
        sealed class Open { public Vector2 a, b; public float ra, rb, keep, soft; public bool low; }
        struct Tree { public int kind; public float x, z, turn, size; }
        public static readonly List<Thing> Things = new List<Thing>(); public static readonly List<Steam> Steams = new List<Steam>(); public static readonly List<Lamp> Lamps = new List<Lamp>(); public static readonly List<Boat> Boats = new List<Boat>();
        static readonly Dictionary<int, List<Open>> _open = new Dictionary<int, List<Open>>(); static readonly Dictionary<int, List<Tree>> _trees = new Dictionary<int, List<Tree>>(); static readonly Dictionary<int, List<(float x, float z, float r)>> _bare = new Dictionary<int, List<(float, float, float)>>();
        public static bool There { get; private set; }

        const float Sq = 64f; static int Key(int i, int j) => i * 4096 + j; static int I(float x) => Mathf.FloorToInt((x - BigLand.X0) / Sq); static int J(float z) => Mathf.FloorToInt((z - BigLand.Z0) / Sq);
        static void Lay<T>(Dictionary<int, List<T>> into, T what, float x0, float z0, float x1, float z1) { for (int i = I(x0); i <= I(x1); i++) for (int j = J(z0); j <= J(z1); j++) { if (!into.TryGetValue(Key(i, j), out var l)) into[Key(i, j)] = l = new List<T>(); l.Add(what); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Read()
        {
            if (!On || There) return; var ta = Resources.Load<TextAsset>("Vistas/places"); if (ta == null) return;
            try
            {
                float F(JToken t, float or = 0) => t == null ? or : (float)t;
                foreach (var s in JObject.Parse(ta.text).Properties())
                {
                    var o = (JObject)s.Value; IEnumerable<JToken> All(string n) => o[n] as JArray ?? new JArray();
                    foreach (var t in All("things"))
                    {
                        var q = new Thing { model = (string)t["model"], flow = (string)t["flow"], x = F(t["x"]), z = F(t["z"]), turn = F(t["turn"]), size = F(t["size"], 1), sink = F(t["sink"]), y = F(t["y"], float.NaN), bar = t["bar"]?.ToObject<float[]>(), bare = F(t["bare"]), sway = F(t["sway"]) }; Things.Add(q);
                        if (q.bare > 0) Lay(_bare, (q.x, q.z, q.bare), q.x - q.bare - 8, q.z - q.bare - 8, q.x + q.bare + 8, q.z + q.bare + 8);
                    }
                    foreach (var t in All("steams")) Steams.Add(new Steam { at = new Vector3(F(t["x"]), F(t["y"]), F(t["z"])), high = F(t["high"], 80), wide = F(t["wide"], 14), much = F(t["much"], 1), glow = F(t["glow"]), n = Mathf.Clamp((int)F(t["n"], 12), 3, 24) });
                    foreach (var t in All("lamps")) { var c = t["color"].ToObject<float[]>(); Lamps.Add(new Lamp { at = new Vector3(F(t["x"]), F(t["y"]), F(t["z"])), range = F(t["range"], 14), power = F(t["power"], 2), halo = F(t["halo"]), color = new Color(c[0], c[1], c[2]), always = (bool?)t["always"] ?? false }); }
                    foreach (var t in All("boats")) Boats.Add(new Boat { model = (string)t[0], x = (float)t[1], z = (float)t[2], a = (float)t[3], b = (float)t[4], turn = (float)t[5] * Mathf.Deg2Rad, minutes = Mathf.Max(2f, (float)t[6]), phase = (float)t[7], size = (float)t[8] });
                    foreach (var t in All("open"))
                    {
                        var q = t.ToObject<float[]>(); var p = new Open { a = new Vector2(q[0], q[1]), b = new Vector2(q[2], q[3]), ra = q[4], rb = q[5], keep = q[6], soft = q[7], low = q.Length > 8 && q[8] > 0 };
                        float r = Mathf.Max(p.ra, p.rb) + p.soft; Lay(_open, p, Mathf.Min(p.a.x, p.b.x) - r, Mathf.Min(p.a.y, p.b.y) - r, Mathf.Max(p.a.x, p.b.x) + r, Mathf.Max(p.a.y, p.b.y) + r);
                    }
                    ReadGround(All); foreach (var t in All("bare")) { var q = ((float)t[0], (float)t[1], (float)t[2]); Lay(_bare, q, q.Item1 - q.Item3 - 8, q.Item2 - q.Item3 - 8, q.Item1 + q.Item3 + 8, q.Item2 + q.Item3 + 8); }
                    foreach (var t in All("trees")) { string id = (string)t[0]; int k = -1; for (int i = 0; i < Flora.All.Count; i++) if (Flora.All[i].id == id) k = i; if (k < 0) continue; var p = new Tree { kind = k, x = (float)t[1], z = (float)t[2], turn = (float)t[3], size = (float)t[4] }; Lay(_trees, p, p.x, p.z, p.x, p.z); }
                }
                There = true;
            }
            catch (Exception e) { Debug.LogError("[Vistas] the places could not be read: " + e); Things.Clear(); Steams.Clear(); Lamps.Clear(); Boats.Clear(); _open.Clear(); _trees.Clear(); _bare.Clear(); _walls.Clear(); _drifts.Clear(); }
        }

        // ------------------------------------------------------------------ woods that stand open (asked by Flora on its own threads: nothing here changes after Read)

        /// <summary>May this one stay? Where a wood hides a great sight, most of its trees are left out, fewer and fewer toward the middle of the opening; its bushes and stones stay unless it is a clearing.</summary>
        public static bool Stays(in Flora.Item it)
        {
            if (!There || !_open.TryGetValue(Key(I(it.at.x), J(it.at.z)), out var l)) return true; var sp = Flora.All[it.kind]; bool low = sp.small || sp.rock; var p = new Vector2(it.at.x, it.at.z);
            foreach (var o in l)
            {
                if (low && !o.low) continue; var e = o.b - o.a; float t = Mathf.Clamp01(Vector2.Dot(p - o.a, e) / Mathf.Max(e.sqrMagnitude, 0.01f)), d = (p - o.a - e * t).magnitude - Mathf.Lerp(o.ra, o.rb, t); if (d >= o.soft) continue;
                float share = Mathf.Lerp(o.keep, 1f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(d / Mathf.Max(o.soft, 0.1f)))); if (Flora.Rnd(Mathf.RoundToInt(it.at.x * 10), Mathf.RoundToInt(it.at.z * 10), 7717) >= share) return false;
            }
            return true;
        }

        /// <summary>Is something planted here by hand in this square of the land?</summary>
        public static bool Plants(float x0, float z0) => There && _trees.ContainsKey(Key(I(x0 + 1), J(z0 + 1))) || CityPlants(x0, z0);
        /// <summary>The groves and lone trees that are put there for the view: added to what grows in a square, drawn and made solid as all the others are.</summary>
        public static void Plant(List<Flora.Item> list, float x0, float z0)
        {
            CityPlant(list, x0, z0); if (!There || !_trees.TryGetValue(Key(I(x0 + 1), J(z0 + 1)), out var l)) return;
            foreach (var t in l)
            {
                var sp = Flora.All[t.kind]; float room = sp.giant ? 4f : sp.small ? 0.6f : 1.4f, y; if (Rail.Near(t.x, t.z, room + 7.5f)) continue;
                if (BigLand.Own(t.x, t.z) > 0.32f) { if (_city == null) continue; y = _city(t.x, t.z); if (float.IsNaN(y)) continue; }
                else
                {
                    if (BigLand.InTown(t.x, t.z, room) || BigLand.Lined(t.x, t.z) && (BigLand.RoadOut(t.x, t.z) < 1.2f + room || BigLand.TrailOut(t.x, t.z) < room || BigLand.RiverOut(t.x, t.z) < 0.4f + room * 0.5f)) continue;
                    y = BigLand.At(t.x, t.z); var lake = BigLand.LakeAt(t.x, t.z); if (lake != null && y < lake.y + 0.2f) continue;
                }
                if (y < Town.TownPlan.Sea + 0.62f) continue;
                list.Add(new Flora.Item { at = new Vector3(t.x, y - sp.sink - 0.05f, t.z), kind = (byte)t.kind, turn = (byte)Mathf.RoundToInt(Mathf.Repeat(t.turn, 360) / 360f * 255f), own = (byte)Mathf.Clamp(Mathf.RoundToInt(t.size * 160f), 1, 255) });
            }
        }

        /// <summary>Does one of these things stand here? Then no grass, no flower, no wild tree does.</summary>
        public static bool Holds(float x, float z, float room = 0)
        {
            if (CityHolds(x, z, room)) return true; if (!There || _bare.Count == 0 || !_bare.TryGetValue(Key(I(x), J(z)), out var l)) return false; foreach (var (a, b, r) in l) { float dx = x - a, dz = z - b, q = r + room; if (q > 0 && dx * dx + dz * dz < q * q) return true; } return false;
        }

        /// <summary>What a ship has to go round (ShipChart).</summary>
        public static IEnumerable<(Vector2 a, Vector2 b, float r)> Bars()
        {
            foreach (var t in Things) if (t.bar != null && t.bar.Length >= 5) yield return (new Vector2(t.bar[0], t.bar[1]), new Vector2(t.bar[2], t.bar[3]), t.bar[4]);
            foreach (var t in Boats) { var e = new Vector2(Mathf.Cos(t.turn), -Mathf.Sin(t.turn)) * Mathf.Max(0, t.a - t.b); var c = new Vector2(t.x, t.z); yield return (c - e, c + e, t.b + 14f); }      // (the whole water a small boat sails on)
        }

        // ------------------------------------------------------------------ the shapes, read on another thread

        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Raw { public ushort x, y, z; public byte u, v; public uint n, c; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct Row { public Vector3 p; public uint n, c, uv; }
        sealed class Read1 { public Row[][] rows = new Row[3][]; public ushort[][] few = new ushort[3][]; public int[][] many = new int[3][]; public Vector3[] hull; public int[] hullT; public Bounds box; }
        static Read1 Open1(byte[] b)
        {
            var o = new Read1(); int k = 4; float F() { float v = BitConverter.ToSingle(b, k); k += 4; return v; } int N() { int v = BitConverter.ToInt32(b, k); k += 4; return v; }
            if (b[0] != 'V' || b[3] != '1') throw new Exception("not one of ours"); var lo = new Vector3(F(), F(), F()); var wide = new Vector3(F(), F(), F()); o.box = new Bounds(lo + wide / 2, wide); int levels = N(); var per = wide / 65535f;
            for (int l = 0; l < levels; l++)
            {
                int nv = N(), ni = N(), step = N(); var raw = MemoryMarshal.Cast<byte, Raw>(new ReadOnlySpan<byte>(b, k, nv * 16)); var r = new Row[nv]; for (int i = 0; i < nv; i++) { var q = raw[i]; r[i] = new Row { p = new Vector3(lo.x + q.x * per.x, lo.y + q.y * per.y, lo.z + q.z * per.z), n = q.n, c = q.c, uv = (uint)(q.u | q.v << 8) }; }
                k += nv * 16; o.rows[l] = r; var ix = new ReadOnlySpan<byte>(b, k, ni * step); if (step == 2) o.few[l] = MemoryMarshal.Cast<byte, ushort>(ix).ToArray(); else o.many[l] = MemoryMarshal.Cast<byte, int>(ix).ToArray(); k += ni * step;
            }
            int hv = N(), hi = N(); if (hv > 0) { o.hull = MemoryMarshal.Cast<byte, Vector3>(new ReadOnlySpan<byte>(b, k, hv * 12)).ToArray(); k += hv * 12; o.hullT = MemoryMarshal.Cast<byte, int>(new ReadOnlySpan<byte>(b, k, hi * 4)).ToArray(); } return o;
        }
    }
}
