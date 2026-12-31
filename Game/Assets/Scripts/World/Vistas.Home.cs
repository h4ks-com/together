using System;
using System.Collections.Generic;
using Together.Build;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What the gardens make room for round the home street and wherever else somebody has put something out in the open: the street with its plots, hedges and mazes,
    /// the trail from it to Valeyard Cross, and every placed thing that stands outside. It is looked over again a moment after something of it changes, and never otherwise.
    /// </summary>
    public static partial class Vistas
    {
        sealed class Yard { public StreetDoc street; public List<Vector2> trail; public readonly Dictionary<int, List<Vector3>> things = new Dictionary<int, List<Vector3>>(); public float most; }
        const float YardSq = 16f; static volatile Yard _yard; static bool _relaid, _watching; static float _yardAt = -1; static readonly List<(float x, float z, float r)> _touched = new List<(float, float, float)>();

        /// <summary>On the game's own thread: how it all stands now, copied for the others.</summary>
        static void YardLook()
        {
            var y = new Yard { street = Street.Doc, trail = StreetWalk.Last != null ? new List<Vector2>(StreetWalk.Last) : null }; var plan = Town.Town.One != null ? Town.Town.One.Plan : null;
            foreach (var kv in Placed.All)
            {
                var t = kv.Value; if (t == null || kv.Key == null || t.CameWith || kv.Key.StartsWith(HouseLayout.WildMark) || !t.gameObject.activeInHierarchy) continue; var at = t.transform.position; var p = PlanDoc.Plan(at); if (!Outdoors(p, plan)) continue;
                Vector2 lo = p, hi = p; foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) { var b = r.bounds; if (b.size.sqrMagnitude > 3600) continue; lo = Vector2.Min(lo, new Vector2(-b.max.x, -b.max.z)); hi = Vector2.Max(hi, new Vector2(-b.min.x, -b.min.z)); }
                float round = Mathf.Min((hi - lo).magnitude / 2, 24f); if (t.catalogueId != null && Together.Fireworks.FireBox.Names.ContainsKey(t.catalogueId)) round += 9f;      // (what goes up needs open sky)
                Put(y, (lo + hi) / 2, round);
            }
            if (y.street != null) foreach (var q in y.street.props) Put(y, new Vector2(q.x, q.y), q.kind != null && q.kind.StartsWith("street_tree") ? 1.8f : 0.6f); _yard = y;
        }
        static void Put(Yard y, Vector2 p, float r) { int k = Sq2(KeyOf(p.x, YardSq), KeyOf(p.y, YardSq)); if (!y.things.TryGetValue(k, out var l)) y.things[k] = l = new List<Vector3>(); l.Add(new Vector3(p.x, p.y, r)); y.most = Mathf.Max(y.most, r); }
        static bool Outdoors(Vector2 p, TownPlan plan) => BigLand.Own(-p.x, -p.y) > 0.5f && !(p.x > StreetDoc.Home.x0 && p.x < StreetDoc.Home.x1 && p.y > StreetDoc.Home.y0 && p.y < StreetDoc.Home.y1) && Street.PlotAt(p) == null && (plan == null || plan.At(p) == null);

        /// <summary>Is there this much room round a spot (the map's), as far as the street and what people put down goes? Any thread may ask.</summary>
        static bool YardFree(Vector2 p, float room)
        {
            var y = _yard; if (y == null) return !TownGreen.OnHome(p);
            if (y.things.Count > 0) { float far = y.most + room; for (int j = KeyOf(p.y - far, YardSq); j <= KeyOf(p.y + far, YardSq); j++) for (int i = KeyOf(p.x - far, YardSq); i <= KeyOf(p.x + far, YardSq); i++) if (y.things.TryGetValue(Sq2(i, j), out var l)) foreach (var q in l) { float a = q.x - p.x, b = q.y - p.y, m = q.z + room; if (m > 0 && a * a + b * b < m * m) return false; } }
            if (!TownGreen.OnHome(p, 6)) return true; var h = StreetDoc.Home; float edge = room + 0.6f; if (p.x > h.x0 - edge && p.x < h.x1 + edge && p.y > h.y0 - edge && p.y < h.y1 + edge) return false;
            if (y.trail != null) for (int i = 0; i + 1 < y.trail.Count; i++) if (Beside(p, y.trail[i], y.trail[i + 1], 1.35f + room)) return false;
            var s = y.street; if (s == null) return true; if (s.Field(p) < StreetDoc.Walk + 0.3f + room) return false; foreach (var q in s.plots) if (q.Contains(p, edge)) return false; if (s.hedges == null || s.hedges.Empty) return true; foreach (var q in s.hedges.mazes) if (q.Contains(p, edge + 1f)) return false;
            float r = Mathf.Max(0.1f, room + 0.4f); int n = Mathf.CeilToInt(r / HedgeDoc.Unit), ci = Mathf.RoundToInt(p.x / HedgeDoc.Unit), cj = Mathf.RoundToInt(p.y / HedgeDoc.Unit); for (int j = cj - n; j <= cj + n; j++) for (int i = ci - n; i <= ci + n; i++) if (s.hedges.Has(0, i, j) || s.hedges.Has(1, i, j)) return false; return true;
        }

        static void YardWatch()
        {
            if (_watching) return; _watching = true; Street.Changed += () => { _relaid = true; _touched.Add((-25, 20, 260)); _yardAt = Time.unscaledTime + 0.7f; };
            HouseLayout.Applied += s =>
            {
                if (s == null || s.key == null || s.key.StartsWith(HouseLayout.WildMark)) return; var town = Town.Town.One; var p = PlanDoc.Plan(s.pos); bool known = false; var y = _yard; if (y != null && y.things.Count > 0) known = !Clear(y, p);
                bool was = _moved.Contains(s.key), now = s.present && (known || Outdoors(p, town != null ? town.Plan : null)); if (!was && !now) return; if (now) _moved.Add(s.key); else _moved.Remove(s.key); _touched.Add((s.pos.x, s.pos.z, 12)); _yardAt = Time.unscaledTime + 0.7f;
            };
            foreach (var kv in Placed.All) if (kv.Value != null && kv.Key != null && Outdoors(PlanDoc.Plan(kv.Value.transform.position), Town.Town.One != null ? Town.Town.One.Plan : null)) _moved.Add(kv.Key);
        }
        static readonly HashSet<string> _moved = new HashSet<string>();      // (what stands outside: taken indoors, its old place is free again)
        static bool Clear(Yard y, Vector2 p) { if (y.things.TryGetValue(Sq2(KeyOf(p.x, YardSq), KeyOf(p.y, YardSq)), out var l)) foreach (var q in l) if ((new Vector2(q.x, q.y) - p).sqrMagnitude < 1) return false; return true; }
        /// <summary>Has something changed a moment ago? Then room is made for it.</summary>
        static void YardMind()
        {
            if (_yardAt < 0 || Time.unscaledTime < _yardAt) return; _yardAt = -1; using (Hitches.Took("room in the gardens")) { YardLook(); CityEdited(); }
            foreach (var (x, z, r) in _touched) { Meadow.Again(x, z, r); if (Plots.One != null) Plots.One.Sown(x, z, r); } _touched.Clear();
        }
    }
}
