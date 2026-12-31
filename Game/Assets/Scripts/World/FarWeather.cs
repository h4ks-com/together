using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Together.World
{
    /// <summary>
    /// The weather of the whole land on one small picture, so that it is seen from afar: a snowstorm hiding a mountain across the bay, sand
    /// over the dunes, mist on the fen. The air (Resources/Shaders/Air.hlsl) reads it at what is looked at and halfway there. It is worked
    /// out on another thread, a part of it at a time, and changes over many seconds; where the player stands Weather.Thick says it exactly.
    /// It also keeps what color the sea is off every coast (Resources/Shaders/Water.shader): that never changes.
    /// </summary>
    static class FarWeather
    {
        /// <summary>How many places a side (256 m apart), how many jobs go round them all, how often one is done, and how slowly the picture follows (seconds).</summary>
        const int N = 64, Rounds = 8; const float Every = 0.5f, Follows = 8f;
        static readonly int PictureId = Shader.PropertyToID("_TgStorm"), AtId = Shader.PropertyToID("_TgStormAt");
        static Texture2D _picture; static readonly Vector4[] _to = new Vector4[N * N], _now = new Vector4[N * N]; static readonly ushort[] _half = new ushort[N * N * 4]; static readonly float[] _high = new float[N * N];
        static readonly Color32[] _sea = new Color32[N * N];
        static readonly int SeaId = Shader.PropertyToID("_TgSeaTint"); static Texture2D _seaPicture;
        /// <summary>By kind of country (BigLand.Kind, in its order): what the water's color is multiplied by.</summary>
        static readonly Vector3[] Sea = { new Vector3(1, 1, 1), new Vector3(0.96f, 1.02f, 0.98f), new Vector3(0.84f, 0.93f, 0.98f), new Vector3(0.78f, 0.93f, 1.12f), new Vector3(0.92f, 1.00f, 1.02f), new Vector3(0.96f, 1.10f, 1.04f), new Vector3(0.96f, 1.06f, 1.00f), new Vector3(0.82f, 1.18f, 1.06f), new Vector3(0.80f, 1.02f, 0.92f), new Vector3(0.86f, 0.98f, 0.88f), new Vector3(0.66f, 0.78f, 0.96f), new Vector3(0.84f, 1.16f, 1.10f) };
        static Task _job; static float _next; static int _round; static bool _all, _none;

        /// <summary>Every frame, from the air; eyes: how much thicker than on a clear day the air is where the player is (0: not at all).</summary>
        public static void Tick(float eyes)
        {
            if (!BigLand.There || _none) { Shader.SetGlobalVector(AtId, new Vector4(0, 0, 0, eyes)); return; }
            if (_job != null && _job.IsCompleted)
            {
                if (_job.IsFaulted) { Debug.LogWarning($"[Weather] no weather seen from afar: {_job.Exception?.GetBaseException().Message}"); _job = null; _none = true; return; }
                _job = null; _all = true;
                if (_picture == null) { _picture = new Texture2D(N, N, GraphicsFormat.R16G16B16A16_SFloat, TextureCreationFlags.None) { name = "weather of the land", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; Shader.SetGlobalTexture(PictureId, _picture); _seaPicture = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { name = "color of the sea", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; _seaPicture.SetPixels32(_sea); _seaPicture.Apply(false, true); Shader.SetGlobalTexture(SeaId, _seaPicture); }
                _picture.SetPixelData(_half, 0); _picture.Apply(false, false);
            }
            Shader.SetGlobalVector(AtId, new Vector4(-BigLand.X0 / BigLand.Size, -BigLand.Z0 / BigLand.Size, _picture != null ? 1f / BigLand.Size : 0f, eyes));
            if (_job != null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Every; _ = Makers.DayNow; _job = Send(Weather.NightNow, Fly.Craft.Now, _all ? _round : -1); _round = (_round + 1) % Rounds;
        }
        static Task Send(float night, double t, int round) => Task.Run(() => Work(night, t, round));

        static void Work(float night, double t, int round)
        {
            var w = round < 0 ? new float[BigLand.Kinds] : null; float cell = BigLand.Size / N, k = round < 0 ? 1f : 1f - Mathf.Exp(-Every / Follows);
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int o = j * N + i; float x = BigLand.X0 + (i + 0.5f) * cell, z = BigLand.Z0 + (j + 0.5f) * cell;
                if (round < 0)
                {
                    _high[o] = Mathf.Max(BigLand.Sea, BigLand.At(x, z)); BigLand.Shares(x, z, w); float all = 0; var c = Vector3.zero; for (int n0 = 0; n0 < w.Length; n0++) { all += w[n0]; c += Sea[n0] * w[n0]; } c = all > 1e-4f ? c / all : Vector3.one;
                    _sea[o] = new Color32((byte)Mathf.RoundToInt(c.x * 127.5f), (byte)Mathf.RoundToInt(c.y * 127.5f), (byte)Mathf.RoundToInt(c.z * 127.5f), 255);
                }
                if (round < 0 || o % Rounds == round) { var s = Weather.At(new Vector3(x, _high[o], z), night, t); var v = Weather.VeilOf(s, out _).linear; _to[o] = new Vector4(v.r, v.g, v.b, Weather.ThickOf(s) - 1f); }
                var n = _now[o] = Vector4.Lerp(_now[o], _to[o], k); _half[o * 4] = Mathf.FloatToHalf(n.x); _half[o * 4 + 1] = Mathf.FloatToHalf(n.y); _half[o * 4 + 2] = Mathf.FloatToHalf(n.z); _half[o * 4 + 3] = Mathf.FloatToHalf(n.w);
            }
        }
    }
}
