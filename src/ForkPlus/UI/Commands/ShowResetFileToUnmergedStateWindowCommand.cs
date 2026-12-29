using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;

namespace ForkPlus.UI.Commands
{
	public class ShowResetFileToUnmergedStateWindowCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Reset File to Unmerged State...";

		public KeyGesture Shortcut => null;

		public KeyGesture SecondaryShortcut => null;

		public void Execute(RepositoryUserControl repositoryUserControl, GitModule gitModule, [Null] ChangedFile selectedFile)
		{
			if (selectedFile == null || gitModule == null || repositoryUserControl.GitModule != gitModule) return;
			var dialog = new MessageBoxWindow("Restore the conflict in this file?",
				"The current resolution will be discarded. Other files will stay unchanged.",
				"Restore conflict", width: 520).WithTargets(selectedFile.Path).AsDestructive();
			if (dialog.ShowDialog().GetValueOrDefault() && repositoryUserControl.GitModule == gitModule)
			{
				GitCommandResult gitCommandResult = new ResetFileToUnmergedStateGitCommand().Execute(gitModule, selectedFile);
				if (!gitCommandResult.Succeeded)
				{
					new ErrorWindow(repositoryUserControl, gitCommandResult.Error).ShowDialog();
				}
				repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
			}
		}
	}
}
