using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Player;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The board at the shore end of a sea ferry's pier: a clock that goes, and under it, written by the harbor's own hand,
    /// when the next ferries come and where they go. It is read off the ferries themselves (Round.Until), so it is never
    /// wrong, also when somebody has taken the wheel. Model: ferry_board.
    /// </summary>
    public sealed class FerryBoard : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<FerryBoard> All = new List<FerryBoard>();
        public SeaLines.Pier pier; public SeaLines.Line line; (Transform h, Transform m) _hands; readonly TextMesh[] _rows = new TextMesh[6]; float _next; const float Wide = 0.98f;

        public static FerryBoard Make(SeaLines.Pier p, SeaLines.Line l, Transform under)
        {
            if (!Standing.Has("ferry_board") || !Spot(p, out var at, out bool planks)) return null; var go = new GameObject("Ferry board: " + p.stop); go.transform.SetParent(under, false); var faces = new Vector3(p.toShore.x, 0, p.toShore.y); go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(faces, Vector3.up));
            var m = Standing.Put("ferry_board", go.transform, 0.10f, 0.004f); if (m == null) { Destroy(go); return null; } var q = go.AddComponent<FerryBoard>(); q.pier = p; q.line = l; All.Add(q);
            Transform clock = null, text = null; foreach (var t in m.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("at_clock")) clock ??= t; else if (t.name.EndsWith("at_text")) text ??= t;
            if (clock != null) q._hands = DeepSigns.Hands(clock, faces, 0.165f);
            if (text != null) for (int i = 0; i < q._rows.Length; i++) { var row = new GameObject("row " + i).transform; row.SetParent(go.transform, false); row.position = text.position + Vector3.up * (0.235f - i * 0.094f); q._rows[i] = DeepSigns.Words(row, faces, i == 0 ? 0.080f : 0.064f, i == 0 ? new Color(0.62f, 0.20f, 0.17f) : new Color(0.17f, 0.24f, 0.33f)); }
            return q;
        }
        /// <summary>Beside the way onto the pier, on firm level ground; where there is none, on the pier's own planks.</summary>
        static bool Spot(SeaLines.Pier p, out Vector3 at, out bool planks)
        {
            planks = false; var u = p.toShore; var a = new Vector2(u.y, -u.x); float G(Vector2 q) => Ground.Field != null ? Ground.Field.At(q.x, q.y) : BigLand.At(q.x, q.y);
            for (float along = 0.6f; along < 6f; along += 0.6f) for (float off = 2.3f; off < 4.4f; off += 0.5f) foreach (float side in new[] { 1f, -1f })
            {
                var q = p.foot + u * along + a * (side * off); float lo = 1e9f, hi = -1e9f; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { float h = G(q + a * (i * 0.75f) + u * (j * 0.4f)); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
                if (lo < TownPlan.Sea + 0.35f || hi - lo > 0.3f || Mathf.Abs(lo - TownPlan.Street) > 1.8f || BigLand.There && BigLand.Own(q.x, q.y) < 0.3f && BigLand.RoadOut(q.x, q.y) < 0.9f) continue; at = new Vector3(q.x, lo, q.y); return true;
            }
            planks = true; var e = p.head + a * (SeaLines.HeadWide / 2 - 0.95f) + u * (SeaLines.HeadDeep / 2 - 0.35f); at = new Vector3(e.x, TownPlan.Street, e.y); return true;
        }
        void OnDestroy() => All.Remove(this);

        /// <summary>The next ferries here: in how many seconds, and what they call at from here.</summary>
        public List<(float secs, string to)> Next()
        {
            var l = new List<(float, string)>(); foreach (var r in Round.All)
            {
                if (r == null || r.route != line.route) continue; var stops = r.route.stops; for (int i = 0; i < stops.Count; i++)
                {
                    // (a stop comes round twice, out and back: the places after it, up to where the ferry turns or is back here)
                    if (stops[i].name != pier.stop) continue; var to = new List<string>(); for (int k = 1; k < stops.Count; k++) { string n = stops[(i + k) % stops.Count].name; if (n == pier.stop || to.Contains(n)) break; to.Add(n); } if (to.Count > 0) l.Add((r.Until(i), string.Join(", ", to)));
                }
            }
            return l.OrderBy(q => q.Item1).ToList();
        }
        static string When(float s) => s < 20f ? "at the pier" : s < 90f ? "in a minute" : $"in {Mathf.RoundToInt(s / 60f)} minutes";
        /// <summary>What stands on it, row by row.</summary>
        public List<string> Rows() { var o = new List<string> { char.ToUpperInvariant(line.name[0]) + line.name.Substring(1) }; foreach (var (s, to) in Next().Take(4)) o.Add($"{When(s)}:  {to}"); return o; }

        void Update()
        {
            using var tookHere = Hitches.Took("places");
            if (Time.unscaledTime < _next) return; bool near = (transform.position - Fly.Drone.Eye).sqrMagnitude < 60f * 60f; _next = Time.unscaledTime + (near ? 1f : 2.5f); if (!near) return;
            if (_hands.h != null) { var now = DateTime.Now; float m = now.Minute + now.Second / 60f, u = (now.Hour % 12) + m / 60f; _hands.h.localRotation = Quaternion.Euler(0, 0, u * 30f); _hands.m.localRotation = Quaternion.Euler(0, 0, m * 6f); }
            var rows = Rows(); for (int i = 0; i < _rows.Length; i++) DeepSigns.Set(_rows[i], i < rows.Count ? rows[i] : "", Wide);
        }
        public string Word(FirstPersonController me) => "read";
        public void Use(FirstPersonController by) { var rows = Rows(); string said = rows.Count > 1 ? string.Join("; ", rows.Skip(1).Select(r => r.Replace(":  ", ", to "))) + "." : "No ferry calls here today."; by.LastUseSaid = said; if (!by.aiDriven) UI.Toasts.Tell("ring", rows[0] + ", " + pier.stop, char.ToUpperInvariant(said[0]) + said.Substring(1), "ferryboard", 8f); }
    }
}
