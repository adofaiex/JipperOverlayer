using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Controlled Unity/TMP boundary: Destroy is deferred until FlushDestroy, and Instantiate
// initially shares atlas/material references. This is not a Unity/Mono integration test.
namespace UnityEngine
{
    public class Object
    {
        internal static readonly List<Object> All = new();
        public string name;
        public HideFlags hideFlags;
        public bool PendingDestroy, Destroyed;
        public int DestroyCalls;
        public Object() { All.Add(this); }
        public static void Destroy(Object value)
        {
            if (ReferenceEquals(value, null)) return;
            value.DestroyCalls++;
            value.PendingDestroy = true;
        }
        public static T Instantiate<T>(T value) where T : Object
        {
            var clone = (T)value.MemberwiseClone();
            clone.PendingDestroy = clone.Destroyed = false;
            clone.DestroyCalls = 0;
            All.Add(clone);
            return clone;
        }
        public static void FlushDestroy()
        {
            foreach (var value in All.Where(x => x.PendingDestroy)) value.Destroyed = true;
        }
        public static bool operator ==(Object a, Object b) =>
            ReferenceEquals(a, b) || ((ReferenceEquals(a, null) || a.Destroyed) && (ReferenceEquals(b, null) || b.Destroyed));
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object obj) => ReferenceEquals(this, obj);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
    }
    public class Font : Object
    {
        public Font(string path) { name = Path.GetFileNameWithoutExtension(path); }
    }
    public class Texture2D : Object
    {
        public TextureWrapMode wrapMode;
        public FilterMode filterMode;
        public Texture2D() { }
        public Texture2D(int w, int h, TextureFormat format, bool mipmaps) { }
        public void SetPixels32(Color32[] pixels) { }
        public void Apply(bool mipmaps, bool unreadable) { }
    }
    public class Material : Object
    {
        public Texture2D mainTexture;
        public Material() { }
        public Material(Material source) { mainTexture = source.mainTexture; }
    }
    public static class Resources
    {
        public static T[] FindObjectsOfTypeAll<T>() where T : Object => Object.All.OfType<T>().Where(x => !x.Destroyed).ToArray();
    }
    public static class Mathf { public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max); }
    public enum HideFlags { HideAndDontSave }
    public enum TextureWrapMode { Clamp }
    public enum FilterMode { Bilinear }
    public enum TextureFormat { RGBA32 }
    public enum SpriteMeshType { FullRect }
    public record struct Vector2(float x, float y) { public static Vector2 zero => new(0, 0); }
    public record struct Vector4(float x, float y, float z, float w);
    public record struct Color(float r, float g, float b, float a);
    public record struct Color32(byte r, byte g, byte b, byte a);
    public record struct Rect(float x, float y, float w, float h);
    public class Transform : Object { }
    public class RectTransform : Transform
    {
        public Vector2 anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta;
        public void SetParent(Transform parent, bool worldPositionStays) { }
    }
    public class GameObject : Object
    {
        public GameObject(string n) { name = n; }
        public T AddComponent<T>() where T : new() => new();
    }
    public class Sprite : Object
    {
        public static Sprite Create(Texture2D tex, Rect rect, Vector2 pivot, float ppu, uint extrude, SpriteMeshType mesh, Vector4 border) => new();
    }
}
namespace UnityEngine.UI
{
    public class Image
    {
        public enum Type { Sliced }
        public UnityEngine.Color color;
        public Type type;
        public UnityEngine.Sprite sprite;
    }
}
namespace UnityEngine.TextCore
{
    public struct FaceInfo { public float pointSize, scale, lineHeight, ascentLine, descentLine, capLine; }
    public struct GlyphMetrics(float w, float h, float x, float y, float advance)
    {
        public float width = w, height = h, horizontalBearingX = x, horizontalBearingY = y, horizontalAdvance = advance;
    }
    public class Glyph { public GlyphMetrics metrics; }
}
namespace TMPro
{
    using UnityEngine;
    using UnityEngine.TextCore;
    public class TMP_Character { public Glyph glyph; }
    public class TMP_FontAsset : Object
    {
        public static bool FailCreation;
        public int BakeCalls;
        public List<TMP_FontAsset> fallbackFontAssetTable = new();
        public Material material = new();
        public Texture2D[] atlasTextures = { new() };
        public Dictionary<uint, TMP_Character> characterLookupTable = new();
        public List<Glyph> glyphTable = new();
        public FaceInfo faceInfo = new() { pointSize = 10, scale = 1, capLine = 7 };
        public static TMP_FontAsset CreateFontAsset(Font font) => FailCreation ? null : new TMP_FontAsset { name = font.name + " TMP" };
        public bool HasCharacter(char c, bool searchFallbacks, bool tryAddCharacter) => characterLookupTable.ContainsKey(c);
        public void ReadFontAssetDefinition() { }
        public bool TryAddCharacters(string chars, out string missing, bool includeFeatures = false) { BakeCalls++; missing = ""; return true; }
    }
}
public static class Loader
{
    public static string ModPath;
    public static void Log(string message) { }
    public static void Warning(string message) { }
    public static void Error(string message) { }
}
public static class Main { public static Settings Settings = new(); }
public class Settings { public string FontName; public int FontIndex; public LabelConfig Labels; }
public class LabelConfig { public string Label; }
public static class VersionSafe { public static bool IsV141OrLater = true; }
public static class RDConstants
{
    public sealed class Data { public TMPro.TMP_FontAsset chineseFontTMPro; }
    public static Data data = new();
}
public static class RDString
{
    public sealed class Data { public TMPro.TMP_FontAsset fontTMP; }
    public static Data fontData = new();
}
namespace JipperOverlayer.Overlayer.Localization
{
    public static class Tr { public static string CollectOverlayCharacters() => ""; }
}
