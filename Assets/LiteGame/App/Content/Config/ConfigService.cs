using LiteGame.App.Content.Projections;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.App.Contracts;
using LiteSim.Combat.Config;
using LiteSim.Config;
using LiteGame.App.GameFlow.Stages;
using LiteGame.App.GameFlow.Recovery;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;

using LiteSim;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Movement;
using Luban;
using cfg;

using LiteGame.Battle;

using LiteFramework.Core.Logging;
using LiteFramework.Services.Config;



namespace LiteGame.App.Content.Config
{
    /// <summary>
    /// 配置装载服务：候选构建 → 校验 → 原子发布，失败保留旧版；只认 Luban 的消费方取本类。
    /// </summary>
    public sealed class ConfigService : IConfigService
    {
        /// <summary>表数据收集目录（YooAsset location 前缀；跨平台恒为 Assets 路径，与物理盘符无关）。
        /// 单源在 <see cref="TableLayout"/>（领域分类布局，服务端源链接共编）。</summary>
        public static readonly string DataDir = TableLayout.DataDir;

        /// <summary>Luban 生成 产出的表数据文件清单（**领域相对路径**：领域子目录/表名，不带扩展名）
        /// ——单源在 <see cref="TableLayout.Files"/>，gen_luban.py 据此分域归位 bin 产物。</summary>
        public static readonly string[] TableDataFiles = TableLayout.Files;

        private readonly Func<string, CancellationToken, UniTask<byte[]>> _bytesProvider;
        private readonly ICandidateConfigSource _candidateConfig;

        private readonly BattleConfigPublisher _battle;

        private readonly ConfigSnapshotService<Tables> _snapshots;   // 原子发布（候选校验→替换→版本单调）
        private Tables _tables;


        /// <param name="combatOverrides">判定参数覆写合并（可空；null = 不合并，数值即表值）。</param>
        public ConfigService(Func<string, CancellationToken, UniTask<byte[]>> bytesProvider,
            Func<CombatConfig, CombatConfig> combatOverrides = null,
            ICandidateConfigSource candidateConfig = null)
        {
            _bytesProvider = bytesProvider ?? throw new ArgumentNullException(nameof(bytesProvider));
            _battle = new BattleConfigPublisher(combatOverrides);
            _candidateConfig = candidateConfig;
            _snapshots = new ConfigSnapshotService<Tables>(ConfigTableValidator.Validate);
        }

        public bool Loaded => _tables != null;

        /// <summary>已发布快照版本（每次成功发布 +1；0 = 尚未发布——诊断用）。</summary>
        public ulong Version => _snapshots.Version;

        /// <summary>当前已发布快照（未发布为 null——与 <see cref="Loaded"/> 同判据）。</summary>
        public Tables CurrentSnapshot => _snapshots.Current;

        /// <summary>
        /// 玩法数据身份基摘要（判定面表字节全量，算法单源 CombatConfigDigest.ComputeBase）：与本次装载同批字节算出。
        /// 消费面为 BattleDomainFactory → StartGame.ConfigHash；未装载前返回 0。
        /// </summary>
        public uint GameplayDigestBase { get; private set; }

        public Tables Tables
        {
            get
            {
                if (_tables == null)
                    throw new InvalidOperationException("配置未加载——LoadAsync 完成前禁止查表");
                return _tables;
            }
        }

        /// <summary>B3 战斗策略投影（规则/排行/伤害数字参数）。未装载即访问抛——与 <see cref="Tables"/> 同判据。</summary>
        public BattleStrategyProfile Strategy
        {
            get
            {
                if (_tables == null)
                    throw new InvalidOperationException(
                        "配置未加载——Strategy 在 LoadAsync 完成前不可读（对局/本地测试房恒在 Preload 之后）");
                return _battle.Strategy;
            }
        }

        /// <summary>表装载的判定数值（合并前保存；不含覆写）。未装载即访问抛——与 <see cref="Tables"/> 同判据。</summary>
        public WeaponCatalog Weapons
        {
            get
            {
                if (!Loaded) throw new InvalidOperationException("配置未加载，武器表不可读");
                return _battle.Weapons;
            }
        }

        /// <summary>表装载的客户端武器表现目录（Prefab/音效/激光/后坐参数）。</summary>
        public WeaponPresentationCatalog WeaponPresentation
        {
            get
            {
                if (!Loaded) throw new InvalidOperationException("配置未加载，武器表现目录不可读");
                return _battle.WeaponPresentation;
            }
        }

        public CombatConfig TableCombatValues
        {
            get
            {
                if (_tables == null)
                    throw new InvalidOperationException(
                        "配置未加载——TableCombatValues 在 LoadAsync 完成前不可读（进房恒在 Preload 之后）");
                return _battle.TableCombatValues;
            }
        }

        public async UniTask LoadAsync(CancellationToken ct)
        {
            if (_tables != null) return;                   // 幂等：重复 Load 直接返回

            // ① 候选字节预取（缺表 fail-fast，报错带 location）；键=裸表名、位置=领域相对路径，均派生自 TableLayout。
            var cache = new Dictionary<string, byte[]>(TableDataFiles.Length);
            bool candidateSource = _candidateConfig is { HasConfigSegment: true };
            if (candidateSource)
            {
                if (!_candidateConfig.TryReadAll(out var candidateTables, out string problem))
                    throw new InvalidOperationException($"候选配置加载失败：{problem}");

                foreach (string file in TableDataFiles)
                {
                    ct.ThrowIfCancellationRequested();
                    string name = TableLayout.TableName(file);
                    if (!candidateTables.TryGetValue(name, out byte[] bytes) || bytes == null || bytes.Length == 0)
                        throw new InvalidOperationException($"候选配置缺表：{TableLayout.TableDataPath(file)}");
                    cache[name] = bytes;
                }
            }
            else
            {
                foreach (string file in TableDataFiles)
                {
                    ct.ThrowIfCancellationRequested();
                    string location = TableLayout.TableDataPath(file);
                    try
                    {
                        cache[TableLayout.TableName(file)] = await _bytesProvider(location, ct);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // 报错带 location 与根因——"删掉一个 .bytes → LoadAsync 报错明确"的自测即此路径。
                        throw new InvalidOperationException($"配置文件加载失败:{location}", ex);
                    }
                }
            }

            // ② 候选建表（Luban 同步解析——解析失败抛；此刻未触碰任何已发布状态/全局数值）。
            var candidate = new Tables(file => new ByteBuf(cache[file]));
            // 策略表投影先于发布构建：非法值在"触碰已发布状态"之前 fail-fast。
            BattleStrategyProfile strategy = _battle.Prepare(candidate);

            // ③ 校验 + 原子发布 + 回填（顺序钉死：发布失败 → Loaded 保持 false、CombatConfigPort 不动）。
            _snapshots.Publish(candidate);                 // 校验失败抛（保留旧版/空态），版本 +1
            GameplayDigestBase = TableLayout.ComputeGameplayDigestBase(cache);   // 数据身份基摘要（与本次装载同一批字节；发布后同刻绑定）
            _battle.Publish(candidate, strategy);
            _tables = candidate;                           // 对外可见（发布成功后）
            Log.Info($"配置快照发布完成:{TableDataFiles.Length} 张表 version={Version} " +
                     $"digest={GameplayDigestBase:x8}（判定面 {TableLayout.JudgmentFiles.Length} 表）" +
                     $" source={(candidateSource ? "candidate-config" : "bundle")}", GameLogTags.Config);
            Log.Info($"战斗策略装载：规则 {strategy.Rules.DurationFrames}/{strategy.Rules.KillLimit}/" +
                     $"{strategy.Rules.RespawnDelayFrames}/{strategy.Rules.SpawnProtectionFrames} " +
                     $"rank={strategy.Rank.ToWireValue()} prefix={strategy.ResultNamePrefix}", GameLogTags.Config);
        }

    }
}
