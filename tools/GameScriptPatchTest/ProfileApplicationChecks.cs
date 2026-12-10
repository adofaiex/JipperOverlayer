using System;
using System.Collections.Generic;
using System.IO;
using JipperOverlayer;
using JipperOverlayer.Overlayer.Scripting;

internal static class ProfileApplicationChecks
{
    internal static void Run()
    {
        int checks = 0;
        var failures = new List<string>();
        void Check(bool ok, string message) { checks++; if (!ok) failures.Add(message); }
        var overlay = new JipperOverlayer.Overlayer.Overlay();
        var previous = new Settings { Size = 1 };
        Main.Arrange(previous, overlay, true);
        var next = new Settings { Size = 0.5f, HideDebugText = true };
        Main.ApplyProfile(next);
        Check(PatchManager.HideDebugInstalled, "Switch installs conditional patches using the new Settings");
        Check(overlay.Scale == 0.5f, "Switch updates Size even with unchanged custom rows and PatchLevelName=false");
        Main.ApplyProfile(new Settings { Size = 1, HideDebugText = false });
        Check(!PatchManager.HideDebugInstalled, "Switch removes previously enabled conditional patches");

        string dir = Path.Combine(Path.GetTempPath(), "jipper-profile-script-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (bool revoke in new[] { false, true })
            {
                GameScriptPatches.Clear();
                string path = Path.Combine(dir, revoke ? "revoke.json" : "disable.json");
                bool failWrites = false;
                var store = new GameScriptStateStore(path, (_, text) =>
                {
                    if (failWrites) throw new IOException("simulated denied approval write");
                    File.WriteAllText(path, text);
                });
                var patch = new GameScriptPatch
                {
                    Target = "Fixture::Compute(System.Int32)", Prefix = "skip(81);", Enabled = true,
                };
                var drafts = new List<GameScriptPatch> { patch };
                store.Apply(true, drafts, out _);
                Check(new Fixture().Compute(2) == 81, "Approved fixture patch runs before revocation");
                failWrites = true;
                string status = revoke ? store.RemoveApproved(patch) : store.Apply(false, drafts, out _);
                Check(status.Contains("Could not save"), "Approval write failure is actually exercised");
                Check(new Fixture().Compute(2) == 4, "Disable/revoke immediately removes the running patch despite failed save");
                previous = new Settings { EnableGameScriptPatches = revoke, ScriptPath = path };
                previous.SetState(store);
                Main.Arrange(previous, overlay, true);
                next = new Settings { ScriptPath = path };
                Main.ApplyProfile(next);
                Check(new Fixture().Compute(2) == 4, "Switch must not revive stale disk approval after " + (revoke ? "revoke" : "disable"));
                Check(ReferenceEquals(previous.State, next.State), "Switch retains the current global approval owner");
                Check(next.EnableGameScriptPatches == previous.EnableGameScriptPatches, "Switch retains current global enable state");
                Check(next.State.Approved.Count == 0, "Switch does not reload revoked approvals from disk");
            }
            GameScriptPatches.Clear();
            string approvedPath = Path.Combine(dir, "approved.json");
            var approvedStore = new GameScriptStateStore(approvedPath, File.WriteAllText);
            var approvedPatch = new GameScriptPatch
            {
                Target = "Fixture::Compute(System.Int32)", Prefix = "setTag('ProfileValue', 81); skip(81);", Enabled = true,
            };
            PatchTagValues.SetNames(Array.Empty<string>());
            approvedStore.Apply(true, new[] { approvedPatch }, out _);
            PatchTagValues.SetNames(new[] { "ProfileValue" });
            Check(new Fixture().Compute(2) == 4, "A new visible tag cannot change the approved batch before Apply");
            approvedStore.Apply(true, new[] { approvedPatch }, out _);
            Check(new Fixture().Compute(2) == 81 && PatchTagValues.TryRead("ProfileValue", out _),
                "Approved patch both publishes its tag and changes the result");
            previous = new Settings { EnableGameScriptPatches = true, CustomTags = new[] { "ProfileValue" } };
            previous.SetState(approvedStore);
            Main.Arrange(previous, overlay, true);
            next = new Settings
            {
                GameScriptPatchList = new List<GameScriptPatch>
                {
                    new() { Target = approvedPatch.Target, Prefix = "skip(99);", Enabled = true },
                },
            };
            Main.ApplyProfile(next);
            Check(new Fixture().Compute(2) == 81, "Switch keeps approved code, not the incoming profile's different draft");
            Check(!PatchTagValues.TryRead("ProfileValue", out _), "A profile without the tag hides its output without breaking the patch");
            Main.ApplyProfile(previous);
            Check(PatchTagValues.TryRead("ProfileValue", out var previousValue) && (double)previousValue == 81,
                "Rolling back application restores visibility of the last published value without running the hook");
            Main.ApplyProfile(next);
            PatchTagValues.PruneHidden();
            var restarted = new GameScriptStateStore(approvedPath, File.WriteAllText);
            restarted.Restore(next.GameScriptPatchList, out bool restoredEnabled, out _);
            Check(restoredEnabled && new Fixture().Compute(2) == 81 && !PatchTagValues.TryRead("ProfileValue", out _),
                "Restart from the profile without the tag restores the approved patch behavior");
            PatchTagValues.SetNames(new[] { "ProfileValue" });
            Check(new Fixture().Compute(2) == 81 && PatchTagValues.TryRead("ProfileValue", out _),
                "The approved patch publishes again when the tag is visible");
            PatchTagValues.SetNames(Array.Empty<string>());
            Check(next.GameScriptPatchList[0].Id == approvedStore.Approved[0].Id && next.DraftsDirty,
                "Incoming draft associates with its existing approval and remains visibly dirty");
            Check(ReferenceEquals(next.State, approvedStore), "Successful approvals share the same owner across profiles");
            GameScriptPatches.Clear(); // Simulate mod Disable, which retires hooks but retains approval metadata.
            int refreshes = PatchManager.RefreshCount;
            Main.Arrange(next, null, false);
            var disabledProfile = new Settings { HideDebugText = true };
            Main.ApplyProfile(disabledProfile);
            Check(new Fixture().Compute(2) == 4 && PatchManager.RefreshCount == refreshes,
                "Switch while disabled must not reinstall script or conditional patches");
            Check(disabledProfile.EnableGameScriptPatches && ReferenceEquals(disabledProfile.State, approvedStore),
                "Disabled profile switch preserves global enabled preference without activating hooks");
            Main.Arrange(new Settings(), null, true);
            Main.ApplyProfile(new Settings { HideDebugText = true });
            Check(PatchManager.HideDebugInstalled, "Conditional patches refresh even without an overlay");
        }
        finally { GameScriptPatches.Clear(); Directory.Delete(dir, true); }
        if (failures.Count != 0)
        {
            Console.WriteLine("Profile application regressions: " + string.Join("; ", failures));
            throw new Exception("Profile application regressions failed; see the explicit report above.");
        }
        Console.WriteLine("Profile application checks: " + checks + " passed.");
    }
}

namespace JipperOverlayer
{
    public static partial class Main
    {
        public static Settings Settings { get; private set; }
        private static bool _enabled;
        private static Overlayer.Overlay _overlay;
        internal static void Arrange(Settings settings, Overlayer.Overlay overlay, bool enabled)
        { Settings = settings; _overlay = overlay; _enabled = enabled; }
    }

    // UI and Unity boundary only; Main.ApplyProfile is linked directly from production.
    public partial class Settings
    {
        public string FontName;
        public int FontIndex;
        public bool LabelsDirty, EnableTagJavaScript, HideDebugText, EnableGameScriptPatches;
        public float Size = 1;
        public string[] CustomTags = Array.Empty<string>();
        public string ScriptPath;
        public List<GameScriptPatch> GameScriptPatchList = new();
        private GameScriptStateStore _gameScriptState;
        private string _patchScriptStatus;
        private bool _patchScriptDirty;
        internal GameScriptStateStore State => _gameScriptState;
        internal bool DraftsDirty => _patchScriptDirty;
        internal void SetState(GameScriptStateStore state) => _gameScriptState = state;
        private GameScriptStateStore GameScriptState() => _gameScriptState ??= new(ScriptPath, File.WriteAllText);
        internal void RestoreGameScripts() => GameScriptState().Restore(GameScriptPatchList, out EnableGameScriptPatches, out _patchScriptDirty);
    }

    internal static class PatchManager
    {
        internal static bool HideDebugInstalled;
        internal static int RefreshCount;
        internal static void RefreshPatches() { RefreshCount++; HideDebugInstalled = Main.Settings.HideDebugText; }
    }
}

namespace JipperOverlayer.Overlayer
{
    internal static class FontManager
    {
        internal static readonly object FontList = null;
        internal static int FindFontIndex(string name) => 0;
    }
    internal sealed class Overlay
    {
        internal sealed class ObjectBoundary { public bool activeSelf = true; }
        internal readonly ObjectBoundary GameObject = new();
        internal float Scale = 1;
        internal void MaybeRebuildCustomTexts(bool preserveTemplateState = false) { }
        internal void ApplyFontToAll() { }
        internal void RefreshVisibility() { }
        internal void RefreshAllTexts() { }
        internal void UpdateSize() => Scale = Main.Settings.Size;
    }
}

namespace JipperOverlayer.Overlayer.Tags
{
    internal static class TemplateEngine { internal static void RebindProfile() { } }
    internal static class GameTags { internal static void ResetAnimationStates() { } }
    internal static class TagManager
    {
        internal static void SetCustomTags(string[] tags, bool enabled, bool prunePatchValues = true) => Scripting.PatchTagValues.SetNames(tags, prunePatchValues);
    }
}
