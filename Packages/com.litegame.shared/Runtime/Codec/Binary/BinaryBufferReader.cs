using System;
using LiteSim.Determinism;

namespace LiteCodec.Binary
{
    /// <summary>
    /// 零分配小端二进制读取器（热路径快照解码专用；全边界安全校验，畸形/截断包返回 false 不抛异常）。
    /// </summary>
    public ref struct BinaryBufferReader
    {
        private readonly byte[] _buffer;
        private readonly int _end;
        private int _pos;

        public BinaryBufferReader(ArraySegment<byte> segment)
        {
            _buffer = segment.Array;
            _pos = segment.Offset;
            _end = segment.Array != null ? segment.Offset + segment.Count : 0;
        }

        public BinaryBufferReader(byte[] buffer, int offset, int count)
        {
            _buffer = buffer;
            _pos = offset;
            _end = buffer != null ? offset + count : 0;
        }

        public int Remaining => _end - _pos;

        public bool TryReadByte(out byte value)
        {
            if (_buffer == null || _pos + 1 > _end) { value = 0; return false; }
            value = _buffer[_pos++];
            return true;
        }

        public bool TryReadUInt16(out ushort value)
        {
            if (_buffer == null || _pos + 2 > _end) { value = 0; return false; }
            value = (ushort)(_buffer[_pos] | (_buffer[_pos + 1] << 8));
            _pos += 2;
            return true;
        }

        public bool TryReadUInt32(out uint value)
        {
            if (_buffer == null || _pos + 4 > _end) { value = 0; return false; }
            value = (uint)_buffer[_pos]
                | ((uint)_buffer[_pos + 1] << 8)
                | ((uint)_buffer[_pos + 2] << 16)
                | ((uint)_buffer[_pos + 3] << 24);
            _pos += 4;
            return true;
        }

        public bool TryReadInt32(out int value)
        {
            if (!TryReadUInt32(out uint u)) { value = 0; return false; }
            value = (int)u;
            return true;
        }

        public bool TryReadUInt64(out ulong value)
        {
            if (_buffer == null || _pos + 8 > _end) { value = 0; return false; }
            value = (ulong)_buffer[_pos]
                | ((ulong)_buffer[_pos + 1] << 8)
                | ((ulong)_buffer[_pos + 2] << 16)
                | ((ulong)_buffer[_pos + 3] << 24)
                | ((ulong)_buffer[_pos + 4] << 32)
                | ((ulong)_buffer[_pos + 5] << 40)
                | ((ulong)_buffer[_pos + 6] << 48)
                | ((ulong)_buffer[_pos + 7] << 56);
            _pos += 8;
            return true;
        }

        public bool TryReadInt64(out long value)
        {
            if (!TryReadUInt64(out ulong u)) { value = 0; return false; }
            value = (long)u;
            return true;
        }

        public bool TryReadFloat(out float value)
        {
            if (!TryReadInt32(out int bits)) { value = 0f; return false; }
            value = BitMath.FromBits(bits);
            return true;
        }

        public bool TryReadVector3(out SimVector3 value)
        {
            if (!TryReadFloat(out float x) || !TryReadFloat(out float y) || !TryReadFloat(out float z))
            {
                value = default;
                return false;
            }
            value = new SimVector3(x, y, z);
            return true;
        }
    }
}
