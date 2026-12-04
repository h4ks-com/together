using UnityEngine;

namespace Together.UI
{
    /// <summary>Art for the menu, drawn in code: rounded row plates and the hearts-stars-flowers backdrop.</summary>
    public static class MenuArt
    {
        static Sprite _plate;
        static Texture2D _pattern;

        /// <summary>A white rounded rectangle, nine-sliced so any row size keeps round corners.</summary>
        public static Sprite Plate
        {
            get
            {
                if (_plate != null) return _plate;
                const int size = 64, r = 18;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, r, size - r), cy = Mathf.Clamp(y + 0.5f, r, size - r);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r;
                        byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255);
                        px[y * size + x] = new Color32(255, 255, 255, a);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                _plate = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
                return _plate;
            }
        }

        /// <summary>A tileable deep magenta backdrop scattered with faint hearts, stars, flowers and dots.</summary>
        public static Texture2D Pattern
        {
            get
            {
                if (_pattern != null) return _pattern;
                const int S = 512;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat };
                var px = new Color[S * S];
                var baseA = new Color(0.33f, 0.06f, 0.30f);
                var baseB = new Color(0.37f, 0.07f, 0.33f);
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float t = 0.5f + 0.5f * Mathf.Sin((x + y) / (float)S * Mathf.PI * 2f);
                        px[y * S + x] = Color.Lerp(baseA, baseB, t);
                    }

                var rng = new System.Random(7);
                for (int i = 0; i < 38; i++)
                {
                    float cx = (float)rng.NextDouble() * S, cy = (float)rng.NextDouble() * S;
                    float size = 10f + (float)rng.NextDouble() * 18f;
                    float rot = (float)rng.NextDouble() * Mathf.PI * 2f;
                    int kind = i % 4;
                    float alpha = 0.05f + (float)rng.NextDouble() * 0.05f;
                    var ink = Color.Lerp(new Color(1f, 0.55f, 0.85f), Color.white, (float)rng.NextDouble() * 0.5f);
                    int reach = Mathf.CeilToInt(size * 1.6f);
                    for (int dy = -reach; dy <= reach; dy++)
                        for (int dx = -reach; dx <= reach; dx++)
                        {
                            // rotate into the shape's own frame
                            float u = (dx * Mathf.Cos(rot) + dy * Mathf.Sin(rot)) / size;
                            float v = (-dx * Mathf.Sin(rot) + dy * Mathf.Cos(rot)) / size;
                            float d = Shape(kind, u, v);
                            float cover = Mathf.Clamp01(0.5f - d * size);          // anti-aliased fill
                            float rim = Mathf.Clamp01(1.2f - Mathf.Abs(d * size + 1.5f)) * 0.8f;   // a slightly brighter edge
                            float a = Mathf.Max(cover, rim) * alpha;
                            if (a <= 0) continue;
                            int X = ((int)cx + dx + S) % S, Y = ((int)cy + dy + S) % S;
                            var c = px[Y * S + X];
                            px[Y * S + X] = Color.Lerp(c, ink, a);
                        }
                }
                tex.SetPixels(px);
                tex.Apply(true);
                _pattern = tex;
                return _pattern;
            }
        }

        /// <summary>Signed distance (in shape units, negative inside) for a heart, star, flower or ring.</summary>
        static float Shape(int kind, float x, float y)
        {
            switch (kind)
            {
                case 0:      // heart
                {
                    x = Mathf.Abs(x);
                    y = -y + 0.35f;
                    if (y + x > 1f) return Mathf.Sqrt(Sq(x - 0.25f) + Sq(y - 0.75f)) - 0.3536f;
                    float a = Sq(x) + Sq(y - 1f);
                    float m = Mathf.Max(x + y, 0) * 0.5f;
                    float b = Sq(x - m) + Sq(y - m);
                    return Mathf.Sqrt(Mathf.Min(a, b)) * Mathf.Sign(x - y);
                }
                case 1:      // five-point star
                {
                    float ang = Mathf.Atan2(y, x);
                    float rad = Mathf.Sqrt(x * x + y * y);
                    float k = Mathf.Cos(Mathf.PI / 5f) / Mathf.Cos((Mathf.Repeat(ang, 2f * Mathf.PI / 5f)) - Mathf.PI / 5f);
                    return rad - Mathf.Lerp(0.45f, 1f, Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 2.5f)), 3f)) * 0.9f * k;
                }
                case 2:      // flower: five round petals
                {
                    float ang = Mathf.Atan2(y, x);
                    float rad = Mathf.Sqrt(x * x + y * y);
                    return rad - (0.6f + 0.35f * Mathf.Abs(Mathf.Cos(ang * 2.5f)));
                }
                default:     // ring
                {
                    float rad = Mathf.Sqrt(x * x + y * y);
                    return Mathf.Abs(rad - 0.6f) - 0.12f;
                }
            }
        }

        static float Sq(float v) => v * v;
    }
}
