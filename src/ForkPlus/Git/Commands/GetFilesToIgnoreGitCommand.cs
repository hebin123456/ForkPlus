using System;
using System.Collections.Generic;
using System.Linq;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	public class GetFilesToIgnoreGitCommand
	{
		public GitCommandResult<string[]> Execute(GitModule gitModule, string[] patterns, bool untracked = true)
		{
			// v3.10.2：ls-files --modified 同样会问 fsmonitor daemon，与 status/diff 命令完全对齐四件套。
			var gitCommand = new GitCommand(ReliableGitFlags.Prefix, "ls-files", "-z", "--modified", "--cached", "--ignored");
			if (untracked)
			{
				gitCommand.Add("--others");
			}
			foreach (string input in patterns)
			{
				gitCommand.Add("--exclude=" + input.Quotify());
			}
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(gitCommand).Execute(silent: true);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<string[]>.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult<string[]>.Success(new HashSet<string>(gitRequestResult.Stdout.Split(Consts.Chars.Nul, StringSplitOptions.RemoveEmptyEntries)).ToArray());
		}
	}
}
