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
    /// key and what it will do ("E  sit down", "E  pick up the cue"); over something only your hands can move, it shows
    /// a hand and the hands key. With a paint gun out the dot takes the paint's colour. It is not shown while the
    /// mouse is a pointer (phone up, menu, build mode, a screen in use).
    /// </summary>
    public class Reticle : MonoBehaviour
    {
        Image _ring, _ringShade, _dot, _dotShade, _pill, _cap, _hand;
        Text _capText, _words;
        RectTransform _label;
        float _next, _open;
        string _word; bool _hands;
        /// <summary>What Use would do with what the pointer is on, as last worked out (tests read it).</summary>
        public static string Word { get; private set; }

        void Start()
        {
            var canvasGo = new GameObject("Centre pointer", typeof(RectTransform));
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
            _ringShade = Img(canvasGo.transform, "Ring shade", "ring", new Color(0, 0, 0, 0.35f), 30);
            _ring = Img(canvasGo.transform, "Ring", "ring", Color.white, 26);
            _dotShade = Img(canvasGo.transform, "Dot shade", "disc", new Color(0, 0, 0, 0.5f), 9);
            _dot = Img(canvasGo.transform, "Dot", "disc", Color.white, 6);

            var label = new GameObject("Label", typeof(RectTransform));
            label.transform.SetParent(canvasGo.transform, false);
            _label = (RectTransform)label.transform;
            _label.anchorMin = _label.anchorMax = new Vector2(0.5f, 0.5f); _label.pivot = new Vector2(0.5f, 1f);
            _label.anchoredPosition = new Vector2(0, -34);
            _pill = Img(label.transform, "Pill", "plate", new Color(0.30f, 0.05f, 0.25f, 0.78f), 10);
            _pill.rectTransform.anchorMin = Vector2.zero; _pill.rectTransform.anchorMax = Vector2.one; _pill.rectTransform.offsetMin = _pill.rectTransform.offsetMax = Vector2.zero;
            _cap = Img(label.transform, "Key", "plate", new Color(0.98f, 0.33f, 0.66f), 10);
            _hand = Img(label.transform, "Hand", "hand", Color.white, 24);
            Text Txt(Transform parent, int size, TextAnchor anchor)
            {
                var go = new GameObject("Text", typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var t = go.AddComponent<Text>();
                t.font = font; t.fontSize = size; t.color = Color.white; t.alignment = anchor; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                return t;
            }
            _capText = Txt(_cap.transform, 19, TextAnchor.MiddleCenter);
            _capText.rectTransform.anchorMin = Vector2.zero; _capText.rectTransform.anchorMax = Vector2.one; _capText.rectTransform.offsetMin = _capText.rectTransform.offsetMax = Vector2.zero;
            _words = Txt(label.transform, 21, TextAnchor.MiddleLeft);
            _words.color = new Color(1f, 0.9f, 0.97f);
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        }

        void Show(bool on)
        {
            if (_ring.enabled == on && _dot.enabled == on) return;
            _ring.enabled = _ringShade.enabled = _dot.enabled = _dotShade.enabled = on;
            if (!on) _label.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_ring == null) return;
            var me = Together.Media.Radio.LocalPlayer();
            bool aiming = me != null && !me.aiDriven && Cursor.lockState == CursorLockMode.Locked && !FirstPersonController.PointerMode && !BuildMode.Active && !me.inputCaptured;
            if (!aiming) { Show(false); Word = null; return; }
            Show(true);

            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.08f;
                _word = me.HandsHeld ? null : WordFor(me, out _hands);
                if (me.HandsHeld) _hands = false;
                Word = _word;
                Relabel();
            }

            // a paint gun in hand: the dot is the paint
            var g = Holder.Current;
            bool gun = g != null && g.gun != null;
            Color tint = gun ? (g.gun.confetti ? Color.white : PaintGuns.Colours[PaintGuns.MyColour]) : _word != null ? new Color(1f, 0.49f, 0.76f) : Color.white;
            _open = Mathf.Lerp(_open, _word != null ? 1 : 0, 1 - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            float pulse = _word != null ? 1.5f * Mathf.Sin(Time.unscaledTime * 6f) : 0;
            float ring = (gun ? 30 : 22) + 12 * _open + pulse;
            _ring.rectTransform.sizeDelta = new Vector2(ring, ring);
            _ringShade.rectTransform.sizeDelta = new Vector2(ring + 4, ring + 4);
            _ring.color = new Color(tint.r, tint.g, tint.b, 0.6f + 0.4f * _open);
            float dot = gun ? 9 : 6;
            _dot.rectTransform.sizeDelta = new Vector2(dot, dot);
            _dotShade.rectTransform.sizeDelta = new Vector2(dot + 3, dot + 3);
            _dot.color = tint;
        }

        string _shown; bool _shownHands;
        void Relabel()
        {
            string text = _word ?? (_hands ? "your hands can move this" : null);
            bool hands = _word == null && _hands;
            _label.gameObject.SetActive(text != null);
            if (text == null || (text == _shown && hands == _shownHands)) return;
            _shown = text; _shownHands = hands;
            string key = Controls.Describe(Controls.Get(hands ? "hands" : "use")[0]);
            _capText.text = key;
            _words.text = text;
            float capW = Mathf.Max(30, _capText.preferredWidth + 18), wordsW = _words.preferredWidth;
            float x = 12;
            _hand.gameObject.SetActive(hands);
            if (hands) { Put(_hand.rectTransform, x, 24, 24); x += 30; }
            Put(_cap.rectTransform, x, capW, 28); x += capW + 9;
            Put(_words.rectTransform, x, wordsW, 28); x += wordsW + 14;
            _label.sizeDelta = new Vector2(x, 38);
        }

        static void Put(RectTransform rt, float left, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(left, 0); rt.sizeDelta = new Vector2(width, height);
        }

        /// <summary>What Use would do with what this player is looking at, in a few words (null: nothing). Follows
        /// FirstPersonController.UseHit, in the same order. hands: nothing for Use, but it is something the hands can
        /// take hold of.</summary>
        public static string WordFor(FirstPersonController me, out bool hands)
        {
            hands = false;
            if (me.Seated) return "stand up";
            var held = Holder.Current;
            if (!me.LookingAt(out var hit)) return held != null ? "put it down" : null;
            var col = hit.collider;
            var tool = col.GetComponentInParent<Tool>();
            if (tool != null) return tool.IsCue ? "pick up the cue" : tool.gun != null && tool.gun.confetti ? "take the confetti gun" : "take the paint gun";
            var rack = col.GetComponentInParent<Rack>();
            if (rack != null) return held != null ? "hang it on the rack" : "take one from the rack";
            if (col.GetComponentInParent<CueBall>() != null) return "pick up the cue ball";
            if (col.GetComponentInParent<PoolTable>() != null) return held != null && held.IsCue ? null : "rack the balls";
            if (col.GetComponentInParent<ChessBoard>() != null) return "set the pieces back";
            if (col.GetComponentInParent<Together.Media.Radio>() != null) return "next station";
            var disco = col.GetComponentInParent<DiscoBall>();
            if (disco != null) return disco.On ? "switch the disco ball off" : "switch the disco ball on";
            var laser = col.GetComponentInParent<LaserMachine>();
            if (laser != null) return laser.On ? "switch the lasers off" : "switch the lasers on";
            var smoke = col.GetComponentInParent<SmokeMachine>();
            if (smoke != null) return smoke.On ? "switch the smoke off" : "switch the smoke on";
            if (col.GetComponentInParent<Washer>() != null) return Mess.OnPerson((byte)(NetGame.Instance != null ? NetGame.Instance.MyId : 0)) > 0 ? "wash the paint off" : null;
            // (a secret door's spot and a ladder say their own piece, and a secret stays one)
            if (col.GetComponentInParent<SecretSpot>() != null || col.GetComponentInParent<Ladder>() != null) return null;
            var openPart = col.GetComponentInParent<Together.Build.OpenPart>();
            if (openPart != null) return openPart.Word;
            var worded = col.GetComponentInParent<Together.Cooking.IWorded>();      // food, pans, plates, the cooker, the sink say their own piece
            if (worded != null)
            {
                string say = worded.Word(me);
                if (say != null) return say;
                var thing = col.GetComponentInParent<Placed>();
                hands = thing != null && Hands.CanTake(thing);
                return null;
            }
            if (col.GetComponentInParent<IUsable>() != null) return "use";
            if (col.GetComponentInParent<Jacket>() != null) return "put the jacket on";
            var door = col.GetComponentInParent<Door>();
            if (door != null)
            {
                door = door.Target;
                if (door.secret) return null;
                if (door.locked) return "locked";
                return door.State != 0 && door.Propped ? "let the door shut" : "prop the door open";
            }
            if (Seats.TryFind(hit, me.transform.position, me.Yaw, out _, out _)) return "sit down";
            if (held != null) return "put it down here";
            var placed = col.GetComponentInParent<Placed>();
            hands = placed != null && Hands.CanTake(placed);
            return null;
        }
    }
}
