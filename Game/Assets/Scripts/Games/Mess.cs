using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// The mess: paint splashes and confetti on the house (walls, floors, furniture: on furniture it moves with it),
    /// which stay until the host wipes the house from the phone's Home app; and paint on people, which stays until they
    /// have a bath or a shower. Splashes are flat blobs with a few drops round them, drawn a hair off the surface.
    /// The host's game keeps the house's mess with the house, and hands it to anyone who comes in.
    /// </summary>
    public static class Mess
    {
        public struct Mark
        {
            public string parent;          // a placed thing's key, "" for the house itself, or "bone:N" on a person
            public Vector3 pos, normal;    // in the parent's space
            public float size;
            public int colour;             // paint colour 0-11; confetti 100 + colour
            public int seed;
            public bool IsFlake => colour >= 100;
        }

        class Group
        {
            public string parent;
            public readonly List<Mark> marks = new List<Mark>();
            public GameObject root;
            public bool dirty = true;
        }

        static readonly Dictionary<string, Group> _house = new Dictionary<string, Group>();
        static readonly Dictionary<byte, List<Mark>> _people = new Dictionary<byte, List<Mark>>();
        static readonly Dictionary<byte, List<GameObject>> _peopleViews = new Dictionary<byte, List<GameObject>>();
        const int MaxPaint = 6000, MaxFlakes = 30000, MaxOnPerson = 80;
        static int _paintCount, _flakeCount;
        static float _rebuildAt;

        public static int PaintMarks => _paintCount;
        public static int Flakes => _flakeCount;
        public static int OnPerson(byte id) => _people.TryGetValue(id, out var l) ? l.Count : 0;

        // ------------------------------------------------------------------ materials

        static readonly Dictionary<int, Material> _mats = new Dictionary<int, Material>();

        public static Material PaintMaterial(int colour) => Mat(colour);

        static Material Mat(int colour)
        {
            if (_mats.TryGetValue(colour, out var m)) return m;
            m = new Material(Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "mess " + colour };      // (the game's own shader: stock Lit isn't in the built game)
            if (m.HasProperty("_Paint")) m.SetFloat("_Paint", 0f);
            var c = colour >= 100 ? PaintGuns.ConfettiColours[(colour - 100) % PaintGuns.ConfettiColours.Length]
                  : PaintGuns.Colours[Mathf.Clamp(colour, 0, PaintGuns.Colours.Length - 1)];
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", colour >= 100 ? 0.35f : 0.7f);      // wet, glossy paint; papery confetti
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            _mats[colour] = m;
            return m;
        }

        // ------------------------------------------------------------------ adding

        /// <summary>A paintball hit something in the house.</summary>
        /// (In a room only the shooter's game decides where the paint lands, and tells everyone: each game flies its
        /// own copy of a paintball, frame by frame, and two copies don't always end in the same place.)
        public static void SplatWorld(RaycastHit hit, int colour, float size, int seed, bool mine = true)
        {
            if (colour < 0) return;
            var net = NetGame.Instance;
            bool shared = net != null && net.InRoom;
            if (shared && !mine) return;
            if (hit.collider.GetComponentInParent<CharacterController>() != null) return;
            var placed = hit.collider.GetComponentInParent<Placed>();
            var tool = hit.collider.GetComponentInParent<Tool>();
            if (tool != null && tool == Holder.Current) return;
            var m = Add(placed, hit.point, hit.normal, size, colour, seed);
            if (shared) _outbox.Add(m);
        }

        static readonly List<Mark> _outbox = new List<Mark>();

        /// <summary>Each frame: the splashes my own paintballs made go to everyone, together.</summary>
        public static void SendSplats()
        {
            if (_outbox.Count == 0) return;
            var net = NetGame.Instance;
            if (net != null && net.InRoom)
            {
                using var ms = new MemoryStream();
                using var w = new BinaryWriter(ms);
                w.Write(_outbox.Count);
                foreach (var m in _outbox) WriteMark(w, m);
                net.SendEnvelope(NetGame.Everyone, "splats", "{}", ms.ToArray());
            }
            _outbox.Clear();
        }

        /// <summary>Someone else's paintballs landed: here is where.</summary>
        public static void OnSplats(byte[] data)
        {
            if (data == null || data.Length < 4) return;
            try
            {
                using var ms = new MemoryStream(data);
                using var r = new BinaryReader(ms);
                int n = r.ReadInt32();
                for (int i = 0; i < n && i < 400; i++)
                {
                    var m = ReadMark(r);
                    if (m.colour < 0 || m.colour >= PaintGuns.Colours.Length) continue;      // (paint only)
                    m.size = Mathf.Clamp(m.size, 0.02f, 0.4f);
                    AddMark(m);
                }
                GamesHub.SaveSoon();
            }
            catch (System.Exception e) { Debug.LogWarning("[Games] couldn't read the splashes: " + e.Message); }
        }

        /// <summary>A piece of confetti came to rest here.</summary>
        public static void Flake(RaycastHit hit, int confettiColour, int seed)
        {
            if (hit.collider.GetComponentInParent<CharacterController>() != null) return;
            Add(hit.collider.GetComponentInParent<Placed>(), hit.point, hit.normal, 0.013f, 100 + confettiColour, seed);
        }

        static Mark Add(Placed placed, Vector3 point, Vector3 normal, float size, int colour, int seed)
        {
            string key = placed != null && placed.key != null ? placed.key : "";
            var m = new Mark { parent = key, size = size, colour = colour, seed = seed };
            if (placed != null) { m.pos = placed.transform.InverseTransformPoint(point); m.normal = placed.transform.InverseTransformDirection(normal); }
            else { m.pos = point; m.normal = normal; }
            AddMark(m);
            GamesHub.SaveSoon();
            return m;
        }

        static void AddMark(Mark m)
        {
            if (!_house.TryGetValue(m.parent, out var g)) _house[m.parent] = g = new Group { parent = m.parent };
            g.marks.Add(m);
            g.dirty = true;
            if (m.IsFlake) _flakeCount++; else _paintCount++;
            // too much: the oldest of that kind goes (from the biggest pile)
            if (_paintCount > MaxPaint || _flakeCount > MaxFlakes)
            {
                bool flakes = _flakeCount > MaxFlakes;
                Group biggest = null;
                foreach (var x in _house.Values) if (biggest == null || x.marks.Count > biggest.marks.Count) biggest = x;
                int i = biggest.marks.FindIndex(k => k.IsFlake == flakes);
                if (i >= 0) { biggest.marks.RemoveAt(i); biggest.dirty = true; if (flakes) _flakeCount--; else _paintCount--; }
            }
        }

        /// <summary>The host wipes the whole house clean (people stay painted until they wash).</summary>
        public static void WipeHouse()
        {
            foreach (var g in _house.Values) if (g.root != null) Object.Destroy(g.root);
            _house.Clear();
            _paintCount = _flakeCount = 0;
            Confetti.Clear();
            GamesHub.SaveSoon();
            Debug.Log("[Games] the house was wiped clean");
        }

        // ------------------------------------------------------------------ people

        static readonly HumanBodyBones[] Bones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };

        /// <summary>The shooter's game: paint hit this person here. Sticks it to the nearest part of their body, and tells everyone.</summary>
        public static void PaintPlayer(byte who, Vector3 at, Vector3 normal, float size, int colour, int seed, byte by, bool share)
        {
            if (colour < 0) return;
            var net = NetGame.Instance;
            if (net == null) return;
            var (bone, t) = NearestBone(who, at);
            if (t == null) return;
            var m = new Mark { parent = "bone:" + bone, pos = t.InverseTransformPoint(at), normal = t.InverseTransformDirection(normal), size = size, colour = colour, seed = seed };
            AddToPerson(who, m);
            if (share && net.InRoom)
            {
                var h = new JObject { ["p"] = who, ["b"] = bone, ["x"] = m.pos.x, ["y"] = m.pos.y, ["z"] = m.pos.z, ["nx"] = m.normal.x, ["ny"] = m.normal.y, ["nz"] = m.normal.z, ["s"] = size, ["c"] = colour, ["r"] = seed, ["by"] = by, ["g"] = PaintGuns.LastHit.gun != null ? PaintGuns.LastHit.gun.id : "", ["m"] = PaintGuns.LastHit.metres };
                net.SendEnvelope(NetGame.Everyone, "painted", h.ToString(Newtonsoft.Json.Formatting.None));
            }
            Painted(who, by, colour, PaintGuns.LastHit.gun != null ? PaintGuns.LastHit.gun.id : "", PaintGuns.LastHit.metres);
        }

        public static void OnPainted(JObject h)
        {
            byte who = (byte)(int)h["p"];
            int bone = (int?)h["b"] ?? -1;
            var m = new Mark { parent = "bone:" + bone, pos = new Vector3((float)h["x"], (float)h["y"], (float)h["z"]), normal = new Vector3((float)h["nx"], (float)h["ny"], (float)h["nz"]),
                               size = Mathf.Clamp((float)h["s"], 0.02f, 0.3f), colour = Mathf.Clamp((int)h["c"], 0, PaintGuns.Colours.Length - 1), seed = (int?)h["r"] ?? 1 };
            if (m.pos.sqrMagnitude > 4f) return;
            AddToPerson(who, m);
            Painted(who, (byte)((int?)h["by"] ?? 0), m.colour, (string)h["g"] ?? "", Mathf.Clamp((float?)h["m"] ?? 0f, 0f, 5000f));
        }

        static void Painted(byte who, byte by, int colour, string gun, float metres)
        {
            var net = NetGame.Instance;
            if (net == null) return;
            if (Fight.Painted(who, by, gun, metres)) return;      // (in a paint fight together: the fight's business)
            Together.Build.Npc.ByNum(who)?.Painted(by, PaintGuns.ColourNames[colour]);
            if (who == net.MyId && !NetGame.Headless) GamesHub.Hint($"You've been splatted with {PaintGuns.ColourNames[colour]} paint! A bath or a shower washes it off.", 3f);
            // the AI notices when she's hit (and who did it)
            if (who == net.MyId && NetGame.Headless && Together.AI.AiAgent.Instance != null)
                Together.AI.AiAgent.Instance.Saw(GamesHub.NameOf(by), net.TransformOfPlayer(by), $"hit you with {PaintGuns.ColourNames[colour]} paint from a paintball gun (it's only paint: it washes off in a bath or shower)", 2);
        }

        static (int bone, Transform t) NearestBone(byte who, Vector3 at)
        {
            var net = NetGame.Instance;
            var body = net.BodyOfPlayer(who);
            var root = net.TransformOfPlayer(who);
            if (body == null || body.Animator == null) return (-1, root);
            int best = -1; float bd = float.MaxValue; Transform bt = root;
            for (int i = 0; i < Bones.Length; i++)
            {
                var b = body.Animator.GetBoneTransform(Bones[i]);
                if (b == null) continue;
                // a bone's middle: halfway to its first child (an arm's middle, not its shoulder end)
                var mid = b.childCount > 0 ? Vector3.Lerp(b.position, b.GetChild(0).position, 0.5f) : b.position;
                float d = (mid - at).sqrMagnitude;
                if (d < bd) { bd = d; best = i; bt = b; }
            }
            return (best, bt);
        }

        static Transform BoneOf(byte who, int bone)
        {
            var net = NetGame.Instance;
            if (net == null) return null;
            if (bone < 0) return net.TransformOfPlayer(who);
            var body = net.BodyOfPlayer(who);
            if (body == null || body.Animator == null) return net.TransformOfPlayer(who);
            return body.Animator.GetBoneTransform(Bones[Mathf.Clamp(bone, 0, Bones.Length - 1)]);
        }

        static void AddToPerson(byte who, Mark m)
        {
            if (!_people.TryGetValue(who, out var list)) _people[who] = list = new List<Mark>();
            list.Add(m);
            if (list.Count > MaxOnPerson) list.RemoveAt(0);
            ShowPerson(who);
        }

        /// <summary>Washed (a bath or a shower): every bit of paint on them goes.</summary>
        public static void Wash(byte who, bool share)
        {
            _people.Remove(who);
            ShowPerson(who);
            var net = NetGame.Instance;
            if (share && net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "washed", new JObject { ["p"] = who }.ToString(Newtonsoft.Json.Formatting.None));
            Debug.Log($"[Games] player {who} washed the paint off");
        }

        /// <summary>Someone left: their paint goes with them.</summary>
        public static void Forget(byte who) { _people.Remove(who); ShowPerson(who); }

        static void ShowPerson(byte who)
        {
            if (_peopleViews.TryGetValue(who, out var old)) foreach (var go in old) if (go != null) Object.Destroy(go);
            _peopleViews.Remove(who);
            if (NetGame.Headless || !_people.TryGetValue(who, out var list) || list.Count == 0) return;
            var views = new List<GameObject>();
            foreach (var m in list)
            {
                int bone = int.TryParse(m.parent.Substring(5), out var b) ? b : -1;
                var t = BoneOf(who, bone);
                if (t == null) continue;
                var go = new GameObject("Paint on player " + who);
                go.transform.SetParent(t, false);
                var mesh = new Mesh();
                var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
                // bones can be scaled (the head when hidden): the blob is drawn in the bone's space, sized in metres
                float scale = t.lossyScale.x < 0.05f && t.parent != null ? t.parent.lossyScale.x : t.lossyScale.x;      // (my own head is shrunk away in first person)
                float s = 1f / Mathf.Max(0.05f, scale);
                Blob(m.pos, m.normal.normalized, m.size * s, m.seed, 0.004f * s, verts, norms, tris);
                mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Mat(m.colour);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.layer = Together.Avatars.AvatarBody.LayerOn(t);      // (paint on my own head isn't drawn for my own eyes: I'm inside it)
                views.Add(go);
            }
            _peopleViews[who] = views;
        }

        /// <summary>A body was rebuilt (an avatar loaded late): put their paint back on it.</summary>
        public static void RefreshPeople()
        {
            foreach (var id in new List<byte>(_people.Keys)) ShowPerson(id);
        }

        // ------------------------------------------------------------------ drawing the house's mess

        public static void Tick()
        {
            if (NetGame.Headless || Time.unscaledTime < _rebuildAt) return;
            _rebuildAt = Time.unscaledTime + 0.1f;
            foreach (var g in _house.Values) if (g.dirty || (g.root == null && g.marks.Count > 0 && g.parent != "" && Placed.All.ContainsKey(g.parent))) Rebuild(g);
        }

        static void Rebuild(Group g)
        {
            g.dirty = false;
            if (g.root != null) Object.Destroy(g.root);
            g.root = null;
            if (g.marks.Count == 0) return;
            Transform parent = null;
            if (g.parent != "")
            {
                if (!Placed.All.TryGetValue(g.parent, out var p) || p == null) return;       // not here now (removed): kept, drawn if it comes back
                parent = p.transform;
            }
            g.root = new GameObject("Mess " + (g.parent == "" ? "house" : g.parent));
            if (parent != null) g.root.transform.SetParent(parent, false);
            var byColour = new Dictionary<int, (List<Vector3> v, List<Vector3> n, List<int> t)>();
            int k = 0;
            foreach (var m in g.marks)
            {
                if (!byColour.TryGetValue(m.colour, out var b)) byColour[m.colour] = b = (new List<Vector3>(), new List<Vector3>(), new List<int>());
                float lift = 0.0025f + (k++ % 9) * 0.00035f;       // overlapping splashes don't flicker through each other
                if (m.IsFlake) FlakeQuad(m.pos, m.normal.normalized, m.seed, lift, b.v, b.n, b.t);
                else Blob(m.pos, m.normal.normalized, m.size, m.seed, lift, b.v, b.n, b.t);
            }
            foreach (var kv in byColour)
            {
                var go = new GameObject("Colour " + kv.Key);
                go.transform.SetParent(g.root.transform, false);
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(kv.Value.v); mesh.SetNormals(kv.Value.n); mesh.SetTriangles(kv.Value.t, 0);
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Mat(kv.Key);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>A splash: a wobbly round blob and a few drops flung round it, lying on the surface.</summary>
        static void Blob(Vector3 c, Vector3 n, float size, int seed, float lift, List<Vector3> v, List<Vector3> nn, List<int> t)
        {
            var rng = new System.Random(seed);
            var u = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var w = Vector3.Cross(n, u);
            float spin = (float)rng.NextDouble() * Mathf.PI * 2;
            void Disc(Vector3 at, float r, int sides, float wobble)
            {
                int start = v.Count;
                v.Add(at + n * lift); nn.Add(n);
                for (int i = 0; i < sides; i++)
                {
                    float a = spin + i * Mathf.PI * 2 / sides;
                    float rr = r * (1f - wobble + (float)rng.NextDouble() * wobble * 2f);
                    v.Add(at + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * rr + n * lift); nn.Add(n);
                }
                for (int i = 0; i < sides; i++) { t.Add(start); t.Add(start + 1 + (i + 1) % sides); t.Add(start + 1 + i); }
            }
            Disc(c, size * 0.5f, 16, 0.22f);
            int drops = 3 + rng.Next(4);
            for (int i = 0; i < drops; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, d = size * (0.55f + (float)rng.NextDouble() * 0.45f);
                Disc(c + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * d, size * (0.05f + (float)rng.NextDouble() * 0.08f), 7, 0.15f);
            }
        }

        static void FlakeQuad(Vector3 c, Vector3 n, int seed, float lift, List<Vector3> v, List<Vector3> nn, List<int> t)
        {
            var rng = new System.Random(seed);
            var u = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var w = Vector3.Cross(n, u);
            float a = (float)rng.NextDouble() * Mathf.PI;
            var x = (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * 0.007f;
            var y = Vector3.Cross(n, x).normalized * 0.0042f;
            int s = v.Count;
            foreach (var p in new[] { c - x - y, c + x - y, c + x + y, c - x + y }) { v.Add(p + n * lift); nn.Add(n); }
            t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2);
        }

        // ------------------------------------------------------------------ saving and sharing

        public static byte[] Pack(bool withPeople)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(2);      // version
            var all = new List<Mark>();
            foreach (var g in _house.Values) all.AddRange(g.marks);
            w.Write(all.Count);
            foreach (var m in all) WriteMark(w, m);
            if (!withPeople) { w.Write(0); return ms.ToArray(); }
            w.Write(_people.Count);
            foreach (var kv in _people)
            {
                w.Write(kv.Key);
                w.Write(kv.Value.Count);
                foreach (var m in kv.Value) WriteMark(w, m);
            }
            return ms.ToArray();
        }

        static void WriteMark(BinaryWriter w, Mark m)
        {
            w.Write(m.parent ?? "");
            w.Write(m.pos.x); w.Write(m.pos.y); w.Write(m.pos.z);
            w.Write(m.normal.x); w.Write(m.normal.y); w.Write(m.normal.z);
            w.Write(m.size); w.Write((short)m.colour); w.Write(m.seed);
        }

        static Mark ReadMark(BinaryReader r)
        {
            var m = new Mark { parent = r.ReadString() };
            m.pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            m.normal = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            m.size = Mathf.Clamp(r.ReadSingle(), 0.005f, 0.4f);
            m.colour = r.ReadInt16();
            m.seed = r.ReadInt32();
            return m;
        }

        /// <summary>Replaces the house's mess (and people's paint, if it's in there) with this.</summary>
        public static void Unpack(byte[] data, bool people)
        {
            foreach (var g in _house.Values) if (g.root != null) Object.Destroy(g.root);
            _house.Clear();
            _paintCount = _flakeCount = 0;
            if (data == null || data.Length < 8) return;
            try
            {
                using var ms = new MemoryStream(data);
                using var r = new BinaryReader(ms);
                if (r.ReadInt32() != 2) return;
                int n = r.ReadInt32();
                for (int i = 0; i < n && i < MaxPaint + MaxFlakes; i++)
                {
                    var m = ReadMark(r);
                    if (m.colour < 0 || (m.colour >= PaintGuns.Colours.Length && m.colour < 100) || m.colour >= 100 + PaintGuns.ConfettiColours.Length) continue;
                    AddMark(m);
                }
                int pc = r.ReadInt32();
                if (!people) return;
                foreach (var id in new List<byte>(_people.Keys)) Forget(id);
                for (int i = 0; i < pc && i < 64; i++)
                {
                    byte who = r.ReadByte();
                    int k = r.ReadInt32();
                    for (int j = 0; j < k && j < MaxOnPerson; j++) AddToPerson(who, ReadMark(r));
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Games] couldn't read the mess: " + e.Message); }
        }
    }

    /// <summary>A bath, a shower or a hot tub: E there washes the paint off you.</summary>
    public class Washer : MonoBehaviour, IUsable
    {
        public void Use(FirstPersonController by)
        {
            var net = NetGame.Instance;
            byte me = (byte)(net != null ? net.MyId : 0);
            if (Mess.OnPerson(me) == 0) { GamesHub.Hint("You're already clean.", 2f); return; }
            Mess.Wash(me, true);
            Sounds.Play("wash", transform.position + Vector3.up * 0.6f, 0.7f);
            GamesHub.Hint("Squeaky clean!", 2f);
        }
    }
}
