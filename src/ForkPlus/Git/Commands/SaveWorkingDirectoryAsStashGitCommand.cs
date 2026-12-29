using System;
using System.Collections.Generic;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.Git.Commands
{
	public class SaveWorkingDirectoryAsStashGitCommand
	{
		public GitCommandResult Execute(GitModule gitModule, string stashMessage, bool stageNewFiles, string sourceString, JobMonitor monitor)
		{
			if (stageNewFiles)
			{
				GitCommandResult<ChangedFilesCollection> gitCommandResult = new GetChangedFilesGitCommand().Execute(gitModule);
				if (!gitCommandResult.Succeeded)
				{
					return gitCommandResult.ToGitCommandResult();
				}
				List<ChangedFile> list = gitCommandResult.Result.ChangedFiles.Filter((ChangedFile x) => x.New && !x.Staged);
				if (list.Count > 0)
				{
					monitor.Update(0.0, PreferencesLocalization.FormatCurrent("Staging {0} files...", list.Count));
					var stage = new StageFileGitCommand().Execute(gitModule, list.ToArray(), monitor);
					if (!stage.Succeeded) return GitCommandResult.Failure(stage.Error);
				}
			}
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			monitor.Update(0.0, PreferencesLocalization.Current("Stashing..."));
			string text = ((!string.IsNullOrEmpty(stashMessage)) ? stashMessage.Quotify() : $"Snapshot on '{sourceString}' {DateTime.Now}");
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(new GitCommand(ReliableGitFlags.Prefix, "stash", "create", text)).Execute(monitor);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			string text2 = gitRequestResult.Stdout.Trim();
			if (string.IsNullOrEmpty(text2))
				return GitCommandResult.Failure(new GitCommandError.GenericError(
					PreferencesLocalization.Current("There are no changes to save in a snapshot.")));
			GitRequestResult gitRequestResult2 = new GitRequest(gitModule).Command(new GitCommand(ReliableGitFlags.Prefix, "stash", "store", text2)).Execute(monitor);
			if (!gitRequestResult2.Success)
			{
				return GitCommandResult.Failure(gitRequestResult2.ToGitCommandError());
			}
			return GitCommandResult.Success();
		}
	}
}
