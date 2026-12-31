using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Restaurant
{
    /// <summary>
    /// The orders, on screen for whoever is in the open restaurant: a card at the top for the shift (its kind, the time
    /// left, the streak, the money so far) and a ticket for each order, its table, its dish and how patient the diner
    /// still is. And the card at the end of a shift: what was served, what came in, and who was paid what.
    /// </summary>
    public class Tickets : MonoBehaviour
    {
        static Tickets _me;
        Canvas _canvas;
        RectTransform _column;
        Font _font;
        readonly List<(Image card, Image bar, Text words)> _rows = new List<(Image, Image, Text)>();
        Image _head; Text _headWords;
        GameObject _end; Text _endWords; float _endUntil;
        float _drawAt;

        // (the game's one look: plum cards, pale pink writing; the names are from when the orders were cream slips)
        static readonly Color Cream = UI.Look.Plate, Ink = UI.Look.Bright, Plum = UI.Look.Solid;

        void Awake() => _me = this;

        /// <summary>The colour of patience: green, then amber, then red.</summary>
        public static Color PatienceColour(float f) => f > 0.5f ? Color.Lerp(new Color(1f, 0.74f, 0.25f), new Color(0.38f, 0.78f, 0.45f), (f - 0.5f) * 2f) : Color.Lerp(new Color(0.92f, 0.3f, 0.32f), new Color(1f, 0.74f, 0.25f), f * 2f);

        public static string Clock(float secs) => secs < 0 ? "" : $"{Mathf.FloorToInt(secs / 60f)}:{Mathf.FloorToInt(secs % 60f):00}";

        /// <summary>The orders as everyone's game knows them: (diner, table, dish, patience, served).</summary>
        public static List<(int id, string name, int table, string dish, float patience, bool eating)> Orders()
        {
            var list = new List<(int, string, int, string, float, bool)>();
            var v = Restaurants.View;
            if (v == null || !Restaurants.Open) return list;
            foreach (var d in v["d"] as JArray ?? new JArray())
            {
                string dish = (string)d["dish"];
                int ph = (int)d["ph"];
                if (dish == null || ph > (int)Diner.Phase.Eating) continue;
                list.Add(((int)d["i"], (string)d["n"], (int?)d["t"] ?? 0, dish, (float?)d["pat"] ?? 1f, ph == (int)Diner.Phase.Eating));
            }
            return list;
        }

        bool Make()
        {
            if (_canvas != null) return true;
            if (NetGame.Headless || Application.isBatchMode) return false;
            _font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Restaurant tickets");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 38;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            var col = new GameObject("Orders", typeof(RectTransform));
            col.transform.SetParent(go.transform, false);
            _column = (RectTransform)col.transform;
            _column.anchorMin = _column.anchorMax = new Vector2(1, 1); _column.pivot = new Vector2(1, 1);
            _column.anchoredPosition = new Vector2(-28, -110);
            (_head, _headWords) = Card(_column, Plum, UI.Look.Bright, 30, 340, 74);
            _end = new GameObject("Shift over", typeof(RectTransform));
            _end.transform.SetParent(go.transform, false);
            var er = (RectTransform)_end.transform;
            er.anchorMin = er.anchorMax = er.pivot = new Vector2(0.5f, 0.5f);
            var eb = _end.AddComponent<Image>(); eb.sprite = UI.MenuArt.Plate; eb.type = Image.Type.Sliced; eb.color = Cream; eb.raycastTarget = false;
            er.sizeDelta = new Vector2(620, 560);
            var et = new GameObject("Words", typeof(RectTransform)).AddComponent<Text>();
            et.transform.SetParent(_end.transform, false);
            et.font = _font; et.fontSize = 28; et.color = Ink; et.alignment = TextAnchor.UpperCenter; et.supportRichText = true; et.raycastTarget = false;
            var etr = et.rectTransform; etr.anchorMin = Vector2.zero; etr.anchorMax = Vector2.one; etr.offsetMin = new Vector2(36, 30); etr.offsetMax = new Vector2(-36, -32);
            _endWords = et;
            _end.SetActive(false);
            return true;
        }

        (Image, Text) Card(Transform parent, Color back, Color ink, int size, float w, float h)
        {
            var go = new GameObject("Card", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.sprite = UI.MenuArt.Plate; img.type = Image.Type.Sliced; img.color = back; img.raycastTarget = false;
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1); rt.sizeDelta = new Vector2(w, h);
            var t = new GameObject("Words", typeof(RectTransform)).AddComponent<Text>();
            t.transform.SetParent(go.transform, false);
            t.font = _font; t.fontSize = size; t.color = ink; t.alignment = TextAnchor.MiddleLeft; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var tr = t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(30, 6); tr.offsetMax = new Vector2(-18, -6);
            return (img, t);
        }

        void Update()
        {
            using var tookHere = Hitches.Took("restaurants");
            if (!Make()) return;
            if (_end.activeSelf && Time.unscaledTime > _endUntil) _end.SetActive(false);
            if (Time.unscaledTime < _drawAt) return;
            _drawAt = Time.unscaledTime + 0.25f;
            var me = Media.Radio.LocalPlayer();
            var site = Restaurants.OpenSite;
            bool show = Restaurants.Open && site != null && me != null && (site.Inside(me.transform.position) || site.Inside(me.transform.position + Vector3.up * 0.3f));
            _column.gameObject.SetActive(show);
            if (!show) return;
            var v = Restaurants.View;
            bool rush = (string)v["mode"] == Shift.Rush, closing = (bool?)v["closing"] ?? false;
            int streak = (int?)v["streak"] ?? 0;
            _headWords.text = $"<b>{(rush ? "Rush" : "Relaxed")}</b>{(rush && !closing ? "  " + Clock((float?)v["left"] ?? 0) : "")}{(closing ? "  closing" : "")}\n<size=22>{(rush && streak > 1 ? $"streak {streak}  ·  " : "")}{Food.Money((float?)v["pot"] ?? 0)} taken  ·  {(int?)v["served"] ?? 0} served</size>";
            var orders = Orders().OrderBy(o => o.eating).ThenBy(o => o.patience).Take(7).ToList();
            while (_rows.Count < orders.Count)
            {
                var (img, words) = Card(_column, Cream, Ink, 25, 340, 64);
                var bar = new GameObject("Patience", typeof(RectTransform)).AddComponent<Image>();
                bar.transform.SetParent(img.transform, false);
                bar.sprite = UI.MenuArt.Plate; bar.type = Image.Type.Sliced; bar.raycastTarget = false;
                var br = bar.rectTransform; br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 0.5f); br.offsetMin = new Vector2(8, 10); br.offsetMax = new Vector2(20, -10);
                _rows.Add((img, bar, words));
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                bool on = i < orders.Count;
                _rows[i].card.gameObject.SetActive(on);
                if (!on) continue;
                var o = orders[i];
                ((RectTransform)_rows[i].card.transform).anchoredPosition = new Vector2(0, -84 - i * 72);
                _rows[i].words.text = $"<b>Table {o.table}</b>  {o.dish}{(o.eating ? "  <color=#9BE3A8>eating</color>" : "")}";
                _rows[i].bar.color = o.eating ? new Color(0.62f, 0.6f, 0.66f) : PatienceColour(o.patience);
                _rows[i].card.color = o.eating ? new Color(Cream.r, Cream.g, Cream.b, 0.55f) : Cream;
            }
        }

        /// <summary>The end of a shift: shown to everyone for a while.</summary>
        public static void Card(JObject c)
        {
            if (_me == null || !_me.Make()) return;
            var me = NetGame.Instance != null ? NetGame.Instance.playerName : "Player";
            var w = new System.Text.StringBuilder();
            w.Append($"<size=40><b>{(string)c["place"]}</b></size>\n<size=26>{(string)c["mode"]} shift over · {(float)c["minutes"]:0.#} minutes</size>\n\n");
            w.Append($"{(int)c["served"]} served{((int)c["poor"] > 0 ? $" ({(int)c["poor"]} not quite right)" : "")}\n");
            if ((int)c["walked"] > 0) w.Append($"{(int)c["walked"]} walked out\n");
            if ((int)c["back"] > 0) w.Append($"{(int)c["back"]} plates sent back\n");
            if ((int)c["best"] > 1) w.Append($"best streak {(int)c["best"]}\n");
            w.Append($"\ntakings {Food.Money((float)c["takings"])} · tips {Food.Money((float)c["tips"])}\ningredients −{Food.Money((float)c["costs"])}\n<b>{Food.Money((float)c["net"])} shared</b>\n\n");
            foreach (var x in c["workers"] as JArray ?? new JArray())
                w.Append((string)x["n"] == me ? $"<b>you: {Food.Money((float)x["p"])}</b>\n" : $"{(string)x["n"]}: {Food.Money((float)x["p"])}\n");
            _me._endWords.text = w.ToString();
            _me._end.SetActive(true);
            _me._endUntil = Time.unscaledTime + 16f;
        }
    }

    /// <summary>The ticket rail in the kitchen: a paper ticket clipped on for each order (table, dish, how long it has
    /// waited), taken down when the plate goes out.</summary>
    public class TicketRail : MonoBehaviour
    {
        readonly List<(GameObject paper, TextMesh words, MeshRenderer stripe)> _papers = new List<(GameObject, TextMesh, MeshRenderer)>();
        float _at;
        Bounds _local; bool _measured;
        static Mesh _paperMesh, _stripeMesh;
        static Material _paperMat;
        static readonly Dictionary<int, Material> _stripes = new Dictionary<int, Material>();

        void Update()
        {
            using var tookHere = Hitches.Took("restaurants");
            if (NetGame.Headless || Application.isBatchMode) { enabled = false; return; }
            if (Time.time < _at) return;
            _at = Time.time + 0.5f;
            if (!_measured) Measure();
            var p = GetComponent<Placed>();
            var site = Restaurants.OpenSite;
            bool ours = Restaurants.Open && site != null && p != null && site.OnLand(transform.position);
            var orders = ours ? Tickets.Orders().Where(o => !o.eating).OrderBy(o => o.id).Take(8).ToList() : new List<(int id, string name, int table, string dish, float patience, bool eating)>();
            while (_papers.Count < orders.Count) _papers.Add(MakePaper());
            float width = Mathf.Max(0.3f, _local.size.x - 0.1f);
            float step = Mathf.Min(0.15f, width / Mathf.Max(1, orders.Count));
            for (int i = 0; i < _papers.Count; i++)
            {
                bool on = i < orders.Count;
                _papers[i].paper.SetActive(on);
                if (!on) continue;
                var o = orders[i];
                _papers[i].paper.transform.localPosition = new Vector3(_local.min.x + 0.07f + step * i, _local.center.y - 0.005f, _local.max.z + 0.006f);
                _papers[i].words.text = $"T{o.table}\n{Wrap(o.dish)}";
                int k = Mathf.RoundToInt(Mathf.Clamp01(o.patience) * 8f);
                if (!_stripes.TryGetValue(k, out var m)) _stripes[k] = m = Shapes.Glow(Tickets.PatienceColour(k / 8f) * 0.7f);
                _papers[i].stripe.sharedMaterial = m;
            }
        }

        static string Wrap(string dish)
        {
            if (dish == null) return "";
            var words = dish.Split(' ');
            var lines = new List<string>(); string line = "";
            foreach (var w in words) { if (line.Length + w.Length > 9 && line.Length > 0) { lines.Add(line); line = w; } else line = line.Length > 0 ? line + " " + w : w; }
            if (line.Length > 0) lines.Add(line);
            return string.Join("\n", lines.Take(3));
        }

        void Measure()
        {
            _measured = true;
            var rs = GetComponentsInChildren<MeshFilter>();
            bool any = false;
            foreach (var mf in rs)
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                var m = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var c in new[] { b.min, b.max, new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.max.x, b.min.y, b.max.z) })
                {
                    var l = m.MultiplyPoint3x4(c);
                    if (!any) { _local = new Bounds(l, Vector3.zero); any = true; } else _local.Encapsulate(l);
                }
            }
            if (!any) _local = new Bounds(new Vector3(0, 0.05f, 0.03f), new Vector3(1f, 0.1f, 0.06f));
        }

        (GameObject, TextMesh, MeshRenderer) MakePaper()
        {
            if (_paperMesh == null) _paperMesh = Paper(0.1f, 0.13f, 0.012f);
            if (_stripeMesh == null) _stripeMesh = Paper(0.1f, 0.012f, 0f);
            if (_paperMat == null) _paperMat = Shapes.Glow(new Color(0.42f, 0.4f, 0.37f));
            var go = new GameObject("Ticket");
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = _paperMesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _paperMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var st = new GameObject("Patience");
            st.transform.SetParent(go.transform, false);
            st.transform.localPosition = new Vector3(0, -0.012f, 0.001f);
            st.AddComponent<MeshFilter>().sharedMesh = _stripeMesh;
            var sr = st.AddComponent<MeshRenderer>(); sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var words = Supermarket.Words(go.transform, "", Vector3.zero, Quaternion.identity, 0.016f, new Color(0.22f, 0.16f, 0.18f), "Order", TextAnchor.UpperCenter);
            words.transform.localPosition = new Vector3(0, -0.03f, 0.002f);
            words.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            return (go, words, sr);
        }

        /// <summary>A paper ticket hanging down from its top edge, its bottom torn off in little teeth.</summary>
        static Mesh Paper(float w, float h, float teeth)
        {
            var vs = new List<Vector3>(); var ts = new List<int>();
            int n = teeth > 0 ? 7 : 1;
            vs.Add(new Vector3(-w / 2, 0, 0)); vs.Add(new Vector3(w / 2, 0, 0));
            for (int i = 0; i <= n * 2; i++)
            {
                float x = -w / 2 + w * i / (n * 2f);
                float y = -h + (teeth > 0 && i % 2 == 1 ? teeth : 0);
                vs.Add(new Vector3(x, y, 0));
            }
            // a fan from the top corners down to the torn edge
            int bottom = 2, count = n * 2 + 1;
            for (int i = 0; i < count - 1; i++)
            {
                int a = bottom + i, b = bottom + i + 1;
                int top = i < (count - 1) / 2 ? 0 : 1;
                ts.Add(top); ts.Add(b); ts.Add(a); ts.Add(top); ts.Add(a); ts.Add(b);
            }
            int mid = bottom + (count - 1) / 2;
            ts.Add(0); ts.Add(1); ts.Add(mid); ts.Add(0); ts.Add(mid); ts.Add(1);
            var m = new Mesh(); m.SetVertices(vs); m.SetTriangles(ts, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
