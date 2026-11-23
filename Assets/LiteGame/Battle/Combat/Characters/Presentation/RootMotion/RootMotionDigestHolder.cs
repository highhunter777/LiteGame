using System.Threading;

namespace LiteGame.Battle.Combat.Characters.Presentation.RootMotion
{
    /// <summary>
    /// 根位移内容摘要的持有者：容器装配期注册，对局装载 RootMotionCatalog 成功后由视图装配件写入摘要。
    /// </summary>
    public sealed class RootMotionDigestHolder
    {
        private string _digest = string.Empty;

        /// <summary>当前摘要（64 位小写十六进制；未装载 = 空字符串）。</summary>
        public string Digest => Volatile.Read(ref _digest);

        /// <summary>登记已装载产物的摘要（null 归一为空字符串）。</summary>
        public void Set(string digest)
        {
            Volatile.Write(ref _digest, digest ?? string.Empty);
        }
    }
}
