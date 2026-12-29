using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Helpers;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class TrackRemoteBranchWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly GitModule _module;

		private readonly LocalBranch[] _localBranches;

		private readonly RemoteBranch _remoteBranch;

		protected override string OperationWarning => DiscardRadioButton?.IsChecked == true
			? PreferencesLocalization.Current("Forced checkout discards local changes to tracked files.")
			: null;

		protected override string GetCommandPreview()
		{
			string localName = LocalBranchNameTextBox.Text;
			if (ReferenceNameValidator.Validate(localName) != null)
			{
				return null;
			}
			RemoteBranch remoteBranch = _remoteBranch;
			if (remoteBranch == null)
			{
				return null;
			}
			var parts = new System.Collections.Generic.List<string> { "git", "checkout" };
			if (DiscardRadioButton.IsChecked.GetValueOrDefault())
			{
				parts.Add("--force");
			}
			parts.Add("-b");
			parts.Add(localName);
			parts.Add(remoteBranch.Name);
			parts.Add("--track");
			string command = string.Join(" ", parts);
			if (_repositoryUserControl != null && _repositoryUserControl.RepositoryStatus.WorkingDirectoryIsDirty() && StashAndReapplyRadioButton.IsChecked.GetValueOrDefault())
			{
				command = "git stash\n" + command;
			}
			return command;
		}

		protected override bool IsSubmitAllowed
		{
			get
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				string branchName = LocalBranchNameTextBox.Text;
				if (string.IsNullOrEmpty(branchName))
				{
					return false;
				}
				string text = ReferenceNameValidator.Validate(branchName);
				if (text != null)
				{
					SetStatus(ForkPlusDialogStatus.Warning, text);
					return false;
				}
				if (_localBranches.Any((LocalBranch x) => string.Equals(x.Name, branchName, StringComparison.OrdinalIgnoreCase)))
				{
					SetStatus(ForkPlusDialogStatus.Warning, PreferencesLocalization.FormatCurrent("Branch '{0}' already exists", LocalBranchNameTextBox.Text));
					return false;
				}
				return true;
			}
		}

		public TrackRemoteBranchWindow(RepositoryUserControl repositoryUserControl, LocalBranch[] localBranches, RemoteBranch remoteBranch)
		{
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Track Remote Branch");
			base.DialogDescription = PreferencesLocalization.Current("Create new local branch which tracks remote branch");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Track");
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl.GitModule;
			_localBranches = localBranches;
			_remoteBranch = remoteBranch;
			GitPointView.Value = remoteBranch;
			LocalBranchNameTextBox.Text = _remoteBranch.ShortName;
			bool checkout_StashAndReapply = ForkPlusSettings.Default.Checkout_StashAndReapply;
			StashAndReapplyRadioButton.IsChecked = checkout_StashAndReapply;
			DoNotChangeRadioButton.IsChecked = !checkout_StashAndReapply;
			if (_repositoryUserControl.RepositoryStatus.WorkingDirectoryIsDirty())
			{
				LocalChangesTextBlock.Show();
				LocalChangesOptionsContainer.Show();
			}
			else
			{
				LocalChangesTextBlock.Collapse();
				LocalChangesOptionsContainer.Collapse();
			}
			base.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.LeftShift || e.Key == Key.RightShift)
				{
					OnShiftKeyDown();
				}
			};
			base.KeyUp += delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.LeftShift || e.Key == Key.RightShift)
				{
					OnShiftKeyUp();
				}
			};
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			GitModule gitModule = _repositoryUserControl.GitModule;
			if (gitModule == null || gitModule != _module)
			{
				SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
				return;
			}
			RepositoryReferences repositoryReferences = _repositoryUserControl.RepositoryData?.References;
			if (repositoryReferences == null)
			{
				return;
			}
			string localBranchName = LocalBranchNameTextBox.Text;
			RemoteBranch remoteBranch = _remoteBranch;
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			string sourceString = repositoryReferences.ActiveBranch?.Name ?? repositoryReferences.HeadSha?.ToAbbreviatedString() ?? "";
			StashAndReapply checkoutStashAndReapply;
			bool checkoutDiscard;
			bool leaveAsStash;
			if (StashAndReapplyRadioButton.IsChecked.GetValueOrDefault())
			{
				if (KeyboardHelper.IsShiftDown)
				{
					checkoutStashAndReapply = StashAndReapply.Forbidden;
					checkoutDiscard = false;
					leaveAsStash = true;
				}
				else
				{
					checkoutStashAndReapply = StashAndReapply.Possible;
					checkoutDiscard = false;
					leaveAsStash = false;
				}
			}
			else if (DoNotChangeRadioButton.IsChecked.GetValueOrDefault())
			{
				checkoutStashAndReapply = StashAndReapply.Forbidden;
				checkoutDiscard = false;
				leaveAsStash = false;
			}
			else
			{
				if (!DiscardRadioButton.IsChecked.GetValueOrDefault())
				{
					return;
				}
				checkoutStashAndReapply = StashAndReapply.Forbidden;
				checkoutDiscard = true;
				leaveAsStash = false;
			}
			ForkPlusSettings.Default.Checkout_StashAndReapply = StashAndReapplyRadioButton.IsChecked == true;
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			_repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Track '{0}'", remoteBranch.Name), delegate(JobMonitor monitor)
			{
				if (!monitor.IsCanceled && leaveAsStash)
				{
					GitCommandResult<bool> stashResult = new SaveStashGitCommand().Execute(gitModule, $"Autostash. Switch from '{sourceString}' to '{localBranchName}' {DateTime.Now}", stageNewFiles: false, monitor);
					if (!stashResult.Succeeded)
					{
						base.Dispatcher.Post(delegate
						{
							Close(GitCommandResult.Failure(stashResult.Error));
						});
						return;
					}
				}
				GitCommandResult result = PerformTrackBranch(gitModule, remoteBranch, localBranchName, checkoutStashAndReapply, checkoutDiscard, sourceString, submodulesToUpdate, monitor);
				Dispatcher.Post(() => Close(result));
			}, JobFlags.SaveToLog);
		}

		private void LocalBranchName_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void LocalChangesOption_Changed(object sender, RoutedEventArgs e)
		{
			SubmitButtonTitle = PreferencesLocalization.Current(DiscardRadioButton?.IsChecked == true ? "Discard and track" : "Track");
			RefreshCommandPreview();
		}

		private void OnShiftKeyDown()
		{
			UpdateStashAndReapplyRadioButtonTitle();
		}

		private void OnShiftKeyUp()
		{
			UpdateStashAndReapplyRadioButtonTitle();
		}

		private void UpdateStashAndReapplyRadioButtonTitle()
		{
			StashAndReapplyRadioButton.Content = PreferencesLocalization.Current(KeyboardHelper.IsShiftDown ? "Leave as stash" : "Stash and reapply");
		}

		private GitCommandResult PerformTrackBranch(GitModule gitModule, RemoteBranch remoteBranch, string localBranchName, StashAndReapply stashAndReapply, bool discardLocalChanges, string sourceString, SubmodulesToUpdate submodulesToUpdate, JobMonitor monitor)
		{
			monitor.SetState(JobMonitorState.InProgress);
			bool createdStash = false;
			if (stashAndReapply == StashAndReapply.Required)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Stashing..."));
				});
				if (monitor.IsCanceled)
				{
					return GitCommandResult.Failure(new GitCommandError.Cancelled());
				}
				GitCommandResult<bool> gitCommandResult = new SaveStashGitCommand().Execute(gitModule, $"Autostash. Switch from '{sourceString}' to '{localBranchName}' {DateTime.Now}", stageNewFiles: false, monitor);
				if (!gitCommandResult.Succeeded)
				{
					return GitCommandResult.Failure(gitCommandResult.Error);
				}
				createdStash = gitCommandResult.Result;
			}
			if (monitor.IsCanceled)
			{
				return GitCommandResult.Failure(new GitCommandError.Cancelled());
			}
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Tracking '{0}'...", remoteBranch.Name));
			});
			GitCommandResult gitCommandResult2 = new CreateLocalAndTrackRemoteBranchGitCommand().Execute(gitModule, remoteBranch, localBranchName, monitor, discardLocalChanges);
			if (monitor.IsCanceled)
			{
				return GitCommandResult.Failure(new GitCommandError.Cancelled());
			}
			if (!gitCommandResult2.Succeeded)
			{
				if (gitCommandResult2.Error is GitCommandError.CheckoutLocalChangesWouldBeOverwritten && stashAndReapply == StashAndReapply.Possible)
				{
					monitor.AppendOutputLine(PreferencesLocalization.Current("fork: failed to checkout without overwriting local changes. Trying again with stash and reapply...") + "\n");
					return PerformTrackBranch(gitModule, remoteBranch, localBranchName, StashAndReapply.Required, discardLocalChanges, sourceString, submodulesToUpdate, monitor);
				}
				UpdateSubmodulesIfNeeded(gitModule, submodulesToUpdate, monitor);
				return gitCommandResult2;
			}
			if (createdStash)
			{
				if (monitor.IsCanceled)
				{
					return GitCommandResult.Failure(new GitCommandError.Cancelled());
				}
				GitCommandResult gitCommandResult3 = new ApplyStashGitCommand().Execute(gitModule, "stash@{0}", deleteAfterApply: true, monitor);
				if (!gitCommandResult3.Succeeded)
				{
					UpdateSubmodulesIfNeeded(gitModule, submodulesToUpdate, monitor);
					return gitCommandResult3;
				}
			}
			GitCommandResult gitCommandResult4 = UpdateSubmodulesIfNeeded(gitModule, submodulesToUpdate, monitor);
			if (!gitCommandResult4.Succeeded)
			{
				return gitCommandResult4;
			}
			return gitCommandResult2;
		}

		private GitCommandResult UpdateSubmodulesIfNeeded(GitModule gitModule, SubmodulesToUpdate submodulesToUpdate, JobMonitor monitor)
		{
			if (submodulesToUpdate.Length == 0)
			{
				return GitCommandResult.Success();
			}
			if (monitor.IsCanceled)
			{
				return GitCommandResult.Failure(new GitCommandError.Cancelled());
			}
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Updating submodules..."));
			});
			return new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
		}

	}
}
