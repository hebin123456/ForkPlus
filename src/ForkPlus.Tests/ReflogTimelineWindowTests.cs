using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Media;
using Avalonia.VisualTree;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.Undo;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class ReflogTimelineWindowTests
	{
		[Fact]
		public void PagingKeepsSelectorsAndRejectsAnExternalHeadMove()
		{
			string repo = TestRepoFactory.CreateHistoryRewrite();
			try
			{
				var path = System.IO.Path.Combine(repo, ".git", "logs", "HEAD");
				var last = System.IO.File.ReadLines(path).Last();
				var prefix = last[..last.IndexOf('\t')];
				System.IO.File.AppendAllLines(path, Enumerable.Range(0, 500).Select(i => prefix + "\tmove " + i));
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					var dialog = new ReflogWindow(control);
					try
					{
						dialog.Show();
						var list = dialog.ReflogListView;
						Assert.True(UiClick.WaitFor(() => list.ItemCount == 200 && dialog.MoreButton.IsEnabled));
						var original = list.Items[0];
						list.SelectedIndex = 100;
						UiClick.Click(dialog.MoreButton);
						Assert.True(UiClick.WaitFor(() => list.ItemCount == 400 && dialog.MoreButton.IsEnabled));
						Assert.Same(original, list.Items[0]);
						Assert.Equal(100, list.SelectedIndex);
						Assert.Equal("move 299", Assert.IsType<ReflogViewItem>(list.Items[200]).RawReflogSubject);
						Assert.Equal(Enumerable.Range(0, 400), list.Items.OfType<ReflogViewItem>().Select(row => row.Index));
						TestRepoFactory.GitOutput(repo, "reset --keep HEAD");
						UiClick.Click(dialog.MoreButton);
						Assert.True(UiClick.WaitFor(() => !dialog.MoreButton.IsVisible && dialog.RefreshButton.IsEnabled));
						Assert.Equal(400, list.ItemCount);
						UiClick.Click(dialog.RefreshButton);
						Assert.True(UiClick.WaitFor(() => list.ItemCount == 200 && dialog.MoreButton.IsVisible));
						dialog.SearchBox.Text = "HEAD@{500}";
						Assert.True(UiClick.WaitFor(() => list.ItemCount == 0));
						UiClick.Click(dialog.MoreButton);
						Assert.True(UiClick.WaitFor(() => dialog.MoreButton.IsEnabled));
						Assert.Equal(0, list.ItemCount);
						UiClick.Click(dialog.MoreButton);
						Assert.True(UiClick.WaitFor(() => list.ItemCount == 1 && !dialog.MoreButton.IsVisible));
						Assert.Equal(500, Assert.IsType<ReflogViewItem>(list.Items[0]).Index);
						dialog.SearchBox.Text = "";
						Assert.True(UiClick.WaitFor(() => list.ItemCount == 508));
						Assert.True(Assert.IsType<ReflogViewItem>(list.Items[507]).IsLast);
					}
					finally
					{
						dialog.Close();
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public void ReflogWindow_IndexedEntry_ShowsFriendlyNameBadgeAndRelativeTime()
		{
			string repo = TestRepoFactory.CreateHistoryRewrite();
			try
			{
				HeadlessAppBootstrap.Run(delegate
				{
					RepositoryUserControl repoControl = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						// —— 预置：把第 2 新 reflog 条目（checkout main）的 sha 写进 undo-index ——
						List<ReflogEntry> reflog = new ReflogHistoryProvider().ReadHeadReflog(repoControl.GitModule);
						Assert.True(reflog.Count >= 3, "CreateHistoryRewrite 应产生多段 reflog（实际 " + reflog.Count + " 条）");
						ReflogEntry target = reflog[1];
						string friendlyName = "Checkout 'main'";
						new UndoIndexStore(repoControl.GitModule).Record(
							new UndoIndexEntry(target.Sha, friendlyName, target.TimestampUtc.Value, "Checkout") { ReflogSubject = target.ReflogSubject });

						// —— 开窗：构造即 LoadReflog → BuildViewItems left-outer join ——
						var dialog = new ReflogWindow(repoControl);
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						Assert.True(UiClick.WaitFor(delegate
						{
							return dialog.ReflogListView.ItemsSource != null
								&& dialog.ReflogListView.ItemsSource.OfType<ReflogViewItem>()
									.Any(delegate (ReflogViewItem i) { return i.IsIndexedOperation; });
						}), "sha 命中 undo-index 的条目应携带友好操作名（15s 超时）");

						List<ReflogViewItem> items = dialog.ReflogListView.ItemsSource.OfType<ReflogViewItem>().ToList();

						// —— 1) 命中条目：IsIndexedOperation + 友好名；未命中条目：降级原始消息 ——
						ReflogViewItem hit = items.First(delegate (ReflogViewItem i) { return i.Index == target.Index; });
						Assert.True(hit.IsIndexedOperation, "命中 sha 的条目应标记 IsIndexedOperation");
						Assert.Equal(friendlyName, hit.OperationName);
						Assert.Contains(hit.RawReflogSubject, hit.TooltipText, StringComparison.Ordinal);
						foreach (ReflogViewItem plain in items.Where(delegate (ReflogViewItem i) { return !i.IsIndexedOperation; }))
						{
							Assert.False(plain.IsIndexedOperation);
							Assert.Equal(plain.RawReflogSubject, plain.OperationName);
						}

						// —— 2) 相对时间：工厂提交刚发生 → 相对格式（非空且不等于绝对格式）——
						Assert.NotEqual("", hit.RelativeTimeDisplay);
						Assert.NotEqual(hit.TimeDisplay, hit.RelativeTimeDisplay);

						// —— 3) 徽标渲染：命中行 Accent 节点可见、灰节点隐藏；未命中行反之 ——
						Assert.True(UiClick.WaitFor(delegate
						{
							return (ListBoxItem)dialog.ReflogListView.ContainerFromItem(hit) != null;
						}), "命中行容器应完成虚拟化装配（15s 超时）");
						ListBoxItem hitContainer = (ListBoxItem)dialog.ReflogListView.ContainerFromItem(hit);
						Ellipse hitIndexedNode = hitContainer.GetVisualDescendants().OfType<Ellipse>()
							.FirstOrDefault(delegate (Ellipse e) { return e.Classes.Contains("timeline-node-indexed"); });
						Ellipse hitPlainNode = hitContainer.GetVisualDescendants().OfType<Ellipse>()
							.FirstOrDefault(delegate (Ellipse e) { return e.Classes.Contains("timeline-node-plain"); });
						Assert.NotNull(hitIndexedNode);
						Assert.NotNull(hitPlainNode);
						// 等绑定生效（IsVisible 绑定 IsIndexedOperation），再断言同模板的另一个节点
						Assert.True(UiClick.WaitFor(delegate { return hitIndexedNode.IsVisible; }), "命中行应显示 Accent 节点");
						Assert.False(hitPlainNode.IsVisible, "命中行不应显示灰色节点");

						ReflogViewItem plainItem = items.First(delegate (ReflogViewItem i) { return !i.IsIndexedOperation; });
						Assert.True(UiClick.WaitFor(delegate
						{
							return (ListBoxItem)dialog.ReflogListView.ContainerFromItem(plainItem) != null;
						}), "未命中行容器应完成虚拟化装配（15s 超时）");
						ListBoxItem plainContainer = (ListBoxItem)dialog.ReflogListView.ContainerFromItem(plainItem);
						Ellipse plainPlainNode = plainContainer.GetVisualDescendants().OfType<Ellipse>()
							.FirstOrDefault(delegate (Ellipse e) { return e.Classes.Contains("timeline-node-plain"); });
						Ellipse plainIndexedNode = plainContainer.GetVisualDescendants().OfType<Ellipse>()
							.FirstOrDefault(delegate (Ellipse e) { return e.Classes.Contains("timeline-node-indexed"); });
						Assert.NotNull(plainPlainNode);
						Assert.NotNull(plainIndexedNode);
						Assert.True(UiClick.WaitFor(delegate { return plainPlainNode.IsVisible; }), "未命中行应显示灰色节点");
						Assert.False(plainIndexedNode.IsVisible, "未命中行不应显示 Accent 节点");

					// —— 4) 时间线图例文案走语言键（与 ApplyLocalization 同源的 Tr 断言）——
					Assert.Equal(
						E2eMainWindowHarness.Tr("Accent dots are operations performed in ForkPlus; gray dots are other reflog entries."),
						dialog.TimelineLegendText.Text);

					// —— 5) 表头列与行内容对齐（2026-09-30 修复）——
					// 修复前表头 Grid 无内缩补偿：行内容因 ListBoxItem Padding=6 左右内缩 +
					// 竖滚动条占宽，表头相对行恒偏移（左偏 6px、右多滚动条宽）。
					// 按行尺寸变化校准表头 Margin，
					// 断言表头左缘 = 行容器原点+6、表头右缘 = 行容器右缘-6（0.6px 容差吸收布局取整）。
					Assert.True(UiClick.WaitFor(delegate
					{
						return dialog.HeaderColumns.Margin.Left >= 6.0 && dialog.HeaderColumns.Margin.Right >= 6.0;
					}), "表头 Margin 应完成行几何同步（左/右 ≥ 行内缩 6px）");
					global::Avalonia.Matrix? containerMatrix = hitContainer.TransformToVisual(dialog);
					global::Avalonia.Point containerOrigin = containerMatrix.HasValue ? new global::Avalonia.Point(containerMatrix.Value.M31, containerMatrix.Value.M32) : new global::Avalonia.Point();
					global::Avalonia.Matrix? headerMatrix = dialog.HeaderColumns.TransformToVisual(dialog);
					global::Avalonia.Point headerOrigin = headerMatrix.HasValue ? new global::Avalonia.Point(headerMatrix.Value.M31, headerMatrix.Value.M32) : new global::Avalonia.Point();
					Assert.InRange(headerOrigin.X, containerOrigin.X + 6.0 - 0.6, containerOrigin.X + 6.0 + 0.6);
					double rowContentRight = containerOrigin.X + hitContainer.Bounds.Width - 6.0;
					double headerRight = headerOrigin.X + dialog.HeaderColumns.Bounds.Width;
					Assert.InRange(headerRight, rowContentRight - 0.6, rowContentRight + 0.6);

					dialog.ReflogListView.SelectedItem = hit;
					Dispatcher.UIThread.RunJobs();
					var rowBorder = hitContainer.GetVisualDescendants().OfType<Border>().First(b => b.Name == "Bd");
					var selection = Assert.IsAssignableFrom<ISolidColorBrush>(rowBorder.Background);
					Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(UI.Theme.FindBrush("WorkspaceTint")).Color, selection.Color);
					var labels = hitContainer.GetVisualDescendants().OfType<TextBlock>().ToList();
					Assert.NotEmpty(labels);
					Assert.All(labels, label =>
					{
						var ink = Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground);
						Assert.True(UI.ThemeContrast.Ratio(ink.Color, selection.Color) >= 4.5);
					});
					Assert.NotEqual(items[1].Lane, items[2].Lane);
					Assert.Equal(items[0].Lane, items[^1].Lane);
					dialog.Tracks.IsChecked = false;
					Assert.All(dialog.ReflogListView.Items.OfType<ReflogViewItem>(), row => Assert.Equal(0, row.Lane));
					dialog.Tracks.IsChecked = true;
					dialog.ReflogListView.SelectedIndex = 2;
					UiClick.Click(dialog.PreviewButton);
					Assert.True(UiClick.WaitFor(() => dialog.PreviewFiles.ItemCount > 0 && dialog.PreviewCommits.ItemCount > 0));
					ScreenshotHelper.Snap(dialog, "15-reflog-preview", "13-historyrewrite");
					void Press(Key key, KeyModifiers modifiers = KeyModifiers.None)
					{
						var e = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers };
						dialog.RaiseEvent(e);
						dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key });
						Assert.True(e.Handled);
						Dispatcher.UIThread.RunJobs();
					}
					Assert.Equal(2, Grid.GetRow(dialog.PreviewPanel));
					WorkspaceNavigationTests.SaveWorkspace(dialog, "reflog-preview");
					dialog.Width = 1240;
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(1, Grid.GetColumn(dialog.PreviewPanel));
					Assert.True(dialog.PreviewFiles.Bounds.Height > 120);
					Assert.Equal(2, dialog.ReflogListView.SelectedIndex);
					WorkspaceNavigationTests.SaveWorkspace(dialog, "reflog-wide");
					dialog.Width = dialog.MinWidth;
					dialog.Height = dialog.MinHeight;
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(2, Grid.GetRow(dialog.PreviewPanel));
					Assert.True(dialog.ReflogListView.Bounds.Height >= 52);
					Assert.True(dialog.PreviewFiles.Bounds.Height > 30);
					Assert.True(UiClick.WaitFor(() =>
						dialog.ReflogListView.ContainerFromIndex(2) is Control row &&
						row.TranslatePoint(default, dialog.ReflogListView) is Point top && top.Y >= 0 &&
						top.Y + row.Bounds.Height <= dialog.ReflogListView.Bounds.Height));
					var selectedRow = dialog.ReflogListView.ContainerFromIndex(2);
					var index = selectedRow.GetVisualDescendants().OfType<TextBlock>()
						.First(label => label.Text == items[2].IndexDisplay);
					Assert.Equal(index.TranslatePoint(default, dialog)!.Value.X,
						dialog.IndexHeader.TranslatePoint(default, dialog)!.Value.X, 1);
					WorkspaceNavigationTests.SaveWorkspace(dialog, "reflog-small");
					Press(Key.Escape);
					Assert.False(dialog.PreviewPanel.IsVisible);
					dialog.Width = 1080;
					dialog.Height = 780;
					UiClick.Click(dialog.PreviewButton);
					dialog.ReflogListView.SelectedIndex = 0;
					Assert.False(dialog.PreviewPanel.IsVisible);
					Assert.False(dialog.JumpButton.IsEnabled);
					Press(Key.F, KeyModifiers.Control);
					Assert.True(dialog.SearchBox.IsFocused);
					dialog.SearchBox.Text = hit.IndexDisplay;
					Assert.True(UiClick.WaitFor(() => dialog.ReflogListView.ItemCount == 1));
					var filtered = Assert.IsType<ReflogViewItem>(dialog.ReflogListView.Items[0]);
					Assert.Equal(target.Index, filtered.Index);
					Assert.True(filtered.IsFirst && filtered.IsLast);
					dialog.IndexedOnly.IsChecked = true;
					dialog.SearchBox.Text = "";
					Assert.True(UiClick.WaitFor(() => dialog.ReflogListView.ItemCount == 1));
					dialog.SearchBox.Text = "no match 100%";
					Assert.True(UiClick.WaitFor(() => dialog.ReflogListView.ItemCount == 0));
					Assert.False(dialog.JumpButton.IsEnabled);
					Press(Key.Escape);
					Assert.True(string.IsNullOrEmpty(dialog.SearchBox.Text));
					dialog.IndexedOnly.IsChecked = false;
					Assert.True(UiClick.WaitFor(() => dialog.ReflogListView.ItemCount == items.Count));
					dialog.ReflogListView.SelectedIndex = 2;
					var before = TestRepoFactory.GitOutput(repo, "rev-parse HEAD");
					UiClick.Click(dialog.BranchButton);
					Assert.True(dialog.BranchPanel.IsVisible);
					Press(Key.Escape);
					Assert.False(dialog.BranchPanel.IsVisible);
					Assert.Equal(before, TestRepoFactory.GitOutput(repo, "rev-parse HEAD"));
					Press(Key.F5);
					Assert.True(UiClick.WaitFor(() => dialog.RefreshButton.IsEnabled && dialog.ReflogListView.ItemCount == items.Count));
					Assert.Equal(2, dialog.ReflogListView.SelectedIndex);
					UiClick.Click(dialog.BranchButton);
					dialog.BranchName.Text = "recovery/test";
					Dispatcher.UIThread.RunJobs();
					ScreenshotHelper.Snap(dialog, "16-reflog-branch", "13-historyrewrite");
					UiClick.Click(dialog.CreateButton);
					Assert.True(UiClick.WaitFor(() => !dialog.BranchPanel.IsVisible && repoControl.JobQueue.IsIdle));
					Assert.Equal(items[2].Sha, TestRepoFactory.GitOutput(repo, "rev-parse recovery/test").Trim());
					Assert.Equal(before, TestRepoFactory.GitOutput(repo, "rev-parse HEAD"));
					Assert.False(repoControl.UndoRedoStack.CanUndo);
					dialog.Close();
					}
					finally
					{
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}
	}
}
