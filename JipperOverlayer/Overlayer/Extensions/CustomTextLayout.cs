using UnityEngine;

namespace JipperOverlayer.Overlayer.ExtendedOverlay;

/// <summary>Shared visibility and spacing rules for custom rows in every overlay stack.</summary>
internal static class CustomTextLayout
{
    internal const float StackStep = 35f;
    private const float StackGap = 5f;
    internal static bool IsVisible(CustomTextLine line, bool outsidePlay)
        => line != null && line.Enabled && !string.IsNullOrEmpty(line.Template) && (!outsidePlay || line.ShowOutsidePlay);

    internal static float Advance(CustomTextLine line, float preferredHeight)
        => Mathf.Max(StackStep, (line.AutoHeight ? preferredHeight : line.Height) + 4f);

    internal static bool JudgementMayGrowUp(bool coop, bool judgementUp) => !coop && !judgementUp;

    // Judgement is a bottom-pivot child of the canvas; its anchored Y is its
    // distance from the lower edge in canvas units, before scaling child rows.
    internal static bool JudgementRowFallsBelow(float bottomY, float scaleY, float rowY)
        => scaleY > 0f && bottomY + rowY * scaleY < 0f;

    internal static float JudgementStart(bool growsUp, float occupiedTop)
        => growsUp ? occupiedTop + StackGap : -StackStep;

    internal static float PlaceJudgementRow(ref float cursor, bool growsUp, float advance, float offsetY)
    {
        float y = cursor + offsetY;
        cursor += growsUp ? advance : -advance;
        return y;
    }

    internal static float JudgementOccupiedTop(float judgeTop, float hitStart, float hitTop, bool sameColumn)
        => sameColumn && hitStart < judgeTop + StackStep && hitTop > judgeTop ? hitTop : judgeTop;

    internal static bool JudgementSharesColumn(float rowCenter, float rowWidth, float hitCenter, float hitWidth)
        => System.Math.Abs(rowCenter - hitCenter) < (rowWidth + hitWidth) * 0.5f;
}
