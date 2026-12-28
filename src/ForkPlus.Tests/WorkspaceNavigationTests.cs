using System;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.UI.UserControls;
using Xunit;
using Xunit.Abstractions;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class WorkspaceNavigationTests
	{
		private readonly ITestOutputHelper _output;
		public WorkspaceNavigationTests(ITestOutputHelper output) => _output = output;

		[Fact]
		public void DesktopHistory_RealRepositoryScrollAndTabReturn()
		{
			string repo = TestRepoFactory.CreateGraphHistory();
			string other = TestRepoFactory.CreateBranches();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						var graph = control.Content.RevisionListViewUserControl;
						var list = graph.RevisionListView;
						Assert.True(UiClick.WaitFor(() => graph.RevisionsDataSource.Count >= 1000), graph.RevisionsDataSource.Count.ToString());
						var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().First();
						Assert.True(UiClick.WaitFor(() => scroll.Extent.Height > 30 * scroll.Viewport.Height && scroll.Viewport.Height > 0));
						var times = new double[32];
						int containers = 0;
						double page = scroll.Viewport.Height;
						for (int i = -3; i < times.Length; i++)
						{
							var watch = Stopwatch.StartNew();
							scroll.Offset = new Vector(0, (i + 4) * page);
							Dispatcher.UIThread.RunJobs();
							using var frame = window.CaptureRenderedFrame();
							Assert.NotNull(frame);
							if (i >= 0) times[i] = watch.Elapsed.TotalMilliseconds;
							containers = Math.Max(containers, list.GetRealizedContainers().Count());
						}
						Array.Sort(times);
						_output.WriteLine($"UI7 Desktop rows={graph.RevisionsDataSource.Count} max={containers} mean={times.Average():F1} median={times[16]:F1} p95={times[30]:F1} ms");
						Assert.InRange(containers, 1, 80);
						Assert.True(scroll.Offset.Y >= 30 * page);
						Assert.All(list.GetRealizedContainers(), row =>
							Assert.Equal(scroll.Viewport.Width, row.Width, 1));
						Assert.True(graph.SelectedIndex >= 0);

						// Keep a selected revision outside the viewport. Switching tabs must
						// not snap the list to it, even with a queued repository refresh.
						var sha = graph.SelectedRevision.Sha;
						double offset = scroll.Offset.Y;
						Assert.True(window.TabManager.OpenRepository(other));
						Assert.True(UiClick.WaitFor(() => window.TabManager.ActiveRepositoryUserControl?.RepositoryData != null));
						var second = window.TabManager.ActiveRepositoryUserControl;
						Assert.NotSame(control, second);
						second.ActivateCommitView();
						second.Content.CommitUserControl.FullCommitMessage = "Another repository\n\nDraft B";
						for (int i = 0; i < 3; i++)
						{
							window.TabManager.SelectPreviousTab();
							Dispatcher.UIThread.RunJobs();
							Assert.Same(control, window.TabManager.ActiveRepositoryUserControl);
							Assert.Equal(sha, graph.SelectedRevision.Sha);
							Assert.Equal(offset, scroll.Offset.Y, 1);
							control.ActivateCommitView();
							if (i == 0) control.Content.CommitUserControl.FullCommitMessage = "First repository\n\nDraft A";
							Assert.Contains("Draft A", control.Content.CommitUserControl.FullCommitMessage);
							control.ActivateRevisionView();
							Dispatcher.UIThread.RunJobs();
							Assert.Equal(offset, scroll.Offset.Y, 1);
							window.TabManager.SelectNextTab();
							Dispatcher.UIThread.RunJobs();
							Assert.Same(second, window.TabManager.ActiveRepositoryUserControl);
							Assert.Contains("Draft B", second.Content.CommitUserControl.FullCommitMessage);
						}
					}
					finally
					{
						E2eMainWindowHarness.CloseRepositoryTab(window, other);
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(other);
				TestRepoFactory.Cleanup(repo);
			}
		}
	}
}
