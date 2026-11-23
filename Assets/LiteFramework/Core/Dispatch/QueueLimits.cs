using System;
using System.Collections.Generic;

namespace LiteFramework.Core.Dispatch
{
    /// <summary>
    /// 有界队列的共享缺省（命令总线 / 事件中心同口径）：两处"入队超限丢弃并计数"的排障语义一致，
    /// 容量缺省不应各写一份 256。单实例若需不同上限仍可经属性在装配面设置。
    /// </summary>
    public static class QueueLimits
    {
        /// <summary>排队上限缺省（超出丢弃并计数）。</summary>
        public const int DefaultCapacity = 256;
    }

    /// <summary>单线程有界帧队列：只扫描 Tick 开始时的队列长度，派发中的新项留到下一帧。</summary>
    internal sealed class FrameDispatchQueue<T>
    {
        private const int InitialCapacity = 16;
        private readonly Queue<Pending> _queue = new Queue<Pending>(InitialCapacity);
        private readonly Action<T> _dispatch;
        private long _tick;

        public int Capacity { get; }
        public int Count => _queue.Count;

        internal FrameDispatchQueue(int capacity, Action<T> dispatch)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            Capacity = capacity;
            _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
        }

        /// <summary>容量满时拒绝新项；最小延迟、丢弃计数与日志由调用方的语义契约决定。</summary>
        internal bool TryEnqueue(T value, int delayFrames)
        {
            if (_queue.Count >= Capacity) return false;
            _queue.Enqueue(new Pending(_tick + delayFrames, value));
            return true;
        }

        internal void Tick()
        {
            _tick++;
            int count = _queue.Count;
            for (int i = 0; i < count; i++)
            {
                Pending pending = _queue.Dequeue();
                if (pending.DueTick > _tick)
                {
                    _queue.Enqueue(pending);
                    continue;
                }
                _dispatch(pending.Value);
            }
        }

        internal void Clear() => _queue.Clear();

        private readonly struct Pending
        {
            internal readonly long DueTick;
            internal readonly T Value;

            internal Pending(long dueTick, T value)
            {
                DueTick = dueTick;
                Value = value;
            }
        }
    }

}
