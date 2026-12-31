using System.Collections.Generic;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The railway's own ground and iron (Rail.cs says where): a bed of ballast with two tracks on timber sleepers; under it an
    /// embankment with grassed sides where the line lies a little over the land, and a stone viaduct of round arches where it is
    /// high over the land or crosses water; at a station the made ground is wide enough for the platforms. Built eighty meters at a
    /// time as somebody comes near (all of it to walk on), a plainer shape further off, nothing beyond sight.
    /// </summary>
    public class RailTrack : MonoBehaviour
    {
        public const float Chunk = 80f, SpanLong = 12f, PierLong = 2.2f, High = 2.4f, NearAt = 380f, FarAt = 3600f, StationHalf = 100f, StationWide = 10.2f, Podium = 0.35f;
        /// <summary>How many trains go round on each of the two tracks, the same time apart (Round.InWayRail keeps them apart when one is driven or held up).</summary>
        public const int Steamers = 3, Swifts = 2;
        public static RailTrack One;
        sealed class Piece { public int loop, i; public Vector3 mid; public GameObject go; public MeshFilter f; public MeshRenderer r; public MeshCollider c; public Mesh near, far; }
        /// <summary>A stretch on arches: from where to where round its circle, and in how many spans.</summary>
        public struct Run { public float s0, s1; public int spans; public float Span => (s1 - s0) / spans; }
        readonly List<Piece> _all = new List<Piece>(); public readonly List<TownRoute> routes = new List<TownRoute>(); public readonly List<Round> trains = new List<Round>(); Material _mat; float _next; public static List<Run>[] Runs = new List<Run>[0];

        public static void Begin(Transform under, Material mat)
        {
            if (One != null || !Rail.Go) return; var g = new GameObject("Railway"); g.transform.SetParent(under, false); Rail.Settle(); One = g.AddComponent<RailTrack>(); One._mat = mat; Arches();
            for (int l = 0; l < Rail.Loops.Length; l++) { var lp = Rail.Loops[l]; int n = Mathf.CeilToInt(lp.length / Chunk); for (int i = 0; i < n; i++) One._all.Add(new Piece { loop = l, i = i, mid = lp.At((i + 0.5f) * Chunk) }); }
            // the trains: on each circle The Valeyard one way and The Swift the other, each on its own (left-hand) track
            foreach (var lp in Rail.Loops)
            {
                if (Round.HasTrain(true)) { var r = /* (the line is drawn with the land on its left; each train keeps to the left-hand track: The Valeyard runs against the drawing, on the ocean's side all the way round, and The Swift on the land's side, so that nothing ever passes between her windows and the sea) */ TownRoute.Rail(lp, true, "rail-" + lp.id + "-steam", "The Valeyard", 16.7f, 0.42f, 40f, lp.id == "isle" ? 300 : 0); r.ships = Steamers; One.routes.Add(r); for (int k = 0; k < Steamers; k++) One.trains.Add(Round.Make(r, k, Steamers, g.transform)); }
                if (Round.HasTrain(false)) { var r = TownRoute.Rail(lp, false, "rail-" + lp.id + "-swift", "The Swift", 167.5f, 4.2f, 30f, lp.id == "isle" ? 90 : 45); r.ships = Swifts; One.routes.Add(r); for (int k = 0; k < Swifts; k++) One.trains.Add(Round.Make(r, k, Swifts, g.transform)); }
            }
            float km = 0; int spans = 0; foreach (var rs in Runs) foreach (var r in rs) { km += r.s1 - r.s0; spans += r.spans; }
            Debug.Log($"[Rail] the railway: {string.Join(", ", System.Array.ConvertAll(Rail.Loops, l => $"{l.name} {l.length / 1000:0.0} km with {l.stops.Count} stations"))}; {km / 1000:0.0} km of it on {spans} arches; in {One._all.Count} lengths; " + string.Join("; ", One.routes.ConvertAll(r => $"{r.id} {r.Period / 60:0.0} min round")));
        }

        /// <summary>Where the line stands on arches: wherever the ground it is built on would lie more than six meters over the land (or the
        /// water), short gaps between such stretches closed, short stretches left as embankment; never through a station.</summary>
        public static void Arches()
        {
            if (Runs.Length == Rail.Loops.Length) return; Runs = new List<Run>[Rail.Loops.Length];
            for (int l = 0; l < Rail.Loops.Length; l++)
            {
                var lp = Rail.Loops[l]; int n = lp.p.Length; var on = new bool[n]; var rs = Runs[l] = new List<Run>();
                for (int i = 0; i < n; i++) on[i] = lp.p[i].y - Rail.Made - lp.ground[i] > High && !AtStation(lp, i * lp.step, 20f);
                for (int pass = 0; pass < 2; pass++) for (int i = 0; i < n; i++) if (!on[i] && on[(i + n - 1) % n] && (on[(i + 1) % n] || on[(i + 2) % n]) && lp.p[i].y - Rail.Made - lp.ground[i] > 0.8f && !AtStation(lp, i * lp.step, 20f)) on[i] = true;      /* (never where the land comes up to the rails) */
                int start = -1; for (int i = 0; i < n; i++) if (!on[i]) { start = i; break; }
                if (start < 0) { rs.Add(new Run { s0 = 0, s1 = lp.length, spans = Mathf.Max(1, Mathf.RoundToInt(lp.length / SpanLong)) }); continue; }
                for (int k = 0; k < n; )
                {
                    int i = (start + k) % n; if (!on[i]) { k++; continue; } int len = 0; while (len < n && on[(start + k + len) % n]) len++;
                    if (len >= 3) { float s0 = (start + k - 0.5f) * lp.step, s1 = (start + k + len - 0.5f) * lp.step; rs.Add(new Run { s0 = s0, s1 = s1, spans = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / SpanLong)) }); }
                    k += len;
                }
            }
        }
        public static bool AtStation(Rail.Loop lp, float s, float more) { foreach (var st in lp.stops) { float d = Mathf.Abs(Mathf.Repeat(s - st.s + lp.length / 2, lp.length) - lp.length / 2); if (d < (st.great ? 150f : StationHalf) + more) return true; } return false; }
        public static bool OnArches(int loop, float s) => OnArches(loop, s, out _);
        static bool OnArches(int loop, float s, out Run run) { var lp = Rail.Loops[loop]; foreach (var r in Runs[loop]) { float a = Mathf.Repeat(s - r.s0, lp.length); if (a < r.s1 - r.s0) { run = r; return true; } } run = default; return false; }

        internal static readonly Stuff Ballast = new Stuff(Stuff.Hex("8C867E"), Stuff.Rubble), Soil = new Stuff(Stuff.Hex("6E5B45"), Stuff.Smooth, 10), Turf = new Stuff(Stuff.Hex("7F9A55"), Stuff.Smooth, 8), Iron = new Stuff(Stuff.Hex("5B4A44"), Stuff.Metal, 60), Bright = new Stuff(Stuff.Hex("B9BCC2"), Stuff.Metal, 200),
            Timber = new Stuff(Stuff.Hex("5A4636"), Stuff.Wood), Masonry = new Stuff(Stuff.Hex("B9AC98"), Stuff.Ashlar), Ring = new Stuff(Stuff.Hex("C9BEAB"), Stuff.Ashlar), Cope = new Stuff(Stuff.Hex("D3CABA"), Stuff.Stone), Paved = new Stuff(Stuff.Hex("A9A297"), Stuff.Stone);

        /* (the mesh kit works in a frame whose x points left, as a wall seen from its front: what is laid out in the world's own directions goes in turned over) */
        internal static Vector3 X(Vector3 v) => new Vector3(-v.x, v.y, v.z);
        internal static void Q(Mason m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, in Stuff st) => m.Quad(X(a), X(b), X(c), X(d), X(n), st);
        /// <summary>One length of it as a shape about its own middle. det 2: all of it; 1: as seen from far (no rails or sleepers, rounder corners
        /// left square). ground: the land's height at a spot of the world (asked on the game's own thread).</summary>
        public static Mason Shape(int loop, int i, int det, System.Func<float, float, float> ground)
        {
            var lp = Rail.Loops[loop]; var m = new Mason(); float s0 = i * Chunk, s1 = Mathf.Min(lp.length, s0 + Chunk); var o = lp.At((i + 0.5f) * Chunk); float step = det == 2 ? 2.5f : 10f; int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / step));
            Vector3 P(float s, float across, float up) { var p = lp.At(s); var d = lp.Dir(s); var r = Vector3.Cross(Vector3.up, new Vector3(d.x, 0, d.z).normalized); return p + r * across + Vector3.up * up - o; }
            float Wide(float s, out bool island, out bool house)
            {
                island = false; house = false; foreach (var st in lp.stops) { float d = Mathf.Abs(Mathf.Repeat(s - st.s + lp.length / 2, lp.length) - lp.length / 2); if (st.great && Rail.Loops.Length == 1) { if (d >= 111f) return 0; island = true; return 14.5f; } if (st.great && d < 150f) { island = lp.id == "isle"; return lp.id == "isle" ? Rail.Pair + 14.5f : StationWide; } if (!st.great && d < StationHalf) { float along = Mathf.Repeat(s - st.s + lp.length / 2, lp.length) - lp.length / 2; house = Mathf.Abs(along + 5f) < 17f; return StationWide; } } return 0;
            }
            for (int k = 0; k < n; k++)
            {
                float a = s0 + (s1 - s0) * k / n, b = s0 + (s1 - s0) * (k + 1) / n, mid = (a + b) / 2; bool arch = OnArches(loop, mid, out _); float wide = Wide(mid, out bool island, out bool house);
                // the bed: its top, its shoulders
                void Strip(float x0, float y0, float x1, float y1, in Stuff st, Vector3 nrm) => Q(m, P(a, x0, y0), P(a, x1, y1), P(b, x1, y1), P(b, x0, y0), nrm, st);
                Strip(-Rail.HalfBed, -Rail.Bed, Rail.HalfBed, -Rail.Bed, Ballast, Vector3.up);
                var dirA = lp.Dir(mid); var right = Vector3.Cross(Vector3.up, new Vector3(dirA.x, 0, dirA.z).normalized);
                Strip(Rail.HalfBed, -Rail.Bed, Rail.HalfMade, -Rail.Made, Ballast, (right + Vector3.up).normalized); Strip(-Rail.HalfMade, -Rail.Made, -Rail.HalfBed, -Rail.Bed, Ballast, (-right + Vector3.up).normalized);
                if (det == 2)
                    foreach (float tr in new[] { -Rail.Apart, Rail.Apart }) foreach (float side in new[] { -Rail.Gauge / 2 - 0.035f, Rail.Gauge / 2 - 0.035f })
                    {
                        float x = tr + side; Strip(x, 0, x + 0.07f, 0, Bright, Vector3.up); Strip(x, -0.15f, x, 0, Iron, -right); Strip(x + 0.07f, 0, x + 0.07f, -0.15f, Iron, right);
                    }
                if (arch) continue;
                // the made ground, wider at a station, and its sides down to the land
                float half = Rail.HalfMade, top = -Rail.Made, halfR = half, halfL = half;
                if (wide > 0) { half = wide; halfL = house ? 23.5f : wide; halfR = wide; /* (the house on the land's side) */ if (island && Rail.Loops.Length == 1) { /* (one circle: to one side the underground's track, the first platform and the main hall, to the other the third platform and the second lobby) */ bool hallRight = Vector3.Dot(Rail.Toward - Rail.Great, right) > 0; float al = Mathf.Abs(Vector3.Dot(lp.At(mid) - Rail.Great, Rail.GreatDir)); float hall = al < 60f ? 88f : 30f, sea = al < 30f ? 30f : 12f; if (hallRight) { halfR = hall; halfL = sea; } else { halfL = hall; halfR = sea; } } else if (island) { bool landRight = Vector3.Dot(Rail.Of("land").At(Rail.Of("land").great) - Rail.Great, right) > 0; float along = Vector3.Dot(lp.At(mid) - Rail.Great, Rail.GreatDir); float hallSide = Mathf.Abs(along) < 56f ? 84f - Rail.Pair : 14.5f, landSide = Mathf.Abs(along) < 102f ? Rail.Pair * 2 + 14.5f : Rail.Pair - 5.9f; /* (past the platforms the middle pair goes down by itself) */ if (landRight) { halfL = hallSide; halfR = landSide; } else { halfR = hallSide; halfL = landSide; } } top = -Podium; Strip(Rail.HalfMade, -Rail.Made, Rail.HalfMade + 0.02f, top, Paved, -right); Strip(-Rail.HalfMade - 0.02f, top, -Rail.HalfMade, -Rail.Made, Paved, right); Strip(Rail.HalfMade, top, halfR, top, Paved, Vector3.up); Strip(-halfL, top, -Rail.HalfMade, top, Paved, Vector3.up); }
foreach (int sd in new[] { -1, 1 })
                {
                    // its edge goes down into the ground, which was shaped to it (Rail.Level); where that lies lower, at the water, a wall of cut stone stands under it
                    float hh = sd > 0 ? halfR : halfL; float Under(float s) { var c = lp.At(s); var d = lp.Dir(s); var r = Vector3.Cross(Vector3.up, new Vector3(d.x, 0, d.z).normalized) * sd; float g = 1e9f; foreach (float o in new[] { 0.1f, 0.8f }) { var q = c + r * (hh + o); g = Mathf.Min(g, ground(q.x, q.z)); } return Mathf.Max(0.35f, c.y + top - g + 0.4f); }
                    float da = Under(a), db = Under(b); bool wall = Mathf.Max(da, db) > 0.95f; Q(m, P(a, sd * hh, top), P(a, sd * hh, top - da), P(b, sd * hh, top - db), P(b, sd * hh, top), right * sd, wall ? Masonry : wide > 0 ? Paved : Ballast);
                    if (wall) { Q(m, P(a, sd * hh, top + 0.02f), P(a, sd * (hh + 0.18f), top + 0.02f), P(b, sd * (hh + 0.18f), top + 0.02f), P(b, sd * hh, top + 0.02f), Vector3.up, Cope); Q(m, P(a, sd * (hh + 0.18f), top + 0.02f), P(a, sd * (hh + 0.18f), top - 0.24f), P(b, sd * (hh + 0.18f), top - 0.24f), P(b, sd * (hh + 0.18f), top + 0.02f), right * sd, Cope); Q(m, P(a, sd * (hh + 0.18f), top - 0.24f), P(a, sd * hh, top - 0.24f), P(b, sd * hh, top - 0.24f), P(b, sd * (hh + 0.18f), top - 0.24f), Vector3.down, Cope); }
                }
            }
            // the sleepers
            if (det == 2)
                for (float s = Mathf.Ceil(s0 / 0.7f) * 0.7f; s < s1; s += 0.7f)
                {
                    var c = lp.At(s) - o; var d = lp.Dir(s); var r = Vector3.Cross(Vector3.up, new Vector3(d.x, 0, d.z).normalized); var u = Vector3.Cross(d, r);
                    foreach (float tr in new[] { -Rail.Apart, Rail.Apart }) { var was = m.Here; m.Onto(X(c + r * tr + u * -0.28f), X(r), X(u)); m.Box(-1.3f, 1.3f, 0, 0.135f, -0.125f, 0.125f, Timber); m.Here = was; }
                }
            // the arches: every span whose middle is in this length
            foreach (var run in Runs[loop])
            {
                float L = run.Span;
                for (int k = 0; k < run.spans; k++)
                {
                    float c = Mathf.Repeat(run.s0 + (k + 0.5f) * L, lp.length); if (c < s0 || c >= s1) continue; Span(m, lp, o, run.s0 + k * L, L, det, ground, k == 0, k == run.spans - 1);
                }
            }
            return m;
        }

        /// <summary>One arch with the half piers at both its ends (the next span brings the other halves), the deck over it, its parapets.</summary>
        static void Span(Mason m, Rail.Loop lp, Vector3 o, float from, float L, int det, System.Func<float, float, float> ground, bool first, bool last)
        {
            const float W = 5.2f, deckDeep = 0.6f; float rad = (L - PierLong) / 2, crown = -Rail.Made - deckDeep - 0.9f, spring = crown - rad; int seg = det == 2 ? 20 : 8; float step = L / (seg + 4);
            Vector3 C(float u) => lp.At(from + u); Vector3 R(float u) { var d = lp.Dir(from + u); return Vector3.Cross(Vector3.up, new Vector3(d.x, 0, d.z).normalized); }
            Vector3 P(float u, float across, float up) => C(u) + R(u) * across + Vector3.up * up - o;
            // (the underside of the arch at a place along the span: the round between the piers, nothing over a pier)
            float Under(float u) { float x = u - L / 2; return Mathf.Abs(x) >= rad ? float.NegativeInfinity : spring + Mathf.Sqrt(rad * rad - x * x); }
            var us = new List<float> { 0, PierLong / 2 }; for (int k = 1; k < seg; k++) us.Add(PierLong / 2 + (L - PierLong) * k / seg); us.Add(L - PierLong / 2); us.Add(L);
            float gA = ground(C(0).x, C(0).z), gB = ground(C(L).x, C(L).z), foot = Mathf.Min(gA, gB) - 1.5f - C(L / 2).y;
            for (int k = 0; k + 1 < us.Count; k++)
            {
                float a = us[k], b = us[k + 1]; var right = R((a + b) / 2);
                // deck sides, string course, parapets with their coping
                foreach (int sd in new[] { -1, 1 })
                {
                    var outN = right * sd;
                    Q(m, P(a, sd * W, -Rail.Made - deckDeep), P(a, sd * W, -Rail.Made), P(b, sd * W, -Rail.Made), P(b, sd * W, -Rail.Made - deckDeep), outN, Masonry);
                    Q(m, P(a, sd * (W + 0.1f), -Rail.Made - 0.05f), P(a, sd * (W + 0.1f), -Rail.Made + 0.17f), P(b, sd * (W + 0.1f), -Rail.Made + 0.17f), P(b, sd * (W + 0.1f), -Rail.Made - 0.05f), outN, Cope);
                    Q(m, P(a, sd * W, -Rail.Made + 0.17f), P(a, sd * (W + 0.1f), -Rail.Made + 0.17f), P(b, sd * (W + 0.1f), -Rail.Made + 0.17f), P(b, sd * W, -Rail.Made + 0.17f), Vector3.up, Cope);
                    Q(m, P(a, sd * (W + 0.1f), -Rail.Made - 0.05f), P(a, sd * W, -Rail.Made - 0.05f), P(b, sd * W, -Rail.Made - 0.05f), P(b, sd * (W + 0.1f), -Rail.Made - 0.05f), Vector3.down, Cope);
                    float p0 = W - 0.38f, top = 0.72f;
                    Q(m, P(a, sd * W, -Rail.Made), P(a, sd * W, top), P(b, sd * W, top), P(b, sd * W, -Rail.Made), outN, Masonry); Q(m, P(a, sd * p0, -Rail.Made), P(a, sd * p0, top), P(b, sd * p0, top), P(b, sd * p0, -Rail.Made), -outN, Masonry);
                    Q(m, P(a, sd * (p0 - 0.05f), top), P(a, sd * (W + 0.05f), top), P(b, sd * (W + 0.05f), top), P(b, sd * (p0 - 0.05f), top), Vector3.down, Cope); Q(m, P(a, sd * (p0 - 0.05f), top + 0.14f), P(a, sd * (W + 0.05f), top + 0.14f), P(b, sd * (W + 0.05f), top + 0.14f), P(b, sd * (p0 - 0.05f), top + 0.14f), Vector3.up, Cope);
                    Q(m, P(a, sd * (W + 0.05f), top), P(a, sd * (W + 0.05f), top + 0.14f), P(b, sd * (W + 0.05f), top + 0.14f), P(b, sd * (W + 0.05f), top), outN, Cope); Q(m, P(a, sd * (p0 - 0.05f), top), P(a, sd * (p0 - 0.05f), top + 0.14f), P(b, sd * (p0 - 0.05f), top + 0.14f), P(b, sd * (p0 - 0.05f), top), -outN, Cope);
                    // the face under the deck: down to the arch, or over a pier down to the ground
                    float ua = Under(a + 0.0001f), ub = Under(b - 0.0001f); bool pier = float.IsNegativeInfinity(ua) || float.IsNegativeInfinity(ub);
                    float la = pier ? foot : ua, lb = pier ? foot : ub;
                    Q(m, P(a, sd * W, la), P(a, sd * W, -Rail.Made - deckDeep), P(b, sd * W, -Rail.Made - deckDeep), P(b, sd * W, lb), outN, Masonry);
                    if (pier && det == 2) { Q(m, P(a, sd * (W + 0.14f), foot), P(a, sd * (W + 0.14f), -Rail.Made - 0.05f), P(b, sd * (W + 0.14f), -Rail.Made - 0.05f), P(b, sd * (W + 0.14f), foot), outN, Ring); }
                    else if (!pier && det == 2)
                    {
                        // the ring of arch stones, standing a little proud of the face
                        float ra = Mathf.Min(ua + 0.5f, -Rail.Made - deckDeep), rb = Mathf.Min(ub + 0.5f, -Rail.Made - deckDeep);
                        Q(m, P(a, sd * (W + 0.06f), ua), P(a, sd * (W + 0.06f), ra), P(b, sd * (W + 0.06f), rb), P(b, sd * (W + 0.06f), ub), outN, Ring); Q(m, P(a, sd * W, ra), P(a, sd * (W + 0.06f), ra), P(b, sd * (W + 0.06f), rb), P(b, sd * W, rb), Vector3.up, Ring);
                    }
                }
                {
                    // the underside: the arch's barrel between the piers; a pier's two long faces
                    float ua = Under(a + 0.0001f), ub = Under(b - 0.0001f);
                    if (!float.IsNegativeInfinity(ua) && !float.IsNegativeInfinity(ub)) { var dn = (Vector3.down + lp.Dir(from + (a + b) / 2) * ((a + b) / 2 < L / 2 ? 0.6f : -0.6f)).normalized; Q(m, P(a, -W - 0.06f, ua), P(a, W + 0.06f, ua), P(b, W + 0.06f, ub), P(b, -W - 0.06f, ub), dn, Masonry); }
                }
            }
            // the piers' faces looking along the line (under the springing), and the wall that ends the viaduct in the bank
            foreach (var (u, look) in new[] { (PierLong / 2, 1f), (L - PierLong / 2, -1f) }) { var d = lp.Dir(from + u) * look; Q(m, P(u, -W - 0.14f, foot), P(u, -W - 0.14f, spring), P(u, W + 0.14f, spring), P(u, W + 0.14f, foot), d, Masonry); }
            if (det == 2) foreach (var (u0, u1) in new[] { (0f, PierLong / 2), (L - PierLong / 2, L) })
            {
                // (the springing course: a band round the pier's head)
                foreach (int sd in new[] { -1, 1 }) Q(m, P(u0, sd * (W + 0.2f), spring - 0.25f), P(u0, sd * (W + 0.2f), spring), P(u1, sd * (W + 0.2f), spring), P(u1, sd * (W + 0.2f), spring - 0.25f), R(u0) * sd, Cope);
            }
            if (first) Q(m, P(0, -W, foot), P(0, -W, -Rail.Made), P(0, W, -Rail.Made), P(0, W, foot), -lp.Dir(from), Masonry);
            if (last) Q(m, P(L, -W, foot), P(L, -W, -Rail.Made), P(L, W, -Rail.Made), P(L, W, foot), lp.Dir(from + L), Masonry);
            // the deck's top under the ballast's edges
            Q(m, P(0, -W, -Rail.Made), P(0, W, -Rail.Made), P(L, W, -Rail.Made), P(L, -W, -Rail.Made), Vector3.up, Paved);
        }

        void Update() { using (Hitches.Took("the railway's track")) Every(); }
        void Every()
        {
            if (_mat == null || Time.unscaledTime < _next || !Town.Town.Ready) return; _next = Time.unscaledTime + 0.3f; var eye = Together.Fly.Drone.Eye; int made = 0;
            foreach (var p in _all)
            {
                float d = Vector3.Distance(eye, p.mid); int want = d < NearAt ? 2 : d < FarAt ? 1 : 0;
                if (want == 0) { if (p.go != null && d > FarAt * 1.15f) { Destroy(p.near); Destroy(p.far); Destroy(p.go); p.go = null; p.near = p.far = null; } else if (p.r != null) p.r.enabled = false; continue; }
                if (p.go == null) { p.go = new GameObject($"{Rail.Loops[p.loop].id} {p.i}"); p.go.transform.SetParent(transform, false); p.go.transform.position = p.mid; p.f = p.go.AddComponent<MeshFilter>(); p.r = p.go.AddComponent<MeshRenderer>(); p.r.sharedMaterial = _mat; }
                var have = want == 2 ? p.near : p.far;
                if (have == null) { if (made >= (want == 2 ? 1 : 2)) { if (p.far != null) { p.f.sharedMesh = p.far; p.r.enabled = true; } continue; } made++; have = Shape(p.loop, p.i, want, Rail.GroundAt).Make("rail " + p.i, want == 2); /* (the near one is walked on: a mesh the game may not read again gets no solid surface) */ if (want == 2) p.near = have; else p.far = have; }
                if (p.f.sharedMesh != have) p.f.sharedMesh = have; p.r.enabled = true;
                bool solid = d < 170f && p.near != null; if (solid && p.c == null) { p.c = p.go.AddComponent<MeshCollider>(); p.c.sharedMesh = p.near; } else if (!solid && p.c != null && d > 220f) { Destroy(p.c); p.c = null; }
                if (want == 1 && p.near != null && d > NearAt * 1.6f) { Destroy(p.near); p.near = null; }
            }
        }
    }
}
