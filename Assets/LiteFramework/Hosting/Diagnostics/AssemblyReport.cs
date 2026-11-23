using System;
using System.Collections.Generic;
using System.Text;

namespace LiteFramework.Hosting.Diagnostics
{
    /// <summary>装配成功后发布的构造步骤快照；只供日志和诊断读取。</summary>
    public sealed class AssemblyReport
    {
        internal AssemblyReport(IReadOnlyList<string> steps)
        {
            if (steps == null) throw new ArgumentNullException(nameof(steps));
            var snapshot = new string[steps.Count];
            for (int i = 0; i < snapshot.Length; i++) snapshot[i] = steps[i];
            Steps = Array.AsReadOnly(snapshot);
        }

        /// <summary>已完成的单元名，顺序与线性组合根的构造顺序相同。</summary>
        public IReadOnlyList<string> Steps { get; }

        /// <summary>按构造顺序输出步骤（启动日志/调试控制台用）。</summary>
        public string ToText()
        {
            var text = new StringBuilder();
            text.Append("steps=").Append(Steps.Count).Append(':').Append(string.Join(",", Steps));
            return text.ToString();
        }
    }
}
