using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.Phone;
using Together.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// Toasts: small pink cards that pop up at the bottom right of the screen to say something happened (a text, a
    /// call, someone coming in, the TV starting). They stack, newest lowest; the same kind of news from the same place
    /// adds to its card (with a count) instead of making another. A card about the phone says how to get to it: the
    /// phone key raises the phone straight at that conversation, and so does a click on the card whenever the mouse is
    /// free (menu, build mode, a screen in use). Resting the mouse on a card holds it there.
    /// Anything in the game can call Toasts.Show; test copies without a screen write them to the log instead.
    /// </summary>
    public class Toasts : MonoBehaviour
    {
        public class Toast
        {
            public string icon = "sparkle", title = "", body = "";
            /// <summary>Same group while a card is still up: the card is updated and counts, no new card.</summary>
            public string group;
            public float seconds = 6.5f;
            /// <summary>Stays up for as long as this says so (an incoming call rings until answered).</summary>
            public Func<bool> stay;
            /// <summary>About the phone: the phone key or a click opens the phone here (null: just raises it).</summary>
            public bool phone; public JObject phoneAt;
            /// <summary>What a click does, for cards that aren't about the phone.</summary>
            public Action open; public string openWords;
            /// <summary>A one-line card with no heading (small feedback: "It's locked.").</summary>
            public bool small;
            /// <summary>The same card with otthe wish on it (what it says has changed while it stays up): it doesn't count as more news.</summary>
            public bool again;
        }

        static Toasts _inst;
        public static bool Quiet;      // (set by tests that want none)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (NetGame.Headless || _inst != null) return;
            var go = new GameObject("Toasts");
            DontDestroyOnLoad(go);
            _inst = go.AddComponent<Toasts>();
            Together.GameScene.WhenIn(() => { if (go != null) go.AddComponent<Reticle>(); });      // (what one looks at in the world: nothing at the start menu)
        }

        public static void Show(Toast t)
        {
            if (t == null || Quiet) return;
            t.title = Units.Text(Clean(t.title)); t.body = Units.Text(Clean(t.body));
            t.seconds = Mathf.Max(t.seconds, 2.2f + 0.055f * (t.title.Length + t.body.Length));      // (up for as long as it takes to read all of it)
            if (NetGame.Headless || _inst == null) { Debug.Log($"[Toast] {t.icon} | {t.title} | {t.body}{(t.phone ? " | phone" : "")}"); return; }
            _inst.Add(t);
        }

        /// <summary>A small one-line card.</summary>
        public static void Say(string icon, string line, string group = null) => Show(new Toast { icon = icon, body = line, small = true, seconds = 4f, group = group ?? "say:" + line });

        /// <summary>A card with a heading.</summary>
        public static void Tell(string icon, string title, string body, string group = null, float seconds = 6.5f) => Show(new Toast { icon = icon, title = title, body = body, group = group, seconds = seconds });

        /// <summary>The phone was just raised with its key: if a card about the phone is up, the phone opens where
        /// that card points, and the phone's cards go.</summary>
        public static bool TakePhone(out JObject at)
        {
            at = null;
            if (_inst == null) return false;
            var c = _inst._cards.LastOrDefault(x => x.t.phone && !x.leaving);
            if (c == null) return false;
            at = c.t.phoneAt;
            foreach (var x in _inst._cards) if (x.t.phone) _inst.Leave(x);
            return true;
        }

        /// <summary>For checking: each card up, its words as given and as shown, whether every letter of them is drawn,
        /// and whether they are inside the card.</summary>
        public static IEnumerable<(string given, string shown, bool whole, bool inside, float height)> TestCards()
        {
            if (_inst == null) yield break;
            foreach (var c in _inst._cards)
            {
                if (c.leaving) continue;
                Canvas.ForceUpdateCanvases();
                bool whole = true, inside = true;
                foreach (var t in new[] { c.title, c.body })
                {
                    if (!t.gameObject.activeSelf || t.text.Length == 0) continue;
                    var g = t.cachedTextGenerator; if (g.characterCountVisible < t.text.Length) whole = false;
                    var r = t.rectTransform; if (-r.anchoredPosition.y + r.sizeDelta.y > c.height + 0.5f || r.anchoredPosition.x + r.sizeDelta.x > Wide + 0.5f) inside = false;
                    if (t.preferredHeight > r.sizeDelta.y + 1f) whole = false;
                }
                yield return (c.t.body, c.body.text, whole, inside, c.height);
            }
        }

        /// <summary>Takes down every card of a group (a call that stopped ringing).</summary>
        public static void Drop(string group)
        {
            if (_inst == null) return;
            foreach (var x in _inst._cards) if (x.t.group == group) _inst.Leave(x);
        }

        // what the game's font can draw: picture characters are taken out (the card has its own drawn picture)
        static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char ch in s)
            {
                if (char.IsSurrogate(ch) || ch == '️' || ch == '‍') continue;
                if (ch >= 0x2600 && ch <= 0x27BF) continue;
                sb.Append(ch == '\n' || ch == '\r' || ch == '\t' ? ' ' : ch);
            }
            string o = sb.ToString().Trim();
            while (o.StartsWith(":")) o = o.Substring(1).Trim();
            return o;
        }

        // ------------------------------------------------------------------ the cards

        // the game's one look (Look): a plum card with a thin pink line round it, pale pink writing
        static readonly Color Fill = Look.Solid;
        static readonly Color Edge = Look.Edge;
        static readonly Color Hot = Look.Hot;
        static readonly Color Plum = Look.Bright;      // headings, and a one-line card's words
        static readonly Color Soft = Look.Ink;         // the words under a heading
        static readonly Color Shade = new Color(Look.Shade.r, Look.Shade.g, Look.Shade.b, 0.35f);
        const float Wide = 520f, Margin = 34f, Gap = 12f;
        /// <summary>A message somebody sent is shown as its beginning (the phone has the rest); everything the game
        /// itself says is shown whole, however long: a card grows to fit its words.</summary>
        const int MostOfAMessage = 180;

        class Card
        {
            public Toast t; public RectTransform rt, bubble, bar; public CanvasGroup cg;
            public Text title, body, count; public Image icon, fill;
            public float born, until, y, height, popAt, leaveAt; public bool leaving, hover, placed; public int n = 1;
        }

        readonly List<Card> _cards = new List<Card>();
        readonly List<(RectTransform rt, Image img, float born, Vector2 from, float drift)> _hearts = new List<(RectTransform, Image, float, Vector2, float)>();
        RectTransform _root;
        Font _font;
        float _welcomeAt = -1;

        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)transform;
            _font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        Image Img(Transform parent, string name, Sprite sprite, Color colour, bool sliced = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.color = colour; img.raycastTarget = false;
            if (sliced) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.2f; }
            return img;
        }

        Text Txt(Transform parent, string name, int size, Color colour, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = size; t.color = colour; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            // (the font is a light one: its own colour round every letter gives it the weight to be read at a glance)
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(colour.r, colour.g, colour.b, 0.85f); o.effectDistance = new Vector2(0.7f, -0.7f); o.useGraphicAlpha = true;
            return t;
        }

        static void Place(RectTransform rt, float left, float top, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(left, -top); rt.sizeDelta = new Vector2(width, height);
        }

        static void Stretch(RectTransform rt, float grow = 0, float dx = 0, float dy = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(-grow + dx, -grow + dy); rt.offsetMax = new Vector2(grow + dx, grow + dy);
        }

        void Add(Toast t)
        {
            // more of the same news: the card that is already up takes it
            if (!string.IsNullOrEmpty(t.group))
            {
                var same = _cards.FirstOrDefault(c => !c.leaving && c.t.group == t.group);
                if (same != null && t.again) { t.seconds = Mathf.Max(t.seconds, same.t.seconds); same.t = t; Fill_(same); same.until = Time.unscaledTime + t.seconds; return; }
                if (same != null)
                {
                    same.n++;
                    var keep = same.t; t.seconds = Mathf.Max(t.seconds, keep.seconds);
                    same.t = t;
                    Fill_(same);
                    same.until = Time.unscaledTime + t.seconds;
                    same.popAt = Time.unscaledTime;
                    return;
                }
            }
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                DontDestroyOnLoad(es);
            }
            var c2 = Build(t);
            _cards.Add(c2);
            // room for four: the oldest that isn't being held makes way
            var up = _cards.Where(c => !c.leaving).ToList();
            for (int i = 0; up.Count - i > 4 && i < up.Count; i++) if (up[i].t.stay == null) Leave(up[i]);
            Hearts(c2);
        }

        Card Build(Toast t)
        {
            var c = new Card { t = t, born = Time.unscaledTime, popAt = Time.unscaledTime };
            var go = new GameObject("Toast", typeof(RectTransform));
            go.transform.SetParent(_root, false);
            c.rt = (RectTransform)go.transform;
            c.rt.anchorMin = c.rt.anchorMax = new Vector2(1, 0); c.rt.pivot = new Vector2(1, 0);
            c.cg = go.AddComponent<CanvasGroup>();

            var shade = Img(go.transform, "Shade", MenuArt.Plate, Shade, true); Stretch(shade.rectTransform, 3, 0, -6);
            var edge = Img(go.transform, "Edge", MenuArt.Plate, Edge, true); Stretch(edge.rectTransform, 3);
            c.fill = Img(go.transform, "Fill", MenuArt.Plate, Fill, true); Stretch(c.fill.rectTransform);
            c.fill.raycastTarget = true;      // (the whole card takes the click)

            // the picture, in its bubble
            var bubble = Img(go.transform, "Bubble", ToastArt.Get("disc"), Hot);
            c.bubble = bubble.rectTransform;
            var ring = Img(bubble.transform, "Ring", ToastArt.Get("disc"), new Color(1, 1, 1, 0.9f)); Stretch(ring.rectTransform, 4); ring.transform.SetAsFirstSibling();
            var ringIn = Img(bubble.transform, "Inner", ToastArt.Get("disc"), Hot); Stretch(ringIn.rectTransform); ringIn.transform.SetSiblingIndex(1);
            bubble.color = new Color(0, 0, 0, 0);
            c.icon = Img(bubble.transform, "Icon", ToastArt.Get(t.icon), Color.white); Stretch(c.icon.rectTransform, -11);

            c.title = Txt(go.transform, "Title", 27, Plum);
            c.body = Txt(go.transform, "Body", 22, Soft);
            c.body.lineSpacing = 0.95f;

            // how many (only once there are several)
            var badge = Img(go.transform, "Count", ToastArt.Get("disc"), Hot);
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(0, 1); badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            badge.rectTransform.anchoredPosition = new Vector2(8, -8); badge.rectTransform.sizeDelta = new Vector2(38, 38);
            c.count = Txt(badge.transform, "N", 19, Color.white, TextAnchor.MiddleCenter); Stretch(c.count.rectTransform);
            badge.gameObject.SetActive(false);

            // two little hearts on the top corner
            var h1 = Img(go.transform, "Heart", ToastArt.Get("heart"), Hot);
            h1.rectTransform.anchorMin = h1.rectTransform.anchorMax = new Vector2(1, 1); h1.rectTransform.sizeDelta = new Vector2(26, 26); h1.rectTransform.anchoredPosition = new Vector2(-16, 4); h1.rectTransform.localRotation = Quaternion.Euler(0, 0, -16);
            var h2 = Img(go.transform, "Heart2", ToastArt.Get("heart"), Edge);
            h1.color = Edge; h2.color = Look.Bright;
            h2.rectTransform.anchorMin = h2.rectTransform.anchorMax = new Vector2(1, 1); h2.rectTransform.sizeDelta = new Vector2(16, 16); h2.rectTransform.anchoredPosition = new Vector2(-40, 9); h2.rectTransform.localRotation = Quaternion.Euler(0, 0, 14);

            // the time it has left, along the bottom
            var bar = Img(go.transform, "Time", MenuArt.Plate, new Color(Edge.r, Edge.g, Edge.b, 0.75f), true);
            c.bar = bar.rectTransform;
            c.bar.anchorMin = new Vector2(0, 0); c.bar.anchorMax = new Vector2(0, 0); c.bar.pivot = new Vector2(0, 0);
            c.bar.anchoredPosition = new Vector2(18, 7); c.bar.sizeDelta = new Vector2(Wide - 36, 5);

            var trig = go.AddComponent<EventTrigger>();
            void Hook(EventTriggerType type, Action act)
            {
                var e = new EventTrigger.Entry { eventID = type };
                e.callback.AddListener(_ => act());
                trig.triggers.Add(e);
            }
            Hook(EventTriggerType.PointerEnter, () => c.hover = Cursor.lockState != CursorLockMode.Locked);
            Hook(EventTriggerType.PointerExit, () => c.hover = false);
            Hook(EventTriggerType.PointerClick, () => { if (Cursor.lockState != CursorLockMode.Locked) Click(c); });

            Fill_(c);
            c.until = c.born + t.seconds;
            return c;
        }

        // the words, and the card's size from them
        void Fill_(Card c)
        {
            var t = c.t;
            c.icon.sprite = ToastArt.Get(t.icon);
            string body = t.body ?? "";
            if (t.phone && body.Length > MostOfAMessage) { int cut = body.LastIndexOf(' ', MostOfAMessage - 1); body = body.Substring(0, cut > MostOfAMessage / 2 ? cut : MostOfAMessage - 1).TrimEnd(' ', ',', ';', ':') + "…"; }
            float left = t.small ? 64 : 92, width = Wide - left - 26;
            float top = t.small ? 15 : 14;
            bool titled = !t.small && !string.IsNullOrEmpty(t.title);
            c.title.gameObject.SetActive(titled);
            if (titled)
            {
                c.title.text = t.title;      // (whole: a long heading goes onto a second line, and the card grows)
                c.title.horizontalOverflow = HorizontalWrapMode.Wrap; c.title.verticalOverflow = VerticalWrapMode.Overflow; c.title.lineSpacing = 0.92f;
                Place(c.title.rectTransform, left, top, width - 30, 200);
                float titleH = Mathf.Max(34, Mathf.Ceil(c.title.preferredHeight) + 2);
                Place(c.title.rectTransform, left, top, width - 30, titleH);
                top += titleH;
            }
            c.body.text = body;
            c.body.color = t.small ? Plum : Soft;
            var bo = c.body.GetComponent<Outline>(); if (bo != null) bo.effectColor = new Color(c.body.color.r, c.body.color.g, c.body.color.b, 0.85f);
            c.body.fontSize = t.small ? 23 : 22;
            Place(c.body.rectTransform, left, top, width, 200);
            float bodyH = body.Length == 0 ? 0 : Mathf.Ceil(c.body.preferredHeight) + 2;      // (every line of it: nothing is cut off)
            Place(c.body.rectTransform, left, top, width, bodyH);
            top += bodyH;

            // how to get to it
            var old = c.rt.Find("Hint"); if (old != null) Destroy(old.gameObject);
            string key = t.phone ? Controls.Describe(Controls.Get("phone")[0]) : null;
            string words = t.phone ? (t.stay != null ? "to answer on your phone" : "to open your phone") : t.open != null ? (t.openWords ?? "Click to open") : null;
            if (words != null)
            {
                top += 7;
                var row = new GameObject("Hint", typeof(RectTransform)); row.transform.SetParent(c.rt, false);
                Place((RectTransform)row.transform, left, top, width, 28);
                float x = 0;
                if (!string.IsNullOrEmpty(key))
                {
                    var say = Txt(row.transform, "Press", 18, Look.Ink, TextAnchor.MiddleLeft); say.text = "Press"; say.horizontalOverflow = HorizontalWrapMode.Overflow;
                    Place(say.rectTransform, x, 0, say.preferredWidth + 2, 28); x += say.preferredWidth + 8;
                    var cap = Img(row.transform, "Key", MenuArt.Plate, Hot, true);
                    var capText = Txt(cap.transform, "K", 18, Color.white, TextAnchor.MiddleCenter); capText.text = key; capText.horizontalOverflow = HorizontalWrapMode.Overflow;
                    float cw = Mathf.Max(30, capText.preferredWidth + 18);
                    Place(cap.rectTransform, x, 1, cw, 26); Stretch(capText.rectTransform); x += cw + 8;
                }
                // the words are measured: what doesn't fit beside the key goes on a line of its own, never off the card
                var rest = Txt(row.transform, "Words", 18, Look.Ink, TextAnchor.MiddleLeft);
                rest.horizontalOverflow = HorizontalWrapMode.Overflow;
                float rows = 1;
                if (string.IsNullOrEmpty(key))
                {
                    rest.text = words; rest.horizontalOverflow = HorizontalWrapMode.Wrap; rest.verticalOverflow = VerticalWrapMode.Overflow; rest.alignment = TextAnchor.UpperLeft;
                    Place(rest.rectTransform, 0, 2, width, 200);
                    rows = Mathf.Max(1, Mathf.Ceil(rest.preferredHeight / 24f));
                    Place(rest.rectTransform, 0, 2, width, rows * 24f);
                }
                else
                {
                    // beside the key; words too long for the line wrap onto the next, under the key
                    rest.text = words; rest.horizontalOverflow = HorizontalWrapMode.Wrap; rest.verticalOverflow = VerticalWrapMode.Overflow; rest.alignment = TextAnchor.UpperLeft;
                    Place(rest.rectTransform, x, 2, width - x, 200);
                    rows = Mathf.Max(1, Mathf.Ceil(rest.preferredHeight / 24f));
                    Place(rest.rectTransform, x, 2, width - x, rows * 24f + 4);
                }
                Place((RectTransform)row.transform, left, top, width, rows * 27f);
                top += rows * 27f + 1;
            }
            c.height = Mathf.Max(t.small ? 58 : 88, top + (t.small ? 15 : 20));
            c.rt.sizeDelta = new Vector2(Wide, c.height);
            float b = t.small ? 38 : 60;
            c.bubble.anchorMin = c.bubble.anchorMax = new Vector2(0, 1); c.bubble.pivot = new Vector2(0.5f, 0.5f);
            c.bubble.anchoredPosition = new Vector2(t.small ? 34 : 50, t.small ? -c.height / 2f : -46); c.bubble.sizeDelta = new Vector2(b, b);
            c.count.transform.parent.gameObject.SetActive(c.n > 1);
            c.count.text = c.n > 9 ? "9+" : "×" + c.n;
            c.bar.gameObject.SetActive(t.stay == null);
        }

        void Click(Card c)
        {
            if (c.leaving) return;
            if (c.t.phone)
            {
                var at = c.t.phoneAt;
                foreach (var x in _cards) if (x.t.phone) Leave(x);
                OpenPhone(at);
                return;
            }
            c.t.open?.Invoke();
            Leave(c);
        }

        /// <summary>Raises the phone (if it isn't up) at a conversation or a screen.</summary>
        public static void OpenPhone(JObject at)
        {
            var hub = PhoneHub.Instance;
            if (hub != null && at != null) hub.OpenAt(at);
            if (PhoneDevice.Local == null) PhoneDevice.EnsureLocal();
            if (PhoneDevice.Local != null && !PhoneDevice.Local.Up) PhoneDevice.Local.Raise(true);
        }

        void Leave(Card c)
        {
            if (c.leaving) return;
            c.leaving = true; c.leaveAt = Time.unscaledTime;
        }

        void Hearts(Card c)
        {
            var rng = new System.Random(_cards.Count * 31 + (int)(Time.unscaledTime * 10));
            for (int i = 0; i < 5; i++)
            {
                var img = Img(_root, "Float", ToastArt.Get(i == 3 ? "sparkle" : "heart"), i % 2 == 0 ? Hot : Edge);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 0.5f);
                float s = 14 + (float)rng.NextDouble() * 16;
                rt.sizeDelta = new Vector2(s, s);
                var from = new Vector2(-Margin - Wide + 30 + (float)rng.NextDouble() * (Wide - 60), 0);
                _hearts.Add((rt, img, Time.unscaledTime + i * 0.07f, from, ((float)rng.NextDouble() - 0.5f) * 60f));
                img.enabled = false;
            }
        }

        static float Back(float t) { t = Mathf.Clamp01(t); const float c1 = 1.70158f, c3 = c1 + 1; float u = t - 1; return 1 + c3 * u * u * u + c1 * u * u; }

        // test (-tg-toasttest): a few of each kind, in time for the picture the test takes
        static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-toasttest") >= 0;
        int _testStep;
        void Test(float now)
        {
            float t = Time.timeSinceLevelLoad;
            if (_testStep == 0 && t > 7f) { _testStep = 1; Tell("person", "Mika", "has come in", "join:Mika"); }
            if (_testStep == 1 && t > 8f) { _testStep = 2; Say("door", "It's locked."); }
            if (_testStep == 2 && t > 9f)
            {
                _testStep = 3;
                Show(new Toast { icon = "message", title = "Mika", body = "are you coming down? I made tea", group = "phone:Mika", phone = true, phoneAt = new JObject { ["thread"] = "Mika" }, seconds = 30 });
            }
            if (_testStep == 3 && t > 10f)
            {
                _testStep = 4;
                Show(new Toast { icon = "message", title = "Mika", body = "and there are cookies, the nice ones with the jam in the middle that you said you liked last time we had them", group = "phone:Mika", phone = true, phoneAt = new JObject { ["thread"] = "Mika" }, seconds = 30 });
                Show(new Toast { icon = "call", title = "Cappie", body = "is calling you", group = "ringing", phone = true, stay = () => Time.timeSinceLevelLoad < 60f });
            }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            float now = Time.unscaledTime;
            Welcome(now);
            if (Testing) Test(now);

            float y = Margin;
            for (int i = _cards.Count - 1; i >= 0; i--)
            {
                var c = _cards[i];
                if (c.leaving && now - c.leaveAt > 0.32f) { Destroy(c.rt.gameObject); _cards.RemoveAt(i); continue; }
                if (!c.leaving)
                {
                    if (c.t.stay != null) { bool on; try { on = c.t.stay(); } catch (Exception) { on = false; } if (!on) Leave(c); else c.until = now + 1; }
                    else if (c.hover) c.until = Mathf.Max(c.until, now + 1.5f);
                    else if (LoadingScreen.Up) c.until = Mathf.Max(c.until, now + Mathf.Min(c.t.seconds, 6f));      // (nobody can see it under the loading screen: its time starts when that goes)
                    else if (now > c.until) Leave(c);
                }
                // where it sits: the newest lowest, the others above it
                float target = y;
                if (!c.leaving) y += c.height + Gap;
                if (!c.placed) { c.y = target; c.placed = true; }
                c.y = Mathf.Lerp(c.y, target, 1 - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                float enter = Back((now - c.born) / 0.45f);
                float slide = (1 - enter) * (Wide + 80);
                float alpha = Mathf.Clamp01((now - c.born) / 0.15f);
                if (c.leaving)
                {
                    float l = Mathf.Clamp01((now - c.leaveAt) / 0.3f);
                    slide += l * l * 160; alpha *= 1 - l;
                }
                c.rt.anchoredPosition = new Vector2(-Margin + slide, c.y);
                float scale = Mathf.Lerp(0.9f, 1f, enter) * (c.hover ? 1.03f : 1f);
                c.rt.localScale = Vector3.Lerp(c.rt.localScale, new Vector3(scale, scale, 1), 1 - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                c.cg.alpha = alpha;
                c.fill.color = c.hover ? Look.Tile : Fill;
                // the picture bobs as it lands (and again when more arrives)
                float p = now - c.popAt;
                float wig = Mathf.Sin(p * 11f) * 14f * Mathf.Exp(-p * 2.4f);
                c.bubble.localRotation = Quaternion.Euler(0, 0, wig);
                float pop = 1f + 0.22f * Mathf.Exp(-p * 5f) * Mathf.Cos(p * 9f);
                c.bubble.localScale = new Vector3(pop, pop, 1);
                if (c.bar.gameObject.activeSelf) c.bar.sizeDelta = new Vector2((Wide - 36) * Mathf.Clamp01((c.until - now) / Mathf.Max(0.1f, c.t.seconds)), 5);
            }

            for (int i = _hearts.Count - 1; i >= 0; i--)
            {
                var h = _hearts[i];
                float t = (now - h.born) / 1.3f;
                if (t < 0) continue;
                if (t >= 1 || h.rt == null) { if (h.rt != null) Destroy(h.rt.gameObject); _hearts.RemoveAt(i); continue; }
                h.img.enabled = true;
                float baseY = Margin + (_cards.Count > 0 ? _cards[_cards.Count - 1].height : 80);
                h.rt.anchoredPosition = h.from + new Vector2(h.drift * t + Mathf.Sin(t * 7f + i) * 6f, baseY - 6 + t * 90f);
                h.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 5f + i) * 20f);
                float grow = Mathf.Min(1, t * 5f);
                h.rt.localScale = new Vector3(grow, grow, 1);
                var col = h.img.color; col.a = 1 - t * t; h.img.color = col;
            }
        }

        // once each time the game is started, when you first stand in the house: the keys worth knowing
        bool _welcomed;
        void Welcome(float now)
        {
            if (_welcomed) return;
            var me = Together.Media.Radio.LocalPlayer();
            if (me == null || Cursor.lockState != CursorLockMode.Locked) { _welcomeAt = -1; return; }
            if (_welcomeAt < 0) _welcomeAt = now + 2.5f;
            if (now < _welcomeAt) return;
            _welcomed = true;
            string K(string id) => Controls.Describe(Controls.Get(id)[0]);
            Show(new Toast
            {
                icon = "home", title = "Welcome home", group = "welcome", seconds = 10f,
                body = $"{K("use")} uses what the pointer is on. {K("take")} picks a thing up and puts it down. Hold {K("hands")} for your hands.",
                phone = true,
            });
        }
    }
}
