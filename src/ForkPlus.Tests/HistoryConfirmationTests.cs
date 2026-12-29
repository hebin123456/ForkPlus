using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.WpfCompat;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class HistoryConfirmationTests
	{
		[Fact]
		public void CheckoutAndSync_HasFourLocalizedActionsAndClearsTheLastHardReset()
		{
			WithRepository((control, path) =>
			{
				var dialog = CreateSync(control);
				Check(dialog, footer =>
				{
					var options = dialog.CheckoutActionTypeComboBox;
					var items = options.ItemsSource.Cast<CheckoutAndSyncWindow.CheckoutSyncOptionComboBoxItem>().ToArray();
					Assert.Equal(Enum.GetValues<CheckoutActionType>(), items.Select(x => x.ActionType.Value));
					Assert.All(items, item =>
					{
						Assert.False(item.IsSeparator);
						Assert.False(string.IsNullOrWhiteSpace(item.Title));
						Assert.Contains("feature/one", item.Description);
					});
					Assert.Equal("检出", items[0].Title);
					Assert.Equal(0, options.SelectedIndex);
					Assert.Equal("git checkout feature/one", Preview(dialog));
					options.SelectedIndex = 3;
					Dispatcher.UIThread.RunJobs();
					Assert.Contains("硬重置", dialog.SelectedOptionDescription.Text);
					Assert.Contains("origin/feature/one", dialog.SelectedOptionDescription.Text);
					Assert.Contains("git reset --hard origin/feature/one", Preview(dialog));
					Assert.True(dialog.Classes.Contains("operationRisk"));
					Assert.True(footer.SubmitButton.IsEnabled);

					options.SelectedIndex = -1;
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.False(dialog.Classes.Contains("operationRisk"));
					Assert.Equal("", Preview(dialog));
					options.SelectedIndex = 1;
					Assert.True(footer.SubmitButton.IsEnabled);
					Assert.Contains("git rebase origin/feature/one", Preview(dialog));
					Assert.DoesNotContain("--hard", Preview(dialog));
					UiClick.Click(footer.CancelButton);
					Assert.Equal("main", TestRepoFactory.GitOutput(path, "branch --show-current").Trim());
				});
			});
		}

		[Fact]
		public void Merge_OnlyOffersRealOptionsAndShowsTheFlagsThatWillRun()
		{
			WithRepository((control, _) =>
			{
				var refs = control.RepositoryData.References;
				var dialog = new MergeBranchWindow(control, Feature(refs), refs.ActiveBranch);
				Check(dialog, footer =>
				{
					var items = dialog.MergeTypeComboBox.ItemsSource.Cast<MergeBranchWindow.MergeOptionComboBoxItem>().ToArray();
					Assert.Equal(4, items.Length);
					Assert.All(items, item =>
					{
						Assert.False(item.IsSeparator);
						Assert.False(string.IsNullOrWhiteSpace(item.Title));
						Assert.False(string.IsNullOrWhiteSpace(item.Description));
					});
					Assert.True(UiClick.WaitFor(() => footer.SubmitButton.IsEnabled));
					dialog.MergeTypeComboBox.SelectedItem = items.Single(x => x.MergeType == MergeType.NoCommit);
					Dispatcher.UIThread.RunJobs();
					Assert.Contains("检查变更", dialog.SelectedOptionDescription.Text);
					Assert.Equal("git merge --no-ff --no-commit feature/one", Preview(dialog));
					dialog.MergeTypeComboBox.SelectedIndex = -1;
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.Empty(Preview(dialog));
					dialog.MergeTypeComboBox.SelectedIndex = 0;
					Assert.True(footer.SubmitButton.IsEnabled);
					Assert.Equal("git merge feature/one", Preview(dialog));
				});
			});
		}

		[Fact]
		public void Reset_DefaultIsMixedAndOnlyExplicitHardResetRaisesTheWarning()
		{
			WithRepository((control, _) =>
			{
				var refs = control.RepositoryData.References;
				var revision = new GetRevisionsGitCommand().Execute(control.GitModule, new[] { Feature(refs).Sha }).Result.Single();
				var dialog = new ResetBranchWindow(control, refs.ActiveBranch, revision);
				Check(dialog, footer =>
				{
					Assert.True(UiClick.WaitFor(() => !dialog.IsOperationInProgress));
					Assert.Equal(1, dialog.ResetTypeCombobox.SelectedIndex);
					Assert.Contains("--mixed", Preview(dialog));
					Assert.False(dialog.Classes.Contains("operationRisk"));
					dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.H, KeyModifiers = KeyModifiers.Control });
					Assert.Equal(1, dialog.ResetTypeCombobox.SelectedIndex);
					dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.H });
					Assert.Contains("--hard", Preview(dialog));
					Assert.True(dialog.Classes.Contains("operationRisk"));
					Assert.Contains("工作区", dialog.ResetDescriptionText.Text);
					dialog.ResetTypeCombobox.SelectedIndex = -1;
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.Empty(Preview(dialog));
					Assert.False(dialog.Classes.Contains("operationRisk"));
					dialog.ResetTypeCombobox.SelectedIndex = 0;
					Assert.Contains("--soft", Preview(dialog));
					Assert.True(footer.SubmitButton.IsEnabled);
				});
			});
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void Checkout_DiscardRequiresAVisibleWarningAndCancelPreservesTheWorktree(bool revision)
		{
			WithRepository((control, path) =>
			{
				Assert.True(UiClick.WaitFor(() => control.RepositoryStatus.WorkingDirectoryIsDirty()));
				var feature = Feature(control.RepositoryData.References);
				ForkPlusDialogWindow dialog = revision
					? new CheckoutRevisionWindow(control, feature, feature.Sha)
					: new CheckoutBranchWindow(control, feature, null);
				Check(dialog, footer =>
				{
					var discard = UiClick.Find<RadioButton>(dialog, "DiscardRadioButton");
					Assert.True(discard.IsEffectivelyVisible);
					discard.IsChecked = true;
					Assert.Contains("--force", Preview(dialog));
					Assert.True(dialog.Classes.Contains("operationRisk"));
					UiClick.Find<RadioButton>(dialog, "DoNotChangeRadioButton").IsChecked = true;
					Assert.DoesNotContain("--force", Preview(dialog));
					Assert.False(dialog.Classes.Contains("operationRisk"));
					UiClick.Click(footer.CancelButton);
					Assert.Contains("unsaved", File.ReadAllText(Path.Combine(path, "main.txt")));
				});
			}, dirty: true);
		}

		[Fact]
		public void Checkout_FastForwardIncludesTheSelectedRemoteInItsPreview()
		{
			WithRepository((control, _) =>
			{
				var refs = control.RepositoryData.References;
				var target = refs.RemoteBranches.Single(b => b.ShortName == "feature/one");
				var dialog = new CheckoutBranchWindow(control, Feature(refs), target);
				Check(dialog, footer =>
				{
					Assert.True(dialog.FastForwardGitPointView.IsVisible);
					Assert.Equal("git checkout feature/one\ngit merge --ff-only refs/remotes/origin/feature/one", Preview(dialog));
					UiClick.Click(footer.CancelButton);
				});
			});
		}

		[Fact]
		public void CheckoutAndSync_StaleDirtyStatusDoesNotPopAnUnrelatedStash()
		{
			WithRepository((control, path) =>
			{
				Assert.True(UiClick.WaitFor(() => control.RepositoryStatus.WorkingDirectoryIsDirty()));
				var settings = ForkPlusSettings.Default;
				bool original = settings.CheckoutAndSync_StashAndReapply;
				var dialog = CreateSync(control);
				try
				{
					Check(dialog, footer =>
					{
						dialog.AutostashCheckBox.IsChecked = true;
						Assert.Contains("git stash", Preview(dialog));
						// A second tool saves the edits before the client's next status refresh.
						TestRepoFactory.GitOutput(path, "stash push -q -m external");
						string previous = TestRepoFactory.GitOutput(path, "rev-parse refs/stash").Trim();
						Assert.True(control.RepositoryStatus.WorkingDirectoryIsDirty());
						UiClick.Click(footer.SubmitButton);
						Assert.True(UiClick.WaitFor(() => !dialog.IsVisible));
						Assert.True(dialog.GitResult.Succeeded);
						Assert.Equal("feature/one", TestRepoFactory.GitOutput(path, "branch --show-current").Trim());
						Assert.Equal(previous, TestRepoFactory.GitOutput(path, "rev-parse refs/stash").Trim());
						Assert.Empty(TestRepoFactory.GitOutput(path, "status --porcelain").Trim());
					});
				}
				finally
				{
					settings.CheckoutAndSync_StashAndReapply = original;
					settings.Save();
				}
			}, dirty: true);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void MergeCommit_ConflictCheckAndCommandFollowTheSelectedMainline(bool cherryPick)
		{
			WithRepository((control, path) =>
			{
				Sha ReadSha(string rev)
				{
					Assert.True(Sha.TryParse(TestRepoFactory.GitOutput(path, "rev-parse " + rev).Trim(), out var sha));
					return sha;
				}

				var merge = new GetRevisionsGitCommand().Execute(control.GitModule, new[] { ReadSha("HEAD~1") }).Result.Single();
				var parents = new[] { ReadSha("HEAD~1^1"), ReadSha("HEAD~1^2") };
				ForkPlusDialogWindow dialog = cherryPick
					? new CherryPickWindow(control, new[] { merge }, parents)
					: new RevertRevisionWindow(control, merge, parents);
				Check(dialog, footer =>
				{
					var options = UiClick.Find<ComboBox>(dialog, "RevisionParentComboBox");
					Assert.True(UiClick.WaitFor(() => footer.SubmitButton.IsEnabled));
					string operation = cherryPick ? "Cherry-pick" : "Revert";
					Assert.Equal(E2eMainWindowHarness.Tr(operation + " can be done without conflicts"), footer.StatusMessageTextBlock.Text);
					Assert.Contains("-m 1", Preview(dialog));
					options.SelectedIndex = 1;
					options.SelectedIndex = 0;
					options.SelectedIndex = 1;
					Assert.True(UiClick.WaitFor(() => footer.SubmitButton.IsEnabled));
					Assert.Contains("-m 2", Preview(dialog));
					Assert.Equal(E2eMainWindowHarness.Tr(operation + " will cause conflicts"), footer.StatusMessageTextBlock.Text);

					options.SelectedIndex = 0;
					options.SelectedIndex = -1;
					Dispatcher.UIThread.RunJobs();
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.False(footer.StatusMessageTextBlock.IsVisible);
					Assert.Empty(Preview(dialog));
					options.SelectedIndex = 0;
					Assert.True(UiClick.WaitFor(() => footer.SubmitButton.IsEnabled));
					Assert.Contains("-m 1", Preview(dialog));
					Assert.Equal(E2eMainWindowHarness.Tr(operation + " can be done without conflicts"), footer.StatusMessageTextBlock.Text);
				});
			}, merge: true);
		}

		[Fact]
		public void CancelledResultDismissesTheModalWithoutApprovingTheOperation()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var dialog = new PreviewDialog();
				Task worker = null;
				Dispatcher.UIThread.Post(() =>
				{
					worker = Task.Run(() => dialog.Complete(GitCommandResult.Failure(new GitCommandError.Cancelled())));
					DispatcherTimer.RunOnce(() => { if (dialog.IsVisible) dialog.Close(); }, TimeSpan.FromSeconds(5));
				}, DispatcherPriority.Background);
				Assert.False(dialog.ShowDialog() == true);
				Assert.True(UiClick.WaitFor(() => worker?.IsCompletedSuccessfully == true));
				Assert.IsType<GitCommandError.Cancelled>(dialog.GitResult?.Error);
			});
		}

		[Fact]
		public void MissingTrackingTargetRequiresAnExplicitChoice()
		{
			WithRepository((control, _) =>
			{
				var refs = control.RepositoryData.References;
				var main = refs.ActiveBranch;
				var missing = new LocalBranch(main.Sha, main.FullReference, main.Name, true,
					"refs/remotes/origin/gone", main.CommitterDate);
				var dialog = new ChangeRemoteTrackingWindow(control, control.GitModule, missing, refs);
				Check(dialog, footer =>
				{
					Assert.Null(dialog.RemoteBranchesComboBox.SelectedItem);
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.True(footer.StatusMessageTextBlock.IsVisible);
					Assert.DoesNotContain(UiClick.FindAll<TextBlock>(dialog),
						text => text.Name == "CommandPreviewTextBlock" && text.IsEffectivelyVisible);
					Assert.False(dialog.NoTrackingHint.IsVisible);
					var rows = dialog.RemoteBranchesComboBox.ItemsSource.OfType<ChangeRemoteTrackingWindow.RemoteBranchItem>();
					dialog.RemoteBranchesComboBox.SelectedItem = rows.Single(x => x.RemoteBranch != null);
					Dispatcher.UIThread.RunJobs();
					Assert.True(footer.SubmitButton.IsEnabled);
					Assert.False(footer.StatusMessageTextBlock.IsVisible);
					Assert.Contains("--set-upstream-to", Preview(dialog));
				});
			});
		}

		[Fact]
		public void ActiveBranchCannotBeCheckedOutTwiceEvenWithoutLinkedWorktrees()
		{
			WithRepository((control, _) =>
			{
				var active = control.RepositoryData.References.ActiveBranch;
				var dialog = new CheckoutBranchAsWorktreeWindow(control, active);
				Check(dialog, footer =>
				{
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.True(footer.StatusMessageTextBlock.IsVisible);
					Assert.Contains(control.GitModule.Path, footer.StatusMessageTextBlock.Text);
					Assert.True(dialog.PathTextBox.IsReadOnly);
					Assert.Equal(control.GitModule.Path, dialog.PathTextBox.Text);
					Assert.False(dialog.BrowseButton.IsVisible);
					Assert.DoesNotContain(UiClick.FindAll<TextBlock>(dialog),
						text => text.Name == "CommandPreviewTextBlock" && text.IsEffectivelyVisible);
				});
			});
		}

		[Fact]
		public void EmptySnapshotExplainsWhyThereIsNothingToStore()
		{
			WithRepository((control, path) =>
			{
				var result = new SaveWorkingDirectoryAsStashGitCommand().Execute(control.GitModule,
					"empty", true, "main", new JobMonitor());
				Assert.False(result.Succeeded);
				Assert.Equal(E2eMainWindowHarness.Tr("There are no changes to save in a snapshot."), result.Error.FriendlyDescription);
				Assert.Empty(TestRepoFactory.GitOutput(path, "stash list").Trim());
			});
		}

		[Fact]
		public void CreatingABranchWithoutCheckoutClearsTheDiscardWarningAndFlag()
		{
			WithRepository((control, _) =>
			{
				var refs = control.RepositoryData.References;
				var dialog = new CreateBranchWindow(control, refs, refs.ActiveBranch);
				Check(dialog, footer =>
				{
					dialog.BranchNameTextBox.Text = "scratch";
					dialog.CheckoutAfterCreateCheckBox.IsChecked = true;
					dialog.DiscardRadioButton.IsChecked = true;
					Dispatcher.UIThread.RunJobs();
					Assert.True(dialog.Classes.Contains("operationRisk"));
					Assert.Contains("--force", Preview(dialog));
					Assert.Equal(E2eMainWindowHarness.Tr("Discard and create"), UiClick.ContentText(footer.SubmitButton));
					dialog.CheckoutAfterCreateCheckBox.IsChecked = false;
					Dispatcher.UIThread.RunJobs();
					Assert.False(dialog.Classes.Contains("operationRisk"));
					Assert.False(dialog.LocalChangesOptionsContainer.IsVisible);
					Assert.DoesNotContain("--force", Preview(dialog));
					Assert.Equal(E2eMainWindowHarness.Tr("Create"), UiClick.ContentText(footer.SubmitButton));
				});
			}, dirty: true);
		}

		[Fact]
		public void TrackingAnExistingRemoteWarnsBeforeDiscardAndLeavesFilesAloneOnCancel()
		{
			WithRepository((control, path) =>
			{
				var refs = control.RepositoryData.References;
				var dialog = new TrackRemoteBranchWindow(control, refs.LocalBranches, refs.RemoteBranches.Single());
				Check(dialog, footer =>
				{
					dialog.LocalBranchNameTextBox.Text = "new-search";
					Dispatcher.UIThread.RunJobs();
					dialog.DiscardRadioButton.IsChecked = true;
					Dispatcher.UIThread.RunJobs();
					Assert.True(dialog.Classes.Contains("operationRisk"));
					Assert.Contains("--force", Preview(dialog));
					Assert.Contains("--track", Preview(dialog));
					UiClick.Click(footer.CancelButton);
				});
				Assert.Contains("unsaved", File.ReadAllText(Path.Combine(path, "main.txt")));
				Assert.Empty(TestRepoFactory.GitOutput(path, "branch --list new-search").Trim());
			}, dirty: true);
		}

		[Fact]
		public void RenamingUpstreamShowsTheAffectedRefAndRestoresLocalOnlyPreview()
		{
			WithRepository((control, _) =>
			{
				var refs = control.RepositoryData.References;
				var source = Feature(refs);
				var tracked = new LocalBranch(source.Sha, source.FullReference, source.Name, false,
					"refs/remotes/origin/feature/one", source.CommitterDate);
				var dialog = new RenameLocalBranchWindow(control, control.GitModule, refs, tracked, "new-name");
				Check(dialog, footer =>
				{
					Assert.Equal("git branch -m feature/one new-name", Preview(dialog));
					Assert.False(dialog.Classes.Contains("operationRisk"));
					UiClick.Toggle(dialog.RenameRemoteBranchCheckbox, true);
					Assert.True(dialog.Classes.Contains("operationRisk"));
					Assert.Contains("git push --atomic --force-with-lease=refs/heads/feature/one:" + source.Sha, Preview(dialog));
					Assert.Contains("--force-with-lease=refs/heads/new-name: origin " + source.Sha + ":refs/heads/new-name :refs/heads/feature/one", Preview(dialog));
					Assert.Contains("git branch --set-upstream-to refs/remotes/origin/new-name new-name", Preview(dialog));
					UiClick.Toggle(dialog.RenameRemoteBranchCheckbox, false);
					Assert.False(dialog.Classes.Contains("operationRisk"));
					Assert.DoesNotContain("push", Preview(dialog));
					Assert.True(footer.SubmitButton.IsEnabled);
				});
			});
		}

		[Fact]
		public void TagMessageFilesStaySeparateAndAreCleanedUpIndependently()
		{
			string first, second;
			using (var a = new TempFileManager())
			{
				first = a.WriteTagMessage("release\nnotes");
				using (var b = new TempFileManager())
				{
					second = b.WriteTagMessage("hotfix");
					Assert.NotEqual(first, second);
					Assert.Equal("hotfix", File.ReadAllText(second));
					Assert.Equal("release\nnotes", File.ReadAllText(first));
				}
				Assert.False(Directory.Exists(Path.GetDirectoryName(second)));
				Assert.Equal("release\nnotes", File.ReadAllText(first));
			}
			Assert.False(Directory.Exists(Path.GetDirectoryName(first)));
		}

		private sealed class PreviewDialog : ForkPlusDialogWindow
		{
			public string LastResult { get; private set; }

			public PreviewDialog()
			{
				Classes.Add("gitOperation");
				Width = 540;
				SizeToContent = SizeToContent.Height;
				Content = new Grid { ColumnDefinitions = new ColumnDefinitions("54,*"), RowDefinitions = new RowDefinitions("Auto,*") };
			}

			public void Complete(GitCommandResult result) => Close(result);

			public Task CheckAsync(Func<JobMonitor, string> load) => RunOperationCheckAsync(load, value => LastResult = value);
		}

		[Fact]
		public void BackgroundCheck_CanCancelAndRejectsLateResultsEvenIfTheWorkerFinishes()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				using var started = new ManualResetEventSlim();
				using var release = new ManualResetEventSlim();
				JobMonitor running = null;
				string Slow(JobMonitor monitor)
				{
					running = monitor;
					started.Set();
					release.Wait(TimeSpan.FromSeconds(15));
					return "obsolete";
				}

				var dialog = new PreviewDialog();
				Check(dialog, footer =>
				{
					var slow = dialog.CheckAsync(Slow);
					Assert.True(UiClick.WaitFor(() => started.IsSet));
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.True(footer.CancelButton.IsEnabled);
					Assert.True(footer.BusyIndicator.IsVisible);

					var latest = dialog.CheckAsync(_ => "latest");
					Assert.True(running.IsCanceled);
					Assert.True(UiClick.WaitFor(() => latest.IsCompletedSuccessfully));
					Assert.Equal("latest", dialog.LastResult);
					Assert.True(footer.SubmitButton.IsEnabled);
					release.Set();
					Assert.True(UiClick.WaitFor(() => slow.IsCompletedSuccessfully));
					Assert.Equal("latest", dialog.LastResult);

					started.Reset();
					release.Reset();
					var closed = dialog.CheckAsync(Slow);
					Assert.True(UiClick.WaitFor(() => started.IsSet));
					UiClick.Click(footer.CancelButton);
					Assert.False(dialog.IsVisible);
					Assert.True(running.IsCanceled);
					release.Set();
					Assert.True(UiClick.WaitFor(() => closed.IsCompletedSuccessfully));
					Assert.Equal("latest", dialog.LastResult);
				});
			});
		}

		private static LocalBranch Feature(RepositoryReferences refs) => refs.LocalBranches.Single(b => b.Name == "feature/one");

		private static CheckoutAndSyncWindow CreateSync(RepositoryUserControl control)
		{
			var refs = control.RepositoryData.References;
			return new CheckoutAndSyncWindow(control, Feature(refs), refs.RemoteBranches.Single(b => b.ShortName == "feature/one"));
		}

		private static string Preview(Window dialog) => UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock").Text;

		private static void Check(ForkPlusDialogWindow dialog, Action<ForkPlusDialogFooter> test)
		{
			try
			{
				dialog.Show();
				Dispatcher.UIThread.RunJobs();
				Assert.True(dialog.Classes.Contains("gitOperation"));
				test(UiClick.Find<ForkPlusDialogFooter>(dialog));
			}
			finally { if (dialog.IsVisible) dialog.Close(); }
		}

		private static void WithRepository(Action<RepositoryUserControl, string> test, bool dirty = false, bool merge = false)
		{
			var path = TestRepoFactory.CreateBranches();
			try
			{
				TestRepoFactory.GitOutput(path, "remote add origin .");
				TestRepoFactory.GitOutput(path, "update-ref refs/remotes/origin/feature/one feature/one");
				if (merge)
				{
					// The first parent has main v3, the second v1. Only changes relative
					// to the second parent overlap the follow-up edit to main.txt.
					TestRepoFactory.GitOutput(path, "merge --no-ff -m merge-feature feature/one");
					File.WriteAllText(Path.Combine(path, "main.txt"), "main v4\n");
					TestRepoFactory.GitOutput(path, "commit -qam followup");
				}
				if (dirty) File.AppendAllText(Path.Combine(path, "main.txt"), "unsaved\n");
				HeadlessAppBootstrap.Run(() =>
				{
					var settings = ForkPlusSettings.Default;
					var original = settings.UiLanguage;
					var control = E2eMainWindowHarness.OpenRepository(path, out var window);
					try
					{
						settings.UiLanguage = "zh-Hans";
						Assert.True(UiClick.WaitFor(() => control.RepositoryData?.References.ActiveBranch?.Name == "main"
							&& control.RepositoryData.References.RemoteBranches.Any(x => x.ShortName == "feature/one")));
						test(control, path);
					}
					finally
					{
						settings.UiLanguage = original;
						E2eMainWindowHarness.CloseRepositoryTab(window, path);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(path); }
		}
	}
}
