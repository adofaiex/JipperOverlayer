using System;
using System.Reflection;
using TMPro;

namespace JipperOverlayer.Overlayer.Features;

internal static class CjkFallbackGlyphPatches
{
    private const BindingFlags InstanceMethods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    internal static void Register()
    {
        var type = typeof(TMP_FontAsset);
        var self = typeof(CjkFallbackGlyphPatches);
        var singlePostfix = self.GetMethod(nameof(OnCharacterAdded), BindingFlags.Static | BindingFlags.NonPublic);
        bool hasImmediateHook = RegisterSingle("TryAddCharacterInternal");
        RegisterSingle("TryGetCharacter_and_QueueRenderToTexture");
        if (!hasImmediateHook) Loader.Warning("FontManager: TMP dynamic character hook unavailable on this version");

        // The bool result is false when some glyphs are missing, even if other glyphs were added.
        var bulkPostfix = self.GetMethod(nameof(OnCharactersAdded), BindingFlags.Static | BindingFlags.NonPublic);
        foreach (var method in type.GetMethods(InstanceMethods))
            if (method.Name == "TryAddCharacters" && method.ReturnType == typeof(bool)) Attach(method, bulkPostfix);

        bool RegisterSingle(string name)
        {
            var method = type.GetMethod(name, InstanceMethods, null,
                new[] { typeof(uint), typeof(TMP_Character).MakeByRefType() }, null);
            return method?.ReturnType == typeof(bool) && Attach(method, singlePostfix);
        }
    }

    private static bool Attach(MethodInfo target, MethodInfo postfix)
    {
        try { PatchManager.RegisterManualPatch(target, postfix); return true; }
        catch (Exception e)
        {
            Loader.Warning($"FontManager: hook {target.Name} unavailable: {e.Message}");
            return false;
        }
    }

    private static void OnCharacterAdded(TMP_FontAsset __instance, bool __result, TMP_Character __1)
    {
        if (__result) FontManager.CalibrateAddedCjkGlyph(__instance, __1);
    }

    private static void OnCharactersAdded(TMP_FontAsset __instance) => FontManager.CalibrateAddedCjkGlyphs(__instance);
}
