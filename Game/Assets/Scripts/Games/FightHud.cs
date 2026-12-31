using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Player;
using Together.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Games
{
    /// <summary>
    /// A paint fight on the screen. The Paint fight key opens a panel worked with the arrow keys: with no fight open,
    /// the game, the place and the rules to open a lobby with; in a lobby, who is waiting, your own gun, and (for
    /// whoever opened it) the rules still, and Start. During a fight: a line at the top with the game, the time left
    /// and the score; in the middle the count before it begins, who tagged you and when you are back, and warnings;
    /// at the right what has just happened; and the whole table of scores while the Scores key is held.
    /// </summary>
    public class FightHud : MonoBehaviour
    {
        static FightHud _one;
        Look.Line _top, _mid, _feed, _wait;
        GameObject _panel, _scores, _black;
        readonly Text[] _rowWords = new Text[14];
        Text _panelTitle, _panelSide, _panelFoot, _scoreTitle, _scoreNames, _scoreNums, _blackWords;
        RectTransform _mark;

        /// <summary>The panel: shut, setting a new fight up, or in the lobby / the fight.</summary>
        public static bool PanelOpen { get; private set; }
        static FightRules _draft = new FightRules();
        static int _row;
        static float _leaveAskedAt = -10f;
        const float RowHigh = 39f;
        static readonly int[] Minutes = { 2, 3, 5, 8, 10, 12, 15, 20, 30 };
        /// <summary>What the panel shows (tests read it).</summary>
        public static string PanelSays { get; private set; } = "";
        public static string TopSays { get; private set; } = "";

        class Row { public string label; public System.Func<string> value; public System.Action<int> step; public System.Action press; }
        static readonly List<Row> _rows = new List<Row>();

        void Awake() => _one = this;

        void Start()
        {
            var canvasGo = new GameObject("Fight HUD", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 42;
            var scaler = canvasGo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
            var root = canvasGo.transform;

            // a hunter's dark while the others hide
            _black = new GameObject("Dark", typeof(RectTransform)); _black.transform.SetParent(root, false);
            var bi = _black.AddComponent<Image>(); bi.color = new Color(0.07f, 0.02f, 0.07f, 1f); bi.raycastTarget = false;
            var br = bi.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
            _blackWords = Look.Words(_black.transform, "Words", 44, Look.Bright); Stretch(_blackWords.rectTransform);
            _black.SetActive(false);

            _top = new Look.Line(root, "Fight", new Vector2(0.5f, 1f), new Vector2(0, -22), 30, 21, 1100f);
            _mid = new Look.Line(root, "Fight middle", new Vector2(0.5f, 0.5f), new Vector2(0, 190), 40, 24, 1100f);
            _feed = new Look.Line(root, "Fight feed", new Vector2(1f, 1f), new Vector2(-30, -150), 22, 19, 520f);
            _wait = new Look.Line(root, "Fight lobby", new Vector2(0.5f, 1f), new Vector2(0, -22), 24, 19, 1100f);

            // the panel
            var pi = Look.Panel(root, "Fight panel", Look.Solid, true);
            _panel = pi.transform.parent.gameObject;
            var pr = (RectTransform)_panel.transform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(1180, 760);
            _panelTitle = Look.Words(pr, "Title", 46, Look.Bright, TextAnchor.UpperLeft); Place(_panelTitle.rectTransform, 46, 30, 1090, 60);
            _mark = Look.Panel(pr, "Mark", Look.Hot).rectTransform; _mark.anchorMin = _mark.anchorMax = new Vector2(0, 1); _mark.pivot = new Vector2(0, 1); _mark.sizeDelta = new Vector2(640, 44);
            for (int i = 0; i < _rowWords.Length; i++) { _rowWords[i] = Look.Words(pr, "Row " + i, 27, Look.Bright, TextAnchor.MiddleLeft); Place(_rowWords[i].rectTransform, 62, 112 + i * RowHigh, 620, RowHigh); _rowWords[i].horizontalOverflow = HorizontalWrapMode.Overflow; }
            _panelSide = Look.Words(pr, "Side", 23, Look.Ink, TextAnchor.UpperLeft); Place(_panelSide.rectTransform, 730, 112, 410, 540);
            _panelFoot = Look.Words(pr, "Foot", 21, Look.Faint, TextAnchor.LowerLeft); Place(_panelFoot.rectTransform, 46, 660, 1090, 70);
            _panel.SetActive(false);

            // the table of scores
            var si = Look.Panel(root, "Fight scores", Look.Solid, true);
            _scores = si.transform.parent.gameObject;
            var sr = (RectTransform)_scores.transform; sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f); sr.sizeDelta = new Vector2(820, 620);
            _scoreTitle = Look.Words(sr, "Title", 36, Look.Bright, TextAnchor.UpperLeft); Place(_scoreTitle.rectTransform, 40, 26, 740, 90);
            _scoreNames = Look.Words(sr, "Names", 26, Look.Bright, TextAnchor.UpperLeft); Place(_scoreNames.rectTransform, 40, 130, 430, 470);
            _scoreNums = Look.Words(sr, "Numbers", 26, Look.Ink, TextAnchor.UpperRight); Place(_scoreNums.rectTransform, 470, 130, 310, 470);
            _scores.SetActive(false);
        }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
        static void Place(RectTransform rt, float x, float y, float w, float h) { rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h); }

        // ------------------------------------------------------------------ keys

        /// <summary>Every frame for my own player (from Fight): the Paint fight key, and the panel's keys while it is open.</summary>
        public static void Keys(FirstPersonController p)
        {
            bool free = Cursor.lockState == CursorLockMode.Locked && !FirstPersonController.PointerMode && !Together.Build.BuildMode.Active;
            if (!PanelOpen)
            {
                if (!free || p.inputCaptured || !Controls.Down("fight")) return;
                if (Fight.Now == Fight.Phase.Lobby && Fight.Me == null) { Fight.Join(); Open(p); return; }
                if (Fight.Running && Fight.Me == null) { GamesHub.Hint("A paint fight is on. You can join the next one.", 3f); return; }
                Open(p);
                return;
            }
            p.inputCaptured = true;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (Controls.DownAlways("fight") || kb.escapeKey.wasPressedThisFrame) { Shut(p); return; }
            BuildRows();
            int step = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ? 1 : kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame ? -1 : 0;
            if (step != 0 && _rows.Count > 0) { _row = (_row + step + _rows.Count) % _rows.Count; Sounds.Play("tock", p.EyePoint, 0.2f, 1.5f); }
            _row = Mathf.Clamp(_row, 0, Mathf.Max(0, _rows.Count - 1));
            if (_rows.Count == 0) return;
            var row = _rows[_row];
            int turn = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame ? 1 : kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ? -1 : 0;
            if (turn != 0 && row.step != null) { row.step(turn); Sounds.Play("tock", p.EyePoint, 0.25f, 1.2f); }
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) && row.press != null) { row.press(); Sounds.Play("click", p.EyePoint, 0.4f); }
        }

        static void Open(FirstPersonController p)
        {
            PanelOpen = true; _row = 0; _shutFrame = -10;
            p.inputCaptured = true;
            if (Fight.Now == Fight.Phase.None || Fight.Now == Fight.Phase.Over) _draft = _draft ?? new FightRules();
        }

        static int _shutFrame = -10;
        /// <summary>Open, or shut this very moment (so the key that shut it does nothing else).</summary>
        public static bool Busy => PanelOpen || Time.frameCount - _shutFrame <= 1;

        static void Shut(FirstPersonController p)
        {
            PanelOpen = false; _shutFrame = Time.frameCount;
            if (p != null) p.inputCaptured = Fight.Mine.Blind;
        }

        /// <summary>Shuts the panel if it is open (a fight beginning shuts it for everyone in it).</summary>
        public static void ShutPanel()
        {
            if (!PanelOpen) return;
            Shut(Media.Radio.LocalPlayer());
        }

        static T Next<T>(IList<T> all, T now, int dir) { int i = all.IndexOf(now); return all[((i < 0 ? 0 : i) + dir + all.Count) % all.Count]; }

        /// <summary>The rows of the panel, as things stand.</summary>
        static void BuildRows()
        {
            _rows.Clear();
            var me = Fight.Me;
            bool setup = Fight.Now == Fight.Phase.None || Fight.Now == Fight.Phase.Over;
            bool lobby = Fight.Now == Fight.Phase.Lobby;
            bool mine = lobby && me != null && Fight.Organizer == Fight.MyId;
            if (setup || mine)
            {
                var r = setup ? _draft : Fight.R.Copy();
                void Changed() { if (!setup) Fight.SetRules(r); }
                var mode = Fight.ModeOf(r.mode);
                _rows.Add(new Row { label = "Game", value = () => mode.name, step = d => { var m = Next(Fight.Modes, mode, d); r.mode = m.id; r.minutes = m.minutes; r.goal = m.goal; Changed(); } });
                _rows.Add(new Row { label = "Where", value = () => Fight.ArenaOf(r.arena).name, step = d => { r.arena = Next(Fight.Arenas, Fight.ArenaOf(r.arena), d).id; Changed(); } });
                _rows.Add(new Row { label = "How long", value = () => r.minutes + " minutes", step = d => { int i = System.Array.IndexOf(Minutes, r.minutes); if (i < 0) i = 3; r.minutes = Minutes[Mathf.Clamp(i + d, 0, Minutes.Length - 1)]; Changed(); } });
                if (mode.hasGoal) _rows.Add(new Row { label = "To win", value = () => r.goal <= 0 ? "whoever leads when time is up" : r.goal + " " + mode.goalWord, step = d => { int by = r.goal >= 20 ? 5 : 1; r.goal = Mathf.Clamp(r.goal + d * by, 0, 200); Changed(); } });
                if (mode.id == "last") _rows.Add(new Row { label = "Lives", value = () => r.lives.ToString(), step = d => { r.lives = Mathf.Clamp(r.lives + d, 1, 10); Changed(); } });
                if (mode.guns == null) _rows.Add(new Row { label = "Guns", value = () => Fight.GunsOf(r.guns).name, step = d => { var sets = Fight.GunSets.Where(g => g.id != "rack").ToList(); r.guns = Next(sets, Fight.GunsOf(r.guns), d).id; Changed(); } });
                if (mode.id != "props") _rows.Add(new Row { label = "Paint", value = () => r.crates ? "a pouch, and crates to fill it" : "never runs out", step = d => { r.crates = !r.crates; Changed(); } });
                _rows.Add(new Row { label = "Flying", value = () => r.fly ? "allowed" : "not allowed", step = d => { r.fly = !r.fly; Changed(); } });
                _rows.Add(new Row { label = "Worn powers", value = () => r.powers ? "allowed" : "not allowed", step = d => { r.powers = !r.powers; Changed(); } });
            }
            if (me != null && (lobby || Fight.Running) && Fight.GunsNow.choice.Length > 1 && Fight.R.mode != "rack")
                _rows.Add(new Row { label = "Your gun", value = () => PaintGuns.Cap(GunSpec.All[Fight.Of(Fight.MyId)?.gun ?? "paint_rifle"].name), step = d => { var f = Fight.Me; if (f != null) Fight.PickGun(Next(Fight.GunsNow.choice, f.gun, d)); } });
            if (setup) _rows.Add(new Row { label = "Open the lobby", press = () => { Fight.Open(_draft.Copy()); _row = 0; } });
            if (mine) _rows.Add(new Row { label = Fight.In.Count >= Fight.ModeNow.least ? "Start" : $"Start (needs {Fight.ModeNow.least} or more)", press = () => Fight.Start() });
            if (lobby && me == null) _rows.Add(new Row { label = "Join", press = () => Fight.Join() });
            if (lobby && me != null && NetGame.Instance != null && NetGame.Instance.InRoom && NetGame.Instance.Others.Any(o => o != null && Fight.Of(o.id) == null))
                _rows.Add(new Row { label = "Ask the companions in", press = () => { Fight.CallCompanions(); GamesHub.Hint("Asked: any companion in the house joins the lobby", 2.5f); } });
            if (me != null && (lobby || Fight.Running))
                _rows.Add(new Row { label = lobby ? "Leave the lobby" : "Leave the fight", press = () => { if (lobby || Time.unscaledTime - _leaveAskedAt < 4f) { Fight.Leave(); ShutPanel(); } else { _leaveAskedAt = Time.unscaledTime; GamesHub.Hint("Press again to leave the fight", 3f); } } });
            var net = NetGame.Instance;
            if ((lobby || Fight.Running) && (Fight.Organizer == Fight.MyId || net == null || !net.InRoom || net.IsHost))
                _rows.Add(new Row { label = lobby ? "Close the lobby" : "Stop the fight", press = () => { Fight.Stop(); ShutPanel(); } });
        }

        // ------------------------------------------------------------------ drawing

        static string Clock(double seconds) { int s = Mathf.Max(0, (int)System.Math.Ceiling(seconds)); return $"{s / 60}:{s % 60:00}"; }

        /// <summary>The line at the top during a fight: the score as this game counts it.</summary>
        public static string ScoreLine()
        {
            var me = Fight.Me; var mode = Fight.ModeNow; var r = Fight.R;
            switch (r.mode)
            {
                case "teams": case "flag":
                    return $"Pink {Fight.TeamPoints[0]} · Teal {Fight.TeamPoints[1]}" + (r.goal > 0 ? $" · first to {r.goal}" : "") + (me != null && me.team >= 0 ? $" · you are {Fight.TeamNames[me.team & 1].ToLowerInvariant()}" : "");
                case "last": return me == null ? "" : me.gone ? "You are out" : $"{(me.lives == 1 ? "1 life" : me.lives + " lives")} left · {Fight.In.Count(f => !f.gone)} still in";
                case "tag": return me == null ? "" : (me.team == 1 ? "You are a painter" : "You are clean: keep away from the painters") + $" · {Fight.In.Count(f => f.team == 0)} clean";
                case "props":
                {
                    int hid = Fight.In.Count(f => f.team == 0 && !f.gone);
                    return me == null ? "" : (me.team == 1 ? "You are hunting" : me.gone ? "You were found" : "You are hiding") + $" · {hid} still hidden";
                }
                case "rack": return me == null ? "" : me.rung >= Fight.Rack.Length ? "Done" : $"Gun {me.rung + 1} of {Fight.Rack.Length}: {GunSpec.All[Fight.Rack[me.rung]].name}";
                case "range": return me == null ? "" : $"{me.points} points · {me.tags} target{(me.tags == 1 ? "" : "s")}" + (me.best > 1 ? $" · longest {me.best:0} m" : "");
                default:
                {
                    var best = Fight.In.OrderByDescending(Fight.ScoreOf).FirstOrDefault();
                    string lead = best == null || Fight.ScoreOf(best) == 0 ? "" : best.id == Fight.MyId ? " · you lead" : $" · {best.name} leads with {Fight.ScoreOf(best)}";
                    return (me != null ? $"You: {Fight.ScoreWords(me)}" : "") + lead + (r.goal > 0 && mode.hasGoal ? $" · first to {r.goal}" : "");
                }
            }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            var p = Media.Radio.LocalPlayer();
            if (p == null) return;
            var me = Fight.Me; var now = Fight.Now; double clock = Fight.Clock;
            bool playing = Fight.Running && me != null;
            if (playing && now == Fight.Phase.Countdown && PanelOpen && Fight.StartAt - clock < 4.5) ShutPanel();
            if (PanelOpen && FirstPersonController.PointerMode) ShutPanel();

            // ---- the top line
            string top = "", under = "";
            if (playing || (now == Fight.Phase.Over && me != null))
            {
                var mode = Fight.ModeNow;
                top = now == Fight.Phase.Over ? mode.name + " · over" : now == Fight.Phase.Countdown ? mode.name : $"{mode.name} · {Clock(Fight.EndAt - clock)}";
                under = ScoreLine();
                if (now == Fight.Phase.Playing && Fight.R.mode == "hill" && Fight.HillUntil > 0) under += $" · the hill is {Vector3.Distance(p.transform.position, Fight.Hill):0} m away";
                if (now == Fight.Phase.Playing && Fight.R.mode == "flag" && me.team >= 0)
                {
                    var theirs = Fight.Flags[1 - (me.team & 1)]; var ours = Fight.Flags[me.team & 1];
                    under += theirs.carrier == me.id ? " · you have their flag: take it home" : $" · their flag is {Vector3.Distance(p.transform.position, theirs.at):0} m away";
                    if (ours.carrier >= 0) under += " · they have yours";
                }
            }
            TopSays = top + " | " + under;
            _top.Say(top, under);
            // waiting in a lobby (or one is open and I am not in it)
            if (now == Fight.Phase.Lobby && !PanelOpen)
            {
                string key = Controls.Name("fight");
                var org = Fight.Of(Fight.Organizer);
                _wait.Say(me != null ? $"In the paint fight's lobby · {Fight.In.Count} waiting" : $"A paint fight is open: {Fight.ModeNow.name}, {Fight.ArenaOf(Fight.R.arena).name.ToLowerInvariant()}",
                          me != null ? (Fight.Organizer == Fight.MyId ? $"{key} opens the lobby to start it" : $"Waiting for {(org != null ? org.name : "the opener")} to start · {key} opens the lobby") : $"{key} joins · {Fight.In.Count} waiting");
            }
            else _wait.Hide();

            // ---- the middle
            string mid = "", midUnder = ""; bool warn = false;
            if (playing && now == Fight.Phase.Countdown)
            {
                mid = Mathf.CeilToInt((float)(Fight.StartAt - clock)).ToString();
                midUnder = me.team >= 0 && Fight.TeamsNow ? $"You are on the {Fight.TeamNames[me.team & 1].ToLowerInvariant()} team" : Fight.R.mode == "props" ? (me.team == 1 ? "You are a hunter" : "You are hiding: click a thing to become it") : Fight.R.mode == "tag" ? (me.team == 1 ? "You are the painter" : "You are clean: run") : "Nobody has a name over their head. Find them.";
            }
            else if (playing && !me.Alive && !me.gone) { mid = Fight.Mine.OutLine; midUnder = $"Back in {Mathf.CeilToInt((float)(me.outUntil - clock))}"; }
            else if (playing && me.gone) { mid = Fight.R.mode == "props" ? "You were found" : "You are out"; midUnder = "Watch the rest; " + Controls.Name("fight") + " to leave"; }
            else if (playing && Fight.Mine.Warning.Length > 0) { mid = Fight.Mine.Warning; midUnder = Mathf.CeilToInt(Mathf.Max(0, Fight.Mine.WarningLeft)).ToString(); warn = true; }
            else if (now == Fight.Phase.Over && me != null) { mid = Fight.Result; midUnder = "Back to where you were in a moment"; }
            _mid.Say(mid, midUnder, warn);

            bool dark = Fight.Mine.Blind;
            if (_black.activeSelf != dark) _black.SetActive(dark);
            if (dark) { string w = $"The others are hiding\n{Mathf.CeilToInt((float)(Fight.SeekAt - clock))}"; if (_blackWords.text != w) _blackWords.text = w; }

            // ---- what has just happened
            var lines = Fight.Feed.Where(f => Time.unscaledTime - f.at < 7f).Select(f => f.line).ToList();
            if (lines.Count == 0 || PanelOpen) _feed.Hide();
            else _feed.Say(lines[lines.Count - 1], lines.Count > 1 ? string.Join("\n", lines.Take(lines.Count - 1).Reverse().Take(3)) : "");

            // ---- the table of scores
            bool table = (playing || (now == Fight.Phase.Over && me != null)) && !PanelOpen && (now == Fight.Phase.Over || Controls.HeldEvenInMenu("scores"));
            if (_scores.activeSelf != table) _scores.SetActive(table);
            if (table)
            {
                var order = Fight.In.OrderByDescending(f => Fight.TeamsNow ? -f.team * 1000 + f.tags : Fight.ScoreOf(f)).ThenByDescending(f => f.tags).ToList();
                string title = Fight.ModeNow.name + " · " + Fight.ArenaOf(Fight.R.arena).name + (now == Fight.Phase.Over ? "\n" + Fight.Result : "\n" + ScoreLine());
                string names = string.Join("\n", order.Select(f => (f.id == Fight.MyId ? "» " : "   ") + f.name + (Fight.TeamsNow && f.team >= 0 ? "  (" + Fight.TeamNames[f.team & 1].ToLowerInvariant() + ")" : "")));
                string nums = string.Join("\n", order.Select(f => Fight.ScoreWords(f) + (Fight.R.mode == "range" ? "" : $"   tagged {f.tags}, out {f.outs}")));
                if (_scoreTitle.text != title) _scoreTitle.text = title;
                if (_scoreNames.text != names) _scoreNames.text = names;
                if (_scoreNums.text != nums) _scoreNums.text = nums;
            }

            // ---- the panel
            if (_panel.activeSelf != PanelOpen) _panel.SetActive(PanelOpen);
            if (!PanelOpen) { PanelSays = ""; return; }
            BuildRows();
            _row = Mathf.Clamp(_row, 0, Mathf.Max(0, _rows.Count - 1));
            bool setup = now == Fight.Phase.None || now == Fight.Phase.Over;
            string head = setup ? "A paint fight" : now == Fight.Phase.Lobby ? "The paint fight's lobby" : Fight.ModeNow.name;
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < _rowWords.Length; i++)
            {
                string line = "";
                if (i < _rows.Count) { var r = _rows[i]; line = r.value != null ? $"{r.label}:   « {r.value()} »" : r.label; text.Append(line).Append('\n'); }
                if (_rowWords[i].text != line) _rowWords[i].text = line;
            }
            var showMode = setup ? Fight.ModeOf(_draft.mode) : Fight.ModeNow;
            var side = new System.Text.StringBuilder();
            side.Append(showMode.name).Append("\n\n").Append(showMode.about);
            if (!setup)
            {
                side.Append("\n\n").Append(now == Fight.Phase.Lobby ? "Waiting" : "Fighting").Append(":\n");
                foreach (var f in Fight.In) side.Append(f.name).Append(f.id == Fight.Organizer ? " (opened it)" : "").Append(Fight.GunsNow.choice.Length > 1 && now == Fight.Phase.Lobby && GunSpec.All.TryGetValue(f.gun, out var g) ? "  ·  " + g.name : "").Append('\n');
            }
            string foot = "Up and down: choose   ·   left and right: change   ·   Enter: do it   ·   " + Controls.Name("fight") + ": shut this";
            if (_panelTitle.text != head) _panelTitle.text = head;
            string rows = text.ToString();
            string sideText = side.ToString(); if (_panelSide.text != sideText) _panelSide.text = sideText;
            if (_panelFoot.text != foot) _panelFoot.text = foot;
            _mark.anchoredPosition = new Vector2(46, -(113 + _row * RowHigh));
            _mark.sizeDelta = new Vector2(650, RowHigh - 2);
            _mark.gameObject.SetActive(_rows.Count > 0);
            PanelSays = head + "\n" + rows;
        }
    }
}
