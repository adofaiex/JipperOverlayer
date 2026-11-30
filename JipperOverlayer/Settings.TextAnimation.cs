using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.Animation;
using UnityEngine;

namespace JipperOverlayer;

public partial class Settings
{
    private bool _textAnimationFold;
    private int _animationLine;
    private readonly TextAnimationGraphEditor _animationEditor = new();

    private void DrawTextAnimationSection()
    {
        if (GUILayout.Button((_textAnimationFold ? "▼ " : "▷ ") + AdvancedText("文本动画节点", "Text animation nodes", "텍스트 애니메이션 노드"), GUI.skin.label))
            _textAnimationFold = !_textAnimationFold;
        if (!_textAnimationFold) { _animationEditor.CancelInteraction(); return; }
        if (CustomTexts == null || CustomTexts.Count == 0)
        {
            _animationEditor.CancelInteraction();
            HelpLabel(AdvancedText("请先添加一条自定义文本行。", "Add a custom text row first.", "사용자 텍스트 줄을 먼저 추가하세요."));
            return;
        }
        bool previous = GUI.changed;
        GUI.changed = false;
        bool edited = false;
        _animationLine = Mathf.Clamp(_animationLine, 0, CustomTexts.Count - 1);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("◀", GUILayout.Width(32))) _animationLine = (_animationLine + CustomTexts.Count - 1) % CustomTexts.Count;
        GUILayout.Label(AdvancedText("自定义行 ", "Custom row ", "사용자 줄 ") + (_animationLine + 1) + " / " + CustomTexts.Count);
        if (GUILayout.Button("▶", GUILayout.Width(32))) _animationLine = (_animationLine + 1) % CustomTexts.Count;
        GUILayout.EndHorizontal();
        var line = CustomTexts[_animationLine];
        if (line != null)
        {
            HelpLabel(line.Template ?? "");
            if (line.AnimationGraph == null && GUILayout.Button(AdvancedText("创建动画图", "Create animation graph", "애니메이션 그래프 생성")))
            {
                line.AnimationGraph = new TextAnimationGraph();
                edited = true;
            }
            if (line.AnimationGraph != null)
            {
                var graph = line.AnimationGraph;
                GUI.changed = false;
                _animationEditor.Draw(graph, () => Overlay.Instance?.PreviewTextAnimation(_animationLine), (int)CurrentLanguage);
                edited |= GUI.changed;
            }
        }
        GUI.changed = previous || edited;
    }
}
