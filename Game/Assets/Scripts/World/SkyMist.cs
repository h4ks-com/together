using System.Collections.Generic;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// A home in the clouds has no door and no curtain. Its own small rain cloud breathes on the window instead, for whoever wants to be left
    /// alone: the round window mists over for everybody, and clears by itself after a while, or when somebody asks the cloud again.
    /// </summary>
    public class SkyMist : MonoBehaviour, IUsable, IWorded
    {
        const string Kind = "sky.mist"; const float Stays = 900f;
        /// <summary>Which windows are misted over, and until when: known in every game also while the town isn't there to be seen, and told to whoever comes in later.</summary>
        static readonly Dictionary<int, float> _till = new Dictionary<int, float>(); static Texture2D _soft; static Mesh _disc; static NetGame _heard;
        public int home; Material _mat; Transform _pane; float _full;
        public bool Misted => Over(home); public static bool Over(int home) => _till.TryGetValue(home, out float t) && Time.time < t;

        /// <summary>window: the middle of the window; outward: the way it looks; r: how far the pane goes (its edge is behind the wall).</summary>
        public static SkyMist Make(Transform under, int home, Vector3 cloud, Vector3 window, Vector3 outward, float r)
        {
            var g = new GameObject("a small rain cloud"); g.transform.SetParent(under, false); g.transform.position = cloud; var ball = g.AddComponent<SphereCollider>(); ball.radius = 0.42f; ball.isTrigger = false; var m = g.AddComponent<SkyMist>(); m.home = home;
            var o = new GameObject("mist on the window"); o.transform.SetParent(g.transform, false); o.transform.position = window; o.transform.rotation = Quaternion.LookRotation(outward, Vector3.up); o.transform.localScale = Vector3.one * r; m._pane = o.transform;
            m._mat = new Material(Shader.Find("Sprites/Default")) { name = "mist", mainTexture = Soft() }; o.AddComponent<MeshFilter>().sharedMesh = Disc(); var d = o.AddComponent<MeshRenderer>(); d.sharedMaterial = m._mat; d.shadowCastingMode = ShadowCastingMode.Off; d.receiveShadows = false; o.SetActive(false); return m;
        }
        public string Word(FirstPersonController me) => Misted ? "let the window clear" : "let the window mist over";
        public void Use(FirstPersonController me)
        {
            bool on = !Misted; Set(home, on ? Stays : 0); Games.Sounds.Play("rustle", transform.position, 0.25f, 0.6f); var net = NetGame.Instance; if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, Kind, home + (on ? " " + (int)Stays : " 0"));
        }
        public void Set(bool on) => Set(home, on ? Stays : 0);
        static void Set(int home, float secs) { if (secs > 0) _till[home] = Time.time + Mathf.Min(secs, Stays); else _till.Remove(home); }
        /// <summary>Hears of the others' windows (every frame, whether the town stands or not).</summary>
        public static void Listen()
        {
            var net = NetGame.Instance; if (net == _heard) return; if (_heard != null) { _heard.EnvelopeReceived -= Heard; _heard.PlayerJoined -= Joined; } _heard = net; if (net != null) { net.EnvelopeReceived += Heard; net.PlayerJoined += Joined; }
        }
        static void Joined(byte who, string name)
        {
            var net = NetGame.Instance; if (net == null || !Kitchen.Decides || who == net.MyId) return; foreach (var (h, t) in _till) if (t > Time.time + 1) net.SendEnvelope(who, Kind, h + " " + (int)(t - Time.time));
        }
        void Update()
        {
            using var tookHere = Hitches.Took("air and rays");
            float to = Misted ? 1 : 0; if (_full == to) return; _full = Mathf.MoveTowards(_full, to, Time.deltaTime / 2.2f); _pane.gameObject.SetActive(_full > 0); if (_full <= 0) return;
            float n = SkyTown.Night; var c = Color.Lerp(new Color(1f, 0.95f, 0.94f), new Color(0.62f, 0.50f, 0.62f), n); c.a = Mathf.SmoothStep(0, 0.97f, _full); _mat.color = c;
        }
        void OnDestroy() { if (_mat != null) Destroy(_mat); }
        static void Heard(byte from, string kind, string head, byte[] data)
        {
            if (kind != Kind || NetGame.Instance != null && from == NetGame.Instance.MyId) return; var p = (head ?? "").Split(' '); if (p.Length == 2 && int.TryParse(p[0], out int h) && int.TryParse(p[1], out int secs)) Set(h, secs);
        }
        static Mesh Disc()
        {
            if (_disc != null) return _disc; const int N = 40; var v = new Vector3[N + 1]; var u = new Vector2[N + 1]; var c = new Color[N + 1]; var t = new int[N * 6]; v[0] = Vector3.zero; u[0] = Vector2.one * 0.5f; c[0] = Color.white;
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; v[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); u[i + 1] = new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a)); c[i + 1] = Color.white; int j = (i + 1) % N; t[i * 6] = 0; t[i * 6 + 1] = i + 1; t[i * 6 + 2] = j + 1; t[i * 6 + 3] = 0; t[i * 6 + 4] = j + 1; t[i * 6 + 5] = i + 1; }
            _disc = new Mesh { name = "pane" }; _disc.vertices = v; _disc.uv = u; _disc.colors = c; _disc.triangles = t; return _disc;
        }
        /// <summary>Breath on glass: thick in the middle, clouds in it, thin at the edge.</summary>
        static Texture2D Soft()
        {
            if (_soft != null) return _soft; const int S = 128; _soft = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "breath", wrapMode = TextureWrapMode.Clamp }; var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float dx = (x + 0.5f) / S * 2 - 1, dy = (y + 0.5f) / S * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy), n = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.65f + Mathf.PerlinNoise(x * 0.11f + 9, y * 0.11f + 4) * 0.35f, k = 0.86f + 0.14f * n; px[y * S + x] = new Color(k, k, k, Mathf.Clamp01(0.90f + 0.25f * (n - 0.4f)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.93f, 1f, d))); }
            _soft.SetPixels(px); _soft.Apply(true, true); return _soft;
        }
    }
}
