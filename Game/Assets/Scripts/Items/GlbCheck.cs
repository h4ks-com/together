using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Items
{
    /// <summary>
    /// Reads a thing's .glb file as plain data and says whether the game will load it, before the model loader ever
    /// sees it. A file can come from anyone in the room, so nothing in it is trusted: its size, its pieces' counts and
    /// places, its pictures, how deep it nests, whether it points outside itself. What it says about itself (its
    /// name, category, which parts do what) is read here too, every value checked and kept to what the game knows.
    /// </summary>
    public static class GlbCheck
    {
        public const int MaxBytes = 24 * 1024 * 1024;
        public const int MaxTris = 150000;
        public const int MaxImages = 32;
        public const int MaxImageSide = 4096;
        const long MaxPixels = 64L * 1024 * 1024;
        const int MaxJson = 4 * 1024 * 1024, MaxNodes = 2000, MaxDepth = 48, MaxNodeDepth = 64, MaxAccessors = 8192,
                  MaxViews = 4096, MaxPrimitives = 1024, MaxMaterials = 64, MaxCount = 4000000;
        static readonly HashSet<string> AllowedRequired = new HashSet<string> { "KHR_texture_transform", "KHR_materials_emissive_strength", "KHR_materials_unlit" };

        /// <summary>What a thing says about itself, checked.</summary>
        public class Facts
        {
            public string name = "Something", about = "", category = "your own", placement = "floor";
            public Vector3 size;                                   // width, height, depth (metres, the game's way round)
            public readonly Dictionary<string, string> roles = new Dictionary<string, string>();      // material name: screen, mirror, light, picture
            public readonly HashSet<string> recolour = new HashSet<string>();
            public bool hasLight;
            public Color lightColour = new Color(1f, 0.82f, 0.6f);
            public float lightRange = 4f, lightStrength = 1.4f, lightFlicker;
            public int tris, parts, seats;
        }

        static readonly HashSet<string> Categories = new HashSet<string> { "seating", "tables", "storage", "beds", "lights", "electronics", "decor", "frames", "kitchen", "bathroom", "plants", "games", "toys", "fitness", "outdoor", "seasonal" };
        static readonly HashSet<string> Placements = new HashSet<string> { "floor", "surface", "wall", "ceiling" };
        static readonly HashSet<string> Roles = new HashSet<string> { "screen", "mirror", "light", "picture" };

        /// <summary>Checks a file. True if the game can load it; why: what is wrong, in words.</summary>
        public static bool Check(byte[] bytes, out Facts facts, out string why)
        {
            facts = null;
            try { return Read(bytes, out facts, out why); }
            catch (Exception e) { why = "it can't be read (" + e.GetType().Name + ")"; return false; }
        }

        static bool Read(byte[] b, out Facts facts, out string why)
        {
            facts = null;
            if (b == null || b.Length < 28) { why = "it is too short to be a model"; return false; }
            if (b.Length > MaxBytes) { why = $"it is {b.Length / (1024 * 1024)} MB (at most {MaxBytes / (1024 * 1024)} MB)"; return false; }
            if (b[0] != 'g' || b[1] != 'l' || b[2] != 'T' || b[3] != 'F') { why = "it isn't a .glb model"; return false; }
            uint version = BitConverter.ToUInt32(b, 4), length = BitConverter.ToUInt32(b, 8);
            if (version != 2) { why = "it is an old kind of glTF (version " + version + ")"; return false; }
            if (length != b.Length) { why = "it is cut short or has something stuck on the end"; return false; }
            uint jsonLen = BitConverter.ToUInt32(b, 12), jsonType = BitConverter.ToUInt32(b, 16);
            if (jsonType != 0x4E4F534A || jsonLen > MaxJson || 20L + jsonLen > b.Length) { why = "its description is missing or too long"; return false; }
            long binStart = 20L + jsonLen, binLen = 0;
            if (binStart + 8 <= b.Length)
            {
                uint bl = BitConverter.ToUInt32(b, (int)binStart), bt = BitConverter.ToUInt32(b, (int)binStart + 4);
                if (bt != 0x004E4942 || binStart + 8 + bl > b.Length) { why = "its data is cut short"; return false; }
                binLen = bl;
            }
            JObject j;
            using (var reader = new JsonTextReader(new StringReader(Encoding.UTF8.GetString(b, 20, (int)jsonLen))) { MaxDepth = MaxDepth, DateParseHandling = DateParseHandling.None })
                j = JObject.Load(reader);

            // nothing from outside the file
            foreach (var req in Arr(j, "extensionsRequired"))
                if (!AllowedRequired.Contains((string)req)) { why = "it needs a glTF extension the game doesn't have (" + Clean((string)req, 40) + ")"; return false; }
            var buffers = Arr(j, "buffers");
            if (buffers.Count > 1) { why = "it has more than one data buffer"; return false; }
            long bufLen = 0;
            foreach (JObject buf in buffers)
            {
                if (buf["uri"] != null) { why = "it points to a file outside itself"; return false; }
                bufLen = (long?)buf["byteLength"] ?? -1;
                if (bufLen < 0 || bufLen > binLen) { why = "its data is shorter than it says"; return false; }
            }
            var views = Arr(j, "bufferViews");
            if (views.Count > MaxViews) { why = "it has too many pieces of data"; return false; }
            var viewLen = new long[views.Count];
            for (int i = 0; i < views.Count; i++)
            {
                var v = (JObject)views[i];
                long off = (long?)v["byteOffset"] ?? 0, len = (long?)v["byteLength"] ?? -1, stride = (long?)v["byteStride"] ?? 0;
                if ((int?)v["buffer"] != 0 || off < 0 || len < 0 || off + len > bufLen || stride < 0 || stride > 252) { why = "a piece of its data is outside the file"; return false; }
                viewLen[i] = len;
            }
            var accessors = Arr(j, "accessors");
            if (accessors.Count > MaxAccessors) { why = "it has too many pieces of data"; return false; }
            var accCount = new long[accessors.Count];
            for (int i = 0; i < accessors.Count; i++)
            {
                var a = (JObject)accessors[i];
                long count = (long?)a["count"] ?? -1, off = (long?)a["byteOffset"] ?? 0;
                if (count < 0 || count > MaxCount) { why = "a piece of its data claims a huge count (" + count + ")"; return false; }
                if (a["sparse"] != null) { why = "it uses sparse data, which the game doesn't read"; return false; }
                int view = (int?)a["bufferView"] ?? -1;
                if (view < 0 || view >= views.Count) { why = "a piece of its data has nowhere to be"; return false; }
                long elem = Comp((int?)a["componentType"] ?? 0) * Width((string)a["type"]);
                if (elem <= 0 || off < 0) { why = "a piece of its data is of an unknown kind"; return false; }
                long stride = (long?)views[view]["byteStride"] ?? 0;
                if (stride == 0) stride = elem;
                if (count > 0 && off + (count - 1) * stride + elem > viewLen[view]) { why = "a piece of its data runs outside the file"; return false; }
                accCount[i] = count;
            }

            // pictures: inside the file, PNG or JPEG, not too many or too big
            var images = Arr(j, "images");
            if (images.Count > MaxImages) { why = $"it has {images.Count} pictures (at most {MaxImages})"; return false; }
            long pixels = 0;
            foreach (JObject img in images)
            {
                if (img["uri"] != null) { why = "a picture points outside the file"; return false; }
                int view = (int?)img["bufferView"] ?? -1;
                if (view < 0 || view >= views.Count) { why = "a picture is missing"; return false; }
                long at = 20 + jsonLen + 8 + ((long?)views[view]["byteOffset"] ?? 0);
                if (!ImageSize(b, at, viewLen[view], out int w, out int h)) { why = "a picture is neither PNG nor JPEG"; return false; }
                if (w > MaxImageSide || h > MaxImageSide || w <= 0 || h <= 0) { why = $"a picture is {w} x {h} (at most {MaxImageSide} a side)"; return false; }
                pixels += (long)w * h;
            }
            if (pixels > MaxPixels) { why = "its pictures are too big all together"; return false; }
            if (Arr(j, "materials").Count > MaxMaterials) { why = "it has too many materials"; return false; }
            if (Arr(j, "skins").Count > 0) { why = "it has a skeleton (things don't bend: apply the armature first)"; return false; }

            // shapes: triangles only, and not too many of them
            long tris = 0; int prims = 0;
            foreach (JObject mesh in Arr(j, "meshes"))
                foreach (JObject p in Arr(mesh, "primitives"))
                {
                    if (++prims > MaxPrimitives) { why = "it has too many parts"; return false; }
                    int mode = (int?)p["mode"] ?? 4;
                    if (mode != 4) { why = "it has points or lines rather than faces"; return false; }
                    if (p["targets"] != null) { why = "it has shape keys (apply them first)"; return false; }
                    int pos = (int?)p["attributes"]?["POSITION"] ?? -1, ind = (int?)p["indices"] ?? -1;
                    if (pos < 0 || pos >= accessors.Count) { why = "a part has no shape"; return false; }
                    if (ind >= accessors.Count) { why = "a part's faces are missing"; return false; }
                    long n = ind >= 0 ? accCount[ind] : accCount[pos];
                    tris += n / 3;
                    foreach (var attr in ((JObject)p["attributes"]).Properties())
                    {
                        int k = (int?)attr.Value ?? -1;
                        if (k < 0 || k >= accessors.Count) { why = "a part's data is missing"; return false; }
                    }
                }
            if (tris > MaxTris) { why = $"it has {tris} triangles (at most {MaxTris})"; return false; }

            // nodes: not too many, every one in range, no loops, not too deep
            var nodes = Arr(j, "nodes");
            if (nodes.Count > MaxNodes) { why = $"it has {nodes.Count} objects (at most {MaxNodes})"; return false; }
            var parentOf = new int[nodes.Count];
            for (int i = 0; i < parentOf.Length; i++) parentOf[i] = -1;
            int meshCount = Arr(j, "meshes").Count;
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = (JObject)nodes[i];
                int m = (int?)n["mesh"] ?? -1;
                if (n["mesh"] != null && (m < 0 || m >= meshCount)) { why = "an object's shape is missing"; return false; }
                if (n["skin"] != null) { why = "an object is of a kind the game doesn't read"; return false; }
                foreach (var c in Arr(n, "children"))
                {
                    int k = (int?)c ?? -1;
                    if (k < 0 || k >= nodes.Count || k == i || parentOf[k] >= 0) { why = "its objects are tangled (a child in two places, or its own child)"; return false; }
                    parentOf[k] = i;
                }
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                int d = 0;
                for (int k = parentOf[i]; k >= 0; k = parentOf[k])
                    if (++d > MaxNodeDepth) { why = "its objects nest too deep (or round in a loop)"; return false; }
            }
            var scenes = Arr(j, "scenes");
            if (scenes.Count == 0) { why = "it has nothing in it"; return false; }
            foreach (var r in Arr((JObject)scenes[0], "nodes"))
            {
                int k = (int?)r ?? -1;
                if (k < 0 || k >= nodes.Count) { why = "its scene lists an object that isn't there"; return false; }
            }

            facts = ReadFacts(j, (JObject)scenes[0]);
            facts.tris = (int)tris;
            why = null;
            return true;
        }

        /// <summary>What the add-on wrote about the thing (scene extras, "together_item"), each value checked.</summary>
        static Facts ReadFacts(JObject j, JObject scene)
        {
            var f = new Facts();
            string text = (string)(scene["extras"] as JObject)?["together_item"];
            JObject t = null;
            if (text != null && text.Length <= 16384)
            {
                try
                {
                    using (var reader = new JsonTextReader(new StringReader(text)) { MaxDepth = 8, DateParseHandling = DateParseHandling.None })
                        t = JObject.Load(reader);
                }
                catch (Exception) { t = null; }
            }
            if (t == null)
            {
                // a model made without the add-on: it stands on the floor and does nothing special
                string s = Clean(Str(scene["name"]), 40);
                f.name = s != "" && s != "Scene" ? s : "Something";
                return f;
            }
            f.name = Clean(Str(t["name"]), 60);
            if (f.name == "") f.name = "Something";
            f.about = Clean(Str(t["about"]), 200);
            string cat = Str(t["category"]);
            f.category = Categories.Contains(cat) ? cat : "your own";
            string place = Str(t["placement"]);
            f.placement = Placements.Contains(place) ? place : "floor";
            if (t["size"] is JArray sz && sz.Count == 3)
                f.size = new Vector3(Num(sz[0], 0, 20), Num(sz[2], 0, 20), Num(sz[1], 0, 20));      // (Blender's width, depth, height)
            if (t["materials"] is JObject roles)
                foreach (var p in roles.Properties())
                {
                    string role = Str(p.Value);
                    if (Roles.Contains(role) && p.Name.Length <= 64 && f.roles.Count < 64) f.roles[p.Name] = role;
                }
            if (t["recolour"] is JArray rc)
                foreach (var r in rc) { string n = Str(r); if (n.Length > 0 && n.Length <= 64 && f.recolour.Count < 64) f.recolour.Add(n); }
            if (t["light"] is JObject l)
            {
                f.hasLight = true;
                if (ColorUtility.TryParseHtmlString(Str(l["colour"]), out var c) && Str(l["colour"]).StartsWith("#")) f.lightColour = c;
                f.lightRange = Num(l["range"], 0.5f, 12f, 4f);
                f.lightStrength = Num(l["strength"], 0.1f, 4f, 1.4f);
                f.lightFlicker = Num(l["flicker"], 0f, 0.3f, 0f);
            }
            if (t["parts"] is JArray parts) f.parts = Math.Min(parts.Count, 64);
            f.seats = (int)Num(t["seats"], 0, 64, 0);
            return f;
        }

        // ---------------------------------------------------------------- small readers

        static JArray Arr(JObject o, string key) => o?[key] as JArray ?? new JArray();
        static string Str(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : "";
        static float Num(JToken t, float lo, float hi, float otherwise = 0)
        {
            if (t == null || (t.Type != JTokenType.Float && t.Type != JTokenType.Integer)) return otherwise;
            double v = (double)t;
            return double.IsNaN(v) ? otherwise : (float)Math.Max(lo, Math.Min(hi, v));
        }

        /// <summary>Words from a file, made safe to show: printable characters only, no markup, kept short.</summary>
        public static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (char.IsControl(c) || c == '<' || c == '>' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) continue;
                sb.Append(c);
                if (sb.Length >= max) break;
            }
            return sb.ToString().Trim();
        }

        static long Comp(int type)
        {
            switch (type) { case 5120: case 5121: return 1; case 5122: case 5123: return 2; case 5125: case 5126: return 4; default: return 0; }
        }

        static long Width(string type)
        {
            switch (type) { case "SCALAR": return 1; case "VEC2": return 2; case "VEC3": return 3; case "VEC4": return 4; case "MAT2": return 4; case "MAT3": return 9; case "MAT4": return 16; default: return 0; }
        }

        /// <summary>A PNG's or JPEG's size, read from its header.</summary>
        static bool ImageSize(byte[] b, long at, long len, out int w, out int h)
        {
            w = h = 0;
            if (at < 0 || len < 24 || at + len > b.Length) return false;
            int p = (int)at;
            if (b[p] == 0x89 && b[p + 1] == 'P' && b[p + 2] == 'N' && b[p + 3] == 'G')
            {
                w = (b[p + 16] << 24) | (b[p + 17] << 16) | (b[p + 18] << 8) | b[p + 19];
                h = (b[p + 20] << 24) | (b[p + 21] << 16) | (b[p + 22] << 8) | b[p + 23];
                return true;
            }
            if (b[p] == 0xFF && b[p + 1] == 0xD8)
            {
                long i = p + 2, end = at + len;
                while (i + 9 < end)
                {
                    if (b[i] != 0xFF) { i++; continue; }
                    byte m = b[i + 1];
                    if (m == 0xD8 || m == 0x01 || (m >= 0xD0 && m <= 0xD7) || m == 0xFF) { i++; continue; }
                    int segLen = (b[i + 2] << 8) | b[i + 3];
                    if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
                    {
                        h = (b[i + 5] << 8) | b[i + 6];
                        w = (b[i + 7] << 8) | b[i + 8];
                        return true;
                    }
                    if (segLen < 2) return false;
                    i += 2 + segLen;
                }
            }
            return false;
        }
    }
}
