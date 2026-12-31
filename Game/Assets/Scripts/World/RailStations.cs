using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The railway's stations, set up from the modelled kit (Art/trains/station: platforms ten meters at a time, their sloped ends, canopies,
    /// the station house, the footbridge, name boards, benches, lamps, signals). A country station is 140 m of two side platforms about
    /// the middle of its stop: the house behind the platform on the right of the way the line was drawn, a canopy before it and a
    /// shorter one opposite, the footbridge a little way along. A station is put up when somebody comes within sight of it, a piece
    /// or two a frame, and taken down again when they are far away.
    /// </summary>
    public class RailStations : MonoBehaviour
    {
        public static RailStations One;
        sealed class Place { public bool great; public readonly List<(Transform t, Vector3 axis, bool hour)> hands = new List<(Transform, Vector3, bool)>(); public Rail.Loop lp; public Rail.Stop stop; public Vector3 at; public Quaternion rot; public GameObject go; public bool building; public readonly List<Light> lights = new List<Light>(); }
        readonly List<Place> _all = new List<Place>(); float _next;
        public int Count => _all.Count;

        static Material _mat;
        public static void Begin(Transform under, Material mat)
        {
            if (One != null || !Rail.Go) return; _mat = mat; var g = new GameObject("Stations"); g.transform.SetParent(under, false); One = g.AddComponent<RailStations>();
            foreach (var lp in Rail.Loops) foreach (var st in lp.stops) { if (st.great) continue; var d = lp.Dir(st.s); d.y = 0; One._all.Add(new Place { lp = lp, stop = st, at = lp.At(st.s), rot = Quaternion.LookRotation(-d.normalized) }); }      // (its house on the land's side)
            var isle = Rail.Of("isle"); if (isle != null) foreach (var st in isle.stops) if (st.great) One._all.Add(new Place { great = true, lp = isle, stop = st, at = Rail.Great, rot = GreatRot });
            if (isle == null && Rail.Loops.Length == 1) foreach (var st in Rail.Loops[0].stops) if (st.great) { var f = Rail.GreatDir; if (Vector3.Dot(Rail.Toward - Rail.Great, Vector3.Cross(Vector3.up, f)) < 0) f = -f; One._all.Add(new Place { great = true, lp = Rail.Loops[0], stop = st, at = new Vector3(Rail.Great.x, Rail.Loops[0].At(st.s).y, Rail.Great.z), rot = Quaternion.LookRotation(f) }); }
        }

        /// <summary>One piece of a kit, at a place of its parent's own space and turned about the upright: its model in the game's paints, a
        /// plainer model for further off, and what one bumps into and walks on (the boxes and sloped planes its maker measured). hide: parts of
        /// it left out (with what belongs to them).</summary>
        public static GameObject Piece(string id, Transform parent, Vector3 pos, float yaw, params string[] hide)
        {
            var p = Resources.Load<GameObject>("Trains/" + id); if (p == null) { if (_missing.Add(id)) Debug.LogWarning("[Rail] no model of " + id); return null; }
            var file = Round.FileOf(id); var root = new GameObject(id); root.transform.SetParent(parent, false); root.transform.localPosition = pos; root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var go = Round.Model(p, root.transform); go.name = "model"; foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var gone = new HashSet<string>(hide); foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (gone.Contains(t.name)) t.gameObject.SetActive(false);
            void Painted(GameObject g) { foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = Round.Paint(ms[i] != null ? Round.Plain(ms[i].name) : "station_stone", file); r.sharedMaterials = ms; } }
            Painted(go);
            var far = Resources.Load<GameObject>("Trains/" + id + "_mid");
            if (far != null)
            {
                var a = go.GetComponentsInChildren<Renderer>(); var g = Round.Model(far, root.transform); g.name = "far"; foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var t in g.GetComponentsInChildren<Transform>(true)) if (gone.Contains(t.name)) t.gameObject.SetActive(false); Painted(g);
                var lod = root.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(Full, a), new LOD(0.006f, g.GetComponentsInChildren<Renderer>()) }); lod.RecalculateBounds();
            }
            if (file != null)
            {
                var solid = new GameObject("solid"); solid.transform.SetParent(root.transform, false);
                void Box(JToken b) { var c = solid.AddComponent<BoxCollider>(); float x0 = (float)b[0], y0 = (float)b[1], z0 = (float)b[2], x1 = (float)b[3], y1 = (float)b[4], z1 = (float)b[5]; c.center = new Vector3((x0 + x1) / 2, (z0 + z1) / 2, (y0 + y1) / 2); c.size = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(z1 - z0), Mathf.Abs(y1 - y0)); }
                if (file["colliders"] is JArray boxes) foreach (var b in boxes) Box(b);
                if (file["part_colliders"] is JObject parts) foreach (var kv in parts) if (!gone.Contains(kv.Key) && kv.Value is JArray bs) foreach (var b in bs) Box(b);
                if (file["ramps"] is JArray ramps)
                    foreach (var r in ramps)
                    {
                        string part = (string)r["part"]; if (part != null && gone.Contains(part)) continue; var cs = (JArray)r["corners"]; if (cs == null || cs.Count < 4) continue;
                        var v = new Vector3[4]; for (int i = 0; i < 4; i++) v[i] = new Vector3((float)cs[i][0], (float)cs[i][2], (float)cs[i][1]);
                        var me = new Mesh { name = "ramp" }; me.vertices = v; me.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }; me.RecalculateBounds();
                        var rg = new GameObject("ramp"); rg.transform.SetParent(solid.transform, false); rg.AddComponent<MeshCollider>().sharedMesh = me;
                    }
            }
            return root;
        }
        /// <summary>The great station's own frame: x across its six tracks, from the hall (-x) to the land's pair (+x); z along them.</summary>
        public static Quaternion GreatRot => Quaternion.LookRotation(Rail.GreatLeft > 0 ? -Rail.GreatDir : Rail.GreatDir);
        /// <summary>The street before a station of the railway.</summary>
        internal static Vector3 StreetOf(string name) { foreach (var l in Rail.Loops) foreach (var s in l.stops) if (s.name == name) return l.At(s.s) + Frame(l, s) * new Vector3(s.great ? 60 : 27, -0.4f, s.great ? 0 : 5); return Vector3.zero; }
        /// <summary>How a station stands: z along the line, +x toward the land (at Valeyard Cross toward the main hall).</summary>
        internal static Quaternion Frame(Rail.Loop lp, Rail.Stop st) { if (st.great) { var f = Rail.GreatDir; if (Vector3.Dot(Rail.Toward - Rail.Great, Vector3.Cross(Vector3.up, f)) < 0) f = -f; return Quaternion.LookRotation(f); } var d = lp.Dir(st.s); d.y = 0; return Quaternion.LookRotation(-d.normalized); }
        /// <summary>How big on the screen a piece has to be to be drawn in full.</summary>
        static float Full = 0.14f;
        /// <summary>For a test without pictures: the stations stand all the same.</summary>
        internal static bool Always;
        /// <summary>The great station as it stands now (null: it does not, or not all of it yet).</summary>
        internal static Transform GreatNow { get { if (One != null) foreach (var s in One._all) if (s.great && s.go != null && !s.building) return s.go.transform; return null; } }
        internal static Transform Mark(GameObject piece, string id, string mark)
        {
            if (!(Round.FileOf(id)?["marks"] is JObject mo) || !(mo[mark] is JToken q)) return Find(piece.transform, mark);      // (as written by its maker: the empty in the model looks the other way)
            var e = new GameObject(mark).transform; e.SetParent(piece.transform, false); e.localPosition = new Vector3((float)q["at"][0], (float)q["at"][2], (float)q["at"][1]); e.localRotation = Quaternion.Euler(0, -((float?)q["yaw"] ?? 0), 0); return e;
        }
        static void Lamps(Place s, GameObject piece, string id, string begins, float range, float bright, int every = 1)
        {
            if (piece == null || !(Round.FileOf(id)?["marks"] is JObject mo)) return; int k = 0;
            foreach (var kv in mo) { if (!kv.Key.StartsWith(begins) || k++ % every != 0) continue; var q = kv.Value["at"]; var li = new GameObject(kv.Key).AddComponent<Light>(); li.transform.SetParent(piece.transform, false); li.transform.localPosition = new Vector3((float)q[0], (float)q[2] - 0.25f, (float)q[1]); li.type = LightType.Point; li.range = range; li.intensity = bright; li.color = new Color(1f, 0.84f, 0.6f); li.shadows = LightShadows.None; li.enabled = false; s.lights.Add(li); }
        }

        /// <summary>The great station. Across it, from inland to the ocean: the main hall, platform 1, the underground's one track, platform 2, The Swift's track,
        /// The Valeyard's track, platform 3, the second lobby; a bridge from each platform to the next. Its frame: z along the tracks, +x toward the main hall,
        /// its origin between the two coast tracks on their rails. Where each piece goes was measured by its maker (tri_layout).</summary>
        IEnumerator BuildGreat(Place s)
        {
            s.building = true; var root = new GameObject("Valeyard Cross"); root.transform.SetParent(transform, false); root.transform.SetPositionAndRotation(s.at, s.rot); s.go = root; var t = root.transform; var mat = _mat;
            var ta = Resources.Load<TextAsset>("Trains/tri_layout"); if (ta == null) { Debug.LogWarning("[Rail] the great station's layout is not there"); s.building = false; yield break; }
            var lay = JObject.Parse(ta.text); int n = 0, put = 0;
            foreach (var p in (JArray)lay["pieces"])
            {
                string id = (string)p["piece"]; var u = p["unity"]; var pos = new Vector3((float)u["position"][0], (float)u["position"][1], (float)u["position"][2]); float yaw = (float)u["yaw"];
                bool small = id == "great_lamp" || id == "great_bench" || id == "great_nameboard" || id == "great_clock"; Full = small ? 0.14f : 0.3f;
                if (id == "great_nameboard") Board(id, t, pos, yaw, "Valeyard Cross", 3.7f, 0.42f, mat);
                else
                {
                    var g = Piece(id, t, pos, yaw); if (g != null) put++;
                    if (id == "great_lamp") Lamps(s, g, id, "light_1", 16f, 2.4f);
                    else if (id == "great_clock" && g != null) { foreach (var c in g.GetComponentsInChildren<Transform>(true)) if (c.name.StartsWith("clock_hand_")) s.hands.Add((c, c.name.EndsWith("1") ? Vector3.forward : Vector3.back, c.name.Contains("hour"))); }
                    else if (id.Contains("shed") || id.Contains("transept") || id.Contains("canopy")) Lamps(s, g, id, "light_", 26f, 2.6f);
                    else if (id == "great_hall" && g != null)
                    {
                        Lamps(s, g, id, "lamp_hall", 24f, 2.8f); Lamps(s, g, id, "lamp_porte", 12f, 2f); Lamps(s, g, id, "lamp_steps", 10f, 1.8f, 2);
                        foreach (var c in g.GetComponentsInChildren<Transform>(true))
                        {
                            string nm = c.name;
                            if (nm.StartsWith("leaf_street_")) c.localRotation = Quaternion.Euler(0, nm.EndsWith("_L") ? 90 : -90, 0);
                            else if (nm.StartsWith("clock_hand_")) { int k = nm[nm.Length - 1] - '1'; var axis = k == 0 ? Vector3.right : k == 1 ? Vector3.back : k == 2 ? Vector3.left : Vector3.forward; /* (in the model's own space, which lies half round) */ s.hands.Add((c, axis, nm.Contains("hour"))); }
                        }
                        var front = Mark(g, id, "text_front"); if (front != null) Words(front, "VALEYARD CROSS", 5.3f, 0.62f, mat, true);
                        var board = Mark(g, id, "board");
                        if (board != null)
                        {
                            string[] lines = { "PLATFORM 1      The underground", "PLATFORM 2      The underground, The Swift", "PLATFORM 3      The Valeyard" };
                            for (int i = 0; i < lines.Length; i++) { var l = new GameObject("line").transform; l.SetParent(board, false); l.localPosition = new Vector3(0, 0.84f - i * 0.42f, 0); Words(l, lines[i], 11.2f, 0.24f, mat, true); }
                        }
                    }
                    else if (id == "great_hall_inlay" && g != null)
                    {
                        Material soft = null;      // (its thin brass lines are set in nearly the marble's own tone: fine bright lines on a floor shimmer as one walks)
                        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name.Contains("brass")) { if (soft == null) { soft = new Material(ms[i]) { name = "great_inlay_line" }; ColorUtility.TryParseHtmlString("#E4D7C2", out var marble); soft.SetColor("_BaseColor", Color.Lerp(soft.GetColor("_BaseColor"), marble, 0.6f)); } ms[i] = soft; } r.sharedMaterials = ms; }
                    }
                    else if (id == "tri_lobby" && g != null)
                    {
                        Lamps(s, g, id, "lamp", 14f, 2.4f); var front = Mark(g, id, "text_front"); if (front != null) Words(front, "VALEYARD CROSS", 5.0f, 0.5f, mat, true);
                        foreach (var c in g.GetComponentsInChildren<Transform>(true)) if (c.name.StartsWith("clock_hand_")) s.hands.Add((c, Vector3.forward, c.name.Contains("hour")));
                    }
                }
                if (!small || ++n % 8 == 0) { yield return null; if (s.go == null) yield break; }
            }
            Full = 0.2f; { var e = DeepCross.Build(t, mat, () => s.go == null); while (e.MoveNext()) { yield return e.Current; if (s.go == null) yield break; } }
            RailTimes.Put(root, "Valeyard Cross", true);
            Debug.Log($"[Rail] Valeyard Cross stands: {put} pieces"); Full = 0.14f; s.building = false;
        }

        static readonly HashSet<string> _missing = new HashSet<string>();
        static Transform Find(Transform t, string name) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c; return null; }

        static readonly Stuff Ink = new Stuff(Stuff.Hex("4A1D3B"), Stuff.Smooth, 70), Cream = new Stuff(Stuff.Hex("F6E9CF"), Stuff.Smooth, 70);
        /// <summary>A name written on a board: letters cut from real type, standing a hair proud of its face, about a spot that looks along +z.</summary>
        public static GameObject Words(Transform at, string text, float wide, float high, Material mat, bool light = false)
        {
            Letters.Ready(); var H = Letters.Of("abril") ?? Letters.Of("poppins"); if (H == null || mat == null) return null; var m = new Mason(); float h = H.Fit(text, high, wide, 0.03f);
            H.Set(m, text, 0, -h * 0.36f, h, 0.002f, 0.008f, light ? Cream : Ink, light ? Cream : Ink, 0.03f); var g = new GameObject("name"); g.transform.SetParent(at, false);
            g.AddComponent<MeshFilter>().sharedMesh = m.Make("station name"); g.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }
        /// <summary>A name board with its name on both faces.</summary>
        static void Board(string id, Transform parent, Vector3 pos, float yaw, string name, float wide, float high, Material mat)
        {
            var b = Piece(id, parent, pos, yaw); if (b == null) return; var file = Round.FileOf(id);
            foreach (var mark in new[] { "text", "text_back" })
            {
                Transform t = null;
                if (file?["marks"] is JObject mo && mo[mark] is JToken q) { var e = new GameObject(mark).transform; e.SetParent(b.transform, false); e.localPosition = new Vector3((float)q["at"][0], (float)q["at"][2], (float)q["at"][1]); e.localRotation = Quaternion.Euler(0, -((float?)q["yaw"] ?? 0), 0); t = e; }
                if (t != null) Words(t, name, wide, high, mat);
            }
        }

        /// <summary>For a check in the editor: one whole station put up at once (the great one, or the so-manieth of the others).</summary>
        public static GameObject Whole(bool great, int which, Material mat)
        {
            var g = new GameObject("check"); var me = g.AddComponent<RailStations>(); _mat = mat; var lp = Rail.Loops[0]; int k = 0;
            foreach (var st in lp.stops)
            {
                if (st.great != great || !great && k++ != which) continue; var f = great ? Rail.GreatDir : lp.Dir(st.s); f.y = 0; if (great && Vector3.Dot(Rail.Toward - Rail.Great, Vector3.Cross(Vector3.up, f)) < 0) f = -f;
                var p = new Place { great = great, lp = lp, stop = st, at = great ? new Vector3(Rail.Great.x, lp.At(st.s).y, Rail.Great.z) : lp.At(st.s), rot = Quaternion.LookRotation(great ? f.normalized : -f.normalized) };
                void Run(IEnumerator e) { while (e.MoveNext()) if (e.Current is IEnumerator deeper) Run(deeper); } Run(great ? me.BuildGreat(p) : me.Build(p)); return p.go;
            }
            return null;
        }

        IEnumerator Build(Place s)
        {
            s.building = true; var root = new GameObject(s.stop.name + " station"); root.transform.SetParent(transform, false); root.transform.SetPositionAndRotation(s.at, s.rot); s.go = root; var t = root.transform; var mat = _mat;
            const float top = Rail.Platform, houseAt = 5f, back = 7.55f;
            for (int k = 0; k < 14; k++)
            {
                float z = -65 + k * 10;
                if (Mathf.Abs(z - houseAt) < 1) Piece("station_platform", t, new Vector3(0, 0, z), 0, "fence_R_1", "fence_R_2", "fence_R_3", "fence_R_4", "fence_R_5");
                else if (Mathf.Abs(z - (houseAt - 10)) < 1) Piece("station_platform", t, new Vector3(0, 0, z), 0, "fence_R_5"); else if (Mathf.Abs(z - (houseAt + 10)) < 1) Piece("station_platform", t, new Vector3(0, 0, z), 0, "fence_R_1"); else Piece("station_platform", t, new Vector3(0, 0, z), 0);
                if (k % 2 == 1) yield return null; if (s.go == null) yield break;
            }
            Piece("station_platform_end", t, new Vector3(0, 0, 73), 0); Piece("station_platform_end", t, new Vector3(0, 0, -73), 180); yield return null; if (s.go == null) yield break;
            Piece("station_house", t, new Vector3(0, 0, houseAt), 0); yield return null; if (s.go == null) yield break;
            Piece("station_canopy", t, new Vector3(0, 0, houseAt - 10), 0, "valance_end_front"); Piece("station_canopy", t, new Vector3(0, 0, houseAt), 0, "valance_end_front", "valance_end_rear"); Piece("station_canopy", t, new Vector3(0, 0, houseAt + 10), 0, "valance_end_rear"); yield return null; if (s.go == null) yield break;
            Piece("station_canopy", t, new Vector3(0, 0, houseAt - 5), 180, "valance_end_rear"); Piece("station_canopy", t, new Vector3(0, 0, houseAt + 5), 180, "valance_end_front"); yield return null; if (s.go == null) yield break;
            Piece("station_footbridge", t, new Vector3(0, 0, -35), 0); yield return null; if (s.go == null) yield break;
            foreach (float z in new[] { -50f, 48f }) { Board("station_nameboard", t, new Vector3(back, top, z), -90, s.stop.name, 2.15f, 0.30f, mat); Board("station_nameboard", t, new Vector3(-back, top, z), 90, s.stop.name, 2.15f, 0.30f, mat); }
            yield return null; if (s.go == null) yield break;
            foreach (float z in new[] { -22f, 30f, -58f }) Piece("station_bench", t, new Vector3(back - 0.35f, top, z), -90); foreach (float z in new[] { -22f, 22f, 55f }) Piece("station_bench", t, new Vector3(-back + 0.35f, top, z), 90);
            for (float z = -60; z <= 60; z += 20)
                foreach (int sd in new[] { -1, 1 })
                {
                    if (sd > 0 && Mathf.Abs(z - houseAt) < 16 || sd < 0 && Mathf.Abs(z - houseAt) < 11) continue; var l = Piece("station_lamp", t, new Vector3(sd * (back - 0.1f), top, z), sd > 0 ? -90 : 90); if (l == null) continue;
                    var li = new GameObject("light").AddComponent<Light>(); li.transform.SetParent(l.transform, false); li.transform.localPosition = new Vector3(0, 3.0f, 0); li.type = LightType.Point; li.range = 11; li.intensity = 2.1f; li.color = new Color(1f, 0.84f, 0.6f); li.shadows = LightShadows.None; li.enabled = false; s.lights.Add(li);
                }
            foreach (var (x, z, sd) in new[] { (5.6f, 20f, 1), (-5.6f, -10f, -1) }) { var li = new GameObject("canopy light").AddComponent<Light>(); li.transform.SetParent(t, false); li.transform.localPosition = new Vector3(x, top + 2.5f, z - 15 + 15); li.type = LightType.Point; li.range = 14; li.intensity = 2.4f; li.color = new Color(1f, 0.84f, 0.6f); li.shadows = LightShadows.None; li.enabled = false; s.lights.Add(li); }
            Piece("station_signal", t, new Vector3(-5.9f, -Podium, 86), 0); Piece("station_signal", t, new Vector3(5.9f, -Podium, -86), 180);
            RailTimes.Put(root, s.stop.name, false);
            s.building = false;
        }
        const float Podium = RailTrack.Podium;

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("the railway");
            // the tower's four clocks keep the day's time
            foreach (var s in _all) if (s.great && s.go != null && s.hands.Count > 0) { float h = DayCycle.Minute / 60f * 24f; foreach (var (t, axis, hour) in s.hands) if (t != null) t.localRotation = Quaternion.AngleAxis(hour ? Mathf.Repeat(h, 12f) * 30f : Mathf.Repeat(h, 1f) * 360f, axis); }
        }
        void Update()
        {
            using var tookHere = Hitches.Took("the railway");
            if (Time.unscaledTime < _next || !Town.Town.Ready || Town.Town.Blind && !Always) return; _next = Time.unscaledTime + 0.5f; var eye = Together.Fly.Drone.Eye; bool lit = Shader.GetGlobalFloat("_TgTownLit") > 0.05f; bool busy = false; foreach (var s in _all) busy |= s.building;
            foreach (var s in _all)
            {
                float d = Vector3.Distance(eye, s.at);
                if (s.go == null && d < (s.great ? 1700f : 1300f) && !busy) { busy = true; StartCoroutine(s.great ? BuildGreat(s) : Build(s)); }
                else if (s.go != null && d > (s.great ? 2200f : 1750f) && !s.building) { Destroy(s.go); s.go = null; s.lights.Clear(); s.hands.Clear(); }
                if (s.go != null) foreach (var l in s.lights) if (l != null) { bool on = lit && (l.transform.position - eye).sqrMagnitude < 45 * 45; if (l.enabled != on) l.enabled = on; }
            }
        }
    }
}
