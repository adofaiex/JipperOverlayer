namespace JipperOverlayer.Overlayer.Localization;

public static class Tr
{
    public enum Key
    {
        Size, ShowProgress, ShowAccuracy, ShowXAccuracy,
        ShowMusicTime, ShowMapTime, ShowMapIfNo,
        TimeTextType, TimeTextKorean, TimeTextEnglish,
        ShowCheckpoint, ShowBest,
        ShowProgressBar, ShowCombo, EnableAutoCombo, ComboColorMax,
        ShowBpm, BpmColorMax, ShowJudgement, JudgementUp, ShowXPerfectInJudgement, ShowAutoInXPerfect,
        ShowTimingScale, ShowTimingWindow, ShowAttempt, ShowFullAttempt,
        ExtendedOverlayMode, ShowFps, ShowAuthor, ShowState,
        ShowDeath, ShowStart, ShowTiming,
        HideDebugText, RemoveAutoReq, CheckPseudo, AllowELCombo, AllowOrangeCombo, ComboTitleAltOnNonPerfect,
        LangLabel,
        Font, CustomPositions, ResetPositions,
        TextSettings, AlignMain, AlignBpm, AlignJudge, AlignCombo, AlignComboVal, AlignTiming, AlignAttempt, ApplyAlignment, AlignReset,
        StyleBold, StyleItalic, StyleUnderline, StyleStrike, StyleHighlight,
        ProgressColor, AccuracyColor, XaccuracyColor,
        MusicTimeColor, MapTimeColor, BestColor,
        ProgressBarColor, ProgressBarBgColor, ProgressBarBorderColor,
        ComboColor, BpmColor, AddColorStop, Delete, Percent,
        CustomLabels,
        General, Display, ProgressAccuracy, TimeSection,
        ProgressBarBest, ComboSection, BpmSection, JudgementOther,
        DisplayOptions, BehaviorOptions,
        FPSRefreshRate, DecimalPrecision,
        Coop,
        PosMain, PosBPM, PosJudge,
        PosP1, PosP2, PosP3, PosP4,
        PosCombo, PosTiming, PosAttempt, PosProgBar,
        FpsColor, AuthorColor, StateDefaultColor, StateAutoTileColor, StateAutoColor, StatePerfectColor,
        StateCompleteColor, StateClearColor, StateNoMissColor, StatePerfectionistColor,
        DeathColor, StartColor, TimingColor, JComboColor,
        DisplayOrder, ResetOrder,
        ElemProgress, ElemAccuracy, ElemXAccuracy, ElemMusicTime, ElemMapTime,
        ElemCheckpoint, ElemBest, ElemBPM, ElemAttempt, ElemTimingScale,
        ElemFPS, ElemAuthor, ElemState, ElemDeath, ElemStart, ElemTiming,
        BpmLineTile, BpmLineCur, BpmLineKps,
        AttemptLineAttempt, AttemptLineFull,
        ComboLineReversed,
        PatchBetaWatermark, PatchLevelName, RepositionAutoText,
        TextEffects, TextEffectShadow, TextEffectShadowColor, TextEffectShadowSoftness,
        TextEffectShadowOffsetX, TextEffectShadowOffsetY,
        TextEffectOutline, TextEffectOutlineColor, TextEffectOutlineWidth, TextEffectOutlineSoftness,
        TextEffectPerSlot, TextEffectCopyGlobal,
        DetailedProgress, TimeDecimals,
        ShowXScore, XScoreColor, TextType,
        ElemAvgTiming, ElemXScore, ElemPAcc, ElemPXAcc, ElemPXScore,
        ScoreFormat, PotentialDisplay, TimingDisplay,
        PotCur, PotPot, PotBoth, PotBothOne,
        XfmtValue, XfmtWithMax, XfmtMaxMinus,
        TmHit, TmAvg, TmBoth, TmBothOne,
        HelpPotential, HelpXScore, HelpTimingMode,
        Diagnostics, RescanFonts, CopyDiagnostics, DiagnosticsCopied,
        ShowResultsPerfectDetail,
        ShowHitOffset, HitOffsetColor, PosHitOffset, HelpHitOffset,
        GlobalColors, BaseColor, ApplyToAll, ResetAllColors, Preview, AllColorHint,
        OpenLayoutEditor,
        LayoutEditorTitle, LayoutEditorHint, LayoutEditorSnap, LayoutEditorNotPlaying,
        LayoutEditorExit, LayoutEditorHidden, LayoutEditorUndo, LayoutEditorResetAll, LayoutEditorSave,
        SeparatorHint,
        Templates, TemplateHint, CopyTagList, TagListCopied, ResetTemplates,
        TagList, TagListHint, TagCopied,
        CustomText, CustomTextHint, AddLine, StackLayout, FreeLayout, StackMain, StackBpm, StackJudge, StackCombo,
        PerLineAlign, PerLineStyle, PerLineFont, FollowMain, TagSearch, HideTitle, TemplateExamples, ImportBuiltin, LineColor, ShowOutsidePlay, EffectTools, Insert, CustomTags, CustomTagHint, AddTag,
        SfxGradient, SfxAnim, SfxEase, SizeHint,
        AlignTL, AlignT, AlignTR, AlignL, AlignC, AlignR, AlignBL, AlignB, AlignBR,
        StyleCompactRegular, StyleCompactBold, StyleCompactItalic, StyleCompactBoldItalic,
        EnableTagJavaScript, TagJavaScriptHint,
        Count
    }

    private static readonly string[][] Data =
    [
        /* 0  English */ [ "Size", "Show Progress", "Show Accuracy", "Show XAccuracy",
            "Show Music Time", "Show Map Time", "Show Map Time If No Music",
            "Time Text Type", "Korean", "English",
            "Show Checkpoint", "Show Best",
            "Show Progress Bar", "Show Combo", "Enable Auto Combo", "Combo Color Max",
            "Show BPM", "BPM Color Max", "Show Judgement", "Judgement Location Up","Show XPerfect In Judgement",
            "Show Auto In XPerfect",
            "Show Timing Scale", "Show Timing Window", "Show Attempt", "Show Full Attempt",
            "Extended Overlay", "Show FPS", "Show Author", "Show State",
            "Show Death", "Show Start", "Show Timing",
            "Hide Debug Text", "Remove Not Required In Auto", "Check Pseudo", "EL Judgment Combo", "VL Judgment Combo", "Combo Title Alt On Non-Perfect Hit",
            "Language",
            "Font", "Custom Positions", "Reset Positions",
            "Text Settings", "Main", "BPM", "Judge", "Combo Title", "Combo Value", "Timing Scale", "Attempt", "Apply Alignment", "Reset",
            "B", "I", "U", "S", "H",
            "Progress Color", "Accuracy Color", "XAccuracy Color",
            "Music Time Color", "Map Time Color", "Best Color",
            "Progress Bar Color", "Progress Bar Background Color", "Progress Bar Border Color",
            "Combo Color", "BPM Color", "Add Color Stop", "Delete", "Percent", "Custom Labels",
            "General", "Display", "Progress && Accuracy", "Time",
            "Progress Bar && Best", "Combo", "BPM", "Judgement && Other",
            "Display Options", "Behavior Options", "FPS Refresh Rate", "Decimal Precision",
            "Coop",
            "Main", "BPM", "Judge", "P1", "P2", "P3", "P4", "Combo", "Timing", "Attempt", "ProgBar",
            "FPS Color", "Author Color", "State Default Color", "State Auto-tile Color", "State Auto Color", "State Perfect Color",
            "State Complete Color", "State Clear Color", "State No Miss Color", "State Perfectionist Color",
            "Death Color", "Start Color", "Timing Color", "Combo Color",
            "Display Order", "Reset Order",
            "Progress", "Accuracy", "XAccuracy", "Music Time", "Map Time",
            "Checkpoint", "Best", "BPM", "Attempt", "Timing Scale",
            "FPS", "Author", "State", "Death", "Start", "Timing",
            "Tile BPM", "Cur BPM", "KPS",
            "Attempt", "Full Attempt", "Reverse Combo Order",
            "Patch Beta Watermark", "Patch Level Name", "Reposition Auto Text",
            "Text Effects", "Shadow", "Shadow Color", "Shadow Softness",
            "Shadow Offset X", "Shadow Offset Y",
            "Outline", "Outline Color", "Outline Width", "Outline Softness",
            "Custom Effects", "Copy Global Settings",
            "Detailed Progress (cur / total)", "Time With Decimals",
            "Show XScore", "XScore Color", "Text Type",
            "Avg Timing", "XScore", "P.Accuracy", "P.XAccuracy", "P.XScore",
            "Score Format", "Potential Display", "Display Mode",
            "Current only", "Potential only", "Current + Potential (2 lines)", "Current (Potential) one line",
            "Value", "value / max", "value (MAX-n)",
            "Hit offset", "Average", "Offset + Avg (2 lines)", "Offset (Avg) one line",
            "Potential = the final value if every remaining tile gets the top judgement. In coop, both values merge into one line.",
            "Each judged tile: XPerfect = 2 pts, Perfect+/- = 1 pt (game r149+ only).",
            "Hit offset = the latest hit's ms offset; Average = the mean of all hits.",
             "Diagnostics", "Rescan Fonts", "Copy Diagnostics", "Diagnostics copied",
             "Show Perfect Breakdown on Results",
             "Show Hit Offset", "Hit Offset Color", "Hit Offset",
             "Hit offset = the latest hit's ms offset, shown next to the judgement line.",
              "Global Colors", "Base Color", "Apply To All", "Reset All Colors", "Preview",
              "Applies the base hue to every color (keeps each S/V).",
             "Open Layout Editor",
             "Layout Editor", "Click an element to select it, then drag to move. Alt = no snapping, Shift+Arrow = 10px.",
             "Snap to edges / centers", "Enter a level first to edit the layout.",
             "Exit editor", "(hidden)", "Undo", "Reset all", "Save",
             "Small box right of each label row = separator between that label and its value. Default ' | '; Timing Scale / Hit Offset default ' - '. Empty = none.",
             "Text Templates", "Syntax: {Tag}, {Tag:0.00}, {Tag(1)} = coop player index, {{ }} = literal brace. Empty = built-in rendering; a non-empty template replaces that whole line (colors via <color=#RRGGBB>).",
             "Copy Tag List", "Tag list copied", "Reset Templates",
             "Available Tags", "Every tag below works in any template. Click a tag name to copy it.", "Copied",
             "Custom Text Lines", "Extra lines you define yourself. Each line is a template; pick Free to place it with its own X/Y offset, or one of the stack slots (Main / BPM / Judge / Combo) to dock it right under the last line of that group.",
             "Add Line", "Stack", "Free", "Main", "BPM", "Judge", "Combo", "Align", "Style", "Font", "Main", "Search", "Hide Title", "Examples", "Import Built-in", "Text colour", "Show outside play", "Effect tools", "Insert", "Custom tags", "Name = letters/digits/underscore. Template may reference any tag (incl. other custom tags; avoid cycles). Changes apply instantly.", "Add tag", "Gradient", "Animation", "Easing", "Template <size> tag wins",
             "TL", "T", "TR", "L", "C", "R", "BL", "B", "BR",
             "Regular", "B", "I", "B+I",
             "Enable custom JavaScript tags", "JavaScript is off by default. Mark a custom tag JS and enter an expression, e.g. tag(\"Combo\") >= 100 ? \"Milestone!\" : \"\". Only built-in tag reads are allowed." ],

        /* 1  Korean */ [ "크기", "진행도 표시", "정확도 표시", "X정확도 표시",
            "음악 시간 표시", "맵 시간 표시", "음악 없을 때 맵 시간",
            "시간 텍스트 타입", "한국어", "영어",
            "체크포인트 표시", "최고 기록 표시",
            "진행 바 표시", "콤보 표시", "자동 콤보 활성화", "콤보 색상 최대",
            "BPM 표시", "BPM 색상 최대", "판정 표시", "판정 위치 위로","XPerfect 표시",
            "XPerfect 자동 타일 표시",
            "타이밍 스케일 표시", "판정 시간 창 표시", "시도 횟수 표시", "전체 시도 표시",
            "종열 모드", "FPS 표시", "제작자 표시", "상태 표시",
            "사망 표시", "시작 표시", "타이밍 표시",
            "디버그 텍스트 숨기기", "자동에서 불필요한 것 제거", "의사 BPM 확인", "EL 판정 콤보", "VL 판정 콤보", "비퍼펙트 시 콤보 타이틀 변경",
            "언어",
            "글꼴", "사용자 지정 위치", "위치 초기화",
            "텍스트 설정", "메인", "BPM", "판정", "콤보 제목", "콤보 값", "타이밍 스케일", "시도", "정렬 적용", "초기화",
            "B", "I", "U", "S", "H",
            "진행도 색상", "정확도 색상", "X정확도 색상",
            "음악 시간 색상", "맵 시간 색상", "최고 기록 색상",
            "진행 바 색상", "진행 바 배경 색상", "진행 바 테두리 색상",
            "콤보 색상", "BPM 색상", "색상 포인트 추가", "삭제", "퍼센트", "사용자 레이블",
            "일반", "디스플레이", "진행 및 정확도", "시간",
            "진행 바 및 최고 기록", "콤보", "BPM", "판정 및 기타",
            "표시 옵션", "동작 옵션", "FPS 새로고침 속도", "소수점 자릿수",
            "협동",
            "메인", "BPM", "판정", "P1", "P2", "P3", "P4", "콤보", "타이밍", "시도", "프로그레스바",
            "FPS 색상", "제작자 색상", "상태 기본 색상", "상태 자동 타일 색상", "상태 자동 색상", "상태 퍼펙트 색상",
            "상태 완주 색상", "상태 클리어 색상", "상태 노미스 색상", "상태 완벽주의 색상",
            "사망 색상", "시작 색상", "타이밍 색상", "콤보 색상",
            "표시 순서", "순서 초기화",
            "진행도", "정확도", "X정확도", "음악 시간", "맵 시간",
            "체크포인트", "최고 기록", "BPM", "시도", "타이밍 스케일",
            "FPS", "제작자", "상태", "사망", "시작", "타이밍",
            "타일 BPM", "현재 BPM", "KPS",
            "시도 횟수", "전체 시도", "콤보 순서 반전",
            "베타 워터마크 패치", "레벨 이름 패치", "오토 텍스트 재배치",
            "텍스트 효과", "그림자", "그림자 색상", "그림자 부드러움",
            "그림자 오프셋 X", "그림자 오프셋 Y",
            "아웃라인", "아웃라인 색상", "아웃라인 두께", "아웃라인 부드러움",
            "독립 효과", "전체 설정 복사",
            "상세 진행도 (현재 / 전체)", "시간 소수점 표시",
            "XScore 표시", "XScore 색상", "텍스트 타입",
            "평균 타이밍", "XScore", "P.정확도", "P.X정확도", "P.XScore",
            "점수 형식", "잠재값 표시", "표시 모드",
            "현재값만", "잠재값만", "현재+잠재값 (2줄)", "현재값 (잠재값) 한 줄",
            "점수", "점수 / 만점", "점수 (MAX-n)",
            "타격 오프셋", "평균", "오프셋+평균 (2줄)", "오프셋 (평균) 한 줄",
            "잠재값 = 남은 칸을 모두 최고 판정으로 맞췄을 때의 최종 값. 협동에서는 두 값이 한 줄로 병합됩니다.",
            "판정 칸당 XPerfect = 2점, Perfect+/- = 1점 (게임 r149+ 전용).",
            "타격 오프셋 = 직전 타격의 ms 오프셋, 평균 = 전체 타격의 평균.",
             "진단", "글꼴 다시 검색", "진단 정보 복사", "진단 정보를 복사했습니다",
             "결과 화면에 퍼펙트 세부 표시",
             "타격 오차 표시", "타격 오차 색상", "타격 오차",
             "타격 오차 = 직전 타격의 ms 오차. 판정선 옆에 표시됩니다.",
              "전체 색상", "기준 색상", "모두에 적용", "모든 색상 초기화", "미리보기",
              "기준 색상의 색조를 모든 색상에 적용합니다 (각 채도/명도 유지).",
             "레이아웃 편집기 열기",
             "레이아웃 편집기", "요소를 클릭해 선택하고 드래그해 이동. Alt = 스냅 해제, Shift+화살표 = 10px.",
             "가장자리/중앙에 스냅", "레이아웃을 편집하려면 먼저 레벨에 진입하세요.",
             "편집기 닫기", "(숨김)", "실행 취소", "전체 초기화", "저장",
             "레이블 행 오른쪽 작은 입력칸 = 레이블과 값 사이 구분 기호. 기본 ' | ', 판정 스케일/타격 오차는 ' - '. 비우면 없음.",
             "텍스트 템플릿", "문법: {Tag}, {Tag:0.00}, {Tag(1)} = 협동 플레이어 번호, {{ }} = 리터럴 중괄호. 비우면 내장 렌더링, 값이 있으면 해당 줄 전체를 템플릿이 대체합니다 (색상은 <color=#RRGGBB>).",
             "태그 목록 복사", "태그 목록을 복사했습니다", "템플릿 초기화",
             "사용 가능한 태그", "아래 태그는 모든 템플릿에서 사용할 수 있습니다. 태그 이름을 클릭하면 복사됩니다.", "복사됨",
             "사용자 정의 텍스트", "직접 추가하는 줄입니다. 각 줄은 템플릿이며, Free 는 자체 X/Y 위치로, 스택 슬롯(메인 / BPM / 판정 / 콤보)은 해당 그룹의 마지막 줄 바로 아래에 이어서 배치합니다.",
             "줄 추가", "스택", "자유", "메인", "BPM", "판정", "콤보", "정렬", "스타일", "글꼴", "메인", "검색", "제목 숨기기", "예시", "내장 렌더링 가져오기", "텍스트 색상", "플레이 외 표시", "이펙트 도구", "삽입", "커스텀 태그", "이름 = 영문/숫자/밑줄. 템플릿은 모든 태그를 참조할 수 있습니다(다른 커스텀 태그 포함, 순환 금지). 변경 즉시 적용.", "태그 추가", "그라데이션", "애니메이션", "이징", "템플릿 <size> 태그가 우선",
             "좌상", "상", "우상", "좌", "중", "우", "좌하", "하", "우하",
             "보통", "B", "I", "B+I",
             "사용자 JavaScript 태그 활성화", "JavaScript는 기본적으로 꺼져 있습니다. 태그에 JS를 표시하고 식을 입력하세요. 기본 태그 값만 읽을 수 있습니다." ],

        /* 2  Chinese */ [ "大小", "显示进度", "显示准确率", "显示X准确率",
            "显示音乐时间", "显示地图时间", "无音乐时显示地图时间",
            "时间文本类型", "韩文", "英文",
            "显示检查点", "显示最佳",
            "显示进度条", "显示连击", "启用自动方块连击", "连击颜色最大值",
            "显示BPM", "BPM颜色最大值", "显示判定", "判定位置上移","显示XPerfect",
            "XPerfect模式显示自动方块",
            "显示判定区间", "显示判定时间窗", "显示尝试次数", "显示总尝试次数",
            "ExtendedOverlay模式", "显示FPS", "显示作者", "显示状态",
            "显示死亡", "显示开始", "显示时机",
            "隐藏调试文本", "自动模式简化显示", "检测伪BPM", "允许EL判定连击", "允许VL判定连击", "非完美命中时切换连击标题",
            "语言",
            "字体", "自定义位置", "重置位置",
            "文本设置", "主区域", "BPM", "判定", "连击标题", "连击数值", "判定区间", "尝试", "应用对齐", "重置",
            "B", "I", "U", "S", "H",
            "进度颜色", "准确率颜色", "X准确率颜色",
            "音乐时间颜色", "地图时间颜色", "最佳颜色",
            "进度条颜色", "进度条背景颜色", "进度条边框颜色",
            "连击颜色", "BPM颜色", "添加颜色点", "删除", "百分比", "自定义标签",
            "通用", "显示", "进度与准确率", "时间",
            "进度条与最佳", "连击", "BPM", "判定与其他",
            "显示选项", "行为选项", "FPS刷新率", "小数位数",
            "合作",
            "主区域", "BPM", "判定", "P1", "P2", "P3", "P4", "连击", "判定区间", "尝试", "进度条",
            "FPS颜色", "作者颜色", "状态默认颜色", "状态自动方块颜色", "状态自动颜色", "状态完美颜色",
            "状态完成颜色", "状态通关颜色", "状态无Miss颜色", "状态完美主义颜色",
            "死亡颜色", "开始颜色", "时机颜色", "连击颜色",
            "显示顺序", "重置顺序",
            "进度", "准确率", "X准确率", "音乐时间", "地图时间",
            "检查点", "最佳", "BPM", "尝试", "判定区间",
            "FPS", "作者", "状态", "死亡", "开始", "时机",
            "Tile BPM", "当前 BPM", "KPS",
            "尝试", "总尝试", "反转连击顺序",
            "Beta水印调整", "关卡名调整", "自动播放文本重定位",
            "文本特效", "阴影", "阴影颜色", "阴影柔和度",
            "阴影偏移 X", "阴影偏移 Y",
            "描边", "描边颜色", "描边宽度", "描边柔和度",
            "独立特效", "复制全局设置",
            "详细进度（当前 / 总数）", "时间显示小数",
            "显示XScore", "XScore颜色", "文本类型",
            "平均时机", "XScore", "P.准确率", "P.X准确率", "P.XScore",
            "分数格式", "潜力值显示", "显示模式",
            "仅当前值", "仅潜力值", "当前+潜力（两行）", "当前 (潜力) 一行",
            "纯分数", "分数 / 满分", "分数 (MAX-n)",
            "单次偏移", "平均值", "偏移+平均（两行）", "偏移 (平均) 一行",
            "潜力值 = 剩余格全部最高判定时的最终值；合作模式中两个值合并为一行显示",
            "每判定格 XPerfect=2 分、Perfect+/-=1 分（仅游戏 r149+）",
            "单次偏移 = 最近一次打击的毫秒偏移；平均值 = 全部打击的平均偏移",
             "诊断", "重新扫描字体", "复制诊断信息", "诊断信息已复制",
             "结算界面显示完美明细",
             "显示打击误差", "打击误差颜色", "打击误差",
             "打击误差 = 最近一次打击的毫秒偏差，显示在判定条旁",
              "全局颜色", "基准颜色", "应用到所有", "重置所有颜色", "预览",
              "将基准色的色相应用到所有颜色（保留各自饱和度/明度）。",
             "打开布局编辑器",
             "布局编辑器", "点击元素选中，拖动即可移动。Alt = 关闭吸附，Shift+方向键 = 10px。",
             "吸附到边缘/中心", "请先进入关卡再编辑布局。",
             "退出编辑器", "（隐藏）", "撤销", "全部重置", "保存",
             "每行右侧的小输入框 = 该项标签与数值之间的分隔符。默认 ' | '；判定区间/打击误差默认 ' - '；留空则不显示。",
             "文本模板", "语法：{Tag}、{Tag:0.00}、{Tag(1)} = 合作模式玩家序号，{{ }} = 字面花括号。留空 = 内置渲染；填了模板后该行整行由模板接管（颜色用 <color=#RRGGBB>）。",
             "复制 tag 列表", "tag 列表已复制", "重置模板",
             "可用 Tag 列表", "下列 tag 都能写进任意模板；点击 tag 名即可复制 {Tag}。", "已复制",
             "自定义文本行", "自己新增的文本行。每行是一个模板：选「自由」用自己的 X/Y 定位，选主栈 / BPM / 判定 / 连击则接在该组最后一行下面。",
             "添加一行", "进栈", "自由", "主栈", "BPM", "判定", "连击", "对齐", "样式", "字体", "主", "搜索", "隐藏标题", "示例", "导入内置渲染", "文本颜色", "非游玩时显示", "效果工具", "插入", "自定义 tag", "名称 = 字母/数字/下划线。模板可引用任意 tag（含其他自定义 tag，注意别成环）。改完立即生效。", "添加 tag", "渐变", "动画", "缓动", "模板 <size> 优先",
             "左上", "上", "右上", "左", "中", "右", "左下", "下", "右下",
             "常", "B", "I", "B+I",
             "启用自定义 JavaScript tag", "JavaScript 默认关闭。勾选某条自定义 tag 的 JS，再输入表达式，例如 tag(\"Combo\") >= 100 ? \"百连达成！\" : \"\"。只能读取内置 tag。" ],
    ];

    public static string Get(Key key)
    {
        int k = (int)key;
        if (k < 0 || k >= Data[0].Length) return string.Empty;
        if (Main.Settings == null) return Data[0][k];
        int lang = (int)Main.Settings.CurrentLanguage;
        if (lang < 0 || lang >= Data.Length || k >= Data[lang].Length) return Data[0][k];
        return Data[lang][k];
    }

    /// <summary>启动自检：Data 长度必须等于枚举数（Tr.Get 按下标取值，数组错位只会
    /// 静默显示别的文案），再抽查几个插入位附近的哨兵键（英文），把「往中间插了枚举
    /// 却把文案追加到末尾」这类错位暴露到日志。新增 Key 时三语数组要同步插到同位。</summary>
    public static void SelfAudit()
    {
        try
        {
            // 用 Count 哨兵的值 = 真实键数（枚举末尾的 Count 本身不占文案位，
            // 拿 Enum.GetValues().Length 会把哨兵也算进去，永远差 1 误报）。
            int count = (int)Key.Count;
            for (int lang = 0; lang < Data.Length; lang++)
            {
                if (Data[lang].Length == count) continue;
                Loader.Warning($"Tr: 语言 {lang} 文案数 {Data[lang].Length} != 枚举数 {count}，越界键将回退英文");
            }
            (Key, string)[] canaries =
            {
                (Key.HideTitle, "Hide Title"),
                (Key.FollowMain, "Main"),
                (Key.SizeHint, "Template <size> tag wins"),
                (Key.TemplateExamples, "Examples"),
                (Key.AlignTL, "TL"),
                (Key.EnableTagJavaScript, "Enable custom JavaScript tags"),
            };
            foreach (var (key, want) in canaries)
            {
                string got = Data[0][(int)key];
                if (got != want) Loader.Warning($"Tr: 键 {key} 英文文案错位（期望 '{want}'，实际 '{got}'）");
            }
        }
        catch (System.Exception e) { Loader.Warning("Tr: 自检失败 " + e.Message); }
    }

    /// <summary>Union of every character used by any language's UI strings (for glyph pre-baking).</summary>
    public static string CollectOverlayCharacters()
    {
        var set = new System.Collections.Generic.HashSet<char>();
        for (int lang = 0; lang < Data.Length; lang++)
        {
            var arr = Data[lang];
            for (int i = 0; i < arr.Length; i++)
            {
                var s = arr[i];
                for (int j = 0; j < s.Length; j++) set.Add(s[j]);
            }
        }
        return string.Concat(set);
    }
}
