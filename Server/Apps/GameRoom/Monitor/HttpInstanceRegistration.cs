using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LiteFramework.Adapters.Newtonsoft;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Instance;
using Newtonsoft.Json;
using Server.Apps.GameRoom.Storage;
using Server.Features.Contracts.Lobby;

namespace Server.Apps.GameRoom.Monitor
{
    internal sealed class HttpInstanceRegistration : IInstanceRegistration
    {
        private readonly HttpClient _http;
        private readonly string _url;
        private readonly byte[] _instanceKey;

        public HttpInstanceRegistration(HttpClient http, string url, byte[] instanceKey)
        {
            _http = http;
            _url = url;
            _instanceKey = instanceKey;
        }

        public async Task<InstanceRegistrationReply> RegisterAsync(InstanceRegisterCommand command,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _url);
            HttpWorkerSupport.AddBearer(request, _instanceKey);
            // The existing Meta HTTP endpoint reads this command shape.
            request.Content = new StringContent(
                JsonConvert.SerializeObject(command, WireJsonSettings.Value), Encoding.UTF8, "application/json");

            using HttpResponseMessage response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                long ttl = TryReadJson<InstanceRegisterResponse>(body)?.HeartbeatTtlMs ?? 0;
                return new InstanceRegistrationReply(InstanceRegistrationStatus.Accepted, ttl);
            }

            var status = InstanceRegistrationStatus.Unavailable;
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                status = InstanceRegistrationStatus.Invalid;
            }
            else if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (TryReadJson<MetaError>(body)?.Code == LobbyErrorCodes.RegistryFull)
                    status = InstanceRegistrationStatus.RegistryFull;
            }
            return new InstanceRegistrationReply(status, reason: "HTTP " + (int)response.StatusCode);
        }

        private static T TryReadJson<T>(string body) where T : class
        {
            if (string.IsNullOrWhiteSpace(body)) return null;
            try
            {
                return JsonConvert.DeserializeObject<T>(body, WireJsonSettings.Value);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
