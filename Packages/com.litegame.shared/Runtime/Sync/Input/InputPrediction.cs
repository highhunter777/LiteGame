using LiteSim.Input;

namespace LiteSync.Input
{
    /// <summary>缺少真实输入时沿用连续意图；离散行为与开火均不预测。</summary>
    public static class InputPrediction
    {
        public static SimInputFrame Carry(in SimInputFrame previous)
        {
            SimInputFrame carried = previous;
            carried.Buttons &= SimInputFrame.PredictedButtons;
            return carried;
        }
    }
}
