using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Serialization;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using LiteGame.Business.Lobby.Loadout.Logic.Contracts;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Loadout;

namespace LiteGame.Business.Lobby.Loadout.Logic.Http
{
    /// <summary>配枪方案 Meta HTTP 客户端：GET/PUT /v1/loadouts，复用 MetaHttpClient 与共享线缆契约。</summary>
    public sealed class LoadoutMetaClient : ILoadoutClient
    {
        private readonly MetaHttpClient _http;
        private readonly IJsonCodec _codec;

        public LoadoutMetaClient(MetaHttpClient http, IJsonCodec codec)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }

        public UniTask<MetaCall<LoadoutProfileResponse>> GetLoadoutsAsync(string accessToken, CancellationToken ct = default)
            => _http.SendAsync<LoadoutProfileResponse>("GET", MetaWireEndpoints.Loadouts, null, accessToken, ParseProfile, ct);

        public UniTask<MetaCall<LoadoutProfileResponse>> SaveLoadoutsAsync(string accessToken, SaveLoadoutRequest request,
            CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            string body = _codec.Serialize(request);
            return _http.SendAsync<LoadoutProfileResponse>("PUT", MetaWireEndpoints.Loadouts, body, accessToken, ParseProfile, ct);
        }

        private MetaCall<LoadoutProfileResponse> ParseProfile(string json)
        {
            if (!_codec.TryDeserialize(json, out LoadoutProfileResponse value) || value == null)
                return MetaCall<LoadoutProfileResponse>.Failed(MetaFailure.Invalid("loadout 响应形状不符"));
            return MetaCall<LoadoutProfileResponse>.OkResult(value);
        }
    }
}
