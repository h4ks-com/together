using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// How the diners look. They wear avatars put out for them on the host's computer: in Avatars\Diners (a folder for
    /// them) and the game's Avatars folder; never one that the host, a companion, the shopkeeper or the co-worker wears.
    /// With none there, no customers come (the Open sign says so). A handful are picked each session. Each is
    /// loaded once and kept out of sight as a pattern, and every diner wearing it is a copy (sharing its textures).
    /// Guests are sent each one once and keep it, so the next time it is there already.
    /// </summary>
    public static class Looks
    {
        public const int Most = 6;

        class Look { public string hash, file; public long stamp; public byte[] bytes; public AvatarBody pattern; public bool loading, asked, failed; }
        static readonly Dictionary<string, Look> _looks = new Dictionary<string, Look>();
        static readonly List<string> _pool = new List<string>();
        static bool _choosing;

        /// <summary>Bodies are shown in games with a screen (not in tests or a companion's own window).</summary>
        public static bool Shown => !Application.isBatchMode && !NetGame.Headless;

        public static string Folder => Path.Combine(NetGame.AvatarFolder, "Diners");
        static string Cache => Path.Combine(Application.persistentDataPath, "diners");

        /// <summary>The looks chosen this session (the host's), ready to be worn.</summary>
        public static IReadOnlyList<string> Pool => _pool;

        // ------------------------------------------------------------------ the host chooses

        /// <summary>A folder given to a test copy of the game (-tg-dinersdir), used instead of the two above.</summary>
        static string TestFolder
        {
            get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-dinersdir"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        }

        /// <summary>Every avatar file the diners could wear: only those put out for them (Avatars\Diners) or for anyone (the
        /// game's Avatars folder). Never the folders people's own avatars came from: those are personal, and a diner's
        /// file is sent to every guest. Not one somebody in the game wears, either.</summary>
        public static List<string> Candidates()
        {
            var folders = TestFolder != null ? new List<string> { TestFolder } : new List<string> { Folder, NetGame.AvatarFolder };
            var worn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Worn(string p) { if (!string.IsNullOrWhiteSpace(p)) { try { worn.Add(Path.GetFullPath(p)); } catch (Exception) { } } }
            var net = NetGame.Instance;
            if (net != null) Worn(net.avatarPath);
            for (int i = 0; i < AI.AiSpawner.Slots; i++) { var s = AI.AiSpawner.Slot(i); if (s != null) Worn(s.avatar); }
            foreach (var p in NpcDoc.All) Worn(p.avatar);
            var files = new List<string>();
            foreach (var f in folders.Where(f => !string.IsNullOrEmpty(f)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { if (Directory.Exists(f)) files.AddRange(Directory.GetFiles(f, "*.vrm")); } catch (Exception) { }
            }
            return files.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).Where(f => !worn.Contains(f)).ToList();
        }

        /// <summary>The host picks this session's looks (once): a few files, read on a thread.</summary>
        public static async void Choose()
        {
            if (_choosing || _pool.Count > 0) return;
            _choosing = true;
            try
            {
                try { Directory.CreateDirectory(Folder); } catch (Exception) { }
                var files = Candidates();
                var rnd = new System.Random();
                var picked = files.OrderBy(_ => rnd.Next()).Take(Most).ToList();
                foreach (var f in picked)
                {
                    try
                    {
                        var (bytes, hash) = await Task.Run(() => { var b = File.ReadAllBytes(f); using (var sha = SHA1.Create()) return (b, BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "")); });
                        if (bytes.Length > 80 * 1024 * 1024) continue;
                        if (!_looks.ContainsKey(hash)) _looks[hash] = new Look { hash = hash, file = f, bytes = bytes };
                        if (!_pool.Contains(hash)) _pool.Add(hash);
                    }
                    catch (Exception e) { Debug.LogWarning("[Restaurant] couldn't read a diner's avatar (" + Path.GetFileName(f) + "): " + e.Message); }
                }
                Debug.Log($"[Restaurant] diners' looks: {_pool.Count} picked of {files.Count} found ({string.Join(", ", picked.Select(Path.GetFileNameWithoutExtension))}). More go in {Folder}");
            }
            finally { _choosing = false; }
        }

        /// <summary>The test: as if no looks had been found.</summary>
        public static void ForgetForTest() { _pool.Clear(); }

        public static string Pick(System.Random rnd) => _pool.Count == 0 ? null : _pool[rnd.Next(_pool.Count)];

        // ------------------------------------------------------------------ a body to wear

        /// <summary>A body in this look, if it is ready (else it is fetched or loaded, and null for now).</summary>
        /// <summary>The host: a file one of the street's people wears is one of the looks (read on a thread, once),
        /// and this is its fingerprint. Null if it can't be read.</summary>
        public static async Task<string> Register(string file)
        {
            try
            {
                string full = Path.GetFullPath(file);
                var known = _looks.Values.FirstOrDefault(l => l.file != null && l.bytes != null && string.Equals(l.file, full, StringComparison.OrdinalIgnoreCase) && l.stamp == File.GetLastWriteTimeUtc(full).Ticks);
                if (known != null) return known.hash;
                long stamp = File.GetLastWriteTimeUtc(full).Ticks;
                var (bytes, hash) = await Task.Run(() => { var b = File.ReadAllBytes(full); using (var sha = SHA1.Create()) return (b, BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "")); });
                if (bytes.Length > 80 * 1024 * 1024) { Debug.LogWarning("[People] that avatar is too big to wear (over 80 MB): " + Path.GetFileName(full)); return null; }
                if (!_looks.TryGetValue(hash, out var look)) _looks[hash] = look = new Look { hash = hash };
                look.file = full; look.bytes = bytes; look.stamp = stamp;
                return hash;
            }
            catch (Exception e) { Debug.LogWarning("[People] couldn't read an avatar (" + Path.GetFileName(file) + "): " + e.Message); return null; }
        }

        /// <summary>A body in this look, if it is ready (else it is fetched or loaded, and null for now). force: even in
        /// a game with no screen (a test wants a body to check).</summary>
        public static AvatarBody BodyFor(string hash, string label, bool force = false)
        {
            if ((!Shown && !force) || string.IsNullOrEmpty(hash)) return null;
            if (!_looks.TryGetValue(hash, out var look)) _looks[hash] = look = new Look { hash = hash };
            if (look.failed) return null;
            if (look.pattern != null) return look.pattern.Copy(label);
            if (look.loading) return null;
            if (look.bytes == null)
            {
                string cached = Path.Combine(Cache, hash + ".vrm");
                if (File.Exists(cached)) { try { look.bytes = File.ReadAllBytes(cached); } catch (Exception) { } }
            }
            if (look.bytes == null)
            {
                var net = NetGame.Instance;
                if (!look.asked && net != null && net.InRoom && !net.IsHost) { look.asked = true; net.SendEnvelope(RelayProtocol.HostId, "rest.want", hash); }
                return null;
            }
            Load(look);
            return null;
        }

        static async void Load(Look look)
        {
            look.loading = true;
            try
            {
                var body = await AvatarBody.LoadAsync(look.bytes, "diner " + look.hash.Substring(0, 6));
                if (body == null) { look.failed = true; return; }
                body.KeepAsPattern();
                UnityEngine.Object.DontDestroyOnLoad(body.gameObject);
                look.pattern = body;
            }
            catch (Exception e) { look.failed = true; Debug.LogWarning("[Restaurant] a diner's avatar didn't load: " + e.Message); }
            finally { look.loading = false; }
        }

        // ------------------------------------------------------------------ guests are sent them

        /// <summary>The host: a guest wants a look's file.</summary>
        public static void Wanted(byte from, string hash)
        {
            var net = NetGame.Instance;
            if (net == null || !net.IsHost || hash == null || !_looks.TryGetValue(hash, out var look) || look.bytes == null) return;
            net.SendEnvelope(from, "rest.look", hash, look.bytes);
        }

        /// <summary>A guest: the host sent a look's file.</summary>
        public static void Arrived(string hash, byte[] bytes)
        {
            if (hash == null || bytes == null || bytes.Length == 0) return;
            if (!_looks.TryGetValue(hash, out var look)) _looks[hash] = look = new Look { hash = hash };
            look.bytes = bytes;
            if (HouseLayout.SaveEnabled)
                try { Directory.CreateDirectory(Cache); File.WriteAllBytes(Path.Combine(Cache, hash + ".vrm"), bytes); } catch (Exception) { }
        }
    }
}

