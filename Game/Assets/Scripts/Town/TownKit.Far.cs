using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// A kit building as it shows from far off (beyond Town.MidAt, where its own walls are no longer drawn). Its plain shape
    /// (Body) has its windows, shutters, bands and shop fronts drawn on by Town.shader, from one number: its look. Its dress,
    /// made here, is what stands out of that shape the way its close-up kit parts stand: the parapets, cornices and eaves along
    /// its top, the fins and crowns of the towers, the drums and signs of the beach hotels, the hoists and tanks of the
    /// harbour, chimneys, balconies and shop awnings. The dress is drawn only where the close-up walls are not (TG_DRESS in
    /// Town.shader, by the building each corner belongs to), so up close nothing changes.
    /// </summary>
    public static partial class TownKit
    {
        /// <summary>A far-off wall's look for Town.shader (colour.a of its corners): its style, its shutters, its accent.</summary>
        public static byte Look(TownPlan.Building b) => (byte)(1 + Mathf.Min((int)b.style, 4) * 48 + b.seed % 6 * 8 + b.accent % 8);

        static Color32 A(Color32 c, byte a = 0) { c.a = a; return c; }
        static readonly Color32 Stone = new Color32(221, 210, 192, 0), Metal = new Color32(69, 75, 87, 0), Wood = new Color32(156, 110, 82, 0);
        const int Front = 1, Top = 2, Back = 4, Bottom = 8, Ends = 16;

        /// <summary>Puts boxes, prisms and quads into a dress mesh: in a frame of its own (x along, y up, z out), placed in the
        /// building's space (where), placed in the world (at).</summary>
        sealed class Dresser
        {
            readonly TownMesh m; readonly Matrix4x4 at; Matrix4x4 where = Matrix4x4.identity; public byte look; public float u;
            public Dresser(TownMesh m, Matrix4x4 at) { this.m = m; this.at = at; }
            public void Side(int q) { where = Matrix4x4.identity; where.SetColumn(0, Turn(Vector3.right, q)); where.SetColumn(2, Turn(Vector3.forward, q)); }
            public void Item(Vector3 p, int q) { Side(q); where.SetColumn(3, new Vector4(p.x, p.y, p.z, 1)); }
            Vector3 P(Vector3 p) => at.MultiplyPoint3x4(where.MultiplyPoint3x4(p));
            Vector3 N(Vector3 n) => at.MultiplyVector(where.MultiplyVector(n)).normalized;
            public void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color32 col) => m.Quad(P(a), P(b), P(c), P(d), col, N(n));
            public void T(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Color32 col) => m.Tri(P(a), P(b), P(c), col, N(n), TownMesh.Plain, TownMesh.Plain, TownMesh.Plain);
            /// <summary>Windows drawn on it by the shader, as on the walls (one to a face, a row high).</summary>
            public void Lit(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color32 col) { col.a = look; m.Quad(P(a), P(b), P(c), P(d), col, N(n), new Vector2(u, 1), new Vector2(u + 1, 1), new Vector2(u + 1, 2), new Vector2(u, 2)); u += 1; }

            public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Color32 col, int faces, Color32? top = null)
            {
                if ((faces & Front) != 0) Q(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward, col);
                if ((faces & Back) != 0) Q(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), Vector3.back, col);
                if ((faces & Top) != 0) Q(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.up, top ?? col);
                if ((faces & Bottom) != 0) Q(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.down, col);
                if ((faces & Ends) != 0)
                {
                    Q(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.left, col);
                    Q(new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.right, col);
                }
            }
            static Vector3 Ring(float r, int i, int n, float y) { float a = (i + 0.5f) * Mathf.PI * 2 / n; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); }
            /// <summary>An upright prism of n sides round the item's middle; its top closed (cap) or not; its sides with windows.</summary>
            public void Drum(float r, float y0, float y1, Color32 col, int n = 8, bool cap = true, bool lit = false, Color32? capCol = null)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = Ring(r, i, n, y0), b = Ring(r, i + 1, n, y0), c = Ring(r, i + 1, n, y1), d = Ring(r, i, n, y1); var nn = ((a + b) / 2) - new Vector3(0, y0, 0);
                    if (lit) Lit(a, b, c, d, nn, col); else Q(a, b, c, d, nn, col);
                    if (cap) T(d, c, new Vector3(0, y1, 0), Vector3.up, capCol ?? col);
                }
            }
            /// <summary>A cone (or a pyramid of n sides) from a ring up to a point.</summary>
            public void Cone(float r, float y0, float y1, Color32 col, int n = 8)
            {
                for (int i = 0; i < n; i++) { Vector3 a = Ring(r, i, n, y0), b = Ring(r, i + 1, n, y0), tip = new Vector3(0, y1, 0); var mid = (a + b) / 2; var nn = new Vector3(mid.x, r * r / Mathf.Max(0.01f, y1 - y0), mid.z); T(a, b, tip, nn, col); }
            }
            public void Post(float x, float z, float y0, float y1, float w, Color32 col) => Box(x - w, x + w, y0, y1, z - w, z + w, col, Front | Back | Ends);
        }

        /// <summary>The dress of one kit building (see above), into m (whose d is set).</summary>
        public static void Dress(TownMesh m, TownPlan.Building b, Matrix4x4 at, float[] hid)
        {
            if (b.style == TownPlan.Style.canal || b.style == TownPlan.Style.church || b.style == TownPlan.Style.shore) return;
            hid ??= new float[4]; bool Gone(int side, float upTo) => hid[side & 3] >= upTo - 0.05f;
            var paint = PaintOf(b); var p = at.GetPosition(); m.at = new Vector4(p.x, p.z, b.Reach, p.y + b.Height);
            var f = new Dresser(m, at) { look = Look(b), u = b.seed % 97 * 8 + 500 }; float top = b.Height, In = 0.36f;
            Color32 wall = A(paint.wall), trim = A(paint.trim), acc = A(paint.accent), roof = A(paint.roof), shut = A(paint.shutter);
            var st = b.style; int front = b.w > 3 && b.seed % 3 != 0 ? b.w / 2 : b.seed % b.w, bal = 2 + b.seed % 3;

            for (int side = 0; side < 4; side++)
            {
                int n = side % 2 == 0 ? b.w : b.d; float half = n * 1.5f, o = (side % 2 == 0 ? b.D : b.W) / 2; f.Side(side);
                bool show = !Gone(side, top + 1);
                // ---- along the top
                if (st == TownPlan.Style.old)
                {
                    // the cove of the eaves, from the wall's top out to the roof's edge (mitred at the corners)
                    if (show) f.Q(new Vector3(-(half - In), top, o - In), new Vector3(half - In, top, o - In), new Vector3(half + 0.5f, top + 0.5f, o + 0.5f), new Vector3(-(half + 0.5f), top + 0.5f, o + 0.5f), new Vector3(0, -0.7f, 0.7f), trim);
                }
                else if (st == TownPlan.Style.deco)
                {
                    if (show)
                    {
                        f.Box(-half, half, top, top + 0.2f, o - In, o + 0.1f, trim, Front | Top | Bottom);                   // the band
                        f.Box(-half, half, top + 0.2f, top + 0.8f, o - 0.2f, o + 0.04f, wall, Front | Top | Back);          // the parapet
                        for (int k = 0; k < n; k++)
                        {
                            float c = half - 1.5f - k * 3;                                                                      // stepped up in the middle of each bay
                            f.Box(c - 0.5f, c + 0.5f, top + 0.8f, top + 1.1f, o - 0.2f, o + 0.04f, wall, Front | Top | Back);
                            f.Box(c - 0.22f, c + 0.22f, top + 1.1f, top + 1.34f, o - 0.2f, o + 0.04f, wall, Front | Top | Back);
                        }
                    }
                    f.Box(half - 0.3f, half + 0.06f, top, top + 1.0f, o - 0.3f, o + 0.06f, trim, Front | Top | Ends);        // the rounded corner pier
                }
                else if (st == TownPlan.Style.tall)
                {
                    if (show)
                    {
                        f.Box(-half, half, top, top + 0.85f, o - In, o + 0.12f, trim, Front | Top | Back | Bottom);
                        for (int k = 0; k <= 2 * n; k++) { float c = -half + k * 1.5f; f.Box(c - 0.12f, c + 0.12f, top + 0.85f, top + 1.3f, o - 0.2f, o + 0.12f, trim, Front | Top | Back); }      // the fins rise above it
                    }
                    f.Box(half - 0.3f, half + 0.12f, top, top + 1.4f, o - 0.3f, o + 0.12f, trim, Front | Top | Ends);
                }
                else if (st == TownPlan.Style.port && show)
                {
                    // corbelled brick cornice and parapet, its coping in stone; run past the corners so they close
                    float a = -(half + 0.22f), e = half + 0.22f;
                    f.Q(new Vector3(a, top, o - In), new Vector3(e, top, o - In), new Vector3(e, top, o + 0.1f), new Vector3(a, top, o + 0.1f), Vector3.down, wall);
                    f.Q(new Vector3(a, top, o + 0.1f), new Vector3(e, top, o + 0.1f), new Vector3(e, top + 0.4f, o + 0.22f), new Vector3(a, top + 0.4f, o + 0.22f), new Vector3(0, -0.3f, 1), wall);
                    f.Box(a, e, top + 0.4f, top + 1.1f, o - 0.25f, o + 0.22f, wall, Front | Top, Stone);
                    f.Q(new Vector3(a, top, o - 0.25f), new Vector3(e, top, o - 0.25f), new Vector3(e, top + 1.1f, o - 0.25f), new Vector3(a, top + 1.1f, o - 0.25f), Vector3.back, wall);
                }
                if (side != 0) continue;

                // ---- the front: balconies up its stacks, awnings over its shops
                for (int fl = 1; fl < b.floors; fl++)
                {
                    float y = 4f + (fl - 1) * 3.2f; if (Gone(0, y + 3.2f) || (fl + b.seed) % 2 != 0) continue;
                    for (int k = 0; k < n; k++)
                    {
                        if ((k + b.seed) % bal != 0) continue; float c = half - 1.5f - k * 3;
                        switch (st)
                        {
                            case TownPlan.Style.old: f.Box(c - 1.1f, c + 1.1f, y, y + 0.16f, o - In, o + 0.95f, Stone, Front | Top | Bottom | Ends); f.Box(c - 1.1f, c + 1.1f, y + 0.16f, y + 1.1f, o + 0.9f, o + 0.95f, Metal, Front | Back | Top); break;
                            case TownPlan.Style.deco: f.Box(c - 1.25f, c + 1.25f, y, y + 0.65f, o - In, o + 1.0f, trim, Front | Top | Bottom | Ends); break;
                            case TownPlan.Style.tall: f.Box(c - 1.05f, c + 1.05f, y, y + 1.05f, o - In, o + 0.65f, trim, Front | Top | Bottom | Ends); break;
                            case TownPlan.Style.port: f.Box(c - 1.25f, c + 1.25f, y, y + 0.12f, o - In, o + 1.1f, Metal, Front | Top | Bottom); f.Box(c - 1.25f, c + 1.25f, y + 0.12f, y + 1.05f, o + 1.08f, o + 1.1f, Metal, Front | Back); break;
                        }
                    }
                }
                if (b.shop && !Gone(0, 4))
                    for (int k = 0; k < n; k++)
                    {
                        if (k == front) continue; float c = half - 1.5f - k * 3;
                        if (st == TownPlan.Style.old) { f.Q(new Vector3(c - 1.3f, 2.95f, o - In), new Vector3(c + 1.3f, 2.95f, o - In), new Vector3(c + 1.3f, 2.4f, o + 1.0f), new Vector3(c - 1.3f, 2.4f, o + 1.0f), new Vector3(0, 0.94f, 0.34f), acc); f.Box(c - 1.3f, c + 1.3f, 2.2f, 2.4f, o + 0.96f, o + 1.0f, acc, Front | Ends); f.Q(new Vector3(c - 1.3f, 2.4f, o - In), new Vector3(c + 1.3f, 2.4f, o - In), new Vector3(c + 1.3f, 2.4f, o + 1.0f), new Vector3(c - 1.3f, 2.4f, o + 1.0f), Vector3.down, acc); }
                        else if (st == TownPlan.Style.deco) f.Box(c - 1.5f, c + 1.5f, 2.7f, 2.82f, o - In, o + 0.85f, trim, Front | Top | Bottom);
                    }
            }

            // ---- on the roof, where Walls puts its roof things
            if (st == TownPlan.Style.old) { if (b.seed % 2 == 0) { f.Item(Chimney(b), 0); Chimneys(f, wall); } return; }
            if (b.seed % 4 != 0) { f.Item(new Vector3((b.seed % 7 - 3) * b.W * 0.08f, top + 0.12f, (b.seed % 3 - 1) * b.D * 0.16f), b.seed % 4); RoofThing(f, st, b.seed % 2 == 0, wall, trim, acc, roof, shut); }
            if (b.w * b.d > 30) { f.Item(new Vector3(-b.W * 0.3f, top + 0.12f, -b.D * 0.2f), 0); RoofThing(f, st, true, wall, trim, acc, roof, shut); }
        }

        static void Chimneys(Dresser f, Color32 wall)
        {
            foreach (var (x, w, d, h) in new[] { (0f, 1.1f, 0.6f, 1.5f), (1.05f, 0.55f, 0.5f, 1.15f) })
            {
                f.Box(x - w / 2, x + w / 2, 0, h, -d / 2, d / 2, wall, Front | Back | Ends);
                f.Box(x - w / 2 - 0.06f, x + w / 2 + 0.06f, h, h + 0.12f, -d / 2 - 0.06f, d / 2 + 0.06f, Stone, Front | Back | Ends | Top);
            }
        }

        /// <summary>roof_a (a) or roof_b of each style, simply made: the same size and place as the kit's.</summary>
        static void RoofThing(Dresser f, TownPlan.Style st, bool a, Color32 wall, Color32 trim, Color32 acc, Color32 roof, Color32 shut)
        {
            switch (st)
            {
                case TownPlan.Style.deco when a:      // a stepped sign frame on struts
                    f.Post(-1.1f, 0, 0, 2.6f, 0.05f, Metal); f.Post(1.1f, 0, 0, 2.6f, 0.05f, Metal);
                    f.Box(-1.3f, 1.3f, 0.6f, 2.0f, -0.02f, 0.02f, wall, Front | Back | Top | Ends); f.Box(-0.9f, 0.9f, 2.0f, 2.3f, -0.02f, 0.02f, wall, Front | Back | Top | Ends); f.Box(-0.45f, 0.45f, 2.3f, 2.6f, -0.02f, 0.02f, wall, Front | Back | Top | Ends);
                    f.Box(-0.95f, 0.95f, 1.0f, 1.45f, -0.06f, 0.06f, acc, Front | Back); break;
                case TownPlan.Style.deco:             // a round stair tower with a flag
                    f.Drum(1.05f, 0, 2.4f, wall, 8, false); f.Drum(1.35f, 2.4f, 2.5f, wall, 8, true); f.Post(0, 0, 2.5f, 4.7f, 0.03f, Metal);
                    f.T(new Vector3(0.03f, 4.6f, 0), new Vector3(0.75f, 4.42f, 0), new Vector3(0.03f, 4.22f, 0), Vector3.forward, acc); f.T(new Vector3(0.03f, 4.6f, 0), new Vector3(0.75f, 4.42f, 0), new Vector3(0.03f, 4.22f, 0), Vector3.back, acc); break;
                case TownPlan.Style.tall when a:      // a timber water tank on a steel stand
                    foreach (float x in new[] { -0.75f, 0.75f }) foreach (float z in new[] { -0.75f, 0.75f }) f.Post(x, z, 0, 1.3f, 0.06f, Metal);
                    f.Box(-0.85f, 0.85f, 1.3f, 1.5f, -0.85f, 0.85f, Metal, Front | Back | Ends);
                    f.Drum(1.0f, 1.5f, 3.2f, Wood, 8, false); f.Cone(1.06f, 3.2f, 3.95f, Wood); break;
                case TownPlan.Style.tall:             // the crown: three stepped tiers with tall windows, a spire and a ball
                    foreach (var (r, y, h) in new[] { (1.25f, 0f, 1.3f), (0.9f, 1.45f, 1.05f), (0.58f, 2.65f, 0.8f) }) { f.Drum(r, y, y + h, trim, 8, false, true); f.Drum(r + 0.1f, y + h, y + h + 0.15f, trim, 8, true); }
                    f.Cone(0.3f, 3.6f, 5.45f, trim); f.Drum(0.1f, 5.42f, 5.6f, acc, 4, true); break;
                case TownPlan.Style.port when a:      // a lucam: a timber hoist housing with a pitched roof
                    f.Box(-0.8f, 0.8f, 0, 1.8f, -1.0f, 0.8f, Wood, Front | Back | Ends);
                    foreach (int s in new[] { -1, 1 }) f.Q(new Vector3(0, 2.5f, -1.15f), new Vector3(0, 2.5f, 0.9f), new Vector3(s * 0.92f, 1.74f, 0.9f), new Vector3(s * 0.92f, 1.74f, -1.15f), new Vector3(s * 0.76f, 0.92f, 0), roof);
                    f.T(new Vector3(-0.8f, 1.8f, -1.0f), new Vector3(0.8f, 1.8f, -1.0f), new Vector3(0, 2.45f, -1.0f), Vector3.back, Wood); f.T(new Vector3(-0.8f, 1.8f, 0.8f), new Vector3(0.8f, 1.8f, 0.8f), new Vector3(0, 2.45f, 0.8f), Vector3.forward, Wood); break;
                case TownPlan.Style.port:             // a riveted iron tank on a braced stand
                    foreach (float x in new[] { -0.7f, 0.7f }) foreach (float z in new[] { -0.7f, 0.7f }) f.Post(x, z, 0, 1.3f, 0.05f, Metal);
                    f.Drum(0.9f, 1.3f, 2.7f, shut, 8, false); f.Cone(0.94f, 2.7f, 2.95f, shut); break;
            }
        }
    }
}
