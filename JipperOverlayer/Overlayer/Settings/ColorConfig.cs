using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace JipperOverlayer.Overlayer;

public class ColorConfig
{
    /// <summary>颜色文件 schema。0 = 旧文件（alpha==0 的兼容迁移只做一次）。</summary>
    public int SchemaVersion;
    public ColorPerDictionary Progress = new([(0f, Color.white), (1f, new Color(0.8745f, 0.7098f, 1f))]);
    public ColorPerDictionary Accuracy = new([(0.98f, Color.magenta), (1f, Color.white)], new Color(1, 0.8549f, 0));
    public ColorPerDictionary XAccuracy = new([(0.98f, Color.magenta), (1f, Color.white)], new Color(1, 0.8549f, 0));
    public ColorPerDictionary MusicTime = new([(1f, Color.white)]);
    public ColorPerDictionary MapTime = new([(1f, Color.white)]);
    public ColorPerDictionary XScore = new([(0.98f, Color.white), (1f, Color.white)], new Color(1, 0.8549f, 0));
    public ColorPerDictionary Best = new([(0f, Color.white), (1f, new Color(0.8745f, 0.7098f, 1f))]);
    public ColorPerDictionary Bpm = new([(0f, Color.white), (1f, Color.magenta)]);
    public ColorPerDictionary Combo = new([(0f, new Color(0.8745f, 0.7098f, 1f)), (1f, new Color(0.7176f, 0.3490f, 1f))]);
    public ColorPerDictionary ProgressBar = new([(1f, new Color(0.9216f, 0.8039f, 0.9765f))]);
    public ColorPerDictionary ProgressBarBackground = new([(1f, Color.white)]);
    public ColorPerDictionary ProgressBarBorder = new([(1f, Color.black)]);

    // Extended overlay colors — gradients
    public ColorPerDictionary JCombo = new([(0f, Color.red), (0.2f, new Color(0.9882f, 1, 0.302f)), (1f, new Color(0.3725f, 1, 0.3119f))]);
    public ColorPerDictionary JDeath = new([(0f, Color.red), (1f, Color.green)]);
    public ColorPerDictionary JTiming = new([(0f, Color.red), (1f, Color.green)]);
    /// <summary>判定条旁「本次敲击误差」文本的渐变（issue #6）。与 JTiming 分开，便于单独调色。</summary>
    public ColorPerDictionary JHitOffset = new([(0f, Color.red), (1f, Color.green)]);

    // Extended overlay colors — single
    public ColorCache JStateWaiting = new(Color.white);
    public ColorCache JStateAutoTile = new(new Color(1, 0.5f, 0));
    public ColorCache JStateAuto = new(new Color(0.1058824f, 1f, 0));
    public ColorCache JStatePerfectPlay = new(new Color(1, 0.8549f, 0));
    public ColorCache JStateComplete = new(Color.white);
    public ColorCache JStateClear = new(Color.white);
    public ColorCache JStateNoMiss = new(Color.white);
    public ColorCache JStatePerfectionist = new(Color.white);
    public ColorCache JFps = new(Color.white);
    public ColorCache JAuthor = new(Color.white);
    public ColorCache JStart = new(Color.white);

    public Color GetProgressColor(float t) { return Progress.GetColor(t); }
    public string GetProgressHex(float t, bool alpha = false) { return Progress.GetHex(t, alpha); }
    public string GetBpmHex(float t, bool alpha = false) { return Bpm.GetHex(t, alpha); }
    public Color GetXScoreColor(float t)
        => t >= 1 ? SettingsGold : XScore.GetColor(t);
    public string GetXScoreHex(float t, bool alpha = true)
        => t >= 1 ? ColorUtility.ToHtmlStringRGBA(SettingsGold) : XScore.GetHex(t, alpha);
    public string GetAccuracyHex(float t, bool perfect, bool alpha = true)
        => perfect ? ColorUtility.ToHtmlStringRGBA(SettingsGold) : Accuracy.GetHex(t, alpha);
    public string GetXAccuracyHex(float t, bool perfect, bool alpha = true)
        => perfect ? ColorUtility.ToHtmlStringRGBA(SettingsGold) : XAccuracy.GetHex(t, alpha);
    private static readonly Color SettingsGold = new(1, 0.8549f, 0);
    public void EnsureSorted() {
        Progress.EnsureSorted(); Accuracy.EnsureSorted(); XAccuracy.EnsureSorted();
        MusicTime.EnsureSorted(); MapTime.EnsureSorted(); Best.EnsureSorted(); XScore.EnsureSorted();
        Bpm.EnsureSorted(); Combo.EnsureSorted(); ProgressBar.EnsureSorted();
        ProgressBarBackground.EnsureSorted(); ProgressBarBorder.EnsureSorted();
        JCombo.EnsureSorted(); JDeath.EnsureSorted(); JTiming.EnsureSorted(); JHitOffset.EnsureSorted();
    }

    /// <summary>把所有颜色恢复到出厂默认值（保留 _original 指向默认值，后续 R 仍可回到同一值）。</summary>
    public void ResetAll()
    {
        Progress.Reset(); Accuracy.Reset(); XAccuracy.Reset();
        MusicTime.Reset(); MapTime.Reset(); XScore.Reset(); Best.Reset();
        Bpm.Reset(); Combo.Reset();
        ProgressBar.Reset(); ProgressBarBackground.Reset(); ProgressBarBorder.Reset();
        JCombo.Reset(); JDeath.Reset(); JTiming.Reset(); JHitOffset.Reset();
        JStateWaiting.Reset(); JStateAutoTile.Reset(); JStateAuto.Reset(); JStatePerfectPlay.Reset();
        JStateComplete.Reset(); JStateClear.Reset(); JStateNoMiss.Reset(); JStatePerfectionist.Reset();
        JFps.Reset(); JAuthor.Reset(); JStart.Reset();
        EnsureSorted();
        Save();
    }

    /// <summary>把 baseColor 的色相套用到所有已配置颜色（保留各自 S/V），用于“套用到所有”。</summary>
    public void ApplyHueToAll(Color baseColor)
    {
        Progress.ApplyBaseColor(baseColor); Accuracy.ApplyBaseColor(baseColor); XAccuracy.ApplyBaseColor(baseColor);
        MusicTime.ApplyBaseColor(baseColor); MapTime.ApplyBaseColor(baseColor); XScore.ApplyBaseColor(baseColor, includePerfectColor: false); Best.ApplyBaseColor(baseColor);
        Bpm.ApplyBaseColor(baseColor); Combo.ApplyBaseColor(baseColor);
        ProgressBar.ApplyBaseColor(baseColor); ProgressBarBackground.ApplyBaseColor(baseColor); ProgressBarBorder.ApplyBaseColor(baseColor);
        JCombo.ApplyBaseColor(baseColor); JDeath.ApplyBaseColor(baseColor); JTiming.ApplyBaseColor(baseColor); JHitOffset.ApplyBaseColor(baseColor);
        JStateWaiting.ApplyHue(baseColor); JStateAutoTile.ApplyHue(baseColor); JStateAuto.ApplyHue(baseColor); JStatePerfectPlay.ApplyHue(baseColor);
        JStateComplete.ApplyHue(baseColor); JStateClear.ApplyHue(baseColor); JStateNoMiss.ApplyHue(baseColor); JStatePerfectionist.ApplyHue(baseColor);
        JFps.ApplyHue(baseColor); JAuthor.ApplyHue(baseColor); JStart.ApplyHue(baseColor);
        Save();
    }

    void BackfillOriginals()
    {
        ColorPerDictionary.Setup(ref Progress, [(0f, Color.white), (1f, new Color(0.8745f, 0.7098f, 1f))]);
        ColorPerDictionary.Setup(ref Accuracy, [(0.98f, Color.magenta), (1f, Color.white)], new Color(1, 0.8549f, 0));
        ColorPerDictionary.Setup(ref XAccuracy, [(0.98f, Color.magenta), (1f, Color.white)], new Color(1, 0.8549f, 0));
        ColorPerDictionary.Setup(ref MusicTime, [(1f, Color.white)]);
        ColorPerDictionary.Setup(ref MapTime, [(1f, Color.white)]);
        ColorPerDictionary.Setup(ref XScore, [(0.98f, Color.white), (1f, Color.white)], new Color(1, 0.8549f, 0));
        ColorPerDictionary.Setup(ref Best, [(0f, Color.white), (1f, new Color(0.8745f, 0.7098f, 1f))]);
        ColorPerDictionary.Setup(ref Bpm, [(0f, Color.white), (1f, Color.magenta)]);
        ColorPerDictionary.Setup(ref Combo, [(0f, new Color(0.8745f, 0.7098f, 1f)), (1f, new Color(0.7176f, 0.3490f, 1f))]);
        ColorPerDictionary.Setup(ref ProgressBar, [(1f, new Color(0.9216f, 0.8039f, 0.9765f))]);
        ColorPerDictionary.Setup(ref ProgressBarBackground, [(1f, Color.white)]);
        ColorPerDictionary.Setup(ref ProgressBarBorder, [(1f, Color.black)]);
        ColorPerDictionary.Setup(ref JCombo, [(0f, Color.red), (0.2f, new Color(0.9882f, 1, 0.302f)), (1f, new Color(0.3725f, 1, 0.3119f))]);
        ColorPerDictionary.Setup(ref JDeath, [(0f, Color.red), (1f, Color.green)]);
        ColorPerDictionary.Setup(ref JTiming, [(0f, Color.red), (1f, Color.green)]);
        ColorPerDictionary.Setup(ref JHitOffset, [(0f, Color.red), (1f, Color.green)]);
        ColorCache.Setup(ref JStateWaiting, Color.white);
        ColorCache.Setup(ref JStateAutoTile, new Color(1, 0.5f, 0));
        ColorCache.Setup(ref JStateAuto, new Color(0.1058824f, 1f, 0));
        ColorCache.Setup(ref JStatePerfectPlay, new Color(1, 0.8549f, 0));
        ColorCache.Setup(ref JStateComplete, Color.white);
        ColorCache.Setup(ref JStateClear, Color.white);
        ColorCache.Setup(ref JStateNoMiss, Color.white);
        ColorCache.Setup(ref JStatePerfectionist, Color.white);
        ColorCache.Setup(ref JFps, Color.white);
        ColorCache.Setup(ref JAuthor, Color.white);
        ColorCache.Setup(ref JStart, Color.white);
    }
    public Color GetAccuracyColor(float t, bool perfect) { return perfect ? new Color(1, 0.8549f, 0) : Accuracy.GetColor(t); }
    public Color GetXAccuracyColor(float t, bool perfect) { return perfect ? new Color(1, 0.8549f, 0) : XAccuracy.GetColor(t); }
    public Color GetMusicTimeColor(float t) { return MusicTime.GetColor(t); }
    public Color GetMapTimeColor(float t) { return MapTime.GetColor(t); }
    public Color GetBestColor(float t) { return Best.GetColor(t); }
    public Color GetBpmColor(float t) { return Bpm.GetColor(t); }
    public Color GetComboColor(float t) { return Combo.GetColor(t); }
    public Color GetProgressBarColor(float t) { return ProgressBar.GetColor(t); }
    public Color GetProgressBarBackgroundColor(float t) { return ProgressBarBackground.GetColor(t); }
    public Color GetProgressBarBorderColor(float t) { return ProgressBarBorder.GetColor(t); }

    public void Save()
    {
        if (!Settings.SaveProfileFor(this)) return;
        try
        {
            SchemaVersion = 1;
            Loader.WriteAllTextAtomic(Path.Combine(Loader.ModPath, "colors.json"), JsonConvert.SerializeObject(this, Formatting.Indented));
        }
        catch (Exception e) { Loader.Warning($"Save colors failed: {e.Message}"); }
    }

    internal void Normalize()
    {
        EnsureSorted();
        EnsureDefaults();
        BackfillOriginals();
        if (SchemaVersion < 1) { MigrateLegacyAlphaDefaults(); SchemaVersion = 1; }
    }

    void EnsureDefaults()
    {
        if (JStateWaiting == null) JStateWaiting = new(Color.white);
        if (JStateAutoTile == null) JStateAutoTile = new(new Color(1, 0.5f, 0));
        if (JStateAuto == null) JStateAuto = new(new Color(0.1058824f, 1f, 0));
        if (JStatePerfectPlay == null) JStatePerfectPlay = new(new Color(1, 0.8549f, 0));
        if (JStateComplete == null) JStateComplete = new(Color.white);
        if (JStateClear == null) JStateClear = new(Color.white);
        if (JStateNoMiss == null) JStateNoMiss = new(Color.white);
        if (JStatePerfectionist == null) JStatePerfectionist = new(Color.white);
        if (JFps == null) JFps = new(Color.white);
        if (JAuthor == null) JAuthor = new(Color.white);
        if (JStart == null) JStart = new(Color.white);
        if (JHitOffset == null) JHitOffset = new([(0f, Color.red), (1f, Color.green)]);
        JStateWaiting.Sanitize(); JStateAutoTile.Sanitize(); JStateAuto.Sanitize();
        JStatePerfectPlay.Sanitize(); JStateComplete.Sanitize(); JStateClear.Sanitize();
        JStateNoMiss.Sanitize(); JStatePerfectionist.Sanitize(); JFps.Sanitize();
        JAuthor.Sanitize(); JStart.Sanitize();
    }

    void MigrateLegacyAlphaDefaults()
    {
        if (JStateWaiting.a == 0) JStateWaiting = new(Color.white);
        if (JStateAutoTile.a == 0) JStateAutoTile = new(new Color(1, 0.5f, 0));
        if (JStateAuto.a == 0) JStateAuto = new(new Color(0.1058824f, 1f, 0));
        if (JStatePerfectPlay.a == 0) JStatePerfectPlay = new(new Color(1, 0.8549f, 0));
        if (JStateComplete.a == 0) JStateComplete = new(Color.white);
        if (JStateClear.a == 0) JStateClear = new(Color.white);
        if (JStateNoMiss.a == 0) JStateNoMiss = new(Color.white);
        if (JStatePerfectionist.a == 0) JStatePerfectionist = new(Color.white);
        if (JFps.a == 0) JFps = new(Color.white);
        if (JAuthor.a == 0) JAuthor = new(Color.white);
        if (JStart.a == 0) JStart = new(Color.white);
    }

    public static ColorConfig Load()
    {
        string path = Path.Combine(Loader.ModPath, "colors.json");
        if (File.Exists(path))
        {
            try { return ReadColorFile(path); }
            catch (Exception e) { Loader.Warning($"Load colors failed: {e.Message}"); }
        }
        string backup = path + ".bak";
        if (File.Exists(backup))
        {
            try { return ReadColorFile(backup); }
            catch (Exception e) { Loader.Warning($"Load colors backup failed: {e.Message}"); }
        }
        return new ColorConfig { SchemaVersion = 1 };
    }

    static ColorConfig ReadColorFile(string path)
    {
        var jsonSettings = new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace };
        var cc = JsonConvert.DeserializeObject<ColorConfig>(File.ReadAllText(path), jsonSettings);
        if (cc == null) throw new InvalidDataException("colors.json is empty");
        bool migrate = cc.SchemaVersion < 1;
        cc.Normalize();
        // alpha==0 的兼容修复只针对没有 schema 的旧文件执行一次；迁移后
        // 用户明确设置的透明色会正常持久化。
        if (migrate) cc.Save();
        return cc;
    }
}
