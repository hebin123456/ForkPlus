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
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class RevertRevisionWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly Revision _revision;

		private readonly Sha[] _revisionParents;

		private bool MergeRevision => _revisionParents is { Length: > 1 };

		private int? Mainline => MergeRevision && RevisionParentComboBox.SelectedIndex >= 0
			? RevisionParentComboBox.SelectedIndex + 1 : null;

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && (!MergeRevision || Mainline.HasValue);

		public RevertRevisionWindow(RepositoryUserControl repositoryUserControl, Revision revision, Sha[] revisionParents)
		{
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			_repositoryUserControl = repositoryUserControl;
			_revision = revision;
			_revisionParents = revisionParents;
			InitializeComponent();
			base.DialogTitle = Translate("Revert");
			base.DialogDescription = Translate("Revert changes of the individual commit");
			base.SubmitButtonTitle = Translate("Revert");
			RevisionGitPointView.Value = revision;
			CommitCheckBox.IsChecked = true;
			RevisionParentTextBlock.IsVisible = RevisionParentComboBox.IsVisible = MergeRevision;
			if (MergeRevision)
			{
				var parents = new GetRevisionsGitCommand().Execute(gitModule, _revisionParents);
				if (!parents.Succeeded || parents.Result.Length != _revisionParents.Length)
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Could not load parent commits");
					return;
				}
				RevisionParentComboBox.ItemsSource = parents.Result;
				RevisionParentComboBox.SelectedIndex = 0;
			}
			UpdateSubmitButton();
			Opened += (_, _) => RefreshConflictCheck();
		}

		private void RefreshConflictCheck()
		{
			if (!IsVisible) return;
			var module = _repositoryUserControl.GitModule;
			int? mainline = Mainline;
			if (module == null || (MergeRevision && !mainline.HasValue))
			{
				CancelOperationCheck();
				SetStatus(ForkPlusDialogStatus.None, null);
				return;
			}

			_ = RunOperationCheckAsync(
				monitor => new RevertTestGitCommand().Execute(module, _revision.Sha, mainline, monitor),
				result =>
				{
					var status = result.Succeeded ? result.Result : RevertTestGitCommand.TestResult.Unknown;
					if (status == RevertTestGitCommand.TestResult.Success)
						SetStatus(ForkPlusDialogStatus.Success, "Revert can be done without conflicts");
					else if (status == RevertTestGitCommand.TestResult.Conflict)
						SetStatus(ForkPlusDialogStatus.Warning, "Revert will cause conflicts");
				});
		}

		protected override string GetCommandPreview()
		{
			if (_revision == null)
			{
				return null;
			}
			var parts = new System.Collections.Generic.List<string> { "git", "revert" };
			bool commit = CommitCheckBox.IsChecked.GetValueOrDefault();
			if (!commit)
			{
				parts.Add("--no-commit");
			}
			if (MergeRevision && !Mainline.HasValue) return null;
			if (Mainline is { } parentNumber)
				parts.Add("-m " + parentNumber);
			parts.Add(_revision.Sha.ToAbbreviatedString());
			return string.Join(" ", parts);
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			GitModule gitModule = _repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			Sha shaToRevert = _revision.Sha;
			bool commit = CommitCheckBox.IsChecked.GetValueOrDefault();
			int? parentNumber = Mainline;
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			DisableEditableControls();
			_repositoryUserControl.AddUndoable(string.Format(Translate("Revert '{0}'"), shaToRevert.ToAbbreviatedString()), delegate(JobMonitor monitor)
		{
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, Translate("Reverting..."));
			});
			GitCommandResult revertResult = new RevertCommitGitCommand().Execute(gitModule, shaToRevert, commit, parentNumber, monitor);
			GitCommandResult updateSubmodulesResult = GitCommandResult.Success();
			if (submodulesToUpdate.Length > 0)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, "Updating submodules...");
				});
				updateSubmodulesResult = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
			}
			base.Dispatcher.Post(delegate
			{
				if (!revertResult.Succeeded)
				{
					Close(revertResult);
				}
				else if (!updateSubmodulesResult.Succeeded)
				{
					Close(updateSubmodulesResult);
				}
				else
				{
					Close(revertResult);
				}
			});
			return revertResult.Succeeded ? updateSubmodulesResult : revertResult;
		}, JobFlags.SaveToLog);
	}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		private void CommitCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshCommandPreview();
		}

		private void RevisionParentComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			RefreshCommandPreview();
			RefreshConflictCheck();
			UpdateSubmitButton();
		}

	}
}
