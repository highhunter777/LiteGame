using System;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteFramework.Core.Serialization;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Identity;
using LiteGame.App.Config;
using LiteGame.App.Config.Projections;
using LiteGame.App.Contracts.Loadout;
using LiteGame.App.Boot;
using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using LiteGame.Business.Lobby.Loadout.Logic;
using LiteGame.Business.Lobby.Loadout.Logic.Contracts;
using LiteGame.Business.Lobby.Loadout.Logic.Http;
using LiteGame.Business.Lobby.Rooms.Logic;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Http;
using UnityEngine;

namespace LiteGame.App.Domains
{
    /// <summary>
    /// 账号与大厅运行时域：统一持有 Meta 登录、账号域作用域（登录建/登出毁）、大厅会话、配装与开房票据服务。
    /// </summary>
    internal sealed class AccountDomain : IDisposable
    {
        private bool _disposed;

        internal AccountDomain(
            ClientScope rootScope,
            MetaEntryConfig deploy,
            IJsonCodec json,
            ClientIdentity identity,
            IContentService content,
            IConfigService config,
            IEventBus events)
        {
            if (rootScope == null) throw new ArgumentNullException(nameof(rootScope));
            Deploy = deploy ?? throw new ArgumentNullException(nameof(deploy));
            if (json == null) throw new ArgumentNullException(nameof(json));
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (events == null) throw new ArgumentNullException(nameof(events));

            Func<string> deviceId = string.IsNullOrEmpty(deploy.DeviceId)
                ? (Func<string>)(() => SystemInfo.deviceUniqueIdentifier)
                : () => deploy.DeviceId;

            MetaHttpClient http = deploy.HasMeta
                ? new MetaHttpClient(deploy.MetaUrl, deploy.TimeoutSeconds, json)
                : null;
            IAccountMetaClient accountClient = http != null
                ? new AccountMetaClient(http, json, inviteCode: deploy.InviteCode)
                : null;
            ILobbyMetaClient lobbyClient = http != null
                ? new LobbyMetaClient(http, json)
                : null;
            ILoadoutClient loadoutClient = http != null
                ? new LoadoutMetaClient(http, json)
                : null;

            MetaLogin = new MetaLoginService(accountClient, deviceId, deploy.MetaUrl, identity);
            Accounts = new AccountService(rootScope, MetaLogin, events);
            rootScope.Register(Accounts);

            Login = Accounts;
            Lobby = new LobbyAccountSession(lobbyClient, identity, Accounts,
                template: deploy.RoomTemplate, gmKey: deploy.RoomGmKey);
            Loadout = new LoadoutService(loadoutClient, Accounts, () => config.Weapons, events);
            WeaponCatalog = new WeaponCatalogService(config, content);
        }

        internal MetaEntryConfig Deploy { get; }
        internal MetaLoginService MetaLogin { get; }
        internal AccountService Accounts { get; }
        internal IAccountLogin Login { get; }
        internal LobbyAccountSession Lobby { get; }
        internal ILoadoutService Loadout { get; }
        internal IWeaponCatalogService WeaponCatalog { get; }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Accounts.Close(AccountCloseReason.Shutdown);
        }
    }
}
