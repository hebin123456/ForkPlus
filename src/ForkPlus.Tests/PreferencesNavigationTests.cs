using System;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using ForkPlus.UI;
using ForkPlus.UI.Commands;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Settings;
using Avalonia.Headless;
using Avalonia.Threading;
using ForkPlus.UI.Dialogs;
using Xunit;
using Xunit.Abstractions;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class PreferencesNavigationTests
	{
		private readonly ITestOutputHelper _output;

		public PreferencesNavigationTests(ITestOutputHelper output) => _output = output;

		[Fact]
		public void MeasureFirstFrameAndRepeatedPageSwitches()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				// Include layout and the software-rendered frame. Record timings rather
				// than failing a slow runner on an absolute millisecond threshold.
				var timer = Stopwatch.StartNew();
				var window = new PreferencesWindow();
				try
				{
					window.Show();
					double Frame()
					{
						Dispatcher.UIThread.RunJobs();
						using var frame = window.CaptureRenderedFrame();
						Assert.NotNull(frame);
						double elapsed = timer.Elapsed.TotalMilliseconds;
						timer.Restart();
						return elapsed;
					}
					double first = Frame();
					var times = new double[12];
					for (int i = 0; i < times.Length; i++)
					{
						window.PreferencesTabControl.SelectedItem = i % 2 == 0
							? window.CommitTabItem : window.GeneralTabItem;
						times[i] = Frame();
					}
					double[] warm = times.Skip(2).OrderBy(x => x).ToArray();
					_output.WriteLine($"UI7 Preferences first={first:F1} ms, commit={times[0]:F1} ms, warm median={(warm[4] + warm[5]) / 2:F1} ms");
					Assert.Null(window.PluginsTabItem.Content);
					Assert.Null(window.GitTabItem.Content);
					Assert.Null(window.CredentialsTabItem.Content);
					var general = window.GeneralUserControl;
					Assert.Null(general.PreviewHost.Child);
					general.PreviewDiff.IsChecked = true;
					Dispatcher.UIThread.RunJobs();
					var editor = Assert.IsType<UI.Controls.Editor.Diff.DiffCodeEditor>(general.PreviewHost.Child);
					Assert.NotNull(editor.VisualPatch);
					general.PreviewDiff.IsChecked = false;
					Assert.False(general.PreviewHost.IsVisible);
					general.PreviewDiff.IsChecked = true;
					Assert.Same(editor, general.PreviewHost.Child);
				}
				finally { window.Close(); }
			});
		}

		private static void KeyDown(Control target, Key key)
		{
			target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = target });
			Dispatcher.UIThread.RunJobs();
		}

		[Fact]
		public void FilteringMatchesTranslatedSettingsWithoutVisitingPagesAndPreservesDraftAndScroll()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				string original = settings.UiLanguage;
				settings.UiLanguage = "zh-Hans";
				var window = new PreferencesWindow();
				try
				{
					window.Show();
					Dispatcher.UIThread.RunJobs();
					var scroll = Assert.IsType<ScrollViewer>(window.GeneralUserControl.Content);
					scroll.Offset = new Vector(0, 160);
					Dispatcher.UIThread.RunJobs();
					Assert.True(scroll.Offset.Y >= 155);
					var originalSize = window.ClientSize;

					void Search(string query)
					{
						window.SettingsSearch.Focus();
						window.SettingsSearch.Text = query;
						Dispatcher.UIThread.RunJobs();
					}
					Search("git-ai");
					Assert.True(window.GitTabItem.IsVisible);
					Assert.False(window.GeneralTabItem.IsVisible);
					Assert.Null(window.GitTabItem.Content);
					Search("凭据");
					Assert.True(window.CredentialsTabItem.IsVisible);
					Assert.False(window.GitTabItem.IsVisible);
					Assert.Null(window.CredentialsTabItem.Content);
					KeyDown(window.SettingsSearch, Key.Enter);
					var credentials = Assert.IsType<CredentialsUserControl>(window.CredentialsTabItem.Content);
					ScreenshotHelper.Snap(window, "12-search-credentials", "21-preferences");
					credentials.AddUsernameTextBox.Text = "unsaved-example";
					Search("no-such-secret");
					Assert.True(window.NoMatches.IsVisible);
					KeyDown(window.SettingsSearch, Key.Escape);
					Assert.True(window.IsVisible);
					Assert.False(window.NoMatches.IsVisible);
					Search("Diff View");
					KeyDown(window.SettingsSearch, Key.Enter);
					Assert.Same(window.GeneralTabItem, window.PreferencesTabControl.SelectedItem);
					Assert.Equal(160, scroll.Offset.Y, 1);
					Search("unsaved-example");
					Assert.True(window.NoMatches.IsVisible);
					Search("");
					window.PreferencesTabControl.SelectedItem = window.CredentialsTabItem;
					Dispatcher.UIThread.RunJobs();
					Assert.Equal("unsaved-example", credentials.AddUsernameTextBox.Text);
					Assert.Same(credentials, window.CredentialsTabItem.Content);
					Assert.Null(window.PluginsTabItem.Content);
					Assert.Equal(originalSize, window.ClientSize);
				}
				finally
				{
					window.Close();
					settings.UiLanguage = original;
				}
			});
		}

		[Fact]
		public void SmallWindow_AllLanguagesKeepNavigationSearchAndCommandEditorUsable()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				string original = settings.UiLanguage;
				var window = new PreferencesWindow { Width = 760, Height = 520 };
				try
				{
					window.Show();
					Dispatcher.UIThread.RunJobs();
					foreach (string language in new[] { "en", "zh-Hans", "zh-Hant", "de-DE", "fr-FR", "es-ES", "ja-JP", "ko-KR" })
					{
						settings.UiLanguage = language;
						window.ApplyLocalization();
						window.SettingsSearch.Text = PreferencesLocalization.Current("Background image");
						Dispatcher.UIThread.RunJobs();
						Assert.True(window.AppearanceTabItem.IsVisible, language);
						Assert.False(window.GeneralTabItem.IsVisible, language);
						window.SettingsSearch.Text = "";
						Dispatcher.UIThread.RunJobs();
						Assert.All(window.PreferencesTabControl.Items.OfType<TabItem>(), tab =>
						{
							Assert.True(tab.IsVisible);
							Assert.InRange(tab.Bounds.Width, 100, 192);
							Assert.True(tab.Bounds.Height >= 32);
						});
					}

					settings.UiLanguage = "zh-Hans";
					window.ApplyLocalization();
					window.PreferencesTabControl.SelectedItem = window.CustomCommandsTab;
					Dispatcher.UIThread.RunJobs();
					var commands = Assert.IsType<CustomCommandsUserControl>(window.CustomCommandsTab.Content);
					Assert.True(commands.CommandBody.Bounds.Width <= commands.Bounds.Width);
					Assert.True(commands.VariableHelp.Bounds.Width > 200);
					Assert.Equal(1, Grid.GetRow(commands.VariableHelp));
					Assert.True(commands.CustomCommandsListBox.Bounds.Width > 125);
					window.PreferencesTabControl.SelectedItem = window.PluginsTabItem;
					Dispatcher.UIThread.RunJobs();
					var plugins = Assert.IsType<PluginsUserControl>(window.PluginsTabItem.Content);
					Assert.True(plugins.SearchBox.Bounds.Width > 100);
					ScreenshotHelper.Snap(window, "11-plugins-compact", "21-preferences");
				}
				finally
				{
					window.Close();
					settings.UiLanguage = original;
				}
			});
		}

		[Fact]
		public void OppositeCustomBackground_KeepsPreferenceFieldsAndNavigationReadable()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors, settings.CustomColors);
				var switcher = new SwitchApplicationThemeCommand();
				var window = new PreferencesWindow();
				try
				{
					window.Show();
					foreach (var (skin, background, text) in new[]
						{ (ThemeType.Light, "#141C26", "#F0F2F6"), (ThemeType.Dark, "#F0F2F6", "#141C26") })
					{
						switcher.Execute(skin);
						settings.CustomColors = new System.Collections.Generic.Dictionary<string, string>
						{
							["BackgroundColor"] = background, ["ForegroundColor"] = text,
							["SecondaryBackgroundColor"] = background, ["PanelBackgroundColor"] = background
						};
						settings.UseCustomColors = true;
						App.ApplyCustomColors();
						Dispatcher.UIThread.RunJobs();
						var body = Assert.IsType<Grid>(window.Content);
						var label = window.GeneralUserControl.GetVisualDescendants().OfType<TextBlock>()
							.First(t => t.Classes.Contains("sectionHeading"));
						var group = label.FindAncestorOfType<Border>();
						void Check(string name, IBrush foreground, IBrush surface)
						{
							Color ink = Assert.IsAssignableFrom<ISolidColorBrush>(foreground).Color;
							Color bg = Assert.IsAssignableFrom<ISolidColorBrush>(surface).Color;
							Assert.True(ThemeContrast.Ratio(ink, bg) >= 4.5, $"{skin} {name}: {ink} on {bg}");
						}
						Check("navigation", window.CommitTabItem.Foreground, body.Background);
						Check("group", label.Foreground, group.Background);
						Check("field", window.SettingsSearch.Foreground, window.SettingsSearch.Background);
						Assert.Equal(background, settings.CustomColors["BackgroundColor"]);
						Assert.Equal(skin, settings.Theme);
					}
				}
				finally
				{
					window.Close();
					settings.CustomColors = original.CustomColors;
					switcher.Execute(original.Theme, original.FollowSystemTheme);
					settings.UseCustomColors = original.UseCustomColors;
					App.ApplyCustomColors();
				}
			});
		}

		[Fact]
		public void Appearance_ChangesPaletteInPlaceAndRespectsManualSelection()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var original = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors);
				var window = new PreferencesWindow();
				try
				{
					window.Show();
					window.PreferencesTabControl.SelectedItem = window.AppearanceTabItem;
					Dispatcher.UIThread.RunJobs();
					var page = Assert.IsType<AppearancePreferencesUserControl>(window.AppearanceTabItem.Content);
					Assert.Equal(ThemeTypeExtensions.AllThemes.Count, page.ThemeBox.ItemCount);
					UiClick.Click(page.DarkChoice);
					Assert.Equal(ThemeType.Dark, settings.Theme);
					Assert.False(settings.FollowSystemTheme);
					App.ApplySystemTheme(ThemeType.Light);
					Assert.Equal(ThemeType.Dark, settings.Theme);
					Assert.Contains("active", page.DarkChoice.Classes);
					ScreenshotHelper.Snap(window, "09-appearance-dark", "21-preferences");
					UiClick.Click(page.SystemChoice);
					Assert.True(settings.FollowSystemTheme);
					settings.UseCustomColors = true;
					App.ApplySystemTheme(ThemeType.Dark);
					Assert.True(settings.UseCustomColors);
					page.ThemeBox.SelectedIndex = ThemeTypeExtensions.AllThemes.ToList().IndexOf(ThemeType.PurpleLight);
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(ThemeType.PurpleLight, settings.Theme);
					Assert.False(settings.FollowSystemTheme);
					UiClick.Click(page.LightChoice);
					ScreenshotHelper.Snap(window, "10-appearance-light", "21-preferences");
					Assert.Same(page, window.AppearanceTabItem.Content);
				}
				finally
				{
					window.Close();
					settings.UseCustomColors = original.UseCustomColors;
					new SwitchApplicationThemeCommand().Execute(original.Theme, original.FollowSystemTheme);
					if (original.UseCustomColors) { settings.UseCustomColors = true; App.ApplyCustomColors(); }
				}
			});
		}
	}
}
