using System.Collections.Generic;
using System.Linq;
using Together.Fly;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The boards on the platforms in the open that say which trains come next: when, which train and where it goes, from which platform. A board stands
    /// on every platform of every station of the railway where there is room for it, written on both faces; at Valeyard Cross the underground's trains
    /// are on them too. Written anew every second, only where somebody is near enough to read.
    /// </summary>
    public sealed class RailTimes : MonoBehaviour
    {
        sealed class Board { public Transform at; public TextMesh[] head = new TextMesh[2]; public TextMesh[,] line = new TextMesh[2, 4], time = new TextMesh[2, 4]; public string only; public string said; public float wide; }
        readonly List<Board> _boards = new List<Board>(); string _name; bool _great; float _next;
        public int Count => _boards.Count;
        /// <summary>What the board nearest a spot says (for a test).</summary>
        public string Said(Vector3 near) { var b = _boards.OrderBy(q => (q.at.position - near).sqrMagnitude).FirstOrDefault(); return b?.said; }

        /// <summary>One train that will call here.</summary>
        public struct Call { public Round train; public int stop; public float secs; public string platform, toward; }
        /// <summary>The next trains at a station of the railway, soonest first (the underground's too, where it comes up beside it).</summary>
        public static List<Call> Next(string station, int most = 8)
        {
            var l = new List<Call>(); var rt = RailTrack.One; if (rt != null) foreach (var r in rt.trains) Add(r); if (DeepRoad.One != null && Deep.OpenStations.Any(s => s.name == station)) foreach (var r in DeepRoad.One.trains) Add(r);
            void Add(Round r)
            {
                for (int i = 0; i < r.route.stops.Count; i++)
                {
                    if (r.route.stops[i].name != station) continue; float secs = r.Until(i); l.Add(new Call { train = r, stop = i, secs = secs, platform = Platform(r, station), toward = Toward(r.route, i) });
                    // (a train that goes round comes again, and on a short circle that is worth saying)
                    if (r.Rail) l.Add(new Call { train = r, stop = i, secs = secs + (float)r.route.Period, platform = Platform(r, station), toward = Toward(r.route, i) });
                }
            }
            return l.OrderBy(c => c.secs).Take(most).ToList();
        }
        static string Platform(Round r, string station) { bool great = Rail.Loops.Any(l => l.stops.Any(s => s.great && s.name == station)); return !great ? (r.Steam ? "2" : "1") : r.Under ? "1" : r.Steam ? "3" : "2"; }
        static string Toward(TownRoute r, int stop) { var l = new List<string>(); string here = r.stops[stop].name; for (int k = 1; k < r.stops.Count && l.Count < 2; k++) { string n = r.stops[(stop + k) % r.stops.Count].name; if (n != here && !l.Contains(n)) l.Add(n); } return string.Join(", ", l); }
        static string Name(Round r) => r.Under ? "Underground" : r.route.name;

        public static void Put(GameObject station, string name, bool great)
        {
            var me = station.AddComponent<RailTimes>(); me._name = name; me._great = great; var t = station.transform; Physics.SyncTransforms();
            // (along the back of each platform, or down the middle of one between two tracks: wherever nothing stands yet)
            var rows = great ? new[] { (22.6f, "1"), (7.8f, "2"), (-7.9f, "3") } : new[] { (7.2f, "1"), (-7.2f, "2") }; var spots = great ? new[] { new[] { -51f, -53f, -55f, -57f, -30f }, new[] { 70f, 55f, 57f, 38f, 12f, 20f } } : new[] { new[] { 36f, 34f, 38f, 26f, 44f }, new[] { -28f, -15f, -44f, -46f, -64f, -66f } };
            float half = great ? 2.0f : 1.55f;
            foreach (var (x, only) in rows) foreach (var some in spots) foreach (float z in some)
            {
                if (Physics.OverlapBox(t.TransformPoint(new Vector3(x, Rail.Platform + 1.7f, z)), new Vector3(0.3f, 1.45f, half), t.rotation, ~0, QueryTriggerInteraction.Ignore).Any(c => c.transform.IsChildOf(t))) continue;
                me.Stand(great ? "great_times" : "station_times", new Vector3(x, Rail.Platform, z), x > 0 ? -90 : 90, only); break;
            }
        }
        void Stand(string id, Vector3 at, float yaw, string only)
        {
            var g = RailStations.Piece(id, transform, at, yaw); if (g == null) return; var b = new Board { at = g.transform, only = only, wide = _great ? 3.4f : 2.6f }; float high = _great ? 0.135f : 0.11f; var ink = new Color(1f, 0.92f, 0.74f); var warm = new Color(1f, 0.80f, 0.42f);
            for (int f = 0; f < 2; f++)
            {
                string e = f == 0 ? "_front" : "_back"; TextMesh W(string mark, float h, Color c) { var m = RailStations.Mark(g, id, mark + e); return m == null ? null : DeepSigns.Words(m, m.forward, h, c); }
                b.head[f] = W("head", high * 1.15f, ink); for (int i = 0; i < 4; i++) { b.line[f, i] = W("line" + (i + 1), high, warm); b.time[f, i] = W("time" + (i + 1), high, warm); }
            }
            _boards.Add(b);
        }

        void Update()
        {
            using var tookHere = Hitches.Took("the railway");
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 1f; var eye = Drone.Eye; if ((eye - transform.position).sqrMagnitude > 190f * 190f && !RailStations.Always) return; List<Call> calls = null;
            foreach (var b in _boards)
            {
                if (b.at == null || (b.at.position - eye).sqrMagnitude > 60f * 60f && !RailStations.Always) continue; if (calls == null) calls = Next(_name, 16);
                var mine = calls.Where(c => c.platform.Contains(b.only)).Take(4).ToList(); string said = string.Join("|", mine.Select(c => Line(c) + "  " + When(c.secs))); if (said == b.said) continue; b.said = said;
                for (int f = 0; f < 2; f++)
                {
                    DeepSigns.Set(b.head[f], $"{_name}   Platform {b.only}", b.wide * 0.86f);
                    for (int i = 0; i < 4; i++) { bool on = i < mine.Count; DeepSigns.Set(b.line[f, i], on ? Line(mine[i]) : "", b.wide * 0.62f); DeepSigns.Set(b.time[f, i], on ? When(mine[i].secs) : "", b.wide * 0.2f); }
                }
            }
        }
        static string Line(Call c) => $"{Name(c.train)} to {c.toward}";
        /// <summary>How long till it comes, said the way a station says it (it changes seldom: nothing on the board runs or blinks).</summary>
        static string When(float s) => s < 1f ? "here" : s < 20f ? "coming" : s < 60f ? "1 min" : $"{Mathf.RoundToInt(s / 60f)} min";
    }
}
