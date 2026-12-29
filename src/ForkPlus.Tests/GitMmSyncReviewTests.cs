using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class GitMmSyncReviewTests
	{
		[Fact]
		public async Task SameCounts_DetectsReplacedPathsAndIndexChanges()
		{
			string repo = TestRepoFactory.CreateClean();
			try
			{
				async Task<SyncSnapshot> Scan() =>
					(await GitMmSyncReview.CaptureAsync(repo, [repo], new(), default)).Single();
				string first = Path.Combine(repo, "new a.txt");
				string second = Path.Combine(repo, "文件 b.txt");
				File.WriteAllText(first, "one");
				var before = await Scan();
				Assert.Equal(1, before.Status.Untracked);
				Assert.False(new SyncChange(before, await Scan()).Changed);
				File.Move(first, second);
				var renamed = await Scan();
				Assert.Equal(before.Status.Changed, renamed.Status.Changed);
				Assert.True(new SyncChange(before, renamed).Changed);
				TestRepoFactory.GitOutput(repo, "add --all");
				var staged = await Scan();
				File.WriteAllText(second, "two");
				TestRepoFactory.GitOutput(repo, "add --all");
				var updated = await Scan();
				Assert.Equal(1, staged.Status.Staged);
				Assert.Equal(staged.Status.Staged, updated.Status.Staged);
				Assert.True(new SyncChange(staged, updated).Changed);
				Assert.False(new SyncChange(updated, await Scan()).Changed);
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public void SyncSignature_IncludesRenameSourceButIgnoresTrackingHeaders()
		{
			string Signature(string source, string counts)
			{
				var status = new WorkspaceStatus(new WorkspaceEntry("."));
				using var digest = System.Security.Cryptography.IncrementalHash.CreateHash(
					System.Security.Cryptography.HashAlgorithmName.SHA256);
				status.Accept("# branch.ab " + counts, digest);
				status.Accept("2 R. N... 100644 100644 100644 aaa aaa R100 target", digest);
				status.Accept(source, digest);
				Assert.Equal(1, status.Changed);
				Assert.Null(status.Branch);
				return Convert.ToHexString(digest.GetHashAndReset());
			}
			string original = Signature("# branch.head old", "+0 -0");
			Assert.Equal(original, Signature("# branch.head old", "+2 -1"));
			Assert.NotEqual(original, Signature("# branch.head other", "+0 -0"));
		}

		[Fact]
		public void SameCommit_BranchAndLocalChangesRemainVisibleInReport()
		{
			SyncSnapshot Snapshot(string branch, bool dirty)
			{
				var status = new WorkspaceStatus(new WorkspaceEntry(Path.GetFullPath("sample")));
				status.Accept("# branch.oid " + new string('a', 40));
				status.Accept("# branch.head " + branch);
				if (dirty) status.Accept("? local.txt");
				return new SyncSnapshot(status, false, null);
			}
			var clean = Snapshot("main", false);
			var dirty = Snapshot("main", true);
			var checkout = Snapshot("topic", false);
			Assert.False(new SyncChange(clean, clean).Changed);
			Assert.True(new SyncChange(dirty, clean).Changed);
			Assert.True(new SyncChange(clean, checkout).Changed);
			var row = new SyncChange(dirty, checkout);
			Assert.False(row.Moved);
			HeadlessAppBootstrap.Run(() =>
			{
				var dialog = new GitMmSyncReviewWindow(".", new[] { "sync" }, [row], "OK");
				dialog.Show();
				try
				{
					dialog.Attention.IsChecked = true;
					dialog.Search.Text = "main";
					Assert.Same(row, dialog.Repositories.SelectedItem);
					Assert.Contains("main", dialog.Summary.Text);
					Assert.Contains("topic", dialog.Summary.Text);
					Assert.False(dialog.Compare.IsVisible);
					ScreenshotHelper.Snap(dialog, "same-head", "gitmm-sync-review");
				}
				finally { dialog.Close(); }
			});
		}

		[Fact]
		public void ReportSelection_SurvivesFilteringAndReopeningAndNeverWidensSync()
		{
			string root = Path.Join(Path.GetPathRoot(Environment.CurrentDirectory), "work", "Orion");
			SyncChange Project(string name, bool hidden = false, string operation = null)
			{
				var status = new WorkspaceStatus(new WorkspaceEntry(Path.Combine(root, name), name));
				status.Accept("# branch.oid " + new string('b', 40));
				status.Accept("# branch.head feature/search");
				var snapshot = new SyncSnapshot(status, hidden, operation);
				return new SyncChange(snapshot, snapshot);
			}
			var client = Project("desktop-client");
			var services = Project("web services", hidden: true);
			var core = Project("core", operation: "rebase");
			var missing = new SyncChange(Project("archive").Before, null);
			SyncChange[] rows = [client, services, core, missing];
			string[] previous = ["sync", "--force-sync", "--network-only", "--fail-fast", "-j", "4"];
			Assert.Null(GitMmSyncReview.SelectedSync(root, previous, core));
			Assert.Null(GitMmSyncReview.SelectedSync(root, previous, missing));
			Assert.Null(GitMmSyncReview.SelectedSync(root + "-backup", previous, services));
			Assert.Null(GitMmSyncReview.SelectedSync(root, ["sync", "-s", "999"], services));
			Assert.False(GitMmSyncReview.InsideWorkspace(root, root));
			Assert.False(GitMmSyncReview.InsideWorkspace(root, Path.Combine(root, "..", "other")));
			Assert.Equal(new[] { "sync", "-l", "--grep-mode", "path", "--", services.Current.Path },
				GitMmSyncReview.SelectedSync(root, ["sync", "-l", "--force-checkout"], services));
			HeadlessAppBootstrap.Run(() =>
			{
				var language = ForkPlusSettings.Default.UiLanguage;
				ForkPlusSettings.Default.UiLanguage = "zh-Hans";
				var dialog = new GitMmSyncReviewWindow(root, previous, rows, "命令失败  ·  退出码 1");
				GitMmSyncReviewWindow reopened = null;
				void Pump() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();
				try
				{
					dialog.Show();
					Pump();
					dialog.Repositories.SelectedItem = services;
					WorkspaceNavigationTests.SaveWorkspace(dialog, "sync-report");
					dialog.Search.Text = "feature";
					Pump();
					Assert.Same(services, dialog.Repositories.SelectedItem);
					dialog.InspectOnly.IsChecked = true;
					Pump();
					Assert.Equal(2, dialog.Repositories.ItemCount);
					Assert.False(dialog.SyncOne.IsVisible);
					dialog.InspectOnly.IsChecked = false;
					Assert.Same(services, dialog.Repositories.SelectedItem);
					dialog.Search.Text = "no-match";
					Pump();
					Assert.False(dialog.OpenRepo.IsEnabled);
					Assert.False(dialog.Compare.IsVisible);
					Assert.False(dialog.SyncOne.IsVisible);
					dialog.Search.Text = "services";
					dialog.HiddenOnly.IsChecked = true;
					Pump();
					Assert.Same(services, dialog.Repositories.SelectedItem);
					var state = dialog.ViewState;
					dialog.Close();
					reopened = new GitMmSyncReviewWindow(root, previous, rows, "命令失败  ·  退出码 1")
						{ Width = 650, Height = 530 };
					reopened.RestoreView(state);
					reopened.Show();
					Pump();
					Assert.Equal("services", reopened.Search.Text);
					Assert.Equal("1 / 4", reopened.VisibleCount.Text);
					Assert.Same(services, reopened.Repositories.SelectedItem);
					Assert.True(reopened.SyncOne.IsVisible);
					E2e24AiTests.CheckInDarkTheme(reopened, "sync-report-compact", () => Assert.True(reopened.SyncOne.Bounds.Width > 70));
					UiClick.Click(reopened.SyncOne);
					Assert.Equal(new[] { "sync", "-n", "--grep-mode", "path", "--", services.Current.Path }, reopened.SyncRequest);
					Assert.Equal(services.Current.Path, GitMmSyncReview.SelectedPath(reopened.SyncRequest));
					Assert.Null(reopened.OpenPath);
				}
				finally
				{
					dialog.Close();
					reopened?.Close();
					ForkPlusSettings.Default.UiLanguage = language;
				}
			});
		}

		[Fact]
		public void InterruptedSync_ReportRetriesOneProjectOnlyAfterReview()
		{
			if (OperatingSystem.IsWindows()) return;
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string target = Path.Combine(root, "web services");
				Directory.Move(Path.Combine(root, "repoB"), target);
				string tool = Path.Combine(root, "git-mm");
				string log = Path.Combine(root, ".mm", "args");
				File.WriteAllText(tool, "#!/bin/sh\nif [ \"$1\" != sync ]; then echo 'git-mm version 3.2.0'; exit 0; fi\n" +
					"if [ $# = 1 ]; then exit 1; fi\nprintf '%s\\0' \"$@\" >.mm/args\n");
				File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
				HeadlessAppBootstrap.Run(() =>
				{
					string saved = ForkPlusSettings.Default.GitMmInstancePath;
					ForkPlusSettings.Default.GitMmInstancePath = tool;
					try
					{
						E2eMainWindowHarness.OpenTab(root, out var window);
						try
						{
							var mm = window.TabManager.ActiveGitMmUserControl;
							Assert.True(UiClick.WaitFor(() => mm.OverviewEntries().Length == 2 && !mm.IsGitMmBusy));
							typeof(GitMmUserControl).GetMethod("RunGitMm", BindingFlags.Instance | BindingFlags.NonPublic)
								.Invoke(mm, new object[] { new[] { "sync" }, null, false });
							Assert.True(UiClick.WaitFor(() => !mm.IsGitMmBusy && mm.SyncReportButton.IsVisible));
							int reviews = 0;
							int count = 0;
							string preview = null;
							bool approve = false;
							using var handler = Window.WindowOpenedEvent.AddClassHandler<GitMmSyncReviewWindow>((dialog, _) =>
							{
								Avalonia.Threading.Dispatcher.UIThread.Post(() =>
								{
									if (dialog.InspectOnly.IsVisible)
									{
										dialog.Repositories.SelectedItem = dialog.Repositories.Items.Cast<SyncChange>().Single(x => x.Current.Path == target);
										UiClick.Click(dialog.SyncOne);
										return;
									}
									reviews++;
									count = dialog.Repositories.ItemCount;
									preview = dialog.Command.Text;
									WorkspaceNavigationTests.SaveWorkspace(dialog, "sync-project-review");
									dialog.Close(approve);
								});
							});
							UiClick.Click(mm.SyncReportButton);
							Assert.True(UiClick.WaitFor(() => reviews == 1 && !mm.IsGitMmBusy));
							Assert.Equal(1, count);
							Assert.Contains("web services", preview);
							Assert.False(File.Exists(log));
							approve = true;
							UiClick.Click(mm.SyncReportButton);
							Assert.True(UiClick.WaitFor(() => reviews == 2 && !mm.IsGitMmBusy && File.Exists(log) && mm.SyncReportButton.IsVisible));
							Assert.Equal(string.Join('\0', "sync", "--grep-mode", "path", "--", target) + "\0", File.ReadAllText(log));
							Assert.Contains("0/1", mm.SyncReportButton.Content.ToString());
							Assert.Equal(2, mm.OverviewEntries().Length);
						}
						finally { E2eMainWindowHarness.CloseRepositoryTab(window, root); }
					}
					finally { ForkPlusSettings.Default.GitMmInstancePath = saved; ForkPlusSettings.Default.Save(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void ForceFlagsNeverCarryOverAndModesAreExclusive()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var saved = ForkPlusSettings.Default.GitMm;
				var settings = ForkPlusSettings.GitMmSettings.CreateDefault();
				foreach (string key in new[] { "forceSync", "forceCheckout", "forceRemoveDirty", "forceFetch", "localOnly", "networkOnly" })
					settings.DialogOptions["sync." + key] = "true";
				ForkPlusSettings.Default.GitMm = settings;
				try
				{
					var first = new GitMmSyncWindow("/workspace-a");
					first.Show();
					Assert.False(GitMmSyncReview.IsForced(first.SyncArgs));
					Assert.False(GitMmSyncReview.InvalidMode(first.SyncArgs));
					first.LocalOnlyCheckBox.IsChecked = true;
					first.NetworkOnlyCheckBox.IsChecked = true;
					Assert.False(first.LocalOnlyCheckBox.IsChecked);
					first.ForceSyncCheckBox.IsChecked = true;
					first.FetchJobsComboBox.SelectedIndex = 2;
					typeof(GitMmSyncWindow).GetMethod("OnSubmit", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(first, null);
					Assert.Contains("--force-sync", first.SyncArgs);
					Assert.Contains("-n", first.SyncArgs);
					Assert.DoesNotContain("-l", first.SyncArgs);
					var next = new GitMmSyncWindow("/workspace-b");
					next.Show();
					Assert.False(GitMmSyncReview.IsForced(next.SyncArgs));
					Assert.Contains("3", next.SyncArgs);
					Assert.DoesNotContain(ForkPlusSettings.Default.GitMm.DialogOptions.Keys, key => key.StartsWith("sync.force"));
					next.Close();
					Assert.True(GitMmSyncReview.InvalidMode(new[] { "sync", "-l", "--network-only" }));
					Assert.True(GitMmSyncReview.IsForced(new[] { "sync", "--force-checkout=true" }));
				}
				finally { ForkPlusSettings.Default.GitMm = saved; ForkPlusSettings.Default.Save(); }
			});
		}

		[Fact]
		public async Task HiddenDirtyWorktreeAndMissingRepositoryNeedReview()
		{
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string a = Path.Combine(root, "repoA"), b = Path.Combine(root, "repoB"), tree = Path.Combine(root, "linked");
				TestRepoFactory.GitOutput(a, "worktree add -q -b linked ../linked");
				File.WriteAllText(Path.Combine(b, "local"), "draft");
				var git = TestRepoFactory.GitOutput(tree, "rev-parse --absolute-git-dir").Trim();
				Directory.CreateDirectory(Path.Combine(git, "rebase-merge"));
				var paths = new[] { a, b, tree, b, Path.Combine(root, "missing") };
				var before = await GitMmSyncReview.CaptureAsync(root, paths, new HashSet<string> { b }, default);
				Assert.Equal(4, before.Length);
				Assert.True(before.Single(x => x.Hidden).Attention);
				Assert.Equal(1, before.Single(x => x.Hidden).Status.Untracked);
				Assert.True(before.Single(x => x.Path == tree).InProgress);
				Assert.False(before.Single(x => x.Path == a).Attention);
				Assert.Single(before, x => x.Unavailable);
				await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
					GitMmSyncReview.CaptureAsync(root, paths, new(), new CancellationToken(true)));
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new GitMmSyncReviewWindow(root, new[] { "sync", "--force-sync" },
						before.Select(x => new SyncChange(null, x)).ToArray());
					dialog.Show();
					Avalonia.Threading.Dispatcher.UIThread.RunJobs();
					try
					{
						var footer = dialog.GetVisualDescendants().OfType<ForkPlusDialogFooter>().Single();
						Assert.False(footer.SubmitButton.IsEnabled);
						dialog.Acknowledge.IsChecked = true;
						Assert.True(footer.SubmitButton.IsEnabled);
						dialog.Search.Focus();
						dialog.Search.Text = "repoB";
						dialog.Search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
						Avalonia.Threading.Dispatcher.UIThread.RunJobs();
						Assert.True(dialog.IsVisible);
						Assert.Single(dialog.Repositories.Items);
						dialog.Search.Text = "no-match";
						typeof(GitMmSyncReviewWindow).GetMethod("OnSubmit", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(dialog, null);
						Avalonia.Threading.Dispatcher.UIThread.RunJobs();
						Assert.True(dialog.IsVisible);
						Assert.False(footer.SubmitButton.IsEnabled);
						dialog.Search.Text = "";
						Avalonia.Threading.Dispatcher.UIThread.RunJobs();
						Assert.True(footer.SubmitButton.IsEnabled);
						dialog.HiddenOnly.IsChecked = true;
						Assert.Single(dialog.Repositories.Items);
						Assert.Contains("repoB", dialog.RepoName.Text);
						dialog.HiddenOnly.IsChecked = false;
						dialog.Repositories.SelectedItem = dialog.Repositories.Items.Cast<SyncChange>().Single(x => x.Current.Hidden);
						dialog.Acknowledge.IsChecked = false;
						Assert.False(footer.SubmitButton.IsEnabled);
						ScreenshotHelper.Snap(dialog, "01-preflight", "git-mm-sync");
					}
					finally { dialog.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public async Task ReportSeparatesFastForwardsRewritesAndUnknownResults()
		{
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string a = Path.Combine(root, "repoA"), b = Path.Combine(root, "repoB");
				Task<SyncSnapshot[]> Scan(params string[] paths) => GitMmSyncReview.CaptureAsync(root, paths, new(), default);
				var before = await Scan(a, b, Path.Combine(root, "missing"));
				File.WriteAllText(Path.Combine(a, "new file.txt"), "new");
				TestRepoFactory.GitOutput(a, "add -A");
				TestRepoFactory.GitOutput(a, "commit -qm updated");
				TestRepoFactory.GitOutput(b, "commit --amend -qm rewritten");
				var after = await Scan(a, b, Path.Combine(root, "missing"));
				var changes = GitMmSyncReview.Changes(before, after);
				Assert.Equal(2, changes.Count(x => x.Moved));
				Assert.Single(changes, x => x.Unknown);
				var fast = await GitMmSyncReview.CompareAsync(changes.Single(x => x.Current.Path == a), default);
				Assert.True(fast.FastForward);
				Assert.Contains("updated", Assert.Single(fast.Commits));
				var added = Assert.Single(fast.Files);
				Assert.Equal("new file.txt", added.Path);
				Assert.Equal(StatusType.Added, added.Status);
				var rewrite = await GitMmSyncReview.CompareAsync(changes.Single(x => x.Current.Path == b), default);
				Assert.False(rewrite.FastForward);
				Assert.Empty(rewrite.Commits);
				var replaced = GitMmSyncReview.Changes(before.Take(1).ToArray(), after.Skip(1).Take(1).ToArray());
				Assert.Contains(replaced, x => x.After == null);
				Assert.Contains(replaced, x => x.Before == null);
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new GitMmSyncReviewWindow(root, new[] { "sync" }, changes, E2eMainWindowHarness.Tr("Command failed"));
					dialog.Show();
					Avalonia.Threading.Dispatcher.UIThread.RunJobs();
					try
					{
						dialog.Repositories.SelectedItem = changes.Single(x => x.Current.Path == a);
						Assert.True(UiClick.WaitFor(() => UiClick.FindAll<Button>(dialog.FileRows).Any(x => x.Tag as string == "new file.txt")));
						Assert.True(dialog.Compare.IsVisible);
						ScreenshotHelper.Snap(dialog, "02-report", "git-mm-sync");
						dialog.Repositories.SelectedItem = changes.Single(x => x.Current.Path == b);
						Assert.False(dialog.FileRows.IsVisible);
						Assert.Empty(dialog.FileRows.Items);
					}
					finally { dialog.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void InterruptedSyncStillReportsOnlyObservedMoves(bool cancel)
		{
			if (OperatingSystem.IsWindows()) return;
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string tool = Path.Combine(root, "git-mm");
				File.WriteAllText(tool, "#!/bin/sh\nif [ \"$1\" != sync ]; then echo 'git-mm version 3.2.0'; exit 0; fi\n" +
					"git -C repoA commit -qm partial --allow-empty || exit 2\ntouch .mm/started\n" +
					(cancel ? "sleep 2\n" : "") + "exit 1\n");
				File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
				HeadlessAppBootstrap.Run(() =>
				{
					string saved = ForkPlusSettings.Default.GitMmInstancePath;
					ForkPlusSettings.Default.GitMmInstancePath = tool;
					try
					{
						E2eMainWindowHarness.OpenTab(root, out var window);
						try
						{
							var mm = window.TabManager.ActiveGitMmUserControl;
							Assert.True(UiClick.WaitFor(() => mm.OverviewEntries().Length == 2 && !mm.IsGitMmBusy));
							typeof(GitMmUserControl).GetMethod("RunGitMm", BindingFlags.Instance | BindingFlags.NonPublic)
								.Invoke(mm, new object[] { new[] { "sync" }, null, false });
							Assert.True(UiClick.WaitFor(() => File.Exists(Path.Combine(root, ".mm", "started"))));
							if (cancel) mm.CancelGitMmActiveJob();
							Assert.True(UiClick.WaitFor(() => !mm.IsGitMmBusy && mm.SyncReportButton.IsVisible));
							Assert.Contains("1/2", mm.SyncReportButton.Content.ToString());
							Assert.Contains(E2eMainWindowHarness.Tr(cancel ? "Canceled" : "Command failed"), mm.GitMmStatusText);
						}
						finally { E2eMainWindowHarness.CloseRepositoryTab(window, root); }
					}
					finally { ForkPlusSettings.Default.GitMmInstancePath = saved; ForkPlusSettings.Default.Save(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}
	}
}
