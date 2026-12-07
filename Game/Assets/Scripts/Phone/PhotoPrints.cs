using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// Photos printed into picture frames. A print is an ordinary placed frame whose catalogue id carries the photo
    /// ("fancy_picture_frame#photo=ab12..."), so it is saved and shared exactly like any other placed thing; the photo
    /// itself is sent once to everyone and kept by each game in a cache folder. A frame whose photo hasn't arrived yet
    /// shows its usual picture until it does.
    /// </summary>
    public static class PhotoPrints
    {
        static string Folder => Path.Combine(Application.persistentDataPath, "prints");
        static readonly Dictionary<string, List<GameObject>> Waiting = new Dictionary<string, List<GameObject>>();
        static readonly Dictionary<string, Texture2D> Loaded = new Dictionary<string, Texture2D>();

        public static string Hash(byte[] bytes)
        {
            using (var sha = SHA1.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").Substring(0, 24).ToLowerInvariant();
        }

        /// <summary>Splits "frame#photo=hash" into the frame's id and the photo (null if none).</summary>
        public static string Split(string catalogueId, out string photo)
        {
            photo = null;
            int at = catalogueId.IndexOf("#photo=", StringComparison.Ordinal);
            if (at < 0) return catalogueId;
            photo = catalogueId.Substring(at + 7);
            if (photo.Length == 0 || photo.Length > 64) photo = null;
            return catalogueId.Substring(0, at);
        }

        public static bool Have(string hash) => File.Exists(PathOf(hash));
        public static string PathOf(string hash) => Path.Combine(Folder, hash + ".jpg");

        public static byte[] Bytes(string hash) => Have(hash) ? File.ReadAllBytes(PathOf(hash)) : null;

        /// <summary>Keeps a photo that has arrived, and puts it on every frame that was waiting for it.</summary>
        public static void Store(string hash, byte[] jpg)
        {
            if (string.IsNullOrEmpty(hash) || jpg == null || jpg.Length == 0) return;
            try
            {
                Directory.CreateDirectory(Folder);
                if (!Have(hash)) File.WriteAllBytes(PathOf(hash), jpg);
            }
            catch (Exception e) { Debug.LogWarning("[Prints] couldn't keep a photo: " + e.Message); }
            if (Waiting.TryGetValue(hash, out var list))
            {
                Waiting.Remove(hash);
                foreach (var go in list) if (go != null) Apply(go, hash);
            }
        }

        /// <summary>Puts the photo on a frame's picture (or waits for it to arrive).</summary>
        public static void Apply(GameObject frame, string hash)
        {
            if (frame == null || string.IsNullOrEmpty(hash)) return;
            var tex = Texture(hash);
            if (tex == null)
            {
                if (!Waiting.TryGetValue(hash, out var list)) Waiting[hash] = list = new List<GameObject>();
                list.Add(frame);
                return;
            }
            bool any = false;
            foreach (var r in frame.GetComponentsInChildren<Renderer>(true))
            {
                // the picture is a material slot ("photo_slot") or a part named for it
                var shared = r.sharedMaterials;
                var mats = r.materials;
                bool partIsPicture = IsPictureName(r.name);
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string mn = shared.Length > i && shared[i] != null ? shared[i].name : "";
                    if (!(IsPictureName(mn) || (partIsPicture && mats.Length == 1))) continue;
                    SetPicture(mats[i], tex);
                    changed = true;
                }
                if (changed) { r.materials = mats; any = true; }
            }
            if (!any)
            {
                // no part named as the picture: use the flattest, biggest-faced part facing the front
                Renderer best = null; float bestArea = 0;
                foreach (var r in frame.GetComponentsInChildren<Renderer>(true))
                {
                    var s = r.bounds.size;
                    float area = s.x * s.y;
                    if (s.z < Mathf.Min(s.x, s.y) * 0.25f && area > bestArea) { best = r; bestArea = area; }
                }
                if (best != null) Show(best, tex);
            }
        }

        static bool IsPictureName(string n)
        {
            n = (n ?? "").ToLowerInvariant();
            return n.Contains("photo") || n.Contains("picture") || n.StartsWith("art");
        }

        static void SetPicture(Material m, Texture2D tex)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Recolour")) m.SetFloat("_Recolour", 0f);
        }

        static void Show(Renderer r, Texture2D tex)
        {
            var mats = r.materials;
            for (int i = 0; i < mats.Length; i++) SetPicture(mats[i], tex);
            r.materials = mats;
        }

        static Texture2D Texture(string hash)
        {
            if (Loaded.TryGetValue(hash, out var t) && t != null) return t;
            var bytes = Bytes(hash);
            if (bytes == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "print_" + hash, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            t.LoadImage(bytes);
            Loaded[hash] = t;
            return t;
        }

        /// <summary>A photo cropped to the frame's usual shape (4:5 portrait) and sized for printing, as JPEG.</summary>
        public static byte[] PrepareForPrint(byte[] photo)
        {
            var src = new Texture2D(2, 2);
            if (!src.LoadImage(photo)) return photo;
            float want = 4f / 5f;
            int w = src.width, h = src.height;
            int cw = w, ch = h;
            if ((float)w / h > want) cw = Mathf.RoundToInt(h * want); else ch = Mathf.RoundToInt(w / want);
            var rt = RenderTexture.GetTemporary(800, 1000, 0);
            Graphics.Blit(src, rt, new Vector2((float)cw / w, (float)ch / h), new Vector2((w - cw) / 2f / w, (h - ch) / 2f / h));
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var outTex = new Texture2D(800, 1000, TextureFormat.RGB24, false);
            outTex.ReadPixels(new Rect(0, 0, 800, 1000), 0, 0);
            outTex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var jpg = outTex.EncodeToJPG(88);
            UnityEngine.Object.Destroy(src);
            UnityEngine.Object.Destroy(outTex);
            return jpg;
        }
    }
}
