using System;
using System.IO;
using JipperOverlayer;
using Newtonsoft.Json.Linq;

string dir = Path.Combine(Path.GetTempPath(), "JipperProfiles-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
int checks = 0;
try
{
    string path = Path.Combine(dir, "Profiles.json");
    JObject Data(string value) => JObject.Parse("{Settings:{Value:'" + value + "',CustomTexts:[{Template:'{Combo}'}]},Colors:{Progress:{List:[{Color:'FF00AA'}]}},Labels:{ProgressTemplate:'{Progress}'}}");
    void Check(bool condition, string name) { if (!condition) throw new Exception(name); checks++; }
    void Reject(Action action, string name) { bool rejected = false; try { action(); } catch { rejected = true; } Check(rejected, name); }
    var initial = Data("original");
    var store = new ConfigurationProfiles(path, initial, Loader.WriteAllTextAtomic);
    string original = store.ActiveId;
    Check(store.Profiles.Count == 1 && store.ActiveName == "Default", "Legacy configuration becomes the default profile");
    initial["Settings"]["Value"] = "mutated";
    Check(store.ActiveData["Settings"]["Value"].Value<string>() == "original", "Initial configuration is cloned");
    string other = store.Create("中文配置", Data("other"), Data("edited"));
    Check(store.Get(original)["Settings"]["Value"].Value<string>() == "edited", "Creating persists current unsaved changes");
    Check(store.ActiveId == original, "Creating does not change selection");
    store.Switch(other, Data("before-switch"));
    Check(store.Get(original)["Settings"]["Value"].Value<string>() == "before-switch", "Switch saves outgoing changes");
    var reopened = new ConfigurationProfiles(path, Data("ignored"), Loader.WriteAllTextAtomic);
    Check(reopened.ActiveId == other && reopened.ActiveName == "中文配置", "Restart restores selection and Unicode name");
    Check(JToken.DeepEquals(reopened.ActiveData, Data("other")), "Complete settings/colors/templates snapshot persists");
    var view = reopened.Profiles;
    Check(ReferenceEquals(view, reopened.Profiles), "Redrawing the list reuses names and IDs without cloning profile data");
    var writable = (System.Collections.Generic.IList<(string Id, string Name)>)view;
    Reject(() => writable[0] = (original, "corrupt"), "Profile list is read-only");
    Check(reopened.Profiles[0].Name == "Default" && reopened.Get(original)["Colors"] is JObject, "Public views cannot mutate stored data");
    var returned = reopened.Get(other);
    returned.RemoveAll();
    Check(reopened.Get(other).Count == 3, "Returned snapshots are isolated");
    reopened.Rename(other, "  renamed  ", Data("new"));
    Check(view[1].Name != "renamed" && reopened.Profiles[1].Name == "renamed", "Committed edits publish a new list without changing the prior view");
    Check(reopened.ActiveName == "renamed", "Rename trims names and saves current changes");
    Reject(() => reopened.Create("DEFAULT", Data("x"), Data("x")), "Duplicate names are rejected case-insensitively");
    Reject(() => reopened.Rename(other, " ", Data("x")), "Empty name rejected");
    Reject(() => reopened.Rename(other, new string('x', 65), Data("x")), "Long name rejected");
    Reject(() => reopened.Rename(other, "a\nb", Data("x")), "Control characters rejected");
    Reject(() => reopened.Switch("missing", Data("x")), "Missing profile rejected");
    Reject(() => reopened.Delete(other, Data("x")), "Active profile cannot be deleted");
    Check(reopened.ActiveName == "renamed" && reopened.Profiles.Count == 2, "Rejected operations leave state unchanged");
    reopened.Delete(original, Data("still-active"));
    Check(reopened.Profiles.Count == 1 && reopened.ActiveId == other, "Inactive deletion preserves selection");
    var failedWriter = new ConfigurationProfiles(path, Data("unused"), (_, _, _) => throw new IOException("simulated full disk"));
    Reject(() => failedWriter.SaveCurrent(Data("lost")), "Write failure surfaces");
    Check(JToken.DeepEquals(failedWriter.ActiveData, reopened.ActiveData), "Write failure preserves snapshot");
    Reject(() => failedWriter.Create("not-written", Data("x"), Data("x")), "Creation write failure surfaces");
    Check(failedWriter.Profiles.Count == 1, "Failed creation does not change catalog");
    string failurePath = Path.Combine(dir, "failure-switch.json");
    var beforeFailure = new ConfigurationProfiles(failurePath, Data("outgoing"), Loader.WriteAllTextAtomic);
    string failedTarget = beforeFailure.Create("target", Data("target"), Data("outgoing"));
    var failedSwitch = new ConfigurationProfiles(failurePath, Data("unused"), (_, _, _) => throw new IOException("simulated full disk"));
    string unchangedId = failedSwitch.ActiveId;
    Reject(() => failedSwitch.Switch(failedTarget, Data("unsaved")), "Switch write failure surfaces");
    Check(failedSwitch.ActiveId == unchangedId && failedSwitch.ActiveData["Settings"]["Value"].Value<string>() == "outgoing", "Failed switch does not select target or replace outgoing snapshot");
    Check(new ConfigurationProfiles(failurePath, Data("unused"), Loader.WriteAllTextAtomic).ActiveId == unchangedId, "Failed switch leaves disk selection unchanged");
    string previousCatalog = File.ReadAllText(failurePath);
    string running = "outgoing";
    bool oldSelectionDuringApply = false;
    Reject(() => beforeFailure.Switch(failedTarget, Data("unsaved"), () =>
    {
        running = "partially applied target";
        oldSelectionDuringApply = File.ReadAllText(failurePath) == previousCatalog;
        throw new InvalidOperationException("simulated renderer failure");
    }, () => running = "outgoing"), "Application failure surfaces");
    Check(oldSelectionDuringApply, "Disk still selects the old profile during application");
    Check(running == "outgoing" && beforeFailure.ActiveId == unchangedId && File.ReadAllText(failurePath) == previousCatalog,
        "Application failure restores the running profile without rewriting the catalog");
    bool appliedBeforeWriteFailure = false;
    Reject(() => failedSwitch.Switch(failedTarget, Data("unsaved"), () => running = "target", () =>
    {
        appliedBeforeWriteFailure = running == "target";
        running = "outgoing";
    }), "Write failure after application surfaces");
    Check(appliedBeforeWriteFailure, "Runtime applied the target before the failing write");
    Check(running == "outgoing" && failedSwitch.ActiveId == unchangedId && File.ReadAllText(failurePath) == previousCatalog,
        "Write failure restores the runtime and preserves the disk selection");
    if (OperatingSystem.IsWindows())
    {
        FileStream dbLock = null;
        try
        {
            Reject(() => beforeFailure.Switch(failedTarget, Data("unsaved"), () =>
            {
                dbLock = File.Open(failurePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                running = "target";
            }, () => running = "outgoing"), "A locked catalog fails the switch after application");
        }
        finally { dbLock?.Dispose(); }
        Check(dbLock != null && running == "outgoing" && beforeFailure.ActiveId == unchangedId
            && new ConfigurationProfiles(failurePath, Data("unused"), Loader.WriteAllTextAtomic).ActiveId == unchangedId,
            "A locked catalog preserves the old selection in the runtime and on restart");
    }
    beforeFailure.Switch(failedTarget, Data("unsaved"), () => running = "target",
        () => throw new Exception("A successful switch must not roll back"));
    Check(running == "target" && new ConfigurationProfiles(failurePath, Data("unused"), Loader.WriteAllTextAtomic).ActiveId == failedTarget
        && (string)beforeFailure.Get(unchangedId)["Settings"]["Value"] == "unsaved",
        "Successful application commits the target and outgoing edits");
    reopened.SaveCurrent(Data("latest"));
    string goodPrimary = File.ReadAllText(path);
    string goodBackup = File.ReadAllText(path + ".bak");
    File.WriteAllText(path, "{broken");
    var backup = new ConfigurationProfiles(path, Data("unused"), Loader.WriteAllTextAtomic);
    Check(backup.ActiveData["Settings"]["Value"].Value<string>() == "still-active", "Malformed primary recovers backup");
    File.WriteAllText(path, "null");
    Check(new ConfigurationProfiles(path, Data("unused"), Loader.WriteAllTextAtomic).ActiveId == other, "Null root recovers backup");
    var badSelection = JObject.Parse(goodPrimary);
    badSelection["ActiveId"] = "missing";
    File.WriteAllText(path, badSelection.ToString());
    Check(new ConfigurationProfiles(path, Data("unused"), Loader.WriteAllTextAtomic).ActiveId == other, "Invalid selection recovers backup");
    var semantic = JObject.Parse(goodPrimary);
    semantic["Profiles"][0]["Data"]["Settings"]["Value"] = "invalid";
    File.WriteAllText(path, semantic.ToString());
    var validated = new ConfigurationProfiles(path, Data("unused"), Loader.WriteAllTextAtomic,
        data => { if (data["Settings"]["Value"].Value<string>() == "invalid") throw new InvalidDataException("semantic error"); });
    Check(validated.ActiveData["Settings"]["Value"].Value<string>() == "still-active", "Semantic decode failure recovers backup");
    // Both failed and successful repair writes must keep the only readable catalog.
    // FileShare.None prevents rename/replace on Windows (the filesystem used by CI).
    if (OperatingSystem.IsWindows())
    {
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Reject(() => validated.SaveCurrent(Data("locked")), "Locked primary rejects repair");
        Check(File.ReadAllText(path + ".bak") == goodBackup, "Failed repair keeps the exact good backup");
        Check(validated.ActiveData["Settings"]["Value"].Value<string>() == "still-active", "Failed repair keeps the recovered data");
    }
    validated.SaveCurrent(Data("repaired"));
    string repaired = File.ReadAllText(path);
    Check(File.ReadAllText(path + ".bak") == goodBackup, "First successful repair does not back up a broken primary");
    validated.SaveCurrent(Data("following-save"));
    Check(File.ReadAllText(path + ".bak") == repaired, "Next save rotates the repaired primary normally");
    File.Delete(path);
    var missingPrimary = new ConfigurationProfiles(path, Data("unused"), Loader.WriteAllTextAtomic);
    missingPrimary.SaveCurrent(Data("restored-missing"));
    Check(File.ReadAllText(path + ".bak") == repaired, "Creating a missing primary preserves the recovery copy");
    // Exercise the non-File.Replace path even on filesystems that implement File.Replace.
    string movePath = Path.Combine(dir, "portable.json");
    string temp = movePath + ".tmp";
    foreach (bool preserving in new[] { false, true })
    {
        string destinationBackup = preserving ? null : movePath + ".bak";
        File.WriteAllText(movePath, "old primary");
        File.WriteAllText(movePath + ".bak", "old backup");
        Reject(() => Loader.ReplaceByMove(temp, movePath, destinationBackup), "Missing staged file fails the portable install");
        Check(File.ReadAllText(movePath) == "old primary" && File.ReadAllText(movePath + ".bak") == "old backup",
            "Portable fallback restores both files on install failure");
        File.WriteAllText(temp, "new primary");
        Loader.ReplaceByMove(temp, movePath, destinationBackup);
        Check(File.ReadAllText(movePath) == "new primary" && File.ReadAllText(movePath + ".bak") == (preserving ? "old backup" : "old primary"),
            "Portable fallback preserves or rotates the backup as requested");
    }
    File.WriteAllText(path + ".bak", "{broken");
    File.WriteAllText(path, "{broken");
    Reject(() => new ConfigurationProfiles(path, Data("unused"), Loader.WriteAllTextAtomic), "Both corrupt files do not reset silently");
    Check(File.ReadAllText(path) == "{broken", "Corrupt catalog is preserved for recovery");
    string boundedPath = Path.Combine(dir, "bounded.json");
    var bounded = new ConfigurationProfiles(boundedPath, Data("x"), Loader.WriteAllTextAtomic);
    for (int i = 1; i < 32; i++) bounded.Create("Profile " + i, Data("x"), Data("x"));
    Reject(() => bounded.Create("33rd", Data("x"), Data("x")), "Profile count bounded at 32");
    Check(bounded.Profiles.Count == 32, "Count rejection keeps all existing profiles");
    string traversalPath = Path.Combine(dir, "names.json");
    var names = new ConfigurationProfiles(traversalPath, Data("x"), Loader.WriteAllTextAtomic);
    names.Create("../../not-a-path", Data("x"), Data("x"));
    Check(names.Profiles.Count == 2 && File.Exists(traversalPath), "Names are data, never filesystem paths");
    const string literal = "2026-12-09T08:30:45.1234000+03:30";
    var dated = Data("date");
    dated["Labels"]["ProgressTemplate"] = literal;
    dated["Settings"]["CustomTexts"][0]["Template"] = literal;
    string datePath = Path.Combine(dir, "text.json");
    var texts = new ConfigurationProfiles(datePath, dated, Loader.WriteAllTextAtomic);
    string datedId = texts.Create("literal", dated, dated);
    texts.SaveCurrent(Data("other"));
    File.WriteAllText(datePath, "{broken");
    texts = new ConfigurationProfiles(datePath, Data("unused"), Loader.WriteAllTextAtomic);
    texts.Rename(texts.ActiveId, "renamed", Data("other"));
    texts.Switch(datedId, Data("other"));
    texts = new ConfigurationProfiles(datePath, Data("unused"), Loader.WriteAllTextAtomic);
    foreach (var token in new[] { texts.ActiveData["Labels"]["ProgressTemplate"], texts.ActiveData["Settings"]["CustomTexts"][0]["Template"] })
        Check(token.Type == JTokenType.String && (string)token == literal, "Recovery, editing and restart preserve literal template text");
    Console.WriteLine($"Configuration profile checks: {checks} passed.");
}
finally { Directory.Delete(dir, recursive: true); }
