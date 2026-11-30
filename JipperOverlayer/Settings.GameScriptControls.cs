using System;
using System.Collections.Generic;
using System.Globalization;
using JipperOverlayer.Overlayer.Scripting;
using UnityEngine;

namespace JipperOverlayer;

public partial class Settings
{
    private const int MaxGameScriptControlKey = 64;
    private const int MaxGameScriptControlText = 512;
    private const int MaxGameScriptControlLabel = 128;

    // Keep incomplete numeric text out of the serialized draft; the user can finish typing before Apply.
    private readonly Dictionary<GameScriptControl, (string Minimum, string Maximum)> _draftSliderInput = new();
    private int _selectedApprovedPatch;
    private GameScriptPatch _approvedControlSource;
    private List<GameScriptControl> _approvedControlDefinitions, _approvedControlValues;

    private void ResetApprovedControlEditor()
    {
        _approvedControlSource = null;
        _approvedControlDefinitions = null;
        _approvedControlValues = null;
    }

    private void DrawApprovedGameScripts()
    {
        var store = GameScriptState();
        var patches = store.Approved;
        using (new GUILayout.VerticalScope(GUI.skin.box))
        {
            GUILayout.Label(AdvancedText("已应用补丁", "Applied patches", "적용된 패치"));
            if (patches.Count == 0)
            {
                ResetApprovedControlEditor();
                HelpLabel(AdvancedText("没有已应用补丁。", "No applied patches.", "적용된 패치가 없습니다."));
                return;
            }

            GameScriptPatch approved;
            using (new GUILayout.HorizontalScope())
            {
                DrawGameScriptPage(ref _selectedApprovedPatch, patches.Count);
                approved = patches[_selectedApprovedPatch];
                GUILayout.Label(approved.Paused
                    ? AdvancedText("已暂停", "Paused", "일시 중지됨")
                    : AdvancedText("未暂停", "Not paused", "일시 중지되지 않음"));
                if (GameScriptButton(approved.Paused
                    ? AdvancedText("恢复此补丁", "Resume this patch", "이 패치 재개")
                    : AdvancedText("暂停此补丁", "Pause this patch", "이 패치 일시 중지"), Main.IsEnabled))
                {
                    _patchScriptStatus = store.SetPaused(approved, !approved.Paused);
                    return;
                }
            }
            HelpLabel(approved.Target);
            if (!ReferenceEquals(approved, _approvedControlSource) || !ReferenceEquals(approved.Controls, _approvedControlDefinitions))
            {
                _approvedControlSource = approved;
                _approvedControlDefinitions = approved.Controls;
                _approvedControlValues = CopyGameScriptControls(approved.Controls);
            }
            if (_approvedControlValues.Count == 0) return;

            HelpLabel(AdvancedText("这里只更新已应用的值，不改草稿。下次应用会使用草稿值；切换条目会丢弃未提交的值。",
                "Updates only the applied values, not the draft or code. Apply uses draft values; switching entries discards unsaved edits.",
                "여기서는 적용된 값만 업데이트합니다. 다시 적용하면 초안 값이 사용되며, 항목을 바꾸면 저장하지 않은 값은 사라집니다."));
            for (int i = 0; i < _approvedControlValues.Count; i++)
            {
                var control = _approvedControlValues[i];
                if (control == null) continue;
                GUILayout.Label(string.IsNullOrEmpty(control.Label) ? control.Key : control.Label + "  (" + control.Key + ")");
                DrawGameScriptControlValue(control, true);
            }
            if (GameScriptButton(AdvancedText("更新已应用控件值", "Update applied control values", "적용된 컨트롤 값 업데이트"),
                Main.IsEnabled && AppliedControlValuesDiffer(approved.Controls, _approvedControlValues)))
                _patchScriptStatus = store.SetControlValues(approved, CopyGameScriptControls(_approvedControlValues));
        }
    }

    private static List<GameScriptControl> CopyGameScriptControls(List<GameScriptControl> source)
    {
        var copies = new List<GameScriptControl>(source?.Count ?? 0);
        if (source != null) foreach (var control in source) copies.Add(control?.Copy());
        return copies;
    }

    private static bool AppliedControlValuesDiffer(List<GameScriptControl> source, List<GameScriptControl> buffer)
    {
        if ((source?.Count ?? 0) != buffer.Count) return true;
        for (int i = 0; i < buffer.Count; i++)
        {
            var a = source[i];
            var b = buffer[i];
            if (a == null || b == null) continue;
            if (a.Kind switch
            {
                GameScriptControlKind.Toggle => a.Toggle != b.Toggle,
                GameScriptControlKind.Text => (a.Text ?? "") != (b.Text ?? ""),
                GameScriptControlKind.Slider => !a.Number.Equals(b.Number),
                _ => false,
            }) return true;
        }
        return false;
    }

    private bool DrawDraftGameScriptControls(GameScriptPatch patch)
    {
        bool changed = false;
        GUILayout.Label(AdvancedText("草稿控件", "Draft controls", "초안 컨트롤"));
        HelpLabel(AdvancedText("最多 16 个控件。键须唯一且区分大小写，只用 1–64 个英文字母、数字或下划线。",
            "Up to 16 controls. Each key must be unique and case-sensitive, using 1–64 ASCII letters, digits or underscores.",
            "최대 16개. 키는 대소문자를 구분하며 ASCII 영문자, 숫자, 밑줄 1~64자로 고유해야 합니다."));
        var controls = patch.Controls;
        int count = controls?.Count ?? 0;
        using (new GUILayout.HorizontalScope())
        {
            var kind = GameScriptControlKind.Toggle;
            bool add = GameScriptButton(AdvancedText("新增开关", "Add toggle", "스위치 추가"), count < GameScriptControl.MaxCount);
            if (GameScriptButton(AdvancedText("新增输入框", "Add text field", "입력란 추가"), count < GameScriptControl.MaxCount))
            { add = true; kind = GameScriptControlKind.Text; }
            if (GameScriptButton(AdvancedText("新增滑动条", "Add slider", "슬라이더 추가"), count < GameScriptControl.MaxCount))
            { add = true; kind = GameScriptControlKind.Slider; }
            if (add)
            {
                controls ??= patch.Controls = new List<GameScriptControl>();
                string prefix = kind == GameScriptControlKind.Toggle ? "enabled" : kind == GameScriptControlKind.Text ? "label" : "slider";
                string key = prefix;
                for (int suffix = 2; controls.Exists(c => c?.Key == key); suffix++) key = prefix + suffix;
                controls.Add(new GameScriptControl { Kind = kind, Key = key, Minimum = 0f, Maximum = 1f, Number = 0f });
                changed = true;
            }
        }
        if (controls == null) return changed;
        if (controls.Count > GameScriptControl.MaxCount)
            HelpLabel(AdvancedText("应用前请移除多余控件。", "Remove extra controls before applying.", "적용하기 전에 초과한 컨트롤을 제거하세요."));
        for (int i = 0; i < controls.Count; i++)
        {
            var control = controls[i];
            using (new GUILayout.VerticalScope(GUI.skin.box))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label((i + 1) + ". " + GameScriptControlKindName(control));
                    if (GUILayout.Button(AdvancedText("移除", "Remove", "제거"), GUILayout.ExpandWidth(false)))
                    {
                        if (control != null) _draftSliderInput.Remove(control);
                        controls.RemoveAt(i);
                        return true;
                    }
                }
                if (control == null) continue;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(AdvancedText("键", "Key", "키"), GUILayout.Width(72));
                    string key = GUILayout.TextField(control.Key ?? "", MaxGameScriptControlKey);
                    if (key != (control.Key ?? "")) { control.Key = key; changed = true; }
                }
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(AdvancedText("显示标签", "Label", "표시 이름"), GUILayout.Width(72));
                    string label = GUILayout.TextField(control.Label ?? "", MaxGameScriptControlLabel);
                    if (label != (control.Label ?? "")) { control.Label = label; changed = true; }
                }
                if (!GameScriptControl.IsKey(control.Key))
                    HelpLabel(AdvancedText("控件键无效。", "Invalid control key.", "잘못된 컨트롤 키입니다."));
                else if (controls.Exists(c => c != null && !ReferenceEquals(c, control) && c.Key == control.Key))
                    HelpLabel(AdvancedText("控件键重复。", "Duplicate control key.", "중복된 컨트롤 키입니다."));
                else
                {
                    string call = "control('" + control.Key + "')";
                    if (GUILayout.Button(new GUIContent(AdvancedText("复制控件调用", "Copy control call", "컨트롤 호출 복사"), call), GUILayout.ExpandWidth(false)))
                        CopyGameScriptExample(call);
                }

                bool validBounds = true;
                if (control.Kind == GameScriptControlKind.Slider)
                    changed |= DrawDraftSliderBounds(control, out validBounds);
                if (validBounds)
                {
                    GUILayout.Label(AdvancedText("草稿值", "Draft value", "초안 값"));
                    changed |= DrawGameScriptControlValue(control, false);
                }
            }
        }
        return changed;
    }

    private string GameScriptControlKindName(GameScriptControl control) => control?.Kind switch
    {
        GameScriptControlKind.Toggle => AdvancedText("开关", "Toggle", "스위치"),
        GameScriptControlKind.Text => AdvancedText("输入框", "Text field", "입력란"),
        GameScriptControlKind.Slider => AdvancedText("滑动条", "Slider", "슬라이더"),
        _ => AdvancedText("无效控件", "Invalid control", "잘못된 컨트롤"),
    };

    private bool DrawDraftSliderBounds(GameScriptControl control, out bool valid)
    {
        bool hasInput = _draftSliderInput.TryGetValue(control, out var input);
        if (!hasInput) input = (GameScriptNumber(control.Minimum), GameScriptNumber(control.Maximum));
        string minText, maxText;
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Label(AdvancedText("最小值", "Min", "최솟값"), GUILayout.ExpandWidth(false));
            minText = GUILayout.TextField(input.Minimum, 32);
            GUILayout.Label(AdvancedText("最大值", "Max", "최댓값"), GUILayout.ExpandWidth(false));
            maxText = GUILayout.TextField(input.Maximum, 32);
        }
        bool edited = minText != input.Minimum || maxText != input.Maximum;
        if (edited) _draftSliderInput[control] = (minText, maxText);
        valid = TryGameScriptSliderBounds(minText, maxText, out float minimum, out float maximum);
        if (!valid)
        {
            HelpLabel(AdvancedText("请输入有限数值，最小值须小于最大值且跨度有限（小数点用 .）。",
                "Enter finite numbers with Min < Max and a finite span (use a decimal point).",
                "유한한 수를 입력하고, 최솟값은 최댓값보다 작으며 차이는 유한해야 합니다(소수점은 .)."));
            return edited;
        }
        if (!edited) return false;

        control.Minimum = minimum;
        control.Maximum = maximum;
        control.Number = IsFinite(control.Number) ? Mathf.Clamp(control.Number, minimum, maximum) : minimum;
        return true;
    }

    private bool HasUnfinishedDraftSlider()
    {
        if (GameScriptPatchList != null) foreach (var patch in GameScriptPatchList)
        {
            if (patch?.Enabled != true || patch.Controls == null) continue;
            foreach (var control in patch.Controls)
                if (control?.Kind == GameScriptControlKind.Slider && _draftSliderInput.TryGetValue(control, out var text)
                    && !TryGameScriptSliderBounds(text.Minimum, text.Maximum, out _, out _)) return true;
        }
        return false;
    }

    private static bool TryGameScriptSliderBounds(string minText, string maxText, out float minimum, out float maximum)
    {
        bool hasMin = float.TryParse(minText, NumberStyles.Float, CultureInfo.InvariantCulture, out minimum);
        bool hasMax = float.TryParse(maxText, NumberStyles.Float, CultureInfo.InvariantCulture, out maximum);
        return hasMin && hasMax && IsFinite(minimum) && IsFinite(maximum) && minimum < maximum && IsFinite(maximum - minimum);
    }

    private static string GameScriptNumber(float value) => value.ToString("G9", CultureInfo.InvariantCulture);

    private bool DrawGameScriptControlValue(GameScriptControl control, bool showBounds)
    {
        switch (control.Kind)
        {
            case GameScriptControlKind.Toggle:
                bool toggle = GUILayout.Toggle(control.Toggle, AdvancedText("开启", "On", "켜기"));
                if (toggle == control.Toggle) return false;
                control.Toggle = toggle;
                return true;
            case GameScriptControlKind.Text:
                string text = GUILayout.TextField(control.Text ?? "", MaxGameScriptControlText);
                if (text == (control.Text ?? "")) return false;
                control.Text = text;
                return true;
            case GameScriptControlKind.Slider:
                return DrawGameScriptSliderValue(control, showBounds);
            default:
                return false;
        }
    }

    private bool DrawGameScriptSliderValue(GameScriptControl control, bool showBounds)
    {
        float minimum = control.Minimum, maximum = control.Maximum;
        if (!IsFinite(minimum) || !IsFinite(maximum) || minimum >= maximum) return false;
        bool valid = IsFinite(control.Number) && control.Number >= minimum && control.Number <= maximum;
        if (!valid) HelpLabel(AdvancedText("当前值无效，请拖动滑动条。", "Invalid value; move the slider.", "잘못된 값입니다. 슬라이더를 움직이세요."));

        // Work in 0..1 with a double span so any two finite float bounds are safe in IMGUI.
        double span = (double)maximum - minimum;
        float position = valid ? (float)(((double)control.Number - minimum) / span) : 0.5f;
        using (new GUILayout.HorizontalScope())
        {
            if (showBounds) GUILayout.Label(GameScriptNumber(minimum), GUILayout.ExpandWidth(false));
            float next = GUILayout.HorizontalSlider(position, 0f, 1f);
            if (showBounds) GUILayout.Label(GameScriptNumber(maximum), GUILayout.ExpandWidth(false));
            GUILayout.Label(GameScriptNumber(control.Number), GUILayout.Width(112));
            if (next == position) return false;
            float number = next <= 0f ? minimum : next >= 1f ? maximum : Mathf.Clamp((float)(minimum + next * span), minimum, maximum);
            if (control.Number.Equals(number)) return false;
            control.Number = number;
            return true;
        }
    }

    private static bool GameScriptButton(string label, bool enabled)
    {
        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && enabled;
        try { return GUILayout.Button(label, GUILayout.ExpandWidth(false)); }
        finally { GUI.enabled = wasEnabled; }
    }
}
