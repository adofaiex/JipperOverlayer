using System;
using System.Collections.Generic;

// Only the game/Unity boundary and the visual ShowCore/HideCore steps are simulated.
// The overlay's public/internal entry points, accounting, and Plays.dat I/O are production code.
namespace JipperOverlayer
{
    internal static class Loader
    {
        internal static string ModPath;
        internal static void Warning(string message) => throw new InvalidOperationException(message);
    }
}

namespace JipperOverlayer.Overlayer
{
    public partial class Overlay
    {
        public PlayCount.Hash LastHash;
        public float StartProgress, CurrentProgress, LastMultiplier;
        public bool AutoOnceEnabled;

        private void ShowCore(int floor, bool suppressNativeUI, bool newAttempt)
        {
            LastHash = PlayCount.GetMapHash();
            CurrentProgress = StartProgress = (floor + 1) / 100f;
            LastMultiplier = GameRefs.SongPitch;
            StartAttemptAccounting(newAttempt);
        }

        private void HideCore(bool cancelUnplayedAttempt)
            => FinishAttemptAccounting(cancelUnplayedAttempt, CurrentProgress);

        internal void Detach() => HideCore(cancelUnplayedAttempt: false);
    }

    internal static class GameRefs
    {
        internal static float SongPitch = 1f;
        internal static object ControllerInstance = new();
        internal static object FirstFloor = new();
        internal static int? WaitForStartCount = 1;
        internal static ADOFAI.scrLevelMaker LevelMaker => null;
    }
}

namespace JipperOverlayer.Overlayer.Tags
{
    internal static class GameTags
    {
        internal static int SessionAttemptCount;
    }
}

namespace ADOFAI
{
    internal static class ADOBase
    {
        internal static bool isOfficialLevel => true;
        internal static string currentLevel => "attempt-test";
        internal static CustomLevel customLevel => null;
    }

    internal sealed class scrLevelMaker
    {
        internal bool isOldLevel => false;
        internal string leveldata => null;
        internal float[] floorAngles => null;
    }

    internal sealed class CustomLevel
    {
        internal List<LevelEvent> events => null;
    }

    internal sealed class LevelEvent
    {
        internal int floor => 0;
        internal LevelEventType eventType => default;
        internal object this[string key] => null;
    }

    internal enum LevelEventType { SetSpeed, Twirl, Hold, MultiPlanet, Pause, AutoPlayTiles, ScaleMargin, Multitap, KillPlayer }
    internal enum SpeedType { Bpm }
    internal enum PlanetCount { Two }
}
