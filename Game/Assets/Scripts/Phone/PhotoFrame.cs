using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// A picture frame you can put your own photo in: point at it, press Use, and choose one from your phone or a picture
    /// file on your computer. The photo fills the frame's picture whatever its shape (round, heart, landscape), and things
    /// with several pictures (the string of polaroids, the corkboard) take one in each: the one you point at. Which photos
    /// are in it is part of the thing's id ("frame_wall_round#photo=ab12,,cd34"), so it is saved and shared as the thing is.
    /// </summary>
    public class PhotoFrame : MonoBehaviour, IUsable, IWorded
    {
        // which material is the picture, for frames whose model doesn't name it
        static readonly Dictionary<string, int[]> Pictures = new Dictionary<string, int[]>
        {
            ["fancy_picture_frame_01"] = new[] { 1 }, ["fancy_picture_frame_02"] = new[] { 1 },
            ["hanging_picture_frame_01"] = new[] { 1 }, ["hanging_picture_frame_02"] = new[] { 2 }, ["hanging_picture_frame_03"] = new[] { 1 },
            ["standing_picture_frame_01"] = new[] { 1 }, ["standing_picture_frame_02"] = new[] { 2 },
        };
        // and how far in front of it their glass is
        static readonly Dictionary<string, float> Glass = new Dictionary<string, float> { ["hanging_picture_frame_01"] = 0.0025f, ["standing_picture_frame_01"] = 0.003f, ["standing_picture_frame_02"] = 0.001f };

        class Slot
        {
            public Vector3 centre, right, up, normal;      // in the frame's own space
            public Vector2 size;
            public List<Vector3> tris = new List<Vector3>();
            public GameObject shown;
            public string hash;
        }

        readonly List<Slot> _slots = new List<Slot>();
        string _model;
        public int Slots => _slots.Count;
        public string ModelId => _model;

        /// <summary>The photo frame on this thing, made if it is one (null: it isn't).</summary>
        public static PhotoFrame On(GameObject go, string catalogueId = null)
        {
            if (go == null) return null;
            var f = go.GetComponent<PhotoFrame>();
            if (f != null) return f;
            if (string.IsNullOrEmpty(catalogueId)) catalogueId = go.GetComponent<Placed>()?.catalogueId;
            if (string.IsNullOrEmpty(catalogueId)) return null;
            string model = PhotoPrints.Split(catalogueId, out _).Split('@')[0];
            if (!Is(model)) return null;
            f = go.AddComponent<PhotoFrame>();
            f._model = model;
            f.FindPictures();
            if (f._slots.Count == 0) { Debug.LogWarning("[Frames] no picture found on " + model); DestroyImmediate(f); return null; }
            return f;
        }

        static bool Is(string model) => Pictures.ContainsKey(model) || model == "corkboard" || model.StartsWith("frame_");

        public string Word(FirstPersonController me) => "photo";

        public void Use(FirstPersonController by)
        {
            if (by.aiDriven) return;
            int slot = _slots.Count > 1 && by.LookingAt(out var hit) ? Nearest(hit.point) : 0;
            Together.UI.FramePicker.Open(this, slot);
        }

        int Nearest(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            int best = 0; float d = float.MaxValue;
            for (int i = 0; i < _slots.Count; i++)
            {
                float e = (_slots[i].centre - p).sqrMagnitude;
                if (e < d) { d = e; best = i; }
            }
            return best;
        }

        public bool Has(int slot) => slot < _slots.Count && !string.IsNullOrEmpty(_slots[slot].hash);
        public string Photos => string.Join(",", _slots.Select(s => s.hash ?? "")).TrimEnd(',');
        public Vector2 SizeOf(int slot) => _slots[slot].size;

        // ------------------------------------------------------------------ finding the pictures on the model

        void FindPictures()
        {
            var all = new List<(Vector3 a, Vector3 b, Vector3 c)>();
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                var r = mf.GetComponent<Renderer>();
                if (mesh == null || r == null || !mesh.isReadable) continue;
                var mats = r.sharedMaterials;
                var toMe = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var v = mesh.vertices;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    string n = mats[s] != null ? mats[s].name.ToLowerInvariant() : "";
                    bool named = n.Contains("photo_slot");
                    if (!named && Pictures.TryGetValue(_model, out var which)) named = which.Any(w => n.StartsWith("cc0_" + _model + "_" + w));
                    if (!named) continue;
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                        all.Add((toMe.MultiplyPoint3x4(v[t[i]]), toMe.MultiplyPoint3x4(v[t[i + 1]]), toMe.MultiplyPoint3x4(v[t[i + 2]])));
                }
            }
            // pieces that touch are one picture
            var group = Enumerable.Range(0, all.Count).ToArray();
            int Root(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < all.Count; i++)
                foreach (var p in new[] { all[i].a, all[i].b, all[i].c })
                {
                    var key = Vector3Int.RoundToInt(p * 5000f);
                    if (at.TryGetValue(key, out int j)) group[Root(i)] = Root(j); else at[key] = i;
                }
            foreach (var g in Enumerable.Range(0, all.Count).GroupBy(Root))
            {
                // only the faces turned outwards (a slip of card has a back and edges)
                Vector3 N((Vector3 a, Vector3 b, Vector3 c) t) => Vector3.Cross(t.b - t.a, t.c - t.a) * 0.5f;
                var facing = Vector3.zero;
                float area = 0;
                foreach (int i in g) { var x = N(all[i]); facing += x; area += x.magnitude; }
                facing = facing.magnitude > area * 0.3f ? facing.normalized : Vector3.forward;
                var front = g.Where(i => Vector3.Dot(N(all[i]).normalized, facing) > 0.5f).ToList();
                if (front.Count == 0) continue;
                var s = new Slot();
                foreach (int i in front) { s.normal += N(all[i]); s.tris.Add(all[i].a); s.tris.Add(all[i].b); s.tris.Add(all[i].c); }
                s.normal.Normalize();
                s.up = Vector3.ProjectOnPlane(Vector3.up, s.normal).normalized;
                s.right = Vector3.Cross(s.up, -s.normal);
                float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f, z = -1e9f;
                foreach (var p in s.tris)
                {
                    float x = Vector3.Dot(p, s.right), y = Vector3.Dot(p, s.up);
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                    z = Mathf.Max(z, Vector3.Dot(p, s.normal));
                }
                s.size = new Vector2(x1 - x0, y1 - y0);
                if (s.size.x < 0.015f || s.size.y < 0.015f) continue;
                s.centre = s.right * (x0 + x1) * 0.5f + s.up * (y0 + y1) * 0.5f + s.normal * z;
                _slots.Add(s);
            }
            _slots.Sort((a, b) => a.centre.x != b.centre.x ? b.centre.x.CompareTo(a.centre.x) : b.centre.y.CompareTo(a.centre.y));      // left to right as you face it
        }

        // ------------------------------------------------------------------ showing the photos

        /// <summary>Shows these photos ("hash" or "hash,,hash"); any that haven't arrived yet go in when they do.</summary>
        public void Set(string photos)
        {
            var h = (photos ?? "").Split(',');
            for (int i = 0; i < _slots.Count; i++)
            {
                string want = i < h.Length && PhotoPrints.Good(h[i]) ? h[i] : null;
                var s = _slots[i];
                if (s.hash == want && (want == null || s.shown != null)) continue;
                s.hash = want;
                if (s.shown != null) { Destroy(s.shown.GetComponent<MeshFilter>().sharedMesh); Destroy(s.shown.GetComponent<MeshRenderer>().sharedMaterial); Destroy(s.shown); s.shown = null; }
                if (want == null) continue;
                var tex = PhotoPrints.Texture(want);
                if (tex == null) { PhotoPrints.WaitFor(want, gameObject); continue; }
                s.shown = Fill(s, tex);
            }
        }

        /// <summary>The photo laid over the frame's own picture, the same outline, cropped to fill it evenly.</summary>
        GameObject Fill(Slot s, Texture2D tex)
        {
            float lift = 0.0006f + (Glass.TryGetValue(_model, out float glass) ? glass : 0f);
            float frame = s.size.x / s.size.y, photo = (float)tex.width / tex.height;
            var span = photo > frame ? new Vector2(frame / photo, 1) : new Vector2(1, photo / frame);
            var v = new Vector3[s.tris.Count]; var uv = new Vector2[v.Length]; var n = new Vector3[v.Length]; var t = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var d = s.tris[i] - s.centre;
                uv[i] = new Vector2(0.5f + Vector3.Dot(d, s.right) / s.size.x * span.x, 0.5f + Vector3.Dot(d, s.up) / s.size.y * span.y);
                v[i] = s.tris[i] + s.normal * lift;
                n[i] = s.normal;
                t[i] = i;
            }
            var m = new Mesh { name = "photo", vertices = v, uv = uv, normals = n, triangles = t };
            m.RecalculateTangents();
            var go = new GameObject("Photo");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "photo print" };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.28f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // ------------------------------------------------------------------ putting a photo in, for everyone

        /// <summary>Puts a picture (the bytes of a jpg or png) in, for everyone; null takes the photo out.</summary>
        public string Put(int slot, byte[] picture)
        {
            var placed = GetComponent<Placed>();
            if (placed == null || placed.key == null || slot >= _slots.Count) return "that frame has gone";
            byte[] jpg = null; string hash = "";
            if (picture != null)
            {
                jpg = PhotoPrints.Prepare(picture);
                if (jpg == null) return "that file isn't a picture the game can read (jpg or png)";
                hash = PhotoPrints.Hash(jpg);
                PhotoPrints.Store(hash, jpg);
            }
            var net = NetGame.Instance;
            if (net != null && net.InRoom)
            {
                net.SendEnvelope(NetGame.Everyone, "frame", new JObject { ["k"] = placed.key, ["i"] = slot, ["hash"] = hash }.ToString(Formatting.None), jpg);
                if (!net.IsHost) { Set(With(slot, hash)); return "it's in"; }      // (shown here at once; the host makes it so for everyone)
            }
            Change(placed, slot, hash);
            return "it's in";
        }

        string With(int slot, string hash)
        {
            var h = new string[_slots.Count];
            for (int i = 0; i < h.Length; i++) h[i] = i == slot ? hash : _slots[i].hash ?? "";
            return string.Join(",", h).TrimEnd(',');
        }

        static void Change(Placed placed, int slot, string hash)
        {
            var f = On(placed.gameObject);
            if (f == null || slot < 0 || slot >= f.Slots) return;
            string photos = f.With(slot, hash), id = PhotoPrints.Split(placed.catalogueId, out _) + (photos.Length > 0 ? "#photo=" + photos : "");
            var s = HouseLayout.Current(placed.key);
            if (!s.present) return;
            // (where it is now, which may not be where it was last put: somebody may be carrying it)
            s.id = id; s.pos = placed.transform.position; s.rot = placed.transform.rotation;
            HouseLayout.Do(s);
            Debug.Log($"[Frames] {placed.key} is now {id}");
        }

        /// <summary>Someone put a photo in a frame: everyone keeps the photo, and the host changes the frame.</summary>
        public static void Arrived(byte from, string who, JObject h, byte[] jpg)
        {
            if (h == null) return;
            string hash = (string)h["hash"] ?? "";
            if (hash.Length > 0)
            {
                if (jpg == null || jpg.Length == 0 || PhotoPrints.Hash(jpg) != hash) return;
                PhotoPrints.Store(hash, jpg);
            }
            var net = NetGame.Instance;
            if (net == null || !net.IsHost || from == net.MyId) return;
            if (!Placed.All.TryGetValue((string)h["k"] ?? "", out var p) || p == null) return;
            Change(p, (int?)h["i"] ?? 0, hash);
            Together.UI.Toasts.Tell("photo", who, hash.Length > 0 ? "put a photo in a frame" : "took a photo out of a frame", "frame:" + who);
        }
    }
}
