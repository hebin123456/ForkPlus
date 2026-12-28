using System;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.Settings;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class ChangeTasksTests
	{
		private static ChangedFile FileChange(string name, ChangeType type = ChangeType.Modified, string old = null) =>
			new ChangedFile(name, default, default, type, false, oldPath: old);

		[Fact]
		public void EditingSnapshotPreservesCaseDraftsAndEmptyTasksWithoutSharingState()
		{
			var original = new ChangeTasks();
			var first = original.Create("Code");
			first.Draft = "Summary\n\nDetails";
			original.Create("Empty");
			original.Move("a", first);
			original.Move("A", first);
			var copy = original.CopyForEditing();
			Assert.Equal(original.Encode().ToString(), copy.Encode().ToString());
			copy.Items[0].Draft = "Edited";
			copy.Items[1].Name = "New";
			copy.Move("A", copy.Items[1]);
			copy.Remove(copy.Items[0]);
			Assert.Null(copy.Owner("a"));
			Assert.Same(copy.Items[0], copy.Owner("A"));
			Assert.Same(first, original.Owner("A"));
			Assert.Same(first, original.Owner("a"));
			Assert.Equal(2, first.Files.Count);
			Assert.Empty(original.Items[1].Files);
			Assert.Equal("Empty", original.Items[1].Name);
			Assert.Equal("Summary\n\nDetails", first.Draft);
		}

		[Fact]
		public void GroupsHaveExclusivePathsAndIndependentDrafts()
		{
			var tasks = new ChangeTasks();
			var first = tasks.Create("Build");
			var second = tasks.Create("Docs");
			Assert.Null(tasks.Create(" build "));
			Assert.Null(tasks.Create("  "));
			first.Draft = "Build Linux\n\nDetails";
			tasks.Move("a", first);
			tasks.Move("A", first);
			tasks.Move("a", second);
			Assert.Equal("A", Assert.Single(first.Files));
			Assert.True(tasks.FollowRenames(new[] { FileChange("新 文件", ChangeType.Renamed, "A") }));
			Assert.False(tasks.FollowRenames(new[] { FileChange("a", ChangeType.Renamed, "新 文件") }));
			var copy = ChangeTasks.Decode(tasks.Encode());
			Assert.Equal("Docs", copy.Owner("a").Name);
			Assert.Equal(first.Draft, copy.Owner("新 文件").Draft);
			copy.Remove(copy.Owner("a"));
			Assert.Null(copy.Owner("a"));
			Assert.Equal("Docs", tasks.Owner("a").Name);
		}

		[Fact]
		public void AmbiguousRenamesDoNotDependOnSnapshotOrder()
		{
			var tasks = new ChangeTasks();
			var owner = tasks.Create("Test");
			foreach (string path in new[] { "a", "x", "p" }) tasks.Move(path, owner);
			var renames = new[] {
				FileChange("b", ChangeType.Renamed, "a"), FileChange("c", ChangeType.Renamed, "b"),
				FileChange("y", ChangeType.Renamed, "x"), FileChange("z", ChangeType.Renamed, "x"),
				FileChange("r", ChangeType.Renamed, "p"), FileChange("r", ChangeType.Renamed, "q")
			};
			Assert.False(tasks.FollowRenames(renames));
			Assert.False(tasks.FollowRenames(renames.Reverse()));
			Assert.True(owner.Files.SetEquals(new[] { "a", "x", "p" }));
			var rename = FileChange("A", ChangeType.Renamed, "a");
			Assert.True(tasks.FollowRenames(new[] { rename, rename }));
			Assert.Same(owner, tasks.Owner("A"));
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void PartiallyStagedFileHasOneRowWithBothStates(bool stagedFirst)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var prefs = ForkPlusSettings.Default;
				string language = prefs.UiLanguage;
				prefs.UiLanguage = "en";
				var changes = new[] { stagedFirst, !stagedFirst, stagedFirst }
					.Select(staged => new ChangedFile("a.cs", default, default, ChangeType.Modified, staged)).ToArray();
				var dialog = new ChangeTasksWindow(new ChangeTasks(), changes, null, Array.Empty<string>());
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.Single(dialog.Files.Items);
					Assert.Contains(dialog.Files.GetVisualDescendants().OfType<TextBlock>(),
						label => label.Text?.StartsWith("Staged + Unstaged", StringComparison.Ordinal) == true);
				}
				finally
				{
					dialog.Close();
					prefs.UiLanguage = language;
				}
			});
		}

		[Fact]
		public void PreselectionBatchesRangesAndMovesOnlyEligiblePaths()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var tasks = new ChangeTasks();
				var group = tasks.Create("Build");
				tasks.Move("missing", group);
				var files = Enumerable.Range(0, 10000).Select(i => FileChange($"src/{i}")).Append(FileChange("src/1")).ToArray();
				var selection = files.Take(10000).Where((_, i) => i != 12 && i != 5099)
					.Select(file => file.Path).Reverse().Concat(new[] { "src/1", "Src/12", "missing" });
				var dialog = new ChangeTasksWindow(tasks, files, group, selection);
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(9998, dialog.Files.SelectedItems.Count);
					Assert.DoesNotContain("missing", dialog.Files.SelectedItems.Cast<string>());
					Assert.True(dialog.Assign.IsEnabled);
					UiClick.Click(dialog.Assign);
					Assert.Null(dialog.Tasks.Owner("src/12"));
					Assert.Null(dialog.Tasks.Owner("src/5099"));
					Assert.Equal(9999, dialog.Tasks.Items.Single().Files.Count);
					Assert.Equal(9998, dialog.Files.SelectedItems.Count);
					dialog.Search.Text = "src/999";
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(11, dialog.Files.SelectedItems.Count);
					dialog.Search.Text = "";
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(11, dialog.Files.SelectedItems.Count);
					Assert.Single(group.Files);
				}
				finally { dialog.Close(); }
			});
		}

		[Fact]
		public void LargeSearchWidensAgainAndInvalidatesOnRenameAndMove()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var tasks = new ChangeTasks();
				var first = tasks.Create("Docs");
				tasks.Move("missing", first);
				tasks.Move("File1", first);
				var files = Enumerable.Range(0, 10000).Select(i => FileChange($"File{i}"))
					.Append(FileChange("file1")).Append(FileChange("File1")).ToArray();
				var dialog = new ChangeTasksWindow(tasks, files, first, Array.Empty<string>());
				try
				{
					dialog.Show();
					void Check(string query, int count)
					{
						dialog.Search.Text = query;
						Dispatcher.UIThread.RunJobs();
						Assert.Equal(count, dialog.Files.ItemCount);
					}
					Check("", 10002);
					Check("filE999", 11);
					Check("file9999", 1);
					Check("file99", 111);
					Check("DOC", 2);
					dialog.TaskName.Text = "Other";
					UiClick.Click(dialog.RenameTask);
					Check("DOC", 0);
					Check("other", 2);
					dialog.Files.SelectedItem = "File1";
					UiClick.Click(dialog.Unassign);
					Check("other", 1);
					Assert.Equal("missing", Assert.Single(dialog.Files.Items));
					dialog.UnassignedOnly.IsChecked = true;
					Check("other", 0);
					Check("", 10001);
					dialog.UnassignedOnly.IsChecked = false;
					Check("", 10002);
				}
				finally { dialog.Close(); }
			});
		}

		[Fact]
		public void SuggestionsOnlyAssignKnownIdsAndCannotReplaceManualWork()
		{
			var tasks = new ChangeTasks();
			var manual = tasks.Create("Manual");
			tasks.Move("private.cs", manual);
			var input = new TaskSuggestions(tasks, new[] {
				FileChange("private.cs"), FileChange("ignored", ChangeType.Ignored), FileChange("conflict", ChangeType.Unmerged),
				FileChange("a.cs"), FileChange("a.cs"), FileChange("d.md"), FileChange("b.cs") });
			Assert.Equal(3, input.Count);
			var many = new TaskSuggestions(tasks, Enumerable.Range(0, 101).Select(i => FileChange($"file-{i}")));
			Assert.Equal(100, many.Count);
			Assert.DoesNotContain("file-100", many.Prompt("en"));
			Assert.DoesNotContain("private.cs", input.Prompt("en"));
			Assert.Contains("a.cs", input.Prompt("en"));
			Assert.Equal(0, input.Apply("not [json]", tasks));
			Assert.Equal(2, input.Apply("""
				```json
				[{"name":"Manual","ids":[2]}, {"name":"Code","draft":"Fix build","ids":[0,-1,0,9000]},
				 {"name":"Docs","ids":[1,0,"2"]}, {"name":"Unknown","ids":["../../other"]}]
				```
				""", tasks));
			Assert.Equal(3, tasks.Items.Count);
			Assert.Equal("Fix build", tasks.Owner("a.cs").Draft);
			Assert.Same(manual, tasks.Owner("private.cs"));
			Assert.Null(tasks.Owner("b.cs"));
			Assert.Equal("Docs", tasks.Owner("d.md").Name);
		}

		[Fact]
		public void SearchAndEscapePreserveVisibleSelectionsAndTheCommitDraft()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var tasks = new ChangeTasks();
				var group = tasks.Create("提交编排");
				tasks.Move("src/build.cs", group);
				var files = new[] { FileChange("src/build.cs"), FileChange("tests/build.cs"), FileChange("docs/guide.md") };
				var dialog = new ChangeTasksWindow(tasks, files, group, new[] { "src/build.cs", "tests/build.cs" });
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					dialog.Draft.Text = "统一提交说明与文件分组的显示";
					dialog.Draft.Focus();
					dialog.Draft.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F,
						KeyModifiers = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control });
					Dispatcher.UIThread.RunJobs();
					Assert.True(dialog.Search.IsKeyboardFocusWithin);
					dialog.Search.Text = "src/";
					Dispatcher.UIThread.RunJobs();
					Assert.Equal("src/build.cs", Assert.Single(dialog.Files.SelectedItems.Cast<string>()));
					dialog.Search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
					Dispatcher.UIThread.RunJobs();
					Assert.True(dialog.IsVisible);
					Assert.Equal(3, dialog.Files.ItemCount);
					Assert.Equal("src/build.cs", Assert.Single(dialog.Files.SelectedItems.Cast<string>()));
					Assert.Equal("统一提交说明与文件分组的显示", dialog.Draft.Text);
					WorkspaceNavigationTests.SaveWorkspace(dialog, "ai-tasks");
					dialog.Width = 720;
					dialog.Height = 500;
					dialog.Search.Text = "empty";
					Dispatcher.UIThread.RunJobs();
					Assert.True(dialog.EmptyFiles.IsEffectivelyVisible);
					Assert.False(dialog.Assign.IsEnabled);
					Assert.True(dialog.TaskList.Bounds.Height >= 40);
					Assert.True(dialog.Files.Bounds.Height >= 40);
					WorkspaceNavigationTests.SaveWorkspace(dialog, "ai-tasks-small");
				}
				finally { dialog.Close(); }
			});
		}

		[Fact]
		public void StopAndRetryGroupingKeepsNewSelectionAndIgnoresLateResults()
		{
			using var started = new ManualResetEventSlim();
			using var release = new ManualResetEventSlim();
			int calls = 0;
			using var server = OpenAiStubServer.Start(_ =>
			{
				if (Interlocked.Increment(ref calls) == 1)
				{
					started.Set();
					release.Wait(TimeSpan.FromSeconds(8));
					return """[{"name":"Old","ids":[0]}]""";
				}
				return """[{"name":"New","ids":[0]}]""";
			});
			HeadlessAppBootstrap.Run(() =>
			{
				var prefs = ForkPlusSettings.Default;
				var old = (prefs.AiReviewServiceUrl, prefs.AiReviewApiKey, prefs.AiReviewSelectedModel);
				var tasks = new ChangeTasks();
				var changes = new[] { FileChange("src/test.cs"), FileChange("docs/guide.md") };
				var dialog = new ChangeTasksWindow(tasks, changes, null, new[] { "src/test.cs" });
				try
				{
					(prefs.AiReviewServiceUrl, prefs.AiReviewApiKey, prefs.AiReviewSelectedModel) = (server.BaseUrl, "local", "test-model");
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					dialog.Search.Text = "test";
					UiClick.Click(dialog.Suggest);
					Assert.True(UiClick.WaitFor(() => started.IsSet && dialog.StopSuggestion.IsEffectivelyVisible));
					Assert.False(dialog.Editor.IsEnabled);
					Assert.True(dialog.StopSuggestion.IsEffectivelyEnabled);
					WorkspaceNavigationTests.SaveWorkspace(dialog, "ai-grouping");
					UiClick.Click(dialog.StopSuggestion);
					Assert.True(dialog.Editor.IsEnabled);
					Assert.False(dialog.StopSuggestion.IsVisible);
					Assert.Equal("test", dialog.Search.Text);
					Assert.Empty(dialog.Tasks.Items);
					UiClick.Click(dialog.Suggest);
					release.Set();
					Assert.True(UiClick.WaitFor(() => calls == 2 && dialog.Editor.IsEnabled, 12000));
					Assert.Equal("New", Assert.Single(dialog.Tasks.Items).Name);
					Assert.Empty(tasks.Items);
				}
				finally
				{
					release.Set();
					dialog.Close();
					(prefs.AiReviewServiceUrl, prefs.AiReviewApiKey, prefs.AiReviewSelectedModel) = old;
				}
			});
		}

		[Fact]
		public void AiPreviewUsesConfiguredServiceAndLeavesOriginalUntouched()
		{
			using var server = OpenAiStubServer.Start(_ => """
				[{"name":"Tests","draft":"Cover edge cases","ids":[0,42]}]
				""");
			HeadlessAppBootstrap.Run(() =>
			{
				var prefs = ForkPlusSettings.Default;
				var old = (prefs.AiReviewServiceUrl, prefs.AiReviewApiKey, prefs.AiReviewSelectedModel);
				var tasks = new ChangeTasks();
				tasks.Move("manual.cs", tasks.Create("Manual"));
				var changes = new[] { FileChange("test.cs"), FileChange("manual.cs") };
				var dialog = new ChangeTasksWindow(tasks, changes, null, Array.Empty<string>());
				try
				{
					prefs.AiReviewServiceUrl = server.BaseUrl;
					prefs.AiReviewApiKey = "stub-key";
					prefs.AiReviewSelectedModel = "stub-model";
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					UiClick.Click(dialog.Suggest);
					Assert.True(UiClick.WaitFor(() => dialog.Editor.IsEnabled));
					var request = Assert.Single(server.ChatRequestBodies);
					Assert.Contains("test.cs", request);
					Assert.DoesNotContain("manual.cs", request);
					Assert.Equal("Tests", dialog.Tasks.Owner("test.cs")?.Name);
					Assert.Equal("Cover edge cases", dialog.Draft.Text);
					Assert.Equal("Manual", dialog.Tasks.Owner("manual.cs").Name);
					Assert.Null(tasks.Owner("test.cs"));
				}
				finally
				{
					dialog.Close();
					(prefs.AiReviewServiceUrl, prefs.AiReviewApiKey, prefs.AiReviewSelectedModel) = old;
				}
			});
		}

		[Fact]
		public void TaskEditorMovesFilesKeepsDraftAndCancelLeavesOriginalUntouched()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var original = new ChangeTasks();
				var changes = new[] { FileChange("src/build.cs"), FileChange("tests/build.cs"), FileChange("README.md") };
				var dialog = new ChangeTasksWindow(original, changes, null, new[] { "src/build.cs", "tests/build.cs" });
				dialog.Show();
				Dispatcher.UIThread.RunJobs();
				try
				{
					dialog.TaskName.Text = "Build";
					UiClick.Click(dialog.CreateTask);
					Assert.True(dialog.Assign.IsEnabled);
					UiClick.Click(dialog.Assign);
					Assert.Equal(2, dialog.Tasks.Items.Single().Files.Count);
					dialog.Draft.Text = "Fix build";
					Assert.Equal("Fix build", dialog.Tasks.Items.Single().Draft);
					dialog.TaskName.Text = "Documentation";
					UiClick.Click(dialog.CreateTask);
					Assert.Equal("", dialog.Draft.Text);
					dialog.TaskList.SelectedIndex = 0;
					Assert.Equal("Fix build", dialog.Draft.Text);
					dialog.UnassignedOnly.IsChecked = true;
					Assert.Equal("README.md", Assert.Single(dialog.Files.Items));
					dialog.UnassignedOnly.IsChecked = false;
					ScreenshotHelper.Snap(dialog, "01-tasks", "change-tasks");
					Assert.Empty(original.Items);
				}
				finally { dialog.Close(); }
			});
		}

		[Fact]
		public void LateTemplateReadCannotReplaceNewCommitText()
		{
			string repo = TestRepoFactory.CreateWorkingDir();
			try
			{
				File.WriteAllText(Path.Combine(repo, ".git", "template.txt"), "Template");
				TestRepoFactory.GitOutput(repo, "config commit.template .git/template.txt");
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						control.ActivateCommitView();
						var commit = control.Content.CommitUserControl;
						Assert.True(UiClick.WaitFor(() => commit.StageFileUserControl.AllStagedFiles.Length == 1));
						commit.TasksButton.Focus();
						commit.FullCommitMessage = "";
						commit.FocusCommitMessageField();
						Assert.True(UiClick.WaitFor(() => commit.FullCommitMessage == "Template"));
						commit.TasksButton.Focus();
						commit.FullCommitMessage = "New draft";
						Assert.True(UiClick.WaitFor(() => control.JobQueue.IsIdle));
						Dispatcher.UIThread.RunJobs();
						Assert.Equal("New draft", commit.FullCommitMessage);
						commit.FullCommitMessage = "";
						commit.FocusCommitMessageField();
						commit.FullCommitMessage = "Typed immediately";
						Assert.True(UiClick.WaitFor(() => control.JobQueue.IsIdle));
						Dispatcher.UIThread.RunJobs();
						Assert.Equal("Typed immediately", commit.FullCommitMessage);
					}
					finally { E2eMainWindowHarness.CloseRepositoryTab(window, repo); }
				});
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public void FilterLimitsStageAllButAlwaysShowsActualIndex()
		{
			string repo = TestRepoFactory.CreateWorkingDir();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						control.ActivateCommitView();
						var commit = control.Content.CommitUserControl;
						var stage = commit.StageFileUserControl;
						Assert.True(UiClick.WaitFor(() => stage.AllUnstagedFiles.Length == 3 && stage.AllStagedFiles.Length == 1));
						Exception dialogError = null;
						Dispatcher.UIThread.Post(() =>
						{
							var dialog = ForkPlus.UI.WpfCompat.WpfApp.Windows.OfType<ChangeTasksWindow>().FirstOrDefault();
							try
							{
								Assert.NotNull(dialog);
								dialog.TaskName.Text = "Feature";
								UiClick.Click(dialog.CreateTask);
								dialog.Files.SelectedItem = "a.txt";
								UiClick.Click(dialog.Assign);
								dialog.Draft.Text = "Update feature";
								Dispatcher.UIThread.RunJobs();
								UiClick.Click(UiClick.FindAll<ForkPlus.UI.UserControls.ForkPlusDialogFooter>(dialog).Single().SubmitButton);
							}
							catch (Exception ex) { dialogError = ex; dialog?.Close(); }
						}, DispatcherPriority.Background);
						UiClick.Click(commit.TasksButton);
						Assert.Null(dialogError);
						var task = Assert.Single(control.GitModule.Settings.Tasks.Items);
						Assert.Equal("a.txt", Assert.Single(task.Files));
						Assert.Equal("Update feature", Assert.Single(RepositorySettings.Load(control.GitModule).Tasks.Items).Draft);
						commit.TaskFilter.SelectedItem = task;
						Assert.Equal(2, commit.TaskFilter.SelectedIndex);
						Assert.True(UiClick.WaitFor(() => stage.AllUnstagedFiles.Length == 1));
						Assert.Equal("a.txt", Assert.Single(stage.AllUnstagedFiles).Path);
						Assert.Equal("c.txt", Assert.Single(stage.AllStagedFiles).Path);
						Assert.Contains("1", commit.TaskHint.Text);
						UiClick.Click(commit.UseDraft);
						Assert.Equal("Update feature", commit.FullCommitMessage);
						Assert.False(commit.UseDraft.IsEnabled);
						ScreenshotHelper.Snap(window, "02-filter", "change-tasks");
						UiClick.Click(stage.StageAllButton);
						Assert.True(UiClick.WaitFor(() => stage.AllStagedFiles.Length == 2 && stage.AllUnstagedFiles.Length == 0));
						Assert.False(stage.StageAllButton.IsEnabled);
						// Staged files from other tasks remain visible. A group cannot clear the index via shortcut.
						stage.StagedFilesFileListUserControl.SelectFile("a.txt");
						Dispatcher.UIThread.RunJobs();
						Assert.True(stage.IsStagedListSelected);
						UiClick.ToggleAllStaging(stage);
						Assert.True(UiClick.WaitFor(() => control.JobQueue.IsIdle));
						Assert.Equal(new[] { "a.txt", "c.txt" }, TestRepoFactory.GitOutput(repo, "diff --cached --name-only")
							.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries));
						commit.TaskFilter.SelectedIndex = 0;
						Assert.True(UiClick.WaitFor(() => stage.AllUnstagedFiles.Length == 2));
					}
					finally { E2eMainWindowHarness.CloseRepositoryTab(window, repo); }
				});
			}
			finally { TestRepoFactory.Cleanup(repo); }
		}

		[Fact]
		public void WorktreeMenuOpensLockedLinkedTreeAndReusesExistingTab()
		{
			string repo = TestRepoFactory.CreateWithWorktree();
			string other = Path.Combine(Path.GetDirectoryName(repo), "parent-worktrees", "wt-one");
			try
			{
				TestRepoFactory.GitOutput(repo, "worktree lock --reason review ../parent-worktrees/wt-one");
				File.WriteAllText(Path.Combine(other, "new.txt"), "WIP");
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
						var settings = control.GitModule.Settings;
						settings.Tasks.Create("Only main").Draft = "Local draft";
						settings.Save();
						Assert.Single(RepositorySettings.Load(control.GitModule).Tasks.Items);
						Assert.True(UiClick.WaitFor(() => control.RepositoryData?.Worktrees.Items.Length > 0));
						var menu = window.Toolbar.BranchToolbarDropdownButton.ContextMenu;
						void Switch(string path)
						{
							menu.Open(window.Toolbar.BranchToolbarDropdownButton);
							MenuItem target = null;
							Assert.True(UiClick.WaitFor(() =>
							{
								target = menu.Items.OfType<MenuItem>().FirstOrDefault(i => i.Tag is WorkspaceEntry entry && entry.Path == path);
								return target != null;
							}));
							Assert.True(target.IsEnabled);
							if (path == other)
							{
								var entry = (WorkspaceEntry)target.Tag;
								Assert.True(entry.IsLocked);
								Assert.Equal("review", entry.LockReason);
								Assert.Equal("feature/one", entry.BranchName);
								Assert.True(UiClick.WaitFor(() => ((TextBlock)((DockPanel)((StackPanel)target.Header).Children[0]).Children[0]).Text
									.Contains(E2eMainWindowHarness.Tr("Local changes"))));
							}
							target.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
							menu.Close();
							Assert.True(UiClick.WaitFor(() => window.TabManager.ActiveRepositoryUserControl?.GitModule?.Path == path));
						}
						Switch(other);
						Assert.Empty(window.TabManager.ActiveRepositoryUserControl.GitModule.Settings.Tasks.Items);
						Assert.True(UiClick.WaitFor(() => window.TabManager.ActiveRepositoryUserControl.RepositoryData?.Worktrees.Items.Length > 0));
						Switch(repo);
						Assert.Same(control, window.TabManager.ActiveRepositoryUserControl);
						Assert.Equal("Local draft", control.GitModule.Settings.Tasks.Items.Single().Draft);
					}
					finally
					{
						E2eMainWindowHarness.CloseRepositoryTab(window, other);
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(Path.GetDirectoryName(repo)); }
		}
	}
}
