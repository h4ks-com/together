using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Who this computer is: a secret key made on it the first time the game runs, kept in a file that never leaves it.
    /// Coming into a room, the game shows the host it holds the key: the host sends a fresh random number, and the game
    /// signs it (with its name) and sends the public half of the key. The host ties each name to the first computer that
    /// used it (People), so a second "Valerie" from another computer is turned away. Nobody learns the secret half (not
    /// the host, the relay or the other players), so it can't be copied from anything that goes over the network; only
    /// someone who copied the file itself off this computer could pass as it.
    /// AI companions have keys of their own, made and kept by the game that brings them in (in its ai folder); test
    /// copies get one for that run only, so they never touch the real one.
    /// </summary>
    public static class Identity
    {
        [Serializable] class KeyFile { public string n, e, d, p, q, dp, dq, iq; public string made; }

        static Task<RSA> _key;
        static string _public, _print;
        /// <summary>Where the key is kept (null: made for this run only).</summary>
        public static string File { get; private set; }

        /// <summary>This computer's key, for a player: made the first time, kept after.</summary>
        public static string ComputerFile => Path.Combine(Application.persistentDataPath, "identity", "this-computer.key");

        /// <summary>Where the game that brings a companion in keeps her key.</summary>
        public static string CompanionFile(string name) => Path.Combine(Application.persistentDataPath, "ai", "keys", Safe(name) + ".key");

        static string Safe(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").Trim().ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.Length == 0 ? "companion" : sb.ToString();
        }

        /// <summary>Starts reading the key (or making it, which takes a second or two) on a thread. file null: a key for
        /// this run only (test copies; smaller, so it is quick to make).</summary>
        public static void Begin(string file)
        {
            if (_key != null) return;
            File = file;
            _key = Task.Run(() => Load(file));
            _key.ContinueWith(t => Debug.LogWarning("[Identity] couldn't read or make this computer's key: " + t.Exception?.GetBaseException().Message), TaskContinuationOptions.OnlyOnFaulted);
        }

        public static bool Ready => _key != null && _key.IsCompleted && !_key.IsFaulted;

        static RSA Load(string file)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            if (file != null && System.IO.File.Exists(file))
            {
                var k = JsonUtility.FromJson<KeyFile>(System.IO.File.ReadAllText(file));
                var rsa = New(0);
                rsa.ImportParameters(new RSAParameters
                {
                    Modulus = B(k.n), Exponent = B(k.e), D = B(k.d), P = B(k.p), Q = B(k.q), DP = B(k.dp), DQ = B(k.dq), InverseQ = B(k.iq),
                });
                Remember(rsa);
                Debug.Log($"[Identity] this {(file == ComputerFile ? "computer's" : "companion's")} key is {_print} (read in {clock.ElapsedMilliseconds} ms)");
                return rsa;
            }
            var made = New(file != null ? 2048 : 1024);
            var x = made.ExportParameters(true);
            Remember(made);
            if (file != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var kf = new KeyFile
                {
                    n = S(x.Modulus), e = S(x.Exponent), d = S(x.D), p = S(x.P), q = S(x.Q), dp = S(x.DP), dq = S(x.DQ), iq = S(x.InverseQ),
                    made = DateTime.Now.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                };
                string tmp = file + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".new";
                System.IO.File.WriteAllText(tmp, JsonUtility.ToJson(kf, true));
                if (System.IO.File.Exists(file))
                {
                    // another copy of the game made one meanwhile: that one is this computer's
                    System.IO.File.Delete(tmp);
                    return Load(file);
                }
                System.IO.File.Move(tmp, file);
                Debug.Log($"[Identity] made a new key {_print} in {clock.ElapsedMilliseconds} ms, kept in {file}");
            }
            else Debug.Log($"[Identity] a key for this run only: {_print} (made in {clock.ElapsedMilliseconds} ms)");
            return made;
        }

        static RSA New(int bits)
        {
            var rsa = bits > 0 ? new RSACryptoServiceProvider(bits) : new RSACryptoServiceProvider();
            rsa.PersistKeyInCsp = false;      // never into the system's own key store: the file is the only copy
            return rsa;
        }

        static void Remember(RSA rsa)
        {
            var pub = rsa.ExportParameters(false);
            _public = PublicText(pub.Modulus, pub.Exponent);
            _print = PrintOf(_public);
        }

        static byte[] B(string s) => string.IsNullOrEmpty(s) ? null : Convert.FromBase64String(s);
        static string S(byte[] b) => b == null ? "" : Convert.ToBase64String(b);
        static string PublicText(byte[] modulus, byte[] exponent) => S(modulus) + "." + S(exponent);

        /// <summary>The public half of this computer's key, as sent to hosts.</summary>
        public static string Public => Ready ? _public : null;
        /// <summary>A short name for this computer's key (the same for the same computer, everywhere).</summary>
        public static string Print => Ready ? _print : null;

        /// <summary>A short name for a public key: 16 letters of its SHA-256.</summary>
        public static string PrintOf(string publicKey)
        {
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(publicKey ?? ""));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>What a player signs to show the host it is them: the host's fresh number, with their name, so the
        /// proof can't be used for another name or another time.</summary>
        static byte[] Signed(string name, byte[] nonce)
        {
            var words = Encoding.UTF8.GetBytes("Together: this is me|" + (name ?? "").Trim() + "|");
            var all = new byte[words.Length + nonce.Length];
            Buffer.BlockCopy(words, 0, all, 0, words.Length);
            Buffer.BlockCopy(nonce, 0, all, words.Length, nonce.Length);
            return all;
        }

        /// <summary>Signs the host's number with this computer's key (waits for the key if it is still being made).</summary>
        public static async Task<byte[]> Sign(string name, byte[] nonce)
        {
            var rsa = await _key;
            var data = Signed(name, nonce);
            return await Task.Run(() => { lock (rsa) return rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); });
        }

        /// <summary>The host checks a proof: this public key signed this number with this name.</summary>
        public static bool Verify(string publicKey, string name, byte[] nonce, byte[] signature)
        {
            try
            {
                var parts = (publicKey ?? "").Split('.');
                if (parts.Length != 2 || signature == null || signature.Length == 0) return false;
                var modulus = B(parts[0]);
                if (modulus == null || modulus.Length < 128 || modulus.Length > 1024) return false;      // 1024 to 8192 bits
                using (var rsa = New(0))
                {
                    rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = B(parts[1]) });
                    return rsa.VerifyData(Signed(name, nonce), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }
            }
            catch (Exception e)
            {
                Debug.Log("[Identity] a proof that couldn't be read: " + e.Message);
                return false;
            }
        }

        /// <summary>The public half of a key kept in a file (the host reads its own companions' keys, to know them).</summary>
        public static string PublicOfFile(string file)
        {
            try
            {
                if (!System.IO.File.Exists(file)) return null;
                var k = JsonUtility.FromJson<KeyFile>(System.IO.File.ReadAllText(file));
                return string.IsNullOrEmpty(k.n) ? null : k.n + "." + k.e;
            }
            catch (Exception) { return null; }
        }

        /// <summary>A fresh random number for someone to sign.</summary>
        public static byte[] Nonce()
        {
            var b = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return b;
        }
    }
}
