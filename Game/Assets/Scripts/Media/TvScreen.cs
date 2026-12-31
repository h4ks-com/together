using System.Collections.Generic;
using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// A TV's screen: shows the pictures of whatever is playing and plays its sound from the TV, in 3D (quieter in
    /// the next room). When nothing plays, the TV's own idle picture shows instead.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class TvScreen : MonoBehaviour
    {
        public static readonly List<TvScreen> All = new List<TvScreen>();
        /// <summary>The house's one player: it decodes what is cast or played and makes its sound. It belongs to no
        /// particular screen (so removing a TV can't break it); the screen that shows its picture is ScreenMirror.Chosen.</summary>
        public static TvScreen Main
        {
            get
            {
                if (_engine == null && Application.isPlaying)
                {
                    _making = true;
                    var go = new GameObject("TV player");
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().enabled = false;
                    _engine = go.AddComponent<TvScreen>();
                    _making = false;
                }
                return _engine;
            }
        }
        static TvScreen _engine;
        /// <summary>Something plays on it right now.</summary>
        public static bool Showing => _engine != null && _engine.Live != null;
        static bool _making;

        [Tooltip("Shown while nothing plays (the TV's home screen).")]
        public GameObject idle;
        [Tooltip("The TV's body: the screen faces away from it.")]
        public Renderer body;

        Texture2D _tex;
        Material _mat, _original;
        MeshRenderer _r;
        AudioSource _audio;
        StreamDecoder _decoder;
        public float Volume = 1f;
        public bool Playing => _decoder != null;
        /// <summary>The material carrying the picture, while this TV is showing one (null while it is idle).</summary>
        public Material Live => _r != null && _mat != null && _r.sharedMaterial == _mat ? _mat : null;
        int _shown, _inLast, _framesLast;
        double _firstPicture = -1;
        float _report;

        void Awake()
        {
            if (!_making)
            {
                // the house's own TV: a screen like any other (it can be moved or removed without breaking anything)
                var host = GetComponentInParent<Together.Build.Placed>();
                var show = (host != null ? host.gameObject : gameObject).AddComponent<ScreenMirror>();
                show.idle = idle;
                show.AddSlot(GetComponent<MeshRenderer>(), 0);
                enabled = false;
                return;
            }
            All.Add(this);
            _r = GetComponent<MeshRenderer>();
            _original = _r.sharedMaterial;
            _tex = new Texture2D(Ffmpeg.Width, Ffmpeg.Height, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            _mat = new Material(shader);
            _mat.SetTexture("_BaseMap", _tex);
            _mat.SetColor("_BaseColor", Color.white);
            FitUVs();

            var holder = new GameObject("TV sound");
            holder.transform.SetParent(transform, false);
            _audio = holder.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_audio);
            _audio.spatialBlend = 1f;
            Falloff.Music(_audio);
            _audio.dopplerLevel = 0;
            _audio.playOnAwake = false;
            holder.AddComponent<Muffle>();      // walls and floors dampen it
            // the sound is the clip's own data (pulled as it plays), so it is placed and faded in 3D like any sound
            _audio.clip = AudioClip.Create("tv", Ffmpeg.Rate * 10, 2, Ffmpeg.Rate, true, ReadSound);
            _audio.loop = true;
        }

        void OnDestroy()
        {
            if (this != _engine) return;
            All.Remove(this);
            Stop();
        }

        /// <summary>The screen is a flat panel made in Blender without picture coordinates: lay the picture across it,
        /// facing the way the screen faces.</summary>
        void FitUVs()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            if (mf.sharedMesh.name.EndsWith("_screen") || !mf.sharedMesh.isReadable) return;      // already laid out when the game was built
            mf.sharedMesh = ScreenMesh(mf.sharedMesh, transform, _r.bounds, body);
        }

        /// <summary>A copy of the screen's mesh with the picture laid across it, the right way round for someone in
        /// front of it (the screen faces away from the TV's body). Used when the game is built.</summary>
        public static Mesh ScreenMesh(Mesh source, Transform transform, Bounds wb, Renderer body)
        {
            var mesh = Instantiate(source);
            mesh.name = source.name + "_screen";
            var v = mesh.vertices;
            // the screen faces along its thinnest side, away from the TV's body (or towards the room's middle)
            var s = wb.size;
            Vector3 n = s.x < s.z ? Vector3.right : Vector3.forward;
            var from = body != null ? body.bounds.center : wb.center - n;
            if (Vector3.Dot(wb.center - from, n) < 0) n = -n;
            var right = Vector3.Cross(Vector3.up, -n);       // a viewer in front looks along -n; this is their right
            float umin = float.MaxValue, umax = float.MinValue, vmin = float.MaxValue, vmax = float.MinValue;
            var w = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                w[i] = transform.TransformPoint(v[i]);
                float a = Vector3.Dot(w[i], right), b = w[i].y;
                umin = Mathf.Min(umin, a); umax = Mathf.Max(umax, a); vmin = Mathf.Min(vmin, b); vmax = Mathf.Max(vmax, b);
            }
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
                uv[i] = new Vector2((Vector3.Dot(w[i], right) - umin) / Mathf.Max(1e-4f, umax - umin), (w[i].y - vmin) / Mathf.Max(1e-4f, vmax - vmin));
            mesh.uv = uv;
            return mesh;
        }

        /// <summary>Flips the picture left to right (if it shows mirrored on this TV).</summary>
        public void Mirror(bool on) => _mat.SetTextureScale("_BaseMap", new Vector2(on ? -1 : 1, _mat.GetTextureScale("_BaseMap").y));

        /// <summary>Starts showing a new stream; feed its bytes with Feed.</summary>
        public void Begin()
        {
            Stop();
            if (!Ffmpeg.Available) { Debug.LogWarning("[TV] ffmpeg isn't with the game (Tools/ffmpeg)"); return; }
            _mat.SetTexture("_BaseMap", _tex);
            _mat.SetTextureScale("_BaseMap", new Vector2(1, -1));      // decoded pictures arrive top row first
            _mat.SetTextureOffset("_BaseMap", new Vector2(0, 1));
            _decoder = new StreamDecoder();
            _firstPicture = -1;
            _r.sharedMaterial = _mat;
            if (idle != null) idle.SetActive(false);
            _audio.Play();
        }

        public void Feed(byte[] data, int offset, int count) => _decoder?.Feed(data, offset, count);

        /// <summary>Shows another picture source on the screen (the YouTube player's browser). Null goes back to normal.</summary>
        public void ShowTexture(Texture tex, bool upsideDown)
        {
            if (tex == null)
            {
                _mat.SetTexture("_BaseMap", _tex);
                _mat.SetTextureScale("_BaseMap", new Vector2(1, -1));      // decoded pictures arrive top row first
                _mat.SetTextureOffset("_BaseMap", new Vector2(0, 1));
                if (_decoder == null) { _r.sharedMaterial = _original; if (idle != null) idle.SetActive(true); }
                return;
            }
            Stop();
            _mat.SetTexture("_BaseMap", tex);
            _mat.SetTextureScale("_BaseMap", new Vector2(1, upsideDown ? -1 : 1));
            _mat.SetTextureOffset("_BaseMap", new Vector2(0, upsideDown ? 1 : 0));
            _r.sharedMaterial = _mat;
            if (idle != null) idle.SetActive(false);
        }

        public void Stop()
        {
            _decoder?.Dispose();
            _decoder = null;
            if (_audio != null) _audio.Stop();
            if (_r != null) _r.sharedMaterial = _original;
            if (idle != null) idle.SetActive(true);
        }

        Muffle _muffle;
        /// <summary>How much the walls between the listener and this TV let through (1 = nothing in the way).</summary>
        public float MuffleGain
        {
            get
            {
                if (_muffle == null && _audio != null) _muffle = _audio.GetComponent<Muffle>();
                return _muffle != null ? _muffle.Gain : 1f;
            }
        }

        /// <summary>Where the sound is coming from: the screen that is showing the picture.</summary>
        public Vector3 SoundPosition => _audio != null ? _audio.transform.position : transform.position;

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("screens");
            if (this != _engine || _audio == null) return;
            var at = ScreenMirror.Chosen;
            if (at != null) _audio.transform.position = at.Centre;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("screens");
            if (_decoder == null) return;
            if (_muffle == null) _muffle = _audio.GetComponent<Muffle>();
            _audio.volume = Volume * UI.Settings.Volume * (_muffle != null ? _muffle.Gain : 1f);
            // show the picture the sound has reached; with no sound (a photo, a silent clip), follow the wall clock
            if (_firstPicture < 0 && _decoder.FramesIn > 0) _firstPicture = _decoder.Now;
            double due = _decoder.SamplesPlayed > 0 ? _decoder.SoundClock : (_firstPicture >= 0 && _decoder.Now - _firstPicture > 0.5 ? _decoder.Now - _firstPicture - 0.5 : -1);
            byte[] show = null;
            while (_decoder.Frames.TryPeek(out var f) && f.at <= due)
            {
                _decoder.Frames.TryDequeue(out f);
                show = f.frame;
            }
            // If the sound's clock falls behind the pictures (it does when the sound is too quiet or far for the computer to
            // bother playing), pictures used to pile up and be thrown away unseen: a frozen screen. Keep them moving.
            while (_decoder.Frames.Count > 16 && _decoder.Frames.TryDequeue(out var late)) show = late.frame;
            if (show != null)
            {
                _tex.LoadRawTextureData(show);
                _tex.Apply(false);
                _shown++;
            }
            if (Time.unscaledTime > _report)
            {
                _report = Time.unscaledTime + 5f;
                Debug.Log($"[TV] last 5 s: {_shown} pictures shown of {_decoder.FramesIn - _inLast} decoded ({Time.frameCount - _framesLast} game frames), sound played {_decoder.SamplesPlayed / (double)Ffmpeg.Rate:0.0} s in all, {_decoder.SoundDelay:0.00} s of sound waiting");
                _shown = 0;
                _inLast = _decoder.FramesIn;
                _framesLast = Time.frameCount;
            }
        }

        void ReadSound(float[] data)
        {
            var d = _decoder;
            if (d == null) { System.Array.Clear(data, 0, data.Length); return; }
            d.Read(data);
        }
    }
}
