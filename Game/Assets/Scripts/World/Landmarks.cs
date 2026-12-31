using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Together.Build;
using Together.Cooking;
using Together.Player;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// What is left of the Long Apart: the border stones, where one people's land met the next (each with eight marks on it,
    /// one of them cut out), and the watchtowers on the high places behind them. Worked out from the land itself: by the
    /// roads and out in the open. While the sun is low the scar on a stone shows a line of what was cut there; each stone
    /// one goes to in that light gives one line more, until the whole of the eighth mark is known (Telling keeps it). From
    /// the top of a tower one is told what lies round about. Models: border_stone, watchtower.
    /// </summary>
    public sealed class Landmarks : MonoBehaviour
    {
        public sealed class Mark { public int id; public bool tower; public Vector3 at; public float yaw; public string name; public float top = 11f; }

        // ------------------------------------------------------------------ where they are

        static readonly Lazy<List<Mark>> _all = new Lazy<List<Mark>>(Place); static readonly List<Mark> None = new List<Mark>();
        public static List<Mark> All => BigLand.There ? _all.Value : None;
        static readonly Lazy<HashSet<long>> _cells = new Lazy<HashSet<long>>(() => { var h = new HashSet<long>(); foreach (var s in All) for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) h.Add(Cell(s.at.x + i * 16f, s.at.z + j * 16f)); return h; });
        static long Cell(float x, float z) => ((long)Mathf.FloorToInt(x / 16f) << 32) ^ (uint)Mathf.FloorToInt(z / 16f);
        /// <summary>On the ground one stands on: nothing grows there.</summary>
        public static bool On(float x, float z, float room = 0) { if (!BigLand.There || !_cells.Value.Contains(Cell(x, z))) return false; foreach (var s in All) { float dx = x - s.at.x, dz = z - s.at.z, r = (s.tower ? 6.2f : 1.5f) + room; if (dx * dx + dz * dz < r * r) return true; } return false; }

        /// <summary>Whose land it was in the Long Apart (0: nobody's, the strip that was left over).</summary>
        static int Owner(float x, float z)
        {
            switch (BigLand.KindOf(x, z)) { case BigLand.Kind.frost: return 1; case BigLand.Kind.canyon: case BigLand.Kind.dunes: case BigLand.Kind.savanna: return 2; case BigLand.Kind.jungle: return 3; case BigLand.Kind.fire: return 4; case BigLand.Kind.wood: return 5; case BigLand.Kind.isle: return 6; case BigLand.Kind.marsh: return 7; default: return 0; }
        }
        static string Land(float x, float z)
        {
            switch (BigLand.KindOf(x, z)) { case BigLand.Kind.frost: return "the Teeth"; case BigLand.Kind.canyon: case BigLand.Kind.savanna: return "the Red Land"; case BigLand.Kind.dunes: return "the Singing Sands"; case BigLand.Kind.jungle: return "the Steam"; case BigLand.Kind.fire: return "the Kiln"; case BigLand.Kind.wood: return "the Great Wood"; case BigLand.Kind.isle: return "the Out Isles"; case BigLand.Kind.marsh: return "the Fen"; case BigLand.Kind.moor: return "the High Moor"; case BigLand.Kind.farm: return "the Downs"; default: return "Leftover"; }
        }
        static bool Level(float x, float z, float r, float most, out float least) { float hi = least = BigLand.At(x, z); for (int a = 0; a < 12; a++) { float h = BigLand.At(x + Mathf.Cos(a * 0.5236f) * r, z + Mathf.Sin(a * 0.5236f) * r); least = Mathf.Min(least, h); hi = Mathf.Max(hi, h); } return hi - least <= most; }
        /// <summary>How high a tower's floor lies, and which way its door (+z) looks: as high as the highest ground under it (its foot goes on down where the hill falls away), and the door
        /// where one comes to it over the most level ground. Set on the lowest, with its door anywhere, up to a man's height of hillside stood in the doorway.</summary>
        static (float y, float yaw) Set(float x, float z)
        {
            float floor = BigLand.At(x, z); foreach (float r in new[] { 1.5f, 2.9f }) for (int a = 0; a < 16; a++) floor = Mathf.Max(floor, BigLand.At(x + Mathf.Sin(a * 0.3927f) * r, z + Mathf.Cos(a * 0.3927f) * r)); float yaw = 0, best = float.MaxValue;
            for (int k = 0; k < 48; k++)
            {
                float g = k * 7.5f * Mathf.Deg2Rad, ux = Mathf.Sin(g), uz = Mathf.Cos(g), bad = 0;
                foreach (float r in new[] { 3.2f, 3.8f, 4.6f, 5.4f, 6.4f, 7.6f }) foreach (float s in new[] { -0.7f, 0, 0.7f }) { float h = BigLand.At(x + ux * r + uz * s, z + uz * r - ux * s) - floor; bad = Mathf.Max(bad, (h > 0 ? h * 1.6f : -h) * (r < 5.5f ? 1 : 0.6f)); }      // (higher ground before a door is worse than lower)
                if (bad < best) { best = bad; yaw = k * 7.5f; }
            }
            return (floor + 0.02f, yaw);
        }
        static bool Free(float x, float z, float road) => BigLand.Own(x, z) < 0.02f && !BigLand.InTown(x, z, 30f) && BigLand.At(x, z) > TownPlan.Sea + 1f && BigLand.LakeAt(x, z) == null && (!BigLand.Lined(x, z) || BigLand.RiverOut(x, z) > 4f && BigLand.RoadOut(x, z) > road) && !BigLand.UnderBridge(x, z, 6f);

        static List<Mark> Place()
        {
            BigLand.Warm(); var l = new List<Mark>(); var said = new HashSet<string>(); var shrines = Shrines.All; int n = 0;
            bool Room(float x, float z, float apart) => !l.Any(m => (new Vector2(m.at.x - x, m.at.z - z)).sqrMagnitude < apart * apart) && !shrines.Any(s => (new Vector2(s.at.x - x, s.at.z - z)).sqrMagnitude < 40f * 40f);
            string Name(string a) { if (said.Add(a)) return a; for (int k = 2; ; k++) if (said.Add($"{a}, the {(k == 2 ? "second" : k == 3 ? "third" : k == 4 ? "fourth" : k + "th")}")) return $"{a}, the {(k == 2 ? "second" : k == 3 ? "third" : k == 4 ? "fourth" : k + "th")}"; }
            string Between(Vector2 p, Vector2 u) { string a = Land(p.x - u.x * 40, p.y - u.y * 40), b = Land(p.x + u.x * 40, p.y + u.y * 40); return a == b ? $"the border stone in {a}" : $"the border stone between {a} and {b}"; }
            // ---- stones by the roads, where the land changes hands
            foreach (var r in BigLand.OldRoads)
            {
                int was = -1; float since = 0; for (int i = 1; i + 1 < r.x.Length; i++)
                {
                    int o = Owner(r.x[i], r.z[i]); since += new Vector2(r.x[i] - r.x[i - 1], r.z[i] - r.z[i - 1]).magnitude; if (was < 0) { was = o; continue; } if (o == was) continue; if (since < 60f) { was = o; since = 0; continue; } was = o; since = 0;
                    var way = new Vector2(r.x[i + 1] - r.x[i - 1], r.z[i + 1] - r.z[i - 1]).normalized; foreach (float side in new[] { 1f, -1f }) { var off = new Vector2(way.y, -way.x) * side; float x = r.x[i] + off.x * (r.half + 2.4f), z = r.z[i] + off.y * (r.half + 2.4f); if (!Free(x, z, 1.4f) || !Room(x, z, 260f) || !Level(x, z, 1.1f, 0.6f, out float least)) continue; l.Add(new Mark { id = 200 + n++, at = new Vector3(x, least, z), yaw = Mathf.Atan2(-off.x, -off.y) * Mathf.Rad2Deg, name = Name(Between(new Vector2(x, z), way)) }); break; }
                }
            }
            // ---- and out in the open, along the same borders
            for (float z = BigLand.OldZ + 100; z < BigLand.OldZ + BigLand.OldSize - 100; z += 40f) for (float x = BigLand.OldX + 100; x < BigLand.OldX + BigLand.OldSize - 100; x += 40f)
            {
                int o = Owner(x, z); var u = Owner(x + 40f, z) != o ? Vector2.right : Owner(x, z + 40f) != o ? Vector2.up : Vector2.zero; if (u == Vector2.zero || !Free(x, z, 30f) || !Free(x + u.x * 40, z + u.y * 40, 5f) || !Room(x, z, 820f) || !Level(x, z, 1.1f, 0.5f, out float least)) continue; l.Add(new Mark { id = 200 + n++, at = new Vector3(x, least, z), yaw = Flora.Rnd((int)x, (int)z, 77) * 360f, name = Name(Between(new Vector2(x, z), u)) });
            }
            // ---- the towers: the highest places near a border, well apart
            var high = new List<(float y, float x, float z)>();
            for (float z = BigLand.OldZ + 200; z < BigLand.OldZ + BigLand.OldSize - 200; z += 48f) for (float x = BigLand.OldX + 200; x < BigLand.OldX + BigLand.OldSize - 200; x += 48f)
            {
                if (!Free(x, z, 12f)) continue; int o = Owner(x, z); bool near = false; for (int a = 0; a < 8 && !near; a++) near = Owner(x + Mathf.Cos(a * 0.785f) * 260f, z + Mathf.Sin(a * 0.785f) * 260f) != o; if (!near) continue; float y = BigLand.At(x, z), round = 0; for (int a = 0; a < 8; a++) round += BigLand.At(x + Mathf.Cos(a * 0.785f) * 170f, z + Mathf.Sin(a * 0.785f) * 170f) / 8; if (y - round < 7f || !Level(x, z, 5f, 1.5f, out _)) continue; high.Add((y - round, x, z));
            }
            int t = 0; foreach (var (_, x, z) in high.OrderByDescending(h => h.y)) { if (t >= 9) break; if (l.Any(m => m.tower && (new Vector2(m.at.x - x, m.at.z - z)).sqrMagnitude < 1500f * 1500f) || !Room(x, z, 60f)) continue; var (floor, door) = Set(x, z); var town = BigLand.Towns.OrderBy(q => (new Vector2(q.at.x - x, q.at.z - z)).sqrMagnitude).First(); l.Add(new Mark { id = 300 + t++, tower = true, at = new Vector3(x, floor, z), yaw = door, name = Name($"the old watchtower {Shrines.Wind(x - town.at.x, z - town.at.z)} of {town.name}") }); }
            return l;
        }

        // ------------------------------------------------------------------ standing there

        public static Landmarks One { get; private set; } readonly Dictionary<int, GameObject> _here = new Dictionary<int, GameObject>(); float _next; readonly Dictionary<int, float> _told = new Dictionary<int, float>(); static readonly HashSet<string> _missing = new HashSet<string>();
        public static void Begin(Transform under) { if (One != null || !BigLand.There) return; var g = new GameObject("Border stones and watchtowers"); g.transform.SetParent(under, false); One = g.AddComponent<Landmarks>(); }
        /// <summary>The sun is low, whatever hour is held or goes by.</summary>
        public static bool LowSun { get { if (_moods == null) _moods = FindFirstObjectByType<MoodController>(); return TestLow || _moods != null && _moods.Share("dusk") > 0.5f; } } static MoodController _moods; public static bool TestLow;

        void Update() { using (Hitches.Took("landmarks")) Every(); }
        void Every()
        {
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.5f; var body = Media.Radio.LocalPlayer(); if (body == null || !Town.Town.Ready) return; var me = body.transform.position;
            foreach (var m in All)
            {
                float far = m.tower ? 2600f : 260f, d = (m.at - me).sqrMagnitude; bool has = _here.TryGetValue(m.id, out var g); if (!has && d < far * far) { g = Make(m); if (g != null) _here[m.id] = g; else _here[m.id] = new GameObject(m.name); } else if (has && d > far * far * 1.5f) { Destroy(g); _here.Remove(m.id); }
                if (m.tower && d < 40f * 40f && me.y > m.at.y + m.top - 2.2f && new Vector2(me.x - m.at.x, me.z - m.at.z).magnitude < 4.6f && (!_told.TryGetValue(m.id, out float t) || Time.unscaledTime - t > 600f) && body.OnFoot) { _told[m.id] = Time.unscaledTime; Finds.Came(m.name); if (!Net.NetGame.Headless) UI.Toasts.Tell("star", "From up here", View(m), "view" + m.id, 12f); }
            }
        }
        public static string Model(Mark m) => m.tower ? "watchtower" : "border_stone";
        GameObject Make(Mark m)
        {
            string id = Model(m); if (!Standing.Has(id)) { if (_missing.Add(id)) Debug.LogWarning("[Landmarks] no model yet: " + id); return null; }
            var go = new GameObject(m.name); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(m.at, Quaternion.Euler(0, m.yaw, 0)); var q = Standing.Put(id, go.transform, m.tower ? 0.17f : 0.10f, 0.003f); if (q == null) { Destroy(go); return null; }
            if (!m.tower) go.AddComponent<BorderStone>().Set(m, q.transform); return go;
        }

        /// <summary>What lies round about, told from the top of a tower: the nearest towns, tops and waters, and which way.</summary>
        public static string View(Mark m)
        {
            var l = BigLand.Towns.Select(t => (t.name, t.at)).Concat(BigLand.Tops.Select(t => (t.name, t.at))).Concat(BigLand.Lakes.Where(w => !string.IsNullOrEmpty(w.name)).Select(w => (w.name, new Vector3(w.x, w.y, w.z)))).Select(p => (p.name, x: p.Item2.x - m.at.x, z: p.Item2.z - m.at.z)).Select(p => (p.name, p.x, p.z, d: new Vector2(p.x, p.z).magnitude)).Where(p => p.d > 60f && p.d < 4500f).OrderBy(p => p.d).Take(6).OrderBy(p => Mathf.Repeat(Mathf.Atan2(p.x, p.z), Mathf.PI * 2)).ToList();
            return string.Join("; ", l.Select(p => $"{Shrines.Wind(p.x, p.z)}: {p.name}, {UI.Units.Distance(p.d)}")) + ".";
        }
    }

    /// <summary>One border stone: read, and in low light its scar gives up a line.</summary>
    public sealed class BorderStone : MonoBehaviour, IUsable, IWorded
    {
        Landmarks.Mark _m; Transform _scar; LineRenderer[] _lines; static Material _ink; float _glow, _next;
        public void Set(Landmarks.Mark m, Transform model) { _m = m; foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("at_scar")) _scar = t; }
        public string Word(FirstPersonController me) => "read";
        public void Use(FirstPersonController by)
        {
            string said; if (!by.aiDriven && Landmarks.LowSun && Telling.Trace(_m.id, out int have))
                said = have >= Telling.Strokes ? "The light lies along the scar, and there is the last line of it. You know the eighth mark now: it is a footprint. A bare one. It has been going past you all along. (The wind knows you from here on: you always run a little faster. See The Telling, in Help.)" : $"The light lies along the scar, and for a moment there is a line in it. You draw it after with a finger: {have} of {Telling.Strokes}.";
            else said = Landmarks.LowSun && Telling.Traced(_m.id) ? $"You have the line this stone had. Another stone has another ({Telling.Lines} of {Telling.Strokes})." : "Eight marks in a ring, one for each Maker. One of them has been cut out, and there is nothing to be seen where it was" + (Landmarks.LowSun ? "." : ", not in this light.");
            by.LastUseSaid = said; Finds.Came(_m.name); if (!by.aiDriven) { UI.Toasts.Tell("star", Gifts.Cap(_m.name), said, "stone", 9f); Games.Sounds.Play("shrine_wanderer", transform.position + Vector3.up, 0.4f, 0.8f, 20f); }
        }
        // (the lines I have found so far, faintly alight in the scar while the sun is low)
        void Update()
        {
            using var tookHere = Hitches.Took("places");
            if (Time.unscaledTime < _next && _glow <= 0.001f || _scar == null || Net.NetGame.Headless) return; _next = Time.unscaledTime + 0.7f; int have = Telling.Lines; bool on = have > 0 && Landmarks.LowSun; _glow = Mathf.MoveTowards(_glow, on ? 1 : 0, Time.deltaTime * 0.5f); if (_glow <= 0.001f && !on) { if (_lines != null) foreach (var l in _lines) if (l != null) l.enabled = false; return; }
            if (_lines == null) { if (_ink == null) { var sh = Shader.Find("Universal Render Pipeline/Unlit"); if (sh == null) return; _ink = new Material(sh); _ink.SetColor("_BaseColor", new Color(1f, 0.80f, 0.42f) * 1.5f); } _lines = new LineRenderer[Telling.Strokes]; for (int i = 0; i < _lines.Length; i++) { var g = new GameObject("line " + (i + 1)); g.transform.SetParent(_scar, false); var l = g.AddComponent<LineRenderer>(); l.useWorldSpace = false; l.sharedMaterial = _ink; l.widthMultiplier = 0; l.numCapVertices = 4; l.numCornerVertices = 3; l.alignment = LineAlignment.View; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var p = Telling.Stroke(i); l.positionCount = p.Length; for (int k = 0; k < p.Length; k++) l.SetPosition(k, new Vector3(p[k].x * 0.17f, p[k].y * 0.17f, -0.012f)); _lines[i] = l; } }
            for (int i = 0; i < _lines.Length; i++) { _lines[i].enabled = i < have; _lines[i].widthMultiplier = 0.016f * _glow; }
        }
    }
}
