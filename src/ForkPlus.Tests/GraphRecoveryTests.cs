using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Reflection;
using System.Threading;
using ForkPlus.Git;
using ForkPlus.Jobs;
using ForkPlus.UI;
using ForkPlus.UI.UserControls;
using Xunit;
using static ForkPlus.Tests.RevisionListLoadPerfTests;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class GraphRecoveryTests
	{
		private static IList Rows(RevisionsDataSource source) =>
			(IList)typeof(RevisionsDataSource).GetField("_decoratedRevisions", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(source);

		private static RevisionHeader[] Headers(Sha[] input) =>
			input.Select(id => new RevisionHeader(UserIdentity.Dummy, DateTime.UtcNow, id.ToString(), false)).ToArray();

		[Fact]
		public void DelayedSearchAndMenuCallbacks_AreSafeBeforeTheRepositoryIsAttached()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
				var list = new RevisionListViewUserControl();
				Assert.Null(list.RepositoryUserControl);
				typeof(RevisionListViewUserControl).GetMethod("RefreshContextSearch", flags)
					.Invoke(list, new object[] { "delayed" });
				var account = new AccountRepositoriesTabItem();
				typeof(AccountRepositoriesTabItem).GetMethod("UpdateList", flags)
					.Invoke(account, new object[] { "filter" });
				var menu = new MainWindowMenuManager(new Avalonia.Controls.Menu());
				typeof(MainWindowMenuManager).GetMethod("RefreshRepositoryItemState", flags).Invoke(menu, null);
			});
		}

		[Fact]
		public void HundredThousandRows_DeepJumpsLoadOnlyVisitedPages()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var source = CreateLinearSource(100000);
				source.HeaderReader = (_, ids) => Headers(ids);
				var positions = new[] { 0, 90001, 99999, 123, 89999, 100, 90001, 0 };
				for (int iteration = 0; iteration < 20; iteration++)
					foreach (int index in positions)
					{
						var row = source.GetDecoratedRevisionAtRow(index);
						Assert.Equal(source.ShaAtRow(index), row.Sha);
						Assert.Equal(0, row.GraphInfo.CurrentCommitColumn);
					}
				Assert.True(UiClick.WaitFor(() => positions.All(i => source.GetDecoratedRevisionAtRow(i).IsRevisionHeaderLoaded)));
				Assert.True(Rows(source).OfType<DecoratedRevision>().Count() <= 500);
			});
		}

		[Fact]
		public void MergesAcrossPageBoundaries_MatchAStraightTraversal()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var ids = Enumerable.Range(1, 5000).Select(i => Sha.Parse(i.ToString("x40")).Value).ToArray();
				var parents = new List<Sha>();
				var indexes = new int[ids.Length];
				for (int i = 0; i < ids.Length; i++)
				{
					indexes[i] = parents.Count;
					if (i + 1 < ids.Length) parents.Add(ids[i + 1]);
					if (i % 43 == 0 && i + 129 < ids.Length) parents.Add(ids[i + 129]);
				}
				var storage = new RevisionStorage(ids, parents.ToArray(), indexes, false, 0);
				var sequential = new RevisionsDataSource();
				var jumps = new RevisionsDataSource();
				foreach (var ds in new[] { sequential, jumps })
					ds.Reload(new JobQueue(), storage, RepositoryStashes.Empty, RepositoryReferences.Empty,
						RepositoryRemotes.Empty, RepositoryWorktrees.Empty, false, false, CollapseState.Empty, UserColors.Empty, null);
				for (int i = 0; i < ids.Length; i += 100) sequential.GetDecoratedRevisionAtRow(i);
				var random = new Random(73);
				for (int i = 0; i < 100; i++)
				{
					int index = random.Next(ids.Length);
					var a = sequential.GetDecoratedRevisionAtRow(index).GraphInfo;
					var b = jumps.GetDecoratedRevisionAtRow(index).GraphInfo;
					Assert.Equal(a.CurrentCommitColumn, b.CurrentCommitColumn);
					Assert.Equal(a.CurrentCommitLineId, b.CurrentCommitLineId);
					Assert.Equal(a.Lines, b.Lines);
				}
			});
		}

		[Fact]
		public void LateHeaderResponse_CannotOverwriteNewGeneration()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				using var release = new ManualResetEventSlim();
				using var started = new ManualResetEventSlim();
				var source = CreateLinearSource(4);
				source.HeaderReader = (_, ids) =>
				{
					started.Set();
					release.Wait(TimeSpan.FromSeconds(5));
					return ids.Select(_ => new RevisionHeader(UserIdentity.Dummy, default, "old", false)).ToArray();
				};
				var old = source.GetDecoratedRevisionAtRow(0);
				Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
				source.Reload(new JobQueue(), source.RevisionStorage, RepositoryStashes.Empty, RepositoryReferences.Empty,
					RepositoryRemotes.Empty, RepositoryWorktrees.Empty, false, false, CollapseState.Empty, UserColors.Empty, null);
				source.HeaderReader = (_, ids) => Headers(ids);
				var fresh = source.GetDecoratedRevisionAtRow(0);
				release.Set();
				Assert.True(UiClick.WaitFor(() => fresh.IsRevisionHeaderLoaded));
				Assert.Equal(fresh.Sha.ToString(), fresh.Subject);
				Assert.False(old.IsRevisionHeaderLoaded);
			});
		}

		[Fact]
		public void RowZero_RecoversFromShortReadAndException_WithoutScrolling()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var source = CreateLinearSource(111);
				int loads = 0, failed = 0;
				source.HeaderFailuresChanged += n => failed = n;
				source.HeaderReader = (_, ids) => Interlocked.Increment(ref loads) switch
				{
					1 => throw new InvalidOperationException("transient"),
					2 => Headers(ids[..3]),
					_ => Headers(ids)
				};
				var first = source.GetDecoratedRevisionAtRow(0);
				for (int i = 0; i < 50; i++) source.GetDecoratedRevisionAtRow(1);
				Assert.True(UiClick.WaitFor(() => failed == 1));
				Assert.False(first.IsRevisionHeaderLoaded);
				Assert.Equal(2, loads);
				source.RetryHeaders();
				Assert.True(UiClick.WaitFor(() => first.IsRevisionHeaderLoaded));
				Assert.Equal(first.Sha.ToString(), first.Subject);
				Assert.Equal(0, failed);
				Assert.Equal(3, loads);
			});
		}

		[Fact]
		public void FailedPartialPage_CanRetryAfterAppendBeforeAnyNewRowIsRealized()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var source = CreateLinearSource(25);
				int failures = 0;
				source.HeaderFailuresChanged += n => failures = n;
				source.HeaderReader = (_, _) => Array.Empty<RevisionHeader>();
				var first = source.GetDecoratedRevisionAtRow(0);
				Assert.True(UiClick.WaitFor(() => failures == 1));
				source.Extend(CreateLinearSource(130).RevisionStorage);
				source.HeaderReader = (_, ids) => Headers(ids);
				source.RetryHeaders();
				Assert.True(UiClick.WaitFor(() => first.IsRevisionHeaderLoaded));
				Assert.True(source.GetDecoratedRevisionAtRow(99).IsRevisionHeaderLoaded);
				Assert.Equal(0, failures);
			});
		}

		[Fact]
		public void ExtendWhileLoading_PartialPageGetsItsNewHeaders()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var source = CreateLinearSource(25);
				source.HeaderReader = (_, ids) => Headers(ids);
				var first = source.GetDecoratedRevisionAtRow(0);
				source.Extend(CreateLinearSource(130).RevisionStorage);
				var tail = source.GetDecoratedRevisionAtRow(99);
				Assert.True(UiClick.WaitFor(() => tail.IsRevisionHeaderLoaded && first.IsRevisionHeaderLoaded));
				Assert.Equal(tail.Sha.ToString(), tail.Subject);
			});
		}

		[Fact]
		public void Extend_OneNotification_RetainsSelectionAndCreatesRowsOnDemand()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var source = CreateLinearSource(20000);
				var selected = source.GetDecoratedRevisionAtRow(0);
				var changes = new List<NotifyCollectionChangedEventArgs>();
				source.CollectionChanged += (_, args) => changes.Add(args);
				source.Extend(CreateLinearSource(30000).RevisionStorage);
				Assert.True(Rows(source).OfType<DecoratedRevision>().Count() <= 100);
				var change = Assert.Single(changes);
				Assert.Equal(NotifyCollectionChangedAction.Add, change.Action);
				Assert.Equal(20000, change.NewStartingIndex);
				Assert.Equal(10000, change.NewItems.Count);
				Assert.Same(selected, source.GetDecoratedRevisionAtRow(0));
				Assert.Same(source.GetDecoratedRevisionAtRow(20005), change.NewItems[5]);
				Assert.Equal(20005, ((IList)source).IndexOf(change.NewItems[5]));
			});
		}

		[Fact]
		public void SparseJumps_PreserveGraphAndAvoidMaterializingSkippedPages()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var source = CreateLinearSource(20000);
				foreach (int index in new[] { 18001, 131, 19999, 0, 18200, 18001 })
				{
					var row = source.GetDecoratedRevisionAtRow(index);
					Assert.Equal(source.ShaAtRow(index), row.Sha);
					Assert.Equal(index, ((IList)source).IndexOf(row));
					Assert.Equal(0, row.GraphInfo.CurrentCommitColumn);
					Assert.Equal(index == 19999 ? byte.MaxValue : 0, Assert.Single(row.GraphInfo.Lines).BottomColumn);
				}
				source.SetContextSearch(null);
				source.SetSidebarSearch(null);
				source.RefreshTheme();
				Assert.True(Rows(source).OfType<DecoratedRevision>().Count() <= 500);
			});
		}
	}
}
