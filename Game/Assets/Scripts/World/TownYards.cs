using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>The fences, walls, quays and jetties of the laid-out towns, set out by squares: each in as much detail as one can see from
    /// where one is, made on other threads, and solid from the start.</summary>
    public sealed class TownYards : MonoBehaviour
    {
        sealed class Square { public TownLay lay; public Vector2 mid; public List<ShoreHouse.Run> runs = new List<ShoreHouse.Run>(); public GameObject go; public MeshFilter f; public MeshRenderer r; public readonly Mesh[] m = new Mesh[4]; public readonly bool[] ask = new bool[4]; public Vector3 at; public float wide; public Mesh bump; }
        readonly List<Square> _all = new List<Square>(); Material _mat; float _next; const float Size = 32f; int _jobs; public static TownYards One { get; private set; }
        public int Lengths { get; private set; } public int Squares => _all.Count; public bool Solid => _all.Count > 0 && _all.All(s => s.bump != null);

        public static void Begin(Transform under, Material mat) { if (One != null || TownLays.All.Length == 0) return; var g = new GameObject("Fences, walls and jetties"); g.transform.SetParent(under, false); One = g.AddComponent<TownYards>(); One._mat = mat; One.Set(); }
        async void Set()
        {
            foreach (var l in TownLays.All)
            {
                List<ShoreHouse.Run> runs = null; try { runs = await Task.Run(() => ShoreHouse.Runs(l)); } catch (System.Exception e) { Debug.LogError("[Towns] what runs between the houses: " + e); } if (this == null || runs == null) return; Lengths += runs.Count;
                foreach (var g in runs.GroupBy(r => (Mathf.FloorToInt(r.Mid.x / Size), Mathf.FloorToInt(r.Mid.y / Size))))
                {
                    var s = new Square { lay = l, mid = new Vector2((g.Key.Item1 + 0.5f) * Size, (g.Key.Item2 + 0.5f) * Size) }; s.runs.AddRange(g); s.go = new GameObject($"{l.name} {g.Key.Item1} {g.Key.Item2}"); s.go.transform.SetParent(transform, false); s.go.transform.SetPositionAndRotation(new Vector3(l.at.x + s.mid.x, l.water, l.at.y + s.mid.y), Quaternion.Euler(0, 180, 0)); s.at = s.go.transform.position; s.wide = Size * 0.7f;
                    if (_mat != null) { s.f = s.go.AddComponent<MeshFilter>(); s.r = s.go.AddComponent<MeshRenderer>(); s.r.sharedMaterial = _mat; s.r.enabled = false; } _all.Add(s);
                }
            }
            foreach (var s in _all.ToArray()) { var q = s; var me = await Town.Town.Bump(() => ShoreHouse.Yard(q.runs, q.mid, 1, true)); if (this == null) { if (me != null) Destroy(me); return; } if (me == null) continue; s.bump = me; s.go.AddComponent<MeshCollider>().sharedMesh = me; }
        }
        async void Ask(Square s, int det)
        {
            s.ask[det] = true; _jobs++; Mason m = null; try { m = await Task.Run(() => ShoreHouse.Yard(s.runs, s.mid, det, false).Pack()); } catch (System.Exception e) { Debug.LogError("[Towns] fences: " + e); } _jobs--; s.ask[det] = false; if (this == null || m == null) return; if (s.m[det] != null) Destroy(s.m[det]); s.m[det] = m.Make("fences"); _next = 0;
        }
        void Update() { using (Hitches.Took("yards")) Every(); }
        void Every()
        {
            if (_mat == null || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.25f; var eye = Together.Fly.Drone.Eye;
            foreach (var s in _all)
            {
                float d = Mathf.Max(0, Vector3.Distance(eye, s.at) - s.wide); int want = d < 26 ? 3 : d < 75 ? 2 : d < 620 ? 1 : 0; if (want == 0) { if (s.r.enabled) s.r.enabled = false; for (int i = 1; i < 4; i++) if (d > 760 && s.m[i] != null) { Destroy(s.m[i]); s.m[i] = null; } continue; }
                if (s.m[want] == null && !s.ask[want] && _jobs < 6) Ask(s, want); int show = want; if (s.m[show] == null) { show = -1; for (int i = want - 1; i > 0 && show < 0; i--) if (s.m[i] != null) show = i; for (int i = want + 1; i < 4 && show < 0; i++) if (s.m[i] != null) show = i; } if (show < 0) continue;
                if (s.f.sharedMesh != s.m[show]) { s.f.sharedMesh = s.m[show]; s.r.shadowCastingMode = show > 1 ? ShadowCastingMode.On : ShadowCastingMode.Off; } if (!s.r.enabled) s.r.enabled = true; if (d > 60 && s.m[3] != null && show != 3) { Destroy(s.m[3]); s.m[3] = null; } if (d > 130 && s.m[2] != null && show != 2) { Destroy(s.m[2]); s.m[2] = null; }
            }
        }
        void OnDestroy() { foreach (var s in _all) { foreach (var m in s.m) if (m != null) Destroy(m); if (s.bump != null) Destroy(s.bump); } if (One == this) One = null; }
    }
}
