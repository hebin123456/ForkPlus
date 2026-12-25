using System.Collections.Generic;
using System.Linq;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class SaveStashGitCommand
	{
		public GitCommandResult<bool> Execute(GitModule gitModule, string stashMessage, bool stageNewFiles, JobMonitor monitor)
		{
			if (stageNewFiles)
			{
				GitCommandResult<ChangedFilesCollection> gitCommandResult = new GetChangedFilesGitCommand().Execute(gitModule);
				if (!gitCommandResult.Succeeded)
				{
					return GitCommandResult<bool>.Failure(gitCommandResult.Error);
				}
				ChangedFile[] files = gitCommandResult.Result.ChangedFiles.Where((ChangedFile x) => x.New && !x.Staged).ToArray();
				GitCommandResult gitCommandResult2 = new StageFileGitCommand().Execute(gitModule, files, monitor);
				if (!gitCommandResult2.Succeeded)
				{
					return GitCommandResult<bool>.Failure(gitCommandResult2.Error);
				}
			}
			GitCommand gitCommand = new GitCommand(ReliableGitFlags.Prefix, "stash", "save");
			if (!string.IsNullOrEmpty(stashMessage))
			{
				gitCommand.Add("--message");
				gitCommand.Add(stashMessage.EscapeQuotes().Quotify());
			}
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(gitCommand).Execute(monitor);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<bool>.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult<bool>.Success(!gitRequestResult.Stdout.Contains("No local changes to save"));
		}

		public GitCommandResult Execute(GitModule gitModule, string stashMessage, ChangedFile[] filesToStash, JobMonitor monitor)
		{
			if (filesToStash.Length == 0)
				return GitCommandResult.Success();

			var selected = new HashSet<string>();
			var untracked = new HashSet<string>();
			var deleted = new HashSet<string>();
			foreach (var file in filesToStash)
			{
				selected.Add(file.Path);
				if (!file.Tracked)
					untracked.Add(file.Path);
				if (file.ChangeType == ChangeType.Deleted)
					deleted.Add(file.Path);
				// Only a rename removes the source. A copy may have independent edits there.
				if (file.ChangeType == ChangeType.Renamed && file.OldPath != null)
				{
					selected.Add(file.OldPath);
					deleted.Add(file.OldPath);
				}
			}

			var request = new GitRequest(gitModule);
			var added = request.ExecuteForPaths(untracked, monitor, "add", "-f");
			if (!added.Succeeded)
				return added;
			var reset = request.ExecuteForPaths(deleted, monitor, "reset", "HEAD");
			if (!reset.Succeeded)
				return reset;
			return string.IsNullOrEmpty(stashMessage)
				? request.ExecuteForPaths(selected, monitor, "stash", "push")
				: request.ExecuteForPaths(selected, monitor, "stash", "push", "--message", stashMessage.EscapeQuotes().Quotify());
		}
	}
}
