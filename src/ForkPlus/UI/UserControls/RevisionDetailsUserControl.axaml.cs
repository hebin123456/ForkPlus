using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Media;
using global::Avalonia.Animation;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class RevisionDetailsUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private enum RevisionDetailsTab
		{
			Commit,
			Changes,
			FileTree
		}

		private static readonly double RevisionDetailsHeaderNormalHeight = 25.0;

		private static readonly double RevisionDetailsHeaderDoubleHeight = 48.0;

		[Null]
		private RevisionDiffTarget _target;

		private bool _isTabIndicatorInitialized;

		private RevisionDetailsTab _activeTab = RevisionDetailsTab.Commit;

		private double _indicatorWidth;

		[Null]
		private Job _loadFullRevisionDetailsJob;

		[Null]
		public FullRevisionDetails FullRevisionDetails { get; private set; }

		[Null]
		public GitModule GitModule => RepositoryUserControl.GitModule;

		public RepositoryUserControl RepositoryUserControl { get; private set; }

		public RevisionDetailsUserControlMode Mode { get; private set; }

		public event EventHandler<RevisionDetails> RevisionDetailsUpdated;

		public RevisionDetailsUserControl()
		{
			InitializeComponent();
			string groupName = "RevisionDetailsTabs_" + GetHashCode();
			CommitRadioButton.GroupName = groupName;
			ChangesRadioButton.GroupName = groupName;
			FileTreeRadioButton.GroupName = groupName;
			RevisionDetailsHeaderUserControl.Height = 0.0;
			SummaryUserControl.RevisionDetailsUserControl = this;
			ChangesUserControl.RevisionDetailsUserControl = this;
			FileTreeUserControl.RevisionDetailsUserControl = this;
			ShowOnlyTab(_activeTab);
			CommitRadioButton.IsChecked = true;
			RevisionDetailsHeaderUserControl.SwapRevisionsButton.Click += delegate
			{
				if (_target is RevisionDiffTarget.Range range)
				{
					ShowRevisionDetails(range.Swap());
				}
			};
			ShowRevisionInSeparateWindowButton.Click += delegate
			{
				if (_target != null)
				{
					string fileToSelect = null;
					if (_activeTab == RevisionDetailsTab.Changes)
					{
						fileToSelect = ChangesUserControl.SelectedFile?.Path;
					}
					RepositoryUserControl.Commands.ShowRevisionInSeparateWindow.Execute(RepositoryUserControl.GitModule, _target, fileToSelect);
				}
			};
			ApplyLocalization();
		}

		public void ApplyLocalization()
		{
			ResolutionLabel.Text = PreferencesLocalization.Current("Merge resolution");
			global::Avalonia.Controls.ToolTip.SetTip(ResolutionButton, ResolutionLabel.Text);
			CommitRadioButton.Content = PreferencesLocalization.Translate("Commit", ForkPlusSettings.Default.UiLanguage);
			ChangesRadioButton.Content = PreferencesLocalization.Translate("Changes", ForkPlusSettings.Default.UiLanguage);
			FileTreeRadioButton.Content = PreferencesLocalization.Translate("File Tree", ForkPlusSettings.Default.UiLanguage);
			global::Avalonia.Controls.ToolTip.SetTip(ShowRevisionInSeparateWindowButton,PreferencesLocalization.Translate("Open in separate window", ForkPlusSettings.Default.UiLanguage));
			SummaryUserControl.ApplyLocalization();
			ChangesUserControl.ApplyLocalization();
		}

		public void Initialize(RepositoryUserControl repositoryUserControl, RevisionDetailsUserControlMode mode)
		{
			RepositoryUserControl = repositoryUserControl;
			Mode = mode;
			RefreshLayout();
		}

		private async void ResolutionClicked(object sender, RoutedEventArgs e)
		{
			if (_target is RevisionDiffTarget.Revision revision && FullRevisionDetails?.RevisionDetails?.Parents?.Length == 2
				&& revision.Sha == FullRevisionDetails.RevisionDetails.Sha && RepositoryUserControl.GitModule is GitModule module
				&& TopLevel.GetTopLevel(this) is Window owner)
				await new HistoryReviewWindow(module.Path, revision.Sha.ToString()).ShowDialog(owner);
		}

		public void ShowRevisionDetails(RevisionDiffTarget target, [Null] string fileToSelect = null, bool selectCommitTab = false)
		{
			bool commitTabWasDisabled = CommitRadioButton.IsEnabled == false || FileTreeRadioButton.IsEnabled == false;
			ResolutionButton.IsVisible = false;
			_target = target;
			if (target is RevisionDiffTarget.Revision)
			{
				CommitRadioButton.Enable();
				FileTreeRadioButton.Enable();
				if ((selectCommitTab || commitTabWasDisabled) && fileToSelect == null)
				{
					SelectTab(RevisionDetailsTab.Commit);
					CommitRadioButton.IsChecked = true;
				}
			}
			if (target is RevisionDiffTarget.MultipleRevisions multipleRevisions)
			{
				string title = "Select two commits to see difference between them";
				string message = $"{multipleRevisions.AllShas.Count} commits selected";
				ContentContainer.ShowFallback(title, message);
			}
			else
			{
				RefreshRevisionDetails(RepositoryUserControl.GitModule, target, fileToSelect);
			}
		}

		public void HighlightSearchMatches([Null] RevisionSearchQuery searchQuery)
		{
			SummaryUserControl.HighlightSearchMatches(searchQuery);
		}

		public void ShowInFileTreeTab(string filePath)
		{
			SelectTab(RevisionDetailsTab.FileTree);
			FileTreeUserControl.ShowRevisionDetails(filePath);
		}

		private void TabRadioButton_Checked(object sender, RoutedEventArgs e)
		{
			if (sender is RadioButton { IsChecked: not true })
			{
				return;
			}
			if (sender == CommitRadioButton)
			{
				SelectTab(RevisionDetailsTab.Commit);
			}
			else if (sender == ChangesRadioButton)
			{
				SelectTab(RevisionDetailsTab.Changes);
			}
			else if (sender == FileTreeRadioButton)
			{
				SelectTab(RevisionDetailsTab.FileTree);
			}
		}

		private void RefreshShowRevisionInSeparateWindowButton()
		{
			if (Mode == RevisionDetailsUserControlMode.DetachedWindow || Mode == RevisionDetailsUserControlMode.AiReview)
			{
				ShowRevisionInSeparateWindowButton.Hide();
			}
			else if (_target is RevisionDiffTarget.Revision || _target is RevisionDiffTarget.Range)
			{
				ShowRevisionInSeparateWindowButton.Show();
			}
			else
			{
				ShowRevisionInSeparateWindowButton.Hide();
			}
		}

		private void RefreshLayout()
		{
			switch (Mode)
			{
			case RevisionDetailsUserControlMode.MainWindow:
				SetHeaderPosition(top: false);
				FileTreeRadioButton.Show();
				break;
			case RevisionDetailsUserControlMode.DetachedWindow:
			case RevisionDetailsUserControlMode.AiReview:
				SetHeaderPosition(top: true);
				FileTreeRadioButton.Show();
				break;
			case RevisionDetailsUserControlMode.InteractiveRebase:
				SetHeaderPosition(top: false);
				FileTreeRadioButton.Hide();
				if (_activeTab == RevisionDetailsTab.FileTree)
				{
					CommitRadioButton.IsChecked = true;
				}
				break;
			}
			RefreshShowRevisionInSeparateWindowButton();
		}

		private void SetHeaderPosition(bool top)
		{
			if (top)
			{
				Grid.SetRow(TabHeaderContainer, 1);
				Grid.SetRow(RevisionDetailsHeaderUserControl, 0);
				RevisionDetailsHeaderUserControl.BorderThickness = new Thickness(0.0);
				RevisionDetailsHeaderUserControl.Margin = new Thickness(0.0, 0.0, 0.0, 4.0);
			}
			else
			{
				Grid.SetRow(TabHeaderContainer, 0);
				Grid.SetRow(RevisionDetailsHeaderUserControl, 1);
				RevisionDetailsHeaderUserControl.BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0);
				RevisionDetailsHeaderUserControl.Margin = new Thickness(0.0);
			}
		}

		private void RefreshRevisionDetails(GitModule gitModule, RevisionDiffTarget target, [Null] string fileToSelect)
		{
			if (RepositoryUserControl.RepositoryData == null)
			{
				return;
			}
			_loadFullRevisionDetailsJob?.Monitor.Cancel();
			Submodule[] submodules = RepositoryUserControl.RepositoryData.Submodules.Items;
			_loadFullRevisionDetailsJob = RepositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("Revision details"), delegate(JobMonitor monitor)
			{
				if (!monitor.IsCanceled)
				{
					GitCommandResult<FullRevisionDetails> fullRevisionDetailsResponse = GetFullRevisionDetails(gitModule, submodules, target, monitor);
					if (!monitor.IsCanceled)
					{
						base.Dispatcher.Post(delegate
						{
							if (!IsCurrentTarget(target))
							{
								return;
							}
							if (!monitor.IsCanceled)
							{
								_loadFullRevisionDetailsJob = null;
								if (!fullRevisionDetailsResponse.Succeeded)
								{
									GitCommandError error = fullRevisionDetailsResponse.Error;
									GitCommandError.UnsafeRepository unsafeRepositoryError = error as GitCommandError.UnsafeRepository;
									if (unsafeRepositoryError != null)
									{
										ContentContainer.ShowFallback("Error", unsafeRepositoryError.FriendlyDescription, isMonospase: true, "Mark repository as safe", delegate
										{
											AddRepositoryToSafeDirectoriesList(RepositoryUserControl, unsafeRepositoryError, target);
										});
									}
									else
									{
										ContentContainer.ShowFallback("Error", error.FriendlyDescription);
									}
								}
								else
								{
									ContentContainer.ShowContent();
									FullRevisionDetails = fullRevisionDetailsResponse.Result;
									ResolutionButton.IsVisible = target is RevisionDiffTarget.Revision && FullRevisionDetails.RevisionDetails?.Parents?.Length == 2;
									_target = target;
									if (target is RevisionDiffTarget.Revision)
									{
										CommitRadioButton.Enable();
										FileTreeRadioButton.Enable();
									}
									else if (target is RevisionDiffTarget.Range || target is RevisionDiffTarget.WorkingDirectory)
									{
										CommitRadioButton.Disable();
										FileTreeRadioButton.Disable();
										SwitchToChangesTab();
									}
									RepositoryData repositoryData = RepositoryUserControl.RepositoryData;
									if (repositoryData != null)
									{
										BugtrackerLinkDefinition[] bugtrackers = repositoryData.Bugtrackers;
										FullRevisionDetails fullRevisionDetails = FullRevisionDetails;
										if (!(fullRevisionDetails is FullRevisionDetailsRange fullRevisionDetailsRange))
										{
											if (!(fullRevisionDetails is FullRevisionDetailsWorkingDirectory))
											{
												if (fullRevisionDetails != null)
												{
													if (_activeTab == RevisionDetailsTab.Changes || _activeTab == RevisionDetailsTab.FileTree)
													{
														ExpandRevisionDetailsHeader(isDoubleHeight: false);
													}
													else if (Mode == RevisionDetailsUserControlMode.DetachedWindow || Mode == RevisionDetailsUserControlMode.AiReview)
													{
														ExpandRevisionDetailsHeader(isDoubleHeight: false, animate: false);
													}
													else
													{
														CollapseRevisionDetailsHeader();
													}
													RevisionDetailsHeaderUserControl.SetRevisions(FullRevisionDetails.RevisionDetails, bugtrackers);
													this.RevisionDetailsUpdated?.Invoke(this, FullRevisionDetails.RevisionDetails);
												}
											}
											else
											{
												ExpandRevisionDetailsHeader(isDoubleHeight: true);
												RevisionDetailsHeaderUserControl.SetRevisions(FullRevisionDetails.RevisionDetails, bugtrackers, null, compareToWorkingDirectory: true);
											}
										}
										else
										{
											ExpandRevisionDetailsHeader(isDoubleHeight: true);
											RevisionDetailsHeaderUserControl.SetRevisions(FullRevisionDetails.RevisionDetails, bugtrackers, fullRevisionDetailsRange.SrcRevisionDetails);
										}
										RefreshShowRevisionInSeparateWindowButton();
										if (fileToSelect != null)
										{
											SwitchToChangesTab();
										}
										UpdateTabContent(_activeTab, fileToSelect);
									}
								}
							}
						});
					}
				}
			}, JobFlags.Hidden);
		}

		private bool IsCurrentTarget(RevisionDiffTarget target)
		{
			if (_target == null || target == null || _target.GetType() != target.GetType() || _target.Sha != target.Sha)
			{
				return false;
			}
			if (_target is RevisionDiffTarget.Range currentRange && target is RevisionDiffTarget.Range range)
			{
				return currentRange.OtherSha == range.OtherSha;
			}
			if (_target is RevisionDiffTarget.MultipleRevisions currentMultiple && target is RevisionDiffTarget.MultipleRevisions multiple)
			{
				return currentMultiple.AllShas.SequenceEqual(multiple.AllShas);
			}
			return true;
		}

		private void UpdateTabContent(RevisionDetailsTab tab, [Null] string fileToSelect)
		{
			RepositoryData repositoryData = RepositoryUserControl.RepositoryData;
			if (repositoryData == null || RepositoryUserControl.GitModule == null || FullRevisionDetails == null)
			{
				return;
			}
			RevisionDiffTarget target = _target;
			if (target == null)
			{
				return;
			}
			BugtrackerLinkDefinition[] bugtrackers = repositoryData.Bugtrackers;
			switch (tab)
			{
			case RevisionDetailsTab.Commit:
				if (Mode == RevisionDetailsUserControlMode.MainWindow || Mode == RevisionDetailsUserControlMode.InteractiveRebase)
				{
					CollapseRevisionDetailsHeader();
				}
				SummaryUserControl.Refresh(target.Sha, bugtrackers, repositoryData.UserColors);
				break;
			case RevisionDetailsTab.Changes:
				ExpandRevisionDetailsHeader(_target is RevisionDiffTarget.Range || _target is RevisionDiffTarget.WorkingDirectory);
				ChangesUserControl.Refresh(_target, fileToSelect);
				break;
			case RevisionDetailsTab.FileTree:
				if (_target is RevisionDiffTarget.Revision revision)
				{
					ExpandRevisionDetailsHeader(isDoubleHeight: false);
					FileTreeUserControl.Refresh(revision.Sha);
				}
				break;
			}
		}

		internal bool IsFileMode => _activeTab != RevisionDetailsTab.Commit;
		internal event EventHandler FileModeChanged;

		// File changes and the tree share a list/browser layout. When embedded in
		// a narrow inspector a side-by-side file panel can hide the entire viewer.
		internal static void ArrangeFileBrowser(Grid grid, Control viewer, GridSplitter divider, double preferredWidth)
		{
			var size = grid.Bounds.Size;
			if (size.Width <= 0 || size.Height <= 0) return;
			bool stacked = size.Width < 580 && size.Height >= 260;
			var files = grid.ColumnDefinitions[0];
			files.MinWidth = stacked ? 0 : Math.Min(220, size.Width * 0.38);
			files.MaxWidth = stacked ? double.PositiveInfinity : Math.Min(850, Math.Max(files.MinWidth, size.Width * 0.34));
			files.Width = stacked ? new GridLength(1, GridUnitType.Star) :
				new GridLength(Math.Clamp(double.IsFinite(preferredWidth) ? preferredWidth : 220, files.MinWidth, files.MaxWidth));
			grid.ColumnDefinitions[1].Width = new GridLength(stacked ? 0 : 1, GridUnitType.Star);
			grid.RowDefinitions[2].Height = stacked ? new GridLength(Math.Clamp(Math.Round(size.Height * 0.30), 68, 220)) :
				new GridLength(1, GridUnitType.Star);
			grid.RowDefinitions[3].Height = new GridLength(stacked ? 1 : 0, GridUnitType.Star);
			Grid.SetRow(viewer, stacked ? 3 : 0);
			Grid.SetColumn(viewer, stacked ? 0 : 1);
			Grid.SetRowSpan(viewer, stacked ? 1 : 3);
			divider.IsVisible = !stacked;
		}

		private void SelectTab(RevisionDetailsTab nextTab)
		{
			if (_activeTab == nextTab)
			{
				ShowOnlyTab(nextTab);
				if (_target != null)
				{
					UpdateTabContent(nextTab, null);
				}
				return;
			}
			ShowOnlyTab(nextTab);
			AnimateTabButtons(nextTab);
			bool wasFileMode = IsFileMode;
			_activeTab = nextTab;
			if (wasFileMode != IsFileMode) FileModeChanged?.Invoke(this, EventArgs.Empty);
			if (_target != null)
			{
				UpdateTabContent(nextTab, null);
			}
		}

		private void ShowOnlyTab(RevisionDetailsTab tab)
		{
			SummaryUserControl.IsVisible = ((tab == RevisionDetailsTab.Commit) ? true : false);
			ChangesUserControl.IsVisible = ((tab == RevisionDetailsTab.Changes) ? true : false);
			FileTreeUserControl.IsVisible = ((tab == RevisionDetailsTab.FileTree) ? true : false);
		}

		private static GitCommandResult<FullRevisionDetails> GetFullRevisionDetails(GitModule gitModule, Submodule[] submodules, RevisionDiffTarget target, JobMonitor monitor)
		{
			if (monitor.IsCanceled)
			{
				return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Cancelled());
			}
			if (!(target is RevisionDiffTarget.Revision))
			{
				if (!(target is RevisionDiffTarget.Range range))
				{
					if (target is RevisionDiffTarget.WorkingDirectory)
					{
						GitCommandResult<RevisionDetails> gitCommandResult = new GetRevisionDetailsGitCommand().Execute(gitModule, target.Sha, monitor);
						if (monitor.IsCanceled)
						{
							return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Cancelled());
						}
						if (!gitCommandResult.Succeeded)
						{
							return GitCommandResult<FullRevisionDetails>.Failure(gitCommandResult.Error);
						}
						GitCommandResult<ChangedFile[]> gitCommandResult2 = new GetRevisionChangedFilesGitCommand().Execute(gitModule, target, submodules);
						if (monitor.IsCanceled)
						{
							return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Cancelled());
						}
						if (!gitCommandResult2.Succeeded)
						{
							return GitCommandResult<FullRevisionDetails>.Failure(gitCommandResult2.Error);
						}
						return GitCommandResult<FullRevisionDetails>.Success(new FullRevisionDetailsWorkingDirectory(gitCommandResult.Result, gitCommandResult2.Result));
					}
					return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Bug("Unknown RevisionDiffTarget type"));
				}
				GitCommandResult<RevisionDetails> gitCommandResult3 = new GetRevisionDetailsGitCommand().Execute(gitModule, target.Sha, monitor);
				if (monitor.IsCanceled)
				{
					return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Cancelled());
				}
				if (!gitCommandResult3.Succeeded)
				{
					return GitCommandResult<FullRevisionDetails>.Failure(gitCommandResult3.Error);
				}
				GitCommandResult<RevisionDetails> gitCommandResult4 = new GetRevisionDetailsGitCommand().Execute(gitModule, range.OtherSha, monitor);
				if (monitor.IsCanceled)
				{
					return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Cancelled());
				}
				if (!gitCommandResult4.Succeeded)
				{
					return GitCommandResult<FullRevisionDetails>.Failure(gitCommandResult4.Error);
				}
				GitCommandResult<ChangedFile[]> gitCommandResult5 = new GetRevisionChangedFilesGitCommand().Execute(gitModule, target, submodules);
				if (monitor.IsCanceled)
				{
					return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Cancelled());
				}
				if (!gitCommandResult5.Succeeded)
				{
					return GitCommandResult<FullRevisionDetails>.Failure(gitCommandResult5.Error);
				}
				return GitCommandResult<FullRevisionDetails>.Success(new FullRevisionDetailsRange(gitCommandResult4.Result, gitCommandResult3.Result, gitCommandResult5.Result));
			}
			GitCommandResult<FullRevisionDetails> gitCommandResult6 = new GetFullRevisionDetailsGitCommand().Execute(gitModule, target.Sha, submodules, monitor);
			if (monitor.IsCanceled)
			{
				return GitCommandResult<FullRevisionDetails>.Failure(new GitCommandError.Cancelled());
			}
			if (!gitCommandResult6.Succeeded)
			{
				return GitCommandResult<FullRevisionDetails>.Failure(gitCommandResult6.Error);
			}
			return GitCommandResult<FullRevisionDetails>.Success(gitCommandResult6.Result);
		}

		private void SwitchToChangesTab()
		{
			if (ChangesRadioButton.IsChecked != true)
			{
				ChangesRadioButton.IsChecked = true;
			}
		}

		private void CollapseRevisionDetailsHeader()
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(RevisionDetailsHeaderUserControl.Bounds.Height, 0.0, TimeSpan.FromSeconds(0.18));
			doubleAnimation.EasingFunction = new QuadraticEase
			{
				EasingMode = EasingMode.EaseOut
			};
			global::ForkPlus.UI.WpfCompat.WpfAnimation.BeginAnimation(RevisionDetailsHeaderUserControl,global::Avalonia.Controls.Control.HeightProperty,doubleAnimation);
			RevisionDetailsHeaderUserControl.SwapRevisionsButton.Hide();
		}

		private void ExpandRevisionDetailsHeader(bool isDoubleHeight, bool animate = true)
		{
			double num = (isDoubleHeight ? RevisionDetailsHeaderDoubleHeight : RevisionDetailsHeaderNormalHeight);
			if (animate)
			{
				DoubleAnimation doubleAnimation = new DoubleAnimation(RevisionDetailsHeaderUserControl.Bounds.Height, num, TimeSpan.FromSeconds(0.18));
				doubleAnimation.EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseOut
				};
				global::ForkPlus.UI.WpfCompat.WpfAnimation.BeginAnimation(RevisionDetailsHeaderUserControl,global::Avalonia.Controls.Control.HeightProperty,doubleAnimation);
			}
			else
			{
				RevisionDetailsHeaderUserControl.Height = num;
			}
			if (isDoubleHeight && Mode != RevisionDetailsUserControlMode.AiReview)
			{
				RevisionDetailsHeaderUserControl.SwapRevisionsButton.Show();
			}
			else
			{
				RevisionDetailsHeaderUserControl.SwapRevisionsButton.Hide();
			}
		}

		private void AnimateTabButtons(RevisionDetailsTab nextTab)
		{
			TranslateTransform translateTransform = new TranslateTransform();
			IndicatorBorder.RenderTransform = translateTransform;
			double tabXCoordinate = GetTabXCoordinate(_activeTab);
			double tabXCoordinate2 = GetTabXCoordinate(nextTab);
			DoubleAnimation animation = new DoubleAnimation(tabXCoordinate, tabXCoordinate2, TimeSpan.FromSeconds(0.2))
			{
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			global::ForkPlus.UI.WpfCompat.WpfAnimation.BeginAnimation(translateTransform,TranslateTransform.XProperty,animation);
			double tabWidth = GetTabWidth(nextTab);
			DoubleAnimation animation2 = new DoubleAnimation(_indicatorWidth, tabWidth, TimeSpan.FromSeconds(0.2))
			{
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			if (_isTabIndicatorInitialized)
			{
				global::ForkPlus.UI.WpfCompat.WpfAnimation.BeginAnimation(IndicatorBorder,global::Avalonia.Controls.Control.WidthProperty,animation2);
			}
			_indicatorWidth = tabWidth;
		}

		private double GetTabXCoordinate(RevisionDetailsTab tab)
		{
			switch (tab)
			{
			case RevisionDetailsTab.Commit:
				return 0.0;
			case RevisionDetailsTab.Changes:
				return CommitRadioButton.Bounds.Width;
			case RevisionDetailsTab.FileTree:
				return CommitRadioButton.Bounds.Width + ChangesRadioButton.Bounds.Width;
			default:
				return 0.0;
			}
		}

		private double GetTabWidth(RevisionDetailsTab tab)
		{
			switch (tab)
			{
			case RevisionDetailsTab.Commit:
				return CommitRadioButton.Bounds.Width;
			case RevisionDetailsTab.Changes:
				return ChangesRadioButton.Bounds.Width;
			case RevisionDetailsTab.FileTree:
				return FileTreeRadioButton.Bounds.Width;
			default:
				return 0.0;
			}
		}

		private void TabControl_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (!_isTabIndicatorInitialized)
			{
				InitializeTabIndicator();
			}
			else
			{
				SyncTabIndicator();
			}
		}

		private void InitializeTabIndicator()
		{
			SyncTabIndicator();
			_isTabIndicatorInitialized = true;
		}

		private void SyncTabIndicator()
		{
			global::ForkPlus.UI.WpfCompat.WpfAnimation.BeginAnimation(IndicatorBorder,global::Avalonia.Controls.Control.WidthProperty,null);
			TranslateTransform translateTransform = IndicatorBorder.RenderTransform as TranslateTransform;
			if (translateTransform == null)
			{
				translateTransform = new TranslateTransform();
				IndicatorBorder.RenderTransform = translateTransform;
			}
			translateTransform.X = GetTabXCoordinate(_activeTab);
			IndicatorBorder.Width = GetTabWidth(_activeTab);
			_indicatorWidth = IndicatorBorder.Width;
		}

		private void AddRepositoryToSafeDirectoriesList(RepositoryUserControl repositoryUserControl, GitCommandError.UnsafeRepository unsafeRepositoryError, RevisionDiffTarget target)
		{
			GitCommandResult gitCommandResult = new AddRepositoryToSafeDirectoriesListGitCommand().Execute(unsafeRepositoryError.ProposedRepositoryPath);
			if (!gitCommandResult.Succeeded)
			{
				new ErrorWindow(null, gitCommandResult.Error).ShowDialog();
			}
			repositoryUserControl.InvalidateAndRefresh(SubDomain.All);
			ShowRevisionDetails(target);
		}

	}
}
