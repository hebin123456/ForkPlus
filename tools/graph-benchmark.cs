// .NET 10 file-based app. Run from the checkout that contains this file:
// dotnet run --file tools/graph-benchmark.cs -c Release -- /path/to/checkout
// Build src/ForkPlus.Tests in Release in the target checkout first.
// Reflection lets exactly the same probe drive the unmodified 5.10 assembly.
#:property NuGetAudit=false
#:property PublishAot=false

using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;

var folder = Path.GetFullPath(Path.Combine(args.Single(), "src/ForkPlus.Tests/bin/Release/net10.0"));
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
	var file = Path.Combine(folder, name.Name + ".dll");
	return File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
};
const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
var app = Assembly.LoadFrom(Path.Combine(folder, "ForkPlus.dll"));
var tests = Assembly.LoadFrom(Path.Combine(folder, "ForkPlus.Tests.dll"));
var fixture = tests.GetType("ForkPlus.Tests.RevisionListLoadPerfTests", true)!;
var create = fixture.GetMethod("CreateLinearSource", flags)!;
var source = app.GetType("ForkPlus.UI.RevisionsDataSource", true)!;
var read = source.GetMethod("GetDecoratedRevisionAtRow", flags)!;
var extend = source.GetMethod("Extend", flags)!;
var rows = source.GetField("_decoratedRevisions", flags)!;
object History(int count) => create.Invoke(null, [count])!;
var storage = source.GetProperty("RevisionStorage", flags)!.GetValue(History(30000));
Console.WriteLine($"{app.GetName().Version} / .NET {Environment.Version} / {System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier}");
Measure("append 20k to 30k", history => extend.Invoke(history, [storage, null]));
Measure("jump to row 18001", history => read.Invoke(history, [18001]));

void Measure(string label, Action<object> action)
{
	const int samples = 20;
	var times = new double[samples];
	var allocations = new double[samples];
	var counts = new int[samples];
	for (int i = -3; i < samples; i++)
	{
		var history = History(20000);
		read.Invoke(history, [0]);
		var before = GC.GetAllocatedBytesForCurrentThread();
		var start = Stopwatch.GetTimestamp();
		action(history);
		var elapsed = Stopwatch.GetElapsedTime(start);
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		if (i < 0) continue;
		times[i] = elapsed.TotalMilliseconds;
		allocations[i] = allocated / 1048576d;
		// A sparse list's length counts holes. Count only constructed objects.
		counts[i] = ((IList)rows.GetValue(history)!).Cast<object?>().Count(row => row != null);
	}
	Array.Sort(times);
	Array.Sort(allocations);
	Console.WriteLine(FormattableString.Invariant(
		$"{label} | P50 {times[9]:F3} ms | P95 {times[18]:F3} ms | P50 allocation {allocations[9]:F3} MiB | rows {counts.Min()}..{counts.Max()}"));
}
