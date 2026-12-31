using System.Collections.Generic;
using Together.Net;
using Together.Player;
using Together.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Games
{
    /// <summary>
    /// What is on the screen while I hold a paint gun: at the bottom right how many shots are left in it, what it is,
    /// my color and what is in my pouch (and a bar while it is being loaded); and, looking through a scope, the scope's
    /// own picture: a round window in black, fine cross lines, a mark under the middle for each distance the paint
    /// comes down at (they move as the scope looks further in), how many times nearer it is set, how far off what the
    /// middle is on is, and how much breath is left.
    /// </summary>
    public class GunHud : MonoBehaviour
    {
        Look.Line _ammo;
        RectTransform _bar, _barFill;
        GameObject _scope;
        RectTransform _window;
        Text _read, _hold;
        RectTransform _breath, _breathFill;
        readonly List<(RectTransform tick, Text label, float range)> _marks = new List<(RectTransform, Text, float)>();
        GunSpec _marksFor;
        RawImage _lens;
        static Texture2D _mask;

        /// <summary>What the bottom-right panel says right now (tests read it).</summary>
        public static string Shown { get; private set; } = "";
        public static string ScopeSays { get; private set; } = "";

        void Start()
        {
            var canvasGo = new GameObject("Gun HUD", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 39;      // (under the hint line and the centre pointer)
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;

            // ---- the scope (under the ammunition panel)
            _scope = new GameObject("Scope", typeof(RectTransform));
            _scope.transform.SetParent(canvasGo.transform, false);
            var sr = (RectTransform)_scope.transform; sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = sr.offsetMax = Vector2.zero;
            // the round window: a square as high as the screen, and black to either side of it
            var win = new GameObject("Window", typeof(RectTransform)); win.transform.SetParent(sr, false);
            _lens = win.AddComponent<RawImage>(); _lens.texture = Mask(); _lens.raycastTarget = false;
            _window = _lens.rectTransform; _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f); _window.sizeDelta = new Vector2(1080, 1080);
            foreach (int side in new[] { -1, 1 })
            {
                var b = Block(sr, "Side", Color.black);
                b.anchorMin = new Vector2(side < 0 ? 0f : 0.5f, 0f); b.anchorMax = new Vector2(side < 0 ? 0.5f : 1f, 1f);
                b.offsetMin = new Vector2(side < 0 ? -50f : 539f, -50f); b.offsetMax = new Vector2(side < 0 ? -539f : 50f, 50f);
            }
            var ink = new Color(0.05f, 0.03f, 0.05f, 0.92f);
            // cross lines: fine near the middle, heavy posts further out, a gap and a dot at the very middle
            Line(sr, new Vector2(-250, 0), new Vector2(-14, 0), 1.6f, ink); Line(sr, new Vector2(14, 0), new Vector2(250, 0), 1.6f, ink);
            Line(sr, new Vector2(0, 14), new Vector2(0, 250), 1.6f, ink); Line(sr, new Vector2(0, -14), new Vector2(0, -330), 1.6f, ink);
            Line(sr, new Vector2(-520, 0), new Vector2(-250, 0), 6f, ink); Line(sr, new Vector2(250, 0), new Vector2(520, 0), 6f, ink);
            Line(sr, new Vector2(0, 250), new Vector2(0, 520), 6f, ink); Line(sr, new Vector2(0, -330), new Vector2(0, -520), 6f, ink);
            for (int i = 1; i <= 5; i++)      // small ticks along the fine lines, to judge a lead by
                foreach (int s in new[] { -1, 1 })
                {
                    Line(sr, new Vector2(s * i * 40f, -5), new Vector2(s * i * 40f, 5), 1.4f, ink);
                    Line(sr, new Vector2(-5, i * 40f), new Vector2(5, i * 40f), 1.4f, ink);
                }
            var dot = Block(sr, "Dot", new Color(0.92f, 0.16f, 0.36f, 0.95f)); dot.sizeDelta = new Vector2(4, 4);
            for (int i = 0; i < 6; i++)
            {
                var tick = Block(sr, "Fall " + i, ink); tick.sizeDelta = new Vector2(44, 1.8f);
                var label = Look.Words(sr, "Fall words " + i, 17, new Color(0.05f, 0.03f, 0.05f, 0.95f), TextAnchor.MiddleLeft);
                label.rectTransform.sizeDelta = new Vector2(120, 22); label.horizontalOverflow = HorizontalWrapMode.Overflow;
                _marks.Add((tick, label, 0));
            }
            var plate = Look.Panel(sr, "Reading"); var pr = plate.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.anchoredPosition = new Vector2(0, -452); pr.sizeDelta = new Vector2(330, 46);
            _read = Look.Words(pr, "Words", 26, Look.Bright); _read.rectTransform.anchorMin = Vector2.zero; _read.rectTransform.anchorMax = Vector2.one; _read.rectTransform.offsetMin = _read.rectTransform.offsetMax = Vector2.zero;
            _breath = Look.Panel(sr, "Breath", Look.Shade).rectTransform; _breath.anchorMin = _breath.anchorMax = new Vector2(0.5f, 0.5f); _breath.anchoredPosition = new Vector2(0, -492); _breath.sizeDelta = new Vector2(240, 12);
            _breathFill = Look.Panel(_breath, "Left", Look.Edge).rectTransform; _breathFill.anchorMin = new Vector2(0, 0); _breathFill.anchorMax = new Vector2(1, 1); _breathFill.offsetMin = new Vector2(2, 2); _breathFill.offsetMax = new Vector2(-2, -2);
            _hold = Look.Words(sr, "Hold", 18, Look.Faint); _hold.rectTransform.anchorMin = _hold.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); _hold.rectTransform.anchoredPosition = new Vector2(0, -514); _hold.rectTransform.sizeDelta = new Vector2(600, 24);
            _scope.SetActive(false);

            // ---- what is in the gun
            _ammo = new Look.Line(canvasGo.transform, "Gun", new Vector2(1f, 0f), new Vector2(-36, 36), 40, 21, 520f);
            _bar = Look.Panel(canvasGo.transform, "Loading", Look.Shade).rectTransform; _bar.anchorMin = _bar.anchorMax = new Vector2(1f, 0f); _bar.pivot = new Vector2(1f, 0f); _bar.anchoredPosition = new Vector2(-36, 18); _bar.sizeDelta = new Vector2(240, 12);
            _barFill = Look.Panel(_bar, "Done", Look.Edge).rectTransform; _barFill.anchorMin = Vector2.zero; _barFill.anchorMax = Vector2.one; _barFill.offsetMin = new Vector2(2, 2); _barFill.offsetMax = new Vector2(-2, -2);
            _bar.gameObject.SetActive(false);
        }

        static RectTransform Block(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
            var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            return rt;
        }

        static void Line(Transform parent, Vector2 a, Vector2 b, float thick, Color c)
        {
            var rt = Block(parent, "Line", c);
            rt.anchoredPosition = (a + b) / 2f;
            bool across = Mathf.Abs(a.y - b.y) < 0.01f;
            rt.sizeDelta = across ? new Vector2(Mathf.Abs(b.x - a.x), thick) : new Vector2(thick, Mathf.Abs(b.y - a.y));
        }

        /// <summary>The scope's window: clear in the middle, a soft dark rim, black outside the circle.</summary>
        static Texture2D Mask()
        {
            if (_mask != null) return _mask;
            const int N = 512;
            _mask = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Scope window" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float r = Mathf.Sqrt((x - N / 2f + 0.5f) * (x - N / 2f + 0.5f) + (y - N / 2f + 0.5f) * (y - N / 2f + 0.5f)) / (N / 2f);
                    float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f, 0.965f, r));      // the tube's shadow towards the edge
                    float a = r >= 0.97f ? 1f : Mathf.Max(rim * rim * 0.85f, Mathf.InverseLerp(0.955f, 0.97f, r));
                    px[y * N + x] = new Color(0, 0, 0, a);
                }
            _mask.SetPixels32(px); _mask.Apply(false, true);
            return _mask;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            var t = Holder.Current;
            var g = t != null ? t.gun : null;
            var me = Media.Radio.LocalPlayer();
            bool mine = g != null && me != null && !me.aiDriven && !FirstPersonController.PointerMode && !Build.BuildMode.Active;
            if (!mine) { _ammo.Hide(); _bar.gameObject.SetActive(false); _scope.SetActive(false); Shown = ""; ScopeSays = ""; return; }

            int left = PaintGuns.Left(t);
            string under = PaintGuns.Cap(g.name);
            if (!g.confetti) under += " · " + PaintGuns.ColourNames[PaintGuns.MyColour];
            if (PaintGuns.Limited) { int pods = PaintGuns.Pods(g); under += pods == 1 ? " · 1 load in your pouch" : $" · {pods} loads in your pouch"; }
            string main = PaintGuns.Reloading ? "Loading" : left + " / " + g.shots;
            bool low = !PaintGuns.Reloading && left == 0;
            if (low) under = PaintGuns.Pods(g) > 0 ? $"Empty: {Controls.Name("reload")} loads it" : "Empty, and nothing in your pouch";
            _ammo.Say(main, under, low);
            Shown = main + " | " + under;
            _bar.gameObject.SetActive(PaintGuns.Reloading);
            if (PaintGuns.Reloading) _barFill.anchorMax = new Vector2(Mathf.Max(0.02f, PaintGuns.ReloadPart), 1f);

            bool scope = Aim.ScopeUp;
            if (_scope.activeSelf != scope) _scope.SetActive(scope);
            if (!scope) { ScopeSays = ""; return; }
            // the marks: where the paint comes down at each distance, as far under the middle as the scope shows it now
            if (_marksFor != g)
            {
                _marksFor = g;
                float[] at = g.reach >= 1000f ? new[] { 100f, 200f, 300f, 400f, 500f, 600f } : new[] { 50f, 100f, 150f, 200f, 250f, 300f };
                for (int i = 0; i < _marks.Count; i++) _marks[i] = (_marks[i].tick, _marks[i].label, at[i]);
            }
            float perDegree = 540f / Mathf.Tan(Aim.Fov * 0.5f * Mathf.Deg2Rad) * Mathf.Deg2Rad;      // (canvas units for one degree, near the middle)
            foreach (var (tick, label, range) in _marks)
            {
                float y = -Aim.FallAngle(g, range) * perDegree;
                bool show = y < -9f && y > -325f;
                tick.gameObject.SetActive(show); label.gameObject.SetActive(show);
                if (!show) continue;
                tick.anchoredPosition = new Vector2(0, y);
                label.rectTransform.anchoredPosition = new Vector2(88, y);
                string words = Units.Distance(range);
                if (label.text != words) label.text = words;
            }
            string far = Aim.Range > 0 ? Units.Distance(Aim.Range) : "nothing there";
            ScopeSays = $"×{Aim.Setting(g):0.#}   {far}";
            if (_read.text != ScopeSays) _read.text = ScopeSays;
            _breathFill.anchorMax = new Vector2(Mathf.Max(0.02f, Aim.Breath), 1f);
            string hold = Aim.Holding ? "Holding your breath" : Aim.Breath < 0.25f ? "Out of breath" : $"{Controls.Name("run")} holds your breath · the wheel looks nearer and further";
            if (_hold.text != hold) _hold.text = hold;
        }
    }
}
