using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace JipperOverlayer;

/// <summary>One atomic catalog owns both selection and snapshots; names never become paths.</summary>
internal sealed class ConfigurationProfiles
{
    private sealed class Profile
    {
        public string Id;
        public string Name;
        public JObject Data;
    }

    private sealed class Catalog
    {
        public int Version = 1;
        public string ActiveId;
        public List<Profile> Profiles = new();
    }

    private Catalog _catalog;
    private readonly string _path;
    private readonly Action<string, string, bool> _write;
    private readonly Action<JObject> _validateData;
    private bool _preserveBackup;
    private IReadOnlyList<(string Id, string Name)> _profileNames;
    internal IReadOnlyList<(string Id, string Name)> Profiles =>
        _profileNames ??= Array.AsReadOnly(_catalog.Profiles.Select(p => (p.Id, p.Name)).ToArray());
    internal string ActiveId => _catalog.ActiveId;
    internal string ActiveName => _catalog.Profiles.Single(p => p.Id == ActiveId).Name;
    internal JObject ActiveData => (JObject)_catalog.Profiles.Single(p => p.Id == ActiveId).Data.DeepClone();

    internal ConfigurationProfiles(string path, JObject initial, Action<string, string, bool> write, Action<JObject> validateData = null)
    {
        _path = path;
        _write = write;
        _validateData = validateData;
        Exception last = null;
        foreach (string file in new[] { path, path + ".bak" })
        {
            if (!File.Exists(file)) continue;
            try
            {
                if (new FileInfo(file).Length > 16777216) throw new InvalidDataException("Configuration profile catalog exceeds 16 MiB.");
                var catalog = JsonConvert.DeserializeObject<Catalog>(File.ReadAllText(file),
                    new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
                Validate(catalog);
                _catalog = catalog;
                _preserveBackup = file != path;
                return;
            }
            catch (Exception e) { last = e; }
        }
        // Do not silently replace an unreadable catalog with a new one.
        if (last != null) throw new InvalidDataException("Cannot load configuration profiles or their backup.", last);
        string id = Guid.NewGuid().ToString("N");
        _catalog = new Catalog { ActiveId = id, Profiles = new() { new Profile { Id = id, Name = "Default", Data = (JObject)initial.DeepClone() } } };
        Validate(_catalog);
    }

    internal JObject Get(string id) => (JObject)Find(_catalog, id).Data.DeepClone();
    internal void SaveCurrent(JObject data) => Commit(c => Find(c, c.ActiveId).Data = (JObject)data.DeepClone());
    internal void Switch(string id, JObject current, Action apply = null, Action restore = null) => Commit(c =>
    {
        Find(c, c.ActiveId).Data = (JObject)current.DeepClone();
        Find(c, id);
        c.ActiveId = id;
    }, apply, restore);
    internal string Create(string name, JObject data, JObject current)
    {
        string id = Guid.NewGuid().ToString("N");
        Commit(c =>
        {
            Find(c, c.ActiveId).Data = (JObject)current.DeepClone();
            c.Profiles.Add(new Profile { Id = id, Name = name?.Trim(), Data = (JObject)data.DeepClone() });
        });
        return id;
    }
    internal void Rename(string id, string name, JObject current) => Commit(c =>
    {
        Find(c, c.ActiveId).Data = (JObject)current.DeepClone();
        Find(c, id).Name = name?.Trim();
    });
    internal void Delete(string id, JObject current) => Commit(c =>
    {
        if (id == c.ActiveId) throw new InvalidOperationException("Switch to another profile before deleting the active profile.");
        Find(c, c.ActiveId).Data = (JObject)current.DeepClone();
        c.Profiles.Remove(Find(c, id));
    });

    private void Commit(Action<Catalog> edit, Action apply = null, Action restore = null)
    {
        var next = new Catalog { Version = _catalog.Version, ActiveId = ActiveId, Profiles = _catalog.Profiles.Select(Clone).ToList() };
        edit(next);
        Validate(next);
        string json = JsonConvert.SerializeObject(next, Formatting.Indented);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > 16777216) throw new InvalidDataException("Configuration profile catalog exceeds 16 MiB.");
        try
        {
            apply?.Invoke();
            _write(_path, json, _preserveBackup);
        }
        catch (Exception failure)
        {
            try { restore?.Invoke(); }
            catch (Exception rollback)
            {
                throw new AggregateException("Profile switch failed and the previous overlay could not be restored.", failure, rollback);
            }
            throw;
        }
        _catalog = next; // A failed write must not change the in-memory selection or snapshots.
        _preserveBackup = false;
        _profileNames = null;
    }
    private static Profile Find(Catalog catalog, string id) => catalog.Profiles.FirstOrDefault(p => p.Id == id)
        ?? throw new ArgumentException("Configuration profile does not exist.");
    private static Profile Clone(Profile p) => new() { Id = p.Id, Name = p.Name, Data = (JObject)p.Data.DeepClone() };
    private void Validate(Catalog catalog)
    {
        if (catalog == null || catalog.Version != 1 || catalog.Profiles == null || catalog.Profiles.Count < 1 || catalog.Profiles.Count > 32)
            throw new InvalidDataException("Invalid configuration profile catalog (limit: 32).");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in catalog.Profiles)
        {
            if (p == null || string.IsNullOrWhiteSpace(p.Id) || !ids.Add(p.Id) || string.IsNullOrWhiteSpace(p.Name)
                || p.Name != p.Name.Trim() || p.Name.Length > 64 || p.Name.Any(char.IsControl) || !names.Add(p.Name)
                || p.Data == null || p.Data["Settings"] is not JObject || p.Data["Colors"] is not JObject || p.Data["Labels"] is not JObject)
                throw new InvalidDataException("Invalid profile: use a unique name of 1–64 characters and complete configuration data.");
            _validateData?.Invoke((JObject)p.Data.DeepClone());
        }
        if (!ids.Contains(catalog.ActiveId ?? "")) throw new InvalidDataException("Active configuration profile is missing.");
    }
}
