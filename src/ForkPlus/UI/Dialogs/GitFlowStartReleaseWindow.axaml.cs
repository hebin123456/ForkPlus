using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using ForkPlus.Settings;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitFlowStartReleaseWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repository;

		private LocalBranch[] _localBranches;

		private GitFlowSettings _gitFlowSettings;

		protected override bool IsSubmitAllowed
		{
			get
			{
				if (_gitFlowSettings == null) return false;
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				if (!(BranchesComboBox.SelectedItem is LocalBranch))
				{
					return false;
				}
				string text = ReleaseNameTextBox.Text;
				if (string.IsNullOrEmpty(text))
				{
					return false;
				}
				string text2 = ReferenceNameValidator.Validate(text);
				if (text2 != null)
				{
					SetStatus(ForkPlusDialogStatus.Warning, text2);
					return false;
				}
				string branchName = (_gitFlowSettings.ReleasePrefix + text);
				if (_localBranches.AnyItem((LocalBranch x) => string.Equals(x.Name, branchName, StringComparison.OrdinalIgnoreCase)))
				{
					SetStatus(ForkPlusDialogStatus.Warning, PreferencesLocalization.FormatCurrent("Branch '{0}' already exists", branchName));
					return false;
				}
				return true;
			}
		}

		public GitFlowStartReleaseWindow(GitModule gitModule)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule) { }

		internal GitFlowStartReleaseWindow(RepositoryUserControl repository, GitModule gitModule)
		{
			_repository = repository;
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Start Git Flow release");
			base.DialogDescription = PreferencesLocalization.Current("Choose a starting branch and switch to the new branch.");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Start Release");
			_gitModule = gitModule;
			Refresh();
		}

		protected override string GetCommandPreview()
		{
			string releaseName = ReleaseNameTextBox.Text;
			if (ReferenceNameValidator.Validate(releaseName) != null)
			{
				return null;
			}
			LocalBranch baseBranch = BranchesComboBox.SelectedItem as LocalBranch;
			if (baseBranch == null)
			{
				return null;
			}
			return "git flow release start " + releaseName + " " + baseBranch.Name;
		}

		protected override void OnSubmit()
		{
			if (_repository?.GitModule != _gitModule || _gitModule == null)
			{
				SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
				return;
			}
			if (!IsSubmitAllowed) return;
			object selectedItem = BranchesComboBox.SelectedItem;
			LocalBranch startPoint = selectedItem as LocalBranch;
			if (startPoint == null)
			{
				return;
			}
			string releaseName = ReleaseNameTextBox.Text;
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Starting '{0}'...", _gitFlowSettings.ReleasePrefix + releaseName));
			_repository.JobQueue.Add(PreferencesLocalization.FormatCurrent("Start '{0}'", _gitFlowSettings.ReleasePrefix + releaseName), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new StartGitFlowReleaseGitCommand().Execute(_gitModule, releaseName, startPoint, monitor);
				base.Dispatcher.Post(delegate
				{
					Close(result);
				});
			}, JobFlags.SaveToLog);
		}

		private void ReleaseName_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void BranchesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void Refresh()
		{
			RepositoryData repositoryData = _repository?.RepositoryData;
			if (repositoryData?.GitFlowSettings == null || _repository.GitModule != _gitModule)
			{
				SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
				return;
			}
			_gitFlowSettings = repositoryData.GitFlowSettings;
			_localBranches = repositoryData.References.LocalBranches;
			BranchesComboBox.ItemsSource = _localBranches;
			BranchesComboBox.SelectedItem = IReadOnlyListExtensions.FirstItem(_localBranches, (LocalBranch x) => x.Name == _gitFlowSettings.DevelopBranch) ?? IReadOnlyListExtensions.FirstItem(_localBranches, (LocalBranch x) => x.IsActive);
			ReleasePrefixTextBlock.Text = _gitFlowSettings.ReleasePrefix;
			RefreshCommandPreview();
		}

	}
}
