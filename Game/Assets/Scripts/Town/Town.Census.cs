using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Town
{
    /// <summary>For the view test (Town/ViewTest.cs): how each building is drawn from an eye, by distance.</summary>
    public partial class Town
    {
        public static readonly float[] Bands = { 130, 300, 560, 1000, 2000, 1e6f };
        public static int Band(float d) { for (int i = 0; i < Bands.Length; i++) if (d < Bands[i]) return i; return Bands.Length - 1; }
        public static string BandName(int i) => (i == 0 ? "0" : Bands[i - 1].ToString("0")) + "-" + (Bands[i] > 1e5f ? "on" : Bands[i].ToString("0")) + " m";

        public string Census(Vector3 eye)
        {
            var n = new SortedDictionary<int, Dictionary<string, int>>();
            foreach (var h in _list)
            {
                float d = Distance(h, eye); int band = Band(d);
                var m = h.mf != null ? h.mf.sharedMesh : null; bool on = h.mr != null && h.mr.enabled && m != null; string how;
                if (h.lod != null) how = !on ? "block" : m == h.lod[3] ? "full" : m == h.lod[2] ? "good" : m == h.lod[1] ? "plain" : m == h.lod[0] ? "plainest" : "other";
                else how = !on ? "far shape" : m == h.near ? "near" : m == h.mid ? "mid" : "other";
                if (!n.TryGetValue(band, out var c)) n[band] = c = new Dictionary<string, int>();
                c[how] = c.TryGetValue(how, out var k) ? k + 1 : 1;
            }
            return string.Join(" | ", n.Select(b => BandName(b.Key) + ": " + string.Join(", ", b.Value.OrderByDescending(v => v.Value).Select(v => v.Key + " " + v.Value))));
        }

        /// <summary>What the island holds, for the regression count (nothing may go missing).</summary>
        public string Holds()
        {
            var s = Plan.buildings.GroupBy(b => b.style.ToString()).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}");
            return $"{Plan.buildings.Count} buildings ({string.Join(", ", s)}); {Plan.props.Count} things in {Plan.props.Select(p => p.kind).Distinct().Count()} kinds";
        }
    }
}
