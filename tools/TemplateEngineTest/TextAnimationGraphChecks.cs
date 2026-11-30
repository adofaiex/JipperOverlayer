using System;
using System.Linq;
using JipperOverlayer.Overlayer.Animation;
using Newtonsoft.Json;

internal static class TextAnimationGraphChecks
{
    internal static void Run()
    {
        var graph = new TextAnimationGraph();
        var trigger = new TextAnimationNode { Id = "start", Kind = TextAnimationNodeKind.Trigger, Trigger = TextAnimationTrigger.Manual, X = 47 };
        var delay = new TextAnimationNode { Id = "wait", Kind = TextAnimationNodeKind.Delay, Seconds = 0.5f };
        var first = new TextAnimationNode { Id = "scale", Kind = TextAnimationNodeKind.Tween, Seconds = 0.25f, Channel = TextAnimationChannel.Scale };
        var second = new TextAnimationNode { Id = "fade", Kind = TextAnimationNodeKind.Tween, Seconds = 0.5f, Channel = TextAnimationChannel.Opacity };
        var output = new TextAnimationNode { Id = "out", Kind = TextAnimationNodeKind.Output, Span = "value" };
        graph.Nodes.AddRange(new[] { trigger, delay, first, second, output });
        Connect("start", "scale");
        Connect("start", "wait");
        Connect("wait", "fade");
        Connect("scale", "out");
        Connect("fade", "out");
        graph.Nodes.Add(new TextAnimationNode { Id = "start2", Kind = TextAnimationNodeKind.Trigger });
        Check(!graph.CanConnect("start", "start2", out _), "reject trigger-to-trigger: no input port");
        Check(!graph.CanConnect("fade", "wait", out _), "reject cycle");
        Check(!graph.CanConnect("out", "wait", out _), "reject output departure");
        Check(!graph.CanConnect("start", "scale", out _), "reject duplicate link");
        Check(!graph.CanConnect("wait", "out", out _), "reject delay to output");
        Check(TextAnimationProgram.TryCompile(graph, out var program, out _), "compile graph");
        var track = program.Tracks.Single();
        Check(track.Clips.Single(x => x.Tween.Id == "scale").Start == 0, "immediate branch");
        Check(track.Clips.Single(x => x.Tween.Id == "fade").Start == 0.5, "delayed parallel branch");
        Check(track.Clips.All(c => c.Span == "value") && track.Duration == 1, "span and duration");
        graph.Touch();
        var copy = JsonConvert.DeserializeObject<TextAnimationGraph>(JsonConvert.SerializeObject(graph));
        Check(copy.Revision == 0 && copy.Nodes[0].X == 47 && copy.Edges.Count == graph.Edges.Count && copy.TryValidate(out _), "persist nodes, positions, and edges but not revision");
        Check(TextAnimationProgram.TryCompile(copy, out var restored, out _) && restored.Tracks.Single().Duration == track.Duration, "restored graph playback");
        second.Seconds = float.NaN;
        Check(!graph.TryValidate(out _), "reject nonfinite duration");
        CheckDuplicateTweenOutputs();
        CheckRoutes();
        Console.WriteLine("Text animation graph checks: 19 passed; wire checks: 9 passed");

        void Connect(string from, string to)
        {
            Check(graph.CanConnect(from, to, out _), "valid link " + from + " -> " + to);
            graph.Edges.Add(new TextAnimationEdge { From = from, To = to });
        }
    }

    private static void CheckDuplicateTweenOutputs()
    {
        var graph = new TextAnimationGraph();
        graph.Nodes.AddRange(new[]
        {
            new TextAnimationNode { Id = "trigger", Kind = TextAnimationNodeKind.Trigger },
            new TextAnimationNode { Id = "tween", Kind = TextAnimationNodeKind.Tween },
            new TextAnimationNode { Id = "out1", Kind = TextAnimationNodeKind.Output },
            new TextAnimationNode { Id = "out2", Kind = TextAnimationNodeKind.Output },
        });
        graph.Edges.Add(new TextAnimationEdge { From = "trigger", To = "tween" });
        graph.Edges.Add(new TextAnimationEdge { From = "tween", To = "out1" });
        Check(!graph.CanConnect("tween", "out2", out _), "reject editor link to second output");
        graph.Edges.Add(new TextAnimationEdge { From = "tween", To = "out2" });
        Check(!graph.TryValidate(out _), "reject restored graph with multiple outputs");
    }

    private static void CheckRoutes()
    {
        var forward = new TextAnimationWire(100, 60, 300, 100, 47, true);
        Check(forward.Point(0) == (100, 60) && forward.Point(forward.SegmentCount) == (300, 100), "wire anchors to both ports");
        Check(forward.Hits(150, 60, 0) && forward.Hits(200, 80, 0) && forward.Hits(250, 100, 0), "all three forward runs are hittable");
        Check(forward.Hits(200, 60, 0) && forward.Hits(200, 100, 0), "forward corners are included");
        Check(forward.Hits(206, 80, 7) && !forward.Hits(208, 80, 7), "hit tolerance includes a narrow band");
        var backward = new TextAnimationWire(460, 72, 52, 82, 47, true);
        Check(backward.Point(2) == (481, 129) && backward.Point(3) == (31, 129), "backward wire exits right, then loops below cards");
        Check(backward.Hits(481, 100, 0) && backward.Hits(196, 129, 0) && backward.Hits(31, 110, 0), "long backward run and both verticals have no gap");
        Check(!backward.Hits(196, 82, 7) && backward.Hits(42, 82, 0), "only the routed line is clickable and the input is approached from the left");
        var loose = new TextAnimationWire(460, 72, 52, 82, 47, false);
        Check(loose.Hits(196, 72, 0) && loose.Point(loose.SegmentCount) == (52, 82), "loose preview ends at the pointer without a backward detour");
        var flat = new TextAnimationWire(50, 0, 180, 0, 47, true);
        Check(flat.Hits(115, 0, 0) && !flat.Hits(115, 10, 7), "zero-height middle segment joins horizontal strokes");
    }

    private static void Check(bool condition, string assertion)
    {
        if (!condition) throw new InvalidOperationException("Text animation graph: " + assertion);
    }
}
