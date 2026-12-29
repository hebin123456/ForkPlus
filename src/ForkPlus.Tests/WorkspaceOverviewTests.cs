using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Controls;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class WorkspaceOverviewTests
	{
		[Fact]
		public void LinkedTreeActions_AreScopedAndShowStoredLockReason()
		{
			var work = TestRepoFactory.CreateWithWorktree();
			try
			{
				TestRepoFactory.GitOutput(work, "worktree lock --reason demo ../parent-worktrees/wt-one");
				HeadlessAppBootstrap.Run(() =>
				{
					var host = new Window { Width = 866, Height = 526 };
					var dialog = new WorkspaceOverviewControl(() => [new WorkspaceEntry(work)], work, null, true,
						(_, _) => false, null, host.Close);
					host.Content = dialog;
					try
					{
						host.Show();
						Assert.True(UiClick.WaitFor(() => dialog.Rows.ItemCount == 2 && dialog.SelectVisible.IsEnabled));
						var linked = dialog.Rows.Items.Cast<WorkspaceRow>().Single(r => !r.Status.Entry.IsMain);
						dialog.Rows.SelectedItem = linked;
						Assert.True(dialog.WorktreeActions.IsVisible);
						Assert.Equal("demo", dialog.LockReason.Text);
						Assert.True(dialog.LockReason.IsReadOnly);
						Assert.False(dialog.RepairButton.IsVisible);
						linked.Marked = true;
						Assert.True(dialog.PullButton.IsEnabled);
						ScreenshotHelper.Snap(host, "02-worktree-actions", "workspace-overview");
						dialog.Rows.SelectedItem = dialog.Rows.Items.Cast<WorkspaceRow>().Single(r => r.Status.Entry.IsMain);
						Assert.False(dialog.WorktreeActions.IsVisible);
					}
					finally { dialog.Detach(); host.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(Path.GetDirectoryName(work)); }
		}

		[Fact]
		public async Task GitMmRoot_IsNavigableWithoutFetchingAnUnselectedSubrepo()
		{
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				var status = await WorkspaceScanner.InspectAsync(new WorkspaceEntry(root), default);
				Assert.True(status.IsGitMmRoot);
				Assert.True(status.CanOpen);
				Assert.False(status.CanFetch);
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void MigrationKeepsMembersAcrossTabCloseRenameAndEmptyMembership()
		{
			var roots = Enumerable.Range(1, 20).Select(i => Path.Combine(Path.GetTempPath(), "仓库 " + i)).ToArray();
			var legacy = new JObject
			{
				["ActiveWorkspace"] = "Home",
				["All"] = new JArray(new JObject
				{
					["Name"] = "Home",
					["Repositories"] = new JArray(roots),
					["ActiveRepository"] = roots[0]
				})
			};
			var settings = ForkPlusSettings.WorkspacesSettings.Coder.Decode(legacy);
			var original = settings.ActiveWorkspace;
			Assert.Equal(roots, original.Members);
			original.Repositories = roots.Take(2).ToArray();
			original.Repositories = new[] { roots[0] };
			original.OverviewOpen = true;
			var renamed = new WorkspaceViewModel(original) { Name = "New name" }.CreateWorkspace();
			settings.Update(new[] { renamed }, renamed, true);
			Workspace Restore() => ForkPlusSettings.WorkspacesSettings.Coder.Decode(
				(JObject)ForkPlusSettings.WorkspacesSettings.Coder.Encode(settings)).ActiveWorkspace;
			var restored = Restore();
			Assert.Equal(original.Id, restored.Id);
			Assert.True(restored.OverviewOpen);
			Assert.Single(restored.Repositories);
			Assert.Equal(roots, restored.Members);
			foreach (string path in roots) renamed.SetMembership(path, false);
			Assert.Empty(Restore().Members);
			renamed.SetMembership(roots[1], true);
			renamed.SetMembership(roots[1] + Path.DirectorySeparatorChar, true);
			Assert.Equal(roots[1], Assert.Single(Restore().Members));
			Assert.Equal(roots[0], Assert.Single(Restore().Repositories));
		}

		[Fact]
		public void OverviewTab_ReusesTabAndKeepsMemberAfterClosingEditor()
		{
			string path = TestRepoFactory.CreateClean();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					E2eMainWindowHarness.OpenTab(path, out var window);
					var tabs = window.TabManager;
					var workspace = ForkPlusSettings.Default.Workspaces.ActiveWorkspace;
					try
					{
						tabs.ShowWorkspaceOverview();
						var tab = tabs.ActiveTab;
						Assert.Equal(TabItemMode.Workspace, tab.Mode);
						var overview = Assert.IsType<WorkspaceOverviewControl>(tab.Content);
						tabs.ShowWorkspaceOverview();
						Assert.Same(tab, tabs.ActiveTab);
						overview.ScopeBox.SelectedIndex = 0;
						Assert.True(UiClick.WaitFor(() => overview.Rows.Items.Cast<WorkspaceRow>().Any(r => r.Path == path)));
						overview.Rows.SelectedItem = overview.Rows.Items.Cast<WorkspaceRow>().Single(r => r.Path == path);
						overview.MembershipButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						Assert.True(workspace.ContainsMember(path));
						tabs.CloseTab(path);
						tabs.SaveSession();
						Assert.True(workspace.OverviewOpen);
						Assert.DoesNotContain(path, workspace.Repositories);
						overview.ScopeBox.SelectedIndex = overview.ScopeBox.ItemCount - 1;
						Assert.True(UiClick.WaitFor(() => overview.Rows.Items.Cast<WorkspaceRow>().Any(r => r.Path == path)));
						overview.Rows.SelectedItem = overview.Rows.Items.Cast<WorkspaceRow>().Single(r => r.Path == path);
						overview.OpenButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						Assert.True(UiClick.WaitFor(() => tabs.ActiveRepositoryUserControl?.GitModule?.Path == path));
						tabs.ShowWorkspaceOverview();
						Assert.Same(tab, tabs.ActiveTab);
						tabs.CloseActiveTab();
						Assert.True(workspace.ContainsMember(path));
					}
					finally
					{
						workspace.SetMembership(path, false);
						if (tabs.ActiveTab?.Mode == TabItemMode.Workspace) tabs.CloseActiveTab();
						E2eMainWindowHarness.CloseRepositoryTab(window, path);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(path); }
		}

		[Fact]
		public async Task Scan_StatusesStayIndependent_AndDoNotTouchIndex()
		{
			string clean = TestRepoFactory.CreateClean();
			string diverged = TestRepoFactory.CreateAheadBehind();
			string conflict = TestRepoFactory.CreateConflict();
			string empty = TestRepoFactory.CreateEmpty(withUntracked: true);
			try
			{
				File.AppendAllText(Path.Combine(clean, "a.txt"), "stage\n");
				TestRepoFactory.GitOutput(clean, "add a.txt");
				File.AppendAllText(Path.Combine(clean, "a.txt"), "modify\n");
				string nested = Directory.CreateDirectory(Path.Combine(clean, "lost repository")).FullName;
				File.WriteAllText(Path.Combine(nested, "新文件.txt"), "untracked");
				var index = Path.Combine(clean, ".git", "index");
				byte[] indexBefore = File.ReadAllBytes(index);
				var entries = new[] { clean, clean + Path.DirectorySeparatorChar, diverged, conflict, nested, empty };
				var rows = new ConcurrentDictionary<string, WorkspaceStatus>();
				await WorkspaceScanner.ScanAsync(entries.Select(path => new WorkspaceEntry(path)), row =>
					Assert.True(rows.TryAdd(row.Entry.Path, row)), default);
				Assert.Equal(5, rows.Count);
				Assert.Equal((2, 1, 1, 1), (rows[clean].Changed, rows[clean].Staged, rows[clean].Unstaged, rows[clean].Untracked));
				Assert.Equal(indexBefore, File.ReadAllBytes(index));
				Assert.Equal((2, 1, "origin/main"), (rows[diverged].Ahead, rows[diverged].Behind, rows[diverged].Upstream));
				Assert.True(rows[diverged].HasTrackingCounts);
				Assert.True(rows[diverged].Matches("ORIGIN/ma"));
				Assert.Equal(1, rows[conflict].Conflicts);
				Assert.False(rows[nested].CanOpen);
				Assert.Equal("(initial)", rows[empty].Commit);
				Assert.True(rows[empty].Untracked > 0);
			}
			finally
			{
				TestRepoFactory.Cleanup(clean);
				TestRepoFactory.Cleanup(Path.GetDirectoryName(diverged));
				TestRepoFactory.Cleanup(conflict);
				TestRepoFactory.Cleanup(empty);
			}
		}

		[Fact]
		public async Task Worktrees_FromLinkedTree_ReportLockDetachAndMissingDirectory()
		{
			string parent = TestRepoFactory.CreateWithWorktree();
			try
			{
				var linked = (await WorkspaceScanner.WorktreesAsync(parent, default)).Single(e => e.Name == "wt-one");
				TestRepoFactory.GitOutput(linked.Path, "checkout --detach");
				TestRepoFactory.GitOutput(parent, "worktree lock --reason test ../parent-worktrees/wt-one");
				var entries = await WorkspaceScanner.WorktreesAsync(linked.Path, default);
				Assert.Equal(2, entries.Count);
				Assert.True(entries.Single(e => e.Name == "wt-one").IsLocked);
				var rows = new ConcurrentBag<WorkspaceStatus>();
				await WorkspaceScanner.ScanAsync(entries, rows.Add, default);
				Assert.Equal("(detached)", rows.Single(x => x.Entry.Name == "wt-one").Branch);
				Assert.Equal("main", rows.Single(x => x.Entry.Name == "parent").Branch);
				TestRepoFactory.GitOutput(parent, "worktree unlock ../parent-worktrees/wt-one");
				Directory.Move(linked.Path, linked.Path + "-moved");
				Assert.True((await WorkspaceScanner.WorktreesAsync(parent, default)).Single(x => x.Name == "wt-one").IsPrunable);
			}
			finally { TestRepoFactory.Cleanup(Path.GetDirectoryName(parent)); }
		}

		[Fact]
		public async Task Porcelain_SplitFieldsAndRenameSourceDoNotBecomeFakeHeaders()
		{
			var status = new WorkspaceStatus(new WorkspaceEntry(Path.GetTempPath()));
			var records = "# branch.head release/next\0" + "2 RM " + new string('x', 32770) +
				"\0# branch.head fake\0? new\nname\0u UU file\0? nested/\0";
			await WorkspaceScanner.ReadFieldsAsync(new StringReader(records), status.Accept, default);
			Assert.Equal("release/next", status.Branch);
			Assert.Equal((3, 1, 1, 1, 1), (status.Changed, status.Staged, status.Unstaged, status.Untracked, status.Conflicts));
			await Assert.ThrowsAsync<InvalidDataException>(() => WorkspaceScanner.ReadFieldsAsync(new StringReader("? truncated"), status.Accept, default));
		}

		[Fact]
		public async Task LegacyWorktreeListing_PreservesSpacesAndNonAsciiPaths()
		{
			var lines = new List<string>();
			await WorkspaceScanner.ReadFieldsAsync(new StringReader("worktree /code/前 端 \r\nlocked test\r\n\r\n"),
				field => lines.Add(field.ToString()), default, legacyLines: true);
			Assert.Equal(new[] { "worktree /code/前 端 ", "locked test", "" }, lines);
		}

		[Fact]
		public async Task CanceledScan_DoesNotPublish()
		{
			var entries = new[] { new WorkspaceEntry(Path.GetTempPath()) };
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
				WorkspaceScanner.ScanAsync(entries, _ => Assert.Fail("Canceled scan published a row"), new CancellationToken(true)));
		}

		[Fact]
		public void GitMmActivityAndHistory_AlignedActionsOpenAndDismissWithoutOverlap()
		{
			string workspace = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					HeadlessAppBootstrap.ExpectErrorDialogs();
					E2eMainWindowHarness.OpenTab(workspace, out var window);
					var status = window.Toolbar.StatusUserControl;
					var activity = status.ShowActivityManagerToggleButton;
					var history = status.GitMmHistoryButton;
					try
					{
						var mm = window.TabManager.ActiveGitMmUserControl;
						Assert.NotNull(mm);
						Assert.True(UiClick.WaitFor(() => mm.OverviewEntries().Length == 2 && history.IsVisible));
						var lastMenu = mm.GetType().GetField("_lastHistoryMenu",
							System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
						Assert.NotNull(lastMenu);
						void Press(Button button)
						{
							var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window).Value;
							window.MouseMove(point);
							window.MouseDown(point, MouseButton.Left);
							window.MouseUp(point, MouseButton.Left);
							Dispatcher.UIThread.RunJobs();
						}
						foreach (int width in new[] { 1400, 760 })
						{
							window.Width = width;
							window.Height = 760;
							Dispatcher.UIThread.RunJobs();
							window.UpdateLayout();
							Assert.Equal(activity.Bounds.Size, history.Bounds.Size);
							Assert.True(activity.Bounds.Width >= 28 && activity.Bounds.Height >= 28);
							Assert.Equal(activity.Bounds.Y, history.Bounds.Y);
							Assert.True(activity.Bounds.Right <= history.Bounds.Left);
							Assert.False(status.GitMmOutputButton.IsVisible);
							Assert.NotNull(ToolTip.GetTip(history));
							Assert.NotNull(ToolTip.GetTip(activity));
							Press(activity);
							Assert.True(UiClick.WaitFor(() => status.ActivityManagerPopup.IsOpen && status.ActivityManagerUserControl.Bounds.Width > 0));
							Assert.InRange(status.ActivityManagerUserControl.Bounds.Width, 120, window.ClientSize.Width);
							var manager = status.ActivityManagerUserControl;
							Assert.True(UiClick.WaitFor(() => manager.JobListBox.ItemCount > 0));
							bool Aligned()
							{
								var center = manager.TranslatePoint(new Point(manager.Bounds.Width / 2, 0), window)!.Value;
								var gap = center.Y - activity.TranslatePoint(new Point(0, activity.Bounds.Height), window)!.Value.Y;
								return Math.Abs(center.X - window.ClientSize.Width / 2) <= 1 && gap is >= 0 and <= 10
									&& manager.Bounds.Width <= window.ClientSize.Width;
							}
							Assert.True(UiClick.WaitFor(Aligned));
							// Resize across the one-row / two-row boundary while the popup is open.
							window.Width = width == 1400 ? 760 : 1400;
							Assert.True(UiClick.WaitFor(() => window.ClientSize.Width != width && Aligned()));
							window.Width = width;
							Assert.True(UiClick.WaitFor(() => window.ClientSize.Width == width && Aligned()));
							Assert.True(status.ActivityManagerPopup.IsOpen);
							var title = status.TitleTextBlock;
							var titleCenter = title.TranslatePoint(new Point(title.Bounds.Width / 2, 0), window)!.Value;
							Assert.InRange(Math.Abs(titleCenter.X - window.ClientSize.Width / 2), 0, 1);
							foreach (var label in UiClick.FindAll<TextBlock>(manager).Where(label =>
								label.Name == "FinishTimeTextBlock" && label.IsVisible && !string.IsNullOrEmpty(label.Text)))
								Assert.Matches(@"^\d{2}:\d{2}:\d{2}$", label.Text);
							WorkspaceNavigationTests.SaveWorkspace(window, "activities-" + width);
							activity.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
							Assert.True(UiClick.WaitFor(() => !status.ActivityManagerPopup.IsOpen && activity.IsChecked != true));
							Press(history);
							Assert.True(UiClick.WaitFor(() => lastMenu.GetValue(mm) is ContextMenu { IsOpen: true }));
							var menu = (ContextMenu)lastMenu.GetValue(mm);
							Assert.Same(history, menu.PlacementTarget);
							Assert.NotEmpty(menu.Items);
							WorkspaceNavigationTests.SaveWorkspace(window, "history-menu-" + width);
							menu.Close();
							Assert.True(UiClick.WaitFor(() => lastMenu.GetValue(mm) == null));
						}
					}
					finally
					{
						status.ActivityManagerPopup.Close();
						HeadlessAppBootstrap.TakeCapturedErrorDialogs();
						E2eMainWindowHarness.CloseRepositoryTab(window, workspace);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(workspace); }
		}

		[Fact]
		public void GitMm_OverviewNavigatesWithinExistingTab()
		{
			string workspace = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				HeadlessAppBootstrap.Run(delegate
				{
					HeadlessAppBootstrap.ExpectErrorDialogs();
					E2eMainWindowHarness.OpenTab(workspace, out var window);
					try
					{
						var tabs = window.TabManager;
						var mm = tabs.ActiveGitMmUserControl;
						Assert.NotNull(mm);
						Assert.True(UiClick.WaitFor(() => mm.OverviewEntries().Length == 2 && mm.SelectedRepositoryPath != null));
						var target = mm.OverviewEntries().Single(entry => entry.Path != mm.SelectedRepositoryPath);
						Assert.True(tabs.OpenOverviewEntry(target.Path, true));
						Assert.Same(mm, tabs.ActiveGitMmUserControl);
						Assert.Equal(target.Path, mm.SelectedRepositoryPath);
						Assert.Contains(tabs.OpenWorkspaceEntries(), entry => entry.Path == target.Path);
						Assert.False(tabs.OpenOverviewEntry(Path.Combine(workspace, "missing"), true));
						Assert.Equal(target.Path, mm.SelectedRepositoryPath);
					}
					finally
					{
						HeadlessAppBootstrap.TakeCapturedErrorDialogs();
						E2eMainWindowHarness.CloseRepositoryTab(window, workspace);
					}
				});
			}
			finally { TestRepoFactory.Cleanup(workspace); }
		}

		[Fact]
		public void Overview_FiltersSwitchesScopeAndOpensExactSubrepo()
		{
			string workspace = TestRepoFactory.CreateGitMmWorkspace();
			string conflict = TestRepoFactory.CreateConflict();
			string diverged = TestRepoFactory.CreateAheadBehind();
			try
			{
				string a = Path.Combine(workspace, "repoA");
				string b = Path.Combine(workspace, "repoB");
				File.AppendAllText(Path.Combine(b, "b.txt"), "more\n");
				var mm = new[] { new WorkspaceEntry(a, "Core"), new WorkspaceEntry(b, "Platform") };
				var open = new[] { mm[0], mm[1], new WorkspaceEntry(conflict, "Web UI"), new WorkspaceEntry(diverged, "Services"),
					new WorkspaceEntry(Path.Combine(workspace, "missing"), "Mobile") };
				HeadlessAppBootstrap.Run(delegate
				{
					string opened = null;
					var host = new Window { Width = 1080, Height = 678 };
					var dialog = new WorkspaceOverviewControl(() => open, a, mm, false,
						(path, inMm) => { if (inMm) opened = path; return true; }, null, host.Close);
					host.Content = dialog;
					try
					{
						host.Show();
						Assert.True(UiClick.WaitFor(() => dialog.Rows.ItemCount == 2), dialog.EmptyText.Text);
						dialog.ScopeBox.SelectedIndex = 1;
						dialog.ScopeBox.SelectedIndex = 0;
						Assert.True(UiClick.WaitFor(() => dialog.Rows.ItemCount == 5));
						ScreenshotHelper.Snap(host, "01-workspace", "workspace-overview");
						var conflictFilter = (Button)((Border)dialog.Filters.Children[2]).Child;
						conflictFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						Assert.Single(dialog.Rows.Items);
						Assert.Equal(conflict, ((WorkspaceRow)dialog.Rows.SelectedItem).Path);
						((Button)((Border)dialog.Filters.Children[0]).Child).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						dialog.SearchBox.Text = "PLATFORM";
						Dispatcher.UIThread.RunJobs();
						Assert.Single(dialog.Rows.Items);
						Assert.Equal(b, ((WorkspaceRow)dialog.Rows.SelectedItem).Path);
						dialog.ScopeBox.SelectedIndex = 2;
						Assert.True(UiClick.WaitFor(() => dialog.Rows.ItemCount == 1));
						dialog.OpenButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
						Assert.Equal(b, opened);
						Assert.False(host.IsVisible);
					}
					finally { dialog.Detach(); if (host.IsVisible) host.Close(); }
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(workspace);
				TestRepoFactory.Cleanup(conflict);
				TestRepoFactory.Cleanup(Path.GetDirectoryName(diverged));
			}
		}
	}
}
