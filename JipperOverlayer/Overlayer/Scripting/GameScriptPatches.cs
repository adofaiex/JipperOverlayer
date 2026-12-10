using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace JipperOverlayer.Overlayer.Scripting;

internal static class GameScriptPatches
{
    private const string PatchOwner = "JipperOverlayer.LocalGameScripts";
    private static readonly Harmony Harmony = new(PatchOwner);
    private static readonly object Sync = new();
    private static Dictionary<MethodBase, Entry> _live = new();
    private static int _mainThread;
    [ThreadStatic] private static bool _runningScript;

    private sealed class Entry
    {
        internal MethodInfo Method;
        internal string Id;
        internal bool Paused;
        internal Dictionary<string, object> Controls;
        internal HashSet<string> ApprovedTagNames;
        internal Type[] Slots;
        internal PatchScript Prefix, Postfix;
        internal long PrefixRetry, PostfixRetry;
        internal bool PrefixWarned, PostfixWarned;
    }

    internal static string Apply(bool enabled, IEnumerable<GameScriptPatch> defs) => Apply(enabled, defs, out _);

    internal static string Apply(bool enabled, IEnumerable<GameScriptPatch> defs, out bool applied, string[] tagNames = null)
    {
        applied = false;
        lock (Sync)
        {
            if (!enabled) { Clear(); applied = true; return "JavaScript game patches disabled."; }
            var pending = new Dictionary<MethodBase, Entry>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var approvedTagNames = new HashSet<string>(tagNames ?? PatchTagValues.CaptureNames(), StringComparer.Ordinal);
            try
            {
                if (defs != null) foreach (var def in defs)
                {
                    if (def?.Enabled != true) continue;
                    if (pending.Count >= 32) throw new InvalidOperationException("Maximum 32 active patches.");
                    var method = Resolve(def.Target, typeof(scrController).Assembly);
                    var prefix = string.IsNullOrWhiteSpace(def.Prefix) ? null : new PatchScript(def.Prefix, true);
                    var postfix = string.IsNullOrWhiteSpace(def.Postfix) ? null : new PatchScript(def.Postfix, false);
                    if (prefix == null && postfix == null) throw new InvalidOperationException("Prefix or Postfix required: " + method.Name);
                    if (pending.ContainsKey(method)) throw new InvalidOperationException("Duplicate target: " + method.Name);
                    if (!string.IsNullOrEmpty(def.Id) && !ids.Add(def.Id)) throw new InvalidOperationException("Duplicate patch ID.");
                    pending.Add(method, new Entry
                    {
                        Method = method, Id = def.Id, Paused = def.Paused, Controls = GameScriptControl.ReadValues(def.Controls),
                        ApprovedTagNames = approvedTagNames,
                        Slots = Array.ConvertAll(method.GetParameters(), p => p.ParameterType), Prefix = prefix, Postfix = postfix,
                    });
                }
            }
            catch (Exception e) { return "Not applied (previous patches unchanged): " + e.Message; }

            Clear();
            _mainThread = Thread.CurrentThread.ManagedThreadId;
            try
            {
                foreach (var entry in pending.Values)
                {
                    var hooks = entry.Method.ReturnType == typeof(void) ? typeof(VoidHooks) : typeof(ResultHooks);
                    string suffix = entry.Method.ReturnType == typeof(void) ? "" : entry.Method.ReturnType.Name;
                    Harmony.Patch(entry.Method,
                        prefix: entry.Prefix == null ? null : new HarmonyMethod(hooks.GetMethod("Prefix" + suffix)),
                        postfix: entry.Postfix == null ? null : new HarmonyMethod(hooks.GetMethod("Postfix" + suffix)));
                }
                Volatile.Write(ref _live, pending);
                applied = true;
                int paused = 0;
                foreach (var entry in pending.Values) if (entry.Paused) paused++;
                return (pending.Count - paused) + " JavaScript game patch(es) active." + (paused == 0 ? "" : " Paused: " + paused + ".");
            }
            catch (Exception e)
            {
                Clear();
                return "Installation failed; scripts disabled: " + e.Message;
            }
        }
    }

    internal static void Clear()
    {
        lock (Sync)
        {
            Volatile.Write(ref _live, new Dictionary<MethodBase, Entry>());
            PatchTagValues.ClearAll();
            try { Harmony.UnpatchAll(PatchOwner); }
            catch (Exception e) { Loader.Warning("Game script unpatch: " + e.GetType().Name); }
        }
    }

    // Setting changes update only the approved entry, never recompile or execute draft code.
    internal static void UpdateEntry(string id, bool paused, Dictionary<string, object> controls = null)
    {
        lock (Sync)
        {
            foreach (var entry in _live.Values)
            {
                if (entry.Id != id) continue;
                entry.Paused = paused;
                if (controls != null) entry.Controls = controls;
                if (paused) PatchTagValues.Clear(entry);
                else { entry.PrefixRetry = entry.PostfixRetry = 0; entry.PrefixWarned = entry.PostfixWarned = false; }
                break;
            }
        }
    }

    internal static void RemoveEntry(string id)
    {
        lock (Sync)
        {
            foreach (var entry in _live.Values)
            {
                if (entry.Id != id) continue;
                entry.Paused = true;
                PatchTagValues.Clear(entry);
                var next = new Dictionary<MethodBase, Entry>(_live);
                next.Remove(entry.Method);
                Volatile.Write(ref _live, next);
                try { Harmony.Unpatch(entry.Method, HarmonyPatchType.All, PatchOwner); }
                catch (Exception e) { Loader.Warning("Game script unpatch: " + e.GetType().Name); }
                break;
            }
        }
    }

    internal static MethodInfo Resolve(string signature, Assembly gameAssembly)
    {
        signature = (signature ?? "").Trim();
        int delimiter = signature.IndexOf("::", StringComparison.Ordinal);
        int open = signature.IndexOf('(', Math.Max(0, delimiter + 2));
        if (delimiter <= 0 || open <= delimiter + 2 || !signature.EndsWith(")", StringComparison.Ordinal) || signature.Length > 512)
            throw new ArgumentException("Use exact signature Type::Method(System.Int32,...). Include () for no arguments.");
        string name = signature.Substring(delimiter + 2, open - delimiter - 2).Trim();
        string list = signature.Substring(open + 1, signature.Length - open - 2).Trim();
        var type = gameAssembly.GetType(signature.Substring(0, delimiter).Trim(), false, false);
        if (type == null || type.Assembly != gameAssembly || type.ContainsGenericParameters) throw new ArgumentException("Target type must be in the game assembly.");
        var parts = list.Length == 0 ? Array.Empty<string>() : list.Split(',');
        if (parts.Length > 16) throw new ArgumentException("Too many method parameters.");
        MethodInfo hit = null;
        foreach (var candidate in type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
        {
            if (candidate.Name != name || candidate.IsGenericMethod || candidate.IsAbstract || candidate.GetMethodBody() == null) continue;
            var ps = candidate.GetParameters();
            if (ps.Length != parts.Length) continue;
            bool same = true;
            for (int i = 0; i < parts.Length; i++) if (ps[i].ParameterType.FullName != parts[i].Trim()) { same = false; break; }
            if (!same) continue;
            if (hit != null) throw new ArgumentException("Ambiguous method signature.");
            hit = candidate;
        }
        if (hit == null) throw new ArgumentException("Managed method was not found: " + name);
        foreach (var p in hit.GetParameters())
            if (p.ParameterType.IsByRef || !PatchPrimitives.Supports(p.ParameterType))
                throw new ArgumentException("Only by-value primitive arguments are supported: " + name);
        if (hit.ReturnType != typeof(void) && !PatchPrimitives.Supports(hit.ReturnType))
            throw new ArgumentException("Only void or a primitive result is supported: " + name);
        return hit;
    }

    private static PatchInvocation Invoke(MethodBase method, object[] args, object result, bool prefix, bool ran)
    {
        if (_runningScript || Thread.CurrentThread.ManagedThreadId != _mainThread || !Volatile.Read(ref _live).TryGetValue(method, out var entry) || entry.Paused) return null;
        var script = prefix ? entry.Prefix : entry.Postfix;
        if (script == null) return null;
        ref long retry = ref (prefix ? ref entry.PrefixRetry : ref entry.PostfixRetry);
        if (Stopwatch.GetTimestamp() < retry) return null;
        try
        {
            _runningScript = true;
            var invocation = new PatchInvocation(entry.Slots, entry.Method.ReturnType, args, result, prefix, ran, entry.Controls, entry.ApprovedTagNames);
            script.Execute(invocation);
            invocation.CommitArgs();
            invocation.CommitTags(entry);
            return invocation;
        }
        catch (Exception e)
        {
            retry = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
            ref bool warned = ref (prefix ? ref entry.PrefixWarned : ref entry.PostfixWarned);
            if (!warned) { warned = true; Loader.Warning("Game script " + method.Name + " " + (prefix ? "Prefix" : "Postfix") + " failed: " + e.GetType().Name + ": " + e.Message); }
            return null;
        }
        finally { _runningScript = false; }
    }

    private static class VoidHooks
    {
        public static bool Prefix(MethodBase __originalMethod, object[] __args) => Invoke(__originalMethod, __args, null, true, false)?.SkipOriginal != true;
        public static void Postfix(MethodBase __originalMethod, object[] __args, bool __runOriginal) => Invoke(__originalMethod, __args, null, false, __runOriginal);
    }
    private static class ResultHooks
    {
        private static bool Before<T>(MethodBase __originalMethod, object[] __args, ref T __result)
        {
            var invocation = Invoke(__originalMethod, __args, __result, true, false);
            if (invocation?.ResultChanged == true) __result = (T)invocation.Result;
            return invocation?.SkipOriginal != true;
        }
        private static void After<T>(MethodBase __originalMethod, object[] __args, ref T __result, bool __runOriginal)
        {
            var invocation = Invoke(__originalMethod, __args, __result, false, __runOriginal);
            if (invocation?.ResultChanged == true) __result = (T)invocation.Result;
        }

        // Harmony receives concrete, non-generic patch methods, including exact result by-ref types.
        public static bool PrefixBoolean(MethodBase __originalMethod, object[] __args, ref bool __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixBoolean(MethodBase __originalMethod, object[] __args, ref bool __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixChar(MethodBase __originalMethod, object[] __args, ref char __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixChar(MethodBase __originalMethod, object[] __args, ref char __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixString(MethodBase __originalMethod, object[] __args, ref string __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixString(MethodBase __originalMethod, object[] __args, ref string __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixSingle(MethodBase __originalMethod, object[] __args, ref float __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixSingle(MethodBase __originalMethod, object[] __args, ref float __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixDouble(MethodBase __originalMethod, object[] __args, ref double __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixDouble(MethodBase __originalMethod, object[] __args, ref double __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixSByte(MethodBase __originalMethod, object[] __args, ref sbyte __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixSByte(MethodBase __originalMethod, object[] __args, ref sbyte __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixByte(MethodBase __originalMethod, object[] __args, ref byte __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixByte(MethodBase __originalMethod, object[] __args, ref byte __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixInt16(MethodBase __originalMethod, object[] __args, ref short __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixInt16(MethodBase __originalMethod, object[] __args, ref short __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixUInt16(MethodBase __originalMethod, object[] __args, ref ushort __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixUInt16(MethodBase __originalMethod, object[] __args, ref ushort __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixInt32(MethodBase __originalMethod, object[] __args, ref int __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixInt32(MethodBase __originalMethod, object[] __args, ref int __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixUInt32(MethodBase __originalMethod, object[] __args, ref uint __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixUInt32(MethodBase __originalMethod, object[] __args, ref uint __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixInt64(MethodBase __originalMethod, object[] __args, ref long __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixInt64(MethodBase __originalMethod, object[] __args, ref long __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
        public static bool PrefixUInt64(MethodBase __originalMethod, object[] __args, ref ulong __result) => Before(__originalMethod, __args, ref __result);
        public static void PostfixUInt64(MethodBase __originalMethod, object[] __args, ref ulong __result, bool __runOriginal) => After(__originalMethod, __args, ref __result, __runOriginal);
    }
}
