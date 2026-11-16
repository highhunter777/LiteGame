using LiteGame.App.Diagnostics.Logging;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using LiteFramework.Core.Logging;

namespace LiteGame.Battle.Session.Runtime
{
    /// <summary>必需释放逐项执行；后续诊断不能替换首异常对象与原始堆栈。</summary>
    internal sealed class BattleCleanup
    {
        private ExceptionDispatchInfo _first;
        private List<KeyValuePair<string, Exception>> _later;

        public BattleCleanup(Exception first = null)
        {
            if (first != null) _first = ExceptionDispatchInfo.Capture(first);
        }

        public bool Try(Action release, string resource)
        {
            try { release(); return true; }
            catch (Exception failure) { Record(resource, failure); return false; }
        }

        public void Record(string resource, Exception failure)
        {
            if (_first == null) _first = ExceptionDispatchInfo.Capture(failure);
            else
            {
                _later ??= new List<KeyValuePair<string, Exception>>();
                _later.Add(new KeyValuePair<string, Exception>(resource, failure));
            }
        }

        public void AttachDiagnostics()
        {
            if (_later == null) return;
            foreach (KeyValuePair<string, Exception> later in _later)
            {
                try { _first.SourceException.Data[later.Key] = later.Value; }
                catch (Exception attachmentFailure)
                {
                    // 连诊断日志也不得抢走原始释放异常。
                    try { Log.Error($"[Battle] 清理异常附加诊断失败（{later.Key}）:{attachmentFailure.Message}", GameLogTags.Battle); }
                    catch { }
                }
            }
            _later = null;
        }

        public void ThrowIfFailed()
        {
            AttachDiagnostics();
            _first?.Throw();
        }
    }
}
