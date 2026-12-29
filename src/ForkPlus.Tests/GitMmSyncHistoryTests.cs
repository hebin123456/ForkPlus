using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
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
	public class GitMmSyncHistoryTests
	{
		private static Button FileButton(GitMmSyncReviewWindow dialog, string path) =>
			UiClick.FindAll<Button>(dialog.FileRows).SingleOrDefault(x => (string)x.Tag == path && x.IsEffectivelyVisible);

		private static void Commit(string repo, string file, string message)
		{
			File.WriteAllText(Path.Combine(repo, file), message);
			TestRepoFactory.GitOutput(repo, "add -A");
			TestRepoFactory.GitOutput(repo, "commit -qm " + message);
		}

		[Fact]
		public async Task ReopenedReportsUseRecordedCommitsAndDoNotPersistArgumentsOrFiles()
		{
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string a = Path.Combine(root, "repoA"), b = Path.Combine(root, "repoB");
				string data = Path.Combine(root, "data");
				var history = new GitMmSyncHistory(root, data);
				Task<SyncSnapshot[]> Scan() => GitMmSyncReview.CaptureAsync(root, [a, b], new() { b }, default);
				File.WriteAllText(Path.Combine(b, "old-untracked"), "local");
				var before = await Scan();
				Commit(a, "first file.txt", "first-change");
				File.Move(Path.Combine(b, "old-untracked"), Path.Combine(b, "new-untracked"));
				var after = await Scan();
				var rows = GitMmSyncReview.Changes(before, after);
				var first = GitMmSyncRun.Create(["sync", "--token", "sensitive-value"], 1, false, rows);
				Assert.True(history.Save(first, rows));
				Assert.Equal(2, first.Changed);
				Commit(a, "later.txt", "later-change");
				var latest = GitMmSyncReview.Changes(after, await Scan());
				var second = GitMmSyncRun.Create(["sync"], 130, true, latest) with { Completed = first.Completed.AddSeconds(1) };
				Assert.True(history.Save(second, latest));

				var reopened = new GitMmSyncHistory(root + Path.DirectorySeparatorChar, data);
				var runs = reopened.Recent();
				Assert.Equal(new[] { second, first }, runs);
				Assert.Equal("Canceled", runs[0].ResultKey);
				Assert.Equal("Command failed", runs[1].ResultKey);
				Assert.Empty(new GitMmSyncHistory(a, data).Recent());
				var recorded = reopened.Read(runs[1], default);
				var stateOnly = recorded.Single(x => x.Current.Path == b);
				Assert.True(stateOnly.StateChanged && stateOnly.Current.Hidden && !stateOnly.Moved);
				var comparison = await GitMmSyncReview.CompareAsync(recorded.Single(x => x.Moved), default);
				Assert.Contains("first-change", Assert.Single(comparison.Commits));
				var changedFile = Assert.Single(comparison.Files);
				Assert.Equal(StatusType.Added, changedFile.Status);
				Assert.Equal("first file.txt", changedFile.Path);
				string stored = File.ReadAllText(Directory.GetFiles(data, first.FileName, SearchOption.AllDirectories).Single());
				foreach (string secret in new[] { "sensitive-value", "first file.txt", "old-untracked", "first-change", "later.txt", root })
					Assert.DoesNotContain(secret, stored);
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public async Task FilePreviewCountsLongListsAndKeepsRenameDestinations()
		{
			string repo = TestRepoFactory.CreateClean();
			try
			{
				async Task<SyncSnapshot> Snapshot() =>
					Assert.Single(await GitMmSyncReview.CaptureAsync(repo, [repo], new(), default));
				Commit(repo, "old file.txt", "original");
				var before = await Snapshot();
				File.Move(Path.Combine(repo, "old file.txt"), Path.Combine(repo, "001 新文件.txt"));
				for (int i = 0; i < 204; i++)
					File.WriteAllText(Path.Combine(repo, $"path {i:D3}.txt"), "file " + i);
				Commit(repo, "zz-last.txt", "updated");
				var diff = await GitMmSyncReview.CompareAsync(new SyncChange(before, await Snapshot()), default);
				Assert.Equal(206, diff.FileCount);
				Assert.Equal(200, diff.Files.Length);
				var rename = Assert.Single(diff.Files, f => f.Status == StatusType.Renamed);
				Assert.Equal("old file.txt", rename.OldPath);
				Assert.Equal("001 新文件.txt", rename.Path);
				Assert.Contains(diff.Files, f => f.Status == StatusType.Added && f.Path == "path 001.txt");
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public async Task SwitchingRunsCancelsStaleDetailsAndArchivesNeverReplayASync()
		{
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string a = Path.Combine(root, "repoA"), b = Path.Combine(root, "repoB");
				var history = new GitMmSyncHistory(root, Path.Combine(root, "data"));
				Task<SyncSnapshot[]> Scan() => GitMmSyncReview.CaptureAsync(root, [a, b], new(), default);
				var initial = await Scan();
				Commit(a, "gateway.cs", "fix-routing");
				var midpoint = await Scan();
				var firstRows = GitMmSyncReview.Changes(initial, midpoint);
				var first = GitMmSyncRun.Create(["sync"], 0, false, firstRows);
				Assert.True(history.Save(first, firstRows));
				Commit(b, "search.cs", "fix-query");
				var liveRows = GitMmSyncReview.Changes(midpoint, await Scan());
				var live = GitMmSyncRun.Create(["sync"], 0, false, liveRows) with { Completed = first.Completed.AddMinutes(2) };
				Assert.True(history.Save(live, liveRows));
				var runs = history.Recent();
				HeadlessAppBootstrap.Run(() =>
				{
					string previous = ForkPlusSettings.Default.UiLanguage;
					ForkPlusSettings.Default.UiLanguage = "zh-Hans";
					var dialog = new GitMmSyncReviewWindow(root, ["sync"], liveRows, GitMmSyncReviewWindow.Outcome(live));
					try
					{
						dialog.EnableHistory(history, runs, live, null, true);
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(live.Id, dialog.SelectedRunId);
						Assert.True(dialog.ChangedOnly.IsChecked);
						Assert.Single(dialog.Repositories.Items);
						Assert.True(UiClick.WaitFor(() => dialog.Compare.IsVisible && FileButton(dialog, "search.cs") != null));
						Assert.True(FileButton(dialog, "search.cs").Bounds.Width >= dialog.FileRows.Bounds.Width - 1);
						Assert.True(dialog.SyncOne.IsVisible);
						WorkspaceNavigationTests.SaveWorkspace(dialog, "history-latest");

						dialog.RunPicker.SelectedIndex = 1;
						dialog.RunPicker.SelectedIndex = 0;
						dialog.RunPicker.SelectedIndex = 1;
						Assert.True(UiClick.WaitFor(() => dialog.Compare.IsVisible && FileButton(dialog, "gateway.cs") != null));
						Assert.Equal(first.Id, dialog.SelectedRunId);
						Assert.Null(FileButton(dialog, "search.cs"));
						Assert.False(dialog.SyncOne.IsVisible || dialog.CommandPreview.IsVisible);
						Assert.Single(dialog.Repositories.Items);
						WorkspaceNavigationTests.SaveWorkspace(dialog, "history-previous");
						dialog.ChangedOnly.IsChecked = false;
						Assert.Equal(2, dialog.Repositories.ItemCount);
						dialog.Search.Text = "repoB";
						Assert.True(UiClick.WaitFor(() => dialog.Repositories.ItemCount == 1));
						Assert.False(dialog.Compare.IsVisible || dialog.SyncOne.IsVisible);
						Assert.Null(FileButton(dialog, "gateway.cs"));
						dialog.RunPicker.SelectedIndex = 0;
						Assert.True(UiClick.WaitFor(() => dialog.SyncOne.IsVisible && FileButton(dialog, "search.cs") != null));
						Assert.Null(dialog.SyncRequest);
					}
					finally
					{
						dialog.Close();
						ForkPlusSettings.Default.UiLanguage = previous;
					}
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void ReopeningTheWorkspaceListsDistinctRunsOfTheSameSync()
		{
			if (OperatingSystem.IsWindows()) return;
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string tool = Path.Combine(root, "git-mm");
				File.WriteAllText(tool, """
					#!/bin/sh
					set -e
					if [ "$1" != sync ]; then echo 'git-mm version 3.2.0'; exit 0; fi
					if [ -f repoA/first.txt ]; then cd repoB; f=second.txt; else cd repoA; f=first.txt; fi
					echo "$f" > "$f"
					echo other > 000.txt
					git add "$f" 000.txt
					git commit -qm "$f"
					""");
				File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
				HeadlessAppBootstrap.Run(() =>
				{
					string original = ForkPlusSettings.Default.GitMmInstancePath;
					ForkPlusSettings.Default.GitMmInstancePath = tool;
					try
					{
						E2eMainWindowHarness.OpenTab(root, out var window);
						var mm = window.TabManager.ActiveGitMmUserControl;
						try
						{
							Assert.True(UiClick.WaitFor(() => mm.OverviewEntries().Length == 2 && !mm.IsGitMmBusy));
							for (int i = 0; i < 2; i++)
							{
								typeof(GitMmUserControl).GetMethod("RunGitMm", BindingFlags.Instance | BindingFlags.NonPublic)
									.Invoke(mm, new object[] { new[] { "sync" }, null, false });
								Assert.True(UiClick.WaitFor(() => !mm.IsGitMmBusy && mm.SyncReportButton.IsVisible));
								Assert.Contains("1/2", mm.SyncReportButton.Content.ToString());
							}
						}
						finally { E2eMainWindowHarness.CloseRepositoryTab(window, root); }

						// Advance both worktrees after the last sync. Compare must still open
						// the recorded range, even for a subrepo that has not been loaded yet.
						Commit(Path.Combine(root, "repoA"), "today.txt", "later-A");
						Commit(Path.Combine(root, "repoB"), "today.txt", "later-B");
						E2eMainWindowHarness.OpenTab(root, out window);
						try
						{
							var reopened = window.TabManager.ActiveGitMmUserControl;
							Assert.NotSame(mm, reopened);
							Assert.True(UiClick.WaitFor(() => !reopened.IsGitMmBusy && reopened.SyncReportButton.IsVisible));
							bool openFirst = Path.GetFileName(reopened.SelectedRepositoryPath) == "repoB";
							string file = openFirst ? "first.txt" : "second.txt";
							RevisionDetailsWindow details = null;
							using var opened = Window.WindowOpenedEvent.AddClassHandler<RevisionDetailsWindow>((w, _) => details = w);
							bool loadedFirst = false, loadedSecond = false, readOnly = false;
							using var watch = Window.WindowOpenedEvent.AddClassHandler<GitMmSyncReviewWindow>((dialog, _) =>
								Dispatcher.UIThread.Post(() =>
								{
									try
									{
										loadedSecond = UiClick.WaitFor(() => dialog.RunPicker.ItemCount == 2 && FileButton(dialog, "second.txt") != null);
										dialog.RunPicker.SelectedIndex = 1;
										loadedFirst = UiClick.WaitFor(() => FileButton(dialog, "first.txt") != null);
										readOnly = !dialog.SyncOne.IsVisible && dialog.SyncRequest == null;
										if (!openFirst) dialog.RunPicker.SelectedIndex = 0;
										if (UiClick.WaitFor(() => FileButton(dialog, file) != null && dialog.Compare.IsVisible))
											UiClick.Click(FileButton(dialog, file));
									}
									finally { if (dialog.IsVisible) dialog.Close(); }
								}));
							UiClick.Click(reopened.SyncReportButton);
							try
							{
								Assert.True(loadedFirst && loadedSecond && readOnly);
								Assert.True(UiClick.WaitFor(() => details?.RevisionDetails.FullRevisionDetails != null, 8000),
									"Comparison should load even when the selected subrepo was cold.");
								var range = Assert.IsType<FullRevisionDetailsRange>(details.RevisionDetails.FullRevisionDetails);
								Assert.Contains(range.SrcRevisionDetails.Sha.ToAbbreviatedString() + " → " +
									range.RevisionDetails.Sha.ToAbbreviatedString(), details.Title);
								Assert.Equal(2, range.ChangedFiles.Length);
								Assert.Contains(range.ChangedFiles, x => x.Path == file);
								Assert.DoesNotContain(range.ChangedFiles, x => x.Path == "today.txt");
								Assert.True(UiClick.WaitFor(() => details.RevisionDetails.ChangesUserControl.SelectedFile?.Path == file));
								WorkspaceNavigationTests.SaveWorkspace(details, "history-file");
							}
							finally { details?.Close(); }
						}
						finally { E2eMainWindowHarness.CloseRepositoryTab(window, root); }
					}
					finally { ForkPlusSettings.Default.GitMmInstancePath = original; ForkPlusSettings.Default.Save(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void ArchivedRowsToleratePrunedCommitsAndMissingWorkingTrees()
		{
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string a = Path.Combine(root, "repoA");
				var history = new GitMmSyncHistory(root, Path.Combine(root, "data"));
				SyncSnapshot Snapshot(string path, char sha)
				{
					var s = new WorkspaceStatus(new WorkspaceEntry(path));
					s.Accept("# branch.oid " + new string(sha, 40));
					return new SyncSnapshot(s, false, null);
				}
				string absent = Path.Combine(root, "gone");
				SyncChange[] rows = [new(Snapshot(a, 'a'), Snapshot(a, 'b')), new(Snapshot(absent, 'c'), Snapshot(absent, 'd'))];
				var run = GitMmSyncRun.Create(["sync"], 0, false, rows);
				Assert.True(history.Save(run, rows));
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new GitMmSyncReviewWindow(root, ["sync"], [], "OK");
					try
					{
						dialog.EnableHistory(history, [run], null, null, true);
						dialog.Show();
						Assert.True(UiClick.WaitFor(() => dialog.Changes.Text == E2eMainWindowHarness.Tr("Comparison unavailable")));
						Assert.True(dialog.OpenRepo.IsEnabled);
						Assert.False(dialog.Compare.IsVisible || dialog.SyncOne.IsVisible);
						dialog.Repositories.SelectedIndex = 1;
						Assert.True(UiClick.WaitFor(() => dialog.Changes.Text == E2eMainWindowHarness.Tr("Repository unavailable")));
						Assert.False(dialog.Compare.IsVisible || dialog.OpenRepo.IsEnabled || dialog.SyncOne.IsVisible);
						Assert.Contains("dddddddd", dialog.Summary.Text);
					}
					finally { dialog.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void NetworkOnlySyncPreservesTrackingChangesWithoutInventingNewCommits()
		{
			string root = Directory.CreateTempSubdirectory("mmtracking").FullName;
			try
			{
				SyncSnapshot Snapshot(int behind)
				{
					var status = new WorkspaceStatus(new WorkspaceEntry(root));
					status.Accept("# branch.head main");
					status.Accept("# branch.oid " + new string('b', 40));
					status.Accept("# branch.upstream origin/main");
					status.Accept($"# branch.ab +0 -{behind}");
					return new SyncSnapshot(status, false, null);
				}
				SyncChange[] rows = [new(Snapshot(1), Snapshot(4))];
				var run = GitMmSyncRun.Create(["sync", "--network-only"], 0, false, rows);
				Assert.Equal("sync -n", run.Command);
				Assert.Equal(1, run.Changed);
				var history = new GitMmSyncHistory(root, root);
				Assert.True(history.Save(run, rows));
				var stored = Assert.Single(history.Read(run, default));
				Assert.True(stored.TrackingChanged && !stored.Moved);
				Assert.Equal(1, stored.Before.Status.Behind);
				Assert.Equal(4, stored.After.Status.Behind);
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new GitMmSyncReviewWindow(root, ["sync"], [], "OK");
					try
					{
						dialog.EnableHistory(history, [run], null, null, true);
						dialog.Show();
						Assert.True(UiClick.WaitFor(() => dialog.StateNote.Text.Contains("origin/main")));
						Assert.Contains(E2eMainWindowHarness.Tr("Behind: {0}").Replace("{0}", "1"), dialog.StateNote.Text);
						Assert.Contains(E2eMainWindowHarness.Tr("Behind: {0}").Replace("{0}", "4"), dialog.StateNote.Text);
						Assert.False(dialog.CommitPanel.IsVisible || dialog.Compare.IsVisible);
						Assert.True(dialog.ChangedOnly.IsChecked);
					}
					finally { dialog.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void OnlyCompleteWorkspaceLocalRunsAreReadAndRetentionIsBounded()
		{
			string root = Directory.CreateTempSubdirectory("mmhistory").FullName;
			try
			{
				var history = new GitMmSyncHistory(root, root);
				var status = new WorkspaceStatus(new WorkspaceEntry(Path.Combine(root, "repo")));
				string hash = new string('a', 40);
				status.Accept("# branch.oid " + hash);
				var item = new SyncSnapshot(status, false, null);
				SyncChange[] rows = [new(null, item)];
				var start = DateTimeOffset.UtcNow;
				for (int i = 0; i < GitMmSyncHistory.Limit + 2; i++)
				{
					var run = GitMmSyncRun.Create(["sync"], 0, false, rows) with { Completed = start.AddSeconds(i) };
					Assert.True(history.Save(run, rows));
					if (i == 0)
					{
						string folder = Path.GetDirectoryName(Directory.GetFiles(root, run.FileName, SearchOption.AllDirectories).Single());
						File.WriteAllText(Path.Combine(folder, "other.jsonl"), "unrelated");
					}
				}
				Assert.Single(Directory.GetFiles(root, "other.jsonl", SearchOption.AllDirectories));
				Assert.Equal(GitMmSyncHistory.Limit, Directory.GetFiles(root, "*-*.jsonl", SearchOption.AllDirectories).Length);
				var recent = history.Recent();
				Assert.Equal(GitMmSyncHistory.Limit, recent.Length);
				Assert.Equal(start.AddSeconds(2), recent[^1].Completed);
				string file = Directory.GetFiles(root, recent[0].FileName, SearchOption.AllDirectories).Single();
				string valid = File.ReadAllText(file);
				File.WriteAllText(file, valid.Replace(hash, new string('x', 40)));
				Assert.Null(history.Read(recent[0], default));
				File.WriteAllText(file, valid.Replace("\"repo\"", "\"../outside\""));
				Assert.Null(history.Read(recent[0], default));
				File.WriteAllText(file, valid.Split('\n')[0]);
				Assert.Null(history.Read(recent[0], default));
				File.WriteAllText(file, "{bad data");
				Assert.Equal(recent[1], history.Recent()[0]);
				Assert.Single(history.Read(recent[1], default));
				Assert.Throws<OperationCanceledException>(() => history.Read(recent[1], new CancellationToken(true)));
			}
			finally { TestRepoFactory.Cleanup(root); }
		}
	}
}
