using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class UpdateTrackingReferenceGitCommand
	{
		private static GitCommand Build(string localName, string upstreamRef) => upstreamRef == null
			? new GitCommand("branch", "--unset-upstream", localName)
			: new GitCommand("branch", "--set-upstream-to", upstreamRef, localName);

		internal static string Preview(string localName, string upstreamRef) =>
			"git " + Build(localName, upstreamRef).ArgumentsString;

		public GitCommandResult Execute(GitModule gitModule, LocalBranch localBranch, [Null] RemoteBranch trackingReference, JobMonitor monitor)
		{
			GitCommand command = Build(localBranch.Name, trackingReference?.FullReference);
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(command).Execute(monitor);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult.Success();
		}
	}
}
