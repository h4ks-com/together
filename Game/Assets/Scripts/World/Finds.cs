using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Together.Build;
using Together.Net;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// The places of the big land that somebody has found. Nothing out there is named on the map until you have been: the
    /// first time you come to a country, a river, a lake or a mountain top its name is told and goes on your map, and it
    /// stays there. Each person keeps their own (finds.json, beside the other things of the game).
    /// </summary>
    public class Finds : MonoBehaviour
    {
        public enum Kind { Country, Top, Water, Seat, Shrine, Stone, Tower, Station, Town }
        public sealed class Place { public string name; public Kind kind; public Vector3 at; }

        static List<Place> _all; static readonly HashSet<string> _found = new HashSet<string>(); static bool _read;
        /// <summary>Goes up each time something is found: the maps draw their names again.</summary>
        public static int Version { get; private set; }
        /// <summary>For tests: what is found is forgotten and nothing is written down.</summary>
        public static void TestFresh() { _read = true; _testing = true; _found.Clear(); Version++; }
        static bool _testing;
        static bool Kept => !_testing && !NetGame.Headless && !Application.isBatchMode && HouseLayout.SaveEnabled;
        static string FilePath => Path.Combine(Application.persistentDataPath, "finds.json");

        /// <summary>Everything there is to find so far (what has no model in this build yet is nothing to find).</summary>
        public static List<Place> All
        {
            get
            {
                if (_all != null || !BigLand.There) return _all ?? new List<Place>(); BigLand.Warm(); var l = new List<Place>();
                foreach (var r in BigLand.Regions) if (!Is(r.name, "leftover")) l.Add(new Place { name = Said(r.name), kind = Kind.Country, at = r.at });
                foreach (var t in BigLand.Tops) l.Add(new Place { name = t.name, kind = Kind.Top, at = t.at });
                foreach (var w in BigLand.Lakes) if (!string.IsNullOrEmpty(w.name)) l.Add(new Place { name = w.name, kind = Kind.Water, at = new Vector3(w.x, w.y, w.z) });
                foreach (var g in BigLand.Rivers.Where(r => !string.IsNullOrEmpty(r.name)).GroupBy(r => r.name)) { var r = g.OrderByDescending(q => q.x.Length).First(); int m = r.x.Length / 2; l.Add(new Place { name = g.Key, kind = Kind.Water, at = new Vector3(r.x[m], r.y[m], r.z[m]) }); }
                foreach (var s in Shrines.All) if (Standing.Has(ShrineSpot.Model(s))) l.Add(new Place { name = s.name, kind = s.seat ? Kind.Seat : Kind.Shrine, at = s.at });
                foreach (var s in Shrines.Trees) if (Standing.Has(ShrineSpot.Model(s))) l.Add(new Place { name = s.name, kind = Kind.Shrine, at = s.at });
                foreach (var m in Landmarks.All) if (Standing.Has(Landmarks.Model(m))) l.Add(new Place { name = m.name, kind = m.tower ? Kind.Tower : Kind.Stone, at = m.at });
                foreach (var t in TownLays.All) l.Add(new Place { name = t.name, kind = Kind.Town, at = new Vector3(t.at.x, BigLand.At(t.at.x, t.at.y), t.at.y) });      // (the towns that are built)
                foreach (var s in Deep.Stations) l.Add(new Place { name = s.name + " station", kind = Kind.Station, at = s.Front });
                foreach (var s in Deep.OpenStations) l.Add(new Place { name = s.name + " station", kind = Kind.Station, at = s.W(0, 6f, Deep.Platform) });
                if (SkyTown.There) l.Add(new Place { name = SkyTown.Name, kind = Kind.Town, at = SkyTown.Middle }); if (SeaTown.There) l.Add(new Place { name = SeaTown.Name, kind = Kind.Town, at = SeaTown.Market });
                return _all = l;
            }
        }
        static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        /// <summary>"THE HIGH MOOR" on the drawn map: "the High Moor" in words.</summary>
        static string Said(string s) => string.Join(" ", s.ToLowerInvariant().Split(' ').Select(w => w == "the" || w == "of" || w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w.Substring(1)));

        static void Read()
        {
            if (_read) return; _read = true; if (!Kept) return;
            try { if (File.Exists(FilePath)) foreach (var n in (JArray)JObject.Parse(File.ReadAllText(FilePath))["found"]) _found.Add((string)n); } catch (Exception e) { Debug.LogWarning("[Finds] couldn't read what was found: " + e.Message); }
        }
        /// <summary>Found by me; the city's own stations everybody knows.</summary>
        public static bool Has(Place p) { Read(); return _found.Contains(p.name) || p.kind == Kind.Station && Home(p.at); }
        static bool Home(Vector3 at) => BigLand.Own(at.x, at.z) > 0.3f;
        /// <summary>Is this station on my map?</summary>
        public static bool Knows(Deep.Station s) { Read(); return _found.Contains(s.name + " station") || Home(s.at); }
        public static IEnumerable<Place> Found => All.Where(Has);

        /// <summary>Found, told and written down. False: it was already.</summary>
        public static bool Add(Place p)
        {
            Read(); if (p == null || !_found.Add(p.name)) return false; Version++; if (p.kind == Kind.Station || TownLays.All.Any(l => l.name == p.name)) UI.MapPictures.Again();
            if (Kept) try { var o = new JObject { ["found"] = new JArray(_found.OrderBy(n => n).ToArray()) }; string tmp = FilePath + ".new"; File.WriteAllText(tmp, o.ToString()); if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); } catch (Exception e) { Debug.LogWarning("[Finds] couldn't write down what was found: " + e.Message); }
            string name = char.ToUpperInvariant(p.name[0]) + p.name.Substring(1); int left = All.Count(q => !Has(q));
            UI.Toasts.Tell("star", name, (p.kind == Kind.Country ? "Your first time here" : p.kind == Kind.Top ? "You made it to the top" : p.kind == Kind.Seat ? "One of the seven Seats of the Makers" : p.kind == Kind.Station ? "The underground stops here" : p.name == SkyTown.Name ? "You found the town in the clouds" : p.name == SeaTown.Name ? "You found the town under the sea" : p.kind == Kind.Town ? "You came to a town" : "You found it") + ". It is on your map now." + (p.kind >= Kind.Seat && Shrines.All.Find(s => s.name == p.name) is Shrines.Shrine sh ? $" {char.ToUpperInvariant(sh.maker.name[0]) + sh.maker.name.Substring(1)} likes {sh.maker.likes}." : "") + (left == 0 ? " That was the last one there is to find, for now." : ""), "find:" + p.name, 7f); Debug.Log("[Finds] found " + p.name); return true;
        }

        /// <summary>Somebody was right there and did something with it: found, if it wasn't yet.</summary>
        public static void Came(string name) { if (NetGame.Headless) return; var p = All.Find(q => q.name == name); if (p != null && !Has(p)) Add(p); }
        public static void Begin(Transform under) { if (_one == null && BigLand.There && !NetGame.Headless) { var g = new GameObject("Finds"); g.transform.SetParent(under, false); _one = g.AddComponent<Finds>(); } }
        static Finds _one; float _next, _stood; string _in;

        /// <summary>What a spot counts as having come to.</summary>
        public static IEnumerable<Place> At(Vector3 p)
        {
            if (SkyTown.Holds(p)) { foreach (var q in All) if (q.name == SkyTown.Name) yield return q; yield break; }      // (far over the land, and nothing else is)
            if (SeaTown.Holds(p)) { foreach (var q in All) if (q.name == SeaTown.Name) yield return q; yield break; }
            var own = BigLand.Own(p.x, p.z); if (own > 0.3f) yield break; float ground = Mathf.Max(BigLand.At(p.x, p.z), TownPlan.Sea); if (p.y > ground + 130f) yield break;      // (high over it is not there)
            string land = null; var w = _w ??= new float[BigLand.Kinds]; BigLand.Shares(p.x, p.z, w); int k = 0; for (int q = 1; q < w.Length; q++) if (w[q] > w[k]) k = q;
            if ((land = BigLand.IsleNameAt(p.x, p.z)) == null && w[k] > 0.7f) switch ((BigLand.Kind)k) { case BigLand.Kind.frost: land = "the Teeth"; break; case BigLand.Kind.farm: land = "the Downs"; break; case BigLand.Kind.moor: land = "the High Moor"; break; case BigLand.Kind.canyon: case BigLand.Kind.savanna: land = "the Red Land"; break; case BigLand.Kind.dunes: land = "the Singing Sands"; break; case BigLand.Kind.wood: land = "the Great Wood"; break; case BigLand.Kind.jungle: land = "the Steam"; break; case BigLand.Kind.fire: land = "the Kiln"; break; case BigLand.Kind.marsh: land = "the Fen"; break; case BigLand.Kind.isle: land = "the Out Isles"; break; }
            string water = null; if (BigLand.RiverAt(p.x, p.z, out _, out _, out string river)) water = river; else for (int a = 0; a < 8 && string.IsNullOrEmpty(water); a++) { float x = p.x + Mathf.Cos(a * 0.785f) * 14f, z = p.z + Mathf.Sin(a * 0.785f) * 14f; var lake = BigLand.LakeAt(x, z); if (lake != null) water = lake.name; else if (BigLand.RiverAt(x, z, out _, out _, out river)) water = river; }
            var down = Deep.StationAt(p);
            foreach (var q in All)
            {
                if (q.kind == Kind.Seat && DeepDoor.Holds(q.at)) { if (down != null && (q.at - p).sqrMagnitude < 17f * 17f) yield return q; continue; }      // (the one Seat that is under the ground, come to by its own way)
                if (down != null && q.kind != Kind.Station) continue;      // (else only the station is come to down there)
                if (q.kind == Kind.Country ? q.name == land : q.kind == Kind.Water ? q.name == water : q.kind == Kind.Station ? (q.at - p).sqrMagnitude < 12f * 12f || down != null && q.name == down.name + " station" : q.kind == Kind.Shrine || q.kind == Kind.Stone ? (q.at - p).sqrMagnitude < 14f * 14f : q.kind == Kind.Town ? p.y < ground + 45f && TownLays.At(p.x, p.z) is TownLay tl && tl.name == q.name && tl.Under(p.x, p.z, 14f) : q.kind == Kind.Tower ? (new Vector2(q.at.x - p.x, q.at.z - p.z)).sqrMagnitude < 22f * 22f : (new Vector2(q.at.x - p.x, q.at.z - p.z)).magnitude < 60f && p.y > q.at.y - 45f && p.y < q.at.y + 60f) yield return q;
            }
        }
        static float[] _w;

        void Update() { using (Hitches.Took("places to find")) Every(); }
        void Every()
        {
            if (Time.unscaledTime < _next || !Town.Town.Ready) return; _next = Time.unscaledTime + 0.7f; var me = NetGame.Instance != null && NetGame.Instance.MyBody != null ? NetGame.Instance.MyBody.transform : null; if (me == null) return;
            // (there for a moment, not only rushing by)
            var here = At(me.position).Where(p => !Has(p)).ToList(); string now = string.Join("|", here.Select(p => p.name)); if (here.Count == 0) { _in = null; return; } if (now != _in) { _in = now; _stood = Time.unscaledTime; return; } if (Time.unscaledTime - _stood < 1.3f) return; Add(here[0]); _in = null;
        }
    }
}
