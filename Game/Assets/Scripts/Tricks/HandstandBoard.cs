using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Tricks
{
    /// <summary>
    /// The handstand competition (the wish: "like handstand competition"; whoever stays up longest wins, times shown to
    /// everyone). Every game watches everybody's handstands itself: a clock floats over each pair of feet while they are
    /// up, and when they come down the time is told. When two or more were up at once, it is a contest: when the last
    /// one is down, the times are told in order and the winner named.
    /// </summary>
    public class HandstandBoard : MonoBehaviour
    {
        class Go { public string name; public bool mine, up; public float began, seconds; public TextMesh clock; public Transform root; }
        static HandstandBoard _it;
        readonly Dictionary<string, Go> _go = new Dictionary<string, Go>();
        readonly List<(string name, float seconds, bool mine)> _round = new List<(string, float, bool)>();
        int _upNow; bool _contest;
        /// <summary>What was last told (for checking).</summary>
        public static string Last { get; private set; } = "";
        public static void Ensure() { if (_it == null) { _it = new GameObject("Handstand board").AddComponent<HandstandBoard>(); DontDestroyOnLoad(_it.gameObject); } }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("tricks");
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer(); if (me == null) return;
            See("me", net != null ? net.playerName : "You", true, me.HandUp, me.transform, me.BodyHeight * Mathf.Max(me.transform.lossyScale.y, 0.01f));
            if (net != null) foreach (var o in net.Others) if (o != null) See("p" + o.GetInstanceID(), o.playerName, false, o.trick == Toy.Handstand && o.trickA > 0.5f, o.transform, o.body != null ? o.body.EyeHeight * 1.1f : 1.6f);
            foreach (var k in _go.Keys.ToList()) if (_go[k].root == null) { if (_go[k].up) Down(_go[k]); if (_go[k].clock != null) Destroy(_go[k].clock.gameObject); _go.Remove(k); }
        }

        void See(string key, string name, bool mine, bool up, Transform root, float tall)
        {
            if (!_go.TryGetValue(key, out var g)) { if (!up) return; _go[key] = g = new Go(); }
            g.name = string.IsNullOrEmpty(name) ? "Someone" : name; g.mine = mine; g.root = root;
            if (up && !g.up) { g.up = true; g.began = Time.time; _upNow++; if (_upNow >= 2) _contest = true; }
            if (g.up) g.seconds = Time.time - g.began;
            if (!up && g.up) Down(g);
            Clock(g, tall);
        }

        void Down(Go g)
        {
            g.up = false; _upNow = Mathf.Max(0, _upNow - 1);
            _round.Add((g.name, g.seconds, g.mine));
            if (_upNow > 0) return;      // (others are still up: told when the last is down)
            string told;
            if (_contest && _round.Count >= 2)
            {
                var by = _round.OrderByDescending(r => r.seconds).ToList();
                told = "Handstand contest: " + string.Join(", ", by.Select(r => $"{(r.mine ? "you" : r.name)} {r.seconds:0.0} s")) + $". {(by[0].mine ? "You win" : by[0].name + " wins")}!";
            }
            else told = g.mine ? $"You stayed up on your hands for {g.seconds:0.0} seconds." : $"{g.name} stayed up on their hands for {g.seconds:0.0} seconds.";
            _round.Clear(); _contest = false; Last = told; Debug.Log("[Handstand] told: " + told);
            if (!NetGame.Headless && !Application.isBatchMode) UI.Toasts.Say("coin", told, "handstand-result");
        }

        void Clock(Go g, float tall)
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (!g.up) { if (g.clock != null && g.clock.gameObject.activeSelf && Time.time - g.began - g.seconds > 2.5f) g.clock.gameObject.SetActive(false); return; }
            var cam = Camera.main; if (cam == null || g.root == null) return;
            if (g.clock == null)
            {
                var go = new GameObject("Handstand clock"); go.transform.SetParent(transform, false);
                g.clock = go.AddComponent<TextMesh>(); var font = Resources.Load<Font>("Fredoka"); g.clock.font = font; g.clock.fontSize = 64; g.clock.anchor = TextAnchor.LowerCenter; g.clock.alignment = TextAlignment.Center;
                g.clock.color = Color.white; if (font != null) go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            if (!g.clock.gameObject.activeSelf) g.clock.gameObject.SetActive(true);
            float far = Vector3.Distance(cam.transform.position, g.root.position);
            g.clock.characterSize = Mathf.Clamp(far * 0.0035f, 0.006f, 0.12f);      // (readable from across the room and across the street)
            g.clock.text = $"{g.seconds:0.0} s";
            g.clock.transform.SetPositionAndRotation(g.root.position + Vector3.up * (tall + 0.12f + far * 0.01f), cam.transform.rotation);
        }
    }
}
