using System;

namespace JipperOverlayer.Overlayer.Animation;

/// <summary>Orthogonal route shared by the canvas painter and wire hit test.</summary>
internal readonly struct TextAnimationWire(float ax, float ay, float bx, float by, float clearance, bool toPort)
{
    private const float Lead = 21f;
    private bool IsBackward => toPort && bx - ax < Lead * 2f;
    private float Mid => (ax + bx) * 0.5f;
    internal int SegmentCount => !toPort ? 2 : IsBackward ? 5 : 3;

    internal (float X, float Y) Point(int index)
    {
        if (index == 0) return (ax, ay);
        if (index == SegmentCount) return (bx, by);
        if (!toPort) return (bx, ay);
        if (!IsBackward) return (Mid, index == 1 ? ay : by);
        float lane = Math.Max(ay, by) + clearance;
        return index switch
        {
            1 => (ax + Lead, ay),
            2 => (ax + Lead, lane),
            3 => (bx - Lead, lane),
            _ => (bx - Lead, by),
        };
    }

    internal bool Hits(float x, float y, float radius)
    {
        var a = Point(0);
        for (int i = 1; i <= SegmentCount; i++)
        {
            var b = Point(i);
            float dx = x - Math.Max(Math.Min(a.X, b.X), Math.Min(x, Math.Max(a.X, b.X)));
            float dy = y - Math.Max(Math.Min(a.Y, b.Y), Math.Min(y, Math.Max(a.Y, b.Y)));
            if (dx * dx + dy * dy <= radius * radius) return true;
            a = b;
        }
        return false;
    }
}
