using System;
using System.Collections.Generic;

namespace MNO.Multiplayer
{
    /// <summary>Cuts a large item into chunk messages.</summary>
    public static class Chunker
    {
        public const int MaxItem = 256 * 1024 * 1024;

        public static List<Chunk> Split(uint transferId, TransferKind kind, byte[] item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (item.Length > MaxItem) throw new ArgumentException("item too large");
            uint crc = StableHash.Crc32(item);
            int count = item.Length == 0 ? 1 : (item.Length + Chunk.MaxData - 1) / Chunk.MaxData;
            var list = new List<Chunk>(count);
            for (int i = 0; i < count; i++)
            {
                int off = i * Chunk.MaxData;
                int n = Math.Min(Chunk.MaxData, item.Length - off);
                var data = new byte[n];
                Buffer.BlockCopy(item, off, data, 0, n);
                list.Add(new Chunk
                {
                    TransferId = transferId, Transfer = kind, Index = (uint)i, Count = (uint)count,
                    TotalLength = (uint)item.Length, TotalCrc = crc, Data = data,
                });
            }
            return list;
        }
    }

    public enum ChunkResult
    {
        Accepted,
        Duplicate,
        Complete,
        /// <summary>The chunk does not fit the transfer it claims to belong to, or
        /// the finished item fails its checksum. The transfer is dropped.</summary>
        Rejected,
    }

    /// <summary>Puts one transfer back together. Chunks may arrive in any order and
    /// more than once. Memory is claimed only as data arrives, so a forged header
    /// cannot make the guest reserve a large buffer.</summary>
    public sealed class ChunkAssembler
    {
        private readonly int _maxItem;
        private bool _started;
        private uint _id, _count, _length, _crc;
        private TransferKind _kind;
        private byte[][] _parts;
        private uint _have;

        public ChunkAssembler(int maxItem = Chunker.MaxItem) { _maxItem = maxItem; }

        public bool IsComplete { get; private set; }
        public TransferKind Kind => _kind;
        public uint Received => _have;
        public uint Expected => _count;
        public byte[] Item { get; private set; }

        public void Reset()
        {
            _started = false; _parts = null; _have = 0; IsComplete = false; Item = null;
        }

        public ChunkResult Add(Chunk c)
        {
            if (IsComplete) return c.TransferId == _id ? ChunkResult.Duplicate : ChunkResult.Rejected;
            if (!_started)
            {
                if (c.Count == 0 || c.TotalLength > (uint)_maxItem) return ChunkResult.Rejected;
                uint expected = c.TotalLength == 0 ? 1 : (c.TotalLength + Chunk.MaxData - 1) / Chunk.MaxData;
                if (c.Count != expected) return ChunkResult.Rejected;
                _id = c.TransferId; _kind = c.Transfer; _count = c.Count; _length = c.TotalLength; _crc = c.TotalCrc;
                _parts = new byte[_count][];
                _started = true;
            }
            else if (c.TransferId != _id || c.Transfer != _kind || c.Count != _count || c.TotalLength != _length || c.TotalCrc != _crc)
            {
                return ChunkResult.Rejected;
            }

            if (c.Index >= _count) { Reset(); return ChunkResult.Rejected; }
            uint want = c.Index == _count - 1 ? _length - c.Index * Chunk.MaxData : Chunk.MaxData;
            if (c.Data == null || c.Data.Length != want) { Reset(); return ChunkResult.Rejected; }
            if (_parts[c.Index] != null) return ChunkResult.Duplicate;

            _parts[c.Index] = c.Data;
            _have++;
            if (_have < _count) return ChunkResult.Accepted;

            var item = new byte[_length];
            int off = 0;
            for (int i = 0; i < _parts.Length; i++)
            {
                Buffer.BlockCopy(_parts[i], 0, item, off, _parts[i].Length);
                off += _parts[i].Length;
            }
            if (StableHash.Crc32(item) != _crc) { Reset(); return ChunkResult.Rejected; }
            Item = item; _parts = null; IsComplete = true;
            return ChunkResult.Complete;
        }
    }
}
