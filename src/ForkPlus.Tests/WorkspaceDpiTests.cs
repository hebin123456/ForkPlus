using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls.Preferences;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class WorkspaceDpiTests
	{
		private static void AtScale(Window window, double scale, params Control[] actions)
		{
			window.SetRenderScaling(scale);
			Dispatcher.UIThread.RunJobs();
			Assert.Equal(scale, window.RenderScaling);
			foreach (var action in actions)
			{
				var origin = action.TranslatePoint(default, window).Value;
				var size = action.Bounds.Size;
				var viewport = window.ClientSize;
				string where = $"{ForkPlusSettings.Default.UiLanguage} {scale}× {action.Name} at {origin} size {size} in {viewport}";
				Assert.True(action.IsEffectivelyVisible && size.Width >= 24 && size.Height >= 24, where);
				Assert.True(origin.X >= -1 && origin.Y >= -1 && origin.X + size.Width <= viewport.Width + 1 &&
					origin.Y + size.Height <= viewport.Height + 1, where);
			}
		}

		[Theory]
		[InlineData("en", ThemeType.Light)]
		[InlineData("fr-FR", ThemeType.Light)]
		[InlineData("es-ES", ThemeType.Dark)]
		[InlineData("de-DE", ThemeType.Dark)]
		[InlineData("zh-Hans", ThemeType.Light)]
		[InlineData("zh-Hant", ThemeType.Dark)]
		[InlineData("ko-KR", ThemeType.Dark)]
		[InlineData("ja-JP", ThemeType.Light)]
		public void Dialogs_CrossDisplaysWithoutLosingTheCurrentAction(string language, ThemeType theme)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var saved = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors, settings.CustomColors, settings.UiLanguage);
				try
				{
					settings.UiLanguage = language;
					MainWindow.Commands.SwitchApplicationTheme.Execute(theme);
					if (language is "ja-JP" or "de-DE")
					{
						settings.UseCustomColors = true;
						settings.CustomColors = new Dictionary<string, string>
						{
							["AccentColor"] = "#1F9C95", ["ForegroundColor"] = "#83919B",
							["BackgroundColor"] = theme == ThemeType.Dark ? "#24313C" : "#F4F9FA"
						};
						App.ApplyCustomColors();
					}
					CheckManual();
					CheckReport();
					CheckAi();
				}
				finally
				{
					settings.UiLanguage = saved.UiLanguage;
					MainWindow.Commands.SwitchApplicationTheme.Execute(saved.Theme, saved.FollowSystemTheme);
					settings.CustomColors = saved.CustomColors;
					settings.UseCustomColors = saved.UseCustomColors;
					App.ApplyCustomColors();
				}
			});
		}

		[Fact]
		public void MainWindow_BrandStaysVisibleBesideTheMenuWhenWorkspaceTitleIsHidden()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var window = E2eMainWindowHarness.CreateWindow();
				var settings = ForkPlusSettings.Default;
				var previous = (settings.CompactMenu, settings.ShowNavigationRail, settings.UiLanguage);
				try
				{
					var header = window.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "PART_WindowHeader");
					var icon = Assert.Single(header.GetVisualDescendants().OfType<Image>(), x => x.Name == "PART_AppIcon");
					Assert.NotNull(icon.Source);
					Assert.False(icon.IsHitTestVisible);
					var menu = header.GetVisualDescendants().OfType<Menu>().Single(x => x.Name == "PART_MainMenu");
					var toggle = UiClick.Find<Avalonia.Controls.Primitives.ToggleButton>(header, "PART_MenuToggle");
					var drag = header.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "PART_TitleDragArea");
					foreach (var (width, compact, showTitle, scale, language) in new[]
					{
						(1440, true, false, 1.0, "zh-Hans"), (650, true, true, 1.25, "ja-JP"),
						(650, false, false, 1.5, "de-DE"), (1200, false, true, 2.0, "en")
					})
					{
						settings.CompactMenu = compact;
						settings.ShowNavigationRail = showTitle;
						settings.UiLanguage = language;
						window.UpdateMenuLayout();
						window.ApplyLocalization();
						window.Width = width;
						window.IsTitleVisible = showTitle;
						AtScale(window, scale, toggle.IsVisible ? toggle : menu, drag);
						window.UpdateRailVisibility();
						Assert.True(icon.IsEffectivelyVisible);
						Assert.InRange(icon.Bounds.Width, 20, 25);
						Assert.InRange(icon.Bounds.Height, 20, 25);
						var origin = icon.TranslatePoint(default, header).Value;
						Assert.InRange(origin.X, 5, 18);
						Assert.InRange(Math.Abs(origin.Y + icon.Bounds.Height / 2 - header.Bounds.Height / 2), 0, 1);
						Assert.True(origin.X + icon.Bounds.Width < menu.TranslatePoint(default, header).Value.X);
						Assert.Equal(5, menu.Items.Count);
					}
				}
				finally
				{
					(settings.CompactMenu, settings.ShowNavigationRail, settings.UiLanguage) = previous;
					E2eMainWindowHarness.DetachWindow(window);
				}
			});
		}

		[Fact]
		public void TitleMenu_OpensRightAndClosesOnSecondClickEscapeOrOutsidePointer()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var previous = settings.CompactMenu;
				var window = E2eMainWindowHarness.CreateWindow();
				try
				{
					settings.CompactMenu = true;
					window.UpdateMenuLayout();
					window.Width = 1200;
					Dispatcher.UIThread.RunJobs();
					var toggle = UiClick.Find<Avalonia.Controls.Primitives.ToggleButton>(window, "PART_MenuToggle");
					var strip = UiClick.Find<StackPanel>(window, "PART_MenuStrip");
					var menu = UiClick.Find<Menu>(window, "PART_MainMenu");
					var drag = UiClick.Find<Border>(window, "PART_TitleDragArea");
					var origin = toggle.TranslatePoint(default, window).Value;
					var height = window.Toolbar.TranslatePoint(default, window).Value.Y;
					void Press(Control button)
					{
						var click = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window).Value;
						window.MouseMove(click);
						window.MouseDown(click, Avalonia.Input.MouseButton.Left);
						window.MouseUp(click, Avalonia.Input.MouseButton.Left);
						Dispatcher.UIThread.RunJobs();
					}
					void WaitForPosition(bool open)
					{
						Assert.True(UiClick.WaitFor(() =>
						{
							using var frame = window.CaptureRenderedFrame();
							return open ? strip.Bounds.Width >= menu.Bounds.Width && strip.Opacity >= 0.99 :
								strip.Bounds.Width < 1 && strip.Opacity <= 0.01;
						}, 3000), $"open {open}, width {strip.Bounds.Width}/{menu.Bounds.Width}, opacity {strip.Opacity}");
						Assert.Equal(open, toggle.IsChecked);
						Assert.Equal(open, strip.IsHitTestVisible);
						Assert.Equal(origin, toggle.TranslatePoint(default, window).Value);
						Assert.Equal(height, window.Toolbar.TranslatePoint(default, window).Value.Y);
						Assert.True(drag.Bounds.Width >= 40);
					}
					WaitForPosition(false);
					Press(toggle);
					WaitForPosition(true);
					Assert.True(menu.TranslatePoint(default, window).Value.X >= origin.X + toggle.Bounds.Width);
					Press(toggle);
					WaitForPosition(false);
					Press(toggle);
					Press(toggle);
					WaitForPosition(false);
					Press(toggle);
					WaitForPosition(true);
					Press(window.TabControl);
					WaitForPosition(false);
					foreach (var key in new[] { Avalonia.Input.Key.F10, Avalonia.Input.Key.M })
					{
						window.RaiseEvent(new Avalonia.Input.KeyEventArgs
						{
							RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Source = window, Key = key,
							KeyModifiers = key == Avalonia.Input.Key.M ? Avalonia.Input.KeyModifiers.Alt : Avalonia.Input.KeyModifiers.None
						});
						WaitForPosition(true);
						window.RaiseEvent(new Avalonia.Input.KeyEventArgs
						{
							RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Source = window, Key = Avalonia.Input.Key.Escape
						});
						WaitForPosition(false);
					}
				}
				finally
				{
					settings.CompactMenu = previous;
					E2eMainWindowHarness.DetachWindow(window);
				}
			});
		}

		[Theory]
		[InlineData(true, false)]
		[InlineData(false, false)]
		[InlineData(true, true)]
		public void TitleMenu_FileCommandSurvivesPointerPressAndRunsExactlyOnce(bool compact, bool narrow)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var previous = settings.CompactMenu;
				var root = TestRepoFactory.CreateClean();
				E2eMainWindowHarness.OpenRepository(root, out var window);
				try
				{
					settings.CompactMenu = compact;
					window.Width = 1180;
					var area = UiClick.Find<Grid>(window, "PART_MenuArea");
					if (narrow) area.MaxWidth = 135;
					window.UpdateMenuLayout();
					Dispatcher.UIThread.RunJobs();
					var toggle = UiClick.Find<Avalonia.Controls.Primitives.ToggleButton>(window, "PART_MenuToggle");
					var menu = UiClick.Find<Menu>(window, "PART_MainMenu");
					var strip = UiClick.Find<StackPanel>(window, "PART_MenuStrip");
					void Click(Control target, Action afterPress = null)
					{
						window.UpdateLayout();
						var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window).Value;
						window.MouseMove(point);
						window.MouseDown(point, Avalonia.Input.MouseButton.Left);
						Dispatcher.UIThread.RunJobs();
						afterPress?.Invoke();
						window.MouseUp(point, Avalonia.Input.MouseButton.Left);
						Dispatcher.UIThread.RunJobs();
					}
					if (compact || narrow)
					{
						Assert.InRange(toggle.Bounds.Width, 24, 34);
						Click(toggle);
					}
					MenuItem file;
					if (narrow)
					{
						var overflow = window.GetVisualDescendants().OfType<ContextMenu>().Single(x => x.IsOpen);
						file = (MenuItem)overflow.Items[0];
					}
					else
					{
						Assert.True(UiClick.WaitFor(() =>
						{
							using var frame = window.CaptureRenderedFrame();
							return strip.Bounds.Width >= menu.Bounds.Width && strip.Opacity >= 0.99;
						}, 3000));
						file = (MenuItem)menu.Items[0];
					}
					Click(file);
					Assert.True(file.IsSubMenuOpen);
					var newTab = file.Items.OfType<MenuItem>().Single(x => x.InputGesture?.Key == Avalonia.Input.Key.T);
					int invoked = 0;
					newTab.Click += (_, _) => invoked++;
					// A submenu can live in a separate popup host outside the title bar visual tree.
					Click(newTab, () => Assert.True(file.IsSubMenuOpen));
					Assert.Equal(1, invoked);
					Assert.NotNull(window.TabManager.ActiveRepositoryManager);
					Assert.False(file.IsSubMenuOpen);
				}
				finally
				{
					settings.CompactMenu = previous;
					E2eMainWindowHarness.CloseRepositoryTab(window, root);
					TestRepoFactory.Cleanup(root);
				}
			});
		}

		private static void CheckManual()
		{
			var window = new GitMmReferenceWindow { Width = 560, Height = 420 };
			try
			{
				window.Show();
				Assert.True(UiClick.WaitFor(() => window.ManualLanguages.ItemCount == 8));
				var items = window.ManualLanguages.Items.Cast<ListBoxItem>().ToArray();
				var selected = Assert.IsType<ListBoxItem>(window.ManualLanguages.SelectedItem);
				var label = Assert.IsType<TextBlock>(selected.Content);
				foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0, 1.0 })
				{
					AtScale(window, scale, items);
					Assert.Same(selected, window.ManualLanguages.SelectedItem);
					var border = selected.GetVisualDescendants().OfType<Border>().First(x => x.Name == "Bd");
					var ink = Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color;
					var fill = Assert.IsAssignableFrom<ISolidColorBrush>(border.Background).Color;
					Assert.True(ThemeContrast.Ratio(ink, fill) >= 4.5, $"Language tab {ink} on {fill}");
					Assert.True(window.ManualWebView.Bounds.Height > 100);
					using var frame = window.CaptureRenderedFrame();
					Assert.NotNull(frame);
					Assert.InRange(Math.Abs(frame.PixelSize.Width - window.ClientSize.Width * scale), 0, 2);
					if (scale == 1.5 && ForkPlusSettings.Default.UiLanguage == "ja-JP")
						WorkspaceNavigationTests.SaveWorkspace(window, "dpi-manual");
				}
			}
			finally { window.Close(); }
		}

		private static void CheckReport()
		{
			string root = Path.Join(Path.GetPathRoot(Environment.CurrentDirectory), "work", "Orion");
			var status = new WorkspaceStatus(new WorkspaceEntry(Path.Combine(root, "client"), "client"));
			status.Accept("# branch.oid 541c21e98945030c4746758abc27dbe8f6612e22");
			status.Accept("# branch.head feature/desktop");
			var sample = new SyncSnapshot(status, false, null);
			SyncChange[] rows = [new SyncChange(sample, sample)];
			var live = GitMmSyncRun.Create(["sync"], 1, false, rows);
			var window = new GitMmSyncReviewWindow(root, ["sync"], rows,
				PreferencesLocalization.Current("Command failed")) { Width = 640, Height = 510 };
			try
			{
				window.EnableHistory(new GitMmSyncHistory(root, Path.GetTempPath()), [live], live, null, true);
				window.Show();
				Dispatcher.UIThread.RunJobs();
				window.Search.Text = "desktop";
				Dispatcher.UIThread.RunJobs();
				Assert.True(window.Search.Focus(), "Cannot focus search before scaling");
				Assert.True(window.Search.IsKeyboardFocusWithin, "Search was not focused before scaling");
				foreach (double scale in new[] { 1.25, 2.0, 1.0 })
				{
					AtScale(window, scale, window.Search, window.OpenRepo, window.SyncOne, window.Repositories,
						window.RunPicker, window.ChangedOnly, window.Attention, window.HiddenOnly, window.InspectOnly);
					Assert.Equal("desktop", window.Search.Text);
					Assert.True(window.Search.IsKeyboardFocusWithin, $"Search lost focus at {scale}x");
					Assert.Single(window.Repositories.Items);
					var row = Assert.IsType<ListBoxItem>(window.Repositories.ContainerFromIndex(0));
					var border = row.GetVisualDescendants().OfType<Border>().First(x => x.Name == "Bd");
					var fill = Assert.IsAssignableFrom<ISolidColorBrush>(border.Background).Color;
					var labels = row.GetVisualDescendants().OfType<TextBlock>().Where(x => x.IsEffectivelyVisible).ToArray();
					Assert.Equal(2, labels.Length);
					foreach (var text in labels)
					{
						var ink = Assert.IsAssignableFrom<ISolidColorBrush>(text.Foreground).Color;
						Assert.True(ThemeContrast.Ratio(ink, fill) >= 4.5, $"Selected repository {ink} on {fill}");
					}
					Assert.True(window.DetailsScroll.Bounds.Height >= 48, $"Details height {window.DetailsScroll.Bounds.Height}");
					if (scale == 1.25 && ForkPlusSettings.Default.UiLanguage == "de-DE")
						WorkspaceNavigationTests.SaveWorkspace(window, "dpi-report");
				}
			}
			finally { window.Close(); }
		}

		private static void CheckAi()
		{
			var window = new AiTextResultWindow { Width = 720, Height = 480 };
			try
			{
				window.Show();
				Dispatcher.UIThread.RunJobs();
				var header = window.TaskHeader;
				header.TitleTextBlock.Text = PreferencesLocalization.Current("Code Review");
				header.StatusTextBlock.Text = "src/Orion.Desktop/Workspace/RepositoryManager.axaml.cs";
				foreach (double scale in new[] { 1.5, 2.0, 1.0 })
				{
					header.SetBusy(true);
					AtScale(window, scale, header.CopyButton, header.StopButton, header.ModelComboBox);
					Assert.False(header.RetryButton.IsEffectivelyVisible);
					Assert.False(header.ModelComboBox.IsEnabled);
					header.SetBusy(false);
					AtScale(window, scale, header.CopyButton, header.RetryButton, header.ModelComboBox);
					Assert.False(header.StopButton.IsEffectivelyVisible);
					Assert.True(header.ModelComboBox.IsEnabled);
				}
			}
			finally { window.Close(); }
		}
	}
}
