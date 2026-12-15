using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Items
{
    /// <summary>
    /// Test (-tg-itemstest, with -tg-items and -tg-itemscache pointing at the test's own folders): the things exported
    /// by the Blender add-on (my_tv, my_dining_chair, my_table_lamp, my_oval_mirror, my_bedside_cabinet, my_photo_frame)
    /// are placed and measured: size, front, resting on the floor, their marks working (screen, seat, light, mirror,
    /// door and drawer with spaces, photo), recolouring, collision, saving and loading, the drawer. Then bad files are
    /// offered and must be refused. In a room: the host places two of them for the guest (who has neither file) and
    /// asks for one only the guest has (-tg-itemswant hash); the guest measures what arrived. Lines: "[ItemsTest] ok" or
    /// "[ItemsTest] WRONG", then "[ItemsTest] done: N wrong" (host) or "[ItemsTest] guest done: N wrong".
    /// </summary>
    public class ItemsTest : MonoBehaviour
    {
        int _wrong, _ok;
        const string NetCab = "P:itemsnet_cab", NetLamp = "P:itemsnet_lamp", NetBox = "P:itemsnet_box";

        void Say(bool ok, string what)
        {
            if (ok) _ok++; else _wrong++;
            Debug.Log($"[ItemsTest] {(ok ? "ok   " : "WRONG")} {what}");
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        // the guest: what each of the host's things was when it first appeared here (before any file could arrive)
        readonly Dictionary<string, bool> _firstStandIn = new Dictionary<string, bool>();

        void Awake()
        {
            HouseLayout.Applied += s =>
            {
                if (s.key != NetCab && s.key != NetLamp || _firstStandIn.ContainsKey(s.key)) return;
                if (Placed.All.TryGetValue(s.key, out var p) && p != null) _firstStandIn[s.key] = UserItems.IsStandIn(p.gameObject);
            };
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(6f);
            HouseLayout.SaveEnabled = false;
            bool guest = Arg("-tg-join") != null;
            Debug.Log($"[ItemsTest] {(guest ? "guest" : "host")}: items folder {UserItems.Folder}, cache {UserItems.CacheFolder}");
            if (guest) { yield return Guest(); yield break; }
            StartCoroutine(HostShares());
            yield return Local();
            yield return BadFiles();
            yield return HostWaits();
            Debug.Log($"[ItemsTest] done: {_wrong} wrong, {_ok} ok");
        }

        // ------------------------------------------------------------------ the things themselves

        static UserItems.Entry ByFile(string file) => UserItems.Listed.FirstOrDefault(e => e.fileName == file);

        IEnumerator Local()
        {
            string[] files = { "my_tv.glb", "my_dining_chair.glb", "my_table_lamp.glb", "my_oval_mirror.glb", "my_bedside_cabinet.glb", "my_photo_frame.glb" };
            float until = Time.time + 40f;
            while (Time.time < until && files.Any(f => ByFile(f) == null || ByFile(f).template == null)) yield return new WaitForSeconds(0.5f);
            foreach (var f in files)
            {
                var e = ByFile(f);
                Say(e != null && e.template != null, $"{f} found in the Items folder and loaded" + (e != null ? $": \"{e.facts.name}\", {e.facts.category}, {e.facts.placement}, {e.facts.tris} triangles, id {e.Id}" : ""));
            }
            if (files.Any(f => ByFile(f)?.template == null)) yield break;

            var me = Together.Media.Radio.LocalPlayer();
            Vector3 fwd = me != null ? Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            Vector3 spot = (me != null ? me.transform.position : Vector3.zero) + fwd * 1.8f;
            float floor = Physics.Raycast(spot + Vector3.up * 1.2f, Vector3.down, out var fh, 4f, ~0, QueryTriggerInteraction.Ignore) ? fh.point.y : spot.y;
            spot.y = floor;
            var facing = Quaternion.LookRotation(-fwd, Vector3.up);      // their fronts towards the player
            Debug.Log($"[ItemsTest] placing at {spot}, floor {floor:0.000}, facing {facing.eulerAngles.y:0}");

            int n = 0;
            var keys = new Dictionary<string, string>();
            foreach (var f in files)
            {
                var e = ByFile(f);
                string id = e.Id, key = "P:itemstest" + (n++);
                if (f == "my_dining_chair.glb") id += "@mint";
                string photo = null;
                if (f == "my_photo_frame.glb") { photo = FakePhoto(); id += "#photo=" + photo; }
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = spot, rot = facing }, false);
                yield return null; yield return null;
                Physics.SyncTransforms();
                if (!Placed.All.TryGetValue(key, out var p)) { Say(false, f + " was placed"); continue; }
                keys[f] = key;
                Say(p.catalogueId == id && !UserItems.IsStandIn(p.gameObject), $"{f} placed as {id} (\"{p.label}\")");
                yield return Measure(f, e, p, floor, photo);
                // out of the way of the next (still placed: saved below)
                var s = HouseLayout.Current(key);
                s.pos = spot + Vector3.down * 40f + Vector3.right * 3f * n;
                HouseLayout.Apply(s, false);
                yield return null;
            }

            // the drawer: every one listed, under its category
            var bm = BuildMode.Instance;
            if (bm != null) { string d = bm.UserItemsInDrawer(); Say(files.All(f => d.Contains(ByFile(f).facts.name + " (" + char.ToUpper(UserItems.CategoryOf(ByFile(f))[0]))), "build mode's drawer lists them, each under its category: " + d); }
            else Say(false, "build mode is there to list them");

            // saving and loading: what the house keeps, written out as the save file is, everything taken away and
            // made again from the text
            var mine = HouseLayout.All().Where(s => keys.ContainsValue(s.key)).ToList();
            string text = JsonUtility.ToJson(new Wrap { states = mine });
            foreach (var s in mine) HouseLayout.Apply(new HouseLayout.State { key = s.key, id = s.id, present = false }, false);
            yield return null;
            bool gone = mine.All(s => !Placed.All.ContainsKey(s.key));
            var back = JsonUtility.FromJson<Wrap>(text).states;
            foreach (var s in back) HouseLayout.Apply(s, false);
            yield return null; yield return null;
            int same = 0; var notes = new List<string>();
            foreach (var s in back)
            {
                if (!Placed.All.TryGetValue(s.key, out var p)) { notes.Add(s.key + " missing"); continue; }
                bool ok = p.catalogueId == s.id && (p.transform.position - s.pos).magnitude < 0.001f && Quaternion.Angle(p.transform.rotation, s.rot) < 0.1f && !UserItems.IsStandIn(p.gameObject);
                if (ok) same++; else notes.Add(s.key);
            }
            Placed.All.TryGetValue(keys["my_tv.glb"], out var tv2); Placed.All.TryGetValue(keys["my_bedside_cabinet.glb"], out var cab2); Placed.All.TryGetValue(keys["my_table_lamp.glb"], out var lamp2);
            bool working = tv2 != null && tv2.GetComponent<Together.Media.ScreenMirror>() != null && cab2 != null && cab2.GetComponent<Openable>()?.Parts.Count == 2 && lamp2 != null && lamp2.GetComponent<Together.Games.Glow>() != null;
            Say(gone && same == back.Count && working, $"saved ({text.Length} characters for {mine.Count} things), taken away ({(gone ? "all gone" : "NOT gone")}), loaded again: {same} of {back.Count} back with the same id, place and turn{(notes.Count > 0 ? " (not: " + string.Join(", ", notes) + ")" : "")}; screen, doors and light working again: {working}");
            foreach (var s in back) HouseLayout.Apply(new HouseLayout.State { key = s.key, id = s.id, present = false }, false);
            yield return null;
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;

        [Serializable] class Wrap { public List<HouseLayout.State> states = new List<HouseLayout.State>(); }

        /// <summary>A photo for the frame, made here and kept only in memory (never in the player's prints folder).</summary>
        static string FakePhoto()
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGB24, false) { name = "itemstest_photo" };
            var px = new Color[64];
            for (int i = 0; i < 64; i++) px[i] = new Color((i % 8) / 7f, (i / 8) / 7f, 0.5f);
            tex.SetPixels(px); tex.Apply();
            string hash = "17e5c0ffee0000000000beef";
            var loaded = (Dictionary<string, Texture2D>)typeof(Together.Phone.PhotoPrints).GetField("Loaded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            loaded[hash] = tex;
            return hash;
        }

        /// <summary>The faces using a material (by name): their area-weighted normal and middle, in the world.</summary>
        static bool Faces(GameObject go, Func<string, bool> which, out Vector3 normal, out Vector3 middle, out Renderer on, out int sub)
        {
            normal = middle = Vector3.zero; on = null; sub = -1;
            float area = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var mats = r.sharedMaterials;
                var v = mf.sharedMesh.vertices;
                for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
                {
                    if (mats[s] == null || !which(mats[s].name)) continue;
                    on = r; sub = s;
                    var t = mf.sharedMesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = mf.transform.TransformPoint(v[t[i]]), b = mf.transform.TransformPoint(v[t[i + 1]]), c = mf.transform.TransformPoint(v[t[i + 2]]);
                        var cr = Vector3.Cross(b - a, c - a);
                        float ar = cr.magnitude / 2;
                        normal += cr / 2; middle += (a + b + c) / 3 * ar; area += ar;
                    }
                }
            }
            if (area <= 0) return false;
            normal = normal.normalized; middle /= area;
            return true;
        }

        static Bounds LocalBounds(Transform space)
        {
            bool any = false; var b = new Bounds();
            foreach (var mf in space.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var w = mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    var q = space.InverseTransformPoint(w);
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            return b;
        }

        IEnumerator Measure(string f, UserItems.Entry e, Placed p, float floor, string photo)
        {
            var t = p.transform;
            var lb = LocalBounds(t);
            var want = e.facts.size;
            float off = Mathf.Max(Mathf.Abs(lb.size.x - want.x), Mathf.Abs(lb.size.y - want.y), Mathf.Abs(lb.size.z - want.z));
            Say(off < 0.01f, $"{f}: size in the game {lb.size.x * 100:0} wide x {lb.size.y * 100:0} high x {lb.size.z * 100:0} deep cm; the add-on said {want.x * 100:0} x {want.y * 100:0} x {want.z * 100:0} (off by {off * 100:0.0} cm)");
            float bottom = p.Bounds.min.y - floor;
            Say(Mathf.Abs(bottom) < 0.005f && Mathf.Abs(lb.center.x) < 0.01f && Mathf.Abs(lb.center.z) < 0.01f, $"{f}: rests on the floor (its bottom {bottom * 1000:0.0} mm from it), standing on its middle (centre {lb.center.x * 100:0.0}, {lb.center.z * 100:0.0} cm off)");
            // collision: from in front, at half height, the thing is what is hit
            Vector3 mid = t.TransformPoint(new Vector3(lb.center.x, lb.center.y, lb.center.z));
            Vector3 from = mid + t.forward * (lb.extents.z + 0.5f);
            bool hit = Physics.Raycast(from, (mid - from).normalized, out var h, 1.0f, ~0, QueryTriggerInteraction.Ignore);
            bool mineHit = hit && h.collider.transform.IsChildOf(t);
            int cols = p.GetComponentsInChildren<Collider>().Count(c => c.enabled);
            Say(mineHit, $"{f}: solid: a ray from in front hits {(hit ? h.collider.name + (mineHit ? " (its own)" : " (something else)") : "nothing")} {(hit ? (h.point - mid).magnitude * 100 : 0):0} cm from its middle; {cols} colliders");

            if (f == "my_tv.glb")
            {
                var sm = p.GetComponent<Together.Media.ScreenMirror>();
                bool faces = Faces(p.gameObject, n => n.StartsWith("tv_screen"), out var nrm, out var c, out _, out _);
                Vector2 uv = default;
                bool on = sm != null && sm.PictureUv(c, out uv);
                Say(sm != null && faces && Vector3.Dot(nrm, t.forward) > 0.95f && on && Mathf.Abs(uv.x - 0.5f) < 0.05f && Mathf.Abs(uv.y - 0.5f) < 0.05f,
                    $"{f}: the marked face is a working screen (ScreenMirror {(sm != null ? "on" : "MISSING")}); it faces the front (dot {Vector3.Dot(nrm, t.forward):0.000}); its middle is at ({uv.x:0.00}, {uv.y:0.00}) of the picture; {(c.y - floor) * 100:0} cm up");
            }
            else if (f == "my_dining_chair.glb")
            {
                bool can = Together.World.Seats.CanSitOn(p.catalogueId);
                bool down = Physics.Raycast(mid + Vector3.up * 2f, Vector3.down, out var sh, 3f, ~0, QueryTriggerInteraction.Ignore);
                Vector3 seat = default; float yaw = 0;
                bool found = can && down && Together.World.Seats.TryFind(sh, from, 0f, out seat, out yaw);
                float dyaw = Mathf.Abs(Mathf.DeltaAngle(yaw, t.eulerAngles.y));
                Say(found && seat.y - floor > 0.4f && seat.y - floor < 0.56f && dyaw < 3f, $"{f}: can be sat on ({can}); the seat is {(seat.y - floor) * 100:0} cm up, {(new Vector2(seat.x - mid.x, seat.z - mid.z)).magnitude * 100:0} cm from its middle, facing {yaw:0} (the chair faces {t.eulerAngles.y:0}: {dyaw:0.0} apart)");
                // recoloured mint: the cushion
                Colours.Find("mint", out var mint);
                int painted = 0;
                var block = new MaterialPropertyBlock();
                foreach (var r in p.GetComponentsInChildren<Renderer>())
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                    {
                        if (!r.HasPropertyBlock()) continue;
                        r.GetPropertyBlock(block, i);
                        var col = block.GetColor("_BaseColor"); var to = block.GetColor("_RecolourTo");
                        if (Same(col, mint) || Same(to, mint)) painted++;
                    }
                Say(painted > 0 && e.facts.recolour.Count > 0, $"{f}: recoloured \"@mint\": {painted} of its materials painted mint (the maker marked {string.Join(", ", e.facts.recolour)})");
            }
            else if (f == "my_table_lamp.glb")
            {
                var g = p.GetComponent<Together.Games.Glow>();
                yield return null; yield return null;
                var light = p.GetComponentsInChildren<Light>(true).FirstOrDefault();
                var mark = p.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name.EndsWith("__at_light"));
                float d = light != null && mark != null ? (light.transform.position - mark.position).magnitude : -1;
                bool lit = light != null && light.enabled;
                int glowing = p.GetComponentsInChildren<Renderer>().Sum(r => r.sharedMaterials.Count(m => m != null && m.name.StartsWith("lamp_")));
                Say(g != null && lit && d >= 0 && d < 0.01f && glowing > 0, $"{f}: lights the room: a {(light != null ? light.color.ToString() : "MISSING")} light, range {(light != null ? light.range : 0):0.0} m, {(lit ? "on" : "off")}, {d * 100:0.0} cm from its light mark, {(light != null ? (light.transform.position.y - floor) * 100 : 0):0} cm up; {glowing} glowing materials");
                if (g != null)
                {
                    g.Set(false);
                    yield return null; yield return null;
                    bool offNow = light != null && !light.enabled;
                    g.Set(true);
                    yield return null; yield return null;
                    Say(offNow && light.enabled, $"{f}: E puts it out ({(offNow ? "dark" : "STILL LIT")}) and lights it again ({(light != null && light.enabled ? "lit" : "STILL DARK")})");
                }
            }
            else if (f == "my_oval_mirror.glb")
            {
                bool faces = Faces(p.gameObject, n => n == "mirror", out var nrm, out var c, out _, out _);
                Say(faces && Vector3.Dot(nrm, t.forward) > 0.95f && BuildMode.HangsOnWallId(p.catalogueId), $"{f}: its glass is the game's mirror material, facing the front (dot {Vector3.Dot(nrm, t.forward):0.000}), {(c.y - floor) * 100:0} cm up; hangs on walls in build mode: {BuildMode.HangsOnWallId(p.catalogueId)} (reflecting needs graphics: not in this test)");
            }
            else if (f == "my_bedside_cabinet.glb")
            {
                var o = p.GetComponent<Openable>();
                Say(o != null && o.Parts.Count == 2, $"{f}: {(o != null ? o.Parts.Count : 0)} moving parts ({(o != null ? string.Join(", ", o.Parts.Select(x => x.name + " " + x.kind)) : "")}), {(o != null ? o.Spaces.Count : 0)} spaces ({(o != null ? string.Join(", ", o.Spaces.Select(s => s.name + (s.part != null ? " in the " + s.part.name : ""))) : "")})");
                if (o != null)
                    foreach (var part in o.Parts)
                    {
                        var r = part.t.GetComponent<Renderer>();
                        Vector3 c0 = r.bounds.center;
                        Placed duck = null; Vector3 duckLocal = default;
                        if (part.insides.Count > 0)
                        {
                            var b = part.insides[0];
                            HouseLayout.Apply(new HouseLayout.State { key = "P:itemstestduck", id = "rubber_duck", present = true, pos = part.t.TransformPoint(new Vector3(b.center.x, b.min.y + 0.01f, b.center.z)), rot = Quaternion.identity }, false);
                            yield return null;
                            Placed.All.TryGetValue("P:itemstestduck", out duck);
                            if (duck != null) duckLocal = part.t.InverseTransformPoint(duck.transform.position);
                        }
                        o.Toggle(part);
                        yield return new WaitForSeconds(1.0f);
                        var moved = r.bounds.center - c0;
                        float out_ = Vector3.Dot(moved, t.forward), side = Vector3.Dot(moved, t.right);
                        bool rode = duck == null || (part.t.InverseTransformPoint(duck.transform.position) - duckLocal).magnitude < 0.02f;
                        Say(out_ > 0.03f && rode, $"{f}: the {part.name} ({part.kind}) opens: its middle went {out_ * 100:0} cm to the front, {side * 100:0} cm to the side{(duck != null ? ", a duck put in it " + (rode ? "rode with it" : "was LEFT BEHIND") : "")}");
                        o.Toggle(part);
                        yield return new WaitForSeconds(1.0f);
                        Say((r.bounds.center - c0).magnitude < 0.005f, $"{f}: the {part.name} shuts again ({(r.bounds.center - c0).magnitude * 1000:0.0} mm from where it started)");
                        if (duck != null) { HouseLayout.Apply(new HouseLayout.State { key = "P:itemstestduck", present = false }, false); yield return null; }
                    }
                // the space behind the door holds things
                var behind = o?.Spaces.FirstOrDefault(s => s.part == null);
                if (behind != null)
                {
                    bool holds = o.Holds(t.TransformPoint(behind.box.center));
                    Say(holds, $"{f}: the space behind the door ({behind.box.size.x * 100:0} x {behind.box.size.y * 100:0} x {behind.box.size.z * 100:0} cm) holds things: {holds}");
                }
            }
            else if (f == "my_photo_frame.glb")
            {
                bool faces = Faces(p.gameObject, n => n.StartsWith("photo_slot"), out var nrm, out var c, out var r, out int sub);
                var m = r != null ? r.sharedMaterials[sub] : null;
                var tex = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m?.mainTexture;
                // (without graphics a shader has no properties, so no picture can be set or read: then what can be seen is
                // that the photo code took the picture slot for its own copy, which it does only to put a photo on it)
                bool noGraphics = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
                bool shown = tex != null && tex.name == "itemstest_photo";
                bool taken = m != null && m.name.StartsWith("photo_slot") && m.name.EndsWith("(Instance)");
                Say(faces && (shown || (noGraphics && taken)) && Vector3.Dot(nrm, t.forward) > 0.9f, $"{f}: the photo ({photo}) {(shown ? "is on its picture" : noGraphics && taken ? "went to its picture slot (the picture itself can't be seen without graphics)" : "is NOT on its picture")} (shows {(tex != null ? tex.name : "nothing")}; material {m?.name}, shader {m?.shader?.name}, has _BaseMap {m != null && m.HasProperty("_BaseMap")}, textures [{(m != null ? string.Join(",", m.GetTexturePropertyNames()) : "")}]), facing the front (dot {Vector3.Dot(nrm, t.forward):0.000})");
            }
        }

        // ------------------------------------------------------------------ bad files

        static byte[] Glb(JObject json, byte[] bin)
        {
            var js = Encoding.UTF8.GetBytes(json.ToString(Newtonsoft.Json.Formatting.None));
            int jl = (js.Length + 3) & ~3, bl = bin == null ? 0 : (bin.Length + 3) & ~3;
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + jl + (bin == null ? 0 : 8 + bl)));
            w.Write((uint)jl); w.Write(0x4E4F534Au); w.Write(js); for (int i = js.Length; i < jl; i++) w.Write((byte)' ');
            if (bin != null) { w.Write((uint)bl); w.Write(0x004E4942u); w.Write(bin); for (int i = bin.Length; i < bl; i++) w.Write((byte)0); }
            w.Flush();
            return ms.ToArray();
        }

        /// <summary>A small triangle, made by hand (a good file the bad ones are made from).</summary>
        static JObject Triangle(out byte[] bin, int indexCount = 3)
        {
            int ib = indexCount * 2, pad = (ib + 3) & ~3;
            bin = new byte[36 + pad];
            Buffer.BlockCopy(new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0 }, 0, bin, 0, 36);
            for (int i = 0; i < indexCount; i++) { ushort k = (ushort)(i % 3); bin[36 + i * 2] = (byte)k; bin[37 + i * 2] = (byte)(k >> 8); }
            return JObject.Parse(@"{""asset"":{""version"":""2.0""},""scenes"":[{""nodes"":[0],""extras"":{""together_item"":""{\""name\"":\""Test triangle\"",\""category\"":\""decor\""}""}}],""nodes"":[{""mesh"":0}],
                ""meshes"":[{""primitives"":[{""attributes"":{""POSITION"":0},""indices"":1}]}],""buffers"":[{""byteLength"":" + bin.Length + @"}],
                ""bufferViews"":[{""buffer"":0,""byteOffset"":0,""byteLength"":36},{""buffer"":0,""byteOffset"":36,""byteLength"":" + ib + @"}],
                ""accessors"":[{""bufferView"":0,""componentType"":5126,""count"":3,""type"":""VEC3"",""min"":[0,0,0],""max"":[1,1,0]},{""bufferView"":1,""componentType"":5123,""count"":" + indexCount + @",""type"":""SCALAR""}]}");
        }

        void Refused(string what, byte[] bytes, string expect)
        {
            bool ok = GlbCheck.Check(bytes, out _, out string why);
            Say(!ok && why != null && why.Contains(expect), $"bad file refused: {what} ({bytes.Length} bytes): \"{why}\"");
        }

        /// <summary>"Add your own…" once a file is chosen: copied in, loaded, and handed over ready to place.</summary>
        IEnumerator AddChosen()
        {
            string from = Path.Combine(Path.GetDirectoryName(UserItems.Folder), "elsewhere");
            Directory.CreateDirectory(from);
            string file = Path.Combine(from, "chosen thing.glb");
            var j = Triangle(out var bin);
            File.WriteAllBytes(file, Glb(j, bin));
            UserItems.Entry got = null;
            yield return UserItems.Adding(file, e => got = e);
            Say(got != null && got.template != null && File.Exists(Path.Combine(UserItems.Folder, "chosen thing.glb")) && UserItems.Listed.Contains(got), $"a chosen file is copied into the Items folder, loaded and handed over ({got?.Id})");
            int n = Directory.GetFiles(UserItems.Folder).Length;
            UserItems.Entry again = null;
            yield return UserItems.Adding(file, e => again = e);
            Say(again != null && again == got && Directory.GetFiles(UserItems.Folder).Length == n, "choosing it again gives the same one, with no second copy");
            string first = UserItems.Hash(File.ReadAllBytes(Path.Combine(UserItems.Folder, "chosen thing.glb")));
            var j2 = Triangle(out var bin2); j2["asset"]["generator"] = "another";
            File.WriteAllBytes(file, Glb(j2, bin2));
            UserItems.Entry other = null;
            yield return UserItems.Adding(file, e => other = e);
            Say(other != null && other != got && File.Exists(Path.Combine(UserItems.Folder, "chosen thing 2.glb")) && UserItems.Hash(File.ReadAllBytes(Path.Combine(UserItems.Folder, "chosen thing.glb"))) == first, "a different one by the same name is kept beside the first, which is untouched");
            File.WriteAllBytes(Path.Combine(from, "not a model.glb"), new byte[200]);
            UserItems.Entry bad = null;
            yield return UserItems.Adding(Path.Combine(from, "not a model.glb"), e => bad = e);
            Say(bad == null && !File.Exists(Path.Combine(UserItems.Folder, "not a model.glb")), "a file that isn't a model is not copied in");
        }

        IEnumerator BadFiles()
        {
            yield return AddChosen();
            var j = Triangle(out var bin);
            var good = Glb(j, bin);
            Say(GlbCheck.Check(good, out var gf, out string gw), $"a small file made by hand is accepted (\"{gf?.name}\", {gf?.tris} triangle){(gw != null ? ": " + gw : "")}");

            var big = new byte[GlbCheck.MaxBytes + 1];
            Buffer.BlockCopy(good, 0, big, 0, 12);
            Refused("too big", big, "MB");

            var jt = Triangle(out var bt, 3 * (GlbCheck.MaxTris + 1));
            Refused("too many triangles", Glb(jt, bt), "triangles");

            var ju = Triangle(out var bu); ju["buffers"][0]["uri"] = "https://example.invalid/stolen.bin";
            Refused("its data linked from the internet", Glb(ju, bu), "outside");
            var ji = Triangle(out var bi); ji["images"] = JArray.Parse(@"[{""uri"":""file:///C:/Windows/win.ini""}]");
            Refused("a picture linked from the computer's own files", Glb(ji, bi), "outside");
            var jx = Triangle(out var bx); jx["extensionsRequired"] = new JArray("KHR_draco_mesh_compression");
            Refused("needing a decoder the game doesn't have", Glb(jx, bx), "extension");

            byte[] tvBytes = File.ReadAllBytes(ByFile("my_tv.glb")?.path ?? Path.Combine(UserItems.Folder, "my_tv.glb"));
            Refused("cut short (half of my_tv.glb)", tvBytes.Take(tvBytes.Length / 2).ToArray(), "cut short");
            var tail = tvBytes.Concat(new byte[64]).ToArray();
            Refused("with something stuck on the end", tail, "cut short");

            // deep nesting: of the description itself, and of its objects
            var deep = new StringBuilder(); for (int i = 0; i < 300; i++) deep.Append('['); for (int i = 0; i < 300; i++) deep.Append(']');
            var jd = Triangle(out var bd); jd["nodes"][0]["extras"] = JToken.Parse("0"); var text = jd.ToString(Newtonsoft.Json.Formatting.None).Replace("\"extras\":0", "\"extras\":" + deep);
            Refused("its description nested 300 deep", Glb2(text, bd), "can't be read");
            var jn = Triangle(out var bn); var nodes = new JArray();
            for (int i = 0; i < 100; i++) nodes.Add(i < 99 ? new JObject { ["children"] = new JArray(i + 1) } : new JObject { ["mesh"] = 0 });
            jn["nodes"] = nodes;
            Refused("its objects nested 100 deep", Glb(jn, bn), "nest too deep");
            var jl = Triangle(out var bl); jl["nodes"] = JArray.Parse(@"[{""children"":[1]},{""children"":[0],""mesh"":0}]");
            Refused("its objects in a loop", Glb(jl, bl), "loop");
            var jc = Triangle(out var bc); jc["nodes"] = JArray.Parse(@"[{""children"":[2]},{""children"":[2]},{""mesh"":0}]"); jc["scenes"][0]["nodes"] = new JArray(0, 1);
            Refused("an object in two places", Glb(jc, bc), "tangled");

            // huge counts in the accessors
            var jh = Triangle(out var bh); jh["accessors"][1]["count"] = 2147483647;
            Refused("an accessor claiming 2147483647 values", Glb(jh, bh), "huge count");
            var jo = Triangle(out var bo); jo["accessors"][0]["count"] = 1000;
            Refused("an accessor running past its data", Glb(jo, bo), "outside the file");
            var jv = Triangle(out var bv); jv["bufferViews"][1]["byteLength"] = 100000000;
            Refused("a buffer view longer than the file", Glb(jv, bv), "outside the file");
            var png = new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 1, 0, 0, 0, 1, 0, 8, 2, 0, 0, 0 };
            Refused("a picture renamed .glb", png.Concat(new byte[40]).ToArray(), "isn't a .glb");
            var jp = Triangle(out _); var huge = new byte[36 + 8 + 32];
            Buffer.BlockCopy(bin, 0, huge, 0, 44);
            Buffer.BlockCopy(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0x40, 0, 0, 0, 0x40, 0 }, 0, huge, 44, 24);
            jp["buffers"][0]["byteLength"] = huge.Length;
            ((JArray)jp["bufferViews"]).Add(new JObject { ["buffer"] = 0, ["byteOffset"] = 44, ["byteLength"] = 32 });
            jp["images"] = JArray.Parse(@"[{""bufferView"":2,""mimeType"":""image/png""}]");
            Refused("a picture 16384 x 16384", Glb(jp, huge), "at most 4096");

            // sent by someone: only what was asked for, from the right one, matching its hash
            string goodHash = UserItems.Hash(good);
            Say(!ItemShare.Take(0, goodHash, good) && ItemShare.LastRefusal.Contains("asked"), $"a file nobody asked for is refused: \"{ItemShare.LastRefusal}\"");
            string tvHash = UserItems.Hash(tvBytes);
            string other = "0123456789abcdef0123456789abcdef01234567";
            ItemShare.PretendAsked(other);
            Say(!ItemShare.Take(0, other, tvBytes) && ItemShare.LastRefusal.Contains("match"), $"a file whose contents don't match the hash it was sent as is refused: \"{ItemShare.LastRefusal}\"");
            string sly = "..\\..\\..\\Windows\\evil";
            ItemShare.PretendAsked(sly);
            Say(!ItemShare.Take(0, sly, good) && ItemShare.LastRefusal.Contains("name"), $"a file sent as \"{sly}\" is refused: \"{ItemShare.LastRefusal}\"");

            // a name full of path characters inside the file: only ever a label; the file is kept as <hash>.glb
            var jq = Triangle(out var bq);
            jq["scenes"][0]["extras"]["together_item"] = "{\"name\":\"..\\\\..\\\\Windows\\\\System32\\\\<b>evil</b>/../x\",\"category\":\"../../boot\",\"placement\":\"C:\\\\\"}";
            var sneaky = Glb(jq, bq);
            string sh = UserItems.Hash(sneaky);
            var before = Directory.Exists(UserItems.CacheFolder) ? Directory.GetFileSystemEntries(UserItems.CacheFolder, "*", SearchOption.AllDirectories).ToList() : new List<string>();
            ItemShare.PretendAsked(sh);
            bool took = ItemShare.Take(0, sh, sneaky);
            yield return new WaitForSeconds(1f);
            var after = Directory.GetFileSystemEntries(UserItems.CacheFolder, "*", SearchOption.AllDirectories).Except(before).ToList();
            var se = UserItems.ByHashOf(sh);
            Say(took && after.Count == 1 && Path.GetFileName(after[0]) == sh + ".glb" && se != null && !se.facts.name.Contains("<") && se.facts.category == "your own" && se.facts.placement == "floor",
                $"a file with path characters in its name is kept only as {string.Join(", ", after.Select(Path.GetFileName))}; its name is just a label: \"{se?.facts.name}\", category \"{se?.facts.category}\", placement \"{se?.facts.placement}\"");

            // dropped in the Items folder: refused there too, with the reason said
            var refused = new List<string>();
            Action<string, string> heard = (name, why) => refused.Add(name + ": " + why);
            UserItems.Refused += heard;
            File.WriteAllBytes(Path.Combine(UserItems.Folder, "too_many_triangles.glb"), Glb(jt, bt));
            File.WriteAllBytes(Path.Combine(UserItems.Folder, "half_a_tv.glb"), tvBytes.Take(tvBytes.Length / 2).ToArray());
            float until = Time.time + 8f;
            while (Time.time < until && refused.Count < 2) yield return new WaitForSeconds(0.5f);
            UserItems.Refused -= heard;
            Say(refused.Count == 2 && UserItems.Listed.All(e => e.fileName != "too_many_triangles.glb" && e.fileName != "half_a_tv.glb"), $"bad files dropped in the Items folder are refused and not listed: {string.Join("; ", refused)}");
            yield return null;
        }

        static byte[] Glb2(string json, byte[] bin)
        {
            // (the deep one can't be built as a JObject: the reader refuses it, which is the point)
            var js = Encoding.UTF8.GetBytes(json);
            int jl = (js.Length + 3) & ~3, bl = (bin.Length + 3) & ~3;
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + jl + 8 + bl));
            w.Write((uint)jl); w.Write(0x4E4F534Au); w.Write(js); for (int i = js.Length; i < jl; i++) w.Write((byte)' ');
            w.Write((uint)bl); w.Write(0x004E4942u); w.Write(bin); for (int i = bin.Length; i < bl; i++) w.Write((byte)0);
            w.Flush();
            return ms.ToArray();
        }

        // ------------------------------------------------------------------ in a room

        Vector3 NetSpot(float across)
        {
            var me = Together.Media.Radio.LocalPlayer();
            Vector3 fwd = me != null ? Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            var at = (me != null ? me.transform.position : Vector3.zero) + Vector3.down * 30f + Vector3.Cross(Vector3.up, fwd) * across;
            return at;
        }

        /// <summary>The host: puts the cabinet and the lamp in the house for everyone, and a thing only the guest has.</summary>
        IEnumerator HostShares()
        {
            var net = Together.Net.NetGame.Instance;
            if (Arg("-tg-host") == null && Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-host") < 0) yield break;
            float until = Time.time + 60f;
            while (Time.time < until && (net == null || !net.InRoom)) { yield return new WaitForSeconds(0.5f); net = Together.Net.NetGame.Instance; }
            while (Time.time < until && (ByFile("my_bedside_cabinet.glb")?.template == null || ByFile("my_table_lamp.glb")?.template == null)) yield return new WaitForSeconds(0.5f);
            if (net == null || !net.InRoom) { Say(false, "the host is in a room"); yield break; }
            HouseLayout.Apply(new HouseLayout.State { key = NetCab, id = ByFile("my_bedside_cabinet.glb").Id, present = true, pos = NetSpot(-1.5f), rot = Quaternion.identity }, true);
            HouseLayout.Apply(new HouseLayout.State { key = NetLamp, id = ByFile("my_table_lamp.glb").Id + "@mint", present = true, pos = NetSpot(0f), rot = Quaternion.identity }, true);
            string want = Arg("-tg-itemswant");
            if (want != null)
            {
                HouseLayout.Apply(new HouseLayout.State { key = NetBox, id = UserItems.Prefix + want, present = true, pos = NetSpot(1.5f), rot = Quaternion.identity }, true);
                yield return null;
                Placed.All.TryGetValue(NetBox, out var box);
                Say(box != null && UserItems.IsStandIn(box.gameObject), $"the host places a thing whose file only the guest has: a stand-in for now ({(box != null ? box.label : "nothing")})");
            }
            Debug.Log("[ItemsTest] host placed the cabinet and the lamp for the room");
        }

        IEnumerator HostWaits()
        {
            if (Arg("-tg-itemswant") == null) yield break;
            float until = Time.time + 120f;
            Placed box = null;
            while (Time.time < until && (box == null || UserItems.IsStandIn(box.gameObject))) { yield return new WaitForSeconds(0.5f); Placed.All.TryGetValue(NetBox, out box); }
            var e = box != null ? UserItems.Find(box.catalogueId) : null;
            Say(box != null && !UserItems.IsStandIn(box.gameObject) && e != null && !e.own, $"the host asked the room, the guest sent its file and the stand-in became \"{e?.facts.name}\" ({ItemShare.Taken} files taken, kept as {(e != null ? Path.GetFileName(e.path) : "nothing")})");
        }

        /// <summary>The guest: has neither file; the host's two things arrive as stand-ins, then the files in pieces.</summary>
        IEnumerator Guest()
        {
            float until = Time.time + 120f;
            Placed cab = null, lamp = null;
            bool cabWasStandIn = false, lampWasStandIn = false;
            while (Time.time < until && (cab == null || lamp == null))
            {
                yield return null;
                if (cab == null && Placed.All.TryGetValue(NetCab, out cab)) { cabWasStandIn = UserItems.IsStandIn(cab.gameObject); Debug.Log($"[ItemsTest] the cabinet arrived as {(cabWasStandIn ? "a stand-in" : "the real thing")}: {cab.Bounds.size.x * 100:0} x {cab.Bounds.size.y * 100:0} x {cab.Bounds.size.z * 100:0} cm"); }
                if (lamp == null && Placed.All.TryGetValue(NetLamp, out lamp)) lampWasStandIn = UserItems.IsStandIn(lamp.gameObject);
            }
            _firstStandIn.TryGetValue(NetCab, out bool cabFirst); _firstStandIn.TryGetValue(NetLamp, out bool lampFirst);
            Say(cab != null && lamp != null && cabFirst && lampFirst, $"the guest, without the files, is shown stand-ins where the host put the cabinet and the lamp (stand-ins when they arrived: {cabFirst}, {lampFirst}; still stand-ins when the test looked: {cabWasStandIn}, {lampWasStandIn})");
            Vector3 standSize = cab != null ? cab.Bounds.size : Vector3.zero;
            while (Time.time < until && (cab == null || lamp == null || UserItems.IsStandIn(cab.gameObject) || UserItems.IsStandIn(lamp.gameObject))) yield return new WaitForSeconds(0.5f);
            yield return null; yield return null;
            bool real = cab != null && lamp != null && !UserItems.IsStandIn(cab.gameObject) && !UserItems.IsStandIn(lamp.gameObject);
            var o = cab != null ? cab.GetComponent<Openable>() : null;
            var g = lamp != null ? lamp.GetComponent<Together.Games.Glow>() : null;
            Say(real && o != null && o.Parts.Count == 2 && g != null, $"the files arrived ({ItemShare.Taken} taken) and the stand-ins became \"{cab?.label}\" ({(o != null ? o.Parts.Count : 0)} moving parts, {(o != null ? o.Spaces.Count : 0)} spaces) and \"{lamp?.label}\" (light: {g != null})");
            Vector3 realSize = cab != null ? cab.Bounds.size : Vector3.zero;
            Say((realSize - standSize).magnitude < 0.03f, $"the stand-in was the size of the real cabinet ({standSize.x * 100:0} x {standSize.y * 100:0} x {standSize.z * 100:0} cm, now {realSize.x * 100:0} x {realSize.y * 100:0} x {realSize.z * 100:0})");
            var files = Directory.Exists(UserItems.CacheFolder) ? Directory.GetFiles(UserItems.CacheFolder).Select(Path.GetFileName).ToList() : new List<string>();
            Say(files.Count >= 2 && files.All(n => n.Length == 44 && UserItems.IsHash(n.Substring(0, 40)) && n.EndsWith(".glb")), "the guest keeps them in its cache by hash only: " + string.Join(", ", files));
            if (o != null && o.Parts.Count > 0)
            {
                var part = o.Parts[0];
                var r = part.t.GetComponent<Renderer>(); var c0 = r.bounds.center;
                o.Toggle(part);
                yield return new WaitForSeconds(1.5f);
                Say((r.bounds.center - c0).magnitude > 0.03f, $"the guest opens the {part.name} of the received cabinet: it moved {(r.bounds.center - c0).magnitude * 100:0} cm");
            }
            // a guest takes files only from the host
            var anyFile = files.Count > 0 ? File.ReadAllBytes(Path.Combine(UserItems.CacheFolder, files[0])) : new byte[0];
            string h = "fedcba9876543210fedcba9876543210fedcba98";
            ItemShare.PretendAsked(h);
            Say(!ItemShare.Take(7, h, anyFile) && ItemShare.LastRefusal.Contains("only the host"), $"a file sent to the guest by another guest is refused: \"{ItemShare.LastRefusal}\"");
            Debug.Log($"[ItemsTest] guest done: {_wrong} wrong, {_ok} ok");
        }
    }
}
