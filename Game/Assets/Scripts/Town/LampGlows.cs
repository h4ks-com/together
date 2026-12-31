using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// Every street lamp from afar: a small soft light at its head and a pool of light on the ground under it, all of them one shape and one draw (LampGlow.shader
    /// turns, sizes and fades them). Close by, the lamp's own real light (StreetLamp) takes over over the same meters. Made anew only when a lamp is put up or taken away.
    /// </summary>
    public sealed class LampGlows
    {
        readonly Transform _under; readonly Dictionary<string, Vector3[]> _heads = new Dictionary<string, Vector3[]>(); Mesh _mesh; float _at = -1;
        public LampGlows(Transform under) { _under = under; }
        /// <summary>A lamp came or went: made anew once no other has for a moment.</summary>
        public void Changed() { _at = Time.unscaledTime + 1f; }
        public bool Due => _at >= 0 && Time.unscaledTime > _at;
        /// <summary>Where a kind of lamp shines from, in its own frame.</summary>
        Vector3[] Heads(string kind)
        {
            if (_heads.TryGetValue(kind, out var h)) return h; var l = new List<Vector3>(); var prefab = Together.Build.StreetBuilder.Prefab(kind);
            if (prefab != null) foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("__at_light")) l.Add(Vector3.Scale(prefab.transform.InverseTransformPoint(t.position), prefab.transform.localScale));
            if (l.Count == 0) l.Add(Vector3.up * 2.9f); return _heads[kind] = l.ToArray();
        }
        public void Make(IEnumerable<(string kind, Vector3 at, Quaternion q)> lamps)
        {
            _at = -1; var p = new List<Vector3>(); var uv = new List<Vector3>(); var t = new List<int>();
            void Card(Vector3 c, float what) { int a = p.Count; for (int i = 0; i < 4; i++) { p.Add(c); uv.Add(new Vector3(i == 1 || i == 2 ? 1 : -1, i > 1 ? 1 : -1, what)); } t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a); t.Add(a + 3); t.Add(a + 2); }
            foreach (var (kind, at, q) in lamps) { float high = 2.9f; foreach (var h in Heads(kind)) { Card(at + q * h, 0); high = Mathf.Max(high, h.y); } Card(at + Vector3.up * 0.06f, Mathf.Clamp(high * 1.7f, 4.8f, 8.5f)); }
            if (_mesh == null)
            {
                var shader = Resources.Load<Shader>("Shaders/LampGlow"); if (shader == null || p.Count == 0) return;
                _mesh = new Mesh { name = "lamps from afar" }; var go = new GameObject("Lamps from afar"); go.transform.SetParent(_under, false); go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(shader); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            _mesh.Clear(); _mesh.indexFormat = p.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16; _mesh.SetVertices(p); _mesh.SetUVs(0, uv); _mesh.SetTriangles(t, 0); var b = _mesh.bounds; b.Expand(60f); _mesh.bounds = b;
        }
    }
}
