using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using ForkPlus.Git.Commands;
using ForkPlus.UI.UserControls;

namespace ForkPlus.UI.Commands
{
	public class RescanUserRepositoriesCommand
	{
		public void Execute(RepositoryManagerUserControl repositoryManagerUserControl)
		{
			var result = ScanSources(false);
			global::Avalonia.Threading.Dispatcher.UIThread.Post(delegate
			{
				ForkPlus.RepositoryManager.Instance.AddRepositories(result);
				ForkPlus.RepositoryManager.Instance.Save();
				repositoryManagerUserControl.Refresh();
			});
		}

		public void Execute(bool reset)
		{
			var result = ScanSources(reset);
			global::Avalonia.Threading.Dispatcher.UIThread.Post(delegate
			{
				if (reset)
				{
					ForkPlus.RepositoryManager.Instance.RemoveAll();
				}
				ForkPlus.RepositoryManager.Instance.AddRepositories(result);
				ForkPlus.RepositoryManager.Instance.Save();
			});
		}

		private static List<string> ScanSources(bool reset)
		{
			var manager = ForkPlus.RepositoryManager.Instance;
			string[] ignore = reset ? null : manager.Ignore;
			var result = new List<string>(128);
			foreach (var path in manager.SourceDirs)
			{
				var scan = ScanFolder(path, CancellationToken.None, manager.ScanDepth, ignore);
				result.AddRange(scan.Repositories.Select(item => item.Path));
				if (scan.Skipped > 0) Log.Warn($"Skipped {scan.Skipped} folders scanning {path}");
			}
			return result;
		}

		// An explicit folder scan is independent of saved source folders, depth
		// and ignore lists. Inspect markers locally, without spawning Git per folder.
		internal static (List<(string Path, string Kind)> Repositories, int Skipped) ScanFolder(
			string root, CancellationToken token, int? sourceDepth = null, string[] ignore = null)
		{
			var results = new List<(string Path, string Kind)>();
			int skipped = 0;
			var pending = new Stack<(string Path, int Depth)>();
			if (string.IsNullOrWhiteSpace(root)) return (results, skipped);
			root = Path.TrimEndingDirectorySeparator(root);
			pending.Push((root, 0));
			var ignored = ignore?.Where(x => !string.IsNullOrEmpty(x))
				.Select(Path.TrimEndingDirectorySeparator).ToHashSet(WorkspaceScanner.PathComparer);
			// A configured source can itself be nested inside an ignored folder.
			if (ignored?.Count > 0)
			{
				for (var ancestor = Path.GetDirectoryName(root); !string.IsNullOrEmpty(ancestor); ancestor = Path.GetDirectoryName(ancestor))
					if (ignored.Contains(ancestor)) return (results, skipped);
			}
			var validate = new ValidateRepositoryPathGitCommand();
			// Enumerate hidden folders too, but never follow junctions or symlink loops.
			var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
			while (pending.TryPop(out var entry))
			{
				var (path, depth) = entry;
				token.ThrowIfCancellationRequested();
				if (depth >= sourceDepth || ignored?.Contains(path) == true) continue;
				try
				{
					if (GitMmUserControl.IsGitMmWorkspace(path))
					{
						results.Add((path, "Git MM"));
						continue;
					}
					string metadata = Path.Combine(path, ".git");
					if (Path.Exists(metadata) && (File.GetAttributes(metadata) & FileAttributes.ReparsePoint) == 0
						&& (Directory.Exists(metadata) || new FileInfo(metadata).Length is > 0 and <= 65536))
					{
						var state = validate.Execute(path);
						if (state != RepositoryValidState.Invalid)
						{
							results.Add((path, state == RepositoryValidState.ValidWorktree ? "Worktree" : "Git"));
							// Background scans keep their configured limit and stop at the first repository.
							if (sourceDepth.HasValue) continue;
						}
					}
					if (depth + 1 >= sourceDepth) continue;
					foreach (var child in Directory.EnumerateDirectories(path, "*", options))
					{
						token.ThrowIfCancellationRequested();
						var name = Path.GetFileName(child);
						if (name.Equals(".git", StringComparison.OrdinalIgnoreCase) || (sourceDepth.HasValue && name.StartsWith('$'))) continue;
						pending.Push((child, depth + 1));
					}
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
				{
					skipped++;
				}
			}
			token.ThrowIfCancellationRequested();
			results.Sort((a, b) => WorkspaceScanner.PathComparer.Compare(a.Path, b.Path));
			return (results, skipped);
		}
	}
}
