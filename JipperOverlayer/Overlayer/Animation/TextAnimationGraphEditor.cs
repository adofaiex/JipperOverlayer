using System;
using System.Collections.Generic;
using System.Globalization;
using JipperOverlayer.Overlayer.Localization;
using UnityEngine;

namespace JipperOverlayer.Overlayer.Animation;

/// <summary>Player-side IMGUI editor for one custom text line's animation graph.</summary>
internal sealed class TextAnimationGraphEditor
{
    private const float NodeWidth = 164f, NodeHeight = 62f, HeaderHeight = 26f, PortY = 43f;
    private const float Margin = 24f, CanvasHeight = 300f, MaxPosition = 16000f;
    private static readonly Color Background = new(0.08f, 0.10f, 0.13f);
    private static readonly Color Grid = new(0.14f, 0.17f, 0.22f);
    private static readonly Color Card = new(0.15f, 0.18f, 0.23f);
    private static readonly Color Wire = new(0.57f, 0.72f, 0.88f);
    private static readonly Color Highlight = new(1f, 0.77f, 0.36f);
    private static readonly Color Input = new(0.45f, 0.81f, 0.91f);
    private static readonly Color Output = new(0.52f, 0.91f, 0.67f);
    private static readonly TextAnimationNodeKind[] Kinds =
        { TextAnimationNodeKind.Trigger, TextAnimationNodeKind.Delay, TextAnimationNodeKind.Tween, TextAnimationNodeKind.Output };
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly Dictionary<string, TextAnimationNode> _nodesById = new(StringComparer.Ordinal);
    private readonly int _canvasHint;
    private TextAnimationGraph _graph;
    private TextAnimationNode _selected, _source, _dragged;
    private TextAnimationEdge _selectedEdge;
    private Vector2 _scroll, _dragOffset, _viewSize = new(460f, CanvasHeight);
    private GUIStyle _titleStyle, _detailStyle;
    private float _canvasWidth, _canvasHeight;
    private int _language, _dragControl;
    private bool _heldWire, _movedWire;
    private bool _validate = true, _valid, _invalidNumber;
    private string _validationError, _connectionError;
    private string _secondsText, _fromText, _toText;

    internal TextAnimationGraphEditor() => _canvasHint = GetHashCode();

    internal void Draw(TextAnimationGraph graph, Action preview, int language)
    {
        if (graph == null) return;
        _language = language;
        if (!ReferenceEquals(_graph, graph))
        {
            EndDrag();
            _graph = graph;
            _source = null;
            Select(null);
            _scroll = Vector2.zero;
            _connectionError = null;
            _validate = true;
        }
        if (_selected != null && graph.Nodes?.Contains(_selected) != true) Select(null);
        if (_source != null && graph.Nodes?.Contains(_source) != true) _source = null;
        if (_selectedEdge != null && graph.Edges?.Contains(_selectedEdge) != true) _selectedEdge = null;

        bool runPreview = false;
        using (new GUILayout.VerticalScope(GUI.skin.box))
        {
            GUILayout.Label(L("Text animation graph", "文本动画图", "텍스트 애니메이션 그래프"));
            bool enabled = GUILayout.Toggle(graph.Enabled, L("Enable animation", "启用动画", "애니메이션 활성화"));
            if (enabled != graph.Enabled) { graph.Enabled = enabled; Changed(); }
            DrawAddButtons();
            GUILayout.Label(L("Drag a node by its header. Connect right output to left input by dragging or clicking both ports.",
                "拖动标题移动节点。将右侧输出拖到左侧输入，或依次点两个端口。点选导线可断开。",
                "제목을 끌어 노드를 옮기세요. 오른쪽 출력에서 왼쪽 입력으로 끌거나 두 포트를 차례로 클릭하세요."));
            if ((_graph.Edges?.Count ?? 0) == 0)
                GUILayout.Label(L("Start with Trigger → Tween → Output; insert Delay if needed.",
                    "可从「触发 → 补间 → 输出」开始，按需插入延迟。", "트리거 → 트윈 → 출력 순으로 연결하세요. 필요하면 지연을 추가하세요."));
            DrawCanvas();
            if (_source != null)
            {
                if (GUILayout.Button(L("Cancel connection (Esc)", "取消连线 (Esc)", "연결 취소 (Esc)"))) CancelWire();
            }
            if (_connectionError != null)
                GUILayout.Label(L("Connection rejected: ", "无法连线：", "연결 거부: ") + _connectionError);

            _invalidNumber = false;
            DrawInspector();
            bool incoming = GUI.enabled;
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button(L("Validate", "验证", "검증"))) _validate = true;
                if (_validate) Validate();
                try
                {
                    GUI.enabled = incoming && _valid && !_invalidNumber && graph.Enabled && preview != null;
                    runPreview = GUILayout.Button(L("Preview", "预览", "미리 보기"));
                }
                finally { GUI.enabled = incoming; }
            }
            string status = _invalidNumber
                ? L("Enter a finite number; the previous value is kept.", "请输入有限数值；已保留旧值。", "유한한 수를 입력하세요. 이전 값을 유지합니다.")
                : _valid
                    ? L("Graph is valid.", "动画图有效。", "유효한 그래프입니다.")
                    : L("Invalid graph: ", "动画图无效：", "잘못된 그래프: ") + _validationError;
            GUILayout.Label(status);
        }
        // The host owns playback and may change other UI; this editor's scopes are closed first.
        if (runPreview) preview();
    }

    private void DrawAddButtons()
    {
        using (new GUILayout.HorizontalScope())
        {
            bool incoming = GUI.enabled;
            try
            {
                GUI.enabled = incoming && (_graph.Nodes?.Count ?? 0) < TextAnimationGraph.MaxNodes;
                foreach (TextAnimationNodeKind kind in Kinds)
                    if (GUILayout.Button("+ " + KindName(kind))) AddNode(kind);
            }
            finally { GUI.enabled = incoming; }
        }
        if ((_graph.Nodes?.Count ?? 0) >= TextAnimationGraph.MaxNodes)
            GUILayout.Label(L("Node limit reached.", "节点已达上限。", "노드 한도에 도달했습니다."));
    }

    private void AddNode(TextAnimationNodeKind kind)
    {
        _graph.Nodes ??= new List<TextAnimationNode>();
        _graph.Edges ??= new List<TextAnimationEdge>();
        // Search free slots from the current viewport instead of piling new nodes on each other.
        const float stepX = NodeWidth + 72f, stepY = NodeHeight + 40f;
        float x0 = Mathf.Min(_scroll.x + Margin, MaxPosition);
        float y0 = Mathf.Min(_scroll.y + Margin, MaxPosition);
        int columns = Mathf.Max(1, Mathf.FloorToInt((_viewSize.x - Margin * 2f + 72f) / stepX));
        var slot = new Rect(x0, y0, NodeWidth, NodeHeight);
        for (int row = 0; row <= TextAnimationGraph.MaxNodes; row++)
        {
            for (int col = 0; col < columns; col++)
            {
                float x = x0 + col * stepX;
                float y = y0 + row * stepY;
                if (x > MaxPosition || y > MaxPosition) continue;
                slot.position = new Vector2(x, y);
                if (SlotIsFree(slot)) goto Found;
            }
        }
        // Recover even when the user has scrolled to the coordinate cap. Use a bounded
        // grid so a completely occupied viewport cannot turn this recovery into an
        // unbounded loop after SafePosition clamps the same coordinate.
        slot.position = new Vector2(Margin, Margin);
        bool recovered = false;
        for (int row = 0; row <= TextAnimationGraph.MaxNodes && !recovered; row++)
        {
            for (int col = 0; col < 8; col++)
            {
                slot.position = new Vector2(Margin + col * stepX, Margin + row * stepY);
                if (slot.x <= MaxPosition && slot.y <= MaxPosition && SlotIsFree(slot))
                {
                    recovered = true;
                    break;
                }
            }
        }
        if (!recovered) slot.position = new Vector2(Margin, Margin);
    Found:
        var node = new TextAnimationNode { Kind = kind, X = slot.x, Y = slot.y };
        if (kind == TextAnimationNodeKind.Tween) node.To = 10f;
        _graph.Nodes.Add(node);
        Select(node);
        CancelWire();
        _scroll.x = Mathf.Clamp(_scroll.x, Mathf.Max(0f, slot.xMax + Margin - _viewSize.x), slot.x - Margin);
        _scroll.y = Mathf.Clamp(_scroll.y, Mathf.Max(0f, slot.yMax + Margin - _viewSize.y), slot.y - Margin);
        Changed();
    }

    private bool SlotIsFree(Rect slot)
    {
        var padded = new Rect(slot.x - 12f, slot.y - 12f, slot.width + 24f, slot.height + 24f);
        foreach (TextAnimationNode node in _graph.Nodes)
            if (node != null && padded.Overlaps(Bounds(node))) return false;
        return true;
    }

    private void DrawCanvas()
    {
        Rect outer = GUILayoutUtility.GetRect(100f, CanvasHeight, GUILayout.ExpandWidth(true));
        Event e = Event.current;
        int control = GUIUtility.GetControlID(_canvasHint, FocusType.Passive, outer);
        if (_dragControl != 0 && (_dragControl != control || GUIUtility.hotControl != control)) EndDrag();
        // Match the clip rect used by BeginScrollView with both scrollbars enabled.
        var vertical = GUI.skin.verticalScrollbar;
        var horizontal = GUI.skin.horizontalScrollbar;
        if (outer.width > 1f && outer.height > 1f)
            _viewSize = new Vector2(Mathf.Max(1f, outer.width - vertical.fixedWidth - vertical.margin.left),
                Mathf.Max(1f, outer.height - horizontal.fixedHeight - horizontal.margin.top));
        ComputeCanvas();

        // Test against the visible content, not the whole scrolled coordinate space or scrollbars.
        var visible = new Rect(outer.position, _viewSize);
        bool inside = visible.Contains(e.mousePosition) && outer.Contains(e.mousePosition);
        GUI.BeginGroup(outer);
        try
        {
            var frame = new Rect(0f, 0f, outer.width, outer.height);
            _scroll = GUI.BeginScrollView(frame, _scroll, new Rect(0f, 0f, _canvasWidth, _canvasHeight), true, true);
            try
            {
                CanvasInput(e, control, inside);
                if (e.type == EventType.Repaint) PaintCanvas(e.mousePosition, inside);
            }
            finally { GUI.EndScrollView(inside); }
        }
        finally { GUI.EndGroup(); }
    }

    private void ComputeCanvas()
    {
        _nodesById.Clear();
        _canvasWidth = Mathf.Max(560f, _viewSize.x);
        _canvasHeight = Mathf.Max(360f, _viewSize.y);
        if (_graph.Nodes == null) return;
        foreach (TextAnimationNode node in _graph.Nodes)
        {
            if (node == null) continue;
            if (!string.IsNullOrEmpty(node.Id) && !_nodesById.ContainsKey(node.Id)) _nodesById.Add(node.Id, node);
            Rect card = Bounds(node);
            _canvasWidth = Mathf.Max(_canvasWidth, card.xMax + NodeWidth + 60f);
            _canvasHeight = Mathf.Max(_canvasHeight, card.yMax + NodeHeight + 58f);
        }
    }

    private void CanvasInput(Event e, int control, bool inside)
    {
        EventType type = e.GetTypeForControl(control);
        if (_source != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            CancelWire();
            e.Use();
            return;
        }
        if (_heldWire && GUIUtility.hotControl == control)
        {
            if (!GUI.enabled || _source == null) { EndDrag(); return; }
            if (type == EventType.MouseDrag)
            {
                _movedWire = true;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && e.button == 0)
            {
                bool moved = _movedWire;
                EndDrag();
                var target = inside ? HitNode(e.mousePosition) : null;
                if (target != null && !ReferenceEquals(target, _source)) CompleteWire(target, e.mousePosition, moved);
                else if (moved) CancelWire();
                if (type == EventType.MouseUp) e.Use();
            }
            return;
        }
        if (_dragged != null && GUIUtility.hotControl == control)
        {
            if (e.rawType == EventType.MouseUp || !GUI.enabled || _graph.Nodes?.Contains(_dragged) != true)
            {
                EndDrag();
                if (type == EventType.MouseUp) e.Use();
                return;
            }
            if (type == EventType.MouseDrag)
            {
                Vector2 position = e.mousePosition - _dragOffset;
                float x = Mathf.Clamp(position.x, Margin, MaxPosition);
                float y = Mathf.Clamp(position.y, Margin, MaxPosition);
                if (x != _dragged.X || y != _dragged.Y)
                {
                    _dragged.X = x;
                    _dragged.Y = y;
                    GUI.changed = true; // Positions are saved, but do not affect playback validation.
                }
                e.Use();
            }
            return;
        }
        if (!GUI.enabled) return;
        if (type != EventType.MouseDown || !inside || e.button != 0 || GUIUtility.hotControl != 0) return;

        Vector2 mouse = e.mousePosition;
        GUIUtility.keyboardControl = 0;
        TextAnimationNode node = HitNode(mouse);
        if (node == null)
        {
            Select(null);
            _selectedEdge = HitWire(mouse);
            CancelWire();
        }
        else if (HasOutput(node) && PortHit(OutPort(node), mouse))
        {
            Select(node);
            _source = ReferenceEquals(_source, node) ? null : node;
            _connectionError = null;
            if (_source != null)
            {
                _heldWire = true;
                _movedWire = false;
                _dragControl = control;
                GUIUtility.hotControl = control;
            }
        }
        else if (_source != null && (!HasInput(node) || PortHit(InPort(node), mouse)))
            CompleteWire(node, mouse, false);
        else
        {
            Select(node);
            if (Bounds(node).Contains(mouse) && mouse.y < Bounds(node).y + HeaderHeight)
            {
                _dragged = node;
                _dragOffset = mouse - Bounds(node).position;
                _dragControl = control;
                GUIUtility.hotControl = control;
            }
        }
        e.Use();
    }

    private void CompleteWire(TextAnimationNode target, Vector2 mouse, bool showHint)
    {
        if (!HasInput(target))
        {
            _connectionError = L("Trigger nodes have no input port.", "触发节点没有输入端口，不能接收连线。", "트리거 노드에는 입력 포트가 없습니다.");
            return;
        }
        if (!PortHit(InPort(target), mouse))
        {
            if (showHint) _connectionError = L("Release on the left input port.", "请在节点左侧的输入端口松开。", "왼쪽 입력 포트에서 놓으세요.");
            return;
        }
        if (!_graph.CanConnect(_source.Id, target.Id, out _connectionError)) return;
        _graph.Edges.Add(new TextAnimationEdge { From = _source.Id, To = target.Id });
        Select(target);
        CancelWire();
        Changed();
    }

    private void EndDrag()
    {
        if (_dragControl != 0 && GUIUtility.hotControl == _dragControl) GUIUtility.hotControl = 0;
        _dragControl = 0;
        _dragged = null;
        _heldWire = _movedWire = false;
    }

    private void PaintCanvas(Vector2 mouse, bool inside)
    {
        EnsureStyles();
        var visible = new Rect(Mathf.Round(_scroll.x), Mathf.Round(_scroll.y), _viewSize.x, _viewSize.y);
        var previousColor = GUI.color;
        try
        {
            Fill(visible, Background);
            const float spacing = 24f;
            for (float x = Mathf.Floor(visible.x / spacing) * spacing; x < visible.xMax; x += spacing)
                Fill(new Rect(x, visible.y, 1f, visible.height), Grid);
            for (float y = Mathf.Floor(visible.y / spacing) * spacing; y < visible.yMax; y += spacing)
                Fill(new Rect(visible.x, y, visible.width, 1f), Grid);

            if (_graph.Edges != null)
            {
                foreach (TextAnimationEdge edge in _graph.Edges)
                {
                    if (!TryEndpoints(edge, out var a, out var b)) continue;
                    bool active = ReferenceEquals(edge, _selectedEdge);
                    PaintWire(a, b, visible, active ? Highlight : Wire, active ? 3f : 2f, true);
                }
            }
            if (inside && _source != null)
            {
                TextAnimationNode target = HitNode(mouse);
                bool snapped = target != null && !ReferenceEquals(target, _source) && HasInput(target) && PortHit(InPort(target), mouse);
                PaintWire(OutPort(_source), snapped ? InPort(target) : mouse, visible, Highlight, 2f, snapped);
            }
            if (_graph.Nodes != null)
                foreach (TextAnimationNode node in _graph.Nodes)
                    if (node != null && !ReferenceEquals(node, _selected)) PaintNode(node, visible);
            if (_selected != null) PaintNode(_selected, visible);
        }
        finally { GUI.color = previousColor; }
    }

    private void PaintNode(TextAnimationNode node, Rect visible)
    {
        Rect card = Bounds(node);
        if (!new Rect(card.x - 8f, card.y, card.width + 16f, card.height).Overlaps(visible)) return;
        bool selected = ReferenceEquals(node, _selected);
        Color accent = node.Kind switch
        {
            TextAnimationNodeKind.Trigger => new Color(0.42f, 0.76f, 0.68f),
            TextAnimationNodeKind.Delay => new Color(0.85f, 0.66f, 0.41f),
            TextAnimationNodeKind.Tween => new Color(0.65f, 0.63f, 0.95f),
            _ => new Color(0.51f, 0.74f, 0.95f),
        };
        Fill(card, selected ? Highlight : accent);
        Fill(new Rect(card.x + 2f, card.y + 2f, card.width - 4f, HeaderHeight - 2f), Color.Lerp(Card, accent, 0.34f));
        Fill(new Rect(card.x + 2f, card.y + HeaderHeight, card.width - 4f, card.height - HeaderHeight - 2f), Card);
        GUI.color = Color.white;
        GUI.Label(new Rect(card.x + 10f, card.y + 2f, card.width - 20f, HeaderHeight - 2f), KindName(node.Kind), _titleStyle);
        GUI.Label(new Rect(card.x + 11f, card.y + HeaderHeight, card.width - 22f, card.height - HeaderHeight), Summary(node), _detailStyle);
        if (HasInput(node)) PaintPort(InPort(node), _source != null && !ReferenceEquals(node, _source) ? Highlight : Input);
        if (HasOutput(node)) PaintPort(OutPort(node), ReferenceEquals(node, _source) ? Highlight : Output);
    }

    private static void PaintPort(Vector2 position, Color color)
    {
        Fill(new Rect(position.x - 6f, position.y - 6f, 12f, 12f), Background);
        Fill(new Rect(position.x - 4f, position.y - 4f, 8f, 8f), color);
    }

    private void EnsureStyles()
    {
        if (_titleStyle != null) return;
        _detailStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, richText = false,
            normal = { textColor = new Color(0.86f, 0.90f, 0.97f) },
        };
        _titleStyle = new GUIStyle(_detailStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
    }

    private static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }

    private static TextAnimationWire Route(Vector2 a, Vector2 b, bool toPort)
        => new(a.x, a.y, b.x, b.y, NodeHeight - PortY + 28f, toPort);

    private static void PaintWire(Vector2 a, Vector2 b, Rect visible, Color color, float width, bool toPort)
    {
        var route = Route(a, b, toPort);
        var previous = route.Point(0);
        for (int i = 1; i <= route.SegmentCount; i++)
        {
            var next = route.Point(i);
            // Expand each rect by half the stroke at both ends so its corners meet without gaps.
            float half = width * 0.5f;
            var segment = Rect.MinMaxRect(Mathf.Min(previous.X, next.X) - half, Mathf.Min(previous.Y, next.Y) - half,
                Mathf.Max(previous.X, next.X) + half, Mathf.Max(previous.Y, next.Y) + half);
            if (segment.Overlaps(visible)) Fill(segment, color);
            previous = next;
        }
    }

    private bool TryEndpoints(TextAnimationEdge edge, out Vector2 a, out Vector2 b)
    {
        a = b = default;
        if (edge?.From == null || edge.To == null || !_nodesById.TryGetValue(edge.From, out var from)
            || !_nodesById.TryGetValue(edge.To, out var to)) return false;
        a = OutPort(from);
        b = InPort(to);
        return true;
    }

    private TextAnimationEdge HitWire(Vector2 mouse)
    {
        if (_graph.Edges == null) return null;
        for (int i = _graph.Edges.Count - 1; i >= 0; i--)
        {
            TextAnimationEdge edge = _graph.Edges[i];
            if (TryEndpoints(edge, out var a, out var b) && Route(a, b, true).Hits(mouse.x, mouse.y, 7f)) return edge;
        }
        return null;
    }

    private TextAnimationNode HitNode(Vector2 mouse)
    {
        if (_selected != null && Hits(_selected, mouse)) return _selected;
        if (_graph.Nodes != null)
            for (int i = _graph.Nodes.Count - 1; i >= 0; i--)
            {
                TextAnimationNode node = _graph.Nodes[i];
                if (node != null && Hits(node, mouse)) return node;
            }
        return null;
    }

    private static bool Hits(TextAnimationNode node, Vector2 mouse) => Bounds(node).Contains(mouse)
        || (HasInput(node) && PortHit(InPort(node), mouse)) || (HasOutput(node) && PortHit(OutPort(node), mouse));
    private static bool PortHit(Vector2 port, Vector2 mouse) => (port - mouse).sqrMagnitude <= 81f;
    private static bool HasInput(TextAnimationNode node) => node.Kind != TextAnimationNodeKind.Trigger;
    private static bool HasOutput(TextAnimationNode node) => node.Kind != TextAnimationNodeKind.Output;
    private static Vector2 InPort(TextAnimationNode node) => Bounds(node).position + new Vector2(0f, PortY);
    private static Vector2 OutPort(TextAnimationNode node) => Bounds(node).position + new Vector2(NodeWidth, PortY);
    private static Rect Bounds(TextAnimationNode node) => new(SafePosition(node.X), SafePosition(node.Y), NodeWidth, NodeHeight);
    private static float SafePosition(float value) => float.IsNaN(value) ? Margin : Mathf.Clamp(value, Margin, MaxPosition);

    private void Select(TextAnimationNode node)
    {
        _selectedEdge = null;
        if (ReferenceEquals(_selected, node)) return;
        _selected = node;
        _secondsText = _fromText = _toText = null;
    }

    internal void CancelInteraction()
    {
        EndDrag();
        CancelWire();
    }

    private void CancelWire()
    {
        if (_heldWire) EndDrag();
        _source = null;
        _connectionError = null;
    }

    private void DrawInspector()
    {
        if (_selectedEdge != null)
        {
            GUILayout.Label(L("Selected connection", "已选导线", "선택한 연결"));
            if (GUILayout.Button(L("Disconnect", "断开连接", "연결 끊기"))) RemoveEdge(_selectedEdge);
            return;
        }
        if (_selected == null) return;

        TextAnimationNode node = _selected;
        GUILayout.Label(L("Selected node: ", "已选节点：", "선택한 노드: ") + KindName(node.Kind));
        switch (node.Kind)
        {
            case TextAnimationNodeKind.Trigger:
                EnumField(L("Trigger", "触发方式", "트리거"), ref node.Trigger, TriggerName);
                if (node.Trigger is TextAnimationTrigger.TagChange or TextAnimationTrigger.Condition)
                    TextField(L("Tag", "标签", "태그"), ref node.Tag);
                if (node.Trigger == TextAnimationTrigger.Condition)
                {
                    EnumField(L("Condition", "条件", "조건"), ref node.Condition, ConditionName);
                    if (node.Condition is not (TextAnimationCondition.True or TextAnimationCondition.False))
                        TextField(L("Compare value", "比较值", "비교값"), ref node.CompareValue);
                }
                break;
            case TextAnimationNodeKind.Delay:
                NumberField(L("Delay (s)", "延迟（秒）", "지연(초)"), ref node.Seconds, ref _secondsText);
                break;
            case TextAnimationNodeKind.Tween:
                EnumField(L("Channel", "属性", "속성"), ref node.Channel, ChannelName);
                NumberField(L("Duration (s)", "时长（秒）", "재생 시간(초)"), ref node.Seconds, ref _secondsText);
                if (node.Channel == TextAnimationChannel.Color)
                {
                    TextField(L("From color (#RRGGBBAA)", "起始色 (#RRGGBBAA)", "시작 색상 (#RRGGBBAA)"), ref node.FromColor);
                    TextField(L("To color (#RRGGBBAA)", "结束色 (#RRGGBBAA)", "끝 색상 (#RRGGBBAA)"), ref node.ToColor);
                }
                else
                {
                    NumberField(L("From", "起始值", "시작값"), ref node.From, ref _fromText);
                    NumberField(L("To", "结束值", "끝값"), ref node.To, ref _toText);
                }
                TextField(L("Easing name", "缓动名称", "이징 이름"), ref node.Ease);
                break;
            case TextAnimationNodeKind.Output:
                TextField(L("Span ID (blank = whole line)", "片段 ID（留空 = 整行）", "구간 ID (비우면 전체 줄)"), ref node.Span);
                break;
        }
        if (GUILayout.Button(L("Remove node and its connections", "删除节点及其连线", "노드와 연결 삭제")))
        {
            _graph.Nodes.Remove(node);
            _graph.Edges?.RemoveAll(edge => edge != null && (edge.From == node.Id || edge.To == node.Id));
            if (ReferenceEquals(_source, node)) CancelWire();
            Select(null);
            Changed();
        }
    }

    private void RemoveEdge(TextAnimationEdge edge)
    {
        _graph.Edges.Remove(edge);
        _selectedEdge = null;
        Changed();
    }

    private void EnumField<T>(string label, ref T value, Func<T, string> name) where T : struct, Enum
    {
        T[] values = EnumValues<T>.Values;
        var labels = new string[values.Length];
        for (int i = 0; i < labels.Length; i++) labels[i] = name(values[i]);
        GUILayout.Label(label);
        int current = Array.IndexOf(values, value);
        int next = GUILayout.SelectionGrid(current, labels, 2);
        if (next >= 0 && next < values.Length && next != current)
        {
            value = values[next];
            Changed();
        }
    }

    private static class EnumValues<T> where T : struct, Enum
    {
        internal static readonly T[] Values = (T[])Enum.GetValues(typeof(T));
    }

    private void TextField(string label, ref string value)
    {
        GUILayout.Label(label);
        string current = value ?? "";
        string next = GUILayout.TextField(current);
        if (next != current) { value = next; Changed(); }
    }

    private void NumberField(string label, ref float value, ref string buffer)
    {
        GUILayout.Label(label);
        buffer ??= value.ToString("R", Invariant);
        string next = GUILayout.TextField(buffer);
        bool valid = float.TryParse(next, NumberStyles.Float, Invariant, out float number)
            && !float.IsNaN(number) && !float.IsInfinity(number);
        if (!valid) _invalidNumber = true;
        if (next == buffer) return;
        buffer = next;
        if (valid && number != value) { value = number; Changed(); }
    }

    private void Changed()
    {
        _graph.Touch();
        _connectionError = null;
        _validate = true;
        GUI.changed = true;
    }

    private void Validate()
    {
        _valid = _graph.TryValidate(out _validationError);
        _validate = false;
    }

    private string Summary(TextAnimationNode node) => node.Kind switch
    {
        TextAnimationNodeKind.Trigger => TriggerName(node.Trigger),
        TextAnimationNodeKind.Delay => node.Seconds.ToString("0.###", Invariant) + " s",
        TextAnimationNodeKind.Tween => ChannelName(node.Channel),
        TextAnimationNodeKind.Output => string.IsNullOrEmpty(node.Span) ? L("Whole line", "整行", "전체 줄") : node.Span,
        _ => "",
    };

    private string KindName(TextAnimationNodeKind kind) => kind switch
    {
        TextAnimationNodeKind.Trigger => L("Trigger", "触发", "트리거"),
        TextAnimationNodeKind.Delay => L("Delay", "延迟", "지연"),
        TextAnimationNodeKind.Tween => L("Tween", "补间", "트윈"),
        TextAnimationNodeKind.Output => L("Output", "输出", "출력"),
        _ => kind.ToString(),
    };

    private string TriggerName(TextAnimationTrigger trigger) => trigger switch
    {
        TextAnimationTrigger.OnBind => L("On bind", "绑定时", "바인딩 시"),
        TextAnimationTrigger.Manual => L("Manual", "手动", "수동"),
        TextAnimationTrigger.TagChange => L("Tag change", "标签变化", "태그 변경"),
        TextAnimationTrigger.Condition => L("Condition", "条件", "조건"),
        _ => trigger.ToString(),
    };

    private string ConditionName(TextAnimationCondition condition) => condition switch
    {
        TextAnimationCondition.Equal => "=",
        TextAnimationCondition.NotEqual => "≠",
        TextAnimationCondition.Greater => ">",
        TextAnimationCondition.GreaterOrEqual => "≥",
        TextAnimationCondition.Less => "<",
        TextAnimationCondition.LessOrEqual => "≤",
        TextAnimationCondition.True => L("True", "真", "참"),
        TextAnimationCondition.False => L("False", "假", "거짓"),
        _ => condition.ToString(),
    };

    private string ChannelName(TextAnimationChannel channel) => channel switch
    {
        TextAnimationChannel.PositionX => L("Position X", "位置 X", "위치 X"),
        TextAnimationChannel.PositionY => L("Position Y", "位置 Y", "위치 Y"),
        TextAnimationChannel.Scale => L("Scale", "缩放", "크기"),
        TextAnimationChannel.Rotation => L("Rotation", "旋转", "회전"),
        TextAnimationChannel.Opacity => L("Opacity", "不透明度", "불투명도"),
        TextAnimationChannel.Color => L("Color", "颜色", "색상"),
        _ => channel.ToString(),
    };

    private string L(string en, string zh, string ko) => _language switch
    {
        (int)Language.Chinese => zh,
        (int)Language.Korean => ko,
        _ => en,
    };
}
