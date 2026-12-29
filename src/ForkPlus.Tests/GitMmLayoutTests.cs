using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class GitMmLayoutTests
	{
		private static void WithWorkspace(Action<MainWindow, GitMmUserControl> verify, int extra = 0)
		{
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				TestRepoFactory.GitOutput(Path.Combine(root, "repoB"), "checkout -qb feature/gitmm");
				for (int i = 0; i < extra; i++)
					Directory.Move(TestRepoFactory.CreateClean(), Path.Combine(root, $"service{i}"));
				HeadlessAppBootstrap.Run(() =>
				{
					// The optional git-mm executable may be missing in the headless runner.
					HeadlessAppBootstrap.ExpectErrorDialogs();
					E2eMainWindowHarness.OpenTab(root, out var window);
					var settings = ForkPlusSettings.Default;
					var previous = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors, settings.UiLanguage, window.Width);
					try
					{
						window.Width = 1660;
						settings.UiLanguage = "zh-Hans";
						var mm = window.TabManager.ActiveGitMmUserControl;
						mm.ApplyLocalization();
						Assert.True(UiClick.WaitFor(() => mm.SubreposTabControl.ItemCount == extra + 2 &&
							mm.NonDefaultButton.IsVisible && mm.LoadedButton.IsVisible));
						verify(window, mm);
						Assert.All(HeadlessAppBootstrap.TakeCapturedErrorDialogs(), message =>
							Assert.Contains("git-mm", message, StringComparison.OrdinalIgnoreCase));
					}
					finally
					{
						settings.UiLanguage = previous.UiLanguage;
						if (settings.Theme != previous.Theme || settings.FollowSystemTheme != previous.FollowSystemTheme ||
							settings.UseCustomColors != previous.UseCustomColors)
						{
							MainWindow.Commands.SwitchApplicationTheme.Execute(previous.Theme, previous.FollowSystemTheme);
							if (previous.UseCustomColors) { settings.UseCustomColors = true; App.ApplyCustomColors(); }
						}
						window.Width = previous.Width;
						E2eMainWindowHarness.CloseRepositoryTab(window, root);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void TabNames_DistinguishTheRootAndSubmodulesWithoutSuffixingOrdinaryChildren()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				string root = Path.GetFullPath("Atlas");
				var main = new GitMmSubrepoItem(root, root, false);
				var nested = new GitMmSubrepoItem(Path.Combine(root, "libs", "widgets"), root, true);
				var ordinary = new GitMmSubrepoItem(Path.Combine(root, "src", "widgets"), root, false);
				Assert.Equal("Atlas" + PreferencesLocalization.Current("[Main]"), main.DisplayName);
				Assert.Equal(Path.Combine("libs", "widgets") + PreferencesLocalization.Current("[Submodule]"), nested.DisplayName);
				Assert.Equal(Path.Combine("src", "widgets"), ordinary.DisplayName);
			});
		}

		private static void AssertVisibleRepository(MainWindow window, GitMmUserControl mm)
		{
			window.UpdateLayout();
			var current = Assert.IsType<RepositoryUserControl>(mm.RepositoryHost.Child);
			Assert.Same(mm.ActiveRepositoryUserControl, current);
			Assert.Contains(mm, current.GetVisualAncestors());
			Assert.True(current.IsEffectivelyVisible && current.Bounds.Width > 0 && current.Bounds.Height > 0);
		}

		[Fact]
		public void StatusCounts_ShowRepositoriesNotCommitsAndFollowTheLastMatch()
		{
			WithWorkspace((window, mm) =>
			{
				var repo = (GitMmSubrepoItem)((TabItem)mm.SubreposTabControl.Items[0]).Tag;
				void Refresh(int ahead)
				{
					var updated = new WorkspaceStatus(new WorkspaceEntry(repo.Path));
					updated.Accept("# branch.head main");
					updated.Accept($"# branch.ab +{ahead} -0");
					mm.InvalidateFetchedRepositories(new HashSet<string> { repo.Path },
						new Dictionary<string, WorkspaceStatus> { [repo.Path] = updated });
					Assert.True(UiClick.WaitFor(() => repo.AheadCount == ahead));
					window.UpdateLayout();
				}
				Refresh(8);
				Assert.Equal(new GitMmFilterCount("领先", 1), mm.AheadButton.Content);
				Assert.Contains("1 个子仓库", AutomationProperties.GetName(mm.AheadButton));
				Assert.Contains("上游分支", AutomationProperties.GetHelpText(mm.AheadButton));
				UiClick.Click(mm.AheadButton);
				Assert.Contains("activeFilter", mm.AheadButton.Classes);
				Assert.Equal(1, mm.SubreposTabControl.ItemCount);
				AssertVisibleRepository(window, mm);

				Refresh(0);
				Assert.Equal(0, mm.SubreposTabControl.ItemCount);
				Assert.Equal(new GitMmFilterCount("领先", 0), mm.AheadButton.Content);
				Assert.True(mm.AheadButton.IsVisible && mm.SubrepoNoSelectionBorder.IsVisible);
				Assert.Null(mm.RepositoryHost.Child);
				Assert.True(mm.ClearEmptyFilterButton.IsEffectivelyVisible);

				Refresh(3);
				Assert.False(mm.SubrepoNoSelectionBorder.IsVisible);
				Assert.Equal(1, mm.SubreposTabControl.ItemCount);
				AssertVisibleRepository(window, mm);
				Refresh(0);
				UiClick.Click(mm.ClearEmptyFilterButton);
				Assert.False(mm.AheadButton.IsVisible || mm.ClearFilterButton.IsVisible);
				Assert.Equal(2, mm.SubreposTabControl.ItemCount);
				AssertVisibleRepository(window, mm);
			});
		}

		[Fact]
		public void Summary_RemainsReadableAcrossThemeChangesAndCanClearTheActiveFilter()
		{
			WithWorkspace((window, mm) =>
			{
				var feature = Path.Combine(mm.WorkspacePath, "repoB");
				Assert.Equal(2, mm.SubreposTabControl.ItemCount);
				Assert.InRange(mm.WorkspaceHeader.Bounds.Height, 28, 32);
				Assert.Equal("repoA", mm.SelectedSubrepoTitle);
				AssertVisibleRepository(window, mm);
				var before = mm.NonDefaultButton.TranslatePoint(default, window).Value;
				UiClick.Click(mm.NonDefaultButton);
				AssertVisibleRepository(window, mm);
				var after = mm.NonDefaultButton.TranslatePoint(default, window).Value;
				Assert.InRange(Math.Abs(before.X - after.X), 0, 4);
				Assert.Equal(before.Y, after.Y);
				Assert.Equal(1, mm.SubreposTabControl.ItemCount);
				Assert.Equal(feature, mm.SelectedRepositoryPath);
				Assert.Contains("activeFilter", mm.NonDefaultButton.Classes);
				Assert.True(mm.HiddenButton.IsVisible && mm.ClearFilterButton.IsVisible);

				// No relocalization or status refresh between switches. Both used to
				// conceal a stale brush detached from the old theme dictionary.
				foreach (var theme in new[] { ThemeType.Light, ThemeType.Dark, ThemeType.Light })
				{
					MainWindow.Commands.SwitchApplicationTheme.Execute(theme);
					Dispatcher.UIThread.RunJobs();
					using var frame = window.CaptureRenderedFrame();
					foreach (var button in new[] { mm.NonDefaultButton, mm.LoadedButton, mm.HiddenButton, mm.ClearFilterButton })
					{
						Assert.True(button.IsEffectivelyVisible);
						var text = Assert.IsAssignableFrom<ISolidColorBrush>(button.Foreground).Color;
						var background = Assert.IsAssignableFrom<ISolidColorBrush>(button.Background).Color;
						if (button.Content is GitMmFilterCount count)
						{
							var badge = button.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("gitMmBadge"));
							var number = UiClick.Find<TextBlock>(badge);
							Assert.Equal(count.Count.ToString(), number.Text);
							var value = Assert.IsAssignableFrom<ISolidColorBrush>(number.Foreground).Color;
							var fill = Assert.IsAssignableFrom<ISolidColorBrush>(badge.Background).Color;
							Assert.True(ThemeContrast.Ratio(value, fill) >= 4.5, $"{theme} {button.Name} badge: {value} on {fill}");
						}
						Assert.Equal(255, text.A);
						Assert.True(ThemeContrast.Ratio(text, background) >= 4.5, $"{theme} {button.Name}: {text} on {background}");
					}
				}

				UiClick.Click(mm.NonDefaultButton);
				Assert.Equal(2, mm.SubreposTabControl.ItemCount);
				Assert.False(mm.ClearFilterButton.IsVisible || mm.HiddenButton.IsVisible);
				Assert.DoesNotContain("activeFilter", mm.NonDefaultButton.Classes);
				Assert.Equal(feature, mm.SelectedRepositoryPath);
				UiClick.Click(mm.NonDefaultButton);
				UiClick.Click(mm.HiddenButton);
				Assert.Equal(1, mm.SubreposTabControl.ItemCount);
				Assert.Equal("repoA", mm.SelectedSubrepoTitle);
				Assert.DoesNotContain("activeFilter", mm.NonDefaultButton.Classes);
				AssertVisibleRepository(window, mm);
				UiClick.Click(mm.NonDefaultButton);
				UiClick.Click(mm.ClearFilterButton);
				Assert.Equal(2, mm.SubreposTabControl.ItemCount);
				Assert.Equal(feature, mm.SelectedRepositoryPath);
			});
		}

		[Fact]
		public void Filter_SearchChecksAndBulkActionsStayInSyncWithTheTabs()
		{
			WithWorkspace((window, mm) =>
			{
				var root = mm.WorkspacePath;
				UiClick.Click(mm.SubrepoFilterButton);
				Assert.True(mm.SubrepoFilterPopup.IsOpen);
				var choices = mm.SubrepoChoices;
				CheckBox[] Rows() => choices.GetVisualDescendants().OfType<CheckBox>().ToArray();
				Assert.True(UiClick.WaitFor(() => Rows().Length == 2));
				Assert.All(Rows(), row => Assert.True(row.IsChecked));
				mm.SubrepoSearch.Text = "missing-repository";
				Assert.True(UiClick.WaitFor(() => mm.NoMatchingSubrepos.IsVisible && choices.ItemCount == 0));
				mm.SubrepoSearch.Text = " REPOA ";
				Assert.True(UiClick.WaitFor(() => choices.ItemCount == 1 && Rows().Length == 1));
				var choice = Rows().Single();
				Assert.Equal("repoA", ((GitMmSubrepoItem)choice.Tag).Name);
				choice.IsChecked = false;
				Assert.Equal(1, mm.SubreposTabControl.ItemCount);
				Assert.Equal("repoB", mm.SelectedSubrepoTitle);
				mm.SubrepoSearch.Text = "";
				Assert.True(UiClick.WaitFor(() => Rows().Length == 2));
				UiClick.Click(mm.InvertSelectionButton);
				Assert.Equal("repoA", mm.SelectedSubrepoTitle);
				Assert.True(Rows()[0].IsChecked);
				Assert.False(Rows()[1].IsChecked);
				UiClick.Click(mm.ShowAllButton);
				Assert.Equal(2, mm.SubreposTabControl.ItemCount);
				Assert.All(Rows(), row => Assert.True(row.IsChecked));
				mm.NonDefaultOnly.IsChecked = true;
				Assert.Equal("repoB", mm.SelectedSubrepoTitle);
				Assert.Equal(1, mm.SubreposTabControl.ItemCount);
				mm.NonDefaultOnly.IsChecked = false;
				Assert.Equal(2, mm.SubreposTabControl.ItemCount);
				Assert.False(mm.HiddenButton.IsVisible);

				// Exercise the production data template with a large list without
				// creating a thousand .git directories or launching git for them.
				choices.ItemsSource = Enumerable.Range(0, 1000).Select(i =>
					new GitMmSubrepoItem(Path.Combine(root, $"repo-{i}"), root, false)).ToArray();
				Dispatcher.UIThread.RunJobs();
				window.UpdateLayout();
				Assert.InRange(Rows().Length, 3, 30);
				choices.ScrollIntoView(999);
				Assert.True(UiClick.WaitFor(() => Rows().Any(row => ((GitMmSubrepoItem)row.Tag).Name == "repo-999")));
				Assert.InRange(Rows().Length, 3, 30);
				UiClick.Click(mm.SubrepoFilterButton);
				Assert.False(mm.SubrepoFilterPopup.IsOpen);
				Assert.Null(choices.ItemsSource);
			});
		}

		[Fact]
		public void Header_TranslatedActionsAndCountersFitAtNarrowAndWideWidths()
		{
			WithWorkspace((window, mm) =>
			{
				var settings = ForkPlusSettings.Default;
				var header = mm.WorkspaceHeader;
				// Model all counts and the optional report without needing a remote.
				var item = (GitMmSubrepoItem)((TabItem)mm.SubreposTabControl.Items[0]).Tag;
				item.HasConflicts = item.IsNonDefaultBranch = true;
				item.AheadCount = item.BehindCount = 1;
				mm.ApplyLocalization();
				var first = (TabItem)mm.SubreposTabControl.Items[0];
				var warning = UiClick.Find<Image>(first);
				Assert.Equal("WarningIcon", warning.Tag);
				foreach (var language in PreferencesLocalization.GetLanguages())
				{
					settings.UiLanguage = language.Code;
					mm.ApplyLocalization();
					Assert.Same(warning, UiClick.Find<Image>(first));
					Assert.Equal(new GitMmFilterCount(PreferencesLocalization.Current("Conflicts"), 1), mm.ConflictsButton.Content);
					Assert.Equal(new GitMmFilterCount(PreferencesLocalization.Current("Ahead"), 1), mm.AheadButton.Content);
					Assert.Equal(new GitMmFilterCount(PreferencesLocalization.Current("Behind"), 1), mm.BehindButton.Content);
					Assert.Equal(PreferencesLocalization.Current("Show repositories with conflicts"),
						AutomationProperties.GetHelpText(mm.ConflictsButton));
					Assert.Equal(PreferencesLocalization.Current("Scroll tabs right"),
						ToolTip.GetTip(UiClick.Find<Button>(mm.SubreposTabControl, "PART_ScrollRight")));
					Assert.Equal(PreferencesLocalization.Current("Search repositories"), mm.SubrepoSearch.Placeholder);
					// Exercise longer counters without creating a thousand repositories.
					var loaded = Assert.IsType<GitMmFilterCount>(mm.LoadedButton.Content);
					mm.LoadedButton.Content = loaded with { Count = 1234 };
					mm.SyncReportButton.IsVisible = true;
					mm.SyncReportButton.Content = PreferencesLocalization.Current("Sync history") + " · 10/12";
					foreach (var width in new[] { 410, 650, 960, 1440 })
					{
						header.MaxWidth = width;
						window.UpdateLayout();
						var groups = header.Children.Select(c => c.Bounds).ToArray();
						for (int i = 0; i < groups.Length; i++)
						{
							Assert.InRange(groups[i].Right, 1, width + 1);
							Assert.InRange(groups[i].Bottom, 1, header.Bounds.Height + 1);
							for (int j = 0; j < i; j++)
								Assert.False(groups[i].Intersects(groups[j]), $"{language.Code} {width}: {groups[i]}, {groups[j]}");
						}
						foreach (var button in header.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
						{
							var p = button.TranslatePoint(default, header).Value;
							Assert.InRange(p.X, 0, width);
							Assert.InRange(p.X + button.Bounds.Width, 1, width + 1);
							Assert.InRange(p.Y + button.Bounds.Height, 1, header.Bounds.Height + 1);
						}
						var value = mm.LoadedButton.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("gitMmValue"));
						Assert.Equal("1234", value.Text);
						Assert.True(value.Bounds.Width >= value.DesiredSize.Width - 1);
						if (width == 410) Assert.True(groups[1].Top >= groups[0].Bottom);
						if (width == 1440) Assert.InRange(header.Bounds.Height, 28, 32);
					}
				}
			});
		}

		[Fact]
		public void Tabs_FitShortNamesAndRevealSelectionOnNavigationAndResize()
		{
			WithWorkspace((window, mm) =>
			{
				var tabs = mm.SubreposTabControl;
				var scroll = UiClick.Find<ScrollViewer>(tabs, "PART_TabScroll");
				var navigation = UiClick.Find<StackPanel>(tabs, "PART_TabNavigation");
				var left = UiClick.Find<Button>(tabs, "PART_ScrollLeft");
				var right = UiClick.Find<Button>(tabs, "PART_ScrollRight");
				void Layout()
				{
					Dispatcher.UIThread.RunJobs();
					window.UpdateLayout();
				}
				Layout();
				Assert.InRange(mm.WorkspaceHeader.Bounds.Height, 28, 30);
				AssertVisibleRepository(window, mm);
				mm.MaxWidth = 1120;
				Layout();
				Assert.InRange(mm.WorkspaceHeader.Bounds.Height, 56, 60);
				Assert.False(navigation.IsVisible);
				Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5);
				var first = (TabItem)tabs.Items[0];
				var last = (TabItem)tabs.Items[tabs.ItemCount - 1];
				Assert.InRange(first.Bounds.Width, 52, 86);
				var title = UiClick.Find<EditableTextBlock>(last);
				string label = title.Value;
				title.Value = new string('x', 200);
				Layout();
				Assert.InRange(last.Bounds.Width, 200, 230);
				title.Value = label;
				Layout();
				Assert.Equal("repoA", UiClick.Find<EditableTextBlock>(first).Value);
				Assert.True(UiClick.Find<Border>(first, "SelectionMark").IsVisible);
				Assert.False(UiClick.Find<Border>(last, "SelectionMark").IsVisible);

				mm.MaxWidth = 500;
				Layout();
				Assert.True(navigation.IsVisible && right.IsEnabled && !left.IsEnabled);
				var point = first.TranslatePoint(new Point(12, 12), window).Value;
				window.MouseWheel(point, new Vector(0, -1), RawInputModifiers.None);
				Layout();
				Assert.InRange(scroll.Offset.X, 80, 120);
				UiClick.Click(right);
				Assert.True(scroll.Offset.X > 120);
				UiClick.Click(left);
				Assert.InRange(scroll.Offset.X, 0, 0.5);
				Assert.True(mm.SelectOverviewEntry(((GitMmSubrepoItem)last.Tag).Path));
				Layout();
				AssertVisibleRepository(window, mm);
				Assert.True(UiClick.Find<Border>(last, "SelectionMark").IsVisible);
				Assert.False(UiClick.Find<Border>(first, "SelectionMark").IsVisible);
				Assert.InRange(last.TranslatePoint(default, scroll).Value.X, 0, scroll.Viewport.Width - last.Bounds.Width + 1);
				Assert.True(left.IsEnabled && !right.IsEnabled);
				UiClick.Click(left);
				Assert.True(mm.SelectOverviewEntry(((GitMmSubrepoItem)last.Tag).Path));
				Layout();
				Assert.False(right.IsEnabled);
				mm.MaxWidth = 1120;
				Layout();
				Assert.False(navigation.IsVisible);
				Assert.Equal(0, scroll.Offset.X);
				mm.MaxWidth = 568;
				Layout();
				Assert.True(navigation.IsVisible);
				Assert.InRange(last.TranslatePoint(default, scroll).Value.X, 0, scroll.Viewport.Width - last.Bounds.Width + 1);
			}, extra: 9);
		}
	}
}
