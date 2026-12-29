using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	internal class FinishGitFlowFeatureGitCommand
	{
		internal static string Preview(string feature, bool rebase, bool deleteBranches, bool noFastForward) =>
			"git " + Build(System.Array.Empty<string>(), feature, rebase, deleteBranches, noFastForward).ArgumentsString;

		private static GitCommand Build(string[] config, string feature, bool rebase, bool deleteBranches, bool noFastForward)
		{
			var command = new GitCommand(config, "flow", "feature", "finish");
			if (rebase) command.Add("-r");
			if (!deleteBranches) command.Add("-k");
			if (noFastForward) command.Add("--no-ff");
			command.Add(feature);
			return command;
		}

		public GitCommandResult Execute(GitModule gitModule, string feature, bool rebase, bool deleteBranches, bool noFastForward, JobMonitor monitor)
		{
			var gitCommand = Build(App.OverrideCredentialHelperBt, feature, rebase, deleteBranches, noFastForward);
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(gitCommand).ExecuteBt(monitor);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult.Success();
		}
	}
}
