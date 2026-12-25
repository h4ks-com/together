using System.Collections.Generic;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// All the water there is to be in: pools, the canals and the lagoon, the sea. Anything can ask whether a spot is in
    /// water, how high the surface is there and how far down the bottom. Things that go in make a splash (drops, rings on
    /// the surface, a sound), and whoever looks out from under the surface sees it and hears it as under water.
    /// </summary>
    public static class Water
    {
        public interface IBody
        {
            /// <summary>The surface and the bottom at this spot on the map; false if this water isn't there.</summary>
            bool At(Vector3 p, out float surface, out float bed);
            /// <summary>The colour things take under it, and how lit from within it is.</summary>
            Color Tint { get; }
            Color Glow { get; }
        }

        public static readonly List<IBody> Bodies = new List<IBody>();

        /// <summary>Is there water at this spot of the map, with p neither above its surface nor well under its bottom?</summary>
        public static bool At(Vector3 p, out float surface, out float bed) => At(p, out surface, out bed, out _);
        public static bool At(Vector3 p, out float surface, out float bed, out IBody body)
        {
            if (!Deep.There || !Deep.Under(p)) foreach (var b in Bodies)      // (the underground line goes under brooks and the bay)
                if (b.At(p, out surface, out bed) && p.y < surface + 0.02f && p.y > bed - 1.7f) { body = b; return true; }
            surface = bed = 0; body = null;
            return false;
        }

        /// <summary>The water on this spot of the map whatever the height (the uppermost): for things that float.</summary>
        public static bool Over(Vector3 p, out float surface, out float bed)
        {
            surface = float.MinValue; bed = 0; if (Deep.There && Deep.Under(p)) return false;
            foreach (var b in Bodies) if (b.At(p, out float s, out float d) && s > surface && Mathf.Abs(s - p.y) < 4f) { surface = s; bed = d; }
            return surface > float.MinValue;
        }

        /// <summary>The same swell the water's shader draws, so boats and swimmers ride it.</summary>
        public static float Swell(Vector3 p, float amp)
        {
            if (amp <= 0) return 0;
            float t = Clock;
            return amp * (Mathf.Sin(p.x * 0.083f + p.z * 0.041f + t * 0.7f) * 0.5f + Mathf.Sin(p.x * -0.056f + p.z * 0.104f + t * 0.9f) * 0.3f + Mathf.Sin(p.x * 0.19f + p.z * -0.12f + t * 1.3f) * 0.2f);
        }
        public static float Clock => Time.time;

        // ------------------------------------------------------------------ looks

        static Shader _shader;
        public static Material Make(Color shallow, Color deep, float fade, float ripple)
        {
            if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Water") ?? Shader.Find("Together/Water");
            var m = new Material(_shader) { name = "water" };
            m.SetColor("_Shallow", shallow); m.SetColor("_Deep", deep); m.SetFloat("_Fade", fade); m.SetFloat("_Ripple", ripple);
            return m;
        }

        static readonly Vector4[] Rips = new Vector4[12];
        static int _rip;
        /// <summary>A ring spreading over the surface from here.</summary>
        public static void Ring(Vector3 at, float strength)
        {
            Rips[_rip] = new Vector4(at.x, at.z, Clock, strength);
            _rip = (_rip + 1) % Rips.Length;
            Shader.SetGlobalVectorArray("_TgRip", Rips);
        }

        /// <summary>Something went in (or came up): strength 0..1, a toe to a cannonball.</summary>
        public static void Splash(Vector3 at, float strength)
        {
            if (strength <= 0.02f) return;
            if (Testing) Debug.Log($"[Water] splash {strength:0.00} at {at}");
            Ring(at, 0.25f + strength);
            if (strength > 0.45f) Ring(at + Vector3.forward * 0.1f, strength * 0.7f);
            if (NetGame.Headless || Application.isBatchMode) return;
            Together.Games.Sounds.Play(strength > 0.5f ? "splash" : "plash", at, Mathf.Lerp(0.18f, 1f, strength), Mathf.Lerp(1.35f, 0.8f, strength));
            WaterEyes.Drops(at, strength);
        }

        public static readonly bool Testing = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-pooltest") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            Shader.SetGlobalVectorArray("_TgRip", Rips);
            Together.Media.Footsteps.Wet = foot => At(foot, out _, out _);
            var go = new GameObject("Water eyes");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<WaterEyes>();
        }
    }

    /// <summary>What the player's own eyes and ears make of water: the tint and the netted light below the surface, sounds
    /// gone dull; and the drops of everyone's splashes.</summary>
    public class WaterEyes : MonoBehaviour
    {
        static WaterEyes _me;
        Material _under;
        MeshRenderer _sheet;
        AudioLowPassFilter _dull;
        AudioListener _ears;
        ParticleSystem _drops;
        float _muffle;

        /// <summary>My eyes are under the surface.</summary>
        public static bool Under { get; private set; }

        void Awake() => _me = this;

        void LateUpdate()
        {
            Shader.SetGlobalFloat("_TgWaterTime", Water.Clock);
            if (NetGame.Headless) return;
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            bool near = Water.At(eye + Vector3.down * 0.12f, out float surface, out _, out var body);
            Under = near && eye.y < surface;
            if (near)
            {
                if (_sheet == null) Sheet();
                _sheet.transform.position = eye + cam.transform.forward;
                _under.SetColor("_Tint", body.Tint);
                _under.SetColor("_Glow", body.Glow);
                Shader.SetGlobalFloat("_TgWaterY", surface);
            }
            if (_sheet != null && _sheet.enabled != near) _sheet.enabled = near;

            _muffle = Mathf.MoveTowards(_muffle, Under ? 1f : 0f, Time.deltaTime * 7f);
            if (_muffle <= 0f) { if (_dull != null) _dull.enabled = false; return; }
            if (_ears == null || !_ears.isActiveAndEnabled) { _ears = FindFirstObjectByType<AudioListener>(); _dull = null; }
            if (_ears == null) return;
            if (_dull == null) _dull = _ears.GetComponent<AudioLowPassFilter>() ?? _ears.gameObject.AddComponent<AudioLowPassFilter>();
            _dull.enabled = true;
            _dull.cutoffFrequency = Mathf.Lerp(16000f, 1100f, Mathf.Pow(_muffle, 0.4f));      // (a voice still carries its words)
        }

        void Sheet()
        {
            _under = new Material(Resources.Load<Shader>("Shaders/Underwater") ?? Shader.Find("Together/Underwater")) { name = "under water" };
            var go = new GameObject("Under water");
            go.transform.SetParent(transform, false);
            var m = new Mesh { name = "sheet" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 50f);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            _sheet = go.AddComponent<MeshRenderer>();
            _sheet.sharedMaterial = _under;
            _sheet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _sheet.receiveShadows = false;
        }

        public static void Drops(Vector3 at, float strength)
        {
            if (_me == null) return;
            if (_me._drops == null) _me._drops = _me.MakeDrops();
            var ps = _me._drops;
            int n = Mathf.RoundToInt(Mathf.Lerp(5, 90, strength * strength));
            float up = Mathf.Lerp(1.1f, 4.6f, strength), wide = Mathf.Lerp(0.08f, 0.35f, strength);
            for (int i = 0; i < n; i++)
            {
                var round = Random.insideUnitCircle;
                var e = new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(round.x, 0.02f, round.y) * wide,
                    velocity = new Vector3(round.x * up * 0.5f, up * Random.Range(0.35f, 1f), round.y * up * 0.5f),
                    startSize = Random.Range(0.012f, Mathf.Lerp(0.03f, 0.075f, strength)),
                    startLifetime = Random.Range(0.35f, 0.5f) + up * 0.12f,
                };
                ps.Emit(e, 1);
            }
        }

        ParticleSystem MakeDrops()
        {
            var go = new GameObject("Drops");
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.gravityModifier = 1f; main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(Resources.Load<Shader>("Shaders/Drop") ?? Shader.Find("Together/Drop"));
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f; r.lengthScale = 1f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(true);
            return ps;
        }
    }
}
