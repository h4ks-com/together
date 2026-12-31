using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// The host's book of who is who: each computer (its key) that has been in this house, and the names it has used. A
    /// name belongs to the first computer that came in with it; anyone else using it is turned away. The host's own name
    /// is always the host's. A computer that comes back with a new name keeps what it had (its money follows it), and
    /// its old names stay its own. The host can forget a computer (the phone's Room app), for a friend who lost theirs:
    /// their names are free again and the next computer to come in as them becomes them here.
    /// Kept in people.json beside the house (not in test copies).
    /// </summary>
    public static class People
    {
        [Serializable]
        public class Person
        {
            public string key, print, name, first, last;
            public List<string> names = new List<string>();
            public bool ai;
        }
        [Serializable] class Saved { public List<Person> people = new List<Person>(); }

        static Saved _book;
        static string FilePath => Path.Combine(Application.persistentDataPath, "people.json");

        static Saved Book
        {
            get
            {
                if (_book != null) return _book;
                _book = new Saved();
                try { if (Together.Build.HouseLayout.SaveEnabled && File.Exists(FilePath)) _book = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath)) ?? new Saved(); }
                catch (Exception e) { Debug.LogWarning("[People] couldn't read the book of who is who: " + e.Message); }
                return _book;
            }
        }

        static void Save()
        {
            if (!Together.Build.HouseLayout.SaveEnabled) return;
            using var savingHere = Hitches.Took("saving", "who is who"); try { File.WriteAllText(FilePath, JsonUtility.ToJson(Book, true)); }
            catch (Exception e) { Debug.LogWarning("[People] couldn't save the book of who is who: " + e.Message); }
        }

        static string Today => DateTime.Now.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        static bool Same(string a, string b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

        public static IReadOnlyList<Person> All => Book.people;
        public static Person ByPrint(string print) => Book.people.Find(p => p.print == print);
        /// <summary>Whose name this is (null: nobody's yet).</summary>
        public static Person Owner(string name) => Book.people.Find(p => p.names.Any(n => Same(n, name)));

        /// <summary>The host's own name is the host's: tied to this computer, whatever the book said before (her save
        /// copied to a new computer, say).</summary>
        public static void Mine(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || Identity.Print == null) return;
            Take(name, Identity.Public, Identity.Print, false, true);
        }

        /// <summary>Someone has shown the host their key: may they come in under this name? Null: yes (and the book now
        /// knows them); otherwise why not, in words for them. hostName: the host's own name, which nobody else may
        /// use. companionKey: the key the host's own game made for a companion of this name, if it brought her in.</summary>
        public static string Check(string name, string key, string hostName, string companionKey)
        {
            name = (name ?? "").Trim();
            string print = Identity.PrintOf(key);
            if (name.Length == 0) return "Your game didn't send a name.";
            if (Same(name, hostName)) return $"{name} is the host's own name. Choose another name (in the menu) and come in again.";
            bool myCompanion = companionKey != null && companionKey == key;
            var owner = Owner(name);
            if (owner != null && owner.print != print && !myCompanion)
                return $"Someone else is already known in this house as {name}, on another computer. Choose another name (in the menu) and come in again. (If it is you on a new computer, ask the host to forget your old one: phone, Room.)";
            Take(name, key, print, myCompanion, myCompanion);
            return null;
        }

        /// <summary>Ties a name to a computer (taking it from whoever had it, when force).</summary>
        static void Take(string name, string key, string print, bool ai, bool force)
        {
            var owner = Owner(name);
            if (owner != null && owner.print != print)
            {
                if (!force) return;
                owner.names.RemoveAll(n => Same(n, name));
                Debug.Log($"[People] {name} is now {print}'s (was {owner.print}'s)");
                if (owner.names.Count == 0) Book.people.Remove(owner);
                else if (Same(owner.name, name)) owner.name = owner.names[owner.names.Count - 1];
            }
            var p = ByPrint(print);
            if (p == null)
            {
                p = new Person { key = key, print = print, first = Today };
                Book.people.Add(p);
                Debug.Log($"[People] a new computer, {print}: {name}");
            }
            if (!p.names.Any(n => Same(n, name))) p.names.Add(name);
            string before = p.name;
            p.name = name;
            p.last = Today;
            p.ai |= ai;
            // a known computer with a new name: what it had follows it
            if (!string.IsNullOrEmpty(before) && !Same(before, name))
            {
                Debug.Log($"[People] {before} ({print}) is now called {name}: their money follows them");
                Together.Cooking.Wallet.Rename(before, name);
                Together.Love.Hearts.Rename(before, name);
            }
            Save();
        }

        /// <summary>Forgets a computer: its names are free again (what they had stays with the names).</summary>
        public static bool Forget(string print)
        {
            var p = ByPrint(print);
            if (p == null) return false;
            Book.people.Remove(p);
            Save();
            Debug.Log($"[People] forgot {p.name}'s computer {print} ({string.Join(", ", p.names)})");
            return true;
        }
    }
}
