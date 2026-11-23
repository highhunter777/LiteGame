using LiteGame.App.Contracts.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using System;
using LiteFramework;
using NUnit.Framework;
using LiteFramework.Core.Logging;


namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// 日志关联上下文（T1）：LogEntry 记录时的 session/match/frame/player 快照。
    /// 钉住三件事——条目带得上、清上下文只清自己那局、未开局日志保持空态。
    /// </summary>
    public sealed class LogContextEditModeTests
    {
        private BattleLogContext _context;
        private IDisposable _binding;

        [SetUp]
        public void SetUp() { Log.ResetForTesting(); _context = new BattleLogContext(); _binding = Log.BindContextProvider(_context.CaptureFields); }

        [TearDown]
        public void TearDown() { _binding?.Dispose(); Log.ResetForTesting(); }

        [Test]
        public void 日志条目_带对局帧与席位()
        {
            _context.SetMatchContext("match-abcdef", 3);
            _context.SetFrame("match-abcdef", 42);
            Log.Info("hello", GameLogTags.Battle);

            LogEntry entry = Log.Recent[Log.Recent.Count - 1];
            Assert.AreEqual("match-abcdef", BattleLogFields.Read(entry).MatchId);
            Assert.AreEqual(42, BattleLogFields.Read(entry).Frame);
            Assert.AreEqual(3, BattleLogFields.Read(entry).PlayerId);
            Assert.IsFalse(string.IsNullOrEmpty(entry.SessionId), "会话 id 进程内生成一次，不应为空");
        }

        [Test]
        public void 清上下文_只清自己那局()
        {
            _context.SetMatchContext("m1", 1);
            _context.ClearMatchContext("m2");
            Assert.AreEqual("m1", _context.CurrentMatchId, "旧局晚拆不能清掉新局");

            _context.ClearMatchContext("m1");
            Assert.AreEqual(string.Empty, _context.CurrentMatchId);
            Assert.AreEqual(-1, _context.CurrentPlayerId);
            Assert.AreEqual(0, _context.CurrentFrame);
        }

        [Test]
        public void 帧推进_拒绝旧局且实例与已记录快照独立()
        {
            var other = new BattleLogContext();
            _context.SetMatchContext("new-match", 2);
            other.SetMatchContext("other-match", 8);
            _context.SetFrame("new-match", 42);
            Log.Info("snapshot", GameLogTags.Battle);
            _context.SetFrame("old-match", 999);
            Assert.AreEqual(42, _context.CurrentFrame, "旧局不能推进当前局");
            _context.SetFrame("new-match", 43);
            Assert.AreEqual(0, other.CurrentFrame);
            Assert.AreEqual("other-match", other.CurrentMatchId);
            Assert.AreEqual(8, other.CurrentPlayerId);
            BattleLogSnapshot snapshot = BattleLogFields.Read(Log.Recent[0]);
            Assert.AreEqual("new-match", snapshot.MatchId);
            Assert.AreEqual(42, snapshot.Frame, "记录保留采样时字段");
            Assert.AreEqual(2, snapshot.PlayerId);
        }

        [Test]
        public void 未开局日志_上下文为空()
        {
            Log.Info("boot");
            LogEntry entry = Log.Recent[0];
            Assert.AreEqual(string.Empty, BattleLogFields.Read(entry).MatchId);
            Assert.AreEqual(-1, BattleLogFields.Read(entry).PlayerId);
        }
    }
}
