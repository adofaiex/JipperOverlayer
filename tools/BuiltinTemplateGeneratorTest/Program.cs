using JipperOverlayer;
using JipperOverlayer.Overlayer.Tags;

int checks = 0, failures = 0;
var settings = Main.Settings = new Settings();
BuiltinTemplateGenerator.FillAll(settings);
string template = settings.Labels.TimingWindowTemplate;

TagManager.Values["XPerfectMs"] = 0d;
string withoutX = TemplateEngine.Evaluate(template);
const string expectedWithoutX = "<color=#60FF4E>Perfect</color> | ±25ms\n<color=#A0FF4E>Great</color> | ±50ms\n<color=#FF6F4E>Good</color> | ±75ms";
Check("r148 body contains exactly three window rows", expectedWithoutX, withoutX);
Check("r148 body has no leading blank row", false, withoutX.StartsWith('\n'));
Check("BPM wrapper adds exactly one separator before r148 window", false, ("\n" + withoutX).StartsWith("\n\n"));

TagManager.Values["XPerfectMs"] = 12d;
string withX = TemplateEngine.Evaluate(template);
const string expectedWithX = "<color=#FFFFFF>XPerfect</color> | ±12ms\n<color=#60FF4E>Perfect</color> | ±25ms\n<color=#A0FF4E>Great</color> | ±50ms\n<color=#FF6F4E>Good</color> | ±75ms";
Check("valid XPerfect body contains exactly four window rows", expectedWithX, withX);
Check("valid XPerfect body has no leading blank row", false, withX.StartsWith('\n'));

TagManager.Values["XPerfectMs"] = 0d;
Check("same imported template drops optional row without leaving blank row", expectedWithoutX, TemplateEngine.Evaluate(template));
TagManager.Values["XPerfectMs"] = 12d;
Check("same imported template restores optional row with one separator", expectedWithX, TemplateEngine.Evaluate(template));

settings.Labels.XPerfectLabel = "X\"Quoted\"\\Line,(test)";
settings.Labels.TimingWindowSeparator = " \\\" ; ";
BuiltinTemplateGenerator.FillAll(settings);
string escaped = TemplateEngine.Evaluate(settings.Labels.TimingWindowTemplate);
Check("quoted and backslash label remains literal in optional branch", true,
    escaped.StartsWith("<color=#FFFFFF>X\"Quoted\"\\Line,(test)</color> \\\" ; ±12ms\n<color=#60FF4E>Perfect"));
Check("escaped optional row still yields exactly four rows", 4, escaped.Split('\n').Length);
TagManager.Values["XPerfectMs"] = 0d;
string escapedWithoutX = TemplateEngine.Evaluate(settings.Labels.TimingWindowTemplate);
Check("escaped optional row can disappear without a blank first row", true,
    escapedWithoutX.StartsWith("<color=#60FF4E>Perfect</color> \\\" ; ±25ms\n"));

Console.WriteLine($"Builtin template generator checks: {checks - failures} passed, {failures} failed");
return failures == 0 ? 0 : 1;

void Check<T>(string label, T expected, T actual)
{
    checks++;
    bool ok = EqualityComparer<T>.Default.Equals(expected, actual);
    Console.WriteLine($"[{(ok ? "PASS" : "FAIL")}] {label}: expected={Show(expected)}, actual={Show(actual)}");
    if (!ok) failures++;
}

static string Show<T>(T value) => value?.ToString()?.Replace("\n", "\\n") ?? "<null>";
