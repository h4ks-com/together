using UnityEngine;

namespace Together.World
{
    /// <summary>The pictures of the two nearest laid-out towns for whoever draws the ground (TownFloor.hlsl): what each half meter is for and
    /// which way its rows run, how far it is from its edge and from a lane. Two, so that whoever goes from one to the next sees both.</summary>
    public sealed class TownPaint : MonoBehaviour
    {
        sealed class Slot { public TownLay of; public Texture2D use, map; public void Drop() { if (use != null) Destroy(use); if (map != null) Destroy(map); of = null; } }
        static TownPaint _one; readonly Slot[] _slot = { new Slot(), new Slot() }; float _next;
        static readonly int[] Use = { Shader.PropertyToID("_TownUse"), Shader.PropertyToID("_TownUse2") }, Map = { Shader.PropertyToID("_TownMap"), Shader.PropertyToID("_TownMap2") }, At = { Shader.PropertyToID("_TownAt"), Shader.PropertyToID("_TownAt2") }, Size = { Shader.PropertyToID("_TownSize"), Shader.PropertyToID("_TownSize2") };
        public static void Begin(Transform under) { if (_one != null || TownLays.All.Length == 0) return; var g = new GameObject("The towns' ground"); g.transform.SetParent(under, false); _one = g.AddComponent<TownPaint>(); _one.Look(); }
        void Update() { using var tookHere = Hitches.Took("places"); if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 1f; Look(); }
        static float Off(TownLay l, Vector3 eye) { float x = Mathf.Max(0, Mathf.Max(l.X0 - eye.x, eye.x - l.X0 - l.W * TownLay.S)), z = Mathf.Max(0, Mathf.Max(l.Z0 - eye.z, eye.z - l.Z0 - l.H * TownLay.S)); return Mathf.Sqrt(x * x + z * z); }      // (to its nearest side)
        void Look()
        {
            var eye = Together.Fly.Drone.Eye; TownLay a = null, b = null; float na = 1e9f, nb = 1e9f; foreach (var l in TownLays.All) { float d = Off(l, eye) * (l == _slot[0].of || l == _slot[1].of ? 0.85f : 1f); if (d < na) { b = a; nb = na; a = l; na = d; } else if (d < nb) { b = l; nb = d; } }
            // (a town that is drawn already keeps its place: only the other's pictures are made anew)
            if (a == _slot[1].of || b == _slot[0].of) (a, b) = (b, a); Put(0, a); Put(1, b);
        }
        void Put(int i, TownLay l)
        {
            var s = _slot[i]; if (l == s.of) return; s.Drop(); if (l == null) { Shader.SetGlobalVector(Size[i], Vector4.zero); return; } s.of = l; int n = l.W * l.H; var u = new byte[n * 2]; var m = new byte[n * 2]; for (int k = 0; k < n; k++) { u[k * 2] = l.raw[k * 4]; u[k * 2 + 1] = l.raw[k * 4 + 2]; m[k * 2] = l.raw[k * 4 + 1]; m[k * 2 + 1] = l.raw[k * 4 + 3]; }
            Texture2D T(string name, byte[] b, FilterMode f) { var t = new Texture2D(l.W, l.H, TextureFormat.RG16, false, true) { name = name, filterMode = f, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 }; t.SetPixelData(b, 0); t.Apply(false, true); return t; }
            s.use = T("what the ground is for", u, FilterMode.Point); s.map = T("how far from edges and lanes", m, FilterMode.Bilinear);
            Shader.SetGlobalTexture(Use[i], s.use); Shader.SetGlobalTexture(Map[i], s.map); Shader.SetGlobalVector(At[i], new Vector4(l.X0, l.Z0, 1f / ((l.W - 1) * TownLay.S), 1f / ((l.H - 1) * TownLay.S))); Shader.SetGlobalVector(Size[i], new Vector4(l.W, l.H, TownLay.S / 2, 1));
        }
        void OnDestroy() { for (int i = 0; i < 2; i++) { Shader.SetGlobalVector(Size[i], Vector4.zero); _slot[i].Drop(); } _one = null; }
    }
}
