using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Accounts;
using ForkPlus.UI.Helpers;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class GitMmUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private const int SubrepoScanDepth = 4;

		private const double SubrepoTabMinWidth = 140.0;

		private static readonly TimeSpan RuntimeStateCacheTtl = TimeSpan.FromSeconds(60.0);

		private readonly DelayedAction<object> _saveSettingsAction;

		private readonly DelayedAction<object> _updateTabWidthsAction;

		private readonly JobQueue _jobQueue = new JobQueue();

		private readonly GitMmWorkspaceItem _workspace;

		private HashSet<string> _submoduleSubrepoPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private bool _restoringSettings;

		private bool _isBusy;

	/// <summary>v3.11.0：状态文本后备字段（原 StatusTextBlock 已移除，文本由主 StatusUserControl 显示）。</summary>
	private string _statusText = "";

	/// <summary>v3.11.0：覆盖层高度记忆值（替代原 _expandedCommandOutputHeight）。</summary>
	private double _outputOverlayHeight = 200.0;

	/// <summary>v3.11.0：命令结束后是否自动隐藏覆盖层（替代原 CommandOutputCollapsed 语义）。</summary>
	private bool _autoHideOutputAfterCommand;

	// ===== Bug 修复（2026-09-03，"git mm 弹窗失焦不消失、堆积后崩溃"）：
	// WPF 原版三个弹窗均为 StaysOpen=False 的 Popup（OutputPopup/历史 ContextMenu/
	// 子仓筛选 Popup），点击外部或窗口失活即关闭；迁移版输出弹窗改为树内 Border 覆盖层
	// （无任何 dismiss 路径）、子仓筛选 Popup 无失活关闭，反复打开还会叠加（每个
	// SubrepoFilterButton_Click 往 RootGrid 挂一个新 Popup，关闭依赖 Closed 事件，
	// 失活场景永不触发 → 堆积泄漏，用户报告"弹出来多了软件还会崩溃"）。=====

	/// <summary>输出覆盖层失焦自动关闭：宿主窗口引用（关闭时解绑）。</summary>
	private Window _outputOverlayOwnerWindow;

	/// <summary>输出覆盖层失焦自动关闭：窗口失活处理器。</summary>
	private EventHandler _outputOverlayDeactivatedHandler;

	/// <summary>输出覆盖层失焦自动关闭：窗口级按压处理器（点外关闭）。</summary>
	private EventHandler<PointerPressedEventArgs> _outputOverlayPointerPressedHandler;

	/// <summary>上一个已打开的命令历史菜单——重复打开前先关闭（防 ContextMenu 堆叠）。</summary>
	private ContextMenu _lastHistoryMenu;

	/// <summary>上一个已打开的子仓筛选 Popup——重开前先关闭 + 失活即关（防堆积泄漏）。</summary>
	private Popup _lastSubrepoFilterPopup;

	/// <summary>上一个子仓筛选 Popup 的关闭时刻（UTC）。
	/// WPF 原版 StaysOpen=false 的 Popup 捕获鼠标，点击按钮本身关闭弹窗时该次点击
	/// 被吞掉（按钮 toggle 语义：开→只关）；Avalonia light dismiss 后 Click 仍触发，
	/// 需借此时间戳识别"刚被本次按压关闭"以免立即重开（关了又开的抖动）。</summary>
	private DateTime? _subrepoFilterClosedAtUtc;

		private Point _tabDragStartPoint;

	[Null]
	private TabItem _subrepoTabDragItem;

	// 修复（2026-09-10，坑1"首次拖拽不生效"）：子仓 tab 由 RebuildSubrepoTabs 动态重建（状态刷新/
	// 过滤/选中变化等 10 处调用点），新实例在 DragDropLauncher 的 ConditionalWeakTable 里都是
	// "首次"——按下记录器未注册，拖动手势被吞，直到同一实例的第二次手势。重建频繁导致
	// "子仓拖动排序完全是坏的"。改为直接存本手势的 PointerPressedEventArgs，一次手势即可发起。
	[Null]
	private global::Avalonia.Input.PointerPressedEventArgs _subrepoTabLastPressArgs;

		[Null]
		private HashSet<string> _visibleSubrepoPaths;

		private bool _hasPersistedVisibleSubrepoFilter;

		private HashSet<string> _knownSubrepoPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private readonly Dictionary<string, Button> _summaryButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);

		private bool _filterNonDefaultBranchOnly;

		private bool _filterFailedOnly;

		[Null]
		private string _activeSummaryFilterMode;

		private int _runtimeStateRequestId;

		[Null]
		private Job _activeJob;

		[Null]
		private Job _activeStatusRefreshJob;

		public JobQueue JobQueue => _jobQueue;

		public string WorkspacePath => _workspace.Path;

		public string WorkspaceTitle => "git mm: " + (RepositoryManager.Instance.FindRepositoryName(_workspace.Path) ?? _workspace.Name);

		[Null]
		public RepositoryUserControl ActiveRepositoryUserControl => _workspace.SelectedSubrepo?.RepositoryControl as RepositoryUserControl;

		[Null]
	public string SelectedSubrepoTitle => _workspace.SelectedSubrepo?.DisplayName;

	/// <summary>v3.11.0：git mm 状态栏融入主 StatusUserControl 后，暴露 busy 状态供外部读取。</summary>
	public bool IsGitMmBusy => _isBusy;

	/// <summary>v3.11.0：暴露当前状态文本（替代原 StatusTextBlock.Text）。</summary>
	public string GitMmStatusText => _statusText;

	/// <summary>v3.11.0：暴露当前活动 Job 供主状态栏 Cancel 按钮使用。</summary>
	[Null]
	public Job GitMmActiveJob => _activeJob;

	/// <summary>v3.11.0：是否有可显示的上传链接。</summary>
	public bool HasUploadLinks => _latestUploadLinks != null && _latestUploadLinks.Length > 0;

	/// <summary>v3.11.0：输出覆盖层是否可见（本轮25：Popup → 树内 Border 覆盖层）。</summary>
	public bool IsOutputOverlayVisible => OutputOverlayBorder.IsVisible;

	/// <summary>v3.11.0：切换输出覆盖层显隐（供主 StatusUserControl 调用）。</summary>
	public void ToggleOutputOverlay()
	{
		SetOutputOverlayVisible(!IsOutputOverlayVisible, save: true);
	}

	/// <summary>v3.11.0：取消当前 git mm 命令（供主 StatusUserControl Cancel 调用）。</summary>
	public void CancelGitMmActiveJob()
	{
		_preflight?.Cancel();
		_activeJob?.Monitor.Cancel();
		SetStatus(Translate("Canceling..."));
	}

	/// <summary>v3.11.0：显示命令历史菜单（供主 StatusUserControl History 按钮调用）。</summary>
	public void ShowGitMmCommandHistory(global::Avalonia.Input.InputElement placementTarget)
	{
		// Bug 修复（2026-09-03，"历史命令弹窗失焦不消失、弹多了崩溃"）：
		// 每次调用都 new 一个 ContextMenu，若上一个仍处于打开状态（失活场景自动关闭
		// 挂钩未生效/未及时生效时），新旧菜单同时悬浮 → 反复点击不断堆积（每个菜单
		// 一个平台 Popup 窗口，用户报告"弹出来多了软件还会崩溃"）。重开前先关上一个。
		if (_lastHistoryMenu != null && _lastHistoryMenu.IsOpen)
		{
			_lastHistoryMenu.Close();
		}
		ContextMenu contextMenu = new ContextMenu
		{
			Placement = global::Avalonia.Controls.PlacementMode.Bottom,
			VerticalOffset = 5,
			MinWidth = 226,
			MaxWidth = 480
		};
		string[] history = ForkPlusSettings.Default.GitMm.CommandHistory ?? new string[0];
		if (history.Length == 0)
		{
			MenuItem emptyItem = new MenuItem
			{
				Header = Translate("No command history"),
				IsEnabled = false
			};
			contextMenu.Items.Add(emptyItem);
		}
		foreach (string command in history)
		{
			string display = global::ForkPlus.UI.Dialogs.CommandPreviewRedaction.ForDisplay(command);
			MenuItem item = new MenuItem
			{
				Header = new global::Avalonia.Controls.TextBlock
				{
					Text = display, FontSize = 13,
					TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis,
					MaxWidth = 403,
					VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center
				},
				MinHeight = 32
			};
			global::Avalonia.Automation.AutomationProperties.SetName(item, display);
			global::Avalonia.Controls.ToolTip.SetTip(item, display);
			item.Click += delegate
			{
				string[] args = GitMmCommandPreviewHelper.ParseHistory(command);
				if (args.Length > 0)
				{
					RunGitMm(args, requireReview: true);
				}
			};
			contextMenu.Items.Add(item);
		}
		// Migration note：WPF ContextMenu.PlacementTarget 接受任意 DependencyObject，
		// Avalonia 的 PlacementTarget 要求 Control，这里显式下转。
		contextMenu.PlacementTarget = placementTarget as global::Avalonia.Controls.Control;
		global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AttachAutoDismiss(contextMenu, contextMenu.PlacementTarget);
		_lastHistoryMenu = contextMenu;
		contextMenu.Closed += delegate
		{
			if (ReferenceEquals(_lastHistoryMenu, contextMenu))
			{
				_lastHistoryMenu = null;
			}
		};
		// Bug 修复（2026-09-03 同轮，headless 实证）：Avalonia ContextMenu 无参 Open() 必抛
		// ArgumentNullException("control")——WPF 的 Show() 无参语义在 Avalonia 无对应（打开
		// 菜单需要"宿主控件"定位 TopLevel/弹层）。真机上该异常被全局 UnhandledException
		// 吞掉 → 用户视角"点击历史按钮没反应"，且反复点击反复 new ContextMenu（堆积）。
		// 必须显式传入宿主控件（PlacementTarget）。
		if (contextMenu.PlacementTarget == null)
		{
			// 防御：调用方传非 Control（无宿主）时菜单无法定位窗口，直接放弃打开。
			return;
		}
		contextMenu.Open(contextMenu.PlacementTarget);
	}

	/// <summary>v3.11.0：显示上传链接面板（供主 StatusUserControl Uploads 按钮调用）。</summary>
	public void ShowGitMmUploadLinks()
	{
		SaveUploadLinksCollapsed(isCollapsed: false);
		RefreshUploadLinksPanel(_latestUploadLinks, autoHide: true);
		SetOutputOverlayVisible(true, save: false);
	}

		internal WorkspaceEntry[] OverviewEntries() =>
			_workspace.Subrepos.Select(item => new WorkspaceEntry(item.Path, item.BaseDisplayName)).ToArray();

		internal string SelectedRepositoryPath => _workspace.SelectedSubrepo?.Path;

		internal void InvalidateFetchedRepositories(HashSet<string> paths, IReadOnlyDictionary<string, WorkspaceStatus> refreshed)
		{
			bool touched = false;
			foreach (var item in _workspace.Subrepos)
			{
				var control = item.RepositoryControl as RepositoryUserControl;
				if (!paths.Contains(item.Path) && !paths.Contains(control?.GitModule?.CommonGitDir ?? item.CommonDirectory))
					continue;
				touched = true;
				item.InvalidateReferences();
				var domains = SubDomain.Revisions | SubDomain.References;
				if (!refreshed.TryGetValue(item.Path, out var status) ||
					status.Commit != control?.RepositoryData?.References.HeadSha?.ToString())
					domains |= SubDomain.Head | SubDomain.Worktrees | SubDomain.Status;
				if (control == ActiveRepositoryUserControl)
					control?.InvalidateAndRefresh(domains);
				else
					control?.Invalidate(domains);
			}
			if (touched && !_isBusy)
				RefreshSubrepoRuntimeState(affected: _activeStatusRefreshJob == null ? paths : null, refreshed: refreshed);
		}

		internal bool SelectOverviewEntry(string path)
		{
			var entry = _workspace.Subrepos.FirstOrDefault(x => WorkspaceScanner.PathComparer.Equals(System.IO.Path.TrimEndingDirectorySeparator(x.Path), path));
			if (entry == null)
				return false;
			if (!IsSubrepoVisible(entry))
			{
				_activeSummaryFilterMode = null;
				SetSubrepoVisible(entry, true);
				RebuildSubrepoTabs();
				RefreshSubreposTitle();
				SaveSettings();
			}
			foreach (TabItem tab in SubreposTabControl.Items)
			{
				if (ReferenceEquals(tab.Tag, entry))
				{
					SubreposTabControl.SelectedItem = tab;
					return true;
				}
			}
			return false;
		}

		private void WorkspaceOverview_Click(object sender, RoutedEventArgs e) =>
			MainWindow.Commands.ShowWorkspaceOverview.Execute();

	public bool ContainsSubrepoPath(string path)
		{
			string normalizedPath = NormalizePath(path);
			if (normalizedPath == null)
			{
				return false;
			}
			return _workspace.Subrepos.Any(delegate(GitMmSubrepoItem subrepo)
			{
				string subrepoPath = subrepo.NormalizedPath;
				return subrepoPath != null
					&& (string.Equals(subrepoPath, normalizedPath, StringComparison.OrdinalIgnoreCase)
						|| normalizedPath.StartsWith(subrepoPath + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
						|| normalizedPath.StartsWith(subrepoPath + System.IO.Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
			});
		}

		public string StagedDiffSummary
		{
			get
			{
				int added = _workspace.Subrepos.Sum((GitMmSubrepoItem subrepo) => subrepo.StagedAdded);
				int deleted = _workspace.Subrepos.Sum((GitMmSubrepoItem subrepo) => subrepo.StagedDeleted);
				return added == 0 && deleted == 0 ? "" : $"+{added} -{deleted}";
			}
		}

		public GitMmUserControl(string workspacePath)
		{
			InitializeComponent();
			_workspace = new GitMmWorkspaceItem(workspacePath);
			_workspace.PropertyChanged += Workspace_PropertyChanged;
			WeakEventManager<NotificationCenter, EventArgs<string>>.AddHandler(NotificationCenter.Current, "RepositoryNameChanged", RepositoryNameChanged);
			WeakEventManager<NotificationCenter, EventArgs<RepositoryManager.Repository>>.AddHandler(NotificationCenter.Current, "RepositoryColorChanged", RepositoryColorChanged);
			SubreposTabControl.SelectionChanged += SubreposTabControl_SelectionChanged;
			_saveSettingsAction = new DelayedAction<object>(delegate { SaveSettingsImmediate(); }, 1.0);
			_updateTabWidthsAction = new DelayedAction<object>(delegate { UpdateSubrepoTabWidths(); }, 0.1);
			SubreposTabControl.SizeChanged += delegate
			{
				_updateTabWidthsAction.InvokeWithDelay(null);
			};
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			RefreshCommandButtonTooltips();
		SetBusy(isBusy: false);
		RestoreSettings();
		WarnIfGitMmUnavailable();
	}

		/// <summary>
		/// 打开 git mm 仓库时检测 git-mm 是否可用；缺失或版本过低才提示，其他场景不打扰。
		/// 检测放到后台线程，弹窗延迟到 UI 线程异步执行，避免阻塞启动流程（RestoreSession）。
		/// </summary>
		private void WarnIfGitMmUnavailable()
		{
			Task.Run(() =>
			{
				bool missing = false;
				bool unsupported = false;
				string versionText = null;
				try
				{
					string gitMmPath = App.GitMmPath;
					if (string.IsNullOrWhiteSpace(gitMmPath))
					{
						missing = true;
					}
					else
					{
						GitMmVersionCheckResult result = GitMmVersionChecker.Check(gitMmPath);
						if (result.Status == GitMmVersionStatus.Unsupported)
						{
							unsupported = true;
							versionText = result.Version != null ? result.Version.ToString(3) : "?";
						}
					}
				}
				catch (Exception ex)
				{
					Log.Error("Failed to check git-mm version on open", ex);
				}
				if (missing || unsupported)
				{
					Dispatcher.Post(new Action(() =>
					{
						string msg;
						if (missing)
						{
							msg = PreferencesLocalization.Current(
								"git-mm executable (git-mm.exe) was not found. git mm workspace features will be unavailable. Install git-mm 3.x and add it to PATH, or configure it in Preferences.");
						}
						else
						{
							string minText = GitMmVersionChecker.MinimumRequiredVersion.ToString(2);
							msg = PreferencesLocalization.FormatCurrent(
								"Detected git-mm version {0} is older than the required {1}. git mm workspace features may not work correctly. Please upgrade git-mm.",
								versionText, minText);
						}
						new ErrorWindow(msg).ShowDialog();
					}));
				}
			});
		}

		public static bool IsGitMmWorkspace(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return false;
			}
			return Directory.Exists(System.IO.Path.Combine(path, ".repo"))
				|| Directory.Exists(System.IO.Path.Combine(path, ".mm"));
		}

		/// <summary>
		/// 从指定路径向上查找最近的 git mm 工作区根（含 .repo 或 .mm 目录）。
		/// 用于在子仓页签右键菜单识别所属工作区，即便 git mm 页签尚未打开也能快捷打开。
		/// 路径自身不算（子仓本身不含 .repo/.mm），从其父目录开始向上查。
		/// </summary>
		[Null]
		public static string FindAncestorGitMmWorkspace(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return null;
			}
			try
			{
				string current = System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
				while (!string.IsNullOrEmpty(current))
				{
					if (IsGitMmWorkspace(current))
					{
						return current;
					}
					string parent = System.IO.Path.GetDirectoryName(current);
					if (parent == null || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
					{
						break;
					}
					current = parent;
				}
			}
			catch (Exception ex)
			{
				Log.Error("FindAncestorGitMmWorkspace failed", ex);
			}
			return null;
		}

		public static int CountSubrepos(string workspacePath, CancellationToken token = default)
		{
			return ScanSubrepos(workspacePath, SubrepoScanDepth, out _, token).Count;
		}

		public void Refresh()
		{
			if (_isBusy)
			{
				return;
			}
			RepositoryUserControl repositoryUserControl = ActiveRepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			if (repositoryUserControl.ViewMode == RepositoryViewMode.CommitViewMode)
			{
				repositoryUserControl.InvalidateAndRefresh(SubDomain.DefaultRefresh, null, RepositoryViewMode.CommitViewMode);
			}
			else
			{
				repositoryUserControl.InvalidateAndRefresh(SubDomain.DefaultRefresh);
			}
		}

		public void Save()
		{
			SaveSettings();
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			RefreshCommandButtonTooltips();
			RefreshSubreposTitle();
			RefreshSubrepoTabHeaders();
			foreach (GitMmSubrepoItem subrepo in _workspace.Subrepos)
			{
				if (subrepo.RepositoryControl is ForkPlus.UI.ILocalizableControl localizableControl)
				{
					localizableControl.ApplyLocalization();
				}
			}
		}

		private void RefreshSubrepoTabHeaders(HashSet<GitMmSubrepoItem> changed = null)
		{
			foreach (TabItem tabItem in SubreposTabControl.Items.OfType<TabItem>())
			{
				if (tabItem.Tag is GitMmSubrepoItem subrepo && (changed == null || changed.Contains(subrepo)))
				{
					RefreshSubrepoTabHeader(tabItem, subrepo);
					if (tabItem.Content is TextBlock placeholder && subrepo.RepositoryControl == null)
					{
						placeholder.Text = subrepo.DisplayName;
					}
				}
			}
		}

		private void SyncButton_Click(object sender, RoutedEventArgs e)
		{
			SaveSettings();
			if (KeyboardHelper.IsCtrlDown)
			{
				RunGitMm(CreateQuickSyncArgs());
				return;
			}
			OpenSyncWindow();
		}

		/// <summary>v3.11.2：打开 git mm 同步窗口（标准模式）。供同步按钮与 mm 子仓 pull 引导流程复用。</summary>
		public void OpenSyncWindow()
		{
			GitMmSyncWindow window = new GitMmSyncWindow(_workspace.Path, _workspace.Subrepos.Count);
			if (window.ShowDialog().GetValueOrDefault())
			{
				RunGitMm(window.SyncArgs, requireReview: window.ReviewRequested);
			}
		}

		private void StartButton_Click(object sender, RoutedEventArgs e)
		{
			SaveSettings();
			if (KeyboardHelper.IsCtrlDown)
			{
				RunGitMm(CreateQuickStartArgs());
				return;
			}
			GitMmStartWindow window = new GitMmStartWindow(_workspace.Subrepos, _workspace.SelectedSubrepo);
			if (window.ShowDialog().GetValueOrDefault())
			{
				RunGitMm(window.StartArgs);
			}
		}

		private void UploadButton_Click(object sender, RoutedEventArgs e)
	{
		SaveSettings();
		if (KeyboardHelper.IsCtrlDown)
		{
			RunGitMm(CreateQuickUploadArgs());
			return;
		}
		OpenUploadWindow();
	}

	/// <summary>v3.12.1：打开 git mm 上传窗口。供上传按钮与 mm 子仓 push 引导流程复用（与 OpenSyncWindow 同构）。</summary>
	public void OpenUploadWindow()
	{
		GitMmUploadWindow window = new GitMmUploadWindow(_workspace.Path, _workspace.Subrepos.Count);
		if (window.ShowDialog().GetValueOrDefault())
		{
			RunGitMm(window.UploadArgs);
		}
	}

		private void RefreshCommandButtonTooltips()
		{
			global::Avalonia.Controls.ToolTip.SetTip(StartButton,Translate("Start") + Environment.NewLine + Translate("Hold Ctrl for Quick Start"));
			global::Avalonia.Controls.ToolTip.SetTip(SyncButton,Translate("Sync") + Environment.NewLine + Translate("Hold Ctrl for Quick Sync"));
			global::Avalonia.Controls.ToolTip.SetTip(UploadButton,Translate("Upload") + Environment.NewLine + Translate("Hold Ctrl for Quick Upload"));
		}

		private static string[] CreateQuickStartArgs()
		{
			return new string[5] { "start", "develop", "-j", "8", "--all" };
		}

		private static string[] CreateQuickSyncArgs()
		{
			ForkPlusSettings.GitMmSettings settings = ForkPlusSettings.Default.GitMm;
			string checkoutJobs = string.IsNullOrWhiteSpace(settings.SyncJobs) ? "4" : settings.SyncJobs;
			string fetchJobs = settings.GetDialogOption("sync.fetchJobs", "8");
			return new string[5] { "sync", "-J", checkoutJobs, "-j", string.IsNullOrWhiteSpace(fetchJobs) ? "8" : fetchJobs };
		}

		private static string[] CreateQuickUploadArgs()
		{
			return new string[2] { "upload", "-y" };
		}

		private void RefreshSubrepos()
		{
			RunBackground("git mm scan repositories", delegate(JobMonitor monitor)
			{
				using var request = new CancellationTokenSource();
				monitor.SetCancellationAction(request.Cancel);
				List<string> paths;
				HashSet<string> submodulePaths;
				try
				{
					if (monitor.IsCanceled) return;
					paths = ScanSubrepos(_workspace.Path, SubrepoScanDepth, out submodulePaths, request.Token);
				}
				catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
				finally { monitor.SetCancellationAction(null); }
				if (monitor.IsCanceled)
				{
					return;
				}
				Dispatcher.Post(delegate
				{
					if (monitor.IsCanceled)
					{
						return;
					}
					_submoduleSubrepoPaths = submodulePaths;
					_workspace.PreferredSubrepoPath = GetPreferredSubrepoPath();
					List<GitMmSubrepoItem> oldSubrepos = _workspace.Subrepos;
					_workspace.Subrepos = CreateSubrepoItems(paths, _workspace.Path);
					MigrateRuntimeState(oldSubrepos, _workspace.Subrepos);
					EnsureVisibleSubrepos();
					RebuildSubrepoTabs();
					RefreshSubreposTitle();
					RefreshSubrepoRuntimeState(force: true);
					// v4.0.12：子仓列表落定即重算命令按钮三态（0 子仓 → Start/Upload 禁用 +
					// 空状态引导；CurrentBranch 经 MigrateRuntimeState 迁移或状态刷新落定后修正）
					RefreshCommandButtonStates();
					SetStatus("");
					SaveSettings();
				});
			});
		}

		private void RefreshSubreposTitle()
		{
			SubreposTitleTextBlock.Text = PreferencesLocalization.FormatCurrent("{0} repositories", _workspace.Subrepos.Count);
			global::Avalonia.Controls.ToolTip.SetTip(GitMmHelpButton,Translate("Show git mm reference"));
			RefreshSubrepoSummary();
			RefreshSubrepoFilterButton();
		}

		private void GitMmHelpButton_Click(object sender, RoutedEventArgs e)
		{
			new GitMmReferenceWindow().ShowDialog();
		}

		private void RefreshSubrepoSummary()
		{
			// 单次遍历累加所有计数器，避免 6 次 O(N) 遍历。
			int totalCount = _workspace.Subrepos.Count;
			int visibleCount = 0;
			int loadedCount = 0;
			int conflictCount = 0;
			int nonDefaultBranchCount = 0;
			int aheadCount = 0;
			int behindCount = 0;
			for (int i = 0; i < totalCount; i++)
			{
				GitMmSubrepoItem subrepo = _workspace.Subrepos[i];
				if (IsSubrepoVisible(subrepo))
				{
					visibleCount++;
				}
				if (subrepo.RepositoryControl != null)
				{
					loadedCount++;
				}
				if (subrepo.HasConflicts)
				{
					conflictCount++;
				}
				if (subrepo.IsNonDefaultBranch)
				{
					nonDefaultBranchCount++;
				}
				if (subrepo.AheadCount > 0)
				{
					aheadCount++;
				}
				if (subrepo.BehindCount > 0)
				{
					behindCount++;
				}
			}
			int hiddenCount = totalCount - visibleCount;
			HashSet<string> visibleButtonKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			AddClearFilterSummaryButton(hiddenCount, visibleButtonKeys);
			AddSummaryButton("Conflicts: {0}", conflictCount, "conflicts", visibleButtonKeys);
			AddSummaryButton("Non-default: {0}", nonDefaultBranchCount, "nonDefault", visibleButtonKeys);
			AddSummaryButton("Ahead: {0}", aheadCount, "ahead", visibleButtonKeys);
			AddSummaryButton("Behind: {0}", behindCount, "behind", visibleButtonKeys);
			AddSummaryButton("Loaded: {0}", loadedCount, "loaded", visibleButtonKeys);
			AddSummaryButton("Hidden: {0}", hiddenCount, "hidden", visibleButtonKeys);
			foreach (KeyValuePair<string, Button> item in _summaryButtons)
			{
				item.Value.IsVisible = visibleButtonKeys.Contains(item.Key) ? true : false;
			}
		}

		private void AddClearFilterSummaryButton(int hiddenCount, HashSet<string> visibleButtonKeys)
		{
			if (hiddenCount <= 0)
			{
				return;
			}
			const string key = "clear";
			visibleButtonKeys.Add(key);
			Button button = GetOrCreateSummaryButton(key);
			button.Tag = key;
			button.Content = PreferencesLocalization.Current("Show all");
			button.Foreground = Application.Current.TryFindResource("AccentBrush") as Brush;
			button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			global::Avalonia.Controls.ToolTip.SetTip(button,Translate("Clear repository filter"));
		}

		private void AddSummaryButton(string format, int value, string filterMode, HashSet<string> visibleButtonKeys)
		{
			if (value <= 0)
			{
				return;
			}
			visibleButtonKeys.Add(filterMode);
			Button button = GetOrCreateSummaryButton(filterMode);
			button.Tag = filterMode;
			button.Content = PreferencesLocalization.FormatCurrent(format, value);
			button.Foreground = Application.Current.TryFindResource("SecondaryLabelBrush") as Brush;
			button.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
			global::Avalonia.Controls.ToolTip.SetTip(button,Translate("Click to show matching repositories"));
		}

		private Button GetOrCreateSummaryButton(string key)
		{
			if (_summaryButtons.TryGetValue(key, out Button button))
			{
				return button;
			}
			button = global::ForkPlus.UI.WpfCompat.StyleCompat.WithStyle(new Button
			{
				FontSize = 12.0,				Padding = new Thickness(3.0, 0.0, 3.0, 0.0)
			},global::ForkPlus.UI.Theme.TransparentButtonStyle);
			button.Click += SummaryButton_Click;
			_summaryButtons[key] = button;
			SubrepoSummaryPanel.Children.Add(button);
			return button;
		}

		private void SummaryButton_Click(object sender, RoutedEventArgs e)
		{
			string filterMode = (sender as global::Avalonia.Controls.Control)?.Tag as string;
			if (filterMode == "clear")
			{
				ClearSubrepoFilter();
				return;
			}
			if (!string.IsNullOrWhiteSpace(filterMode))
			{
				TryApplySummaryFilterMode(filterMode, save: true);
			}
		}

		private bool ApplySubrepoSummaryFilter(string filterMode, Func<GitMmSubrepoItem, bool> predicate, bool save)
		{
			GitMmSubrepoItem[] matchingSubrepos = _workspace.Subrepos.Where(predicate).ToArray();
			if (matchingSubrepos.Length == 0)
			{
				return false;
			}
			_activeSummaryFilterMode = filterMode;
			_visibleSubrepoPaths = new HashSet<string>(matchingSubrepos
				.Select((GitMmSubrepoItem subrepo) => subrepo.NormalizedPath)
				.Where((string path) => !string.IsNullOrWhiteSpace(path)), StringComparer.OrdinalIgnoreCase);
			_hasPersistedVisibleSubrepoFilter = true;
			RebuildSubrepoTabs();
			RefreshSubreposTitle();
			if (save)
			{
				SaveSettings();
			}
			return true;
		}

		private bool TryApplySummaryFilterMode(string filterMode, bool save)
		{
			switch (filterMode)
			{
				case "conflicts":
					return ApplySubrepoSummaryFilter(filterMode, (GitMmSubrepoItem subrepo) => subrepo.HasConflicts, save);
				case "nonDefault":
					return ApplySubrepoSummaryFilter(filterMode, (GitMmSubrepoItem subrepo) => subrepo.IsNonDefaultBranch, save);
				case "ahead":
					return ApplySubrepoSummaryFilter(filterMode, (GitMmSubrepoItem subrepo) => subrepo.AheadCount > 0, save);
				case "behind":
					return ApplySubrepoSummaryFilter(filterMode, (GitMmSubrepoItem subrepo) => subrepo.BehindCount > 0, save);
				case "loaded":
					return ApplySubrepoSummaryFilter(filterMode, (GitMmSubrepoItem subrepo) => subrepo.RepositoryControl != null, save);
				case "hidden":
					return ApplySubrepoSummaryFilter(null, (GitMmSubrepoItem subrepo) => !IsSubrepoVisible(subrepo), save);
				default:
					return false;
			}
		}

		private void ClearSubrepoFilter()
		{
			EnsureVisibleSubrepos();
			_visibleSubrepoPaths.UnionWith(_knownSubrepoPaths);
			_hasPersistedVisibleSubrepoFilter = false;
			_filterNonDefaultBranchOnly = false;
			_filterFailedOnly = false;
			_activeSummaryFilterMode = null;
			RebuildSubrepoTabs();
			RefreshSubreposTitle();
			SaveSettings();
		}

		private void RefreshSubrepoFilterButton()
		{
			int totalCount = _workspace.Subrepos.Count;
			int visibleCount = _workspace.Subrepos.Count(IsSubrepoVisible);
			SubrepoFilterButton.Content = PreferencesLocalization.FormatCurrent("{0}/{1} shown", visibleCount, totalCount);
		}

		private CancellationTokenSource _preflight;
		private SyncChange[] _syncReport;
		private string _syncOutcome;
		private string[] _syncArgs;
		private (string Query, string Selected, bool Attention, bool Hidden, bool Inspect)? _reportView;

		private void SyncReport_Click(object sender, RoutedEventArgs e)
		{
			if (_syncReport == null) return;
			ReviewSync(_syncArgs, _syncReport, _syncOutcome);
		}

		private bool ReviewSync(string[] args, SyncChange[] rows, string outcome = null)
		{
			var window = new GitMmSyncReviewWindow(_workspace.Path, args, rows, outcome);
			if (outcome != null && _reportView is { } previous) window.RestoreView(previous);
			bool confirmed = window.ShowDialog().GetValueOrDefault();
			if (outcome != null)
			{
				_reportView = window.ViewState;
				if (window.SyncRequest is { } selected)
				{
					RunGitMm(selected, requireReview: true);
					return false;
				}
			}
			if (window.OpenPath != null)
			{
				if (!SelectOverviewEntry(window.OpenPath))
					MainWindow.Instance?.TabManager?.OpenRepository(window.OpenPath);
				else if (window.Comparison != null && ActiveRepositoryUserControl is { } repository &&
					WorkspaceScanner.PathComparer.Equals(repository.GitModule?.Path, window.OpenPath))
					RepositoryUserControl.Commands.ShowRevisionInSeparateWindow.Execute(repository, window.Comparison);
			}
			return confirmed && window.OpenPath == null;
		}

		private async void RunGitMm(string[] args, byte[] stdin = null, bool requireReview = false)
		{
			if (_isBusy) return;
			if (!GitMmSyncReview.IsSync(args))
			{
				ExecuteGitMm(args, stdin, null);
				return;
			}
			if (GitMmSyncReview.InvalidMode(args))
			{
				SetStatus(Translate("Local only and network only cannot be combined"));
				OpenSyncWindow();
				return;
			}

			var hidden = _workspace.Subrepos.Where(x => !IsSubrepoVisible(x)).Select(x => x.Path)
				.ToHashSet(WorkspaceScanner.PathComparer);
			var known = _workspace.Subrepos.Select(x => x.Path).ToArray();
			string target = GitMmSyncReview.SelectedPath(args);
			if (target != null && (!GitMmSyncReview.InsideWorkspace(_workspace.Path, target) ||
				!known.Contains(target, WorkspaceScanner.PathComparer)))
			{
				SetStatus(Translate("This project is not in the current workspace."));
				return;
			}
			using var request = new CancellationTokenSource();
			_preflight = request;
			SetBusy(true);
			SetStatus(Translate("Checking local repositories…"));
			SyncSnapshot[] before;
			try
			{
				string root = _workspace.Path;
				before = await Task.Run(() =>
				{
					if (target != null)
						return GitMmSyncReview.CaptureAsync(root, new[] { target }, hidden, request.Token);
					var paths = ScanSubrepos(root, SubrepoScanDepth, out _, request.Token);
					return GitMmSyncReview.CaptureAsync(root, paths.Concat(known), hidden, request.Token);
				}, request.Token);
				request.Token.ThrowIfCancellationRequested();
				// A command recalled from another workspace must be reviewed even if clean.
				if (target != null && (before.Length != 1 || before[0].Unavailable || before[0].InProgress))
				{
					new ErrorWindow(Translate(before.Length == 1 && before[0].InProgress ?
						"Resolve unfinished operations before syncing." : "Repository Not Found") + Environment.NewLine + target).ShowDialog();
					return;
				}
				if (target != null || requireReview || GitMmSyncReview.IsForced(args) || before.Any(x => x.Attention))
				{
					var rows = before.Select(x => new SyncChange(null, x)).ToArray();
					if (!ReviewSync(args, rows)) return;
				}
				request.Token.ThrowIfCancellationRequested();
			}
			catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
			catch (Exception ex)
			{
				AppendOutput(ex.Message);
				new ErrorWindow(ex.Message).ShowDialog();
				return;
			}
			finally
			{
				_preflight = null;
				SetBusy(false);
				SetStatus("");
			}
			ExecuteGitMm(args, stdin, before);
		}

		private void ExecuteGitMm(string[] args, byte[] stdin, SyncSnapshot[] before)
		{
			string history = GitMmCommandPreviewHelper.Format(args);
			string commandText = CommandPreviewRedaction.ForDisplay(history);
			ClearOutput();
			SetStatus(commandText);
			// Never store redacted placeholders as executable command history.
			if (history == commandText) SaveCommandHistory(history);
			if (before == null) SetCommandStateForVisibleSubrepos(GitMmSubrepoCommandState.Running);
			else
			{
				SyncReportButton.IsVisible = false;
				_syncReport = null;
				_reportView = null;
				foreach (var item in _workspace.Subrepos) item.CommandState = GitMmSubrepoCommandState.None;
				RefreshSubrepoTabHeaders();
			}
			RunBackground(commandText, delegate(JobMonitor monitor)
			{
				GitCommand command = GitCommand.ForGitMm(stdin != null, args);
				GitRequest request = default(GitRequest)
					.CurrentDir(_workspace.Path)
					.Command(command);
				GitRequestResult result;
				if (stdin != null)
				{
					result = request.Stdin(stdin).ExecuteBt(monitor);
					AppendOutputText(result.Stdout);
					AppendOutputText(result.Stderr);
				}
				else
				{
					result = request.ExecuteLong(
							delegate(string line)
							{
								AppendOutput(line);
							},
							delegate(string line)
							{
								AppendOutput(line);
							},
							monitor);
				}
				bool canceled = monitor.IsCanceled;
				Dispatcher.Post(delegate
			{
				AppendOutput("");
				AppendOutput(string.Format(Translate("Exit code: {0}"), result.ExitCode));
				if (args.FirstItem() == "upload")
				{
					SaveUploadLinks(ExtractUrls(result.FullReadableOutput()));
				}
				if (before == null) SetCommandStateForVisibleSubrepos(result.Success ? GitMmSubrepoCommandState.Success : GitMmSubrepoCommandState.Failed);
				SetStatus(canceled ? Translate("Canceled") : result.Success ? Translate("git mm command finished") : Translate("git mm command finished with errors"));
				// v3.11.0：命令结束后根据设置自动隐藏覆盖层。
				if (_autoHideOutputAfterCommand)
				{
					SetOutputOverlayVisible(false, save: false);
				}
				string commandName = args.FirstItem();
					string title = PreferencesLocalization.FormatCurrent("git mm {0}", commandName);
					string body = canceled ? Translate("Canceled") : result.Success
						? PreferencesLocalization.Current("Command succeeded")
						: PreferencesLocalization.Current("Command failed");
					NotificationManager.SendWindowsNotification(
						$"<?xml version=\"1.0\" encoding =\"utf-8\" ?>\n<toast>\n<audio silent=\"true\"/>\n<visual>\n    <binding template=\"ToastGeneric\">\n        <text hint-maxLines=\"1\" >{System.Net.WebUtility.HtmlEncode(title)}</text>\n        <text>{System.Net.WebUtility.HtmlEncode(body)}</text>\n    </binding>\n</visual>\n</toast>\n");
				});
				// A failed or interrupted sync can already have moved some repositories.
				if (before != null || !canceled)
				{
					if (before != null)
					{
						string target = GitMmSyncReview.SelectedPath(args);
						HashSet<string> submodulePaths = null;
						List<string> paths = target == null ? ScanSubrepos(_workspace.Path, SubrepoScanDepth, out submodulePaths)
							: new List<string> { target };
						var hidden = before.Where(x => x.Hidden).Select(x => x.Path).ToHashSet(WorkspaceScanner.PathComparer);
						var after = GitMmSyncReview.CaptureAsync(_workspace.Path, paths, hidden, CancellationToken.None)
							.GetAwaiter().GetResult();
						var changes = GitMmSyncReview.Changes(before, after);
						var refreshed = after.ToDictionary(x => x.Path, x => x.Status, WorkspaceScanner.PathComparer);
						Dispatcher.Post(delegate
						{
							_syncArgs = args;
							_syncReport = changes;
							_syncOutcome = Translate(canceled ? "Canceled" : result.Success ? "Command succeeded" : "Command failed")
								+ "  ·  " + PreferencesLocalization.FormatCurrent("Exit code: {0}", result.ExitCode);
							SyncReportButton.Content = Translate("Sync report") + " · " + changes.Count(x => x.Changed) + "/" + changes.Length;
							global::Avalonia.Controls.ToolTip.SetTip(SyncReportButton, _syncOutcome);
							SyncReportButton.IsVisible = true;
							AppendOutput(SyncReportButton.Content + "  ·  " + _syncOutcome);
							SetStatus(_syncOutcome);
							if (target != null)
							{
								var affected = new HashSet<string>(paths, WorkspaceScanner.PathComparer);
								foreach (var item in _workspace.Subrepos.Where(item => affected.Contains(item.Path)))
								{
									item.InvalidateReferences();
									if (item.RepositoryControl is RepositoryUserControl control)
										control.InvalidateAndRefresh(SubDomain.DefaultRefresh);
								}
								RefreshSubrepoRuntimeState(force: true, affected: affected, refreshed: refreshed);
								return;
							}
							_submoduleSubrepoPaths = submodulePaths;
							_workspace.PreferredSubrepoPath = _workspace.SelectedSubrepo?.Path ?? _workspace.PreferredSubrepoPath;
							List<GitMmSubrepoItem> oldSubrepos = _workspace.Subrepos;
							_workspace.Subrepos = CreateSubrepoItems(paths, _workspace.Path);
							MigrateRuntimeState(oldSubrepos, _workspace.Subrepos);
							EnsureVisibleSubrepos();
							RebuildSubrepoTabs();
							RefreshSubreposTitle();
							// v4.0.12：sync 重扫后子仓列表已变（0→N 或增减）——立即重算命令按钮三态
							// （空状态隐藏、Start 解禁；Sync/Upload 待状态刷新带出 CurrentBranch）。
							RefreshCommandButtonStates();
							RefreshSubrepoRuntimeState(force: true, refreshed: refreshed);
							SaveSettings();
						});
					}
					else
					{
						Dispatcher.Post(RefreshLoadedSubrepoControls);
						Dispatcher.Post(delegate
						{
							// v4.0.12：start 检出本地分支后必须绕过 RuntimeStateCacheTtl(60s) 强制刷
							// CurrentBranch——常规刷新会跳过 60s 内已刷过的子仓，分支名拿不回来，
							// 命令按钮三态就停在"未 start"（Sync/Upload 禁用）最长一分钟。
							RefreshSubrepoRuntimeState(force: string.Equals(args.FirstItem(), "start", StringComparison.OrdinalIgnoreCase));
						});
					}
				}
			});
	}

		private void SaveCommandHistory(string commandText)
		{
			if (string.IsNullOrWhiteSpace(commandText))
			{
				return;
			}
			ForkPlusSettings.GitMmSettings settings = ForkPlusSettings.Default.GitMm;
			string[] commandHistory = new string[1] { commandText }
				.Concat(settings.CommandHistory ?? new string[0])
				.Where((string command) => !string.IsNullOrWhiteSpace(command))
				.Distinct(StringComparer.Ordinal)
				.Take(20)
				.ToArray();
			ForkPlusSettings.Default.GitMm = new ForkPlusSettings.GitMmSettings(
				settings.Workspaces,
				settings.ActiveWorkspace,
				settings.ActiveSubrepo,
				settings.ActiveSubrepos,
				settings.SubrepoOrders,
				settings.VisibleSubrepos,
				settings.CommandOutputCollapsed,
				settings.CommandOutputHeight,
				commandHistory,
				settings.UploadLinks,
				settings.UploadLinksByWorkspace,
				settings.SyncJobs,
				settings.StartBranch,
				settings.InitUrl,
				settings.InitManifest,
				settings.InitBranch,
				settings.InitGroup,
				settings.DialogOptions);
			ForkPlusSettings.Default.Save();
		}

		private void SaveUploadLinks(string[] links)
		{
			if (links == null || links.Length == 0)
			{
				return;
			}
			ForkPlusSettings.GitMmSettings settings = ForkPlusSettings.Default.GitMm;
			Dictionary<string, string[]> uploadLinksByWorkspace = new Dictionary<string, string[]>(settings.UploadLinksByWorkspace, StringComparer.OrdinalIgnoreCase);
			Dictionary<string, string> dialogOptions = new Dictionary<string, string>(settings.DialogOptions, StringComparer.OrdinalIgnoreCase);
			string[] uploadLinks = links
				.Concat(settings.GetUploadLinks(_workspace.Path))
				.Select(CleanUrl)
				.Where((string link) => TryCreateHttpUri(link, out _))
				.Distinct(StringComparer.Ordinal)
				.Take(20)
				.ToArray();
			uploadLinksByWorkspace[_workspace.Path] = uploadLinks;
			dialogOptions[UploadLinksCollapsedOptionKey()] = "false";
			ForkPlusSettings.Default.GitMm = new ForkPlusSettings.GitMmSettings(
				settings.Workspaces,
				settings.ActiveWorkspace,
				settings.ActiveSubrepo,
				settings.ActiveSubrepos,
				settings.SubrepoOrders,
				settings.VisibleSubrepos,
				settings.CommandOutputCollapsed,
				settings.CommandOutputHeight,
				settings.CommandHistory,
				uploadLinks,
				uploadLinksByWorkspace,
				settings.SyncJobs,
				settings.StartBranch,
				settings.InitUrl,
				settings.InitManifest,
				settings.InitBranch,
				settings.InitGroup,
				dialogOptions);
			ForkPlusSettings.Default.Save();
			RefreshUploadLinksPanel(uploadLinks);
		}

		private void RefreshLoadedSubrepoControls()
		{
			foreach (GitMmSubrepoItem subrepo in _workspace.Subrepos)
			{
				if (subrepo.RepositoryControl is RepositoryUserControl repositoryUserControl)
				{
					repositoryUserControl.InvalidateAndRefresh(SubDomain.DefaultRefresh);
				}
			}
		}

		private void RunBackground(string title, Action<JobMonitor> action)
		{
			_activeJob?.Monitor.Cancel();
			SetBusy(isBusy: true);
			Job job = null;
			job = _jobQueue.Add(title, delegate(JobMonitor monitor)
			{
				try
				{
					action(monitor);
				}
				catch (Exception ex)
				{
					Dispatcher.Post(delegate
					{
						AppendOutput(ex.ToString());
						SetStatus(ex.Message);
					});
				}
				finally
				{
					Dispatcher.Post(delegate
					{
						if (_activeJob == job)
						{
							_activeJob = null;
							SetBusy(isBusy: false);
						}
					});
				}
			});
			_activeJob = job;
		}

		internal void PrepareForTrash(string root, List<JobQueue> queues)
		{
			if (!RepositoryUse.Contains(root, WorkspacePath) && !ContainsSubrepoPath(root)) return;
			_preflight?.Cancel();
			CancelStatusRefresh();
			if (_activeJob?.Name == "git mm scan repositories") _activeJob.Monitor.Cancel();
			queues.Add(_jobQueue);
			foreach (var item in _workspace.Subrepos)
				if (item.RepositoryControl is RepositoryUserControl control && RepositoryUse.Contains(root, item.Path))
				{
					control.StopBackgroundReads();
					queues.Add(control.JobQueue);
				}
		}

		internal void RescanAfterTrash(string path)
		{
			if (ContainsSubrepoPath(path)) RefreshSubrepos();
		}

		private void CancelStatusRefresh()
		{
			_activeStatusRefreshJob?.Monitor.Cancel();
			_activeStatusRefreshJob = null;
			_runtimeStateRequestId++;
		}

		private void SetBusy(bool isBusy)
	{
		_isBusy = isBusy;
		// 修复（2026-09-10，"git mm 操作时下面的界面被锁住"）：
		// 此前 SetBus 期间把 SubreposTabControl / SubrepoFilterButton 一并禁用，导致
		// git mm 命令运行时整个子仓库界面被锁住、无法切换/查看。其他 git 操作（fetch/pull 等）
		// 经 RepositoryUserControl.JobQueue 跑、不禁用主界面，git mm 应对齐——子仓库界面保持可交互。
		// 仅禁用 Start/Sync/Upload 三个命令按钮，防止并发起命令（RunBackground 已会先 Cancel
		// 旧任务，这里禁用是额外的并发保护）。
		// v4.0.12：按钮可用性不再只看 busy——busy 与"0 子仓/未 start/已 start"三态由
		// RefreshCommandButtonStates 统一计算（见该方法注释）。
		RefreshCommandButtonStates();
	}

	/// <summary>v4.0.12：git mm 三命令按钮的可用状态机（0 子仓 / 未 start / 已 start 三态）：
	/// ① 0 子仓（git mm 刚 init 结束，还没 sync 出子仓）：没有子仓可 start/upload——
	///   Start、Upload 禁用；Sync 保留可用（空状态引导文案的入口就是"先点同步"）。
	/// ② 有子仓但从未 start（git mm start 前所有子仓都停在 detached HEAD，检测不到
	///   任何本地分支）：Sync/Upload 没有可操作的目标分支，禁用；Start 启用（开启
	///   git mm 开发的入口）。
	/// ③ 有子仓且检测到本地分支（已 start）：三按钮全部可用。
	/// busy（git mm 命令运行中）一律全禁用（SetBusy 原有防并发语义不变）。
	/// 判定依据 GitMmSubrepoItem.CurrentBranch：git status -b 头部 detached HEAD
	///（"HEAD (no branch)"）解析为空、本地分支解析为分支名，由
	/// RefreshSubrepoRuntimeState 异步填充——列表重建（RefreshSubrepos / sync 后重扫）
	/// 与状态刷新落定时都要重算本方法。同时驱动 0 子仓空状态覆盖层（SubrepoEmptyStateBorder）
	/// 的显隐与引导文案。</summary>
	private void RefreshCommandButtonStates()
	{
		bool hasSubrepos = _workspace.Subrepos.Count > 0;
		bool hasLocalBranch = hasSubrepos && _workspace.Subrepos.Any(delegate (GitMmSubrepoItem subrepo)
		{
			return !string.IsNullOrWhiteSpace(subrepo.CurrentBranch);
		});
		StartButton.IsEnabled = !_isBusy && hasSubrepos;
		SyncButton.IsEnabled = !_isBusy && (!hasSubrepos || hasLocalBranch);
		UploadButton.IsEnabled = !_isBusy && hasLocalBranch;
		// 0 子仓空状态引导：subrepos 列表变化的两条路径（首次扫描、sync 后重扫）都经
		// 本方法刷新；全部子仓被筛选隐藏时（VisibleSubrepos 过滤）不算"没有子仓"，
		// 不误报引导文案。
		SubrepoEmptyStateBorder.IsVisible = !hasSubrepos;
		// 有子仓但未选中任何子仓（无内容可显示）引导。条件用 SubreposTabControl.SelectedItem
		// （弹层事件触发时已是"当前实际选中"的 ground-truth）而非 _workspace.SelectedSubrepo
		// （它在 SelectionChanged 分支内部、本方法调用之后才被赋值，读到的是过期值）——
		// 否则：取消选中后 SelectedSubrepo 未清（非 null）→ 空状态不漏显（内容区空白）；
		// 重新点选同个子仓时 SelectedSubrepo 仍为 null → 空状态残留不消失，必须先选另一个
		// 子仓才恢复（v4.0.12 用户报告"连续两次选择才正常"）。列重建时 Items.Clear() 会瞬态
		// 置空 SelectedItem，但 RebuildSubrepoTabs 随即重新选中首个/偏好子仓，仅一帧过渡无碍。
		SubrepoNoSelectionBorder.IsVisible = hasSubrepos && SubreposTabControl.SelectedItem == null;
	}

	private void SetStatus(string text)
	{
		_statusText = text ?? "";
	}

	private void ToggleCommandOutputButton_Click(object sender, RoutedEventArgs e)
	{
		SetOutputOverlayVisible(!OutputOverlayBorder.IsVisible, save: true);
	}

	/// <summary>v3.11.0：控制输出覆盖层的显示/隐藏。
	/// Bug 修复（2026-09-03，"git mm 输出弹窗失焦不消失"）：对齐 WPF 原版 OutputPopup
	/// （StaysOpen=False：点击弹窗外任意位置或窗口失活即关闭）。此前迁移版改成树内
	/// Border 覆盖层后结构上没有任何 dismiss 路径，只能手动关。现在覆盖层显示期间挂钩
	/// 宿主窗口：Deactivated（切应用/点其他窗口）→ 关闭；PointerPressed 落点在覆盖层
	/// 之外 → 关闭（覆盖层内选文本/滚动属正常交互，不关闭）。
	/// Bug 修复（2026-09-04，"弹出位置跑到别的地方"）：显示前锚定命令输出按钮。</summary>
	private void SetOutputOverlayVisible(bool visible, bool save)
	{
		// 2026-09-10：git mm 命令输出收编到活动管理器——git mm 窗口不再显示命令输出覆盖层。
		// 命令输出经 AppendOutput 写入 _outputLines，由活动管理器"git-mm"标签页读取展示
		// （GitMmUserControl.GetOutputText()）。此处一律隐藏覆盖层，所有调用方（工具栏切换按钮、
		// 命令运行时自动弹出、dismiss 处理器）均变为 no-op，覆盖层永不显示。保留代码以最小化风险。
		OutputOverlayBorder.IsVisible = false;
		DetachOutputOverlayDismissHandlers();
		if (save)
		{
			SaveSettings();
		}
	}

	/// <summary>Bug 修复（2026-09-07，"git mm 命令输出弹窗在很下面，应该在命令输出按钮点下去
	/// 的位置"）：垂直方向改为锚定按钮下方。2026-09-04 那轮修复错在假设按钮在窗口底部——
	/// 实际 GitMmOutputButton 在主窗口顶部工具栏（ToolbarUserControl Row0，StatusUserControl
	/// Column1），迁移版 VerticalAlignment=Bottom 把弹窗钉死在 git mm 内容区底部，与顶部按钮
	/// 相距整个窗口高度——即用户看到的"在很下面"。原版 WPF OutputPopup 用 Placement="Mouse"
	/// VerticalOffset="-4"（弹在鼠标点击点=按钮处，浮层可遮挡下方内容）。现在弹窗顶边贴按钮
	/// 底缘 +2px：按钮在 RootGrid 上方时 y 为负值，覆盖层经负 Top margin 上浮遮挡标签头
	///（宿主链 ClosableTabControlTheme 模板无 ClipToBounds，越界渲染不被裁剪；ZIndex=10
	/// 且渲染顺序在工具栏之后，可完整覆盖显示）。</summary>
	private void PositionOutputOverlayAtCommandOutputButton()
	{
		global::Avalonia.Controls.Button button = FindGitMmOutputButton();
		if (button == null)
		{
			return;
		}
		global::Avalonia.Point? p = button.TranslatePoint(new global::Avalonia.Point(0, 0), RootGrid);
		if (!p.HasValue)
		{
			return;
		}
		OutputOverlayBorder.Margin = ComputeOutputOverlayAnchor(p.Value, button.Bounds.Height,
			RootGrid.Bounds.Width, RootGrid.Bounds.Height, OutputOverlayBorder.Width, OutputOverlayBorder.Height);
		OutputOverlayBorder.HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left;
		OutputOverlayBorder.VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top;
	}

	/// <summary>覆盖层锚定计算（internal 供回归测试直调真实生产逻辑）：
	/// x=按钮左缘（右缘越界收窄 16px）；y=按钮底缘+2px（WPF Placement=Mouse 在点击点
	/// 弹出的近似），底边不得越过 RootGrid 底部（留 8px）。y 为负合法——按钮在内容区
	/// 上方（顶部工具栏）时覆盖层上浮，见 PositionOutputOverlayAtCommandOutputButton 注释。</summary>
	internal static global::Avalonia.Thickness ComputeOutputOverlayAnchor(
		global::Avalonia.Point buttonTopLeftInRoot, double buttonHeight,
		double rootWidth, double rootHeight, double overlayWidth, double overlayHeight)
	{
		double x = buttonTopLeftInRoot.X;
		double maxX = Math.Max(0.0, rootWidth - overlayWidth - 16.0);
		if (x > maxX)
		{
			x = maxX;
		}
		double y = buttonTopLeftInRoot.Y + buttonHeight + 2.0;
		double maxTop = rootHeight - overlayHeight - 8.0;
		if (y > maxTop)
		{
			y = maxTop;
		}
		return new global::Avalonia.Thickness(x, y, 0, 0);
	}

	/// <summary>在宿主窗口视觉树中查找主状态栏的命令输出按钮（git mm 激活时可见）。</summary>
	[global::ForkPlus.Null]
	private global::Avalonia.Controls.Button FindGitMmOutputButton()
	{
		global::Avalonia.Controls.TopLevel topLevel = TopLevel.GetTopLevel(this);
		if (topLevel == null)
		{
			return null;
		}
		foreach (global::Avalonia.Visual v in topLevel.GetVisualDescendants())
		{
			if (v is global::Avalonia.Controls.Button b && b.Name == "GitMmOutputButton" && b.IsVisible)
			{
				return b;
			}
		}
		return null;
	}

	/// <summary>输出覆盖层失焦自动关闭：挂钩宿主窗口 Deactivated + 窗口级 PointerPressed。</summary>
	private void AttachOutputOverlayDismissHandlers()
	{
		DetachOutputOverlayDismissHandlers();
		Window window = TopLevel.GetTopLevel(this) as Window;
		if (window == null)
		{
			// 未挂到窗口（防御路径）：退化为旧行为（仅手动关闭），不影响主流程。
			return;
		}
		_outputOverlayOwnerWindow = window;
		_outputOverlayDeactivatedHandler = delegate
		{
			// 窗口失活：立即关闭（对齐 WPF StaysOpen=False 的失活关闭语义）。
			SetOutputOverlayVisible(visible: false, save: false);
		};
		_outputOverlayPointerPressedHandler = delegate(object sender, PointerPressedEventArgs e)
		{
			// 落点在覆盖层内部：选择文本/滚动/点关闭按钮等正常交互，不关闭。
			if (IsVisualWithin(e.Source as Visual, OutputOverlayBorder))
			{
				return;
			}
			// 落点在切换入口（主状态栏 GitMmOutputButton）上：交给按钮 Click 的
			// toggle 逻辑关闭，避免"按下即关、抬起 Click 又翻开"的抖动。
			if (IsVisualWithinNamedButton(e.Source as Visual, "GitMmOutputButton"))
			{
				return;
			}
			SetOutputOverlayVisible(visible: false, save: false);
		};
		window.Deactivated += _outputOverlayDeactivatedHandler;
		window.AddHandler(InputElement.PointerPressedEvent, _outputOverlayPointerPressedHandler, RoutingStrategies.Bubble, handledEventsToo: true);
	}

	/// <summary>输出覆盖层失焦自动关闭：解绑宿主窗口事件（隐藏/控件卸载时调用，防泄漏）。</summary>
	private void DetachOutputOverlayDismissHandlers()
	{
		if (_outputOverlayOwnerWindow != null && _outputOverlayDeactivatedHandler != null)
		{
			_outputOverlayOwnerWindow.Deactivated -= _outputOverlayDeactivatedHandler;
		}
		if (_outputOverlayOwnerWindow != null && _outputOverlayPointerPressedHandler != null)
		{
			_outputOverlayOwnerWindow.RemoveHandler(InputElement.PointerPressedEvent, _outputOverlayPointerPressedHandler);
		}
		_outputOverlayOwnerWindow = null;
		_outputOverlayDeactivatedHandler = null;
		_outputOverlayPointerPressedHandler = null;
	}

	/// <summary>node 是否位于 ancestor 自身或其视觉子树内（沿视觉父链上溯，O(树深)）。</summary>
	private static bool IsVisualWithin(Visual node, Visual ancestor)
	{
		for (Visual v = node; v != null; v = v.GetVisualParent())
		{
			if (ReferenceEquals(v, ancestor))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>node 是否位于指定名称的 Button 内（用于识别输出覆盖层的切换入口按钮）。</summary>
	private static bool IsVisualWithinNamedButton(Visual node, string buttonName)
	{
		for (Visual v = node; v != null; v = v.GetVisualParent())
		{
			if (v is Button button && button.Name == buttonName)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>Bug 修复（2026-09-03）：控件从视觉树移除（关闭 git mm 标签页等）时，
	/// 关闭仍打开的子仓筛选 Popup / 历史菜单，并解绑输出覆盖层的窗口级处理器——
	/// 否则宿主窗口持续持有已卸载控件的引用（泄漏）且失活回调操作已卸载控件。</summary>
	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnDetachedFromVisualTree(e);
		if (_lastSubrepoFilterPopup != null)
		{
			if (_lastSubrepoFilterPopup.IsOpen)
			{
				_lastSubrepoFilterPopup.IsOpen = false;
			}
			_lastSubrepoFilterPopup = null;
		}
		if (_lastHistoryMenu != null)
		{
			if (_lastHistoryMenu.IsOpen)
			{
				_lastHistoryMenu.Close();
			}
			_lastHistoryMenu = null;
		}
		DetachOutputOverlayDismissHandlers();
	}

	private bool IsCommandOutputCollapsed()
	{
		return !OutputOverlayBorder.IsVisible;
	}

	private double CommandOutputHeight()
	{
		return _outputOverlayHeight > 0 ? _outputOverlayHeight : 360.0;
	}

		private void RestoreSettings()
		{
			_restoringSettings = true;
			try
			{
				ForkPlusSettings.GitMmSettings settings = ForkPlusSettings.Default.GitMm;
				_workspace.PreferredSubrepoPath = settings.GetActiveSubrepo(_workspace.Path);
				_activeSummaryFilterMode = settings.GetDialogOption(SummaryFilterOptionKey(), null);
				if (_activeSummaryFilterMode == "changed")
				{
					_activeSummaryFilterMode = null;
				}
				string[] visibleSubrepoPaths = settings.GetVisibleSubrepos(_workspace.Path);
				// 旧版也会保存“全部显示”的路径快照，新同步的子仓不应因此被隐藏。
				if (_activeSummaryFilterMode == null && visibleSubrepoPaths is { Length: > 0 }
					&& new HashSet<string>(visibleSubrepoPaths, StringComparer.OrdinalIgnoreCase).SetEquals(settings.GetSubrepoOrder(_workspace.Path)))
				{
					visibleSubrepoPaths = null;
				}
				if (visibleSubrepoPaths != null)
				{
					_visibleSubrepoPaths = new HashSet<string>(visibleSubrepoPaths.Select(NormalizePath).Where((string path) => !string.IsNullOrWhiteSpace(path)), StringComparer.OrdinalIgnoreCase);
					_knownSubrepoPaths = new HashSet<string>(_visibleSubrepoPaths, StringComparer.OrdinalIgnoreCase);
					_hasPersistedVisibleSubrepoFilter = true;
				}
				_outputOverlayHeight = settings.CommandOutputHeight > 0 ? settings.CommandOutputHeight : 360.0;
		_autoHideOutputAfterCommand = settings.CommandOutputCollapsed;
		// v3.11.0：Popup 不需要预设 Height，仅在打开时使用固定尺寸。
			RefreshUploadLinksPanel(settings.GetUploadLinks(_workspace.Path), autoHide: false);
				if (UploadLinksCollapsed())
				{
					HideUploadLinksPanel(save: false);
				}
			}
			finally
			{
				_restoringSettings = false;
			}
			RefreshSubrepos();
		}

		private void SaveSettings()
		{
			if (_restoringSettings)
			{
				return;
			}
			_saveSettingsAction.InvokeWithDelay(null);
		}

		private void SaveSettingsImmediate()
		{
			if (_restoringSettings)
			{
				return;
			}
			string[] workspaces = (ForkPlusSettings.Default.GitMm.Workspaces ?? new string[0])
				.Concat(new string[1] { _workspace.Path })
				.Where((string path) => !string.IsNullOrWhiteSpace(path))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToArray();
			Dictionary<string, string> activeSubrepos = new Dictionary<string, string>(ForkPlusSettings.Default.GitMm.ActiveSubrepos, StringComparer.OrdinalIgnoreCase);
			if (_workspace.SelectedSubrepo?.Path != null)
			{
				activeSubrepos[_workspace.Path] = _workspace.SelectedSubrepo.Path;
			}
			Dictionary<string, string[]> subrepoOrders = new Dictionary<string, string[]>(ForkPlusSettings.Default.GitMm.SubrepoOrders, StringComparer.OrdinalIgnoreCase);
			if (_workspace.Subrepos.Count > 0)
			{
				subrepoOrders[_workspace.Path] = _workspace.Subrepos.Map((GitMmSubrepoItem subrepo) => subrepo.Path);
			}
			Dictionary<string, string[]> visibleSubrepos = new Dictionary<string, string[]>(ForkPlusSettings.Default.GitMm.VisibleSubrepos, StringComparer.OrdinalIgnoreCase);
			if (!_hasPersistedVisibleSubrepoFilter)
			{
				visibleSubrepos.Remove(_workspace.Path);
			}
			else if (_visibleSubrepoPaths != null && _workspace.Subrepos.Count > 0)
			{
				visibleSubrepos[_workspace.Path] = _workspace.Subrepos
					.Where(IsSubrepoVisible)
					.Select((GitMmSubrepoItem subrepo) => subrepo.Path)
					.ToArray();
			}
			ForkPlusSettings.Default.GitMm = new ForkPlusSettings.GitMmSettings(
				workspaces,
				_workspace.Path,
				_workspace.SelectedSubrepo?.Path,
				activeSubrepos,
				subrepoOrders,
				visibleSubrepos,
				_autoHideOutputAfterCommand,
			CommandOutputHeight(),
				ForkPlusSettings.Default.GitMm.CommandHistory,
				ForkPlusSettings.Default.GitMm.UploadLinks,
				ForkPlusSettings.Default.GitMm.UploadLinksByWorkspace,
				ForkPlusSettings.Default.GitMm.SyncJobs,
				ForkPlusSettings.Default.GitMm.StartBranch,
				ForkPlusSettings.Default.GitMm.InitUrl,
				ForkPlusSettings.Default.GitMm.InitManifest,
				ForkPlusSettings.Default.GitMm.InitBranch,
				ForkPlusSettings.Default.GitMm.InitGroup,
				SaveSummaryFilterMode(ForkPlusSettings.Default.GitMm.DialogOptions));
			ForkPlusSettings.Default.Save();
		}

		private Dictionary<string, string> SaveSummaryFilterMode(Dictionary<string, string> existingOptions)
		{
			Dictionary<string, string> dialogOptions = new Dictionary<string, string>(existingOptions, StringComparer.OrdinalIgnoreCase);
			string key = SummaryFilterOptionKey();
			if (string.IsNullOrWhiteSpace(_activeSummaryFilterMode))
			{
				dialogOptions.Remove(key);
			}
			else
			{
				dialogOptions[key] = _activeSummaryFilterMode;
			}
			return dialogOptions;
		}

		private string SummaryFilterOptionKey()
		{
			return "summaryFilter:" + (NormalizePath(_workspace.Path) ?? _workspace.Path ?? "");
		}

		private bool UploadLinksCollapsed()
		{
			return string.Equals(ForkPlusSettings.Default.GitMm.GetDialogOption(UploadLinksCollapsedOptionKey(), "false"), "true", StringComparison.OrdinalIgnoreCase);
		}

		private void SaveUploadLinksCollapsed(bool isCollapsed)
		{
			ForkPlusSettings.GitMmSettings settings = ForkPlusSettings.Default.GitMm;
			Dictionary<string, string> dialogOptions = new Dictionary<string, string>(settings.DialogOptions, StringComparer.OrdinalIgnoreCase);
			dialogOptions[UploadLinksCollapsedOptionKey()] = isCollapsed ? "true" : "false";
			ForkPlusSettings.Default.GitMm = new ForkPlusSettings.GitMmSettings(
				settings.Workspaces,
				settings.ActiveWorkspace,
				settings.ActiveSubrepo,
				settings.ActiveSubrepos,
				settings.SubrepoOrders,
				settings.VisibleSubrepos,
				settings.CommandOutputCollapsed,
				settings.CommandOutputHeight,
				settings.CommandHistory,
				settings.UploadLinks,
				settings.UploadLinksByWorkspace,
				settings.SyncJobs,
				settings.StartBranch,
				settings.InitUrl,
				settings.InitManifest,
				settings.InitBranch,
				settings.InitGroup,
				dialogOptions);
			ForkPlusSettings.Default.Save();
		}

		private string UploadLinksCollapsedOptionKey()
		{
			return "uploadLinksCollapsed:" + (NormalizePath(_workspace.Path) ?? _workspace.Path ?? "");
		}

		private void Workspace_PropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == nameof(GitMmWorkspaceItem.SelectedSubrepo))
			{
				SaveSettings();
			}
		}

		private void RepositoryNameChanged(object sender, EventArgs<string> e)
		{
			foreach (TabItem tabItem in SubreposTabControl.Items.OfType<TabItem>())
			{
				if (tabItem.Tag is GitMmSubrepoItem subrepo && IsSamePath(subrepo.Path, e.Value))
				{
					RefreshSubrepoTabHeader(tabItem, subrepo);
					if (subrepo == _workspace.SelectedSubrepo)
					{
						NotificationCenter.Current.RaiseActiveTabChanged(this, MainWindow.Instance?.TabManager.ActiveTab);
					}
				}
			}
		}

		private void RepositoryColorChanged(object sender, EventArgs<RepositoryManager.Repository> e)
		{
			foreach (TabItem tabItem in SubreposTabControl.Items.OfType<TabItem>())
			{
				if (tabItem.Tag is GitMmSubrepoItem subrepo && IsSamePath(subrepo.Path, e.Value.Path))
				{
					RefreshSubrepoTabHeader(tabItem, subrepo);
					break;
				}
			}
		}

		private bool _rebuildingSubrepoTabs;

		private void SubreposTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (_rebuildingSubrepoTabs || e.Source != SubreposTabControl)
			{
				return;
			}
			if (SubreposTabControl.SelectedItem is TabItem tabItem && tabItem.Tag is GitMmSubrepoItem subrepo)
			{
				// 不调用 CancelStatusRefresh()。
				// RefreshSubrepoRuntimeState 刷新的是所有子仓的 runtime state（tab header 变更数字），
				// 切 tab 不应取消这个全局刷新——否则正在进行的刷新结果会被 _runtimeStateRequestId 守卫丢弃，
				// 导致实例替换后的新 GitMmSubrepoItem 永远停在默认值 0（"变更数量从有到无"）。
				// 新的 RefreshSubrepoRuntimeState 启动时会自动取消旧的（入口调 CancelStatusRefresh）。
				_workspace.SelectedSubrepo = subrepo;
				EnsureSubrepoContent(tabItem, subrepo);
				NotificationCenter.Current.RaiseActiveTabChanged(this, MainWindow.Instance?.TabManager.ActiveTab);
			}
			else
			{
				// v4.0.12：用户点击取消选中当前子仓（SelectedItem→null）→ 同步清空选中引用，
				// 内容区落回"未选中子仓"空状态。此前不清空，空状态判定读过期 SelectedSubrepo
				// 而漏显（内容区空白）。
				_workspace.SelectedSubrepo = null;
			}
			// v4.0.12：选中/取消选中状态落定后再统一重算按钮与两个空状态覆盖层。此前本方法
			// 在最前面调用（读到的是更新前的旧选中态）——取消选中后空状态不出现（空白）、
			// 重新点选同个子仓时空状态残留不消失（见 RefreshCommandButtonStates 注释）。
			RefreshCommandButtonStates();
		}

		private void RebuildSubrepoTabs()
		{
			_rebuildingSubrepoTabs = true;
			try
			{
				BuildVisibleTabs(GetPreferredSubrepoPath());
			}
			finally
			{
				_rebuildingSubrepoTabs = false;
			}
			RefreshCommandButtonStates();
		}

		private void BuildVisibleTabs(string preferredSubrepoPath)
		{
			SubreposTabControl.Items.Clear();
			TabItem tabToSelect = null;
			var visible = _workspace.Subrepos.Where(IsSubrepoVisible).ToArray();
			var manager = RepositoryManager.Instance;
			var previous = manager.Repositories;
			manager.AddRepositories(visible.Select(item => item.Path).ToArray());
			if (manager.Repositories != previous)
			{
				manager.Save();
			}
			foreach (GitMmSubrepoItem subrepo in visible)
			{
				TabItem tabItem = global::ForkPlus.UI.WpfCompat.ToolTipCompat.WithTip(new TabItem
			{
				Header = CreateSubrepoTabHeader(subrepo),				Content = CreateSubrepoPlaceholder(subrepo),				Tag = subrepo,				ContextMenu = CreateSubrepoTabContextMenu(subrepo),				HorizontalContentAlignment = HorizontalAlignment.Stretch,				VerticalContentAlignment = VerticalAlignment.Stretch
			},subrepo.Path);
			// Migration note：WPF TabItem.AllowDrop = true → Avalonia 附加属性 DragDrop.SetAllowDrop。
			global::Avalonia.Input.DragDrop.SetAllowDrop(tabItem, true);
			// Migration note：WPF element.Drop += handler → Avalonia DragDrop.AddDropHandler。
			global::Avalonia.Input.DragDrop.AddDropHandler(tabItem, SubrepoTabItem_Drop);
			// 修复（2026-09-10，坑2"press 记录失效→拖拽发不起"，与 ClosableTabItem 同款）：
			// WPF 原版是 PreviewMouseLeftButtonDown/PreviewMouseMove/PreviewMouseUp（Tunnel 阶段，
			// 先于 TabItem 基类选中处理），迁移时被搬成了 CLR += 实例订阅（Direct 策略）——
			// Avalonia 12 的 TabItem class handler（选中处理，等价 WPF TabItem.OnMouseLeftButtonDown
			// 的 e.Handled=true）先于实例订阅执行并把事件标记 Handled，实例订阅
			//（handledEventsToo=false）永不触发（E2e29 实证：dragDiag[session=0]——press 处理器
			// 一次都没跑，拖拽永不发起）。还原 Tunnel 语义（AddHandler 显式指定路由策略）。
			tabItem.AddHandler(InputElement.PointerPressedEvent, SubrepoTabItem_PreviewMouseDown, RoutingStrategies.Tunnel);
			tabItem.AddHandler(InputElement.PointerMovedEvent, SubrepoTabItem_PreviewMouseMove, RoutingStrategies.Tunnel);
			tabItem.AddHandler(InputElement.PointerReleasedEvent, SubrepoTabItem_PreviewMouseUp, RoutingStrategies.Tunnel);
				SubreposTabControl.Items.Add(tabItem);
				if (IsSamePath(subrepo.Path, preferredSubrepoPath))
				{
					tabToSelect = tabItem;
				}
			}
			if (tabToSelect == null && SubreposTabControl.Items.Count > 0)
			{
				tabToSelect = SubreposTabControl.Items[0] as TabItem;
			}
			if (tabToSelect != null && tabToSelect.Tag is GitMmSubrepoItem selectedSubrepo)
			{
				SubreposTabControl.SelectedItem = tabToSelect;
				_workspace.SelectedSubrepo = selectedSubrepo;
				EnsureSubrepoContent(tabToSelect, selectedSubrepo);
				NotificationCenter.Current.RaiseActiveTabChanged(this, MainWindow.Instance?.TabManager.ActiveTab);
			}
			else
			{
				_workspace.SelectedSubrepo = null;
				NotificationCenter.Current.RaiseActiveTabChanged(this, MainWindow.Instance?.TabManager.ActiveTab);
			}
			UpdateSubrepoTabWidths();
		}

		private void UpdateSubrepoTabWidths()
		{
			int tabCount = SubreposTabControl.Items.Count;
			if (tabCount <= 0)
			{
				return;
			}
			double availableWidth = SubreposTabControl.Bounds.Width;
			if (availableWidth <= 0.0)
			{
				return;
			}
			double tabWidth = Math.Max(SubrepoTabMinWidth, Math.Floor(availableWidth / tabCount));
			foreach (TabItem tabItem in SubreposTabControl.Items.OfType<TabItem>())
			{
				tabItem.MinWidth = SubrepoTabMinWidth;
				tabItem.Width = tabWidth;
			}
		}

		private void EnsureVisibleSubrepos()
		{
			HashSet<string> currentPaths = new HashSet<string>(_workspace.Subrepos
				.Select((GitMmSubrepoItem subrepo) => subrepo.NormalizedPath)
				.Where((string path) => !string.IsNullOrWhiteSpace(path)), StringComparer.OrdinalIgnoreCase);
			HashSet<string> visibleSubrepoPaths = _visibleSubrepoPaths;
			if (visibleSubrepoPaths == null)
			{
				_visibleSubrepoPaths = new HashSet<string>(currentPaths, StringComparer.OrdinalIgnoreCase);
				_knownSubrepoPaths = currentPaths;
				return;
			}
			visibleSubrepoPaths.RemoveWhere((string path) => !currentPaths.Contains(path));
			if (!_hasPersistedVisibleSubrepoFilter)
			{
				foreach (string path in currentPaths)
				{
					if (!_knownSubrepoPaths.Contains(path))
					{
						visibleSubrepoPaths.Add(path);
					}
				}
			}
			_knownSubrepoPaths = currentPaths;
		}

		private bool IsSubrepoVisible(GitMmSubrepoItem subrepo)
		{
			string path = subrepo.NormalizedPath;
			return path != null && (_visibleSubrepoPaths == null || _visibleSubrepoPaths.Contains(path));
		}

		private void SetSubrepoVisible(GitMmSubrepoItem subrepo, bool isVisible)
		{
			if (_visibleSubrepoPaths == null)
			{
				EnsureVisibleSubrepos();
			}
			string path = subrepo.NormalizedPath;
			if (path == null)
			{
				return;
			}
			if (isVisible)
			{
				_visibleSubrepoPaths.Add(path);
			}
			else
			{
				_visibleSubrepoPaths.Remove(path);
			}
			_hasPersistedVisibleSubrepoFilter = _visibleSubrepoPaths.Count != _knownSubrepoPaths.Count;
		}

		private void SubrepoFilterButton_Click(object sender, RoutedEventArgs e)
	{
		// Bug 修复（2026-09-03，"已加载 ××/×× 弹窗失焦不消失、堆积后崩溃"）：
		// WPF 原版 StaysOpen=false 的 Popup 在窗口失活时自动关闭；迁移版只有
		// IsLightDismissEnabled（仅覆盖窗口内按压），切应用/点其他窗口后旧 Popup
		// 一直悬浮，再次点击按钮又 new 一个 → 反复打开不断堆积（每个 Popup 一个
		// 平台浮层窗口，用户报告"弹出来多了软件还会崩溃"）。重开前先关上一个。
		if (_lastSubrepoFilterPopup != null && _lastSubrepoFilterPopup.IsOpen)
		{
			_lastSubrepoFilterPopup.IsOpen = false;
		}
		// Bug 修复（toggle 语义）：本次点击的按压若刚通过 light dismiss 关掉了弹窗
		// （WPF 下该点击被 Popup 捕获吞掉、只关不开），则不再重开——按钮表现为
		// 开→关的切换，而不是关了又开。300ms 阈值远小于人手点击按压到抬起的间隔，
		// 不会误吞独立的下一次点击。
		DateTime? subrepoFilterClosedAt = _subrepoFilterClosedAtUtc;
		_subrepoFilterClosedAtUtc = null;
		if (subrepoFilterClosedAt.HasValue
			&& (DateTime.UtcNow - subrepoFilterClosedAt.Value).TotalMilliseconds < 300.0)
		{
			return;
		}
		EnsureVisibleSubrepos();
		Popup popup = new Popup
		{
			PlacementTarget = SubrepoFilterButton,
			Placement = PlacementMode.Bottom,
			// Migration note：WPF Popup.StaysOpen = false（点击外部关闭）→ Avalonia IsLightDismissEnabled = true。
			IsLightDismissEnabled = true
			// Migration note：WPF Popup.AllowsTransparency = true 在 Avalonia 无对应属性
			//（Popup 永远独立分层渲染，默认支持透明），已移除。
		};
		// 本轮25 修复（真机 bug：点击"已展示 ××/××"无反应 + 弹出内容残缺）：
		// 孤立 Popup（不在逻辑树中）打开走"目标窗口 OverlayLayer/平台 IPopupImpl"的
		// 兜底路径，一旦失败抛 InvalidOperationException（被全局 UnhandledException
		// 记日志吞掉 → 点击看起来毫无反应）；同时孤立子控件的资源解析（BackgroundBrush/
		// BorderBrush/StageAllIcon 等主题资源）不可靠 → 弹出内容无背景无边框（"残缺"）。
		// 挂进 RootGrid（Popup 不占布局空间）后走正常路径：资源沿逻辑树解析、
		// 平台 popup 按主窗口创建，关闭时移除避免泄漏。
		RootGrid.Children.Add(popup);
		popup.Closed += delegate
		{
			RootGrid.Children.Remove(popup);
			if (ReferenceEquals(_lastSubrepoFilterPopup, popup))
			{
				_lastSubrepoFilterPopup = null;
			}
			// 记录关闭时刻：供 SubrepoFilterButton_Click 的 toggle 守卫判断
			// "本次点击的按压是否刚关掉了弹窗"（见字段注释）。
			_subrepoFilterClosedAtUtc = DateTime.UtcNow;
		};
		// Bug 修复（失焦消失）：挂钩宿主窗口 Deactivated → 立即关闭（对齐 WPF
		// StaysOpen=false 的失活关闭语义）；Closed 时解绑防泄漏。
		Window subrepoPopupOwnerWindow = TopLevel.GetTopLevel(this) as Window;
		if (subrepoPopupOwnerWindow != null)
		{
			EventHandler subrepoPopupOwnerDeactivated = delegate
			{
				popup.IsOpen = false;
			};
			subrepoPopupOwnerWindow.Deactivated += subrepoPopupOwnerDeactivated;
			popup.Closed += delegate
			{
				subrepoPopupOwnerWindow.Deactivated -= subrepoPopupOwnerDeactivated;
			};
		}
		_lastSubrepoFilterPopup = popup;
			StackPanel itemsPanel = new StackPanel();
			TextBox searchTextBox = global::ForkPlus.UI.WpfCompat.ToolTipCompat.WithTip(new TextBox
			{
				Width = 210.0,				Height = 30.0,				Margin = new Thickness(8.0),				Padding = new Thickness(6.0, 4.0, 6.0, 4.0)			},Translate("Search repositories")
);
			CheckBox nonDefaultBranchCheckBox = CreateSubrepoQuickFilterCheckBox(Translate("Non-default branch"), _filterNonDefaultBranchOnly);
			CheckBox failedOnlyCheckBox = CreateSubrepoQuickFilterCheckBox(Translate("Failed repositories"), _filterFailedOnly);
			Button showAllButton = CreateSubrepoFilterIconButton("StageAllIcon", Translate("Show all repositories"), new Thickness(0.0, 8.0, 8.0, 8.0));
			showAllButton.Click += delegate
			{
				_activeSummaryFilterMode = null;
				EnsureVisibleSubrepos();
				_visibleSubrepoPaths.UnionWith(_knownSubrepoPaths);
				_hasPersistedVisibleSubrepoFilter = false;
				RebuildSubrepoTabs();
				RefreshSubreposTitle();
				SaveSettings();
				RefreshSubrepoFilterMenuItems(itemsPanel, searchTextBox.Text);
			};
			Button invertSelectionButton = CreateSubrepoFilterIconButton("SwapIcon", Translate("Invert repository selection"), new Thickness(0.0, 8.0, 4.0, 8.0));
			invertSelectionButton.Click += delegate
			{
				_activeSummaryFilterMode = null;
				EnsureVisibleSubrepos();
				_visibleSubrepoPaths.SymmetricExceptWith(_knownSubrepoPaths);
				_hasPersistedVisibleSubrepoFilter = !_visibleSubrepoPaths.SetEquals(_knownSubrepoPaths);
				RebuildSubrepoTabs();
				RefreshSubreposTitle();
				SaveSettings();
				RefreshSubrepoFilterMenuItems(itemsPanel, searchTextBox.Text);
			};
			DockPanel searchPanel = new DockPanel();
			DockPanel.SetDock(showAllButton, Dock.Right);
			DockPanel.SetDock(invertSelectionButton, Dock.Right);
			searchPanel.Children.Add(showAllButton);
			searchPanel.Children.Add(invertSelectionButton);
			searchPanel.Children.Add(searchTextBox);
			StackPanel quickFiltersPanel = new StackPanel
			{
				Margin = new Thickness(8.0, 0.0, 8.0, 8.0)
			};
			quickFiltersPanel.Children.Add(nonDefaultBranchCheckBox);
			quickFiltersPanel.Children.Add(failedOnlyCheckBox);
			global::ForkPlus.UI.WpfCompat.Events.AddChecked(nonDefaultBranchCheckBox,delegate
			{
				_filterNonDefaultBranchOnly = true;
				_activeSummaryFilterMode = "nonDefault";
				TryApplySummaryFilterMode("nonDefault", save: true);
				RefreshSubrepoFilterMenuItems(itemsPanel, searchTextBox.Text);
			});
			global::ForkPlus.UI.WpfCompat.Events.AddUnchecked(nonDefaultBranchCheckBox,delegate
			{
				_filterNonDefaultBranchOnly = false;
				if (_activeSummaryFilterMode == "nonDefault")
				{
					_activeSummaryFilterMode = null;
				}
				RefreshSubrepoFilterMenuItems(itemsPanel, searchTextBox.Text);
				SaveSettings();
			});
			global::ForkPlus.UI.WpfCompat.Events.AddChecked(failedOnlyCheckBox,delegate { _filterFailedOnly = true; RefreshSubrepoFilterMenuItems(itemsPanel, searchTextBox.Text); });
			global::ForkPlus.UI.WpfCompat.Events.AddUnchecked(failedOnlyCheckBox,delegate { _filterFailedOnly = false; RefreshSubrepoFilterMenuItems(itemsPanel, searchTextBox.Text); });
			Border popupContent = new Border
			{
				Child = new StackPanel
				{
					Children =
					{
						searchPanel,
						quickFiltersPanel,
						new Separator(),
						new ScrollViewer
						{
							MaxHeight = 360.0,
							VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
							Content = itemsPanel
						}
					}
				},
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(0.0)
			};
			popupContent.SetResourceReference(Border.BackgroundProperty, "BackgroundBrush");
			popupContent.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
			popup.Child = popupContent;
			searchTextBox.TextChanged += delegate
			{
				RefreshSubrepoFilterMenuItems(itemsPanel, searchTextBox.Text);
			};
			popup.Opened += delegate
			{
				searchTextBox.Focus();
			};
			RefreshSubrepoFilterMenuItems(itemsPanel, "");
			popup.IsOpen = true;
		}

		private static CheckBox CreateSubrepoQuickFilterCheckBox(string text, bool isChecked)
		{
			return new CheckBox
			{
				Content = text,
				IsChecked = isChecked,
				Margin = new Thickness(0.0, 2.0, 0.0, 2.0)
			};
		}

		private static Button CreateSubrepoFilterIconButton(string iconResourceKey, string tooltip, Thickness margin)
		{
			Image image = new Image
			{
				Width = 16.0,
				Height = 16.0,
				VerticalAlignment = VerticalAlignment.Center
			};
			image.SetResourceReference(Image.SourceProperty, iconResourceKey);
			return global::ForkPlus.UI.WpfCompat.StyleCompat.WithStyle(global::ForkPlus.UI.WpfCompat.ToolTipCompat.WithTip(new Button
			{
				Content = image,				Width = 28.0,				Height = 30.0,				Margin = margin,				Padding = new Thickness(4.0)			},tooltip),global::ForkPlus.UI.Theme.TransparentButtonStyle
);
		}

		private void RefreshSubrepoFilterMenuItems(StackPanel itemsPanel, string filterText)
		{
			itemsPanel.Children.Clear();
			foreach (GitMmSubrepoItem subrepo in FilterSubrepos(filterText))
			{
				CheckBox checkBox = global::ForkPlus.UI.WpfCompat.ToolTipCompat.WithTip(new CheckBox
				{
					Content = new TextBlock
					{
						Text = subrepo.DisplayName
					},					IsChecked = IsSubrepoVisible(subrepo),					Margin = new Thickness(8.0, 3.0, 8.0, 3.0)
				},subrepo.Path);
				global::ForkPlus.UI.WpfCompat.Events.AddChecked(checkBox,delegate
				{
					_activeSummaryFilterMode = null;
					SetSubrepoVisible(subrepo, isVisible: true);
					RebuildSubrepoTabs();
					RefreshSubreposTitle();
					SaveSettings();
				});
				global::ForkPlus.UI.WpfCompat.Events.AddUnchecked(checkBox,delegate
				{
					_activeSummaryFilterMode = null;
					SetSubrepoVisible(subrepo, isVisible: false);
					RebuildSubrepoTabs();
					RefreshSubreposTitle();
					SaveSettings();
				});
				itemsPanel.Children.Add(checkBox);
			}
		}

		private IEnumerable<GitMmSubrepoItem> FilterSubrepos(string filterText)
		{
			IEnumerable<GitMmSubrepoItem> subrepos = _workspace.Subrepos;
			if (_filterNonDefaultBranchOnly)
			{
				subrepos = subrepos.Where((GitMmSubrepoItem subrepo) => subrepo.IsNonDefaultBranch);
			}
			if (_filterFailedOnly)
			{
				subrepos = subrepos.Where((GitMmSubrepoItem subrepo) => subrepo.CommandState == GitMmSubrepoCommandState.Failed);
			}
			if (string.IsNullOrWhiteSpace(filterText))
			{
				return subrepos;
			}
			return subrepos.Where(delegate(GitMmSubrepoItem subrepo)
			{
				return subrepo.DisplayName.IndexOf(filterText, StringComparison.OrdinalIgnoreCase) >= 0
					|| subrepo.Path.IndexOf(filterText, StringComparison.OrdinalIgnoreCase) >= 0;
			});
		}

		private void EnsureSubrepoContent(TabItem tabItem, GitMmSubrepoItem subrepo)
		{
			// 记录调用前控件是否已加载：首次创建走 CreateRepositoryContent（内部自带一次完整刷新），
			// 切回"已加载过"的子仓则需要补一次状态刷新，见下方注释。
			bool alreadyLoaded = subrepo.RepositoryControl is RepositoryUserControl;
			if (subrepo.RepositoryControl == null)
			{
				subrepo.RepositoryControl = CreateRepositoryContent(subrepo.Path);
			}
			if (tabItem.Content != subrepo.RepositoryControl)
			{
				tabItem.Content = subrepo.RepositoryControl;
			}
			if (alreadyLoaded)
			{
				// Bug 修复：切回已加载的子仓时必须刷新其 Status。
				// 之前这里只把旧控件重新挂回 Tab，子仓的 RepositoryStatus 停留在它上次
				// 作为活动仓时的旧数据，表现为"git mm 子仓感知不到文件变化"——
				// 单仓没有此问题，因为 TabManager.TabControl_SelectedTabItemChanged 会在
				// 切换标签后调用 value.Refresh()（ClosableTabItem.Refresh → InvalidateAndRefresh），
				// 而 git mm 内部切换子仓不经过该路径。用户切去外部工具（如小乌龟）再切回来时
				// Window_Activated → RefreshActiveCommitViewStatus 刷新了 Status，变化才显示出来。
				// 这里对齐单仓行为：切回即刷新（只刷 Status，优先 CommitViewMode，轻量且够用）。
				RefreshSubrepoRepositoryStatus(subrepo);
			}
			RefreshSubrepoSummary();
		}

		private static void RefreshSubrepoRepositoryStatus(GitMmSubrepoItem subrepo)
		{
			if (!(subrepo.RepositoryControl is RepositoryUserControl repositoryUserControl))
			{
				return;
			}
			if (repositoryUserControl.ViewMode == RepositoryViewMode.CommitViewMode)
			{
				repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
			}
			else
			{
				repositoryUserControl.InvalidateAndRefresh(SubDomain.Status);
			}
		}

		private static global::Avalonia.Controls.Control CreateSubrepoPlaceholder(GitMmSubrepoItem subrepo)
		{
			return new TextBlock
			{
				Text = subrepo.DisplayName,
				Margin = new Thickness(10.0),
				Foreground = Application.Current.TryFindResource("SecondaryLabelBrush") as Brush
			};
		}

		private void SubreposTabControl_PreviewMouseWheel(object sender, global::Avalonia.Input.PointerWheelEventArgs e)
		{
			ScrollViewer scrollViewer = FindVisualChild<ScrollViewer>(SubreposTabControl);
		// Migration note：WPF ScrollViewer.ScrollableWidth → Avalonia 的 Extent.Width - Viewport.Width。
		if (scrollViewer == null || scrollViewer.Extent.Width - scrollViewer.Viewport.Width <= 0.0)
		{
			return;
		}
		// Migration note：Avalonia PointerWheelEventArgs.Delta 是 Vector（WPF 是 double），取 Y 分量
		//（滚轮向上为正，原 WPF 语义是 offset - Delta，即向上滚向左滚动）。
		scrollViewer.ScrollToHorizontalOffsetCompat(scrollViewer.Offset.X - e.Delta.Y);
		e.Handled = true;
		}

		[Null]
		private string GetPreferredSubrepoPath()
		{
			return _workspace.SelectedSubrepo?.Path
				?? ForkPlusSettings.Default.GitMm.GetActiveSubrepo(_workspace.Path)
				?? _workspace.PreferredSubrepoPath;
		}

		private void SubrepoTabItem_PreviewMouseDown(object sender, global::Avalonia.Input.PointerPressedEventArgs e)
	{
		_subrepoTabDragItem = null;
		// 坑1修复（2026-09-10）：每次手势开始先清旧记录（见 _subrepoTabLastPressArgs 字段注释）。
		_subrepoTabLastPressArgs = null;
		// Migration note：WPF MouseButtonEventArgs.LeftButton == MouseButtonState.Pressed →
		// Avalonia 用 GetCurrentPoint(null).Properties.IsLeftButtonPressed 判断。
		if (e.GetCurrentPoint(null).Properties.IsLeftButtonPressed && sender is TabItem tabItem && IsFromSubrepoTabHeader(tabItem, e.Source as global::Avalonia.AvaloniaObject))
		{
			_tabDragStartPoint = e.GetPosition(null);
			_subrepoTabDragItem = tabItem;
			// 坑1修复：存本手势按下参数，move 超阈值后经 press 重载一次发起（无需两段式）。
			_subrepoTabLastPressArgs = e;
		}
	}

	private void SubrepoTabItem_PreviewMouseMove(object sender, global::Avalonia.Input.PointerEventArgs e)
	{
		// Migration note：WPF Mouse.PrimaryDevice.LeftButton（全局按键状态）在 Avalonia 无对应，
		// 改为从当前指针事件读取左键状态。
		if (!e.GetCurrentPoint(null).Properties.IsLeftButtonPressed || !(sender is TabItem tabItem))
		{
			return;
		}
			if (_subrepoTabDragItem != tabItem)
			{
				return;
			}
			Point currentPoint = e.GetPosition(null);
			if (Math.Abs(_tabDragStartPoint.X - currentPoint.X) < SystemParameters.MinimumHorizontalDragDistance
				&& Math.Abs(_tabDragStartPoint.Y - currentPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
			{
				return;
			}
			try
			{
				// 修复（2026-09-10，"git mm 子仓标签现在不能拖动"）：上一轮只改了落点读取（GetData("ForkPlusItem")），
				// 漏改拖拽发起——DoDragDrop 仍把 WeakReference<TabItem> 直接传入，ToTransfer 的 default
				// 分支把它 ToString 成类型名字符串，落点拿不回原对象，重排不执行。改用 WpfDataObject.SetData
				// 进进程内直通表（RuntimePayload）保留原始对象引用，与主窗口 ClosableTabItem 同款做法。
				// 修复（2026-09-10，坑1"首次拖拽不生效"）：改走 DragDropLauncher.DoDragDrop(press,...) 重载，
			// 用本手势按下的 PointerPressedEventArgs 直接发起——子仓 tab 频繁 RebuildSubrepoTabs 重建，
			// 新实例走旧 DoDragDrop(source,...) 首次手势必被吞。finally 置空防止同一手势重复发起
			//（_subrepoTabDragItem 状态机已有同款防线，双保险）。
			WpfDataObject dataObject = new WpfDataObject();
			dataObject.SetData("ForkPlusItem", new WeakReference<TabItem>(tabItem));
			global::ForkPlus.UI.WpfCompat.DragDropLauncher.DoDragDrop(_subrepoTabLastPressArgs, dataObject, DragDropEffects.Move);
		}
		finally
		{
			_subrepoTabDragItem = null;
			_subrepoTabLastPressArgs = null;
		}
	}

		// Migration note：WPF 版签名是 (object, PointerPressedEventArgs)，与 Avalonia 的
	// PointerReleased（EventHandler<PointerReleasedEventArgs>）不匹配，改为对应的释放事件参数。
	private void SubrepoTabItem_PreviewMouseUp(object sender, global::Avalonia.Input.PointerReleasedEventArgs e)
	{
		_subrepoTabDragItem = null;
	}

	private void SubrepoTabItem_Drop(object sender, DragEventArgs e)
		{
		// 修复（2026-09-10）：落点原先用 GetData(typeof(WeakReference<TabItem>))——WpfDataObject
		// 只支持 typeof(string) 的 Type 读取，其余 Type 恒返回 null。拖拽数据经 WpfDataObject.SetData
		// 存进进程内直通表（RuntimePayload），用字符串格式名 "ForkPlusItem" 读取才能拿回原对象。
		if (!(sender is TabItem targetTabItem) || !(e.WpfData().GetData("ForkPlusItem") is WeakReference<TabItem> weakReference) || !weakReference.TryGetTarget(out var draggedTabItem))
		{
			return;
		}
			if (!IsFromSubrepoTabHeader(targetTabItem, e.Source as global::Avalonia.AvaloniaObject) && e.GetPosition(targetTabItem).Y > targetTabItem.Bounds.Height)
			{
				return;
			}
			if (draggedTabItem == targetTabItem)
			{
				return;
			}
			int oldIndex = SubreposTabControl.Items.IndexOf(draggedTabItem);
			int newIndex = SubreposTabControl.Items.IndexOf(targetTabItem);
			if (oldIndex < 0 || newIndex < 0)
			{
				return;
			}
			if (e.GetPosition(targetTabItem).X > targetTabItem.Bounds.Width / 2.0)
			{
				newIndex++;
			}
			if (oldIndex < newIndex)
			{
				newIndex--;
			}
			newIndex = Math.Max(0, Math.Min(SubreposTabControl.Items.Count - 1, newIndex));
			if (oldIndex == newIndex)
			{
				return;
			}
			SubreposTabControl.Items.Remove(draggedTabItem);
			SubreposTabControl.Items.Insert(newIndex, draggedTabItem);
			SubreposTabControl.SelectedItem = draggedTabItem;
			SaveSubrepoOrder();
			e.Handled = true;
		}

		private static bool IsFromSubrepoTabHeader(TabItem tabItem, global::Avalonia.AvaloniaObject source)
	{
		// 修复（2026-09-10，"按住子仓标签空白处拖不动"）：原判定只查 source 祖先链上是否有
		// tabItem.Header 对象——按下在 header 内容元素（标题/图标）上成立，但按在 header 空白
		// 区域时命中元素是 TabItem 模板的 Grid/Border（Header 的视觉祖先而非后代），判定为
		// false → 拖拽永不发起。TabItem 在标签条上的视觉子树本身就是 header 区域，补一条
		// "source 祖先链含该 TabItem" 的等价判定，整个标签（含空白处）都能起拖。
		if (tabItem == null)
		{
			return false;
		}
		global::Avalonia.AvaloniaObject header = tabItem.Header as global::Avalonia.AvaloniaObject;
		for (global::Avalonia.AvaloniaObject current = source; current != null; current = GetParentObject(current))
		{
			if (current == header || current == tabItem)
			{
				return true;
			}
		}
		return false;
	}

		[Null]
	private static global::Avalonia.AvaloniaObject GetParentObject(global::Avalonia.AvaloniaObject source)
	{
		if (source == null)
		{
			return null;
		}
		// Migration note：WPF 区分 ContentElement（ContentOperations.GetParent）/ Visual / Visual3D，
		// Avalonia 没有 ContentElement 与 ContentOperations，也没有 Visual3D；
		// 统一走 Visual 的视觉父级，非 Visual 时退化读逻辑树 Parent。
		if (source is global::Avalonia.Visual visual)
		{
			return global::Avalonia.VisualTree.VisualExtensions.GetVisualParent(visual);
		}
		if (source is global::Avalonia.StyledElement styledElement)
		{
			return styledElement.Parent;
		}
		return null;
	}

		private void SaveSubrepoOrder()
		{
			List<GitMmSubrepoItem> reorderedSubrepos = SubreposTabControl.Items.OfType<TabItem>()
				.Select((TabItem item) => item.Tag as GitMmSubrepoItem)
				.Where((GitMmSubrepoItem item) => item != null)
				.ToList();
			_workspace.ReorderVisibleSubrepos(reorderedSubrepos);
			SaveSettings();
		}

		private static global::Avalonia.Controls.Control CreateSubrepoTabHeader(GitMmSubrepoItem subrepo)
		{
			DockPanel panel = new DockPanel
			{
				LastChildFill = true
			};
			Ellipse colorEllipse = new Ellipse
			{
				Width = 8.0,
				Height = 8.0,
				Margin = new Thickness(0.0, 0.0, 6.0, -2.0),
				VerticalAlignment = VerticalAlignment.Center,
				StrokeThickness = 2.0,
				Tag = "ColorEllipse"
			};
			DockPanel.SetDock(colorEllipse, Dock.Left);
			panel.Children.Add(colorEllipse);
			StackPanel statusPanel = new StackPanel
			{
				Height = 22.0,
				Margin = new Thickness(6.0, 2.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center,
				Orientation = Orientation.Horizontal,
				Tag = "StatusIcons"
			};
			DockPanel.SetDock(statusPanel, Dock.Right);
			panel.Children.Add(statusPanel);
			panel.Children.Add(new EditableTextBlock
			{
				Height = 22.0,
				Padding = new Thickness(0.0, 2.0, 0.0, 2.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				MaxWidth = 240.0,
				Tag = "Title"
			});
			RefreshSubrepoTabHeader(panel, subrepo);
			return panel;
		}

		private ContextMenu CreateSubrepoTabContextMenu(GitMmSubrepoItem subrepo)
		{
			// Defer the command tree and color picker until the tab is actually right-clicked.
			var contextMenu = new ContextMenu();
			void Populate()
			{
				if (contextMenu.Items.Count == 0) PopulateSubrepoMenu(contextMenu, subrepo);
			}
			contextMenu.Opening += (_, _) => Populate();
			contextMenu.Opened += (_, _) => Populate();
			global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AttachAutoDismiss(contextMenu, SubreposTabControl);
			return contextMenu;
		}

		private void PopulateSubrepoMenu(ContextMenu contextMenu, GitMmSubrepoItem subrepo)
		{
			MenuItem openStandaloneMenuItem = new MenuItem
			{
				Header = PreferencesLocalization.MenuHeader("Open as Standalone Repository")
			};
			openStandaloneMenuItem.Click += delegate
			{
				MainWindow.Instance?.TabManager?.OpenRepository(subrepo.Path);
			};
			contextMenu.Items.Add(openStandaloneMenuItem);
			contextMenu.Items.Add(new Separator());
			MenuItem renameMenuItem = new MenuItem
			{
				Header = PreferencesLocalization.MenuHeader("Rename")
			};
			renameMenuItem.Click += delegate
			{
				TabItem tabItem = SubreposTabControl.Items.OfType<TabItem>().FirstOrDefault((TabItem item) => item.Tag == subrepo);
				EditableTextBlock editableTextBlock = FindSubrepoHeaderTitle(tabItem);
				if (editableTextBlock != null)
				{
					editableTextBlock.ShowEditor(subrepo.BaseDisplayName, delegate(bool success, string newName)
					{
						editableTextBlock.HideEditor();
						if (success)
						{
							RenameSubrepo(subrepo, newName);
						}
					});
				}
			};
			contextMenu.Items.Add(renameMenuItem);
			MenuItem hideMenuItem = new MenuItem
			{
				Header = PreferencesLocalization.MenuHeader("Hide")
			};
			hideMenuItem.Click += delegate
			{
				SetSubrepoVisible(subrepo, isVisible: false);
				RebuildSubrepoTabs();
				RefreshSubreposTitle();
				SaveSettings();
			};
			contextMenu.Items.Add(hideMenuItem);
			contextMenu.Items.Add(new Separator());
			contextMenu.Items.Add(CreateSubrepoColorsMenuItem(subrepo));
			RepositoryTrashWindow.AddMenu(contextMenu, WorkspacePath, workspace: true);
		}

		private static Control CreateSubrepoColorsMenuItem(GitMmSubrepoItem subrepo)
		{
			RepositoryManager.Repository repository = EnsureRepositoryManagerEntry(subrepo.Path);
			return global::ForkPlus.UI.WpfCompat.StyleCompat.WithStyle(new MenuItem
			{
				Header = new RepositoryColorsUserControl(repository)			},global::ForkPlus.UI.Theme.CustomContentMenuItemStyle
);
		}

		private void RenameSubrepo(GitMmSubrepoItem subrepo, string newName)
		{
			if (string.IsNullOrWhiteSpace(newName))
			{
				return;
			}
			RepositoryManager.Instance.RenameRepository(subrepo.Path, newName);
			RepositoryManager.Instance.Save();
			NotificationCenter.Current.RaiseRepositoryNameChanged(this, PathHelper.Normalize(subrepo.Path));
		}

		private static void RefreshSubrepoTabHeader(TabItem tabItem, GitMmSubrepoItem subrepo)
		{
			if (tabItem.Header is DockPanel panel)
			{
				RefreshSubrepoTabHeader(panel, subrepo);
			}
			else
			{
				tabItem.Header = CreateSubrepoTabHeader(subrepo);
			}
		}

		private static void RefreshSubrepoTabHeader(DockPanel panel, GitMmSubrepoItem subrepo)
		{
			EditableTextBlock title = panel.Children.OfType<EditableTextBlock>().FirstOrDefault();
			if (title != null)
			{
				title.Value = subrepo.DisplayName;
				title.FontWeight = subrepo.IsRootRepository ? FontWeights.Bold : FontWeights.Normal;
			}
			Ellipse colorEllipse = panel.Children.OfType<Ellipse>().FirstOrDefault();
		if (colorEllipse != null)
		{
			SolidColorBrush brush = RepositoryColorsUserControl.GetBrush(EnsureRepositoryManagerEntry(subrepo.Path).Color);
			// Migration note：Brushes.* 在 Avalonia 12 返回 IImmutableSolidColorBrush，不能与
			// SolidColorBrush 直接做 ?? 运算，改用 IBrush 变量承接（Stroke/Fill 均接受 IBrush）。
			global::Avalonia.Media.IBrush effectiveBrush = brush;
			if (effectiveBrush == null && subrepo.IsRootRepository)
			{
				effectiveBrush = (Application.Current.TryFindResource("SystemAccentBrush") as global::Avalonia.Media.IBrush) ?? Brushes.DodgerBlue;
			}
			colorEllipse.IsVisible = effectiveBrush != null;
			colorEllipse.Width = subrepo.IsRootRepository ? 11.0 : 8.0;
			colorEllipse.Height = subrepo.IsRootRepository ? 11.0 : 8.0;
			colorEllipse.StrokeThickness = subrepo.IsRootRepository ? 1.0 : 2.0;
			colorEllipse.Stroke = effectiveBrush;
			colorEllipse.Fill = effectiveBrush;
			global::Avalonia.Controls.ToolTip.SetTip(colorEllipse,subrepo.IsRootRepository ? Translate("Main repository") : null);
		}
			StackPanel statusPanel = panel.Children.OfType<StackPanel>().FirstOrDefault((StackPanel stackPanel) => (stackPanel.Tag as string) == "StatusIcons");
			if (statusPanel != null)
			{
				RefreshSubrepoStatusIcons(statusPanel, subrepo);
			}
		}

		private void SetCommandStateForVisibleSubrepos(GitMmSubrepoCommandState commandState)
		{
			foreach (GitMmSubrepoItem subrepo in _workspace.Subrepos.Where(IsSubrepoVisible))
			{
				subrepo.CommandState = commandState;
			}
			RefreshSubrepoTabHeaders();
		}

		private void RefreshSubrepoRuntimeState(bool force = false, HashSet<string> affected = null,
			IReadOnlyDictionary<string, WorkspaceStatus> refreshed = null)
		{
			CancelStatusRefresh();
			int requestId = ++_runtimeStateRequestId;
			GitMmSubrepoItem selectedSubrepo = _workspace.SelectedSubrepo;
			var cutoff = DateTime.UtcNow - RuntimeStateCacheTtl;
			GitMmSubrepoItem[] subrepos = _workspace.Subrepos
				.Where(item => force || item.RuntimeStateUpdatedAtUtc is not DateTime updated || updated <= cutoff)
				.Where(item => affected == null || affected.Contains(item.Path) ||
					affected.Contains((item.RepositoryControl as RepositoryUserControl)?.GitModule?.CommonGitDir ?? item.CommonDirectory))
				.OrderBy(subrepo => subrepo != selectedSubrepo)
				.ThenBy((GitMmSubrepoItem subrepo) => subrepo.RepositoryControl == null)
				.ThenBy((GitMmSubrepoItem subrepo) => !IsSubrepoVisible(subrepo))
				.ToArray();
			if (subrepos.Length == 0) return;
			// Keep forced work eligible if a fetch interrupts this refresh.
			if (force)
				foreach (var item in subrepos) item.RuntimeStateUpdatedAtUtc = null;
			Job job = null;
			job = _jobQueue.Add("git mm status refresh", delegate(JobMonitor monitor)
			{
				Stopwatch stopwatch = Stopwatch.StartNew();
				var pending = new List<(GitMmSubrepoItem Item, GitMmSubrepoRuntimeState State)>();
				long lastBatch = 0;
				void Apply(IEnumerable<(GitMmSubrepoItem Item, GitMmSubrepoRuntimeState State)> batch)
				{
					foreach (var (item, state) in batch)
					{
						item.CommonDirectory = state.CommonDirectory;
						item.HasLocalChanges = state.HasLocalChanges;
						item.ChangedFilesCount = state.ChangedFilesCount;
						item.HasConflicts = state.HasConflicts;
						item.ConflictFilesCount = state.ConflictFilesCount;
						item.IsNonDefaultBranch = state.IsNonDefaultBranch;
						item.CurrentBranch = state.CurrentBranch;
						item.DefaultBranch = state.DefaultBranch;
						item.AheadCount = state.AheadCount;
						item.BehindCount = state.BehindCount;
						item.StagedAdded = state.StagedAdded;
						item.StagedDeleted = state.StagedDeleted;
						item.RuntimeStateUpdatedAtUtc = DateTime.UtcNow;
					}
				}
				try
				{
					int total = subrepos.Length;
					if (total > 0)
					{
						int completed = 0;
						object progressLock = new object();
						// 每个 GitRequest 都会覆盖监视器的取消回调。每路单独持有，取消时通知所有在途进程。
						var workers = Enumerable.Range(0, Math.Min(4, total)).Select(_ => new JobMonitor()).ToArray();
						int next = -1;
						monitor.SetCancellationAction(() => Array.ForEach(workers, worker => worker.Cancel()));
						try
						{
							Parallel.ForEach(workers, worker =>
							{
								while (!monitor.IsCanceled)
								{
									int i = System.Threading.Interlocked.Increment(ref next);
									if (i >= total)
									{
										break;
									}
									var item = subrepos[i];
									var snapshot = refreshed?.GetValueOrDefault(item.Path);
									var state = GetSubrepoRuntimeState(item, worker, snapshot);
									lock (progressLock)
									{
										completed++;
										if (state != null) pending.Add((item, state));
										// Show the first result promptly, then update only changed headers.
										// Leave filtering and tab reconstruction to the final callback.
										if (total >= 16 && completed < total && pending.Count > 0 &&
											(completed == 1 || stopwatch.ElapsedMilliseconds - lastBatch >= 200))
										{
											lastBatch = stopwatch.ElapsedMilliseconds;
											var batch = pending.ToArray();
											pending.Clear();
											Dispatcher.Post(() =>
											{
												if (monitor.IsCanceled || requestId != _runtimeStateRequestId) return;
												Apply(batch);
												RefreshSubrepoTabHeaders(batch.Select(x => x.Item).ToHashSet());
												RefreshSubrepoSummary();
											});
										}
										monitor.Update(completed * 100.0 / total, PreferencesLocalization.FormatCurrent("Refreshing {0}", subrepos[i].DisplayName));
									}
								}
							});
						}
						finally
						{
							monitor.SetCancellationAction(null);
						}
					}
				}
				finally
				{
					PerformanceTelemetry.Record("git mm status refresh", stopwatch.ElapsedMilliseconds, backgroundThread: true);
				}
				if (monitor.IsCanceled)
				{
					return;
				}
				monitor.Success(Translate("git mm status refresh finished"));
				Dispatcher.Post(delegate
				{
					if (_activeStatusRefreshJob == job)
					{
						_activeStatusRefreshJob = null;
					}
					if (monitor.IsCanceled || requestId != _runtimeStateRequestId)
					{
						return;
					}
					Apply(pending);
					// v4.0.12：CurrentBranch 落定后重算命令按钮三态——git mm start 前子仓全在
					// detached HEAD（CurrentBranch 空，Sync/Upload 禁用），start 检出本地分支后
					// 首次状态刷新即解禁（本方法 force 刷新在 start 命令收尾时触发）。
					RefreshCommandButtonStates();
					if (!string.IsNullOrWhiteSpace(_activeSummaryFilterMode) && TryApplySummaryFilterMode(_activeSummaryFilterMode, save: false))
						{
							NotificationCenter.Current.RaiseActiveTabChanged(this, MainWindow.Instance?.TabManager.ActiveTab);
							return;
						}
						RefreshSubrepoTabHeaders();
						RefreshSubrepoSummary();
					NotificationCenter.Current.RaiseActiveTabChanged(this, MainWindow.Instance?.TabManager.ActiveTab);
				});
			}, JobFlags.SaveToLog | JobFlags.Background, showMessageWhenDone: false);
			_activeStatusRefreshJob = job;
		}

		internal static GitMmSubrepoRuntimeState GetSubrepoRuntimeState(GitMmSubrepoItem subrepo, JobMonitor monitor,
			WorkspaceStatus status = null)
		{
			if (monitor.IsCanceled) return null;
			// The overview just scanned affected worktrees after fetch. Reuse that
			// snapshot only for its own path, as sibling trees have different HEADs.
			if (status?.CanFetch != true || !WorkspaceScanner.PathComparer.Equals(status.Entry.Path, subrepo.Path))
			{
				using var cancellation = new System.Threading.CancellationTokenSource();
				monitor.SetCancellationAction(cancellation.Cancel);
				try
				{
					if (monitor.IsCanceled) return null;
					status = WorkspaceScanner.InspectAsync(new WorkspaceEntry(subrepo.Path), cancellation.Token).GetAwaiter().GetResult();
				}
				catch (OperationCanceledException) { return null; }
				finally { monitor.SetCancellationAction(null); }
			}
			if (!status.CanFetch || monitor.IsCanceled) return null;
			var state = new GitMmSubrepoRuntimeState();
			state.CommonDirectory = status.CommonDirectory;
			state.CurrentBranch = status.Branch == "(detached)" ? "" : status.Branch;
			state.AheadCount = status.Ahead;
			state.BehindCount = status.Behind;
			state.ConflictFilesCount = status.Conflicts;
			state.HasConflicts = state.ConflictFilesCount > 0;
			state.ChangedFilesCount = status.Changed;
			state.HasLocalChanges = state.ChangedFilesCount > 0;
			if (monitor.IsCanceled)
			{
				return state;
			}
			state.DefaultBranch = GetDefaultBranch(subrepo, monitor);
			state.IsNonDefaultBranch = !string.IsNullOrWhiteSpace(state.CurrentBranch)
				&& !string.IsNullOrWhiteSpace(state.DefaultBranch)
				&& !string.Equals(state.CurrentBranch, state.DefaultBranch, StringComparison.Ordinal);
			if (status.Staged == 0 || monitor.IsCanceled)
			{
				return state;
			}
			(int added, int deleted)? stagedStats = GetStagedDiffStats(subrepo.Path, monitor);
			if (stagedStats.HasValue)
			{
				state.StagedAdded = stagedStats.Value.added;
				state.StagedDeleted = stagedStats.Value.deleted;
			}
			return state;
		}

		private static GitRequestResult RunGit(string path, GitCommand command, JobMonitor monitor = null)
		{
			GitRequest request = default(GitRequest)
				.CurrentDir(path)
				.Command(command);
			return monitor == null ? request.Execute(silent: true) : request.Execute(monitor, silent: true, appendOutput: false);
		}

		private static string GetDefaultBranch(GitMmSubrepoItem subrepo, JobMonitor monitor)
		{
			var cached = subrepo.BranchCache;
			if (cached != null && DateTime.UtcNow < cached.Item2)
				return cached.Item1;

			// Query only the default ref and conventional candidates in one process.
			// Without origin/HEAD, avoid treating all main-only repositories as non-default.
			var result = RunGit(subrepo.Path, new GitCommand("for-each-ref", "--format=%(refname)%09%(symref)",
				"refs/remotes/origin/HEAD", "refs/remotes/origin/main", "refs/remotes/origin/master",
				"refs/heads/main", "refs/heads/master"), monitor);
			if (!result.Success || monitor.IsCanceled)
				return "";

			string branch = "";
			bool remoteMain = false, remoteMaster = false, localMain = false, localMaster = false;
			const string head = "refs/remotes/origin/HEAD\trefs/remotes/origin/";
			foreach (var line in result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				if (line.StartsWith(head, StringComparison.Ordinal))
				{
					branch = line.Substring(head.Length).TrimEnd();
					break;
				}
				switch (line.TrimEnd())
				{
					case "refs/remotes/origin/main": remoteMain = true; break;
					case "refs/remotes/origin/master": remoteMaster = true; break;
					case "refs/heads/main": localMain = true; break;
					case "refs/heads/master": localMaster = true; break;
				}
			}
			bool explicitHead = branch.Length != 0;
			if (!explicitHead)
			{
				if (remoteMain != remoteMaster)
					branch = remoteMain ? "main" : "master";
				else if (!remoteMain && localMain != localMaster)
					branch = localMain ? "main" : "master";
			}
			subrepo.BranchCache = Tuple.Create(branch, DateTime.UtcNow.AddMinutes(explicitHead ? 30 : 3));
			return branch;
		}

		[Null]
		private static (int added, int deleted)? GetStagedDiffStats(string path, JobMonitor monitor = null)
		{
			// v3.10.2：与 status 命令完全对齐 fsmonitor/untrackedCache/checkStat/--no-optional-locks 四件套。
		GitRequestResult result = RunGit(path, new GitCommand("-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false", "-c", "core.checkStat=default", "--no-optional-locks", "diff", "--cached", "--numstat"), monitor);
			if (!result.Success)
			{
				return null;
			}
			return result.ParseNumStat();
		}

		private static void RefreshSubrepoStatusIcons(StackPanel statusPanel, GitMmSubrepoItem subrepo)
		{
			statusPanel.Children.Clear();
			switch (subrepo.CommandState)
			{
				case GitMmSubrepoCommandState.Running:
					AddSubrepoStatusIcon(statusPanel, "RefreshIcon", Translate("Command running"));
					break;
				case GitMmSubrepoCommandState.Success:
					AddSubrepoStatusIcon(statusPanel, "BisectGoodIcon", Translate("Command succeeded"));
					break;
				case GitMmSubrepoCommandState.Failed:
					AddSubrepoStatusIcon(statusPanel, "ErrorIcon", Translate("Command failed"));
					break;
			}
			if (subrepo.HasConflicts)
			{
				AddSubrepoStatusIcon(statusPanel, "WarningIcon", BuildSubrepoStatusToolTip(subrepo));
			}
			else if (subrepo.HasLocalChanges)
			{
				AddSubrepoStatusIcon(statusPanel, "ChangesIcon", BuildSubrepoStatusToolTip(subrepo));
			}
			else if (subrepo.IsNonDefaultBranch || subrepo.AheadCount > 0 || subrepo.BehindCount > 0)
			{
				AddSubrepoStatusIcon(statusPanel, "BranchIcon", BuildSubrepoStatusToolTip(subrepo));
			}
			global::Avalonia.Controls.ToolTip.SetTip(statusPanel,statusPanel.Children.Count == 0 ? null : BuildSubrepoStatusToolTip(subrepo));
			statusPanel.IsVisible = statusPanel.Children.Count == 0 ? false : true;
		}

		private static string BuildSubrepoStatusToolTip(GitMmSubrepoItem subrepo)
		{
			List<string> lines = new List<string>
			{
				subrepo.DisplayName
			};
			if (subrepo.HasLocalChanges)
			{
				lines.Add(PreferencesLocalization.FormatCurrent("Changed: {0}", subrepo.ChangedFilesCount));
			}
			if (subrepo.HasConflicts)
			{
				lines.Add(PreferencesLocalization.FormatCurrent("Conflicts: {0}", subrepo.ConflictFilesCount));
			}
			if (subrepo.IsNonDefaultBranch)
			{
				lines.Add(PreferencesLocalization.FormatCurrent("Non-default: {0}", string.IsNullOrWhiteSpace(subrepo.CurrentBranch) ? "-" : subrepo.CurrentBranch));
				if (!string.IsNullOrWhiteSpace(subrepo.DefaultBranch))
				{
					lines.Add(PreferencesLocalization.FormatCurrent("Default: {0}", subrepo.DefaultBranch));
				}
			}
			if (subrepo.AheadCount > 0)
			{
				lines.Add(PreferencesLocalization.FormatCurrent("Ahead: {0}", subrepo.AheadCount));
			}
			if (subrepo.BehindCount > 0)
			{
				lines.Add(PreferencesLocalization.FormatCurrent("Behind: {0}", subrepo.BehindCount));
			}
			if (subrepo.StagedAdded != 0 || subrepo.StagedDeleted != 0)
			{
				lines.Add($"+{subrepo.StagedAdded} -{subrepo.StagedDeleted}");
			}
			return string.Join(Environment.NewLine, lines);
		}

		private static void AddSubrepoStatusIcon(StackPanel statusPanel, string iconResourceKey, string tooltip)
		{
			Image image = global::ForkPlus.UI.WpfCompat.ToolTipCompat.WithTip(new Image
			{
				Width = 13.0,				Height = 13.0,				Margin = new Thickness(2.0, 0.0, 0.0, 0.0),				VerticalAlignment = VerticalAlignment.Center			},tooltip
);
			image.SetResourceReference(Image.SourceProperty, iconResourceKey);
			statusPanel.Children.Add(image);
		}

		[Null]
		private static EditableTextBlock FindSubrepoHeaderTitle([Null] TabItem tabItem)
		{
			return (tabItem?.Header as DockPanel)?.Children.OfType<EditableTextBlock>().FirstOrDefault();
		}

		private static RepositoryManager.Repository EnsureRepositoryManagerEntry(string repositoryPath)
		{
			RepositoryManager.Repository? repository = RepositoryManager.Instance.FindRepository(repositoryPath);
			if (!repository.HasValue)
			{
				RepositoryManager.Instance.AddRepositories(new[] { repositoryPath });
				RepositoryManager.Instance.Save();
				repository = RepositoryManager.Instance.FindRepository(repositoryPath);
			}
			return repository.GetValueOrDefault();
		}

		private List<GitMmSubrepoItem> CreateSubrepoItems(IEnumerable<string> paths, string workspacePath)
		{
			List<string> orderedPaths = ApplySavedSubrepoOrder(paths, workspacePath);
			List<GitMmSubrepoItem> items = new List<GitMmSubrepoItem>();
			foreach (string path in orderedPaths)
			{
				items.Add(new GitMmSubrepoItem(path, workspacePath, _submoduleSubrepoPaths.Contains(NormalizePath(path))));
			}
			return items;
		}

		/// <summary>
		/// 子仓重扫后 Subrepos 会被替换为全新 GitMmSubrepoItem 实例（全 0 默认值）。
		/// 此方法按 Path 把旧实例的运行态数据（变更计数、分支、ahead/behind、RuntimeStateUpdatedAtUtc 等）
		/// 迁移到新实例，避免在补救刷新完成前 UI 短暂显示"无变更"（"变更数量从有到无"的根因之一）。
		/// </summary>
		private static void MigrateRuntimeState(List<GitMmSubrepoItem> oldSubrepos, List<GitMmSubrepoItem> newSubrepos)
		{
			if (oldSubrepos == null || newSubrepos == null || oldSubrepos.Count == 0)
			{
				return;
			}
			Dictionary<string, GitMmSubrepoItem> oldByPath = new Dictionary<string, GitMmSubrepoItem>(WorkspaceScanner.PathComparer);
			foreach (GitMmSubrepoItem old in oldSubrepos)
			{
				string key = old.NormalizedPath;
				if (!string.IsNullOrEmpty(key))
				{
					oldByPath[key] = old;
				}
			}
			foreach (GitMmSubrepoItem n in newSubrepos)
			{
				string key = n.NormalizedPath;
				if (key == null || !oldByPath.TryGetValue(key, out GitMmSubrepoItem old) || old == null)
				{
					continue;
				}
				n.HasLocalChanges = old.HasLocalChanges;
				n.ChangedFilesCount = old.ChangedFilesCount;
				n.HasConflicts = old.HasConflicts;
				n.ConflictFilesCount = old.ConflictFilesCount;
				n.IsNonDefaultBranch = old.IsNonDefaultBranch;
				n.CurrentBranch = old.CurrentBranch;
				n.DefaultBranch = old.DefaultBranch;
				// A rescan after sync can change origin/HEAD. Keep the display
				// value until refresh completes, but query the ref again.
				n.AheadCount = old.AheadCount;
				n.BehindCount = old.BehindCount;
				n.StagedAdded = old.StagedAdded;
				n.StagedDeleted = old.StagedDeleted;
				n.CommonDirectory = old.CommonDirectory;
				n.RuntimeStateUpdatedAtUtc = old.RuntimeStateUpdatedAtUtc;
			}
		}

		private List<string> ApplySavedSubrepoOrder(IEnumerable<string> paths, string workspacePath)
		{
			return OrderSubrepos(paths, workspacePath, ForkPlusSettings.Default.GitMm.GetSubrepoOrder(workspacePath));
		}

		internal static List<string> OrderSubrepos(IEnumerable<string> paths, string workspacePath, IEnumerable<string> savedOrder)
		{
			var remaining = new Dictionary<string, string>(WorkspaceScanner.PathComparer);
			foreach (string path in paths ?? Array.Empty<string>())
			{
				if (NormalizePath(path) is string key)
				{
					remaining.TryAdd(key, path);
				}
			}

			var ordered = new List<string>(remaining.Count);
			foreach (string path in savedOrder.Prepend(workspacePath))
			{
				if (NormalizePath(path) is string key && remaining.Remove(key, out string original))
				{
					ordered.Add(original);
				}
			}
			ordered.AddRange(remaining.Values);
			return ordered;
		}

		private global::Avalonia.Controls.Control CreateRepositoryContent(string path)
		{
			GitCommandResult<GitModule> result = new OpenGitRepositoryGitCommand().Execute(path);
			if (!result.Succeeded)
			{
				return new TextBlock
				{
					Text = result.Error.FriendlyDescription,
					Margin = new Thickness(10.0),
					TextWrapping = TextWrapping.Wrap
				};
			}
			RepositoryUserControl repositoryUserControl = new RepositoryUserControl
			{
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Stretch,
				DataContext = null
			};
			repositoryUserControl.OpenRepository(result.Result);
			repositoryUserControl.InvalidateAndRefresh(SubDomain.DefaultRefresh);
			repositoryUserControl.ApplyLocalization();
			return repositoryUserControl;
		}

		internal static List<string> ScanSubrepos(string rootPath, int maxDepth, out HashSet<string> submodulePaths, CancellationToken token = default)
		{
			token.ThrowIfCancellationRequested();
			List<string> result = new List<string>();
			HashSet<string> seen = new HashSet<string>(WorkspaceScanner.PathComparer);
			HashSet<string> discoveredSubmodulePaths = new HashSet<string>(WorkspaceScanner.PathComparer);
			if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
			{
				submodulePaths = discoveredSubmodulePaths;
				return result;
			}
			bool AddIfGitWorkTree(string path, int depth, bool isSubmodule, bool knownGit = false)
			{
				token.ThrowIfCancellationRequested();
				// .git 既可能是目录，也可能是 worktree 的指针文件。
				if (!knownGit && !System.IO.Path.Exists(System.IO.Path.Combine(path, ".git")))
				{
					return false;
				}
				string normalizedPath = NormalizePath(path);
				if (normalizedPath == null || !seen.Add(normalizedPath))
				{
					return true;
				}
				result.Add(normalizedPath);
				if (isSubmodule)
				{
					discoveredSubmodulePaths.Add(normalizedPath);
				}
				AddSubmodules(normalizedPath, depth + 1);
				return true;
			}
			void AddSubmodules(string repositoryPath, int depth)
			{
				if (depth > maxDepth)
				{
					return;
				}
				// seen 已保证每个仓库只解析一次 .gitmodules。
				var result = new GetSubmodulesGitCommand().Execute(System.IO.Path.Combine(repositoryPath, ".gitmodules"));
				if (!result.Succeeded)
				{
					return;
				}
				foreach (Submodule submodule in result.Result)
				{
					if (!submodule.IsActive || string.IsNullOrWhiteSpace(submodule.Path))
					{
						continue;
					}
					string submodulePath = System.IO.Path.Combine(repositoryPath, submodule.Path);
					if (AddIfGitWorkTree(submodulePath, depth, isSubmodule: true))
						discoveredSubmodulePaths.Add(NormalizePath(submodulePath));
				}
			}
			// Stream directory entries, using the marker found during enumeration
			// instead of probing every source directory for a separate .git path.
			var linkedTargets = new HashSet<string>(WorkspaceScanner.PathComparer);
			var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true };
			bool Include(ref FileSystemEntry entry)
			{
				token.ThrowIfCancellationRequested();
				return entry.IsDirectory || entry.FileName.Equals(".git", OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
			}
			void Walk(string directory, int depth, bool projects)
			{
				token.ThrowIfCancellationRequested();
				int limit = projects ? Math.Max(maxDepth, 8) : maxDepth;
				if (depth > limit) return;
				try
				{
					var children = new FileSystemEnumerable<(string Path, bool Link)>(directory,
						static (ref FileSystemEntry e) => (e.ToFullPath(), (e.Attributes & FileAttributes.ReparsePoint) != 0),
						options) { ShouldIncludePredicate = Include };
					foreach (var (path, link) in children)
					{
						var name = System.IO.Path.GetFileName(path.AsSpan());
						if (name.Equals(".git", OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
						{
							if (!projects && depth > 0)
								AddIfGitWorkTree(directory, depth - 1, false, knownGit: true);
							continue;
						}
						if (projects ? name is "objects" or "refs" or "logs" or "hooks" or "info"
							: name is ".repo" or ".mm" or "node_modules" or "bin" or "obj") continue;

						string child = path;
						if (link)
						{
							// Follow shared checkouts once, without recording aliases or walking back up.
							try { child = Directory.ResolveLinkTarget(path, true)?.FullName; }
							catch (IOException) { continue; }
							catch (UnauthorizedAccessException) { continue; }
							if (child == null || RepositoryUse.Contains(child, directory)
								|| !linkedTargets.Add(child)) continue;
						}
						if (projects || depth == limit || link)
						{
							if (!AddIfGitWorkTree(child, depth, projects) && projects
								&& ResolveWorktreePathFromGitDirectory(child) is string worktree)
								AddIfGitWorkTree(worktree, depth, true);
						}
						if (depth < limit) Walk(child, depth + 1, projects);
					}
				}
				catch (IOException) { } // Entries may vanish mid-scan.
				catch (UnauthorizedAccessException) { }
			}
			AddIfGitWorkTree(rootPath, 0, isSubmodule: false);
			Walk(rootPath, 0, false);
			string projectsPath = System.IO.Path.Combine(rootPath, ".mm", "projects");
			if (Directory.Exists(projectsPath)) Walk(projectsPath, 0, true);
			result.Sort(StringComparer.OrdinalIgnoreCase);
			string normalizedRoot = NormalizePath(rootPath);
			int rootIndex = result.FindIndex(path => string.Equals(path, normalizedRoot, StringComparison.OrdinalIgnoreCase));
			if (rootIndex > 0)
			{
				string root = result[rootIndex];
				result.RemoveAt(rootIndex);
				result.Insert(0, root);
			}
			submodulePaths = discoveredSubmodulePaths;
			return result;
		}

		[Null]
		private static string ResolveWorktreePathFromGitDirectory(string gitDirectory)
		{
			if (string.IsNullOrWhiteSpace(gitDirectory) || !Directory.Exists(gitDirectory))
			{
				return null;
			}
			string configPath = System.IO.Path.Combine(gitDirectory, "config");
			if (!File.Exists(configPath))
			{
				return null;
			}
			try
			{
				GitCommandResult<GitConfig> gitConfigResult = new GetGitConfigGitCommand().Execute(configPath);
				if (!gitConfigResult.Succeeded)
				{
					return null;
				}
				foreach (GitConfig.Section section in gitConfigResult.Result.Sections)
				{
					if (section.Name != "core")
					{
						continue;
					}
					foreach (GitConfig.Variable variable in section.Variables)
					{
						if (variable.Name != "worktree" || string.IsNullOrWhiteSpace(variable.Value))
						{
							continue;
						}
						string worktreePath = System.IO.Path.IsPathRooted(variable.Value) ? variable.Value : System.IO.Path.GetFullPath(System.IO.Path.Combine(gitDirectory, variable.Value));
						return NormalizePath(worktreePath);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to resolve worktree for git directory '" + gitDirectory + "'", ex);
			}
			return null;
		}

		internal static bool IsSamePath(string lhs, string rhs)
		{
			string normalizedLhs = NormalizePath(lhs);
			string normalizedRhs = NormalizePath(rhs);
			return !string.IsNullOrWhiteSpace(normalizedLhs)
				&& !string.IsNullOrWhiteSpace(normalizedRhs)
				&& string.Equals(normalizedLhs, normalizedRhs, StringComparison.OrdinalIgnoreCase);
		}

		[Null]
		internal static string NormalizePath([Null] string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return null;
			}
			try
			{
				path = System.IO.Path.GetFullPath(path);
			}
			catch
			{
			}
			return PathHelper.Normalize(path).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar, '\\', '/');
		}

		[Null]
		private static T FindVisualChild<T>(global::Avalonia.AvaloniaObject parent) where T : global::Avalonia.AvaloniaObject
		{
			if (parent == null)
			{
				return null;
			}
			int childCount = VisualTreeHelper.GetChildrenCount(parent);
			for (int i = 0; i < childCount; i++)
			{
				global::Avalonia.AvaloniaObject child = VisualTreeHelper.GetChild(parent, i);
				if (child is T result)
				{
					return result;
				}
				T nested = FindVisualChild<T>(child);
				if (nested != null)
				{
					return nested;
				}
			}
			return null;
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}

	public sealed class GitMmWorkspaceItem : INotifyPropertyChanged
	{
		private List<GitMmSubrepoItem> _subrepos = new List<GitMmSubrepoItem>();

		[Null]
		private GitMmSubrepoItem _selectedSubrepo;

		public string Path { get; }

		public string Name { get; }

		[Null]
		public string PreferredSubrepoPath { get; set; }

		public List<GitMmSubrepoItem> Subrepos
		{
			get
			{
				return _subrepos;
			}
			set
			{
				SetSubrepos(value, selectPreferred: true);
			}
		}

		[Null]
		public GitMmSubrepoItem SelectedSubrepo
		{
			get
			{
				return _selectedSubrepo;
			}
			set
			{
				if (_selectedSubrepo != value)
				{
					_selectedSubrepo = value;
					PreferredSubrepoPath = value?.Path;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedSubrepo)));
				}
			}
		}

		public event PropertyChangedEventHandler PropertyChanged;

		public GitMmWorkspaceItem(string path)
		{
			Path = path;
			Name = System.IO.Path.GetFileName(path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar)) ?? path;
		}

		internal void ReorderVisibleSubrepos(IReadOnlyList<GitMmSubrepoItem> visible)
		{
			// 标签只包含可见子仓。隐藏子仓保留原位置和已加载的控件。
			var moved = new HashSet<GitMmSubrepoItem>(visible);
			if (moved.Count != visible.Count)
			{
				return;
			}
			var reordered = new List<GitMmSubrepoItem>(_subrepos.Count);
			int next = 0;
			foreach (var item in _subrepos)
			{
				reordered.Add(moved.Contains(item) ? visible[next++] : item);
			}
			if (next == visible.Count)
			{
				SetSubrepos(reordered, selectPreferred: false);
			}
		}

		public void SetSubrepos(List<GitMmSubrepoItem> subrepos, bool selectPreferred)
		{
			_subrepos = subrepos ?? new List<GitMmSubrepoItem>();
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Subrepos)));
			if (selectPreferred)
			{
				SelectedSubrepo = _subrepos.FirstOrDefault((GitMmSubrepoItem item) => GitMmUserControl.IsSamePath(item.Path, PreferredSubrepoPath)) ?? _subrepos.FirstOrDefault();
			}
		}
	}

	public sealed class GitMmSubrepoItem
	{
		public string Path { get; }

		internal string NormalizedPath { get; }

		internal volatile Tuple<string, DateTime> BranchCache;

		internal void InvalidateReferences()
		{
			BranchCache = null;
			RuntimeStateUpdatedAtUtc = null;
		}

		public string Name { get; }

		public bool IsRootRepository { get; }

		public bool IsSubmodule { get; }

		public GitMmSubrepoCommandState CommandState { get; set; }

		public bool HasLocalChanges { get; set; }

		public int ChangedFilesCount { get; set; }

		public bool HasConflicts { get; set; }

		public int ConflictFilesCount { get; set; }

		public bool IsNonDefaultBranch { get; set; }

		public string CurrentBranch { get; set; }

		public string DefaultBranch { get; set; }

		public int AheadCount { get; set; }

		public int BehindCount { get; set; }

		public int StagedAdded { get; set; }

		public int StagedDeleted { get; set; }

		[Null]
		internal string CommonDirectory { get; set; }
		public DateTime? RuntimeStateUpdatedAtUtc { get; set; }

		public string BaseDisplayName => FindRepositoryAlias(Path) ?? Name;

		public string DisplayName => BaseDisplayName + (IsRootRepository ? PreferencesLocalization.Current("[Main]") : IsSubmodule ? PreferencesLocalization.Current("[Submodule]") : PreferencesLocalization.Current("[Sub]"));

		[Null]
		public global::Avalonia.Controls.Control RepositoryControl { get; set; }

		public GitMmSubrepoItem(string path, string rootPath, bool isSubmodule)
		{
			Path = path;
			NormalizedPath = GitMmUserControl.NormalizePath(path);
			Name = CreateName(path, rootPath);
			IsRootRepository = GitMmUserControl.IsSamePath(path, rootPath);
			IsSubmodule = isSubmodule;
		}

		[Null]
		private static string FindRepositoryAlias(string path)
		{
			return RepositoryManager.Instance.FindRepository(path)?.Alias;
		}

		private static string CreateName(string path, string rootPath)
		{
			string relative = path;
			if (!string.IsNullOrEmpty(rootPath) && path.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
			{
				relative = path.Substring(rootPath.Length).TrimStart(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
			}
			if (string.IsNullOrWhiteSpace(relative))
			{
				return System.IO.Path.GetFileName(path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
			}
			return relative;
		}
	}

	public enum GitMmSubrepoCommandState
	{
		None,
		Running,
		Success,
		Failed
	}

	internal sealed class GitMmSubrepoRuntimeState
	{
		internal string CommonDirectory { get; set; }
		public bool HasLocalChanges { get; set; }

		public int ChangedFilesCount { get; set; }

		public bool HasConflicts { get; set; }

		public int ConflictFilesCount { get; set; }

		public bool IsNonDefaultBranch { get; set; }

		public string CurrentBranch { get; set; }

		public string DefaultBranch { get; set; }

		public int AheadCount { get; set; }

		public int BehindCount { get; set; }

		public int StagedAdded { get; set; }

		public int StagedDeleted { get; set; }
	}
}
