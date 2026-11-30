using JipperOverlayer.Overlayer;
using UnityEngine;

namespace JipperOverlayer
{
    internal static class Main { internal static Settings Settings; }
    internal sealed class Settings
    {
        internal readonly LabelConfig Labels = new();
        internal readonly ColorConfig Colors = new();
        internal double BpmColorMax => 8000;
        internal double ComboColorMax => 1000;
    }
}

namespace JipperOverlayer.Overlayer
{
    internal sealed class LabelConfig
    {
        public string Progress = "Progress", Accuracy = "Accuracy", XAccuracy = "XAccuracy", MusicTime = "MusicTime", MapTime = "MapTime",
            Checkpoint = "Checkpoint", Best = "Best", TBPM = "TBPM", CBPM = "CBPM", KPS = "KPS", Attempt = "Attempt", FullAttempt = "FullAttempt",
            TimingScale = "TimingScale", XPerfectLabel = "XPerfect", PerfectLabel = "Perfect", GreatLabel = "Great", GoodLabel = "Good",
            FPS = "FPS", Author = "Author", State = "State", Death = "Death", Start = "Start", Timing = "Timing", HitOffset = "HitOffset";
        public string MusicTimeSeparator = " | ", MapTimeSeparator = " | ", CheckpointSeparator = " | ", BestSeparator = " | ", TBPMSeparator = " | ",
            CBPMSeparator = " | ", KPSSeparator = " | ", TimingScaleSeparator = " | ", TimingWindowSeparator = " | ", FPSSeparator = " | ",
            AuthorSeparator = " | ", StateSeparator = " | ", DeathSeparator = " | ", StartSeparator = " | ", TimingSeparator = " | ", HitOffsetSeparator = " | ";
        public string ProgressTemplate, AccuracyTemplate, PotAccuracyTemplate, XAccuracyTemplate, PotXAccuracyTemplate, XScoreTemplate, PotXScoreTemplate,
            MusicTimeTemplate, MapTimeTemplate, CheckpointTemplate, BestTemplate, TbpmTemplate, CbpmTemplate, KpsTemplate, AttemptTemplate, FullAttemptTemplate,
            TimingScaleTemplate, JudgementTemplate, ComboTemplate, TimingWindowTemplate, FpsTemplate, AuthorTemplate, StateTemplate, DeathTemplate,
            StartTemplate, TimingTemplate, AvgTimingTemplate, HitOffsetTemplate;
    }
    internal sealed class ColorConfig
    {
        internal readonly ColorPerDictionary Best = new(), Bpm = new(), Combo = new(), Progress = new();
        internal readonly ColorCache JFps = new(), JAuthor = new(), JStart = new();
    }
    internal sealed class ColorPerDictionary { internal string GetHex(float value) => "FFFFFF"; }
    internal sealed class ColorCache { public static implicit operator Color(ColorCache _) => Color.white; }
}

namespace JipperOverlayer.Overlayer.Util
{
    internal static class GameCompat { internal static string XPerfectHex => "FFFFFF"; }
    internal static class ProgressTemplateGradient { internal static string Export(ColorPerDictionary _) => "FFFFFF"; }
}

namespace JipperOverlayer.Overlayer.Tags
{
    internal static class TagManager
    {
        internal static int CurrentPlayer;
        internal static int DefinitionRevision => 0;
        internal static readonly Dictionary<string, object> Values = new()
        {
            ["XPerfectMs"] = 0d, ["PerfectMs"] = 25d, ["GreatMs"] = 50d, ["GoodMs"] = 75d, ["Newline"] = "\n",
        };
        internal static bool TryInvoke(string name, string[] args, out object value) => Values.TryGetValue(name, out value);
        internal static bool TryGetTagState(string name, out TagState state) { state = TagState.None; return Values.ContainsKey(name); }
        internal static bool IsBlockedState(TagState state) => false;
        internal static bool TryGetCustomTemplate(string name, out string template, out bool script) { template = null; script = false; return false; }
    }
    internal static class GameTags { internal static float SampleEase(string name, float value) => value; }
}

namespace UnityEngine
{
    public readonly record struct Color(int Value) { public static Color white => new(1); }
    internal static class ColorUtility { internal static string ToHtmlStringRGB(Color _) => "FFFFFF"; }
    internal static class Time { internal static float realtimeSinceStartup => 0; }
}

namespace TMPro
{
    internal sealed class TextMeshProUGUI
    {
        public string text;
        public Color color;
        public bool isActiveAndEnabled => true;
        public static implicit operator bool(TextMeshProUGUI text) => text != null;
    }
}
