using System;
using System.Collections.Generic;

namespace JipperOverlayer.Overlayer.Scripting;

/// <summary>A locally configured, opt-in patch. Target is a case-sensitive CLR method signature.</summary>
public sealed class GameScriptPatch
{
    public string Id = "";
    public bool Enabled = true;
    public bool Paused;
    public string Target = "", Prefix = "", Postfix = "";
    public List<GameScriptControl> Controls = new();

    internal GameScriptPatch Copy() => new()
    {
        Id = Id, Enabled = Enabled, Paused = Paused, Target = Target ?? "", Prefix = Prefix ?? "", Postfix = Postfix ?? "",
        Controls = Controls?.ConvertAll(c => c?.Copy()) ?? new(),
    };
}

public enum GameScriptControlKind { Toggle, Text, Slider }

public sealed class GameScriptControl
{
    internal const int MaxCount = 16;
    public GameScriptControlKind Kind;
    public string Key = "", Label = "", Text = "";
    public bool Toggle;
    public float Number, Minimum, Maximum = 100f;

    internal GameScriptControl Copy() => (GameScriptControl)MemberwiseClone();
    internal static bool IsKey(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length > 64) return false;
        foreach (char c in key)
            if (!(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_')) return false;
        return true;
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    internal bool SameDefinition(GameScriptControl other) => other != null && Key == other.Key && Label == other.Label
        && Kind == other.Kind && (Kind != GameScriptControlKind.Slider || (Minimum == other.Minimum && Maximum == other.Maximum));
    internal bool SameValue(GameScriptControl other) => Kind switch
    {
        GameScriptControlKind.Toggle => Toggle == other.Toggle,
        GameScriptControlKind.Text => Text == other.Text,
        GameScriptControlKind.Slider => Number == other.Number,
        _ => false,
    };

    internal static Dictionary<string, object> ReadValues(IReadOnlyList<GameScriptControl> controls)
    {
        if (controls?.Count > MaxCount) throw new ArgumentException("Maximum 16 controls per patch.");
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        if (controls == null) return values;
        foreach (var c in controls)
        {
            if (c == null || !IsKey(c.Key) || values.ContainsKey(c.Key) || c.Label?.Length > 128)
                throw new ArgumentException("Invalid or duplicate control key/label (use 1–64 letters, digits or underscores for the key).");
            object value = c.Kind switch
            {
                GameScriptControlKind.Toggle => c.Toggle,
                GameScriptControlKind.Text when (c.Text?.Length ?? 0) <= 512 => c.Text ?? "",
                GameScriptControlKind.Slider when Finite(c.Minimum) && Finite(c.Maximum) && Finite(c.Maximum - c.Minimum)
                    && c.Minimum < c.Maximum && c.Number >= c.Minimum && c.Number <= c.Maximum => (double)c.Number,
                _ => throw new ArgumentException("Invalid control value or range: " + c.Key),
            };
            values.Add(c.Key, value);
        }
        return values;
    }
}
