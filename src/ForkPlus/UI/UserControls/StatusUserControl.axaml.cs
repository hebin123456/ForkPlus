using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Markup;
using Avalonia.Media;
using global::Avalonia.Animation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;

namespace ForkPlus.UI.UserControls
{
	public partial class StatusUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private static readonly TimeSpan AnimationDuration = TimeSpan.FromSeconds(0.4);

		private static readonly char[] DirtyWorkingDirectoryMark = new char[1] { '*' };

		private static readonly string BranchFilterOnIconName = "BranchFilterOnIcon";

		private static readonly string BranchFilterOffIconName = "BranchFilterOffIcon";

		private readonly DispatcherTimer _refreshTimer = new DispatcherTimer();

		private int _displayedChanges = -1;

		private bool _hovered;

		private bool _isJobManagerPopopOpen;

		private Window _activityManagerOwnerWindow;

		private EventHandler _activityManagerOwnerDeactivatedHandler;

		private EventHandler<PointerPressedEventArgs> _activityManagerOwnerPointerPressedHandler;

		// Migration note：Avalonia NameGenerator 只为 StyledElement 生成 x:Name 字段，
		// TranslateTransform 非 StyledElement，手动声明并从 TitleContainer.RenderTransform 取值。
		internal global::Avalonia.Media.TranslateTransform TitleContainerTranslateTransform;

		[Null]
		private RepositoryUserControl _oldRepositoryUserControl;

		public StatusUserControl()
		{
			InitializeComponent();
			Preferences.PreferencesLocalization.PreserveText(WorkingStatusText, TitleTextBlock, SecondaryTitleTextBlock, DescriptionTextBlock);
			TitleContainerTranslateTransform = (global::Avalonia.Media.TranslateTransform)TitleContainer.RenderTransform;
			ApplyLocalization();
			// Keep the text still when the filter appears on hover or Git MM adds a
			// history button. In a very narrow slot give unused space back to the text.
			SizeChanged += (_, e) => StatusLayout.ColumnDefinitions[2].SharedSizeGroup =
				e.NewSize.Width >= 240 ? "StatusActions" : null;
			_refreshTimer.Interval = TimeSpan.FromMilliseconds(200.0);
			_refreshTimer.Tick += _refreshTimer_Tick;
			AttachedToVisualTree += (_, _) => { Refresh(); _refreshTimer.Start(); };
			DetachedFromVisualTree += (_, _) =>
			{
				_refreshTimer.Stop();
				if (ActivityManagerPopup.IsOpen) CloseActivityManagerPopup();
			};
			ActivityManagerPopup.Opened += delegate
			{
				/* Migration note: PopupAnimation 已删除 */;
				CenterActivityManagerPopup();
				AttachActivityManagerPopupAutoDismiss();
				ActivityManagerUserControl.Start();
				_isJobManagerPopopOpen = true;
			};
			ActivityManagerPopup.Closed += delegate
			{
				/* Migration note: PopupAnimation 已删除 */;
				DetachActivityManagerPopupAutoDismiss();
				ActivityManagerUserControl.Stop();
				_isJobManagerPopopOpen = false;
			};
			base.PointerEntered += delegate
			{
				_hovered = true;
			};
			base.PointerExited += delegate
			{
				_hovered = false;
			};
		}

		private void CenterActivityManagerPopup()
		{
			if (TopLevel.GetTopLevel(this) is not { } owner) return;
			var button = ShowActivityManagerToggleButton;
			var anchor = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height), owner);
			if (!anchor.HasValue) return;
			ActivityManagerUserControl.Width = Math.Clamp(owner.ClientSize.Width - 16, 1, 1044);
			ActivityManagerUserControl.Height = Math.Clamp(owner.ClientSize.Height - anchor.Value.Y - 12, 1, 455);
			ActivityManagerPopup.HorizontalOffset = owner.ClientSize.Width / 2 - anchor.Value.X;
			ActivityManagerPopup.VerticalOffset = 3;
		}

		private void OnOwnerResized(object sender, SizeChangedEventArgs e)
		{
			Dispatcher.UIThread.Post(() =>
			{
				if (ActivityManagerPopup.IsOpen) CenterActivityManagerPopup();
			}, DispatcherPriority.Loaded);
		}

		private void OnOwnerKeyDown(object sender, KeyEventArgs e)
		{
			if (e.Key != Key.Escape || !ActivityManagerPopup.IsOpen) return;
			CloseActivityManagerPopup();
			e.Handled = true;
		}

		private void AttachActivityManagerPopupAutoDismiss()
		{
			DetachActivityManagerPopupAutoDismiss();
			_activityManagerOwnerWindow = TopLevel.GetTopLevel(this) as Window;
			if (_activityManagerOwnerWindow == null)
			{
				return;
			}

			_activityManagerOwnerDeactivatedHandler = (_, _) => CloseActivityManagerPopup();
			_activityManagerOwnerPointerPressedHandler = (_, e) =>
			{
				if (!ActivityManagerPopup.IsOpen)
				{
					return;
				}

				if (IsVisualInScope(e.Source as Visual, ShowActivityManagerToggleButton) ||
					IsVisualInScope(e.Source as Visual, ActivityManagerUserControl))
				{
					return;
				}

				CloseActivityManagerPopup();
			};

			_activityManagerOwnerWindow.Deactivated += _activityManagerOwnerDeactivatedHandler;
			_activityManagerOwnerWindow.SizeChanged += OnOwnerResized;
			_activityManagerOwnerWindow.AddHandler(InputElement.KeyDownEvent, OnOwnerKeyDown, RoutingStrategies.Tunnel);
			ActivityManagerUserControl.AddHandler(InputElement.KeyDownEvent, OnOwnerKeyDown, RoutingStrategies.Tunnel);
			_activityManagerOwnerWindow.AddHandler(InputElement.PointerPressedEvent, _activityManagerOwnerPointerPressedHandler, RoutingStrategies.Tunnel);
		}

		private void DetachActivityManagerPopupAutoDismiss()
		{
			if (_activityManagerOwnerWindow != null && _activityManagerOwnerDeactivatedHandler != null)
			{
				_activityManagerOwnerWindow.Deactivated -= _activityManagerOwnerDeactivatedHandler;
				_activityManagerOwnerWindow.SizeChanged -= OnOwnerResized;
				_activityManagerOwnerWindow.RemoveHandler(InputElement.KeyDownEvent, OnOwnerKeyDown);
				ActivityManagerUserControl.RemoveHandler(InputElement.KeyDownEvent, OnOwnerKeyDown);
			}
			if (_activityManagerOwnerWindow != null && _activityManagerOwnerPointerPressedHandler != null)
			{
				_activityManagerOwnerWindow.RemoveHandler(InputElement.PointerPressedEvent, _activityManagerOwnerPointerPressedHandler);
			}
			_activityManagerOwnerWindow = null;
			_activityManagerOwnerDeactivatedHandler = null;
			_activityManagerOwnerPointerPressedHandler = null;
		}

		private void CloseActivityManagerPopup()
		{
			ShowActivityManagerToggleButton.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
			ActivityManagerPopup.Close();
		}

		private static bool IsVisualInScope(Visual visual, Visual scope)
		{
			if (visual == null || scope == null)
			{
				return false;
			}

			for (Visual current = visual; current != null; current = current.GetVisualParent())
			{
				if (ReferenceEquals(current, scope))
				{
					return true;
				}
			}
			return false;
		}

		private void _refreshTimer_Tick(object sender, EventArgs e)
		{
			Refresh();
		}

		private void Refresh()
	{
		GitMmUserControl activeGitMmUserControl = MainWindow.Instance?.TabManager.ActiveGitMmUserControl;
		RepositoryUserControl activeRepositoryUserControl = MainWindow.ActiveRepositoryUserControl;

		// v3.11.0：git mm 激活时显示 History 按钮
		bool isGitMmActive = activeGitMmUserControl != null;
		GitMmHistoryButton.IsVisible = isGitMmActive;
		var status = activeRepositoryUserControl?.RepositoryStatus;
		bool showStatus = !isGitMmActive && status?.RepositoryState is RepositoryState.OK
			&& activeRepositoryUserControl.RepositoryData != null && activeRepositoryUserControl.JobQueue.IsIdle;
		UpdateWorkingStatus(showStatus ? status.FilesCount : -1);
		// 2026-09-10：git mm 命令输出已收编到活动管理器"git-mm"标签页，git mm 窗口不再有命令输出覆盖层，
		// 原 Output 切换按钮已无作用，隐藏。
		GitMmOutputButton.IsVisible = false;

		// v3.11.0：git mm 命令执行中——优先显示 busy 状态
		if (isGitMmActive && activeGitMmUserControl.IsGitMmBusy)
		{
			string gitMmTitle = activeRepositoryUserControl?.RepositoryTitle
				?? activeGitMmUserControl.SelectedSubrepoTitle
				?? activeGitMmUserControl.WorkspaceTitle;
			TitleTextBlock.Text = !string.IsNullOrWhiteSpace(gitMmTitle) ? gitMmTitle : activeGitMmUserControl.WorkspaceTitle;
			SecondaryTitleTextBlock.Text = "";
			DescriptionTextBlock.Text = activeGitMmUserControl.GitMmStatusText;
			DescriptionIcon.Hide();
			FilterButton.Collapse();
			BusyIndicator.Show();
			CancelButton.Show();
			StatusProgressBar.IsIndeterminate = true;
			StatusProgressBar.IsVisible = true;
			_oldRepositoryUserControl = null;
			return;
		}
		// 退出 git mm busy 后恢复正常进度条模式
		StatusProgressBar.IsIndeterminate = false;

		if (activeRepositoryUserControl == null)
		{
			if (activeGitMmUserControl != null)
			{
				string gitMmTitle = activeGitMmUserControl.ActiveRepositoryUserControl?.RepositoryTitle;
				TitleTextBlock.Text = !string.IsNullOrWhiteSpace(gitMmTitle) ? gitMmTitle : (activeGitMmUserControl.SelectedSubrepoTitle ?? activeGitMmUserControl.WorkspaceTitle);
				SecondaryTitleTextBlock.Text = "";
				DescriptionTextBlock.Text = GitMmDescription(activeGitMmUserControl, activeGitMmUserControl.ActiveRepositoryUserControl?.GitModule?.Path ?? activeGitMmUserControl.WorkspacePath ?? "");
				CancelButton.Collapse();
				DescriptionIcon.Hide();
				BusyIndicator.Hide();
				StatusProgressBar.Hide();
				FilterButton.Collapse();
				_oldRepositoryUserControl = null;
				return;
			}
			TitleTextBlock.Text = Translate("Welcome to ForkPlus!");
			DescriptionTextBlock.Text = Translate("Open a repository to start");
			CancelButton.Collapse();
			DescriptionIcon.Hide();
			BusyIndicator.Hide();
			StatusProgressBar.Hide();
			FilterButton.Collapse();
			_oldRepositoryUserControl = null;
			return;
		}
			BusyIndicator.Hide(activeRepositoryUserControl.JobQueue.IsIdle);
			SecondaryBusyIndicator.Hide(activeRepositoryUserControl.JobQueue.IsIdle);
			Job primaryJob = activeRepositoryUserControl.JobQueue.PrimaryJob;
			if (primaryJob != null)
			{
				UpdateTitle(activeRepositoryUserControl, primaryJob.Name);
				if (primaryJob.Monitor.IsCanceled)
				{
					CancelButton.Collapse();
					DescriptionTextBlock.Text = ((primaryJob.Status == JobStatus.Finished) ? Translate("Canceled") : Translate("Canceling..."));
				}
				else
				{
					CancelButton.IsVisible = ((primaryJob.Status == JobStatus.Finished) ? false : true);
					DescriptionTextBlock.Text = Translate(primaryJob.Monitor.ProgressMessage ?? "");
				}
				double? progress = primaryJob.Monitor.Progress;
				if (progress.HasValue)
				{
					double valueOrDefault = progress.GetValueOrDefault();
					StatusProgressBar.ShowWithProgress(5.0 + valueOrDefault * 0.95);
				}
				else
				{
					StatusProgressBar.Hide();
				}
				DescriptionIcon.Hide();
				FilterButton.Collapse();
				_oldRepositoryUserControl = activeRepositoryUserControl;
				return;
			}
			CancelButton.Collapse();
			StatusProgressBar.Hide();
			string repositoryTitle = activeRepositoryUserControl.RepositoryTitle;
			if (!showStatus)
				UpdateTitle(activeRepositoryUserControl, !string.IsNullOrWhiteSpace(repositoryTitle) ? repositoryTitle : activeGitMmUserControl?.SelectedSubrepoTitle);
			RepositoryData repositoryData = activeRepositoryUserControl.RepositoryData;
			if (repositoryData == null)
			{
				DescriptionTextBlock.Text = Translate("loading...");
				DescriptionIcon.Hide();
				FilterButton.Collapse();
				return;
			}
			LocalBranch activeBranch = repositoryData.References.ActiveBranch;
			if (activeBranch == null)
			{
				DescriptionTextBlock.Text = Translate("detached HEAD");
				DescriptionIcon.Hide();
				FilterButton.Collapse();
				return;
			}
			DescriptionIcon.Show();
			DescriptionTextBlock.Text = activeGitMmUserControl != null ? GitMmDescription(activeGitMmUserControl, activeBranch.Name) : activeBranch.Name;
			if (repositoryData.References.FilterReferences.Length != 0)
			{
				FilterButton.Show();
				global::Avalonia.Controls.ToolTip.SetTip(FilterButton,Translate("Clear Branch Filter"));
				FilterButtonImage.SetResourceReference(Image.SourceProperty, BranchFilterOnIconName);
			}
			else if (_hovered && repositoryData.References.ActiveBranch != null)
			{
				FilterButton.Show();
				global::Avalonia.Controls.ToolTip.SetTip(FilterButton,Translate("Filter by Active Branch"));
				FilterButtonImage.SetResourceReference(Image.SourceProperty, BranchFilterOffIconName);
			}
			else
			{
				FilterButton.Collapse();
			}
			_oldRepositoryUserControl = activeRepositoryUserControl;
		}

		// This control refreshes five times a second. Reformat only on a count or locale change.
		internal void UpdateWorkingStatus(int count)
		{
			bool idle = count >= 0;
			if (idle != WorkingStatus.IsVisible)
			{
				WorkingStatus.IsVisible = idle;
				JobTitle.IsVisible = !idle;
				Grid.SetRow(DetailDock, idle ? 0 : 1);
				Grid.SetRowSpan(DetailDock, idle ? 3 : 1);
				DetailContent.Margin = idle ? new Thickness(6, 0, 6, 0) : default;
			}
			DetailContent.IsVisible = !idle || Bounds.Width >= 250;
			// Reserve the change indicator and, when shown, a readable branch label.
			WorkingStatusText.MaxWidth = Math.Clamp(DetailDock.Bounds.Width - (DetailContent.IsVisible ? 104 : 34), 50, 160);
			if (_displayedChanges == count) return;
			_displayedChanges = count;
			if (!idle) return;
			ModifiedMark.IsVisible = count > 0;
			CleanMark.IsVisible = count == 0;
			WorkingStatusText.Text = count switch
			{
				0 => Translate("Working tree clean"),
				1 => Translate("1 changed file"),
				_ => PreferencesLocalization.FormatCurrent("{0} changed files", count.ToString())
			};
			ToolTip.SetTip(WorkingStatus, WorkingStatusText.Text + " · " + Translate("Activity Manager"));
		}

		private static string GitMmDescription(GitMmUserControl gitMmUserControl, string baseDescription)
		{
			string summary = gitMmUserControl?.StagedDiffSummary;
			if (string.IsNullOrWhiteSpace(summary))
			{
				return baseDescription ?? "";
			}
			return string.IsNullOrWhiteSpace(baseDescription) ? summary : summary + "  " + baseDescription;
		}

		public void ApplyLocalization()
	{
		var count = _displayedChanges;
		_displayedChanges = -1;
		UpdateWorkingStatus(count);
		ToolTip.SetTip(CancelButton, Translate("Cancel"));
		ToolTip.SetTip(DescriptionIcon, Translate("Activity Manager"));
		global::Avalonia.Controls.ToolTip.SetTip(ShowActivityManagerToggleButton,PreferencesLocalization.Translate("Activity Manager", ForkPlusSettings.Default.UiLanguage));
		global::Avalonia.Controls.ToolTip.SetTip(GitMmHistoryButton,PreferencesLocalization.Translate("Command History", ForkPlusSettings.Default.UiLanguage));
		global::Avalonia.Controls.ToolTip.SetTip(GitMmOutputButton,PreferencesLocalization.Translate("Command Output", ForkPlusSettings.Default.UiLanguage));
		global::Avalonia.Automation.AutomationProperties.SetName(ShowActivityManagerToggleButton, Translate("Activity Manager"));
		global::Avalonia.Automation.AutomationProperties.SetName(GitMmHistoryButton, Translate("Command History"));
		global::Avalonia.Automation.AutomationProperties.SetName(CancelButton, Translate("Cancel"));
		ActivityManagerUserControl.ApplyLocalization();
	}

		private void UpdateTitle(RepositoryUserControl repositoryUserControl, string newValue)
	{
		newValue = newValue ?? "";
		// v3.4.1：Job.Name 可能是调用方硬编码的英文（如 "Stage"/"Reset File"/"Delete 'X'"），
		// 这里统一走 Translate 二次翻译，配合 PreferencesLocalization 的字典/模式匹配救回大部分情况。
		newValue = Translate(newValue);
		string currentTitle = TitleTextBlock.Text ?? "";
			string currentSecondaryTitle = SecondaryTitleTextBlock.Text ?? "";
			if (!(currentTitle == newValue) && !(currentSecondaryTitle == newValue))
			{
				if (_oldRepositoryUserControl != repositoryUserControl || currentTitle.TrimEnd(DirtyWorkingDirectoryMark) == newValue.TrimEnd(DirtyWorkingDirectoryMark))
				{
					TitleTextBlock.Text = newValue;
					SecondaryTitleTextBlock.Text = "";
				}
				else if (newValue == repositoryUserControl.RepositoryTitle)
				{
					Grid.SetRow(SecondaryTitleGrid, 0);
					Grid.SetRow(TitleGrid, 1);
					TitleTextBlock.Text = newValue;
					RunAnimation(TitleContainerTranslateTransform, 8.0, -8.0, AnimationDuration, newValue, 1, 0);
				}
				else
				{
					Grid.SetRow(SecondaryTitleGrid, 0);
					Grid.SetRow(TitleGrid, 1);
					SecondaryTitleTextBlock.Text = newValue;
					RunAnimation(TitleContainerTranslateTransform, -8.0, 8.0, AnimationDuration, newValue, 0, 1);
				}
			}
		}

		private void CancelButton_Click(object sender, RoutedEventArgs e)
	{
		// v3.11.0：git mm 命令执行中时优先取消 git mm job
		GitMmUserControl gitMm = MainWindow.Instance?.TabManager.ActiveGitMmUserControl;
		if (gitMm != null && gitMm.IsGitMmBusy)
		{
			gitMm.CancelGitMmActiveJob();
			return;
		}
		MainWindow.ActiveRepositoryUserControl?.JobQueue.PrimaryJob?.Monitor.Cancel();
	}

	private void FilterButton_Click(object sender, RoutedEventArgs e)
	{
		RepositoryUserControl activeRepositoryUserControl = MainWindow.ActiveRepositoryUserControl;
		if (activeRepositoryUserControl != null)
		{
			RepositoryUserControl.Commands.UpdateReferenceFilter.ToggleActiveBranchFilter(activeRepositoryUserControl);
		}
	}

	/// <summary>v3.11.0：git mm History 按钮——弹出命令历史菜单。</summary>
	private void GitMmHistoryButton_Click(object sender, RoutedEventArgs e)
	{
		GitMmUserControl gitMm = MainWindow.Instance?.TabManager.ActiveGitMmUserControl;
		if (gitMm != null)
		{
			gitMm.ShowGitMmCommandHistory(GitMmHistoryButton);
		}
	}

	/// <summary>v3.11.0：git mm Output 按钮——切换命令输出覆盖层。</summary>
	private void GitMmOutputButton_Click(object sender, RoutedEventArgs e)
	{
		GitMmUserControl gitMm = MainWindow.Instance?.TabManager.ActiveGitMmUserControl;
		if (gitMm != null)
		{
			gitMm.ToggleOutputOverlay();
		}
	}

		private void DescriptionTextBlock_MouseUp(object sender, global::Avalonia.Input.PointerPressedEventArgs e)
		{
			ShowJobManager();
		}

		private void TitleTextBlock_MouseUp(object sender, global::Avalonia.Input.PointerPressedEventArgs e)
		{
			ShowJobManager();
		}

		private void ShowJobManager()
	{
		// v3.11.0：git mm 激活时也允许打开活动管理器
		if (!_isJobManagerPopopOpen && (MainWindow.ActiveRepositoryUserControl != null
			|| MainWindow.Instance?.TabManager.ActiveGitMmUserControl != null))
		{
			ShowActivityManagerToggleButton.IsChecked = !ShowActivityManagerToggleButton.IsChecked;
		}
	}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		public bool RunAnimation(TranslateTransform transform, double from, double to, TimeSpan duration, string newValue, int titleRow, int secondaryTitleRow)
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(from, to, duration);
			doubleAnimation.EasingFunction = new QuadraticEase
			{
				EasingMode = EasingMode.EaseOut
			};
			doubleAnimation.Completed += delegate
			{
				SecondaryTitleTextBlock.Text = newValue;
				TitleTextBlock.Text = newValue;
				Grid.SetRow(TitleGrid, titleRow);
				Grid.SetRow(SecondaryTitleGrid, secondaryTitleRow);
			};
			global::ForkPlus.UI.WpfCompat.WpfAnimation.BeginAnimation(transform,TranslateTransform.YProperty,doubleAnimation);
			return true;
		}

	}
}
