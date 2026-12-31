using Together.Build;
using Together.Games;
using Together.Net;
using Together.Phone;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// The centre pointer: a small dot in a thin ring at the exact middle of the screen, which is where Use (E) and
    /// every tool aims. Over something Use would work on, the ring opens out pink and a small label under it says the
    /// key and what it will do, in one word ("E  chop", "E  open"); over something that can be picked up or dragged
    /// a line shows a hand, the pick-up key and "take" or "drag", and while carrying, "place" or "drop". The plain
    /// things (a door, a seat) get no label: the ring opening is their sign. With a paint gun out the dot takes the paint's colour. It is not shown while the
    /// mouse is a pointer (phone up, menu, build mode, a screen in use).
    /// </summary>
    public class Reticle : MonoBehaviour
    {
        Image _ring, _ringShade, _dot, _dotShade;
        float _next, _open;
        string _word, _take, _second;

        /// <summary>One line under the pointer: a key cap, perhaps a hand, and a few words.</summary>
        class Row
        {
            public RectTransform root; public Image cap, hand; public Text capText, words;
            string _shown;
            public void Set(string key, string text, bool withHand, float y)
            {
                root.gameObject.SetActive(!string.IsNullOrEmpty(text));
                if (string.IsNullOrEmpty(text)) return;
                root.anchoredPosition = new Vector2(0, y);
                string all = key + "|" + text + "|" + withHand;
                if (all == _shown) return;
                _shown = all;
                capText.text = key;
                words.text = text;
                float capW = Mathf.Max(30, capText.preferredWidth + 18), wordsW = words.preferredWidth;
                float x = 12;
                hand.gameObject.SetActive(withHand);
                if (withHand) { Put(hand.rectTransform, x, 24, 24); x += 30; }
                Put(cap.rectTransform, x, capW, 28); x += capW + 9;
                Put(words.rectTransform, x, wordsW, 28); x += wordsW + 14;
                root.sizeDelta = new Vector2(x, 38);
            }
        }
        readonly Row[] _rows = new Row[3];
        /// <summary>What Use would do with what the pointer is on, as last worked out (tests read it).</summary>
        public static string Word { get; private set; }

        void Start()
        {
            var canvasGo = new GameObject("Center pointer", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 41;
            var font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Image Img(Transform parent, string name, string art, Color colour, float size)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var img = go.AddComponent<Image>();
                img.sprite = art == "plate" ? MenuArt.Plate : ToastArt.Get(art); img.color = colour; img.raycastTarget = false;
                if (art == "plate") { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f; }
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                img.rectTransform.sizeDelta = new Vector2(size, size);
                return img;
            }
            // (a dark copy under each white mark keeps it visible against a bright wall or window)
            _ringShade = Img(canvasGo.transform, "Ring shade", "ring", new Color(Look.Shade.r, Look.Shade.g, Look.Shade.b, 0.45f), 30);
            _ring = Img(canvasGo.transform, "Ring", "ring", Color.white, 26);
            _dotShade = Img(canvasGo.transform, "Dot shade", "disc", new Color(Look.Shade.r, Look.Shade.g, Look.Shade.b, 0.6f), 9);
            _dot = Img(canvasGo.transform, "Dot", "disc", Color.white, 6);

            Text Txt(Transform parent, int size, TextAnchor anchor)
            {
                var go = new GameObject("Text", typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var t = go.AddComponent<Text>();
                t.font = font; t.fontSize = size; t.color = Color.white; t.alignment = anchor; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                return t;
            }
            for (int i = 0; i < _rows.Length; i++)
            {
                var label = new GameObject("Label " + i, typeof(RectTransform));
                label.transform.SetParent(canvasGo.transform, false);
                var row = _rows[i] = new Row { root = (RectTransform)label.transform };
                row.root.anchorMin = row.root.anchorMax = new Vector2(0.5f, 0.5f); row.root.pivot = new Vector2(0.5f, 1f);
                var pill = Img(label.transform, "Pill", "plate", Look.Plate, 10);
                pill.rectTransform.anchorMin = Vector2.zero; pill.rectTransform.anchorMax = Vector2.one; pill.rectTransform.offsetMin = pill.rectTransform.offsetMax = Vector2.zero;
                row.cap = Img(label.transform, "Key", "plate", Look.Hot, 10);
                row.hand = Img(label.transform, "Hand", "hand", Color.white, 24);
                row.capText = Txt(row.cap.transform, 19, TextAnchor.MiddleCenter);
                row.capText.rectTransform.anchorMin = Vector2.zero; row.capText.rectTransform.anchorMax = Vector2.one; row.capText.rectTransform.offsetMin = row.capText.rectTransform.offsetMax = Vector2.zero;
                row.words = Txt(label.transform, 21, TextAnchor.MiddleLeft);
                row.words.color = Look.Bright;
                label.SetActive(false);
            }
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        }

        void Show(bool on)
        {
            if (_ring.enabled == on && _dot.enabled == on) return;
            _ring.enabled = _ringShade.enabled = _dot.enabled = _dotShade.enabled = on;
            if (!on) foreach (var row in _rows) row.root.gameObject.SetActive(false);
        }

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            if (_ring == null) return;
            var me = Together.Media.Radio.LocalPlayer();
            bool aiming = me != null && !me.aiDriven && Cursor.lockState == CursorLockMode.Locked && !FirstPersonController.PointerMode && !BuildMode.Active && !me.inputCaptured;
            if (!aiming) { Show(false); Word = null; return; }
            if (Aim.ScopeUp) { Show(false); return; }      // (a scope has its own cross lines)
            Show(true);

            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.08f;
                _word = me.HandsHeld ? null : WordFor(me, out _);
                var hands = Hands.Instance;
                _take = hands != null && (!me.HandsHeld || hands.QuickHolding) ? hands.TakeWord : null;
                Word = _word; _second = Together.Fireworks.FireThings.SecondWord(me);
                Relabel();
            }

            // a paint gun in hand: the dot is the paint
            var g = Holder.Current;
            bool gun = g != null && g.gun != null;
            Color tint = gun ? (g.gun.confetti ? Color.white : PaintGuns.Colours[PaintGuns.MyColour]) : _word != null || _take != null ? new Color(1f, 0.49f, 0.76f) : Color.white;
            _open = Mathf.Lerp(_open, _word != null || _take != null ? 1 : 0, 1 - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            float pulse = _word != null || _take != null ? 1.5f * Mathf.Sin(Time.unscaledTime * 6f) : 0;
            float ring = (gun ? 30 : 22) + 12 * _open + pulse;
            _ring.rectTransform.sizeDelta = new Vector2(ring, ring);
            _ringShade.rectTransform.sizeDelta = new Vector2(ring + 4, ring + 4);
            _ring.color = new Color(tint.r, tint.g, tint.b, 0.6f + 0.4f * _open);
            float dot = gun ? 9 : 6;
            _dot.rectTransform.sizeDelta = new Vector2(dot, dot);
            _dotShade.rectTransform.sizeDelta = new Vector2(dot + 3, dot + 3);
            _dot.color = tint;
        }

        void Relabel()
        {
            string K(string id) => Controls.Describe(Controls.Get(id)[0]);
            float y = -34;
            _rows[0].Set(K("use"), _word, false, y); if (!string.IsNullOrEmpty(_word)) y -= 44;
            _rows[1].Set(K("take"), _take, true, y); if (!string.IsNullOrEmpty(_take)) y -= 44;
            _rows[2].Set(K("fire"), _second, false, y);
        }

        static void Put(RectTransform rt, float left, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(left, 0); rt.sizeDelta = new Vector2(width, height);
        }

        /// <summary>What Use would do with what this player is looking at, in one word (null: nothing; empty: something
        /// too plain to need a label, a door or a seat). Follows
        /// FirstPersonController.UseHit, in the same order. hands: nothing for Use, but it is something the hands can
        /// take hold of.</summary>
        public static string WordFor(FirstPersonController me, out bool hands) { try { return WordOf(me, out hands); } finally { me.Means(null); } }
        static string WordOf(FirstPersonController me, out bool hands)
        {
            hands = false;
            if (me.Seated) return "";
            if (me.Aboard is Together.Ships.Ship ship && ship.WordAboard(me) is string word) return word;
            if (me.PersonAhead() != null) return "hug";
            var beast = Together.Animals.Creature.Pointed(me, me.LookingAt(out var past) ? past.distance : float.MaxValue);
            if (beast != null) return beast.word != null ? beast.word(me) : "stroke";
            var fishWord = Together.Animals.FishKeep.WordHeld(me);
            if (fishWord != null) return fishWord;
            var fireWord = Together.Fireworks.FireThings.WordHeld(me);
            if (fireWord != null) return fireWord;
            var held = Holder.Current;
            const string letGo = "release";
            bool pushing = Together.Build.ShopTrolley.Mine != null;      // (Use on anything without its own use lets go)
            if (!me.LookingToUse(out var hit)) return pushing ? letGo : held != null ? "place" : null;
            me.Means(hit);      // (a cooker is asked about the ring that is meant)
            var col = hit.collider;
            var tank = col.GetComponentInParent<Together.Animals.FishTank>();
            if (tank != null) return tank.Word();
            var tool = col.GetComponentInParent<Tool>();
            if (tool != null) return "take";
            var rack = col.GetComponentInParent<Rack>();
            if (rack != null) return held != null ? "hang" : "take";
            if (col.GetComponentInParent<CueBall>() != null) return "take";
            if (col.GetComponentInParent<PoolTable>() != null) return held != null && held.IsCue ? null : "rack";
            if (col.GetComponentInParent<ChessBoard>() != null) return "reset";
            if (col.GetComponentInParent<Together.Media.Radio>() != null) return "station";
            var disco = col.GetComponentInParent<DiscoBall>();
            if (disco != null) return disco.On ? "off" : "on";
            var laser = col.GetComponentInParent<LaserMachine>();
            if (laser != null) return laser.On ? "off" : "on";
            var smoke = col.GetComponentInParent<SmokeMachine>();
            if (smoke != null) return smoke.On ? "off" : "on";
            if (col.GetComponentInParent<Washer>() != null) return Mess.OnPerson((byte)(NetGame.Instance != null ? NetGame.Instance.MyId : 0)) > 0 ? "wash" : null;
            // (a secret door's spot and a ladder say their own piece, and a secret stays one)
            if (col.GetComponentInParent<SecretSpot>() != null || col.GetComponentInParent<Ladder>() != null) return null;
            var openPart = col.GetComponentInParent<Together.Build.OpenPart>();
            if (openPart != null) return openPart.Word;
            var worded = col.GetComponentInParent<Together.Cooking.IWorded>();      // food, pans, plates, the cooker, the sink say their own piece
            if (worded != null)
            {
                string say = worded.Word(me);
                if (say != null) return say;
                if (pushing && col.GetComponentInParent<IUsable>() == null) return letGo;
                var thing = col.GetComponentInParent<Placed>();
                hands = thing != null && Hands.CanTake(thing);
                return null;
            }
            if (col.GetComponentInParent<IUsable>() != null) return "use";
            if (col.GetComponentInParent<Jacket>() != null) return "wear";
            var door = col.GetComponentInParent<Door>();
            if (door != null)
            {
                door = door.Target;
                if (door.secret) return null;
                if (door.locked) return Together.Build.Npc.IsHers(door) ? Together.Build.Npc.DoorWord(door) : "locked";
                return "";
            }
            if (pushing) return letGo;
            if (Seats.TryFind(hit, me.transform.position, me.Yaw, out _, out _)) return "";
            if (held != null) return "place";
            var placed = col.GetComponentInParent<Placed>();
            hands = placed != null && Hands.CanTake(placed);
            return null;
        }
    }
}
