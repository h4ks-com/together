using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.Player;
using Together.Moving;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Furniture that really opens: a fridge's doors and crisper drawers, a cupboard's doors, a chest's lid, an oven's
    /// drop-down door. The model brings its moving parts as objects of their own ("&lt;id&gt;__door"), each with its
    /// origin on its hinge and an empty beside it ("&lt;id&gt;__door__open") that stands where the part is when open;
    /// the spaces things can be put in come as pairs of corner points ("&lt;id&gt;__in_shelf__lo" and "__hi", with
    /// "__of_door" in the name when the space belongs to a part, like a rack on a door).
    ///
    /// Use on a part opens or shuts it, for everyone. The body takes its real shape (so a hand, the pointer and a
    /// thrown thing reach what is inside), and what stands in a drawer or on a door's rack rides with it.
    /// </summary>
    public class Openable : MonoBehaviour
    {
        public class Part
        {
            public string name, kind;
            public Transform t;
            public Vector3 shutPos, openPos;
            public Quaternion shutRot, openRot;
            public bool open;
            public float at;                 // 0 shut .. 1 open
            public Spring seen;              // where it is drawn: carried after that, with some weight
            public List<Bounds> insides = new List<Bounds>();      // in the part's own space
            public List<Collider> colliders = new List<Collider>();
            public List<(Placed p, Transform parent)> riders = new List<(Placed, Transform)>();
            public bool moving, passable;
        }

        /// <summary>Somewhere in the piece things can be put: a shelf bay (part null), a drawer, a rack on a door.</summary>
        public class Space
        {
            public string name;
            public Bounds box;      // in the part's own space, or the piece's
            public Part part;
        }

        public readonly List<Part> Parts = new List<Part>();
        public readonly List<Space> Spaces = new List<Space>();
        /// <summary>Spaces in the body (shelf bays), in this piece's own space.</summary>
        public readonly List<Bounds> Insides = new List<Bounds>();
        public string Model { get; private set; }
        Placed _placed;
        Light _light;
        Part _lightPart;

        /// <summary>Which parts stand open, by the piece's key (bit n = part n): what a newcomer is told.</summary>
        public static readonly Dictionary<string, int> States = new Dictionary<string, int>();
        public static readonly List<Openable> All = new List<Openable>();

        /// <summary>Called for every catalogue thing as it is made: a model with moving parts comes to life.</summary>
        public static void Attach(GameObject go, string model)
        {
            if (go.GetComponent<Openable>() != null) return;
            var all = go.GetComponentsInChildren<Transform>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in all) byName[t.name] = t;
            var o = (Openable)null;
            foreach (var t in all)
            {
                int cut = t.name.IndexOf("__", System.StringComparison.Ordinal);
                if (cut < 0 || t.name.EndsWith("__open") || t.name.Contains("__in_") || t.GetComponent<MeshFilter>() == null) continue;
                if (!byName.TryGetValue(t.name + "__open", out var open)) continue;
                if (o == null) { o = go.AddComponent<Openable>(); o.Model = model; }
                string name = t.name.Substring(cut + 2);
                var part = new Part
                {
                    name = name, t = t,
                    kind = name.StartsWith("drawer") || name.StartsWith("crisper") || name.StartsWith("tray") ? "drawer" : name.StartsWith("lid") ? "lid" : name.StartsWith("flap") ? "flap" : "door",
                    shutPos = t.localPosition, shutRot = t.localRotation,
                    // (the empty is beside the part, under the same parent, so its place is the part's place when open)
                    openPos = t.parent.InverseTransformPoint(open.position), openRot = Quaternion.Inverse(t.parent.rotation) * open.rotation,
                };
                // a slid part keeps facing the way it faces; a swung one keeps its hinge where it is
                if ((part.openPos - part.shutPos).sqrMagnitude > 1e-6f && Quaternion.Angle(part.shutRot, part.openRot) < 1f) { part.kind = "drawer"; part.openRot = part.shutRot; }
                else part.openPos = part.shutPos;
                o.Parts.Add(part);
            }
            if (o == null) return;
            o.Parts.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            // the spaces
            foreach (var t in all)
            {
                if (!t.name.Contains("__in_") || !t.name.EndsWith("__lo")) continue;
                if (!byName.TryGetValue(t.name.Substring(0, t.name.Length - 4) + "__hi", out var hi)) continue;
                string rest = t.name.Substring(t.name.IndexOf("__in_", System.StringComparison.Ordinal) + 5);
                rest = rest.Substring(0, rest.Length - 4);
                int of = rest.IndexOf("__of_", System.StringComparison.Ordinal);
                Part owner = of >= 0 ? o.Parts.Find(p => p.name == rest.Substring(of + 5)) : null;
                Transform space = owner != null ? owner.t : go.transform;
                Vector3 a = space.InverseTransformPoint(t.position), b = space.InverseTransformPoint(hi.position);
                var box = new Bounds((a + b) / 2f, new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z)));
                if (owner != null) owner.insides.Add(box); else o.Insides.Add(box);
                o.Spaces.Add(new Space { name = of >= 0 ? rest.Substring(0, of) : rest, box = box, part = owner });
            }
            // its real shape in place of one solid box: the body, and each part
            var rootBox = go.GetComponent<BoxCollider>();
            if (rootBox != null) { rootBox.enabled = false; Destroy(rootBox); }
            var partOf = new Dictionary<Transform, Part>();
            foreach (var p in o.Parts) partOf[p.t] = p;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var mc = mf.gameObject.GetComponent<MeshCollider>() ?? mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                if (partOf.TryGetValue(mf.transform, out var p))
                {
                    p.colliders.Add(mc);
                    var use = mf.gameObject.GetComponent<OpenPart>() ?? mf.gameObject.AddComponent<OpenPart>();
                    use.owner = o; use.part = p;
                }
            }
            // a fridge lights up inside when its main door opens
            if (model.Contains("fridge"))
            {
                var door = o.Parts.Find(p => p.name == "door_fridge") ?? o.Parts.Find(p => p.kind == "door");
                if (door != null && o.Insides.Count > 0)
                {
                    Bounds top = o.Insides[0];
                    foreach (var b in o.Insides) if (b.max.y > top.max.y && b.center.y < door.t.localPosition.y + 1f) top = b;
                    var lg = new GameObject("Fridge light");
                    lg.transform.SetParent(go.transform, false);
                    lg.transform.localPosition = new Vector3(top.center.x, top.max.y - 0.04f, top.center.z);
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point; l.range = 1.6f; l.intensity = 0.9f; l.color = new Color(1f, 0.96f, 0.86f);
                    l.shadows = LightShadows.None; l.enabled = false;
                    o._light = l; o._lightPart = door;
                }
            }
            Debug.Log($"[Open] {model}: {o.Parts.Count} moving parts ({string.Join(", ", o.Parts.ConvertAll(p => p.name + " " + p.kind))}), {o.Insides.Count + o.Parts.Sum(p => p.insides.Count)} spaces");
        }

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        void Start()
        {
            _placed = GetComponent<Placed>();
            string key = Key;
            if (key != null && States.TryGetValue(key, out int mask)) SetMask(mask, true);
        }

        /// <summary>Set for the house's own fitted pieces, which are part of a furniture group and have no key of their own.</summary>
        [System.NonSerialized] public string houseName;

        /// <summary>What everyone calls this piece: its own key, or for a fitted piece its name and its group's key
        /// (worked out when asked: a copy of a group gets its key just after it is made).</summary>
        public string Key
        {
            get
            {
                if (_placed == null) _placed = GetComponent<Placed>();
                if (_placed != null) return _placed.key;
                if (houseName == null) return null;
                var group = GetComponentInParent<Placed>();
                return "H:" + houseName + "@" + (group != null ? group.key : "");
            }
        }

        int Mask()
        {
            int m = 0;
            for (int i = 0; i < Parts.Count; i++) if (Parts[i].open) m |= 1 << i;
            return m;
        }

        /// <summary>Makes the parts stand as the mask says (at once, for a house that is just arriving, or moving).</summary>
        public void SetMask(int mask, bool atOnce)
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                bool open = (mask & (1 << i)) != 0;
                var p = Parts[i];
                if (p.open == open) continue;
                p.open = open;
                if (atOnce) { p.at = open ? 1f : 0f; p.seen.Set(p.at); Pose(p); }
            }
            enabled = true;
        }

        /// <summary>Someone here used a part: it opens or shuts, and everyone is told.</summary>
        public void Toggle(Part p)
        {
            Set(p, !p.open);
            var net = NetGame.Instance;
            if (net != null && net.InRoom && Key != null)
                net.SendEnvelope(NetGame.Everyone, "open", new JObject { ["k"] = Key, ["p"] = p.name, ["o"] = p.open }.ToString(Newtonsoft.Json.Formatting.None));
        }

        public void Set(Part p, bool open)
        {
            if (p.open == open) return;
            p.open = open;
            if (Key != null) { int m = Mask(); if (m != 0) States[Key] = m; else States.Remove(Key); }
            enabled = true;
        }

        /// <summary>From another player: a part of the piece with this key was opened or shut.</summary>
        public static void Heard(JObject h)
        {
            string key = (string)h["k"], name = (string)h["p"];
            bool open = (bool?)h["o"] ?? false;
            if (key == null || name == null) return;
            var o = All.Find(x => x != null && x.Key == key);
            if (o == null) return;
            var p = o.Parts.Find(x => x.name == name);
            if (p != null) o.Set(p, open);
        }

        /// <summary>What stands open, for someone arriving; and reading it when arriving.</summary>
        public static JObject AllStates()
        {
            var j = new JObject();
            foreach (var kv in States) j[kv.Key] = kv.Value;
            return j;
        }

        public static void ReadAll(JObject j)
        {
            States.Clear();
            if (j != null) foreach (var p in j.Properties()) States[p.Name] = (int)p.Value;
            foreach (var o in All)
            {
                if (o == null || o.Key == null) continue;
                States.TryGetValue(o.Key, out int mask);
                o.SetMask(mask, true);
            }
        }

        void Pose(Part p)
        {
            p.t.localPosition = Vector3.Lerp(p.shutPos, p.openPos, p.seen.x);
            p.t.localRotation = Quaternion.SlerpUnclamped(p.shutRot, p.openRot, p.seen.x);
        }

        void Update()
        {
            using var tookHere = Hitches.Took("things that open");
            bool busy = false;
            var me = Together.Media.Radio.LocalPlayer();
            var mine = me != null ? me.GetComponent<CharacterController>() : null;
            foreach (var p in Parts)
            {
                float want = p.open ? 1f : 0f;
                if (!Mathf.Approximately(p.at, want) || Mathf.Abs(p.seen.x - p.at) > 0.0006f || Mathf.Abs(p.seen.v) > 0.01f)
                {
                    if (!p.moving) { p.moving = true; TakeRiders(p); if (p.open) Sound(p, true); }
                    float time = p.kind == "drawer" ? 0.45f : 0.6f;
                    p.at = Mathf.MoveTowards(p.at, want, Time.deltaTime / time);
                    // (a door or a lid goes a little past as it comes open and back once; a drawer just runs out softly; shut is shut)
                    bool slides = p.kind == "drawer"; p.seen.To(Mathf.SmoothStep(0f, 1f, p.at), slides ? 3.6f : 2.9f, slides ? 0.95f : 0.6f, Mathf.Min(Time.deltaTime, 0.1f));
                    if (p.seen.x < 0f) p.seen.Set(0f); else if (p.seen.x > 1.02f) p.seen.Set(1.02f);
                    Pose(p);
                    busy = true;
                }
                else if (p.moving)
                {
                    p.moving = false; p.seen.Set(p.at);
                    Pose(p);
                    DropRiders(p);
                    if (!p.open) Sound(p, false);
                }
                // a part that stands open doesn't stand in this player's way (an open fridge door can't pen anyone in)
                bool pass = p.at > 0.01f;
                if (pass != p.passable && mine != null)
                {
                    p.passable = pass;
                    foreach (var c in p.colliders) if (c != null) Physics.IgnoreCollision(c, mine, pass);
                }
            }
            if (_light != null) _light.enabled = _lightPart.at > 0.04f;
            if (!busy) enabled = false;
        }

        void Sound(Part p, bool opening)
        {
            bool fridge = Model != null && Model.Contains("fridge");
            // a fridge's seal lets go or takes hold softly; a wooden door or drawer knocks shut and ticks open
            if (fridge) Together.Games.Sounds.Play("soft", p.t.position, opening ? 0.3f : 0.5f, 1.1f);
            else Together.Games.Sounds.Play(opening ? "tock" : "knock", p.t.position, opening ? 0.2f : 0.35f, p.kind == "drawer" ? 0.8f : 1.15f);
        }

        // ------------------------------------------------------------------ what is in a drawer or on a door's rack goes with it

        void TakeRiders(Part p)
        {
            p.riders.Clear();
            if (p.insides.Count == 0) return;
            foreach (var other in Placed.All.Values)
            {
                if (other == null || other == _placed || !other.gameObject.activeInHierarchy || other.transform.IsChildOf(transform) || transform.IsChildOf(other.transform)) continue;
                Vector3 c = p.t.InverseTransformPoint(other.Bounds.center);
                bool inside = false;
                foreach (var b in p.insides) { var grown = b; grown.Expand(0.03f); if (grown.Contains(c)) { inside = true; break; } }
                if (!inside) continue;
                p.riders.Add((other, other.transform.parent));
                other.transform.SetParent(p.t, true);
            }
        }

        void DropRiders(Part p)
        {
            var net = NetGame.Instance;
            bool decides = net == null || !net.InRoom || net.IsHost;
            foreach (var (r, parent) in p.riders)
            {
                if (r == null) continue;
                r.transform.SetParent(parent, true);
                // the game that decides for the room writes down where each thing now is (everyone's own copy moved the same way)
                if (decides) HouseLayout.Apply(new HouseLayout.State { key = r.key, id = r.catalogueId, present = true, pos = r.transform.position, rot = r.transform.rotation }, true);
            }
            p.riders.Clear();
        }

        /// <summary>Is this point in one of the piece's spaces (a shelf bay, a drawer, a rack)? For the cooking and the
        /// AI: "it is in the fridge".</summary>
        /// <summary>Is this point in one of the spaces called so ("oven": not the warming closet over it)?</summary>
        public bool HoldsIn(string what, Vector3 world)
        {
            foreach (var s in Spaces) { if (!s.name.Contains(what)) continue; var b = s.box; b.Expand(0.04f); if (b.Contains((s.part != null ? s.part.t : transform).InverseTransformPoint(world))) return true; } return false;
        }
        public bool Holds(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            foreach (var b in Insides) { var g = b; g.Expand(0.04f); if (g.Contains(local)) return true; }
            foreach (var p in Parts)
            {
                Vector3 lp = p.t.InverseTransformPoint(world);
                foreach (var b in p.insides) { var g = b; g.Expand(0.04f); if (g.Contains(lp)) return true; }
            }
            return false;
        }

        /// <summary>The piece (if any) that this point is inside of.</summary>
        public static Openable Holding(Vector3 world)
        {
            foreach (var o in All) if (o != null && o.gameObject.activeInHierarchy && o.Holds(world)) return o;
            return null;
        }

        /// <summary>The middle of every space, in the world (where a thing could be put), nearest the given point first.</summary>
        public List<Vector3> Spots(Vector3 near)
        {
            var list = new List<Vector3>();
            foreach (var b in Insides) list.Add(transform.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)));
            foreach (var p in Parts) foreach (var b in p.insides) list.Add(p.t.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)));
            list.Sort((a, b) => (a - near).sqrMagnitude.CompareTo((b - near).sqrMagnitude));
            return list;
        }
    }

    /// <summary>On each of the house's own fitted pieces (the kitchen's cupboards, the wardrobe...): brings its doors and
    /// drawers to life when the house loads, as a placed thing's are when it is placed.</summary>
    public class HouseOpenable : MonoBehaviour
    {
        public string model, key;

        void Awake()
        {
            Openable.Attach(gameObject, model);
            Together.Cooking.Kitchen.Attach(gameObject, model);      // the cooker cooks
            var o = GetComponent<Openable>();
            if (o != null) o.houseName = key != null && key.StartsWith("H:") ? key.Substring(2) : name;
        }
    }

    /// <summary>On each moving part: Use opens or shuts it.</summary>
    public class OpenPart : MonoBehaviour, IUsable
    {
        public Openable owner;
        public Openable.Part part;

        public void Use(FirstPersonController by)
        {
            if (owner != null && part != null) owner.Toggle(part);
        }

        /// <summary>What Use will do, in words, for the centre pointer.</summary>
        public string Word
        {
            get
            {
                if (part == null) return "use";
                bool fridge = owner != null && owner.Model != null && owner.Model.Contains("fridge");
                switch (part.kind)
                {
                    default: return part.open ? "shut" : "open";
                }
            }
        }
    }
}
