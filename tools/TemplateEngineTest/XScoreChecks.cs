using System;
using System.Collections.Generic;
using JipperOverlayer;
using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.Features;
using JipperOverlayer.Overlayer.Util;

internal static class XScoreChecks
{
    private static int _passed, _failed;
    private const int FailedFloor = 21;
    private static HitMargin H(int value) => (HitMargin)value;

    internal static void Run()
    {
        _passed = _failed = 0;
        Overlay.Instance = new Overlay();
        try
        {
            CheckRegistration();
            CheckTwoFloors();
            CheckMarginsAndNonHitMoves();
            CheckClassificationAndRepaint();
            CheckLifecycleAndPlayers();
            CheckExceptionsAndNestedAttempts();
            CheckDeferredTerminalFailure();
            CheckRepeatedDeferredInputs();
            CheckDeferredCausalBoundaries();
        }
        finally { Overlay.AccuracyUpdated = null; }
        Console.WriteLine($"XScore production checks: {_passed} passed / {_failed} failed");
        if (_failed != 0) throw new InvalidOperationException("XScore regression checks failed");
    }

    private static void Check(bool ok, string label, string detail = "")
    {
        if (ok) _passed++;
        else { _failed++; Console.WriteLine("FAIL XScore: " + label + " " + detail); }
    }

    private static void CheckRegistration()
    {
        PatchManager.Registrations.Clear();
        V141Patches.RegisterAll();
        foreach (var patch in new[] { typeof(XScoreSwitchChosenPatch), typeof(XScoreAddHitPatch),
            typeof(XScoreMoveToNextFloorPatch), typeof(XScoreResetPatch), typeof(XScoreRevertPatch), typeof(XScoreDeathPatch) })
            Check(PatchManager.Registrations.TryGetValue(patch, out var enabled) && enabled(),
                "native observer registered independently of built-in visibility: " + patch.Name);
    }

    private static void CheckTwoFloors()
    {
        var f = new Fixture();
        var first = f.Begin();
        f.DuringNativeAdd = () => f.Values(2, 4, "CalculatePercentAcc inside first AddHit sees new judgement before finalizer");
        f.Add(H(HitMarginCompat.XPerfect));
        f.DuringNativeAdd = null;
        f.Values(2, 4, "first AddHit already has one floor before Move/chosenPlanet assignment");
        f.Move(1); f.End(first); f.Planet.currfloor.seqID = 1;
        f.Values(2, 4, "first Move does not count the same hit twice");
        var extra = f.Begin();
        f.DuringNativeAdd = () => f.Values(2, 4, "CalculatePercentAcc inside extra TooEarly has no transient extra floor");
        f.Add(H(HitMarginCompat.TooEarly));
        f.DuringNativeAdd = null;
        f.Values(2, 4, "extra TooEarly during AddHit does not consume the second floor");
        f.End(extra);
        f.Values(2, 4, "extra TooEarly final classification preserves potential");
        var last = f.Begin();
        f.Add(H(HitMarginCompat.XPerfect));
        f.Values(4, 4, "second AddHit before movement has no one-floor lag");
        f.Move(2); f.End(last);
        f.Values(4, 4, "two manual floors XPerfect/extra TooEarly/XPerfect");
        AccuracyMath.GetXScoreValues(f.Tracker.hitMarginsCount, f.Tracker.xScore, 4,
            out int max, out _, f.Tracker);
        Check(max - f.Tracker.xScore == 0, "final MAX loss is zero", $"actual loss={max - f.Tracker.xScore}");
        Check(max == 4 && 100.0 * f.Tracker.xScore / max == 100,
            "final XScoreRatio is 100 not 66.67", $"actual x={f.Tracker.xScore} max={max}");
    }

    private static void CheckMarginsAndNonHitMoves()
    {
        foreach (int margin in new[] { HitMarginCompat.PerfectMinus, HitMarginCompat.PerfectPlus,
            HitMarginCompat.EarlyPerfect, HitMarginCompat.VeryEarly, HitMarginCompat.FailMiss })
        {
            var f = new Fixture(); var scope = f.Begin(); f.Add(H(margin));
            int x = margin == HitMarginCompat.PerfectMinus || margin == HitMarginCompat.PerfectPlus ? 1 : 0;
            f.Values(2, x + 2, "real advancing margin retained: " + margin);
            f.Move(1); f.End(scope); f.Values(2, x + 2, "advancing margin not doubled: " + margin);
        }
        var automatic = new Fixture(); var autoScope = automatic.Begin();
        automatic.Add(H(HitMarginCompat.Auto)); automatic.Move(1, auto: true); automatic.End(autoScope);
        automatic.Values(0, 4, "Auto is not scored");
        var midspin = new Fixture(); var midScope = midspin.Begin();
        midspin.Add(H(HitMarginCompat.Midspin)); midspin.Move(1, midspin: true); midspin.End(midScope);
        midspin.Values(0, 4, "midspin is not scored");
        var extra = new Fixture(); var e = extra.Begin(); extra.Add(H(HitMarginCompat.TooEarly)); extra.End(e);
        extra.Move(9); extra.Move(9); extra.Values(0, 4, "non-hit MovePlanet/repeated target cannot restore old extra input");
        var repeated = new Fixture(); repeated.Planet.currfloor.seqID = 7;
        var r = repeated.Begin(); repeated.Add(H(HitMarginCompat.TooEarly)); repeated.Move(7); repeated.End(r);
        repeated.Values(0, 4, "a repeated target is not evidence of a new scoring floor");
        var nonzero = new Fixture(); nonzero.Planet.currfloor.seqID = 10;
        var n = nonzero.Begin(); nonzero.Add(H(HitMarginCompat.XPerfect)); nonzero.Move(11); nonzero.End(n);
        nonzero.Values(2, 4, "nonzero practice start does not count skipped prefix or subtract first hit");
        foreach (bool auto in new[] { false, true })
        {
            var f = new Fixture(); var scope = f.Begin(); f.Add(H(HitMarginCompat.TooEarly));
            f.Move(1, auto: auto, midspin: !auto); f.End(scope);
            f.Values(0, 4, "non-scoring target cannot reclassify early input: auto=" + auto);
        }
    }

    private static void CheckClassificationAndRepaint()
    {
        var advancing = new Fixture(1); int writes = 0, renderedMax = -1, player = -1;
        Overlay.AccuracyUpdated = index =>
        {
            writes++; player = index;
            AccuracyMath.GetXScoreValues(advancing.Tracker.hitMarginsCount, 0, 4,
                out renderedMax, out _, advancing.Tracker);
        };
        var scope = advancing.Begin(); advancing.Add(H(HitMarginCompat.TooEarly));
        advancing.Values(0, 4, "advancing TooEarly remains provisional before authoritative Move");
        advancing.Move(1); advancing.Move(1); advancing.End(scope);
        advancing.Values(2, 2, "debug/allowed advancing TooEarly restored to one scoring floor");
        Check(writes == 1 && player == 1 && renderedMax == 2,
            "production scope exit repaints final advancing classification for correct player",
            $"writes={writes} player={player} max={renderedMax}");

        var terminal = new Fixture(); writes = 0; renderedMax = -1;
        Overlay.AccuracyUpdated = index =>
        {
            writes++;
            AccuracyMath.GetXScoreValues(terminal.Tracker.hitMarginsCount, 0, 4,
                out renderedMax, out _, terminal.Tracker);
        };
        scope = terminal.Begin(); terminal.Add(H(HitMarginCompat.TooEarly));
        terminal.Player.alive = false; terminal.End(scope);
        terminal.Values(2, 2, "terminal TooEarly consumes the genuine failed floor");
        Check(writes == 1 && renderedMax == 2, "terminal reclassification repaints the HUD", $"writes={writes} max={renderedMax}");
        Overlay.AccuracyUpdated = null;
        foreach (int margin in new[] { HitMarginCompat.TooEarly, HitMarginCompat.FailOverload, HitMarginCompat.FailMiss })
        {
            var f = new Fixture(); scope = f.Begin(); f.Player.alive = false; f.Add(H(margin)); f.End(scope);
            f.Values(2, 2, "death before AddHit retains the native terminal judgement: " + margin);
        }
        var failed = new Fixture(); failed.Add(H(FailedFloor)); failed.Add(H(FailedFloor));
        failed.Values(4, 0, "RegisterDeadTiles-style FailedFloor batch remains counted");
    }

    private static void CheckLifecycleAndPlayers()
    {
        var first = new Fixture(0); var second = new Fixture(1);
        var scope = first.Begin(); first.Add(H(HitMarginCompat.TooEarly)); first.End(scope);
        scope = second.Begin(); second.Add(H(HitMarginCompat.XPerfect)); second.End(scope);
        first.Values(0, 4, "player zero extra input is excluded");
        second.Values(2, 4, "player one scoring and history remain independent");
        // Keep an exclusion before a checkpoint and discard the later one.
        int checkpoint = first.Tracker.hitMargins.Count;
        scope = first.Begin(); first.Add(H(HitMarginCompat.TooEarly)); first.End(scope);
        first.Tracker.hitMargins.RemoveRange(checkpoint, first.Tracker.hitMargins.Count - checkpoint);
        first.Recount(); XScoreRevertPatch.Postfix(first.Tracker);
        first.Values(0, 4, "checkpoint restores retained exclusion and drops later history");
        first.Add(H(HitMarginCompat.XPerfect));
        first.Values(2, 4, "append after checkpoint can reuse discarded index at same final length");
        first.Tracker.hitMargins = new List<HitMargin>(); first.Recount(); XScoreResetPatch.Postfix(first.Tracker);
        first.Add(H(HitMarginCompat.XPerfect));
        first.Values(2, 4, "native Reset clears old exclusions");
        second.Values(2, 4, "another player's Reset cannot erase this player");
        // No new lifecycle reset is required merely to read the same history again.
        scope = first.Begin(); first.Add(H(HitMarginCompat.TooEarly)); first.End(scope);
        first.Values(2, 4, "same tracker/history survives display hide and re-read");
        first.Tracker.hitMargins = new List<HitMargin> { H(HitMarginCompat.XPerfect), H(HitMarginCompat.TooEarly) };
        first.Recount();
        first.Values(4, 2, "unobserved replacement history is not guessed from old exclusions");
        var replacementScope = first.Begin(); first.Add(H(HitMarginCompat.TooEarly)); first.End(replacementScope);
        first.Values(4, 2, "new observed extra input is corrected even with unobserved restored prefix");
    }

    private static void CheckExceptionsAndNestedAttempts()
    {
        var f = new Fixture(); var scope = f.Begin();
        XScoreAddHitPatch.Prefix(f.Tracker, H(HitMarginCompat.TooEarly), out var ticket);
        var error = new InvalidOperationException("native append rejected");
        Check(ReferenceEquals(error, XScoreAddHitPatch.Finalizer(error, f.Tracker, ticket)), "AddHit exception is not swallowed");
        Check(ReferenceEquals(error, XScoreSwitchChosenPatch.Finalizer(error, scope)), "SwitchChosen exception is not swallowed");
        f.Add(H(HitMarginCompat.TooEarly));
        f.Values(2, 2, "failed prefix cannot exclude a later event reusing the same index");

        f = new Fixture(); var outer = f.Begin(); var inner = f.Begin();
        f.Add(H(HitMarginCompat.TooEarly)); f.End(inner);
        f.Add(H(HitMarginCompat.TooEarly)); f.Move(1); f.End(outer);
        f.Values(2, 2, "nested scope restores only its own advancing input");
        f = new Fixture(); scope = f.Begin();
        XScoreAddHitPatch.Prefix(f.Tracker, H(HitMarginCompat.TooEarly), out ticket);
        f.AppendNative(H(HitMarginCompat.TooEarly));
        XScoreAddHitPatch.Finalizer(error, f.Tracker, ticket);
        XScoreSwitchChosenPatch.Finalizer(error, scope);
        f.Values(0, 4, "exception after real append keeps its observed non-advance exclusion");
        f = new Fixture(); scope = f.Begin(); f.Add(H(HitMarginCompat.TooEarly));
        // A throwing native MoveToNextFloor never reaches its production postfix.
        XScoreSwitchChosenPatch.Finalizer(error, scope);
        f.Values(0, 4, "throwing movement cannot confirm a scoring-floor advance");
    }

    private static void CheckDeferredTerminalFailure()
    {
        var f = new Fixture(1);
        int writes = 0, player = -1, renderedMax = -1;
        Overlay.AccuracyUpdated = index =>
        {
            writes++; player = index;
            AccuracyMath.GetXScoreValues(f.Tracker.hitMarginsCount, f.Tracker.xScore, 4,
                out renderedMax, out _, f.Tracker);
        };
        f.QueueDeferredFailure(); // Damage crosses the limit, TE appends, SwitchChosen returns alive.
        Check(f.Player.alive, "strict-hold terminal judgement is still alive at SwitchChosen exit");
        f.Values(0, 4, "deferred terminal remains provisional before actual Die");
        f.Die(); // scrFailBar.Update calls Die later, outside SwitchChosen.
        f.Values(2, 2, "later overload death restores the exact strict-hold terminal floor");
        Check(writes == 1 && player == 1 && renderedMax == 2,
            "deferred death repaints correct player after final classification", $"writes={writes} player={player} max={renderedMax}");
        f.Die();
        Check(writes == 1, "duplicate death does not repaint or restore twice");
        Overlay.AccuracyUpdated = null;

        f = new Fixture(); f.QueueDeferredFailure(); f.Die(overload: false);
        f.Values(0, 4, "non-overload death cannot restore a deferred extra press");
        f.Player.alive = true; f.Die();
        f.Values(0, 4, "non-overload death consumes the earlier association");

        f = new Fixture(); var scope = f.Begin();
        f.Player.failBar.Damage(); f.Add(H(HitMarginCompat.TooEarly)); f.End(scope); f.Die();
        f.Values(0, 4, "damage below failure threshold is not a delayed terminal judgement");

        f = new Fixture(); f.Player.failBar.overloadCounter = 1.5f;
        scope = f.Begin(); f.Add(H(HitMarginCompat.TooEarly)); f.End(scope); f.Die();
        f.Values(0, 4, "already-failing scope does not claim an unrelated later TooEarly");

        foreach (string prevention in new[] { "noFail", "safe", "auto", "lives" })
        {
            f = new Fixture(); f.QueueDeferredFailure(); f.Die(survives: true);
            Check(f.Player.alive, prevention + " boundary keeps player alive");
            f.Values(0, 4, prevention + " surviving Die keeps extra press excluded");
            f.Die(overload: false); f.Player.alive = true; f.Die();
            f.Values(0, 4, prevention + " surviving attempt cannot leak into a later death");
        }

        f = new Fixture(); f.QueueDeferredFailure(); f.Player.failBar.overloadCounter = 0;
        f.Die(survives: true); f.Player.failBar.overloadCounter = 1.5f; f.Die();
        f.Values(0, 4, "relieved threshold cannot rearm the old association");

        f = new Fixture(); f.QueueDeferredFailure(); f.Add(H(HitMarginCompat.XPerfect)); f.Die();
        f.Values(2, 4, "new judgement invalidates the terminal association");
        f = new Fixture(); f.QueueDeferredFailure(); f.AppendNative(H(FailedFloor)); f.Die();
        f.Values(2, 2, "unobserved batch append cannot make an earlier entry terminal");

        f = new Fixture(); scope = f.Begin(); f.Add(H(HitMarginCompat.TooEarly)); f.End(scope);
        f.QueueDeferredFailure(); f.Die();
        f.Values(2, 2, "only terminal entry restored, earlier extra TooEarly remains excluded");

        f = new Fixture(); f.Player.failBar.overloadCounter = 1; scope = f.Begin();
        f.Player.failBar.Damage(); f.Add(H(HitMarginCompat.TooEarly)); f.Add(H(HitMarginCompat.TooEarly));
        f.End(scope); f.Die();
        f.Values(2, 2, "second TooEarly stays excluded while the original crossing is restored");

        f = new Fixture(); f.QueueDeferredFailure(); scope = f.Begin(); f.End(scope); f.Die();
        f.Values(2, 2, "a no-judgement input scope does not end a continuing failure");
        f = new Fixture(); f.QueueDeferredFailure(); f.Move(1); f.Die();
        f.Values(0, 4, "later movement invalidates pending death without restoring an old extra");

        f = new Fixture(); f.QueueDeferredFailure(); XScoreRevertPatch.Postfix(f.Tracker); f.Die();
        f.Values(0, 4, "checkpoint synchronization discards even a retained pending association");
        f = new Fixture(); f.QueueDeferredFailure(); XScoreResetPatch.Postfix(f.Tracker); f.Die();
        f.Values(2, 2, "Reset discards the old progress including its pending association");
        f = new Fixture(); f.QueueDeferredFailure();
        f.Tracker.hitMargins = new List<HitMargin> { H(HitMarginCompat.TooEarly) }; f.Recount();
        f.Values(2, 2, "replacement history does not inherit exclusions"); f.Die();
        f.Values(2, 2, "replacement history cannot consume an old terminal association");

        var first = new Fixture(0); var second = new Fixture(1);
        first.QueueDeferredFailure(); second.QueueDeferredFailure(); second.Die();
        first.Values(0, 4, "another player's death cannot restore this player's candidate");
        second.Values(2, 2, "second player consumes only its own terminal candidate");
        first.Die(); first.Values(2, 2, "first player's pending candidate remains independent");

        f = new Fixture(); f.Player.failBar.overloadCounter = 1; scope = f.Begin();
        f.Player.failBar.Damage();
        XScoreAddHitPatch.Prefix(f.Tracker, H(HitMarginCompat.TooEarly), out var ticket);
        var error = new InvalidOperationException("native append failed");
        XScoreAddHitPatch.Finalizer(error, f.Tracker, ticket); f.End(scope);
        f.AppendNative(H(HitMarginCompat.TooEarly)); f.Die();
        f.Values(2, 2, "failed append cannot leave a terminal candidate at a reused index");
        f = new Fixture(); f.QueueDeferredFailure(); f.Die(survives: true, error: error); f.Die();
        f.Values(0, 4, "throwing Die consumes candidate without reclassifying a later death");

        f = new Fixture(); f.QueueDeferredFailure();
        XScoreDeathPatch.Prefix(f.Player, out var deathScope);
        f.Add(H(HitMarginCompat.XPerfect)); f.Player.alive = false;
        XScoreDeathPatch.Finalizer(null, f.Player, true, deathScope);
        f.Values(2, 4, "judgement during Die invalidates the frozen terminal ticket");
    }

    private static void CheckRepeatedDeferredInputs()
    {
        foreach (int presses in new[] { 2, 3 })
        foreach (bool extraPrefix in new[] { false, true })
        {
            var f = new Fixture();
            if (extraPrefix)
            {
                var extra = f.Begin(); f.Add(H(HitMarginCompat.TooEarly)); f.End(extra);
            }
            f.QueueDeferredFailure();
            for (int i = 1; i < presses; i++)
            {
                var scope = f.Begin(); f.Player.failBar.Damage();
                f.Add(H(HitMarginCompat.TooEarly)); f.End(scope);
            }
            Check(f.Player.alive && f.Tracker.hitMargins.Count == presses + (extraPrefix ? 1 : 0),
                $"{presses} strict-hold presses finish alive before failBar.Update, extraPrefix={extraPrefix}");
            f.Values(0, 4, "all pending non-advancing presses remain provisional until actual death");
            f.Die();
            f.Values(2, 2, $"{presses} continuing-failure presses consume only one scoring floor, extraPrefix={extraPrefix}");
            // Checkpoint truncation distinguishes restoring the original crossing
            // from accidentally restoring the last of the same-valued TooEarly entries.
            int retained = extraPrefix ? 2 : 1;
            f.Tracker.hitMargins.RemoveRange(retained, f.Tracker.hitMargins.Count - retained);
            f.Recount(); XScoreRevertPatch.Postfix(f.Tracker);
            f.Values(2, 2, "the exact first crossing remains scored when later extras are truncated");
        }

        var g = new Fixture(); g.QueueDeferredFailure();
        var outer = g.Begin(); var inner = g.Begin();
        g.Add(H(HitMarginCompat.TooEarly)); g.End(inner);
        g.Add(H(HitMarginCompat.TooEarly)); g.End(outer); g.Die();
        g.Values(2, 2, "nested already-failing attempts retain the original crossing only");
        g.Tracker.hitMargins.RemoveRange(1, 2); g.Recount(); XScoreRevertPatch.Postfix(g.Tracker);
        g.Values(2, 2, "nested later inputs do not replace the precise original crossing");

        g = new Fixture(); g.Player.failBar.overloadCounter = 1;
        outer = g.Begin(); inner = g.Begin();
        g.Player.failBar.Damage(); g.Add(H(HitMarginCompat.TooEarly)); g.End(inner);
        g.Add(H(HitMarginCompat.TooEarly)); g.End(outer); g.Die();
        g.Values(2, 2, "inner crossing survives a later outer TooEarly without duplicate claim");

        g = new Fixture(); g.QueueDeferredFailure(); g.Die(survives: true);
        var next = g.Begin(); g.Add(H(HitMarginCompat.TooEarly)); g.End(next); g.Die();
        g.Values(0, 4, "surviving Die consumes the crossing even with more already-failing presses");

        g = new Fixture(); g.QueueDeferredFailure(); g.Die(survives: true);
        g.Player.failBar.overloadCounter = 1; next = g.Begin();
        g.Player.failBar.Damage(); g.Add(H(HitMarginCompat.TooEarly)); g.End(next); g.Die();
        g.Values(2, 2, "new failure after noFail-style survival restores only the new crossing");
        g.Tracker.hitMargins.RemoveAt(1); g.Recount(); XScoreRevertPatch.Postfix(g.Tracker);
        g.Values(0, 4, "old surviving crossing stays excluded after the new one is removed");

        g = new Fixture(); g.QueueDeferredFailure(); g.Player.failBar.overloadCounter = 0;
        next = g.Begin(); g.End(next); g.Player.failBar.overloadCounter = 1.5f; g.Die();
        g.Values(0, 4, "observed relieved failure ends an association even without a new judgement");

        var first = new Fixture(0); var second = new Fixture(1);
        first.QueueDeferredFailure(); second.QueueDeferredFailure();
        next = first.Begin(); first.Add(H(HitMarginCompat.TooEarly)); first.End(next);
        next = second.Begin(); second.Add(H(HitMarginCompat.TooEarly)); second.End(next);
        first.Die(); first.Values(2, 2, "first player's repeated inputs restore only its crossing");
        second.Values(0, 4, "other player's repeated inputs stay provisional until its death");
        second.Die(); second.Values(2, 2, "second player's repeated inputs restore its own crossing");
    }

    private static void CheckDeferredCausalBoundaries()
    {
        var f = new Fixture(); f.QueueDeferredFailure();
        var scope = f.Begin(); f.Add(H(HitMarginCompat.XPerfect)); f.End(scope); f.Die();
        f.Values(2, 4, "a scoped non-TooEarly judgement ends the old causal window");

        f = new Fixture(); f.QueueDeferredFailure(); f.Add(H(HitMarginCompat.TooEarly)); f.Die();
        f.Values(2, 2, "TooEarly outside SwitchChosen cannot extend a pending window");
        f.Tracker.hitMargins.RemoveAt(1); f.Recount(); XScoreRevertPatch.Postfix(f.Tracker);
        f.Values(0, 4, "unscoped TooEarly does not cause an earlier crossing to be restored");

        f = new Fixture(); f.QueueDeferredFailure(); scope = f.Begin();
        // Observe the cleared threshold in BeforeHit rather than a new Begin.
        f.Player.failBar.overloadCounter = 0; f.Add(H(HitMarginCompat.TooEarly)); f.End(scope);
        f.Player.failBar.overloadCounter = 1.5f; f.Die();
        f.Values(0, 4, "BeforeHit observing relief ends the old window before an unrelated failure");

        f = new Fixture(); f.QueueDeferredFailure(); scope = f.Begin();
        XScoreAddHitPatch.Prefix(f.Tracker, H(HitMarginCompat.TooEarly), out var hit);
        XScoreAddHitPatch.Finalizer(new InvalidOperationException("later append rejected"), f.Tracker, hit);
        f.End(scope); f.Die();
        f.Values(0, 4, "a rejected continuation append invalidates its reserved history extension");

        foreach (string boundary in new[] { "scope", "move", "checkpoint", "reset", "replacement", "rawAppend" })
        {
            f = new Fixture(); f.QueueDeferredFailure();
            XScoreDeathPatch.Prefix(f.Player, out var ticket);
            switch (boundary)
            {
                case "scope": scope = f.Begin(); f.Add(H(HitMarginCompat.TooEarly)); f.End(scope); break;
                case "move": f.Move(1); break;
                case "checkpoint": XScoreRevertPatch.Postfix(f.Tracker); break;
                case "reset": XScoreResetPatch.Postfix(f.Tracker); break;
                case "replacement":
                    f.Tracker.hitMargins = new List<HitMargin> { H(HitMarginCompat.TooEarly) }; f.Recount(); break;
                case "rawAppend": f.AppendNative(H(FailedFloor)); break;
            }
            f.Player.alive = false;
            XScoreDeathPatch.Finalizer(null, f.Player, true, ticket);
            int expectedMax = boundary is "reset" or "replacement" or "rawAppend" ? 2 : 0;
            f.Values(expectedMax, 4 - expectedMax, boundary + " during Die invalidates its frozen ticket");
        }
    }

    private sealed class Fixture
    {
        internal readonly scrPlayer Player;
        internal scrMarginTracker Tracker => Player.marginTracker;
        internal readonly scrPlanet Planet;
        internal Action DuringNativeAdd;
        internal Fixture(int player = 0)
        {
            Player = new scrPlayer { playerID = player };
            Planet = new scrPlanet { player = Player, currfloor = new scrFloor() };
        }
        internal void QueueDeferredFailure()
        {
            Player.failBar.overloadCounter = 1f;
            var scope = Begin();
            Player.failBar.Damage();
            Add(H(HitMarginCompat.TooEarly));
            End(scope);
        }
        internal void Die(bool overload = true, bool survives = false, Exception error = null)
        {
            XScoreDeathPatch.Prefix(Player, out var ticket);
            if (!survives) Player.alive = false;
            XScoreDeathPatch.Finalizer(error, Player, overload, ticket);
        }
        internal XScoreSwitchChosenPatch.Scope Begin()
        { XScoreSwitchChosenPatch.Prefix(Planet, out var scope); return scope; }
        internal void End(XScoreSwitchChosenPatch.Scope scope) => XScoreSwitchChosenPatch.Finalizer(null, scope);
        internal void Move(int target, bool auto = false, bool midspin = false) =>
            XScoreMoveToNextFloorPatch.Postfix(Planet, new scrFloor { seqID = target, auto = auto, shouldBeAutoPlayed = auto, midSpin = midspin });
        internal void Add(HitMargin hit)
        {
            XScoreAddHitPatch.Prefix(Tracker, hit, out var ticket);
            AppendNative(hit);
            DuringNativeAdd?.Invoke();
            XScoreAddHitPatch.Finalizer(null, Tracker, ticket);
        }
        internal void AppendNative(HitMargin hit)
        {
            Tracker.hitMargins.Add(hit); Tracker.hitMarginsCount[(int)hit]++;
            if ((int)hit == HitMarginCompat.XPerfect) Tracker.xScore += 2;
            else if ((int)hit == HitMarginCompat.PerfectMinus || (int)hit == HitMarginCompat.PerfectPlus) Tracker.xScore++;
        }
        internal void Recount()
        {
            Array.Clear(Tracker.hitMarginsCount); Tracker.xScore = 0;
            foreach (var hit in Tracker.hitMargins)
            {
                Tracker.hitMarginsCount[(int)hit]++;
                if ((int)hit == HitMarginCompat.XPerfect) Tracker.xScore += 2;
                else if ((int)hit == HitMarginCompat.PerfectMinus || (int)hit == HitMarginCompat.PerfectPlus) Tracker.xScore++;
            }
        }
        internal void Values(int expectedMax, int expectedPotential, string label)
        {
            AccuracyMath.GetXScoreValues(Tracker.hitMarginsCount, Tracker.xScore, 4,
                out int max, out int potential, Tracker);
            Check(max == expectedMax && potential == expectedPotential, label,
                $"actual x={Tracker.xScore} max={max} potential={potential}; expected max={expectedMax} potential={expectedPotential}");
        }
    }
}

// Unity/game boundaries only. All classification, scoped hooks and derived-value
// arithmetic above are linked directly from production sources by the project.
internal sealed partial class scrPlayer
{
    public int playerID;
    public bool alive = true;
    public scrMarginTracker marginTracker = new();
    public scrFailBar failBar = new();
    public void Die() { } // Harmony target identity only; Fixture controls native death outcomes.
}
internal sealed class scrFailBar
{
    public float overloadCounter;
    public bool DidFail(bool checkForDuplicateDeath = true) => overloadCounter > 1f;
    public void Damage() => overloadCounter += .5f;
}
internal sealed partial class scrMarginTracker
{
    public List<HitMargin> hitMargins = new();
    public int[] hitMarginsCount = new int[24];
    public int xScore;
}
internal sealed class scrPlanet
{
    public scrPlayer player;
    public scrFloor currfloor;
}
namespace JipperOverlayer.Overlayer.Util
{
    internal static partial class HitMarginCompat
    {
        internal static int Get(int[] hits, int index) => hits != null && index >= 0 && index < hits.Length ? hits[index] : 0;
    }
}
