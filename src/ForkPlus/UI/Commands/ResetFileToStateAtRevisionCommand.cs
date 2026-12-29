using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Threading;

namespace ForkPlus.UI.Commands
{
	public class ResetFileToStateAtRevisionCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "State at Commit...";

		public KeyGesture Shortcut { get; }

		public KeyGesture SecondaryShortcut { get; }

		public void Execute(RepositoryUserControl repositoryUserControl, ChangedFile[] changedFiles, string shaString)
		{
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null || changedFiles == null || changedFiles.Length == 0 || string.IsNullOrEmpty(shaString))
			{
				return;
			}
			string title = GetTitle(changedFiles, shaString);
			// v3.4.1：状态栏标题国际化（之前是硬编码英文）
			string text = ((changedFiles.Length > 1) ? PreferencesLocalization.Current("Reset Files") : PreferencesLocalization.Current("Reset File"));
			var dialog = new MessageBoxWindow(title,
				PreferencesLocalization.FormatCurrent("Current changes to these files will be discarded. Target revision: {0}", shaString),
				text).WithTargets(changedFiles.Map(x => x.Path)).AsDestructive();
			if (!dialog.ShowDialog().GetValueOrDefault() || repositoryUserControl.GitModule != gitModule)
			{
				return;
			}
			repositoryUserControl.JobQueue.Add(text, delegate(JobMonitor monitor)
			{
				GitCommandResult resetResult = new ResetFilesAtRevisionGitCommand().Execute(gitModule, changedFiles, shaString, monitor);
				repositoryUserControl.Dispatcher.Post(delegate
				{
					repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
					if (!resetResult.Succeeded)
					{
						new ErrorWindow(repositoryUserControl, resetResult.Error).ShowDialog();
					}
				});
			});
		}

		private static string GetTitle(ChangedFile[] changedFiles, string shaString)
		{
			if (shaString.EndsWith("~"))
			{
				if (changedFiles.Length <= 1)
				{
					return "Do you want to reset the file to the state it was before the commit?";
				}
				return PreferencesLocalization.FormatCurrent("Do you want to reset {0} files to the state they were before the commit?", changedFiles.Length);
			}
			if (changedFiles.Length <= 1)
			{
				return "Do you want to reset the file to the state it is at the commit?";
			}
			return PreferencesLocalization.FormatCurrent("Do you want to reset {0} files to the state they are at the commit?", changedFiles.Length);
		}
	}
}
