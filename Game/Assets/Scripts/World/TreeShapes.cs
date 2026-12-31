using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The grown trees (Resources/Trees, made by Art/overhaul/trees: grow.py the shapes, paint.py the leaves and barks): crowns of painted sprigs on
    /// round, ridged wood, with the shade inside worked out beforehand. Each file holds a whole shape and a simpler one. They stand on the skeletons
    /// of the models they take the place of, so trunks are where they were. Forest draws them; Shaders/Tree.hlsl says how they look.
    /// </summary>
    public static class TreeShapes
    {
        [StructLayout(LayoutKind.Sequential)] struct Corner { public Vector3 p; public uint n, c, k; public Vector2 uv; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2)
        };
        sealed class Raw { public Corner[] v; public ushort[] few; public uint[] many; public Bounds box; public Vector4 ball; }

        /// <summary>What a kind is drawn with: its leaves, its bark; how far it keeps its own color from tree to tree, how deep its bark is, how much moss it may have; the sun through its leaves.</summary>
        readonly struct Kind { public readonly string leaf, bark; public readonly float own, deep, moss; public readonly Vector4 thru; public Kind(string leaf, string bark, float own, float deep, float moss, Vector4 thru) { this.leaf = leaf; this.bark = bark; this.own = own; this.deep = deep; this.moss = moss; this.thru = thru; } }
        // (written by Art/overhaul/trees/look_spec.py)
        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
        {
            ["wild_oak_a"] = new Kind("oak", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_oak_b"] = new Kind("oak", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_greatoak"] = new Kind("oak", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["old_oak"] = new Kind("oak", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_beech_a"] = new Kind("beech", "old", 0f, 1.0f, 0.7f, new Vector4(1.18f, 1.1f, 0.36f, 1.45f)),
            ["wild_beech_b"] = new Kind("beech", "old", 0f, 1.0f, 0.7f, new Vector4(1.18f, 1.1f, 0.36f, 1.45f)),
            ["wild_hawthorn"] = new Kind("hawthorn", "plate", 0f, 0.9f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_poplar"] = new Kind("birch", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.2f, 1.1f, 0.38f, 1.25f)),
            ["wild_birch"] = new Kind("birch", "birch", 0f, 0.45f, 0.22f, new Vector4(1.2f, 1.1f, 0.38f, 1.25f)),
            ["wild_rowan"] = new Kind("rowan", "cherry", 0f, 0.6f, 0.45f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_juniper"] = new Kind("juniper", "fiber", 0f, 0.8f, 0.35f, new Vector4(0.95f, 1.0f, 0.5f, 0.4f)),
            ["wild_acacia"] = new Kind("acacia", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_baobab"] = new Kind("round", "smooth", 0f, 0.55f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_kapok"] = new Kind("round", "smooth", 0f, 0.55f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_jungle_a"] = new Kind("jungle", "smooth", 0f, 0.55f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_jungle_b"] = new Kind("jungleb", "smooth", 0f, 0.55f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_scotspine"] = new Kind("pine", "plate", 0f, 0.9f, 0.55f, new Vector4(0.95f, 1.0f, 0.45f, 0.45f)),
            ["wild_isle_pine"] = new Kind("pine", "plate", 0f, 0.9f, 0.55f, new Vector4(0.95f, 1.0f, 0.45f, 0.45f)),
            ["wild_willow"] = new Kind("willow", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_alder"] = new Kind("round", "plate", 0f, 0.9f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_apple"] = new Kind("orchard", "plate", 0f, 0.9f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_pear"] = new Kind("orchard", "plate", 0f, 0.9f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_plum"] = new Kind("orchard", "plate", 0f, 0.9f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_cherry"] = new Kind("cherry", "cherry", 0.85f, 0.6f, 0.45f, new Vector4(1.05f, 0.8f, 0.92f, 1.3f)),
            ["wild_spruce_a"] = new Kind("spruce", "scale", 0f, 0.8f, 0.5f, new Vector4(0.9f, 1.0f, 0.55f, 0.4f)),
            ["wild_spruce_b"] = new Kind("spruce", "scale", 0f, 0.8f, 0.5f, new Vector4(0.9f, 1.0f, 0.55f, 0.4f)),
            ["wild_spruce_c"] = new Kind("spruce", "scale", 0f, 0.8f, 0.5f, new Vector4(0.9f, 1.0f, 0.55f, 0.4f)),
            ["wild_spruce_d"] = new Kind("spruce", "scale", 0f, 0.8f, 0.5f, new Vector4(0.9f, 1.0f, 0.55f, 0.4f)),
            ["wild_larch_bare"] = new Kind("bare", "scale", 1f, 0.8f, 0.5f, new Vector4(1f, 0.9f, 0.8f, 0.2f)),
            ["wild_datepalm"] = new Kind("palm", "palm", 0f, 0.9f, 0.15f, new Vector4(1.15f, 1.08f, 0.42f, 0.95f)),
            ["wild_treefern"] = new Kind("fern", "fiber", 0f, 0.8f, 0.35f, new Vector4(1.15f, 1.1f, 0.4f, 1.15f)),
            ["wild_banana"] = new Kind("banana", "smooth", 0f, 0.55f, 0.55f, new Vector4(1.2f, 1.12f, 0.4f, 1.25f)),
            ["wild_charred"] = new Kind("bare", "plate", 1f, 0.9f, 0.55f, new Vector4(1f, 0.9f, 0.8f, 0.2f)),
            ["wild_hazel"] = new Kind("hazel", "smooth", 0f, 0.55f, 0.55f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["wild_gorse"] = new Kind("gorse", "fiber", 0f, 0.8f, 0.35f, new Vector4(1.05f, 1.02f, 0.5f, 0.45f)),
            ["wild_bramble"] = new Kind("bramble", "cherry", 0f, 0.6f, 0.45f, new Vector4(1.18f, 1.1f, 0.38f, 1.32f)),
            ["street_tree_maple"] = new Kind("maple", "ridge", 0f, 0.95f, 0.85f, new Vector4(1.22f, 1.05f, 0.36f, 1.2f)),
            ["street_tree_cherry"] = new Kind("cherry", "cherry", 0.85f, 0.6f, 0.45f, new Vector4(1.05f, 0.8f, 0.92f, 1.3f)),
            ["street_tree_birch"] = new Kind("birch", "birch", 0f, 0.45f, 0.22f, new Vector4(1.2f, 1.1f, 0.38f, 1.25f)),
            ["city_pine"] = new Kind("pine", "plate", 0f, 0.9f, 0.55f, new Vector4(0.95f, 1.0f, 0.45f, 0.45f)),
            ["city_cypress"] = new Kind("juniper", "fiber", 0f, 0.8f, 0.35f, new Vector4(0.95f, 1.0f, 0.5f, 0.4f)),
            ["city_palm_a"] = new Kind("palm", "palm", 0f, 0.9f, 0.15f, new Vector4(1.15f, 1.08f, 0.42f, 0.95f)),
            ["city_palm_b"] = new Kind("palm", "palm", 0f, 0.9f, 0.15f, new Vector4(1.15f, 1.08f, 0.42f, 0.95f)),
        };
        public static bool Has(string id) => id != null && Kinds.ContainsKey(id);

        /// <summary>One tree as it is drawn: whole, simpler, and the ball it fits in (its middle, how far it reaches).</summary>
        public sealed class Tree { public Mesh full, mid; public int trisFull, trisMid; public Vector4 ball; }
        /// <summary>A file on its way in: read and unpacked on another thread.</summary>
        public sealed class Coming { internal string id; internal Task<object> job; public bool Done => job == null || job.IsCompleted; /* (stands still until it is there: only while things load) */ public void Wait() { try { job?.Wait(); } catch (AggregateException) { } } }

        /// <summary>Starts reading a tree. Null: there is none of this name (then its model is drawn, as before).</summary>
        public static Coming Ask(string id)
        {
            if (!Has(id)) return null; var ta = Resources.Load<TextAsset>("Trees/" + id); if (ta == null) { Debug.LogWarning("[Trees] no shape " + id); return null; }
            var bytes = ta.bytes; Resources.UnloadAsset(ta); return new Coming { id = id, job = Task.Run(() => (object)Open(bytes)) };
        }

        static Raw[] Open(byte[] b)
        {
            var all = new byte[BitConverter.ToInt32(b, 0)]; using (var z = new DeflateStream(new MemoryStream(b, 4, b.Length - 4), CompressionMode.Decompress)) { int at = 0, n; while (at < all.Length && (n = z.Read(all, at, all.Length - at)) > 0) at += n; if (at < all.Length) throw new InvalidDataException("cut short"); }
            if (all[0] != 'T' || all[1] != 'R' || all[2] != 'E' || all[3] != 'E' || BitConverter.ToInt32(all, 4) != 1) throw new InvalidDataException("not a tree"); var r = new Raw[BitConverter.ToInt32(all, 8)]; int o = 12;
            for (int s = 0; s < r.Length; s++)
            {
                int n = BitConverter.ToInt32(all, o), m = BitConverter.ToInt32(all, o + 4); float F(int k) => BitConverter.ToSingle(all, o + 8 + k * 4);
                var q = r[s] = new Raw { ball = new Vector4(F(6), F(7), F(8), F(9)) }; q.box.SetMinMax(new Vector3(F(0), F(1), F(2)), new Vector3(F(3), F(4), F(5))); o += 48;
                q.v = MemoryMarshal.Cast<byte, Corner>(new ReadOnlySpan<byte>(all, o, n * 32)).ToArray(); o += n * 32; var ix = MemoryMarshal.Cast<byte, uint>(new ReadOnlySpan<byte>(all, o, m * 4)); o += m * 4;
                if (n > 65535) q.many = ix.ToArray(); else { q.few = new ushort[m]; for (int k = 0; k < m; k++) q.few[k] = (ushort)ix[k]; }
            }
            return r;
        }

        /// <summary>Its meshes, handed to the graphics card (on the game's own thread, once Done). Null if the file was no good.</summary>
        public static Tree Finish(Coming c)
        {
            if (c.job.IsFaulted) { Debug.LogError("[Trees] " + c.id + ": " + c.job.Exception.GetBaseException().Message); return null; } var r = (Raw[])c.job.Result; if (r.Length < 2) return null;
            var t = new Tree { full = Up(c.id, r[0], out int a), mid = Up(c.id + ", simpler", r[1], out int b), trisFull = a, trisMid = b }; t.ball = r[0].ball; t.ball.w *= 1.02f; return t;
        }
        static Mesh Up(string name, Raw r, out int tris)
        {
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices; int n = r.few != null ? r.few.Length : r.many.Length; tris = n / 3; var m = new Mesh { name = name };
            m.SetVertexBufferParams(r.v.Length, Layout); m.SetVertexBufferData(r.v, 0, 0, r.v.Length, 0, quiet);
            if (r.few != null) { m.SetIndexBufferParams(n, IndexFormat.UInt16); m.SetIndexBufferData(r.few, 0, 0, n, quiet); } else { m.SetIndexBufferParams(n, IndexFormat.UInt32); m.SetIndexBufferData(r.many, 0, 0, n, quiet); }
            m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, n), quiet); m.bounds = r.box; m.UploadMeshData(true); return m;
        }

        static readonly int TreeId = Shader.PropertyToID("_Tree"), ThruId = Shader.PropertyToID("_Thru"), MossId = Shader.PropertyToID("_Moss"), LeafId = Shader.PropertyToID("_LeafMap"), LeafNId = Shader.PropertyToID("_LeafMapN"), BarkId = Shader.PropertyToID("_BarkMap"), BarkNId = Shader.PropertyToID("_BarkMapN");
        static Texture2D Sheet(string name) { var t = Resources.Load<Texture2D>("Trees/" + name); if (t == null) Debug.LogWarning("[Trees] no picture " + name); return t; }
        /// <summary>What the shader needs to draw this kind, put on the block it is drawn with.</summary>
        public static void Dress(string id, MaterialPropertyBlock p)
        {
            var k = Kinds[id]; p.SetVector(TreeId, new Vector4(1, k.own, k.deep, k.moss)); p.SetVector(ThruId, k.thru); p.SetVector(MossId, new Vector4(0.105f, 0.170f, 0.030f, 1));
            void Put(int at, string name) { var t = Sheet(name); if (t != null) p.SetTexture(at, t); } Put(LeafId, "leaf_" + k.leaf); Put(LeafNId, "leaf_" + k.leaf + "_n"); Put(BarkId, "bark_" + k.bark); Put(BarkNId, "bark_" + k.bark + "_n");
        }

        // ------------------------------------------------------------------ from far off

        /// <summary>The pictures of a thing from far off: how many round it, how many one above the other, the degrees between those, dots a side.</summary>
        public const int Round = 8, Rows = 4, Px = 256; public const float Step = 25f;
        static Material _bake;
        /// <summary>A tree of the big land from every side, for the far cards (FloraCard.shader). The two pictures are the caller's to let go (RenderTexture.ReleaseTemporary).</summary>
        public static bool Picture(Mesh m, Vector4 ball, MaterialPropertyBlock dressed, out RenderTexture color, out RenderTexture facing) => Picture(m, ball, dressed, Px, Round, Rows, Step, false, out color, out facing);
        /// <summary>Draws a thing from every side into two pictures (TreeBake.shader), at twice the size and then made smaller, so that leaves are soft and not single dots.
        /// ball: its middle, how far it reaches. town: as Town/Impostor.cs has its pictures (both of a size, with their smaller copies, to keep); if not, the way each bit faces half as fine.</summary>
        public static bool Picture(Mesh m, Vector4 ball, MaterialPropertyBlock dressed, int size, int round, int rows, float step, bool town, out RenderTexture color, out RenderTexture facing)
        {
            color = facing = null; if (m == null) return false; if (_bake == null) { var sh = Resources.Load<Shader>("Shaders/TreeBake"); if (sh == null) return false; _bake = new Material(sh); }
            int w = size * round, h = size * rows; const int twice = 2; _bake.SetFloat("_AsTown", town ? 1 : 0);
            RenderTexture Pic(int x, int y, bool light, int deep) => RenderTexture.GetTemporary(new RenderTextureDescriptor(x, y, RenderTextureFormat.ARGB32, deep) { sRGB = light, msaaSamples = 1, useMipMap = false });
            RenderTexture Keep(RenderTexture from, bool light) { var t = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, light ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear) { useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = m.name + " from far off" }; t.Create(); Graphics.Blit(from, t); t.GenerateMips(); return t; }
            RenderTexture a = Pic(w * twice, h * twice, true, 24), b = Pic(w * twice, h * twice, false, 0); a.filterMode = b.filterMode = FilterMode.Bilinear;
            var cmd = new CommandBuffer { name = "far pictures of " + m.name }; cmd.SetRenderTarget(new RenderTargetIdentifier[] { a, b }, a.depthBuffer); cmd.ClearRenderTarget(true, true, Color.clear); float r = ball.w; var mid = new Vector3(ball.x, ball.y, ball.z); var proj = Matrix4x4.Ortho(-r, r, -r, r, 0.01f, r * 4f); int px = size * twice;
            for (int row = 0; row < rows; row++) for (int col = 0; col < round; col++)
            {
                float az = col * Mathf.PI * 2 / round, el = row * step * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));      // (from the thing to the eye)
                cmd.SetViewport(new Rect(col * px, row * px, px, px)); cmd.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(mid + dir * r * 2f, Quaternion.LookRotation(-dir, Vector3.up), Vector3.one).inverse, proj);
                for (int s = 0; s < m.subMeshCount; s++) cmd.DrawMesh(m, Matrix4x4.identity, _bake, s, 0, dressed);
            }
            Graphics.ExecuteCommandBuffer(cmd); cmd.Release();
            if (town) { color = Keep(a, true); facing = Keep(b, false); RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b); return true; }
            color = Pic(w, h, true, 0); Graphics.Blit(a, color); RenderTexture.ReleaseTemporary(a); var half = Pic(w, h, false, 0); half.filterMode = FilterMode.Bilinear; Graphics.Blit(b, half); RenderTexture.ReleaseTemporary(b); facing = Pic(w / 2, h / 2, false, 0); Graphics.Blit(half, facing); RenderTexture.ReleaseTemporary(half); return true;
        }
    }
}
