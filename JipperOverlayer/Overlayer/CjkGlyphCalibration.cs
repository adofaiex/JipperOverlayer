using System.Runtime.CompilerServices;
using UnityEngine.TextCore;

namespace JipperOverlayer.Overlayer;

/// <summary>Applies a face's calibration once to each actual glyph, not each Unicode alias.</summary>
internal sealed class CjkGlyphCalibration(float factor)
{
    private static readonly object Scaled = new();
    private readonly ConditionalWeakTable<Glyph, object> _scaled = new();

    internal void Apply(Glyph glyph)
    {
        if (glyph == null || _scaled.TryGetValue(glyph, out _)) return;
        var m = glyph.metrics;
        // Keep the atlas rect, index and glyph scale; only change layout geometry.
        glyph.metrics = new GlyphMetrics(m.width * factor, m.height * factor,
            m.horizontalBearingX * factor, m.horizontalBearingY * factor, m.horizontalAdvance * factor);
        _scaled.Add(glyph, Scaled);
    }
}
