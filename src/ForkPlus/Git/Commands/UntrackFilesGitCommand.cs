using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class UntrackFilesGitCommand
	{
		public GitCommandResult Execute(GitModule gitModule, string[] filepaths, JobMonitor monitor)
		{
			return new GitRequest(gitModule).ExecuteForPaths(filepaths, monitor, "rm", "--cached", "--quiet");
		}
	}
}
