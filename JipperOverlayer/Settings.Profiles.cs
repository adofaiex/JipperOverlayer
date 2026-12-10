using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.Tags;

namespace JipperOverlayer;

public partial class Settings
{
    private static ConfigurationProfiles _profiles;
    private static string _profileStatus = "";
    private static string _profileName = "";
    private static bool _profilesFold;
    private static bool _confirmProfileDelete;
    private static readonly Queue<Action> PendingProfileActions = new();
    private static bool _writingProfileMirror;
    private bool _clearProfileFocus;

    internal static Settings LoadWithProfiles()
    {
        _profiles = null;
        PendingProfileActions.Clear();
        var legacy = Load();
        try
        {
            _profiles = new ConfigurationProfiles(Path.Combine(Loader.ModPath, "Profiles.json"), CaptureProfile(legacy), Loader.WriteAllTextAtomic,
                data => { ReadProfile(data); });
            return ReadProfile(_profiles.ActiveData);
        }
        catch (Exception e)
        {
            _profiles = null;
            _profileStatus = e.Message;
            Loader.Warning("Profiles unavailable; using legacy configuration: " + e.Message);
            return legacy;
        }
    }

    internal static JObject CaptureProfile(Settings settings)
    {
        var serializer = JsonSerializer.CreateDefault();
        return new JObject
        {
            ["Settings"] = JObject.FromObject(settings, serializer),
            ["Colors"] = JObject.FromObject(settings.Colors, serializer),
            ["Labels"] = JObject.FromObject(settings.Labels, serializer),
        };
    }

    internal static Settings ReadProfile(JObject data)
    {
        var s = ReadJsonText(data["Settings"].ToString(), replaceCollections: true)
            ?? throw new InvalidDataException("Profile settings must be an object.");
        var colors = JsonConvert.DeserializeObject<ColorConfig>(data["Colors"].ToString(),
            new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace })
            ?? throw new InvalidDataException("Profile colors must be an object.");
        var labels = JsonConvert.DeserializeObject<LabelConfig>(data["Labels"].ToString())
            ?? throw new InvalidDataException("Profile labels must be an object.");
        colors.Normalize();
        labels.NormalizeSeparators();
        return PrepareLoaded(s, colors, labels, persistMigration: false);
    }

    private void SaveActiveProfile()
    {
        if (_profiles == null) return;
        _profiles.SaveCurrent(CaptureProfile(this));
    }

    // Existing immediate-save buttons for settings/colors/labels must also update the
    // authoritative snapshot; otherwise a restart would silently undo those edits.
    internal static bool SaveProfileFor(object component)
    {
        var current = Main.Settings;
        if (_writingProfileMirror || current == null ||
            (!ReferenceEquals(current, component) && !ReferenceEquals(current.Colors, component) && !ReferenceEquals(current.Labels, component))) return true;
        try { current.SaveActiveProfile(); return true; }
        catch (Exception e) { _profileStatus = e.Message; Loader.Warning("Save profiles failed: " + e.Message); return false; }
    }

    // Apply clicks in order at the next update or layout, never halfway through drawing the old Settings.
    internal static void RunPendingProfileAction()
    {
        if (PendingProfileActions.Count == 0) return;
        _profileStatus = "";
        while (PendingProfileActions.Count != 0)
        {
            var action = PendingProfileActions.Dequeue();
            try { action(); }
            catch (Exception e) { _profileStatus = e.Message; Loader.Warning("Profile operation failed: " + e); }
        }
    }

    private static void SwitchProfile(string id)
    {
        string previousId = _profiles.ActiveId;
        if (previousId == id) return;
        var previous = Main.Settings;
        var next = ReadProfile(_profiles.Get(id)); // Validate before saving or selecting anything.
        TemplateEngine.BeginProfileSwitch();
        try
        {
            _profiles.Switch(id, CaptureProfile(previous), () => Main.ApplyProfile(next), () =>
            {
                TemplateEngine.FinishProfileSwitch(restore: true);
                Main.ApplyProfile(previous);
            });
        }
        finally { TemplateEngine.FinishProfileSwitch(restore: false); }
        Overlayer.Scripting.PatchTagValues.PruneHidden();
        next._clearProfileFocus = true;
        OverlayDragEditor.Instance?.OnProfileChanged(next.CustomPositionsEnabled);
        _confirmProfileDelete = false;
    }

    internal void DrawProfilesSection(bool standalone = false)
    {
        if (!standalone)
        {
            string title = AdvancedText("多配置", "Configuration profiles", "설정 프로필");
            if (GUILayout.Button($"{(_profilesFold ? "▼" : "▷")} {title}")) _profilesFold = !_profilesFold;
            if (!_profilesFold) return;
        }
        if (_profiles == null) { GUILayout.Label(_profileStatus); return; }
        GUILayout.Label(AdvancedText("当前：", "Active: ", "현재: ") + _profiles.ActiveName);
        HelpLabel(AdvancedText("切换前自动保存当前配置。包含颜色、模板、动画和自定义行；游戏 JS 补丁的审批与启用状态全局共享，不会因切换而自动授权。",
            "Switching saves the current profile. Includes colors, templates, animations and custom rows. Game JS patch approval and activation remain global; switching never authorizes scripts.",
            "전환 전에 현재 프로필을 저장합니다. 색상, 템플릿, 애니메이션, 사용자 행을 포함합니다. 게임 JS 패치 승인과 활성 상태는 전역 공유되며 전환으로 승인되지 않습니다."));
        foreach (var p in _profiles.Profiles)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(p.Name, GUILayout.ExpandWidth(true));
            bool active = p.Id == _profiles.ActiveId;
            if (!active && GUILayout.Button(AdvancedText("切换", "Switch", "전환"), GUILayout.Width(70)))
            {
                string id = p.Id;
                PendingProfileActions.Enqueue(() => SwitchProfile(id));
            }
            GUILayout.EndHorizontal();
        }
        _profileName = GUILayout.TextField(_profileName, 64);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(AdvancedText("新建默认配置", "New default", "기본 프로필 생성")))
        {
            string name = _profileName;
            PendingProfileActions.Enqueue(() =>
            {
                var defaults = CreateDefaultProfile();
                _profiles.Create(name, CaptureProfile(defaults), CaptureProfile(Main.Settings));
            });
        }
        if (GUILayout.Button(AdvancedText("复制当前配置", "Duplicate current", "현재 복제")))
        {
            string name = _profileName;
            PendingProfileActions.Enqueue(() =>
            {
                var data = CaptureProfile(this);
                var current = ReferenceEquals(this, Main.Settings) ? data : CaptureProfile(Main.Settings);
                _profiles.Create(name, data, current);
            });
        }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(AdvancedText("重命名当前配置", "Rename current", "현재 이름 변경")))
        {
            string name = _profileName;
            string id = _profiles.ActiveId;
            PendingProfileActions.Enqueue(() => _profiles.Rename(id, name, CaptureProfile(Main.Settings)));
        }
        if (GUILayout.Button(AdvancedText("保存当前配置", "Save current", "현재 저장")))
            PendingProfileActions.Enqueue(() => Main.Settings.OnSaveGUI());
        GUILayout.EndHorizontal();
        _confirmProfileDelete = GUILayout.Toggle(_confirmProfileDelete, AdvancedText("确认删除非当前配置", "Confirm deletion of an inactive profile", "비활성 프로필 삭제 확인"));
        if (_confirmProfileDelete)
            foreach (var p in _profiles.Profiles)
            {
                if (p.Id == _profiles.ActiveId) continue;
                if (!GUILayout.Button(AdvancedText("删除：", "Delete: ", "삭제: ") + p.Name)) continue;
                string id = p.Id;
                PendingProfileActions.Enqueue(() => { _profiles.Delete(id, CaptureProfile(Main.Settings)); _confirmProfileDelete = false; });
            }
        if (!string.IsNullOrEmpty(_profileStatus)) GUILayout.Label(_profileStatus);
    }

    private static Settings CreateDefaultProfile()
    {
        var s = new Settings
        {
            ShowFPS = false, ShowAuthor = false, ShowState = false, ShowDeath = false, ShowStart = false, ShowTiming = false,
            AllowELCombo = false, AllowOrangeCombo = false, CheckPseudo = false, HideDebugText = false,
            RemoveNotRequireInAuto = false, RepositionAutoText = false, DetailedProgress = false, TimeDecimals = false,
        };
        return PrepareLoaded(s, new ColorConfig { SchemaVersion = 1 }, new LabelConfig(), persistMigration: false);
    }
}
