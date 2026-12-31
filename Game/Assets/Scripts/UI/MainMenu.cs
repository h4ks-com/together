using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Together.Avatars;
using Together.Net;
using Together.Player;
using Together.Talk;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>When things are ready, in seconds since the game started (in the log as [Startup]), to see where a slow
    /// start goes.</summary>
    public static class StartupClock
    {
        static readonly System.Collections.Generic.HashSet<string> _said = new System.Collections.Generic.HashSet<string>();
        public static void Mark(string what) { if (_said.Add(what)) Debug.Log($"[Startup] {Time.realtimeSinceStartup:0.0} s: {what}"); }
    }

    /// <summary>
    /// The menu: a column of rounded rows on a hearts-and-stars backdrop, with your avatar turning beside it. It opens
    /// when the game starts, and on Esc during play (then the room carries on behind a tint). Values sit right-aligned
    /// in their rows and are changed in place: click or Enter to edit or toggle, left and right to step through choices.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public static MainMenu Instance { get; private set; }
        public bool IsOpen { get; private set; }
        /// <summary>Open at the start, over its own backdrop: nothing of the world can be seen.</summary>
        public bool AtStart => IsOpen && !_inGame;

        static readonly Color RowColour = Look.Row;
        static readonly Color RowHot = Look.Hot;
        static readonly Color TextColour = Look.Ink;
        static readonly Color ValueColour = Look.Bright;
        static readonly Color ShadowColour = Look.Shade;

        const float RowW = 600, RowH = 60, Gap = 9, ViewH = 750;

        Font _font;
        Canvas _canvas;
        RectTransform _column, _viewport;
        float _scroll, _contentH;
        RawImage _backdrop, _tint, _preview;
        Text _status, _title;
        HelpPage _help;
        string _helpTopic;
        readonly List<Row> _rows = new List<Row>();
        int _selected;
        string _page = "main";
        bool _inGame;
        NetGame _net;
        FirstPersonController _me;

        // avatar preview
        Camera _previewCam;
        RenderTexture _previewTex;
        AvatarBody _previewBody;
        string _previewPath, _previewLoading;
        Text _previewNote; Accessibility _words;
        /// <summary>Play (alone, hosting or joining) pressed while my avatar was still loading: done when it is in.</summary>
        Action _whenAvatarReady;
        Light _previewLight;
        const int PreviewLayer = 31;
        static readonly Vector3 PreviewSpot = new Vector3(500f, 0f, 500f);      // far off to the side, at floor level

        class Row
        {
            public string label;
            public Func<string> value;
            public Action click, left, right;
            public bool divider, editable, secret;
            public Func<string> getText;
            public Action<string> setText;
            public RectTransform rt;
            public Image plate;
            public Text labelText, valueText;
            public Shadow labelShadow, valueShadow;
            public InputField input;
            public string actionId;
            // how it is laid out: one line, or (when the name and what it is set to won't fit side by side) two
            public float h = RowH, labelW;
            public string fitted;
            public bool two;
        }

        // ------------------------------------------------------------------ setup

        public static MainMenu Create()
        {
            var go = new GameObject("Menu");
            return go.AddComponent<MainMenu>();
        }

        void Awake()
        {
            Instance = this;
            _font = Resources.Load<Font>("Fredoka");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem"); es.transform.SetParent(transform, false);      // (it goes along from the start menu's scene into the game's)
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            _canvas = new GameObject("Menu Canvas").AddComponent<Canvas>();
            _canvas.transform.SetParent(transform, false);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            var scaler = _canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.6f;
            _canvas.gameObject.AddComponent<GraphicRaycaster>();

            _backdrop = Stretch(new GameObject("Backdrop").AddComponent<RawImage>());
            _backdrop.texture = MenuArt.Pattern;
            _backdrop.raycastTarget = false;
            _tint = Stretch(new GameObject("Tint").AddComponent<RawImage>());
            _tint.color = new Color(Look.Deep.r, Look.Deep.g, Look.Deep.b, 0.55f);
            _tint.raycastTarget = false;

            _preview = new GameObject("Avatar").AddComponent<RawImage>();
            _preview.transform.SetParent(_canvas.transform, false);
            var prt = _preview.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.72f, 0.5f);
            prt.sizeDelta = new Vector2(760, 1000);
            _preview.raycastTarget = false;
            // where my avatar will stand, while it is loading
            _previewNote = MakeText(_canvas.transform, "", 34, TextAnchor.MiddleCenter, TextColour);
            var nrt = _previewNote.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.72f, 0.5f);
            nrt.sizeDelta = new Vector2(760, 120);
            _previewNote.gameObject.AddComponent<Shadow>().effectColor = ShadowColour;
            _previewNote.raycastTarget = false;

            _title = MakeText(_canvas.transform, "Together", 64, TextAnchor.MiddleLeft, TextColour);
            var trt = _title.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0, 1);
            trt.pivot = new Vector2(0, 1);
            trt.anchoredPosition = new Vector2(96, -70);
            trt.sizeDelta = new Vector2(900, 90);
            _title.gameObject.AddComponent<Shadow>().effectColor = ShadowColour;

            // the rows sit in a window that scrolls when a page is longer than the screen (the Controls page is)
            _viewport = new GameObject("Rows").AddComponent<RectTransform>();
            _viewport.SetParent(_canvas.transform, false);
            _viewport.anchorMin = _viewport.anchorMax = new Vector2(0, 1);
            _viewport.pivot = new Vector2(0, 1);
            _viewport.anchoredPosition = new Vector2(70, -182);
            _viewport.sizeDelta = new Vector2(RowW + 30, ViewH);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _column = new GameObject("Column").AddComponent<RectTransform>();
            _column.SetParent(_viewport, false);
            _column.anchorMin = _column.anchorMax = new Vector2(0, 1);
            _column.pivot = new Vector2(0, 1);
            _column.anchoredPosition = new Vector2(14, -8);
            _column.sizeDelta = new Vector2(RowW, 900);

            _help = new HelpPage(_canvas.transform, () => Show("main"));
            Updater.Changed += UpdaterChanged;
            gameObject.AddComponent<Hints.Watcher>();
            GameScene.WhenIn(() => { if (this != null) HideCorner(); });

            _status = MakeText(_canvas.transform, "", 24, TextAnchor.UpperLeft, Look.Ink);
            var srt = _status.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0, 0);
            srt.pivot = new Vector2(0, 0);
            srt.anchoredPosition = new Vector2(96, 50);
            srt.sizeDelta = new Vector2(1100, 70);
            Look.Back(_status);      // (over the game when the menu is opened in play: never bare writing)

            _canvas.gameObject.SetActive(false);
        }

        void Start()
        {
            _net = NetGame.Instance;
            _me = FindFirstObjectByType<FirstPersonController>();
        }

        RawImage Stretch(RawImage img)
        {
            img.transform.SetParent(_canvas.transform, false);
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return img;
        }

        Text MakeText(Transform parent, string s, int size, TextAnchor anchor, Color colour)
        {
            var t = new GameObject("Text").AddComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = colour;
            t.text = s;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        // ------------------------------------------------------------------ opening and closing

        /// <summary>At the start: full menu over the backdrop. During play: over the room, which carries on.</summary>
        public void Open(bool inGame)
        {
            _inGame = inGame;
            if (_net == null) _net = NetGame.Instance;
            // the start menu has no game behind it: what the captions and the spoken typing are set to is read here, and nothing of theirs runs
            if (_net == null && Accessibility.Instance == null) (_words = gameObject.AddComponent<Accessibility>()).enabled = false;
            IsOpen = true;
            _canvas.gameObject.SetActive(true);
            _backdrop.gameObject.SetActive(!inGame);
            _tint.gameObject.SetActive(inGame);
            _title.gameObject.SetActive(!inGame);
            if (_me == null) _me = FindFirstObjectByType<FirstPersonController>();
            if (_me != null) _me.inputCaptured = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Show("main");
            RefreshPreview();
            StartupClock.Mark("the start menu is up");
        }

        public void Close()
        {
            IsOpen = false;
            _canvas.gameObject.SetActive(false);
            if (_previewCam != null) _previewCam.enabled = false;
            if (_me != null) _me.inputCaptured = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        // ------------------------------------------------------------------ new versions

        void OnDestroy() { Updater.Changed -= UpdaterChanged; }
        /// <summary>The updater got somewhere: its page shows other rows now.</summary>
        void UpdaterChanged() { if (IsOpen && _page == "update") Show("update"); }

        /// <summary>The menu open at the Update page.</summary>
        public void OpenUpdate()
        {
            if (!IsOpen) Open(true);
            Show("update");
        }

        /// <summary>This version, and whatever there is to do about a newer one: get it, pause it, carry on, restart.</summary>
        void UpdatePage()
        {
            var u = Updater.Instance; var n = _net;
            Button("THIS VERSION", null, Updater.MineWords);
            if (u == null) { Divider(); Button("BACK", () => Show("main")); return; }
            var r = u.found;
            Action page = () => Application.OpenURL(r != null && r.page != "" ? r.page : Updater.ReleasesPage);
            switch (u.step)
            {
                case Updater.Step.None:
                    Button("LOOK FOR A NEW VERSION", u.LookNow, u.LookWords);
                    break;
                case Updater.Step.Found:
                    Button("NEW VERSION", null, () => r.name != "" && r.name != r.tag ? r.tag + " · " + r.name : r.tag);
                    Button("GET IT", u.Get, () => Updater.Big(r.size));
                    Button("WHAT'S NEW", page, () => "Opens its page");
                    if (u.IsSkipped) Button("OFFER IT AGAIN", () => u.SkipThis(false), () => "Skipped for now");
                    else Button("SKIP THIS VERSION", () => { u.SkipThis(true); Say("It won't be offered when the game starts. It stays here if you change your mind."); });
                    Button("LOOK AGAIN", u.LookNow, u.LookWords);
                    break;
                case Updater.Step.Getting:
                    Button("DOWNLOADING " + r.tag, null, u.Progress);
                    Button("PAUSE", u.Pause);
                    Button("GIVE IT UP", u.Cancel, () => "Throws away what was fetched");
                    break;
                case Updater.Step.Paused:
                    Button(u.troubleShort != null ? "STOPPED" : "PAUSED", null, () => u.troubleShort != null ? u.troubleShort : r.tag + " · " + u.Progress());
                    Button("CARRY ON", u.Get, () => u.troubleShort != null ? u.Progress() : "");
                    Button("GIVE IT UP", u.Cancel, () => "Throws away what was fetched");
                    break;
                case Updater.Step.Checking:
                case Updater.Step.Unpacking:
                    Button("GETTING IT READY", null, u.Summary);
                    break;
                case Updater.Step.Ready:
                    Button("READY", null, () => u.troubleShort ?? r.tag + " goes in when you close the game");
                    Button("RESTART NOW", u.RestartNow, () => n != null && n.InRoom ? (n.IsHost ? "Closes your room" : "Leaves the room") : "Back in a moment");
                    Button("DON'T PUT IT IN", u.Cancel, () => "Throws the download away");
                    break;
                case Updater.Step.Failed:
                    Button("IT DIDN'T WORK", null, () => u.troubleShort ?? "");
                    if (r != null && r.file != "") Button("TRY AGAIN", u.Get);
                    Button("GET IT BY HAND", page, () => "Opens the release's page");
                    Button("LOOK AGAIN", u.LookNow, u.LookWords);
                    break;
            }
            Divider();
            Toggle("LOOK WHEN THE GAME STARTS", () => Updater.LookAtStart, v => Updater.LookAtStart = v);
            Divider();
            Button(!_inGame && u.step == Updater.Step.Found && !u.IsSkipped ? "NOT NOW" : "BACK", () => Show("main"));
        }

        // ------------------------------------------------------------------ pages

        /// <summary>For tests: the rows of one page, by name and what each says (the page that was up comes back after).</summary>
        public string Page => _page;
        public string[] RowsOf(string page)
        {
            var was = _page; Show(page);
            var rows = _rows.Where(r => !r.divider).Select(r => r.label + (r.value != null ? " = " + r.value() : "")).ToArray();
            Show(was); return rows;
        }

        /// <summary>For checking: the pages there are, and one shown.</summary>
        public IEnumerable<string> TestPages() => new[] { "player", "world", "ais", "settings", "controls", "access", "relay", "ai", "tv", "stations", "update", "help" };
        public void TestShow(string page) { Show(page); }
        public HelpPage Help => _help;

        /// <summary>The menu open at the Help page (at one topic, if one is named).</summary>
        public void OpenHelp(string topic = null)
        {
            if (!IsOpen) Open(true);
            _helpTopic = topic;
            Show("help");
        }

        void Show(string page)
        {
            if (page != _page) _scroll = 0;
            _page = page;
            foreach (var r in _rows) Destroy(r.rt.gameObject);
            _rows.Clear();
            // the Help page has the whole screen to itself: its own search box, list and page
            bool help = page == "help";
            _viewport.gameObject.SetActive(!help); _preview.gameObject.SetActive(!help); _previewNote.gameObject.SetActive(!help);
            _help.Show(help, help ? _helpTopic : null); _helpTopic = null;
            if (help) return;
            var n = _net;
            var a = Accessibility.Instance;
            switch (page)
            {
                case "main":
                    if (_inGame)
                    {
                        Button("RESUME", Close);
                        if (n.InRoom && n.IsHost) Button("INVITE CODE", () => { GUIUtility.systemCopyBuffer = n.InviteCode; Say("Invite code copied."); }, () => n.InviteCode);
                        if (n.InRoom) Button("LEAVE ROOM", () => { bool theirs = !n.IsHost; n.Leave(); if (theirs) { Close(); LoadingScreen.Begin("home"); } else Show("main"); });      // (a guest goes back to their own house)
                        else
                        {
                            Button("HOST A ROOM", HostNow);
                            Button("JOIN A ROOM", () => Show("join"));
                        }
                    }
                    else
                    {
                        Button("HOST A ROOM", HostNow, AvatarWait);      // (from here on the game loads, behind the loading screen, and not before: GameScene.Play)
                        Button("JOIN A ROOM", () => Show("join"));
                        Button("PLAY ALONE", PlayNow);
                    }
                    Divider();
                    Button("HELP", () => Show("help"), () => "How everything works");
                    // three kinds of settings: about you, about the world everyone shares, about the game on this computer
                    Button("PLAYER SETTINGS", () => Show("player"), () => Mine.Name);
                    Button("WORLD SETTINGS", () => Show("world"), () => CompanionsSummary());
                    Button("GAME SETTINGS", () => Show("settings"));
                    Button("UPDATE", () => Show("update"), () => Updater.Instance != null ? Updater.Instance.Summary() : Updater.MineWords());
                    Divider();
                    Button(_inGame ? "QUIT GAME" : "EXIT", Quit);
                    break;

                case "join":
                    Edit("INVITE CODE", () => Mine.Code, v => Mine.Code = v.Trim().ToUpperInvariant());
                    Button("JOIN", JoinNow);
                    Divider();
                    Button("BACK", () => Show("main"));
                    break;

                case "relay":
                    Edit("ADDRESS", () => Mine.Relay, v => { Mine.Relay = v.Trim(); Remember(); });
                    Edit("PORT", () => Mine.Port.ToString(), v => { if (int.TryParse(v.Trim(), out var p) && p > 0 && p < 65536) Mine.Port = p; Remember(); });
                    Edit("KEY", () => Mine.Key, v => { Mine.Key = v; Remember(); }, secret: true);
                    Divider();
                    Button("BACK", () => Show("settings"));
                    break;

                case "access":
                    Toggle("CAPTIONS", () => a.captions, v => { a.captions = v; a.Save(); });
                    Toggle("SPEAK MY TYPING", () => a.voiceMyTyping, v => { a.voiceMyTyping = v; a.Save(); });
                    Toggle("SPOKEN WORDS APPEAR AS THEY ARE SAID", () => SpeechText.ByWord, v => SpeechText.ByWord = v);
                    if (a.voiceMyTyping)
                    {
                        Choice("VOICE SERVICE", () => Accessibility.TtsName(a.ttsKind),
                            () => { StepTts(-1); }, () => { StepTts(1); }, () => StepTts(1));
                        Edit("SPEECH ADDRESS", () => a.ttsUrl, v => { a.ttsUrl = v.Trim(); a.Save(); });
                        Edit("VOICE", () => a.ttsVoice, v => { a.ttsVoice = v.Trim().Trim('"'); a.Save(); });
                        if (a.ttsKind != Accessibility.TtsKind.Drama3) Toggle("A SENTENCE AT A TIME", () => a.ttsParts, v => { a.ttsParts = v; a.Save(); });
                        if (a.TtsCopiesVoice)
                            Button("CHOOSE A RECORDING", () =>
                            {
                                // Chatterbox copies a voice from a recording; the full path always finds it (a bare name only
                                // works for clips in Chatterbox's own voices folder)
                                var start = !string.IsNullOrEmpty(a.ttsVoice) && File.Exists(a.ttsVoice) ? Path.GetDirectoryName(a.ttsVoice) : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                                var f = Together.Platform.PickFile("A recording of your voice", "Sound (*.wav)\0*.wav\0\0", "wav", start);
                                if (!string.IsNullOrEmpty(f)) { a.ttsVoice = f.Trim(); a.Save(); }
                                Show("access");
                            }, () => string.IsNullOrEmpty(a.ttsVoice) ? Accessibility.TtsName(a.ttsKind) + "'s usual voice" : Path.GetFileName(a.ttsVoice));
                        if (a.ttsKind == Accessibility.TtsKind.Drama3)
                            Button("ACTING TAGS", () => Say("Type a tag where it should happen and Drama 3 acts it out: [laughs], [sighs], [whispers], [excited], [sad], [shouting]. Face emoji are acted out too: 😂 is a laugh where you put it, 😡 makes that sentence furious."),
                                () => "[laughs] [sighs] [whispers]");
                        if (!a.TtsCopiesVoice) Edit("SERVICE KEY", () => a.ttsKey, v => { a.ttsKey = v.Trim(); a.Save(); }, secret: true);
                        if (a.ttsKind == Accessibility.TtsKind.Custom) Edit("MODEL", () => a.ttsModel, v => { a.ttsModel = v.Trim(); a.Save(); });
                    }
                    Divider();
                    Button("BACK", () => Show("player"));
                    break;

                case "player":
                    // you: who you are, how you look and move, how you see and are heard
                    Edit("NAME", () => Mine.Name, v => { Mine.Name = v.Trim().Length > 0 ? v.Trim() : "Player"; Remember(); });
                    Choice("AVATAR", AvatarName, () => StepAvatar(-1), () => StepAvatar(1), PickAvatarFile);
                    Choice("WALK", () => Together.Avatars.AvatarBody.Walks[Settings.Walk], () => Settings.Walk = Settings.Walk - 1, () => Settings.Walk = Settings.Walk + 1, () => Settings.Walk = Settings.Walk + 1);
                    Choice("CAMERA VIEW", () => (_me != null ? _me.ThirdPerson : Mine.ThirdPerson) ? "Behind the head" : "First person",
                        ToggleCamera, ToggleCamera, ToggleCamera);
                    Choice("CINEMATIC CAMERA ON AUTOPILOT", () => Settings.CineAuto ? "Comes on by itself" : "Only with " + Controls.Name("cine"), CineFlips, CineFlips, CineFlips);
                    Choice("MEASUREMENTS", () => Units.ChoiceName, () => Units.Step(-1), () => Units.Step(1), () => Units.Step(1));
                    Choice("MINIMAP", () => MiniMap.ModeName, () => MiniMap.Mode = MiniMap.Mode - 1, () => MiniMap.Mode = MiniMap.Mode + 1, () => MiniMap.Mode = MiniMap.Mode + 1);
                    Choice("MINIMAP SHAPE", () => MiniMap.Round ? "Round" : "Rounded rectangle", () => MiniMap.Round = !MiniMap.Round, () => MiniMap.Round = !MiniMap.Round, () => MiniMap.Round = !MiniMap.Round);
                    Choice("VIEW WHEN YOU FLIP", () => Settings.FlipView ? "Turns over with you" : "Stays level", FlipFlips, FlipFlips, FlipFlips);
                    Choice("CAMERA LEAN", () => Settings.CameraLean ? "Gentle" : "Off", LeanFlips, LeanFlips, LeanFlips);
                    Choice("MICROPHONE", () => Mine.OpenMic ? "Open" : "Hold " + Controls.Describe(Controls.Get("talk")[0]), () => SetMic(!Mine.OpenMic), () => SetMic(!Mine.OpenMic), () => SetMic(!Mine.OpenMic));
                    Button("ACCESSIBILITY", () => Show("access"), () => (a.captions ? "Captions on" : "Captions off") + (a.voiceMyTyping ? ", typing spoken" : ""));
                    Button("MY OWN ACTIONS", () => { _customFrom = "player"; Show("custom"); }, () => Controls.CustomActions.Count == 0 ? "None yet" : Controls.CustomActions.Count.ToString());
                    Divider();
                    Button("BACK", () => Show("main"));
                    break;

                case "world":
                    // the world everyone in the room shares: who lives in it, its shop, what is playing
                    Button("AI COMPANIONS", () => Show("ais"), () => CompanionsSummary());
                    // (the rest is about things that stand in the world, and before anybody plays there is no world)
                    if (n == null) { DayRow(n); Divider(); Button("BACK", () => Show("main")); break; }
                    Button("PEOPLE", () => PeopleScreen.Open(null), () => PeopleSummary());
                    Button("PEOPLE'S DAY", () =>
                    {
                        var doc = Together.Build.NpcDoc.Now;
                        doc.clock = doc.clock == "real" ? "game" : "real";
                        Together.Build.NpcDoc.Commit();
                        Show("world");
                    }, () => Together.Build.NpcDoc.Now.clock == "real" ? "By the real clock" : "By the game's day (a day each hour)");
                    Button("THE STORE", () => Show("shop"), () => ShopSummary());
                    Button("TV", () => Show("tv"), () => string.IsNullOrEmpty(n.TvStatus) ? "Play a file or a link" : Shorten(n.TvStatus));
                    Button("RADIO STATIONS", () => Show("stations"), () => n.Stations.Count.ToString());
                    // the bin men come at seven, every morning or one morning a week (the game that decides for the room keeps it)
                    Button("TRASH DAY", () =>
                    {
                        if (!Together.Cooking.Kitchen.Decides) return;
                        int d = Together.Cooking.Kitchen.BinDay;
                        Together.Cooking.Kitchen.BinDay = d >= 6 ? -1 : d + 1;
                        Show("world");
                    }, () => Together.Cooking.Kitchen.Decides ? char.ToUpperInvariant(Together.Cooking.Kitchen.BinDaySaid[0]) + Together.Cooking.Kitchen.BinDaySaid.Substring(1) : "Set by the host");
                    // the clock turns the day (one in each real hour), or the light stays as it is set (the host's to choose)
                    DayRow(n);
                    Divider();
                    Button("BACK", () => Show("main"));
                    break;

                case "ais":
                    for (int slot = 0; slot < Together.AI.AiSpawner.Slots; slot++)
                    {
                        int at = slot;
                        var who = Together.AI.AiSpawner.Slot(at);
                        Button(who.name.ToUpperInvariant(), () => { _aiSlot = at; Show("ai"); },
                            () => Together.AI.AiSpawner.RunningSlot(at) ? "Is here" : string.IsNullOrWhiteSpace(who.avatar) ? "Not set up yet" : "Not here");
                    }
                    // everyone's long memory (companions and the shopkeeper): by meaning once its model is in Ollama
                    _ = Together.AI.MemoryStore.Ready();
                    Edit("MEMORY MODEL", () => Together.AI.MemoryStore.Model, v => { if (v.Trim().Length > 0) Together.AI.MemoryStore.Model = v.Trim(); _ = Together.AI.MemoryStore.Ready(); });
                    Button("MEMORY", () => { if (Together.AI.MemoryStore.ReadyKnown == false) FetchMemoryModel(); else _ = Together.AI.MemoryStore.Ready(); },
                        () => Together.AI.MemoryStore.Fetching ? "Fetching the model..." : Together.AI.MemoryStore.ReadyKnown == true ? "Comes back by meaning" : Together.AI.MemoryStore.ReadyKnown == false ? "By words only: click to fetch the model" : "Checking...");
                    Divider();
                    Button("BACK", () => Show("world"));
                    break;

                case "shop":
                {
                    // the store: its name and its hours. Who works there is chosen with the people themselves (People).
                    var hours = Together.Build.NpcDoc.HoursOf(Together.Build.NpcDoc.Store, true);
                    Edit("STORE'S NAME", () => ShopPlot()?.name ?? "", v => RenameShop(v));
                    void Hour(string label, Func<string> get, Action<string> set) =>
                        Edit(label, get, v => { set(Together.Build.Npc.TidyTime(v, get())); Together.Build.NpcDoc.Commit(); });
                    Hour("OPENS", () => hours.opens, v => hours.opens = v);
                    Hour("BREAK FROM", () => hours.breakFrom, v => hours.breakFrom = v);
                    Hour("BREAK UNTIL", () => hours.breakTo, v => hours.breakTo = v);
                    Hour("CLOSES", () => hours.closes, v => hours.closes = v);
                    Button("DAYS SHUT", () =>
                    {
                        var all = Together.Build.Npc.DaysOff;
                        hours.dayShut = all[(Array.IndexOf(all, hours.dayShut ?? "") + 1) % all.Length];
                        Together.Build.NpcDoc.Commit();
                        Show("shop");
                    }, () => Together.Build.Npc.DayOffSaid(hours.dayShut));
                    Button("WHO WORKS THERE", () => PeopleScreen.Open(Together.Build.NpcDoc.Store), () => StoreStaffSaid());
                    Divider();
                    Button("BACK", () => Show("world"));
                    break;
                }

                case "settings":
                    // the game on this computer: sound, screen, mouse, keys, where rooms are found
                    Choice("VOLUME", () => Percent(Settings.Volume), () => Settings.Volume = Step(Settings.Volume, -0.1f), () => Settings.Volume = Step(Settings.Volume, 0.1f), null);
                    Choice("VOICES", () => Percent(Settings.VoiceVolume), () => Settings.VoiceVolume = Step(Settings.VoiceVolume, -0.1f), () => Settings.VoiceVolume = Step(Settings.VoiceVolume, 0.1f), null);
                    Choice("FOOTSTEPS", () => Percent(Settings.Footsteps), () => Settings.Footsteps = Step(Settings.Footsteps, -0.1f), () => Settings.Footsteps = Step(Settings.Footsteps, 0.1f), null);
                    Choice("SOUNDS OF THE LAND", () => Percent(Settings.WeatherVolume), () => Settings.WeatherVolume = Step(Settings.WeatherVolume, -0.1f), () => Settings.WeatherVolume = Step(Settings.WeatherVolume, 0.1f), null);
                    Choice("MOUSE SPEED", () => Settings.MouseSpeed.ToString("0.0"), () => Settings.MouseSpeed = Mathf.Max(0.2f, Settings.MouseSpeed - 0.1f), () => Settings.MouseSpeed = Mathf.Min(3f, Settings.MouseSpeed + 0.1f), null);
                    Toggle("FULLSCREEN", () => Screen.fullScreen, v => Screen.fullScreen = v);
                    Toggle("FIRST-TIME HINTS", () => Hints.On, v => Hints.On = v);
                    Button("SHOW THE HINTS AGAIN", () => { Hints.Again(); Say("Each hint will come up once more, the next time it fits."); }, () => Hints.SeenCount == 0 ? "None shown yet" : Hints.SeenCount + " shown");
                    Button("CONTROLS", () => Show("controls"));
                    Button("RELAY", () => Show("relay"), () => RelaySummary());
                    Divider();
                    Button("BACK", () => Show("main"));
                    break;

                case "controls":
                    foreach (var act in Controls.All)
                    {
                        var id = act.id;
                        Add(new Row
                        {
                            label = act.label, value = () => Controls.Describe(Controls.Get(id)), actionId = id,
                            click = () => StartCapture(id, null, 0), left = () => StartCapture(id, null, 1), right = () => StartCapture(id, null, 1),
                        });
                    }
                    Divider();
                    Button("MOUSE", null, Controls.MouseLive);
                    Button("MY OWN ACTIONS", () => { _customFrom = "controls"; Show("custom"); }, () => Controls.CustomActions.Count == 0 ? "None yet" : Controls.CustomActions.Count.ToString());
                    Button("RESET TO DEFAULTS", () => { Controls.ResetAll(); Say("Every control is back to how it started."); });
                    Divider();
                    Button("BACK", () => Show("settings"));
                    break;

                case "stations":
                    StationsPage();
                    break;

                case "update":
                    UpdatePage();
                    break;

                case "ai":
                {
                    // the AI companion runs in her own copy of the game (no window), which joins this room like a player
                    int mySlot = _aiSlot;
                    var ai = Together.AI.AiSpawner.Slot(mySlot);
                    Edit("HER NAME", () => ai.name, v => { if (v.Trim().Length > 0) ai.name = v.Trim(); Together.AI.AiSpawner.Save(); });
                    Button("HER AVATAR", () =>
                    {
                        var start = !string.IsNullOrEmpty(ai.avatar) && File.Exists(ai.avatar) ? Path.GetDirectoryName(ai.avatar) : NetGame.AvatarFolder;
                        var f = Together.Platform.PickFile("Her avatar", "VRM avatar (*.vrm)\0*.vrm\0\0", "vrm", start);
                        if (!string.IsNullOrEmpty(f)) { ai.avatar = f.Trim(); Together.AI.AiSpawner.Save(); }
                        Show("ai");
                    }, () => string.IsNullOrEmpty(ai.avatar) ? "Choose one" : Path.GetFileName(ai.avatar));
                    Button("HER PERSONALITY", () => Together.AI.AiSpawner.EditPersonality(mySlot), () => "Edit the text file (" + Path.GetFileName(Together.AI.AiSpawner.PersonalityPathOf(mySlot)) + ")");
                    Button("HER VOICE", () =>
                    {
                        // a recording of the voice she should speak in; yours stays as it is under Accessibility
                        var start = !string.IsNullOrEmpty(ai.voice) && File.Exists(ai.voice) ? Path.GetDirectoryName(ai.voice) : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                        var f = Together.Platform.PickFile("A recording of her voice", "Sound (*.wav;*.mp3;*.m4a;*.flac;*.ogg)\0*.wav;*.mp3;*.m4a;*.flac;*.ogg\0\0", "public.audio", start);
                        if (!string.IsNullOrEmpty(f)) { ai.voice = f.Trim(); Together.AI.AiSpawner.Save(); }
                        Show("ai");
                    }, () => string.IsNullOrEmpty(ai.voice) ? "The usual voice" : Path.GetFileName(ai.voice));
                    Choice("HER VOICE'S TONE", () => new[] { "As it comes", "A little warmer", "Warmer", "Warmest" }[Mathf.Clamp(ai.warmth, 0, 3)],
                        () => { ai.warmth = Mathf.Max(0, ai.warmth - 1); Together.AI.AiSpawner.Save(); },
                        () => { ai.warmth = Mathf.Min(3, ai.warmth + 1); Together.AI.AiSpawner.Save(); }, null);
                    Choice("HER MIND", () => ai.mind == "api" ? "Claude (Anthropic API key)" : ai.mind == "claude" ? "Claude Code (your login)" : "Ollama",
                        () => ToggleMind(ai, -1), () => ToggleMind(ai, 1), () => ToggleMind(ai, 1));
                    if (ai.mind == "api")
                    {
                        // (the key is this computer's secret: shown as dots, kept in one file, sent only to Anthropic; one key for all who think this way)
                        Edit("API KEY", () => Together.AI.AiAgent.ApiKey() ?? "", v => Together.AI.AiAgent.SetApiKey(v), secret: true);
                        Edit("MODEL", () => ai.model, v => { ai.model = v.Trim(); Together.AI.AiSpawner.Save(); });
                        Choice("HOW HARD SHE THINKS", () => ai.effort == "high" ? "Hard (slowest, costs most)" : ai.effort == "medium" ? "Some" : "Lightly (quickest, costs least)",
                            () => { ai.effort = ai.effort == "high" ? "medium" : "low"; Together.AI.AiSpawner.Save(); },
                            () => { ai.effort = ai.effort == "medium" || ai.effort == "high" ? "high" : "medium"; Together.AI.AiSpawner.Save(); }, null);
                    }
                    else if (ai.mind == "claude") Edit("MODEL", () => ai.model, v => { ai.model = v.Trim(); Together.AI.AiSpawner.Save(); });
                    else OllamaRows(ai);
                    if (ai.mind != "claude" && ai.mind != "api") Edit("OLLAMA ADDRESS", () => ai.ollama, v => { ai.ollama = v.Trim(); _ollamaFor = null; Together.AI.AiSpawner.Save(); Show("ai"); });
                    Divider();
                    if (n != null)      // (before anybody plays there is no room to bring her into)
                    {
                        if (Together.AI.AiSpawner.RunningSlot(mySlot)) Button("SEND HER AWAY", () => { Together.AI.AiSpawner.Stop(mySlot); Show("ai"); });
                        else Button("BRING HER IN", () => { n.InviteAi(mySlot); Show("ai"); }, () => Together.AI.AiSpawner.StatusOf(mySlot));
                        Button(_confirmForget == mySlot ? "CLICK AGAIN: SHE FORGETS EVERYTHING" : "WIPE HER MEMORY", () =>
                        {
                            if (_confirmForget != mySlot) { _confirmForget = mySlot; Show("ai"); return; }
                            _confirmForget = -1;
                            Together.AI.AiSpawner.Forget(n, mySlot);
                            Toasts.Say("sparkle", ai.name + " remembers nothing now: no people, no notes, no story, none of the talk so far.", "memory");
                            Show("ai");
                        }, () => _confirmForget == mySlot ? "For good: it can't be undone" : "Everyone she knows, everything kept, the talk so far");
                        Divider();
                    }
                    Button("BACK", () => { _confirmForget = -1; Show("ais"); });
                    break;
                }

                case "tv":
                    // put something on the TV without a casting app: a video file from this computer, or a link
                    // straight to a video or a stream; everyone in the room sees it
                    Button("CHOOSE A FILE", () =>
                    {
                        var f = Together.Platform.PickFile("Play on the TV", "Video and sound\0*.mp4;*.mkv;*.webm;*.mov;*.avi;*.m4v;*.ts;*.mp3;*.m4a;*.flac;*.ogg;*.wav;*.m3u8\0Everything\0*.*\0\0",
                            "public.audiovisual-content", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
                        if (!string.IsNullOrEmpty(f)) { n.tvAddress = f.Trim(); n.PlayOnTv(n.tvAddress); }
                        Show("tv");
                    });
                    Edit("FILE OR LINK", () => n.tvAddress, v => n.tvAddress = v.Trim());
                    Button("PASTE WHAT I COPIED", () => { n.tvAddress = (GUIUtility.systemCopyBuffer ?? "").Trim(); Show("tv"); });
                    Button("PLAY ON THE TV", () => { n.PlayOnTv(n.tvAddress); Show("tv"); }, () => string.IsNullOrEmpty(n.TvStatus) ? "" : Shorten(n.TvStatus));
                    Button("STOP", () => { n.StopTv(); Show("tv"); });
                    Divider();
                    Button("BACK", () => Show("world"));
                    break;

                case "custom":
                    for (int i = 0; i < Controls.CustomActions.Count; i++)
                    {
                        var c = Controls.CustomActions[i];
                        int index = i;
                        Button(c.name.ToUpperInvariant(), () => Show("custom:" + index), () => Controls.Describe(c.binds));
                    }
                    Button("MAKE A NEW ACTION", () =>
                    {
                        Controls.CustomActions.Add(new Controls.Custom { name = "My action " + (Controls.CustomActions.Count + 1) });
                        Controls.Save();
                        Show("custom:" + (Controls.CustomActions.Count - 1));
                    });
                    Divider();
                    Button("BACK", () => Show(_customFrom));
                    break;

                default:
                    if (page.StartsWith("station:") && int.TryParse(page.Substring(8), out int si) && si < n.Stations.Count)
                        StationPage(si);
                    else if (page.StartsWith("custom:") && int.TryParse(page.Substring(7), out int ci) && ci < Controls.CustomActions.Count)
                        CustomPage(Controls.CustomActions[ci], ci);
                    else Button("BACK", () => Show("main"));
                    break;
            }
            Layout();
            _selected = Mathf.Clamp(_selected, 0, _rows.Count - 1);
            if (_rows[_selected].divider) _selected = 0;
            Highlight();
        }

        // ------------------------------------------------------------------ controls and custom actions

        string _captureId;
        Controls.Custom _captureCustom;
        int _captureSlot, _captureFrame;
        bool Capturing => _captureId != null || _captureCustom != null;
        Controls.Custom _confirmDelete;

        void ToggleCamera()
        {
            if (_me == null) _me = FindFirstObjectByType<FirstPersonController>();
            if (_me != null) _me.SetThirdPerson(!_me.ThirdPerson); else Mine.ThirdPerson = !Mine.ThirdPerson;
        }

        void StartCapture(string id, Controls.Custom custom, int slot)
        {
            _captureId = id;
            _captureCustom = custom;
            _captureSlot = slot;
            _captureFrame = Time.frameCount;
        }

        void UpdateCapture()
        {
            string what = _captureId != null ? Controls.LabelOf(_captureId) : _captureCustom.name.ToUpperInvariant();
            _status.text = $"Press a key or mouse button for {what} ({(_captureSlot == 0 ? "main" : "second")}).   Esc: keep it as it is.";
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { _captureId = null; _captureCustom = null; return; }
            if (Time.frameCount <= _captureFrame || !Controls.TryCapture(out var b)) return;
            string clash = Controls.ClashWith(b, _captureId, _captureCustom);
            if (_captureId != null) Controls.Set(_captureId, _captureSlot, b);
            else { _captureCustom.binds[_captureSlot] = b; Controls.Save(); }
            Say(clash != null ? $"{Controls.Describe(b)} also does {clash}." : $"Set to {Controls.Describe(b)}.");
            _captureId = null;
            _captureCustom = null;
            Refresh();
        }

        void CustomPage(Controls.Custom c, int index)
        {
            Edit("NAME", () => c.name, v => { if (v.Trim().Length > 0) c.name = v.Trim(); Controls.Save(); });
            Add(new Row
            {
                label = "BUTTON", value = () => Controls.Describe(c.binds),
                click = () => StartCapture(null, c, 0), left = () => StartCapture(null, c, 1), right = () => StartCapture(null, c, 1),
            });
            Divider();
            for (int j = 0; j < c.steps.Count; j++)
            {
                var s = c.steps[j];
                string n = (j + 1) + ". ";
                switch (s.kind)
                {
                    case "say":
                        Edit(n + "SAY", () => s.text, v => { s.text = v; Controls.Save(); });
                        break;
                    case "emote":
                        Choice(n + "EMOTE", () => s.text, () => { s.text = Cycle(Controls.Emotes, s.text, -1); Controls.Save(); },
                            () => { s.text = Cycle(Controls.Emotes, s.text, 1); Controls.Save(); }, null);
                        break;
                    case "mute": case "kick": case "ban":
                        Edit(n + (s.kind == "mute" ? "MUTE OR UNMUTE" : s.kind == "kick" ? "SEND OUT" : "BAN"), () => string.IsNullOrWhiteSpace(s.text) ? "" : s.text, v => { s.text = v.Trim(); Controls.Save(); });
                        break;
                    case "do":
                        var ids = Controls.Pressable.Select(a => a.id).ToArray();
                        Choice(n + "PRESS", () => Controls.LabelOf(s.text), () => { s.text = Cycle(ids, s.text, -1); Controls.Save(); },
                            () => { s.text = Cycle(ids, s.text, 1); Controls.Save(); }, null);
                        break;
                    default:
                        Choice(n + "WAIT", () => s.seconds.ToString("0.0") + " s", () => { s.seconds = Mathf.Max(0.5f, s.seconds - 0.5f); Controls.Save(); },
                            () => { s.seconds = Mathf.Min(30f, s.seconds + 0.5f); Controls.Save(); }, null);
                        break;
                }
            }
            if (c.steps.Count == 0) Button("NO STEPS YET", null, () => "Add some below");
            Divider();
            Button("+ SAY A LINE", () => AddStep(c, index, new Controls.Step { kind = "say", text = "" }));
            Button("+ DO AN EMOTE", () => AddStep(c, index, new Controls.Step { kind = "emote", text = Controls.Emotes[0] }));
            Button("+ PRESS A CONTROL", () => AddStep(c, index, new Controls.Step { kind = "do", text = "use" }));
            Button("+ WAIT", () => AddStep(c, index, new Controls.Step { kind = "wait", seconds = 1f }));
            // the host's tools (the wish: 'admin actions like kicking or banning someone or muting them'): a name, or left empty for whoever I am looking at
            Button("+ MUTE OR UNMUTE SOMEONE", () => AddStep(c, index, new Controls.Step { kind = "mute", text = "" }), () => "Host");
            Button("+ SEND SOMEONE OUT", () => AddStep(c, index, new Controls.Step { kind = "kick", text = "" }), () => "Host");
            Button("+ BAN SOMEONE", () => AddStep(c, index, new Controls.Step { kind = "ban", text = "" }), () => "Host");
            if (c.steps.Count > 0) Button("REMOVE THE LAST STEP", () => { c.steps.RemoveAt(c.steps.Count - 1); Controls.Save(); Show("custom:" + index); });
            if (_net != null) Button("TRY IT", () => { Close(); _net.Run(c); });
            Button(_confirmDelete == c ? "CLICK AGAIN TO DELETE" : "DELETE THIS ACTION", () =>
            {
                if (_confirmDelete != c) { _confirmDelete = c; Show("custom:" + index); return; }
                Controls.CustomActions.Remove(c);
                Controls.Save();
                _confirmDelete = null;
                Show("custom");
            });
            Divider();
            Button("BACK", () => { _confirmDelete = null; Show("custom"); });
        }

        void AddStep(Controls.Custom c, int index, Controls.Step s)
        {
            c.steps.Add(s);
            Controls.Save();
            Show("custom:" + index);
            _selected = _rows.FindIndex(r => r.label != null && r.label.StartsWith(c.steps.Count + ". "));
            if (_selected < 0) _selected = 0;
            Highlight(true);
        }

        static string Cycle(string[] options, string current, int dir)
        {
            int i = Array.IndexOf(options, current);
            if (i < 0) i = 0;
            else i = (i + dir + options.Length) % options.Length;
            return options[i];
        }

        // ------------------------------------------------------------------ radio stations

        int _confirmStation = -1;

        void StationsPage()
        {
            var n = _net;
            for (int i = 0; i < n.Stations.Count; i++)
            {
                var st = n.Stations[i];
                int index = i;
                Button(string.IsNullOrWhiteSpace(st.name) ? "STATION " + (i + 1) : st.name.ToUpperInvariant(), n.CanEditStations ? () => Show("station:" + index) : (Action)null, () => Shorten(st.url));
            }
            if (n.CanEditStations)
                Button("ADD A STATION", () =>
                {
                    n.Stations.Add(new NetGame.Station { name = "New station", url = "" });
                    n.StationsChanged();
                    Show("station:" + (n.Stations.Count - 1));
                });
            Divider();
            Button("BACK", () => Show("world"));
        }

        void StationPage(int i)
        {
            var n = _net;
            var st = n.Stations[i];
            Edit("NAME", () => st.name, v => { st.name = v.Trim(); n.StationsChanged(); });
            Edit("STREAM ADDRESS", () => st.url, v => { st.url = v.Trim(); n.StationsChanged(); });
            Button(_confirmStation == i ? "CLICK AGAIN TO REMOVE" : "REMOVE THIS STATION", () =>
            {
                if (_confirmStation != i) { _confirmStation = i; Show("station:" + i); return; }
                _confirmStation = -1;
                n.Stations.RemoveAt(i);
                n.StationsChanged();
                Show("stations");
            });
            Divider();
            Button("BACK", () => { _confirmStation = -1; Show("stations"); });
        }

        // ------------------------------------------------------------------ her Ollama model, and her eyes

        static List<Together.AI.OllamaModels.Model> _ollama;
        static string _ollamaFor;
        static bool _ollamaLoading;
        static float _ollamaTriedAt = -99f;

        /// <summary>The models her Ollama has, each with what it can do; and, when the one she thinks with can't see, the
        /// one that describes pictures to her.</summary>
        void OllamaRows(Together.AI.AiSpawner.Settings ai)
        {
            if ((_ollamaFor != ai.ollama || (_ollama == null && Time.unscaledTime - _ollamaTriedAt > 10f)) && !_ollamaLoading)
            {
                _ollamaLoading = true;
                _ollamaTriedAt = Time.unscaledTime;
                string url = ai.ollama;
                LoadOllama(url);
            }
            if (_ollama == null || _ollamaFor != ai.ollama)
            {
                // still asking, or Ollama isn't there: the name can be typed
                Edit(_ollamaLoading ? "MODEL (asking Ollama…)" : "MODEL (Ollama not found)", () => ai.model, v => { ai.model = v.Trim(); Together.AI.AiSpawner.Save(); });
                return;
            }
            var list = _ollama;
            var mine = list.FirstOrDefault(m => m.name == ai.model);
            void Step(int by)
            {
                if (list.Count == 0) return;
                int i = list.FindIndex(m => m.name == ai.model);
                ai.model = list[((i < 0 ? 0 : i + by) % list.Count + list.Count) % list.Count].name;
                Together.AI.AiSpawner.Save();
                Show("ai");
            }
            Choice("MODEL", () => list.Count == 0 ? "No models in Ollama" : mine != null ? $"{mine.name}  ({mine.Tags})" : ai.model + "  (not in Ollama)",
                () => Step(-1), () => Step(1), () => Step(1));
            if (mine != null && mine.Sees) return;      // she sees for herself
            var eyes = list.Where(m => m.Sees).ToList();
            void StepEyes(int by)
            {
                // "none", then each model that can see
                var names = new List<string> { "" }; names.AddRange(eyes.Select(m => m.name));
                int i = names.IndexOf(ai.eyes ?? "");
                ai.eyes = names[((i < 0 ? 0 : i + by) % names.Count + names.Count) % names.Count];
                Together.AI.AiSpawner.Save();
                Show("ai");
            }
            Choice("HER EYES", () => eyes.Count == 0 ? "No model here can see pictures"
                    : string.IsNullOrEmpty(ai.eyes) ? "None: she can't see pictures"
                    : $"{ai.eyes}  (tells her what's in pictures)",
                () => StepEyes(-1), () => StepEyes(1), () => StepEyes(1));
        }

        async void LoadOllama(string url)
        {
            var got = await Together.AI.OllamaModels.List(url);
            _ollama = got;
            _ollamaFor = url;
            _ollamaLoading = false;
            if (this != null && _page == "ai") Show("ai");
        }

        /// <summary>Ollama or Claude Code, with a sensible model for each.</summary>
        void ToggleMind(Together.AI.AiSpawner.Settings ai, int step = 1)
        {
            // Ollama, Claude through the Anthropic API, Claude Code (only where it is installed), round and round
            var order = new List<string> { "ollama", "api" };
            if (Together.AI.AiAgent.ClaudeExe() != null) order.Add("claude");
            int at = Mathf.Max(0, order.IndexOf(ai.mind));
            ai.mind = order[((at + step) % order.Count + order.Count) % order.Count];
            if (ai.mind == "ollama") { if (!ai.model.Contains(':')) ai.model = "qwen3.5:4b"; }
            else if (ai.mind == "api") { if (!ai.model.StartsWith("claude-")) ai.model = Together.AI.AiAgent.ApiDefaultModel; }
            else if (ai.model.Contains(':') || ai.model.StartsWith("claude-")) ai.model = "sonnet";
            Together.AI.AiSpawner.Save();
            Show("ai");
        }

        static string Shorten(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return "No address yet";
            var u = url.Replace("https://", "").Replace("http://", "");
            return u.Length > 26 ? u.Substring(0, 25) + "…" : u;
        }

        int _aiSlot;
        string _customFrom = "controls";

        /// <summary>The page a page was opened from (where Escape and BACK lead).</summary>
        string Parent(string page)
        {
            if (page == "relay" || page == "controls") return "settings";
            if (page == "access") return "player";
            if (page == "ais" || page == "shop" || page == "tv" || page == "stations") return "world";
            if (page == "ai") return "ais";
            if (page == "custom") return _customFrom;
            if (page.StartsWith("station:")) return "stations";
            if (page.StartsWith("custom:")) return "custom";
            return "main";
        }

        string CompanionsSummary()
        {
            var here = new List<string>();
            for (int i = 0; i < Together.AI.AiSpawner.Slots; i++) if (Together.AI.AiSpawner.RunningSlot(i)) here.Add(Together.AI.AiSpawner.Slot(i).name);
            return here.Count == 0 ? "No companion is here" : string.Join(", ", here) + (here.Count == 1 ? " is here" : " are here");
        }

        static Together.Build.StreetDoc.Plot ShopPlot() => Together.Build.Street.Doc?.plots.FirstOrDefault(p => p.shop);

        /// <summary>The clock turns the day, or the light stays as it is set.</summary>
        void DayRow(NetGame n)
        {
            Button("DAY AND NIGHT", () =>
            {
                if (n != null && n.InRoom && !n.IsHost) return;
                var moods = FindFirstObjectByType<Together.World.MoodController>();
                Together.World.DayCycle.On = !Together.World.DayCycle.On;
                if (moods != null) moods.Pick(Together.World.DayCycle.On ? "auto" : moods.Current ?? "day");
                Show("world");
            }, () =>
            {
                if (n != null && n.InRoom && !n.IsHost) return "Set by the host";
                var moods = FindFirstObjectByType<Together.World.MoodController>();
                if (!Together.World.DayCycle.On) return "Off: it stays " + (moods != null && moods.Current != null ? moods.Current : "day");
                return moods != null && moods.Held != null ? "Held at " + moods.Held : "A day in each hour";
            });
        }

        int _confirmForget = -1;      // (whose memory is one click from being wiped: a companion's slot, or 99 for the shopkeeper)

        async void FetchMemoryModel()
        {
            Toasts.Say("sparkle", $"Fetching the memory model ({Together.AI.MemoryStore.Model}) into Ollama: a few hundred megabytes, once.", "memory");
            string said = await Together.AI.MemoryStore.Fetch();
            Toasts.Say("sparkle", said, "memory");
        }

        string ShopSummary()
        {
            var p = ShopPlot();
            if (p == null) return "No store on the street";
            return p.name + ", " + StoreStaffSaid().Replace("Nobody yet", "nobody working there yet");
        }

        static string StoreStaffSaid()
        {
            var staff = Together.Build.NpcDoc.WorkingAt(Together.Build.NpcDoc.Store).Select(x => x.name).ToList();
            return staff.Count == 0 ? "Nobody yet" : string.Join(", ", staff);
        }

        static string PeopleSummary()
        {
            int n = Together.Build.NpcDoc.All.Count;
            return n == 0 ? "Nobody yet: make someone" : n == 1 ? Together.Build.NpcDoc.All[0].name : n + " people: " + string.Join(", ", Together.Build.NpcDoc.All.Take(4).Select(x => x.name)) + (n > 4 ? "..." : "");
        }

        void RenameShop(string name)
        {
            name = (name ?? "").Trim();
            var now = ShopPlot();
            if (now == null) { Say("There is no store on the street yet: make a plot the supermarket in the street's build mode."); return; }
            if (name.Length == 0 || name == now.name) return;
            var doc = Together.Build.Street.Editable();
            var p = doc.plots.FirstOrDefault(x => x.id == now.id);
            if (p == null) return;
            p.name = name.Length > 40 ? name.Substring(0, 40) : name;
            if (!Together.Build.Street.Commit(doc)) Say("Only the host can rename the store.");
        }

        string PageHint()
        {
            if (_page == "update") return Updater.Instance != null ? Updater.Instance.PageWords() : null;
            if (_page == "help") return "Type a word to search. The up and down arrows change the page; the wheel scrolls the list or the page.";
            if (_page == "player") return "About you: your name and body, how you move, see and are heard.";
            if (_page == "world" && _net == null) return "The people, the store, the TV and the radio are set while you play: press " + Controls.Describe(Controls.Get("menu")[0]) + ", then World Settings.";
            if (_page == "world") return "The world everyone in the room shares: who lives in it, its store, what is playing.";
            if (_page == "settings") return "The game on this computer: sound, screen, mouse, keys, and where rooms are found.";
            if (_page == "ais") return "Up to " + Together.AI.AiSpawner.Slots + " companions can be here at once, each with her own name, body, voice, mind and personality. Memory: everything they and the shopkeeper keep is kept for good, and what bears on the moment comes back to them.";
            if (_page == "shop") return "The store's own hours, as 09:00. Its people keep their own working day inside them; the same two times for the break means no break. Who works there is chosen in People.";
            if (_page == "stations") return _net.CanEditStations ? "Look at a radio and press " + Controls.Describe(Controls.Get("use")[0]) + " to change its station. Paste a stream address (MP3, AAC, .m3u, .pls)." : "These are the host's stations. Only the host can change the list.";
            if (_page.StartsWith("station:")) return "The address of an internet radio stream, for example from the station's website or radio-browser.info.";
            if (_page == "controls") return "Click a row to change its key  ·  right-click for its second key  ·  Delete clears the second key";
            if (_page.StartsWith("custom:")) return "Steps run one after another when you press the button. Left and right change a step. Mute, send out and ban are for the host of a room: type a name, or leave it empty for the person you are looking at.";
            if (_page == "custom") return "Your own buttons: say a line, do an emote, press other controls, or all of those in turn.";
            return null;
        }

        static float Step(float v, float d) => Mathf.Clamp01(Mathf.Round((v + d) * 10f) / 10f);
        static string Percent(float v) => Mathf.RoundToInt(v * 100) + "%";

        void SetMic(bool open)
        {
            Mine.OpenMic = open;
        }

        void StepTts(int dir)
        {
            var a = Accessibility.Instance;
            var order = Accessibility.TtsOrder;
            int at = Mathf.Max(0, System.Array.IndexOf(order, a.ttsKind));
            var k = order[(at + dir + order.Length) % order.Length];
            if (k == Accessibility.TtsKind.Custom) a.ttsKind = k;
            else a.ChooseTts(k);
            a.Save();
            Show("access");
        }

        string RelaySummary()
        {
            return string.IsNullOrWhiteSpace(Mine.Relay) ? "Not set" : (Mine.Relay == "127.0.0.1" ? "This PC" : Mine.Relay) + ":" + Mine.Port;
        }

        void Remember()
        {
            if (_net == null) return;      // (at the start menu Mine keeps each as it is changed)
            PlayerPrefs.SetString("tg.relay", _net.relayAddress);
            PlayerPrefs.SetInt("tg.port", _net.relayPort);
            PlayerPrefs.SetString("tg.key", _net.relayKey);
            PlayerPrefs.SetString("tg.name", _net.playerName);
            PlayerPrefs.Save();
        }

        /// <summary>Beside Play while my avatar is loading.</summary>
        string AvatarWait() => _net != null && _net.AvatarLoading ? "avatar loading…" : "";

        /// <summary>Starts now, or as soon as my avatar has loaded (nobody starts the game without their body).</summary>
        void WhenAvatarReady(Action start)
        {
            if (_net == null || !_net.AvatarLoading) { start(); return; }
            _whenAvatarReady = start;
            Say("Your avatar is still loading: the game starts the moment it's in.");
        }

        void PlayNow()
        {
            Close();
            if (_net == null) GameScene.Play(""); else LoadingScreen.Begin("start");      // (the loading screen waits for my avatar too)
        }

        /// <summary>Coming in from the start menu didn't work out (a code nobody has, a relay that doesn't answer): the menu over my own house, saying why.</summary>
        public void CouldNot(bool join, string why) { Open(true); Show(join ? "join" : "main"); Say(why, 14f); }
        /// <summary>For the test: what the menu says at the bottom; a press of Play, Host or Join.</summary>
        public string Said => _said;
        public void TestPlay(string what) { if (what == "host") HostNow(); else if (what == "join" || what == "wrong") JoinNow(); else PlayNow(); }
        /// <summary>The game's scene is about to come: it has captions of its own.</summary>
        public void Leaving() { if (_words != null) Destroy(_words); _words = null; }
        /// <summary>My avatar is on its way onto the menu.</summary>
        public bool PreviewBusy => _previewLoading != null;

        void HostNow()
        {
            if (string.IsNullOrWhiteSpace(Mine.Key) || string.IsNullOrWhiteSpace(Mine.Relay)) { Show("relay"); Say("Set the relay address and key first."); return; }
            if (_net == null) { Close(); GameScene.Play("host"); return; }
            if (_net.AvatarLoading) { WhenAvatarReady(HostNow); return; }
            _net.Host();
            _waitingFor = "host";
        }

        void JoinNow()
        {
            if (string.IsNullOrWhiteSpace(Mine.Key) || string.IsNullOrWhiteSpace(Mine.Relay)) { Show("relay"); Say("Set the relay address and key first."); return; }
            if (Mine.Code.Trim().Length < 4) { Say("Type the invite code you were given."); return; }
            if (_net == null) { Close(); GameScene.Play("join", Mine.Code.Trim()); return; }
            if (_net.AvatarLoading) { WhenAvatarReady(JoinNow); return; }
            _net.Join();
            _waitingFor = "join";
        }

        string _waitingFor;
        float _sayUntil;
        string _said;

        void Say(string s, float secs = 5f)
        {
            _said = s;
            _sayUntil = Time.unscaledTime + secs;
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ avatar choice

        string AvatarName() => string.IsNullOrWhiteSpace(Mine.Avatar) ? "None" : Path.GetFileNameWithoutExtension(Mine.Avatar);

        void StepAvatar(int dir)
        {
            var list = NetGame.AvatarChoices(); string now = Mine.Avatar;
            if (!string.IsNullOrWhiteSpace(now) && !list.Contains(now)) list.Insert(0, now);
            if (list.Count == 0) { Say("Put .vrm files in " + NetGame.AvatarFolder + ", or click to pick a file."); return; }
            int i = list.IndexOf(now);
            i = (i + dir + list.Count) % list.Count;
            UseAvatar(list[i]);
        }

        void PickAvatarFile()
        {
            string path = Together.Platform.PickFile("Choose your avatar", "VRM avatar (*.vrm)\0*.vrm\0\0", "vrm", NetGame.AvatarFolder);
            if (!string.IsNullOrEmpty(path)) UseAvatar(path);
        }

        void UseAvatar(string path)
        {
            Mine.Avatar = path;
            Refresh();
            RefreshPreview();
        }

        async void RefreshPreview()
        {
            EnsurePreviewStage();
            _previewCam.enabled = IsOpen;
            string path = Mine.Avatar;
            if (path == _previewPath && _previewBody != null) return;
            if (_previewLoading == path) return;
            _previewPath = path;
            _previewLoading = path;
            if (_previewBody != null) { Destroy(_previewBody.gameObject); _previewBody = null; }
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) { _preview.enabled = false; _previewLoading = null; Debug.Log("[Menu] no avatar to preview: " + path); return; }
            var body = await AvatarBody.LoadAsync(File.ReadAllBytes(path), "preview", AvatarBody.Whose.Mine);
            if (_previewLoading == path) _previewLoading = null;
            if (this == null) { if (body != null) Destroy(body.gameObject); return; }
            if (body == null || _previewPath != path) { if (body != null) Destroy(body.gameObject); return; }
            _previewBody = body; body.transform.SetParent(transform, true);      // (it goes along into the game: there it stands by for the menu on Esc)
            Debug.Log("[Menu] preview avatar loaded, eye height " + body.EyeHeight);
            body.transform.position = PreviewSpot;
            body.transform.rotation = Quaternion.Euler(0, 200f, 0);
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;
            _preview.enabled = true;
            float h = body.EyeHeight + 0.15f;
            _previewCam.transform.position = PreviewSpot + new Vector3(0, h * 0.56f, -h * 2.35f);
            _previewCam.transform.LookAt(PreviewSpot + new Vector3(0, h * 0.53f, 0));
        }

        void EnsurePreviewStage()
        {
            if (_previewCam != null) return;
            _previewTex = new RenderTexture(760, 1000, 24, RenderTextureFormat.ARGB32);
            var camGo = new GameObject("Avatar Preview Camera");
            camGo.transform.SetParent(transform, false);
            _previewCam = camGo.AddComponent<Camera>();
            _previewCam.cullingMask = 1 << PreviewLayer;
            _previewCam.clearFlags = CameraClearFlags.SolidColor;
            _previewCam.backgroundColor = new Color(0, 0, 0, 0);
            _previewCam.fieldOfView = 30;
            _previewCam.targetTexture = _previewTex;
            _previewCam.nearClipPlane = 0.05f;
            _previewCam.useOcclusionCulling = false;      // the room's baked occlusion knows nothing of this corner
            var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            _preview.texture = _previewTex;
            var lightGo = new GameObject("Avatar Preview Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.rotation = Quaternion.Euler(30, 160, 0);
            _previewLight = lightGo.AddComponent<Light>();
            _previewLight.type = LightType.Directional;
            _previewLight.color = new Color(1f, 0.93f, 0.95f);
            _previewLight.intensity = 1.4f;
            _previewLight.cullingMask = 1 << PreviewLayer;
            HideCorner();
        }
        /// <summary>The room's cameras never see the preview corner (called again when the game's scene, and its cameras, come).</summary>
        void HideCorner() { foreach (var cam in Camera.allCameras) if (cam != _previewCam) cam.cullingMask &= ~(1 << PreviewLayer); }

        // ------------------------------------------------------------------ row building

        Row Add(Row r)
        {
            _rows.Add(r);
            var go = new GameObject(r.divider ? "Divider" : r.label);
            r.rt = go.AddComponent<RectTransform>();
            r.rt.SetParent(_column, false);
            r.rt.anchorMin = r.rt.anchorMax = new Vector2(0, 1);
            r.rt.pivot = new Vector2(0, 1);
            if (r.divider)
            {
                r.rt.sizeDelta = new Vector2(RowW, 2);
                var line = go.AddComponent<Image>();
                line.color = new Color(1f, 0.8f, 0.95f, 0.35f);
                line.raycastTarget = false;
                return r;
            }
            r.rt.sizeDelta = new Vector2(RowW, RowH);
            r.plate = go.AddComponent<Image>();
            r.plate.sprite = MenuArt.Plate;
            r.plate.type = Image.Type.Sliced;
            r.plate.color = RowColour;

            r.labelText = MakeText(go.transform, r.label, 34, TextAnchor.MiddleLeft, TextColour);
            Fill(r.labelText.rectTransform, 22, 0);
            r.labelText.text = Squeeze(r.labelText, r.label, RowW - Pad * 2, 34, 22);      // (a name too long for the row is set smaller, then cut)
            r.labelW = Width(r.labelText, r.labelText.text);
            Fatten(r.labelText);
            r.labelShadow = r.labelText.gameObject.AddComponent<Shadow>();
            r.labelShadow.effectColor = ShadowColour;
            r.labelShadow.effectDistance = new Vector2(2.5f, -2.5f);
            r.labelShadow.enabled = false;

            if (r.value != null || r.editable)
            {
                r.valueText = MakeText(go.transform, "", 32, TextAnchor.MiddleRight, ValueColour);
                Fill(r.valueText.rectTransform, 22, 22);
                Fatten(r.valueText);
                r.valueShadow = r.valueText.gameObject.AddComponent<Shadow>();
                r.valueShadow.effectColor = ShadowColour;
                r.valueShadow.effectDistance = new Vector2(2f, -2f);
                r.valueShadow.enabled = false;
            }
            if (r.editable)
            {
                var input = go.AddComponent<InputField>();
                input.textComponent = r.valueText;
                input.targetGraphic = r.plate;
                input.transition = Selectable.Transition.None;
                input.lineType = InputField.LineType.SingleLine;
                input.characterLimit = 120;
                input.customCaretColor = true;
                input.caretColor = Color.white;
                input.selectionColor = new Color(1f, 0.6f, 0.85f, 0.5f);
                if (r.secret) input.contentType = InputField.ContentType.Password;
                input.text = r.getText() ?? "";
                var row = r;
                input.onEndEdit.AddListener(v => { row.setText(v); Refresh(); });
                r.input = input;
            }
            else
            {
                var trig = go.AddComponent<EventTrigger>();
                var row = r;
                Hook(trig, EventTriggerType.PointerClick, e =>
                {
                    var pe = (PointerEventData)e;
                    if (pe.button == PointerEventData.InputButton.Right && row.left != null) row.left();
                    else Activate(row);
                });
            }
            var enter = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var me = r;
            Hook(enter, EventTriggerType.PointerEnter, _ => { _selected = _rows.IndexOf(me); Highlight(); });
            return r;
        }

        static void Fatten(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(t.color.r, t.color.g, t.color.b, 0.9f);
            o.effectDistance = new Vector2(0.9f, -0.9f);
            o.useGraphicAlpha = true;
        }

        static void Hook(EventTrigger trig, EventTriggerType type, Action<BaseEventData> act)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(e => act(e));
            trig.triggers.Add(entry);
        }

        static void Fill(RectTransform rt, float left, float right)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, 0);
            rt.offsetMax = new Vector2(-right, 0);
        }

        void Button(string label, Action click, Func<string> value = null) => Add(new Row { label = label, click = click, value = value });
        void Divider() => Add(new Row { divider = true });
        void Edit(string label, Func<string> get, Action<string> set, bool secret = false) =>
            Add(new Row { label = label, editable = true, getText = get, setText = set, secret = secret });
        void Toggle(string label, Func<bool> get, Action<bool> set) =>
            Add(new Row { label = label, value = () => get() ? "On" : "Off", click = () => set(!get()), left = () => set(!get()), right = () => set(!get()) });
        void Choice(string label, Func<string> value, Action left, Action right, Action click) =>
            Add(new Row { label = label, value = value, left = left, right = right, click = click ?? right });

        void Place()
        {
            float y = 0;
            foreach (var r in _rows)
            {
                if (r.divider) { y -= 8; r.rt.anchoredPosition = new Vector2(0, y); y -= 2 + 14; continue; }
                r.rt.anchoredPosition = new Vector2(0, y);
                y -= r.h + Gap;
            }
            _contentH = -y + 16;
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _contentH - ViewH));
            _column.anchoredPosition = new Vector2(14, -8 + _scroll);
        }

        const float Pad = 22, Between = 20, Second = 40;

        static float Width(Text t, string s)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            return t.cachedTextGeneratorForLayout.GetPreferredWidth(s, t.GetGenerationSettings(Vector2.zero)) / t.pixelsPerUnit + 3f;      // (+ its outline)
        }

        /// <summary>Makes a line fit a width: at its own size if it can, smaller if it must, and only then cut short.</summary>
        static string Squeeze(Text t, string s, float room, int size, int smallest)
        {
            s ??= "";
            t.fontSize = size;
            float w = Width(t, s);
            if (w <= room) return s;
            t.fontSize = Mathf.Max(smallest, Mathf.FloorToInt(size * room / w));
            while (t.fontSize > smallest && Width(t, s) > room) t.fontSize--;
            if (Width(t, s) <= room) return s;
            int keep = s.Length;
            while (keep > 1 && Width(t, s.Substring(0, keep).TrimEnd() + "…") > room) keep--;
            return s.Substring(0, keep).TrimEnd() + "…";
        }

        /// <summary>Lays one row out for what it is set to just now: beside its name if there is room, and on a line of
        /// its own underneath if there isn't, so the two never run into each other. True if the row changed height.</summary>
        bool Fit(Row r, string v)
        {
            if (r.valueText == null) return false;
            v ??= "";
            if (v == r.fitted) return false;
            r.fitted = v;
            bool was = r.two;
            string measured = r.input != null && r.secret ? new string('•', v.Length) : v;
            r.valueText.fontSize = 32;
            float beside = RowW - Pad * 2 - r.labelW - Between;
            r.two = Width(r.valueText, measured) > beside;
            r.h = r.two ? RowH + Second : RowH;
            r.rt.sizeDelta = new Vector2(RowW, r.h);
            var label = r.labelText.rectTransform; var value = r.valueText.rectTransform;
            if (!r.two)
            {
                label.offsetMin = new Vector2(Pad, 0); label.offsetMax = Vector2.zero;
                value.offsetMin = new Vector2(Pad + r.labelW + Between, 0); value.offsetMax = new Vector2(-Pad, 0);
            }
            else
            {
                label.offsetMin = new Vector2(Pad, Second - 4); label.offsetMax = Vector2.zero;
                value.offsetMin = new Vector2(Pad, 6); value.offsetMax = new Vector2(-Pad, -(RowH - 10));
            }
            // (a box being typed in shows as much as fits by itself; anything else is set smaller, then cut, if even a
            // whole line is not enough)
            if (r.input == null) r.valueText.text = Squeeze(r.valueText, v, r.two ? RowW - Pad * 2 : beside, 32, 22);
            return was != r.two;
        }

        void Layout()
        {
            Place();
            Refresh();
        }

        void Refresh()
        {
            bool moved = false;
            foreach (var r in _rows)
            {
                if (r.divider) continue;
                if (r.input != null)
                {
                    if (!r.input.isFocused)
                    {
                        string t = r.getText() ?? "";
                        if (r.input.text != t) r.input.text = t;
                    }
                    moved |= Fit(r, r.input.text);
                }
                else if (r.valueText != null) moved |= Fit(r, r.value != null ? Units.Text(r.value()) : "");
            }
            if (moved) Place();
        }

        void Activate(Row r)
        {
            if (r == null || r.divider) return;
            if (r.input != null) { r.input.Select(); r.input.ActivateInputField(); return; }
            r.click?.Invoke();
            if (_rows.Contains(r)) Refresh();
        }

        void Highlight(bool reveal = false)
        {
            if (reveal && _selected >= 0 && _selected < _rows.Count)
            {
                float top = -_rows[_selected].rt.anchoredPosition.y;
                if (top < _scroll) _scroll = top;
                if (top + _rows[_selected].h + 12 > _scroll + ViewH) _scroll = top + _rows[_selected].h + 12 - ViewH;
                _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _contentH - ViewH));
                _column.anchoredPosition = new Vector2(14, -8 + _scroll);
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.divider) continue;
                bool hot = i == _selected;
                r.plate.color = hot ? RowHot : RowColour;
                r.labelText.color = hot ? Color.white : TextColour;
                r.labelShadow.enabled = hot;
                if (r.valueShadow != null) r.valueShadow.enabled = hot;
                r.rt.localScale = hot ? new Vector3(1.012f, 1.03f, 1) : Vector3.one;
            }
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            var kb = Keyboard.current;
            if (PeopleScreen.IsOpen || BigMap.IsOpen) return;      // (the People screen, or the map, has the keys while it is up)
            if (IsOpen && Capturing) { UpdateCapture(); return; }
            bool menuKey = (kb != null && kb.escapeKey.wasPressedThisFrame) || Controls.DownAlways("menu");
            if (menuKey && !IsOpen && Together.Net.NetGame.ChatHasKeys) menuKey = false;      // (Esc puts the chat box away; a letter is a letter)
            if (menuKey && !IsOpen && LoadingScreen.Up) menuKey = false;      // (not while it is getting ready)
            if (menuKey && !(IsOpen && _rows.Any(r => r.input != null && r.input.isFocused)))
            {
                if (!IsOpen) { if (_inGameAllowed() && !Together.Build.BuildMode.Active && !FramePicker.IsOpen) Open(true); }
                else if (_page != "main") Show(Parent(_page));
                else if (_inGame) Close();
            }
            ShotForTest();
            WalkForTest();
            if (_whenAvatarReady != null && _net != null && !_net.AvatarLoading && IsOpen) { var go = _whenAvatarReady; _whenAvatarReady = null; go(); }
            if (!IsOpen) return;
            // a newer version found while the start menu is up: offered once, on its own page
            if (!_inGame && _page == "main" && Updater.Instance != null && Updater.Instance.TakeOffer()) Show("update");
            if (_previewNote != null) _previewNote.text = _previewLoading != null || (_net != null && _net.AvatarLoading && _previewBody == null) ? "Loading your avatar…" : "";

            _backdrop.uvRect = new Rect(Time.unscaledTime * 0.012f, Time.unscaledTime * 0.008f, 1920f / 512f, 1080f / 512f);
            if (_previewBody != null) _previewBody.transform.rotation = Quaternion.Euler(0, 200f + Mathf.Sin(Time.unscaledTime * 0.4f) * 28f, 0);

            _help.Tick();
            bool typing = _page == "help";      // (the Help page has its own keys)
            foreach (var r in _rows) if (r.input != null && r.input.isFocused) typing = true;
            if (kb != null && !typing)
            {
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Move(1);
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Move(-1);
                var row = _selected < _rows.Count ? _rows[_selected] : null;
                if (row != null)
                {
                    if ((kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) && row.left != null) { row.left(); Refresh(); }
                    if ((kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) && row.right != null) { row.right(); Refresh(); }
                    if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Activate(row);
                    if ((kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) && row.actionId != null)
                    {
                        var b = Controls.Get(row.actionId);
                        Controls.Set(row.actionId, b[1].IsSet ? 1 : 0, Controls.Bind.None);
                        Refresh();
                    }
                }
            }

            var wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > 0.1f && _contentH > ViewH)
            {
                _scroll = Mathf.Clamp(_scroll - Mathf.Sign(wheel) * (RowH + Gap), 0, _contentH - ViewH);
                _column.anchoredPosition = new Vector2(14, -8 + _scroll);
            }

            // finish hosting / joining
            if (_waitingFor != null && _net != null && _net.InRoom)
            {
                bool start = !_inGame, join = _waitingFor == "join";
                _waitingFor = null;
                Close();
                if (join) LoadingScreen.Begin("join");      // (their house comes over)
                else if (start) LoadingScreen.Begin("start");
            }
            string status = Time.unscaledTime < _sayUntil ? _said : PageHint() ?? (_net != null ? _net.Status : null);
            var a = Accessibility.Instance;
            if (a != null && !string.IsNullOrEmpty(a.Status) && _page == "access") status = a.Status;
            _status.text = status ?? "";
            if (Time.frameCount % 15 == 0 || _page == "controls") Refresh();
        }

        Func<bool> _inGameAllowed = () => true;

        // test only: -tg-menushot <file> opens the menu, then the relay page, and takes pictures
        int _shot = -1;
        float _shotClock;
        bool _walked; float _walkClock;

        /// <summary>Test (-tg-menutest): opens every page and measures every row: does its name fit, does what it is set
        /// to fit, and do the two keep clear of each other.</summary>
        void WalkForTest()
        {
            if (_walked || Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-menutest") < 0) return;
            _walkClock += Time.unscaledDeltaTime;
            if (_walkClock < 12f) return;
            _walked = true;
            int wrong = 0;
            Open(false);
            foreach (string page in new[] { "main", "join", "player", "access", "custom", "world", "ais", "ai", "shop", "tv", "stations", "settings", "controls", "relay" })
            {
                for (int slot = 0; slot < (page == "ai" ? Together.AI.AiSpawner.Slots : 1); slot++)
                {
                    _aiSlot = slot;
                    Show(page);
                    int two = 0, bad = 0;
                    foreach (var r in _rows)
                    {
                        if (r.divider) continue;
                        float room = RowW - Pad * 2 + 0.5f;
                        float lw = Width(r.labelText, r.labelText.text);
                        string said = null;
                        if (lw > room) said = $"its name is {lw:0} wide in a row with room for {room:0}";
                        if (r.valueText != null && r.input == null)
                        {
                            float vw = Width(r.valueText, r.valueText.text);
                            if (r.two) { two++; if (vw > room) said = $"what it is set to is {vw:0} wide on its own line of {room:0}"; }
                            else if (lw + Between + vw > room) said = $"name {lw:0} + set to {vw:0} don't fit side by side in {room:0}";
                        }
                        else if (r.input != null && r.two) two++;
                        if (said != null) { bad++; wrong++; Debug.Log($"[MenuTest] WRONG on {page}: {r.label}: {said}"); }
                    }
                    Debug.Log($"[MenuTest] {page}{(page == "ai" ? " " + (slot + 1) : "")}: {_rows.Count(r => !r.divider)} rows, {two} on two lines, {bad} wrong");
                }
            }
            Close();
            Debug.Log($"[MenuTest] done: {wrong} wrong");
        }

        void ShotForTest()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tg-menushot");
            if (i < 0 || i + 1 >= args.Length || _shot >= 3) return;
            _shotClock += Time.unscaledDeltaTime;
            string path = args[i + 1];
            if (_shot < 0) { _shot = 0; Open(false); return; }
            if (_shot == 0 && _shotClock > 14f)
            {
                _selected = 4; Highlight(); ScreenCapture.CaptureScreenshot(path); _shot = 1;
            }
            else if (_shot == 1 && _shotClock > 15f) { Show("settings"); _shot = 2; }
            else if (_shot == 2 && _shotClock > 16f) { ScreenCapture.CaptureScreenshot(path.Replace(".png", "_settings.png")); _shot = 3; }
        }

        static void FlipFlips() => Settings.FlipView = !Settings.FlipView;
        static void LeanFlips() => Settings.CameraLean = !Settings.CameraLean;
        static void CineFlips() => Settings.CineAuto = !Settings.CineAuto;

        void Move(int dir)
        {
            int n = _rows.Count;
            for (int k = 0; k < n; k++)
            {
                _selected = (_selected + dir + n) % n;
                if (!_rows[_selected].divider) break;
            }
            Highlight(true);
        }
    }

    /// <summary>Player settings that live outside the network and accessibility code.</summary>
    public static class Settings
    {
        /// <summary>The way I walk: 0 the usual, then the girly sets (AvatarBody.Walks).</summary>
        public static int Walk
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("tg.walk", 0), 0, Together.Avatars.AvatarBody.Walks.Length - 1);
            set => PlayerPrefs.SetInt("tg.walk", (value + Together.Avatars.AvatarBody.Walks.Length) % Together.Avatars.AvatarBody.Walks.Length);
        }

        /// <summary>First person: the view turns over with me in a flip and when I fall (off: it stays level, for anyone it makes queasy).</summary>
        public static bool FlipView
        {
            get => PlayerPrefs.GetInt("tg.flipview", 1) == 1;
            set => PlayerPrefs.SetInt("tg.flipview", value ? 1 : 0);
        }

        /// <summary>The view leans a little with what I ride or fly (off: it stays level). Read every frame, so it is kept here.</summary>
        static int _cameraLean = -1;
        public static bool CameraLean
        {
            get { if (_cameraLean < 0) _cameraLean = PlayerPrefs.GetInt("tg.cameralean", 1); return _cameraLean == 1; }
            set => PlayerPrefs.SetInt("tg.cameralean", _cameraLean = value ? 1 : 0);
        }

        /// <summary>The cinematic camera comes on by itself when the autopilot has held a course for a while (her answer of 2026-12-24); off: only with its key.</summary>
        public static bool CineAuto
        {
            get => PlayerPrefs.GetInt("tg.cineauto", 1) == 1;
            set => PlayerPrefs.SetInt("tg.cineauto", value ? 1 : 0);
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat("tg.volume", 0.8f);
            set { PlayerPrefs.SetFloat("tg.volume", value); AudioListener.volume = value; }
        }

        /// <summary>How loud footsteps are, everyone's and mine (0 is none).</summary>
        public static float Footsteps
        {
            get => PlayerPrefs.GetFloat("tg.footsteps", 0.8f);
            set => PlayerPrefs.SetFloat("tg.footsteps", value);
        }

        /// <summary>How loud the land itself is: wind and rain, water, leaves, crickets (0 is none).</summary>
        public static float WeatherVolume
        {
            get => PlayerPrefs.GetFloat("tg.weather", 0.5f);
            set => PlayerPrefs.SetFloat("tg.weather", value);
        }

        public static float VoiceVolume
        {
            get => PlayerPrefs.GetFloat("tg.voicevol", 1f);
            set => PlayerPrefs.SetFloat("tg.voicevol", value);
        }

        public static float MouseSpeed
        {
            get => PlayerPrefs.GetFloat("tg.mouse", 1f);
            set
            {
                PlayerPrefs.SetFloat("tg.mouse", value);
                var me = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
                if (me != null) me.lookSensitivity = 0.09f * value;
            }
        }

        public static void Apply()
        {
            AudioListener.volume = Volume;
            MouseSpeed = MouseSpeed;
        }
    }

    /// <summary>The Windows "open file" dialog.</summary>
    public static class FilePicker
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        class OpenFileName
        {
            public int structSize = Marshal.SizeOf(typeof(OpenFileName));
            public IntPtr dlgOwner = IntPtr.Zero;
            public IntPtr instance = IntPtr.Zero;
            public string filter;
            public string customFilter;
            public int maxCustFilter;
            public int filterIndex;
            public string file;
            public int maxFile;
            public string fileTitle;
            public int maxFileTitle;
            public string initialDir;
            public string title;
            public int flags;
            public short fileOffset;
            public short fileExtension;
            public string defExt;
            public IntPtr custData = IntPtr.Zero;
            public IntPtr hook = IntPtr.Zero;
            public string templateName;
            public IntPtr reservedPtr = IntPtr.Zero;
            public int reservedInt;
            public int flagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetOpenFileName([In, Out] OpenFileName ofn);

        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        /// <summary>The game's own window (asked on the main thread): a dialog that belongs to it opens in front of it.</summary>
        public static IntPtr GameWindow() { try { return GetActiveWindow(); } catch (Exception) { return IntPtr.Zero; } }
        public static IntPtr Owner = IntPtr.Zero;

        public static string Open(string title, string filter, string startIn)
        {
            try
            {
                Directory.CreateDirectory(startIn);
                var ofn = new OpenFileName
                {
                    dlgOwner = Owner,
                    filter = filter,
                    file = new string('\0', 1024),
                    maxFile = 1024,
                    fileTitle = new string('\0', 256),
                    maxFileTitle = 256,
                    initialDir = startIn,
                    title = title,
                    flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008,   // explorer, file must exist, path must exist, keep folder
                };
                return GetOpenFileName(ofn) ? ofn.file.TrimEnd('\0') : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
