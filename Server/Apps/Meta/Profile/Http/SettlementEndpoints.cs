using System;
using System.Collections.Generic;
using Server.Features.Contracts.Auth;
using Server.Features.Contracts.Persistence;
using Server.Features.Contracts.Profile;
using Server.Apps.Meta.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using MatchQueryResponse = LiteProtocol.MetaWire.Match.MatchesResponse;
using MatchSummaryView = LiteProtocol.MetaWire.Match.MatchRecordInfo;

using LiteProtocol.MetaWire.Core;
using Server.Apps.Meta.Ops;
using Server.Apps.Meta.Endpoints;

namespace Server.Apps.Meta.Profile.Http
{
    /// <summary>
    /// 结算 HTTP 入口（《上云测试专项设计》§2/§3 批A；《Meta 服务专项设计》§8.2）： 对局结果提交（幂等落库＝归档面 + 账本面）与按账号查询。
    /// </summary>
    internal static class SettlementEndpoints
    {
        public static void Map(WebApplication app)
        {
            app.MapPost(MetaWireEndpoints.MatchesResult, async (HttpContext context) =>
            {
                ISettlementSubmission port = context.RequestServices.GetService<ISettlementSubmission>();
                if (port == null) return Disabled();

                MetaConfig meta = context.RequestServices.GetRequiredService<IOptions<MetaConfig>>().Value;
                // **结算凭据与 Lobby 注册凭据分权**（P1②）：/matches/result 写的是账本，
                // 不该由"能注册实例"这一权限面直接覆盖；未配置结算凭据 = 该端点不提供（稳定 503）。
                if (string.IsNullOrWhiteSpace(meta.SettlementInstanceKeyBase64)) return Disabled();
                if (!InstanceKeyAuth.Matches(HttpAuth.ReadBearer(context), meta.SettlementInstanceKeyBase64))
                    return InstanceUnauthorized();

                // 解析收口：坏 JSON / 非 JSON content-type / 形状解码失败 → null（由用例按字段校验收口）
                LiteProtocol.MetaWire.Match.MatchResultSubmission submission =
                    await MetaResults.TryReadJsonAsync<LiteProtocol.MetaWire.Match.MatchResultSubmission>(context);
                SettlementSubmissionReply reply = await port.SubmitAsync(submission, context.RequestAborted);
                switch (reply.Status)
                {
                    case SettlementSubmissionStatus.Accepted:
                        return MetaResults.Ok(reply.Response);
                    case SettlementSubmissionStatus.Conflict:
                        return MetaResults.Ok(reply.Response, StatusCodes.Status409Conflict);
                    case SettlementSubmissionStatus.Invalid:
                        // 字段级错误回显（错误文案只含字段名与上界数字，不含字段原值）
                        return MetaResults.InvalidRequest(
                            ProfileErrorCodes.InvalidRequest, ProfileErrorCodes.MessageKeyInvalidRequest,
                            reply.Errors);
                    case SettlementSubmissionStatus.Unavailable:
                        return StoreUnconfirmed();
                    default:
                        throw new InvalidOperationException("Unexpected settlement submission status.");
                }
            });

            app.MapGet(MetaWireEndpoints.Matches, async (HttpContext context) =>
            {
                // 只读查询直连公开查询端口；涉及账本与归档协调的写入必须走 Profile 用例。
                IMatchResultArchive archive = context.RequestServices.GetService<IMatchResultArchive>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (archive == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                // 分页边界进配置（P2 批二：此前是端点里的字面量常量）；每条请求读一次（IOptions 缓存实例）
                MetaConfig meta = context.RequestServices.GetRequiredService<IOptions<MetaConfig>>().Value;
                int limit = meta.SettlementDefaultQueryLimit;
                string rawLimit = context.Request.Query["limit"];
                if (!string.IsNullOrEmpty(rawLimit))
                {
                    if (!int.TryParse(rawLimit, out limit) || limit < 1 || limit > meta.SettlementMaxQueryLimit)
                    {
                        return MetaResults.InvalidRequest(
                            ProfileErrorCodes.InvalidRequest, ProfileErrorCodes.MessageKeyInvalidRequest,
                            "limit 必须在 1.." + meta.SettlementMaxQueryLimit);
                    }
                }

                IReadOnlyList<AccountMatchResult> matches;
                try
                {
                    matches = await archive.ListByAccountAsync(claims.AccountId, limit, context.RequestAborted);
                }
                catch (SettlementStoreUnavailableException)
                {
                    return StoreUnconfirmed();
                }

                var views = new List<MatchSummaryView>(matches.Count);
                for (int i = 0; i < matches.Count; i++)
                {
                    AccountMatchResult m = matches[i];
                    views.Add(new MatchSummaryView
                    {
                        MatchId = m.MatchId,
                        Kills = m.Kills,
                        Deaths = m.Deaths,
                        EndReason = m.EndReason,
                        GameplayEndReason = m.GameplayEndReason,
                        FinishedAtMs = ToUnixMs(m.FinishedUtc),
                    });
                }
                return MetaResults.Ok(new MatchQueryResponse { Matches = views });
            });
        }

        private static long ToUnixMs(DateTime utc)
        {
            return new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        }

        /// <summary>功能未配置（服务缺席）——稳定 503，不回退假数据（§10）。</summary>
        private static IResult Disabled()
        {
            return MetaResults.Disabled(ProfileErrorCodes.Disabled, ProfileErrorCodes.MessageKeyUnavailable);
        }

        private static IResult InstanceUnauthorized()
        {
            return MetaResults.InstanceUnauthorized(
                ProfileErrorCodes.InstanceUnauthorized, ProfileErrorCodes.MessageKeyUnauthorized);
        }

        /// <summary>存储未确认（重试安全——幂等保证重试收敛；§8.2）。</summary>
        private static IResult StoreUnconfirmed()
        {
            return MetaResults.StoreUnconfirmed(
                ProfileErrorCodes.StoreUnconfirmed, ProfileErrorCodes.MessageKeyUnavailable);
        }
    }
}
