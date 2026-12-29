using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Xunit;
using Xunit.Abstractions;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class WorkspaceNavigationTests
	{
		private readonly ITestOutputHelper _output;
		public WorkspaceNavigationTests(ITestOutputHelper output) => _output = output;

		internal static void SaveWorkspace(Window window, string name, bool wide = false)
		{
			if (Environment.GetEnvironmentVariable("FORKPLUS_UI_SCREENSHOTS") is not { Length: > 0 } dir) return;
			Directory.CreateDirectory(dir);
			var original = window.ClientSize;
			try
			{
				if (wide)
				{
					window.Width = 1280;
					window.Height = 800;
					Dispatcher.UIThread.RunJobs();
				}
				using var frame = window.CaptureRenderedFrame();
				Assert.NotNull(frame);
				frame.Save(Path.Combine(dir, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
			}
			finally
			{
				if (wide)
				{
					window.Width = original.Width;
					window.Height = original.Height;
					Dispatcher.UIThread.RunJobs();
				}
			}
		}

		[Fact]
		public void LanguageChanges_LeaveUserTextAndLiveCountersAlone()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var stage = new StageFileUserControl();
				var summary = new RevisionSummaryUserControl();
				PreferencesLocalization.ApplyElement(stage.StagedTotal, "en");
				PreferencesLocalization.ApplyElement(stage.UnstagedTotal, "en");
				stage.SetData(new[] { new ChangedFile("README.md", StatusType.Modified, StatusType.None) },
					Array.Empty<ChangedFile>(), selectFirstAvailableFile: false);
				summary.SubjectTextBlock.Text = "Open";
				summary.AuthorTextBlock.Text = "Cancel";
				foreach (var locale in new[] { "zh-Hans", "de-DE", "en" })
				{
					PreferencesLocalization.ApplyElement(stage.StagedTotal, locale);
					PreferencesLocalization.ApplyElement(stage.UnstagedTotal, locale);
					PreferencesLocalization.ApplyElement(summary.SubjectTextBlock, locale);
					PreferencesLocalization.ApplyElement(summary.AuthorTextBlock, locale);
					Assert.Equal("1", stage.UnstagedTotal.Text);
					Assert.Equal("0", stage.StagedTotal.Text);
					Assert.Equal("Open", summary.SubjectTextBlock.Text);
					Assert.Equal("Cancel", summary.AuthorTextBlock.Text);
				}
			});
		}

		[Fact]
		public void DiffHeader_ModesAndLongPathsSurviveNarrowSplitPaneAndResize()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var header = new FileControlHeaderUserControl { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
				var window = new Window { Width = 640, Height = 120, Content = header };
				try
				{
					window.Show();
					string file = new string('x', 150) + ".txt";
					header.Show(file, "previous.txt", FileControlHeaderMode.Text);
					foreach (int width in new[] { 640, 320, 200, 510 })
					{
						window.Width = width;
						Dispatcher.UIThread.RunJobs();
						using var frame = window.CaptureRenderedFrame();
						Assert.Equal(file, header.FilePathTextBlock.FilePath);
						Assert.Equal("previous.txt", header.FilePathTextBlock.OldFilePath);
						Assert.True(header.FilePathTextBlock.Bounds.Width > 0);
						Assert.InRange(header.Bounds.Height, 32, width < 380 ? 68 : 40);
						var modes = header.TextModeButtonsContainer;
						Assert.True(modes.IsVisible);
						var next = header.NextButton;
						var left = modes.TranslatePoint(default, header).Value.X;
						Assert.True(next.TranslatePoint(default, header).Value.X + next.Bounds.Width <= left, $"{width} px");
						Assert.InRange(left + modes.Bounds.Width, 0, width);
					}
				}
				finally { window.Close(); }
			});
		}

		[Fact]
		public void CommitSummary_FiltersBeyondTheFirstHundredWithoutReloadingTheCommit()
		{
			var repo = TestRepoFactory.CreateManyChangedFiles(5, 30);
			try
			{
				TestRepoFactory.GitOutput(repo, "commit -qam update-files");
				var sha = TestRepoFactory.GitOutput(repo, "rev-parse HEAD").Trim();
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					var previous = (window.Width, window.Height);
					try
					{
						window.Width = 1440;
						window.Height = 900;
						control.ActivateRevisionView();
						Assert.True(UiClick.WaitFor(() => control.LocateHead.IsVisible));
						UiClick.Click(control.LocateHead);
						var summary = control.Content.RevisionDetails.SummaryUserControl;
						Assert.True(UiClick.WaitFor(() => summary.ShaTextBlock.Text == sha &&
							summary.FilesFilter.IsVisible && summary.DiffList.ItemCount == 100));
						Assert.Equal("150", summary.FilesTotal.Text);
						Assert.True(summary.DiffListLimitTextBlock.IsVisible);
						summary.FilesFilter.Text = "folder00";
						summary.FilesFilter.Text = "missing";
						summary.FilesFilter.Text = "FOLDER004/FILE029";
						Assert.True(UiClick.WaitFor(() => summary.DiffList.ItemCount == 1));
						Assert.Equal("folder004/file029.txt", Assert.IsType<DiffEntry>(summary.DiffList.Items[0]).FilePath);
						Assert.Equal("1 / 150", summary.FilesTotal.Text);
						Assert.False(summary.DiffListLimitTextBlock.IsVisible);
						window.ApplyLocalization();
						Assert.Equal("1 / 150", summary.FilesTotal.Text);
						Assert.Equal("FOLDER004/FILE029", summary.FilesFilter.Text);
						summary.FilesFilter.Text = "not-a-file";
						Assert.True(UiClick.WaitFor(() => summary.DiffList.ItemCount == 0),
							$"Query '{summary.FilesFilter.Text}', {summary.FilesTotal.Text} results, {summary.DiffList.ItemCount} rows, {summary.DiffListLimitTextBlock.Text}");
						Assert.False(summary.ExpandAllButton.IsVisible);
						Assert.Equal(PreferencesLocalization.Current("No matches"), summary.DiffListLimitTextBlock.Text);
						var esc = new Avalonia.Input.KeyEventArgs
						{
							RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Escape
						};
						summary.FilesFilter.RaiseEvent(esc);
						Assert.True(esc.Handled);
						Assert.True(UiClick.WaitFor(() => summary.DiffList.ItemCount == 100));
						summary.FilesFilter.Text = "file001";
						Assert.True(UiClick.WaitFor(() => summary.DiffList.ItemCount == 5));
						SaveWorkspace(window, "atlas-file-filter");
						control.Content.RevisionListViewUserControl.RevisionListView.SelectedIndex = 1;
						Assert.True(UiClick.WaitFor(() => summary.ShaTextBlock.Text != sha && summary.FilesFilter.Text == "" &&
							summary.DiffList.ItemCount == 100));
					}
					finally
					{
						(window.Width, window.Height) = previous;
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public void NewTabButton_OpensOneManagerForEveryTabLayout()
		{
			string repo = TestRepoFactory.CreateBranches();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					E2eMainWindowHarness.OpenRepository(repo, out var window);
					var tab = window.TabManager.ActiveTab;
					try
					{
						window.Width = 1280;
						window.Height = 780;
						RepositoryManagerUserControl manager = null;
						foreach (var layout in new[] { TabBarLayout.Top, TabBarLayout.Left, TabBarLayout.Right })
						{
							window.TabControl.ApplyTabBarLayout(layout);
							Dispatcher.UIThread.RunJobs();
							var add = UiClick.Find<Button>(window.TabControl, "PART_Add");
							Assert.True(add.IsEffectivelyVisible);
							UiClick.Click(add);
							var current = window.TabManager.ActiveRepositoryManager;
							Assert.NotNull(current);
							manager ??= current;
							Assert.Same(manager, current);
							Assert.True(manager.RepositoryFilter.IsEffectivelyVisible);
							foreach (var action in new[] { manager.OpenAction, manager.CloneAction, manager.CreateAction })
							{
								Assert.False(string.IsNullOrWhiteSpace(Avalonia.Automation.AutomationProperties.GetName(action)));
								if (manager.RepositoriesTreeView.IsVisible)
								{
									Assert.True(action.IsEffectivelyVisible);
									Assert.True(action.Bounds.Height >= 28 && action.Bounds.Width >= 30);
								}
							}
							SaveWorkspace(window, "new-tab-" + layout.ToString().ToLowerInvariant());
							window.TabControl.SelectTab(tab);
							Dispatcher.UIThread.RunJobs();
							Assert.Same(tab, window.TabManager.ActiveTab);
						}
					}
					finally
					{
						window.TabControl.ApplyTabBarLayout(ForkPlusSettings.Default.TabBarLayout);
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public void WorkspaceSample_ThemesAndNavigationPreserveRevisionAndDraft()
		{
			string repo = TestRepoFactory.CreateWorkspaceSample();
			try
			{
				string head = TestRepoFactory.GitOutput(repo, "rev-parse HEAD").Trim();
				int count = int.Parse(TestRepoFactory.GitOutput(repo, "rev-list --count --all").Trim());
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					var settings = ForkPlusSettings.Default;
					var previous = (settings.Theme, settings.FollowSystemTheme, settings.UseCustomColors, settings.ShowNavigationRail,
						settings.UiLanguage, settings.RevisionListOrientation, settings.InspectorWidth, window.Width, window.Height);
					var tab = window.TabManager.ActiveTab;
					try
					{
						settings.ShowNavigationRail = false;
						settings.InspectorWidth = 0;
						MainWindow.Commands.SwitchRevisionListOrientation.Execute(RevisionListOrientation.Automatic);
						settings.UiLanguage = "zh-Hans";
						window.ApplyLocalization();
						window.Width = 1440;
						window.Height = 900;
						Dispatcher.UIThread.RunJobs();
						window.UpdateRailVisibility();
						Assert.False(window.NavigationRail.IsVisible);
						window.UpdateLayout();
						Assert.InRange(window.TabControl.Bounds.X, 0, 0.5);
						Assert.Equal(window.TabControl.Bounds.Width, window.Toolbar.Bounds.Width, 1);
						var fullWidth = window.TabControl.Bounds.Width;
						var graph = control.Content.RevisionListViewUserControl;
						var summary = control.Content.RevisionDetails.SummaryUserControl;
						var commit = control.Content.CommitUserControl;
						Assert.True(UiClick.WaitFor(() => graph.RevisionsDataSource.Count >= count && control.LocateHead.IsVisible),
							$"Loaded {graph.RevisionsDataSource.Count}/{count} commits");
						UiClick.Click(control.LocateHead);
						Assert.True(UiClick.WaitFor(() => summary.ShaTextBlock.Text == head && summary.DiffList.ItemCount == 2));
						foreach (var theme in new[] { ThemeType.Light, ThemeType.Dark })
						{
							MainWindow.Commands.SwitchApplicationTheme.Execute(theme);
							Dispatcher.UIThread.RunJobs();
							string mode = theme == ThemeType.Dark ? "dark" : "light";
							Assert.True(UiClick.WaitFor(() => summary.ShaTextBlock.Text == head && control.Content.VerticalGridSplitter.IsVisible));
							Assert.True(control.Content.InspectorPanel.Bounds.Width >= 390);
							Assert.True(control.Content.HistoryPanel.Bounds.Right <= control.Content.InspectorPanel.Bounds.Left);
							Assert.False(graph.ColumnHeader.IsVisible);
							Assert.Same(graph.Resources["SingleRowRevisionTemplate"], graph.RevisionListView.ItemTemplate);
							Assert.True((bool)graph.RevisionListView.Resources["HistoryShortDate"],
							$"{theme} list {graph.RevisionListView.Bounds}, panel {control.Content.HistoryPanel.Bounds}, window {window.ClientSize}, zoom {settings.LayoutScaling}%");
							Assert.False((bool)graph.RevisionListView.Resources["HistoryFullDate"]);
							Assert.Contains(graph.RevisionListView.GetVisualDescendants().OfType<ItemsControl>(),
								row => row.DataContext is DecoratedRevision { HasReferences: true } && row.IsEffectivelyVisible && row.Bounds.Width > 20);
							Assert.Contains("最近访问", summary.SubjectTextBlock.Text);
							var activity = window.Toolbar.StatusUserControl;
							Assert.True(UiClick.WaitFor(() => activity.WorkingStatus.IsVisible && activity.WorkingStatusText.Text.Contains("4")));
							Assert.True(activity.ModifiedMark.IsVisible);
							Assert.False(activity.JobTitle.IsVisible);
							Assert.Equal("main", activity.DescriptionTextBlock.Text);
							Assert.Equal("2", summary.FilesTotal.Text);
							SaveWorkspace(window, "atlas-history-" + mode);
							var sidebar = control.Sidebar;
							var choices = sidebar.BranchesRadioButton;
							var gap = sidebar.FilterTextBox.TranslatePoint(default, window).Value.Y
								- choices.TranslatePoint(new Point(0, choices.Bounds.Height), window).Value.Y;
							_output.WriteLine($"UI7 Sidebar gap={gap}, graph={graph.Bounds}, file row={summary.DiffList.Bounds.Height / 2}");
							Assert.InRange(gap, 2, 13);
							Assert.InRange(summary.DiffList.Bounds.Height / 2, 23, 26);
							if (mode == "light" && settings.CompactMenu)
							{
								var trigger = UiClick.Find<Avalonia.Controls.Primitives.ToggleButton>(window, "PART_MenuToggle");
								UiClick.Click(trigger);
								var strip = UiClick.Find<StackPanel>(window, "PART_MenuStrip");
								Assert.True(UiClick.WaitFor(() =>
								{
									using var frame = window.CaptureRenderedFrame();
									return strip.Opacity > .99 && strip.Bounds.Width > 125;
								}));
								SaveWorkspace(window, "atlas-menu-open");
								UiClick.Click(trigger);
							}
							var details = control.Content.RevisionDetails;
							var changes = details.ChangesUserControl;
							details.ChangesRadioButton.IsChecked = true;
							Assert.True(UiClick.WaitFor(() => changes.FileListUserControl.Items.Length == 2 &&
								changes.FileDiffControl.Content?.Succeeded == true && changes.FileDiffControl.Bounds.Width >= 386));
							Assert.True(control.Content.InspectorPanel.Bounds.Width >= 695);
							SaveWorkspace(window, "atlas-review-" + mode);
							var path = changes.SelectedFile.Path;
							settings.InspectorWidth = 420;
							window.Width -= 1;
							Assert.True(UiClick.WaitFor(() => changes.FileDiffControl.Bounds.Width >= 410 && !changes.GridSplitter.IsVisible));
							Assert.Equal(path, changes.SelectedFile.Path);
							Assert.True(changes.FileDiffControl.Bounds.Y >= 100);
							SaveWorkspace(window, "atlas-review-stacked-" + mode);
							details.FileTreeRadioButton.IsChecked = true;
							var tree = details.FileTreeUserControl;
							Assert.True(UiClick.WaitFor(() => tree.FileContentControl.Bounds.Width >= 410 && !tree.GridSplitter.IsVisible));
							settings.InspectorWidth = 0;
							window.Width += 1;
							Assert.True(UiClick.WaitFor(() => tree.FileContentControl.Bounds.Width >= 386 && tree.GridSplitter.IsVisible));
							details.CommitRadioButton.IsChecked = true;
							Assert.True(UiClick.WaitFor(() => summary.IsVisible && summary.ShaTextBlock.Text == head));
							UiClick.Click(summary.CopySha);
							Assert.Equal(head, global::ForkPlus.Services.ServiceLocator.Clipboard.GetText());
							control.ActivateCommitView();
							Assert.True(UiClick.WaitFor(() => commit.StageFileUserControl.AllStagedFiles.Length == 2 &&
								commit.StageFileUserControl.AllUnstagedFiles.Length == 2 && commit.FileDiffControl.Content?.Succeeded == true));
							if (theme == ThemeType.Light)
								commit.FullCommitMessage = "fix: 合并重复的地点记录\n\n最近使用的地点排在前面，最多保留 20 条。";
							Assert.Contains("重复", commit.FullCommitMessage);
							Dispatcher.UIThread.RunJobs();
							Assert.Equal("2", commit.StageFileUserControl.UnstagedTotal.Text);
							Assert.Equal("2", commit.StageFileUserControl.StagedTotal.Text);
							Assert.True(commit.FileDiffControl.Bounds.Height >= commit.Bounds.Height - 2);
							Assert.True(commit.Composer.Bounds.Right <= commit.FileDiffControl.Bounds.Left);
							Assert.True(commit.FileGroups.Bounds.Bottom <= commit.Composer.Bounds.Top);
							Assert.True(commit.CommitButton.Bounds.Width > 185);
							CheckComposer(commit);
							SaveWorkspace(window, "atlas-changes-" + mode);
							control.ActivateRevisionView();
							Dispatcher.UIThread.RunJobs();
						}
						MainWindow.Commands.SwitchRevisionListOrientation.Execute(RevisionListOrientation.Horizontal);
						Assert.True(UiClick.WaitFor(() => graph.ColumnHeader.IsVisible && control.Content.HorizontalGridSplitter.IsVisible));
						Assert.True(control.Content.HistoryPanel.Bounds.Bottom <= control.Content.InspectorPanel.Bounds.Top);
						Assert.Same(graph.Resources["SingleRowRevisionTemplate"], graph.RevisionListView.ItemTemplate);
						Assert.Equal(head, graph.SelectedRevision?.Sha.ToString());
						SaveWorkspace(window, "atlas-stacked");
						MainWindow.Commands.SwitchRevisionListOrientation.Execute(RevisionListOrientation.Automatic);
						Assert.True(UiClick.WaitFor(() => control.Content.VerticalGridSplitter.IsVisible && !graph.ColumnHeader.IsVisible));
						settings.ShowNavigationRail = true;
						window.UpdateRailVisibility();
						Dispatcher.UIThread.RunJobs();
						window.UpdateLayout();
						Assert.True(window.NavigationRail.IsVisible);
						Assert.Equal(fullWidth - 56, window.TabControl.Bounds.Width, 1);
						var bar = window.Toolbar.StatusUserControl;
						var statusCenter = bar.TranslatePoint(new Point(bar.Bounds.Width / 2, 0), window)!.Value;
						Assert.InRange(Math.Abs(statusCenter.X - window.ClientSize.Width / 2), 0, 1);
						SaveWorkspace(window, "atlas-opt-in");
						window.Width = 760;
						Assert.True(UiClick.WaitFor(() => !window.NavigationRail.IsVisible && !control.RepositorySidebarContainer.IsVisible));
						Assert.True(UiClick.WaitFor(() => control.Content.HorizontalGridSplitter.IsVisible));
						Assert.Equal(head, graph.SelectedRevision?.Sha.ToString());
						SaveWorkspace(window, "atlas-small");
						window.Width = 1440;
						Assert.True(UiClick.WaitFor(() => window.NavigationRail.IsVisible && control.RepositorySidebarContainer.IsVisible));
						UiClick.Click(window.RailRepositories);
						Assert.Equal(TabItemMode.RepositoryManager, window.TabManager.ActiveTab.Mode);
						Assert.True(window.RailRepositories.Classes.Contains("current"));
						window.TabControl.SelectTab(tab);
						Assert.Same(control, window.TabManager.ActiveRepositoryUserControl);
						Assert.Equal(head, graph.SelectedRevision?.Sha.ToString());
						Assert.Contains("重复", commit.FullCommitMessage);
					}
					finally
					{
						settings.ShowNavigationRail = previous.ShowNavigationRail;
						settings.InspectorWidth = previous.InspectorWidth;
						MainWindow.Commands.SwitchRevisionListOrientation.Execute(previous.RevisionListOrientation);
						settings.UiLanguage = previous.UiLanguage;
						MainWindow.Commands.SwitchApplicationTheme.Execute(previous.Theme, previous.FollowSystemTheme);
						settings.UseCustomColors = previous.UseCustomColors;
						window.Width = previous.Width;
						window.Height = previous.Height;
						window.ApplyLocalization();
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(Path.GetDirectoryName(repo)!); }
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void BrowsingDoesNotChangeCheckout_AndShowHeadOnlyNavigates(bool detached)
		{
			string repo = TestRepoFactory.CreateBranches();
			try
			{
				if (detached) TestRepoFactory.GitOutput(repo, "checkout -q --detach HEAD");
				string head = TestRepoFactory.GitOutput(repo, "rev-parse HEAD").Trim();
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						var graph = control.Content.RevisionListViewUserControl;
						Assert.True(UiClick.WaitFor(() => control.HistoryContext.IsVisible &&
							control.LocateHead.IsVisible && graph.RevisionsDataSource.Count >= 5));
						string branch = control.CheckedOutBranch.Text;
						if (detached) Assert.StartsWith(branch, head);
						else Assert.Equal("main", branch);
						var target = control.RepositoryData.References.LocalBranches.Single(b => b.Name == "feature/two");
						graph.Select(new[] { graph.RevisionsDataSource.FindRowBySha(target.Sha).Value });
						Assert.True(UiClick.WaitFor(() => graph.SelectedRevision?.Sha == target.Sha &&
							control.WorkspaceSelection.Text.Contains(graph.SelectedRevision.AbbreviatedSha)));
						Assert.DoesNotContain("HEAD", control.WorkspaceSelection.Text);
						Assert.Equal(branch, control.CheckedOutBranch.Text);
						Assert.Equal(head, TestRepoFactory.GitOutput(repo, "rev-parse HEAD").Trim());
						if (!detached)
						{
							SaveWorkspace(window, "history", wide: true);
							double oldWidth = control.RepositoryUserControlGrid.ColumnDefinitions[0].ActualWidth;
							UiClick.Click(control.ToggleNavigation);
							Assert.True(UiClick.WaitFor(() => !control.RepositorySidebarContainer.IsVisible &&
								control.RepositoryUserControlGrid.ColumnDefinitions[0].ActualWidth == 0));
							Assert.Equal(target.Sha, graph.SelectedRevision?.Sha);
							control.SidebarActivateSearchTab();
							Assert.True(UiClick.WaitFor(() => control.RepositorySidebarContainer.IsVisible));
							control.SidebarActivateRepositoryTab();
							Assert.Equal(oldWidth, control.RepositoryUserControlGrid.ColumnDefinitions[0].ActualWidth);
						}
						UiClick.Click(control.LocateHead);
						Assert.True(UiClick.WaitFor(() => control.WorkspaceSelection.Text.StartsWith("HEAD") &&
							graph.SelectedRevision?.Sha.ToString() == head));
						Assert.Equal(branch, control.CheckedOutBranch.Text);
						Assert.Equal(detached ? "HEAD" : "main", TestRepoFactory.GitOutput(repo, "rev-parse --abbrev-ref HEAD").Trim());
					}
					finally { E2eMainWindowHarness.CloseRepositoryTab(window, repo); }
				});
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		private static void CheckComposer(CommitUserControl commit)
		{
			var subject = commit.CommitSubjectTextBox;
			var counter = commit.SubjectLengthLimitTextBlock;
			var clear = commit.ClearCommitMessageButton;
			var history = commit.RecentCommitMessagesDropDownButton;
			Assert.True(counter.IsVisible);
			Assert.Equal($"{subject.Text.Length} / {ForkPlusSettings.Default.CommitSubjectLowLimit}", counter.Text);
			Assert.True(subject.Bounds.Width > 96);
			Assert.True(subject.Bounds.Right <= counter.Bounds.Left);
			Assert.True(counter.Bounds.Right <= clear.Bounds.Left);
			Assert.True(clear.Bounds.Right <= history.Bounds.Left);
			Assert.True(commit.CommitButton.Bounds.Right <= commit.CommitDropdownButton.Bounds.Left);
			Assert.Contains("Ctrl+Enter", ToolTip.GetTip(commit.CommitButton)?.ToString());
			Assert.Equal(commit.CommitButton.IsEnabled, commit.CommitDropdownButton.Classes.Contains("ready"));
		}

		[Fact]
		public void CommitWorkspace_SelectedPathIsReadable_AndToolbarAndActionsFit()
		{
			string repo = TestRepoFactory.CreateWorkingDir();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						window.Width = 1000;
						window.Height = 600;
						control.ActivateCommitView();
						var commit = control.Content.CommitUserControl;
						var stage = commit.StageFileUserControl;
						Assert.True(UiClick.WaitFor(() => stage.AllStagedFiles.Length == 1 && stage.AllUnstagedFiles.Length == 3 &&
							commit.FileDiffControl.Content?.Succeeded == true));
						commit.FullCommitMessage = "Refresh the workspace layout\n\nKeep the selected file visible when switching tabs.";
						Assert.True(UiClick.WaitFor(() => commit.CommitButton.IsEnabled && !control.LocateHead.IsVisible));
						Assert.Contains("3", control.WorkspaceSelection.Text);
						Assert.Contains("1", control.WorkspaceSelection.Text);
						var tree = stage.UnstagedFilesFileListUserControl.TreeView;
						var selected = tree.GetVisualDescendants().OfType<TreeViewControlItem>().First(row => row.IsSelected);
						var bg = Assert.IsAssignableFrom<ISolidColorBrush>(UiClick.Find<Border>(selected, "Bd").Background);
						var paths = selected.GetVisualDescendants().OfType<AutoTooltipTextBlock>().ToArray();
						Assert.NotEmpty(paths);
						foreach (var path in paths)
						{
							var text = Assert.IsAssignableFrom<ISolidColorBrush>(path.Foreground);
							Assert.True(ThemeContrast.Ratio(text.Color, bg.Color) >= 4.5, $"{text.Color} on {bg.Color}");
						}
						var header = UiClick.Find<FileControlHeaderUserControl>(commit.FileDiffControl);
						Assert.InRange(header.Bounds.Height, 32, 40);
						Assert.Equal(16, header.FileTypeImage.Bounds.Height);
						Assert.True(commit.FileDiffControl.Bounds.Height - header.Bounds.Height >= 120);
						Assert.True(header.NextButton.Bounds.Width >= 24);
						Assert.True(commit.CommitButton.Bounds.Height >= 32);
						Assert.True(commit.FileDiffControl.Bounds.Bottom <= commit.Composer.Bounds.Top);
						Assert.True(commit.CommitButton.Bounds.Width >= 140);
						CheckComposer(commit);
						Assert.True(stage.FilterTextBox.Opacity == 1 && stage.FilterTextBox.Bounds.Width > 100);
						SaveWorkspace(window, "commit-narrow");
						SaveWorkspace(window, "commit", wide: true);
						commit.FullCommitMessage = new string('x', 128) + "\n\nKeep this body";
						Dispatcher.UIThread.RunJobs();
						window.UpdateLayout();
						CheckComposer(commit);
						Assert.Equal("Keep this body", commit.CommitDescriptionTextBox.Text);
						UiClick.Click(commit.ClearCommitMessageButton);
						Assert.True(UiClick.WaitFor(() => string.IsNullOrEmpty(commit.FullCommitMessage?.Trim()) &&
							!commit.SubjectLengthLimitTextBlock.IsVisible));
					}
					finally { E2eMainWindowHarness.CloseRepositoryTab(window, repo); }
				});
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public void FileSnapshot_SeparatesNamesFromStatusAndReusesUnchangedStorage()
		{
			(string, ChangeType)[] snapshot = null;
			static ChangedFile File(string path) => new ChangedFile(path, StatusType.Modified, StatusType.None);
			var pair = new[] { File("file-a"), File("file-b") };
			Assert.True(StageFileUserControl.UpdateSnapshot(ref snapshot, pair));
			Assert.False(StageFileUserControl.UpdateSnapshot(ref snapshot, pair));
			// The old joined signature was identical for these two different lists.
			Assert.True(StageFileUserControl.UpdateSnapshot(ref snapshot, new[] { File("file-a|Modified;file-b") }));
			var many = Enumerable.Range(0, 25000).Select(i => File($"src/{i}/path.cs")).ToArray();
			Assert.True(StageFileUserControl.UpdateSnapshot(ref snapshot, many));
			var storage = snapshot;
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 10; i++)
				if (StageFileUserControl.UpdateSnapshot(ref snapshot, many)) throw new InvalidOperationException();
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
			_output.WriteLine($"UI7 file list, 10 x 25000 unchanged entries: {bytes} B");
			Assert.True(bytes < 4096);
			Assert.Same(storage, snapshot);
			many[^1] = new ChangedFile(many[^1].Path, StatusType.Deleted, StatusType.None);
			Assert.True(StageFileUserControl.UpdateSnapshot(ref snapshot, many));
			Assert.False(StageFileUserControl.UpdateSnapshot(ref snapshot, many));
		}

		[Fact]
		public void DesktopHistory_RealRepositoryScrollAndTabReturn()
		{
			string repo = TestRepoFactory.CreateGraphHistory();
			string other = TestRepoFactory.CreateBranches();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						var graph = control.Content.RevisionListViewUserControl;
						// The main window restores its previous dimensions on Opened.
						// Pin the viewport after startup to compare like-for-like frames.
						window.Width = 1000;
						window.Height = 600;
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(new Size(1000, 600), window.ClientSize);
						var list = graph.RevisionListView;
						Assert.True(UiClick.WaitFor(() => graph.RevisionsDataSource.Count >= 1000), graph.RevisionsDataSource.Count.ToString());
						var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().First();
						Assert.True(UiClick.WaitFor(() => scroll.Extent.Height > 30 * scroll.Viewport.Height && scroll.Viewport.Height > 0));
						var times = new double[32];
						int containers = 0;
						double page = scroll.Viewport.Height;
						for (int i = -3; i < times.Length; i++)
						{
							var watch = Stopwatch.StartNew();
							scroll.Offset = new Vector(0, (i + 4) * page);
							Dispatcher.UIThread.RunJobs();
							using var frame = window.CaptureRenderedFrame();
							Assert.NotNull(frame);
							if (i >= 0) times[i] = watch.Elapsed.TotalMilliseconds;
							containers = Math.Max(containers, list.GetRealizedContainers().Count());
						}
						Array.Sort(times);
						_output.WriteLine($"UI7 Desktop size={window.ClientSize} rows={graph.RevisionsDataSource.Count} max={containers} mean={times.Average():F1} median={times[16]:F1} p95={times[30]:F1} ms");
						Assert.InRange(containers, 1, 80);
						Assert.True(scroll.Offset.Y >= 30 * page);
						Assert.All(list.GetRealizedContainers(), row =>
							Assert.Equal(scroll.Viewport.Width, row.Width, 1));
						Assert.True(graph.SelectedIndex >= 0);

						// Keep a selected revision outside the viewport. Switching tabs must
						// not snap the list to it, even with a queued repository refresh.
						var sha = graph.SelectedRevision.Sha;
						double offset = scroll.Offset.Y;
						Assert.True(window.TabManager.OpenRepository(other));
						Assert.True(UiClick.WaitFor(() => window.TabManager.ActiveRepositoryUserControl?.RepositoryData != null));
						var second = window.TabManager.ActiveRepositoryUserControl;
						Assert.NotSame(control, second);
						second.ActivateCommitView();
						second.Content.CommitUserControl.FullCommitMessage = "Another repository\n\nDraft B";
						for (int i = 0; i < 3; i++)
						{
							window.TabManager.SelectPreviousTab();
							Dispatcher.UIThread.RunJobs();
							Assert.Same(control, window.TabManager.ActiveRepositoryUserControl);
							Assert.Equal(sha, graph.SelectedRevision.Sha);
							Assert.Equal(offset, scroll.Offset.Y, 1);
							control.ActivateCommitView();
							if (i == 0) control.Content.CommitUserControl.FullCommitMessage = "First repository\n\nDraft A";
							Assert.Contains("Draft A", control.Content.CommitUserControl.FullCommitMessage);
							control.ActivateRevisionView();
							Dispatcher.UIThread.RunJobs();
							Assert.Equal(offset, scroll.Offset.Y, 1);
							window.TabManager.SelectNextTab();
							Dispatcher.UIThread.RunJobs();
							Assert.Same(second, window.TabManager.ActiveRepositoryUserControl);
							Assert.Contains("Draft B", second.Content.CommitUserControl.FullCommitMessage);
						}
						window.TabManager.SelectPreviousTab();
						Dispatcher.UIThread.RunJobs();
						int TopRow() => list.GetRealizedContainers()
							.Where(item => item.TranslatePoint(default, scroll) is Point pt && pt.Y + item.Bounds.Height > 0 && pt.Y < scroll.Viewport.Height)
							.Select(item => list.IndexFromContainer(item)).Min();
						int anchor = TopRow();
						Assert.True(anchor > 20);
						foreach (int width in new[] { 1200, 1440, 1000 })
						{
							window.Width = width;
							Dispatcher.UIThread.RunJobs();
							Assert.Equal(sha, graph.SelectedRevision.Sha);
							Assert.Equal(anchor, TopRow());
						}
						window.Width = 1440;
						window.Height = 900;
						Dispatcher.UIThread.RunJobs();
						scroll.Offset = default;
						Dispatcher.UIThread.RunJobs();
						using var denseFrame = window.CaptureRenderedFrame();
						var visibleRows = list.GetRealizedContainers().Where(item =>
							item.TranslatePoint(default, scroll) is Point p && p.Y >= -0.1 &&
							p.Y + item.Bounds.Height <= scroll.Viewport.Height + 0.1).ToList();
						_output.WriteLine($"UI7 Density viewport={scroll.Viewport}, fully visible={visibleRows.Count}, heights={string.Join(",", visibleRows.Select(x=>x.Bounds.Height).Distinct())}");
						Assert.NotEmpty(visibleRows);
						Assert.True(visibleRows.Count >= 24, $"Only {visibleRows.Count} commits visible");
						SaveWorkspace(window, "atlas-density");

					}
					finally
					{
						E2eMainWindowHarness.CloseRepositoryTab(window, other);
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(other);
				TestRepoFactory.Cleanup(repo);
			}
		}
	}
}
