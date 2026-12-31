using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Together.Net;
using Together.Phone;
using Together.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>Choosing the photo for a frame: the photos on your phone as a wall of little pictures, or any picture file
    /// on this computer. Opens over the game when you press Use on a frame.</summary>
    public class FramePicker : MonoBehaviour
    {
        static FramePicker _open;
        /// <summary>Open, or shut by a key press this very moment (which isn't for the menu as well).</summary>
        public static bool IsOpen => InventoryMenu.IsOpen || Together.Ships.ShipScreen.IsOpen || Together.Fireworks.Studio.IsOpen || _open != null || Time.frameCount - _shut <= 1 || Together.Games.FightHud.Busy || Together.Ships.ShipOrders.IsOpen;
        static int _shut = -10;

        PhotoFrame _frame;
        int _slot;
        FirstPersonController _me;
        Font _font;
        Text _note;
        RectTransform _grid;
        readonly Queue<(string path, RawImage into)> _toLoad = new Queue<(string, RawImage)>();
        readonly List<Texture2D> _made = new List<Texture2D>();
        volatile string _picked;
        volatile bool _picking, _pickDone;

        static readonly Color Back = Look.Deep, Soft = Look.Tile, Hot = Look.Hot, Ink = Look.Bright;

        public static void Open(PhotoFrame frame, int slot)
        {
            if (_open != null || NetGame.Headless) return;
            var me = Together.Media.Radio.LocalPlayer();
            if (me == null) return;
            _open = new GameObject("Frame picker").AddComponent<FramePicker>();
            _open._frame = frame; _open._slot = slot; _open._me = me;
            _open.Make();
        }

        void Make()
        {
            _me.inputCaptured = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            _font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 95;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
            var shade = Img(transform, "Shade", new Color(Look.Shade.r, Look.Shade.g, Look.Shade.b, 0.45f), false);
            Stretch(shade.rectTransform, 0, 0, 0, 0);
            var panel = Img(transform, "Panel", Back, true).rectTransform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(1120, 780);

            var title = Txt(panel, _frame.Slots > 1 ? "A photo for this spot" : "A photo for this frame", 38, TextAnchor.MiddleLeft);
            Place(title.rectTransform, 40, 24, 700, 56);
            Btn(panel, "Close", Soft, Close, 1120 - 40 - 150, 28, 150, 50);
            Btn(panel, "Choose a file on this computer", Hot, FromComputer, 40, 100, 440, 60);
            if (_frame.Has(_slot)) Btn(panel, "Take the photo out", Soft, () => { _frame.Put(_slot, null); Close(); }, 500, 100, 300, 60);
            _note = Txt(panel, "", 24, TextAnchor.MiddleLeft);
            Place(_note.rectTransform, 40, 172, 1040, 40);

            var view = new GameObject("Photos", typeof(RectTransform)).GetComponent<RectTransform>();
            view.SetParent(panel, false);
            Stretch(view, 40, 32, 40, 222);
            view.gameObject.AddComponent<RectMask2D>();
            var catcher = view.gameObject.AddComponent<Image>(); catcher.color = new Color(0, 0, 0, 0.001f);      // (so the wheel scrolls between pictures too)
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.scrollSensitivity = 45; scroll.movementType = ScrollRect.MovementType.Clamped;
            _grid = new GameObject("Grid", typeof(RectTransform)).GetComponent<RectTransform>();
            _grid.SetParent(view, false);
            _grid.anchorMin = new Vector2(0, 1); _grid.anchorMax = new Vector2(1, 1); _grid.pivot = new Vector2(0.5f, 1);
            _grid.offsetMin = _grid.offsetMax = Vector2.zero;
            var g = _grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(196, 196); g.spacing = new Vector2(15, 15);
            _grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = _grid; scroll.viewport = view;

            var hub = PhoneHub.Instance;
            var photos = hub?.Data == null ? new List<string>() : hub.Data.S.gallery.Where(p => p.kind == "photo").OrderByDescending(p => p.time)
                .Select(p => hub.Data.MediaPath(p.file)).Where(p => p != null).Take(300).ToList();
            _note.text = photos.Count > 0 ? "Or one of the photos on your phone:" : "There are no photos on your phone yet. Any you take with its camera will be here.";
            foreach (var path in photos)
            {
                var cell = Img(_grid, "Photo", Look.Solid, false);
                string p = path;
                var b = cell.gameObject.AddComponent<Button>();
                var cols = b.colors; cols.highlightedColor = new Color(1f, 0.75f, 0.9f); cols.pressedColor = new Color(1f, 0.5f, 0.75f); b.colors = cols;
                b.onClick.AddListener(() => PutFile(p));
                var raw = new GameObject("Picture").AddComponent<RawImage>();
                raw.transform.SetParent(cell.transform, false);
                Stretch(raw.rectTransform, 5, 5, 5, 5);
                raw.raycastTarget = false; raw.enabled = false;
                _toLoad.Enqueue((p, raw));
            }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            if (_frame == null || _me == null) { Close(); return; }
            _me.inputCaptured = true;      // (kept while this is open, whatever else lets go of it)
            if (_pickDone)
            {
                _pickDone = _picking = false;
                string p = _picked; _picked = null;
                if (!string.IsNullOrEmpty(p)) { PutFile(p); return; }
                _note.text = "No file chosen.";
            }
            var kb = Keyboard.current;
            if (!_picking && kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            // one little picture a frame, so a long gallery opens at once
            if (_toLoad.Count > 0)
            {
                var (path, into) = _toLoad.Dequeue();
                try
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    if (t.LoadImage(File.ReadAllBytes(path)))
                    {
                        // its middle square, small
                        int side = Mathf.Min(t.width, t.height);
                        var rt = RenderTexture.GetTemporary(256, 256, 0);
                        Graphics.Blit(t, rt, new Vector2((float)side / t.width, (float)side / t.height), new Vector2((t.width - side) / 2f / t.width, (t.height - side) / 2f / t.height));
                        var prev = RenderTexture.active; RenderTexture.active = rt;
                        var small = new Texture2D(256, 256, TextureFormat.RGB24, false);
                        small.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); small.Apply();
                        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                        _made.Add(small);
                        into.texture = small; into.enabled = true;
                    }
                    Destroy(t);
                }
                catch (Exception e) { Debug.LogWarning("[Frames] a phone photo wouldn't open: " + e.Message); }
            }
        }

        // the computer's own "open" window, on its own thread: the game (and everyone's connection) carries on behind it
        void FromComputer()
        {
            if (_picking) return;
            _picking = true; _pickDone = false;
            _note.text = "Choose a picture in the window that opens (jpg or png).";
            FilePicker.Owner = !Platform.IsWindows ? IntPtr.Zero : FilePicker.GameWindow();
            string start = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            var th = new Thread(() =>
            {
                string got = null;
                try { got = Platform.PickFile("Choose a photo for the frame", "Pictures (jpg, png)\0*.jpg;*.jpeg;*.png\0\0", "public.image", start); }
                catch (Exception) { }
                _picked = got; _pickDone = true;
            }) { IsBackground = true };
            if (Platform.IsWindows) th.SetApartmentState(ApartmentState.STA);
            th.Start();
        }

        void PutFile(string path)
        {
            string said;
            try { said = _frame.Put(_slot, File.ReadAllBytes(path)); }
            catch (Exception e) { said = "That file wouldn't open: " + e.Message; }
            if (said == "it's in") Close();
            else _note.text = char.ToUpper(said[0]) + said.Substring(1) + ".";
        }

        void Close()
        {
            if (_open == this) _open = null;
            _shut = Time.frameCount;
            if (_me != null) { _me.inputCaptured = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_open == this) _open = null;
            foreach (var t in _made) if (t != null) Destroy(t);
        }

        // ------------------------------------------------------------------ pieces

        static void Place(RectTransform r, float x, float top, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -top); r.sizeDelta = new Vector2(w, h);
        }

        static void Stretch(RectTransform r, float left, float bottom, float right, float top)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
        }

        static Image Img(Transform parent, string name, Color c, bool rounded)
        {
            var i = new GameObject(name).AddComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = c;
            if (rounded) { i.sprite = MenuArt.Plate; i.type = Image.Type.Sliced; }
            return i;
        }

        Text Txt(Transform parent, string words, int size, TextAnchor anchor)
        {
            var t = new GameObject("Text").AddComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = _font; t.fontSize = size; t.color = Ink; t.alignment = anchor; t.text = words; t.raycastTarget = false;
            return t;
        }

        void Btn(Transform parent, string words, Color c, Action click, float x, float top, float w, float h)
        {
            var i = Img(parent, words, c, true);
            Place(i.rectTransform, x, top, w, h);
            var t = Txt(i.transform, words, 26, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, 0, 0, 0, 0);
            i.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
        }
    }
}
