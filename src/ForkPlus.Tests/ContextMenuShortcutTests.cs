// 右键菜单快捷键专项测试（2026-09-11 修复，"右键菜单的快捷键都用不了"）：
// 根因：菜单项的 InputGesture（CreateMenuItem 从 command.Shortcut 设置）在 Avalonia 仅显示
// 不响应按键；菜单打开时按键或路由进弹层（焦点在弹层）、或路由进宿主窗口（焦点未离开），
// 两条路径此前都没人匹配手势 → 分支右键 Delete/Del、各菜单 Ctrl+C 等全部无效。
// 修复：ContextMenuCompat.AttachAutoDismiss 双路接管——ContextMenu 自身 Tunnel KeyDown
// （弹层路径）+ AutoDismissState.AttachForOpen 挂宿主窗口 Tunnel KeyDown（窗口路径），
// 共用 OnKeyDownMatchGesture：命中启用叶子项的 (Key, KeyModifiers) 即触发 Click、
// 收起菜单并置 Handled（先于窗口级 CommandBinding，同手势不双触发）。
// 本文件验证两条路由路径 + 修饰键匹配 + 无匹配/禁用/子菜单场景 + 不吃无关按键。
// 菜单项用生产链路构造：IUICommandExtension.CreateMenuItem（InputGesture 即 command.Shortcut）。
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using ForkPlus.UI.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ForkPlus.UI;
using ForkPlus.UI.Commands;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.WpfCompat;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class ContextMenuShortcutTests
	{
		[Fact]
		public void EmptyRowAndBlankSpaceDoNotReopenThePreviousMenu()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var menu = new ContextMenu();
				var list = new ListBox { ContextMenu = menu, ItemsSource = new[] { "first", "second", "no commands" } };
				var window = new Window { Content = list, Width = 420, Height = 400 };
				var opens = 0;
				menu.Opened += (_, _) => opens++;
				list.BindRowContextMenu((row, _) =>
				{
					if (Equals(row.DataContext, "no commands")) return false;
					menu.SetItems(new[] { new MenuItem { Header = row.DataContext } });
					return true;
				});
				window.Show();
				try
				{
					RunJobs();
					void Click(int index, MouseButton button)
					{
						var anchor = list.ContainerFromIndex(index);
						var x = button == MouseButton.Left ? window.ClientSize.Width - 40 : 32;
						var point = anchor.TranslatePoint(new Point(x, anchor.Bounds.Height / 2), window)!.Value;
						window.MouseMove(point);
						window.MouseDown(point, button);
						window.MouseUp(point, button);
						RunJobs();
					}
					Click(0, MouseButton.Right);
					Assert.True(menu.IsOpen);
					Assert.Equal("first", Assert.IsType<MenuItem>(Assert.Single(menu.Items)).Header);
					Click(1, MouseButton.Left);
					Assert.False(menu.IsOpen, "A click outside the menu should dismiss it");
					Click(1, MouseButton.Right);
					Assert.Equal("second", Assert.IsType<MenuItem>(Assert.Single(menu.Items)).Header);
					menu.Close();
					RunJobs();
					Click(2, MouseButton.Right);
					Assert.False(menu.IsOpen);
					var blank = new Point(30, window.Height - 40);
					window.MouseMove(blank);
					window.MouseDown(blank, MouseButton.Right);
					window.MouseUp(blank, MouseButton.Right);
					RunJobs();
					Assert.False(menu.IsOpen);
					Assert.Equal(2, opens);
				}
				finally
				{
					window.Close();
				}
			});
		}

		[Fact]
		public void WorkspaceRowsOpenOnceAndKeepTheSameMenuOnButtonRelease()
		{
			string repo = TestRepoFactory.CreateWorkspaceSample();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					var original = (window.Width, window.Height);
					try
					{
						window.Width = 1440;
						window.Height = 900;
						control.ActivateRevisionView();
						var graph = control.Content.RevisionListViewUserControl.RevisionListView;
						Assert.True(UiClick.WaitFor(() => control.LocateHead.IsVisible && graph.ItemCount > 2));
						UiClick.Click(control.LocateHead);
						E2eMainWindowHarness.WaitForRepositoryJobs(control);

						AssertRowMenu(window, control.Sidebar.SidebarTreeView, data => data is LocalBranchSidebarItem { Title: "main" });
						AssertRowMenu(window, graph, data => data is DecoratedRevision);
						var selected = Assert.IsType<DecoratedRevision>(graph.SelectedItem);

						var details = control.Content.RevisionDetails;
						details.FileTreeRadioButton.IsChecked = true;
						AssertRowMenu(window, details.FileTreeUserControl.FilesTreeView,
							data => data is RevisionFileTreeViewItem { Title: "README.md" });

						var overview = new UI.Dialogs.RepositoryOverview.RepositoryOverviewCommitsUserControl();
						overview.Initialize(control);
						overview.UpdateData("README.md", new[] { selected.ToRevision() });
						var dialog = new Window { Content = overview, Width = 720, Height = 480 };
						dialog.Show();
						try
						{
							AssertRowMenu(dialog, overview.RevisionsListBox, data => data != null);
						}
						finally
						{
							dialog.Close();
						}
					}
					finally
					{
						(window.Width, window.Height) = original;
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		internal static void AssertRowMenu(Window window, ListBox list, Func<object, bool> matches)
		{
			Point point = default;
			ListBoxItem row = null;
			Assert.True(UiClick.WaitFor(() =>
			{
				window.UpdateLayout();
				row = list.GetVisualDescendants().OfType<ListBoxItem>()
					.FirstOrDefault(r => r.IsEffectivelyVisible && r.Bounds.Width > 0 && r.Bounds.Height > 0 && matches(r.DataContext));
				if (row == null) return false;
				point = row.TranslatePoint(new Point(Math.Min(120, row.Bounds.Width / 2), row.Bounds.Height / 2), window)!.Value;
				window.MouseMove(point);
				return row.IsPointerOver && (window.InputHitTest(point) as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) == row;
			}), $"No reachable row in {list.Name} at {point}");
			var menu = list.ContextMenu;
			int opens = 0, closes = 0;
			menu.Opened += (_, _) => opens++;
			menu.Closed += (_, _) => closes++;
			window.MouseDown(point, MouseButton.Right);
			var items = menu.Items.Cast<object>().ToArray();
			window.MouseUp(point, MouseButton.Right);
			RunJobs();
			Assert.NotEmpty(items);
			Assert.True(menu.IsOpen && opens == 1 && closes == 0, $"{list.Name} opened {opens} times and closed {closes} times");
			Assert.Equal(items, menu.Items.Cast<object>().ToArray());
			Assert.Contains(row.DataContext, list.SelectedItems.Cast<object>());
			void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
			{
				window.KeyPressQwerty(key, modifiers);
				window.KeyReleaseQwerty(key, modifiers);
				RunJobs();
			}
			Press(PhysicalKey.Escape);
			Assert.False(menu.IsOpen);
			row.Focus();
			RunJobs();
			Press(PhysicalKey.F10, RawInputModifiers.Shift);
			Assert.True(menu.IsOpen && opens == 2 && closes == 1, $"Shift+F10 on {list.Name}");
			Assert.Same(row, menu.PlacementTarget);
			Press(PhysicalKey.Escape);
			Assert.False(menu.IsOpen);
			Assert.True(list.IsKeyboardFocusWithin, $"focus lost in {list.Name}");
			Press(PhysicalKey.ContextMenu);
			Assert.True(menu.IsOpen && opens == 3 && closes == 2, $"Menu key on {list.Name}");
			Press(PhysicalKey.Escape);
			Assert.False(menu.IsOpen);
		}

		private static void RunJobs()
		{
			Dispatcher.UIThread.RunJobs();
		}

		/// <summary>生产链路构造手势菜单项：ShowRemoveLocalBranchWindow.Shortcut = Key.Delete（与侧栏分支菜单 Delete 项一致）。</summary>
		private static MenuItem NewDeleteItem(Action onInvoke, bool isEnabled = true)
		{
			return new ShowRemoveLocalBranchWindowCommand().CreateMenuItem("Delete 'feature/x'...", delegate
			{
				onInvoke();
			}, isEnabled);
		}

		/// <summary>装配：窗口 + 挂 ContextMenu 的按钮 + SetItems（生产入口，内部走 AttachAutoDismiss）。</summary>
		private static ContextMenu SetupMenu(Window window, Button button, List<Control> items)
		{
			var menu = new ContextMenu();
			button.ContextMenu = menu;
			menu.PlacementTarget = button;
			menu.SetItems(items);
			return menu;
		}

		[Theory]
		[InlineData(false, "a.txt")]
		[InlineData(true, "c.txt")]
		public void EscapeClosesTheActualChangedFileMenuWithoutChangingTheStagedSelection(bool staged, string path)
		{
			string repo = TestRepoFactory.CreateWorkingDir();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						window.Width = 1320;
						window.Height = 780;
						control.ActivateCommitView();
						var stage = control.Content.CommitUserControl.StageFileUserControl;
						Assert.True(UiClick.WaitFor(() => stage.AllUnstagedFiles.Length == 3 && stage.AllStagedFiles.Length == 1));
						var files = staged ? stage.StagedFilesFileListUserControl : stage.UnstagedFilesFileListUserControl;
						int builds = 0, opened = 0, closed = 0;
						if (staged) stage.StagedFilesContextMenuOpening += (_, _) => builds++;
						else stage.UnstagedFilesContextMenuOpening += (_, _) => builds++;
						files.ContextMenu.Opened += (_, _) => opened++;
						files.ContextMenu.Closed += (_, _) => closed++;
						E2eMainWindowHarness.WaitForRepositoryJobs(control);
						files.SelectFile(path);
						files.SelectFile(path); // Repeated navigation must not disable History or Blame.

						// The initial refresh and virtualized tree can both replace a selected row.
						// Send a single real right click only once hit testing resolves to the selected file.
						Point position = default;
						string target = null;
						TreeViewControlItem settledRow = null;
						Point lastPosition = default;
						Assert.True(UiClick.WaitFor(() =>
						{
							window.UpdateLayout();
							var row = files.TreeView.GetVisualDescendants().OfType<TreeViewControlItem>()
								.FirstOrDefault(x => x.IsSelected && x.DataContext is FileListItem file && file.ChangedFile.Path == path);
							if (row == null || !row.IsEffectivelyVisible || row.Bounds.Width <= 0 || row.Bounds.Height <= 0)
								return false;
							position = row.TranslatePoint(new Point(row.Bounds.Width / 2, row.Bounds.Height / 2), window)!.Value;
							// A raw input frame can advance the initial layout. Wait for the
							// intended row to receive hover before sending the button press.
							window.MouseMove(position);
							var hit = window.InputHitTest(position) as Visual;
							target = hit?.GetType().Name;
							// Opening a repository and loading its first diff can move the
							// splitter on the next input frame. Wait for the same realized
							// row and hit point on two frames before the single real click.
							bool ready = row.IsPointerOver && hit?.FindAncestorOfType<TreeViewControlItem>(includeSelf: true) == row;
							bool settled = ready && row == settledRow && position == lastPosition;
							settledRow = ready ? row : null;
							lastPosition = position;
							return settled;
						}), $"File {path} is not reachable at {position}, {target}");
						window.MouseDown(position, MouseButton.Right);
						window.MouseUp(position, MouseButton.Right);
						Assert.True(UiClick.WaitFor(() => files.ContextMenu.IsOpen),
							$"Right click at {position} over {target}, built {builds}, opened {opened}, closed {closed}, menu has {files.ContextMenu.Items.Count} entries");
						RunJobs();
						Assert.True(files.ContextMenu.IsKeyboardFocusWithin);
						Assert.Single(staged ? stage.SelectedStagedFiles : stage.SelectedUnstagedFiles);
						foreach (var command in new IUICommand[] { RepositoryUserControl.Commands.ShowBlameWindow, RepositoryUserControl.Commands.ShowFileHistoryWindow })
						{
							var header = UI.UserControls.Preferences.PreferencesLocalization.MenuHeader(command.Title);
							var item = Assert.Single(files.ContextMenu.Items.OfType<MenuItem>(), i => Equals(i.Header, header));
							Assert.True(item.IsEffectivelyEnabled, $"{header} should be enabled for one tracked file");
						}
						window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
						window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
						RunJobs();
						Assert.False(files.ContextMenu.IsOpen, $"Focus after Escape: {window.FocusManager?.GetFocusedElement()?.GetType().Name}");
						Assert.Equal((1, 1, 1), (builds, opened, closed));
						Assert.Contains(staged ? stage.AllStagedFiles : stage.AllUnstagedFiles, file => file.Path == path);
						Assert.Equal(path, Assert.IsType<FileListItem>(files.TreeView.SelectedItem).ChangedFile.Path);

						// Keyboard requests have no pointer location. Keep the selected file.
						files.TreeView.FocusNode(Assert.IsType<FileListItem>(files.TreeView.SelectedItem));
						RunJobs();
						Assert.True(files.TreeView.IsKeyboardFocusWithin, $"focus {window.FocusManager?.GetFocusedElement()?.GetType().Name}");
						var key = staged ? PhysicalKey.ContextMenu : PhysicalKey.F10;
						var modifiers = staged ? RawInputModifiers.None : RawInputModifiers.Shift;
						window.KeyPressQwerty(key, modifiers);
						window.KeyReleaseQwerty(key, modifiers);
						RunJobs();
						Assert.True(files.ContextMenu.IsOpen, $"{key} with {window.FocusManager?.GetFocusedElement()?.GetType().Name} focused, {builds} menus built");
						window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
						window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
						RunJobs();
						Assert.Equal((2, 2, 2), (builds, opened, closed));
						Assert.True(files.TreeView.IsKeyboardFocusWithin, "Escape should return focus to the file list");
						Assert.Equal(path, Assert.IsType<FileListItem>(files.TreeView.SelectedItem).ChangedFile.Path);
						if (!staged)
						{
							var second = files.TreeView.Items.OfType<FileListItem>().Single(x => x.ChangedFile?.Path == "b.txt");
							files.TreeView.SelectedItems.Add(second);
							RunJobs();
							Assert.Equal(2, stage.SelectedUnstagedFiles.Length);
							window.MouseMove(position);
							window.MouseDown(position, MouseButton.Right);
							window.MouseUp(position, MouseButton.Right);
							RunJobs();
							Assert.True(files.ContextMenu.IsOpen);
							Assert.Equal(2, stage.SelectedUnstagedFiles.Length);
							files.ContextMenu.Close();
						}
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

		[Fact]
		public void EnterFollowsTheHighlightedRowAndEscapeClosesOnlyOneLevel()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var button = new Button { Content = "Open" };
				var window = new Window { Width = 740, Height = 500, Content = button };
				window.Show();
				try
				{
					int chosen = 0, staged = 0;
					var stage = new MenuItem { Header = "Stage", InputGesture = new KeyGesture(Key.Enter) };
					stage.Click += (_, _) => staged++;
					var other = new MenuItem { Header = "Other" };
					other.Click += (_, _) => chosen++;
					var sub = new MenuItem { Header = "Submenu" };
					var nested = new MenuItem { Header = "Nested" };
					sub.Items.Add(nested);
					var menu = SetupMenu(window, button, new List<Control> { other, stage, sub });
					void Press(PhysicalKey key)
					{
						window.KeyPressQwerty(key, RawInputModifiers.None);
						window.KeyReleaseQwerty(key, RawInputModifiers.None);
						RunJobs();
					}

					button.Focus();
					RunJobs();
					menu.Open(button);
					RunJobs();
					Assert.True(menu.IsKeyboardFocusWithin, $"Focus={window.FocusManager?.GetFocusedElement()?.GetType().Name}, can focus={menu.Focusable}, open={menu.IsOpen}");
					Press(PhysicalKey.ArrowDown);
					Assert.True(other.IsFocused, $"Focused after Down: {window.FocusManager?.GetFocusedElement()?.GetType().Name} {stage.IsFocused}");
					Press(PhysicalKey.Enter);
					Assert.Equal(1, chosen);
					Assert.Equal(0, staged);
					Assert.False(menu.IsOpen);
					menu.Open(button);
					RunJobs();
					sub.IsSubMenuOpen = true;
					RunJobs();
					Assert.True(nested.Focus());
					Press(PhysicalKey.Escape);
					Assert.False(sub.IsSubMenuOpen);
					Assert.True(menu.IsOpen);
					Press(PhysicalKey.Escape);
					Assert.False(menu.IsOpen);
				}
				finally { window.Close(); }
			});
		}

		[Fact]
		public void HiddenCommandsAndDisabledGroupsNeverReceiveDelete()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var button = new Button();
				var window = new Window { Content = button };
				window.Show();
				try
				{
					int count = 0;
					var hidden = NewDeleteItem(() => count++);
					hidden.IsVisible = false;
					var parent = new MenuItem { Header = "Group", IsEnabled = false };
					parent.Items.Add(NewDeleteItem(() => count++));
					var menu = SetupMenu(window, button, new List<Control> { hidden, parent });
					menu.Open(button);
					RunJobs();
					window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
					window.KeyReleaseQwerty(PhysicalKey.Delete, RawInputModifiers.None);
					RunJobs();
					Assert.Equal(0, count);
					Assert.True(menu.IsOpen);
				}
				finally { window.Close(); }
			});
		}

		// ===== 1) 弹层路径：菜单打开时按键路由进 ContextMenu 自身 =====

		[Fact]
		public void GestureKey_OnContextMenuWhileOpen_InvokesItemAndClosesMenu()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new Window { Width = 300, Height = 200 };
				window.Show();
				var button = new Button { Content = "b" };
				window.Content = button;
				RunJobs();

				bool invoked = false;
				var menu = SetupMenu(window, button, new List<Control>
				{
					NewDeleteItem(delegate { invoked = true; })
				});
				menu.Open(button);
				RunJobs();
				Assert.True(menu.IsOpen);

				// 弹层路径：焦点在弹层内，KeyDown 沿弹层视觉树路由，ContextMenu 自身 Tunnel 处理器接管
				menu.RaiseEvent(new KeyEventArgs
				{
					RoutedEvent = InputElement.KeyDownEvent,
					Key = Key.Delete,
					KeyModifiers = KeyModifiers.None
				});
				RunJobs();

				Assert.True(invoked, "菜单打开时按下 Delete（菜单项显示的 Del 手势）应触发该项");
				Assert.False(menu.IsOpen, "手势触发后菜单应收起");
			});
		}

		// ===== 2) 窗口路径：菜单打开时按键路由进宿主窗口（焦点未离开主窗口） =====

		[Fact]
		public void GestureKey_OnOwnerWindowWhileMenuOpen_InvokesItemAndClosesMenu()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new Window { Width = 300, Height = 200 };
				window.Show();
				var button = new Button { Content = "b" };
				window.Content = button;
				RunJobs();

				bool invoked = false;
				var menu = SetupMenu(window, button, new List<Control>
				{
					NewDeleteItem(delegate { invoked = true; })
				});
				menu.Open(button);
				RunJobs(); // Opened → Post(AttachForOpen) → 窗口级 Tunnel KeyDown 已装好
				Assert.True(menu.IsOpen);

				KeyEventArgs args = new KeyEventArgs
				{
					RoutedEvent = InputElement.KeyDownEvent,
					Key = Key.Delete,
					KeyModifiers = KeyModifiers.None
				};
				window.RaiseEvent(args);
				RunJobs();

				Assert.True(invoked, "焦点在主窗口时按下 Delete 也应触发打开菜单中的对应项");
				Assert.True(args.Handled, "命中的手势按键应被吞掉（不再落到窗口级 CommandBinding，防双触发）");
				Assert.False(menu.IsOpen, "手势触发后菜单应收起");
			});
		}

		// ===== 3) 修饰键精确匹配 + 无匹配不吃事件 =====

		[Fact]
		public void GestureKey_ModifiersMustMatch_PlainKeyDoesNotInvoke()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new Window { Width = 300, Height = 200 };
				window.Show();
				var button = new Button { Content = "b" };
				window.Content = button;
				RunJobs();

				bool invoked = false;
				// Ctrl+S 手势（生产构造：命令 Shortcut 直接决定 InputGesture）
				MenuItem saveItem = new ShowQuickPushWindowCommandStub().CreateMenuItem("Push...", delegate
				{
					invoked = true;
				});
				saveItem.InputGesture = new KeyGesture(Key.S, KeyModifiers.Control);
				var menu = SetupMenu(window, button, new List<Control> { saveItem });
				menu.Open(button);
				RunJobs();

				// 不带 Ctrl 的 S：不匹配
				menu.RaiseEvent(new KeyEventArgs
				{
					RoutedEvent = InputElement.KeyDownEvent,
					Key = Key.S,
					KeyModifiers = KeyModifiers.None
				});
				RunJobs();
				Assert.False(invoked, "缺修饰键的手势不应触发");
				Assert.True(menu.IsOpen, "无匹配时菜单不应被误关");

				// Ctrl+S：匹配
				KeyEventArgs matched = new KeyEventArgs
				{
					RoutedEvent = InputElement.KeyDownEvent,
					Key = Key.S,
					KeyModifiers = KeyModifiers.Control
				};
				menu.RaiseEvent(matched);
				RunJobs();
				Assert.True(invoked, "Ctrl+S 应触发菜单项");
				Assert.True(matched.Handled);
			});
		}

		// ===== 4) 禁用项不触发、事件放行 =====

		[Fact]
		public void GestureKey_DisabledItem_DoesNotInvoke_DoesNotSwallowKey()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new Window { Width = 300, Height = 200 };
				window.Show();
				var button = new Button { Content = "b" };
				window.Content = button;
				RunJobs();

				bool invoked = false;
				var menu = SetupMenu(window, button, new List<Control>
				{
					NewDeleteItem(delegate { invoked = true; }, isEnabled: false)
				});
				menu.Open(button);
				RunJobs();

				KeyEventArgs args = new KeyEventArgs
				{
					RoutedEvent = InputElement.KeyDownEvent,
					Key = Key.Delete,
					KeyModifiers = KeyModifiers.None
				};
				menu.RaiseEvent(args);
				RunJobs();

				Assert.False(invoked, "禁用项的手势不应触发");
				Assert.False(args.Handled, "禁用项不匹配时按键应放行（其他处理器仍可响应）");
				Assert.True(menu.IsOpen, "菜单不应被误关");
			});
		}

		// ===== 5) 子菜单递归匹配 =====

		[Fact]
		public void GestureKey_NestedSubmenuItem_IsFound()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new Window { Width = 300, Height = 200 };
				window.Show();
				var button = new Button { Content = "b" };
				window.Content = button;
				RunJobs();

				bool invoked = false;
				var parent = new MenuItem { Header = "Advanced" };
				parent.Items.Add(NewDeleteItem(delegate { invoked = true; }));
				var menu = SetupMenu(window, button, new List<Control>
				{
					new MenuItem { Header = "Plain item" },
					parent
				});
				menu.Open(button);
				RunJobs();

				menu.RaiseEvent(new KeyEventArgs
				{
					RoutedEvent = InputElement.KeyDownEvent,
					Key = Key.Delete,
					KeyModifiers = KeyModifiers.None
				});
				RunJobs();

				Assert.True(invoked, "子菜单里的手势项也应被匹配触发");
				Assert.False(menu.IsOpen);
			});
		}

		// ===== 6) 菜单关闭后手势处理器不残留（不劫持窗口正常按键） =====

		[Fact]
		public void GestureKey_AfterMenuClosed_DoesNotInterceptWindowKeys()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new Window { Width = 300, Height = 200 };
				window.Show();
				var button = new Button { Content = "b" };
				window.Content = button;
				RunJobs();

				bool invoked = false;
				var menu = SetupMenu(window, button, new List<Control>
				{
					NewDeleteItem(delegate { invoked = true; })
				});
				menu.Open(button);
				RunJobs();
				menu.Close();
				RunJobs(); // Closed → Detach：窗口级处理器应已卸载

				KeyEventArgs args = new KeyEventArgs
				{
					RoutedEvent = InputElement.KeyDownEvent,
					Key = Key.Delete,
					KeyModifiers = KeyModifiers.None
				};
				window.RaiseEvent(args);
				RunJobs();

				Assert.False(invoked, "菜单已关闭后，同样的按键不应再触发菜单项");
				Assert.False(args.Handled, "关闭后按键不应被吞");
			});
		}

		/// <summary>仅承载 CreateMenuItem 生产构造（标题/手势从命令来），不执行真实 Push。</summary>
		private sealed class ShowQuickPushWindowCommandStub : IUICommand
		{
			public string Title => "Push";

			public KeyGesture Shortcut { get; } = new KeyGesture(Key.P, KeyModifiers.Control | KeyModifiers.Shift);

			public KeyGesture SecondaryShortcut => null;
		}
	}
}
