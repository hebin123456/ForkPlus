using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.Git.Interaction;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class RepositoryTrashTests
	{
		[Fact]
		public void SettingRequiresExplicitBooleanAndConfirmationRequiresFolderName()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var json = ForkPlusSettings.Encode(ForkPlusSettings.Default);
				json.Remove("AllowRepositoryTrash");
				Assert.False(ForkPlusSettings.Decode(json).AllowRepositoryTrash);
				json["AllowRepositoryTrash"] = "true";
				Assert.False(ForkPlusSettings.Decode(json).AllowRepositoryTrash);
				var settings = ForkPlusSettings.Default;
				bool old = settings.AllowRepositoryTrash;
				var dialog = new RepositoryTrashWindow(Path.Combine(Path.GetTempPath(), "repo-test"), true, null, _ => throw new InvalidOperationException());
				try
				{
					settings.AllowRepositoryTrash = false;
					var menu = new ContextMenu();
					RepositoryTrashWindow.AddMenu(menu, "example", true);
					Assert.False(menu.Items.OfType<MenuItem>().Single().IsVisible);
					settings.AllowRepositoryTrash = true;
					Assert.True(ForkPlusSettings.Decode(ForkPlusSettings.Encode(settings)).AllowRepositoryTrash);
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					var submit = UiClick.FindAll<ForkPlusDialogFooter>(dialog).Single().SubmitButton;
					Assert.False(submit.IsEnabled);
					dialog.Confirmation.Text = "repo";
					Dispatcher.UIThread.RunJobs();
					Assert.False(submit.IsEnabled);
					dialog.Confirmation.Text = "repo-test";
					Dispatcher.UIThread.RunJobs();
					Assert.True(submit.IsEnabled);
				}
				finally { dialog.Close(); settings.AllowRepositoryTrash = old; }
			});
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void FailedMovePreservesTabsAndRetryClosesOnlyTheMovedFolder(bool mm)
		{
			string root = mm ? TestRepoFactory.CreateGitMmWorkspace() : TestRepoFactory.CreateBasic();
			string moved = root + "-moved";
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var prefs = ForkPlusSettings.Default;
					bool old = prefs.AllowRepositoryTrash;
					prefs.AllowRepositoryTrash = false;
					E2eMainWindowHarness.OpenTab(root, out var window);
					var tabs = window.TabManager;
					int attempts = 0;
					var dialog = new RepositoryTrashWindow(root, mm, tabs, path =>
					{
						if (++attempts == 1) throw new IOException("locked");
						Directory.Move(path, moved);
					});
					try
					{
						if (mm)
						{
							Assert.True(UiClick.WaitFor(() => tabs.ActiveGitMmUserControl.OverviewEntries().Length == 2));
							var sub = (TabItem)tabs.ActiveGitMmUserControl.SubreposTabControl.SelectedItem;
							sub.ContextMenu.Open(sub);
							Dispatcher.UIThread.RunJobs();
							Assert.True(sub.ContextMenu.Items.OfType<MenuItem>().Count() >= 4);
							Assert.False(sub.ContextMenu.Items.OfType<MenuItem>().Last().IsVisible);
							sub.ContextMenu.Close();
							Assert.True(tabs.OpenRepository(Path.Combine(root, "repoA")));
						}
						var tab = tabs.ActiveTab;
						prefs.AllowRepositoryTrash = true;
						var menu = tab.ContextMenu;
						menu.Open(tab);
						Dispatcher.UIThread.RunJobs();
						Assert.True(menu.Items.OfType<MenuItem>().Last().IsVisible);
						menu.Close();
						dialog.Show();
						dialog.Confirmation.Text = Path.GetFileName(root);
						Dispatcher.UIThread.RunJobs();
						var submit = UiClick.FindAll<ForkPlusDialogFooter>(dialog).Single().SubmitButton;
						UiClick.Click(submit);
						Assert.True(UiClick.WaitFor(() => dialog.Failure.IsVisible));
						Assert.Equal(1, attempts);
						Assert.Same(tab, tabs.ActiveTab);
						Assert.True(Directory.Exists(root));
						Assert.Contains(RepositoryManager.Instance.Repositories, r => r.Path == root);
						UiClick.Click(submit);
						Assert.True(UiClick.WaitFor(() => !dialog.IsVisible));
						Assert.Equal(2, attempts);
						Assert.DoesNotContain(tabs.OpenWorkspaceEntries(), e => RepositoryUse.Contains(root, e.Path));
						Assert.DoesNotContain(RepositoryManager.Instance.Repositories, r => RepositoryUse.Contains(root, r.Path));
						Assert.True(Directory.Exists(moved));
					}
					finally
					{
						prefs.AllowRepositoryTrash = old;
						prefs.Save();
						dialog.Close();
						E2eMainWindowHarness.CloseRepositoryTab(window, root);
						if (mm)
							Assert.All(HeadlessAppBootstrap.TakeCapturedErrorDialogs(), text => Assert.Contains("git-mm", text));
					}
				});
			}
			finally
			{
				if (Directory.Exists(root)) TestRepoFactory.Cleanup(root);
				if (Directory.Exists(moved)) TestRepoFactory.Cleanup(moved);
			}
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task WaitsForGitAndMovesExactlyOneRoot(bool workspace)
		{
			string parent = Directory.CreateTempSubdirectory().FullName;
			string path = Path.Combine(parent, "test repo");
			string target = Path.Combine(parent, "moved");
			try
			{
				Directory.CreateDirectory(Path.Combine(path, workspace ? ".mm" : ".git"));
				string child = workspace ? Directory.CreateDirectory(Path.Combine(path, "repo")).FullName : path;
				Directory.CreateDirectory(Path.Combine(child, ".git"));
				File.WriteAllText(Path.Combine(child, "untracked"), "local");
				Assert.Throws<IOException>(() => RepositoryTrash.Validate(path, !workspace));
				Assert.Throws<IOException>(() => RepositoryTrash.Validate(parent, false));
				Assert.Throws<IOException>(() => RepositoryTrash.Validate(Path.GetPathRoot(parent), false));
				using var active = RepositoryUse.TryEnter(child);
				Assert.NotNull(active);
				Task pending = RepositoryTrash.MoveAsync(path, workspace, () => true, root =>
				{
					Assert.Equal(path, root);
					Assert.Null(RepositoryUse.TryEnter(child));
					using var adjacent = RepositoryUse.TryEnter(path + "-unrelated");
					Assert.NotNull(adjacent);
					Directory.Move(root, target);
				});
				Assert.False(pending.IsCompleted);
				active.Dispose();
				await pending;
				Assert.True(File.Exists(Path.Combine(workspace ? Path.Combine(target, "repo") : target, "untracked")));
				Assert.False(Directory.Exists(path));
				using var restored = RepositoryUse.TryEnter(child);
				Assert.NotNull(restored);
			}
			finally { TestRepoFactory.Cleanup(parent); }
		}

		[Fact]
		public async Task TrashFailureAndLinksNeverFallBackToDeletion()
		{
			string parent = Directory.CreateTempSubdirectory().FullName;
			string path = Path.Combine(parent, "repo");
			try
			{
				Directory.CreateDirectory(Path.Combine(path, ".git"));
				if (OperatingSystem.IsLinux())
				{
					string link = Path.Combine(parent, "alias");
					Directory.CreateSymbolicLink(link, path);
					Assert.Throws<IOException>(() => RepositoryTrash.Validate(link, false));
					Directory.Delete(link);
				}
				await Assert.ThrowsAsync<IOException>(() => RepositoryTrash.MoveAsync(path, false, () => true,
					_ => throw new IOException("locked")));
				await Assert.ThrowsAsync<IOException>(() => RepositoryTrash.MoveAsync(path, false, () => true, _ => { }));
				Assert.True(Directory.Exists(Path.Combine(path, ".git")));
				using var resumed = RepositoryUse.TryEnter(path);
				Assert.NotNull(resumed);
			}
			finally { TestRepoFactory.Cleanup(parent); }
		}
	}
}
