using System.Collections.Generic;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Phone
{
    /// <summary>
    /// The phone as a thing in the world. Press the phone key and it comes up in your right hand, in front of you: its
    /// screen is the phone's live web page, and the mouse becomes a finger on it (hold the right button, or Alt, to look
    /// around; you can still walk). Everyone else sees it in your hand too. It rings, buzzes and clicks.
    /// </summary>
    public class PhoneDevice : MonoBehaviour
    {
        public static PhoneDevice Local { get; private set; }
        public bool Up { get; private set; }
        public WebScreen Screen { get; private set; }

        const float W = 0.074f, H = 0.156f, D = 0.0082f, Radius = 0.0105f, Bevel = 0.0016f;
        public const int ScreenW = 720, ScreenH = 1520;

        Material _case, _glass, _screen;
        Transform _screenT;
        MeshRenderer _screenR;
        byte _owner = 255;            // 255: mine; else the player holding it
        AudioSource _audio, _buzz;
        bool _pressed;
        Vector2 _lastUv;
        float _upT;
        FirstPersonController _me;

        // ------------------------------------------------------------------ making one

        public static PhoneDevice Make(byte owner, string colour)
        {
            var go = new GameObject(owner == 255 ? "My phone" : "Phone of " + owner);
            var d = go.AddComponent<PhoneDevice>();
            d._owner = owner;
            d.Build(colour);
            return d;
        }

        void Build(string colour)
        {
            _case = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "phone case" };
            SetColour(colour);
            _case.SetFloat("_Smoothness", 0.62f);
            _case.SetFloat("_Metallic", 0.35f);
            _glass = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "phone glass" };
            _glass.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.025f));
            _glass.SetFloat("_Smoothness", 0.96f);
            _screen = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "phone screen" };
            _screen.SetColor("_BaseColor", _owner == 255 ? Color.white : new Color(0.25f, 0.35f, 0.6f));
            if (_screen.HasProperty("_Cull")) _screen.SetFloat("_Cull", 0f);      // seen from either side

            // the body: a rounded slab with softened edges
            var body = Part("Body", Slab(W, H, D, Radius, Bevel, 6), _case);
            // the glass over the front, a touch inside the edge, and the lit screen under it
            Part("Glass", Slab(W - 0.0018f, H - 0.0018f, 0.0006f, Radius - 0.0009f, 0.0003f, 6), _glass).transform.localPosition = new Vector3(0, 0, -D / 2f - 0.0001f);
            var scr = Part("Screen", Quad(W - 0.0052f, H - 0.0052f), _screen);
            scr.transform.localPosition = new Vector3(0, 0, -D / 2f - 0.0006f);
            _screenT = scr.transform;
            _screenR = scr.GetComponent<MeshRenderer>();
            // the camera bump on the back, top left (as seen from behind), with two lenses and a flash
            var bump = Part("Camera bump", Slab(0.030f, 0.030f, 0.0016f, 0.0065f, 0.0005f, 5), _case);
            bump.transform.localPosition = new Vector3(W / 2f - 0.019f, H / 2f - 0.019f, D / 2f + 0.0008f);
            var lensMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "lens" };
            lensMat.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.05f));
            lensMat.SetFloat("_Smoothness", 1f);
            lensMat.SetFloat("_Metallic", 0.6f);
            foreach (var at in new[] { new Vector2(-0.0065f, 0.0065f), new Vector2(-0.0065f, -0.0065f) })
            {
                var lens = Part("Lens", Disc(0.0042f, 0.0012f, 20), lensMat);
                lens.transform.localPosition = bump.transform.localPosition + new Vector3(at.x, at.y, 0.0009f);
            }
            var flashMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "flash" };
            flashMat.SetColor("_BaseColor", new Color(0.95f, 0.9f, 0.75f));
            var flash = Part("Flash", Disc(0.0016f, 0.0004f, 12), flashMat);
            flash.transform.localPosition = bump.transform.localPosition + new Vector3(0.0065f, 0.0065f, 0.0009f);
            // side buttons
            Part("Power", Slab(0.0012f, 0.016f, 0.0028f, 0.0005f, 0.0002f, 3), _case).transform.localPosition = new Vector3(W / 2f + 0.0004f, 0.024f, 0);
            Part("Volume", Slab(0.0012f, 0.026f, 0.0028f, 0.0005f, 0.0002f, 3), _case).transform.localPosition = new Vector3(-W / 2f - 0.0004f, 0.03f, 0);

            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PhoneCamera.PhoneLayer;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = _owner == 255 ? 0f : 1f;
            _audio.maxDistance = 12f;
            _buzz = gameObject.AddComponent<AudioSource>();
            _buzz.playOnAwake = false;
            _buzz.spatialBlend = _audio.spatialBlend;
        }

        GameObject Part(string name, Mesh m, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        public void SetColour(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex ?? "#1d2333", out var c)) c = new Color(0.11f, 0.14f, 0.2f);
            _case.SetColor("_BaseColor", c);
        }

        // ------------------------------------------------------------------ the local phone

        public static void EnsureLocal()
        {
            if (Local != null || NetGame.Headless) return;
            var hub = PhoneHub.Ensure();
            Local = Make(255, hub.Data != null ? hub.Data.S.settings.caseColour : "#1d2333");
            DontDestroyOnLoad(Local.gameObject);
            Local.gameObject.SetActive(false);
        }

        void Start() => _me = FindFirstObjectByType<FirstPersonController>();

        public void Raise(bool up)
        {
            if (up == Up) return;
            Up = up;
            gameObject.SetActive(up);
            FirstPersonController.PointerMode = up;
            Hands.PhonePose = up ? new Vector3(0.1f, 0.2f, 0.32f) : (Vector3?)null;
            var hub = PhoneHub.Instance;
            NetGame.Instance?.ShowPhone(up, hub?.Data?.S.settings.caseColour);
            if (up && Screen == null && hub != null)
            {
                Screen = WebScreen.Create("phone", ScreenW, ScreenH, hub.OsUrl, $"http://127.0.0.1:{hub.OsPort}/", $"http://127.0.0.1:{hub.SitesPort}/");
            }
            if (!up)
            {
                PhoneHub.KeyboardTaken = false;
                if (_me != null && _typingCaptured) { _me.inputCaptured = false; _typingCaptured = false; }
                Screen?.Listen(false);
                Screen?.Js("window.phoneLowered&&phoneLowered()");
            }
            else Screen?.Js("window.phoneRaised&&phoneRaised()");
            _upT = 0;
            Tone(up ? "unlock" : null);
        }

        bool _typingCaptured;

        static void HandleKey()
        {
            if (Local == null) return;
            if (Controls.Down("phone") && !PhoneHub.KeyboardTaken) Local.Raise(!Local.Up);
        }

        // a separate always-on updater for the key (the phone itself is inactive while down)
        class KeyWatcher : MonoBehaviour { void Update() { if (Local == null) EnsureLocal(); HandleKey(); } }
        public static void StartWatching()
        {
            if (NetGame.Headless || FindFirstObjectByType<KeyWatcher>() != null) return;
            var go = new GameObject("Phone key");
            DontDestroyOnLoad(go);
            go.AddComponent<KeyWatcher>();
        }

        void LateUpdate()
        {
            if (_owner != 255) { FollowHand(); return; }
            if (!Up) return;
            var cam = Camera.main;
            if (cam == null) return;
            // held in front, a little low and to the right, tipped back toward the eyes; it rises into place
            _upT = Mathf.MoveTowards(_upT, 1f, Time.unscaledDeltaTime * 4f);
            float ease = 1f - Mathf.Pow(1f - _upT, 3f);
            var ct = cam.transform;
            // close enough to read (about two thirds of the view), a touch below the middle
            var held = ct.position + ct.forward * 0.205f - ct.up * Mathf.Lerp(0.26f, 0.03f, ease) + ct.right * 0.008f;
            transform.position = held;
            transform.rotation = Quaternion.LookRotation(ct.forward, ct.up) * Quaternion.Euler(-4f, 0, 0);

            if (Screen != null && Screen.Texture != null && _screen.GetTexture("_BaseMap") != Screen.Texture)
            {
                _screen.SetTexture("_BaseMap", Screen.Texture);
                _screen.SetTextureScale("_BaseMap", new Vector2(1, -1));       // the browser's picture comes upside down
                _screen.SetTextureOffset("_BaseMap", new Vector2(0, 1));
            }
            Pointer(cam);
            Keys();
        }

        void Pointer(Camera cam)
        {
            if (Screen == null || FirstPersonController.PointerTurning) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(-_screenT.forward, _screenT.position);
            if (!plane.Raycast(ray, out float dist)) return;
            var local = _screenT.InverseTransformPoint(ray.GetPoint(dist));
            float sw = W - 0.0052f, sh = H - 0.0052f;
            // seen by the holder, the screen's left is -x and its top is +y (the page counts from its top left)
            var uv = new Vector2(0.5f + local.x / sw, 0.5f - local.y / sh);
            bool inside = uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;
            if (inside && (uv - _lastUv).sqrMagnitude > 1e-7f) { Screen.PointerMove(uv); _lastUv = uv; }
            if (inside && mouse.leftButton.wasPressedThisFrame) { Screen.PointerButton(uv, true); _pressed = true; }
            if (_pressed && mouse.leftButton.wasReleasedThisFrame) { Screen.PointerButton(uv, false); _pressed = false; }
            float wheel = mouse.scroll.ReadValue().y;
            if (inside && Mathf.Abs(wheel) > 0.01f) Screen.Scroll(uv, wheel);
            if (!inside && mouse.leftButton.wasPressedThisFrame) Screen.Js("document.activeElement&&document.activeElement.blur&&document.activeElement.blur()");
        }

        void Keys()
        {
            bool typing = Screen != null && Screen.InputFocused;
            PhoneHub.KeyboardTaken = typing;
            Screen?.Listen(typing);
            if (_me != null && typing != _typingCaptured) { _me.inputCaptured = typing; _typingCaptured = typing; }
            if (typing) Screen.PumpKeys();
        }

        // ------------------------------------------------------------------ other people's phones

        void FollowHand()
        {
            var net = NetGame.Instance;
            var body = net != null ? net.BodyOfPlayer(_owner) : null;
            var hand = body != null && body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand == null) { var t = net?.TransformOfPlayer(_owner); if (t != null) transform.position = t.position + t.forward * 0.35f + Vector3.up * 1.2f; return; }
            var eyes = body.EyesWorld;
            transform.position = hand.position + (eyes - hand.position).normalized * 0.05f + hand.up * 0.02f;
            transform.rotation = Quaternion.LookRotation(transform.position - eyes, Vector3.up);
        }

        static readonly Dictionary<byte, PhoneDevice> Others = new Dictionary<byte, PhoneDevice>();

        public static void OnShown(byte id, bool up, string colour)
        {
            if (Others.TryGetValue(id, out var d) && d != null)
            {
                if (!up) { Destroy(d.gameObject); Others.Remove(id); return; }
                d.SetColour(colour);
                return;
            }
            if (!up) return;
            Others[id] = Make(id, colour);
        }

        // ------------------------------------------------------------------ sounds

        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        public static void Tone(string what)
        {
            if (Local == null || Local._audio == null) return;
            var a = Local._audio;
            if (what == null) { a.Stop(); a.loop = false; return; }
            a.clip = Clip(what);
            a.loop = what == "ring" || what == "dialling";
            a.volume = what == "ring" ? 0.55f : 0.4f;
            if (what == "ring" && !Local.gameObject.activeSelf) a.spatialBlend = 0f;
            Local.gameObject.SetActive(Local.Up || a.loop);
            a.Play();
        }

        public static void Buzz()
        {
            if (Local == null) return;
            var hub = PhoneHub.Instance;
            if (hub != null && hub.Data.S.settings.doNotDisturb) return;
            bool was = Local.gameObject.activeSelf;
            Local.gameObject.SetActive(true);
            Local._buzz.clip = Clip("buzz");
            Local._buzz.volume = 0.5f;
            Local._buzz.Play();
            if (!was && !Local.Up) Local.Invoke(nameof(HideAgain), 1.2f);
        }

        void HideAgain() { if (!Up && !_audio.isPlaying) gameObject.SetActive(false); }

        static AudioClip Clip(string what)
        {
            string ring = PhoneHub.Instance != null ? PhoneHub.Instance.Data.S.settings.ringtone : "chime";
            string key = what == "ring" ? "ring:" + ring : what;
            if (Clips.TryGetValue(key, out var c)) return c;
            const int rate = 44100;
            float len; System.Func<float, float> f;
            switch (what)
            {
                case "ring": (len, f) = Ringtone(ring); break;
                case "dialling": len = 6f; f = t => (t % 6f) < 2f ? 0.18f * (Mathf.Sin(2 * Mathf.PI * 440 * t) + Mathf.Sin(2 * Mathf.PI * 480 * t)) * 0.5f : 0f; break;
                case "shutter": len = 0.18f; f = t => (Random.value * 2 - 1) * Mathf.Exp(-t * 40f) * 0.6f + Mathf.Sin(2 * Mathf.PI * 1800 * t) * Mathf.Exp(-t * 60f) * 0.2f; break;
                case "unlock": len = 0.12f; f = t => Mathf.Sin(2 * Mathf.PI * (900 + 600 * t / 0.12f) * t) * Mathf.Exp(-t * 25f) * 0.25f; break;
                case "sent": len = 0.25f; f = t => Mathf.Sin(2 * Mathf.PI * (700 + 900 * t / 0.25f) * t) * Mathf.Exp(-t * 14f) * 0.25f; break;
                default: len = 0.5f; f = t => Mathf.Sin(2 * Mathf.PI * 150 * t) * (Mathf.Sin(2 * Mathf.PI * 18 * t) > 0 ? 0.5f : 0.15f) * Mathf.Clamp01((0.5f - t) * 8f); break;   // buzz
            }
            var data = new float[Mathf.CeilToInt(len * rate)];
            for (int i = 0; i < data.Length; i++) data[i] = f(i / (float)rate);
            c = AudioClip.Create(key, data.Length, 1, rate, false);
            c.SetData(data, 0);
            Clips[key] = c;
            return c;
        }

        /// <summary>The ringtones: little tunes made from soft bell notes.</summary>
        public static readonly string[] Ringtones = { "chime", "marimba", "bloom", "retro", "lullaby" };

        static (float, System.Func<float, float>) Ringtone(string name)
        {
            float[] notes; float step; float tone;
            switch (name)
            {
                case "marimba": notes = new[] { 72f, 76, 79, 76, 72, 76, 79, 84 }; step = 0.16f; tone = 2.5f; break;
                case "bloom": notes = new[] { 64f, 67, 71, 74, 76, 74, 71, 67 }; step = 0.22f; tone = 1.6f; break;
                case "retro": notes = new[] { 76f, 76, 0, 76, 0, 72, 76, 79 }; step = 0.12f; tone = 0f; break;
                case "lullaby": notes = new[] { 67f, 64, 67, 64, 69, 67, 64, 60 }; step = 0.3f; tone = 1.2f; break;
                default: notes = new[] { 79f, 84, 88, 84, 79, 84, 88, 91 }; step = 0.18f; tone = 2f; break;
            }
            float len = notes.Length * step + 1.2f;
            return (len, t =>
            {
                int i = Mathf.FloorToInt(t / step);
                if (i >= notes.Length || notes[i] <= 0) return 0f;
                float nt = t - i * step;
                float hz = 440f * Mathf.Pow(2f, (notes[i] - 69f) / 12f);
                float env = Mathf.Exp(-nt * (tone > 0 ? 5f : 1f)) * Mathf.Clamp01(nt * 200f);
                float wave = tone > 0 ? Mathf.Sin(2 * Mathf.PI * hz * nt) + 0.3f * Mathf.Sin(2 * Mathf.PI * hz * tone * nt) * Mathf.Exp(-nt * 9f)
                                      : (Mathf.Sin(2 * Mathf.PI * hz * nt) > 0 ? 0.5f : -0.5f);
                return wave * env * 0.3f;
            });
        }

        // ------------------------------------------------------------------ geometry

        /// <summary>A rounded-corner slab (centred, facing ±z) with its edges softened by a small bevel.</summary>
        static Mesh Slab(float w, float h, float d, float r, float bevel, int seg)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f - 1e-4f);
            bevel = Mathf.Min(bevel, d * 0.45f, r * 0.9f);
            var ring = new List<Vector2>();
            var corners = new[] { new Vector2(w / 2 - r, h / 2 - r), new Vector2(-w / 2 + r, h / 2 - r), new Vector2(-w / 2 + r, -h / 2 + r), new Vector2(w / 2 - r, -h / 2 + r) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (c * 90f + 90f * i / seg) * Mathf.Deg2Rad;
                    ring.Add(corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            int n = ring.Count;
            // rings from back to front: back face edge (inset), back of the side, front of the side, front face edge (inset)
            float[] zs = { d / 2, d / 2 - bevel, -d / 2 + bevel, -d / 2 };
            float[] inset = { bevel, 0, 0, bevel };
            var v = new List<Vector3>(); var tris = new List<int>();
            for (int k = 0; k < 4; k++)
                foreach (var p in ring)
                {
                    var dir = p.normalized;
                    var q = p - Outward(p, w, h, r) * inset[k];
                    v.Add(new Vector3(q.x, q.y, zs[k]));
                }
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < n; i++)
                {
                    int a = k * n + i, b = k * n + (i + 1) % n, c = (k + 1) * n + i, e = (k + 1) * n + (i + 1) % n;
                    tris.AddRange(new[] { a, c, b, b, c, e });
                }
            // caps
            int back = v.Count; v.Add(new Vector3(0, 0, d / 2));
            int front = v.Count; v.Add(new Vector3(0, 0, -d / 2));
            for (int i = 0; i < n; i++)
            {
                tris.AddRange(new[] { back, i, (i + 1) % n });
                tris.AddRange(new[] { front, 3 * n + (i + 1) % n, 3 * n + i });
            }
            var m = new Mesh { name = "rounded slab" };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Vector2 Outward(Vector2 p, float w, float h, float r)
        {
            // the direction straight out of the rounded rectangle at p
            var c = new Vector2(Mathf.Clamp(p.x, -w / 2 + r, w / 2 - r), Mathf.Clamp(p.y, -h / 2 + r, h / 2 - r));
            var d = p - c;
            return d.sqrMagnitude < 1e-12f ? Vector2.zero : d.normalized;
        }

        static Mesh Quad(float w, float h)
        {
            var m = new Mesh { name = "screen" };
            m.vertices = new[] { new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, -h / 2, 0), new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0) };
            // seen from the holder (who looks along the phone's +z), +x is their right: the picture's left edge is at -x
            m.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        static Mesh Disc(float r, float d, int seg)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            v.Add(new Vector3(0, 0, d / 2));
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, d / 2));
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -d / 2));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = 1 + i * 2, b = 1 + ((i + 1) % seg) * 2;
                t.AddRange(new[] { 0, a, b });
                t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
            var m = new Mesh { name = "disc" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals();
            return m;
        }
    }
}
