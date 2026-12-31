using System.Collections.Generic;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// Something you take in your hand with E and use with the shoot button: a pool cue, a paint gun, a confetti gun.
    /// It stays a placed thing of the house (so wherever it is put down is saved and seen by everyone); while it is in
    /// someone's hand it travels with their hands, like anything carried.
    /// </summary>
    public class Tool : MonoBehaviour, IUsable
    {
        public Placed placed;
        public GunSpec gun;              // null for a cue
        /// <summary>A fishing rod (see Fishing): neither a cue nor a gun.</summary>
        public bool rod;
        /// <summary>A sparkler (Fireworks/Sparkler.cs): neither of those.</summary>
        public bool wand;
        public bool IsCue => gun == null && !rod && !wand;

        /// <summary>The model's box in its own space (worked out once).</summary>
        public Bounds Local { get; private set; }
        /// <summary>A cue: which way along its x the tip is (+1 or -1), found from the model (the thin end).</summary>
        public float TipSign { get; private set; } = 1f;

        void Awake()
        {
            placed = GetComponent<Placed>();
            Local = LocalBounds(transform);
        }

        void Start()
        {
            if (IsCue) TipSign = FindTip();
        }

        public void Use(FirstPersonController by) => Holder.Take(this);

        public static Bounds LocalBounds(Transform root)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var q = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; }
                    else b.Encapsulate(q);
                }
            }
            return any ? b : new Bounds(Vector3.zero, Vector3.one * 0.1f);
        }

        /// <summary>The tip of a cue is its thin end: compare how far the model spreads from its middle line near each end.</summary>
        float FindTip()
        {
            var mf = GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return 1f;
            var lb = Local;
            float plus = 0, minus = 0;
            foreach (var v in mf.sharedMesh.vertices)
            {
                var q = transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                float r = new Vector2(q.y - lb.center.y, q.z - lb.center.z).magnitude;
                if (q.x > lb.max.x - 0.04f) plus = Mathf.Max(plus, r);
                if (q.x < lb.min.x + 0.04f) minus = Mathf.Max(minus, r);
            }
            float s = plus <= minus ? 1f : -1f;
            Debug.Log($"[Games] cue {placed?.key}: thickest near +x {plus * 1000:0.0} mm, near -x {minus * 1000:0.0} mm, so the tip is at {(s > 0 ? "+x" : "-x")}");
            return s;
        }

        /// <summary>A cue: its tip and its butt in its own space (on the middle line).</summary>
        public Vector3 TipLocal => new Vector3(TipSign > 0 ? Local.max.x : Local.min.x, Local.center.y, Local.center.z);
        public Vector3 ButtLocal => new Vector3(TipSign > 0 ? Local.min.x : Local.max.x, Local.center.y, Local.center.z);
        /// <summary>A gun: where the hand closes on it (the grip, below and behind the middle) and where the paint leaves it (the front, up high).</summary>
        public Vector3 GripLocal => new Vector3(Local.center.x, Local.min.y + Local.size.y * (gun != null ? gun.gripUp : 0.3f), Local.min.z + Local.size.z * (gun != null ? gun.gripBack : 0.35f));
        /// <summary>Where the other hand holds a two-handed gun (the fore-end, the front grip, the carry handle).</summary>
        public Vector3 ForeLocal => gun != null && gun.foreBack >= 0
            ? new Vector3(Local.center.x, Local.min.y + Local.size.y * gun.foreUp, Local.min.z + Local.size.z * gun.foreBack)
            : GripLocal + new Vector3(0, 0, Local.size.z * 0.38f);
        public Vector3 MuzzleLocal => new Vector3(Local.center.x, Local.min.y + Local.size.y * (gun != null ? gun.muzzleUp : 0.8f), Local.max.z);
        public Vector3 MuzzleWorld => transform.TransformPoint(MuzzleLocal);

        int _shownLoad = -1;
        /// <summary>The paint you can see through the gun's window takes the colour it's loaded with.</summary>
        public void ShowLoad(int colour)
        {
            if (colour == _shownLoad || colour < 0) return;
            _shownLoad = colour;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("paint_load")) continue;
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block, i);
                    block.SetColor("_BaseColor", PaintGuns.Colours[colour]);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }

    /// <summary>
    /// What my hand is holding (one tool at a time). E on a tool takes it; E on its rack hangs it back up (and fills it);
    /// E on nothing in particular sets it down where I'm looking, or on the floor in front of me. Others can't take what
    /// I hold. The AI holds tools the same way in her own game.
    /// </summary>
    public static class Holder
    {
        public static Tool Current { get; private set; }
        public static Placed CurrentPlaced => Current != null ? Current.placed : null;
        /// <summary>Set each frame by a pool table while the cue is lined up on the cue ball: where the tip is and which way it points.</summary>
        public static (Vector3 tip, Vector3 dir)? CueLine;
        static readonly List<Collider> _off = new List<Collider>();

        static FirstPersonController Me => Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;

        public static void Take(Tool t)
        {
            if (t == null || t == Current) return;
            var net = NetGame.Instance;
            if (net != null && net.HeldByOther(t.placed.key)) { net.Notice("Someone else has that."); return; }
            if (Current != null) PutDownAhead(Me, null);
            Current = t;
            _off.Clear();
            foreach (var c in t.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; _off.Add(c); }
            if (net != null) net.SendHandGrab(t.placed.key, true);
            Debug.Log($"[Games] took {t.placed.key} ({t.placed.label})");
            if (t.gun != null) PaintGuns.Took(t);
        }

        /// <summary>Lets go of it at this spot (hung on a rack, put on a table, laid on the floor), and tells everyone.</summary>
        public static void Release(Vector3 pos, Quaternion rot)
        {
            var t = Current;
            if (t == null) return;
            Current = null;
            CueLine = null;
            if (t.rod) Fishing.Dropped(t);
            Hands.ToolRight = Hands.ToolLeft = null;
            FirstPersonController.LookLocked = false;
            t.transform.SetPositionAndRotation(pos, rot);
            foreach (var c in _off) if (c != null) c.enabled = true;
            _off.Clear();
            var s = new HouseLayout.State { key = t.placed.key, id = t.placed.catalogueId, present = true, pos = pos, rot = rot };
            var net = NetGame.Instance;
            if (net != null) net.SendHandPlace(s);
            else HouseLayout.Apply(s, true);
            Debug.Log($"[Games] put {t.placed.key} down at {pos}");
        }

        /// <summary>E with a tool in hand, on something that has no use of its own: put it down there (on a surface I'm
        /// looking at, within reach), or else on the floor in front of me.</summary>
        public static void PutDownAhead(FirstPersonController me, RaycastHit? hit)
        {
            var t = Current;
            if (t == null || me == null) return;
            float yaw = me.Yaw;
            Vector3 spot;
            if (hit.HasValue && hit.Value.normal.y > 0.6f) spot = hit.Value.point;
            else
            {
                var ahead = me.transform.position + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 0.6f + Vector3.up * 1.2f;
                spot = Physics.Raycast(ahead, Vector3.down, out var floor, 4f, ~0, QueryTriggerInteraction.Ignore) && !floor.collider.transform.IsChildOf(me.transform)
                    ? floor.point : me.transform.position + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 0.6f;
            }
            // a cue lies across in front of me; a gun lies on its side, pointing away
            // (a rod lies along the way I face, the reel underneath)
            var rot = t.IsCue || t.wand ? Quaternion.Euler(0, yaw, 0) : t.rod ? Quaternion.Euler(0, yaw, 0) * Quaternion.FromToRotation(Fishing.Of(t).Axis, Vector3.forward) : Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, 90);
            var lb = t.Local;
            var centre = rot * lb.center;
            // its lowest point on the spot: the lowest corner of its box once turned
            float low = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                low = Mathf.Min(low, (rot * c).y);
            }
            var pos = new Vector3(spot.x - centre.x, spot.y - low + 0.002f, spot.z - centre.z);
            Release(pos, rot);
        }

        /// <summary>Every frame (from the games' hub): keeps the tool in my hand where it belongs.</summary>
        public static void Tick()
        {
            if (Current == null)
            {
                if (!ReferenceEquals(Current, null)) { Current = null; Hands.ToolRight = Hands.ToolLeft = null; }      // it was taken away (build mode)
                return;
            }
            var me = Me;
            if (me == null || me.head == null) return;
            var net = NetGame.Instance;
            var body = net != null ? net.MyBody : null;
            // the eyes' height above the feet, eased slowly: the steps of the walk bob the head, and a tool posed from
            // the bobbing head shook (and its hands, reaching for it, bent the body, which moved the head again...)
            float eyeUp = body != null ? Vector3.Dot(body.EyesWorld - me.transform.position, Vector3.up) : me.eyeHeight;
            if (!CueLine.HasValue) _eyeUp = _eyeUp <= 0 ? eyeUp : Mathf.Lerp(_eyeUp, eyeUp, 1f - Mathf.Exp(-2f * Time.deltaTime));
            var yawRot = Quaternion.Euler(0, me.Yaw, 0);
            var eyes = me.transform.position + Vector3.up * (_eyeUp > 0 ? _eyeUp : me.eyeHeight);
            // (how far up or down I look: my own view's, not the camera's when the cinematic one has the picture)
            var look = yawRot * Quaternion.Euler(me.Cine ? me.Pitch : me.head.eulerAngles.x, 0, 0);
            var t = Current;
            Hands.ToolNoBend = false;
            Hands.ToolLeftGrip = 0.85f;
            if (t.rod)
            {
                Fishing.Pose(t, me, eyes, _eyeUp > 0 ? _eyeUp : me.eyeHeight, yawRot, out var rh, out var ra, out var lh, out var la);
                Hands.ToolRight = rh; Hands.ToolRightAlong = ra; Hands.ToolLeft = lh; Hands.ToolLeftAlong = la; Hands.ToolNoBend = true;
            }
            else if (t.wand) { Together.Fireworks.Sparkler.Pose(t, eyes, look, out var sh, out var sa); Hands.ToolRight = sh; Hands.ToolRightAlong = sa; Hands.ToolLeft = null; Hands.ToolNoBend = true; }
            else if (t.IsCue)
            {
                var axis = t.TipLocal - t.ButtLocal;
                if (CueLine.HasValue)
                {
                    // lined up on the cue ball: tip just behind it; the bridge hand flat on the cloth under the cue near
                    // the tip, palm down; the other hand round the butt, thumb towards the tip
                    var (tip, dir) = CueLine.Value;
                    var rot = Quaternion.FromToRotation(axis.normalized, dir);
                    t.transform.SetPositionAndRotation(tip - rot * t.TipLocal, rot);
                    Hands.ToolLeft = tip - dir * 0.2f - Vector3.up * 0.03f;
                    Hands.ToolLeftAlong = Vector3.Cross(Vector3.up, dir);
                    Hands.ToolLeftGrip = 0.3f;
                    Hands.ToolRight = tip - dir * (axis.magnitude - 0.2f);
                    Hands.ToolRightAlong = dir;
                }
                else
                {
                    // carried at my side like a staff, tip up and a little forward, the hand about hip high: no bending
                    var hand = eyes + Vector3.up * -0.58f + yawRot * new Vector3(0.22f, 0, 0.16f);
                    var dir = (Vector3.up * 0.95f + yawRot * Vector3.forward * 0.3f).normalized;
                    var rot = Quaternion.FromToRotation(axis.normalized, dir);
                    var gripLocal = t.ButtLocal + axis.normalized * 0.42f;
                    t.transform.SetPositionAndRotation(hand - rot * gripLocal, rot);
                    Hands.ToolRight = hand;
                    Hands.ToolRightAlong = dir;
                    Hands.ToolLeft = null;
                    Hands.ToolNoBend = true;
                }
            }
            else
            {
                // held out in front, pointing where I look; the fist round the grip, thumb up
                // aiming, it comes up under the eye; being loaded, it dips and tips over
                float up = Mathf.SmoothStep(0f, 1f, Aim.Part), dip = Mathf.Sin(PaintGuns.ReloadPart * Mathf.PI);
                var hand = eyes + look * (Vector3.Lerp(new Vector3(0.17f, -0.19f, 0.36f), new Vector3(0.015f, -0.125f, 0.3f), up) + new Vector3(0.03f, -0.14f, -0.05f) * dip);
                var aim = PaintGuns.AimPoint(me) - hand;
                var rot = Quaternion.LookRotation(aim.sqrMagnitude > 0.01f ? aim.normalized : look * Vector3.forward, Vector3.up);
                if (dip > 0f) rot = rot * Quaternion.Euler(-28f * dip, 0f, 38f * dip);
                t.transform.SetPositionAndRotation(hand - rot * t.GripLocal, rot);
                Hands.ToolRight = hand;
                Hands.ToolRightAlong = rot * Vector3.up;
                Hands.ToolLeft = t.gun.twoHanded ? t.transform.TransformPoint(t.ForeLocal) : (Vector3?)null;
                Hands.ToolLeftAlong = rot * Vector3.forward;
                Hands.ToolNoBend = true;
            }
            // straight to the body this frame too (its arms reach after this runs), so the hands don't trail the tool
            if (body != null)
            {
                body.rightHand.worldTarget = Hands.ToolRight; body.rightHand.along = Hands.ToolRightAlong;
                body.leftHand.worldTarget = Hands.ToolLeft; body.leftHand.along = Hands.ToolLeftAlong;
                body.rightHand.noBend = body.leftHand.noBend = Hands.ToolNoBend;
            }
        }

        static float _eyeUp = -1;
    }

    /// <summary>
    /// A rack you build: a cue rack (four cues) or a gun rack (one of each paint and confetti gun). It comes stocked.
    /// E with a cue or gun in hand hangs it back in a free spot (a gun is filled with paint or confetti again); E with
    /// empty hands takes whatever hangs nearest to where you look.
    /// </summary>
    public class Rack : MonoBehaviour, IUsable
    {
        public bool forGuns;
        Placed _placed;
        Bounds _local;

        public struct Slot { public string id; public Vector3 pos; public Quaternion rot; }
        /// <summary>The rack's own space: front +z, origin at the bottom middle.</summary>
        public List<Slot> Slots { get; private set; }

        void Awake()
        {
            _placed = GetComponent<Placed>();
            _local = Tool.LocalBounds(transform);
            Slots = forGuns ? GunSlots() : CueSlots();
        }

        public void Init(bool guns)
        {
            forGuns = guns;
            Slots = forGuns ? GunSlots() : CueSlots();
        }

        /// <summary>Four cues standing up, butts in the cups (0.075 up), leaning in the notches, 0.06 behind the front.</summary>
        List<Slot> CueSlots()
        {
            var s = new List<Slot>();
            float z = _local.max.z - 0.06f;
            foreach (float x in new[] { -0.18f, -0.06f, 0.06f, 0.18f })
                s.Add(new Slot { id = "pool_cue", pos = new Vector3(x, 0.075f, z), rot = Quaternion.identity });
            return s;
        }

        /// <summary>The gun rack's pegs (see gun_rack.py): long guns along the top, handguns in the middle, the hose,
        /// the grenades and the cannon at the bottom. Each gun hangs with its muzzle to the right (+x), its side to the front.</summary>
        List<Slot> GunSlots()
        {
            float z = _local.min.z + 0.145f;      // 12 cm in front of the pegboard (its sign sticks out further)
            var side = Quaternion.Euler(0, 90, 0);
            Slot S(string id, float x, float y) => new Slot { id = id, pos = new Vector3(x, y, z), rot = side };
            return new List<Slot>
            {
                S("paint_rifle", -0.38f, 1.47f), S("paint_smg", 0.5f, 1.47f),
                S("paint_shotgun", -0.4f, 1.1f), S("confetti_blaster", 0.5f, 1.1f),
                S("paint_pistol", -0.7f, 0.76f), S("paint_revolver", -0.3f, 0.76f), S("party_popper", 0.1f, 0.76f), S("paint_grenades", 0.55f, 0.76f),
                S("paint_hose", -0.42f, 0.38f), S("confetti_cannon", 0.45f, 0.38f),
            };
        }

        /// <summary>Where a tool hanging in this slot goes (its middle on the slot; a cue by its butt).</summary>
        public (Vector3 pos, Quaternion rot) PoseFor(Tool t, Slot s)
        {
            var rt = transform;
            if (t.IsCue)
            {
                var axis = (t.TipLocal - t.ButtLocal).normalized;
                var rot = rt.rotation * Quaternion.FromToRotation(axis, Vector3.up);
                return (rt.TransformPoint(s.pos) - rot * t.ButtLocal, rot);
            }
            var r = rt.rotation * s.rot;
            return (rt.TransformPoint(s.pos) - r * t.Local.center, r);
        }

        /// <summary>Which slot a tool is hanging in now (null if none).</summary>
        int SlotOf(Tool t)
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                var (p, _) = PoseFor(t, Slots[i]);
                if ((t.transform.position - p).sqrMagnitude < 0.05f * 0.05f) return i;
            }
            return -1;
        }

        IEnumerable<(Tool t, int slot)> Hanging()
        {
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                var t = p.GetComponent<Tool>();
                if (t == null || t == Holder.Current || t.rod || t.wand || t.IsCue == forGuns) continue;
                if ((p.transform.position - transform.position).sqrMagnitude > 4f) continue;
                int i = SlotOf(t);
                if (i >= 0) yield return (t, i);
            }
        }

        public void Use(FirstPersonController by)
        {
            var net = NetGame.Instance;
            var held = Holder.Current;
            Vector3 look = by != null && by.LookingAt(out var hit) ? hit.point : transform.position + Vector3.up;
            if (held != null)
            {
                if (held.wand) { net?.Notice("A sparkler doesn't hang here: put it down anywhere."); return; }
                if (held.rod) { net?.Notice("A fishing rod doesn't hang here: put it down anywhere."); return; }
                if (held.IsCue == forGuns) { net?.Notice(held.IsCue ? "Cues go on the cue rack." : "Guns go on the gun rack."); return; }
                var used = new HashSet<int>();
                foreach (var (_, i) in Hanging()) used.Add(i);
                // its own peg if that is free, or else the free spot nearest where I'm looking
                int best = -1;
                float bestD = float.MaxValue;
                for (int i = 0; i < Slots.Count; i++)
                {
                    if (used.Contains(i)) continue;
                    if (forGuns && Slots[i].id == GunSpec.BaseId(held.placed.catalogueId)) { best = i; break; }
                    float d = (transform.TransformPoint(Slots[i].pos) - look).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) { net?.Notice("The rack is full."); return; }
                var key = held.placed.key;
                var (pos, rot) = PoseFor(held, Slots[best]);
                Holder.Release(pos, rot);
                if (forGuns) PaintGuns.Refill(key, true);
                return;
            }
            // empty hands: take the one hanging nearest where I'm looking
            Tool pick = null;
            float pd = float.MaxValue;
            foreach (var (t, _) in Hanging())
            {
                float d = (t.placed.Bounds.center - look).sqrMagnitude;
                if (d < pd) { pd = d; pick = t; }
            }
            if (pick != null) Holder.Take(pick);
            else net?.Notice("The rack is empty.");
        }

        /// <summary>Just built: hang a full set on it (the host's game does this; everyone is told).</summary>
        public void Stock()
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                var s = Slots[i];
                if (Resources.Load<GameObject>("Catalogue/" + s.id) == null) continue;
                var key = _placed.key + "/" + i;
                var st = new HouseLayout.State { key = key, id = s.id, present = true, pos = transform.position, rot = transform.rotation };
                HouseLayout.Apply(st, true);
                if (!Placed.All.TryGetValue(key, out var p) || p == null) continue;
                var t = p.GetComponent<Tool>();
                if (t == null) continue;
                var (pos, rot) = PoseFor(t, s);
                st.pos = pos; st.rot = rot;
                HouseLayout.Apply(st, true);
            }
            Debug.Log($"[Games] stocked the {(forGuns ? "gun" : "cue")} rack {_placed.key}");
        }
    }
}
