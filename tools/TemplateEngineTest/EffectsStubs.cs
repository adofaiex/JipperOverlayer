using System;
using System.Collections.Generic;
using System.Reflection;

internal enum Difficulty
{
    Lenient,
    Normal,
    Strict,
}

internal static class GCS
{
    internal static Difficulty difficulty = Difficulty.Normal;
}

internal sealed class scnGame
{
    internal static scnGame instance = null;
    internal object levelData = null;
}

internal static class RDString
{
    internal static string Get(string key) => null;
    internal static string Get(string key, Dictionary<string, object> values) => null;
}

namespace HarmonyLib
{
    internal static class AccessTools
    {
        internal static FieldInfo Field(Type type, string name) => null;
        internal static PropertyInfo Property(Type type, string name) => null;
    }
}

namespace JipperOverlayer.Overlayer.Localization
{
    internal static class Tr
    {
        internal enum Key { PotCur, PotPot, PotBoth, PotBothOne, XfmtWithMax, XfmtMaxMinus, XfmtValue, TmAvg, TmBoth, TmBothOne, TmHit }
        internal static string Get(Key key) => key.ToString();
    }
}

namespace JipperOverlayer.Overlayer
{
    internal static partial class GameRefs
    {
        internal static int CheckpointsUsed => 0;
    }

    internal static partial class VersionSafe
    {
        internal static bool IsCoopMode() => false;
    }
}

namespace JipperOverlayer.Overlayer.Util
{
    internal static partial class HitMarginCompat
    {
        internal const int XPerfect = 10;
        internal const int PerfectMinus = 11;
        internal const int PerfectPlus = 12;
        internal const int EarlyPerfect = 13;
        internal const int LatePerfect = 14;
        internal const int TooEarly = 15;
        internal const int TooLate = 16;
        internal const int FailMiss = 20;
        internal const int FailOverload = 17;
        internal const int Multipress = 18;
        internal const int OverPress = 19;
    }
}
