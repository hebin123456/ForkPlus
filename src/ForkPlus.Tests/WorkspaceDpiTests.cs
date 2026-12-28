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
			var window = new GitMmSyncReviewWindow(root, ["sync"], [new SyncChange(sample, sample)],
				PreferencesLocalization.Current("Command failed")) { Width = 640, Height = 510 };
			try
			{
				window.Show();
				Dispatcher.UIThread.RunJobs();
				window.Search.Text = "desktop";
				Dispatcher.UIThread.RunJobs();
				Assert.True(window.Search.Focus(), "Cannot focus search before scaling");
				Assert.True(window.Search.IsKeyboardFocusWithin, "Search was not focused before scaling");
				foreach (double scale in new[] { 1.25, 2.0, 1.0 })
				{
					AtScale(window, scale, window.Search, window.OpenRepo, window.SyncOne, window.Repositories);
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
