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
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class RebaseBranchWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly LocalBranch _source;

		private readonly IGitPoint _destination;

		private bool _rebaseContainsLocalBranches;
		private bool _baseChecked;

		protected override bool IsSubmitAllowed => _baseChecked && base.IsSubmitAllowed;

		public RebaseBranchWindow(RepositoryUserControl repositoryUserControl, LocalBranch source, IGitPoint destination)
		{
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Rebase");
			base.DialogDescription = PreferencesLocalization.Current("Copy commits from one branch to another");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Rebase");
			_repositoryUserControl = repositoryUserControl;
			_source = source;
			_destination = destination;
			SourceGitPointView.Value = source;
			DestinationGitPointView.Value = destination;
			AutostashCheckBox.IsChecked = ForkPlusSettings.Default.RebaseAutostash;
			UpdateRefsCheckBox.IsChecked = ForkPlusSettings.Default.RebaseUpdateRefs;
			UpdateRefsCheckBox.IsVisible = LocalBranchesListBox.IsVisible = false;
			RefreshCommandPreview();
			Opened += CheckRebase;
		}

		private async void CheckRebase(object sender, EventArgs e)
		{
			var module = _repositoryUserControl.GitModule;
			if (module == null || GetSha(_destination) is not { } destinationSha)
			{
				Close(GitCommandResult.Failure(new GitCommandError.GenericError("Cannot get destination sha for rebase")));
				return;
			}

			string destinationName = _destination.ObjectName;
			await RunOperationCheckAsync(monitor =>
			{
				var mergeBase = new GetMergeBaseGitCommand().Execute(module, _source.Sha, destinationSha, monitor);
				var preview = mergeBase.Succeeded
					? new RebaseTestGitCommand().Preview(module, mergeBase.Result, _source, destinationName, monitor)
					: null;
				return (mergeBase, preview);
			}, result =>
			{
				if (!result.mergeBase.Succeeded)
				{
					Close(GitCommandResult.Failure(result.mergeBase.Error));
					return;
				}

				// RevisionStorage is owned by the repository view. Only traverse it on the UI thread.
				var data = _repositoryUserControl.RepositoryData;
				if (data == null || module != _repositoryUserControl.GitModule)
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
					return;
				}
				var localBranches = GetLocalBranchesInRange(data.RevisionStorage, data.References, _source.Sha, result.mergeBase.Result);
				_rebaseContainsLocalBranches = localBranches.Count > 0;
				if (_rebaseContainsLocalBranches)
				{
					UpdateRefsCheckBox.IsVisible = GitCapabilities.SupportsUpdateRefs();
					LocalBranchesListBox.ItemsSource = localBranches.ConvertAll(branch => branch.Name);
				}
				RefreshBranchesListVisibility();
				RefreshCommandPreview();
				_baseChecked = true;
				UpdateSubmitButton();

				if (!result.preview.Succeeded)
					SetStatus(ForkPlusDialogStatus.Warning, "Preview unavailable");
				else if (result.preview.Result == RebaseTestGitCommand.TestResult.Success)
					SetStatus(ForkPlusDialogStatus.Success, "Rebase can be done without conflicts");
				else if (result.preview.Result == RebaseTestGitCommand.TestResult.Conflict)
					SetStatus(ForkPlusDialogStatus.Warning, "Rebase will cause conflicts");
			});
		}

		protected override string GetCommandPreview()
		{
			if (_destination == null)
			{
				return null;
			}
			var parts = new System.Collections.Generic.List<string> { "git", "rebase" };
			// 与 RebaseBranchGitCommand 的能力判定一致：老 git 上开关已隐藏，此处再兜底
			// 拦截"隐藏前已勾选"的残留状态，保证预览不出现实际不会执行的选项。
			bool updateRefs = _rebaseContainsLocalBranches && UpdateRefsCheckBox.IsChecked.GetValueOrDefault() && GitCapabilities.SupportsUpdateRefs();
			bool autostash = AutostashCheckBox.IsChecked.GetValueOrDefault();
			if (updateRefs)
			{
				parts.Add("--update-refs");
			}
			if (autostash)
			{
				parts.Add("--autostash");
			}
			parts.Add(_destination.ObjectName);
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
			RepositoryStatus repositoryStatus = _repositoryUserControl.RepositoryStatus;
			if (repositoryStatus == null)
			{
				return;
			}
			LocalBranch source = _source;
			IGitPoint destination = _destination;
			bool workingDirectoryIsDirty = repositoryStatus.WorkingDirectoryIsDirty();
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			// 与预览同源判定（GetCommandPreview）：老 git 不支持 --update-refs 时恒 false，
			// RebaseBranchGitCommand 内亦有兜底。
			bool updateRefs = _rebaseContainsLocalBranches && UpdateRefsCheckBox.IsChecked.GetValueOrDefault() && GitCapabilities.SupportsUpdateRefs();
			bool stashAndReapply = AutostashCheckBox.IsChecked.GetValueOrDefault();
			ForkPlusSettings.Default.RebaseAutostash = stashAndReapply;
			ForkPlusSettings.Default.RebaseUpdateRefs = UpdateRefsCheckBox.IsChecked.GetValueOrDefault();
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			_repositoryUserControl.AddUndoable(PreferencesLocalization.FormatCurrent("Rebase '{0}' onto '{1}'", source.Name, destination.FriendlyName), delegate(JobMonitor monitor)
		{
			bool createdStash = false;
			if (stashAndReapply && workingDirectoryIsDirty)
			{
				monitor.Update(10.0, PreferencesLocalization.Current("Stashing..."));
				GitCommandResult<bool> stashResult = new SaveStashGitCommand().Execute(gitModule, $"Rebase autostash {DateTime.Now}", stageNewFiles: false, monitor);
				if (!stashResult.Succeeded)
				{
					GitCommandResult stashFail = GitCommandResult.Failure(stashResult.Error);
					base.Dispatcher.Post(delegate
					{
						Close(stashFail);
					});
					return stashFail;
				}
				createdStash = stashResult.Result;
			}
			if (!source.IsActive)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Checkout..."));
				});
				GitCommandResult checkoutResult = new CheckoutBranchGitCommand().Execute(gitModule, source, monitor);
				if (!checkoutResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						Close(checkoutResult);
					});
					return checkoutResult;
				}
			}
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Rebasing..."));
			});
			GitCommandResult rebaseBranchResult = new RebaseBranchGitCommand().Execute(gitModule, destination.ObjectName, rebaseMerges: false, updateRefs, monitor);
			if (!rebaseBranchResult.Succeeded)
			{
				if (submodulesToUpdate.Length > 0)
				{
					base.Dispatcher.Post(delegate
					{
						SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Updating submodules..."));
					});
					new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
				}
				base.Dispatcher.Post(delegate
				{
					Close(rebaseBranchResult);
				});
				return rebaseBranchResult;
			}
			GitCommandResult applyStashResult = GitCommandResult.Success();
			if (createdStash && !monitor.IsCanceled)
			{
				monitor.Update(10.0, PreferencesLocalization.Current("Applying stash..."));
				applyStashResult = new ApplyStashGitCommand().Execute(gitModule, "stash@{0}", deleteAfterApply: true, monitor);
			}
			GitCommandResult updateSubmodulesResult = GitCommandResult.Success();
			if (submodulesToUpdate.Length > 0)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Updating submodules..."));
				});
				updateSubmodulesResult = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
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
					Close(rebaseBranchResult);
				}
			});
			return applyStashResult.Succeeded
				? (updateSubmodulesResult.Succeeded ? rebaseBranchResult : updateSubmodulesResult)
				: applyStashResult;
		}, JobFlags.SaveToLog);
	}

		private static Sha? GetSha(IGitPoint gitPoint)
		{
			if (gitPoint is Revision revision)
			{
				return revision.Sha;
			}
			if (gitPoint is ForkPlus.Git.Reference reference)
			{
				return reference.Sha;
			}
			return null;
		}

		private static List<LocalBranch> GetLocalBranchesInRange(RevisionStorage revisionStorage, RepositoryReferences references, Sha start, Sha end)
		{
			List<LocalBranch> list = new List<LocalBranch>();
			if (start == end) return list;
			var pending = new HashSet<Sha> { start };
			HandleEnumerator enumerator = revisionStorage.GetEnumerator();
			while (pending.Count > 0 && enumerator.MoveNext())
			{
				RevisionStorage.Handle current = enumerator.Current;
				Sha sha = revisionStorage.GetSha(current);
				if (sha == end)
				{
					break;
				}
				if (!pending.Remove(sha))
				{
					continue;
				}
				if (sha != start && references.ReferencesBySha.TryGetValue(sha, out var value))
				{
					int[] array = value;
					foreach (int num in array)
					{
						if (references.Items[num] is LocalBranch { IsActive: false } localBranch)
						{
							list.Add(localBranch);
						}
					}
				}
				var enumerator2 = revisionStorage.GetParents(current).GetEnumerator();
				while (enumerator2.MoveNext())
				{
					Sha current2 = enumerator2.Current;
					pending.Add(current2);
				}
			}
			return list;
		}

		private void UpdateRefsCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshBranchesListVisibility();
			RefreshCommandPreview();
		}

		private void AutostashCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshCommandPreview();
		}

		private void RefreshBranchesListVisibility()
		{
			if (_rebaseContainsLocalBranches && UpdateRefsCheckBox.IsChecked.GetValueOrDefault())
			{
				LocalBranchesListBox.IsVisible = true;
			}
			else
			{
				LocalBranchesListBox.IsVisible = false;
			}
		}

	}
}
