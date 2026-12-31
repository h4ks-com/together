using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// A garden pond: a pool whose design says "pond" (PoolSpec.pond). It is dug, saved, moved and filled in as any pool
    /// is, and is water like any pool (swum in, fished in, fish kept in it), but it is made differently: no tiles, edge,
    /// steps or lights. Its bed is earth that shelves in from the bank (ground level at the edge, the shallows half a
    /// metre in, the middle deeper), with a low earth lip where the grass ends; stones lie round its bank with a stretch
    /// left open to walk in by, pebbles at the margin, bulrushes and yellow irises stand in its shallows, and water
    /// lilies float over its middle (all modelled: Art/catalogue_gen/pondkit.py). Where each thing goes is worked out
    /// from the pond's own design, so the same pond is dressed the same for everyone and every time.
    /// </summary>
    public static partial class PoolBuilder
    {
        /// <summary>How far the earth lip lies out over the grass round a pond.</summary>
        public const float PondLip = 0.3f;

        static Material _mud;
        /// <summary>The earth of a pond's bed and bank.</summary>
        public static Material Mud
        {
            get
            {
                if (_mud != null) return _mud;
                _mud = new Material(StreetBuilder.Stone) { name = "pond_earth" };      // (painted as the street's stone is, in earth's colours; "earth" in the name: footsteps know it)
                _mud.SetColor("_BaseColor", new Color(0.47f, 0.40f, 0.30f));
                _mud.SetColor("_Ink", new Color(0.30f, 0.26f, 0.19f, 0.55f));
                _mud.SetColor("_Ink2", new Color(0.56f, 0.50f, 0.38f, 0.5f));
                _mud.SetVector("_CoverSize", new Vector4(0.7f, 0.7f, 0, 0));
                _mud.SetFloat("_VertexPaint", 1);      // (dry on the lip, wet, then dark with depth: BedColor)
                _mud.SetFloat("_Paint", 0.09f); _mud.SetFloat("_PaintScale", 0.9f);
                return _mud;
            }
        }

        /// <summary>The height of a pond's earth, this far in from its edge (negative: out over the bank).</summary>
        public static float PondY(PoolSpec s, float d)
        {
            if (d >= 0) return -s.DepthIn(d);
            float t = Mathf.Clamp01(-d / PondLip);
            return 0.012f + 0.02f * Mathf.Sin(t * Mathf.PI) - 0.012f * (1 - t) * (1 - t);      // (0 at the edge, a low hump, a finger's step down to the grass)
        }

        /// <summary>How the earth looks there: dry and pale on top of the lip, dark and wet from a hand's breadth over the water down, then mud that goes darker and greener with depth.</summary>
        static Color BedColor(PoolSpec s, Vector3 p)
        {
            float over = p.y - s.Level, mottled = Mathf.PerlinNoise(p.x * 1.7f + 31.3f, p.z * 1.7f + 12.9f) - 0.5f; float wet = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.085f, 0.02f, over + mottled * 0.05f)), down = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0f, 0.75f, -over + mottled * 0.15f));
            var c = Color.Lerp(Color.white, new Color(0.56f, 0.52f, 0.47f), wet); c = Color.Lerp(c, new Color(0.26f, 0.30f, 0.21f), down); c *= 1 + mottled * 0.25f * wet; c.a = 1; return c;
        }

        static int Stable(string s) { unchecked { int h = 23; foreach (char c in s) h = h * 31 + c; return h; } }

        static void FillPond(Transform on, PoolSpec s, float rimY)
        {
            var o = s.Outline; int N = o.Count;
            float x0 = o.Min(p => p.x) - PondLip - 0.05f, x1 = o.Max(p => p.x) + PondLip + 0.05f, z0 = o.Min(p => p.y) - PondLip - 0.05f, z1 = o.Max(p => p.y) + PondLip + 0.05f;
            float cell = Mathf.Max(0.2f, Mathf.Max(x1 - x0, z1 - z0) / 64f);
            int nx = Mathf.CeilToInt((x1 - x0) / cell) + 1, nz = Mathf.CeilToInt((z1 - z0) / cell) + 1;

            // ---- the bed and the bank: one skin of earth over a grid, cut off where the lip ends
            var d = new float[nx * nz];      // how far inside the edge each grid point is (negative: outside)
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) d[i + j * nx] = s.EdgeDistance(new Vector2(x0 + i * cell, z0 + j * cell));
            var v = new List<Vector3>(); var t = new List<int>();
            var grid = new Dictionary<int, int>(); var cut = new Dictionary<long, int>(); var rim = new List<(int a, int b)>();
            Vector2 At(int k) => new Vector2(x0 + (k % nx) * cell, z0 + (k / nx) * cell);
            int Grid(int k) { if (!grid.TryGetValue(k, out int id)) { var p = At(k); grid[k] = id = v.Count; v.Add(new Vector3(p.x, PondY(s, d[k]), p.y)); } return id; }
            int Cut(int a, int b)
            {
                if (a > b) { int c = a; a = b; b = c; }
                long key = (long)a * nx * nz + b;
                if (cut.TryGetValue(key, out int id)) return id;
                float fa = d[a] + PondLip, fb = d[b] + PondLip; var p = Vector2.Lerp(At(a), At(b), fa / (fa - fb));
                cut[key] = id = v.Count; v.Add(new Vector3(p.x, PondY(s, -PondLip), p.y));
                return id;
            }
            void Tri(int a, int b, int c)
            {
                bool ia = d[a] > -PondLip, ib = d[b] > -PondLip, ic = d[c] > -PondLip; int n = (ia ? 1 : 0) + (ib ? 1 : 0) + (ic ? 1 : 0);
                if (n == 0) return;
                if (n == 3) { t.Add(Grid(a)); t.Add(Grid(b)); t.Add(Grid(c)); return; }
                // (turned so that a is the odd one out)
                if (n == 1) { if (ib) { int x = a; a = b; b = c; c = x; } else if (ic) { int x = a; a = c; c = b; b = x; } int ab = Cut(a, b), ac = Cut(a, c); t.Add(Grid(a)); t.Add(ab); t.Add(ac); rim.Add((ab, ac)); }
                else { if (!ib) { int x = a; a = b; b = c; c = x; } else if (!ic) { int x = a; a = c; c = b; b = x; } int ab = Cut(a, b), ac = Cut(a, c); t.Add(ab); t.Add(Grid(b)); t.Add(Grid(c)); t.Add(ab); t.Add(Grid(c)); t.Add(ac); rim.Add((ac, ab)); }
            }
            for (int j = 0; j + 1 < nz; j++)
                for (int i = 0; i + 1 < nx; i++)
                {
                    int a = i + j * nx, b = a + 1, c = a + nx, e = c + 1;
                    // (wound to face up: x to the right, z away)
                    if (((i + j) & 1) == 0) { Tri(a, c, e); Tri(a, e, b); } else { Tri(a, c, b); Tri(b, c, e); }
                }
            var bed = new Mesh { name = "pond bed", indexFormat = v.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            bed.SetVertices(v); bed.SetTriangles(t, 0);
            bed.SetUVs(0, v.Select(p => new Vector2(p.x + p.y, p.z)).ToList());
            bed.SetColors(v.Select(p => BedColor(s, p)).ToList());
            bed.RecalculateNormals(); bed.RecalculateTangents(); bed.RecalculateBounds();
            // (should the skin have come out facing down, it is turned over: the first triangle tells)
            if (t.Count >= 3 && Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).y < 0) { for (int i = 0; i < t.Count; i += 3) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; } bed.SetTriangles(t, 0); bed.RecalculateNormals(); bed.RecalculateTangents(); }
            Piece(on, "Pond bed", bed, Mud, true);
            // the lip's outer face, down into the ground (seen where the ground falls away from the pond a little)
            var face = new Sheet();
            foreach (var (a, b) in rim)
            {
                Vector3 pa = v[a], pb = v[b], da = new Vector3(pa.x, -0.45f, pa.z), db = new Vector3(pb.x, -0.45f, pb.z);
                var n = Vector3.Cross(pb - pa, Vector3.up).normalized;
                face.Quad(pa, pb, db, da, n, n, n, n); face.Quad(pa, pb, db, da, -n, -n, -n, -n);
            }
            if (face.v.Count > 0) Piece(on, "Pond bank", face.Mesh("pond bank"), Mud, false);

            // ---- the water: over everything that is under it
            var water = new Sheet();
            var tri = PoolSpec.Triangles(o);
            for (int i = 0; i < tri.Count; i += 3) water.Fan(new List<Vector3> { P(o[tri[i]], s.Level), P(o[tri[i + 1]], s.Level), P(o[tri[i + 2]], s.Level) }, Vector3.up);
            Piece(on, "Water", water.Mesh("pond water"), null, false);

            Dress(on, s);
        }

        // ------------------------------------------------------------------ what stands round it and in it

        static GameObject Put(Transform on, string id, Vector3 at, float yaw, float size, bool solid)
        {
            var model = Resources.Load<GameObject>("Catalogue/" + id);
            if (model == null) return null;
            var go = UnityEngine.Object.Instantiate(model, on);
            go.name = id;
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = model.transform.localScale * size;
            if (!solid) foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            foreach (var p in go.GetComponentsInChildren<Placed>()) UnityEngine.Object.Destroy(p);
            return go;
        }

        /// <summary>The counts of what a pond was last dressed with (for tests).</summary>
        public static string LastDressed { get; private set; } = "";

        static void Dress(Transform on, PoolSpec s)
        {
            var o = s.Outline; int N = o.Count;
            var rnd = new System.Random(Stable(s.Id));
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // the way round its edge, in metres
            var len = new float[N + 1];
            for (int i = 0; i < N; i++) len[i + 1] = len[i] + (o[(i + 1) % N] - o[i]).magnitude;
            float round = len[N];
            (Vector2 p, Vector2 inward) Along(float at)
            {
                at = Mathf.Repeat(at, round);
                int i = 0; while (i < N - 1 && len[i + 1] < at) i++;
                Vector2 a = o[i], b = o[(i + 1) % N]; var e = (b - a).normalized;
                return (Vector2.Lerp(a, b, (at - len[i]) / Mathf.Max(1e-4f, len[i + 1] - len[i])), new Vector2(-e.y, e.x));
            }
            var life = on.gameObject.AddComponent<PondLife>();
            var root = new GameObject("Pond dressing").transform; root.SetParent(on, false);
            life.dressing = root.gameObject;

            // a stretch of bank left open, to walk in by; the plants stand along the far side from it
            float beach = R(0, round), beachLong = Mathf.Clamp(round * 0.2f, 1.2f, 3.5f);
            bool OnBeach(float at) { float k = Mathf.Abs(Mathf.Repeat(at - beach + round / 2, round) - round / 2); return k < beachLong / 2; }
            { var (bp, bn) = Along(beach); life.openAt = bp; life.openInward = bn; }

            // ---- stones round the bank
            int stones = 0, pebbles = 0;
            string[] rocks = { "pond_rock_a", "pond_rock_c", "pond_rock_b", "pond_rock_c" };
            float gap = Mathf.Clamp(round / 14f, 0.75f, 1.5f);
            for (float at = R(0, gap); at < round; at += gap * R(0.75f, 1.3f))
            {
                if (OnBeach(at)) continue;
                var (p, n) = Along(at);
                if (rnd.NextDouble() < 0.3 && stones >= 3) continue;      // (gaps: a bank is not a wall)
                string id = rocks[rnd.Next(rocks.Length)]; float size = id == "pond_rock_a" ? R(0.55f, 1.0f) : R(0.65f, 1.15f);
                float outBy = R(0.02f, 0.22f); var q = p - n * outBy;
                if (Put(root, id, new Vector3(q.x, PondY(s, -outBy) - 0.01f, q.y), R(0, 360), size, true) != null) stones++;
            }
            // ---- pebbles at the water's edge, mostly where the bank is open
            for (int k = 0; k < Mathf.Clamp(Mathf.RoundToInt(round / 1.6f), 5, 16); k++)
            {
                float at = k < 3 ? beach + R(-beachLong / 2, beachLong / 2) : R(0, round);
                var (p, n) = Along(at); float inFrom = R(0.08f, 0.5f); var q = p + n * inFrom;
                if (s.EdgeDistance(q) < 0.04f) continue;
                if (Put(root, "pond_pebbles", new Vector3(q.x, PondY(s, s.EdgeDistance(q)) - 0.012f, q.y), R(0, 360), R(0.7f, 1.1f), false) != null) pebbles++;
            }

            // ---- bulrushes and irises in the shallows: in two or three stands, not all the way round
            int reeds = 0, irises = 0;
            int stands = round > 16 ? 3 : 2;
            for (int k = 0; k < stands; k++)
            {
                float mid = beach + round * (0.5f + (k - (stands - 1) / 2f) * (stands == 3 ? 0.27f : 0.34f)) + R(-0.4f, 0.4f);
                float span = Mathf.Clamp(round * R(0.09f, 0.15f), 1.0f, 4.5f);
                bool mostlyIris = k == stands - 1 && rnd.NextDouble() < 0.7;
                for (float a = -span / 2; a <= span / 2; a += R(0.42f, 0.7f))
                {
                    if (OnBeach(mid + a)) continue;
                    var (p, n) = Along(mid + a); var q = p + n * R(0.3f, 0.5f); float dd = s.EdgeDistance(q);
                    if (dd < 0.15f) continue;      // (a narrow neck: no room for them)
                    bool iris = rnd.NextDouble() < (mostlyIris ? 0.75 : 0.18);
                    var go = Put(root, iris ? "pond_iris" : "pond_reeds", new Vector3(q.x, PondY(s, dd) - 0.01f, q.y), R(0, 360), iris ? R(0.85f, 1.2f) : R(0.75f, 1.1f), false);
                    if (go == null) continue;
                    life.sway.Add(go.transform); if (iris) irises++; else reeds++;
                }
            }

            // ---- water lilies over the deeper water, apart from one another
            int lilies = 0;
            float reach = Mathf.Max(0.55f, Mathf.Min(1.1f, s.Inradius * 0.45f));
            int want = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(PoolSpec.Area(o)) / 4.5f), 1, 7);
            float lx0 = o.Min(p => p.x), lx1 = o.Max(p => p.x), lz0 = o.Min(p => p.y), lz1 = o.Max(p => p.y);
            var put = new List<Vector2>(); string[] kinds = { "pond_lily_a", "pond_lily_c", "pond_lily_b", "pond_lily_c" };
            for (int tries = 0; tries < 400 && lilies < want; tries++)
            {
                var q = new Vector2(R(lx0, lx1), R(lz0, lz1));
                if (s.EdgeDistance(q) < reach || put.Any(w => (w - q).sqrMagnitude < 1.0f * 1.0f)) continue;
                var go = Put(root, kinds[lilies % kinds.Length], new Vector3(q.x, s.Level + 0.001f, q.y), R(0, 360), R(0.85f, 1.2f), false);
                if (go == null) break;
                put.Add(q); life.afloat.Add(go.transform); lilies++;
            }
            life.Begin();
            LastDressed = $"{stones} stones, {pebbles} pebble patches, {reeds} bulrush stands, {irises} iris clumps, {lilies} lily clusters; an open bank {beachLong:0.0} m long";
        }
    }

    /// <summary>What lives on a pond: its reeds and irises lean with the breeze, its lilies ride the water, and all of it
    /// is put away when nobody is near enough to see it.</summary>
    public class PondLife : MonoBehaviour
    {
        public GameObject dressing;
        /// <summary>The middle of the stretch of bank left open (no stones, no reeds), in the pond's own space, and the way in from there.</summary>
        public Vector2 openAt, openInward;
        public readonly List<Transform> sway = new List<Transform>(), afloat = new List<Transform>();
        Quaternion[] _swayRest; Vector3[] _afloatRest; Quaternion[] _afloatTurn;
        const float Far = 110f, Near = 60f;
        float _next;

        public void Begin()
        {
            _swayRest = sway.Select(t => t.localRotation).ToArray();
            _afloatRest = afloat.Select(t => t.localPosition).ToArray();
            _afloatTurn = afloat.Select(t => t.localRotation).ToArray();
        }

        void Update()
        {
            using var tookHere = Hitches.Took("gardens and pools");
            if (dressing == null || _swayRest == null) return;
            var cam = Camera.main; if (cam == null) return;
            float away = (cam.transform.position - transform.position).sqrMagnitude;
            if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.5f; bool show = away < Far * Far; if (dressing.activeSelf != show) dressing.SetActive(show); }
            if (!dressing.activeSelf || away > Near * Near) return;
            float time = Time.time;
            for (int i = 0; i < sway.Count; i++)
            {
                var t = sway[i]; if (t == null) continue;
                var p = t.localPosition; float ph = p.x * 0.9f + p.z * 1.3f;
                // (a slow lean one way with the breeze, and a quicker small shiver on top of it)
                float a = 1.6f * Mathf.Sin(time * 0.7f + ph) + 0.6f * Mathf.Sin(time * 1.9f + ph * 2.1f), b = 1.1f * Mathf.Sin(time * 0.55f + ph * 1.7f);
                t.localRotation = Quaternion.Euler(a, 0, b) * _swayRest[i];
            }
            for (int i = 0; i < afloat.Count; i++)
            {
                var t = afloat[i]; if (t == null) continue;
                var p = _afloatRest[i]; float ph = p.x * 1.7f + p.z * 0.8f;
                t.localPosition = p + new Vector3(0.012f * Mathf.Sin(time * 0.31f + ph), 0.004f * Mathf.Sin(time * 0.9f + ph), 0.012f * Mathf.Cos(time * 0.27f + ph * 1.3f));
                t.localRotation = Quaternion.Euler(0.5f * Mathf.Sin(time * 0.8f + ph), 2.5f * Mathf.Sin(time * 0.17f + ph), 0.5f * Mathf.Cos(time * 0.7f + ph)) * _afloatTurn[i];
            }
        }
    }
}
