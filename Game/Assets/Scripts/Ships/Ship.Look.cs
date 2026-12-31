using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Together.Build;
using Together.Net;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Ships
{
    /// <summary>What a ship wears: woods, paints, trims, cloth, and the parts that can be changed; and how they are put on a model (the ship herself, the one in the shipyard, the one the builder works in).</summary>
    public static class ShipDress
    {
        /// <summary>One thing to choose: its price is for the whole ship (a galleon: twice as much).</summary>
        public class Pick { public string id, name; public Color c = Color.white; public float price; public Pick(string id, string name, string hex, float price) { this.id = id; this.name = name; this.price = price; if (hex != null) ColorUtility.TryParseHtmlString("#" + hex, out c); } }
        public static readonly Dictionary<string, Pick[]> Picks = new Dictionary<string, Pick[]>
        {
            ["wood"] = new[] { new Pick("oak", "Oak", "8a5a34", 0), new Pick("walnut", "Walnut", "5a3a26", 24), new Pick("pine", "Pine", "b98a55", 12), new Pick("mahogany", "Mahogany", "6e2f22", 36), new Pick("teak", "Teak", "9a6a3c", 24), new Pick("driftwood", "Driftwood", "8d8577", 16), new Pick("ebony", "Ebony", "2b2422", 48), new Pick("cherry", "Cherry", "8f4530", 28), new Pick("birch", "Birch", "cdb48e", 20) },
            ["paint"] = new[] { new Pick("black", "Black", "1f1c20", 0), new Pick("none", "Bare wood", null, 0), new Pick("white", "White", "e6dfd0", 14), new Pick("red", "Red", "8e2a26", 14), new Pick("navy", "Navy", "24365c", 14), new Pick("green", "Bottle green", "24493a", 14), new Pick("teal", "Teal", "2a7471", 14), new Pick("plum", "Plum", "5c2a56", 14), new Pick("pink", "Pink", "d98bad", 14), new Pick("sky", "Sky blue", "7fb0cc", 14), new Pick("mustard", "Mustard", "c1913a", 14), new Pick("coral", "Coral", "d1705a", 14), new Pick("slate", "Slate", "4d5663", 14), new Pick("cream", "Cream", "e3d0a6", 14) },
            ["trim"] = new[] { new Pick("gold", "Gold leaf", "d2a03f", 0), new Pick("white", "White", "efe7d6", 8), new Pick("red", "Red", "a4322c", 8), new Pick("silver", "Silver", "b9bec4", 20), new Pick("copper", "Copper", "b56a43", 16), new Pick("black", "Black", "242024", 8), new Pick("verdigris", "Verdigris", "6fa595", 16), new Pick("plum", "Plum", "7a3a70", 8), new Pick("wood", "Bare wood", null, 0) },
            ["deck"] = new[] { new Pick("teak", "Teak", "b08a5c", 0), new Pick("scrubbed", "Scrubbed pine", "cfb58a", 12), new Pick("oak", "Oak", "94683f", 12), new Pick("dark", "Dark and tarred", "4b382c", 12), new Pick("gray", "Sun-bleached", "a39a8a", 8) },
            ["sails"] = new[] { new Pick("cream", "Cream", "e9ddc0", 0), new Pick("white", "White", "f3efe6", 10), new Pick("black", "Black", "26232a", 18), new Pick("red", "Red", "9c2f2c", 18), new Pick("tan", "Tanbark", "a0603c", 14), new Pick("navy", "Navy", "2a3d66", 18), new Pick("plum", "Plum", "693262", 18), new Pick("pink", "Pink", "e2a3bd", 18), new Pick("teal", "Teal", "3b8582", 18), new Pick("mustard", "Mustard", "cc9c45", 18), new Pick("gray", "Storm gray", "7d8188", 14), new Pick("green", "Sea green", "5d8a6c", 18), new Pick("gold", "Golden cloth", "d9b25a", 0) },
            ["figurehead"] = new[] { new Pick("mermaid", "Mermaid", null, 0), new Pick("raven", "Raven", null, 60), new Pick("swan", "Swan", null, 40), new Pick("lion", "Lion", null, 60), new Pick("keeper", "Lamp keeper", null, 60), new Pick("kraken", "Kraken", null, 90), new Pick("dragon", "Dragon", null, 90), new Pick("skeleton", "Skeleton captain", null, 0), new Pick("none", "None", null, 0) },
            ["stern"] = new[] { new Pick("windows", "Scrollwork", null, 0), new Pick("sun", "Sun and waves", null, 60), new Pick("dolphins", "Dolphins and shell", null, 80), new Pick("skull", "Skull and swords", null, 80), new Pick("raven", "Raven wings and moon", null, 0) },
            ["lantern"] = new[] { new Pick("brass", "Brass", null, 0), new Pick("iron", "Black iron", null, 14), new Pick("shell", "Sea shell", null, 30), new Pick("moon", "Moon globe", null, 0) },
            ["wheel"] = new[] { new Pick("classic", "Classic", null, 0), new Pick("iron", "Iron and leather", null, 24), new Pick("driftwood", "Driftwood and rope", null, 18), new Pick("gilded", "Gilded", null, 48), new Pick("star", "Compass star", null, 0) },
            ["nest"] = new[] { new Pick("barrel", "Barrel", null, 0), new Pick("basket", "Rope basket", null, 14), new Pick("royal", "Gilded", null, 40) },
        };
        public static Pick Of(string what, string id) { var l = Picks[what]; return l.FirstOrDefault(p => p.id == id) ?? l[0]; }
        /// <summary>Is there a model for this part (the first of each kind is on the ship already)?</summary>
        public static bool Have(string kind, string id) => id == Picks[kind][0].id || id == "none" || Resources.Load<GameObject>($"Ships/parts/{kind}_{id}") != null;

        // ------------------------------------------------------------------ materials

        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>(); static Shader _shader, _glass;
        public static Shader ShipShader => _shader != null ? _shader : _shader = Resources.Load<Shader>("Shaders/Ship") ?? Shader.Find("Together/Painted");
        static readonly int Base = Shader.PropertyToID("_BaseColor"), Map = Shader.PropertyToID("_BaseMap"), Pat = Shader.PropertyToID("_Pattern"), PatS = Shader.PropertyToID("_PatternScale"), PatK = Shader.PropertyToID("_PatternStrength"), Grain = Shader.PropertyToID("_Grain"), Glow = Shader.PropertyToID("_EmissionColor"), Cull = Shader.PropertyToID("_Cull"), Tat = Shader.PropertyToID("_Tatter"), Paint = Shader.PropertyToID("_Paint");
        static Color Aged(Color c, float wear) { float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; return Color.Lerp(c, Color.Lerp(new Color(l, l, l), new Color(0.52f, 0.49f, 0.44f), 0.45f), wear * 0.55f); }
        /// <summary>The material of a role (marks.materials) in this look; shared by all that look alike.</summary>
        public static Material Mat(string role, ShipLook k)
        {
            role = (role ?? "").ToLowerInvariant(); if (!Stuffs.TryGetValue(role, out var f)) foreach (var q in Stuffs) if (q.Value.role == role) { f = q.Value; break; } string given = role; if (f != null) role = f.role ?? role; float w = Mathf.Round(Mathf.Clamp01(k.wear) * 10) / 10, tat = Mathf.Round(Mathf.Clamp01(k.tatters) * 10) / 10; string sig = given + "|" + w;
            switch (role)
            {
                case "hull_wood": case "wood": case "mast": case "mast_wood": case "beam_wood": case "inner_wood": case "hull_bottom": sig += k.wood; break; case "hull_paint": sig += k.paint + k.wood; break; case "hull_trim": case "trim": sig += k.trim + k.wood; break; case "deck": sig += k.deck; break;
                case "sail": case "sail_picture": sig += k.sails + k.pattern + k.more.GetValueOrDefault("sails2") + tat + (k.pattern == "own" ? k.sailPicture + (ShipPictures.Of(k.sailPicture) != null) : ""); break; case "flag_picture": case "flag": sig += k.flag + tat + (k.flag == "own" ? k.flagPicture + (ShipPictures.Of(k.flagPicture) != null) : ""); break;
            }
            if (_mats.TryGetValue(sig, out var m) && m != null) return m; if (role.StartsWith("p_")) return _mats[sig] = Plain(role);
            if (role == "glass" || role == "window") { if (_glass == null) _glass = Shader.Find("Together/Glass"); if (_glass != null) { m = new Material(_glass) { name = "ship " + role }; m.SetColor("_Tint", new Color(0.80f, 0.90f, 0.88f, 0.16f)); m.SetFloat("_Plain", 1); return _mats[sig] = m; } }
            m = new Material(ShipShader) { name = "ship " + given, enableInstancing = true }; m.SetFloat(Paint, 0.05f + 0.10f * w); Color wood = Aged(Of("wood", k.wood).c, w); if (f != null && f.twoSided) m.SetFloat(Cull, 0);
            void Woody(Color c, float s) { m.SetFloat(Pat, 5); m.SetFloat(PatK, s); Painted(m, c, f); } Color Toned(Color c) { var o = Of("wood", "oak").c; var n = Of("wood", k.wood).c; return Aged(new Color(c.r * Mathf.Lerp(1, n.r / o.r, 0.75f), c.g * Mathf.Lerp(1, n.g / o.g, 0.75f), c.b * Mathf.Lerp(1, n.b / o.b, 0.75f)), w * 0.7f); }
            switch (role)
            {
                case "hull_paint": Woody(k.paint == "none" ? wood : Aged(Of("paint", k.paint).c, w), k.paint == "none" ? 1 : 0.45f + w); break;
                case "hull_wood": case "wood": Woody(wood, 1); break;
                case "hull_trim": case "trim": if (k.trim == "wood") Woody(wood * 1.12f, 1); else { m.SetColor(Base, Aged(Of("trim", k.trim).c, w * 0.8f)); m.SetFloat(Paint, 0.04f + 0.08f * w); } break;
                case "deck": m.SetFloat(Pat, 1); m.SetFloat(PatS, 0.16f); m.SetFloat(Grain, 1); Painted(m, Aged(Of("deck", k.deck).c, w), f); break;
                case "sail": case "sail_picture":
                    { var a = Of("sails", k.sails).c; var b = Of("sails", k.more.GetValueOrDefault("sails2") ?? (k.sails == "black" ? "cream" : "red")).c; m.SetTexture(Map, ShipPictures.Sail(k.pattern ?? "plain", Aged(a, w), Aged(b, w), k.sailPicture, role == "sail_picture" || k.pattern != "own")); m.SetFloat(Cull, 0); m.SetFloat(Tat, tat); m.SetFloat("_Wrap", 0.7f); m.SetFloat(Paint, 0.03f); break; }
                case "flag_picture": case "flag": { var t = ShipPictures.Flag(k.flag, k.flagPicture); if (t != null) m.SetTexture(Map, t); m.SetFloat(Cull, 0); m.SetFloat(Tat, tat); m.SetFloat("_Wrap", 0.7f); m.SetFloat(Paint, 0.02f); break; }
                case "rope" when f == null: m.SetColor(Base, Aged(new Color(0.60f, 0.49f, 0.33f), w)); m.SetFloat(Pat, 3); m.SetFloat(PatS, 0.4f); break;
                case "iron" when f == null: case "metal" when f == null: m.SetColor(Base, new Color(0.17f, 0.17f, 0.19f)); m.SetFloat(Paint, 0.05f); break;
                case "brass" when f == null: case "gold" when f == null: m.SetColor(Base, new Color(0.78f, 0.58f, 0.25f)); break;
                case "tar" when f == null: m.SetColor(Base, new Color(0.10f, 0.09f, 0.09f)); break;
                case "glow" when f == null: case "lamp" when f == null: case "flame" when f == null: m.SetColor(Base, new Color(1f, 0.80f, 0.50f)); m.SetColor(Glow, new Color(1f, 0.62f, 0.28f) * 1.3f); break;      // (steady: nothing on it ever moves)
                case "cloth" when f == null: case "canvas" when f == null: case "hammock" when f == null: m.SetColor(Base, new Color(0.80f, 0.74f, 0.60f)); m.SetFloat(Pat, 3); m.SetFloat(Cull, 0); break;
                case "leather" when f == null: m.SetColor(Base, new Color(0.42f, 0.23f, 0.15f)); break; case "paper" when f == null: m.SetColor(Base, new Color(0.88f, 0.80f, 0.62f)); m.SetFloat(Cull, 0); break; case "stone" when f == null: case "brick" when f == null: m.SetColor(Base, new Color(0.52f, 0.40f, 0.35f)); break;
                default:
                    if (f == null) { Woody(role == "inner_wood" || role == "inside" ? wood * 1.28f : wood, 1); break; }
                    if (role.EndsWith("_wood") || role == "hull_bottom") Woody(role == "furniture_wood" ? f.C : Toned(f.C), 1); else Painted(m, f.C, f); if (f.glow > 0) m.SetColor(Glow, f.C * f.glow); break;
            }
            return _mats[sig] = m;
        }

        /// <summary>A small thing's material says itself what it is: p_{color}_{wood|cloth|metal|glow|glass|paper|plain}.</summary>
        static Material Plain(string role)
        {
            var q = role.Split('_', '.'); ColorUtility.TryParseHtmlString("#" + (q.Length > 1 ? q[1] : "888888"), out var c); string kind = q.Length > 2 ? q[2] : "plain"; Material m;
            if (kind == "glass") { if (_glass == null) _glass = Shader.Find("Together/Glass"); if (_glass != null) { m = new Material(_glass) { name = role }; m.SetColor("_Tint", new Color(c.r, c.g, c.b, 0.22f)); m.SetFloat("_Plain", 1); return m; } }
            m = new Material(ShipShader) { name = role, enableInstancing = true }; m.SetColor(Base, c); m.SetFloat(Paint, 0.05f); if (kind == "wood") { m.SetFloat(Pat, 5); m.SetFloat(PatK, 1); } else if (kind == "cloth") { m.SetFloat(Pat, 3); m.SetFloat(PatS, 0.6f); m.SetFloat(Cull, 0); } else if (kind == "paper") m.SetFloat(Cull, 0); else if (kind == "glow") m.SetColor(Glow, c * 0.9f); return m;
        }

        static readonly Dictionary<Material, Material> _own = new Dictionary<Material, Material>();
        /// <summary>Anything painted that comes aboard: its grain is measured in its own space from now on, so it doesn't crawl while she sails, and the builder can look into her past it.</summary>
        public static void Own(GameObject go)
        {
            if (Town.Town.Blind || NetGame.Headless || go == null || ShipShader == null || ShipShader.name != "Together/Ship") return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var l = r.sharedMaterials; bool any = false; for (int i = 0; i < l.Length; i++) { var m = l[i]; if (m == null || m.shader == null || m.shader.name != "Together/Painted") continue; if (!_own.TryGetValue(m, out var o) || o == null) { o = new Material(m) { shader = ShipShader, name = m.name }; _own[m] = o; } l[i] = o; any = true; } if (any) r.sharedMaterials = l;
            }
        }

        // ------------------------------------------------------------------ on a model

        static string Role(ShipPlan plan, Material m) { string n = m == null ? "" : m.name; int k = n.IndexOf(" (Inst", StringComparison.Ordinal); if (k > 0) n = n.Substring(0, k); int dot = n.IndexOf('.'); if (dot > 0) n = n.Substring(0, dot); return Stuffs.ContainsKey(n) || plan == null || !plan.materials.TryGetValue(n, out var role) ? n : role; }
        /// <summary>The shipwright's materials (Ships/ship_materials.json): what each is for, its color as built, its hand-painted picture and how bright that is on average.</summary>
        class Stuff_ { public string role, color, tex; public float glow; public float? texLum; public bool twoSided, clear; [JsonIgnore] public Color C => ColorUtility.TryParseHtmlString(color, out var c) ? c : Color.gray; }
        static Dictionary<string, Stuff_> _stuffs; static Dictionary<string, Stuff_> Stuffs { get { if (_stuffs != null) return _stuffs; try { var t = Resources.Load<TextAsset>("Ships/ship_materials"); _stuffs = t == null ? null : JsonConvert.DeserializeObject<Dictionary<string, Stuff_>>(t.text); } catch (Exception e) { Debug.LogWarning("[Harbor] ship_materials: " + e.Message); } return _stuffs = _stuffs ?? new Dictionary<string, Stuff_>(); } }
        static void Painted(Material m, Color c, Stuff_ f) { if (f?.tex != null) { var t = Resources.Load<Texture2D>(f.tex); if (t != null) { m.SetTexture(Map, t); var l = c.linear / Mathf.Max(0.05f, f.texLum ?? 0.5f); l.a = 1; m.SetColor(Base, l.gamma); m.SetFloat(Pat, 0); return; } } m.SetColor(Base, c); }
        /// <summary>Which slot of which renderer is made of what: read once, before anything is changed.</summary>
        public class Slots { public readonly List<(Renderer r, string[] roles)> all = new List<(Renderer, string[])>(); public readonly Dictionary<string, GameObject> parts = new Dictionary<string, GameObject>(); public GameObject name; public string named; }
        public static void Read(Slots s, Transform root, ShipPlan plan) { foreach (var r in root.GetComponentsInChildren<Renderer>(true)) s.all.Add((r, r.sharedMaterials.Select(m => Role(plan, m)).ToArray())); }
        public static Slots Dress(Transform root, ShipPlan plan, ShipState st, Slots s = null)
        {
            if (Town.Town.Blind || NetGame.Headless || root == null) return s; if (s == null) { s = new Slots(); Read(s, root, plan); } var k = st.look;
            foreach (var kind in new[] { "figurehead", "stern", "lantern", "wheel", "nest" }) Part(s, root, plan, kind, kind switch { "figurehead" => k.figurehead, "stern" => k.stern, "lantern" => k.lantern, "nest" => k.more.GetValueOrDefault("nest") ?? "barrel", _ => k.wheel });
            s.all.RemoveAll(q => q.r == null); foreach (var (r, roles) in s.all) { var l = new Material[roles.Length]; for (int i = 0; i < l.Length; i++) l[i] = Mat(roles[i], k); r.sharedMaterials = l; } Name(s, root, plan, st); return s;
        }
        static Transform Find(Transform root, string n) { if (string.IsNullOrEmpty(n)) return null; foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
        /// <summary>A part changed for another: it hangs on the node of the first one, which is no longer drawn (a wheel still turns, a lantern still sways).</summary>
        static void Part(Slots s, Transform root, ShipPlan plan, string kind, string id)
        {
            int i = 0; bool first = string.IsNullOrEmpty(id) || id == Picks[kind][0].id; foreach (var p in plan.places)
            {
                if (p.kind != kind || (kind == "lantern" && string.IsNullOrEmpty(p.node))) continue;      // (the lanterns inside are built into her)
                string key = kind + i++; bool has = s.parts.TryGetValue(key, out var was); if (has && was != null && was.name == key + id) continue; var node = Find(root, p.node);
                if (has && was != null) { was.SetActive(false); UnityEngine.Object.Destroy(was); } s.parts.Remove(key); var pre = id == "none" ? null : Resources.Load<GameObject>($"Ships/parts/{kind}_{(first ? Picks[kind][0].id : id)}"); bool hide = id == "none" || pre != null;
                if (node != null) foreach (var r in node.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(was != null ? was.transform : r.transform.root) || was == null) r.enabled = !hide;
                if (pre == null) continue; var go = UnityEngine.Object.Instantiate(pre); go.name = key + id; go.transform.SetParent(node != null ? node : root, false); if (node == null) { go.transform.localPosition = p.At; go.transform.localRotation = Quaternion.Euler(0, p.yaw, 0); } go.transform.localScale = go.transform.localScale * (p.size > 0.05f ? p.size : 1f); foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c); s.parts[key] = go; Read(s, go.transform, plan);
            }
        }
        /// <summary>Her name across the stern, in letters cut out of wood and gilded.</summary>
        static void Name(Slots s, Transform root, ShipPlan plan, ShipState st)
        {
            string name = (st.name ?? "").Trim(), sig = name + st.look.trim + st.look.wear; if (sig == s.named) return; s.named = sig; if (s.name != null) UnityEngine.Object.Destroy(s.name); s.name = null; if (name.Length == 0) return; var bar = plan.Of("namebar").FirstOrDefault(); if (bar == null) return;
            var mesh = Lettering(name, bar.size > 0.5f ? bar.size : plan.beam * 0.45f, 0.42f); if (mesh == null) return; var go = new GameObject("her name"); go.transform.SetParent(root, false); go.transform.localPosition = bar.At; go.transform.localRotation = Quaternion.Euler(0, bar.yaw, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat("hull_trim", st.look.trim == "wood" || st.look.trim == "black" ? new ShipLook { trim = "gold" } : st.look); s.name = go;
        }
        /// <summary>Letters with a thickness (Town/Letters.cs), facing +z, their middle at the origin.</summary>
        public static Mesh Lettering(string text, float wide, float high)
        {
            Letters.Ready(); var H = Letters.Of("abril"); if (H == null) return null; float h = H.Fit(text, high, wide, 0.05f); var m = new Mason(); m.Onto(Vector3.zero, Vector3.right, Vector3.up); var s = new Stuff(new Color32(255, 255, 255, 255), Stuff.Smooth); H.Set(m, text, 0, -h * 0.36f, h, 0, 0.035f, s, s, 0.05f); if (m.nv == 0) return null;
            var v = new Vector3[m.nv]; for (int i = 0; i < m.nv; i++) v[i] = m.v[i].p; var t = new int[m.nt]; Array.Copy(m.t, t, m.nt); var mesh = new Mesh { name = "name", indexFormat = m.nv > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.vertices = v; mesh.triangles = t; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
    }

    public partial class Ship
    {
        ShipDress.Slots _slots; string _dressed; float _lookNext; readonly List<GameObject> _insides = new List<GameObject>(); GameObject _far; bool _near = true, _in = true; readonly List<Renderer> _farHides = new List<Renderer>(); readonly List<Light> _lamps = new List<Light>();
        /// <summary>The book was told anew of her: what is seen of it is looked at again.</summary>
        internal void StateTold() { LookAgain(); RoomsTold(); CargoTold(); HarmTold(); }
        partial void HarmTold();
        internal void LookAgain() { _dressed = null; _lookNext = 0; }

        static string Sig(ShipState s) => Newtonsoft.Json.JsonConvert.SerializeObject(s.look) + s.name;
        partial void LookMade()
        {
            if (Town.Town.Blind || NetGame.Headless || model == null) return; foreach (var t in nodes.Values) if (t != null && t.name.StartsWith("inside_")) _insides.Add(t.gameObject); foreach (var t in nodes.Values) if (t != null && (t.name.StartsWith("hull_fine") || t.name.StartsWith("rig_fine"))) _fine.Add(t.gameObject);
            var far = Resources.Load<GameObject>("Ships/" + plan.id + "_far"); if (far != null) { _far = Instantiate(far, transform); _far.name = "far"; _far.transform.localPosition = Vector3.zero; _far.transform.localRotation = Quaternion.identity; foreach (var c in _far.GetComponentsInChildren<Collider>()) Destroy(c); _far.SetActive(false); }
            // the lamps' own light, only the few nearest and only near by: steady
            foreach (var p in plan.Of("lantern")) { var l = new GameObject("lamp light").AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.localPosition = p.At + Vector3.down * 0.15f; l.type = LightType.Point; l.color = new Color(1f, 0.74f, 0.42f); l.range = 7f; l.intensity = 0; l.shadows = LightShadows.None; l.enabled = false; _lamps.Add(l); }
            _fill = Node("outside_fill")?.gameObject; if (_fill != null) _fill.SetActive(false); _deckTop = plan.levels.Max0(); Put();
        }
        float _deckTop; GameObject _fill;      // (_fill: the dark behind her ports while nothing inside is drawn)
        partial void LookTick(float dt)
        {
            if (model == null || Town.Town.Blind || NetGame.Headless) return;
            // lamps come up and go down over a second or two as one comes near
            var eye = Fly.Drone.Eye; float d = Vector3.Distance(eye, transform.position); foreach (var l in _lamps) { bool inside = l.transform.localPosition.y < _deckTop; float want = d < 45f && (l.transform.position - eye).sqrMagnitude < 14f * 14f && Mathf.Abs(l.transform.position.y - eye.y) < 3f ? inside ? 1.5f : 1.1f : 0; if (l.intensity == want) continue; l.intensity = Mathf.MoveTowards(l.intensity, want, dt * 1.0f); bool on = l.intensity > 0.001f; if (l.enabled != on) l.enabled = on; }
            if (Time.unscaledTime < _lookNext) return; _lookNext = Time.unscaledTime + 0.4f; ShipPictures.Tick(); if (_dressed == null) Put(); else if ((state.look.pattern == "own" && ShipPictures.Of(state.look.sailPicture) != null) != _hadSail || (state.look.flag == "own" && ShipPictures.Of(state.look.flagPicture) != null) != _hadFlag) Put();
            // from outside, what is inside her is not drawn; from far off, the far model is
            bool near = _far == null || d < (_near ? 460f : 400f); if (near != _near) { _near = near; _far.SetActive(!near); if (!near) { _farHides.Clear(); HideNear(); } else { foreach (var r in _farHides) if (r != null) r.enabled = true; _farHides.Clear(); } }
            // thin lines (window bars, ratlines) would crawl from afar: gone beyond 100 m from the nearest of her, back within 84
            if (_fine.Count > 0) { var e = transform.InverseTransformPoint(eye); e.z -= Mathf.Clamp(e.z, -plan.length / 2, plan.length / 2); e.y -= Mathf.Clamp(e.y, 0, 25f); bool fine = e.magnitude < (_isFine ? 100f : 84f); if (fine != _isFine) { _isFine = fine; foreach (var o in _fine) if (o != null) o.SetActive(fine); } }
            bool inn = d < Mathf.Max(28f, plan.length * 0.75f) + (_in ? 12f : 0f) || Under == this; if (inn != _in) { _in = inn; if (_fill != null) _fill.SetActive(!inn); foreach (var o in _insides) if (o != null) o.SetActive(inn); RoomsSeen(inn); }
        }
        readonly List<GameObject> _fine = new List<GameObject>(); bool _isFine = true;
        void HideNear() { foreach (var r in model.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; _farHides.Add(r); } }
        bool _hadSail, _hadFlag;
        void Put()
        {
            _hadSail = state.look.pattern == "own" && ShipPictures.Of(state.look.sailPicture) != null; _hadFlag = state.look.flag == "own" && ShipPictures.Of(state.look.flagPicture) != null; string now = Sig(state) + _hadSail + _hadFlag; if (now == _dressed) return; _dressed = now;
            _slots = ShipDress.Dress(model, plan, state, _slots); if (!_near) HideNear(); if (_far != null) { var f = new ShipDress.Slots(); f.named = state.name + state.look.trim + state.look.wear; if (_farSlots == null) { _farSlots = f; ShipDress.Read(f, _far.transform, plan); } foreach (var (r, roles) in _farSlots.all) if (r != null) r.sharedMaterials = roles.Select(q => ShipDress.Mat(q, state.look)).ToArray(); }
        }
        ShipDress.Slots _farSlots;
        partial void LookGone() { }
    }
    static class PlanSaid { /// <summary>The height of her highest whole deck: below it one is inside.</summary>
        public static float Max0(this List<ShipPlan.Level> l) { float best = 3f; foreach (var q in l) if (q.roof > 0 && q.roof < 5f && q.h != null) { short m = short.MinValue; for (int i = 0; i < q.h.Length; i += 37) if (q.h[i] > m) m = q.h[i]; if (m > short.MinValue) best = Mathf.Max(best, m / 100f + q.roof); } return best; } }
}
