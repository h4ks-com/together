using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Together.Talk
{
    /// <summary>
    /// Faces in a typed line, as something for a voice that can act (Drama 3). A face that makes a noise (laughing, sobbing,
    /// yawning) is that noise, where it stands in the line. A face that is a mood (angry, shy, in love) colours the words of its
    /// own sentence: people put the face after the words, but the voice has to know before it says them, so it goes in front.
    /// Only faces: hearts, hands, animals and things are pictures, and are left out as they are for every other voice.
    /// </summary>
    public static class EmojiActing
    {
        // "!": a noise. Several in a row with the same meaning are one, and the stronger wins.
        static readonly (string faces, string act)[] Acts =
        {
            ("😆 😹", "!laughs"), ("😂", "!laughs hard"), ("🤣", "!bursts out laughing"), ("😅", "!laughs nervously"), ("🤭 🫢", "!giggles"),
            ("😭", "!sobs"), ("😢 😿", "!sniffles"), ("😮‍💨 😞", "!sighs"), ("😩 😫", "!groans"), ("😤", "!huffs"), ("🥱", "!yawns"), ("😴", "!snores"),
            ("😮 😯 😲 🤯", "!gasps"), ("😱 🙀", "!screams"), ("🤧", "!sneezes"), ("😷", "!coughs"), ("🤢", "!gags"), ("🤮", "!retches"), ("😘 😗 😚 😙 😽", "!kisses"), ("😋 🤤", "!hums with pleasure"), ("😒 🙄", "!scoffs"),
            ("😀 😃 😄 😁 😊 ☺ 😺 😸", "happy"), ("🙂", "friendly"), ("🙃", "sarcastic"), ("😉", "playful, with a wink"), ("😇", "sweet and innocent"), ("🥰 😍 😻", "loving"), ("🤩", "amazed and excited"), ("🥳", "excited, celebrating"),
            ("🥲 🥹", "touched, close to tears"), ("😛 😜 😝", "teasing"), ("🤪", "silly and wild"), ("🤑", "greedy"), ("🤗", "warm"), ("🫣", "embarrassed, hardly daring to look"), ("🤫 🤐", "whispers"), ("🤔 🧐", "thoughtful"), ("🫡", "dutiful and crisp"),
            ("🤨", "doubtful"), ("😐 😑 😶", "flat, without feeling"), ("🫥", "quiet, feeling invisible"), ("😶‍🌫", "dazed and far away"), ("😏 😼", "smug"), ("😬", "awkward, through the teeth"), ("🤥", "unconvincing, as if lying"), ("🫨", "shaking"),
            ("🙂‍↔", "refusing"), ("🙂‍↕", "agreeing"), ("😌", "calm and relieved"), ("😔 ☹ 🙁", "sad"), ("😪 🫩", "tired"), ("🤒", "ill and weak"), ("🤕", "in pain"), ("🥵", "hot and out of breath"), ("🥶", "shivering with cold"),
            ("🥴", "woozy, slurring"), ("😵 😵‍💫", "dizzy"), ("🫠", "melting with embarrassment"), ("🤠", "cheerful, with a cowboy drawl"), ("🥸", "putting on a disguised voice"), ("😎", "cool and confident"), ("🤓", "nerdy and eager"),
            ("😕 🫤", "unsure"), ("😟", "worried"), ("😦 😧", "dismayed"), ("😳", "flustered"), ("🥺", "pleading"), ("😨", "frightened"), ("😰", "anxious"), ("😥 😓", "disheartened"), ("😖 😣", "struggling"),
            ("😡 👿", "furious"), ("😠 😾", "angry"), ("🤬", "shouting in rage"), ("😈", "mischievous"),
        };
        static readonly string[] Laughs = { "!giggles", "!laughs nervously", "!laughs", "!laughs hard", "!bursts out laughing" };      // (weakest first)

        static Dictionary<string, string> _of;
        static string Bare(string s) => s.Replace("️", "");
        /// <summary>What a face does or feels; null for a picture that is no face.</summary>
        static string Act(char packed)
        {
            if (_of == null) { _of = new Dictionary<string, string>(System.StringComparer.Ordinal); foreach (var (faces, act) in Acts) foreach (var f in faces.Split(' ')) _of[Bare(f)] = act; }
            return _of.TryGetValue(Bare(Emoji.Plain(packed)), out var a) ? a : null;
        }

        /// <summary>The line for a voice that acts: words, and [what the faces mean] where it belongs. Empty: nothing to say or do.</summary>
        public static string Line(string text)
        {
            var p = Emoji.Pack(text); var sb = new StringBuilder(); int start = 0; bool words = false, mood = false, anyWords = false, noise = false, ended = false, fresh = false;
            for (int i = 0; i < p.Length; i++)
            {
                char c = p[i];
                if (Emoji.Is(c))
                {
                    // all the faces that stand together
                    var run = new List<string>(); int last = i;
                    for (int k = i; k < p.Length && (Emoji.Is(p[k]) || char.IsWhiteSpace(p[k]) || Emoji.Leftover(p[k])); k++) if (Emoji.Is(p[k])) { last = k; var a = Act(p[k]); if (a != null && !run.Contains(a)) run.Add(a); }
                    i = last; sb.Append(' ');
                    // laughing till the tears come is laughing, and once is enough
                    var laugh = Laughs.LastOrDefault(run.Contains); if (laugh != null) run.RemoveAll(a => a != laugh && (Laughs.Contains(a) || a == "!sobs"));
                    int noises = 0;
                    foreach (var a in run)
                    {
                        if (a[0] == '!') { if (noises++ < 2) { sb.Append('[').Append(a, 1, a.Length - 1).Append("] "); noise = true; } continue; }
                        if (mood) continue; mood = true; string tag = "[" + a + "] ";      // (one mood to a sentence: the first)
                        if (words) sb.Insert(start, tag); else sb.Append(tag);
                    }
                    if (ended) fresh = true; continue;
                }
                if (Emoji.Leftover(c)) { sb.Append(' '); continue; }
                if (char.IsWhiteSpace(c)) { if (ended || c == '\n') fresh = true; }
                else if (c == '.' || c == '!' || c == '?') ended = !(c == '.' && i > 0 && p[i - 1] == '.');      // (trailing off... isn't an end)
                else
                {
                    if (fresh && words) { start = sb.Length; words = mood = false; }      // a new sentence: its own mood
                    ended = fresh = false; if (char.IsLetterOrDigit(c)) words = anyWords = true; else if (!words && sb.ToString(start, sb.Length - start).Trim().Length == 0) start = sb.Length;
                }
                sb.Append(c);
            }
            if (!anyWords && !noise) return "";      // (a smile alone makes no sound)
            var s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s{2,}", " "); return System.Text.RegularExpressions.Regex.Replace(s, @"\s+([,.!?;:])", "$1").Trim();
        }

        // ------------------------------------------------------------------ for checking (-tg-actingtest)

        public static int Check()
        {
            int wrong = 0; void Is(string line, string want) { var got = Line(line); bool ok = got == want; if (!ok) wrong++; Debug.Log($"[Acting] {(ok ? "ok" : "WRONG")}: \"{line}\" -> \"{got}\"{(ok ? "" : $", should be \"{want}\"")}"); }
            Is("that's so funny 😂", "that's so funny [laughs hard]"); Is("🤣🤣🤣", "[bursts out laughing]"); Is("no way 😂🤣😭 stop", "no way [bursts out laughing] stop"); Is("I miss you 😭", "I miss you [sobs]"); Is("wait 😆, what?", "wait [laughs], what?");
            Is("Get out of my kitchen! 😡", "[furious] Get out of my kitchen!"); Is("😡 Get out", "[furious] Get out"); Is("Hi there. You ate my cake 😠 Was it nice?", "Hi there. [angry] You ate my cake Was it nice?"); Is("We won! 🤩 See you later. 😢", "[amazed and excited] We won! See you later. [sniffles]");
            Is("well... I don't know 😕", "[unsure] well... I don't know"); Is("it costs 3.50 😳", "[flustered] it costs 3.50"); Is("[whispers] come here 😏", "[smug] [whispers] come here"); Is("love you ❤️👍", "love you"); Is("😊", ""); Is("❤️", ""); Is("plain words", "plain words"); Is("so tired 😮‍💨🥱", "so tired [sighs] [yawns]"); Is("", ""); Is("ha :joy:", "ha [laughs hard]");
            // every face the picker has, and every one written here is a picture the game knows
            foreach (var (faces, act) in Acts) foreach (var f in faces.Split(' ')) if (Emoji.In(f).Count != 1) { wrong++; Debug.Log($"[Acting] WRONG: {f} ({act}) isn't one emoji here"); }
            int known = 0; var none = new List<string>(); var list = Resources.Load<TextAsset>("Emoji/emoji_picker");
            foreach (var row in list.text.Split('\n')) { var q = row.Split('\t'); if (q.Length < 3 || q[1] != "0") continue; string e = string.Concat(q[0].Split('-').Select(h => char.ConvertFromUtf32(System.Convert.ToInt32(h, 16)))); var l = Emoji.In(e); if (l.Count == 1 && Act(l[0]) != null) known++; else none.Add(q[2]); }
            Debug.Log($"[Acting] {known} faces are acted; left out: {string.Join(", ", none)}"); Debug.Log("[Acting] done: " + (wrong == 0 ? "everything right" : wrong + " wrong")); return wrong;
        }
    }
}
