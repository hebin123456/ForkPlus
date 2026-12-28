using System;
using ForkPlus.UI.WpfCompat;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Commands;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Media;
using ForkPlus.Biturbo;
using ForkPlus.Git;
using ForkPlus.Git.Commands.LeanBranching;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.CustomCommands;
using ForkPlus.UI.Helpers;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class ToolbarUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private MainWindow _mainWindow;

		/// <summary>当前已订阅 UndoRedoStateChanged 的仓库控件。v3.0.0。</summary>
		private RepositoryUserControl _subscribedUndoRedoRepo;

		public ToolbarUserControl()
		{
			InitializeComponent();
			SizeChanged += (_, e) => AdaptToolbar(e.NewSize.Width);
			AdaptToolbar(1000);
			global::Avalonia.Controls.ToolTip.SetTip(FetchToolbarButton,Preferences.PreferencesLocalization.Current("Fetch") + Environment.NewLine + Preferences.PreferencesLocalization.Current("Hold Ctrl for Quick Fetch"));
			global::Avalonia.Controls.ToolTip.SetTip(PullToolbarButton,Preferences.PreferencesLocalization.Current("Pull") + Environment.NewLine + Preferences.PreferencesLocalization.Current("Hold Ctrl for Quick Pull"));
			global::Avalonia.Controls.ToolTip.SetTip(PushToolbarButton,Preferences.PreferencesLocalization.Current("Push") + Environment.NewLine + Preferences.PreferencesLocalization.Current("Hold Ctrl for Quick Push"));
			WeakEventManager<NotificationCenter, EventArgs<ClosableTabItem>>.AddHandler(NotificationCenter.Current, "ActiveTabChanged", ActiveTabChanged);
		WeakEventManager<NotificationCenter, EventArgs>.AddHandler(NotificationCenter.Current, "ShellChanged", ShellChanged);
			// 主题切换或自定义颜色变化时重建外观菜单，同步各 MenuItem 的 IsChecked 状态。
			WeakEventManager<NotificationCenter, EventArgs<ThemeType>>.AddHandler(NotificationCenter.Current, "ApplicationThemeChanged", ApplicationThemeChanged);
		// v4.x：标签条布局切换后重建外观菜单，同步"标签布局"组勾选状态（同主题切换模式）。
		WeakEventManager<NotificationCenter, EventArgs<TabBarLayout>>.AddHandler(NotificationCenter.Current, "TabBarLayoutChanged", TabBarLayoutChanged);
	}

		// Reserve the icon buttons, dropdown arrows and a useful status field.
		// Measure localized captions only when their text changes, never on resize.
		private double _networkThreshold = 890, _historyThreshold = 1040, _launcherThreshold = 1160, _fullThreshold = 1540;

		private void MeasureCaptions()
		{
			var typeface = new Typeface(FontFamily, global::Avalonia.Media.FontStyle.Normal, global::Avalonia.Media.FontWeight.Normal);
			double Label(string text) => 6 + Math.Min(88, Math.Ceiling(new FormattedText(text ?? string.Empty,
				System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 11, Brushes.Black).Width));
			_networkThreshold = 790 + Label(FetchToolbarButton.Title) + Label(PullToolbarButton.Title) + Label(PushToolbarButton.Title);
			_historyThreshold = _networkThreshold + Label(StashToolbarButton.Title) + Label(UndoToolbarButton.Title)
				+ Label(RedoToolbarButton.Title) + Label(ReflogToolbarButton.Title);
			_launcherThreshold = _historyThreshold + Label(OpenQuicklyToolbarButton.Title) + Label(BranchToolbarButton.Title);
			_fullThreshold = _launcherThreshold + Label(OpenInDropDownButton.Title) + Label(AiDevelopmentToolbarButton.Title)
				+ Label(OpenInConsoleToolbarButton.Title) + Label(AppearanceToolbarDropdownButton.Title)
				+ Label(WorkspacesToolbarDropdownButton.Title);
			AdaptToolbar(Bounds.Width > 0 ? Bounds.Width : 1000);
		}

		private void AdaptToolbar(double width)
		{
			bool narrow = width < 810;
			// With the status field on its own row the command groups can use the extra space.
			double available = narrow ? width + 180 : width;
			bool networkIcons = available < _networkThreshold;
			bool historyIcons = available < _historyThreshold;
			bool large = available >= Math.Max(1600, _fullThreshold);
			OpenQuicklyToolbarButton.Classes.Set("compact", available < _launcherThreshold);
			FetchToolbarButton.Classes.Set("compact", networkIcons);
			PullToolbarButton.Classes.Set("compact", networkIcons);
			PushToolbarButton.Classes.Set("compact", networkIcons);
			StashToolbarButton.Classes.Set("compact", historyIcons);
			UndoToolbarButton.Classes.Set("compact", historyIcons);
			RedoToolbarButton.Classes.Set("compact", historyIcons);
			ReflogToolbarButton.Classes.Set("compact", historyIcons);
			BranchToolbarButton.Classes.Set("compact", available < _launcherThreshold);
			OpenInDropDownButton.Classes.Set("compact", !large);
			AiDevelopmentToolbarButton.Classes.Set("compact", !large);
			OpenInConsoleToolbarButton.Classes.Set("compact", !large);
			AppearanceToolbarDropdownButton.Classes.Set("compact", !large);
			WorkspacesToolbarDropdownButton.Classes.Set("compact", !large);
			Grid.SetColumn(StatusUserControl, narrow ? 0 : 1);
			Grid.SetColumnSpan(StatusUserControl, narrow ? 3 : 1);
			Grid.SetRow(StatusUserControl, narrow ? 1 : 0);
			StatusUserControl.MaxWidth = narrow ? double.PositiveInfinity : 320;
			StatusUserControl.Margin = narrow ? new Thickness(10, 0, 10, 6) : new Thickness(6, 0);
		}

		protected override Size ArrangeOverride(Size finalSize)
		{
			var size = base.ArrangeOverride(finalSize);
			if (PullBadge.IsVisible) RefreshBadgePosition(PullBadge, PullToolbarButton);
			if (PushBadge.IsVisible) RefreshBadgePosition(PushBadge, PushToolbarButton);
			return size;
		}

	private void TabBarLayoutChanged(object sender, EventArgs<TabBarLayout> args)
	{
		// 布局切换后重建外观菜单，让 IsChecked 状态即时同步。
		if (AppearanceToolbarDropdownButton?.ContextMenu != null)
		{
			InitializeAppearanceToolBarButtonContextMenu();
		}
	}

	private void ApplicationThemeChanged(object sender, EventArgs<ThemeType> args)
	{
		// 主题/自定义颜色变化后重建外观菜单，让 IsChecked 状态即时同步。
		if (AppearanceToolbarDropdownButton?.ContextMenu != null)
		{
			InitializeAppearanceToolBarButtonContextMenu();
		}
	}

		public void Initialize(MainWindow mainWindow)
		{
			_mainWindow = mainWindow;
			ApplyLocalization();
			OpenQuicklyToolbarButton.Click += delegate
			{
				MainWindow.Commands.ShowQuickLaunchWindow.Execute();
			};
			FetchToolbarButton.Click += delegate
			{
				RepositoryUserControl repositoryUserControl5 = _mainWindow?.TabManager.ActiveRepositoryUserControl;
				if (repositoryUserControl5 != null)
				{
					if (KeyboardHelper.IsCtrlDown)
					{
						MainWindow.Commands.QuickFetch.Execute(repositoryUserControl5, repositoryUserControl5.GitModule);
					}
					else
					{
						MainWindow.Commands.ShowFetchWindow.Execute(repositoryUserControl5, repositoryUserControl5.GitModule);
					}
				}
			};
			PullToolbarButton.Click += delegate
			{
				RepositoryUserControl repositoryUserControl4 = _mainWindow?.TabManager.ActiveRepositoryUserControl;
				if (repositoryUserControl4 != null)
				{
					if (KeyboardHelper.IsCtrlDown)
					{
						MainWindow.Commands.QuickPull.Execute(repositoryUserControl4);
					}
					else
					{
						MainWindow.Commands.ShowPullWindow.Execute(repositoryUserControl4);
					}
				}
			};
			PushToolbarButton.Click += delegate
			{
				RepositoryUserControl repositoryUserControl3 = _mainWindow?.TabManager.ActiveRepositoryUserControl;
				if (repositoryUserControl3 != null)
				{
					if (KeyboardHelper.IsCtrlDown)
					{
						MainWindow.Commands.QuickPush.Execute(repositoryUserControl3);
					}
					else
					{
						MainWindow.Commands.ShowPushWindow.Execute(repositoryUserControl3);
					}
				}
			};
			StashToolbarButton.Click += delegate
			{
				RepositoryUserControl repositoryUserControl2 = _mainWindow?.TabManager.ActiveRepositoryUserControl;
				if (repositoryUserControl2 != null)
				{
					MainWindow.Commands.ShowSaveStashWindow.Execute(repositoryUserControl2, repositoryUserControl2.GitModule);
				}
			};
			OpenInConsoleToolbarButton.Click += delegate
			{
				RepositoryUserControl repositoryUserControl = _mainWindow?.TabManager.ActiveRepositoryUserControl;
				if (repositoryUserControl != null)
				{
					MainWindow.Commands.OpenRepositoryInShellTool.Execute(repositoryUserControl.GitModule);
				}
			};
			AiDevelopmentToolbarButton.Click += delegate
			{
				RepositoryUserControl repositoryUserControl = _mainWindow?.TabManager.ActiveRepositoryUserControl;
				if (repositoryUserControl == null)
				{
					return;
				}
				ForkPlus.Git.GitModule gitModule = repositoryUserControl.GitModule;
				if (gitModule == null)
				{
					return;
				}
				if (!ForkPlus.UI.Dialogs.AiWindowService.EnsureAiConfigured())
			{
				// v3.10.3：未配置拦截统一走 AiWindowService（提示框带"打开偏好设置"深链，直达 AI Enhancement 标签）
				return;
			}
			ForkPlus.UI.Dialogs.AiDevelopmentWindow window = new ForkPlus.UI.Dialogs.AiDevelopmentWindow(repositoryUserControl, gitModule);
			ForkPlus.UI.Dialogs.AiWindowService.Show(window); // v3.10.3：弹窗行为统一（非模态+owner+任务栏+跟随主窗口屏幕）
			};
			BranchToolbarButton.Click += delegate
			{
				RepositoryUserControl activeRepositoryUserControl = _mainWindow.TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl != null)
				{
					MainWindow.Commands.ShowCreateBranchWindow.Execute(activeRepositoryUserControl, null);
				}
			};
			AppearanceToolbarDropdownButton.Click += delegate
			{
				if (KeyboardHelper.IsCtrlDown)
				{
					MainWindow.Commands.SwitchApplicationTheme.Execute();
					AppearanceToolbarDropdownButton.ContextMenu.Close();
				}
				else
				{
					InitializeAppearanceToolBarButtonContextMenu();
				}
			};
			WorkspacesToolbarDropdownButton.Click += delegate
		{
			if (KeyboardHelper.IsCtrlDown)
			{
				MainWindow.Commands.SwitchWorkspace.Execute();
				WorkspacesToolbarDropdownButton.ContextMenu.Close();
			}
			else
			{
				InitializeWorkspacesToolbarDropdownButtonContextMenu();
			}
		};
		UndoToolbarButton.Click += delegate
		{
			RepositoryUserControl repo = _mainWindow?.TabManager.ActiveRepositoryUserControl;
			if (repo != null)
			{
				MainWindow.Commands.Undo.Execute(repo);
			}
		};
		RedoToolbarButton.Click += delegate
		{
			RepositoryUserControl repo = _mainWindow?.TabManager.ActiveRepositoryUserControl;
			if (repo != null)
			{
				MainWindow.Commands.Redo.Execute(repo);
			}
		};
		// v3.4.1：独立 Reflog 按钮 — 始终可用，不依赖 UndoRedoStack 是否为空
		ReflogToolbarButton.Click += delegate
		{
			RepositoryUserControl repo = _mainWindow?.TabManager.ActiveRepositoryUserControl;
			if (repo != null)
			{
				ShowReflogWindow(repo);
			}
		};
	}

		public void RefreshWorkspacesButton()
		{
			WorkspacesToolbarDropdownButton.Title = ForkPlusSettings.Default.Workspaces.ActiveWorkspace.Name.Split(Consts.Chars.Slash).LastItem();
			global::Avalonia.Controls.ToolTip.SetTip(WorkspacesToolbarDropdownButton, WorkspacesToolbarDropdownButton.Title);
			MeasureCaptions();
		}

		public void ApplyLocalization()
		{
			string language = ForkPlusSettings.Default.UiLanguage;
			OpenQuicklyToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Quick Launch", language);
			FetchToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Fetch", language);
			PullToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Pull", language);
			PushToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Push", language);
			StashToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Stash", language);
			UndoToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Undo", language);
			RedoToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Redo", language);
			ReflogToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Reflog", language);
			BranchToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Branch", language);
			AppearanceToolbarDropdownButton.Title = Preferences.PreferencesLocalization.Translate("Appearance", language);
			OpenInDropDownButton.Title = Preferences.PreferencesLocalization.Translate("Open in", language);
			OpenInConsoleToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Console", language);
			AiDevelopmentToolbarButton.Title = Preferences.PreferencesLocalization.Translate("AI-Assisted Development", language);
			global::Avalonia.Controls.ToolTip.SetTip(FetchToolbarButton,Preferences.PreferencesLocalization.Translate("Fetch", language) + Environment.NewLine + Preferences.PreferencesLocalization.Translate("Hold Ctrl for Quick Fetch", language));
			global::Avalonia.Controls.ToolTip.SetTip(PullToolbarButton,Preferences.PreferencesLocalization.Translate("Pull", language) + Environment.NewLine + Preferences.PreferencesLocalization.Translate("Hold Ctrl for Quick Pull", language));
			global::Avalonia.Controls.ToolTip.SetTip(PushToolbarButton,Preferences.PreferencesLocalization.Translate("Push", language) + Environment.NewLine + Preferences.PreferencesLocalization.Translate("Hold Ctrl for Quick Push", language));
			RefreshWorkspacesButton();
			global::Avalonia.Controls.ToolTip.SetTip(OpenQuicklyToolbarButton, OpenQuicklyToolbarButton.Title + "  (Ctrl+P)");
			global::Avalonia.Controls.ToolTip.SetTip(BranchToolbarButton, BranchToolbarButton.Title);
			global::Avalonia.Controls.ToolTip.SetTip(AiDevelopmentToolbarButton, AiDevelopmentToolbarButton.Title);
			foreach (var action in new[] { OpenQuicklyToolbarButton, FetchToolbarButton, PullToolbarButton, PushToolbarButton,
				StashToolbarButton, UndoToolbarButton, RedoToolbarButton, ReflogToolbarButton, AiDevelopmentToolbarButton, OpenInConsoleToolbarButton })
				global::Avalonia.Automation.AutomationProperties.SetName(action, action.Title);
			global::Avalonia.Controls.ToolTip.SetTip(ReflogToolbarButton, Preferences.PreferencesLocalization.Translate("View Reflog...", language));
			global::Avalonia.Controls.ToolTip.SetTip(OpenInConsoleToolbarButton, OpenInConsoleToolbarButton.Title);
			global::Avalonia.Controls.ToolTip.SetTip(OpenInDropDownButton, OpenInDropDownButton.Title);
			global::Avalonia.Controls.ToolTip.SetTip(AppearanceToolbarDropdownButton, AppearanceToolbarDropdownButton.Title);
			global::Avalonia.Controls.ToolTip.SetTip(StashToolbarButton, StashToolbarButton.Title);
			global::Avalonia.Controls.ToolTip.SetTip(UndoToolbarButton, UndoToolbarButton.Title);
			global::Avalonia.Controls.ToolTip.SetTip(RedoToolbarButton, RedoToolbarButton.Title);
			StatusUserControl.ApplyLocalization();
		}

		public void RefreshPullPushBadges(UpstreamStatus? upstreamStatus)
		{
			if (upstreamStatus.HasValue)
			{
				UpstreamStatus valueOrDefault = upstreamStatus.GetValueOrDefault();
				if (valueOrDefault.IsValid)
				{
					// WS2.5：分叉态（既领先又落后）与普通态区分——独立警示色画刷（diverged 类，
					// 见 axaml 的 Border.pullPushBadge.diverged 样式）+ 专属 tooltip，
					// 让用户一眼看出「既需拉又需推」。
					bool diverged = valueOrDefault.Ahead > 0 && valueOrDefault.Behind > 0;
					string divergedTip = Preferences.PreferencesLocalization.FormatCurrent(
						"Diverged from remote: {0} ahead, {1} behind", valueOrDefault.Ahead, valueOrDefault.Behind);
					string pullTip = diverged
						? divergedTip
						: Preferences.PreferencesLocalization.FormatCurrent("{0} commits behind remote", valueOrDefault.Behind);
					string pushTip = diverged
						? divergedTip
						: Preferences.PreferencesLocalization.FormatCurrent("{0} commits ahead of remote", valueOrDefault.Ahead);
					RefreshBadge(PullBadge, PullBadgeText, PullToolbarButton, valueOrDefault.Behind, diverged, pullTip);
					RefreshBadge(PushBadge, PushBadgeText, PushToolbarButton, valueOrDefault.Ahead, diverged, pushTip);
					return;
				}
			}
			PullBadge.Classes.Remove("diverged");
			PushBadge.Classes.Remove("diverged");
			global::Avalonia.Controls.ToolTip.SetTip(PullBadge, null);
			global::Avalonia.Controls.ToolTip.SetTip(PushBadge, null);
			PullBadge.Collapse();
			PushBadge.Collapse();
		}

		private void RefreshBadge(Border badge, TextBlock badgeText, global::Avalonia.Controls.Control button, int count, bool diverged, string toolTip)
		{
			// 分叉态切警示色：diverged 类激活 Border.pullPushBadge.diverged 样式
			//（Background 为 DynamicResource，换肤即时生效）。Classes 无 Set(name, bool)
			//（那是 PseudoClasses 的 API），用 Add/Remove 翻转。
			if (diverged)
			{
				badge.Classes.Add("diverged");
			}
			else
			{
				badge.Classes.Remove("diverged");
			}
			if (count > 0)
			{
				badgeText.Text = count.ToString();
				global::Avalonia.Controls.ToolTip.SetTip(badge, toolTip);
				badge.Show();
				RefreshBadgePosition(badge, button);
			}
			else
			{
				badge.Collapse();
			}
		}

		private void RefreshBadgePosition(global::Avalonia.Controls.Control badge, global::Avalonia.Controls.Control button)
		{
			Point point = button.TranslatePoint(new Point(0.0, 0.0), BadgesCanvas) ?? new Point(0.0, 0.0); // Migration note：Avalonia TranslatePoint 返回 Point?。
			Canvas.SetLeft(badge, point.X + button.Bounds.Width - 10.0);
			Canvas.SetTop(badge, point.Y - 2.0);
		}

		private void ActiveTabChanged(object sender, EventArgs<ClosableTabItem> args)
		{
			RefreshToolbar();
		}

		private void ShellChanged(object sender, EventArgs args)
		{
			OpenInConsoleToolbarButton.Title = Preferences.PreferencesLocalization.Translate("Console", ForkPlusSettings.Default.UiLanguage);
		}

		private void RefreshToolbar()
	{
		// Migration note（2026-09-03，测试套件 3 个 UiSmoke 用例连环 NRE 根因）：
		// ctor 里 WeakEventManager 订阅了 ActiveTabChanged，但 _mainWindow 要到
		// MainWindow 构造第 107 行 Toolbar.Initialize(this) 才赋值、TabManager 到第
		// 124 行才创建——初始化完成前收到事件（PullPushBadgeTests 直接 new 裸 toolbar
		// 的场景）即 NRE。下一行本就是 _mainWindow?. 写法，此处对齐加空守卫。
		if (_mainWindow?.TabManager == null)
		{
			return;
		}
		ClosableTabItem activeTab = _mainWindow.TabManager.ActiveTab;
		RepositoryUserControl repositoryUserControl = _mainWindow?.TabManager.ActiveRepositoryUserControl;
		bool isEnabled = repositoryUserControl != null;
		FetchToolbarButton.IsEnabled = isEnabled;
		PullToolbarButton.IsEnabled = isEnabled;
		PushToolbarButton.IsEnabled = isEnabled;
		StashToolbarButton.IsEnabled = isEnabled;
		StashToolbarDropdownButton.IsEnabled = isEnabled;
		BranchToolbarButton.IsEnabled = isEnabled;
		BranchToolbarDropdownButton.IsEnabled = isEnabled;
		OpenInDropDownButton.IsEnabled = isEnabled;
		OpenInConsoleToolbarButton.IsEnabled = isEnabled;
		AiDevelopmentToolbarButton.IsEnabled = isEnabled;
		// v3.0.0：订阅当前仓库的 UndoRedoStateChanged，刷新按钮可用性
		SubscribeUndoRedoStateChanged(repositoryUserControl);
		RefreshUndoRedoButtons();
		if (repositoryUserControl != null)
		{
			RepositoryData repositoryData = repositoryUserControl.RepositoryData;
			if (repositoryData != null)
			{
				LocalBranch activeBranch = repositoryData.References.ActiveBranch;
				if (activeBranch != null)
				{
					UpstreamStatus? upstreamStatus = repositoryData.UpstreamStatus.GetUpstreamStatus(activeBranch);
					RefreshPullPushBadges(upstreamStatus);
					return;
				}
			}
		}
		RefreshPullPushBadges(null);
	}

	/// <summary>切换活动仓库时重新订阅 UndoRedoStateChanged。v3.0.0。</summary>
	private void SubscribeUndoRedoStateChanged(RepositoryUserControl repositoryUserControl)
	{
		if (_subscribedUndoRedoRepo == repositoryUserControl)
		{
			return;
		}
		if (_subscribedUndoRedoRepo != null)
		{
			_subscribedUndoRedoRepo.UndoRedoStateChanged -= OnUndoRedoStateChanged;
		}
		_subscribedUndoRedoRepo = repositoryUserControl;
		if (_subscribedUndoRedoRepo != null)
		{
			_subscribedUndoRedoRepo.UndoRedoStateChanged += OnUndoRedoStateChanged;
		}
	}

	private void OnUndoRedoStateChanged(object sender, EventArgs e)
	{
		// v3.4.1：AddUndoable 在 JobQueue 后台线程触发此事件，刷新 UI 必须切回 UI 线程，
		// 否则对 IsEnabled/Visibility 的跨线程访问会被吞掉，导致 commit 后撤销按钮不激活
		base.Dispatcher.Post(delegate
		{
			RefreshUndoRedoButtons();
		});
	}

	/// <summary>根据当前仓库的 UndoRedoStack 状态刷新按钮可用性和 tooltip。v3.0.0。</summary>
	private void RefreshUndoRedoButtons()
	{
		// v3.0.4：开关关闭时隐藏 Undo/Redo 按钮组
		bool enabled = ForkPlusSettings.Default.UndoRedoEnabled;
		UndoToolbarButton.IsVisible = enabled;
		UndoToolbarDropdownButton.IsVisible = enabled;
		RedoToolbarButton.IsVisible = enabled;
		RedoToolbarDropdownButton.IsVisible = enabled;
		RepositoryUserControl repo = _subscribedUndoRedoRepo;
		ReflogToolbarButton.IsVisible = true;
		ReflogToolbarButton.IsEnabled = repo != null;
		global::Avalonia.Controls.ToolTip.SetTip(ReflogToolbarButton,Preferences.PreferencesLocalization.Current("View Reflog..."));
		if (!enabled) return;
		bool canUndo = repo != null && repo.UndoRedoStack.CanUndo;
		bool canRedo = repo != null && repo.UndoRedoStack.CanRedo;
		UndoToolbarButton.IsEnabled = canUndo;
		UndoToolbarDropdownButton.IsEnabled = canUndo;
		RedoToolbarButton.IsEnabled = canRedo;
		RedoToolbarDropdownButton.IsEnabled = canRedo;
		string undoLabel = Preferences.PreferencesLocalization.Current("Undo");
		string redoLabel = Preferences.PreferencesLocalization.Current("Redo");
		global::Avalonia.Controls.ToolTip.SetTip(UndoToolbarButton,canUndo
			? undoLabel + ": " + repo.UndoRedoStack.LastUndoOperationName
			: undoLabel);
		global::Avalonia.Controls.ToolTip.SetTip(RedoToolbarButton,canRedo
			? redoLabel + ": " + repo.UndoRedoStack.LastRedoOperationName
			: redoLabel);
	}

	/// <summary>v3.0.4：供设置变更后调用，刷新 Undo/Redo 按钮可见性。</summary>
	public void RefreshUndoRedoVisibility()
	{
		RefreshUndoRedoButtons();
	}

	private void UndoToolbarDropdownButtonContextMenu_Opened(object sender, RoutedEventArgs e) =>
		PopulateHistoryMenu((ContextMenu)sender, false);

	private void RedoToolbarDropdownButtonContextMenu_Opened(object sender, RoutedEventArgs e) =>
		PopulateHistoryMenu((ContextMenu)sender, true);

	private void PopulateHistoryMenu(ContextMenu menu, bool redo)
	{
		menu.Items.Clear();
		var repo = _mainWindow?.TabManager.ActiveRepositoryUserControl;
		if (repo == null) return;

		string Tr(string key) => Preferences.PreferencesLocalization.Current(key);
		var stack = repo.UndoRedoStack;
		var entries = redo ? stack.RedoHistory : stack.AvailableUndos;
		menu.Items.Add(new HeaderMenuItem(Tr(redo ? "Redo History" : "Undo History")));
		menu.Items.Add(new Separator());
		int index = 1;
		foreach (var entry in entries)
		{
			string name = string.IsNullOrEmpty(entry.OperationName) ? Tr("(unknown)") : entry.OperationName;
			var item = new MenuItem { Header = $"{index++}. {name}" };
			string destination = entry.DeletedBranches != null ? string.Join(", ", entry.DeletedBranches.Keys)
				: $"{entry.CurrentBranchName ?? "HEAD"}  ·  {entry.HeadSha}";
			global::Avalonia.Controls.ToolTip.SetTip(item, $"{destination}\n{entry.TimestampUtc.ToLocalTime():g}");
			item.Click += (_, _) => repo.RestoreHistory(redo, entry);
			menu.Items.Add(item);
		}
		if (!redo && stack.LostCount > 0)
		{
			menu.Items.Add(new MenuItem
			{
				Header = Preferences.PreferencesLocalization.FormatCurrent("{0} older operations not in history", stack.LostCount),
				IsEnabled = false
			});
		}
		if (entries.Count > 0) menu.Items.Add(new Separator());
		var viewReflog = new MenuItem { Header = Tr("View Reflog...") };
		viewReflog.Click += (_, _) => ShowReflogWindow(repo);
		menu.Items.Add(viewReflog);
	}

	/// <summary>v3.4.0：打开 Reflog 视图窗口（非模态，可同时操作仓库）。</summary>
	private void ShowReflogWindow(RepositoryUserControl repo)
	{
		if (repo == null)
		{
			return;
		}
		ForkPlus.UI.Dialogs.ReflogWindow window = new ForkPlus.UI.Dialogs.ReflogWindow(repo);
		window.SetOwnerCompat(_mainWindow);
		window.ShowAtOwnerScreen(); // 修复链 23：跟随主窗口所在屏幕
	}

		private void InitializeAppearanceToolBarButtonContextMenu()
		{
			string language = ForkPlusSettings.Default.UiLanguage;
			ContextMenu contextMenu = AppearanceToolbarDropdownButton.ContextMenu;
			contextMenu.Items.Clear();
			contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Theme", language)));
			// v3.1.1：菜单分两段——非纯色主题直接列在主菜单，纯色主题（红/橙/黄/绿/青/蓝/紫）
			// 收拢到"纯色"二级菜单，按彩虹色排序。
			// 启用自定义颜色时所有主题项都不勾选（互斥语义），勾选自定义颜色项。
		bool useCustom = ForkPlusSettings.Default.UseCustomColors;
		ThemeType currentTheme = ForkPlusSettings.Default.Theme;
		foreach (ThemeType theme in ThemeTypeExtensions.AllThemes)
		{
			// 纯色主题不直接显示在主菜单，统一进"纯色"二级菜单
			if (theme.IsSolidColor()) continue;
			ThemeType themeCopy = theme;
			MenuItem themeMenuItem = MainWindow.Commands.SwitchApplicationTheme.CreateMenuItem(
				Preferences.PreferencesLocalization.Translate(theme.SkinName(), language), delegate
			{
				MainWindow.Commands.SwitchApplicationTheme.Execute(themeCopy);
			});
			themeMenuItem.IsChecked = !useCustom && currentTheme == theme;
			themeMenuItem.ToggleType= global::Avalonia.Controls.MenuItemToggleType.CheckBox;
			contextMenu.Items.Add(themeMenuItem);
		}
		// v3.1.1："纯色"二级菜单：父项作为子菜单容器（不设 IsCheckable，否则 WPF 会把 Click 当作
	// toggle IsChecked 而不是展开子菜单，且 TopLevelHeader 模板无右箭头提示，用户看不到入口）。
	// v3.4.1：移除父项 IsCheckable/IsChecked，与 Git LFS / Git Flow 等二级菜单写法一致。
	// 当前是否处于某个纯色主题，由子项的 IsChecked 反映。
	MenuItem solidColorsParent = new MenuItem
	{
		Header = Preferences.PreferencesLocalization.Translate("Solid Colors", language)
	};
		foreach (ThemeType solidTheme in ThemeTypeExtensions.SolidColorThemes)
		{
			ThemeType solidCopy = solidTheme;
			MenuItem subItem = MainWindow.Commands.SwitchApplicationTheme.CreateMenuItem(
				Preferences.PreferencesLocalization.Translate(solidTheme.SkinName(), language), delegate
			{
				MainWindow.Commands.SwitchApplicationTheme.Execute(solidCopy);
			});
			subItem.IsChecked = !useCustom && currentTheme == solidTheme;
			subItem.ToggleType= global::Avalonia.Controls.MenuItemToggleType.CheckBox;
			solidColorsParent.Items.Add(subItem);
		}
		contextMenu.Items.Add(solidColorsParent);
		// "自定义颜色"单一入口：点击打开编辑对话框，IsChecked 反映是否已启用自定义颜色覆盖。
		// 只要用户在对话框里改动过任意颜色并确认，UseCustomColors 即被置 true，此项自动勾选；
		// 与上方主题项互斥——启用自定义颜色时所有主题项不勾选。再次点击只是重新打开编辑对话框。
		MenuItem customColorsItem = new MenuItem
		{
			Header = Preferences.PreferencesLocalization.Translate("Custom Colors...", language),
			ToggleType = global::Avalonia.Controls.MenuItemToggleType.CheckBox,
			IsChecked = useCustom
		};
		customColorsItem.Click += delegate
		{
			var dialog = new ForkPlus.UI.Dialogs.CustomColorsDialog();
			dialog.SetOwnerAndCenter(global::Avalonia.Controls.TopLevel.GetTopLevel(this) as global::Avalonia.Controls.Window); // Migration note：WPF { Owner=TopLevel } → 链式扩展。
			dialog.ShowDialog();
			// 对话框关闭后刷新主题菜单（IsChecked 状态可能因 OK/Cancel 变化）
			InitializeAppearanceToolBarButtonContextMenu();
		};
		contextMenu.Items.Add(customColorsItem);
		var background = new MenuItem { Header = Preferences.PreferencesLocalization.Translate("Background image", language) + "…" };
		background.Click += (_, _) =>
		{
			var dialog = new ForkPlus.UI.Dialogs.WorkspaceBackgroundDialog();
			dialog.SetOwnerAndCenter(TopLevel.GetTopLevel(this) as Window);
			dialog.ShowDialog();
		};
		contextMenu.Items.Add(background);
		var compactMenu = new MenuItem
		{
			Header = Preferences.PreferencesLocalization.Translate("Compact menu bar", language),
			ToggleType = global::Avalonia.Controls.MenuItemToggleType.CheckBox,
			IsChecked = ForkPlusSettings.Default.CompactMenu
		};
		compactMenu.Click += (_, _) =>
		{
			ForkPlusSettings.Default.CompactMenu = compactMenu.IsChecked;
			ForkPlusSettings.Default.Save();
			_mainWindow?.UpdateMenuLayout();
		};
		contextMenu.Items.Add(compactMenu);
		var navigation = new MenuItem
		{
			Header = Preferences.PreferencesLocalization.Translate("Show navigation rail", language),
			ToggleType = global::Avalonia.Controls.MenuItemToggleType.CheckBox,
			IsChecked = ForkPlusSettings.Default.ShowNavigationRail
		};
		navigation.Click += (_, _) =>
		{
			ForkPlusSettings.Default.ShowNavigationRail = navigation.IsChecked;
			ForkPlusSettings.Default.Save();
			_mainWindow?.UpdateRailVisibility();
		};
		contextMenu.Items.Add(navigation);
			// WPF 版用负 Margin 让分隔线“向左延伸”；Avalonia 下会被菜单边框裁剪导致看不到。
			// 这里用普通 Separator，保证各分组（Theme / Language / Tab Layout / Commit List Layout）有清晰分隔。
			contextMenu.Items.Add(new Separator());
			contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Language", language)));
			foreach (Preferences.PreferencesLocalization.LanguageOption languageOption in Preferences.PreferencesLocalization.GetLanguages())
			{
				AddLanguageMenuItem(contextMenu.Items, languageOption.Code, languageOption.DisplayName);
			}
			contextMenu.Items.Add(new Separator());
			// v4.x："标签布局"组（主窗口仓库标签条 顶部/左侧/右侧），置于 Language 与
			// Commit List Layout 两组之间。勾选态由设置驱动，切换后经 TabBarLayoutChanged
			// 事件重建本菜单同步。
			contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Tab Layout", language)));
			foreach (TabBarLayout tabLayout in new TabBarLayout[] { TabBarLayout.Top, TabBarLayout.Left, TabBarLayout.Right })
			{
				TabBarLayout layoutCopy = tabLayout;
				MenuItem layoutItem = MainWindow.Commands.SwitchApplicationTheme.CreateMenuItem(Preferences.PreferencesLocalization.Translate(layoutCopy.LocalizeKey(), language), delegate
				{
					MainWindow.Commands.SwitchTabBarLayout.Execute(layoutCopy);
				});
				layoutItem.IsChecked = ForkPlusSettings.Default.TabBarLayout == layoutCopy;
				layoutItem.ToggleType = global::Avalonia.Controls.MenuItemToggleType.CheckBox;
				contextMenu.Items.Add(layoutItem);
			}
			contextMenu.Items.Add(new Separator());
			contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Commit List Layout", language)));
			// Migration note（2026-09-03，同 RefreshToolbar 根因）：_mainWindow/TabManager 在
			// MainWindow 构造完成前可能为 null（ApplicationThemeChanged 早于 Initialize 到达），
			// 对齐下一行的 _mainWindow?. 写法加空守卫，初始化前不构建"Commit List Layout"段。
			bool isEnabled = _mainWindow?.TabManager.ActiveRepositoryUserControl != null;
			foreach (var (mode, label) in new[]
			{
				(RevisionListOrientation.Automatic, "Fit to window"),
				(RevisionListOrientation.Horizontal, "Details below"),
				(RevisionListOrientation.Vertical, "Details on the right")
			})
			{
				var option = new MenuItem
				{
					Header = Preferences.PreferencesLocalization.Translate(label, language),
					IsEnabled = isEnabled,
					ToggleType = MenuItemToggleType.Radio,
					IsChecked = ForkPlusSettings.Default.RevisionListOrientation == mode
				};
				option.Click += (_, _) => MainWindow.Commands.SwitchRevisionListOrientation.Execute(mode);
				contextMenu.Items.Add(option);
			}
			contextMenu.AttachCloseOnLeafItemClick();
		}

		private static void AddLanguageMenuItem(ItemCollection items, string language, string title)
		{
			MenuItem menuItem = new MenuItem
			{
				Header = title,
				IsChecked = ForkPlusSettings.Default.UiLanguage == language
			};
			menuItem.Click += delegate
			{
				ForkPlusSettings.Default.UiLanguage = language;
				MainWindow.Instance?.ApplyLocalization();
			};
			items.Add(menuItem);
		}

		private void StashToolbarDropdownButtonContextMenu_Opened(object sender, RoutedEventArgs e)
		{
			string language = ForkPlusSettings.Default.UiLanguage;
			ContextMenu contextMenu = sender as ContextMenu;
			contextMenu.Items.Clear();
			contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Recent Stashes", language)));
			RepositoryUserControl repositoryUserControl = _mainWindow?.TabManager.ActiveRepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			StashRevision[] array = repositoryUserControl.RepositoryData?.Stashes.Items;
			if (array == null)
			{
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			// 修复（2026-09-29，"贮藏区空时『最近贮藏』与『保存快照』之间出现两条分隔线"）：
			// 贮藏列表为空时下面的循环一个菜单项都不加，循环前后两条固定 Separator 相邻
			// → 双分隔线。首条 Separator 改为仅在有贮藏条目时添加（此处直接 Items.Add，
			// 不经过 MenuExtensions.SetItems 的相邻 Separator 去重逻辑）。
			if (array.Length != 0)
			{
				contextMenu.Items.Add(new Separator());
			}
			for (int i = 0; i < array.Length && i < 15; i++)
			{
				StashRevision stashRevision = array[i];
				MenuItem newItem = RepositoryUserControl.Commands.ShowApplyStashWindow.CreateMenuItem(stashRevision.Message, delegate
				{
					RepositoryUserControl.Commands.ShowApplyStashWindow.Execute(repositoryUserControl, stashRevision);
				});
				contextMenu.Items.Add(newItem);
			}
			contextMenu.Items.Add(new Separator());
			MenuItem newItem2 = RepositoryUserControl.Commands.ShowSaveSnapshotWindow.CreateMenuItem(Preferences.PreferencesLocalization.Translate("Save Snapshot...", language), delegate
			{
				RepositoryUserControl.Commands.ShowSaveSnapshotWindow.Execute(repositoryUserControl, gitModule);
			});
			contextMenu.Items.Add(newItem2);
		}

		private void BranchToolbarDropdownButtonContextMenu_Opened(object sender, RoutedEventArgs e)
		{
			ContextMenu contextMenu = sender as ContextMenu;
			contextMenu.Items.Clear();
			RepositoryUserControl repositoryUserControl = _mainWindow?.TabManager.ActiveRepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			RepositoryData repositoryData = repositoryUserControl.RepositoryData;
			if (repositoryData == null)
			{
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			RepositoryReferences references = repositoryData.References;
			LocalBranch activeBranch = references.ActiveBranch;
			string language = ForkPlusSettings.Default.UiLanguage;
			contextMenu.Items.Add(MainWindow.Commands.ShowCreateBranchWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowCreateBranchWindow.Execute(repositoryUserControl, null);
			}));
			contextMenu.Items.Add(MainWindow.Commands.ShowCreateWorktreeWindow.CreateMenuItem(delegate
			{
				MainWindow.Commands.ShowCreateWorktreeWindow.Execute(repositoryUserControl);
			}));
			_ = AddWorktreeItemsAsync(contextMenu, gitModule.Path, path =>
			{
				var tabs = _mainWindow.TabManager;
				if (tabs.ActiveRepositoryUserControl != repositoryUserControl) return;
				if (tabs.ActiveGitMmUserControl?.SelectOverviewEntry(path) == true) return;
				if (!tabs.OpenOverviewEntry(path, false))
					new ForkPlus.UI.Dialogs.ErrorWindow(Preferences.PreferencesLocalization.Current("Repository unavailable") + Environment.NewLine + path).ShowDialog();
			});
			if (repositoryData.GitFlowSettings != null)
			{
				contextMenu.Items.Add(new Separator());
				contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Git Flow", language)));
				contextMenu.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartFeatureWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowStartFeatureWindow.Execute(repositoryUserControl, gitModule);
				}));
				contextMenu.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartReleaseWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowStartReleaseWindow.Execute(repositoryUserControl, gitModule);
				}));
				contextMenu.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartHotfixWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowStartHotfixWindow.Execute(repositoryUserControl, gitModule);
				}));
				LocalBranch localBranch = activeBranch;
				if (localBranch != null && localBranch.IsFeatureBranch(repositoryData.GitFlowSettings))
				{
					contextMenu.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishFeatureWindow.CreateMenuItem(string.Format(Preferences.PreferencesLocalization.Translate("Finish '{0}'...", language), activeBranch.Name), delegate
					{
						RepositoryUserControl.Commands.ShowGitFlowFinishFeatureWindow.Execute(repositoryUserControl, gitModule, repositoryData, activeBranch);
					}));
				}
				else
				{
					LocalBranch localBranch2 = activeBranch;
					if (localBranch2 != null && localBranch2.IsReleaseBranch(repositoryData.GitFlowSettings))
					{
						contextMenu.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishReleaseWindow.CreateMenuItem(string.Format(Preferences.PreferencesLocalization.Translate("Finish '{0}'...", language), activeBranch.Name), delegate
						{
							RepositoryUserControl.Commands.ShowGitFlowFinishReleaseWindow.Execute(repositoryUserControl, gitModule, repositoryData, activeBranch);
						}));
					}
					else
					{
						LocalBranch localBranch3 = activeBranch;
						if (localBranch3 != null && localBranch3.IsHotfixBranch(repositoryData.GitFlowSettings))
						{
							contextMenu.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishHotfixWindow.CreateMenuItem(string.Format(Preferences.PreferencesLocalization.Translate("Finish '{0}'...", language), activeBranch.Name), delegate
							{
								RepositoryUserControl.Commands.ShowGitFlowFinishHotfixWindow.Execute(repositoryUserControl, gitModule, repositoryData, activeBranch);
							}));
						}
					}
				}
			}
			CommitGraphCache commitGraphCache = repositoryUserControl.CommitGraphCache;
			if (commitGraphCache == null)
			{
				return;
			}
			LocalBranch localBranch4 = references.LocalMain(gitModule);
			if (localBranch4 == null)
			{
				return;
			}
			RemoteBranch remoteBranch = references.Upstream(localBranch4);
			if (remoteBranch == null)
			{
				return;
			}
			Branch mainBranch = references.MainBranch(gitModule, commitGraphCache);
			// 隐藏 Lean Branching 选项（2026-09-10）：下拉菜单里的 Lean Branching 分组
			// （Start Branch / Sync / Finish）暂不对外暴露，整块移除。
			// if (mainBranch != null)
			// {
			// 	contextMenu.Items.Add(new Separator());
			// 	contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Lean Branching", language)));
			// 	contextMenu.Items.Add(RepositoryUserControl.Commands.ShowLeanBranchingStartWindow.CreateMenuItem(...));
			// 	contextMenu.Items.Add(RepositoryUserControl.Commands.LeanBranchingSync.CreateMenuItem(...));
			// 	contextMenu.Items.Add(RepositoryUserControl.Commands.ShowLeanBranchingFinishWindow.CreateMenuItem(...));
			// }
		}

		// Fetch only while the menu is open. Keep rows in Git order while status
		// arrives so a late result never moves the click target under the pointer.
		internal static async Task AddWorktreeItemsAsync(ContextMenu menu, string path, Action<string> open)
		{
			using var work = new CancellationTokenSource();
			void Stop(object sender, RoutedEventArgs e) => work.Cancel();
			menu.Closed += Stop;
			try
			{
				var entries = await Task.Run(() => WorkspaceScanner.WorktreesAsync(path, work.Token), work.Token);
				if (work.IsCancellationRequested || entries.Count < 2) return;
				string T(string text) => Preferences.PreferencesLocalization.Current(text);
				menu.Items.Add(new Separator());
				menu.Items.Add(new HeaderMenuItem(T("Switch worktree")));
				var labels = new Dictionary<string, TextBlock>(WorkspaceScanner.PathComparer);
				foreach (var entry in entries)
				{
					bool current = WorkspaceScanner.PathComparer.Equals(System.IO.Path.TrimEndingDirectorySeparator(path), entry.Path);
					string name = entry.BranchName ?? entry.Name;
					if (entry.IsMain) name += "   ·   " + T("Main worktree");
					if (entry.IsLocked) name += "   ·   " + T("Locked");
					if (current) name = "✓   " + name;
					var panel = new StackPanel { MaxWidth = 415, Margin = new Thickness(0, 2) };
					var status = new TextBlock { Text = entry.IsBare ? T("Bare repository") :
						entry.IsPrunable ? T("Prunable") : T("Loading..."), FontSize = 12 };
					var header = new DockPanel();
					DockPanel.SetDock(status, Dock.Right);
					status.Margin = new Thickness(12, 0, 0, 0);
					header.Children.Add(status);
					header.Children.Add(new TextBlock { Text = name, FontWeight = FontWeight.Medium,
						TextTrimming = TextTrimming.CharacterEllipsis });
					panel.Children.Add(header);
					panel.Children.Add(new TextBlock { Text = entry.Path, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
					var row = new MenuItem { Header = panel, Tag = entry, IsEnabled = !current && !entry.IsBare && !entry.IsPrunable };
					global::Avalonia.Controls.ToolTip.SetTip(row, entry.Path +
						(string.IsNullOrWhiteSpace(entry.LockReason) ? "" : Environment.NewLine + entry.LockReason));
					row.Click += (_, _) => open(entry.Path);
					menu.Items.Add(row);
					labels[entry.Path] = status;
				}
				await WorkspaceScanner.ScanAsync(entries, snapshot => Dispatcher.UIThread.Post(() =>
				{
					if (work.IsCancellationRequested || snapshot.Entry.IsBare || snapshot.Entry.IsPrunable) return;
					labels[snapshot.Entry.Path].Text = snapshot.Error != null ? T("Unavailable") :
						snapshot.Conflicts > 0 ? T("Conflicts") + " " + snapshot.Conflicts :
						snapshot.Changed > 0 ? T("Local changes") + " " + snapshot.Changed : T("Clean");
				}), work.Token);
			}
			catch (OperationCanceledException) when (work.IsCancellationRequested) { }
			catch (Exception ex) { Log.Warn("Worktree menu unavailable: " + ex.Message); }
			finally { menu.Closed -= Stop; }
		}

		private void OpenInDropDownButtonContextMenu_Opened(object sender, RoutedEventArgs e)
		{
			ContextMenu contextMenu = sender as ContextMenu;
			contextMenu.Items.Clear();
			RepositoryUserControl activeRepositoryUserControl = _mainWindow.TabManager.ActiveRepositoryUserControl;
			if (activeRepositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = activeRepositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			global::Avalonia.Media.IImage consoleIcon = global::ForkPlus.UI.Theme.ConsoleIcon;
			if (!(ForkPlusSettings.Default.ShellTool is ShellTool.Default))
			{
				contextMenu.Items.Add(MainWindow.Commands.OpenRepositoryInDefaultShellTool.CreateMenuItem(new Image
				{
					Source = consoleIcon
				}, delegate
				{
					MainWindow.Commands.OpenRepositoryInDefaultShellTool.Execute(gitModule);
				}));
			}
			contextMenu.Items.Add(MainWindow.Commands.OpenRepositoryInShellTool.CreateMenuItem(new Image
			{
				Source = consoleIcon
			}, delegate
			{
				MainWindow.Commands.OpenRepositoryInShellTool.Execute(gitModule);
			}));
			Image icon = new Image
			{
				Source = global::ForkPlus.UI.Theme.OpenInIcon
			};
			contextMenu.Items.Add(MainWindow.Commands.OpenRepositoryInFileExplorer.CreateMenuItem(icon, delegate
			{
				MainWindow.Commands.OpenRepositoryInFileExplorer.Execute(gitModule);
			}));
			// v3.9.1：检测当前仓库项目类型，用于智能过滤 IDE 菜单项
			ProjectType projectType = ProjectTypeDetector.Detect(gitModule.Path);
			ExternalProjectEditor[] availableEditors = ExternalProjectEditor.GetAvailableEditors();
			// v3.9.1：只显示"已安装 ∧ (匹配项目类型 ∨ 通用编辑器)"的 IDE
			List<ExternalProjectEditor> filteredProjectEditors = new List<ExternalProjectEditor>();
			for (int i = 0; i < availableEditors.Length; i++)
			{
				ProjectType rec = availableEditors[i].RecommendedProjectTypes;
				if (rec == ProjectType.Unknown || (rec & projectType) != ProjectType.Unknown)
				{
					filteredProjectEditors.Add(availableEditors[i]);
				}
			}
			if (filteredProjectEditors.Count != 0)
			{
				contextMenu.Items.Add(new Separator());
				foreach (ExternalProjectEditor editor2 in filteredProjectEditors)
				{
					string[] projectFilePaths = editor2.GetProjectFilePaths(gitModule.Path);
					foreach (string absoluteProjectFilePath in projectFilePaths)
					{
						string text = PathHelper.RelativePathOrFileName(gitModule.Path, absoluteProjectFilePath);
						Image icon2 = new Image
						{
							Source = editor2.Icon
						};
						contextMenu.Items.Add(MainWindow.Commands.OpenRepositoryInExternalEditor.CreateMenuItem("Open '" + text + "' in " + editor2.Name, delegate
						{
							editor2.OpenProject(absoluteProjectFilePath);
						}, isEnabled: true, icon2));
					}
				}
			}
			ExternalRepositoryEditor[] availableEditors2 = ExternalRepositoryEditor.GetAvailableEditors();
			// v3.9.1：同样按项目类型过滤仓库级编辑器（VSCode/Cursor 等通用编辑器 RecommendedProjectTypes=Unknown 保留）
			List<ExternalRepositoryEditor> filteredRepositoryEditors = new List<ExternalRepositoryEditor>();
			for (int i = 0; i < availableEditors2.Length; i++)
			{
				ProjectType rec = availableEditors2[i].RecommendedProjectTypes;
				if (rec == ProjectType.Unknown || (rec & projectType) != ProjectType.Unknown)
				{
					filteredRepositoryEditors.Add(availableEditors2[i]);
				}
			}
			if (filteredRepositoryEditors.Count != 0)
			{
				foreach (ExternalRepositoryEditor editor in filteredRepositoryEditors)
				{
					Image icon3 = new Image
					{
						Source = editor.Icon
					};
					contextMenu.Items.Add(MainWindow.Commands.OpenRepositoryInExternalEditor.CreateMenuItem("Open in " + editor.Name, delegate
					{
						MainWindow.Commands.OpenRepositoryInExternalEditor.Execute(gitModule, editor);
					}, isEnabled: true, icon3));
				}
			}
			Remote[] array3 = activeRepositoryUserControl.RepositoryData?.Remotes.Items.ToSortedArray(Remote.ComparerIgnoreCaseNumeric);
			if (array3 != null && array3.Length != 0)
			{
				contextMenu.Items.Add(new Separator());
				foreach (Remote remote in array3)
				{
					string text2 = remote.RemoteType.FriendlyName();
					if (text2 == null)
					{
						continue;
					}
					string repositoryWebpageUrl = new RepositoryUrlBuilder(remote).RepositoryWebpageUrl;
					if (repositoryWebpageUrl != null)
					{
						string header = ((array3.Length > 1) ? ("View " + remote.Name + " on " + text2) : ("View on " + text2));
						contextMenu.Items.Add(MainWindow.Commands.OpenUrl.CreateMenuItem(header, delegate
						{
							MainWindow.Commands.OpenUrl.Execute(repositoryWebpageUrl);
						}, isEnabled: true, new Image
						{
							Source = remote.Icon
						}));
					}
				}
			}
			CustomCommand[] customCommands = CustomCommandManager.Current.GetCustomCommands(activeRepositoryUserControl.RepositoryData, CustomCommandTarget.Repository);
			if (customCommands.Length == 0)
			{
				return;
			}
			contextMenu.Items.Add(new Separator());
			int count = contextMenu.Items.Count;
			CustomCommand[] array4 = customCommands;
			foreach (CustomCommand customCommand in array4)
			{
				if (customCommand.OS.IsSupported())
				{
					CustomCommandEnvironment env = new CustomCommandEnvironment(gitModule);
					customCommand.AddCustomCommandItem(activeRepositoryUserControl, env, customCommand.Name.Split(Consts.Chars.Slash), 0, contextMenu.Items, count);
				}
			}
		}

		private void InitializeWorkspacesToolbarDropdownButtonContextMenu()
		{
			string language = ForkPlusSettings.Default.UiLanguage;
			ContextMenu contextMenu = WorkspacesToolbarDropdownButton.ContextMenu;
			contextMenu.Items.Clear();
			contextMenu.Items.Add(new HeaderMenuItem(Preferences.PreferencesLocalization.Translate("Workspaces", language)));
			ForkPlusSettings.WorkspacesSettings workspaces = ForkPlusSettings.Default.Workspaces;
			Workspace activeWorkspace = workspaces.ActiveWorkspace;
			Workspace[] all = workspaces.All;
			foreach (Workspace workspace in all)
			{
				bool isActive = workspace == activeWorkspace;
				AddWorkspaceItem(contextMenu.Items, workspace.Name.Split(Consts.Chars.Slash), 0, workspace, isActive);
			}
			contextMenu.Items.Add(new Separator());
			MenuItem newItem = MainWindow.Commands.ShowConfigureWorkspacesWindow.CreateMenuItem(delegate
			{
				MainWindow.Commands.ShowConfigureWorkspacesWindow.Execute();
			});
			contextMenu.Items.Add(newItem);
			contextMenu.AttachCloseOnLeafItemClick();
		}

		private static void AddWorkspaceItem(ItemCollection menuItems, string[] path, int pathIndex, Workspace workspace, bool isActive)
		{
			string text = path[pathIndex];
			if (pathIndex < path.Length - 1)
			{
				AddWorkspaceItem(FindOrCreateFolderItem(menuItems, text).Items, path, pathIndex + 1, workspace, isActive);
				return;
			}
			MenuItem menuItem = new MenuItem
			{
				Header = text
			};
			menuItem.Click += delegate
			{
				if (!isActive)
				{
					MainWindow.Commands.SwitchWorkspace.Execute(workspace);
				}
			};
			menuItem.IsChecked = isActive;
			menuItems.Add(menuItem);
		}

		private static MenuItem FindOrCreateFolderItem(ItemCollection menuItems, string name)
		{
			foreach (MenuItem item in (IEnumerable)menuItems)
			{
				if (item.Header.ToString().Equals(name, StringComparison.OrdinalIgnoreCase) && item.Items.Count > 0)
				{
					return item;
				}
			}
			MenuItem menuItem2 = new MenuItem
			{
				Header = name
			};
			menuItems.Add(menuItem2);
			return menuItem2;
		}

	}
}
