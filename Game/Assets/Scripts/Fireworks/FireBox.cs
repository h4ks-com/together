using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Games;
using Together.Net;
using Together.Player;
using Together.UI;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>A thing with a second thing to do besides Use: the shoot button does it while I point at it with free hands (Reticle shows the word).</summary>
    public interface ISecond { string Second(FirstPersonController me); void DoSecond(FirstPersonController me); }

    /// <summary>
    /// A box of fireworks that stands somewhere in the world (the box, the crate with its rack, a single tube, the wheel on its post, the fountain).
    /// Use opens the studio on it; the shoot button lights it, whoever does it: it plays the show it was last in. Its fuse burns down before a show
    /// begins, its lid lies beside it as long as it lasts, and its tubes glow softly while something leaves them.
    /// </summary>
    public sealed class FireBox : MonoBehaviour, IUsable, IWorded, ISecond
    {
        public static readonly List<FireBox> All = new List<FireBox>();
        public static FireBox ByKey(string key) => !string.IsNullOrEmpty(key) && Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<FireBox>() : null;
        /// <summary>The nearest to a place, within so many metres.</summary>
        public static FireBox Near(Vector3 at, float reach) { FireBox r = null; float best = reach * reach; foreach (var b in All) { if (b == null || !b.gameObject.activeInHierarchy) continue; float d = (b.Position - at).sqrMagnitude; if (d < best) { best = d; r = b; } } return r; }

        public static readonly Dictionary<string, string> Names = new Dictionary<string, string> { ["fireworks_box"] = "box of fireworks", ["fireworks_crate"] = "crate of fireworks", ["fireworks_tube"] = "firework", ["fireworks_wheel"] = "fire wheel", ["fireworks_fountain"] = "fountain" };

        public string Id { get; private set; }
        Placed _placed; public Placed Placed => _placed != null ? _placed : _placed = GetComponent<Placed>();
        public string Key => Placed != null ? Placed.key : "";
        public string Called => Names.TryGetValue(Id ?? "", out var n) ? n : "box of fireworks";
        /// <summary>Where its fireworks come out, now; and in so many seconds, when it stands on something that sails.</summary>
        public Vector3 Position => _mouth != null ? _mouth.position : transform.position + Vector3.up * 0.3f;
        public Vector3 PositionAt(float ahead) => Position + _way * Mathf.Clamp(ahead, 0f, 8f);
        public float Yaw => transform.eulerAngles.y;

        // ------------------------------------------------------------------ its parts

        Transform _mouth, _lid, _wheel; Vector3 _lid0, _lid1; Quaternion _lidQ0, _lidQ1, _wheelQ0; Vector3 _axis; readonly List<GameObject> _fuse = new List<GameObject>(); readonly List<Transform> _along = new List<Transform>(); readonly List<(Renderer r, int i)> _hot = new List<(Renderer, int)>(); Light _light; MaterialPropertyBlock _block;

        public void Init(string id)
        {
            Id = id; var all = GetComponentsInChildren<Transform>(true); Transform Of(string end) { foreach (var t in all) if (t.name.EndsWith("__" + end)) return t; return null; }
            _mouth = Of("at_mouth"); _lid = Of("lid"); var beside = Of("at_lid"); _wheel = Of("wheel");
            if (_lid != null && beside != null) { _lid0 = _lid.localPosition; _lidQ0 = _lid.localRotation; _lid1 = _lid.parent.InverseTransformPoint(beside.position); _lidQ1 = Quaternion.Inverse(_lid.parent.rotation) * Quaternion.AngleAxis(-14f, transform.up) * _lid.rotation; } else _lid = null;
            if (_wheel != null) { var h = Of("at_hub"); var x = Of("at_axle"); _wheelQ0 = _wheel.localRotation; _axis = h != null && x != null ? _wheel.InverseTransformDirection(x.position - h.position).normalized : _wheel.InverseTransformDirection(transform.forward); }
            for (int i = 0; i < 16; i++) { var f = Of("fuse" + i); if (f != null) _fuse.Add(f.gameObject); var m = Of("at_fuse" + i); if (m != null) _along.Add(m); }
            foreach (var r in GetComponentsInChildren<Renderer>(true)) { var m = r.sharedMaterials; for (int i = 0; i < m.Length; i++) if (m[i] != null && m[i].name.StartsWith("paint_fw_mouth")) _hot.Add((r, i)); }
            if (_was == Vector3.zero) _was = Position;
        }

        void Awake() { All.Add(this); Display.Changed += OnShow; }
        void Start() { OnShow(); }
        void OnDestroy() { All.Remove(this); Display.Changed -= OnShow; }

        // ------------------------------------------------------------------ the show it is in

        Show _mine; int _nr = -1; readonly List<float> _leaves = new List<float>(); int _nextLeaf;
        /// <summary>The show it was last in, with its pictures (somebody else's show too: whoever lights the box again can).</summary>
        Show _last; Dictionary<string, Stars> _lastPics; bool _lastOwn;
        static string Pref(string key) => "tg.fireworks.box." + key;

        /// <summary>Which of the running show's boxes this is, or -1.</summary>
        int In(Show s)
        {
            if (s == null) return -1; string k = Key; for (int i = 0; i < s.boxes.Count; i++) if (!string.IsNullOrEmpty(k) && s.boxes[i].key == k) return i;
            // (a show made for another place, started here)
            var at = Display.Boxes; for (int i = 0; i < at.Count; i++) if ((at[i] - Position).sqrMagnitude < 0.6f * 0.6f) return i; return -1;
        }

        void OnShow()
        {
            _nr = In(Display.Playing); _mine = _nr >= 0 ? Display.Playing : null; _leaves.Clear(); _nextLeaf = 0; _hiss = false; if (_mine == null) return; enabled = true;
            foreach (var i in _mine.items) if (Mathf.Clamp(i.box, 0, Display.Boxes.Count - 1) == _nr && !i.glide) for (int j = 0; j < Mathf.Clamp(i.count, 1, 60); j++) _leaves.Add(i.at + j * Mathf.Max(0.15f, i.gap)); _leaves.Sort();
            _last = _mine; _lastPics = Display.Pictures; var net = NetGame.Instance; _lastOwn = net == null || !net.InRoom || Display.By == net.MyId; if (_lastOwn && !string.IsNullOrEmpty(Key) && Library.ShowOf(_mine.id) != null) PlayerPrefs.SetString(Pref(Key), _mine.id);
        }

        /// <summary>What lighting it plays: the show it was last in, the newest of mine that names it, one of the ready ones, or a small one of its own.</summary>
        Show ShowFor(out Dictionary<string, Stars> pics)
        {
            pics = null; if (_last != null && !_lastOwn) { pics = _lastPics; return _last; }      // (one of mine is looked up below: another may have been made for it since)
            string k = Key; var kept = Library.ShowOf(PlayerPrefs.GetString(Pref(k), "")); if (kept != null && kept.items.Count > 0) return kept;
            var named = Library.Shows.Where(s => s.items.Count > 0 && s.boxes.Any(b => b.key == k)).OrderByDescending(s => s.made).FirstOrDefault(); if (named != null) return named;
            if (Id == "fireworks_box" || Id == "fireworks_crate") { var ready = FireThings.Ready.Where(s => s.midnight < 0 && s.id != "ready-test").ToList(); if (ready.Count > 0) return ready[Math.Abs(k.Aggregate(7, (a, c) => a * 31 + c) % ready.Count)]; }      // (not the one that counts down to midnight, nor the long one that shows one of each)
            return Small(Id);
        }

        /// <summary>A small show of one kind of thing: what a tube, a wheel and a fountain do by themselves (and a box, should there be no ready show).</summary>
        static Show Small(string id)
        {
            string One(params string[] of) => of.FirstOrDefault(x => Kinds.All.Any(k => k.id == x)) ?? "peony"; var s = new Show { id = "small_" + id, name = "A little one", night = false }; s.boxes[0].name = "Box 1"; void Put(float at, string kind, int count = 1, float gap = 2.5f, float size = 1f, float height = 1f) => s.items.Add(new Item { at = at, kind = kind, count = count, gap = gap, size = size, height = height });
            if (id == "fireworks_wheel") { s.name = "The wheel"; Put(0, One("wheel", "fountain")); }
            else if (id == "fireworks_fountain") { s.name = "The fountain"; Put(0, One("fountain", "willow")); }
            else if (id == "fireworks_tube") { s.name = "One firework"; Put(0, One(new[] { "peony", "chrysanthemum", "willow", "dahlia", "heart" }[UnityEngine.Random.Range(0, 5)]), 1, 1f, 0.8f, 0.8f); }
            else { s.name = "Midnight Garden"; s.night = true; Put(0, "peony", 3, 2.6f, 0.8f, 0.8f); Put(9, One("chrysanthemum"), 3, 2.8f, 0.9f, 0.9f); Put(19, One("willow"), 2, 3.4f); Put(29, One("peony"), 4, 1.8f, 1f, 1.05f); Put(37, One("willow"), 1, 1f, 1.3f, 1.1f); }
            return s;
        }

        // ------------------------------------------------------------------ using it

        /// <summary>The one the studio was last opened on: its lid comes off meanwhile.</summary>
        static FireBox _opened;
        public string Word(FirstPersonController me) => "make a show";
        public void Use(FirstPersonController by) { if (by == null || by.aiDriven || Placed == null) return; _opened = this; enabled = true; Studio.Open(Placed, char.ToUpper(Called[0]) + Called.Substring(1)); }

        static float _sure = -10; static bool Sure => Time.unscaledTime - _sure < 4f;
        public string Second(FirstPersonController me)
        {
            if (Display.Playing == null) return "light it"; if (_nr < 0 || !FireThings.MayStop(FireThings.MyId)) return null; return Sure ? "yes, end the show" : "end the show";
        }
        public void DoSecond(FirstPersonController me)
        {
            if (Display.Playing != null)
            {
                if (_nr < 0 || !FireThings.MayStop(FireThings.MyId)) { GamesHub.Hint($"\"{Display.Playing.name}\" is on now. Light this one after it.", 3f); return; }
                if (!Sure) { _sure = Time.unscaledTime; GamesHub.Hint($"{Controls.Name("fire")} again ends the show for everybody.", 3f); return; }
                _sure = -10; Display.Halt(); return;
            }
            string no = Light(); if (no != null) GamesHub.Hint(no, 5f);
        }

        /// <summary>Lights it (what: another show than its own). What is in the way, in plain words, or null when the fuse burns.</summary>
        public string Light(Show what = null)
        {
            if (Display.Playing != null) return $"\"{Display.Playing.name}\" is on now. Light this one after it."; if (!Open(out var no)) return no;
            Dictionary<string, Stars> pics = null; var s = what ?? ShowFor(out pics); if (s == null || s.items.Count == 0) return "There is nothing in its show yet. Press " + Controls.Name("use") + " to put something in.";
            // a show whose boxes stand elsewhere, or nowhere yet, begins at this one
            if (!s.boxes.Any(b => b.key == Key)) { string id = s.id; bool any = s.boxes.Any(b => ByKey(b.key) != null); if (!any) { s = s.Copy(); s.id = id; if (s.boxes.Count == 0) s.boxes.Add(new BoxOf()); s.boxes[0].key = Key; } }
            return Display.Go(s, Position, Yaw, 0, pics) ? null : "It would not light. Try once more.";
        }

        /// <summary>Is there nothing but sky above it?</summary>
        public bool Open(out string no) => FireThings.OpenSky(Position + Vector3.up * 0.05f, transform, Together.Ships.ShipRooms.Aboard(Placed), Called, out no);

        // ------------------------------------------------------------------ every frame, while there is something to do

        const float Burns = 8f;
        float _a, _glow, _turn, _spin, _ember; Vector3 _was, _way; bool _hiss, _whole = true;

        void Update()
        {
            if (Id == null) return; float dt = Mathf.Min(Time.deltaTime, 0.1f), t = _mine != null ? Display.Into : float.MaxValue;
            // how it is carried along
            if (_mine != null && dt > 0.0001f) { var p = Position; var v = (p - _was) / dt; _was = p; if (v.sqrMagnitude > 40f * 40f) v = Vector3.zero; _way = Vector3.Lerp(_way, v, 1 - Mathf.Exp(-1.2f * dt)); } else { _was = Position; _way = Vector3.zero; }
            // the lid
            bool open = _mine != null && t > -Burns - 2.4f || _opened == this && Studio.IsOpen; _a = Mathf.MoveTowards(_a, open ? 1 : 0, dt / 1.1f);
            if (_lid != null) { float k = Sparks.Smooth(0, 1, _a), up = Mathf.Sin(k * Mathf.PI) * 0.3f; _lid.localPosition = Vector3.Lerp(_lid0, _lid1, k) + _lid.parent.InverseTransformVector(Vector3.up * up); _lid.localRotation = Quaternion.Slerp(_lidQ0, _lidQ1, k) * Quaternion.AngleAxis(Mathf.Sin(k * Mathf.PI) * 16f, Vector3.right); }
            // the fuse, from its free end into the box
            float part = _mine == null ? 0f : Mathf.Clamp01((t + Burns) / Burns); if (_mine == null) { if (!_whole && _a <= 0f) { foreach (var f in _fuse) f.SetActive(true); _whole = true; } }
            else if (part > 0 && _fuse.Count > 0) { _whole = false; for (int i = 0; i < _fuse.Count; i++) { bool left = part * _fuse.Count < i + 0.8f; if (_fuse[i].activeSelf != left) _fuse[i].SetActive(left); } if (!_hiss && part < 0.5f) { _hiss = true; FireSounds.Play(new Noise { what = "fuse", at = Position, loud = 0.35f }); } }
            _ember = Mathf.MoveTowards(_ember, part > 0f && part < 0.9f ? 1 : 0, dt / 0.8f);
            // what leaves it, a little before and after: the tubes come up and go down again slowly, and stay up while things go quickly one after the other
            float want = 0; if (_mine != null && _leaves.Count > 0) { while (_nextLeaf < _leaves.Count && _leaves[_nextLeaf] + 1.7f < t) _nextLeaf++; if (_nextLeaf < _leaves.Count && _leaves[_nextLeaf] - 1.0f < t) want = 1; }
            float before = _glow; _glow = Mathf.MoveTowards(_glow, want, dt / (want > _glow ? 1.2f : 2.6f)); if (_glow != before) Glow(Sparks.Smooth(0, 1, _glow));
            // the wheel goes round slowly, and comes to rest
            if (_wheel != null) { bool on = _mine != null && t > -0.5f && t < _mine.Length - 1.5f && _leaves.Count > 0 && t > _leaves[0] - 0.5f; _spin = Mathf.MoveTowards(_spin, on ? 130f : 0f, dt * 34f); if (_spin > 0) { _turn = Mathf.Repeat(_turn + _spin * dt, 360f); _wheel.localRotation = _wheelQ0 * Quaternion.AngleAxis(_turn, _axis); } }
            if (_mine == null && !open && _a <= 0 && _glow <= 0 && _spin <= 0 && _ember <= 0 && _whole && !Studio.IsOpen) enabled = false;
        }

        void LateUpdate()
        {
            if (_ember <= 0f || _along.Count < 2) return; float part = _mine == null ? 1 : Mathf.Clamp01((Display.Into + Burns) / Burns), x = part * (_along.Count - 1); int i = Mathf.Min((int)x, _along.Count - 2); var at = Vector3.Lerp(_along[i].position, _along[i + 1].position, x - i); float k = Sparks.Smooth(0, 1, _ember);
            Sparks.Light(at, 0.035f, new Color(1.5f, 0.55f, 0.16f) * k); Sparks.Light(at, 0.16f, new Color(0.30f, 0.10f, 0.03f) * k);
        }

        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        void Glow(float k)
        {
            if (NetGame.Headless) return; _block ??= new MaterialPropertyBlock(); foreach (var (r, i) in _hot) if (r != null) { r.GetPropertyBlock(_block, i); _block.SetColor(Emission, new Color(1.5f, 0.62f, 0.20f) * k); r.SetPropertyBlock(_block, i); }
            if (_light == null) { if (k <= 0) return; var g = new GameObject("Glow of its tubes"); g.transform.SetParent(transform, false); g.transform.position = Position + Vector3.up * 0.35f; _light = g.AddComponent<Light>(); _light.type = LightType.Point; _light.range = 5f; _light.color = new Color(1f, 0.66f, 0.36f); _light.shadows = LightShadows.None; }
            _light.intensity = 1.5f * k; _light.enabled = k > 0.001f;
        }
    }
}
