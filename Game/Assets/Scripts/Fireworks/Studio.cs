using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Fireworks
{
    /// <summary>
    /// The fireworks studio: the screen that opens on a box. First page: the pile of pictures and one large Go. Second: the whole show on a line of
    /// time. Third: everything ever made. Drawing happens on a sheet over all of it (StudioDraw.cs). It keeps itself as one goes; the keys and the
    /// pointer are its own only while it is open.
    /// </summary>
    public sealed partial class Studio : MonoBehaviour
    {
        static Studio _open; static int _shut = -10;
        /// <summary>Open, or shut by a key this very moment (which isn't for the menu as well).</summary>
        public static bool IsOpen => _open != null || Time.frameCount - _shut <= 1;

        /// <summary>A box as the studio needs it: its placed thing's key, its name, where its fireworks come out and which way it faces.</summary>
        public struct Stand { public string key, name; public Vector3 at; public float yaw; }

        FirstPersonController _me; Stand _box; Show _show; bool _dirty; float _dirtyAt; RectTransform _root, _page; int _on; RawImage _back;
        readonly List<UnityEngine.Object> _own = new List<UnityEngine.Object>();

        public static void Open(Stand box)
        {
            if (_open != null || FramePicker.IsOpen || NetGame.Headless && !Look.Testing) return; var me = Media.Radio.LocalPlayer(); if (me == null) return;
            _open = new GameObject("Fireworks studio").AddComponent<Studio>(); _open._me = me; _open._box = box; try { _open.Make(); } catch (Exception e) { Debug.LogException(e); _open.Close(); }
        }
        /// <summary>On a placed box, whatever it is made of.</summary>
        public static void Open(Placed p, string name = null) { var b = p.GetComponent<FireBox>(); Open(new Stand { key = p.key, name = name ?? (string.IsNullOrEmpty(p.label) ? "Box 1" : p.label), at = b != null ? b.Position : Display.Mouth(p.transform), yaw = p.transform.eulerAngles.y }); }
        public static void Open(FireBox b) { if (b != null && b.Placed != null) Open(b.Placed); }
        public static void Shut() { if (_open != null) _open.Close(); }

        // ------------------------------------------------------------------ putting it together

        void Make()
        {
            _me.inputCaptured = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; Library.Changed += Kept;
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 96; var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(); }
            // a quiet night behind it all
            var night = new SkyPainter(640, 360, true); night.Paint(Array.Empty<Burst>(), 0); var nt = new Texture2D(640, 360, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; nt.SetPixels32(night.px); nt.Apply(); _own.Add(nt); _back = Kit.Rect(transform, "Night").gameObject.AddComponent<RawImage>(); _back.texture = nt; _back.color = new Color(1.25f, 1.05f, 1.25f, 1f); Kit.Fill(_back.rectTransform);
            _root = Kit.Rect(transform, "Root"); _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0.5f, 0.5f); _root.sizeDelta = new Vector2(1920, 1080);
            _show = Find(); Head(); _page = Kit.Box(_root, "Page", 0, 0, 1920, 1080); Top(); HintCard.Make(_root); Turn(_show.items.Count > 0 && Pics().Count == 0 ? 1 : 0);
        }

        /// <summary>The show this box was last in, or a new one that begins with it.</summary>
        Show Find()
        {
            var last = string.IsNullOrEmpty(_box.key) ? null : Library.ShowOf(PlayerPrefs.GetString(Pref, "")); if (last != null && last.boxes != null && last.items != null) return last; var had = Library.Shows.Where(s => s.boxes != null && s.items != null && s.boxes.Any(b => b.key == _box.key && !string.IsNullOrEmpty(b.key))).OrderByDescending(s => s.made).FirstOrDefault(); return had ?? Fresh();
        }
        /// <summary>Where the box notes which show it is in (FireBox reads the same).</summary>
        string Pref => "tg.fireworks.box." + _box.key;
        Show Fresh() => new Show { name = "My show", boxes = new List<BoxOf> { new BoxOf { key = _box.key ?? "", name = "Box 1" } } };
        void Load(Show s) { Save(); _show = s; _steps.Clear(); _ahead.Clear(); _chosen = null; _name.SetTextWithoutNotify(s.name); Whole(); }
        /// <summary>The box I opened, in this show (it is added when the show has never stood here).</summary>
        int Here { get { int i = _show.boxes.FindIndex(b => b.key == _box.key); return i < 0 ? 0 : i; } }

        InputField _name; Choice _tabs; RectTransform _headBar;
        void Head()
        {
            _headBar = Kit.Box(_root, "Head", 0, 0, 1920, 96); Kit.Plate(_headBar, "Bar", Kit.Panel, 24, 14, 1872, 74); var ic = Kit.Img(_headBar, "Icon", Kit.Gold, Icons.Of("spark")); Kit.Place(ic.rectTransform, 46, 30, 42, 42); Kit.Say(_headBar, "Fireworks", 34, 100, 14, 190, 74, Kit.Ink);
            _name = Kit.Field(_headBar, _show.name, "The show's name", 306, 24, 330, 54, 40, v => { if (v.Trim() != _show.name && v.Trim().Length > 0) Edit(() => _show.name = v.Trim()); });
            _tabs = Kit.Choose(_headBar, new[] { "Pictures", "The show", "Library" }, 0, 664, 22, 600, 58, i => Turn(i), new[] { "Draw, paste and pick the pictures that go up", "Everything on a line of time: pictures, rockets, music", "All the pictures and shows you have made" }, 25);
            Kit.Press(_headBar, "Calm and loud", "sliders", 1290, 24, 226, 54, Kit.Idle, Knobs, "Make fireworks dimmer and slower for you, and choose how loud they are", 23); _stop = Kit.Press(_headBar, "Stop", "stop", 1530, 24, 140, 54, Kit.Idle, () => { Display.Halt(true); Note("Nothing more goes up. What is up fades."); }, "End the show that is playing, softly", 23);
            Kit.Press(_headBar, "Close", "close", 1716, 24, 160, 54, Kit.Idle, Close, "Everything is kept as it is (Esc)", 23);
        }
        Tap _stop;

        void Turn(int i)
        {
            Popped(null); _on = i; _tabs.Set(i, false); foreach (var v in _views) if (v != null) v.Show(null); _views.Clear(); Kit.Empty(_page); _held = null; _cards.Clear(); _load.Clear(); _starry = null; if (i == 0) PilePage(); else if (i == 1) LinePage(); else LibraryPage(); Again();
        }
        readonly List<SkyView> _views = new List<SkyView>();
        /// <summary>Everything on the page drawn anew.</summary>
        void Whole() => Turn(_on);

        // ------------------------------------------------------------------ changing the show; back and forth; keeping it

        readonly List<string> _steps = new List<string>(), _ahead = new List<string>(); string _same; float _sameAt;
        /// <summary>A change to the show. same: changes with the same word shortly after each other are one step back.</summary>
        void Edit(Action what, string same = null)
        {
            if (same == null || same != _same || Time.unscaledTime - _sameAt > 1.2f) { _steps.Add(JsonConvert.SerializeObject(_show)); if (_steps.Count > 80) _steps.RemoveAt(0); } _same = same; _sameAt = Time.unscaledTime; _ahead.Clear(); what(); Touched();
        }
        void Touched() { _dirty = true; _dirtyAt = Time.unscaledTime; Again(); }
        void Back(List<string> from, List<string> to)
        {
            if (from.Count == 0) return; to.Add(JsonConvert.SerializeObject(_show)); var s = from[from.Count - 1]; from.RemoveAt(from.Count - 1); JsonConvert.PopulateObject(s, _show, new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace }); _same = null; _chosen = _chosen != null ? _show.items.Find(i => i.id == _chosen.id) : null; _name.SetTextWithoutNotify(_show.name); Touched(); Whole();
        }
        bool _again; float _againAt;
        /// <summary>The previews are to be worked out anew (shortly, once, however many changes come together).</summary>
        void Again() { _again = true; _againAt = Time.unscaledTime + 0.06f; }
        void Save() { if (!_dirty) return; _dirty = false; if (_show.items.Count == 0 && Library.ShowOf(_show.id) == null) return; try { Library.Keep(_show); if (!string.IsNullOrEmpty(_box.key) && _show.items.Count > 0) PlayerPrefs.SetString(Pref, _show.id); } catch (Exception e) { Debug.LogWarning("[Fireworks] keeping the show: " + e.Message); Note("The show could not be saved: " + e.Message); } }
        void Kept() { }
        /// <summary>A line at the bottom of the studio, if it is open.</summary>
        internal static void Word(string s) { if (_open != null) _open.Note(s); }
        /// <summary>If the studio is open on this show, what was changed last is kept now.</summary>
        internal static void Kept(Show s) { if (_open != null && _open._show == s) { _open._dirty = true; _open.Save(); } }

        // ------------------------------------------------------------------ pictures becoming frames

        static readonly float Rise = Kinds.Of("picture").rise; const float Opens = 1.6f;
        /// <summary>How wide a picture stands in the sky at its ordinary size, in meters: asked of the kind itself.</summary>
        static readonly float Across = Wide(); static float Wide() { var one = new Stars { at = new[] { new Vector2(1, 0) }, color = new[] { new Color32(255, 255, 255, 255) }, size = new[] { 1f } }; foreach (var s in Kinds.Make(new Item { kind = "picture", frame = "x", seed = 7 }, Vector3.zero, 0, one, null)) foreach (var b in s.bursts) if (b.faces && b.stars.Count > 0) return 2 * (b.stars[0].from.x + b.stars[0].way.x / b.stars[0].drag); return 164; }
        List<Item> Pics() => _show.items.Where(i => !string.IsNullOrEmpty(i.frame)).OrderBy(i => i.at).ToList();
        /// <summary>When a picture is lit so that it follows on the one before it.</summary>
        static float After(Item was, Item i, bool old = false) => Mathf.Max(0, was.at + (was.glide ? old ? Opens : Kinds.Glides : Rise + Opens) + was.hold + (i.glide ? 0f : 0.9f - Rise));
        static bool Laid(List<Item> p) { if (p.Count > 0 && p[0].at > 0.06f) return false; for (int i = 1; i < p.Count; i++) if (Mathf.Abs(p[i].at - After(p[i - 1], p[i])) > 0.06f && Mathf.Abs(p[i].at - After(p[i - 1], p[i], true)) > 0.06f) return false; return true;      // (old: as they were laid while a glide was shorter)
        }
        static void Lay(List<Item> p) { for (int i = 0; i < p.Count; i++) { if (i == 0) { p[0].at = 0; p[0].glide = false; } else p[i].at = After(p[i - 1], p[i]); } }
        /// <summary>The pictures in this order: one after the other if they were so before, else each takes the place in time of the one that was there.</summary>
        void Order(List<Item> p, bool laid) { if (laid) { Lay(p); return; } var at = p.Select(i => i.at).OrderBy(x => x).ToList(); for (int i = 0; i < p.Count; i++) p[i].at = at[i]; if (p.Count > 0) p[0].glide = false; }

        /// <summary>A frame goes on the pile, after the last one (or after the one given).</summary>
        Item AddPicture(Frame f, Item after = null)
        {
            Item it = null; Edit(() => { var p = Pics(); bool laid = Laid(p); it = new Item { kind = "picture", frame = f.id, hold = 3f, box = after != null ? after.box : Here }; int k = after != null ? p.IndexOf(after) + 1 : p.Count; if (!laid && p.Count > 0) { it.at = after != null ? After(after, it) : After(p[p.Count - 1], it); _show.items.Add(it); return; } p.Insert(k, it); _show.items.Add(it); Lay(p); }); _chosen = it; return it;
        }

        /// <summary>What a picture's stars are to be, from what is chosen for it.</summary>
        static ToStars.How HowOf(Frame f) => new ToStars.How { stars = f.stars, noBackground = f.noBackground, lightDark = f.lightDark, dark = (Color32)Kinds.Paint(f.dark, "#FFD696") };

        sealed class Turning { public Frame f; public CancellationTokenSource stop; public Task<Stars> work; public Action then; }
        readonly List<Turning> _turning = new List<Turning>(); readonly Dictionary<string, Sheet> _sheets = new Dictionary<string, Sheet>(); readonly List<string> _sheetOrder = new List<string>(); int _pending;

        /// <summary>The dots of a frame's picture (the last few are kept at hand).</summary>
        Sheet SheetOf(Frame f)
        {
            if (_sheets.TryGetValue(f.id, out var s)) return s; try { if (!File.Exists(f.Picture)) return null; var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!t.LoadImage(File.ReadAllBytes(f.Picture), false)) { Destroy(t); return null; } s = new Sheet { px = t.GetPixels32(), w = t.width, h = t.height }; Destroy(t); Hold(f, s); return s; } catch (Exception e) { Debug.LogWarning("[Fireworks] a picture would not open: " + e.Message); return null; }
        }
        void Hold(Frame f, Sheet s) { _sheets[f.id] = s; _sheetOrder.Remove(f.id); _sheetOrder.Add(f.id); if (_sheetOrder.Count > 5) { _sheets.Remove(_sheetOrder[0]); _sheetOrder.RemoveAt(0); } }

        /// <summary>A frame's stars worked out anew, on another thread; what was being worked out for it before is dropped.</summary>
        void Stars(Frame f, Action then = null)
        {
            var s = SheetOf(f); if (s == null) return; foreach (var t in _turning) if (t.f.id == f.id) t.stop.Cancel(); var c = new CancellationTokenSource(); var how = HowOf(f); _turning.Add(new Turning { f = f, stop = c, then = then, work = Task.Run(() => ToStars.Make(s.px, s.w, s.h, how, c.Token)) });
        }
        void Turned()
        {
            for (int i = 0; i < _turning.Count; i++)
            {
                var t = _turning[i]; if (!t.work.IsCompleted) continue; _turning.RemoveAt(i--); if (t.stop.IsCancellationRequested) continue; if (t.work.IsFaulted) { Debug.LogException(t.work.Exception); continue; } Library.Keep(t.f, null, t.work.Result); if (t.work.Result.Count == 0) Note("There is nothing in this picture that can glow yet. Draw something, or switch its ground on."); t.then?.Invoke(); Again();
            }
        }

        /// <summary>A sheet of 1024 dots made into a new frame: saved and turned to stars behind the scenes.</summary>
        void NewFrame(string name, Func<Color32[]> sheet, Action<Frame> then)
        {
            var f = new Frame { name = name }; _pending++; var how = HowOf(f); Task.Run(() =>
            {
                try { var px = sheet(); var png = Png(px); var stars = ToStars.Make(px, Drawing.N, Drawing.N, how); Files.Later(() => { if (this != null) _pending--; Library.Keep(f, png, stars); if (this == null) return; Hold(f, new Sheet { px = px, w = Drawing.N, h = Drawing.N }); if (stars.Count == 0) Note("There is nothing in this picture that can glow."); then(f); }); }
                catch (Exception e) { Debug.LogException(e); Files.Later(() => { if (this == null) return; _pending--; Note("That picture could not be used."); }); }
            });
        }
        public static byte[] Png(Color32[] px) { var b = new byte[px.Length * 4]; for (int i = 0, o = 0; i < px.Length; i++) { var c = px[i]; b[o++] = c.r; b[o++] = c.g; b[o++] = c.b; b[o++] = c.a; } return ImageConversion.EncodeArrayToPNG(b, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, Drawing.N, Drawing.N); }
        /// <summary>A picture laid whole on an empty sheet, as large as it fits.</summary>
        static Color32[] Fitted(Sheet s) { var d = new Drawing(); d.Put(s.px, s.w, s.h, new Vector2(Drawing.N / 2f, Drawing.N / 2f), Mathf.Min(Drawing.N / (float)s.w, Drawing.N / (float)s.h), 0, false, new Rect(0, 0, 1, 1)); return d.px; }

        string NextName(string word) { int n = 1; var names = new HashSet<string>(Library.Frames.Select(f => f.name)); while (names.Contains(word + " " + n)) n++; return word + " " + n; }

        /// <summary>A picture from somewhere: onto the pile, or, while drawing, onto the sheet.</summary>
        void Take(Sheet s, string name) { if (s == null) return; if (_pad != null) { Place(s); return; } Note("Turning it into stars..."); NewFrame(string.IsNullOrWhiteSpace(name) ? NextName("Picture") : name, () => Fitted(s), f => { AddPicture(f); if (_on == 0) Whole(); else Turn(0); Note("It is on the pile. Press Go whenever you like."); }); }
        void TakeBytes(byte[] b, string name) { var s = Pictures.Open(b, out string no); if (s == null) { Note(no); return; } Take(s, name); }

        void Paste() { if (!Clip.Can) { Note("Pasting pictures works on Windows. A file from this computer works everywhere."); return; } Clip.Read((file, open, no) => { if (this == null) return; if (no != null) { Note(no); return; } if (open != null) Take(open, null); else TakeBytes(file, null); }); }
        void FromComputer() => Files.Open("Choose a picture", Files.PictureKinds, "public.image", Environment.SpecialFolder.MyPictures, p =>
        {
            if (this == null) return; try { if (new FileInfo(p).Length > Pictures.MostBytes) { Note("That file is too large. Pictures up to 60 MB work."); return; } TakeBytes(File.ReadAllBytes(p), Short(Path.GetFileNameWithoutExtension(p), 30)); } catch (Exception e) { Note("That file would not open: " + e.Message); }
        });
        static string Short(string s, int most) => string.IsNullOrEmpty(s) || s.Length <= most ? s : s.Substring(0, most);
        void FromPhone()
        {
            var hub = Phone.PhoneHub.Instance; var l = hub?.Data == null ? new List<string>() : hub.Data.S.gallery.Where(p => p.kind == "photo").OrderByDescending(p => p.time).Select(p => hub.Data.MediaPath(p.file)).Where(p => p != null).Take(300).ToList();
            Wall("Photos on your phone", l.Count == 0 ? "There are no photos on your phone yet. Any you take with its camera will be here." : null, l.Select(p => (p, "")).ToList(), i => { try { TakeBytes(File.ReadAllBytes(l[i]), NextName("Photo")); } catch (Exception e) { Note("That photo would not open: " + e.Message); } });
        }
        void FromLibrary() { var l = Library.Frames.ToList(); Wall("Your pictures", l.Count == 0 ? "Nothing here yet. Everything you draw or bring in is kept here by itself." : null, l.Select(f => (f.Picture, f.name)).ToList(), i => { if (_pad != null) { var s = SheetOf(l[i]); if (s != null) Place(s); return; } AddPicture(l[i]); Whole(); }); }

        // ------------------------------------------------------------------ over the page: a question, a wall of pictures, a word at the bottom

        RectTransform _over; Action _overEsc; Image _note; Text _noteWords; float _noteTill; CanvasGroup _noteFade;
        void Top()
        {
            _over = Kit.Rect(_root, "Over"); Kit.Fill(_over); _note = Kit.Plate(_root, "Note", new Color(0.36f, 0.12f, 0.34f, 1f), 560, 1006, 800, 56); _noteWords = Kit.Say(_note.transform, "", 24, 20, 0, 760, 56, Kit.Ink, TextAnchor.MiddleCenter); _noteFade = _note.gameObject.AddComponent<CanvasGroup>(); _noteFade.alpha = 0; _noteFade.blocksRaycasts = false;
        }
        /// <summary>A line at the bottom, for a few seconds.</summary>
        void Note(string s) { if (_noteWords == null || string.IsNullOrEmpty(s)) return; _noteWords.text = s; float w = Mathf.Clamp(Kit.WideOf(s, 24) + 60, 300, 1500); Kit.Place(_note.rectTransform, 960 - w / 2, _pad != null ? 900 : _on == 1 ? 450 : 1006, w, 56); Kit.Place(_noteWords.rectTransform, 20, 0, w - 40, 56); _note.transform.SetAsLastSibling(); _noteTill = Time.unscaledTime + 4.5f + s.Length * 0.02f; }

        /// <summary>Whatever lies over the page goes; esc: what Esc does with the next one.</summary>
        void Popped(Action esc) { if (_over != null) Kit.Empty(_over); _overEsc = esc; }
        Image Pop(float w, float h, bool dim = true)
        {
            Popped(() => Popped(null)); if (dim) { var shade = Kit.Img(_over, "Shade", new Color(0.05f, 0.01f, 0.07f, 0.62f), null, true); Kit.Fill(shade.rectTransform); shade.rectTransform.offsetMin = new Vector2(-600, -400); shade.rectTransform.offsetMax = new Vector2(600, 400); shade.gameObject.AddComponent<Pull>().click = _ => _overEsc?.Invoke(); } _over.SetAsLastSibling(); if (_hintRoot == null) _hintRoot = _root.Find("Hint"); _hintRoot?.SetAsLastSibling(); return Kit.Plate(_over, "Card", new Color(0.29f, 0.10f, 0.29f, 1f), 960 - w / 2, 540 - h / 2, w, h, true);
        }
        Transform _hintRoot;
        void Ask(string question, string about, string yes, string no, Action then) { var c = Pop(720, 300); Kit.Say(c.transform, question, 32, 40, 30, 640, 60, Kit.Ink, TextAnchor.MiddleCenter); Kit.Say(c.transform, about, 23, 50, 96, 620, 80, Kit.Soft, TextAnchor.MiddleCenter); Kit.Press(c.transform, yes, null, 60, 200, 290, 68, Kit.Idle, () => { Popped(null); then(); }); Kit.Press(c.transform, no, null, 370, 200, 290, 68, Kit.Hot, () => Popped(null)); }

        void Knobs()
        {
            var c = Pop(660, 420); Kit.Say(c.transform, "How fireworks are for you", 32, 40, 26, 580, 50, Kit.Ink); Kit.Say(c.transform, "Only on this computer. Others have their own.", 22, 40, 74, 580, 34, Kit.Dim);
            Kit.Slider(c.transform, "Calmer", 0, 1, Sky.Calm, 40, 130, 580, v => Sky.Calm = v, v => v < 0.02f ? "as made" : Mathf.RoundToInt(v * 100) + "%", "Dimmer, and everything opens more slowly"); Kit.Slider(c.transform, "How loud", 0, 1, FireSounds.Loud, 40, 226, 580, v => FireSounds.Loud = v, v => v < 0.01f ? "silent" : Mathf.RoundToInt(v * 100) + "%", "The sounds of fireworks"); Kit.Press(c.transform, "Done", null, 440, 334, 180, 58, Kit.Hot, () => Popped(null));
        }

        readonly Queue<(RawImage into, string path)> _load = new Queue<(RawImage, string)>();
        /// <summary>A wall of pictures to choose one from.</summary>
        void Wall(string title, string empty, List<(string path, string name)> l, Action<int> chosen)
        {
            var c = Pop(1300, 880); Kit.Say(c.transform, title, 34, 40, 22, 900, 60, Kit.Ink); Kit.Press(c.transform, "Close", "close", 1110, 24, 150, 54, Kit.Idle, () => Popped(null)); if (empty != null) { Kit.Say(c.transform, empty, 26, 150, 330, 1000, 120, Kit.Soft, TextAnchor.MiddleCenter); return; }
            var r = Kit.Scroll(c.transform, 40, 100, 1230, 750); const float s = 232, gap = 12; for (int i = 0; i < l.Count; i++) { int k = i; float x = i % 5 * (s + gap), y = i / 5 * (s + gap); var b = Kit.Press(r.inside, null, null, x, y, s, s, Kit.Well, () => { Popped(null); chosen(k); }, string.IsNullOrEmpty(l[i].name) ? null : l[i].name); var pic = Kit.Pic(b.transform, "Picture", null, 8, 8, s - 16, s - 16); _load.Enqueue((pic, l[i].path)); }
            r.Tall(((l.Count + 4) / 5) * (s + gap));
        }
        /// <summary>One small picture a frame, so a long wall opens at once.</summary>
        void LoadOne()
        {
            while (_load.Count > 0)
            {
                var (into, path) = _load.Dequeue(); if (into == null || !into.isActiveAndEnabled) continue; if (_small.TryGetValue(path, out var had) && had != null) { into.texture = had; into.color = Color.white; continue; } if (!File.Exists(path)) continue; try { var t = Small(File.ReadAllBytes(path)); if (t != null) { _small[path] = t; _own.Add(t); into.texture = t; into.color = Color.white; } } catch (Exception e) { Debug.LogWarning("[Fireworks] a small picture: " + e.Message); } return;
            }
        }
        readonly Dictionary<string, Texture2D> _small = new Dictionary<string, Texture2D>();
        /// <summary>A square of 256 with the whole picture in it.</summary>
        static Texture2D Small(byte[] file)
        {
            if (!Pictures.Size(file, out int w, out int h, out bool native, out _) || !native || (long)w * h > Pictures.MostDots) return null; var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; if (!t.LoadImage(file)) { Destroy(t); return null; } int side = Mathf.Max(t.width, t.height); var px = t.GetPixels32(Mathf.Min(t.mipmapCount - 1, Mathf.Max(0, Mathf.FloorToInt(Mathf.Log(side / 256f, 2))))); int m = Mathf.Min(t.mipmapCount - 1, Mathf.Max(0, Mathf.FloorToInt(Mathf.Log(side / 256f, 2)))), mw = Mathf.Max(1, t.width >> m), mh = Mathf.Max(1, t.height >> m); Destroy(t);
            var o = new Color32[256 * 256]; float k = Mathf.Max(mw, mh) / 256f; for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) { int u = (int)((x + 0.5f - 128) * k + mw / 2f), v = (int)((y + 0.5f - 128) * k + mh / 2f); if (u >= 0 && v >= 0 && u < mw && v < mh) o[y * 256 + x] = px[v * mw + u]; }
            var s = new Texture2D(256, 256, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; s.SetPixels32(o); s.Apply(true, true); return s;
        }
        /// <summary>A frame's small picture onto this.</summary>
        void Thumb(RawImage into, Frame f) => _load.Enqueue((into, f.Picture));
        void Forget(Frame f) => _small.Remove(f.Picture);

        // ------------------------------------------------------------------ going

        (Vector3 at, float yaw)[] Stands() => Display.Stand(_show, _box.at, _box.yaw);
        void Go()
        {
            if (_pending > 0 || _turning.Count > 0) { _goSoon = true; Note("One moment: the last picture is still becoming stars."); return; }
            if (_show.items.Count == 0) { Note("Nothing to send up yet. Draw a picture or paste one first."); return; } if (_show.items.All(i => !string.IsNullOrEmpty(i.frame) && (Library.FrameOf(i.frame)?.Stars.Count ?? 0) == 0)) { Note("These pictures have nothing in them that glows yet."); return; }
            var here = FireBox.ByKey(_box.key); if (here != null && !here.Open(out var no)) { Note(no); return; } _dirty = true; Save(); if (!Display.Go(_show, _box.at, _box.yaw)) { Note("It would not start. Try once more."); return; } StudioRunner.From(0); StudioRunner.Started(false); Close();
        }
        bool _goSoon;

        // ------------------------------------------------------------------ every frame

        bool _typing;
        void Update()
        {
            if (_me == null) { Close(); return; } _me.inputCaptured = true; if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None; if (!Cursor.visible) Cursor.visible = true;
            Turned(); LoadOne(); if (_goSoon && _pending == 0 && _turning.Count == 0) { _goSoon = false; Go(); if (_open != this) return; }
            bool typing = Kit.Typing; var kb = Keyboard.current; if (kb != null && !Files.Asking) { Keys(kb, typing); if (_open != this) return; } _typing = typing;
            if (_dirty && Time.unscaledTime - _dirtyAt > 0.8f) Save(); _noteFade.alpha = Mathf.MoveTowards(_noteFade.alpha, Time.unscaledTime < _noteTill ? 1 : 0, Time.unscaledDeltaTime * 4); bool playing = Display.Playing != null; if (_stop.gameObject.activeSelf != playing) _stop.gameObject.SetActive(playing);
            if (_pad != null) DrawTick(); else if (_on == 0) PileTick(); else if (_on == 1) LineTick(); else LibraryTick();
        }
        void Keys(Keyboard kb, bool typing)
        {
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed, shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (kb.escapeKey.wasPressedThisFrame) { if (typing || _typing) { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); return; } if (_overEsc != null) _overEsc(); else if (_pad != null) DrawEsc(); else Close(); return; } if (typing || _overEsc != null) return;
            if (ctrl && kb.vKey.wasPressedThisFrame) { if (_pad == null && _on == 1 && PasteItems()) return; Paste(); return; } if (_pad != null) { DrawKeys(kb, ctrl, shift); return; }
            if (ctrl && kb.zKey.wasPressedThisFrame) { if (shift) Back(_ahead, _steps); else Back(_steps, _ahead); return; } if (ctrl && kb.yKey.wasPressedThisFrame) { Back(_ahead, _steps); return; } if (_on == 1) LineKeys(kb, ctrl, shift);
        }

        void Close()
        {
            if (_pad != null) try { DrawDone(); } catch (Exception e) { Debug.LogException(e); }
            try { Save(); } catch (Exception e) { Debug.LogException(e); } if (_open == this) _open = null; _shut = Time.frameCount; if (_me != null) { _me.inputCaptured = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } Destroy(gameObject);
        }
        void OnDestroy()
        {
            Library.Changed -= Kept; LineGone(); if (_open == this) { _open = null; if (_me != null) { _me.inputCaptured = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } } foreach (var t in _turning) t.stop.Cancel(); foreach (var o in _own) if (o != null) Destroy(o);
        }

        // ------------------------------------------------------------------ the first page: the pile

        sealed class Card { public Item item; public Frame f; public RectTransform r; public Image rim; public float x, v, up, uv; public bool over; public RawImage pic; }
        readonly List<Card> _cards = new List<Card>(); Item _chosen; SkyView _big, _starry; Card _held; float _grab; float _pileAt; RectTransform _strip; Text _length; float _loop; float _loopFor = 8; Text _bigSay;
        const float CardW = 190, StripW = 1470;

        void PilePage()
        {
            // where pictures come from
            var add = Kit.Plate(_page, "Add", Kit.Panel, 24, 104, 380, 650, true); Kit.Say(add.transform, "Add a picture", 28, 26, 14, 330, 50, Kit.Ink); float y = 72; void B(string w, string ic, Color c, Action a, string hint) { Kit.Press(add.transform, w, ic, 22, y, 336, 84, c, a, hint, 26); y += 96; }
            B("Draw one", "brush", Kit.Hot, () => Draw(null), "A night sheet and glowing paint"); if (Clip.Can) B("Paste one", "paste", Kit.Idle, Paste, "The picture you copied last, anywhere on this computer (Ctrl+V)"); B("From this computer", "folder", Kit.Idle, FromComputer, "Any picture file you have"); B("From my phone", "phone", Kit.Idle, FromPhone, "Photos you took in the game"); B("From my library", "stack", Kit.Idle, FromLibrary, "Pictures you used before"); if (Pics().Count > 0) B("Draw the next one", "onion", Kit.Idle, () => Draw(null, true), "A new drawing with the last picture faintly under it, for pictures that move");
            // the sky
            var sky = Kit.Plate(_page, "Sky", Kit.Well, 420, 104, 984, 650, true); var pic = Kit.Pic(sky.transform, "Stars", null, 10, 10, 964, 630); _big = SkyView.Make(pic, 740, 484, true); _views.Add(_big); _bigSay = Kit.Say(sky.transform, "", 27, 130, 250, 724, 160, Kit.Soft, TextAnchor.MiddleCenter);
            // the pile
            var shelf = Kit.Plate(_page, "Pile", Kit.Panel, 24, 770, 1530, 290, true); _strip = Kit.Box(shelf.transform, "Strip", 30, 14, StripW, 262); var pull = shelf.gameObject.AddComponent<Pull>(); pull.wheel = e => _pileAt = Mathf.Max(0, _pileAt - e.scrollDelta.y * 120); var pics = Pics(); if (_chosen == null || !pics.Contains(_chosen)) _chosen = pics.LastOrDefault();
            foreach (var i in pics) { var f = Library.FrameOf(i.frame); AddCard(i, f); } Rank(true); if (pics.Count == 0) Kit.Say(shelf.transform, "Your pictures lie here in a pile, the first to go up on the left. Drag them to change their order.", 26, 200, 60, 1130, 160, Kit.Soft, TextAnchor.MiddleCenter);
            // go
            var go = Kit.Press(_page, "Go", "rocket", 1572, 836, 324, 224, Kit.Hot, Go, "Night comes, and your show goes up for everybody here", 62); go.icon.rectTransform.sizeDelta = new Vector2(84, 84); Kit.Place(go.icon.rectTransform, 48, 70, 84, 84); Kit.Place(go.words.rectTransform, 150, 0, 160, 224); var lp = Kit.Plate(_page, "Length", Kit.Panel, 1572, 770, 324, 54); _length = Kit.Fit(Kit.Say(lp.transform, "", 23, 12, 0, 300, 54, Kit.Gold, TextAnchor.MiddleCenter)); Side();
        }

        void AddCard(Item i, Frame f)
        {
            var c = new Card { item = i, f = f }; c.r = Kit.Box(_strip, "Card", 0, 30, CardW, 226); c.rim = Kit.Plate(c.r, "Rim", Kit.Idle, 0, 0, CardW, 226, true); var well = Kit.Plate(c.r, "Well", Kit.Well, 7, 7, CardW - 14, CardW - 14); c.pic = Kit.Pic(well.transform, "Picture", null, 4, 4, CardW - 22, CardW - 22); if (f != null) Thumb(c.pic, f); Kit.Fit(Kit.Say(c.r, f != null ? f.name : "Missing", 21, 10, 190, CardW - 20, 32, Kit.Ink, TextAnchor.MiddleCenter));
            var p = c.rim.gameObject.AddComponent<Pull>(); p.hint = "Drag to change the order. Click twice to draw on it."; p.enter = _ => { c.over = true; Starry(c); }; p.exit = _ => c.over = false; p.click = e => { if (e.clickCount == 2) { Draw(i); return; } Pick(i); }; p.wheel = e => _pileAt = Mathf.Max(0, _pileAt - e.scrollDelta.y * 120);
            p.begin = e => { _held = c; RectTransformUtility.ScreenPointToLocalPointInRectangle(_strip, e.position, null, out var q); _grab = q.x - c.x; Pick(i); c.r.SetAsLastSibling(); }; p.drag = e => { if (_held != c || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_strip, e.position, null, out var q)) return; c.x = q.x - _grab; int from = _cards.IndexOf(c), to = Mathf.Clamp(Mathf.RoundToInt((c.x + _pileAt) / Step), 0, _cards.Count - 1); if (to != from) { _cards.RemoveAt(from); _cards.Insert(to, c); } };
            p.end = _ => { if (_held != c) return; _held = null; var want = _cards.Select(k => k.item).ToList(); var was = Pics(); if (!want.SequenceEqual(was)) { bool laid = Laid(was); Edit(() => Order(want, laid)); Side(); } Rank(false); }; _cards.Add(c);
        }
        float Step => _cards.Count < 2 ? CardW + 16 : Mathf.Clamp((StripW - CardW) / (_cards.Count - 1), 84, CardW + 16);
        void Rank(bool now) { for (int i = 0; i < _cards.Count; i++) { if (_cards[i] != _held) _cards[i].r.SetSiblingIndex(i); if (now) { _cards[i].x = i * Step - _pileAt; } } }

        /// <summary>The card under the pointer shows itself as stars.</summary>
        void Starry(Card c)
        {
            if (c.f == null) return; if (_starry == null) { var r = Kit.Pic(_strip, "As stars", null, 0, 0, CardW - 22, CardW - 22); _starry = SkyView.Make(r, 256, 256, false); _views.Add(_starry); } var t = (RectTransform)_starry.transform; t.SetParent(c.pic.transform, false); Kit.Fill(t); Still(_starry, c.f.Stars); _starryFor = c; _starry.image.color = new Color(1, 1, 1, 0);
        }
        Card _starryFor;
        /// <summary>A picture's stars as they hang, without moving.</summary>
        static void Still(SkyView v, Stars s)
        {
            var b = Kinds.Make(new Item { kind = "picture", frame = "x", hold = 6, seed = 7 }, Vector3.zero, 0, s, null).SelectMany(x => x.bursts).Where(x => x.faces).ToList(); Aim(v, 1f, 1.13f); v.Show(b); v.at = Rise + 5f;
        }
        /// <summary>Before a picture that hangs over a box at nought.</summary>
        static void Aim(SkyView v, float size, float room) { var top = new Vector3(0, Kinds.Of("picture").height, 0); v.painter.look = top; v.painter.eye = top + new Vector3(0, -40, -300); v.painter.open = Across * size * room / 302f; }

        void Pick(Item i) { if (_chosen == i) return; _chosen = i; _loop = 0; Again(); Side(); }

        RectTransform _side;
        /// <summary>What can be chosen for the picture in front.</summary>
        void Side()
        {
            if (_side != null) { _side.gameObject.SetActive(false); Destroy(_side.gameObject); } var p = Kit.Plate(_page, "Chosen", Kit.Panel, 1420, 104, 476, 650, true); _side = p.rectTransform; var i = _chosen; var f = i != null ? Library.FrameOf(i.frame) : null;
            if (f == null) { Kit.Say(p.transform, "Three steps", 30, 30, 20, 420, 50, Kit.Ink); string[] s = { "Draw a picture, or paste one.", "Add as many more as you like.", "Press Go and look up." }; for (int k = 0; k < 3; k++) { var n = Kit.Img(p.transform, "Step", Kit.Hot, Icons.Disc); Kit.Place(n.rectTransform, 30, 110 + k * 120, 60, 60); Kit.Say(n.transform, (k + 1).ToString(), 30, 0, 0, 60, 60, Kit.Ink, TextAnchor.MiddleCenter); Kit.Say(p.transform, s[k], 26, 112, 100 + k * 120, 334, 80, Kit.Soft); } return; }
            const float x = 24, w = 428; Kit.Field(p.transform, f.name, "Its name", x, 20, w, 54, 40, v => { if (v.Trim().Length == 0 || v.Trim() == f.name) return; f.name = v.Trim(); Library.Keep(f, null, null); Whole(); });
            Kit.Press(p.transform, "Edit", "pen", x, 86, 136, 58, Kit.Idle, () => Draw(i), "Draw on it, move it, cut it"); Kit.Press(p.transform, "Copy", "copy", x + 146, 86, 136, 58, Kit.Idle, () => Twin(i), "The same picture once more, to change a little"); Kit.Press(p.transform, "Out", "clear", x + 292, 86, 136, 58, Kit.Idle, () => Ask("Take \"" + f.name + "\" out of this show?", "It stays in your library.", "Take it out", "Keep it", () => TakeOff(i)), "Take it out of this show");
            Kit.Slider(p.transform, "How many stars", 200, 5000, f.stars, x, 160, w, null, v => Mathf.RoundToInt(v).ToString(), "More stars show finer things; fewer look airier", v => { f.stars = Mathf.RoundToInt(v); Library.Keep(f, null, null); Stars(f); }, 50); bool first = Pics().FirstOrDefault() == i;
            Kit.Switch(p.transform, "Leave out a plain background", f.noBackground, x, 240, w, 46, v => { f.noBackground = v; Library.Keep(f, null, null); Stars(f); }, "A white sheet or an even wall round what matters is not sent up");
            Kit.Say(p.transform, "Dark lines and parts", 22, x, 292, 260, 38, Kit.Soft); var dot = Kit.Press(p.transform, null, null, x + 366, 294, 62, 36, (Color)HowOf(f).dark, () => Colors("Dark parts glow in", f.dark, c => { f.dark = c; f.lightDark = true; Library.Keep(f, null, null); Stars(f); Side(); }), "The color they glow in"); dot.gameObject.SetActive(f.lightDark); Kit.Choose(p.transform, new[] { "Stay dark", "Glow" }, f.lightDark ? 1 : 0, x, 334, w, 52, k => { f.lightDark = k == 1; Library.Keep(f, null, null); Stars(f); dot.gameObject.SetActive(f.lightDark); }, new[] { "Dark lines become gaps between the stars", "Dark lines are drawn in stars of one color" });
            Kit.Say(p.transform, first ? "It comes with its own rocket" : "How it comes", 22, x, 394, w, 38, Kit.Soft); if (!first) Kit.Choose(p.transform, new[] { "Own rocket", "Glides over" }, i.glide ? 1 : 0, x, 434, w, 52, k => Edit(() => { var l = Pics(); bool laid = Laid(l); i.glide = k == 1; if (laid) Lay(l); }), new[] { "A rocket climbs and opens as this picture", "The stars of the picture before it glide into this one" }); else Kit.Say(p.transform, "The next ones can glide out of it.", 21, x, 434, w, 44, Kit.Dim);
            Kit.Slider(p.transform, "It hangs there for", 1, 12, i.hold, x, 494, w, v => Edit(() => { var l = Pics(); bool laid = Laid(l); i.hold = v; if (laid) Lay(l); }, "hold" + i.id), v => v.ToString("0.0") + " s", null, null, 0.5f); Kit.Slider(p.transform, "Size", 0.4f, 2.5f, i.size, x, 568, w, v => Edit(() => i.size = v, "size" + i.id), v => Mathf.RoundToInt(v * Across) + " m across", "How large it stands in the sky", null, 0.05f);
        }

        void Twin(Item i)
        {
            var f = Library.FrameOf(i.frame); if (f == null) return; try { var g = new Frame { name = Short(f.name, 32) + " copy", stars = f.stars, noBackground = f.noBackground, lightDark = f.lightDark, dark = f.dark }; Library.Keep(g, File.ReadAllBytes(f.Picture), f.Stars); var n = AddPicture(g, i); n.hold = i.hold; n.size = i.size; n.height = i.height; var l = Pics(); if (Laid(l)) Lay(l); Whole(); } catch (Exception e) { Note("It could not be copied: " + e.Message); }
        }
        void TakeOff(Item i) { Edit(() => { var l = Pics(); bool laid = Laid(l); int k = l.IndexOf(i); l.Remove(i); _show.items.Remove(i); if (laid) Lay(l); else if (l.Count > 0) l[0].glide = false; _chosen = l.Count > 0 ? l[Mathf.Clamp(k, 0, l.Count - 1)] : null; }); Whole(); }

        readonly Making _solo = new Making();
        void PileTick()
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime); float step = Step; _pileAt = Mathf.Clamp(_pileAt, 0, Mathf.Max(0, (_cards.Count - 1) * step + CardW - StripW)); int over = _held != null ? -1 : _cards.FindLastIndex(c => c.over);
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i]; float aim = i * step - _pileAt; if (step < CardW && over >= 0 && i > over) aim += Mathf.Min(CardW - step, 70); if (c != _held) c.x = Moving.Springs.To(c.x, aim, ref c.v, 4.5f, 0.85f, dt); c.up = Moving.Springs.To(c.up, c == _held ? 26 : i == over || c.item == _chosen ? 14 : 0, ref c.uv, 5f, 0.8f, dt); var at = new Vector2(c.x, -30 + c.up); if ((c.r.anchoredPosition - at).sqrMagnitude > 0.01f) c.r.anchoredPosition = at; var col = c.item == _chosen ? Kit.Hot : Kit.Idle; if (c.rim.color != col) c.rim.color = Color.Lerp(c.rim.color, col, 1 - Mathf.Exp(-dt * 14));
            }
            if (_starry != null && _starryFor != null) { var k = _starry.image.color; k.a = Mathf.MoveTowards(k.a, _starryFor.over && _held == null ? 1 : 0, dt * 3.5f); if (_starry.image.color.a != k.a) _starry.image.color = k; }
            if (_again && Time.unscaledTime > _againAt) { _again = false; Preview(); int n = Pics().Count; var len = _show.items.Count == 0 ? "Nothing yet" : $"{Counted(n, _show.items.Count - n)}, {Kit.Clock(_show.Length)} long"; _length.text = len; }
            if (_solo.Take()) { _big.Show(_solo.bursts); _loopFor = _solo.bursts.Count > 0 ? _solo.bursts.Max(b => b.start + SkyPainter.LifeOf(b)) + 0.8f : 1; _loop = Mathf.Min(_loop, _loopFor); }
            _loop += dt; if (_loop > _loopFor) _loop = _from; if (_big.Has) _big.at = _loop; string say = _chosen == null ? "This is your sky.\nDraw a picture or paste one, and see it here in stars." : _pending > 0 ? "Turning it into stars..." : ""; if (_bigSay.text != say) _bigSay.text = say;
        }
        static string Counted(int n, int more) => (n == 0 ? "" : n == 1 ? "1 picture" : n + " pictures") + (n > 0 && more > 0 ? " and " : "") + (more == 0 ? "" : n > 0 ? more + " more" : more == 1 ? "1 firework" : more + " fireworks");
        float _from;
        /// <summary>The chosen picture as it will be: opening, hanging, sinking, again and again; one that glides comes out of the one before it.</summary>
        void Preview()
        {
            var i = _chosen; if (i == null || Library.FrameOf(i.frame) == null) { _big.Show(null); return; } var s = new Show(); s.boxes[0].key = ""; var me = i.Copy(); me.box = 0; me.at = 0; me.height = 1; me.lean = 0; var was = i.glide ? Making.Before(_show, i) : null; if (was != null) { var b = was.Copy(); b.box = 0; b.at = 0; b.glide = false; b.hold = 1.2f; b.height = 1; b.lean = 0; me.at = Rise + Opens + 1.2f; s.items.Add(b); } else me.glide = false; me.id = i.id; s.items.Add(me); _from = Rise - 0.5f; if (_loop < _from) _loop = _from; Aim(_big, Mathf.Max(i.size, was?.size ?? 0), 1.22f); _solo.Ask(s, new[] { (Vector3.zero, 0f) });
        }
    }
}
