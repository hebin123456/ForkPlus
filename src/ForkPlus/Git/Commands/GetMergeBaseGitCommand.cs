using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class GetMergeBaseGitCommand
	{
		public GitCommandResult<Sha> Execute(GitModule gitModule, Sha one, Sha other)
			=> Execute(gitModule, one, other, null);

		internal GitCommandResult<Sha> Execute(GitModule gitModule, Sha one, Sha other, JobMonitor monitor)
		{
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command("merge-base", one.ToString(), other.ToString()).Execute(monitor, appendOutput: false);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<Sha>.Failure(gitRequestResult.ToGitCommandError());
			}
			Sha? sha = Sha.Parse(gitRequestResult.Stdout.Trim());
			if (sha.HasValue)
			{
				Sha valueOrDefault = sha.GetValueOrDefault();
				return GitCommandResult<Sha>.Success(valueOrDefault);
			}
			return GitCommandResult<Sha>.Failure(new GitCommandError.ParseError("Failed to parse SHA in '" + gitRequestResult.Stdout + "'"));
		}
	}
}
