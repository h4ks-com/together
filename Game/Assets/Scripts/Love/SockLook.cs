using System;
using System.Globalization;
using UnityEngine;

namespace Together.Love
{
    /// <summary>
    /// How a pair of wedding socks looks: a pattern and two colors. One color is the sock's own, the other is in its
    /// cuff, heel, toe and pattern. A couple's two pairs are the same pattern with the colors changed round: each
    /// wears the other's color (her answer of 2026-12-24), with their own as the second. The phone draws the same
    /// patterns from the same sums (os.js, sockMark): change one, change the other.
    /// </summary>
    public static class SockLook
    {
        public static readonly (string id, string name)[] Patterns =
        {
            ("plain", "Plain"), ("stripes", "Stripes"), ("dots", "Dots"), ("hearts", "Hearts"),
            ("diamonds", "Diamonds"), ("zigzag", "Zigzag"), ("stars", "Stars"), ("checks", "Checks"),
        };
        public const string First = "plain";
        /// <summary>The colors somebody has before they choose one (by their name, so it is always the same for them).</summary>
        public static readonly string[] Palette = { "#D7263D", "#F28C28", "#F2C230", "#3FA34D", "#1F9E8F", "#2F7BE8", "#5E55C9", "#B02AA0", "#F26D9C", "#8A5A36", "#F3EEDD", "#2B2D42" };

        public static bool Known(string pattern) { foreach (var p in Patterns) if (p.id == pattern) return true; return false; }
        public static string NameOf(string pattern) { foreach (var p in Patterns) if (p.id == pattern) return p.name; return Patterns[0].name; }

        static int Hash(string name)
        {
            uint h = 2166136261;
            foreach (char c in (name ?? "").Trim().ToLowerInvariant()) { h ^= c; h *= 16777619; }
            return (int)(h % (uint)Palette.Length);
        }
        /// <summary>Somebody's color until they pick one.</summary>
        public static string Default(string name) => Palette[Hash(name)];
        /// <summary>…and never the same as the one they are engaged to has.</summary>
        public static string DefaultBeside(string name, string others)
        {
            int i = Hash(name);
            return Same(Palette[i], others) ? Palette[(i + 5) % Palette.Length] : Palette[i];
        }
        static bool Same(string a, string b) => string.Equals(Tidy(a), Tidy(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>A color as #RRGGBB, or null if it isn't one. (Names of plain colors are understood too: a mind may say "green".)</summary>
        public static string Tidy(string color)
        {
            color = (color ?? "").Trim();
            if (color.Length == 0) return null;
            if (color[0] != '#')
            {
                switch (color.ToLowerInvariant().Replace(" ", ""))
                {
                    case "red": return "#D7263D"; case "orange": return "#F28C28"; case "yellow": return "#F2C230"; case "green": return "#3FA34D";
                    case "teal": case "turquoise": return "#1F9E8F"; case "blue": return "#2F7BE8"; case "indigo": case "violet": case "purple": return "#5E55C9";
                    case "magenta": case "plum": return "#B02AA0"; case "pink": return "#F26D9C"; case "brown": return "#8A5A36"; case "cream": case "white": return "#F3EEDD";
                    case "black": case "navy": return "#2B2D42"; case "grey": case "gray": return "#8C8F99"; case "lilac": case "lavender": return "#B59BE8";
                    case "mint": return "#8FD9B6"; case "skyblue": case "lightblue": return "#7EC4F2"; case "gold": return "#D9A520"; case "burgundy": case "maroon": return "#7A1F33";
                }
                color = "#" + color;
            }
            if (color.Length == 4) color = "#" + color[1] + color[1] + color[2] + color[2] + color[3] + color[3];
            if (color.Length != 7) return null;
            for (int i = 1; i < 7; i++) if (!Uri.IsHexDigit(color[i])) return null;
            return color.ToUpperInvariant();
        }
        public static Color Parse(string color, Color otherwise)
        {
            string c = Tidy(color);
            if (c == null) return otherwise;
            return new Color(int.Parse(c.Substring(1, 2), NumberStyles.HexNumber) / 255f, int.Parse(c.Substring(3, 2), NumberStyles.HexNumber) / 255f, int.Parse(c.Substring(5, 2), NumberStyles.HexNumber) / 255f, 1f);
        }
        /// <summary>A plain word for a color, for telling a mind what they wear.</summary>
        public static string Word(string color)
        {
            var c = Parse(color, Color.gray);
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (v < 0.22f) return "black";
            if (s < 0.14f) return v > 0.8f ? "cream white" : "gray";
            string name = h < 0.03f ? "red" : h < 0.10f ? "orange" : h < 0.18f ? "yellow" : h < 0.42f ? "green" : h < 0.52f ? "teal" : h < 0.68f ? "blue" : h < 0.78f ? "purple" : h < 0.90f ? "magenta" : h < 0.97f ? "pink" : "red";
            if (name == "orange" && v < 0.62f) name = "brown";
            if (name == "red" && s < 0.6f && v > 0.8f) name = "pink";
            return (v < 0.45f ? "dark " : s < 0.45f && v > 0.75f ? "pale " : "") + name;
        }

        /// <summary>How much of the second color there is at a place on the sock's leg: across is the way round (0 to 1,
        /// a half is the front), down is how far below the cuff (in shins), around is how far it is round the leg (in shins).</summary>
        public static bool Mark(string pattern, float across, float down, float around)
        {
            switch (pattern)
            {
                case "stripes": return Frac(down / 0.11f) < 0.45f;
                case "dots":
                {
                    int n = Count(around, 0.085f); float cell = around / n, row = Mathf.Floor(down / cell);
                    float fx = Frac(across * n + 0.5f * (Mathf.Abs((int)row) & 1)) - 0.5f, fy = Frac(down / cell) - 0.5f;
                    return fx * fx + fy * fy < 0.27f * 0.27f;
                }
                case "hearts":
                {
                    int n = Count(around, 0.11f); float cell = around / n, row = Mathf.Floor(down / cell);
                    float x = (Frac(across * n + 0.5f * (Mathf.Abs((int)row) & 1)) - 0.5f) * 3.4f, y = (0.5f - Frac(down / cell)) * 3.4f + 0.12f;
                    float q = x * x + y * y - 1f;
                    return q * q * q - x * x * y * y * y < 0f;
                }
                case "diamonds":
                {
                    int n = Count(around, 0.13f); float tall = around / n * 1.6f;
                    float p = across * n + down / tall, q = across * n - down / tall;
                    bool fill = ((Mathf.FloorToInt(p) + Mathf.FloorToInt(q)) & 1) == 0;
                    bool line = Mathf.Abs(Frac(p + 0.5f) - 0.5f) < 0.045f || Mathf.Abs(Frac(q + 0.5f) - 0.5f) < 0.045f;
                    return fill != line;
                }
                case "zigzag":
                {
                    int n = Count(around, 0.12f); float saw = Mathf.Abs(Frac(across * n) - 0.5f) * 2f;
                    return Frac((down + saw * 0.045f) / 0.11f) < 0.42f;
                }
                case "stars":
                {
                    int n = Count(around, 0.12f); float cell = around / n, row = Mathf.Floor(down / cell);
                    float x = (Frac(across * n + 0.5f * (Mathf.Abs((int)row) & 1)) - 0.5f) / 0.4f, y = (0.5f - Frac(down / cell)) / 0.4f;
                    float r = Mathf.Sqrt(x * x + y * y);
                    if (r > 1f) return false;
                    const float seg = Mathf.PI * 2f / 5f, inner = 0.42f;
                    float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + seg * 0.5f, seg) - seg * 0.5f);
                    float sin = Mathf.Sin(seg * 0.5f), cos = Mathf.Cos(seg * 0.5f);
                    float edge = inner * sin / (inner * sin * Mathf.Cos(a) - (inner * cos - 1f) * Mathf.Sin(a));
                    return r < edge;
                }
                case "checks":
                {
                    int n = Mathf.Max(2, Mathf.RoundToInt(around / 0.17f) * 2); float cell = around / n;
                    return ((Mathf.FloorToInt(across * n) + Mathf.FloorToInt(down / cell)) & 1) == 0;
                }
            }
            return false;
        }
        static float Frac(float x) => x - Mathf.Floor(x);
        static int Count(float around, float size) => Mathf.Max(3, Mathf.RoundToInt(around / size));

        /// <summary>The second color is never lost in the first: as good as the same, it is made lighter or darker.</summary>
        public static Color Apart(Color main, Color trim)
        {
            float d = Mathf.Abs(main.r - trim.r) + Mathf.Abs(main.g - trim.g) + Mathf.Abs(main.b - trim.b);
            if (d > 0.3f) return trim;
            float light = main.r * 0.3f + main.g * 0.59f + main.b * 0.11f;
            return light > 0.5f ? Color.Lerp(main, Color.black, 0.38f) : Color.Lerp(main, Color.white, 0.45f);
        }

        public const int Wide = 256, Tall = 512;

        /// <summary>The picture a sock wears: round it left to right (the middle is the front), from the toe at the
        /// bottom to the cuff's edge at the top.</summary>
        public static Texture2D Paint(string pattern, Color main, Color trim, SockFit.Layout lay) => Picture(Pixels(pattern, main, trim, lay));

        /// <summary>The picture from its dots (in the game's own thread).</summary>
        public static Texture2D Picture(Color32[] px)
        {
            var tex = new Texture2D(Wide, Tall, TextureFormat.RGBA32, true) { name = "wedding sock", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        /// <summary>The picture's dots: nothing but sums, so it is worked out on another thread and the game never waits for it.</summary>
        public static Color32[] Pixels(string pattern, Color main, Color trim, SockFit.Layout lay)
        {
            trim = Apart(main, trim);
            var px = new Color32[Wide * Tall];
            float around = Mathf.Max(0.2f, lay.around);
            for (int y = 0; y < Tall; y++)
            {
                for (int x = 0; x < Wide; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float u = (x + 0.25f + 0.5f * (k & 1)) / Wide, s = (y + 0.25f + 0.5f * (k >> 1)) / Tall * lay.total;
                        float back = Mathf.Min(u, 1f - u), hs = (s - lay.heelAt) / Mathf.Max(1e-4f, lay.heelLong), hu = back / 0.17f;
                        bool cuff = s >= lay.cuffFrom;
                        bool second = cuff || s < lay.toe || hs * hs + hu * hu < 1f || Mark(pattern, u, lay.cuffFrom - s, around);
                        Color c = second ? trim : main;
                        // the knit: fine rows across, and ribs down the cuff
                        float shade = 1f - 0.035f * (0.5f + 0.5f * Mathf.Cos(s / 0.011f * Mathf.PI * 2f)) - 0.02f * (0.5f + 0.5f * Mathf.Cos(u * 64f * Mathf.PI * 2f));
                        if (cuff) shade -= 0.13f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(u * 30f * Mathf.PI * 2f), 2f);
                        r += c.r * shade; g += c.g * shade; b += c.b * shade;
                    }
                    px[y * Wide + x] = new Color32((byte)Mathf.Clamp(r * 63.75f, 0f, 255f), (byte)Mathf.Clamp(g * 63.75f, 0f, 255f), (byte)Mathf.Clamp(b * 63.75f, 0f, 255f), 255);
                }
            }
            return px;
        }
    }
}
