using System.Collections.Generic;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Together.World
{
    /// <summary>
    /// Mirrors that really reflect. Every piece of mirror glass (anything drawn with the "mirror" material) says so when it
    /// comes: a model's own by its MirrorGlass, what is built or made at the moment through Look, and what the scene brought
    /// is looked through once, as it opens. Each frame the nearest three that I can actually see are filmed from
    /// behind the glass and shown in it: the room, the others, and me (my own head is shown whole while a mirror has me
    /// in it). The rest keep their soft stand-in shine until I get closer. Other cameras (phone photos, Cappie's eyes,
    /// the reflections themselves) see the stand-in.
    /// </summary>
    [DefaultExecutionOrder(11500)]      // after bodies have put the eyes where they are this frame, and after the models have turned their eyes and settled their hair
    public class Mirrors : MonoBehaviour
    {
        public const int Live = 3;
        const float Reach = 16f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot()
        {
            if (NetGame.Headless || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var go = new GameObject("Mirrors");
            DontDestroyOnLoad(go);
            _i = go.AddComponent<Mirrors>();
        }

        class Glass
        {
            public Renderer r;
            public Vector3 centre, normal;      // in the renderer's own space
            public Material[] plain, live;      // its materials as they were, and with the mirror in
            public Material mat;
            public float dist;
            public int slot = -1;
            /// <summary>Glass with two faces (a thin slab): half its thickness. It reflects from whichever side it is looked at.</summary>
            public float half;
            /// <summary>The thing it is part of: its own frame, stand or basin never counts as standing in the way.</summary>
            public Transform own;

            public void Face(Vector3 eye, out Vector3 p, out Vector3 n)
            {
                var t = r.transform;
                p = t.TransformPoint(centre); n = t.TransformDirection(normal).normalized;
                if (half <= 0) return;
                if (Vector3.Dot(eye - p, n) < 0) n = -n;
                p += n * half;
            }
        }

        static Mirrors _i;
        static readonly List<Glass> All = new List<Glass>();
        static readonly HashSet<Renderer> Known = new HashSet<Renderer>();
        readonly RenderTexture[] _rt = new RenderTexture[Live];
        readonly Glass[] _showing = new Glass[Live];
        Camera _cam;
        Shader _shader;
        float _scan, _tidy;
        bool _liveIn;

        /// <summary>How many mirrors there are, and how many are live right now (for tests).</summary>
        public static int Count => All.Count;
        public static int LiveNow { get; private set; }
        /// <summary>A mirror has me in view: my own head is kept whole so my reflection has one.</summary>
        public static bool ShowingMe { get; private set; }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Before;
            SceneManager.sceneLoaded += Loaded;
            _scan = 0.5f;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            SceneManager.sceneLoaded -= Loaded;
            foreach (var g in All) if (g.r != null) g.r.sharedMaterials = g.plain;
            for (int i = 0; i < Live; i++) if (_rt[i] != null) { _rt[i].Release(); Destroy(_rt[i]); _rt[i] = null; }
        }

        void Loaded(Scene s, LoadSceneMode m) { _scan = 0.5f; }

        static readonly List<MirrorGlass> _came = new List<MirrorGlass>();
        /// <summary>Glass that came with a model. It is looked at when everything has been put where it belongs this frame.</summary>
        public static void Came(MirrorGlass g) { if (!NetGame.Headless && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) _came.Add(g); }

        /// <summary>For tests: mirror glass that nobody told of, by name (there should be none).</summary>
        public static List<string> Untold(Transform under)
        {
            var l = new List<string>();
            foreach (var r in under.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool glass = false; foreach (var m in r.sharedMaterials) glass |= IsMirror(m) || m != null && m.name.StartsWith("cc0_ornate_mirror");
                if (glass && r.GetComponent<MirrorGlass>() == null && !Known.Contains(r)) l.Add(r.name);
            }
            return l;
        }

        /// <summary>Something was placed or changed: any mirror glass on it joins in.</summary>
        public static void Look(GameObject go)
        {
            if (_i == null || go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) _i.Consider(r);
        }

        void ScanAll()
        {
            All.RemoveAll(g => g.r == null);
            Known.RemoveWhere(r => r == null);
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) Consider(r);
        }

        static bool IsMirror(Material m) => m != null && (m.name == "mirror" || m.name.StartsWith("mirror ("));

        void Consider(Renderer r)
        {
            if (r == null || Known.Contains(r) || !(r is MeshRenderer)) return;
            var mats = r.sharedMaterials;
            int sub = -1;
            for (int i = 0; i < mats.Length; i++) if (IsMirror(mats[i])) { sub = i; break; }
            if (sub < 0) { Glaze(r); return; }
            if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Mirror") ?? Shader.Find("Together/Mirror");
            if (_shader == null) return;
            Known.Add(r);
            if (!Plane(r, sub, out var centre, out var normal, out float half)) return;
            var g = new Glass { r = r, centre = centre, normal = normal, half = half, own = Own(r.transform), plain = mats, mat = new Material(_shader) { name = "mirror live" } };
            g.live = (Material[])mats.Clone();
            for (int i = 0; i < mats.Length; i++) if (IsMirror(mats[i])) g.live[i] = g.mat;
            All.Add(g);
            Debug.Log($"[Mirrors] {r.name}: glass at {r.transform.TransformPoint(centre):0.00}, facing {r.transform.TransformDirection(normal).normalized:0.00}");
        }

        static Transform Own(Transform t)
        {
            var p = t.GetComponentInParent<Together.Build.Placed>();
            if (p != null) return p.transform;
            var c = t.GetComponentInParent<Collider>();      // (one standing in the shop, or in a neighbour's house)
            return c != null ? c.transform : t;
        }

        /// <summary>The ornate mirror came with its glass painted on: it gets a real sheet of it.</summary>
        void Glaze(Renderer r)
        {
            bool ornate = false;
            foreach (var m in r.sharedMaterials) if (m != null && m.name.StartsWith("cc0_ornate_mirror")) ornate = true;
            if (!ornate || r.transform.Find("Glass") != null) return;
            Known.Add(r);
            const float w = 0.207f, lo = 0.035f, hi = 0.557f, z = -0.0045f;
            var mesh = new Mesh { name = "mirror glass" };
            mesh.vertices = new[] { new Vector3(-w, lo, z), new Vector3(w, lo, z), new Vector3(w, hi, z), new Vector3(-w, hi, z) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            mesh.RecalculateBounds();
            var go = new GameObject("Glass") { layer = r.gameObject.layer };
            go.transform.SetParent(r.transform, false);
            var own = Own(r.transform);      // (the sheet is laid out in the mirror's own space: up is up, its front is +z)
            go.transform.SetPositionAndRotation(own.position, own.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var plain = new Material(Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "mirror" };
            plain.SetColor("_BaseColor", new Color(0.8f, 0.86f, 0.9f));
            mr.sharedMaterial = plain;
            Consider(mr);
        }

        /// <summary>Where the glass is and which way it faces, in the renderer's own space. A flat sheet says so itself;
        /// a thin slab (two faces and an edge) is flat across its thinnest way, and faces whoever is looking (half: half
        /// its thickness).</summary>
        static bool Plane(Renderer r, int sub, out Vector3 centre, out Vector3 normal, out float half)
        {
            centre = Vector3.zero; normal = Vector3.forward; half = 0;
            var t = r.transform;
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            Vector3 wc, wn;
            if (mesh != null && mesh.isReadable && sub < mesh.subMeshCount && !r.isPartOfStaticBatch)
            {
                var v = mesh.vertices; var tris = mesh.GetTriangles(sub);
                if (tris.Length < 3) return false;
                Vector3 sum = Vector3.zero, nsum = Vector3.zero; float area = 0;
                Vector3 lo = v[tris[0]], hi = lo;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                    var n = Vector3.Cross(b - a, c - a); float ar = n.magnitude * 0.5f;
                    nsum += n * 0.5f; area += ar; sum += (a + b + c) / 3f * ar;
                    lo = Vector3.Min(lo, Vector3.Min(a, Vector3.Min(b, c))); hi = Vector3.Max(hi, Vector3.Max(a, Vector3.Max(b, c)));
                }
                if (area < 1e-6f) return false;
                if (nsum.magnitude > area * 0.6f)
                {
                    centre = sum / area; normal = nsum.normalized;
                    return true;
                }
                // a slab: flat across its thinnest way
                var size = hi - lo;
                Vector3 axis = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
                wc = t.TransformPoint((lo + hi) / 2); wn = t.TransformDirection(axis).normalized;
                half = Mathf.Max(1e-4f, Vector3.Dot(Vector3.Scale(size, axis), Vector3.one) * 0.5f * t.lossyScale.x);
            }
            else
            {
                var b = r.bounds; var size = b.size;
                Vector3 axis = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
                wc = b.center; wn = axis;
                half = Mathf.Max(1e-4f, Vector3.Dot(size, axis) * 0.5f);
            }
            centre = t.InverseTransformPoint(wc); normal = t.InverseTransformDirection(wn).normalized;
            return true;
        }

        // ------------------------------------------------------------------ each frame

        void LateUpdate() { using (Hitches.Took("mirrors")) After(); }
        void After()
        {
            // (what the scene itself brought: once. It used to go through everything in the world every six seconds, and with a world this
            // big that held up the picture for a twentieth of a second and more each time)
            if (_scan > 0f && (_scan -= Time.unscaledDeltaTime) <= 0f) ScanAll();
            if (_came.Count > 0) { foreach (var g in _came) if (g != null && g.TryGetComponent<MeshRenderer>(out var r)) Consider(r); _came.Clear(); }
            if ((_tidy -= Time.unscaledDeltaTime) <= 0f) { _tidy = 6f; All.RemoveAll(g => g.r == null); Known.RemoveWhere(r => r == null); }

            var main = Camera.main;
            LiveNow = 0;
            bool me = false;
            for (int i = 0; i < Live; i++) _showing[i] = null;
            if (main == null || All.Count == 0 || !main.isActiveAndEnabled) { ShowingMe = false; Phone.PhoneCamera.KeepHead(false); return; }

            // which mirrors I can see: on screen, from the front, not too far, and not behind a wall
            var eye = main.transform.position;
            var planes = GeometryUtility.CalculateFrustumPlanes(main);
            var seen = new List<Glass>();
            foreach (var g in All)
            {
                g.slot = -1;
                if (g.r == null || !g.r.enabled || !g.r.gameObject.activeInHierarchy) continue;
                g.Face(eye, out var p, out var n);
                float front = Vector3.Dot(eye - p, n);
                g.dist = Vector3.Distance(eye, p);
                if (front < 0.03f || g.dist > Reach) continue;
                var b = g.r.bounds;
                if (!GeometryUtility.TestPlanesAABB(planes, b)) continue;
                if (!InSight(eye, p + n * 0.04f, b, n, g.own)) continue;
                seen.Add(g);
            }
            seen.Sort((a, b) => a.dist.CompareTo(b.dist));

            if (seen.Count > 0) Ready(main);
            for (int i = 0; i < Live && i < seen.Count; i++)
            {
                var g = seen[i];
                g.slot = i; _showing[i] = g;
                Film(main, g, i);
                LiveNow++;
                if (g.dist < 9f) me = true;
            }
            ShowingMe = me;
            Phone.PhoneCamera.KeepHead(me);
        }

        /// <summary>Someone whose eyes are here, looking that way, is looking into a mirror: where their own eyes'
        /// reflection is (straight through the glass from them, as far behind it as they are in front), and how far off
        /// the middle of their view it is, in degrees. False when no mirror shows them their own face.</summary>
        public static bool Reflection(Vector3 eyes, Vector3 view, out Vector3 image, out float off)
        {
            image = default; off = 180f;
            bool any = false;
            foreach (var g in All)
            {
                if (g.r == null || !g.r.enabled || !g.r.gameObject.activeInHierarchy) continue;
                g.Face(eyes, out var p, out var n);
                float front = Vector3.Dot(eyes - p, n);
                if (front < 0.15f || front > 5f) continue;
                var foot = eyes - n * front;      // their face appears here on the glass
                var b = g.r.bounds; b.Expand(0.12f);
                if (!b.Contains(foot)) continue;
                float a = Vector3.Angle(view, -n);
                if (a > 35f || a >= off) continue;
                off = a; image = eyes - n * (2f * front); any = true;
            }
            return any;
        }

        static bool InSight(Vector3 eye, Vector3 p, Bounds b, Vector3 n, Transform own)
        {
            // the middle, or failing that a point toward each end of it
            Vector3 e = b.extents * 0.7f;
            Vector3 a = Vector3.ProjectOnPlane(new Vector3(e.x, e.y, e.z), n), c = Vector3.ProjectOnPlane(new Vector3(-e.x, e.y, e.z), n);
            return Clear(eye, p, own) || Clear(eye, p + a, own) || Clear(eye, p - a, own) || Clear(eye, p + c, own) || Clear(eye, p - c, own);
        }

        static readonly RaycastHit[] _between = new RaycastHit[32];

        /// <summary>Nothing between: the mirror's own frame, basin or stand doesn't count, nor my own body or what I hold.</summary>
        static bool Clear(Vector3 eye, Vector3 p, Transform own)
        {
            var d = p - eye; float len = d.magnitude;
            if (len < 0.3f) return true;
            int n = Physics.RaycastNonAlloc(eye, d / len, _between, len - 0.2f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _between[i].collider;
                if (c is CharacterController || own != null && c.transform.IsChildOf(own)) continue;
                var part = c.bounds.size;
                if (part.x * part.y * part.z < 0.03f) continue;      // (a tap, a bottle on the shelf in front of it)
                return false;
            }
            return true;
        }

        void Ready(Camera main)
        {
            if (_cam == null)
            {
                var go = new GameObject("Mirror camera");
                go.transform.SetParent(transform, false);
                _cam = go.AddComponent<Camera>();
                _cam.enabled = false;      // drawn by hand, once for each live mirror
            }
            int w = Mathf.Max(64, Mathf.RoundToInt(main.pixelWidth * 0.8f)), h = Mathf.Max(64, Mathf.RoundToInt(main.pixelHeight * 0.8f));
            for (int i = 0; i < Live; i++)
            {
                if (_rt[i] != null && (_rt[i].width != w || _rt[i].height != h)) { _rt[i].Release(); Destroy(_rt[i]); _rt[i] = null; }
                if (_rt[i] == null) _rt[i] = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "mirror " + i, filterMode = FilterMode.Bilinear };
            }
        }

        void Film(Camera main, Glass g, int slot)
        {
            var mt = main.transform;
            g.Face(mt.position, out var p, out var n);
            // the camera goes where my reflection's eyes are, looking back out through the glass (a true turn, not a
            // mirror image: the shader turns the picture over, which comes to the same and keeps every face the right way out)
            Vector3 eye = mt.position - 2f * Vector3.Dot(mt.position - p, n) * n;
            Vector3 fwd = Vector3.Reflect(mt.forward, n), up = Vector3.Reflect(mt.up, n);
            _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(fwd, up));
            _cam.clearFlags = main.clearFlags;
            _cam.backgroundColor = main.backgroundColor;
            _cam.cullingMask = Together.Avatars.AvatarBody.Mask(main.cullingMask, false) & ~(1 << 31);      // (a mirror shows my whole body, head and all)
            _cam.nearClipPlane = 0.03f;
            _cam.farClipPlane = Mathf.Min(main.farClipPlane, 400f);
            _cam.fieldOfView = main.fieldOfView;
            _cam.aspect = main.aspect;
            _cam.allowHDR = true;
            _cam.ResetProjectionMatrix();
            // nothing behind the glass (the wall it hangs on) gets into the picture
            var m = _cam.worldToCameraMatrix;
            Vector3 cp = m.MultiplyPoint(p + n * 0.004f), cn = m.MultiplyVector(n).normalized;
            _cam.projectionMatrix = _cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            _cam.targetTexture = _rt[slot];
            _cam.Render();
            g.mat.SetTexture("_MirrorTex", _rt[slot]);
        }

        /// <summary>Only my own view gets the live mirrors; every other camera sees the stand-in shine.</summary>
        void Before(ScriptableRenderContext ctx, Camera cam)
        {
            bool mine = cam == Camera.main;
            if (mine == _liveIn && !mine) return;
            _liveIn = mine;
            foreach (var g in _lit) if (g.r != null) g.r.sharedMaterials = g.plain;
            _lit.Clear();
            if (mine) foreach (var g in _showing) if (g != null && g.r != null) { g.r.sharedMaterials = g.live; _lit.Add(g); }
        }
        /// <summary>Those that have the mirror in just now.</summary>
        readonly List<Glass> _lit = new List<Glass>();
    }
}
