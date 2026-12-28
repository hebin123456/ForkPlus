using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using Avalonia;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus
{
	public class TabManager
	{
		private readonly ClosableTabControl _tabControl;

		private bool _tabRestoreInprogress;

		// v4.2.1：已关闭标签路径栈（"重开已关闭标签" Ctrl+Shift+T 的数据源）。
		// 仅记录可复开路径（普通仓库 / git mm 工作区，规范经 PathHelper.Normalize），
		// RepositoryManager 欢迎页不入栈；同路径重复关闭只保留最新一次；上限 20 丢最旧。
		private readonly List<string> _closedTabPaths = new List<string>();

		private const int MaxClosedTabPaths = 20;

		[Null]
		public ClosableTabItem ActiveTab => _tabControl.SelectedTab;

		[Null]
		public RepositoryUserControl ActiveRepositoryUserControl => ActiveTab?.RepositoryUserControl ?? ActiveTab?.GitMmUserControl?.ActiveRepositoryUserControl;

		[Null]
		public GitMmUserControl ActiveGitMmUserControl => ActiveTab?.GitMmUserControl;

		private ClosableTabItem _overviewTab;
		private string _overviewMmPath;

		internal void ShowWorkspaceOverview(bool worktrees = false)
		{
			var mm = ActiveGitMmUserControl;
			string active = ActiveRepositoryUserControl?.GitModule?.Path ?? mm?.SelectedRepositoryPath;
			if (_overviewTab == null)
				CreateOverviewTab(active, mm, worktrees);
			else if (ActiveTab != _overviewTab && _overviewTab.Content is WorkspaceOverviewControl overview &&
				overview.UpdateContext(active, mm?.OverviewEntries(), worktrees))
				_overviewMmPath = mm?.WorkspacePath;
			_tabControl.SelectTab(_overviewTab);
		}

		private void CreateOverviewTab(string active, GitMmUserControl mm, bool worktrees)
		{
			var tab = new ClosableTabItem();
			_overviewMmPath = mm?.WorkspacePath;
			tab.ActivateWorkspaceMode(new WorkspaceOverviewControl(OpenWorkspaceEntries, active, mm?.OverviewEntries(),
				worktrees, OpenOverviewEntry, InvalidateFetchedRepositories, tab.Close,
				ForkPlusSettings.Default.Workspaces.ActiveWorkspace, MainWindow.Instance?.JobQueue));
			_overviewTab = tab;
			_tabControl.AddTab(tab);
		}

		private void ForgetOverview()
		{
			(_overviewTab?.Content as WorkspaceOverviewControl)?.Detach();
			_overviewTab = null;
			_overviewMmPath = null;
		}

		internal WorkspaceEntry[] OpenWorkspaceEntries()
		{
			var entries = new List<WorkspaceEntry>();
			foreach (ClosableTabItem tab in _tabControl.Items)
			{
				var module = tab.RepositoryUserControl?.GitModule;
				string path = module?.Path ?? tab.GitMmUserControl?.SelectedRepositoryPath;
				if (!string.IsNullOrWhiteSpace(path))
					entries.Add(new WorkspaceEntry(path, module?.RepositoryName));
			}
			return entries.ToArray();
		}

		internal void InvalidateFetchedRepositories(HashSet<string> paths, IReadOnlyDictionary<string, WorkspaceStatus> refreshed)
		{
			foreach (ClosableTabItem tab in _tabControl.Items)
			{
				if (tab.GitMmUserControl != null)
					tab.GitMmUserControl.InvalidateFetchedRepositories(paths, refreshed);
				var control = tab.RepositoryUserControl;
				var module = control?.GitModule;
				if (module == null || (!paths.Contains(module.Path) && !paths.Contains(module.CommonGitDir)))
					continue;
				var domains = SubDomain.Revisions | SubDomain.References;
				if (!refreshed.TryGetValue(module.Path, out var status) ||
					status.Commit != control?.RepositoryData?.References.HeadSha?.ToString())
					domains |= SubDomain.Head | SubDomain.Worktrees | SubDomain.Status;
				if (tab == ActiveTab)
					control.InvalidateAndRefresh(domains);
				else
					control.Invalidate(domains);
			}
		}

		internal bool OpenOverviewEntry(string path, bool inGitMm)
		{
			if (inGitMm)
			{
				if (ActiveGitMmUserControl != null) return ActiveGitMmUserControl.SelectOverviewEntry(path);
				var owner = _overviewMmPath == null ? null : FindTab(_overviewMmPath);
				if (owner?.GitMmUserControl?.SelectOverviewEntry(path) == true)
				{
					_tabControl.SelectTab(owner);
					return true;
				}
				// The original Git MM tab may have been closed since the scan.
				return OpenRepository(path);
			}
			foreach (ClosableTabItem tab in _tabControl.Items)
			{
				string existing = tab.RepositoryUserControl?.GitModule?.Path ?? tab.GitMmUserControl?.SelectedRepositoryPath;
				if (existing != null && WorkspaceScanner.PathComparer.Equals(System.IO.Path.TrimEndingDirectorySeparator(existing), path))
				{
					_tabControl.SelectTab(tab);
					return true;
				}
			}
			return OpenRepository(path);
		}

		public RepositoryUserControl[] RepositoryUserControls
		{
			get
			{
				List<RepositoryUserControl> list = new List<RepositoryUserControl>(_tabControl.Items.Count);
				foreach (ClosableTabItem item in (IEnumerable)_tabControl.Items)
				{
					if (item.Mode == TabItemMode.Repository)
					{
						list.Add(item.RepositoryUserControl);
					}
				}
				return list.ToArray();
			}
		}

		[Null]
		public RepositoryManagerUserControl ActiveRepositoryManager
		{
			get
			{
				foreach (ClosableTabItem item in (IEnumerable)_tabControl.Items)
				{
					if (item.Mode == TabItemMode.RepositoryManager)
					{
						return item.RepositoryManagerUserControl;
					}
				}
				return null;
			}
		}

		public TabManager(ClosableTabControl tabControl)
		{
			_tabControl = tabControl;
			tabControl.AddButtonClicked = (EventHandler)Delegate.Combine(tabControl.AddButtonClicked, new EventHandler(TabControl_AddClicked));
			tabControl.TabItemRemoved = (EventHandler)Delegate.Combine(tabControl.TabItemRemoved, new EventHandler(TabControl_ItemRemoved));
			tabControl.TabItemClosed = (EventHandler<EventArgs<ClosableTabItem>>)Delegate.Combine(tabControl.TabItemClosed, new EventHandler<EventArgs<ClosableTabItem>>(TabControl_TabItemClosed));
			tabControl.SelectedTabItemChanged = (EventHandler<EventArgs<ClosableTabItem>>)Delegate.Combine(tabControl.SelectedTabItemChanged, new EventHandler<EventArgs<ClosableTabItem>>(TabControl_SelectedTabItemChanged));
		}

		public void SaveSession()
		{
			string activeRepository = null;
			List<string> list = new List<string>(_tabControl.Items.Count);
			foreach (ClosableTabItem item in (IEnumerable)_tabControl.Items)
			{
				GitModule gitModule = item.RepositoryUserControl?.GitModule;
				if (gitModule != null)
				{
					if (item == _tabControl.SelectedTab)
					{
						activeRepository = PathHelper.Normalize(gitModule.Path);
					}
					list.Add(PathHelper.Normalize(gitModule.Path));
				}
				else if (item.GitMmUserControl != null)
				{
					string path = PathHelper.Normalize(item.GitMmUserControl.WorkspacePath);
					if (item == _tabControl.SelectedTab)
					{
						activeRepository = path;
					}
					item.GitMmUserControl.Save();
					list.Add(path);
				}
			}
			var workspace = ForkPlusSettings.Default.Workspaces.ActiveWorkspace;
			workspace.OverviewOpen = _overviewTab != null && _tabControl.Items.Contains(_overviewTab);
			workspace.OverviewSelected = workspace.OverviewOpen && _tabControl.SelectedTab == _overviewTab;
			if (workspace.OverviewSelected && workspace.ActiveRepository != null && list.Contains(workspace.ActiveRepository))
				activeRepository = workspace.ActiveRepository;
			workspace.Repositories = list.ToArray();
			workspace.ActiveRepository = activeRepository;
		}

		public void RestoreSession()
		{
			_tabRestoreInprogress = true;
			ForgetOverview();
			_tabControl.Items.Clear();
			Workspace activeWorkspace = ForkPlusSettings.Default.Workspaces.ActiveWorkspace;
			Log.Info($"Restore workspance '{activeWorkspace.Name}' with {activeWorkspace.Repositories.Length} tabs");
			ClosableTabItem closableTabItem = null;
			string[] repositories = activeWorkspace.Repositories;
			foreach (string text in repositories)
			{
				ClosableTabItem closableTabItem2 = null;
				if (GitMmUserControl.IsGitMmWorkspace(text))
				{
					closableTabItem2 = new ClosableTabItem();
					closableTabItem2.ActivateGitMmMode(text);
					_tabControl.AddTab(closableTabItem2);
				}
				else
				{
					GitCommandResult<GitModule> gitCommandResult = new OpenGitRepositoryGitCommand().Execute(text);
					if (gitCommandResult.Succeeded)
					{
						closableTabItem2 = new ClosableTabItem();
						closableTabItem2.ActivateRepositoryViewMode(gitCommandResult.Result);
						_tabControl.AddTab(closableTabItem2);
					}
				}
				if (closableTabItem2 != null && text == activeWorkspace.ActiveRepository)
				{
					closableTabItem = closableTabItem2;
				}
			}
			if (activeWorkspace.OverviewOpen)
			{
				CreateOverviewTab(closableTabItem?.RepositoryUserControl?.GitModule?.Path, null, false);
				if (activeWorkspace.OverviewSelected) closableTabItem = _overviewTab;
			}
			RefreshTabTitles();
			closableTabItem = closableTabItem ?? _tabControl.Items.FirstItem<ClosableTabItem>();
			if (closableTabItem != null)
			{
				_tabControl.SelectTab(closableTabItem);
				NotificationCenter.Current.RaiseActiveTabChanged(this, closableTabItem);
			}
			_tabRestoreInprogress = false;
			if (_tabControl.Items.Count == 0)
			{
				ClosableTabItem closableTabItem3 = new ClosableTabItem();
				closableTabItem3.ActivateRepositoryManagerMode();
				_tabControl.AddTab(closableTabItem3);
				_tabControl.SelectTab(closableTabItem3);
			}
			_tabControl.SelectedTab?.Refresh();
		}

		public void RefreshTabTitles()
		{
			foreach (ClosableTabItem item in (IEnumerable)_tabControl.Items)
			{
				item.RefreshTitle();
			}
		}

		public bool OpenRepository(string path, GitModule nextTo = null) =>
			TryOpenRepository(path, out _, nextTo);

		internal bool TryOpenRepository(string path, out GitCommandError error, GitModule nextTo = null)
		{
			error = null;
			if (GitMmUserControl.IsGitMmWorkspace(path))
			{
				ClosableTabItem gitMmTab = FindTab(path) ?? CreateNewGitMmTab(path);
				_tabControl.SelectTab(gitMmTab);
				RepositoryManager.Instance.AddOrUpdateLastOpened(path);
				RepositoryManager.Instance.Save();
				NotificationCenter.Current.RaiseRepositoryManagerRepositoriesUpdated(this);
				ClosableTabItem repositoryManagerTabItem = FindRepositoryManagerTabItem();
				if (repositoryManagerTabItem != null)
				{
					_tabControl.RemoveTab(repositoryManagerTabItem);
				}
				RefreshTabTitles();
				return true;
			}
			GitCommandResult<GitModule> gitCommandResult = new OpenGitRepositoryGitCommand().Execute(path);
			if (!gitCommandResult.Succeeded)
			{
				error = gitCommandResult.Error;
				return false;
			}
			GitModule result = gitCommandResult.Result;
			ClosableTabItem itemToSelect = FindTab(result) ?? CreateNewTab(TabItemMode.Repository, result, nextTo);
			_tabControl.SelectTab(itemToSelect);
			ClosableTabItem closableTabItem = FindRepositoryManagerTabItem();
			if (closableTabItem != null)
			{
				_tabControl.RemoveTab(closableTabItem);
			}
			if (result.Type != ModuleType.Submodule && result.Type != ModuleType.Worktree)
			{
				RepositoryManager.Instance.AddOrUpdateLastOpened(result);
			}
			RefreshTabTitles();
			return true;
		}

		/// <summary>
		/// 查找指定子仓路径所属的 git mm 工作区：先在已打开的 git mm 页签中查找
		/// （ContainsSubrepoPath），未命中再向上查找 .repo/.mm 工作区根
		/// （即便 git mm 页签尚未打开也能识别）。用于在子仓页签右键菜单提供
		/// “打开 git mm 仓”快捷入口。返回所属工作区路径；未找到返回 null。
		/// </summary>
		[Null]
		public string FindGitMmWorkspacePathForSubrepo(string subrepoPath)
		{
			if (string.IsNullOrWhiteSpace(subrepoPath))
			{
				return null;
			}
			foreach (ClosableTabItem item in (IEnumerable)_tabControl.Items)
			{
				GitMmUserControl gitMmUserControl = item.GitMmUserControl;
				if (gitMmUserControl != null && gitMmUserControl.ContainsSubrepoPath(subrepoPath))
				{
					return gitMmUserControl.WorkspacePath;
				}
			}
			// 未在已打开的 git mm 页签中找到时，向上查找 .repo/.mm 工作区根
			return GitMmUserControl.FindAncestorGitMmWorkspace(subrepoPath);
		}

		public void OpenRepositories(string[] repositoryPaths)
		{
			ClosableTabItem closableTabItem = null;
			foreach (string path in repositoryPaths)
			{
				if (GitMmUserControl.IsGitMmWorkspace(path))
				{
					closableTabItem = FindTab(path) ?? CreateNewGitMmTab(path);
					RepositoryManager.Instance.AddOrUpdateLastOpened(path);
				}
				else
				{
					GitCommandResult<GitModule> gitCommandResult = new OpenGitRepositoryGitCommand().Execute(path);
					if (gitCommandResult.Succeeded)
					{
						GitModule result = gitCommandResult.Result;
						closableTabItem = FindTab(result) ?? CreateNewTab(TabItemMode.Repository, result);
						if (result.Type != ModuleType.Submodule && result.Type != ModuleType.Worktree)
							RepositoryManager.Instance.AddOrUpdateLastOpened(result);
					}
				}
			}
			RepositoryManager.Instance.Save();
			NotificationCenter.Current.RaiseRepositoryManagerRepositoriesUpdated(this);
			if (closableTabItem != null)
			{
				ClosableTabItem closableTabItem2 = FindRepositoryManagerTabItem();
				if (closableTabItem2 != null)
				{
					_tabControl.RemoveTab(closableTabItem2);
				}
				closableTabItem.IsSelected = true;
			}
			RefreshTabTitles();
		}

		public void SelectPreviousTab()
		{
			_tabControl.SelectPreviousTab();
		}

		public void SelectNextTab()
		{
			_tabControl.SelectNextTab();
		}

		internal Func<bool> PrepareForTrash(string root)
		{
			var queues = new List<JobQueue>();
			foreach (ClosableTabItem tab in _tabControl.Items)
			{
				if (tab.RepositoryUserControl is { } control && RepositoryUse.Contains(root, control.GitModule.Path))
				{
					control.StopBackgroundReads();
					queues.Add(control.JobQueue);
				}
				tab.GitMmUserControl?.PrepareForTrash(root, queues);
			}
			return () => queues.All(queue => queue.IsIdle);
		}

		internal void ForgetTrashedFolder(string root)
		{
			bool Removed(string path) => RepositoryUse.Contains(root, path);
			foreach (var tab in _tabControl.Items.OfType<ClosableTabItem>().ToArray())
			{
				if (Removed(GetReopenablePath(tab)) || (tab == _overviewTab && Removed(_overviewMmPath)))
					tab.Close();
				else tab.GitMmUserControl?.RescanAfterTrash(root);
			}
			_closedTabPaths.RemoveAll(Removed);
			SaveSession();
			foreach (var workspace in ForkPlusSettings.Default.Workspaces.All)
				workspace.RemoveRepositories(Removed);
			var manager = RepositoryManager.Instance;
			manager.DeleteRepositories(manager.Repositories.Select(r => r.Path).Where(Removed).ToArray(), addToIgnore: false);
			manager.Save();
			ForkPlusSettings.Default.Save();
			NotificationCenter.Current.RaiseRepositoryManagerRepositoriesUpdated(this);
		}

		public void CloseActiveTab()
		{
			_tabControl.SelectedTab?.Close();
		}

		public void CloseTab(string path)
		{
			FindTab(path)?.Close();
		}

		public void NewTab()
		{
			ClosableTabItem closableTabItem = FindRepositoryManagerTabItem();
			if (closableTabItem != null)
			{
				_tabControl.SelectTab(closableTabItem);
				return;
			}
			_tabControl.SelectTab(CreateNewTab(TabItemMode.RepositoryManager, null));
			RefreshTabTitles();
		}

		private void TabControl_SelectedTabItemChanged(object sender, EventArgs<ClosableTabItem> e)
		{
			if (!_tabRestoreInprogress)
			{
				ClosableTabItem value = e.Value;
				if (value != null)
				{
					NotificationCenter.Current.RaiseActiveTabChanged(this, value);
					SaveSession();
					ForkPlusSettings.Default.Save();
					// Migration note：WPF Dispatcher.BeginInvoke(priority, action) → Avalonia Dispatcher.Post(action, priority)（参数顺序相反）。
					Application.Current?.Dispatcher.Post(new Action(delegate
					{
						if (_tabControl.SelectedTab == value)
						{
							value.Refresh();
						}
					}), DispatcherPriority.Background);
				}
			}
		}

		private void TabControl_AddClicked(object sender, EventArgs e)
		{
			NewTab();
		}

		[Null]
		private ClosableTabItem FindRepositoryManagerTabItem()
		{
			foreach (ClosableTabItem item in (IEnumerable)_tabControl.Items)
			{
				if (item.Mode == TabItemMode.RepositoryManager)
				{
					return item;
				}
			}
			return null;
		}

		private void TabControl_ItemRemoved(object sender, EventArgs e)
		{
			RefreshTabTitles();
			SaveSession();
			ForkPlusSettings.Default.Save();
		}

		/// <summary>重开最近关闭的仓库标签（Ctrl+Shift+T）。栈空时静默返回；
		/// 路径已失效（目录被删等导致打开失败）时跳过并继续弹更早的。</summary>
		public void ReopenClosedTab()
		{
			while (_closedTabPaths.Count > 0)
			{
				string path = _closedTabPaths[_closedTabPaths.Count - 1];
				_closedTabPaths.RemoveAt(_closedTabPaths.Count - 1);
				if (OpenRepository(path))
				{
					return;
				}
			}
		}

		private void TabControl_TabItemClosed(object sender, EventArgs<ClosableTabItem> e)
		{
			if (e.Value == _overviewTab) ForgetOverview();
			string path = GetReopenablePath(e.Value);
			if (path == null)
			{
				return;
			}
			_closedTabPaths.RemoveAll(delegate(string existing)
			{
				return string.Compare(existing, path, StringComparison.OrdinalIgnoreCase) == 0;
			});
			_closedTabPaths.Add(path);
			while (_closedTabPaths.Count > MaxClosedTabPaths)
			{
				_closedTabPaths.RemoveAt(0);
			}
		}

		[Null]
		private static string GetReopenablePath(ClosableTabItem item)
		{
			if (item == null)
			{
				return null;
			}
			if (item.Mode == TabItemMode.Repository)
			{
				string path = item.RepositoryUserControl?.GitModule?.Path;
				return string.IsNullOrWhiteSpace(path) ? null : PathHelper.Normalize(path);
			}
			if (item.Mode == TabItemMode.GitMm)
			{
				string path = item.GitMmUserControl?.WorkspacePath;
				return string.IsNullOrWhiteSpace(path) ? null : PathHelper.Normalize(path);
			}
			return null;
		}

		private ClosableTabItem CreateNewTab(TabItemMode tabItemMode, GitModule gitModule, [Null] GitModule nextTo = null)
		{
			ClosableTabItem closableTabItem = new ClosableTabItem();
			if (tabItemMode == TabItemMode.Repository)
			{
				closableTabItem.ActivateRepositoryViewMode(gitModule);
			}
			else
			{
				closableTabItem.ActivateRepositoryManagerMode();
			}
			if (nextTo != null)
			{
				for (int i = 0; i < _tabControl.Items.Count; i++)
				{
					if ((_tabControl.Items[i] as ClosableTabItem)?.RepositoryUserControl?.GitModule == nextTo)
					{
						_tabControl.InsertAt(closableTabItem, i + 1);
						return closableTabItem;
					}
				}
			}
			_tabControl.AddTab(closableTabItem);
			return closableTabItem;
		}

		private ClosableTabItem CreateNewGitMmTab(string path)
		{
			ClosableTabItem closableTabItem = new ClosableTabItem();
			closableTabItem.ActivateGitMmMode(path);
			_tabControl.AddTab(closableTabItem);
			return closableTabItem;
		}

		[Null]
		private ClosableTabItem FindTab(GitModule gitModule)
		{
			return FindTab(gitModule.Path);
		}

		[Null]
		private ClosableTabItem FindTab(string path)
		{
			foreach (ClosableTabItem item in (IEnumerable)_tabControl.Items)
			{
				GitModule gitModule = item.RepositoryUserControl?.GitModule;
				if (gitModule != null && string.Compare(gitModule.Path, path, ignoreCase: true) == 0)
				{
					return item;
				}
				GitMmUserControl gitMmUserControl = item.GitMmUserControl;
				if (gitMmUserControl != null && string.Compare(gitMmUserControl.WorkspacePath, path, ignoreCase: true) == 0)
				{
					return item;
				}
			}
			return null;
		}
	}
}
