using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using LiteSim.Match;
using Server.Apps.GameRoom.Rooms;
using Server.Features.Diagnostics;
using Server.Features.Logging;

namespace Server.Apps.GameRoom.Monitor
{
    /// <summary>
    /// 运维（GM）HTTP 端点（《云端GM通道专项设计》§1/§4）：只绑运维可达地址、仅 POST、共享密钥鉴权。
    /// </summary>
    public sealed class GMHttpListener : IDisposable
    {
        /// <summary>密钥头名（部署契约：脚本与文档必须同名）。</summary>
        public const string KeyHeaderName = "X-GM-Key";

        private const int MaxBodyBytes = 4096;
        private const long MaxDiagFetchBytes = 64L * 1024 * 1024;

        private readonly byte[] _keyBytes;
        private readonly Func<GMAction, GMReject?> _submit;
        private readonly Func<GameRoomHost.RoomSummary[]> _rooms;
        private readonly Func<DiagFileSummary[]> _diagList;
        private readonly Func<string, string> _diagResolve;
        private HttpListener _listener;
        private Thread _thread;

        /// <param name="keyBytes">共享密钥的 UTF-8 字节（空则调用方不得创建本对象）。</param>
        /// <param name="submit">入队回调：返回 null = 已入队；否则为拒绝原因。</param>
        /// <param name="rooms">房间列表读面。</param>
        /// <param name="diagList">诊断文件清单读面（null = 不开诊断下载）。</param>
        /// <param name="diagResolve">文件名 → 绝对路径（null = 不开；非法/不存在 = null）。</param>
        public GMHttpListener(byte[] keyBytes, Func<GMAction, GMReject?> submit,
            Func<GameRoomHost.RoomSummary[]> rooms,
            Func<DiagFileSummary[]> diagList = null,
            Func<string, string> diagResolve = null)
        {
            _keyBytes = keyBytes ?? throw new ArgumentNullException(nameof(keyBytes));
            if (_keyBytes.Length == 0) throw new ArgumentException("GM 密钥不可为空（空 = 拒绝启用端点）", nameof(keyBytes));
            _submit = submit ?? throw new ArgumentNullException(nameof(submit));
            _rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
            _diagList = diagList;
            _diagResolve = diagResolve;
        }

        /// <summary>在指定端口启动端点（重复启动抛）。</summary>
        public void Start(int port, string host)
        {
            if (port <= 0 || port > 65535)
                throw new ArgumentOutOfRangeException(nameof(port), port, "端口越界（允许 1..65535）");
            if (string.IsNullOrWhiteSpace(host))
                throw new ArgumentException("绑定面不可为空（如 127.0.0.1 / 具体地址；通配地址已被配置层拒绝）", nameof(host));
            if (_listener != null)
                throw new InvalidOperationException("GM 端点已启动（一个宿主一个端点）");

            var listener = new HttpListener();
            listener.Prefixes.Add($"http://{host}:{port}/");
            listener.Start();
            _listener = listener;
            _thread = new Thread(ServeLoop) { IsBackground = true, Name = "RoomServer.GM" };
            _thread.Start();
        }

        private void ServeLoop()
        {
            HttpListener listener = _listener;
            while (listener != null && listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = listener.GetContext(); }
                catch (Exception) { break; }

                try { Handle(ctx); }
                catch (Exception) { /* 单请求失败不杀端点线程 */ }
                finally { try { ctx.Response.Close(); } catch { } }
            }
        }

        private void Handle(HttpListenerContext ctx)
        {
            HttpListenerResponse resp = ctx.Response;
            resp.ContentType = "application/json; charset=utf-8";

            if (!string.Equals(ctx.Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                resp.StatusCode = 404;
                return;
            }

            string presented = ctx.Request.Headers[KeyHeaderName] ?? string.Empty;
            if (!KeyMatches(presented))
            {
                resp.StatusCode = 401;
                WriteJson(resp, "{\"ok\":false,\"error\":\"unauthorized\"}");
                HostLog.Raw("[GM] 拒绝：密钥不匹配（未授权请求）");
                return;
            }

            string path = ctx.Request.Url.AbsolutePath;
            if (string.Equals(path, "/gm/rooms", StringComparison.Ordinal))
            {
                resp.StatusCode = 200;
                WriteJson(resp, FormatRooms());
                HostLog.Raw("[GM] rooms/list");
                return;
            }

            if (string.Equals(path, "/gm/diag-list", StringComparison.Ordinal))
            {
                if (_diagList == null)
                {
                    resp.StatusCode = 404;
                    WriteJson(resp, "{\"ok\":false,\"error\":\"diagnostics disabled\"}");
                    return;
                }
                resp.StatusCode = 200;
                WriteJson(resp, FormatDiagList(_diagList()));
                HostLog.Raw("[GM] diag/list");
                return;
            }

            if (string.Equals(path, "/gm/diag-fetch", StringComparison.Ordinal))
            {
                HandleDiagFetch(ctx, ReadDiagFileName(ctx.Request));
                return;
            }

            string body = ReadBody(ctx.Request);
            string roomId = null;
            int playerId = -1;
            int flags = 0;
            if (!string.IsNullOrEmpty(body))
            {
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(body);
                    JsonElement root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Object)
                    {
                        if (root.TryGetProperty("room", out JsonElement roomEl) && roomEl.ValueKind == JsonValueKind.String)
                            roomId = roomEl.GetString();
                        if (root.TryGetProperty("player", out JsonElement playerEl) && playerEl.ValueKind == JsonValueKind.Number)
                            playerId = playerEl.GetInt32();
                        bool hasFlags = root.TryGetProperty("flags", out JsonElement flagsEl)
                            && flagsEl.ValueKind == JsonValueKind.Number;
                        if (hasFlags) flags = flagsEl.GetInt32();
                        else
                        {
                            bool noDeath = root.TryGetProperty("noDeath", out JsonElement nd) && nd.ValueKind == JsonValueKind.True;
                            bool infiniteAmmo = root.TryGetProperty("infiniteAmmo", out JsonElement ia) && ia.ValueKind == JsonValueKind.True;
                            flags = (noDeath ? MatchTestRules.FlagNoDeath : 0)
                                | (infiniteAmmo ? MatchTestRules.FlagInfiniteAmmo : 0);
                        }
                    }
                }
                catch (JsonException)
                {
                    resp.StatusCode = 400;
                    WriteJson(resp, "{\"ok\":false,\"error\":\"bad json\"}");
                    return;
                }
            }

            switch (path)
            {
                case "/gm/start":
                    Dispatch(resp, GMAction.StartEarly(roomId), "start", roomId, playerId);
                    return;
                case "/gm/abort":
                    Dispatch(resp, GMAction.Abort(roomId), "abort", roomId, playerId);
                    return;
                case "/gm/kick":
                    if (playerId < 0)
                    {
                        resp.StatusCode = 400;
                        WriteJson(resp, "{\"ok\":false,\"error\":\"kick 需要 player 字段\"}");
                        return;
                    }
                    Dispatch(resp, GMAction.Kick(roomId, playerId), "kick", roomId, playerId);
                    return;
                case "/gm/rules":
                    Dispatch(resp, GMAction.SetRules(roomId, flags), "rules", roomId, -1);
                    return;
                case "/gm/settle-flush":
                    Dispatch(resp, GMAction.FlushSettlement(), "settle-flush", null, -1);
                    return;
                default:
                    resp.StatusCode = 404;
                    WriteJson(resp, "{\"ok\":false,\"error\":\"unknown action\"}");
                    return;
            }
        }

        private void Dispatch(HttpListenerResponse resp, in GMAction action, string name, string roomId, int playerId)
        {
            GMReject? reject = _submit(action);
            if (reject.HasValue)
            {
                GMReject r = reject.Value;
                resp.StatusCode = r.Status;
                WriteJson(resp, "{\"ok\":false,\"error\":\""
                    + JsonEncodedText.Encode(r.Message, JavaScriptEncoder.UnsafeRelaxedJsonEscaping) + "\"}");
                HostLog.Raw($"[GM] 拒绝：action={name} room={roomId ?? "-"} player={playerId} → {r.Status} {r.Message}");
                return;
            }
            resp.StatusCode = 200;
            WriteJson(resp, "{\"ok\":true,\"queued\":true}");
            HostLog.Raw($"[GM] 入队：action={name} room={roomId ?? "-"} player={playerId}");
        }

        private bool KeyMatches(string presented)
        {
            byte[] given = Encoding.UTF8.GetBytes(presented);
            return given.Length == _keyBytes.Length && CryptographicOperations.FixedTimeEquals(given, _keyBytes);
        }

        private static string ReadBody(HttpListenerRequest request)
        {
            try
            {
                if (request.ContentLength64 > MaxBodyBytes) return null;
                using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
                string body = reader.ReadToEnd();
                return body != null && Encoding.UTF8.GetByteCount(body) > MaxBodyBytes ? null : body;
            }
            catch (Exception) { return null; }
        }

        private string FormatRooms()
        {
            GameRoomHost.RoomSummary[] rooms = _rooms();
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"rooms\":[");
            for (int i = 0; i < rooms.Length; i++)
            {
                if (i > 0) sb.Append(',');
                GameRoomHost.RoomSummary r = rooms[i];
                sb.Append("{\"room\":\"").Append(JsonEncodedText.Encode(r.RoomId ?? string.Empty, JavaScriptEncoder.UnsafeRelaxedJsonEscaping).ToString()).Append('"')
                  .Append(",\"phase\":").Append(r.Phase)
                  .Append(",\"players\":").Append(r.Players)
                  .Append(",\"expected\":").Append(r.ExpectedPlayers)
                  .Append(",\"map\":").Append(r.MapId).Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string FormatDiagList(DiagFileSummary[] files)
        {
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"files\":[");
            if (files != null)
            {
                for (int i = 0; i < files.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    DiagFileSummary f = files[i];
                    sb.Append("{\"name\":\"").Append(JsonEncodedText.Encode(f.Name ?? string.Empty, JavaScriptEncoder.UnsafeRelaxedJsonEscaping).ToString()).Append('"')
                      .Append(",\"bytes\":").Append(f.Bytes)
                      .Append(",\"lastWriteUtc\":\"").Append(f.LastWriteUtc.ToString("O")).Append("\"}");
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string ReadDiagFileName(HttpListenerRequest request)
        {
            try
            {
                string body = ReadBody(request);
                if (string.IsNullOrEmpty(body)) return null;
                using JsonDocument doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                if (!doc.RootElement.TryGetProperty("file", out JsonElement file)
                    || file.ValueKind != JsonValueKind.String) return null;
                return file.GetString();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void HandleDiagFetch(HttpListenerContext ctx, string fileName)
        {
            HttpListenerResponse resp = ctx.Response;
            if (_diagResolve == null)
            {
                resp.StatusCode = 404;
                resp.ContentType = "application/json; charset=utf-8";
                WriteJson(resp, "{\"ok\":false,\"error\":\"diagnostics disabled\"}");
                return;
            }

            if (string.IsNullOrEmpty(fileName)
                || fileName.IndexOf('/') >= 0 || fileName.IndexOf('\\') >= 0 || fileName.Contains(".."))
            {
                resp.StatusCode = 400;
                resp.ContentType = "application/json; charset=utf-8";
                WriteJson(resp, "{\"ok\":false,\"error\":\"bad file name\"}");
                HostLog.Raw("[GM] 拒绝：diag-fetch 非法文件名");
                return;
            }

            string path = _diagResolve(fileName);
            if (path == null)
            {
                resp.StatusCode = 404;
                resp.ContentType = "application/json; charset=utf-8";
                WriteJson(resp, "{\"ok\":false,\"error\":\"not found\"}");
                HostLog.Raw($"[GM] diag-fetch 未命中：{fileName}");
                return;
            }

            try
            {
                using FileStream stream = File.OpenRead(path);
                if (stream.Length > MaxDiagFetchBytes)
                {
                    resp.StatusCode = 413;
                    resp.ContentType = "application/json; charset=utf-8";
                    WriteJson(resp, "{\"ok\":false,\"error\":\"file too large\"}");
                    HostLog.Raw($"[GM] 拒绝：diag-fetch 超限 file={fileName} bytes={stream.Length}");
                    return;
                }
                resp.StatusCode = 200;
                resp.ContentType = "application/octet-stream";
                resp.ContentLength64 = stream.Length;
                stream.CopyTo(resp.OutputStream);
                HostLog.Raw($"[GM] diag-fetch file={fileName} bytes={stream.Length}");
            }
            catch (Exception ex)
            {
                resp.StatusCode = 500;
                resp.ContentType = "application/json; charset=utf-8";
                WriteJson(resp, "{\"ok\":false,\"error\":\"io\"}");
                HostLog.Raw($"[GM] diag-fetch IO 异常：{ex.Message}");
            }
        }

        private static void WriteJson(HttpListenerResponse resp, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            resp.ContentLength64 = body.LongLength;
            resp.OutputStream.Write(body, 0, body.Length);
        }

        public void Dispose()
        {
            HttpListener listener = _listener;
            _listener = null;
            try { listener?.Stop(); } catch { }
            try { listener?.Close(); } catch { }
            _thread = null;
        }
    }
}
