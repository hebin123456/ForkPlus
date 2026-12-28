using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class RemoveWorktreeGitCommand
	{
		public GitCommandResult Execute(GitModule gitModule, string worktreePath, JobMonitor monitor)
		{
			// Keep Git's dirty, untracked, submodule and lock checks in both deletion flows.
			if (monitor?.IsCanceled == true) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			GitCommand command = new GitCommand("worktree", "remove", worktreePath);
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(command).ExecuteBt(monitor);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult.Success();
		}
	}
}
