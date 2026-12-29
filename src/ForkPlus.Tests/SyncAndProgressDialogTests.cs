using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.WpfCompat;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class SyncAndProgressDialogTests
	{
		[Theory]
		[InlineData(ForkSyncStatus.ShouldSyncNoConflict)]
		[InlineData(ForkSyncStatus.MustSyncWithConflict)]
		public void SyncResult_PullOpensTheCheckedBranchInsteadOfTheTrackingBranch(ForkSyncStatus status)
		{
			WithRemotes(control =>
			{
				var sync = OpenChecking(control, control.RepositoryData.References.ActiveBranch);
				try
				{
					sync.UpdateResult(status);
					Dispatcher.UIThread.RunJobs();
					var footer = UiClick.Find<ForkPlusDialogFooter>(sync);
					string remote = null, branch = null;
					Dispatcher.UIThread.Post(() =>
					{
						var pull = WpfApp.Windows.OfType<PullWindow>().FirstOrDefault(w => w.IsVisible);
						if (pull == null) return;
						try
						{
							remote = (pull.RemotesComboBox.SelectedItem as Remote)?.Name;
							branch = (pull.RemoteBranchesComboBox.SelectedItem as RemoteBranch)?.ShortName;
						}
						finally { pull.Close(); }
					}, DispatcherPriority.Background);
					footer.SubmitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
					Assert.Equal("upstream", remote);
					Assert.Equal("feature/one", branch);
					Assert.False(sync.IsVisible);
				}
				finally { if (sync.IsVisible) sync.Close(); }
			});
		}

		[Fact]
		public void SyncResult_RestoresTheExitActionWhenCheckingFinishes()
		{
			WithRemotes(control =>
			{
				var sync = OpenChecking(control, control.RepositoryData.References.ActiveBranch);
				try
				{
					var footer = UiClick.Find<ForkPlusDialogFooter>(sync);
					foreach (var status in new[] { ForkSyncStatus.SafeToPush, ForkSyncStatus.ShouldSyncNoConflict,
						ForkSyncStatus.Unknown, ForkSyncStatus.NoUpstreamBranch, ForkSyncStatus.MustSyncWithConflict })
					{
						sync.UpdateResult(status);
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(status is ForkSyncStatus.ShouldSyncNoConflict or ForkSyncStatus.MustSyncWithConflict,
							footer.CancelButton.IsEffectivelyVisible);
						Assert.True(footer.SubmitButton.IsEffectivelyVisible && footer.SubmitButton.IsEnabled);
					}
					UiClick.Click(footer.CancelButton);
					Assert.False(sync.IsVisible);
				}
				finally { if (sync.IsVisible) sync.Close(); }
			});
		}

		[Fact]
		public void CheckingAndInactiveBranches_NeverOfferAPullIntoTheWrongBranch()
		{
			WithRemotes(control =>
			{
				var inactive = control.RepositoryData.References.LocalBranches.First(b => !b.IsActive);
				var sync = OpenChecking(control, inactive);
				try
				{
					var footer = UiClick.Find<ForkPlusDialogFooter>(sync);
					Assert.True(sync.CheckProgress.IsEffectivelyVisible);
					Assert.True(footer.CancelButton.IsEffectivelyVisible);
					Assert.False(footer.SubmitButton.IsEffectivelyVisible);
					sync.UpdateResult(ForkSyncStatus.ShouldSyncNoConflict);
					Dispatcher.UIThread.RunJobs();
					Assert.False(sync.CheckProgress.IsEffectivelyVisible);
					Assert.True(sync.ActionHint.IsEffectivelyVisible);
					Assert.Equal(E2eMainWindowHarness.Tr("OK"), UiClick.ContentText(footer.SubmitButton));
					UiClick.Click(footer.SubmitButton);
					Assert.False(sync.IsVisible);
					Assert.Equal("main", TestRepoFactory.GitOutput(control.GitModule.Path, "branch --show-current").Trim());
				}
				finally { if (sync.IsVisible) sync.Close(); }
			});
		}

		[Fact]
		public void PatchExport_ShowsTheFailedDestinationAndOnlyRemembersSuccessfulWrites()
		{
			WithRemotes(control =>
			{
				var path = control.GitModule.Path;
				File.AppendAllText(Path.Combine(path, "main.txt"), "patch test\n");
				var files = new[] { new ChangedFile("main.txt", StatusType.None, StatusType.Modified) };
				var settings = ForkPlus.Settings.ForkPlusSettings.Default;
				var previous = settings.RecentPatchDirectory;
				var output = Directory.CreateDirectory(Path.Combine(path, "patches")).FullName;
				var target = Path.Combine(output, "main.patch");
				string failure = null;
				bool overlapping = false;
				var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
				timer.Tick += (_, _) =>
				{
					var error = WpfApp.Windows.OfType<ErrorWindow>().FirstOrDefault(w => w.IsVisible);
					if (error == null) return;
					failure = error.MessageTextBox.Text;
					overlapping = WpfApp.Windows.OfType<PatchProgressWindow>().Any(w => w.IsVisible);
					error.Close();
				};
				HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
				timer.Start();
				try
				{
					void Save(string destination)
					{
						var task = ShowSaveAsPatchDialogCommand.SavePatchAsync(control, control.GitModule, files, false, destination);
						Assert.True(UiClick.WaitFor(() => task.IsCompleted));
						task.GetAwaiter().GetResult();
						Assert.DoesNotContain(WpfApp.Windows, w => w is PatchProgressWindow && w.IsVisible);
					}
					Save(target);
					Assert.Null(failure);
					Assert.Contains("+patch test", File.ReadAllText(target));
					Assert.Equal(output, settings.RecentPatchDirectory);

					// A regular file cannot be a parent folder, even when tests run as root.
					var badTarget = Path.Combine(path, "main.txt", "missing.patch");
					Save(badTarget);
					Assert.False(overlapping);
					Assert.Contains(badTarget, failure);
					Assert.Equal(output, settings.RecentPatchDirectory);
					Assert.Contains("+patch test", File.ReadAllText(target));

					// Saving a commit has its own dialog. A failed write must keep the
					// revision selection alive for a second attempt with another path.
					failure = null;
					var tip = control.RepositoryData.References.ActiveBranch.Sha;
					var revision = new GetRevisionsGitCommand().Execute(control.GitModule, new[] { tip }).Result.Single();
					var history = new SaveAsPatchWindow(control, control.GitModule, revision, null);
					try
					{
						history.Show();
						Dispatcher.UIThread.RunJobs();
						var footer = UiClick.Find<ForkPlusDialogFooter>(history);
						Assert.True(UiClick.WaitFor(() => footer.SubmitButton.IsEnabled));
						var attempt = history.ExportAsync(badTarget);
						Assert.True(UiClick.WaitFor(() => attempt.IsCompleted));
						attempt.GetAwaiter().GetResult();
						Assert.Contains(badTarget, failure);
						Assert.True(history.IsVisible);
						Assert.True(footer.SubmitButton.IsEnabled);
						Assert.Equal(output, settings.RecentPatchDirectory);
						var retry = Path.Combine(path, "history.patch");
						attempt = history.ExportAsync(retry);
						Assert.True(UiClick.WaitFor(() => attempt.IsCompleted));
						attempt.GetAwaiter().GetResult();
						Assert.False(history.IsVisible);
						Assert.Equal(path, settings.RecentPatchDirectory);
						Assert.Contains("Subject: [PATCH]", File.ReadAllText(retry));
					}
					finally { if (history.IsVisible) history.Close(); }
				}
				finally
				{
					timer.Stop();
					HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false);
					settings.RecentPatchDirectory = previous;
				}
			});
		}

		[Fact]
		public void PatchProgress_SwitchesFromUnknownLengthToFileCountAndBoundsLongPaths()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var progress = new PatchProgressWindow();
				var filePath = string.Concat(Enumerable.Repeat("workspace/", 120)) + "changes.patch";
				try
				{
					progress.SetFilePath(filePath);
					progress.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.True(progress.Progress.IsIndeterminate);
					Assert.False(progress.FileCount.IsEffectivelyVisible);
					progress.UpdateProgress(21, 42);
					Dispatcher.UIThread.RunJobs();
					Assert.False(progress.Progress.IsIndeterminate);
					Assert.Equal(42, progress.Progress.Maximum);
					Assert.Equal(21, progress.Progress.Value);
					Assert.Equal("21 / 42", progress.FileCount.Text);
					Assert.Equal(filePath, progress.FilePathTextBlock.Text);
					Assert.InRange(progress.Bounds.Height, 100, 330);
				}
				finally { if (progress.IsVisible) progress.Close(); }
			});
		}

		[Fact]
		public void PatchCheck_RapidChangesClearThePreviousStatusAndUseOnlyTheLastFile()
		{
			WithRemotes(control =>
			{
				var path = control.GitModule.Path;
				var mail = Path.Combine(path, "mail.patch");
				var plain = Path.Combine(path, "plain.patch");
				File.WriteAllText(mail, TestRepoFactory.GitOutput(path, "format-patch --stdout -1 HEAD"));
				File.WriteAllText(plain, TestRepoFactory.GitOutput(path, "diff HEAD~1 HEAD"));
				var dialog = new ApplyPatchWindow(control, mail);
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
					Assert.True(UiClick.WaitFor(() => dialog.CreateCommitsCheckBox.IsVisible && footer.SubmitButton.IsEnabled));
					UiClick.Toggle(dialog.CreateCommitsCheckBox, true);
					Assert.StartsWith("git am ", UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock").Text);
					dialog.PathTextBox.Text = plain;
					Dispatcher.UIThread.RunJobs();
					dialog.PathTextBox.Text = string.Empty;
					Dispatcher.UIThread.RunJobs();
					Assert.False(footer.SubmitButton.IsEnabled);
					Assert.False(footer.StatusMessageTextBlock.IsVisible);
					Assert.False(dialog.CreateCommitsCheckBox.IsVisible);
					dialog.PathTextBox.Text = mail;
					Dispatcher.UIThread.RunJobs();
					dialog.PathTextBox.Text = plain;
					Dispatcher.UIThread.RunJobs();
					Assert.True(UiClick.WaitFor(() => footer.SubmitButton.IsEnabled && !dialog.IsOperationInProgress));
					Assert.False(dialog.CreateCommitsCheckBox.IsVisible);
					Assert.False(dialog.CreateCommitsCheckBox.IsChecked);
					var command = UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock").Text;
					Assert.StartsWith("git apply ", command);
					Assert.Contains("plain.patch", command);
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}

		private static ForkSyncCheckWindow OpenChecking(RepositoryUserControl control, LocalBranch branch)
		{
			var remote = control.RepositoryData.Remotes.Items.Single(x => x.Name == "upstream");
			var sync = new ForkSyncCheckWindow(control, remote, branch, "feature/one", null);
			sync.Show();
			Dispatcher.UIThread.RunJobs();
			return sync;
		}

		private static void WithRemotes(Action<RepositoryUserControl> test)
		{
			var path = TestRepoFactory.CreateBranches();
			try
			{
				foreach (string cmd in new[] { "remote add origin .", "remote add upstream .",
					"update-ref refs/remotes/origin/main HEAD", "update-ref refs/remotes/upstream/feature/one feature/one",
					"branch --set-upstream-to=origin/main main" })
					TestRepoFactory.GitOutput(path, cmd);
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(path, out var window);
					try
					{
						Assert.True(UiClick.WaitFor(() => control.RepositoryData?.References.ActiveBranch?.Name == "main" &&
							control.RepositoryData.References.RemoteBranches.Any(x => x.ShortName == "feature/one")));
						test(control);
					}
					finally { E2eMainWindowHarness.CloseRepositoryTab(window, path); }
				});
			}
			finally { TestRepoFactory.Cleanup(path); }
		}
	}
}
