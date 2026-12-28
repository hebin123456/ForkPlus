using System;
using ForkPlus.UI.WpfCompat;
using System.ComponentModel;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup;
using ForkPlus.Accounts;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Commands.LeanBranching;
using ForkPlus.Git.Diff;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Utils.Http;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Newtonsoft.Json.Linq;
using ForkPlus.UI.Helpers;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class AiCodeReviewWindow : AiResultWindowBase, ILocalizableControl
	{
		private class AiReviewSuggestion
		{
			public string File { get; set; }

			public int Line { get; set; }

			public string Comment { get; set; }

			public string OldText { get; set; }

			public string NewText { get; set; }
		}

		private RepositoryUserControl _repositoryUserControl;

		private bool _startUpFinished;

		private AiCodeReviewTarget _target;

		private AiAgent _aiAgent;

		private Job _aiReviewJob;

		private Job _fileReviewDiffJob;

		private bool _isClosed;
		private bool _currentFileOnly;
		private bool _stacked;
		private double _resultWidth = 350;
		private double _treeWidth = 244;
		private double _resultFraction = 0.44;

		private AiCodeReviewTarget.Files _fileReviewTarget;

		private List<AiReviewSuggestion> _suggestions = new List<AiReviewSuggestion>();

		private string _aiReviewMarkdown;

		private string _aiReviewHtml;

		private string _selectedFileReviewPath;

		private string _aiReviewStatusMessage;

		private readonly Dictionary<string, string> _fileReviewHtmlCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		private const int AiResultColumn = 2;

		private const int FileReviewTreeColumn = 0;

		// v3.9.0：流式渲染字段已移至 AiStreamingWebView 控件，本窗口不再直接管理

		internal override ForkPlus.UI.Controls.AiTaskHeader HeaderBar => TaskHeader;

		public AiCodeReviewWindow()
		{
			// v3.10.3：ShowInTaskbar 由 AiWindowService.Show 统一设置（所有 AI 结果窗口一致）。
			// 修复链 23：删除 WindowStartupLocation=CenterScreen——多显示器下它把窗口
			// 居中到主显示器而非主窗口所在屏（打开方改用 ShowAtOwnerScreen 定位）。
			InitializeComponent();
			TaskHeader.Configure(StopButton_Click, RetryButton_Click);
			CopyButton.IsVisible = true;
			ReviewScope.IsEnabled = false;
			CopyButton.Click += async (_, _) => await CopyResultAsync(DisplayedMarkdown);
			AiResultGrid.SizeChanged += (_, _) => ArrangeReview();
			AiStreamingView.StreamingProgress += chars =>
				StatusTextBlock.Text = PreferencesLocalization.FormatCurrent("Generating... ({0} chars)", chars);
			FileReviewFileListUserControl.SelectionChanged += FileReviewFileListUserControl_SelectionChanged;
			FileReviewGrid.SizeChanged += FileReviewGrid_SizeChanged;
			if (global::ForkPlus.DesignTimeHelper.IsInDesignMode())
			{
				base.Title = PreferencesLocalization.Current("AI Code Review");
				TitleTextBlock.Text = PreferencesLocalization.Current("AI Code Review");
			}
		}

		public AiCodeReviewWindow(RepositoryUserControl repositoryUserControl, AiCodeReviewTarget target, [Null] AiAgent aiAgent)
			: this()
		{
			AiCodeReviewWindow aiCodeReviewWindow = this;
			if (global::ForkPlus.DesignTimeHelper.IsInDesignMode())
			{
				return;
			}
			_repositoryUserControl = repositoryUserControl;
			_target = target;
			_aiAgent = aiAgent;
			ApplyLocalization();
			base.Loaded += StartReview;
			async void StartReview(object sender, RoutedEventArgs e)
			{
				base.Loaded -= StartReview;
				await aiCodeReviewWindow.InitializeStreamingView();
				if (!_isClosed)
				{
					RetryAiReview(_target, replaceAll: true);
				}
			}
			base.SizeChanged += Window_SizeChanged;
			base.Activated += Window_Activated;
			// 初始化模型下拉选择（后台拉取模型列表）
			ModelComboBox.IsVisible = _aiAgent == null;
			if (ModelComboBox.IsVisible)
			{
				InitializeModelComboBox();
			}
			TaskHeader.SetBusy(true, canStop: false);
			RestoreAiResultColumnWidth();
			if (target is AiCodeReviewTarget.Files fileTarget)
			{
				RevisionDetails.Collapse();
				FileReviewGrid.Show();
				_fileReviewTarget = fileTarget;
				FileReviewDiffControl.RepositoryUserControl = repositoryUserControl;
				// 修复（2026-09-16，"对 xx 个文件进行代码检视页面屏蔽 暂存/丢弃 浮窗"）：
				// 检视页面是只读场景，文件 diff 选中区域旁的 Stage/Discard 悬浮按钮无意义且易误触。
				FileReviewDiffControl.ShowStageDiscardButtons = false;
				InitializeFileReviewList(fileTarget);
			}
			else
			{
				RevisionDetails.Initialize(repositoryUserControl, RevisionDetailsUserControlMode.AiReview);
				RevisionDetails.Loaded += delegate
				{
					if (target is AiCodeReviewTarget.Branch branch2)
					{
						aiCodeReviewWindow.RevisionDetails.ShowRevisionDetails(new RevisionDiffTarget.Range(branch2.Dst, branch2.Src));
					}
					else if (target is AiCodeReviewTarget.ShaRange shaRange2)
					{
						aiCodeReviewWindow.RevisionDetails.ShowRevisionDetails(new RevisionDiffTarget.Range(shaRange2.Dst, shaRange2.Src));
					}
				};
				RevisionDetails.RevisionDetailsUpdated += delegate(object s, RevisionDetails e)
				{
					aiCodeReviewWindow.RefreshTitle(e);
				};
			}
			GridSplitter.DragCompleted += delegate
			{
				aiCodeReviewWindow.SaveAiResultColumnWidth();
			};
			FileReviewGridSplitter.DragCompleted += delegate
			{
				aiCodeReviewWindow.SaveFileReviewTreeColumnWidth();
			};
			WeakEventManager<NotificationCenter, EventArgs<ThemeType>>.AddHandler(NotificationCenter.Current, "ApplicationThemeChanged", ApplicationThemeChanged);
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			TaskHeader.ApplyLocalization();
			FilesTitle.Text = PreferencesLocalization.Current("Changed files");
			AllResultsLabel.Text = PreferencesLocalization.Current("All review results");
			CurrentFileLabel.Text = PreferencesLocalization.Current("Current file");
			ScopeHeading.IsVisible = _target is AiCodeReviewTarget.Files;
			ApplyTargetTitleLocalization();
			RevisionDetails.ApplyLocalization();
			if (FileReviewDiffControl is ILocalizableControl localizableDiffControl)
			{
				localizableDiffControl.ApplyLocalization();
			}
			if (AiStreamingView.WebView?.CoreWebView2 != null && !string.IsNullOrWhiteSpace(_aiReviewHtml))
			{
				_fileReviewHtmlCache.Clear();
				RenderAiReviewOutput();
			}
		}

		private void ApplyTargetTitleLocalization()
		{
			if (_target is AiCodeReviewTarget.Branch branch)
			{
				base.Title = PreferencesLocalization.FormatCurrent("{0} - {1} Review", branch.Name, ReviewProviderName(_aiAgent));
				LocalBranch localBranch = _repositoryUserControl?.RepositoryData?.References.LocalMain(_repositoryUserControl.GitModule);
				RemoteBranch remoteBranch = _repositoryUserControl?.RepositoryData?.References.Upstream(localBranch);
				TitleTextBlock.Text = PreferencesLocalization.FormatCurrent("Code review for {0}...{1}", branch.Name, remoteBranch?.Name ?? "");
			}
			else if (_target is AiCodeReviewTarget.ShaRange shaRange)
			{
				base.Title = PreferencesLocalization.FormatCurrent("{0} - {1} Review", shaRange.Dst.ToAbbreviatedString(), ReviewProviderName(_aiAgent));
				TitleTextBlock.Text = PreferencesLocalization.FormatCurrent("Code review for {0}..{1}", shaRange.Src.ToAbbreviatedString(), shaRange.Dst.ToAbbreviatedString());
			}
			else if (_target is AiCodeReviewTarget.Files files)
			{
				base.Title = PreferencesLocalization.FormatCurrent("{0} files - {1} Review", files.ChangedFiles.Length, ReviewProviderName(_aiAgent));
				TitleTextBlock.Text = PreferencesLocalization.FormatCurrent("Code review for {0} files", files.ChangedFiles.Length);
			}
			else
			{
				base.Title = PreferencesLocalization.Current("AI Code Review");
				TitleTextBlock.Text = PreferencesLocalization.Current("AI Code Review");
			}
		}

		/// <summary>v3.9.0：初始化 AiStreamingWebView 控件 + 订阅 web 消息（suggestion 按钮回调）。</summary>
		private async Task InitializeStreamingView()
		{
			await AiStreamingView.InitializeAsync();
			// v3.9.0：非 scroll-at-bottom 的消息转发到这里处理（suggestion 按钮）
			AiStreamingView.WebMessageReceived += delegate(string message)
			{
				if (message.StartsWith("preview-suggestion:", StringComparison.Ordinal))
				{
					if (int.TryParse(message.Substring("preview-suggestion:".Length), out int index))
					{
						Dispatcher.Post(new Action(delegate
						{
							PreviewSuggestion(index);
						}));
					}
				}
			};
		}

		private void ApplicationThemeChanged(object sender, EventArgs<ThemeType> e)
		{
			AiStreamingView.UpdateTheme();
		}

		// Migration note（根因）：WPF OnSourceInitialized 在 Avalonia 无对应生命周期（原为死代码，
		// 窗口位置从未恢复）。改 OnOpened override（CustomWindow 已提供 OnOpened 虚链）。
		protected override void OnOpened(EventArgs e)
		{
			base.OnSourceInitialized(e);
			if (global::ForkPlus.DesignTimeHelper.IsInDesignMode())
			{
				return;
			}
			this.SetWindowLocationState(ForkPlusSettings.Default.AiResultWindowLocationState);
			if (WpfApp.MainWindow?.WindowState == global::Avalonia.Controls.WindowState.Maximized)
			{
				WindowState = global::Avalonia.Controls.WindowState.Maximized; // Migration note：自动转换误将属性名写成全限定类型名，恢复属性赋值。
			}
		}

		// Migration note（根因）：原为非 override 的隐藏方法，CustomWindow.PositionChanged 的
		// 虚分发永远到不了这里（移动窗口保存位置从未执行）。改 override 接入分发链。
		protected override void OnLocationChanged(EventArgs e)
		{
			base.OnLocationChanged(e);
			if (_startUpFinished)
			{
				ForkPlusSettings.Default.AiResultWindowLocationState = this.GetWindowLocationState();
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
			else
			{
				base.OnKeyDown(e);
			}
		}

		protected override void OnClosed(EventArgs e)
		{
			base.OnClosed(e);
			if (global::ForkPlus.DesignTimeHelper.IsInDesignMode())
			{
				return;
			}
			_isClosed = true;
			_aiReviewJob?.Monitor.Cancel();
			_fileReviewDiffJob?.Monitor.Cancel();
			AiStreamingView.WebView?.Dispose();
			ActivateMainWindow();
		}

		private static void ActivateMainWindow()
		{
			Window mainWindow = WpfApp.MainWindow;
			if (mainWindow == null)
			{
				return;
			}
			if (mainWindow.WindowState == global::Avalonia.Controls.WindowState.Minimized)
			{
				mainWindow.WindowState = global::Avalonia.Controls.WindowState.Normal;
			}
			mainWindow.Activate();
			mainWindow.Topmost = true;
			mainWindow.Topmost = false;
		}

		private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (_startUpFinished)
			{
				ForkPlusSettings.Default.AiResultWindowLocationState = this.GetWindowLocationState();
			}
		}

		private void FileReviewGrid_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (e.NewSize.Width > 0)
				SizeFileTree(e.NewSize.Width);
		}

		private void Window_Activated(object sender, EventArgs e)
		{
			if (!_startUpFinished)
			{
				_startUpFinished = true;
			}
		}

		private void RefreshTitle(RevisionDetails revisionDetails)
		{
			revisionDetails.MessageParts(out var subject, out var _);
			base.Title = revisionDetails.Sha.ToAbbreviatedString() + " " + subject;
		}

		protected override void OnModelChanged(string selected)
		{
			base.OnModelChanged(selected);
			ApplyTargetTitleLocalization();
		}

		private string ReviewProviderName([Null] AiAgent aiAgent)
		{
			return aiAgent?.Name ?? (ModelComboBox.SelectedItem as string) ?? ForkPlusSettings.Default.AiReviewSelectedModel ?? "AI";
		}

		private void RestoreAiResultColumnWidth()
		{
			var settings = ForkPlusSettings.Default;
			if (double.IsFinite(settings.AiResultColumnWidth) && settings.AiResultColumnWidth > 0)
				_resultWidth = settings.AiResultColumnWidth;
			if (double.IsFinite(settings.AiReviewFileTreeColumnWidth) && settings.AiReviewFileTreeColumnWidth > 0)
				_treeWidth = settings.AiReviewFileTreeColumnWidth;
			ArrangeReview();
		}

		private void ArrangeReview()
		{
			var size = AiResultGrid.Bounds.Size;
			if (size.Width <= 0 || size.Height <= 0) return;
			_stacked = size.Width < 944;
			var columns = AiResultGrid.ColumnDefinitions;
			var rows = AiResultGrid.RowDefinitions;
			// Keep all panes alive. Reparenting the WebView loses scroll and the active review.
			Grid.SetColumn(GridSplitter, _stacked ? 0 : 1);
			Grid.SetRow(GridSplitter, _stacked ? 1 : 0);
			Grid.SetColumn(ResultsPane, _stacked ? 0 : 2);
			Grid.SetRow(ResultsPane, _stacked ? 2 : 0);
			GridSplitter.ResizeDirection = _stacked ? GridResizeDirection.Rows : GridResizeDirection.Columns;
			columns[0].MinWidth = _stacked ? 0 : 552;
			columns[1].Width = new GridLength(_stacked ? 0 : 10);
			columns[AiResultColumn].MinWidth = _stacked ? 0 : 300;
			columns[AiResultColumn].Width = new GridLength(_stacked ? 0 : Math.Clamp(_resultWidth, 300, size.Width - 562));
			rows[0].MinHeight = _stacked ? 130 : 0;
			rows[1].Height = new GridLength(_stacked ? 10 : 0);
			rows[2].MinHeight = _stacked ? 118 : 0;
			rows[2].Height = new GridLength(_stacked ? Math.Clamp(size.Height * _resultFraction, 118, Math.Max(118, size.Height - 140)) : 0);
		}

		private void SizeFileTree(double width)
		{
			var tree = FileReviewGrid.ColumnDefinitions[FileReviewTreeColumn];
			tree.MaxWidth = Math.Max(160, Math.Min(width - 318, width * 0.4));
			tree.Width = new GridLength(Math.Clamp(_treeWidth, 160, tree.MaxWidth));
		}

		private void SaveAiResultColumnWidth()
		{
			if (_stacked)
			{
				_resultFraction = ResultsPane.Bounds.Height / Math.Max(1, AiResultGrid.Bounds.Height);
				return;
			}
			_resultWidth = AiResultGrid.ColumnDefinitions[AiResultColumn].ActualWidth;
			ForkPlusSettings.Default.AiResultColumnWidth = _resultWidth;
			ForkPlusSettings.Default.Save();
		}

		private void SaveFileReviewTreeColumnWidth()
		{
			_treeWidth = FileReviewGrid.ColumnDefinitions[FileReviewTreeColumn].ActualWidth;
			ForkPlusSettings.Default.AiReviewFileTreeColumnWidth = _treeWidth;
			ForkPlusSettings.Default.Save();
		}

		private void RetryAiReview(AiCodeReviewTarget target, bool replaceAll)
		{
			if (_repositoryUserControl?.GitModule == null || target == null)
			{
				return;
			}
			_aiReviewJob?.Monitor.Cancel();
			PrepareAiReviewUi(replaceAll, target);
			if (_aiAgent != null)
			{
				ReviewWithAiAgent(_repositoryUserControl.GitModule, target, _aiAgent, replaceAll);
			}
			else if (OpenAiService.IsAiReviewConfigured())
			{
				ReviewWithOpenAi(_repositoryUserControl.GitModule, target, replaceAll);
			}
			else
			{
				ShowError(PreferencesLocalization.Current("AI Review is not configured."));
			}
		}

		private void PrepareAiReviewUi(bool replaceAll, AiCodeReviewTarget target)
		{
			// v3.9.0：流式渲染状态委托给 AiStreamingWebView
			AiStreamingView.ShowBusy();
			TaskHeader.SetBusy(true);
			CopyButton.IsEnabled = ReviewScope.IsEnabled = false;
			AiStreamingView.Fallback.Collapse();
			if (replaceAll)
			{
				AiStreamingView.WebView.Collapse();
				_suggestions.Clear();
				_aiReviewMarkdown = "";
				_aiReviewHtml = "";
				_aiReviewStatusMessage = null;
				_fileReviewHtmlCache.Clear();
				AiStreamingView.StartStreaming();
			}
			else if (target is AiCodeReviewTarget.Files files)
			{
				_aiReviewStatusMessage = PreferencesLocalization.FormatCurrent("Retrying AI review for {0} files...", ReviewableFiles(files.ChangedFiles).Length);
				AiStreamingView.ResumeStreaming();
			}
			else
			{
				AiStreamingView.ResumeStreaming();
			}
			StatusTextBlock.Text = PreferencesLocalization.Current("Queued...");
		}

		private void ReviewWithOpenAi(GitModule gitModule, AiCodeReviewTarget target, bool replaceAll)
		{
			if (target is AiCodeReviewTarget.Files files)
			{
				ReviewFilesWithOpenAi(gitModule, files, replaceAll);
				return;
			}
			Sha src;
			Sha dst;
			if (target is AiCodeReviewTarget.Branch branch)
			{
				src = branch.Src;
				dst = branch.Dst;
			}
			else
			{
				if (!(target is AiCodeReviewTarget.ShaRange shaRange))
				{
					return;
				}
				src = shaRange.Src;
				dst = shaRange.Dst;
			}
			string model = ModelComboBox.SelectedItem as string;
			_aiReviewJob = _repositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("AI Code Review"), delegate(JobMonitor monitor)
			{
				// 订阅进度回调：monitor.Update 触发时把阶段文字（排队/请求中/生成中等）同步到状态栏
				monitor.SetProgressAction(delegate
				{
					UpdateStatus(monitor, monitor.ProgressMessage);
				});
				UpdateStatus(monitor, PreferencesLocalization.Current("Collecting diff..."));
				GitCommandResult<string> patchResult = new GetRangePatchGitCommand().Execute(gitModule, src, dst);
				if (monitor.IsCanceled)
				{
					return;
				}
				if (!patchResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						if (_isClosed || monitor.IsCanceled)
						{
							return;
						}
						ShowError(PreferencesLocalization.Current("Cannot get diff:\n") + patchResult.Error.FriendlyDescription);
						SendAiReviewCompletedNotification(gitModule, success: false);
					});
				}
				else
				{
					OpenAiService openAiService = OpenAiService.CreateFromAiReviewSettings(model);
					ServiceResult<OpenAiResponse> codeReviewResult = openAiService.CodeReview(patchResult.Result, monitor, chunk => AiStreamingView.AppendChunk(chunk, monitor));
					if (monitor.IsCanceled)
					{
						return;
					}
					if (!codeReviewResult.Succeeded)
					{
						base.Dispatcher.Post(delegate
						{
							if (_isClosed || monitor.IsCanceled)
							{
								return;
							}
							ShowError(codeReviewResult.Error.FriendlyMessage);
							SendAiReviewCompletedNotification(gitModule, success: false);
						});
					}
					else
					{
						string aiReviewMarkdown = codeReviewResult.Result.Message;
						string aiReviewDisplayMarkdown = RemoveSuggestionBlocks(aiReviewMarkdown);
						GitCommandResult<string> btResult = ConvertMarkdownToHtml(aiReviewDisplayMarkdown);
						base.Dispatcher.Post(delegate
						{
							if (_isClosed || monitor.IsCanceled)
							{
								return;
							}
							if (!btResult.Succeeded)
							{
								ShowError(btResult.Error.FriendlyDescription);
								SendAiReviewCompletedNotification(gitModule, success: false);
							}
							else
							{
								ApplyAiReviewResult(target, aiReviewDisplayMarkdown, aiReviewMarkdown, btResult.Result, replaceAll);
								SendAiReviewCompletedNotification(gitModule, success: true);
							}
						});
					}
				}
			});
		}

		private void ReviewFilesWithOpenAi(GitModule gitModule, AiCodeReviewTarget.Files target, bool replaceAll)
		{
			string model = ModelComboBox.SelectedItem as string;
			_aiReviewJob = _repositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("AI Code Review"), delegate(JobMonitor monitor)
			{
				// 订阅进度回调：monitor.Update 触发时把阶段文字（排队/请求中/生成中等）同步到状态栏
				monitor.SetProgressAction(delegate
				{
					UpdateStatus(monitor, monitor.ProgressMessage);
				});
				UpdateStatus(monitor, PreferencesLocalization.Current("Collecting diff..."));
				GitCommandResult<string> contextResult = BuildFileReviewContext(gitModule, target, monitor);
				if (monitor.IsCanceled)
				{
					return;
				}
				if (!contextResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						if (_isClosed || monitor.IsCanceled)
						{
							return;
						}
						ShowError(contextResult.Error.FriendlyDescription);
						SendAiReviewCompletedNotification(gitModule, success: false);
					});
					return;
				}
				OpenAiService openAiService = OpenAiService.CreateFromAiReviewSettings(model);
				ServiceResult<OpenAiResponse> codeReviewResult = openAiService.CodeReviewFiles(contextResult.Result, monitor, chunk => AiStreamingView.AppendChunk(chunk, monitor));
				if (monitor.IsCanceled)
				{
					return;
				}
				if (!codeReviewResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						if (_isClosed || monitor.IsCanceled)
						{
							return;
						}
						ShowError(codeReviewResult.Error.FriendlyMessage + "\n\n" + PreferencesLocalization.Current("AI service may be busy or timed out. Please retry later, reduce selected files, or increase retry/timeout in Preferences > AI Enhancement."));
						SendAiReviewCompletedNotification(gitModule, success: false);
					});
					return;
				}
				string aiReviewMarkdown = codeReviewResult.Result.Message;
				string aiReviewDisplayMarkdown = RemoveSuggestionBlocks(aiReviewMarkdown);
				GitCommandResult<string> btResult = ConvertMarkdownToHtml(aiReviewDisplayMarkdown);
				base.Dispatcher.Post(delegate
				{
					if (_isClosed || monitor.IsCanceled)
					{
						return;
					}
					if (!btResult.Succeeded)
					{
						ShowError(btResult.Error.FriendlyDescription);
						SendAiReviewCompletedNotification(gitModule, success: false);
					}
					else
					{
						ApplyAiReviewResult(target, aiReviewDisplayMarkdown, aiReviewMarkdown, btResult.Result, replaceAll);
						SendAiReviewCompletedNotification(gitModule, success: true);
					}
				});
			});
		}

		private void InitializeFileReviewList(AiCodeReviewTarget.Files target)
		{
			ChangedFile[] files = target.ChangedFiles.Where((ChangedFile x) => !x.IsDirectory && !(x is SubmoduleChangedFile)).ToArray();
			FileReviewFileListUserControl.Mode = FileListMode.Tree;
			FileReviewFileListUserControl.SetItemSource(files, forceRefresh: true, restoreSelection: false);
			if (!FileReviewFileListUserControl.SelectFirstAvailableFile() && files.FirstOrDefault() is ChangedFile firstFile)
			{
				ShowFileDiff(_repositoryUserControl.GitModule, firstFile, target.Amend);
			}
		}

		private void FileReviewFileListUserControl_SelectionChanged(object sender, FileListEventArgs e)
		{
			if (_fileReviewTarget == null || _repositoryUserControl?.GitModule == null)
			{
				return;
			}
			if (e.SelectedFile != null && !e.SelectedFile.IsDirectory && !(e.SelectedFile is SubmoduleChangedFile))
			{
				ShowFileDiff(_repositoryUserControl.GitModule, e.SelectedFile, _fileReviewTarget.Amend);
			}
		}

		private void RetryButton_Click(object sender, RoutedEventArgs e)
		{
			RetryAiReview(_target, replaceAll: true);
		}

		private void FileReviewFileListUserControl_ContextMenuOpening(object sender, global::Avalonia.Input.ContextRequestedEventArgs e)
		{
			if (!(_target is AiCodeReviewTarget.Files filesTarget))
			{
				e.Handled = true;
				return;
			}
			ChangedFile[] files = ReviewableFiles(ClickedFileReviewItems());
			if (files.Length == 0)
			{
				e.Handled = true;
				return;
			}
			ContextMenu contextMenu = FileReviewFileListUserControl.ContextMenu;
			contextMenu.Items.Clear();
			MenuItem retryMenuItem = new MenuItem
			{
				Header = files.Length == 1
					? PreferencesLocalization.Current("Retry AI Review")
					: PreferencesLocalization.FormatCurrent("Retry AI Review for {0} files", files.Length),
				IsEnabled = RetryButton.IsEnabled
			};
			retryMenuItem.Click += delegate
			{
				RetryAiReview(new AiCodeReviewTarget.Files(files, filesTarget.Amend), replaceAll: false);
			};
			contextMenu.Items.Add(retryMenuItem);
		}

		private ChangedFile[] ClickedFileReviewItems()
		{
			if (FileReviewFileListUserControl.TreeView.LastClickedItem is FileListItem clickedItem)
			{
				if (FileReviewFileListUserControl.TreeView.SelectedItems.Contains(clickedItem))
				{
					return ExpandFileListItems(FileReviewFileListUserControl.TreeView.SelectedItems.CompactMap((object x) => x as FileListItem));
				}
				return ExpandFileListItems(new FileListItem[1] { clickedItem });
			}
			return ExpandFileListItems(FileReviewFileListUserControl.TreeView.SelectedItems.CompactMap((object x) => x as FileListItem));
		}

		private static ChangedFile[] ExpandFileListItems(IEnumerable<FileListItem> items)
		{
			List<ChangedFile> files = new List<ChangedFile>();
			foreach (FileListItem item in items ?? Enumerable.Empty<FileListItem>())
			{
				AppendFileListItemFiles(item, files);
			}
			return files.ToArray();
		}

		private static void AppendFileListItemFiles(FileListItem item, List<ChangedFile> files)
		{
			if (item == null || item.IsHidden)
			{
				return;
			}
			if (!item.HasChildren)
			{
				files.Add(item.ChangedFile);
				return;
			}
			foreach (FileListItem child in item.Children.OfType<FileListItem>())
			{
				AppendFileListItemFiles(child, files);
			}
		}

		private void ShowFileDiff(GitModule gitModule, ChangedFile changedFile, bool amend)
		{
			if (changedFile == null)
			{
				return;
			}
			_selectedFileReviewPath = changedFile.Path;
			if (_currentFileOnly && ReviewScope.IsEnabled && !string.IsNullOrEmpty(_aiReviewHtml))
			{
				RenderAiReviewOutput();
			}
			_fileReviewDiffJob?.Monitor.Cancel();
			_fileReviewDiffJob = _repositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("Load AI review diff"), delegate(JobMonitor monitor)
			{
				GitCommandResult<DiffContent> diff = new GetWorkingDirectoryFileChangesGitCommand().Execute(gitModule, changedFile, amend && changedFile.Staged ? new GetWorkingDirectoryFileChangesGitCommand.WorkingDirectoryRevisionDiffTarget.Amend() : null, ForkPlusSettings.Default.DiffContextSize, gitModule.Settings.TabWidth, ForkPlusSettings.Default.DiffIgnoreWhitespaces, ForkPlusSettings.Default.DiffShowEntireFile, loadLargeUntrackedFiles: true, resolvedConflict: false);
				if (monitor.IsCanceled)
				{
					return;
				}
				base.Dispatcher.Post(delegate
				{
					if (_isClosed || monitor.IsCanceled)
					{
						return;
					}
					FileReviewDiffControl.Content = diff;
				});
			}, JobFlags.Hidden, showMessageWhenDone: false);
		}

		private GitCommandResult<string> BuildFileReviewContext(GitModule gitModule, AiCodeReviewTarget.Files target, JobMonitor monitor)
		{
			StringBuilder builder = new StringBuilder();
			int reviewedCount = 0;
			foreach (ChangedFile changedFile in target.ChangedFiles)
			{
				if (monitor.IsCanceled)
				{
					return GitCommandResult<string>.Failure(new GitCommandError.Cancelled());
				}
				if (changedFile.IsDirectory || changedFile is SubmoduleChangedFile)
				{
					continue;
				}
				reviewedCount++;
				monitor.Update(Math.Min(0.8, reviewedCount / Math.Max(1.0, target.ChangedFiles.Length)), PreferencesLocalization.FormatCurrent("Collecting {0}", changedFile.Path));
				builder.AppendLine("## File: " + changedFile.Path);
				builder.AppendLine();
				builder.AppendLine("### Diff");
				builder.AppendLine("```diff");
				GitCommandResult<string> diffResult = new GetWorkingDirectoryFileChangesGitCommand().GetChangesAsBinaryPatch(gitModule, changedFile, target.Amend);
				if (diffResult.Succeeded)
				{
					builder.AppendLine(TrimForPrompt(diffResult.Result, 60000));
				}
				else
				{
					builder.AppendLine("Cannot load diff: " + diffResult.Error.FriendlyDescription);
				}
				builder.AppendLine("```");
				builder.AppendLine();
				builder.AppendLine("### Full file");
				builder.AppendLine("```");
				builder.AppendLine(TrimForPrompt(ReadFileForReview(gitModule, changedFile), 80000));
				builder.AppendLine("```");
				builder.AppendLine();
			}
			if (reviewedCount == 0)
			{
				return GitCommandResult<string>.Failure(new GitCommandError.GenericError("No reviewable files selected."));
			}
			return GitCommandResult<string>.Success(builder.ToString());
		}

		private static string ReadFileForReview(GitModule gitModule, ChangedFile changedFile)
		{
			if (changedFile.ChangeType == ChangeType.Deleted)
			{
				return "(file deleted)";
			}
			try
			{
				string filePath = gitModule.MakePath(changedFile.Path);
				if (File.Exists(filePath))
				{
					return File.ReadAllText(filePath);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to read working tree file for AI review", ex);
			}
			try
			{
				GitRequestResult result = new GitRequest(gitModule).Command("show", (":" + changedFile.Path).Quotify()).Execute(silent: true);
				if (result.Success)
				{
					return result.Stdout;
				}
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to read index file for AI review", ex);
			}
			return "(file content unavailable)";
		}

		private static string TrimForPrompt(string text, int maxLength)
		{
			if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
			{
				return text ?? "";
			}
			return text.Substring(0, maxLength) + "\n\n... truncated for AI review ...";
		}

		private static List<AiReviewSuggestion> ExtractSuggestions(string markdown)
		{
			List<AiReviewSuggestion> result = new List<AiReviewSuggestion>();
			string marker = "```forkplus-ai-suggestions";
			int start = (markdown ?? "").IndexOf(marker, StringComparison.OrdinalIgnoreCase);
			if (start < 0)
			{
				return result;
			}
			start = (markdown ?? "").IndexOf('\n', start);
			if (start < 0)
			{
				return result;
			}
			int end = markdown.IndexOf("```", start + 1, StringComparison.Ordinal);
			if (end < 0)
			{
				return result;
			}
			string json = markdown.Substring(start + 1, end - start - 1).Trim();
			try
			{
				if (!(JToken.Parse(json) is JArray array))
				{
					return result;
				}
				foreach (JToken token in array)
				{
					string file = token["file"]?.Value<string>();
					string oldText = token["oldText"]?.Value<string>();
					string newText = token["newText"]?.Value<string>();
					if (string.IsNullOrWhiteSpace(file) || string.IsNullOrEmpty(oldText) || newText == null)
					{
						continue;
					}
					result.Add(new AiReviewSuggestion
					{
						File = file,
						Line = token["line"]?.Value<int>() ?? 0,
						Comment = token["comment"]?.Value<string>() ?? "",
						OldText = oldText,
						NewText = newText
					});
				}
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to parse AI review suggestions", ex);
			}
			return result;
		}

		private void PreviewSuggestion(int index)
		{
			if (_isClosed || _applyingSuggestion || _aiReviewJob != null || _suggestions == null || index < 0 || index >= _suggestions.Count)
			{
				return;
			}
			AiReviewSuggestion suggestion = _suggestions[index];
			try
			{
				AiSuggestionPreviewWindow window = new AiSuggestionPreviewWindow(_repositoryUserControl, suggestion.File, suggestion.Comment, suggestion.OldText, suggestion.NewText);
				window.SetOwnerAndCenter(this); // Migration note：WPF { Owner=this } → SetOwnerAndCenter。
				if (window.ShowDialog().GetValueOrDefault() && !_isClosed && index < _suggestions.Count && _suggestions[index] == suggestion)
				{
					ApplySuggestion(index);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to show AI suggestion preview", ex);
				ShowError(ex.Message);
			}
		}

		private readonly string _attributionSession = Guid.NewGuid().ToString();
		private bool _applyingSuggestion;

		private async void ApplySuggestion(int index)
		{
			if (_applyingSuggestion || _suggestions == null || index < 0 || index >= _suggestions.Count)
			{
				return;
			}
			AiReviewSuggestion suggestion = _suggestions[index];
			try
			{
				_applyingSuggestion = true;
				var module = _repositoryUserControl.GitModule;
				string filePath = module.MakePath(suggestion.File);
				if (!AiDevelopmentWindow.IsRepositoryPath(module.Path, filePath) || !File.Exists(filePath))
				{
					ShowError(PreferencesLocalization.FormatCurrent("Cannot find file: {0}", suggestion.File));
					return;
				}
				string content = File.ReadAllText(filePath);
				int matchIndex = content.IndexOf(suggestion.OldText, StringComparison.Ordinal);
				if (matchIndex < 0)
				{
					ShowError(PreferencesLocalization.FormatCurrent("Cannot apply suggestion because the target text was not found in {0}.", suggestion.File));
					return;
				}
				string updated = content.Remove(matchIndex, suggestion.OldText.Length).Insert(matchIndex, suggestion.NewText);
				if (content == updated) return;
				var report = await GitAiCheckpointShellCommand.BeginAsync(module, ReviewProviderName(_aiAgent),
					_attributionSession, new[] { filePath });
				if (report != null && (!IsVisible || _repositoryUserControl.GitModule != module ||
					index >= _suggestions.Count || _suggestions[index] != suggestion ||
					!AiDevelopmentWindow.IsRepositoryPath(module.Path, filePath) || File.ReadAllText(filePath) != content))
				{
					ShowError(PreferencesLocalization.FormatCurrent("Cannot apply suggestion because the target text was not found in {0}.", suggestion.File));
					return;
				}
				File.WriteAllText(filePath, updated, Encoding.UTF8);
				_suggestions.RemoveAt(index);
				_aiReviewStatusMessage = PreferencesLocalization.FormatCurrent("Applied suggestion to {0}.", suggestion.File);
				RenderAiReviewOutput();
				_repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
				if (report != null && !await report(new[] { filePath }) && IsVisible)
					ShowError(PreferencesLocalization.Current("Changes saved. git-ai checkpoint failed."));
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to apply AI suggestion", ex);
				ShowError(ex.Message);
			}
			finally
			{
				_applyingSuggestion = false;
			}
		}

		private static string RemoveSuggestionBlocks(string markdown)
		{
			if (string.IsNullOrEmpty(markdown))
			{
				return markdown ?? "";
			}
			return Regex.Replace(markdown, "```forkplus-ai-suggestions\\s*[\\s\\S]*?```", "", RegexOptions.IgnoreCase).Trim();
		}

		private void ApplyAiReviewResult(AiCodeReviewTarget target, string displayMarkdown, string rawMarkdown, string html, bool replaceAll)
		{
			FinishReview("Done");
			List<AiReviewSuggestion> newSuggestions = ExtractSuggestions(rawMarkdown);
			if (!replaceAll && target is AiCodeReviewTarget.Files files)
			{
				ChangedFile[] reviewableFiles = ReviewableFiles(files.ChangedFiles);
				displayMarkdown = MergeFileReviewMarkdown(_aiReviewMarkdown, displayMarkdown, reviewableFiles);
				_suggestions = MergeSuggestions(_suggestions, newSuggestions, reviewableFiles);
				GitCommandResult<string> mergedHtml = ConvertMarkdownToHtml(displayMarkdown);
				html = mergedHtml.Succeeded ? mergedHtml.Result : html;
				_aiReviewStatusMessage = PreferencesLocalization.FormatCurrent("Retried AI review for {0} files.", reviewableFiles.Length);
			}
			else
			{
				_suggestions = newSuggestions;
			}
			ShowMarkdownOutput(displayMarkdown, html, preserveStatusMessage: !replaceAll);
		}

		private static ChangedFile[] ReviewableFiles(IEnumerable<ChangedFile> files)
		{
			if (files == null)
			{
				return new ChangedFile[0];
			}
			return files
				.Where((ChangedFile file) => file != null && !file.IsDirectory && !(file is SubmoduleChangedFile))
				.GroupBy((ChangedFile file) => NormalizeReviewPath(file.Path))
				.Select((IGrouping<string, ChangedFile> group) => group.First())
				.ToArray();
		}

		private static List<AiReviewSuggestion> MergeSuggestions(List<AiReviewSuggestion> existingSuggestions, List<AiReviewSuggestion> newSuggestions, ChangedFile[] retriedFiles)
		{
			List<AiReviewSuggestion> mergedSuggestions = (existingSuggestions ?? new List<AiReviewSuggestion>())
				.Where((AiReviewSuggestion suggestion) => !ContainsReviewFile(retriedFiles, suggestion.File))
				.ToList();
			mergedSuggestions.AddRange(newSuggestions ?? new List<AiReviewSuggestion>());
			return mergedSuggestions;
		}

		private static string MergeFileReviewMarkdown(string existingMarkdown, string retryMarkdown, ChangedFile[] retriedFiles)
		{
			string existingWithoutRetriedFiles = RemoveFileReviewSections(existingMarkdown, retriedFiles);
			if (string.IsNullOrWhiteSpace(existingWithoutRetriedFiles))
			{
				return retryMarkdown ?? "";
			}
			if (string.IsNullOrWhiteSpace(retryMarkdown))
			{
				return existingWithoutRetriedFiles.Trim();
			}
			return existingWithoutRetriedFiles.TrimEnd() + "\n\n" + retryMarkdown.Trim();
		}

		private static string RemoveFileReviewSections(string markdown, ChangedFile[] retriedFiles)
		{
			if (string.IsNullOrWhiteSpace(markdown) || retriedFiles == null || retriedFiles.Length == 0)
			{
				return markdown ?? "";
			}
			string[] lines = NormalizeLineEndings(markdown).Split('\n');
			StringBuilder builder = new StringBuilder();
			for (int i = 0; i < lines.Length; i++)
			{
				if (TryParseMarkdownHeading(lines[i], out int level, out string heading) && HeadingMatchesAnyReviewFile(heading, retriedFiles))
				{
					i++;
					while (i < lines.Length)
					{
						if (TryParseMarkdownHeading(lines[i], out int nextLevel, out _) && nextLevel <= level)
						{
							i--;
							break;
						}
						i++;
					}
					continue;
				}
				builder.AppendLine(lines[i]);
			}
			return builder.ToString().Trim();
		}

		private void ReviewWithAiAgent(GitModule gitModule, AiCodeReviewTarget target, AiAgent aiAgent, bool replaceAll)
	{
		_aiReviewJob = _repositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("AI Code Review"), delegate(JobMonitor monitor)
		{
			// 修复（2026-09-10，"AI 检视一直显示排队中"）：JobQueue 并非串行队列（Schedule 里
			// task.Start 立即执行），"Queued..." 只是 PrepareAiReviewUi 设的初始文案；Agent
			//（Claude CLI）路径此前漏了 SetProgressAction 订阅——MakeCodeReviewShellCommand
			// 里的 monitor.Update 触发 _progressAction?.Invoke() 时为 null，状态栏在整个 CLI
			// 执行期间（可能数分钟）停在"排队中..."。与 OpenAI 路径（ReviewWithOpenAi/
			// ReviewFilesWithOpenAi）对齐：订阅进度回调，把阶段文字同步到状态栏。
			monitor.SetProgressAction(delegate
			{
				UpdateStatus(monitor, monitor.ProgressMessage);
			});
			GitCommandResult<string> codeReviewResult = new MakeCodeReviewShellCommand().Execute(aiAgent, target, gitModule.Path, monitor);
			if (monitor.IsCanceled)
				{
					return;
				}
				if (!codeReviewResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						if (_isClosed || monitor.IsCanceled)
						{
							return;
						}
						ShowError(codeReviewResult.Error.FriendlyDescription);
						SendAiReviewCompletedNotification(gitModule, success: false);
					});
				}
				else
				{
					string aiReviewMarkdown = codeReviewResult.Result;
					string aiReviewDisplayMarkdown = RemoveSuggestionBlocks(aiReviewMarkdown);
					GitCommandResult<string> btResult = ConvertMarkdownToHtml(aiReviewDisplayMarkdown);
					base.Dispatcher.Post(delegate
					{
						if (_isClosed || monitor.IsCanceled)
						{
							return;
						}
						if (!btResult.Succeeded)
						{
							ShowError(btResult.Error.FriendlyDescription);
							SendAiReviewCompletedNotification(gitModule, success: false);
						}
						else
						{
							ApplyAiReviewResult(target, aiReviewDisplayMarkdown, aiReviewMarkdown, btResult.Result, replaceAll);
							SendAiReviewCompletedNotification(gitModule, success: true);
						}
					});
				}
			});
		}

		private void ShowError(string error)
		{
			FinishReview("Failed");
			AiStreamingView.ShowFallback(PreferencesLocalization.Current("Error"), error);
		}

		private void UpdateStatus(JobMonitor monitor, string message)
		{
			Dispatcher.Post(delegate
			{
				if (!_isClosed && _aiReviewJob?.Monitor == monitor && !monitor.IsCanceled)
				{
					StatusTextBlock.Text = message ?? "";
				}
			});
		}

		private void FinishReview(string status)
		{
			_aiReviewJob = null;
			AiStreamingView.StopStreaming();
			AiStreamingView.HideBusy();
			TaskHeader.SetBusy(false);
			if (status == "Stopped" && !string.IsNullOrEmpty(_aiReviewHtml))
			{
				_aiReviewStatusMessage = null;
				RenderAiReviewOutput();
			}
			StatusTextBlock.Text = PreferencesLocalization.Current(status);
		}

		private void StopButton_Click(object sender, RoutedEventArgs e)
		{
			_aiReviewJob?.Monitor.Cancel();
			FinishReview("Stopped");
		}

		private void ShowMarkdownOutput(string markdown, string html, bool preserveStatusMessage = false)
		{
			_aiReviewMarkdown = markdown ?? "";
			_aiReviewHtml = html ?? "";
			if (!preserveStatusMessage)
			{
				_aiReviewStatusMessage = null;
			}
			_fileReviewHtmlCache.Clear();
			RenderAiReviewOutput();
		}

		internal string DisplayedMarkdown => _currentFileOnly
			? ExtractFileReviewMarkdown(_aiReviewMarkdown, SelectedFileReviewPath())
			: _aiReviewMarkdown;

		private void SelectScope(object sender, RoutedEventArgs args)
		{
			if (!ReviewScope.IsEnabled || _currentFileOnly == (sender == CurrentFileButton)) return;
			_currentFileOnly = sender == CurrentFileButton;
			RenderAiReviewOutput();
		}

		private void RenderAiReviewOutput()
		{
			AiStreamingView.HideBusy();
			AiStreamingView.Fallback.Collapse();
			AiStreamingView.WebView.Show();
			ReviewScope.IsEnabled = !TaskHeader.StatusProgressBar.IsVisible;
			CurrentFileButton.IsEnabled = !string.IsNullOrEmpty(SelectedFileReviewPath());
			CopyButton.IsEnabled = ReviewScope.IsEnabled && !string.IsNullOrWhiteSpace(DisplayedMarkdown);
			AllResultsButton.Classes.Set("locate", !_currentFileOnly);
			AllResultsButton.Classes.Set("quiet", _currentFileOnly);
			CurrentFileButton.Classes.Set("locate", _currentFileOnly);
			CurrentFileButton.Classes.Set("quiet", !_currentFileOnly);
			try
			{
				string selectedFile = _currentFileOnly ? SelectedFileReviewPath() : null;
				string body = CreateStatusHtml() + CreateReviewBodyHtml(selectedFile) + CreateSuggestionsHtml(selectedFile);
				const string preview = """
					<script>function previewSuggestion(i){
					  const m='preview-suggestion:'+i;
					  if(window.chrome?.webview) window.chrome.webview.postMessage(m);
					  else if(typeof invokeCSharpAction==='function') invokeCSharpAction(m);
					  else window.external?.invokeCSharpAction?.(m);
					}</script>
					""";
				AiStreamingView.NavigateToHtml(Controls.AiStreamingWebView.BuildHtmlDocument(body + preview));
			}
			catch (Exception ex)
			{
				Log.Error("Failed to navigate WebView to markdown HTML", ex);
			}
		}

		private string CreateStatusHtml()
		{
			if (string.IsNullOrWhiteSpace(_aiReviewStatusMessage))
			{
				return "";
			}
			return "<div class='ai-status'>" + WebUtility.HtmlEncode(_aiReviewStatusMessage) + "</div>";
		}

		private string CreateReviewBodyHtml(string selectedFile)
		{
			if (!(_target is AiCodeReviewTarget.Files) || string.IsNullOrWhiteSpace(selectedFile))
			{
				return _aiReviewHtml ?? "";
			}
			string fileHtml = CreateSelectedFileReviewHtml(selectedFile);
			StringBuilder builder = new StringBuilder();
			builder.Append("<div class='ai-current-file'>")
				.Append(WebUtility.HtmlEncode(PreferencesLocalization.Current("Current file")))
				.Append(": <b>")
				.Append(WebUtility.HtmlEncode(selectedFile))
				.Append("</b></div>");
			if (string.IsNullOrWhiteSpace(fileHtml))
			{
				builder.Append("<p class='ai-empty'>")
					.Append(WebUtility.HtmlEncode(PreferencesLocalization.Current("No separate section for this file. Check all review results for general feedback.")))
					.Append("</p>");
			}
			else
			{
				builder.Append(fileHtml);
			}
			return builder.ToString();
		}

		private string CreateSelectedFileReviewHtml(string selectedFile)
		{
			string markdown = ExtractFileReviewMarkdown(_aiReviewMarkdown, selectedFile);
			if (string.IsNullOrWhiteSpace(markdown))
			{
				return "";
			}
			string cacheKey = NormalizeReviewPath(selectedFile);
			if (_fileReviewHtmlCache.TryGetValue(cacheKey, out string cachedHtml))
			{
				return cachedHtml;
			}
			GitCommandResult<string> htmlResult = ConvertMarkdownToHtml(markdown);
			string html = htmlResult.Succeeded ? htmlResult.Result : "<pre>" + WebUtility.HtmlEncode(markdown) + "</pre>";
			_fileReviewHtmlCache[cacheKey] = html;
			return html;
		}

		private string CreateSuggestionsHtml(string selectedFile)
		{
			if (_suggestions == null || _suggestions.Count == 0)
			{
				return "";
			}
			StringBuilder builder = new StringBuilder();
			builder.Append("<h2>").Append(WebUtility.HtmlEncode(PreferencesLocalization.Current("Applicable suggestions"))).Append("</h2>");
			bool hasSuggestion = false;
			for (int i = 0; i < _suggestions.Count; i++)
			{
				AiReviewSuggestion suggestion = _suggestions[i];
				if (!string.IsNullOrWhiteSpace(selectedFile) && !IsSameReviewFile(suggestion.File, selectedFile))
				{
					continue;
				}
				hasSuggestion = true;
				builder.Append("<div class='ai-suggestion'>");
				builder.Append("<b>").Append(WebUtility.HtmlEncode(suggestion.File));
				if (suggestion.Line > 0)
				{
					builder.Append(":").Append(suggestion.Line);
				}
				builder.Append("</b>");
				if (!string.IsNullOrWhiteSpace(suggestion.Comment))
				{
					builder.Append("<p>").Append(WebUtility.HtmlEncode(suggestion.Comment)).Append("</p>");
				}
				builder.Append("<button onclick='previewSuggestion(").Append(i).Append(")'>").Append(WebUtility.HtmlEncode(PreferencesLocalization.Current("Preview replacement"))).Append("</button>");
				builder.Append("</div>");
			}
			if (!hasSuggestion && !string.IsNullOrWhiteSpace(selectedFile))
			{
				builder.Append("<p class='ai-empty'>")
					.Append(WebUtility.HtmlEncode(PreferencesLocalization.Current("No applicable suggestions for this file.")))
					.Append("</p>");
			}
			return builder.ToString();
		}

		private string SelectedFileReviewPath()
		{
			if (!(_target is AiCodeReviewTarget.Files))
			{
				return null;
			}
			return _selectedFileReviewPath;
		}

		private string ExtractFileReviewMarkdown(string markdown, string selectedFile)
		{
			if (string.IsNullOrWhiteSpace(markdown) || string.IsNullOrWhiteSpace(selectedFile))
			{
				return "";
			}
			string[] lines = NormalizeLineEndings(markdown).Split('\n');
			string selectedPath = NormalizeReviewPath(selectedFile);
			int start = -1;
			int headingLevel = 0;
			for (int i = 0; i < lines.Length; i++)
			{
				if (TryParseMarkdownHeading(lines[i], out int level, out string heading) && HeadingMatchesReviewFile(heading, selectedPath))
				{
					start = i;
					headingLevel = level;
					break;
				}
			}
			if (start >= 0)
			{
				int end = lines.Length;
				for (int i = start + 1; i < lines.Length; i++)
				{
					if (TryParseMarkdownHeading(lines[i], out int level, out _) && level <= headingLevel)
					{
						end = i;
						break;
					}
				}
				return string.Join("\n", lines.Skip(start).Take(end - start)).Trim();
			}
			return ExtractInlineFindingsForFile(lines, selectedFile, selectedPath);
		}

		private string ExtractInlineFindingsForFile(string[] lines, string selectedFile, string selectedPath)
		{
			StringBuilder builder = new StringBuilder();
			for (int i = 0; i < lines.Length; i++)
			{
				if (!NormalizeReviewPath(lines[i]).Contains(selectedPath))
				{
					continue;
				}
				if (builder.Length == 0)
				{
					builder.Append("## ").Append(selectedFile).AppendLine();
					builder.AppendLine();
				}
				builder.AppendLine(lines[i]);
				for (int j = i + 1; j < lines.Length; j++)
				{
					if (string.IsNullOrWhiteSpace(lines[j]) || TryParseMarkdownHeading(lines[j], out _, out _))
					{
						break;
					}
					builder.AppendLine(lines[j]);
				}
			}
			return builder.ToString().Trim();
		}

		private static bool TryParseMarkdownHeading(string line, out int level, out string heading)
		{
			level = 0;
			heading = null;
			if (string.IsNullOrWhiteSpace(line))
			{
				return false;
			}
			Match match = Regex.Match(line, "^(#{1,6})\\s+(.+?)\\s*$");
			if (!match.Success)
			{
				return false;
			}
			level = match.Groups[1].Value.Length;
			heading = match.Groups[2].Value;
			return true;
		}

		private static bool HeadingMatchesReviewFile(string heading, string selectedPath)
		{
			string normalizedHeading = NormalizeReviewPath(heading)
				.Replace("file:", "")
				.Replace("`", "")
				.Trim();
			return normalizedHeading.Contains(selectedPath);
		}

		private static bool HeadingMatchesAnyReviewFile(string heading, ChangedFile[] files)
		{
			return files != null && files.Any((ChangedFile file) => HeadingMatchesReviewFile(heading, NormalizeReviewPath(file.Path)));
		}

		private static bool ContainsReviewFile(ChangedFile[] files, string path)
		{
			return files != null && files.Any((ChangedFile file) => IsSameReviewFile(file.Path, path));
		}

		private static bool IsSameReviewFile(string left, string right)
		{
			return string.Equals(NormalizeReviewPath(left), NormalizeReviewPath(right), StringComparison.OrdinalIgnoreCase);
		}

		private static string NormalizeReviewPath(string path)
		{
			if (path == null)
			{
				return "";
			}
			string result = path.Replace('\\', '/').Trim().Trim('`', '"', '\'');
			while (result.StartsWith("./", StringComparison.Ordinal))
			{
				result = result.Substring(2);
			}
			return result.ToLowerInvariant();
		}

		private static string NormalizeLineEndings(string value)
		{
			return (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
		}

		private void SendAiReviewCompletedNotification(GitModule gitModule, bool success)
		{
			string text = RepositoryName(gitModule);
			// 修复（2026-09-16，"检视完成后用系统通知一下，参考 git mm 运行完成"）：
			// 原先仅在窗口非激活（!IsActive）时通知——用户盯着检视窗口等结果时反而收不到。
			// 改为与 git mm 完成通知一致：完成/失败都无条件发系统通知。
			if (text != null)
			{
				string arg = WebUtility.HtmlEncode("ai-review:" + base.Title);
				string arg2 = PreferencesLocalization.Current(success ? "AI Code Review Completed" : "AI Code Review Failed");
				string text2 = null;
				if (_target is AiCodeReviewTarget.Branch branch)
				{
					text2 = branch.Name;
				}
				else if (_target is AiCodeReviewTarget.ShaRange { Dst: var dst })
				{
					text2 = dst.ToAbbreviatedString();
				}
				else if (_target is AiCodeReviewTarget.Files files)
				{
					text2 = PreferencesLocalization.FormatCurrent("{0} files", files.ChangedFiles.Length);
				}
				string arg3 = WebUtility.HtmlEncode(text + ": " + text2);
				NotificationManager.SendWindowsNotification($"<?xml version=\"1.0\" encoding =\"utf-8\" ?>\n<toast launch=\"{arg}\" >\n<audio silent=\"true\"/>\n<visual>\n    <binding template=\"ToastGeneric\">\n        <text hint-maxLines=\"1\" >{arg2}</text>\n        <text>{arg3}</text>\n    </binding>\n</visual>\n</toast>\n");
			}
		}

		[Null]
		private static string RepositoryName(GitModule gitModule)
		{
			RepositoryManager.Repository? repository = RepositoryManager.Instance.Repositories.FirstItemStruct((RepositoryManager.Repository x) => x.Path == gitModule.Path);
			if (repository.HasValue)
			{
				RepositoryManager.Repository valueOrDefault = repository.GetValueOrDefault();
				return valueOrDefault.Name();
			}
			return null;
		}

	}
}
