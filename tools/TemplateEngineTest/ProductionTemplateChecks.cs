using System;
using System.Collections.Generic;
using System.Globalization;
using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.Tags;
using JipperOverlayer.Overlayer.Scripting;
using TMPro;
using UnityEngine;
using Engine = JipperOverlayer.Overlayer.Tags.TemplateEngine;
using Registry = JipperOverlayer.Overlayer.Tags.TagManager;

internal static class ProductionTemplateChecks
{
    private static int _checks, _counter;
    private static bool _flag;
    private static readonly double[] Values = new double[2];
    [Tag("TestCombo")] private static double TestCombo(int player = 0) => Values[player];
    [Tag("EasedPlayer")] private static double EasedPlayer(int player = 0) => Values[player];
    [Tag("MovingPlayer")] private static double MovingPlayer(int player = 0) => Values[player];
    [Tag("NaNTag", TagState.None)] private static double NaNTag() => double.NaN;
    [Tag("Flag", TagState.None)] private static bool Flag() => _flag;
    [Tag("CountRead", TagState.None)] private static int CountRead() => ++_counter;
    [Tag("StateText", TagState.None)] private static string StateText() => "Ready (2), go!";

    internal static void Run()
    {
        CjkGlyphCalibrationChecks.Run();
        TextAnimationGraphChecks.Run();
        TextAnimationMeshChecks.Run();
        Registry.IgnoreGating = false;
        GameTags.SessionAttemptCount = 0;
        Check("session attempts production tag", "0", Engine.Evaluate("{SessionAttempts}"));
        var first = new object();
        var second = new object();
        Values[0] = 50;
        Check("numeric branch", "50", Engine.Evaluate("{If(TestCombo >= 100, 'hit', '{TestCombo}') }"));
        Check("lazy branch", "ok", Engine.Evaluate("{If(!Flag, 'ok', '{CountRead}') }"));
        Check("unused branch not called", "0", _counter.ToString());
        Check("quoted text comparison", "yes", Engine.Evaluate("{If(StateText == 'Ready (2), go!', 'yes', 'no')}"));
        Check("escaped quote and parentheses", "say \"hi)\"", Engine.Evaluate("{If(true, \"say \\\"hi)\\\"\", '')}"));
        Check("nested branch", "ok", Engine.Evaluate("{If(true, \"{If(false, 'bad', 'ok')}\", '')}"));
        _flag = false;
        Check("conditional rich line false", "", Engine.Evaluate("{If(Flag, \"<color=red>X</color>{TestCombo}\", \"\")}"));
        _flag = true;
        Check("conditional rich line true", "<color=red>X</color>50", Engine.Evaluate("{If(Flag, \"<color=red>X</color>{TestCombo}\", \"\")}"));
        string cond = "{If(TestCombo >= 100, 'hit', 'wait')}";
        Check("render row", "wait", Engine.EvaluateFor(cond, first));
        PlaybackState.IsPaused = true;
        Values[0] = 100;
        Check("frozen condition retains row", "wait", Engine.EvaluateFor(cond, first));
        Check("no cross-row freeze", cond, Engine.EvaluateFor(cond, second));
        PlaybackState.IsPaused = false;
        var rebound = new TextMeshProUGUI();
        Values[0] = 42;
        Engine.TryApply("{TestCombo}", rebound);
        PlaybackState.IsPaused = true;
        Engine.RebindProfile();
        Check("profile switch clears old live bindings", "0", Engine.LiveRowBindingCount.ToString());
        Engine.TryApply(new string("{TestCombo}".ToCharArray()), rebound);
        Check("identical template keeps its frozen number across profile switch", "42", rebound.text);
        Engine.BeginProfileSwitch();
        Check("different profile template does not borrow cached output", "{TestCombo:0.00}",
            Engine.EvaluateFor("{TestCombo:0.00}", rebound));
        Engine.FinishProfileSwitch(restore: true);
        Check("failed switch restores a paused row's sample after trying a different template", "42",
            Engine.EvaluateFor("{TestCombo}", rebound));
        Engine.BeginProfileSwitch();
        Engine.ResetSurface(rebound);
        Engine.FinishProfileSwitch(restore: true);
        Check("failed switch restores the sample when the new profile hid its row", "42",
            Engine.EvaluateFor("{TestCombo}", rebound));
        Engine.BeginProfileSwitch();
        Engine.TryApply("", rebound);
        Engine.FinishProfileSwitch(restore: true);
        Engine.TryApply("{TestCombo}", rebound);
        Check("failed switch restores the sample after trying built-in rendering", "42", rebound.text);
        Engine.BeginProfileSwitch();
        Engine.EvaluateFor("{TestCombo:0.00}", rebound);
        Engine.FinishProfileSwitch(restore: false);
        Check("successful switch keeps the new template state", "{TestCombo}", Engine.EvaluateFor("{TestCombo}", rebound));
        int hostValue = 15;
        var hostSampleRow = new TextMeshProUGUI();
        string hostTemplate = "{TestCombo} {If(TestCombo >= 20, 'ready', 'wait')}";
        Engine.TryApply(hostTemplate, hostSampleRow, 0, Color.white, readSample: name => name == "TestCombo" ? hostValue : null);
        Check("host sample feeds paused text and conditions", "15 wait", hostSampleRow.text);
        hostValue = 21;
        Engine.RefreshLiveRows(true, false);
        Check("periodic refresh keeps the host sample source", "21 ready", hostSampleRow.text);
        Check("host sample is scoped to its bound row", "{TestCombo}", Engine.Evaluate("{TestCombo}"));
        PlaybackState.IsPaused = false;

        const string pulse = "{Pulse(TestCombo >= 100,108,140,300,Linear):0.##}";
        var switchedPulse = new object();
        Values[0] = 0;
        Engine.EvaluateFor(pulse, switchedPulse);
        Values[0] = 100;
        Engine.RebindProfile();
        Check("profile switch baselines pulse instead of triggering a synthetic transition", "108", Engine.EvaluateFor(pulse, switchedPulse));
        Values[0] = 0;
        Check("pulse initial", "108", Engine.EvaluateFor(pulse, first));
        Check("second player baseline", "108", Engine.EvaluateFor(pulse, first, 1));
        Values[0] = 100;
        Check("crossing", "140", Engine.EvaluateFor(pulse, first));
        Check("second player unchanged", "108", Engine.EvaluateFor(pulse, first, 1));
        Check("other row initial true", "108", Engine.EvaluateFor(pulse, second));
        Time.realtimeSinceStartup = .15f;
        Check("pulse interpolates", "124", Engine.EvaluateFor(pulse, first));
        Values[0] = 101;
        Time.realtimeSinceStartup = .4f;
        Check("no retrigger while true", "108", Engine.EvaluateFor(pulse, first));
        Values[0] = 0;
        Engine.EvaluateFor(pulse, first);
        Values[0] = 100;
        Check("rearms", "140", Engine.EvaluateFor(pulse, first));
        var resetSurface = new TextMeshProUGUI();
        Values[0] = 0;
        Engine.EvaluateFor(pulse, resetSurface);
        Values[0] = 100;
        Check("hidden surface pulse would fire", "140", Engine.EvaluateFor(pulse, resetSurface));
        Engine.ResetSurface(resetSurface);
        Check("hidden surface resets pulse baseline", "108", Engine.EvaluateFor(pulse, resetSurface));
        Engine.ResetRuntime(clearBindings: true);
        Check("reset clears pulse", "108", Engine.EvaluateFor(pulse, first));
        var row = new TextMeshProUGUI();
        _flag = false;
        Engine.TryApply("{If(Flag,'yes','no')}", row);
        _flag = true;
        Engine.RefreshLiveRows(true, false);
        Check("event row condition refresh", "yes", row.text);
        Engine.TryApply(null, row);
        row.text = "built-in";
        Engine.RefreshLiveRows(true, false);
        Check("removed template is not replayed", "built-in", row.text);
        var judgementColor = new Color(2);
        Engine.TryApply("{If(Flag,'yes','no')}", row, 0, judgementColor);
        _flag = false;
        Engine.RefreshLiveRows(true, false);
        Check("judgement refresh keeps its base color", judgementColor.ToString(), row.color.ToString());
        Check("judgement refresh still updates text", "no", row.text);
        Values[1] = 7;
        Engine.TryApply("{TestCombo}", row, 1, judgementColor);
        Values[1] = 8;
        Engine.RefreshLiveRows(true, false);
        Check("periodic refresh retains the bound player", "8", row.text);
        Check("second-player refresh retains its base color", judgementColor.ToString(), row.color.ToString());
        Check("periodic refresh restores the caller player context", "0", Registry.CurrentPlayer.ToString());
        Values[0] = 10;
        Values[1] = 20;
        const string eased = "{EasedValue(EasedPlayer,0,1000,Linear):0.##}";
        var firstPlayerRow = new object();
        var secondPlayerRow = new object();
        Check("first player eased baseline", "10", Engine.EvaluateFor(eased, firstPlayerRow, 0));
        Check("second player eased baseline", "20", Engine.EvaluateFor(eased, secondPlayerRow, 1));
        Time.realtimeSinceStartup = .5f;
        Check("eased state stays isolated per player", "10", Engine.EvaluateFor(eased, firstPlayerRow, 0));
        const string moving = "{MovingMan(MovingPlayer,20,40,0,1000,false,Linear):0.##}";
        Values[0] = 10;
        Values[1] = 20;
        var movingFirst = new object();
        var movingSecond = new object();
        Time.realtimeSinceStartup = 0f;
        Check("first player moving baseline", "0", Engine.EvaluateFor(moving, movingFirst, 0));
        Check("second player moving baseline", "0", Engine.EvaluateFor(moving, movingSecond, 1));
        Time.realtimeSinceStartup = .5f;
        Check("moving state stays isolated per player", "0", Engine.EvaluateFor(moving, movingFirst, 0));
        Values[0] = 11;
        Check("moving change starts from configured start", "20", Engine.EvaluateFor(moving, movingFirst, 0));
        Time.realtimeSinceStartup = .75f;
        Check("moving change interpolates", "25", Engine.EvaluateFor(moving, movingFirst, 0));
        GameTags.ResetAnimationStates();
        Time.realtimeSinceStartup = 2f;
        Check("animation states reset for a new run", "0", Engine.EvaluateFor(moving, movingFirst, 0));
        Check("nonfinite effect argument keeps placeholder",
            "{EasedValue(EasedPlayer,0,NaN,Linear)}",
            Engine.Evaluate("{EasedValue(EasedPlayer,0,NaN,Linear)}"));
        Check("nonfinite effect source returns zero", "0", Engine.Evaluate("{EasedValue(NaNTag,0,500,Linear)}"));
        row.isActiveAndEnabled = false;
        Values[1] = 9;
        Engine.RefreshLiveRows(true, false);
        Check("inactive event rows do not refresh", "8", row.text);
        int liveRowsBeforeRebuild = Engine.LiveRowBindingCount;
        var destroyed = new TextMeshProUGUI();
        Engine.TryApply("{TestCombo}", destroyed);
        int liveRowsAfterRebuild = Engine.LiveRowBindingCount;
        destroyed.destroyed = true;
        Engine.RefreshLiveRows(true, true);
        Check("outside-play tick cleans destroyed row bindings", (liveRowsAfterRebuild - 1).ToString(), Engine.LiveRowBindingCount.ToString());
        Check("outside-play cleanup retains live bindings", liveRowsBeforeRebuild.ToString(), Engine.LiveRowBindingCount.ToString());
        row.isActiveAndEnabled = true;
        Engine.RefreshLiveRows(true, true);
        Check("outside-play refresh does not replay built-in event rows", "8", row.text);
        Engine.RefreshLiveRows(false, false);
        Check("reactivated ordinary row still waits for a tick", "8", row.text);
        Engine.RefreshLiveRows(true, false);
        Check("reactivated event row resumes with its bound player", "9", row.text);
        Values[0] = 100;
        Engine.TryApply("{TestCombo}", row);
        Values[0] = 123;
        Engine.RefreshLiveRows(false, false);
        Check("ordinary tags do not refresh between ticks", "100", row.text);
        Engine.RefreshLiveRows(true, false);
        Check("ordinary tag refreshes without host event", "123", row.text);
        Check("ordinary tag uses default base color", Color.white.ToString(), row.color.ToString());
        Check("ordinary tag is not per-frame", "False", Engine.NeedsLiveRefresh("{TestCombo}", true).ToString());
        Check("literal text has no live dependency", "False", Engine.NeedsLiveRefresh("plain text").ToString());
        Check("unknown tag has no live dependency", "False", Engine.NeedsLiveRefresh("{Unknown}").ToString());
        Time.realtimeSinceStartup = .4f;
        _flag = false;
        Engine.TryApply("{Pulse(Flag,10,20,1000,Linear):0.##}", row, 0, Color.white, refreshOnTick: false);
        _flag = true;
        Engine.RefreshLiveRows(false, false);
        Check("host-timed row retains per-frame animation", "20", row.text);
        Time.realtimeSinceStartup = .9f;
        Engine.RefreshLiveRows(false, false);
        Check("host-timed animation progresses between host updates", "15", row.text);
        Engine.TryApply("{TestCombo}", row, 0, Color.white, refreshOnTick: false);
        Values[0] = 200;
        Engine.RefreshLiveRows(true, false);
        Check("removing host-timed animation restores held value", "123", row.text);
        CheckEffectArguments("OutExpo", "FFD700", 8);
        CheckEffectArguments("", "FFD700", 8);
        CheckEffectArguments("OutExpo", "", 6);
        CheckEffectArguments("", "", 5);
        Registry.SetCustomTags(new[] { new CustomTagDef { Name = "PulseWrap", Template = pulse } });
        Check("custom animated dependency", "True", Engine.NeedsLiveRefresh("{PulseWrap}", true).ToString());
        Registry.SetCustomTags(new[] { new CustomTagDef { Name = "Cycle", Template = "{Cycle}{Cycle}{Cycle}" } });
        Check("cyclic custom dependency has no animation", "False", Engine.NeedsLiveRefresh("{Cycle}", true).ToString());
        Check("nested effect input refreshes per frame", "True", Engine.NeedsLiveRefresh("{ColorRange(EasedValue(Combo),0,100,FF0000,00FF00)}", true).ToString());
        var scripts = new[] {
            new CustomTagDef { Name = "ScriptCombo", UseJavaScript = true, Script = "tag('TestCombo') + 1" },
            new CustomTagDef { Name = "SafeGlobals", UseJavaScript = true, Script = "[typeof System, typeof require, typeof fetch, typeof eval].join(',')" },
            new CustomTagDef { Name = "BadScript", UseJavaScript = true, Script = "while(true) {}" },
            new CustomTagDef { Name = "BadReturn", UseJavaScript = true, Script = "({x:1})" },
            new CustomTagDef { Name = "Reader", UseJavaScript = true, Script = "tag('ScriptCombo') === null" },
            new CustomTagDef { Name = "Unused", UseJavaScript = true, Script = "throw new Error('unused')" },
        };
        Registry.SetCustomTags(scripts);
        Check("scripts off by default", "{ScriptCombo}", Engine.Evaluate("{ScriptCombo}"));
        Registry.SetCustomTags(scripts, scriptsEnabled: true);
        Values[1] = 7;
        string value = null;
        for (int i = 0; i < 4 && value != "8.0"; i++) value = Engine.Evaluate("{ScriptCombo:0.0}", 1);
        Check("JS primitive and player context", "8.0", value);
        Check("no host globals", "undefined,undefined,undefined,undefined", Engine.Evaluate("{SafeGlobals}"));
        Check("JS cannot read other scripts", "True", Engine.Evaluate("{Reader}"));
        Check("nonprimitive rejected", "{BadReturn}", Engine.Evaluate("{BadReturn}"));
        Check("bounded loop fallback", "{BadScript}", Engine.Evaluate("{BadScript}"));
        Check("JS in inactive branch not executed", "ok", Engine.Evaluate("{If(true,'ok','{Unused}')}"));
        TextAnimationTriggerChecks.ScriptTagFreeze();
        Registry.SetCustomTags(new[] { new CustomTagDef { Name = "HostScript", UseJavaScript = true, Script = "tag('TestCombo')" } }, true);
        PlaybackState.IsPaused = true;
        var firstHost = new TextMeshProUGUI();
        var secondHost = new TextMeshProUGUI();
        Engine.TryApply("{HostScript}", firstHost, 0, Color.white, readSample: name => name == "TestCombo" ? 11 : null);
        Engine.TryApply("{HostScript}", secondHost, 0, Color.white, readSample: name => name == "TestCombo" ? 29 : null);
        Check("custom JS reads the first host sample while paused", "11", firstHost.text);
        Check("custom JS does not reuse another row's sample", "29", secondHost.text);
        Engine.TryApply("{HostScript}", firstHost, 0, Color.white, readSample: _ => null);
        Check("custom JS retains its own frozen result when the host source changes", "11", firstHost.text);
        Check("custom JS host sample does not leak to unbound reads", "{HostScript}", Engine.Evaluate("{HostScript}"));
        PlaybackState.IsPaused = false;
        var patchTag = new CustomTagDef { Name = "PatchValue", FromGamePatch = true, PatchDefault = "waiting" };
        Registry.SetCustomTags(new[] { patchTag, new CustomTagDef { Name = "Combo", FromGamePatch = true },
            new CustomTagDef { Name = "PatchWrapper", Template = "{PatchValue:0.0}" } });
        Check("patch tag defaults without read-only JS opt-in", "waiting", Engine.Evaluate("{PatchValue}"));
        Check("patch tag and wrappers are live", "True", Engine.NeedsLiveRefresh("{PatchWrapper}").ToString());
        Check("built-in tag cannot be a patch destination", "False", Array.Exists(PatchTagValues.CaptureNames(), name => name == "Combo").ToString());
        var owner = new object();
        PatchTagValues.Publish(owner, new Dictionary<string, object> { ["PatchValue"] = 2.5 });
        Check("patch Tag formatting and nested templates", "2.5", Engine.Evaluate("{PatchWrapper}"));
        Registry.SetCustomTags(Array.Empty<CustomTagDef>());
        Registry.SetCustomTags(new[] { patchTag });
        Check("deleted tag does not regain stale published value", "waiting", Engine.Evaluate("{PatchValue}"));
        CheckCompositeConditions();
        Console.WriteLine($"Production template checks: {_checks} passed");
    }

    private static void Check(string label, string expected, string actual)
    {
        if (actual != expected) throw new Exception($"{label}: expected '{expected}', got '{actual}'");
        _checks++;
    }

    private static void CheckCompositeConditions()
    {
        var culture = CultureInfo.CurrentCulture;
        double combo = Values[0];
        bool flag = _flag, playing = PlaybackState.IsPlaying, paused = PlaybackState.IsPaused;
        float time = Time.realtimeSinceStartup;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            PlaybackState.IsPlaying = true;
            PlaybackState.IsPaused = false;
            Values[0] = 125;
            _flag = true;
            Registry.SetCustomTags(new[]
            {
                new CustomTagDef { Name = "AliasCombo", Template = "{TestCombo}" },
                new CustomTagDef { Name = "NestedCombo", Template = "{AliasCombo}" },
                new CustomTagDef { Name = "NegativeValue", Template = "-2.5" },
                new CustomTagDef { Name = "FractionValue", Template = ".125" },
                new CustomTagDef { Name = "ExponentValue", Template = "1.25e2" },
                new CustomTagDef { Name = "SmallExponentValue", Template = "1.25e-2" },
                new CustomTagDef { Name = "LeadingZeros", Template = "00125" },
                new CustomTagDef { Name = "InvalidValue", Template = "12oops" },
                new CustomTagDef { Name = "CommaValue", Template = "1,25" },
                new CustomTagDef { Name = "GroupedValue", Template = "1,234" },
                new CustomTagDef { Name = "NaNValue", Template = "NaN" },
                new CustomTagDef { Name = "InfinityValue", Template = "Infinity" },
                new CustomTagDef { Name = "NegativeInfinityValue", Template = "-Infinity" },
                new CustomTagDef { Name = "OverflowValue", Template = "1e309" },
                new CustomTagDef { Name = "AliasFlag", Template = "{Flag}" },
                new CustomTagDef { Name = "MissingValue", Template = "{MissingNumericTag}" },
            });
            foreach (var test in new[]
            {
                ("alias greater or equal", "AliasCombo >= 100", "yes"),
                ("alias greater", "AliasCombo > 124", "yes"),
                ("alias less", "AliasCombo < 126", "yes"),
                ("alias less or equal", "AliasCombo <= 125", "yes"),
                ("alias numeric equal", "AliasCombo == 125", "yes"),
                ("alias numeric not equal", "AliasCombo != 124", "yes"),
                ("alias numeric false branch", "AliasCombo > 200", "no"),
                ("alias on right", "125 == AliasCombo", "yes"),
                ("nested alias", "NestedCombo >= 125", "yes"),
                ("negative decimal alias", "NegativeValue < -2", "yes"),
                ("negative decimal equality", "NegativeValue == -2.5", "yes"),
                ("fraction alias", "FractionValue > 0.1", "yes"),
                ("exponent alias", "ExponentValue == 125", "yes"),
                ("negative exponent alias", "SmallExponentValue == 0.0125", "yes"),
                ("exponent threshold", "AliasCombo >= 1.25e2", "yes"),
                ("two numeric alias ordering", "AliasCombo >= ExponentValue", "yes"),
                ("quoted numeric text equal", "LeadingZeros == '00125'", "yes"),
                ("quoted numeric text differs", "LeadingZeros == '125'", "no"),
                ("quoted numbers remain text", "'01' == '1'", "no"),
                ("two text aliases retain ordinal equality", "AliasCombo == ExponentValue", "no"),
                ("boolean alias", "AliasFlag", "yes"),
                ("boolean alias equality", "AliasFlag == true", "yes"),
                ("nonfinite text can still be compared as text", "NaNValue == 'NaN'", "yes"),
            })
            {
                string template = "{If(" + test.Item2 + ",'yes','no')}";
                Check(test.Item1, test.Item3, Engine.Evaluate(template));
            }
            foreach (string condition in new[]
            {
                "InvalidValue > 1", "InvalidValue == 1", "InvalidValue != 1", "MissingValue > 1",
                "CommaValue > 1", "GroupedValue > 1", "NaNValue > 1", "NaNValue == 1",
                "InfinityValue > 1", "NegativeInfinityValue < 1", "OverflowValue > 1", "NaNTag != 0",
                "'01' > 1", "AliasCombo > '100'",
            })
            {
                string template = "{If(" + condition + ",'yes','no')}";
                Check("invalid numeric condition: " + condition, template, Engine.Evaluate(template));
            }
            Values[0] = 125.5;
            Check("numeric alias uses invariant culture", "yes", Engine.Evaluate("{If(AliasCombo == 125.5,'yes','no')}"));
            const string branch = "{If(NestedCombo >= 100,'hit','wait')}";
            var surface = new object();
            Values[0] = 0;
            Check("alias condition baseline", "wait", Engine.EvaluateFor(branch, surface));
            PlaybackState.IsPaused = true;
            Values[0] = 125;
            Check("alias condition freezes while paused", "wait", Engine.EvaluateFor(branch, surface));
            Check("unobserved paused alias retains placeholder", branch, Engine.EvaluateFor(branch, new object()));
            PlaybackState.IsPaused = false;
            Check("alias condition resumes with actual value", "hit", Engine.EvaluateFor(branch, surface));
            const string paired = "{If(AliasCombo >= NegativeValue,'hit','wait')}";
            surface = new object();
            Values[0] = -3;
            Check("two alias condition baseline", "wait", Engine.EvaluateFor(paired, surface));
            PlaybackState.IsPaused = true;
            Values[0] = 125;
            Check("two alias operands keep independent frozen state", "wait", Engine.EvaluateFor(paired, surface));
            PlaybackState.IsPaused = false;
            Check("two alias operands resume", "hit", Engine.EvaluateFor(paired, surface));
            const string pulse = "{Pulse(NestedCombo >= 100,10,20,1000,Linear):0.##}";
            surface = new object();
            Values[0] = 0;
            Time.realtimeSinceStartup = 20;
            Check("alias pulse baseline", "10", Engine.EvaluateFor(pulse, surface));
            PlaybackState.IsPaused = true;
            Values[0] = 125;
            Check("alias pulse does not trigger while paused", "10", Engine.EvaluateFor(pulse, surface));
            PlaybackState.IsPaused = false;
            Check("alias pulse triggers on resumed crossing", "20", Engine.EvaluateFor(pulse, surface));
            Time.realtimeSinceStartup = 20.5f;
            PlaybackState.IsPaused = true;
            Check("active alias pulse freezes while paused", "20", Engine.EvaluateFor(pulse, surface));
            PlaybackState.IsPaused = false;
            Check("alias pulse interpolates", "15", Engine.EvaluateFor(pulse, surface));
            Time.realtimeSinceStartup = 21;
            Values[0] = 0;
            Check("alias pulse rearms", "10", Engine.EvaluateFor(pulse, surface));
            Values[0] = 125;
            Check("alias pulse retriggers", "20", Engine.EvaluateFor(pulse, surface));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            Values[0] = combo;
            _flag = flag;
            PlaybackState.IsPlaying = playing;
            PlaybackState.IsPaused = paused;
            Time.realtimeSinceStartup = time;
            Registry.SetCustomTags(Array.Empty<CustomTagDef>());
        }
    }

    private static void CheckEffectArguments(string ease, string atMax, int count)
    {
        string expression = TagExpressionBuilder.ColorRange("Combo", 0, 100, "FF0000", "00FF00", ease, atMax);
        Check("generated effect parses", "True", TagArgParser.TrySplit(expression, out var name, out var args).ToString());
        Check("generated effect name", "ColorRange", name);
        Check("generated effect argument count", count.ToString(), args.Length.ToString());
        if (count >= 6) Check("generated easing slot", ease, args[5]);
        if (count == 8)
        {
            Check("generated maxLength is omitted", "", args[6]);
            Check("generated atMax slot", atMax, args[7]);
        }
    }
}

namespace JipperOverlayer
{
    internal static class Loader
    {
        internal static void Log(string text) { }
        internal static void Warning(string text) => Console.WriteLine(text);
    }
}

namespace JipperOverlayer.Overlayer.Tags
{
    internal static class PlaybackState
    {
        internal static bool IsPlaying = true, IsPaused;
    }
    internal static partial class GameTags
    {
        private static scrMarginTracker TrackerFor(int player) => null;
    }
}

namespace UnityEngine
{
    public partial record struct Color(int Value)
    {
        public static Color white => new(1);
    }
    internal static class Time
    {
        internal static float realtimeSinceStartup;
        internal static float unscaledDeltaTime;
    }
}

namespace TMPro
{
    public sealed partial class TextMeshProUGUI
    {
        public string text;
        public Color color;
        public bool isActiveAndEnabled = true;
        public bool destroyed;
        public static implicit operator bool(TextMeshProUGUI text) => text != null && !text.destroyed;
    }
}
