using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class RevisionGraphScrollTests
	{
		[Theory]
		[InlineData(false, false, 1420)]
		[InlineData(true, false, 1420)]
		[InlineData(true, true, 1300)]
		[InlineData(true, true, 960)]
		public void WorktreeRefresh_DuringThumbDrag_PreservesScrollPosition(bool linked, bool edgeToEdge, int width)
		{
			string repo = TestRepoFactory.CreateWithWorktree();
			string root = Path.GetDirectoryName(repo);
			try
			{
				string wt = Path.Combine(root, "parent-worktrees", "wt-one");
				string common = Path.Combine(repo, ".git");
				string active = linked ? wt : repo;
				for (int i = 0; i < 48; i++)
					TestRepoFactory.GitOutput(active, "commit --allow-empty -qm filler");
				var module = new GitModule(active, common, linked ? Path.Combine(common, "worktrees", "wt-one") : null, null);
				HeadlessAppBootstrap.Run(() =>
				{
					var previous = ForkPlusSettings.Default.RevisionListOrientation;
					ForkPlusSettings.Default.RevisionListOrientation = edgeToEdge && width == 1300
						? RevisionListOrientation.Horizontal : RevisionListOrientation.Automatic;
					var control = new RepositoryUserControl();
					control.OpenRepository(module);
					var window = new CustomWindow { Width = width, Height = 760, Content = control };
					window.Show();
					try
					{
						control.InvalidateAndRefresh(SubDomain.All);
						var graph = control.Content.RevisionListViewUserControl;
						Assert.True(UiClick.WaitFor(() => graph.RevisionsDataSource.Count >= 48));
						Dispatcher.UIThread.RunJobs();
						// Run the extra case flush with the resize zone after the responsive margin was applied.
						if (edgeToEdge)
						{
							control.RepositoryUserControlGrid.Margin = new Thickness(0);
							window.UpdateLayout();
							Assert.True(control.Content.HorizontalGridSplitter.IsVisible);
						}
						var list = graph.RevisionListView;
						var viewer = list.GetVisualDescendants().OfType<ScrollViewer>().First();
						var bar = viewer.GetVisualDescendants().OfType<ScrollBar>().First(b => b.Name == "PART_VerticalScrollBar");
						var thumb = bar.GetVisualDescendants().OfType<Thumb>().Single();
						var selected = graph.SelectedRevision;
						Assert.NotNull(selected);
						var point = viewer.TranslatePoint(new Point(80, 80), window).Value;
						window.MouseWheel(point, new Vector(0, -1), RawInputModifiers.None);
						Dispatcher.UIThread.RunJobs();
						double before = viewer.Offset.Y;
						Assert.True(before > 0);
						// 分别从中间、距离窗口右边缘不足 6px 的滑块区域起拖。
						double x = linked ? thumb.Bounds.Width - 3 : thumb.Bounds.Width / 2;
						var start = thumb.TranslatePoint(new Point(x, thumb.Bounds.Height / 2), window).Value;
						if (edgeToEdge)
						{
							Assert.InRange(window.Bounds.Width - start.X, 0, 6);
						}
						else
						{
							Assert.True(control.Content.VerticalGridSplitter.IsVisible);
							Assert.True(window.Bounds.Width - start.X > 300);
						}
						var mid = start + new Vector(0, 90);
						var end = mid + new Vector(0, 45);
						window.MouseMove(start);
						window.MouseDown(start, MouseButton.Left);
						try
						{
							window.MouseMove(mid, RawInputModifiers.LeftMouseButton);
							Dispatcher.UIThread.RunJobs();
							double dragged = viewer.Offset.Y;
							Assert.True(dragged > before, $"起拖点 {start}，拖动前后偏移 {before} → {dragged}");
							var viewport = viewer.Viewport;
							var bottom = graph.GetBottomShaInViewPort();
							Assert.NotNull(bottom);
							Assert.NotEqual(selected.Sha, bottom.Value);
							var other = linked ? repo : wt;
							TestRepoFactory.GitOutput(other, "checkout -q feature/two");
							control.InvalidateAndRefresh(SubDomain.Worktrees);
							Assert.True(UiClick.WaitFor(() => control.RepositoryData.Worktrees.WorktreesByFullReference.ContainsKey("refs/heads/feature/two")));
							Dispatcher.UIThread.RunJobs();
							Assert.Equal(dragged, viewer.Offset.Y, 1);
							Assert.Equal(viewport, viewer.Viewport);
							Assert.Equal(bottom, graph.GetBottomShaInViewPort());
							if (!linked)
							{
								// 主仓库的引用未变，仅更新 worktree 图标，无需重建行。
								Assert.Same(selected, graph.SelectedRevision);
							}
							var branch = control.RepositoryData.References.LocalBranches.Single(b => b.Name == "feature/two");
							var row = graph.RevisionsDataSource.FindRowBySha(branch.Sha).Value;
							var labels = graph.RevisionsDataSource.GetDecoratedRevisionAtRow(row).References.OfType<LocalBranchViewModel>();
							Assert.True(labels.Single(b => b.Name == "feature/two").IsWorktree);
							if (!linked)
							{
								Assert.False(labels.Single(b => b.Name == "feature/one").IsWorktree);
							}

							// 新增引用触发整表重建，恢复选中项也不应把滑块拉回第一行。
							TestRepoFactory.GitOutput(other, "branch extra");
							control.InvalidateAndRefresh(SubDomain.DefaultRefresh);
							Assert.True(UiClick.WaitFor(() => control.RepositoryData.References.LocalBranches.Any(b => b.Name == "extra")));
							Dispatcher.UIThread.RunJobs();
							Assert.Equal(selected.Sha, graph.SelectedRevision.Sha);
							Assert.Equal(dragged, viewer.Offset.Y, 1);
							window.MouseMove(end, RawInputModifiers.LeftMouseButton);
							Dispatcher.UIThread.RunJobs();
							Assert.True(viewer.Offset.Y > dragged);
						}
						finally
						{
							window.MouseUp(end, MouseButton.Left);
						}
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(viewer.Offset.Y, bar.Value, 1);
						graph.Select(new[] { 0 });
						Dispatcher.UIThread.RunJobs();
						Assert.InRange(viewer.Offset.Y, 0, 1);
					}
					finally
					{
						window.Close();
						ForkPlusSettings.Default.RevisionListOrientation = previous;
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(root);
			}
		}
	}
}
