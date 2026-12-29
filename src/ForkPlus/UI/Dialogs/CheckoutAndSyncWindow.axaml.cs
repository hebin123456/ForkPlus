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
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class CheckoutAndSyncWindow : ForkPlusDialogWindow
	{
		public class CheckoutSyncOptionComboBoxItem : INotifyPropertyChanged
		{
			public CheckoutActionType? ActionType { get; }

			public string Title { get; }

			public string Description { get; }

			public bool IsSeparator { get; }

			public event PropertyChangedEventHandler PropertyChanged;

			private CheckoutSyncOptionComboBoxItem(string title, string description, CheckoutActionType? actionType, bool isSeparator)
			{
				ActionType = actionType;
				Title = PreferencesLocalization.Current(title);
				Description = description;
				IsSeparator = isSeparator;
			}

			public CheckoutSyncOptionComboBoxItem(string title, string description, CheckoutActionType? actionType)
				: this(title, description, actionType, isSeparator: false)
			{
			}

			public static CheckoutSyncOptionComboBoxItem Separator()
			{
				return new CheckoutSyncOptionComboBoxItem("", "", null, isSeparator: true);
			}
		}

		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly LocalBranch _localBranch;

		private readonly RemoteBranch _remoteBranch;

		private CheckoutActionType? SelectedAction =>
			(CheckoutActionTypeComboBox?.SelectedItem as CheckoutSyncOptionComboBoxItem)?.ActionType;

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && SelectedAction.HasValue;

		protected override string OperationWarning => SelectedAction == CheckoutActionType.Reset
			? PreferencesLocalization.Current("A hard reset moves the branch to the remote commit. Local commits may be lost, and unstashed changes to tracked files will be discarded.")
			: null;

		public CheckoutAndSyncWindow(RepositoryUserControl repositoryUserControl, LocalBranch localBranch, RemoteBranch remoteBranch)
		{
			InitializeComponent();
			_repositoryUserControl = repositoryUserControl;
			_localBranch = localBranch;
			_remoteBranch = remoteBranch;
			CheckoutActionTypeComboBox.ItemsSource = new[]
			{
				new CheckoutSyncOptionComboBoxItem("Checkout", PreferencesLocalization.FormatCurrent("Checkout '{0}'", localBranch.Name), CheckoutActionType.None),
				new CheckoutSyncOptionComboBoxItem("Rebase", PreferencesLocalization.FormatCurrent("Rebase '{0}' onto '{1}'", localBranch.Name, remoteBranch.Name), CheckoutActionType.Rebase),
				new CheckoutSyncOptionComboBoxItem("Merge", PreferencesLocalization.FormatCurrent("Merge '{0}' into '{1}'", remoteBranch.Name, localBranch.Name), CheckoutActionType.Merge),
				new CheckoutSyncOptionComboBoxItem("Reset", PreferencesLocalization.FormatCurrent("Reset (--hard) '{0}' to '{1}'", localBranch.Name, remoteBranch.Name), CheckoutActionType.Reset)
			};
			CheckoutActionTypeComboBox.SelectedIndex = 0;
			DialogTitle = PreferencesLocalization.Current("Checkout Branch");
			DialogDescription = PreferencesLocalization.FormatCurrent("Switch to '{0}' branch", localBranch.Name);
			GitPointView.Value = localBranch;
			AutostashCheckBox.IsChecked = ForkPlusSettings.Default.CheckoutAndSync_StashAndReapply;
			AutostashCheckBox.IsCheckedChanged += (_, _) => RefreshCommandPreview();
			RefreshCommandPreview();
		}

		protected override string GetCommandPreview()
		{
			if (SelectedAction is not { } action || string.IsNullOrEmpty(_localBranch?.Name))
				return null;

			bool stash = AutostashCheckBox.IsChecked == true && _repositoryUserControl.RepositoryStatus?.WorkingDirectoryIsDirty() == true;
			var lines = new System.Collections.Generic.List<string>();
			if (stash) lines.Add("git stash");
			lines.Add("git checkout " + _localBranch.Name);
			switch (action)
			{
				case CheckoutActionType.Rebase:
					lines.Add("git rebase " + _remoteBranch.Name);
					break;
				case CheckoutActionType.Merge:
					lines.Add("git merge " + _remoteBranch.Name);
					break;
				case CheckoutActionType.Reset:
					lines.Add("git reset --hard " + _remoteBranch.Name);
					break;
			}
			if (stash) lines.Add("git stash pop --index");
			return string.Join("\n", lines);
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed || SelectedAction is not { } actionType) return;
			GitModule gitModule = _repositoryUserControl.GitModule;
			RepositoryStatus repositoryStatus = _repositoryUserControl.RepositoryStatus;
			RepositoryData repositoryData = _repositoryUserControl.RepositoryData;
			if (gitModule == null || repositoryStatus == null || repositoryData == null)
				return;

			LocalBranch localBranch = _localBranch;
			RemoteBranch remoteBranch = _remoteBranch;
			if (actionType == CheckoutActionType.Reset &&
				!ProtectedBranchConfirmWindow.Confirm(this, gitModule.Settings.ProtectedBranches, new[] { localBranch.Name }))
				return;

			bool stashAndReapply = AutostashCheckBox.IsChecked.GetValueOrDefault();
			bool workingDirectoryIsDirty = repositoryStatus.WorkingDirectoryIsDirty();
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			ForkPlusSettings.Default.CheckoutAndSync_StashAndReapply = stashAndReapply;
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			_repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Checkout branch '{0}'", localBranch.Name), delegate(JobMonitor monitor)
			{
				bool createdStash = false;
				if (stashAndReapply && workingDirectoryIsDirty && !monitor.IsCanceled)
				{
					Dispatcher.Post(() => SetStatus(ForkPlusDialogStatus.InProgress, "Stashing..."));
					var stashResult = new SaveStashGitCommand().Execute(gitModule, $"Checkout autostash {DateTime.Now}", stageNewFiles: false, monitor);
					if (!stashResult.Succeeded)
					{
						Dispatcher.Post(() => Close(GitCommandResult.Failure(stashResult.Error)));
						return;
					}
					// With only untracked files, stash can succeed without creating an entry.
					createdStash = stashResult.Result;
				}
				if (monitor.IsCanceled)
				{
					Dispatcher.Post(() => Close(GitCommandResult.Failure(new GitCommandError.Cancelled())));
					return;
				}
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, "Checkout...");
				});
				GitCommandResult checkoutResult = new CheckoutBranchGitCommand().Execute(gitModule, localBranch, monitor);
				if (monitor.IsCanceled)
				{
					Dispatcher.Post(() => Close(GitCommandResult.Failure(new GitCommandError.Cancelled())));
					return;
				}
				if (!checkoutResult.Succeeded)
				{
					if (submodulesToUpdate.Length > 0)
					{
						base.Dispatcher.Post(delegate
						{
							SetStatus(ForkPlusDialogStatus.InProgress, "Updating submodules...");
						});
						new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
					}
					base.Dispatcher.Post(delegate
					{
						Close(checkoutResult);
					});
				}
				else
				{
					GitCommandResult actionResult = PerformAction(gitModule, remoteBranch, actionType, repositoryData.References, monitor);
					if (!actionResult.Succeeded)
					{
						if (submodulesToUpdate.Length > 0)
						{
							base.Dispatcher.Post(delegate
							{
								SetStatus(ForkPlusDialogStatus.InProgress, "Updating submodules...");
							});
							new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
						}
						base.Dispatcher.Post(delegate
						{
							Close(actionResult);
						});
					}
					else
					{
						GitCommandResult applyStashResult = GitCommandResult.Success();
						if (createdStash && !monitor.IsCanceled)
						{
							base.Dispatcher.Post(delegate
							{
								SetStatus(ForkPlusDialogStatus.InProgress, "Applying stash...");
							});
							applyStashResult = new ApplyStashGitCommand().Execute(gitModule, "stash@{0}", deleteAfterApply: true, monitor);
						}
						GitCommandResult updateSubmodulesResult = GitCommandResult.Success();
						if (submodulesToUpdate.Length > 0)
						{
							base.Dispatcher.Post(delegate
							{
								SetStatus(ForkPlusDialogStatus.InProgress, "Updating submodules...");
							});
							updateSubmodulesResult = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
							if (!updateSubmodulesResult.Succeeded)
							{
								base.Dispatcher.Post(delegate
								{
									Close(updateSubmodulesResult);
								});
								return;
							}
						}
						base.Dispatcher.Post(delegate
						{
							if (!applyStashResult.Succeeded)
							{
								Close(applyStashResult);
							}
							else if (!updateSubmodulesResult.Succeeded)
							{
								Close(updateSubmodulesResult);
							}
							else
							{
								Close(checkoutResult);
							}
						});
					}
				}
			}, JobFlags.SaveToLog);
		}

		private void CheckoutActionTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			SubmitButtonTitle = SelectedAction switch
			{
				CheckoutActionType.Rebase => PreferencesLocalization.Current("Checkout and Rebase"),
				CheckoutActionType.Merge => PreferencesLocalization.Current("Checkout and Merge"),
				CheckoutActionType.Reset => PreferencesLocalization.Current("Checkout and Reset"),
				_ => PreferencesLocalization.Current("Checkout")
			};
			RefreshCommandPreview();
			UpdateSubmitButton();
		}

		private static GitCommandResult PerformAction(GitModule gitModule, RemoteBranch remoteBranch, CheckoutActionType selectedActionType, RepositoryReferences references, JobMonitor monitor)
		{
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			return selectedActionType switch
			{
				CheckoutActionType.Rebase => new RebaseBranchGitCommand().Execute(gitModule, remoteBranch.Sha.ToString(), rebaseMerges: false, updateRefs: false, monitor), 
				CheckoutActionType.Merge => new MergeGitCommand().Execute(gitModule, remoteBranch, MergeType.FastForward, references, monitor), 
				CheckoutActionType.Reset => new ResetCurrentBranchToRevisionGitCommand().Execute(gitModule, remoteBranch.Sha, BranchResetType.Hard, monitor), 
				_ => GitCommandResult.Success(), 
			};
		}

	}
}
