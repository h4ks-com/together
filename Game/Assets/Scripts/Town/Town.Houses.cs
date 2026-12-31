using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>The houses that are built stone by stone (CanalHouse): four versions each, from everything to the bare shape, and
    /// what stands in them that is real: goods in the shop windows, the shops' names, the steps one can walk up.</summary>
    public partial class Town
    {
        Material _house, _pane; Material[] _both;
        public static float FullAt = 55f, GoodAt = 135f, PlainAt = 620f, LandFar = 4200f;
        static bool Built(TownPlan.Building b) => b.style == TownPlan.Style.canal || b.style == TownPlan.Style.church || b.style == TownPlan.Style.shore;
        static List<Spot> BuildOne(TownPlan.Building b, int det, float[] hid, Mason m, bool solid = false) => b.style == TownPlan.Style.shore ? ShoreHouse.Make(b, det, hid, m, solid).spots : b.style == TownPlan.Style.church ? Church.Make(b, det, m, solid).spots : CanalHouse.Make(b, det, hid, m, solid).spots;
        void HouseMaterials()
        {
            Letters.Ready(); _house = new Material(Resources.Load<Shader>("Shaders/TownHouse")); _house.SetTexture("_SkinA", Resources.Load<Texture2DArray>("Town/skins_a")); _house.SetTexture("_SkinB", Resources.Load<Texture2DArray>("Town/skins_b")); _house.SetTexture("_Rooms", Resources.Load<Texture2DArray>("Town/rooms"));
            _pane = new Material(Resources.Load<Shader>("Shaders/TownPane")); _both = new[] { _house, _pane };
        }
        class Made { public House h; public int det; public Mason m; public List<Spot> spots; }
        readonly Queue<Made> _built = new Queue<Made>(); readonly object _builtGate = new object(); int _building;

        void AskHouse(House h, int det)
        {
            h.ask[det] = true; _building++; var b = h.b; b.cold = b.style == TownPlan.Style.shore && !Lived(b.id); var hid = Hidden(b);
            Task.Run(() => { var r = new Made { h = h, det = det }; try { var m = new Mason(); r.spots = BuildOne(b, det, hid, m); r.m = m.Pack(); } catch (Exception e) { Debug.LogWarning("[Town] " + b.id + ": " + e); } lock (_builtGate) _built.Enqueue(r); });
        }
        void House4(House h, float d)
        {
            if (h.b.style == TownPlan.Style.church) d *= 0.42f; else if (h.b.style == TownPlan.Style.shore && d > LandFar) { if (h.mr.enabled) h.mr.enabled = false; return; } if (h.indoor != null && d < GoodAt) { Hollow(h, d); return; } int want = d < FullAt ? 3 : d < GoodAt ? 2 : d < PlainAt ? 1 : 0; if (h.lod[want] == null && !h.ask[want] && _building < (want == 3 ? 20 : 14)) AskHouse(h, want); if (h.lod[0] == null && !h.ask[0] && _building < 30) AskHouse(h, 0);
            int show = -1; for (int i = want; i >= 0 && show < 0; i--) if (h.lod[i] != null) show = i; for (int i = want + 1; i < 4 && show < 0; i++) if (h.lod[i] != null) show = i; var me = show < 0 ? null : h.lod[show];
            if (h.mf.sharedMesh != me) { h.mf.sharedMesh = me; if (me != null) { if (me.subMeshCount > 1) h.mr.sharedMaterials = _both; else h.mr.sharedMaterial = _house; h.mr.shadowCastingMode = show > 0 ? ShadowCastingMode.On : ShadowCastingMode.Off; } } if (h.mr.enabled != (me != null)) h.mr.enabled = me != null;
            // close by, the next plainer version throws the shadow: the same shape to the sun, a quarter of the work
            bool own = show == 3 && h.lod[2] != null; if (own && h.shade == null) Shade(h); if (h.shade != null) { var sm = own ? h.lod[2] : null; if (h.shade.sharedMesh != sm) { h.shade.sharedMesh = sm; h.mr.shadowCastingMode = own || show <= 0 ? ShadowCastingMode.Off : ShadowCastingMode.On; } }
            if (want == 3 && h.lod[3] != null && h.lod[2] == null && !h.ask[2] && _building < 14) AskHouse(h, 2);
            void Drop(int i) { if (h.lod[i] != null && i != show) { Destroy(h.lod[i]); h.lod[i] = null; } } if (d > FullAt + 25) Drop(3); if (d > GoodAt + 50) Drop(2); if (d > PlainAt + 80 || d < GoodAt - 90) Drop(1);
            if (show == 3 && h.extras == null && h.spots != null) Extras(h); else if (h.extras != null && d > FullAt + 12) { Destroy(h.extras); h.extras = null; }
        }
        /// <summary>A house whose rooms stand: its walls with real holes for windows and doors.</summary>
        void Hollow(House h, float d)
        {
            var n = h.indoor; bool near = d < FullAt; var me = near ? n.fullMesh : n.plainMesh; if (h.mf.sharedMesh != me) { h.mf.sharedMesh = me; if (me.subMeshCount > 1) h.mr.sharedMaterials = _both; else h.mr.sharedMaterials = new[] { _house }; } h.mr.enabled = true;
            if (h.shade == null) Shade(h); var sm = near ? n.plainMesh : null; if (h.shade.sharedMesh != sm) h.shade.sharedMesh = sm; var cast = near ? ShadowCastingMode.Off : ShadowCastingMode.On; if (h.mr.shadowCastingMode != cast) h.mr.shadowCastingMode = cast;
            if (near && h.extras == null) { h.spots ??= n.spots; Extras(h); } else if (h.extras != null && d > FullAt + 12) { Destroy(h.extras); h.extras = null; }
            if (d < FullAt - 10) for (int i = 1; i < 3; i++) if (h.lod[i] != null && !h.ask[i]) { Destroy(h.lod[i]); h.lod[i] = null; }
        }
        void Shade(House h) { var g = new GameObject("Its shadow"); g.transform.SetParent(h.go.transform, false); h.shade = g.AddComponent<MeshFilter>(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _house; r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; }
        void TakeHouses(float until)
        {
            while (Time.realtimeSinceStartup < until)
            {
                using var tookHere = Hitches.Took("houses' shapes"); Made r; lock (_builtGate) { if (_built.Count == 0) return; r = _built.Dequeue(); } _building--; r.h.ask[r.det] = false; if (r.m == null || r.h.go == null) continue; if (r.h.lod[r.det] != null) Destroy(r.h.lod[r.det]); r.h.lod[r.det] = r.m.Make("house"); if (r.det == 3) r.h.spots = r.spots; Turn(r.h, Together.Fly.Drone.Eye);
            }
        }
        /// <summary>For the test: how many are drawn at a level, what is still being built, what stands in the windows.</summary>
        public int HouseCount(int det) { int n = 0; foreach (var h in _list) if (h.lod != null && h.lod[det] != null && h.mf.sharedMesh == h.lod[det]) n++; return n; }
        public int Waiting => _building + _making + _windows.Count;
        public string InWindows() { int n = 0, goods = 0, words = 0, shelves = 0, empty = 0; foreach (var h in _list) if (h.extras != null && h.extras.activeSelf) { n++; foreach (var s in h.spots) if (s.what == Spot.Is.Goods) shelves++; foreach (Transform c in h.extras.transform) if (c.GetComponentInChildren<TextMesh>() != null) words++; else goods++; if (h.extras.transform.childCount == 0 && h.spots.Exists(s => s.what == Spot.Is.Goods)) empty++; } return $"{n} houses with their things in: {goods} goods on {shelves} shelves, {words} signs, {empty} stores empty"; }
        /// <summary>The steps and landings of a house, as solid blocks.</summary>
        static void Solids(GameObject go, List<Spot> spots) { foreach (var s in spots) if (s.what == Spot.Is.Solid) { var c = go.AddComponent<BoxCollider>(); c.center = s.at; c.size = s.size; } }
        static List<Spot> StepsOf(TownPlan.Building b) { try { return BuildOne(b, b.style == TownPlan.Style.church ? 1 : 2, null, new Mason { dry = true }, true); } catch (Exception e) { Debug.LogWarning("[Town] steps of " + b.id + ": " + e.Message); return new List<Spot>(); } }

        void Extras(House h)
        {
            var root = new GameObject("In the windows"); root.SetActive(false); root.transform.SetParent(h.go.transform, false); h.extras = root; _windows.Add(new Dressing { h = h, root = root, work = SetOut(h, root, h.spots) });
        }
        // Nothing of it all at once: the houses wait their turn, the nearest first, and a house's things are set out a few a frame, asleep, and are there all together when
        // the last one stands. (At FullAt they are some 55 m off: what is in a window can't be told yet.)
        sealed class Dressing { public House h; public GameObject root; public IEnumerator work; }
        readonly List<Dressing> _windows = new List<Dressing>(); Dressing _dressing;
        void DressWindows(float until, Vector3 eye)
        {
            while (_windows.Count > 0 && Time.realtimeSinceStartup < until)
            {
                var w = _dressing;
                if (w == null) { float least = float.MaxValue; for (int i = _windows.Count - 1; i >= 0; i--) { var q = _windows[i]; if (q.root == null || q.h.go == null || q.h.extras != q.root) { _windows.RemoveAt(i); continue; } float d = Distance(q.h, eye); if (d < least) { least = d; w = q; } } if (w == null) return; _dressing = w; }
                bool more = false; if (w.root != null && w.h.go != null && w.h.extras == w.root) try { using (Hitches.Took("goods in the windows", w.h.b.id)) more = w.work.MoveNext(); } catch (Exception e) { Debug.LogWarning("[Town] in the windows of " + w.h.b.id + ": " + e); if (w.root != null) w.root.SetActive(true); }
                if (!more) { _windows.Remove(w); _dressing = null; } else if (w.work.Current != null) return;      // (its models are still being read from the disk)
            }
        }
        static readonly object Reading = new object();
        IEnumerator SetOut(House h, GameObject root, List<Spot> spots)
        {
            // the models first, read in the background
            foreach (var s in spots) if (s.what == Spot.Is.Goods) { var t = Fitter.TradeBy(s.text); if (t != null) foreach (var id in t.goods) StreetBuilder.Here(id); }
            foreach (var s in spots) if (s.what == Spot.Is.Goods) { var t = Fitter.TradeBy(s.text); if (t != null) foreach (var id in t.goods) while (!StreetBuilder.Here(id)) yield return Reading; }
            foreach (var s in spots)
            {
                if (s.what == Spot.Is.Words) { var q = Quaternion.LookRotation(h.go.transform.TransformDirection(Vector3.back)); Supermarket.Words(root.transform, s.text, h.go.transform.TransformPoint(s.at), q, s.n == 1 ? 0.045f : s.n == 2 ? Mathf.Min(0.085f, 0.62f / Mathf.Max(4, s.text.Length)) : Mathf.Min(0.26f, s.size.x / Mathf.Max(4, s.text.Length) * 1.5f), s.c); yield return null; }
                else if (s.what == Spot.Is.Goods) { var g = Goods(h, root.transform, s); while (g.MoveNext()) yield return null; }
            }
            root.SetActive(true);
        }
        static readonly Dictionary<string, Bounds> _sizes = new Dictionary<string, Bounds>();
        static Bounds SizeOf(GameObject prefab)
        {
            if (_sizes.TryGetValue(prefab.name, out var got)) return got; var b = new Bounds(); bool any = false; var w = prefab.transform.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>()) { if (mf.sharedMesh == null) continue; var m = w * mf.transform.localToWorldMatrix; var q = mf.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var p = m.MultiplyPoint3x4(q.center + Vector3.Scale(q.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; } } }
            return _sizes[prefab.name] = b;
        }
        /// <summary>Sets a shelf of a shop window out with real things from its trade, side by side, what fits.</summary>
        IEnumerator Goods(House h, Transform root, Spot s)
        {
            var t = Fitter.TradeBy(s.text); if (t == null) yield break; float x = -s.size.x / 2, end = s.size.x / 2; var d = new Dice(h.b.seed + s.n * 31); int at = s.n * 2 + d.I(3);
            for (int i = 0; i < 14 && x < end - 0.08f; i++)
            {
                var p = StreetBuilder.Prefab(t.goods[(at + i) % t.goods.Length]); if (p == null) continue; var b = SizeOf(p); if (b.size.y > s.size.y || b.size.z > s.size.z * 2.1f || x + b.size.x > end) continue; var go = Instantiate(p, root); foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c); foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                go.transform.localRotation = p.transform.localRotation; go.transform.localPosition = new Vector3(s.at.x + x + b.size.x / 2 - b.center.x, s.at.y - b.min.y, s.at.z - b.center.z); x += b.size.x + d.R(0.07f, 0.20f); yield return null;
            }
        }
    }
}
