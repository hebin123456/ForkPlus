using System;
using System.Threading.Tasks;
using ForkPlus.Jobs;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.Linq;
using Avalonia.LogicalTree;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using ForkPlus.Git.Commands;
using ForkPlus.Services;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.UserControls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public class ForkPlusDialogWindow : CustomWindow
	{
		private static readonly Uri ForkPlusLogo = new Uri("avares://ForkPlus/Assets/ForkPlusIcon.png");

		public static readonly Uri WarningIcon = new Uri("avares://ForkPlus/Assets/Warning.png");

		public static readonly Uri ErrorIcon = new Uri("avares://ForkPlus/Assets/Error.png");

		public static readonly Uri SuccessIcon = new Uri("avares://ForkPlus/Assets/CheckMarkStroked.png");

		private Image _logoImage;

		private Image _warningIcon;

		private bool _showWarningIcon;

		private bool _dialogChromeInitialized;

		private string _pendingDialogTitle;

		private string _pendingDialogDescription;

		private string _pendingSubmitButtonTitle;

		private string _pendingCancelButtonTitle;

		private bool? _pendingShowSubmitButton;

		private bool? _pendingShowCancelButton;

		// Migration note：构造期 SetStatus/ClearStatus 的 pending 缓冲。Avalonia 下 Footer 经
		// Dispatcher.Post 延迟到 chrome 初始化才创建（见 OnContentChanged），而 WPF 里
		// Style 触发器在 ctor 内即生效——子类构造函数里的 SetStatus（如
		// ConfigureSshKeysWindow.Refresh()）直接 NRE。Footer 就绪后回放。
		private ForkPlusDialogStatus? _pendingStatus;

		private string _pendingStatusMessage;

		private TextBlock _commandPreviewLabel;

	private TextBlock _commandPreviewTextBlock;

	// 预览文本外层 ScrollViewer：限制 MaxHeight 防止长命令撑高窗口挤掉确认按钮
	private ScrollViewer _commandPreviewScrollViewer;

	private Button _commandPreviewCopyButton;

	private bool _commandPreviewInitialized;

		// 修复（2026-09-10，"另存为补丁弹窗保存按钮灰色不可点击"）：
		// 原为自动属性，SetStatus 把它从 true（InProgress）切回 false（None）后不会刷新 Submit 按钮
		// 的 IsEnabled——UpdateSubmitButton 只在 AddFooter/Enable/DisableEditableControls 里调，
		// SetStatus 改完 IsOperationInProgress 就 return，导致操作完成后保存按钮仍置灰。
		// 改为带副作用的属性：赋值时若值变化即调 UpdateSubmitButton，让 Submit 按钮随操作状态实时启用/禁用。
		private bool _isOperationInProgress;
		public bool IsOperationInProgress
		{
			get => _isOperationInProgress;
			private set
			{
				if (_isOperationInProgress != value)
				{
					_isOperationInProgress = value;
					UpdateSubmitButton();
				}
			}
		}

		protected new bool ShowHeader { get; set; } = true;


		protected bool ShowLogo { get; set; } = true;

		private bool IsGitOperation => Classes.Contains("gitOperation");
		private bool IsMessageDialog => Classes.Contains("messageDialog");
		private bool HasMessageText => IsMessageDialog || Classes.Contains("destructive");
		private bool UsesSimpleFooter => IsMessageDialog || Classes.Contains("repositorySettings");
		private bool UsesCompactLayout => IsGitOperation || UsesSimpleFooter;
		private bool IsWorkspaceDialog => Classes.Contains("workspaceDialog");
		private bool HasFullWidthBody => UsesCompactLayout || IsWorkspaceDialog || Classes.Contains("fullWidthBody");
		private Border _commandPanel;


		protected bool ShowFooter { get; set; } = true;


		public bool ShowWarningIcon
		{
			get
			{
				return _showWarningIcon;
			}
			set
			{
				if (_showWarningIcon != value)
				{
					_showWarningIcon = value;
					if (_showWarningIcon)
					{
						AddWarningIcon();
					}
					else
					{
						RemoveWarningIcon();
					}
				}
			}
		}

		protected ForkPlusDialogFooter Footer { get; private set; }

		// These controls are optional. Short prompts keep their plain header and
		// one row of actions. Longer output can use the full width below the icon.
		public Control FooterAction { get; set; }
		protected virtual ContentControl MessageBodyHost => null;

		protected TextBlock TitleTextBlock { get; private set; }

	protected TextBlock DescriptionTextBlock { get; private set; }

	// Migration note：WPF 中 chrome（TitleTextBlock/DescriptionTextBlock）在构造期已同步初始化，
	// 子类构造函数可直接访问其属性；Avalonia 12 的 InitializeDialogChrome 延迟到
	// Initialized/UIThread.Post 才执行，构造期访问为 null（WelcomeWindow 构造 NRE 实证）。
	// 定制经 pending 机制在 AddDialogHeader 创建控件后应用。
	private Action<TextBlock> _pendingTitleCustomization;

	private Action<TextBlock> _pendingDescriptionCustomization;

	/// <summary>
	/// 定制标题 TextBlock（FontSize/Foreground/TextWrapping 等）。chrome 未初始化时
	/// 挂起待 AddDialogHeader 执行；已初始化则立即应用。构造期安全的等价写法。
	/// </summary>
	protected void CustomizeTitleTextBlock(Action<TextBlock> customization)
	{
		if (TitleTextBlock != null)
		{
			customization(TitleTextBlock);
		}
		else
		{
			_pendingTitleCustomization += customization;
		}
	}

	/// <summary>定制描述 TextBlock，语义同 CustomizeTitleTextBlock。</summary>
	protected void CustomizeDescriptionTextBlock(Action<TextBlock> customization)
	{
		if (DescriptionTextBlock != null)
		{
			customization(DescriptionTextBlock);
		}
		else
		{
			_pendingDescriptionCustomization += customization;
		}
	}

		public GitCommandResult GitResult { get; protected set; }

		protected string DialogTitle
		{
			get
			{
				return TitleTextBlock?.Text ?? _pendingDialogTitle;
			}
			set
			{
				_pendingDialogTitle = value;
				if (TitleTextBlock != null)
				{
					TitleTextBlock.Text = value;
				}
				base.Title = value;
			}
		}

		protected override void OnPropertyChanged(global::Avalonia.AvaloniaPropertyChangedEventArgs change)
		{
			base.OnPropertyChanged(change);
			// 有些对话框只设置 Window.Title（XAML 或本地化代码），不走 DialogTitle；
			// 为避免标题栏显示 "[Dialog Title]" 占位符，这里保持 Header 标题与 Window.Title 同步。
			if (change.Property == TitleProperty && TitleTextBlock != null)
			{
				string title = base.Title;
				if (!string.IsNullOrWhiteSpace(title))
				{
					TitleTextBlock.Text = title;
				}
			}
		}

		protected string DialogDescription
		{
			get
			{
				return DescriptionTextBlock?.Text ?? _pendingDialogDescription;
			}
			set
			{
				_pendingDialogDescription = value;
				if (DescriptionTextBlock != null)
				{
					string text = value ?? string.Empty;
					DescriptionTextBlock.Text = text;
					// 没有描述时不显示占位符，直接隐藏描述行，避免出现 "[Dialog Description]".
					DescriptionTextBlock.IsVisible = !string.IsNullOrWhiteSpace(text);
				}
			}
		}

		protected bool ShowSubmitButton
		{
			get
			{
				if (Footer == null)
				{
					return _pendingShowSubmitButton.GetValueOrDefault(true);
				}
				return Footer.SubmitButton.IsVisible == true;
			}
			set
			{
				_pendingShowSubmitButton = value;
				if (Footer != null)
				{
					Footer.SubmitButton.IsVisible = ((!value) ? false : true);
				}
			}
		}

		protected string SubmitButtonTitle
		{
			get
			{
				return (Footer?.SubmitButton.Content as string) ?? _pendingSubmitButtonTitle;
			}
			set
			{
				_pendingSubmitButtonTitle = value;
				if (Footer != null)
				{
					Footer.SubmitButton.Content = value;
				}
			}
		}

		protected bool ShowCancelButton
		{
			get
			{
				if (Footer == null)
				{
					return _pendingShowCancelButton.GetValueOrDefault(true);
				}
				return Footer.CancelButton.IsVisible == true;
			}
			set
			{
				_pendingShowCancelButton = value;
				if (Footer != null)
				{
					Footer.CancelButton.IsVisible = ((!value) ? false : true);
				}
			}
		}

		protected string CancelButtonTitle
		{
			get
			{
				return (Footer?.CancelButton.Content as string) ?? _pendingCancelButtonTitle;
			}
			set
			{
				_pendingCancelButtonTitle = value;
				if (Footer != null)
				{
					Footer.CancelButton.Content = value;
				}
			}
		}

		// One check at a time per window. The callback always runs on the UI thread.
		// A closed dialog or a superseded parent selection must never publish old results.
		private JobMonitor _operationCheck;

		protected void CancelOperationCheck()
		{
			var pending = _operationCheck;
			_operationCheck = null;
			pending?.Cancel();
		}

		protected async Task RunOperationCheckAsync<T>(Func<JobMonitor, T> check, Action<T> apply)
		{
			CancelOperationCheck();
			var monitor = _operationCheck = new JobMonitor();
			void OnClosed(object sender, EventArgs args) => monitor.Cancel();
			Closed += OnClosed;
			SetStatus(ForkPlusDialogStatus.InProgress, "Checking repository…");
			try
			{
				var result = await Task.Run(() => check(monitor));
				if (monitor.IsCanceled || _operationCheck != monitor || !IsVisible)
					return;

				SetStatus(ForkPlusDialogStatus.None, null);
				apply(result);
			}
			catch (Exception ex)
			{
				if (monitor.IsCanceled || _operationCheck != monitor || !IsVisible)
					return;
				Log.Warn(ex.Message);
				SetStatus(ForkPlusDialogStatus.Warning, "Preview unavailable");
			}
			finally
			{
				Closed -= OnClosed;
				if (_operationCheck == monitor)
					_operationCheck = null;
			}
		}

		protected virtual bool IsSubmitAllowed => !IsOperationInProgress;

		protected virtual bool ApplyAutomaticLocalization => true;

		// Migration note：WPF ComponentDispatcher.IsThreadModal（Win32 消息循环模态标记）→
                // WindowDialogCompat.IsShownAsDialog（本窗口是否经 ShowDialog shim 打开）。
                private bool IsWindowModal => this.IsShownAsDialog();

		private IEnumerable<global::Avalonia.Input.InputElement> EditableControls => FindVisualChildren<Control>(this);

		private bool IsDesignMode => global::ForkPlus.DesignTimeHelper.IsInDesignMode();

		/// <summary>
		/// Migration note：WPF Window.OnActivated 虚方法。Avalonia 无此虚方法，
		/// 此处在构造时订阅 Activated 事件转发到本虚方法，子类重写签名保持 WPF 形态。
		/// </summary>
		protected virtual void OnActivated(EventArgs e)
		{
		}

		public ForkPlusDialogWindow(bool preventMainWindowRefresh = true)
		{
			// Migration note：WPF Window.OverridesDefaultStyle（无默认模板）在 Avalonia 无对应概念，移除。
			Activated += delegate
			{
				OnActivated(EventArgs.Empty);
			};
			if (!IsDesignMode)
			{
				MainWindow instance = MainWindow.Instance;
				if (instance != null)
				{
					// Migration note（2026-10-20，"插件卸载确认弹窗点确认后设置窗口跑主窗口下面"修复）：
					// 原为 SetOwnerCompat(instance)——owner 硬登记 MainWindow 走显式通道，ShowDialog shim
					// 解析中优先级高于活动窗口，嵌套模态（偏好设置窗口里弹 MessageBoxWindow 等）弹窗
					// owner 永远是 MainWindow：关闭时 Avalonia 激活 owner，主窗口冲到父对话框上面
					// （"窗口跑下面去了"），且父对话框未被禁用、弹窗不相对它居中（ReflogWindow/
					// ConfigureSshKeysWindow/IssueTracker 等处被迫逐点显式 SetOwnerCompat(this) 补救）。
					// 改走 SetDefaultOwnerCompat 弱通道：显式登记 > 活动窗口 > 此兜底。单窗口场景
					// （活动窗口=MainWindow）解析结果不变；嵌套模态 owner 正确落到父对话框。
					this.SetDefaultOwnerCompat(instance);
					if (preventMainWindowRefresh)
					{
						instance.PreventRefreshAfterChildDialogClose(GetType().Name);
					}
				}
				base.WindowStartupLocation = global::Avalonia.Controls.WindowStartupLocation.CenterOwner;
			}
			base.ShowInTaskbar = false;
			ResizeMode = ResizeMode.NoResize;
			base.Initialized += ForkPlusDialogWindow_Initialized;
			base.Loaded += ForkPlusDialogWindow_Loaded;
			// Migration note：WPF OnContentChanged override → Avalonia ContentProperty 变更订阅转发（见 OnContentChanged）。
			PropertyChanged += delegate(object s, global::Avalonia.AvaloniaPropertyChangedEventArgs e)
			{
				if (e.Property == global::Avalonia.Controls.ContentControl.ContentProperty)
				{
					OnContentChanged(e.OldValue, e.NewValue);
				}
			};
			// Migration note：WPF `Style = TryFindResource(...) as Style`；资源实为 ControlTheme，
			// 经 StyleCompat.SetStyle 挂 Theme（base 不能作参数，等价 this）。
			global::ForkPlus.UI.WpfCompat.StyleCompat.SetStyle(this, Application.Current?.TryFindResource("ForkPlusDialogWindowStyle"));
			if (!IsDesignMode)
			{
				WeakEventManager<NotificationCenter, EventArgs<ThemeType>>.AddHandler(NotificationCenter.Current, "ApplicationThemeChanged", ApplicationThemeChanged);
			}
		}

		public void SetStatus(ForkPlusDialogStatus status, string message)
		{
			IsOperationInProgress = status == ForkPlusDialogStatus.InProgress;
			// Migration note：Footer 未创建（chrome 延迟初始化）时先缓存，AddFooter 完成后回放（WPF ctor 期 Style 即生效）。
			if (Footer == null)
			{
				_pendingStatus = status;
				_pendingStatusMessage = message;
				return;
			}
			if (status == ForkPlusDialogStatus.None)
			{
				ClearStatus();
				return;
			}
			string localizedMessage = PreferencesLocalization.Translate(message, ForkPlusSettings.Default.UiLanguage);
			Footer.StatusMessageTextBlock.Text = localizedMessage;
			global::Avalonia.Controls.ToolTip.SetTip(Footer.StatusMessageTextBlock,localizedMessage);
			Footer.StatusMessageTextBlock.IsVisible = true;
			if (status == ForkPlusDialogStatus.InProgress)
			{
				Footer.StatusImage.IsVisible = false;
				Footer.BusyIndicator.IsVisible = true;
				return;
			}
			Footer.BusyIndicator.IsVisible = false;
			Footer.StatusImage.IsVisible = true;
			switch (status)
			{
			case ForkPlusDialogStatus.Success:
				Footer.StatusImage.Source = new global::Avalonia.Media.Imaging.Bitmap(global::Avalonia.Platform.AssetLoader.Open(SuccessIcon));
				break;
			case ForkPlusDialogStatus.Warning:
				Footer.StatusImage.Source = new global::Avalonia.Media.Imaging.Bitmap(global::Avalonia.Platform.AssetLoader.Open(WarningIcon));
				break;
			case ForkPlusDialogStatus.Error:
				Footer.StatusImage.Source = new global::Avalonia.Media.Imaging.Bitmap(global::Avalonia.Platform.AssetLoader.Open(ErrorIcon));
				break;
			}
		}

		public void ClearStatus()
		{
			// Migration note：Footer 未创建时清掉 pending 即可（None 状态无需回放）。
			if (Footer == null)
			{
				_pendingStatus = null;
				_pendingStatusMessage = null;
				return;
			}
			Footer.StatusImage.IsVisible = false;
			Footer.StatusMessageTextBlock.IsVisible = false;
			Footer.BusyIndicator.IsVisible = false;
		}

		public void DisableEditableControls()
		{
			foreach (global::Avalonia.Input.InputElement editableControl in EditableControls)
			{
				editableControl.Disable();
			}
			UpdateSubmitButton();
		}

		public void EnableEditableControls()
		{
			foreach (global::Avalonia.Input.InputElement editableControl in EditableControls)
			{
				editableControl.Enable();
			}
			UpdateSubmitButton();
		}

		private void ForkPlusDialogWindow_Loaded(object sender, RoutedEventArgs e)
		{
			if (IsDesignMode)
			{
				return;
			}
			if (ApplyAutomaticLocalization)
			{
				PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			}
			(base.Content as Grid)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
		}

		private void ForkPlusDialogWindow_Initialized(object sender, EventArgs e)
		{
			InitializeDialogChrome();
		}

		// Migration note：WPF ContentControl.OnContentChanged override 在 Avalonia 无对应虚方法，
		// 由构造函数订阅 PropertyChanged（ContentProperty）转发，保持子类重写形态。
		protected void OnContentChanged(object oldContent, object newContent)
		{
			if (!IsInitialized)
			{
				return;
			}
			// Migration note：WPF 中 Content 在 BAML 解析末尾（x:Name 字段已赋值后）才设置；
			// Avalonia XamlIl 在 populate 中途即设 Content，此时子类 x:Name 字段（如
			// ConfigureGitInstanceWindow.GitPathTextBox）尚未赋值——直接初始化 chrome 会让
			// IsSubmitAllowed 虚属性 NRE。推迟到下一帧（populate/构造函数完成后）再执行，
			// _dialogChromeInitialized 幂等 + _pending* 字段机制保证语义与 WPF 一致。
			global::Avalonia.Threading.Dispatcher.UIThread.Post(delegate
			{
				InitializeDialogChrome();
			});
		}

		private void InitializeDialogChrome()
		{
			if (_dialogChromeInitialized)
			{
				return;
			}
			Grid obj = base.Content as Grid;
			if (obj == null)
			{
				return;
			}
			_dialogChromeInitialized = true;
			RefreshWindowSize();
			obj.Margin = UsesCompactLayout ? new Thickness(16, 3, 16, 16) : new Thickness(20, 0, 20, 20);
			obj.Background = global::ForkPlus.UI.Theme.ForkPlusDialogBackgroundBrush;
			// Bug 修复（2026-09-10，"切换某些主题后弹窗外圈边距颜色与内部不一致"）：
			// 内容 Grid 设了 20/0/20/20 外边距，边距区域露出窗口自身 Background。该 Background
			// 经 ForkPlusDialogWindowStyle ControlTheme 的 DynamicResource Setter 绑定到
			// Window.Dialog.Background，但运行时热替换主题字典后，新打开的弹窗实例上该 Setter
			// 解析到的仍是旧主题色（如 Light #F3F3F3 灰白），而内容 Grid 走命令式 FindBrush 已
			// 切到新主题色 → 外圈边距与内部不一致。此处与内容 Grid 同步命令式刷新窗口 Background，
			// 保证新实例与主题切换（RefreshBrushes）两条路径下外圈配色均正确。
			this.Background = global::ForkPlus.UI.Theme.ForkPlusDialogBackgroundBrush;
			RenderOptionsShim.SetClearTypeHint(obj, ClearTypeHint.Enabled);
			if (ShowHeader)
			{
				AddDialogHeader();
			}
			if (ShowLogo)
			{
				AddForkPlusLogo();
			}
			if (ShowFooter)
			{
				// Messages and repository settings have no command. Avoid constructing a hidden preview and copy button.
				if (!UsesSimpleFooter)
					AddCommandPreview();
				AddFooter();
				UpdateSubmitButton();
			}
		}

		private void RefreshWindowSize()
		{
			double num = (double)ForkPlusSettings.Default.LayoutScaling * 0.01;
			base.Height *= num;
			base.Width *= num;
		}

		private static ScrollViewer MessageViewport(TextBlock text, double maxHeight, string name)
		{
			return new ScrollViewer
			{
				Name = name,
				Content = text,
				MaxHeight = maxHeight,
				Background = Brushes.Transparent,
				HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
				VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
			};
		}

		private void AddDialogHeader()
		{
			Grid obj = base.Content as Grid;
			if (obj == null)
			{
				return;
			}
			string dialogDescription = _pendingDialogDescription ?? string.Empty;
			TextBlock textBlock = new TextBlock
			{
				FontWeight = FontWeights.Medium,
				FontSize = 15.0,
				Text = (string.IsNullOrWhiteSpace(base.Title) ? "[Dialog Title]" : base.Title)
			};
			TextBlock textBlock2 = HasMessageText
				? new SelectableTextBlock { IsTabStop = false }
				: new TextBlock();
			textBlock2.TextWrapping = TextWrapping.Wrap;
			textBlock2.FontSize = 13;
			textBlock2.Margin = new Thickness(0, 2, 0, 0);
			textBlock2.Foreground = Application.Current.TryFindResource("ForkPlusDialogDescriptionForeground") as Brush;
			textBlock2.Text = dialogDescription;
			textBlock2.IsVisible = !string.IsNullOrWhiteSpace(dialogDescription);
			StackPanel stackPanel = new StackPanel();
			stackPanel.SetValue(Grid.RowProperty, 0);
			stackPanel.SetValue(Grid.ColumnProperty, 1);
			if (HasMessageText)
			{
				// A title can itself contain a long path. Keep short titles and the
				// footer in place while the user reads a multi-line Git message.
				stackPanel.Children.Add(MessageViewport(textBlock, 108, "MessageTitleScrollViewer"));
				var body = MessageViewport(textBlock2, 224, "MessageScrollViewer");
				body.Bind(IsVisibleProperty, textBlock2.GetObservable(IsVisibleProperty));
				if (MessageBodyHost is { } host)
					host.Content = body;
				else
					stackPanel.Children.Add(body);
			}
			else
			{
				stackPanel.Children.Add(textBlock);
				stackPanel.Children.Add(textBlock2);
			}
			if (HasFullWidthBody)
			{
				textBlock.FontWeight = FontWeights.SemiBold;
				textBlock.FontSize = UsesCompactLayout ? 18 : 17;
				if (UsesCompactLayout)
				{
					textBlock2.FontSize = HasMessageText ? 13 : 12;
					textBlock2.Margin = MessageBodyHost == null ? new Thickness(0, HasMessageText ? 5 : 3, 0, 0) : default;
				}
				textBlock2.SetResourceReference(TextBlock.ForegroundProperty, HasMessageText ? "ForegroundBrush" : "SecondaryLabelBrush");
				textBlock.TextWrapping = TextWrapping.Wrap;
				stackPanel.VerticalAlignment = VerticalAlignment.Center;
				var header = new Border
				{
					MinHeight = IsWorkspaceDialog || UsesCompactLayout ? 48 : 64,
					Margin = new Thickness(0, 0, 0, IsWorkspaceDialog ? 0 : UsesCompactLayout ? 10 : 12),
					Child = stackPanel
				};
				Grid.SetColumn(header, 1);
				obj.Children.Add(header);
			}
			else
			{
				obj.Children.Add(stackPanel);
			}
			TitleTextBlock = textBlock;
			DescriptionTextBlock = textBlock2;
			_pendingTitleCustomization?.Invoke(textBlock);
			_pendingTitleCustomization = null;
			_pendingDescriptionCustomization?.Invoke(textBlock2);
			_pendingDescriptionCustomization = null;
			if (_pendingDialogTitle != null)
			{
				DialogTitle = _pendingDialogTitle;
			}
			if (_pendingDialogDescription != null)
			{
				DialogDescription = _pendingDialogDescription;
			}
		}

		/// <summary>
	/// 子类重写以提供命令预览文本。返回 null 或空字符串则不显示预览区域。
	/// </summary>
	protected virtual string GetCommandPreview()
	{
		return null;
	}

	// The warning lives outside the scrolling form. It remains visible while
	// advanced options are collapsed or the preview is taller than its viewport.
	protected virtual string OperationWarning => null;
	private Grid _operationNotice;
	private ContentControl _noticeText;
	private TextBlock _copyLabel;
	private Expander _advancedOptions;
	private CheckBox[] _advancedFlags;

	private void RefreshOperationSummary()
	{
		if (_operationNotice == null) return;
		string message = OperationWarning;
		bool show = !string.IsNullOrEmpty(message);
		_operationNotice.IsVisible = show;
		_noticeText.Content = message;
		Classes.Set("operationRisk", show);
		if (_advancedOptions != null)
		{
			int enabled = _advancedFlags.Count(option => option.IsChecked == true && option.IsEnabled);
			_advancedOptions.Tag = enabled > 0 ? PreferencesLocalization.FormatCurrent("{0} enabled", enabled) : null;
		}
	}

	/// <summary>
	/// 刷新命令预览区域。子类在控件事件（TextChanged/SelectionChanged/Checked 等）中调用。
	/// </summary>
	protected void RefreshCommandPreview()
	{
		if (!_commandPreviewInitialized || _commandPreviewTextBlock == null)
		{
			return;
		}
		RefreshOperationSummary();
		string raw = GetCommandPreview();
		string text = CommandPreviewRedaction.ForDisplay(raw);
		if (_copyLabel != null && _commandPreviewTextBlock.Text != text)
			_copyLabel.Text = PreferencesLocalization.Current("Copy");
		_commandPreviewLabel.Text = PreferencesLocalization.Current(text == raw ? "Git Command Preview" : "Credentials hidden");
		if (_commandPanel != null)
			_commandPanel.IsVisible = !string.IsNullOrWhiteSpace(text);
		if (string.IsNullOrWhiteSpace(text))
		{
			_commandPreviewLabel.IsVisible = false;
			_commandPreviewTextBlock.IsVisible = false;
			_commandPreviewTextBlock.Text = "";
			// 鼠标悬停显示完整命令文本（预览区可能因 MaxHeight 截断）
			global::Avalonia.Controls.ToolTip.SetTip(_commandPreviewTextBlock,null);
			if (_commandPreviewScrollViewer != null)
			{
				_commandPreviewScrollViewer.IsVisible = false;
			}
			if (_commandPreviewCopyButton != null)
			{
				_commandPreviewCopyButton.IsVisible = false;
			}
		}
		else
		{
			_commandPreviewLabel.IsVisible = true;
			_commandPreviewTextBlock.IsVisible = true;
			_commandPreviewTextBlock.Text = text;
			// 鼠标悬停显示完整命令文本（预览区可能因 MaxHeight 截断）
			global::Avalonia.Controls.ToolTip.SetTip(_commandPreviewTextBlock,text);
			if (_commandPreviewScrollViewer != null)
			{
				_commandPreviewScrollViewer.IsVisible = true;
			}
			if (_commandPreviewCopyButton != null)
			{
				_commandPreviewCopyButton.IsVisible = true;
			}
		}
	}

	private void AddCommandPreview()
	{
		if (_commandPreviewInitialized)
		{
			return;
		}
		Grid grid = base.Content as Grid;
		if (grid == null)
		{
			return;
		}
		_commandPreviewInitialized = true;
		// 在 footer 行之前插入新行用于命令预览
		int previewRow = grid.RowDefinitions.Count;
		RowDefinition rowDefinition = new RowDefinition
		{
			Height = GridLength.Auto
		};
		grid.RowDefinitions.Add(rowDefinition);
		// 命令预览放在内容列（Column 1），与上方内容区使用一致的两列布局
		// （Auto 标签列 + * 输入列），使预览标签和文本与对话框内容对齐。
		// 此前 label 放在 Column 0（80px logo 列）导致与内容标签错位。
		Grid previewGrid = new Grid
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		previewGrid.SetValue(Grid.RowProperty, previewRow);
		previewGrid.SetValue(Grid.ColumnProperty, 1);
		_commandPreviewLabel = new TextBlock
		{
			Text = PreferencesLocalization.Current("Git Command Preview"),
			FontSize = 13.0,
			FontWeight = FontWeights.Medium,
			VerticalAlignment = VerticalAlignment.Top,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 4.0, 8.0, 0.0),
			IsVisible = false
		};
		_commandPreviewLabel.SetValue(Grid.ColumnProperty, 0);
		previewGrid.Children.Add(_commandPreviewLabel);
		_commandPreviewTextBlock = new TextBlock
		{
			Name = "CommandPreviewTextBlock",
			FontFamily = new FontFamily("Consolas"),
			FontSize = 12.0,
			TextWrapping = TextWrapping.Wrap,
			Foreground = (Application.Current.TryFindResource("SecondaryLabelBrush") as Brush),
			Margin = new Thickness(8.0, 4.0, 0.0, 0.0),
			IsVisible = false
		};
		// 限制命令预览最大高度：长命令换行多时不再无限撑高窗口把确认按钮挤出可视区。
		// 超出部分在 ScrollViewer 内滚动查看；同时悬停 ToolTip 显示完整命令文本。
		ScrollViewer previewScrollViewer = new ScrollViewer
		{
			VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
			MaxHeight = 120.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 0.0),
			IsVisible = false
		};
		previewScrollViewer.SetValue(Grid.ColumnProperty, 1);
		previewScrollViewer.Content = _commandPreviewTextBlock;
		_commandPreviewScrollViewer = previewScrollViewer;
		previewGrid.Children.Add(previewScrollViewer);
		// 复制按钮：点击复制预览命令到剪贴板，ToolTip 国际化
		_commandPreviewCopyButton = global::ForkPlus.UI.WpfCompat.ToolTipCompat.WithTip(new Button
		{
			Name = "CommandPreviewCopyButton",
			VerticalAlignment = VerticalAlignment.Top,			HorizontalAlignment = HorizontalAlignment.Left,			Margin = new Thickness(4.0, 2.0, 0.0, 0.0),			Padding = new Thickness(2.0),			Background = Brushes.Transparent,			BorderThickness = new Thickness(0.0),			Cursor = Cursors.Hand,			IsVisible = false
		},PreferencesLocalization.Current("Copy to clipboard"));
		_commandPreviewCopyButton.SetValue(Grid.ColumnProperty, 2);
		// 用矢量 Path 绘制复制图标（两个重叠的圆角矩形），无需新增图片资源
		var copyIcon = new Image
		{
			Source = new DrawingImage(new GeometryDrawing
			{
				Geometry = Geometry.Parse("M4,2 L12,2 L12,14 L4,14 Z M6,4 L6,12 L10,12 L10,4 Z M2,4 L2,16 L14,16 L14,14 L13,14 L13,15 L3,15 L3,5 L4,5 L4,4 Z"),
				Brush = (Application.Current.TryFindResource("SecondaryLabelBrush") as global::Avalonia.Media.IBrush) ?? (global::Avalonia.Media.IBrush)Brushes.Gray
			}),
			Width = 14.0,
			Height = 14.0
		};
		if (IsGitOperation)
		{
			_copyLabel = new TextBlock { Text = PreferencesLocalization.Current("Copy"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
			_commandPreviewCopyButton.Content = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Spacing = 5,
				Children = { copyIcon, _copyLabel }
			};
		}
		else
		{
			_commandPreviewCopyButton.Content = copyIcon;
		}
		_commandPreviewCopyButton.Click += delegate
		{
			if (string.IsNullOrWhiteSpace(_commandPreviewTextBlock?.Text)) return;
			// Copy precisely the redacted text shown in the preview.
			ServiceLocator.Clipboard.SetText(_commandPreviewTextBlock.Text);
			if (_copyLabel != null) _copyLabel.Text = PreferencesLocalization.Current("Copied");
		};
		previewGrid.Children.Add(_commandPreviewCopyButton);
		if (!IsGitOperation)
			grid.Children.Add(previewGrid);
		else
			AddOperationCommandPanel(grid, previewGrid, previewRow);
		// 初始刷新
		RefreshCommandPreview();
	}

	private void AddOperationCommandPanel(Grid grid, Grid preview, int row)
	{
		preview.Margin = new Thickness(0);
		preview.ColumnDefinitions = new ColumnDefinitions("*,Auto");
		preview.RowDefinitions = new RowDefinitions("Auto,Auto");
		preview.ColumnSpacing = 10;
		preview.RowSpacing = 4;
		_commandPreviewLabel.HorizontalAlignment = HorizontalAlignment.Left;
		_commandPreviewLabel.Margin = new Thickness(0);
		_commandPreviewLabel.FontSize = 12;
		_commandPreviewLabel.FontWeight = FontWeights.SemiBold;
		_commandPreviewLabel.SetResourceReference(TextBlock.ForegroundProperty, "WorkspaceTintText");
		_commandPreviewTextBlock.Margin = new Thickness(0);
		_commandPreviewTextBlock.FontFamily = new FontFamily("Consolas, Menlo, DejaVu Sans Mono, $Default");
		_commandPreviewScrollViewer.Background = Brushes.Transparent;
		_commandPreviewTextBlock.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundBrush");
		Grid.SetColumn(_commandPreviewScrollViewer, 0);
		Grid.SetRow(_commandPreviewScrollViewer, 1);
		// Let multi-step commands (rename, push and update upstream) fit before
		// scrolling. Single-line previews still take only their natural height.
		_commandPreviewScrollViewer.MaxHeight = 112;
		_commandPreviewCopyButton.Margin = new Thickness(0);
		_commandPreviewCopyButton.VerticalAlignment = VerticalAlignment.Center;
		_commandPreviewCopyButton.Height = 30;
		_commandPreviewCopyButton.Padding = new Thickness(8, 3);
		_commandPreviewCopyButton.MinWidth = 68;
		_commandPreviewCopyButton.CornerRadius = new CornerRadius(7);
		_commandPreviewCopyButton.BorderThickness = new Thickness(1);
		_commandPreviewCopyButton.SetResourceReference(Button.BackgroundProperty, "WorkspaceSurface");
		_commandPreviewCopyButton.SetResourceReference(Button.BorderBrushProperty, "WorkspaceStroke");
		global::Avalonia.Automation.AutomationProperties.SetName(_commandPreviewCopyButton, PreferencesLocalization.Current("Copy to clipboard"));
		Grid.SetColumn(_commandPreviewCopyButton, 1);
		Grid.SetRowSpan(_commandPreviewCopyButton, 2);
		_commandPanel = new Border { Classes = { "operationCommand" }, Child = preview };
		_noticeText = new ContentControl { Classes = { "operationNotice" } };
		_operationNotice = new Grid { Name = "ForceWarning", IsVisible = false, Children = { _noticeText } };
		var summary = new StackPanel { Children = { _operationNotice, _commandPanel } };
		Grid.SetColumnSpan(summary, 2);
		Grid.SetRow(summary, row);
		grid.Children.Add(summary);

		_advancedOptions = grid.GetLogicalDescendants().OfType<Expander>().FirstOrDefault(e => e.Classes.Contains("advanced"));
		if (_advancedOptions != null)
			_advancedFlags = _advancedOptions.GetLogicalDescendants().OfType<CheckBox>().ToArray();
	}

	private void AddFooter()
		{
			Grid grid = base.Content as Grid;
			if (grid == null)
			{
				return;
			}
			ForkPlusDialogFooter forkDialogFooter = new ForkPlusDialogFooter();
		if (grid.RowDefinitions.Count <= 0)
		{
			grid.RowDefinitions.Add(new RowDefinition());
		}
		// 若最后一行已被命令预览占用（AddCommandPreview 先于 AddFooter 执行），则新增一行放 footer
		int footerRow = grid.RowDefinitions.Count - 1;
		bool lastRowOccupied = false;
		foreach (global::Avalonia.Input.InputElement child in grid.Children)
		{
			int row = (int)child.GetValue(Grid.RowProperty);
			if (row == footerRow)
			{
				lastRowOccupied = true;
				break;
			}
		}
		if (lastRowOccupied)
		{
			grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			footerRow = grid.RowDefinitions.Count - 1;
		}
		forkDialogFooter.SetValue(Grid.RowProperty, footerRow);
			forkDialogFooter.SetValue(Grid.ColumnProperty, 0);
			forkDialogFooter.SetValue(Grid.ColumnSpanProperty, 2);
			grid.Children.Add(forkDialogFooter);
			forkDialogFooter.Cancel += delegate
			{
				OnCancel();
			};
			forkDialogFooter.Submit += delegate
			{
				if (!IsOperationInProgress && forkDialogFooter.SubmitButton.IsEnabled)
					OnSubmit();
			};
			Footer = forkDialogFooter;
			if (FooterAction != null)
				forkDialogFooter.CustomSection.Content = FooterAction;
			if (UsesCompactLayout)
			{
				forkDialogFooter.Margin = new Thickness(0, 2, 0, 0);
				forkDialogFooter.SubmitButton.Classes.Add("operationSubmit");
				forkDialogFooter.CancelButton.Classes.Add("operationCancel");
			}
			else if (IsWorkspaceDialog)
			{
				forkDialogFooter.Margin = new Thickness(0, 6, 0, 0);
				forkDialogFooter.SubmitButton.Classes.Add("aiAction");
				forkDialogFooter.SubmitButton.Classes.Add("primary");
				forkDialogFooter.CancelButton.Classes.Add("aiAction");
			}
			// Migration note（2026-09-03，"弹窗取消按钮固定是 Cancel 没有国际化"修复）：
			// Footer XAML 的 Cancel 按钮文本硬编码 "Cancel"（WPF 原版同样如此），未显式设置
			// CancelButtonTitle 的弹窗（CloneWindow/CreateBranchWindow/PullWindow 等）在任何语言
			// 下都显示英文 "Cancel"。此处对齐用户预期：弹窗未显式设置时默认翻译。
			// 已显式设置（Close/Later/Exit 等）的不受影响——构造函数赋值先入 pending，
			// 此处判空后回放覆盖（见下方 _pendingCancelButtonTitle 回放）。
			if (_pendingCancelButtonTitle == null)
			{
				_pendingCancelButtonTitle = PreferencesLocalization.Translate("Cancel", ForkPlusSettings.Default.UiLanguage);
			}
			// 同上：Submit 按钮默认文本同样硬编码，未显式设置 SubmitButtonTitle 的弹窗
			// （默认 Submit/自定义布局弹窗等）补默认翻译，已显式设置的不受影响。
			if (_pendingSubmitButtonTitle == null)
			{
				_pendingSubmitButtonTitle = PreferencesLocalization.Translate("Submit", ForkPlusSettings.Default.UiLanguage);
			}
			if (_pendingSubmitButtonTitle != null)
			{
				SubmitButtonTitle = _pendingSubmitButtonTitle;
			}
			if (_pendingCancelButtonTitle != null)
			{
				CancelButtonTitle = _pendingCancelButtonTitle;
			}
			if (_pendingShowSubmitButton.HasValue)
			{
				ShowSubmitButton = _pendingShowSubmitButton.Value;
			}
			if (_pendingShowCancelButton.HasValue)
			{
				ShowCancelButton = _pendingShowCancelButton.Value;
			}
			// Migration note：回放构造期缓存的 SetStatus（如 ConfigureSshKeysWindow ctor 里的 Refresh）。
			if (_pendingStatus.HasValue)
			{
				ForkPlusDialogStatus pendingStatus = _pendingStatus.Value;
				string pendingMessage = _pendingStatusMessage;
				_pendingStatus = null;
				_pendingStatusMessage = null;
				SetStatus(pendingStatus, pendingMessage);
			}
		}

		private void AddForkPlusLogo()
		{
			Grid obj = base.Content as Grid;
			if (obj == null)
			{
				return;
			}
			if (_logoImage != null)
			{
				return;
			}
			_logoImage = new Image
			{
				Source = new global::Avalonia.Media.Imaging.Bitmap(global::Avalonia.Platform.AssetLoader.Open(ForkPlusLogo)),
				Width = UsesCompactLayout ? 44 : 64,
				Height = UsesCompactLayout ? 44 : 64,
				Margin = UsesCompactLayout ? new Thickness(0, 2, 0, 0) : default,
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top,
				// 作为“底图”放在最底层：警告/错误叠加标记需要压在其上面显示。
				ZIndex = 0
			};
			// 2026-09-17：双击 Fork 图标 → 当前版本"更新内容"弹窗（版本 + RELEASE_NOTE.md
			// 当前版本章节，markdown 渲染）——"加个关于弹窗"入口。
			_logoImage.DoubleTapped += delegate
			{
				MainWindow.Commands.OpenReleaseNotes.Execute();
			};
			_logoImage.SetValue(Grid.RowSpanProperty, HasFullWidthBody ? 1 : 2);
			obj.Children.Add(_logoImage);
		}

		private void AddWarningIcon()
		{
			if (_warningIcon == null)
			{
				Grid obj = base.Content as Grid;
				if (obj == null)
				{
					return;
				}
				_warningIcon = new Image
				{
					Source = new global::Avalonia.Media.Imaging.Bitmap(global::Avalonia.Platform.AssetLoader.Open(WarningIcon)),
					Width = UsesCompactLayout ? 18 : 24,
					Height = UsesCompactLayout ? 18 : 24,
					HorizontalAlignment = HorizontalAlignment.Left,
					VerticalAlignment = VerticalAlignment.Top,
					Margin = UsesCompactLayout ? new Thickness(27, 28, 0, 0) : new Thickness(38, 38, 0, 0),
					// 必须压在 ForkPlusLogo 之上（用户反馈：黄色感叹号被图标遮挡）。
					ZIndex = 10
				};
				_warningIcon.SetValue(Grid.RowSpanProperty, UsesCompactLayout ? 1 : 2);
				obj.Children.Add(_warningIcon);
			}
		}

		private void RemoveWarningIcon()
		{
			if (_warningIcon != null)
			{
				(base.Content as Grid)?.Children.Remove(_warningIcon);
				_warningIcon = null;
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (ShowFooter && ShowCancelButton && e.Key == Key.Escape)
			{
				OnCancel();
				e.Handled = true;
			}
			else
			{
				base.OnKeyDown(e);
			}
		}

		protected virtual void OnCancel()
		{
			if (base.IsVisible)
			{
				if (IsWindowModal)
				{
					Close(false);
				}
				else
				{
					Close();
				}
			}
		}

		protected void Close(GitCommandResult gitResult)
		{
			if (!Dispatcher.CheckAccess())
			{
				Dispatcher.Post(() => Close(gitResult));
				return;
			}
			GitResult = gitResult;
			// A cancelled operation has no error to present. Its caller must not
			// continue as if the action was confirmed and completed successfully.
			if (IsGitOperation && gitResult is { Succeeded: false, Error: GitCommandError.Cancelled })
				OnCancel();
			else
				CloseWithOk();
		}

		protected virtual void OnSubmit()
		{
			CloseWithOk();
		}

		protected void CloseWithOk()
		{
			if (base.IsVisible)
			{
				if (IsWindowModal)
				{
					Close(true);
				}
				else
				{
					Close();
				}
			}
		}

		protected void UpdateSubmitButton()
		{
			if (Footer?.SubmitButton != null)
			{
				// Some validators clear earlier messages via SetStatus(None).
				// Never let validation clear a running job or re-enable its button.
				Footer.SubmitButton.IsEnabled = !IsOperationInProgress && IsSubmitAllowed;
			}
		}

		private static IEnumerable<T> FindVisualChildren<T>(global::Avalonia.AvaloniaObject depObj) where T : global::Avalonia.AvaloniaObject
		{
			if (depObj == null)
			{
				yield break;
			}
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(depObj); i++)
			{
				global::Avalonia.AvaloniaObject child = VisualTreeHelper.GetChild(depObj, i);
				if (child is T typedChild)
				{
					yield return typedChild;
				}
				foreach (T childOfChild in FindVisualChildren<T>(child))
				{
					yield return childOfChild;
				}
			}
		}

		private void ApplicationThemeChanged(object sender, EventArgs<ThemeType> e)
		{
			RefreshBrushes();
			InvalidateVisual();
		}

		private void RefreshBrushes()
		{
			Brush dialogBackground = global::ForkPlus.UI.Theme.ForkPlusDialogBackgroundBrush;
			Grid obj = base.Content as Grid;
			if (obj != null)
			{
				obj.Background = dialogBackground;
			}
			// Bug 修复（2026-09-10，"切换某些主题时弹窗外圈边距颜色与内部不一致"）：
			// 内容 Grid 在 InitializeDialogChrome 里设了 20/0/20/20 的外边距，边距区域露出
			// 窗口自身的 Background。该 Background 经 ForkPlusDialogWindowStyle ControlTheme 的
			// DynamicResource Setter 绑定到 Window.Dialog.Background，再由模板内层 Border 通过
			// {TemplateBinding Background} 透传。运行时经 SwitchApplicationThemeCommand 热替换
			// MergedDictionaries 里的 Colors.*.axaml 时，ControlTheme 上 Window.Background 的
			// DynamicResource Setter 不会重新解析（标题栏 Border 直接引用同一 DynamicResource
			// 却能更新，但经 TemplateBinding 透传的内层 Border 停留在旧主题色），导致内容 Grid
			// 已切到新主题色（如 PurpleLight #EDE5F7）而外圈边距仍是旧主题色（如 Light #F3F3F3
			// 灰白）。此处与内容 Grid 同步命令式刷新窗口 Background，保证外圈与内部配色一致。
			// 本地值优先级高于 ControlTheme Setter，后续每次主题切换都会再次走此路径回放，无副作用。
			this.Background = dialogBackground;
		}
	}
}

