using System;

namespace LiteSim.Determinism
{
    /// <summary>
    /// 面向封闭枚举的无状态静态分派表基座：
    /// 构造期一次性注册并校验覆盖完整性（缺项即抛），运行期 O(1) 数组下标调用，零分配、零虚调用、零静态可变态。
    /// </summary>
    public sealed class StaticTable<TKey, THandler>
        where TKey : unmanaged, Enum
        where THandler : class
    {
        private readonly THandler[] _entries;
        private readonly int _minKey;

        private StaticTable(THandler[] entries, int minKey)
        {
            _entries = entries;
            _minKey = minKey;
        }

        public THandler Get(TKey key)
        {
            int idx = Convert.ToInt32(key) - _minKey;
            if ((uint)idx >= (uint)_entries.Length || _entries[idx] == null)
                throw new InvalidOperationException($"StaticTable<{typeof(TKey).Name}> 缺少已注册处理器: {key}");
            return _entries[idx];
        }

        public bool TryGet(TKey key, out THandler handler)
        {
            int idx = Convert.ToInt32(key) - _minKey;
            if ((uint)idx < (uint)_entries.Length && _entries[idx] != null)
            {
                handler = _entries[idx];
                return true;
            }
            handler = null;
            return false;
        }

        public static Builder CreateBuilder() => new Builder();

        public sealed class Builder
        {
            private readonly int _min;
            private readonly int _max;
            private readonly TKey[] _allKeys;
            private readonly THandler[] _slots;

            internal Builder()
            {
                Array values = Enum.GetValues(typeof(TKey));
                if (values.Length == 0)
                    throw new InvalidOperationException($"枚举 {typeof(TKey).Name} 为空，无法构建 StaticTable");

                _allKeys = new TKey[values.Length];
                int min = int.MaxValue;
                int max = int.MinValue;
                for (int i = 0; i < values.Length; i++)
                {
                    TKey k = (TKey)values.GetValue(i);
                    _allKeys[i] = k;
                    int iv = Convert.ToInt32(k);
                    if (iv < min) min = iv;
                    if (iv > max) max = iv;
                }
                if (max - min > 1024)
                    throw new InvalidOperationException($"枚举 {typeof(TKey).Name} 值跨度过大（{min}..{max}），不适合静态数组分派");

                _min = min;
                _max = max;
                _slots = new THandler[max - min + 1];
            }

            public Builder Register(TKey key, THandler handler)
            {
                if (handler == null) throw new ArgumentNullException(nameof(handler));
                int idx = Convert.ToInt32(key) - _min;
                if (_slots[idx] != null)
                    throw new InvalidOperationException($"StaticTable<{typeof(TKey).Name}> 重复注册: {key}");
                _slots[idx] = handler;
                return this;
            }

            /// <summary>校验全部枚举项均已注册（或显式豁免），构建只读分派表。</summary>
            public StaticTable<TKey, THandler> Build(bool requireExhaustive = true)
            {
                if (requireExhaustive)
                {
                    for (int i = 0; i < _allKeys.Length; i++)
                    {
                        int idx = Convert.ToInt32(_allKeys[i]) - _min;
                        if (_slots[idx] == null)
                            throw new InvalidOperationException($"StaticTable<{typeof(TKey).Name}> 缺失枚举处理器: {_allKeys[i]}");
                    }
                }
                var copy = new THandler[_slots.Length];
                Array.Copy(_slots, copy, _slots.Length);
                return new StaticTable<TKey, THandler>(copy, _min);
            }
        }
    }
}
