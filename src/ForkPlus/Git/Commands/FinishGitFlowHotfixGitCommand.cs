using System;
using System.IO;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	internal class FinishGitFlowHotfixGitCommand
	{
		internal static string Preview(string hotfix, bool deleteBranches) =>
			"git " + Build(System.Array.Empty<string>(), hotfix, deleteBranches, TagMessageName).ArgumentsString;

		private static GitCommand Build(string[] config, string hotfix, bool deleteBranches, string messageFile)
		{
			var command = new GitCommand(config, "flow", "hotfix", "finish", "-f", messageFile);
			if (!deleteBranches) command.Add("-k");
			command.Add(hotfix);
			return command;
		}

		private const string TagMessageName = "fork-tagMessage.txt";

		public GitCommandResult Execute(GitModule gitModule, string hotfix, bool deleteBranches, string tagMessage, JobMonitor monitor)
		{
			try
			{
				using var temporary = new TempFileManager();
				// Other repositories may finish releases and hotfixes at the same time.
				var folder = Directory.CreateTempSubdirectory("forkplus-flow-").FullName;
				temporary.AddDirectoryPath(folder);
				var messageFile = Path.Combine(folder, TagMessageName);
				File.WriteAllText(messageFile, tagMessage);
				var gitCommand = Build(App.OverrideCredentialHelperBt, hotfix, deleteBranches, messageFile);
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
