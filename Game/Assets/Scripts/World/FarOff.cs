using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Together.World
{
    /// <summary>
    /// Small things far off are not drawn. A tin on a shelf in the supermarket is less than a dot on the screen from the end
    /// of the street, and from the mountains so is a sofa; there are ten thousand such things in the city, and drawing them
    /// all for nothing took most of the time a picture has. Whatever would be smaller than about two dots is left out until
    /// somebody comes nearer (or looks through a lens that makes it bigger). It is the same for every camera that is on.
    /// People and animals are left alone (they have ways of their own), and so are the land and what grows on it.
    /// </summary>
    public class FarOff : MonoBehaviour
    {
        public static FarOff One { get; private set; }
        /// <summary>How many dots across a thing must be to be drawn.</summary>
        const float Dots = 1.7f;
        /// <summary>Anything nearer than this is never touched.</summary>
        const float Near = 45f;

        MeshRenderer[] _r = new MeshRenderer[4096]; Vector3[] _c = new Vector3[4096]; float[] _size = new float[4096]; bool[] _off = new bool[4096]; int[] _seen = new int[4096]; int _n;
        readonly Dictionary<int, int> _at = new Dictionary<int, int>(); readonly Stack<Transform> _walk = new Stack<Transform>(); int _round = 1, _next; Vector3 _was; Camera[] _cams = new Camera[8];
        readonly Vector3[] _eye = new Vector3[8]; readonly float[] _far = new float[8]; int _eyes; float _wasFar;
        /// <summary>For the tests: how many things are known, and how many of them are left out just now.</summary>
        public string Shown() { int o = 0; for (int i = 0; i < _n; i++) if (_off[i]) o++; return $"{_n} things known, {o} too small to draw"; }

        public static void Begin(Transform under) { if (One == null && !Town.Town.Blind) One = new GameObject("Small things far off").AddComponent<FarOff>(); }
        void OnDisable() { for (int i = 0; i < _n; i++) Turn(i, false); }

        void Turn(int i, bool off)
        {
            if (_off[i] == off) return; var r = _r[i]; if (r == null) { _off[i] = off; return; }
            if (off && r.forceRenderingOff) return;      // (put away by somebody else: theirs to bring back)
            r.forceRenderingOff = off; _off[i] = off;
        }

        readonly List<int> _forNow = new List<int>();
        /// <summary>A picture is about to be taken from somewhere else than where anybody looks from: what can be seen from there is brought back for it, until Again().</summary>
        public static void For(Vector3 eye, float fov, int high)
        {
            var o = One; if (o == null) return; o._forNow.Clear(); float far = Mathf.Max(720, high) / (2f * Mathf.Tan(Mathf.Clamp(fov, 1f, 170f) * 0.5f * Mathf.Deg2Rad)) / Dots;
            for (int i = 0; i < o._n; i++) if (o._off[i]) { float reach = Mathf.Max(Near, o._size[i] * far); if ((o._c[i] - eye).sqrMagnitude < reach * reach) { o.Turn(i, false); o._forNow.Add(i); } }
        }
        public static void Again() { var o = One; if (o == null) return; foreach (int i in o._forNow) if (i < o._n) o.Turn(i, true); o._forNow.Clear(); }

        void LateUpdate() { using (Hitches.Took("small things far off")) After(); }
        void After()
        {
            // ---- who is looking, and through what
            int n = Camera.allCamerasCount; if (_cams.Length < n) _cams = new Camera[n]; n = Camera.GetAllCameras(_cams); _eyes = 0;
            for (int i = 0; i < n && _eyes < _eye.Length; i++)
            {
                var c = _cams[i]; if (c == null || c.orthographic) continue; float high = Mathf.Max(720, c.pixelHeight); _eye[_eyes] = c.transform.position; _far[_eyes++] = high / (2f * Mathf.Tan(Mathf.Clamp(c.fieldOfView, 1f, 170f) * 0.5f * Mathf.Deg2Rad)) / Dots;
            }
            if (_eyes == 0) return;
            Look(500);
            // ---- a part of them each frame, and all of them at once after a jump or a change of lens
            bool all = (_eye[0] - _was).sqrMagnitude > 900f || Mathf.Abs(_far[0] - _wasFar) > _wasFar * 0.15f; int many = all ? _n : Mathf.Min(_n, _n / 8 + 64); if (all) { _was = _eye[0]; _wasFar = _far[0]; }
            for (int k = 0; k < many; k++)
            {
                if (_next >= _n) _next = 0; int i = _next++; float s = _size[i]; bool off = true; Vector3 at = _c[i];
                for (int e = 0; e < _eyes; e++) { float reach = Mathf.Max(Near, s * _far[e]) * (_off[i] ? 1f : 1.1f), dx = at.x - _eye[e].x, dy = at.y - _eye[e].y, dz = at.z - _eye[e].z; if (dx * dx + dy * dy + dz * dz < reach * reach) { off = false; break; } }
                if (off != _off[i]) Turn(i, off);
            }
            if (!all && _next < many) { _was = _eye[0]; _wasFar = _far[0]; }
        }

        /// <summary>The scene is gone over a little every frame, for things that are new, gone or have moved.</summary>
        void Look(int nodes)
        {
            if (_walk.Count == 0)
            {
                // (round once: what wasn't met any more is gone)
                for (int i = _n - 1; i >= 0; i--) if (_seen[i] < _round || _r[i] == null) Drop(i); _round++;
                for (int s = 0; s < SceneManager.sceneCount; s++) { var sc = SceneManager.GetSceneAt(s); if (sc.isLoaded) foreach (var g in sc.GetRootGameObjects()) _walk.Push(g.transform); }
            }
            while (nodes-- > 0 && _walk.Count > 0)
            {
                var t = _walk.Pop(); if (t == null || !t.gameObject.activeSelf || t is RectTransform) continue;
                if (t.TryGetComponent<Avatars.AvatarBody>(out _) || t.TryGetComponent<Animals.Creature>(out _) || t.TryGetComponent<Ground>(out _) || t.TryGetComponent<Forest>(out _) || t.TryGetComponent<Meadow>(out _) || t.TryGetComponent<BigWater>(out _)) continue;
                if (t.TryGetComponent<MeshRenderer>(out var r)) Meet(r); for (int i = t.childCount - 1; i >= 0; i--) _walk.Push(t.GetChild(i));
            }
        }
        void Meet(MeshRenderer r)
        {
            int id = r.GetInstanceID(); if (!_at.TryGetValue(id, out int i))
            {
                if (_n == _r.Length) { int m = _n * 2; System.Array.Resize(ref _r, m); System.Array.Resize(ref _c, m); System.Array.Resize(ref _size, m); System.Array.Resize(ref _off, m); System.Array.Resize(ref _seen, m); }
                i = _n++; _at[id] = i; _r[i] = r; _off[i] = false;
            }
            // (how big it looks: a long thin thing counts for less than its length)
            var b = r.bounds; var e = b.size; float x = e.x, y = e.y, z = e.z, big = Mathf.Max(x, Mathf.Max(y, z)), mid = Mathf.Max(Mathf.Min(x, y), Mathf.Min(Mathf.Max(x, y), z)); _c[i] = b.center; _seen[i] = _round;
            _size[i] = b.center.y < -300f ? 1e6f : Mathf.Sqrt(big * Mathf.Max(mid, big * 0.05f));      // (below the world stand the little stages things have their pictures taken on)
        }
        void Drop(int i)
        {
            Turn(i, false); if (!ReferenceEquals(_r[i], null)) _at.Remove(_r[i].GetInstanceID()); int l = --_n; if (i != l) { _r[i] = _r[l]; _c[i] = _c[l]; _size[i] = _size[l]; _off[i] = _off[l]; _seen[i] = _seen[l]; _at[_r[i].GetInstanceID()] = i; } _r[l] = null; _off[l] = false;
        }
    }
}
