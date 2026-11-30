using JipperOverlayer.Overlayer.Util;
using TMPro;
using UnityEngine;

namespace JipperOverlayer.Overlayer.ExtendedOverlay;

public partial class ExtendedOverlayModule
{
    private int _customStackStartY = -15;
    private bool _hitOffsetVisible;

    // ===== SetupLocation — replaces Overlay.SetupLocationMain when active =====

    public void SetupLocation()
    {
        if (!FPSText) return;
        // 非游玩显示模式：内置元素全部隐藏，主栈流式布局对它们没有意义，而且流式
        // 高度依赖游戏态条件（检查点/无失败/StartTile），菜单里重排会得到与游玩时
        // 不同的 y——打开设置触发 RefreshVisibility 时就表现为「文本位置偏移」。
        // 这里固定从栈顶起排、只排勾了「非游玩时显示」的进栈行，与游戏态完全无关。
        if (_overlay.OutsidePlayActive)
        {
            LayoutCustomTexts();
            return;
        }
        int y = -15;
        var s = Main.Settings;
        bool checkAuto = !s.RemoveNotRequireInAuto || !GameRefs.IsAuto;

        _overlay.ResolveCheckpoints();
        bool timingBecameVisible = false;

        foreach (int elemId in s.ExtendedDisplayOrder)
        {
            var elem = (DisplayElement)elemId;
            var text = GetExtendedStackText(elem);
            if (text == null) continue;
            bool enabled = IsExtendedElementEnabled(elem, s, checkAuto);
            if (enabled && !text.enabled && elem is DisplayElement.Timing or DisplayElement.AvgTiming)
                timingBecameVisible = true;
            SetupText(text, enabled, ref y);
        }

        _customStackStartY = y;
        LayoutCustomTexts();

        // Repaint only on a visibility edge, using the shared cache without adding another hit.
        if (timingBecameVisible) RefreshTiming();
        // HitOffset uses a separate GameObject, so its TMP.enabled never follows ShowHitOffset.
        if (s.ShowHitOffset && !_hitOffsetVisible) RefreshHitOffset();
        _hitOffsetVisible = s.ShowHitOffset;

        _overlay.UpdateProgress();
        UpdateColors();
        VersionSafe.CalculatePercentAcc();
        _overlay.UpdateTime();
        UpdateAuthor();
        UpdateState();
        UpdateDeath();
        if (_timings != null) return;
        _timings = [];
        UpdateTiming(0);
        _timings.Clear();
        _timingsSum = 0;
    }

    TextMeshProUGUI GetExtendedStackText(DisplayElement elem) => elem switch
    {
        DisplayElement.FPS => FPSText,
        DisplayElement.Author => AuthorText,
        DisplayElement.Progress => _overlay.ProgressText,
        DisplayElement.Accuracy => _overlay.AccuracyText,
        DisplayElement.XAccuracy => _overlay.XAccuracyText,
        DisplayElement.MusicTime => _overlay.TimeText,
        DisplayElement.MapTime => _overlay.MapTimeText,
        DisplayElement.Checkpoint => _overlay.CheckpointText,
        DisplayElement.Best => _overlay.BestText,
        DisplayElement.State => StateText,
        DisplayElement.Death => DeathText,
        DisplayElement.Start => StartText,
        DisplayElement.Timing => TimingText,
        DisplayElement.AvgTiming => AvgTimingText,
        DisplayElement.XScore => XScoreText,
        DisplayElement.PotentialAccuracy => PotentialAccuracyText,
        DisplayElement.PotentialXAccuracy => PotentialXAccuracyText,
        DisplayElement.PotentialXScore => PotentialXScoreText,
        _ => null,
    };

    bool IsExtendedElementEnabled(DisplayElement elem, Settings s, bool checkAuto)
    {
        if (elem == DisplayElement.Author)
        {
            var ld = scnGame.instance?.levelData;
            return !string.IsNullOrEmpty(ld?.GetType().GetProperty("author")?.GetValue(ld) as string) && s.ShowAuthor;
        }
        if (elem == DisplayElement.Death) return GameRefs.IsNoFail && s.ShowDeath;
        if (elem == DisplayElement.Start) return _overlay.StartTile != 0 && s.ShowStart;
        if (elem == DisplayElement.Checkpoint) return checkAuto && s.ShowCheckpoint && (_overlay.Checkpoints?.Length > 0);
        return elem switch
        {
            DisplayElement.FPS => s.ShowFPS,
            DisplayElement.Progress => s.ShowProgress,
            // 「仅潜力值」模式下 SetDualText 永不写主文本：主行必须隐藏，否则占着栈位
            // 且冻结在切换前的旧值。coop 例外——潜力值内联进主文本，主行永远要显示。
            DisplayElement.Accuracy => checkAuto && s.ShowAccuracy
                && (VersionSafe.IsCoopMode() || s.AccuracyTextType != PotentialTextType.Potential),
            DisplayElement.XAccuracy => checkAuto && s.ShowXAccuracy
                && (VersionSafe.IsCoopMode() || s.XAccuracyTextType != PotentialTextType.Potential),
            DisplayElement.MusicTime => s.ShowMusicTime,
            DisplayElement.MapTime => s.ShowMapTime,
            DisplayElement.Best => checkAuto && s.ShowBest,
            DisplayElement.State => s.ShowState,
            // AvgTiming 模式只写 AvgTimingText；若同时显示 Timing 文本会留下一个空白栈位。
            DisplayElement.Timing => checkAuto && s.ShowTiming && s.TimingTextType != TimingTextType.AvgTiming,
            // 平均行用于「仅平均」与「分成两行」两种模式。
            DisplayElement.AvgTiming => checkAuto && s.ShowTiming && s.TimingTextType is TimingTextType.AvgTiming or TimingTextType.Both,
            // XScore 与潜力值文本的可见性跟随所属功能与其文本类型
            DisplayElement.XScore => checkAuto && s.ShowXScore && HitMarginCompat.HasNativeXPerfect
                && (VersionSafe.IsCoopMode() || s.XScorePotentialType != PotentialTextType.Potential),
            // 潜力值独立文本仅单人模式（coop 为合并文本，内联显示潜力值）
            DisplayElement.PotentialAccuracy => checkAuto && !VersionSafe.IsCoopMode() && s.ShowAccuracy && s.AccuracyTextType is PotentialTextType.Potential or PotentialTextType.Both,
            DisplayElement.PotentialXAccuracy => checkAuto && !VersionSafe.IsCoopMode() && s.ShowXAccuracy && s.XAccuracyTextType is PotentialTextType.Potential or PotentialTextType.Both,
            DisplayElement.PotentialXScore => checkAuto && !VersionSafe.IsCoopMode() && s.ShowXScore && HitMarginCompat.HasNativeXPerfect && s.XScorePotentialType is PotentialTextType.Potential or PotentialTextType.Both,
            _ => false,
        };
    }

    private static void SetupText(TextMeshProUGUI text, bool enabled, ref int y)
    {
        if (text == null) return;
        text.enabled = enabled;
        if (!enabled) return;
        text.rectTransform.anchoredPosition = new Vector2(228, y);
        y -= 35;
    }

    /// <summary>Layout only: safe after template evaluation, without resampling game statistics.</summary>
    internal void LayoutCustomTexts()
    {
        var lines = Main.Settings?.CustomTexts;
        if (lines == null) return;
        bool outsidePlay = _overlay.OutsidePlayActive;
        int y = outsidePlay ? -15 : _customStackStartY;
        var texts = _overlay.CustomTexts;
        for (int i = 0; i < texts.Count && i < lines.Count; i++)
        {
            var text = texts[i];
            var line = lines[i];
            if (!text || line == null || !line.InStack) continue;
            bool on = CustomTextLayout.IsVisible(line, outsidePlay);
            text.enabled = on;
            if (!on || line.StackTarget != 0) continue;
            var position = new Vector2(228 + line.OffsetX, y + line.OffsetY);
            if (text.rectTransform.anchoredPosition != position) text.rectTransform.anchoredPosition = position;
            y -= (int)CustomTextLayout.Advance(line, text.preferredHeight);
        }
    }
}
