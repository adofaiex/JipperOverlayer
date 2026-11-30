using System;
using System.Collections.Generic;

namespace JipperOverlayer.Overlayer.Animation;

internal sealed class TextAnimationProgram
{
    internal sealed class Clip
    {
        internal TextAnimationNode Tween;
        internal string Span;
        internal double Start;
    }

    internal sealed class Track
    {
        internal TextAnimationNode Trigger;
        internal readonly List<Clip> Clips = new();
        internal double Duration;
    }

    internal readonly List<Track> Tracks = new();

    internal static bool TryCompile(TextAnimationGraph graph, out TextAnimationProgram program, out string error)
    {
        program = null;
        error = null;
        if (graph?.Nodes == null || graph.Edges == null || graph.Nodes.Count > TextAnimationGraph.MaxNodes || graph.Edges.Count > TextAnimationGraph.MaxEdges)
            return Fail("Missing graph lists or graph size limit exceeded.", out error);

        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        var nodes = graph.Nodes;
        var outgoing = new List<int>[nodes.Count];
        var indegree = new int[nodes.Count];
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (n == null || !TextAnimationGraph.IsId(n.Id) || byId.ContainsKey(n.Id)
                || !Enum.IsDefined(typeof(TextAnimationNodeKind), n.Kind)) return Fail("Invalid or duplicate node ID.", out error);
            byId.Add(n.Id, i);
            outgoing[i] = new List<int>();
            if (n.Kind is TextAnimationNodeKind.Tween or TextAnimationNodeKind.Delay)
            {
                float min = n.Kind == TextAnimationNodeKind.Tween ? 0.001f : 0;
                if (!(n.Seconds >= min && n.Seconds <= TextAnimationGraph.MaxNodeSeconds)) return Fail("Invalid clip duration.", out error);
            }
            if (n.Kind == TextAnimationNodeKind.Output && !string.IsNullOrEmpty(n.Span) && !TextAnimationGraph.IsId(n.Span))
                return Fail("Invalid output span name.", out error);
            if (n.Kind == TextAnimationNodeKind.Trigger && (!Enum.IsDefined(typeof(TextAnimationTrigger), n.Trigger)
                || !Enum.IsDefined(typeof(TextAnimationCondition), n.Condition) || (n.Tag?.Length ?? 0) > 256 || (n.CompareValue?.Length ?? 0) > 512))
                return Fail("Invalid trigger settings.", out error);
            if (n.Kind == TextAnimationNodeKind.Tween && (!Enum.IsDefined(typeof(TextAnimationChannel), n.Channel)
                || !(Math.Abs(n.From) <= 5000 && Math.Abs(n.To) <= 5000)
                || (n.Channel == TextAnimationChannel.Color && (!ValidHex(n.FromColor) || !ValidHex(n.ToColor)))))
                return Fail("Invalid tween settings or colors.", out error);
        }
        foreach (var edge in graph.Edges)
        {
            if (edge?.From == null || edge.To == null || !byId.TryGetValue(edge.From, out int from) || !byId.TryGetValue(edge.To, out int to)
                || nodes[from].Kind == TextAnimationNodeKind.Output || nodes[to].Kind == TextAnimationNodeKind.Trigger
                || (nodes[to].Kind == TextAnimationNodeKind.Output && nodes[from].Kind != TextAnimationNodeKind.Tween)
                || outgoing[from].Contains(to)) return Fail("Invalid or duplicate wire. Only Tween can feed Output.", out error);
            outgoing[from].Add(to);
            indegree[to]++;
        }
        var order = new List<int>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++) if (indegree[i] == 0) order.Add(i);
        for (int i = 0; i < order.Count; i++)
            foreach (int to in outgoing[order[i]]) if (--indegree[to] == 0) order.Add(to);
        if (order.Count != nodes.Count) return Fail("Loops are not allowed.", out error);

        var result = new TextAnimationProgram();
        int clipCount = 0;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].Kind != TextAnimationNodeKind.Trigger) continue;
            var track = new Track { Trigger = nodes[i].Snapshot() };
            var starts = new double[nodes.Count];
            var outputTweens = new HashSet<int>();
            for (int j = 0; j < starts.Length; j++) starts[j] = double.PositiveInfinity;
            starts[i] = 0;
            foreach (int from in order)
            {
                double at = starts[from];
                if (double.IsPositiveInfinity(at)) continue;
                var node = nodes[from];
                double after = at + (node.Kind is TextAnimationNodeKind.Tween or TextAnimationNodeKind.Delay ? node.Seconds : 0);
                if (after > TextAnimationGraph.MaxTimelineSeconds) return Fail("Timeline exceeds the maximum duration.", out error);
                foreach (int to in outgoing[from])
                {
                    if (nodes[to].Kind == TextAnimationNodeKind.Output)
                    {
                        // Multiple outputs from one tween can apply the same transform twice
                        // to overlapping spans. Use separate Tween nodes for parallel outputs.
                        if (!outputTweens.Add(from)) return Fail("A tween cannot feed more than one output.", out error);
                        if (++clipCount > TextAnimationGraph.MaxClips) return Fail("Too many scheduled clips.", out error);
                        track.Clips.Add(new Clip { Tween = node.Snapshot(), Start = at, Span = nodes[to].Span ?? "" });
                        track.Duration = Math.Max(track.Duration, after);
                    }
                    else starts[to] = Math.Min(starts[to], after);
                }
            }
            if (track.Clips.Count != 0) result.Tracks.Add(track);
        }
        program = result;
        return true;
    }

    private static bool Fail(string reason, out string error) { error = reason; return false; }
    private static bool ValidHex(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        int start = text[0] == '#' ? 1 : 0;
        if (text.Length - start != 6 && text.Length - start != 8) return false;
        for (int i = start; i < text.Length; i++) if (!Uri.IsHexDigit(text[i])) return false;
        return true;
    }
}
