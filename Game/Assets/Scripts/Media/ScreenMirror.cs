using System.Collections.Generic;
using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// Screens placed from the build catalogue (TVs, monitors, the cinema screen) show whatever the house's main TV is
    /// showing, while it is showing something; otherwise they are their own lit, blank selves. The picture only: the
    /// sound still comes from the main TV.
    /// </summary>
    public class ScreenMirror : MonoBehaviour
    {
        struct Slot { public Renderer r; public int index; public Material own; }
        readonly List<Slot> _slots = new List<Slot>();
        Material _showing;
        public static readonly List<ScreenMirror> All = new List<ScreenMirror>();

        /// <summary>The middle of its screen, in the world (where its sound comes from while it shows the TV's picture).</summary>
        public Vector3 Centre => _slots.Count > 0 && _slots[0].r != null ? _slots[0].r.bounds.center : transform.position;

        /// <summary>How far it reaches from there.</summary>
        public float Round => _slots.Count > 0 && _slots[0].r != null ? _slots[0].r.bounds.extents.magnitude : 1f;

        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); if (Chosen == this) Chosen = null; }

        /// <summary>Shown while this screen has nothing on it (the house TV's home screen).</summary>
        public GameObject idle;
        /// <summary>The one screen showing what is playing. Chosen when something starts: the screen nearest whoever
        /// started it, and the same screen for everyone in the room.</summary>
        public static ScreenMirror Chosen;

        public string Key
        {
            get
            {
                var p = GetComponentInParent<Together.Build.Placed>();
                return p != null && p.key != null ? p.key : name;
            }
        }

        public static ScreenMirror Find(string key)
        {
            foreach (var m in All) if (m != null && m.Key == key) return m;
            return null;
        }

        public static ScreenMirror Nearest(Vector3 to)
        {
            ScreenMirror best = null;
            float bestD = float.MaxValue;
            foreach (var m in All)
            {
                if (m == null || !m.isActiveAndEnabled || m._slots.Count == 0) continue;
                float d = (m.Centre - to).sqrMagnitude;
                if (d < bestD) { bestD = d; best = m; }
            }
            return best;
        }

        static Transform _ears;

        public static bool IsScreen(Material m) => m != null && (m.name.StartsWith("tv_screen") || m.name.StartsWith("pc_screen"));

        /// <summary>Adds the mirroring to a placed thing if it has a screen.</summary>
        public static void AddIfScreen(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (IsScreen(m)) { if (go.GetComponent<ScreenMirror>() == null) go.AddComponent<ScreenMirror>(); return; }
        }

        void Awake()
        {
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TvScreen>() != null) continue;      // the house's own TV says which part is its screen itself (AddSlot)
                var mats = r.sharedMaterials;
                var mf = r.GetComponent<MeshFilter>();
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                    if (IsScreen(mats[i])) { _slots.Add(new Slot { r = r, index = i, own = mats[i] }); any = true; }
                if (any && mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable) mf.sharedMesh = WithPicture(mf.sharedMesh, r, mats);
            }
        }

        /// <summary>A screen whose picture is already laid across it (the house's own TV).</summary>
        public void AddSlot(Renderer r, int index)
        {
            foreach (var s in _slots) if (s.r == r && s.index == index) return;
            _slots.Insert(0, new Slot { r = r, index = index, own = r.sharedMaterials[index] });
        }

        /// <summary>A copy of the mesh with the picture laid across its screen part: left to right and bottom to top as
        /// seen from in front (catalogue things come into the game with their front on their own +z).</summary>
        Mesh WithPicture(Mesh source, Renderer r, Material[] mats)
        {
            var mesh = Instantiate(source);
            mesh.name = source.name + "_screen";
            var v = mesh.vertices;
            var uv = new Vector2[v.Length];
            var old = mesh.uv;
            if (old != null && old.Length == v.Length) old.CopyTo(uv, 0);
            var toRoot = transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
            {
                if (!IsScreen(mats[s])) continue;
                var tris = mesh.GetTriangles(s);
                // the picture goes on the faces that look forward; edges and the back of the panel stay out of the measure
                float umin = float.MaxValue, umax = float.MinValue, vmin = float.MaxValue, vmax = float.MinValue;
                foreach (int i in tris)
                {
                    var p = toRoot.MultiplyPoint3x4(v[i]);
                    umin = Mathf.Min(umin, p.x); umax = Mathf.Max(umax, p.x); vmin = Mathf.Min(vmin, p.y); vmax = Mathf.Max(vmax, p.y);
                }
                _rect = new Rect(umin, vmin, umax - umin, vmax - vmin);
                _hasRect = true;
                foreach (int i in tris)
                {
                    var p = toRoot.MultiplyPoint3x4(v[i]);
                    uv[i] = new Vector2((umax - p.x) / Mathf.Max(1e-4f, umax - umin), (p.y - vmin) / Mathf.Max(1e-4f, vmax - vmin));      // the front is +z, so a viewer's left is the thing's +x
                }
            }
            mesh.uv = uv;
            return mesh;
        }

        Rect _rect;
        bool _hasRect;
        /// <summary>A picture shown on this screen instead of everything else (a house computer being used).</summary>
        public Material Override;

        /// <summary>Where on its picture (0..1 from the top left, as a viewer sees it) a point in the world is; false if not on it.</summary>
        public bool PictureUv(Vector3 world, out Vector2 uv)
        {
            uv = default;
            if (!_hasRect) return false;
            var p = transform.InverseTransformPoint(world);
            uv = new Vector2((_rect.xMax - p.x) / Mathf.Max(1e-4f, _rect.width), 1f - (p.y - _rect.yMin) / Mathf.Max(1e-4f, _rect.height));
            return uv.x >= -0.02f && uv.x <= 1.02f && uv.y >= -0.02f && uv.y <= 1.02f;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("screens");
            var main = TvScreen.Main;
            var live = main != null ? main.Live : null;
            if (Override != null) { if (_showing != Override) { _showing = Override; Show(Override); } return; }
            if (live != null && Chosen == null)
            {
                // nobody said which screen (or it was taken away): the one nearest me
                if (_ears == null) { var l = FindFirstObjectByType<AudioListener>(); if (l != null) _ears = l.transform; }
                Chosen = Nearest(_ears != null ? _ears.position : Vector3.zero);
            }
            if (Chosen != this) live = null;
            if (live == _showing) return;
            _showing = live;
            Show(live);
        }

        void Show(Material live)
        {
            if (idle != null) idle.SetActive(live == null);
            foreach (var s in _slots)
            {
                if (s.r == null) continue;
                var mats = s.r.sharedMaterials;
                mats[s.index] = live != null ? live : s.own;
                s.r.sharedMaterials = mats;
            }
        }
    }
}
