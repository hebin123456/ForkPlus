using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	internal sealed class RemoveLocalBranchGitCommand
	{
		private static GitCommandResult Changed() => GitCommandResult.Failure(new GitCommandError.GenericError(
			PreferencesLocalization.Current("Branches or worktrees changed. Refresh and review your selection.")));

		internal static GitCommandResult ValidateWorktree(GitModule module, IReadOnlyDictionary<string, string> expected, string path)
		{
			if (expected.Count != 1 || string.IsNullOrEmpty(path)) return Changed();
			return ReadTips(module, expected.Keys, expected, path, new Dictionary<string, string>(StringComparer.Ordinal));
		}

		// Re-read every selected tip together after the confirmation dialog, even with
		// Undo disabled. A linked worktree can have been created outside ForkPlus.
		private static GitCommandResult ReadTips(GitModule module, IEnumerable<string> names,
			IReadOnlyDictionary<string, string> expected, string worktreePath, Dictionary<string, string> tips)
		{
			var selected = names.ToHashSet(StringComparer.Ordinal);
			if (selected.Count == 0 || (expected != null && expected.Count != selected.Count)) return Changed();
			var query = new GitCommand("-c", "core.quotePath=false", "for-each-ref", "--format=%(refname)%00%(objectname)%00%(symref)%00%(worktreepath)");
			query.AddRange(selected.Select(name => name.EscapeQuotes().Quotify()).ToArray());
			var refs = new GitRequest(module).Command(query).Execute(silent: true);
			if (!refs.Success) return GitCommandResult.Failure(refs.ToGitCommandError());
			foreach (var line in refs.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				var fields = line.TrimEnd('\r').Split('\0');
				if (!selected.Contains(fields[0])) continue;
				if (fields.Length != 4 || fields[2].Length > 0 || !Sha.TryParse(fields[1], out _)) return Changed();
				if (expected != null)
				{
					if (!expected.TryGetValue(fields[0], out var tip) || tip != fields[1]) return Changed();
					if (worktreePath == null ? fields[3].Length > 0 :
						fields[3].Length == 0 || !WorkspaceScanner.PathComparer.Equals(Path.GetFullPath(fields[3]), Path.GetFullPath(worktreePath)))
						return Changed();
				}
				tips[fields[0]] = fields[1];
			}
			return tips.Count == selected.Count ? GitCommandResult.Success() : Changed();
		}

		public GitCommandResult Execute(GitModule module, string[] branches, JobMonitor monitor,
			Action<IReadOnlyDictionary<string, string>> record = null, IReadOnlyDictionary<string, string> expected = null)
		{
			var git = new GitRequest(module);
			var tips = new Dictionary<string, string>(StringComparer.Ordinal);
			if (record != null || expected != null)
			{
				var check = ReadTips(module, branches.Select(name => "refs/heads/" + name), expected, null, tips);
				if (!check.Succeeded) return check;
			}
			if (monitor?.IsCanceled == true) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			var command = new GitCommand("branch", "--delete", "--force", "--");
			command.AddRange(branches.Select(name => name.EscapeQuotes().Quotify()).ToArray());
			var deleted = git.Command(command).Execute(monitor);
			if (!deleted.Success)
			{
				// Git can delete some branches and then reject one checked out in a worktree.
				foreach (var name in tips.Keys.ToArray())
				{
					var exists = git.Command("show-ref", "--verify", "--quiet", name.EscapeQuotes().Quotify()).Execute(silent: true);
					if (exists.ExitCode != 1) tips.Remove(name);
				}
			}
			if (tips.Count > 0) record?.Invoke(tips);
			return deleted.Success ? GitCommandResult.Success() : GitCommandResult.Failure(deleted.ToGitCommandError());
		}

		internal static GitCommandResult Restore(GitModule module, IReadOnlyDictionary<string, string> tips, JobMonitor monitor)
		{
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			// Atomic create-only transaction. Never move a newly created branch, even a symbolic ref.
			var input = new StringBuilder();
			foreach (var (name, oid) in tips)
			{
				if (!name.StartsWith("refs/heads/", StringComparison.Ordinal) || name.Contains('\0') || !Sha.TryParse(oid, out _))
					return GitCommandResult.Failure(new GitCommandError.GenericError("Invalid branch snapshot"));
				input.Append("create ").Append(name).Append('\0').Append(oid).Append('\0');
			}
			var result = new GitRequest(module).Command("update-ref", "--no-deref", "--stdin", "-z")
				.Stdin(Encoding.UTF8.GetBytes(input.ToString())).Execute(monitor);
			return result.Success ? GitCommandResult.Success() : GitCommandResult.Failure(result.ToGitCommandError());
		}
	}
}
