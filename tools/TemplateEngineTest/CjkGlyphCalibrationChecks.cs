using System;
using JipperOverlayer.Overlayer;
using UnityEngine.TextCore;

internal static class CjkGlyphCalibrationChecks
{
    internal static void Run()
    {
        var calibration = new CjkGlyphCalibration(1.5f);
        var raw = new GlyphMetrics(20f, 30f, -4f, 26f, 24f);
        var expected = new GlyphMetrics(30f, 45f, -6f, 39f, 36f);
        var baked = new Glyph(8, raw);
        var dynamic = new Glyph(9, raw);
        var alias = dynamic;
        var shared = new Glyph(9, raw);
        calibration.Apply(null);
        calibration.Apply(baked);
        calibration.Apply(dynamic);
        Check(baked, expected, "startup");
        Check(dynamic, expected, "dynamic");
        calibration.Apply(baked);
        calibration.Apply(alias);
        Check(baked, expected, "rescan");
        Check(dynamic, expected, "same glyph via alias");
        var rebuilt = new Glyph(9, raw);
        calibration.Apply(rebuilt);
        Check(rebuilt, expected, "new object with same index");
        Check(shared, raw, "original glyph");
        Console.WriteLine("CJK glyph calibration checks: 6 passed");
    }

    private static void Check(Glyph glyph, GlyphMetrics expected, string label)
    {
        if (glyph.metrics != expected) throw new Exception("CJK glyph calibration: " + label);
    }
}

namespace UnityEngine.TextCore
{
    internal record struct GlyphMetrics(float width, float height, float horizontalBearingX,
        float horizontalBearingY, float horizontalAdvance);
    internal sealed class Glyph(uint index, GlyphMetrics initialMetrics)
    {
        internal uint Index { get; } = index;
        internal GlyphMetrics metrics { get; set; } = initialMetrics;
    }
}
