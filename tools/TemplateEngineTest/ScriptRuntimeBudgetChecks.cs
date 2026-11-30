using System;
using System.Collections.Generic;
using Jint;
using JipperOverlayer.Overlayer.Tags;

internal static class ScriptRuntimeBudgetChecks
{
    internal static void Run()
    {
        var control = new ScriptTagRuntime("2 + 3");
        if (!control.TryEvaluate(null, out var value, out var error) || !Equals(value, 5.0))
            throw new InvalidOperationException("Script budget control failed: " + error);

        // Must precede all large regex inputs: warming an oversized input can hide
        // the first growth of pooled native regex work buffers.
        CheckNativePreallocationOrder();
        CheckImplicitRegexConstruction();
        CheckRegexDispatchCompatibility();
        CheckJsonEnumerationReservation();
        CheckRegexFirstGrowth();
        CheckRegexMatchArrayAllocation();

        // Warm both Jint and its pools, then measure the same bounded reproduction.
        var join = new ScriptTagRuntime("Array(1024).fill('x'.repeat(4096)).join('').length");
        join.TryEvaluate(null, out _, out _);
        long started = GC.GetAllocatedBytesForCurrentThread();
        bool accepted = join.TryEvaluate(null, out _, out error);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - started;
        if (accepted || allocated > 1024 * 1024)
            throw new InvalidOperationException($"Native join must be rejected before allocation exceeds 1 MiB; accepted={accepted}, allocated={allocated}, error={error}");

        Check("['a',null,undefined,'b'].join('|')", "a|||b");
        Check("Array(3).join('-')", "--");
        Check("[1,2,3].join()", "1,2,3");
        Check("['a','b'].join(null)", "anullb");
        Check("[[1,2],[3,4]].join('|')", "1,2|3,4");
        Check("let a=[1]; a.push(a); a.push(2); a.join('|')", "1||2");
        Check("Array.prototype.join.call({0:'a',2:'b',length:3},'-')", "a--b");
        Check("Array.prototype.join.call('ab','-')", "a-b");
        Check("let n=0; let item={toString(){n++;return 'x';}}; [item,item].join('') + n", "xx2");
        Check("let a=['x','y']; let sep={toString(){a[0]='z';return '|';}}; a.join(sep)", "z|y");
        Check("Array(1024).fill('x').join('').length", 1024.0);
        Check("Array(4096).fill('abcd').join('').length", 16384.0);
        Reject("Array.prototype.join.call({length:1e12},'')");
        Reject("Array.prototype.join.call(null,',')");
        Reject("Array(4096).fill('abcde').join('').length");
        Reject("Array(1024).fill('x').join('y'.repeat(4096)).length");
        Reject("[Symbol('x')].join('')");
        CheckExpandingNativeAllocations();
        CheckNativeCompatibility();
        Console.WriteLine($"Script runtime budget checks: 19 original checks plus expansion/compatibility cases passed; rejected join allocated {allocated} bytes");
    }

    // Use the real native implementations with a denying reservation callback. These
    // probes make the ordering deterministic without trying to consume exactly 1 MiB.
    private static void CheckNativePreallocationOrder()
    {
        using var engine = new Jint.Engine();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var nativesType = typeof(ScriptTagRuntime).GetNestedType("NativeOperations", System.Reflection.BindingFlags.NonPublic);
        var failures = new List<string>();
        var deferred = new DeferredStringProbe();
        bool denied = false;
        Action<long> denyMaterialization = bytes =>
        {
            if (bytes < deferred.Length * 2L + 24) return;
            denied = true;
            throw new ReservationDeniedException();
        };
        object natives = Activator.CreateInstance(nativesType, flags, null, new object[] { engine, denyMaterialization }, null);
        try { nativesType.GetMethod("Text", flags).Invoke(natives, new object[] { deferred }); }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is ReservationDeniedException) { }
        if (!denied || deferred.Materialized)
            failures.Add($"Deferred native coercion materialized before reserving its copy: denied={denied}, materialized={deferred.Materialized}");

        long reservation = 0;
        Action<long> recordReservation = bytes => reservation = bytes;
        natives = Activator.CreateInstance(nativesType, flags, null, new object[] { engine, recordReservation }, null);
        var probe = new KeySnapshotProbe(engine, () => reservation);
        var jsonType = nativesType.GetNestedType("BoundedJson", System.Reflection.BindingFlags.NonPublic);
        object json = Activator.CreateInstance(jsonType, flags, null, new object[] { natives, new Jint.Native.JsValue[] { probe } }, null);
        try { jsonType.GetMethod("Serialize", flags).Invoke(json, null); }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is ReservationDeniedException) { }
        if (!probe.ReservedBeforeSnapshot)
            failures.Add("JSON key snapshot was requested before reserving its list/sort storage.");
        bool compilationDenied = false;
        Action<long> denyCompilation = bytes =>
        {
            if (bytes < 65536) return;
            compilationDenied = true;
            throw new ReservationDeniedException();
        };
        natives = Activator.CreateInstance(nativesType, flags, null, new object[] { engine, denyCompilation }, null);
        try
        {
            nativesType.GetMethod("NormalizeRegexConstructorArgs", flags).Invoke(natives, new object[]
            {
                Jint.Native.JsValue.Undefined,
                new Jint.Native.JsValue[] { Jint.Native.JsString.Create("x"), Jint.Native.JsValue.Undefined, Jint.Native.JsBoolean.False }
            });
        }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is ReservationDeniedException) { }
        if (!compilationDenied) failures.Add("Explicit RegExp compilation did not reserve before entering the native constructor.");
        if (failures.Count != 0) throw new InvalidOperationException(string.Join("; ", failures));
        Console.WriteLine("Native preallocation ordering: 3 passed");
    }

    private sealed class ReservationDeniedException : Exception;

    private sealed class DeferredStringProbe() : Jint.Native.JsString("")
    {
        internal bool Materialized;
        public override int Length => 4096;
        public override string ToString()
        {
            Materialized = true;
            return new string('x', Length);
        }
    }

    private sealed class KeySnapshotProbe : Jint.Native.Object.ObjectInstance
    {
        private readonly Func<long> _reservation;
        internal bool ReservedBeforeSnapshot;
        internal KeySnapshotProbe(Jint.Engine engine, Func<long> reservation) : base(engine)
        {
            _reservation = reservation;
            for (int i = 0; i < 128; i++) CreateDataProperty(Jint.Native.JsString.Create("k" + i), Jint.Native.JsNumber.Create(i));
        }
        public override List<Jint.Native.JsValue> GetOwnPropertyKeys(Jint.Runtime.Types types)
        {
            ReservedBeforeSnapshot = _reservation() >= 128 * 64 + 8192;
            if (!ReservedBeforeSnapshot) throw new ReservationDeniedException();
            return base.GetOwnPropertyKeys(types);
        }
    }

    private static void CheckImplicitRegexConstruction()
    {
        var failures = new List<string>();
        // An invalid tiny pattern must fail in our preflight, not Jint's parser.
        // This distinguishes pre-construction validation from a later symbol guard.
        foreach (string method in new[] { "match", "search", "matchAll" })
        {
            var runtime = new ScriptTagRuntime("'x'." + method + "('(')");
            bool accepted = runtime.TryEvaluate(null, out _, out var error);
            if (accepted || error?.Contains("outside the bounded subset", StringComparison.Ordinal) != true)
                failures.Add(method + " reached native construction: " + error);
        }
        var named = new ScriptTagRuntime("'x'.replace(/(?<a>x)/,'$<a>')");
        if (!named.TryEvaluate(null, out var value, out var diagnostic) || !Equals(value, "x"))
            failures.Add("Single-letter capture rejected: " + diagnostic);
        if (failures.Count != 0) throw new InvalidOperationException(string.Join("; ", failures));
        Console.WriteLine("Implicit regex construction/capture boundaries: 4 passed");
    }

    private static void CheckRegexDispatchCompatibility()
    {
        var cases = new[]
        {
            "'x'.match(/x/)[0]",
            "'x'.match('x')[0]",
            "'x'.search('x')",
            "Array.from('xx'.matchAll('x')).length",
            "'null'.match(null)[0]",
            "'x'.match()[0]",
            "'null'.search(null)",
            "'x'.search()",
            "Array.from('x'.matchAll()).length",
            "Array.from('null'.matchAll(null)).length",
            "let p={toString(){return 'x';}}; 'x'.match(p)[0]",
            "let p={toString(){return 'x';}}; 'x'.search(p)",
            "let p={toString(){return 'x';}}; Array.from('xx'.matchAll(p)).length",
            "RegExp=()=>{throw 1;}; 'x'.match('x')[0]",
            "RegExp=()=>{throw 1;}; 'x'.search('x')",
            "RegExp=()=>{throw 1;}; Array.from('xx'.matchAll('x')).length",
            "try {'x'.matchAll(/x/); 'bad'} catch(e){e instanceof TypeError}",
            "let n=0;let p={get [Symbol.match](){n++;return s=>s==='x'?'ok':'bad';}};'x'.match(p)+n",
            "let n=0;let p={get [Symbol.search](){n++;return s=>s==='x'?4:5;},get [Symbol.match](){throw 1;}};'x'.search(p)+n",
            "let n=0;let p={get [Symbol.matchAll](){n++;return s=>s==='x'?'ok':'bad';}};'x'.matchAll(p)+n",
            "let log='';let p={get [Symbol.search](){log+='h';return undefined;},get [Symbol.match](){throw 1;},toString(){log+='p';return 'x';}};let s={toString(){log+='s';return 'x';}};String.prototype.search.call(s,p)+':'+log",
            "let log='';let p={get [Symbol.match](){log+='h';return undefined;},toString(){log+='p';return 'x';}};let s={toString(){log+='s';return 'x';}};String.prototype.match.call(s,p)[0]+':'+log",
            "let log='';let p={get [Symbol.match](){log+='m';return false;},get [Symbol.matchAll](){log+='h';return undefined;},toString(){log+='p';return 'x';}};let s={toString(){log+='s';return 'x';}};Array.from(String.prototype.matchAll.call(s,p)).length+':'+log",
            "let n=0;let p={get [Symbol.match](){return true;},get flags(){n++;return 'g';},[Symbol.matchAll](){return 'ok';}};'x'.matchAll(p)+n",
            "let r=/x/g;r[Symbol.matchAll]=undefined;Array.from('xx'.matchAll(r)).length",
            "let r=/x/;r[Symbol.match]=undefined;r.toString=()=> 'x';'x'.match(r)[0]",
            "let r=/x/;r[Symbol.search]=undefined;r.toString=()=> 'x';'x'.search(r)",
            "let p={get [Symbol.match](){throw 1;}};try{String.prototype.match.call(null,p);'bad'}catch(e){e instanceof TypeError}",
            "typeof String.prototype[Symbol.match]+':'+typeof String.prototype[Symbol.search]+':'+typeof String.prototype[Symbol.matchAll]",
            "'x'.replace(/(?<ab>x)/,'$<ab>')",
            "let r=/x/g;r.lastIndex=1;RegExp(r)===r",
            "let r=/x/g;r.lastIndex=1;RegExp(r).exec('xx').index",
            "let r=/x/g;r.lastIndex=1;new RegExp(r)===r",
            "let n=0,r=/x/;Object.defineProperty(r,Symbol.match,{get(){n++;return true;}});new RegExp(r);n",
            "let n=0,r=/x/;Object.defineProperty(r,Symbol.match,{get(){n++;return false;}});new RegExp(r);n",
            "let r=/x/g;r.lastIndex=1;new RegExp(r).exec('xx').index",
            "let r=/x/g;r.lastIndex=1;RegExp(r,'g').exec('xx').index",
            "let r=/x/g;r.constructor=null;r.lastIndex=1;RegExp(r).exec('xx').index",
            "let r=/x/;r[Symbol.match]=false;new RegExp(r).exec('x')[0]",
            "let n=0,r=/x/;Object.defineProperty(r,Symbol.match,{get(){n++;throw 7;}});try{new RegExp(r);}catch(e){n+':'+e}",
            "let n=0,r=/x/;Object.defineProperty(r,'constructor',{get(){n++;return RegExp;}});RegExp(r);n",
            "let n=0,r=/x/;Object.defineProperty(r,'constructor',{get(){n++;throw 1;}});new RegExp(r);n",
            "let n=0;new RegExp({toString(){n++;return 'x';}}).exec('x')[0]+n",
            "let log='';let p={get [Symbol.match](){log+='m';return true;},get source(){log+='s';return {toString(){log+='p';return 'x';}};},get flags(){log+='f';return {toString(){log+='g';return '';}};}};new RegExp(p);log",
            "let r=/x/;Boolean=()=>false;Symbol={};RegExp(r)===r"
        };
        var failures = new List<string>();
        foreach (string source in cases)
        {
            using var native = new Jint.Engine();
            var nativeValue = native.Evaluate(source);
            object expected = nativeValue.IsNumber() ? nativeValue.AsNumber() : nativeValue.ToObject();
            var runtime = new ScriptTagRuntime(source);
            if (!runtime.TryEvaluate(null, out var actual, out var error) || !Equals(expected, actual))
                failures.Add($"{source}: expected={expected}, actual={actual}, error={error}");
        }
        if (failures.Count != 0) throw new InvalidOperationException(string.Join("; ", failures));
        Console.WriteLine($"Regex dispatch compatibility: {cases.Length} passed");
    }

    private static void CheckJsonEnumerationReservation()
    {
        using var engine = new Jint.Engine();
        var instanceFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var nativesType = typeof(ScriptTagRuntime).GetNestedType("NativeOperations", System.Reflection.BindingFlags.NonPublic);
        var jsonType = nativesType.GetNestedType("BoundedJson", System.Reflection.BindingFlags.NonPublic);
        var properties = new List<string>();
        for (int i = 0; i < 64; i++) properties.Add("p" + i + ":0");
        var shape = engine.Evaluate("({" + string.Join(",", properties) + "})").AsObject();
        var shapeInfo = typeof(Jint.Native.JsObject).GetProperty("ShapeOf", instanceFlags);
        if (shapeInfo.GetValue(shape) == null) throw new InvalidOperationException("JSON test must exercise real Jint shape storage.");
        var shapeLimit = shapeInfo.PropertyType.GetField("MaxShapeProperties", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        if (!Equals(shapeLimit?.GetRawConstantValue(), 64)) throw new InvalidOperationException("Jint shape bound changed; revisit JSON iterator reservations.");
        bool denied = false;
        long firstReservation = 0;
        Action<long> denyEnumeration = bytes =>
        {
            if (bytes == 0) return;
            firstReservation = bytes;
            denied = true;
            throw new ReservationDeniedException();
        };
        object natives = Activator.CreateInstance(nativesType, instanceFlags, null, new object[] { engine, denyEnumeration }, null);
        object json = Activator.CreateInstance(jsonType, instanceFlags, null, new object[] { natives, new Jint.Native.JsValue[] { shape } }, null);
        try { jsonType.GetMethod("Serialize", instanceFlags).Invoke(json, null); }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is ReservationDeniedException) { }
        if (!denied || firstReservation < 8192) throw new InvalidOperationException("JSON shape enumeration started without its initial buffer reservation.");
        long available = 0;
        Action<long> recordBeforeEnumeration = bytes => available = bytes;
        bool Consume(long bytes)
        {
            bool enough = available >= bytes;
            available = 0;
            return enough;
        }
        natives = Activator.CreateInstance(nativesType, instanceFlags, null, new object[] { engine, recordBeforeEnumeration }, null);
        var probe = new KeyEnumerationProbe(engine, Consume);
        json = Activator.CreateInstance(jsonType, instanceFlags, null, new object[] { natives, new Jint.Native.JsValue[] { probe } }, null);
        try { jsonType.GetMethod("Serialize", instanceFlags).Invoke(json, null); }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is ReservationDeniedException) { }
        if (!probe.Started || probe.Moves != 4) throw new InvalidOperationException("JSON did not reserve separately before enumeration and each MoveNext.");
        Console.WriteLine("JSON enumeration preallocation: 2 passed");
    }

    private sealed class KeyEnumerationProbe : Jint.Native.Object.ObjectInstance
    {
        internal bool Started;
        internal int Moves;
        private readonly Func<long, bool> _consume;
        internal KeyEnumerationProbe(Jint.Engine engine, Func<long, bool> consume) : base(engine)
        {
            _consume = consume;
            for (int i = 0; i < 3; i++) CreateDataProperty(Jint.Native.JsString.Create("p" + i), Jint.Native.JsNumber.Create(i));
        }
        public override IEnumerable<KeyValuePair<Jint.Native.JsValue, Jint.Runtime.Descriptors.PropertyDescriptor>> GetOwnProperties()
        {
            if (!_consume(8192)) throw new ReservationDeniedException();
            Started = true;
            return CheckedProperties();
        }
        private IEnumerable<KeyValuePair<Jint.Native.JsValue, Jint.Runtime.Descriptors.PropertyDescriptor>> CheckedProperties()
        {
            using var properties = base.GetOwnProperties().GetEnumerator();
            while (true)
            {
                if (!_consume(1024)) throw new ReservationDeniedException();
                Moves++;
                if (!properties.MoveNext()) yield break;
                yield return properties.Current;
            }
        }
    }

    private static void CheckRegexFirstGrowth()
    {
        string pattern = "/" + new string('(', 16) + "x" + new string(')', 16) + "+/g";
        var warm = new ScriptTagRuntime("let input='x',r=/x/g;input.replace(r,'y').length");
        for (int i = 0; i < 3; i++)
            if (!warm.TryEvaluate(null, out var value, out var error) || !Equals(value, 1.0))
                throw new InvalidOperationException("Small regex warm-up failed: " + error);

        var large = new ScriptTagRuntime("let input='x'.repeat(8192),r=" + pattern +
            ";tag('before');input.replace(r,'y').length");
        long mark = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        bool accepted = large.TryEvaluate(_ =>
        {
            mark = GC.GetAllocatedBytesForCurrentThread();
            return null;
        }, out _, out var diagnostic);
        long after = GC.GetAllocatedBytesForCurrentThread();
        long allocated = after - before;
        long nativeAllocated = after - mark;
        Console.WriteLine($"Regex first growth: rejectedBeforeExecution={mark == 0}, accepted={accepted}, allocated={allocated}, afterMark={(mark == 0 ? "n/a" : nativeAllocated.ToString())}, error={diagnostic}");
        bool rejectedBeforeExecution = mark == 0 && diagnostic?.Contains("outside the bounded subset", StringComparison.Ordinal) == true;
        if (accepted || allocated > 1024 * 1024 || (mark != 0 && nativeAllocated > 1024 * 1024)
            || string.IsNullOrEmpty(diagnostic) || (mark == 0 && !rejectedBeforeExecution))
            throw new InvalidOperationException($"First regex buffer growth must reject before exceeding 1 MiB; accepted={accepted}, allocated={allocated}, afterMark={nativeAllocated}, error={diagnostic}");
    }

    private static void CheckRegexMatchArrayAllocation()
    {
        var warm = new ScriptTagRuntime("Array.from('xxx'.matchAll(/(?:)/g)).length");
        if (!warm.TryEvaluate(null, out _, out var error))
            throw new InvalidOperationException("Regex matchAll warm-up failed: " + error);

        var runtime = new ScriptTagRuntime("Array.from('x'.repeat(127).matchAll(/(?:)/g)).length");
        long before = GC.GetAllocatedBytesForCurrentThread();
        bool accepted = runtime.TryEvaluate(null, out var value, out error);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"Regex max matchAll: accepted={accepted}, count={value}, allocated={allocated}, error={error}");
        if (!accepted || !Equals(value, 128.0) || allocated > 1024 * 1024)
            throw new InvalidOperationException($"Bounded matchAll must stay within 1 MiB; accepted={accepted}, count={value}, allocated={allocated}, error={error}");

        var small = new ScriptTagRuntime("let input='aaa';input.replace(/(?<chunk>a*)a*/g,'x').length");
        if (!small.TryEvaluate(null, out _, out error))
            throw new InvalidOperationException("Two-quantifier regex warm-up failed: " + error);
        var limit = new ScriptTagRuntime("let input='a'.repeat(127);input.replace(/(?<chunk>a*)a*/g,'x').length");
        before = GC.GetAllocatedBytesForCurrentThread();
        accepted = limit.TryEvaluate(null, out value, out error);
        allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"Regex max safe pattern: accepted={accepted}, length={value}, allocated={allocated}, error={error}");
        if (!accepted || !Equals(value, 2.0) || allocated > 1024 * 1024)
            throw new InvalidOperationException($"Maximum safe regex must stay within 1 MiB; accepted={accepted}, length={value}, allocated={allocated}, error={error}");
    }

    private static void CheckExpandingNativeAllocations()
    {
        // Scalar results deliberately bypass the final-output length check. Measure after
        // warm-up so these regressions test intermediate native allocations, not JIT costs.
        var cases = new (string Name, string Source)[]
        {
            ("regex replace", "'x'.repeat(127).replace(/x/g,()=> 'y'.repeat(4096)).length"),
            ("string replaceAll", "'x'.repeat(4096).replaceAll('x','y'.repeat(4096)).length"),
            ("direct Symbol.replace", "RegExp.prototype[Symbol.replace].call(/x/g,'x'.repeat(127),'y'.repeat(4096)).length"),
            ("replacement tokens", "'x'.repeat(127).replace(/x/g,'$&'.repeat(512)).length"),
            ("padStart", "'x'.padStart(4194304,'y').length"),
            ("padEnd", "'x'.padEnd(4194304,'y').length"),
            ("JSON.stringify", "JSON.stringify(Array(1024).fill('x'.repeat(4096))).length"),
            ("JSON escaping", "JSON.stringify(Array(256).fill('\\u0000'.repeat(4096))).length"),
            ("String.raw", "String.raw({raw:Array(1024).fill('x'.repeat(4096))}).length"),
            ("string concat", "'x'.concat(...Array(1024).fill('y'.repeat(4096))).length"),
            ("array toLocaleString", "Array(1024).fill('x'.repeat(4096)).toLocaleString().length"),
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            var runtime = new ScriptTagRuntime(test.Source);
            runtime.TryEvaluate(null, out _, out _);
            long before = GC.GetAllocatedBytesForCurrentThread();
            bool accepted = runtime.TryEvaluate(null, out _, out string error);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Console.WriteLine($"Native expansion {test.Name}: accepted={accepted}, allocated={allocated}, error={error}");
            if (accepted || allocated > 1024 * 1024 || string.IsNullOrEmpty(error))
                failures.Add($"{test.Name}: accepted={accepted}, allocated={allocated}, error={error}");
        }
        if (failures.Count != 0)
            throw new InvalidOperationException("Expanding natives must reject before exceeding 1 MiB: " + string.Join("; ", failures));
    }

    private static void CheckNativeCompatibility()
    {
        // Locale-table initialization is framework setup, not an expanding result.
        // Warm it outside assertions, as with the allocation measurements above.
        // The actual guarded locale call must still pass the unchanged 1 MiB budget.
        using (var native = new Jint.Engine())
        {
            native.Evaluate("Number.prototype.toLocaleString.call(1,'en-US')");
            native.Evaluate("'😀x'.replace(/(?:)/gu,'-')");
        }
        Check("'abc'.padStart(7,'xy')", "xyxyabc");
        Check("'abc'.padEnd(6)", "abc   ");
        Check("'abc'.padEnd(1,{toString(){throw 1;}})", "abc");
        Check("'abc'.padStart(1000000000,'')", "abc");
        Check("let n=0; let pad={toString(){n++;return '0';}}; 'x'.padStart(3,pad)+n", "00x1");
        Check("String.prototype.padEnd.call(12,4,'0')", "1200");
        Check("'abc'.replace('b',\"[$&][$`][$'][$$][$1]\")", "a[b][a][c][$][$1]c");
        Check("'ab12cd'.replace(/(?<digits>\\d+)/,'<$<digits>:$1:$01:$2>')", "ab<12:12:12:$2>cd");
        Check("'aba'.replaceAll('a','[$&]')", "[a]b[a]");
        Check("'ab'.replaceAll('','-')", "-a-b-");
        Check("let n=0; let r='aba'.replace(/a/g,(s,i,input)=>{n++;return i+input.length;}); r+':'+n", "3b5:2");
        Check("let n=0; let r={toString(){n++;return 'x';}}; 'aba'.replace(/a/g,r)+n", "xbx1");
        Check("'😀x'.replace(/(?:)/gu,'-')", "-😀-x-");
        Check("let r=/a/g;r.test('aba')", true);
        Check("let r=/a/g;r.exec('aba')[0]", "a");
        Check("'aba'.match(/a/g).join('|')", "a|a");
        Check("'aba'.search(/b/)", 1.0);
        Check("'a,b'.split(/,/).join('|')", "a|b");
        Check("Array.from('aba'.matchAll(/a/g)).length", 2.0);
        Check("let r=/x/;r.exec=null;r.test('x')", true);
        Check("let r=/x/;r.exec=null;'x'.match(r)[0]", "x");
        Check("RegExp.prototype[Symbol.replace].call(/a/g,'aba','x')", "xbx");
        Check("'123-aa'.replace(/(?<digits>\\d+)-a+/, '$<digits>')", "123");
        Check("new RegExp('x+').test('xxx')", true);
        Reject("new RegExp('('.repeat(16)+'x'+')'.repeat(16)+'+')");
        Reject("/x/.compile('x+')");
        Reject("'x'.repeat(128).match(/x/)");
        Check("let r=/a/g; r.lastIndex=2; let s=r[Symbol.replace]('aba','x'); s+':'+r.lastIndex", "xbx:0");
        Check("let n=0; let s={get [Symbol.replace](){n++; return (v,r)=>v+':'+r;}}; 'a'.replace(s,'b')+':'+n", "a:b:1");
        Check("try {'a'.replaceAll(/a/,'b'); 'bad'} catch(e) {e instanceof TypeError}", true);
        Check("'a'.concat(1,null,undefined)", "a1nullundefined");
        Check("String.raw({raw:['a','b','c']},1,2)", "a1b2c");
        Check("String.raw({raw:['a','b']},undefined)", "aundefinedb");
        Check("[1,null,undefined,'x'].toLocaleString('en-US')", "1,,,x");
        Check("JSON.stringify({a:1,b:undefined,c:NaN,d:Infinity,e:-0})", "{\"a\":1,\"c\":null,\"d\":null,\"e\":0}");
        Check("JSON.stringify([undefined,function(){},Symbol('x'),null])", "[null,null,null,null]");
        Check("JSON.stringify({x:1,y:2},['y','x','y'])", "{\"y\":2,\"x\":1}");
        Check("JSON.stringify(Object.create({a:1}),['a'])", "{\"a\":1}");
        Check("let n=0; let a={get x(){n++;return 3;}}; JSON.stringify([a,a])+':'+n", "[{\"x\":3},{\"x\":3}]:2");
        Check("let n=0; let a={toJSON(k){n++;return k;}}; JSON.stringify({a})+':'+n", "{\"a\":\"a\"}:1");
        Check("let n=0; let r=JSON.stringify({a:1,b:2},function(k,v){n++;return k==='a'?undefined:v;}); r+':'+n", "{\"b\":2}:3");
        Check("JSON.stringify({x:[1,2]},null,2)", "{\n  \"x\": [\n    1,\n    2\n  ]\n}");
        Check("JSON.stringify('a\\\"\\\\\\n\\u0000')", "\"a\\\"\\\\\\n\\u0000\"");
        Check("JSON.stringify('\\ud800')", "\"\\ud800\"");
        Check("JSON.stringify(new String('x'))", "\"x\"");
        Check("JSON.stringify(new Number(2))", "2");
        Check("JSON.stringify(new Boolean(false))", "false");
        Check("JSON.stringify(new Date('2020-01-01T00:00:00Z'))", "\"2020-01-01T00:00:00.000Z\"");
        Check("let a={}; a.self=a; try {JSON.stringify(a); 'bad'} catch(e){e instanceof TypeError}", true);
        Check("JSON.stringify({x:JSON.rawJSON('123')})", "{\"x\":123}");
        Check("let a={get x(){Object.defineProperty(a,'y',{enumerable:false});return 1;},y:2};JSON.stringify(a)", "{\"x\":1,\"y\":2}");
        Check("let a={get x(){delete a.y;return 1;},y:2};JSON.stringify(a)", "{\"x\":1}");
        Check("let r=/a/g; 'aa'.replace(r,()=>String(r.lastIndex))", "00");
        Check("let r=/a/y; r.lastIndex=1; 'baa'.replace(r,'x')+':'+r.lastIndex", "bxa:2");
        Check("let n=0,i=0; let r={flags:'g',exec(){if(i++===0)return {0:'a',length:1,index:1,groups:{get x(){n++;return 'X';}}};if(i===2)return {0:'a',length:1,index:0,groups:{get x(){n++;return 'Y';}}};return null;}};RegExp.prototype[Symbol.replace].call(r,'aa','$<x>')+':'+n", "aX:2");
        Console.WriteLine("Native compatibility checks: 51 passed");
    }

    private static void Check(string source, object expected)
    {
        var script = new ScriptTagRuntime(source);
        if (!script.TryEvaluate(null, out var actual, out var error) || !Equals(expected, actual))
            throw new InvalidOperationException($"JS compatibility: {source}; expected {expected}, actual {actual}, error {error}");
    }

    private static void Reject(string source)
    {
        var script = new ScriptTagRuntime(source);
        if (script.TryEvaluate(null, out _, out _))
            throw new InvalidOperationException("JS budget must reject: " + source);
    }
}
