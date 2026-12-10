using System;
using System.Collections.Generic;
using System.IO;
using JipperOverlayer.Overlayer.Localization;
using JipperOverlayer.Overlayer.Scripting;
using UnityEngine;

namespace JipperOverlayer;

public partial class Settings
{
    [Newtonsoft.Json.JsonIgnore, System.Xml.Serialization.XmlIgnore] public bool EnableGameScriptPatches;
    public List<GameScriptPatch> GameScriptPatchList = new();

    private bool _patchScriptsFold;
    private GameScriptStateStore _gameScriptState;
    private int _selectedPatchScript;
    private string _patchScriptStatus;
    private bool _patchScriptDirty, _patchHelpFold;
    private float _patchCopiedUntil;

    private string AdvancedText(string zh, string en, string ko) => CurrentLanguage switch
    {
        Language.Chinese => zh,
        Language.Korean => ko,
        _ => en,
    };

    private GameScriptStateStore GameScriptState() => _gameScriptState ??=
        new(Path.Combine(Loader.ModPath, "GameScriptPatches.json"), Loader.WriteAllTextAtomic);

    internal void RestoreGameScripts()
    {
        _patchScriptStatus = GameScriptState().Restore(GameScriptPatchList, out EnableGameScriptPatches, out _patchScriptDirty);
        ResetApprovedControlEditor();
        _draftSliderInput.Clear();
        if (!string.IsNullOrEmpty(_patchScriptStatus)) Loader.Log(_patchScriptStatus);
    }

    internal void ApplyGameScripts()
    {
        if (!Main.IsEnabled)
        {
            if (!EnableGameScriptPatches) DisableGameScripts();
            else _patchScriptStatus = AdvancedText("请先启用模组。", "Enable the mod first.", "모드를 먼저 활성화하세요.");
            return;
        }
        if (EnableGameScriptPatches && HasUnfinishedDraftSlider())
        {
            _patchScriptStatus = AdvancedText("应用前请修正启用草稿中的滑动条范围。",
                "Fix incomplete slider bounds in included drafts before applying.",
                "적용하기 전에 포함된 초안의 슬라이더 범위를 수정하세요.");
            return;
        }
        _patchScriptStatus = GameScriptState().Apply(EnableGameScriptPatches, GameScriptPatchList, out _patchScriptDirty);
    }

    private void DisableGameScripts()
    {
        EnableGameScriptPatches = false;
        _patchScriptStatus = GameScriptState().Apply(false, GameScriptPatchList, out _patchScriptDirty);
        ResetApprovedControlEditor();
    }

    private void DrawGameScriptHelp()
    {
        if (GUILayout.Button((_patchHelpFold ? "▼ " : "▷ ") + AdvancedText("用法与示例", "Usage and examples", "사용법 및 예제"), GUI.skin.label))
            _patchHelpFold = !_patchHelpFold;
        if (!_patchHelpFold) return;

        using (new GUILayout.VerticalScope(GUI.skin.box))
        {
            HelpLabel(AdvancedText(
                "目标签名区分大小写：类型::方法(参数类型,...)。无参数也要写 ()；属性用 get_属性名() / set_属性名(值类型)，字段不是方法。",
                "Targets are case-sensitive: Type::Method(ParameterTypes,...). Include () for no arguments. Use get_Name() / set_Name(ValueType) for properties; fields are not methods.",
                "대소문자를 구분합니다: 타입::메서드(매개변수 타입,...). 인수가 없어도 ()를 붙이세요. 속성에는 get_Name() / set_Name(값 타입)을 사용합니다. 필드는 메서드가 아닙니다."));
            HelpLabel(AdvancedText(
                "两栏都可用：argCount() 取参数数量，getArg(0) 读第一个参数。这里只能读写支持的基本类型。",
                "Both hooks: argCount() counts arguments; getArg(0) reads the first. Only supported primitive values can be read or written.",
                "두 훅 공통: argCount()는 인수 개수, getArg(0)은 첫 인수를 읽습니다. 지원되는 기본형 값만 읽거나 쓸 수 있습니다."));
            HelpLabel(AdvancedText(
                "Prefix（执行前）：setArg(0, 值) 改入参；skip() 跳过 void 方法；skip(值) 跳过并返回指定值。",
                "Prefix (before): setArg(0, value) replaces an input; skip() skips a void method; skip(value) skips and supplies a result.",
                "Prefix(실행 전): setArg(0, 값)으로 인수 변경, skip()으로 void 메서드 생략, skip(값)으로 생략하고 반환값 지정."));
            HelpLabel(AdvancedText(
                "Postfix（执行后）：ranOriginal() 判断原方法是否执行；getResult() / setResult(值) 读取或替换非 void 返回值。setResult() 不能放在 Prefix。",
                "Postfix (after): ranOriginal() reports whether the original ran; getResult() / setResult(value) reads or replaces a non-void result. Do not use setResult() in Prefix.",
                "Postfix(실행 후): ranOriginal()로 원본 실행 여부를 확인하고, getResult() / setResult(값)으로 void가 아닌 반환값을 읽거나 바꿉니다. Prefix에는 setResult()를 넣지 마세요."));
            HelpLabel(AdvancedText(
                "两栏都可用：control(key) 读取控件值（开关、文字或数字），setTag(name, value) 为自定义 Tag 赋值。不能给内置 Tag 赋值。",
                "Both hooks: control(key) reads a toggle, text or numeric value. setTag(name, value) sets a custom tag, never a built-in tag.",
                "두 훅 공통: control(key)로 스위치, 텍스트, 숫자 값을 읽습니다. setTag(name, value)는 사용자 태그에만 값을 씁니다."));
            HelpLabel(AdvancedText(
                "在自定义 Tag 中创建 MyPatchText 并勾选「由高级补丁赋值」，然后应用补丁。在模板里使用 {MyPatchText}。新增可写 Tag 后需要重新应用，暂停补丁会清除它发布的值。",
                "Create MyPatchText under Custom Tags, enable ‘Patch value’, and apply the patches. Use {MyPatchText} in a template. Apply again after adding a writable tag. Pausing a patch clears its published values.",
                "사용자 태그에서 MyPatchText를 만들고 ‘패치 값’을 켠 뒤 패치를 적용하세요. 템플릿에는 {MyPatchText}를 사용합니다. 쓰기 가능한 태그를 추가하면 패치를 다시 적용하세요. 패치를 일시 중지하면 게시한 값이 지워집니다."));
            HelpLabel(AdvancedText("复制签名与代码，分别粘贴到对应输入框。复制不会改动或应用补丁。",
                "Copy the signature and code separately and paste each into its matching field. Copying does not edit or apply patches.",
                "서명과 코드를 각각 복사해 해당 입력란에 붙여 넣으세요. 복사만으로 패치가 수정되거나 적용되지 않습니다."));
            DrawGameScriptExample(AdvancedText("跳过开场提示（也会跳过该方法显示的难度控件）",
                "Skip the opening prompt (also skips the difficulty UI shown by this method)",
                "시작 안내 생략(이 메서드가 표시하는 난이도 UI도 생략)"),
                "scrPressToStart::ShowText()", "Prefix", "skip();");
            DrawGameScriptExample(AdvancedText("替换游戏格式化冒号为全角冒号",
                "Replace the game's formatted colon with a full-width colon",
                "게임의 서식용 콜론을 전각 콜론으로 변경"),
                "RDString::GetColon()", "Postfix", "setResult('：');");
            DrawGameScriptExample(AdvancedText(
                "在开场提示出现时给 Tag 赋值（添加 enabled 开关并打开，再添加 label 输入框并填入文字）",
                "Publish a tag when the opening prompt appears (turn on the enabled toggle and fill the label text field)",
                "시작 안내가 표시될 때 태그 값 쓰기(enabled 스위치를 켜고 label 입력란을 채우세요)"),
                "scrPressToStart::ShowText()", "Postfix",
                "setTag('MyPatchText', control('enabled') === true ? (control('label') ?? '') : '');");
        }
    }

    private void DrawGameScriptExample(string title, string target, string hook, string code)
    {
        GUILayout.Label(title);
        HelpLabel(target + "   ·   " + hook + ": " + code);
        using (new GUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent(AdvancedText("复制签名", "Copy signature", "서명 복사"), target), GUILayout.ExpandWidth(false)))
                CopyGameScriptExample(target);
            if (GUILayout.Button(new GUIContent(AdvancedText("复制 ", "Copy ", "복사: ") + hook, code), GUILayout.ExpandWidth(false)))
                CopyGameScriptExample(code);
        }
    }

    private void CopyGameScriptExample(string text)
    {
        GUIUtility.systemCopyBuffer = text;
        _patchCopiedUntil = Time.realtimeSinceStartup + 1.5f;
    }

    private void DrawGameScriptsSection()
    {
        bool oldChanged = GUI.changed;
        try
        {
            if (GUILayout.Button((_patchScriptsFold ? "▼ " : "▷ ") + AdvancedText("高级 JS 游戏补丁", "Advanced JS game patches", "고급 JS 게임 패치"), GUI.skin.label))
                _patchScriptsFold = !_patchScriptsFold;
            if (!_patchScriptsFold) return;

            bool enabled = GUILayout.Toggle(EnableGameScriptPatches, AdvancedText("允许本机脚本改写游戏行为", "Allow local scripts to change game behavior", "로컬 스크립트로 게임 동작 변경 허용"));
            if (enabled != EnableGameScriptPatches)
            {
                if (!enabled) DisableGameScripts();
                else { EnableGameScriptPatches = true; _patchScriptDirty = true; }
            }
            HelpLabel(AdvancedText("只启用你信任的本机脚本。重启仅恢复上次成功应用的补丁，草稿不会运行。关闭总开关会立即撤销全部补丁并保持关闭。",
                "Use trusted local scripts only. Startup restores the last successfully applied patches, never drafts. Turning off the master switch removes all patches immediately and keeps them disabled.",
                "신뢰할 수 있는 로컬 스크립트만 사용하세요. 시작 시 마지막으로 적용된 패치만 복원하며 초안은 실행하지 않습니다. 전체 스위치를 끄면 모든 패치가 즉시 제거되고 비활성 상태가 유지됩니다."));

            DrawGameScriptHelp();
            if (Time.realtimeSinceStartup < _patchCopiedUntil)
                HelpLabel(AdvancedText("已复制到剪贴板。", "Copied to the clipboard.", "클립보드에 복사했습니다."));
            if (!string.IsNullOrEmpty(_patchScriptStatus)) HelpLabel(_patchScriptStatus);
            DrawApprovedGameScripts();
            DrawGameScriptDraft();
        }
        finally { GUI.changed = oldChanged; }
    }

    private void DrawGameScriptDraft()
    {
        GameScriptPatchList ??= new List<GameScriptPatch>();
        using (new GUILayout.VerticalScope(GUI.skin.box))
        {
            GUILayout.Label(AdvancedText("补丁草稿", "Patch drafts", "패치 초안"));
            HelpLabel(AdvancedText("勾选条目、修改代码或编辑草稿控件，都须应用后才生效。取消勾选或移除只撤下对应的已应用补丁。",
                "Including an entry and editing its code or draft controls require Apply. Unchecking or removing an entry withdraws only its own applied patch.",
                "항목 포함, 코드 또는 초안 컨트롤 변경은 적용해야 반영됩니다. 체크를 해제하거나 삭제하면 해당 패치만 적용 해제됩니다."));
            using (new GUILayout.HorizontalScope())
            {
                if (GameScriptPatchList.Count < 32 && GUILayout.Button(AdvancedText("新增补丁", "Add patch", "패치 추가"), GUILayout.ExpandWidth(false)))
                {
                    _selectedPatchScript = GameScriptPatchList.Count;
                    GameScriptPatchList.Add(new GameScriptPatch());
                    _patchScriptDirty = true;
                }
                if (GUILayout.Button(AdvancedText("应用补丁", "Apply patches", "패치 적용"), GUILayout.ExpandWidth(false)))
                    ApplyGameScripts();
            }
            if (_patchScriptDirty) HelpLabel(AdvancedText("有未应用的草稿更改。", "There are unapplied draft edits.", "적용하지 않은 초안 변경이 있습니다."));
            if (GameScriptPatchList.Count == 0) return;

            using (new GUILayout.HorizontalScope())
            {
                DrawGameScriptPage(ref _selectedPatchScript, GameScriptPatchList.Count);
                if (GUILayout.Button(AdvancedText("移除当前条目", "Remove this entry", "현재 항목 제거"), GUILayout.ExpandWidth(false)))
                {
                    var removed = GameScriptPatchList[_selectedPatchScript];
                    if (WithdrawGameScriptDraft(removed))
                    {
                        if (removed?.Controls != null) foreach (var control in removed.Controls)
                            if (control != null) _draftSliderInput.Remove(control);
                        GameScriptPatchList.RemoveAt(_selectedPatchScript);
                        _patchScriptDirty = true;
                        return;
                    }
                }
            }
            var entry = GameScriptPatchList[_selectedPatchScript] ??= new GameScriptPatch();
            bool included = GUILayout.Toggle(entry.Enabled, AdvancedText("纳入下次应用", "Include in next Apply", "다음 적용에 포함"));
            if (included != entry.Enabled && (included || WithdrawGameScriptDraft(entry)))
            {
                entry.Enabled = included;
                _patchScriptDirty = true;
            }
            GUILayout.Label(AdvancedText("精确目标签名", "Exact target signature", "정확한 대상 서명"));
            var target = GUILayout.TextField(entry.Target ?? "", 512);
            GUILayout.Label("Prefix");
            var prefix = GUILayout.TextArea(entry.Prefix ?? "", 4096, GUILayout.MinHeight(50));
            GUILayout.Label("Postfix");
            var postfix = GUILayout.TextArea(entry.Postfix ?? "", 4096, GUILayout.MinHeight(50));
            if (target != (entry.Target ?? "") || prefix != (entry.Prefix ?? "") || postfix != (entry.Postfix ?? ""))
            {
                entry.Target = target;
                entry.Prefix = prefix;
                entry.Postfix = postfix;
                _patchScriptDirty = true;
            }
            _patchScriptDirty |= DrawDraftGameScriptControls(entry);
        }
    }

    private bool WithdrawGameScriptDraft(GameScriptPatch draft)
    {
        if (draft == null) return true;
        var store = GameScriptState();
        _patchScriptStatus = store.RemoveApproved(draft);
        // If withdrawal failed, keep the draft so the user can retry without losing track of it.
        if (!string.IsNullOrEmpty(draft.Id)) foreach (var approved in store.Approved)
            if (string.Equals(approved.Id, draft.Id, StringComparison.Ordinal)) return false;
        ResetApprovedControlEditor();
        return true;
    }

    private static void DrawGameScriptPage(ref int index, int count)
    {
        index = Mathf.Clamp(index, 0, count - 1);
        if (GUILayout.Button("◀", GUILayout.Width(30))) index = (index + count - 1) % count;
        GUILayout.Label((index + 1) + " / " + count, GUILayout.ExpandWidth(false));
        if (GUILayout.Button("▶", GUILayout.Width(30))) index = (index + 1) % count;
    }
}
