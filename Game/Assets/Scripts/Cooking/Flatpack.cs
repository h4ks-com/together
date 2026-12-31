using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// The phone's Home store: anything in the builder's catalogue, at the supermarket's prices, delivered in a box to
    /// the front door (or to the door of the buyer's own house on the street). Furniture comes flat-packed, rugs rolled,
    /// small things, plants, screens and ornaments in a box their own shape. Carry or drag the box where it should be,
    /// then point at it and press Use: "build" puts it together there, "unpack" takes it out. Pictures, mirrors and TVs
    /// go on the nearest wall; a mirror ball goes up on the ceiling.
    /// </summary>
    public static class Flatpack
    {
        public const string Box = "flatpack_box";
        public const float Delivery = 3.99f;
        public const int MaxOrder = 20;

        public static string Inside(string catalogueId)
        {
            if (catalogueId == null || !catalogueId.StartsWith(Box + "~")) return null;
            return catalogueId.Substring(Box.Length + 1);
        }

        static readonly HashSet<string> Shaped = new HashSet<string> { "plants", "electronics", "decor", "frames", "toys", "seasonal", "kitchen" };

        /// <summary>The box a thing comes in: "flat" (put together), "roll" (a rug) or "parcel" (as it is).</summary>
        public static Vector3 BoxSize(string cid, out string kind)
        {
            var s = Wares.Size(cid);
            string cat = Wares.Category(cid);
            float big = Mathf.Max(s.x, s.y, s.z);
            if (s.y < 0.05f && Mathf.Max(s.x, s.z) > 0.6f) { kind = "roll"; return new Vector3(Mathf.Min(s.x, s.z) + 0.06f, 0.24f, 0.24f); }
            if (big <= 0.6f || Shaped.Contains(cat) || Ride.KindOf(cid) is Ride.Kind wheels && wheels.Foot) { kind = "parcel"; return s + Vector3.one * 0.06f; }
            kind = "flat";
            var d = new[] { s.x, s.y, s.z }.OrderByDescending(v => v).ToArray();
            float L = Mathf.Min(d[0], 2.1f) + 0.04f, W = Mathf.Min(d[1], 0.78f) + 0.04f;
            float T = Mathf.Clamp(d[0] * d[1] * d[2] * 0.22f / (L * W), 0.07f, 0.42f);
            return new Vector3(L, T, W);
        }

        public static string Word(string cid) { BoxSize(cid, out var k); return k == "flat" ? "build" : "unpack"; }

        // ------------------------------------------------------------------ the box itself

        static Material _card, _tape, _paper;
        static Material Mat(Color c, float smooth)
        {
            var m = new Material(Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "box " + c };
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static GameObject Part(Transform parent, string name, Vector3 at, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>A cardboard box for this thing ("flatpack_box~sofa_02"): the size of what is in it, taped shut, with
        /// a label showing its picture and name.</summary>
        public static GameObject Make(string catalogueId)
        {
            string cid = Inside(catalogueId) ?? "";
            var size = BoxSize(cid, out string kind);
            if (_card == null) { _card = Mat(new Color(0.74f, 0.57f, 0.38f), 0.1f); _tape = Mat(new Color(0.6f, 0.45f, 0.27f), 0.6f); _paper = Mat(Color.white, 0.2f); }
            var go = new GameObject("flatpack box");
            var col = go.AddComponent<BoxCollider>();
            col.size = size; col.center = Vector3.up * size.y / 2f;
            Part(go.transform, "Cardboard", Vector3.up * size.y / 2f, size, _card);
            Part(go.transform, "Tape", new Vector3(0, size.y + 0.0015f, 0), new Vector3(size.x + 0.004f, 0.003f, 0.055f), _tape);
            foreach (int side in new[] { -1, 1 })
                Part(go.transform, "Tape end", new Vector3(side * (size.x / 2f + 0.0015f), size.y * 0.8f, 0), new Vector3(0.003f, size.y * 0.4f, 0.055f), _tape);
            // the label: its picture and its name, on top beside the tape
            float lw = Mathf.Min(0.24f, size.x * 0.4f), ld = Mathf.Min(0.18f, size.z * 0.42f);
            float lx = -size.x / 4f, lz = -(size.z / 4f + 0.01f);
            if (ld > 0.05f)
            {
                var label = Part(go.transform, "Label", new Vector3(lx, size.y + 0.001f, lz), new Vector3(lw, 0.002f, ld), _paper);
                var pic = Thumbs.OnWhite(cid);
                if (pic != null)
                {
                    var m = new Material(_paper) { name = "label " + cid };
                    m.SetTexture("_BaseMap", pic);
                    var p = Part(go.transform, "Picture", new Vector3(lx - lw * 0.22f, size.y + 0.0025f, lz), new Vector3(Mathf.Min(lw * 0.5f, ld * 0.9f), 0.001f, Mathf.Min(lw * 0.5f, ld * 0.9f)), m);
                    p.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                }
                string name = Wares.NameOf(cid) ?? cid;
                Supermarket.Words(go.transform, name.Length > 22 ? name.Substring(0, 21) + "…" : name, go.transform.TransformPoint(new Vector3(lx + lw * 0.25f, size.y + 0.004f, lz)),
                    Quaternion.Euler(90f, 0, 0), Mathf.Min(0.022f, ld * 0.16f), new Color(0.2f, 0.16f, 0.12f));
            }
            return go;
        }

        // ------------------------------------------------------------------ ordering (the host keeps the books)

        public static string OrderMine(List<string> ids)
        {
            ids = ids.Where(i => Wares.Get(i) is Ware w && !w.Food).Take(MaxOrder).ToList();
            if (ids.Count == 0) return "Nothing in the basket.";
            var net = NetGame.Instance;
            if (Kitchen.Decides) return Order(net != null ? net.playerName : "Player", Identity.Print, ids, 255);
            net.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["boxes"] = new JArray(ids.ToArray()) }.ToString(Formatting.None));
            return "Ordered.";
        }

        public static float Cost(IEnumerable<string> ids) => ids.Select(Wares.Get).Where(w => w != null && !w.Food).Sum(w => w.price) + Delivery;

        public static string Order(string name, string print, List<string> ids, byte from)
        {
            ids = ids.Where(i => Wares.Get(i) is Ware w && !w.Food).Take(MaxOrder).ToList();
            float cost = Cost(ids);
            bool own = Property.DeliveryDoor(print, out _, out _);
            string said;
            if (ids.Count == 0) said = "Nothing in the basket.";
            else if (!Wallet.Spend(name, cost, "the Home store (" + ids.Count + " things)")) said = "Not enough money: that comes to " + Food.Money(cost) + ".";
            else
            {
                said = $"Paid {Food.Money(cost)}. {(ids.Count == 1 ? "It comes in a box" : ids.Count + " boxes")}, at {(own ? "your own front door" : "the front door")} in a moment.";
                if (Kitchen.Instance != null) Kitchen.Instance.StartCoroutine(Deliver(ids, name, print, from));
            }
            var net = NetGame.Instance;
            if (from != 255 && net != null && net.InRoom) net.SendEnvelope(from, "wallet", new JObject { ["said"] = said }.ToString(Formatting.None));
            Debug.Log($"[Store] {name} ordered {ids.Count}: {said}");
            return said;
        }

        static System.Collections.IEnumerator Deliver(List<string> ids, string name, string print, byte from)
        {
            yield return new WaitForSeconds(Application.isBatchMode ? 0.5f : 8f);
            bool own = Property.DeliveryDoor(print, out var at, out var rot);
            if (!own) Stock.DoorSpot(out at, out rot);
            var taken = new List<(Vector3 at, float r)>();
            string first = null;
            foreach (var id in ids)
            {
                string cid = Wares.Get(id).model;
                var size = BoxSize(cid, out _);
                float m = Mathf.Max(size.x, size.z);
                Physics.SyncTransforms();
                var spot = Shop.FreeFloor(at, new Vector3(m, size.y, m), taken);
                taken.Add((spot, m * 0.5f + 0.05f));
                string key = HouseLayout.NewKey();
                first = first ?? key;
                HouseLayout.Apply(new HouseLayout.State { key = key, id = Box + "~" + cid, present = true, pos = spot, rot = rot }, true);
                yield return null;
            }
            if (first != null) Kitchen.Fx("ready", first);
            string words = $"Your Home store order is at {(own ? "your front door" : "the front door")}: {(ids.Count == 1 ? "one box" : ids.Count + " boxes")}. Bring each where it should go, then point at it and press E.";
            var net = NetGame.Instance;
            if (from == 255 || net == null || !net.InRoom) Together.UI.Toasts.Say("home", words, "wallet");
            else net.SendEnvelope(from, "wallet", new JObject { ["said"] = words }.ToString(Formatting.None));
            Debug.Log($"[Store] delivered {ids.Count} boxes for {name} at {at}");
        }

        // ------------------------------------------------------------------ putting it together

        static Vector3 P(string s)
        {
            var p = (s ?? "0,0,0").Split(',');
            return new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
        }
        public static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###}", v.x, v.y, v.z);
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>The game that decides: the box goes, and what was in it stands (or hangs) where it was.</summary>
        public static void Build(JObject a, int by, string who)
        {
            string k = (string)a["k"];
            if (!Kitchen.Thing(k, out var box)) return;
            string cid = Inside(box.catalogueId);
            var w = cid != null ? Wares.Get(Wares.Home + cid) : null;
            if (w == null) return;
            Vector3 me = P((string)a["me"]);
            var b = box.Bounds;
            var floor = new Vector3(b.center.x, b.min.y, b.center.z);
            // turned square with the box, its front towards whoever is building it
            float yaw0 = box.transform.eulerAngles.y, bestDot = -9f;
            Quaternion rot = box.transform.rotation;
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, yaw0 + i * 90f, 0);
                var to = me - floor; to.y = 0;
                float d = Vector3.Dot(q * Vector3.forward, to.normalized);
                if (d > bestDot) { bestDot = d; rot = q; }
            }
            bool wall = BuildMode.HangsOnWallId(cid), ceiling = BuildMode.HangsFromCeilingId(cid);
            Vector3 spot = floor;
            if (!wall && !ceiling && !Room(floor, w.size, rot, box, out spot))
            {
                Kitchen.Fx("hint", k, $"There isn't room to put the {w.name} together here: move the box somewhere clearer.", by);
                return;
            }
            Kitchen.Remove(box);
            string key = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = key, id = cid, present = true, pos = spot, rot = rot }, true);
            string done = Cap(w.name) + (Word(cid) == "build" ? " put together." : " unpacked.");
            if ((wall || ceiling) && Placed.All.TryGetValue(key, out var p))
            {
                Physics.SyncTransforms();
                if (ceiling)
                {
                    float tall = p.Bounds.size.y;
                    var up = new Vector3(floor.x, Together.Games.DiscoBall.CeilingAbove(floor + Vector3.up * 1.2f, p.transform) - tall, floor.z);
                    HouseLayout.Apply(new HouseLayout.State { key = key, id = cid, present = true, pos = up, rot = rot }, true);
                    done = Cap(w.name) + " hung from the ceiling.";
                }
                else if (Hang(p, floor, cid, out var hp, out var hr))
                {
                    HouseLayout.Apply(new HouseLayout.State { key = key, id = cid, present = true, pos = hp, rot = hr }, true);
                    done = Cap(w.name) + " hung on the wall.";
                }
                else
                {
                    Room(floor, w.size, rot, null, out var fs);
                    HouseLayout.Apply(new HouseLayout.State { key = key, id = cid, present = true, pos = fs, rot = rot }, true);
                    done = Cap(w.name) + " unpacked: no wall near enough to hang it on, so it stands on the floor.";
                }
            }
            Kitchen.Fx("built", key, done, by);
            Debug.Log($"[Store] {who} built {cid} at {spot} from box {k}");
        }

        /// <summary>Somewhere on this floor, here or close by in the same room, with room for a thing this size.</summary>
        public static bool Room(Vector3 floor, Vector3 size, Quaternion rot, Placed ignore, out Vector3 spot)
        {
            Physics.SyncTransforms();
            var half = new Vector3(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f) * 0.95f;
            bool Clear(Vector3 p)
            {
                foreach (var c in Physics.OverlapBox(p + Vector3.up * (size.y * 0.5f + 0.04f), half, rot, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (ignore != null && c.transform.IsChildOf(ignore.transform)) continue;
                    if (c.GetComponent<CharacterController>() != null || c.GetComponentInParent<FirstPersonController>() != null) continue;
                    if (c.bounds.max.y <= p.y + 0.07f) continue;      // the floor, a rug
                    return false;
                }
                return true;
            }
            spot = floor;
            if (Clear(floor)) return true;
            for (float ring = 0.25f; ring <= 2.01f; ring += 0.25f)
                for (int i = 0; i < 16; i++)
                {
                    float an = i * Mathf.PI / 8f;
                    var c = floor + new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)) * ring;
                    if (!Physics.Raycast(c + Vector3.up * 0.6f, Vector3.down, out var h, 1.2f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.point.y - floor.y) > 0.12f) continue;
                    c.y = h.point.y;
                    // the same room: no wall between
                    bool through = false;
                    foreach (var hit in Physics.RaycastAll(floor + Vector3.up * 0.5f, (c - floor).normalized, ring, ~0, QueryTriggerInteraction.Ignore))
                        if (hit.collider.GetComponentInParent<Placed>() == null && hit.collider.GetComponent<CharacterController>() == null) { through = true; break; }
                    if (through) continue;
                    if (Clear(c)) { spot = c; return true; }
                }
            return false;
        }

        /// <summary>Flat against the nearest wall, its middle at eye height (a TV a little lower).</summary>
        static bool Hang(Placed p, Vector3 floor, string cid, out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = default;
            float height = cid.StartsWith("tv_") || cid.Contains("monitor") || cid.Contains("cinema") ? 1.3f : 1.5f;
            var from = floor + Vector3.up * height;
            RaycastHit best = default; float bestD = 9f;
            for (int i = 0; i < 16; i++)
            {
                float an = i * Mathf.PI / 8f;
                foreach (var h in Physics.RaycastAll(from, new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)), 1.8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(p.transform) || h.collider.GetComponentInParent<Placed>() != null || h.collider.GetComponent<CharacterController>() != null) continue;
                    if (Mathf.Abs(h.normal.y) > 0.3f) continue;
                    if (h.distance < bestD) { bestD = h.distance; best = h; }
                }
            }
            if (bestD > 8f) return false;
            var n = new Vector3(best.normal.x, 0, best.normal.z).normalized;
            rot = Quaternion.LookRotation(n, Vector3.up);
            var t = p.transform;
            t.SetPositionAndRotation(best.point, rot);
            var b = p.Bounds;
            var offset = b.center - t.position;
            float depth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z))));
            pos = best.point + n * (depth + 0.005f) - offset;
            pos.y = from.y - offset.y;
            return true;
        }
    }

    /// <summary>A delivered box: carried or dragged like anything else; Use builds or unpacks what is in it.</summary>
    public class FlatpackBox : MonoBehaviour, IUsable, IWorded
    {
        Placed _p;
        string _cid;
        void Start()
        {
            _p = GetComponent<Placed>();
            _cid = _p != null ? Flatpack.Inside(_p.catalogueId) : null;
            if (_p != null && _cid != null) _p.label = "box (" + (Wares.NameOf(_cid) ?? _cid) + ")";
        }
        public string Word(FirstPersonController me) => _cid == null ? null : Flatpack.Word(_cid);
        public void Use(FirstPersonController by)
        {
            if (_p == null || _p.key == null || by == null) return;
            Kitchen.Do("build", new JObject { ["k"] = _p.key, ["me"] = Flatpack.V(by.transform.position) });
        }
    }

    /// <summary>The catalogue's little pictures, readable: on white for a box's label, as PNG for the phone.</summary>
    public static class Thumbs
    {
        static readonly Dictionary<string, Texture2D> _white = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, byte[]> _png = new Dictionary<string, byte[]>();

        public static Texture2D OnWhite(string cid)
        {
            if (string.IsNullOrEmpty(cid)) return null;
            if (_white.TryGetValue(cid, out var t)) return t;
            t = Read(cid, 128);
            if (t != null)
            {
                var px = t.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    float a = px[i].a / 255f;
                    px[i] = new Color32((byte)(px[i].r * a + 255 * (1 - a)), (byte)(px[i].g * a + 255 * (1 - a)), (byte)(px[i].b * a + 255 * (1 - a)), 255);
                }
                t.SetPixels32(px); t.Apply();
            }
            return _white[cid] = t;
        }

        public static byte[] Png(string cid)
        {
            if (string.IsNullOrEmpty(cid)) return null;
            if (_png.TryGetValue(cid, out var b)) return b;
            var t = Read(cid, 128);
            b = t != null ? t.EncodeToPNG() : null;
            if (t != null) Object.Destroy(t);
            return _png[cid] = b;
        }

        /// <summary>The same two for the phone's pages, which ask for fifty at a stroke: only the reading of the picture is done on the main thread, the packing on another.</summary>
        public static async System.Threading.Tasks.Task<byte[]> PngSoon(string cid, bool trim)
        {
            if (string.IsNullOrEmpty(cid)) return null; var kept = trim ? _trim : _png; byte[] b = null;
            var (raw, size, done) = await Together.Phone.MainThread.Run(() =>
            {
                if (kept.TryGetValue(cid, out var had)) return (null, 0, had);
                var t = Read(cid, trim ? 256 : 128); if (t == null) return ((byte[])null, 0, kept[cid] = null);
                var bytes = t.GetRawTextureData(); int w = t.width; Object.Destroy(t); return (bytes, w, (byte[])null);
            });
            if (raw == null) return done;
            b = await System.Threading.Tasks.Task.Run(() =>
            {
                if (trim) raw = Trim(raw, ref size);
                return raw == null ? null : ImageConversion.EncodeArrayToPNG(raw, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, (uint)size, (uint)size);
            });
            await Together.Phone.MainThread.Run(() => kept[cid] = b); return b;
        }
        // (the square round what is in the picture, with a little air; null: nothing in it)
        static byte[] Trim(byte[] px, ref int size)
        {
            int w = size, h = size, x0 = w, x1 = -1, y0 = h, y1 = -1;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[(y * w + x) * 4 + 3] > 24) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            if (x1 < x0) return null;
            int side = Mathf.Max(x1 - x0 + 1, y1 - y0 + 1); side += Mathf.Max(4, side / 10) * 2; int ox = (x0 + x1 + 1 - side) / 2, oy = (y0 + y1 + 1 - side) / 2; var cut = new byte[side * side * 4];
            for (int y = 0; y < side; y++) for (int x = 0; x < side; x++) { int sx = ox + x, sy = oy + y; if (sx >= 0 && sx < w && sy >= 0 && sy < h) System.Array.Copy(px, (sy * w + sx) * 4, cut, (y * side + x) * 4, 4); }
            size = side; return cut;
        }

        static readonly Dictionary<string, byte[]> _trim = new Dictionary<string, byte[]>();
        /// <summary>The picture cut down to the thing in it, square, with a little air round it: an animal's is small
        /// in the middle of its picture (a crow fills a fifth of it), too small to know it by on a pet's tile in the
        /// Pets app. Null if there is no picture, or nothing in it.</summary>
        public static byte[] PngTrim(string cid)
        {
            if (string.IsNullOrEmpty(cid)) return null;
            if (_trim.TryGetValue(cid, out var b)) return b;
            var t = Read(cid, 256); b = null;
            if (t != null)
            {
                var px = t.GetPixels32(); int w = t.width, h = t.height, x0 = w, x1 = -1, y0 = h, y1 = -1;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 24) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                if (x1 >= x0)
                {
                    int side = Mathf.Max(x1 - x0 + 1, y1 - y0 + 1); side += Mathf.Max(4, side / 10) * 2;
                    int ox = (x0 + x1 + 1 - side) / 2, oy = (y0 + y1 + 1 - side) / 2; var cut = new Color32[side * side];
                    for (int y = 0; y < side; y++) for (int x = 0; x < side; x++) { int sx = ox + x, sy = oy + y; cut[y * side + x] = sx >= 0 && sx < w && sy >= 0 && sy < h ? px[sy * w + sx] : new Color32(0, 0, 0, 0); }
                    var c = new Texture2D(side, side, TextureFormat.RGBA32, false); c.SetPixels32(cut); c.Apply(); b = c.EncodeToPNG(); Object.Destroy(c);
                }
                Object.Destroy(t);
            }
            return _trim[cid] = b;
        }

        static Texture2D Read(string cid, int size)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            var src = Resources.Load<Texture2D>("CatalogueThumbs/" + cid);
            if (src == null) return null;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var was = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            t.Apply();
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            return t;
        }
    }
}
