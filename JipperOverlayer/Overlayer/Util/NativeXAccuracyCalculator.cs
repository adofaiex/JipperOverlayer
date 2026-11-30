using System;

namespace JipperOverlayer.Overlayer.Util;

/// <summary>
/// Rebuilds the game's native X-accuracy value from hit-margin counts. The game
/// checkpoint save restores the hit list/count array but not every derived
/// counter used by scrMarginTracker.CalculatePercentAcc.
/// </summary>
internal static class NativeXAccuracyCalculator
{
    internal static float Calculate(
        int[] hitCounts,
        int[] weightedMarginIndexes,
        double[] weights,
        int failedFloorIndex,
        int checkpointsUsed,
        bool isEditor)
    {
        if (hitCounts == null || weightedMarginIndexes == null || weights == null
            || weightedMarginIndexes.Length != weights.Length)
            return 1f;

        double weightedHits = 0;
        double playerHitMarginCount = 0;
        for (int i = 0; i < weightedMarginIndexes.Length; i++)
        {
            int margin = weightedMarginIndexes[i];
            if (margin < 0 || margin >= hitCounts.Length) continue;

            int count = hitCounts[margin];
            if (count < 0 || double.IsNaN(weights[i]) || double.IsInfinity(weights[i]))
                return 1f;

            weightedHits += count * weights[i];
            playerHitMarginCount += count;
        }

        int failedFloors = failedFloorIndex >= 0 && failedFloorIndex < hitCounts.Length
            ? hitCounts[failedFloorIndex]
            : 0;
        if (failedFloors < 0) return 1f;

        // Match scrMarginTracker.CalculatePercentAcc: FailedFloor belongs to
        // PlayerHitMarginTypes and is also added as `hits` in the denominator.
        double denominator = playerHitMarginCount + failedFloors;
        double xAccuracy = denominator > 0 ? weightedHits / denominator : 1d;
        if (!isEditor && checkpointsUsed > 0)
            xAccuracy *= Math.Pow(0.9875d, checkpointsUsed);

        return double.IsNaN(xAccuracy) || double.IsInfinity(xAccuracy)
            ? 1f
            : (float)xAccuracy;
    }
}
