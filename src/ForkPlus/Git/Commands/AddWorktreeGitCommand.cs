using System;
using System.IO;
using System.Linq;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.Git.Commands
{
	public class AddWorktreeGitCommand
	{
		public GitCommandResult Execute(GitModule gitModule, string path, string branch, JobMonitor monitor)
		{
			GitCommand command = new GitCommand(App.OverrideCredentialHelperBt, "worktree", "add", path, branch);
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(command).ExecuteBt(monitor);
			if (!gitRequestResult.Success)
			{
				monitor.Fail(PreferencesLocalization.Current("Checkout branch as worktree failed"));
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			monitor.Success(PreferencesLocalization.FormatCurrent("Created '{0}' worktree", branch));
			return GitCommandResult.Success();
		}

		public GitCommandResult Execute(GitModule gitModule, string path, string branch, Sha startSha, JobMonitor monitor)
		{
			// Git can create the new branch before discovering that the target
			// is occupied. Check on the job thread and never delete a ref on failure.
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			string error = CheckDestination(gitModule.Path, path);
			if (error != null)
			{
				monitor.Fail(error);
				return GitCommandResult.Failure(new GitCommandError.GenericError(error));
			}

			GitCommand command = new GitCommand(App.OverrideCredentialHelperBt, "worktree", "add", "-b", branch, path, startSha.ToString());
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(command).ExecuteBt(monitor);
			if (!gitRequestResult.Success)
			{
				monitor.Fail(PreferencesLocalization.Current("Create worktree failed"));
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			monitor.Success(PreferencesLocalization.FormatCurrent("Created '{0}' worktree", branch));
			return GitCommandResult.Success();
		}

		internal static string CheckDestination(string repository, string path)
		{
			try
			{
				string target = Path.GetFullPath(path, repository);
				if (Directory.Exists(target))
					return Directory.EnumerateFileSystemEntries(target).Any()
						? PreferencesLocalization.Current("Destination folder is not empty") : null;

				// A file at any level prevents Git from creating the directory.
				for (string current = target; current != null; current = Path.GetDirectoryName(current))
				{
					if (Directory.Exists(current)) break;
					if (File.Exists(current)) return PreferencesLocalization.Current("Invalid directory");
				}
				return null;
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
			{
				return PreferencesLocalization.Current("Invalid directory");
			}
		}
	}
}
