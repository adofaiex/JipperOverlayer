using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using TMPro;
using UnityEngine;

namespace JipperOverlayer.Overlayer.Tags;

/// <summary>
/// 轻量模板引擎：把「{Tag} / {Tag(args)} / {Tag:format} / {Tag(args):format}」占位符
/// 替换为 tag 求值结果。
/// - {{ 与 }} 是字面花括号；
/// - format 从 tag 名/参数之后第一个不在括号内的冒号切出，应用到 IFormattable 结果（InvariantCulture）；
/// - 未知 tag、参数错误或 tag 抛异常时保留占位符原文，便于用户发现问题；
/// - 解析结果按模板字符串缓存（内容不变不重解析）。
/// </summary>
internal static partial class TemplateEngine
{
    private sealed class Segment
    {
        public bool IsLiteral;
        public string Literal;
        public string TagName;
        public string[] Args;
        public string Format;
        public string Raw;

        // 游玩状态门控（BlockOn*）：标记本身在注册表里，段内只缓存查询结果与上次好值。
        public TemplateNode Node;
        public bool IsNode;
    }

    private sealed class ParsedTemplate
    {
        public Segment[] Segments;
        public int RefreshRevision = -1;
        public bool Live, Animated;
    }

    private static readonly ConditionalWeakTable<string, ParsedTemplate> Cache = new();
    private static string _lastSource;
    private static ParsedTemplate _lastParsed;

    /// <summary>求值模板。空模板返回 null（调用方回退到旧渲染路径）。</summary>
    public static string Evaluate(string template) => Evaluate(template, 0);

    /// <summary>按玩家上下文求值：模板里 player 参数未显式写的 tag（{XPerfect} 等）
    /// 会取这个玩家序号——coop 判定行逐玩家渲染同一个模板的关键。求值完恢复。</summary>
    public static string Evaluate(string template, int player) => EvaluateFor(template, null, player);

    private static ConditionalWeakTable<object, Dictionary<int, RenderState>> _surfaces = new();
    private static Dictionary<object, Dictionary<int, RenderState>> _profileSurfaceBackup;
    private static readonly Dictionary<TextMeshProUGUI, (string Template, int Player, Color BaseColor, bool RefreshOnTick, Func<string, object> ReadSample)> LiveRows = new();
    private static readonly List<TextMeshProUGUI> DeadRows = new();
    internal static int LiveRowBindingCount => LiveRows.Count;
    private static SegmentValue _invocation;
    private static int _depth;
    private static int _observationDepth;
    private static NodeStatus _observationStatus;
    private static int _profileRevision;
    internal static (object Surface, Func<string, object> Read) HostSample { get; private set; }
    internal static bool TryReadHostSample(string name, out object value)
        => (value = HostSample.Read?.Invoke(name)) != null;

    internal static void ResetRuntime(bool clearBindings)
    {
        _surfaces = new();
        if (clearBindings) LiveRows.Clear();
    }

    // Identical templates on reused surfaces still have their last valid samples while paused.
    internal static void RebindProfile()
    {
        LiveRows.Clear();
        _profileRevision++;
    }

    internal static void BeginProfileSwitch() => _profileSurfaceBackup = new();

    internal static void FinishProfileSwitch(bool restore)
    {
        var saved = _profileSurfaceBackup;
        _profileSurfaceBackup = null;
        if (!restore || saved == null) return;
        foreach (var surface in saved)
        {
            _surfaces.Remove(surface.Key);
            if (surface.Value != null) _surfaces.Add(surface.Key, surface.Value);
        }
    }

    private static void BackUpProfileSurface(object surface, bool forEvaluation)
    {
        if (_profileSurfaceBackup == null || _profileSurfaceBackup.ContainsKey(surface)) return;
        _surfaces.TryGetValue(surface, out var previous);
        _profileSurfaceBackup.Add(surface, previous);
        if (!forEvaluation || previous == null) return;
        var editable = new Dictionary<int, RenderState>(previous.Count);
        foreach (var player in previous) editable.Add(player.Key, player.Value.Copy());
        _surfaces.Remove(surface);
        _surfaces.Add(surface, editable);
    }

    internal static void ResetSurface(object surface)
    {
        if (surface == null) return;
        BackUpProfileSurface(surface, forEvaluation: false);
        _surfaces.Remove(surface);
    }

    internal static string EvaluateFor(string template, object surface, int player = 0)
    {
        if (string.IsNullOrEmpty(template)) return null;
        var saved = TagManager.CurrentPlayer;
        TagManager.CurrentPlayer = player;
        try
        {
            if (surface == null) return EvaluateCore(template, new RenderState());
            BackUpProfileSurface(surface, forEvaluation: true);
            var players = _surfaces.GetOrCreateValue(surface);
            if (!players.TryGetValue(player, out var state)) players.Add(player, state = new RenderState());
            return EvaluateCore(template, state);
        }
        finally
        {
            TagManager.CurrentPlayer = saved;
        }
    }

    // Trigger observations need the original primitive type and a persistent custom-tag
    // context, but a retained display string is not a new observation while its source is frozen.
    internal static bool TryObserveTag(string template, object surface, int player, out object value)
    {
        value = null;
        if (string.IsNullOrEmpty(template) || surface == null) return false;
        var parsed = GetParsed(template);
        if (parsed.Segments.Length != 1 || parsed.Segments[0].IsLiteral || parsed.Segments[0].IsNode) return false;
        BackUpProfileSurface(surface, forEvaluation: true);
        var players = _surfaces.GetOrCreateValue(surface);
        if (!players.TryGetValue(player, out var state)) players.Add(player, state = new RenderState());
        state.SetTemplate(template);
        var segment = parsed.Segments[0];
        int saved = TagManager.CurrentPlayer;
        TagManager.CurrentPlayer = player;
        try { return ReadTagValue(segment.TagName, segment.Args, state.Get(segment), out value) == NodeStatus.Value; }
        finally { TagManager.CurrentPlayer = saved; }
    }

    private static NodeStatus ReadTagValue(string name, string[] args, SegmentValue memory, out object value)
    {
        value = null;
        var savedInvocation = _invocation;
        var savedStatus = _observationStatus;
        _observationDepth++;
        _observationStatus = NodeStatus.Value;
        _invocation = memory;
        try
        {
            if (TryReadHostSample(name, out value)) return NodeStatus.Value;
            if (TagManager.TryGetTagState(name, out var gate) && TagManager.IsBlockedState(gate))
                MarkObservationFrozen();
            else if (!TagManager.TryInvoke(name, args, out value) || value == null)
                MarkObservationInvalid();
            return _observationStatus;
        }
        finally
        {
            var status = _observationStatus;
            _invocation = savedInvocation;
            _observationDepth--;
            _observationStatus = savedStatus;
            if (status == NodeStatus.Frozen) MarkObservationFrozen();
            else if (status == NodeStatus.Invalid) MarkObservationInvalid();
        }
    }

    internal static void MarkObservationFrozen()
    {
        if (_observationDepth != 0) _observationStatus = NodeStatus.Frozen;
    }

    private static void MarkObservationInvalid()
    {
        if (_observationDepth != 0 && _observationStatus != NodeStatus.Frozen) _observationStatus = NodeStatus.Invalid;
    }

    /// <summary>保持当前玩家上下文求值（组合 tag 展开内部用：外层模板已设定上下文，
    /// 组合片段里的 {XAccuracy} 等应沿用同一玩家）。</summary>
    internal static string EvaluateKeepContext(string template)
    {
        if (string.IsNullOrEmpty(template)) return null;
        var saved = TagManager.CurrentPlayer;
        try
        {
            var invocation = _invocation;
            var child = invocation == null ? new RenderState() : invocation.Custom ??= new RenderState();
            return EvaluateCore(template, child);
        }
        finally
        {
            TagManager.CurrentPlayer = saved;
        }
    }

    private static string EvaluateCore(string template, RenderState state)
    {
        if (_depth >= 16) { MarkObservationInvalid(); return template; }
        _depth++;
        try
        {
            state.SetTemplate(template);
            var parsed = GetParsed(state.Template);
            var sb = new StringBuilder(template.Length + 32);
            foreach (var seg in parsed.Segments)
            {
                if (seg.IsLiteral) { sb.Append(seg.Literal); continue; }
                var memory = state.Get(seg);
                var saved = _invocation;
                _invocation = memory;
                try
                {
                    if (seg.IsNode)
                    {
                        if (TryEvaluateNode(seg, memory, out var nodeText)) sb.Append(nodeText);
                        else { MarkObservationInvalid(); sb.Append(seg.Raw); }
                        continue;
                    }
                    bool blockable = TagManager.TryGetTagState(seg.TagName, out var flags) && flags != TagState.None;
                    if (!TryReadHostSample(seg.TagName, out var value))
                    {
                        if (blockable && TagManager.IsBlockedState(flags)) { MarkObservationFrozen(); sb.Append(memory.Last ?? seg.Raw); continue; }
                        if (!TagManager.TryInvoke(seg.TagName, seg.Args, out value) || value == null)
                        { MarkObservationInvalid(); sb.Append(seg.Raw); continue; }
                    }
                    var text = FormatValue(value, seg.Format);
                    if (blockable) memory.Last = text;
                    sb.Append(text);
                }
                catch (FormatException) { MarkObservationInvalid(); sb.Append(seg.Raw); }
                finally { _invocation = saved; }
            }
            return sb.ToString();
        }
        finally { _depth--; }
    }

    internal static bool NeedsLiveRefresh(string template, bool animationOnly = false)
    {
        if (string.IsNullOrEmpty(template)) return false;
        var parsed = GetParsed(template);
        if (parsed.RefreshRevision != TagManager.DefinitionRevision)
        {
            var visited = new Dictionary<string, int>(StringComparer.Ordinal);
            parsed.Live = ScanRefresh(parsed, false, 0, visited);
            visited.Clear();
            parsed.Animated = ScanRefresh(parsed, true, 0, visited);
            parsed.RefreshRevision = TagManager.DefinitionRevision;
        }
        return animationOnly ? parsed.Animated : parsed.Live;
    }

    private static bool ScanRefresh(ParsedTemplate template, bool animationOnly, int depth, Dictionary<string, int> visited)
    {
        if (depth >= 16) return false;
        foreach (var seg in template.Segments)
        {
            if (seg.IsLiteral) continue;
            if (seg.TagName == "EasedValue" || seg.TagName == "MovingMan") return true;
            // ColorRange reads its first argument as a tag expression; include nested effects
            // such as ColorRange(EasedValue(Combo), ...) in the live-refresh decision.
            if (seg.TagName == "ColorRange" && seg.Args is { Length: > 0 }
                && ScanRefresh(GetParsed("{" + seg.Args[0] + "}"), animationOnly, depth + 1, visited)) return true;
            if (seg.Node != null && (seg.Node.IsPulse || !animationOnly
                || ScanRefresh(GetParsed(seg.Node.WhenTrue), true, depth + 1, visited)
                || ScanRefresh(GetParsed(seg.Node.WhenFalse), true, depth + 1, visited))) return true;
            // Any built-in value can change independently of the host row's game event.
            // Keep ordinary tags at 10 Hz; only animation dependencies need every frame.
            if (!animationOnly && seg.TagName != "Newline" && TagManager.TryGetTagState(seg.TagName, out _)) return true;
            if (!TagManager.TryGetCustomTemplate(seg.TagName, out var child, out bool script)) continue;
            if (script) { if (!animationOnly) return true; continue; }
            if (visited.TryGetValue(seg.TagName, out int previousDepth) && previousDepth <= depth) continue;
            visited[seg.TagName] = depth;
            if (ScanRefresh(GetParsed(child), animationOnly, depth + 1, visited)) return true;
        }
        return false;
    }

    internal static void RefreshLiveRows(bool tick, bool outsidePlay)
    {
        if (LiveRows.Count == 0) return;
        if (tick || outsidePlay)
        {
            DeadRows.Clear();
            foreach (var entry in LiveRows) if (!entry.Key) DeadRows.Add(entry.Key);
            foreach (var dead in DeadRows) LiveRows.Remove(dead);
            DeadRows.Clear();
        }
        if (outsidePlay) return;
        foreach (var pair in LiveRows)
        {
            var text = pair.Key;
            if (!text || !text.isActiveAndEnabled) continue;
            if ((tick && pair.Value.RefreshOnTick) || NeedsLiveRefresh(pair.Value.Template, true))
                ApplyEvaluated(pair.Value.Template, text, pair.Value.Player, pair.Value.BaseColor, pair.Value.ReadSample);
        }
    }

    /// <summary>tag 返回值字符串化：数值一律 InvariantCulture；format 优先。</summary>
    private static string FormatValue(object value, string format)
    {
        if (value == null) return "";
        if (format != null && value is IFormattable withFormat)
            return withFormat.ToString(format, CultureInfo.InvariantCulture);
        if (value is string s) return s;
        if (value is IFormattable f) return f.ToString(null, CultureInfo.InvariantCulture);
        return value.ToString();
    }

    /// <summary>
    /// 把模板求值结果写入文本；模板为空（null/空串）返回 false，调用方继续走内置渲染。
    /// 模板接管后默认底色置白，判定行可显式指定底色；周期刷新沿用同一底色，
    /// 模板里的 &lt;color&gt; 标签仍可覆盖各片段的颜色。
    /// </summary>
    public static bool TryApply(string template, TextMeshProUGUI text) => TryApply(template, text, 0);

    public static bool TryApply(string template, TextMeshProUGUI text, int player) => TryApply(template, text, player, Color.white);

    internal static bool TryApply(string template, TextMeshProUGUI text, int player, Color baseColor,
        bool refreshOnTick = true, Func<string, object> readSample = null)
    {
        if (!text) return !string.IsNullOrEmpty(template);
        if (string.IsNullOrEmpty(template))
        {
            LiveRows.Remove(text);
            ResetSurface(text);
            return false;
        }
        // Hosts with a dedicated refresh timer (FPS) own ordinary updates; animation still runs per frame.
        if (NeedsLiveRefresh(template)) LiveRows[text] = (template, player, baseColor, refreshOnTick, readSample);
        else LiveRows.Remove(text);
        ApplyEvaluated(template, text, player, baseColor, readSample);
        return true;
    }

    private static void ApplyEvaluated(string template, TextMeshProUGUI text, int player, Color baseColor, Func<string, object> readSample)
    {
        string value;
        var saved = HostSample;
        HostSample = readSample == null ? default : (text, readSample);
        try { value = EvaluateFor(template, text, player); }
        finally { HostSample = saved; }
        if (text.text != value) text.text = value;
        if (text.color != baseColor) text.color = baseColor;
    }

    private static ParsedTemplate GetParsed(string template)
    {
        if (ReferenceEquals(template, _lastSource)) return _lastParsed;
        if (!Cache.TryGetValue(template, out var parsed))
        {
            parsed = Parse(template);
            Cache.Add(template, parsed);
        }
        _lastSource = template;
        _lastParsed = parsed;
        return parsed;
    }

    private static ParsedTemplate Parse(string template)
    {
        var segments = new List<Segment>();
        var literal = new StringBuilder();
        int i = 0, n = template.Length;
        while (i < n)
        {
            char c = template[i];
            if (c == '{')
            {
                if (i + 1 < n && template[i + 1] == '{') { literal.Append('{'); i += 2; continue; }
                int close = FindClosingBrace(template, i + 1);
                if (close < 0) { literal.Append(template, i, n - i); break; }
                FlushLiteral(segments, literal);
                segments.Add(BuildTagSegment(template.Substring(i + 1, close - i - 1)));
                i = close + 1;
            }
            else if (c == '}' && i + 1 < n && template[i + 1] == '}')
            {
                literal.Append('}');
                i += 2;
            }
            else
            {
                literal.Append(c);
                i++;
            }
        }
        FlushLiteral(segments, literal);
        return new ParsedTemplate { Segments = segments.ToArray() };
    }

    /// <summary>找与 start 前那个 { 匹配的 }；参数括号内的 } 不算结束。</summary>
    private static int FindClosingBrace(string s, int start)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = start; i < s.Length; i++)
        {
            if (depth > 0 && ConsumeQuote(s, ref i, ref quote)) continue;
            char c = s[i];
            if (c == '(') depth++;
            else if (c == ')') depth = Math.Max(0, depth - 1);
            else if (c == '}' && depth == 0) return i;
        }
        return -1;
    }

    private static void FlushLiteral(List<Segment> segments, StringBuilder literal)
    {
        if (literal.Length == 0) return;
        segments.Add(new Segment { IsLiteral = true, Literal = literal.ToString() });
        literal.Clear();
    }

    internal static bool IsNodeName(string name) => name == "If" || name == "Pulse";

    private static Segment BuildTagSegment(string content)
    {
        var seg = new Segment { TagName = content, Raw = "{" + content + "}" };

        // 切 format：第一个不在括号内的 ':'
        int depth = 0, colon = -1;
        char quote = '\0';
        for (int i = 0; i < content.Length; i++)
        {
            if (depth > 0 && ConsumeQuote(content, ref i, ref quote)) continue;
            char c = content[i];
            if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ':' && depth == 0) { colon = i; break; }
        }
        string tagPart = content;
        if (colon >= 0)
        {
            tagPart = content.Substring(0, colon);
            seg.Format = content.Substring(colon + 1);
        }

        // 切参数：交给 TagArgParser（引号内、嵌套括号内的逗号不拆分）。
        if (!TagArgParser.TrySplit(tagPart, out var tagName, out var tagArgs))
        {
            // 括号不配对等异常形态：整段当 tag 名，求值失败后原样保留，用户能看出写错了。
            seg.TagName = tagPart.Trim();
            return seg;
        }
        seg.TagName = tagName;
        if (tagArgs.Length > 0) seg.Args = tagArgs;
        seg.IsNode = IsNodeName(tagName);
        if (seg.IsNode) seg.Node = TemplateNode.Parse(tagName, seg.Args);
        return seg;
    }
}
