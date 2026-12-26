using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	internal sealed class RemoveLocalBranchGitCommand
	{
		public GitCommandResult Execute(GitModule module, string[] branches, JobMonitor monitor,
			Action<IReadOnlyDictionary<string, string>> record = null)
		{
			var git = new GitRequest(module);
			var tips = new Dictionary<string, string>(StringComparer.Ordinal);
			if (record != null)
			{
				var names = branches.Select(name => "refs/heads/" + name).ToHashSet(StringComparer.Ordinal);
				var query = new GitCommand("for-each-ref", "--format=%(refname)%00%(objectname)%00%(symref)");
				query.AddRange(names.Select(name => name.EscapeQuotes().Quotify()).ToArray());
				var refs = git.Command(query).Execute(silent: true);
				if (!refs.Success) return GitCommandResult.Failure(refs.ToGitCommandError());
				foreach (var line in refs.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries))
				{
					var fields = line.TrimEnd('\r').Split('\0');
					if (fields.Length == 3 && fields[2] == "" && names.Contains(fields[0]) && Sha.TryParse(fields[1], out _))
						tips[fields[0]] = fields[1];
				}
				if (tips.Count != names.Count)
					return GitCommandResult.Failure(new GitCommandError.GenericError("Cannot save all branch tips. Refresh the branch list and retry."));
			}
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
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
			if (tips.Count > 0) record(tips);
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
