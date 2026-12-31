using System.Collections.Generic;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Wear
{
    /// <summary>What one gets in Undertow and wears where everybody sees it: the tails they sell, the red caps that hang in the Bell. Who has one on is
    /// told like all things to wear (WearHub); here everybody's body gets it, in every game.</summary>
    public static class SeaWear
    {
        static float _next;
        /// <summary>Every frame, from WearHub.</summary>
        public static void Tick(Transform hud)
        {
            Bubbles(hud); if (NetGame.Headless || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.25f; var net = NetGame.Instance; if (net == null) return;
            if (net.MyBody != null) { var me = Media.Radio.LocalPlayer(); Dress(net.MyBody, me != null ? me.Wearing.Where(w => w != null && w.kind != null).Select(w => w.kind.id) : null, me != null && me.RedCap); }
            foreach (var o in net.Others) if (o != null && o.body != null) { Wearables.Others.TryGetValue(o.id, out var x); Dress(o.body, x?.ids, x != null && x.ids.Contains(Wearables.RedCap)); }
        }
        static void Dress(AvatarBody body, IEnumerable<string> on, bool cap)
        {
            Tails.Look look = null; if (on != null) foreach (var id in on) look = Tails.Of(id) ?? look; var t = body.GetComponent<TailBody>(); if (t == null && look != null) t = body.gameObject.AddComponent<TailBody>(); if (t != null) t.Wear(look);
            var c = body.GetComponent<CapBody>(); if (c == null && cap) body.gameObject.AddComponent<CapBody>(); else if (c != null && !cap) Object.Destroy(c);
        }

        // ------------------------------------------------------------------ breath: a row of bubbles, one after the other goes

        static Image[] _bubbles; static float _shown;
        static void Bubbles(Transform hud)
        {
            if (NetGame.Headless || Application.isBatchMode && _bubbles == null && !Testing) return; var me = Media.Radio.LocalPlayer(); bool want = me != null && !me.aiDriven && (me.HoldingBreath || me.Air < 0.999f); _shown = Mathf.MoveTowards(_shown, want ? 1 : 0, Time.unscaledDeltaTime * 3f); if (_shown <= 0) { if (_bubbles != null && _bubbles[0].transform.parent.gameObject.activeSelf) _bubbles[0].transform.parent.gameObject.SetActive(false); return; }
            if (_bubbles == null || _bubbles[0] == null)
            {
                var g = new GameObject("Breath"); g.transform.SetParent(hud, false); var canvas = g.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 38; var scaler = g.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f; _bubbles = new Image[9];
                for (int i = 0; i < 9; i++) { var b = new GameObject("bubble", typeof(RectTransform)); b.transform.SetParent(g.transform, false); var im = b.AddComponent<Image>(); im.raycastTarget = false; im.sprite = Bubble; im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0.5f, 0); _bubbles[i] = im; }
            }
            var row = _bubbles[0].transform.parent.gameObject; if (!row.activeSelf) row.SetActive(true); float left = me != null ? me.Air * 9 : 9;
            for (int i = 0; i < 9; i++) { float full = Mathf.Clamp01(left - i), pop = full > 0 && full < 0.12f ? 1 + (0.12f - full) * 5 : 1; var im = _bubbles[i]; im.rectTransform.anchoredPosition = new Vector2((i - 4) * 34, 150 + Mathf.Sin(Time.unscaledTime * 1.7f + i * 0.8f) * 3f); im.rectTransform.sizeDelta = Vector2.one * (24 + (i % 3) * 3) * pop; im.color = new Color(1, 1, 1, _shown * (full <= 0 ? 0 : full < 0.12f ? full / 0.12f : 1)); }
        }
        public static bool Testing;
        static Sprite _bubble;
        /// <summary>A bubble: a thin bright skin, more so at the top left, and next to nothing inside.</summary>
        static Sprite Bubble
        {
            get
            {
                if (_bubble != null) return _bubble; const int n = 96; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "bubble", wrapMode = TextureWrapMode.Clamp }; var px = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1, r = Mathf.Sqrt(u * u + v * v), skin = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.075f, 2)), lit = 0.55f + 0.45f * Mathf.Clamp01((v - u) * 0.7f), spot = Mathf.Exp(-((u + 0.38f) * (u + 0.38f) + (v - 0.42f) * (v - 0.42f)) / 0.022f), a = Mathf.Clamp01(skin * lit + spot + (r < 0.86f ? 0.16f : 0)) * Mathf.Clamp01((0.99f - r) / 0.04f); px[y * n + x] = Color.Lerp(new Color(0.62f, 0.90f, 1f, a), new Color(1, 1, 1, a), Mathf.Clamp01(spot + skin * lit * 0.6f)); }
                t.SetPixels(px); t.Apply(true, true); return _bubble = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
            }
        }

        // ------------------------------------------------------------------ the caps

        static GameObject _cap; static bool _capLooked;
        /// <summary>A cap to look at only: its model with nothing else on it. Null while it is not there.</summary>
        public static GameObject CapModel(Transform under)
        {
            if (_cap == null) { if (_capLooked) return null; _capLooked = true; _cap = Resources.Load<GameObject>("Catalogue/" + Wearables.RedCap); if (_cap == null) return null; }
            var g = Object.Instantiate(_cap, under); g.name = "red cap"; foreach (var c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c); foreach (var r in g.GetComponentsInChildren<Rigidbody>()) Object.Destroy(r); foreach (var b in g.GetComponentsInChildren<MonoBehaviour>()) Object.Destroy(b); return g;
        }
    }

    /// <summary>On a head: one of the red caps from the Bell, a little to one side.</summary>
    [DefaultExecutionOrder(11300)]
    public sealed class CapBody : MonoBehaviour
    {
        AvatarBody _body; Transform _cap; SkinnedMeshRenderer _like; Renderer[] _r; Vector3 _own; float _layerNext;
        void Start() { _body = GetComponent<AvatarBody>(); var g = SeaWear.CapModel(transform); if (g == null) return; _cap = g.transform; _r = g.GetComponentsInChildren<Renderer>(); _own = _cap.localScale; _like = GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => !r.name.StartsWith("_headless_") && r.sharedMesh != null).OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault(); }
        void OnDestroy() { if (_cap != null) Destroy(_cap.gameObject); }
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            if (_cap == null || _body == null || _body.HeadBone == null) return; if (_like != null) foreach (var r in _r) { if (r.enabled != _like.enabled) r.enabled = _like.enabled; if (r.forceRenderingOff != _like.forceRenderingOff) r.forceRenderingOff = _like.forceRenderingOff; }
            if (Time.unscaledTime > _layerNext) { _layerNext = Time.unscaledTime + 0.5f; int layer = AvatarBody.LayerOn(_body.HeadBone); foreach (var r in _r) r.gameObject.layer = layer; }
            float k = _body.HipHeight / 0.88f, size = transform.lossyScale.x, up = _body.CrownUp > 0 ? _body.CrownUp : 0.21f * k; var f = _body.HeadFrame; _cap.SetPositionAndRotation(_body.HeadBone.position + f * new Vector3(0.022f * k, up - 0.036f * k, -0.012f * k) * size, f * Quaternion.Euler(-9f, 14f, -8f)); _cap.localScale = _own * k;
        }
    }

    /// <summary>A hook in the Bell with a red cap on it: Use borrows it, Use again hangs it back.</summary>
    public sealed class CapHook : MonoBehaviour, IUsable, IWorded
    {
        GameObject _cap;
        /// <summary>Round the pillar in the middle of the Bell.</summary>
        public static void Hang(Transform bell)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 3; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var g = new GameObject("a red cap on its hook"); g.transform.SetParent(bell, false); g.transform.localPosition = way * 1.24f + Vector3.up * (1.42f + 0.06f * (i % 2)); g.transform.localRotation = Quaternion.LookRotation(way) * Quaternion.Euler(62, 0, 0);
                var box = g.AddComponent<BoxCollider>(); box.size = new Vector3(0.30f, 0.30f, 0.30f); box.isTrigger = false; g.AddComponent<CapHook>();
            }
        }
        void Start() { if (!NetGame.Headless) { _cap = SeaWear.CapModel(transform); if (_cap != null) { _cap.transform.localPosition = Vector3.zero; _cap.transform.localRotation = Quaternion.identity; } } }
        void Update() { using var tookHere = Hitches.Took("worn things"); if (_cap != null) { bool see = SeaTown.Up && Vector3.Distance(Fly.Drone.Eye, transform.position) < 60f; if (_cap.activeSelf != see) _cap.SetActive(see); } }
        public string Word(FirstPersonController me) => me == null ? null : me.RedCap ? "hang the red cap back" : "borrow a red cap";
        public void Use(FirstPersonController me) { if (me != null) me.Cap(!me.RedCap); }
    }
}
