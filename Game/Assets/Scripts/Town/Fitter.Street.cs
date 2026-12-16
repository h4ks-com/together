using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>What stands before the doors: bicycles against the wall, crates and barrels, and in front of a shop what that shop puts out.</summary>
    public abstract partial class Fitter
    {
        static readonly string[] BikePaints = { "2E5E58", "8E3B36", "34506E", "E0B9A8", "3A3440", "C98F4E", "6E8B62" };
        /// <summary>A town bicycle leaning on the wall: x the middle between its wheels, way 1 or -1 which end is its front.</summary>
        protected void Bike(float x, int way, int paint)
        {
            if (det < 2) return; var was = m.Here; m.Onto(new Vector3(x, 0.005f, 0.40f), new Vector3(way, 0, 0), new Vector3(0, 1, -0.22f)); bool all = det == 3; var tyre = S("2B2730", Stuff.Cloth); var rim = S("D9D4CC", Stuff.Metal); var f = S(BikePaints[paint % BikePaints.Length], Stuff.Metal); var hide = S("8A5236", Stuff.Cloth);
            const float R = 0.335f; Vector3 A = new Vector3(-0.54f, R, 0), B = new Vector3(0.54f, R, 0), bb = new Vector3(-0.08f, 0.29f, 0), seat = new Vector3(-0.25f, 0.80f, 0), head = new Vector3(0.36f, 0.86f, 0), neck = new Vector3(0.40f, 0.70f, 0);
            foreach (var c in new[] { A, B }) { Ring6(c, R - 0.018f, 0.019f, tyre, all ? 26 : 14, all ? 6 : 4); if (all) { Ring6(c, R - 0.045f, 0.009f, rim, 22, 4); for (int i = 0; i < 18; i++) { float a = i / 18f * Mathf.PI * 2, b = a + (i % 2 == 0 ? 0.5f : -0.5f); m.Bar(c + new Vector3(Mathf.Sin(b) * 0.02f, Mathf.Cos(b) * 0.02f, i % 4 < 2 ? 0.025f : -0.025f), c + new Vector3(Mathf.Sin(a) * (R - 0.045f), Mathf.Cos(a) * (R - 0.045f), 0), 0.0016f, 3, rim); } } m.Bar(c + Out * 0.05f, c - Out * 0.05f, 0.018f, all ? 8 : 4, rim, true); Guard(c, R + 0.022f, c == A ? -75 : -60, c == A ? 100 : 35, f, all ? 12 : 6); }
            void Tube(float r, params Vector3[] p) => m.Bar(p, r, all ? 7 : 4, f, false);
            Tube(0.016f, bb, seat, new Vector3(-0.275f, 0.88f, 0)); Tube(0.017f, bb, new Vector3(0.12f, 0.36f, 0), new Vector3(0.30f, 0.56f, 0), neck); Tube(0.015f, new Vector3(-0.17f, 0.56f, 0), new Vector3(0.10f, 0.54f, 0), new Vector3(0.30f, 0.66f, 0), new Vector3(0.39f, 0.76f, 0)); Tube(0.021f, neck - Upw * 0.02f, head); foreach (int s in new[] { -1, 1 }) { var z = Out * (s * 0.05f); Tube(0.009f, bb + z * 0.6f, A + z); Tube(0.008f, seat + z * 0.3f, A + z); Tube(0.011f, neck + z * 0.5f, new Vector3(0.45f, 0.55f, 0) + z, B + z); }
            // bars swept back, grips, saddle on its springs, pedals, chain case, carrier, basket, lamp
            m.Bar(head, head + new Vector3(-0.02f, 0.13f, 0), 0.012f, 6, rim); var h = head + new Vector3(-0.02f, 0.13f, 0); foreach (int s in new[] { -1, 1 }) { m.Bar(new[] { h, h + new Vector3(0.05f, 0.03f, s * 0.10f), h + new Vector3(0.02f, 0.05f, s * 0.23f), h + new Vector3(-0.17f, 0.03f, s * 0.27f) }, 0.011f, all ? 6 : 4, rim, true); m.Bar(h + new Vector3(-0.07f, 0.04f, s * 0.255f), h + new Vector3(-0.19f, 0.028f, s * 0.272f), 0.017f, all ? 7 : 4, hide, true); }
            var sp = new Vector3(-0.28f, 0.93f, 0); m.Bar(new[] { sp + new Vector3(0.17f, 0.005f, 0), sp + new Vector3(0.05f, 0.012f, 0), sp + new Vector3(-0.10f, 0.02f, 0) }, 0.036f, all ? 8 : 5, hide, true, -1, 0.8f); foreach (int s in new[] { -1, 1 }) m.Ball(sp + new Vector3(-0.09f, 0.012f, s * 0.045f), 0.058f, hide, all ? 9 : 6, all ? 6 : 4); if (all) foreach (int s in new[] { -1, 1 }) m.Bar(sp + new Vector3(-0.1f, -0.06f, s * 0.05f), sp + new Vector3(-0.1f, -0.01f, s * 0.05f), 0.014f, 6, rim, true);
            m.Onto(new Vector3(-0.31f, 0.31f, 0.045f), Rt, Upw); var cs = new List<Vector2>(); for (int i = 0; i < 16; i++) { float a = i / 16f * Mathf.PI * 2; cs.Add(new Vector2((a < Mathf.PI ? 0.23f : -0.23f) - Mathf.Sin(a + Mathf.PI) * (a < Mathf.PI ? 0.11f : 0.055f), Mathf.Cos(a) * (a < Mathf.PI ? 0.105f : 0.055f))); } cs.Reverse(); m.Plate(cs, 0, 0.018f, f, -1, true); m.Here = was; m.Onto(new Vector3(x, 0.005f, 0.40f), new Vector3(way, 0, 0), new Vector3(0, 1, -0.22f));
            foreach (int s in new[] { -1, 1 }) { var e = bb + new Vector3(0.10f * s, -0.12f * s, s * 0.09f); m.Bar(bb + Out * (s * 0.07f), e, 0.009f, 5, rim, true); m.Box(e.x - 0.045f, e.x + 0.045f, e.y - 0.012f, e.y + 0.012f, s > 0 ? e.z : e.z - 0.08f, s > 0 ? e.z + 0.08f : e.z, tyre, 0.004f, Mason.All | Mason.Bk); }
            foreach (int s in new[] { -1, 1 }) m.Bar(new[] { seat + new Vector3(-0.02f, -0.06f, s * 0.055f), new Vector3(-0.74f, 0.73f, s * 0.06f) }, 0.006f, 4, rim); for (int i = 0; i < 4; i++) m.Bar(new Vector3(-0.36f - i * 0.12f, 0.736f, -0.06f), new Vector3(-0.36f - i * 0.12f, 0.736f, 0.06f), 0.005f, 4, rim); foreach (int s in new[] { -1, 1 }) m.Bar(A + Out * (s * 0.06f), new Vector3(-0.70f, 0.73f, s * 0.06f), 0.005f, 4, rim);
            m.Turned(new Vector3(0.50f, 0.80f, 0), Mason.Cut(0, 0, 0.011f, 0.01f, 0.05f, 0.02f), 6, rim); if (paint % 3 != 0) Basket(new Vector3(0.56f, 0.80f, 0), paint % 3 == 1); m.Ball(new Vector3(0.50f, 0.72f, 0), 0.038f, rim, 8, 5); m.Ball(new Vector3(0.525f, 0.72f, 0), 0.028f, new Stuff(Stuff.Hex("FFF1C8"), Stuff.Lamp), 7, 4); m.Here = was;
        }
        void Guard(Vector3 c, float r, float from, float to, in Stuff s, int n) { for (int i = 0; i < n; i++) { float a = Mathf.Lerp(from, to, i / (float)n) * -Mathf.Deg2Rad, b = Mathf.Lerp(from, to, (i + 1f) / n) * -Mathf.Deg2Rad; Vector3 p = c + new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0), q = c + new Vector3(Mathf.Sin(b) * r, Mathf.Cos(b) * r, 0), z = Out * 0.027f, d = (p + q) / 2 - c; m.Free(p - z, q - z, q + z, p + z, d, s); m.Free(p - z - d * 0.008f, q - z - d * 0.008f, q + z - d * 0.008f, p + z - d * 0.008f, -d, s); } }
        void Ring6(Vector3 c, float r, float t, in Stuff s, int n, int seg) { var p = new List<Vector3>(); for (int i = 0; i <= n; i++) { float a = i / (float)n * Mathf.PI * 2; p.Add(c + new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0)); } m.Bar(p, t, seg, s, false); }
        void Basket(Vector3 p, bool flowers)
        {
            var w = S("C79A5E", Stuff.Cloth); int rows = det == 3 ? 6 : 3; for (int i = 0; i < rows; i++) { float k = i / (rows - 1f), hx = Mathf.Lerp(0.10f, 0.135f, k), hz = Mathf.Lerp(0.13f, 0.17f, k), y = 0.2f * k; var r = new List<Vector3>(); for (int j = 0; j <= 12; j++) { float a = j / 12f * Mathf.PI * 2; r.Add(p + new Vector3(Mathf.Sin(a) * hx, y + (j % 2 == 0 ? 0.004f : -0.004f), Mathf.Cos(a) * hz)); } m.Bar(r, i == rows - 1 ? 0.013f : 0.0155f, det == 3 ? 5 : 4, i % 2 == 0 ? w : w.Dark(0.86f), false); }
            m.Turned(p, Mason.Cut(0, 0.005f, 0.10f, 0.005f), 10, w.Dark(0.7f)); if (flowers) Bush(p + Upw * 0.22f, new Vector3(0.12f, 0.10f, 0.14f), det == 3 ? 40 : 14, det == 3 ? 12 : 5, paintless++ % 7, 0.06f); else { m.Box(p.x - 0.07f, p.x + 0.06f, p.y + 0.02f, p.y + 0.23f, p.z - 0.05f, p.z + 0.06f, S("E8D9B8", Stuff.Cloth), 0.015f); m.Bar(p + new Vector3(0.02f, 0.06f, 0.08f), p + new Vector3(-0.03f, 0.40f, 0.04f), 0.022f, 6, S("D9A55C", Stuff.Cloth), true); }
        }
        int paintless;
        /// <summary>A crate of slats, as boxes of goods come in.</summary>
        protected void Crate(Vector3 p, float w, float h, float d, in Stuff wood)
        {
            if (det < 2) { if (det == 1) m.Box(p.x - w / 2, p.x + w / 2, p.y, p.y + h, p.z - d / 2, p.z + d / 2, wood, 0, Mason.L | Mason.R | Mason.Up); return; }
            m.Box(p.x - w / 2 + 0.012f, p.x + w / 2 - 0.012f, p.y + 0.01f, p.y + 0.03f, p.z - d / 2, p.z + d / 2 - 0.012f, wood.Dark(0.7f), 0, Mason.Up); int n = Mathf.Max(2, Mathf.RoundToInt(h / 0.11f)); float s = h / n; for (int i = 0; i < n; i++) { float y = p.y + i * s; var c = i % 2 == 0 ? wood : wood.Dark(0.92f); m.Box(p.x - w / 2, p.x + w / 2, y + 0.008f, y + s - 0.008f, p.z + d / 2 - 0.014f, p.z + d / 2, c, 0.003f, Mason.All | Mason.Bk); m.Box(p.x - w / 2, p.x + w / 2, y + 0.008f, y + s - 0.008f, p.z - d / 2, p.z - d / 2 + 0.014f, c, 0.003f, Mason.All | Mason.Bk); m.Box(p.x - w / 2, p.x - w / 2 + 0.014f, y + 0.008f, y + s - 0.008f, p.z - d / 2 + 0.014f, p.z + d / 2 - 0.014f, c, 0, Mason.All); m.Box(p.x + w / 2 - 0.014f, p.x + w / 2, y + 0.008f, y + s - 0.008f, p.z - d / 2 + 0.014f, p.z + d / 2 - 0.014f, c, 0, Mason.All); }
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) m.Box(p.x + a * (w / 2 - 0.03f) - 0.018f, p.x + a * (w / 2 - 0.03f) + 0.018f, p.y, p.y + h, p.z + b * (d / 2 - 0.026f) - 0.012f, p.z + b * (d / 2 - 0.026f) + 0.012f, wood.Dark(0.85f), 0, Mason.All | Mason.Bk);
        }
        protected void Barrel(Vector3 p, float r, float h)
        {
            var w = S("9A6B45", Stuff.Boards); m.Turned(p, Mason.Cut(r * 0.84f, 0, r * 0.95f, h * 0.25f, r, h * 0.5f, r * 0.95f, h * 0.75f, r * 0.84f, h, r * 0.78f, h, r * 0.77f, h - 0.03f, 0, h - 0.03f), det == 3 ? 18 : 10, w); if (det < 2) return; foreach (float k in new[] { 0.07f, 0.27f, 0.73f, 0.93f }) { float q = r * (1 - 0.16f * Mathf.Pow(Mathf.Abs(k - 0.5f) * 2, 2)) + 0.004f; m.Turned(p + Upw * (h * k - 0.018f), Mason.Cut(q, 0, q + 0.002f, 0.018f, q, 0.036f), det == 3 ? 18 : 10, Iron); }
        }
        void Bucket(Vector3 p, float r, float h, int bloom) { m.Turned(p, Mason.Cut(r * 0.74f, 0, r, h, r * 1.05f, h, r * 1.05f, h + 0.012f, r * 0.94f, h + 0.012f, r * 0.9f, h * 0.8f, 0, h * 0.8f), det == 3 ? 12 : 7, S(bloom % 2 == 0 ? "9FB0B4" : "6E8E88", Stuff.Metal)); if (bloom % 3 == 0) for (int i = 0; i < (det == 3 ? 3 : 1); i++) Tulips(p + new Vector3(dice.R(-0.03f, 0.03f), h * 0.85f, dice.R(-0.03f, 0.03f)), 7, 0.28f); else Bush(p + Upw * (h + r * 0.9f), new Vector3(r * 1.35f, r * 1.2f, r * 1.2f), det == 3 ? 26 : 8, det == 3 ? 14 : 6, bloom, 0.065f); }
        /// <summary>A round café table and a chair either side of it.</summary>
        void Table(Vector3 p, int hue)
        {
            var top = S("F1E9DA", Stuff.Stone); var paint = S(new[] { "3F6A66", "A6473E", "E3C48A" }[hue % 3], Stuff.Wood); m.Turned(p, Mason.Cut(0.2f, 0, 0.2f, 0.02f, 0.04f, 0.05f, 0.026f, 0.12f, 0.026f, 0.68f, 0.07f, 0.715f), det == 3 ? 12 : 7, Iron); m.Turned(p, Mason.Cut(0.06f, 0.712f, 0.31f, 0.715f, 0.325f, 0.725f, 0.325f, 0.738f, 0.31f, 0.745f, 0, 0.745f), det == 3 ? 24 : 12, top); Solid(p.x - 0.28f, p.x + 0.28f, 0, 0.745f, p.z - 0.28f, p.z + 0.28f);
            foreach (int s in new[] { -1, 1 })
            {
                var was = m.Here; m.Onto(p + new Vector3(s * 0.56f, 0, 0.02f), new Vector3(0.1f, 0, -s), Upw); m.Turned(new Vector3(0, 0.43f, 0), Mason.Cut(0.17f, 0, 0.195f, 0.008f, 0.195f, 0.026f, 0.17f, 0.032f, 0, 0.026f), det == 3 ? 16 : 8, paint); foreach (int a in new[] { -1, 1 }) { m.Bar(new Vector3(a * 0.18f, 0, 0.17f), new Vector3(a * 0.13f, 0.44f, 0.12f), 0.013f, det == 3 ? 6 : 4, paint, true); m.Bar(new[] { new Vector3(a * 0.19f, 0, -0.20f), new Vector3(a * 0.15f, 0.44f, -0.14f), new Vector3(a * 0.17f, 0.72f, -0.19f), new Vector3(a * 0.10f, 0.86f, -0.22f), new Vector3(0, 0.885f, -0.225f) }, 0.013f, det == 3 ? 6 : 4, paint, true); }
                if (det == 3) { foreach (int a in new[] { -1, 1 }) m.Bar(new[] { new Vector3(a * 0.07f, 0.45f, -0.15f), new Vector3(a * 0.085f, 0.66f, -0.185f), new Vector3(a * 0.04f, 0.78f, -0.205f), new Vector3(0, 0.795f, -0.21f) }, 0.009f, 5, paint); Ring6Flat(new Vector3(0, 0.2f, 0), 0.15f, 0.008f, paint); } m.Here = was;
            }
            if (det < 3) return; foreach (int s in new[] { -1, 1 }) { var c = p + new Vector3(s * 0.15f, 0.746f, 0.06f * s); m.Turned(c, Mason.Cut(0.02f, 0.002f, 0.062f, 0.008f, 0.064f, 0.013f, 0.02f, 0.007f), 12, White.As(Stuff.Plaster)); m.Turned(c, Mason.Cut(0.018f, 0.008f, 0.033f, 0.025f, 0.037f, 0.055f, 0.034f, 0.055f, 0.031f, 0.044f), 12, White.As(Stuff.Plaster)); m.Turned(c, Mason.Cut(0.031f, 0.044f, 0, 0.044f), 10, S("4A2E20", Stuff.Wood)); } m.Turned(p + Upw * 0.746f, Mason.Cut(0.02f, 0, 0.03f, 0.04f, 0.015f, 0.08f, 0.02f, 0.1f), 9, S("5E86A8", Stuff.Plaster)); Tulips(p + Upw * 0.83f, 3, 0.12f);
        }
        void Ring6Flat(Vector3 c, float r, float t, in Stuff s) { var p = new List<Vector3>(); for (int i = 0; i <= 14; i++) { float a = i / 14f * Mathf.PI * 2; p.Add(c + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r)); } m.Bar(p, t, 4, s, false); }
        /// <summary>A folding blackboard with the shop's words of the day.</summary>
        void Board2(Vector3 p, string words)
        {
            var w = S("8A6244", Stuff.Wood); var slate = S("2B3436", Stuff.Plaster); var was = m.Here; foreach (int s in new[] { 1, -1 }) { m.Here = was; m.Onto(p + Out * (s * 0.19f), new Vector3(s, 0, 0), new Vector3(0, 1, -0.19f * s)); m.Box(-0.26f, 0.26f, 0.12f, 0.92f, -0.012f, 0, slate, 0, Mason.All | Mason.Bk); m.Box(-0.29f, -0.24f, 0, 0.96f, -0.018f, 0.014f, w, 0.005f, Mason.All | Mason.Bk); m.Box(0.24f, 0.29f, 0, 0.96f, -0.018f, 0.014f, w, 0.005f, Mason.All | Mason.Bk); m.Box(-0.24f, 0.24f, 0.90f, 0.95f, -0.018f, 0.014f, w, 0.005f, Mason.All | Mason.Bk); m.Box(-0.24f, 0.24f, 0.10f, 0.15f, -0.018f, 0.014f, w, 0.005f, Mason.All | Mason.Bk); if (s > 0 && det == 3) { for (int i = 0; i < 3; i++) m.Stroke(new[] { new Vector2(-0.16f, 0.46f - i * 0.1f), new Vector2(-0.02f, 0.47f - i * 0.1f), new Vector2(0.16f - i * 0.04f, 0.455f - i * 0.1f) }, 0.012f, 0.002f, S(i == 1 ? "F2C9B8" : "F2EDDF", Stuff.Plaster)); spots.Add(new Spot { what = Spot.Is.Words, at = m.At(new Vector3(0, 0.72f, 0.012f)), text = words, size = new Vector3(0.42f, 0.1f, 0), c = Stuff.Hex("F6EFDC"), n = 2 }); } }
            m.Here = was; Solid(p.x - 0.28f, p.x + 0.28f, 0, 0.9f, p.z - 0.2f, p.z + 0.2f);
        }
        static readonly string[] Today = { "Old Gouda", "Warm bread", "Tulips today", "Second hand", "Repairs", "Apple tart", "Blue and white", "Kites are in", "Strings cut", "Shades made", "Fresh fudge", "Framing" };
        static readonly Color32[] Spines = Stuff.Hexes("8E3B36 2E5E58 34506E C98F4E 6E2E4A E3C48A 5B7A52 4A3A5A");

        /// <summary>What stands on the pavement: free are the stretches of wall with nothing before them.</summary>
        protected void Pavement(List<(float a, float b)> free, bool shop, int trade, float door, int seed)
        {
            if (det < 1) return; var p = new Dice(seed * 17 + 3); var wood = S(p.P(0.5f) ? "B98A5C" : "A77B55", Stuff.Boards);
            foreach (var (a, b) in free)
            {
                float w = b - a, c = (a + b) / 2; if (w < 0.6f) continue;
                if (!shop)
                {
                    if (w > 1.9f && p.P(0.48f)) { float x = p.R(a + 0.93f, b - 0.93f); int way = p.P(0.5f) ? 1 : -1; Bike(x, way, p.I(21)); if (w > 3.6f && p.P(0.4f)) { float x2 = x > c ? a + 0.95f : b - 0.95f; if (Mathf.Abs(x2 - x) > 1.85f) Bike(x2, -way, p.I(21)); } }
                    else if (p.P(0.3f)) { Barrel(new Vector3(c, 0, 0.34f), 0.26f, 0.72f); if (det > 1) Bush(new Vector3(c, 0.92f, 0.34f), new Vector3(0.28f, 0.24f, 0.27f), det == 3 ? 90 : 22, det == 3 ? 26 : 9, p.I(7), 0.075f); Solid(c - 0.24f, c + 0.24f, 0, 0.7f, 0.1f, 0.58f); }
                    else if (w > 1.1f && p.P(0.35f)) { Crate(new Vector3(c - 0.1f, 0, 0.3f), 0.56f, 0.34f, 0.4f, wood); Crate(new Vector3(c - 0.04f, 0.342f, 0.29f), 0.5f, 0.3f, 0.36f, wood.Dark(0.9f)); Solid(c - 0.4f, c + 0.22f, 0, 0.64f, 0.1f, 0.5f); }
                    continue;
                }
                if (det < 2) continue;
                switch (trade)
                {
                    case 5: if (w > 1.7f) Table(new Vector3(c, 0, 0.72f), seed); break;
                    case 2: { int n = Mathf.Clamp((int)(w / 0.36f), 1, 7); for (int i = 0; i < n; i++) { float x = Mathf.Lerp(a + 0.2f, b - 0.2f, n == 1 ? 0.5f : i / (n - 1f)); Bucket(new Vector3(x, 0, 0.62f + (i % 2) * 0.06f), 0.14f, 0.28f, p.I(21)); if (i % 2 == 0) { Crate(new Vector3(x, 0, 0.30f), 0.32f, 0.26f, 0.28f, wood); Bucket(new Vector3(x, 0.262f, 0.30f), 0.12f, 0.24f, p.I(21)); } } Solid(a + 0.1f, b - 0.1f, 0, 0.5f, 0.1f, 0.74f); break; }
                    case 3: if (w > 1.0f) { float bw = Mathf.Min(1.2f, w - 0.2f); foreach (int s in new[] { -1, 1 }) m.Box(c + s * (bw / 2 - 0.04f) - 0.025f, c + s * (bw / 2 - 0.04f) + 0.025f, 0, 0.42f, 0.22f, 0.62f, wood.Dark(0.8f), 0.006f, Mason.All | Mason.Bk); Crate(new Vector3(c, 0.40f, 0.42f), bw, 0.16f, 0.44f, wood); foreach (float z in new[] { 0.31f, 0.52f }) for (float x = c - bw / 2 + 0.03f; x < c + bw / 2 - 0.06f;) { float t = p.R(0.018f, 0.045f), h = p.R(0.17f, 0.24f); m.Box(x, x + t - 0.002f, 0.44f, 0.44f + h, z - 0.075f, z + 0.075f, new Stuff(Spines[p.I(8)], Stuff.Cloth), 0.003f, Mason.All | Mason.Bk); x += t; } Solid(c - bw / 2, c + bw / 2, 0, 0.6f, 0.2f, 0.64f); } break;
                    case 0: if (w > 0.8f) { Barrel(new Vector3(c, 0, 0.42f), 0.25f, 0.62f); for (int i = 0; i < 3; i++) m.Turned(new Vector3(c + 0.01f * i, 0.63f + i * 0.115f, 0.42f), Mason.Cut(0.19f - i * 0.02f, 0, 0.215f - i * 0.02f, 0.03f, 0.215f - i * 0.02f, 0.08f, 0.19f - i * 0.02f, 0.11f, 0, 0.112f), det == 3 ? 20 : 10, S(i == 1 ? "D9523E" : "F0C255", Stuff.Plaster)); Solid(c - 0.24f, c + 0.24f, 0, 0.62f, 0.18f, 0.66f); } break;
                    default: if (w > 1.2f && p.P(0.6f)) { Crate(new Vector3(c, 0, 0.36f), 0.6f, 0.34f, 0.4f, wood); Bush(new Vector3(c, 0.42f, 0.36f), new Vector3(0.28f, 0.2f, 0.2f), det == 3 ? 60 : 16, det == 3 ? 18 : 6, p.I(7), 0.07f); Solid(c - 0.3f, c + 0.3f, 0, 0.36f, 0.16f, 0.56f); } break;
                }
            }
            if (shop && det > 1 && p.P(0.7f)) Board2(new Vector3(door + (p.P(0.5f) ? 0.95f : -0.95f), 0, 1.35f), Today[trade]);
        }
    }
}
