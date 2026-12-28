// E2E 模块1（2026-09-05）：启动与仓库管理。
// 覆盖：WelcomeWindow 表单、RepositoryManagerUserControl（分组/选中/空态回退）、ClosableTabControl 增删选。
// 截图 → docs/evidence/e2e/01-welcome/。
using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class E2e01WelcomeAndRepoManagerTests
	{
		// ============================ WelcomeWindow ============================

		[Fact]
		public void WelcomeWindow_FormAndRender()
		{
			HeadlessAppBootstrap.EnsureStarted();
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new ForkPlus.UI.Dialogs.WelcomeWindow();
				window.Show();
				Dispatcher.UIThread.RunJobs();
				ScreenshotHelper.Snap(window, "01-welcome-initial", "01-welcome");

				// 填写示例信息，不提交表单
				var userName = UiClick.Find<ForkPlus.UI.Controls.PlaceholderTextBox>(window, "UserNameTextBox");
				var email = UiClick.Find<ForkPlus.UI.Controls.PlaceholderTextBox>(window, "EmailNameTextBox");
				var cloneDir = UiClick.Find<ForkPlus.UI.Controls.PlaceholderTextBox>(window, "DefaultCloneDirectoryTextBox");
				userName.Text = "Test User";
				email.Text = "test@example.com";
				cloneDir.Text = "/tmp/e2e-clone-dir";
				Dispatcher.UIThread.RunJobs();
				ScreenshotHelper.Snap(window, "02-welcome-filled", "01-welcome");

				// 状态断言
				Assert.Equal("Test User", userName.Text);
				Assert.Equal("test@example.com", email.Text);
				window.Close();
			});
		}

		[Fact]
		public void WelcomeWindow_PreservesEditsAndAllowsRetryWithoutSavingAnInvalidFolder()
		{
			string folder = Directory.CreateTempSubdirectory("forkplus-setup-").FullName;
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var read = new TaskCompletionSource<GitCommandResult<UserIdentity>>();
					var writes = new System.Collections.Concurrent.ConcurrentQueue<UserIdentity>();
					var manager = RepositoryManager.Instance;
					var dirs = manager.SourceDirs;
					var repositories = manager.Repositories;
					var window = new WelcomeWindow(() => read.Task, identity =>
					{
						writes.Enqueue(identity);
						return GitCommandResult.Failure(new GitCommandError.GenericError("read only"));
					});
					try
					{
						window.Show();
						Dispatcher.UIThread.RunJobs();
						var submit = window.GetVisualDescendants().OfType<ForkPlusDialogFooter>().Single().SubmitButton;
						window.DefaultCloneDirectoryTextBox.Text = null;
						Dispatcher.UIThread.RunJobs();
						Assert.False(submit.IsEnabled);
						window.DefaultCloneDirectoryTextBox.Text = folder;
						window.UserNameTextBox.Text = "  Local Author  ";
						read.SetResult(GitCommandResult<UserIdentity>.Success(new UserIdentity("Old Name", "old@example.org")));
						Dispatcher.UIThread.RunJobs();
						Assert.Equal("  Local Author  ", window.UserNameTextBox.Text);
						Assert.True(string.IsNullOrEmpty(window.EmailNameTextBox.Text));
						Assert.True(window.SetupWarning.IsVisible);
						Assert.False(submit.IsEnabled);
						window.UserNameTextBox.Text = null;
						Dispatcher.UIThread.RunJobs();
						Assert.True(submit.IsEnabled);
						window.UserNameTextBox.Text = "Local Author";
						window.EmailNameTextBox.Text = "author@example.org";
						window.DefaultCloneDirectoryTextBox.Text = Path.Combine(folder, "missing");
						Dispatcher.UIThread.RunJobs();
						UiClick.Click(submit);
						Assert.True(UiClick.WaitFor(() => !window.IsOperationInProgress && window.SetupWarning.IsVisible));
						Assert.Empty(writes);
						window.DefaultCloneDirectoryTextBox.Text = folder;
						Dispatcher.UIThread.RunJobs();
						Assert.False(window.SetupWarning.IsVisible);
						for (int attempt = 1; attempt <= 2; attempt++)
						{
							UiClick.Click(submit);
							Assert.True(UiClick.WaitFor(() => !window.IsOperationInProgress && window.SetupWarning.IsVisible));
							Assert.True(window.IsVisible && window.SetupFields.IsEnabled && submit.IsEnabled);
							Assert.Equal(attempt, writes.Count);
							Assert.Equal("Local Author", writes.Last().Name);
							Assert.Equal("author@example.org", window.EmailNameTextBox.Text);
							Assert.Same(dirs, manager.SourceDirs);
							Assert.Same(repositories, manager.Repositories);
						}
						E2e24AiTests.CheckInDarkTheme(window, "welcome-retry", () => Assert.True(window.SetupWarning.IsVisible));
					}
					finally { window.Close(); }
				});
			}
			finally { Directory.Delete(folder); }
		}

		// ============================ RepositoryManagerUserControl ============================

		[Fact]
		public void RepositoryManager_ListsSelectsAndEmptyFallback()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string repoA = TestRepoFactory.CreateBasic();
			string repoB = TestRepoFactory.CreateBranches();
			try
			{
			var instance = RepositoryManager.Instance;
			// 快照全局状态，测试后还原
			var prevRepos = instance.Repositories;
			var prevDirs = instance.SourceDirs;
			// 隔离真实设置的 git-mm 工作区：RepositoryManagerUserControl.Refresh 每次都会把
			// ForkPlusSettings.Default.GitMm.Workspaces 里仍在磁盘上的工作区导回仓库列表
			//（ImportKnownGitMmWorkspaces），RemoveAll 后一刷新就回来——用户机器上真实
			// settings.json 累积了 16 个 git-mm 工作区（2026-10 实证），空态回退断言因此
			// 确定性失败。换成默认空实例（仅内存，不 Save 不落盘），finally 还原。
			var prevGitMm = ForkPlus.Settings.ForkPlusSettings.Default.GitMm;
			ForkPlus.Settings.ForkPlusSettings.Default.GitMm = ForkPlus.Settings.ForkPlusSettings.GitMmSettings.CreateDefault();

			HeadlessAppBootstrap.Run(delegate
			{
					instance.RemoveAll();
					instance.SetSourceDirs(new string[0]);
					instance.AddRepositories(new[] { repoA, repoB });
					instance.AddOrUpdateLastOpened(repoA); // repoA 进 Recent

					// ===== 1) 有仓库：列表展示 + 分组 =====
					var control = new RepositoryManagerUserControl();
					var window = new ForkPlus.UI.CustomWindow { Width = 1920, Height = 1080, Content = control };
					window.Show();
					Dispatcher.UIThread.RunJobs();
					int before = ScreenshotHelper.Snap(window, "03-repomanager-with-repos", "01-welcome");

					// 树可见、空态隐藏；Recent + Repositories 分组都渲染出来（本地化：最近/仓库）
					var tree = UiClick.Find<MultiselectionTreeView>(control, "RepositoriesTreeView");
					Assert.True(tree.IsVisible, "有仓库时树应可见");
					Assert.False(UiClick.Find<Grid>(control, "FallbackView").IsVisible, "有仓库时空态视图应隐藏");
					string treeText = TreeText(control);
					Assert.True(treeText.Contains("Recent") || treeText.Contains("最近"), "应包含 Recent 分组，实际: " + treeText);
					Assert.True(treeText.Contains("Repositories") || treeText.Contains("仓库"), "应包含 Repositories 分组，实际: " + treeText);
					Assert.Contains("fpe2e_basic", treeText); // repoA 在 Recent 分组里

					// ===== 2) 点击选中仓库（真点击：压在 TreeViewControlItem 上） =====
					var containers = UiClick.FindAll<TreeViewControlItem>(tree)
						.Where(c => c.Node is RepositoryManagerRepositoryItem)
						.ToList();
					Assert.True(containers.Count >= 1, "应渲染至少 1 个仓库条目（虚拟化可能未全部实现化），实际 " + containers.Count);
					var target = containers.First(c => PathNorm(((RepositoryManagerRepositoryItem)c.Node).Path) == PathNorm(repoA));
					UiClick.Press(target, window, new Avalonia.Point(60, 10));
					Dispatcher.UIThread.RunJobs();
					Assert.NotNull(control.SelectedRepository);
					Assert.Equal(PathNorm(repoA), PathNorm(control.SelectedRepository.Path));
					int after = ScreenshotHelper.Snap(window, "04-repomanager-selected", "01-welcome");
					Assert.True(after > 0, "选中后截图仍应有内容");

					// ===== 3) 清空仓库 → 空态回退视图 =====
					instance.RemoveAll();
					control.Refresh(restoreSelection: false);
					Dispatcher.UIThread.RunJobs();
					ScreenshotHelper.Snap(window, "05-repomanager-empty-fallback", "01-welcome");
					Assert.True(UiClick.Find<Grid>(control, "FallbackView").IsVisible, "无仓库时空态视图应可见");
					Assert.False(tree.IsVisible, "无仓库时树应隐藏");
					window.Close();
				});
			try
			{
				// 还原全局仓库状态（避免污染同进程其他测试）
				instance.RemoveAll();
				instance.AddRepositories(prevRepos.Select(r => r.Path).ToArray());
				instance.SetSourceDirs(prevDirs);
				ForkPlus.Settings.ForkPlusSettings.Default.GitMm = prevGitMm;
			}
			catch
			{
			}
			}
			finally
			{
				TestRepoFactory.Cleanup(repoA);
				TestRepoFactory.Cleanup(repoB);
			}
		}

		// ============================ ClosableTabControl ============================

		[Fact]
		public void ClosableTabControl_AddSelectRemove()
		{
			HeadlessAppBootstrap.EnsureStarted();
			HeadlessAppBootstrap.Run(delegate
			{
				var tabs = new ClosableTabControl();
				var window = new ForkPlus.UI.CustomWindow { Width = 1920, Height = 1080, Content = tabs };
				window.Show();
				Dispatcher.UIThread.RunJobs();

				var tab1 = new ClosableTabItem { Content = new TextBlock { Text = "Tab One" } };
				var tab2 = new ClosableTabItem { Content = new TextBlock { Text = "Tab Two" } };
				var tab3 = new ClosableTabItem { Content = new TextBlock { Text = "Tab Three" } };
				tabs.AddTab(tab1);
				tabs.AddTab(tab2);
				tabs.AddTab(tab3);
				Dispatcher.UIThread.RunJobs();
				Assert.Equal(3, tabs.ItemCount);
				ScreenshotHelper.Snap(window, "06-tabs-three", "01-welcome");

				// 选中第三个
				tabs.SelectTab(tab3);
				Dispatcher.UIThread.RunJobs();
				Assert.Same(tab3, tabs.SelectedTab);
				ScreenshotHelper.Snap(window, "07-tabs-third-selected", "01-welcome");

				// 移除当前 tab：选中应移交给相邻 tab
				int removed = 0;
				tabs.TabItemRemoved += delegate { removed++; };
				tabs.RemoveTab(tab3);
				Dispatcher.UIThread.RunJobs();
				Assert.Equal(1, removed);
				Assert.Equal(2, tabs.ItemCount);
				Assert.NotSame(tab3, tabs.SelectedTab);
				ScreenshotHelper.Snap(window, "08-tabs-after-remove", "01-welcome");

				// 上一个/下一个切换
				tabs.SelectNextTab();
				Dispatcher.UIThread.RunJobs();
				var afterNext = tabs.SelectedTab;
				Assert.NotNull(afterNext);
				tabs.SelectPreviousTab();
				Dispatcher.UIThread.RunJobs();
				Assert.NotSame(afterNext, tabs.SelectedTab);
				window.Close();
			});
		}

		// ============================ 工具 ============================

		/// <summary>v4.2.1：重开已关闭标签（Ctrl+Shift+T）——关仓库 tab 后路径入栈，
		/// ReopenClosedTab 走生产入口 OpenRepository 复开并选中；栈空后再调用为无操作。</summary>
		[Fact]
		public void TabManager_ReopenClosedTab()
		{
			string repo = TestRepoFactory.CreateBasic();
			try
			{
				HeadlessAppBootstrap.Run(delegate
				{
					RepositoryUserControl repoControl = E2eMainWindowHarness.OpenRepository(repo, out var window);
					try
					{
					// 关闭仓库标签（生产入口：仓库 tab 即当前选中）→ 路径进入已关闭栈
					// 断言只相对测试仓库计数：工作区可能恢复出用户真实仓库 tab（共享机器环境），
					// 不能假设"无任何仓库 tab"。
					string myRepo = PathNorm(repo);
					Func<int> countMine = delegate
					{
						return window.TabManager.RepositoryUserControls.Count(delegate (RepositoryUserControl r)
						{
							return PathNorm(r.GitModule.Path) == myRepo;
						});
					};
					Assert.Equal(1, countMine());

					// 关闭当前选中的仓库标签（即刚打开的测试仓库）→ 路径进入已关闭栈
					window.TabManager.CloseActiveTab();
					Dispatcher.UIThread.RunJobs();
					E2eMainWindowHarness.WaitForRepositoryJobs(repoControl);
					Assert.Equal(0, countMine());

					// 重开最近关闭的标签：应复开同一仓库并选中
					window.TabManager.ReopenClosedTab();
					Dispatcher.UIThread.RunJobs();
					RepositoryUserControl reopened = window.TabManager.ActiveRepositoryUserControl;
					Assert.NotNull(reopened);
					Assert.Equal(myRepo, PathNorm(reopened.GitModule.Path));
					E2eMainWindowHarness.WaitForRepositoryJobs(reopened);

					// 栈已弹空：再次调用应静默无操作（不重复开 tab）
					window.TabManager.ReopenClosedTab();
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(1, countMine());
					}
					finally
					{
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		private static string TreeText(Avalonia.Visual root)
		{
			var sb = new System.Text.StringBuilder();
			foreach (TextBlock tb in root.GetVisualDescendants().OfType<TextBlock>())
			{
				sb.Append(tb.Text).Append('\n');
			}
			return sb.ToString();
		}

		private static string PathNorm(string p)
		{
			return p.Replace('\\', '/').TrimEnd('/');
		}
	}
}
