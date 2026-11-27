using LiteGame.App.Contracts;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Identity;
using LiteGame.Battle.Simulation.Prediction.Logic;
using LiteGame.Battle.Simulation.StateMirror.Logic;
using System;
using LiteFramework.Core.Logging;
using LiteSim.Combat.Config;
using LiteSim.Determinism;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Weapon;
using LiteSim.World;
using LiteProtocol.Proto;

namespace LiteGame.Battle.Session.Online.Logic
{
    /// <summary>一局演算及权威时间线：开局校验、规则绑定、快照和解与重连恢复。</summary>
    internal sealed class BattleSimulationState
    {
        private readonly IMatchIdentity _identity;
        private readonly MatchTestRules _seedRules;
        private readonly BattleSnapshotMirror _mirror = new BattleSnapshotMirror();
        private MatchTestRules _rules;

        public BattleSimulationState(MapData map, IMatchIdentity identity, MatchTestRules rules)
        {
            Map = map;
            _identity = identity;
            _seedRules = rules;
        }

        public MapData Map { get; }
        public RollbackSim Sim { get; private set; }
        public WeaponCatalog Weapons { get; private set; }
        public float AimMoveSpeed { get; private set; }
        public MatchTestRules Rules => _rules ?? _seedRules;
        public WorldState AuthorityState => _mirror.State;
        public long LocalEntityId { get; private set; }
        public long ReconcileCount { get; private set; }
        public uint ConfigDigest { get; private set; }

        public SimVector3 LocalPosition => Sim != null && LocalEntityId != 0
            && Sim.State.TryResolve(LocalEntityId, out int slot) ? Sim.State.Entities[slot].Pos : default;

        /// <summary>规则回调先于状态提交；摘要不符只拒局，不建立预测世界。</summary>
        public bool Start(StartGame start, int expectedPlayers, Action<MatchTestRules> rulesBound)
        {
            CombatConfig values = CombatConfigPort.Loaded;
            WeaponCatalog weapons = WeaponCatalogPort.Loaded;
            int flags = start.Match?.GmFlags ?? 0;
            MatchTestRules rules = _seedRules;
            if (flags != 0)
            {
                rules ??= new MatchTestRules();
                rules.NoDeath = (flags & MatchTestRules.FlagNoDeath) != 0;
                rules.InfiniteAmmo = (flags & MatchTestRules.FlagInfiniteAmmo) != 0;
                rulesBound(rules);
            }
            else if (rules != null)
            {
                values.NoDeath = rules.NoDeath;
                values.InfiniteAmmo = rules.InfiniteAmmo;
            }
            _rules = rules;

            uint expectedDigest = _identity.Compute(values.NoDeath, values.InfiniteAmmo);
            if (start.ConfigHash != expectedDigest)
            {
                Log.Error(
                    $"玩法数据身份不符:StartGame.ConfigHash=0x{start.ConfigHash:x8} 本地复算=0x{expectedDigest:x8}" +
                    $"（本地基摘要=0x{_identity.ConfigDigestBase:x8} noDead={values.NoDeath} infiniteAmmo={values.InfiniteAmmo}）" +
                    "——两端判定面表数据不同源；本局拒绝建立", GameLogTags.Battle);
                return false;
            }

            ConfigDigest = expectedDigest;
            WorldState world = MatchWorldFactory.Build(start, Map, values, expectedPlayers, out var template);
            world.Values = values;
            world.SetHitbox(CombatConfigPort.Hitbox);
            // 客户端仅预测输入与弹药；命中、伤害、死亡与击杀由权威快照驱动。
            Sim = new RollbackSim(world, Map, template, values, weapons, rules, resolveCombat: false);
            Weapons = weapons;
            AimMoveSpeed = values.AimMoveSpeed;
            return true;
        }

        /// <summary>首份快照对齐实体；规则先更新，再和解；返回是否发生校验不符。</summary>
        public bool ApplySnapshot(ArraySegment<byte> packet, int playerId, IBattleView view,
            Action<MatchTestRules> rulesBound, out int frame)
        {
            bool mismatch = _mirror.ApplyAndReconcile(Sim, packet, LocalEntityId, out var header);
            frame = header.Frame;
            ResolveLocalEntity(playerId, view);
            if (_mirror.State != null)
            {
                ApplyRules(_mirror.State.Match.GmFlags, rulesBound);
                if (!mismatch && LocalEntityId != 0L)
                    LiteCodec.Snapshot.BinarySnapshotCodec.CopyPrivateAndMatch(_mirror.State, Sim.State, LocalEntityId);
            }
            if (mismatch) ReconcileCount++;
            return mismatch;
        }

        public void PushToView(IBattleView view) => _mirror.PushToView(view);

        /// <summary>旧插值时间线失效；恢复镜像与视图全部就绪后，调用方才可发送恢复确认。</summary>
        public void Restore(ArraySegment<byte> snapshotPacket, int playerId, IBattleView view)
        {
            if (!_mirror.ApplyReconnect(Sim, snapshotPacket)) return;
            ResolveLocalEntity(playerId, view);
            view?.ResetInterpolation();
            _mirror.PushToView(view);
            view?.AlignLocal(LocalEntityId);
        }

        private void ApplyRules(int flags, Action<MatchTestRules> rulesBound)
        {
            MatchTestRules rules = _rules;
            if (rules == null)
            {
                if (flags == 0) return;
                rules = new MatchTestRules();
                rulesBound(rules);
            }
            rules.NoDeath = (flags & MatchTestRules.FlagNoDeath) != 0;
            rules.InfiniteAmmo = (flags & MatchTestRules.FlagInfiniteAmmo) != 0;
            _rules = rules;
        }

        private void ResolveLocalEntity(int playerId, IBattleView view)
        {
            if (LocalEntityId != 0 || playerId < 0 || _mirror.State == null) return;
            if (playerId < LiteSim.Pipeline.SimConstants.MaxEntities && _mirror.State.IsAlive(playerId))
            {
                LocalEntityId = _mirror.State.Entities[playerId].Id;
                view?.AlignLocal(LocalEntityId);
            }
        }

        public void Clear()
        {
            Sim = null;
            Weapons = null;
            AimMoveSpeed = 0f;
            _mirror.Reset();
        }
    }
}
