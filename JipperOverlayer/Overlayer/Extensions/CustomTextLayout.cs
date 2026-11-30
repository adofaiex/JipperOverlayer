using UnityEngine;

namespace JipperOverlayer.Overlayer.ExtendedOverlay;

/// <summary>Shared visibility and spacing rules for custom rows in every overlay stack.</summary>
internal static class CustomTextLayout
{
    internal static bool IsVisible(CustomTextLine line, bool outsidePlay)
        => line != null && line.Enabled && !string.IsNullOrEmpty(line.Template) && (!outsidePlay || line.ShowOutsidePlay);

    internal static float Advance(CustomTextLine line, float preferredHeight)
        => Mathf.Max(35f, (line.AutoHeight ? preferredHeight : line.Height) + 4f);
}
