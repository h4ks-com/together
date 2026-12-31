using Together.Games;
using Together.Net;
using Together.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Ships
{
    /// <summary>What one sees on the screen while at a cannon, at the pumps or holding planks to a hole: one small plum panel with a bar, and over the sea a quiet ring where the
    /// ball would come down. All of it moves slowly.</summary>
    public static class GunHud
    {
        static GameObject _go; static CanvasGroup _all, _ringGroup; static Text _title, _line, _far; static Image _bar; static RectTransform _ring, _canvas; static float _shown, _part, _calc; static Vector3 _fall, _fallShown; static bool _falls; static string _t, _l;
        static bool Off => NetGame.Headless || Application.isBatchMode || Town.Town.Blind;
        static string K(string id) => Player.Controls.Name(id);

        /// <summary>Title, line and bar for what my hands are at (null: nothing).</summary>
        public static string State(out string line, out float part)
        {
            line = ""; part = 0; var g = Ship.ManGun; var s = Ship.ManShip;
            if (g != null && s != null)
            {
                part = g.stage < 3 ? g.work : 1; string shot = ShipGuns.Shot(g.shot).name;
                line = g.stage >= 3 ? g.Ready ? $"Loaded with {shot}. {K("fire")} fires" : "Running out" : $"{Ship.StageWords[g.stage]}: hold {K("fire")}" + (g.stage < 2 ? $"   ({shot})" : ""); return $"{ShipGuns.Of(g.kind).name}, {g.Side}";
            }
            if (Ship.PatchHole != null && Ship.PatchShip != null) { part = Ship.PatchPart; line = $"Hold {K("use")}"; return "Planks against the hole"; }
            if (Ship.PumpShip != null) { part = Ship.PumpShip.state.water; line = part <= 0.001f ? "She's dry" : $"Water in the hold: {part * 100:0}%   Hold {K("forward")}"; return "At the pump"; }
            return null;
        }
        /// <summary>Where a ball from this gun would come down on the sea as she points now.</summary>
        public static bool Falls(Ship s, Ship.Gun g, out Vector3 at)
        {
            s.Muzzle(g, out var p, out var d); var v = d * (g.K.speed * ShipGuns.Shot(g.shot).speed) + s.Velocity; float gr = -Physics.gravity.y, h = p.y - Ship.World_Sea, t = (v.y + Mathf.Sqrt(Mathf.Max(0, v.y * v.y + 2 * gr * h))) / gr; at = p + v * t; at.y = Ship.World_Sea; return t > 0;
        }

        public static void Tick()
        {
            if (Off) return; string title = State(out var line, out float part); if (title == null && _shown <= 0) return; if (_go == null) Make();
            _shown = Mathf.MoveTowards(_shown, title != null && !Hidden ? 1 : 0, Time.deltaTime * 3f); _all.alpha = Mathf.SmoothStep(0, 1, _shown); if (title != null) { if (title != _t) _title.text = _t = title; if (line != _l) _line.text = _l = line; } _part = Mathf.MoveTowards(_part, part, Time.deltaTime * (part < _part ? 2.5f : 1.2f)); _bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_part), 1);
        }
        static bool Hidden => Build.BuildMode.Active || Player.FirstPersonController.PointerMode;
        /// <summary>The ring over the sea, after the camera has moved.</summary>
        public static void Late()
        {
            if (Off || _go == null) return; var g = Ship.ManGun; var cam = Camera.main; bool on = g != null && g.stage == 3 && ShipGuns.Shot(g.shot).ball && cam != null && !Hidden && g.open > 0.9f;
            if (on && Time.time > _calc) { _calc = Time.time + 0.1f; bool was = _falls; _falls = Falls(Ship.ManShip, g, out _fall); if (!was) _fallShown = _fall; float d = Vector3.Distance(_fall, Ship.ManShip.transform.position); _far.text = Units.Text($"{Mathf.Round(d / 5) * 5:0} m"); }
            if (!on) _falls = false; var sp = Vector3.zero; if (on && _falls) { _fallShown = Vector3.Lerp(_fallShown, _fall, 1 - Mathf.Exp(-5f * Time.deltaTime)); sp = cam.WorldToScreenPoint(_fallShown); on = sp.z > 0; } _ringGroup.alpha = Mathf.MoveTowards(_ringGroup.alpha, on && _falls ? 0.8f : 0, Time.deltaTime * 2f);
            if (_ringGroup.alpha > 0 && sp.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, sp, null, out var l)) _ring.anchoredPosition = l;
        }

        static void Make()
        {
            _go = new GameObject("Cannon panel", typeof(RectTransform)); Object.DontDestroyOnLoad(_go); var c = _go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 40; var sc = _go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f; _canvas = (RectTransform)_go.transform;
            var back = Look.Panel(_go.transform, "Panel", Look.Plate, true); var rt = (RectTransform)back.transform.parent; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0); rt.sizeDelta = new Vector2(560, 104); rt.anchoredPosition = new Vector2(0, 150); _all = rt.gameObject.AddComponent<CanvasGroup>(); _all.blocksRaycasts = false;
            _title = Look.Words(rt, "Title", 27, Look.Bright); Place(_title.rectTransform, 0.52f, 0.95f); _line = Look.Words(rt, "Line", 22, Look.Ink); Place(_line.rectTransform, 0.22f, 0.56f);
            var tray = Look.Panel(rt, "Tray", Look.Deep); var tr = tray.rectTransform; tr.anchorMin = new Vector2(0.06f, 0.10f); tr.anchorMax = new Vector2(0.94f, 0.20f); tr.offsetMin = tr.offsetMax = Vector2.zero; _bar = Look.Panel(tr, "Bar", Look.Edge); var br = _bar.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = new Vector2(0, 1); br.offsetMin = br.offsetMax = Vector2.zero;
            var ring = new GameObject("Fall", typeof(RectTransform)); ring.transform.SetParent(_go.transform, false); _ring = (RectTransform)ring.transform; _ring.sizeDelta = new Vector2(46, 46); _ringGroup = ring.AddComponent<CanvasGroup>(); _ringGroup.blocksRaycasts = false; _ringGroup.alpha = 0; var im = ring.AddComponent<Image>(); im.sprite = Ring(); im.color = Look.Ink; im.raycastTarget = false;
            _far = Look.Words(_ring, "Far", 20, Look.Bright); var fr = _far.rectTransform; fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0); fr.sizeDelta = new Vector2(200, 28); fr.anchoredPosition = new Vector2(0, -18); Look.Back(_far, 10, 4);
        }
        static void Place(RectTransform r, float lo, float hi) { r.anchorMin = new Vector2(0.03f, lo); r.anchorMax = new Vector2(0.97f, hi); r.offsetMin = r.offsetMax = Vector2.zero; }
        static Sprite Ring()
        {
            const int N = 96; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[N * N]; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float r = new Vector2(x - N / 2f + 0.5f, y - N / 2f + 0.5f).magnitude / (N / 2f), a = Mathf.Max(Mathf.Clamp01(1 - Mathf.Abs(r - 0.82f) * 13f), Mathf.Clamp01((0.11f - r) * 20f)), dark = Mathf.Clamp01(1 - Mathf.Abs(r - 0.82f) * 6.5f) * 0.45f; float al = Mathf.Max(a, dark); byte v = (byte)(255 * (al <= 0 ? 0 : a / al)); px[y * N + x] = new Color32(v, v, v, (byte)(al * 255)); }
            t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }
    }
}
