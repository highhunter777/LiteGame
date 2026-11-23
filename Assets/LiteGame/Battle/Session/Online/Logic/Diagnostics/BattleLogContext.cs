using LiteFramework.Core.Logging;

namespace LiteGame.Battle.Session.Online.Logic.Diagnostics
{
    public readonly struct BattleLogSnapshot
    {
        public readonly string MatchId;
        public readonly int Frame;
        public readonly int PlayerId;

        public BattleLogSnapshot(string matchId, int frame, int playerId)
        { MatchId = matchId ?? string.Empty; Frame = frame; PlayerId = playerId; }
    }

    /// <summary>产品对局日志关联状态；帧推进仅更新数值，记录时才生成不可变字段快照。</summary>
    public sealed class BattleLogContext
    {
        private readonly object _gate = new object();
        private string _matchId = string.Empty;
        private int _frame;
        private int _playerId = -1;
        public string CurrentMatchId { get { lock (_gate) return _matchId; } }
        public int CurrentFrame { get { lock (_gate) return _frame; } }
        public int CurrentPlayerId { get { lock (_gate) return _playerId; } }

        public void SetMatchContext(string matchId, int playerId)
        {
            lock (_gate) { _matchId = matchId ?? string.Empty; _playerId = playerId; _frame = 0; }
        }

        public void SetFrame(string matchId, int frame)
        {
            lock (_gate) { if (_matchId == matchId) _frame = frame; }
        }

        public void ClearMatchContext(string matchId)
        {
            lock (_gate)
            {
                if (_matchId != matchId) return;
                _matchId = string.Empty; _frame = 0; _playerId = -1;
            }
        }

        public LogFields CaptureFields()
        {
            lock (_gate) return BattleLogFields.Create(new BattleLogSnapshot(_matchId, _frame, _playerId));
        }
    }

    public static class BattleLogFields
    {
        public const string MatchId = "mid";
        public const string Frame = "f";
        public const string PlayerId = "p";

        public static LogFields Create(in BattleLogSnapshot snapshot) => new LogFields(
            new LogField(MatchId, snapshot.MatchId), new LogField(Frame, snapshot.Frame),
            new LogField(PlayerId, snapshot.PlayerId));

        public static BattleLogSnapshot Read(in LogEntry entry)
        {
            LogFields fields = entry.Fields;
            string match = fields != null && fields.TryGetValue(MatchId, out LogField m) && !m.IsNumber
                ? m.Text : string.Empty;
            int frame = fields != null && fields.TryGetValue(Frame, out LogField f) && f.IsNumber
                ? (int)f.Number : 0;
            int player = fields != null && fields.TryGetValue(PlayerId, out LogField p) && p.IsNumber
                ? (int)p.Number : -1;
            return new BattleLogSnapshot(match, frame, player);
        }
    }
}
