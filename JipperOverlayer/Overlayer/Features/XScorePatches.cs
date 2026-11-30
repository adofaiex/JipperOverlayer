using System;
using System.Reflection;
using HarmonyLib;
using JipperOverlayer.Overlayer.Util;

namespace JipperOverlayer.Overlayer.Features;

// These observers are independent of ShowXScore: score tags also consume their state.
[HarmonyPatch(typeof(scrPlanet), "SwitchChosen")]
internal static class XScoreSwitchChosenPatch
{
    internal sealed class Scope
    {
        internal XScoreProgress Progress;
        internal XScoreProgress.Attempt Attempt;
        internal scrPlayer Player;
    }

    internal static void Prefix(scrPlanet __instance, out Scope __state)
    {
        __state = null;
        var player = __instance.player;
        if (player?.marginTracker == null) return;
        var progress = AccuracyMath.ProgressFor(player.marginTracker);
        __state = new Scope
        {
            Progress = progress,
            Player = player,
            Attempt = progress.Begin(player.marginTracker.hitMargins, __instance.currfloor?.seqID ?? -1, player)
        };
    }

    internal static Exception Finalizer(Exception __exception, Scope __state)
    {
        if (__state != null && __state.Progress.End(__state.Attempt, __state.Player.alive))
        {
            // SwitchChosen returns before scrPlayer.Hit assigns chosenPlanet. The
            // correction is history-based, so this final classification can redraw
            // both native HUD paths without reading the still-old planet position.
            GameLifecycleHelper.GetOverlay()?.UpdateAccuracy(__state.Player.playerID);
        }
        return __exception;
    }
}

[HarmonyPatch(typeof(scrMarginTracker), nameof(scrMarginTracker.AddHit))]
internal static class XScoreAddHitPatch
{
    internal static void Prefix(scrMarginTracker __instance, HitMargin hit, out XScoreProgress.Entry __state)
    {
        var progress = AccuracyMath.ProgressFor(__instance);
        __state = progress.BeforeHit(__instance.hitMargins, hit, progress.CurrentPlayer?.alive ?? true);
    }

    internal static Exception Finalizer(Exception __exception, scrMarginTracker __instance, XScoreProgress.Entry __state)
    {
        AccuracyMath.ProgressFor(__instance).CompleteHit(__state);
        return __exception;
    }
}

[HarmonyPatch(typeof(scrPlanet), "MoveToNextFloor")]
internal static class XScoreMoveToNextFloorPatch
{
    private static readonly FieldInfo AutoPlayedFloor = typeof(scrFloor).GetField("shouldBeAutoPlayed",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    internal static void Postfix(scrPlanet __instance, scrFloor floor)
    {
        var tracker = __instance.player?.marginTracker;
        if (tracker == null || floor == null) return;
        bool automatic = AutoPlayedFloor != null ? (bool)AutoPlayedFloor.GetValue(floor) : floor.auto;
        // A non-hit MovePlanet/portal move has no active SwitchChosen scope. A
        // repeated target or auto/midspin floor cannot turn an extra press into a
        // new scored floor. No seqID, currentSeqID or chosenPlanet is accumulated.
        AccuracyMath.ProgressFor(tracker).Advance(floor.seqID,
            floor.seqID > 0 && !automatic && !floor.midSpin);
    }
}

[HarmonyPatch(typeof(scrPlayer), nameof(scrPlayer.Die))]
internal static class XScoreDeathPatch
{
    internal sealed class Scope
    {
        internal scrMarginTracker Tracker;
        internal XScoreProgress Progress;
        internal XScoreProgress.Entry Entry;
        internal bool WasAlive;
    }

    internal static void Prefix(scrPlayer __instance, out Scope __state)
    {
        __state = null;
        var tracker = __instance.marginTracker;
        if (tracker == null) return;
        var progress = AccuracyMath.ProgressFor(tracker);
        var entry = progress.TakeTerminal(tracker.hitMargins, __instance);
        if (entry != null) __state = new Scope
        {
            Tracker = tracker, Progress = progress, Entry = entry, WasAlive = __instance.alive
        };
    }

    internal static Exception Finalizer(Exception __exception, scrPlayer __instance, bool overload, Scope __state)
    {
        // The prefix consumes even rejected or throwing Die calls. Never let noFail,
        // safe floors or spare lives lend their earlier press to an unrelated death.
        if (__exception == null && overload && __state is { WasAlive: true } && !__instance.alive
            && ReferenceEquals(__state.Tracker, __instance.marginTracker)
            && AccuracyMath.IsCurrentProgress(__state.Tracker, __state.Progress)
            && __state.Progress.RestoreTerminal(__state.Entry, __state.Tracker.hitMargins))
            GameLifecycleHelper.GetOverlay()?.UpdateAccuracy(__instance.playerID);
        return __exception;
    }
}

[HarmonyPatch(typeof(scrMarginTracker), nameof(scrMarginTracker.Reset))]
internal static class XScoreResetPatch
{
    internal static void Postfix(scrMarginTracker __instance) => AccuracyMath.ResetXScoreProgress(__instance);
}

[HarmonyPatch(typeof(scrMarginTracker), "RevertToLastCheckpoint")]
internal static class XScoreRevertPatch
{
    internal static void Postfix(scrMarginTracker __instance) =>
        AccuracyMath.ProgressFor(__instance).Synchronize(__instance.hitMargins);
}
