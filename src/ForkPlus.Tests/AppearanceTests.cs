using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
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
