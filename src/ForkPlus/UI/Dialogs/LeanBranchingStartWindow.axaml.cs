using System;
using System.ComponentModel;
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
	public partial class LeanBranchingStartWindow : ForkPlusDialogWindow
	{
		[Null]
		private static string UnfinishedBranchName;

		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly GitModule _module;

		private readonly Branch _mainBranch;

		private readonly LocalBranch[] _localBranches;

		private readonly RepositoryReferences _repositoryReferences;

		protected override bool IsSubmitAllowed
		{
			get
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				string branchName = BranchNameTextBox.Text;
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
				if (_localBranches.AnyItem((LocalBranch x) => string.Equals(x.Name, branchName, StringComparison.OrdinalIgnoreCase)))
				{
					SetStatus(ForkPlusDialogStatus.Warning, string.Format(Translate("Branch '{0}' already exists"), BranchNameTextBox.Text));
					return false;
				}
				return true;
			}
		}

		public LeanBranchingStartWindow(RepositoryUserControl repositoryUserControl, Branch mainBranch)
		{
			InitializeComponent();
			base.DialogTitle = Translate("Start Branch");
			base.DialogDescription = Translate("Use '/' as a path separator to create folders");
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl.GitModule;
			_repositoryReferences = repositoryUserControl.RepositoryData.References;
			_localBranches = _repositoryReferences.LocalBranches;
			_mainBranch = mainBranch;
			GitPointView.Value = mainBranch;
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
			ReferenceTextBox branchNameTextBox = BranchNameTextBox;
			ForkPlus.Git.Reference[] references = _repositoryReferences.Items.CompactMap((ForkPlus.Git.Reference x) => x as Branch);
			branchNameTextBox.SetAutocompleteProvider(new ReferenceNameAutocompleteProvider(references));
			if (UnfinishedBranchName != null)
			{
				BranchNameTextBox.Text = UnfinishedBranchName;
				BranchNameTextBox.SelectAll();
			}
			else
			{
				string recentNewBranchPrefix = repositoryUserControl.GitModule.Settings.RecentNewBranchPrefix;
				if (recentNewBranchPrefix != null)
				{
					BranchNameTextBox.Text = recentNewBranchPrefix;
					BranchNameTextBox.SelectAll();
				}
			}
			UpdateSubmitButtonTitle();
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
			// InitializeComponent 期间 AddCommandPreview 已执行，但此时 BranchNameTextBox 等控件尚未赋值，
			// 导致首次 RefreshCommandPreview 返回 null 折叠了预览。此处补刷一次以显示默认命令。
			RefreshCommandPreview();
		}

		protected override string OperationWarning => DiscardRadioButton?.IsChecked == true
			? PreferencesLocalization.Current("Forced checkout discards local changes to tracked files.")
			: null;

		protected override string GetCommandPreview()
		{
			// LeanBranchingStartWindow 固定 checkout=true，对应 git checkout -b <branch> <mainBranch>
			string branchName = BranchNameTextBox.Text;
			if (string.IsNullOrWhiteSpace(branchName))
			{
				return null;
			}
			var parts = new System.Collections.Generic.List<string> { "git", "checkout", "-b", branchName };
			string startPoint = _mainBranch?.Name;
			if (!string.IsNullOrEmpty(startPoint))
			{
				parts.Add(startPoint);
			}
			parts.Add("--no-track");
			if (DiscardRadioButton.IsChecked == true)
				parts.Add("--force");
			string command = string.Join(" ", parts);
			if (_repositoryUserControl.RepositoryStatus.WorkingDirectoryIsDirty() && StashAndReapplyRadioButton.IsChecked.GetValueOrDefault())
			{
				command = "git stash\n" + command;
			}
			return command;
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
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			Branch mainBranch = _mainBranch;
			bool checkout = true;
			string branchName = BranchNameTextBox.Text;
			string sourceString = _repositoryReferences.ActiveBranch?.Name ?? _repositoryReferences.HeadSha?.ToAbbreviatedString() ?? "";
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
			_repositoryUserControl.JobQueue.Add(string.Format(Translate("Creating branch '{0}'"), branchName), delegate(JobMonitor monitor)
			{
				if (!monitor.IsCanceled && checkout && leaveAsStash)
				{
					GitCommandResult<bool> stashResult = new SaveStashGitCommand().Execute(gitModule, $"Autostash. Switch from '{sourceString}' to '{branchName}' {DateTime.Now}", stageNewFiles: false, monitor);
					if (!stashResult.Succeeded)
					{
						base.Dispatcher.Post(delegate
						{
							Close(GitCommandResult.Failure(stashResult.Error));
						});
						return;
					}
				}
				GitCommandResult result = PerformCreateBranch(checkout, gitModule, mainBranch, branchName, checkoutStashAndReapply, checkoutDiscard, sourceString, submodulesToUpdate, monitor);
				Dispatcher.Post(() => Close(result));
			}, JobFlags.SaveToLog);
		}

		private void BranchName_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void LocalChangesOption_Changed(object sender, RoutedEventArgs e)
		{
			UpdateSubmitButtonTitle();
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
			StashAndReapplyRadioButton.Content = Translate(KeyboardHelper.IsShiftDown ? "Leave as stash" : "Stash and reapply");
		}

		private GitCommandResult PerformCreateBranch(bool checkout, GitModule gitModule, Branch mainBranch, string branchName, StashAndReapply stashAndReapply, bool discardLocalChanges, string sourceString, SubmodulesToUpdate submodulesToUpdate, JobMonitor monitor)
		{
			monitor.SetState(JobMonitorState.InProgress);
			bool createdStash = false;
			if (stashAndReapply == StashAndReapply.Required)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, "Stashing...");
				});
				if (monitor.IsCanceled)
				{
					return GitCommandResult.Failure(new GitCommandError.Cancelled());
				}
				GitCommandResult<bool> gitCommandResult = new SaveStashGitCommand().Execute(gitModule, $"Autostash. Switch from '{sourceString}' to '{branchName}' {DateTime.Now}", stageNewFiles: false, monitor);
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
				SetStatus(ForkPlusDialogStatus.InProgress, Translate("Creating branch..."));
			});
			GitCommandResult gitCommandResult2 = new CreateNewBranchGitCommand().Execute(gitModule, branchName, checkout, mainBranch, monitor, discardLocalChanges);
			if (monitor.IsCanceled)
			{
				return GitCommandResult.Failure(new GitCommandError.Cancelled());
			}
			if (!gitCommandResult2.Succeeded)
			{
				if (gitCommandResult2.Error is GitCommandError.CheckoutLocalChangesWouldBeOverwritten && stashAndReapply == StashAndReapply.Possible)
				{
					return PerformCreateBranch(checkout, gitModule, mainBranch, branchName, StashAndReapply.Required, discardLocalChanges, sourceString, submodulesToUpdate, monitor);
				}
				base.Dispatcher.Post(delegate
				{
					SaveUnfinishedBranchName();
				});
				UpdateSubmodulesIfNeeded(gitModule, submodulesToUpdate, monitor);
				return gitCommandResult2;
			}
			base.Dispatcher.Post(delegate
			{
				ClearUnfinishedBranchName();
				SaveRecentNewBranchPrefix(gitModule, branchName);
			});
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
				SetStatus(ForkPlusDialogStatus.InProgress, "Updating submodules...");
			});
			return new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
		}

		private void UpdateSubmitButtonTitle()
		{
			base.SubmitButtonTitle = Translate(DiscardRadioButton?.IsChecked == true ? "Discard and create" : "Create");
		}

		private void SaveUnfinishedBranchName()
		{
			UnfinishedBranchName = BranchNameTextBox.Text;
		}

		private void ClearUnfinishedBranchName()
		{
			UnfinishedBranchName = null;
		}

		private void SaveRecentNewBranchPrefix(GitModule gitModule, string branchName)
		{
			int num = branchName.LastIndexOf("/");
			if (num != -1)
			{
				gitModule.Settings.RecentNewBranchPrefix = branchName.Substring(0, num + 1);
			}
			else
			{
				gitModule.Settings.RecentNewBranchPrefix = null;
			}
			gitModule.Settings.Save();
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
