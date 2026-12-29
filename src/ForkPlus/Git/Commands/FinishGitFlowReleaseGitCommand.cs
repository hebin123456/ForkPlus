using System;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	internal class FinishGitFlowReleaseGitCommand
	{
		internal static string Preview(string release, bool deleteBranches, bool noBackMerge) =>
			"git " + Build(System.Array.Empty<string>(), release, deleteBranches, noBackMerge, TempFileManagerExtensions.TagMessageName).ArgumentsString;

		private static GitCommand Build(string[] config, string release, bool deleteBranches, bool noBackMerge, string messageFile)
		{
			var command = new GitCommand(config, "flow", "release", "finish", "-f", messageFile);
			if (!deleteBranches) command.Add("-k");
			if (noBackMerge) command.Add("-b");
			command.Add(release);
			return command;
		}

		public GitCommandResult Execute(GitModule gitModule, string release, bool deleteBranches, bool noBackMerge, string tagMessage, JobMonitor monitor)
		{
			try
			{
				using var temporary = new TempFileManager();
				var messageFile = temporary.WriteTagMessage(tagMessage);
				var gitCommand = Build(App.OverrideCredentialHelperBt, release, deleteBranches, noBackMerge, messageFile);
				GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(gitCommand).ExecuteBt(monitor);
				if (!gitRequestResult.Success)
				{
					return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
				}
				return GitCommandResult.Success();
			}
			catch (Exception ex)
			{
				return GitCommandResult.Failure(ex);
			}
		}
	}
}
