using System.Threading;
using System.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using System;

namespace LiteFramework.Services.IO
{
    /// <summary>
    /// 本地持久化端口（B0/B1）：路径安全 + 文本/字节/JSON 读写 + 目录与磁盘余量。
    /// </summary>
    public interface IFileStore
    {
        string PathOf(string first, string second);
        string PathOf(params string[] parts);

        bool Exists(string relPath);
        string ReadAllText(string relPath);
        byte[] ReadAllBytes(string relPath);
        void WriteAllText(string relPath, string content);
        void WriteAllBytes(string relPath, byte[] bytes);
        void AppendAllBytes(string relPath, byte[] bytes);
        void Delete(string relPath);
        long GetFileLength(string relPath);

        string[] GetFiles(string relDir);
        string[] GetFilesRecursive(string relDir);
        bool DirectoryExists(string relDir);
        void DeleteDirectory(string relDir);

        void WriteJson<T>(string relPath, T value);
        T ReadJson<T>(string relPath);
        bool TryReadJson<T>(string relPath, out T value, out string detail);

        Task WriteAllTextAsync(string relPath, string content, CancellationToken ct = default);
        Task<string> ReadAllTextAsync(string relPath, CancellationToken ct = default);
        Task WriteJsonAsync<T>(string relPath, T value, CancellationToken ct = default);
        Task<T> ReadJsonAsync<T>(string relPath, CancellationToken ct = default);

        long GetAvailableBytes(string relDir);
        long WriteProbe(string relDir, int blockBytes = 4 * 1024 * 1024, long capBytes = 512L * 1024 * 1024);
    }

    public interface IJsonSerializer
    {                            // Core 只认接口；Newtonsoft 实现在 Unity 层（第三方不进 Core）
        string Serialize<T>(T value);
        T Deserialize<T>(string json);
    }

    public interface IPathProvider { string RootPath { get; } }   // Unity 侧：Application.persistentDataPath

    /// <summary>
    /// 相对路径语法校验单源（本地持久化 / 内容清单 / 脚本路径共用）：
    /// 根、盘符、反斜杠、空段、./.. 越界段的判据不再各写一份。
    /// </summary>
    public static class SafeRelativePath
    {
        /// <summary>是否绝对开头（/ 或 \）。</summary>
        public static bool IsRooted(string p)
            => !string.IsNullOrEmpty(p) && (p[0] == '/' || p[0] == '\\');

        /// <summary>是否含盘符（第二字符为 :）。</summary>
        public static bool HasDriveLetter(string p)
            => !string.IsNullOrEmpty(p) && p.Length > 1 && p[1] == ':';

        /// <summary>是否含反斜杠（可移植路径口径禁用）。</summary>
        public static bool HasBackslash(string p)
            => p != null && p.IndexOf('\\') >= 0;

        /// <summary>段是否为 . / ..（越界段）。</summary>
        public static bool IsTraversalSegment(string segment)
            => segment == "." || segment == "..";

        /// <summary>含 .. 越界段（按 / 或 \ 分段；"a..b" 不算）。</summary>
        public static bool HasTraversalSegment(string p)
        {
            if (string.IsNullOrEmpty(p)) return false;
            int start = 0;
            for (int i = 0; i <= p.Length; i++)
            {
                if (i < p.Length && p[i] != '/' && p[i] != '\\') continue;
                if (i - start == 2 && p[start] == '.' && p[start + 1] == '.') return true;
                start = i + 1;
            }
            return false;
        }

        /// <summary>可移植相对路径（文件清单/脚本路径口径）：反斜杠、根、盘符、空段、./.. 全拒。
        /// 返回 false 时 <paramref name="reason"/> 为中文原因（调用方按自身错误码映射）。</summary>
        public static bool IsPortableRelative(string p, out string reason)
        {
            if (string.IsNullOrEmpty(p)) { reason = "路径为空"; return false; }
            if (HasBackslash(p)) { reason = "路径含反斜杠"; return false; }
            if (p[0] == '/') { reason = "绝对路径"; return false; }
            if (HasDriveLetter(p)) { reason = "含盘符"; return false; }
            string[] segments = p.Split('/');
            foreach (string seg in segments)
            {
                if (seg.Length == 0) { reason = "空路径段"; return false; }
                if (IsTraversalSegment(seg)) { reason = "越界路径段"; return false; }
            }
            reason = null;
            return true;
        }
    }
}
