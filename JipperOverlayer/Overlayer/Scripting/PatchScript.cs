using System;
using System.Collections.Generic;
using System.Diagnostics;
using Acornima.Ast;
using Jint;
using Jint.Native;
using Jint.Runtime.Interop;

namespace JipperOverlayer.Overlayer.Scripting;

internal sealed class PatchScriptException(string message) : Exception(message);

/// <summary>A restricted, synchronous JavaScript program over invocation-local primitive slots.</summary>
internal sealed class PatchScript
{
    private const int MaxSource = 4096;
    private const int MaxApiCalls = 40;
    private const int MaxAllocated = 1024 * 1024;
    private static readonly TimeSpan TimeLimit = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan FirstCallLimit = TimeSpan.FromMilliseconds(250);
    private int _warmedUp;
    private readonly Prepared<Script> _body;

    internal PatchScript(string source, bool prefix)
    {
        if (source.Length > MaxSource) throw new PatchScriptException("Script exceeds 4096 characters.");
        _body = Engine.PrepareScript(source, strict: true, options: new ScriptPreparationOptions
        {
            StaticAnalysis = false,
            ParsingOptions = new() { AllowReturnOutsideFunction = true }
        });
        ValidateSyntax(_body.Program, prefix);
    }

    internal void Execute(PatchInvocation invocation)
    {
        var limit = System.Threading.Interlocked.Exchange(ref _warmedUp, 1) == 0 ? FirstCallLimit : TimeLimit;
        using var engine = new Engine(options =>
        {
            options.Strict().DisableStringCompilation().LimitRecursion(12).MaxStatements(650)
                .TimeoutInterval(limit).LimitMemory(MaxAllocated).MaxArraySize(64);
            options.Constraints.StackOverflowGuard = true;
            options.Interop.Enabled = false;
            options.Interop.WrapObjectHandler = static (_, _, _) => throw new PatchScriptException("CLR objects are unavailable.");
        });

        var calls = 0;
        long started = 0;
        long allocated = 0;
        void CheckBudget()
        {
            if (Stopwatch.GetTimestamp() - started > (long)(limit.TotalSeconds * Stopwatch.Frequency))
                throw new PatchScriptException("Script exceeded its time budget.");
            if (GC.GetAllocatedBytesForCurrentThread() - allocated > MaxAllocated)
                throw new PatchScriptException("Script exceeded its allocation budget.");
        }
        void Bind(string name, int min, int max, Func<JsValue[], JsValue> invoke)
        {
            engine.SetValue(name, (JsValue)new ClrFunction(engine, name, (_, args) =>
            {
                if (++calls > MaxApiCalls) throw new PatchScriptException("Too many patch API calls.");
                CheckBudget();
                if (args.Length < min || args.Length > max) throw new PatchScriptException("Invalid arity for " + name + "().");
                return invoke(args);
            }, length: max));
        }
        Bind("argCount", 0, 0, _ => JsNumber.Create(invocation.Count));
        Bind("getArg", 1, 1, a => invocation.GetArg(a[0]));
        Bind("control", 1, 1, a => invocation.GetControl(a[0]));
        Bind("setTag", 2, 2, a => { invocation.SetTag(a[0], a[1]); return JsValue.Undefined; });
        if (invocation.IsPrefix)
        {
            Bind("setArg", 2, 2, a => { invocation.SetArg(a[0], a[1]); return JsValue.Undefined; });
            Bind("skip", 0, 1, a => { invocation.Skip(a); return JsValue.Undefined; });
        }
        else
        {
            Bind("ranOriginal", 0, 0, _ => invocation.RanOriginal ? JsBoolean.True : JsBoolean.False);
            Bind("getResult", 0, 0, _ => invocation.GetResult());
            Bind("setResult", 1, 1, a => { invocation.SetResult(a[0]); return JsValue.Undefined; });
        }
        // Host API registration is engine setup, not user-script work. Start both budgets
        // only after every binding is installed so cold CLR/Jint setup cannot consume them.
        started = Stopwatch.GetTimestamp();
        allocated = GC.GetAllocatedBytesForCurrentThread();
        engine.Evaluate(in _body);
        CheckBudget();
    }

    private static bool CommonApi(string name) => name is "argCount" or "getArg" or "control" or "setTag";
    private static bool IsApi(string name, bool prefix) => CommonApi(name) || (prefix
        ? name is "setArg" or "skip"
        : name is "ranOriginal" or "getResult" or "setResult");

    // Restrict the entire tree (not just what ran on a particular invocation). No member access,
    // object/array construction, user functions, regex, dynamic code, imports or non-host calls.
    private static void ValidateSyntax(Script program, bool prefix)
    {
        var locals = new HashSet<string>(StringComparer.Ordinal) { "undefined", "NaN", "Infinity" };
        var identifiers = new List<string>();
        var work = new Stack<(Node Node, int Depth)>();
        work.Push((program, 0));
        while (work.Count != 0)
        {
            var (node, depth) = work.Pop();
            if (depth > 32) throw new PatchScriptException("Script syntax is nested too deeply.");
            switch (node)
            {
                case CallExpression call:
                    if (call.Callee is not Identifier callee || !IsApi(callee.Name, prefix))
                        throw new PatchScriptException("Only direct calls to this hook's patch API are allowed.");
                    break;
                case VariableDeclarator declaration:
                    if (declaration.Id is not Identifier local || IsApi(local.Name, prefix)
                        || local.Name is "undefined" or "NaN" or "Infinity")
                        throw new PatchScriptException("Use a simple local variable name that is not reserved by the patch API.");
                    locals.Add(local.Name);
                    break;
                case Identifier id:
                    identifiers.Add(id.Name);
                    break;
                case RegExpLiteral or BigIntLiteral:
                    throw new PatchScriptException("Only primitive string, number, boolean and null literals are allowed.");
                default:
                    if (node.Type.ToString() is not ("Program" or "BlockStatement" or "EmptyStatement"
                        or "ExpressionStatement" or "VariableDeclaration" or "IfStatement" or "ReturnStatement"
                        or "ForStatement" or "WhileStatement" or "DoWhileStatement" or "BreakStatement" or "ContinueStatement"
                        or "Literal" or "NumericLiteral" or "StringLiteral" or "BooleanLiteral" or "NullLiteral"
                        or "BinaryExpression" or "LogicalExpression" or "UnaryExpression" or "AssignmentExpression"
                        or "UpdateExpression" or "ConditionalExpression" or "SequenceExpression"))
                        throw new PatchScriptException("Unsupported JavaScript syntax: " + node.Type + ".");
                    break;
            }
            foreach (var child in node.ChildNodes) work.Push((child, depth + 1));
        }
        foreach (var name in identifiers)
            if (!locals.Contains(name) && !IsApi(name, prefix))
                throw new PatchScriptException("Unknown patch script name: " + name + ".");
    }
}

internal sealed class PatchInvocation(Type[] slots, Type returnType, object[] args, object result, bool isPrefix, bool ranOriginal,
    IReadOnlyDictionary<string, object> controls, ISet<string> approvedTagNames)
{
    private object[] _changedArgs;
    private Dictionary<string, object> _tagWrites;
    internal object Result { get; private set; } = result;
    internal bool ResultChanged { get; private set; }
    internal bool SkipOriginal { get; private set; }
    internal bool IsPrefix { get; } = isPrefix;
    internal bool RanOriginal { get; } = ranOriginal;
    internal int Count => slots.Length;

    private int Index(JsValue value)
    {
        if (value.IsNumber())
        {
            var i = value.AsNumber();
            if (i >= 0 && i < slots.Length && i == Math.Truncate(i)) return (int)i;
        }
        throw new PatchScriptException("Argument index must be a valid zero-based integer.");
    }

    internal JsValue GetArg(JsValue index)
    {
        var i = Index(index);
        return PatchPrimitives.Read(slots[i], (_changedArgs ?? args)[i]);
    }

    internal void SetArg(JsValue index, JsValue value)
    {
        var i = Index(index);
        var converted = PatchPrimitives.Write(slots[i], value);
        _changedArgs ??= (object[])args.Clone();
        _changedArgs[i] = converted;
    }

    internal JsValue GetResult() => returnType == typeof(void) ? JsValue.Undefined : PatchPrimitives.Read(returnType, Result);

    internal void SetResult(JsValue value)
    {
        if (returnType == typeof(void)) throw new PatchScriptException("A void method has no result.");
        Result = PatchPrimitives.Write(returnType, value);
        ResultChanged = true;
    }

    internal void Skip(JsValue[] values)
    {
        if (returnType == typeof(void) ? values.Length != 0 : values.Length != 1)
            throw new PatchScriptException("Use skip() for void methods and skip(value) for non-void methods.");
        if (values.Length == 1) SetResult(values[0]);
        SkipOriginal = true;
    }

    internal JsValue GetControl(JsValue key)
    {
        if (!key.IsString() || !GameScriptControl.IsKey(key.AsString()))
            throw new PatchScriptException("control() requires a valid string key.");
        if (!controls.TryGetValue(key.AsString(), out var value)) return JsValue.Undefined;
        return PatchPrimitives.Read(value.GetType(), value);
    }

    internal void SetTag(JsValue key, JsValue value)
    {
        string name = key.IsString() ? key.AsString() : null;
        if (!GameScriptControl.IsKey(name) || !approvedTagNames.Contains(name))
            throw new PatchScriptException("setTag() requires a custom tag configured when applying game patches.");
        object primitive = value.IsBoolean() ? PatchPrimitives.Write(typeof(bool), value)
            : value.IsNumber() ? PatchPrimitives.Write(typeof(double), value)
            : value.IsString() ? PatchPrimitives.Write(typeof(string), value)
            : throw new PatchScriptException("setTag() accepts a string, finite number or boolean.");
        (_tagWrites ??= new(StringComparer.Ordinal))[name] = primitive;
    }

    internal void CommitTags(object owner) => PatchTagValues.Publish(owner, _tagWrites);

    internal void CommitArgs()
    {
        if (_changedArgs != null) Array.Copy(_changedArgs, args, args.Length);
    }
}
