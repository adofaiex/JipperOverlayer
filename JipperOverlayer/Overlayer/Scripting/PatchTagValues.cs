using System;
using System.Collections.Generic;

namespace JipperOverlayer.Overlayer.Scripting;

/// <summary>Main-thread display values. Each approved patch contributes independently; latest write wins.</summary>
internal static class PatchTagValues
{
    private static readonly Dictionary<object, Dictionary<string, (object Value, long Order)>> Owners = new();
    private static HashSet<string> _allowed = new(StringComparer.Ordinal);
    private static long _order;

    internal static void SetNames(IEnumerable<string> names, bool pruneValues = true)
    {
        _allowed = new HashSet<string>(names, StringComparer.Ordinal);
        if (pruneValues) PruneHidden();
    }

    internal static void PruneHidden()
    {
        foreach (var entry in Owners.Values)
        {
            List<string> hidden = null;
            foreach (string name in entry.Keys)
                if (!_allowed.Contains(name)) (hidden ??= new()).Add(name);
            if (hidden != null) foreach (string name in hidden) entry.Remove(name);
        }
    }

    internal static string[] CaptureNames()
    {
        var names = new List<string>(_allowed.Count);
        foreach (string name in _allowed)
            if (GameScriptControl.IsKey(name)) names.Add(name);
        names.Sort(StringComparer.Ordinal);
        return names.ToArray();
    }

    internal static void Publish(object owner, Dictionary<string, object> staged)
    {
        if (staged == null) return;
        if (!Owners.TryGetValue(owner, out var values)) Owners[owner] = values = new(StringComparer.Ordinal);
        foreach (var pair in staged)
            if (_allowed.Contains(pair.Key)) values[pair.Key] = (pair.Value, ++_order);
    }

    internal static bool TryRead(string name, out object result)
    {
        result = null;
        if (!_allowed.Contains(name)) return false;
        long latest = 0;
        foreach (var owner in Owners.Values)
        {
            if (!owner.TryGetValue(name, out var item) || item.Order <= latest) continue;
            latest = item.Order;
            result = item.Value;
        }
        return latest != 0;
    }

    internal static void Clear(object owner) => Owners.Remove(owner);
    internal static void ClearAll() { Owners.Clear(); _order = 0; }
}
