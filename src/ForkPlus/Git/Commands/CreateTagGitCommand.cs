using System;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	internal sealed class CreateTagGitCommand
	{
		private static GitCommand Build(string name, IGitPoint destination, bool sign, string messageFile)
		{
			var command = new GitCommand("tag", "-a");
			if (sign) command.Add("-s");
			command.Add(name);
			command.Add(Destination(destination));
			command.Add("-F");
			command.Add(messageFile);
			return command;
		}

		internal static string Preview(string name, IGitPoint destination, bool sign) =>
			"git " + Build(name, destination, sign, TempFileManagerExtensions.TagMessageName).ArgumentsString;

		public GitCommandResult Execute(GitModule gitModule, string tagName, string tagMessage, IGitPoint gitPoint, JobMonitor monitor, bool sign = false)
		{
			try
			{
				using TempFileManager tempFileManager = new TempFileManager();
				string tempFilePath = tempFileManager.WriteTagMessage(tagMessage);
				var gitCommand = Build(tagName, gitPoint, sign, tempFilePath);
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

		private static string Destination(IGitPoint point)
		{
			if (point is Tag { Sha: var sha })
			{
				return sha.ToString();
			}
			return point.ObjectName;
		}
	}
}
