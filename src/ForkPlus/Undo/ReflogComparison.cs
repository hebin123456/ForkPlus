using System;
using System.Collections.Generic;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Undo
{
	// Compare immutable endpoints only. This is a preview of moving HEAD, never a worktree diff.
	internal sealed class ReflogComparison
	{
		internal const int CommitLimit = 100;
		internal List<string> Commits { get; } = [];
		internal List<string> Files { get; } = [];
		internal int Removed { get; private set; }
		internal int Added { get; private set; }

		internal static ReflogComparison Read(GitModule module, string from, string to, JobMonitor monitor)
		{
			if (!ReflogEntry.ValidSha(from) || !ReflogEntry.ValidSha(to)) throw new ArgumentException("Invalid commit");
			var preview = new ReflogComparison();
			if (from == to) return preview;
			string Run(params string[] args)
			{
				if (monitor.IsCanceled) throw new OperationCanceledException();
				var result = new GitRequest(module).Command(args).Execute(monitor, silent: true, appendOutput: false);
				if (monitor.IsCanceled) throw new OperationCanceledException();
				if (!result.Success) throw new InvalidOperationException(result.ToGitCommandError().FriendlyDescription);
				return result.Stdout;
			}

			string range = from + "..." + to;
			var counts = Run("rev-list", "--left-right", "--count", range, "--").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
			preview.Removed = int.Parse(counts[0]);
			preview.Added = int.Parse(counts[1]);
			var log = Run("log", "--no-color", "--no-show-signature", "--no-notes", "--left-right",
				"--format=%m%h%x20%x20%s", $"--max-count={CommitLimit}", range, "--");
			foreach (var line in log.Split('\n', StringSplitOptions.RemoveEmptyEntries))
				preview.Commits.Add((line[0] == '<' ? "−  " : "+  ") + line[1..].TrimEnd());

			// Do not run rename detection, external diff tools or textconv on large binary trees.
			var paths = Run("diff", "--no-ext-diff", "--no-textconv", "--no-renames", "--ignore-submodules=none",
				"--name-status", "-z", from, to, "--").Split('\0');
			for (int i = 0; i + 1 < paths.Length; i += 2)
				preview.Files.Add(paths[i] + "   " + paths[i + 1].Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t"));
			return preview;
		}
	}
}
