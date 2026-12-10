using JipperOverlayer.Overlayer.ExtendedOverlay;
using JipperOverlayer.Overlayer.Util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using JipperOverlayer.Overlayer.Tags;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace JipperOverlayer.Overlayer;

public partial class Overlay
{
    public static Overlay Instance;
    public IOverlayTextManager OverlayTextManager;
    public GameObject GameObject;
    public Canvas Canvas;
    internal bool TimeDisplayNeeded => Main.Settings != null
        && (Main.Settings.ShowMusicTime || Main.Settings.ShowMapTime);
    public TextMeshProUGUI ProgressText;
    public TextMeshProUGUI AccuracyText;
    public TextMeshProUGUI XAccuracyText;
    public TextMeshProUGUI TimeText;
    public TextMeshProUGUI MapTimeText;
    public TextMeshProUGUI CheckpointText;
    public TextMeshProUGUI AttemptText;
    public TextMeshProUGUI BestText;
    /// <summary>判定条旁的本次敲击误差文本（issue #6）。独立于主栈，由 ExtendedOverlayModule
    /// 在 UpdateTiming 里同步刷新，避免与左上角的主栈 Timing 行重复占用栈位。</summary>
    public TextMeshProUGUI HitOffsetText;
    public RectTransform ComboTransform;
    public TextMeshProUGUI ComboTitle;
    public TextMeshProUGUI ComboText;
    public RectTransform ComboTextTransform;
    internal RectTransform _comboTitleTransform;
    // 连击数字「文本框高度 / 字号」的比例。TMP 的 preferredHeight 随字号线性变化，
    // 量一次就能换算出任意字号下的半字高，用于把标题贴到数字顶边。
    private float _comboValHeightRatio;
    // 参考实现的正向偏移 43.505 = 87.01 / 2 是 fontSize 78 时的一半字高，
    // 量不到实际高度时用它兜底，保证不同默认字号下也不会陷进数字里。
    private const float ComboDefaultHeightRatio = 87.01f / 78f;
    public TextMeshProUGUI BPMText;
    public TextMeshProUGUI[] JudgementTexts = new TextMeshProUGUI[4];
    public TextMeshProUGUI TimingScaleText;
    public TextMeshProUGUI DeathText;   // set by ExtendedOverlayModule.InitializeExtraTexts
    public TextMeshProUGUI StateText;   // set by ExtendedOverlayModule.InitializeExtraTexts
    public ProgressBar ProgressBar;
    public static readonly Color PurePerfectColor = new(1, 0.8549019607843137f, 0);
    /// <summary>判定行组件默认底色（InitializeJudgement 与模板路径共用，保证首尾无色标签的数字一致）。</summary>
    internal static readonly Color JudgementDefaultColor = new(0.8509804f, 0.345098f, 1f);
    public int[] Hit;
    private GameObject _mainContainer;
    private GameObject _bpmObject;
    private GameObject[] _judgementObjects = new GameObject[4];
    private GameObject _comboObject;
    private GameObject _timingScaleObject;
    private GameObject _attemptObject;
    private GameObject _progressBarObject;
    private GameObject _hitOffsetObject;
    internal static scrEnableIfBeta BetaWatermark;
    internal static Vector2? BetaWatermarkOriginalPos;
    internal int LastTime = -1;
    internal int LastMapTime = -1;
    internal int StartTile;
    /// <summary>本次尝试内的最大连击（UpdateCombo 逐次记录峰值，Show 时清零）。</summary>
    internal int MaxCombo;
    public int NoCheckStartTile;
    public int[] Checkpoints;
    internal bool CheckpointsResolved;
    internal float LastTileBpm = -1;
    internal float LastCurBpm = -1;
    internal bool SongPlaying;
    public float StartProgress;
    public bool AutoOnceEnabled;
    internal bool IsDeath;
    internal string MusicTimeCache;
    internal string MapTimeCache;
    public PlayCount.Hash LastHash;
    private float _lastSavedStartProgress = -1;
    private bool _lastSavedFromStart;
    public float LastMultiplier = 1f;
    internal string _musicTimeLabel;
    internal string _mapTimeLabel;
    public ExtendedOverlayModule ExtendedOverlay;
    /// <summary>自定义文本行对应的运行时对象（与 Settings.CustomTexts 同序）。</summary>
    public readonly List<TextMeshProUGUI> CustomTexts = new();
    // Keep template state attached to the row slot when switching profiles rebuilds its TMP object.
    private readonly List<object> _customTemplateScopes = new();
    private string _customTextSignature;
    internal static readonly StringBuilder _textSb = new(256);
    private static readonly StringBuilder _judgementSb = new(128);
    private static readonly StringBuilder _attemptSb = new(64);
    private static readonly StringBuilder _bpmSb = new(128);
    private static readonly StringBuilder _comboSb = new(16);
    private static readonly StringBuilder _timingSb = new(64);
    private static readonly StringBuilder _twSb = new(64);
    private float _lastTimingScale = -1f;
    private int _lastTwP = -1, _lastTwX = -1, _lastTwGr = -1, _lastTwGd = -1;
    private bool _lastTwValid = false;
    private OverlayMono _mono;

    private static readonly IReadOnlyList<TextMeshProUGUI> _emptyTexts = Array.Empty<TextMeshProUGUI>();
    protected IReadOnlyList<TextMeshProUGUI> ExtraTexts => ExtendedOverlay?.ExtraTexts ?? _emptyTexts;

    public Overlay()
    {
        Instance = this;
        // ExtendedOverlay 模块常驻：它承载的扩展文本（FPS/Author/State/Death/Start/Timing）
        // 已拆成独立开关，不再是互斥的整体模式
        ExtendedOverlay = new ExtendedOverlayModule(this);
        GameObject = new GameObject("JipperOverlayer Overlay");
        Canvas = GameObject.AddComponent<Canvas>();
        Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = GameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        GameObject.SetActive(false);
        InitializeStatus();
        InitializeBPM();
        InitializeJudgement();
        InitializeCombo();
        InitializeProgressBar();
        InitializeTimingScale();
        InitializeAttempt();
        InitializeHitOffset();
        ExtendedOverlay?.InitializeExtraTexts();
        OnChangePlayers();
        UpdateSize();
        _mono = GameObject.AddComponent<OverlayMono>();
        _mono.Overlay = this;
        _mono.enabled = false;
        RefreshTimeLabels();
        Object.DontDestroyOnLoad(GameObject);
        // 初始 Show 由 Main.Enable 在 Harmony 补丁全部应用后执行；构造函数不再
        // 固定以 floor 0 抢先显示，否则局内启用模组会把 checkpoint 当作新地图开头。
    }

    public void OnChangePlayers()
    {
        Hit = VersionSafe.GetHitMarginsCount();
        SetupTextManager();
    }

    protected void SetupTextManager()
    {
        var s = Main.Settings;
        OverlayTextManager = VersionSafe.IsCoopMode()
            ? new OverlayTextManagerCoop(this)
            : new OverlayTextManagerNormal();
        // 全局小数位仅作用于扩展文本（FPS/开始进度）；主文本各有独立小数位设置
        ExtendedOverlay.DecimalPrecision = s.ExtendedDecimalPrecision;
    }

    protected void InitializeStatus()
    {
        var mainGo = new GameObject("Main"); _mainContainer = mainGo; var go = mainGo;
        var t = go.AddComponent<RectTransform>();
        t.SetParent(Canvas.transform);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(0, 1);
        t.anchoredPosition = new Vector2(16, -16);
        t.sizeDelta = new Vector2(456, 100);
        SetupMainText("Progress", ref ProgressText);
        SetupMainText("Accuracy", ref AccuracyText);
        SetupMainText("XAccuracy", ref XAccuracyText);
        SetupMainText("MusicTime", ref TimeText);
        SetupMainText("MapTime", ref MapTimeText);
        SetupMainText("Checkpoint", ref CheckpointText);
        SetupMainText("Best", ref BestText);
    }

    internal void SetupMainText(string name, ref TextMeshProUGUI text)
    {
        var go = new GameObject(name);
        var t = go.AddComponent<RectTransform>();
        t.SetParent(_mainContainer.transform);
        t.anchorMin = t.anchorMax = new Vector2(0, 1);
        t.sizeDelta = new Vector2(456, 30);
        text = go.AddComponent<TextMeshProUGUI>();
        text.font = AssetLoader.FontAsset;
        text.fontSize = Main.Settings?.MainFontSize ?? 25;
        ShadowManager.ApplyShadow(text);
    }

    public void SetupLocationMain()
    {
        // 统一的栈式布局：全部 18 个可栈排元素共栈、共顺序（ExtendedDisplayOrder），
        // 未启用的元素自然跳过。原 GeneralDisplayOrder 路径与 ExtendedOverlay 路径本就是同一布局。
        ExtendedOverlay.SetupLocation();
    }

    public void SetupLocationJudgement()
    {
        bool coop = VersionSafe.IsCoopMode();
        int count = coop ? Math.Min(VersionSafe.GetPlayerCount(), 4) : 1;
        for (int i = 0; i < 4; i++)
        {
            if (JudgementTexts[i] == null) continue;
            bool active = i < count;
            JudgementTexts[i].enabled = active;
            _judgementObjects[i].SetActive(active);
            if (!active) continue;
            var rt = JudgementTexts[i].rectTransform;
            rt.sizeDelta = new Vector2(1000, 30);
            rt.anchoredPosition = coop
                ? new Vector2(i % 2 == 0 ? -250 : 250, 35 - 30 * (i / 2))
                : new Vector2(0, Main.Settings.JudgementLocationUp ? 85 : 5);
            JudgementTexts[i].alignment = TextAlignmentOptions.Center;
        }
    }
    protected void InitializeBPM()
    {
        var go = new GameObject("BPM");
        var t = go.AddComponent<RectTransform>();
        t.SetParent(Canvas.transform);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(1, 1);
        t.anchoredPosition = new Vector2(-16, -16);
        t.sizeDelta = new Vector2(456, 240);
        BPMText = go.AddComponent<TextMeshProUGUI>();
        BPMText.font = AssetLoader.FontAsset;
        BPMText.alignment = TextAlignmentOptions.TopRight;
        BPMText.lineSpacing = 30;
        BPMText.fontSize = Main.Settings?.BPMFontSize ?? 25;
        ShadowManager.ApplyShadow(BPMText);
        _bpmObject = go;
    }

    private void InitializeJudgement()
    {
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject($"Judgement{i + 1}");
            var t = go.AddComponent<RectTransform>();
            t.SetParent(Canvas.transform);
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 0);
            t.sizeDelta = new Vector2(1000, 30);
            JudgementTexts[i] = go.AddComponent<TextMeshProUGUI>();
            JudgementTexts[i].font = AssetLoader.FontAsset;
            JudgementTexts[i].fontSize = Main.Settings?.JudgeFontSize ?? 25;
            JudgementTexts[i].color = new Color(0.8509804f, 0.345098f, 1);
            ShadowManager.ApplyShadow(JudgementTexts[i]);
            _judgementObjects[i] = go;
        }
        SetupLocationJudgement();
    }

    protected void InitializeCombo()
    {
        var go = new GameObject("Combo");
        var t = go.AddComponent<RectTransform>();
        t.SetParent(Canvas.transform);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 1);
        t.sizeDelta = new Vector2(300, 200);
        ComboTransform = t;

        var title = new GameObject("ComboTitle");
        t = title.AddComponent<RectTransform>();
        t.SetParent(ComboTransform);
        t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.45f);
        t.pivot = new Vector2(0.5f, 0);
        t.sizeDelta = new Vector2(300, 0);
        _comboTitleTransform = t;
        ComboTitle = title.AddComponent<TextMeshProUGUI>();
        ComboTitle.font = AssetLoader.FontAsset;
        ComboTitle.fontSize = Main.Settings?.ComboTitleFontSize ?? 40;
        ComboTitle.text = Main.Settings.Labels.ComboTitle;
        ComboTitle.alignment = TextAlignmentOptions.Center;
        var fitter = title.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ShadowManager.ApplyShadow(ComboTitle);

        var val = new GameObject("ComboValue");
        t = val.AddComponent<RectTransform>();
        t.SetParent(ComboTransform);
        t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.45f);
        t.anchoredPosition = Vector2.zero;
        t.sizeDelta = new Vector2(300, 0);
        ComboTextTransform = t;
        ComboText = val.AddComponent<TextMeshProUGUI>();
        ComboText.font = AssetLoader.FontAsset;
        ComboText.fontSize = Main.Settings?.ComboValFontSize ?? 108;
        ComboText.alignment = TextAlignmentOptions.Top;
        fitter = val.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ShadowManager.ApplyShadow(ComboText);
        _comboObject = go;
    }

    protected void InitializeProgressBar()
    {
        // 进度条改为纯代码构建（原 bundle 里的 prefab 三个 Image 都只引用 Unity 内置
        // Background 精灵，无自定义贴图，代码重建可逐字段对齐）。
        // / The progress bar is now built entirely in code: the old prefab's three Images all
        // referenced only Unity's built-in Background sprite with no custom textures, so a
        // code rebuild matches it field for field.
        var go = AssetLoader.CreateProgressBar(Canvas.transform);
        var t = go.GetComponent<RectTransform>();
        t.anchoredPosition = new Vector2(0, -10);
        ProgressBar = new ProgressBar(t);
        _progressBarObject = go;
    }

    protected void InitializeTimingScale()
    {
        var go = new GameObject("TimingScale");
        var t = go.AddComponent<RectTransform>();
        t.SetParent(Canvas.transform);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 0);
        t.sizeDelta = new Vector2(300, 30);
        TimingScaleText = go.AddComponent<TextMeshProUGUI>();
        TimingScaleText.font = AssetLoader.FontAsset;
        TimingScaleText.fontSize = Main.Settings?.TimingFontSize ?? 20;
        TimingScaleText.alignment = TextAlignmentOptions.Bottom;
        ShadowManager.ApplyShadow(TimingScaleText);
        _timingScaleObject = go;
    }

    protected void InitializeAttempt()
    {
        var go = new GameObject("Attempt");
        var t = go.AddComponent<RectTransform>();
        t.SetParent(Canvas.transform);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 0);
        t.anchoredPosition = new Vector2(310, 35);
        t.sizeDelta = new Vector2(300, 30);
        AttemptText = go.AddComponent<TextMeshProUGUI>();
        AttemptText.font = AssetLoader.FontAsset;
        AttemptText.fontSize = Main.Settings?.AttemptFontSize ?? 25;
        AttemptText.alignment = TextAlignmentOptions.BottomLeft;
        ShadowManager.ApplyShadow(AttemptText);
        _attemptObject = go;
    }

    /// <summary>判定条旁的本次敲击误差文本（issue #6）。刻意不挂进主容器：
    /// 主栈在左上角，而玩家需要的是打击瞬间贴在判定条的读数。</summary>
    protected void InitializeHitOffset()
    {
        var go = new GameObject("HitOffset");
        var t = go.AddComponent<RectTransform>();
        t.SetParent(Canvas.transform);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 0);
        t.sizeDelta = new Vector2(300, 30);
        HitOffsetText = go.AddComponent<TextMeshProUGUI>();
        HitOffsetText.font = AssetLoader.FontAsset;
        HitOffsetText.fontSize = Main.Settings?.MainFontSize ?? 25;
        HitOffsetText.alignment = TextAlignmentOptions.Center;
        ShadowManager.ApplyShadow(HitOffsetText);
        _hitOffsetObject = go;
        UpdateHitOffsetPosition();
        go.SetActive(false);
    }

    /// <summary>贴判定条摆放：默认放在判定条正上方（judge 的 anchor 在屏幕底边，
    /// 放下方会推出屏幕外）；要放下方用自定义位置偏移的 Y 负值即可。</summary>
    internal void UpdateHitOffsetPosition()
    {
        if (!_hitOffsetObject) return;
        float judgeY = Main.Settings != null && Main.Settings.JudgementLocationUp ? 85f : 5f;
        _hitOffsetObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, judgeY + 30f);
    }

    internal static float? _originalLevelNameSizeX;
    internal static Vector2? _originalLevelNamePos;
    internal static Vector3? _originalLevelNameScale;
    internal static string _originalLevelNameText;

    internal static void ResetLevelName()
    {
        var levelName = GameRefs.Controller?.txtLevelName;
        if (levelName != null)
        {
            if (_originalLevelNamePos != null)
            {
                var rt = levelName.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchoredPosition = _originalLevelNamePos.Value;
                    rt.localScale = _originalLevelNameScale ?? Vector3.one;
                    if (_originalLevelNameSizeX != null)
                        rt.sizeDelta = new Vector2(_originalLevelNameSizeX.Value, rt.sizeDelta.y);
                }
                // Restore the game's original-position reference to match.
                if (GameRefs.Controller != null)
                    GameRefs.Controller.txtLevelNameOriginalPosition = _originalLevelNamePos;
            }
            if (_originalLevelNameText != null)
                levelName.text = _originalLevelNameText;
        }
        _originalLevelNameSizeX = null;
        _originalLevelNamePos = null;
        _originalLevelNameScale = null;
        _originalLevelNameText = null;
    }

    static void ApplyLevelNamePatch()
    {
        var ln = GameRefs.Controller?.txtLevelName;
        if (ln == null) return;
        var rt = ln.GetComponent<RectTransform>();
        if (rt == null) return;

        if (_originalLevelNamePos == null)
        {
            _originalLevelNamePos = rt.anchoredPosition;
            _originalLevelNameScale = rt.localScale;
            _originalLevelNameSizeX = rt.sizeDelta.x;
            _originalLevelNameText = ln.text;
        }

        float size = Main.Settings.Size;
        rt.anchoredPosition = new Vector2(0, -20 - 7 * size);
        rt.localScale = new Vector3(0.5f * size, 0.5f * size);
        rt.sizeDelta = new Vector2(Math.Abs(_originalLevelNameSizeX.Value) * 2.5f, rt.sizeDelta.y);
        ln.text = ln.text.Replace('\n', ' ');
        // Keep the game's internal original-position reference in sync so that
        // SetDefaultText events (which compute a delta from that baseline) don't
        // yank the title back to its pre-patch position.
        if (GameRefs.Controller != null)
            GameRefs.Controller.txtLevelNameOriginalPosition = rt.anchoredPosition;
    }

    public void UpdateSize()
    {
        var t = GameObject.transform;
        float size = Main.Settings.Size;
        var scale = new Vector3(size, size, 1);
        for (int i = 0; i < t.childCount; i++) t.GetChild(i).localScale = scale;
        if (TimingScaleText) TimingScaleText.rectTransform.anchoredPosition = new Vector2(0, 90 + 40 * size);
        if (Main.Settings.PatchLevelName) ApplyLevelNamePatch();
        if (ComboTransform) ComboTransform.anchoredPosition = new Vector2(0, -43 - 14 * size);
    }

    public void ApplyFontToAll()
    {
        var s = Main.Settings;
        ShadowManager.ClearCache();

        var mainFont = FontManager.GetFont(s.GetFontIndexForSlot(Settings.FontSlot.Main));
        if (ProgressText) ProgressText.font = mainFont;
        if (AccuracyText) AccuracyText.font = mainFont;
        if (XAccuracyText) XAccuracyText.font = mainFont;
        if (TimeText) TimeText.font = mainFont;
        if (MapTimeText) MapTimeText.font = mainFont;
        if (CheckpointText) CheckpointText.font = mainFont;
        if (BestText) BestText.font = mainFont;
        // 打击误差文本此前漏在这里：创建时写死内嵌字体，之后从未被赋过字体，
        // 改全局字体与各字体槽都不生效。它的字号走 MainFontSize，同属主区域。
        if (HitOffsetText) HitOffsetText.font = mainFont;

        var bpmFont = FontManager.GetFont(s.GetFontIndexForSlot(Settings.FontSlot.BPM));
        if (BPMText) BPMText.font = bpmFont;

        var judgeFont = FontManager.GetFont(s.GetFontIndexForSlot(Settings.FontSlot.Judgement));
        foreach (var jt in JudgementTexts) if (jt) jt.font = judgeFont;

        var ctFont = FontManager.GetFont(s.GetFontIndexForSlot(Settings.FontSlot.ComboTitle));
        if (ComboTitle) ComboTitle.font = ctFont;

        var cvFont = FontManager.GetFont(s.GetFontIndexForSlot(Settings.FontSlot.ComboVal));
        if (ComboText) ComboText.font = cvFont;

        var timingFont = FontManager.GetFont(s.GetFontIndexForSlot(Settings.FontSlot.Timing));
        if (TimingScaleText) TimingScaleText.font = timingFont;

        var attemptFont = FontManager.GetFont(s.GetFontIndexForSlot(Settings.FontSlot.Attempt));
        if (AttemptText) AttemptText.font = attemptFont;

        foreach (var t in ExtraTexts)
            if (t) t.font = mainFont;
        var fxLinesForFont = s.CustomTexts;
        for (int i = 0; i < CustomTexts.Count; i++)
        {
            if (!CustomTexts[i]) continue;
            // 有独立字体设置的行用行字体，否则跟主区域（与 Align/Style 的每行覆盖口径一致）。
            var lf = fxLinesForFont != null && i < fxLinesForFont.Count && fxLinesForFont[i] != null && fxLinesForFont[i].FontIndex >= 0
                ? fxLinesForFont[i].FontIndex : s.GetFontIndexForSlot(Settings.FontSlot.Main);
            CustomTexts[i].font = FontManager.GetFont(lf);
        }

        // 文本特效按槽位分别应用：各槽位可开启独立特效（阴影/描边），
        // 未开启的沿用全局设置。同字体的不同槽位会拿到不同材质
        // （ShadowManager 的缓存键含特效参数）。
        ApplySlotEffects(Settings.FontSlot.Main, new[] { ProgressText, AccuracyText, XAccuracyText, TimeText,
            MapTimeText, CheckpointText, BestText, HitOffsetText });
        ApplySlotEffects(Settings.FontSlot.BPM, new[] { BPMText });
        ApplySlotEffects(Settings.FontSlot.Judgement, JudgementTexts);
        ApplySlotEffects(Settings.FontSlot.ComboTitle, new[] { ComboTitle });
        ApplySlotEffects(Settings.FontSlot.ComboVal, new[] { ComboText });
        ApplySlotEffects(Settings.FontSlot.Timing, new[] { TimingScaleText });
        ApplySlotEffects(Settings.FontSlot.Attempt, new[] { AttemptText });
        // 扩展文本（FPS/作者/状态/死亡/开始/时机/XScore/潜力值等）跟随主区域。
        ApplySlotEffects(Settings.FontSlot.Main, ExtraTexts);
        var fxLines = s.CustomTexts;
        for (int i = 0; i < CustomTexts.Count; i++)
        {
            var t = CustomTexts[i];
            if (!t) continue;
            var line = fxLines != null && i < fxLines.Count ? fxLines[i] : null;
            ShadowManager.ApplyShadow(t, line != null && line.EffectOverride && line.Effect != null
                ? line.Effect : s.GetEffectForSlot(Settings.FontSlot.Main));
        }

        ApplyFontSizes();
    }

    /// <summary>把该槽位的特效配置应用到位下所有文本。</summary>
    void ApplySlotEffects(Settings.FontSlot slot, System.Collections.Generic.IReadOnlyList<TMPro.TextMeshProUGUI> texts)
    {
        if (texts == null) return;
        var fx = Main.Settings?.GetEffectForSlot(slot);
        for (int i = 0; i < texts.Count; i++)
        {
            var t = texts[i];
            if (t) ShadowManager.ApplyShadow(t, fx);
        }
    }

    public void ApplyFontSizes()
    {
        var s = Main.Settings;
        int mainSize = s.MainFontSize;
        if (ProgressText) ProgressText.fontSize = mainSize;
        if (AccuracyText) AccuracyText.fontSize = mainSize;
        if (XAccuracyText) XAccuracyText.fontSize = mainSize;
        if (TimeText) TimeText.fontSize = mainSize;
        if (MapTimeText) MapTimeText.fontSize = mainSize;
        if (CheckpointText) CheckpointText.fontSize = mainSize;
        if (BestText) BestText.fontSize = mainSize;
        if (BPMText) BPMText.fontSize = s.BPMFontSize;
        foreach (var jt in JudgementTexts) if (jt) jt.fontSize = s.JudgeFontSize;
        if (ComboTitle) ComboTitle.fontSize = s.ComboTitleFontSize;
        if (ComboText) ComboText.fontSize = s.ComboValFontSize;
        // 正向标题的位置由数字字号推导，字号一变就得重贴；反向保持原样。
        if (!s.ComboLineReversed) ApplyForwardComboTitle();
        if (TimingScaleText) TimingScaleText.fontSize = s.TimingFontSize;
        if (AttemptText) AttemptText.fontSize = s.AttemptFontSize;
        if (HitOffsetText) HitOffsetText.fontSize = s.MainFontSize;
        foreach (var t in ExtraTexts)
            if (t) t.fontSize = mainSize;
        var customLines = s.CustomTexts;
        for (int i = 0; i < CustomTexts.Count; i++)
        {
            var t = CustomTexts[i];
            if (!t) continue;
            int fs = customLines != null && i < customLines.Count && customLines[i] != null && customLines[i].FontSize > 0
                ? customLines[i].FontSize : mainSize;
            t.fontSize = fs;
        }
    }

    public void ApplyAlignment()
    {
        var s = Main.Settings;
        var mainAlign = (TextAlignmentOptions)s.MainAlign;
        if (BPMText) BPMText.alignment = (TextAlignmentOptions)s.BPMAlign;
        var judgeAlign = (TextAlignmentOptions)s.JudgeAlign;
        if (JudgementTexts[0]) JudgementTexts[0].alignment = judgeAlign;
        if (ComboTitle) ComboTitle.alignment = (TextAlignmentOptions)s.ComboAlign;
        if (ComboText) ComboText.alignment = (TextAlignmentOptions)s.ComboValAlign;
        if (TimingScaleText) TimingScaleText.alignment = (TextAlignmentOptions)s.TimingAlign;
        if (AttemptText) AttemptText.alignment = (TextAlignmentOptions)s.AttemptAlign;
        if (ProgressText) ProgressText.alignment = mainAlign;
        if (AccuracyText) AccuracyText.alignment = mainAlign;
        if (XAccuracyText) XAccuracyText.alignment = mainAlign;
        if (TimeText) TimeText.alignment = mainAlign;
        if (MapTimeText) MapTimeText.alignment = mainAlign;
        if (CheckpointText) CheckpointText.alignment = mainAlign;
        if (BestText) BestText.alignment = mainAlign;
        foreach (var t in ExtraTexts)
            if (t) t.alignment = mainAlign;
        var alignLines = Main.Settings?.CustomTexts;
        for (int i = 0; i < CustomTexts.Count; i++)
        {
            var t = CustomTexts[i];
            if (!t) continue;
            int a2 = alignLines != null && i < alignLines.Count && alignLines[i] != null && alignLines[i].Align >= 0
                ? alignLines[i].Align : (int)mainAlign;
            t.alignment = (TextAlignmentOptions)a2;
        }
    }

    public void ApplyFontStyle()
    {
        var s = Main.Settings;
        var mainStyle = (FontStyles)s.MainStyle;
        if (ProgressText) ProgressText.fontStyle = mainStyle;
        if (AccuracyText) AccuracyText.fontStyle = mainStyle;
        if (XAccuracyText) XAccuracyText.fontStyle = mainStyle;
        if (TimeText) TimeText.fontStyle = mainStyle;
        if (MapTimeText) MapTimeText.fontStyle = mainStyle;
        if (CheckpointText) CheckpointText.fontStyle = mainStyle;
        if (BestText) BestText.fontStyle = mainStyle;
        if (BPMText) BPMText.fontStyle = (FontStyles)s.BPMStyle;
        var judgeStyle = (FontStyles)s.JudgeStyle;
        foreach (var jt in JudgementTexts) if (jt) jt.fontStyle = judgeStyle;
        if (ComboTitle) ComboTitle.fontStyle = (FontStyles)s.ComboStyle;
        if (ComboText) ComboText.fontStyle = (FontStyles)s.ComboValStyle;
        if (TimingScaleText) TimingScaleText.fontStyle = (FontStyles)s.TimingStyle;
        if (AttemptText) AttemptText.fontStyle = (FontStyles)s.AttemptStyle;
        if (HitOffsetText) HitOffsetText.fontStyle = mainStyle;
        foreach (var t in ExtraTexts)
            if (t) t.fontStyle = mainStyle;
        var styleLines = Main.Settings?.CustomTexts;
        for (int i = 0; i < CustomTexts.Count; i++)
        {
            var t = CustomTexts[i];
            if (!t) continue;
            int st2 = styleLines != null && i < styleLines.Count && styleLines[i] != null && styleLines[i].Style >= 0
                ? styleLines[i].Style : (int)mainStyle;
            t.fontStyle = (FontStyles)st2;
        }
    }

    public void ApplyPositionOffsets()
    {
        var s = Main.Settings;
        // Reset to default anchored positions
        if (_mainContainer)
            _mainContainer.GetComponent<RectTransform>().anchoredPosition = new Vector2(16, -16);
        if (_bpmObject)
            _bpmObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(-16, -16);
        bool coopJudge = VersionSafe.IsCoopMode();
        int judgeCount = coopJudge ? Math.Min(VersionSafe.GetPlayerCount(), 4) : 1;
        for (int i = 0; i < 4; i++)
        {
            if (!_judgementObjects[i] || i >= judgeCount) continue;
            JudgementTexts[i].rectTransform.anchoredPosition = coopJudge
                ? new Vector2(i % 2 == 0 ? -250 : 250, 35 - 30 * (i / 2))
                : new Vector2(0, s.JudgementLocationUp ? 85 : 5);
        }
        if (ComboTransform)
            ComboTransform.anchoredPosition = new Vector2(0, -43 - 14 * s.Size);
        if (_timingScaleObject)
            TimingScaleText.rectTransform.anchoredPosition = new Vector2(0, 90 + 40 * s.Size);
        if (_attemptObject)
            _attemptObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(VersionSafe.IsCoopMode() && VersionSafe.GetPlayerCount() > 1 ? 550 : 310, 35);
        UpdateHitOffsetPosition();
        if (_progressBarObject)
            _progressBarObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -10);
        ApplyCustomTextPositions();

        if (!s.CustomPositionsEnabled) return;
        var o = Main.Settings;
        // Offsets are in canvas reference units (1920x1080), so apply them in
        // anchoredPosition space to scale with the CanvasScaler across resolutions.
        if (_mainContainer)
            _mainContainer.GetComponent<RectTransform>().anchoredPosition += new Vector2(o.MainOffsetX, o.MainOffsetY);
        if (_bpmObject)
            _bpmObject.GetComponent<RectTransform>().anchoredPosition += new Vector2(o.BPMOffsetX, o.BPMOffsetY);
        for (int i = 0; i < 4; i++)
        {
            if (!_judgementObjects[i]) continue;
            bool coop = VersionSafe.IsCoopMode() && VersionSafe.GetPlayerCount() > 1;
            float ox, oy;
            if (i == 0 && !coop) { ox = o.JudgeOffsetX; oy = o.JudgeOffsetY; }
            else { ox = i == 0 ? o.P1JudgeOffsetX : i == 1 ? o.P2JudgeOffsetX : i == 2 ? o.P3JudgeOffsetX : o.P4JudgeOffsetX;
                oy = i == 0 ? o.P1JudgeOffsetY : i == 1 ? o.P2JudgeOffsetY : i == 2 ? o.P3JudgeOffsetY : o.P4JudgeOffsetY; }
            JudgementTexts[i].rectTransform.anchoredPosition += new Vector2(ox, oy);
        }
        if (ComboTransform)
            ComboTransform.anchoredPosition += new Vector2(o.ComboOffsetX, o.ComboOffsetY);
        if (_timingScaleObject)
            TimingScaleText.rectTransform.anchoredPosition += new Vector2(o.TimingOffsetX, o.TimingOffsetY);
        if (_attemptObject)
        {
            bool coop = VersionSafe.IsCoopMode() && VersionSafe.GetPlayerCount() > 1;
            _attemptObject.GetComponent<RectTransform>().anchoredPosition += new Vector2(coop ? o.AttemptCoopOffsetX : o.AttemptOffsetX, coop ? o.AttemptCoopOffsetY : o.AttemptOffsetY);
        }
        if (_progressBarObject)
            _progressBarObject.GetComponent<RectTransform>().anchoredPosition += new Vector2(o.ProgBarOffsetX, o.ProgBarOffsetY);
        if (_hitOffsetObject)
            _hitOffsetObject.GetComponent<RectTransform>().anchoredPosition += new Vector2(o.HitOffsetX, o.HitOffsetY);
    }

    // ===== 布局编辑器支撑（FreeMake 风格拖拽，见 OverlayDragEditor）=====
    // 编辑器只读写「偏移」这一层，元素自身的布局仍由 ApplyPositionOffsets 决定，
    // 因此把拖拽接进来不需要任何新的布局数据模型，也不会影响既有渲染路径。

    /// <summary>拖拽把手对应的矩形变换。</summary>
    internal RectTransform GetHandleTransform(OverlayHandle h) => h switch
    {
        OverlayHandle.Main => _mainContainer ? _mainContainer.GetComponent<RectTransform>() : null,
        OverlayHandle.Bpm => _bpmObject ? _bpmObject.GetComponent<RectTransform>() : null,
        OverlayHandle.Judge => JudgeRect(0),
        OverlayHandle.JudgeP2 => JudgeRect(1),
        OverlayHandle.JudgeP3 => JudgeRect(2),
        OverlayHandle.JudgeP4 => JudgeRect(3),
        OverlayHandle.Combo => ComboTransform,
        OverlayHandle.TimingScale => _timingScaleObject ? _timingScaleObject.GetComponent<RectTransform>() : null,
        OverlayHandle.Attempt => _attemptObject ? _attemptObject.GetComponent<RectTransform>() : null,
        OverlayHandle.AttemptCoop => _attemptObject ? _attemptObject.GetComponent<RectTransform>() : null,
        OverlayHandle.ProgressBar => _progressBarObject ? _progressBarObject.GetComponent<RectTransform>() : null,
        OverlayHandle.HitOffset => _hitOffsetObject ? _hitOffsetObject.GetComponent<RectTransform>() : null,
        OverlayHandle.Ct0 => CtRect(0),
        OverlayHandle.Ct1 => CtRect(1),
        OverlayHandle.Ct2 => CtRect(2),
        OverlayHandle.Ct3 => CtRect(3),
        OverlayHandle.Ct4 => CtRect(4),
        _ => null,
    };

    private RectTransform CtRect(int i) => i < CustomTexts.Count && CustomTexts[i] ? CustomTexts[i].rectTransform : null;

    private RectTransform JudgeRect(int i) =>
        _judgementObjects[i] ? _judgementObjects[i].GetComponent<RectTransform>() : null;

    /// <summary>把手的屏幕矩形（GUI 坐标，左上原点）。覆盖层是 ScreenSpaceOverlay 画布，
    /// 世界坐标就是屏幕像素，所以 GetWorldCorners 直接可用，不必自己推 anchoredPosition。
    /// 主栈用启用中子文本的并集：容器自身的 sizeDelta 是固定值，并不等于文本栈的真实高度。</summary>
    internal bool TryGetHandleScreenRect(OverlayHandle h, out Rect rect)
    {
        rect = default;
        var rt = GetHandleTransform(h);
        if (rt == null) return false;
        if (h == OverlayHandle.Main && TryUnionActiveChildren(rt, out rect)) return true;
        rect = ScreenRectOf(rt);
        return true;
    }

    private static Rect ScreenRectOf(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        float xMin = Mathf.Min(Mathf.Min(c[0].x, c[1].x), Mathf.Min(c[2].x, c[3].x));
        float xMax = Mathf.Max(Mathf.Max(c[0].x, c[1].x), Mathf.Max(c[2].x, c[3].x));
        float yMin = Mathf.Min(Mathf.Min(c[0].y, c[1].y), Mathf.Min(c[2].y, c[3].y));
        float yMax = Mathf.Max(Mathf.Max(c[0].y, c[1].y), Mathf.Max(c[2].y, c[3].y));
        // 世界坐标 y 向上、GUI 坐标 y 向下，这里翻一次。
        return Rect.MinMaxRect(xMin, Screen.height - yMax, xMax, Screen.height - yMin);
    }

    /// <summary>容器内所有「启用中且有实际尺寸」的直接子文本的屏幕并集。</summary>
    private static bool TryUnionActiveChildren(RectTransform parent, out Rect union)
    {
        union = default;
        bool any = false;
        for (int i = 0; i < parent.childCount; i++)
        {
            if (parent.GetChild(i) is not RectTransform child) continue;
            if (!child.gameObject.activeInHierarchy) continue;
            var r = ScreenRectOf(child);
            if (r.width <= 0.5f || r.height <= 0.5f) continue;
            union = any ? Rect.MinMaxRect(
                Mathf.Min(union.xMin, r.xMin), Mathf.Min(union.yMin, r.yMin),
                Mathf.Max(union.xMax, r.xMax), Mathf.Max(union.yMax, r.yMax)) : r;
            any = true;
        }
        return any;
    }

    /// <summary>该把手当前是否可拖。只判断「对象是否存在 + 该槽位在当前模式下是否启用」，
    /// 不跟随上面的显示开关——用户往往先摆好位置，再回头打开对应元素。</summary>
    internal bool IsHandleAvailable(OverlayHandle h)
    {
        if (GetHandleTransform(h) == null) return false;
        return h switch
        {
            // 判定条槽位 0..3；单人只有 0，协作按人数开放。
            OverlayHandle.Judge => true,
            OverlayHandle.JudgeP2 => JudgeCount() > 1,
            OverlayHandle.JudgeP3 => JudgeCount() > 2,
            OverlayHandle.JudgeP4 => JudgeCount() > 3,
            // 尝试次数只有一块文本，协作与否换用另一组偏移字段（见 ApplyPositionOffsets）。
            // 两者必须互斥：同时可用会让两个把手指向同一对象，而其中一个写的字段
            // 在当前模式下根本不会被读取，表现为「拖了没反应」。
            OverlayHandle.Attempt => !IsCoopJudge(),
            OverlayHandle.AttemptCoop => IsCoopJudge(),
            OverlayHandle.Ct0 => CtRect(0) != null,
            OverlayHandle.Ct1 => CtRect(1) != null,
            OverlayHandle.Ct2 => CtRect(2) != null,
            OverlayHandle.Ct3 => CtRect(3) != null,
            OverlayHandle.Ct4 => CtRect(4) != null,
            _ => true,
        };
    }

    /// <summary>协作且多人时才使用 P*JudgeOffset；否则用单人 JudgeOffset。</summary>
    private static bool IsCoopJudge() => VersionSafe.IsCoopMode() && VersionSafe.GetPlayerCount() > 1;
    private static int JudgeCount() => IsCoopJudge() ? Mathf.Clamp(VersionSafe.GetPlayerCount(), 1, 4) : 1;

    /// <summary>把手枚举缓存：ForceShowHandleObjects 在每次 Layout 事件里都要遍历，
    /// Enum.GetValues 每次都会新分配一个数组，不能放在这条热路径上。</summary>
    private static readonly OverlayHandle[] _allHandles =
        (OverlayHandle[])Enum.GetValues(typeof(OverlayHandle));

    /// <summary>读取该把手的当前偏移（画布参考单位）。</summary>
    internal Vector2 GetHandleOffset(OverlayHandle h)
    {
        var s = Main.Settings;
        if (s == null) return Vector2.zero;
        return h switch
        {
            OverlayHandle.Main => new Vector2(s.MainOffsetX, s.MainOffsetY),
            OverlayHandle.Bpm => new Vector2(s.BPMOffsetX, s.BPMOffsetY),
            // 与 SetHandleOffset/ApplyPositionOffsets 同口径：协作下槽位 0 用的是
            // P1Judge 字段，读成 JudgeOffset 会让拖拽起手位置错位、一拖就跳。
            OverlayHandle.Judge => IsCoopJudge()
                ? new Vector2(s.P1JudgeOffsetX, s.P1JudgeOffsetY)
                : new Vector2(s.JudgeOffsetX, s.JudgeOffsetY),
            OverlayHandle.JudgeP2 => new Vector2(s.P2JudgeOffsetX, s.P2JudgeOffsetY),
            OverlayHandle.JudgeP3 => new Vector2(s.P3JudgeOffsetX, s.P3JudgeOffsetY),
            OverlayHandle.JudgeP4 => new Vector2(s.P4JudgeOffsetX, s.P4JudgeOffsetY),
            OverlayHandle.Combo => new Vector2(s.ComboOffsetX, s.ComboOffsetY),
            OverlayHandle.TimingScale => new Vector2(s.TimingOffsetX, s.TimingOffsetY),
            OverlayHandle.Attempt => new Vector2(s.AttemptOffsetX, s.AttemptOffsetY),
            OverlayHandle.AttemptCoop => new Vector2(s.AttemptCoopOffsetX, s.AttemptCoopOffsetY),
            OverlayHandle.ProgressBar => new Vector2(s.ProgBarOffsetX, s.ProgBarOffsetY),
            OverlayHandle.HitOffset => new Vector2(s.HitOffsetX, s.HitOffsetY),
            OverlayHandle.Ct0 => CtOffset(0),
            OverlayHandle.Ct1 => CtOffset(1),
            OverlayHandle.Ct2 => CtOffset(2),
            OverlayHandle.Ct3 => CtOffset(3),
            OverlayHandle.Ct4 => CtOffset(4),
            _ => Vector2.zero,
        };
    }

    private Vector2 CtOffset(int i)
    {
        var lines = Main.Settings?.CustomTexts;
        var l = lines != null && i < lines.Count ? lines[i] : null;
        return l != null ? new Vector2(l.OffsetX, l.OffsetY) : Vector2.zero;
    }

    /// <summary>写回该把手的偏移。协作模式下第一条判定用 P1Judge 字段，
    /// 与 ApplyPositionOffsets 的取值口径保持一致。</summary>
    internal void SetHandleOffset(OverlayHandle h, Vector2 v)
    {
        var s = Main.Settings;
        if (s == null) return;
        switch (h)
        {
            case OverlayHandle.Main: s.MainOffsetX = v.x; s.MainOffsetY = v.y; break;
            case OverlayHandle.Bpm: s.BPMOffsetX = v.x; s.BPMOffsetY = v.y; break;
            case OverlayHandle.Judge:
                if (IsCoopJudge()) { s.P1JudgeOffsetX = v.x; s.P1JudgeOffsetY = v.y; }
                else { s.JudgeOffsetX = v.x; s.JudgeOffsetY = v.y; }
                break;
            case OverlayHandle.JudgeP2: s.P2JudgeOffsetX = v.x; s.P2JudgeOffsetY = v.y; break;
            case OverlayHandle.JudgeP3: s.P3JudgeOffsetX = v.x; s.P3JudgeOffsetY = v.y; break;
            case OverlayHandle.JudgeP4: s.P4JudgeOffsetX = v.x; s.P4JudgeOffsetY = v.y; break;
            case OverlayHandle.Combo: s.ComboOffsetX = v.x; s.ComboOffsetY = v.y; break;
            case OverlayHandle.TimingScale: s.TimingOffsetX = v.x; s.TimingOffsetY = v.y; break;
            case OverlayHandle.Attempt: s.AttemptOffsetX = v.x; s.AttemptOffsetY = v.y; break;
            case OverlayHandle.AttemptCoop: s.AttemptCoopOffsetX = v.x; s.AttemptCoopOffsetY = v.y; break;
            case OverlayHandle.ProgressBar: s.ProgBarOffsetX = v.x; s.ProgBarOffsetY = v.y; break;
            case OverlayHandle.HitOffset: s.HitOffsetX = v.x; s.HitOffsetY = v.y; break;
            case OverlayHandle.Ct0: SetCtOffset(0, v); break;
            case OverlayHandle.Ct1: SetCtOffset(1, v); break;
            case OverlayHandle.Ct2: SetCtOffset(2, v); break;
            case OverlayHandle.Ct3: SetCtOffset(3, v); break;
            case OverlayHandle.Ct4: SetCtOffset(4, v); break;
        }
    }

    private void SetCtOffset(int i, Vector2 v)
    {
        var lines = Main.Settings?.CustomTexts;
        var l = lines != null && i < lines.Count ? lines[i] : null;
        if (l == null) return;
        l.OffsetX = v.x;
        l.OffsetY = v.y;
    }

    /// <summary>编辑期间强制显示所有可拖元素，保证矩形是真实的、所见即所得。
    /// 刻意不动各文本的 enabled（内容留空就留空），只看对象层的显隐。
    /// 退出编辑时 RefreshVisibility 会按用户自己的开关还原。</summary>
    internal void ForceShowHandleObjects()
    {
        for (int i = 0; i < _allHandles.Length; i++)
        {
            var h = _allHandles[i];
            // 只点亮当前模式下真正可拖的把手：否则单人模式会凭空多出三条空判定框
            //（槽位 1..3 的对象存在但没有文本），画面上全是空框。
            if (!IsHandleAvailable(h)) continue;
            var rt = GetHandleTransform(h);
            if (rt == null) continue;
            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
        }
    }

    public void RefreshVisibility()
    {
        var s = Main.Settings;
        if (ExtendedOverlay != null) ExtendedOverlay.DecimalPrecision = s.ExtendedDecimalPrecision;
        MaybeRebuildCustomTexts();
        bool coop = VersionSafe.IsCoopMode();
        int playerCount = coop ? VersionSafe.GetPlayerCount() : 1;
        int judgeCount = coop ? Math.Min(Math.Max(1, playerCount), 4) : 1;
        if (_mainContainer) _mainContainer.SetActive(s.AnyStackedTextVisible);
        if (_bpmObject)
        {
            _bpmObject.SetActive(s.ShowBPM);
            ExtendedOverlay?.MarkBpmNeedsRender();
            if (s.ShowBPM && GameObject.activeSelf) UpdateBPM();
        }
        for (int i = 0; i < 4; i++)
            if (_judgementObjects[i]) _judgementObjects[i].SetActive(s.ShowJudgement && i < judgeCount);
        if (s.ShowJudgement) { SetupLocationJudgement(); if (GameObject.activeSelf) UpdateJudgement(); }
        if (_comboObject) { _comboObject.SetActive(s.ShowCombo); if (s.ShowCombo && GameObject.activeSelf) UpdateCombo(Features.GameLifecycleHelper.ComboCount, false); }
        if (_timingScaleObject) { _timingScaleObject.SetActive(s.ShowTimingScale); if (s.ShowTimingScale && GameObject.activeSelf) UpdateTimingScale(); }
        if (_attemptObject) { _attemptObject.SetActive(s.ShowAttempt || s.ShowFullAttempt); if (_attemptObject.activeSelf) UpdateAttempts(); }
        if (_hitOffsetObject) _hitOffsetObject.SetActive(s.ShowHitOffset);
        if (_progressBarObject) { _progressBarObject.SetActive(s.ShowProgressBar); if (s.ShowProgressBar && GameObject.activeSelf) UpdateProgressBar(); }
        if (GameObject != null && GameObject.activeSelf)
        {
            SetupLocationMain();
            if (s.PatchBetaWatermark) AdjustBetaWatermark(s.Size);
            else ResetBetaWatermark();
            if (s.PatchLevelName) UpdateSize();
            else ResetLevelName();
            if (s.RepositionAutoText) RepositionAutoText(_mainContainer != null && _mainContainer.activeSelf, s.Size);
            else ResetAutoTextPosition();
        }
        ApplyPositionOffsets();
        ApplyAlignment();
        ApplyFontStyle();
        ApplyFontSizes();
        RefreshTimeLabels();
        // 非游玩显示模式：本方法的常规路径会把内置元素重新点亮，
        // 模式开启期间在此统一压回隐藏态（自定义行文本本身不受影响）。
        if (_outsidePlayActive)
        {
            SetBuiltInOverlayTextsEnabled(false);
            if (_progressBarObject) _progressBarObject.SetActive(false);
            // 进栈自定义行挂在主容器下：内置堆叠文本全关时，常规路径会把容器
            // 一起压灭，进栈行被连带熄掉。按非游玩进栈行的存在与否把容器
            // 恢复回去（无行则保持灭，不点亮空容器）。
            if (_mainContainer) _mainContainer.SetActive(HasOutsidePlayStackLines());
        }
    }

    // ===== 自定义文本行（可增删，模板求值） =====

    /// <summary>按配置增删文本对象。只有「行数 / 进栈方式 / 字号」变化才重建，
    /// 模板内容变化只换文字——否则拖动滑条时每帧销毁重建 TMP 会卡。 </summary>
    internal void MaybeRebuildCustomTexts(bool preserveTemplateState = false)
    {
        var lines = Main.Settings?.CustomTexts;
        var sig = BuildCustomSignature(lines);
        if (sig == _customTextSignature) return;
        _customTextSignature = sig;
        RebuildCustomTexts(lines, preserveTemplateState);
    }

    private static string BuildCustomSignature(List<CustomTextLine> lines)
    {
        if (lines == null) return "0";
        var sb = new StringBuilder(lines.Count * 12 + 8);
        sb.Append(lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            if (l == null) { sb.Append("|null"); continue; }
            sb.Append('|').Append(l.InStack ? 'S' : 'F').Append(l.StackTarget).Append(',').Append(l.FontSize);
        }
        return sb.ToString();
    }

    private readonly Animation.TextAnimationPlayer _textAnimations = new();

    internal void TickTextAnimations() => _textAnimations.Tick();

    internal void PreviewTextAnimation(int index)
    {
        if (!GameObject.activeSelf) return;
        RefreshCustomTexts();
        if (index >= 0 && index < CustomTexts.Count && CustomTexts[index]) _textAnimations.PlayPreview(CustomTexts[index]);
    }

    private void RebuildCustomTexts(List<CustomTextLine> lines, bool preserveTemplateState)
    {
        _textAnimations.Clear();
        if (!preserveTemplateState) _customTemplateScopes.Clear();
        for (int i = 0; i < CustomTexts.Count; i++)
            if (CustomTexts[i]) Object.Destroy(CustomTexts[i].gameObject);
        CustomTexts.Clear();
        if (lines == null) return;
        var s = Main.Settings;
        int mainSize = s?.MainFontSize ?? 25;
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            // 与 CustomTextLine.InStack 的默认值保持一致：配置缺项（null 行）也按自由坐标处理，
            // 免得它被挂进主容器后又被容器开关连带熄掉。
            bool inStack = line != null && line.InStack;
            var go = new GameObject("CustomText" + i);
            var rt = go.AddComponent<RectTransform>();
            // 进栈行挂到目标分组的 RectTransform 下（主栈 = 主容器，其余 = BPM/判定/连击本体），
            // 这样分组被拖动、改偏移、连击数字弹跳时行会自动跟随；自由行挂画布根。
            int target = inStack ? Mathf.Clamp(line?.StackTarget ?? 0, 0, 3) : -1;
            Transform parent = Canvas.transform;
            if (target == 0 && _mainContainer) parent = _mainContainer.transform;
            else if (target > 0) { var group = GetStackGroupTransform(target); if (group) parent = group; }
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            // 宽度不再硬编码 456：0 = 不换行（长关卡名保持单行），> 0 = 换行宽度。
            float wrap = line != null ? line.WrapWidth : 456f;
            bool autoH = line == null || line.AutoHeight;
            rt.sizeDelta = new Vector2(wrap > 0f ? wrap : 456f, autoH ? 30f : line.Height);
            // 初始位置：进栈行按主栈流式排（菜单模式首次点亮时还没跑过 SetupLocation，
            // 不给初值会堆在 (0,0)）；自由行直接落配置偏移。分组行下一次布局刷新会归位。
            rt.anchoredPosition = !inStack
                ? new Vector2(16f + (line?.OffsetX ?? 0f), -16f + (line?.OffsetY ?? 0f))
                : target == 0 ? new Vector2(228, -15f - 35f * i)
                : new Vector2(0f, -35f);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = FontManager.GetFont(line != null && line.FontIndex >= 0 ? line.FontIndex : s.GetFontIndexForSlot(Settings.FontSlot.Main));
            text.fontSize = line != null && line.FontSize > 0 ? line.FontSize : mainSize;
            text.alignment = line != null && line.Align >= 0 ? (TextAlignmentOptions)line.Align : (TextAlignmentOptions)s.MainAlign;
            text.fontStyle = line != null && line.Style >= 0 ? (FontStyles)line.Style : (FontStyles)s.MainStyle;
            // 换行开关与行距：宽度 0 表示关闭自动换行，长关卡名不再被切成两行。
            text.textWrappingMode = wrap > 0f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.lineSpacing = line != null ? line.LineSpacing : 0f;
            text.characterSpacing = line != null ? line.CharSpacing : 0f;
            text.paragraphSpacing = line != null ? line.ParagraphSpacing : 0f;
            if (line != null) rt.localEulerAngles = new Vector3(0f, 0f, line.RotZ);
            // 自动高度：多行文本必须让矩形跟着文本长。高度固定 30 时，TMP 会以 30 为基准
            // 垂直居中整块文本，换行后首行被顶到锚点上方、整体视觉位置漂移。
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = autoH ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            text.color = line != null && line.TextColor != null ? (Color)line.TextColor : Color.white;
            ShadowManager.ApplyShadow(text, line != null && line.EffectOverride && line.Effect != null
                ? line.Effect : s.GetEffectForSlot(Settings.FontSlot.Main));
            if (i == _customTemplateScopes.Count) _customTemplateScopes.Add(new object());
            CustomTexts.Add(text);
        }
        // 新建的行 localScale 默认 1，而全局「大小」是靠 UpdateSize() 往直接子节点写
        // localScale 生效的；UpdateSize 只在构造时跑过一次，那时这些行还不存在。
        // 不补这一次，重启后行会按 1.0 缩放渲染（偏大、位置也跟着偏），直到任意设置
        // 操作触发 RefreshVisibility→UpdateSize 才恢复正常——这正是「重启后关卡名
        // 大小/位置不对，展开字体列表就恢复」的根因。
        UpdateSize();
    }

    /// <summary>自由坐标行的位置（栈行由 ExtendedOverlayModule.SetupLocation 排）。</summary>
    private void ApplyCustomTextPositions()
    {
        var lines = Main.Settings?.CustomTexts;
        if (lines == null) return;
        for (int i = 0; i < CustomTexts.Count && i < lines.Count; i++)
        {
            var text = CustomTexts[i];
            var line = lines[i];
            if (!text || line == null || line.InStack) continue;
            text.rectTransform.anchoredPosition = new Vector2(16f + line.OffsetX, -16f + line.OffsetY);
        }
    }

    /// <summary>按 ~10Hz 求值并刷新自定义行。空模板/未启用 = 隐藏。</summary>
    internal void RefreshCustomTexts()
    {
        var lines = Main.Settings?.CustomTexts;
        if (lines == null) return;
        for (int i = 0; i < CustomTexts.Count && i < lines.Count; i++)
        {
            var text = CustomTexts[i];
            var line = lines[i];
            if (!text) continue;
            // 换行宽度 / 行距即时生效，不需要重建（改数值时逐字符重建会丢焦点）。
            if (line != null)
            {
                float wrap = line.WrapWidth;
                var wrapMode = wrap > 0f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                if (text.textWrappingMode != wrapMode) text.textWrappingMode = wrapMode;
                if (!Mathf.Approximately(text.lineSpacing, line.LineSpacing)) text.lineSpacing = line.LineSpacing;
                if (!Mathf.Approximately(text.characterSpacing, line.CharSpacing)) text.characterSpacing = line.CharSpacing;
                if (!Mathf.Approximately(text.paragraphSpacing, line.ParagraphSpacing)) text.paragraphSpacing = line.ParagraphSpacing;
                var lrt = text.rectTransform;
                float wantW = wrap > 0f ? wrap : 456f;
                if (!Mathf.Approximately(lrt.sizeDelta.x, wantW))
                    lrt.sizeDelta = new Vector2(wantW, lrt.sizeDelta.y);
                // 旋转比较角度差，避免 -10 与 350 每帧判不相等。
                if (Mathf.Abs(Mathf.DeltaAngle(lrt.localEulerAngles.z, line.RotZ)) > 0.01f)
                    lrt.localEulerAngles = new Vector3(0f, 0f, line.RotZ);
                var fit = text.GetComponent<ContentSizeFitter>();
                if (fit)
                {
                    var mode = line.AutoHeight ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
                    if (fit.verticalFit != mode) fit.verticalFit = mode;
                }
                if (!line.AutoHeight && !Mathf.Approximately(lrt.sizeDelta.y, line.Height))
                    lrt.sizeDelta = new Vector2(lrt.sizeDelta.x, line.Height);
            }
            // 非游玩显示模式（_outsidePlayActive）下，只有勾了「非游玩时显示」的行参与渲染。
            bool on = line != null && line.Enabled && !string.IsNullOrEmpty(line.Template)
                && (!_outsidePlayActive || line.ShowOutsidePlay);
            if (!on)
            {
                _textAnimations.Unbind(text);
                TemplateEngine.ResetSurface(_customTemplateScopes[i]);
                text.enabled = false;
                continue;
            }
            text.enabled = true;
            string resolved = _textAnimations.BindTemplate(text, line.AnimationGraph,
                TemplateEngine.EvaluateFor(line.Template, _customTemplateScopes[i]), line.Template);
            if (text.text != resolved) text.text = resolved;
            var wantColor = line != null && line.TextColor != null ? (Color)line.TextColor : Color.white;
            if (text.color != wantColor) text.color = wantColor;
            // TMP 在写入含新字形（尤其 CJK fallback）的文本后会重建字体图集/材质，
            // 把 fontSharedMaterial 换回字体默认材质——表现为「重进游戏时这一行
            // 突然用上全局软阴影，进设置展开字体触发 ApplyFontToAll 才恢复」。
            // 这里在每次求值后把该行期望的特效材质重新指回去：缓存命中时 Apply 只是
            // 查字典 + 赋值，不重建材质，10Hz 自愈且无闪烁。
            var wantFx = line.EffectOverride && line.Effect != null
                ? line.Effect : Main.Settings?.GetEffectForSlot(Settings.FontSlot.Main);
            ShadowManager.EnsureMaterial(text, wantFx);
        }
        // Resolve text first, then measure the main stack: initial and conditional multiline rows
        // must move following rows without replaying SetupLocation's game-statistics side effects.
        ExtendedOverlay?.LayoutCustomTexts();
        // BPM/判定/连击三组的行：组内文本高度会变（BPM 换行、连击数字弹跳），
        // 每次刷新顺手归位，保证它们始终贴在该组旁边。
        LayoutGroupedCustomRows();
    }

    /// <summary>进栈目标对应的分组变换：1 = BPM，2 = 判定（取最后一个活动槽位），3 = 连击。</summary>
    private Transform GetStackGroupTransform(int target) => target switch
    {
        1 => _bpmObject ? _bpmObject.transform : null,
        2 => JudgeGroupTransform(),
        3 => ComboTransform,
        _ => null,
    };

    private RectTransform JudgeGroupTransform() => JudgeGroupTransform(VersionSafe.IsCoopMode());

    private RectTransform JudgeGroupTransform(bool coop)
    {
        int count = coop ? Math.Min(VersionSafe.GetPlayerCount(), 4) : 1;
        for (int i = Mathf.Clamp(count, 1, 4) - 1; i >= 0; i--)
            if (_judgementObjects[i]) return (RectTransform)_judgementObjects[i].transform;
        return null;
    }

    /// <summary>BPM 文本块高度：TopRight 对齐，文本从矩形顶部往下排，所以底边就是它。</summary>
    private float BpmTextHeight() => BPMText ? Mathf.Max(BPMText.preferredHeight, BPMText.fontSize) : 0f;

    /// <summary>连击数值块在 Combo 容器本地坐标里的底边：数值框锚在容器 45% 高度、垂直居中。</summary>
    private float ComboTextBottom()
    {
        if (!ComboTransform || !ComboText) return 0f;
        float anchorY = ComboTransform.rect.height * (0.45f - ComboTransform.pivot.y);
        return anchorY - Mathf.Max(ComboText.preferredHeight, ComboText.fontSize) * 0.5f;
    }

    /// <summary>在各组旁边排自定义行；单人判定贴近屏幕底边时改向上排。
    /// 行保持为分组子节点，跟随分组的位置、缩放和显隐。</summary>
    internal void LayoutGroupedCustomRows()
    {
        var settings = Main.Settings;
        var lines = settings?.CustomTexts;
        if (lines == null || CustomTexts.Count == 0) return;
        bool coop = VersionSafe.IsCoopMode();
        var judgeGroup = JudgeGroupTransform(coop);
        // 读判定组实际位置和缩放（包含布局编辑器偏移），不改判定条本身的位置。
        bool judgeGrowsUp = judgeGroup && CustomTextLayout.JudgementMayGrowUp(coop, settings.JudgementLocationUp)
            && JudgementNeedsUpwardStack(lines, judgeGroup);
        float bpmY = -BpmTextHeight() - CustomTextLayout.StackStep;
        float judgeY = CustomTextLayout.JudgementStart(judgeGrowsUp,
            judgeGrowsUp ? JudgementStackTop(lines, judgeGroup) : 0f);
        float comboY = ComboTextBottom() - CustomTextLayout.StackStep;
        for (int i = 0; i < CustomTexts.Count && i < lines.Count; i++)
        {
            var text = CustomTexts[i];
            var line = lines[i];
            if (!text || line == null || !line.InStack) continue;
            bool on = CustomTextLayout.IsVisible(line, _outsidePlayActive);
            text.enabled = on;
            if (!on) continue;
            int target = Mathf.Clamp(line.StackTarget, 0, 3);
            if (target == 0) continue;
            var rt = text.rectTransform;
            var want = target == 2 ? judgeGroup : GetStackGroupTransform(target);
            if (want != null && rt.parent != want) rt.SetParent(want, false);
            float step = CustomTextLayout.Advance(line, text.preferredHeight);
            switch (target)
            {
                case 1:
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(line.OffsetX, bpmY + line.OffsetY);
                    bpmY -= step;
                    break;
                case 2:
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(line.OffsetX,
                        CustomTextLayout.PlaceJudgementRow(ref judgeY, judgeGrowsUp, step, line.OffsetY));
                    break;
                default:
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(line.OffsetX, comboY + line.OffsetY);
                    comboY -= step;
                    break;
            }
        }
    }

    private bool JudgementNeedsUpwardStack(List<CustomTextLine> lines, RectTransform judgeGroup)
    {
        float cursor = CustomTextLayout.JudgementStart(false, 0f);
        float bottomY = judgeGroup.anchoredPosition.y;
        float scaleY = judgeGroup.localScale.y;
        for (int i = 0; i < CustomTexts.Count && i < lines.Count; i++)
        {
            var line = lines[i];
            var text = CustomTexts[i];
            if (!text || line == null || !line.InStack || line.StackTarget != 2
                || !CustomTextLayout.IsVisible(line, _outsidePlayActive)) continue;

            // Check the whole automatic stack, not just the first row. Manual
            // per-row offsets stay additive and do not flip the stack on drag.
            if (CustomTextLayout.JudgementRowFallsBelow(bottomY, scaleY, cursor)) return true;
            cursor -= CustomTextLayout.Advance(line, line.AutoHeight ? text.preferredHeight : 0f);
        }
        return false;
    }

    private float JudgementStackTop(List<CustomTextLine> lines, RectTransform judgeGroup)
    {
        float top = judgeGroup.rect.height;
        if (!HitOffsetText || !HitOffsetText.isActiveAndEnabled) return top;
        // The optional hit-offset readout is usually directly above the judgement
        // bar. Keep an upward stack clear of it when the two widgets are adjacent.
        var hit = HitOffsetText.rectTransform;
        var scale = judgeGroup.localScale;
        float hitStart = (hit.anchoredPosition.y - judgeGroup.anchoredPosition.y) / scale.y;
        float hitTop = hitStart + hit.rect.height * hit.localScale.y / scale.y;
        float hitCenter = hit.anchoredPosition.x;
        float hitWidth = hit.rect.width * Mathf.Abs(hit.localScale.x);
        for (int i = 0; i < CustomTexts.Count && i < lines.Count; i++)
        {
            var line = lines[i];
            var text = CustomTexts[i];
            if (!text || line == null || !line.InStack || line.StackTarget != 2
                || !CustomTextLayout.IsVisible(line, _outsidePlayActive)) continue;

            var row = text.rectTransform;
            float rowCenter = judgeGroup.anchoredPosition.x + line.OffsetX * scale.x;
            float rowWidth = row.rect.width * Mathf.Abs(row.localScale.x * scale.x);
            if (CustomTextLayout.JudgementSharesColumn(rowCenter, rowWidth, hitCenter, hitWidth))
                return CustomTextLayout.JudgementOccupiedTop(top, hitStart, hitTop, sameColumn: true);
        }
        return top;
    }

    /// <summary>是否存在「非游玩也显示」的启用行（决定菜单里是否点亮画布）。</summary>
    private bool HasOutsidePlayLines()
    {
        var lines = Main.Settings?.CustomTexts;
        if (lines == null) return false;
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            if (l != null && l.Enabled && l.ShowOutsidePlay && !string.IsNullOrEmpty(l.Template)) return true;
        }
        return false;
    }

    /// <summary>是否存在「非游玩也显示」且进栈的行（决定菜单里是否需要主容器）。</summary>
    private bool HasOutsidePlayStackLines()
    {
        var lines = Main.Settings?.CustomTexts;
        if (lines == null) return false;
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            if (l != null && l.Enabled && l.InStack && l.ShowOutsidePlay && !string.IsNullOrEmpty(l.Template)) return true;
        }
        return false;
    }

    /// <summary>模板是否含逐帧动画 tag（EasedValue/MovingMan）——宿主行需要每帧重绘才有连续动画。</summary>
    private readonly object[] _attemptTemplateScopes = { new(), new() };
    private readonly object[] _bpmTemplateScopes = { new(), new(), new(), new() };

    internal bool HasAnimatedCustomTexts()
    {
        var lines = Main.Settings?.CustomTexts;
        if (lines == null) return false;
        foreach (var line in lines)
            if (line != null && line.Enabled && (!_outsidePlayActive || line.ShowOutsidePlay)
                && TemplateEngine.NeedsLiveRefresh(line.Template, true)) return true;
        return false;
    }

    internal bool BpmNeedsTemplateRefresh(bool animationOnly = false)
    {
        var s = Main.Settings;
        var l = s.Labels;
        var v = s.BpmLineVisibility;
        return (v != null && ((v.Length > 0 && v[0] && TemplateEngine.NeedsLiveRefresh(l.TbpmTemplate, animationOnly))
            || (v.Length > 1 && v[1] && TemplateEngine.NeedsLiveRefresh(l.CbpmTemplate, animationOnly))
            || (v.Length > 2 && v[2] && TemplateEngine.NeedsLiveRefresh(l.KpsTemplate, animationOnly))))
            || (s.ShowTimingWindow && TemplateEngine.NeedsLiveRefresh(l.TimingWindowTemplate, animationOnly));
    }

    internal void RefreshDynamicTemplates(bool tick)
    {
        TemplateEngine.RefreshLiveRows(tick, _outsidePlayActive);
        if (_outsidePlayActive) return;
        var s = Main.Settings;
        if (AttemptText && AttemptText.isActiveAndEnabled
            && ((s.ShowAttempt && TemplateEngine.NeedsLiveRefresh(s.Labels.AttemptTemplate, !tick))
                || (s.ShowFullAttempt && TemplateEngine.NeedsLiveRefresh(s.Labels.FullAttemptTemplate, !tick)))) UpdateAttempts();
        if (BPMText && BPMText.isActiveAndEnabled && BpmNeedsTemplateRefresh(!tick)) ExtendedOverlay?.RefreshBpmTemplates();
    }

    // ===== 非游玩显示模式（自定义文本行在菜单/结算也可见）=====

    private bool _outsidePlayActive;
    internal bool OutsidePlayActive => _outsidePlayActive;
    private float _lastOutsidePlayLog = -999f;

    /// <summary>由 Main.OnUpdate 每帧调用：开关开启且 overlay 被隐藏（菜单/结算）时点亮画布，
    /// 但隐藏全部内置元素、只渲染自定义文本行；进关卡（Show）时恢复内置元素。</summary>
    internal void UpdateOutsidePlayMode()
    {
        var s = Main.Settings;
        // 模组被禁用时不得点亮画布（Main.Disable 会 Hide，这里若再激活就成了「禁用后仍在菜单显示」）。
        // 不能用 !GameObject.activeSelf 做「非游玩」判定——进入本模式的第一件事就是点亮画布，
        // 下一帧条件反转 → 熄灭 → 再点亮，画布每帧振荡（用户看到的「一直闪」）。
        // 游玩会话判定不能基于场景名：新版官方关卡（如 2-X）不走 scnGame/scnEditor 场景，
        // IsScnGame 在关卡内为 false（日志实证 inLevel=False → 非游玩模式在关卡内激活，
        // 隐藏全部内置文本与进度条）。回到「关卡已加载」口径（IsGameReady），
        // 但编辑器例外：编辑器里 controller/conductor 齐全且 isGameWorld=true，IsGameReady
        // 恒为 true，故编辑器场景改用 playMode 区分（编辑界面=非游玩，play 模式=游玩，
        // 口径参照 Overlayer.Module.ADOFAI 的 IsPlaying）。
        bool inLevel = GameRefs.EditorInstance != null ? GameRefs.EditorPlayMode : GameRefs.IsGameReady;
        bool want = Main.IsEnabled && HasOutsidePlayLines() && GameObject != null && !inLevel;
        if (want && !_outsidePlayActive)
        {
            _outsidePlayActive = true;
            EnterOutsidePlayMode();
        }
        else if (want && _outsidePlayActive && !GameObject.activeSelf)
        {
            // 模式激活期间 Hide()（场景卸载 / 擦黑转场 / 编辑器 ResetScene / 加载场景）
            // 可能把画布压灭；标志仍是激活态就不会重走 Enter，画布从此黑到底，
            // 自定义行在非游玩界面全部消失。检测到被外部熄灭就补一次完整恢复。
            EnterOutsidePlayMode();
        }
        else if (!want && _outsidePlayActive)
        {
            _outsidePlayActive = false;
            ExitOutsidePlayMode();
        }
        // 诊断（临时）：每 2 秒采样一次状态机，排查「进关后仍被当成非游玩」这类误判。
        if (Time.realtimeSinceStartup - _lastOutsidePlayLog >= 2f)
        {
            _lastOutsidePlayLog = Time.realtimeSinceStartup;
            Loader.Log($"[OutsidePlay] state: inLevel={inLevel} IsScnGame={GameRefs.IsScnGame} " +
                $"editorInst={GameRefs.EditorInstance != null} editorPlay={GameRefs.EditorPlayMode} " +
                $"want={want} flag={_outsidePlayActive} bar={_progressBarObject != null && _progressBarObject.activeSelf} " +
                $"go={GameObject != null && GameObject.activeSelf}");
        }
    }

    private void EnterOutsidePlayMode()
    {
        var s = Main.Settings;
        // 诊断：定位「进度条消失」时能直接看到进入非游玩模式的原因与当时状态。
        Loader.Log($"[OutsidePlay] enter: IsScnGame={GameRefs.IsScnGame} EditorPlay={GameRefs.EditorPlayMode} barActive={_progressBarObject != null && _progressBarObject.activeSelf}");
        GameObject.SetActive(true);
        if (_mono) _mono.enabled = true;
        if (_mainContainer) _mainContainer.SetActive(HasOutsidePlayStackLines());
        // 只在首次进入时拍快照：自愈路径会重复调用 Enter，二次快照会把「全隐藏」记成原状。
        if (_builtInSnapshotTexts.Count == 0) SnapshotBuiltInTexts();
        SetBuiltInOverlayTextsEnabled(false);
        if (_progressBarObject) _progressBarObject.SetActive(false);
        // 菜单里解除游玩状态门控：组合 tag/模板直接求实时值，
        // 否则「从未在游玩中求值过」的 tag 会永远显示原文（{Combo} 闪原文即此）。
        TagManager.IgnoreGating = true;
        MaybeRebuildCustomTexts();
        // 进栈行按非游玩流式重排（固定栈顶起排）：否则进菜单后行停在游玩时的旧栈位，
        // 直到打开设置触发 RefreshVisibility 才重排——表现为「一开设置文本位置就偏移」。
        ExtendedOverlay?.SetupLocation();
        RefreshCustomTexts();
    }

    private void ExitOutsidePlayMode()
    {
        TagManager.IgnoreGating = false;
        // 进度条先恢复：它是 Enter 里唯一被 SetActive 隐藏的 GameObject，必须在这里按设置
        // 点回来，否则从菜单/结算进关整关都没有进度条。放在文本恢复之前，文本恢复即使
        // 抛异常也不会连带把进度条留在隐藏态。
        if (_progressBarObject) _progressBarObject.SetActive(Main.Settings?.ShowProgressBar ?? false);
        RestoreBuiltInTexts();
        Loader.Log($"[OutsidePlay] exit: IsScnGame={GameRefs.IsScnGame} EditorPlay={GameRefs.EditorPlayMode} showBar={Main.Settings?.ShowProgressBar} barActive={_progressBarObject != null && _progressBarObject.activeSelf}");
        GameObject.SetActive(false);
        if (_mono) _mono.enabled = false;
    }

    /// <summary>收集全部内置文本组件（自定义行不在名单里，不受影响）。</summary>
    private void CollectBuiltInTexts(List<TMPro.TextMeshProUGUI> texts)
    {
        texts.Clear();
        texts.Add(ProgressText); texts.Add(AccuracyText); texts.Add(XAccuracyText);
        texts.Add(TimeText); texts.Add(MapTimeText); texts.Add(CheckpointText);
        texts.Add(BestText); texts.Add(BPMText); texts.Add(TimingScaleText);
        texts.Add(AttemptText); texts.Add(HitOffsetText); texts.Add(ComboTitle);
        texts.Add(ComboText); texts.Add(DeathText); texts.Add(StateText);
        var ext = ExtendedOverlay;
        if (ext != null)
        {
            texts.Add(ext.FPSText); texts.Add(ext.AuthorText); texts.Add(ext.StartText);
            texts.Add(ext.TimingText); texts.Add(ext.AvgTimingText); texts.Add(ext.XScoreText);
            texts.Add(ext.PotentialAccuracyText); texts.Add(ext.PotentialXAccuracyText); texts.Add(ext.PotentialXScoreText);
        }
        foreach (var jt in JudgementTexts) if (jt) texts.Add(jt);
    }

    // 非游玩模式的内置文本可见性账本：进入前记录、退出时原样恢复。
    private readonly List<TMPro.TextMeshProUGUI> _builtInScratch = new();
    private readonly List<TMPro.TextMeshProUGUI> _builtInSnapshotTexts = new();
    private readonly List<bool> _builtInSnapshotEnabled = new();

    /// <summary>批量开关内置文本组件。只动 TMP 的 enabled，不碰各 GameObject 的激活态——
    /// 那些由 RefreshVisibility 按设置管理。</summary>
    private void SetBuiltInOverlayTextsEnabled(bool on)
    {
        CollectBuiltInTexts(_builtInScratch);
        for (int i = 0; i < _builtInScratch.Count; i++) if (_builtInScratch[i]) _builtInScratch[i].enabled = on;
    }

    /// <summary>进入非游玩模式前记录内置文本的 enabled（含已被设置关掉的行）。</summary>
    private void SnapshotBuiltInTexts()
    {
        CollectBuiltInTexts(_builtInSnapshotTexts);
        _builtInSnapshotEnabled.Clear();
        for (int i = 0; i < _builtInSnapshotTexts.Count; i++)
            _builtInSnapshotEnabled.Add(_builtInSnapshotTexts[i] ? _builtInSnapshotTexts[i].enabled : true);
    }

    /// <summary>恢复进入非游玩模式前的 enabled。不能全量置真：那会把用户关掉、但仍留着
    /// 上一局内容的行一起点亮，而 Show 只在 AnyStackedTextVisible 时才重算可见性，
    /// 只开连击/判定的配置下就会冒出残留文本。没有快照时退回全量点亮。</summary>
    private void RestoreBuiltInTexts()
    {
        if (_builtInSnapshotTexts.Count == 0) { SetBuiltInOverlayTextsEnabled(true); return; }
        for (int i = 0; i < _builtInSnapshotTexts.Count; i++)
        {
            var text = _builtInSnapshotTexts[i];
            if (text) text.enabled = i < _builtInSnapshotEnabled.Count && _builtInSnapshotEnabled[i];
        }
        _builtInSnapshotTexts.Clear();
        _builtInSnapshotEnabled.Clear();
    }

    private static void AdjustBetaWatermark(float size)
    {
        if (BetaWatermark == null || !BetaWatermark.gameObject.activeInHierarchy) return;
        var rt = BetaWatermark.GetComponent<RectTransform>();
        if (rt == null) return;
        if (BetaWatermarkOriginalPos == null)
            BetaWatermarkOriginalPos = rt.anchoredPosition;
        var pos = rt.anchoredPosition;
        pos.y = BetaWatermarkOriginalPos.Value.y - (Main.Settings.ShowBPM ? 110f * size : 0);
        rt.anchoredPosition = pos;
    }

    internal static void ResetBetaWatermark()
    {
        if (BetaWatermark == null || BetaWatermarkOriginalPos == null) return;
        var rt = BetaWatermark.GetComponent<RectTransform>();
        if (rt == null) return;
        rt.anchoredPosition = BetaWatermarkOriginalPos.Value;
    }

    internal static int[] CollectCheckpoints(out bool resolved)
    {
        var floors = GameRefs.LevelMaker?.listFloors;
        // 关卡尚未填充时 resolved=false，允许下一次布局重试；已确认没有检查点时
        // 返回空数组并缓存，避免设置窗口每帧重复扫描整张地图。
        if (floors == null || floors.Count == 0)
        {
            resolved = false;
            return null;
        }
        int count = 0;
        for (int i = 0; i < floors.Count; i++)
            if (floors[i] != null && floors[i].GetComponent<ffxCheckpoint>()) count++;
        resolved = true;
        if (count == 0) return Array.Empty<int>();
        int[] result = new int[count];
        int idx = 0;
        for (int i = 0; i < floors.Count; i++)
            if (floors[i] != null && floors[i].GetComponent<ffxCheckpoint>()) result[idx++] = floors[i].seqID;
        return result;
    }

    internal void ResolveCheckpoints()
    {
        if (CheckpointsResolved) return;
        var result = CollectCheckpoints(out bool resolved);
        if (result != null) { Checkpoints = result; CheckpointsResolved = resolved; }
    }



    public void UpdateAccuracy(int index = -1)
    {
        if (!GameObject.activeSelf) return;
        OverlayTextManager?.UpdateAccuracy(this, index);
    }

    public void UpdateProgress(scrPlanet planet = null)
    {
        var s = Main.Settings;
        if (!GameObject.activeSelf) return;
        OverlayTextManager?.CacheProgress(planet);
        if (s.ShowProgress) OverlayTextManager?.UpdateProgress(this);
        if (s.ShowCheckpoint) UpdateCheckPointText();
        if (s.ShowProgressBar) UpdateProgressBar();
        if (s.ShowBest) OverlayTextManager?.UpdateBest(this);
        ExtendedOverlay?.CheckPurePerfect();
        // Death 先于 State：单人 State 的 Completed 分支依赖死亡计数；顺序反过来
        // 会让状态在本次命中后仍使用上一格的缓存值。
        ExtendedOverlay?.UpdateDeath();
        ExtendedOverlay?.UpdateState();
        ExtendedOverlay?.UpdateStart();
        // 颜色在布局/显示开关变化时统一刷新；进度格更新不需要重复写 TMP color。
    }

    public void UpdateProgressBar()
    {
        try { if (ProgressBar?.LineTransform != null) OverlayTextManager?.UpdateProgressBar(this); }
        catch (Exception e) { Loader.Warning($"ProgressBar: {e.Message}"); }
    }

    public void UpdateCheckPointText()
    {
        if (Checkpoints == null || Checkpoints.Length == 0) return;
        OverlayTextManager?.UpdateCheckpoint(this);
    }

    public void UpdateAttempts()
    {
        var s = Main.Settings;
        var labels = s.Labels;
        var order = s.AttemptLineOrder;
        int attemptCount = PlayCount.GetData(LastHash)?.GetAttempts(StartProgress, LastMultiplier) ?? 0;
        int fullAttemptCount = PlayCount.GetData(LastHash)?.GetAttempts() ?? 0;
        bool showA = s.ShowAttempt;
        bool showF = s.ShowFullAttempt;
        _attemptSb.Clear();
        for (int i = 0; i < order.Length; i++)
        {
            int line = order[i];
            if (line == 0 && showA)
            {
                if (_attemptSb.Length > 0) _attemptSb.Append('\n');
                _attemptSb.Append(TemplateEngine.EvaluateFor(labels.AttemptTemplate, _attemptTemplateScopes[0]) ?? $"{labels.Attempt} {attemptCount}");
            }
            else if (line == 1 && showF)
            {
                if (_attemptSb.Length > 0) _attemptSb.Append('\n');
                _attemptSb.Append(TemplateEngine.EvaluateFor(labels.FullAttemptTemplate, _attemptTemplateScopes[1]) ?? $"{labels.FullAttempt} {fullAttemptCount}");
            }
        }
        AttemptText.SetText(_attemptSb);
    }

    private static void AppendJudgementLine(StringBuilder sb, int[] h)
    {
        // 全部按运行时解析的语义下标取值：r148 与 r150 的 HitMargin 取值位移不同，
        // 直接写死下标会让判定数字整体错位（如 r150 的 h[3] 是 PerfectMinus 而非 Perfect）。
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.FailOverload));
        sb.Append(" <color=red>");
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.TooEarly));
        sb.Append(" <color=#FF6F4E>");
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.VeryEarly));
        sb.Append(" <color=#A0FF4E>");
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.EarlyPerfect));
        sb.Append(" <color=#60FF4E>");
        sb.Append(HitMarginCompat.SumCorePerfect(h) + HitMarginCompat.Get(h, HitMarginCompat.Auto));
        sb.Append("</color> ");
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.LatePerfect));
        sb.Append("</color> ");
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.VeryLate));
        sb.Append("</color> ");
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.TooLate));
        sb.Append("</color> ");
        sb.Append(HitMarginCompat.Get(h, HitMarginCompat.FailMiss));
    }

    public void UpdateJudgement()
    {
        if (!GameObject.activeSelf || Hit == null) return;
        bool isCoop = VersionSafe.IsCoopMode();
        int playerCount = VersionSafe.GetPlayerCount();
        // r150 基础游戏原生提供 XPerfect；r148 依赖外部 XPerfect mod
        bool useXPerfect = Main.Settings.ShowXPerfectInJudgement && HitMarginCompat.XPerfectDisplayAvailable;

        if (isCoop && playerCount > 1)
        {
            int count = Math.Min(playerCount, 4);
            for (int p = 0; p < count; p++)
            {
                if (JudgementTexts[p] == null) continue;
                var h = VersionSafe.GetHitMarginsCountForPlayer(p);
                string hex = VersionSafe.GetPlayerColorHex(p);
                string prefix = $"<color=#{hex}>P{p + 1}</color> ";
                string suffix = $" <color=#{hex}>P{p + 1}</color>";
                // coop 判定行按玩家逐个渲染同一模板：带玩家上下文，
                // 模板里 {XPerfect} / {PColor} 这类未写序号的 tag 自动落到该玩家。
                if (!TemplateEngine.TryApply(Main.Settings.Labels.JudgementTemplate, JudgementTexts[p], p, JudgementDefaultColor))
                    JudgementTexts[p].text = BuildJudgementString(h, useXPerfect, prefix, suffix, p);
            }
        }
        else
        {
            if (!TemplateEngine.TryApply(Main.Settings.Labels.JudgementTemplate, JudgementTexts[0], 0, JudgementDefaultColor))
                JudgementTexts[0].text = BuildJudgementString(Hit, useXPerfect);
        }
    }

    private string BuildJudgementString(int[] h, bool useXPerfect, string prefix = "", string suffix = "", int player = 0)
    {
        _judgementSb.Clear();
        _judgementSb.Append(prefix);

        if (!useXPerfect)
        {
            AppendJudgementLine(_judgementSb, h);
        }
        else
        {
            // r150 基础游戏原生统计 XPerfect/PerfectMinus/PerfectPlus；
            // r148 无此判定，回退到外部 XPerfect mod 的计数。
            HitMarginCompat.GetPerfectBreakdown(h, player, out int plus, out int x, out int minus);

            // 完全复用原版的嵌套颜色结构，仅替换绿色数字为 + X -
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.FailOverload));
            _judgementSb.Append(" <color=red>");
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.TooEarly));
            _judgementSb.Append(" <color=#FF6F4E>");
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.VeryEarly));
            _judgementSb.Append(" <color=#A0FF4E>");
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.EarlyPerfect));
            _judgementSb.Append(" <color=#60FF4E>");

            // 中心完美三分量的顺序必须与时间轴一致：稍快(-)在左、X 居中、稍慢(+)在右，
            // 与整行 TooEarly(最左)…TooLate(最右) 的排列约定相同。
            // r150：PerfectMinus=稍快、PerfectPlus=稍慢（SelectHitMarginByTimeBoundary 按
            // 带符号时间差判定：负=早、正=晚）。旧代码沿袭外部 XPerfect mod 打成 plus→x→minus，
            // 会让稍快的计数落到右侧槽位。
            _judgementSb.Append(minus);                         // -Perfect（稍快，绿）
            _judgementSb.Append("</color> <color=#").Append(GameCompat.XPerfectHex).Append(">");
            _judgementSb.Append(x);                             // X-Perfect（r150 跟随游戏配色，默认白）
            _judgementSb.Append("</color> <color=#60FF4E>");
            _judgementSb.Append(plus);                          // +Perfect（稍慢，绿）
            int autoCount = HitMarginCompat.Get(h, HitMarginCompat.Auto);
            if (Main.Settings.ShowAutoInXPerfect && autoCount > 0)
            {
                _judgementSb.Append(" <color=#FF8000>");
                _judgementSb.Append(autoCount);
                _judgementSb.Append("</color>");
            }
            _judgementSb.Append("</color> ");                  // 关闭绿色，栈顶回到黄绿
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.LatePerfect));
            _judgementSb.Append("</color> ");                  // 关闭黄绿，栈顶回到橙
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.VeryLate));
            _judgementSb.Append("</color> ");                  // 关闭橙，栈顶回到红
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.TooLate));
            _judgementSb.Append("</color> ");                  // 关闭红，栈顶回到默认紫
            _judgementSb.Append(HitMarginCompat.Get(h, HitMarginCompat.FailMiss));
        }

        _judgementSb.Append(suffix);
        return _judgementSb.ToString();
    }

    public void UpdateTime()
    {
        // 统一走模块实现：它是原两份实现的超集（10fps 节流、缓存、无音频时回退地图时间），
        // 唯一可见差异是时间显示带一位小数（FormatWithDecimals）
        ExtendedOverlay.UpdateTime();
    }


    public void UpdateCombo(int combo, bool bump)
    {
        if (!GameObject.activeSelf) return;
        if (combo > MaxCombo) MaxCombo = combo;
        if (!Main.Settings.ShowCombo) return;
        if (!TemplateEngine.TryApply(Main.Settings.Labels.ComboTemplate, ComboText))
        {
            _comboSb.Clear();
            _comboSb.Append(combo);
            ComboText.SetText(_comboSb);
            ComboText.color = UpdateComboColor(combo);
        }
        bool reversed = Main.Settings.ComboLineReversed;
        if (bump) { if (_mono) _mono.StartComboBump(); }
        else
        {
            if (_mono) _mono.StopComboBump();
            ComboText.fontSize = Main.Settings.ComboValFontSize;
            if (reversed)
            {
                ComboTextTransform.anchoredPosition = new Vector2(0, 43.505f);
                if (_comboTitleTransform) _comboTitleTransform.anchoredPosition = new Vector2(0, -40f);
            }
            else
            {
                ComboTextTransform.anchoredPosition = Vector2.zero;
                ApplyForwardComboTitle();
            }
        }
    }

    /// <summary>
    /// 正向布局：把「连击标题」贴到「连击数字」文本框的上边缘。
    /// 数字的 anchor 与 pivot 都在同一条锚点线上（pivot 居中），所以它的矩形是
    /// 上下各半个字高；标题 pivot 在底边（y=0），只有放在「数字高度 / 2」处才贴住。
    /// 参考实现写死 43.505 = 87.01 / 2，那是字号 78 时的一半字高；本模组默认
    /// ComboValFontSize = 108（半字高约 60.2），沿用 43.505 会让标题比数字顶边
    /// 低约 16.7，看起来就是「矮了 / 陷进数字里」。这里按实际字号换算。
    /// </summary>
    internal void ApplyForwardComboTitle()
    {
        if (!_comboTitleTransform || !ComboText) return;
        _comboValHeightRatio = MeasureComboValHeightRatio();
        _comboTitleTransform.anchoredPosition =
            new Vector2(0, _comboValHeightRatio * ComboText.fontSize * 0.5f);
    }

    /// <summary>正向弹跳动画逐帧用：字号在动，标题跟着半字高一起走。</summary>
    internal float ForwardComboTitleY(float fontSize)
    {
        float ratio = _comboValHeightRatio > 0 ? _comboValHeightRatio : ComboDefaultHeightRatio;
        return ratio * fontSize * 0.5f;
    }

    // TMP 的 preferredHeight 与字号成正比，量一次即可换算任意字号。
    // 量不到（文本还没生成 / 对象被禁用）时退回参考实现的比例。
    private float MeasureComboValHeightRatio()
    {
        if (!ComboText) return ComboDefaultHeightRatio;
        float fontSize = ComboText.fontSize;
        if (fontSize <= 0) return ComboDefaultHeightRatio;
        float height = ComboText.preferredHeight;
        if (height <= 0 && ComboTextTransform) height = ComboTextTransform.rect.height;
        if (height <= 0) return ComboDefaultHeightRatio;
        float ratio = height / fontSize;
        // 单行数字的文本框高度必然在字号附近；越界说明取到了异常值，宁可退回常量。
        return ratio > 0.8f && ratio < 1.8f ? ratio : ComboDefaultHeightRatio;
    }

    public Color UpdateComboColor(int combo)
    {
        var s = Main.Settings;
        // ExtendedOverlay 配色（按完美率渐变）只在开启宽松连击时接管，普通模式保持原渐变
        if (s.AllowELCombo) return ExtendedOverlay.UpdateComboColor(combo);
        if (combo > s.ComboColorMax) combo = s.ComboColorMax;
        return s.Colors.GetComboColor((float)combo / s.ComboColorMax);
    }

    // 连击标题切换（COMBO → 备用文本）三个并列触发条件：新开关、EL 连击、VL 连击，任一开启即切换
    public void OnNonPerfectHit()
    {
        var s = Main.Settings;
        if (s.ComboTitleAltOnNonPerfect || s.AllowELCombo || s.AllowOrangeCombo)
            ExtendedOverlay.OnNonPerfectHit();
    }

    public void UpdateBPM()
    {
        // 统一走模块实现：它是普通版的重集——CheckPseudo 关闭时输出与普通版一致，
        // 开启时附加伪 BPM 检测与 KPS 着色
        ExtendedOverlay.UpdateBPM();
    }

    /// <summary>判定时间窗显示值（整毫秒）或其可见性是否变化；变化时记录新值。
    /// 仅比较整毫秒显示值，未变化时不触发 TMP 重建。</summary>
    internal bool TimingWindowChanged(in TimingWindowCalculator.Result tw, bool valid)
    {
        int x = valid && tw.XPerfectValid ? (int)Math.Round(tw.XPerfectMs) : -1;
        int p = valid ? (int)Math.Round(tw.PerfectMs) : -1;
        int gr = valid ? (int)Math.Round(tw.GreatMs) : -1;
        int gd = valid ? (int)Math.Round(tw.GoodMs) : -1;
        bool changed = valid != _lastTwValid
            || p != _lastTwP || gr != _lastTwGr || gd != _lastTwGd || x != _lastTwX;
        _lastTwValid = valid;
        _lastTwP = p; _lastTwGr = gr; _lastTwGd = gd; _lastTwX = x;
        return changed;
    }

    /// <summary>构造追加到 BPM 下方的判定时间窗行（每行一个判定）。</summary>
    internal string BuildTimingWindowLines(in TimingWindowCalculator.Result tw)
    {
        var s = Main.Settings;
        // 模板接管：整段判定时间窗由模板决定（{PerfectMs} / {GreatMs} / {GoodMs} / {XPerfectMs}），
        // 行首补一个换行让它接在 BPM 文本下方，行间换行由模板里的 {Newline} 控制。
        string twTpl = TemplateEngine.EvaluateFor(s.Labels.TimingWindowTemplate, _bpmTemplateScopes[3]);
        if (twTpl != null) return "\n" + twTpl;
        _twSb.Clear();
        var twSep = s.Labels.TimingWindowSeparator;
        if (tw.XPerfectValid)
            _twSb.Append("\n<color=#").Append(GameCompat.XPerfectHex).Append(">").Append(s.Labels.XPerfectLabel).Append("</color>").Append(twSep).Append("±").Append(Math.Round(tw.XPerfectMs)).Append("ms");
        _twSb.Append("\n<color=#60FF4E>").Append(s.Labels.PerfectLabel).Append("</color>").Append(twSep).Append("±").Append(Math.Round(tw.PerfectMs)).Append("ms");
        _twSb.Append("\n<color=#A0FF4E>").Append(s.Labels.GreatLabel).Append("</color>").Append(twSep).Append("±").Append(Math.Round(tw.GreatMs)).Append("ms");
        _twSb.Append("\n<color=#FF6F4E>").Append(s.Labels.GoodLabel).Append("</color>").Append(twSep).Append("±").Append(Math.Round(tw.GoodMs)).Append("ms");
        return _twSb.ToString();
    }

    public void DirtyBpmCache()
    {
        LastTileBpm = LastCurBpm = -1;
        // 判定时间窗和伪 BPM 状态也属于 BPM 文本的缓存的一部分；否则开关切换后
        // 数值恰好不变时会命中早退，旧的时间窗行留在屏幕上（或新行无法出现）。
        _lastTwP = _lastTwX = _lastTwGr = _lastTwGd = -1;
        _lastTwValid = false;
        ExtendedOverlay?.ResetBpmState();
    }

    public static string BuildBpmText(int[] order, string hex, Settings s, double tileBpm, double curBpm, double kps, string kpsPrefix = "", string kpsSuffix = "", object[] templateScopes = null)
    {
        _bpmSb.Clear();
        var labels = s.Labels;
        var vis = s.BpmLineVisibility;
        for (int i = 0; i < order.Length; i++)
        {
            int id = order[i];
            if (id < 0 || id > 2) continue;
            if (vis == null || id >= vis.Length || !vis[id]) continue;
            if (_bpmSb.Length > 0) _bpmSb.Append('\n');
            switch (id)
            {
                case 0: // Tile BPM
                {
                    string tpl = TemplateEngine.EvaluateFor(labels.TbpmTemplate, templateScopes?[0]);
                    _bpmSb.Append(tpl ?? $"<color=white>{labels.TBPM}{labels.TBPMSeparator}<color=#{hex}>{Math.Round(tileBpm, 2)}</color></color>");
                    break;
                }
                case 1: // Current BPM
                {
                    string tpl = TemplateEngine.EvaluateFor(labels.CbpmTemplate, templateScopes?[1]);
                    _bpmSb.Append(tpl ?? $"<color=white>{labels.CBPM}{labels.CBPMSeparator}</color>{Math.Round(curBpm, 2)}");
                    break;
                }
                case 2: // KPS
                {
                    string tpl = TemplateEngine.EvaluateFor(labels.KpsTemplate, templateScopes?[2]);
                    _bpmSb.Append(tpl ?? $"<color=white>{labels.KPS}{labels.KPSSeparator}</color>{kpsPrefix}{Math.Round(kps, 2)}{kpsSuffix}");
                    break;
                }
            }
        }
        return _bpmSb.ToString();
    }

    internal object[] BpmTemplateScopes => _bpmTemplateScopes;

    internal void RefreshTimeLabels()
    {
        var s = Main.Settings;
        _musicTimeLabel = $"<color=white>{s.Labels.MusicTime}{s.Labels.MusicTimeSeparator}</color>";
        _mapTimeLabel = $"<color=white>{s.Labels.MapTime}{s.Labels.MapTimeSeparator}</color>";
        MusicTimeCache = MapTimeCache = null;
        ExtendedOverlay?.InvalidateTimeCaches();
    }

    private static scrShowIfDebug _autoText;
    private static Vector2? _autoTextOriginalPos;

    /// <summary>在 Awake 补丁先移动原生 auto 文本前保存其真实位置，供关闭开关/切场景时还原。</summary>
    internal static void CaptureAutoTextOriginal(scrShowIfDebug instance, Vector2 position)
    {
        if (instance == null) return;
        _autoText = instance;
        _autoTextOriginalPos ??= position;
    }

    private static void RepositionAutoText(bool needRoom, float size = 1)
    {
        if (_autoText == null)
        {
            var all = Resources.FindObjectsOfTypeAll<scrShowIfDebug>();
            foreach (var s in all)
            {
                if (!s.gameObject.scene.IsValid()) continue;
                if (!VersionSafe.GetHideWithNoAuto(s))
                    continue;
                _autoText = s;
                break;
            }
        }
        if (_autoText == null) return;
        var rt = _autoText.GetComponent<RectTransform>();
        if (rt == null) return;
        if (_autoTextOriginalPos == null)
            _autoTextOriginalPos = rt.anchoredPosition;
        var pos = rt.anchoredPosition;
        pos.x = needRoom ? 300f * size : _autoTextOriginalPos.Value.x;
        rt.anchoredPosition = pos;
    }

    internal static void ResetAutoTextPosition()
    {
        if (_autoText != null && _autoTextOriginalPos != null)
        {
            var rt = _autoText.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = _autoTextOriginalPos.Value;
        }
        _autoText = null;
        _autoTextOriginalPos = null;
    }

    public void UpdateTimingScale()
    {
        if (!GameObject.activeSelf || GameRefs.CurrentFloor == null) return;
        float cur = (float)Math.Round(GameRefs.CurrentFloor.marginScale * 100, 2);
        if (Math.Abs(cur - _lastTimingScale) < 0.001f) return;
        _lastTimingScale = cur;
        if (TemplateEngine.TryApply(Main.Settings.Labels.TimingScaleTemplate, TimingScaleText)) return;
        _timingSb.Clear();
        _timingSb.Append(Main.Settings.Labels.TimingScale);
        _timingSb.Append(Main.Settings.Labels.TimingScaleSeparator);
        _timingSb.Append(cur);
        _timingSb.Append('%');
        TimingScaleText.SetText(_timingSb);
    }

    /// <summary>自定义标签编辑后强制重绘全部文本：先清空各更新路径的"值未变则跳过"节流，再逐个刷新。</summary>
    internal void RefreshAllTexts()
    {
        MaybeRebuildCustomTexts();
        RefreshCustomTexts();
        if (ComboTitle)
            ComboTitle.text = ExtendedOverlay is { IsAltComboTitle: true }
                ? Main.Settings.Labels.ComboTitleAlt
                : Main.Settings.Labels.ComboTitle;
        RefreshTimeLabels();
        LastTime = -1;
        LastMapTime = -1;
        _lastTimingScale = -1;
        DirtyBpmCache();
        OverlayTextManager?.DirtyTextCaches();
        ExtendedOverlay?.DirtyTextCaches();
        ExtendedOverlay?.UpdateAuthor();
        ExtendedOverlay?.RefreshTiming();
        ExtendedOverlay?.RefreshHitOffset();
        UpdateProgress();     // 进度/检查点/进度条/最佳 + ExtendedOverlay State/Death/Start/Colors
        ExtendedOverlay?.RefreshStart();
        ExtendedOverlay?.RefreshTime();
        UpdateAccuracy();
        UpdateBPM();
        UpdateJudgement();
        UpdateCombo(Features.GameLifecycleHelper.ComboCount, false);
        UpdateTimingScale();
        UpdateAttempts();
    }

    private void ShowCore(int floor, bool suppressNativeUI, bool newAttempt)
    {
        var s = Main.Settings;
        var hash = PlayCount.GetMapHash();
        // 从菜单预览切回关卡时，恢复被非游玩模式隐藏的内置元素。
        if (_outsidePlayActive)
        {
            _outsidePlayActive = false;
            RestoreBuiltInTexts();
            if (_progressBarObject) _progressBarObject.SetActive(s.ShowProgressBar);
        }
        _textAnimations.Clear();
        TemplateEngine.ResetRuntime(clearBindings: false);
        Tags.GameTags.ResetAnimationStates();
        ExtendedOverlay?.OnShow(floor);
        // 进关必须按设置恢复进度条：此前只有「非游玩恢复块」里才 SetActive，
        // 一旦 Exit 因异常/时序被跳过，整关都没有进度条，且 Show 自己不会再点回来。
        if (_progressBarObject) _progressBarObject.SetActive(s.ShowProgressBar);
        // 每次显示都同步自定义标签——覆盖层隐藏期间编辑的标签也能生效。
        // OnShow 已把 _perToCom 复位（备用标题状态归零），文本必须同步复位，
        // 否则死亡/checkpoint 重试后标题停留在 Combo 而状态已是 Perfect。
        if (ComboTitle)
            ComboTitle.text = s.Labels.ComboTitle;
        if (_lastSavedStartProgress != -1 && _lastSavedFromStart)
        {
            if (!AutoOnceEnabled && OverlayTextManager != null)
                PlayCount.SetBest(LastHash, _lastSavedStartProgress, OverlayTextManager.GetProgress(), LastMultiplier);
            _lastSavedStartProgress = -1;
        }
        if (!LastHash.Equals(hash)) { LastHash = hash; Checkpoints = null; CheckpointsResolved = false; MapTimeCache = null; }
        MusicTimeCache = null;
        if (GameRefs.EditorInstance != null) { if (GameRefs.CheckpointsUsed == 0) NoCheckStartTile = floor; }
        else if (!GCS.practiceMode) NoCheckStartTile = 0;
        else NoCheckStartTile = floor;
        AutoOnceEnabled = GameRefs.IsAuto || GameRefs.IsNoFail;
        StartTile = floor;
        var floors = GameRefs.LevelMaker?.listFloors;
        _lastSavedStartProgress = StartProgress = floors != null && floors.Count > 0 ? (float)(floor + 1) / floors.Count : 0f;
        _lastSavedFromStart = floor == 0;
        // 尝试/最佳记录的倍速键只用歌曲音高：行星速度会随 BPM 事件在关卡中变化，
        // 混入会导致同一地图产生多套统计 key（数据错误）。
        LastMultiplier = (float)GameRefs.SongPitch;
        StartAttemptAccounting(newAttempt);
        SetupTextManager();
        // ApplyFontToAll 对自定义行的字体/阴影/字号应用遍历的是运行时 CustomTexts 列表；
        // 放在 Rebuild 之前跑时列表还是空的，这一整段会被跳过——这正是「重启后样式不对、
        // 进设置一改就恢复」的两条路径差异之一。真正调用挪到 Rebuild 之后。
        GameObject.SetActive(true);
        if (_mono) _mono.enabled = true;
        // 退出非游玩显示模式：恢复被菜单模式隐藏的内置元素可见性。
        if (_outsidePlayActive)
        {
            _outsidePlayActive = false;
            RestoreBuiltInTexts();
            if (_progressBarObject) _progressBarObject.SetActive(s.ShowProgressBar);
        }
        TagManager.IgnoreGating = false;
        // 连击计数必须在本局任何文本渲染之前归零：ComboTemplate 里的 {Combo} 与自定义行的 {Combo}
        // 读的都是这个静态计数。原先放在渲染块之后，模板先拿到上一局的旧值且不再重写
        // （内置路径写字面参数 0，所以只有用模板才能看出「重开不清零」）。
        Features.GameLifecycleHelper.ComboCount = 0;
        MaxCombo = 0;
        // MarginCombo/MarginSequence 的判定序列快照一并清掉：检查点读档与
        // RevertToLastCheckpoint 是对同一 List 的原地修改，引用失效判据看不见；
        // 重开局强制重拷一次，防未知原地修改路径残留旧快照。
        Tags.GameTags.ResetMarginSequenceCache();
        SongPlaying = false; IsDeath = false;
        // ShowCombo 单独开启时没有主栈，UpdateProgress 不会走；连击配色仍需
        // 以本次判定的纯完美状态为基准，不能一直沿用 OnShow 的初始 true。
        ExtendedOverlay?.CheckPurePerfect();
        // 先给文本管理器一个起点，再做布局/状态刷新；只开 Start/State 时，
        // SetupLocation 里的 UpdateStart 也能读到正确的起始百分比。
        OverlayTextManager.SeedProgress(StartProgress);
        if (s.LabelsDirty)
        {
            s.LabelsDirty = false;
            RefreshAllTexts();
        }
        // 任意可栈排元素开启即需要布局（原条件漏了 Accuracy/XAccuracy/MapTime，
        // 只开精度时栈不会被摆位——顺手修正；XScore/潜力值同样并入）
        MaybeRebuildCustomTexts();
        // 启动路径补齐到与设置改动（ApplyFontToAll + RefreshVisibility）同一套应用：
        // 字体/阴影/字号、对齐、字体样式、位置偏移统一在这里跑一遍，确保磁盘配置读进来后
        // 立刻渲染成与设置面板一致的状态，而不是停在 Rebuild 的初值。
        ApplyFontToAll();
        ApplyAlignment();
        ApplyFontStyle();
        ApplyPositionOffsets();
        if (s.AnyStackedTextVisible)
            SetupLocationMain();
        RefreshCustomTexts();
        // 精度补丁通常会在 CalculatePercentAcc 的后缀里刷新，但补丁可能因版本/开关
        // 探测失败而缺席；开局至少主动渲染一次，避免文本留空到下一击。
        if (s.ShowAccuracy || s.ShowXAccuracy || (s.ShowXScore && HitMarginCompat.HasNativeXPerfect))
            UpdateAccuracy();
        if (s.ShowProgress || s.ShowProgressBar || s.ShowBest)
        {
            if (s.ShowProgress) OverlayTextManager.UpdateProgress(this);
            if (s.ShowProgressBar) UpdateProgressBar();
            if (s.ShowBest) OverlayTextManager.UpdateBest(this);
        }
        if (s.ShowJudgement) { SetupLocationJudgement(); UpdateJudgement(); }
        if (s.ShowCombo) UpdateCombo(0, false);
        UpdateBPM(); // Seed tag values even when the built-in BPM block is hidden.
        if (!suppressNativeUI && s.PatchBetaWatermark) AdjustBetaWatermark(s.Size);
        if (!suppressNativeUI && s.PatchLevelName) ApplyLevelNamePatch();
        if (s.ShowTimingScale) UpdateTimingScale();
        if (s.ShowAttempt || s.ShowFullAttempt) UpdateAttempts();
        if (_hitOffsetObject) _hitOffsetObject.SetActive(s.ShowHitOffset);
        ApplyPositionOffsets();
        ApplyAlignment();
        ApplyFontStyle();
        if (!suppressNativeUI && s.RepositionAutoText) RepositionAutoText(s.AnyStackedTextVisible, s.Size);
        RefreshTimeLabels();
    }

    public void Death()
    {
        IsDeath = true;
        if (AutoOnceEnabled || _lastSavedStartProgress == -1 || !_lastSavedFromStart || OverlayTextManager == null) return;
        float progress = OverlayTextManager.GetProgress();
        PlayCount.SetBest(LastHash, _lastSavedStartProgress, progress, LastMultiplier);
        PlayCount.Save();
        _lastSavedStartProgress = -1;
        OverlayTextManager.SetBest(progress);
    }

    public void Clear()
    {
        if (AutoOnceEnabled || _lastSavedStartProgress == -1 || !_lastSavedFromStart || OverlayTextManager == null) return;
        PlayCount.SetBest(LastHash, _lastSavedStartProgress, 1, LastMultiplier);
        _lastSavedStartProgress = -1;
        OverlayTextManager.SetBest(1);
    }

    private void HideCore(bool cancelUnplayedAttempt)
    {
        // Hide can be called by scene teardown or mod disable while outside-play mode is
        // active. Do not leave the global tag gate disabled after the overlay is gone.
        TagManager.IgnoreGating = false;
        _textAnimations.Clear();
        ExtendedOverlay?.OnHide();
        // 即使设置刚被关闭也要还原：Harmony 补丁/场景卸载可能先于下一次 GUI 刷新发生。
        ResetBetaWatermark();
        ResetAutoTextPosition();
        ResetLevelName();
        bool wasActive = GameObject != null && GameObject.activeSelf;
        if (wasActive)
        {
            GameObject.SetActive(false);
            if (_mono) _mono.enabled = false;
        }
        bool dataChanged = false;
        float? finalProgress = null;
        try
        {
            if (OverlayTextManager != null)
            {
                float progress = OverlayTextManager.GetProgress();
                if (!AutoOnceEnabled && _lastSavedStartProgress != -1 && _lastSavedFromStart)
                {
                    PlayCount.SetBest(LastHash, _lastSavedStartProgress, progress, LastMultiplier);
                    _lastSavedStartProgress = -1;
                    dataChanged = true;
                }
                finalProgress = progress;
            }
        }
        catch (Exception e) { Loader.Warning($"Hide: {e.Message}"); }
        dataChanged |= FinishAttemptAccounting(cancelUnplayedAttempt, finalProgress);
        // 已经隐藏且没有待结算记录时不必每次场景回调都写两份 Plays.dat；
        // Main.Dispose 仍会在真正禁用时做最终保存。
        if (wasActive || _lastSavedStartProgress != -1 || dataChanged) PlayCount.Save();
        Checkpoints = null;
        CheckpointsResolved = false;
        StartProgress = StartTile = NoCheckStartTile = -1;
        OverlayTextManager = null;
    }

    public void Destroy()
    {
        // 禁用或重建只卸下覆盖层，不代表玩家放弃了这一局。仍保存最佳记录和还原原生 UI。
        try { HideCore(cancelUnplayedAttempt: false); }
        catch (Exception e) { Loader.Warning($"Overlay destroy cleanup failed: {e.Message}"); }
        finally
        {
            TemplateEngine.ResetRuntime(clearBindings: true);
            Tags.GameTags.ResetAnimationStates();
            if (GameObject != null) Object.Destroy(GameObject);
            GC.SuppressFinalize(this);
        }
    }
}
