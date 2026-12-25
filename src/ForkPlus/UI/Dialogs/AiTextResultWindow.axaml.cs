using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using ForkPlus;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.WpfCompat;
using ForkPlus.Utils.Http;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Input.Platform; // Migration note：Avalonia 12 的 SetTextAsync 移到了 ClipboardExtensions 扩展方法。
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	/// <summary>通用 AI 文本结果流式显示窗口。功能1（AI 解释 commit）和功能3（AI 生成 PR 描述）共用。
	/// 调用方通过 StartStreaming(title, requestAction) 传入一个"启动 AI 请求并把 chunk 回写到本窗口"的委托。
	/// v3.9.0：继承 AiResultWindowBase，流式渲染委托给 AiStreamingWebView 控件。</summary>
	public partial class AiTextResultWindow : AiResultWindowBase, ILocalizableControl
	{
		// 用户传入的"重试"委托：每次点 Retry 都重新执行一次 AI 请求
		private Action<AiTextResultWindow, JobMonitor, string> _requestAction;
		private JobMonitor _currentMonitor;
		private bool _ready;
		private bool _closed;
		internal Button CopyButton => TaskHeader.CopyButton;

		internal override ForkPlus.UI.Controls.AiTaskHeader HeaderBar => TaskHeader;

		public AiTextResultWindow()
		{
			InitializeComponent();
			TaskHeader.Configure(StopButton_Click, RetryButton_Click);
			CopyButton.IsVisible = true;
			CopyButton.Click += CopyButton_Click;
			RetryButton.IsEnabled = false;
			PreferencesLocalization.ApplyCurrent(this);
			// 主题切换跟随（2026-09-07，AI 内容"看不清"批量修复）：
			// WebView2 兼容层按 PreferredColorScheme 改写 CSS，运行中切皮肤需重设才会重渲染，
			// 否则内容停留在旧主题配色（AiCodeReviewWindow 已有同样订阅）。
			WeakEventManager<NotificationCenter, EventArgs<ThemeType>>.AddHandler(NotificationCenter.Current, "ApplicationThemeChanged", ApplicationThemeChanged);
			Loaded += AiTextResultWindow_Loaded;
		}

		private void ApplicationThemeChanged(object sender, EventArgs<ThemeType> e)
		{
			AiStreamingView.UpdateTheme();
		}

		private async void AiTextResultWindow_Loaded(object sender, RoutedEventArgs e)
		{
			Loaded -= AiTextResultWindow_Loaded;
			InitializeModelComboBox();
			TaskHeader.ApplyLocalization();
			// v3.9.0：流式渲染进度回调 → 更新状态栏字数
			AiStreamingView.StreamingProgress += delegate(int chars)
			{
				StatusTextBlock.Text = PreferencesLocalization.FormatCurrent("Generating... ({0} chars)", chars);
			};
			await AiStreamingView.InitializeAsync();
			_ready = true;
			if (_requestAction != null)
			{
				RunRequest();
			}
		}

		/// <summary>启动一次 AI 请求。调用方在 requestAction 内调用 OnChunk(monitor, chunk) 把流式数据写回。</summary>
		public void StartStreaming(string title, Action<AiTextResultWindow, JobMonitor, string> requestAction)
		{
			TitleTextBlock.Text = title;
			base.Title = title;
			_requestAction = requestAction;
			// 如果窗口已加载，立即启动；否则 Loaded 事件会触发 RunRequest
			if (_ready)
			{
				RunRequest();
			}
		}

		private void RunRequest()
		{
			string model = ModelComboBox.SelectedItem as string;
			var request = _requestAction;
			if (!_ready || _closed || request == null)
			{
				return;
			}
			_currentMonitor?.Cancel();
			var monitor = _currentMonitor = new JobMonitor();
			TaskHeader.SetBusy(true);
			CopyButton.IsEnabled = false;
			AiStreamingView.StartStreaming();
			AiStreamingView.ShowContent();
			StatusTextBlock.Text = PreferencesLocalization.Current("Queued...");
			monitor.SetProgressAction(delegate
			{
				string message = monitor.ProgressMessage;
				PostIfCurrent(monitor, () => StatusTextBlock.Text = message ?? "");
			});
			Task.Run(delegate
			{
				try
				{
					if (!monitor.IsCanceled)
					{
						request(this, monitor, model);
					}
				}
				catch (Exception ex)
				{
					Log.Error("AiTextResultWindow request action failed", ex);
					OnError(monitor, ex.Message);
				}
			});
		}

		private void PostIfCurrent(JobMonitor monitor, Action action)
		{
			Dispatcher.Post(delegate
			{
				if (_currentMonitor == monitor && !monitor.IsCanceled)
				{
					action();
				}
			});
		}

		public void OnChunk(JobMonitor monitor, string chunk)
		{
			AiStreamingView.AppendChunk(chunk, monitor);
		}

		public void OnSuccess(JobMonitor monitor, string finalMarkdown = null)
		{
			PostIfCurrent(monitor, delegate
			{
				AiStreamingView.RenderFinal(finalMarkdown);
				CopyButton.IsEnabled = !string.IsNullOrWhiteSpace(AiStreamingView.GetMarkdown());
				FinishRequest("Done");
			});
		}

		public void OnError(JobMonitor monitor, string errorMessage)
		{
			PostIfCurrent(monitor, delegate
			{
				AiStreamingView.ShowFallback(PreferencesLocalization.Current("Error"), errorMessage);
				FinishRequest("Failed");
			});
		}

		private void FinishRequest(string status)
		{
			_currentMonitor = null;
			AiStreamingView.StopStreaming();
			TaskHeader.SetBusy(false);
			StatusTextBlock.Text = PreferencesLocalization.Current(status);
		}

		protected override void OnClosed(EventArgs e)
		{
			_closed = true;
			_currentMonitor?.Cancel();
			_currentMonitor = null;
			AiStreamingView.StopStreaming();
			base.OnClosed(e);
		}

		private void RetryButton_Click(object sender, RoutedEventArgs e)
		{
			RunRequest();
		}

		private void StopButton_Click(object sender, RoutedEventArgs e)
		{
			_currentMonitor?.Cancel();
			FinishRequest("Stopped");
		}

		// v4.0.6：原实现 Clipboard.SetTextAsync(md).GetAwaiter().GetResult() 在 UI 线程
		// 同步阻塞异步任务——剪贴板写入需要 UI 线程派发时即死锁。事件处理器改 async/await
		// （try/catch 全覆盖，异常语义与原先一致只记日志）。
		private async void CopyButton_Click(object sender, RoutedEventArgs e)
		{
			string md = AiStreamingView.GetMarkdown();
			if (string.IsNullOrEmpty(md))
			{
				return;
			}
			try
			{
				await Clipboard.SetTextAsync(md);
				StatusTextBlock.Text = PreferencesLocalization.Current("Copied to clipboard");
			}
			catch (Exception ex)
			{
				Log.Warn("Copy to clipboard failed: " + ex.Message);
			}
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.ApplyCurrent(this);
			TaskHeader.ApplyLocalization();
		}
	}
}
