using System;
using JipperOverlayer.Overlayer;

namespace JipperOverlayer;

public static partial class Main
{
    internal static void ApplyProfile(Settings next)
    {
        if (next == null) throw new ArgumentNullException(nameof(next));
        // Only startup restores approvals from disk. Profile changes carry the live
        // owner forward, including revocations that could not be persisted.
        next.InheritGameScripts(Settings);
        Settings = next;
        if (FontManager.FontList != null && !string.IsNullOrEmpty(next.FontName))
            next.FontIndex = Math.Max(0, FontManager.FindFontIndex(next.FontName));
        next.LabelsDirty = true;
        Overlayer.Tags.TemplateEngine.RebindProfile();
        Overlayer.Tags.GameTags.ResetAnimationStates();
        Overlayer.Tags.TagManager.SetCustomTags(next.CustomTags, next.EnableTagJavaScript, prunePatchValues: false);
        if (_enabled) PatchManager.RefreshPatches();
        if (_overlay == null) return;
        _overlay.MaybeRebuildCustomTexts(preserveTemplateState: true);
        _overlay.ApplyFontToAll();
        _overlay.UpdateSize();
        _overlay.RefreshVisibility();
        if (_overlay.GameObject.activeSelf) _overlay.RefreshAllTexts();
    }
}
