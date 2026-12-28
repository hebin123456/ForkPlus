using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Biturbo;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Dialogs;
using ForkPlus.Undo;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Input;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class RepositoryUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		public static readonly RepositoryUserControlCommands Commands = new RepositoryUserControlCommands();

		public readonly TempFileManager TempFileManager = new TempFileManager();

		public readonly JobQueue JobQueue = new JobQueue();

		/// <summary>本仓库的 Undo/Redo 历史栈。v3.0.0 新增。</summary>
		public readonly UndoRedoStack UndoRedoStack = new UndoRedoStack();

		/// <summary>Undo/Redo 状态变化时触发，UI 工具栏订阅以刷新按钮可用性。</summary>
		public event EventHandler UndoRedoStateChanged;

		private bool _isDirty;

		private bool _layoutInitialized;

		private SubDomain _invalidatedSubdomains = SubDomain.All;

		private RepositoryViewMode _viewMode;

		private Job _activeFetchRevisionsUntilShaJob;

		[Null]
		private Job _activeFetchRevisionsNextPageJob;

		private readonly RefreshRepositoryCommand RefreshRepositoryCommand = new RefreshRepositoryCommand();

		public RepositoryData RepositoryData { get; private set; }

		public RepositoryStatus RepositoryStatus { get; private set; }

		public GitModule GitModule { get; private set; }

		public CommitGraphCache CommitGraphCache { get; private set; }

		public string RepositoryName { get; private set; }

		public string ParentRepositoryName { get; private set; }

		public string RepositoryTitle { get; private set; }

		public bool IsDirty
		{
			get
			{
				if (_isDirty)
				{
					return ForkPlusSettings.Default.AutomaticStatusUpdateInterval > 0;
				}
				return false;
			}
			set
			{
				_isDirty = value;
			}
		}

		public RepositoryColor RepositoryColor { get; private set; }

		public SubDomain InvalidatedSubdomains => _invalidatedSubdomains;

		public RepositoryViewMode ViewMode
		{
			get
			{
				return _viewMode;
			}
			private set
			{
				if (_viewMode != value)
				{
					_viewMode = value;
					Content.SetRepositoryViewMode(_viewMode);
					Sidebar.SetRepositoryViewMode(_viewMode);
					RefreshWorkspaceSelection();
					NotificationBar.Refresh();
				}
			}
		}

		public bool ShowReflogInRevisionList { get; set; }

		public SidebarUserControl Sidebar { get; private set; }

		public new RepositoryContentUserControl Content { get; private set; }

		public RepositoryUserControl()
		{
			InitializeComponent();
			Preferences.PreferencesLocalization.PreserveText(CheckedOutBranch, WorkspaceSelection, UpstreamSummary);
			SizeChanged += (_, _) =>
			{
				RepositoryUserControlGrid.Margin = Bounds.Width < 1100 || Bounds.Height < 550
					? new Thickness(5, 1, 5, 5) : new Thickness(10, 3, 10, 10);
				AdaptNavigation();
			};
			WeakEventManager<NotificationCenter, EventArgs<string>>.AddHandler(NotificationCenter.Current, "RepositoryNameChanged", RepositoryNameChanged);
			WeakEventManager<NotificationCenter, EventArgs<RepositoryManager.Repository>>.AddHandler(NotificationCenter.Current, "RepositoryColorChanged", RepositoryColorChanged);
			WeakEventManager<NotificationCenter, EventArgs<int>>.AddHandler(NotificationCenter.Current, "UpdateRepoStatusAutomaticallyChanged", UpdateRepoStatusAutomaticallyChanged);
			SidebarGridSplitter.DragCompleted += delegate
			{
				SaveSidebarColumnWidth();
			};
		}

		protected void OnDrop(DragEventArgs e)
		{
			if (e.WpfData().GetData(DataFormats.FileDrop) is string[] source)
			{
				string text = source.FirstItem();
				if (text != null && text.EndsWith(Consts.Git.PatchFileExtension, StringComparison.CurrentCultureIgnoreCase))
				{
					Commands.ApplyPatch.Execute(this, text);
					e.Handled = true;
				}
			}
		}

		[Null]
		private string FindParentRepositoryName(GitModule gitModule)
		{
			if (gitModule.Type == ModuleType.Submodule)
			{
				string parentRepoPath = gitModule.ParentRepoPath;
				if (parentRepoPath == null)
				{
					return null;
				}
				return RepositoryManager.Instance.FindRepositoryName(parentRepoPath) ?? Path.GetFileName(parentRepoPath);
			}
			if (gitModule.Type == ModuleType.Worktree)
			{
				string commonGitDir = gitModule.CommonGitDir;
				if (commonGitDir == null)
				{
					return null;
				}
				if (Path.GetFileName(commonGitDir) != ".git")
				{
					return Path.GetFileName(commonGitDir);
				}
				string directoryName = Path.GetDirectoryName(commonGitDir);
				return RepositoryManager.Instance.FindRepositoryName(directoryName) ?? Path.GetFileName(directoryName);
			}
			return null;
		}

		public void RefreshRepositoryTitle()
		{
			GitModule gitModule = GitModule;
			if (gitModule == null)
			{
				RepositoryTitle = "";
				return;
			}
			string text = FindParentRepositoryName(gitModule);
			if (text != null)
			{
				string text2 = text + ": " + gitModule.RepositoryName;
				if (gitModule.Type == ModuleType.Worktree)
				{
					string text3 = FindSiblingWorktreeWithSameName(gitModule);
					if (text3 != null)
					{
						string item = PathHelper.FindFirstDifferentComponent(gitModule.Path, text3).Item1;
						if (item != null)
						{
							RepositoryTitle = text2 + " (" + item + ")";
							return;
						}
					}
				}
				RepositoryTitle = text2;
				return;
			}
			string repositoryPath = gitModule.Path;
			RepositoryManager.Repository? repository = RepositoryManager.Instance.Repositories.FirstItemStruct((RepositoryManager.Repository x) => x.Path == repositoryPath);
			if (repository.HasValue)
			{
				RepositoryManager.Repository repo = repository.GetValueOrDefault();
				string alias = repo.Alias;
				if (alias != null)
				{
					RepositoryTitle = alias;
					return;
				}
				string name = repo.Name();
				repository = RepositoryManager.Instance.Repositories.FirstItemStruct((RepositoryManager.Repository x) => x.Path != repo.Path && x.Name() == name);
				if (repository.HasValue)
				{
					RepositoryManager.Repository valueOrDefault = repository.GetValueOrDefault();
					string item2 = PathHelper.FindFirstDifferentComponent(repo.Path, valueOrDefault.Path).Item1;
					if (item2 != null)
					{
						RepositoryTitle = RepositoryName + " (" + item2 + ")";
						return;
					}
				}
			}
			RepositoryTitle = gitModule.RepositoryName;
		}

		public void UpdateRepositoryData(RepositoryData repositoryData, RevisionContextSearch? contextSearch, [Null] RevisionSelector select)
		{
			RepositoryData repositoryData2 = RepositoryData;
			Sidebar.UpdateRepositoryData(repositoryData);
			RepositoryData = repositoryData;
			Content.RefreshRevisionItems(repositoryData2, repositoryData, contextSearch, select);
			Content.RevisionListViewUserControl.RefreshWorktreeBadges();
			RefreshWorkspaceHeader();
			RefreshToolbarBadges();
			NotificationCenter.Current.RaiseRepositoryDataUpdated(this, this, repositoryData2, RepositoryData);
		}

		public void UpdateRepositoryStatus(RepositoryStatus repositoryStatus)
		{
			if (RepositoryStateChanged(RepositoryStatus, repositoryStatus))
			{
				Content.CommitUserControl.EraseSavedCommitMessage();
				Content.CommitUserControl.LoadCommitMessage();
			}
			RepositoryStatus = repositoryStatus;
			RepositoryStatus displayRepositoryStatus = NormalizeRepositoryStatusForDisplay(repositoryStatus);
			Sidebar.UpdateRepositoryStatus(displayRepositoryStatus);
			UpdateIsDirtyState(((displayRepositoryStatus != null && displayRepositoryStatus.ChangedFiles.Length != 0) ? 1 : 0) > (false ? 1 : 0));
			NotificationCenter.Current.RaiseRepositoryStatusUpdated(this, this);
			NotificationBar.Refresh();
		}

		[Null]
		public RepositoryStatus NormalizeRepositoryStatusForDisplay([Null] RepositoryStatus repositoryStatus)
		{
			if (repositoryStatus == null)
			{
				return null;
			}
			ChangedFile[] changedFiles = NormalizeChangedFilesForDisplay(repositoryStatus.ChangedFiles);
			if (changedFiles.Length == repositoryStatus.ChangedFiles.Length)
			{
				return repositoryStatus;
			}
			return new RepositoryStatus(repositoryStatus.RepositoryState, CountDistinctChangedFiles(changedFiles), changedFiles);
		}

		public ChangedFile[] NormalizeChangedFilesForDisplay(ChangedFile[] changedFiles)
	{
		GitMmUserControl gitMmUserControl = MainWindow.Instance?.TabManager.ActiveGitMmUserControl;
		if (gitMmUserControl == null || GitModule == null)
		{
			// v3.11.1：单仓打开时也过滤 untracked 的 git worktree 目录条目
			// （目录本身是另一个 git 仓库，在未暂存区无法操作）
			return ChangedFilesDisplayNormalizer.FilterWindowsReservedNames(
				ChangedFilesDisplayNormalizer.FilterUntrackedGitWorkTrees(GitModule, changedFiles));
		}
		bool isWorkspaceRoot = GitMmUserControl.IsSamePath(GitModule.Path, gitMmUserControl.WorkspacePath);
		if (isWorkspaceRoot)
		{
			// 主仓：原有全量过滤（gitlink、symlink、子仓前缀匹配）
			return ChangedFilesDisplayNormalizer.FilterWindowsReservedNames(
				ChangedFilesDisplayNormalizer.NormalizeForDisplay(GitModule, changedFiles, gitMmUserControl));
		}
		// v3.11.1：子仓——仅过滤嵌套子仓 untracked 条目 + NUL 文件，
		// 不走 ContainsSubrepoPath 前缀匹配（会误删子仓自身所有文件）。
		return ChangedFilesDisplayNormalizer.FilterWindowsReservedNames(
			ChangedFilesDisplayNormalizer.NormalizeForSubrepoDisplay(GitModule, changedFiles, gitMmUserControl));
	}

		private static int CountDistinctChangedFiles(ChangedFile[] changedFiles)
		{
			HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
			foreach (ChangedFile changedFile in changedFiles)
			{
				paths.Add(changedFile.Path);
			}
			return paths.Count;
		}

		private void RefreshWorkspaceHeader()
		{
			if (HistoryContext == null) return;
			var references = RepositoryData?.References;
			HistoryContext.IsVisible = references != null;
			AdaptNavigation();
			if (references == null) return;
			RefreshNavigationTip();
			var active = references.ActiveBranch;
			var head = references.HeadSha;
			string branch = active?.Name ?? head?.ToAbbreviatedString() ?? PreferencesLocalization.Current("No commits yet");
			BranchKind.Text = PreferencesLocalization.Current(active != null ? "Current Branch"
				: head.HasValue ? "Detached HEAD" : "History");
			CheckedOutBranch.Text = branch;
			ChooseBranch.IsEnabled = head.HasValue;
			global::Avalonia.Automation.AutomationProperties.SetName(ChooseBranch, BranchKind.Text + " " + branch);
			ToolTip.SetTip(ChooseBranch, BranchKind.Text + " · " + branch + Environment.NewLine +
				PreferencesLocalization.Current("Checkout Branch") + "  (Ctrl+B)");
			ToolTip.SetTip(FindInHistory, PreferencesLocalization.Current("Search Commits") + "  (Ctrl+F)");

			UpstreamStatus? tracking = active == null ? null : RepositoryData.UpstreamStatus?.GetUpstreamStatus(active);
			UpstreamSummary.Text = tracking is { IsValid: true } status
				? $"↑ {status.Ahead}   ↓ {status.Behind}" : "";
			ToolTip.SetTip(UpstreamSummary, active?.UpstreamFullReference);
			LocateHead.Content = PreferencesLocalization.Current("Show HEAD");
			ToolTip.SetTip(LocateHead, PreferencesLocalization.Current("Locate the checked-out commit in history"));
			RefreshWorkspaceSelection();
		}

		private void RefreshWorkspaceSelection()
		{
			if (Content == null || !HistoryContext.IsVisible) return;
			var graph = Content.RevisionListViewUserControl;
			bool history = ViewMode == RepositoryViewMode.RevisionViewMode;
			WorkspaceTitle.Text = PreferencesLocalization.Current(history ? "Commit history" : "Local Changes");
			FindInHistory.IsVisible = history && HistoryContext.Bounds.Width >= 480;
			LocateHead.IsVisible = history && graph.RevisionsDataSource.HeadRow.HasValue;
			if (history)
			{
				int count = graph.RevisionListView.SelectedItems.Count;
				var current = graph.SelectedRevision;
				WorkspaceSelection.Text = count > 1
					? PreferencesLocalization.FormatCurrent("{0} commits selected", count)
					: current == null ? "" : current.Sha == RepositoryData.References.HeadSha
						? "HEAD  ·  " + current.AbbreviatedSha
						: PreferencesLocalization.FormatCurrent("Viewing {0}", current.AbbreviatedSha);
				ToolTip.SetTip(WorkspaceSelection, count == 1 ? current?.Sha.ToString() : WorkspaceSelection.Text);
			}
			else
			{
				var files = Content.CommitUserControl.StageFileUserControl;
				WorkspaceSelection.Text = PreferencesLocalization.FormatCurrent("Staged {0}  ·  Unstaged {1}",
					files.StagedItemsCount, files.UnstagedItemsCount);
				ToolTip.SetTip(WorkspaceSelection, WorkspaceSelection.Text);
			}
		}

		private void HistoryContext_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			double width = e.NewSize.Width;
			WorkspaceTitle.IsVisible = width >= 730;
			UpstreamSummary.IsVisible = width >= 670;
			WorkspaceSelection.IsVisible = width >= 490;
			WorkspaceSelection.MaxWidth = Math.Clamp(width * 0.24, 50, 300);
			FindInHistory.IsVisible = width >= 480 && ViewMode == RepositoryViewMode.RevisionViewMode;
		}

		private void FindInHistory_Click(object sender, global::Avalonia.Interactivity.RoutedEventArgs e)
			=> Content?.RevisionListViewUserControl.RevisionSearchPanelUserControl.ShowSearchBar();

		private void ChooseBranch_Click(object sender, global::Avalonia.Interactivity.RoutedEventArgs e)
		{
			if (MainWindow.ActiveRepositoryUserControl == this)
				MainWindow.Commands.ShowQuickLaunchCheckoutWindow.Execute();
		}

		private void LocateHead_Click(object sender, global::Avalonia.Interactivity.RoutedEventArgs e)
		{
			if (SelectAndScrollIntoView(new RevisionSelector.Head()))
				Content.RevisionListViewUserControl.FocusSelectedItem();
		}

		public void RefreshToolbarBadges()
		{
			if (MainWindow.Instance?.TabManager.ActiveRepositoryUserControl == this)
			{
				LocalBranch localBranch = RepositoryData?.References.ActiveBranch;
				if (localBranch == null)
				{
					MainWindow.Instance.Toolbar.RefreshPullPushBadges(null);
					return;
				}
				UpstreamStatus? upstreamStatus = RepositoryData.UpstreamStatus.GetUpstreamStatus(localBranch);
				MainWindow.Instance.Toolbar.RefreshPullPushBadges(upstreamStatus);
			}
		}

		public void UpdateIsDirtyState(bool newIsDirtyState)
		{
			IsDirty = newIsDirtyState;
			NotificationCenter.Current.RaiseRepositoryUserControlIsDirtyChanged(this, this);
		}

		public void OpenRepository(GitModule gitModule)
		{
			if (GitModule != gitModule) UndoRedoStack.Clear();
			GitModule = gitModule;
			CommitGraphCache = new CommitGraphCache(gitModule);
			if (gitModule.Type == ModuleType.Submodule)
			{
				RepositoryName = gitModule.RepositoryName;
				string parentRepoPath = gitModule.ParentRepoPath;
				if (parentRepoPath != null)
				{
					ParentRepositoryName = RepositoryManager.Instance.FindRepositoryName(parentRepoPath) ?? gitModule.ParentRepositoryName;
				}
				else
				{
					ParentRepositoryName = gitModule.ParentRepositoryName;
				}
			}
			else if (gitModule.Type == ModuleType.Worktree)
			{
				RepositoryName = gitModule.RepositoryName;
				string commonGitDir = gitModule.CommonGitDir;
				if (commonGitDir != null)
				{
					if (Path.GetFileName(commonGitDir) != ".git")
					{
						string directoryName = Path.GetDirectoryName(commonGitDir);
						ParentRepositoryName = RepositoryManager.Instance.FindRepositoryName(directoryName) ?? Path.GetFileName(directoryName);
					}
					else
					{
						string directoryName2 = Path.GetDirectoryName(commonGitDir);
						ParentRepositoryName = RepositoryManager.Instance.FindRepositoryName(directoryName2) ?? Path.GetFileName(directoryName2);
					}
				}
				else
				{
					ParentRepositoryName = null;
				}
			}
			else
			{
				RepositoryManager.Repository r = RepositoryManager.Instance.AddOrUpdateLastOpened(gitModule);
				RepositoryName = r.Name();
				RepositoryColor = r.Color;
				ParentRepositoryName = null;
			}
			Sidebar?.RefreshTitle();
		}

		public void ApplyLocalization()
		{
			Sidebar?.ApplyLocalization();
			Sidebar?.RefreshTitle();
			Content?.ApplyLocalization();
			RefreshWorkspaceHeader();
		}

		public void SidebarRevealActiveBranch()
		{
			if (!RepositorySidebarContainer.IsVisible) SetNavigationVisibility(true);
			Sidebar.RevealActiveBranch();
		}

		public void SidebarActivateRepositoryTab()
		{
			if (!RepositorySidebarContainer.IsVisible) SetNavigationVisibility(true);
			Sidebar.ActivateRepositoryTab();
		}

		public void SidebarActivateSearchTab()
		{
			if (!RepositorySidebarContainer.IsVisible) SetNavigationVisibility(true);
			Sidebar.ActivateSearchTab();
		}

		public void ActivateCommitView(bool focusCommitSubject = false)
		{
			bool isVisible = Content.CommitView.IsVisible;
			ViewMode = RepositoryViewMode.CommitViewMode;
			if (isVisible || focusCommitSubject)
			{
				Content.CommitUserControl.FocusCommitMessageField();
			}
			else
			{
				Content.CommitUserControl.StageFileUserControl.FocusActiveListView();
			}
		}

		public void ActivateRevisionView()
		{
			ViewMode = RepositoryViewMode.RevisionViewMode;
		}

		public bool SelectAndScrollIntoView(RevisionSelector selector)
		{
			return Content.RevisionListViewUserControl.Select(selector, (NoUIAutomationListView.SelectOptions)3);
		}

		public void SelectRevision(Sha sha, [Null] string filePath = null)
		{
			SelectRevisions(new Sha[1] { sha }, (NoUIAutomationListView.SelectOptions)3, filePath);
		}

		public void SelectRevisions(IReadOnlyList<Sha> shas, NoUIAutomationListView.SelectOptions selectOptions = (NoUIAutomationListView.SelectOptions)3, [Null] string filePath = null)
		{
			Content.SelectRevisions(shas, selectOptions, filePath);
		}

		public void SelectRevisions(IReadOnlyList<Sha> shas, bool fetchIfNeeded)
		{
			GitModule gitModule = GitModule;
			if (gitModule == null)
			{
				return;
			}
			RepositoryData repositoryData = RepositoryData;
			if (repositoryData == null)
			{
				return;
			}
			CommitGraphCache commitGraphCache = CommitGraphCache;
			if (commitGraphCache == null)
			{
				return;
			}
			CancelActiveFetchRevisionsJobs();
			if (shas.Count == 0)
			{
				return;
			}
			var (foundRows, hashSet) = Content.RevisionListViewUserControl.RevisionsDataSource.FindRowsBySha(shas);
			if (hashSet.Count == 0 || !repositoryData.RevisionStorage.HasMore || !fetchIfNeeded)
			{
				NavigateToRows(foundRows);
				return;
			}
			StashRevision[] items = repositoryData.Stashes.Items;
			foreach (StashRevision stashRevision in items)
			{
				hashSet.Remove(stashRevision.Sha);
			}
			HandleEnumerator enumerator = repositoryData.RevisionStorage.GetEnumerator();
			while (enumerator.MoveNext())
			{
				RevisionStorage.Handle current = enumerator.Current;
				hashSet.Remove(repositoryData.RevisionStorage.GetSha(current));
			}
			if (hashSet.Count == 0)
			{
				NavigateToRows(foundRows);
				return;
			}
			Sha[] remainingShas2 = hashSet.ToArray();
			RevisionContextSearch? oldContextSearch = Content.RevisionListViewUserControl.RevisionsDataSource.ContextSearch;
			_activeFetchRevisionsUntilShaJob = JobQueue.Add(PreferencesLocalization.Current("fetch until shas"), delegate(JobMonitor monitor)
			{
				if (!monitor.IsCanceled)
				{
					GitCommandResult<RevisionStorage> response = new GetRevisionStorageGitCommand().FetchUntil(gitModule, repositoryData.RevisionStorage, repositoryData.References.ReferenceStorage, repositoryData.SortOrder == RevisionSortOrder.Topo, repositoryData.Reflog, remainingShas2, commitGraphCache, monitor);
					if (!monitor.IsCanceled)
					{
						if (!response.Succeeded)
						{
							base.Dispatcher.Post(delegate
							{
								if (!monitor.IsCanceled)
								{
									_activeFetchRevisionsUntilShaJob = null;
									new ErrorWindow(this, response.Error).ShowDialog();
								}
							});
						}
						else if (!monitor.IsCanceled)
						{
							RevisionStorage newRevisionStorage = response.Result;
							GitCommandResult<RevisionContextSearch?> newContextSearchResponse = ExpandContextSearch(gitModule, oldContextSearch, repositoryData.RevisionStorage, newRevisionStorage, repositoryData.References, monitor);
							if (!monitor.IsCanceled)
							{
								if (!newContextSearchResponse.Succeeded)
								{
									base.Dispatcher.Post(delegate
									{
										if (!monitor.IsCanceled)
										{
											_activeFetchRevisionsUntilShaJob = null;
											new ErrorWindow(this, newContextSearchResponse.Error).ShowDialog();
										}
									});
								}
								else
								{
									RevisionContextSearch? newContextSearch = newContextSearchResponse.Result;
									base.Dispatcher.Post(delegate
									{
										if (!monitor.IsCanceled)
										{
											if (repositoryData != RepositoryData)
											{
												_activeFetchRevisionsUntilShaJob = null;
											}
											else
											{
												RepositoryData repositoryData2 = repositoryData.With(newRevisionStorage);
												UpdateRepositoryData(repositoryData2, newContextSearch, null);
												IReadOnlyList<int> item = Content.RevisionListViewUserControl.RevisionsDataSource.FindRowsBySha(remainingShas2).Item1;
												List<int> list = new List<int>(foundRows);
												list.AddRange(item);
												NavigateToRows(list);
												_activeFetchRevisionsUntilShaJob = null;
											}
										}
									});
								}
							}
						}
					}
				}
			}, JobFlags.Hidden, showMessageWhenDone: false);
		}

		private void NavigateToRows(IReadOnlyList<int> rows)
		{
			if (rows.Count != 0)
			{
				ActivateRevisionView();
				Content.RevisionListViewUserControl.Select(rows);
			}
		}

		public void FetchNextRevisionPage()
		{
			GitModule gitModule = GitModule;
			if (gitModule == null)
			{
				return;
			}
			RepositoryData repositoryData = RepositoryData;
			if (repositoryData == null)
			{
				return;
			}
			CommitGraphCache commitGraphCache = CommitGraphCache;
			if (commitGraphCache == null || !repositoryData.RevisionStorage.HasMore || _activeFetchRevisionsNextPageJob != null)
			{
				return;
			}
			var list = Content.RevisionListViewUserControl;
			var oldSearch = list.RevisionsDataSource.ContextSearch;
			_activeFetchRevisionsNextPageJob = JobQueue.Add(PreferencesLocalization.Current("fetch next page"), monitor =>
			{
				RevisionStorage storage = null;
				RevisionContextSearch? search = null;
				GitCommandError error = null;
				try
				{
					if (monitor.IsCanceled) return;
					var response = new GetRevisionStorageGitCommand().FetchNextPage(gitModule, repositoryData.RevisionStorage,
						repositoryData.References.ReferenceStorage, repositoryData.SortOrder == RevisionSortOrder.Topo,
						repositoryData.Reflog, commitGraphCache, monitor);
					if (!response.Succeeded) { error = response.Error; return; }
					if (monitor.IsCanceled) return;
					storage = response.Result;
					var expanded = ExpandContextSearch(gitModule, oldSearch, repositoryData.RevisionStorage, storage, repositoryData.References, monitor);
					if (expanded.Succeeded) search = expanded.Result;
					else error = expanded.Error;
				}
				catch (Exception ex)
				{
					error = new GitCommandError.UnknownException(ex);
				}
				finally
				{
					Dispatcher.Post(() =>
					{
						// A cancelled job must never release its successor's slot.
						if (_activeFetchRevisionsNextPageJob?.Monitor != monitor) return;
						_activeFetchRevisionsNextPageJob = null;
						if (monitor.IsCanceled || GitModule != gitModule || RepositoryData == null) return;
						if (RepositoryData != repositoryData || list.RevisionsDataSource.ContextSearch?.SearchString != oldSearch?.SearchString)
						{
							// Scrolling may have stopped while this page was in flight.
							// Re-evaluate the current viewport rather than waiting for more input.
							if (list.IsVisible && list.RevisionListView.GetRealizedContainers().Any(item =>
								item.DataContext is DecoratedRevision row && list.RevisionsDataSource.Count - row.Row <= 5000))
								FetchNextRevisionPage();
							return;
						}
						if (error != null)
						{
							new ErrorWindow(this, error).ShowDialog();
							return;
						}
						UpdateRepositoryData(repositoryData.With(storage), search, null);
					});
				}
			}, JobFlags.Hidden, showMessageWhenDone: false);
		}

		public void FetchUntilFindContextSearchMatch(int selectedRow)
		{
			GitModule gitModule = GitModule;
			if (gitModule == null)
			{
				return;
			}
			RepositoryData repositoryData = RepositoryData;
			if (repositoryData == null)
			{
				return;
			}
			CommitGraphCache commitGraphCache = CommitGraphCache;
			if (commitGraphCache == null || !repositoryData.RevisionStorage.HasMore || _activeFetchRevisionsNextPageJob != null)
			{
				return;
			}
			RevisionContextSearch? contextSearch = Content.RevisionListViewUserControl.RevisionsDataSource.ContextSearch;
			if (!contextSearch.HasValue)
			{
				return;
			}
			_activeFetchRevisionsNextPageJob = JobQueue.Add(PreferencesLocalization.Current("fetch until search match"), delegate(JobMonitor monitor)
			{
				RevisionStorage revisionStorage = repositoryData.RevisionStorage;
				RevisionContextSearch? newContextSearch = null;
				RevisionStorage result;
				do
				{
					if (monitor.IsCanceled)
					{
						return;
					}
					GitCommandResult<RevisionStorage> response = new GetRevisionStorageGitCommand().FetchNextPage(gitModule, revisionStorage, repositoryData.References.ReferenceStorage, repositoryData.SortOrder == RevisionSortOrder.Topo, repositoryData.Reflog, commitGraphCache, monitor);
					if (monitor.IsCanceled)
					{
						return;
					}
					if (!response.Succeeded)
					{
						base.Dispatcher.Post(delegate
						{
							if (!monitor.IsCanceled)
							{
								_activeFetchRevisionsNextPageJob = null;
								new ErrorWindow(this, response.Error).ShowDialog();
							}
						});
						return;
					}
					result = response.Result;
					GitCommandResult<RevisionContextSearch?> newContextSearchResponse = ExpandContextSearch(gitModule, contextSearch, revisionStorage, result, repositoryData.References, monitor);
					if (!newContextSearchResponse.Succeeded)
					{
						base.Dispatcher.Post(delegate
						{
							if (!monitor.IsCanceled)
							{
								_activeFetchRevisionsNextPageJob = null;
								new ErrorWindow(this, newContextSearchResponse.Error).ShowDialog();
							}
						});
						return;
					}
					newContextSearch = newContextSearchResponse.Result;
					revisionStorage = result;
				}
				while (result.HasMore && newContextSearch?.MatchCount == contextSearch.Value.MatchCount);
				if (!monitor.IsCanceled)
				{
					base.Dispatcher.Post(delegate
					{
						if (!monitor.IsCanceled)
						{
							if (repositoryData != RepositoryData)
							{
								_activeFetchRevisionsNextPageJob = null;
							}
							else
							{
								RepositoryData repositoryData2 = repositoryData.With(revisionStorage);
								UpdateRepositoryData(repositoryData2, newContextSearch, null);
								int? num = Content.RevisionListViewUserControl.RevisionsDataSource.NextContextSearchMatch(selectedRow, initialJump: false);
								if (num.HasValue)
								{
									int valueOrDefault = num.GetValueOrDefault();
									Content.RevisionListViewUserControl.Select(new int[1] { valueOrDefault });
									// v5.3.0：fetch 后找到匹配的跳转同步更新搜索进度。
									Content.RevisionListViewUserControl.RevisionSearchPanelUserControl.UpdateCurrentMatchIndex(
										Content.RevisionListViewUserControl.RevisionsDataSource.GetContextSearchMatchOrdinal(valueOrDefault));
								}
								_activeFetchRevisionsNextPageJob = null;
							}
						}
					});
				}
			}, JobFlags.Hidden, showMessageWhenDone: false);
		}

		internal void StopBackgroundReads()
		{
			RefreshRepositoryCommand.Cancel();
			CancelActiveFetchRevisionsJobs();
		}

		public void CancelActiveFetchRevisionsJobs()
		{
			_activeFetchRevisionsUntilShaJob?.Monitor.Cancel();
			_activeFetchRevisionsUntilShaJob = null;
			_activeFetchRevisionsNextPageJob?.Monitor.Cancel();
			_activeFetchRevisionsNextPageJob = null;
		}

		private static GitCommandResult<RevisionContextSearch?> ExpandContextSearch(GitModule gitModule, RevisionContextSearch? oldContextSearch, RevisionStorage oldRevisionStorage, RevisionStorage newRevisionStorage, RepositoryReferences references, JobMonitor monitor)
		{
			if (!oldContextSearch.HasValue)
			{
				return GitCommandResult<RevisionContextSearch?>.Success(null);
			}
			if (monitor.IsCanceled)
			{
				return GitCommandResult<RevisionContextSearch?>.Failure(new GitCommandError.Cancelled());
			}
			string searchString = oldContextSearch.Value.SearchString;
			HashSet<Sha> hashSet = new HashSet<Sha>(oldContextSearch.Value.Matches);
			var newShas = newRevisionStorage.CopyShasFrom(oldRevisionStorage.Count);
			Sha[] refMatches = references.Items.Filter((ForkPlus.Git.Reference x) => x.Name.IndexOf(searchString, StringComparison.OrdinalIgnoreCase) != -1).Map((ForkPlus.Git.Reference x) => x.Sha);
			GitCommandResult<Sha[]> gitCommandResult = new RevisionContextSearchGitCommand().Execute(gitModule, searchString, newShas, refMatches, monitor);
			if (!gitCommandResult.Succeeded)
			{
				return GitCommandResult<RevisionContextSearch?>.Failure(gitCommandResult.Error);
			}
			Sha[] result = gitCommandResult.Result;
			foreach (Sha item in result)
			{
				hashSet.Add(item);
			}
			return GitCommandResult<RevisionContextSearch?>.Success(new RevisionContextSearch(searchString, hashSet));
		}

		public void FocusSelectedRevision()
		{
			Content.RevisionListViewUserControl.FocusSelectedItem();
		}

		public void EraseSavedCommitMessage()
		{
			Content.CommitUserControl.EraseSavedCommitMessage();
			Content.CommitUserControl.FullCommitMessage = "";
		}

		public void CollapseAllMerges()
		{
			Content.RevisionListViewUserControl.CollapseAll();
		}

		public void ExpandAllMerges()
		{
			Content.RevisionListViewUserControl.ExpandAll();
		}

		public void ShowRevisionDetails(RevisionDiffTarget target, [Null] string fileToSelect = null)
		{
			Content.RevisionDetails.ShowRevisionDetails(target, fileToSelect);
		}

		private void EnsureLayoutInitialized()
		{
			if (!_layoutInitialized)
			{
				Content = new RepositoryContentUserControl();
				Sidebar = new SidebarUserControl();
				VisualTreeAttachmentHelper.TrySetContent(RepositoryContentContainer, Content, GetType().Name + ".RepositoryContentContainer");
				VisualTreeAttachmentHelper.TrySetContent(RepositorySidebarContainer, Sidebar, GetType().Name + ".RepositorySidebarContainer");
				Sidebar.Initialize(this);
				Content.Initialize(this, Sidebar.SearchTabItem);
				Content.RevisionListViewUserControl.SelectionChanged += (_, _) => RefreshWorkspaceSelection();
				Content.CommitUserControl.StageFileUserControl.StagedFilesItemSourceChanged += (_, _) => RefreshWorkspaceSelection();
				Content.RevisionListViewUserControl.RevisionsDataSource.OnFetchRevisionsNeeded = FetchNextRevisionPage;
				NotificationBar.Initialize(this);
				RestoreSidebarColumnWidth();
				_layoutInitialized = true;
				Sidebar.RefreshTitle();
				PreferencesLocalization.Apply(Sidebar, ForkPlusSettings.Default.UiLanguage);
				PreferencesLocalization.Apply(Content, ForkPlusSettings.Default.UiLanguage);
			}
		}

		private bool RepositoryStateChanged(RepositoryStatus oldRepositoryStatus, RepositoryStatus newRepositoryStatus)
		{
			RepositoryState repositoryState = oldRepositoryStatus?.RepositoryState;
			if (repositoryState == null)
			{
				return false;
			}
			RepositoryState repositoryState2 = newRepositoryStatus?.RepositoryState;
			if (repositoryState2 == null)
			{
				return false;
			}
			if (repositoryState is RepositoryState.OK && repositoryState2 is RepositoryState.OK)
			{
				return false;
			}
			if (repositoryState is RepositoryState.MergeInProgress && repositoryState2 is RepositoryState.MergeInProgress)
			{
				return false;
			}
			if (repositoryState is RepositoryState.SquashInProgress && repositoryState2 is RepositoryState.SquashInProgress)
			{
				return false;
			}
			if (repositoryState is RepositoryState.RebaseInProgress && repositoryState2 is RepositoryState.RebaseInProgress)
			{
				return false;
			}
			if (repositoryState is RepositoryState.CherryPickInProgress && repositoryState2 is RepositoryState.CherryPickInProgress)
			{
				return false;
			}
			if (repositoryState is RepositoryState.RevertInProgress && repositoryState2 is RepositoryState.RevertInProgress)
			{
				return false;
			}
			if (repositoryState is RepositoryState.SequencerInProgress && repositoryState2 is RepositoryState.SequencerInProgress)
			{
				return false;
			}
			if (repositoryState is RepositoryState.UnmergedIndex && repositoryState2 is RepositoryState.UnmergedIndex)
			{
				return false;
			}
			if (repositoryState is RepositoryState.BisectInProgress && repositoryState2 is RepositoryState.BisectInProgress)
			{
				return false;
			}
			if (repositoryState is RepositoryState.AmInProgress && repositoryState2 is RepositoryState.AmInProgress)
			{
				return false;
			}
			return true;
		}

		private double _expandedSidebarWidth;
		private bool? _navigationPreference;

		private void ToggleNavigation_Click(object sender, global::Avalonia.Interactivity.RoutedEventArgs e)
			=> SetNavigationVisibility(!RepositorySidebarContainer.IsVisible);

		private void SetNavigationVisibility(bool visible)
		{
			_navigationPreference = visible;
			AdaptNavigation();
		}

		private void RefreshNavigationTip()
		{
			var label = PreferencesLocalization.Current(RepositorySidebarContainer.IsVisible ? "Hide sidebar" : "Show sidebar");
			ToolTip.SetTip(ToggleNavigation, label);
			global::Avalonia.Automation.AutomationProperties.SetName(ToggleNavigation, label);
		}

		private void AdaptNavigation()
		{
			if (_expandedSidebarWidth <= 0 || Bounds.Width <= 0) return;
			bool visible = !HistoryContext.IsVisible || (_navigationPreference ?? Bounds.Width >= 800);
			var column = RepositoryUserControlGrid.ColumnDefinitions[0];
			// Clamp only the visible pane. Keep the last user width when returning
			// from a small window, and never persist the collapsed value.
			column.MinWidth = visible ? 120 : 0;
			double width = visible ? Math.Min(_expandedSidebarWidth, Math.Max(120, Bounds.Width - 365)) : 0;
			column.Width = new GridLength(width);
			if (visible == RepositorySidebarContainer.IsVisible) return;
			RepositorySidebarContainer.IsVisible = SidebarGridSplitter.IsVisible = visible;
			RefreshNavigationTip();
		}

		private void RestoreSidebarColumnWidth()
		{
			_expandedSidebarWidth = Math.Clamp(ForkPlusSettings.Default.SidebarColumnWidth, 120, 600);
			RepositoryUserControlGrid.ColumnDefinitions[0].Width = new GridLength(_expandedSidebarWidth);
			AdaptNavigation();
		}

		private void SaveSidebarColumnWidth()
		{
			if (!RepositorySidebarContainer.IsVisible) return;
			double value = RepositoryUserControlGrid.ColumnDefinitions[0].Width.Value;
			_expandedSidebarWidth = value;
			ForkPlusSettings.Default.SidebarColumnWidth = value;
			ForkPlusSettings.Default.Save();
		}

		private void UpdateRepoStatusAutomaticallyChanged(object sender, EventArgs<int> e)
		{
			NotificationCenter.Current.RaiseRepositoryUserControlIsDirtyChanged(this, this);
		}

		private void RepositoryColorChanged(object sender, EventArgs<RepositoryManager.Repository> e)
		{
			string repositoryPath = e.Value.Path;
			if (!(PathHelper.Normalize(GitModule.Path) != repositoryPath))
			{
				RepositoryColor = RepositoryManager.Instance.Repositories.FirstItemStruct((RepositoryManager.Repository x) => x.Path == repositoryPath)?.Color ?? RepositoryColor.None;
				NotificationCenter.Current.RaiseRepositoryUserControlColorChanged(this, this);
			}
		}

		private void RepositoryNameChanged(object sender, EventArgs<string> e)
		{
			string value = e.Value;
			if (!(PathHelper.Normalize(GitModule.Path) != value))
			{
				RefreshRepositoryName();
			}
		}

		private void RefreshRepositoryName()
		{
			GitModule gitModule = GitModule;
			if (gitModule != null)
			{
				RepositoryName = RepositoryManager.Instance.Repositories.FirstItemStruct((RepositoryManager.Repository x) => x.Path == gitModule.Path)?.Name() ?? "unknown";
				RefreshRepositoryTitle();
			}
			else
			{
				RepositoryName = null;
				RepositoryTitle = null;
			}
			NotificationCenter.Current.RaiseRepositoryUserControlTitleChanged(this, this);
			Sidebar?.RefreshTitle();
		}

		[Null]
		private static string FindSiblingWorktreeWithSameName(GitModule gitModule)
		{
			string commonGitDir = gitModule.CommonGitDir;
			string repositoryName = gitModule.RepositoryName;
			string path = gitModule.Path;
			string path2 = Path.Combine(commonGitDir, "worktrees");
			if (!Directory.Exists(path2))
			{
				return null;
			}
			string[] directories;
			try
			{
				directories = Directory.GetDirectories(path2);
			}
			catch
			{
				return null;
			}
			string[] array = directories;
			foreach (string path3 in array)
			{
				string text;
				try
				{
					text = File.ReadAllText(Path.Combine(path3, "gitdir")).TrimEnd();
				}
				catch
				{
					continue;
				}
				string text2 = (Path.IsPathRooted(text) ? Path.GetDirectoryName(text) : Path.GetDirectoryName(Path.GetFullPath(Path.Combine(path3, text))));
				if (!string.Equals(text2, path, StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetFileName(text2), repositoryName, StringComparison.OrdinalIgnoreCase))
				{
					return text2;
				}
			}
			return null;
		}

		public void Invalidate(SubDomain subdomains)
		{
			_invalidatedSubdomains |= subdomains;
		}

		public void ResetSubdomains(SubDomain subdomains)
		{
			_invalidatedSubdomains &= ~subdomains;
		}

		public void InvalidateAndRefresh(SubDomain subdomains, RevisionSelector select = null, RepositoryViewMode priority = RepositoryViewMode.RevisionViewMode)
		{
			EnsureLayoutInitialized();
			Invalidate(subdomains);
			CancelActiveFetchRevisionsJobs();
			List<Sha> list = new List<Sha>();
			Sha? bottomShaInViewPort = Content.RevisionListViewUserControl.GetBottomShaInViewPort();
			if (bottomShaInViewPort.HasValue)
			{
				Sha valueOrDefault = bottomShaInViewPort.GetValueOrDefault();
				list.Add(valueOrDefault);
			}
			bottomShaInViewPort = Content.RevisionListViewUserControl.GetBottomShaInSelection();
			if (bottomShaInViewPort.HasValue)
			{
				Sha valueOrDefault2 = bottomShaInViewPort.GetValueOrDefault();
				list.Add(valueOrDefault2);
			}
			if (select != null && select is RevisionSelector.Sha sha)
			{
				list.AddRange(sha.Shas);
			}
			RefreshRepositoryCommand.Execute(this, list.ToArray(), select, priority);
		}

		public void UncheckAmendCheckBox()
		{
			Content.CommitUserControl.AmendMode = false;
		}

		// ===== v3.0.0 Undo/Redo =====

		// JobQueue uses the thread pool. Serialize snapshots and history changes per repository.
		private readonly System.Threading.SemaphoreSlim _historyGate = new(1, 1);

		/// <summary>
		/// 触发 UndoRedoStateChanged 事件。工具栏订阅以刷新按钮可用性。
		/// </summary>
		public void RaiseUndoRedoStateChanged()
		{
			UndoRedoStateChanged?.Invoke(this, EventArgs.Empty);
		}

		// Changes to tags and remotes cannot be undone by resetting the current branch.
		internal Job AddReferenceChange(string name, Func<JobMonitor, GitCommandResult> action, JobFlags flags)
		{
			return JobQueue.Add(name, monitor => { action(monitor); }, flags);
		}

		internal Job AddBranchDeletion(string name,
			Func<JobMonitor, Action<IReadOnlyDictionary<string, string>>, GitCommandResult> action, JobFlags flags)
		{
			var module = GitModule;
			void Record(IReadOnlyDictionary<string, string> tips)
			{
				if (module != GitModule) return;
				UndoRedoStack.RecordBeforeOperation(new UndoEntry(null, null, name, DateTime.UtcNow) { DeletedBranches = tips });
			}
			bool enabled = ForkPlusSettings.Default.UndoRedoEnabled;
			return JobQueue.Add(name, monitor =>
			{
				_historyGate.Wait();
				try { action(monitor, enabled ? Record : null); }
				finally
				{
					_historyGate.Release();
					RaiseUndoRedoStateChanged();
				}
			}, flags);
		}

		/// <summary>Record a pre-operation snapshot only after the operation succeeds.</summary>
		public Job AddUndoable(string operationName, Func<JobMonitor, GitCommandResult> action,
			JobFlags flags = JobFlags.Default, bool showMessageWhenDone = true, Action<GitCommandError> onSnapshotFailure = null,
			Action onCancelled = null, bool captureSnapshot = true)
		{
			if (!captureSnapshot || !ForkPlusSettings.Default.UndoRedoEnabled)
				return JobQueue.Add(operationName, monitor => { action(monitor); }, flags, showMessageWhenDone);

			var module = GitModule;
			return JobQueue.Add(operationName, monitor =>
			{
				_historyGate.Wait();
				try
				{
					if (monitor.IsCanceled || module != GitModule)
					{
						onCancelled?.Invoke();
						return;
					}
					var snapshot = new SnapshotGitCommand().Execute(module, operationName);
					if (monitor.IsCanceled)
					{
						onCancelled?.Invoke();
						return;
					}
					if (!snapshot.Succeeded && onSnapshotFailure != null)
					{
						monitor.Fail(snapshot.Error.FriendlyDescription);
						onSnapshotFailure(snapshot.Error);
						return;
					}
					var result = action(monitor);
					if (!snapshot.Succeeded || monitor.IsCanceled || monitor.State == JobMonitorState.Failed ||
						result?.Succeeded != true || module != GitModule) return;

					RecordOperation(module, snapshot.Result);
				}
				finally
				{
					_historyGate.Release();
					RaiseUndoRedoStateChanged();
				}
			}, flags, showMessageWhenDone);
		}

		/// <summary>
		/// 包装一个会改仓库的操作：调用方不返回 GitCommandResult 时使用。
		/// 此重载依赖 monitor 报告失败或取消。
		/// 优先使用 Func 重载。
		/// </summary>
		public Job AddUndoable(string operationName, Action<JobMonitor> action, JobFlags flags = JobFlags.Default, bool showMessageWhenDone = true)
		{
			return AddUndoable(operationName, delegate(JobMonitor monitor)
			{
				action(monitor);
				return GitCommandResult.Success();
			}, flags, showMessageWhenDone);
		}

		private void RecordOperation(GitModule module, UndoEntry before)
		{
			var after = SnapshotGitCommand.Position(module, before.OperationName);
			if (module != GitModule) return;
			if (!after.Succeeded)
			{
				UndoRedoStack.Clear();
				Log.Warn("Cannot verify HEAD after operation: " + after.Error.FriendlyDescription);
				return;
			}
			UndoRedoStack.RecordBeforeOperation(before, after.Result);
			if (before.SamePosition(after.Result)) return;
			try
			{
				var latest = new ReflogHistoryProvider().ReadHeadReflog(module, 1).FirstOrDefault();
				if (latest?.TimestampUtc is DateTime time && latest.Sha == after.Result.HeadSha)
					new UndoIndexStore(module).Record(new UndoIndexEntry(latest.Sha, before.OperationName, time)
						{ ReflogSubject = latest.ReflogSubject });
			}
			catch (Exception ex) { Log.Warn("Cannot update undo index: " + ex.Message); }
		}

		internal void CreateRecoveryBranch(GitModule module, string sha, string name, Action<GitCommandResult> completed)
		{
			AddReferenceChange(PreferencesLocalization.Current("Create recovery branch"), monitor =>
			{
				GitCommandResult result;
				try
				{
					result = module == GitModule ? RestoreSnapshotGitCommand.CreateRecoveryBranch(module, sha, name, monitor)
						: RestoreSnapshotGitCommand.Changed();
				}
				catch (Exception ex) { result = GitCommandResult.Failure(ex); }
				if (!result.Succeeded) monitor.Fail(result.Error.FriendlyDescription);
				Dispatcher.Post(() =>
				{
					if (result.Succeeded && module == GitModule) InvalidateAndRefresh(SubDomain.All);
					completed(result);
				});
				return result;
			}, JobFlags.SaveToLog | JobFlags.ShowOnToolbar);
		}

		internal void JumpToReflog(GitModule module, UndoEntry expected, ReflogEntry target, Action<GitCommandResult> completed)
		{
			var name = PreferencesLocalization.FormatCurrent("Jump to HEAD@{{{0}}}", target.Index);
			JobQueue.Add(name, monitor =>
			{
				GitCommandResult result;
				_historyGate.Wait();
				try
				{
					result = module == GitModule ? RestoreSnapshotGitCommand.Jump(module, expected, target, monitor)
						: RestoreSnapshotGitCommand.Changed();
					// Jump requires a clean index and worktree, so the old HEAD is a complete snapshot.
					if (result.Succeeded && module == GitModule)
					{
						if (ForkPlusSettings.Default.UndoRedoEnabled) RecordOperation(module, expected.WithOperationName(name));
						else UndoRedoStack.Clear();
					}
				}
				catch (Exception ex) { result = GitCommandResult.Failure(ex); }
				finally { _historyGate.Release(); }
				if (!result.Succeeded) monitor.Fail(result.Error.FriendlyDescription);
				Dispatcher.Post(() =>
				{
					if (module == GitModule)
					{
						InvalidateAndRefresh(SubDomain.All);
						RaiseUndoRedoStateChanged();
					}
					completed(result);
				});
			}, JobFlags.SaveToLog | JobFlags.ShowOnToolbar);
		}

		private bool _preparingRestore;

		public void Undo() => RestoreHistory(false, null);

		public void Redo() => RestoreHistory(true, null);

		// Dropdown jumps restore one specific entry. Never loop over asynchronously
		// queued requests, especially if the user cancels a confirmation dialog.
		internal async void RestoreHistory(bool redo, UndoEntry selected)
		{
			var module = GitModule;
			if (module == null || _preparingRestore || !ForkPlusSettings.Default.UndoRedoEnabled) return;
			_preparingRestore = true;
			try
			{
				var history = redo ? UndoRedoStack.RedoHistory : UndoRedoStack.AvailableUndos;
				var target = selected ?? history.FirstOrDefault();
				if (target == null || !history.Contains(target)) return;
				// Take the gate only inside the queued job. A job already ahead of us may need it.
				bool StillSelected() => module == GitModule && ForkPlusSettings.Default.UndoRedoEnabled &&
					(redo ? UndoRedoStack.RedoHistory : UndoRedoStack.AvailableUndos).FirstOrDefault() == history[0];
				string label = PreferencesLocalization.Current(redo ? "Redo" : "Undo");
				if (target.DeletedBranches != null)
				{
					JobQueue.Add(label, monitor =>
					{
						GitCommandResult restored;
						_historyGate.Wait();
						try
						{
							restored = StillSelected() && !monitor.IsCanceled
								? RemoveLocalBranchGitCommand.Restore(module, target.DeletedBranches, monitor)
								: RestoreSnapshotGitCommand.Changed();
							if (restored.Succeeded) UndoRedoStack.CompleteBranchRecovery(target);
						}
						catch (Exception ex) { restored = GitCommandResult.Failure(ex); }
						finally { _historyGate.Release(); }
						FinishRestore(module, restored, monitor);
					});
					return;
				}
				var checks = await System.Threading.Tasks.Task.Run(() =>
				{
					var position = SnapshotGitCommand.Position(module, label);
					var status = RestoreSnapshotGitCommand.IsDirty(module);
					bool pushed = !redo && position.Succeeded && ShouldPromptForPushedCommits(module, position.Result, target);
					return (position, status, pushed);
				});
				if (module != GitModule) return;
				if (!checks.position.Succeeded || !checks.status.Succeeded)
				{
					ShowRestoreFailureAsync(!checks.position.Succeeded ? checks.position.Error : checks.status.Error);
					return;
				}
				if (!StillSelected() || !UndoRedoStack.Matches(checks.position.Result))
				{
					ShowRestoreFailureAsync(RestoreSnapshotGitCommand.Changed().Error);
					return;
				}
				if (!ConfirmAndStashBeforeRestore(checks.status.Result, label, out bool stashFirst)) return;
				bool forcePush = false;
				if (checks.pushed && !ConfirmPushedUndo(label, out forcePush)) return;
				if (module != GitModule) return;

				JobQueue.Add(label, monitor =>
				{
					GitCommandResult result;
					_historyGate.Wait();
					try
					{
						result = StillSelected()
							? new RestoreSnapshotGitCommand().RestoreHistory(module, UndoRedoStack,
								target, checks.position.Result, stashFirst, monitor)
							: RestoreSnapshotGitCommand.Changed();
						if (result.Succeeded && forcePush && !monitor.IsCanceled && GitModule == module)
							result = ForcePushCurrentBranch(monitor);
					}
					catch (Exception ex) { result = GitCommandResult.Failure(ex); }
					finally { _historyGate.Release(); }

					FinishRestore(module, result, monitor);
				});
			}
			catch (Exception ex) { ShowRestoreFailureAsync(new GitCommandError.CallbackUnknownError(ex.Message)); }
			finally { _preparingRestore = false; }
		}

		private void FinishRestore(GitModule module, GitCommandResult result, JobMonitor monitor)
		{
			if (!result.Succeeded && !monitor.IsCanceled) monitor.Fail(result.Error.FriendlyDescription);
			Dispatcher.Post(() =>
			{
				if (module != GitModule) return;
				InvalidateAndRefresh(SubDomain.All);
				RaiseUndoRedoStateChanged();
				if (!result.Succeeded && !monitor.IsCanceled) new ErrorWindow(this, result.Error).ShowDialog();
			});
		}

		/// <summary>
		/// P3.1：Undo/Redo 前 dirty 检查弹窗。
		/// 返回 false 表示用户取消（不应继续），true 表示可以继续。
		/// 若用户选择 stash，shouldStashFirst 会被设为 true。
		/// </summary>
		private bool ConfirmAndStashBeforeRestore(bool isDirty, string opLabel, out bool shouldStashFirst)
		{
			shouldStashFirst = false;
			if (!isDirty)
			{
				return true;
			}
			string message = PreferencesLocalization.FormatCurrent(
				"Stash changes, including untracked files, before {0}?",
				opLabel);
			// 自定义 MessageBoxWindow 只有两键：提交 = 先 stash 并继续（原 Yes），取消 = 中止操作（原 No）
			bool stash = new MessageBoxWindow(opLabel, message, "Stash changes", "Cancel", showCancelButton: true).ShowDialog().GetValueOrDefault();
			if (!stash)
			{
				return false;
			}
			shouldStashFirst = true;
			return true;
		}

		/// <summary>
		/// P3.2：判断是否需要在 Undo 前提示"已 push"。
		/// 条件：HEAD 会移动（current != target），且当前 HEAD 已 push 到某个 remote 分支。
		/// v3.3.0：参数从 RepositorySnapshot 改为 UndoEntry。
		/// </summary>
		private static bool ShouldPromptForPushedCommits(GitModule module, UndoEntry currentEntry, UndoEntry target)
		{
			if (currentEntry == null || target == null)
			{
				return false;
			}
			if (string.IsNullOrEmpty(currentEntry.HeadSha) || string.IsNullOrEmpty(target.HeadSha))
			{
				return false;
			}
			if (currentEntry.HeadSha == target.HeadSha || string.IsNullOrEmpty(target.CurrentBranchName) ||
				currentEntry.CurrentBranchName != target.CurrentBranchName)
			{
				return false;
			}
			try
			{
				// 静默查询是否有 remote 分支包含当前 HEAD sha
				GitRequestResult r = new GitRequest(module).Command("branch", "--list", "--remotes", "--contains", currentEntry.HeadSha).Execute(silent: true);
				if (!r.Success)
				{
					return false;
				}
				return !string.IsNullOrWhiteSpace(r.Stdout);
			}
			catch
			{
				return false;
			}
		}

		/// <summary>
		/// P3.2：弹窗询问用户如何处理已 push 的 commit。
		/// 提交 = 本地 Undo + 强制推送（force-with-lease），即原 Yes 路径；
		/// 取消 = 仅本地 Undo（远端保持不变），即原 No 路径；
		/// 第一步选 Cancel = 中止。
		/// 返回 false 表示用户取消，true 表示继续。
		/// </summary>
		private bool ConfirmPushedUndo(string opLabel, out bool forcePushAfterRestore)
		{
			forcePushAfterRestore = false;
			string message = PreferencesLocalization.FormatCurrent(
				"{0} will undo commit(s) that have been pushed to remote. Force push to remote too?",
				opLabel);
			// 自定义 MessageBoxWindow 只有两键，YesNoCancel 拆成两步：
			// 第一步确认是否继续 Undo（原 Cancel = 中止）；
			bool proceed = new MessageBoxWindow(opLabel, message, "Continue", "Cancel", showCancelButton: true, showWarningIcon: true).ShowDialog().GetValueOrDefault();
			if (!proceed)
			{
				return false;
			}
			// 第二步选择是否连远端一起强制推送（原 No = 仅本地 Undo）。
			forcePushAfterRestore = new MessageBoxWindow(opLabel, message, "Force push", "Local only", showCancelButton: true, showWarningIcon: true).ShowDialog().GetValueOrDefault();
			return true;
		}

		/// <summary>
		/// P3.2：对当前分支执行 force push（--force-with-lease）。
		/// 依赖当前分支的 upstream 配置。失败时返回 Failure。
		/// </summary>
		private GitCommandResult ForcePushCurrentBranch(JobMonitor monitor)
		{
			try
			{
				GitCommand gitCommand = new GitCommand(App.OverrideCredentialHelperBt, "-c", "push.default=upstream", "push", "--force-with-lease", "--verbose", "--progress");
				GitRequestResult r = new GitRequest(GitModule).Command(gitCommand).Execute(monitor);
				if (!r.Success)
				{
					return GitCommandResult.Failure(r.ToGitCommandError());
				}
				return GitCommandResult.Success();
			}
			catch (System.Exception ex)
			{
				return GitCommandResult.Failure(new GitCommandError.CallbackUnknownError(ex.Message));
			}
		}

		/// <summary>Job 内失败时在 UI 线程弹错误窗并刷新 Undo/Redo 状态。</summary>
		private void ShowRestoreFailureAsync(GitCommandError error)
		{
			base.Dispatcher.Post(delegate
			{
				new ErrorWindow(this, error).ShowDialog();
				RaiseUndoRedoStateChanged();
			});
		}

	}
}
