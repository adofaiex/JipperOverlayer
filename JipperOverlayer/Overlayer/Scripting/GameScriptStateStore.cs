using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace JipperOverlayer.Overlayer.Scripting;

internal delegate string ApplyGameScripts(bool enabled, IEnumerable<GameScriptPatch> definitions, out bool applied);

/// <summary>Approved code and its runtime controls are separate from editable drafts.</summary>
internal sealed class GameScriptStateStore(string path, Action<string, string> writeAtomic, ApplyGameScripts applyScripts = null)
{
    private const int MaxEntries = 32;
    private const long MaxStateBytes = 4 * 1024 * 1024;

    private sealed class SavedState
    {
        public int Version = 2;
        public bool Enabled;
        public List<GameScriptPatch> Applied = new();
        public string[] TagNames;
    }

    private SavedState _state = new();
    private string ApplyScripts(SavedState state, out bool applied) => applyScripts != null
        ? applyScripts(true, state.Applied, out applied)
        : GameScriptPatches.Apply(true, state.Applied, out applied, state.TagNames);
    internal IReadOnlyList<GameScriptPatch> Approved => _state.Applied;

    internal bool AttachDrafts(IEnumerable<GameScriptPatch> drafts)
    {
        AssociateDrafts(drafts, _state.Applied);
        return !SameDrafts(drafts, _state.Applied);
    }

    internal string Restore(IEnumerable<GameScriptPatch> drafts, out bool enabled, out bool dirty)
    {
        enabled = dirty = false;
        _state = new SavedState();
        GameScriptPatches.Clear();
        try
        {
            SavedState saved;
            try
            {
                var file = new FileInfo(path);
                if (file.Length > MaxStateBytes) return "Game patch state is too large; no patches restored.";
                using var reader = new StreamReader(file.OpenRead());
                saved = JsonConvert.DeserializeObject<SavedState>(reader.ReadToEnd());
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            if (saved == null || saved.Version is not (1 or 2) || saved.Applied == null || saved.Applied.Count > MaxEntries)
                return "Invalid game patch state; no patches restored.";
            if (saved.TagNames != null && Array.Exists(saved.TagNames, name => !GameScriptControl.IsKey(name)))
                return "Invalid approved game patch tag names; no patches restored.";
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var patch in saved.Applied)
            {
                if (patch?.Enabled != true) return "Invalid applied game patch snapshot; no patches restored.";
                if (saved.Version == 1)
                {
                    patch.Id = LegacyId(patch.Target);
                    patch.Paused = false;
                    patch.Controls = new();
                }
                if (!Guid.TryParseExact(patch.Id, "N", out _) || !ids.Add(patch.Id))
                    return "Invalid or duplicate patch ID; no patches restored.";
                patch.Controls ??= new();
                if (patch.Controls.Count > GameScriptControl.MaxCount || patch.Controls.Exists(control => control == null))
                    return "Invalid applied game patch controls; no patches restored.";
            }
            saved.Version = 2;
            if (!saved.Enabled)
            {
                // Keep previously approved code inspectable after a failed startup restore,
                // but never retry it automatically. The user can explicitly apply it again.
                _state = saved;
                AssociateDrafts(drafts, saved.Applied);
                dirty = !SameDrafts(drafts, saved.Applied);
                return saved.Applied.Count == 0
                    ? null
                    : "Approved game patches are saved but disabled; Apply patches to retry them.";
            }
            bool migrateTagNames = saved.TagNames == null;
            saved.TagNames ??= PatchTagValues.CaptureNames();
            string status = ApplyScripts(saved, out bool applied);
            if (applied)
            {
                _state = saved;
                AssociateDrafts(drafts, saved.Applied);
                enabled = true;
                dirty = !SameDrafts(drafts, saved.Applied);
                string restored = "Restored: " + status;
                return migrateTagNames ? PersistAfterRuntime(saved, restored) : restored;
            }
            // Restore begins by clearing this owner's hooks. Keep the approved code visible,
            // but disable startup retries until the user explicitly applies it again.
            enabled = false;
            saved.Enabled = false;
            _state = saved;
            AssociateDrafts(drafts, saved.Applied);
            dirty = !SameDrafts(drafts, saved.Applied);
            status = PersistAfterRuntime(saved, "Could not restore approved game patches: " + status);
            return status;
        }
        catch (Exception e)
        {
            GameScriptPatches.Clear();
            return "Could not read game patch state; no patches restored (" + e.GetType().Name + ").";
        }
    }

    internal string Apply(bool enabled, IEnumerable<GameScriptPatch> drafts, out bool dirty)
    {
        dirty = false;
        if (!enabled)
        {
            GameScriptPatches.Clear();
            _state = new SavedState();
            return PersistAfterRuntime(_state, "JavaScript game patches disabled.");
        }

        var saved = new SavedState { Enabled = true, TagNames = PatchTagValues.CaptureNames() };
        AssociateDrafts(drafts, _state.Applied);
        if (drafts != null) foreach (var patch in drafts)
        {
            if (patch?.Enabled != true) continue;
            if (saved.Applied.Count >= MaxEntries)
            {
                dirty = true;
                return "Not applied (previous patches unchanged): maximum 32 active patches.";
            }
            if (!Guid.TryParseExact(patch.Id, "N", out _)) patch.Id = NewId();
            var copy = patch.Copy();
            var prior = _state.Applied.Find(p => p.Id == copy.Id);
            copy.Paused = prior?.Paused ?? false;
            saved.Applied.Add(copy);
        }
        if (saved.Applied.Count == 0)
        {
            dirty = true;
            return "Not applied: enable at least one patch, or turn off the feature.";
        }
        string status = ApplyScripts(saved, out bool applied);
        if (!applied)
        {
            dirty = true;
            if (status.StartsWith("Installation failed", StringComparison.Ordinal))
            {
                // Runtime installation already cleared this owner's hooks. Persist the same
                // disabled state so a previously approved snapshot cannot revive on restart.
                _state = new SavedState();
                status = PersistAfterRuntime(_state, status + " Startup snapshot disabled.");
            }
            return status;
        }
        _state = saved;
        string result = PersistAfterRuntime(saved, status);
        dirty = result != status;
        return result;
    }

    internal string SetPaused(GameScriptPatch approved, bool paused)
    {
        if (!_state.Applied.Contains(approved)) return "That approved patch is no longer available.";
        if (approved.Paused == paused) return paused ? "Patch already paused." : "Patch already running.";
        var next = CopyState();
        next.Applied.Find(p => p.Id == approved.Id).Paused = paused;
        if (!TrySave(next, out string error)) return "Patch state unchanged: " + error;
        approved.Paused = paused;
        GameScriptPatches.UpdateEntry(approved.Id, paused);
        return paused ? "Patch paused." : "Patch resumed (approved code only).";
    }

    internal string RemoveApproved(GameScriptPatch draft)
    {
        var approved = _state.Applied.Find(p => p.Id == draft?.Id);
        if (approved == null) return "No applied patch to remove.";
        var next = CopyState();
        next.Applied.RemoveAll(p => p.Id == approved.Id);
        // A revocation takes effect in memory even if the disk write fails, like the master switch.
        GameScriptPatches.RemoveEntry(approved.Id);
        _state = next;
        return PersistAfterRuntime(next, "Applied patch removed.");
    }

    internal string SetControlValues(GameScriptPatch approved, List<GameScriptControl> controls)
    {
        if (!_state.Applied.Contains(approved)) return "That approved patch is no longer available.";
        if (controls == null || controls.Count != approved.Controls.Count) return "Control definitions require Apply patches.";
        for (int i = 0; i < controls.Count; i++)
            if (!approved.Controls[i].SameDefinition(controls[i])) return "Control definitions require Apply patches.";
        Dictionary<string, object> values;
        try { values = GameScriptControl.ReadValues(controls); }
        catch (ArgumentException e) { return "Control values unchanged: " + e.Message; }
        var next = CopyState();
        var copy = controls.ConvertAll(c => c.Copy());
        next.Applied.Find(p => p.Id == approved.Id).Controls = copy;
        if (!TrySave(next, out string error)) return "Control values unchanged: " + error;
        approved.Controls = copy;
        GameScriptPatches.UpdateEntry(approved.Id, approved.Paused, values);
        return "Approved control values updated.";
    }

    private SavedState CopyState() => new() { Enabled = _state.Enabled, Applied = _state.Applied.ConvertAll(p => p.Copy()), TagNames = _state.TagNames };
    private bool TrySave(SavedState saved, out string error)
    {
        try { writeAtomic(path, JsonConvert.SerializeObject(saved, Formatting.Indented)); error = null; return true; }
        catch (Exception e) { error = "Could not save startup state (" + e.GetType().Name + ")."; return false; }
    }
    private string PersistAfterRuntime(SavedState saved, string status) => TrySave(saved, out string error)
        ? status : status + " " + error + " The previous state may still apply on restart.";

    private static string NewId() => Guid.NewGuid().ToString("N");

    // Stable when a migrated draft is saved to Settings.json before the v1 snapshot is next updated.
    private static string LegacyId(string target)
    {
        using var hash = System.Security.Cryptography.SHA256.Create();
        var bytes = hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes("JipperOverlayer.patch.v1:" + (target ?? "").Trim()));
        var id = new byte[16];
        Array.Copy(bytes, id, id.Length);
        return new Guid(id).ToString("N");
    }
    private static void AssociateDrafts(IEnumerable<GameScriptPatch> drafts, List<GameScriptPatch> saved)
    {
        if (drafts == null) return;
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var draft in drafts) if (!string.IsNullOrEmpty(draft?.Id)) used.Add(draft.Id);
        foreach (var draft in drafts)
        {
            if (draft == null || !string.IsNullOrEmpty(draft.Id)) continue;
            var approved = saved.Find(p => !used.Contains(p.Id) && (p.Target ?? "").Trim() == (draft.Target ?? "").Trim());
            if (approved != null) { draft.Id = approved.Id; used.Add(draft.Id); }
        }
    }

    private static bool SameDrafts(IEnumerable<GameScriptPatch> drafts, List<GameScriptPatch> saved)
    {
        int i = 0;
        if (drafts != null) foreach (var draft in drafts)
        {
            if (draft?.Enabled != true) continue;
            if (i == saved.Count) return false;
            var approved = saved[i++];
            if (draft.Id != approved.Id || (draft.Target ?? "") != approved.Target || (draft.Prefix ?? "") != approved.Prefix
                || (draft.Postfix ?? "") != approved.Postfix || (draft.Controls?.Count ?? 0) != approved.Controls.Count) return false;
            for (int j = 0; j < approved.Controls.Count; j++)
                if (!approved.Controls[j].SameDefinition(draft.Controls[j]) || !approved.Controls[j].SameValue(draft.Controls[j])) return false;
        }
        return i == saved.Count;
    }
}
