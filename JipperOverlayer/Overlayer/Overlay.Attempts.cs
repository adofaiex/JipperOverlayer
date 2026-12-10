using JipperOverlayer.Overlayer.Tags;

namespace JipperOverlayer.Overlayer;

public partial class Overlay
{
    // Only undo an entry this overlay actually added. Looking up the current floor alone
    // can subtract an older attempt when the overlay was attached partway through a run.
    private sealed class AttemptEntry(PlayCount.Hash map, float start, float multiplier,
        object controller, object firstFloor, int? waitForStartCount)
    {
        internal readonly PlayCount.Hash Map = map;
        internal readonly float Start = start;
        internal readonly float Multiplier = multiplier;
        internal readonly object Controller = controller;
        internal readonly object FirstFloor = firstFloor;
        internal readonly int? WaitForStartCount = waitForStartCount;
    }

    private AttemptEntry _recordedAttempt;
    // Disabling the mod reloads PlayCount on re-enable, so retain the key, not the PlayData object.
    private static AttemptEntry _detachedAttempt;

    public void Show(int floor, bool suppressNativeUI = false)
        => ShowCore(floor, suppressNativeUI, newAttempt: true);

    internal void AttachToRun(int floor, bool suppressNativeUI = false)
        => ShowCore(floor, suppressNativeUI, newAttempt: false);

    public void Hide() => HideCore(cancelUnplayedAttempt: true);

    private void StartAttemptAccounting(bool newAttempt)
    {
        var detached = _detachedAttempt;
        _detachedAttempt = null;
        if (!newAttempt)
        {
            if (detached != null && detached.Map.Equals(LastHash) && detached.Start == StartProgress
                && MatchesCurrentRun(detached))
                _recordedAttempt = detached;
            return;
        }

        _recordedAttempt = null;
        GameTags.SessionAttemptCount++;
        if (AutoOnceEnabled) return;
        var data = PlayCount.GetData(LastHash);
        if (data == null) return;

        data.AddAttempts(StartProgress, LastMultiplier);
        _recordedAttempt = new AttemptEntry(LastHash, StartProgress, LastMultiplier,
            GameRefs.ControllerInstance, GameRefs.FirstFloor, GameRefs.WaitForStartCount);
    }

    private bool FinishAttemptAccounting(bool cancelUnplayedAttempt, float? finalProgress)
    {
        var attempt = _recordedAttempt;
        _recordedAttempt = null;
        if (attempt == null || AutoOnceEnabled || finalProgress != attempt.Start) return false;
        if (!cancelUnplayedAttempt)
        {
            if (MatchesCurrentRun(attempt)) _detachedAttempt = attempt;
            return false;
        }

        var data = PlayCount.GetData(attempt.Map);
        if (data == null || data.GetAttempts(attempt.Start, attempt.Multiplier) <= 0) return false;

        data.RemoveAttempts(attempt.Start, attempt.Multiplier);
        return true;
    }

    private static bool MatchesCurrentRun(AttemptEntry attempt)
        => attempt.Controller != null && attempt.FirstFloor != null && attempt.WaitForStartCount.HasValue
            && ReferenceEquals(attempt.Controller, GameRefs.ControllerInstance)
            && ReferenceEquals(attempt.FirstFloor, GameRefs.FirstFloor)
            && attempt.WaitForStartCount == GameRefs.WaitForStartCount;
}
