using System;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// The loading screen: the menu's own backdrop with the name across it, a thin bar and one line saying what is being got
    /// ready, then a fade into the game. Up from Play until the house, the street, the whole island and everyone's bodies are
    /// in; again on coming into someone else's house (theirs comes over first) and on going back home from it. Never for small
    /// things. While nobody can see the world the island goes up in much bigger pieces (Town.SliceMs), so it stands sooner.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        public static LoadingScreen Instance { get; private set; }
        /// <summary>Up (or still fading away).</summary>
        public static bool Up => Instance != null && Instance._on;
        /// <summary>Nobody can see the world: the loading screen is over it, or the start menu with its backdrop is, or this is
        /// a companion's copy with no screen at all.</summary>
        public static bool WorldHidden => Covered || MainMenu.Instance != null && MainMenu.Instance.AtStart;
        /// <summary>The loading screen is over everything (or there is no screen): nothing on it needs to move smoothly either.</summary>
        public static bool Covered => Up && !Instance._fading || NetGame.Headless;
        /// <summary>For checking: the last time it was up, from first to last, in words.</summary>
        public static string LastTold { get; private set; }

        static readonly Color Ink = Look.Ink, Shade = Look.Shade;
        static readonly Color Track = Look.Row, Fill = Look.Edge;
        const float FadeTime = 0.7f, GiveUpOnPeople = 30f, GiveUpOnHouse = 25f;

        float _inAt = -1; Canvas _canvas; CanvasGroup _group; RawImage _backdrop; Text _title, _line; RectTransform _fill;
        bool _on, _fading; float _alpha, _since, _bar, _readySince = -1, _toldAt; string _why; bool _fromMenu;
        float _houseAt = -1, _islandAt = -1, _peopleAt = -1;
        FirstPersonController _me;

        /// <summary>Up it comes: "start" (Play), "join" (into someone else's house) or "home" (back to mine from theirs).</summary>
        public static void Begin(string why)
        {
            if (NetGame.Headless || Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-loading") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-fronttest") < 0) return;      // (nobody to see it)
            if (Instance == null) { var go = new GameObject("Loading screen"); DontDestroyOnLoad(go); Instance = go.AddComponent<LoadingScreen>(); Instance.Make(); }
            Instance.Show(why);
        }

        void Make()
        {
            var font = Resources.Load<Font>("Fredoka"); if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _canvas = new GameObject("Loading Canvas").AddComponent<Canvas>(); _canvas.transform.SetParent(transform, false);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 120;      // (over the menu, the chat and the toasts)
            var scaler = _canvas.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.6f;
            _group = _canvas.gameObject.AddComponent<CanvasGroup>(); _group.blocksRaycasts = true; _group.interactable = false;
            _backdrop = new GameObject("Backdrop").AddComponent<RawImage>(); _backdrop.transform.SetParent(_canvas.transform, false); _backdrop.texture = MenuArt.Pattern;
            var brt = _backdrop.rectTransform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
            Text Words(string s, int size, Vector2 anchor, Vector2 pivot, Vector2 at, Vector2 box, TextAnchor how)
            {
                var t = new GameObject("Text").AddComponent<Text>(); t.transform.SetParent(_canvas.transform, false); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = how; t.color = Ink; t.text = s; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.anchoredPosition = at; rt.sizeDelta = box;
                t.gameObject.AddComponent<Shadow>().effectColor = Shade; return t;
            }
            _title = Words("Together", 64, new Vector2(0, 1), new Vector2(0, 1), new Vector2(96, -70), new Vector2(900, 90), TextAnchor.MiddleLeft);      // (where the menu has it)
            // the bar: thin and rounded, low in the middle, the line of words just above it
            var track = new GameObject("Bar").AddComponent<Image>(); track.transform.SetParent(_canvas.transform, false); track.sprite = MenuArt.Plate; track.type = Image.Type.Sliced; track.color = Track; track.raycastTarget = false; track.pixelsPerUnitMultiplier = 3f;
            var trt = track.rectTransform; trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0); trt.pivot = new Vector2(0.5f, 0.5f); trt.anchoredPosition = new Vector2(0, 150); trt.sizeDelta = new Vector2(820, 12);
            var fill = new GameObject("Fill").AddComponent<Image>(); fill.transform.SetParent(track.transform, false); fill.sprite = MenuArt.Plate; fill.type = Image.Type.Sliced; fill.color = Fill; fill.raycastTarget = false; fill.pixelsPerUnitMultiplier = 3f;
            _fill = fill.rectTransform; _fill.anchorMin = new Vector2(0, 0); _fill.anchorMax = new Vector2(0, 1); _fill.pivot = new Vector2(0, 0.5f); _fill.anchoredPosition = Vector2.zero; _fill.sizeDelta = new Vector2(12, 0);
            _line = Words("", 30, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 176), new Vector2(1400, 44), TextAnchor.MiddleCenter);
            _canvas.gameObject.SetActive(false);
        }

        void Show(string why)
        {
            var net = NetGame.Instance; _why = why; _fromMenu = !GameScene.In; _on = true; _fading = false; _alpha = 1; _group.alpha = 1; _since = _toldAt = Time.unscaledTime; _bar = 0; _readySince = -1;
            _houseAt = _islandAt = _peopleAt = _inAt = -1;
            _canvas.gameObject.SetActive(true); Hold(true); Tick();
            StartupClock.Mark("the loading screen is up");
            Debug.Log($"[Loading] up ({why})");
        }

        /// <summary>Nobody walks or looks about behind it; the pointer is put away.</summary>
        void Hold(bool on)
        {
            if (_me == null) _me = FindFirstObjectByType<FirstPersonController>();
            if (_me != null) _me.inputCaptured = on;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }

        void Update() { using var tookHere = Hitches.Took("screens on top"); if (_on) Tick(); }

        void Tick()
        {
            var net = NetGame.Instance; float now = Time.unscaledTime, up = now - _since;
            // (from the start menu: the game's own scene first; the player in it stands still too)
            bool scene = GameScene.In && net != null; if (scene && _inAt < 0) { _inAt = up; if (!_fading) Hold(true); } if (scene && _me == null && !_fading) Hold(true); float inFor = scene ? up - _inAt : 0;
            if (_why == "join" && net != null && net.Refused != null) _why = "start";      // (no such room: my own house, then)
            _backdrop.uvRect = new Rect(now * 0.012f, now * 0.008f, 1920f / 512f, 1080f / 512f);      // (drifting as the menu's does)

            // the house (someone else's comes over first), the island, my body, everyone else's
            bool house = scene && !net.Going && (_why != "join" || !net.InRoom || net.HostsHouseIn || inFor > GiveUpOnHouse);
            if (house && _houseAt < 0) _houseAt = up;
            bool island = scene && (Together.Town.Town.Off || Together.Town.Town.Ready && Together.Town.Town.Progress >= 1f || inFor > 150f);      // (never held for ever)
            if (island && _islandAt < 0) _islandAt = up;
            bool things = scene && (Together.Items.UserItems.Loading == 0 || inFor > GiveUpOnPeople);      // (things in the house made from their files)
            bool mine = scene && !net.AvatarLoading;
            string coming = net != null ? net.Arriving() : null;
            if (coming == null) coming = Npc.LoadingName;
            bool people = mine && (coming == null || _islandAt >= 0 && up - _islandAt > GiveUpOnPeople);
            if (people && _peopleAt < 0 && house) _peopleAt = up;

            float scenePart = _fromMenu ? 0.12f : 0f, housePart = _why == "join" ? 0.15f : 0f, peoplePart = 0.15f, islandPart = 1f - scenePart - housePart - peoplePart;
            float want = scenePart * GameScene.Coming + (house ? housePart : housePart * Mathf.Clamp01(up / 6f)) + islandPart * (island ? 1f : Mathf.Clamp01(Together.Town.Town.Progress)) + (people ? peoplePart : mine ? peoplePart * 0.5f : 0f);
            _bar = Mathf.Max(_bar, Mathf.MoveTowards(_bar, want, Time.unscaledDeltaTime * (want >= 0.999f ? 2.5f : 0.9f)));
            _fill.sizeDelta = new Vector2(Mathf.Lerp(12f, 820f, _bar), 0);

            string host = net != null ? net.HostName : null;
            _line.text = !scene ? "Opening the front door" : !house && net.Going && _why != "join" ? "Opening your room" : !house ? (string.IsNullOrEmpty(host) ? "Coming into their house" : $"Coming into {host}'s house")
                : !island ? Together.Town.Town.Doing ?? "Building the island"
                : !things ? "Unpacking your things"
                : !mine ? "Getting you ready"
                : !people ? $"{coming} is arriving"
                : _why == "home" ? "Home again" : "Here we are";

            bool ready = house && island && things && people;
            if (!ready && now > _toldAt + 10f)
            {      // (in the log, for when it seems to take too long)
                _toldAt = now; Debug.Log($"[Loading] still getting ready after {up:0} s: {(house ? "the house is in" : $"their house: {net?.LayoutWords}")}; " +
                    $"the island {(island ? "stands" : $"{Together.Town.Town.Progress * 100:0}% ({Together.Town.Town.Doing})")}; {(mine ? "my body is in" : "my body is coming")}; {(coming != null ? coming + " is arriving" : "everyone else is in")}");
            }
            if (!ready) { _readySince = -1; return; }
            if (_readySince < 0) _readySince = now;
            if (!_fading && (now - _readySince > 0.35f && _bar > 0.995f || now - _readySince > 1.5f))
            {
                _fading = true; Hold(false); if (_fromMenu && net.Refused != null && MainMenu.Instance != null) MainMenu.Instance.CouldNot(GameScene.Asked == "join", net.Refused);
                LastTold = $"{_why}: up for {up:0.0} s (house {_houseAt:0.0} s, island {_islandAt:0.0} s, everyone {_peopleAt:0.0} s)";
                Debug.Log("[Loading] " + LastTold);
                var others = net != null ? net.Others.Where(o => o != null).ToList() : new System.Collections.Generic.List<RemotePlayer>();
                Debug.Log($"[Loading] then: the island {(Together.Town.Town.Ready ? "stands" : "DOES NOT STAND")} ({Together.Town.Town.Progress * 100:0}%), my body {(net != null && net.MyBody != null ? "in" : "NOT IN")}, " +
                    $"{others.Count(o => o.body != null)} of {others.Count} others with theirs ({string.Join(", ", others.Select(o => o.playerName))}), {Npc.Bodies.Count()} of the street's people with theirs; the street {Street.Fingerprint()}; the bar at {_bar * 100:0}%");
            }
            if (_fading)
            {
                _alpha = Mathf.MoveTowards(_alpha, 0, Time.unscaledDeltaTime / FadeTime); _group.alpha = Mathf.SmoothStep(0, 1, _alpha);
                if (_alpha <= 0) { _on = false; _canvas.gameObject.SetActive(false); }
            }
        }
    }
}
