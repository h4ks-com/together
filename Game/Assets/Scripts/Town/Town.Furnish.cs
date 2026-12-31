using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>
    /// What stands in the houses of the big land's towns: beds, tables, dressers, the goods of a shop. Laid out by hand and by rule beforehand
    /// (Resources/World/towns/&lt;town&gt;_inside.json, made by Art/world/towns/inside.py) in each house's own measures, and set in its rooms when
    /// somebody comes to the door. They are things like any other: sat on, opened, cooked on, picked up, moved in build mode. A thing nobody
    /// has touched is nobody's to remember: it goes when its house's rooms go, and stands where it was the next time. One that was moved or
    /// taken away is kept in the arrangement of the world like everything else (its key begins with "V:", the house, and its number).
    /// </summary>
    public partial class Town
    {
        public const string Fitted = "V:";
        public static float ThingsComeAt = 13f, ThingsGoAt = 26f;
        /// <summary>The things of a house are all in, or somebody moved one of them (its id): whoever draws a map of it draws it again.</summary>
        public static event Action<string> ThingsCame;
        struct Fitting { public string item; public Vector3 at; public float yaw; }
        static Dictionary<string, Fitting[]> _fittings; static bool _fittingsAsked;
        static readonly Dictionary<string, GameObject> _models = new Dictionary<string, GameObject>();      // (held on to, so that the next house has them at once)
        readonly HashSet<string> _fetching = new HashSet<string>();      // (on their way: read from the disk, made ready to be bumped into)
        sealed class Fit { public bool busy, all; public int dressed = -1; public readonly List<(Placed p, Renderer[] looks, bool above)> things = new List<(Placed, Renderer[], bool)>(); }
        readonly Dictionary<string, Fit> _fits = new Dictionary<string, Fit>(); readonly Dictionary<string, float> _redraw = new Dictionary<string, float>(); bool _fitHooked; int _fitting;
        /// <summary>For the test: how long each step of furnishing took (milliseconds), and how many things stand.</summary>
        public static readonly List<float> FurnishCost = new List<float>();
        public int ThingsUp { get { int n = 0; foreach (var f in _fits.Values) n += f.things.Count; return n; } }
        /// <summary>Is a house's furniture in (or has it none)?</summary>
        public bool Furnished(string id) => _fittings != null && (!_fittings.ContainsKey(id) || _fits.TryGetValue(id, out var f) && f.all);
        /// <summary>Does anybody live in a house (its furniture is there)? One without stands empty; as long as nothing is read yet, somebody does.</summary>
        public bool Lived(string id) { if (!_fittingsAsked) AskFittings(); return _fittings == null || _fittings.ContainsKey(id); }
        public int FittingsOf(string id) => _fittings != null && _fittings.TryGetValue(id, out var l) ? l.Length : 0;

        public Vector3 FittingAt(string id, int i) { var q = _fittings[id][i]; return Opened.Frame(Building(id)).MultiplyPoint3x4(PlanDoc.World(q.at.x, q.at.y, q.at.z)); }

        async void AskFittings()
        {
            _fittingsAsked = true; var texts = new List<string>(); foreach (var l in TownLays.All) { var t = Resources.Load<TextAsset>(l.file + "_inside"); if (t != null) texts.Add(t.text); }
            var all = await Task.Run(() =>
            {
                var o = new Dictionary<string, Fitting[]>(); float F(JToken t) => (float)t;
                foreach (var s in texts) try { foreach (var h in JObject.Parse(s)) o[h.Key] = h.Value.Select(q => new Fitting { item = (string)q[0], at = new Vector3(F(q[1]), F(q[2]), F(q[3])), yaw = F(q[4]) }).ToArray(); } catch (Exception e) { Debug.LogError("[Town] what stands in the houses can't be read: " + e.Message); }
                return o;
            });
            _fittings = all;
            // (what was made before this was known, with a light in every window)
            foreach (var h in _list) if (h.b.style == TownPlan.Style.shore && h.lod != null && !h.b.cold && !Lived(h.b.id)) { h.b.cold = true; if (!HomeLights.Empty(h.b)) continue; /* (the city's: lived in, to look at, so nothing changes) */ for (int i = 0; i < h.lod.Length; i++) if (h.lod[i] != null && !h.ask[i]) AskHouse(h, i); if (h.indoor != null) RoomsAgain(h); }
        }

        /// <summary>Called with every look at which houses are near (Town.Indoors.cs): what a house one comes to needs is brought, what one leaves behind is cleared.</summary>
        void Furniture(House h, float d, Vector3 eye, bool eyed)
        {
            if (!_fittingsAsked) AskFittings(); if (_fittings == null || !_fittings.TryGetValue(h.b.id, out var list)) return;
            if (!_fitHooked) { _fitHooked = true; HouseLayout.Applied += Touched; }
            _fits.TryGetValue(h.b.id, out var f);
            if (f == null) { if (d < ThingsComeAt && _fitting < 2 && h.indoor != null && !h.coming) { _fits[h.b.id] = f = new Fit { busy = true }; _fitting++; StartCoroutine(Hitches.Each("furnishing a house", Bring(h, h.indoor, f, list), h.b.id)); } return; }
            if (!f.busy && d > ThingsGoAt) { Clear(h.b.id); return; }
            if (eyed && f.all) Dress(h, f, d, eye);
        }

        IEnumerator Bring(House h, Indoor n, Fit f, Fitting[] list)
        {
            string id = h.b.id; bool Gone() => h.indoor != n || !_fits.TryGetValue(id, out var now) || now != f; var clock = new System.Diagnostics.Stopwatch();
            // the models first, read from the disk in the background, and their shapes made ready to be bumped into on other threads
            var want = new HashSet<string>(); foreach (var q in list) { string m = Model(q.item); if (!_models.ContainsKey(m)) want.Add(m); }
            foreach (var m in want)
            {
                while (_fetching.Contains(m)) yield return null; if (Gone()) break; if (_models.ContainsKey(m)) continue; _fetching.Add(m);      // (another house may be fetching the same one just now)
                var ask = Resources.LoadAsync<GameObject>("Catalogue/" + m); while (!ask.isDone) yield return null; var go = ask.asset as GameObject; if (go == null) Debug.LogWarning("[Town] nothing in the catalog called " + m);
                if (go != null) { var ready = Together.World.Solids.Ready(go.GetComponentsInChildren<MeshFilter>(true).Select(f1 => f1.sharedMesh).Where(s => s != null && s.isReadable)); while (!ready.IsCompleted) yield return null; }
                _models[m] = go; _fetching.Remove(m); if (Gone()) break;
            }
            var frame = Opened.Frame(h.b); var turn = frame.rotation; clock.Restart(); var plan = n.w.plan; bool own = h.b.Open;
            for (int i = 0; i < list.Length && !Gone(); i++)
            {
                var q = list[i]; string key = Fitted + id + ":" + i; if (HouseLayout.Has(key) || Placed.All.ContainsKey(key) || !_models.TryGetValue(Model(q.item), out var model) || model == null) continue;
                var at = frame.MultiplyPoint3x4(PlanDoc.World(q.at.x, q.at.y, q.at.z)); if (own && YourHouse.RoomHolding(plan, new Bounds(at + Vector3.up * 0.1f, Vector3.zero)) == null) continue;      // (its rooms were laid out anew: what would stand in a wall is left out)
                Placed p = null; try { p = HouseLayout.Spawn(q.item, key); } catch (Exception e) { Debug.LogError($"[Town] {q.item} in {id}: {e}"); } if (p == null) continue;
                p.transform.SetPositionAndRotation(at, turn * Quaternion.Euler(0, -q.yaw, 0)); p.homePosition = p.transform.position; p.homeRotation = p.transform.rotation; f.things.Add((p, p.GetComponentsInChildren<Renderer>(true), q.at.z > 1.9f));
                if (clock.Elapsed.TotalMilliseconds < 2.0) continue; float ms = (float)clock.Elapsed.TotalMilliseconds; if (FurnishCost.Count < 6000) FurnishCost.Add(ms); if (ms > 30) Debug.Log($"[Town] {q.item} in {id} took {ms:0} ms"); yield return null; clock.Restart();
            }
            _fitting--; f.busy = false; if (Gone()) { Drop(f); yield break; }
            f.all = true; ThingsCame?.Invoke(id);
        }

        static string Model(string item) { int c = item.IndexOfAny(new[] { '@', '#', '~' }); return c < 0 ? item : item.Substring(0, c); }
        /// <summary>From the lane, only what one can see through a window is drawn, and none of it throws a shadow; indoors, all of it.</summary>
        static void Dress(House h, Fit f, float d, Vector3 eye)
        {
            var l = h.go.transform.InverseTransformPoint(eye); bool inside = d < 4f && Mathf.Abs(l.x) < h.b.W / 2 + 1.2f && Mathf.Abs(l.z) < h.b.D / 2 + 1.2f; int now = inside ? 2 : d < 7f || eye.y > h.at.y + 2.2f ? 1 : 0; if (now == f.dressed) return; f.dressed = now;
            foreach (var (p, looks, above) in f.things) { if (p == null || HouseLayout.Has(p.key)) continue; foreach (var r in looks) if (r != null) { r.forceRenderingOff = above && now == 0; r.shadowCastingMode = now == 2 ? ShadowCastingMode.On : ShadowCastingMode.Off; } }
        }

        void Clear(string id) { if (!_fits.TryGetValue(id, out var f)) return; _fits.Remove(id); if (!f.busy) Drop(f); }
        /// <summary>Takes away what nobody touched. What somebody has in hand, or moved, stays theirs.</summary>
        static void Drop(Fit f)
        {
            var net = Net.NetGame.Instance; foreach (var (p, _, _) in f.things) { if (p == null || p.key == null || HouseLayout.Has(p.key) || Player.Hands.Instance != null && Player.Hands.Instance.Carried == p || net != null && net.HeldByOther(p.key)) continue; HouseLayout.Gone(p); }
            f.things.Clear();
        }
        void Touched(HouseLayout.State s)
        {
            if (this == null || s?.key == null || !s.key.StartsWith(Fitted, StringComparison.Ordinal)) return; int c = s.key.LastIndexOf(':'); if (c < 3) return; string id = s.key.Substring(2, c - 2);
            if (Placed.All.TryGetValue(s.key, out var p) && p != null) foreach (var r in p.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = false; r.shadowCastingMode = ShadowCastingMode.On; }
            _redraw[id] = Time.unscaledTime + 1.5f;
        }
        void Redraw() { if (_redraw.Count == 0) return; string due = null; foreach (var k in _redraw) if (Time.unscaledTime > k.Value) due = k.Key; if (due == null) return; _redraw.Remove(due); if (_fits.TryGetValue(due, out var f) && f.all) ThingsCame?.Invoke(due); }

        // ------------------------------------------------------------------ for whoever furnishes them

        /// <summary>Every house of the towns as a furnisher needs it: its rooms, doors, windows, stairs, hearths, posts, how high its roof is over each
        /// spot, and the true measures of the things named. (Art/world/towns/inside.py reads this; -tg-insidedump writes it.)</summary>
        public string DumpInsides(IEnumerable<string> items)
        {
            float R(float v) => Mathf.Round(v * 1000) / 1000; JArray A(params float[] v) => new JArray(v.Select(R)); JArray Q(PlanDoc.Rect4 r) => A(r.x0, r.y0, r.x1, r.y1); var o = new JObject(); var hs = new JObject(); o["houses"] = hs;
            foreach (var b in Plan.buildings)
            {
                if (b.style != TownPlan.Style.shore || !ShoreHouse.Roomy(b)) continue; var w = ShoreHouse.Inside(b, Hidden(b)); var d = w.plan; var t = ShoreHouse.Carpentry(b, w); var j = new JObject { ["kind"] = b.kind, ["name"] = b.name, ["shop"] = b.shop, ["trade"] = b.shop ? ShoreHouse.TradeOf(b) : -1, ["l"] = b.l, ["t"] = b.t, ["seed"] = b.seed }; hs[b.id] = j;
                j["storeys"] = new JArray(d.storeys.Select(s => A(s.z, s.h))); int F(string s) => d.storeys.FindIndex(x => x.id == s);
                j["rooms"] = new JArray(d.rooms.Select(r => { var q = new JObject { ["name"] = r.name, ["f"] = F(r.storey), ["r"] = A(r.x0, r.y0, r.x1, r.y1), ["open"] = r.Bare, ["wall"] = r.wall, ["floor"] = r.floor }; if (r.Bare) { float z = d.StoreyOf(r.storey).z; int nx = Mathf.Max(1, Mathf.RoundToInt(r.W / 0.2f)), ny = Mathf.Max(1, Mathf.RoundToInt(r.D / 0.2f)); q["grid"] = new JArray(Enumerable.Range(0, ny + 1).Select(y => A(Enumerable.Range(0, nx + 1).Select(x => Mathf.Min(9, w.over(Mathf.Lerp(r.x0, r.x1, x / (float)nx), Mathf.Lerp(r.y0, r.y1, y / (float)ny)) - z)).ToArray()))); } return q; }));
                j["openings"] = new JArray(d.openings.Select(p => new JArray(p.kind, F(p.storey), p.axis.ToString(), R(p.pos), R(p.at), R(p.w), R(p.zb), R(p.zt), p.facade ? 1 : 0)));
                j["stairs"] = new JArray(d.stairs.Select(s => { var a = Q(d.Footprint(s)); a.Add(F(s.storey)); a.Add(s.dir); return a; })); j["hatches"] = new JArray(d.hatches.Select(s => { var a = Q(PlanDoc.Footprint(s)); a.Add(F(s.storey)); a.Add(s.dir); return a; }));
                j["hearths"] = new JArray(w.hearths.Select(s => { var a = Q(s.Foot); foreach (float v in new[] { s.z, s.top, s.dir, s.fire ? 1 : 0, s.oven ? 1 : 0 }) a.Add(R(v)); return a; })); j["solid"] = new JArray(t.solid.Select(s => A(-s.max.x, -s.max.z, s.min.y, -s.min.x, -s.min.z, s.max.y)));
            }
            var it = new JObject(); o["items"] = it;
            foreach (var id in items)
            {
                var m = Resources.Load<GameObject>("Catalogue/" + id); if (m == null) { it[id] = null; continue; } var g = Instantiate(m, new Vector3(0, -500, 0), Quaternion.identity); Bounds b = default; bool any = false; foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (!any) b = r.bounds; else b.Encapsulate(r.bounds); any = true; } b.center += Vector3.up * 500;
                // (its boards: every height at which something can stand on it, right across its middle, and how much room there is over each)
                foreach (var c in g.GetComponentsInChildren<Collider>()) c.enabled = false; foreach (var mf in g.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null && mf.sharedMesh.isReadable) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; Physics.SyncTransforms(); List<float> last = null;
                foreach (float u in new[] { -0.32f, 0f, 0.32f }) foreach (float v in new[] { -0.12f, 0.1f }) { var l = new List<float>(); float y = b.max.y - 500 + 0.05f; for (int i = 0; i < 40; i++) { if (!Physics.Raycast(new Vector3(b.center.x + u * b.size.x, y, b.center.z + v * b.size.z), Vector3.down, out var hit, y + 500.01f, ~0, QueryTriggerInteraction.Ignore) || !hit.collider.transform.IsChildOf(g.transform)) break; if (hit.normal.y > 0.9f) l.Add(hit.point.y + 500); y = hit.point.y - 0.004f; } last = last == null ? l : last.Where(h => l.Any(k => Mathf.Abs(k - h) < 0.012f)).ToList(); }
                it[id] = new JObject { ["b"] = A(-b.max.x, -b.max.z, b.min.y, -b.min.x, -b.min.z, b.max.y), ["boards"] = A(last.ToArray()), ["opens"] = g.GetComponentsInChildren<Transform>(true).Any(q => q.name.EndsWith("__open", StringComparison.Ordinal)) }; DestroyImmediate(g);
            }
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
