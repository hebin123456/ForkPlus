using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class RepositoryContentUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private bool _isLoaded;

		private DecoratedRevision[] _selectedRevisions;

		private bool _handleRevisionListViewSelectioChangedEvent = true;

		private RepositoryUserControl _repositoryUserControl { get; set; }

		public RepositoryContentUserControl()
		{
			InitializeComponent();
			base.Loaded += delegate
			{
				if (!_isLoaded)
				{
					_isLoaded = true;
					UpdateRevisionListOrientation(ForkPlusSettings.Default.RevisionListOrientation);
					CommitUserControl.UpdateCommitMode();
				}
			};
		}

		public void Initialize(RepositoryUserControl repositoryUserControl, SearchTabItem sidebarSearchTabItem)
		{
			_repositoryUserControl = repositoryUserControl;
			RevisionListStatusBarUserControl.RepositoryUserControl = _repositoryUserControl;
			RevisionDetails.Initialize(_repositoryUserControl, RevisionDetailsUserControlMode.MainWindow);
			CommitUserControl.Initialize(_repositoryUserControl);
			RevisionListViewUserControl.Initialize(_repositoryUserControl, sidebarSearchTabItem);
			RevisionListViewUserControl.SearchQueryChanged += RevisionListViewUserControl_SearchRequestChanged;
			RevisionListViewUserControl.SelectionChanged += RevisionListViewUserControl_SelectionChanged;
			RevisionListViewUserControl.RevisionDoubleClick += RevisionListViewUserControl_RevisionDoubleClick;
			RevisionListViewUserControl.BranchDoubleClick += RevisionListViewUserControl_BranchDoubleClick;
			WeakEventManager<NotificationCenter, EventArgs<RevisionListOrientation>>.AddHandler(NotificationCenter.Current, "RevisionListOrientatioChanged", RevisionListOrientationChanged);
			WeakEventManager<NotificationCenter, EventArgs<bool>>.AddHandler(NotificationCenter.Current, "CompactBranchLabelsChanged", CompactBranchLabelsChanged);
			RevisionView.RowDefinitions[1].MinHeight = 110;
			RevisionView.RowDefinitions[3].MinHeight = 110;
			RevisionDetails.FileModeChanged += (_, _) => UpdateRevisionListOrientation(ForkPlusSettings.Default.RevisionListOrientation);
			RevisionView.SizeChanged += (_, _) => UpdateRevisionListOrientation(ForkPlusSettings.Default.RevisionListOrientation);
			VerticalGridSplitter.DoubleTapped += (_, _) =>
			{
				if (ForkPlusSettings.Default.RevisionListOrientation != RevisionListOrientation.Automatic) return;
				ForkPlusSettings.Default.InspectorWidth = 0;
				UpdateRevisionListOrientation(RevisionListOrientation.Automatic);
				ForkPlusSettings.Default.Save();
			};
			VerticalGridSplitter.DragCompleted += delegate
			{
				SaveRevisionListViewColumnWidth();
			};
			UpdateRevisionListOrientation(ForkPlusSettings.Default.RevisionListOrientation);
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			CommitUserControl.ApplyLocalization();
			RevisionDetails.ApplyLocalization();
			RevisionListViewUserControl.LocalizeHistoryColumns();
			RevisionListStatusBarUserControl.Refresh();
		}

		public void SetRepositoryViewMode(RepositoryViewMode viewMode)
		{
			switch (viewMode)
			{
			case RepositoryViewMode.RevisionViewMode:
				RevisionView.Show();
				CommitView.Collapse();
				break;
			case RepositoryViewMode.CommitViewMode:
				RevisionView.Collapse();
				CommitView.Show();
				Dispatcher.UIThread.Post(delegate
				{
					CommitUserControl.RefreshSelectedFileDiff();
				});
				break;
			default:
				throw new InvalidOperationException();
			}
		}

		public void RefreshRevisionItems([Null] RepositoryData oldRepositoryData, RepositoryData repositoryData, RevisionContextSearch? contextSearch, [Null] RevisionSelector select)
		{
			bool flag = oldRepositoryData != null && oldRepositoryData.RevisionStorage != repositoryData.RevisionStorage && oldRepositoryData.RevisionStorage.Timestamp == repositoryData.RevisionStorage.Timestamp && oldRepositoryData.References == repositoryData.References && oldRepositoryData.Stashes == repositoryData.Stashes;
			if (oldRepositoryData == repositoryData)
			{
				return;
			}
			// 仅工作树占用状态变化不影响提交拓扑。保留虚拟化容器、选中项和正在加载的提交信息。
			if (select == null && oldRepositoryData != null
				&& oldRepositoryData.Worktrees != repositoryData.Worktrees
				&& oldRepositoryData.RevisionStorage == repositoryData.RevisionStorage
				&& oldRepositoryData.References == repositoryData.References
				&& oldRepositoryData.Stashes == repositoryData.Stashes
				&& oldRepositoryData.Remotes == repositoryData.Remotes
				&& oldRepositoryData.CollapseState == repositoryData.CollapseState
				&& oldRepositoryData.ShowStashesInRevisionList == repositoryData.ShowStashesInRevisionList
				&& oldRepositoryData.Reflog == repositoryData.Reflog
				&& UserColors.AreEqual(oldRepositoryData.UserColors, repositoryData.UserColors))
			{
				RevisionListViewUserControl.RevisionsDataSource.UpdateWorktrees(repositoryData.Worktrees);
				return;
			}
			if (flag)
			{
				RevisionListViewUserControl.RevisionsDataSource.Extend(repositoryData.RevisionStorage, contextSearch);
				RevisionListViewUserControl.RevisionSearchPanelUserControl.UpdateMatchesCount(contextSearch?.MatchCount);
				return;
			}
			bool num = select == null;
			int selectedIndex = RevisionListViewUserControl.SelectedIndex;
			Sha[] array = RevisionListViewUserControl.SelectedRevisions.Map((DecoratedRevision x) => x.Sha);
			RevisionListViewUserControl.UpdateRepositoryData(repositoryData);
			NoUIAutomationListView.SelectOptions selectOptions = ((!num) ? ((NoUIAutomationListView.SelectOptions)3) : NoUIAutomationListView.SelectOptions.None);
			if (num && array.Length == 0)
			{
				RevisionListViewUserControl.Select(new int[1] { 0 });
				DecoratedRevision selectedRevision = RevisionListViewUserControl.SelectedRevision;
				if (selectedRevision != null)
				{
					_selectedRevisions = new DecoratedRevision[1] { selectedRevision };
					RevisionDiffTarget.Revision target = new RevisionDiffTarget.Revision(selectedRevision.Sha);
					RevisionDetails.ShowRevisionDetails(target, selectCommitTab: true);
					Dispatcher.UIThread.Post(delegate
					{
						DecoratedRevision revision = RevisionListViewUserControl.SelectedRevision;
						if (revision != null && revision.Sha == target.Sha)
						{
							RevisionDetails.ShowRevisionDetails(target, selectCommitTab: true);
						}
					}, DispatcherPriority.Loaded);
				}
			}
			else
			{
				select = select ?? new RevisionSelector.Sha(array);
				RevisionListViewUserControl.Select(select, selectOptions, selectedIndex);
			}
			_repositoryUserControl.CancelActiveFetchRevisionsJobs();
		}

		public void SelectRevisions(IReadOnlyList<Sha> shas, NoUIAutomationListView.SelectOptions selectOptions, [Null] string filePath = null)
		{
			int count = shas.Count;
			if (count == 1)
			{
				SelectRevisions(new RevisionDiffTarget.Revision(shas[0]), selectOptions, filePath);
			}
			else if (count == 2)
			{
				SelectRevisions(new RevisionDiffTarget.Range(shas[0], shas[1]), selectOptions, filePath);
			}
			else if (count > 2)
			{
				SelectRevisions(new RevisionDiffTarget.MultipleRevisions(shas), selectOptions, filePath);
			}
		}

		public void SelectRevisions(RevisionDiffTarget target, NoUIAutomationListView.SelectOptions selectOptions, [Null] string filePath = null)
		{
			if (_repositoryUserControl.ViewMode != 0)
			{
				_repositoryUserControl.ActivateRevisionView();
			}
			if (filePath != null)
			{
				_handleRevisionListViewSelectioChangedEvent = false;
			}
			RevisionSelector select = ((!(target is RevisionDiffTarget.Range range)) ? ((!(target is RevisionDiffTarget.MultipleRevisions multipleRevisions)) ? new RevisionSelector.Sha(target.Sha) : new RevisionSelector.Sha(multipleRevisions.AllShas)) : new RevisionSelector.Sha(new Sha[2] { range.Sha, range.OtherSha }));
			bool num = RevisionListViewUserControl.Select(select, selectOptions);
			bool selectionMatchesTarget = num && SelectionMatchesTarget(target);
			_handleRevisionListViewSelectioChangedEvent = true;
			if (!num || filePath != null || !selectionMatchesTarget)
			{
				RevisionDetails.ShowRevisionDetails(target, filePath);
			}
			if (num && !selectionMatchesTarget)
			{
				Dispatcher.UIThread.Post(delegate
				{
					RevisionListViewUserControl.Select(select, selectOptions);
				}, DispatcherPriority.Background);
			}
		}

		private bool SelectionMatchesTarget(RevisionDiffTarget target)
		{
			DecoratedRevision[] selectedRevisions = RevisionListViewUserControl.SelectedRevisions;
			if (selectedRevisions.Length == 0)
			{
				return false;
			}
			if (target is RevisionDiffTarget.Range range)
			{
				return ContainsSelectedRevision(selectedRevisions, range.Sha) && ContainsSelectedRevision(selectedRevisions, range.OtherSha);
			}
			if (target is RevisionDiffTarget.MultipleRevisions multipleRevisions)
			{
				foreach (Sha sha in multipleRevisions.AllShas)
				{
					if (!ContainsSelectedRevision(selectedRevisions, sha))
					{
						return false;
					}
				}
				return true;
			}
			return ContainsSelectedRevision(selectedRevisions, target.Sha);
		}

		private static bool ContainsSelectedRevision(DecoratedRevision[] selectedRevisions, Sha sha)
		{
			foreach (DecoratedRevision revision in selectedRevisions)
			{
				if (revision.Sha == sha)
				{
					return true;
				}
			}
			return false;
		}

		private void RevisionListViewUserControl_SearchRequestChanged(object sender, EventArgs<RevisionSearchQuery> e)
		{
			RevisionDetails.HighlightSearchMatches(e.Value);
		}

		private void RevisionListViewUserControl_SelectionChanged(object sender, EventArgs<DecoratedRevision[]> e)
		{
			if (!_handleRevisionListViewSelectioChangedEvent)
			{
				return;
			}
			DecoratedRevision[] value = e.Value;
			if (value == null)
			{
				return;
			}
			_selectedRevisions = value;
			DecoratedRevision decoratedRevision = _selectedRevisions.SingleItem();
			if (decoratedRevision != null)
			{
				RevisionDetails.ShowRevisionDetails(new RevisionDiffTarget.Revision(decoratedRevision.Sha));
			}
			else if (_selectedRevisions.Length == 2)
			{
				RevisionDetails.ShowRevisionDetails(new RevisionDiffTarget.Range(_selectedRevisions[0].Sha, _selectedRevisions[1].Sha));
			}
			else if (_selectedRevisions.Length != 0)
			{
				RevisionDetails.ShowRevisionDetails(new RevisionDiffTarget.MultipleRevisions(_selectedRevisions.Map((DecoratedRevision x) => x.Sha)));
			}
		}

		private void RevisionListViewUserControl_RevisionDoubleClick(object sender, EventArgs<DecoratedRevision> e)
		{
			DecoratedRevision value = e.Value;
			if (value.IsStash())
			{
				RepositoryUserControl.Commands.ShowApplyStashWindow.Execute(_repositoryUserControl, value.AsStashRevision());
				return;
			}
			Branch branch = value.References?.CompactMap((ReferenceViewModel x) => x.Reference as Branch).FirstItem();
			if (!(branch is LocalBranch { IsActive: not false }))
			{
				if (branch != null)
				{
					RepositoryUserControl.Commands.ShowCheckoutBranchWindow.Execute(_repositoryUserControl, branch);
				}
				else
				{
					RepositoryUserControl.Commands.ShowCheckoutRevisionWindow.Execute(_repositoryUserControl, value.ToRevision(), value.Sha);
				}
			}
		}

		private void RevisionListViewUserControl_BranchDoubleClick(object sender, EventArgs<Branch> e)
		{
			Branch value = e.Value;
			RepositoryUserControl.Commands.ShowCheckoutBranchWindow.Execute(_repositoryUserControl, value);
		}

		private void RevisionListOrientationChanged(object sender, EventArgs<RevisionListOrientation> e)
		{
			UpdateRevisionListOrientation(e.Value);
		}

		private void CompactBranchLabelsChanged(object sender, EventArgs<bool> e)
		{
			RepositoryData repositoryData = _repositoryUserControl.RepositoryData;
			if (repositoryData != null)
			{
				RefreshRevisionItems(null, repositoryData, null, null);
			}
		}

		private void UpdateRevisionListOrientation(RevisionListOrientation orientation)
		{
			var size = RevisionView.Bounds.Size;
			bool automatic = orientation == RevisionListOrientation.Automatic;
			bool side = automatic ? size.Width >= 980 && size.Height >= 410
				: orientation == RevisionListOrientation.Vertical && size.Width >= 680;
			var left = RevisionView.ColumnDefinitions[0];
			var right = RevisionView.ColumnDefinitions[2];
			if (side != VerticalGridSplitter.IsVisible)
			{
				Grid.SetRowSpan(HistoryPanel, side ? 3 : 1);
				Grid.SetColumnSpan(HistoryPanel, side ? 1 : 3);
				Grid.SetRow(InspectorPanel, side ? 1 : 3);
				Grid.SetRowSpan(InspectorPanel, side ? 3 : 1);
				Grid.SetColumn(InspectorPanel, side ? 2 : 0);
				Grid.SetColumnSpan(InspectorPanel, side ? 1 : 3);
				InspectorPanel.CornerRadius = side ? new CornerRadius(0, 0, 10, 10) : new CornerRadius(10);
				HorizontalGridSplitter.IsVisible = !side;
				VerticalGridSplitter.IsVisible = side;
			}
			left.MinWidth = side ? 314 : 0;
			right.MinWidth = side ? 344 : 0;
			if (!side)
			{
				left.Width = right.Width = new GridLength(1, GridUnitType.Star);
				return;
			}

			// Re-evaluate the preferred width only when the outer pane changes.
			// Temporary clamping when the window shrinks must not overwrite a drag.
			double available = size.Width - VerticalGridSplitter.Width;
			var settings = ForkPlusSettings.Default;
			double inspector = settings.InspectorWidth;
			if (inspector <= 0)
			{
				// Give the source viewer space next to the file tree. A manual split always wins.
				inspector = RevisionDetails.IsFileMode ? available - Math.Clamp(Math.Round(available * 0.34), 326, 620)
					: Math.Clamp(Math.Round(available * 0.39), 393, 550);
			}
			double desired = automatic ? available - inspector : settings.VerticalLayoutRevisionListViewWidth;
			left.Width = new GridLength(Math.Clamp(double.IsFinite(desired) ? desired : 350, left.MinWidth, available - right.MinWidth));
			right.Width = new GridLength(1, GridUnitType.Star);
		}

		private void SaveRevisionListViewColumnWidth()
		{
			if (!VerticalGridSplitter.IsVisible) return;
			var settings = ForkPlusSettings.Default;
			if (settings.RevisionListOrientation == RevisionListOrientation.Automatic)
				settings.InspectorWidth = InspectorPanel.Bounds.Width;
			else
				settings.VerticalLayoutRevisionListViewWidth = HistoryPanel.Bounds.Width;
			settings.Save();
		}
	}
}
