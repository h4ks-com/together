using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Talk;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Together.Net
{
    /// <summary>Test (-tg-emojipick, in a window): the emoji picker pressed, typed at and scrolled, and what came of it.</summary>
    /// <summary>Test (-tg-actingtest): faces as Drama 3 is given them, and lines typed, with something else answering for the voice services.</summary>
    public partial class NetGame
    {
        System.Collections.IEnumerator ActingTest()
        {
            yield return new WaitForSeconds(4f);
            Together.Talk.EmojiActing.Check();
            var a = Together.Talk.Accessibility.Instance; a.voiceMyTyping = true; a.ttsVoice = "";      // (not saved)
            foreach (var kind in new[] { Together.Talk.Accessibility.TtsKind.Drama3, Together.Talk.Accessibility.TtsKind.OpenAI })
            {
                a.ttsKind = kind; a.ttsUrl = "http://127.0.0.1:47995/" + kind;
                foreach (var line in new[] { "you are the worst 😂", "stop it 😡", "😂", "😊" }) { SendTyped(line); yield return new WaitForSeconds(0.7f); }
            }
            Debug.Log("[Acting] typed");
        }
    }

    public partial class NetGame
    {
        readonly Queue<Event> _testEvents = new Queue<Event>();
        double _pickMs; int _pickDraws;

        /// <summary>The test's clicks and keys go through the picker as the window's own do.</summary>
        void TestEvents()
        {
            if (_testEvents.Count == 0 || Event.current.type != EventType.Repaint) return;
            var real = new Event(Event.current);
            while (_testEvents.Count > 0)
            {
                Event.current = _testEvents.Dequeue();
                if (Event.current.type == EventType.KeyDown) PickerKeys(); else DrawPicker();
            }
            Event.current = real;
        }

        IEnumerator EmojiPickTest()
        {
            int wrong = 0;
            void Say(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[EmojiPick] {(ok ? "ok" : "WRONG")}: {what}"); }
            IEnumerator Frames(int n = 4) { for (int i = 0; i < n; i++) yield return null; }
            void Mouse(EventType t, Vector2 at, int button = 0, float wheel = 0) => _testEvents.Enqueue(new Event { type = t, mousePosition = at, button = button, delta = new Vector2(0, wheel), clickCount = 1 });
            void Click(Vector2 at) { Mouse(EventType.MouseDown, at); Mouse(EventType.MouseUp, at); }
            void KeyOf(KeyCode k, char c = '\0') => _testEvents.Enqueue(new Event { type = EventType.KeyDown, keyCode = k, character = c });
            void Letters(string s) { foreach (char c in s) KeyOf(KeyCode.None, c); }
            string Line() => Emoji.Unpack(_chatLine);

            yield return new WaitForSeconds(8f);
            // (a keyboard of the test's own, heard whether or not this window has the focus)
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var kb = InputSystem.AddDevice<Keyboard>();
            yield return null;
            IEnumerator Press(Key k) { kb.MakeCurrent(); InputSystem.QueueStateEvent(kb, new KeyboardState(k)); yield return null; InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return Frames(); }

            Say(EmojiList.All.Count > 1800 && EmojiList.All.All(o => Emoji.Is(o.c)), $"{EmojiList.All.Count} emoji to pick from, each with its picture");
            foreach (var (q, want) in new[] { ("cat", "\U0001F431"), ("laugh", null), ("lol", null), ("pizza", "\U0001F355"), ("red heart", "❤️"), ("tada", "\U0001F389"), ("flag of japan", "\U0001F1EF\U0001F1F5") })
            {
                var f = EmojiList.Find(q);
                Say(f.Count > 0 && (want == null || Emoji.Unpack(f[0].c.ToString()) == want), $"\"{q}\" finds {string.Join(" ", f.Take(6).Select(o => Emoji.Unpack(o.c.ToString())))}");
            }

            yield return Press(Key.Enter);
            Say(_typing && Cursor.lockState == CursorLockMode.None, "Enter opens the box, with the mouse free");
            Say(_row.Count == RowCount, "the row: " + string.Join(" ", _row.Select(o => Emoji.Unpack(o.c.ToString()))));
            float w = (BoxW - 48f) / RowCount;
            Click(new Vector2(BoxX + 5 + w * 1.5f, RowY + RowH / 2)); yield return Frames();
            Say(_chatLine.Length == 1 && _chatLine[0] == _row[1].c, $"clicking the row's second puts it in: {Line()}");

            _chatLine = "hello :cat"; _setCaret = _chatLine.Length; yield return Frames();
            Say(_matches.Count > 2, "\":cat\" lists " + string.Join(", ", _matches.Select(m => m.name)));
            KeyOf(KeyCode.DownArrow); KeyOf(KeyCode.UpArrow); KeyOf(KeyCode.Tab); KeyOf(KeyCode.None, '\t'); yield return Frames();
            Say(Line() == "hello \U0001F431" && _matches.Count == 0 && !_full, $"Tab takes the first: \"{Line()}\"");
            _chatLine = "at 12:30"; _setCaret = _chatLine.Length; yield return Frames();
            Say(_matches.Count == 0, "a time of day lists nothing");

            _chatLine = "ab"; _setCaret = 1; yield return Frames();
            KeyOf(KeyCode.Tab); KeyOf(KeyCode.None, '\t'); yield return Frames();
            Say(_full && _searching, "Tab with nothing listed grows it into the whole set");
            Letters("pizza"); yield return Frames();
            Say(_query == "pizza" && Found().Count > 0 && _chatLine == "ab", $"letters go to the search ({Found().Count} found), not the line");
            yield return Press(Key.Enter);
            Say(_typing && Line() == "a\U0001F355b" && _query == "" && _full && !_searching, $"Enter takes the first found, at the caret: \"{Line()}\", and nothing is sent");

            Click(new Vector2(FullAt.x + SideW / 2, GridAt.y + Mathf.Min(29f, GridAt.height / 9) * 3.5f)); yield return new WaitForSeconds(1f);
            float food = _scroll;
            Say(food > 500, $"the fourth category scrolls to it ({food:0})");
            Click(new Vector2(GridAt.x + 2 + Cell / 2, GridAt.y + HeadH + Cell / 2)); yield return Frames();
            var first = EmojiList.All.First(o => o.category == 3);
            Say(_chatLine.Contains(first.c), $"its first emoji is where it is drawn: \"{Line()}\"");
            Mouse(EventType.ScrollWheel, GridAt.center, 0, 3f); yield return new WaitForSeconds(0.6f);
            Say(_scroll > food + 50, $"the wheel scrolls on ({_scroll:0})");
            Click(SearchAt.center); Letters("waving hand"); yield return Frames();
            string had = _chatLine;
            var hand = new Vector2(GridAt.x + 2 + Cell / 2, GridAt.y + HeadH + Cell / 2);
            Mouse(EventType.MouseDown, hand); yield return new WaitForSeconds(0.6f);
            Say(_tonesOf != null && _chatLine == had, $"holding the mouse on {(_tonesOf != null ? _tonesOf.name : "it")} shows its tones");
            if (_tonesOf != null) Mouse(EventType.MouseUp, new Vector2(TonesBox.x + 5 + 40f * 3.5f, TonesBox.center.y)); yield return Frames();
            Say(Line().Contains("\U0001F44B\U0001F3FD"), $"letting go over one puts it in: \"{Line()}\"");
            Say(EmojiList.Toned(EmojiList.Find("thumbsup")[0]) == Emoji.Pack("\U0001F44D\U0001F3FD")[0], "and every hand has that tone from then on");

            SetQuery(""); for (int i = 0; i < 60; i++) { _scrollTo += 60; yield return null; }
            Say(_pickDraws > 0 && _pickMs / _pickDraws < 2.0, $"drawing it all takes {_pickMs / Mathf.Max(1, _pickDraws):0.00} ms");

            yield return Press(Key.Escape);
            Say(_typing && !_full, "Esc shrinks it");
            string kept = _chatLine;
            yield return Press(Key.Escape);
            Say(!_typing && !_menu && _chatLine == kept, "Esc again puts the box away, not the menu up, and keeps the line");
            yield return Press(Key.Escape);
            Say(_menu, "Esc once more is the menu's");
            if (_menu) yield return Press(Key.Escape);
            yield return Press(Key.Enter); yield return Frames();
            Say(_typing && _chatLine == kept, "the box opens with the line still in it");
            int began = EmojiBurst.Began.Count, inIt = Emoji.In(Line()).Count;
            yield return Press(Key.Enter); yield return new WaitForSeconds(3f);
            Say(!_typing && _chatLine == "" && EmojiBurst.Began.Count - began == inIt, $"Enter sends it and {EmojiBurst.Began.Count - began} of {inIt} burst out of me");
            Say(EmojiList.MostUsed(3).Count == 3 && EmojiList.Of(Emoji.Pack("\U0001F355")[0]) is EmojiList.One pz && EmojiList.MostUsed(RowCount).Contains(pz), "what was sent is in the row next time");

            // the window's own typing after a kept line (see test_emoji_window.ps1)
            InputSystem.RemoveDevice(kb);
            _chatLine = "kept "; OpenChat(); yield return Frames(10);
            Debug.Log($"[EmojiPick] done: {wrong} wrong");
            Debug.Log("[EmojiType] box open");
            string was = "";
            for (float t = 0; t < 40f; t += Time.deltaTime) { if (_chatLine != was) { was = _chatLine; Debug.Log($"[EmojiType] the box has \"{Emoji.Unpack(was)}\" ({was.Length}), caret {_caretAt}"); } yield return null; }
        }
    }
}
