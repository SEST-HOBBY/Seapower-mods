using System;
using System.Text;

namespace MNO.Multiplayer
{
    /// <summary>Thrown when a received message is cut short, too long or malformed.
    /// Network input is untrusted: every read is bounds-checked and never throws
    /// anything else.</summary>
    public sealed class WireException : Exception
    {
        public WireException(string message) : base(message) { }
    }

    /// <summary>Little-endian writer over a growing buffer. Layouts are fixed per
    /// message and never depend on the machine, the culture or the runtime.</summary>
    public sealed class WireWriter
    {
        private byte[] _buf;
        private int _len;

        public WireWriter(int capacity = 256) { _buf = new byte[capacity < 16 ? 16 : capacity]; }

        public int Length => _len;

        private void Need(int n)
        {
            if (_len + n <= _buf.Length) return;
            int size = _buf.Length * 2;
            while (size < _len + n) size *= 2;
            Array.Resize(ref _buf, size);
        }

        public void U8(byte v) { Need(1); _buf[_len++] = v; }
        public void Bool(bool v) { U8(v ? (byte)1 : (byte)0); }
        public void U16(ushort v) { Need(2); _buf[_len++] = (byte)v; _buf[_len++] = (byte)(v >> 8); }
        public void I16(short v) { U16((ushort)v); }
        public void U32(uint v) { Need(4); for (int i = 0; i < 4; i++) _buf[_len++] = (byte)(v >> (8 * i)); }
        public void I32(int v) { U32((uint)v); }
        public void U64(ulong v) { Need(8); for (int i = 0; i < 8; i++) _buf[_len++] = (byte)(v >> (8 * i)); }
        public void I64(long v) { U64((ulong)v); }

        /// <summary>Unsigned LEB128, 1 to 5 bytes.</summary>
        public void VarU32(uint v)
        {
            while (v >= 0x80) { U8((byte)(v | 0x80)); v >>= 7; }
            U8((byte)v);
        }

        public void Bytes(byte[] data, int offset, int count)
        {
            Need(count);
            Buffer.BlockCopy(data, offset, _buf, _len, count);
            _len += count;
        }

        /// <summary>Length-prefixed bytes.</summary>
        public void Blob(byte[] data)
        {
            if (data == null) { VarU32(0); return; }
            VarU32((uint)data.Length);
            Bytes(data, 0, data.Length);
        }

        /// <summary>Length-prefixed UTF-8.</summary>
        public void Str(string s)
        {
            Blob(s == null ? null : Encoding.UTF8.GetBytes(s));
        }

        public byte[] ToArray()
        {
            var r = new byte[_len];
            Buffer.BlockCopy(_buf, 0, r, 0, _len);
            return r;
        }
    }

    /// <summary>Bounds-checked little-endian reader.</summary>
    public sealed class WireReader
    {
        private readonly byte[] _buf;
        private int _pos;
        private readonly int _end;

        public WireReader(byte[] data) : this(data, 0, data == null ? 0 : data.Length) { }

        public WireReader(byte[] data, int offset, int count)
        {
            if (data == null) throw new WireException("no data");
            if (offset < 0 || count < 0 || offset + count > data.Length) throw new WireException("bad range");
            _buf = data; _pos = offset; _end = offset + count;
        }

        public int Remaining => _end - _pos;

        private void Need(int n)
        {
            if (n < 0 || _end - _pos < n) throw new WireException("message cut short");
        }

        public byte U8() { Need(1); return _buf[_pos++]; }

        public bool Bool()
        {
            byte b = U8();
            if (b > 1) throw new WireException("bad flag");
            return b == 1;
        }

        public ushort U16() { Need(2); ushort v = (ushort)(_buf[_pos] | (_buf[_pos + 1] << 8)); _pos += 2; return v; }
        public short I16() { return (short)U16(); }

        public uint U32()
        {
            Need(4);
            uint v = 0;
            for (int i = 0; i < 4; i++) v |= (uint)_buf[_pos++] << (8 * i);
            return v;
        }

        public int I32() { return (int)U32(); }

        public ulong U64()
        {
            Need(8);
            ulong v = 0;
            for (int i = 0; i < 8; i++) v |= (ulong)_buf[_pos++] << (8 * i);
            return v;
        }

        public long I64() { return (long)U64(); }

        public uint VarU32()
        {
            uint v = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = U8();
                if (shift == 28 && b > 0x0F) throw new WireException("number too large");
                v |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return v;
            }
            throw new WireException("number too long");
        }

        public byte[] Blob(int max)
        {
            uint n = VarU32();
            if (n > (uint)max) throw new WireException("field too long");
            Need((int)n);
            var r = new byte[n];
            Buffer.BlockCopy(_buf, _pos, r, 0, (int)n);
            _pos += (int)n;
            return r;
        }

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public string Str(int maxBytes)
        {
            byte[] b = Blob(maxBytes);
            try { return StrictUtf8.GetString(b); }
            catch (ArgumentException) { throw new WireException("bad text"); }
        }

        public void ExpectEnd()
        {
            if (_pos != _end) throw new WireException("extra bytes after message");
        }
    }

    /// <summary>Hashes that give the same answer on every machine and runtime.</summary>
    public static class StableHash
    {
        private static readonly uint[] CrcTable = MakeCrcTable();

        private static uint[] MakeCrcTable()
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[i] = c;
            }
            return t;
        }

        /// <summary>CRC-32 (IEEE), as zip and PNG use it.</summary>
        public static uint Crc32(byte[] data, int offset, int count)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = 0; i < count; i++) c = CrcTable[(c ^ data[offset + i]) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }

        public static uint Crc32(byte[] data) { return Crc32(data, 0, data.Length); }

        /// <summary>FNV-1a, 64 bit.</summary>
        public static ulong Fnv64(byte[] data)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                for (int i = 0; i < data.Length; i++) { h ^= data[i]; h *= 1099511628211UL; }
                return h;
            }
        }
    }
}
