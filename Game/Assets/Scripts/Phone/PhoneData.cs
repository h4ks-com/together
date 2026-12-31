using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// What a phone keeps between sessions, on this computer: the owner's profile and settings, every chat, and the
    /// photos, videos and voice notes. One folder per player name (an AI's copy of the game runs on the same computer as
    /// its player, and must not read or write their phone).
    /// </summary>
    public class PhoneData
    {
        public class Profile
        {
            public string status = "";
            public string picture = "";          // a gallery file name, or empty
        }

        public class Settings
        {
            public string theme = "sleek";       // sleek, cute, dark, light
            public string wallpaper = "aurora";  // a built-in wallpaper's name, or a gallery file name
            public string ringtone = "chime";
            public string caseColour = "#1d2333";
            public List<string> widgets = new List<string> { "clock", "money", "weather", "now" };
            public bool moneyWidgetGiven;        // phones saved before the bank had a widget are given it once; after that it is hers to turn off
            public bool doNotDisturb;
            public List<string> things = new List<string>();      // my inventory (Player/Inventory.cs reads it)
            public List<string> worn = new List<string>();      // what I had on, per house (Player/WornSave.cs puts it back on)
            public string streak = "";           // how my streak looks in flying shoes (Fly/Streak.cs reads it)
            public string wings = "";            // how my wings look and move, whichever pair I put on (Fly/WingLook.cs reads it)
            public float radioVolume = 0.6f;     // how loud I have the radio on my phone (Media/PocketRadio.cs)
        }

        public class Message
        {
            public string id = Guid.NewGuid().ToString("N");
            public string from = "";             // sender's name
            public string kind = "text";         // text, photo, video, voice, system
            public string text = "";
            public string media = "";            // file name in the media folder
            public double time;                  // unix seconds
            public float seconds;                // voice/video length
            public Dictionary<string, string> reactions = new Dictionary<string, string>();
            public bool read;
        }

        public class Thread
        {
            public string id = "";               // a person's name, or "group:<guid>"
            public string title = "";
            public List<string> members = new List<string>();   // everyone in it, me included
            public List<Message> messages = new List<Message>();
            public bool IsGroup => id.StartsWith("group:");
        }

        public class MediaItem
        {
            public string file = "";
            public string kind = "photo";        // photo, video, voice
            public double time;
            public string from = "";             // taken by me, or received from someone
            public float seconds;
            public bool favourite;
        }

        public class Saved
        {
            public Profile profile = new Profile();
            public Settings settings = new Settings();
            public List<Thread> threads = new List<Thread>();
            public List<MediaItem> gallery = new List<MediaItem>();
            public List<string> callLog = new List<string>();     // "time|who|in/out/missed|seconds"
        }

        public readonly string Owner;
        public readonly string Folder;
        public string MediaFolder => Path.Combine(Folder, "media");
        public Saved S = new Saved();
        float _dirtyAt = -1;

        public PhoneData(string owner)
        {
            Owner = string.IsNullOrWhiteSpace(owner) ? "Player" : owner.Trim();
            string safe = new string(Owner.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
            if (safe.Length == 0) safe = "player";
            Folder = Path.Combine(Application.persistentDataPath, "phone", safe.ToLowerInvariant());
            Directory.CreateDirectory(MediaFolder);
            Load();
        }

        string FilePath => Path.Combine(Folder, "phone.json");

        void Load()
        {
            try
            {
                if (File.Exists(FilePath)) S = JsonConvert.DeserializeObject<Saved>(File.ReadAllText(FilePath), new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace }) ?? new Saved();
                if (S.settings != null) S.settings.widgets = (S.settings.widgets ?? new List<string>()).Distinct().ToList();
                if (S.settings != null && !S.settings.moneyWidgetGiven)
                {
                    if (!S.settings.widgets.Contains("money")) S.settings.widgets.Insert(Mathf.Min(1, S.settings.widgets.Count), "money");
                    S.settings.moneyWidgetGiven = true;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Phone] couldn't read the saved phone, starting fresh: " + e.Message); S = new Saved(); }
        }

        /// <summary>Asks for a save soon (many changes in a row are written once).</summary>
        public void Dirty() => _dirtyAt = Time.unscaledTime;

        public void SaveIfDirty(bool now = false)
        {
            if (_dirtyAt < 0 || (!now && Time.unscaledTime - _dirtyAt < 1f)) return;
            using var savingHere = Hitches.Took("saving", "the phone"); _dirtyAt = -1;
            try
            {
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(S, Formatting.Indented));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch (Exception e) { Debug.LogWarning("[Phone] couldn't save the phone: " + e.Message); }
        }

        public static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

        // ------------------------------------------------------------------ chats

        public Thread ThreadWith(string person)
        {
            var t = S.threads.FirstOrDefault(x => !x.IsGroup && x.id == person);
            if (t == null)
            {
                t = new Thread { id = person, title = person, members = new List<string> { Owner, person } };
                S.threads.Add(t);
                Dirty();
            }
            return t;
        }

        public Thread Group(string id, string title, IEnumerable<string> members)
        {
            var t = S.threads.FirstOrDefault(x => x.id == id);
            if (t == null) { t = new Thread { id = id }; S.threads.Add(t); }
            if (!string.IsNullOrEmpty(title)) t.title = title;
            if (members != null) t.members = members.Distinct().ToList();
            Dirty();
            return t;
        }

        public Thread Find(string threadId) => S.threads.FirstOrDefault(x => x.id == threadId);

        public Message Add(Thread t, Message m)
        {
            if (t.messages.Any(x => x.id == m.id)) return null;     // already have it
            t.messages.Add(m);
            if (t.messages.Count > 2000) t.messages.RemoveRange(0, t.messages.Count - 2000);
            Dirty();
            return m;
        }

        public Message FindMessage(string id, out Thread thread)
        {
            foreach (var t in S.threads)
            {
                var m = t.messages.FirstOrDefault(x => x.id == id);
                if (m != null) { thread = t; return m; }
            }
            thread = null;
            return null;
        }

        public int Unread => S.threads.Sum(t => t.messages.Count(m => !m.read && m.from != Owner));

        // ------------------------------------------------------------------ media

        /// <summary>Stores bytes as a new media file; returns its file name.</summary>
        public string StoreMedia(byte[] bytes, string extension, string kind, string from, float seconds = 0)
        {
            string name = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + extension;
            File.WriteAllBytes(Path.Combine(MediaFolder, name), bytes);
            S.gallery.Add(new MediaItem { file = name, kind = kind, time = Now, from = from, seconds = seconds });
            Dirty();
            return name;
        }

        public string MediaPath(string file)
        {
            if (string.IsNullOrEmpty(file) || file.Contains("..") || file.Contains("/") || file.Contains("\\")) return null;
            var p = Path.Combine(MediaFolder, file);
            return File.Exists(p) ? p : null;
        }

        public void DeleteMedia(string file)
        {
            var p = MediaPath(file);
            if (p != null) try { File.Delete(p); } catch (Exception) { }
            S.gallery.RemoveAll(g => g.file == file);
            Dirty();
        }
    }
}
