using System.Collections.Generic;
using System.Text.RegularExpressions;
using Together.Build;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Lying down on beds, futons and in hammocks. Pressing Use on a bed's edge sits one there as ever; pressing it on the
    /// pillow's half, or well in from the edge, lays one down: hips on its middle line (or on the side of it one chose), head to the
    /// pillow. Everybody's game works out by itself, from where somebody rests, whether they lie there: nothing has to be told.
    /// </summary>
    public static class Beds
    {
        /// <summary>A place to lie: where the hips go (on the mattress), which way the feet point, how far it is from the hips to the side
        /// of the bed, and how much it sags between its ends (a hammock: 1, a bed: 0).</summary>
        public struct Place { public Vector3 hips; public float yaw, side, sag; }

        static readonly Regex Named = new Regex("^bed_(bunk|canopy|double|single)|^canopy_bed_chinese|^daybed|^futon|^gothicbed|^luohan_bed|^vintage_day_bed|hammock", RegexOptions.Compiled);
        sealed class Form { public bool ok, net; public Vector3 head, mid; public float half, wide; }      // (all in the thing's own space: the way to the pillow, the middle of the mattress, half its length and half its width)
        static readonly Dictionary<string, Form> Known = new Dictionary<string, Form>();

        static string Id(Placed p) { string id = p.catalogueId; if (string.IsNullOrEmpty(id)) return null; int at = id.IndexOf('@'); return at < 0 ? id : id.Substring(0, at); }
        public static bool On(Placed p) { string id = p != null ? Id(p) : null; return id != null && Named.IsMatch(id); }

        static Form Of(Placed p)
        {
            string id = Id(p); if (Known.TryGetValue(id, out var f)) return f; f = Known[id] = new Form { net = id.Contains("hammock") };
            var sh = Seats.Read(p.transform); if (!sh.ok) return f;
            Vector3 lo = sh.lo, hi = sh.hi, c = (lo + hi) * 0.5f; float y = sh.seat.y;
            // the pillow is where things stand up at an end; with nothing standing up at either end, the end that is a little higher
            float[] rise = new float[4]; int[] many = new int[4]; float ex = (hi.x - lo.x) * 0.5f, ez = (hi.z - lo.z) * 0.5f; if (ex < 0.2f || ez < 0.2f) return f;
            foreach (var mf in p.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (m == null || !m.isReadable) continue; var to = p.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix; var vs = m.vertices; int step = Mathf.Max(1, vs.Length / 6000);
                for (int i = 0; i < vs.Length; i += step)
                {
                    var q = to.MultiplyPoint3x4(vs[i]); if (q.y < y - 0.04f || q.y > y + 1.1f) continue; float u = (q.x - c.x) / ex, v = (q.z - c.z) / ez;
                    if (u > 0.62f) { rise[0] += q.y - y; many[0]++; } if (u < -0.62f) { rise[1] += q.y - y; many[1]++; } if (v > 0.62f) { rise[2] += q.y - y; many[2]++; } if (v < -0.62f) { rise[3] += q.y - y; many[3]++; }
                }
            }
            for (int i = 0; i < 4; i++) rise[i] = many[i] > 0 ? rise[i] / many[i] : 0f;
            bool alongX = ex > ez * 1.12f || ex > ez * 0.88f && Mathf.Abs(rise[0] - rise[1]) > Mathf.Abs(rise[2] - rise[3]);
            int k = alongX ? (rise[0] >= rise[1] ? 0 : 1) : rise[2] >= rise[3] ? 2 : 3;
            f.head = k == 0 ? Vector3.right : k == 1 ? Vector3.left : k == 2 ? Vector3.forward : Vector3.back; f.mid = new Vector3(c.x, y, c.z); f.half = alongX ? ex : ez; f.wide = alongX ? ez : ex; f.ok = f.half > 0.6f && f.wide > 0.24f;
            return f;
        }

        /// <summary>Where one lies who looked here on it. False: it is no bed, or they looked at its edge, to sit on it.</summary>
        public static bool Find(Placed p, Vector3 looked, float tall, bool anywhere, out Place at)
        {
            at = default; if (!On(p)) return false; var f = Of(p); if (!f.ok) return false; var t = p.transform; float big = Mathf.Max(0.01f, t.lossyScale.x);
            var l = t.InverseTransformPoint(looked) - f.mid; var across = Vector3.Cross(Vector3.up, f.head); float up = Vector3.Dot(l, f.head), side = Vector3.Dot(l, across);
            if (!anywhere && !f.net && up < f.half * 0.1f && (f.wide - Mathf.Abs(side)) * big < Mathf.Min(0.4f, f.wide * big * 0.7f) || !anywhere && up < -f.half + 0.35f / big) return false;
            // on a wide one two can lie: on the side one chose
            float lane = f.wide * big > 0.6f ? Mathf.Sign(side == 0f ? 1f : side) * (f.wide - 0.36f / big) * Mathf.Clamp01(Mathf.Abs(side) / (f.wide * 0.3f)) : 0f;
            // the crown a hand's breadth from the end of it, the hips where that puts them
            float hips = f.net ? 0.03f * tall / big : Mathf.Clamp(f.half - (0.14f + 0.50f * tall) / big, -f.half * 0.2f, f.half * 0.4f);
            at.hips = t.TransformPoint(f.mid + f.head * hips + across * lane); var feet = t.TransformDirection(-f.head); at.yaw = Mathf.Atan2(feet.x, feet.z) * Mathf.Rad2Deg; at.side = (f.wide - Mathf.Abs(lane)) * big; at.sag = f.net ? 1f : 0f;
            return true;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[10];
        /// <summary>Whether somebody who rests here, facing so, lies: they are on a bed's lying place and their feet point down it.</summary>
        public static bool Here(Vector3 hips, float yaw, float tall, out Place at)
        {
            at = default; int n = Physics.RaycastNonAlloc(hips + Vector3.up * 0.35f, Vector3.down, Hits, 0.9f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var p = Hits[i].collider.GetComponentInParent<Placed>(); if (p == null || !On(p)) continue;
                if (Find(p, hips, tall, true, out at) && Mathf.Abs(Mathf.DeltaAngle(at.yaw, yaw)) < 12f && Vector3.Distance(Vector3.ProjectOnPlane(at.hips - hips, Vector3.up), Vector3.zero) < 0.3f) return true;
            }
            return false;
        }
    }
}
