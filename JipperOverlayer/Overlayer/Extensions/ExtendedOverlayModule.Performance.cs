using JipperOverlayer.Overlayer.Tags;
using UnityEngine;

namespace JipperOverlayer.Overlayer.ExtendedOverlay;

public partial class ExtendedOverlayModule
{
    private float _fpsTime;

    /// <summary>内置 FPS 行的最近一次采样；{Fps} tag 独立读取 FpsTracker。</summary>
    internal float LastFps;

    public void UpdateFPS(float deltaTime)
    {
        var s = Main.Settings;
        if (deltaTime > 0f) LastFps = 1f / deltaTime;
        if (!s.ShowFPS || !_overlay.GameObject.activeSelf || (_fpsTime += deltaTime) < s.FPSRefreshRate) return;
        _fpsTime %= s.FPSRefreshRate;
        if (TemplateEngine.TryApply(s.Labels.FpsTemplate, FPSText, 0, Color.white, refreshOnTick: false)) return;
        Overlay._textSb.Clear();
        Overlay._textSb.Append("<color=white>");
        Overlay._textSb.Append(s.Labels.FPS);
        Overlay._textSb.Append(s.Labels.FPSSeparator);
        Overlay._textSb.Append("</color>");
        LastFps = 1f / deltaTime;
        Overlay._textSb.Append((1f / deltaTime).ToString($"F{DecimalPrecision}"));
        FPSText.text = Overlay._textSb.ToString();
        FPSText.color = s.Colors.JFps;
    }
}
