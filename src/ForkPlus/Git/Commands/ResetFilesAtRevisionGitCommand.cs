using System.Linq;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class ResetFilesAtRevisionGitCommand
	{
		public GitCommandResult Execute(GitModule gitModule, ChangedFile[] changedFiles, string targetString, JobMonitor monitor)
		{
			// Restore both the index and working tree in one operation. Git removes
			// tracked files absent from the target and never needs a localized error check.
			return new GitRequest(gitModule).ExecuteForPaths(changedFiles.Select(file => file.Path).ToArray(), monitor,
				"restore", "--staged", "--worktree", "--source=" + targetString);
		}
	}
}
