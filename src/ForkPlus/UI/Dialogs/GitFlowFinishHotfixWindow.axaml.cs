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
	public partial class GitFlowFinishHotfixWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repository;

		private readonly LocalBranch _hotfixBranch;

		private readonly RepositoryData _repositoryData;

		private GitFlowSettings _gitFlowSettings;

		private IReadOnlyList<LocalBranch> _allHotfixBranches;

		public GitFlowFinishHotfixWindow(GitModule gitModule, RepositoryData repositoryData, LocalBranch hotfixBranch)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule, repositoryData, hotfixBranch) { }

		internal GitFlowFinishHotfixWindow(RepositoryUserControl repository, GitModule gitModule, RepositoryData repositoryData, LocalBranch hotfixBranch)
		{
			_repository = repository;
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Finish Git Flow hotfix");
			base.DialogDescription = PreferencesLocalization.Current("Review the merge and version tag before finishing.");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Finish");
			_gitModule = gitModule;
			_repositoryData = repositoryData;
			_hotfixBranch = hotfixBranch;
			Refresh();
		}

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && SelectedName != null;

		private string SelectedName => GitFlowSettings.ShortName(
			(BranchesComboBox?.SelectedItem as LocalBranch)?.Name, _gitFlowSettings?.HotfixPrefix);

		protected override string OperationWarning => DeleteBranchesCheckBox?.IsChecked == true && SelectedName != null && BranchesComboBox.SelectedItem is LocalBranch branch
			? PreferencesLocalization.FormatCurrent("After merging, Git Flow may delete '{0}' locally and on the remote.", branch.Name)
			: null;

		protected override string GetCommandPreview()
		{
			string hotfix = SelectedName;
			if (hotfix == null) return null;
			return FinishGitFlowHotfixGitCommand.Preview(hotfix,
				DeleteBranchesCheckBox.IsChecked == true);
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
			string hotfix = SelectedName;
			string tagMessage = TagMessageTextBox.Text;
			bool deleteBranches = DeleteBranchesCheckBox.IsChecked.GetValueOrDefault();
			ForkPlusSettings.Default.GitFlowFinishHotfix_DeleteBranches = deleteBranches;
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Finishing {0}...", localBranch.Name));
			_repository.JobQueue.Add(PreferencesLocalization.FormatCurrent("Finish '{0}'", localBranch.Name), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new FinishGitFlowHotfixGitCommand().Execute(_gitModule, hotfix, deleteBranches, tagMessage, monitor);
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
			_allHotfixBranches = _repositoryData.References.LocalBranches.Filter((LocalBranch x) => x.Name.StartsWith(_gitFlowSettings.HotfixPrefix, StringComparison.Ordinal));
			BranchesComboBox.ItemsSource = _allHotfixBranches;
			BranchesComboBox.SelectedItem = _allHotfixBranches.FirstItem((LocalBranch x) => x.Name == _hotfixBranch?.Name);
			DeleteBranchesCheckBox.IsChecked = ForkPlusSettings.Default.GitFlowFinishHotfix_DeleteBranches;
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
