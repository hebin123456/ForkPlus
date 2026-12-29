using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class CherryPickWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly Sha[] _applyOrder;

		private readonly Sha[] _firstRevisionParents;

		private bool MergeRevision => _firstRevisionParents is { Length: > 1 };

		private int? Mainline => MergeRevision && RevisionParentComboBox.SelectedIndex >= 0
			? RevisionParentComboBox.SelectedIndex + 1 : null;

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && (!MergeRevision || Mainline.HasValue);

		public CherryPickWindow(RepositoryUserControl repositoryUserControl, Revision[] revisions, Sha[] firstRevisionParents)
		{
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			_repositoryUserControl = repositoryUserControl;
			// The history selection arrives newest first. Preserve the caller's array and
			// use the same oldest-first order for the list, preview, checks and command.
			var ordered = (Revision[])revisions.Clone();
			Array.Reverse(ordered);
			_applyOrder = ordered.Map(x => x.Sha);
			_firstRevisionParents = firstRevisionParents;
			InitializeComponent();
			base.DialogTitle = Translate("Cherry Pick");
			base.DialogDescription = ordered.Length == 1
				? Translate("Apply changes of the individual commit")
				: Translate("Apply the selected commits in the order shown");
			AppendOriginShaCheckBox.IsChecked = ForkPlusSettings.Default.CherryPick_AppendOriginSha;
			if (ordered.SingleItem() != null)
			{
				GitPointTextBlock.Text = Translate("Commit to apply:");
				GitPointsContainer.Collapse();
				RevisionGitPointView.Show();
				RevisionGitPointView.Value = ordered.FirstItem();
				base.SubmitButtonTitle = Translate("Cherry Pick");
			}
			else
			{
				GitPointTextBlock.Text = Translate("Commits to apply:");
				RevisionGitPointView.Collapse();
				GitPointsContainer.Show();
				GitPoints.ItemsSource = ordered;
				base.SubmitButtonTitle = string.Format(Translate("Cherry Pick {0} commits"), ordered.Length);
			}
			CommitCheckBox.IsChecked = true;
			RevisionParentTextBlock.IsVisible = RevisionParentComboBox.IsVisible = MergeRevision;
			if (MergeRevision)
			{
				var parents = new GetRevisionsGitCommand().Execute(gitModule, _firstRevisionParents);
				if (!parents.Succeeded || parents.Result.Length != _firstRevisionParents.Length)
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
				monitor => new CherryPickTestGitCommand().Execute(module, _applyOrder, mainline, monitor),
				result =>
				{
					var status = result.Succeeded ? result.Result : CherryPickTestGitCommand.TestResult.Unknown;
					if (status == CherryPickTestGitCommand.TestResult.Success)
						SetStatus(ForkPlusDialogStatus.Success, "Cherry-pick can be done without conflicts");
					else if (status == CherryPickTestGitCommand.TestResult.Conflict)
						SetStatus(ForkPlusDialogStatus.Warning, "Cherry-pick will cause conflicts");
				});
		}

		private void CommitCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshAppendOriginShaCheckBox();
			RefreshCommandPreview();
		}

		protected override string GetCommandPreview()
		{
			if (_applyOrder == null || _applyOrder.Length == 0)
			{
				return null;
			}
			var parts = new System.Collections.Generic.List<string> { "git", "cherry-pick" };
			bool commit = CommitCheckBox.IsChecked.GetValueOrDefault();
			bool appendOriginSha = AppendOriginShaCheckBox.IsChecked.GetValueOrDefault();
			if (!commit)
			{
				parts.Add("--no-commit");
			}
			if (appendOriginSha)
			{
				parts.Add("-x");
			}
			if (MergeRevision && !Mainline.HasValue) return null;
			if (Mainline is { } parentNumber)
				parts.Add("-m " + parentNumber);
			foreach (Sha sha in _applyOrder)
			{
				parts.Add(sha.ToAbbreviatedString());
			}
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
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			bool commit = CommitCheckBox.IsChecked.GetValueOrDefault();
			bool appendOriginSha = AppendOriginShaCheckBox.IsChecked.GetValueOrDefault();
			int? parentNumber = Mainline;
			ForkPlusSettings.Default.CherryPick_AppendOriginSha = appendOriginSha;
			DisableEditableControls();
			_repositoryUserControl.AddUndoable(Translate("Cherry-pick"), delegate(JobMonitor monitor)
		{
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, Translate("Cherry-picking..."));
			});
			GitCommandResult cherryPickResult = new CherryPickGitCommand().Execute(gitModule, _applyOrder, commit, appendOriginSha, parentNumber, monitor);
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
				if (!cherryPickResult.Succeeded)
				{
					Close(cherryPickResult);
				}
				else if (!updateSubmodulesResult.Succeeded)
				{
					Close(updateSubmodulesResult);
				}
				else
				{
					Close(cherryPickResult);
				}
			});
			return cherryPickResult.Succeeded ? updateSubmodulesResult : cherryPickResult;
		}, JobFlags.SaveToLog);
	}

		private void RefreshAppendOriginShaCheckBox()
		{
			if (CommitCheckBox.IsChecked.GetValueOrDefault())
			{
				AppendOriginShaCheckBox.Enable();
				return;
			}
			AppendOriginShaCheckBox.IsChecked = false;
			AppendOriginShaCheckBox.Disable();
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		private void AppendOriginShaCheckBox_Changed(object sender, RoutedEventArgs e)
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
