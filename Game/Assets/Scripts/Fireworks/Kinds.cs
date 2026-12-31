using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>A sound of a show: which (FireSounds), when (seconds from the show's start), where, how loud. Whoever hears it hears it as late as sound takes to come.</summary>
    public sealed class Noise { public string what; public float start; public Vector3 at; public float loud = 1f, pitch = 1f; }

    /// <summary>What a kind is given to make one firework: where its box stands, its colors, and somewhere to put bursts and sounds.
    /// Made away from the main thread: sums only, nothing of Unity's but its vectors and colors.</summary>
    public sealed class Shot
    {
        public Item item; public Vector3 box; public float yaw; public System.Random rng; public Color A, B, C; public Stars picture, before;
        /// <summary>When it is lit (seconds from the show's start), how large (1: a round some 70 m across), and how long a rocket climbs.</summary>
        public float lit, size = 1f, rise = 2.4f; public Vector3 top;
        public readonly List<Burst> bursts = new List<Burst>(); public readonly List<Noise> noises = new List<Noise>();

        public float Any(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        /// <summary>A direction, any, evenly over the ball.</summary>
        public Vector3 Way() { float y = Any(-1, 1), a = Any(0, Mathf.PI * 2), r = Mathf.Sqrt(1 - y * y); return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
        /// <summary>The i-th of n directions, evenly over the ball with a little disorder: a round without holes.</summary>
        public Vector3 Even(int i, int n, float loose = 0.06f) { float y = 1 - 2 * (i + 0.5f) / n, a = i * 2.3999632f, r = Mathf.Sqrt(1 - y * y); return (new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) + Way() * loose).normalized; }

        /// <summary>A burst that opens "after" seconds from the lighting.</summary>
        public Burst Add(Vector3 at, float after) { var b = new Burst { at = at, start = lit + after, glow = A }; bursts.Add(b); return b; }
        public void Sound(string what, float after, Vector3 at, float loud = 1f, float pitch = 1f)
        {
            // (a small round cracks higher, a large one booms lower, a giant has the great boom)
            if (what == "open") { if (size >= 1.35f) { what = "boom"; pitch *= Mathf.Clamp(1.12f - 0.08f * size, 0.85f, 1f); loud = Mathf.Max(loud, 1f); } else pitch *= Mathf.Clamp(1.34f - 0.34f * size, 0.9f, 1.25f); }
            noises.Add(new Noise { what = what, start = lit + after, at = at, loud = loud, pitch = pitch });
        }

        /// <summary>The climb from the box to "to", with sparks let fall on the way; arrives "rise" seconds after "after".</summary>
        public void Climb(Vector3 to, float after = 0f, Color? of = null, float thick = 1f)
        {
            var c = of ?? Color.Lerp(A, new Color(1f, 0.82f, 0.5f), 0.6f); var b = Add(box, after); b.light = 0f; b.open = Burst.Softest; b.joints = 8; float k = 2.6f / rise; var d = to - box; var way = d * k / (1 - Mathf.Exp(-k * rise));
            b.stars.Add(new Star { way = way, drag = k, life = rise * 1.25f, size = 0.9f * thick, tail = 0.5f, a = c * 1.2f, b = c * 0.5f });
            for (int i = 0; i < 46; i++) { float t = rise * (0.04f + 0.9f * i / 46f); var p = way * (1 - Mathf.Exp(-k * t)) / k; b.stars.Add(new Star { from = p, way = way * Mathf.Exp(-k * t) * 0.12f + Way() * 1.6f, drag = 1.2f, fall = 0.25f, delay = t, life = Any(1.3f, 2.2f), size = 0.3f * thick, a = c * 0.8f, b = new Color(0.8f, 0.3f, 0.1f) * 0.6f }); }
            Sound("lift", after, box, 0.7f); Sound("climb", after + 0.1f, Vector3.Lerp(box, to, 0.4f), 0.35f, Any(0.9f, 1.1f));
        }
    }

    /// <summary>A kind of firework.</summary>
    public sealed class Kind
    {
        public string id, name, group, about; public float rise = 2.4f, height = 170f, lasts = 6f; public string a = "#FFD27A", b = "#FF7A4A", c = "#FFF2D0";
        /// <summary>Stands on the ground at its box instead of climbing; has a picture; writes words.</summary>
        public bool ground, picture, words; public Action<Shot> make;
    }

    /// <summary>All there is to send up. The list is put together from the files Kinds.*.cs, one method for each group (Add...).</summary>
    public static partial class Kinds
    {
        static List<Kind> _all; static Dictionary<string, Kind> _by;
        public static IReadOnlyList<Kind> All { get { Load(); return _all; } }
        public static Kind Of(string id) { Load(); return id != null && _by.TryGetValue(id, out var k) ? k : _by["peony"]; }
        static readonly object _lock = new object();
        static void Load() { lock (_lock) { if (_by != null) return; var all = new List<Kind>(); AddPictures(all); AddRounds(all); AddMore(all); _all = all; _by = all.ToDictionary(k => k.id); } }
        static partial void AddMore(List<Kind> to);

        /// <summary>Seconds from the lighting until the last of it is gone.</summary>
        public static float Lasts(Item i) { var k = Of(i.kind); return (i.glide ? Glides - 1.6f : k.ground ? 0f : k.rise) + k.lasts + (k.picture || k.words ? i.hold : 0f) + Mathf.Max(0, i.count - 1) * i.gap; }

        public static Color Paint(string s, string els) { if (string.IsNullOrEmpty(s) || !Html(s, out var c)) Html(els, out c); return c; }
        static bool Html(string s, out Color c)      // (ColorUtility is for the main thread only)
        {
            c = Color.white; if (s == null || s.Length != 7 || s[0] != '#' || !int.TryParse(s.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out int v)) return false; c = new Color((v >> 16) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f); return true;
        }

        /// <summary>Everything one item of a show sends up. Safe on any thread.</summary>
        public static List<Shot> Make(Item i, Vector3 box, float yaw, Stars picture, Stars before)
        {
            var k = Of(i.kind); var made = new List<Shot>(); int n = Mathf.Clamp(i.count, 1, 60); var rng = new System.Random(i.seed);
            for (int j = 0; j < n; j++)
            {
                var s = new Shot { item = i, box = box, yaw = yaw, rng = new System.Random(rng.Next()), A = Paint(i.a, k.a).linear, B = Paint(i.b, k.b).linear, C = Paint(i.c, k.c).linear, picture = picture, before = before, lit = i.at + j * Mathf.Max(0.15f, i.gap), size = Mathf.Clamp(i.size, 0.2f, 3f), rise = k.rise };
                float h = k.height * Mathf.Clamp(i.height, 0.2f, 2.5f) * (n > 1 ? s.Any(0.92f, 1.08f) : 1f), lean = Mathf.Clamp(i.lean, 0f, 60f) * Mathf.Deg2Rad, w = (yaw + i.way) * Mathf.Deg2Rad;
                if (n > 1) { lean += s.Any(0f, 0.07f); w += s.Any(-0.5f, 0.5f); }
                s.top = box + new Vector3(Mathf.Sin(w) * Mathf.Sin(lean), Mathf.Cos(lean), Mathf.Cos(w) * Mathf.Sin(lean)) * h; if (k.ground) s.top = box;
                try { k.make(s); } catch (Exception e) { Debug.LogWarning($"[Fireworks] {k.id}: {e.Message}"); }
                foreach (var b in s.bursts) Spread(b); made.Add(s);
            }
            return made;
        }

        /// <summary>For all that opens from one point: its stars start a little way out already, on a small ball about it, and come to rest where they would have. So no star after star runs through the one spot in the middle.
        /// And all that flies is drawn out a little along its way while it is quick (see Burst.drawn).</summary>
        static void Spread(Burst b)
        {
            if (b.road != null) return; if (b.drawn == 0) b.drawn = 0.07f; const float ahead = 0.09f;
            for (int i = 0; i < b.stars.Count; i++) { var s = b.stars[i]; if (s.drag < 1.2f || s.way.sqrMagnitude < 144f) continue; s.from += s.way * ahead; s.way *= 1 - ahead * s.drag; b.stars[i] = s; }
        }

        static void AddPictures(List<Kind> to)
        {
            to.Add(new Kind { id = "picture", name = "Picture", group = "Pictures", about = "One of your frames, drawn across the sky in stars.", picture = true, height = 215f, lasts = 5.3f, make = Picture });
        }

        /// <summary>A frame in the sky: its stars fly out of the middle, hang as the picture for as long as they are told to, then droop and go out. When the
        /// next frame glides out of this one, its own item takes these stars over where they hang, with their light, and carries them on to their new places.</summary>
        static void Picture(Shot s)
        {
            var pic = s.picture; if (pic == null || pic.Count == 0) return; float R = 82f * s.size, hold = Mathf.Clamp(s.item.hold, 1f, 30f), after = s.item.glide ? 0f : s.rise; if (!s.item.glide) s.Climb(s.top); const float k = 2.6f, pass = 1f; bool glides = s.item.glide && s.before != null && s.before.Count > 0;
            // (when the next one glides out of this one: this one goes out in its place in the second in which that one comes up there, by the same measure)
            float until = s.item.until > 0 ? s.item.until - after : 0; bool hands = until > 0 && until < 45f; if (hands) until = Mathf.Max(1.2f, until); float takes = !glides ? 1.6f : hands ? Mathf.Clamp(until * 0.78f, 1.6f, Glides) : Glides, stands = takes + hold;
            var b = s.Add(s.top, after); b.faces = true; b.open = s.item.glide ? pass : 1.1f; b.hands = hands; b.hang = hands ? until + pass + 9f : stands; b.keep = hands ? until / (until + pass) : (stands - 0.2f) / (stands + 2.8f); b.light = 0.9f; b.bright = 1.25f; Vector3 mean = Vector3.zero; int n = pic.Count; float Life() => hands ? until + pass : stands + s.Any(2.2f, 3.6f);
            for (int i = 0; i < n; i++) { var c = ((Color)pic.color[i]).linear; mean += new Vector3(c.r, c.g, c.b); }
            if (!glides) for (int i = 0; i < n; i++)
                {
                    var c = ((Color)pic.color[i]).linear; var to = new Vector3(pic.at[i].x, pic.at[i].y, 0) * R;
                    b.stars.Add(new Star { way = to * k + Vector3.forward * s.Any(-3f, 3f), drag = k, fall = 0.22f, life = Life(), size = 0.8f * s.size * pic.size[i], tail = i % 3 == 0 ? 0.35f : 0f, a = c, b = hands ? c : Color.Lerp(c, s.B, 0.35f) });
                }
            else
            {
                // every star of the old picture goes somewhere and every place of the new one is filled: where several set out from one star or meet in one, they share its light
                Match(s.before.at, pic.at, out var ia, out var ib); int all = ia.Length; var outOf = new int[s.before.Count]; var into = new int[n]; for (int i = 0; i < all; i++) { outOf[ia[i]]++; into[ib[i]]++; }
                float was = s.size, up = 0; if (s.item.from != null) { was = Mathf.Clamp(s.item.from.size, 0.2f, 3f); up = Of(s.item.kind).height * (Mathf.Clamp(s.item.from.height, 0.2f, 2.5f) - Mathf.Clamp(s.item.height, 0.2f, 2.5f)); } float turn = s.Any(0, Mathf.PI * 2); var along = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                b.flow = new Vector2(0.14f, 0.5f); b.drawn = 0.3f; float first = takes * 0.12f, apart = takes * 0.24f, each = takes - first - apart; for (int i = 0; i < all; i++)
                {
                    int p = ia[i], q = ib[i]; var from = new Vector3(s.before.at[p].x, s.before.at[p].y, 0) * (82f * was) + Vector3.up * up; var to = new Vector3(pic.at[q].x, pic.at[q].y, 0) * R; float z0 = 0.8f * was * s.before.size[p], z1 = 0.8f * s.size * pic.size[q], z = Mathf.Max(z0, z1); float wave = Mathf.Clamp01(0.5f + 0.5f * Vector2.Dot(s.before.at[p], along));
                    b.stars.Add(new Star { from = from, drag = k, fall = 0.22f, life = Life(), size = z, a = Dim(((Color)s.before.color[p]).linear, z0 * z0 / (z * z * outOf[p])), b = Dim(((Color)pic.color[q]).linear, z1 * z1 / (z * z * into[q])), glide = to - from, glideAt = first + apart * (0.6f * wave + s.Any(0f, 0.4f)), glideFor = each });
                }
            }
            mean /= n; float m = Mathf.Max(mean.x, Mathf.Max(mean.y, mean.z)); b.glow = m > 0.001f ? new Color(mean.x / m, mean.y / m, mean.z / m).gamma : Color.white; if (!glides) s.Sound("open", after, s.top, 0.8f, 0.9f);
        }
        static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        /// <summary>Seconds a picture takes to glide out of the one before it, from the first star that leaves to the last that arrives.</summary>
        public const float Glides = 3.5f;

        /// <summary>Which star of the old picture goes to which place of the new: both are halved again and again, across or up, and half goes to half. So every star has a short way, and neighbors stay neighbors.
        /// The larger number of the two is the number of pairs; each star of either picture is in one of them at least.</summary>
        static void Match(Vector2[] was, Vector2[] now, out int[] ia, out int[] ib)
        {
            int n = Mathf.Max(was.Length, now.Length); var a = new int[n]; var b = new int[n]; for (int i = 0; i < n; i++) { a[i] = (int)((long)i * was.Length / n); b[i] = (int)((long)i * now.Length / n); } var key = new float[n];
            void Half(int lo, int hi)
            {
                if (hi - lo < 2) return; float x0 = 9, x1 = -9, y0 = 9, y1 = -9, u0 = 9, u1 = -9, v0 = 9, v1 = -9; for (int i = lo; i < hi; i++) { var p = was[a[i]]; var q = now[b[i]]; x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); u0 = Mathf.Min(u0, q.x); u1 = Mathf.Max(u1, q.x); v0 = Mathf.Min(v0, q.y); v1 = Mathf.Max(v1, q.y); }
                bool across = x1 - x0 + u1 - u0 >= y1 - y0 + v1 - v0; for (int i = lo; i < hi; i++) key[i] = across ? was[a[i]].x : was[a[i]].y; Array.Sort(key, a, lo, hi - lo); for (int i = lo; i < hi; i++) key[i] = across ? now[b[i]].x : now[b[i]].y; Array.Sort(key, b, lo, hi - lo); int mid = (lo + hi) / 2; Half(lo, mid); Half(mid, hi);
            }
            Half(0, n);
            // (then any two whose ways are shorter the other way round change places, many times over: no straight seams stay where the halves met)
            var rng = new System.Random(7); for (int round = 0; round < 120; round++) for (int i = 0; i < n; i++) { int j = round % 3 == 0 ? rng.Next(n) : (i + 1 + rng.Next(round % 3 == 1 ? 40 : 400)) % n; var p = was[a[i]]; var q = was[a[j]]; var u = now[b[i]]; var v = now[b[j]]; if ((p.x - q.x) * (u.x - v.x) + (p.y - q.y) * (u.y - v.y) < 0) (b[i], b[j]) = (b[j], b[i]); }
            ia = a; ib = b;
        }
        /// <summary>For each star of the new picture one of the old, when both have as many.</summary>
        static int[] Pairs(Stars was, Stars now) { Match(was.at, now.at, out var a, out var b); var to = new int[now.Count]; for (int i = 0; i < b.Length; i++) to[b[i]] = a[i]; return to; }

        /// <summary>The first few, to measure the others by.</summary>
        static void AddRounds(List<Kind> to)
        {
            to.Add(new Kind { id = "peony", name = "Peony", group = "Rounds", about = "A full round ball of stars that turns from one color to another as it opens.", make = s =>
            {
                s.Climb(s.top); var b = s.Add(s.top, s.rise); float v = 78f * s.size; int n = 340; for (int i = 0; i < n; i++) { float w = i % 4 == 0 ? 0.55f : 1f; b.stars.Add(new Star { way = s.Even(i, n) * v * w * s.Any(0.95f, 1.05f), drag = 2.1f, fall = 0.35f, life = s.Any(3.4f, 4.6f), size = 0.75f * s.size, tail = 0.16f, a = w < 1 ? s.C : s.A, b = w < 1 ? s.A : s.B }); }
                s.Sound("open", s.rise, s.top, 1f);
            } });
            to.Add(new Kind { id = "chrysanthemum", name = "Chrysanthemum", group = "Rounds", about = "A round ball whose stars all draw long, fine tails.", a = "#FFB3D9", b = "#C06BFF", make = s =>
            {
                s.Climb(s.top); var b = s.Add(s.top, s.rise); b.joints = 8; float v = 88f * s.size; int n = 240; for (int i = 0; i < n; i++) b.stars.Add(new Star { way = s.Even(i, n) * v * s.Any(0.96f, 1.04f), drag = 2f, fall = 0.4f, life = s.Any(3.8f, 5f), size = 0.6f * s.size, tail = 0.8f, a = s.A, b = s.B });
                s.Sound("open", s.rise, s.top, 1f);
            } });
            to.Add(new Kind { id = "willow", name = "Golden willow", group = "Rounds", about = "Gold that hangs in long branches and sinks almost to the ground.", a = "#FFC766", b = "#D9822B", lasts = 9f, height = 200f, make = s =>
            {
                s.Climb(s.top); var b = s.Add(s.top, s.rise); b.joints = 14; b.open = 1.2f; float v = 62f * s.size; int n = 170; for (int i = 0; i < n; i++) { var w = s.Even(i, n); w.y = w.y * 0.7f + 0.25f; b.stars.Add(new Star { way = w * v * s.Any(0.9f, 1.05f), drag = 1.25f, fall = 1.1f, life = s.Any(6.5f, 8.5f), size = 0.5f * s.size, tail = 2.6f, a = s.A, b = s.B }); }
                s.Sound("open", s.rise, s.top, 0.9f, 0.8f);
            } });
        }
    }
}
