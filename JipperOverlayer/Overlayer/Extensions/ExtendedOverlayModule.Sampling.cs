using System;
using System.Collections.Generic;
using JipperOverlayer.Overlayer.Tags;
using JipperOverlayer.Overlayer.Util;

namespace JipperOverlayer.Overlayer.ExtendedOverlay;

public partial class ExtendedOverlayModule
{
    private List<float> _timings;
    private float _timingsSum, _lastTiming;
    private int _pseudoFloor = -1;
    private float _lastCurKps = -1;
    private bool _bpmNeedsRender = true;
    private BpmSnapshot? _bpmSnapshot;

    private readonly struct BpmSnapshot
    {
        internal readonly float TileBpm, CurrentBpm, Kps;
        internal readonly TimingWindowCalculator.Result Window;
        internal readonly bool IsPseudo, WindowValid;

        internal BpmSnapshot(bool isPseudo, float tileBpm, float currentBpm, float kps,
            TimingWindowCalculator.Result window, bool windowValid)
        {
            IsPseudo = isPseudo;
            TileBpm = tileBpm; CurrentBpm = currentBpm; Kps = kps;
            Window = window; WindowValid = windowValid;
        }
    }
    /// <summary>最近一次 BPM 计算的 KPS（含伪 BPM 的 ×count），供 {Kps} tag 复用。</summary>
    internal float LastKps = -1f;

    /// <summary>最近一次打击的毫秒偏移（{Timing} / {HitOffset} tag）。</summary>
    internal float LastTiming => _lastTiming;
    /// <summary>全部打击的平均毫秒偏移（{AvgTiming} tag）。</summary>
    internal float AverageTiming => _timings == null || _timings.Count == 0 ? 0f : _timingsSum / _timings.Count;

    public void UpdateTiming(float timing)
    {
        if (!_overlay.GameObject.activeSelf) return;
        // Automatic hits are ideal timestamps, not player timing samples.
        if (GameRefs.IsAuto || GameRefs.CurrentFloor?.nextfloor is { auto: true }) return;
        _timings ??= [];
        if (_timings.Count >= 5000)
        {
            for (int i = 0; i < 1000; i++) _timingsSum -= _timings[i];
            _timings.RemoveRange(0, 1000);
        }
        _timings.Add(timing);
        _timingsSum += timing;
        _lastTiming = timing;
        // Visibility controls only rendering; tags keep their data when both built-in rows are off.
        var s = Main.Settings;
        if (s.ShowTiming) RenderTiming(timing);
        if (s.ShowHitOffset) RenderHitOffset(timing);
    }

    /// <summary>Invalidate the pseudo-BPM interval and the rendered frame on settings/run changes.</summary>
    internal void ResetBpmState() { _pseudoFloor = -1; _bpmSnapshot = null; _bpmNeedsRender = true; }
    internal void MarkBpmNeedsRender() => _bpmNeedsRender = true;

    /// <summary>判定条旁的本次敲击误差（issue #6）。与主栈 Timing 行共用同一个采样点，
    /// 但独立定位、独立开关——关掉 ShowTiming 也不影响它，反之亦然。</summary>
    private void RenderHitOffset(float timing)
    {
        var s = Main.Settings;
        if (!s.ShowHitOffset || !_overlay.HitOffsetText) return;
        if (TemplateEngine.TryApply(s.Labels.HitOffsetTemplate, _overlay.HitOffsetText)) return;
        int dp = s.HitOffsetDecimal;
        _overlay.HitOffsetText.text = $"<color=white>{s.Labels.HitOffset}{s.Labels.HitOffsetSeparator}</color>{Math.Round(timing, dp)}";
        _overlay.HitOffsetText.color = s.Colors.JHitOffset.GetColor(1 - Math.Min(Math.Abs(timing), 150) / 150);
    }

    private void RenderTiming(float timing)
    {
        if (!Main.Settings.ShowTiming) return;
        int dp = Main.Settings.TimingDecimal;
        float average = _timings == null || _timings.Count == 0 ? 0 : (float)(_timingsSum / _timings.Count);
        var labels = Main.Settings.Labels;
        var colors = Main.Settings.Colors;
        var type = Main.Settings.TimingTextType;

        // 模板优先：设置了模板的文本项整行交给模板，其余项仍走内置排版。
        bool timingTpl = TemplateEngine.TryApply(labels.TimingTemplate, TimingText);
        bool avgVisible = type is TimingTextType.AvgTiming or TimingTextType.Both;
        bool avgTpl = avgVisible && AvgTimingText && TemplateEngine.TryApply(labels.AvgTimingTemplate, AvgTimingText);

        if (!timingTpl)
        {
            switch (type)
            {
                case TimingTextType.Timing:
                    TimingText.text = $"<color=white>{labels.Timing}{labels.TimingSeparator}</color>{Math.Round(timing, dp)}";
                    TimingText.color = colors.JTiming.GetColor(1 - Math.Min(Math.Abs(timing), 150) / 150);
                    break;
                case TimingTextType.AvgTiming:
                    // 该模式只显示 Avg 行（Timing 行被布局隐藏），与内置行为一致。
                    break;
                case TimingTextType.Both:
                    TimingText.text = $"<color=white>{labels.Timing}{labels.TimingSeparator}</color>{Math.Round(timing, dp)}";
                    TimingText.color = colors.JTiming.GetColor(1 - Math.Min(Math.Abs(timing), 150) / 150);
                    break;
                default: // BothInOneLine：一行双值（原行为）
                    TimingText.text = $"<color=white>{labels.Timing}{labels.TimingSeparator}</color>{Math.Round(timing, dp)} ({Math.Round(average, dp)})";
                    TimingText.color = colors.JTiming.GetColor(1 - Math.Min(Math.Abs(timing), 150) / 150);
                    break;
            }
        }

        if (avgTpl || !avgVisible || !AvgTimingText) return;
        AvgTimingText.text = $"<color=white>{labels.Timing}(Avg){labels.TimingSeparator}</color>{Math.Round(average, dp)}";
        AvgTimingText.color = colors.JTiming.GetColor(1 - Math.Min(Math.Abs(average), 150) / 150);
    }

    // 标签编辑后重绘 Timing：用缓存的最近一次采样，不向统计里追加新样本。
    internal void RefreshTiming()
    {
        if (!Main.Settings.ShowTiming || !_overlay.GameObject.activeSelf) return;
        if (_timings == null || _timings.Count == 0 || !TimingText) return;
        RenderTiming(_lastTiming);
    }

    /// <summary>标签/颜色编辑后重绘判定条旁的误差文本（不追加新样本）。</summary>
    internal void RefreshHitOffset()
    {
        if (!Main.Settings.ShowHitOffset || !_overlay.GameObject.activeSelf) return;
        if (_timings == null || _timings.Count == 0 || !_overlay.HitOffsetText) return;
        RenderHitOffset(_lastTiming);
    }

    public void UpdateBPM()
    {
        var s = Main.Settings;
        if (!_overlay.GameObject.activeSelf) return;
        scrFloor floor = GameRefs.CurrentFloor ?? GameRefs.FirstFloor;
        if (floor == null) return;
        bool needsRender = s.ShowBPM && (_bpmNeedsRender || !_bpmSnapshot.HasValue);
        bool animated = s.ShowBPM && _overlay.BpmNeedsTemplateRefresh(animationOnly: true);
        if (floor.seqID <= _pseudoFloor && _bpmSnapshot.HasValue)
        {
            if (!s.ShowBPM || (!needsRender && !animated)) return;
            // CheckPseudo marked this whole interval as numerically identical. Recover the cached
            // render inputs so enabling the row inside that interval still paints immediately.
            if (_bpmSnapshot.HasValue) { RenderBpmSnapshot(_bpmSnapshot.Value); return; }
        }
        var bpm = BpmCalculator.Calculate(floor, (float)(GameRefs.SongPitch * VersionSafe.GetPlanetSpeed(GameRefs.ControllerInstance)));
        bool checkPseudo = BpmSettings.CheckPseudo;
        float cbpm = 0;
        int count = 0;
        bool isPseudo = checkPseudo && CheckPseudo(floor, bpm.TileBpm, out cbpm, out count);
        if (!isPseudo) cbpm = bpm.CurrentBpm;
        float kps = cbpm / 60;
        if (isPseudo) kps *= count;

        var tw = s.ShowTimingWindow ? TimingWindowCalculator.Calculate(floor) : default;
        bool twValid = s.ShowTimingWindow && tw.Valid;
        bool twChanged = _overlay.TimingWindowChanged(tw, twValid);
        if (_bpmSnapshot.HasValue && _overlay.LastTileBpm == bpm.TileBpm && _overlay.LastCurBpm == cbpm && Math.Abs(_lastCurKps - kps) < 0.001f && !twChanged
            && !needsRender && !animated) return;
        // Publish before evaluating templates which read TileBpm / CurBpm / Kps.
        _overlay.LastTileBpm = bpm.TileBpm; _overlay.LastCurBpm = cbpm; _lastCurKps = kps;
        LastKps = kps;
        _bpmSnapshot = new BpmSnapshot(isPseudo, bpm.TileBpm, cbpm, kps, tw, twValid);
        if (s.ShowBPM) RenderBpmSnapshot(_bpmSnapshot.Value);
        else _bpmNeedsRender = true;
    }

    private void RenderBpmSnapshot(BpmSnapshot frame)
    {
        var s = Main.Settings;
        string text = BuildBpmSnapshotText(frame);
        if (_overlay.BPMText.text != text) _overlay.BPMText.text = text;
        var color = s.Colors.GetBpmColor(frame.CurrentBpm / s.BpmColorMax);
        if (_overlay.BPMText.color != color) _overlay.BPMText.color = color;
        _bpmNeedsRender = false;
    }

    internal void RefreshBpmTemplates()
    {
        if (!_bpmSnapshot.HasValue || !Main.Settings.ShowBPM) return;
        RenderBpmSnapshot(_bpmSnapshot.Value);
    }

    private string BuildBpmSnapshotText(BpmSnapshot frame)
    {
        var s = Main.Settings;
        string hex = s.Colors.GetBpmHex(frame.TileBpm / s.BpmColorMax, true);
        string prefix = frame.IsPseudo ? $"<color=#{s.Colors.GetBpmHex(frame.Kps * 60 / s.BpmColorMax, true)}>" : "";
        string suffix = frame.IsPseudo ? "</color>" : "";
        string text = Overlay.BuildBpmText(s.BpmLineOrder, hex, s, frame.TileBpm, frame.CurrentBpm, frame.Kps,
            prefix, suffix, _overlay.BpmTemplateScopes);
        if (s.ShowTimingWindow && frame.WindowValid) text += _overlay.BuildTimingWindowLines(frame.Window);
        return text;
    }
}
