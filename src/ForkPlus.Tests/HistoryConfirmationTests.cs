using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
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

		private static void WithRepository(Action<RepositoryUserControl, string> test, bool dirty = false)
		{
			var path = TestRepoFactory.CreateBranches();
			try
			{
				TestRepoFactory.GitOutput(path, "remote add origin .");
				TestRepoFactory.GitOutput(path, "update-ref refs/remotes/origin/feature/one feature/one");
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
