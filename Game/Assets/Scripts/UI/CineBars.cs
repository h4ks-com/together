using UnityEngine;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// The black bars of the cinematic camera (FirstPersonController.Cine.cs): one at the top and one at the bottom,
    /// sliding in when it takes the picture and out when it gives it back. Between them the picture is as wide as a
    /// cinema's (2.39 to 1), and on a screen that is nearly that wide already they are still a sixteenth of its height
    /// each, so that it always looks like a film. For a few seconds the lower bar says how to get my own camera back.
    /// They are not part of what the cinematic camera hides (Console.HudKeeps).
    /// </summary>
    public class CineBars : MonoBehaviour
    {
        static CineBars _it;
        Canvas _canvas; RectTransform _top, _bottom; Text _words;
        float _part, _saidAt = -99f;

        /// <summary>They are asked for (for checking; kept in a game with no window too).</summary>
        public static bool Wanted { get; private set; }
        /// <summary>What the lower bar says, or last said.</summary>
        public static string Said { get; private set; } = "";
        /// <summary>How far in they are, 0 to 1.</summary>
        public static float Part => _it != null ? _it._part : 0f;
        /// <summary>How long the words stay (seconds).</summary>
        public const float WordsFor = 4.5f;

        /// <summary>In or out. words: what the lower bar says for a few seconds as they come in (null: nothing).</summary>
        public static void Show(bool on, string words)
        {
            Wanted = on;
            if (on) Said = words ?? "";
            if (Together.Net.NetGame.Headless || (Application.isBatchMode && !Look.Testing)) return;
            if (_it == null)
            {
                if (!on) return;
                _it = new GameObject("Cinematic bars").AddComponent<CineBars>(); DontDestroyOnLoad(_it.gameObject); _it.Make();
            }
            if (on) { _it._saidAt = string.IsNullOrEmpty(words) ? -99f : Time.unscaledTime; _it._words.text = words ?? ""; }
        }

        /// <summary>How high one bar is when it is all the way in, in dots of the screen.</summary>
        public static float BarHeight(float wide, float high) => Mathf.Max(high * 0.0625f, (high - wide / 2.39f) * 0.5f);

        void Make()
        {
            _canvas = new GameObject("Cinematic bars canvas").AddComponent<Canvas>();
            _canvas.transform.SetParent(transform, false);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 36;      // (over the world's marks, under a menu)
            Together.Console.HudKeeps.Add(_canvas);
            _top = Bar("Top", 1f); _bottom = Bar("Bottom", 0f);
            _words = Look.Words(_bottom, "Words", 22, Look.Faint, TextAnchor.MiddleCenter);
            var wr = _words.rectTransform; wr.anchorMin = Vector2.zero; wr.anchorMax = Vector2.one; wr.offsetMin = wr.offsetMax = Vector2.zero;
            _words.raycastTarget = false;
            _canvas.enabled = false;
        }

        RectTransform Bar(string name, float edge)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(_canvas.transform, false);
            var img = go.AddComponent<Image>(); img.color = Color.black; img.raycastTarget = false;
            var rt = img.rectTransform; rt.anchorMin = new Vector2(0f, edge); rt.anchorMax = new Vector2(1f, edge); rt.pivot = new Vector2(0.5f, edge);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
            return rt;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            _part = Mathf.MoveTowards(_part, Wanted ? 1f : 0f, Time.unscaledDeltaTime / 0.45f);
            bool any = _part > 0.001f;
            if (_canvas.enabled != any) _canvas.enabled = any;
            if (!any) return;
            float bar = BarHeight(Screen.width, Screen.height) * Mathf.SmoothStep(0f, 1f, _part) / Mathf.Max(0.01f, _canvas.scaleFactor);
            _top.sizeDelta = new Vector2(0f, bar); _bottom.sizeDelta = new Vector2(0f, bar);
            // the words: in with the bars, there for a few seconds, then fading away
            float since = Time.unscaledTime - _saidAt, a = Wanted && since < WordsFor ? Mathf.Clamp01(_part * 2f - 1f) * Mathf.Clamp01((WordsFor - since) / 0.7f) : 0f;
            _words.fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.024f / Mathf.Max(0.01f, _canvas.scaleFactor)));
            var col = Look.Faint; col.a *= a; _words.color = col;
            if (_words.gameObject.activeSelf != a > 0.001f) _words.gameObject.SetActive(a > 0.001f);
        }
    }
}
