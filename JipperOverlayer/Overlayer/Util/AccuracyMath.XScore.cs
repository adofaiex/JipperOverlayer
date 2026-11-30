using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace JipperOverlayer.Overlayer.Util;

internal static partial class AccuracyMath
{
    public const int XPerfectValue = 2;

    private static readonly ConditionalWeakTable<scrMarginTracker, XScoreProgress> XScoreProgressByTracker = new();

    internal static XScoreProgress ProgressFor(scrMarginTracker tracker) =>
        XScoreProgressByTracker.GetValue(tracker, _ => new XScoreProgress());

    internal static void ResetXScoreProgress(scrMarginTracker tracker) => XScoreProgressByTracker.Remove(tracker);

    internal static bool IsCurrentProgress(scrMarginTracker tracker, XScoreProgress progress) =>
        tracker != null && XScoreProgressByTracker.TryGetValue(tracker, out var current) && ReferenceEquals(current, progress);

    /// <summary>计分判定数；非推进的额外按键不消耗一块地板的满分。</summary>
    public static int GetScoredJudgedTiles(int[] hits, scrMarginTracker tracker = null)
    {
        if (hits == null) return 0;
        int sum = 0;
        for (int i = 0; i < hits.Length; i++) sum += hits[i];
        int extraPresses = tracker != null && XScoreProgressByTracker.TryGetValue(tracker, out var progress)
            ? progress.ExcludedCount(tracker.hitMargins) : 0;
        return sum - HitMarginCompat.Get(hits, HitMarginCompat.Auto)
            - HitMarginCompat.Get(hits, HitMarginCompat.Midspin) - extraPresses;
    }

    /// <summary>当前满分与潜力分；原生当前分、地图满分及真正的失误判定保持不变。</summary>
    public static void GetXScoreValues(int[] hits, int xScore, int mapMax,
        out int maxXScore, out int potentialXScore, scrMarginTracker tracker = null)
    {
        int scored = GetScoredJudgedTiles(hits, tracker);
        int remaining = Math.Max(0, mapMax / XPerfectValue - scored);
        maxXScore = scored * XPerfectValue;
        potentialXScore = xScore + remaining * XPerfectValue;
    }
}

/// <summary>
/// Only records TooEarly events observed inside SwitchChosen. A confirmed scoring-floor
/// advance or a terminal failure keeps the event; a live, non-advancing press is excluded.
/// Native history indices let checkpoint truncation remove precisely those exclusions.
/// </summary>
internal sealed class XScoreProgress
{
    internal sealed class Attempt
    {
        internal Attempt Parent;
        internal int StartSeqId;
        internal bool Advanced, Restored, FailureObserved;
        internal scrPlayer Player;
        internal readonly List<Entry> Entries = new();
    }

    internal sealed class Entry
    {
        internal IList<HitMargin> History;
        internal int Index, TerminalGeneration, TerminalHistoryCount;
        internal bool Confirmed;
        internal scrPlayer Player;
    }

    private IList<HitMargin> _history;
    private Attempt _active;
    private readonly List<Entry> _excluded = new();
    private Entry _pendingTerminal;
    private int _terminalGeneration;

    internal scrPlayer CurrentPlayer => _active?.Player;

    internal Attempt Begin(IList<HitMargin> history, int seqId, scrPlayer player)
    {
        ValidateHistory(history);
        bool failed = player.failBar?.DidFail(false) ?? true;
        if (!failed || !player.alive || !ReferenceEquals(_pendingTerminal?.Player, player)) InvalidateTerminal();
        ObserveFailure(failed);
        return _active = new Attempt { Parent = _active, StartSeqId = seqId, Player = player, FailureObserved = failed };
    }

    internal Entry BeforeHit(IList<HitMargin> history, HitMargin margin, bool alive)
    {
        ValidateHistory(history);
        if (_active == null) { InvalidateTerminal(); return null; }
        bool failed = CurrentPlayer.failBar?.DidFail(false) ?? true;
        bool crossedFailure = !_active.FailureObserved && failed;
        if (!failed || !ReferenceEquals(_pendingTerminal?.Player, CurrentPlayer)) InvalidateTerminal();
        // A nested attempt or a second judgement cannot claim an already-observed crossing.
        ObserveFailure(failed);
        if (_active.Advanced || !alive || (int)margin != HitMarginCompat.TooEarly)
        {
            InvalidateTerminal();
            return null;
        }
        var entry = new Entry { History = history, Index = history.Count, Player = CurrentPlayer };
        _excluded.Add(entry);
        _active.Entries.Add(entry);
        // More strict-hold inputs can run before failBar.Update. Keep the original
        // crossing entry while subsequent observed non-advancing TooEarly inputs extend its history.
        if (crossedFailure)
        {
            entry.TerminalGeneration = _terminalGeneration;
            _pendingTerminal = entry;
        }
        if (_pendingTerminal != null) _pendingTerminal.TerminalHistoryCount = history.Count + 1;
        return entry;
    }

    private void ObserveFailure(bool failed)
    {
        if (!failed) return;
        for (var attempt = _active; attempt != null; attempt = attempt.Parent) attempt.FailureObserved = true;
    }

    private void InvalidateTerminal()
    {
        _pendingTerminal = null;
        _terminalGeneration++;
    }

    internal Entry TakeTerminal(IList<HitMargin> history, scrPlayer player)
    {
        ValidateHistory(history);
        var entry = _pendingTerminal;
        _pendingTerminal = null; // Every Die attempt consumes it, including a surviving/noFail attempt.
        return entry != null && entry.Confirmed && ReferenceEquals(entry.Player, player)
            && IsPresent(entry) && player.failBar?.DidFail(false) == true ? entry : null;
    }

    internal bool RestoreTerminal(Entry entry, IList<HitMargin> history)
    {
        if (entry == null || entry.TerminalGeneration != _terminalGeneration
            || !ReferenceEquals(_history, history) || entry.TerminalHistoryCount != history.Count || !IsPresent(entry)) return false;
        return _excluded.Remove(entry);
    }

    internal void CompleteHit(Entry entry)
    {
        if (entry == null) return;
        // A prefix alone is not an event: an exception before the native append must
        // never cause the next event reusing this history index to be excluded.
        entry.Confirmed = IsPresent(entry);
        if (!entry.Confirmed)
        {
            _excluded.Remove(entry);
            if (_pendingTerminal != null) InvalidateTerminal();
        }
    }

    internal bool Advance(int targetSeqId, bool playerHitFloor)
    {
        InvalidateTerminal();
        if (_active == null || !playerHitFloor || targetSeqId <= _active.StartSeqId) return false;
        _active.Advanced = true;
        return _active.Restored |= Restore(_active);
    }

    internal bool End(Attempt attempt, bool alive)
    {
        if (attempt == null) return false;
        bool changed = attempt.Restored | (!alive && Restore(attempt));
        if (ReferenceEquals(_active, attempt)) _active = attempt.Parent;
        return changed;
    }

    private bool Restore(Attempt attempt)
    {
        bool changed = false;
        foreach (var entry in attempt.Entries)
        {
            changed |= _excluded.Remove(entry);
            if (ReferenceEquals(_pendingTerminal, entry)) InvalidateTerminal();
        }
        return changed;
    }

    internal int ExcludedCount(IList<HitMargin> history)
    {
        if (!ReferenceEquals(_history, history)) Synchronize(history);
        int count = 0;
        foreach (var entry in _excluded) if (IsPresent(entry)) count++;
        return count;
    }

    internal void Synchronize(IList<HitMargin> history)
    {
        // An explicit checkpoint synchronization ends the causal window even if nothing was truncated.
        InvalidateTerminal();
        ValidateHistory(history);
    }

    private void ValidateHistory(IList<HitMargin> history)
    {
        if (!ReferenceEquals(_history, history))
        {
            InvalidateTerminal();
            _history = history;
            _excluded.Clear();
        }
        else
        {
            _excluded.RemoveAll(entry => !entry.Confirmed || !IsPresent(entry));
            // Only observed TooEarly appends may extend the causal history. Do not
            // borrow a prior press after an unobserved batch append or truncation.
            if (_pendingTerminal != null && (_pendingTerminal.TerminalHistoryCount != history.Count
                || !IsPresent(_pendingTerminal))) InvalidateTerminal();
        }
    }

    private bool IsPresent(Entry entry) => ReferenceEquals(_history, entry.History)
        && entry.Index >= 0 && entry.Index < entry.History.Count
        && (int)entry.History[entry.Index] == HitMarginCompat.TooEarly;
}
