using System.Collections.Generic;
using UnityEngine;

namespace Together.Talk
{
    /// <summary>
    /// Spoken lines as floating letters. Each line is one row of separate letters in the room beside the speaker's head,
    /// upright and turned toward whoever is looking, with the speaker's name small above it. Letters pop in one at a time,
    /// hold, then drop and fade. A speaker's lines play strictly one after another. The local player's own lines float
    /// just under their eye line instead.
    /// </summary>
    public class SpeechText : MonoBehaviour
    {
        public static Font Font;
        public static AudioClip Pop;

        /// <summary>Per-person look: base letter colour, and the two ends of the gradient blended into it.</summary>
        public struct Style
        {
            public Color letter, from, to;
            public float jitter;      // letters tremble (unsettling lines)
        }

        public static readonly Style[] PlayerStyles =
        {
            new Style { letter = new Color(1.00f, 0.90f, 0.82f), from = Color.white, to = new Color(1.00f, 0.55f, 0.35f) },   // host: cream to coral
            new Style { letter = new Color(0.86f, 0.95f, 1.00f), from = Color.white, to = new Color(0.25f, 0.62f, 1.00f) },   // sky
            new Style { letter = new Color(0.88f, 1.00f, 0.88f), from = Color.white, to = new Color(0.20f, 0.75f, 0.45f) },   // mint
            new Style { letter = new Color(1.00f, 0.97f, 0.82f), from = Color.white, to = new Color(0.95f, 0.70f, 0.10f) },   // butter
        };

        const float LetterHeight = 0.065f, MaxWidth = 1.0f, LettersPerSecond = 32f, Hold = 1.5f, Gap = 0.35f;
        const float ReadableFrom = 1.6f;      // metres: the distance the writing is sized for
        const float EmojiWide = 1.15f;        // an emoji's width, in letter heights
        const int MaxChars = 44;      // one row; longer speech is split into parts shown one after another

        Transform _anchor;       // what the line floats beside (a head), or the camera for the local player
        bool _own;
        string _name;
        Style _style;
        /// <summary>Something waiting to float. secs over 0: spoken aloud over that long, word after word (at: when each
        /// word starts, upto: how many letters are up from then on); with no text, a pause.</summary>
        class Item { public string text; public bool faint; public float secs; public float[] at; public int[] upto; }
        readonly Queue<Item> _queue = new Queue<Item>();
        Line _current;
        float _wait, _nextBurst, _pauseUntil, _chainAt = -10f;

        static int _byWord = -1;
        /// <summary>Spoken lines float a sentence at a time, each word joining the end of it as the voice says it.
        /// Off: a row at a time at reading pace, as lines with no voice always are.</summary>
        public static bool ByWord
        {
            get { if (_byWord < 0) _byWord = PlayerPrefs.GetInt("tg.speech.byword", 1); return _byWord == 1; }
            set { _byWord = value ? 1 : 0; PlayerPrefs.SetInt("tg.speech.byword", _byWord); PlayerPrefs.Save(); }
        }
        AudioSource _pop;

        class Letter
        {
            public Transform t;
            public TextMesh mesh;      // none for an emoji, which is a picture
            public float born;
            public Vector3 home, velocity;
            public bool falling;
        }

        class Line
        {
            public GameObject root;
            public List<Letter> letters = new List<Letter>();
            public string text;
            public int shown;
            public float started, finished = -1;
            public TextMesh nameTag;
            public bool faint;
            public float secs;      // over 0: being spoken over this long, a word at a time
            public float[] at;
            public int[] upto;
        }

        public static SpeechText For(Transform anchor, string name, Style style, bool own)
        {
            var go = new GameObject("Speech (" + name + ")");
            var s = go.AddComponent<SpeechText>();
            s._anchor = anchor;
            s._name = name;
            s._style = style;
            s._own = own;
            s._pop = go.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(s._pop);
            s._pop.spatialBlend = own ? 0f : 1f;
            s._pop.minDistance = 1f;
            s._pop.maxDistance = 10f;
            s._pop.volume = 0.075f;
            s._pop.playOnAwake = false;
            return s;
        }

        public void Rename(string name) => _name = name;
        public void SetAnchor(Transform anchor) => _anchor = anchor;

        /// <summary>Queue something they said. Long text is split at sentence and word breaks into short rows.</summary>
        /// <summary>faint: only just heard, so written small.</summary>
        public void Say(string text, bool faint = false)
        {
            foreach (var part in Split(Emoji.ForShowing(text))) _queue.Enqueue(new Item { text = part, faint = faint });
            _nextBurst = EmojiBurst.Play(_anchor, text, _own, _nextBurst, _pop);
        }

        /// <summary>Something they are saying aloud right now, its voice lasting this many seconds (after lead seconds
        /// of quiet): the sentence builds up as it is said, each word joining the end of it at its moment (its share of
        /// the time by its length, a little longer where a comma or a full stop makes the voice rest). A sentence too
        /// long for one row goes on in a fresh row. What was said stays up until the next sentence starts.</summary>
        public void SayTimed(string text, float seconds, bool faint = false, float lead = 0f)
        {
            if (seconds <= 0f || !ByWord) { Say(text, faint); return; }
            var words = Emoji.ForShowing(text ?? "").Replace('\n', ' ').Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return;
            var weight = new float[words.Length];
            float total = 0f;
            for (int w = 0; w < words.Length; w++)
            {
                int letters = 0;
                foreach (char c in words[w]) if (char.IsLetterOrDigit(c)) letters++;
                float k = Mathf.Max(1.5f, letters);
                char end = words[w][words[w].Length - 1];
                if (end == ',' || end == ';' || end == ':') k += 2.5f;
                else if (end == '.' || end == '!' || end == '?' || end == '\u2026') k += 4f;
                weight[w] = k;
                total += k;
            }
            if (lead > 0.01f) _queue.Enqueue(new Item { text = "", faint = faint, secs = lead });
            int i = 0;
            while (i < words.Length)
            {
                var row = new System.Text.StringBuilder();
                var at = new List<float>();
                var upto = new List<int>();
                float t = 0f;
                while (i < words.Length && (row.Length == 0 || row.Length + 1 + words[i].Length <= MaxChars))
                {
                    if (row.Length > 0) row.Append(' ');
                    row.Append(words[i]);
                    at.Add(t);
                    upto.Add(row.Length);
                    t += seconds * weight[i] / total;
                    i++;
                }
                _queue.Enqueue(new Item { text = row.ToString(), faint = faint, secs = t, at = at.ToArray(), upto = upto.ToArray() });
            }
            _nextBurst = EmojiBurst.Play(_anchor, text, _own, _nextBurst, _pop);
        }

        static IEnumerable<string> Split(string text)
        {
            text = (text ?? "").Replace('\n', ' ').Trim();
            while (text.Length > MaxChars)
            {
                int cut = -1;
                foreach (var mark in new[] { ". ", "! ", "? ", ", ", "; ", " " })
                {
                    int at = text.LastIndexOf(mark, MaxChars, System.StringComparison.Ordinal);
                    if (at > MaxChars / 3) { cut = at + mark.Length - 1; break; }
                }
                if (cut < 0) cut = MaxChars;
                yield return text.Substring(0, cut).Trim();
                text = text.Substring(cut).Trim();
            }
            if (text.Length > 0) yield return text;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("words over heads");
            if (_anchor == null) { Destroy(gameObject); return; }
            var cam = Camera.main;
            float now = Time.time;

            // (a spoken row that has been said through stays up until the next spoken row is due, or a while)
            bool said = _current != null && _current.secs > 0 && _current.finished >= 0;
            if (_current == null || said)
            {
                if (_current == null) _wait -= Time.deltaTime;
                // a quiet moment before spoken words is waited out; spoken words never wait for the reading gap
                while (_queue.Count > 0 && now >= _pauseUntil && _queue.Peek().secs > 0 && _queue.Peek().text.Length == 0) _pauseUntil = now + _queue.Dequeue().secs;
                if (_queue.Count > 0 && now >= _pauseUntil && _queue.Peek().text.Length > 0 && (_queue.Peek().secs > 0 || (_current == null && _wait <= 0)))
                {
                    if (_current != null) Destroy(_current.root);
                    var next = _queue.Dequeue();
                    _current = Build(next.text);
                    _current.faint = next.faint;
                    _current.secs = next.secs;
                    _current.at = next.at;
                    _current.upto = next.upto;
                    // (a row that follows straight on starts from the moment the one before ended: the words never fall behind the voice)
                    if (next.secs > 0 && _chainAt <= now && now - _chainAt < 0.2f) _current.started = _chainAt;
                }
            }

            if (_current != null)
            {
                Place(_current, cam);
                if (_current.secs > 0)
                {
                    // each word joins the row at its moment in the voice
                    float into = now - _current.started;
                    int upto = 0;
                    for (int k = 0; k < _current.at.Length && _current.at[k] <= into; k++) upto = _current.upto[k];
                    while (_current.shown < upto && _current.shown < _current.letters.Count)
                    {
                        var l = _current.letters[_current.shown];
                        l.t.gameObject.SetActive(true);
                        l.born = now;
                        _current.shown++;
                    }
                    if (into >= _current.secs && _current.finished < 0) { _current.finished = now; _chainAt = _current.started + _current.secs; }
                    if (_current.finished >= 0 && now - _current.finished > Hold) { Drop(_current); _current = null; _wait = Gap; }
                    return;
                }
                // type it out
                int want = Mathf.Min(_current.text.Length, Mathf.FloorToInt((now - _current.started) * LettersPerSecond) + 1);
                while (_current.shown < want)
                {
                    var l = _current.letters[_current.shown];
                    l.t.gameObject.SetActive(true);
                    l.born = now;
                    if (Pop != null && !char.IsWhiteSpace(_current.text[_current.shown])) _pop.PlayOneShot(Pop);
                    _current.shown++;
                }
                if (_current.shown >= _current.text.Length && _current.finished < 0) _current.finished = now;
                if (_current.finished >= 0 && now - _current.finished > Hold + (_queue.Count > 0 ? 0f : _current.text.Length * 0.02f))
                {
                    Drop(_current);
                    _current = null;
                    _wait = Gap;
                }
            }
        }

        Line Build(string text)
        {
            var line = new Line { text = text, started = Time.time };
            line.root = new GameObject("Line");
            line.root.transform.SetParent(transform, false);

            // measure, then lay the letters out centred, shrinking a long row to fit
            float scale = LetterHeight / 0.1f;
            var widths = new float[text.Length];
            float total = 0;
            Font.RequestCharactersInTexture(text, 64);
            for (int i = 0; i < text.Length; i++)
            {
                if (Emoji.Is(text[i])) { widths[i] = LetterHeight * EmojiWide; total += widths[i]; continue; }
                Font.GetCharacterInfo(text[i], out var info, 64);
                widths[i] = info.advance / 64f * 0.1f * scale * 1.04f;
                total += widths[i];
            }
            float fit = total > MaxWidth ? MaxWidth / total : 1f;
            float x = -total * fit / 2f;
            for (int i = 0; i < text.Length; i++)
            {
                if (Emoji.Is(text[i]))
                {
                    var eg = new GameObject("emoji");
                    eg.transform.SetParent(line.root.transform, false);
                    eg.transform.localPosition = new Vector3(x, -0.02f, 0);
                    var pic = new GameObject("picture");
                    pic.transform.SetParent(eg.transform, false);
                    pic.transform.localScale = Vector3.one * (LetterHeight * EmojiWide * 0.94f * fit);
                    pic.AddComponent<MeshFilter>().sharedMesh = Emoji.Quad(text[i]);
                    var er = pic.AddComponent<MeshRenderer>();
                    er.sharedMaterial = Emoji.Over;
                    er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    eg.SetActive(false);
                    line.letters.Add(new Letter { t = eg.transform, home = new Vector3(x, 0, 0) });
                    x += widths[i] * fit;
                    continue;
                }
                float t = text.Length > 1 ? i / (text.Length - 1f) : 0f;
                var go = new GameObject(text[i].ToString());
                go.transform.SetParent(line.root.transform, false);
                var tm = go.AddComponent<TextMesh>();
                tm.font = Font;
                tm.fontSize = 64;
                tm.characterSize = LetterHeight * fit * 0.16f;
                tm.anchor = TextAnchor.MiddleLeft;
                tm.text = text[i].ToString();
                // the diagonal gradient, blended into the letter's own colour
                var grad = Color.Lerp(_style.from, _style.to, Mathf.Clamp01(t * 0.85f + 0.15f));
                tm.color = Color.Lerp(_style.letter, grad, 0.55f);
                go.GetComponent<MeshRenderer>().sharedMaterial = Font.material;
                var home = new Vector3(x, 0, 0);
                go.transform.localPosition = home + new Vector3(0, -0.02f, 0);
                go.SetActive(false);
                line.letters.Add(new Letter { t = go.transform, mesh = tm, home = home });
                x += widths[i] * fit;

                // a soft shadow copy just behind
                var sh = new GameObject("shadow");
                sh.transform.SetParent(go.transform, false);
                sh.transform.localPosition = new Vector3(0.0025f, -0.0025f, 0.003f);
                var stm = sh.AddComponent<TextMesh>();
                stm.font = Font;
                stm.fontSize = 64;
                stm.characterSize = tm.characterSize;
                stm.anchor = TextAnchor.MiddleLeft;
                stm.text = tm.text;
                stm.color = new Color(0.12f, 0.06f, 0.14f, 0.55f);
                sh.GetComponent<MeshRenderer>().sharedMaterial = Font.material;
            }

            // the name, small, just above the row's left end
            var tag = new GameObject("Name");
            tag.transform.SetParent(line.root.transform, false);
            tag.transform.localPosition = new Vector3(-total * fit / 2f, LetterHeight * 0.95f, 0);
            line.nameTag = tag.AddComponent<TextMesh>();
            line.nameTag.font = Font;
            line.nameTag.fontSize = 64;
            line.nameTag.characterSize = LetterHeight * 0.07f;
            line.nameTag.anchor = TextAnchor.LowerLeft;
            line.nameTag.text = _own ? "" : _name;
            line.nameTag.color = new Color(_style.to.r, _style.to.g, _style.to.b, 0.85f);
            tag.GetComponent<MeshRenderer>().sharedMaterial = Font.material;
            return line;
        }

        void Place(Line line, Camera cam)
        {
            if (cam == null) return;
            // (the cinematic camera films me from outside: my own words float beside my own head then, as everyone
            // else's do beside theirs. Under the eye line of a camera across the road they were out of its picture)
            var mine = _own ? Together.Media.Radio.LocalPlayer() : null; bool filmed = mine != null && mine.Cine;
            if (_own && !filmed)
            {
                // a little below the eye line, 0.4 m ahead, moving with the head
                line.root.transform.position = cam.transform.position + cam.transform.forward * 0.4f - cam.transform.up * 0.15f;
                line.root.transform.rotation = cam.transform.rotation;
                line.root.transform.localScale = Vector3.one * (0.025f / LetterHeight);
            }
            else
            {
                // beside the head, on the side facing the viewer, turned only about the vertical
                var head = filmed ? mine.HeadPoint : _anchor.position;
                var toCam = cam.transform.position - head;
                toCam.y = 0;
                if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.forward;
                toCam.Normalize();
                var side = Vector3.Cross(Vector3.up, toCam);
                // from further off the writing grows, so it is never smaller to the eye than it is from across a table
                float far = Vector3.Distance(cam.transform.position, head);
                float grow = Mathf.Clamp(far / ReadableFrom, 1f, 6f);
                if (line.faint) grow = 0.55f * Mathf.Clamp(far / ReadableFrom, 1f, 2f);      // only just heard: small, and it stays small
                line.root.transform.position = head + toCam * 0.35f + side * 0.12f + Vector3.up * (0.02f + (grow - 1f) * 0.22f);      // (and rises clear of the face as it grows)
                line.root.transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
                line.root.transform.localScale = Vector3.one * grow;
            }

            float now = Time.time;
            foreach (var l in line.letters)
            {
                if (!l.t.gameObject.activeSelf) continue;
                float age = now - l.born;
                // pop: rise into place with a slight overshoot
                float k = Mathf.Clamp01(age / 0.12f);
                float lift = Mathf.Sin(k * Mathf.PI) * 0.012f;
                var jitter = _style.jitter > 0 ? (Vector3)Random.insideUnitCircle * _style.jitter : Vector3.zero;
                l.t.localPosition = l.home + new Vector3(0, -0.02f * (1 - k) + lift, 0) + jitter;
                float s = Mathf.Lerp(0.6f, 1f, k);
                l.t.localScale = new Vector3(s, s, s);
            }
        }

        void Drop(Line line)
        {
            var dropper = line.root.AddComponent<Dropper>();
            foreach (var l in line.letters) dropper.Add(l.t, l.mesh);
            if (line.nameTag != null) dropper.Add(line.nameTag.transform, line.nameTag);
            line.root.transform.SetParent(null, true);
        }

        /// <summary>Letters leaving: each falls with a little spin and fades out.</summary>
        class Dropper : MonoBehaviour
        {
            readonly List<(Transform t, TextMesh m, Vector3 v, float spin, float delay)> _items = new List<(Transform, TextMesh, Vector3, float, float)>();
            float _age;
            MaterialPropertyBlock _fade;

            public void Add(Transform t, TextMesh m)
            {
                _items.Add((t, m, new Vector3(Random.Range(-0.05f, 0.05f), Random.Range(0.02f, 0.12f), Random.Range(-0.05f, 0.05f)),
                    Random.Range(-140f, 140f), Random.Range(0f, 0.25f)));
            }

            void Update()
            {
                using var tookHere = Hitches.Took("words over heads");
                _age += Time.deltaTime;
                for (int i = 0; i < _items.Count; i++)
                {
                    var it = _items[i];
                    if (it.t == null) continue;
                    float a = _age - it.delay;
                    if (a < 0) continue;
                    var v = it.v + Vector3.down * 1.6f * a;
                    it.t.position += v * Time.deltaTime;
                    it.t.Rotate(0, 0, it.spin * Time.deltaTime, Space.Self);
                    float fade = Mathf.Clamp01(1f - a / 0.7f);
                    foreach (var tm in it.t.GetComponentsInChildren<TextMesh>())
                    {
                        var c = tm.color;
                        c.a = Mathf.Min(c.a, fade);
                        tm.color = c;
                    }
                    if (it.m == null && it.t.GetComponentInChildren<MeshRenderer>() is MeshRenderer pic)
                    {
                        _fade ??= new MaterialPropertyBlock();
                        _fade.SetColor("_Color", new Color(1, 1, 1, fade));
                        pic.SetPropertyBlock(_fade);
                    }
                }
                if (_age > 1.2f) Destroy(gameObject);
            }
        }
    }
}
