using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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
	public partial class ResetBranchWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly Revision _destination;

		[Null]
		private readonly LocalBranch _branch;

		private BranchResetType? SelectedResetType => (ResetTypeCombobox?.SelectedItem as ComboBoxItem)?.Tag as BranchResetType?;

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && SelectedResetType.HasValue;

		protected override string OperationWarning => SelectedResetType == BranchResetType.Hard
			? PreferencesLocalization.Current("A hard reset discards staged and unstaged changes to tracked files.")
			: null;

		protected override string GetCommandPreview()
		{
			string flag = SelectedResetType switch
			{
				BranchResetType.Soft => "--soft",
				BranchResetType.Mixed => "--mixed",
				BranchResetType.Hard => "--hard",
				_ => null
			};
			if (flag == null)
			{
				return null;
			}
			if (_destination == null)
			{
				return null;
			}
			string sha = _destination.Sha.ToAbbreviatedString();
			if (string.IsNullOrEmpty(sha))
			{
				return null;
			}
			return "git reset " + flag + " " + sha;
		}

		public ResetBranchWindow(RepositoryUserControl repositoryUserControl, [Null] LocalBranch activeBranch, Revision destination)
		{
			InitializeComponent();
			// Items are materialized on demand, outside automatic window localization.
			SoftResetTypeText.Text = PreferencesLocalization.Current("Soft");
			MixedResetTypeText.Text = PreferencesLocalization.Current("Mixed");
			HardResetTypeText.Text = PreferencesLocalization.Current("Hard");
			ResetTypeCombobox.SelectedIndex = 1;
			_repositoryUserControl = repositoryUserControl;
			LoseCommitsPreviewSection.RepositoryUserControl = _repositoryUserControl;
			_branch = activeBranch;
			_destination = destination;
			if (activeBranch != null)
			{
				DialogTitle = PreferencesLocalization.Current("Reset Current Branch to Revision");
				DialogDescription = PreferencesLocalization.FormatCurrent("Move the '{0}' branch HEAD to the selected revision", activeBranch.Name);
				ActiveBranchGitPointView.Value = activeBranch;
			}
			else
			{
				DialogTitle = PreferencesLocalization.Current("Reset HEAD to Revision");
				DialogDescription = PreferencesLocalization.Current("Move HEAD to the selected revision");
				ActiveBranchGitPointView.Value = new SymbolicReference("HEAD");
			}
			SubmitButtonTitle = PreferencesLocalization.Current("Reset");
			DestinationGitPointView.Value = _destination;
			RefreshCommandPreview();
			Opened += CheckCommits;
		}

		// All three reset types move the same ref, so the range only needs to be checked once.
		private async void CheckCommits(object sender, EventArgs e)
		{
			var gitModule = _repositoryUserControl?.GitModule;
			if (gitModule == null || _destination == null)
				return;

			string from = _destination.Sha.ToString();
			string to = !string.IsNullOrEmpty(_branch?.FullReference) ? _branch.FullReference : "HEAD";
			await RunOperationCheckAsync(
				monitor => new GetCommitsBetweenGitCommand().Execute(gitModule, from, to, GetCommitsBetweenGitCommand.DefaultLimit, monitor),
				result =>
				{
					if (!result.Succeeded)
					{
						SetStatus(ForkPlusDialogStatus.Warning, "Could not check which commits would be lost");
						return;
					}
					if (result.Result.Count <= 0) return;
					var summary = PreferencesLocalization.FormatCurrent("Resetting will lose {0} commits", result.Result.Count);
					LoseCommitsPreviewSection.SetCommits(summary,
						result.Result.Commits.Map(x => new CommitsPreviewSection.Item(x.Sha, x.Subject, x.FullSha)));
					LoseCommitsPreviewSection.IsVisible = true;
				});
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.Handled || e.KeyModifiers != KeyModifiers.None) return;
			if (e.Key == Key.S)
			{
				ResetTypeCombobox.SelectedIndex = 0;
			}
			else if (e.Key == Key.M)
			{
				ResetTypeCombobox.SelectedIndex = 1;
			}
			else if (e.Key == Key.H)
			{
				ResetTypeCombobox.SelectedIndex = 2;
			}
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed || SelectedResetType is not { } resetType) return;
			GitModule gitModule = _repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			// WS2.4：目标分支受保护 → 提交前拦截（DisableEditableControls 之前，取消时控件仍可用）。
			// 分离头指针（_branch == null）无分支名可匹配，不拦截。
			if (_branch != null && !ProtectedBranchConfirmWindow.Confirm(this, gitModule.Settings.ProtectedBranches, new string[1] { _branch.Name }))
			{
				return;
			}
			string branchName = _branch?.Name ?? "HEAD";
			Sha destinationSha = _destination.Sha;
			string resetTypeName = GetResetTypeName(resetType);
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			DisableEditableControls();
			_repositoryUserControl.AddUndoable(PreferencesLocalization.FormatCurrent("Reset '{0}' ({1})", branchName, resetTypeName), delegate(JobMonitor monitor)
		{
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, "Resetting '" + branchName + "'...");
			});
			GitCommandResult resetBranchResult = new ResetCurrentBranchToRevisionGitCommand().Execute(gitModule, destinationSha, resetType, monitor);
			GitCommandResult updateSubmodulesResult = GitCommandResult.Success();
			if (submodulesToUpdate.Length > 0 && resetType == BranchResetType.Hard)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, "Updating submodules...");
				});
				updateSubmodulesResult = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
			}
			base.Dispatcher.Post(delegate
			{
				if (!resetBranchResult.Succeeded)
				{
					Close(resetBranchResult);
				}
				else if (!updateSubmodulesResult.Succeeded)
				{
					Close(updateSubmodulesResult);
				}
				else
				{
					Close(resetBranchResult);
				}
			});
			// 返回最终结果，让 AddUndoable 据此决定是否取消快照
			return resetBranchResult.Succeeded ? updateSubmodulesResult : resetBranchResult;
		});
	}

		private void ResetTypeCombobox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			ResetDescriptionText.Text = SelectedResetType switch
			{
				BranchResetType.Soft => PreferencesLocalization.Current("Keep all changes. Stage differences"),
				BranchResetType.Mixed => PreferencesLocalization.Current("Keep all changes. Unstage differences"),
				BranchResetType.Hard => PreferencesLocalization.Current("Reset the index and working tree to this commit"),
				_ => null
			};
			RefreshCommandPreview();
			UpdateSubmitButton();
		}

		public static string GetResetTypeName(BranchResetType resetType)
		{
			return resetType switch
			{
				BranchResetType.Mixed => "mixed", 
				BranchResetType.Hard => "hard", 
				BranchResetType.Soft => "soft", 
				_ => throw new Exception("Cannot reach here"), 
			};
		}

	}
}
