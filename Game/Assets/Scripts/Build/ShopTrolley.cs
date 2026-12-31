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
    [DefaultExecutionOrder(-20)]      // (where the cart is, before the hands on its bar are posed)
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

        static readonly RaycastHit[] _under = new RaycastHit[24]; Vector3 _cartV, _cartTurn, _myV, _myAt; int _pushed = -9;

        void Awake()
        {
            All.Add(this);
            _placed = GetComponent<Placed>();
            var sp = Supermarket.Spaces(gameObject).FirstOrDefault(s => s.name == "basket");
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
            Mine = this; if (_gliding) { transform.SetPositionAndRotation(_heardAt, _heardRot); Ride(true); _gliding = false; }
            Gather();
            _off.Clear();
            foreach (var c in GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; _off.Add(c); }
            string key = Controls.Describe(Controls.Get("use")[0]);
            string letGo = $"To let go, press {key} with nothing in front of you (by the cart bay, it goes back in the row).";
            UI.Toasts.Say("coin", ShopBasket.Things.Count > 0 ? $"Your basket's {ShopBasket.Things.Count} things are in the cart. {letGo}" : $"You're pushing a cart: what you take goes in it (up to 60 things). {letGo}", "shop");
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
            Debug.Log($"[Shop] let go of a cart at {transform.position}: {(atBay ? "by the carts" : "away from the carts")}, {_riders.Count(r => r.p != null)} thing(s) riding in it{(_riders.Count(r => r.p != null) > 0 ? " (" + string.Join(", ", _riders.Where(r => r.p != null).Select(r => r.p.label)) + ")" : "")}, {ShopBasket.Things.Count} unpaid");
            if (atBay && _riders.All(r => r.p == null) && _placed != null && ShopBasket.Things.Count == 0)
            {
                Shop.TrolleyBack(_placed.key);
                UI.Toasts.Say("coin", "The cart is back in the row.", "shop");
                Npc.Tell("trolley");
                return;
            }
            if (atBay && _riders.Any(r => r.p != null))
                UI.Toasts.Say("coin", $"The cart stays here with your shopping in it. Take your bags out ({Controls.Describe(Controls.Get("take")[0])}) and it goes back in the row by itself.", "shop");
            _riders.Clear();
            _parkedSince = Time.time;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("shopping carts");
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
            Debug.Log($"[Shop] an empty cart left by the bay went back in the row ({_placed.key})");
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

        // Somebody else is pushing it: its place is heard four times a second, and it is shown going from one to the next, a moment later, with what is in it.
        readonly Moving.NetGlide _far = new Moving.NetGlide(0.25f); readonly List<(Placed p, Vector3 pos, Quaternion rot, Vector3 put)> _load = new List<(Placed, Vector3, Quaternion, Vector3)>();
        Vector3 _seenAt, _heardAt; Quaternion _seenRot = Quaternion.identity, _heardRot = Quaternion.identity; float _heardWhen, _loadAt; bool _known, _gliding;
        void Farther()
        {
            var at = transform.position; var rot = transform.rotation; float now = Time.time;
            Hold(null);
            if (!_known) { _known = true; _seenAt = _heardAt = at; _seenRot = _heardRot = rot; return; }
            if ((at - _seenAt).sqrMagnitude > 1e-8f || Quaternion.Angle(rot, _seenRot) > 0.02f)
            {
                _rolled = now;
                // (moved every frame, it is pushed in this very game, by one of the shop's people: it goes smoothly as it is)
                bool here = Time.frameCount - _newsFrame <= 1; _newsFrame = Time.frameCount; if (here) { _hereTill = now + 0.6f; if (_gliding) { _gliding = false; _load.Clear(); } } if (now < _hereTill) { _seenAt = at; _seenRot = rot; return; }
                bool far = (at - _seenAt).sqrMagnitude > 9f;
                if (!_gliding) { _far.Forget(); _load.Clear(); if (!far) { _far.Hear(_seenAt, _seenRot.eulerAngles.y, now - 0.3f); _gliding = true; } }
                _far.Hear(at, rot.eulerAngles.y, now, 3f); _heardAt = at; _heardRot = rot; _heardWhen = now;
                if (_gliding && now > _loadAt) { _loadAt = now + 1.5f; Loaded(); }
            }
            if (!_gliding) { _seenAt = at; _seenRot = rot; return; }
            if (now - _heardWhen > 0.9f) { transform.SetPositionAndRotation(_heardAt, _heardRot); Ride(true); _gliding = false; _loadAt = 0; _seenAt = transform.position; _seenRot = transform.rotation; return; }      // (it stands where it was left)
            _far.Behind(now, Time.deltaTime, out var p, out float yaw); transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); _seenAt = transform.position; _seenRot = transform.rotation; Ride(false);
        }
        int _newsFrame = -9; float _hereTill, _rolled = -9f, _lookAt; Vector3 _bar; Avatars.AvatarBody _pusher;
        /// <summary>Whoever is behind it as it rolls has both hands on its bar and pushes: me, or (null) whoever stands there.</summary>
        void Hold(Avatars.AvatarBody who)
        {
            if (who == null)
            {
                if (Time.time - _rolled > 0.8f || NetGame.Headless) { _pusher = null; return; } var f = Quaternion.Euler(0, _ownYaw, 0) * Vector3.forward; f = transform.rotation * f;
                bool Behind(Avatars.AvatarBody b) { if (b == null || !b.gameObject.activeInHierarchy) return false; var o = transform.position - b.transform.position; float up = o.y; o.y = 0; float l = o.magnitude; return l > 0.5f && l < 1.75f && Mathf.Abs(up) < 0.6f && Vector3.Dot(o / l, f) > 0.8f && Vector3.Dot(b.Stands * Vector3.forward, f) > 0.6f; }
                if (!Behind(_pusher)) { _pusher = null; if (Time.time < _lookAt) return; _lookAt = Time.time + 0.2f; foreach (var b in Avatars.AvatarBody.All) if (Behind(b)) { _pusher = b; break; } } who = _pusher; if (who == null) return;
            }
            if (_bar == Vector3.zero)
            {
                var ahead = Quaternion.Euler(0, _ownYaw, 0) * Vector3.forward; _bar = -ahead * 0.42f + Vector3.up * 0.98f; float far = -9f, top = 0; var back = Quaternion.Inverse(transform.rotation);
                foreach (var r in GetComponentsInChildren<MeshFilter>()) { if (r.sharedMesh == null) continue; var b = r.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)); var p = back * (r.transform.TransformPoint(c) - transform.position); far = Mathf.Max(far, -Vector3.Dot(p, ahead)); top = Mathf.Max(top, p.y); } }
                if (far > 0.2f && far < 0.8f && top > 0.7f && top < 1.3f) _bar = -ahead * (far - 0.02f) + Vector3.up * (top - 0.02f);
            }
            var mid = transform.position + transform.rotation * _bar; var side = who.Stands * Vector3.right * 0.19f; float full = Mathf.Clamp01((_riders.Count + _load.Count + _unpaid.Count * 0.3f) / 8f); who.Push(mid - side, mid + side, full);
        }
        /// <summary>What lies in it, by where it and the cart were last heard to be.</summary>
        void Loaded()
        {
            var back = Quaternion.Inverse(_heardRot); var b = _basket; b.Expand(new Vector3(0.12f, 0.4f, 0.12f)); float size = Mathf.Max(0.01f, transform.lossyScale.x);
            foreach (var p in Placed.All.Values)
            {
                if (p == null || p == _placed || p.catalogueId == "sm_trolley" || (p.transform.position - _heardAt).sqrMagnitude > 4f || !p.gameObject.activeInHierarchy) continue; bool had = false; for (int i = 0; i < _load.Count && !had; i++) had = _load[i].p == p; if (had) continue;
                var l = back * (p.transform.position - _heardAt) / size; if (b.Contains(l)) _load.Add((p, l * size, back * p.transform.rotation, p.transform.position));
            }
        }
        void Ride(bool last)
        {
            for (int i = _load.Count - 1; i >= 0; i--)
            {
                var (p, l, r, put) = _load[i]; if (p == null || !p.gameObject.activeInHierarchy) { _load.RemoveAt(i); continue; }
                if ((p.transform.position - put).sqrMagnitude > 1e-6f)
                {
                    // (heard of again: in the cart still, or taken out of it)
                    var now = Quaternion.Inverse(_heardRot) * (p.transform.position - _heardAt); if ((now - l).sqrMagnitude > 0.02f) { _load.RemoveAt(i); continue; }
                }
                var to = transform.position + transform.rotation * l; p.transform.SetPositionAndRotation(to, transform.rotation * r); _load[i] = (p, l, r, p.transform.position);
            }
            if (last) _load.Clear();
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("shopping carts");
            if (Mine != this) { Farther(); return; }
            _known = _gliding = false;
            if (_placed == null || !gameObject.activeInHierarchy) { Mine = null; return; }
            var me = Together.Media.Radio.LocalPlayer();
            if (me == null) return;
            float yaw = me.Yaw;
            var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var want = me.transform.position + fwd * (0.55f + _basket.size.z / 2f + 0.25f);
            // on the floor under it (whatever is there that is not the trolley or its load)
            float y = me.transform.position.y;
            int hits = Physics.RaycastNonAlloc(want + Vector3.up * 0.8f, Vector3.down, _under, 2.5f, ~0, QueryTriggerInteraction.Ignore); float near = float.MaxValue;
            for (int i = 0; i < hits; i++)
            {
                var hit = _under[i]; var ht = hit.collider.transform; if (hit.distance >= near || ht.IsChildOf(transform)) continue; bool load = false;
                for (int j = 0; j < _riders.Count && !load; j++) load = _riders[j].p != null && ht.IsChildOf(_riders[j].p.transform);
                if (load || hit.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                near = hit.distance; y = hit.point.y;
            }
            want.y = y;
            var rot = Quaternion.Euler(0, yaw - _ownYaw, 0);
            // it has a weight: it keeps up with me going straight, comes round a moment after me, and rolls on a hand's breadth when I stop
            float dt = Time.deltaTime; var body = me.transform.position; if (_pushed != Time.frameCount - 1) { _cartV = Vector3.zero; _cartTurn = Vector3.zero; _myV = Vector3.zero; _myAt = body; }
            _pushed = Time.frameCount; if (dt > 0) { var v = (body - _myAt) / dt; v.y = 0; if (v.sqrMagnitude > 200f) v = Vector3.zero; _myV = Vector3.Lerp(_myV, v, 1f - Mathf.Exp(-10f * dt)); } _myAt = body;
            if ((transform.position - want).sqrMagnitude > 16f) { transform.position = want; _cartV = Vector3.zero; }
            transform.SetPositionAndRotation(Moving.Follow.To(transform.position, want, _myV, ref _cartV, 2.6f, 0.8f, dt), Moving.Springs.To(transform.rotation, rot, ref _cartTurn, 1.9f, 0.75f, dt));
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
            if (NetGame.Instance != null && NetGame.Instance.MyBody != null) Hold(NetGame.Instance.MyBody);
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
            using var tookHere = Hitches.Took("shopping carts");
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
                if (Npc.ShopOpen || inside || staff) open = true;
                else closedOnSomeone = true;
            }
            var me = Together.Media.Radio.LocalPlayer();
            var cam = Camera.main;
            if (me != null) Near(me.transform.position, false);
            else if (cam != null) Near(cam.transform.position - Vector3.up * 1.6f, false);
            foreach (var a in Together.Avatars.AvatarBody.All)
                if (a != null && a.gameObject.activeInHierarchy) Near(a.transform.position, Npc.IsStaff(a.gameObject));
            if (open != _open)
            {
                _open = open;
                _o.SetMask(open ? ~0 : 0, false);
                Games.Sounds.Play("soft", transform.position + Vector3.up, 0.25f, 1.5f);
            }
            if (closedOnSomeone && !open && Time.time > _toldAt && me != null)
            {
                var d = me.transform.position - c; d.y = 0;
                if (d.magnitude < 2.4f) { UI.Toasts.Say("coin", Npc.ClosedLine(), "shop"); _toldAt = Time.time + 20f; }
            }
        }
    }
}
