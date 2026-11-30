using System;
using System.Collections.Generic;

namespace JipperOverlayer.Overlayer.Scripting;

/// <summary>Main-thread display values. Each approved patch contributes independently; latest write wins.</summary>
internal static class PatchTagValues
{
    private static readonly Dictionary<object, Dictionary<string, (object Value, long Order)>> Owners = new();
    private static HashSet<string> _allowed = new(StringComparer.Ordinal);
    private static long _order;

    internal static void SetNames(IEnumerable<string> names)
    {
        var next = new HashSet<string>(names, StringComparer.Ordinal);
        foreach (var entry in Owners.Values)
            foreach (string old in _allowed)
                if (!next.Contains(old)) entry.Remove(old);
        _allowed = next;
    }

    internal static bool CanWrite(string name) => _allowed.Contains(name);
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
