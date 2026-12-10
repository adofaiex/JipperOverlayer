using System;
using System.Collections.Generic;
using JipperOverlayer.Overlayer.Tags;
using JipperOverlayer.Overlayer.Util;
using TMPro;
using UnityEngine;

namespace JipperOverlayer.Overlayer.ExtendedOverlay;

// 原「扩展叠加层」的承载模块。总开关移除后它常驻运行，负责：
//   1. 六个扩展文本（FPS/Author/State/Death/Start/Timing）的创建、布局与更新
//   2. 统一的栈式布局（全部 18 个可栈排元素，顺序见 Settings.ExtendedDisplayOrder）
//   3. BPM（含伪 BPM 检测）与时间文本的统一更新实现
// 各功能由独立设置开关控制，可与普通模式任意搭配。
public partial class ExtendedOverlayModule
{
    private readonly Overlay _overlay;

    public TextMeshProUGUI FPSText, AuthorText, StateText, DeathText, StartText, TimingText;
    // V1.1.6 新增：Timing 平均行、XScore、三个潜力值文本
    public TextMeshProUGUI AvgTimingText, XScoreText, PotentialAccuracyText, PotentialXAccuracyText, PotentialXScoreText;
    public readonly List<TextMeshProUGUI> ExtraTexts = new();

    private bool _purePerfect;
    private bool _perToCom;
    private int _lastMusicTimeTick = -1;
    private int _lastMapTimeTick = -1;
    private float _lastMapTotalTime = -1f;
    private float _lastMusicTimeSeen = -1f;
    private bool _musicStopped;
    private (float Elapsed, float Total)? _musicTimeSample, _mapTimeSample;
    private enum MusicSource { Missing, NoClip, WithClip }
    private MusicSource _musicSource;
    public int DecimalPrecision = 2;

    private static System.Reflection.PropertyInfo _authorProperty;
    private static object _authorSource;

    /// <summary>扩展叠加层下连击标题是否已切换为备用文本（非完美命中后）。</summary>
    public bool IsAltComboTitle => _perToCom;

    public ExtendedOverlayModule(Overlay overlay)
    {
        _overlay = overlay;
    }

    public void InitializeExtraTexts()
    {
        _overlay.SetupMainText("FPS", ref FPSText);
        _overlay.SetupMainText("Author", ref AuthorText);
        _overlay.SetupMainText("State", ref StateText);
        _overlay.SetupMainText("Death", ref DeathText);
        _overlay.SetupMainText("Start", ref StartText);
        _overlay.SetupMainText("Timing", ref TimingText);
        _overlay.SetupMainText("AvgTiming", ref AvgTimingText);
        _overlay.SetupMainText("XScore", ref XScoreText);
        _overlay.SetupMainText("PotAccuracy", ref PotentialAccuracyText);
        _overlay.SetupMainText("PotXAccuracy", ref PotentialXAccuracyText);
        _overlay.SetupMainText("PotXScore", ref PotentialXScoreText);
        _overlay.DeathText = DeathText;
        _overlay.StateText = StateText;
        ExtraTexts.AddRange([FPSText, AuthorText, StateText, DeathText, StartText, TimingText,
            AvgTimingText, XScoreText, PotentialAccuracyText, PotentialXAccuracyText, PotentialXScoreText]);
    }

    // ===== Extra Update Methods =====

    public void UpdateAuthor()
    {
        var s = Main.Settings;
        if (!s.ShowAuthor || !_overlay.GameObject.activeSelf) return;
        if (TemplateEngine.TryApply(s.Labels.AuthorTemplate, AuthorText)) return;
        var ld = scnGame.instance?.levelData;
        if (!ReferenceEquals(_authorSource, ld))
        {
            _authorSource = ld;
            _authorProperty = ld?.GetType().GetProperty("author",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        }
        string author = CurrentAuthor();
        AuthorText.text = $"<color=white>{s.Labels.Author}{s.Labels.AuthorSeparator}</color>{author}";
    }

    /// <summary>当前关卡作者（缓存反射；无 levelData 时返回空串）。{Author} tag 复用同一结果。</summary>
    internal string CurrentAuthor()
    {
        var ld = scnGame.instance?.levelData;
        if (!ReferenceEquals(_authorSource, ld))
        {
            _authorSource = ld;
            _authorProperty = ld?.GetType().GetProperty("author",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        }
        return _authorProperty?.GetValue(ld) as string ?? "";
    }

    public void UpdateColors()
    {
        if (!_overlay.GameObject.activeSelf) return;
        var c = Main.Settings.Colors;
        if (FPSText) FPSText.color = c.JFps;
        if (AuthorText) AuthorText.color = c.JAuthor;
        if (StartText) StartText.color = c.JStart;
    }

    public void UpdateState()
    {
        _overlay.OverlayTextManager?.UpdateState(_overlay, _purePerfect);
    }

    public void CheckPurePerfect()
    {
        _purePerfect = _overlay.OverlayTextManager?.CheckPurePerfect(_overlay) ?? true;
    }

    public void UpdateDeath()
    {
        _overlay.OverlayTextManager?.UpdateDeath(_overlay);
    }

    public void UpdateStart()
    {
        if (_overlay.StartTile == GameRefs.CurrentSeqID) RefreshStart();
    }

    internal void RefreshStart()
    {
        var s = Main.Settings;
        if (!s.ShowStart || !_overlay.GameObject.activeSelf || _overlay.StartTile <= 0) return;
        if (TemplateEngine.TryApply(s.Labels.StartTemplate, StartText)) return;
        StartText.text = $"<color=white>{s.Labels.Start}{s.Labels.StartSeparator}</color>{_overlay.StartTile} ({Math.Round(_overlay.StartProgress * 100, DecimalPrecision)}%)";
        StartText.color = s.Colors.JStart;
    }

    internal void InvalidateTimeCaches()
    {
        _lastMusicTimeTick = -1;
        _lastMapTimeTick = -1;
        _lastMapTotalTime = -1f;
        _lastMusicTimeSeen = -1f;
        _musicStopped = false;
    }

    internal void DirtyTextCaches()
    {
        InvalidateTimeCaches();
        _pseudoFloor = -1;
    }

    // ===== Overridden Update Methods =====

    // 时间格式跟随独立开关：TimeDecimals 决定是否带一位小数（原 扩展叠加层行为）
    private static string FmtTime(float time, bool hour)
        => Main.Settings.TimeDecimals
            ? TimeFormatter.FormatWithDecimals(time, hour)
            : TimeFormatter.Format(time, hour);

    private static MusicSource DescribeMusic(AudioSource song) => song is null ? MusicSource.Missing
        : song.clip == null ? MusicSource.NoClip : MusicSource.WithClip;

    private static bool UseMapTime(MusicSource source, Settings settings)
        => source == MusicSource.Missing || (source == MusicSource.NoClip && settings.ShowMapTimeIfNotMusic);

    internal void RefreshTime()
    {
        if (!_overlay.GameObject.activeSelf) return;
        if (!_overlay.IsDeath)
        {
            UpdateTime();
            return;
        }

        var s = Main.Settings;
        bool mapFallback = s.ShowMusicTime && UseMapTime(_musicSource, s);
        if (s.ShowMusicTime && !mapFallback && _musicTimeSample is { } music)
            RenderMusicTime(music.Elapsed, music.Total);
        if ((s.ShowMapTime || mapFallback) && _mapTimeSample is { } map)
            RenderMapTime(map.Elapsed, map.Total, mapFallback);
    }

    public void UpdateTime()
    {
        if (!_overlay.GameObject.activeSelf || _overlay.IsDeath) return;
        bool requireMusicToMap = false;
        var s = Main.Settings;

        // --- Music Time ---
        if (s.ShowMusicTime)
        {
            var audioSrc = GameRefs.Song as AudioSource;
            _musicSource = DescribeMusic(audioSrc);
            requireMusicToMap = UseMapTime(_musicSource, s);
            if (!requireMusicToMap)
            {
                float time = audioSrc.time;
                if (float.IsNaN(time) || float.IsInfinity(time) || time < 0) time = 0;
                var clip = audioSrc.clip;
                float totalTime = clip != null && clip.length > 0 ? clip.length : 0;

                // Fallback: when song has no clip, use map total time
                if (totalTime <= 0)
                {
                    var floors = GameRefs.LevelMaker?.listFloors;
                    if (floors != null && floors.Count > 0)
                        totalTime = (float)floors[floors.Count - 1].entryTime;
                }

                // Throttle: update at ~10fps to avoid per-frame song.time access.
                // 这里不能用 return：地图时间可能与音乐时间不同步，且 ShowMapTime
                // 还会在下面独立更新；提前返回会让它最多等到下一次音乐时间 tick。
                int curTick = (int)(time * 10);
                if (!_musicStopped && _lastMusicTimeTick != curTick)
                {
                    _lastMusicTimeTick = curTick;

                    bool suppressWrite = false;
                    if (time > 0) _overlay.SongPlaying = true;
                    else if (_overlay.SongPlaying)
                    {
                        // 只有「上一时刻接近末尾 → 归零」才是播放完毕；
                        // 死亡/重开时音频被游戏归零属于从中间跳变，
                        // 不能显示成“播放完毕”，也不能改写为 0:00。
                        bool naturalEnd = totalTime > 0 && _lastMusicTimeSeen >= 0f
                            && _lastMusicTimeSeen >= totalTime - 0.5f;
                        _musicStopped = true;
                        if (naturalEnd) time = totalTime;
                        else suppressWrite = true;
                    }
                    _lastMusicTimeSeen = time;

                    if (!suppressWrite)
                    {
                        _musicTimeSample = (time, totalTime);
                        RenderMusicTime(time, totalTime);
                    }
                }
            }
        }

        // --- Map Time (with music-time fallback when song has no clip) ---
        if (s.ShowMapTime || requireMusicToMap)
        {
            float time = (float)(GameRefs.ConductorAddoffset + GameRefs.ConductorSongpositionMinusi);
            if (float.IsNaN(time) || float.IsInfinity(time)) time = 0;
            var floors = GameRefs.LevelMaker?.listFloors;
            if (floors == null || floors.Count == 0) return;
            float totalTime = (float)floors[floors.Count - 1].entryTime;
            if (time < 0) time = 0;
            else if (time > totalTime) time = totalTime;
            // 地图时间同样限制到约 10Hz；否则 OverlayMono 每帧都会拼接字符串并
            // 触发 TMP 重建。总时长变化时强制刷新，避免地图数据热切换后显示旧总时长。
            int mapTick = (int)(time * 10);
            if (mapTick == _lastMapTimeTick && Math.Abs(totalTime - _lastMapTotalTime) < 0.001f) return;
            _lastMapTimeTick = mapTick;
            _lastMapTotalTime = totalTime;
            if (!s.ShowMusicTime) _musicSource = DescribeMusic(GameRefs.Song as AudioSource);
            _mapTimeSample = (time, totalTime);
            RenderMapTime(time, totalTime, requireMusicToMap);
        }
    }

    private void RenderMusicTime(float time, float totalTime)
    {
        var s = Main.Settings;
        if (ApplyTimeTemplate(s.Labels.MusicTimeTemplate, _overlay.TimeText, time, totalTime, music: true)) return;
        bool hourNeed = totalTime >= 3600;
        _overlay.MusicTimeCache ??= FmtTime(totalTime, hourNeed);
        string timeStr = time == totalTime ? _overlay.MusicTimeCache : FmtTime(time, hourNeed);
        _overlay.TimeText.text = $"{_overlay._musicTimeLabel}{timeStr}~{_overlay.MusicTimeCache}";
        _overlay.TimeText.color = totalTime > 0 ? s.Colors.GetMusicTimeColor(time / totalTime) : Color.white;
    }

    private void RenderMapTime(float time, float totalTime, bool musicFallback)
    {
        var s = Main.Settings;
        bool hourNeed = totalTime >= 3600;
        _overlay.MapTimeCache ??= FmtTime(totalTime, hourNeed);
        string timeStr = time == totalTime ? _overlay.MapTimeCache : FmtTime(time, hourNeed);
        string text = $"{_overlay._mapTimeLabel}{timeStr}~{_overlay.MapTimeCache}";
        if (s.ShowMapTime && !ApplyTimeTemplate(s.Labels.MapTimeTemplate, _overlay.MapTimeText, time, totalTime, music: false))
        {
            _overlay.MapTimeText.text = text;
            _overlay.MapTimeText.color = totalTime > 0 ? s.Colors.GetMapTimeColor(time / totalTime) : Color.white;
        }
        if (musicFallback && !ApplyTimeTemplate(s.Labels.MusicTimeTemplate, _overlay.TimeText, time, totalTime, music: true))
        {
            _overlay.TimeText.text = text;
            _overlay.TimeText.color = totalTime > 0 ? s.Colors.GetMusicTimeColor(time / totalTime) : Color.white;
        }
    }

    private static bool ApplyTimeTemplate(string template, TextMeshProUGUI text, float time, float total, bool music)
    {
        if (string.IsNullOrEmpty(template)) return TemplateEngine.TryApply(template, text);
        bool hour = total >= 3600;
        object ReadSample(string name) => name switch
        {
            "MusicTime" when music => FmtTime(time, hour),
            "MusicTotal" when music => FmtTime(total, hour),
            "MusicSeconds" when music => Math.Round(time, 4),
            "MusicTotalSeconds" when music => Math.Round(total, 4),
            "MapTime" when !music => FmtTime(time, hour),
            "MapTotal" when !music => FmtTime(total, hour),
            "MapSeconds" when !music => Math.Round(time, 4),
            "MapTotalSeconds" when !music => Math.Round(total, 4),
            _ => null,
        };
        return TemplateEngine.TryApply(template, text, 0, Color.white, readSample: ReadSample);
    }

    public Color UpdateComboColor(int combo)
    {
        if (_purePerfect) return Main.Settings.Colors.JStatePerfectPlay;
        int too = _overlay.OverlayTextManager?.GetTooJudgement(_overlay) ?? 0;
        float value = (float)combo / (GameRefs.CurrentSeqID - _overlay.StartTile + too + 1) * 2;
        if (value > 1) value = 1;
        return Main.Settings.Colors.JCombo.GetColor(value);
    }

    public void OnNonPerfectHit()
    {
        if (_perToCom) return;
        _overlay.ComboTitle.text = Main.Settings.Labels.ComboTitleAlt;
        _perToCom = true;
    }

    // ===== Show / Hide Hooks =====

    public void OnShow(int floor)
    {
        _perToCom = false; _purePerfect = true; ResetBpmState();
        // checkpoint 重试通常直接再次调用 scnGame.Play -> Overlay.Show，而不会经过
        // OnHide。若只把 sum 清零而保留旧样本，SetupLocation 会把旧样本与新命中混算，
        // 导致平均时机在重试后失真。这里按一次新 run 完整重置统计。
        _timings = null;
        _timingsSum = 0;
        _lastTiming = 0;
        _musicTimeSample = _mapTimeSample = null;
        _musicSource = MusicSource.Missing;
        InvalidateTimeCaches();
        _authorSource = null;
        _authorProperty = null;
        if (GameRefs.CheckpointsUsed == 0) _overlay.ComboTitle.text = Main.Settings.Labels.ComboTitle;
    }

    public void OnHide()
    {
        _timings = null;
        _timingsSum = 0;
        _musicTimeSample = _mapTimeSample = null;
        _musicSource = MusicSource.Missing;
    }

    // ===== Pseudo-BPM Detection =====

    private bool CheckPseudo(scrFloor curFloor, float bpm, out float cbpm, out int count)
    {
        if (bpm < 200 || !scnGame.instance) { cbpm = count = 0; return false; }
        double allAngle = 0;
        double maxAngle = bpm < 400 ? 0.5236 : 1.0472;
        scrFloor floor = curFloor;
        int midSpin = 0;
        while (floor.nextfloor != null)
        {
            if (floor.midSpin) { floor = floor.nextfloor; midSpin++; continue; }
            double angle = floor.angleLength;
            allAngle += angle;
            if (allAngle > maxAngle && (bpm < 600 || allAngle - angle > 1e-14 || !Check90(angle)))
            {
                if (angle < maxAngle && Math.Abs(angle - (floor.prevfloor?.angleLength ?? 0)) < 1e-14)
                {
                    float speed = floor.speed;
                    do { floor = floor.nextfloor; }
                    while (floor != null && floor.prevfloor != null && Math.Abs(floor.angleLength - floor.prevfloor.angleLength) < 1e-14 && Math.Abs(speed - floor.speed) < 1e-14);
                    // 同角度/同速度序列可能一直延伸到最后一格，floor 会变成 null；
                    // 旧代码紧接着读 floor.seqID，尾部伪 BPM 检测会抛 NRE。
                    if (floor == null)
                    {
                        _pseudoFloor = curFloor.seqID;
                        cbpm = count = 0;
                        return false;
                    }
                    _pseudoFloor = floor.seqID - 1;
                    cbpm = count = 0; return false;
                }
                break;
            }
            floor = floor.nextfloor;
        }
        if (Check90(curFloor.angleLength))
        {
            int c2 = 0;
            scrFloor f2 = curFloor;
            if (f2.midSpin) f2 = f2.nextfloor;
            while (c2 < 3 && f2 != null && Check90(f2.angleLength)) { c2++; f2 = f2.nextfloor; if (f2?.midSpin == true) f2 = f2.nextfloor; }
            if (c2 < 3)
            {
                f2 = curFloor;
                if (f2.midSpin) f2 = f2.prevfloor;
                while (c2 < 3 && f2 != null && Check90(f2.angleLength)) { c2++; f2 = f2.prevfloor; if (f2?.midSpin == true) f2 = f2.prevfloor; }
            }
            if (c2 >= 3) { cbpm = count = 0; return false; }
        }
        count = floor.seqID - curFloor.seqID + 1 - midSpin;
        if (count <= 1) { cbpm = 0; return false; }
        cbpm = floor.nextfloor != null ? (float)(60 / (floor.nextfloor.entryTime - curFloor.entryTime)) : (float)(60 / (floor.entryTime - curFloor.entryTime + 60 / bpm));
        cbpm *= GameRefs.SongPitch;
        _pseudoFloor = floor.seqID;
        return true;
    }

    private static bool Check90(double angle) => Math.Abs(angle - 1.57079642638564) < 1e-14;
}
