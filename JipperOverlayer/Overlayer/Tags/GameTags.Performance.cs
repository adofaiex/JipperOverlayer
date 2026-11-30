namespace JipperOverlayer.Overlayer.Tags;

internal static partial class GameTags
{
    /// <summary>Read the independent frame sampler, never a hidden built-in row's last value.
    /// A positive window is in milliseconds and holds its average for that interval.</summary>
    [Tag("Fps", TagState.None)]
    internal static double Fps(double windowMs = 0) => R(FpsTracker.Fps(windowMs));
}
