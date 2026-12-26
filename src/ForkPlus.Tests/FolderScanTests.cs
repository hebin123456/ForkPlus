using System;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia.Threading;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.WpfCompat;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class FolderScanTests
	{
		[Fact]
		public void ScanFindsNestedGitAndLinkedWorktreesButPrunesBothMmFormats()
		{
			var parent = TestRepoFactory.CreateWithWorktree();
			var root = Path.GetDirectoryName(parent);
			try
			{
				var nested = Directory.CreateDirectory(Path.Combine(parent, "a", "b", "c", "d", "嵌套 git")).FullName;
				TestRepoFactory.GitOutput(nested, "init -q -b main");
				foreach (var marker in new[] { ".mm", ".repo" })
				{
					var mm = Directory.CreateDirectory(Path.Combine(root, "multi" + marker)).FullName;
					Directory.CreateDirectory(Path.Combine(mm, marker));
					TestRepoFactory.GitOutput(mm, "init -q -b main");
					TestRepoFactory.GitOutput(mm, "init -q -b main child");
				}
				Directory.CreateDirectory(Path.Combine(root, "invalid", ".git"));
				if (!OperatingSystem.IsWindows()) Directory.CreateSymbolicLink(Path.Combine(root, "loop"), root);
				var (repos, skipped) = RescanUserRepositoriesCommand.ScanFolder(root, default);
				Assert.Equal(0, skipped);
				Assert.Equal(5, repos.Count);
				Assert.Contains((parent, "Git"), repos);
				Assert.Contains((nested, "Git"), repos);
				Assert.Contains((Path.Combine(root, "parent-worktrees", "wt-one"), "Worktree"), repos);
				Assert.Contains((Path.Combine(root, "multi.mm"), "Git MM"), repos);
				Assert.Contains((Path.Combine(root, "multi.repo"), "Git MM"), repos);
				Assert.Throws<OperationCanceledException>(() => RescanUserRepositoriesCommand.ScanFolder(root, new CancellationToken(true)));
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void PromptWaitsForConsentThenOpensOnlySelection()
		{
			var parent = TestRepoFactory.CreateWithWorktree();
			var root = Path.GetDirectoryName(parent);
			try
			{
				var workspace = Path.Combine(root, "mobile");
				Directory.CreateDirectory(Path.Combine(workspace, ".mm"));
				TestRepoFactory.GitOutput(workspace, "init -q -b main client");
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new OpenRepositoryAlertWindow(root);
					try
					{
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						Assert.False(dialog.Results.IsVisible);
						ManualScreenshotHelper.Snap(dialog, "prompt", "current");
						var submit = UiClick.FindAll<ForkPlusDialogFooter>(dialog).Single().SubmitButton;
						UiClick.Click(submit);
						Assert.True(UiClick.WaitFor(() => dialog.Results.IsVisible));
						Assert.Equal(3, dialog.Results.ItemCount);
						Assert.Contains(workspace, dialog.Results.Items.Cast<string>());
						Assert.False(submit.IsEnabled);
						UiClick.Click(dialog.ToggleAll);
						Assert.Equal(3, dialog.Results.SelectedItems.Count);
						UiClick.Click(dialog.ToggleAll);
						Assert.Empty(dialog.Results.SelectedItems);
						dialog.Results.SelectedItem = parent;
						Assert.True(submit.IsEnabled);
						ManualScreenshotHelper.Snap(dialog, "scan", "current");
						UiClick.Click(submit);
						Assert.Equal(parent, Assert.Single(dialog.SelectedPaths));
						Assert.False(dialog.InitializeHere);
						Assert.False(Directory.Exists(Path.Combine(root, ".git")));
					}
					finally { if (dialog.IsVisible) dialog.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void SavedSourceRespectsDepthAndIgnoresOnlyExactFolders()
		{
			var root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				string api = Path.Combine(root, "api");
				string api2 = Path.Combine(root, "api2");
				Directory.CreateDirectory(Path.Combine(api, ".mm"));
				Directory.CreateDirectory(Path.Combine(api2, ".mm"));
				Assert.Empty(RescanUserRepositoriesCommand.ScanFolder(root, default, 1).Repositories);
				foreach (var path in new[] { api, api + Path.DirectorySeparatorChar })
				{
					var results = RescanUserRepositoriesCommand.ScanFolder(root, default, 2, new[] { path });
					Assert.Equal(api2, Assert.Single(results.Repositories).Path);
				}
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void OpenDirectoryShowsModalAndOpensSelectedTab()
		{
			var parent = TestRepoFactory.CreateWithWorktree();
			var root = Path.GetDirectoryName(parent);
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var window = E2eMainWindowHarness.CreateWindow();
					Exception failure = null;
					try
					{
						Dispatcher.UIThread.Post(() =>
						{
							var dialog = WpfApp.Windows.OfType<OpenRepositoryAlertWindow>().FirstOrDefault(w => w.IsVisible);
							try
							{
								Assert.NotNull(dialog);
								Assert.True(UiClick.WaitFor(() => UiClick.FindAll<ForkPlusDialogFooter>(dialog).Count > 0));
								var submit = UiClick.FindAll<ForkPlusDialogFooter>(dialog).Single().SubmitButton;
								UiClick.Click(submit);
								Assert.True(UiClick.WaitFor(() => dialog.Results.IsVisible));
								dialog.Results.SelectedItem = parent;
								UiClick.Click(submit);
							}
							catch (Exception ex) { failure = ex; }
							finally { if (dialog?.IsVisible == true) dialog.Close(); }
						}, DispatcherPriority.Background);
						OpenRepositoryCommand.OpenDirectory(window.TabManager, root);
						Assert.Null(failure);
						Assert.True(UiClick.WaitFor(() => window.TabManager.ActiveRepositoryUserControl?.GitModule.Path == parent));
						Assert.False(Directory.Exists(Path.Combine(root, ".git")));
					}
					finally { E2eMainWindowHarness.CloseRepositoryTab(window, parent); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void ClosingDuringScanDoesNotOpenOrInitialize()
		{
			var root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				Directory.CreateDirectory(Path.Combine(root, "workspace", ".repo"));
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new OpenRepositoryAlertWindow(root);
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					var footer = UiClick.FindAll<ForkPlusDialogFooter>(dialog).Single();
					UiClick.Click(footer.SubmitButton);
					UiClick.Click(footer.CancelButton);
					Assert.False(dialog.IsVisible);
					Assert.False(dialog.InitializeHere);
					Assert.Empty(dialog.SelectedPaths);
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public void EmptyScanKeepsInitializationExplicit()
		{
			var root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new OpenRepositoryAlertWindow(root);
					try
					{
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						var submit = UiClick.FindAll<ForkPlusDialogFooter>(dialog).Single().SubmitButton;
						UiClick.Click(submit);
						Assert.True(UiClick.WaitFor(() => dialog.FirstButton.IsVisible && submit.IsEnabled));
						Assert.Empty(dialog.SelectedPaths);
						Assert.False(dialog.InitializeHere);
						UiClick.Click(dialog.FirstButton);
						Assert.True(dialog.InitializeHere);
					}
					finally { if (dialog.IsVisible) dialog.Close(); }
				});
			}
			finally { TestRepoFactory.Cleanup(root); }
		}
	}
}
