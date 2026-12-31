using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Together.World
{
    /// <summary>The files the hidden towns come in (Art/world/towns/overmorrow_out.py, undertow_out.py): one packed block, read on another thread.</summary>
    sealed class Packed
    {
        readonly byte[] _b; int _at;
        public Packed(byte[] b, int at = 0) { _b = b; _at = at; }
        /// <summary>A file: how long it is unpacked, and then the packed block.</summary>
        public static Packed Open(byte[] file) => new Packed(Inflate(file, 4, BitConverter.ToInt32(file, 0)));
        public int Int() { int v = BitConverter.ToInt32(_b, _at); _at += 4; return v; }
        public float Float() { float v = BitConverter.ToSingle(_b, _at); _at += 4; return v; }
        public Vector3 Three() => new Vector3(Float(), Float(), Float());
        public int Small() => (sbyte)_b[_at++];
        public string Word() { int n = Int(); var s = System.Text.Encoding.UTF8.GetString(_b, _at, n); _at += n; return s; }
        public T[] Many<T>(int n, int size) where T : struct { var o = new T[n]; Buffer.BlockCopy(_b, _at, o, 0, n * size); _at += n * size; return o; }
        public byte[] Raw(int n) => Many<byte>(n, 1);
        /// <summary>Numbers written as how much each differs from the one before.</summary>
        public byte[] Steps(int n) { var o = Raw(n); for (int i = 1; i < n; i++) o[i] += o[i - 1]; return o; }
        public ushort[] Steps16(int n) { var o = new ushort[n]; int lo = _at, hi = _at + n, v = 0; for (int i = 0; i < n; i++) { int z = _b[lo + i] | _b[hi + i] << 8; v += (z >> 1) ^ -(z & 1); o[i] = (ushort)v; } _at += 2 * n; return o; }
        /// <summary>The corners of faces, each written as how many corners ago it was used for the first time (0: a new one).</summary>
        public int[] Since(int n) { int k = Small(), high = 0; var o = new int[n]; for (int i = 0; i < n; i++) { int d = 0; for (int q = 0; q < k; q++) d |= _b[_at + q * n + i] << (8 * q); o[i] = high - d; if (d == 0) high++; } _at += k * n; return o; }

        public static byte[] Inflate(byte[] file, int at, int length)
        {
            var o = new byte[length]; using (var z = new DeflateStream(new MemoryStream(file, at, file.Length - at), CompressionMode.Decompress)) { int n = 0; while (n < length) { int k = z.Read(o, n, length - n); if (k <= 0) throw new EndOfStreamException("a town's file ends too soon"); n += k; } } return o;
        }
    }
}
