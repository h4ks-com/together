using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Wear
{
    /// <summary>
    /// What the things to wear do that is not in how their wearer moves: telling the other games what I have on (and a
    /// late joiner too), and from that: the fox ring's wearer not drawn, the lantern circlet's light on everybody who
    /// wears one, puffs of air where somebody blinks or jumps off nothing, the thunder torc's shout reaching whoever
    /// stands in front of it. And what only I see: the moon hood's light, the seer's monocle's shapes, the mermaid's
    /// pearl's clear water, the pathfinder's trail, and the small line about the chosen power.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public class WearHub : MonoBehaviour
    {
        public static WearHub One { get; private set; }
        /// <summary>The monocle shows somebody the fox ring hides (one finds the other out). Her call: see NOTES.</summary>
        public static bool SeerSeesUnseen = true;
        /// <summary>I was knocked over by this player's thunder.</summary>
        public static event System.Action<string> Struck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot() { if (One != null) return; var go = new GameObject("Wearables"); DontDestroyOnLoad(go); One = go.AddComponent<WearHub>(); }
        void Awake() { One = this; }

        NetGame _net; int _sentChanges = -1; float _sendAt; bool _sentAny;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static FirstPersonController Me => Media.Radio.LocalPlayer();
        static string V(Vector3 v) => string.Format(Inv, "{0:0.###},{1:0.###},{2:0.###}", v.x, v.y, v.z);
        static bool V(string s, out Vector3 v)
        {
            v = default; var p = (s ?? "").Split(','); if (p.Length != 3) return false;
            return float.TryParse(p[0], NumberStyles.Float, Inv, out v.x) && float.TryParse(p[1], NumberStyles.Float, Inv, out v.y) && float.TryParse(p[2], NumberStyles.Float, Inv, out v.z);
        }

        // ------------------------------------------------------------------ between the games

        void Hook()
        {
            var net = NetGame.Instance; if (net == _net) return;
            if (_net != null) { _net.EnvelopeReceived -= Got; _net.PlayerJoined -= Joined; _net.PlayerLeft -= Left; }
            _net = net; Wearables.Others.Clear(); _sentChanges = -1;
            if (net != null) { net.EnvelopeReceived += Got; net.PlayerJoined += Joined; net.PlayerLeft += Left; }
        }
        void Joined(byte id, string name) { _sendAt = Mathf.Min(_sendAt, Time.time + 1f); _sentChanges = -1; }
        void Left(byte id, string name) { Wearables.Others.Remove(id); Unhide(id); }

        void Tell()
        {
            var me = Me; if (_net == null || me == null || !_net.InRoom) return;
            bool changed = me.WearChanges != _sentChanges; if (!changed && Time.time < _sendAt) return;
            bool any = me.Wearing.Count > 0 || me.RedCap; if (!changed && !any && !_sentAny) return;      // (nothing on and nothing ever said: nothing to say)
            _sentChanges = me.WearChanges; _sendAt = Time.time + 4f; _sentAny = any || changed;
            _net.SendEnvelope(NetGame.Everyone, "wear", string.Join(",", me.Wearing.Where(w => w != null && w.placed != null && w.kind != null).Select(w => w.placed.key + "=" + w.kind.id).Concat(me.RedCap ? new[] { "cap=" + Wearables.RedCap } : new string[0])));
        }

        void Got(byte from, string kind, string header, byte[] data)
        {
            if (kind == null || !kind.StartsWith("wear") || _net == null || from == _net.MyId) return;
            if (kind == "wear")
            {
                if (!Wearables.Others.TryGetValue(from, out var o)) Wearables.Others[from] = o = new Wearables.Other();
                o.keys.Clear(); o.ids.Clear(); o.heard = Time.time;
                foreach (var part in (header ?? "").Split(','))
                {
                    int cut = part.LastIndexOf('='); if (cut <= 0) continue; string id = part.Substring(cut + 1);
                    if (Wearables.KindOf(id) == null) continue; o.keys.Add(part.Substring(0, cut)); o.ids.Add(id);
                }
                return;
            }
            var p = (header ?? "").Split('|');
            if (kind == "wearfx" && p.Length == 3 && V(p[1], out var a) && V(p[2], out var b)) Show(p[0], a, b);
            else if (kind == "wearthunder" && p.Length == 2 && V(p[0], out var at) && V(p[1], out var dir)) Thunder(from, at, dir.normalized, false);
        }

        /// <summary>Something to see and hear where a power was used: here, and in everybody's game.</summary>
        public static void Fx(string what, Vector3 a, Vector3 b)
        {
            Show(what, a, b);
            var net = NetGame.Instance; if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "wearfx", what + "|" + V(a) + "|" + V(b));
        }
        public static int FxShown { get; private set; }
        static void Show(string what, Vector3 a, Vector3 b)
        {
            FxShown++;
            switch (what)
            {
                case "blink":
                    AirRing.Puff(a, Vector3.up, new Color(0.55f, 0.85f, 1f), 0.9f, 0.4f); AirRing.Puff(b, Vector3.up, new Color(0.55f, 0.85f, 1f), 1.2f, 0.5f); AirRing.Puff(b, (b - a).sqrMagnitude > 0.01f ? b - a : Vector3.up, Color.white, 0.7f, 0.35f);
                    Games.Sounds.Play("pop", a, 0.35f, 1.5f, 18f); Games.Sounds.Play("pop", b, 0.45f, 1.2f, 18f); break;
                case "recall":
                    AirRing.Puff(a, Vector3.up, new Color(0.8f, 0.6f, 1f), 1.0f, 0.5f); AirRing.Puff(b, Vector3.up, new Color(0.8f, 0.6f, 1f), 1.4f, 0.6f); AirRing.Puff(b + Vector3.up * 0.5f, Vector3.up, new Color(1f, 0.85f, 0.5f), 0.8f, 0.6f);
                    Games.Sounds.Play("pop", a, 0.35f, 0.9f, 18f); Games.Sounds.Play("pop", b, 0.45f, 0.75f, 18f); break;
                case "mark": AirRing.Puff(a, Vector3.up, new Color(1f, 0.85f, 0.5f), 0.7f, 0.7f); Games.Sounds.Play("click", a, 0.3f, 1.3f, 8f); break;
                case "step": AirRing.Puff(a, Vector3.up, Color.white, 0.75f, 0.4f); Games.Sounds.Play("toss", a, 0.3f, 1.4f, 12f); break;
                case "pull": AirRing.Puff(a, b - a, new Color(1f, 0.45f, 0.4f), 0.4f, 0.35f); break;
            }
        }

        // ------------------------------------------------------------------ thunder torc

        /// <summary>Something solid stands between these two points (not people, not small loose things, not this one).</summary>
        public static bool Walled(Vector3 from, Vector3 to, Transform not)
        {
            var d = to - from; if (d.sqrMagnitude < 1e-4f) return false;
            foreach (var h in Physics.RaycastAll(from, d, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                var c = h.collider; if (c is CharacterController || not != null && c.transform.IsChildOf(not)) continue;
                if (c.GetComponentInParent<RemotePlayer>() != null || c.GetComponentInParent<Avatars.AvatarBody>() != null || c.GetComponentInParent<FirstPersonController>() != null) continue;
                var p = c.GetComponentInParent<Placed>(); if (p != null && !Hands.IsHeavy(p.Bounds)) continue;
                return true;
            }
            return false;
        }
        static bool InFront(Vector3 from, Vector3 dir, Vector3 mid, Transform who, out float d)
        {
            var to = mid - from; d = to.magnitude;
            return d <= Wearables.ThunderFar && (d < 0.4f || Vector3.Angle(dir, to) <= Wearables.ThunderHalfAngle) && !Walled(from, mid, who);
        }
        static Vector3 Blow(Vector3 from, Vector3 dir, Vector3 mid, float d)
        {
            var away = mid - from; away.y = 0; if (away.sqrMagnitude < 0.01f) away = new Vector3(dir.x, 0, dir.z); float u = Mathf.Clamp01(d / Wearables.ThunderFar);
            return away.normalized * Mathf.Lerp(9.5f, 4f, u) + Vector3.up * Mathf.Lerp(5f, 3f, u);
        }
        public static int ThunderHeard { get; private set; }

        /// <summary>The shout: seen and heard, and whoever stands in front of it in this game goes over. mine: I made it
        /// (the others are told; it doesn't knock me over).</summary>
        public static void Thunder(byte by, Vector3 from, Vector3 dir, bool mine)
        {
            ThunderHeard++; var net = NetGame.Instance;
            for (int i = 0; i < 4; i++) AirRing.Puff(from + dir * (0.6f + i * 1.9f), dir, new Color(0.75f, 0.85f, 1f), 0.9f + i * 1.25f, 0.45f + i * 0.08f);
            Games.Sounds.Play("boom", from, 0.85f, 0.8f, 45f);
            if (mine) { if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "wearthunder", V(from) + "|" + V(dir)); }
            else if (!Wearables.Banned)
            {
                var me = Me;
                if (me != null && InFront(from, dir, me.transform.position + Vector3.up * 0.9f * me.Size, me.transform, out float d))
                {
                    var v = Blow(from, dir, me.transform.position + Vector3.up * 0.9f * me.Size, d); string who = net != null ? net.NameOf(by) ?? "Somebody" : "Somebody";
                    if (me.Size > 1.5f) net?.MyBody?.Flinch(v);      // (a giant only sways)
                    else if (me.Hurl(v, $"was knocked over by {who}'s thunder")) { Debug.Log($"[Wear] knocked over by {who}'s thunder from {d:0.0} m"); Struck?.Invoke(who); }
                }
            }
            // the street's people stand in every game alike
            foreach (var person in Npc.Bodies)
            {
                var body = person.BodyNow;
                if (body == null) continue; var mid = body.transform.position + Vector3.up * 0.9f; if (!InFront(from, dir, mid, body.transform, out float d)) continue;
                var v = Vector3.ClampMagnitude(Blow(from, dir, mid, d), 8f);
                if (body.Flop(v, Vector3.Cross(Vector3.up, v).normalized * 5f)) { if (One != null) One.StartCoroutine(UpAgain(body)); } else body.Flinch(v);
                person.KnockedOver(by);
            }
        }
        static IEnumerator UpAgain(Avatars.AvatarBody body) { yield return new WaitForSeconds(3f); if (body != null) body.GetUp(); }

        // ------------------------------------------------------------------ fox ring: not drawn in anybody else's game

        class Fox { public readonly List<Renderer> off = new List<Renderer>(); public float scan, puff; public Vector3 last; public bool moving; }
        readonly Dictionary<byte, Fox> _fox = new Dictionary<byte, Fox>();
        static readonly List<Renderer> Found = new List<Renderer>();

        /// <summary>This other player has the fox ring on: I draw nothing of them.</summary>
        public bool Hidden(byte player) => !Wearables.Banned && Wearables.Others.TryGetValue(player, out var o) && o.ids.Contains(Wearables.Fox);
        /// <summary>For checking: nothing of this player is being drawn here.</summary>
        public bool Undrawn(byte player) => _fox.TryGetValue(player, out var f) && f.off.Count > 0 && f.off.TrueForAll(r => r == null || r.forceRenderingOff);

        void Unhide(byte id)
        {
            if (!_fox.TryGetValue(id, out var f)) return;
            foreach (var r in f.off) if (r != null) r.forceRenderingOff = false;
            _fox.Remove(id);
        }
        void Foxes(float dt)
        {
            if (_net == null) return;
            foreach (var o in _net.Others)
            {
                if (o == null) continue; bool hide = Hidden(o.id);
                if (!hide) { if (_fox.ContainsKey(o.id)) Unhide(o.id); continue; }
                if (!_fox.TryGetValue(o.id, out var f)) { _fox[o.id] = f = new Fox { last = o.transform.position }; }
                if (Time.time >= f.scan)      // (their look may have loaded since, or changed)
                {
                    f.scan = Time.time + 0.5f; o.GetComponentsInChildren(true, Found);
                    foreach (var r in Found) if (r != null && !r.forceRenderingOff) { r.forceRenderingOff = true; if (!f.off.Contains(r)) f.off.Add(r); }
                    Found.Clear();
                }
                // moving: a faint stir of air where they step
                var at = o.transform.position; float speed = dt > 0f ? (at - f.last).magnitude / dt : 0f; f.last = at; f.moving = speed > 0.5f && speed < 60f;
                if (f.moving && Time.time >= f.puff) { f.puff = Time.time + 0.42f; AirRing.Puff(at + Vector3.up * 0.06f * o.size, Vector3.up, new Color(0.8f, 0.9f, 1f), 0.3f * Mathf.Max(o.size, 0.3f), 0.4f); }
            }
            if (_fox.Count > 0) foreach (var id in _fox.Keys.ToList()) if (!_net.Others.Any(o => o != null && o.id == id)) Unhide(id);
        }

        // ------------------------------------------------------------------ lantern circlet: a light on everybody who wears one

        readonly Dictionary<int, Light> _lanterns = new Dictionary<int, Light>(); readonly HashSet<int> _lit = new HashSet<int>();
        /// <summary>For checking: a lantern burns on this player (-1: me).</summary>
        public bool LanternOn(int player) => _lanterns.TryGetValue(player, out var l) && l != null && l.enabled;

        void Lantern(int who, Vector3 head)
        {
            _lit.Add(who);
            if (!_lanterns.TryGetValue(who, out var l) || l == null)
            {
                var go = new GameObject("lantern circlet light"); go.transform.SetParent(transform, false);
                l = go.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.color = new Color(1f, 0.8f, 0.52f); l.range = Wearables.LanternFar; l.intensity = 2.6f;
                _lanterns[who] = l;
            }
            if (!l.enabled) l.enabled = true;
            l.transform.position = head; l.intensity = 2.6f + Mathf.Sin(Time.time * 0.7f + who * 3) * 0.08f;      // (a flame, not a bulb)
        }
        void Lanterns()
        {
            _lit.Clear(); var me = Me;
            if (me != null && me.Wears(Wearables.Circlet)) Lantern(-1, me.EyePoint + Vector3.up * 0.22f * me.Size);
            if (_net != null && !Wearables.Banned) foreach (var o in _net.Others) if (o != null && Wearables.Others.TryGetValue(o.id, out var w) && w.ids.Contains(Wearables.Circlet)) Lantern(o.id, o.HeadAnchor.position + Vector3.up * 0.22f * o.size);
            foreach (var kv in _lanterns) if (kv.Value != null && kv.Value.enabled && !_lit.Contains(kv.Key)) kv.Value.enabled = false;
        }

        // ------------------------------------------------------------------ moon hood: the dark is light, to my eyes only

        Light _moon, _near;
        /// <summary>For checking: how strongly the hood lights the dark for me now (0: not at all).</summary>
        public float MoonLight { get; private set; }

        void Moon()
        {
            var me = Me; bool on = me != null && me.Wears(Wearables.Hood);
            float dark = on ? Mathf.Max(0.15f, Mathf.Clamp01(Wearables.Darkness())) : 0f; MoonLight = dark;
            if (!on) { if (_moon != null && _moon.enabled) _moon.enabled = _near.enabled = false; return; }
            if (_moon == null)
            {
                Light Make(string n, float range) { var go = new GameObject(n); go.transform.SetParent(transform, false); var l = go.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.color = new Color(0.62f, 0.8f, 1f); l.range = range; return l; }
                _moon = Make("moon hood light", 140f); _near = Make("moon hood light, near", 16f);
            }
            _moon.enabled = _near.enabled = true;
            var cam = Camera.main; var eye = cam != null ? cam.transform.position : me.EyePoint; var back = cam != null ? -cam.transform.forward : -me.transform.forward; back.y = 0;
            // one high over my shoulder (far things as bright as near ones, more or less; walls and roofs don't stop it), one at my eyes
            _moon.transform.position = eye + Vector3.up * 24f + back.normalized * 7f; _moon.intensity = 430f * dark;
            _near.transform.position = eye + Vector3.up * 0.1f; _near.intensity = 1.1f * dark;
        }

        // ------------------------------------------------------------------ seer's monocle: people and animals as glowing shapes

        struct Seen { public Vector3 at; public float tall; public bool animal; }
        readonly List<Seen> _seen = new List<Seen>(); readonly List<Image> _marks = new List<Image>(); RectTransform _seerCanvas;
        /// <summary>For checking: how many people and animals the monocle shows me now.</summary>
        public int SeerCount => _seen.Count;
        public int SeerPeople { get; private set; }

        void Seer()
        {
            _seen.Clear(); SeerPeople = 0; var me = Me; bool on = me != null && me.Wears(Wearables.Monocle);
            if (on)
            {
                var eye = me.EyePoint; float far = Wearables.SeerFar;
                void Add(Vector3 at, float tall, bool animal) { if ((at - eye).sqrMagnitude <= far * far && _seen.Count < 60) { _seen.Add(new Seen { at = at, tall = tall, animal = animal }); if (!animal) SeerPeople++; } }
                if (_net != null) foreach (var o in _net.Others) if (o != null && (SeerSeesUnseen || !Hidden(o.id))) Add(o.transform.position + Vector3.up * 0.85f * o.size, 1.7f * o.size, false);
                foreach (var person in Npc.Bodies) Add(person.transform.position + Vector3.up * 0.85f * person.who.size, 1.7f * person.who.size, false);
                foreach (var c in Animals.Creature.All) if (c != null && c.isActiveAndEnabled) { float r = c.Round; Add(c.transform.position + Vector3.up * r, Mathf.Max(0.35f, r * 2.4f), true); }
            }
            if (NetGame.Headless) return;
            var cam = Camera.main; int used = 0;
            if (on && cam != null && _seen.Count > 0)
            {
                if (_seerCanvas == null)
                {
                    var go = new GameObject("Seer's monocle", typeof(RectTransform)); go.transform.SetParent(transform, false);
                    var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5; _seerCanvas = (RectTransform)go.transform;
                }
                float k = Screen.height / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)), pulse = 0.62f + 0.14f * Mathf.Sin(Time.time * 3.1f);
                foreach (var s in _seen)
                {
                    var sp = cam.WorldToScreenPoint(s.at); if (sp.z < 0.3f) continue;
                    if (used >= _marks.Count)
                    {
                        var go = new GameObject("shape", typeof(RectTransform)); go.transform.SetParent(_seerCanvas, false);
                        var im = go.AddComponent<Image>(); im.raycastTarget = false; im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero; im.rectTransform.pivot = new Vector2(0.5f, 0.5f); _marks.Add(im);
                    }
                    var m = _marks[used++]; if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
                    m.sprite = UI.ToastArt.Get(s.animal ? "disc" : "person");
                    float px = Mathf.Clamp(s.tall * k / sp.z * 1.15f, 9f, Screen.height * 0.8f);
                    m.rectTransform.sizeDelta = new Vector2(px, px); m.rectTransform.anchoredPosition = new Vector2(sp.x, sp.y);
                    float fade = Mathf.Clamp01((Wearables.SeerFar - sp.z) / 8f);
                    m.color = s.animal ? new Color(0.45f, 1f, 0.82f, pulse * 0.8f * fade) : new Color(1f, 0.82f, 0.38f, pulse * fade);
                }
            }
            for (int i = used; i < _marks.Count; i++) if (_marks[i].gameObject.activeSelf) _marks[i].gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ mermaid's pearl: clear water to my eyes

        Renderer _sheet; float _sheetLook; bool _clear;
        /// <summary>For checking: the water is clear to my eyes now.</summary>
        public bool ClearWater { get; private set; }

        void Pearl()
        {
            var me = Me; bool want = me != null && me.Wears(Wearables.Pearl); ClearWater = want;
            if (_sheet == null)
            {
                if (!want && !_clear || Time.time < _sheetLook || NetGame.Headless) return;
                _sheetLook = Time.time + 1f; var go = GameObject.Find("Under water"); _sheet = go != null ? go.GetComponent<Renderer>() : null; if (_sheet == null) return;
                _clear = !want;      // (so it is set just below)
            }
            if (want == _clear || _sheet.sharedMaterial == null) return;
            _clear = want; _sheet.sharedMaterial.SetFloat("_Thick", want ? 0.022f : 0.12f);
        }

        // ------------------------------------------------------------------ pathfinder's compass: a trail on the ground

        Mesh _trail; MeshRenderer _trailR; float _trailAt, _beacon; Vector3 _trailFrom; readonly List<Vector3> _pts = new List<Vector3>();
        /// <summary>For checking: how many points the trail on the ground has now, and where it ends.</summary>
        public int TrailPoints => _pts.Count;
        public Vector3 TrailEnd => _pts.Count > 0 ? _pts[_pts.Count - 1] : Vector3.zero;

        void Trail()
        {
            var me = Me; var to = me != null && me.Wears(Wearables.Compass) ? me.TrailTo : null;
            if (!to.HasValue) { _pts.Clear(); if (_trailR != null && _trailR.enabled) _trailR.enabled = false; return; }
            var from = me.transform.position;
            if (Time.time >= _trailAt || (from - _trailFrom).sqrMagnitude > 0.36f)
            {
                _trailAt = Time.time + 0.3f; _trailFrom = from; _pts.Clear();
                var flat = to.Value - from; flat.y = 0; float all = flat.magnitude, len = Mathf.Min(all, 48f); var dir = all > 0.01f ? flat / all : Vector3.forward;
                float y = from.y; const float step = 1.1f;
                for (float d = 0.7f; d <= len; d += step)
                {
                    var p = from + dir * d;
                    // down from a little above the last point: under a roof it stays on the floor, on a slope it follows the ground
                    if (Physics.Raycast(new Vector3(p.x, y + 2.2f, p.z), Vector3.down, out var g, 14f, ~0, QueryTriggerInteraction.Ignore)) y = g.point.y;
                    if (World.Water.Over(new Vector3(p.x, y, p.z), out float top, out _) && top > y) y = top;      // (over water it lies on the water)
                    _pts.Add(new Vector3(p.x, y + 0.07f, p.z));
                }
                if (!NetGame.Headless) Ribbon(all <= len + 0.01f);
            }
            if (_trailR != null && !_trailR.enabled && !NetGame.Headless && _pts.Count > 1) _trailR.enabled = true;
            if (Time.time >= _beacon && (to.Value - from).magnitude < 60f) { _beacon = Time.time + 1.6f; AirRing.Puff(to.Value + Vector3.up * 0.15f, Vector3.up, new Color(1f, 0.8f, 0.3f), 1.3f, 1.2f); }
        }
        void Ribbon(bool whole)
        {
            if (_trail == null)
            {
                var go = new GameObject("pathfinder's trail"); go.transform.SetParent(transform, false); _trail = new Mesh { name = "trail" }; _trail.MarkDynamic(); go.AddComponent<MeshFilter>().sharedMesh = _trail;
                _trailR = go.AddComponent<MeshRenderer>(); _trailR.sharedMaterial = Streak.Mat; _trailR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _trailR.receiveShadows = false;
            }
            _trail.Clear(); int n = _pts.Count; if (n < 2) { _trailR.enabled = false; return; }
            // dashes, so it reads as a way to go and not as a line painted on the road: each stretch between two points is its own piece
            var v = new Vector3[n * 4]; var nm = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var off = new Vector2[n * 4]; var c = new Color[n * 4]; var t = new int[n * 6];
            var gold = new Color(1f, 0.8f, 0.3f).linear; var lo = _pts[0]; var hi = _pts[0]; const float w = 0.07f;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 a = _pts[i], b = _pts[i + 1], along = (b - a).normalized; b = a + (b - a) * 0.62f; lo = Vector3.Min(lo, a); hi = Vector3.Max(hi, b);
                float u = (float)i / (n - 1), alpha = 0.85f * Mathf.Clamp01(i / 2f + 0.35f) * (whole ? 1f : Mathf.Clamp01((1f - u) * 4f));
                var col = gold; col.a = alpha;
                for (int s = 0; s < 4; s++) { int k = i * 4 + s; bool far = s >= 2, right = (s & 1) == 1; v[k] = far ? b : a; nm[k] = along; uv[k] = new Vector2(right ? 1 : 0, far ? 1 : 0); off[k] = new Vector2(right ? w : -w, 0); c[k] = col; }
                int q = i * 6, o = i * 4; t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + 2; t[q + 3] = o + 2; t[q + 4] = o + 1; t[q + 5] = o + 3;
            }
            _trail.vertices = v; _trail.normals = nm; _trail.uv = uv; _trail.uv2 = off; _trail.colors = c; _trail.triangles = t;
            _trail.bounds = new Bounds((lo + hi) * 0.5f, hi - lo + Vector3.one * 2f); _trailR.enabled = true;
        }

        // ------------------------------------------------------------------ the small line about the chosen power

        UI.Look.Line _line; float _lineAt; string _lineText; bool _lineWarn;
        void PowerLine()
        {
            if (NetGame.Headless) return;
            var me = Me;
            if (Time.unscaledTime >= _lineAt)      // (four times a second is often enough for words that count seconds)
            {
                _lineAt = Time.unscaledTime + 0.25f; _lineText = me != null && !me.aiDriven && !BuildMode.Active && !Drone.Full ? me.PowerLine() : null;
                _lineWarn = _lineText != null && (me.PowerRest(me.Power) > 0f || Wearables.Banned);
            }
            string text = _lineText;
            if (text == null) { if (_line != null) _line.Hide(); return; }
            if (_line == null)
            {
                var canvasGo = new GameObject("Wearables HUD"); canvasGo.transform.SetParent(transform, false);
                var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 39;
                var scaler = canvasGo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
                _line = new UI.Look.Line(canvasGo.transform, "Power", new Vector2(1f, 0f), new Vector2(-26, 26), 19, 0, 560f);
            }
            _line.Say(text, null, _lineWarn, 0.92f);
        }

        // ------------------------------------------------------------------

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            Hook(); float dt = Time.deltaTime;
            Tell(); Foxes(dt); Lanterns(); Moon(); Seer(); Pearl(); Trail(); PowerLine(); SeaWear.Tick(transform);
        }
        void OnDestroy()
        {
            foreach (var id in _fox.Keys.ToList()) Unhide(id);
            if (_sheet != null && _clear && _sheet.sharedMaterial != null) _sheet.sharedMaterial.SetFloat("_Thick", 0.12f);
            if (_net != null) { _net.EnvelopeReceived -= Got; _net.PlayerJoined -= Joined; _net.PlayerLeft -= Left; }
            if (One == this) One = null;
        }
    }
}
