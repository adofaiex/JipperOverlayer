using System;
using JipperOverlayer.Overlayer.Util;

internal static class NativeXAccuracyChecks
{
    private static int _checks;

    internal static void Run()
    {
        var restoredCounts = new int[8];
        restoredCounts[1] = 3; // XPerfect
        restoredCounts[2] = 2; // EarlyPerfect

        double restoredWeightedHits = restoredCounts[1] + restoredCounts[2] * 0.75d;
        double staleNativeValue = restoredWeightedHits / 0d;
        Check(double.IsPositiveInfinity(staleNativeValue), "checkpoint-style stale derived denominator reproduces Infinity");

        float rebuilt = NativeXAccuracyCalculator.Calculate(
            restoredCounts,
            weightedMarginIndexes: new[] { 1, 2, 4 },
            weights: new[] { 1d, 0.75d, 0.2d },
            failedFloorIndex: 4,
            checkpointsUsed: 1,
            isEditor: false);
        float expected = (float)((3d + 2d * 0.75d) / 5d * Math.Pow(0.9875d, 1));
        Check(NearlyEqual(rebuilt, expected), "restored hit counts rebuild the native weighted XAccuracy and checkpoint penalty");
        Check(!float.IsNaN(rebuilt) && !float.IsInfinity(rebuilt), "rebuilt checkpoint XAccuracy stays finite");

        var withFailedFloor = new int[8];
        withFailedFloor[1] = 2;
        withFailedFloor[4] = 1; // FailedFloor is in the native weight table and is added to the denominator again.
        float failedFloorValue = NativeXAccuracyCalculator.Calculate(
            withFailedFloor,
            new[] { 1, 4 },
            new[] { 1d, 0.2d },
            failedFloorIndex: 4,
            checkpointsUsed: 0,
            isEditor: false);
        Check(NearlyEqual(failedFloorValue, (2d + 0.2d) / 4d), "FailedFloor follows the game's weighted numerator and denominator");

        float editorValue = NativeXAccuracyCalculator.Calculate(
            restoredCounts,
            new[] { 1, 2, 4 },
            new[] { 1d, 0.75d, 0.2d },
            failedFloorIndex: 4,
            checkpointsUsed: 2,
            isEditor: true);
        Check(NearlyEqual(editorValue, (3d + 2d * 0.75d) / 5d), "editor XAccuracy omits the gameplay checkpoint penalty");

        var empty = NativeXAccuracyCalculator.Calculate(
            new int[8], new[] { 1, 2 }, new[] { 1d, 0.75d },
            failedFloorIndex: 4, checkpointsUsed: 0, isEditor: false);
        Check(empty == 1f, "zero judged hits use the game's full-accuracy fallback");

        Console.WriteLine($"Native XAccuracy checks: {_checks} passed");
    }

    private static bool NearlyEqual(double actual, double expected) => Math.Abs(actual - expected) < 0.000001d;

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Native XAccuracy: " + label);
        _checks++;
    }
}
