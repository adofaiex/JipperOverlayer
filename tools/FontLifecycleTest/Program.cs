using System;
using System.IO;
using System.Linq;
using JipperOverlayer.Overlayer;
using TMPro;
using UnityEngine;
using UObj = UnityEngine.Object;

internal static class Program
{
    private static int _checks;
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
        _checks++;
    }

    private static void Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "opencode", "JipperFontLifecycle-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "CustomFonts"));
        Loader.ModPath = root;
        try
        {
            var shared = new TMP_FontAsset { name = "Shared CJK" };
            var borrowed = new TMP_FontAsset { name = "Borrowed game TMP" };
            RDConstants.data.chineseFontTMPro = shared;
            RDString.fontData.fontTMP = borrowed;
            Directory.CreateDirectory(Path.Combine(root, "assets"));
            File.WriteAllText(Path.Combine(root, "assets", "MAPLESTORY_OTF_BOLD.OTF"), "boundary font");
            AssetLoader.Load();
            var defaultAsset = AssetLoader.FontAsset;
            var defaultSource = AssetLoader.SourceFont;
            var gameFont = new Font("GameFont");
            File.WriteAllText(Path.Combine(root, "CustomFonts", "Example.ttf"), "boundary font");

            FontManager.ScanFonts();
            var first = FontManager.FontList.Where(e => e.font != defaultAsset && e.Owned).Select(e => e.font).ToArray();
            var firstClone = defaultAsset.fallbackFontAssetTable[0];
            var firstSource = UObj.All.OfType<Font>().Single(f => f.name == "Example");
            Check(!FontManager.FontList.Any(e => e.sourceFontName == defaultSource.name), "The embedded source Font must not be imported again as a game font.");
            Check(!ReferenceEquals(firstClone, shared), "CJK fallback must be a private clone.");
            Check(firstClone.atlasTextures[0] != shared.atlasTextures[0] && firstClone.material != shared.material,
                "CJK clone must own its material and atlas.");

            // Do not flush: this models repeated scans before Unity's end-of-frame destruction.
            FontManager.ScanFonts();
            FontManager.ScanFonts();
            Check(!FontManager.FontList.Any(e => e.sourceFontName == "Example" && !e.name.StartsWith("Custom: ", StringComparison.Ordinal)),
                "Deferred custom Font destruction must not re-import retired source Fonts as game fonts.");
            Check(first.All(f => f.DestroyCalls == 1 && f.material.DestroyCalls == 1 && f.atlasTextures.All(t => t.DestroyCalls == 1)),
                "Rescan must release every owned TMP asset, material and atlas exactly once.");
            Check(firstSource.DestroyCalls == 1, "Rescan must release the old custom source Font.");
            Check(ReferenceEquals(defaultAsset.fallbackFontAssetTable[0], firstClone) && !firstClone.PendingDestroy &&
                  !firstClone.material.PendingDestroy && firstClone.atlasTextures.All(t => !t.PendingDestroy),
                "Rescan must keep the CJK fallback and its render resources alive for existing text meshes.");
            Check(!shared.PendingDestroy && !shared.material.PendingDestroy && !shared.atlasTextures[0].PendingDestroy && !borrowed.PendingDestroy && !gameFont.PendingDestroy,
                "Rescan must preserve all borrowed game assets.");

            FontManager.Unload();
            Check(FontManager.FontList == null && FontManager.FontNames == null, "Unload must clear published font state.");
            Check(ReferenceEquals(defaultAsset.fallbackFontAssetTable[0], shared), "Unload must restore shared fallback before clone destruction.");
            Check(firstClone.DestroyCalls == 1 && firstClone.material.DestroyCalls == 1 && firstClone.atlasTextures.All(t => t.DestroyCalls == 1),
                "Unload must release the retained CJK fallback and all its owned render resources exactly once.");
            Check(!defaultAsset.PendingDestroy && !borrowed.PendingDestroy, "FontManager must not destroy AssetLoader's default or borrowed TMP assets.");
            int destroyed = UObj.All.Sum(o => o.DestroyCalls);
            FontManager.Unload();
            Check(destroyed == UObj.All.Sum(o => o.DestroyCalls), "Unload must be idempotent.");
            AssetLoader.Unload();
            Check(defaultAsset.DestroyCalls == 1 && defaultAsset.material.DestroyCalls == 1 && defaultAsset.atlasTextures.All(t => t.DestroyCalls == 1) && defaultSource.DestroyCalls == 1,
                "AssetLoader must release its owned default TMP resources and source Font.");
            destroyed = UObj.All.Sum(o => o.DestroyCalls);
            AssetLoader.Unload();
            Check(destroyed == UObj.All.Sum(o => o.DestroyCalls), "AssetLoader unload must be idempotent.");

            UObj.FlushDestroy();
            var sharedFallbackTable = shared.fallbackFontAssetTable;
            var originalSharedFallbacks = sharedFallbackTable.ToArray();
            TMP_FontAsset.FailCreation = true;
            AssetLoader.Load();
            FontManager.ScanFonts();
            var failedSource = UObj.All.OfType<Font>().Last();
            Check(failedSource.PendingDestroy, "Failed custom TMP creation must release its source Font.");
            Check(ReferenceEquals(AssetLoader.FontAsset, shared), "Failed embedded TMP creation must fall back to the shared font.");
            Check(!FontManager.FontList[0].Owned, "A borrowed default fallback must not be marked owned.");
            FontManager.BakeOverlayGlyphs();
            Check(shared.BakeCalls == 0 && borrowed.BakeCalls == 0, "Glyph baking must not mutate borrowed fonts, including the default fallback.");
            FontManager.Unload();
            AssetLoader.Unload();
            Check(!shared.PendingDestroy && !borrowed.PendingDestroy, "Failed-load cleanup must preserve borrowed fonts.");
            Check(ReferenceEquals(shared.fallbackFontAssetTable, sharedFallbackTable) && sharedFallbackTable.SequenceEqual(originalSharedFallbacks),
                "Borrowing the default CJK font must preserve its fallback table and entries.");
            Console.WriteLine($"Font lifecycle production checks: {_checks} passed (Unity/TMP boundary stubs, deferred Destroy).");
        }
        finally
        {
            FontManager.Unload();
            AssetLoader.Unload();
            Directory.Delete(root, recursive: true);
        }
    }
}
