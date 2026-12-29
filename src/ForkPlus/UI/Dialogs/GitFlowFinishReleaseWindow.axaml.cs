using System;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitFlowFinishReleaseWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repository;

		private readonly LocalBranch _releaseBranch;

		private readonly RepositoryData _repositoryData;

		private GitFlowSettings _gitFlowSettings;

		private IReadOnlyList<LocalBranch> _allReleaseBranches;

		public GitFlowFinishReleaseWindow(GitModule gitModule, RepositoryData repositoryData, LocalBranch releaseBranch)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule, repositoryData, releaseBranch) { }

		internal GitFlowFinishReleaseWindow(RepositoryUserControl repository, GitModule gitModule, RepositoryData repositoryData, LocalBranch releaseBranch)
		{
			_repository = repository;
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Finish Git Flow release");
			base.DialogDescription = PreferencesLocalization.Current("Review the merge and version tag before finishing.");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Finish");
			_gitModule = gitModule;
			_repositoryData = repositoryData;
			_releaseBranch = releaseBranch;
			Refresh();
		}

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && SelectedName != null;

		private string SelectedName => GitFlowSettings.ShortName(
			(BranchesComboBox?.SelectedItem as LocalBranch)?.Name, _gitFlowSettings?.ReleasePrefix);

		protected override string OperationWarning => DeleteBranchesCheckBox?.IsChecked == true && SelectedName != null && BranchesComboBox.SelectedItem is LocalBranch branch
			? PreferencesLocalization.FormatCurrent("After merging, Git Flow may delete '{0}' locally and on the remote.", branch.Name)
			: null;

		protected override string GetCommandPreview()
		{
			string release = SelectedName;
			if (release == null) return null;
			return FinishGitFlowReleaseGitCommand.Preview(release,
				DeleteBranchesCheckBox.IsChecked == true, BackMergeMasterCheckBox.IsChecked != true);
		}

		protected override void OnSubmit()
		{
			if (_repository?.GitModule != _gitModule || _gitModule == null)
			{
				SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
				return;
			}
			if (!IsSubmitAllowed || BranchesComboBox.SelectedItem is not LocalBranch localBranch) return;
			if (DeleteBranchesCheckBox.IsChecked == true &&
				!ProtectedBranchConfirmWindow.Confirm(this, _gitModule.Settings.ProtectedBranches, new[] { localBranch.Name }))
				return;
			string release = SelectedName;
			string tagMessage = TagMessageTextBox.Text;
			bool deleteBranches = DeleteBranchesCheckBox.IsChecked.GetValueOrDefault();
			bool noBackmerge = !BackMergeMasterCheckBox.IsChecked.GetValueOrDefault();
			ForkPlusSettings.Default.GitFlowFinishRelease_DeleteBranches = deleteBranches;
			ForkPlusSettings.Default.GitFlowFinishRelease_BackMergeMaster = !noBackmerge;
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Finishing {0}...", localBranch.Name));
			_repository.JobQueue.Add(PreferencesLocalization.FormatCurrent("Finish '{0}'", localBranch.Name), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new FinishGitFlowReleaseGitCommand().Execute(_gitModule, release, deleteBranches, noBackmerge, tagMessage, monitor);
				base.Dispatcher.Post(delegate
				{
					Close(result);
				});
			}, JobFlags.SaveToLog);
		}

		private void Refresh()
		{
			_gitFlowSettings = _repositoryData?.GitFlowSettings;
			if (_gitFlowSettings == null || _repository?.GitModule != _gitModule || _gitModule == null)
			{
				SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
				return;
			}
			_allReleaseBranches = _repositoryData.References.LocalBranches.Filter((LocalBranch x) => x.Name.StartsWith(_gitFlowSettings.ReleasePrefix, StringComparison.Ordinal));
			BranchesComboBox.ItemsSource = _allReleaseBranches;
			BranchesComboBox.SelectedItem = _allReleaseBranches.FirstItem((LocalBranch x) => x.Name == _releaseBranch?.Name);
			DeleteBranchesCheckBox.IsChecked = ForkPlusSettings.Default.GitFlowFinishRelease_DeleteBranches;
			BackMergeMasterCheckBox.Content = PreferencesLocalization.FormatCurrent("Back-merge '{0}' into '{1}'", _gitFlowSettings.MasterBranch, _gitFlowSettings.DevelopBranch);
			BackMergeMasterCheckBox.IsChecked = ForkPlusSettings.Default.GitFlowFinishRelease_BackMergeMaster;
			RefreshCommandPreview();
		}

		private void BranchesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (BranchesComboBox.SelectedItem is LocalBranch && SelectedName == null)
				SetStatus(ForkPlusDialogStatus.Warning, "Choose a Git Flow branch with a valid short name.");
			else
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void CheckBox_Changed(object sender, RoutedEventArgs e)
		{
			SubmitButtonTitle = DeleteBranchesCheckBox?.IsChecked == true
				? PreferencesLocalization.Current("Finish and delete")
				: PreferencesLocalization.Current("Finish");
			RefreshCommandPreview();
		}

	}
}
