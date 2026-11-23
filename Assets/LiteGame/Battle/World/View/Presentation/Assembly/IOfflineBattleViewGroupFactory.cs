using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using System;
using LiteFramework.Core.Scope;

namespace LiteGame.Battle.World.View.Presentation.Assembly
{
    public interface IOfflineBattleViewGroupFactory
    {
        IOfflineBattleViewGroup CreateOffline(ClientScope scope);
    }

    public interface IOfflineBattleViewGroup : IBattleViewGroup
    {
        void AttachOffline(OfflineTrainingSession session, Action openBattleMenu);
    }
}
