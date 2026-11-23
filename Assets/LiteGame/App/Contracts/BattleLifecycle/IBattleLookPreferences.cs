namespace LiteGame.App.Contracts.BattleLifecycle
{
    public interface IBattleLookPreferences
    {
        float SensitivityMultiplier { get; }
        float AdsScaleMultiplier { get; }
        bool InvertY { get; }
    }
}
