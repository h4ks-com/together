using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Build
{
    /// <summary>
    /// The store's shelves as one sees them from a few steps off. Every jar has thousands of faces, and three and a half
    /// thousand jars, tins and packs stand there. From eight metres on, each few steps of shelving are drawn as one shape made of simpler jars,
    /// whose surfaces lie nowhere more than two and a half millimetres from the real ones (a third of a dot at that distance), in the same colors.
    /// The simple shapes come out of a file (Resources/Shop/goods_far, made by Art/overhaul/shopfar): a thing that isn't in it, or whose model has
    /// changed since, is simply drawn as itself at any distance. Putting the shelves together is done beside the game, on another thread.
    /// </summary>
    public sealed class ShopFar
    {
        /// <summary>How near one must be for the real things (metres, for an ordinary lens on a screen 1080 dots high).</summary>
        public const float From = 8f;

        sealed class Shape { public Vector3[] at; public Vector3[] normal; public Color32[] shade; public int[][] faces; }
        static Task<Dictionary<string, Shape>> _shapes; static readonly int White = Shader.PropertyToID("_BaseColor"), Own = Shader.PropertyToID("_VertexPaint");
        public static string Key(Mesh m) { long n = 0; for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s); return m.name + ":" + m.vertexCount + ":" + n; }
        // (a test copy may be given the file from outside: -tg-goodsfar)
        static string Tried() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-goodsfar"); return i >= 0 && i + 1 < a.Length && File.Exists(a[i + 1]) ? a[i + 1] : null; }
        static Task<Dictionary<string, Shape>> Shapes()
        {
            if (_shapes != null) return _shapes; byte[] bytes; string lab = Tried(); if (lab != null) bytes = System.IO.File.ReadAllBytes(lab); else { var file = Resources.Load<TextAsset>("Shop/goods_far"); if (file == null) return _shapes = Task.FromResult(new Dictionary<string, Shape>()); bytes = file.bytes; Resources.UnloadAsset(file); }
            return _shapes = Task.Run(() =>
            {
                var all = new Dictionary<string, Shape>(); using var r = new BinaryReader(new MemoryStream(bytes)); if (r.ReadInt32() != 0x31524146) return all; int count = r.ReadInt32();
                for (int k = 0; k < count; k++)
                {
                    string key = r.ReadString(); int n = r.ReadInt32(); var s = new Shape { at = new Vector3[n], normal = new Vector3[n], shade = new Color32[n] };
                    for (int i = 0; i < n; i++) { s.at[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); s.normal[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f; s.shade[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255); }
                    s.faces = new int[r.ReadInt32()][]; for (int f = 0; f < s.faces.Length; f++) { var t = s.faces[f] = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32(); } all[key] = s;
                }
                return all;
            });
        }

        // ------------------------------------------------------------------ one stretch of shelves

        /// <summary>The things this stands for, and the shape that stands for them (null until it is made).</summary>
        public readonly List<Renderer> stands = new List<Renderer>(); public MeshRenderer look; public bool Ready { get; private set; }
        /// <summary>Is it still what is out on the shelf? If not, it is made anew. (Asked now and then, not every frame.)</summary>
        public void Look(Transform under) { Ready = look != null && _made == Out(); if (!Ready) Make(under); }
        int _made = -1; bool _busy; readonly Vector3 _mid;
        ShopFar(Vector3 mid) => _mid = mid;
        /// <summary>Which of the things are out on the shelf just now (one that is taken leaves a gap).</summary>
        int Out() { int h = 17; for (int i = 0; i < stands.Count; i++) { var r = stands[i]; if (r != null && r.enabled) h = h * 31 + i; } return h; }

        [StructLayout(LayoutKind.Sequential)] struct Point { public Vector3 at; public sbyte nx, ny, nz, nw; public ushort r, g, b, a; }
        static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float16, 4) };
        struct Thing { public string key; public Matrix4x4 at; public (Color color, int group)[] parts; }

        // what else than its color makes two paints different (those with a picture, a pattern, a glow or a give of their own are left as they are)
        static readonly int[] Plain = new[] { "_Pattern", "_Cover", "_Soft", "_Sway", "_Turned", "_VertexPaint", "_Checker" }.Select(Shader.PropertyToID).ToArray(), Same = new[] { "_Paint", "_PaintScale", "_Wrap", "_Bands", "_SelfLight", "_Cull", "_OffsetF", "_OffsetU" }.Select(Shader.PropertyToID).ToArray();
        static readonly int Glow = Shader.PropertyToID("_EmissionColor"), Tint = Shader.PropertyToID("_AOTint"), Picture = Shader.PropertyToID("_BaseMap");
        static readonly Dictionary<Material, int> _groupOf = new Dictionary<Material, int>(); static readonly Dictionary<string, int> _groups = new Dictionary<string, int>(); static readonly List<Material> _paints = new List<Material>();
        static int GroupOf(Material m)
        {
            if (m == null) return -1; if (_groupOf.TryGetValue(m, out int g)) return g; g = -1;
            if (m.shader.name == "Together/Painted" && m.HasProperty(Own) && Plain.All(p => m.GetFloat(p) < 0.01f) && m.GetTexture(Picture) == null && m.GetColor(Glow).maxColorComponent < 0.001f)
            {
                string key = string.Join("|", Same.Select(p => m.GetFloat(p).ToString("0.###"))) + "|" + m.GetColor(Tint) + "|" + m.renderQueue;
                if (!_groups.TryGetValue(key, out g)) { var one = new Material(m) { name = "shelves from afar" }; one.SetColor(White, Color.white); one.SetFloat(Own, 1f); one.SetFloat("_Matter", 0); g = _paints.Count; _paints.Add(one); _groups[key] = g; }
            }
            return _groupOf[m] = g;
        }

        /// <summary>Those of these things that can be shown from afar as one; null when there are too few to be worth it.</summary>
        public static async Task<ShopFar> Of(List<Renderer> things, Vector3 mid)
        {
            var shapes = await Shapes(); if (shapes.Count == 0) return null; var f = new ShopFar(mid);
            foreach (var r in things)
            {
                if (r == null || r.shadowCastingMode != ShadowCastingMode.Off || r.GetComponentInParent<ShopGood>() == null) continue; var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !shapes.TryGetValue(Key(mf.sharedMesh), out var s)) continue;
                var ms = r.sharedMaterials; if (ms.Length < s.faces.Length || ms.Any(m => GroupOf(m) < 0)) continue; f.stands.Add(r);
            }
            return f.stands.Count >= 4 ? f : null;
        }

        /// <summary>Makes the shape anew when what is out on the shelf isn't what it shows. One at a time, on another thread.</summary>
        async void Make(Transform under)
        {
            if (_busy || under == null) return; _busy = true;
            try
            {
                var shapes = await Shapes(); int made = Out(); var things = new List<Thing>(); Renderer like = null;
                foreach (var r in stands)
                {
                    if (r == null || !r.enabled) continue; like = like != null ? like : r; var m = r.GetComponent<MeshFilter>().sharedMesh; var ms = r.sharedMaterials;
                    var t = new Thing { key = Key(m), at = Matrix4x4.Translate(-_mid) * r.transform.localToWorldMatrix, parts = new (Color, int)[ms.Length] }; for (int i = 0; i < ms.Length; i++) t.parts[i] = (ms[i].GetColor(White).linear, GroupOf(ms[i])); things.Add(t);
                }
                if (things.Count == 0 || like == null) { if (look != null) look.GetComponent<MeshFilter>().sharedMesh = null; _made = made; if (look == null) _made = -1; return; }
                var (points, faces) = await Task.Run(() => Together_(things, shapes)); if (under == null || like == null) return;
                var mesh = new Mesh { name = "shelves from afar", indexFormat = IndexFormat.UInt32 }; const MeshUpdateFlags No = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
                mesh.SetVertexBufferParams(points.Length, Layout); mesh.SetVertexBufferData(points, 0, 0, points.Length, 0, No); int total = faces.Sum(x => x.Value.Count), from = 0; mesh.SetIndexBufferParams(total, IndexFormat.UInt32); mesh.subMeshCount = faces.Count; var paints = new Material[faces.Count]; int k = 0;
                foreach (var x in faces) { mesh.SetIndexBufferData(x.Value, 0, from, x.Value.Count, No); mesh.SetSubMesh(k, new SubMeshDescriptor(from, x.Value.Count), No); paints[k++] = _paints[x.Key]; from += x.Value.Count; }
                mesh.RecalculateBounds(); mesh.UploadMeshData(true);
                if (look == null)
                {
                    var go = new GameObject("Shelves from afar") { layer = like.gameObject.layer }; go.transform.SetParent(under, false); go.transform.SetPositionAndRotation(_mid, Quaternion.identity); go.AddComponent<MeshFilter>(); look = go.AddComponent<MeshRenderer>(); look.enabled = false;
                    look.shadowCastingMode = ShadowCastingMode.Off; look.receiveShadows = like.receiveShadows; look.lightProbeUsage = like.lightProbeUsage; look.reflectionProbeUsage = like.reflectionProbeUsage; look.renderingLayerMask = like.renderingLayerMask;
                }
                var filter = look.GetComponent<MeshFilter>(); if (filter.sharedMesh != null) Object.Destroy(filter.sharedMesh); filter.sharedMesh = mesh; look.sharedMaterials = paints; _made = made;
            }
            catch (System.Exception e) { Debug.LogException(e); }
            finally { _busy = false; }
        }

        static (Point[], SortedDictionary<int, List<int>>) Together_(List<Thing> things, Dictionary<string, Shape> shapes)
        {
            var points = new List<Point>(); var faces = new SortedDictionary<int, List<int>>(); var at = new Dictionary<int, int>();
            foreach (var t in things)
            {
                var s = shapes[t.key]; bool turned = t.at.determinant < 0;
                for (int f = 0; f < s.faces.Length; f++)
                {
                    var (color, group) = t.parts[f]; if (!faces.TryGetValue(group, out var list)) faces[group] = list = new List<int>(); at.Clear(); var face = s.faces[f];
                    for (int i = 0; i < face.Length; i++)
                    {
                        int v = face[turned ? i - i % 3 + 2 - i % 3 : i]; if (!at.TryGetValue(v, out int to))
                        {
                            at[v] = to = points.Count; var n = t.at.MultiplyVector(s.normal[v]).normalized; var c = Painted(color, s.shade[v]);
                            points.Add(new Point { at = t.at.MultiplyPoint3x4(s.at[v]), nx = (sbyte)Mathf.Round(n.x * 127), ny = (sbyte)Mathf.Round(n.y * 127), nz = (sbyte)Mathf.Round(n.z * 127), r = Mathf.FloatToHalf(c.x), g = Mathf.FloatToHalf(c.y), b = Mathf.FloatToHalf(c.z), a = Mathf.FloatToHalf(1f) });
                        }
                        list.Add(to);
                    }
                }
            }
            return (points.ToArray(), faces);
        }

        /// <summary>The paint with the folds, edges and low shade that are painted into the model on it: the sum of the shader (LookCommon.hlsl, tgPaintedOn), as it is a few steps off.</summary>
        static Vector3 Painted(Color b, Color32 c)
        {
            const float room = 0.3f, onEdge = 0.4f, onLow = 0.65f; float r = Mathf.Max(c.r / 255f, 0.02f), edge = Mathf.Clamp01((r - c.g / 255f) / r), low = Mathf.Clamp01((r - c.b / 255f) / r), shut = 1f - c.r / 255f, power = low * onLow + shut * room * 0.5f - edge * onEdge;
            float One(float x, float violet, float warm) => x * Mathf.Lerp(1f, Mathf.Lerp(violet, warm, room), shut) * Mathf.Pow(Mathf.Clamp(x, 0.16f, 1f), power); return new Vector3(One(b.r, 0.60f, 0.82f), One(b.g, 0.50f, 0.69f), One(b.b, 0.72f, 0.68f));
        }
    }
}
