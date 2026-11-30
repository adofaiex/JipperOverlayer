using System;
using System.Reflection;
using JipperOverlayer;
using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.ExtendedOverlay;
using JipperOverlayer.Overlayer.Features;
using JipperOverlayer.Overlayer.Tags;

internal static class RegressionChecks
{
    private static int _checks;

    internal static void Run()
    {
        CheckBpmCache();
        CheckComboFloors();
        CheckGroupedRows();
        Console.WriteLine($"Review regression checks: {_checks} passed");
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Regression: " + label);
        _checks++;
    }

    private static void CheckBpmCache()
    {
        Main.Settings = new Settings { ShowBPM = false, CheckPseudo = true };
        var overlay = Overlay.Instance = new Overlay();
        var sample = overlay.ExtendedOverlay;
        GameRefs.CurrentFloor = new scrFloor { seqID = 10, nextfloor = new scrFloor { seqID = 11, entryTime = .5 } };
        GameRefs.ConductorInstance.bpm = 240;
        sample.UpdateBPM();
        Check(overlay.BpmRenders == 0 && overlay.LastTileBpm == 240 && sample.LastKps == 2, "hidden BPM publishes data without building text");
        var covered = typeof(ExtendedOverlayModule).GetField("_pseudoFloor", BindingFlags.Instance | BindingFlags.NonPublic);
        covered.SetValue(sample, 20);
        int probes = sample.PseudoChecks;
        Main.Settings.ShowBPM = true;
        sample.MarkBpmNeedsRender();
        sample.UpdateBPM();
        Check(overlay.BpmRenders == 1 && overlay.PublishedBeforeRender, "enabling inside a pseudo interval paints cached values");
        Check(sample.PseudoChecks == probes, "cached interval is not redetected midway when enabling text");
        overlay.BpmTemplateLive = TemplateEngine.NeedsLiveRefresh("{Fps}");
        for (int i = 0; i < 40; i++) sample.UpdateBPM();
        Check(overlay.BpmRenders == 1, "ordinary live template does not bypass a cached pseudo interval");
        covered.SetValue(sample, -1);
        for (int i = 0; i < 40; i++) sample.UpdateBPM();
        Check(overlay.BpmRenders == 1, "ordinary live template does not rebuild on unchanged hits");
        sample.RefreshBpmTemplates();
        Check(overlay.BpmRenders == 2 && overlay.PublishedBeforeRender, "periodic composite refresh uses the saved numerical frame");
        Main.Settings.ShowBPM = false;
        sample.MarkBpmNeedsRender();
        for (int i = 0; i < 10; i++) sample.UpdateBPM();
        sample.RefreshBpmTemplates();
        Check(overlay.BpmRenders == 2, "hidden BPM never builds text through either refresh path");
        Main.Settings.ShowBPM = true;
        sample.UpdateBPM();
        Check(overlay.BpmRenders == 3, "pending visibility paint happens even when numerical data is unchanged");
        sample.ResetBpmState();
        Main.Settings.ShowBPM = false;
        sample.UpdateBPM();
        Main.Settings.ShowBPM = true;
        sample.UpdateBPM();
        Check(overlay.BpmRenders == 4, "a run reset recreates a missing snapshot even with identical BPM values");
        covered.SetValue(sample, 20);
        probes = sample.PseudoChecks;
        overlay.BpmTemplateAnimated = true;
        sample.UpdateBPM();
        Check(overlay.BpmRenders == 5, "animated BPM expressions still observe hit events inside a cached interval");
        Check(sample.PseudoChecks == probes, "animated refresh also preserves the original pseudo-BPM sample");
    }

    private static void CheckComboFloors()
    {
        Main.Settings = new Settings { EnableAutoCombo = true };
        Overlay.Instance = new Overlay();
        GameRefs.CurrentFloor = new scrFloor { seqID = 0 };
        GameRefs.LevelMaker = new scrLevelMaker();
        GameRefs.LevelMaker.listFloors.AddRange(new[] {
            new scrFloor { seqID = 0 }, new scrFloor { seqID = 1 },
            new scrFloor { seqID = 2, midSpin = true }, new scrFloor { seqID = 3 }
        });
        GameLifecycleHelper.ComboCount = 7;
        double possible = GameTags.MaxPossibleCombo();
        PatchLogic.ComboPostfix(HitMargin.Perfect);
        PatchLogic.ComboPostfix(HitMargin.Midspin);
        PatchLogic.ComboPostfix(HitMargin.Perfect);
        Check(possible == 9 && GameTags.Combo() == possible, "projection equals an all-perfect finish across a midspin");
        GameRefs.LevelMaker.listFloors[2].midSpin = false;
        GameRefs.LevelMaker.listFloors[2].auto = true;
        GameRefs.LevelMaker.listFloors[2].shouldBeAutoPlayed = true;
        GameLifecycleHelper.ComboCount = 7;
        Check(GameTags.MaxPossibleCombo() == 10, "auto-combo enabled includes automatic hits");
        Main.Settings.EnableAutoCombo = false;
        Check(GameTags.MaxPossibleCombo() == 9, "auto-combo disabled excludes automatic hits");
        GameRefs.LevelMaker.listFloors[2].auto = false;
        Check(GameTags.MaxPossibleCombo() == 9, "newer derived automatic-floor flags are also respected");
        GameRefs.IsAuto = true;
        Check(GameTags.MaxPossibleCombo() == 7, "global auto without auto-combo cannot grow the streak");
        GameRefs.IsAuto = false;
        GameRefs.CurrentFloor.seqID = 3;
        Check(GameTags.MaxPossibleCombo() == 7, "no completed floor is counted again");
        GameRefs.LevelMaker = null;
        Check(GameTags.MaxPossibleCombo() == 7, "missing map preserves the current streak without future hits");
    }

    private static void CheckGroupedRows()
    {
        var line = new CustomTextLine { InStack = true, StackTarget = 1, Template = "group", Enabled = false };
        Check(!CustomTextLayout.IsVisible(line, false), "disabled group row does not occupy space");
        line.Enabled = true;
        line.Template = "";
        Check(!CustomTextLayout.IsVisible(line, false), "empty group row does not occupy space");
        line.Template = "group";
        line.ShowOutsidePlay = false;
        Check(!CustomTextLayout.IsVisible(line, true), "outside-play visibility applies to group rows");
        line.ShowOutsidePlay = true;
        Check(CustomTextLayout.IsVisible(line, true), "enabled group row participates in its allowed context");
        line.AutoHeight = false;
        line.Height = 120;
        Check(CustomTextLayout.Advance(line, 500) == 124, "fixed group height controls flow spacing");
        line.AutoHeight = true;
        Check(CustomTextLayout.Advance(line, 500) == 504, "automatic group height follows preferred text height");

        var malformed = new CustomTextLine
        {
            OffsetX = float.NaN, OffsetY = float.PositiveInfinity,
            WrapWidth = float.NaN, LineSpacing = float.NegativeInfinity,
            CharSpacing = float.NaN, ParagraphSpacing = float.PositiveInfinity,
            Height = float.NaN, RotZ = float.NegativeInfinity, FontSize = 100000,
        };
        malformed.Normalize();
        Check(!float.IsNaN(malformed.OffsetX) && !float.IsInfinity(malformed.OffsetX), "nonfinite X offset normalizes");
        Check(!float.IsNaN(malformed.OffsetY) && !float.IsInfinity(malformed.OffsetY), "nonfinite Y offset normalizes");
        Check(malformed.WrapWidth == 456f, "nonfinite wrap width normalizes");
        Check(malformed.LineSpacing == 0f && malformed.CharSpacing == 0f && malformed.ParagraphSpacing == 0f, "nonfinite spacing normalizes");
        Check(malformed.Height == 30f && malformed.RotZ == 0f, "nonfinite height and rotation normalize");
        Check(malformed.FontSize == 200, "oversized custom row font size matches the settings-panel limit");
    }
}
