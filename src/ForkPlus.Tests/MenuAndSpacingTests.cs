using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Controls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class MenuAndSpacingTests
	{
		[Fact]
		public void ActivityAndCommandsStayWithinTheWindowAtMaximumLayoutZoom()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				int saved = settings.LayoutScaling;
				string root = TestRepoFactory.CreateBasic();
				E2eMainWindowHarness.OpenRepository(root, out var window);
				var original = (window.Width, window.Height);
				try
				{
					window.Width = 650;
					window.Height = 740;
					var toolbar = window.Toolbar;
					foreach (int zoom in new[] { 100, 125, 150, 200, 100 })
					{
						settings.LayoutScaling = zoom;
						Application.Current.RefreshLayoutScaling();
						Dispatcher.UIThread.RunJobs();
						window.UpdateLayout();
						var status = toolbar.StatusUserControl;
						var center = status.TranslatePoint(new Point(status.Bounds.Width / 2, 0), window)!.Value;
						Assert.InRange(Math.Abs(center.X - window.ClientSize.Width / 2), 0, 1);
						foreach (var button in toolbar.GetVisualDescendants().OfType<Control>()
							.Where(c => c is ToolbarButton or ForkPlus.UI.Controls.DropDownButton))
						{
							var corner = button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), window)!.Value;
							Assert.True(button.Bounds.Width >= 14 && corner.X <= window.ClientSize.Width + 1 && corner.Y <= center.Y,
								$"{zoom}% {button.Name} ends at {corner} in {window.ClientSize}, status at {center}");
						}
						if (zoom == 150) WorkspaceNavigationTests.SaveWorkspace(window, "toolbar-zoomed");
						var buttonCenter = status.ShowActivityManagerToggleButton.TranslatePoint(new Point(14, 14), window)!.Value;
						window.MouseMove(buttonCenter);
						window.MouseDown(buttonCenter, MouseButton.Left);
						window.MouseUp(buttonCenter, MouseButton.Left);
						var popup = status.ActivityManagerUserControl;
						Assert.True(UiClick.WaitFor(() => status.ActivityManagerPopup.IsOpen && popup.Bounds.Width > 0));
						window.UpdateLayout();
						var popupCenter = popup.TranslatePoint(new Point(popup.Bounds.Width / 2, 0), window)!.Value;
						Assert.InRange(Math.Abs(popupCenter.X - window.ClientSize.Width / 2), 0, 1);
						Assert.InRange(popupCenter.Y - status.TranslatePoint(new Point(0, status.Bounds.Height), window)!.Value.Y, -10, 10);
						if (zoom == 200) WorkspaceNavigationTests.SaveWorkspace(window, "activity-zoomed");
						window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
						window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
						Assert.True(UiClick.WaitFor(() => !status.ActivityManagerPopup.IsOpen));
					}
				}
				finally
				{
					(window.Width, window.Height) = original;
					settings.LayoutScaling = saved;
					Application.Current.RefreshLayoutScaling();
					E2eMainWindowHarness.CloseRepositoryTab(window, root);
					TestRepoFactory.Cleanup(root);
				}
			});
		}

		[Theory]
		[InlineData(100)]
		[InlineData(125)]
		[InlineData(150)]
		public void ToolbarFlyoutsStayNextToButtonAndSubmenuInvokesOnce(int zoom)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.LayoutScaling, settings.TabBarLayout, settings.UiLanguage);
				string root = TestRepoFactory.CreateBasic();
				E2eMainWindowHarness.OpenRepository(root, out var window);
				try
				{
					settings.LayoutScaling = zoom;
					settings.UiLanguage = "zh-Hans";
					Application.Current.RefreshLayoutScaling();
					window.ApplyLocalization();
					window.Width = 1740;
					window.Height = 1000;
					Dispatcher.UIThread.RunJobs();
					void Click(Control target)
					{
						var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window).Value;
						window.MouseMove(point);
						window.MouseDown(point, MouseButton.Left);
						window.MouseUp(point, MouseButton.Left);
						Dispatcher.UIThread.RunJobs();
						window.UpdateLayout();
					}
					var toolbar = window.Toolbar;
					foreach (var button in new Control[] { toolbar.BranchToolbarDropdownButton, toolbar.WorkspacesToolbarDropdownButton,
						toolbar.OpenInDropDownButton, toolbar.AppearanceToolbarDropdownButton })
					{
						Click(button);
						var popup = button.ContextMenu;
						Assert.True(popup.IsOpen, button.Name);
						var menuTop = popup.GetVisualDescendants().OfType<Border>().First(x => x.Name == "MenuSurface")
							.TranslatePoint(default, window).Value.Y;
						var anchor = button.TranslatePoint(new Point(0, button.Bounds.Height), window).Value.Y;
						Assert.True(menuTop - anchor is >= 0 and <= 10, $"{button.Name} {zoom}% gap {menuTop - anchor}, top {menuTop}, anchor {anchor}");
						if (button == toolbar.AppearanceToolbarDropdownButton)
						{
							var tabs = popup.Items.OfType<MenuItem>().Single(i => i.Header as string == E2eMainWindowHarness.Tr("Tab Layout"));
							Click(tabs);
							Assert.True(tabs.IsSubMenuOpen);
							var right = tabs.Items.OfType<MenuItem>().Last();
							int count = 0;
							right.Click += (_, _) => count++;
							Click(right);
							Assert.Equal(1, count);
							Assert.False(popup.IsOpen);
							Assert.Equal(TabBarLayout.Right, settings.TabBarLayout);
						}
						else popup.Close();
						Dispatcher.UIThread.RunJobs();
					}
				}
				finally
				{
					(settings.LayoutScaling, settings.TabBarLayout, settings.UiLanguage) = original;
					Application.Current.RefreshLayoutScaling();
					E2eMainWindowHarness.CloseRepositoryTab(window, root);
					TestRepoFactory.Cleanup(root);
				}
			});
		}

		[Fact]
		public void OpenMenusAndShortcutsRespectFontAndZoom()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.MenuFontSize, settings.LayoutScaling);
				var file = new MenuItem { Header = "文件" };
				var child = new MenuItem { Header = "打开仓库…", InputGesture = new KeyGesture(Key.O, KeyModifiers.Control) };
				var nested = new MenuItem { Header = "最近打开" };
				var leaf = new MenuItem { Header = "最近打开的仓库" };
				nested.Items.Add(leaf);
				file.Items.Add(child);
				file.Items.Add(nested);
				var menu = new Menu();
				menu.Items.Add(file);
				var target = new Button { Content = "menu" };
				var context = new ContextMenu();
				var action = new MenuItem { Header = "切换分支", InputGesture = new KeyGesture(Key.B, KeyModifiers.Control) };
				context.Items.Add(action);
				target.ContextMenu = context;
				var root = new LayoutTransformControl { Child = new StackPanel { Children = { menu, target } } };
				var window = new Window { Width = 840, Height = 500, Content = root };
				try
				{
					settings.LayoutScaling = 150;
					Application.Current.RefreshLayoutScaling();
					root.LayoutTransform = new ScaleTransform(1.5, 1.5);
					window.Show();
					Dispatcher.UIThread.RunJobs();
					file.IsSubMenuOpen = true;
					Dispatcher.UIThread.RunJobs();
					nested.IsSubMenuOpen = true;
					Dispatcher.UIThread.RunJobs();
					foreach (int size in new[] { 11, 18, 12 })
					{
						settings.MenuFontSize = size;
						Application.Current.RefreshInterfaceFonts();
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(size, file.FontSize);
						AssertMenuItem(child, size, true);
						AssertMenuItem(leaf, size, false);
					}
					file.IsSubMenuOpen = false;
					context.Open(target);
					settings.MenuFontSize = 18;
					Application.Current.RefreshInterfaceFonts();
					Dispatcher.UIThread.RunJobs();
					AssertMenuItem(action, 18, true);
				}
				finally
				{
					context.Close();
					window.Close();
					(settings.MenuFontSize, settings.LayoutScaling) = original;
					Application.Current.RefreshInterfaceFonts();
					Application.Current.RefreshLayoutScaling();
				}
			});
		}

		private static void AssertMenuItem(MenuItem item, double size, bool shortcut)
		{
			var host = TopLevel.GetTopLevel(item);
			Assert.NotNull(host);
			host.UpdateLayout();
			var labels = item.GetVisualDescendants().OfType<TextBlock>().Where(t => !string.IsNullOrEmpty(t.Text)).ToList();
			Assert.Contains(labels, t => t.Text == (string)item.Header);
			if (shortcut) Assert.Contains(labels, t => t.Text.Contains("Ctrl"));
			foreach (var label in labels)
			{
				Assert.Equal(size, label.FontSize);
				Assert.True(label.TextLayout.Height <= item.Bounds.Height + 1, "Menu text clipped");
				Assert.Equal(1.5, label.TransformToVisual(host).Value.M11, 2);
			}
		}

		[Theory]
		[InlineData("   ", 3)]
		[InlineData(" 中文  备注 ", 4)]
		[InlineData("备注      提交", 6)]
		[InlineData("  first  line ", 5)]
		[InlineData("git commit", 0)]
		[InlineData("修改 abc  def", 2)]
		[InlineData("第一行 \r\n 第二行", 2)]
		public void AmbiguousSpacesProduceOneDotPerSpaceWithoutChangingInput(string text, int expected)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var input = new CommitDescriptionTextBox { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Placeholder = "描述" };
				var button = new Button { Content = "OK" };
				var window = new Window { Width = 340, Height = 120, Content = new StackPanel { Children = { input, button } } };
				try
				{
					window.Show();
					input.Focus();
					Dispatcher.UIThread.RunJobs();
					input.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text });
					Dispatcher.UIThread.RunJobs();
					window.UpdateLayout();
					var presenter = input.GetVisualDescendants().OfType<TextPresenter>().Single();
					var layer = input.GetVisualDescendants().OfType<CommitSpaceMarkers>().Single();
					Assert.True(layer.IsVisible);
					Assert.Equal(text, input.Text);
					Assert.Equal(text.Length, input.CaretIndex);
					Assert.DoesNotContain(input.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "描述" && t.IsVisible);
					foreach (double size in new[] { 13.0, 14.0, 15.0, 16.0 })
					{
						input.FontSize = size;
						window.UpdateLayout();
						int actual = CountMarkers(layer);
						Assert.True(expected == actual, $"Font {size}: expected {expected} markers, got {actual}");
					}
					presenter.PreeditText = "pin";
					Assert.Equal(0, CountMarkers(layer));
					presenter.PreeditText = null;
					input.SelectAll();
					Assert.Equal(text, input.SelectedText);
					button.Focus();
					Dispatcher.UIThread.RunJobs();
					Assert.False(layer.IsVisible);
				}
				finally { window.Close(); }
			});
		}

		// CJK and Latin spaces have different advances and dot radii. Project every
		// pixel row of each text line onto the x axis before counting the dots.
		private static int CountMarkers(Control layer)
		{
			using var bitmap = new RenderTargetBitmap(new PixelSize(340, 120));
			bitmap.Render(layer);
			using var buffer = new WriteableBitmap(bitmap.PixelSize, bitmap.Dpi);
			using var fb = buffer.Lock();
			bitmap.CopyPixels(fb);
			byte[] pixels = new byte[fb.RowBytes * fb.Size.Height];
			System.Runtime.InteropServices.Marshal.Copy(fb.Address, pixels, 0, pixels.Length);
			int count = 0;
			bool[] columns = new bool[fb.Size.Width];
			bool inLine = false;
			for (int y = 0; y <= fb.Size.Height; y++)
			{
				bool any = false;
				if (y < fb.Size.Height)
				{
					for (int x = 0; x < columns.Length; x++)
					{
						if (pixels[y * fb.RowBytes + x * 4 + 3] <= 32) continue;
						columns[x] = true;
						any = true;
					}
				}
				if (inLine && !any)
				{
					for (int x = 0; x < columns.Length; x++)
						if (columns[x] && (x == 0 || !columns[x - 1])) count++;
					Array.Clear(columns);
				}
				inLine = any;
			}
			return count;
		}
	}
}
