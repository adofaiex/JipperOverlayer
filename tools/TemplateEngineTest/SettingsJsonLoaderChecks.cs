using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

internal static class SettingsJsonLoaderChecks
{
    public sealed class Probe { public string Value { get; set; } }

    internal static void Run()
    {
        string dir = Path.Combine(Path.GetTempPath(), "opencode", "JipperOverlayer-SettingsJsonLoader-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "Settings.json");
            File.WriteAllText(path, "null");
            File.WriteAllText(path + ".bak", "{\"Value\":\"backup\"}");
            var warnings = new List<string>();
            var loaded = SettingsJsonLoader.Load(path,
                file => JsonConvert.DeserializeObject<Probe>(File.ReadAllText(file)),
                (file, error) => warnings.Add(Path.GetFileName(file) + ":" + error.Message));
            if (loaded?.Value != "backup") throw new InvalidOperationException("A JSON null primary must fall back to the valid backup.");
            if (warnings.Count != 1 || !warnings[0].StartsWith("Settings.json:The settings JSON root", StringComparison.Ordinal))
                throw new InvalidOperationException("A JSON null primary must be reported as invalid before backup recovery.");

            File.WriteAllText(path, "{");
            warnings.Clear();
            loaded = SettingsJsonLoader.Load(path,
                file => JsonConvert.DeserializeObject<Probe>(File.ReadAllText(file)),
                (file, error) => warnings.Add(Path.GetFileName(file) + ":" + error.GetType().Name));
            if (loaded?.Value != "backup" || warnings.Count != 1 || !warnings[0].StartsWith("Settings.json:Json", StringComparison.Ordinal))
                throw new InvalidOperationException("A malformed primary must fall back to the valid backup.");

            File.WriteAllText(path, "{\"Value\":\"primary\"}");
            warnings.Clear();
            loaded = SettingsJsonLoader.Load(path,
                file => JsonConvert.DeserializeObject<Probe>(File.ReadAllText(file)),
                (file, error) => warnings.Add(file));
            if (loaded?.Value != "primary" || warnings.Count != 0)
                throw new InvalidOperationException("A valid primary must take precedence over the backup.");

            File.Delete(path);
            loaded = SettingsJsonLoader.Load(path,
                file => JsonConvert.DeserializeObject<Probe>(File.ReadAllText(file)),
                (file, error) => warnings.Add(file));
            if (loaded?.Value != "backup" || warnings.Count != 0)
                throw new InvalidOperationException("A missing primary must recover from the valid backup without warnings.");

            string missing = Path.Combine(dir, "Missing.json");
            loaded = SettingsJsonLoader.Load(missing,
                file => JsonConvert.DeserializeObject<Probe>(File.ReadAllText(file)),
                (file, error) => warnings.Add(file));
            if (loaded != null || warnings.Count != 0)
                throw new InvalidOperationException("Missing primary and backup files must return null without warnings.");

            Console.WriteLine("Settings JSON fallback checks: 5 passed");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
