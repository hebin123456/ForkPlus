using System;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	public class GetChangedFilesCountGitCommand
	{
		public GitCommandResult<int> Execute(GitModule gitModule)
		{
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(
				"-c", "core.fsmonitor=false",
				"-c", "core.untrackedCache=false",
				"-c", "core.checkStat=default",
				"--no-optional-locks",
				"status", "--porcelain", "-uno", "-z").Execute();
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<int>.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult<int>.Success(SummarizeStatus(gitRequestResult.Stdout).changed);
		}

		internal static (int changed, int conflicts, bool hasStaged) SummarizeStatus(ReadOnlySpan<char> status)
		{
			int changed = 0;
			int conflicts = 0;
			bool hasStaged = false;
			bool skipSource = false;
			foreach (var range in status.Split('\0'))
			{
				ReadOnlySpan<char> entry = status[range];
				// porcelain v1 -z 的重命名和复制在目标路径之后还带一个不含状态码的源路径。
				if (skipSource)
				{
					skipSource = false;
					continue;
				}
				if (entry.Length < 3)
				{
					continue;
				}
				// With --untracked-files=all Git emits untracked nested repositories
				// as directories. Match WorkspaceStatus without hiding tracked submodules.
				if (entry.StartsWith("?? ", StringComparison.Ordinal) && entry[^1] == '/') continue;
				char x = entry[0], y = entry[1];
				skipSource = x is 'R' or 'C' || y is 'R' or 'C';
				changed++;
				if (x == 'U' || y == 'U' || (x == y && x is 'A' or 'D'))
				{
					conflicts++;
				}
				hasStaged |= x is not (' ' or '?' or '!');
			}
			return (changed, conflicts, hasStaged);
		}
	}
}
