using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using Together.Phone;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>Pictures on sails and flags: the flags and sail patterns the yard has (drawn here, so they are sharp at any size), and one's own, painted by hand or chosen
    /// from a file, kept and passed on as the photos in frames are (Phone/PhotoPrints): by their fingerprint, everybody in the room gets each once.</summary>
    public static class ShipPictures
    {
        // ------------------------------------------------------------------ own pictures

        static NetGame _net; static readonly Dictionary<string, float> _asked = new Dictionary<string, float>();
        internal static void Register() { if (!NetGame.Headless) Ahead(); }
        /// <summary>Told off and on by the one who shows pictures: the room may be another one now.</summary>
        internal static void Tick() { var n = NetGame.Instance; if (n == _net) return; if (_net != null) _net.EnvelopeReceived -= Heard; _net = n; if (_net != null) _net.EnvelopeReceived += Heard; }
        static void Heard(byte from, string kind, string header, byte[] data)
        {
            if (kind == "ship.pic")
            {
                if (!PhotoPrints.Good(header) || data == null || data.Length < 32 || data.Length > 3000000 || PhotoPrints.Hash(data) != header) return; bool asked = _asked.ContainsKey(header); if (!Kitchen.Decides && from != RelayProtocol.HostId && !asked) { }      // (a friend's new sail comes straight from them)
                PhotoPrints.Store(header, data); foreach (var s in Ship.All) if (s != null && s.state != null && (s.state.look.sailPicture == header || s.state.look.flagPicture == header)) s.LookAgain();
            }
            else if (kind == "ship.want" && Kitchen.Decides && PhotoPrints.Good(header)) { var b = PhotoPrints.Bytes(header); if (b != null) _net.SendEnvelope(from, "ship.pic", header, b, big: true); }
        }
        /// <summary>A picture of mine (the bytes of a jpg or png): kept, sent to everybody. Its fingerprint, or null if it isn't one.</summary>
        public static string Keep(byte[] picture)
        {
            var jpg = PhotoPrints.Prepare(picture); if (jpg == null) return null; string hash = PhotoPrints.Hash(jpg); PhotoPrints.Store(hash, jpg); Tick(); if (_net != null && _net.InRoom) _net.SendEnvelope(NetGame.Everyone, "ship.pic", hash, jpg, big: true); return hash;
        }
        /// <summary>The picture, if this computer has it; else the host is asked for it and it comes in a while.</summary>
        public static Texture2D Of(string hash)
        {
            if (!PhotoPrints.Good(hash)) return null; var t = PhotoPrints.Texture(hash); if (t != null) return t; Tick();
            if (_net != null && _net.InRoom && (!_asked.TryGetValue(hash, out float at) || Time.unscaledTime - at > 20f)) { _asked[hash] = Time.unscaledTime; _net.SendEnvelope(_net.IsHost ? NetGame.Everyone : RelayProtocol.HostId, "ship.want", hash); } return null;
        }

        // ------------------------------------------------------------------ drawing with shapes: how far a point is outside of one (below 0: inside)

        delegate float Shape(float x, float y);
        static float C(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
        static float E(float x, float y, float cx, float cy, float a, float b) { float k = Mathf.Sqrt((x - cx) * (x - cx) / (a * a) + (y - cy) * (y - cy) / (b * b)); return (k - 1) * Mathf.Min(a, b); }
        static float L(float x, float y, float ax, float ay, float bx, float by, float r) { float dx = bx - ax, dy = by - ay, t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / Mathf.Max(1e-6f, dx * dx + dy * dy)); return C(x, y, ax + dx * t, ay + dy * t, r); }
        static float B(float x, float y, float cx, float cy, float a, float b, float r = 0) { float dx = Mathf.Abs(x - cx) - a + r, dy = Mathf.Abs(y - cy) - b + r; return Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(0, Mathf.Max(dx, dy)) - r; }
        // (these are asked for every dot of a picture, so none of the usual ones makes a list of its shapes)
        static float Or(float a, float b) => a < b ? a : b; static float Or(float a, float b, float c) => Or(Or(a, b), c); static float Or(float a, float b, float c, float d) => Or(Or(a, b), Or(c, d)); static float Or(float a, float b, float c, float d, float e) => Or(Or(a, b, c, d), e); static float Or(float a, float b, float c, float d, float e, float f) => Or(Or(a, b, c, d), Or(e, f)); static float Or(float a, float b, float c, float d, float e, float f, float g) => Or(Or(a, b, c, d), Or(e, f, g));
        static float But(float a, float b) => Mathf.Max(a, -b); static float And(float a, float b) => Mathf.Max(a, b);
        static float StarS(float x, float y, float cx, float cy, float r, int n, float inner) { float dx = x - cx, dy = y - cy, a = Mathf.Atan2(dx, dy), k = Mathf.PI / n; a = Mathf.Abs(Mathf.Repeat(a + k, 2 * k) - k); float l = Mathf.Sqrt(dx * dx + dy * dy); Vector2 p = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * l, o = new Vector2(0, r), i = new Vector2(Mathf.Sin(k), Mathf.Cos(k)) * r * inner; var e = i - o; var n2 = new Vector2(-e.y, e.x).normalized; float s = Vector2.Dot(p - o, n2); return -s * Mathf.Sign(Vector2.Dot(-o, n2)); }
        static float Bone(float x, float y, float ax, float ay, float bx, float by, float r) { var d = new Vector2(bx - ax, by - ay).normalized; var n = new Vector2(-d.y, d.x) * r * 1.15f; return Or(L(x, y, ax, ay, bx, by, r), C(x, y, ax + n.x, ay + n.y, r * 1.45f), C(x, y, ax - n.x, ay - n.y, r * 1.45f), C(x, y, bx + n.x, by + n.y, r * 1.45f), C(x, y, bx - n.x, by - n.y, r * 1.45f)); }
        static float Sock(float x, float y, float cx, float cy, float s, int way) { x = (x - cx) * way / s; y = (y - cy) / s; return Or(B(x, y, 0, 0.28f, 0.17f, 0.42f, 0.09f), L(x, y, 0f, -0.16f, 0.36f, -0.24f, 0.18f)) * s; }
        static float Skull(float x, float y, float cy = 0.1f) => But(But(But(But(Or(E(x, y, 0, cy + 0.1f, 0.33f, 0.31f), B(x, y, 0, cy - 0.17f, 0.19f, 0.13f, 0.05f)), E(x, y, -0.13f, cy + 0.05f, 0.085f, 0.1f)), E(x, y, 0.13f, cy + 0.05f, 0.085f, 0.1f)), Or(L(x, y, 0, cy - 0.03f, -0.02f, cy - 0.09f, 0.022f), L(x, y, 0, cy - 0.03f, 0.02f, cy - 0.09f, 0.022f))), Or(B(x, y, -0.06f, cy - 0.24f, 0.011f, 0.06f), Or(B(x, y, 0.06f, cy - 0.24f, 0.011f, 0.06f), B(x, y, 0, cy - 0.24f, 0.011f, 0.06f))));

        class Layer { public Shape s; public Color c; }
        static Color H(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static readonly Color Black = H("17151b"), White = H("f1ebdc"), Red = H("a8232c"), Gold = H("e0b04a"), Navy = H("1d2b4d"), Teal = H("1f7a78"), Plum = H("5b2358"), Pink = H("e78ab4"), Green = H("2f5a37"), Sky = H("86b8d6");

        /// <summary>The flags the yard has sewn: id, name, ground, what is on it (x -0.8..0.8 from the mast outward, y -0.5..0.5).</summary>
        static readonly (string id, string name, Color ground, Func<Layer[]> on)[] FlagBook =
        {
            ("skull", "Skull and bones", Black, () => new[] { new Layer { c = White, s = (x, y) => { x *= 1.14f; y = y * 1.14f + 0.04f; return Or(Bone(x, y, -0.42f, -0.36f, 0.42f, -0.08f, 0.042f), Bone(x, y, -0.42f, -0.08f, 0.42f, -0.36f, 0.042f)); } }, new Layer { c = Black, s = (x, y) => { x *= 1.14f; y = y * 1.14f + 0.04f; return Or(E(x, y, 0, 0.2f, 0.36f, 0.34f), B(x, y, 0, -0.07f, 0.22f, 0.16f, 0.05f)); } }, new Layer { c = White, s = (x, y) => Skull(x * 1.14f, y * 1.14f + 0.04f) } }),
            ("socks", "Crossed socks", Plum, () => new[] { new Layer { c = Gold, s = (x, y) => Sock(x, y, -0.06f, 0f, 0.62f, 1) }, new Layer { c = Plum, s = (x, y) => Sock(x + 0.02f, y, 0.06f, 0f, 0.62f, -1) - 0.025f }, new Layer { c = Pink, s = (x, y) => Sock(x + 0.02f, y, 0.06f, 0f, 0.62f, -1) }, new Layer { c = White, s = (x, y) => Or(B(x, y, -0.06f, 0.36f, 0.115f, 0.04f, 0.01f), B(x, y, 0.04f, 0.36f, 0.115f, 0.04f, 0.01f)) } }),
            ("cutlass", "Crossed cutlasses", Red, () => { return new[] { new Layer { c = White, s = (x, y) => Or(L(x, y, -0.36f, 0.34f, 0.28f, -0.26f, 0.034f), L(x, y, 0.36f, 0.34f, -0.28f, -0.26f, 0.034f)) }, new Layer { c = Gold, s = (x, y) => Or(L(x, y, 0.2f, -0.3f, 0.34f, -0.18f, 0.026f), L(x, y, -0.2f, -0.3f, -0.34f, -0.18f, 0.026f), L(x, y, 0.28f, -0.26f, 0.38f, -0.36f, 0.036f), L(x, y, -0.28f, -0.26f, -0.38f, -0.36f, 0.036f)) } }; }),
            ("hourglass", "Hourglass", Black, () => new[] { new Layer { c = White, s = (x, y) => And(Mathf.Abs(x) - 0.05f - Mathf.Abs(y) * 0.62f, Mathf.Abs(y) - 0.31f) }, new Layer { c = Red, s = (x, y) => And(Mathf.Abs(x) - Mathf.Abs(y) * 0.62f, Or(And(y - 0.14f, -y), And(y + 0.17f, -y - 0.31f))) }, new Layer { c = Gold, s = (x, y) => Or(B(x, y, 0, 0.35f, 0.29f, 0.035f, 0.02f), B(x, y, 0, -0.35f, 0.29f, 0.035f, 0.02f)) } }),
            ("heart", "Bold heart", Navy, () => new[] { new Layer { c = Red, s = (x, y) => Or(C(x, y, -0.135f, 0.11f, 0.17f), C(x, y, 0.135f, 0.11f, 0.17f), And(Mathf.Abs(x) * 0.76f + (-y) * 0.65f - 0.2f, Mathf.Max(y, -y - 0.34f))) }, new Layer { c = White, s = (x, y) => Or(L(x, y, -0.48f, -0.3f, 0.44f, 0.26f, 0.022f), L(x, y, -0.41f, -0.36f, -0.47f, -0.2f, 0.022f)) } }),
            ("moon", "Moon and star", Navy, () => new[] { new Layer { c = White, s = (x, y) => But(C(x, y, -0.08f, 0, 0.33f), C(x, y, 0.07f, 0.06f, 0.28f)) }, new Layer { c = Gold, s = (x, y) => StarS(x, y, 0.22f, 0.08f, 0.15f, 5, 0.42f) } }),
            ("otter", "Otter's paw", Teal, () => new[] { new Layer { c = White, s = (x, y) => Or(E(x, y, 0, -0.12f, 0.21f, 0.17f), E(x, y, -0.25f, 0.06f, 0.075f, 0.1f), E(x, y, -0.09f, 0.19f, 0.08f, 0.11f), E(x, y, 0.09f, 0.19f, 0.08f, 0.11f), E(x, y, 0.25f, 0.06f, 0.075f, 0.1f)) } }),
            ("compass", "Compass rose", White, () => new[] { new Layer { c = Navy, s = (x, y) => But(C(x, y, 0, 0, 0.36f), C(x, y, 0, 0, 0.32f)) }, new Layer { c = Gold, s = (x, y) => { float a = 0.7071f; return StarS(a * (x + y), a * (y - x), 0, 0, 0.3f, 4, 0.3f); } }, new Layer { c = Red, s = (x, y) => StarS(x, y, 0, 0, 0.44f, 4, 0.24f) } }),
            ("anchor", "Anchor", H("23456b"), () => new[] { new Layer { c = White, s = (x, y) => Or(But(C(x, y, 0, 0.31f, 0.085f), C(x, y, 0, 0.31f, 0.045f)), B(x, y, 0, -0.02f, 0.032f, 0.27f), B(x, y, 0, 0.16f, 0.17f, 0.03f, 0.02f), And(But(C(x, y, 0, -0.02f, 0.34f), C(x, y, 0, 0.02f, 0.29f)), y + 0.1f), C(x, y, -0.31f, -0.1f, 0.055f), C(x, y, 0.31f, -0.1f, 0.055f)) } }),
            ("crow", "The crow", H("c9b88f"), () => new[] { new Layer { c = Black, s = (x, y) => Or(E(x, y, 0, -0.04f, 0.13f, 0.22f), C(x, y, 0.02f, 0.21f, 0.095f), And(And(C(x, y, -0.3f, -0.06f, 0.34f), -C(x, y, -0.36f, -0.24f, 0.32f)), x + 0.02f), And(And(C(x, y, 0.3f, -0.06f, 0.34f), -C(x, y, 0.36f, -0.24f, 0.32f)), -x + 0.02f), L(x, y, 0.09f, 0.22f, 0.18f, 0.18f, 0.02f), L(x, y, 0, -0.2f, 0, -0.38f, 0.055f)) } }),
            ("wave", "The long wave", Sky, () => new[] { new Layer { c = Teal, s = (x, y) => y + 0.06f - 0.055f * Mathf.Sin(x * 9f) }, new Layer { c = Navy, s = (x, y) => y + 0.24f - 0.055f * Mathf.Sin(x * 9f + 1.9f) }, new Layer { c = White, s = (x, y) => C(x, y, 0.36f, 0.27f, 0.11f) } }),
            ("sun", "Rising sun", H("d8622f"), () => new[] { new Layer { c = Gold, s = (x, y) => Or(And(C(x, y, 0, -0.2f, 0.24f), -y - 0.2f), And(And(C(x, y, 0, -0.2f, 0.58f), -C(x, y, 0, -0.2f, 0.29f)), Mathf.Max(-y - 0.2f, 0.04f - Mathf.Abs(Mathf.Repeat(Mathf.Atan2(y + 0.2f, x) / Mathf.PI * 9f, 1f) - 0.5f) * 0.16f - 0.01f))) }, new Layer { c = Plum, s = (x, y) => y + 0.21f } }),
            ("stag", "Stag of the wood", Green, () => { float Half(float x, float y) { x = Mathf.Abs(x); return Or(L(x, y, 0.05f, 0.04f, 0.2f, 0.18f, 0.024f), L(x, y, 0.2f, 0.18f, 0.2f, 0.38f, 0.02f), L(x, y, 0.2f, 0.2f, 0.33f, 0.31f, 0.018f), L(x, y, 0.11f, 0.1f, 0.09f, 0.28f, 0.018f), E(x, y, 0.15f, -0.02f, 0.085f, 0.035f)); } return new[] { new Layer { c = Gold, s = (x, y) => Or(Half(x, y), E(x, y, 0, -0.14f, 0.1f, 0.2f)) } }; }),
            ("kraken", "Kraken", H("2a1838"), () => { float Arm(float x, float y, float a) { float best = 9; float px = 0, py = 0.02f; for (int i = 1; i <= 9; i++) { float t = i / 9f, qx = Mathf.Sin(a) * t * 0.42f + Mathf.Sin(t * 5f + a * 3) * 0.05f * t, qy = 0.02f - Mathf.Cos(a) * t * 0.42f; best = Mathf.Min(best, L(x, y, px, py, qx, qy, Mathf.Lerp(0.045f, 0.012f, t))); px = qx; py = qy; } return best; } return new[] { new Layer { c = H("d56a5b"), s = (x, y) => Or(E(x, y, 0, 0.2f, 0.17f, 0.23f), Arm(x, y, -1.25f), Arm(x, y, -0.75f), Arm(x, y, -0.25f), Arm(x, y, 0.25f), Arm(x, y, 0.75f), Arm(x, y, 1.25f)) }, new Layer { c = White, s = (x, y) => Or(C(x, y, -0.07f, 0.1f, 0.036f), C(x, y, 0.07f, 0.1f, 0.036f)) } }; }),
            ("wanderer", "The eighth mark", H("8c8579"), () => new[] { new Layer { c = H("efe6d2"), s = (x, y) => { float d = 9; for (int i = 1; i < 8; i++) { float a = Mathf.PI / 2 - i * Mathf.PI / 4; d = Mathf.Min(d, C(x, y, Mathf.Cos(a) * 0.32f, Mathf.Sin(a) * 0.32f, 0.066f)); } return d; } }, new Layer { c = H("5f594f"), s = (x, y) => But(C(x, y, 0, 0.32f, 0.072f), C(x, y, 0, 0.32f, 0.05f)) } }),
            ("stripes", "Merchant stripes", White, () => new[] { new Layer { c = H("2c5b8a"), s = (x, y) => Mathf.Abs(Mathf.Repeat(y + 0.5f, 0.4f) - 0.2f) - 0.1f } }),
        };
        public static IEnumerable<(string id, string name)> Flags => FlagBook.Select(f => (f.id, f.name));
        static readonly Dictionary<string, Texture2D> _made = new Dictionary<string, Texture2D>();

        static readonly ConcurrentDictionary<string, Color32[]> _ahead = new ConcurrentDictionary<string, Color32[]>(); static bool _aheadAsked;
        /// <summary>The yard's flags are drawn before anybody asks for one, on another thread and once the start is well over; showing one then only hands it to the picture card.</summary>
        static async void Ahead()
        {
            if (_aheadAsked) return; _aheadAsked = true; var all = FlagBook.Select(f => ("flag " + f.id, f.ground, on: f.on())).ToList();
            try { await Task.Delay(60000); await Task.Run(() => { foreach (var (k, ground, on) in all) if (!_shown.ContainsKey(k)) _ahead[k] = Dots(FlagW, FlagH, ground, on, true, false); }); } catch (Exception e) { Debug.LogWarning("[Ships] flags ahead: " + e.Message); }
        }
        const int FlagW = 384, FlagH = 240; static readonly ConcurrentDictionary<string, bool> _shown = new ConcurrentDictionary<string, bool>();
        static Color32[] Dots(int w, int h, Color ground, Layer[] on, bool cloth, bool wide)
        {
            var px = new Color32[w * h]; float dot = 1f / h; void Row(int j) { for (int i = 0; i < w; i++)
            {
                float x = ((i + 0.5f) / w - 0.5f) * w / h, y = (j + 0.5f) / h - 0.5f; var c = ground; foreach (var l in on) { float a = Mathf.Clamp01(0.5f - l.s(x, y) / (dot * 1.4f)); if (a > 0) c = Color.Lerp(c, l.c, a); }
                if (cloth) { float e = Mathf.Min(0.5f - Mathf.Abs(y), (0.5f * w / h) - Mathf.Abs(x)); if (e < 0.012f) c *= 0.9f; c *= 0.97f + 0.03f * Mathf.PerlinNoise(i * 0.9f, j * 0.11f); } c.a = 1; px[j * w + i] = c;
            } }
            if (wide) Parallel.For(0, h, Row); else for (int j = 0; j < h; j++) Row(j); return px;
        }
        static Texture2D Shown(string name, int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGB24, true) { name = name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; t.SetPixels32(px); t.Apply(true, false); return t;
        }
        /// <summary>A flag as a picture. Null: the picture isn't here (yet).</summary>
        public static Texture2D Flag(string id, string own)
        {
            if (id == "own") return Of(own); var f = FlagBook.FirstOrDefault(q => q.id == id); if (f.id == null) f = FlagBook[0]; string k = "flag " + f.id; if (_made.TryGetValue(k, out var t) && t != null) return t; using var tookHere = Hitches.Took("a flag drawn", f.id); _shown[k] = true; if (!_ahead.TryRemove(k, out var px)) px = Dots(FlagW, FlagH, f.ground, f.on(), true, true); return _made[k] = Shown(k, FlagW, FlagH, px);
        }

        // ------------------------------------------------------------------ what is sewn into sails (v up the sail, u across it)

        public static readonly (string id, string name)[] Patterns = { ("plain", "Plain"), ("stripes", "Upright stripes"), ("bands", "Bands"), ("checks", "Checks"), ("diamonds", "Diamonds"), ("border", "A border"), ("cross", "Great cross"), ("sun", "Sun"), ("star", "Star"), ("moon", "Moon"), ("chevrons", "Chevrons"), ("halves", "Two halves"), ("skull", "Skull"), ("own", "My own picture") };
        /// <summary>The cloth of a sail: its color with the pattern in the second color, the seams of its panels, wind and weather.</summary>
        public static Texture2D Sail(string pattern, Color a, Color b, string own = null, bool big = true)
        {
            var pic = pattern == "own" ? Of(own) : null; string k = $"sail {pattern} {ColorUtility.ToHtmlStringRGB(a)} {ColorUtility.ToHtmlStringRGB(b)} {(pattern == "own" ? own + (pic != null) : "")} {big}"; if (_made.TryGetValue(k, out var t) && t != null) return t;
            using var tookHere = Hitches.Took("a sail drawn", pattern);
            // (a small sail has only the pattern that repeats: one sun on the big sail, not six)
            Shape s = pattern switch
            {
                "stripes" => (x, y) => Mathf.Abs(Mathf.Repeat(x + 0.5f + 0.0714f, 0.2857f) - 0.1428f) - 0.0714f, "bands" => (x, y) => Mathf.Abs(Mathf.Repeat(y + 0.5f, 0.4f) - 0.2f) - 0.1f, "checks" => (x, y) => { float u = Mathf.Repeat((x + 0.5f) * 3f, 2f) - 1f, v = Mathf.Repeat((y + 0.5f) * 3f, 2f) - 1f; return -u * v * 0.33f; },
                "diamonds" => (x, y) => Mathf.Abs(Mathf.Repeat(x * 4f, 1f) - 0.5f) * 0.25f + Mathf.Abs(Mathf.Repeat(y * 4f, 1f) - 0.5f) * 0.25f - 0.09f, "border" => (x, y) => Mathf.Max(Mathf.Min(0.5f - Mathf.Abs(x), 0.5f - Mathf.Abs(y)) - 0.1f, 0.045f - Mathf.Min(0.5f - Mathf.Abs(x), 0.5f - Mathf.Abs(y))), "chevrons" => (x, y) => Mathf.Abs(Mathf.Repeat(y - Mathf.Abs(x) * 0.6f, 0.333f) - 0.1665f) - 0.075f, "halves" => (x, y) => x,
                "cross" when big => (x, y) => Mathf.Max(Mathf.Min(Mathf.Abs(x) - 0.06f - Mathf.Max(0, Mathf.Abs(y) - 0.12f) * 0.25f, Mathf.Abs(y) - 0.06f - Mathf.Max(0, Mathf.Abs(x) - 0.12f) * 0.25f), Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) - 0.36f),
                "sun" when big => (x, y) => Or(C(x, y, 0, 0, 0.17f), And(C(x, y, 0, 0, 0.34f - 0.05f * Mathf.Abs(Mathf.Sin(Mathf.Atan2(y, x) * 8f))), Mathf.Max(-C(x, y, 0, 0, 0.205f), -Mathf.Cos(Mathf.Atan2(y, x) * 16f) * 0.03f))), "star" when big => (x, y) => StarS(x, y, 0, 0, 0.36f, 5, 0.42f), "moon" when big => (x, y) => But(C(x, y, -0.04f, 0, 0.32f), C(x, y, 0.11f, 0.05f, 0.27f)), "skull" when big => (x, y) => Skull(x, y, 0.02f), _ => (x, y) => 1f,
            };
            // (where the second color goes, and the seams and the weather of the cloth, are the same whatever the colors: worked out once for every pattern)
            const int n = SailN; string mk = pattern + big; if (!_where.TryGetValue(mk, out var where)) { where = new ushort[n * n]; Parallel.For(0, n, j => { for (int i = 0; i < n; i++) where[j * n + i] = (ushort)(Mathf.Clamp01(0.5f - s((i + 0.5f) / n - 0.5f, (j + 0.5f) / n - 0.5f) * n / 1.4f) * 65535f + 0.5f); }); _where[mk] = where; }
            if (_cloth == null) { var cl = new float[n * n]; Parallel.For(0, n, j => { for (int i = 0; i < n; i++) { float u = (i + 0.5f) / n, v = (j + 0.5f) / n, m = 1f; if (Mathf.Abs(Mathf.Repeat(u * 9f, 1f) - 0.5f) > 0.47f) m *= 0.93f; m *= 0.955f + 0.07f * Mathf.PerlinNoise(u * 5f, v * 4f + 7f); if (v < 0.02f || v > 0.98f || u < 0.015f || u > 0.985f) m *= 0.9f; cl[j * n + i] = m; } }); _cloth = cl; }
            var px = _sailDots ??= new Color32[n * n]; var cloth = _cloth; void Row(int j) { for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) / n, v = (j + 0.5f) / n; var c = Color.Lerp(a, b, where[j * n + i] / 65535f); if (pic != null && big) { float pa = (float)pic.width / pic.height, pu = (u - 0.5f) / Mathf.Min(1, pa) / 0.8f + 0.5f, pv = (v - 0.5f) * Mathf.Max(1, pa) / 0.8f + 0.5f; if (pu > 0 && pu < 1 && pv > 0 && pv < 1) c = pic.GetPixelBilinear(pu, pv); }
                c *= cloth[j * n + i]; c.a = 1; px[j * n + i] = c;
            } }
            if (pic != null && big) for (int j = 0; j < n; j++) Row(j); else Parallel.For(0, n, Row);      // (a picture's own dots can be read on the main thread only)
            return _made[k] = Shown(k, n, n, px);
        }
        const int SailN = 320; static readonly Dictionary<string, ushort[]> _where = new Dictionary<string, ushort[]>(); static float[] _cloth; static Color32[] _sailDots;
    }
}
