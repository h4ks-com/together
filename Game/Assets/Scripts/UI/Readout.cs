using UnityEngine;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// One line at the top of the screen, and a smaller one under it, for as long as something says them each frame: a
    /// plane's speed and height, a handstand's time, a fishing line's strain. On a panel of the game's look (Look.Line),
    /// as big as its words; it goes away by itself the frame nobody says anything.
    /// </summary>
    public class Readout : MonoBehaviour
    {
        static Readout _it;
        Canvas _canvas; Look.Line _line; int _frame = -9;
        /// <summary>What was last said (for checking; kept in a game with no window too).</summary>
        public static string Last { get; private set; } = "";
        public static string LastUnder { get; private set; } = "";

        /// <summary>Say it this frame. warn: in the warning colour (the words must say what is wrong as well).</summary>
        public static void Say(string line, string under = null, bool warn = false)
        {
            line = Units.Text(line); under = Units.Text(under);
            Last = line ?? ""; LastUnder = under ?? "";
            if (Together.Net.NetGame.Headless || (Application.isBatchMode && !Look.Testing)) return;
            if (_it == null) { _it = new GameObject("Readout").AddComponent<Readout>(); DontDestroyOnLoad(_it.gameObject); _it.Make(); }
            _it._frame = Time.frameCount;
            _it._line.Say(Last, LastUnder, warn);
        }

        void Make()
        {
            _canvas = new GameObject("Readout canvas").AddComponent<Canvas>();
            _canvas.transform.SetParent(transform, false);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 38;
            var sc = _canvas.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            _line = new Look.Line(_canvas.transform, "Readout", new Vector2(0.5f, 1f), new Vector2(0, -22), 30, 23, 1100f);
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("screens on top");
            if (Time.frameCount - _frame > 1 && _line != null && _line.Shown) _line.Hide();
        }
    }
}
