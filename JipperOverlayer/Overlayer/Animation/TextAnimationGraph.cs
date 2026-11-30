using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace JipperOverlayer.Overlayer.Animation;

[JsonConverter(typeof(StringEnumConverter))]
public enum TextAnimationNodeKind { Trigger, Delay, Tween, Output }

[JsonConverter(typeof(StringEnumConverter))]
public enum TextAnimationTrigger { OnBind, Manual, TagChange, Condition }

[JsonConverter(typeof(StringEnumConverter))]
public enum TextAnimationCondition { Equal, NotEqual, Greater, GreaterOrEqual, Less, LessOrEqual, True, False }

[JsonConverter(typeof(StringEnumConverter))]
public enum TextAnimationChannel { PositionX, PositionY, Scale, Rotation, Opacity, Color }

/// <summary>持久化 DAG。边可分叉；汇合取最早到达时间，每次触发只启动每个节点一次。</summary>
public sealed class TextAnimationGraph
{
    public const int MaxNodes = 64;
    public const int MaxEdges = 128;
    public const int MaxClips = 512;
    public const float MaxNodeSeconds = 30;
    public const double MaxTimelineSeconds = 120;
    public bool Enabled = true;
    public List<TextAnimationNode> Nodes = new();
    public List<TextAnimationEdge> Edges = new();

    // Runtime-only invalidation for in-place editor changes. Node layout changes need not call Touch.
    [JsonIgnore]
    public int Revision { get; private set; }

    public void Touch() { unchecked { Revision++; } }

    public bool TryValidate(out string error) => TextAnimationProgram.TryCompile(this, out _, out error);

    /// <summary>Checks an editor edge without mutating the saved graph.</summary>
    public bool CanConnect(string from, string to, out string error)
    {
        if (Edges == null || Edges.Count >= MaxEdges) { error = "Too many edges or missing edge list."; return false; }
        var copy = new TextAnimationGraph { Enabled = Enabled, Nodes = Nodes, Edges = new List<TextAnimationEdge>(Edges) };
        copy.Edges.Add(new TextAnimationEdge { From = from, To = to });
        return copy.TryValidate(out error);
    }

    internal static bool IsId(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 64) return false;
        foreach (char c in value)
            if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-')) return false;
        return true;
    }
}

public sealed class TextAnimationNode
{
    public string Id = Guid.NewGuid().ToString("N");
    public TextAnimationNodeKind Kind;
    // Editor coordinates are persisted but never used for playback.
    public float X, Y;
    public TextAnimationTrigger Trigger;
    public string Tag = "";
    public TextAnimationCondition Condition;
    public string CompareValue = "";
    public float Seconds = 0.25f;
    public TextAnimationChannel Channel;
    public float From, To;
    public string FromColor = "#FFFFFFFF";
    public string ToColor = "#FFFFFFFF";
    public string Ease = "Linear";
    // Empty = whole TMP surface; otherwise an ordinal <anim=id>…</anim> span name.
    public string Span = "";

    internal TextAnimationNode Snapshot() => (TextAnimationNode)MemberwiseClone();

    internal bool SamePlayback(TextAnimationNode other) => other != null
        && Id == other.Id && Kind == other.Kind && Trigger == other.Trigger && Tag == other.Tag
        && Condition == other.Condition && CompareValue == other.CompareValue && Seconds.Equals(other.Seconds)
        && Channel == other.Channel && From.Equals(other.From) && To.Equals(other.To)
        && FromColor == other.FromColor && ToColor == other.ToColor && Ease == other.Ease && Span == other.Span;
}

public sealed class TextAnimationEdge
{
    public string From = "";
    public string To = "";
}
