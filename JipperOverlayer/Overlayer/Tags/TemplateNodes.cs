using System;
using System.Collections.Generic;
using System.Globalization;

namespace JipperOverlayer.Overlayer.Tags;

internal static partial class TemplateEngine
{
    private enum NodeStatus { Value, Frozen, Invalid }

    private sealed class Operand
    {
        internal object Literal;
        internal string Name;
        internal string[] Args;

        internal static Operand Parse(string source)
        {
            string s = source.Trim();
            if (TryUnquote(s, out string text)) return new Operand { Literal = text };
            if (bool.TryParse(s, out bool flag)) return new Operand { Literal = flag };
            if (TryFinite(s, out double number)) return new Operand { Literal = number };
            if (!TagArgParser.TrySplit(s, out var name, out var args) || !ValidName(name)) return null;
            return new Operand { Name = name, Args = args };
        }

        internal NodeStatus Read(SegmentValue memory, out object value)
        {
            value = Literal;
            if (Name == null) return NodeStatus.Value;
            return ReadTagValue(Name, Args, memory, out value);
        }
    }

    private sealed class Condition
    {
        private static readonly string[] Operators = { "==", "!=", ">=", "<=", ">", "<" };
        private Operand _left, _right;
        private string _op;
        private bool _negate;

        internal static Condition Parse(string source)
        {
            string s = source.Trim();
            int depth = 0;
            char quote = '\0';
            for (int i = 0; i < s.Length; i++)
            {
                if (ConsumeQuote(s, ref i, ref quote)) continue;
                switch (s[i]) { case '(': depth++; break; case ')': depth--; break; }
                if (depth != 0) continue;
                foreach (string op in Operators)
                {
                    if (i + op.Length > s.Length || string.CompareOrdinal(s, i, op, 0, op.Length) != 0) continue;
                    var left = Operand.Parse(s.Substring(0, i));
                    var right = Operand.Parse(s.Substring(i + op.Length));
                    return left == null || right == null ? null : new Condition { _left = left, _right = right, _op = op };
                }
            }
            bool negate = s.StartsWith("!", StringComparison.Ordinal);
            var operand = Operand.Parse(negate ? s.Substring(1) : s);
            return operand == null ? null : new Condition { _left = operand, _negate = negate };
        }

        internal NodeStatus Read(SegmentValue memory, out bool result)
        {
            result = false;
            var status = _left.Read(memory.LeftOperand ??= new SegmentValue(), out var left);
            if (status != NodeStatus.Value) return status;
            if (_right == null)
            {
                if (!Boolean(left, out result)) return NodeStatus.Invalid;
                if (_negate) result = !result;
                return NodeStatus.Value;
            }
            status = _right.Read(memory.RightOperand ??= new SegmentValue(), out var right);
            if (status != NodeStatus.Value) return status;
            // Preserve ordinal string equality and keep explicitly quoted text out of numeric comparisons.
            bool textEquality = left is string && right is string && (_op == "==" || _op == "!=");
            if (!textEquality && _left.Literal is not string && _right.Literal is not string
                && Number(left, out double a) && Number(right, out double b))
            {
                result = _op switch { "==" => a == b, "!=" => a != b, ">" => a > b, ">=" => a >= b, "<" => a < b, _ => a <= b };
                return NodeStatus.Value;
            }
            if (_op != "==" && _op != "!=") return NodeStatus.Invalid;
            if (left is string l && right is string r) result = string.Equals(l, r, StringComparison.Ordinal);
            else if (Boolean(left, out bool x) && Boolean(right, out bool y)) result = x == y;
            else return NodeStatus.Invalid;
            if (_op == "!=") result = !result;
            return NodeStatus.Value;
        }
    }

    private sealed class TemplateNode
    {
        internal Condition Condition;
        internal string WhenTrue, WhenFalse, Ease;
        internal double Rest, Peak, Duration;
        internal bool IsPulse;

        internal static TemplateNode Parse(string name, string[] args)
        {
            if (args == null || args.Length == 0) return null;
            var test = Condition.Parse(args[0]);
            if (test == null) return null;
            if (name == "If" && (args.Length == 2 || args.Length == 3)
                && TryUnquote(args[1], out var yes))
            {
                string no = "";
                return args.Length == 3 && !TryUnquote(args[2], out no) ? null
                    : new TemplateNode { Condition = test, WhenTrue = yes, WhenFalse = no };
            }
            if (name == "Pulse" && args.Length >= 4 && args.Length <= 5
                && TryFinite(args[1], out double rest) && TryFinite(args[2], out double peak)
                && Math.Abs(rest) <= 1000000 && Math.Abs(peak) <= 1000000
                && TryFinite(args[3], out double ms) && ms >= 1 && ms <= 60000)
                return new TemplateNode { Condition = test, IsPulse = true, Rest = rest, Peak = peak, Duration = ms / 1000, Ease = args.Length == 5 ? args[4] : "OutExpo" };
            return null;
        }
    }

    // A runtime context belongs to one text surface and player. Child contexts isolate even
    // identical templates when used by different nodes or custom-tag call sites.
    private sealed class RenderState
    {
        internal string Template;
        private Dictionary<Segment, SegmentValue> _segments;
        internal SegmentValue Get(Segment segment)
        {
            _segments ??= new Dictionary<Segment, SegmentValue>();
            if (!_segments.TryGetValue(segment, out var value)) _segments.Add(segment, value = new SegmentValue());
            return value;
        }
        internal void SetTemplate(string source)
        {
            if (string.Equals(Template, source, StringComparison.Ordinal)) return;
            Template = source;
            _segments?.Clear();
        }

        internal RenderState Copy()
        {
            var copy = new RenderState { Template = Template };
            if (_segments == null) return copy;
            copy._segments = new Dictionary<Segment, SegmentValue>(_segments.Count);
            foreach (var segment in _segments) copy._segments.Add(segment.Key, segment.Value.Copy());
            return copy;
        }
    }

    private sealed class SegmentValue
    {
        internal string Last;
        internal bool Observed, Previous;
        internal int ProfileRevision;
        internal double Started = double.NegativeInfinity;
        internal RenderState BranchTrue, BranchFalse, Custom;
        internal SegmentValue LeftOperand, RightOperand;

        internal SegmentValue Copy()
        {
            var copy = (SegmentValue)MemberwiseClone();
            copy.BranchTrue = BranchTrue?.Copy();
            copy.BranchFalse = BranchFalse?.Copy();
            copy.Custom = Custom?.Copy();
            copy.LeftOperand = LeftOperand?.Copy();
            copy.RightOperand = RightOperand?.Copy();
            return copy;
        }
    }

    private static bool TryEvaluateNode(Segment seg, SegmentValue state, out string text)
    {
        text = null;
        var node = seg.Node;
        if (node == null) return false;
        var status = node.Condition.Read(state, out bool condition);
        if (status == NodeStatus.Invalid) return false;
        if (status == NodeStatus.Frozen)
        {
            MarkObservationFrozen();
            text = state.Last ?? (node.IsPulse ? FormatValue(node.Rest, seg.Format) : seg.Raw);
            return true;
        }
        if (!node.IsPulse)
        {
            var branch = condition ? state.BranchTrue ??= new RenderState() : state.BranchFalse ??= new RenderState();
            string source = condition ? node.WhenTrue : node.WhenFalse;
            text = source.Length == 0 ? "" : EvaluateCore(source, branch);
        }
        else
        {
            double now = UnityEngine.Time.realtimeSinceStartup;
            if (state.ProfileRevision != _profileRevision)
            {
                state.ProfileRevision = _profileRevision;
                state.Observed = false;
                state.Started = double.NegativeInfinity;
            }
            // Preview reads never affect a live row. First observation establishes a baseline.
            if (state.Observed && !state.Previous && condition) state.Started = now;
            state.Observed = true;
            state.Previous = condition;
            double elapsed = now - state.Started;
            double value = elapsed >= 0 && elapsed < node.Duration
                ? node.Peak + (node.Rest - node.Peak) * GameTags.SampleEase(node.Ease, (float)(elapsed / node.Duration))
                : node.Rest;
            text = FormatValue(value, seg.Format);
        }
        state.Last = text;
        return true;
    }

    private static bool ValidName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        foreach (char c in name) if (!(char.IsLetterOrDigit(c) || c == '_')) return false;
        return true;
    }

    private static bool Boolean(object value, out bool flag)
    {
        if (value is bool b) { flag = b; return true; }
        return bool.TryParse(value as string, out flag);
    }

    private static bool Number(object value, out double number)
    {
        number = 0;
        if (value is string text) return TryFinite(text, out number);
        if (!(value is double or float or decimal or int or uint or long or ulong or short or ushort or byte or sbyte)) return false;
        number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        return !double.IsNaN(number) && !double.IsInfinity(number);
    }

    private static bool TryFinite(string raw, out double number)
        => double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !double.IsNaN(number) && !double.IsInfinity(number);

    private static bool TryUnquote(string raw, out string text)
    {
        text = null;
        if (raw.Length < 2 || (raw[0] != '"' && raw[0] != '\'') || raw[0] != raw[raw.Length - 1]) return false;
        var sb = new System.Text.StringBuilder(raw.Length - 2);
        for (int i = 1; i < raw.Length - 1; i++)
        {
            char c = raw[i];
            if (c == raw[0]) return false;
            if (c == '\\' && i + 1 < raw.Length - 1)
            {
                char next = raw[i + 1];
                if (next == raw[0] || next == '\\') { sb.Append(next); i++; continue; }
                if (next == 'n') { sb.Append('\n'); i++; continue; }
            }
            sb.Append(c);
        }
        text = sb.ToString();
        return true;
    }

    private static bool ConsumeQuote(string text, ref int at, ref char quote)
    {
        char c = text[at];
        if (quote != '\0')
        {
            if (c == '\\' && at + 1 < text.Length) at++;
            else if (c == quote) quote = '\0';
            return true;
        }
        if (c != '"' && c != '\'') return false;
        quote = c;
        return true;
    }
}
