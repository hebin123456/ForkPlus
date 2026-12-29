using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class AppearanceTests
	{
		[Theory]
		[InlineData(ThemeType.Light)]
		[InlineData(ThemeType.Dark)]
		public void DiffTextAndCheckMarks_ReadableOnActualSurfaces(ThemeType theme)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors);
				var switcher = new SwitchApplicationThemeCommand();
				var panel = new StackPanel { Margin = new Thickness(16), Spacing = 8 };
				var window = new Window { Content = panel, Width = 360, Height = 336 };
				static object Resource(string key)
				{
					Assert.True(Application.Current.TryFindResource(key, out var result), key);
					return result;
				}
				static Color ColorOf(IBrush brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
				try
				{
					switcher.Execute(theme);
					foreach (var enabled in new[] { true, false })
						foreach (var merge in new[] { false, true })
							foreach (var check in new bool?[] { false, true, null })
							{
								var box = new CheckBox { Content = merge ? "合并选择" : "文件选择", IsThreeState = true,
									IsChecked = check, IsEnabled = enabled };
								if (merge) box.Theme = (ControlTheme)Resource("MergerSelectAllCheckBox");
								panel.Children.Add(box);
							}
					window.Show();
					Dispatcher.UIThread.RunJobs();
					window.UpdateLayout();
					foreach (CheckBox box in panel.Children)
					{
						var border = UiClick.Find<Border>(box, "CheckBoxBorder");
						var tick = UiClick.Find<Avalonia.Controls.Shapes.Path>(box, "OptionMark");
						var dash = UiClick.Find<Avalonia.Controls.Shapes.Rectangle>(box, "IndeterminateMark");
						Assert.Equal(box.IsChecked == true ? 1d : 0d, tick.Opacity);
						Assert.Equal(box.IsChecked == null ? 1d : 0d, dash.Opacity);
						if (box.IsChecked == false) continue;
						Assert.True(ThemeContrast.Ratio(ColorOf(box.IsChecked == true ? tick.Fill : dash.Fill), ColorOf(border.Background)) >= 4.5);
						Assert.True(dash.Width > dash.Height);
					}
					WorkspaceNavigationTests.SaveWorkspace(window, "check-" + theme);
					var surfaces = new[] { "CodeEditor.BackgroundColor", "Diff.AddColor", "Diff.RemoveColor", "Diff.ExactAddColor", "Diff.ExactRemoveColor" };
					var texts = new[] { "CodeEditor.ForegroundColor", "CodeEditor.LinkForegroundColor", "Diff.ServiceColor",
						"Syntax.CommentColor", "Syntax.StringColor", "Syntax.KeywordColor", "Syntax.TypeColor", "Syntax.CommandColor",
						"Syntax.AttributeColor", "Syntax.VariableColor", "Syntax.ValueColor", "Syntax.NumberColor" };
					foreach (var surface in surfaces)
						foreach (var text in texts)
						{
							var bg = Assert.IsType<Color>(Resource(surface));
							var fg = Assert.IsType<Color>(Resource(text));
							Assert.True(ThemeContrast.Ratio(fg, bg) >= 4.5, $"{theme} {text} on {surface}");
						}
				}
				finally
				{
					window.Close();
					switcher.Execute(original.Theme, original.FollowSystemTheme);
					if (original.UseCustomColors) { settings.UseCustomColors = true; App.ApplyCustomColors(); }
				}
			});
		}

		[Fact]
		public void LongTabStripScrollsAndTracksSelectionAcrossLayouts()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var saved = (settings.TabBarLayout, settings.TabStripCollapsed, settings.TabStripWidth);
				settings.TabBarLayout = TabBarLayout.Top;
				settings.TabStripCollapsed = false;
				var tabs = new ClosableTabControl();
				var window = new Window { Width = 740, Height = 450, Content = tabs };
				try
				{
					window.Show();
					var items = Enumerable.Range(0, 12).Select(i => new ClosableTabItem
					{
						Content = new TextBlock { Text = $"Content {i}" }
					}).ToArray();
					foreach (var tab in items) tabs.AddTab(tab);
					Dispatcher.UIThread.RunJobs();
					for (int i = 0; i < items.Length; i++)
						UiClick.Find<EditableTextBlock>(items[i], "PART_Title").Value = i == 1 ? new string('x', 120) : $"repository-{i}";
					tabs.SelectTab(items[^1]);
					Dispatcher.UIThread.RunJobs();
					var scroll = UiClick.Find<ScrollViewer>(tabs, "PART_TabScroll");
					Assert.True(UiClick.WaitFor(() => scroll.Offset.X > 0, 2000));
					Assert.All(items, tab => Assert.InRange(tab.Bounds.Width, 133, 233));
					Assert.True(UiClick.Find<StackPanel>(tabs, "PART_TabNavigation").IsVisible);
					Assert.True(UiClick.Find<Button>(tabs, "PART_Add").Bounds.Width > 0);
					Assert.True(UiClick.Find<Border>(items[^1], "ActiveMark").IsVisible);
					tabs.SelectTab(items[0]);
					Assert.True(UiClick.WaitFor(() => scroll.Offset.X < 1, 2000));
					UiClick.Click(UiClick.Find<Button>(tabs, "PART_ScrollRight"));
					Assert.True(scroll.Offset.X > 0);
					foreach (var layout in new[] { TabBarLayout.Left, TabBarLayout.Right, TabBarLayout.Top })
					{
						tabs.ApplyTabBarLayout(layout);
						Dispatcher.UIThread.RunJobs();
						Assert.Same(items[0], tabs.SelectedTab);
						Assert.True(items[0].Bounds.Width >= 119);
						Assert.Equal(layout != TabBarLayout.Top, items[0].Classes.Contains("vertical"));
						if (layout == TabBarLayout.Top) continue;
						var fold = UiClick.Find<Button>(tabs, "PART_TabStripToggle");
						var width = settings.TabStripWidth;
						var label = Avalonia.Automation.AutomationProperties.GetName(fold);
						Assert.False(string.IsNullOrWhiteSpace(label));
						for (int pass = 0; pass < 2; pass++)
						{
							bool collapsed = pass == 1;
							Assert.Equal(collapsed, tabs.Classes.Contains("tabbar-collapsed"));
							Assert.Equal((layout == TabBarLayout.Right) != collapsed, fold.Classes.Contains("point-right"));
							Assert.InRange(fold.Bounds.Height, 34, 44);
							Assert.InRange(fold.Bounds.Width, 18, 26);
							var start = fold.TranslatePoint(default, window).Value;
							Assert.InRange(start.X, 0, window.ClientSize.Width - fold.Bounds.Width);
							if (collapsed) Assert.NotEqual(label, Avalonia.Automation.AutomationProperties.GetName(fold));
							var point = start + new Point(fold.Bounds.Width / 2, fold.Bounds.Height / 2);
							window.MouseMove(point);
							window.MouseDown(point, Avalonia.Input.MouseButton.Left);
							window.MouseUp(point, Avalonia.Input.MouseButton.Left);
							Dispatcher.UIThread.RunJobs();
							Assert.Equal(!collapsed, settings.TabStripCollapsed);
							Assert.Equal(width, settings.TabStripWidth);
							Assert.Same(items[0], tabs.SelectedTab);
						}
					}
				}
				finally
				{
					window.Close();
					(settings.TabBarLayout, settings.TabStripCollapsed, settings.TabStripWidth) = saved;
				}
			});
		}

		[Fact]
		public void EverySkinHasReadableWorkspaceAndTabBrushes()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors);
				var switcher = new SwitchApplicationThemeCommand();
				Color Brush(string key) => Assert.IsAssignableFrom<ISolidColorBrush>(Theme.FindBrush(key)).Color;
				try
				{
					foreach (var theme in Enum.GetValues<ThemeType>())
					{
						switcher.Execute(theme);
						Dispatcher.UIThread.RunJobs();
						void Check(string key, string surface)
						{
							var fg = Brush(key);
							var bg = Brush(surface);
							Assert.True(ThemeContrast.Ratio(fg, bg) >= 4.5, $"{theme} {key} {fg} on {surface} {bg}");
						}
						foreach (var brush in new[] { "ForegroundBrush", "SecondaryLabelBrush", "LabelBrush", "LinkTextBrush" })
							Check(brush, "BackgroundBrush");
						Check("TabItem.Selected.Foreground", "ClosableTabItem.Selected.Background");
						Check("TabItem.Static.Foreground", "ClosableTabItem.Static.Background");
						Check("Menu.MenuItem.Static.Gesture.Foreground", "Menu.MenuItem.Static.Background");
						Check("CodeEditorForeground", "CodeEditorBackground");
					}
				}
				finally
				{
					switcher.Execute(original.Theme, original.FollowSystemTheme);
					if (original.UseCustomColors) { settings.UseCustomColors = true; App.ApplyCustomColors(); }
				}
			});
		}

		[Fact]
		public void LowContrastCustomColorsAreCorrectedWithoutRewritingPreferences()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var saved = (settings.CustomColors, settings.UseCustomColors, settings.WorkspaceImageEnabled, settings.WorkspaceImageOpacity);
				try
				{
					settings.WorkspaceImageEnabled = true;
					settings.WorkspaceImageOpacity = 18;
					settings.CustomColors = new System.Collections.Generic.Dictionary<string, string>
					{
						["BackgroundColor"] = "#FFFFFF", ["ForegroundColor"] = "#FAFAFA",
						["SecondaryLabelColor"] = "#FFFFFE", ["AccentColor"] = "#FFFFFF"
					};
					settings.UseCustomColors = true;
					App.ApplyCustomColors();
					Dispatcher.UIThread.RunJobs();
					foreach (string name in new[] { "ForegroundBrush", "SecondaryLabelBrush", "LinkTextBrush" })
					{
						var color = Assert.IsAssignableFrom<ISolidColorBrush>(Theme.FindBrush(name)).Color;
						Assert.True(ThemeContrast.Ratio(color, Color.FromRgb(209, 209, 209)) >= 4.5, $"{name} {color}");
					}
					Assert.Equal("#FAFAFA", settings.CustomColors["ForegroundColor"]);
					Assert.Equal("#FFFFFF", settings.CustomColors["AccentColor"]);
				}
				finally
				{
					(settings.CustomColors, settings.UseCustomColors, settings.WorkspaceImageEnabled, settings.WorkspaceImageOpacity) = saved;
					App.ApplyCustomColors();
				}
			});
		}

		[Fact]
		public void BackgroundSettingsRoundTripAndClamp()
		{
			var prefs = ForkPlusSettings.Decode(new JObject());
			Assert.False(prefs.WorkspaceImageEnabled);
			Assert.Equal(10, prefs.WorkspaceImageOpacity);
			prefs.WorkspaceImageEnabled = true;
			prefs.WorkspaceImageOpacity = 100;
			var loaded = ForkPlusSettings.Decode(ForkPlusSettings.Encode(prefs));
			Assert.True(loaded.WorkspaceImageEnabled);
			Assert.Equal(18, loaded.WorkspaceImageOpacity);
		}

		[Fact]
		public void ImageIsCopiedWithoutLockingSourceAndInvalidImageDoesNotReplaceIt()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				string dir = Directory.CreateTempSubdirectory("fp-wallpaper-").FullName;
				string input = Path.Combine(dir, "original.png");
				string saved = Path.Combine(dir, "saved");
				try
				{
					using (var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(32, 12)))
						bitmap.Save(input);
					var (image, bytes) = WorkspaceBackground.Read(input);
					using (image) Assert.Equal(new PixelSize(32, 12), image.PixelSize);
					WorkspaceBackground.Store(saved, bytes);
					File.WriteAllText(input, "invalid");
					Assert.Throws<InvalidDataException>(() => WorkspaceBackground.Read(input));
					Assert.Equal(bytes, File.ReadAllBytes(saved));
					var dialog = new WorkspaceBackgroundDialog();
					try
					{
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						var footer = Assert.Single(dialog.GetVisualDescendants().OfType<ForkPlusDialogFooter>());
						Assert.True(footer.SubmitButton.IsVisible);
						Assert.True(footer.CancelButton.IsVisible);
						var task = dialog.LoadAsync(saved, true);
						Assert.True(UiClick.WaitFor(() => task.IsCompleted));
						var before = dialog.Preview.Source;
						Assert.NotNull(before);
						Assert.True(footer.SubmitButton.IsEnabled);
						dialog.Intensity.Value = 15;
						Assert.Equal(0.15, dialog.Preview.Opacity, 3);
						task = dialog.LoadAsync(input, true);
						Assert.True(UiClick.WaitFor(() => task.IsCompleted));
						Assert.Same(before, dialog.Preview.Source);
						Assert.True(dialog.Error.IsVisible);
						UiClick.Click(dialog.RemoveImage);
						Assert.Null(dialog.Preview.Source);
					}
					finally { dialog.Close(); }
					WorkspaceBackground.Store(saved, null);
					Assert.False(File.Exists(saved));
					Assert.True(File.Exists(input));
				}
				finally { Directory.Delete(dir, true); }
			});
		}
	}
}
