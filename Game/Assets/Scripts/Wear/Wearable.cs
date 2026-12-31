using System.Collections.Generic;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Wear
{
    /// <summary>One of the twenty things to wear, as it lies about or is worn. Use puts it on; then, like the shoes and the
    /// gloves, nobody sees it (only what it does), nobody can take it, and it goes where its wearer goes. Taken off, it
    /// lies on the ground in front of them.</summary>
    [DefaultExecutionOrder(203)]
    public class Wearable : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<Wearable> All = new List<Wearable>();
        public static void Attach(GameObject go, string id)
        {
            var k = Wearables.KindOf(id); if (k == null || go.GetComponent<Wearable>() != null) return;
            var w = go.AddComponent<Wearable>(); w.kind = k; w.placed = go.GetComponent<Placed>(); if (w.placed != null) w.placed.label = k.name;
        }

        public Wearables.Kind kind { get; private set; }
        public Placed placed { get; private set; }
        readonly List<Renderer> _hid = new List<Renderer>(); readonly List<Collider> _off = new List<Collider>();
        bool _worn; float _alone; Vector3 _from;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); var me = Media.Radio.LocalPlayer(); if (me != null && me.HasOn(this)) me.WearGone(this); Let(); }

        /// <summary>Who has it on (their root), if anybody.</summary>
        public bool Who(out Transform root)
        {
            root = null; var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance;
            if (me != null && me.HasOn(this)) { root = me.transform; return true; }
            if (net != null && placed != null) foreach (var o in net.Others) if (o != null && Wearables.OtherHasKey(o.id, placed.key)) { root = o.transform; return true; }
            return false;
        }
        public bool Taken => Who(out _);
        public string Word(FirstPersonController me) => kind == null || me == null || Taken ? null : "put on";
        public void Use(FirstPersonController by)
        {
            if (kind == null || by == null || Taken) return; var net = NetGame.Instance;
            if (net != null && placed != null && net.HeldByOther(placed.key)) return;
            by.WearOn(this);
        }
        public void Took(FirstPersonController me)
        {
            NetGame.Instance?.SendHandGrab(placed.key, true);
            if (me.aiDriven || WornSave.Quiet || NetGame.Headless) return;
            UI.Toasts.Say("star", Wearables.Keys(kind.how), "wear:" + kind.id);
        }
        /// <summary>Taken off: on the ground a step in front of whoever wore it.</summary>
        public void PutDown(FirstPersonController me)
        {
            Let(); var t = me.transform; float ahead = 0.55f * Mathf.Max(me.Size, 0.3f);
            if (Physics.SphereCast(t.position + Vector3.up * 0.5f * me.Size, 0.12f, t.forward, out var h, ahead + 0.25f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(t)) ahead = Mathf.Max(0.1f, h.distance - 0.1f);
            var at = t.position + t.forward * ahead; at.y = Physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore) ? g.point.y : t.position.y;
            var s = new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = at, rot = Quaternion.Euler(0, t.eulerAngles.y, 0) };
            transform.SetPositionAndRotation(s.pos, s.rot); var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
        }
        void Let()
        {
            if (!_worn) return; _worn = false;
            foreach (var r in _hid) if (r != null) r.enabled = true; foreach (var c in _off) if (c != null) c.enabled = true; _hid.Clear(); _off.Clear();
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            if (placed == null || kind == null) return;
            if (!Who(out var root))
            {
                if (!_worn) return; _alone += Time.deltaTime; var now = HouseLayout.Current(placed.key);      // (taken off, or their game has closed)
                if ((now.pos - _from).sqrMagnitude > 1e-6f || _alone > 1.5f) { Let(); transform.SetPositionAndRotation(now.pos, now.rot); }
                return;
            }
            _alone = 0;
            if (!_worn) { _worn = true; _from = HouseLayout.Current(placed.key).pos; WornThings.PutOn(placed); }
            WornThings.Keep(this, _hid, _off);
            transform.position = root.position;
        }
        /// <summary>For checking: it is on somebody and nothing of it shows.</summary>
        public bool Unseen => _worn && _hid.Count > 0 && _hid.TrueForAll(r => r == null || !r.enabled);
    }
}
