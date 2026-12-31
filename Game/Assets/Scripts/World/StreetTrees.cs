using System.Collections.Generic;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The grown trees (TreeShapes) in the streets: maples, cherries, birches, pines, cypresses and palms. A tree that stands there as a thing of its own keeps its
    /// solid trunk and all it can do; only what is seen of it is put in place of its model's (Dress). Those further off are drawn many at a time (Draw), and from far
    /// off as pictures (Far). Called from Town/TownThings.cs and Build/StreetBuilder.cs.
    /// </summary>
    public static class StreetTrees
    {
        static readonly string[] Ids = { "street_tree_maple", "street_tree_cherry", "street_tree_birch", "city_pine", "city_cypress", "city_palm_a", "city_palm_b" };
        sealed class Kind { public TreeShapes.Coming coming; public TreeShapes.Tree tree; public MaterialPropertyBlock full, mid, only; public bool done; }
        static Dictionary<string, Kind> _kinds; static Material _mat;
        /// <summary>From where to where the whole shape goes into the simpler one: before the place where a thing stops standing for itself (TownThings.RealAt).</summary>
        const float From = 32f, To = 40f;

        static Kind Of(string id)
        {
            if (Town.Town.Blind || System.Array.IndexOf(Ids, id) < 0) return null;
            if (_kinds == null) { _kinds = new Dictionary<string, Kind>(); foreach (var i in Ids) _kinds[i] = new Kind { coming = TreeShapes.Ask(i) }; }      // (all of them begin to be read at the first, on other threads)
            var k = _kinds[id]; if (k.done) return k.tree != null ? k : null; k.done = true; if (k.coming == null) return null;
            k.coming.Wait(); k.tree = TreeShapes.Finish(k.coming); k.coming = null; if (k.tree == null) return null;
            if (_mat == null) { _mat = Town.Town.Instanced("Shaders/FloraInstanced", "Shaders/Flora"); _mat.name = "trees of the streets"; }
            float sway = Mathf.Clamp(k.tree.full.bounds.size.y * (id.Contains("palm") || id.Contains("birch") ? 0.045f : id.Contains("cypress") ? 0.02f : 0.034f), 0.04f, 0.5f);
            MaterialPropertyBlock P(Vector4 band) { var p = new MaterialPropertyBlock(); p.SetVector("_Band", band); p.SetFloat("_Sway", sway); TreeShapes.Dress(id, p); return p; }
            k.full = P(new Vector4(-2, -1, From, To)); k.mid = P(new Vector4(From, To, 1e6f, 1e6f + 1)); k.only = P(new Vector4(-2, -1, 1e6f, 1e6f + 1)); return k;
        }

        /// <summary>Puts the grown tree where the model of one was seen (its trunk to walk into, its name and its place stay). Nothing happens to any other thing.</summary>
        public static void Dress(GameObject go, string id)
        {
            var k = Of(id); if (k == null || go == null) return; foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.enabled = false; Object.Destroy(r); }
            Part(go, "crown and trunk", k.tree.full, k.full, ShadowCastingMode.Off); Part(go, "the same from further off, and its shade", k.tree.mid, k.mid, ShadowCastingMode.On);
        }
        static void Part(GameObject on, string name, Mesh m, MaterialPropertyBlock p, ShadowCastingMode shade)
        {
            var g = new GameObject(name) { layer = on.layer }; g.transform.SetParent(on.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; r.SetPropertyBlock(p); r.shadowCastingMode = shade; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Draws so many of them at once (their simpler shape), as TownThings does its other things. False: not a tree of these, draw it as ever.</summary>
        public static bool Draw(string id, Matrix4x4[] at, int count, Bounds box)
        {
            var k = Of(id); if (k == null) return false; if (count == 0) return true; var rp = new RenderParams(_mat) { worldBounds = box, matProps = k.only, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
            for (int s = 0; s < count; s += 500) Graphics.RenderMeshInstanced(rp, k.tree.mid, 0, at, Mathf.Min(500, count - s), s); return true;
        }

        /// <summary>Its pictures from far off, for the town's own way of showing them. Null: not a tree of these.</summary>
        public static Impostor Far(string id, int px)
        {
            var k = Of(id); if (k == null) return null; if (!TreeShapes.Picture(k.tree.mid, k.tree.ball, k.only, px, Impostor.Cols, Impostor.Rows, 20f, true, out var a, out var b)) return null; var ball = k.tree.ball;
            var im = new Impostor { colour = a, facing = b, radius = ball.w, px = px, props = new MaterialPropertyBlock() }; im.props.SetTexture("_Albedo", a); im.props.SetTexture("_Normal", b); im.props.SetVector("_Card", ball); im.props.SetFloat("_Sway", 0.24f); im.props.SetFloat("_Px", px); im.props.SetFloat("_MaxLod", Mathf.Max(0, Mathf.Log(px, 2) - 3)); return im;
        }
    }
}
