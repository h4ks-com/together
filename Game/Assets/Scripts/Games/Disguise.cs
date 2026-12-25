using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// Looking like a thing: somebody's body is not drawn and a thing from the catalogue stands where they stand, turning
    /// as they turn (or held still). Everyone sees it; nothing about where they can walk changes. Paint that would have
    /// hit their body hits a shape the size of the thing instead. Prop hunt hides people this way, and so can anything
    /// else that calls Become and Off for my own player.
    /// </summary>
    public static class Disguise
    {
        class Shape { public string id; public GameObject go; public Vector3 size; public float yaw; public bool still; public float hideAt; }
        static readonly Dictionary<byte, Shape> _on = new Dictionary<byte, Shape>();
        const string Kind = "disguise";

        /// <summary>What I look like now (null: myself).</summary>
        public static string Mine { get; private set; }
        public static bool On => Mine != null;
        /// <summary>Mine keeps facing the way it faces now, whichever way I turn to look.</summary>
        public static bool Still;
        static bool _saidStill;
        static NetGame _heard;

        static byte MyId => (byte)(NetGame.Instance != null ? NetGame.Instance.MyId : 0);

        /// <summary>The catalogue's model for an id ("sofa_02@mint" gives "sofa_02"), if there is one to look like.</summary>
        static GameObject Prefab(string id, out string variant)
        {
            variant = null;
            if (string.IsNullOrEmpty(id) || id.StartsWith("clone:") || id.Contains("#") || id.Contains("~")) return null;
            int at = id.IndexOf('@');
            string model = at < 0 ? id : id.Substring(0, at);
            if (at >= 0) variant = id.Substring(at + 1);
            return Resources.Load<GameObject>("Catalogue/" + model);
        }

        /// <summary>The thing I am looking at, if it is one somebody could look like (within about twelve metres).</summary>
        public static string LookedAtId(FirstPersonController me)
        {
            if (me == null || !me.LookingAt(out var hit, 14f)) return null;
            var placed = hit.collider.GetComponentInParent<Placed>();
            if (placed == null || placed.GetComponent<Tool>() != null) return null;
            return Prefab(placed.catalogueId, out _) != null ? placed.catalogueId : null;
        }

        /// <summary>My own player becomes this thing (everyone is told). False: there is no such thing to become.</summary>
        public static bool Become(string catalogueId)
        {
            if (Prefab(catalogueId, out _) == null) return false;
            Mine = catalogueId; Still = false; _saidStill = false;
            Set(MyId, catalogueId, false);
            Send();
            var me = Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;
            if (me != null && !me.aiDriven) me.BehindView(true);      // (from behind, so I can see what I am)
            if (!NetGame.Headless) GamesHub.Hint("You are " + Name(catalogueId), 1.6f);
            return true;
        }

        /// <summary>My own player is themselves again.</summary>
        public static void Off()
        {
            if (Mine == null) return;
            Mine = null; Still = false;
            Set(MyId, null, false);
            Send();
            var me = Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;
            if (me != null) me.BehindView(false);
        }

        public static string Name(string id)
        {
            string n = GunSpec.BaseId(id ?? "").Replace('_', ' ');
            if (n.Length > 3 && char.IsDigit(n[n.Length - 1])) n = n.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
            return ("aeiou".IndexOf(n.Length > 0 ? n[0] : 'x') >= 0 ? "an " : "a ") + n;
        }

        static void Send()
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom) return;
            net.SendEnvelope(NetGame.Everyone, Kind, new JObject { ["p"] = Mine ?? "", ["s"] = Still }.ToString(Newtonsoft.Json.Formatting.None));
        }

        /// <summary>Is this person a thing just now? size: how wide (x, z) and tall (y) the thing is.</summary>
        public static bool Of(byte id, out Vector3 size)
        {
            if (_on.TryGetValue(id, out var s) && s.go != null) { size = s.size; return true; }
            size = default; return false;
        }
        public static string IdOf(byte id) => _on.TryGetValue(id, out var s) ? s.id : null;

        public static void Forget(byte id) => Set(id, null, false);

        static void Set(byte who, string id, bool still)
        {
            if (_on.TryGetValue(who, out var old))
            {
                if (old.id == id) { old.still = still; return; }
                if (old.go != null) Object.Destroy(old.go);
                _on.Remove(who);
                Bodies(who, true);
            }
            if (string.IsNullOrEmpty(id)) return;
            var prefab = Prefab(id, out string variant);
            if (prefab == null) return;
            var go = Object.Instantiate(prefab);
            go.name = "Disguise of " + who;
            if (variant != null) Colours.Apply(go, variant);
            // only its looks: nothing to bump into, pick up, sit on or switch on
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rb);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.Destroy(mb);
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            var b = Tool.LocalBounds(go.transform);
            var shape = new Shape { id = id, go = go, size = new Vector3(Mathf.Max(0.1f, b.size.x), Mathf.Max(0.1f, b.max.y), Mathf.Max(0.1f, b.size.z)), still = still };
            _on[who] = shape;
            var t = NetGame.Instance != null ? NetGame.Instance.TransformOfPlayer(who) : null;
            if (t != null) { shape.yaw = t.eulerAngles.y; go.transform.SetPositionAndRotation(t.position, Quaternion.Euler(0, shape.yaw, 0)); }
            Bodies(who, false);
            Debug.Log($"[Fight] player {who} looks like {id} ({shape.size.x:0.00} x {shape.size.z:0.00} m, {shape.size.y:0.00} m tall)");
        }

        /// <summary>A player's own body (and the name over it) drawn or not.</summary>
        static void Bodies(byte who, bool shown)
        {
            var t = NetGame.Instance != null ? NetGame.Instance.TransformOfPlayer(who) : null;
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !shown;
        }

        /// <summary>Every frame (GamesHub): each thing goes where its person is.</summary>
        public static void Tick()
        {
            var net = NetGame.Instance;
            if (net == null) return;
            if (_heard != net)
            {
                _heard = net;
                net.EnvelopeReceived += (from, kind, header, _) =>
                {
                    if (kind != Kind || (net.InRoom && from == net.MyId)) return;
                    try { var h = JObject.Parse(header); Set(from, (string)h["p"], (bool?)h["s"] ?? false); }
                    catch (System.Exception e) { Debug.LogWarning("[Fight] bad disguise message: " + e.Message); }
                };
                net.PlayerJoined += (id, _) => { if (Mine != null) net.SendEnvelope(id, Kind, new JObject { ["p"] = Mine, ["s"] = Still }.ToString(Newtonsoft.Json.Formatting.None)); };
                net.PlayerLeft += (id, _) => Forget(id);
            }
            if (_on.Count == 0) return;
            if (Mine != null && Still != _saidStill) { _saidStill = Still; if (_on.TryGetValue(MyId, out var m)) m.still = Still; Send(); }
            List<byte> lost = null;
            foreach (var kv in _on)
            {
                var s = kv.Value;
                var t = net.TransformOfPlayer(kv.Key);
                if (t == null || s.go == null) { (lost ??= new List<byte>()).Add(kv.Key); continue; }
                if (!s.still) s.yaw = t.eulerAngles.y;
                s.go.transform.SetPositionAndRotation(t.position, Quaternion.Euler(0, s.yaw, 0));
                s.go.transform.localScale = Vector3.one;
                // (a body that finished loading after they became a thing, a jacket put on: not drawn either)
                if (Time.unscaledTime > s.hideAt) { s.hideAt = Time.unscaledTime + 0.5f; Bodies(kv.Key, false); foreach (var r in s.go.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false; }
            }
            if (lost != null) foreach (var id in lost) { if (_on[id].go != null) Object.Destroy(_on[id].go); _on.Remove(id); }
        }
    }
}
