using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>The trading cloth as it is seen: two halves of one round embroidered cloth that unroll from the middle, what lies on
    /// each, a drop of wax by each of the two for their seal, and at the end each half gathering itself up into a bundle, tied
    /// with a ribbon, that goes to the one it is for.</summary>
    public class TradeCloth : MonoBehaviour
    {
        const float R = 0.72f; const int Rings = 26, Around = 56;
        class Half { public Mesh mesh; public Vector3[] v; public Transform root, wax, seal, ribbon; public readonly List<Thing> things = new List<Thing>(); public string shown; }
        class Thing { public Transform t; public Vector3 at; public float size; public string raw; }
        Trade _t; readonly Half[] _h = new Half[2]; float _open; bool _rolling; static Material _cloth, _ribbonMat;
        /// <summary>For the check: how far up the cloth's upper face looks, and where a thing has come to lie.</summary>
        public float FaceUp(int side) { var n = _h[side].mesh.normals; float y = 0; for (int i = 0; i < n.Length / 2; i++) y += n[i].y; return y / (n.Length / 2); }
        public string Lying() => string.Join("; ", _h.SelectMany((h, s) => h.things.Select(t => $"{s}: {t.raw.Split('\t')[0]} at {t.t.localPosition}, {t.t.GetComponent<BoxCollider>().size}")));
        public int Laid(int side) => _h[side].things.Count; public bool Out => _open >= 1f;

        public static TradeCloth Make(Trade t)
        {
            var c = new GameObject("trading cloth").AddComponent<TradeCloth>(); c._t = t; c.transform.SetPositionAndRotation(t.at + Vector3.up * 0.008f, Quaternion.Euler(0, t.yaw, 0)); c.Build(); return c;
        }
        void Build()
        {
            if (_cloth == null)
            {
                _cloth = new Material(Shader.Find("Universal Render Pipeline/Lit")); _cloth.SetTexture("_BaseMap", Resources.Load<Texture2D>("Trade/cloth")); _cloth.SetFloat("_Smoothness", 0.12f); // (both faces are in the mesh, each with its own light)
                _ribbonMat = new Material(_cloth); _ribbonMat.SetTexture("_BaseMap", null); _ribbonMat.SetColor("_BaseColor", new Color(0.86f, 0.24f, 0.45f)); _ribbonMat.SetFloat("_Smoothness", 0.45f);
            }
            for (int s = 0; s < 2; s++)
            {      // each half lies in its own space with its owner at -z
                var h = _h[s] = new Half(); h.root = new GameObject(s == 0 ? "asker's half" : "other half").transform; h.root.SetParent(transform, false); h.root.localRotation = Quaternion.Euler(0, s == 0 ? 0 : 180, 0);
                int n = (Rings + 1) * (Around + 1); h.v = new Vector3[n * 2]; var uv = new Vector2[n * 2]; var tri = new int[Rings * Around * 12]; int q = 0;
                for (int i = 0; i <= Rings; i++) for (int k = 0; k <= Around; k++) { float r = i / (float)Rings, a = Mathf.PI * k / Around; var p = new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * r * 0.985f; if (s == 1) p = -p; uv[i * (Around + 1) + k] = uv[n + i * (Around + 1) + k] = new Vector2(p.x * 0.5f + 0.5f, p.y * 0.5f + 0.5f); }
                for (int i = 0; i < Rings; i++) for (int k = 0; k < Around; k++) { int b = i * (Around + 1) + k; int c = b + Around + 1; foreach (int x in new[] { b, c, b + 1, c, c + 1, b + 1, n + b, n + b + 1, n + c, n + c, n + b + 1, n + c + 1 }) tri[q++] = x; }
                h.mesh = new Mesh { name = "half cloth" }; h.mesh.MarkDynamic(); Shape(h, 0, 0); h.mesh.uv = uv; h.mesh.triangles = tri; h.mesh.RecalculateNormals(); var go = new GameObject("cloth"); go.transform.SetParent(h.root, false); go.AddComponent<MeshFilter>().sharedMesh = h.mesh; go.AddComponent<MeshRenderer>().sharedMaterial = _cloth;
                h.wax = Piece("trade_wax", h.root, new Vector3(0.22f, 0.004f, -0.60f)); h.seal = Piece("trade_seal", h.root, new Vector3(0.22f, 0.004f, -0.60f)); if (h.seal != null) h.seal.gameObject.SetActive(false);
                var spot = new GameObject("seal spot"); spot.transform.SetParent(h.root, false); spot.transform.localPosition = new Vector3(0.22f, 0.02f, -0.60f); spot.AddComponent<BoxCollider>().size = new Vector3(0.14f, 0.06f, 0.14f); var u = spot.AddComponent<TradeSpot>(); u.trade = _t; u.side = s; u.seal = true;
            }
            StartCoroutine(Unroll());
        }
        static Transform Piece(string id, Transform on, Vector3 at)
        {
            var m = Inventory.Model(new Inventory.Entry { id = id }); if (m == null) return null; m.transform.SetParent(on, false); m.transform.localPosition = at; m.transform.localRotation = Quaternion.Euler(0, 180, 0) * m.transform.localRotation; return m.transform;
        }

        // ------------------------------------------------------------------ the cloth's shape

        /// <summary>open: how far it has unrolled from the middle (0 to 1); up: how far it has gathered into a bundle.</summary>
        static void Shape(Half h, float open, float up)
        {
            float far = R * open, roll = 0.016f + 0.030f * (1 - open); up = Mathf.SmoothStep(0, 1, up); var mid = new Vector3(0, 0, -0.30f);
            for (int i = 0; i <= Rings; i++) for (int k = 0; k <= Around; k++)
            {
                float r = i / (float)Rings, a = Mathf.PI * k / Around, scallop = r > 0.94f ? 1f + 0.018f * Mathf.Sin(k * Mathf.PI * 2 / 4f) : 1f; var p = new Vector3(Mathf.Cos(a) * r * R * scallop, 0, -Mathf.Sin(a) * r * R * scallop); float z = -p.z;
                p.y = 0.0035f * (1 + Mathf.Sin(p.x * 17f + p.z * 9f) * Mathf.Sin(p.z * 21f - p.x * 5f)) * Mathf.SmoothStep(0, 1, z * 6f) * Mathf.Lerp(0.4f, 1.6f, r);
                if (z > far) { float turn = (z - far) / roll; p.z = -(far + roll * Mathf.Sin(turn)); p.y += roll * (1 - Mathf.Cos(turn)) * (1 + turn * 0.02f); }      // (still on the roll)
                if (up > 0)
                {
                    float b = 2 * a, s = r; Vector3 g;
                    if (s < 0.70f) { float f = s / 0.70f * Mathf.PI * 0.90f; float w = 0.125f * Mathf.Sin(f) * (1 + 0.05f * Mathf.Sin(b * 9) * s); g = new Vector3(Mathf.Cos(b) * w, 0.115f * (1 - Mathf.Cos(f)), Mathf.Sin(b) * w); }
                    else { float f = (s - 0.70f) / 0.30f, w = Mathf.Lerp(0.022f, 0.085f, Mathf.Pow(f, 1.3f)) * (1 + 0.28f * Mathf.Sin(b * 8) * Mathf.Min(1, f * 2 + 0.25f)); g = new Vector3(Mathf.Cos(b) * w, 0.222f + 0.085f * f - 0.03f * f * f, Mathf.Sin(b) * w); }
                    float late = Mathf.Clamp01(up * 1.35f - (1 - r) * 0.35f); p = Vector3.Lerp(p, mid + g, late); p.y += Mathf.Sin(late * Mathf.PI) * 0.16f * r;
                }
                int at = i * (Around + 1) + k; h.v[at] = h.v[h.v.Length / 2 + at] = p;
            }
            h.mesh.vertices = h.v; h.mesh.RecalculateNormals(); h.mesh.RecalculateBounds();
        }
        IEnumerator Unroll()
        {
            Sound("soft", 0.5f); foreach (var h in _h) { if (h.wax != null) h.wax.gameObject.SetActive(false); }
            for (float t = 0; t < 1f && !_rolling; t += Time.deltaTime / 0.85f) { _open = t; float e = 1 - Mathf.Pow(1 - t, 2.4f); foreach (var h in _h) Shape(h, e, 0); yield return null; }
            if (_rolling) yield break; _open = 1; foreach (var h in _h) { Shape(h, 1, 0); if (h.wax != null) h.wax.gameObject.SetActive(true); } Refresh();
        }
        public void RollUp() { if (_rolling) return; _rolling = true; StopAllCoroutines(); StartCoroutine(Rolling()); }
        IEnumerator Rolling()
        {
            Spots(); foreach (var h in _h) { foreach (var th in h.things) if (th.t != null) Destroy(th.t.gameObject); h.things.Clear(); if (h.wax != null) Destroy(h.wax.gameObject); if (h.seal != null) Destroy(h.seal.gameObject); } Sound("soft", 0.5f);
            for (float t = _open; t > 0; t -= Time.deltaTime / 0.6f) { foreach (var h in _h) Shape(h, t, 0); yield return null; } for (float t = 1; t > 0; t -= Time.deltaTime / 0.2f) { transform.localScale = new Vector3(t, 1, 1); yield return null; } Destroy(gameObject);
        }
        void Spots() { foreach (var s in GetComponentsInChildren<TradeSpot>(true)) Destroy(s.gameObject.GetComponent<Collider>()); }
        static void SoundAt(string s, Vector3 at, float v, float p = 1) => Games.Sounds.Play(s, at, v, p);
        void Sound(string s, float v, float p = 1) => SoundAt(s, transform.position, v, p);
        void OnDestroy() { foreach (var h in _h) if (h != null && h.mesh != null) Destroy(h.mesh); }

        // ------------------------------------------------------------------ what lies on it

        static Vector3 Spot(int i, int n)
        {      // in two bows, the first nearest the middle where both can see it
            int front = Mathf.Min(n, 5), back = n - front; bool f = i < front; int k = f ? i : i - front, of = f ? front : back; float wide = f ? 0.92f : 0.66f, x = of == 1 ? 0 : Mathf.Lerp(-wide / 2, wide / 2, k / (of - 1f)); return new Vector3(x, 0.006f, f ? -0.16f - Mathf.Abs(x) * 0.02f : -0.38f);
        }
        public void Refresh()
        {
            if (_rolling || _open < 1) return;
            for (int s = 0; s < 2; s++)
            {
                var h = _h[s]; var side = _t.sides[s]; if (h.wax != null) h.wax.gameObject.SetActive(side.seal == null); if (h.seal != null) h.seal.gameObject.SetActive(side.seal != null);
                var want = side.things.ToList(); if (side.pence > 0) want.Add("coins:" + side.pence); string now = string.Join("\n", want); if (now == h.shown) continue; h.shown = now;
                var old = h.things.ToList(); h.things.Clear();
                for (int i = 0; i < want.Count; i++)
                {
                    var keep = old.FirstOrDefault(o => o.raw == want[i]); if (keep != null) { old.Remove(keep); h.things.Add(keep); } else { var th = Lay(want[i], h.root, s, i); if (th == null) continue; h.things.Add(th); SoundAt(want[i].StartsWith("coins:") ? "plate" : "soft", h.root.TransformPoint(Spot(i, want.Count)), 0.4f, want[i].StartsWith("coins:") ? 1.7f : 1f); }
                    h.things[h.things.Count - 1].at = Spot(i, want.Count); var sp = h.things[h.things.Count - 1].t.GetComponent<TradeSpot>(); if (sp != null) sp.at = i;
                }
                foreach (var o in old) if (o.t != null) Destroy(o.t.gameObject);
            }
        }
        Thing Lay(string raw, Transform on, int side, int i)
        {
            bool money = raw.StartsWith("coins:"); var m = Inventory.Model(money ? new Inventory.Entry { id = "trade_coins" } : Inventory.Entry.Read(raw)); if (m == null) { m = new GameObject("thing"); }
            var hold = new GameObject("on the cloth: " + raw.Split('\t')[0]).transform; hold.SetParent(on, false); hold.localRotation = Quaternion.identity; m.transform.SetParent(hold, false); m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var rs = m.GetComponentsInChildren<Renderer>(); Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(hold.position, Vector3.one * 0.1f); foreach (var r in rs) b.Encapsulate(r.bounds); float big = Mathf.Max(b.size.x, b.size.y, b.size.z), k = Mathf.Min(1f, (money ? 0.10f : 0.24f) / Mathf.Max(big, 0.01f)); if (big < 0.07f) k = 1.2f;
            m.transform.localScale *= k; b = rs.Length > 0 ? rs[0].bounds : b; foreach (var r in rs) b.Encapsulate(r.bounds); m.transform.position += hold.position - new Vector3(b.center.x, b.min.y, b.center.z);
            var col = hold.gameObject.AddComponent<BoxCollider>(); col.size = Vector3.Max(new Vector3(b.size.x, b.size.y, b.size.z), Vector3.one * 0.06f); col.center = Vector3.up * col.size.y / 2; col.isTrigger = false; var sp = hold.gameObject.AddComponent<TradeSpot>(); sp.trade = _t; sp.side = side; sp.at = i; sp.money = money;
            hold.localPosition = Spot(i, i + 1) + Vector3.up * 0.16f; return new Thing { t = hold, raw = raw, size = k };
        }
        void Update()
        {
            using var tookHere = Hitches.Took("trading");
            if (_open < 1 || _rolling) return; float k = 1 - Mathf.Exp(-11f * Time.deltaTime); foreach (var h in _h) foreach (var th in h.things) if (th.t != null) th.t.localPosition = Vector3.Lerp(th.t.localPosition, th.at, k);
        }

        // ------------------------------------------------------------------ the seals

        public void Stamp(int side) { if (_h[side].seal != null) StartCoroutine(Pressed(_h[side].seal)); }
        IEnumerator Pressed(Transform s) { SoundAt("cushion", s.position, 0.7f, 0.8f); SoundAt("click", s.position, 0.35f, 0.6f); for (float t = 0; t < 1; t += Time.deltaTime / 0.28f) { if (s == null) yield break; float e = 1 + 0.22f * Mathf.Sin(t * Mathf.PI) * (1 - t); s.localScale = new Vector3(e, Mathf.Lerp(1.9f, 1f, 1 - Mathf.Pow(1 - t, 3)), e); yield return null; } if (s != null) s.localScale = Vector3.one; }
        public void SealsBroke() { Sound("click", 0.6f, 0.5f); }

        // ------------------------------------------------------------------ done: two bundles

        public void Gather() { if (_rolling) return; _rolling = true; StopAllCoroutines(); StartCoroutine(Bundles()); }
        IEnumerator Bundles()
        {
            Spots(); foreach (var h in _h) Shape(h, 1, 0); yield return new WaitForSeconds(0.35f); Sound("soft", 0.7f); foreach (var h in _h) { if (h.wax != null) Destroy(h.wax.gameObject); }
            var mid = new Vector3(0, 0.07f, -0.30f); var from = _h.Select(h => h.things.Where(t => t.t != null).Select(t => (t.t, t.t.localPosition)).ToList()).ToArray();
            for (float t = 0; t < 1; t += Time.deltaTime / 1.15f)
            {
                for (int s = 0; s < 2; s++) { Shape(_h[s], 1, t); float e = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 1.3f)); foreach (var (x, p) in from[s]) if (x != null) { x.localPosition = Vector3.Lerp(p, mid, e); x.localScale = Vector3.one * Mathf.Lerp(1f, 0.25f, e); } if (_h[s].seal != null) _h[s].seal.localScale = Vector3.one * (1 - e); } yield return null;
            }
            for (int s = 0; s < 2; s++) { var h = _h[s]; Shape(h, 1, 1); foreach (var th in h.things) if (th.t != null) Destroy(th.t.gameObject); h.things.Clear(); if (h.seal != null) { h.seal.SetParent(h.root, false); h.seal.localPosition = new Vector3(0, 0.205f, -0.33f); h.seal.localRotation = Quaternion.Euler(-78, 0, 0); h.seal.localScale = Vector3.one * 0.6f; } h.ribbon = Ribbon(h.root, new Vector3(0, 0.222f, -0.30f)); }
            Sound("cushion", 0.5f, 1.3f); yield return new WaitForSeconds(0.45f);
            // each into the other's arms
            var start = _h.Select(h => h.root.position).ToArray(); var turn = _h.Select(h => h.root.rotation).ToArray();
            for (float t = 0; t < 1; t += Time.deltaTime / 0.95f)
            {
                for (int s = 0; s < 2; s++) { var to = Chest(_t.sides[1 - s].id); if (!to.HasValue) continue; var h = _h[s]; float e = Mathf.SmoothStep(0, 1, t), small = Mathf.Lerp(1, 0.35f, Mathf.Clamp01(t * 2.5f - 1.5f)); h.root.localScale = Vector3.one * small; h.root.rotation = turn[s] * Quaternion.Euler(0, e * 160f, 0); var c = h.root.position - h.root.TransformPoint(mid); h.root.position = Vector3.Lerp(start[s] + turn[s] * mid, to.Value, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.45f + c; }
                yield return null;
            }
            for (int s = 0; s < 2; s++) { var c = Chest(_t.sides[1 - s].id); if (c.HasValue) SoundAt("soft", c.Value, 0.5f, 1.2f); } Destroy(gameObject);
        }
        static Vector3? Chest(byte id)
        {
            var net = NetGame.Instance; if (net != null && id != net.MyId) { var p = net.Others.FirstOrDefault(x => x != null && x.id == id); return p != null ? p.transform.position + Vector3.up * 1.1f : (Vector3?)null; }
            var me = Media.Radio.LocalPlayer(); return me != null ? me.transform.position + Vector3.up * 1.0f + me.transform.forward * 0.15f : (Vector3?)null;
        }
        static Transform Ribbon(Transform on, Vector3 at)
        {      // twice round the neck, a bow and two ends
            var v = new List<Vector3>(); var t = new List<int>(); void Band(System.Func<float, Vector3> way, System.Func<float, Vector3> across, int n, float w) { int b = v.Count; for (int i = 0; i <= n; i++) { float f = i / (float)n; v.Add(way(f) - across(f) * w); v.Add(way(f) + across(f) * w); if (i < n) { int q = b + i * 2; t.AddRange(new[] { q, q + 1, q + 2, q + 2, q + 1, q + 3 }); } } }
            for (int k = 0; k < 2; k++) { float y = (k - 0.5f) * 0.008f; Band(f => new Vector3(Mathf.Cos(f * 2 * Mathf.PI) * 0.028f, y + 0.002f * Mathf.Sin(f * 6.28f + k), Mathf.Sin(f * 2 * Mathf.PI) * 0.028f), f => Vector3.up, 32, 0.0055f); }
            foreach (int s in new[] { -1, 1 })
            {
                Band(f => new Vector3(s * (0.004f + 0.052f * Mathf.Sin(f * Mathf.PI)), 0.020f * Mathf.Sin(f * 2 * Mathf.PI) - 0.004f * f, -0.030f - 0.016f * Mathf.Sin(f * Mathf.PI)), f => new Vector3(0, 0.35f, -0.94f), 24, 0.0075f);
                Band(f => new Vector3(s * (0.004f + 0.034f * f + 0.006f * Mathf.Sin(f * 7)), -0.095f * f, -0.032f - 0.05f * Mathf.Sin(f * 1.9f)), f => new Vector3(0.94f, 0.2f * s, 0).normalized, 16, 0.0065f);
            }
            int n = v.Count, tn = t.Count; v.AddRange(v.ToArray()); for (int i = 0; i < tn; i += 3) t.AddRange(new[] { n + t[i], n + t[i + 2], n + t[i + 1] });      // (the other face)
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); var g = new GameObject("ribbon"); g.transform.SetParent(on, false); g.transform.localPosition = at; g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = _ribbonMat; return g.transform;
        }
    }

    /// <summary>A thing on the trading cloth, or a drop of wax: mine to take back or to press, theirs to look at closely.</summary>
    public class TradeSpot : MonoBehaviour, IUsable, Cooking.IWorded
    {
        public Trade trade; public int side, at; public bool seal, money;
        bool Mine => trade != null && Trade.Mine == trade && trade.MySide == side;
        public string Word(FirstPersonController me) => trade == null || Trade.Mine != trade ? null : seal ? Mine ? trade.My.seal == null ? "press your seal" : "lift your seal" : null : Mine ? "take back" : "look closely";
        public void Use(FirstPersonController by)
        {
            if (Word(by) == null) return; string no = null;
            if (seal) no = Trade.Press(); else if (!Mine) { UI.InventoryMenu.Open(); UI.InventoryMenu.Now?.ChooseTheirs(at); } else no = money ? Trade.Coins(0) : Trade.TakeBack(at);
            if (no != null && !by.aiDriven) UI.Toasts.Say("hand", Inventory.Cap(no) + ".", "trade");
        }
    }
}
