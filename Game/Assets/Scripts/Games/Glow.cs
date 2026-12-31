using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// A lamp or a fire that really lights the room round it: the lampião, the red silk and palace lanterns, the
    /// lampada in the krasny ugol, the fire in the kamenka. Its flame, shade or embers glow, a warm light shines
    /// from it (steady, or swelling slowly by a hair as a calm flame does), and E turns it out or lights it again. Whether each is lit is the
    /// host's to keep: everyone sees the same, and the house remembers.
    /// </summary>
    public class Glow : MonoBehaviour, IUsable
    {
        public static readonly List<Glow> All = new List<Glow>();
        /// <summary>Which are out, by the thing's key (lit is how they start).</summary>
        public static readonly Dictionary<string, bool> States = new Dictionary<string, bool>();

        struct Kind { public string mark; public Color colour; public float range, intensity, flicker; public string what; }

        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
        {
            ["lampiao"] = new Kind { mark = "light", colour = new Color(1f, 0.72f, 0.42f), range = 4.5f, intensity = 1.6f, flicker = 0.12f, what = "the lampião" },
            ["lantern_red_silk"] = new Kind { colour = new Color(1f, 0.42f, 0.28f), range = 4f, intensity = 1.3f, flicker = 0.04f, what = "the red lantern" },
            ["lantern_palace"] = new Kind { colour = new Color(1f, 0.8f, 0.55f), range = 4.5f, intensity = 1.4f, flicker = 0.04f, what = "the palace lantern" },
            ["krasny_ugol"] = new Kind { mark = "light", colour = new Color(1f, 0.38f, 0.3f), range = 1.8f, intensity = 0.6f, flicker = 0.15f, what = "the lampada" },
            ["kamenka"] = new Kind { mark = "fire", colour = new Color(1f, 0.5f, 0.22f), range = 2.6f, intensity = 1.5f, flicker = 0.22f, what = "the fire in the kamenka" },
            ["wall_light_brass"] = new Kind { colour = new Color(1f, 0.80f, 0.55f), range = 4f, intensity = 0.9f, what = "the wall light" },
            ["wall_light_globe"] = new Kind { colour = new Color(1f, 0.88f, 0.72f), range = 4f, intensity = 0.9f, what = "the wall light" },
        };

        public static bool Has(string id) => id != null && Kinds.ContainsKey(id);

        public static void Attach(GameObject go, string id)
        {
            if (!Has(id) || go.GetComponent<Glow>() != null) return;
            go.AddComponent<Glow>()._kind = Kinds[id];
        }

        /// <summary>A light its maker described (things made in Blender: Items/UserItems.cs), shining from its '__at_light'.</summary>
        public static void AttachLight(GameObject go, Color colour, float range, float intensity, float flicker, string what)
        {
            if (go.GetComponent<Glow>() != null) return;
            go.AddComponent<Glow>()._kind = new Kind { mark = "light", colour = colour, range = range, intensity = intensity, flicker = flicker, what = what };
        }

        Kind _kind;
        Placed _placed;
        Light _light;
        readonly List<(Material m, Color e)> _glowing = new List<(Material, Color)>();
        bool _shown = true;
        float _seed, _asked; RoomLamp _room; bool _town;      // (in a town's house: the light of the room it is in, which it goes on and out with)

        public string Key => (_placed != null || (_placed = GetComponent<Placed>()) != null) ? _placed.key : name;
        public bool Lit => !States.TryGetValue(Key, out var off) || !off;
        public string What => _kind.what;

        void Awake() { All.Add(this); _placed = GetComponent<Placed>(); _seed = Random.value * 100f; }
        void OnDestroy() => All.Remove(this);

        void Start()
        {
            if (NetGame.Headless) return;
            Vector3 at = Vector3.zero;
            bool found = false;
            if (_kind.mark != null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith("__at_" + _kind.mark)) { at = transform.InverseTransformPoint(t.position); found = true; break; }
            if (!found) at = Tool.LocalBounds(transform).center;
            var lg = new GameObject("Glow");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = at;
            _light = lg.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = _kind.range;
            _light.intensity = _kind.intensity;
            _light.color = _kind.colour;
            _light.shadows = LightShadows.None;
            // the materials that glow (the flame, the shade, the embers): their own copies, so one lamp can go out alone
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.materials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.name.StartsWith("lamp_") || !m.HasProperty("_EmissionColor")) continue;
                    _glowing.Add((m, m.GetColor("_EmissionColor")));
                    any = true;
                }
                if (any) r.materials = mats;
            }
            _shown = !Lit; _town = Key != null && Key.StartsWith(Together.Town.Town.Fitted, System.StringComparison.Ordinal);      // (so the first Update sets everything)
        }

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            if (_light == null) return;
            if (_town && _room == null && Time.time > _asked) { _asked = Time.time + 1f; _room = Together.Town.Town.LampOver(transform.position); }
            bool lit = Lit && (_room == null || _room.share > 0.5f);
            if (lit != _shown)
            {
                _shown = lit;
                _light.enabled = lit;
                foreach (var (m, e) in _glowing)
                {
                    m.SetColor("_EmissionColor", lit ? e : Color.black);
                    if (lit) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
                }
            }
            if (lit && _kind.flicker > 0)
            {
                float a = Mathf.Min(_kind.flicker, 0.04f);      // (one swell in ten seconds, four parts in a hundred: light in a room is calm)
                _light.intensity = _kind.intensity * (1f + a * Mathf.Sin(Time.time * 0.63f + _seed));
            }
        }

        /// <summary>E: put it out, or light it again.</summary>
        public void Use(FirstPersonController by) => Set(!Lit);

        public void Set(bool lit)
        {
            var net = NetGame.Instance;
            var h = new JObject { ["k"] = Key, ["on"] = lit };
            if (net == null || !net.InRoom || net.IsHost) Heard(h);
            else net.SendEnvelope(RelayProtocol.HostId, "glow", h.ToString(Newtonsoft.Json.Formatting.None));
            GamesHub.Hint(lit ? $"You lit {What}." : $"You put out {What}.", 2f);
        }

        /// <summary>The host is asked (or tells): a lamp lit or put out.</summary>
        public static void Heard(JObject h)
        {
            string k = (string)h["k"] ?? "";
            if (k == "") return;
            bool on = (bool?)h["on"] ?? true;
            if (on) States.Remove(k); else States[k] = true;
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || net.IsHost)
            {
                if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "glow", h.ToString(Newtonsoft.Json.Formatting.None));
                GamesHub.SaveSoon();
            }
        }

        public static JObject ToJson()
        {
            var j = new JObject();
            foreach (var kv in States) if (kv.Value) j[kv.Key] = false;
            return j;
        }

        public static void ReadAll(JObject j)
        {
            States.Clear();
            if (j == null) return;
            foreach (var p in j.Properties()) if (p.Value.Type == JTokenType.Boolean && !(bool)p.Value) States[p.Name] = true;
        }
    }
}
