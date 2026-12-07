using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// A mirror ball that hangs from the ceiling. E switches it on or off for everyone: on, it turns slowly and throws
    /// spots of coloured light round the room that sweep across the walls, floor and people.
    /// </summary>
    public class DiscoBall : MonoBehaviour, IUsable
    {
        public static readonly List<DiscoBall> All = new List<DiscoBall>();
        public static readonly Dictionary<string, bool> States = new Dictionary<string, bool>();

        Placed _placed;
        Transform _spinner;
        readonly List<Light> _spots = new List<Light>();
        Light _glow;
        public bool On { get; private set; }
        float _angle;

        static readonly Color[] SpotColours =
        {
            Color.white, new Color(1f, 0.6f, 0.85f), new Color(0.6f, 0.85f, 1f), new Color(1f, 0.92f, 0.6f), new Color(0.75f, 0.65f, 1f), new Color(0.6f, 1f, 0.8f),
        };

        void Awake()
        {
            _placed = GetComponent<Placed>();
            All.Add(this);
            // the turning part: a copy of the model's look on a child (the thing itself mustn't turn: its turn is saved with the house)
            _spinner = new GameObject("Spinner").transform;
            _spinner.SetParent(transform, false);
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || r.transform == _spinner) continue;
                var copy = new GameObject("Ball look");
                copy.transform.SetParent(_spinner, false);
                copy.transform.localPosition = transform.InverseTransformPoint(r.transform.position);
                copy.transform.localRotation = Quaternion.Inverse(transform.rotation) * r.transform.rotation;
                copy.transform.localScale = r.transform.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var nr = copy.AddComponent<MeshRenderer>();
                nr.sharedMaterials = r.sharedMaterials;
                r.forceRenderingOff = true;      // (still there for its size and shadows-off box; the copy on the spinner is what's seen)
            }
            if (NetGame.Headless) return;
            var lb = Tool.LocalBounds(transform);
            // the ball is the lower, round part of the model
            var centre = new Vector3(lb.center.x, lb.min.y + Mathf.Min(lb.size.x, lb.size.z) * 0.5f, lb.center.z);
            var rng = new System.Random(_placed != null && _placed.key != null ? _placed.key.GetHashCode() : 7);
            for (int i = 0; i < 14; i++)
            {
                var go = new GameObject("Disco spot " + i);
                go.transform.SetParent(_spinner, false);
                go.transform.localPosition = centre;
                // pointing out and mostly down, spread all round
                float yaw = i * 360f / 14 + (float)rng.NextDouble() * 15f;
                float pitch = 18f + (float)rng.NextDouble() * 55f;
                go.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 7f + (float)rng.NextDouble() * 4f;
                l.innerSpotAngle = l.spotAngle * 0.5f;
                l.range = 14f;
                l.intensity = 3.2f;
                l.color = SpotColours[i % SpotColours.Length];
                l.shadows = LightShadows.None;
                l.enabled = false;
                _spots.Add(l);
            }
            var g = new GameObject("Disco glow");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = centre;
            _glow = g.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.range = 2.2f;
            _glow.intensity = 0.8f;
            _glow.color = new Color(1f, 0.9f, 0.95f);
            _glow.shadows = LightShadows.None;
            _glow.enabled = false;
        }

        void Start()
        {
            if (_placed != null && _placed.key != null && States.TryGetValue(_placed.key, out var on)) Set(on, false);
        }

        void OnDestroy() => All.Remove(this);

        public void Use(FirstPersonController by) => Set(!On, true);

        public void Set(bool on, bool share)
        {
            On = on;
            if (_placed != null && _placed.key != null) States[_placed.key] = on;
            foreach (var l in _spots) if (l != null) l.enabled = on;
            if (_glow != null) _glow.enabled = on;
            if (share)
            {
                var net = NetGame.Instance;
                if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "disco", new JObject { ["k"] = _placed.key, ["on"] = on }.ToString(Newtonsoft.Json.Formatting.None));
                GamesHub.SaveSoon();
                Debug.Log($"[Games] disco ball {_placed.key} {(on ? "on" : "off")}");
            }
        }

        void Update()
        {
            if (!On) return;
            _angle = (_angle + Time.deltaTime * 24f) % 360f;      // a slow, steady turn
            _spinner.localRotation = Quaternion.Euler(0, _angle, 0);
        }
    }
}
