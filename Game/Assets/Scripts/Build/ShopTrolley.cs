using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>A trolley standing in the row at the shop (the bay out front, or by the door inside): Use takes it, and
    /// you are pushing it.</summary>
    public class ShopTrolleyStand : MonoBehaviour, IUsable, IWorded
    {
        public int index;

        public string Word(FirstPersonController me) => ShopTrolley.Mine != null ? null : "take";

        public void Use(FirstPersonController by)
        {
            if (ShopTrolley.Mine != null) return;
            string key = HouseLayout.NewKey();
            var s = new HouseLayout.State { key = key, id = "sm_trolley", present = true, pos = transform.position, rot = transform.rotation };
            var net = NetGame.Instance;
            if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
            gameObject.SetActive(false);
            if (Placed.All.TryGetValue(key, out var p) && p != null)
            {
                var t = p.GetComponent<ShopTrolley>() ?? p.gameObject.AddComponent<ShopTrolley>();
                t.Push();
            }
            Games.Sounds.Play("clang", transform.position, 0.3f, 1.4f);
        }
    }

    /// <summary>
    /// A shop trolley that is out (a placed thing, so everyone sees it where it is): Use to push it, Use again to let go.
    /// While you push it, it rolls in front of you; what is in its basket (paid-for bags) goes with it. What you take
    /// off the shelves goes into it (up to 60 things), and paying at a till packs the bags straight into it. Let go of
    /// it by the trolley bay (or just inside the door) and it goes back in the row: the shopkeeper likes that. One with
    /// shopping in it stays where it was let go of; once it is empty and left standing by the bay with nobody beside
    /// it, it goes back in the row by itself.
    /// </summary>
    public class ShopTrolley : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<ShopTrolley> All = new List<ShopTrolley>();
        /// <summary>The trolley I am pushing, or null.</summary>
        public static ShopTrolley Mine;

        Placed _placed;
        Bounds _basket;
        bool _hasBasket;
        float _ownYaw, _sendAt, _gatherAt, _gatherUntil, _parkedSince, _parkCheckAt;
        Vector3 _parkedAt;
        /// <summary>How long an empty trolley stands by the bay, nobody beside it, before it goes back in the row.</summary>
        public static float ParkSeconds = 4f;
        readonly List<(Placed p, Vector3 pos, Quaternion rot)> _riders = new List<(Placed, Vector3, Quaternion)>();
        readonly List<GameObject> _unpaid = new List<GameObject>();
        readonly List<Collider> _off = new List<Collider>();

        void Awake()
        {
            All.Add(this);
            _placed = GetComponent<Placed>();
            var sp = CornerShop.Spaces(gameObject).FirstOrDefault(s => s.name == "basket");
            _hasBasket = sp.name != null;
            _basket = _hasBasket ? sp.box : new Bounds(new Vector3(0, 0.55f, 0), new Vector3(0.5f, 0.35f, 0.8f));
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("__at_front")) { var l = transform.InverseTransformPoint(t.position); l.y = 0; if (l.sqrMagnitude > 1e-6f) _ownYaw = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; }
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (Mine == this) { Mine = null; ClearUnpaid(); }
        }

        /// <summary>Where the shopping goes in (the middle of the basket floor).</summary>
        public Vector3 BagSpot => transform.TransformPoint(new Vector3(_basket.center.x, _basket.min.y + 0.01f, _basket.center.z));

        public string Word(FirstPersonController me) => Mine == this ? "release" : Mine != null ? null : "push";

        public void Use(FirstPersonController by)
        {
            if (Mine == this) LetGo();
            else if (Mine == null) Push();
        }

        public void Push()
        {
            Mine = this;
            Gather();
            _off.Clear();
            foreach (var c in GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; _off.Add(c); }
            string key = Controls.Describe(Controls.Get("use")[0]);
            string letGo = $"To let go, press {key} with nothing in front of you (by the trolley bay, it goes back in the row).";
            UI.Toasts.Say("coin", ShopBasket.Things.Count > 0 ? $"Your basket's {ShopBasket.Things.Count} things are in the trolley. {letGo}" : $"You're pushing a trolley: what you take goes in it (up to 60 things). {letGo}", "shop");
            foreach (var id in ShopBasket.Things) ShowUnpaid(id);
        }

        public void LetGo()
        {
            if (Mine != this) return;
            Send();
            Mine = null;
            foreach (var c in _off) if (c != null) c.enabled = true;
            _off.Clear();
            foreach (var (p, _, _) in _riders) if (p != null) foreach (var c in p.GetComponentsInChildren<Collider>(true)) c.enabled = true;
            if (ShopBasket.Things.Count > 0) ClearUnpaid();
            // back in the row: at the bay, or just inside the door, and empty
            var floor = ShopFloor.Current;
            bool atBay = floor != null && floor.ByTrolleys(transform.position);
            Debug.Log($"[Shop] let go of a trolley at {transform.position}: {(atBay ? "by the trolleys" : "away from the trolleys")}, {_riders.Count(r => r.p != null)} thing(s) riding in it{(_riders.Count(r => r.p != null) > 0 ? " (" + string.Join(", ", _riders.Where(r => r.p != null).Select(r => r.p.label)) + ")" : "")}, {ShopBasket.Things.Count} unpaid");
            if (atBay && _riders.All(r => r.p == null) && _placed != null && ShopBasket.Things.Count == 0)
            {
                Shop.TrolleyBack(_placed.key);
                UI.Toasts.Say("coin", "The trolley is back in the row.", "shop");
                Shopkeeper.Instance?.Tell("trolley back");
                return;
            }
            if (atBay && _riders.Any(r => r.p != null))
                UI.Toasts.Say("coin", $"The trolley stays here with your shopping in it. Take your bags out ({Controls.Describe(Controls.Get("take")[0])}) and it goes back in the row by itself.", "shop");
            _riders.Clear();
            _parkedSince = Time.time;
        }

        void Update()
        {
            // an empty trolley left standing by the bay (or just inside the door), with nobody beside it, goes back in
            // the row by itself (the game that decides does it, for everyone)
            if (Mine == this || !Kitchen.Decides || Time.time < _parkCheckAt) return;
            _parkCheckAt = Time.time + 0.5f;
            var floor = ShopFloor.Current;
            if (floor == null || _placed == null) return;
            var at = transform.position;
            bool byBay = floor.ByTrolleys(at);
            var net = NetGame.Instance;
            bool busy = !byBay || (at - _parkedAt).sqrMagnitude > 0.0025f || PeopleNear(at, 1.8f) || ShopWork.Riding(this)
                        || (net != null && net.HeldByOther(_placed.key));
            if (busy) { _parkedAt = at; _parkedSince = Time.time; return; }
            if (Time.time - _parkedSince < ParkSeconds) return;
            Debug.Log($"[Shop] an empty trolley left by the bay went back in the row ({_placed.key})");
            Shop.TrolleyBack(_placed.key);
        }

        /// <summary>Is anybody (a player, a companion, the shop's staff) standing within r of this spot?</summary>
        static bool PeopleNear(Vector3 at, float r)
        {
            var me = Together.Media.Radio.LocalPlayer();
            if (me != null && Flat(me.transform.position - at) < r) return true;
            foreach (var a in Together.Avatars.AvatarBody.All)
                if (a != null && a.gameObject.activeInHierarchy && Flat(a.transform.position - at) < r) return true;
            return false;
        }

        static float Flat(Vector3 d) { d.y = 0; return d.magnitude; }

        /// <summary>Picks up what is lying in the basket (bags and shopping), to go with it.</summary>
        void Gather()
        {
            foreach (var p in Placed.All.Values)
            {
                if (p == null || p == _placed || !p.gameObject.activeInHierarchy || _riders.Any(r => r.p == p)) continue;
                var l = transform.InverseTransformPoint(p.transform.position);
                var b = _basket; b.Expand(new Vector3(0.08f, 0.3f, 0.08f));
                if (!b.Contains(l)) continue;
                if (p.catalogueId == "sm_trolley") continue;
                _riders.Add((p, l, Quaternion.Inverse(transform.rotation) * p.transform.rotation));
                foreach (var c in p.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
        }

        /// <summary>The shopping was just paid for into it: the bags arrive (from the host's game) in a moment.</summary>
        public void Loading()
        {
            _gatherAt = Time.time + 0.3f;
            _gatherUntil = Time.time + 4f;
        }

        public void ShowUnpaid(string id)
        {
            var ware = Together.Cooking.Wares.Get(id);
            if (ware == null || !ware.Bagged) return;      // (a chair isn't carried round in the trolley: it stays on show until it's paid for)
            var prefab = Resources.Load<GameObject>("Catalogue/" + ware.model);
            if (prefab == null) return;
            int i = _unpaid.Count;
            int perRow = 4, rows = 5;
            int layer = i / (perRow * rows), cell = i % (perRow * rows);
            var l = new Vector3(_basket.min.x + (cell % perRow + 0.5f) * _basket.size.x / perRow, _basket.min.y + 0.01f + layer * 0.1f, _basket.min.z + (cell / perRow + 0.5f) * _basket.size.z / rows);
            var go = Instantiate(prefab, transform.TransformPoint(l), transform.rotation * Quaternion.Euler(0, (i * 41) % 40 - 20, 0), transform);
            go.name = "Unpaid " + id;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _unpaid.Add(go);
        }

        public void ClearUnpaid()
        {
            foreach (var g in _unpaid) if (g != null) Destroy(g);
            _unpaid.Clear();
        }

        void LateUpdate()
        {
            if (Mine != this) return;
            if (_placed == null || !gameObject.activeInHierarchy) { Mine = null; return; }
            var me = Together.Media.Radio.LocalPlayer();
            if (me == null) return;
            float yaw = me.Yaw;
            var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var want = me.transform.position + fwd * (0.55f + _basket.size.z / 2f + 0.25f);
            // on the floor under it (whatever is there that is not the trolley or its load)
            float y = me.transform.position.y;
            foreach (var hit in Physics.RaycastAll(want + Vector3.up * 0.8f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (hit.collider.transform.IsChildOf(transform) || _riders.Any(r => r.p != null && hit.collider.transform.IsChildOf(r.p.transform))) continue;
                if (hit.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                y = hit.point.y; break;
            }
            want.y = y;
            var rot = Quaternion.Euler(0, yaw - _ownYaw, 0);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-14f * Time.deltaTime)), Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-10f * Time.deltaTime)));
            if (_gatherUntil > 0 && Time.time > _gatherAt)
            {
                Gather();
                _gatherAt = Time.time + 0.5f;
                if (Time.time > _gatherUntil) _gatherUntil = 0;
            }
            for (int i = _riders.Count - 1; i >= 0; i--)
            {
                var (p, lp, lr) = _riders[i];
                if (p == null) { _riders.RemoveAt(i); continue; }
                p.transform.SetPositionAndRotation(transform.TransformPoint(lp), transform.rotation * lr);
            }
            if (Time.time > _sendAt) { _sendAt = Time.time + 0.25f; Send(); }
        }

        /// <summary>Where it (and its load) is now, for everyone.</summary>
        void Send()
        {
            var net = NetGame.Instance;
            void One(Placed p)
            {
                if (p == null) return;
                var s = new HouseLayout.State { key = p.key, id = p.catalogueId, present = true, pos = p.transform.position, rot = p.transform.rotation };
                if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
            }
            One(_placed);
            foreach (var (p, _, _) in _riders) One(p);
        }
    }

    /// <summary>The shop's sliding doors: they open as someone comes near (and the shop is open, or they are inside
    /// on their way out), and close behind them.</summary>
    public class SlidingDoors : MonoBehaviour
    {
        Openable _o;
        float _next, _toldAt;
        bool _open;

        void Start() => _o = GetComponent<Openable>();

        void Update()
        {
            if (_o == null || Time.time < _next) return;
            _next = Time.time + 0.15f;
            var floor = ShopFloor.Current;
            var c = transform.position + Vector3.up * 1f;
            bool open = false, closedOnSomeone = false;
            void Near(Vector3 p, bool staff)
            {
                var d = p - c; d.y = 0;
                if (d.magnitude > 2.4f || Mathf.Abs(p.y - transform.position.y) > 2.5f) return;
                bool inside = floor != null && floor.Inside(p) && Vector3.Dot(p - transform.position, floor.inward) > 0.15f;
                if (Shopkeeper.ShopOpen || inside || staff) open = true;
                else closedOnSomeone = true;
            }
            var me = Together.Media.Radio.LocalPlayer();
            var cam = Camera.main;
            if (me != null) Near(me.transform.position, false);
            else if (cam != null) Near(cam.transform.position - Vector3.up * 1.6f, false);
            foreach (var a in Together.Avatars.AvatarBody.All)
                if (a != null && a.gameObject.activeInHierarchy) Near(a.transform.position, Shopkeeper.IsStaff(a.gameObject));
            if (open != _open)
            {
                _open = open;
                _o.SetMask(open ? ~0 : 0, false);
                Games.Sounds.Play("soft", transform.position + Vector3.up, 0.25f, 1.5f);
            }
            if (closedOnSomeone && !open && Time.time > _toldAt && me != null)
            {
                var d = me.transform.position - c; d.y = 0;
                if (d.magnitude < 2.4f) { UI.Toasts.Say("coin", Shopkeeper.ClosedLine(), "shop"); _toldAt = Time.time + 20f; }
            }
        }
    }
}
