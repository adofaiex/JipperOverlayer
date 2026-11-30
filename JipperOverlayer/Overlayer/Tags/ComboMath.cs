using System.Reflection;

namespace JipperOverlayer.Overlayer.Tags;

internal static class ComboMath
{
    private static readonly FieldInfo AutoPlayedFloor = typeof(scrFloor).GetField("shouldBeAutoPlayed",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    /// <summary>Count remaining floors that can advance the streak under the current auto-combo policy.</summary>
    internal static int GetRemainingComboFloors(int seqId)
    {
        bool includeAuto = Main.Settings?.EnableAutoCombo ?? true;
        if (!includeAuto && GameRefs.IsAuto) return 0;
        var floors = GameRefs.LevelMaker?.listFloors;
        if (floors == null || floors.Count == 0) return 0;
        int count = 0;
        foreach (var floor in floors)
        {
            if (floor == null || floor.seqID <= seqId || floor.seqID <= 0 || floor.midSpin) continue;
            // Older game versions expose only auto; the newer derived flag also covers
            // automatically played floor types. Never bind an optional game member directly.
            if (!includeAuto && (floor.auto || (AutoPlayedFloor != null && (bool)AutoPlayedFloor.GetValue(floor)))) continue;
            count++;
        }
        return count;
    }
}
