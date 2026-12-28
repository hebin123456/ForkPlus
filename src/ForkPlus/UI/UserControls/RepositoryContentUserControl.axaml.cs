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
					RestoreRevisionListViewColumnWidth();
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
			switch (orientation)
			{
			case RevisionListOrientation.Vertical:
				Grid.SetRowSpan(RevisionListViewUserControl, 2);
				Grid.SetColumnSpan(RevisionListViewUserControl, 1);
				Grid.SetRow(RevisionDetails, 1);
				Grid.SetRowSpan(RevisionDetails, 2);
				Grid.SetColumn(RevisionDetails, 1);
				Grid.SetColumnSpan(RevisionDetails, 2);
				VerticalGridSplitter.Show();
				FirstColumnHorizontalGridSplitter.Collapse();
				SecondColumnHorizontalGridSplitter.Collapse();
				ThirdColumnHorizontalGridSplitter.Collapse();
				break;
			case RevisionListOrientation.Horizontal:
				Grid.SetRowSpan(RevisionListViewUserControl, 1);
				Grid.SetColumnSpan(RevisionListViewUserControl, 3);
				Grid.SetRow(RevisionDetails, 2);
				Grid.SetRowSpan(RevisionDetails, 1);
				Grid.SetColumn(RevisionDetails, 0);
				Grid.SetColumnSpan(RevisionDetails, 3);
				FirstColumnHorizontalGridSplitter.Show();
				SecondColumnHorizontalGridSplitter.Show();
				ThirdColumnHorizontalGridSplitter.Show();
				VerticalGridSplitter.Collapse();
				break;
			}
		}

		private void RestoreRevisionListViewColumnWidth()
		{
			double verticalLayoutRevisionListViewWidth = ForkPlusSettings.Default.VerticalLayoutRevisionListViewWidth;
			RevisionView.ColumnDefinitions[0].Width = new GridLength(verticalLayoutRevisionListViewWidth, GridUnitType.Pixel);
		}

		private void SaveRevisionListViewColumnWidth()
		{
			double value = RevisionView.ColumnDefinitions[0].Width.Value;
			ForkPlusSettings.Default.VerticalLayoutRevisionListViewWidth = value;
			ForkPlusSettings.Default.Save();
		}

	}
}
