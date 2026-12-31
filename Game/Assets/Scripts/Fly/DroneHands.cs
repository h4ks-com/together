using Together.Phone;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Fly
{
    /// <summary>The pilot's keys while the drone is up, and what is written over its picture when that fills the screen.</summary>
    public static class DroneHands
    {
        static bool _busy;

        /// <summary>Called by the player's own controller instead of walking. turning: the mouse turns the view just now.</summary>
        public static void Fly(Vector2 mouse, bool turning)
        {
            var d = Drone.Mine; if (d == null) return;
            float H(string id) => Controls.HeldFlying(id) ? 1f : 0f;
            d.Hands(new Vector2(H("right") - H("left"), H("forward") - H("back")), H("jump") - H("dive"), turning ? mouse : Vector2.zero, H("run") > 0);
            if (Controls.DownAlways("drone_view")) { Drone.Do("full", Drone.Full ? "0" : "1"); if (!Drone.Full) PhoneDevice.Local?.Raise(true); return; }
            if (Controls.DownAlways("use")) { Drone.Do("steer", "0"); UI.Toasts.Say("star", "The drone hovers where it is. The Drone app takes the sticks again.", "drone"); PhoneHub.Instance?.Changed(); return; }
            if (!Drone.Full) return;
            var kb = Keyboard.current; var m = Mouse.current; var hub = PhoneHub.Instance;
            if (m != null && m.leftButton.wasPressedThisFrame && hub != null) { if (hub.TakePhoto(false) != null) DroneHud.Flash(); }
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame && hub != null && !_busy) Film(hub);
            if (kb.fKey.wasPressedThisFrame) Say(Drone.Do("sport", d.Sport ? "0" : "1"));
            if (kb.hKey.wasPressedThisFrame) Say(Drone.Do("return", null));
            if (kb.gKey.wasPressedThisFrame) Say(Drone.Do("follow", null));
        }

        static void Say(string s) { if (s != null) UI.Toasts.Say("star", char.ToUpper(s[0]) + s.Substring(1) + ".", "drone"); PhoneHub.Instance?.Changed(); }

        static async void Film(PhoneHub hub)
        {
            if (!PhoneCamera.Recording) { hub.StartVideo(false); hub.Changed(); return; }
            _busy = true;
            try { var f = await hub.StopVideo(); Say(f != null ? "the film is in your Photos" : "the film didn't come out"); }
            finally { _busy = false; }
        }
    }

    /// <summary>Over the drone's picture: how high, how far, how fast, what it is doing, and the keys.</summary>
    public class DroneHud : MonoBehaviour
    {
        static DroneHud _i;
        Canvas _canvas; Together.UI.Look.Line _top, _keys, _rec; Image _flash;
        static float _flashAt = -9f;
        public static void Flash() => _flashAt = Time.unscaledTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin()
        {
            if (Net.NetGame.Headless) return;
            _i = new GameObject("Drone hud").AddComponent<DroneHud>();
            DontDestroyOnLoad(_i.gameObject);
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("flying things");
            bool on = Drone.Full;
            if (!on) { if (_canvas != null && _canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(false); return; }
            if (_canvas == null)
            {
                _canvas = new GameObject("Drone view").AddComponent<Canvas>();
                _canvas.transform.SetParent(transform, false);
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 40;
                var sc = _canvas.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
                // (each on a panel of the game's look, as big as its words: never bare writing over the picture)
                _top = new Together.UI.Look.Line(_canvas.transform, "Top", new Vector2(0.5f, 1f), new Vector2(0, -22), 28, 0, 1500f);
                _keys = new Together.UI.Look.Line(_canvas.transform, "Keys", new Vector2(0.5f, 0f), new Vector2(0, 22), 22, 0, 1700f);
                _rec = new Together.UI.Look.Line(_canvas.transform, "Film", new Vector2(1f, 1f), new Vector2(-30, -22), 28);
                _flash = new GameObject("Flash").AddComponent<Image>(); _flash.transform.SetParent(_canvas.transform, false); _flash.raycastTarget = false;
                _flash.rectTransform.anchorMin = Vector2.zero; _flash.rectTransform.anchorMax = Vector2.one; _flash.rectTransform.offsetMin = _flash.rectTransform.offsetMax = Vector2.zero;
            }
            if (!_canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(true);
            var d = Drone.Mine; var j = d.ToJson();
            string doing = d.State == Drone.Doing.Crashed ? "CRASHED" : d.State == Drone.Doing.Returning ? "COMING BACK" : d.State == Drone.Doing.Landing ? "LANDING" : d.State == Drone.Doing.Following ? "FOLLOWING " + (string.IsNullOrEmpty(d.Follows) ? "YOU" : d.Follows.ToUpperInvariant()) : d.Sport ? "SPORT" : "STEADY";
            _top.Say($"{doing}     {(float)j["height"]:0.0} m up     {(float)j["away"]:0} m away     {(float)j["speed"]:0.0} m/s");
            string K(string id) => Controls.Name(id);
            _keys.Say(d.Sport
                ? $"Mouse tips and rolls it   ·   {K("forward")} / {K("back")} more and less power   ·   {K("left")} / {K("right")} turn   ·   F steady\nClick photo   ·   R film   ·   H come back   ·   {K("drone_view")} back to the phone   ·   {K("use")} let go"
                : $"{K("forward")} {K("left")} {K("back")} {K("right")} fly   ·   {K("jump")} / {K("dive")} up and down   ·   {K("run")} faster   ·   mouse turns and tilts   ·   F sport mode\nClick photo   ·   R film   ·   G follow me   ·   H come back   ·   {K("drone_view")} back to the phone   ·   {K("use")} let go");
            if (PhoneCamera.Recording && Time.unscaledTime % 1.2f < 0.8f) _rec.Say("● REC", null, true); else _rec.Hide();
            _flash.color = Color.clear;      // (no white over the picture when a photo is taken: the click is heard)
        }
    }
}
