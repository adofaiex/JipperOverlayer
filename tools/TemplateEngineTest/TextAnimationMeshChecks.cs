using System;
using JipperOverlayer.Overlayer.Animation;
using TMPro;
using UnityEngine;

internal static class TextAnimationMeshChecks
{
    internal static void Run()
    {
        float previousTime = Time.realtimeSinceStartup;
        try { RunWithClock(); }
        finally { Time.realtimeSinceStartup = previousTime; }
    }

    private static void RunWithClock()
    {
        var graph = new TextAnimationGraph();
        graph.Nodes.Add(new TextAnimationNode { Id = "start", Kind = TextAnimationNodeKind.Trigger, Trigger = TextAnimationTrigger.Manual });
        graph.Nodes.Add(new TextAnimationNode { Id = "move", Kind = TextAnimationNodeKind.Tween, Channel = TextAnimationChannel.PositionX, From = 8, To = 0, Seconds = 1 });
        graph.Nodes.Add(new TextAnimationNode { Id = "out", Kind = TextAnimationNodeKind.Output, Span = "digits" });
        graph.Edges.Add(new TextAnimationEdge { From = "start", To = "move" });
        graph.Edges.Add(new TextAnimationEdge { From = "move", To = "out" });
        var row = new TextMeshProUGUI();
        var player = new TextAnimationPlayer();
        row.text = player.Bind(row, graph, "A<anim=digits>数</anim>Z");
        Check(row.text == "A数Z", "marker stripped before layout");
        row.Render(new[] { Character(0, 0, 0), Character(1, 1, 0), Character(2, 0, 4) }, new[] { Page(0, 2), Page(10, 1) });
        Time.realtimeSinceStartup = 10;
        player.PlayPreview(row);
        player.Tick();
        Check(X(row, 0, 0) == 0 && X(row, 0, 4) == 4 && X(row, 1, 0) == 18, "only selected fallback submesh offset");
        Time.realtimeSinceStartup = 10.5f;
        player.Tick();
        Check(X(row, 1, 0) == 14, "interpolates from original baseline");
        player.Tick();
        Check(X(row, 1, 0) == 14, "no cumulative motion");
        Time.realtimeSinceStartup = 11.1f;
        player.Tick();
        Check(X(row, 1, 0) == 10, "finished clip restores vertices");
        player.PlayPreview(row);
        player.Tick();
        player.Clear();
        Check(X(row, 1, 0) == 10, "clearing animation restores vertices");
        player.Tick();
        Check(X(row, 1, 0) == 10, "cleared binding no longer updates");
        TextAnimationTriggerChecks.Run();
        Console.WriteLine("Text animation mesh checks: 7 passed");
    }
    private static TMP_CharacterInfo Character(int offset, int page, int vertex) => new() { index = offset, materialReferenceIndex = page, vertexIndex = vertex, isVisible = true };
    private static TMP_MeshInfo Page(int x, int count)
    {
        var page = new TMP_MeshInfo { vertices = new Vector3[count * 4], colors32 = new Color32[count * 4] };
        for (int i = 0; i < page.vertices.Length; i++) page.vertices[i] = new Vector3(x + i, 0, 0);
        return page;
    }
    private static float X(TextMeshProUGUI row, int page, int vertex) => row.textInfo.meshInfo[page].vertices[vertex].x;
    private static void Check(bool value, string name) { if (!value) throw new InvalidOperationException("Mesh: " + name); }
}

namespace TMPro
{
    public partial class TextMeshProUGUI
    {
        public event Action<TMP_TextInfo> OnPreRenderText;
        public TMP_TextInfo textInfo;
        public bool havePropertiesChanged;
        public void SetVerticesDirty() { }
        public void UpdateVertexData(TMP_VertexDataUpdateFlags flags) { }
        internal void Render(TMP_CharacterInfo[] chars, TMP_MeshInfo[] meshes)
        {
            textInfo = new TMP_TextInfo { characterInfo = chars, characterCount = chars.Length, meshInfo = meshes };
            OnPreRenderText?.Invoke(textInfo);
        }
    }
    public class TMP_TextInfo { public TMP_MeshInfo[] meshInfo; public TMP_CharacterInfo[] characterInfo; public int characterCount; }
    public struct TMP_CharacterInfo { public bool isVisible; public int index, materialReferenceIndex, vertexIndex; }
    public struct TMP_MeshInfo { public UnityEngine.Vector3[] vertices; public UnityEngine.Color32[] colors32; }
    [Flags] public enum TMP_VertexDataUpdateFlags { Vertices = 1, Colors32 = 2 }
}

namespace UnityEngine
{
    public struct Vector3(float x0, float y0, float z0)
    {
        public float x = x0, y = y0, z = z0;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public static Vector3 Min(Vector3 a, Vector3 b) => new(Math.Min(a.x,b.x), Math.Min(a.y,b.y), Math.Min(a.z,b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new(Math.Max(a.x,b.x), Math.Max(a.y,b.y), Math.Max(a.z,b.z));
    }
    public struct Quaternion
    {
        public static Quaternion identity => default;
        public static Quaternion Euler(float x, float y, float z) => throw new NotSupportedException();
        public static Vector3 operator *(Quaternion r, Vector3 v) => throw new NotSupportedException();
    }
    public struct Color32(byte r0, byte g0, byte b0, byte a0) { public byte r = r0, g = g0, b = b0, a = a0; }
    public partial record struct Color
    {
        public static Color Lerp(Color a, Color b, float t) => throw new NotSupportedException();
        public static Color LerpUnclamped(Color a, Color b, float t) => throw new NotSupportedException();
        public static implicit operator Color32(Color v) => throw new NotSupportedException();
    }
    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string s, out Color c) => throw new NotSupportedException();
        public static string ToHtmlStringRGB(Color c) => "FFFFFF";
    }
    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Clamp01(float a) => Math.Clamp(a, 0, 1);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static int RoundToInt(float a) => (int)Math.Round(a);
    }
}
