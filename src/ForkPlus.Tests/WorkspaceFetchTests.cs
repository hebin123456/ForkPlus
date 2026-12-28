using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.Jobs;
using Xunit;
using static ForkPlus.Tests.TestRepoFactory;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class WorkspaceFetchTests
	{
		private static string AdvanceRemote(string work)
		{
			string peer = Path.Combine(Path.GetDirectoryName(work), "other");
			GitOutput(peer, "commit --allow-empty -qm next");
			GitOutput(peer, "push -q origin main");
			return GitOutput(peer, "rev-parse HEAD");
		}

		[Fact]
		public void Overview_PullShowsPreviewBeforeWritingAndLeavesSkippedRowsAlone()
		{
			string work = CreateAheadBehind();
			string local = CreateClean();
			try
			{
				GitOutput(work, "switch -qc follow --track origin/main");
				string start = GitOutput(work, "rev-parse HEAD");
				string next = AdvanceRemote(work);
				var entries = new[] { new WorkspaceEntry(work), new WorkspaceEntry(local) };
				HeadlessAppBootstrap.Run(() =>
				{
					var host = new Window { Width = 920, Height = 585 };
					var view = new WorkspaceOverviewControl(() => entries, work, null, false, (_, _) => true, null, host.Close);
					host.Content = view;
					int previews = 0, count = 0, filtered = 0;
					string report = null;
					bool approve = false;
					using var handler = Window.WindowOpenedEvent.AddClassHandler<GitWorkflowWindow>((window, _) =>
					{
						Dispatcher.UIThread.Post(() =>
						{
							if (window.FilterBox.IsVisible)
							{
								report = string.Join("\n", window.ItemsList.Items.Cast<object>());
								window.FilterBox.Text = next.Trim()[..8];
								Dispatcher.UIThread.Post(() =>
								{
									filtered = window.ItemsList.ItemCount;
									ScreenshotHelper.Snap(window, "report", "batch-results");
									window.Close();
								});
								return;
							}
							previews++;
							count = window.ItemsList.ItemCount;
							window.Close(approve);
						});
					});
					try
					{
						host.Show();
						Assert.True(UiClick.WaitFor(() => view.SelectVisible.IsEnabled && view.Rows.ItemCount == 2));
						view.SelectVisible.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						UiClick.Click(view.PullButton);
						Assert.True(UiClick.WaitFor(() => previews == 1 && view.PullButton.IsEnabled));
						Assert.Equal(2, count);
						Assert.Equal(start, GitOutput(work, "rev-parse HEAD"));
						Assert.Equal(start, GitOutput(work, "rev-parse origin/main"));
						approve = true;
						UiClick.Click(view.PullButton);
						Assert.True(UiClick.WaitFor(() => previews == 2 && view.SelectVisible.IsEnabled));
						Assert.Equal(next, GitOutput(work, "rev-parse HEAD"));
						Assert.Equal(WorkspaceFetchState.Skipped, view.Rows.Items.Cast<WorkspaceRow>().Single(r => r.Path == local).FetchState);
						Assert.Equal(WorkspaceFetchState.Pulled, view.Rows.Items.Cast<WorkspaceRow>().Single(r => r.Path == work).FetchState);
						UiClick.Click(view.ReportButton);
						Assert.Equal(1, filtered);
						Assert.Contains(start.Trim()[..8] + " → " + next.Trim()[..8], report);
						Assert.Contains(local, report);
					}
					finally { view.Detach(); host.Close(); }
				});
			}
			finally { Cleanup(Path.GetDirectoryName(work)); Cleanup(local); }
		}

		[Fact]
		public async Task PullRejectsInProgressAndNewlyDivergedHistories()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string work = CreateAheadBehind();
			try
			{
				GitOutput(work, "switch -qc follow --track origin/main");
				var entry = new WorkspaceEntry(work);
				string marker = Path.Combine(work, ".git", "CHERRY_PICK_HEAD");
				File.WriteAllText(marker, GitOutput(work, "rev-parse HEAD"));
				Assert.NotNull((await WorkspaceOperations.PlanAsync(entry, default)).Skip);
				File.Delete(marker);
				GitOutput(work, "commit --allow-empty -qm local");
				string local = GitOutput(work, "rev-parse HEAD");
				var approved = await WorkspaceOperations.PlanAsync(entry, default);
				Assert.Null(approved.Skip);
				Assert.Equal(WorkspaceFetchState.Current, await WorkspaceOperations.PullAsync(entry, approved, default));
				Assert.Equal(local, GitOutput(work, "rev-parse HEAD"));
				AdvanceRemote(work);
				Assert.Equal(WorkspaceFetchState.Skipped, await WorkspaceOperations.PullAsync(entry, approved, default));
				Assert.Equal(local, GitOutput(work, "rev-parse HEAD"));
				Assert.False(File.Exists(Path.Combine(work, ".git", "MERGE_HEAD")));
			}
			finally { Cleanup(Path.GetDirectoryName(work)); }
		}

		[Fact]
		public async Task PullOnlyFastForwardsApprovedCleanBranches()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string work = CreateAheadBehind();
			string clean = CreateClean();
			try
			{
				var entry = new WorkspaceEntry(work);
				Assert.NotNull((await WorkspaceOperations.PlanAsync(new WorkspaceEntry(clean), default)).Skip);
				var diverged = await WorkspaceOperations.PlanAsync(entry, default);
				Assert.Equal("History diverged or was rewritten", diverged.Skip);
				GitOutput(work, "switch -q --detach HEAD");
				Assert.Equal("Detached HEAD", (await WorkspaceOperations.PlanAsync(entry, default)).Skip);
				GitOutput(work, "switch -qc follow --track origin/main");
				string old = GitOutput(work, "rev-parse HEAD");
				string next = AdvanceRemote(work);
				var ready = await WorkspaceOperations.PlanAsync(entry, default);
				Assert.Null(ready.Skip);
				File.WriteAllText(Path.Combine(work, "local.txt"), "stay");
				Assert.Equal("Local changes", (await WorkspaceOperations.PlanAsync(entry, default)).Skip);
				Assert.Equal(WorkspaceFetchState.Skipped, await WorkspaceOperations.PullAsync(entry, ready, default));
				Assert.Equal(old, GitOutput(work, "rev-parse HEAD"));
				File.Delete(Path.Combine(work, "local.txt"));
				GitOutput(work, "switch -qc same-tip --track origin/main");
				Assert.Equal(WorkspaceFetchState.Skipped, await WorkspaceOperations.PullAsync(entry, ready, default));
				GitOutput(work, "switch -q follow");
				var results = new ConcurrentQueue<WorkspaceFetchState>();
				await WorkspaceFetch.RunAsync([entry], (_, state, _) => results.Enqueue(state), default,
					new System.Collections.Generic.Dictionary<string, WorkspaceOperations.PullPlan> { [work] = ready });
				Assert.Equal(WorkspaceFetchState.Pulled, results.Last());
				Assert.Equal(next, GitOutput(work, "rev-parse HEAD"));
				Assert.Equal(old, GitOutput(work, "rev-parse same-tip"));
				Assert.Equal(WorkspaceFetchState.Current, await WorkspaceOperations.PullAsync(entry,
					await WorkspaceOperations.PlanAsync(entry, default), default));
			}
			finally { Cleanup(Path.GetDirectoryName(work)); Cleanup(clean); }
		}

		[Fact]
		public async Task WorktreeLockAndRepairValidateTheOriginalRegistration()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string work = CreateWithWorktree();
			string root = Path.GetDirectoryName(work);
			try
			{
				async Task<WorkspaceEntry> Linked() => (await WorkspaceScanner.WorktreesAsync(work, default))
					.Single(tree => !tree.IsMain && tree.BranchName == "feature/one");
				var tree = await Linked();
				Assert.True(await WorkspaceOperations.ChangeWorktreeAsync(work, tree, null, "保留 demo", default));
				var locked = await Linked();
				Assert.Equal("保留 demo", locked.LockReason);
				Assert.False(await WorkspaceOperations.ChangeWorktreeAsync(work, tree, null, null, default));
				Assert.True(await WorkspaceOperations.ChangeWorktreeAsync(work, locked, null, null, default));
				var moved = Path.Combine(root, "relocated tree");
				Directory.Move(tree.Path, moved);
				var missing = await Linked();
				Assert.True(missing.IsPrunable);
				GitOutput(work, "worktree add -q --detach ../unrelated HEAD");
				Assert.False(await WorkspaceOperations.ChangeWorktreeAsync(work, missing, Path.Combine(root, "unrelated"), null, default));
				Assert.False(await WorkspaceOperations.ChangeWorktreeAsync(work, missing, work, null, default));
				Assert.True(await WorkspaceOperations.ChangeWorktreeAsync(work, missing, moved, null, default));
				Assert.Equal(moved, (await Linked()).Path);
				Assert.False((await Linked()).IsPrunable);
			}
			finally { Cleanup(root); }
		}

		[Fact]
		public async Task SameCommonDirectory_SerializesAndCancelledWaiterDoesNotReleaseOwner()
		{
			string path = Path.GetTempPath();
			using var owner = await FetchGate.EnterAsync(path, default);
			using var cancel = new CancellationTokenSource();
			var waiter = FetchGate.EnterAsync(Path.TrimEndingDirectorySeparator(path), cancel.Token);
			Assert.False(waiter.IsCompleted);
			using var independent = await FetchGate.EnterAsync(Path.Combine(path, "other"), default);
			cancel.Cancel();
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter);
			var next = FetchGate.EnterAsync(path, default);
			Assert.False(next.IsCompleted);
			owner.Dispose();
			using var acquired = await next.WaitAsync(TimeSpan.FromSeconds(3));
		}

		[Fact]
		public async Task ScheduledBatch_CanCancelFromActivityManagerWhileWaiting()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = CreateClean();
			try
			{
				using var owner = await FetchGate.EnterAsync(Path.Combine(root, ".git"), default);
				var queue = new JobQueue();
				using var work = new CancellationTokenSource();
				var batch = WorkspaceFetch.ScheduleAsync(queue, new[] { new WorkspaceEntry(root) },
					(_, _, _) => throw new InvalidOperationException("Fetch must wait for the owner"), work);
				var job = Assert.Single(queue.GetJobHistory(_ => true));
				job.Monitor.Cancel();
				await Assert.ThrowsAnyAsync<OperationCanceledException>(() => batch.WaitAsync(TimeSpan.FromSeconds(8)));
				Assert.True(work.IsCancellationRequested);
				Assert.True(job.Monitor.IsCanceled);
			}
			finally { Cleanup(root); }
		}

		[Fact]
		public async Task Fetch_UpdatesTrackingRefsButPreservesWorkingCopyAndStaleRefs()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string work = CreateAheadBehind();
			string noRemote = CreateClean();
			try
			{
				string head = GitOutput(work, "rev-parse HEAD");
				string target = AdvanceRemote(work);
				GitOutput(work, "worktree add --detach -q ../linked");
				string linked = Path.Combine(Path.GetDirectoryName(work), "linked");
				GitOutput(work, "config fetch.prune true");
				GitOutput(work, "update-ref refs/remotes/origin/obsolete HEAD");
				string tracked = Path.Combine(work, "base.txt");
				File.AppendAllText(tracked, "stage\n");
				GitOutput(work, "add base.txt");
				File.AppendAllText(tracked, "uncommitted\n");
				string index = GitOutput(work, "write-tree");
				string fetchHead = Path.Combine(work, ".git", "FETCH_HEAD");
				File.WriteAllText(fetchHead, "saved\n");
				var results = new ConcurrentDictionary<string, WorkspaceFetchState>();
				var common = new ConcurrentBag<string>();
				var paths = new[] { work, work, linked, noRemote, Path.Combine(work, "absent") };
				await WorkspaceFetch.RunAsync(paths.Select(p => new WorkspaceEntry(p)), (entry, state, dir) =>
				{
					if (state == WorkspaceFetchState.Fetching) return;
					Assert.True(results.TryAdd(entry.Path, state));
					if (state == WorkspaceFetchState.Fetched) common.Add(dir);
				}, default);
				Assert.Equal(WorkspaceFetchState.Fetched, results[work]);
				Assert.Equal(WorkspaceFetchState.Fetched, results[linked]);
				Assert.Single(common.Distinct());
				Assert.Equal(WorkspaceFetchState.NoRemotes, results[noRemote]);
				Assert.Equal(WorkspaceFetchState.Unavailable, results[paths.Last()]);
				Assert.Equal(target, GitOutput(work, "rev-parse origin/main"));
				Assert.Equal(head, GitOutput(work, "rev-parse HEAD"));
				Assert.Equal(head, GitOutput(work, "rev-parse refs/remotes/origin/obsolete"));
				Assert.Equal(index, GitOutput(work, "write-tree"));
				Assert.EndsWith("stage\nuncommitted\n", File.ReadAllText(tracked));
				Assert.Equal("saved\n", File.ReadAllText(fetchHead));
			}
			finally
			{
				Cleanup(Path.GetDirectoryName(work));
				Cleanup(noRemote);
			}
		}

		[Fact]
		public async Task LinkedTrees_WithDifferentRemoteConfig_ReportIndependentOutcomes()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = CreateClean();
			try
			{
				GitOutput(root, "worktree add --detach -q linked");
				GitOutput(root, "config extensions.worktreeConfig true");
				var linked = Path.Combine(root, "linked");
				GitOutput(linked, "config --worktree remote.extra.url ../absent-origin.git");
				GitOutput(linked, "config --worktree remote.extra.fetch +refs/heads/*:refs/remotes/extra/*");
				var states = new ConcurrentDictionary<string, WorkspaceFetchState>();
				await WorkspaceFetch.RunAsync(new[] { new WorkspaceEntry(root), new WorkspaceEntry(linked) },
					(entry, state, _) => states[entry.Path] = state, default);
				Assert.Equal(WorkspaceFetchState.NoRemotes, states[root]);
				Assert.Equal(WorkspaceFetchState.Failed, states[linked]);
			}
			finally { Cleanup(root); }
		}

		[Fact]
		public async Task LinkedTrees_SameRelativeUrlCanPointToDifferentRemotes()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string work = CreateAheadBehind();
			try
			{
				GitOutput(work, "remote set-url origin ../remote.git");
				GitOutput(work, "worktree add --detach -q linked");
				var linked = Path.Combine(work, "linked");
				var states = new ConcurrentDictionary<string, WorkspaceFetchState>();
				await WorkspaceFetch.RunAsync(new[] { new WorkspaceEntry(work), new WorkspaceEntry(linked) },
					(entry, state, _) => states[entry.Path] = state, default);
				Assert.Equal(WorkspaceFetchState.Fetched, states[work]);
				Assert.Equal(WorkspaceFetchState.Failed, states[linked]);
			}
			finally { Cleanup(Path.GetDirectoryName(work)); }
		}

		[Fact]
		public async Task LinkedTrees_WorktreeUrlRewriteCanChangeFetchOutcome()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string work = CreateAheadBehind();
			try
			{
				GitOutput(work, "worktree add --detach -q linked");
				GitOutput(work, "config extensions.worktreeConfig true");
				string linked = Path.Combine(work, "linked");
				string url = GitOutput(work, "remote get-url origin").TrimEnd();
				GitOutput(linked, $"config --worktree url.missing.git.insteadOf \"{url}\"");
				var states = new ConcurrentDictionary<string, WorkspaceFetchState>();
				await WorkspaceFetch.RunAsync(new[] { new WorkspaceEntry(work), new WorkspaceEntry(linked) },
					(entry, state, _) => states[entry.Path] = state, default);
				Assert.Equal(WorkspaceFetchState.Fetched, states[work]);
				Assert.Equal(WorkspaceFetchState.Failed, states[linked]);
			}
			finally { Cleanup(Path.GetDirectoryName(work)); }
		}

		[Theory]
		[InlineData("fatal: Authentication failed for 'https://example.invalid/repo'", "Authentication")]
		[InlineData("fatal: Could not resolve host", "Network")]
		[InlineData("error: cannot lock ref", "Rejected")]
		[InlineData("unknown diagnostic", "Failed")]
		public void Failure_CategorizesWithoutDisplayingGitOutput(string stderr, string expected)
		{
			var state = WorkspaceFetch.Classify(stderr);
			Assert.Equal(expected, state.ToString());
			Assert.True(WorkspaceFetch.CanRetry(state));
			Assert.False(WorkspaceFetch.CanRetry(WorkspaceFetchState.NoRemotes));
			Assert.False(WorkspaceFetch.CanRetry(WorkspaceFetchState.Stopped));
		}

		[Fact]
		public async Task CanceledBatch_DoesNotFetch()
		{
			string work = CreateAheadBehind();
			try
			{
				string before = GitOutput(work, "rev-parse origin/main");
				AdvanceRemote(work);
				using var cancel = new CancellationTokenSource();
				await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
					WorkspaceFetch.RunAsync(new[] { new WorkspaceEntry(work) }, (_, _, _) => cancel.Cancel(), cancel.Token));
				Assert.Equal(before, GitOutput(work, "rev-parse origin/main"));
			}
			finally { Cleanup(Path.GetDirectoryName(work)); }
		}

		[Fact]
		public void Overview_FetchesVisibleSelectionAndRetriesOnlyFailures()
		{
			string work = CreateAheadBehind();
			string failing = CreateClean();
			string skipped = CreateClean();
			try
			{
				string expected = AdvanceRemote(work);
				GitOutput(failing, "remote add origin ../missing-remote.git");
				var entries = new[] { new WorkspaceEntry(work, "Client"), new WorkspaceEntry(failing, "Backend"),
					new WorkspaceEntry(skipped, "Local"), new WorkspaceEntry(Path.Combine(work, "missing"), "Missing") };
				HeadlessAppBootstrap.Run(() =>
				{
					var host = new Window { Width = 1080, Height = 678 };
					WorkspaceStatus published = null;
					var dialog = new WorkspaceOverviewControl(() => entries, work, null, false, (_, _) => true,
						(_, statuses) => statuses.TryGetValue(work, out published), host.Close);
					host.Content = dialog;
					try
					{
						host.Show();
						WorkspaceRow Row(string path) => dialog.Rows.Items.Cast<WorkspaceRow>().Single(r => r.Path == path);
						Assert.True(UiClick.WaitFor(() => dialog.SelectVisible.IsEnabled && dialog.Rows.ItemCount == 4));
						Assert.False(dialog.FetchButton.IsEnabled);
						Assert.Equal(1, Row(work).Status.Behind);
						dialog.SelectVisible.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						Assert.False(Row(entries[3].Path).Marked);
						dialog.SearchBox.Text = "Backend";
						Dispatcher.UIThread.RunJobs();
						Assert.Single(dialog.Rows.Items);
						dialog.SearchBox.Text = "";
						Dispatcher.UIThread.RunJobs();
						Assert.True(Row(failing).Marked);
						Assert.False(Row(work).Marked);
						dialog.SelectVisible.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						dialog.FetchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						Assert.True(UiClick.WaitFor(() => dialog.RetryButton.IsVisible && dialog.SelectVisible.IsEnabled));
						Assert.Equal(WorkspaceFetchState.Fetched, Row(work).FetchState);
						Assert.Equal(WorkspaceFetchState.NoRemotes, Row(skipped).FetchState);
						Assert.True(Row(failing).Retryable);
						Assert.Equal(2, Row(work).Status.Behind);
						Assert.Same(Row(work).Status, published);
						Assert.Equal(expected, GitOutput(work, "rev-parse origin/main"));
						ScreenshotHelper.Snap(host, "02-fetch", "workspace-overview");
						AdvanceRemote(work);
						GitOutput(failing, "remote set-url origin \"" + Path.Combine(Path.GetDirectoryName(work), "remote.git") + "\"");
						dialog.RetryButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						Assert.True(UiClick.WaitFor(() => dialog.SelectVisible.IsEnabled && !dialog.RetryButton.IsVisible));
						Assert.Equal(WorkspaceFetchState.Fetched, Row(failing).FetchState);
						Assert.Equal(expected, GitOutput(work, "rev-parse origin/main"));
					}
					finally { dialog.Detach(); host.Close(); }
				});
			}
			finally
			{
				Cleanup(Path.GetDirectoryName(work));
				Cleanup(failing);
				Cleanup(skipped);
			}
		}
	}
}
