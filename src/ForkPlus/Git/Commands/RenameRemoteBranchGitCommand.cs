using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class RenameRemoteBranchGitCommand
	{
		private static GitCommand Build(string[] config, RemoteBranch source, string name)
		{
			string oldRef = "refs/heads/" + source.ShortName;
			string newRef = "refs/heads/" + name;
			// Never delete a tip that changed since the dialog opened. The empty
			// destination lease also rejects an existing branch, even on a fast-forward.
			// If the server cannot apply both changes atomically, fail closed.
			return new GitCommand(config, "push", "--atomic",
				"--force-with-lease=" + oldRef + ":" + source.Sha, "--force-with-lease=" + newRef + ":",
				source.Remote, source.Sha + ":" + newRef, ":" + oldRef);
		}

		internal static string Preview(RemoteBranch source, string name) =>
			"git " + Build(System.Array.Empty<string>(), source, name).ArgumentsString;

		public GitCommandResult Execute(GitModule gitModule, RemoteBranch remoteBranch, string newName, JobMonitor monitor)
		{
			GitCommand command = Build(App.OverrideCredentialHelper, remoteBranch, newName);
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(command).Execute(monitor);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult.Success();
		}
	}
}
