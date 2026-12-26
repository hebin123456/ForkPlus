using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	internal class GetGlobalUserIdentityGitCommand
	{
		public GitCommandResult<UserIdentity> Execute() => ExecuteAsync().GetAwaiter().GetResult();

		public async Task<GitCommandResult<UserIdentity>> ExecuteAsync()
		{
			var results = await Task.WhenAll(
				Task.Run(() => default(GitRequest).Command("config", "--global", "user.name").Execute()),
				Task.Run(() => default(GitRequest).Command("config", "--global", "user.email").Execute())
			).ConfigureAwait(false);
			return GitCommandResult<UserIdentity>.Success(
				new UserIdentity(results[0].Stdout?.Trim(), results[1].Stdout?.Trim()));
		}
	}
}
