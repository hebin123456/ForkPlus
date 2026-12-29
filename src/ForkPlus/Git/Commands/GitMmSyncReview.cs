using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	// These are observations of local worktrees, not per-project CLI results.
	internal record SyncSnapshot(WorkspaceStatus Status, bool Hidden, string Operation)
	{
		internal string Path => Status.Entry.Path;
		internal string Head => Status.Commit is { Length: 40 or 64 } ? Status.Commit : null;
		internal bool Unavailable => !Status.CanOpen || Status.IsGitMmRoot;
		internal bool InProgress => Status.Conflicts > 0 || Operation != null;
		internal bool Attention => Unavailable || InProgress || Status.Changed > 0;
	}

	internal record SyncChange(SyncSnapshot Before, SyncSnapshot After)
	{
		internal SyncSnapshot Current => After ?? Before;
		internal bool Unknown => Before?.Unavailable == true || After?.Unavailable == true ||
			(Before != null && After != null && (Before.Head == null || After.Head == null));
		internal bool Moved => Before?.Head != null && After?.Head != null && Before.Head != After.Head;
		// A network-only sync can update the upstream relationship without moving HEAD.
		internal bool TrackingChanged => Before is { Unavailable: false } && After is { Unavailable: false } &&
			(Before.Status.Upstream != After.Status.Upstream || Before.Status.HasTrackingCounts != After.Status.HasTrackingCounts ||
			 Before.Status.Ahead != After.Status.Ahead || Before.Status.Behind != After.Status.Behind);
		internal bool StateChanged => Before != null && After != null &&
			(TrackingChanged || Before.Status.Branch != After.Status.Branch || Before.Operation != After.Operation ||
			 Before.Status.Staged != After.Status.Staged || Before.Status.Unstaged != After.Status.Unstaged ||
			 Before.Status.Untracked != After.Status.Untracked || Before.Status.Conflicts != After.Status.Conflicts ||
			 Before.Status.Changed != After.Status.Changed || Before.Unavailable != After.Unavailable ||
			 Before.Status.ChangeSignature != After.Status.ChangeSignature);
		internal bool NeedsInspection => After == null || Current.Unavailable || Current.InProgress || Unknown;
		internal bool Changed => Moved || Before == null || After == null || StateChanged;
	}

	internal record SyncComparison(bool FastForward, string[] Commits, ChangedFile[] Files, int FileCount);

	internal static class GitMmSyncReview
	{
		internal static bool IsSync(string[] args) => args.FirstOrDefault() is "sync" or "pull" or "update";
		internal static bool IsForced(string[] args) => args.Any(x => x.StartsWith("--force", StringComparison.Ordinal));
		internal static bool InvalidMode(string[] args) =>
			args.Any(x => x is "-l" or "--local-only") && args.Any(x => x is "-n" or "--network-only");

		// A report observes local state. A non-zero exit code does not identify which
		// project failed. Scope a new command only to an explicitly selected project.
		internal static string[] SelectedSync(string root, string[] previous, SyncChange row)
		{
			if (row?.After is not { Unavailable: false, InProgress: false } current ||
				!IsSync(previous) || InvalidMode(previous) || !InsideWorkspace(root, current.Path)) return null;
			// A change request or a custom manifest cannot be reduced to one path.
			if (previous.Any(x => x == "-s" || x == "-c" || x.StartsWith("--change-id", StringComparison.Ordinal)
				|| x.StartsWith("--manifest-", StringComparison.Ordinal))) return null;
			var command = new List<string> { "sync" };
			if (previous.Any(x => x is "-l" or "--local-only")) command.Add("-l");
			if (previous.Any(x => x is "-n" or "--network-only")) command.Add("-n");
			// Never carry over force, detach, hooks or workspace-wide options. An absolute
			// path also avoids accidentally reusing the selection in another workspace.
			command.AddRange(new[] { "--grep-mode", "path", "--", current.Path });
			return command.ToArray();
		}

		internal static string SelectedPath(string[] args) => args is
			["sync", "--grep-mode", "path", "--", _] or
			["sync", "-n" or "-l", "--grep-mode", "path", "--", _] ? args[^1] : null;

		internal static bool InsideWorkspace(string root, string path)
		{
			if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(root) ||
				!Path.IsPathFullyQualified(path) || path.IndexOfAny(['\0', '\r', '\n']) >= 0) return false;
			string relative = Path.GetRelativePath(root, path);
			return relative != "." && relative != ".." && !Path.IsPathRooted(relative) &&
				!relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
		}

		internal static async Task<SyncSnapshot[]> CaptureAsync(string root, IEnumerable<string> paths,
			HashSet<string> hidden, CancellationToken token)
		{
			var results = new ConcurrentBag<SyncSnapshot>();
			var options = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token };
			await Parallel.ForEachAsync(paths.Distinct(WorkspaceScanner.PathComparer), options, async (path, ct) =>
			{
				var entry = new WorkspaceEntry(path, Path.GetRelativePath(root, path));
				// Never share an in-flight read started before the command boundary.
				var status = await WorkspaceScanner.ReadStatusAsync(entry, ct, trackChanges: true);
				string operation = null;
				if (status.CanOpen)
				{
					var directories = new ReadGitDirectoryGitCommand().Execute(path);
					if (directories.Succeeded)
					{
						string git = directories.Result.worktreeGitDir ?? directories.Result.commonGitDir;
						if (Directory.Exists(Path.Combine(git, "rebase-merge")) ||
							Directory.Exists(Path.Combine(git, "rebase-apply"))) operation = "rebase / am";
						else if (File.Exists(Path.Combine(git, "MERGE_HEAD"))) operation = "merge";
						else if (File.Exists(Path.Combine(git, "CHERRY_PICK_HEAD"))) operation = "cherry-pick";
						else if (File.Exists(Path.Combine(git, "REVERT_HEAD"))) operation = "revert";
						else if (Directory.Exists(Path.Combine(git, "sequencer"))) operation = "sequencer";
					}
					else status = new WorkspaceStatus(entry, "Repository unavailable");
				}
				results.Add(new SyncSnapshot(status, hidden.Contains(entry.Path), operation));
			});
			return results.OrderByDescending(x => x.InProgress).ThenByDescending(x => x.Attention)
				.ThenBy(x => x.Path, WorkspaceScanner.PathComparer).ToArray();
		}

		internal static SyncChange[] Changes(SyncSnapshot[] before, SyncSnapshot[] after)
		{
			var comparer = WorkspaceScanner.PathComparer;
			var old = before.ToDictionary(x => x.Path, comparer);
			var current = after.ToDictionary(x => x.Path, comparer);
			return old.Keys.Union(current.Keys, comparer)
				.Select(p => new SyncChange(old.GetValueOrDefault(p), current.GetValueOrDefault(p)))
				.OrderByDescending(x => x.Changed).ThenByDescending(x => x.Unknown || x.Current.Attention).ToArray();
		}

		internal static async Task<SyncComparison> CompareAsync(SyncChange change, CancellationToken token)
		{
			if (!change.Moved) return null;
			string path = change.Current.Path, from = change.Before.Head, to = change.After.Head;
			int exit = await WorkspaceScanner.ReadAsync(path, new GitCommand("merge-base", "--is-ancestor", from, to), _ => { }, token);
			if (exit is not (0 or 1)) return null;
			var commits = new List<string>();
			if (exit == 0 && await WorkspaceScanner.ReadAsync(path,
				new GitCommand("log", "--no-show-signature", "--format=%h %s", "-z", "-50", from + ".." + to, "--"),
				field => commits.Add(field.ToString()), token) != 0) return null;
			var files = new List<ChangedFile>();
			int count = 0;
			StatusType? code = null;
			string oldPath = null;
			// Match the revision viewer's destination paths. Bound expensive inexact
			// rename detection and retain only the first 200 files in this preview.
			if (await WorkspaceScanner.ReadAsync(path,
				new GitCommand("diff", "--no-ext-diff", "--no-textconv", "--name-status", "--find-renames", "-l200", "-z", from, to, "--"),
				Accept, token) != 0 || code != null) return null;
			return new SyncComparison(exit == 0, commits.ToArray(), files.ToArray(), count);

			void Accept(ReadOnlySpan<char> field)
			{
				if (code == null) code = StatusTypeHelper.Parse(field[0]);
				else if ((code is StatusType.Renamed or StatusType.Copied) && oldPath == null)
					oldPath = count < 200 ? field.ToString() : "";
				else
				{
					if (++count <= 200) files.Add(new ChangedFile(field.ToString(), code.Value, oldPath: oldPath));
					oldPath = null;
					code = null;
				}
			}
		}
	}
}
