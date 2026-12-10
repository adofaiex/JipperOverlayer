using System;
using System.IO;
using JipperOverlayer;
using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.Tags;

var directory = Directory.CreateTempSubdirectory("jipper-attempt-");
Loader.ModPath = directory.FullName;
try
{
    var map = PlayCount.GetMapHash();
    PlayCount.Load();

    // Enable can attach just before the real Play callback. Only Play counts.
    var overlay = new Overlay();
    overlay.AttachToRun(0);
    Check(0, 0, "enable before Play");
    overlay.Show(0);
    Check(1, 1, "initial Play after enable");

    // Disable, including before the first note, must not undo the existing entry.
    overlay.Detach();
    PlayCount.Dispose();
    PlayCount.Load();
    Check(1, 1, "disable before advancing");
    overlay = new Overlay();
    overlay.AttachToRun(0, suppressNativeUI: true);
    Check(1, 1, "re-enable while paused on the same floor");

    // A genuine same-floor restart is not a duplicate of the synthetic attach.
    overlay.Show(0);
    Check(2, 2, "same-floor retry after re-enable");
    overlay.Show(7);
    Check(3, 3, "checkpoint retry");
    var checkpoint = overlay.StartProgress;

    // Unplayed level exit can still roll back the file entry it owns. Using a different
    // current pitch must not cause it to remove an entry from the wrong bucket.
    GameRefs.SongPitch = 1.5f;
    overlay.Hide();
    Check(3, 2, "unplayed exit rolls back only its own entry");
    Equal(0, PlayCount.GetData(map).GetAttempts(checkpoint, 1f), "roll back original pitch");
    Equal(2, PlayCount.GetData(map).GetAttempts(0.01f, 1f), "earlier starts remain");
    overlay.Hide();
    Check(3, 2, "repeated Hide is harmless");

    GameRefs.SongPitch = 1f;
    overlay = new Overlay();
    overlay.AttachToRun(0);
    overlay.Hide();
    Check(3, 2, "unplayed attach does not erase older starts");
    overlay.AutoOnceEnabled = true;
    overlay.Show(0);
    overlay.Hide();
    Check(4, 2, "auto start counts only for the session");

    overlay.AutoOnceEnabled = false;
    overlay.Show(0);
    overlay.CurrentProgress = 0.25f;
    overlay.Hide();
    Check(5, 3, "played exit retains the file entry");
    PlayCount.Dispose();
    PlayCount.Load();
    Check(5, 3, "plays.dat reload retains valid starts");

    overlay.Show(0);
    overlay.Detach();
    PlayCount.Dispose();
    PlayCount.Load();
    overlay = new Overlay();
    overlay.AttachToRun(0);
    overlay.Hide();
    Check(6, 3, "unplayed exit after re-enable rolls back the original entry");
    overlay.Show(0);
    overlay.Detach();
    overlay = new Overlay();
    overlay.AttachToRun(0);
    overlay.Hide();
    Check(7, 3, "unplayed exit after rebuilding rolls back the original entry");

    overlay.Show(0);
    overlay.Detach();
    GameRefs.WaitForStartCount++;
    overlay = new Overlay();
    overlay.AttachToRun(0);
    overlay.Hide();
    Check(8, 4, "a new run on the same floor does not inherit a previous entry");
    Console.WriteLine("Attempt accounting regression checks passed.");

    void Check(int session, int persisted, string label)
    {
        Equal(session, GameTags.SessionAttemptCount, label + ": session");
        Equal(persisted, PlayCount.GetData(map).GetAttempts(), label + ": persistent count");
    }
}
finally
{
    directory.Delete(recursive: true);
}

static void Equal(int expected, int actual, string label)
{
    if (expected != actual)
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}
