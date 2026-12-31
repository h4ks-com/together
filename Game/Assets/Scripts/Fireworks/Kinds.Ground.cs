using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Fireworks
{
    // What stands on the ground at its box: comets, mines, fountains, wheels, a waterfall, a tree, lanterns, northern lights; and what plays on the water before it.
    public static partial class Kinds
    {
        static Kind Stand(List<Kind> to, string group, string id, string name, string about, string a, string b, string c, float lasts, Action<Shot> make) { var k = Make(to, group, id, name, about, a, b, c, lasts, make, 0f, 0f); k.ground = true; return k; }

        /// <summary>Which way it points: up, leaning over as the item says; "more" degrees farther over to its right.</summary>
        static Vector3 Points(Shot s, float more = 0f) => Quaternion.Euler(0, s.yaw + s.item.way, 0) * Quaternion.Euler(Mathf.Clamp(s.item.lean, 0f, 60f), 0, 0) * Quaternion.Euler(0, 0, -more) * Vector3.up;
        /// <summary>A sound that goes on: takes of it laid over one another for so long.</summary>
        static void Lasting(Shot s, string what, float from, float lasts, Vector3 at, float loud, float pitch = 1f) { for (float t = from; t < from + Mathf.Max(1f, lasts - 5f); t += 5.5f) s.Sound(what, t, at, loud, pitch * s.Any(0.96f, 1.04f)); }

        /// <summary>Sparks thrown from one place for as long as it burns.</summary>
        static void Jet(Shot s, Burst b, Vector3 from, Vector3 way, float speed, float spread, float t0, float t1, float each, Color a, Color to, float size, float life, float fall = 1f, float drag = 0.45f, float tail = 0.28f)
        {
            b.open = Burst.Softest; int n = Mathf.RoundToInt((t1 - t0) * each); way = way.normalized; for (int i = 0; i < n; i++) { float d = t0 + (i + s.Any(0.3f, 0.7f)) / each, up = Mathf.Min(1f, 0.55f + (d - t0) * 0.35f); var w = (way + s.Way() * spread * Mathf.Sqrt(s.Any(0, 1))).normalized; b.stars.Add(new Star { from = from, way = w * speed * up * s.Any(0.82f, 1.06f), drag = drag, fall = fall, delay = d, life = life * s.Any(0.8f, 1.15f), size = size * s.Any(0.8f, 1.2f), tail = tail, a = a, b = to }); }
        }
        /// <summary>The steady glow at the foot of a jet, where its sparks are still coming up to their light.</summary>
        static void Foot(Shot s, Burst b, Vector3 from, Vector3 way, float high, float t0, float t1, Color c, float size) { int n = 9; way = way.normalized; for (int i = 0; i < n; i++) { float f = (i + 0.5f) / n; b.stars.Add(new Star { from = from + way * high * f, delay = t0 + f * 0.4f, life = t1 - t0 + 0.8f, size = size * (0.7f + 1.1f * f), a = c * (0.5f * (1 - 0.75f * f)), b = c * (0.4f * (1 - 0.75f * f)) }); } }
        static Burst Glow(Shot s, Vector3 at, float after) { var b = s.Add(at, after); b.light = 0; b.keep = 0.88f; b.open = 1f; return b; }

        static void Comet(Shot s, Burst b, Vector3 from, Vector3 way, float speed, float d, Color a, Color to, float size, float life = 3.8f)
        {
            b.drawn = 0.16f; var p = new Star { from = from, way = way * speed, drag = 0.75f, fall = 0.8f, delay = d, life = life, size = 1.7f * size, tail = 1.25f, a = a, b = to }; b.stars.Add(p); p.size = 0.9f * size; p.tail = 1.9f; p.a = to; b.stars.Add(p);
            for (int i = 0; i < 16; i++) { float t = 0.15f + 1.9f * i / 16f; b.stars.Add(new Star { from = Fly(p, t), way = way * speed * Mathf.Exp(-0.75f * t) * 0.15f + s.Way() * 1.8f, drag = 1.2f, fall = 0.3f, delay = d + t, life = s.Any(1.4f, 2.4f), size = 0.38f * size, a = Mix(a, to, 0.5f) * 0.8f, b = to * 0.5f }); }
        }

        static void AddGround(List<Kind> to)
        {
            const string G = "From the ground";
            Stand(to, G, "comet", "Comet", "One great ball of gold that climbs with a long tail and burns out at the top.", "#FFD98A", "#E0782E", "#FFF2D0", 6f, s =>
            {
                var b = s.Add(s.box, 0); b.joints = 14; b.light = 0.35f; var w = Points(s); foreach (var (v, z, l) in new[] { (118f, 2.6f, 5.2f), (115f, 1.7f, 4.9f), (111f, 1.2f, 4.6f) }) b.stars.Add(new Star { way = w * v * Mathf.Sqrt(s.size), drag = 0.62f, fall = 0.75f, life = l, size = z * s.size, tail = 1.9f, a = z > 2 ? s.C : s.A, b = s.B });
                var p = b.stars[0]; for (int i = 0; i < 170; i++) { float t = 0.05f + 3.2f * i / 170f; b.stars.Add(new Star { from = Fly(p, t), way = s.Way() * 2.6f + w * 5f, drag = 1.1f, fall = 0.35f, delay = t, life = s.Any(1.5f, 2.6f), size = 0.42f * s.size, a = s.A, b = s.B * 0.6f }); } s.Sound("lift", 0, s.box, 0.8f, 0.9f); s.Sound("climb", 0.1f, s.box + w * 50, 0.4f, 0.8f);
            });
            Stand(to, G, "thunder", "Thunder", "The deepest boom there is, over a wide low dome of gold: light it a moment early, for sound takes its time.", "#FFC870", "#FF8A4A", "#FFF2D0", 5.8f, s =>
            {
                var at = s.box + Vector3.up * 34f * Mathf.Sqrt(s.size); var b = s.Add(at, 0); b.open = 0.85f; b.joints = 7; b.light = 0.75f; b.drawn = 0.1f; float v = 62f * s.size; const int n = 190;
                for (int i = 0; i < n; i++) { var w = s.Even(i, n); w.y = Mathf.Abs(w.y) * 0.95f - 0.05f; b.stars.Add(new Star { way = w * v * s.Any(0.92f, 1.06f), drag = 1.7f, fall = 0.5f, life = s.Any(3.8f, 5.6f), size = 0.7f * s.size, tail = 1f, a = i % 5 == 0 ? s.C : s.A, b = s.B }); }
                s.Sound("boom", 0f, at, 1f, Mathf.Clamp(1.1f - 0.1f * s.size, 0.85f, 1.05f));
            });
            Stand(to, G, "drum", "Drum", "A boom with hardly anything to see, only a breath of sparks: for a count.", "#FFD98A", "#E08A3E", "#FFF2D0", 2.6f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0f; b.open = 0.9f; b.bright = 0.7f; for (int i = 0; i < 26; i++) b.stars.Add(new Star { way = (Vector3.up * 1.6f + s.Way()).normalized * s.Any(8f, 22f), drag = 1.4f, fall = 0.4f, life = s.Any(1.6f, 2.5f), size = 0.45f, a = s.A, b = s.B });
                s.Sound("open", 0f, s.box + Vector3.up * 20f, 0.45f + 0.55f * Mathf.Clamp01(s.size), 0.85f);
            });
            Stand(to, G, "mine", "Mine", "A whole bouquet thrown straight up off the ground.", "#7FE0FF", "#FF8AC0", "#FFE09A", 5.2f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0.7f; b.joints = 6; b.drawn = 0.18f; b.bright = 0.9f; var w = Points(s); for (int i = 0; i < 210; i++) { var d = (w + s.Way() * 0.3f * Mathf.Sqrt(s.Any(0, 1))).normalized; bool c = i % 5 == 0; b.stars.Add(new Star { way = d * s.Any(38f, 74f) * Mathf.Sqrt(s.size) * (c ? 1.12f : 1f), drag = 0.95f, fall = 0.85f, delay = s.Any(0, 0.25f), life = s.Any(3.2f, 4.7f), size = (c ? 1.1f : 0.75f) * s.size, tail = c ? 0.9f : 0.3f, a = c ? s.C : s.A, b = c ? s.C : s.B }); } s.Sound("lift", 0, s.box, 1f, 0.75f);
            });
            Stand(to, G, "candle", "Roman candle", "Ten colored balls, one after another, and each opens into a small flower.", "#FF7A6B", "#6FC8FF", "#FFE08A", 17f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0.35f; b.joints = 8; b.glow = new Color(1f, 0.85f, 0.7f); var foot = Glow(s, s.box, 0); Foot(s, foot, Vector3.zero, Vector3.up, 2.2f, 0, 12.5f, s.C, 0.7f);
                for (int i = 0; i < 10; i++) { float d = 0.3f + i * 1.2f; var c = i % 3 == 0 ? s.A : i % 3 == 1 ? s.B : s.C; var w = (Points(s, (i % 2 == 0 ? 1 : -1) * s.Any(1f, 6f)) + s.Way() * 0.03f).normalized; var p = new Star { way = w * 64f * Mathf.Sqrt(s.size), drag = 0.8f, fall = 0.8f, delay = d, life = 3.1f, size = 1.9f * s.size, tail = 0.9f, a = c, b = Mix(c, s.C, 0.4f) }; b.stars.Add(p); var at = Fly(p, 1.75f); for (int j = 0; j < 26; j++) b.stars.Add(new Star { from = at, way = s.Even(j, 26) * 13f * s.size + Vector3.up * 2, drag = 1.8f, fall = 0.35f, delay = d + 1.75f, life = s.Any(2.3f, 3.1f), size = 0.62f * s.size, a = c, b = Mix(c, s.C, 0.5f) }); s.Sound("lift", d, s.box, 0.42f, 1.5f + 0.05f * (i % 4)); }
            });
            Stand(to, G, "fountain", "Golden fountain", "A tall, steady plume of golden sparks.", "#FFD37A", "#E07B2E", "#FFF0C4", 17f, s =>
            {
                float h = Mathf.Sqrt(s.size); var b = s.Add(s.box, 0); b.light = 0.45f; b.drawn = 0.1f; var w = Points(s); Jet(s, b, Vector3.zero, w, 27f * h, 0.13f, 0, 13f, 84f, s.A * 0.78f, s.B * 0.8f, 0.36f * h, 3f); Jet(s, b, Vector3.zero, w, 21f * h, 0.24f, 0.3f, 12.6f, 24f, s.C, s.A, 0.3f * h, 2.6f); Foot(s, Glow(s, s.box, 0), Vector3.zero, w, 9f * h, 0, 13.6f, s.A, 1.1f * h); Lasting(s, "fountain", 0, 14f, s.box, 0.5f);
            });
            Stand(to, G, "volcano", "Volcano", "A wide, heavy fountain that changes color twice and throws the highest at the end.", "#FF9A4A", "#FF5F8F", "#9A8CFF", 20f, s =>
            {
                float h = Mathf.Sqrt(s.size); var b = s.Add(s.box, 0); b.light = 0.6f; b.drawn = 0.2f; var w = Points(s); var foot = Glow(s, s.box, 0); int k = 0; foreach (var (c, v, sp) in new[] { (s.A, 27f, 0.36f), (s.B, 32f, 0.32f), (s.C, 38f, 0.28f) }) { float t = k * 5f; Jet(s, b, Vector3.zero, w, v * h, sp, t, t + 5.6f, 150f, c * 0.64f, Mix(c, s.A, 0.5f) * 0.7f, 0.45f * h, 3.6f, 1f, 0.42f, 0.3f); Foot(s, foot, Vector3.zero, w, 8f * h, t, t + 5.6f, c, 1.5f * h); k++; } Lasting(s, "fountain", 0, 16f, s.box, 0.6f, 0.8f);
            });
            Stand(to, G, "peacock", "Peacock", "Nine fountains spread in a fan, blue and green with golden tips.", "#5FE0C0", "#5C8CFF", "#FFD98A", 17f, s =>
            {
                float h = Mathf.Sqrt(s.size); var b = s.Add(s.box, 0); b.light = 0.55f; b.drawn = 0.2f; var foot = Glow(s, s.box, 0); for (int i = 0; i < 9; i++) { float f = i - 4; var w = Points(s, f * 15.5f); var c = i % 2 == 0 ? s.A : s.B; float t = Mathf.Abs(f) * 0.35f; Jet(s, b, Vector3.zero, w, (33f - Mathf.Abs(f) * 0.9f) * h, 0.045f, t, 12.6f, 30f, c * 0.62f, s.C * 0.7f, 0.5f * h, 3.3f, 0.75f, 0.6f, 0.5f); Foot(s, foot, w * 1.5f, w, 8f * h, t, 13.2f, c, 0.7f * h); } Lasting(s, "fountain", 0, 14f, s.box, 0.5f, 1.1f);
            });
            Stand(to, G, "fountainrow", "Row of fountains", "Seven fountains side by side: the middle one starts, then the others outward.", "#FFE09A", "#FF9FC0", "#9FD0FF", 18f, s =>
            {
                float h = Mathf.Sqrt(s.size); var b = s.Add(s.box, 0); b.light = 0.55f; b.drawn = 0.23f; var foot = Glow(s, s.box, 0); var right = Facing(s) * Vector3.right; for (int i = 0; i < 7; i++) { int f = i - 3; var at = right * f * 11f * h; var c = f == 0 ? s.A : Mathf.Abs(f) % 2 == 1 ? s.B : s.C; float t = Mathf.Abs(f) * 0.8f; Jet(s, b, at, Vector3.up, (28f - Mathf.Abs(f) * 2.4f) * h, 0.12f, t, 14f - t * 0.4f, 36f, c * 0.68f, s.A * 0.7f, 0.45f * h, 2.8f); Foot(s, foot, at, Vector3.up, 6f * h, t, 14.4f - t * 0.4f, c, 0.9f * h); } Lasting(s, "fountain", 0, 15f, s.box, 0.55f);
            });
            Stand(to, G, "fan", "Fan of comets", "Comets that open like a hand fan from left to right, and close again.", "#FFD98A", "#FF8A5C", "#FFB3DA", 9.5f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0.6f; b.joints = 9; for (int i = 0; i < 22; i++) { int j = i < 11 ? i : 21 - i; float f = (j - 5) / 5f, d = i * 0.23f; Comet(s, b, Vector3.zero, Points(s, f * 52f), (i < 11 ? 66f : 82f) * Mathf.Sqrt(s.size), d, i < 11 ? s.A : s.C, s.B, s.size * 0.9f); if (i % 2 == 0) s.Sound("lift", d, s.box, 0.36f, 1.25f + 0.02f * j); }
            });
            Stand(to, G, "crossing", "Crossing comets", "Comets from two sides that lean across each other, pair by pair.", "#8AE0FF", "#7A7CFF", "#FFD28A", 12.5f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0.5f; b.joints = 9; var right = Facing(s) * Vector3.right; for (int i = 0; i < 7; i++) foreach (int m in new[] { -1, 1 }) { float d = i * 1f + (m > 0 ? 0.35f : 0); Comet(s, b, right * m * 24f * s.size, Points(s, -m * (12f + (i % 4) * 7f)), 78f * Mathf.Sqrt(s.size), d, i % 2 == 0 ? s.A : s.C, s.B, s.size); if (m > 0) s.Sound("lift", d, s.box, 0.42f, 1.15f); }
            });
            Stand(to, G, "wheel", "Slow wheel", "A wheel on a tall post that turns without hurry in a ring of its own sparks.", "#FFD070", "#FF7FA8", "#8FD8FF", 19f, s =>
            {
                float h = Mathf.Sqrt(s.size), R = 6.5f * h; const float w = 1.25f, burns = 15f; const int jets = 5; var hub = s.box + Vector3.up * 19f * h; var b = s.Add(hub, 0); b.turn = Facing(s); b.light = 0.5f; b.joints = 5; b.drawn = 0.06f;
                int n = (int)(burns * jets * 25); for (int i = 0; i < n; i++) { float d = burns * (i + s.Any(0, 1)) / n; int j = i % jets; float a = w * d + j * Tau / jets; var o = V(Mathf.Cos(a), Mathf.Sin(a)); var along = V(-Mathf.Sin(a), Mathf.Cos(a)); b.stars.Add(new Star { from = o * R, way = (along * -s.Any(10f, 16f) + o * s.Any(3f, 8f) + s.Way() * 1.2f) * h, drag = 0.9f, fall = 0.32f, delay = d, life = s.Any(1.7f, 2.6f), size = 0.36f * h, tail = 0.42f, a = j % 2 == 0 ? s.A : Mix(s.A, s.C, 0.6f), b = s.B }); }
                var f = Glow(s, hub, 0); f.turn = b.turn; f.spin = new Vector3(0, 0, w); f.joints = 12; for (int j = 0; j < jets; j++) { float a = j * Tau / jets; var o = V(Mathf.Cos(a), Mathf.Sin(a)); f.stars.Add(new Star { from = o * R, life = burns + 1.6f, size = 1.3f * h, tail = 1.5f, a = s.A, b = s.A }); for (int m = 1; m < 7; m++) f.stars.Add(new Star { from = o * R * m / 7f, life = burns + 1.6f, size = 0.45f * h, a = s.C * 0.8f, b = s.C * 0.8f }); } f.stars.Add(new Star { life = burns + 1.6f, size = 1.5f * h, a = s.C, b = s.C });
                var post = Glow(s, s.box, 0); for (int i = 0; i < 16; i++) post.stars.Add(new Star { from = Vector3.up * 19f * h * i / 16f, life = burns + 1.6f, size = 0.4f, a = s.B * 0.35f, b = s.B * 0.35f }); Lasting(s, "wheel", 0, burns, hub, 0.5f);
            });
            Stand(to, G, "waterfall", "Waterfall", "A line high in the air from which light pours down like water.", "#FFE2B0", "#9FC4FF", "#FFF6E0", 22f, s =>
            {
                float h = Mathf.Sqrt(s.size), wide = 56f * s.size, high = 44f * h; const float burns = 16f; var b = s.Add(s.box + Vector3.up * high, 0); b.turn = Facing(s); b.light = 0.7f; b.joints = 6; b.drawn = 0.26f; b.bright = 0.78f; int n = 2500; for (int i = 0; i < n; i++) { float x = s.Any(-1, 1), d = Mathf.Abs(x) * 2.2f + s.Any(0, 1) * (burns - Mathf.Abs(x) * 2.2f); b.stars.Add(new Star { from = V(x * wide, -3f * x * x), way = new Vector3(s.Any(-0.7f, 0.7f), s.Any(-1f, 0.6f), s.Any(-1.6f, 1.6f)), drag = 0.75f, fall = 0.85f, delay = d, life = s.Any(3.4f, 4.9f) * Mathf.Min(1.15f, h), size = s.Any(0.38f, 0.62f) * h, tail = 0.8f, a = i % 4 == 0 ? s.C : s.A, b = s.B }); }
                var line = Glow(s, b.at, 0); line.turn = b.turn; for (int i = 0; i <= 72; i++) { float x = i / 36f - 1; line.stars.Add(new Star { from = V(x * wide, -3f * x * x), delay = Mathf.Abs(x) * 2.2f, life = burns + 1 - Mathf.Abs(x) * 1.4f, size = 1.1f * h, a = s.A * 0.45f, b = s.A * 0.4f }); } Lasting(s, "fountain", 0, 17f, s.box + Vector3.up * 20, 0.55f, 1.15f);
            });
            Stand(to, G, "tree", "Tree of light", "It grows out of the ground, branches, blossoms, and lets its petals go.", "#C98A4A", "#FFA6CE", "#FFE3F0", 28f, s =>
            {
                const float ends = 24f; float h = s.size; var b = Glow(s, s.box, 0); b.light = 0.6f; b.glow = Soft(s.B); b.keep = 0.82f; b.open = 1.1f; var fall = s.Add(s.box, 9f); fall.light = 0.2f; fall.glow = Soft(s.B); fall.sway = new Vector2(1.7f, 1.2f); fall.open = 1.2f; fall.drift = Facing(s) * new Vector3(0.9f, 0, 0.2f); fall.keep = 0.6f;
                void Bough(Vector3 at, Vector3 way, float len, float t, int deep)
                {
                    const float pace = 8.5f; float gap = 0.85f; int thick = Mathf.Max(1, 7 - deep * 2); var one = Vector3.Cross(way, new Vector3(0.3f, 0.2f, 1f)).normalized; var two = Vector3.Cross(way, one); var bend = (s.Way() * 0.18f + Vector3.up * 0.1f) * len; int n = Mathf.CeilToInt(len / gap); Vector3 On(float f) => at + way * len * f + bend * f * f;
                    for (int i = 0; i < n; i++) for (int j = 0; j < thick; j++) { float f = (i + j / (float)thick) / n, r = thick == 1 ? 0 : 1.75f * (1 - 0.2f * deep) * (1 - 0.35f * f) * (deep == 0 ? 1f + 0.9f * Mathf.Exp(-f * 6) : 0.55f), a = j * Tau / thick + i * 0.6f; float d = t + len * f / pace; b.stars.Add(new Star { from = (On(f) + (one * Mathf.Cos(a) + two * Mathf.Sin(a)) * r) * h, delay = d, life = ends - d + s.Any(0, 2f), size = (0.75f - 0.1f * deep) * h, a = s.A * 0.75f, b = Mix(s.A, s.B, 0.3f) * 0.65f }); }
                    var end = On(1); float u = t + len / pace; if (deep >= 2) { int m = deep == 4 ? 7 : 3; for (int i = 0; i < m; i++) { var c = i % 3 == 0 ? s.C : s.B; float d = 7.2f + s.Any(0, 2.2f) + (end.y / 60f); var at2 = (end + s.Way() * 2.5f * Mathf.Pow(s.Any(0, 1), 0.4f)) * h; b.stars.Add(new Star { from = at2 - (at2 - end * h) * 0.6f, way = (at2 - end * h) * 0.6f, drag = 1f, delay = d, life = ends - d + s.Any(0, 2.4f), size = s.Any(0.75f, 1.15f) * h, a = c * 0.5f, b = Mix(c, s.B, 0.5f) * 0.5f }); if (i == 0) fall.stars.Add(new Star { from = at2, way = s.Way() * 0.6f, drag = 1.6f, fall = 0.28f, delay = s.Any(1.5f, 10f), life = s.Any(6f, 8.5f), size = 0.7f * h, a = c, b = s.B }); } }
                    if (deep == 4) return; int kids = deep == 0 ? 4 : deep == 3 ? 2 : 3; float turn = s.Any(0, Tau); for (int i = 0; i < kids; i++) { float a = turn + i * Tau / kids; var side = one * Mathf.Cos(a) + two * Mathf.Sin(a); var w = (way + side * (deep == 0 ? 0.85f : 0.8f) * s.Any(0.8f, 1.15f) + Vector3.up * 0.12f).normalized; Bough(end, w, len * s.Any(0.62f, 0.8f), u, deep + 1); }
                }
                Bough(Vector3.zero, Vector3.up, 14f, 0, 0); s.Sound("grow", 0.3f, s.box + Vector3.up * 12, 0.5f, 0.8f); s.Sound("grow", 4.2f, s.box + Vector3.up * 25, 0.45f); s.Sound("chime", 8.2f, s.box + Vector3.up * 30, 0.45f, 0.9f);
            });
            Stand(to, G, "lanterns", "Sky lanterns", "Paper lanterns that let go of the ground one by one and drift away over the land.", "#FFB65C", "#FF8440", "#FFE0A4", 52f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0.35f; b.open = 2f; b.keep = 0.75f; b.sway = new Vector2(1.6f, 0.45f); b.drift = Facing(s) * new Vector3(0.9f, 0, 1.1f); for (int i = 0; i < 44; i++)
                {
                    float d = i * 0.36f + s.Any(0, 0.8f), life = s.Any(26f, 34f), z = s.Any(0.85f, 1.25f) * s.size; var at = Round(s.Any(0, Tau), 3f + 20f * Mathf.Sqrt(s.Any(0, 1))); var way = Vector3.up * s.Any(2.3f, 3.6f); void Dot(float x, float y, float zz, float size, Color c) => b.stars.Add(new Star { from = at + new Vector3(x, y, zz) * z, way = way, drag = 0.012f, delay = d, life = life, size = size * z, a = c, b = c * 0.85f });
                    Dot(0, 0.75f, 0, 1.5f, s.C * 0.9f); Dot(0, 1.7f, 0, 1.6f, s.A * 0.8f); Dot(0, 2.6f, 0, 1.4f, s.B * 0.7f); for (int j = 0; j < 6; j++) { float a = j * Tau / 6; Dot(Mathf.Cos(a) * 0.95f, 0.1f, Mathf.Sin(a) * 0.95f, 0.38f, s.A); Dot(Mathf.Cos(a) * 1.2f, 2.9f, Mathf.Sin(a) * 1.2f, 0.36f, s.B); Dot(Mathf.Cos(a) * 1.15f, 1.6f, Mathf.Sin(a) * 1.15f, 0.36f, s.A * 0.8f); }
                } s.Sound("wind", 1f, s.box + Vector3.up * 10, 0.25f, 0.8f); s.Sound("chime", 2f, s.box + Vector3.up * 8, 0.25f, 0.7f);
            });
            Stand(to, G, "northernlights", "Northern lights", "Tall green and violet curtains that wave across the whole sky.", "#5CF0A0", "#8A6CFF", "#5CC8FF", 30f, s =>
            {
                var b = s.Add(s.box + Vector3.up * 150f + Facing(s) * Vector3.forward * 70f, 0); b.turn = Facing(s); b.light = 0.55f; b.glow = new Color(0.5f, 1f, 0.75f); b.open = 3.5f; b.keep = 0.6f; b.bright = 0.55f; b.sway = new Vector2(7f, 0.33f); for (int k = 0; k < 3; k++) for (int i = 0; i < 66; i++) { float f = (i + s.Any(-0.35f, 0.35f)) / 65f, x = (f * 2 - 1) * 165f * s.size, z = Mathf.Sin(f * 5.5f + k * 1.9f) * 26f + k * 26f - 20f, y = k * 14f + 10f * Mathf.Sin(f * 4f + k) - 12f; for (int j = 0; j < 7; j++) { float up = j / 6f; var c = up < 0.45f ? Mix(s.A, s.C, up / 0.45f * 0.6f) : Mix(Mix(s.A, s.C, 0.6f), s.B, (up - 0.45f) / 0.55f); float dim = (0.42f * (1 - 0.72f * up)) * Mathf.Sin(Mathf.PI * Mathf.Clamp(f, 0.04f, 0.96f)) * (0.65f + 0.35f * Mathf.Sin(i * 0.37f + k * 2)); b.stars.Add(new Star { from = new Vector3(x, y + j * 8.5f + s.Any(-3f, 3f), z), way = Vector3.up * 0.4f, drag = 0.05f, delay = Mathf.Max(0, f) * 5f + k * 1.4f + up, life = s.Any(19f, 21f), size = s.Any(9f, 12f), a = c * dim, b = Mix(c, s.B, 0.35f) * dim }); } } s.Sound("wind", 0.5f, b.at, 0.35f, 0.6f); s.Sound("wind", 7f, b.at, 0.35f, 0.7f); s.Sound("wind", 14f, b.at, 0.35f, 0.62f);
            });
            Stand(to, G, "bonfire", "Bonfire", "Tall flames of light, with sparks that rise out of them into the dark.", "#FFB347", "#D9421E", "#FFE69A", 20f, s =>
            {
                float h = Mathf.Sqrt(s.size); var b = s.Add(s.box, 0); b.light = 0.5f; b.sway = new Vector2(0.9f, 1.7f); b.drawn = 0.22f; const float burns = 16f; for (int i = 0; i < 620; i++) { float r = Mathf.Sqrt(s.Any(0, 1)), d = burns * i / 620f; var o = Round(s.Any(0, Tau), 3.6f * r * h); b.stars.Add(new Star { from = o, way = new Vector3(-o.x * 0.28f, s.Any(5f, 9.5f) * (1.25f - 0.6f * r) * h, -o.z * 0.28f), drag = 0.25f, delay = d, life = s.Any(1.7f, 2.9f), size = s.Any(1.3f, 2.3f) * h, a = (r < 0.45f ? s.C : s.A) * 0.4f, b = s.B * 0.35f }); }
                for (int i = 0; i < 150; i++) b.stars.Add(new Star { from = Round(s.Any(0, Tau), 2f) + Vector3.up * 8f * h, way = new Vector3(s.Any(-2, 2), s.Any(5, 11), s.Any(-2, 2)) * h, drag = 0.2f, delay = s.Any(0.8f, burns - 1), life = s.Any(2.8f, 4f), size = 0.4f, a = s.A, b = s.B }); Lasting(s, "fire", 0, burns + 1, s.box, 0.5f);
            });
            Stand(to, G, "fireflies", "Fireflies", "Small green-gold lights that wander about just above the grass.", "#D8F07A", "#8FCF5A", "#FFE9A0", 24f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0.2f; b.open = 2.2f; b.keep = 0.6f; b.sway = new Vector2(3.4f, 0.55f); for (int i = 0; i < 170; i++) { var o = Round(s.Any(0, Tau), 34f * Mathf.Sqrt(s.Any(0, 1)) * s.size) + Vector3.up * s.Any(0.6f, 8f); b.stars.Add(new Star { from = o, way = new Vector3(s.Any(-1, 1), s.Any(-0.1f, 0.5f), s.Any(-1, 1)), drag = 0.1f, delay = s.Any(0, 9f), life = s.Any(9f, 14f), size = s.Any(0.45f, 0.8f), a = i % 3 == 0 ? s.C : s.A, b = s.B }); } s.Sound("wind", 0.5f, s.box, 0.15f, 1.2f);
            });
            Stand(to, G, "whirl", "Whirlwind", "Threads of light that climb in a wide, slow spiral and open at the top.", "#9FC8FF", "#D79CFF", "#FFE2A8", 19f, s =>
            {
                var b = s.Add(s.box, 0); b.light = 0.5f; b.spin = new Vector3(0, 0.6f, 0); b.joints = 8; b.drawn = 0.3f; for (int i = 0; i < 640; i++) { int arm = i % 4; float d = 13f * i / 640f, a = arm * Tau / 4 - d * 1.05f + s.Any(-0.1f, 0.1f); var o = Round(a, 2.4f); var c = arm == 0 ? s.A : arm == 1 ? s.B : arm == 2 ? s.C : Mix(s.A, s.B, 0.5f); b.stars.Add(new Star { from = o * s.size, way = (Round(a, s.Any(2.6f, 3.4f)) + Vector3.up * s.Any(11f, 13f)) * s.size, drag = 0.12f, delay = d, life = s.Any(4.2f, 5.6f), size = 0.62f * s.size, tail = 0.8f, a = c, b = Mix(c, s.C, 0.5f) }); } Lasting(s, "wind", 0, 15f, s.box + Vector3.up * 20, 0.45f, 1.1f);
            });
        }

        // ------------------------------------------------------------------ on the water in front of the box (the item's height: how far out)

        static Vector3 Out(Shot s, float far) => s.box + Facing(s) * Vector3.forward * far * Mathf.Clamp(s.item.height, 0.2f, 3f);

        static void AddWater(List<Kind> to)
        {
            const string G = "Water";
            Stand(to, G, "halfdomes", "Half rounds on the water", "Five great half circles that open on the water, one beside the other.", "#FF8AB4", "#7FB4FF", "#FFE08A", 11f, s =>
            {
                var right = Facing(s) * Vector3.right; int k = 0; foreach (int f in new[] { 0, -1, 1, -2, 2 }) { float d = k * 0.95f; var b = s.Add(Out(s, 62f) + right * f * 42f * s.size, 0.4f + d); b.light = 0.32f; var c = k % 3 == 0 ? s.A : k % 3 == 1 ? s.B : s.C; var e = k % 3 == 0 ? s.C : k % 3 == 1 ? s.A : s.B; b.glow = Soft(c); b.joints = 6; b.drawn = 0.24f; b.bright = 0.8f; for (int i = 0; i < 300; i++) { var w = s.Even(i, 300); if (w.y < 0.02f) continue; b.stars.Add(new Star { way = w * (i % 4 == 0 ? 34f : 66f) * s.size, drag = 1.8f, fall = 0.18f, life = s.Any(4.2f, 5.6f), size = 0.7f * s.size, tail = 0.45f, a = i % 4 == 0 ? e : c, b = Mix(c, e, 0.6f) }); } s.Sound("open", 0.4f + d, b.at, 0.6f, 0.85f + 0.05f * k); s.Sound("water", 0.5f + d, b.at, 0.4f); k++; }
            });
            Stand(to, G, "fish", "Swimming stars", "A shoal of little lights that swim off over the water, each its own way.", "#FFC46B", "#FF7F6B", "#9FE8FF", 14f, s =>
            {
                var b = s.Add(Out(s, 45f) + Vector3.up * 0.5f, 0.3f); b.light = 0.35f; b.sway = new Vector2(2.2f, 2.1f); b.joints = 10; b.drawn = 0.2f; b.keep = 0.6f; for (int i = 0; i < 90; i++) { var w = Round(i * 2.39996f + s.Any(-0.3f, 0.3f), s.Any(4f, 10f) * s.size) + Vector3.up * s.Any(0f, 0.1f); var c = i % 3 == 0 ? s.A : i % 3 == 1 ? s.B : s.C; float d = s.Any(0, 3.2f), l = s.Any(7.5f, 10.4f); b.stars.Add(new Star { way = w, drag = 0.14f, delay = d, life = l, size = 1.05f * s.size, tail = 1.1f, a = c, b = Mix(c, s.C, 0.4f) }); } s.Sound("water", 0.2f, b.at, 0.5f); s.Sound("water", 5f, b.at, 0.35f, 1.2f);
            });
            Stand(to, G, "dancingwater", "Dancing water", "A ring of jets that rise and sink together, and a tall one in the middle.", "#7FD8FF", "#B09CFF", "#FFB3D9", 24f, s =>
            {
                float h = Mathf.Sqrt(s.size); var b = s.Add(Out(s, 50f) + Vector3.up * 0.3f, 0); b.light = 0.55f; b.joints = 4; b.drawn = 0.26f; const float plays = 19f; const int jets = 14, n = 2300; for (int i = 0; i < n; i++) { float d = plays * (i + s.Any(0, 1)) / n; int j = i % (jets + 2); bool mid = j >= jets; float a = j * Tau / jets, beat = 0.5f - 0.5f * Mathf.Cos(d * 0.9f + (mid ? Mathf.PI : 0) + (d > 9 ? a * 2 : 0)), soft = Mathf.SmoothStep(0, 1, d / 2f) * Mathf.SmoothStep(0, 1, (plays - d) / 2.5f + 0.3f), v = (mid ? 22f + 12f * beat : 12f + 11f * beat) * soft * h; var from = mid ? Vector3.zero : Round(a, 13f * h); var way = mid ? Vector3.up * v : (Vector3.up * v - Round(a, v * 0.3f * Mathf.Sin(d * 0.45f))); var c = Mix(Mix(s.A, s.B, 0.5f + 0.5f * Mathf.Sin(d * 0.5f)), s.C, mid ? 0.55f : 0.12f); b.stars.Add(new Star { from = from, way = way + s.Way() * 0.7f, drag = 0.12f, fall = 1f, delay = d, life = Mathf.Clamp(v * 0.21f, 1.5f, 4.3f), size = (mid ? 0.6f : 0.46f) * h, tail = 0.22f, a = c, b = Mix(c, s.A, 0.5f) }); }
                var foot = Glow(s, b.at, 0); for (int j = 0; j < jets; j++) Foot(s, foot, Round(j * Tau / jets, 13f * h), Vector3.up, 4f * h, 0.2f, plays, s.A, 0.55f * h); Foot(s, foot, Vector3.zero, Vector3.up, 8f * h, 0.2f, plays, s.C, 0.9f * h); Lasting(s, "water", 0, plays, b.at, 0.6f);
            });
            Stand(to, G, "lilies", "Water lilies", "Flowers that open on the water one after another and lie there glowing.", "#FFB0D0", "#FF7FB0", "#FFE08A", 24f, s =>
            {
                var b = s.Add(Out(s, 48f) + Vector3.up * 0.3f, 0.2f); b.light = 0.4f; b.open = 1.4f; b.keep = 0.72f; for (int i = 0; i < 17; i++) { var at = Round(i * 2.39996f, 7.6f * Mathf.Sqrt(i) * s.size); float d = i * 0.5f, z = s.Any(2.4f, 3.7f) * s.size, turn = s.Any(0, Tau), life = 13.5f; for (int ring = 0; ring < 3; ring++) { int petals = 8 - ring * 2; float up = 0.12f + ring * 0.42f, r = 1f - ring * 0.27f; for (int j = 0; j < petals; j++) { float a = turn + (j + ring * 0.5f) * Tau / petals; for (int m = 0; m < 5; m++) { float f = (m + 1) / 5f, w = m == 1 || m == 2 ? 0.16f : 0; for (int e = w > 0 ? -1 : 0; e <= 1; e += 2) { var p = Round(a + e * w, r * f * z) + Vector3.up * (up * f * f * z + 0.05f); b.stars.Add(new Star { from = at + p * 0.25f, way = p * 0.75f, drag = 1f, delay = d + ring * 0.4f, life = life + s.Any(0, 1.2f), size = (0.5f - 0.04f * m) * s.size, a = Mix(s.A, s.B, ring * 0.4f) * 0.42f, b = s.B * 0.42f }); if (w == 0) break; } } } } for (int j = 0; j < 5; j++) b.stars.Add(new Star { from = at + Round(j * Tau / 5, 0.3f * z * 0.4f) + Vector3.up * 0.5f * z, delay = d + 1.2f, life = life - 0.8f, size = 0.75f * s.size, a = s.C, b = s.C }); if (i % 4 == 0) s.Sound("chime", d + 0.6f, b.at + at, 0.25f, 0.9f + 0.1f * (i / 4)); }
            });
            Stand(to, G, "ripples", "Ripples", "Rings that widen over the water as if a great stone had dropped in.", "#7FE8E0", "#6F8CFF", "#E8F4FF", 16f, s =>
            {
                var b = s.Add(Out(s, 55f) + Vector3.up * 0.4f, 0); b.light = 0.35f; b.open = 1.2f; for (int k = 0; k < 6; k++) { var c = Mix(s.A, s.B, k / 5f); for (int i = 0; i < 110; i++) { var w = Round(i * Tau / 110 + k * 0.1f); b.stars.Add(new Star { from = w * 1.5f, way = w * 11f * s.size + Vector3.up * 0.25f, drag = 0.16f, delay = 0.6f + k * 1.5f, life = 6.4f, size = 0.8f * s.size, tail = 0.35f, a = k % 3 == 0 ? Mix(c, s.C, 0.5f) : c, b = s.B }); } } for (int i = 0; i < 46; i++) b.stars.Add(new Star { way = (Vector3.up * s.Any(14f, 24f) + Round(s.Any(0, Tau), s.Any(0, 4f))) * Mathf.Sqrt(s.size), drag = 0.4f, fall = 0.9f, life = s.Any(2.6f, 3.4f), size = 0.6f * s.size, tail = 0.3f, a = s.C, b = s.A }); s.Sound("water", 0, b.at, 0.6f, 0.8f); s.Sound("water", 4f, b.at, 0.3f, 1f);
            });
            Stand(to, G, "candleboats", "Candle boats", "Small lights set on the water, carried away in a long line by the stream.", "#FFC670", "#FF9A4A", "#FFF0C0", 46f, s =>
            {
                var b = s.Add(Out(s, 22f) + Vector3.up * 0.35f, 0); b.light = 0.3f; b.open = 1.8f; b.keep = 0.75f; b.sway = new Vector2(1.5f, 0.4f); var q = Facing(s); for (int i = 0; i < 60; i++) { float d = i * 0.27f + s.Any(0, 0.5f), life = s.Any(23f, 28f), side = s.Any(-1, 1) + s.Any(-1, 1); var from = q * new Vector3(side * 5f, 0, s.Any(-3, 3)); var way = q * new Vector3(side * 0.7f + 0.5f, 0, s.Any(2f, 3f)); void Dot(Vector3 o, float z, Color c) => b.stars.Add(new Star { from = from + o, way = way, drag = 0.02f, delay = d, life = life, size = z * s.size, a = c, b = c * 0.9f }); Dot(Vector3.up * 0.7f, 0.95f, s.A * 0.6f); Dot(Vector3.up * 1.1f, 0.5f, s.C * 0.8f); for (int j = 0; j < 5; j++) Dot(Round(j * Tau / 5, 0.7f), 0.36f, s.B * 0.7f); } s.Sound("water", 0.5f, b.at, 0.2f, 0.8f); s.Sound("chime", 2f, b.at, 0.2f, 0.8f);
            });
        }
    }
}
