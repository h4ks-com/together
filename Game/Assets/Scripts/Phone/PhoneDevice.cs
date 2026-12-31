using System.Collections.Generic;
using Together.Net;
using Together.Player;
using System.Linq;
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
            var scr = Part("Screen", Sheet(W - 0.0052f, H - 0.0052f, Radius - 0.0026f), _screen);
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
            // my own phone isn't drawn in the world for me: I read it from the big phone in the corner of the screen
            // (everyone else sees it in my hand, from their own copy of it)
            if (_owner == 255) foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) { r.enabled = false; foreach (var m in r.sharedMaterials) m.renderQueue = 2490; }      // (PhoneHand: in front of all that is solid)
            _audio = gameObject.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_audio);
            _audio.playOnAwake = false;
            _audio.spatialBlend = _owner == 255 ? 0f : 1f;
            _audio.maxDistance = 12f;
            _buzz = gameObject.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_buzz);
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
            Hands.PhonePose = up ? Together.Avatars.AvatarBody.PhoneLocal : (Vector3?)null;
            var hub = PhoneHub.Instance;
            NetGame.Instance?.ShowPhone(up, hub?.Data?.S.settings.caseColour);
            if (up && Screen == null && hub != null)
            {
                // the phone's own screens are the only page it shows; sites only ever open inside its boxed-in browser frame
                Screen = WebScreen.Create("phone", ScreenW, ScreenH, hub.OsUrl, $"http://127.0.0.1:{hub.OsPort}/os/");
            }
            if (!up)
            {
                PhoneHub.KeyboardTaken = false;
                WebScreen.PageSaysTyping("phone", false);
                if (_me != null && _typingCaptured) { _me.inputCaptured = false; _typingCaptured = false; }
                Screen?.Listen(false);
                Screen?.Js("window.phoneLowered&&phoneLowered()");
            }
            else Screen?.Js("window.phoneRaised&&phoneRaised()");
            _upT = 0;
            Tone(up ? "unlock" : null);
        }

        bool _typingCaptured;

        /// <summary>Whether this one of the phone's buttons raises or lowers it as things stand. In a paint fight a button
        /// it shares with the scores (Tab) is the scores'. While I type on the phone the letters go to the page, and only
        /// a button that types nothing (Tab) puts it away; while I type at a computer, none does.</summary>
        public static bool Counts(Controls.Bind b, bool typingOnPhone, bool keyboardTaken, bool fighting)
        {
            if (!b.IsSet) return false;
            if (keyboardTaken) return typingOnPhone && Controls.Wordless(b);
            return !(fighting && Controls.Get("scores").Any(o => o.Same(b)));
        }

        static bool PhoneKey()
        {
            bool taken = PhoneHub.KeyboardTaken, mine = taken && Local.Up && Local._typingCaptured;
            if (taken ? !mine || Together.Console.HasKeys || NetGame.ChatHasKeys : Controls.Suspended) return false;
            if (!taken && Controls.PressedByAction("phone")) return true;
            bool fighting = Together.Games.Fight.Fighting;
            foreach (var b in Controls.Get("phone"))
                if (Counts(b, mine, taken, fighting) && Controls.BindDown(b)) return true;
            return false;
        }

        static void HandleKey()
        {
            if (Local == null) return;
            if (PhoneKey())
            {
                // raised while a toast about the phone is up: the phone opens where that toast points
                if (!Local.Up && Together.UI.Toasts.TakePhone(out var at) && at != null) PhoneHub.Instance?.OpenAt(at);
                Local.Raise(!Local.Up);
            }
        }

        // a separate always-on updater for the key (the phone itself is inactive while down)
        class KeyWatcher : MonoBehaviour
        {
            // test: -tg-phoneup takes the phone out by itself after ten seconds (to see its browser come up)
            static readonly bool TestUp = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-phoneup") >= 0;
            bool _tested;
            void Update()
            {
                using var tookHere = Hitches.Took("phone");
                if (Local == null) EnsureLocal();
                HandleKey(); if (NetGame.Instance != null) PhoneHand.Ready(NetGame.Instance.MyBody);
                // told once, a little after the game is up, when an older game's controls were changed for the phone's Tab
                if (Controls.News != null && NetGame.Instance != null && Time.timeSinceLevelLoad > 6f)
                {
                    Together.UI.Toasts.Tell("phone", "Tab opens and closes the phone now", Controls.News, "controls.tab", 16f);
                    Controls.News = null;
                }
                if (TestUp && !_tested && Local != null && Time.realtimeSinceStartup > 10f) { _tested = true; Local.Raise(true); }
            }
        }
        public static void StartWatching()
        {
            if (NetGame.Headless || FindFirstObjectByType<KeyWatcher>() != null) return;
            var go = new GameObject("Phone key");
            DontDestroyOnLoad(go);
            go.AddComponent<KeyWatcher>();
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("phone");
            if (_owner != 255) { FollowHand(); return; }
            if (!Up) { if (_ui != null && _ui.activeSelf) _ui.SetActive(false); return; }
            var cam = Camera.main;
            if (cam == null) return;
            // held in front, a little low and to the right, tipped back toward the eyes; it rises into place
            _upT = Mathf.MoveTowards(_upT, 1f, Time.unscaledDeltaTime * 4f);
            float ease = 1f - Mathf.Pow(1f - _upT, 3f);
            var ct = cam.transform;
            // where the hand holds it: in front of my own eyes (not the camera's, which sits behind me in the view from
            // behind), at chest height and arm's length; its cameras take pictures from here. Held the way I look, which
            // is the camera's way only through my own eyes: with the camera swung round me while my body is held (in a
            // seat, or the autopilot flying me) it stays before my face, it does not go out to where the camera points
            var body = NetGame.Instance != null ? NetGame.Instance.MyBody : null;
            var holder = Media.Radio.LocalPlayer();
            var look = holder != null ? holder.LookFrame : ct.rotation;
            var eyes = body != null ? body.EyesWorld : holder != null ? holder.HeadPoint : ct.position;
            _easeNow = ease; bool hand = InMyHand(body, holder, cam); if (body != null) body.rightHand.phone = hand ? Before : null;
            if (hand) { var (at, rot, size) = Before().Value; transform.SetPositionAndRotation(at, rot); transform.localScale = Vector3.one * size; }
            else { transform.position = eyes + look * new Vector3(0.02f, -0.13f, 0.4f); transform.rotation = look * Quaternion.Euler(-4f, 0, 0); transform.localScale = Vector3.one; }
            Seen(hand); if (!hand) { _hand.Hide(); _handAt = 0; } else if (!_hand.Right(body) && Time.unscaledTime >= _handAt) { _handAt = Time.unscaledTime + 0.5f; PhoneHand.Ready(body, !_hand.On); if (body.grip != null) _hand.Show(this, body, _screenT, cam); }
            if (hand) { if (_ui != null && _ui.activeSelf) _ui.SetActive(false); } else Overlay(ease);
            Pointer(hand ? cam : null);
            Keys();
        }

        // ------------------------------------------------------------------ through my own eyes: the phone itself, in my hand

        float _easeNow; bool _seen; PhoneSettles _settler; readonly PhoneHand _hand = new PhoneHand(); float _handAt;
        /// <summary>Seen through my own eyes, the phone is the thing in my hand; from behind (or with the hand busy, or a selfie being taken with it) it is the big one in the corner.</summary>
        bool InMyHand(Together.Avatars.AvatarBody body, FirstPersonController me, Camera cam)
            => body != null && me != null && !me.ThirdPerson && !me.Cine && !me.aiDriven && !Together.Fly.Drone.Full && Hands.PhoneHeld && !body.photoHand.HasValue && body.Animator != null && body.Animator.isHuman && body.PhoneSize > 0.4f;      // (a body as small as a doll: its phone would be nearer than an eye can see)
        /// <summary>How much of the height of my view the phone fills.</summary>
        const float Fills = 0.86f;
        /// <summary>Where it is held: low on the right of my view and as near as makes it that big, facing my eyes; it rises into place.</summary>
        (Vector3 at, Quaternion rot, float size)? Before()
        {
            var cam = Camera.main; if (cam == null) return null; var b = NetGame.Instance != null ? NetGame.Instance.MyBody : null; return BeforeEyes(cam, b != null ? b.PhoneSize : 1f, _easeNow, b != null ? b.EyesSoon(cam.transform) : cam.transform.position);
        }
        public static (Vector3 at, Quaternion rot, float size) BeforeEyes(Camera cam, float size, float ease, Vector3? from = null)
        {
            var ct = cam.transform; float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), d = H * size / (Fills * 2f * tan);
            float high = d * tan, wide = high * cam.aspect, x = wide - (W / 2f + 0.012f) * size - high * 0.07f, y = -high * (1f - Fills) * 0.35f - (1f - ease) * high * 2f;
            return ((from ?? ct.position) + ct.rotation * new Vector3(x, y, d + D * 0.5f * size), ct.rotation, size);
        }
        /// <summary>Once my body has put my eyes where they are this frame, the phone goes exactly before them.</summary>
        internal void Settle()
        {
            if (!_seen || Camera.main == null) return; var b = NetGame.Instance != null ? NetGame.Instance.MyBody : null; var (at, rot, _) = BeforeEyes(Camera.main, b != null ? b.PhoneSize : 1f, _easeNow); transform.SetPositionAndRotation(at, rot); _hand.Place(Camera.main.transform.position, at, rot, transform.localScale.x);
        }
        void Seen(bool on)
        {
            if (on && _settler == null) { _settler = gameObject.AddComponent<PhoneSettles>(); _settler.phone = this; } if (on != _seen) { _seen = on; foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) { r.enabled = on; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } }
            if (on && Screen != null && Screen.Texture != null && _screen.GetTexture("_BaseMap") != Screen.Texture) { _screen.SetTexture("_BaseMap", Screen.Texture); _screen.SetTextureScale("_BaseMap", new Vector2(1, -1)); _screen.SetTextureOffset("_BaseMap", new Vector2(0, 1)); }      // (the browser's picture comes upside down)
        }
        /// <summary>For a test: is it the phone in my hand that shows?</summary>
        public bool InHandForTest => _seen;

        // ------------------------------------------------------------------ the big phone in the corner of my screen

        GameObject _ui;
        RectTransform _uiCase, _uiScreen;
        UnityEngine.UI.Image _uiCaseImg;
        UnityEngine.UI.RawImage _uiPicture;
        static Sprite _round;

        /// <summary>A white rounded square, 9-sliced so its corners stay round at any size.</summary>
        static Sprite Round()
        {
            if (_round != null) return _round;
            const int n = 128, r = 56;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(r - d + 0.5f) * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            _round = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return _round;
        }

        static UnityEngine.UI.Image Rounded(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = Round(); img.type = UnityEngine.UI.Image.Type.Sliced; img.color = c;
            img.raycastTarget = false;
            return img;
        }

        void MakeOverlay()
        {
            _ui = new GameObject("My phone on screen");
            DontDestroyOnLoad(_ui);
            var canvas = _ui.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = _ui.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            // the case (in the case colour), a thin dark bezel inside it, and the screen, its corners rounded by a mask
            _uiCaseImg = Rounded(_ui.transform, "Case", _case.GetColor("_BaseColor"));
            _uiCase = _uiCaseImg.rectTransform;
            _uiCase.anchorMin = _uiCase.anchorMax = _uiCase.pivot = new Vector2(1, 0);
            var shadow = _uiCaseImg.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.45f); shadow.effectDistance = new Vector2(-6, -6);
            var bezel = Rounded(_uiCase, "Bezel", new Color(0.02f, 0.02f, 0.03f));
            var mask = Rounded(bezel.rectTransform, "Screen", Color.white);
            mask.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            _uiScreen = mask.rectTransform;
            var pic = new GameObject("Picture", typeof(RectTransform));
            pic.transform.SetParent(_uiScreen, false);
            _uiPicture = pic.AddComponent<UnityEngine.UI.RawImage>();
            _uiPicture.raycastTarget = false;
            _uiPicture.uvRect = new Rect(0, 1, 1, -1);         // the browser's picture comes upside down
            var prt = _uiPicture.rectTransform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = prt.offsetMax = Vector2.zero;
        }

        void Overlay(float ease)
        {
            if (_ui == null) MakeOverlay();
            if (!_ui.activeSelf) _ui.SetActive(true);
            // nearly the full height of the screen, in the bottom-right corner, sliding up into place
            float sh = UnityEngine.Screen.height;
            float margin = sh * 0.025f;
            float caseH = sh - margin * 2f;
            float rim = caseH * 0.006f, bezel = caseH * 0.012f;
            float screenH = caseH - 2f * (rim + bezel), screenW = screenH * ScreenW / ScreenH;
            float caseW = screenW + 2f * (rim + bezel);
            float radius = caseH * 0.06f;
            _uiCase.sizeDelta = new Vector2(caseW, caseH);
            _uiCase.anchoredPosition = new Vector2(-margin * 1.6f, Mathf.Lerp(-caseH, margin, ease));
            _uiCaseImg.pixelsPerUnitMultiplier = 56f / radius;
            _uiCaseImg.color = _case.GetColor("_BaseColor");
            var b = (RectTransform)_uiCase.GetChild(0);
            b.anchorMin = Vector2.zero; b.anchorMax = Vector2.one; b.offsetMin = new Vector2(rim, rim); b.offsetMax = new Vector2(-rim, -rim);
            b.GetComponent<UnityEngine.UI.Image>().pixelsPerUnitMultiplier = 56f / (radius - rim);
            _uiScreen.anchorMin = Vector2.zero; _uiScreen.anchorMax = Vector2.one; _uiScreen.offsetMin = new Vector2(bezel, bezel); _uiScreen.offsetMax = new Vector2(-bezel, -bezel);
            _uiScreen.GetComponent<UnityEngine.UI.Image>().pixelsPerUnitMultiplier = 56f / Mathf.Max(1f, radius - rim - bezel);
            if (Screen != null && Screen.Texture != null && _uiPicture.texture != Screen.Texture) _uiPicture.texture = Screen.Texture;
        }

        void OnDisable() { if (_ui != null) _ui.SetActive(false); if (_owner == 255) { var b = NetGame.Instance != null ? NetGame.Instance.MyBody : null; if (b != null) b.rightHand.phone = null; _hand.Hide(); _handAt = 0; } }

        void Pointer(Camera held)
        {
            if (Screen == null || held == null && _uiScreen == null || FirstPersonController.PointerTurning) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 uv;      // (the page counts from its top left)
            if (held != null)
            {
                var ray = held.ScreenPointToRay(mouse.position.ReadValue()); var glass = _hand.Glass != null ? _hand.Glass : _screenT; if (!new Plane(glass.forward, glass.position).Raycast(ray, out float far)) return;
                var p = glass.InverseTransformPoint(ray.GetPoint(far)); uv = new Vector2(p.x / (W - 0.0052f) + 0.5f, 0.5f - p.y / (H - 0.0052f));
            }
            else
            {
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_uiScreen, mouse.position.ReadValue(), null, out var lp)) return;
                var rect = _uiScreen.rect; uv = new Vector2((lp.x - rect.xMin) / rect.width, 1f - (lp.y - rect.yMin) / rect.height);
            }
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

        /// <summary>The same with round corners (as the case has).</summary>
        static Mesh Sheet(float w, float h, float r)
        {
            var v = new List<Vector3> { Vector3.zero }; var t = new List<int>(); const int seg = 8;
            for (int c = 0; c < 4; c++) { float cx = (c == 0 || c == 3 ? 1 : -1) * (w / 2 - r), cy = (c < 2 ? 1 : -1) * (h / 2 - r); for (int i = 0; i <= seg; i++) { float a = (c + i / (float)seg) * Mathf.PI / 2; v.Add(new Vector3(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, 0)); } }
            for (int i = 1; i < v.Count; i++) { t.Add(0); t.Add(i + 1 < v.Count ? i + 1 : 1); t.Add(i); }
            var m = new Mesh { name = "screen" }; m.SetVertices(v); var uv = new List<Vector2>(); foreach (var p in v) uv.Add(new Vector2(p.x / w + 0.5f, p.y / h + 0.5f)); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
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

    /// <summary>After the body has moved my view to where its eyes are (10000 and later), and before anything is drawn.</summary>
    [DefaultExecutionOrder(12500)]
    public class PhoneSettles : MonoBehaviour { internal PhoneDevice phone; void LateUpdate() { if (phone != null) phone.Settle(); } }
}
