using System;
using ForkPlus.UI.WpfCompat;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Markup;
using ForkPlus.Accounts;
using ForkPlus.Git;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.QuickLaunch;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using NLog;
using NLog.Targets;
using ForkPlus.UI.Helpers;
using ForkPlus.Services;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI
{
	[global::Avalonia.Controls.Metadata.TemplatePartAttribute(Name = "PART_MainMenu", Type = typeof(Menu))]
	[global::Avalonia.Controls.Metadata.TemplatePartAttribute(Name = "Part_NotificationManagerToggleButton", Type = typeof(ToggleButton))]
	[global::Avalonia.Controls.Metadata.TemplatePartAttribute(Name = "NotificationManagerUserControl", Type = typeof(NotificationManagerUserControl))]
	public partial class MainWindow : CustomWindow, ILocalizableControl
	{
		private const string PartNameMainMenu = "PART_MainMenu";

		private const string PartNameNotificationManagerToggleButton = "Part_NotificationManagerToggleButton";

		private const string PartNameNotificationManagerUserControl = "NotificationManagerUserControl";

		public static readonly MainWindowCommands Commands = new MainWindowCommands();

		private MainWindowMenuManager _menuManager;

		private bool _startUpFinished;

		// 修复（2026-09-17，"每次启动主窗口缩成极小窗，settings.json Width/Height=0.0"）：
		// Closing 一次性守卫。Avalonia 关闭链路上 Window_Closing 会被二次触发——
		// Close() → Closing(第一次，句柄有效，保存正确几何) → PlatformImpl.Dispose() →
		// Closed 事件 → 本类构造函数挂的 lifetime.Shutdown() → DoShutdown 遍历
		// _windows（主窗口此刻尚未被 WindowClosedEvent 移除）→ 再次 CloseCore →
		// Closing(第二次)。第二次时 PlatformImpl 已销毁、Win32 句柄为 0，
		// GetWindowPlacement 静默失败，产出全零 WindowLocationState 并落盘——
		// 这就是用户 settings.json 里 Left/Top/Width/Height 恒为 0.0 的根因。
		// 保存动作只允许执行一次；二次触发直接跳过。
		private bool _closingStateSaved;

		private Menu _templatePartMainMenu;

		private ToggleButton _templatePartNotificationManagerToggleButton;

		private NotificationManagerUserControl _templatePartNotificationManagerUserControl;

		private readonly AutomaticBackgroundFetchManager _automaticBackgroundFetchManager = new AutomaticBackgroundFetchManager();

		private readonly UpdateCheckManager _updateCheckManager = new UpdateCheckManager();

		private readonly RepositoryStatusManager _repositoryStatusManager = new RepositoryStatusManager();

		private bool _preventRefreshAfterChildDialogClose;

		private string _preventRefreshAfterChildDialogCloseReason;

		private DateTime _lastActivationStatusRefreshTime = DateTime.MinValue;

		private string _lastActivationStatusRefreshRepositoryPath;

		private bool IsDesignMode => global::ForkPlus.DesignTimeHelper.IsInDesignMode();

		[Null]
		public static MainWindow Instance => (global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;

		[Null]
		public static RepositoryUserControl ActiveRepositoryUserControl => Instance?.TabManager.ActiveRepositoryUserControl;

		public TabManager TabManager { get; }

		/// <summary>
		/// 应用主窗口标签条布局（顶部/左侧/右侧）。v4.x：由 SwitchTabBarLayoutCommand 调用，
		/// 启动时的初值由 ClosableTabControl 构造函数直接读设置，不经此处。
		/// </summary>
		public void ApplyTabBarLayout()
		{
			TabControl.ApplyTabBarLayout(ForkPlusSettings.Default.TabBarLayout);
		}

		public JobQueue JobQueue { get; }

		private int _workspaceImageGeneration;

		private async void RestoreWorkspaceImage(object sender, EventArgs e)
		{
			if (!ForkPlusSettings.Default.WorkspaceImageEnabled || WorkspaceImage.Source != null) return;
			int generation = ++_workspaceImageGeneration;
			try
			{
				var image = await Task.Run(() => WorkspaceBackground.Read(WorkspaceBackground.Location).Image);
				if (generation == _workspaceImageGeneration) SetWorkspaceImage(image);
				else image.Dispose();
			}
			catch (Exception ex) { Log.Warn("Could not load workspace background: " + ex.Message); }
		}

		internal void SetWorkspaceImage(Avalonia.Media.Imaging.Bitmap image)
		{
			_workspaceImageGeneration++;
			var previous = WorkspaceImage.Source as IDisposable;
			WorkspaceImage.Source = image;
			WorkspaceImage.Opacity = ForkPlusSettings.Default.WorkspaceImageOpacity / 100d;
			WorkspaceBackground.SetSurfaces(TabControl, image != null);
			if (!ReferenceEquals(previous, image)) previous?.Dispose();
		}

		public MainWindow()
		{
			bool flag = global::ForkPlus.DesignTimeHelper.IsInDesignMode();
			if (!flag)
			{
				if (OperatingSystem.IsWindowsVersionAtLeast(10) && TryGetPlatformHandle()?.HandleDescriptor == "HWND")
					EnableNativeWindowFrame();

				Application.Current?.RefreshInterfaceFonts();
				Application.Current?.RefreshLayoutScaling();
				StartupTimeReporter.MainWindowCreated();
				foreach (Target configuredNamedTarget in LogManager.Configuration.ConfiguredNamedTargets)
				{
					Log.Info("Log target: " + configuredNamedTarget.Name);
				}
				base.Closed += delegate
				{
					(global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
				};
			}
			InitializeComponent();
			Opened += RestoreWorkspaceImage;
			Deactivated += (_, _) => _menuManager?.Dismiss();
			AddHandler(PointerPressedEvent, (_, e) => _menuManager?.DismissIfOutside(e.Source as Visual),
				RoutingStrategies.Tunnel, handledEventsToo: true);
			Closed += (_, _) =>
			{
				_workspaceImageGeneration++;
				(WorkspaceImage.Source as IDisposable)?.Dispose();
			};
			// Migration note：WPF Window.OnDrop override → Avalonia DragDrop.DropEvent 订阅转发。
			global::Avalonia.Input.DragDrop.SetAllowDrop(this, true);
			AddHandler(global::Avalonia.Input.DragDrop.DropEvent, (s, e) => OnDrop(e));
			base.IsTitleVisible = ForkPlusSettings.Default.Workspaces.ShowInTitle || App.IsDebug;
			if (flag)
			{
				base.Title = App.AppName ?? "Fork";
				return;
			}
			JobQueue = new JobQueue();
			Toolbar.Initialize(this);
			RefreshTitle();
			base.SizeChanged += MainWindow_SizeChanged;
			// Migration note（根因）：WPF 里 Closing/Activated 在 XAML 或基类接线，迁移后丢失——
			// Window_Closing（保存窗口位置+会话）与 Window_Activated（启动完成标记+激活刷新）
			// 从未执行：窗口位置永不保存、_startUpFinished 恒 false、激活时仓库不刷新。
			base.Closing += Window_Closing;
			base.Activated += Window_Activated;
			// 预同步几何（Width/Height 是 DIP 属性，Show 前设置可避免 1000x600 → 恢复尺寸的闪跳；
			// Position 在 OnOpened 里恢复（需要窗口句柄）。
			// 修复（2026-09-10，"每次启动都是小窗口，前一次最大化没继承"）：
			// 原先最大化状态只在 OnOpened 里用 window.WindowState=Maximized 恢复，但实测在
			// SystemDecorations.None 的自绘 chrome 窗口上，OnOpened 时设 WindowState 不可靠
			//（平台层时序问题），窗口仍停在构造期设的 Width/Height（小窗口）。改为在 Show 前
			//（构造期）直接设 WindowState=Maximized——Avalonia 在 Show 时按该属性值打开窗口，
			// 窗口直接以最大化出现，不再依赖 OnOpened 的后置恢复。Width/Height 仍作为还原矩形。
		WindowLocationState windowLocationState = ForkPlusSettings.Default.MainWindowLocationState;
		if (windowLocationState.WindowState != global::Avalonia.Controls.WindowState.Minimized)
		{
			// 修复（2026-09-17）：恢复端零值兜底——历史上关闭链路可能把 0×0 写进
			// settings.json（见 _closingStateSaved 注释），构造期直接应用 0 会把窗口
			// 初始化为极小窗。无效尺寸回退默认 1000×600（与 SetWindowLocationState
			// 及 Decode 拒绝三重防线同口径）。
			base.Width = (WindowLocationStateExtensions.IsValidDimension(windowLocationState.Width) ? windowLocationState.Width : 1000.0);
			base.Height = (WindowLocationStateExtensions.IsValidDimension(windowLocationState.Height) ? windowLocationState.Height : 600.0);
				// 修复（2026-09-10，"最大化启动时矩形挡界面"）：不在构造期设 WindowState=Maximized——
				// 此时窗口未 Show，Win32 未真正最大化，Avalonia 属性=Maximized 与 Win32 实际
				// (Normal)不一致会引发布局/渲染竞态（矩形挡界面 + 误存小窗口）。
				// 最大化改在 OnOpened 里、延迟到下一渲染帧（窗口已 Show + 布局完成）再设。
			}
			(global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow = this;
			TabManager = new TabManager(TabControl);
			TabControl.SelectedTabItemChanged += (_, _) => UpdateRailSelection();
			SizeChanged += (_, _) => UpdateRailVisibility();
			UpdateRailVisibility();
			LocalizeNavigation();
		}

		internal void UpdateMenuLayout() => _menuManager?.ApplyMenuLayout();

		internal void UpdateRailVisibility()
		{
			NavigationRail.IsVisible = ForkPlusSettings.Default.ShowNavigationRail &&
				(Bounds.Width == 0 || (Bounds.Width >= 930 && Bounds.Height >= 390));
		}

		private void UpdateRailSelection()
		{
			var mode = TabManager.ActiveTab?.Mode;
			RailRepositories.Classes.Set("current", mode == TabItemMode.RepositoryManager);
			RailOverview.Classes.Set("current", mode == TabItemMode.Workspace);
		}

		private void LocalizeNavigation()
		{
			static void Describe(Button button, string key, string shortcut = null)
			{
				string text = PreferencesLocalization.Current(key).TrimEnd('.');
				ToolTip.SetTip(button, shortcut == null ? text : $"{text}  ({shortcut})");
				button.SetValue(ToolTip.PlacementProperty, PlacementMode.Right);
				global::Avalonia.Automation.AutomationProperties.SetName(button, text);
			}
			Describe(RailRepositories, "Repository Manager", "Ctrl+T");
			Describe(RailOverview, Commands.ShowWorkspaceOverview.Title);
			Describe(RailOpen, Commands.OpenRepository.Title, "Ctrl+O");
			Describe(RailClone, Commands.ShowCloneWindow.Title, "Ctrl+N");
			Describe(RailGuide, Commands.ShowOnboardingTour.Title);
			Describe(RailSettings, Commands.ShowPreferencesWindow.Title, "Ctrl+,");
		}

		private void RailRepositories_Click(object sender, RoutedEventArgs e) => TabManager.NewTab();
		private void RailOverview_Click(object sender, RoutedEventArgs e) => TabManager.ShowWorkspaceOverview();
		private void RailOpen_Click(object sender, RoutedEventArgs e) => Commands.OpenRepository.Execute();
		private void RailClone_Click(object sender, RoutedEventArgs e) => Commands.ShowCloneWindow.Execute();
		private void RailGuide_Click(object sender, RoutedEventArgs e) => Commands.ShowOnboardingTour.Execute();
		private void RailSettings_Click(object sender, RoutedEventArgs e)
		{
			Commands.ShowPreferencesWindow.Execute();
		}

		// 修复（2026-09-05，测试宿主 Stack overflow）：ApplyLocalization 末尾把本轮刷新扇出给
		// lifetime.Windows 里其他 ILocalizableControl 窗口；本类自身就实现该接口，当窗口集合
		// 里有 ≥2 个 MainWindow（测试环境多窗口并存；真实用户场景主窗+偏好窗同理可构造出
		// 跨窗互调链）时，A→B→A 无守卫互调无限递归爆栈（实证：全量测试尾部 test host 崩溃，
		// 栈帧 ApplyLocalization 连续出现）。本地化刷新幂等：一轮分发进行中，后续扇出请求
		// 直接跳过即可（同一轮里文案已刷新过）。
		private static bool _localizationDispatchInProgress;

		public void ApplyLocalization()
	{
		if (_localizationDispatchInProgress)
		{
			return;
		}
		_localizationDispatchInProgress = true;
		try
		{
			ApplyLocalizationCore();
		}
		finally
		{
			_localizationDispatchInProgress = false;
		}
	}

		private void ApplyLocalizationCore()
	{
		// v5.0.3：向插件广播语言热切换——插件据此重刷自带本地化资源（含元数据多语言）。
		// 放在扇出其他控件之前，保证未挂载/缓存的插件实例也能收到语言变更。
		global::ForkPlus.Plugins.PluginEnvironment.RaiseLanguageChanged(ForkPlusSettings.Default.UiLanguage);
		_menuManager?.ApplyLocalization();
		Toolbar.ApplyLocalization();
		TabStripNavigation.ApplyLocalization(TabControl);
		LocalizeNavigation();
		TabManager?.RefreshTabTitles();
		if (_templatePartNotificationManagerToggleButton != null)
		{
			global::Avalonia.Controls.ToolTip.SetTip(_templatePartNotificationManagerToggleButton,PreferencesLocalization.Translate("Notifications", ForkPlusSettings.Default.UiLanguage));
		}
		// 通知按钮弹出面板的 HeaderLabel 也需要随语言切换刷新；本控件实例在 ControlTemplate
		// 内一次性构造，构造函数里的翻译只生效一次，之前必须重启客户端才更新（Bug v2.1.2）。
		_templatePartNotificationManagerUserControl?.ApplyLocalization();
		RepositoryUserControl activeRepositoryUserControl = ActiveRepositoryUserControl;
		if (activeRepositoryUserControl != null)
		{
			activeRepositoryUserControl.ApplyLocalization();
		}
		TabManager?.ActiveRepositoryManager?.ApplyLocalization();
		TabManager?.ActiveGitMmUserControl?.ApplyLocalization();
		foreach (Window window in (global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Windows)
		{
			if (window != this && window is ILocalizableControl localizableControl)
			{
				localizableControl.ApplyLocalization();
			}
		}
	}

		public void PreventRefreshAfterChildDialogClose(string reason)
		{
			_preventRefreshAfterChildDialogCloseReason = reason;
			_preventRefreshAfterChildDialogClose = true;
		}

		protected override void OnApplyTemplate(global::Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
	{
		base.OnApplyTemplate(e);
		if (IsDesignMode)
		{
			return;
		}
		// Only the empty/title column maps to HTCAPTION. Menu and caption buttons
		// remain client controls, and the top resize strip is still handled by CustomWindow.
		if (UsesNativeWindowFrame && e.NameScope.Find("PART_TitleDragArea") is Border dragArea)
		{
			global::Avalonia.Controls.Chrome.WindowDecorationProperties.SetElementRole(
				dragArea, WindowDecorationsElementRole.TitleBar);
		}
		if (base.Template.TryFindName<Menu>("PART_MainMenu", this, out _templatePartMainMenu))
		{
			_templatePartMainMenu.SetValue(WindowChrome.IsHitTestVisibleInChromeProperty, true);
			_menuManager = new MainWindowMenuManager(_templatePartMainMenu,
				e.NameScope.Find("PART_MenuToggle") as ToggleButton,
				e.NameScope.Find("PART_MenuStrip") as StackPanel,
				e.NameScope.Find("PART_MenuArea") as Grid);
		}
			if (base.Template.TryFindName<ToggleButton>("Part_NotificationManagerToggleButton", this, out _templatePartNotificationManagerToggleButton))
		{
			NotificationManager.Current.IsActiveChanged += delegate
			{
				_templatePartNotificationManagerToggleButton.Hide(!NotificationManager.Current.IsActive);
			};
			_templatePartNotificationManagerToggleButton.Hide(!NotificationManager.Current.IsActive);
			global::Avalonia.Controls.ToolTip.SetTip(_templatePartNotificationManagerToggleButton,PreferencesLocalization.Translate("Notifications", ForkPlusSettings.Default.UiLanguage));
		}
		// 缓存 ControlTemplate 内的 NotificationManagerUserControl 引用，
		// ApplyLocalization 时调用其 ApplyLocalization() 刷新 HeaderLabel.Text（Bug v2.1.2）。
		base.Template.TryFindName<NotificationManagerUserControl>(PartNameNotificationManagerUserControl, this, out _templatePartNotificationManagerUserControl);
		}

		public void RefreshTitle()
		{
			if (IsDesignMode)
			{
				base.Title = App.AppName ?? "Fork";
				return;
			}
			string text = (App.IsDebug ? (App.AppName + " [DEBUG]") : App.AppName);
			base.IsTitleVisible = ForkPlusSettings.Default.Workspaces.ShowInTitle || App.IsDebug;
			base.Title = (ForkPlusSettings.Default.Workspaces.ShowInTitle ? (text + " - " + ForkPlusSettings.Default.Workspaces.ActiveWorkspace.Name) : text);
		}

		public void RefreshRepositoriesStatus()
		{
			_repositoryStatusManager.Refresh();
		}

		public void ShowNotificationManager()
		{
			_templatePartNotificationManagerToggleButton.IsChecked = true;
		}

		// Migration note（根因）：WPF OnSourceInitialized 是窗口句柄创建后的虚方法回调，Avalonia 无此
		// 生命周期；原 protected void OnSourceInitialized 从未被调用（死代码），导致窗口位置/大小
		// 永不恢复（一直停在 XAML 默认 1000x600）。改在 OnOpened（Avalonia 等价时机）恢复。
		protected override void OnOpened(EventArgs e)
		{
			base.OnOpened(e);
			WindowLocationState windowLocationState = ForkPlusSettings.Default.MainWindowLocationState;
			if (windowLocationState.WindowState == global::Avalonia.Controls.WindowState.Minimized)
			{
				windowLocationState = new WindowLocationState(windowLocationState.Left, windowLocationState.Top, windowLocationState.Width, windowLocationState.Height, global::Avalonia.Controls.WindowState.Normal);
			}
		// 先同步几何属性到目标值（DIP），SetWindowLocationState 内部按平台走 Win32/Avalonia 路径
		// （Unix 路径负责 DIP→物理像素换算并处理最大化）。
		this.SetWindowLocationState(windowLocationState);
		// 修复（2026-09-10，"最大化启动时矩形挡界面"）：最大化状态延迟到下一渲染帧再设——
		// OnOpened 时窗口刚 Show，平台层/Win32 尚未完全就绪，此时设 WindowState=Maximized
		// 可能被后续布局还原，或与 Win32 实际状态不一致引发布局竞态（矩形挡界面）。
		// 延迟到 Render 优先级（窗口已 Show + 首帧布局/渲染完成、Win32 就绪）再设，
		// 保证 Avalonia 与 Win32 同步，最大化稳定生效，不再有矩形挡界面。
		if (windowLocationState.WindowState == global::Avalonia.Controls.WindowState.Maximized)
		{
			global::Avalonia.Threading.Dispatcher.UIThread.Post(
				delegate { base.WindowState = global::Avalonia.Controls.WindowState.Maximized; },
				global::Avalonia.Threading.DispatcherPriority.Render);
		}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (_menuManager?.OpenCompactMenu(e) == true)
			{
				e.Handled = true;
				return;
			}
			// The view may have no focused row just after opening or changing tabs.
			// Give focused editors and their own search handlers first refusal.
			if (!e.Handled && e.Key == Key.F && e.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control))
			{
				if (TabManager?.ActiveRepositoryManager is { } manager)
				{
					manager.FocusFilter();
					e.Handled = true;
					return;
				}
				if (TabManager?.ActiveRepositoryUserControl is { } repository && e.Source is not TextBox)
				{
					if (repository.ViewMode == RepositoryViewMode.RevisionViewMode)
						repository.Content.RevisionListViewUserControl.RevisionSearchPanelUserControl.ShowSearchBar();
					else if (repository.ViewMode == RepositoryViewMode.CommitViewMode)
						repository.Content.CommitUserControl.StageFileUserControl.FilterTextBox.FocusAndSelectAllText();
					else return;
					e.Handled = true;
					return;
				}
			}
			if (e.Key == Key.O && Keyboard.IsKeyDown(Key.LeftCtrl) && Keyboard.IsKeyDown(Key.LeftAlt))
			{
				e.Handled = true;
				RepositoryUserControl activeRepositoryUserControl = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl != null)
				{
					Commands.OpenRepositoryInFileExplorer.Execute(activeRepositoryUserControl.GitModule);
				}
				return;
			}
			if (e.Key == Key.V && KeyboardHelper.IsCtrlDown)
			{
				RepositoryUserControl activeRepositoryUserControl2 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl2 != null)
				{
					string text = ServiceLocator.Clipboard.GetText();
					if (text != null && (text.StartsWith("diff ") || text.StartsWith("From ")))
					{
						e.Handled = true;
						byte[] bytes = Encoding.UTF8.GetBytes(text);
						new ShowApplyPatchWindowCommand().Execute(activeRepositoryUserControl2, bytes);
						return;
					}
				}
			}
			base.OnKeyDown(e);
		}

		private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (_startUpFinished)
			{
				ForkPlusSettings.Default.MainWindowLocationState = this.GetWindowLocationState();
			}
		}

		// Migration note（根因）：原来是非 override 的 protected void（隐藏 CustomWindow 虚方法），
		// CustomWindow.PositionChanged → 虚方法 OnLocationChanged 永远分派到基类实现，
		// 本方法体（移动窗口时保存位置）从未执行。改为 override 修复分发链。
		protected override void OnLocationChanged(EventArgs e)
		{
			base.OnLocationChanged(e);
			if (_startUpFinished)
			{
				ForkPlusSettings.Default.MainWindowLocationState = this.GetWindowLocationState();
			}
		}

		// Migration note（根因）：同 OnLocationChanged——原为隐藏基类的死代码，改 override 接入
		// CustomWindow.OnPropertyChanged → OnStateChanged 分发链（状态切换时保存位置）。
		protected override void OnStateChanged(EventArgs e)
		{
			base.OnStateChanged(e);
			// 纯状态切换（最大化↔正常）若不伴随尺寸/位置变化，不会触发 SizeChanged/LocationChanged，
			// 此处补充保存，避免状态变更丢失。
			if (_startUpFinished)
			{
				ForkPlusSettings.Default.MainWindowLocationState = this.GetWindowLocationState();
			}
		}

		protected void OnDrop(DragEventArgs e)
		{
			if (e.WpfData().GetData(DataFormats.FileDrop) is string[] array && array.Length != 0)
			{
				string[] array2 = array;
				foreach (string path in array2)
				{
					global::ForkPlus.UI.Commands.OpenRepositoryCommand.OpenDirectory(TabManager, path);
				}
				e.Handled = true;
			}
		}

		private void ForkWindow_Loaded(object sender, RoutedEventArgs e)
	{
		if (IsDesignMode)
			{
				return;
			}
		StartupTimeReporter.MainWindowLoaded();
			_menuManager.Initialize();
			InitializeKeyBindings();
			TabManager.RestoreSession();
			Toolbar.RefreshWorkspacesButton();
			RefreshTitle();
			RefreshRepositoriesStatus();
			_updateCheckManager.Start();
			App.CliArguments.RunCommand();
			base.Dispatcher.Post(StartupTimeReporter.UIReady);
			// v4.1.0：首次启动新版本时弹"更新内容"（延迟一帧，等 CLI/首个渲染完成；
			// 模态弹窗挂起在独立 dispatcher 帧，不阻塞启动链路）
			// 新手引导（OnboardingManager）排在更新内容之前：首次用户先看界面导览，
			// 两个模态弹窗经 PushFrame 串行排队
			base.Dispatcher.Post(delegate
			{
				OnboardingManager.ShowIfFirstLaunch();
				ReleaseNotesManager.ShowIfFirstLaunchOfNewVersion();
			});
		}

		/// <summary>手动触发更新检测（由帮助菜单"Check for Updates..."调用）。</summary>
		public void CheckForUpdates()
		{
			// v5.7.1：禁用更新时，任何入口都不再发起检查。
			if (ForkPlus.Settings.ForkPlusSettings.Default.DisableUpdateCheck)
			{
				return;
			}
			_updateCheckManager.CheckNow();
		}

		private void InitializeKeyBindings()
		{
			this.AddCommandBinding(Commands.ActivateCommitView.CreateShortcutCommandBinding(delegate
			{
				Commands.ActivateCommitView.Execute();
			}));
			this.AddCommandBinding(Commands.ActivateRevisionList.CreateShortcutCommandBinding(delegate
			{
				Commands.ActivateRevisionList.Execute();
			}));
			this.AddCommandBinding(Commands.ActivateRepositoryTab.CreateShortcutCommandBinding(delegate
			{
				Commands.ActivateRepositoryTab.Execute();
			}));
			this.AddCommandBinding(Commands.ActivateSearchTab.CreateShortcutCommandBinding(delegate
			{
				Commands.ActivateSearchTab.Execute();
			}));
			this.AddCommandBinding(Commands.ShowHead.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowHead.Execute();
			}));
			this.AddCommandBinding(Commands.ToggleShowReflogInRevisionList.CreateShortcutCommandBinding(delegate
			{
				Commands.ToggleShowReflogInRevisionList.Execute();
			}));
			this.AddCommandBinding(Commands.CloseActiveTab.CreateShortcutCommandBinding(delegate
			{
				Commands.CloseActiveTab.Execute();
			}));
			this.AddCommandBinding(Commands.ReopenClosedTab.CreateShortcutCommandBinding(delegate
			{
				Commands.ReopenClosedTab.Execute();
			}));
			this.AddCommandBinding(Commands.NewTab.CreateShortcutCommandBinding(delegate
			{
				Commands.NewTab.Execute();
			}));
			this.AddCommandBinding(Commands.OpenRepository.CreateShortcutCommandBinding(delegate
			{
				Commands.OpenRepository.Execute();
			}));
			this.AddCommandBinding(Commands.RefreshRepositoryData.CreateShortcutCommandBinding(delegate
			{
				Commands.RefreshRepositoryData.Execute();
			}));
			this.AddCommandBinding(Commands.ShowCloneWindow.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowCloneWindow.Execute();
			}));
			this.AddCommandBinding(Commands.ShowInitGitMmRepositoryWindow.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowInitGitMmRepositoryWindow.Execute();
			}));
			this.AddCommandBinding(Commands.ShowCreateBranchWindow.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl8 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl8 != null)
				{
					Commands.ShowCreateBranchWindow.Execute(activeRepositoryUserControl8, null);
				}
			}));
			this.AddCommandBinding(Commands.ShowCreateRepositoryWindow.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowCreateRepositoryWindow.Execute();
			}));
			this.AddCommandBinding(Commands.ShowCreateTagWindow.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl7 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl7 != null)
				{
					Commands.ShowCreateTagWindow.Execute(activeRepositoryUserControl7, null);
				}
			}));
			this.AddCommandBinding(Commands.ShowFetchWindow.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl6 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl6 != null)
				{
					Commands.ShowFetchWindow.Execute(activeRepositoryUserControl6, activeRepositoryUserControl6.GitModule);
				}
			}));
			// WS8：QuickFetch Ctrl+Alt+Shift+F 归一为命令绑定（原先在 OnKeyUp 手工处理，
			// Execute 语义与手工分支完全一致：取活动仓库 → QuickFetch.Execute(repo, repo.GitModule)）。
			this.AddCommandBinding(Commands.QuickFetch.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControlForQuickFetch = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControlForQuickFetch != null)
				{
					Commands.QuickFetch.Execute(activeRepositoryUserControlForQuickFetch, activeRepositoryUserControlForQuickFetch.GitModule);
				}
			}));
			this.AddCommandBinding(Commands.ShowQuickLaunchWindow.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowQuickLaunchWindow.Execute();
			}));
			this.AddCommandBinding(Commands.ShowQuickLaunchCheckoutWindow.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowQuickLaunchCheckoutWindow.Execute();
			}));
			this.AddCommandBinding(Commands.ShowPullWindow.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowPullWindow.Execute(TabManager.ActiveRepositoryUserControl);
			}));
			this.AddCommandBinding(Commands.QuickPull.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl5 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl5 != null)
				{
					Commands.QuickPull.Execute(activeRepositoryUserControl5);
				}
			}));
			this.AddCommandBinding(Commands.ShowPushWindow.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl4 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl4 != null)
				{
					Commands.ShowPushWindow.Execute(activeRepositoryUserControl4);
				}
			}));
			this.AddCommandBinding(Commands.QuickPush.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl3 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl3 != null)
				{
					Commands.QuickPush.Execute(activeRepositoryUserControl3);
				}
			}));
			this.AddCommandBinding(Commands.SelectNextTab.CreateShortcutCommandBinding(delegate
			{
				Commands.SelectNextTab.Execute();
			}));
			this.AddCommandBinding(Commands.SelectPreviousTab.CreateShortcutCommandBinding(delegate
			{
				Commands.SelectPreviousTab.Execute();
			}));
			this.AddCommandBinding(Commands.ShowSaveStashWindow.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl2 = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl2 != null)
				{
					Commands.ShowSaveStashWindow.Execute(activeRepositoryUserControl2, activeRepositoryUserControl2.GitModule);
				}
			}));
			this.AddCommandBinding(Commands.OpenRepositoryInShellTool.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepositoryUserControl = TabManager.ActiveRepositoryUserControl;
				if (activeRepositoryUserControl != null)
				{
					Commands.OpenRepositoryInShellTool.Execute(activeRepositoryUserControl.GitModule);
				}
			}));
			this.AddCommandBinding(Commands.ToggleReferenceFilter.CreateShortcutCommandBinding(delegate
			{
				Commands.ToggleReferenceFilter.Execute();
			}));
			this.AddCommandBinding(Commands.IncreaseLayoutScale.CreateShortcutCommandBinding(delegate
			{
				Commands.IncreaseLayoutScale.Execute();
			}));
			this.AddCommandBinding(Commands.DecreaseLayoutScale.CreateShortcutCommandBinding(delegate
			{
				Commands.DecreaseLayoutScale.Execute();
			}));
			this.AddCommandBinding(Commands.ShowPreferencesWindow.CreateShortcutCommandBinding(delegate
			{
				Commands.ShowPreferencesWindow.Execute();
			}));
			this.AddCommandBinding(Commands.Undo.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepoForUndo = TabManager.ActiveRepositoryUserControl;
				if (activeRepoForUndo != null)
				{
					Commands.Undo.Execute(activeRepoForUndo);
				}
			}));
			this.AddCommandBinding(Commands.Redo.CreateShortcutCommandBinding(delegate
			{
				RepositoryUserControl activeRepoForRedo = TabManager.ActiveRepositoryUserControl;
				if (activeRepoForRedo != null)
				{
					Commands.Redo.Execute(activeRepoForRedo);
				}
			}));
		}

	// Migration note：WPF Closing 事件是 CancelEventHandler(CancelEventArgs)，
	// Avalonia Window.Closing 是 EventHandler<WindowClosingEventArgs>。
	private void Window_Closing(object sender, global::Avalonia.Controls.WindowClosingEventArgs e)
	{
		// 修复（2026-09-17）：见 _closingStateSaved——关闭链路上 Closing 可能被二次触发
		//（平台层已销毁），仅首次执行保存，防止全零状态覆盖正确几何。
		if (_closingStateSaved)
		{
			return;
		}
		_closingStateSaved = true;
		ForkPlusSettings.Default.MainWindowLocationState = this.GetWindowLocationStateX();
		TabManager.SaveSession();
		ForkPlusSettings.Default.Save();
	}

		private void Window_Activated(object sender, EventArgs e)
		{
			Log.Info("WindowActivated");
			// Key releases while another application is active never reach our window.
			TabManager?.ActiveRepositoryUserControl?.Content?.CommitUserControl?.RefreshModifierActions();
			if (!_startUpFinished)
			{
				_startUpFinished = true;
				return;
			}
			if (_preventRefreshAfterChildDialogClose || ChildDialogsAreNotAlreadyClosed())
			{
				Log.Info("Application Window Activated: skip (" + _preventRefreshAfterChildDialogCloseReason + ")");
				_preventRefreshAfterChildDialogCloseReason = null;
				_preventRefreshAfterChildDialogClose = false;
				return;
			}
			if (!ForkPlusSettings.Default.DisableRefreshOnAppActivation)
			{
				Log.Info("Application Window Activated");
				if (!RefreshActiveCommitViewStatus())
				{
					RepositoryUserControl activeRepositoryUserControl = TabManager.ActiveRepositoryUserControl;
					string repositoryPath = activeRepositoryUserControl?.GitModule?.Path ?? "";
					if (!ShouldSkipActivationRefresh(repositoryPath))
					{
						TabControl.SelectedTab?.Refresh();
						RefreshRepositoriesStatus();
					}
				}
			}
			if (ShowNewYearNotification.NotificationRequired)
			{
				new ShowNewYearNotification().Execute();
			}
		}

		// v3.10.2 修复：同仓库激活刷新节流。
		// 此前固定 10 秒：编辑器 ↔ ForkPlus 快速切换（<10s）时激活刷新被跳过，而 ForkPlus 没有
		// 文件监听/定时器等其他主动刷新手段 → 变更视图停留在旧快照上：
		// 文件明明改了却显示为"未变更"（点击无 diff、双击被过滤无法暂存），直到某次间隔 >10s 的
		// 激活才恢复——这也是"开一圈小乌龟回来就好了"的真正原因（往返耗时超过了节流窗口）。
		// 提交视图只刷 SubDomain.Status（一条 git status），代价小，节流降到 3 秒；
		// 完整仓库刷新（revision 视图）保持 10 秒防抖。
		private bool ShouldSkipActivationRefresh(string repositoryPath, double throttleSeconds = 10.0)
		{
			DateTime now = DateTime.UtcNow;
			if (string.Equals(repositoryPath, _lastActivationStatusRefreshRepositoryPath, StringComparison.OrdinalIgnoreCase) && now - _lastActivationStatusRefreshTime < TimeSpan.FromSeconds(throttleSeconds))
			{
				return true;
			}
			_lastActivationStatusRefreshRepositoryPath = repositoryPath;
			_lastActivationStatusRefreshTime = now;
			return false;
		}

		private bool RefreshActiveCommitViewStatus()
		{
			RepositoryUserControl activeRepositoryUserControl = TabManager.ActiveRepositoryUserControl;
			if (activeRepositoryUserControl?.ViewMode != RepositoryViewMode.CommitViewMode)
			{
				return false;
			}
			string repositoryPath = activeRepositoryUserControl.GitModule?.Path ?? "";
			if (ShouldSkipActivationRefresh(repositoryPath, 3.0))
			{
				return true;
			}
			activeRepositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
			return true;
		}

		private bool ChildDialogsAreNotAlreadyClosed()
		{
			foreach (object ownedWindow in base.OwnedWindows)
			{
				if (ownedWindow is QuickLaunchWindow)
				{
					_preventRefreshAfterChildDialogCloseReason = ownedWindow.GetType().Name;
					return true;
				}
			}
			return false;
		}

	}
}
