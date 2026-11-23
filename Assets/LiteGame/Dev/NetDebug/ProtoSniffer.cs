#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LiteGame.Dev.NetDebug
{
    public enum SniffDirection : byte
    {
        Outbound = 0,
        Inbound = 1,
    }

    public readonly struct SniffedPacket
    {
        public readonly long TimestampMs;
        public readonly SniffDirection Direction;
        public readonly string PacketName;
        public readonly int ByteLength;
        public readonly string SanitizedSummary;

        public SniffedPacket(long timestampMs, SniffDirection direction, string packetName, int byteLength, string sanitizedSummary)
        {
            TimestampMs = timestampMs;
            Direction = direction;
            PacketName = packetName ?? string.Empty;
            ByteLength = byteLength;
            SanitizedSummary = sanitizedSummary ?? string.Empty;
        }
    }

    /// <summary>只读协议收发观测缓冲：不改包、不持连接，输出自动过滤密钥/票据/令牌等敏感字段。</summary>
    public sealed class ProtoSniffer
    {
        private static readonly Regex CredentialPattern = new Regex(
            @"(?i)\b(token|ticket|secret|password|key|authorization)\s*[:=]\s*[^\s,;""']+",
            RegexOptions.Compiled);

        private readonly object _gate = new object();
        private readonly SniffedPacket[] _ring;
        private int _head;
        private int _count;
        private bool _enabled;

        public ProtoSniffer(int capacity = 256)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _ring = new SniffedPacket[capacity];
        }

        public bool Enabled
        {
            get { lock (_gate) return _enabled; }
            set { lock (_gate) _enabled = value; }
        }

        public void Record(SniffDirection direction, string packetName, int byteLength, string rawSummary, long timestampMs)
        {
            lock (_gate)
            {
                if (!_enabled) return;
                string safe = RedactCredentials(rawSummary);
                _ring[_head] = new SniffedPacket(timestampMs, direction, packetName, byteLength, safe);
                _head = (_head + 1) % _ring.Length;
                if (_count < _ring.Length) _count++;
            }
        }

        public IReadOnlyList<SniffedPacket> TakeSnapshot()
        {
            lock (_gate)
            {
                if (_count == 0) return Array.Empty<SniffedPacket>();
                var list = new SniffedPacket[_count];
                int start = (_head - _count + _ring.Length) % _ring.Length;
                for (int i = 0; i < _count; i++)
                    list[i] = _ring[(start + i) % _ring.Length];
                return list;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                Array.Clear(_ring, 0, _ring.Length);
                _head = 0;
                _count = 0;
            }
        }

        public static string RedactCredentials(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return CredentialPattern.Replace(text, "$1=[REDACTED]");
        }
    }
}
#endif
