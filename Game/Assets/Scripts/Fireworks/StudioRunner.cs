using System;
using System.IO;
using Newtonsoft.Json;
using Together.Fly;
using Together.Net;
using Together.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Fireworks
{
    /// <summary>What goes on when the studio is shut: the count until one's own show begins, its music in step with it, and the show that waits for midnight.</summary>
    public sealed class StudioRunner : MonoBehaviour
    {
        static StudioRunner _me; Look.Line _line; Canvas _canvas; SongPlayer _music; static bool _practice; static float _startedAt = -99; float _alpha, _look;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => GameScene.WhenIn(() => { if (_me != null) return; var g = new GameObject("Fireworks runner"); DontDestroyOnLoad(g); _me = g.AddComponent<StudioRunner>(); });

        /// <summary>I have just pressed Go (or Practice).</summary>
        public static void Started(bool practice) { _practice = practice; _startedAt = Time.unscaledTime; }
        static bool Mine { get { if (Display.Playing == null) return false; var net = NetGame.Instance; return Display.By == (net != null && net.InRoom ? net.MyId : 0); } }

        void Update()
        {
            Files.Tick(); if (NetGame.Headless) return; if (Time.unscaledTime > _look) { _look = Time.unscaledTime + 0.5f; Midnight(); } Count(); Sound();
        }

        // ------------------------------------------------------------------ the count, and a word at a practice

        void Count()
        {
            if (_begun && !_near && Studio.IsOpen && Mine && Display.Into > -20 && Display.Into < 0) { _near = true; Studio.Word("Your show begins in " + Mathf.CeilToInt(-Display.Into) + " seconds. Close this screen to see it."); }
            bool on = false; string main = null, under = null; if (Mine && !Studio.IsOpen) { float t = Display.Into - _from; if (t < 0) { on = true; main = (_practice ? "Practice begins in " : "Your show begins in ") + Kit.Clock(Mathf.Ceil(-t)); under = _practice ? "Only you see it. Use the box to come back." : "Night is coming for it. Look up!"; } else if (_practice && t < 6) { on = true; main = "Practice"; under = "Use the box to come back to it."; } }
            _alpha = Mathf.MoveTowards(_alpha, on ? 1 : 0, Time.unscaledDeltaTime * 2); if (_alpha <= 0) { _line?.Hide(); return; } if (_line == null) { var g = new GameObject("Count", typeof(RectTransform)); g.transform.SetParent(transform, false); _canvas = g.AddComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 60; var sc = g.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f; _line = new Look.Line(g.transform, "Count", new Vector2(0.5f, 1f), new Vector2(0, -120), 32, 23); }
            if (on) { if (_said != main) { _said = main; _saidUnder = under; } } _line.Say(_said, _saidUnder, false, _alpha);
        }
        string _said = "", _saidUnder = "";
        /// <summary>The second of the show at which it begins for me (a practice begins at the cursor).</summary>
        static float _from; public static void From(float s) => _from = s;

        // ------------------------------------------------------------------ music: for whoever started the show

        void Sound()
        {
            var s = Mine ? Display.Playing : null; if (s == null || string.IsNullOrEmpty(s.music)) { _music?.Follow(null, 0, 0); if (Display.Playing == null) { _from = 0; if (_music != null && !_music.On && _had) { _had = false; if (!Studio.IsOpen) Song.Forget(); } } return; }
            _music ??= new SongPlayer(gameObject); _had = true; var song = Song.Of(s.music); float t = Display.Into; _music.Follow(t >= _from ? song : null, t + s.musicFrom, s.musicLoud);
        }
        bool _had;

        // ------------------------------------------------------------------ midnight

        sealed class Waiting { public string show; public DateTime midnight; public float x, y, z, yaw; }
        static Waiting _wait; static bool _read; static string Note => Path.Combine(Library.Folder, "midnight.json");
        const float Early = 80f;

        static Waiting Wait { get { if (!_read) { _read = true; try { if (File.Exists(Note)) _wait = JsonConvert.DeserializeObject<Waiting>(File.ReadAllText(Note)); } catch (Exception e) { Debug.LogWarning("[Fireworks] midnight: " + e.Message); } } return _wait; } }
        /// <summary>Which show waits for midnight (its id), or null.</summary>
        public static string Armed => Wait?.show;
        /// <summary>For tests: another moment than the next midnight; and the note read again, as after the game was closed and opened.</summary>
        internal static DateTime? TestMidnight; internal static void TestAgain() { _read = false; _wait = null; _begun = _told = false; }
        /// <summary>Its show has begun. The note stays until the show is over, so that a game closed in the middle and opened again goes on with it.</summary>
        static bool _begun; static bool _told;
        public static void Arm(Show s, Vector3 from, float yaw) { _read = true; _begun = _told = false; _wait = new Waiting { show = s.id, midnight = TestMidnight ?? DateTime.Today.AddDays(1), x = from.x, y = from.y, z = from.z, yaw = yaw }; try { Directory.CreateDirectory(Library.Folder); File.WriteAllText(Note, JsonConvert.SerializeObject(_wait)); } catch (Exception e) { Debug.LogWarning("[Fireworks] midnight: " + e.Message); } }
        public static void Disarm() { _read = true; _begun = false; _wait = null; try { if (File.Exists(Note)) File.Delete(Note); } catch (Exception e) { Debug.LogWarning("[Fireworks] midnight: " + e.Message); } }
        /// <summary>Seconds until the waiting show begins. (One without a mark begins at midnight itself.)</summary>
        public static double Until { get { var w = Wait; var s = w != null ? Library.ShowOf(w.show) : null; return s == null ? -1 : (w.midnight - DateTime.Now).TotalSeconds - Mathf.Max(0, s.midnight); } }
        /// <summary>What waits, and when it begins, in plain words; null when nothing waits.</summary>
        public static string Waits { get { var w = Wait; var s = w != null ? Library.ShowOf(w.show) : null; return s == null || _begun ? null : $"\"{s.name}\" waits for midnight and begins at {Clock(w.midnight.AddSeconds(-Mathf.Max(0, s.midnight)))}"; } }
        internal static string Clock(DateTime t) => t.ToString("h:mm:ss tt", System.Globalization.CultureInfo.InvariantCulture);

        void Midnight()
        {
            var w = Wait; if (w == null || NetGame.Instance == null || Media.Radio.LocalPlayer() == null || LoadingScreen.Up) return; var s = Library.ShowOf(w.show); if (_begun) { if (Display.Playing == null || s == null || Display.Playing.id != s.id) Disarm(); return; }
            if (s == null || s.items.Count == 0) { if ((w.midnight - DateTime.Now).TotalSeconds < -60) { Disarm(); Toasts.Say("star", s == null ? "The show that was to begin at midnight isn't in your library any more." : $"\"{s.name}\" was to begin at midnight, but there is nothing in it.", "fireworks"); } return; }
            double until = Until; if (until < -s.Length) { Disarm(); Toasts.Say("star", $"\"{s.name}\" was to begin at midnight, but the game wasn't open then. You can still press Go.", "fireworks"); return; }
            if (s.midnight < 0 && !_told) { _told = true; Toasts.Say("star", $"\"{s.name}\" has no midnight mark now, so its beginning falls on midnight.", "fireworks"); } if (until > Early) return;
            if (Studio.IsOpen) Studio.Kept(s); Craft.Tick(); var from = new Vector3(w.x, w.y, w.z); until = Until; if (!Display.Go(s, from, w.yaw, Craft.Now + until)) { Disarm(); return; }
            _begun = true; _near = false; From(0); Started(false); Debug.Log($"[Fireworks] {s.name} begins in {until:0.0} s, so that its second {Mathf.Max(0, s.midnight):0.0} falls on midnight"); if (until > 1) Studio.Word("Your show begins in " + Kit.Clock(Mathf.Ceil((float)until)) + ". Close this screen to see it.");
        }
        static bool _near;
    }
}
