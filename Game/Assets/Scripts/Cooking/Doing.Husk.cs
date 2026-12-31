using System.Collections.Generic;
using Together.Avatars;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// The last of something. The game takes a used-up thing away the moment it is used, but the hand is still on its way with it: what it
    /// looked like goes on with the hand, and is gone when it has dropped into the pan, reached the mouth, or been cut through.
    /// </summary>
    public partial class Doing
    {
        sealed class Husk { public GameObject go; public AvatarBody body; public bool right, falls, claimed; public Vector3 rel, v; public Quaternion rot; public float until, let, floor; }
        readonly List<Husk> _husks = new List<Husk>();
        readonly List<(Renderer r, float at)> _hidden = new List<(Renderer, float)>();

        /// <summary>This thing is about to be taken out of the world, whoever did it.</summary>
        public static void Vanishing(Placed p)
        {
            if (p == null || Together.Net.NetGame.Headless || !p.gameObject.activeInHierarchy) return; float now = Time.time;
            // under the knife: whole until the blade is through it
            foreach (var c in ChopBoard.All) if (c != null && c.LandsAt > now && c.Holds(p)) { var h = Shell(p); if (h != null) h.until = c.LandsAt; return; }
            var net = Together.Net.NetGame.Instance; if (net == null) return;
            // on its way to somebody's mouth
            if (_one != null) foreach (var g in _one._all) if (g.thing == p && g.body != null && g.grabbed && !g.leaving && (g.kind == Kind.Raw || g.kind == Kind.Drink)) { var h = Shell(p); if (h == null) return; Held(h, g.body, g.right); h.claimed = true; h.until = now + Mathf.Max(0.05f, 0.68f - (now - g.t0)); return; }
            // in somebody's hand: what it was for is told next
            AvatarBody body = null; bool right = true; var me = Together.Player.Hands.Instance;
            if (me != null && me.Held == p) { body = net.MyBody; right = me.HeldRight; }
            else foreach (var o in net.Fellows) if (o != null && o.body != null && net.CarriedBy(o.body, out bool r) == p) { body = o.body; right = r; break; }
            if (body == null) return; var b = p.Bounds; if (Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) > 0.6f) return;
            var s = Shell(p); if (s == null) return; Held(s, body, right); s.until = now + 0.25f;
        }

        /// <summary>The pieces that lie there instead: seen once the knife has come down.</summary>
        internal static void Appeared(Placed p)
        {
            if (p == null || Together.Net.NetGame.Headless || !Food.IsChopped(p.catalogueId)) return; float now = Time.time;
            foreach (var c in ChopBoard.All) if (c != null && c.LandsAt > now && c.Near(p.transform.position)) { foreach (var r in p.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; It._hidden.Add((r, c.LandsAt)); } return; }
        }

        static void Held(Husk h, AvatarBody body, bool right)
        {
            h.body = body; h.right = right; var q = Quaternion.Inverse(body.Stands); var t = h.go.transform;
            h.rel = q * (t.position - (body.HandPosition(right) ?? t.position)); h.rot = q * t.rotation;
        }

        static Husk Shell(Placed p)
        {
            var go = new GameObject("the last of it"); go.transform.SetPositionAndRotation(p.transform.position, p.transform.rotation); int n = 0;
            foreach (var r in p.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null) continue;
                var c = new GameObject("part"); c.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); c.transform.localScale = r.transform.lossyScale; c.transform.SetParent(go.transform, true); c.layer = r.gameObject.layer;
                c.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh; var x = c.AddComponent<MeshRenderer>(); x.sharedMaterials = r.sharedMaterials; x.shadowCastingMode = r.shadowCastingMode; if (r.HasPropertyBlock()) { var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block); x.SetPropertyBlock(block); } n++;
            }
            if (n == 0) { Destroy(go); return null; }
            var h = new Husk { go = go }; It._husks.Add(h); return h;
        }

        /// <summary>A hand has set off to drop something in: what it held a moment ago is what it drops.</summary>
        static void Claim(AvatarBody body, Vector3 into)
        {
            if (_one == null) return;
            foreach (var h in _one._husks) if (h.body == body && !h.claimed) { h.claimed = true; h.let = Time.time + 0.27f; h.until = Time.time + 0.7f; h.floor = into.y - 0.05f; }
        }

        void Husks(float dt)
        {
            float now = Time.time;
            for (int i = _hidden.Count - 1; i >= 0; i--) if (now >= _hidden[i].at) { if (_hidden[i].r != null) _hidden[i].r.enabled = true; _hidden.RemoveAt(i); }
            for (int i = _husks.Count - 1; i >= 0; i--)
            {
                var h = _husks[i]; var t = h.go.transform; if (h.let > 0f && now >= h.let) h.falls = true;
                if (now >= h.until || h.falls && t.position.y < h.floor) { Destroy(h.go); _husks.RemoveAt(i); continue; }
                if (h.falls) { h.v += Vector3.down * (9.81f * dt); t.position += h.v * dt; }
                else if (h.body != null) { var q = h.body.Stands; t.SetPositionAndRotation((h.body.HandPosition(h.right) ?? t.position) + q * h.rel, q * h.rot); }
            }
        }
    }
}
