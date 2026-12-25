using System;
using System.Collections.Generic;
using System.IO;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	internal static class GitWorkflowCommands
	{
		internal static readonly Version Minimum = new Version(2, 56, 0);
		internal static bool Supported => GitCapabilities.GetVersion() >= Minimum;

		internal static GitCommandResult StageResolved(GitModule module, IReadOnlyCollection<string> paths, JobMonitor monitor)
		{
			if (!Supported || paths.Count == 0)
				return GitCommandResult.Failure(new GitCommandError.GenericError("git add --resolved"));
			// --resolved ignores unselected and already-resolved index entries.
			// Literal NUL-delimited pathspecs avoid glob expansion and command-line limits.
			return new GitRequest(module).ExecuteForPaths(paths, monitor, "add", "--resolved");
		}

		internal static (string Private, string Common) WorktreeDirectories(GitModule module)
		{
			if (Supported)
			{
				var result = new GitRequest(module).Command("repo", "info", "-z",
					"path.gitdir.absolute", "path.commondir.absolute").Execute(silent: true);
				if (result.Success)
				{
					string privatePath = null, common = null;
					foreach (var field in result.Stdout.Split('\0'))
					{
						int split = field.IndexOf('\n');
						if (split < 0) continue;
						string path = field[(split + 1)..];
						if (!Path.IsPathFullyQualified(path)) continue;
						switch (field[..split].TrimEnd('\r'))
						{
							case "path.gitdir.absolute": privatePath = path; break;
							case "path.commondir.absolute": common = path; break;
						}
					}
					if (privatePath != null && common != null) return (privatePath, common);
				}
			}
			return (module.GitDir(), module.CommonGitDir);
		}

		internal static GitCommandResult<HashSet<string>> MergedCandidates(GitModule module)
		{
			// Keep this strictly read-only. Git applies checked-out worktree,
			// upstream, push destination and branch.<name>.deleteMerged guards.
			var result = new GitRequest(module).Env(new[] { ("LC_ALL", "C"), ("LANGUAGE", "C") })
				.Command("branch", "--no-color", "--dry-run", "--delete-merged", "**").Execute(silent: true);
			if (!result.Success) return GitCommandResult<HashSet<string>>.Failure(result.ToGitCommandError());
			var names = new HashSet<string>(StringComparer.Ordinal);
			const string prefix = "Would delete branch ";
			foreach (var line in result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				int end = line.IndexOf(" (was ", StringComparison.Ordinal);
				if (!line.StartsWith(prefix, StringComparison.Ordinal) || end <= prefix.Length)
					return GitCommandResult<HashSet<string>>.Failure(new GitCommandError.GenericError("git branch --dry-run: " + line));
				names.Add("refs/heads/" + line[prefix.Length..end]);
			}
			return GitCommandResult<HashSet<string>>.Success(names);
		}
	}
}
