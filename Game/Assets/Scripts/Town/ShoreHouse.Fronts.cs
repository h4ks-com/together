using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The fronts of the villages' shops, each made the way they were made in its village's year: gilded woodwork, enamel and chrome with the name in script,
    /// slanted boards under a skirt of shingles, tiles and a box of light, black steel, painted timber or glazed tiles again. Every shop has a name of its own
    /// (TownPlan.Building.sign: its name, a second line, its two colors, the letters' color, the hand they are written in and which of its time's fronts it has),
    /// cut out of real type (Letters.cs). Behind the glass is the shop itself.
    /// </summary>
    public partial class ShoreHouse
    {
        struct Sign { public string name, sub, hand; public Color32 a, b, ink; public int look; }
        // (for a shop nobody has written a sign for: what its time would have put there)
        static readonly string[][] Plain =
        {
            new[] { "1F4A44|E8DFC8|F0D48A|abril|0", "7C2A2C|F1E6D0|F3DDA0|abril|0", "22395A|EDE6D6|F0D48A|holtwood|0" },
            new[] { "A9D6C5|C8343A|FFF6E0|yesteryear|0", "F3E1AE|3F8E8A|FFF6E0|yesteryear|0", "F0C3D0|4FA7A3|FFF6E0|yesteryear|0" },
            new[] { "D9752F|F7E6C4|C8481E|caprasimo|0", "7F8545|FFE9B0|4F6B2E|caprasimo|0", "9A6238|F7E6C4|7A3B1C|caprasimo|0" },
            new[] { "1F8A5B|FFFFFF|0F6E45|fugaz|0", "B5382F|F7E3B5|FFF6DC|carter|1", "22344F|EFE7D0|F3D98B|abril|2", "2E62B8|FFD84A|D8322E|carter|0" },
            new[] { "2B3033|F4F1EA|F4F1EA|poppins|0", "24413A|F1E9D6|E8C673|dmserif|1", "1F6B4E|F4F1EA|E0B04E|poppins|2", "F4F1EA|C79A62|2A2A2A|dmserif|3" },
        };
        Sign Signed(int trade)
        {
            int k = b.seed & 0x7fff; var own = (b.sign ?? "").Split('|'); var of = Plain[Old ? 0 : Era]; var or = of[k % of.Length].Split('|'); var t = TradeAt(trade); string P(int i) => own.Length > i + 2 && own[i + 2].Length > 0 ? own[i + 2] : or[i]; Color32 C(int i) { try { return Stuff.Hex(P(i)); } catch { return Stuff.Hex(or[i]); } }
            return new Sign { name = own[0].Length > 0 ? own[0] : t.names[k % t.names.Length], sub = own.Length > 1 ? own[1] : "", a = C(0), b = C(1), ink = C(2), hand = P(3), look = int.TryParse(P(4), out int l) ? l : 0 };
        }
        /// <summary>Is there a front of its time to put on it? (The oldest village's own shops kept their bow windows, unless a sign was written for them.)</summary>
        bool Fronted => !Old || !string.IsNullOrEmpty(b.sign);
        /// <summary>How much of the wall on the lane the front of its shop takes up (nothing where there is none).</summary>
        (float a, float c) _front;
        /// <summary>Its window's opening, in the wall between two places: lower and higher than a bow, once glass came in big sheets.</summary>
        Hole ShopWindow(float x0, float x1) => Old ? new Hole(x0, x1, 0.52f, 2.12f) : new Hole(x0, x1, 0.42f, 2.22f);
        /// <summary>Where it is: from beside the door (dx; side: which end of the house that is at) as far toward the other end as it goes, or as wide as a front of its time was, and then there is wall enough past it for a small window (more).</summary>
        Hole ShopHole(float dx, int side, out bool more)
        {
            float near = side * dx - DoorW / 2 - 0.42f, all = near + hx - 0.62f, most = Old ? 3.3f : 4.4f, w = all > most + 0.9f ? most : all; more = near - w - 0.30f > -hx + 1.65f; return side > 0 ? ShopWindow(near - w, near) : ShopWindow(-near, w - near);
        }
        /// <summary>A place on the wall over the lane, as near as can be to the one wanted, that has no window behind it.</summary>
        float Pier(float want, float y)
        {
            float best = want, d = 99; for (float x = -hx + 0.3f; x <= hx - 0.3f; x += 0.05f) { bool ok = true; foreach (var o in openings) if (o.side == 0 && y + 0.35f > o.h.y0 - 0.12f && y - 0.35f < o.h.y1 + 0.10f && x > o.h.x0 - 0.16f && x < o.h.x1 + 0.16f) { ok = false; break; } if (ok && Mathf.Abs(x - want) < d) { d = Mathf.Abs(x - want); best = x; } } return best;
        }
        /// <summary>Added to the picture of a shop's room: its light goes by the house's own hours (the city's shops are lit all evening).</summary>
        const int ByHours = 64;
        /// <summary>Said before the roof is laid, so that no pipe comes down across it.</summary>
        void FrontFrom(Hole door, Hole o) { if (Fronted) _front = (Mathf.Max(-hx + 0.24f, Mathf.Min(door.x0, o.x0) - 0.30f), Mathf.Min(hx - 0.24f, Mathf.Max(door.x1, o.x1) + 0.30f)); }
        /// <summary>The eaves hang so low over the front that the name goes on the edge of a little roof of its own, not on the wall.</summary>
        bool Low => !two && b.kind != "gable";
        /// <summary>Something that shines by itself after dark, in its own color: a tube of neon, a box of light, a letter lit from behind. It goes by the shop's own hours.</summary>
        Stuff Lit(Color32 c, float strong = 0.75f) => dark ? new Stuff(c, Stuff.Smooth, 70) : new Stuff(c, Stuff.Lit, (byte)(strong * 255), HomeLights.Id(b, false));
        static Color32 Mix(Color32 a, Color32 c, float t) => Color32.Lerp(a, c, t); static readonly Color32 Snow = Stuff.Hex("F8F6EF"), Night = Stuff.Hex("23272A");

        /// <summary>The door of a front of painted wood is painted with it; every other time and front has the door of its own.</summary>
        Stuff ShopLeaf(Stuff own) { if (!(age is Age.Nineties or Age.Now)) return own; var s = Signed(Trade); return s.look == (age == Age.Now ? 1 : 2) ? new Stuff(s.a, Stuff.Wood) : own; }

        void Front(Hole door, Hole o, int trade)
        {
            var s = Signed(trade); float x0 = _front.a, x1 = _front.c; switch (Old ? Age.Old : age)
            {
                case Age.Old: Timbered(s, door, o, trade, x0, x1); break;
                case Age.Fifties: Enameled(s, door, o, trade, x0, x1); break;
                case Age.Seventies: Shingled(s, door, o, trade, x0, x1); break;
                case Age.Nineties: if (s.look == 2) Timbered(s, door, o, trade, x0, x1); else Boxed(s, door, o, trade, x0, x1); break;
                default: if (s.look == 1) Timbered(s, door, o, trade, x0, x1); else Bare(s, door, o, trade, x0, x1); break;
            }
            // (its number, between the door and the window)
            Number(new Vector3(door.Cx < o.Cx ? (door.x1 + o.x0) / 2 : (o.x1 + door.x0) / 2, 1.62f, Old || age >= Age.Nineties && s.look == (age == Age.Now ? 1 : 2) ? 0.115f : age == Age.Nineties ? 0.004f : 0.064f), 1 + (b.seed & 63), 0.065f);
        }
        /// <summary>The board over a workshop's gate: what is done there, in the hand of the shop beside it (named: its own name, where there is no shop beside it). It is fixed to the beam over the gate, under the eaves.</summary>
        void OverGate(float x, bool named = false)
        {
            var s = Signed(-1); string said = named ? s.name : s.sub.Length > 0 ? s.sub : "Repairs"; const float y0 = 2.39f, y1 = 2.75f, z0 = 0.19f, z = 0.236f; var face = Old ? new Stuff(s.a, Stuff.Wood) : new Stuff(age == Age.Seventies || age == Age.Nineties ? s.b : s.a, Stuff.Smooth, 110); m.Box(x - 1.56f, x + 1.56f, y0, y1, z0, z, face, det == 3 ? 0.008f : 0, Mason.All | Mason.Bk); s.name = said; var ink = new Stuff(s.ink, Old ? Stuff.Metal : Stuff.Smooth, 90);
            if (det > 1) m.Run(new Hole(x - 1.50f, x + 1.50f, y0 + 0.05f, y1 - 0.05f).Edge(2, 0, z, true), Out, Mason.Cut(0.014f, 0, 0.012f, 0.006f, 0.002f, 0.006f, 0, 0), ink, false, true); Named(s, x, y0, y1, 2.6f, z, 0.012f, ink, ink.Dark(0.7f), 0.04f, false, 0.50f);
        }

        // ------------------------------------------------------------------ what every front is put together from

        /// <summary>The frame round the shop's door, w wide, standing z out from the wall.</summary>
        void Casing(Hole door, float w, float z, in Stuff s) { if (det > 0) m.Band(door.Edge(2), w, z, s, det == 3 ? 0.005f : 0); }
        /// <summary>Where a coat on the wall ends beside a door that has a frame: a hair behind the frame's own side, so that only one of the two is there to be seen.</summary>
        static Hole Spare(Hole d) => new Hole(d.x0 - 0.006f, d.x1 + 0.006f, d.y0, d.y1 + 0.006f, d.rise);
        /// <summary>How many panes a window has when each is about this wide.</summary>
        static int Panes(Hole o, float each) => Mathf.Clamp(Mathf.RoundToInt(o.W / each), 1, 7);
        /// <summary>A coat over the wall, z thick, with the openings left out of it.</summary>
        void Coat(float x0, float x1, float y0, float y1, float z, in Stuff s, Hole[] holes)
        {
            var h = new List<Hole>(); foreach (var q in holes) if (q.y1 > y0 + 0.01f && q.y0 < y1 - 0.01f) h.Add(new Hole(q.x0, q.x1, Mathf.Max(q.y0, y0), Mathf.Min(q.y1, y1))); m.Wall(x0, x1, y0, y1, z, h.Count > 0 ? h : null, s); if (det == 0) return;
            m.Quad(new Vector3(x0, y0, 0), new Vector3(x0, y1, 0), new Vector3(x0, y1, z), new Vector3(x0, y0, z), Vector3.left, s, 0.9f); m.Quad(new Vector3(x1, y0, 0), new Vector3(x1, y1, 0), new Vector3(x1, y1, z), new Vector3(x1, y0, z), Rt, s, 0.9f);
            // (its top edge, but for where an opening goes on above it)
            foreach (var (a, c) in Runs(x0, x1, y1 - 0.004f, false, h, 0)) m.Quad(new Vector3(a, y1, 0), new Vector3(a, y1, z), new Vector3(c, y1, z), new Vector3(c, y1, 0), Upw, s);
            foreach (var q in h) { foreach (int e in new[] { -1, 1 }) { float x = e < 0 ? q.x0 : q.x1; m.Quad(new Vector3(x, q.y0, 0), new Vector3(x, q.y1, 0), new Vector3(x, q.y1, z), new Vector3(x, q.y0, z), new Vector3(-e, 0, 0), s, 0.8f); } if (q.y1 < y1 - 0.01f) m.Quad(new Vector3(q.x0, q.y1, 0), new Vector3(q.x1, q.y1, 0), new Vector3(q.x1, q.y1, z), new Vector3(q.x0, q.y1, z), Vector3.down, s, 0.7f); }
        }
        /// <summary>What is left of a line over the front (up: one that goes up) where the openings are taken out of it.</summary>
        static List<(float a, float c)> Runs(float from, float to, float at, bool up, IEnumerable<Hole> holes, float gap)
        {
            var l = new List<(float a, float c)> { (from, to) }; if (holes != null) foreach (var h in holes)
            {
                if (up ? at < h.x0 - gap || at > h.x1 + gap : at < h.y0 - gap || at > h.y1 + gap) continue; float p = (up ? h.y0 : h.x0) - gap, q = (up ? h.y1 : h.x1) + gap;
                for (int i = l.Count - 1; i >= 0; i--) { var (a, c) = l[i]; if (q <= a || p >= c) continue; l.RemoveAt(i); if (p - a > 0.012f) l.Add((a, p)); if (c - q > 0.012f) l.Add((q, c)); }
            }
            return l;
        }
        /// <summary>What is left of a tile where the openings are taken out of it: cut to fit, as a tiler does.</summary>
        static List<Hole> Trimmed(Hole tile, Hole[] holes)
        {
            var l = new List<Hole> { tile }; foreach (var h in holes) for (int i = l.Count - 1; i >= 0; i--)
            {
                var t = l[i]; if (t.x1 <= h.x0 || t.x0 >= h.x1 || t.y1 <= h.y0 || t.y0 >= h.y1) continue; l.RemoveAt(i); float a = Mathf.Max(t.x0, h.x0), c = Mathf.Min(t.x1, h.x1);
                if (h.x0 - t.x0 > 0.006f) l.Add(new Hole(t.x0, h.x0, t.y0, t.y1)); if (t.x1 - h.x1 > 0.006f) l.Add(new Hole(h.x1, t.x1, t.y0, t.y1)); if (t.y1 - h.y1 > 0.006f) l.Add(new Hole(a, c, h.y1, t.y1)); if (h.y0 - t.y0 > 0.006f) l.Add(new Hole(a, c, t.y0, h.y0));
            }
            return l;
        }
        /// <summary>A strip of something along or up the front, w wide, broken at the openings.</summary>
        void Strip(float from, float to, float at, bool up, float w, float z0, float z1, in Stuff s, Hole[] holes, float gap = 0, float ease = 0)
        {
            foreach (var (a, c) in Runs(from, to, at, up, holes, gap)) if (up) m.Box(at - w / 2, at + w / 2, a, c, z0, z1, s, det == 3 ? ease : 0); else m.Box(a, c, at - w / 2, at + w / 2, z0, z1, s, det == 3 ? ease : 0);
        }
        /// <summary>A flat shape with round corners.</summary>
        static Vector2[] Rounded(float cx, float cy, float w, float h, float r, int n = 5)
        {
            var p = new List<Vector2>(); for (int q = 0; q < 4; q++) { float ex = q is 0 or 3 ? 1 : -1, ey = q < 2 ? 1 : -1; for (int i = 0; i <= n; i++) { float a = (q * 90 + 90f * i / n) * Mathf.Deg2Rad; p.Add(new Vector2(cx + ex * (w / 2 - r) + Mathf.Cos(a) * r, cy + ey * (h / 2 - r) + Mathf.Sin(a) * r)); } } return p.ToArray();
        }

        /// <summary>A shop window: a frame standing out from the wall, its sill a deck for what is shown with a step at the back, clear panes; behind it the shop. light: where a bar goes across for a row of top lights (0: none), which are cut in small ones if asked.</summary>
        void Show(Hole o, int trade, float zf, in Stuff frame, float bar, int panes, in Stuff deck, float light = 0, int small = 1)
        {
            bool thru = Real(o); byte id = HomeLights.Id(b, false); var T = TradeAt(trade); float xa = o.x0, xb = o.x1, yd = o.y0 + 0.10f, y1 = o.y1, cx = o.Cx, zg = zf - 0.024f;
            if (det <= 1)
            {
                m.Box(xa - bar, xb + bar, yd - bar, y1 + bar, 0, zg, frame); m.Quad(new Vector3(xa, yd, zf), new Vector3(xa, y1, zf), new Vector3(xb, y1, zf), new Vector3(xb, yd, zf), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 1), new Vector2(panes, 1), new Vector2(panes, 0), new Stuff(new Color32(238, 238, 234, 255), Stuff.Glass, (byte)(panes | 1 << 3), id)); Solid(xa - bar, xb + bar, 0, y1, 0, zf); return;
            }
            // the wall's thickness, lined; the shop behind it, or a picture of one
            m.Reveal(new Hole(xa, xb, o.y0, y1), 0, thru ? 0.12f : 0.36f, inside, 2, false); if (thru) m.Reveal(new Hole(xa, xb, yd, y1), -0.12f, deep - 0.12f, inside, 2, false); else Portal(new Hole(xa, xb, o.y0, y1), -0.36f, new Hole(cx - 2.4f, cx + 2.4f, 0.05f, 2.45f), dark ? (byte)0 : (byte)(T.room | ByHours), id);
            m.Quad(new Vector3(xa, yd, -0.36f), new Vector3(xb, yd, -0.36f), new Vector3(xb, yd, zg), new Vector3(xa, yd, zg), Upw, deck);
            if (thru) { m.Quad(new Vector3(xa, o.y0 - 0.02f, -deep), new Vector3(xa, yd, -deep), new Vector3(xb, yd, -deep), new Vector3(xb, o.y0 - 0.02f, -deep), -Out, deck); m.Box(xa, xb, yd - 0.035f, yd - 0.001f, -0.345f, -deep + 0.01f, deck, 0, Mason.All | Mason.Bk); }
            // the frame: two sides as deep as it stands out, a head and a sill, bars between the panes
            float e = det == 3 ? 0.006f : 0; m.Box(xa - bar, xa, yd - bar, y1 + bar, 0, zf, frame, e); m.Box(xb, xb + bar, yd - bar, y1 + bar, 0, zf, frame, e); m.Box(xa, xb, y1, y1 + bar, 0, zf, frame, e); m.Box(xa - bar * 0.4f, xb + bar * 0.4f, yd - bar, yd + 0.002f, 0, zf + 0.018f, frame, e);
            float tb = Mathf.Max(0.022f, bar * 0.62f); for (int i = 1; i < panes; i++) { float x = Mathf.Lerp(xa, xb, i / (float)panes); m.Box(x - tb / 2, x + tb / 2, yd, y1, zf - 0.055f, zf - 0.004f, frame, e, Mason.All | Mason.Bk); }
            float was = warp; warp = Old ? 0.022f : 0.004f; float top = light > yd + 0.3f ? light : y1; Clear(new Hole(xa, xb, yd, top), zg, panes, 1);
            if (top < y1) { m.Box(xa, xb, top, top + tb, zf - 0.055f, zf - 0.004f, frame, e, Mason.All | Mason.Bk); Clear(new Hole(xa, xb, top + tb, y1), zg, panes * small, 1); if (small > 1) for (int i = 1; i < panes * small; i++) if (i % small != 0) { float x = Mathf.Lerp(xa, xb, i / (float)(panes * small)); m.Box(x - 0.010f, x + 0.010f, top + tb, y1, zf - 0.045f, zf - 0.008f, frame, 0, Mason.All | Mason.Bk); } } warp = was;
            m.Box(xa + 0.03f, xb - 0.03f, yd, yd + 0.19f, -0.345f, -0.15f, deck, e, Mason.All | Mason.Bk);
            spots.Add(new Spot { what = Spot.Is.Goods, at = m.At(new Vector3(cx, yd + 0.004f, (zg - 0.15f) / 2)), size = new Vector3((xb - xa) * 0.92f, 0.66f, 0.15f + zg - 0.03f), text = T.id, n = 0 }); spots.Add(new Spot { what = Spot.Is.Goods, at = m.At(new Vector3(cx, yd + 0.194f, -0.245f)), size = new Vector3(xb - xa - 0.16f, 0.95f, 0.18f), text = T.id, n = 1 });
            // what lights it: bulbs on a pipe, a tube under a white shield, a strip nobody sees
            var shine = Stuff.Hex(age switch { Age.Now => "FFE9C9", Age.Nineties => "E6F0FF", Age.Fifties => "FFEBC4", _ => "FFDFA8" }); if (Old) shine = Stuff.Hex("FFDFA8"); float yl = y1 - 0.035f, zl = -0.08f; if (det == 3) { if (Old || age == Age.Seventies) { m.Bar(new Vector3(xa, yl, zl), new Vector3(xb, yl, zl), 0.009f, 5, Brass); int n = Mathf.RoundToInt((xb - xa) / 0.42f); for (int i = 0; i < n; i++) m.Ball(new Vector3(Mathf.Lerp(xa, xb, (i + 0.5f) / n), yl - 0.045f, zl), 0.030f, Lit(shine, 1f), 8, 5); } else m.Box(xa + 0.10f, xb - 0.10f, yl - 0.012f, yl + 0.012f, zl - 0.03f, zl + 0.03f, Lit(shine, 1f), 0.004f, Mason.All | Mason.Bk); }
            Solid(xa - bar, xb + bar, 0, y1, 0, zf); if (det == 3) spots.Add(new Spot { what = Spot.Is.Light, at = m.At(new Vector3(cx, y1 - 0.12f, zf + 0.10f)), c = Old ? shine : Mix(shine, new Color32(255, 189, 112, 255), 0.45f), n = Old ? 2 : 5, yaw = Facing });
        }
        /// <summary>The shop's name on a board (between two heights, standing at z), its letters `thick` out of it; and the smaller line under it, if there is one and room for it.</summary>
        void Named(in Sign s, float cx, float y0, float y1, float wide, float z, float thick, in Stuff face, in Stuff edge, float track = 0.02f, bool both = true, float share = 0.60f)
        {
            var H = Letters.Of(s.hand); if (H == null || det < 2) return; float high = y1 - y0; bool sub = both && !Old && s.sub.Length > 0 && high > 0.24f; float h = H.Fit(s.name, high * (sub ? 0.50f : share), wide, track), mid = sub ? y0 + high * 0.60f : (y0 + y1) / 2; H.Set(m, s.name, cx, mid - h * 0.48f, h, z, z + (det == 3 ? Mathf.Max(thick, 0.0025f) : 0.0025f), face, edge, track);
            if (Old && s.sub.Length > 0 && det == 3)
            {
                var side = Letters.Of("abril") ?? H; var part = s.sub.Contains("\u00b7") ? s.sub.Split('\u00b7') : s.sub.Split(' '); int half = (part.Length + 1) / 2; float room = (wide - H.Wide(s.name, track) * h) / 2 - h * 0.9f; if (room > 0.35f) for (int e = 0; e < 2; e++)
                {
                    int a = e == 0 ? 0 : half, c = e == 0 ? half : part.Length, n = c - a; if (n < 1) continue; float k = Mathf.Min(high * (n > 1 ? 0.21f : 0.27f), 0.12f); for (int i = a; i < c; i++) k = side.Fit(part[i].Trim(), k, room, 0.06f); for (int i = a; i < c; i++) side.Set(m, part[i].Trim(), cx + (e == 0 ? -1 : 1) * (wide / 2 - room / 2), (y0 + y1) / 2 + ((n - 1) / 2f - (i - a)) * k * 1.55f - k * 0.48f, k, z, z + thick * 0.5f, face, edge, 0.06f);
                }
            }
            if (sub && det == 3) { var small = Letters.Of(age == Age.Fifties ? "abril" : "poppins") ?? H; float k = small.Fit(s.sub, high * 0.15f, wide * 0.92f, 0.08f); small.Set(m, s.sub, cx, y0 + high * 0.13f, k, z, z + 0.0025f, face, edge, 0.08f); }
        }
        /// <summary>A blind over a window: striped or plain, its lower edge straight or cut in scallops, hung on two rods.</summary>
        void Blind(float x0, float x1, float y, float z, float reach, float drop, in Stuff a, in Stuff c, float stripe, bool scallops, float skirt = 0.13f)
        {
            int n = stripe > 0 ? Mathf.Max(5, Mathf.RoundToInt((x1 - x0) / stripe) | 1) : 1, k = det == 3 ? 4 : det == 2 ? 2 : 1; float w = (x1 - x0) / n, ye = y - drop, ze = z + reach; Vector3 P(float x, float t) => new Vector3(x, y - drop * t - 0.035f * Mathf.Sin(t * Mathf.PI), z + reach * t);
            for (int i = 0; i < n; i++)
            {
                var s = i % 2 == 0 ? a : c; var low = s.Dark(0.80f); float p = x0 + i * w, q = p + w; for (int j = 0; j < k; j++) { float t0 = j / (float)k, t1 = (j + 1f) / k; m.Free(P(p, t0), P(p, t1), P(q, t1), P(q, t0), new Vector3(0, 1, 0.4f), s); m.Free(P(p, t0), P(p, t1), P(q, t1), P(q, t0), new Vector3(0, -1, -0.4f), low, 0.8f); }
                int e = scallops ? det == 3 ? 6 : 2 : 1, lobes = scallops && stripe <= 0 ? Mathf.RoundToInt(w / 0.2f) : 1; for (int f = 0; f < 2; f++) for (int l = 0; l < lobes; l++) for (int j = 0; j < e; j++) { float u0 = (l + j / (float)e) / lobes, u1 = (l + (j + 1f) / e) / lobes; float D(float u) => scallops ? skirt * (0.52f + 0.48f * Mathf.Sin(u * lobes % 1f * Mathf.PI)) : skirt; float d0 = D(u0), d1 = j == e - 1 && scallops ? skirt * 0.52f : D(u1); m.Quad(new Vector3(p + u0 * w, ye, ze), new Vector3(p + u0 * w, ye - d0, ze), new Vector3(p + u1 * w, ye - d1, ze), new Vector3(p + u1 * w, ye, ze), f == 0 ? Out : -Out, f == 0 ? s : low); }
            }
            if (det < 2) return; var rod = Old ? Iron : age == Age.Now ? Coal : Sm("DADDDE", 0.5f); m.Bar(new Vector3(x0, ye, ze - 0.014f), new Vector3(x1, ye, ze - 0.014f), 0.015f, 6, rod, true); m.Bar(new Vector3(x0, y + 0.03f, z + 0.035f), new Vector3(x1, y + 0.03f, z + 0.035f), 0.036f, 8, rod, true); foreach (float x in new[] { x0 + 0.05f, x1 - 0.05f }) m.Bar(new Vector3(x, ye, ze - 0.02f), new Vector3(x, Mathf.Min(ye - 0.02f, y - 0.30f), z), 0.010f, 5, rod, true);
        }
        /// <summary>A round light let into the underside of a little roof, and what it throws on the step.</summary>
        void Downlight(float x, float y, float z) { if (det < 2) return; var was = m.Here; m.Onto(new Vector3(x, y, z), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.072f, 0, 0.066f, 0.006f, 0.052f, 0.004f), det == 3 ? 14 : 8, Sm("E9E7E0", 0.4f)); m.Turned(Vector3.zero, Mason.Cut(0.052f, 0.003f, 0, 0.0035f), det == 3 ? 14 : 8, dark ? Sm("DAD5C8", 0.4f) : new Stuff(Stuff.Hex("FFE9BE"), Stuff.Lamp)); m.Here = was; spots.Add(new Spot { what = Spot.Is.Light, at = m.At(new Vector3(x, y - 0.03f, z)), c = Stuff.Hex("FFE9BE"), n = 1, yaw = Facing }); }

        // ------------------------------------------------------------------ in wood: the oldest, and those that wish they were

        static readonly Vector2[] Bead = Mason.Cut(0.030f, 0, 0.027f, 0.009f, 0.016f, 0.012f, 0.007f, 0.006f, 0, 0.001f);
        /// <summary>A front of painted timber: a post at each end and between the door and the window, panels under the glass, a board with the name under a cornice.</summary>
        void Timbered(Sign s, Hole door, Hole o, int trade, float x0, float x1)
        {
            bool now = !Old && age == Age.Now, brown = Old; var wood = new Stuff(s.a, Stuff.Wood); var trim = now ? wood.Dark(1.12f) : new Stuff(s.b, Stuff.Wood); float cx = (x0 + x1) / 2, yb = Low ? 2.40f : 2.44f, yt = Low ? 2.70f : 2.84f; var way = Spare(door); var glass = new Hole(o.x0 - 0.05f, o.x1 + 0.05f, 0, o.y1 + 0.05f); var holes = new[] { way, glass };
            Coat(x0, x1, 0, yb, 0.062f, wood, holes); Casing(door, 0.070f, 0.080f, trim); int panes = Panes(o, now ? 1.5f : 1.05f); Show(o, trade, 0.17f, wood, 0.055f, panes, now ? S("CBB596", Stuff.Wood) : S("8A6A4C", Stuff.Boards), o.y1 - 0.34f, now ? 1 : 3);
            // the panels under the glass, one to a pane
            float yp = o.y0 + 0.045f; m.Box(o.x0 - 0.055f, o.x1 + 0.055f, 0, yp, 0, 0.145f, wood, 0, Mason.L | Mason.R); if (det > 1) { m.Box(o.x0 - 0.065f, o.x1 + 0.065f, 0, 0.12f, 0, 0.165f, now ? wood.Dark(0.75f) : Blue, 0.008f); int n = panes; for (int i = 0; i < n; i++) { var h = new Hole(Mathf.Lerp(o.x0, o.x1, i / (float)n) + 0.06f, Mathf.Lerp(o.x0, o.x1, (i + 1f) / n) - 0.06f, 0.17f, yp - 0.05f); m.Run(h.Edge(2, 0, 0.145f, true), Out, Bead, trim, false, true); if (det == 3 && !now) m.Box(h.x0 + 0.05f, h.x1 - 0.05f, h.y0 + 0.05f, h.y1 - 0.05f, 0.145f, 0.153f, wood, 0.008f); } }
            // the posts: a foot, a shaft with two grooves, a head
            var posts = new List<float> { x0 + 0.085f, x1 - 0.085f }; float mid = door.Cx < o.Cx ? (way.x1 + glass.x0) / 2 : (glass.x1 + way.x0) / 2; if (Mathf.Abs(door.Cx < o.Cx ? glass.x0 - way.x1 : way.x0 - glass.x1) > 0.22f) posts.Add(mid);
            if (det > 0) foreach (float x in posts) { const float w = 0.075f; m.Box(x - w - 0.012f, x + w + 0.012f, 0, 0.24f, 0, 0.130f, wood, det == 3 ? 0.008f : 0); m.Box(x - w, x + w, 0.24f, yb, 0, 0.108f, wood, det == 3 ? 0.008f : 0); if (det == 3) { foreach (int e in new[] { -1, 1 }) m.Box(x + e * 0.030f - 0.012f, x + e * 0.030f + 0.012f, 0.36f, yb - 0.30f, 0.108f, 0.114f, now ? wood.Dark(0.88f) : trim, 0.003f); m.Cornice(x - w, x + w, yb - 0.17f, 0.108f, Mason.Ledge(0.07f, 0.035f), trim, 0.108f, 0.108f); } if (brown && !Low && (x < x0 + 0.1f || x > x1 - 0.1f)) Console(x, yt - 0.01f, 0.17f, 0.46f, 0.20f, wood); }
            // the board
            float zb = 0.125f; m.Box(x0, x1, yb, yt, 0, zb, wood, det == 3 ? 0.006f : 0); if (det > 1) { m.Run(new Hole(x0 + 0.14f, x1 - 0.14f, yb + 0.045f, yt - 0.045f).Edge(2, 0, zb, true), Out, Mason.Cut(0.016f, 0, 0.013f, 0.007f, 0.003f, 0.007f, 0, 0), trim, false, true); m.Cornice(x0 - 0.02f, x1 + 0.02f, yt, zb, Low ? Mason.Ledge(0.05f, 0.05f) : now ? Mason.Cut(0, 0, 0.05f, 0.012f, 0.075f, 0.02f, 0.075f, 0.055f, 0, 0.075f) : Mason.Crown(0.13f, 0.15f), trim, zb, zb); m.Quad(new Vector3(x0 - 0.02f, yt + (Low ? 0.055f : now ? 0.075f : 0.137f), 0), new Vector3(x1 + 0.02f, yt + (Low ? 0.055f : now ? 0.075f : 0.137f), 0), new Vector3(x1 + 0.02f, yt + (Low ? 0.055f : now ? 0.075f : 0.137f), zb), new Vector3(x0 - 0.02f, yt + (Low ? 0.055f : now ? 0.075f : 0.137f), zb), Upw, Lead); }
            var T = TradeAt(trade).id; bool blind = T is "bakery" or "store" or "cheese" or "sweets" or "flowers" or "tea" or "market" or "coffee" or "toys", lift = blind && !brown && s.sub.Length > 0;      // (a second line has to stand clear of the blind's roll)
            var gilt = now ? new Stuff(s.ink, Stuff.Smooth, 90) : new Stuff(s.ink, Stuff.Metal); Named(s, cx, yb + (lift ? 0.085f : 0.05f), yt - (lift ? 0.03f : 0.05f), x1 - x0 - 0.52f, zb, now ? 0.008f : 0.020f, gilt, gilt.Dark(0.62f), now ? 0.03f : 0.05f, true, 0.68f);
            if (!now && !brown && !Low && det > 1) for (int i = 0, n = x1 - x0 > 4 ? 3 : 2; i < n; i++) Swan(new Vector3(Mathf.Lerp(x0 + 0.7f, x1 - 0.7f, i / (n - 1f)), yt + 0.17f, 0.10f)); if (now && det > 1 && !Low) { m.Box(x0 + 0.10f, x1 - 0.10f, yt + 0.004f, yt + 0.018f, 0.150f, 0.185f, Coal); m.Quad(new Vector3(x0 + 0.12f, yt + 0.001f, 0.155f), new Vector3(x1 - 0.12f, yt + 0.001f, 0.155f), new Vector3(x1 - 0.12f, yt + 0.001f, 0.180f), new Vector3(x0 + 0.12f, yt + 0.001f, 0.180f), Vector3.down, Lit(Stuff.Hex("FFF0D0"), 1f)); }
            // a blind, for whoever keeps something the sun is bad for
            if (blind) Blind(o.x0 - 0.16f, o.x1 + 0.16f, yb - 0.02f, 0.125f, 0.98f, 0.33f, new Stuff(now ? Mix(s.a, Snow, 0.12f) : brown ? Mix(s.a, Snow, 0.10f) : s.a, Stuff.Cloth), S("F4EBD9", Stuff.Cloth), now ? 0 : 0.24f, !now);
            Downlight((door.x0 + door.x1) / 2, yb + 0.002f, 0.09f);
        }

        // ------------------------------------------------------------------ 1955: enamel, chrome, a name in script

        void Enameled(Sign s, Hole door, Hole o, int trade, float x0, float x1)
        {
            bool diner = s.look == 1; var a = new Stuff(s.a, Stuff.Smooth, 190); var c = new Stuff(s.b, Stuff.Smooth, 200); var holes = new[] { Spare(door), new Hole(o.x0 - 0.045f, o.x1 + 0.045f, 0, o.y1 + 0.045f) }; float cx = (x0 + x1) / 2, yb = 2.42f; var plate = diner ? S("CDD4D7", Stuff.Metal) : a;
            Coat(x0, x1, 0.32f, yb, 0.062f, plate, holes); if (det == 3) { int n = Mathf.Max(3, Mathf.RoundToInt((x1 - x0) / 0.62f)); for (int i = 1; i < n; i++) Strip(0.32f, yb, Mathf.Lerp(x0, x1, i / (float)n), true, 0.007f, 0.0615f, 0.0645f, plate.Dark(0.66f), holes); foreach (float y in diner ? new[] { 0.80f, 1.42f, 2.04f } : new[] { 1.37f }) Strip(x0, x1, y, false, 0.007f, 0.0615f, 0.0645f, plate.Dark(0.66f), holes); }
            // a foot of dark tiles with three ribs of chrome round it; on a diner two stripes run round it as well
            Coat(x0 - 0.006f, x1 + 0.006f, 0, 0.32f, 0.092f, c.Dark(diner ? 0.9f : 0.72f), holes); if (det > 1) { foreach (float y in new[] { 0.09f, 0.17f, 0.25f }) Strip(x0 - 0.006f, x1 + 0.006f, y, false, 0.022f, 0.092f, 0.106f, Chrome, holes, 0, 0.005f); if (diner) { Strip(x0, x1, 1.08f, false, 0.12f, 0.062f, 0.068f, a, holes); Strip(x0, x1, 1.20f, false, 0.035f, 0.062f, 0.068f, a, holes); } }
            Casing(door, 0.040f, 0.074f, Chrome); Show(o, trade, 0.20f, Chrome, 0.045f, Panes(o, 1.4f), S("EFE9DA", Stuff.Smooth, 120)); float yr = o.y0 + 0.055f; m.Box(o.x0 - 0.045f, o.x1 + 0.045f, 0, yr, 0, 0.17f, diner ? plate : c, 0, Mason.L | Mason.R);
            if (det == 3) { if (diner) for (float x = o.x0; x < o.x1 + 0.01f; x += 0.052f) m.Bar(new Vector3(x, 0.02f, 0.166f), new Vector3(x, yr - 0.02f, 0.166f), 0.021f, 6, Chrome); else foreach (float y in new[] { 0.12f, 0.22f, 0.32f }) m.Box(o.x0 - 0.045f, o.x1 + 0.045f, y - 0.009f, y + 0.009f, 0.17f, 0.182f, Chrome, 0.004f); }
            var ink = Lit(s.ink, 0.7f); var glow = Lit(diner ? Stuff.Hex("6FE8DC") : Mix(s.b, Snow, 0.35f), 0.95f); float thick = 0.034f;
            if (!Low)
            {
                float y0 = 2.42f, y1 = 2.84f; m.Box(x0 - 0.01f, x1 + 0.01f, y0, y1, 0, 0.13f, diner ? a : c, det == 3 ? 0.02f : 0); if (det > 1) foreach (float y in new[] { y0 + 0.004f, y1 - 0.004f }) m.Bar(new Vector3(x0 - 0.02f, y, 0.122f), new Vector3(x1 + 0.02f, y, 0.122f), 0.018f, det == 3 ? 10 : 6, Chrome, true); Named(s, cx, y0, y1, x1 - x0 - 0.5f, 0.13f, thick, ink, Chrome, 0, false, 0.66f);
                if (det == 3) foreach (float y in new[] { y0 + 0.052f, y1 - 0.052f }) m.Bar(new Vector3(x0 + 0.05f, y, 0.142f), new Vector3(x1 - 0.05f, y, 0.142f), 0.0075f, 6, glow, true); if (!diner) Blind(o.x0 - 0.14f, o.x1 + 0.14f, 2.405f, 0.10f, 1.0f, 0.35f, new Stuff(s.b, Stuff.Cloth), S("FBF5E6", Stuff.Cloth), 0.21f, true); Downlight(door.Cx, 2.42f, 0.10f);
            }
            else
            {
                // a thick little roof with a band of chrome, the name standing up on its edge
                float y0 = 2.36f, y1 = 2.49f, z = 0.92f; m.Box(x0 - 0.02f, x1 + 0.02f, y0, y1, 0, z, S("F6F2E6", Stuff.Smooth, 120), det == 3 ? 0.03f : 0, Mason.All); if (det > 1) foreach (float y in new[] { 0.028f, 0.065f, 0.102f }) m.Bar(new[] { new Vector3(x0 - 0.026f, y0 + y, 0.02f), new Vector3(x0 - 0.026f, y0 + y, z + 0.004f), new Vector3(x1 + 0.026f, y0 + y, z + 0.004f), new Vector3(x1 + 0.026f, y0 + y, 0.02f) }, 0.010f, 6, y > 0.06f && y < 0.07f ? c : Chrome, false); Upright(s, cx, y1, 0.30f, x1 - x0 - 0.35f, z - 0.10f, thick, ink, Chrome, glow); Downlight(door.Cx, y0, 0.45f); Downlight(o.Cx, y0, 0.45f);
            }
            if (diner && det == 3) Neon("OPEN", o.x1 - 0.50f, o.y0 + 1.22f, 0.13f, 0.135f, Lit(Stuff.Hex("FF5E6C"), 1f), Lit(Stuff.Hex("6FE8DC"), 1f));
        }
        /// <summary>A name that stands on the edge of a little roof, held up from behind by a rail.</summary>
        void Upright(in Sign s, float cx, float y, float most, float wide, float z, float thick, in Stuff face, in Stuff edge, in Stuff rail, float track = 0.02f)
        {
            var H = Letters.Of(s.hand); if (H == null || det < 2) return; float h = H.Fit(s.name, most, wide, track), w = H.Wide(s.name, track) * h, foot = y + (s.hand == "yesteryear" ? 0.42f : 0.18f) * h; H.Set(m, s.name, cx, foot, h, z, z + (det == 3 ? thick : 0.001f), face, edge, track); if (det == 2) { var back = edge; H.Set(m, s.name, cx, foot, h, z, z, back, back, track); }
            foreach (float u in new[] { 0.10f, 0.42f }) m.Bar(new Vector3(cx - w / 2 - 0.05f, foot + h * u, z - 0.012f), new Vector3(cx + w / 2 + 0.05f, foot + h * u, z - 0.012f), 0.009f, 5, rail, true); int n = Mathf.Max(2, Mathf.RoundToInt(w / 0.8f)); for (int i = 0; i <= n; i++) { float x = Mathf.Lerp(cx - w / 2, cx + w / 2, i / (float)n); m.Bar(new Vector3(x, y, z - 0.022f), new Vector3(x, foot + h * 0.42f, z - 0.022f), 0.008f, 5, Old || age == Age.Now ? Coal : Chrome, false); }
        }

        // ------------------------------------------------------------------ 1975: boards nailed on the slant, a skirt of shingles, fat letters on cream

        void Shingled(Sign s, Hole door, Hole o, int trade, float x0, float x1)
        {
            var boards = S("8E6043", Stuff.Boards); var brick = S("8F604D", Stuff.Brick, 120); var bronze = S("5C4433", Stuff.Metal); var wood = S("5E3F2E", Stuff.Wood); var shake = S("9C7050", Stuff.Flat); var holes = new[] { Spare(door), new Hole(o.x0 - 0.06f, o.x1 + 0.06f, 0, o.y1 + 0.06f) }; float cx = (x0 + x1) / 2, yl = Low ? 2.34f : 2.38f, yt = Low ? 2.60f : 2.88f, zl = Low ? 1.0f : 0.78f, zt = Low ? 0.60f : 0.12f;
            m.Over = (x, y) => new Vector2(((x < cx ? x : 2 * cx - x) + y) * 0.7071f, (y - (x < cx ? x : 2 * cx - x)) * 0.7071f); Coat(x0, x1, 0.40f, yl, 0.062f, boards, holes); m.Over = null; if (det > 1) { Strip(0.40f, yl, cx, true, 0.05f, 0.062f, 0.074f, wood, holes, 0.02f, 0.004f); foreach (float x in new[] { x0 + 0.026f, x1 - 0.026f }) Strip(0.40f, yl, x, true, 0.06f, 0.050f, 0.078f, wood, holes, 0, 0.004f); }
            Coat(x0 - 0.01f, x1 + 0.01f, 0, 0.40f, 0.10f, brick, holes); if (det > 1) Strip(x0 - 0.02f, x1 + 0.02f, 0.415f, false, 0.05f, 0, 0.125f, brick.Dark(0.86f), holes, 0, 0.006f);
            Casing(door, 0.060f, 0.080f, wood); Show(o, trade, 0.20f, bronze, 0.06f, Panes(o, 1.9f), S("C9A06C", Stuff.Wood)); m.Box(o.x0 - 0.06f, o.x1 + 0.06f, 0, o.y0 + 0.04f, 0, 0.165f, brick, 0, Mason.L | Mason.R);
            // the skirt: shingles in rows, each row's edge standing off the next; cheeks, a ceiling of boards with two lights, a flat top where it doesn't reach the wall
            var nn = new Vector3(0, zl - zt, yt - yl).normalized; float len = Mathf.Sqrt((zl - zt) * (zl - zt) + (yt - yl) * (yt - yl)); int rows = det == 3 ? Mathf.Max(2, Mathf.RoundToInt(len / 0.17f)) : 1; Vector3 K(float x, float t, float off = 0) => new Vector3(x, Mathf.Lerp(yl, yt, t), Mathf.Lerp(zl, zt, t)) + nn * off;
            for (int i = 0; i < rows; i++) { float t0 = i / (float)rows, t1 = (i + 1f) / rows; float lift = rows > 1 ? 0.020f : 0; m.Quad(K(x0, t0, lift), K(x0, t1), K(x1, t1), K(x1, t0, lift), nn, nn, nn, nn, new Vector2(x0, t0 * len), new Vector2(x0, t1 * len), new Vector2(x1, t1 * len), new Vector2(x1, t0 * len), shake); if (rows > 1 && i > 0) m.Quad(K(x0, t0, lift), K(x1, t0, lift), K(x1, t0), K(x0, t0), -Upw + Out * 0.3f, shake.Dark(0.6f), 0.7f); }
            if (det == 0) return; foreach (float x in new[] { x0, x1 }) m.Quad(new Vector3(x, yl, 0), new Vector3(x, yl, zl), new Vector3(x, yt, zt), new Vector3(x, yt, 0), new Vector3(x == x0 ? -1 : 1, 0, 0), boards, 0.95f); m.Quad(new Vector3(x0, yt, 0), new Vector3(x1, yt, 0), new Vector3(x1, yt, zt), new Vector3(x0, yt, zt), Upw, Tar); m.Quad(new Vector3(x0, yl, 0), new Vector3(x1, yl, 0), new Vector3(x1, yl, zl), new Vector3(x0, yl, zl), Vector3.down, boards, 0.75f);
            m.Box(x0 - 0.015f, x1 + 0.015f, yl - 0.055f, yl + 0.02f, zl - 0.03f, zl + 0.012f, wood, det == 3 ? 0.006f : 0, Mason.All | Mason.Bk); foreach (float x in new[] { x0, x1 }) m.Box(x - 0.015f, x + 0.015f, yl - 0.055f, yl + 0.02f, 0, zl, wood, 0, Mason.All); Downlight(door.Cx, yl - 0.002f, zl * 0.55f); Downlight(o.Cx, yl - 0.002f, zl * 0.55f);
            // the sign, a box of cream plastic with a light in it
            var H = Letters.Of(s.hand); float high = 0.38f, w = Mathf.Min(x1 - x0 - 0.3f, (H?.Fit(s.name, high * 0.52f, 99) ?? 0.2f) * (H?.Wide(s.name, 0.02f) ?? 8) + 0.34f), y = yl + 0.055f, zs = zl + 0.055f; m.Box(cx - w / 2, cx + w / 2, y, y + high, zs - 0.34f, zs - 0.012f, bronze, det == 3 ? 0.02f : 0, Mason.All | Mason.Bk); if (det == 1) { m.Box(cx - w / 2 + 0.03f, cx + w / 2 - 0.03f, y + 0.03f, y + high - 0.03f, zs - 0.012f, zs, Lit(s.b, 0.6f)); return; }
            m.Plate(Rounded(cx, y + high / 2, w - 0.05f, high - 0.05f, 0.07f, det == 3 ? 6 : 3), zs - 0.014f, zs, Lit(s.b, 0.62f)); Named(s, cx, y, y + high, w - 0.24f, zs, 0.012f, new Stuff(s.ink, Stuff.Smooth, 90), new Stuff(s.ink, Stuff.Smooth, 90).Dark(0.7f), 0.02f, false, 0.52f);
        }

        // ------------------------------------------------------------------ 1995: a box of light, a round awning, posters

        /// <summary>Square glazed tiles, a hand's breadth each, with their pale joints.</summary>
        void Tiled10(float x0, float x1, float y0, float y1, float z, in Stuff tile, Hole[] holes)
        {
            Coat(x0, x1, y0, y1, z, tile, holes); if (det < 3) return; var joint = Sm("E9E6DC", 0.1f); for (float y = y0 + 0.10f; y < y1 - 0.02f; y += 0.10f) Strip(x0, x1, y, false, 0.006f, z - 0.0005f, z + 0.0025f, joint, holes); int n = Mathf.RoundToInt((x1 - x0) / 0.10f); for (int i = 1; i < n; i++) Strip(y0, y1, Mathf.Lerp(x0, x1, i / (float)n), true, 0.006f, z - 0.0005f, z + 0.0025f, joint, holes);
        }
        void Boxed(Sign s, Hole door, Hole o, int trade, float x0, float x1)
        {
            var alu = Sm("D6DADB", 0.5f); var a = new Stuff(s.a, Stuff.Smooth, 180); var holes = new[] { Spare(door), new Hole(o.x0 - 0.05f, o.x1 + 0.05f, 0, o.y1 + 0.05f) }; float cx = (x0 + x1) / 2; bool round = s.look == 1;
            Tiled10(x0, x1, 0, 0.50f, 0.070f, a, holes); if (det > 1) Strip(x0 - 0.005f, x1 + 0.005f, 0.51f, false, 0.022f, 0, 0.082f, alu, holes, 0, 0.004f); Casing(door, 0.045f, 0.082f, alu); Show(o, trade, 0.16f, alu, 0.05f, Panes(o, 1.3f), S("E9E6DE", Stuff.Smooth, 90), o.y1 - 0.36f); Tiled10(o.x0 - 0.05f, o.x1 + 0.05f, 0, o.y0 + 0.05f, 0.135f, a, new Hole[0]);
            // (the box its shutter rolls up into)
            if (!round) m.Box(o.x0 - 0.07f, o.x1 + 0.07f, o.y1 + 0.05f, 2.40f, 0, 0.205f, alu, det == 3 ? 0.012f : 0, Mason.All);
            if (round)
            {
                // a quarter of a barrel in shiny cloth, the name along its edge
                float yt = Low ? 2.54f : 2.84f, yl = 2.32f, reach = Low ? 1.0f : 0.92f, skirt = 0.25f; int k = det == 3 ? 9 : det == 2 ? 5 : 2; var cloth = new Stuff(s.a, Stuff.Smooth, 70); Vector3 Q(float x, int i) { float t = i / (float)k * Mathf.PI / 2; return new Vector3(x, yl + (yt - yl) * Mathf.Cos(t), 0.03f + reach * Mathf.Sin(t)); } Vector3 N(int i) { float t = i / (float)k * Mathf.PI / 2; return new Vector3(0, Mathf.Cos(t) / (yt - yl), Mathf.Sin(t) / reach).normalized; }
                for (int i = 0; i < k; i++) { m.Quad(Q(x0, i), Q(x0, i + 1), Q(x1, i + 1), Q(x1, i), N(i), N(i + 1), N(i + 1), N(i), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, cloth); m.Quad(Q(x0, i), Q(x0, i + 1), Q(x1, i + 1), Q(x1, i), -N(i), -N(i + 1), -N(i + 1), -N(i), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, cloth.Dark(0.7f), 0.8f); foreach (float x in new[] { x0, x1 }) { var e = new Vector3(x == x0 ? -1 : 1, 0, 0); var c0 = new Vector3(x, yl - skirt, 0.03f); Vector3 p = Q(x, i), q = Q(x, i + 1); m.Quad(p, q, new Vector3(x, yl - skirt, q.z), new Vector3(x, yl - skirt, p.z), e, cloth); m.Quad(p, q, new Vector3(x, yl - skirt, q.z), new Vector3(x, yl - skirt, p.z), -e, cloth.Dark(0.7f), 0.8f); } }
                float zf = 0.03f + reach; m.Quad(new Vector3(x0, yl - skirt, zf), new Vector3(x0, yl, zf), new Vector3(x1, yl, zf), new Vector3(x1, yl - skirt, zf), Out, cloth); m.Quad(new Vector3(x0, yl - skirt, zf), new Vector3(x0, yl, zf), new Vector3(x1, yl, zf), new Vector3(x1, yl - skirt, zf), -Out, cloth.Dark(0.7f), 0.8f);
                if (det == 3) { var seam = cloth.Dark(0.82f); int n = Mathf.Max(3, Mathf.RoundToInt((x1 - x0) / 0.8f)); for (int j = 1; j < n; j++) { float x = Mathf.Lerp(x0, x1, j / (float)n); var p = new List<Vector3>(); for (int i = 0; i <= k; i++) p.Add(Q(x, i)); m.Bar(p, 0.006f, 4, seam, false); } foreach (float y in new[] { yl, yl - skirt + 0.01f }) m.Box(x0, x1, y - 0.008f, y + 0.008f, zf, zf + 0.0025f, new Stuff(s.b, Stuff.Smooth, 70), 0, 0); }
                if (det > 1) { m.Bar(new Vector3(x0, yl - skirt + 0.02f, zf - 0.012f), new Vector3(x1, yl - skirt + 0.02f, zf - 0.012f), 0.012f, 6, alu, true); foreach (float x in new[] { x0 + 0.03f, x1 - 0.03f }) m.Bar(new Vector3(x, yl - skirt + 0.03f, zf - 0.02f), new Vector3(x, yl - skirt + 0.03f, 0.03f), 0.011f, 5, alu, false); }
                Named(s, cx, yl - skirt + 0.02f, yl - 0.012f, x1 - x0 - 0.24f, zf, 0.0015f, new Stuff(s.ink, Stuff.Smooth, 60), new Stuff(s.ink, Stuff.Smooth, 60), 0.03f, false, 0.58f); Downlight(door.Cx, yt - 0.10f, 0.16f);
            }
            else
            {
                float y0 = Low ? 2.33f : 2.42f, y1 = Low ? 2.68f : 2.84f, z0 = Low ? 0.74f : 0, z1 = Low ? 0.92f : 0.17f; if (Low) { m.Box(x0, x1, 2.40f, 2.445f, 0, z0, alu, 0, Mason.All); Downlight(door.Cx, 2.40f, 0.42f); Downlight(o.Cx, 2.40f, 0.42f); } else Downlight(door.Cx, 2.42f, 0.10f);
                m.Box(x0, x1, y0, y1, z0, z1 - 0.012f, alu, det == 3 ? 0.012f : 0, Mason.All | Mason.Bk); float w = x1 - x0 - 0.05f; if (det < 2) { m.Box(x0 + 0.03f, x1 - 0.03f, y0 + 0.03f, y1 - 0.03f, z1 - 0.012f, z1, Lit(s.b, 0.6f)); }
                else
                {
                    m.Plate(Rounded(cx, (y0 + y1) / 2, w, y1 - y0 - 0.05f, 0.045f, det == 3 ? 5 : 3), z1 - 0.014f, z1, Lit(s.b, 0.66f)); var ink = Lit(s.ink, 0.5f); float yn = y0 + 0.025f; m.Box(x0 + 0.05f, x1 - 0.05f, yn + 0.030f, yn + 0.058f, z1, z1 + 0.0025f, Lit(s.a, 0.5f), 0, 0); m.Box(x0 + 0.05f, x1 - 0.05f, yn + 0.066f, yn + 0.076f, z1, z1 + 0.0025f, ink, 0, 0);
                    var H = Letters.Of(s.hand); if (H != null) { float h = H.Fit(s.name, (y1 - y0) * 0.52f, w - 0.35f, 0.02f), yy = (y0 + y1) / 2 - h * 0.34f; bool pale = s.b.r + s.b.g + s.b.b > 540; if (det == 3) H.Set(m, s.name, cx + h * 0.045f, yy - h * 0.045f, h, z1 + 0.0025f, z1 + 0.0025f, Lit(pale ? Mix(s.b, Night, 0.22f) : Mix(s.b, Night, 0.6f), 0.35f), ink, 0.02f); H.Set(m, s.name, cx, yy, h, z1, z1 + (det == 3 ? 0.006f : 0.0025f), ink, ink, 0.02f); }
                }
            }
            if (det < 3) return; var d = new Dice(b.seed + 95); float zp = 0.128f; Neon("OPEN", o.x1 - 0.47f, o.y1 - 0.62f, 0.12f, zp - 0.03f, Lit(Stuff.Hex("FF4B5C"), 1f), Lit(Stuff.Hex("4FA8FF"), 1f)); var said = Shout(TradeAt(trade).id); for (int i = 0; i < Mathf.Min(2, said.Length); i++) Poster(said[(i + d.I(3)) % said.Length], i == 0 ? o.x0 + 0.27f : o.x0 + 0.80f, o.y0 + 0.10f + (i == 0 ? 0.52f : 0.40f) + d.R(-0.05f, 0.05f), 0.40f, 0.52f, zp, d.R(-2.5f, 2.5f), new[] { "FFF36B", "FF9AC0", "BFF57A", "FFFFFF" }[d.I(4)], new[] { "D3222B", "1D3FA6", "111418" }[d.I(3)]);
        }
        static string[] Shout(string trade) => trade switch { "market" => new[] { "2 FOR 1|cereal", "FRESH|today", "SAVE|50\u00a2" }, "video" => new[] { "RENT 3|get 1 free", "NEW|releases", "LATE?|we forgive" }, "hair" => new[] { "WALK-INS|welcome", "PERMS|half price" }, "laundry" => new[] { "OPEN|7 days", "DRY|25\u00a2" }, "electronics" => new[] { "SALE|TV + VCR", "WE FIX|radios" }, "music" => new[] { "CD|sale", "NEW|this week" }, "pictures" => new[] { "1 HOUR|photos", "2ND SET|free" }, "coffee" => new[] { "ICED|coffee", "FREE|refills" }, "bakery" => new[] { "HOT|bagels", "DONUTS|6 for 5" }, "toys" => new[] { "NEW|toys", "YO-YOS|are back" }, "sweets" => new[] { "PICK|& mix", "SOUR|sale" }, "post" => new[] { "STAMPS|sold here", "SEND|a card" }, _ => new[] { "SALE|now on", "NEW|in store" } };
        /// <summary>A sheet of bright paper taped up behind the glass: a big word and a small one under it.</summary>
        void Poster(string said, float x, float y, float w, float h, float z, float turn, string paper, string ink)
        {
            var was = m.Here; float r = turn * Mathf.Deg2Rad; m.Onto(new Vector3(x, y, z), new Vector3(Mathf.Cos(r), Mathf.Sin(r), 0), new Vector3(-Mathf.Sin(r), Mathf.Cos(r), 0)); var p = Sm(paper, 0.05f); m.Box(-w / 2, w / 2, -h / 2, h / 2, -0.0015f, 0, p, 0, Mason.Bk); var i = Sm(ink, 0.05f); var t = said.Split('|'); var H = Letters.Of("fugaz"); if (H != null) { float a = H.Fit(t[0], h * 0.36f, w * 0.86f, 0.02f); H.Set(m, t[0], 0, h * 0.06f, a, 0, 0.0025f, i, i, 0.02f); if (t.Length > 1) { float c = H.Fit(t[1], h * 0.16f, w * 0.80f, 0.03f); H.Set(m, t[1], 0, -h * 0.26f, c, 0, 0.0025f, i, i, 0.03f); } } foreach (int e in new[] { -1, 1 }) m.Box(e * w * 0.40f - 0.022f, e * w * 0.40f + 0.022f, h / 2 - 0.018f, h / 2 + 0.018f, 0, 0.0025f, Sm("EDEBDD", 0.3f), 0, 0); m.Here = was;
        }
        // one-stroke letters for bent glass, on a grid one high (and 0.62 wide)
        static readonly Dictionary<char, float[][]> Bent = new Dictionary<char, float[][]> { ['O'] = new[] { new[] { 0.31f, 1, 0.10f, 0.92f, 0, 0.72f, 0, 0.28f, 0.10f, 0.08f, 0.31f, 0, 0.52f, 0.08f, 0.62f, 0.28f, 0.62f, 0.72f, 0.52f, 0.92f, 0.31f, 1 } }, ['P'] = new[] { new[] { 0, 0, 0, 1, 0.40f, 1, 0.57f, 0.92f, 0.62f, 0.76f, 0.57f, 0.60f, 0.40f, 0.52f, 0.03f, 0.52f } }, ['E'] = new[] { new[] { 0.58f, 1, 0, 1, 0, 0, 0.58f, 0 }, new[] { 0.03f, 0.52f, 0.46f, 0.52f } }, ['N'] = new[] { new[] { 0, 0, 0, 1, 0.60f, 0, 0.60f, 1 } }, ['A'] = new[] { new[] { 0, 0, 0.31f, 1, 0.62f, 0 }, new[] { 0.12f, 0.36f, 0.50f, 0.36f } }, ['T'] = new[] { new[] { 0, 1, 0.62f, 1 }, new[] { 0.31f, 0.98f, 0.31f, 0 } } };
        /// <summary>A word in neon tubes, a ring of another color round it, hung in a window.</summary>
        void Neon(string word, float x, float y, float h, float z, in Stuff tube, in Stuff ring)
        {
            float w = word.Length * 0.86f * h - 0.24f * h, at = x - w / 2; foreach (char c in word) { if (Bent.TryGetValue(c, out var strokes)) foreach (var q in strokes) { var p = new List<Vector3>(); for (int i = 0; i + 1 < q.Length; i += 2) p.Add(new Vector3(at + q[i] * h, y + q[i + 1] * h, z)); m.Bar(p, 0.0055f, 6, tube, true); } at += 0.86f * h; }
            var e = Rounded(x, y + h / 2, w + h * 1.1f, h * 2.0f, h * 0.8f, 6); var l = new List<Vector3>(); foreach (var v in e) l.Add(new Vector3(v.x, v.y, z)); l.Add(l[0]); m.Bar(l, 0.0055f, 6, ring, false); foreach (int s in new[] { -1, 1 }) m.Bar(new Vector3(x + s * w * 0.42f, y + h * 1.5f, z), new Vector3(x + s * w * 0.42f, y + h * 1.5f + 0.42f, z), 0.0012f, 3, Iron, false);
        }

        // ------------------------------------------------------------------ today: black steel and battens, glazed tiles, or white with a bench of oak

        void Bare(Sign s, Hole door, Hole o, int trade, float x0, float x1)
        {
            bool tiles = s.look == 2, oak = s.look == 3; var holes = new[] { tiles ? door : Spare(door), new Hole(o.x0 - 0.035f, o.x1 + 0.035f, 0, o.y1 + 0.035f) }; float cx = (x0 + x1) / 2, yt = 2.40f; int panes = Panes(o, 2.2f); if (!tiles) Casing(door, oak ? 0.055f : 0.035f, oak ? 0.066f : 0.070f, oak ? S("C79A62", Stuff.Wood) : Coal); var ink = new Stuff(s.ink, Stuff.Smooth, 80); var bright = Lit(Stuff.Hex("FFF1D6"), 1f); var plank = S("C79A62", Stuff.Wood);
            if (tiles)
            {
                // tiles stood on end, one over the other, each a shade of its own
                var a = new Stuff(s.a, Stuff.Smooth, 215); if (det < 3) Coat(x0, x1, 0, yt, 0.060f, a, holes); else { Coat(x0, x1, 0, yt, 0.058f, Sm("DAD7CC", 0.05f), holes); var d = new Dice(b.seed + 8); int n = Mathf.RoundToInt((x1 - x0) / 0.066f), r = Mathf.RoundToInt(yt / 0.2f); float w = (x1 - x0) / n, h = yt / r; for (int i = 0; i < n; i++) for (int j = 0; j < r; j++) { var q = new Hole(x0 + i * w + 0.003f, x0 + (i + 1) * w - 0.003f, j * h + 0.003f, (j + 1) * h - 0.003f); var tile = a.Dark(d.R(0.86f, 1.10f)); foreach (var c in Trimmed(q, holes)) m.Quad(new Vector3(c.x0, c.y0, 0.0615f), new Vector3(c.x0, c.y1, 0.0615f), new Vector3(c.x1, c.y1, 0.0615f), new Vector3(c.x1, c.y0, 0.0615f), Out, tile); } foreach (var k in holes) { foreach (float x in new[] { k.x0, k.x1 }) m.Box(x - 0.008f, x + 0.008f, 0, k.y1, 0.04f, 0.066f, Brass, 0, Mason.All); m.Box(k.x0, k.x1, k.y1 - 0.008f, k.y1 + 0.008f, 0.04f, 0.066f, Brass, 0, Mason.All); } }
                Show(o, trade, 0.16f, S("8C6F3E", Stuff.Metal), 0.035f, panes, S("EDE9DF", Stuff.Smooth, 60)); m.Box(o.x0 - 0.035f, o.x1 + 0.035f, 0, o.y0 + 0.065f, 0, 0.14f, a.Dark(0.82f), 0, Mason.L | Mason.R);
            }
            else if (oak)
            {
                Coat(x0, x1, 0, yt, 0.056f, new Stuff(s.a, Stuff.Render), holes); Show(o, trade, 0.20f, plank, 0.062f, panes, plank); m.Box(o.x0 - 0.062f, o.x1 + 0.062f, 0, o.y0 + 0.04f, 0, 0.12f, new Stuff(s.a, Stuff.Render), 0, Mason.L | Mason.R);
                // (the sill goes on into a bench to sit on in the sun)
                float yb = o.y0 + 0.055f; m.Box(o.x0 - 0.08f, o.x1 + 0.08f, yb - 0.05f, yb, 0, 0.50f, plank, det == 3 ? 0.008f : 0, Mason.All); if (det > 1) foreach (float x in new[] { o.x0 + 0.15f, o.Cx, o.x1 - 0.15f }) { m.Box(x - 0.012f, x + 0.012f, 0.05f, yb - 0.05f, 0.12f, 0.15f, Coal, 0, Mason.All); m.Bar(new Vector3(x, 0.10f, 0.14f), new Vector3(x, yb - 0.06f, 0.44f), 0.012f, 5, Coal, false); } Solid(o.x0 - 0.08f, o.x1 + 0.08f, 0, yb, 0, 0.50f);
            }
            else
            {
                Coat(x0, x1, 0, yt, det == 3 ? 0.030f : 0.055f, det == 3 ? Sm("1F2224", 0.1f) : Larch, holes); if (det == 3) { int n = Mathf.RoundToInt((x1 - x0) / 0.068f); var d = new Dice(b.seed + 9); for (int i = 0; i < n; i++) Strip(0.03f, yt, Mathf.Lerp(x0, x1, (i + 0.5f) / n), true, 0.046f, 0.030f, 0.062f, Larch.As(Stuff.Wood).Dark(d.R(0.88f, 1.08f)), holes); }
                Show(o, trade, 0.17f, Coal, 0.035f, panes, S("D9CDB8", Stuff.Wood)); m.Box(o.x0 - 0.035f, o.x1 + 0.035f, 0, o.y0 + 0.065f, 0, 0.15f, Coal, 0, Mason.L | Mason.R);
            }
            bool blind = oak || TradeAt(trade).id is "bakery" or "coffee" or "flowers" or "market" or "sweets"; var H = Letters.Of(s.hand); if (!Low)
            {
                float y0 = 2.40f, y1 = 2.84f; if (oak) { if (H != null && det > 1) { float h = H.Fit(s.name, 0.235f, x1 - x0 - 0.7f, 0.04f); H.Set(m, s.name, cx, 2.50f, h, 0.012f, 0.012f + (det == 3 ? 0.018f : 0.001f), ink, ink.Dark(0.7f), 0.04f); } }
                else
                {
                    var back = tiles ? S("F3F0E8", Stuff.Render) : Coal; m.Box(x0, x1, y0, y1, 0, 0.085f, back, det == 3 ? 0.005f : 0); if (H != null && det > 1) { bool sub = s.sub.Length > 0, lift = blind && sub; float h = H.Fit(s.name, lift ? 0.185f : sub ? 0.20f : 0.235f, x1 - x0 - 0.6f, 0.03f), y = (y0 + y1) / 2 - h * 0.48f + (lift ? 0.085f : sub ? 0.045f : 0); var face = tiles ? new Stuff(s.ink, Stuff.Metal) : ink; if (det == 3) H.Set(m, s.name, cx, y, h, 0.089f, 0.090f, bright, bright, 0.03f, 0.008f); H.Set(m, s.name, cx, y, h, 0.102f, det == 3 ? 0.120f : 0.103f, face, face.Dark(0.7f), 0.03f); if (det == 3 && s.sub.Length > 0) { var P = Letters.Of("poppins"); float k = P.Fit(s.sub, 0.062f, x1 - x0 - 0.8f, 0.10f); P.Set(m, s.sub, cx, y0 + (lift ? 0.125f : 0.055f), k, 0.085f, 0.0862f, face, face, 0.10f); } }
                }
                if (blind) Blind(o.x0 - 0.12f, o.x1 + 0.12f, 2.385f, 0.09f, 1.02f, 0.30f, new Stuff(oak ? Stuff.Hex("EFE6D3") : tiles ? Mix(s.a, Snow, 0.15f) : Stuff.Hex("3B4044"), Stuff.Cloth), White, 0, false, 0.11f); Downlight(door.Cx, 2.40f, 0.045f);
            }
            else
            {
                // a leaf of dark metal over door and window, the name standing on its edge
                float z = 0.96f; m.Box(x0, x1, 2.37f, 2.42f, 0, z, oak ? plank : Coal, det == 3 ? 0.004f : 0, Mason.All); var front = new Stuff(s.ink.r + s.ink.g + s.ink.b < 240 || oak ? s.ink : s.ink, Stuff.Smooth, 80); if (det == 3 && H != null) { float h = H.Fit(s.name, 0.27f, x1 - x0 - 0.4f, 0.03f); H.Set(m, s.name, cx, 2.42f + 0.18f * h, h, z - 0.075f, z - 0.074f, bright, bright, 0.03f, 0.006f); } Upright(s, cx, 2.42f, 0.27f, x1 - x0 - 0.4f, z - 0.070f, 0.022f, front, front.Dark(0.7f), Coal, 0.03f); Downlight(door.Cx, 2.37f, 0.48f); Downlight(o.Cx, 2.37f, 0.48f);
            }
            // what is written on the glass: the second line, small and white
            if (det == 3 && s.sub.Length > 0 && (Low || oak)) { var P = Letters.Of("poppins"); if (P != null) { var white = Sm("FBFAF4", 0.2f); float k = P.Fit(s.sub, 0.070f, o.W * 0.7f, 0.08f); P.Set(m, s.sub, o.x0 + 0.12f, o.y1 - 0.20f, k, 0, (oak ? 0.20f : tiles ? 0.16f : 0.17f) - 0.0225f, white, white, 0.08f, 0, -1); } }
            if (TradeAt(trade).id == "pharmacy" && det > 1) { float x = door.Cx < o.Cx ? x1 - 0.02f : x0 + 0.02f, y = Low ? 2.05f : 3.15f; Cross(x, y); }
        }
        /// <summary>The green cross a pharmacy hangs out, lit all round.</summary>
        void Cross(float x, float y)
        {
            m.Bar(new Vector3(x, y, 0), new Vector3(x, y, 0.30f), 0.014f, 6, Coal, false); var was = m.Here; const float r = 0.23f, t = 0.078f; var p = new[] { new Vector2(-t, -r), new Vector2(t, -r), new Vector2(t, -t), new Vector2(r, -t), new Vector2(r, t), new Vector2(t, t), new Vector2(t, r), new Vector2(-t, r), new Vector2(-t, t), new Vector2(-r, t), new Vector2(-r, -t), new Vector2(-t, -t) };
            for (int s = -1; s <= 1; s += 2) { m.Onto(new Vector3(x, y, 0.50f), new Vector3(0, 0, -s), Upw); m.Plate(p, 0, 0.045f, Sm("1D3A2C", 0.3f)); for (int k = 0; k < 2; k++) { float q = k == 0 ? 0.85f : 0.52f; var l = new List<Vector3>(); foreach (var v in p) l.Add(new Vector3(Mathf.Sign(v.x) * (Mathf.Abs(v.x) - (1 - q) * t * (Mathf.Abs(v.x) > 0.1f ? 0.8f : 0.8f)), Mathf.Sign(v.y) * (Mathf.Abs(v.y) - (1 - q) * t * 0.8f), 0.049f)); l.Add(l[0]); m.Bar(l, 0.006f, 5, Lit(Stuff.Hex("39E07F"), 1f), false); } m.Here = was; }
        }

        // ------------------------------------------------------------------ the sign over the lane

        /// <summary>The sign that hangs out over the lane, as the time made them; on it the picture of the trade.</summary>
        void Blade(float x, float y, int trade)
        {
            if (Low || det == 0) return; var s = Signed(trade); if (Old) { HangSign(x, y, trade, new Stuff(s.a, Stuff.Wood), new Stuff(s.ink, Stuff.Metal)); return; } bool diner = age == Age.Fifties && s.look == 1; var arm = age == Age.Fifties ? Chrome : age == Age.Now ? Coal : age == Age.Seventies ? S("5C4433", Stuff.Metal) : Sm("D6DADB", 0.5f); float cy = y - 0.36f, cz = 0.56f, r = age switch { Age.Now => 0.22f, Age.Nineties => 0.29f, _ => 0.28f };
            if (diner) { Arrow(x, y + 0.35f, s); return; } if (det == 1) { m.Box(x - 0.02f, x + 0.02f, cy - r, cy + r, cz - r, cz + r, new Stuff(s.a, Stuff.Smooth, 90), 0, Mason.All | Mason.Bk); return; }
            m.Box(x - 0.03f, x + 0.03f, cy - 0.10f, cy + 0.10f, 0, 0.012f, arm, 0.003f); m.Bar(new Vector3(x, cy, 0.01f), new Vector3(x, cy, cz - r + 0.01f), 0.013f, 7, arm, false); var was = m.Here; int n = det == 3 ? 28 : 14; Vector2[] shape; if (age is Age.Fifties or Age.Now) { shape = new Vector2[n]; for (int i = 0; i < n; i++) { float a = -i / (float)n * Mathf.PI * 2; shape[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); } } else shape = Rounded(0, 0, r * 2, r * 2, age == Age.Seventies ? 0.11f : 0.05f);
            Stuff board, pic; float half; switch (age) { case Age.Fifties: board = new Stuff(s.b, Stuff.Smooth, 200); pic = new Stuff(s.ink, Stuff.Smooth, 120); half = 0.022f; break; case Age.Seventies: board = Lit(s.b, 0.6f); pic = new Stuff(s.ink, Stuff.Smooth, 90); half = 0.055f; break; case Age.Nineties: { bool plain = s.look == 0; board = plain ? Lit(s.b, 0.62f) : new Stuff(s.a, Stuff.Smooth, 90); pic = plain ? Lit(s.ink, 0.45f) : new Stuff(s.ink, Stuff.Smooth, 90); half = 0.060f; break; } default: { bool white = s.look != 1; board = white ? Sm("F6F4EE", 0.35f) : new Stuff(s.a, Stuff.Smooth, 90); pic = white ? new Stuff(s.look == 0 ? Night : s.look == 2 ? s.a : s.ink, Stuff.Smooth, 60) : new Stuff(s.ink, Stuff.Smooth, 90); half = 0.012f; break; } }
            for (int e = -1; e <= 1; e += 2) { m.Onto(new Vector3(x, cy, cz), new Vector3(0, 0, -e), Upw); m.Plate(shape, 0, half, board); var ring = new List<Vector3>(); foreach (var v in shape) ring.Add(new Vector3(v.x, v.y, half)); if (age != Age.Now) m.Run(ring, Out, Mason.Cut(0.022f, 0, 0.020f, 0.008f, 0.004f, 0.008f, 0, 0), arm, false, true); Emblem(trade, r * (age is Age.Fifties or Age.Now ? 0.62f : 0.72f), half + 0.002f, pic, board); m.Here = was; }
        }
        /// <summary>What a diner puts up so that nobody drives by: an arrow with bulbs along its edge that points at the door, EAT down its side.</summary>
        void Arrow(float x, float y, in Sign s)
        {
            var red = new Stuff(s.a, Stuff.Smooth, 200); if (det == 1) { m.Box(x - 0.04f, x + 0.04f, y - 1.2f, y, 0.20f, 0.72f, red, 0, Mason.All | Mason.Bk); return; } var was = m.Here; foreach (float q in new[] { 0.18f, 0.92f }) { m.Bar(new Vector3(x, y - q, 0), new Vector3(x, y - q, 0.24f), 0.018f, 7, Chrome, false); m.Box(x - 0.04f, x + 0.04f, y - q - 0.06f, y - q + 0.06f, 0, 0.014f, Chrome, 0.003f); }
            // (from the street end: a tall board, under it the arrow's shaft bent back toward the wall)
            var H = Letters.Of("holtwood"); for (int e = -1; e <= 1; e += 2)
            {
                m.Onto(new Vector3(x, y - 0.55f, 0.48f), new Vector3(0, 0, -e), Upw); m.Plate(Rounded(0, 0, 0.48f, 1.10f, 0.10f), 0, 0.045f, red); var tail = new[] { new Vector2(-0.10f, -0.52f), new Vector2(0.10f, -0.52f), new Vector2(0.10f, -0.66f), new Vector2(0.24f, -0.66f), new Vector2(0, -0.90f), new Vector2(-0.24f, -0.66f), new Vector2(-0.10f, -0.66f) }; m.Plate(tail, 0, 0.040f, new Stuff(Stuff.Hex("F6C945"), Stuff.Smooth, 180)); var ink = Lit(s.ink, 0.8f);
                if (H != null) for (int i = 0; i < 3; i++) H.Set(m, "EAT"[i].ToString(), 0, 0.205f - i * 0.315f, 0.235f, 0.045f, 0.066f, ink, Chrome); if (det == 3) { var bulb = dark ? Sm("F3EAD0", 0.6f) : new Stuff(Stuff.Hex("FFE7B0"), Stuff.Lamp); var rim = Rounded(0, 0, 0.42f, 1.04f, 0.08f, 3); float left = 0; for (int i = 0; i < rim.Length; i++) { Vector2 a = rim[i], c = rim[(i + 1) % rim.Length]; float l = (c - a).magnitude; for (; left < l; left += 0.082f) { var p = Vector2.Lerp(a, c, left / l); m.Ball(new Vector3(p.x, p.y, 0.050f), 0.013f, bulb, 6, 4); } left -= l; } foreach (var p in new[] { new Vector2(0, -0.60f), new Vector2(0, -0.68f), new Vector2(0, -0.76f), new Vector2(-0.10f, -0.71f), new Vector2(0.10f, -0.71f) }) m.Ball(new Vector3(p.x, p.y, 0.044f), 0.013f, bulb, 6, 4); }
                m.Here = was;
            }
            spots.Add(new Spot { what = Spot.Is.Light, at = m.At(new Vector3(x, y - 0.8f, 0.75f)), c = Stuff.Hex("FFD9A0"), n = 1, yaw = Facing });
        }
    }
}
