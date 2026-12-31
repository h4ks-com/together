using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.Net;
using Together.Town;
using UnityEngine;

namespace Together.UI
{
    /// <summary>A mark to go to: a spot of the world, or something that moves (a person, an animal, a thing) which it
    /// stays on.</summary>
    public class Waypoint
    {
        public string name; public Vector3 spot; public Transform follow; public bool moving;
        /// <summary>The player's or street person's number, when it is on a person (-1: not): the name rule is asked about them.</summary>
        public int person = -1;
        public Color colour; public string from;
        /// <summary>Kept where it is by somebody watching (pets sent to find a person: Animals/Pets.Find.cs): they move it, it is not
        /// taken away when I get there, and it asks no name rule (it is their eyes, not the map, that know).</summary>
        public bool watched;
        /// <summary>Its person's name is hidden just now (or they are away): it shows nowhere and says nothing of where they are.</summary>
        public bool quiet; public string why;
        internal GameObject beam; internal Material beamMat; internal int id;
        public string Key { get; internal set; }
    }

    /// <summary>
    /// Waypoints (asked for on 2026-12-24: "add waypoints, which can be anything, even moving targets, which doesn't work
    /// when in a gun fight or anything else that makes the name invisible, now or in future"). Up to six at once, each
    /// its own colour; the newest that can be seen is the one the way is drawn to. A waypoint on a person asks
    /// NameRule every frame: while their name is hidden it is quiet (no mark, no beam, no distance, no way), and it
    /// comes back by itself when their name does.
    /// </summary>
    public static partial class Waypoints
    {
        public const int Most = 6;
        public static readonly List<Waypoint> All = new List<Waypoint>();
        public static event Action Changed;
        static readonly Color[] Colours = { new Color(1f, 0.36f, 0.68f), new Color(1f, 0.82f, 0.36f), new Color(0.42f, 0.90f, 0.86f), new Color(0.78f, 0.62f, 1f), new Color(1f, 0.60f, 0.38f), new Color(0.66f, 0.92f, 0.52f) };
        static int _next;
        /// <summary>No cards (a test's own waypoints).</summary>
        public static bool Silent;

        /// <summary>The one the way is drawn to: the newest that is not quiet.</summary>
        public static Waypoint Current { get { for (int i = All.Count - 1; i >= 0; i--) if (!All[i].quiet) return All[i]; return null; } }

        static void Tell(string title, string body) { if (!Silent) Toasts.Tell("star", title, body, "waypoint", 5f); }

        // ------------------------------------------------------------------ where a spot is, in words

        /// <summary>A spot's name: the nearest named place of the island, or the street.</summary>
        public static string Where(Vector3 world)
        {
            var p = PlanDoc.Plan(world);
            if (Street.Doc != null) { var plot = Street.PlotAt(p); if (plot != null && !string.IsNullOrWhiteSpace(plot.name) && plot.name != "Plot") return plot.name; }
            var h = StreetDoc.Home; if (p.x > h.x0 && p.x < h.x1 && p.y > h.y0 && p.y < h.y1) return "home";
            if (TownPlan.Ours(p)) return "the street";
            var town = Together.Town.Town.One; TownPlan.Place best = null; float bd = 220f;
            if (town != null && town.Plan != null)
            {
                var b = town.Plan.At(p, 1f); if (b != null && !string.IsNullOrWhiteSpace(b.name)) return b.name;
                foreach (var q in town.Plan.places) { float d = (q.at - p).magnitude; if (d < bd) { bd = d; best = q; } }
            }
            return best == null ? "a spot on the island" : bd < 30 ? best.name : "near " + best.name;
        }

        // ------------------------------------------------------------------ setting and taking away

        static Waypoint New(string name)
        {
            while (All.Count >= Most) Drop(All[0]);
            var used = All.Select(w => w.colour).ToList(); var c = Colours.FirstOrDefault(x => !used.Contains(x)); if (c.a == 0) c = Colours[_next % Colours.Length];
            var wp = new Waypoint { name = name, colour = c, id = _next, Key = "wp" + _next }; _next++; All.Add(wp); return wp;
        }

        /// <summary>A waypoint on a spot of the world.</summary>
        public static Waypoint OnSpot(Vector3 spot, string name = null, bool say = true)
        {
            var wp = New(string.IsNullOrWhiteSpace(name) ? Where(spot) : name); wp.spot = Together.World.DeepDoor.Called(name, spot);
            if (say) Tell("Waypoint set", Cap(wp.name)); Changed?.Invoke(); return wp;
        }

        /// <summary>A waypoint on something that moves: it stays on it. person: a player's or street person's number
        /// (they cannot be marked while their name is hidden); -1 for anything else.</summary>
        public static Waypoint On(Transform t, string name, int person = -1, bool say = true)
        {
            if (t == null) return null;
            if (person >= 0) { string why = NameRule.Why((byte)person); if (why != null) { if (say) Tell("No waypoint", "Nobody can be marked while their name is hidden."); return null; } }
            var had = Of(t); if (had != null) return had;
            var wp = New(name); wp.follow = t; wp.moving = true; wp.person = person; wp.spot = t.position;
            if (say) Tell("Waypoint set", Cap(name) + ": it follows them"); Changed?.Invoke(); return wp;
        }
        /// <summary>A waypoint on a person by their number (a player, a companion, one of the street's people).</summary>
        public static Waypoint OnPerson(int num, bool say = true)
        {
            var net = NetGame.Instance; if (net == null) return null;
            var t = net.TransformOfPlayer((byte)num); string name = net.NameOf((byte)num);
            return t == null ? null : On(t, name ?? "somebody", num, say);
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        /// <summary>A waypoint somebody keeps for me (my pets, watching a person): on a spot they move as they see fit.</summary>
        public static Waypoint Watched(string name, Vector3 spot)
        {
            var wp = New(name); wp.spot = spot; wp.watched = true; Changed?.Invoke(); return wp;
        }
        public static Waypoint Of(Transform t) => t == null ? null : All.FirstOrDefault(w => w.follow == t);
        public static Waypoint Near(Vector3 spot, float within) => All.Where(w => !w.moving && !w.quiet && !w.watched && (w.spot - spot).magnitude < within).OrderBy(w => (w.spot - spot).sqrMagnitude).FirstOrDefault();

        static void Drop(Waypoint w)
        {
            All.Remove(w);
            if (w.beam != null) UnityEngine.Object.Destroy(w.beam); if (w.beamMat != null) UnityEngine.Object.Destroy(w.beamMat);
            if (_routeFor == w) { _routeFor = null; Route = null; }
        }
        public static void Remove(Waypoint w, string title = "Waypoint removed") { if (w == null || !All.Contains(w)) return; Drop(w); if (title != null) Tell(title, Cap(w.name)); Changed?.Invoke(); }
        public static void Clear(bool say = true)
        {
            if (All.Count == 0) { if (say) Toasts.Say("star", "No waypoints to clear."); return; }
            int n = All.Count; foreach (var w in All.ToList()) Drop(w);
            if (say) Tell("Waypoints cleared", n == 1 ? "One waypoint" : n + " waypoints"); Changed?.Invoke();
        }

        // ------------------------------------------------------------------ marking what I look at

        /// <summary>The mark key: a waypoint on what is in the middle of my view (a person, an animal, a thing, or the
        /// spot of ground or wall); on something already marked, takes its waypoint away.</summary>
        public static void MarkLook(Transform me, Camera cam)
        {
            if (cam == null) return;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            var hits = Physics.RaycastAll(ray, 4000f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
            foreach (var h in hits)
            {
                var t = h.collider.transform; if (me != null && (t == me || t.IsChildOf(me))) continue;
                var rp = t.GetComponentInParent<RemotePlayer>();
                if (rp != null) { Toggle(rp.transform, NetGame.Instance?.NameOf(rp.id) ?? "somebody", rp.id); return; }
                var npc = Npc.OfBody(t.gameObject);
                if (npc != null) { Toggle(npc.transform, npc.Name, npc.who != null ? npc.who.num : -1); return; }
                var cr = t.GetComponentInParent<Together.Animals.Creature>();
                if (cr != null) { var pet = Together.Animals.Pets.Mine.FirstOrDefault(p => p.body == cr); Toggle(cr.transform, pet != null && !string.IsNullOrWhiteSpace(pet.name) ? pet.name : "the " + (cr.species != null ? cr.species.name : "animal"), -1); return; }
                var thing = t.GetComponentInParent<Placed>();
                // a thing of the house or the street (a bicycle, a ball, a chair): the waypoint is on the thing, and goes where it goes
                if (thing != null && thing.Bounds.size.magnitude < 3f) { Toggle(thing.transform, "the " + Together.Player.Inventory.NameOf(thing.catalogueId, thing.label), -1); return; }
                var near = Near(h.point, 3f); if (near != null) { Remove(near); return; }
                OnSpot(h.point); return;
            }
            Toasts.Say("star", "Nothing there to mark: look at the ground, a person or a thing.");
        }
        static void Toggle(Transform t, string name, int person) { var had = Of(t); if (had != null) Remove(had); else On(t, name, person); }

        // ------------------------------------------------------------------ every frame

        /// <summary>The way on foot to the current waypoint, as points of the world (x, z); null while there is none. On the
        /// street's land it goes round the houses, fences and hedges and through the gates (Town/FootWays.cs); beyond
        /// it, by the town's streets and bridges, which go round the street's land; the two are joined at the street's edge.</summary>
        public static List<Vector2> Route { get; private set; }
        static Waypoint _routeFor, _jobFor, _huntFor; static Task<List<Vector2>> _routeJob; static Vector2 _routeFrom, _routeTo, _nearFrom, _nearTo; static float _routeAt = -99f, _nearAt = -99f;
        // which parts the way has (0: the town's ways only, 1: the street's only, 2: off the street's land and on through the
        // town, 3: through the town and onto the street's land); the town's part; where the two meet; and the looking
        // for that, a few spots of the street's edge a frame
        static int _routeKind = -1, _jobKind, _huntKind, _hunted, _routeMap = -1; static bool _routeStale;
        static List<Vector2> _town; static FootWays.Exit _exit, _jobExit; static IEnumerator<FootWays.Exit?> _hunt;
        static FootWays.Exit _huntBest; static float _huntBestLong; static int _huntFound, _huntSince;
        /// <summary>For checking: how many ways have been worked out.</summary>
        public static int Routes { get; private set; }
        /// <summary>For checking: which parts the way shown has (see above; -1 with no way).</summary>
        public static int RouteKind => Route == null ? -1 : _routeKind;

        public static void Tick(Vector3 me, bool flying)
        {
            var net = NetGame.Instance; bool changed = false;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var w = All[i];
                if (w.moving)
                {
                    if (w.follow == null) { Drop(w); Tell("Waypoint gone", Cap(w.name) + " is not here any more."); changed = true; continue; }
                    string why = null;
                    if (w.person >= 0)
                    {
                        why = NameRule.Why((byte)w.person);
                        if (why == null && NpcDoc.IsPerson(w.person)) { var n = Npc.ByNum(w.person); if (n == null || !n.Present) why = "away"; }
                    }
                    if (!w.follow.gameObject.activeInHierarchy && why == null) why = "away";
                    if ((why != null) != w.quiet)
                    {
                        w.quiet = why != null; changed = true;
                        if (w.quiet) Tell("Waypoint quiet", Cap(w.name) + " is " + why + ". It comes back when they can be seen again."); else Tell("Waypoint back", Cap(w.name));
                    }
                    w.why = why;
                    if (!w.quiet) w.spot = w.follow.position;
                }
                else if (!w.watched && new Vector2(w.spot.x - me.x, w.spot.z - me.z).magnitude < 3.2f && Mathf.Abs(w.spot.y - me.y) < 6f) { Drop(w); Tell("You're there", Cap(w.name)); changed = true; }
            }
            if (changed) Changed?.Invoke();
            Ways(me, flying);
        }

        /// <summary>Where the way over the ground leads to: the spot itself, or for one under the ground the way down to it.</summary>
        static Vector3 Goal(Waypoint w) => Together.World.Deep.StationAt(w.spot + Vector3.up * 0.5f) is Together.World.Deep.Station s ? s.Front : w.spot;

        static void Ways(Vector3 me, bool flying)
        {
            // (under the ground the way goes on from the station one is in, or comes to next)
            var body = Together.Media.Radio.LocalPlayer(); var station = Below(me, body); if (station != null) { me = station.Front; flying = false; }
            var cur = Current; var land = Together.Town.Town.One != null ? Together.Town.Town.One.Land : null;
            if (_routeJob != null && _routeJob.IsCompleted)
            {
                if (_jobFor == cur && cur != null && !flying && !_routeJob.IsFaulted)
                {
                    _town = _routeJob.Result; _routeKind = _jobKind; Tells(cur, _town != null ? _jobLegs : null); _exit = _jobExit; _routeFor = cur; _routeMap = FootWays.Version; _routeStale = false;
                    Join(me, cur);
                }
                _routeJob = null; _jobFor = null;
            }
            if (cur == null || land == null || flying) { Route = null; Legs.Clear(); _routeFor = null; _hunt = null; _town = null; return; }
            FootWays.Want();
            if (_routeFor != cur && Route != null) Route = null;
            if (_hunt != null && _huntFor != cur) _hunt = null;
            if (_routeJob != null) return;
            if (_hunt != null) { Hunt(me, cur, land); return; }
            var goal = Goal(cur); Vector2 from = MapPaint.XZ(me), to = MapPaint.XZ(goal);
            bool street = FootWays.Ready, sa = FootWays.OnStreet(me), sb = FootWays.OnStreet(goal);
            if (!street && (sa || sb) && FootWays.Coming) return;      // (the street's map is being drawn: the way waits for it)
            int kind = !street ? 0 : sa && sb ? 1 : sa ? 2 : sb ? 3 : 0;
            // (on the way by train: it stays as it is, unless one goes somewhere else than it says)
            if (station != null && Route != null && _routeFor == cur && !_routeStale && (to - _routeTo).magnitude < 10f && Passes(station, Train(body), out _)) return;
            bool same = _routeFor == cur && kind == _routeKind && _routeMap == FootWays.Version && !_routeStale;
            if (same && kind != 1 && (from - _routeFrom).magnitude < 14f && (to - _routeTo).magnitude < 10f)
            {
                // the street's part follows every few steps (it costs next to nothing); the town's part is kept
                if (((kind == 2 && (from - _nearFrom).magnitude > 2.5f) || (kind == 3 && (to - _nearTo).magnitude > 2f)) && Time.unscaledTime - _nearAt > 0.4f) Join(me, cur);
                return;
            }
            if (kind == 1)
            {
                if (same && (from - _nearFrom).magnitude < 2.5f && (to - _nearTo).magnitude < 2f) return;
                if (Time.unscaledTime - _nearAt < (Route == null && same ? 1.5f : 0.4f)) return;
                _routeKind = 1; _routeFor = cur; _routeMap = FootWays.Version; _routeStale = false; _town = null; Legs.Clear(); _routeFrom = from; _routeTo = to;
                Join(me, cur);
                return;
            }
            if (Time.unscaledTime - _routeAt < 1.5f) return;
            _routeAt = Time.unscaledTime; _routeFrom = from; _routeTo = to;
            // (out in the town the way goes round the street's land, which the town's ways know nothing of)
            if (kind == 0) { TownPart(cur, 0, default, PlanDoc.Plan(me), PlanDoc.Plan(goal), land, sa || sb ? null : FootWays.Land); return; }
            // where the street's land is left (or come onto): looked for from the end that is on it
            _hunt = FootWays.ExitsFrom(kind == 2 ? me : goal, PlanDoc.Plan(kind == 2 ? goal : me)).GetEnumerator(); _huntFor = cur; _huntKind = kind; _hunted = 0; _huntFound = 0; _huntSince = 0;
            Hunt(me, cur, land);
        }

        /// <summary>Looking along the street's edge for where the way crosses it: the spots come nearest the straight
        /// line first, and of the first few the map reaches, the one that makes the shortest way is taken (the nearest
        /// by the straight line may be the far side of a hedge from here).</summary>
        static void Hunt(Vector3 me, Waypoint cur, TownLand land)
        {
            double until = Time.realtimeSinceStartupAsDouble + 0.0015;
            Vector2 town = PlanDoc.Plan(_huntKind == 2 ? Goal(cur) : me);
            while (true)
            {
                bool over = _hunted++ > 120 || (_huntFound > 0 && (_huntFound >= 5 || _huntSince++ > 24)) || !_hunt.MoveNext();
                if (over)
                {
                    _hunt = null;
                    if (_huntFound > 0)
                    {
                        var x = _huntBest;
                        if (_huntKind == 2) TownPart(cur, 2, x, x.beyond, PlanDoc.Plan(Goal(cur)), land, FootWays.Land); else TownPart(cur, 3, x, PlanDoc.Plan(me), x.beyond, land, FootWays.Land);
                        return;
                    }
                    // (no spot of the edge that the map reaches from there: no way on foot to show, until something moves)
                    _town = null; _routeKind = _huntKind; _routeFor = cur; _routeMap = FootWays.Version; _routeStale = false; Route = null;
                    return;
                }
                var got = _hunt.Current;
                if (got != null && land.Walkable(got.Value.beyond))
                {
                    float l = (got.Value.beyond - town).magnitude; var c = got.Value.corners;
                    for (int i = 1; i < c.Length; i++) l += (c[i] - c[i - 1]).magnitude;
                    if (_huntFound++ == 0 || l < _huntBestLong) { _huntBest = got.Value; _huntBestLong = l; }
                }
                if (Time.realtimeSinceStartupAsDouble > until) return;      // (more of the edge next frame)
            }
        }

        /// <summary>The town's part of the way is worked out (on another thread: the whole island is looked over).</summary>
        static void TownPart(Waypoint cur, int kind, FootWays.Exit exit, Vector2 a, Vector2 b, TownLand land, PlanDoc.Rect4? around)
        {
            _jobFor = cur; _jobKind = kind; _jobExit = exit; _jobLegs = null; float pace = Pace(Together.Media.Radio.LocalPlayer());
            _routeJob = Task.Run(() =>
            {
                var legs = new List<Leg>(); var r = Overland(land, a, b, around, pace, legs); if (r == null || r.Count < 2) return null; _jobLegs = legs;
                var o = new List<Vector2>(r.Count + 1); foreach (var p in r) o.Add(MapPaint.XZ(p));
                if ((o[o.Count - 1] - MapPaint.XZ(b)).magnitude > 1f) o.Add(MapPaint.XZ(b));
                return o;
            });
        }

        /// <summary>The way is put together from its parts; the street's part is worked out here, from where I (or they) are now.</summary>
        static void Join(Vector3 me, Waypoint cur)
        {
            _nearAt = Time.unscaledTime; _nearFrom = MapPaint.XZ(me); _nearTo = MapPaint.XZ(Goal(cur));
            List<Vector2> o = null; Vector2 to = MapPaint.XZ(Goal(cur));
            void Add(Vector3[] corners) { foreach (var c in corners) { var p = MapPaint.XZ(c); if (o.Count == 0 || (o[o.Count - 1] - p).sqrMagnitude > 0.0025f) o.Add(p); } }
            if (_routeKind == 0) o = _town;
            else if (_routeKind == 1)
            {
                var s = FootWays.Along(me, Goal(cur), out _);
                if (s != null) { o = new List<Vector2>(s.Length + 1); Add(s); if ((o[o.Count - 1] - to).magnitude > 0.6f) o.Add(to); }
            }
            else if (_routeKind == 2 && _town != null)
            {
                var s = FootWays.Along(me, _exit.on, out bool whole);
                if (s != null && whole) { o = new List<Vector2>(s.Length + _town.Count); Add(s); o.AddRange(_town); }
                else _routeStale = true;      // (the way to where it left the street's land is gone: looked for again)
            }
            else if (_routeKind == 3 && _town != null)
            {
                var s = FootWays.Along(_exit.on, Goal(cur), out _);
                if (s != null) { o = new List<Vector2>(_town.Count + s.Length + 1); o.AddRange(_town); Add(s); if ((o[o.Count - 1] - to).magnitude > 0.6f) o.Add(to); }
            }
            Route = o != null && o.Count >= 2 ? o : null;
            if (Route != null) Routes++;
        }

        /// <summary>How far the way still is from here along its line (or straight, with no way).</summary>
        public static float Far(Waypoint w, Vector3 me) => new Vector3(w.spot.x - me.x, w.spot.y - me.y, w.spot.z - me.z).magnitude;

        // ------------------------------------------------------------------ the beam of light on each

        static Mesh _column; static Shader _beam;
        static Mesh Column()
        {
            if (_column != null) return _column;
            const int N = 14; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float a = i / (float)N * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d); n.Add(d); uv.Add(new Vector2(0.12f, 0)); v.Add(d * 0.45f + Vector3.up); n.Add(d); uv.Add(new Vector2(1, 0));
            }
            for (int i = 0; i < N; i++) { int k = i * 2; t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k + 2); t.Add(k + 1); t.Add(k + 3); }
            _column = new Mesh { name = "Waypoint beam" }; _column.SetVertices(v); _column.SetNormals(n); _column.SetUVs(0, uv); _column.SetTriangles(t, 0); _column.RecalculateBounds();
            return _column;
        }

        /// <summary>The beams stand where their waypoints are, as wide as they need to be to be seen from where the camera is.</summary>
        public static void Beams(Camera cam)
        {
            if (cam == null || NetGame.Headless) return;
            foreach (var w in All)
            {
                if (w.quiet) { if (w.beam != null && w.beam.activeSelf) w.beam.SetActive(false); continue; }
                if (w.beam == null)
                {
                    _beam ??= Resources.Load<Shader>("Shaders/Beam") ?? Shader.Find("Together/Beam"); if (_beam == null) continue;
                    w.beam = new GameObject("Waypoint beam"); UnityEngine.Object.DontDestroyOnLoad(w.beam);
                    w.beam.AddComponent<MeshFilter>().sharedMesh = Column(); var mr = w.beam.AddComponent<MeshRenderer>();
                    w.beamMat = new Material(_beam); w.beamMat.SetColor("_Color", w.colour); w.beamMat.SetFloat("_Strength", 1.5f);
                    mr.sharedMaterial = w.beamMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                }
                if (!w.beam.activeSelf) w.beam.SetActive(true);
                float far = (cam.transform.position - w.spot).magnitude, wide = Mathf.Clamp(far * 0.012f, 0.3f, 14f);
                w.beam.transform.SetPositionAndRotation(w.spot + Vector3.down * 0.3f, Quaternion.identity); w.beam.transform.localScale = new Vector3(wide, Mathf.Clamp(far * 0.5f, 40f, 400f), wide);
            }
        }

        // ------------------------------------------------------------------ telling the others

        static NetGame _hooked;
        [Serializable] class Sent { public string name; public float x, y, z; public int person = -1; }
        public static void Hook()
        {
            var net = NetGame.Instance; if (net == null || _hooked == net) return; _hooked = net;
            net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind != "waypoint" || from == net.MyId) return;
                Sent s; try { s = JsonUtility.FromJson<Sent>(header); } catch { return; }
                if (s == null) return; string who = net.NameOf(from) ?? "Somebody";
                Waypoint w = s.person >= 0 ? OnPerson(s.person, false) : OnSpot(new Vector3(s.x, s.y, s.z), s.name, false);
                if (w == null) { Tell(who + " shared a waypoint", "It is on somebody whose name is hidden from you just now."); return; }
                w.from = who; Tell(who + " shared a waypoint", Cap(w.name));
            };
        }
        /// <summary>Everyone in the room gets this waypoint too (on a person: only if they may see that person's name).</summary>
        public static bool Share(Waypoint w)
        {
            var net = NetGame.Instance; if (w == null || w.quiet || net == null || !net.InRoom) return false;
            var s = new Sent { name = w.name, x = w.spot.x, y = w.spot.y, z = w.spot.z, person = w.person };
            net.SendEnvelope(NetGame.Everyone, "waypoint", JsonUtility.ToJson(s)); Tell("Waypoint shared", Cap(w.name) + ": everyone here has it now"); return true;
        }
    }
}
