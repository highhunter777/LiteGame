using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteFramework.Core.Serialization;
using System;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine.Networking;
namespace LiteGame.Business.Account.Login.Logic.Http
{
    /// <summary>Meta HTTP 共用收发机制；不选择业务端点或持有登录态。</summary>
    public sealed class MetaHttpClient
    {
        private readonly string _baseUrl;
        private readonly int _timeoutSeconds;
        private readonly IJsonCodec _codec;
        public MetaHttpClient(string baseUrl, int timeoutSeconds, IJsonCodec codec)
        {
            if (string.IsNullOrEmpty(baseUrl)) throw new ArgumentException("Meta 基址必填", nameof(baseUrl));
            if (timeoutSeconds < 1) throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
            _baseUrl = baseUrl.TrimEnd('/');
            _timeoutSeconds = timeoutSeconds;
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }
        private const int GetRetryDelayMs = 300;

        /// <summary>统一收发：传输 → 2xx 解析载荷 / 非 2xx 解析错误体 / 网络错分类。幂等 GET 遇瞬时网络错或 502/503/504 退避重试 1 次；取消原样传播。</summary>
        public async UniTask<MetaCall<T>> SendAsync<T>(string verb, string path, string jsonBody, string bearer,
            Func<string, MetaCall<T>> parse, CancellationToken ct)
        {
            bool canRetry = string.Equals(verb, "GET", StringComparison.OrdinalIgnoreCase);
            for (int attempt = 0; ; attempt++)
            {
                MetaCall<T> result = await SendOnceAsync(verb, path, jsonBody, bearer, parse, ct);
                if (result.Ok || !canRetry || attempt >= 1 || !IsTransientFailure(result.Failure))
                    return result;
                await UniTask.Delay(GetRetryDelayMs, ignoreTimeScale: true, cancellationToken: ct);
            }
        }

        private static bool IsTransientFailure(MetaFailure failure)
            => failure != null && (failure.HttpStatus <= 0 || failure.HttpStatus == 502 || failure.HttpStatus == 503 || failure.HttpStatus == 504);

        private async UniTask<MetaCall<T>> SendOnceAsync<T>(string verb, string path, string jsonBody, string bearer,
            Func<string, MetaCall<T>> parse, CancellationToken ct)
        {
            using (var request = new UnityWebRequest(_baseUrl + path, verb))
            {
                if (jsonBody != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = _timeoutSeconds;
                if (!string.IsNullOrEmpty(bearer))
                    request.SetRequestHeader("Authorization", "Bearer " + bearer);

                string body;
                try
                {
                    await request.SendWebRequest().WithCancellation(ct);
                    body = request.downloadHandler?.text;
                }
                catch (OperationCanceledException)
                {
                    throw;                                   // Scope 取消语义：调用方收尾，不算失败
                }
                catch (UnityWebRequestException ex)
                {
                    // 非 2xx 在这里自抛（先例同 HttpCandidateFetcher）；无响应（连接失败/DNS/超时）ResponseCode=0 → 暂态。
                    if (ex.ResponseCode <= 0)
                        return MetaCall<T>.Failed(MetaFailure.Network("meta:" + path));
                    return MetaCall<T>.Failed(MetaFailure.ParseResponse(_codec, ex.ResponseCode, ex.Text));
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    long code = request.responseCode;
                    if (code <= 0)
                        return MetaCall<T>.Failed(MetaFailure.Network("meta:" + path));
                    return MetaCall<T>.Failed(MetaFailure.ParseResponse(_codec, code, body));
                }

                MetaCall<T> parsed = parse(body);
                return parsed;
            }
        }



    }
}
