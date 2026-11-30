using System;
using System.Collections.Generic;
using System.Reflection;
using JipperOverlayer;
using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.ExtendedOverlay;
using JipperOverlayer.Overlayer.Features;
using JipperOverlayer.Overlayer.Tags;
using JipperOverlayer.Overlayer.Util;
using TMPro;
using UnityEngine;

internal static class RuntimeDataChecks
{
    private static int _checks;

    internal static void Run()
    {
        Main.Settings = new Settings();
        var overlay = Overlay.Instance = new Overlay();
        CheckRegistration(V136Patches.RegisterAll, typeof(ScrControllerHitBpmPatch), typeof(ScrMistakesAddHitComboPatch), typeof(ScrMistakesAddHitJComboPatch));
        CheckRegistration(V141Patches.RegisterAll, typeof(ScrPlayerHitBpmPatch), typeof(ScrMarginAddHitComboPatch), typeof(ScrMarginAddHitJComboPatch));
        CheckBpm(overlay);
        CheckSampling(overlay);
        CheckLayout(overlay);
        CheckPerformance();
        CheckFpsRefresh(overlay);
        CheckTimingRegressions();
        Console.WriteLine($"Runtime data/layout checks: {_checks} passed");
    }

    private static void CheckRegistration(Action register, Type bpm, Type normal, Type extended)
    {
        Main.Settings.ShowCombo = Main.Settings.ShowBPM = false;
        Main.Settings.AllowELCombo = false;
        PatchManager.Registrations.Clear();
        register();
        Check(PatchManager.Registrations[bpm](), "hidden BPM keeps its sampler registered");
        Check(PatchManager.Registrations[normal]() && !PatchManager.Registrations[extended](), "hidden normal combo has exactly one producer");
        GameLifecycleHelper.ComboCount = 0;
        Hit(normal, HitMargin.Perfect);
        Hit(normal, HitMargin.Perfect);
        Check(TemplateEngine.Evaluate("{Combo}") == "2", "production combo tag observes hits with built-in display off");
        Hit(normal, HitMargin.FailMiss);
        Check(GameTags.Combo() == 0, "hidden normal combo resets on a miss");
        Main.Settings.AllowELCombo = true;
        Check(!PatchManager.Registrations[normal]() && PatchManager.Registrations[extended](), "EL toggle switches producers without enabling display");
        Hit(extended, HitMargin.EarlyPerfect);
        Check(GameTags.Combo() == 1, "hidden EL combo counts its allowed judgement");
        Hit(extended, HitMargin.FailMiss);
        Check(GameTags.Combo() == 0, "hidden EL combo resets on a miss");
        Overlay.Instance.MaxCombo = 100;
        GameRefs.CurrentFloor.seqID = 0;
        GameRefs.LevelMaker.listFloors.Clear();
        for (int i = 1; i <= 20; i++) GameRefs.LevelMaker.listFloors.Add(new scrFloor { seqID = i });
        GameRefs.LevelMaker.listFloors.Add(new scrFloor { seqID = 21, midSpin = true });
        Check(GameTags.MaxCombo() == 100 && GameTags.MaxPossibleCombo() == 20, "broken combo does not add the old peak to remaining tiles");
        GameLifecycleHelper.ComboCount = 7;
        Check(GameTags.MaxPossibleCombo() == 27, "possible final combo extends the current streak");
        GameRefs.LevelMaker.listFloors.Clear();
        Check(GameTags.MaxPossibleCombo() == 7, "end of map preserves only the current streak");
    }

    private static void Hit(Type patch, HitMargin judgement)
    {
        Check(PatchManager.Registrations[patch](), "invoked hit patch is registered and enabled");
        patch.GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { judgement });
    }

    private static void CheckSampling(Overlay overlay)
    {
        var sample = overlay.ExtendedOverlay;
        Main.Settings.ShowTiming = Main.Settings.ShowHitOffset = false;
        GameRefs.IsAuto = false;
        GameRefs.CurrentFloor = new scrFloor();
        sample.UpdateTiming(12);
        sample.UpdateTiming(-4);
        Check(sample.LastTiming == -4 && sample.AverageTiming == 4, "hidden timing rows retain last sample and running mean");
        Check(sample.TimingText.text == null && overlay.HitOffsetText.text == null, "hidden timing rows do not render");
        GameRefs.IsAuto = true;
        sample.UpdateTiming(0);
        GameRefs.IsAuto = false;
        GameRefs.CurrentFloor.nextfloor = new scrFloor { auto = true };
        sample.UpdateTiming(0);
        Check(sample.LastTiming == -4 && sample.AverageTiming == 4, "autoplay and automatic floors remain excluded");
        GameRefs.CurrentFloor.nextfloor = null;
        overlay.GameObject.activeSelf = false;
        sample.UpdateTiming(500);
        overlay.GameObject.activeSelf = true;
        Check(sample.LastTiming == -4, "hidden overlay does not collect out-of-run samples");
        Main.Settings.ShowHitOffset = true;
        sample.UpdateTiming(7);
        Check(overlay.HitOffsetText.text == "<color=white>Hit Offset - </color>7" && sample.TimingText.text == null && sample.AverageTiming == 5, "enabling one display keeps the earlier hidden samples");
        Main.Settings.ShowTiming = true;
        sample.UpdateTiming(5);
        Check(overlay.HitOffsetText.text == "<color=white>Hit Offset - </color>5" && sample.TimingText.text == "<color=white>Timing | </color>5 (5)" && sample.AverageTiming == 5, "both render paths share one sample");
        for (int i = 0; i < 5001; i++) sample.UpdateTiming(10);
        Check(sample.LastTiming == 10 && sample.AverageTiming == 10, "bounded history evicts old samples without corrupting its sum");
    }

    [Tag("RuntimeTiming", TagState.None)] private static float RuntimeTiming() => Overlay.Instance.ExtendedOverlay.LastTiming;
    [Tag("RuntimeAvgTiming", TagState.None)] private static float RuntimeAvgTiming() => Overlay.Instance.ExtendedOverlay.AverageTiming;

    private static readonly List<string> TimingFailures = new();

    private static void CheckTimingRegressions()
    {
        int start = _checks;
        foreach (var row in new[]
        {
            (Type: TimingTextType.Timing, Timing: true, Average: false),
            (Type: TimingTextType.AvgTiming, Timing: false, Average: true),
            (Type: TimingTextType.Both, Timing: true, Average: true),
            (Type: TimingTextType.BothInOneLine, Timing: true, Average: false),
        })
        {
            foreach (bool show in new[] { false, true })
            foreach (bool auto in new[] { false, true })
            foreach (bool remove in new[] { false, true })
            {
                var overlay = NewTimingOverlay(row.Type);
                var sample = overlay.ExtendedOverlay;
                sample.UpdateTiming(12);
                sample.UpdateTiming(-4);
                Main.Settings.ShowTiming = show;
                Main.Settings.RemoveNotRequireInAuto = remove;
                GameRefs.IsAuto = auto;
                ApplyTimingVisibility(overlay);
                bool visible = show && !(auto && remove);
                VerifyTiming(sample.TimingText.enabled == (visible && row.Timing)
                    && sample.AvgTimingText.enabled == (visible && row.Average),
                    $"mode visibility {row.Type} show={show} auto={auto} remove={remove}");
                VerifyTiming(SampleCount(sample) == 2 && sample.AverageTiming == 4,
                    $"layout does not resample {row.Type} show={show} auto={auto} remove={remove}");
                if (visible && row.Average)
                    VerifyTiming(sample.AvgTimingText.rectTransform.anchoredPosition.y == (row.Timing ? -50 : -15),
                        $"average row has no hidden main-row gap in {row.Type}");
            }
            CheckTimingReopen(row.Type, hideTiming: true, templates: false);
            CheckTimingReopen(row.Type, hideTiming: false, templates: false);
        }
        CheckTimingReopen(TimingTextType.Both, hideTiming: true, templates: true);
        CheckTimingReopen(TimingTextType.Both, hideTiming: false, templates: true);
        CheckTimingAutoAndEmpty();
        Console.WriteLine($"Timing production regressions: {_checks - start} passed / {TimingFailures.Count} failed");
        if (TimingFailures.Count != 0) throw new InvalidOperationException("Timing regressions: " + string.Join("; ", TimingFailures));
    }

    private static Overlay NewTimingOverlay(TimingTextType mode)
    {
        TemplateEngine.ResetRuntime(clearBindings: true);
        Main.Settings = new Settings { ShowTiming = true, ShowHitOffset = true, TimingTextType = mode };
        GameRefs.IsAuto = false;
        GameRefs.CurrentFloor = new scrFloor();
        return Overlay.Instance = new Overlay();
    }

    // Native SetActive is a boundary fixture; the layout, visibility predicates and cache rendering below are production source.
    private static void ApplyTimingVisibility(Overlay overlay)
    {
        overlay.HitOffsetText.gameObject.SetActive(Main.Settings.ShowHitOffset);
        overlay.ExtendedOverlay.SetupLocation();
    }

    private static int SampleCount(ExtendedOverlayModule sample) =>
        ((List<float>)typeof(ExtendedOverlayModule).GetField("_timings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sample))?.Count ?? 0;

    private static void CheckTimingReopen(TimingTextType mode, bool hideTiming, bool templates)
    {
        var overlay = NewTimingOverlay(mode);
        var sample = overlay.ExtendedOverlay;
        if (templates)
        {
            Main.Settings.Labels.TimingTemplate = "T:{RuntimeTiming}";
            Main.Settings.Labels.AvgTimingTemplate = "A:{RuntimeAvgTiming}";
            Main.Settings.Labels.HitOffsetTemplate = "H:{RuntimeTiming}";
        }
        sample.UpdateTiming(12); // Both displays observe A.
        ApplyTimingVisibility(overlay);
        string beforeTiming = sample.TimingText.text, beforeAverage = sample.AvgTimingText.text, beforeOffset = overlay.HitOffsetText.text;
        if (hideTiming) Main.Settings.ShowTiming = false;
        else Main.Settings.ShowHitOffset = false;
        ApplyTimingVisibility(overlay);
        sample.UpdateTiming(-4); // The remaining display observes B; the hidden display must retain A until reopened.
        string name = $"{mode} hideTiming={hideTiming} templates={templates}";
        VerifyTiming(hideTiming ? sample.TimingText.text == beforeTiming && sample.AvgTimingText.text == beforeAverage
            : overlay.HitOffsetText.text == beforeOffset, "hidden surface stays untouched before reopen " + name);
        VerifyTiming(hideTiming || (!overlay.HitOffsetText.gameObject.activeSelf && overlay.HitOffsetText.enabled),
            "HitOffset visibility uses object activity, not TMP.enabled " + name);
        VerifyTiming(sample.LastTiming == -4 && sample.AverageTiming == 4 && SampleCount(sample) == 2,
            "one real B hit updates the common cache exactly once " + name);
        if (!templates)
        {
            TemplateEngine.RefreshLiveRows(tick: true, outsidePlay: false);
            VerifyTiming(TemplateEngine.LiveRowBindingCount == 0, "empty templates have no live binding to mask stale text " + name);
        }
        Main.Settings.ShowTiming = Main.Settings.ShowHitOffset = true;
        ApplyTimingVisibility(overlay); // No hit after B.
        string timingExpected = templates ? "T:-4" : mode == TimingTextType.BothInOneLine
            ? "<color=white>Timing | </color>-4 (4)" : "<color=white>Timing | </color>-4";
        string averageExpected = templates ? "A:4" : "<color=white>Timing(Avg) | </color>4";
        VerifyTiming((!sample.TimingText.enabled || sample.TimingText.text == timingExpected)
            && (!sample.AvgTimingText.enabled || sample.AvgTimingText.text == averageExpected)
            && overlay.HitOffsetText.text == (templates ? "H:-4" : "<color=white>Hit Offset - </color>-4"),
            "reopen immediately renders B and its mean without another hit " + name);
        VerifyTiming(sample.LastTiming == -4 && sample.AverageTiming == 4 && SampleCount(sample) == 2,
            "repaint does not add samples or change the mean " + name);
        if (templates) VerifyTiming(TemplateEngine.LiveRowBindingCount == 3, "reopen retains existing template binding path " + name);
        string stableTiming = sample.TimingText.text, stableAverage = sample.AvgTimingText.text, stableOffset = overlay.HitOffsetText.text;
        for (int i = 0; i < 3; i++) ApplyTimingVisibility(overlay);
        VerifyTiming(ReferenceEquals(stableTiming, sample.TimingText.text) && ReferenceEquals(stableAverage, sample.AvgTimingText.text)
            && ReferenceEquals(stableOffset, overlay.HitOffsetText.text), "unchanged visibility does not redraw each layout pass " + name);
        VerifyTiming(SampleCount(sample) == 2 && sample.AverageTiming == 4, "repeated layout never resamples " + name);
    }

    private static void CheckTimingAutoAndEmpty()
    {
        var overlay = NewTimingOverlay(TimingTextType.Both);
        var sample = overlay.ExtendedOverlay;
        sample.UpdateTiming(12);
        ApplyTimingVisibility(overlay);
        Main.Settings.ShowTiming = Main.Settings.ShowHitOffset = false;
        ApplyTimingVisibility(overlay);
        sample.UpdateTiming(-4);
        GameRefs.IsAuto = true;
        sample.UpdateTiming(100);
        Main.Settings.ShowTiming = Main.Settings.ShowHitOffset = true;
        ApplyTimingVisibility(overlay);
        VerifyTiming(!sample.TimingText.enabled && !sample.AvgTimingText.enabled && SampleCount(sample) == 2,
            "auto removal still hides timing and excludes automatic hits during reopen");
        GameRefs.IsAuto = false;
        GameRefs.CurrentFloor.nextfloor = new scrFloor { auto = true };
        sample.UpdateTiming(200);
        ApplyTimingVisibility(overlay);
        VerifyTiming(sample.TimingText.text == "<color=white>Timing | </color>-4" && sample.AvgTimingText.text == "<color=white>Timing(Avg) | </color>4"
            && sample.AverageTiming == 4 && SampleCount(sample) == 2, "manual visibility restoration excludes next automatic floor and renders the prior manual cache");
        overlay = NewTimingOverlay(TimingTextType.Both);
        sample = overlay.ExtendedOverlay;
        GameRefs.IsAuto = true; // The initial zero sample is excluded by the existing sampler.
        ApplyTimingVisibility(overlay);
        VerifyTiming(SampleCount(sample) == 0, "layout with no manual samples does not manufacture a real timing sample");
        sample.RefreshTiming(); sample.RefreshHitOffset();
        VerifyTiming(sample.TimingText.text == null && overlay.HitOffsetText.text == null,
            "cache repaint with no samples leaves text untouched");
        TemplateEngine.ResetRuntime(clearBindings: true);
        GameRefs.IsAuto = false;
    }

    private static void VerifyTiming(bool value, string label)
    {
        if (value) _checks++;
        else { TimingFailures.Add(label); Console.WriteLine("FAIL Timing: " + label); }
    }

    private static void CheckBpm(Overlay overlay)
    {
        Main.Settings.ShowBPM = false;
        GameRefs.CurrentFloor = new scrFloor { nextfloor = new scrFloor { entryTime = 1 } };
        GameRefs.ConductorInstance.bpm = 120;
        overlay.ExtendedOverlay.UpdateBPM();
        Check(overlay.LastTileBpm == 120 && overlay.LastCurBpm == 60 && overlay.ExtendedOverlay.LastKps == 1, "hidden BPM block still publishes samples");
        Check(overlay.BpmRenders == 0, "hidden BPM block does not build display strings");
        GameRefs.ConductorInstance.bpm = 240;
        GameRefs.CurrentFloor.nextfloor.entryTime = .5;
        overlay.ExtendedOverlay.UpdateBPM();
        Check(overlay.LastTileBpm == 240 && overlay.LastCurBpm == 120 && overlay.ExtendedOverlay.LastKps == 2, "hidden BPM samples follow speed changes");
        Main.Settings.ShowBPM = true;
        overlay.ExtendedOverlay.UpdateBPM();
        Check(overlay.BpmRenders == 1 && overlay.PublishedBeforeRender, "showing BPM paints even when its sample was already cached");
        GameRefs.ConductorInstance.bpm = 300;
        GameRefs.CurrentFloor.nextfloor.entryTime = .25;
        overlay.ExtendedOverlay.UpdateBPM();
        Check(overlay.BpmRenders == 2 && overlay.PublishedBeforeRender, "BPM templates observe the current sample, not the preceding hit");
        overlay.ExtendedOverlay.UpdateBPM();
        Check(overlay.BpmRenders == 2, "unchanged BPM still avoids unnecessary rendering");
        overlay.ExtendedOverlay.RefreshBpmTemplates();
        Check(overlay.BpmRenders == 3 && overlay.PublishedBeforeRender, "periodic BPM templates reuse the current frame");
        Main.Settings.ShowBPM = false;
    }

    private static void CheckLayout(Overlay overlay)
    {
        var first = new TextMeshProUGUI { preferredHeight = 0 };
        var second = new TextMeshProUGUI { preferredHeight = 30 };
        var grouped = new TextMeshProUGUI { preferredHeight = 500 };
        var free = new TextMeshProUGUI { preferredHeight = 500, enabled = true };
        overlay.CustomTexts.AddRange(new[] { first, grouped, free, second });
        Main.Settings.CustomTexts = new List<CustomTextLine>
        {
            new() { InStack = true, Template = "first" },
            new() { InStack = true, StackTarget = 1, Template = "group" },
            new() { InStack = false, Template = "free" },
            new() { InStack = true, Template = "second", OffsetX = 5, OffsetY = 2 },
        };
        var layout = overlay.ExtendedOverlay;
        layout.LayoutCustomTexts();
        Check(first.rectTransform.anchoredPosition.y == -85 && second.rectTransform.anchoredPosition == new Vector2(233, -118), "main stack starts after built-ins; other groups do not consume space");
        first.preferredHeight = 90; // TMP has measured the newly resolved multiline template.
        layout.LayoutCustomTexts();
        Check(second.rectTransform.anchoredPosition.y == -177, "first evaluation reflows the following row after multiline measurement");
        first.preferredHeight = 30;
        layout.LayoutCustomTexts();
        Check(second.rectTransform.anchoredPosition.y == -118, "shrinking conditional text closes the gap again");
        Main.Settings.CustomTexts[0].AutoHeight = false;
        Main.Settings.CustomTexts[0].Height = 120;
        layout.LayoutCustomTexts();
        Check(second.rectTransform.anchoredPosition.y == -207, "fixed row height controls the next row's position");
        Main.Settings.CustomTexts[0].Enabled = false;
        layout.LayoutCustomTexts();
        Check(!first.enabled && second.rectTransform.anchoredPosition.y == -83 && free.enabled, "disabled rows take no space; free rows keep their visibility");
        overlay.OutsidePlayActive = true;
        Main.Settings.CustomTexts[0].Enabled = true;
        Main.Settings.CustomTexts[0].ShowOutsidePlay = false;
        layout.LayoutCustomTexts();
        Check(!first.enabled && second.rectTransform.anchoredPosition.y == -13, "outside-play stack has its own origin and filters rows");
        overlay.OutsidePlayActive = false;
    }

    private static void CheckPerformance()
    {
        Time.unscaledDeltaTime = 1f / 60;
        Check(Math.Abs(GameTags.Fps() - 60) < .01, "production FPS tag reads the frame sampler with FPS display off");
        Time.unscaledDeltaTime = 1f / 30;
        Check(Math.Abs(GameTags.Fps() - 30) < .01, "FPS tag updates instead of reusing a previous displayed FPS");
        var row = new TextMeshProUGUI();
        TemplateEngine.TryApply("FPS {Fps:0}", row);
        Time.unscaledDeltaTime = 1f / 120;
        TemplateEngine.RefreshLiveRows(true, false);
        Check(row.text == "FPS 120", "ordinary production FPS tag refreshes without its host row's game event");
        Check(!TemplateEngine.NeedsLiveRefresh("{Fps}", true), "ordinary FPS tag stays at tick cadence");
    }

    private static void CheckFpsRefresh(Overlay overlay)
    {
        TemplateEngine.ResetRuntime(clearBindings: true);
        Main.Settings.ShowFPS = true;
        Main.Settings.FPSRefreshRate = 1;
        Main.Settings.Labels.FpsTemplate = "FPS {Fps:0}";
        var performance = overlay.ExtendedOverlay;
        Time.unscaledDeltaTime = 1f / 60;
        performance.UpdateFPS(.5f);
        Check(performance.FPSText.text == null, "FPS row waits for its configured interval");
        performance.UpdateFPS(.5f);
        Check(performance.FPSText.text == "FPS 60", "FPS host renders its template when the interval elapses");
        Time.unscaledDeltaTime = 1f / 120;
        TemplateEngine.RefreshLiveRows(true, false);
        Check(performance.FPSText.text == "FPS 60", "generic template tick does not bypass the FPS refresh setting");
        for (int i = 0; i < 3; i++)
        {
            performance.UpdateFPS(.25f);
            TemplateEngine.RefreshLiveRows(true, false);
        }
        Check(performance.FPSText.text == "FPS 60", "FPS value stays held during the configured interval");
        performance.UpdateFPS(.25f);
        Check(performance.FPSText.text == "FPS 120", "next configured FPS interval publishes the new value");
        Main.Settings.FPSRefreshRate = .5f;
        Time.unscaledDeltaTime = 1f / 30;
        performance.UpdateFPS(.5f);
        Check(performance.FPSText.text == "FPS 30", "FPS refresh setting changes take effect without rebuilding a binding");
        Main.Settings.ShowFPS = false;
        Time.unscaledDeltaTime = 1f / 144;
        performance.UpdateFPS(2f);
        TemplateEngine.RefreshLiveRows(true, false);
        Check(performance.FPSText.text == "FPS 30", "hidden FPS host does not render or let generic ticks advance its binding");
        Main.Settings.ShowFPS = true;
        performance.UpdateFPS(.25f);
        Check(performance.FPSText.text == "FPS 30", "FPS host does not accumulate hidden time toward the next interval");
        performance.UpdateFPS(.25f);
        Check(performance.FPSText.text == "FPS 144", "FPS host resumes at its next visible interval");
        Main.Settings.Labels.FpsTemplate = "";
        performance.UpdateFPS(.5f);
        Check(performance.FPSText.text.Contains("2.00"), "clearing the FPS template restores native rendering");
        TemplateEngine.RefreshLiveRows(true, false);
        Check(performance.FPSText.text.Contains("2.00"), "generic refresh does not replay a cleared FPS template");
    }

    private static void Check(bool value, string label)
    {
        if (!value) throw new InvalidOperationException("Runtime: " + label);
        _checks++;
    }
}

// Native Unity/game surfaces are fixtures. The sampler, layout, patch policies, hit logic,
// combo/FPS tags, template engine and argument builder above are linked production source.
namespace JipperOverlayer
{
    internal static class Main { internal static Settings Settings = new(); }
    internal sealed class Settings
    {
        public bool ShowCombo = false, ShowBPM = false, AllowELCombo = false, ShowJudgement = false,
            ShowProgress = false, ShowAccuracy = false, ShowXAccuracy = false, ShowXScore = false,
            ShowMusicTime = false, ShowMapTime = false, ShowCheckpoint = false, ShowBest = false,
            ShowProgressBar = false, ShowTiming = false, ShowHitOffset = false, ShowFPS = false;
        public bool EnableAutoCombo = true, AllowOrangeCombo = false;
        public bool RemoveNotRequireInAuto = true, ShowAuthor = false, ShowDeath = false, ShowStart = false, ShowState = false;
        public TimingTextType TimingTextType = TimingTextType.BothInOneLine;
        public PotentialTextType AccuracyTextType = PotentialTextType.Current, XAccuracyTextType = PotentialTextType.Current, XScorePotentialType = PotentialTextType.Current;
        public int TimingDecimal = 2, HitOffsetDecimal = 2;
        public int[] ExtendedDisplayOrder = [10, 11, 0, 1, 2, 3, 4, 5, 6, 12, 13, 14, 15, 16, 17, 18, 19, 20];
        public bool CheckPseudo = false, ShowTimingWindow = false;
        public float BpmColorMax = 8000;
        public float FPSRefreshRate = .2f;
        public int[] BpmLineOrder = { 0, 1, 2 };
        public ColorConfig Colors = new();
        public LabelConfig Labels = new();
        public List<CustomTextLine> CustomTexts = new();
    }
    public sealed class TextEffectConfig { }
    internal sealed class LabelConfig
    {
        public string FpsTemplate = "", FPS = "FPS", FPSSeparator = " | ";
        public string TimingTemplate = "", AvgTimingTemplate = "", HitOffsetTemplate = "";
        public string Timing = "Timing", TimingSeparator = " | ", HitOffset = "Hit Offset", HitOffsetSeparator = " - ";
    }
    internal static class PatchManager
    {
        internal static readonly Dictionary<Type, Func<bool>> Registrations = new();
        internal static void RegisterPatches(Func<bool> enabled, params Type[] patches)
        { foreach (var patch in patches) Registrations[patch] = enabled; }
    }
}

namespace JipperOverlayer.Overlayer
{
    public sealed class ColorCache
    {
        public ColorCache(Color value) { }
        public Color GetColor(float value) => new((int)(value * 1000));
    }
    public sealed class Overlay
    {
        internal static readonly System.Text.StringBuilder _textSb = new();
        public static Overlay Instance;
        public readonly GameObject GameObject = new();
        public readonly List<TextMeshProUGUI> CustomTexts = new();
        public readonly ExtendedOverlayModule ExtendedOverlay;
        public bool OutsidePlayActive;
        public int MaxCombo;
        public float LastTileBpm = -1, LastCurBpm = -1;
        public TextMeshProUGUI BPMText = new(), HitOffsetText = new(), ProgressText = new(), AccuracyText = new(),
            XAccuracyText = new(), TimeText = new(), MapTimeText = new(), CheckpointText = new(), BestText = new();
        public int StartTile;
        public object[] Checkpoints = [];
        public void ResolveCheckpoints() { }
        public void UpdateProgress() { }
        public void UpdateTime() { }
        public object[] BpmTemplateScopes = new object[4];
        internal int BpmRenders;
        internal bool PublishedBeforeRender;
        internal bool BpmTemplateLive = false;
        internal bool BpmTemplateAnimated = false;
        public Overlay() => ExtendedOverlay = new ExtendedOverlayModule(this);
        public void UpdateCombo(int combo, bool bump) { }
        public void OnNonPerfectHit() { }
        public void UpdateBPM() { }
        public void UpdateJudgement() { }
        internal static Action<int> AccuracyUpdated;
        public void UpdateAccuracy(int index) { AccuracyUpdated?.Invoke(index); }
        public void OnChangePlayers() { }
        internal bool TimingWindowChanged(TimingWindowCalculator.Result window, bool valid) => false;
        internal bool BpmNeedsTemplateRefresh(bool animationOnly = false) => animationOnly ? BpmTemplateAnimated : BpmTemplateLive;
        internal string BuildTimingWindowLines(TimingWindowCalculator.Result window) => "";
        internal static string BuildBpmText(int[] order, string hex, Settings settings, double tile, double current, double kps, string prefix, string suffix, object[] scopes)
        {
            Instance.BpmRenders++;
            Instance.PublishedBeforeRender = Instance.LastTileBpm == tile && Instance.LastCurBpm == current && Instance.ExtendedOverlay.LastKps == kps;
            return "BPM fixture";
        }
    }
    internal sealed class ColorConfig
    {
        internal Color JFps = Color.white;
        internal ColorCache JTiming = new(Color.white), JHitOffset = new(Color.white);
        internal string GetBpmHex(float value, bool alpha) => "FFFFFF";
        internal Color GetBpmColor(float value) => Color.white;
    }
    internal static partial class GameRefs
    {
        internal static bool IsAuto, IsNoFail = false;
        internal static scrFloor CurrentFloor = new();
        internal static scrFloor FirstFloor => CurrentFloor;
        internal static scrConductor ConductorInstance = new();
        internal static scrController ControllerInstance = new();
        internal static scrLevelMaker LevelMaker = new();
        internal static float SongPitch => 1;
    }
    internal static partial class VersionSafe
    {
        internal static int GetPlayerIndex(scrMarginTracker tracker) => 0;
        internal static double GetPlanetSpeed(scrController controller) => 1;
        internal static void CalculatePercentAcc() { }
    }
}

namespace JipperOverlayer.Overlayer.ExtendedOverlay
{
    public partial class ExtendedOverlayModule
    {
        private readonly Overlay _overlay;
        public TextMeshProUGUI FPSText = new(), AuthorText = new(), StateText = new(), DeathText = new(), StartText = new(),
            TimingText = new(), AvgTimingText = new(), XScoreText = new(), PotentialAccuracyText = new(),
            PotentialXAccuracyText = new(), PotentialXScoreText = new();
        public int DecimalPrecision = 2;
        internal int PseudoChecks;
        internal ExtendedOverlayModule(Overlay overlay) { _overlay = overlay; _customStackStartY = -85; }
        private void UpdateColors() { }
        private void UpdateAuthor() { }
        private void UpdateState() { }
        private void UpdateDeath() { }
        private bool CheckPseudo(scrFloor floor, float bpm, out float current, out int count) { PseudoChecks++; current = count = 0; return false; }
    }
}

namespace JipperOverlayer.Overlayer.Features
{
    internal static class GameLifecycleHelper
    {
        internal static int ComboCount;
        internal static Overlay GetOverlay() => Overlay.Instance;
    }
}

namespace JipperOverlayer.Overlayer.Util
{
    internal static partial class HitMarginCompat
    {
        internal static bool HasNativeXPerfect => true;
        internal const int Auto = (int)HitMargin.Auto, Midspin = (int)HitMargin.Midspin,
            VeryEarly = (int)HitMargin.VeryEarly, VeryLate = (int)HitMargin.VeryLate;
        internal static bool IsPerfectCore(int hit) => hit == (int)HitMargin.Perfect;
        internal static bool IsPerfectExtended(int hit) => IsPerfectCore(hit) || hit == (int)HitMargin.EarlyPerfect;
    }
    internal static class TimingWindowCalculator
    {
        internal readonly struct Result { internal bool Valid => false; }
        internal static Result Calculate(scrFloor floor) => default;
    }
}

namespace JipperOverlayer.Overlayer.Tags
{
    internal static partial class GameTags
    {
        private static Overlay O => Overlay.Instance;
        private static int SeqId => GameRefs.CurrentFloor?.seqID ?? 0;
        private static double R(double value) => Math.Round(value, 4);
    }
}

namespace TMPro
{
    public partial class TextMeshProUGUI
    {
        public readonly GameObject gameObject = new();
        public bool enabled = true;
        public float preferredHeight;
        public readonly RectTransform rectTransform = new();
    }
}

namespace UnityEngine
{
    public record struct Vector2(float x, float y);
    public sealed class RectTransform { public Vector2 anchoredPosition; }
    public sealed class GameObject
    {
        public bool activeSelf = true;
        public void SetActive(bool active) => activeSelf = active;
    }
}

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HarmonyPatch : Attribute { public HarmonyPatch(Type type, string method) { } }
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HarmonyAfter : Attribute { public HarmonyAfter(string owner) { } }
}

internal enum HitMargin { Perfect, EarlyPerfect, VeryEarly, VeryLate, Auto, Midspin, FailMiss }
internal sealed class scrFloor
{
    public bool auto;
    public int seqID = 0;
    public double entryTime = 0;
    public bool midSpin = false, shouldBeAutoPlayed = false;
    public scrFloor nextfloor;
    public static implicit operator bool(scrFloor floor) => floor != null;
}
internal sealed class scrLevelMaker { public readonly List<scrFloor> listFloors = new(); }
internal sealed class scrConductor { public double bpm = 120; }
internal sealed class scrController { }
internal sealed partial class scrPlayer { public void Hit() { } }
internal sealed partial class scrMarginTracker { public void AddHit() { } public void Reset() { } public void CalculatePercentAcc() { } }
internal sealed partial class scrMistakesManager { public void SetPlayerCount() { } }
