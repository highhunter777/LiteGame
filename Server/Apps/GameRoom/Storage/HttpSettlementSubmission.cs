using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LiteFramework.Adapters.Newtonsoft;
using Newtonsoft.Json;
using Server.Features.Contracts.Profile;
using MatchResultSubmission = LiteProtocol.MetaWire.Match.MatchResultSubmission;

namespace Server.Apps.GameRoom.Storage
{
    internal sealed class HttpSettlementSubmission : ISettlementSubmission
    {
        private readonly HttpClient _http;
        private readonly string _url;
        private readonly byte[] _instanceKey;

        public HttpSettlementSubmission(HttpClient http, string url, byte[] instanceKey)
        {
            _http = http;
            _url = url;
            _instanceKey = instanceKey;
        }

        public async Task<SettlementSubmissionReply> SubmitAsync(MatchResultSubmission submission,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _url);
            HttpWorkerSupport.AddBearer(request, _instanceKey);
            request.Content = new StringContent(
                JsonConvert.SerializeObject(submission, WireJsonSettings.Value), Encoding.UTF8, "application/json");

            using HttpResponseMessage response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                return new SettlementSubmissionReply(SettlementSubmissionStatus.Accepted);

            int code = (int)response.StatusCode;
            SettlementSubmissionStatus status = code switch
            {
                400 or 413 or 422 => SettlementSubmissionStatus.Invalid,
                409 => SettlementSubmissionStatus.Conflict,
                _ => SettlementSubmissionStatus.Unavailable,
            };
            return new SettlementSubmissionReply(status, failure: "HTTP " + code);
        }
    }
}
