using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Acornima;
using Acornima.Ast;
using Jint;
using Jint.Native;
using Jint.Native.Object;
using Jint.Runtime;
using Jint.Runtime.Interop;

namespace JipperOverlayer.Overlayer.Tags
{
    /// <summary>One cached JS program; every evaluation gets a new, synchronous realm.</summary>
    internal sealed partial class ScriptTagRuntime
    {
        internal const int MaxSourceLength = 4096;
        internal const int MaxOutputLength = 4096;
        private const int MaxTagNameLength = 128;
        private const int MaxRepeatedStringLength = 16 * 1024;
        private const uint MaxArrayLength = 4096;
        private const int MaxTagReads = 24;
        private const int MaxStatements = 1500;
        private const int MaxAstDepth = 48;
        private const int MaxMemoryBytes = 1024 * 1024;
        private static readonly TimeSpan ExecutionBudget = TimeSpan.FromMilliseconds(120);
        private static readonly TimeSpan ColdExecutionBudget = TimeSpan.FromMilliseconds(150);
        private static int _executionStarted;
        private static readonly TimeSpan RegexBudget = TimeSpan.FromMilliseconds(5);
        private static readonly ScriptPreparationOptions Preparation = new()
        {
            // Validate the tree before handing it to Jint's interpreter/optimizer.
            StaticAnalysis = false,
            ParsingOptions = new() { AllowReturnOutsideFunction = true, RegexTimeout = RegexBudget }
        };
        private static readonly ParserOptions RegexValidationParserOptions = new()
        {
            EcmaVersion = EcmaVersion.ES17,
            AllowReturnOutsideFunction = true,
            OnRegExp = static (in RegExpParsingContext context) =>
            {
                context.Validate();
                return RegExpParseResult.ForSuccess();
            }
        };
        private static readonly string[] DisabledGlobals =
        {
            "eval", "BigInt", "BigInt64Array", "BigUint64Array", "Promise", "Proxy", "ShadowRealm",
            "WeakRef", "FinalizationRegistry", "Atomics", "ArrayBuffer", "SharedArrayBuffer", "DataView",
            "Int8Array", "Uint8Array", "Uint8ClampedArray", "Int16Array", "Uint16Array", "Int32Array",
            "Uint32Array", "Float16Array", "Float32Array", "Float64Array"
        };

        private readonly Lazy<Prepared<Script>> _program;

        internal ScriptTagRuntime(string source)
        {
            _program = new(() => Prepare(source));
        }

        /// <summary>
        /// The host lookup maps unknown tags to null. Successful JS null/undefined likewise maps
        /// to a null value (missing); any error returns false and a bounded diagnostic.
        /// </summary>
        internal bool TryEvaluate(Func<string, object> readTag, out object value, out string error)
        {
            value = null;
            error = null;
            try
            {
                var program = _program.Value;
                // First execution also pays for Jint's lazy framework initialization and JIT.
                var budget = Interlocked.Exchange(ref _executionStarted, 1) == 0 ? ColdExecutionBudget : ExecutionBudget;
                using var engine = new Engine(options =>
                {
                    options.Strict().DisableStringCompilation().MaxStatements(MaxStatements)
                        .LimitMemory(MaxMemoryBytes).TimeoutInterval(budget).LimitRecursion(24)
                        .MaxArraySize(MaxArrayLength).RegexTimeoutInterval(RegexBudget);
                    options.Constraints.StackOverflowGuard = true;
                    options.Interop.Enabled = false;
                    options.Interop.WrapObjectHandler = static (_, _, _) => throw new ScriptTagException("CLR objects are not available.");
                    // Leave Modules.ModuleLoader at its fail-fast default; no host module paths or require().
                });
                foreach (var name in DisabledGlobals) engine.Global.Delete(JsString.Create(name));

                var calls = 0;
                long started = 0;
                long allocationStart = 0;
                void CheckBudget()
                {
                    CheckTime(started, budget);
                    if (GC.GetAllocatedBytesForCurrentThread() - allocationStart > MaxMemoryBytes)
                        throw new ScriptTagException("Script allocation limit exceeded.");
                }
                void ReserveAllocation(long bytes)
                {
                    CheckBudget();
                    long used = GC.GetAllocatedBytesForCurrentThread() - allocationStart;
                    if (bytes < 0 || bytes > MaxMemoryBytes - used)
                        throw new ScriptTagException("Script allocation limit exceeded.");
                }
                new NativeOperations(engine, ReserveAllocation).Install();
                // Select the JsValue overload. ClrFunction is a native JS function, not a delegate/object wrapper.
                engine.SetValue("tag", (JsValue) new ClrFunction(engine, "tag", (_, args) =>
                {
                    if (++calls > MaxTagReads) throw new ScriptTagException("Too many tag() calls.");
                    CheckTime(started, budget);
                    if (args.Length != 1 || args[0] is not JsString name || name.Length is 0 or > MaxTagNameLength)
                        throw new ScriptTagException("tag() requires one short string name.");
                    var input = readTag?.Invoke(name.AsString());
                    CheckTime(started, budget);
                    return ToJsPrimitive(input);
                }, length: 1));

                allocationStart = GC.GetAllocatedBytesForCurrentThread();
                started = Stopwatch.GetTimestamp();
                var result = FromJsPrimitive(engine.Evaluate(in program));
                CheckBudget();
                value = result;
                return true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
            {
                error = Describe(ex);
                return false;
            }
        }

        private static Prepared<Script> Prepare(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) throw new ScriptTagException("Script is empty.");
            if (source.Length > MaxSourceLength) throw new ScriptTagException("Script is too long.");
            var regexScan = new Parser(RegexValidationParserOptions).ParseScript(source, strict: true);
            var scanNodes = new Stack<Node>();
            scanNodes.Push(regexScan);
            while (scanNodes.Count > 0)
            {
                var node = scanNodes.Pop();
                if (node is RegExpLiteral literal)
                    NativeOperations.ValidateRegexPattern(literal.RegExp.Pattern, literal.RegExp.Flags);
                foreach (var child in node.ChildNodes) scanNodes.Push(child);
            }

            var program = Engine.PrepareScript(source, strict: true, options: Preparation);
            var nodes = new Stack<(Node Node, int Depth)>();
            nodes.Push((program.Program, 0));
            while (nodes.Count > 0)
            {
                var (node, depth) = nodes.Pop();
                if (depth > MaxAstDepth) throw new ScriptTagException("Script is nested too deeply.");
                if (node is ImportExpression or BigIntLiteral or AwaitExpression or YieldExpression
                    || node is IFunction { Async: true } or IFunction { Generator: true })
                    throw new ScriptTagException("Imports, BigInt literals, async functions and generators are not available.");
                foreach (var child in node.ChildNodes) nodes.Push((child, depth + 1));
            }
            return program;
        }

        private static void CheckTime(long start, TimeSpan budget)
        {
            if (Stopwatch.GetTimestamp() - start > budget.TotalSeconds * Stopwatch.Frequency)
                throw new TimeoutException();
        }

        private static JsValue ToJsPrimitive(object value) => value switch
        {
            null => JsValue.Null,
            string s when s.Length <= MaxOutputLength => JsString.Create(s),
            string => throw new ScriptTagException("The tag value is too long."),
            bool b => b ? JsBoolean.True : JsBoolean.False,
            byte n => JsNumber.Create(n), sbyte n => JsNumber.Create(n),
            short n => JsNumber.Create(n), ushort n => JsNumber.Create(n),
            int n => JsNumber.Create(n), uint n => JsNumber.Create((double) n),
            long n => JsNumber.Create((double) n), ulong n => JsNumber.Create((double) n),
            float n => JsNumber.Create(n), double n => JsNumber.Create(n),
            decimal n => JsNumber.Create((double) n),
            _ => throw new ScriptTagException("The tag did not return a string, number or boolean.")
        };

        private static object FromJsPrimitive(JsValue value)
        {
            if (value.IsNull() || value.IsUndefined()) return null;
            if (value.IsBoolean()) return value.AsBoolean();
            if (value.IsNumber()) return value.AsNumber();
            if (value is JsString text)
            {
                if (text.Length > MaxOutputLength) throw new ScriptTagException("The script result is too long.");
                return text.AsString();
            }
            throw new ScriptTagException("The script must return a string, number or boolean.");
        }

        private static string Describe(Exception ex)
        {
            var message = ex switch
            {
                ScriptTagException => ex.Message,
                TimeoutException => "Script time limit exceeded.",
                MemoryLimitExceededException => "Script allocation limit exceeded.",
                StatementsCountOverflowException => "Script statement limit exceeded.",
                RecursionDepthOverflowException => "Script recursion limit exceeded.",
                JavaScriptException => ex.Message,
                Acornima.ParseErrorException => ex.Message,
                JintException { InnerException: Acornima.ParseErrorException parseError } => parseError.Message,
                _ => "Script execution failed (" + ex.GetType().Name + ")."
            };
            if (string.IsNullOrEmpty(message)) return "Script execution failed.";
            return (message.Length > 240 ? message.Substring(0, 240) + "…" : message)
                .Replace('\r', ' ').Replace('\n', ' ');
        }

        private sealed class ScriptTagException(string message) : Exception(message);
    }

    /// <summary>Resolve only the bundled dependency list and only for this runtime's own assemblies.</summary>
    internal static class ScriptRuntimeAssemblies
    {
        private const string ResourcePrefix = "JipperOverlayer.ScriptRuntime.";
        private const string Unsafe = "System.Runtime.CompilerServices.Unsafe, Version=6.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a";
        private const string Memory = "System.Memory, Version=4.0.1.2, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51";
        private static readonly Assembly Owner = typeof(ScriptRuntimeAssemblies).Assembly;
        private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
        {
            "Jint, Version=4.18.0.0, Culture=neutral, PublicKeyToken=2e92ba9c8d81157f",
            "Acornima, Version=1.9.0.0, Culture=neutral, PublicKeyToken=496b38436bb9edeb",
            "System.Buffers, Version=4.0.3.0, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51",
            Memory,
            "System.Numerics.Vectors, Version=4.1.4.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a",
            Unsafe
        };
        private static readonly Dictionary<string, Assembly> Loaded = new(StringComparer.OrdinalIgnoreCase);

        // Install before any code (including tag discovery by reflection) can touch a Jint/Acornima type.
        [ModuleInitializer]
        internal static void Register() => AppDomain.CurrentDomain.AssemblyResolve += Resolve;

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            var requester = args.RequestingAssembly;
            if (requester == null || (requester != Owner && !Allowed.Contains(requester.FullName))) return null;
            var identity = args.Name;
            // System.Memory carries an old Unsafe reference. NuGet resolves the compatible 6.x asset;
            // Unity does not read the binding redirects an executable project would normally generate.
            if (requester.FullName == Memory && identity ==
                "System.Runtime.CompilerServices.Unsafe, Version=4.0.4.1, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")
                identity = Unsafe;
            if (!Allowed.Contains(identity)) return null;

            lock (Loaded)
            {
                if (Loaded.TryGetValue(identity, out var assembly)) return assembly;
                var filename = new AssemblyName(identity).Name + ".dll";
                using var stream = Owner.GetManifestResourceStream(ResourcePrefix + filename);
                if (stream == null) return null;
                var bytes = new byte[(int) stream.Length];
                var read = 0;
                while (read < bytes.Length)
                {
                    var count = stream.Read(bytes, read, bytes.Length - read);
                    if (count == 0) return null;
                    read += count;
                }
                assembly = Assembly.Load(bytes);
                if (!StringComparer.OrdinalIgnoreCase.Equals(assembly.FullName, identity)) return null;
                Loaded.Add(identity, assembly);
                return assembly;
            }
        }
    }
}

#if NETFRAMEWORK
namespace System.Runtime.CompilerServices
{
    // The compiler supports module initializers on net481, which does not define this marker.
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class ModuleInitializerAttribute : Attribute;
}
#endif
