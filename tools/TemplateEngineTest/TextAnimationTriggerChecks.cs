using System;
using System.Collections.Generic;
using System.Threading;
using JipperOverlayer.Overlayer;
using JipperOverlayer.Overlayer.Animation;
using JipperOverlayer.Overlayer.Tags;
using TMPro;
using UnityEngine;

internal static class TextAnimationTriggerChecks
{
    private static readonly double[] Values = new double[2];
    private static bool _flag;
    private static int _reads, _checks;
    [Tag("AnimationValue")] private static double Value(int player = 0) => Values[player];
    [Tag("AnimationLive", TagState.None)] private static double Live(int player = 0) => Values[player];
    [Tag("AnimationFlag", TagState.None)] private static bool Flag() => _flag;
    [Tag("AnimationRead", TagState.None)] private static int Read() => ++_reads;

    internal static void Run()
    {
        bool playing = PlaybackState.IsPlaying, paused = PlaybackState.IsPaused, ignore = TagManager.IgnoreGating;
        int currentPlayer = TagManager.CurrentPlayer;
        float time = Time.realtimeSinceStartup;
        var failures = new List<string>();
        _checks = 0;
        try
        {
            TagManager.IgnoreGating = false;
            TagManager.SetCustomTags(new[]
            {
                new CustomTagDef { Name = "AnimationAlias", Template = "{AnimationValue}" },
                new CustomTagDef { Name = "AnimationNested", Template = "{AnimationAlias}" },
                new CustomTagDef { Name = "AnimationPulse", Template = "{Pulse(AnimationValue >= 1,0,1,1000,Linear)}" },
                new CustomTagDef { Name = "AnimationIf", Template = "{If(AnimationValue >= 1,'yes','no')}" },
                new CustomTagDef { Name = "AnimationLazy", Template = "{If(AnimationFlag,'{AnimationValue}{AnimationRead}','{AnimationLive}')}" },
            });
            Scenario("direct pause and resume", () => PauseAndResume("AnimationValue"));
            Scenario("alias pause and resume", () => PauseAndResume("AnimationAlias"));
            Scenario("nested alias pause and resume", () => PauseAndResume("AnimationNested"));
            Scenario("Pulse false-to-true crossing", PulseCrossing);
            Scenario("first paused observation", () => FirstBlockedObservation(true));
            Scenario("first non-playing observation", () => FirstBlockedObservation(false));
            Scenario("frozen If condition", FrozenCondition);
            Scenario("inactive branch stays lazy", LazyBranch);
            Scenario("independent rows", IndependentRows);
            Scenario("independent tracks", IndependentTracks);
            Scenario("independent players", IndependentPlayers);
            Scenario("typed observations and scope restoration", TypedObservations);
            Scenario("resolved text and source edits", SourceChanges);
            Scenario("graph and registry revisions", RevisionChanges);
            Scenario("player rebinding", PlayerRebinding);
            Scenario("OnBind after tag registry changes", OnBindAfterTagRegistryChange);
            Scenario("unbind and clear reset observations", ResetBindings);
        }
        finally
        {
            TagManager.SetCustomTags(Array.Empty<CustomTagDef>());
            PlaybackState.IsPlaying = playing;
            PlaybackState.IsPaused = paused;
            TagManager.IgnoreGating = ignore;
            TagManager.CurrentPlayer = currentPlayer;
            Time.realtimeSinceStartup = time;
        }
        if (failures.Count != 0) throw new InvalidOperationException("Animation trigger checks: " + string.Join("; ", failures));
        Console.WriteLine("Text animation trigger checks: " + _checks + " passed");

        void Scenario(string name, Action run)
        {
            PlaybackState.IsPlaying = true;
            PlaybackState.IsPaused = false;
            Time.realtimeSinceStartup = 0;
            Values[0] = Values[1] = 0;
            _flag = false;
            _reads = 0;
            try { run(); }
            catch (Exception error) { failures.Add(name + ": " + error.Message); }
        }
    }

    internal static void ScriptTagFreeze()
    {
        int initialChecks = _checks;
        bool playing = PlaybackState.IsPlaying, paused = PlaybackState.IsPaused, ignore = TagManager.IgnoreGating;
        int currentPlayer = TagManager.CurrentPlayer;
        double value = Values[0];
        float time = Time.realtimeSinceStartup;
        try
        {
            TagManager.IgnoreGating = false;
            PlaybackState.IsPlaying = true;
            PlaybackState.IsPaused = false;
            Values[0] = 7;
            Time.realtimeSinceStartup = 0;
            TagManager.SetCustomTags(new[]
            {
                new CustomTagDef { Name = "ScriptPause", UseJavaScript = true, Script = "tag('AnimationValue') + 1" },
                new CustomTagDef { Name = "FreshScript", UseJavaScript = true, Script = "tag('AnimationValue') + 1" },
                new CustomTagDef { Name = "NullScript", UseJavaScript = true, Script = "tag('MissingScriptInput') === null" },
            }, scriptsEnabled: true);

            var surface = new object();
            Check(TemplateEngine.EvaluateFor("{ScriptPause}", surface) == "8", "JS tag establishes a display value");
            Thread.Sleep(120);
            PlaybackState.IsPaused = true;
            Check(TemplateEngine.EvaluateFor("{ScriptPause}", surface) == "8", "JS display retains the last good value while paused");
            Check(!TemplateEngine.TryObserveTag("{ScriptPause}", new object(), 0, out _), "a JS tag with a frozen dependency is not a new animation observation");
            Thread.Sleep(120);
            PlaybackState.IsPaused = false;
            Check(TemplateEngine.EvaluateFor("{ScriptPause}", surface) == "8", "unchanged JS input does not change on resume");
            Thread.Sleep(120);
            Values[0] = 8;
            Check(TemplateEngine.EvaluateFor("{ScriptPause}", surface) == "9", "JS tag resumes after a real input change");

            PlaybackState.IsPaused = true;
            Check(TemplateEngine.Evaluate("{FreshScript}") == "{FreshScript}", "a JS tag without a last good value stays unresolved while paused");
            Check(!TemplateEngine.TryObserveTag("{FreshScript}", new object(), 0, out _), "a first frozen JS observation does not create a baseline");
            PlaybackState.IsPaused = false;
            Thread.Sleep(120);
            Check(TemplateEngine.Evaluate("{FreshScript}") == "9", "a first JS value becomes available after unpausing");

            Check(TemplateEngine.Evaluate("{NullScript}") == "True", "a legal null JS input remains distinct from a frozen input");

            TagManager.SetCustomTags(new[]
            {
                new CustomTagDef { Name = "AnimationScript", UseJavaScript = true, Script = "tag('AnimationValue') + 1" },
            }, scriptsEnabled: true);
            Values[0] = 7;
            using (var sample = new Sample("AnimationScript"))
            {
                sample.Tick(0);
                Thread.Sleep(120);
                PlaybackState.IsPaused = true;
                sample.Tick(.1f);
                Check(sample.X == 0, "TagChange ignores a frozen JS result while paused");
                Thread.Sleep(120);
                PlaybackState.IsPaused = false;
                sample.Tick(.2f);
                Check(sample.X == 0, "TagChange does not fire when an unchanged JS input resumes");
                Thread.Sleep(120);
                Values[0] = 8;
                sample.Tick(.3f);
                Check(sample.X == 8, "TagChange still fires for a real JS input change");
            }

            TagManager.SetCustomTags(new[]
            {
                new CustomTagDef { Name = "ConditionScript", UseJavaScript = true, Script = "tag('AnimationValue') + 1" },
            }, scriptsEnabled: true);
            Values[0] = 7;
            using (var sample = new Sample("ConditionScript", TextAnimationTrigger.Condition))
            {
                sample.Graph.Nodes[0].Condition = TextAnimationCondition.Greater;
                sample.Graph.Nodes[0].CompareValue = "7";
                sample.Graph.Touch();
                sample.Rebind();
                sample.Tick(0);
                Thread.Sleep(120);
                PlaybackState.IsPaused = true;
                sample.Tick(.1f);
                Thread.Sleep(120);
                PlaybackState.IsPaused = false;
                sample.Tick(.2f);
                Check(sample.X == 0, "Condition does not fire when an unchanged JS input resumes");
                Thread.Sleep(120);
                Values[0] = 0;
                sample.Tick(.3f);
                Check(sample.X == 0, "Condition can still observe a real transition to false");
                Thread.Sleep(120);
                Values[0] = 7;
                sample.Tick(.4f);
                Check(sample.X == 8, "Condition still fires on a real JS threshold crossing");
            }

            TagManager.SetCustomTags(new[]
            {
                new CustomTagDef { Name = "NotPlayingScript", UseJavaScript = true, Script = "tag('AnimationValue') + 1" },
            }, scriptsEnabled: true);
            Values[0] = 7;
            Check(TemplateEngine.Evaluate("{NotPlayingScript}") == "8", "non-playing JS control has a valid baseline");
            Thread.Sleep(120);
            PlaybackState.IsPlaying = false;
            Check(TemplateEngine.Evaluate("{NotPlayingScript}") == "8", "JS display retains the last good value outside play");
            Check(!TemplateEngine.TryObserveTag("{NotPlayingScript}", new object(), 0, out _), "a non-playing JS dependency is not a new animation observation");
        }
        finally
        {
            TagManager.SetCustomTags(Array.Empty<CustomTagDef>());
            PlaybackState.IsPlaying = playing;
            PlaybackState.IsPaused = paused;
            TagManager.IgnoreGating = ignore;
            TagManager.CurrentPlayer = currentPlayer;
            Values[0] = value;
            Time.realtimeSinceStartup = time;
        }
        Console.WriteLine($"JS tag freeze checks: {_checks - initialChecks} passed");
    }

    private static void PauseAndResume(string tag)
    {
        using var sample = new Sample(tag);
        sample.Tick(0);
        PlaybackState.IsPaused = true;
        sample.Tick(.1f);
        Check(sample.X == 0, "pause does not count as a value change");
        sample.Tick(1.2f);
        PlaybackState.IsPaused = false;
        sample.Tick(1.3f);
        Check(sample.X == 0, "resume does not count as a value change");
        Values[0] = 1;
        sample.Tick(1.4f);
        Check(sample.X == 8, "real value change still starts a clip");
    }

    private static void PulseCrossing()
    {
        using var sample = new Sample("AnimationPulse");
        sample.Tick(0);
        Values[0] = 1;
        sample.Tick(.1f);
        Check(sample.X == 8, "the Pulse wrapper keeps its false baseline between ticks");
    }

    private static void FirstBlockedObservation(bool paused)
    {
        Values[0] = 1;
        PlaybackState.IsPaused = paused;
        PlaybackState.IsPlaying = paused;
        using var sample = new Sample("AnimationAlias");
        sample.Tick(0);
        PlaybackState.IsPaused = false;
        PlaybackState.IsPlaying = true;
        sample.Tick(.1f);
        Check(sample.X == 0, "a blocked first read does not create a placeholder baseline");
        Values[0] = 2;
        sample.Tick(.2f);
        Check(sample.X == 8, "a later real change is observed after the first good read");
    }

    private static void FrozenCondition()
    {
        PlaybackState.IsPaused = true;
        using var sample = new Sample("AnimationIf", TextAnimationTrigger.Condition);
        sample.Graph.Nodes[0].Condition = TextAnimationCondition.Equal;
        sample.Graph.Nodes[0].CompareValue = "yes";
        sample.Graph.Touch();
        sample.Rebind();
        sample.Tick(0);
        Values[0] = 1;
        PlaybackState.IsPaused = false;
        sample.Tick(.1f);
        Check(sample.X == 0, "a frozen If condition is not observed as its raw placeholder");
        Values[0] = 0;
        sample.Tick(.2f);
        Values[0] = 1;
        sample.Tick(.3f);
        Check(sample.X == 8, "the If condition still triggers on a later crossing");
    }

    private static void LazyBranch()
    {
        PlaybackState.IsPaused = true;
        using var sample = new Sample("AnimationLazy");
        sample.Tick(0);
        Values[0] = 1;
        sample.Tick(.1f);
        Check(sample.X == 8 && _reads == 0, "an unselected blocked branch neither freezes nor runs");
    }

    private static void IndependentRows()
    {
        using var first = new Sample("AnimationPulse");
        first.Tick(0);
        Values[0] = 1;
        first.Tick(.1f);
        using var second = new Sample("AnimationPulse");
        second.Tick(.1f);
        Check(first.X == 8 && second.X == 0, "a later row starts with its own Pulse baseline");
    }

    private static void ResetBindings()
    {
        using var sample = new Sample("AnimationAlias");
        sample.Tick(0);
        sample.Player.Unbind(sample.Row);
        Values[0] = 1;
        sample.Rebind();
        sample.Tick(.1f);
        Check(sample.X == 0, "unbind discards previous trigger observations");
        sample.Player.Clear();
        Values[0] = 2;
        sample.Rebind();
        sample.Tick(.2f);
        Check(sample.X == 0, "Hide/Clear discards previous trigger observations");
    }

    private static void IndependentTracks()
    {
        using var sample = new Sample("AnimationPulse");
        sample.Graph.Nodes.Add(new TextAnimationNode { Id = "second", Kind = TextAnimationNodeKind.Trigger,
            Trigger = TextAnimationTrigger.TagChange, Tag = "AnimationAlias" });
        sample.Graph.Edges.Add(new TextAnimationEdge { From = "second", To = "move" });
        sample.Graph.Touch();
        sample.Rebind();
        sample.Tick(0);
        Values[0] = 1;
        sample.Tick(.1f);
        Check(sample.X == 16, "distinct tracks keep separate custom-tag child contexts");
    }

    private static void IndependentPlayers()
    {
        using var first = new Sample("AnimationPulse");
        using var second = new Sample("AnimationPulse", player: 1);
        first.Tick(0);
        second.Tick(0);
        Values[1] = 1;
        int saved = TagManager.CurrentPlayer;
        TagManager.CurrentPlayer = 1;
        try
        {
            first.Tick(.1f);
            Check(TagManager.CurrentPlayer == 1, "a row restores its caller's player context");
            second.Tick(.1f);
        }
        finally { TagManager.CurrentPlayer = saved; }
        Check(first.X == 0 && second.X == 8, "only the player whose Pulse crossed starts a clip");
    }

    private static void TypedObservations()
    {
        var surface = new object();
        int saved = TagManager.CurrentPlayer;
        try
        {
            TagManager.CurrentPlayer = 1;
            Values[0] = 3;
            Check(TemplateEngine.TryObserveTag("{AnimationValue}", surface, 0, out var primitive)
                && primitive is double number && number == 3, "built-in observations retain their numeric type");
            Check(TagManager.CurrentPlayer == 1, "typed observation restores its caller's player");
            PlaybackState.IsPaused = true;
            Check(!TemplateEngine.TryObserveTag("{AnimationAlias}", surface, 0, out _), "a frozen alias is not an observation");
            Check(TagManager.CurrentPlayer == 1, "frozen observation restores its caller's player");
            Check(TemplateEngine.TryObserveTag("{AnimationLive}", surface, 0, out primitive)
                && primitive is double value && value == 3, "a previous freeze does not poison a later observation");
            Check(!TemplateEngine.TryObserveTag("{UnregisteredAnimationTag}", surface, 0, out _), "unknown placeholders are not observations");
            Check(TemplateEngine.TryObserveTag("{AnimationLive}", surface, 0, out _), "an invalid observation does not poison a later one");
        }
        finally { TemplateEngine.ResetSurface(surface); TagManager.CurrentPlayer = saved; }

        PlaybackState.IsPaused = false;
        Values[0] = 0;
        Values[1] = 1;
        const string pulse = "{AnimationPulse}";
        Check(TemplateEngine.TryObserveTag(pulse, surface, 0, out var first) && (string)first == "0", "first player Pulse establishes its baseline");
        Check(TemplateEngine.TryObserveTag(pulse, surface, 1, out var second) && (string)second == "0", "second player Pulse establishes a separate baseline");
        Values[0] = 1;
        Time.realtimeSinceStartup = .1f;
        Check(TemplateEngine.TryObserveTag(pulse, surface, 0, out first) && (string)first == "1", "one shared surface retains the first player's crossing");
        Check(TemplateEngine.TryObserveTag(pulse, surface, 1, out second) && (string)second == "0", "a shared surface does not transfer the crossing to another player");
        TemplateEngine.ResetSurface(surface);
    }

    private static void SourceChanges()
    {
        using var sample = new Sample("AnimationAlias");
        sample.Tick(0);
        Values[0] = 1;
        sample.Rebind(resolved: "1");
        sample.Tick(.1f);
        Check(sample.X == 8, "a changed resolved number does not reset its trigger baseline");
        sample.Rebind(template: "edited source", resolved: "1");
        sample.Tick(.2f);
        Check(sample.X == 0, "an edited source discards the previous clip and observation");
        Values[0] = 2;
        sample.Tick(.3f);
        Check(sample.X == 8, "an edited source observes subsequent real changes");
    }

    private static void RevisionChanges()
    {
        using var sample = new Sample("AnimationAlias");
        sample.Tick(0);
        Values[0] = 1;
        sample.Graph.Touch();
        sample.Tick(.1f);
        Check(sample.X == 0, "a graph revision starts with a fresh observation even before rebind");
        Values[0] = 2;
        sample.Tick(.2f);
        Check(sample.X == 8, "the revised graph still reacts to later data");
        TagManager.SetCustomTags(new[] { new CustomTagDef { Name = "AnimationAlias", Template = "{AnimationLive}" } });
        sample.Tick(.3f);
        Check(sample.X == 0, "a custom-tag definition edit resets its old clip and baseline");
        Values[0] = 3;
        sample.Tick(.4f);
        Check(sample.X == 8, "the edited custom definition still reacts to later data");
    }

    private static void PlayerRebinding()
    {
        using var sample = new Sample("AnimationAlias");
        sample.Tick(0);
        Values[1] = 9;
        sample.Rebind(player: 1);
        sample.Tick(.1f);
        Check(sample.X == 0, "changing a bound player does not compare against the old player");
        Values[1] = 10;
        sample.Tick(.2f);
        Check(sample.X == 8, "the rebound player still reacts to later changes");
    }

    private static void OnBindAfterTagRegistryChange()
    {
        Time.realtimeSinceStartup = 0;
        using var sample = new Sample("AnimationAlias", TextAnimationTrigger.OnBind);
        sample.Tick(.25f);
        Check(sample.X > 0 && sample.X < 8, "OnBind track starts and advances before a tag registry change");

        TagManager.SetCustomTags(new[] { new CustomTagDef { Name = "AnimationAlias", Template = "{AnimationLive}" } });
        sample.Tick(.5f);
        Check(sample.X == 8, "OnBind track restarts when a tag registry change resets its runtime state");
        sample.Tick(.75f);
        Check(sample.X > 0 && sample.X < 8, "restarted OnBind track continues to advance");
    }

    private sealed class Sample : IDisposable
    {
        internal readonly TextAnimationPlayer Player = new();
        internal readonly TextMeshProUGUI Row = new();
        internal readonly TextAnimationGraph Graph = new();
        private int _player;
        internal float X => Row.textInfo.meshInfo[0].vertices[0].x;

        internal Sample(string tag, TextAnimationTrigger trigger = TextAnimationTrigger.TagChange, int player = 0)
        {
            _player = player;
            Graph.Nodes.Add(new TextAnimationNode { Id = "start", Kind = TextAnimationNodeKind.Trigger, Trigger = trigger, Tag = tag });
            Graph.Nodes.Add(new TextAnimationNode { Id = "move", Kind = TextAnimationNodeKind.Tween, Channel = TextAnimationChannel.PositionX, From = 8, To = 0, Seconds = 1 });
            Graph.Nodes.Add(new TextAnimationNode { Id = "out", Kind = TextAnimationNodeKind.Output });
            Graph.Edges.Add(new TextAnimationEdge { From = "start", To = "move" });
            Graph.Edges.Add(new TextAnimationEdge { From = "move", To = "out" });
            Rebind();
        }

        internal void Rebind(string template = "line", string resolved = "0", int? player = null)
        {
            if (player.HasValue) _player = player.Value;
            Row.text = Player.BindTemplate(Row, Graph, resolved, template, _player);
            Row.Render(new[] { new TMP_CharacterInfo { index = 0, materialReferenceIndex = 0, vertexIndex = 0, isVisible = true } },
                new[] { new TMP_MeshInfo { vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(2, 0, 0), new Vector3(3, 0, 0) }, colors32 = new Color32[4] } });
        }

        internal void Tick(float time) { Time.realtimeSinceStartup = time; Player.Tick(); }
        public void Dispose() => Player.Clear();
    }

    private static void Check(bool result, string label)
    {
        if (!result) throw new InvalidOperationException(label);
        _checks++;
    }
}
