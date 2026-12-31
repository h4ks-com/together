using System.Collections.Generic;
using Together.Avatars;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>The comet gloves: they go with the flying shoes, and like them nobody sees them once they are on. A button held
    /// gathers a ball of light between the hands (Orb.cs), let go throws it.</summary>
    [DefaultExecutionOrder(202)]
    public class Gloves : MonoBehaviour, IUsable, Cooking.IWorded
    {
        public const string Id = "gloves_comet", Name = "comet gloves";
        public static bool Is(string id) => id != null && (id == Id || id.StartsWith(Id + "@"));
        public static void Attach(GameObject go, string id) { if (!Is(id) || go.GetComponent<Gloves>() != null) return; var g = go.AddComponent<Gloves>(); g.placed = go.GetComponent<Placed>(); if (g.placed != null) g.placed.label = Name; }
        public static readonly List<Gloves> All = new List<Gloves>();
        public Placed placed { get; private set; }

        readonly List<Renderer> _hid = new List<Renderer>(); readonly List<Collider> _off = new List<Collider>(); bool _worn; float _alone; Vector3 _from; Starheart _light;
        public Starheart Light => _light;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); var me = Media.Radio.LocalPlayer(); if (me != null && me.Gloved == this) me.GlovesGone(); Let(); }
        void OnDestroy() { if (_light != null) Destroy(_light.gameObject); }

        bool Who(out Transform root, out float charge, out float size, out string look) => Who(out root, out charge, out size, out look, out _);
        bool Who(out Transform root, out float charge, out float size, out string look, out float eye)
        {
            root = null; charge = 0; size = 1; look = null; eye = 1.5f; var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance;
            if (me != null && me.Gloved == this) { root = me.transform; charge = me.Charge; size = me.Size; look = StreakLook.Mine; eye = me.eyeHeight; return true; }
            if (net != null && placed != null) foreach (var o in net.Others) if (o != null && o.gloveKey == placed.key) { root = o.transform; charge = o.charge; size = o.transform.localScale.x; look = o.orbLook; if (o.body != null) eye = o.body.EyeHeight; return true; }
            return false;
        }
        public bool Taken => Who(out _, out _, out _, out _);
        public string Word(FirstPersonController me) => me == null || Taken ? null : "put on";
        public void Use(FirstPersonController by)
        {
            if (by == null || Taken) return; var net = NetGame.Instance;
            if (net != null && placed != null && net.HeldByOther(placed.key)) return;
            by.GlovesOn(this);
        }
        public void Took(FirstPersonController me)
        {
            NetGame.Instance?.SendHandGrab(placed.key, true); if (me.aiDriven || WornSave.Quiet) return;
            string K(string a) => Controls.Describe(Controls.Get(a)[0]);
            UI.Toasts.Say("star", $"You're wearing the comet gloves. Hold {K("orb")} and light gathers between your hands, bigger the longer you hold it; let go and it flies where you look. {K("hang")} takes them off.", "gloves");
        }
        public void PutDown(FirstPersonController me)
        {
            Let(); var t = me.transform; float ahead = 0.55f;
            if (Physics.SphereCast(t.position + Vector3.up * 0.5f, 0.15f, t.forward, out var h, 0.8f, ~0, QueryTriggerInteraction.Ignore)) ahead = Mathf.Max(0.1f, h.distance);
            var at = t.position + t.forward * ahead; at.y = Physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore) ? g.point.y : t.position.y;
            var s = new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = at, rot = Quaternion.Euler(0, t.eulerAngles.y, 0) };
            transform.SetPositionAndRotation(s.pos, s.rot); var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
        }
        void Let()
        {
            if (!_worn) return; _worn = false; foreach (var r in _hid) if (r != null) r.enabled = true; foreach (var c in _off) if (c != null) c.enabled = true; _hid.Clear(); _off.Clear();
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            if (placed == null) return;
            if (!Who(out var root, out float charge, out float size, out string look, out float eye))
            {
                if (_light != null) { Destroy(_light.gameObject); _light = null; }
                if (!_worn) return; _alone += Time.deltaTime; var now = HouseLayout.Current(placed.key);
                if ((now.pos - _from).sqrMagnitude > 1e-6f || _alone > 1.5f) { Let(); transform.SetPositionAndRotation(now.pos, now.rot); }
                return;
            }
            _alone = 0;
            if (!_worn)
            {
                _worn = true; _from = HouseLayout.Current(placed.key).pos;
                WornThings.PutOn(placed);
            }
            WornThings.Keep(this, _hid, _off);
            transform.position = root.position;
            if (charge <= 0.02f) { if (_light != null) { Destroy(_light.gameObject); _light = null; } return; }
            float across = Orb.Across(charge, Ride.Outside(root.position)); if (_light == null) _light = Starheart.Make(false);
            _light.Show(Orb.Centre(root, size, eye, across / 2), across, StreakLook.Of(look), charge / Orb.Longest, Orb.Palms(root, size, eye), Vector3.zero);
        }
        public bool Unseen => _worn && _hid.Count > 0 && _hid.TrueForAll(r => r == null || !r.enabled);
    }
}
