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
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitFlowFinishFeatureWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repository;

		private readonly LocalBranch _featureBranch;

		private readonly RepositoryData _repositoryData;

		private GitFlowSettings _gitFlowSettings;

		private IReadOnlyList<LocalBranch> _allFeatureBranches;

		public GitFlowFinishFeatureWindow(GitModule gitModule, RepositoryData repositoryData, LocalBranch featureBranch)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule, repositoryData, featureBranch) { }

		internal GitFlowFinishFeatureWindow(RepositoryUserControl repository, GitModule gitModule, RepositoryData repositoryData, LocalBranch featureBranch)
		{
			_repository = repository;
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Finish Git Flow feature");
			base.DialogDescription = PreferencesLocalization.Current("Review how to merge the selected feature branch.");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Finish");
			_gitModule = gitModule;
			_repositoryData = repositoryData;
			_featureBranch = featureBranch;
			Refresh();
		}

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && SelectedName != null;

		private string SelectedName => GitFlowSettings.ShortName(
			(BranchesComboBox?.SelectedItem as LocalBranch)?.Name, _gitFlowSettings?.FeaturePrefix);

		protected override string OperationWarning => DeleteBranchesCheckBox?.IsChecked == true && SelectedName != null && BranchesComboBox.SelectedItem is LocalBranch branch
			? PreferencesLocalization.FormatCurrent("After merging, Git Flow may delete '{0}' locally and on the remote.", branch.Name)
			: null;

		protected override string GetCommandPreview()
		{
			string feature = SelectedName;
			if (feature == null) return null;
			return FinishGitFlowFeatureGitCommand.Preview(feature,
				RebaseInsteadOfMergeCheckBox.IsChecked == true, DeleteBranchesCheckBox.IsChecked == true, NoFastForwardCheckBox.IsChecked == true);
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
			string feature = SelectedName;
			bool deleteBranches = DeleteBranchesCheckBox.IsChecked.GetValueOrDefault();
			bool rebase = RebaseInsteadOfMergeCheckBox.IsChecked.GetValueOrDefault();
			bool noFastForward = NoFastForwardCheckBox.IsChecked.GetValueOrDefault();
			ForkPlusSettings.Default.GitFlowFinishFeature_DeleteBranches = deleteBranches;
			ForkPlusSettings.Default.GitFlowFinishFeature_Rebase = rebase;
			ForkPlusSettings.Default.GitFlowFinishFeature_NoFastForward = noFastForward;
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Finishing {0}...", localBranch.Name));
			_repository.JobQueue.Add(PreferencesLocalization.FormatCurrent("Finish '{0}'", localBranch.Name), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new FinishGitFlowFeatureGitCommand().Execute(_gitModule, feature, rebase, deleteBranches, noFastForward, monitor);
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
			_allFeatureBranches = _repositoryData.References.LocalBranches.Filter((LocalBranch x) => x.Name.StartsWith(_gitFlowSettings.FeaturePrefix, StringComparison.Ordinal));
			BranchesComboBox.ItemsSource = _allFeatureBranches;
			BranchesComboBox.SelectedItem = _allFeatureBranches.FirstItem((LocalBranch x) => x.Name == _featureBranch?.Name);
			DeleteBranchesCheckBox.IsChecked = ForkPlusSettings.Default.GitFlowFinishFeature_DeleteBranches;
			RebaseInsteadOfMergeCheckBox.IsChecked = ForkPlusSettings.Default.GitFlowFinishFeature_Rebase;
			NoFastForwardCheckBox.IsChecked = ForkPlusSettings.Default.GitFlowFinishFeature_NoFastForward;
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
