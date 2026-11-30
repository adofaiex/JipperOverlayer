using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Jint;
using Jint.Native;
using Jint.Native.Function;
using Jint.Native.Object;
using Jint.Runtime;
using Jint.Runtime.Interop;

namespace JipperOverlayer.Overlayer.Tags;

internal sealed partial class ScriptTagRuntime
{
    // These natives do not consistently poll Jint's allocation constraint before
    // growing their intermediate buffers. Keep the restriction local to this realm.
    private sealed class NativeOperations
    {
        private static readonly Type BoxedNumber = typeof(Engine).Assembly.GetType("Jint.Native.Number.NumberInstance", throwOnError: true);
        private static readonly Type BoxedString = typeof(Engine).Assembly.GetType("Jint.Native.String.StringInstance", throwOnError: true);
        private static readonly Type BoxedBoolean = typeof(Engine).Assembly.GetType("Jint.Native.Boolean.BooleanInstance", throwOnError: true);
        private const int MaxRegexPatternLength = 128;
        private const int MaxRegexInputLength = 127;
        private const int MaxRegexMatches = MaxRegexInputLength + 1;
        private const int RegexMatchAllocationBound = 4096;
        private const int RegexStackAllocationBound = 65536;
        private readonly Engine _engine;
        private readonly Action<long> _reserve;
        private readonly HashSet<ObjectInstance> _joining = new();
        private readonly HashSet<ObjectInstance> _localizing = new();
        private readonly JsValue _replaceSymbol, _matchSymbol, _searchSymbol, _splitSymbol, _matchAllSymbol;
        private readonly JsValue _regExpExec, _regexConstructor, _isRawJson, _rangeError;

        internal NativeOperations(Engine engine, Action<long> reserve)
        {
            _engine = engine;
            _reserve = reserve;
            var symbol = engine.GetValue("Symbol").AsObject();
            _replaceSymbol = symbol.Get("replace");
            _matchSymbol = symbol.Get("match");
            _searchSymbol = symbol.Get("search");
            _splitSymbol = symbol.Get("split");
            _matchAllSymbol = symbol.Get("matchAll");
            _regexConstructor = engine.GetValue("RegExp");
            _regExpExec = _regexConstructor.AsObject().Get("prototype").AsObject().Get("exec");
            _rangeError = engine.GetValue("RangeError");
            _isRawJson = engine.GetValue("JSON").AsObject().Get("isRawJSON");
        }

        internal void Install()
        {
            var strings = _engine.GetValue("String").AsObject().Get("prototype").AsObject();
            var arrays = _engine.Intrinsics.Array.PrototypeObject;
            var regexConstructor = _engine.GetValue("RegExp").AsObject();
            var regexPrototype = regexConstructor.Get("prototype").AsObject();
            var nativeExec = regexPrototype.Get("exec");
            var nativeTest = regexPrototype.Get("test");
            var nativeMatch = regexPrototype.Get(_matchSymbol);
            var nativeSearch = regexPrototype.Get(_searchSymbol);
            var nativeSplit = regexPrototype.Get(_splitSymbol);
            var nativeMatchAll = regexPrototype.Get(_matchAllSymbol);
            var padStart = strings.Get("padStart");
            var padEnd = strings.Get("padEnd");
            Set(strings, "repeat", (value, args) => Repeat(value, Arg(args, 0)), 1);
            Set(strings, "padStart", (value, args) => Pad(value, args, padStart), 1);
            Set(strings, "padEnd", (value, args) => Pad(value, args, padEnd), 1);
            Set(strings, "concat", Concat, 1);
            Set(strings, "replace", (value, args) => Replace(value, args, false), 2);
            Set(strings, "replaceAll", (value, args) => Replace(value, args, true), 2);
            Set(strings, "match", (value, args) => StringRegexCall(_matchSymbol, value, args, false), 1);
            Set(strings, "search", (value, args) => StringRegexCall(_searchSymbol, value, args, false), 1);
            Set(strings, "matchAll", (value, args) => StringRegexCall(_matchAllSymbol, value, args, true), 1);
            Set(regexPrototype, "exec", (value, args) => GuardedRegexCall(nativeExec, value, args), 1);
            Set(regexPrototype, "test", (value, args) => GuardedRegexCall(nativeTest, value, args), 1);
            Set(regexPrototype, _replaceSymbol, "[Symbol.replace]", RegexReplace, 2);
            Set(regexPrototype, _matchSymbol, "[Symbol.match]", (value, args) => GuardedRegexCall(nativeMatch, value, args, materializesManyMatches: true), 1);
            Set(regexPrototype, _searchSymbol, "[Symbol.search]", (value, args) => GuardedRegexCall(nativeSearch, value, args), 1);
            Set(regexPrototype, _splitSymbol, "[Symbol.split]", (value, args) => GuardedRegexCall(nativeSplit, value, args, materializesManyMatches: true), 2);
            Set(regexPrototype, _matchAllSymbol, "[Symbol.matchAll]", (value, args) => GuardedRegexCall(nativeMatchAll, value, args, materializesManyMatches: true), 1);
            Set(regexPrototype, "compile", (_, _) => throw new ScriptTagException("RegExp.prototype.compile is disabled."), 2);
            Set(arrays, "join", (value, args) => Join(value, args, false), 1);
            Set(arrays, "toLocaleString", (value, args) => Join(value, args, true), 0);
            Set(_engine.GetValue("String").AsObject(), "raw", Raw, 1);
            Set(_engine.GetValue("JSON").AsObject(), "stringify", (_, args) => new BoundedJson(this, args).Serialize(), 3);

            // Keep ordinary construction, but validate and normalize arguments before
            // calling Jint's native constructor. The native constructor stays closure-private.
            _engine.SetValue("__regexArguments", (JsValue)new ClrFunction(_engine, "__regexArguments", NormalizeRegexConstructorArgs, 3));
            _engine.SetValue("__regexIdentity", (JsValue)new ClrFunction(_engine, "__regexIdentity",
                (_, args) => IsRegex(Arg(args, 0)) ? JsBoolean.True : JsBoolean.False, 1));
            var safeRegExp = _engine.Evaluate(@"(function (native, normalize, identify) {
                function RegExp(pattern, flags) {
                    var isRegExp = identify(pattern);
                    if (new.target === undefined && flags === undefined && isRegExp
                        && pattern.constructor === RegExp)
                        return pattern;
                    var values = normalize(pattern, flags, isRegExp);
                    if (new.target !== undefined && new.target !== RegExp)
                        throw new TypeError('RegExp subclasses are not available.');
                    return new native(values[0], values[1]);
                }
                RegExp.prototype = native.prototype;
                native.prototype.constructor = RegExp;
                if (native.escape !== undefined) RegExp.escape = native.escape;
                return RegExp;
            })(RegExp, __regexArguments, __regexIdentity)");
            _engine.Global.Delete(JsString.Create("__regexArguments"));
            _engine.Global.Delete(JsString.Create("__regexIdentity"));
            _engine.Global.Set("RegExp", safeRegExp, throwOnError: true);
        }

        private void Set(ObjectInstance target, string name, Func<JsValue, JsValue[], JsValue> body, int length)
            => Set(target, JsString.Create(name), name, body, length);

        private void Set(ObjectInstance target, JsValue key, string name, Func<JsValue, JsValue[], JsValue> body, int length)
            => target.Set(key, new ClrFunction(_engine, name, (value, args) =>
            {
                _reserve(0);
                return body(value, args);
            }, length: length), throwOnError: true);

        private static JsValue Arg(JsValue[] args, int index) => index < args.Length ? args[index] : JsValue.Undefined;
        private static bool Callable(JsValue value) => value is Function;
        private static bool Missing(JsValue value) => value.IsNull() || value.IsUndefined();

        private void TypeError(string message) => throw new JavaScriptException(_engine.Intrinsics.TypeError, message);

        private ObjectInstance Object(JsValue value)
        {
            if (Missing(value)) TypeError("A non-null receiver is required.");
            return value.IsObject() ? value.AsObject() : _engine.Intrinsics.Object.Construct(new[] { value });
        }

        private string Text(JsValue value)
        {
            // Reserve the largest bounded string before coercion: a custom toString()
            // or a deferred JsString can otherwise materialize its backing text before
            // the first post-conversion budget poll. Primitive values use a small bound;
            // object coercion is conservatively charged for the full native string cap.
            _reserve(value.IsObject() ? MaxRepeatedStringLength * 2L + 64 : 64);
            value = TypeConverter.ToPrimitive(value, Types.String);
            if (value is JsString s)
            {
                if (s.Length > MaxRepeatedStringLength) TooLong();
                _reserve(s.Length * 2L + 32);
            }
            string text = TypeConverter.ToString(value);
            if (text.Length > MaxRepeatedStringLength) TooLong();
            _reserve(text.Length * 2L + 32);
            return text;
        }

        private string ReceiverText(JsValue value)
        {
            if (Missing(value)) TypeError("A non-null string receiver is required.");
            return Text(value);
        }

        private static void TooLong() => throw new ScriptTagException("Native string result is too long.");

        private ulong Length(ObjectInstance value)
        {
            ulong length = TypeConverter.ToLength(value.Get("length"));
            if (length > MaxArrayLength) throw new ScriptTagException("Native array-like input is too long.");
            return length;
        }

        private JsValue Call(JsValue function, JsValue receiver, params JsValue[] args)
        {
            if (!Callable(function)) TypeError("The requested method is not callable.");
            _reserve(0);
            JsValue result = _engine.Call(function, receiver, args);
            _reserve(0);
            return result;
        }

        private JsValue StringRegexCall(JsValue symbol, JsValue receiver, JsValue[] args, bool requireGlobal)
        {
            if (Missing(receiver)) TypeError("A non-null string receiver is required.");
            JsValue search = Arg(args, 0);
            if (search.IsObject())
            {
                if (requireGlobal && IsRegex(search))
                {
                    JsValue flagsValue = search.AsObject().Get("flags");
                    if (Missing(flagsValue) || Text(flagsValue).IndexOf("g", StringComparison.Ordinal) < 0)
                        TypeError("String.prototype.matchAll called with a non-global RegExp argument.");
                }
                var method = search.AsObject().Get(symbol);
                if (!Missing(method)) return Call(method, search, receiver);
            }

            // Jint 4.18 converts the receiver before construction only for matchAll.
            // match/search use RegExpCreate, which coerces the pattern as text and
            // does not perform the constructor's additional IsRegExp/source reads.
            string input = requireGlobal ? ReceiverText(receiver) : null;
            JsValue patternValue = search;
            if (requireGlobal)
            {
                bool isRegex = IsRegex(search);
                if (search is JsRegExp existing) patternValue = JsString.Create(existing.Source);
                else if (isRegex) patternValue = search.AsObject().Get("source");
            }
            string pattern = patternValue.IsUndefined() ? string.Empty : Text(patternValue);
            string flags = requireGlobal ? "g" : string.Empty;
            ValidateRegexPattern(pattern, flags);
            _reserve(RegexStackAllocationBound + pattern.Length * 256L + 4096);
            var regex = _engine.Construct(_regexConstructor, JsString.Create(pattern), JsString.Create(flags));
            input ??= ReceiverText(receiver);
            return Call(regex.Get(symbol), regex, JsString.Create(input));
        }

        private JsValue GuardedRegexCall(JsValue native, JsValue receiver, JsValue[] args, bool materializesManyMatches = false)
        {
            if (receiver is not JsRegExp regex) return Call(native, receiver, args);
            string input = Text(Arg(args, 0));
            ValidateRegexPattern(regex.Source, regex.Flags);
            if (input.Length > MaxRegexInputLength)
                throw new ScriptTagException("Regular expression input exceeds 127 characters.");
            _reserve(RegexStackAllocationBound + (materializesManyMatches ? (long)(input.Length + 2) * RegexMatchAllocationBound : RegexMatchAllocationBound));
            var forwarded = new JsValue[args.Length == 0 ? 1 : args.Length];
            if (args.Length > 0) Array.Copy(args, forwarded, args.Length);
            forwarded[0] = JsString.Create(input);
            return Call(native, receiver, forwarded);
        }

        private JsValue NormalizeRegexConstructorArgs(JsValue _, JsValue[] args)
        {
            JsValue patternValue = Arg(args, 0), flagsValue = Arg(args, 1);
            bool isRegExp = TypeConverter.ToBoolean(Arg(args, 2));
            if (patternValue is JsRegExp existing)
            {
                patternValue = JsString.Create(existing.Source);
                if (flagsValue.IsUndefined()) flagsValue = JsString.Create(existing.Flags);
            }
            else if (isRegExp)
            {
                var objectPattern = patternValue.AsObject();
                patternValue = objectPattern.Get("source");
                if (flagsValue.IsUndefined()) flagsValue = objectPattern.Get("flags");
            }
            // Fetch both properties before coercing either, matching the native
            // constructor's getter/ToString order. IsRegExp was observed exactly once.
            string pattern = patternValue.IsUndefined() ? "" : RegexPrimitiveText(patternValue, MaxRegexPatternLength);
            string flags = flagsValue.IsUndefined() ? "" : RegexPrimitiveText(flagsValue, 8);
            ValidateRegexPattern(pattern, flags);
            _reserve(RegexStackAllocationBound + pattern.Length * 256L + 4096);
            return new JsArray(_engine, new JsValue[] { JsString.Create(pattern), JsString.Create(flags) });
        }

        private string RegexPrimitiveText(JsValue value, int maxLength)
        {
            if (value is JsString text && text.Length > maxLength) RegexTooComplex();
            string result = Text(value);
            if (result.Length > maxLength) RegexTooComplex();
            return result;
        }

        internal static void ValidateRegexPattern(string pattern, string flags)
        {
            if (pattern.Length > MaxRegexPatternLength || flags.Contains("d")) RegexTooComplex();
            bool inClass = false, escaped = false, inGroup = false, closedGroup = false, previousQuantifier = false;
            int captures = 0, quantifiers = 0;
            for (int i = 0; i < pattern.Length; i++)
            {
                char c = pattern[i];
                if (escaped)
                {
                    if ((c >= '1' && c <= '9') || c is 'k' or 'p' or 'P') RegexTooComplex();
                    escaped = false;
                    closedGroup = false;
                    previousQuantifier = false;
                    continue;
                }
                if (c == '\\') { escaped = true; closedGroup = false; previousQuantifier = false; continue; }
                if (inClass)
                {
                    if (c == ']') inClass = false;
                    continue;
                }
                if (c == '[') { inClass = true; closedGroup = false; previousQuantifier = false; continue; }
                if (c == '(')
                {
                    if (inGroup) RegexTooComplex();
                    if (i + 1 < pattern.Length && pattern[i + 1] == '?')
                    {
                        if (i + 2 < pattern.Length && pattern[i + 2] == ':') i += 2;
                        else if (i + 3 < pattern.Length && pattern[i + 2] == '<' && pattern[i + 3] != '=' && pattern[i + 3] != '!')
                        {
                            int endName = pattern.IndexOf('>', i + 3);
                            if (endName < 0 || endName == i + 3) RegexTooComplex();
                            if (++captures > 1) RegexTooComplex();
                            i = endName;
                        }
                        else RegexTooComplex();
                    }
                    else if (++captures > 1) RegexTooComplex();
                    inGroup = true;
                    closedGroup = false;
                    previousQuantifier = false;
                    continue;
                }
                if (c == ')')
                {
                    if (!inGroup) RegexTooComplex();
                    inGroup = false;
                    closedGroup = true;
                    previousQuantifier = false;
                    continue;
                }
                if (c == '|' || c == '}' || c == ']') RegexTooComplex();
                if (c == '?')
                {
                    if (previousQuantifier) { previousQuantifier = false; continue; } // lazy suffix
                    if (closedGroup || ++quantifiers > 2) RegexTooComplex();
                    previousQuantifier = true;
                    continue;
                }
                if (c is '*' or '+')
                {
                    if (closedGroup || ++quantifiers > 2) RegexTooComplex();
                    previousQuantifier = true;
                    continue;
                }
                if (c == '{') RegexTooComplex(); // counted repeats are intentionally outside the bounded subset
                closedGroup = false;
                previousQuantifier = false;
            }
            if (escaped || inClass || inGroup) RegexTooComplex();
        }

        private static void RegexTooComplex() => throw new ScriptTagException("Regular expression is outside the bounded subset (max 128 pattern characters, one capture, two quantifiers, no alternation, and 127 input characters).");

        // All buffer growth and the final copy are charged before allocation. The
        // existing 1 MiB execution budget remains in force across nested callbacks.
        private sealed class Buffer(NativeOperations owner)
        {
            private readonly StringBuilder _text = new();
            internal int Length => _text.Length;

            internal void Append(char value)
            {
                Ensure(1);
                _text.Append(value);
            }

            internal void Append(string value) => Append(value, 0, value.Length);

            internal void Append(string value, int start, int count)
            {
                Ensure(count);
                _text.Append(value, start, count);
            }

            private void Ensure(int count)
            {
                if (count < 0 || count > MaxRepeatedStringLength - _text.Length) TooLong();
                int next = _text.Length + count;
                if (next > _text.Capacity)
                {
                    int capacity = Math.Min(MaxRepeatedStringLength, Math.Max(next, _text.Capacity * 2));
                    owner._reserve(capacity * 2L + 64);
                    _text.EnsureCapacity(capacity);
                }
                else owner._reserve(0);
            }

            internal string Finish()
            {
                owner._reserve(_text.Length * 2L + 32);
                return _text.ToString();
            }
        }

        private JsValue Repeat(JsValue receiver, JsValue countValue)
        {
            string text = ReceiverText(receiver);
            double count = Math.Truncate(TypeConverter.ToNumber(countValue));
            if (count < 0 || double.IsInfinity(count))
                throw new JavaScriptException(_engine.Construct(_rangeError, JsString.Create("Invalid repeat count.")));
            if (text.Length == 0 || count == 0 || double.IsNaN(count)) return JsString.Empty;
            if (count > MaxRepeatedStringLength / text.Length) TooLong();
            var result = new Buffer(this);
            for (int i = 0; i < (int)count; i++) result.Append(text);
            return JsString.Create(result.Finish());
        }

        private JsValue Pad(JsValue receiver, JsValue[] args, JsValue native)
        {
            string text = ReceiverText(receiver);
            ulong length = TypeConverter.ToLength(Arg(args, 0));
            if (length <= (ulong)text.Length) return JsString.Create(text);
            string filler = Arg(args, 1).IsUndefined() ? " " : Text(args[1]);
            if (filler.Length == 0) return JsString.Create(text);
            if (length > MaxRepeatedStringLength) TooLong();
            // The bounded native call preserves truncation and padding semantics.
            _reserve((long)length * 8 + 256);
            return Call(native, JsString.Create(text), JsNumber.Create((double)length), JsString.Create(filler));
        }

        private JsValue Concat(JsValue receiver, JsValue[] args)
        {
            var result = new Buffer(this);
            result.Append(ReceiverText(receiver));
            foreach (var arg in args) result.Append(Text(arg));
            return JsString.Create(result.Finish());
        }

        private JsValue Raw(JsValue receiver, JsValue[] args)
        {
            var raw = Object(Object(Arg(args, 0)).Get("raw"));
            ulong length = Length(raw);
            var result = new Buffer(this);
            for (ulong i = 0; i < length; i++)
            {
                result.Append(Text(raw.Get(JsString.Create(i.ToString(CultureInfo.InvariantCulture)))));
                if (i + 1 < length && i + 1 < (ulong)args.Length) result.Append(Text(args[(int)i + 1]));
            }
            return JsString.Create(result.Finish());
        }

        private JsValue Join(JsValue receiver, JsValue[] args, bool localized)
        {
            var array = Object(receiver);
            ulong length = Length(array);
            string separator = localized ? "," : Arg(args, 0).IsUndefined() ? "," : Text(args[0]);
            var active = localized ? _localizing : _joining;
            if (length == 0 || !active.Add(array)) return JsString.Empty;
            try
            {
                var result = new Buffer(this);
                for (ulong i = 0; i < length; i++)
                {
                    _reserve(0);
                    if (i != 0) result.Append(separator);
                    var value = array.Get(JsString.Create(i.ToString(CultureInfo.InvariantCulture)));
                    if (Missing(value)) continue;
                    if (localized)
                        value = Call(Object(value).Get("toLocaleString"), value, Arg(args, 0), Arg(args, 1));
                    result.Append(Text(value));
                }
                return JsString.Create(result.Finish());
            }
            finally { active.Remove(array); }
        }

        private bool IsRegex(JsValue value)
        {
            if (!value.IsObject()) return false;
            var match = value.AsObject().Get(_matchSymbol);
            return match.IsUndefined() ? value is JsRegExp : TypeConverter.ToBoolean(match);
        }

        private JsValue Replace(JsValue receiver, JsValue[] args, bool all)
        {
            if (Missing(receiver)) TypeError("A non-null string receiver is required.");
            JsValue search = Arg(args, 0), replacement = Arg(args, 1);
            if (search.IsObject())
            {
                if (all && IsRegex(search) && !Text(search.AsObject().Get("flags")).Contains("g"))
                    TypeError("replaceAll requires a global regular expression.");
                // Read the custom hook once, without a speculative preflight traversal.
                var method = search.AsObject().Get(_replaceSymbol);
                if (!Missing(method)) return Call(method, search, receiver, replacement);
            }
            string input = Text(receiver), needle = Text(search);
            bool callback = Callable(replacement);
            string substitute = callback ? null : Text(replacement);
            var result = new Buffer(this);
            int copied = 0, position = input.IndexOf(needle, StringComparison.Ordinal);
            while (position >= 0)
            {
                result.Append(input, copied, position - copied);
                if (callback) result.Append(Text(Call(replacement, JsValue.Undefined, JsString.Create(needle), JsNumber.Create(position), JsString.Create(input))));
                else Substitute(result, substitute, input, position, needle, Array.Empty<JsValue>(), JsValue.Undefined);
                copied = position + needle.Length;
                if (!all) break;
                int next = position + Math.Max(1, needle.Length);
                position = next > input.Length ? -1 : input.IndexOf(needle, next, StringComparison.Ordinal);
            }
            result.Append(input, copied, input.Length - copied);
            return JsString.Create(result.Finish());
        }

        private JsValue RegexReplace(JsValue receiver, JsValue[] args)
        {
            if (!receiver.IsObject()) TypeError("RegExp replacement requires an object.");
            var regex = receiver.AsObject();
            string input = Text(Arg(args, 0));
            if (regex is JsRegExp nativeRegex)
            {
                ValidateRegexPattern(nativeRegex.Source, nativeRegex.Flags);
                if (input.Length > MaxRegexInputLength)
                    throw new ScriptTagException("Regular expression input exceeds 127 characters.");
                _reserve(RegexStackAllocationBound + (long)(input.Length + 2) * RegexMatchAllocationBound);
            }
            JsValue replacement = Arg(args, 1);
            bool callback = Callable(replacement);
            string substitute = callback ? null : Text(replacement);
            string flags = Text(regex.Get("flags"));
            bool global = flags.Contains("g"), unicode = flags.Contains("u") || flags.Contains("v");
            if (global) regex.Set("lastIndex", 0, throwOnError: true);
            // Match first, then invoke replacers, as required by JS (a replacer may
            // mutate lastIndex/exec). Poll between matches, not once per 10000 hits.
            var matches = new List<ObjectInstance>();
            long knownPrefixLength = 0;
            int knownThrough = 0;
            while (true)
            {
                JsValue exec = regex.Get("exec");
                if (!Callable(exec))
                {
                    if (regex is not JsRegExp) TypeError("RegExp exec is not callable.");
                    exec = _regExpExec;
                }
                long reservation = 512;
                if (regex is JsRegExp native && ReferenceEquals(exec, _regExpExec))
                    reservation += (CountCaptures(native.Source) + 1L) * (64L + input.Length * 2L);
                _reserve(reservation);
                var match = Call(exec, regex, JsString.Create(input));
                if (match.IsNull()) break;
                if (!match.IsObject()) TypeError("RegExp exec must return an object or null.");
                if (matches.Count >= MaxRegexMatches)
                    throw new ScriptTagException("Regular expression match count exceeds the bounded limit.");
                // Default exec creates plain data properties. With a literal replacement
                // the committed prefix is known without invoking any user getter or
                // callback; reject expansion before retaining thousands of match arrays.
                if (!callback && substitute.IndexOf('$') < 0 && regex is JsRegExp && ReferenceEquals(exec, _regExpExec))
                {
                    int position = (int)TypeConverter.ToLength(match.AsObject().Get("index"));
                    int matchedLength = ((JsString)match.AsObject().Get("0")).Length;
                    if (position >= knownThrough)
                    {
                        knownPrefixLength += position - knownThrough + (long)substitute.Length;
                        if (knownPrefixLength > MaxRepeatedStringLength) TooLong();
                        knownThrough = position + matchedLength;
                    }
                }
                _reserve(64);
                matches.Add(match.AsObject());
                if (!global) break;
                if (Text(match.AsObject().Get("0")).Length == 0)
                {
                    ulong index = TypeConverter.ToLength(regex.Get("lastIndex"));
                    bool pair = unicode && index + 1 < (ulong)input.Length
                        && char.IsHighSurrogate(input[(int)index]) && char.IsLowSurrogate(input[(int)index + 1]);
                    regex.Set("lastIndex", JsNumber.Create((double)index + (pair ? 2 : 1)), throwOnError: true);
                }
            }
            var result = new Buffer(this);
            int copied = 0;
            foreach (var match in matches)
            {
                ulong length = Length(match);
                string matched = Text(match.Get("0"));
                double rawIndex = TypeConverter.ToNumber(match.Get("index"));
                int index = double.IsNaN(rawIndex) ? 0 : (int)Math.Max(0, Math.Min(input.Length, Math.Truncate(rawIndex)));
                _reserve((long)length * 16 + 64);
                var captures = new JsValue[length == 0 ? 0 : (int)length - 1];
                for (int i = 0; i < captures.Length; i++)
                {
                    var value = match.Get(JsString.Create((i + 1).ToString(CultureInfo.InvariantCulture)));
                    captures[i] = value.IsUndefined() ? value : JsString.Create(Text(value));
                }
                JsValue groups = match.Get("groups");
                string text = null;
                if (callback)
                {
                    var callArgs = new JsValue[captures.Length + 3 + (groups.IsUndefined() ? 0 : 1)];
                    callArgs[0] = JsString.Create(matched);
                    Array.Copy(captures, 0, callArgs, 1, captures.Length);
                    callArgs[captures.Length + 1] = JsNumber.Create(index);
                    callArgs[captures.Length + 2] = JsString.Create(input);
                    if (!groups.IsUndefined()) callArgs[callArgs.Length - 1] = groups;
                    text = Text(Call(replacement, JsValue.Undefined, callArgs));
                }
                else
                {
                    if (!groups.IsUndefined()) groups = Object(groups);
                    // Even an overlapping custom match performs substitution. Its
                    // named-capture getters must not be skipped as an optimization.
                    var expanded = new Buffer(this);
                    Substitute(expanded, substitute, input, index, matched, captures, groups);
                    text = expanded.Finish();
                }
                if (index < copied) continue;
                result.Append(input, copied, index - copied);
                result.Append(text);
                copied = Math.Min(input.Length, index + matched.Length);
            }
            result.Append(input, copied, input.Length - copied);
            return JsString.Create(result.Finish());
        }

        private static int CountCaptures(string source)
        {
            int count = 0;
            bool inClass = false;
            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                if (c == '\\') { i++; continue; }
                if (c == '[') inClass = true;
                else if (c == ']') inClass = false;
                else if (c == '(' && !inClass && (i + 1 == source.Length || source[i + 1] != '?'
                    || (i + 3 < source.Length && source[i + 2] == '<' && source[i + 3] != '=' && source[i + 3] != '!'))) count++;
            }
            return count;
        }

        private void Substitute(Buffer result, string replacement, string input, int position, string matched,
            JsValue[] captures, JsValue groups)
        {
            for (int i = 0; i < replacement.Length; i++)
            {
                char c = replacement[i];
                if (c != '$' || i + 1 == replacement.Length) { result.Append(c); continue; }
                char next = replacement[i + 1];
                switch (next)
                {
                    case '$': result.Append('$'); i++; continue;
                    case '&': result.Append(matched); i++; continue;
                }
                // Prefix/suffix replacement tokens cannot be expanded speculatively:
                // append their slices through the same bounded writer.
                if (next == (char)96) { result.Append(input, 0, position); i++; continue; }
                if (next == (char)39)
                {
                    int start = Math.Min(input.Length, position + matched.Length);
                    result.Append(input, start, input.Length - start); i++; continue;
                }
                if (next == '<' && !groups.IsUndefined())
                {
                    int end = replacement.IndexOf('>', i + 2);
                    if (end >= 0)
                    {
                        var value = groups.AsObject().Get(replacement.Substring(i + 2, end - i - 2));
                        if (!value.IsUndefined()) result.Append(Text(value));
                        i = end; continue;
                    }
                }
                if (next >= '0' && next <= '9')
                {
                    int number = next - '0', consumed = 1;
                    if (i + 2 < replacement.Length && replacement[i + 2] >= '0' && replacement[i + 2] <= '9')
                    {
                        int pair = number * 10 + replacement[i + 2] - '0';
                        if (pair > 0 && pair <= captures.Length) { number = pair; consumed = 2; }
                    }
                    if (number > 0 && number <= captures.Length)
                    {
                        if (!captures[number - 1].IsUndefined()) result.Append(Text(captures[number - 1]));
                        i += consumed; continue;
                    }
                }
                result.Append('$');
            }
        }

        private sealed class BoundedJson
        {
            private readonly NativeOperations _owner;
            private readonly JsValue _value, _replacer;
            private readonly List<JsValue> _properties;
            private readonly string _gap;
            private readonly HashSet<ObjectInstance> _ancestors = new();
            private readonly Buffer _result;

            internal BoundedJson(NativeOperations owner, JsValue[] args)
            {
                _owner = owner;
                _value = Arg(args, 0);
                _replacer = Arg(args, 1);
                _result = new Buffer(owner);
                if (_replacer is JsArray list)
                {
                    ulong length = owner.Length(list);
                    _properties = new List<JsValue>();
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (ulong i = 0; i < length; i++)
                    {
                        owner._reserve(0);
                        var item = list.Get(JsString.Create(i.ToString(CultureInfo.InvariantCulture)));
                        if (!(item.IsString() || item.IsNumber() || item.GetType() == BoxedString || item.GetType() == BoxedNumber)) continue;
                        string key = owner.Text(item);
                        if (seen.Add(key)) _properties.Add(JsString.Create(key));
                    }
                }
                JsValue space = Arg(args, 2);
                if (space.GetType() == BoxedNumber) space = JsNumber.Create(TypeConverter.ToNumber(space));
                else if (space.GetType() == BoxedString) space = JsString.Create(owner.Text(space));
                string gap = space.IsString() ? owner.Text(space) : "";
                _gap = space.IsNumber() ? new string(' ', (int)Math.Max(0, Math.Min(10, double.IsNaN(space.AsNumber()) ? 0 : Math.Truncate(space.AsNumber()))))
                    : gap.Substring(0, Math.Min(10, gap.Length));
            }

            internal JsValue Serialize()
            {
                var holder = _owner._engine.Intrinsics.Object.Construct(Array.Empty<JsValue>());
                holder.CreateDataProperty(JsString.Empty, _value);
                var value = Read(holder, JsString.Empty);
                if (Omitted(value)) return JsValue.Undefined;
                Write(value, 0);
                return JsString.Create(_result.Finish());
            }

            private JsValue Read(ObjectInstance holder, JsValue key)
            {
                _owner._reserve(0);
                JsValue value = holder.Get(key);
                if (value.IsObject())
                {
                    var method = value.AsObject().Get("toJSON");
                    if (Callable(method)) value = _owner.Call(method, value, key);
                }
                if (Callable(_replacer)) value = _owner.Call(_replacer, holder, key, value);
                if (value.GetType() == BoxedNumber) value = JsNumber.Create(TypeConverter.ToNumber(value));
                else if (value.GetType() == BoxedString) value = JsString.Create(_owner.Text(value));
                else if (value.GetType() == BoxedBoolean) value = (bool)value.ToObject() ? JsBoolean.True : JsBoolean.False;
                return value;
            }

            private static bool Omitted(JsValue value) => value.IsUndefined() || value.IsSymbol() || Callable(value);

            private void Write(JsValue value, int depth)
            {
                _owner._reserve(0);
                if (value.IsNull() || Omitted(value)) { _result.Append("null"); return; }
                if (value.IsString()) { Quote(_owner.Text(value)); return; }
                if (value.IsBoolean()) { _result.Append(value.AsBoolean() ? "true" : "false"); return; }
                if (value.IsNumber())
                {
                    double number = value.AsNumber();
                    _result.Append(double.IsNaN(number) || double.IsInfinity(number) ? "null" : TypeConverter.ToString(value));
                    return;
                }
                if (!value.IsObject()) { _owner.TypeError("Unsupported JSON value."); return; }
                var obj = value.AsObject();
                if (Callable(_owner._isRawJson) && _owner.Call(_owner._isRawJson, JsValue.Undefined, value).AsBoolean())
                {
                    _result.Append(_owner.Text(obj.Get("rawJSON")));
                    return;
                }
                if (depth >= 24) throw new ScriptTagException("JSON is nested too deeply.");
                if (!_ancestors.Add(obj)) _owner.TypeError("Converting circular structure to JSON.");
                try
                {
                    bool array = obj is JsArray;
                    _result.Append(array ? '[' : '{');
                    int count = 0;
                    if (array)
                    {
                        ulong length = _owner.Length(obj);
                        for (ulong i = 0; i < length; i++)
                        {
                            var child = Read(obj, JsString.Create(i.ToString(CultureInfo.InvariantCulture)));
                            BeforeItem(count++, depth + 1);
                            Write(child, depth + 1);
                        }
                    }
                    else
                    {
                        // Snapshot key order, not property values: getters and replacers
                        // are evaluated exactly once, at their standard traversal position.
                        var keys = _properties;
                        if (keys == null)
                        {
                            // GetOwnPropertyKeys materializes a list before the caller can
                            // inspect its size. Charge from the existing property count first;
                            // this prevents a large key snapshot from bypassing the budget.
                            // Pinned Jint 4.18 caps shape storage at 64 properties. Its iterator
                            // allocates a Key[slotCount] before the first yield; dictionary storage
                            // instead allocates one key wrapper at a time. Reserve before MoveNext,
                            // then budget the snapshot/sort storage from the exact count.
                            _owner._reserve(8192);
                            long propertyCount = 0;
                            using (var properties = obj.GetOwnProperties().GetEnumerator())
                            {
                                while (true)
                                {
                                    _owner._reserve(1024);
                                    if (!properties.MoveNext()) break;
                                    if (properties.Current.Key.IsString()) propertyCount++;
                                }
                            }
                            _owner._reserve(propertyCount * 128L + 8192);
                            keys = obj.GetOwnPropertyKeys(Types.String);
                            keys.RemoveAll(key => !obj.GetOwnProperty(key).Enumerable);
                        }
                        foreach (var key in keys)
                        {
                            var child = Read(obj, key);
                            if (Omitted(child)) continue;
                            BeforeItem(count++, depth + 1);
                            Quote(_owner.Text(key));
                            _result.Append(':');
                            if (_gap.Length != 0) _result.Append(' ');
                            Write(child, depth + 1);
                        }
                    }
                    if (count != 0 && _gap.Length != 0) Indent(depth);
                    _result.Append(array ? ']' : '}');
                }
                finally { _ancestors.Remove(obj); }
            }

            private void BeforeItem(int count, int depth)
            {
                if (count != 0) _result.Append(',');
                if (_gap.Length != 0) Indent(depth);
            }

            private void Indent(int depth)
            {
                _result.Append('\n');
                for (int i = 0; i < depth; i++) _result.Append(_gap);
            }

            private void Quote(string text)
            {
                _result.Append('"');
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    switch (c)
                    {
                        case '"': _result.Append("\\\""); continue;
                        case '\\': _result.Append("\\\\"); continue;
                        case '\b': _result.Append("\\b"); continue;
                        case '\f': _result.Append("\\f"); continue;
                        case '\n': _result.Append("\\n"); continue;
                        case '\r': _result.Append("\\r"); continue;
                        case '\t': _result.Append("\\t"); continue;
                    }
                    if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        _result.Append(c); _result.Append(text[++i]);
                    }
                    else if (c < ' ' || char.IsSurrogate(c))
                    {
                        _result.Append("\\u");
                        _result.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else _result.Append(c);
                }
                _result.Append('"');
            }
        }
    }
}
