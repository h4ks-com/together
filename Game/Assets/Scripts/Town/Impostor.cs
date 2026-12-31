using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>A thing seen from far off as pictures of itself: drawn once, when the island goes up, from 8 sides at 5 heights
    /// (its colour, and which way each bit of it faces), then shown as a card turned to the eye and lit by the town's light
    /// of the moment (TownImpostor.shader). Trees, lamps, benches and the rest keep their real outline all the way out,
    /// for the cost of two triangles each.</summary>
    public class Impostor
    {
        public const int Cols = 8, Rows = 5;
        static readonly float[] Heights = { 0, 20, 40, 60, 80 };      // degrees above level
        public RenderTexture colour, facing; public MaterialPropertyBlock props; public float radius; public int px;
        static Material _bake, _draw; static Mesh _card;

        public static Material Material { get { if (_draw == null) { _draw = Town.Instanced("Shaders/TownImpostorInstanced", "Shaders/TownImpostor"); _draw.name = "town impostors"; } return _draw; } }
        public static Mesh Card
        {
            get
            {
                if (_card != null) return _card;
                _card = new Mesh { name = "impostor card", vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) }, uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }, triangles = new[] { 0, 2, 1, 0, 3, 2 } };
                _card.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f); return _card;
            }
        }

        /// <summary>Pictures of a mesh painted by its corners (the town's own kind), px pixels a side for each view.</summary>
        public static Impostor Make(Mesh m, int px)
        {
            if (m == null || m.vertexCount == 0) return null;
            if (_bake == null) { var sh = Resources.Load<Shader>("Shaders/ImpostorBake"); if (sh == null) return null; _bake = new Material(sh); }
            var b = m.bounds; float r = Mathf.Max(0.05f, b.extents.magnitude * 1.03f);
            RenderTexture Pic(bool light, string what)
            {
                var t = new RenderTexture(px * Cols, px * Rows, light ? 24 : 0, RenderTextureFormat.ARGB32, light ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear)
                { useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, name = $"{m.name} from far off: {what}" };
                t.Create(); return t;
            }
            var im = new Impostor { colour = Pic(true, "colour"), facing = Pic(false, "facing"), radius = r, px = px };
            var cmd = new CommandBuffer { name = "impostor of " + m.name };
            cmd.SetRenderTarget(new RenderTargetIdentifier[] { im.colour, im.facing }, im.colour.depthBuffer);
            cmd.ClearRenderTarget(true, true, Color.clear);
            var proj = Matrix4x4.Ortho(-r, r, -r, r, 0.01f, r * 4f);      // (the command buffer turns it to the graphics card's own way)
            for (int row = 0; row < Rows; row++)
                for (int col = 0; col < Cols; col++)
                {
                    float az = col * Mathf.PI * 2 / Cols, el = Heights[row] * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));      // from the thing to the eye
                    var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(b.center + dir * r * 2f, Quaternion.LookRotation(-dir, Vector3.up), Vector3.one).inverse;
                    cmd.SetViewport(new Rect(col * px, row * px, px, px));
                    cmd.SetViewProjectionMatrices(view, proj);
                    for (int s = 0; s < m.subMeshCount; s++) cmd.DrawMesh(m, Matrix4x4.identity, _bake, s, 0);
                }
            cmd.GenerateMips(im.colour); cmd.GenerateMips(im.facing);
            Graphics.ExecuteCommandBuffer(cmd); cmd.Release();
            im.props = new MaterialPropertyBlock();
            im.props.SetTexture("_Albedo", im.colour); im.props.SetTexture("_Normal", im.facing);
            im.props.SetVector("_Card", new Vector4(b.center.x, b.center.y, b.center.z, r));
            // (the town's trees lean in the same wind as their real shapes, which hang by their corners: Painted.shader)
            string id = m.name; if (id.Contains("tree") || id.Contains("palm") || id.Contains("pine") || id.Contains("cypress")) im.props.SetFloat("_Sway", 0.24f);
            im.props.SetFloat("_Px", px); im.props.SetFloat("_MaxLod", Mathf.Max(0, Mathf.Log(px, 2) - 3));
            return im;
        }

        public void Drop() { if (colour != null) colour.Release(); if (facing != null) facing.Release(); Object.Destroy(colour); Object.Destroy(facing); }

        /// <summary>For the test: a T (a pole with a wide plate on top, red in front of a blue board behind) drawn as pictures:
        /// the plate must come out at the top of the level view, the red in front of the blue.</summary>
        public static string SelfTest()
        {
            var m = new Mesh { name = "test T" }; var v = new System.Collections.Generic.List<Vector3>(); var c = new System.Collections.Generic.List<Color32>(); var t = new System.Collections.Generic.List<int>();
            void Box(Vector3 lo, Vector3 hi, Color32 col)
            {
                int o = v.Count; for (int k = 0; k < 8; k++) { v.Add(new Vector3((k & 1) == 0 ? lo.x : hi.x, (k & 2) == 0 ? lo.y : hi.y, (k & 4) == 0 ? lo.z : hi.z)); c.Add(col); }
                int[] f = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 }; foreach (int i in f) t.Add(o + i);
            }
            Box(new Vector3(-0.3f, 0, -0.3f), new Vector3(0.3f, 9, 0.3f), new Color32(255, 0, 0, 0)); Box(new Vector3(-3, 9, -0.3f), new Vector3(3, 10, 0.3f), new Color32(255, 0, 0, 0));
            Box(new Vector3(-4, 0, -2.2f), new Vector3(4, 10, -2f), new Color32(0, 0, 255, 0));      // the board behind (the first view looks from +z)
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            var im = Make(m, 64); if (im == null) return "no pictures made";
            var tx = new Texture2D(64, 64, TextureFormat.RGBA32, false, false); var was = RenderTexture.active; RenderTexture.active = im.colour; tx.ReadPixels(new Rect(0, 0, 64, 64), 0, 0); tx.Apply(); RenderTexture.active = was;
            var p = tx.GetPixels32(); Object.Destroy(tx); Object.Destroy(m);
            int Red(int y0, int y1) { int n = 0; for (int y = y0; y < y1; y++) for (int x = 0; x < 64; x++) { var q = p[y * 64 + x]; if (q.r > 128 && q.b < 100) n++; } return n; }
            int top = Red(40, 64), low = Red(0, 24); var mid = p[20 * 64 + 32];      // (the pole at the middle, below the plate)
            im.Drop();
            bool up = top > low * 2, front = mid.r > 128 && mid.b < 100;
            return $"{(up ? "right way up" : "UPSIDE DOWN")} (red {top} px in the top part, {low} in the bottom), {(front ? "near in front" : "FAR IN FRONT")} (middle pixel {mid.r},{mid.g},{mid.b})";
        }

        /// <summary>For the test: how much of the level side view is covered, and whether it is wider at the top than at the
        /// bottom (a tree's crown above its trunk: the pictures are the right way up).</summary>
        public string Check()
        {
            var t = new Texture2D(px, px, TextureFormat.RGBA32, false, true); var was = RenderTexture.active; RenderTexture.active = facing;
            t.ReadPixels(new Rect(0, 0, px, px), 0, 0); t.Apply(); RenderTexture.active = was; var p = t.GetPixels32(); Object.Destroy(t);
            int all = 0, top = 0, low = 0; float wTop = 0, wLow = 0;
            for (int y = 0; y < px; y++) { int w = 0; for (int x = 0; x < px; x++) if (p[y * px + x].a > 128) w++; all += w; if (y >= px / 2) { top += w; wTop = Mathf.Max(wTop, w); } else { low += w; wLow = Mathf.Max(wLow, w); } }
            return $"{all * 100f / (px * px):0}% covered, widest {wTop:0} px above the middle and {wLow:0} px below";
        }
    }
}
