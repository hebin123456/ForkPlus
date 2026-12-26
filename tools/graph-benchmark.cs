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
var getStorage = source.GetProperty("RevisionStorage", flags)!;
// The fixture's sequential IDs have identical first words. Distribute them
// before reading any rows, otherwise every Sha.GetHashCode() is identical.
var shaType = app.GetType("ForkPlus.Git.Sha", true)!;
var ids = Array.CreateInstance(shaType, 30000);
for (uint i = 0; i < ids.Length; i++)
	ids.SetValue(Activator.CreateInstance(shaType, unchecked((i + 1) * 2654435761u), 0u, 0u, 0u, i), (int)i);
object History(int count, int offset = 0)
{
	var history = create.Invoke(null, [count])!;
	var raw = getStorage.GetValue(history)!;
	var shas = (Array)raw.GetType().GetProperty("Shas", flags)!.GetValue(raw)!;
	var parents = (Array)raw.GetType().GetProperty("Parents", flags)!.GetValue(raw)!;
	Array.Copy(ids, offset, shas, 0, count);
	Array.Copy(ids, offset + 1, parents, 0, count - 1);
	return history;
}
var storage = getStorage.GetValue(History(30000))!;
var page = getStorage.GetValue(History(10000, 20000))!;
var combine = storage.GetType().GetMethod("Extend", flags)!;
Console.WriteLine($"{app.GetName().Version} / .NET {Environment.Version} / {System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier}");
Measure("storage 20k + 10k", history => combine.Invoke(getStorage.GetValue(history), [page]));
Measure("append 20k to 30k", history => extend.Invoke(history, [storage, null]));
Measure("jump to row 18001", history => read.Invoke(history, [18001]));

// Keep older checkouts without the ordinal API usable as baselines.
if (source.GetMethod("GetContextSearchMatchOrdinal", flags) is { } ordinal)
{
	var setSearch = source.GetMethod("SetContextSearch", flags)!;
	var sha = source.GetMethod("ShaAtRow", flags)!;
	var matches = Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(sha.ReturnType))!;
	var add = matches.GetType().GetMethod("Add", flags)!;
	var sample = History(20000);
	for (int i = 99; i < 20000; i += 100)
		add.Invoke(matches, [sha.Invoke(sample, [i])]);
	var search = Activator.CreateInstance(app.GetType("ForkPlus.UI.RevisionContextSearch", true)!, "find", matches);
	Measure("search + 100 ordinals", history =>
	{
		setSearch.Invoke(history, [search]);
		for (int i = 0; i < 100; i++)
			if ((int?)ordinal.Invoke(history, [10099 + i * 100]) != 101 + i)
				throw new InvalidOperationException("Unexpected match ordinal");
	});
}

void Measure(string label, Action<object> action)
{
	const int samples = 100;
	var times = new double[samples];
	var allocations = new double[samples];
	var counts = new int[samples];
	for (int i = -5; i < samples; i++)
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
		$"{label} | P50 {times[samples / 2 - 1]:F4} ms | P95 {times[samples * 95 / 100 - 1]:F4} ms | P50 allocation {allocations[samples / 2 - 1]:F5} MiB | rows {counts.Min()}..{counts.Max()}"));
}
