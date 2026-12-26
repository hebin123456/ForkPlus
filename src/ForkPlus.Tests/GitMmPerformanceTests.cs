using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class GitMmPerformanceTests
	{
		[Theory]
		[InlineData("", 0, 0, false)]
		[InlineData(" M file\0?? untracked\0 D gone\0", 3, 0, false)]
		[InlineData(" A intent-to-add\0 R new\0UU old\0", 2, 0, false)]
		[InlineData("R  new\0AA old\0C  copy\0UU src\0 M changed\nname\0", 3, 0, true)]
		[InlineData("DD a\0AU b\0UD c\0UA d\0DU e\0AA f\0UU g\0", 7, 7, true)]
		[InlineData("MM both\0AD added then deleted\0", 2, 0, true)]
		public void StatusCountsPathsOnce(string body, int changed, int conflicts, bool staged)
		{
			Assert.Equal((changed, conflicts, staged), GetChangedFilesCountGitCommand.SummarizeStatus(body));
		}

		[Fact]
		public void ScannerFindsNestedWorktreesAndSkipsMetadata()
		{
			string root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				Directory.CreateDirectory(Path.Combine(root, ".git"));
				Directory.CreateDirectory(Path.Combine(root, ".git", "hidden", ".git"));
				string nested = Directory.CreateDirectory(Path.Combine(root, "team", "nested")).FullName;
				File.WriteAllText(Path.Combine(nested, ".git"), "gitdir: /example");
				Directory.CreateDirectory(Path.Combine(root, "node_modules", "ignored", ".git"));
				Assert.Equal(2, GitMmUserControl.CountSubrepos(root));
			}
			finally
			{
				TestRepoFactory.Cleanup(root);
			}
		}

		[Fact]
		public void ScanRespectsDepthFindsMmPointersAndDoesNotFollowDirectoryLoops()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				string pointers = Directory.CreateDirectory(Path.Combine(root, ".mm", "projects", "a", "b", "c")).FullName;
				string target = Directory.CreateDirectory(Path.Combine(root, "deep", "child", "repo")).FullName;
				File.WriteAllText(Path.Combine(target, ".git"), "gitdir: " + pointers);
				File.WriteAllText(Path.Combine(pointers, "config"), "[core]\n\tworktree = " +
					Path.GetRelativePath(pointers, target).Replace('\\', '/') + "\n");
				Directory.CreateDirectory(Path.Combine(root, "visible", "atlimit", ".git"));
				Directory.CreateDirectory(Path.Combine(root, "visible", "atlimit", "pastlimit", ".git"));
				if (!OperatingSystem.IsWindows())
					Directory.CreateSymbolicLink(Path.Combine(root, "loop"), root);
				var paths = GitMmUserControl.ScanSubrepos(root, 1, out var modules);
				Assert.Equal(2, paths.Count);
				Assert.Contains(GitMmUserControl.NormalizePath(target), modules);
				Directory.CreateDirectory(Path.Combine(root, "another", ".git"));
				Assert.Equal(3, GitMmUserControl.ScanSubrepos(root, 1, out _).Count);
				Assert.Throws<OperationCanceledException>(() => GitMmUserControl.CountSubrepos(root,
					new System.Threading.CancellationToken(true)));
			}
			finally
			{
				if (!OperatingSystem.IsWindows() && Directory.Exists(Path.Combine(root, "loop")))
					Directory.Delete(Path.Combine(root, "loop"));
				TestRepoFactory.Cleanup(root);
			}
		}

		[Fact]
		public void ScanKeepsSubmoduleFlagsAndDeduplicatesLinkedCheckouts()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = Directory.CreateTempSubdirectory().FullName;
			string alias = Path.Combine(root, "alias");
			string cycle = Path.Combine(root, "loop");
			try
			{
				Directory.CreateDirectory(Path.Combine(root, ".git"));
				string child = Path.Combine(root, "nested", "app");
				Directory.CreateDirectory(Path.Combine(child, ".git"));
				File.WriteAllText(Path.Combine(root, ".gitmodules"), "[submodule \"app\"]\n\tpath = nested/app\n");
				if (!OperatingSystem.IsWindows())
				{
					Directory.CreateSymbolicLink(alias, child);
					Directory.CreateSymbolicLink(cycle, root);
				}
				var repos = GitMmUserControl.ScanSubrepos(root, 4, out var modules);
				Assert.Equal(new[] { root, child }, repos);
				Assert.Equal(child, Assert.Single(modules));
			}
			finally
			{
				if (Directory.Exists(alias)) Directory.Delete(alias);
				if (Directory.Exists(cycle)) Directory.Delete(cycle);
				TestRepoFactory.Cleanup(root);
			}
		}

		[Fact]
		public void RealSubrepoTracksStagedStatsAndRename()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string path = Path.Combine(root, "repoA");
				var item = new GitMmSubrepoItem(path, root, false);
				File.AppendAllText(Path.Combine(path, "a.txt"), "more\n");
				var state = GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor());
				Assert.Equal((1, 0, 0), (state.ChangedFilesCount, state.StagedAdded, state.StagedDeleted));
				TestRepoFactory.GitOutput(path, "add a.txt");
				TestRepoFactory.GitOutput(path, "mv a2.txt renamed.txt");
				state = GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor());
				Assert.Equal((2, 1, 0), (state.ChangedFilesCount, state.StagedAdded, state.StagedDeleted));
				Assert.False(state.HasConflicts);
			}
			finally
			{
				TestRepoFactory.Cleanup(root);
			}
		}

		[Fact]
		public void MainWithoutOriginHeadIsNotFlaggedAsFeatureBranch()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = TestRepoFactory.CreateBasic();
			try
			{
				var item = new GitMmSubrepoItem(root, root, true);
				var state = GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor());
				Assert.Equal("main", state.DefaultBranch);
				Assert.False(state.IsNonDefaultBranch);
				TestRepoFactory.GitOutput(root, "checkout -qb feature");
				state = GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor());
				Assert.True(state.IsNonDefaultBranch);
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void ExplicitOriginHeadTakesPriorityAndBranchNamesAreCaseSensitive()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = TestRepoFactory.CreateBasic();
			try
			{
				TestRepoFactory.GitOutput(root, "update-ref refs/remotes/origin/Main HEAD");
				TestRepoFactory.GitOutput(root, "symbolic-ref refs/remotes/origin/HEAD refs/remotes/origin/Main");
				var item = new GitMmSubrepoItem(root, root, true);
				var state = GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor());
				Assert.Equal("Main", state.DefaultBranch);
				Assert.True(state.IsNonDefaultBranch);
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void PostFetchStatus_ReusesOnlyMatchingSnapshotAndRechecksDefaultBranch()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = TestRepoFactory.CreateBasic();
			try
			{
				var item = new GitMmSubrepoItem(root, root, false);
				Assert.Equal("main", GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor()).DefaultBranch);
				TestRepoFactory.GitOutput(root, "update-ref refs/remotes/origin/trunk HEAD");
				TestRepoFactory.GitOutput(root, "symbolic-ref refs/remotes/origin/HEAD refs/remotes/origin/trunk");
				item.RuntimeStateUpdatedAtUtc = DateTime.UtcNow;
				item.InvalidateReferences();
				Assert.Null(item.RuntimeStateUpdatedAtUtc);

				var refreshed = new WorkspaceStatus(new WorkspaceEntry(root));
				refreshed.Accept("# branch.head main");
				refreshed.Accept("# branch.ab +4 -2");
				var state = GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor(), refreshed);
				Assert.Equal("trunk", state.DefaultBranch);
				Assert.True(state.IsNonDefaultBranch);
				Assert.Equal((4, 2), (state.AheadCount, state.BehindCount));

				var sibling = refreshed.ForEntry(new WorkspaceEntry(Path.Combine(root, "linked")));
				state = GitMmUserControl.GetSubrepoRuntimeState(item, new JobMonitor(), sibling);
				Assert.Equal((0, 0), (state.AheadCount, state.BehindCount));
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void NumStatIgnoresBinaryAndAcceptsMixedLineEndings()
		{
			var result = new GitRequestResult(0, "2\t3\tfile\r\n-\t-\tbinary\n1\t0\tfrom => to\r4\t1\tlast", "");
			Assert.Equal((7, 4), result.ParseNumStat());
		}

		[Fact]
		public void SavedOrderKeepsRootFirstAndNewEntriesInScanOrder()
		{
			var paths = new[] { "ws/c", "ws/b", "ws", "ws/a" };
			var saved = new[] { "ws/b/", "ws/removed", "ws/b", "ws" };
			Assert.Equal(new[] { "ws", "ws/b", "ws/c", "ws/a" }, GitMmUserControl.OrderSubrepos(paths, "ws", saved));
		}

		[Fact]
		public void BatchedRegistrationTracksRenamesAndRemoval()
		{
			var manager = new RepositoryManager(Array.Empty<string>(), 4, Array.Empty<string>(), Array.Empty<RepositoryManager.Repository>());
			string a = Path.GetFullPath("repoA"), b = Path.GetFullPath("repoB");
			manager.AddRepositories(new[] { a, b, a });
			var original = manager.Repositories;
			Assert.Equal(2, original.Length);
			Assert.NotNull(manager.FindRepository(a));
			manager.RenameRepository(a, "alias");
			manager.AddRepositories(new[] { b, a });
			Assert.Same(original, manager.Repositories);
			Assert.Equal("alias", manager.FindRepository(a)?.Alias);
			manager.DeleteRepositories(new[] { original[0].Path }, addToIgnore: false);
			Assert.Null(manager.FindRepository(a));
			Assert.NotNull(manager.FindRepository(b));
		}

		[Fact]
		public void OutputRetainsLatestLinesAndReusesCleanSnapshot()
		{
			string root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				HeadlessAppBootstrap.ExpectErrorDialogs();
				HeadlessAppBootstrap.Run(() =>
				{
					var mm = new GitMmUserControl(root);
					Assert.True(UiClick.WaitFor(() => !mm.IsGitMmBusy));
					mm.ClearOutput();
					for (int i = 0; i < 4100; i++)
					{
						mm.AppendOutput($"\u001b[32m{i}\u001b[0m");
					}
					string output = mm.GetOutputText();
					Assert.Equal(string.Join("\n", Enumerable.Range(100, 4000)), output);
					Assert.Same(output, mm.GetOutputText());
					mm.AppendOutput("done");
					Assert.EndsWith("\ndone", mm.GetOutputText());
					mm.ClearOutput();
					Assert.False(mm.HasOutput);
					Assert.Empty(mm.GetOutputText());
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(root);
			}
		}
	}

	[Collection("HeadlessAvalonia")]
	public class FileListAndPagingTests
	{
		[Fact]
		public void IncrementalRefreshWinsOverPendingRebuild()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var list = new FileListUserControl { Mode = FileListMode.Tree };
				var a = new ChangedFile("a/src/file.txt", StatusType.Modified);
				var b = new ChangedFile("b/src/file.txt", StatusType.Modified);
				var c = new ChangedFile("a/src/other.txt", StatusType.Modified);
				list.SetItemSource(new[] { a, b }, forceRefresh: true, restoreSelection: false);
				var pending = list.SetItemSourceAsync(new[] { b }, forceRefresh: true, restoreSelection: false);
				list.SetItemSource(new[] { a, c }, forceRefresh: false, restoreSelection: false);
				Assert.True(UiClick.WaitFor(() => pending.IsCompleted));
				pending.GetAwaiter().GetResult();
				Assert.Equal(new[] { a.Path, c.Path }, list.ExpandedItems.Select(file => file.Path));
				Assert.Single(list.TreeView.RootItem.Children);
			});
		}

		[Fact]
		public void PrefetchSkipsEmptyAndAlreadyLoadedPartialPages()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				Assert.Null(RevisionsDataSource.Page.FromRow(199, 200).NextPage);
				var first = RevisionsDataSource.Page.FromRow(99, 101);
				var rows = new List<DecoratedRevision>();
				Assert.Equal(1, first.RevisionHeadersPreloadPossible(99, rows)?.Index);
				var last = new DecoratedRevision(100, null, false, null, false, default, default, false, null, null);
				rows.AddRange(Enumerable.Repeat(last, 101));
				Assert.NotNull(first.RevisionHeadersPreloadPossible(99, rows));
				last.SetRevisionHeader(default, 0);
				Assert.Null(first.RevisionHeadersPreloadPossible(99, rows));
			});
		}
	}
}
