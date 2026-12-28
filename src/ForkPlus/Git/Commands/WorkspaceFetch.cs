using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using static ForkPlus.UI.UserControls.Preferences.PreferencesLocalization;

namespace ForkPlus.Git.Commands
{
	internal enum WorkspaceFetchState
	{
		None, Queued, Fetching, Fetched, NoRemotes, Unavailable, Authentication, Network, Rejected, Timeout, Failed, Stopped, Pulled, Current, Skipped, PullFailed
	}

	internal static class WorkspaceFetch
	{
		internal static bool CanRetry(WorkspaceFetchState state) =>
			state is WorkspaceFetchState.Authentication or WorkspaceFetchState.Network or WorkspaceFetchState.Rejected
				or WorkspaceFetchState.Timeout or WorkspaceFetchState.Failed or WorkspaceFetchState.Unavailable;

		// Only report known categories. Git diagnostics may include private URLs, credentials or server output.
		internal static WorkspaceFetchState Classify(string error)
		{
			bool Has(string text) => error.Contains(text, StringComparison.OrdinalIgnoreCase);
			if (Has("authentication failed") || Has("could not read username") || Has("permission denied (publickey")
				|| Has("terminal prompts disabled") || Has("returned error: 401") || Has("returned error: 403"))
				return WorkspaceFetchState.Authentication;
			if (Has("could not resolve") || Has("failed to connect") || Has("unable to connect") ||
				Has("connection timed out") || Has("connection refused") || Has("network is unreachable"))
				return WorkspaceFetchState.Network;
			if (Has("cannot lock ref") || Has("[rejected]") || Has("unable to update local ref"))
				return WorkspaceFetchState.Rejected;
			return WorkspaceFetchState.Failed;
		}

		internal static Task ScheduleAsync(JobQueue jobs, WorkspaceEntry[] entries,
			Action<WorkspaceEntry, WorkspaceFetchState, string> report, CancellationTokenSource work,
			IReadOnlyDictionary<string, WorkspaceOperations.PullPlan> pulls = null,
			Action<WorkspaceEntry, string, string> detail = null)
		{
			var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var targets = entries.ToArray();
			string title = FormatCurrent(pulls == null ? "Fetch selected ({0})" : "Fast-forward ({0})", targets.Length);
			string failed = Current(pulls == null ? "Fetch failed" : "Pull failed");
			jobs.Add(title, monitor =>
			{
				int count = 0, failures = 0;
				void Update(WorkspaceEntry entry, WorkspaceFetchState state, string common)
				{
					report(entry, state, common);
					if (state == WorkspaceFetchState.Fetching) return;
					if (CanRetry(state)) Interlocked.Increment(ref failures);
					int finished = Interlocked.Increment(ref count);
					monitor.Update(100.0 * finished / targets.Length, $"{finished} / {targets.Length}");
				}

				monitor.SetCancellationAction(work.Cancel);
				Exception error = null;
				try
				{
					if (monitor.IsCanceled) work.Cancel();
					RunAsync(targets, Update, work.Token, pulls, detail).GetAwaiter().GetResult();
					if (work.IsCancellationRequested) monitor.Cancel();
					else if (failures > 0) monitor.Fail($"{failed} ({failures})");
					else monitor.Success(title);
				}
				catch (OperationCanceledException) when (work.IsCancellationRequested) { monitor.Cancel(); }
				catch (Exception ex)
				{
					error = ex;
					monitor.Fail(failed);
				}
				finally
				{
					monitor.SetCancellationAction(null);
					if (error != null) done.TrySetException(error);
					else if (work.IsCancellationRequested) done.TrySetCanceled(work.Token);
					else done.TrySetResult();
				}
			}, JobFlags.Default | JobFlags.LongRunning);
			return done.Task;
		}

		internal static async Task RunAsync(IEnumerable<WorkspaceEntry> selected,
			Action<WorkspaceEntry, WorkspaceFetchState, string> report, CancellationToken token,
			IReadOnlyDictionary<string, WorkspaceOperations.PullPlan> pulls = null,
			Action<WorkspaceEntry, string, string> detail = null)
		{
			// Discover common directories off the UI thread. Only one worker can
			// write a given repository's refs, even with per-worktree remotes.
			var groups = await Task.Run(() => selected.DistinctBy(x => x.Path, WorkspaceScanner.PathComparer)
				.GroupBy(entry =>
				{
					token.ThrowIfCancellationRequested();
					return entry.IsBare || entry.IsPrunable ? null : entry.ResolveCommonDirectory();
				}, WorkspaceScanner.PathComparer).ToArray(), token);
			var options = new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = token };
			await Parallel.ForEachAsync(groups, options, async (group, ct) =>
			{
				using var gate = group.Key == null ? null : await FetchGate.EnterAsync(group.Key, ct);
				var completed = group.Count() > 1 ? new Dictionary<string, WorkspaceFetchState>(StringComparer.Ordinal) : null;
				foreach (var entry in group)
				{
					ct.ThrowIfCancellationRequested();
					if (group.Key == null || !WorkspaceScanner.PathComparer.Equals(entry.ResolveCommonDirectory(), group.Key))
					{
						report(entry, WorkspaceFetchState.Unavailable, null);
						continue;
					}
					report(entry, WorkspaceFetchState.Fetching, group.Key);
					WorkspaceFetchState result;
					try
					{
						result = pulls == null ? await FetchAsync(entry.Path, completed, ct)
							: await WorkspaceOperations.PullAsync(entry, pulls[entry.Path], ct, detail);
					}
					catch (OperationCanceledException)
					{
						result = token.IsCancellationRequested ? WorkspaceFetchState.Stopped : WorkspaceFetchState.Timeout;
					}
					catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
						or ArgumentException or System.ComponentModel.Win32Exception)
					{
						result = WorkspaceFetchState.Failed;
					}
					report(entry, result, group.Key);
				}
			});
		}

		private static async Task<WorkspaceFetchState> FetchAsync(string path,
			Dictionary<string, WorkspaceFetchState> completed, CancellationToken token)
		{
			// Linked trees can have different remote URLs or refspecs. Compare the
			// effective configuration only inside this group, never log or display it.
			// A truncated capture is not sufficient to prove two targets equivalent.
			var remotes = await GitAsync(path, completed == null ? new GitCommand("remote")
				: new GitCommand("config", "--null", "--get-regexp", "^(remote[.].+[.].+|url[.].+[.]insteadof)$"), token);
			if (completed != null && remotes.ExitCode == 1) return WorkspaceFetchState.NoRemotes;
			if (remotes.ExitCode != 0) return WorkspaceFetchState.Unavailable;
			if (string.IsNullOrWhiteSpace(remotes.Output)) return WorkspaceFetchState.NoRemotes;
			bool cacheable = completed != null && remotes.Output.Length < OutputLimit;
			if (cacheable)
			{
				cacheable = CanShareFetch(remotes.Output, out bool hasRemotes);
				if (!hasRemotes) return WorkspaceFetchState.NoRemotes;
				if (cacheable && completed.TryGetValue(remotes.Output, out var previous)) return previous;
			}

			// Do not prune stale refs, overwrite FETCH_HEAD, or reach unselected submodules.
			var command = new GitCommand(App.OverrideCredentialHelper, "fetch", "--all", "--quiet",
				"--no-prune", "--no-prune-tags", "--no-write-fetch-head", "--no-recurse-submodules", "--jobs=1");
			var fetch = await GitAsync(path, command, token);
			var result = fetch.ExitCode == 0 ? WorkspaceFetchState.Fetched : Classify(fetch.Error);
			if (cacheable) completed[remotes.Output] = result;
			return result;
		}

		// git config -z emits key LF value NUL. Identical relative URLs resolve
		// from different working directories. URL rewrites can do the same.
		private static bool CanShareFetch(string config, out bool hasRemotes)
		{
			hasRemotes = false;
			bool share = true, hasUrl = false;
			foreach (var entry in config.Split('\0', StringSplitOptions.RemoveEmptyEntries))
			{
				int separator = entry.IndexOf('\n');
				var key = separator < 0 ? entry : entry[..separator];
				if (!key.StartsWith("remote.", StringComparison.OrdinalIgnoreCase))
				{
					share = false;
					continue;
				}
				hasRemotes = true;
				if (!key.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) continue;
				hasUrl = true;
				var url = separator < 0 ? "" : entry[(separator + 1)..];
				int colon = url.IndexOf(':');
				bool scpStyle = colon > 1 && url.AsSpan(0, colon).Contains('@') && !url.AsSpan(0, colon).ContainsAny('/', '\\') &&
					colon + 1 < url.Length && url[colon + 1] != ':';
				if (!Path.IsPathFullyQualified(url) && !scpStyle && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
					&& !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
					&& !url.StartsWith("git://", StringComparison.OrdinalIgnoreCase)
					&& !url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase)
					&& !url.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
					share = false;
			}
			return share && hasUrl;
		}

		internal static async Task<(int ExitCode, string Output, string Error)> GitAsync(
			string path, GitCommand command, CancellationToken token, bool raw = false,
			int outputLimit = OutputLimit, bool localOnly = false, string input = null, bool finishWrite = false)
		{
			token.ThrowIfCancellationRequested();
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			if (!finishWrite) timeout.CancelAfter(TimeSpan.FromMinutes(2));
			var ct = timeout.Token;
			var start = default(GitRequest).Command(command).CreateGitProcessStartInfo(path);
			if (raw)
			{
				start.Arguments = string.Empty;
				foreach (string argument in command.ToArray()) start.ArgumentList.Add(argument);
			}
			if (localOnly) start.Environment["GIT_NO_LAZY_FETCH"] = "1";
			start.Environment[Consts.Env.NoPrompt] = "1";
			start.Environment["GIT_TERMINAL_PROMPT"] = "0";
			start.Environment["LC_ALL"] = "C";
			// If a subrepo disappears between commands, never fetch in its parent.
			var parent = Directory.GetParent(path);
			if (parent != null) start.Environment["GIT_CEILING_DIRECTORIES"] = parent.FullName;
			using var use = RepositoryUse.TryEnter(path) ?? throw new IOException("Repository is busy");
			using var process = Process.Start(start) ?? throw new IOException("Could not start Git");
			try
			{
				var stdout = DrainAsync(process.StandardOutput, ct, outputLimit);
				var stderr = DrainAsync(process.StandardError, ct);
				if (input != null)
					await process.StandardInput.BaseStream.WriteAsync(Encoding.UTF8.GetBytes(input), ct);
				process.StandardInput.Close();
				await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(ct)).WaitAsync(ct);
				return (process.ExitCode, await stdout, await stderr);
			}
			catch
			{
				try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
				catch (InvalidOperationException) { }
				catch (System.ComponentModel.Win32Exception) { }
				await process.WaitForExitAsync(CancellationToken.None);
				throw;
			}
		}

		private const int OutputLimit = 32768;

		private static async Task<string> DrainAsync(StreamReader stream, CancellationToken token, int limit = OutputLimit)
		{
			var buffer = new char[4096];
			var text = new StringBuilder();
			int read;
			while ((read = await stream.ReadAsync(buffer.AsMemory(), token)) > 0)
				text.Append(buffer, 0, Math.Min(read, limit - text.Length));
			return text.ToString();
		}
	}
}
