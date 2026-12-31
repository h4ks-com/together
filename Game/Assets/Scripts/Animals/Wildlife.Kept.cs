using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// The animals people keep: sheep in their closes with their lambs, cows, a donkey, pigs, hens about a hen house, the geese on the
    /// green, a cat on a doorstep, a farm's dog. Which of them live where is laid down with each town of the big land
    /// (Resources/World/towns/&lt;town&gt;_stock.json, made by Art/world/towns/stock.py): every lot has ground of its own and never leaves it.
    ///
    /// They are used to people. They step aside, but nobody has to win their trust to stroke one; fed by hand often enough, one of them
    /// knows you for life and comes to the fence, and it stays where it lives: it has people of its own. A herd grazes its way about
    /// together, lies down at noon and at night; the young keep near their mother and play; hens go up into their house at dusk and come
    /// down out of it in the morning.
    /// </summary>
    public partial class Wildlife
    {
        public sealed class Lot
        {
            public string id, town; public Species sp, young, cock; public int n, youngs, cocks; public Vector2 at; public Vector2[][] rings; public (Vector2 a, Vector2 b)[] edges; public Vector2? house; public Rect box;
            /// <summary>It is here now (its animals are about, or in their house); where the herd is grazing; when it moves on.</summary>
            public bool up, coming; public Vector2 mid; public float on; public int next, missed; public int All => n + cocks + (young != null ? youngs : 0);
            /// <summary>How far apart they keep.</summary>
            public float Spread => sp.id == "cow" ? 9f : sp.id == "sheep" ? 5f : sp.id == "goose" ? 4f : sp.id == "pig" ? 4f : sp.id == "hen" ? 2.6f : 30f;
            public bool Has(Vector2 p)
            {
                if (!box.Contains(p)) return false; bool i = false; if (_trunks != null) foreach (var (c, w) in _trunks) if ((p - c).sqrMagnitude < w * w) return false;
                foreach (var (e, f) in edges) if (e.y > p.y != f.y > p.y && p.x < (f.x - e.x) * (p.y - e.y) / (f.y - e.y) + e.x) i = !i;      // (what stands in the middle of it is cut out of it: its own edges count the same)
                return i;
            }
            // the big land's own trees and stones that grow in it: they are no part of its ground
            (Vector2 c, float r)[] _trunks;
            /// <summary>Learns which trees grow in it (once the land knows them itself).</summary>
            public void Woods()
            {
                if (_trunks != null || !Flora.Ready) return; var l = new List<(Vector2, float)>();
                foreach (var (it, s) in Flora.Near(new Vector3(box.center.x, 0, box.center.y), box.size.magnitude / 2 + 3f))
                {
                    if (s.small && !s.rock) continue; var c = new Vector2(it.at.x, it.at.z); float r = (s.rock ? s.wide * 0.5f : Mathf.Max(0.2f, s.trunk)) * it.Size(s) + 0.6f;
                    if (c.x > box.xMin - r && c.x < box.xMax + r && c.y > box.yMin - r && c.y < box.yMax + r) l.Add((c, r));
                }
                _trunks = l.ToArray(); if (l.Count > 0) _in = null;
            }
            /// <summary>The spot of its ground nearest to this one (itself, if it is on it).</summary>
            public Vector2 Nearest(Vector2 p)
            {
                if (Has(p)) return p; var best = at; float d = float.MaxValue;
                if (_trunks != null) foreach (var (c, r) in _trunks) { var e = p - c; if (e.sqrMagnitude >= r * r) continue; var q = c + (e.sqrMagnitude < 1e-4f ? Vector2.up : e.normalized) * (r + 0.05f); if (Has(q)) return q; }
                foreach (var (q, f) in edges) { var e = f - q; var c = q + e * Mathf.Clamp01(Vector2.Dot(p - q, e) / Mathf.Max(1e-5f, e.sqrMagnitude)); float w = (c - p).sqrMagnitude; if (w < d) { d = w; best = c; } }
                for (int i = 0; i < 8; i++) { var q = best + Turned(Mathf.Atan2(best.x - p.x, best.y - p.y) * Mathf.Rad2Deg + (i + 1) / 2 * 45f * ((i & 1) == 0 ? 1 : -1)) * 0.15f; if (Has(q)) return q; }
                return Vector2.MoveTowards(best, at, 0.15f);
            }
            // the ground as one walks it: its corners, each a little way in, and which of them can be seen from which
            Vector2[] _in; bool[,] _see;
            static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d) { float S(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x); return S(a, b, c) > 0 != S(a, b, d) > 0 && S(c, d, a) > 0 != S(c, d, b) > 0; }
            /// <summary>Straight there without leaving its ground.</summary>
            public bool Clear(Vector2 a, Vector2 b)
            {
                foreach (var (e, f) in edges) if (Cross(a, b, e, f)) return false; if (_trunks == null) return true; var way = b - a; float l = Mathf.Max(1e-5f, way.sqrMagnitude);
                foreach (var (c, r) in _trunks) { var q = a + way * Mathf.Clamp01(Vector2.Dot(c - a, way) / l); if ((q - c).sqrMagnitude < r * r * 0.8f) return false; } return true;
            }
            /// <summary>Where to go first, on the way from one spot of its ground to another: straight there, or by the corners between.</summary>
            public Vector2 First(Vector2 from, Vector2 to)
            {
                if (Clear(from, to)) return to;
                if (_in == null)
                {
                    var ins = new List<Vector2>();
                    foreach (var ring in rings)
                    {
                        int n = ring.Length;
                        for (int i = 0; i < n; i++) { var p = ring[i]; var side = ((ring[(i + n - 1) % n] - p).normalized + (ring[(i + 1) % n] - p).normalized); if (side.sqrMagnitude < 1e-4f) { var e = (ring[(i + 1) % n] - p).normalized; side = new Vector2(-e.y, e.x); } side = side.normalized * 0.22f; if (Has(p + side)) ins.Add(p + side); else if (Has(p - side)) ins.Add(p - side); }
                    }
                    if (_trunks != null) foreach (var (c, r) in _trunks) for (int i = 0; i < 6; i++) { var p = c + Turned(i * 60f) * (r * 1.12f + 0.05f); if (Has(p)) ins.Add(p); }
                    _in = ins.ToArray(); _see = new bool[_in.Length, _in.Length]; for (int i = 0; i < _in.Length; i++) for (int j = 0; j < i; j++) _see[i, j] = _see[j, i] = Clear(_in[i], _in[j]);
                }
                // (from where it is going back to where it stands: the first corner is the last one found)
                int m = _in.Length; var far = new float[m]; var done = new bool[m]; for (int i = 0; i < m; i++) far[i] = Clear(_in[i], to) ? (_in[i] - to).magnitude : float.MaxValue;
                for (int k = 0; k < m; k++)
                {
                    int b = -1; for (int i = 0; i < m; i++) if (!done[i] && far[i] < float.MaxValue && (b < 0 || far[i] < far[b])) b = i; if (b < 0) break; done[b] = true;
                    for (int i = 0; i < m; i++) if (!done[i] && _see[b, i]) far[i] = Mathf.Min(far[i], far[b] + (_in[i] - _in[b]).magnitude);
                }
                int first = -1; float best = float.MaxValue; for (int i = 0; i < m; i++) { if (far[i] == float.MaxValue || (_in[i] - from).sqrMagnitude < 0.04f || !Clear(from, _in[i])) continue; float d = far[i] + (_in[i] - from).magnitude; if (d < best) { best = d; first = i; } }
                return first < 0 ? to : _in[first];
            }
            /// <summary>Somewhere on its ground within so far of a spot.</summary>
            public Vector2 Pick(Vector2 about, float r) { for (int i = 0; i < 14; i++) { var p = about + UnityEngine.Random.insideUnitCircle * r; if (Has(p)) return p; } return Nearest(about + UnityEngine.Random.insideUnitCircle * r); }
        }
        static List<Lot> _lots;
        /// <summary>Every lot of kept animals there is.</summary>
        public static IReadOnlyList<Lot> Lots
        {
            get
            {
                if (_lots != null) return _lots; if (!BigLand.There || TownLays.All.Length == 0) return Array.Empty<Lot>(); _lots = new List<Lot>();
                foreach (var l in TownLays.All)
                {
                    var t = Resources.Load<TextAsset>(l.file + "_stock"); if (t == null) continue; int k = 0;
                    try
                    {
                        foreach (var j in JArray.Parse(t.text))
                        {
                            var sp = Species.Get((string)j["sp"]); if (sp == null) { Debug.LogWarning("[Animals] no such kind to keep: " + j["sp"]); continue; }
                            var o = new Lot { id = "kept:" + l.name + ":" + k++, town = l.name, sp = sp, n = (int)j["n"], at = l.at + new Vector2((float)j["at"][0], (float)j["at"][1]) }; o.rings = new[] { j["ring"] }.Concat(j["holes"] is JArray hs ? (IEnumerable<JToken>)hs : Array.Empty<JToken>()).Select(q => { var r = q.Select(v => (float)v).ToArray(); var c = new Vector2[r.Length / 2]; for (int i = 0; i < c.Length; i++) c[i] = l.at + new Vector2(r[2 * i], r[2 * i + 1]); return c; }).ToArray(); o.edges = o.rings.SelectMany(q => q.Select((p, i) => (q[(i + q.Length - 1) % q.Length], p))).ToArray();
                            if (j["young"] is JArray y) { o.young = Species.Get((string)y[0]); o.youngs = (int)y[1]; } if (j["cock"] != null) { o.cock = Species.Get("rooster"); o.cocks = (int)j["cock"]; } if (j["home"] is JArray h) o.house = l.at + new Vector2((float)h[0], (float)h[1]);
                            Vector2 a = o.rings[0][0], b = a; foreach (var p in o.rings[0]) { a = Vector2.Min(a, p); b = Vector2.Max(b, p); } o.box = Rect.MinMaxRect(a.x, a.y, b.x, b.y); _lots.Add(o);
                        }
                    }
                    catch (Exception e) { Debug.LogWarning("[Animals] couldn't read what " + l.name + " keeps: " + e.Message); }
                }
                if (_lots.Count > 0) Debug.Log($"[Animals] {_lots.Count} lots of kept animals, {_lots.Sum(q => q.n + q.youngs + q.cocks)} in all"); return _lots;
            }
        }

        static Vector3 High(Vector2 p) { float y = Ground.Height(PlanDoc.Plan(new Vector3(p.x, 0, p.y))); return new Vector3(p.x, float.IsNaN(y) ? 0 : y, p.y); }
        static Vector2 Flat2(Vector3 p) => new Vector2(p.x, p.z);

        /// <summary>The lots somebody comes near are brought, once the ground there is firm; those everybody has left are gone (Cells takes the animals).</summary>
        void Stock()
        {
            foreach (var o in Lots)
            {
                o.Woods(); bool near = false, far = true; foreach (var p in _people) { float d = (Flat2(p.at) - o.at).sqrMagnitude; if (d > Far * Far) continue; float up = p.at.y - High(o.at).y; d += up * up; near |= d < Near * Near; far &= d > Far * Far; }
                if (o.up)
                {
                    if (far) { foreach (var w in _wild.Values.Where(w => w.kept == o).ToList()) Remove(w); o.up = false; o.next = 0; continue; }
                    // (in the morning the hens come down out of their house, one after another, the chicks behind the first)
                    if (!o.coming && o.next < o.All && !(Dark && o.house.HasValue && o.sp.bird)) { if (o.next < o.n + o.cocks) Bring(o, o.house); else while (o.next < o.All && Bring(o, o.house)) { } }
                    continue;
                }
                if (!near || o.coming) continue; var mid = High(o.at); if (!Ground.Firm(mid)) { Ground.Need(mid, 1f); continue; }
                o.up = true; o.mid = o.at; o.on = 0; o.next = 0; if (Dark && o.house.HasValue && o.sp.bird) continue;      // (they are asleep in their house)
                o.coming = true; _arriving.Enqueue(Come(o));
            }
        }
        /// <summary>All of a lot, one after another.</summary>
        IEnumerator<bool> Come(Lot o)
        {
            while (o.up && o.next < o.All) { var (sp, id) = Due(o); if (sp != null) while (!StreetBuilder.Here(Model(sp, id))) yield return false; if (!Bring(o, null)) break; yield return true; }
            o.coming = false; if (Testing) Debug.Log($"[Animals] {o.id}: {_wild.Values.Count(w => w.kept == o)} of {o.All} came ({o.sp.id})");
        }
        /// <summary>Who of a lot comes next, and its name: first those it is named for, then the roosters, then the young.</summary>
        static (Species sp, string id) Due(Lot o)
        {
            int k = o.next; bool cock = k >= o.n && k < o.n + o.cocks, little = k >= o.n + o.cocks; return (little ? o.young : cock ? o.cock : o.sp, o.id + ":" + (little ? "y" + (k - o.n - o.cocks) : cock ? "c" + (k - o.n) : k.ToString()));
        }

        /// <summary>The next of a lot: first those it is named for, then a rooster, then the young, each to one of the mothers.</summary>
        bool Bring(Lot o, Vector2? from)
        {
            int k = o.next; bool little = k >= o.n + o.cocks; var (sp, id) = Due(o); if (sp == null) { o.next++; return true; } Wild m = null; int nth = k - o.n - o.cocks;
            if (little)
            {
                // (a hen or a sow has them all; ewes and cows one or two each)
                var mothers = _wild.Values.Where(w => w.kept == o && w.sp == o.sp).OrderBy(w => w.id, StringComparer.Ordinal).ToList(); if (mothers.Count == 0) { o.next++; return true; } m = o.sp.id == "hen" || o.sp.id == "pig" ? mothers[0] : mothers[nth % mothers.Count];
            }
            var rnd = new System.Random(Hash(o.id + "/" + k)); Vector3 at = default; bool ok = false; var mid = m != null ? Flat2(m.pos) : from ?? o.at; float r = m != null ? m.sp.body + sp.body + 0.4f : from.HasValue ? 0.35f : Mathf.Min(o.Spread, 8f);
            for (int i = 0; i < 20 && !ok; i++) { var p = mid + new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 2f * r; ok = (from.HasValue || o.Has(p)) && Spot(High(p), out at); }
            if (!ok && !Spot(High(o.at), out at)) { if (++o.missed % 40 == 0) { Debug.LogWarning($"[Animals] {o.id}: nowhere to stand for number {k} ({sp.id})"); o.next++; return true; } return false; } var w = Add(sp, id, id, at, (float)rnd.NextDouble() * 360f); o.next++; if (w == null) return true; w.kept = o;
            if (m != null) { w.mother = m.handle; w.line = m.brood++; } if (from.HasValue && m == null) Go(w, o.Pick(from.Value, 3f)); return true;
        }

        /// <summary>A spot kept to the ground a kept one has (a wild one goes where it likes).</summary>
        static Vector3 Keep(Wild w, Vector3 to) { if (w.kept == null) return to; var p = w.kept.Nearest(Flat2(to)); return new Vector3(p.x, to.y, p.y); }

        void Go(Wild w, Vector2 to, bool run = false)
        {
            var o = w.kept; w.then = null; if (o != null) { var here = Flat2(w.pos); var first = o.First(here, to); if (first != to) { w.then = to; to = first; } }
            if (!Landing(w.sp, High(to), out var at)) { w.until = Time.time + 0.7f; w.state = Creature.Idle; w.then = null; return; }
            w.target = at; w.hasTarget = true; w.run = run; w.state = run ? Creature.Run : Creature.Walk; w.until = Time.time + 1f + UnityEngine.Random.value * 2f;
        }
        static float Some(float a, float b) => a + (b - a) * UnityEngine.Random.value;
        static void Be(Wild w, byte state, float a, float b) { w.state = state; w.until = Time.time + Some(a, b); }

        /// <summary>What a kept one does with its time when nobody and nothing calls it.</summary>
        void Bide(Wild w)
        {
            var o = w.kept; var sp = w.sp; w.look = null; if (w.hasTarget || Time.time < w.until) return; var here = Flat2(w.pos); float roll = UnityEngine.Random.value;
            if (Dark)
            {
                if (o.house.HasValue && sp.bird)
                {
                    // to bed: up the ramp and in at the little door
                    if ((here - o.house.Value).sqrMagnitude < 0.45f * 0.45f || w.viaTries > 3) { foreach (var y in _wild.Values.Where(q => q.mother == w.handle).ToList()) Remove(y); Remove(w); if (!_wild.Values.Any(q => q.kept == o)) o.next = 0; return; }
                    Go(w, o.house.Value); return;
                }
                if (!sp.cat && !sp.dog) { if (roll < 0.95f) Be(w, Creature.Sleep, 12, 30); else Be(w, Creature.Idle, 2, 5); return; }
            }
            if (Time.time > o.on) { bool first = o.on == 0; o.on = Time.time + Some(45, 110); if (!first) o.mid = o.Pick(o.mid, 14f); }
            float noon = Mathf.Clamp01(1f - Mathf.Abs(NpcClock.NowMin - 780) / 90f);      // (the heat of the day: everything lies down that can)
            switch (sp.id)
            {
                case "sheep": case "cow": case "donkey":
                    if (roll < 0.62f - 0.35f * noon) { Be(w, Creature.Eat, 5, 13); return; }
                    if (roll < 0.74f - 0.3f * noon) { Be(w, Creature.Idle, 2, 6); return; }
                    if (roll < 0.78f + 0.12f * noon) { Be(w, Creature.Sleep, 18, 45); return; }
                    Go(w, (here - o.mid).magnitude > o.Spread ? o.Pick(o.mid, o.Spread) : o.Pick(here + Turned(w.yaw) * 1.2f, 1.6f)); return;
                case "pig":
                    if (roll < 0.45f) { Be(w, Creature.Eat, 3, 9); return; } if (roll < 0.55f) { Be(w, Creature.Idle, 1.5f, 4); return; } if (roll < 0.7f + 0.15f * noon) { Be(w, Creature.Sleep, 25, 60); return; } Go(w, o.Pick(o.mid, o.Spread)); return;
                case "hen": case "rooster":
                    if (roll < 0.46f) { Be(w, Creature.Eat, 0.8f, 2.6f); return; } if (roll < 0.62f) { Be(w, Creature.Idle, 0.8f, sp.id == "rooster" ? 5f : 2.2f); return; } if (roll < 0.65f) { Be(w, Creature.Sleep, 8, 20); return; }      // (settled in the dust)
                    Go(w, (here - o.mid).magnitude > o.Spread ? o.Pick(o.mid, o.Spread) : o.Pick(here, 1.8f)); return;
                case "goose":
                    if (roll < 0.5f) { Be(w, Creature.Eat, 2, 7); return; } if (roll < 0.68f) { Be(w, Creature.Idle, 2, 6); return; } if (roll < 0.74f) { Be(w, Creature.Sleep, 12, 30); return; } Go(w, (here - o.mid).magnitude > o.Spread ? o.Pick(o.mid, o.Spread) : o.Pick(here, 2.5f)); return;
                default:      // a dog, a cat: they sit and watch who goes by, sleep in the sun, go round to see
                    if (roll < 0.34f) { Be(w, Creature.Sit, 10, 30); return; } if (roll < (sp.cat ? 0.66f : 0.54f)) { Be(w, Creature.Sleep, 25, 80); return; } if (roll < 0.72f) { Be(w, Creature.Idle, 2, 6); return; } Go(w, o.Pick(o.at, 40f)); return;
            }
        }
        static Vector2 Turned(float yaw) { float a = yaw * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); }

        /// <summary>A young one that is kept: near its mother, lying when she lies, and now and then off at a run for the joy of it.</summary>
        void Young(Wild w)
        {
            var m = Find(w.mother); if (m == null) { Remove(w); return; }
            var o = w.kept; w.look = null; Vector2 here = Flat2(w.pos), hers = Flat2(m.pos); float d = (here - hers).magnitude, by = m.sp.body + w.sp.body, near = w.sp.bird ? 0.55f : by + 0.9f;
            if (d > 25f) { w.pos = m.pos; w.hasTarget = false; return; }
            if (m.run && d > near) { Go(w, o.Nearest(hers), true); return; }
            if (d > near * (w.sp.bird ? 1.7f : 2.6f)) { if (!w.hasTarget || (Flat2(w.target) - hers).magnitude > near) Go(w, o.Pick(hers, near * 0.8f), d > near * 3.5f || w.sp.bird && d > 1.2f); return; }
            if (w.hasTarget || Time.time < w.until) return; float roll = UnityEngine.Random.value;
            if (m.state == Creature.Sleep) { if (roll < 0.8f) Be(w, Creature.Sleep, 6, 16); else Be(w, Creature.Idle, 1, 3); return; }
            if (roll < 0.34f) { Be(w, Creature.Eat, 1, w.sp.bird ? 2 : 5); return; } if (roll < 0.5f) { Be(w, Creature.Idle, 0.8f, 3); return; }
            if (!w.sp.bird && roll > 0.86f) { Go(w, o.Pick(hers, near * 2.2f), true); return; }
            Go(w, o.Pick(hers, near));
        }

        /// <summary>What stroking one of the kept does, for somebody it doesn't know yet.</summary>
        static string Patted(Species sp) => sp.id switch
        {
            "sheep" => "The sheep stands and lets you. Your hand goes in up to the wrist.", "cow" => "The cow breathes out warm on your sleeve and leans a little.", "donkey" => "The donkey puts its long ears back, thinks about it, and shoves its forehead against you.",
            "pig" => "The pig grunts and lies half over so you can reach its belly.", "hen" => "The hen squats down, shakes her feathers out and allows it.", "rooster" => "The rooster stands very tall and pretends it was his idea.",
            "goose" => "The goose looks at your hand, then at you, and decides not to make anything of it.", "sheepdog" => "The sheepdog leans its whole weight on your leg, one eye on its sheep.", "cat" => "The cat goes round your ankles once.", _ => $"The {sp.name} is glad of the company.",
        };
    }
}
