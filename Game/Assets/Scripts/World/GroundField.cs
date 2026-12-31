using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The height of the ground every half metre, over all of it: the one thing the ground is drawn from, stood on and
    /// worked out from, so they can never disagree. Laid out in the world's own directions (i along x, j along z) from
    /// (X0, Z0). Each square of four heights is two triangles split from its (i, j) corner to its (i+1, j+1) corner, at
    /// every level of detail and in what is stood on. Two kinds: DenseField has every height written down (the island,
    /// or the street and its hills when there is no island); WorldField is the whole land, worked out where it is asked for.
    /// </summary>
    public abstract class GroundField
    {
        public const float S = 0.5f;
        public readonly int W, H;
        public readonly float X0, Z0;
        protected GroundField(float x0, float z0, int w, int h) { X0 = x0; Z0 = z0; W = w; H = h; }

        public float X1 => X0 + (W - 1) * S;
        public float Z1 => Z0 + (H - 1) * S;

        /// <summary>The height at a sample (past the edge: the edge's).</summary>
        public abstract float Get(int i, int j);

        /// <summary>The height at a spot in the world (x, z), on the same two triangles a square that are drawn and stood on.</summary>
        public float At(float x, float z)
        {
            bool big = X0 == BigLand.X0; float u = (x - (big ? BigLand.OldX : X0)) / S, v = (z - (big ? BigLand.OldZ : Z0)) / S; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v); u -= i; v -= j; if (big) { i += (int)((BigLand.OldX - BigLand.X0) / S); j += (int)((BigLand.OldZ - BigLand.Z0) / S); }
            i = Mathf.Clamp(i, 0, W - 2); j = Mathf.Clamp(j, 0, H - 2);
            float a = Get(i, j), c = Get(i + 1, j + 1);
            if (u >= v) { float b = Get(i + 1, j); return a + (b - a) * u + (c - b) * v; }
            float d = Get(i, j + 1); return a + (c - d) * u + (d - a) * v;
        }
        public bool Covers(float x, float z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;

        /// <summary>Which way is up from the ground at a sample, from the heights `r` samples either side of it.</summary>
        public Vector3 Normal(int i, int j, int r = 1)
        {
            float hx = (Get(i + r, j) - Get(i - r, j)) / (2 * S * r), hz = (Get(i, j + r) - Get(i, j - r)) / (2 * S * r);
            return new Vector3(-hx, 1, -hz).normalized;
        }

        /// <summary>The sample at or before a world x (or z).</summary>
        public int I(float x) => Mathf.FloorToInt((x - X0) / S + 1e-3f);
        public int J(float z) => Mathf.FloorToInt((z - Z0) / S + 1e-3f);
        public float X(int i) => X0 + i * S;
        public float Z(int j) => Z0 + j * S;
    }

    /// <summary>Every height written down, to 2 mm (in a ushort: 66 MB for the whole island, not 133).</summary>
    public sealed class DenseField : GroundField
    {
        public const float Base = -36f, Step = 0.002f;
        /// <summary>How far up the heights reach above Base (65535 steps).</summary>
        public const float Range = 65535 * Step;
        public readonly ushort[] q;

        public DenseField(float x0, float z0, int w, int h) : base(x0, z0, w, h) { q = new ushort[w * h]; }

        public static ushort Q(float z) => (ushort)Mathf.Clamp(Mathf.RoundToInt((z - Base) / Step), 0, 65535);
        public override float Get(int i, int j)
        {
            i = i < 0 ? 0 : i >= W ? W - 1 : i; j = j < 0 ? 0 : j >= H ? H - 1 : j;
            return Base + q[j * W + i] * Step;
        }
        public void Set(int i, int j, float z) => q[j * W + i] = Q(z);
    }
}
