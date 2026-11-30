using System.Globalization;

namespace JipperOverlayer.Overlayer.Tags;

/// <summary>Build effect expressions with the same optional-argument positions as GameTags.</summary>
internal static class TagExpressionBuilder
{
    internal static string ColorRange(string tag, double min, double max, string from, string to, string ease, string atMax)
    {
        string expression = "ColorRange(" + tag + "," + Number(min) + "," + Number(max) + "," + from + "," + to;
        if (!string.IsNullOrEmpty(ease) || !string.IsNullOrEmpty(atMax)) expression += "," + ease;
        // The sixth argument is ease, the seventh maxLength, and the eighth atMaxHex.
        if (!string.IsNullOrEmpty(atMax)) expression += ",," + atMax;
        return expression + ")";
    }

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
