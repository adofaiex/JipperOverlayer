using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using JipperOverlayer.Overlayer.Tags;
using TMPro;
using UnityEngine;

namespace JipperOverlayer.Overlayer.Animation;

internal sealed class TextAnimationPlayer
{
    private sealed class TrackState
    {
        internal double Started = double.NegativeInfinity;
        internal bool Observed, Condition;
        internal object Previous;
        internal string Template;
    }
    private sealed class Binding
    {
        internal TextMeshProUGUI Text;
        internal TextAnimationGraph Graph;
        internal TextAnimationProgram Program;
        internal TrackState[] States;
        internal int Revision, DefinitionRevision = -1, Player;
        internal string Source, Clean, Template;
        internal readonly List<(string Id, int Start, int End)> Spans = new();
        internal readonly List<(TextAnimationProgram.Clip Clip, float Progress)> Active = new();
        internal readonly List<Vector3[]> Vertices = new();
        internal readonly List<Color32[]> Colors = new();
        internal bool Baseline, Applied;
        internal Action<TMP_TextInfo> Callback;
    }
    private readonly Dictionary<TextMeshProUGUI, Binding> _bindings = new();

    internal string Bind(TextMeshProUGUI text, TextAnimationGraph graph, string resolved)
        => BindTemplate(text, graph, resolved, null);

    internal string BindTemplate(TextMeshProUGUI text, TextAnimationGraph graph, string resolved, string template, int player = 0)
    {
        resolved ??= "";
        if (graph == null && resolved.IndexOf("<anim=", StringComparison.Ordinal) < 0)
        { Unbind(text); return resolved; }
        if (!_bindings.TryGetValue(text, out var b))
        {
            b = new Binding { Text = text, Revision = -1 };
            b.Callback = info => OnMesh(b, info);
            text.OnPreRenderText += b.Callback;
            _bindings.Add(text, b);
        }
        bool sourceChanged = !string.Equals(b.Template, template, StringComparison.Ordinal) || b.Player != player;
        b.Template = template;
        b.Player = player;
        if (!string.Equals(b.Source, resolved, StringComparison.Ordinal))
        {
            b.Source = resolved;
            string clean = StripMarkers(resolved, b.Spans);
            if (!string.Equals(b.Clean, clean, StringComparison.Ordinal)) { Restore(b); b.Baseline = false; }
            b.Clean = clean;
        }
        RefreshProgram(b, graph, sourceChanged);
        return b.Clean;
    }

    private static void RefreshProgram(Binding b, TextAnimationGraph graph, bool sourceChanged)
    {
        int revision = graph?.Revision ?? -1;
        bool graphChanged = !ReferenceEquals(b.Graph, graph) || b.Revision != revision;
        bool definitionsChanged = b.DefinitionRevision != TagManager.DefinitionRevision;
        if (graphChanged || sourceChanged || definitionsChanged)
        {
            ResetObservations(b);
            Restore(b);
            b.Graph = graph;
            b.Revision = revision;
            b.DefinitionRevision = TagManager.DefinitionRevision;
            if (graphChanged)
                b.Program = graph is { Enabled: true } && TextAnimationProgram.TryCompile(graph, out var program, out _) ? program : null;
            b.States = b.Program == null ? null : new TrackState[b.Program.Tracks.Count];
            if (b.Program != null && !b.Baseline) b.Text.SetVerticesDirty();
            if (b.States != null) for (int i = 0; i < b.States.Length; i++)
            {
                b.States[i] = new TrackState();
                if ((graphChanged || sourceChanged || definitionsChanged) && b.Program.Tracks[i].Trigger.Trigger == TextAnimationTrigger.OnBind)
                    b.States[i].Started = Time.realtimeSinceStartup;
            }
        }
    }

    private static void ResetObservations(Binding b)
    {
        if (b.States != null) foreach (var state in b.States) TemplateEngine.ResetSurface(state);
    }

    internal void Unbind(TextMeshProUGUI text)
    {
        if (ReferenceEquals(text, null) || !_bindings.TryGetValue(text, out var b)) return;
        _bindings.Remove(text);
        ResetObservations(b);
        if (text) { text.OnPreRenderText -= b.Callback; Restore(b); }
    }

    internal void Clear()
    {
        foreach (var b in _bindings.Values)
        {
            ResetObservations(b);
            if (b.Text) { b.Text.OnPreRenderText -= b.Callback; Restore(b); }
        }
        _bindings.Clear();
    }

    internal void PlayPreview(TextMeshProUGUI text)
    {
        if (!_bindings.TryGetValue(text, out var b) || b.States == null) return;
        foreach (var state in b.States) state.Started = Time.realtimeSinceStartup;
    }

    internal void Tick()
    {
        double now = Time.realtimeSinceStartup;
        foreach (var b in _bindings.Values)
        {
            if (!b.Text || !b.Text.isActiveAndEnabled) continue;
            RefreshProgram(b, b.Graph, false);
            if (b.Program == null) continue;
            if (!b.Baseline) b.Text.SetVerticesDirty();
            b.Active.Clear();
            for (int i = 0; i < b.States.Length; i++)
            {
                var track = b.Program.Tracks[i];
                var state = b.States[i];
                EvaluateTrigger(track.Trigger, state, now, b.Player);
                double elapsed = now - state.Started;
                if (elapsed < 0 || elapsed >= track.Duration) continue;
                foreach (var clip in track.Clips)
                {
                    if (elapsed < clip.Start) continue;
                    float p = Mathf.Clamp01((float)((elapsed - clip.Start) / clip.Tween.Seconds));
                    b.Active.Add((clip, GameTags.SampleEase(clip.Tween.Ease, p)));
                }
            }
            if (b.Active.Count == 0) { Restore(b); continue; }
            if (!b.Baseline || b.Text.havePropertiesChanged) continue; // TMP invokes OnMesh before uploading rebuilt geometry.
            if (!CopyBaseline(b, b.Text.textInfo)) continue;
            Apply(b, b.Text.textInfo);
            b.Text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }
    }

    private static void EvaluateTrigger(TextAnimationNode node, TrackState state, double now, int player)
    {
        if (node.Trigger is not (TextAnimationTrigger.TagChange or TextAnimationTrigger.Condition)) return;
        state.Template ??= "{" + node.Tag + "}";
        if (!TemplateEngine.TryObserveTag(state.Template, state, player, out var value)) return;
        if (node.Trigger == TextAnimationTrigger.TagChange)
        {
            if (state.Observed && !Equals(value, state.Previous)) state.Started = now;
            state.Previous = value;
        }
        else
        {
            bool test = Compare(node.Condition, value, node.CompareValue);
            if (state.Observed && test && !state.Condition) state.Started = now;
            state.Condition = test;
        }
        state.Observed = true;
    }

    private static bool Compare(TextAnimationCondition condition, object value, string target)
    {
        string actual = Convert.ToString(value, CultureInfo.InvariantCulture);
        if (condition is TextAnimationCondition.True or TextAnimationCondition.False)
            return bool.TryParse(actual, out bool flag) && flag == (condition == TextAnimationCondition.True);
        bool numeric = double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out double a)
            && double.TryParse(target, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        if (!numeric) return condition == TextAnimationCondition.Equal ? string.Equals(actual, target, StringComparison.Ordinal)
            : condition == TextAnimationCondition.NotEqual && !string.Equals(actual, target, StringComparison.Ordinal);
        double b = double.Parse(target, CultureInfo.InvariantCulture);
        return condition switch
        {
            TextAnimationCondition.Equal => a == b, TextAnimationCondition.NotEqual => a != b,
            TextAnimationCondition.Greater => a > b, TextAnimationCondition.GreaterOrEqual => a >= b,
            TextAnimationCondition.Less => a < b, TextAnimationCondition.LessOrEqual => a <= b, _ => false,
        };
    }

    private static string StripMarkers(string input, List<(string Id, int Start, int End)> spans)
    {
        spans.Clear();
        if (input.IndexOf("<anim=", StringComparison.Ordinal) < 0) return input;
        var sb = new StringBuilder(input.Length);
        var stack = new Stack<(string Id, int Start)>();
        for (int i = 0; i < input.Length;)
        {
            if (At(i, "<anim="))
            {
                int end = input.IndexOf('>', i + 6);
                if (end >= 0 && end - i <= 70)
                {
                    string id = input.Substring(i + 6, end - i - 6);
                    if (TextAnimationGraph.IsId(id)) { stack.Push((id, sb.Length)); i = end + 1; continue; }
                }
            }
            if (At(i, "</anim>") && stack.Count != 0)
            {
                var item = stack.Pop();
                spans.Add((item.Id, item.Start, sb.Length));
                i += 7;
                continue;
            }
            sb.Append(input[i++]);
        }
        return sb.ToString();
        bool At(int i, string token) => i + token.Length <= input.Length && string.CompareOrdinal(input, i, token, 0, token.Length) == 0;
    }

    private static void OnMesh(Binding b, TMP_TextInfo info)
    {
        b.Baseline = false;
        b.Applied = false;
        if (b.Program == null || info?.meshInfo == null) return;
        for (int m = 0; m < info.meshInfo.Length; m++)
        {
            var vertices = info.meshInfo[m].vertices;
            var colors = info.meshInfo[m].colors32;
            if (m == b.Vertices.Count) { b.Vertices.Add(null); b.Colors.Add(null); }
            Capture(b.Vertices, m, vertices);
            Capture(b.Colors, m, colors);
        }
        b.Baseline = true;
        if (b.Active.Count != 0) Apply(b, info);
    }
    private static void Capture<T>(List<T[]> store, int i, T[] data)
    {
        if (data == null) { store[i] = null; return; }
        var saved = store[i];
        if (saved == null || saved.Length != data.Length) store[i] = saved = new T[data.Length];
        Array.Copy(data, saved, data.Length);
    }
    private static bool CopyBaseline(Binding b, TMP_TextInfo info)
    {
        if (!b.Baseline || info?.meshInfo == null || info.meshInfo.Length > b.Vertices.Count) return false;
        for (int i = 0; i < info.meshInfo.Length; i++)
        {
            var v = info.meshInfo[i].vertices; var c = info.meshInfo[i].colors32;
            if (b.Vertices[i]?.Length != v?.Length || b.Colors[i]?.Length != c?.Length) return false;
        }
        for (int i = 0; i < info.meshInfo.Length; i++)
        {
            var v = info.meshInfo[i].vertices; var c = info.meshInfo[i].colors32;
            if (v != null) Array.Copy(b.Vertices[i], v, v.Length);
            if (c != null) Array.Copy(b.Colors[i], c, c.Length);
        }
        return true;
    }
    private static void Restore(Binding b)
    {
        b.Active.Clear();
        if (!b.Applied) return;
        if (b.Text && CopyBaseline(b, b.Text.textInfo))
            b.Text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        b.Applied = false;
    }
    private static void Apply(Binding b, TMP_TextInfo info)
    {
        foreach (var entry in b.Active)
        {
            var clip = entry.Clip;
            if (clip.Span.Length == 0) ApplySpan(info, 0, int.MaxValue, clip.Tween, entry.Progress);
            else foreach (var span in b.Spans)
                if (span.Id == clip.Span) ApplySpan(info, span.Start, span.End, clip.Tween, entry.Progress);
        }
        b.Applied = true;
    }
    private static void ApplySpan(TMP_TextInfo info, int start, int end, TextAnimationNode node, float progress)
    {
        Vector3 low = new(float.PositiveInfinity, float.PositiveInfinity, 0);
        Vector3 high = new(float.NegativeInfinity, float.NegativeInfinity, 0);
        bool found = false;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!Select(ch, out var mesh)) continue;
            for (int q = 0; q < 4; q++) { var v = mesh.vertices[ch.vertexIndex + q]; low = Vector3.Min(low, v); high = Vector3.Max(high, v); }
            found = true;
        }
        if (!found) return;
        var center = (low + high) * 0.5f;
        float v0 = Mathf.LerpUnclamped(node.From, node.To, progress);
        Quaternion rotation = node.Channel == TextAnimationChannel.Rotation ? Quaternion.Euler(0, 0, v0) : Quaternion.identity;
        Color32 tint = default;
        if (node.Channel == TextAnimationChannel.Color)
        {
            ColorUtility.TryParseHtmlString("#" + node.FromColor.TrimStart('#'), out var from);
            ColorUtility.TryParseHtmlString("#" + node.ToColor.TrimStart('#'), out var to);
            tint = Color.Lerp(from, to, progress);
        }
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!Select(ch, out var mesh)) continue;
            for (int q = 0; q < 4; q++)
            {
                int j = ch.vertexIndex + q;
                var v = mesh.vertices[j];
                switch (node.Channel)
                {
                    case TextAnimationChannel.PositionX: v.x += v0; break;
                    case TextAnimationChannel.PositionY: v.y += v0; break;
                    case TextAnimationChannel.Scale: v = center + (v - center) * v0; break;
                    case TextAnimationChannel.Rotation: v = center + rotation * (v - center); break;
                    case TextAnimationChannel.Opacity when mesh.colors32 != null && j < mesh.colors32.Length:
                        var c = mesh.colors32[j]; c.a = (byte)Mathf.RoundToInt(c.a * Mathf.Clamp01(v0)); mesh.colors32[j] = c; break;
                    case TextAnimationChannel.Color when mesh.colors32 != null && j < mesh.colors32.Length:
                        var original = mesh.colors32[j]; mesh.colors32[j] = new Color32(tint.r, tint.g, tint.b, (byte)(original.a * tint.a / 255)); break;
                }
                mesh.vertices[j] = v;
            }
        }
        bool Select(TMP_CharacterInfo c, out TMP_MeshInfo mesh)
        {
            mesh = default;
            if (!c.isVisible || c.index < start || c.index >= end || c.materialReferenceIndex < 0 || c.materialReferenceIndex >= info.meshInfo.Length) return false;
            mesh = info.meshInfo[c.materialReferenceIndex];
            return mesh.vertices != null && c.vertexIndex >= 0 && c.vertexIndex + 3 < mesh.vertices.Length;
        }
    }
}
