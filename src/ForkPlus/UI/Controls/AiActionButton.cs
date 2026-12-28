using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using ForkPlus.Accounts.AiServices;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Interactivity;

namespace ForkPlus.UI.Controls
{
	/// <summary>
	/// v3.9.0：统一的 AI 操作按钮。封装统一样式、忙碌状态和提示、
	/// AI 配置检测（未配置时自动隐藏）。所有嵌入式 AI 按钮应使用此控件。
	/// </summary>
	public class AiActionButton : Button
	{
		public static readonly global::Avalonia.StyledProperty<string> ActionVerbProperty =
    global::ForkPlus.UI.WpfCompat.WpfPropertyCompat.Register<AiActionButton, string>("ActionVerb", null, (owner, e) => OnActionVerbChanged(owner, e));

		protected override System.Type StyleKeyOverride => typeof(Button);

		// 部分入口在未配置时仍需保留，引导用户打开偏好设置。
		public bool HideWhenUnconfigured { get; set; } = true;

		public static Geometry Sparkles { get; } = Geometry.Parse(
			"M 9,4 C 10.7,10.5 11.5,11.3 18,13 C 11.5,14.7 10.7,15.5 9,22 C 7.3,15.5 6.5,14.7 0,13 C 6.5,11.3 7.3,10.5 9,4 Z " +
			"M 18,0 L 19.4,3.6 L 23,5 L 19.4,6.4 L 18,10 L 16.6,6.4 L 13,5 L 16.6,3.6 Z");

		private readonly TextBlock _label = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
		private readonly PathIcon _icon = new PathIcon { Data = Sparkles, Width = 13, Height = 13 };
		private readonly ProgressBar _progress = new ProgressBar { Width = 16, Height = 3, IsVisible = false };
		private object _savedToolTip;
		private bool _wasEnabled;
		private bool _isBusy;
		private System.Action _stop;
		internal bool IsBusy => _isBusy;
		// v4.0.9：busy 期间按钮上直接可见的动态状态（排队等待/重试/生成进度），
		// 解决此前仅 ToolTip 承载、不悬停看不到的问题（AI 服务排队时 UI 静默最长 30 分钟）
		private string _busyStatus;

		/// <summary>Migration note：WPF Control.ToolTip 属性 → Avalonia ToolTip.SetTip/GetTip 附加属性转发。</summary>
		private object ToolTip
		{
			get => global::Avalonia.Controls.ToolTip.GetTip(this);
			set => global::Avalonia.Controls.ToolTip.SetTip(this, value);
		}

		/// <summary>动作动词，为空时只显示 AI。</summary>
		public string ActionVerb
		{
			get => (string)GetValue(ActionVerbProperty);
			set => SetValue(ActionVerbProperty, value);
		}

		public AiActionButton()
		{
			Classes.Add("aiInline");
			Grid.SetColumn(_label, 1);
			Content = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions("Auto,*"),
				ColumnSpacing = 6,
				Children = { _icon, _progress, _label }
			};
			// Register before the caller's Click handler. A stop must never start another request.
			Click += (_, e) =>
			{
				if (!_isBusy) return;
				e.Handled = true;
				_stop?.Invoke();
			};
			UpdateContent();
			Loaded += AiActionButton_Loaded;
		}

		private void AiActionButton_Loaded(object sender, RoutedEventArgs e)
		{
			UpdateContent();
			RefreshVisibility();
		}

		/// <summary>根据 AI 配置状态刷新按钮可见性。</summary>
		public void RefreshVisibility()
		{
			IsVisible = !HideWhenUnconfigured || OpenAiService.IsAiReviewConfigured();
		}

		/// <summary>忙碌期间保留按钮原始状态。</summary>
		public void SetBusy(bool busy, string busyToolTip = null, System.Action stop = null)
		{
			if (busy)
			{
				if (!_isBusy)
				{
					_savedToolTip = ToolTip;
					_wasEnabled = IsEnabled;
				}
				_stop = stop;
				ToolTip = busyToolTip;
				IsEnabled = _wasEnabled && _stop != null;
			}
			else if (_isBusy)
			{
				ToolTip = busyToolTip ?? _savedToolTip;
				_savedToolTip = null;
				_stop = null;
				IsEnabled = _wasEnabled;
				_busyStatus = null;
			}
			_isBusy = busy;
			_icon.IsVisible = !busy;
			_progress.IsVisible = _progress.IsIndeterminate = busy;
			UpdateContent();
		}

		/// <summary>v4.0.9：busy 期间更新按钮上直接可见的动态状态文案（排队/重试/生成进度）。
		/// 传 null 恢复为默认 busy 文案。非 busy 时调用无效果。</summary>
		public void SetBusyStatus([Null] string status)
		{
			if (!_isBusy || _busyStatus == status)
			{
				return;
			}
			_busyStatus = status;
			UpdateContent();
		}

		private void UpdateContent()
		{
			string label = string.IsNullOrWhiteSpace(ActionVerb) ? "AI" : "AI " + ActionVerb;
			string text = PreferencesLocalization.Current(_stop == null ? label : "Stop");
			if (_stop != null)
			{
				string description = PreferencesLocalization.Current("Stop the current AI task");
				ToolTip = description + "\n" + (_busyStatus ?? PreferencesLocalization.Current(label));
			}
			_label.Text = _isBusy && !string.IsNullOrWhiteSpace(_busyStatus) ? text + " · " + _busyStatus : text;
			AutomationProperties.SetName(this, _label.Text);
		}

		private static void OnActionVerbChanged(global::Avalonia.AvaloniaObject d, global::Avalonia.AvaloniaPropertyChangedEventArgs e)
		{
			((AiActionButton)d).UpdateContent();
		}
	}
}
