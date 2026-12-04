using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using HarmonyLib;
using JipperOverlayer;
using JipperOverlayer.Overlayer.Scripting;

internal static class Program
{
    private const string IntTarget = "Fixture::Compute(System.Int32)";
    private const string VoidTarget = "Fixture::Touch(System.Boolean,System.String)";
    private static int RestoreAttempts;

    public static void Main()
    {
        var fixture = new Fixture();
        var defs = new[] { Definition(IntTarget,
            "let old = getArg(0); if (old < 0) { skip(80); return; } setArg(0, old + 4);",
            "if (ranOriginal()) setResult(getResult() + getArg(0)); else setResult(getResult() + 1);"),
            Definition(VoidTarget, "if (getArg(0)) skip(); else setArg(1, 'new');", "if (ranOriginal()) getArg(1);"),
            Definition("Fixture::Text()", "skip(null);", "if (getResult() === null) setResult('postfix');"),
            Definition("Fixture::Single(System.Single)", "setArg(0, 2.25);", "setResult(getResult() + 0.5);"),
        };
        var foreign = new Harmony("test.foreign");
        var method = typeof(Fixture).GetMethod(nameof(Fixture.Compute), new[] { typeof(int) });
        foreign.Patch(method, postfix: new HarmonyMethod(typeof(Program).GetMethod(nameof(ForeignPostfix))));
        try
        {
            Console.WriteLine(GameScriptPatches.Apply(false, defs));
            Check(fixture.Compute(2) == 4, "disabled ignores definitions");
            Apply(defs);
            Check(fixture.Compute(2) == 18, "typed int Prefix changes actual arg; Postfix sees it and changes result");
            var count = fixture.Calls;
            Check(fixture.Compute(-1) == 81 && fixture.Calls == count, "typed Prefix skips and Postfix receives run status");
            Check(fixture.Compute("different") == 123, "exact overload selection");
            Fixture.Touch(true, "initial");
            Check(Fixture.Last == null, "void skip");
            Fixture.Touch(false, "initial");
            Check(Fixture.Last == "new", "void argument rewrite");
            Check(Fixture.Text() == "postfix", "typed string result accepts null and replacement");
            Check(Fixture.Single(0) == 2.75f, "typed Single argument/result");
            Check(Program.ForeignCalls == 3, "foreign owner present");

            Invalid(Definition("System.Math::Abs(System.Int32)", "skip(0);"));
            Invalid(Definition("Fixture::ByRef(System.Int32&)", "skip();"));
            Invalid(Definition("Fixture::Compute(int)", "skip(0);"));
            Invalid(Definition(IntTarget, "setArg(0, globalThis.System);"));
            var orphanTarget = "Fixture::Orphan()";
            Invalid(Definition(orphanTarget, "skip(99);"), Definition(IntTarget, "setArg(;"));
            Check(Fixture.Orphan() == 5, "earlier valid definition in a rejected batch never activates");
            Check(fixture.Compute(2) == 18, "invalid reload leaves prior valid batch live");

            Apply(new[] { Definition(IntTarget,
                "setArg(0, 99); skip(50); setArg(0, 1.5);", "setResult(100); setResult('no coercion');") });
            Check(fixture.Compute(2) == 4, "phase failures discard staged args, skip and result");
            Check(Harmony.GetPatchInfo(typeof(Fixture).GetMethod(nameof(Fixture.Text)))?.Owners.Count is null or 0,
                "retired target has no remaining script hooks");
            var warnings = Loader.Warnings.FindAll(x => x.Contains(" failed:")).Count;
            Check(warnings >= 2, "both phases report failures");
            Check(fixture.Compute(2) == 4 && Loader.Warnings.FindAll(x => x.Contains(" failed:")).Count == warnings, "phase backoff");

            Apply(new[] { Definition(IntTarget,
                "setArg(0, 99); while (true) {}") });
            Check(fixture.Compute(2) == 4, "statement/time budget fails open");
            Apply(new[] { Definition(IntTarget,
                "setArg(0, 99); for (let i=0; i<41; i++) getArg(0);") });
            Check(fixture.Compute(2) == 4, "API call budget fails open");

            GameScriptPatches.Clear();
            GameScriptPatches.Clear();
            var patches = Harmony.GetPatchInfo(method);
            Check(patches != null && patches.Prefixes.Count == 0 && patches.Postfixes.Count == 1
                && patches.Postfixes[0].owner == foreign.Id, "clear removes only local owner and is idempotent");
            Check(fixture.Compute(2) == 4, "clear restores original behavior");
            CheckStartupState(fixture);
            CheckControlsAndTags(new Fixture());
            fixture.ShowText();
            Check(fixture.Prompts == 1, "sample fixture displays the opening prompt normally");
            Apply(new[] { Definition("Fixture::ShowText()", "skip();") });
            fixture.ShowText();
            Check(fixture.Prompts == 1, "sample Prefix skip() suppresses the no-argument void method");
            GameScriptPatches.Clear();
            fixture.ShowText();
            Check(fixture.Prompts == 2, "clearing sample restores the opening prompt");
            PatchScriptBudgetChecks.Run();
            ProfileApplicationChecks.Run();
            Console.WriteLine("GameScriptPatchTest passed.");
        }
        finally { GameScriptPatches.Clear(); foreign.UnpatchAll(foreign.Id); }
    }

    private static void CheckStartupState(Fixture fixture)
    {
        string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "patch-state-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "GameScriptPatches.json");
        string backup = path + ".bak";
        var drafts = new[] { Definition(IntTarget, "skip(27);") };
        var store = new GameScriptStateStore(path, WriteAtomic);
        try
        {
            string status = store.Restore(drafts, out bool enabled, out bool dirty);
            Check(status == null && !enabled && !dirty && fixture.Compute(2) == 4, "first startup does not activate drafts");
            store.Apply(true, drafts, out dirty);
            Check(!dirty && File.Exists(path) && fixture.Compute(2) == 27, "successful apply saves the running snapshot");
            drafts[0].Prefix = "skip(90);";
            GameScriptPatches.Clear();
            status = new GameScriptStateStore(path, WriteAtomic).Restore(drafts, out enabled, out dirty);
            Check(status.StartsWith("Restored:") && enabled && dirty && fixture.Compute(2) == 27, "startup restores approved version, not edited drafts");

            drafts[0].Prefix = "skip(;";
            status = store.Apply(true, drafts, out dirty);
            Check(status.StartsWith("Not applied") && dirty && fixture.Compute(2) == 27, "failed draft apply preserves running snapshot");
            GameScriptPatches.Clear();
            store.Restore(drafts, out enabled, out dirty);
            Check(enabled && dirty && fixture.Compute(2) == 27, "failed draft apply preserves startup snapshot");

            store.Apply(false, drafts, out dirty);
            Check(!dirty && fixture.Compute(2) == 4 && File.Exists(backup), "turning off removes hooks and persists disabled state");
            status = new GameScriptStateStore(path, WriteAtomic).Restore(drafts, out enabled, out dirty);
            Check(status == null && !enabled && fixture.Compute(2) == 4, "disabled stays disabled after restart");
            File.WriteAllText(path, "{");
            status = store.Restore(drafts, out enabled, out dirty);
            Check(status.Contains("no patches restored") && !enabled && fixture.Compute(2) == 4, "invalid state never revives an enabled backup");

            const string tooManyControls =
                "{\"Version\":2,\"Enabled\":false,\"Applied\":[{" +
                "\"Id\":\"0123456789abcdef0123456789abcdef\",\"Enabled\":true," +
                "\"Target\":\"Fixture::Compute(System.Int32)\",\"Prefix\":\"skip(1);\"," +
                "\"Controls\":[{},{},{},{},{},{},{},{},{},{},{},{},{},{},{},{},{}]}]}";
            File.WriteAllText(path, tooManyControls);
            status = store.Restore(drafts, out enabled, out dirty);
            Check(status.Contains("controls") && !enabled && !dirty && fixture.Compute(2) == 4,
                "oversized saved control list fails closed");

            string stale = File.ReadAllText(backup).Replace("Fixture::Compute(System.Int32)", "Fixture::Absent(System.Int32)");
            File.WriteAllText(path, stale);
            status = store.Restore(drafts, out enabled, out dirty);
            Check(status.StartsWith("Could not restore") && dirty && fixture.Compute(2) == 4, "changed game signature fails closed and reports an error");

            drafts[0].Target = IntTarget;
            drafts[0].Prefix = "skip(27);";
            store.Apply(true, drafts, out dirty);
            var installFailureStore = new GameScriptStateStore(path, WriteAtomic, FailInstallation);
            status = installFailureStore.Apply(true, new[] { Definition(IntTarget, "skip(88);") }, out dirty);
            Check(status.Contains("Startup snapshot disabled") && dirty && fixture.Compute(2) == 4
                && installFailureStore.Approved.Count == 0, "runtime installation failure clears and persists the approved snapshot");
            status = new GameScriptStateStore(path, WriteAtomic).Restore(drafts, out enabled, out dirty);
            Check(status == null && !enabled && fixture.Compute(2) == 4, "installation failure stays disabled after restart");

            store = new GameScriptStateStore(path, WriteAtomic);
            store.Apply(true, drafts, out dirty);
            GameScriptPatches.Clear();
            RestoreAttempts = 0;
            var restoreFailureStore = new GameScriptStateStore(path, WriteAtomic, CountedFailInstallation);
            status = restoreFailureStore.Restore(drafts, out enabled, out dirty);
            Check(status.StartsWith("Could not restore") && !enabled && !dirty && fixture.Compute(2) == 4
                && restoreFailureStore.Approved.Count == 1 && RestoreAttempts == 1
                && File.ReadAllText(path).Contains("\"Enabled\": false"),
                "startup restore failure retains the approved snapshot and persists it disabled");
            var nextStartup = new GameScriptStateStore(path, WriteAtomic, CountedFailInstallation);
            status = nextStartup.Restore(drafts, out enabled, out dirty);
            Check(status.Contains("saved but disabled") && !enabled && !dirty && nextStartup.Approved.Count == 1
                && RestoreAttempts == 1 && fixture.Compute(2) == 4,
                "disabled approved snapshot remains inspectable without automatic retry");
            status = new GameScriptStateStore(path, WriteAtomic).Apply(true, drafts, out dirty);
            Check(status.Contains("active") && fixture.Compute(2) == 27,
                "user can explicitly re-apply a retained startup snapshot");
        }
        finally { GameScriptPatches.Clear(); Directory.Delete(directory, true); }
    }

    private static string FailInstallation(bool enabled, IEnumerable<GameScriptPatch> definitions, out bool applied)
    {
        GameScriptPatches.Clear();
        applied = false;
        return "Installation failed; scripts disabled: injected test failure.";
    }

    private static string CountedFailInstallation(bool enabled, IEnumerable<GameScriptPatch> definitions, out bool applied)
    {
        RestoreAttempts++;
        return FailInstallation(enabled, definitions, out applied);
    }

    private static void CheckControlsAndTags(Fixture fixture)
    {
        string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "patch-controls-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "GameScriptPatches.json");
        PatchTagValues.SetNames(new[] { "Message", "Volume", "Shown" });
        try
        {
            var patch = Definition("Fixture::Text()", "", "if (control('enabled')) { setTag('Message', control('label')); setTag('Volume', control('amount')); setTag('Shown', true); setResult(control('label')); }");
            patch.Controls.AddRange(new[] {
                new GameScriptControl { Key = "enabled", Toggle = true },
                new GameScriptControl { Key = "label", Kind = GameScriptControlKind.Text, Text = "hello" },
                new GameScriptControl { Key = "amount", Kind = GameScriptControlKind.Slider, Number = 12.5f },
            });
            var other = Definition(IntTarget, "setTag('Message', 'other');");
            var drafts = new[] { patch, other };
            var store = new GameScriptStateStore(path, WriteAtomic);
            store.Apply(true, drafts, out bool dirty);
            Check(!dirty && patch.Id.Length == 32 && store.Approved.Count == 2, "controls are approved with the script");
            fixture.Compute(1);
            Check(Fixture.Text() == "hello" && PatchTagValues.TryRead("Message", out var text) && (string)text == "hello"
                && PatchTagValues.TryRead("Volume", out var num) && (double)num == 12.5 && PatchTagValues.TryRead("Shown", out var flag) && (bool)flag,
                "all three control types and typed Tag values work; last successful writer wins");
            var approved = store.Approved[0];
            var changed = approved.Controls.ConvertAll(c => c.Copy());
            changed[1].Text = "updated";
            patch.Postfix = "setResult('UNAPPROVED');";
            Check(store.SetControlValues(approved, changed).StartsWith("Approved") && Fixture.Text() == "updated", "control-only update never runs draft code");
            changed[2].Number = 900;
            Check(store.SetControlValues(approved, changed).StartsWith("Control values unchanged") && Fixture.Text() == "updated", "slider out of range rejected");
            Check(store.SetPaused(approved, true) == "Patch paused." && Fixture.Text() == "original"
                && PatchTagValues.TryRead("Message", out text) && (string)text == "other" && !PatchTagValues.TryRead("Volume", out _),
                "pause restores original method and clears only that patch's values");
            store = new(path, WriteAtomic);
            store.Restore(drafts, out bool enabled, out dirty);
            Check(enabled && dirty && store.Approved[0].Paused && Fixture.Text() == "original" && !PatchTagValues.TryRead("Message", out _),
                "pause persists but published Tag values do not");
            store.SetPaused(store.Approved[0], false);
            Check(Fixture.Text() == "updated", "resume uses saved controls and approved code");
            Check(store.RemoveApproved(patch).StartsWith("Applied patch removed") && Fixture.Text() == "original" && store.Approved.Count == 1
                && !PatchTagValues.TryRead("Message", out _), "remove affects only the selected entry and clears its output");
            fixture.Compute(1);
            Check(PatchTagValues.TryRead("Message", out text) && (string)text == "other", "other patch still runs after remove");

            Apply(new[] { Definition(IntTarget, "setTag('Message', 'must not publish'); setArg(0, 0.5);") });
            Check(fixture.Compute(2) == 4 && !PatchTagValues.TryRead("Message", out _), "failed hook discards staged tag write and argument edits");
            Apply(new[] { Definition(IntTarget, "setArg(0, 10); setTag('Combo', 100);") });
            Check(fixture.Compute(2) == 4 && !PatchTagValues.TryRead("Combo", out _), "unapproved tag cannot be written");
            var invalid = Definition(IntTarget, "setArg(0, 5);");
            invalid.Controls.Add(new GameScriptControl { Key = "same" });
            invalid.Controls.Add(new GameScriptControl { Key = "same" });
            Invalid(invalid);
            const string v1 = "{\"Version\":1,\"Enabled\":true,\"Applied\":[{\"Target\":\"Fixture::Compute(System.Int32)\",\"Prefix\":\"skip(11);\"}]}";
            File.WriteAllText(path, v1);
            var legacy = new[] { Definition(IntTarget, "skip(11);") };
            store.Restore(legacy, out enabled, out dirty);
            Check(enabled && !dirty && legacy[0].Id == store.Approved[0].Id && fixture.Compute(2) == 11, "legacy snapshot restores and associates the draft");
            store = new(path, WriteAtomic);
            store.Restore(legacy, out enabled, out dirty);
            Check(enabled && !dirty && legacy[0].Id == store.Approved[0].Id, "legacy ID stays stable if only the draft was saved");
            PatchTagValues.SetNames(new[] { "MyPatchText" });
            var example = Definition("Fixture::ShowText()", "", "setTag('MyPatchText', control('enabled') === true ? (control('label') ?? '') : '');");
            example.Controls.Add(new GameScriptControl { Key = "enabled", Toggle = true });
            example.Controls.Add(new GameScriptControl { Key = "label", Kind = GameScriptControlKind.Text, Text = "Ready" });
            store.Apply(true, new[] { example }, out dirty);
            var before = fixture.Prompts;
            fixture.ShowText();
            Check(!dirty && fixture.Prompts == before + 1 && PatchTagValues.TryRead("MyPatchText", out text) && (string)text == "Ready",
                "panel example publishes text without changing the original prompt");
            var values = store.Approved[0].Controls.ConvertAll(c => c.Copy());
            values[0].Toggle = false;
            store.SetControlValues(store.Approved[0], values);
            fixture.ShowText();
            Check(PatchTagValues.TryRead("MyPatchText", out text) && (string)text == "", "example toggle clears the tag on next hook call");
        }
        finally { GameScriptPatches.Clear(); PatchTagValues.SetNames(Array.Empty<string>()); Directory.Delete(directory, true); }
    }

    private static void WriteAtomic(string path, string contents)
    {
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, contents);
        if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
        else File.Move(temporary, path);
    }

    public static int ForeignCalls;
    public static void ForeignPostfix() => ForeignCalls++;
    private static GameScriptPatch Definition(string target, string prefix, string postfix = "") => new() { Target = target, Prefix = prefix, Postfix = postfix };
    private static void Apply(GameScriptPatch[] defs)
    {
        var status = GameScriptPatches.Apply(true, defs);
        Console.WriteLine(status);
        Check(status.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0, "valid batch applied");
    }
    private static void Invalid(params GameScriptPatch[] defs)
    {
        var status = GameScriptPatches.Apply(true, defs);
        Console.WriteLine(status);
        Check(status.IndexOf("not applied", StringComparison.OrdinalIgnoreCase) >= 0, "reject invalid definition: " + defs[defs.Length - 1].Target);
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
        Console.WriteLine("OK: " + message);
    }
}

internal sealed class Fixture
{
    internal int Calls;
    internal int Prompts;
    [MethodImpl(MethodImplOptions.NoInlining)] public void ShowText() => Prompts++;
    internal static string Last;
    [MethodImpl(MethodImplOptions.NoInlining)] public int Compute(int value) { Calls++; return value * 2; }
    [MethodImpl(MethodImplOptions.NoInlining)] public int Compute(string value) => 123;
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Touch(bool skip, string value) => Last = value;
    [MethodImpl(MethodImplOptions.NoInlining)] public static string Text() => "original";
    [MethodImpl(MethodImplOptions.NoInlining)] public static int Orphan() => 5;
    [MethodImpl(MethodImplOptions.NoInlining)] public static float Single(float value) => value;
    [MethodImpl(MethodImplOptions.NoInlining)] public static void ByRef(ref int value) => value++;
}
internal sealed class scrController;
namespace JipperOverlayer
{
    internal static class Loader
    {
        internal static readonly List<string> Warnings = new();
        internal static void Warning(string message) { Warnings.Add(message); Console.WriteLine(message); }
    }
    public static partial class Main
    {
        internal static void Warning(string message) => Loader.Warning(message);
    }
}
