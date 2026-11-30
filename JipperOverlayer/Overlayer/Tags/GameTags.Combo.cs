using JipperOverlayer.Overlayer.Features;

namespace JipperOverlayer.Overlayer.Tags;

internal static partial class GameTags
{
    [Tag("Combo")]
    internal static double Combo() => GameLifecycleHelper.ComboCount;

    /// <summary>本次尝试内的最大连击（Overlay.UpdateCombo 记录峰值）。</summary>
    [Tag("MaxCombo")]
    internal static double MaxCombo() => O?.MaxCombo ?? 0;

    /// <summary>当前连击加剩余可增长连击的地板；跳过 midspin，自动地板跟随自动连击设置。</summary>
    [Tag("MaxPossibleCombo")]
    internal static double MaxPossibleCombo() => Combo() + ComboMath.GetRemainingComboFloors(SeqId);
}
