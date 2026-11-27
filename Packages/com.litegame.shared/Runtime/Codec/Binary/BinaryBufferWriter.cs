using System;
using LiteSim.Determinism;

namespace LiteCodec.Binary
{
    /// <summary>
    /// 复用缓冲的小端二进制写入器（热路径快照编码专用，运行期零分配；浮点按 IEEE 754 位型精确写入）。
    /// </summary>
    public sealed class BinaryBufferWriter
    {
        private byte[] _buffer;
        private int _pos;

        public BinaryBufferWriter(int initialCapacity = 512)
        {
            _buffer = new byte[Math.Max(64, initialCapacity)];
        }

        public int Length => _pos;
        public int Capacity => _buffer.Length;

        public void Reset() => _pos = 0;

        public ArraySegment<byte> AsSegment() => new ArraySegment<byte>(_buffer, 0, _pos);

        public byte[] ToArray()
        {
            var copy = new byte[_pos];
            Buffer.BlockCopy(_buffer, 0, copy, 0, _pos);
            return copy;
        }

        public void WriteByte(byte v)
        {
            Ensure(1);
            _buffer[_pos++] = v;
        }

        public void WriteUInt16(ushort v)
        {
            Ensure(2);
            _buffer[_pos++] = (byte)(v & 0xFF);
            _buffer[_pos++] = (byte)((v >> 8) & 0xFF);
        }

        public void WriteInt32(int v) => WriteUInt32((uint)v);

        public void WriteUInt32(uint v)
        {
            Ensure(4);
            _buffer[_pos++] = (byte)(v & 0xFFu);
            _buffer[_pos++] = (byte)((v >> 8) & 0xFFu);
            _buffer[_pos++] = (byte)((v >> 16) & 0xFFu);
            _buffer[_pos++] = (byte)((v >> 24) & 0xFFu);
        }

        public void WriteInt64(long v) => WriteUInt64((ulong)v);

        public void WriteUInt64(ulong v)
        {
            Ensure(8);
            _buffer[_pos++] = (byte)(v & 0xFFul);
            _buffer[_pos++] = (byte)((v >> 8) & 0xFFul);
            _buffer[_pos++] = (byte)((v >> 16) & 0xFFul);
            _buffer[_pos++] = (byte)((v >> 24) & 0xFFul);
            _buffer[_pos++] = (byte)((v >> 32) & 0xFFul);
            _buffer[_pos++] = (byte)((v >> 40) & 0xFFul);
            _buffer[_pos++] = (byte)((v >> 48) & 0xFFul);
            _buffer[_pos++] = (byte)((v >> 56) & 0xFFul);
        }

        public void WriteFloat(float v) => WriteInt32(BitMath.Bits(v));

        public void WriteVector3(in SimVector3 v)
        {
            WriteFloat(v.X);
            WriteFloat(v.Y);
            WriteFloat(v.Z);
        }

        private void Ensure(int extra)
        {
            int needed = _pos + extra;
            if (needed <= _buffer.Length) return;
            int next = _buffer.Length;
            while (next < needed) next *= 2;
            Array.Resize(ref _buffer, next);
        }
    }
}
