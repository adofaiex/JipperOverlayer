using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using JipperOverlayer.Overlayer.Scripting;

internal static class PatchScriptBudgetChecks
{
    internal static void Run()
    {
        var controls = new BudgetControls();
        PatchInvocation Invocation() => new(new[] { typeof(int) }, typeof(int), new object[] { 2 }, 4, true, false, controls, new HashSet<string>());
        var script = new PatchScript("control('value');", true);
        script.Execute(Invocation());
        controls.OnRead = () => Thread.Sleep(100);
        Reject(() => script.Execute(Invocation()), allocation: false);

        controls.OnRead = () => Thread.Sleep(350);
        Reject(() => new PatchScript("control('value');", true).Execute(Invocation()), allocation: false);
        controls.OnRead = () => GC.KeepAlive(new byte[1024 * 1024 + 128]);
        Reject(() => new PatchScript("control('value');", true).Execute(Invocation()), allocation: true);

        controls.OnRead = null;
        script.Execute(Invocation());
        Console.WriteLine("Patch script execution budgets: 5 passed (cold/warm time rejection, allocation rejection, normal controls).");
    }

    private static void Reject(Action run, bool allocation)
    {
        try { run(); }
        catch (PatchScriptException e) when (e.Message == (allocation ? "Script exceeded its allocation budget." : "Script exceeded its time budget.")) { return; }
        catch (TimeoutException) when (!allocation) { return; }
        throw new InvalidOperationException("Patch script must reject execution that exceeds its " + (allocation ? "allocation" : "time") + " budget.");
    }

    // The production invocation reads controls through this interface. Work performed by a
    // script API must remain inside the budget even though API registration is outside it.
    private sealed class BudgetControls : IReadOnlyDictionary<string, object>
    {
        internal Action OnRead;
        public object this[string key] => 3;
        public IEnumerable<string> Keys => new[] { "value" };
        public IEnumerable<object> Values => new object[] { 3 };
        public int Count => 1;
        public bool ContainsKey(string key) => key == "value";
        public bool TryGetValue(string key, out object value)
        {
            OnRead?.Invoke();
            value = 3;
            return key == "value";
        }
        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() => new Dictionary<string, object> { ["value"] = 3 }.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
