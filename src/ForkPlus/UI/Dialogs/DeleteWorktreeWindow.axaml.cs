using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class DeleteWorktreeWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly Worktree _worktree;

		public DeleteWorktreeWindow(RepositoryUserControl repositoryUserControl, Worktree worktree)
		{
			_repositoryUserControl = repositoryUserControl;
			_worktree = worktree;
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.FormatCurrent("Are you sure you want to delete worktree {0}?", worktree.FriendlyName);
			base.DialogDescription = PreferencesLocalization.FormatCurrent("Do you want to delete worktree {0}?", worktree.Path)
				+ "\n" + PreferencesLocalization.Current("Commit or stash changes first. Git may delete ignored files.");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Delete");
		RefreshCommandPreview();
	}

		protected override string GetCommandPreview()
	{
		if (string.IsNullOrEmpty(_worktree.Path))
		{
			return null;
		}
		string path = _worktree.Path;
		string quotedPath = path.IndexOf(' ') >= 0 ? ("\"" + path + "\"") : path;
		return "git worktree remove " + quotedPath;
	}

	protected override void OnSubmit()
	{
		GitModule gitModule = _repositoryUserControl.GitModule;
		if (gitModule == null)
		{
			return;
		}
			Worktree worktree = _worktree;
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Deleting worktree..."));
			_repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Delete worktree '{0}'", worktree.FriendlyName), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new RemoveWorktreeGitCommand().Execute(gitModule, worktree.Path, monitor);
				base.Dispatcher.Post(delegate
				{
					if (result.Succeeded)
					{
						MainWindow.Instance.TabManager.CloseTab(worktree.Path);
					}
					Close(result);
				});
			}, JobFlags.SaveToLog);
		}

	}
}
