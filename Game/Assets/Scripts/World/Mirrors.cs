using System.Collections.Generic;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Together.World
{
    /// <summary>
    /// Mirrors that really reflect. Every piece of mirror glass in the house and on placed furniture (anything drawn
    /// with the "mirror" material) is found, and each frame the nearest two that I can actually see are filmed from
    /// behind the glass and shown in it: the room, the others, and me (my own head is shown whole while a mirror has me
    /// in it). The rest keep their soft stand-in shine until I get closer. Other cameras (phone photos, Cappie's eyes,
    /// the reflections themselves) see the stand-in.
    /// </summary>
    [DefaultExecutionOrder(11500)]      // after bodies have put the eyes where they are this frame, and after the models have turned their eyes and settled their hair
    public class Mirrors : MonoBehaviour
    {
        public const int Live = 2;
        const float Reach = 16f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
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
        }

        static Mirrors _i;
        static readonly List<Glass> All = new List<Glass>();
        static readonly HashSet<Renderer> Known = new HashSet<Renderer>();
        readonly RenderTexture[] _rt = new RenderTexture[Live];
        readonly Glass[] _showing = new Glass[Live];
        Camera _cam;
        Shader _shader;
        float _scan;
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
            if (sub < 0) return;
            if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Mirror") ?? Shader.Find("Together/Mirror");
            if (_shader == null) return;
            Known.Add(r);
            if (!Plane(r, sub, out var centre, out var normal)) return;
            var g = new Glass { r = r, centre = centre, normal = normal, plain = mats, mat = new Material(_shader) { name = "mirror live" } };
            g.live = (Material[])mats.Clone();
            for (int i = 0; i < mats.Length; i++) if (IsMirror(mats[i])) g.live[i] = g.mat;
            All.Add(g);
            Debug.Log($"[Mirrors] {r.name}: glass at {r.transform.TransformPoint(centre):0.00}, facing {r.transform.TransformDirection(normal).normalized:0.00}");
        }

        /// <summary>Where the glass is and which way it faces, in the renderer's own space. A flat sheet says so itself;
        /// a thin slab (two faces and an edge) is flat across its thinnest way, facing whichever side has the room.</summary>
        static bool Plane(Renderer r, int sub, out Vector3 centre, out Vector3 normal)
        {
            centre = Vector3.zero; normal = Vector3.forward;
            var t = r.transform;
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            Vector3 wc, wn; bool sure = false;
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
                float half = Vector3.Dot(Vector3.Scale(size, axis), Vector3.one) * 0.5f * t.lossyScale.x;
                Side(ref wc, ref wn, half);
                sure = true;
            }
            else
            {
                var b = r.bounds; var size = b.size;
                Vector3 axis = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
                wc = b.center; wn = axis;
                Side(ref wc, ref wn, Vector3.Dot(size, axis) * 0.5f);
                sure = true;
            }
            if (!sure) return false;
            centre = t.InverseTransformPoint(wc); normal = t.InverseTransformDirection(wn).normalized;
            return true;
        }

        /// <summary>Turns the normal toward the side with the most open room in front of it, and moves the centre to that face.</summary>
        static void Side(ref Vector3 c, ref Vector3 n, float half)
        {
            Vector3 at = c;
            float Open(Vector3 dir)
            {
                var from = at + dir * (half + 0.03f);
                return Physics.Raycast(from, dir, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 8f;
            }
            if (Open(-n) > Open(n)) n = -n;
            c += n * half;
        }

        // ------------------------------------------------------------------ each frame

        void LateUpdate()
        {
            _scan -= Time.unscaledDeltaTime;
            if (_scan <= 0f) { _scan = 6f; ScanAll(); }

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
                var t = g.r.transform;
                Vector3 p = t.TransformPoint(g.centre), n = t.TransformDirection(g.normal).normalized;
                float front = Vector3.Dot(eye - p, n);
                g.dist = Vector3.Distance(eye, p);
                if (front < 0.03f || g.dist > Reach) continue;
                var b = g.r.bounds;
                if (!GeometryUtility.TestPlanesAABB(planes, b)) continue;
                if (!InSight(eye, p + n * 0.04f, b, n)) continue;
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
                var t = g.r.transform;
                Vector3 p = t.TransformPoint(g.centre), n = t.TransformDirection(g.normal).normalized;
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

        static bool InSight(Vector3 eye, Vector3 p, Bounds b, Vector3 n)
        {
            // the middle, or failing that a point toward each end of it
            Vector3 e = b.extents * 0.7f;
            Vector3 a = Vector3.ProjectOnPlane(new Vector3(e.x, e.y, e.z), n), c = Vector3.ProjectOnPlane(new Vector3(-e.x, e.y, e.z), n);
            return Clear(eye, p) || Clear(eye, p + a) || Clear(eye, p - a) || Clear(eye, p + c) || Clear(eye, p - c);
        }

        static bool Clear(Vector3 eye, Vector3 p)
        {
            var d = p - eye; float len = d.magnitude;
            if (len < 0.3f) return true;
            return !Physics.Raycast(eye, d / len, len - 0.2f, ~0, QueryTriggerInteraction.Ignore);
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
            var t = g.r.transform;
            Vector3 p = t.TransformPoint(g.centre), n = t.TransformDirection(g.normal).normalized;
            var mt = main.transform;
            // the camera goes where my reflection's eyes are, looking back out through the glass (a true turn, not a
            // mirror image: the shader turns the picture over, which comes to the same and keeps every face the right way out)
            Vector3 eye = mt.position - 2f * Vector3.Dot(mt.position - p, n) * n;
            Vector3 fwd = Vector3.Reflect(mt.forward, n), up = Vector3.Reflect(mt.up, n);
            _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(fwd, up));
            _cam.clearFlags = main.clearFlags;
            _cam.backgroundColor = main.backgroundColor;
            _cam.cullingMask = Together.Avatars.AvatarBody.Mask(main.cullingMask, false) & ~(1 << 31);      // (a mirror shows my whole body, head and all)
            _cam.nearClipPlane = 0.03f;
            _cam.farClipPlane = main.farClipPlane;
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
            foreach (var g in All)
            {
                if (g.r == null) continue;
                g.r.sharedMaterials = mine && g.slot >= 0 ? g.live : g.plain;
            }
        }
    }
}
