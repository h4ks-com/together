using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Fireworks
{
    // Rounds, gold, and what falls slowly. The shapes, what stands on the ground, the creatures and the words have files of their own.
    public static partial class Kinds
    {
        static partial void AddMore(List<Kind> to)
        {
            AddRoundsToo(to); AddGold(to); AddFalling(to); AddShapes(to); AddGround(to); AddWater(to); AddCreatures(to); AddWords(to);
        }

        // ------------------------------------------------------------------ what they are all made with

        static Color L(string html) => Paint(html, "#FFD27A").linear;
        static Color Mix(Color a, Color b, float k) => new Color(a.r + (b.r - a.r) * k, a.g + (b.g - a.g) * k, a.b + (b.b - a.b) * k, 1f);
        /// <summary>A color of the rainbow, soft: h goes round once from 0 to 1.</summary>
        static Color Hue(float h, float full = 0.78f)
        {
            h = (h - Mathf.Floor(h)) * 6f; float x = 1 - Mathf.Abs(h % 2f - 1), r = h < 1 || h >= 5 ? 1 : h < 2 || h >= 4 ? x : 0, g = h >= 1 && h < 3 ? 1 : h < 1 || h >= 3 && h < 4 ? x : 0, b = h >= 3 && h < 5 ? 1 : h >= 2 && h < 3 || h >= 5 ? x : 0;
            float Up(float v) { v = 1 - full + v * full; return v * v; } return new Color(Up(r), Up(g), Up(b), 1f);
        }
        /// <summary>How the box stands, with the way the item is turned: its front, its right.</summary>
        static Quaternion Facing(Shot s) => Quaternion.Euler(0, s.yaw + s.item.way, 0);
        static Quaternion Tilt(Shot s, float least, float most) => Quaternion.Euler(0, s.Any(0, 360), 0) * Quaternion.Euler(s.Any(least, most), 0, 0);
        static Vector3 Round(float a, float r = 1f) => new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        const float Tau = Mathf.PI * 2;

        /// <summary>Climbs and opens at the top: the burst to fill. A small one gives the land less light than a large one.</summary>
        static Burst Round(Shot s, float light = 1f, float loud = 1f, float pitch = 1f, float thick = 1f) { s.Climb(s.top, 0, null, thick); var b = s.Add(s.top, s.rise); b.light = light * Mathf.Clamp(s.size * s.size, 0.2f, 1.15f); b.glow = Soft(s.A); s.Sound("open", s.rise, s.top, loud, pitch); return b; }
        /// <summary>The light a color gives to the land: the color itself, a little paler.</summary>
        static Color Soft(Color linear) { float m = Mathf.Max(0.05f, Mathf.Max(linear.r, Mathf.Max(linear.g, linear.b))); return Mix(new Color(linear.r / m, linear.g / m, linear.b / m), Color.white, 0.15f).gamma; }

        /// <summary>Where a star is so many seconds after it left (as the shader has it, without glide or sway).</summary>
        static Vector3 Fly(in Star q, float t, float hang = 0) { float k = Mathf.Max(q.drag, 0.01f), tf = Mathf.Max(0, t - hang); var p = q.from + q.way * ((1 - Mathf.Exp(-k * t)) / k); p.y -= 9.81f * q.fall * (tf - (1 - Mathf.Exp(-k * tf)) / k) / k; return p; }

        static Kind Make(List<Kind> to, string group, string id, string name, string about, string a, string b, string c, float lasts, Action<Shot> make, float height = 170f, float rise = 2.4f)
        {
            var k = new Kind { id = id, name = name, group = group, about = about, a = a, b = b, c = c, lasts = lasts, make = make, height = height, rise = rise }; to.Add(k); return k;
        }

        // ------------------------------------------------------------------ rounds

        static void AddRoundsToo(List<Kind> to)
        {
            const string G = "Rounds";
            Make(to, G, "dahlia", "Dahlia", "A few large, fat petals of light, wide open.", "#FF5C8A", "#FFB347", "#FFF0B8", 5.6f, s =>
            {
                var b = Round(s); float v = 82f * s.size; const int n = 84;
                for (int i = 0; i < n; i++) { var w = s.Even(i, n, 0.03f); for (int j = 0; j < 4; j++) b.stars.Add(new Star { way = (w + s.Way() * 0.035f) * v * (1f - j * 0.075f), drag = 2f, fall = 0.32f, life = s.Any(4.2f, 5.4f), size = (1.5f - j * 0.22f) * s.size, tail = 0.22f, a = j < 2 ? s.A : Mix(s.A, s.B, 0.5f), b = s.B }); }
                for (int i = 0; i < 60; i++) b.stars.Add(new Star { way = s.Even(i, 60) * v * 0.3f, drag = 2.1f, fall = 0.3f, life = s.Any(3.6f, 4.6f), size = 0.9f * s.size, a = s.C, b = s.B });
            });
            Make(to, G, "spider", "Spider", "Long straight legs that shoot out and hardly bend.", "#FFD98A", "#FF8A3C", "#FFF2D0", 5f, s =>
            {
                var b = Round(s, 0.9f, 1f, 1.1f); b.joints = 8; b.drawn = 0.05f; float v = 150f * s.size; const int n = 58;
                for (int i = 0; i < n; i++) { var w = s.Even(i, n, 0.1f); for (int j = 0; j < 3; j++) b.stars.Add(new Star { way = w * v * (1 - j * 0.12f) * s.Any(0.97f, 1.03f), drag = 2.7f, fall = 0.16f, life = s.Any(3.7f, 4.7f), size = (0.95f - j * 0.15f) * s.size, tail = 1.5f, a = s.A, b = s.B }); }
            });
            Make(to, G, "palm", "Palm", "A thick golden trunk, then great fronds that bend over.", "#FFC25A", "#6FCF5A", "#FFE3A0", 7.5f, s =>
            {
                var b = Round(s, 1f, 1f, 0.85f, 2.4f); b.joints = 10; float v = 60f * s.size; const int fronds = 10;
                for (int i = 0; i < fronds; i++) { float a = Tau * (i + s.Any(-0.2f, 0.2f)) / fronds; var w = Round(a, 0.86f) + Vector3.up * s.Any(0.25f, 0.75f); for (int j = 0; j < 32; j++) { float f = 0.2f + 0.85f * j / 32f; b.stars.Add(new Star { way = (w * f + s.Way() * 0.05f * f) * v * 1.2f, drag = 1.05f, fall = 0.4f + 0.5f * f, life = s.Any(5.2f, 7f), size = (0.95f - 0.3f * f) * s.size, tail = 1.5f, a = s.A, b = Mix(s.A, s.B, 0.75f) }); } }
                // (the trunk hangs on after the climb)
                var t = s.Add(s.box, s.rise * 0.45f); t.light = 0.12f; t.joints = 3; var d = s.top - s.box; for (int i = 0; i < 90; i++) { float f = Mathf.Lerp(0.32f, 0.99f, i / 89f); t.stars.Add(new Star { from = d * f + s.Way() * 0.9f, way = Vector3.up * 1.2f, drag = 0.6f, fall = 0.05f, delay = s.rise * 0.5f * f, life = s.Any(4.4f, 5.6f), size = 1.05f * s.size, tail = 0.9f, a = s.A, b = Mix(s.A, new Color(0.5f, 0.12f, 0.02f), 0.6f) }); }
            }, 150f);
            Make(to, G, "ring", "Ring", "One clear ring with a small heart in the middle.", "#6FE3FF", "#4C7BFF", "#FFE08A", 5.2f, s =>
            {
                var b = Round(s, 0.7f); var q = Tilt(s, 25, 75); Ring(s, b, q, 92, 74f, s.A, s.B, 0.95f); for (int i = 0; i < 70; i++) b.stars.Add(new Star { way = s.Even(i, 70) * 17f * s.size, drag = 2f, fall = 0.28f, life = s.Any(3.6f, 4.6f), size = 0.7f * s.size, a = s.C, b = Mix(s.C, s.B, 0.5f) });
            });
            Make(to, G, "doublering", "Double ring", "A ring inside a ring, each its own color.", "#FF7AC8", "#7A8CFF", "#FFD98A", 5.4f, s =>
            {
                var b = Round(s, 0.8f); var q = Tilt(s, 25, 70); Ring(s, b, q, 104, 82f, s.A, Mix(s.A, s.C, 0.5f), 0.95f); Ring(s, b, q, 64, 48f, s.B, Mix(s.B, s.C, 0.5f), 0.85f); Ring(s, b, q, 26, 20f, s.C, s.C, 0.75f);
            });
            Make(to, G, "crossedrings", "Crossed rings", "Three rings through one another, like a globe of hoops.", "#7CFFB2", "#5AC8FF", "#FF9AD5", 5.4f, s =>
            {
                var b = Round(s, 0.9f); var q = Tilt(s, 10, 40); Ring(s, b, q, 92, 76f, s.A, Mix(s.A, s.B, 0.4f), 0.9f); Ring(s, b, q * Quaternion.Euler(90, 0, 0), 92, 76f, s.B, Mix(s.B, s.C, 0.4f), 0.9f); Ring(s, b, q * Quaternion.Euler(0, 0, 90), 92, 76f, s.C, Mix(s.C, s.A, 0.4f), 0.9f);
            });
            Make(to, G, "planet", "Ringed planet", "A round world with a wide, tilted ring about it.", "#FFB56B", "#B98CFF", "#FFE9B8", 6.6f, s =>
            {
                var b = Round(s, 0.95f); b.hang = 2.6f; b.keep = 0.6f; var q = Tilt(s, 18, 28);
                for (int i = 0; i < 300; i++) { var w = s.Even(i, 300, 0.02f); b.stars.Add(new Star { way = q * w * 42f * s.size, drag = 2.4f, fall = 0.25f, life = s.Any(5.2f, 6.4f), size = 0.8f * s.size, a = Mix(s.A, s.C, Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(w.y * 9f))), b = s.A }); }
                Ring(s, b, q, 130, 74f, s.B, Mix(s.B, s.C, 0.4f), 0.75f, 2.4f, 6f); Ring(s, b, q, 110, 64f, Mix(s.B, s.C, 0.4f), s.B, 0.6f, 2.4f, 6f); Ring(s, b, q, 140, 82f, Mix(s.B, s.C, 0.25f), s.B, 0.5f, 2.4f, 6f);
            });
            Make(to, G, "crossette", "Crossette", "Every star flies out and parts into four, crosses all over the sky.", "#8AF0FF", "#FFD27A", "#FF9AC4", 6.2f, s =>
            {
                var b = Round(s, 0.9f); b.joints = 6; const int n = 26; float part = 1.15f;
                for (int i = 0; i < n; i++)
                {
                    var p = new Star { way = s.Even(i, n, 0.08f) * 96f * s.size, drag = 1.7f, fall = 0.25f, life = part * 2.05f, size = 1.05f * s.size, tail = 0.55f, a = s.A, b = Mix(s.A, s.B, 0.5f) }; b.stars.Add(p); float t = part + s.Any(-0.12f, 0.2f); var at = Fly(p, t); var ahead = (Fly(p, t + 0.05f) - at) / 0.05f; var one = Vector3.Cross(p.way, Vector3.up + s.Way() * 0.2f).normalized; var two = Vector3.Cross(p.way, one).normalized; float turn = s.Any(0, 1.5f);
                    for (int j = 0; j < 4; j++) { float a = turn + j * Tau / 4; var w = one * Mathf.Cos(a) + two * Mathf.Sin(a); for (int m = 0; m < 3; m++) b.stars.Add(new Star { from = at, way = ahead * 0.5f + w * (34f - m * 5f) * s.size, drag = 1.7f, fall = 0.3f, delay = t, life = s.Any(3f, 3.9f), size = (0.85f - m * 0.15f) * s.size, tail = 0.6f, a = s.B, b = s.C }); }
                }
                s.Sound("open", s.rise + part, s.top, 0.35f, 1.5f);
            });
            Make(to, G, "lateheart", "Late bloom", "A wide pale round, and when it hangs there, a second one opens in its heart.", "#BFD4FF", "#6E7BFF", "#FF6FA8", 7f, s =>
            {
                var b = Round(s, 0.52f); b.joints = 7; for (int i = 0; i < 220; i++) b.stars.Add(new Star { way = s.Even(i, 220) * 84f * s.size * s.Any(0.97f, 1.03f), drag = 2f, fall = 0.28f, life = s.Any(4.4f, 5.6f), size = 0.6f * s.size, tail = 0.6f, a = s.A, b = s.B });
                var c = s.Add(s.top - Vector3.up * 1.5f, s.rise + 1.7f); c.light = 0.55f * Mathf.Clamp(s.size * s.size, 0.2f, 1.15f); c.glow = Soft(s.C); c.open = 1f; for (int i = 0; i < 260; i++) c.stars.Add(new Star { way = s.Even(i, 260) * 44f * s.size * (i % 3 == 0 ? 0.6f : 1f), drag = 1.9f, fall = 0.3f, life = s.Any(4.2f, 5.2f), size = 0.95f * s.size, tail = 0.14f, a = i % 3 == 0 ? Mix(s.C, Color.white, 0.4f) : s.C, b = Mix(s.C, s.B, 0.4f) });
                s.Sound("open", s.rise + 1.7f, s.top, 0.7f, 1.15f);
            });
            Make(to, G, "ghost", "Ghost", "A hollow round that shows itself as color after color travels across it.", "#59E0C0", "#A46BFF", "#FF9F6B", 9.4f, s =>
            {
                var b = Round(s, 0.75f, 0.8f, 0.8f); b.open = 0.9f; var q = Facing(s); const int n = 300; float R = 38f * s.size;
                for (int turn = 0; turn < 3; turn++) for (int i = 0; i < n; i++)
                    {
                        var w = s.Even(i, n, 0.03f); float along = turn == 0 ? w.x : turn == 1 ? -w.y : -w.x * 0.7f + w.y * 0.7f, d = turn * 2.1f + (along * 0.5f + 0.5f) * 1.9f + s.Any(0, 0.15f); var c = turn == 0 ? s.A : turn == 1 ? s.B : s.C; float grown = R * (0.86f + 0.04f * d); var from = q * w * grown; from.y -= 0.35f * d * d * 0.5f;
                        b.stars.Add(new Star { from = from, way = q * w * 1.6f + Vector3.down * 0.35f * d, drag = 0.05f, fall = 0.004f, delay = d, life = s.Any(2.5f, 3f), size = 0.85f * s.size, a = c, b = Mix(c, turn == 0 ? s.B : turn == 1 ? s.C : s.A, 0.35f) });
                    }
                // (what carries it there: a thin puff of short stars)
                for (int i = 0; i < 60; i++) b.stars.Add(new Star { way = s.Even(i, 60) * 78f * s.size, drag = 2.1f, fall = 0.1f, life = 2.2f, size = 0.45f * s.size, tail = 0.4f, a = s.A * 0.6f, b = s.B * 0.5f });
            });
            Make(to, G, "rainbow", "Rainbow round", "All the colors, one beside the other, round the whole ball.", "#FF6B6B", "#FFD27A", "#6FA8FF", 5.6f, s =>
            {
                var b = Round(s); b.glow = new Color(1f, 0.9f, 0.85f); b.joints = 7; var q = Tilt(s, 0, 40); float turn = s.Any(0, 1); const int n = 320; for (int i = 0; i < n; i++) { var w = s.Even(i, n, 0.03f); var c = Hue(turn + Mathf.Atan2(w.z, w.x) / Tau); b.stars.Add(new Star { way = q * w * 84f * s.size * s.Any(0.97f, 1.03f), drag = 2f, fall = 0.33f, life = s.Any(4f, 5.2f), size = 0.72f * s.size, tail = 0.45f, a = c, b = Mix(c, Hue(turn + 0.12f + Mathf.Atan2(w.z, w.x) / Tau), 0.7f) }); }
            });
            Make(to, G, "halves", "Two halves", "One half in one color, the other in another, and they trade places.", "#FF5A7A", "#4FC3FF", "#FFE6A8", 5.4f, s =>
            {
                var b = Round(s); var way = Facing(s) * new Vector3(0.86f, 0.5f, 0f); const int n = 360; for (int i = 0; i < n; i++) { var w = s.Even(i, n); bool one = Vector3.Dot(w, way) > 0; b.stars.Add(new Star { way = w * 80f * s.size * s.Any(0.97f, 1.03f), drag = 2.1f, fall = 0.33f, life = s.Any(4f, 5f), size = 0.8f * s.size, tail = 0.18f, a = one ? s.A : s.B, b = one ? s.B : s.A }); }
                for (int i = 0; i < 50; i++) b.stars.Add(new Star { way = s.Even(i, 50) * 20f * s.size, drag = 2f, fall = 0.3f, life = s.Any(3.6f, 4.4f), size = 0.8f * s.size, a = s.C, b = s.C });
            });
            Make(to, G, "diadem", "Diadem", "Long fine rays, and a cluster that stays glowing in the middle.", "#C7A6FF", "#FF8AD0", "#FFE9A6", 6.6f, s =>
            {
                var b = Round(s); b.joints = 8; b.keep = 0.55f; for (int i = 0; i < 210; i++) b.stars.Add(new Star { way = s.Even(i, 210) * 92f * s.size * s.Any(0.96f, 1.04f), drag = 2f, fall = 0.36f, life = s.Any(3.8f, 4.8f), size = 0.58f * s.size, tail = 0.8f, a = s.A, b = s.B });
                for (int i = 0; i < 90; i++) b.stars.Add(new Star { way = s.Way() * s.Any(4f, 22f) * s.size, drag = 1.8f, fall = 0.14f, life = s.Any(5.4f, 6.4f), size = 0.95f * s.size, a = s.C, b = Mix(s.C, s.A, 0.3f) });
            });
            Make(to, G, "nested", "Three in one", "Three rounds, one inside the other, each a color of its own.", "#5CA8FF", "#9CFF9A", "#FFB04A", 5.6f, s =>
            {
                var b = Round(s, 1f, 1f, 0.92f); foreach (var (v, n, c, z) in new[] { (90f, 260, s.A, 0.72f), (56f, 170, s.B, 0.76f), (26f, 90, s.C, 0.85f) }) for (int i = 0; i < n; i++) b.stars.Add(new Star { way = s.Even(i, n, 0.03f) * v * s.size, drag = 2.1f, fall = 0.3f, life = s.Any(4.2f, 5.4f), size = z * s.size, tail = 0.15f, a = c, b = Mix(c, s.A, 0.35f) });
            });
            Make(to, G, "blossoms", "Bouquet", "One round that opens into sixteen small ones, all over.", "#FF9EC7", "#8AB4FF", "#FFE08A", 6.4f, s =>
            {
                var b = Round(s, 1f, 0.8f, 0.9f); const int n = 16; for (int i = 0; i < n; i++)
                {
                    var carry = new Star { way = s.Even(i, n, 0.25f) * 92f * s.size * s.Any(0.8f, 1.05f), drag = 2f, fall = 0.12f, life = 1.9f, size = 0.55f * s.size, tail = 0.6f, a = Mix(s.C, s.A, 0.3f) * 0.8f, b = s.C * 0.4f }; b.stars.Add(carry); float t = 0.95f + 0.75f * i / n; var at = Fly(carry, t); var c = i % 3 == 0 ? s.A : i % 3 == 1 ? s.B : s.C; var d = i % 3 == 0 ? s.B : i % 3 == 1 ? s.C : s.A;
                    for (int j = 0; j < 46; j++) b.stars.Add(new Star { from = at, way = s.Even(j, 46) * 25f * s.size * (j % 5 == 0 ? 0.45f : 1f), drag = 2.1f, fall = 0.3f, delay = t, life = s.Any(3.2f, 4.4f), size = 0.62f * s.size, tail = 0.14f, a = c, b = Mix(c, d, 0.6f) });
                }
                s.Sound("open", s.rise + 1f, s.top, 0.5f, 1.35f); s.Sound("open", s.rise + 1.6f, s.top + Vector3.right * 20, 0.4f, 1.5f);
            });
            Make(to, G, "octopus", "Octopus", "Eight heavy arms that reach out, curl over and hang.", "#A78BFF", "#FF7E9D", "#FFD7F0", 7.4f, s =>
            {
                var b = Round(s, 0.9f, 1f, 0.8f); b.joints = 9; float turn = s.Any(0, 1); for (int i = 0; i < 8; i++) { var w = Round(turn + Tau * i / 8f) + Vector3.up * (i % 2 == 0 ? 0.55f : 0.25f); for (int j = 0; j < 26; j++) { float f = 0.12f + 0.9f * j / 26f; b.stars.Add(new Star { way = (w * f + s.Way() * 0.04f) * 66f * s.size, drag = 1.25f, fall = 0.15f + 0.95f * f * f, life = s.Any(5.4f, 7f), size = (1.25f - 0.75f * f) * s.size, tail = 0.8f, a = s.A, b = s.B }); } }
                for (int i = 0; i < 90; i++) { var w = s.Even(i, 90); w.y = Mathf.Abs(w.y) * 1.2f; b.stars.Add(new Star { way = w * 15f * s.size, drag = 1.6f, fall = 0.1f, life = s.Any(5.2f, 6.6f), size = 0.85f * s.size, a = s.C, b = s.A }); }
            });
            Make(to, G, "dandelion", "Dandelion", "A fine white-gold clock on a stem; then the wind takes its seeds.", "#FFF0CF", "#BFD9FF", "#7ED67A", 12f, s =>
            {
                var b = Round(s, 0.6f, 0.7f, 1.1f); b.joints = 4; b.keep = 0.7f; b.sway = new Vector2(1.2f, 0.9f); b.drawn = 0.3f; var wind = Facing(s) * new Vector3(1f, 0.32f, 0.2f); float R = 27f * s.size; const int n = 190;
                for (int i = 0; i < n; i++) { var w = s.Even(i, n, 0.03f); float go = 2.6f + 2.6f * (0.5f - 0.5f * Vector3.Dot(w, wind.normalized)) + s.Any(0, 1.2f); b.stars.Add(new Star { way = w * R * 2.4f, drag = 2.4f, life = s.Any(9.5f, 11.8f), size = 0.75f * s.size, tail = 0.3f, a = s.A, b = s.B, glide = (wind * s.Any(45, 95) + s.Way() * 16f) * s.size, glideAt = go, glideFor = s.Any(6f, 8f) }); if (i % 2 == 0) b.stars.Add(new Star { way = w * R * 1.35f, drag = 2.4f, life = s.Any(4.2f, 5.5f), size = 0.4f * s.size, a = s.A * 0.6f, b = s.B * 0.5f }); }
                for (int i = 0; i < 50; i++) b.stars.Add(new Star { way = s.Even(i, 50) * 9f * s.size, drag = 2.4f, life = s.Any(6.5f, 8f), size = 0.7f * s.size, a = Mix(s.A, new Color(1f, 0.6f, 0.15f), 0.5f), b = s.C });
                for (int i = 0; i < 46; i++) { float f = (i + 1) / 46f; b.stars.Add(new Star { way = new Vector3(Mathf.Sin(f * 2.2f) * 5f, -f * 66f, 0) * s.size * 2.4f, drag = 2.4f, life = s.Any(6.5f, 8f), size = 0.75f * s.size, a = s.C, b = s.C * 0.7f }); }
            });
            Make(to, G, "sunset", "Evening sky", "A round that is violet above and runs down through rose to deep orange.", "#8C6BFF", "#FF6FA3", "#FFA545", 5.8f, s =>
            {
                var b = Round(s); const int n = 380; for (int i = 0; i < n; i++) { var w = s.Even(i, n, 0.04f); float h = 0.5f - 0.5f * w.y; var c = h < 0.5f ? Mix(s.A, s.B, h * 2) : Mix(s.B, s.C, h * 2 - 1); b.stars.Add(new Star { way = w * (i % 5 == 0 ? 44f : 82f) * s.size * s.Any(0.97f, 1.03f), drag = 2.05f, fall = 0.36f, life = s.Any(4.2f, 5.5f), size = 0.8f * s.size, tail = 0.25f, a = c, b = Mix(c, s.C, 0.5f) }); }
            });
            Make(to, G, "shooting", "Shooting stars", "A dozen long stars that cross the sky, one after another.", "#DDE8FF", "#7FA8FF", "#FFE3B0", 10f, s =>
            {
                var b = s.Add(s.box + Vector3.up * (s.top - s.box).magnitude, 0); b.light = 0.3f; b.glow = Soft(s.A); b.joints = 14; b.drawn = 0.2f; b.bright = 0.8f; var q = Facing(s); for (int i = 0; i < 11; i++) { var way = q * new Vector3(1f, s.Any(-0.34f, -0.2f), s.Any(-0.12f, 0.12f)) * s.Any(34f, 48f) * s.size; var from = q * new Vector3(s.Any(-130, -30), s.Any(-20, 45), s.Any(-50, 50)) * s.size; float d = i * 0.52f + s.Any(0, 0.2f); var c = i % 3 == 2 ? s.C : s.A; b.stars.Add(new Star { from = from, way = way, drag = 0.06f, fall = 0.02f, delay = d, life = s.Any(3.2f, 4.3f), size = 1.7f * s.size, tail = 1.9f, a = c, b = Mix(c, s.B, 0.6f) }); b.stars.Add(new Star { from = from, way = way, drag = 0.06f, fall = 0.02f, delay = d, life = 3.4f, size = 0.8f * s.size, tail = 2.6f, a = s.B * 0.7f, b = s.B * 0.4f }); }
            }, 150f, 0f);
        }

        static void Ring(Shot s, Burst b, Quaternion q, int n, float v, Color a, Color to, float size, float drag = 2f, float lives = 4.9f) { for (int i = 0; i < n; i++) b.stars.Add(new Star { way = q * Round(Tau * i / n) * v * s.size * s.Any(0.99f, 1.01f), drag = drag, fall = 0.28f, life = lives * s.Any(0.84f, 1f), size = size * s.size, tail = 0.14f, a = a, b = to }); }

        // ------------------------------------------------------------------ gold

        static void AddGold(List<Kind> to)
        {
            const string G = "Gold";
            Make(to, G, "crown", "Brocade crown", "Hundreds of golden threads that open wide and hang down round the whole sky.", "#FFCB70", "#C9742A", "#FFE7B0", 9f, s =>
            {
                var b = Round(s, 1f, 1f, 0.75f); b.joints = 11; b.open = 1.1f; const int n = 300; for (int i = 0; i < n; i++) { var w = s.Even(i, n); b.stars.Add(new Star { way = w * 84f * s.size * s.Any(0.93f, 1.04f), drag = 1.5f, fall = 0.8f, life = s.Any(6.4f, 8.6f), size = 0.48f * s.size, tail = 2f, a = i % 4 == 0 ? s.C : s.A, b = s.B }); }
                s.Sound("rustle", s.rise + 0.9f, s.top - Vector3.up * 20, 0.6f);
            }, 210f);
            Make(to, G, "horsetail", "Horsetail", "A short push upward, and then it all pours down in one long golden tail.", "#FFC466", "#D06F2C", "#FFE2A6", 9f, s =>
            {
                var b = Round(s, 0.8f, 0.9f, 0.9f); b.joints = 12; const int n = 150; for (int i = 0; i < n; i++) { var w = Round(s.Any(0, Tau), Mathf.Sqrt(s.Any(0, 1)) * 15f) + Vector3.up * s.Any(16f, 34f); b.stars.Add(new Star { way = w * s.size, drag = 0.95f, fall = 0.85f, delay = s.Any(0f, 0.7f), life = s.Any(6f, 8.2f), size = 0.55f * s.size, tail = 2.4f, a = i % 3 == 0 ? s.C : s.A, b = s.B }); }
                s.Sound("rustle", s.rise + 0.8f, s.top - Vector3.up * 30, 0.6f, 0.95f);
            }, 200f);
            Make(to, G, "golddust", "Gold dust", "A cloud of the finest gold, sinking slowly like dust in a sunbeam.", "#FFD894", "#E08F3E", "#FFF0CC", 10f, s =>
            {
                var b = Round(s, 0.7f, 0.7f, 0.85f); b.open = 1.4f; b.sway = new Vector2(0.9f, 0.6f); const int n = 900; for (int i = 0; i < n; i++) b.stars.Add(new Star { way = s.Way() * 96f * Mathf.Pow(s.Any(0.02f, 1f), 0.4f) * s.size, drag = 2.2f, fall = s.Any(0.35f, 0.6f), delay = s.Any(0f, 0.4f), life = s.Any(6.5f, 9.5f), size = s.Any(0.34f, 0.55f) * s.size, a = i % 3 == 0 ? s.C : s.A, b = s.B });
                s.Sound("rustle", s.rise + 0.8f, s.top, 0.5f, 1.15f);
            }, 185f);
            Make(to, G, "silver", "Silver crown", "The brocade in moonlight: cool silver threads that hang to blue.", "#D5E2FF", "#6C86D8", "#EAF0FF", 8.6f, s =>
            {
                var b = Round(s, 0.95f, 1f, 0.8f); b.joints = 10; b.open = 1.1f; b.bright = 0.9f; const int n = 260; for (int i = 0; i < n; i++) b.stars.Add(new Star { way = s.Even(i, n) * 80f * s.size * s.Any(0.94f, 1.04f), drag = 1.55f, fall = 0.7f, life = s.Any(6f, 8.2f), size = 0.48f * s.size, tail = 1.8f, a = i % 4 == 0 ? s.C : s.A, b = s.B });
                s.Sound("rustle", s.rise + 0.9f, s.top - Vector3.up * 20, 0.5f, 1.2f);
            }, 205f);
            Make(to, G, "goldtips", "Gold with colored tips", "Golden branches, and at the end of each a bud that opens in color.", "#FFC870", "#FF5F9E", "#7FE0FF", 7.6f, s =>
            {
                var b = Round(s); b.joints = 9; const int n = 130; for (int i = 0; i < n; i++)
                {
                    var p = new Star { way = s.Even(i, n) * 78f * s.size * s.Any(0.95f, 1.04f), drag = 1.7f, fall = 0.5f, life = s.Any(4.6f, 5.6f), size = 0.55f * s.size, tail = 1.3f, a = s.A, b = Mix(s.A, new Color(0.6f, 0.15f, 0.03f), 0.6f) }; b.stars.Add(p); float t = 1.7f + s.Any(0f, 0.7f); var c = i % 2 == 0 ? s.B : s.C; var at = Fly(p, t); var on = (Fly(p, t + 0.05f) - at) / 0.05f;
                    for (int j = 0; j < 4; j++) b.stars.Add(new Star { from = at, way = on + s.Way() * 3.6f * s.size, drag = 1.7f, fall = 0.5f, delay = t, life = s.Any(3.8f, 5f), size = 0.95f * s.size, a = c, b = Mix(c, s.A, 0.3f) });
                }
                s.Sound("rustle", s.rise + 0.9f, s.top, 0.4f);
            }, 185f);
            Make(to, G, "embers", "Embers", "A deep red glow that opens slowly and goes out like a fire at night.", "#FF6A3A", "#8E1F14", "#FFB45A", 9f, s =>
            {
                var b = Round(s, 0.7f, 0.9f, 0.65f); b.open = 1.8f; b.keep = 0.35f; const int n = 420; for (int i = 0; i < n; i++) { bool core = i % 4 == 0; b.stars.Add(new Star { way = s.Even(i, n, 0.15f) * (core ? 26f : 58f) * s.size * s.Any(0.8f, 1.1f), drag = 1.4f, fall = 0.26f, life = s.Any(6f, 8.7f), size = s.Any(0.8f, 1.3f) * s.size, tail = 0.4f, a = core ? s.C : s.A, b = s.B }); }
            });
            Make(to, G, "goldbranches", "Golden oak", "Boughs of gold that fork, and fork again.", "#FFCE7A", "#B96A2A", "#FFEBC0", 8f, s =>
            {
                var b = Round(s, 0.95f, 1f, 0.82f); b.joints = 7;
                void Bough(Vector3 at, Vector3 way, float d, int deep) { var p = new Star { from = at, way = way * s.size, drag = 1.5f, fall = 0.22f, delay = d, life = 5.6f - deep * 0.5f + s.Any(0, 1f), size = (0.95f - deep * 0.18f) * s.size, tail = 1.7f - deep * 0.3f, a = deep == 2 ? s.C : s.A, b = s.B }; b.stars.Add(p); if (deep == 2) return; float t = 0.62f; var on = Fly(p, t); var v = way * Mathf.Exp(-1.5f * t); for (int j = 0; j < 3; j++) { var side = Vector3.Cross(way, s.Way()).normalized; Bough(on, v * 0.75f + side * way.magnitude * 0.30f, d + t, deep + 1); } }
                for (int i = 0; i < 44; i++) Bough(Vector3.zero, s.Even(i, 44, 0.1f) * 70f, 0, 0); s.Sound("rustle", s.rise + 1f, s.top, 0.45f, 0.9f);
            }, 195f);
        }

        // ------------------------------------------------------------------ what comes down slowly

        static void AddFalling(List<Kind> to)
        {
            const string G = "Rounds";
            Make(to, G, "leaves", "Falling leaves", "Leaves of red and amber light that rock from side to side all the way down.", "#FF7A3A", "#FFC04A", "#D8402F", 15f, s =>
            {
                var b = Round(s, 0.5f, 0.6f, 0.9f); b.sway = new Vector2(3.4f, 1.25f); b.keep = 0.65f; b.open = 1.2f; const int n = 150; for (int i = 0; i < n; i++) { var c = i % 3 == 0 ? s.A : i % 3 == 1 ? s.B : s.C; var way = s.Way() * s.Any(25f, 68f) * s.size; var along = s.Way() * 0.95f * s.size; float fall = s.Any(0.6f, 0.95f), life = s.Any(10.5f, 14.5f), z = s.Any(1f, 1.4f) * s.size; for (int j = -1; j <= 1; j++) b.stars.Add(new Star { from = along * j, way = way, drag = 1.7f, fall = fall, life = life, size = z * (j == 0 ? 1.35f : 0.8f), a = c, b = Mix(c, s.C, 0.4f) }); }
                s.Sound("rustle", s.rise + 1f, s.top - Vector3.up * 25, 0.35f, 0.8f);
            });
            Make(to, G, "petals", "Cherry blossom rain", "Pink petals by the hundred, carried off on a light wind.", "#FFB7D5", "#FF86B4", "#FFE4EF", 15f, s =>
            {
                var b = Round(s, 0.65f, 0.6f, 1.05f); b.sway = new Vector2(2.1f, 1.1f); b.keep = 0.6f; b.open = 1.2f; b.drift = Facing(s) * new Vector3(2.4f, 0, 0.6f); const int n = 620; for (int i = 0; i < n; i++) b.stars.Add(new Star { way = s.Even(i, n, 0.2f) * s.Any(28f, 88f) * s.size, drag = 1.9f, fall = s.Any(0.45f, 0.8f), life = s.Any(9f, 14.5f), size = s.Any(0.55f, 0.95f) * s.size, a = i % 3 == 0 ? s.C : s.A, b = s.B });
                s.Sound("chime", s.rise + 0.5f, s.top, 0.3f, 1.2f);
            });
            Make(to, G, "snow", "Snow", "Soft flakes over a wide piece of sky, coming down without a sound.", "#D9E8FF", "#8FB2F0", "#F2F6FF", 17f, s =>
            {
                var b = s.Add(s.top, s.rise); s.Climb(s.top); b.light = 0.45f; b.glow = Soft(s.A); b.sway = new Vector2(1.9f, 0.8f); b.keep = 0.6f; b.open = 1.6f; b.bright = 0.9f; b.drawn = 0.25f; const int n = 640; for (int i = 0; i < n; i++) { var w = Round(s.Any(0, Tau), Mathf.Sqrt(s.Any(0, 1)) * 58f); w.y = s.Any(-6f, 16f); b.stars.Add(new Star { from = w * 0.35f * s.size, way = w * 1.6f * s.size, drag = 1.6f, fall = s.Any(0.35f, 0.6f), delay = s.Any(0f, 3.2f), life = s.Any(10f, 13.6f), size = s.Any(0.5f, 1.05f) * s.size, a = i % 2 == 0 ? s.A : s.C, b = s.B }); }
                s.Sound("open", s.rise, s.top, 0.4f, 1.2f);
            });
        }
    }
}
