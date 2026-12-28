using System;
using ForkPlus.UI.WpfCompat;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Markup;
using Avalonia.Media;
using ForkPlus.Biturbo;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Commands.LeanBranching;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.CustomCommands;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Accounts.AiServices;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.Helpers;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class SidebarUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		private class ReferenceByTypeThenByTitleComparer : IComparer<ForkPlus.Git.Reference>
		{
			public int Compare(ForkPlus.Git.Reference l, ForkPlus.Git.Reference r)
			{
				return NaturalStringComparer.Instance.Compare(l.Name, r.Name);
			}
		}

		private class ReferenceByTypeThenByTitleBackwardComparer : IComparer<ForkPlus.Git.Reference>
		{
			public int Compare(ForkPlus.Git.Reference l, ForkPlus.Git.Reference r)
			{
				return -1 * NaturalStringComparer.Instance.Compare(l.Name, r.Name);
			}
		}

		private class ReferenceByTypeThenByDateComparer : IComparer<ForkPlus.Git.Reference>
		{
			public int Compare(ForkPlus.Git.Reference l, ForkPlus.Git.Reference r)
			{
				return -1 * l.CommitterDate.CompareTo(r.CommitterDate);
			}
		}

		private static readonly ReferenceEqualityComparer _referenceComparer = new ReferenceEqualityComparer();

		private static readonly RemoteEqualityComparer _remoteComparer = new RemoteEqualityComparer();

		private readonly FolderSidebarItem _root;

		private readonly SidebarGroupItem _pinned;

		private readonly SidebarGroupItem _branches;

		private readonly SidebarGroupItem _remotes;

		private readonly SidebarGroupItem _tags;

		private readonly SidebarGroupItem _stashes;

		private readonly SidebarGroupItem _submodules;

		private readonly SidebarGroupItem _worktrees;

		private readonly DelayedAction<string> _refreshFilterAction;

		private bool _updateRepositoryDataInProgress;

		private bool _shouldExpandWorktrees;

		private bool _selectionInProgress;

		private RepositoryData _repositoryData = RepositoryData.Empty;

		private LocalBranch[] _oldLocalBranches;

		private Tag[] _oldTags;

		private bool _oldTruncateStashes = true;

		private List<string> _nonTruncatedItems = new List<string>();

		[Null]
		private Popup _aiPopup;

		private bool _initialized;

		public RepositoryUserControl RepositoryUserControl { get; private set; }

		public SidebarUserControl()
		{
			InitializeComponent();
			Preferences.PreferencesLocalization.PreserveText(RepositoryParentNameTextBlock, ChangesCount);
			SidebarTreeView.AllowDragDrop = true;
			SidebarTreeView.RememberExpandedItems = true;
			// 修复（2026-09-30，"子仓侧边栏的父仓名点击无反应"）：WPF 原版 RepositoryParentNameTextBlock
			// 内嵌 Hyperlink，RequestNavigate="RepositoryParentNameTextBlock_RequestNavigate" 点击跳转父仓库；
			// 迁移后为纯 TextBlock，处理器孤儿化。改为指针按下直接触发（仅在有父仓、文本非空时），
			// 并给手型光标作可点击提示。
			RepositoryParentNameTextBlock.PointerPressed += delegate(object s, global::Avalonia.Input.PointerPressedEventArgs e)
			{
				if (e.GetCurrentPoint(RepositoryParentNameTextBlock).Properties.IsLeftButtonPressed
					&& RepositoryParentNameTextBlock.Text.Length > 0)
				{
					RepositoryParentNameTextBlock_RequestNavigate(RepositoryParentNameTextBlock, new RequestNavigateEventArgs());
					e.Handled = true;
				}
			};
			RepositoryParentNameTextBlock.Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand);
			_root = new FolderSidebarItem("", null, this);
			_pinned = CreateSidebarGroupItem(SidebarGroupItem.Group.Pinned);
			_branches = CreateSidebarGroupItem(SidebarGroupItem.Group.Branches);
			_remotes = CreateSidebarGroupItem(SidebarGroupItem.Group.Remotes);
			_tags = CreateSidebarGroupItem(SidebarGroupItem.Group.Tags);
			_stashes = CreateSidebarGroupItem(SidebarGroupItem.Group.Stashes);
			_submodules = CreateSidebarGroupItem(SidebarGroupItem.Group.Submodules);
			_worktrees = CreateSidebarGroupItem(SidebarGroupItem.Group.Worktrees);
			_root.Children.Add(_branches);
			_root.Children.Add(_remotes);
			_root.Children.Add(_tags);
			_root.Children.Add(_stashes);
			_root.Children.Add(_submodules);
			_refreshFilterAction = new DelayedAction<string>(UpdateFilter, 0.1);
		}

		public void Initialize(RepositoryUserControl repositoryUserControl)
		{
			RepositoryUserControl = repositoryUserControl;
			SidebarTreeView.RootItem = _root;
			SearchTabItem.Initialize(repositoryUserControl);
			ServiceTabItem.Initialize(repositoryUserControl);
			WeakEventManager<NotificationCenter, EventArgs>.AddHandler(NotificationCenter.Current, "ReferenceSortOrderChanged", ReferenceSortOrderChanged);
			SidebarTreeView.ContextRequested += (_, e) => e.Handled = true;
			SidebarTreeView.AddHandler(global::Avalonia.Input.InputElement.PointerPressedEvent, new EventHandler<global::Avalonia.Input.PointerPressedEventArgs>(SidebarTreeView_ContextMenuPointerPressed), global::Avalonia.Interactivity.RoutingStrategies.Tunnel | global::Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
			SidebarTreeView.AddHandler(global::Avalonia.Controls.Button.ClickEvent, new EventHandler<RoutedEventArgs>(SidebarTreeView_ButtonClick)); // Migration note：ButtonBase 在 Primitives 命名空间。
			SidebarTreeView.SelectionChanged += SidebarTreeView_SelectionChanged;
			SidebarTreeView.PointerPressed += SidebarTreeView_MouseDown;
			SidebarTreeView.DoubleTapped += SidebarTreeView_MouseDoubleClick;
			SidebarTreeView.AddHandler(global::Avalonia.Input.InputElement.KeyDownEvent,delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.F && Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.LeftShift))
				{
					FilterTextBox.FocusAndSelectAllText();
					e.Handled = true;
				}
				else if (e.Key == Key.Escape)
				{
					FilterTextBox.Clear();
					e.Handled = true;
				}
			},global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
			InitializeKeyBindings();
			FilterTextBox.FilterRequestChanged += delegate
			{
				_refreshFilterAction.InvokeWithDelay(FilterTextBox.FilterRequest);
			};
			_initialized = true;
		}

		private void SidebarTreeView_ButtonClick(object sender, RoutedEventArgs e)
		{
			if (e.Source is not Button button)
			{
				return;
			}
			switch (button.Name)
			{
			case "PinButton":
				PinButton_Click(button, e);
				e.Handled = true;
				break;
			case "FilterButton":
				FilterButton_Click(button, e);
				e.Handled = true;
				break;
			case "HideButton":
				HideButton_Click(button, e);
				e.Handled = true;
				break;
			default:
				// 修复（2026-09-10，"标签过多时'显示所有标签'点击无反应"）：
				// TruncateSidebarItem 的 DataTemplate 用 HyperlinkButton 承载超链接，但未设 x:Name，
				// 也未接 RequestNavigate（迁移期丢失 WPF Hyperlink.RequestNavigate 接线）→ 单击无响应。
				// 这里按 DataContext 识别：单击切换该分组的截断状态（显示全部/收起），对齐 WPF 原版。
				// 同一 TruncateSidebarItem 类型同时用于 Branches/Tags/Stashes，一处修复覆盖三者。
				if (button.DataContext is TruncateSidebarItem { Parent: FolderSidebarItem parent })
				{
					ToggleTruncate(parent);
					e.Handled = true;
				}
				break;
			}
		}

		public void RefreshTitle()
		{
			string repositoryName = RepositoryUserControl.RepositoryName;
			string text = RepositoryUserControl.GitModule?.Path ?? "";
			RepositoryNameTextBlock.Value = repositoryName;
			string parentRepositoryName = RepositoryUserControl.ParentRepositoryName;
			if (parentRepositoryName != null)
			{
				string text2 = RepositoryUserControl.GitModule?.ParentRepoPath;
				if (text2 != null)
				{
					RepositoryParentNameTextBlock.Text = parentRepositoryName + ": ";
					global::Avalonia.Controls.ToolTip.SetTip(RepositoryParentNameTextBlock,parentRepositoryName + "\n" + text2);
					global::Avalonia.Controls.ToolTip.SetTip(RepositoryNameTextBlock,parentRepositoryName + ": " + repositoryName + "\n" + text);
					return;
				}
			}
			RepositoryParentNameTextBlock.Text = "";
			global::Avalonia.Controls.ToolTip.SetTip(RepositoryParentNameTextBlock,"");
			global::Avalonia.Controls.ToolTip.SetTip(RepositoryNameTextBlock,repositoryName + "\n" + text);
		}

		public void ApplyLocalization()
		{
			string language = ForkPlusSettings.Default.UiLanguage;
			global::Avalonia.Controls.ToolTip.SetTip(RepositorySettingsDropdownButton,Preferences.PreferencesLocalization.Translate("Repository Settings", language));
			FilterTextBox.Placeholder = Preferences.PreferencesLocalization.Translate("Filter", language);
			AllCommitsTextBlock.Text = Preferences.PreferencesLocalization.Translate("All Commits", language);
			ChangesTextBlock.Text = Preferences.PreferencesLocalization.Translate("Local Changes", language);
			BranchesRadioButton.Tag = Preferences.PreferencesLocalization.Translate("Branches", language);
			SearchRadioButton.Tag = Preferences.PreferencesLocalization.Translate("Search", language);
			global::Avalonia.Controls.ToolTip.SetTip(BranchesRadioButton,Preferences.PreferencesLocalization.Translate("Branches", language));
			global::Avalonia.Controls.ToolTip.SetTip(SearchRadioButton,Preferences.PreferencesLocalization.Translate("Search Commits", language));
			global::Avalonia.Controls.ToolTip.SetTip(ServiceRadioButton,Preferences.PreferencesLocalization.Translate("Pull Requests", language));
			SearchTabItem.ApplyLocalization();
			_pinned.RefreshTitle();
			_branches.RefreshTitle();
			_remotes.RefreshTitle();
			_tags.RefreshTitle();
			_stashes.RefreshTitle();
			_submodules.RefreshTitle();
			_worktrees.RefreshTitle();
			ApplyReferenceItemLocalization(_root.Children);
			if (RepositoryUserControl?.RepositoryStatus != null)
			{
				UpdateRepositoryStatus(RepositoryUserControl.RepositoryStatus);
			}
		}

		private static void ApplyReferenceItemLocalization(MultiselectionTreeViewItemCollection items)
		{
			foreach (MultiselectionTreeViewItem item in items)
			{
				if (item is ReferenceSidebarItem referenceSidebarItem)
				{
					referenceSidebarItem.ApplyLocalization();
				}
				if (item is FilterableRemoteSidebarItem filterableRemoteSidebarItem)
				{
					filterableRemoteSidebarItem.ApplyLocalization();
				}
				if (item is FilterableFolderSidebarItem filterableFolderSidebarItem)
				{
					filterableFolderSidebarItem.ApplyLocalization();
				}
				ApplyReferenceItemLocalization(item.Children);
			}
		}

		public void SetRepositoryViewMode(RepositoryViewMode viewMode)
		{
			switch (viewMode)
			{
			case RepositoryViewMode.RevisionViewMode:
				AllCommitsRadioButton.IsChecked = true;
				break;
			case RepositoryViewMode.CommitViewMode:
				ChangesRadioButton.IsChecked = true;
				break;
			default:
				throw new CannotReachHereException();
			}
		}

		public void ActivateRepositoryTab()
		{
			BranchesTabItem.IsSelected = true;
		}

		public void ActivateSearchTab()
		{
			SearchTabItem.IsSelected = true;
			SearchTabItem.OnActivated();
		}

		public void UpdateRepositoryData(RepositoryData repositoryData)
		{
			Reload(repositoryData, forceRefresh: false, SidebarTreeView.FilterString);
		}

		public void UpdateRepositoryStatus(RepositoryStatus repositoryStatus)
		{
			Submodule[] dirtySubmodules = repositoryStatus.ChangedFiles.CompactMap((ChangedFile x) => (x as SubmoduleChangedFile)?.Submodule);
			UpdateChangedSubmodules(_submodules, dirtySubmodules);
			int filesCount = repositoryStatus.FilesCount;
			ChangesTextBlock.Text = Preferences.PreferencesLocalization.Current("Local Changes");
			ChangesCountBadge.IsVisible = filesCount > 0;
			ChangesCount.Text = filesCount.ToString();
		}

		public void OnDirectoryItemIsExpandedChanged()
		{
			if (_initialized && string.IsNullOrEmpty(SidebarTreeView.FilterString) && !_updateRepositoryDataInProgress)
			{
				GitModule gitModule = RepositoryUserControl.GitModule;
				if (gitModule != null)
				{
					gitModule.Settings.ExpandedSidebarItems = SidebarTreeView.GetExpandedItems();
					gitModule.Settings.Save();
					_shouldExpandWorktrees = false;
				}
			}
		}

		public void RevealActiveBranch()
		{
			if (!BranchesTabItem.IsSelected)
			{
				ActivateRepositoryTab();
			}
			LocalBranchSidebarItem localBranchSidebarItem = FindActiveBranchItem(_pinned);
			if (localBranchSidebarItem != null)
			{
				SidebarTreeView.ScrollIntoView(localBranchSidebarItem);
				return;
			}
			LocalBranchSidebarItem localBranchSidebarItem2 = FindActiveBranchItem(_branches);
			if (localBranchSidebarItem2 != null)
			{
				SidebarTreeView.ScrollIntoView(localBranchSidebarItem2);
			}
		}

		private void ToggleTruncate(FolderSidebarItem section)
		{
			if (_nonTruncatedItems.Contains(section.Title))
			{
				_nonTruncatedItems.Remove(section.Title);
			}
			else
			{
				_nonTruncatedItems.Add(section.Title);
			}
			Reload(_repositoryData, forceRefresh: true, SidebarTreeView.FilterString);
			// 修复（2026-09-10，"显示更少后滚动条偶尔仍卡在底部"）：改用 EnsureScrollToTop——
			// DispatcherTimer 每帧重试强制 offset 归零，直到稳定，覆盖虚拟化延迟 realize / extent
			// 异步更新等时序，比原先单次延迟 Post 更强力。无需调用方自行延迟。
			SidebarTreeView.EnsureScrollToTop();
		}

		private void TruncateSidebarItem_RequestNavigate(object sender, RequestNavigateEventArgs e)
		{
			// Migration note：WPF FrameworkContentElement → Avalonia Control（HyperlinkButton 承载内联超链接）。
			if ((sender as global::Avalonia.Controls.Control)?.DataContext is TruncateSidebarItem { Parent: FolderSidebarItem parent })
			{
				ToggleTruncate(parent);
			}
		}

		private void PinButton_Click(object sender, RoutedEventArgs e)
		{
			GitModule gitModule = RepositoryUserControl.GitModule;
			if (gitModule != null && (sender as Button)?.Parent<Grid>()?.DataContext is ReferenceSidebarItem referenceSidebarItem)
			{
				if (!referenceSidebarItem.Pinned)
				{
					RepositoryUserControl.Commands.AddReferenceStar.Execute(gitModule, _repositoryData.References.Items, referenceSidebarItem.Reference);
				}
				else
				{
					RepositoryUserControl.Commands.RemoveReferenceStar.Execute(gitModule, _repositoryData.References.Items, referenceSidebarItem.Reference);
				}
			}
		}

		private void FilterButton_Click(object sender, RoutedEventArgs e)
		{
			bool isCtrlDown = KeyboardHelper.IsCtrlDown;
			if (((sender as Button)?.Parent as Grid).DataContext is FilterableRemoteSidebarItem filterableRemoteSidebarItem)
			{
				ReferenceFilterState filterStatus = ((filterableRemoteSidebarItem.FilterState != ReferenceFilterState.Filter) ? ReferenceFilterState.Filter : ReferenceFilterState.None);
				string[] patterns = new string[1] { filterableRemoteSidebarItem.FullReference };
				RepositoryUserControl.Commands.UpdateReferenceFilter.SetFilterState(RepositoryUserControl, patterns, filterStatus, isCtrlDown);
			}
			else if (((sender as Button)?.Parent as Grid).DataContext is FilterableFolderSidebarItem filterableFolderSidebarItem)
			{
				ReferenceFilterState filterStatus2 = ((filterableFolderSidebarItem.FilterState != ReferenceFilterState.Filter) ? ReferenceFilterState.Filter : ReferenceFilterState.None);
				List<string> list = new List<string>();
				list.Add(filterableFolderSidebarItem.FullReference);
				if (filterableFolderSidebarItem.FullReference.StartsWith("refs/heads/"))
				{
					Remote[] items = _repositoryData.Remotes.Items;
					foreach (Remote remote in items)
					{
						string item = filterableFolderSidebarItem.FullReference.Replace("refs/heads/", "refs/remotes/" + remote.Name + "/");
						list.Add(item);
					}
				}
				RepositoryUserControl.Commands.UpdateReferenceFilter.SetFilterState(RepositoryUserControl, list.ToArray(), filterStatus2, isCtrlDown);
			}
			else if (((sender as Button)?.Parent as Grid).DataContext is ReferenceSidebarItem referenceSidebarItem)
			{
				ReferenceFilterState filterStatus3 = ((referenceSidebarItem.FilterState != ReferenceFilterState.Filter) ? ReferenceFilterState.Filter : ReferenceFilterState.None);
				RepositoryUserControl.Commands.UpdateReferenceFilter.SetFilterState(RepositoryUserControl, referenceSidebarItem.Reference, filterStatus3, isCtrlDown);
			}
		}

		private void HideButton_Click(object sender, RoutedEventArgs e)
		{
			bool isCtrlDown = KeyboardHelper.IsCtrlDown;
			if (((sender as Button)?.Parent as Grid).DataContext is FilterableRemoteSidebarItem filterableRemoteSidebarItem)
			{
				ReferenceFilterState filterStatus = ((filterableRemoteSidebarItem.FilterState != ReferenceFilterState.Hide) ? ReferenceFilterState.Hide : ReferenceFilterState.None);
				string[] patterns = new string[1] { filterableRemoteSidebarItem.FullReference };
				RepositoryUserControl.Commands.UpdateReferenceFilter.SetFilterState(RepositoryUserControl, patterns, filterStatus, isCtrlDown);
			}
			else if (((sender as Button)?.Parent as Grid).DataContext is FilterableFolderSidebarItem filterableFolderSidebarItem)
			{
				ReferenceFilterState filterStatus2 = ((filterableFolderSidebarItem.FilterState != ReferenceFilterState.Hide) ? ReferenceFilterState.Hide : ReferenceFilterState.None);
				List<string> list = new List<string>();
				list.Add(filterableFolderSidebarItem.FullReference);
				if (filterableFolderSidebarItem.FullReference.StartsWith("refs/heads/"))
				{
					Remote[] items = _repositoryData.Remotes.Items;
					foreach (Remote remote in items)
					{
						string item = filterableFolderSidebarItem.FullReference.Replace("refs/heads/", "refs/remotes/" + remote.Name + "/");
						list.Add(item);
					}
				}
				RepositoryUserControl.Commands.UpdateReferenceFilter.SetFilterState(RepositoryUserControl, list.ToArray(), filterStatus2, isCtrlDown);
			}
			else if (((sender as Button)?.Parent as Grid).DataContext is ReferenceSidebarItem referenceSidebarItem)
			{
				ReferenceFilterState filterStatus3 = ((referenceSidebarItem.FilterState != ReferenceFilterState.Hide) ? ReferenceFilterState.Hide : ReferenceFilterState.None);
				RepositoryUserControl.Commands.UpdateReferenceFilter.SetFilterState(RepositoryUserControl, referenceSidebarItem.Reference, filterStatus3, isCtrlDown);
			}
		}

		private void RepositorySettingsDropdownButtonContextMenu_Opened(object sender, RoutedEventArgs e)
		{
			GitModule gitModule = RepositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			bool flag = gitModule.Type == ModuleType.Submodule || gitModule.Type == ModuleType.Worktree;
			ContextMenu obj = sender as ContextMenu;
			obj.Items.Clear();
			MenuItem menuItem = new MenuItem();
			menuItem.Header = Preferences.PreferencesLocalization.Current("Rename Repository");
			menuItem.IsEnabled = !flag;
			menuItem.Click += delegate
			{
				// 等菜单先关闭，再进入内联编辑，避免 ContextMenu 收焦点把编辑框立刻关掉。
				Dispatcher.UIThread.Post(delegate
				{
					RepositoryNameTextBlock.ShowEditor(RepositoryUserControl.RepositoryName, delegate(bool success, string newName)
					{
						if (success)
						{
							RenameRepository(newName);
						}
					});
				}, DispatcherPriority.Background);
			};
			obj.Items.Add(menuItem);
			obj.Items.Add(new Separator());
			obj.Items.Add(RepositoryUserControl.Commands.ShowRepositorySettingsWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowRepositorySettingsWindow.Execute(gitModule, _repositoryData);
			}));
		}

		private void RenameRepository(string newName)
		{
			string text = RepositoryUserControl?.GitModule.Path;
			if (text != null)
			{
				string normalizedPath = PathHelper.Normalize(text);
				RepositoryManager.Instance.RenameRepository(normalizedPath, newName);
				NotificationCenter.Current.RaiseRepositoryNameChanged(this, normalizedPath);
				RepositoryManager.Instance.Save();
			}
		}

		private void AllCommits_Selected(object sender, RoutedEventArgs e)
		{
			MainWindow.Commands.ActivateRevisionList.Execute();
		}

		private void Changes_Selected(object sender, RoutedEventArgs e)
		{
			MainWindow.Commands.ActivateCommitView.Execute();
		}

		public void ShowDropContextMenu(ForkPlus.Git.Reference target, Branch sourceBranch)
		{
			RepositoryUserControl repositoryUserControl = RepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = RepositoryUserControl.GitModule;
			if (gitModule != null)
			{
				if (target is LocalBranch destinationBranch)
				{
					SidebarTreeView.ContextMenu.RenderTransform = // Migration note: LayoutTransform→RenderTransform 布局语义近似
global::ForkPlus.UI.Theme.LayoutScaleTransform;
					SidebarTreeView.ContextMenu.SetItems(CreateLocalBranchDropContextMenuItems(repositoryUserControl, gitModule, destinationBranch, sourceBranch));
					SidebarTreeView.ContextMenu.Open();
				}
				else if (target is RemoteBranch destinationBranch2 && sourceBranch is LocalBranch sourceBranch2)
				{
					SidebarTreeView.ContextMenu.RenderTransform = // Migration note: LayoutTransform→RenderTransform 布局语义近似
global::ForkPlus.UI.Theme.LayoutScaleTransform;
					SidebarTreeView.ContextMenu.SetItems(CreateRemoteBranchDropContextMenuItems(repositoryUserControl, gitModule, destinationBranch2, sourceBranch2));
					SidebarTreeView.ContextMenu.Open();
				}
			}
		}

		private static SidebarItem[] ClickedItems(MultiselectionTreeView treeView)
		{
			if (!(treeView.LastClickedItem is SidebarItem sidebarItem))
			{
				return new SidebarItem[0];
			}
			if (treeView.SelectedItems.Contains(sidebarItem))
			{
				return treeView.SelectedItems.CompactMap((object x) => x as SidebarItem);
			}
			return new SidebarItem[1] { sidebarItem };
		}

		private void InitializeKeyBindings()
		{
			SidebarTreeView.AddCommandBinding(RepositoryUserControl.Commands.ShowRenameLocalBranchWindow.CreateShortcutCommandBinding(delegate
			{
				GitModule gitModule2 = RepositoryUserControl.GitModule;
				if (gitModule2 != null && SidebarTreeView.SelectedItems.Count == 1 && SidebarTreeView.SelectedItems[0] is LocalBranchSidebarItem { Reference: LocalBranch reference })
				{
					RepositoryUserControl.Commands.ShowRenameLocalBranchWindow.Execute(RepositoryUserControl, gitModule2, _repositoryData.References, reference);
				}
			}));
			SidebarTreeView.AddCommandBinding(RepositoryUserControl.Commands.RemoveReferenceCommand.CreateShortcutCommandBinding(delegate
			{
				if (RepositoryUserControl.GitModule != null)
				{
					SidebarItem[] array3 = SidebarTreeView.SelectedItems.CompactMap((object x) => x as SidebarItem);
					if (array3.Length != 0)
					{
						if (array3.All((SidebarItem x) => x is StashSidebarItem))
						{
							StashRevision[] stashes = array3.CompactMap((SidebarItem x) => (x as StashSidebarItem)?.Stash);
							RepositoryUserControl.Commands.ShowRemoveStashWindow.Execute(RepositoryUserControl, stashes);
						}
						else
						{
							ForkPlus.Git.Reference[] source = array3.CompactMap((SidebarItem x) => (x as ReferenceSidebarItem)?.Reference);
							if (source.All((ForkPlus.Git.Reference x) => x is LocalBranch))
							{
								LocalBranch[] branches = source.Map((ForkPlus.Git.Reference x) => x as LocalBranch);
								RepositoryUserControl.Commands.ShowRemoveLocalBranchWindow.Execute(RepositoryUserControl, branches);
							}
							else if (source.All((ForkPlus.Git.Reference x) => x is RemoteBranch))
							{
								RemoteBranch[] branches2 = source.Map((ForkPlus.Git.Reference x) => x as RemoteBranch);
								RepositoryUserControl.Commands.ShowRemoveRemoteBranchWindow.Execute(RepositoryUserControl, branches2);
							}
							else if (source.All((ForkPlus.Git.Reference x) => x is Tag))
							{
								Tag[] tags = source.Map((ForkPlus.Git.Reference x) => x as Tag);
								RepositoryUserControl.Commands.ShowRemoveTagWindow.Execute(RepositoryUserControl, tags);
							}
						}
					}
				}
			}));
			SidebarTreeView.AddCommandBinding(RepositoryUserControl.Commands.CopyFilePaths.CreateShortcutCommandBinding(delegate
			{
				SubmoduleSidebarItem[] array2 = SidebarTreeView.SelectedItems.CompactMap((object x) => x as SubmoduleSidebarItem);
				if (array2.Length != 0)
				{
					RepositoryUserControl.Commands.CopyFilePaths.Execute(array2.Map((SubmoduleSidebarItem x) => x.Submodule.Path));
				}
			}));
			SidebarTreeView.AddCommandBinding(RepositoryUserControl.Commands.CopyAbsoluteFilePaths.CreateShortcutCommandBinding(delegate
			{
				GitModule gitModule = RepositoryUserControl.GitModule;
				if (gitModule != null)
				{
					SubmoduleSidebarItem[] array = SidebarTreeView.SelectedItems.CompactMap((object x) => x as SubmoduleSidebarItem);
					if (array.Length != 0)
					{
						RepositoryUserControl.Commands.CopyAbsoluteFilePaths.Execute(gitModule, array.Map((SubmoduleSidebarItem x) => x.Submodule.Path));
					}
				}
			}));
		}

		private static void UpdateChangedSubmodules(FolderSidebarItem parent, Submodule[] dirtySubmodules)
		{
			foreach (MultiselectionTreeViewItem child in parent.Children)
			{
				SubmoduleSidebarItem submoduleSidebarItem = child as SubmoduleSidebarItem;
				if (submoduleSidebarItem != null)
				{
					submoduleSidebarItem.IsDirty = dirtySubmodules.ContainsItem((Submodule x) => x == submoduleSidebarItem.Submodule);
				}
				else if (child is FolderSidebarItem parent2)
				{
					UpdateChangedSubmodules(parent2, dirtySubmodules);
				}
			}
		}

		private void SidebarTreeView_ContextMenuOpening(object sender, global::Avalonia.Input.ContextRequestedEventArgs e)
		{
			if (!TrySelectContextMenuTarget(e) || !SetSidebarTreeViewContextMenuItems())
			{
				e.Handled = true;
				SidebarTreeView.ContextMenu.Close();
			}
		}

		private void SidebarTreeView_ContextMenuPointerPressed(object sender, global::Avalonia.Input.PointerPressedEventArgs e)
		{
			if (!IsRightButtonPress(e))
			{
				return;
			}

			e.Handled = true;
			SidebarTreeView.ContextMenu?.Close();
			if (!TrySelectContextMenuTarget(e.Source, e.GetPosition(SidebarTreeView)))
			{
				SidebarTreeView.ContextMenu?.Close();
				return;
			}
			// 修复（2026-09-10，"右键'显示所有标签/分支/贮藏'出现空菜单（一个小点）"）：
			// 上一版只 ContextMenu.Close() 不够——Avalonia 的 ContextMenu 在右键释放时经
			// ContextRequested 自动打开（其内部处理器先于本类的 (_,e)=>e.Handled=true 抑制处理器
			// 注册），Close 后仍被原生路径重新打开成空菜单（一个小点）。复用 Stashes 组同款
			// SuppressNativeSidebarContextMenuForCurrentInput：清项 + Close + 临时把
			// SidebarTreeView.ContextMenu 置 null（让 ContextRequested 找不到菜单可开），
			// 下一帧再还原引用，彻底杜绝空菜单闪现。对齐 WPF 原版（超链接无右键菜单）。
			if (SidebarTreeView.LastClickedItem is TruncateSidebarItem)
			{
				SuppressNativeSidebarContextMenuForCurrentInput();
				return;
			}
			if (IsStashesContextMenuTarget())
			{
				SuppressNativeSidebarContextMenuForCurrentInput();
				return;
			}
			if (!SetSidebarTreeViewContextMenuItems())
			{
				SidebarTreeView.ContextMenu?.Close();
				return;
			}
			global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AttachAutoDismiss(SidebarTreeView.ContextMenu, SidebarTreeView);
			SidebarTreeView.ContextMenu.Open();
		}

		private bool IsStashesContextMenuTarget()
		{
			// v4.0.1 修复：右键屏蔽范围只保留"Stashes"组标题本身（组标题不需要右键菜单），
			// 具体的 StashSidebarItem 不再被屏蔽，改走 SetSidebarTreeViewContextMenuItems
			// 里的 CreateStashContextMenuItems 生成 Apply/Rename/Delete 菜单（对齐 WPF 原版）。
			return SidebarTreeView.LastClickedItem == _stashes;
		}

		private void SuppressNativeSidebarContextMenuForCurrentInput()
		{
			ContextMenu contextMenu = SidebarTreeView.ContextMenu;
			if (contextMenu == null)
			{
				return;
			}
			contextMenu.Items.Clear();
			contextMenu.Close();
			SidebarTreeView.ContextMenu = null;
			Dispatcher.UIThread.Post(delegate
			{
				if (SidebarTreeView.ContextMenu == null)
				{
					SidebarTreeView.ContextMenu = contextMenu;
				}
			}, DispatcherPriority.Background);
		}

		private bool SetSidebarTreeViewContextMenuItems()
		{
			SidebarTreeView.ContextMenu.Items.Clear();
			RepositoryUserControl repositoryUserControl = RepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return false;
			}
			GitModule gitModule = RepositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return false;
			}
			CommitGraphCache commitGraphCache = RepositoryUserControl.CommitGraphCache;
			if (commitGraphCache == null)
			{
				return false;
			}
			SubmodulesToUpdate submodulesToUpdate = RepositoryUserControl.SubmodulesToUpdate();
			SidebarItem[] source = ClickedItems(SidebarTreeView);
			SidebarItem sidebarItem = source.FirstItem();
			if (sidebarItem == null)
			{
				return false;
			}
			if (sidebarItem is ReferenceSidebarItem)
			{
				ForkPlus.Git.Reference[] source2 = source.CompactMap((SidebarItem x) => (x as ReferenceSidebarItem)?.Reference);
				Remote[] remotes = _repositoryData.Remotes.Items.ToSortedArray(Remote.ComparerIgnoreCaseNumeric);
				LocalBranch activeBranch = _repositoryData.References.ActiveBranch;
				if (source2.All((ForkPlus.Git.Reference x) => x is LocalBranch))
				{
					LocalBranch[] branches = source2.Map((ForkPlus.Git.Reference x) => x as LocalBranch);
					SidebarTreeView.ContextMenu.SetItems(CreateLocalBranchContextMenuItems(repositoryUserControl, gitModule, _repositoryData, branches, activeBranch, remotes, sidebarItem, commitGraphCache));
				}
				else if (source2.All((ForkPlus.Git.Reference x) => x is RemoteBranch))
				{
					RemoteBranch[] branches2 = source2.Map((ForkPlus.Git.Reference x) => x as RemoteBranch);
					SidebarTreeView.ContextMenu.SetItems(CreateRemoteBranchContextMenuItems(repositoryUserControl, gitModule, _repositoryData, branches2, activeBranch, sidebarItem, commitGraphCache));
				}
				else if (source2.All((ForkPlus.Git.Reference x) => x is Tag))
				{
					Tag[] tags = source2.Map((ForkPlus.Git.Reference x) => x as Tag);
					SidebarTreeView.ContextMenu.SetItems(CreateTagContextMenuItems(repositoryUserControl, gitModule, _repositoryData, tags, activeBranch));
				}
				else
				{
					Log.Warn("Unknown reference type in menu item");
					return false;
				}
			}
			else if (sidebarItem is StashSidebarItem)
			{
				// v4.0.1 修复：具体贮藏项补回右键菜单（WPF 原版行为）。
				// 单选：Apply.../Rename.../Delete...；多选：Delete N Stashes...
				if (source.All((SidebarItem x) => x is StashSidebarItem))
				{
					StashRevision[] stashes = source.CompactMap((SidebarItem x) => (x as StashSidebarItem)?.Stash);
					SidebarTreeView.ContextMenu.SetItems(CreateStashContextMenuItems(repositoryUserControl, stashes));
				}
				else
				{
					return false;
				}
			}
			else if (sidebarItem is RemoteSidebarItem remoteSidebarItem)
			{
				SidebarTreeView.ContextMenu.SetItems(CreateRemoteSidebarItemMenuItems(repositoryUserControl, gitModule, remoteSidebarItem.Remote));
			}
			else if (sidebarItem is SubmoduleSidebarItem)
			{
				Submodule[] submodules = source.CompactMap((SidebarItem x) => (x as SubmoduleSidebarItem)?.Submodule);
				SidebarTreeView.ContextMenu.SetItems(CreateSubmoduleSidebarItemMenuItems(repositoryUserControl, gitModule, submodules, submodulesToUpdate));
			}
			else if (sidebarItem is WorktreeSidebarItem)
			{
				Worktree[] worktrees = source.CompactMap((SidebarItem x) => x as WorktreeSidebarItem).Map((WorktreeSidebarItem x) => x.Worktree);
				SidebarTreeView.ContextMenu.SetItems(CreateWorktreeSidebarItemMenuItems(repositoryUserControl, gitModule, worktrees));
			}
			else if (sidebarItem is MainWorktreeSidebarItem)
			{
				Worktree[] worktrees2 = source.CompactMap((SidebarItem x) => x as MainWorktreeSidebarItem).Map((MainWorktreeSidebarItem x) => x.Worktree);
				SidebarTreeView.ContextMenu.SetItems(CreateWorktreeSidebarItemMenuItems(repositoryUserControl, gitModule, worktrees2));
			}
			else if (sidebarItem is SidebarGroupItem { GroupType: var groupType })
			{
				switch (groupType)
				{
				case SidebarGroupItem.Group.Branches:
					SidebarTreeView.ContextMenu.SetItems(CreateBranchesSidebarItemGroupMenuItems(repositoryUserControl));
					return true;
				case SidebarGroupItem.Group.Tags:
					SidebarTreeView.ContextMenu.SetItems(CreateTagsSidebarItemGroupMenuItems(repositoryUserControl));
					return true;
				case SidebarGroupItem.Group.Remotes:
					SidebarTreeView.ContextMenu.SetItems(CreateRemoteSidebarItemGroupMenuItems(repositoryUserControl, gitModule));
					return true;
				case SidebarGroupItem.Group.Submodules:
					SidebarTreeView.ContextMenu.SetItems(CreateSubmoduleSidebarItemGroupMenuItems(repositoryUserControl, gitModule, _repositoryData.Submodules.Items, submodulesToUpdate));
					return true;
				case SidebarGroupItem.Group.Worktrees:
					SidebarTreeView.ContextMenu.SetItems(CreateWorktreesSidebarItemGroupMenuItems(repositoryUserControl));
					return true;
				}
				Log.Warn("Unknown sidebar group type in menu item");
				return false;
			}
			else
			{
				return false;
			}
			return SidebarTreeView.ContextMenu.Items.Count > 0;
		}

		private bool TrySelectContextMenuTarget(global::Avalonia.Input.ContextRequestedEventArgs e)
		{
			Point point;
			return TrySelectContextMenuTarget(e.Source, e.TryGetPosition(SidebarTreeView, out point) ? point : (Point?)null);
		}

		private bool TrySelectContextMenuTarget(object source, Point? position)
		{
			TreeViewControlItem container = null;
			for (global::Avalonia.Visual current = source as global::Avalonia.Visual; current != null; current = global::Avalonia.VisualTree.VisualExtensions.GetVisualParent(current))
			{
				if (current is TreeViewControlItem treeViewControlItem)
				{
					container = treeViewControlItem;
					break;
				}
			}
			if (container == null && position.HasValue)
			{
				container = SidebarTreeView.GetContainerAtPoint<TreeViewControlItem>(position.Value);
			}
			if (container?.Node is not SidebarItem sidebarItem)
			{
				return false;
			}

			SidebarTreeView.LastClickedItem = sidebarItem;
			if (!SidebarTreeView.SelectedItems.Contains(sidebarItem))
			{
				SidebarTreeView.SelectedItems.Clear();
				SidebarTreeView.SelectedItems.Add(sidebarItem);
				SidebarTreeView.SelectedItem = sidebarItem;
			}
			return true;
		}

		private bool IsRightButtonPress(global::Avalonia.Input.PointerPressedEventArgs e)
		{
			global::Avalonia.Input.PointerPointProperties properties = e.GetCurrentPoint(SidebarTreeView).Properties;
			return properties.IsRightButtonPressed || properties.PointerUpdateKind == global::Avalonia.Input.PointerUpdateKind.RightButtonPressed;
		}

		private IEnumerable<Control> CreateBranchesSidebarItemGroupMenuItems(RepositoryUserControl repositoryUserControl)
		{
			yield return RepositoryUserControl.Commands.ShowCreateBranchWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowCreateBranchWindow.Execute(repositoryUserControl, null);
			});
			MenuItem menuItem = new MenuItem();
			menuItem.Header = Preferences.PreferencesLocalization.MenuHeader("Select Stale Local Branches");
			menuItem.Click += delegate
			{
				SelectStaleBranches();
			};
			yield return menuItem;
			yield return new Separator();
			yield return new HeaderMenuItem("Sort Branches:");
			yield return new ToggleMenuItem("Alphabetically", delegate
			{
				ForkPlusSettings.Default.LocalBranchSortOrder = ReferenceSortOrder.Alphabetically;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.LocalBranchSortOrder == ReferenceSortOrder.Alphabetically);
			yield return new ToggleMenuItem("Alphabetically backward", delegate
			{
				ForkPlusSettings.Default.LocalBranchSortOrder = ReferenceSortOrder.AlphabeticallyBackward;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.LocalBranchSortOrder == ReferenceSortOrder.AlphabeticallyBackward);
			yield return new ToggleMenuItem("Recently used", delegate
			{
				ForkPlusSettings.Default.LocalBranchSortOrder = ReferenceSortOrder.RecentlyUsed;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.LocalBranchSortOrder == ReferenceSortOrder.RecentlyUsed);
		}

		private void SelectStaleBranches()
		{
			_selectionInProgress = true;
			SidebarTreeView.SelectedItems.Clear();
			LocalBranchSidebarItem[] array = FindStaleBranchItems(_branches);
			if (array.Length == 0)
			{
				_selectionInProgress = false;
				return;
			}
			LocalBranchSidebarItem[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				foreach (MultiselectionTreeViewItem item in array2[i].Ancestors())
				{
					item.IsExpanded = true;
				}
			}
			for (int j = 0; j < array.Length; j++)
			{
				if (j == array.Length - 1)
				{
					_selectionInProgress = false;
				}
				SidebarTreeView.SelectedItems.Add(array[j]);
			}
			SidebarTreeView.FocusNode(array[0]);
		}

		private static LocalBranchSidebarItem[] FindStaleBranchItems(FolderSidebarItem folder)
		{
			List<LocalBranchSidebarItem> list = new List<LocalBranchSidebarItem>();
			foreach (MultiselectionTreeViewItem child in folder.Children)
			{
				if (child is FolderSidebarItem folder2)
				{
					list.AddRange(FindStaleBranchItems(folder2));
				}
				else if (child is LocalBranchSidebarItem localBranchSidebarItem && localBranchSidebarItem.LocalBranch.UpstreamFullName != null && localBranchSidebarItem.UpstreamStatus.HasValue && !localBranchSidebarItem.UpstreamStatus.Value.IsValid)
				{
					list.Add(localBranchSidebarItem);
				}
			}
			return list.ToArray();
		}

		private IEnumerable<Control> CreateTagsSidebarItemGroupMenuItems(RepositoryUserControl repositoryUserControl)
		{
			yield return RepositoryUserControl.Commands.ShowCreateTagWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowCreateTagWindow.Execute(repositoryUserControl, null);
			});
			yield return new Separator();
			yield return new HeaderMenuItem("Sort Tags:");
			yield return new ToggleMenuItem("Alphabetically", delegate
			{
				ForkPlusSettings.Default.TagSortOrder = ReferenceSortOrder.Alphabetically;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.TagSortOrder == ReferenceSortOrder.Alphabetically);
			yield return new ToggleMenuItem("Alphabetically backward", delegate
			{
				ForkPlusSettings.Default.TagSortOrder = ReferenceSortOrder.AlphabeticallyBackward;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.TagSortOrder == ReferenceSortOrder.AlphabeticallyBackward);
			yield return new ToggleMenuItem("Recently used", delegate
			{
				ForkPlusSettings.Default.TagSortOrder = ReferenceSortOrder.RecentlyUsed;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.TagSortOrder == ReferenceSortOrder.RecentlyUsed);
		}

		private IEnumerable<Control> CreateRemoteSidebarItemGroupMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule)
		{
			yield return RepositoryUserControl.Commands.ShowAddRemoteWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowAddRemoteWindow.Execute(repositoryUserControl, gitModule);
			});
			yield return new Separator();
			yield return new HeaderMenuItem("Sort Branches:");
			yield return new ToggleMenuItem("Alphabetically", delegate
			{
				ForkPlusSettings.Default.RemoteBranchSortOrder = ReferenceSortOrder.Alphabetically;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.RemoteBranchSortOrder == ReferenceSortOrder.Alphabetically);
			yield return new ToggleMenuItem("Alphabetically backward", delegate
			{
				ForkPlusSettings.Default.RemoteBranchSortOrder = ReferenceSortOrder.AlphabeticallyBackward;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.RemoteBranchSortOrder == ReferenceSortOrder.AlphabeticallyBackward);
			yield return new ToggleMenuItem("Recently used", delegate
			{
				ForkPlusSettings.Default.RemoteBranchSortOrder = ReferenceSortOrder.RecentlyUsed;
				NotificationCenter.Current.RaiseReferenceSortOrderChanged(this);
			}, ForkPlusSettings.Default.RemoteBranchSortOrder == ReferenceSortOrder.RecentlyUsed);
		}

		private IEnumerable<Control> CreateRemoteSidebarItemMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, Remote remote)
		{
			List<Control> list = new List<Control>();
			list.Add(MainWindow.Commands.ShowFetchWindow.CreateMenuItem(PreferencesLocalization.FormatCurrent("Fetch '{0}'...", remote.Name), delegate
			{
				MainWindow.Commands.ShowFetchWindow.Execute(repositoryUserControl, gitModule, remote);
			}));
			list.Add(new Separator());
			list.Add(RepositoryUserControl.Commands.ShowEditRemoteWindow.CreateMenuItem(PreferencesLocalization.FormatCurrent("Edit '{0}'...", remote.Name), delegate
			{
				RepositoryUserControl.Commands.ShowEditRemoteWindow.Execute(repositoryUserControl, gitModule, remote);
			}));
			list.Add(RepositoryUserControl.Commands.ShowRemoveRemoteWindow.CreateMenuItem(PreferencesLocalization.FormatCurrent("Delete '{0}'...", remote.Name), delegate
			{
				RepositoryUserControl.Commands.ShowRemoveRemoteWindow.Execute(repositoryUserControl, gitModule, remote);
			}));
			list.Add(new Separator());
			MenuItem menuItem = RepositoryUserControl.Commands.DisableImplicitRemoteFetch.CreateMenuItem(PreferencesLocalization.FormatCurrent("Fetch '{0}' Automatically", remote.Name), delegate
			{
				RepositoryUserControl.Commands.DisableImplicitRemoteFetch.Execute(repositoryUserControl, gitModule, remote, !remote.DisableImplicitFetch);
			});
			menuItem.IsChecked = !remote.DisableImplicitFetch;
			list.Add(menuItem);
			string repositoryWebpageUrl = new RepositoryUrlBuilder(remote).RepositoryWebpageUrl;
			if (repositoryWebpageUrl != null)
			{
				string gitServiceName = remote.RemoteType.FriendlyName();
				if (gitServiceName != null)
				{
					list.Add(new Separator());
					list.Add(MainWindow.Commands.OpenUrl.CreateMenuItem("View on " + gitServiceName, delegate
					{
						MainWindow.Commands.OpenUrl.Execute(repositoryWebpageUrl);
					}));
				}
			}
			list.Add(new Separator());
			list.Add(RepositoryUserControl.Commands.ShowAddRemoteWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowAddRemoteWindow.Execute(repositoryUserControl, gitModule);
			}));
			list.Add(new Separator());
			list.Add(RepositoryUserControl.Commands.CopyRemoteAddress.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.CopyRemoteAddress.Execute(remote?.Url);
			}));
			return list;
		}

		private IEnumerable<Control> CreateLocalBranchContextMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData, LocalBranch[] branches, [Null] LocalBranch activeBranch, Remote[] remotes, SidebarItem sidebarItem, CommitGraphCache commitGraphCache)
		{
			List<Control> list = new List<Control>();
			if (branches.Length == 1)
			{
				LocalBranch branch = branches.FirstItem();
				RemoteBranch upstreamBranch = null;
				string upstreamFullReference = branch.UpstreamFullReference;
				if (upstreamFullReference != null)
				{
					RemoteBranch remoteBranch = IReadOnlyListExtensions.FirstItem(repositoryData.References.RemoteBranches, (RemoteBranch x) => x.FullReference == upstreamFullReference);
					if (remoteBranch != null)
					{
						upstreamBranch = remoteBranch;
					}
				}
				if (repositoryData.Worktrees.WorktreesByFullReference.TryGetValue(branch.FullReference, out Worktree branchWorktree))
				{
					if (!branchWorktree.IsMain)
					{
						list.Add(RepositoryUserControl.Commands.OpenWorktree.CreateMenuItem("Open '" + branchWorktree.FriendlyName + "' Worktree", delegate
						{
							RepositoryUserControl.Commands.OpenWorktree.Execute(repositoryUserControl, gitModule, new Worktree[1] { branchWorktree });
						}));
						list.Add(new Separator());
					}
				}
				else
				{
					list.Add(RepositoryUserControl.Commands.ShowCheckoutBranchWindow.CreateMenuItem("Checkout '" + branch.Name + "'", delegate
					{
						RepositoryUserControl.Commands.ShowCheckoutBranchWindow.Execute(repositoryUserControl, branch);
					}));
					if (repositoryData.Worktrees.IsEnabled)
					{
						list.Add(MainWindow.Commands.ShowCheckoutBranchAsWorktreeWindow.CreateMenuItem("Checkout '" + branch.Name + "' as Worktree...", delegate
						{
							MainWindow.Commands.ShowCheckoutBranchAsWorktreeWindow.Execute(repositoryUserControl, branch);
						}));
					}
					list.Add(new Separator());
				}
				bool flag = repositoryData.Worktrees.WorktreesByFullReference.TryGetValue(branch.FullReference, out Worktree value) && !value.IsActive;
				bool? isLocalBranchInfrontUpstream = ((upstreamBranch != null) ? new bool?(branch.IsInfrontUpstream(upstreamBranch, gitModule, commitGraphCache)) : null);
				if (upstreamBranch != null)
				{
					if (isLocalBranchInfrontUpstream == false)
					{
						list.Add(RepositoryUserControl.Commands.FastForward.CreateMenuItem("Fast-Forward to '" + upstreamBranch.Name + "'", delegate
						{
							RepositoryUserControl.Commands.FastForward.Execute(repositoryUserControl, branch);
						}, !flag));
					}
					else
					{
						list.Add(RepositoryUserControl.Commands.FastForwardPull.CreateMenuItem("Fast-Forward to '" + upstreamBranch.Name + "'", delegate
						{
							RepositoryUserControl.Commands.FastForwardPull.Execute(repositoryUserControl, branch);
						}, !flag));
					}
					if (branch.IsActive)
					{
						list.Add(RepositoryUserControl.Commands.FastForward.CreateMenuItem("Pull '" + upstreamBranch.Name + "'...", delegate
						{
							RepositoryUserControl.Commands.ShowPullWindow.Execute(repositoryUserControl, upstreamBranch);
						}));
					}
				}
				if (remotes.Length == 1)
				{
					Remote remote = remotes[0];
					list.Add(RepositoryUserControl.Commands.ShowPushBranchWindow.CreateMenuItem("Push '" + branch.Name + "' to '" + remote.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowPushBranchWindow.Execute(repositoryUserControl, remote, branch);
					}));
					string branchName = upstreamBranch?.ShortName ?? branch.Name;
					string pullRequestUrl = new RepositoryUrlBuilder(remote).CreatePullRequestUrl(branchName);
					if (pullRequestUrl != null)
					{
						bool pushRequired = upstreamBranch == null || isLocalBranchInfrontUpstream.GetValueOrDefault();
						string header = pushRequired ? PreferencesLocalization.FormatCurrent("Push and Create Pull Request on '{0}'...", remote.Name) : PreferencesLocalization.FormatCurrent("Create Pull Request on '{0}'...", remote.Name);
						list.Add(RepositoryUserControl.Commands.CreatePullRequest.CreateMenuItem(header, delegate
						{
							if (pushRequired)
							{
								RepositoryUserControl.Commands.CreatePullRequest.Execute(repositoryUserControl, branch, upstreamBranch, remote.Name, pullRequestUrl);
							}
							else
							{
								RepositoryUserControl.Commands.CreatePullRequest.Execute(pullRequestUrl);
							}
						}));
					}
				}
				else if (remotes.Length != 0)
				{
					MenuItem menuItem = RepositoryUserControl.Commands.ShowPushBranchWindow.CreateMenuItem("Push");
					MenuItem pullRequestMenuItem = RepositoryUserControl.Commands.ShowPushBranchWindow.CreateMenuItem("Create Pull Request");
					foreach (Remote remote in remotes)
					{
						Remote currentRemote = remote;
						menuItem.Items.Add(RepositoryUserControl.Commands.ShowPushBranchWindow.CreateMenuItem("Push '" + branch.Name + "' to '" + currentRemote.Name + "'...", delegate
						{
							RepositoryUserControl.Commands.ShowPushBranchWindow.Execute(repositoryUserControl, currentRemote, branch);
						}));
						string branchName = upstreamBranch?.ShortName ?? branch.Name;
						string pullRequestUrl = new RepositoryUrlBuilder(currentRemote).CreatePullRequestUrl(branchName);
						if (pullRequestUrl != null)
						{
							bool pushRequired = upstreamBranch == null || isLocalBranchInfrontUpstream.GetValueOrDefault();
							string header = pushRequired ? PreferencesLocalization.FormatCurrent("Push and Create Pull Request on '{0}'...", currentRemote.Name) : PreferencesLocalization.FormatCurrent("Create Pull Request on '{0}'...", currentRemote.Name);
							pullRequestMenuItem.Items.Add(RepositoryUserControl.Commands.CreatePullRequest.CreateMenuItem(header, delegate
							{
								if (pushRequired)
								{
									RepositoryUserControl.Commands.CreatePullRequest.Execute(repositoryUserControl, branch, upstreamBranch, currentRemote.Name, pullRequestUrl);
								}
								else
								{
									RepositoryUserControl.Commands.CreatePullRequest.Execute(pullRequestUrl);
								}
							}));
						}
					}
					list.Add(menuItem);
					if (pullRequestMenuItem.Items.Count > 0)
					{
						list.Add(pullRequestMenuItem);
					}
				}
				else
			{
				list.Add(RepositoryUserControl.Commands.ShowPushBranchWindow.CreateMenuItem("Push '" + branch.Name + "' to 'origin'...", delegate
				{
					RepositoryUserControl.Commands.ShowPushBranchWindow.Execute(repositoryUserControl, null, branch);
				}, isEnabled: false));
			}
			// 远端同步冲突预检：二级菜单列出所有远端分支，选定后立即弹框检测。
			// 不再默认用本地分支名去 upstream 找（远端不一定有同名分支），而是让用户显式选择远端分支。
			MenuItem checkRemoteSyncMenuItem = new MenuItem
			{
				Header = Preferences.PreferencesLocalization.MenuHeader("Check Remote Sync Status...")
			};
			RemoteBranch[] allRemoteBranches = repositoryData.References.RemoteBranches;
			if (allRemoteBranches != null && allRemoteBranches.Length > 0)
			{
				// 按远端名分组，每组用可搜索子菜单（置顶搜索框 + 可滚动分支列表）
				IEnumerable<IGrouping<string, RemoteBranch>> grouped = allRemoteBranches.GroupBy((RemoteBranch rb) => rb.Remote ?? "").OrderBy((IGrouping<string, RemoteBranch> g) => g.Key);
				foreach (IGrouping<string, RemoteBranch> group in grouped)
				{
					MenuItem remoteGroupItem = CreateSearchableRemoteGroupMenuItem(group.Key, group, delegate(RemoteBranch rb)
					{
						RepositoryUserControl.Commands.CheckForkSync.Execute(repositoryUserControl, branch, rb);
					}, isCheckedPredicate: null);
					checkRemoteSyncMenuItem.Items.Add(remoteGroupItem);
				}
			}
			// 没有远端分支时禁用整项
			if (checkRemoteSyncMenuItem.Items.Count == 0)
			{
				checkRemoteSyncMenuItem.IsEnabled = false;
			}
			list.Add(checkRemoteSyncMenuItem);
			list.Add(new Separator());
			if (activeBranch != null && activeBranch != branch)
			{
					list.Add(RepositoryUserControl.Commands.ShowMergeBranchWindow.CreateMenuItem("Merge into '" + activeBranch.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowMergeBranchWindow.Execute(repositoryUserControl, branch, activeBranch);
					}, !branch.IsActive));
					list.Add(RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Rebase '" + activeBranch.Name + "' on '" + branch.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowRebaseBranchWindow.Execute(repositoryUserControl, activeBranch, branch);
					}, !branch.IsActive));
					list.Add(RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Interactively Rebase '" + activeBranch.Name + "' on '" + branch.Name + "...", delegate
					{
						RepositoryUserControl.Commands.ShowInteractiveRebaseWindow.Execute(repositoryUserControl, gitModule, activeBranch, branch);
					}));
					list.Add(new Separator());
				}
				list.Add(RepositoryUserControl.Commands.ShowCreateBranchWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowCreateBranchWindow.Execute(repositoryUserControl, branch);
				}));
				list.Add(RepositoryUserControl.Commands.ShowCreateTagWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowCreateTagWindow.Execute(repositoryUserControl, branch);
				}));
				list.Add(new Separator());
				if (repositoryData.GitFlowSettings != null)
				{
					list.Add(CreateLocalBranchGitFlowMenuItem(repositoryUserControl, gitModule, repositoryData, repositoryData.GitFlowSettings, branch));
					list.Add(new Separator());
				}
				// 跟踪：改为二级菜单（和检查远端同步状态一致），按远端名分组列出远端分支，每组带搜索框。
			MenuItem trackingMenuItem = new MenuItem
			{
				Header = Preferences.PreferencesLocalization.MenuHeader("Tracking")
			};
			RemoteBranch[] trackingRemoteBranches = repositoryData.References.RemoteBranches;
			if (trackingRemoteBranches != null && trackingRemoteBranches.Length > 0)
			{
				// "Remove tracking reference" 放在二级菜单顶层（不属于某个远端分组）
				if (!string.IsNullOrWhiteSpace(branch.UpstreamFullReference))
				{
					MenuItem removeTrackingItem = RepositoryUserControl.Commands.UpdateTrackingReference.CreateMenuItem("Remove tracking reference", delegate
					{
						RepositoryUserControl.Commands.UpdateTrackingReference.Execute(repositoryUserControl, gitModule, branch, null);
					});
					trackingMenuItem.Items.Add(removeTrackingItem);
					trackingMenuItem.Items.Add(new Separator());
				}
				// 按远端名分组，每组用可搜索子菜单
				IEnumerable<IGrouping<string, RemoteBranch>> trackingGrouped = trackingRemoteBranches.GroupBy((RemoteBranch rb) => rb.Remote ?? "").OrderBy((IGrouping<string, RemoteBranch> g) => g.Key);
				foreach (IGrouping<string, RemoteBranch> group in trackingGrouped)
				{
					MenuItem remoteGroupItem = CreateSearchableRemoteGroupMenuItem(group.Key, group, delegate(RemoteBranch rb)
					{
						RepositoryUserControl.Commands.UpdateTrackingReference.Execute(repositoryUserControl, gitModule, branch, rb);
					}, isCheckedPredicate: (RemoteBranch rb) => rb.FullReference == branch.UpstreamFullReference);
					trackingMenuItem.Items.Add(remoteGroupItem);
				}
			}
			if (trackingMenuItem.Items.Count == 0)
			{
				trackingMenuItem.IsEnabled = false;
			}
			list.Add(trackingMenuItem);
			list.Add(RepositoryUserControl.Commands.ShowRenameLocalBranchWindow.CreateMenuItem("Rename '" + branch.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowRenameLocalBranchWindow.Execute(repositoryUserControl, gitModule, repositoryData.References, branch);
				}));
				list.Add(RepositoryUserControl.Commands.ShowRemoveLocalBranchWindow.CreateMenuItem("Delete '" + branch.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveLocalBranchWindow.Execute(repositoryUserControl, branches);
				}, activeBranch != branch));
				if (AiAgent.GetAvailableAiAgents().Length != 0 || ForkPlus.Accounts.AiServices.OpenAiService.IsAiReviewConfigured())
				{
					LocalBranch localBranch = repositoryData.References.LocalMain(gitModule);
					if (localBranch != null)
					{
						RemoteBranch remoteMain = repositoryData.References.Upstream(localBranch);
						if (remoteMain != null)
						{
							list.Add(new Separator());
						list.Add(RevisionListViewUserControl.CreateBranchAiCodeReviewMenuItem(repositoryUserControl, gitModule, branch, remoteMain, commitGraphCache));
					}
				}
			}
			list.Add(new Separator());
			list.Add(RepositoryUserControl.Commands.ShowRepositoryStatisticsWindow.CreateMenuItem(
				PreferencesLocalization.Current("Code statistics..."), delegate
			{
				// 以分支名作为初始 refSpec 打开统计窗口，并滚动到代码行数统计区域
				RepositoryUserControl.Commands.ShowRepositoryStatisticsWindow.Execute(gitModule, branch.FullReference, true);
			}));
			list.Add(new Separator());
			list.Add(RepositoryUserControl.Commands.CopyReferenceName.CreateMenuItem("Copy Branch Name", delegate
			{
				RepositoryUserControl.Commands.CopyReferenceName.Execute(branch);
			}));
			list.AddRange(GetReferenceCustomCommands(repositoryUserControl, gitModule, _repositoryData, branch));
		}
		else if (branches.Length > 1)
			{
				RemoteBranch[] remoteBranches = repositoryData.References.RemoteBranches;
				list.Add(RepositoryUserControl.Commands.FastForward.CreateMenuItem($"Fast-Forward {branches.Length} branches to their upstreams", delegate
				{
					foreach (LocalBranch localBranch in branches)
					{
						string upstreamFullReference = localBranch.UpstreamFullReference;
						if (upstreamFullReference == null)
						{
							continue;
						}
						RemoteBranch remoteBranch = IReadOnlyListExtensions.FirstItem(remoteBranches, (RemoteBranch x) => x.FullReference == upstreamFullReference);
						if (remoteBranch != null)
						{
							if (!localBranch.IsInfrontUpstream(remoteBranch, gitModule, commitGraphCache))
							{
								RepositoryUserControl.Commands.FastForward.Execute(repositoryUserControl, localBranch);
							}
							else
							{
								RepositoryUserControl.Commands.FastForwardPull.Execute(repositoryUserControl, localBranch);
							}
						}
					}
				}));
				if (remotes.Length == 1)
				{
					Remote remote = remotes[0];
					list.Add(RepositoryUserControl.Commands.ShowPushMultipleBranchesWindow.CreateMenuItem($"Push {branches.Length} branches to '{remote.Name}'...", delegate
					{
						RepositoryUserControl.Commands.ShowPushMultipleBranchesWindow.Execute(repositoryUserControl, branches, remote);
					}));
					list.Add(new Separator());
				}
				else if (remotes.Length != 0)
				{
					MenuItem menuItem = RepositoryUserControl.Commands.ShowPushMultipleBranchesWindow.CreateMenuItem($"Push {branches.Length} branches to");
					foreach (Remote remote in remotes)
					{
						Remote currentRemote = remote;
						menuItem.Items.Add(RepositoryUserControl.Commands.ShowPushMultipleBranchesWindow.CreateMenuItem(currentRemote.Name + "...", delegate
						{
							RepositoryUserControl.Commands.ShowPushMultipleBranchesWindow.Execute(repositoryUserControl, branches, currentRemote);
						}));
					}
					list.Add(menuItem);
					list.Add(new Separator());
				}
				list.Add(RepositoryUserControl.Commands.ShowRemoveLocalBranchWindow.CreateMenuItem($"Delete {branches.Length} Branches...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveLocalBranchWindow.Execute(repositoryUserControl, branches);
				}));
			}
			return list;
		}

		private Control CreateLocalBranchGitFlowMenuItem(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData, GitFlowSettings gitFlowSettings, LocalBranch gitFlowBranch)
		{
			MenuItem menuItem = new MenuItem
			{
				Header = Preferences.PreferencesLocalization.MenuHeader("Git Flow")
			};
			LocalBranch localBranch = gitFlowBranch;
			if (localBranch != null && localBranch.IsFeatureBranch(gitFlowSettings))
			{
				menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishFeatureWindow.CreateMenuItem("Finish '" + gitFlowBranch.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowGitFlowFinishFeatureWindow.Execute(repositoryUserControl, gitModule, repositoryData, gitFlowBranch);
				}));
			}
			else
			{
				LocalBranch localBranch2 = gitFlowBranch;
				if (localBranch2 != null && localBranch2.IsReleaseBranch(gitFlowSettings))
				{
					menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishReleaseWindow.CreateMenuItem("Finish '" + gitFlowBranch.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowGitFlowFinishReleaseWindow.Execute(repositoryUserControl, gitModule, repositoryData, gitFlowBranch);
					}));
				}
				else
				{
					LocalBranch localBranch3 = gitFlowBranch;
					if (localBranch3 != null && localBranch3.IsHotfixBranch(gitFlowSettings))
					{
						menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowFinishHotfixWindow.CreateMenuItem("Finish '" + gitFlowBranch.Name + "'...", delegate
						{
							RepositoryUserControl.Commands.ShowGitFlowFinishHotfixWindow.Execute(repositoryUserControl, gitModule, repositoryData, gitFlowBranch);
						}));
					}
				}
			}
			if (menuItem.Items.Count > 0)
			{
				menuItem.Items.Add(new Separator());
			}
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartFeatureWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitFlowStartFeatureWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartReleaseWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitFlowStartReleaseWindow.Execute(repositoryUserControl, gitModule);
			}));
			menuItem.Items.Add(RepositoryUserControl.Commands.ShowGitFlowStartHotfixWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowGitFlowStartHotfixWindow.Execute(repositoryUserControl, gitModule);
			}));
			return menuItem;
		}

		/// <summary>v3.7.2：转义 MenuItem.Header 中的 "_" 为 "__"。
		/// WPF 的 MenuItem.Header 当为 string 时，"_" 是助记符（mnemonic）前缀：第一个 "_" 会被吞掉，
		/// 其后的字符带下划线作为 Alt 快捷键。分支名/远端名含 "_" 时会因此显示丢失。
		/// 转义为 "__" 后 WPF 渲染为单个 "_"，显示正确。</summary>
		private static string EscapeMenuHeader(string text)
		{
			if (string.IsNullOrEmpty(text)) return text;
			return text.Replace("_", "__");
		}

		// 性能阈值：单远端分组分支数 ≤ 该值时维持旧"全量构建 + IsVisible 过滤"行为；
		// 超过则走延迟构建路径（右键时只建搜索框 + 状态行，分支项子菜单打开/搜索时按需生成）。
		private const int SearchableRemoteGroupEagerThreshold = 200;

		// 大分组单次最多实化的分支菜单项数（打开子菜单与搜索过滤均按此截断，状态行提示总数/匹配数）。
		private const int SearchableRemoteGroupMaxVisibleItems = 100;

		/// <summary>可搜索远端分组子菜单的上下文：承载分支数据与两种模式（小分组全量 / 大分组延迟）所需状态。</summary>
		private sealed class SearchableRemoteGroupMenuContext
		{
			public MenuItem GroupItem;

			public PlaceholderTextBox SearchBox;

			/// <summary>大分组模式：置顶的禁用状态行（显示总数/匹配数/截断提示）。小分组为 null。</summary>
			public MenuItem StatusItem;

			public RemoteBranch[] SortedBranches;

			public Action<RemoteBranch> OnBranchSelected;

			public Func<RemoteBranch, bool> IsCheckedPredicate;

			/// <summary>小分组模式：右键时已全量构建的分支项（搜索时仅切换 IsVisible）。大分组为 null。</summary>
			public List<MenuItem> EagerItems;

			/// <summary>大分组模式：当前已实化的过滤串（相同过滤串跳过重建，保证幂等且不重复做功）。</summary>
			public string LastPopulatedFilter;
		}

		/// <summary>
		/// 创建一个可搜索的远端分组子菜单：Popup 顶部置顶搜索框（不随列表滚动），下方是该远端的分支列表。
		/// 用于"跟踪"和"检查远端同步状态"二级菜单的远端分组项。
		/// 性能（2026-09-17，"分支多的场景右键分支界面卡死 ~5s 后恢复"）：旧实现右键即在 UI 线程同步
		/// 创建 2×N 个 MenuItem（跟踪 + 检查远端同步各一份，N=远端分支总数），再经 SetItems 递归挂接
		/// Click 处理器；展开分组子菜单时又为全部分支生成容器并布局——数千分支时 UI 线程阻塞数秒，
		/// 弹出菜单上下拉伸超出屏幕。现改为：小分组（≤阈值）保持旧行为；大分组右键时只创建
		/// 搜索框与状态行，分支项延迟到子菜单打开/搜索时生成，且单次最多实化
		/// SearchableRemoteGroupMaxVisibleItems 条，右键与展开均为 O(上限) 而非 O(分支总数)。
		/// </summary>
		/// <param name="remoteName">远端名（作为分组 Header）。</param>
		/// <param name="remoteBranches">该远端下的远端分支集合。</param>
		/// <param name="onBranchSelected">用户选定某个远端分支时的回调。</param>
		/// <param name="isCheckedPredicate">可选，判断某个远端分支是否应显示勾选状态（如当前 tracking 的分支）。</param>
		private static MenuItem CreateSearchableRemoteGroupMenuItem(
			string remoteName,
			IEnumerable<RemoteBranch> remoteBranches,
			Action<RemoteBranch> onBranchSelected,
			Func<RemoteBranch, bool> isCheckedPredicate)
		{
			MenuItem groupItem = new MenuItem
			{
				// v3.7.2：转义 "_" — WPF MenuItem.Header 为 string 时，"_" 是助记符前缀，
				// 第一个 "_" 会被吞掉（其后字符作 Alt 快捷键）。远端名含 "_" 也会丢失，故转义为 "__"。
				Header = EscapeMenuHeader(remoteName)
			};
			RemoteBranch[] sortedBranches = remoteBranches.OrderBy((RemoteBranch b) => b.Name, StringComparer.Ordinal).ToArray();
			SearchableRemoteGroupMenuContext context = new SearchableRemoteGroupMenuContext
			{
				GroupItem = groupItem,
				SortedBranches = sortedBranches,
				OnBranchSelected = onBranchSelected,
				IsCheckedPredicate = isCheckedPredicate
			};
			PlaceholderTextBox searchBox = new PlaceholderTextBox
			{
				Placeholder = Preferences.PreferencesLocalization.Current("Search"),
				Icon = Application.Current?.TryFindResource("SearchOnIcon") as global::Avalonia.Media.IImage,
				// v4.1.4：220 → 160 → 200——搜索框行改用 SearchableSubmenuSearchRowMenuItem 主题
				// （无图标/手势/箭头槽位、Header 水平铺满整行）后，搜索框宽度跟随弹层宽度：
				// 200 只是下限（分支名普遍较长时弹层更宽、搜索框铺满），弹层宽度由最宽分支行驱动，
				// 不再被搜索框行 + ~90px 行铬反向撑宽。
				MinWidth = 200,
				Margin = new Thickness(4, 3, 4, 3),
				Padding = new Thickness(4, 2, 4, 2),
				Tag = context
			};
			global::ForkPlus.UI.WpfCompat.StyleCompat.SetStyle(searchBox, Application.Current?.TryFindResource("SearchPanelPlaceholderTextBox"));
			searchBox.TextChanged += SearchRemoteBranchesBox_TextChanged;
			context.SearchBox = searchBox;
			MenuItem searchBoxItem = new MenuItem
			{
				Header = searchBox,
				StaysOpenOnClick = true
			};
			// v4.1.4（2026-09-18，"搜索框宽度和弹窗不和谐/行右侧大片留白"）：搜索行套专用主题——
			// 默认叶子行模板的图标列 + 手势列 + 两个 20px 槽位 ≈90px，既让搜索框只按自身 MinWidth
			// 渲染（不跟随弹层宽度），又让搜索框行把弹层撑到 MinWidth+90px（分支行右侧大片留白）。
			// 专用主题去掉全部槽位并让 Header 铺满整行：搜索框宽度 ≈ 弹层宽度，弹层宽度由最宽
			// 分支行驱动。实例级 Theme 覆盖隐式 MenuItem 主题，仅影响本行。
			searchBoxItem.Theme = Application.Current?.TryFindResource("SearchableSubmenuSearchRowMenuItem") as global::Avalonia.Styling.ControlTheme;
			// v4.1.4：搜索框行焦点防抢守卫（子菜单打开/点击时 MenuBase 会把焦点抢到行
			// MenuItem 上，搜索框拿不到焦点无法输入），机制详见 MenuExtensions.AttachSearchBoxFocusGuard。
			searchBoxItem.AttachSearchBoxFocusGuard(searchBox);
			groupItem.Items.Add(searchBoxItem);
			// v4.1.4（2026-09-18，"子菜单滚动条拉不了，一点就消失"）：挂滚动条拖拽捕获守卫，
			// 根因与机制详见 MenuExtensions.AttachSubmenuDragCaptureGuard。
			groupItem.AttachSubmenuDragCaptureGuard();
			if (sortedBranches.Length <= SearchableRemoteGroupEagerThreshold)
			{
				// 小分组：右键时全量构建（旧行为），搜索时仅切换 IsVisible。
				List<MenuItem> branchItems = new List<MenuItem>();
				context.EagerItems = branchItems;
				foreach (RemoteBranch rb in sortedBranches)
				{
					MenuItem branchItem = CreateRemoteBranchMenuItem(rb, context);
					branchItems.Add(branchItem);
					groupItem.Items.Add(branchItem);
				}
			}
			else
			{
				// 大分组：右键时只放禁用状态占位行，分支项延迟到子菜单打开时生成（见下方 SubmenuOpened）。
				MenuItem statusItem = new MenuItem
				{
					Header = EscapeMenuHeader(PreferencesLocalization.FormatCurrent("{0} branches — type to search", sortedBranches.Length.ToString())),
					IsEnabled = false,
					StaysOpenOnClick = true
				};
				context.StatusItem = statusItem;
				groupItem.Items.Add(statusItem);
			}
			groupItem.SubmenuOpened += delegate
			{
				groupItem.Dispatcher.Post(delegate
				{
					if (context.EagerItems == null)
					{
						// 大分组首次/再次打开：实化前 SearchableRemoteGroupMaxVisibleItems 条（幂等）。
						PopulateLazyRemoteBranchMenuItems(context, string.Empty);
					}
					searchBox.Text = string.Empty;
					searchBox.Focus();
				}, DispatcherPriority.Background);
			};
			return groupItem;
		}

		/// <summary>构建单个远端分支菜单项（转义 Header、Tag 存原始名供搜索、挂 Click 回调与勾选态）。</summary>
		private static MenuItem CreateRemoteBranchMenuItem(RemoteBranch remoteBranch, SearchableRemoteGroupMenuContext context)
		{
			MenuItem branchItem = new MenuItem
			{
				// v3.7.2：转义 "_" — 分支名含多个 "_" 时，第一个 "_" 会被 WPF 当作助记符吞掉，显示丢失。
				Header = EscapeMenuHeader(remoteBranch.ShortName),
				// v3.7.2：搜索过滤用原始名（未转义），避免转义后的 "__" 干扰用户输入的 "_" 匹配。
				Tag = remoteBranch.ShortName
			};
			if (context.IsCheckedPredicate != null && context.IsCheckedPredicate(remoteBranch))
			{
				branchItem.IsChecked = true;
			}
			branchItem.Click += delegate
			{
				context.OnBranchSelected?.Invoke(remoteBranch);
			};
			return branchItem;
		}

		/// <summary>大分组模式：按过滤串重建分支菜单项（最多实化 SearchableRemoteGroupMaxVisibleItems 条），
		/// 并更新状态行提示（总数 / 匹配数 / 截断）。布局约定：[0]=搜索框项，[1]=状态行，[2..]=分支项。</summary>
		private static void PopulateLazyRemoteBranchMenuItems(SearchableRemoteGroupMenuContext context, string filter)
		{
			if (context.StatusItem == null || context.LastPopulatedFilter == filter)
			{
				return;
			}
			context.LastPopulatedFilter = filter;
			MenuItem groupItem = context.GroupItem;
			for (int i = groupItem.Items.Count - 1; i >= 2; i--)
			{
				groupItem.Items.RemoveAt(i);
			}
			int visibleCount = 0;
			int matchCount = 0;
			bool truncated = false;
			foreach (RemoteBranch rb in context.SortedBranches)
			{
				string name = rb.ShortName;
				if (filter.Length != 0 && (name == null || name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0))
				{
					continue;
				}
				matchCount++;
				if (visibleCount >= SearchableRemoteGroupMaxVisibleItems)
				{
					truncated = true;
					break;
				}
				groupItem.Items.Add(CreateRemoteBranchMenuItem(rb, context));
				visibleCount++;
			}
			string status;
			if (filter.Length == 0)
			{
				status = (truncated
					? PreferencesLocalization.FormatCurrent("Showing first {0} of {1} branches — type to search", visibleCount.ToString(), context.SortedBranches.Length.ToString())
					: PreferencesLocalization.FormatCurrent("{0} branches", context.SortedBranches.Length.ToString()));
			}
			else
			{
				status = (truncated
					? PreferencesLocalization.FormatCurrent("More than {0} matches — keep typing to narrow down", visibleCount.ToString())
					: PreferencesLocalization.FormatCurrent("{0} matches", matchCount.ToString()));
			}
			context.StatusItem.Header = EscapeMenuHeader(status);
		}

		private static void SearchRemoteBranchesBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (sender is not PlaceholderTextBox searchBox || searchBox.Tag is not SearchableRemoteGroupMenuContext context)
			{
				return;
			}
			string filter = (searchBox.Text ?? string.Empty).Trim();
			if (context.EagerItems != null)
			{
				// 小分组：全量项已建，仅切换可见性（旧行为）。
				foreach (MenuItem branchItem in context.EagerItems)
				{
					string name = branchItem.Tag as string;
					branchItem.IsVisible = string.IsNullOrEmpty(filter) || (name != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
				}
				return;
			}
			// 大分组：按过滤串按需重建（上限截断），避免对数千项逐个切换 IsVisible。
			PopulateLazyRemoteBranchMenuItems(context, filter);
		}

		/// <summary>搜索框文本变化：隐藏不匹配的分支项（MenuItem.Tag 存原始分支名，含搜索文本即匹配，不区分大小写）。</summary>
		private static void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			PlaceholderTextBox searchBox = sender as PlaceholderTextBox;
			if (searchBox == null)
			{
				return;
			}
			MenuItem groupItem = searchBox.Tag as MenuItem;
			if (groupItem == null)
			{
				return;
			}
			string filter = (searchBox.Text ?? string.Empty).Trim();
			foreach (object item in groupItem.Items)
			{
				MenuItem branchItem = item as MenuItem;
				if (branchItem == null)
				{
					continue;
				}
				// v3.7.2：用 Tag（原始未转义名）过滤，而非 Header（已转义为 __）。
				string name = branchItem.Tag as string;
				if (string.IsNullOrEmpty(filter) || (name != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0))
				{
					branchItem.IsVisible = true;
				}
				else
				{
					branchItem.IsVisible = false;
				}
			}
			// 过滤改变子项可见性后，WPF 菜单的焦点管理可能把键盘焦点抢到第一个可见 MenuItem，
			// 导致搜索框失焦、无法继续输入。过滤完成后立即把焦点夺回搜索框。
			// 用 Keyboard.Focus（比 Control.Focus 更可靠）并配合 Dispatcher.BeginInvoke 确保在
			// 菜单焦点逻辑之后执行。
			groupItem.Dispatcher.Post(new Action(delegate
			{
				if (searchBox.IsVisible && !searchBox.IsKeyboardFocused)
			{
				// Migration note：WPF Keyboard.Focus(...) → Avalonia Control.Focus()（下一行已调用，移除重复）。
				searchBox.Focus();
				// 恢复光标到末尾，避免 Focus 把光标跑到开头影响继续输入
				searchBox.CaretIndex = searchBox.Text.Length;
			}
			}), global::Avalonia.Threading.DispatcherPriority.Background);
		}

		/// <summary>在 MenuItem 的子菜单 Popup 视觉树里按名字查找模板部件。</summary>
		/// <remarks>
		/// WPF 的 Popup 内容位于独立视觉树（不挂在 MenuItem 的视觉子树里），因此不能直接从
		/// menuItem 往下遍历。先在 menuItem 模板树里找到 PART_Popup（Popup 元素本身在视觉树里），
		/// 再从 popup.Child 往下遍历找到目标部件。
		/// </remarks>
		[Null]
		private static T FindTemplatePart<T>(MenuItem menuItem, string name) where T : global::Avalonia.Controls.Control
		{
			if (menuItem == null)
			{
				return null;
			}
			// 先找 PART_Popup：它本身在 menuItem 的模板视觉树里
			Popup popup = FindVisualDescendantByName<Popup>(menuItem, "PART_Popup");
			if (popup == null || popup.Child == null)
			{
				return null;
			}
			// Popup 的 Child 是独立视觉树的根（MenuShadowBorderStyle Border），从这里往下找目标部件
			if (popup.Child is T direct && direct.Name == name)
			{
				return direct;
			}
			return FindVisualDescendantByName<T>(popup.Child, name);
		}

		/// <summary>递归在视觉树里按名字查找指定类型的后代。</summary>
		[Null]
		private static T FindVisualDescendantByName<T>(global::Avalonia.AvaloniaObject root, string name) where T : global::Avalonia.Controls.Control
		{
			if (root == null)
			{
				return null;
			}
			int count = VisualTreeHelper.GetChildrenCount(root);
			for (int i = 0; i < count; i++)
			{
				global::Avalonia.AvaloniaObject child = VisualTreeHelper.GetChild(root, i);
				if (child is T typed && typed.Name == name)
				{
					return typed;
				}
				T found = FindVisualDescendantByName<T>(child, name);
				if (found != null)
				{
					return found;
				}
			}
			return null;
		}

		private IEnumerable<Control> CreateRemoteBranchContextMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData, RemoteBranch[] branches, [Null] LocalBranch activeBranch, SidebarItem sidebarItem, CommitGraphCache commitGraphCache)
		{
			List<Control> list = new List<Control>();
			if (branches.Length == 1)
			{
				RemoteBranch branch = branches.FirstItem();
				list.Add(RepositoryUserControl.Commands.ShowCheckoutBranchWindow.CreateMenuItem("Checkout '" + branch.Name + "'", delegate
				{
					RepositoryUserControl.Commands.ShowCheckoutBranchWindow.Execute(repositoryUserControl, branch);
				}));
				list.Add(new Separator());
				if (activeBranch != null)
				{
					list.Add(RepositoryUserControl.Commands.ShowPullWindow.CreateMenuItem("Pull '" + branch.Name + "' into '" + activeBranch.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowPullWindow.Execute(repositoryUserControl, branch);
					}));
					list.Add(new Separator());
					Sha sha = branch.Sha;
					Sha? obj = activeBranch?.Sha;
					bool enabled = sha != obj;
					list.Add(RepositoryUserControl.Commands.ShowMergeBranchWindow.CreateMenuItem("Merge into '" + activeBranch.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowMergeBranchWindow.Execute(repositoryUserControl, branch, activeBranch);
					}, enabled));
					list.Add(RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Rebase '" + activeBranch.Name + "' on '" + branch.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowRebaseBranchWindow.Execute(repositoryUserControl, activeBranch, branch);
					}, enabled));
					list.Add(RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Interactively Rebase '" + activeBranch.Name + "' on '" + branch.Name + "...", delegate
					{
						RepositoryUserControl.Commands.ShowInteractiveRebaseWindow.Execute(repositoryUserControl, gitModule, activeBranch, branch);
					}));
					list.Add(new Separator());
				}
				Remote remote = IReadOnlyListExtensions.FirstItem(repositoryData.Remotes.Items, (Remote x) => x.Name == branch.Remote);
				if (remote != null)
				{
					string pullRequestUrl = new RepositoryUrlBuilder(remote.GitUrl).CreatePullRequestUrl(branch.ShortName);
					if (pullRequestUrl != null)
					{
						list.Add(RepositoryUserControl.Commands.CreatePullRequest.CreateMenuItem("Create Pull Request on '" + remote.Name + "'...", delegate
						{
							RepositoryUserControl.Commands.CreatePullRequest.Execute(pullRequestUrl);
						}));
					}
				}
				list.Add(RepositoryUserControl.Commands.ShowCreateBranchWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowCreateBranchWindow.Execute(repositoryUserControl, branch);
				}));
				list.Add(RepositoryUserControl.Commands.ShowCreateTagWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowCreateTagWindow.Execute(repositoryUserControl, branch);
				}));
				list.Add(new Separator());
				list.Add(RepositoryUserControl.Commands.ShowRemoveRemoteBranchWindow.CreateMenuItem("Delete '" + branch.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveRemoteBranchWindow.Execute(repositoryUserControl, branches);
				}));
				if (AiAgent.GetAvailableAiAgents().Length != 0 || ForkPlus.Accounts.AiServices.OpenAiService.IsAiReviewConfigured())
				{
					LocalBranch localBranch = repositoryData.References.LocalMain(gitModule);
					if (localBranch != null)
					{
						RemoteBranch remoteBranch = repositoryData.References.Upstream(localBranch);
						if (remoteBranch != null)
						{
							list.Add(RevisionListViewUserControl.CreateBranchAiCodeReviewMenuItem(repositoryUserControl, gitModule, branch, remoteBranch, commitGraphCache));
						}
					}
				}
				list.Add(new Separator());
				list.Add(RepositoryUserControl.Commands.CopyReferenceName.CreateMenuItem("Copy Branch Name", delegate
				{
					RepositoryUserControl.Commands.CopyReferenceName.Execute(branch);
				}));
				list.AddRange(GetReferenceCustomCommands(repositoryUserControl, gitModule, _repositoryData, branch));
			}
			else if (branches.Length > 1)
			{
				list.Add(RepositoryUserControl.Commands.ShowRemoveRemoteBranchWindow.CreateMenuItem($"Delete {branches.Length} Remote Branches...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveRemoteBranchWindow.Execute(repositoryUserControl, branches);
				}));
			}
			return list;
		}

		private IEnumerable<Control> CreateTagContextMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData, Tag[] tags, [Null] LocalBranch activeBranch)
		{
			List<Control> list = new List<Control>();
			Remote[] remotes = repositoryData.Remotes.Items.ToSortedArray(Remote.ComparerIgnoreCaseNumeric);
			if (tags.Length == 1)
			{
				Tag tag = tags.FirstItem();
				list.Add(RepositoryUserControl.Commands.ShowCheckoutRevisionWindow.CreateMenuItem("Checkout '" + tag.Name + "'", delegate
				{
					RepositoryUserControl.Commands.ShowCheckoutRevisionWindow.Execute(repositoryUserControl, tag, tag.Sha);
				}));
				if (tag.TargetObjectSha.HasValue)
				{
					list.Add(RepositoryUserControl.Commands.ShowCheckoutRevisionWindow.CreateMenuItem("Show '" + tag.Name + "' Details...", delegate
					{
						RepositoryUserControl.Commands.ShowTagDetailsWindow.Execute(repositoryUserControl, tag);
					}));
				}
				list.Add(new Separator());
				if (remotes.Length == 1)
				{
					Remote remote = remotes[0];
					list.Add(RepositoryUserControl.Commands.ShowPushTagWindowCommand.CreateMenuItem("Push '" + tag.Name + "' to '" + remote.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowPushTagWindowCommand.Execute(repositoryUserControl, tag, remote);
					}));
					list.Add(new Separator());
				}
				else if (remotes.Length > 1)
				{
					MenuItem menuItem = RepositoryUserControl.Commands.ShowPushTagWindowCommand.CreateMenuItem();
					foreach (Remote remote in remotes)
					{
						Remote currentRemote = remote;
						menuItem.Items.Add(RepositoryUserControl.Commands.ShowPushTagWindowCommand.CreateMenuItem("Push to '" + currentRemote.Name + "'...", delegate
						{
							RepositoryUserControl.Commands.ShowPushTagWindowCommand.Execute(repositoryUserControl, tag, currentRemote);
						}));
					}
					list.Add(menuItem);
					list.Add(new Separator());
				}
				if (activeBranch != null)
				{
					Sha sha = tag.Sha;
					Sha? obj = activeBranch?.Sha;
					bool enabled = sha != obj;
					list.Add(RepositoryUserControl.Commands.ShowMergeBranchWindow.CreateMenuItem("Merge into '" + activeBranch.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowMergeBranchWindow.Execute(repositoryUserControl, tag, activeBranch);
					}, enabled));
					list.Add(RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Rebase '" + activeBranch.Name + "' on '" + tag.Name + "'...", delegate
					{
						RepositoryUserControl.Commands.ShowRebaseBranchWindow.Execute(repositoryUserControl, activeBranch, tag);
					}, enabled));
					list.Add(RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Interactively Rebase '" + activeBranch.Name + "' on '" + tag.Name + "...", delegate
					{
						RepositoryUserControl.Commands.ShowInteractiveRebaseWindow.Execute(repositoryUserControl, gitModule, activeBranch, tag);
					}));
					list.Add(new Separator());
				}
				list.Add(RepositoryUserControl.Commands.ShowCreateBranchWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowCreateBranchWindow.Execute(repositoryUserControl, tag);
				}));
				list.Add(RepositoryUserControl.Commands.ShowCreateTagWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowCreateTagWindow.Execute(repositoryUserControl, tag);
				}));
				list.Add(new Separator());
				list.Add(RepositoryUserControl.Commands.ShowRemoveTagWindow.CreateMenuItem("Delete '" + tag.Name + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveTagWindow.Execute(repositoryUserControl, new Tag[1] { tag });
				}));
				list.Add(new Separator());
				list.Add(RepositoryUserControl.Commands.CopyReferenceName.CreateMenuItem("Copy Tag Name", delegate
				{
					RepositoryUserControl.Commands.CopyReferenceName.Execute(tag);
				}));
				list.AddRange(GetReferenceCustomCommands(repositoryUserControl, gitModule, _repositoryData, tag));
			}
			else if (tags.Length > 1)
			{
				if (remotes.Length == 1)
				{
					Remote remote = remotes[0];
					list.Add(RepositoryUserControl.Commands.ShowPushMultipleTagsWindow.CreateMenuItem($"Push {tags.Length} tags to '{remote.Name}'...", delegate
					{
						RepositoryUserControl.Commands.ShowPushMultipleTagsWindow.Execute(repositoryUserControl, tags, remote);
					}));
					list.Add(new Separator());
				}
				else if (remotes.Length != 0)
				{
					MenuItem menuItem = RepositoryUserControl.Commands.ShowPushMultipleTagsWindow.CreateMenuItem($"Push {tags.Length} tags to");
					foreach (Remote remote in remotes)
					{
						Remote currentRemote = remote;
						menuItem.Items.Add(RepositoryUserControl.Commands.ShowPushMultipleTagsWindow.CreateMenuItem(currentRemote.Name + "...", delegate
						{
							RepositoryUserControl.Commands.ShowPushMultipleTagsWindow.Execute(repositoryUserControl, tags, currentRemote);
						}));
					}
					list.Add(menuItem);
					list.Add(new Separator());
				}
				list.Add(RepositoryUserControl.Commands.ShowRemoveTagWindow.CreateMenuItem($"Delete {tags.Length} Tags...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveTagWindow.Execute(repositoryUserControl, tags);
				}));
			}
			return list;
		}

		private static IEnumerable<Control> GetReferenceCustomCommands(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData, ForkPlus.Git.Reference reference)
		{
			CustomCommand[] customCommands = CustomCommandManager.Current.GetCustomCommands(repositoryData, CustomCommandTarget.Reference);
			IReadOnlyList<CustomCommand> result = null;
			if (reference is LocalBranch)
			{
				result = customCommands.Filter((CustomCommand x) => x.ReferenceTargets?.Contains(CustomCommandRefTarget.LocalBranch) ?? false);
			}
			else if (reference is RemoteBranch)
			{
				result = customCommands.Filter((CustomCommand x) => x.ReferenceTargets?.Contains(CustomCommandRefTarget.RemoteBranch) ?? false);
			}
			else if (reference is Tag)
			{
				result = customCommands.Filter((CustomCommand x) => x.ReferenceTargets?.Contains(CustomCommandRefTarget.Tag) ?? false);
			}
			if (result == null || result.Count == 0)
			{
				yield break;
			}
			yield return new Separator();
			yield return new HeaderMenuItem("Custom Commands");
			List<MenuItem> list = new List<MenuItem>();
			foreach (CustomCommand item in result)
			{
				if (item.OS.IsSupported())
				{
					CustomCommandEnvironment env = new CustomCommandEnvironment(gitModule, reference);
					item.AddCustomCommandItem(repositoryUserControl, env, item.Name.Split(Consts.Chars.Slash), 0, list);
				}
			}
			foreach (MenuItem item in list)
			{
				yield return item;
			}
		}

		private static IEnumerable<Control> GetSubmoduleCustomCommands(RepositoryUserControl repositoryUserControl, GitModule gitModule, RepositoryData repositoryData, Submodule submodule)
		{
			CustomCommand[] submoduleCustomCommands = CustomCommandManager.Current.GetCustomCommands(repositoryData, CustomCommandTarget.Submodule);
			if (submoduleCustomCommands == null || submoduleCustomCommands.Length == 0)
			{
				yield break;
			}
			yield return new Separator();
			yield return new HeaderMenuItem("Custom Commands");
			foreach (CustomCommand customCommand in submoduleCustomCommands)
			{
				CustomCommand command = customCommand;
				if (!command.OS.IsSupported())
				{
					continue;
				}
				CustomCommandEnvironment.Parameter[] parameters = new CustomCommandEnvironment.SubmoduleParameter[1]
				{
					new CustomCommandEnvironment.SubmoduleParameter(submodule)
				};
				CustomCommandEnvironment env = new CustomCommandEnvironment(gitModule, parameters);
				yield return RepositoryUserControl.Commands.RunCustomCommand.CreateMenuItem(env.ReplaceVariablesWithValues(command.Name), delegate
				{
					RepositoryUserControl.Commands.RunCustomCommand.Execute(repositoryUserControl, command, env);
				});
			}
		}

		private IEnumerable<Control> CreateStashContextMenuItems(RepositoryUserControl repositoryUserControl, StashRevision[] stashes)
		{
			StashRevision stash = stashes.SingleItem();
			if (stash != null)
			{
				yield return RepositoryUserControl.Commands.ShowApplyStashWindow.CreateMenuItem("Apply '" + stash.Message + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowApplyStashWindow.Execute(repositoryUserControl, stash);
				});
				yield return RepositoryUserControl.Commands.SaveStashAsPatch.CreateMenuItem(PreferencesLocalization.FormatCurrent("Save as Patch '{0}'...", stash.Message), delegate
				{
					RepositoryUserControl.Commands.SaveStashAsPatch.Execute(repositoryUserControl, stash);
				});
				yield return RepositoryUserControl.Commands.ShowRenameStashWindow.CreateMenuItem("Rename '" + stash.Message + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowRenameStashWindow.Execute(repositoryUserControl, stash);
				});
				yield return RepositoryUserControl.Commands.ShowRemoveStashWindow.CreateMenuItem("Delete '" + stash.Message + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveStashWindow.Execute(repositoryUserControl, stashes);
				});
			}
			else if (stashes.Length > 1)
			{
				yield return RepositoryUserControl.Commands.ShowRemoveStashWindow.CreateMenuItem($"Delete {stashes.Length} Stashes...", delegate
				{
					RepositoryUserControl.Commands.ShowRemoveStashWindow.Execute(repositoryUserControl, stashes);
				});
			}
		}

		private IEnumerable<Control> CreateSubmoduleSidebarItemGroupMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, Submodule[] submodules, SubmodulesToUpdate submodulesToUpdate)
		{
			yield return RepositoryUserControl.Commands.ShowAddSubmoduleWindow.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowAddSubmoduleWindow.Execute(repositoryUserControl, gitModule, submodulesToUpdate);
			});
			yield return RepositoryUserControl.Commands.UpdateSubmodule.CreateMenuItem("Update Submodules", delegate
			{
				RepositoryUserControl.Commands.UpdateSubmodule.Execute(repositoryUserControl, gitModule, submodules.Filter((Submodule x) => x.IsActive).ToArray());
			}, submodules.Length != 0);
		}

		private IEnumerable<Control> CreateSubmoduleSidebarItemMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, Submodule[] submodules, SubmodulesToUpdate submodulesToUpdate)
		{
			if (submodules.Length == 1)
			{
				Submodule submodule = submodules[0];
				string submoduleAbsolutePath = gitModule.MakePath(submodule.Path);
				yield return RepositoryUserControl.Commands.OpenSubmodule.CreateMenuItem("Open '" + submodule.Path + "'...", delegate
				{
					RepositoryUserControl.Commands.OpenSubmodule.Execute(repositoryUserControl, gitModule, submodules);
				});
				yield return new Separator();
				if (!(ForkPlusSettings.Default.ShellTool is ShellTool.Default))
				{
					yield return MainWindow.Commands.OpenRepositoryInDefaultShellTool.CreateMenuItem(delegate
					{
						MainWindow.Commands.OpenRepositoryInDefaultShellTool.Execute(submoduleAbsolutePath);
					});
				}
				yield return MainWindow.Commands.OpenRepositoryInShellTool.CreateMenuItem(delegate
				{
					MainWindow.Commands.OpenRepositoryInShellTool.Execute(submoduleAbsolutePath);
				}, isEnabled: true, showShortcut: false);
				yield return RepositoryUserControl.Commands.ShowFileInFileExplorer.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowFileInFileExplorer.Execute(gitModule, submodule.Path);
				});
				ExternalProjectEditor[] availableExternalProjectEditors = ExternalProjectEditor.GetAvailableEditors();
				ExternalRepositoryEditor[] availableExternalRepositoryEditors = ExternalRepositoryEditor.GetAvailableEditors();
				if (availableExternalProjectEditors.Length != 0 || availableExternalRepositoryEditors.Length != 0)
				{
					yield return new Separator();
					foreach (ExternalProjectEditor availableExternalProjectEditor in availableExternalProjectEditors)
					{
						ExternalProjectEditor editor = availableExternalProjectEditor;
						foreach (string projectFilePath in editor.GetProjectFilePaths(submoduleAbsolutePath))
						{
							string absoluteProjectFilePath = projectFilePath;
							string text = PathHelper.RelativePathOrFileName(submoduleAbsolutePath, absoluteProjectFilePath);
							yield return MainWindow.Commands.OpenRepositoryInExternalEditor.CreateMenuItem("Open '" + text + "' in " + editor.Name, delegate
							{
								editor.OpenProject(absoluteProjectFilePath);
							}, isEnabled: true, new Image
							{
								Source = editor.Icon
							});
						}
					}
					foreach (ExternalRepositoryEditor availableExternalRepositoryEditor in availableExternalRepositoryEditors)
					{
						ExternalRepositoryEditor editor2 = availableExternalRepositoryEditor;
						yield return MainWindow.Commands.OpenRepositoryInExternalEditor.CreateMenuItem("Open in " + editor2.Name, delegate
						{
							MainWindow.Commands.OpenRepositoryInExternalEditor.Execute(submoduleAbsolutePath, editor2);
						}, isEnabled: true, new Image
						{
							Source = editor2.Icon
						});
					}
					yield return new Separator();
				}
				yield return RepositoryUserControl.Commands.ShowFileHistoryWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowFileHistoryWindow.Execute(repositoryUserControl, new ShowFileHistoryWindowCommand.Mode.File(submodule.Path), null);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.UpdateSubmodule.CreateMenuItem("Update '" + submodule.Path + "'", delegate
				{
					RepositoryUserControl.Commands.UpdateSubmodule.Execute(repositoryUserControl, gitModule, submodules);
				});
				yield return RepositoryUserControl.Commands.MoveSubmodule.CreateMenuItem("Move '" + submodule.Path + "'...", delegate
				{
					RepositoryUserControl.Commands.MoveSubmodule.Execute(repositoryUserControl, gitModule, submodule);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.ShowDeleteSubmoduleWindow.CreateMenuItem("Delete '" + submodule.Path + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowDeleteSubmoduleWindow.Execute(repositoryUserControl, gitModule, submodule);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.ShowAddSubmoduleWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowAddSubmoduleWindow.Execute(repositoryUserControl, gitModule, submodulesToUpdate);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.CopyFilePaths.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.CopyFilePaths.Execute(new string[1] { submodule.Path });
				});
				yield return RepositoryUserControl.Commands.CopyAbsoluteFilePaths.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.CopyAbsoluteFilePaths.Execute(gitModule, new string[1] { submodule.Path });
				});
				foreach (Control item in GetSubmoduleCustomCommands(repositoryUserControl, gitModule, _repositoryData, submodule))
				{
					yield return item;
				}
			}
			else if (submodules.Length > 1)
			{
				yield return RepositoryUserControl.Commands.OpenSubmodule.CreateMenuItem($"Open {submodules.Length} submodules", delegate
				{
					RepositoryUserControl.Commands.OpenSubmodule.Execute(repositoryUserControl, gitModule, submodules);
				});
				yield return RepositoryUserControl.Commands.UpdateSubmodule.CreateMenuItem($"Update {submodules.Length} submodules", delegate
				{
					RepositoryUserControl.Commands.UpdateSubmodule.Execute(repositoryUserControl, gitModule, submodules);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.ShowAddSubmoduleWindow.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowAddSubmoduleWindow.Execute(repositoryUserControl, gitModule, submodulesToUpdate);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.CopyFilePaths.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.CopyFilePaths.Execute(submodules.Map((Submodule x) => x.Path));
				});
				yield return RepositoryUserControl.Commands.CopyAbsoluteFilePaths.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.CopyAbsoluteFilePaths.Execute(gitModule, submodules.Map((Submodule x) => x.Path));
				});
			}
		}

		private IEnumerable<Control> CreateWorktreesSidebarItemGroupMenuItems(RepositoryUserControl repositoryUserControl)
		{
			yield return MainWindow.Commands.ShowWorkspaceOverview.CreateMenuItem(delegate
			{
				MainWindow.Commands.ShowWorkspaceOverview.Execute(worktrees: true);
			});
			yield return MainWindow.Commands.ShowCreateWorktreeWindow.CreateMenuItem(delegate
			{
				MainWindow.Commands.ShowCreateWorktreeWindow.Execute(repositoryUserControl);
			});
		}

		private IEnumerable<Control> CreateWorktreeSidebarItemMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, Worktree[] worktrees)
		{
			if (worktrees.Length == 1)
			{
				Worktree worktree = worktrees[0];
				yield return RepositoryUserControl.Commands.OpenWorktree.CreateMenuItem("Open '" + worktree.FriendlyName + "'...", delegate
				{
					RepositoryUserControl.Commands.OpenWorktree.Execute(repositoryUserControl, gitModule, new Worktree[1] { worktree });
				});
				yield return RepositoryUserControl.Commands.ShowFileInFileExplorer.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.ShowFileInFileExplorer.Execute(gitModule, worktree.Path);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.ShowDeleteWorktreeWindow.CreateMenuItem("Delete '" + worktree.FriendlyName + "'...", delegate
				{
					RepositoryUserControl.Commands.ShowDeleteWorktreeWindow.Execute(repositoryUserControl, worktree);
				}, !worktree.IsActive);
				yield return new Separator();
				yield return RepositoryUserControl.Commands.CopyWorktreePaths.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.CopyWorktreePaths.Execute(new Worktree[1] { worktree });
				});
			}
			else if (worktrees.Length > 1)
			{
				yield return RepositoryUserControl.Commands.OpenWorktree.CreateMenuItem($"Open {worktrees.Length} worktrees...", delegate
				{
					RepositoryUserControl.Commands.OpenWorktree.Execute(repositoryUserControl, gitModule, worktrees);
				});
				yield return new Separator();
				yield return RepositoryUserControl.Commands.CopyWorktreePaths.CreateMenuItem(delegate
				{
					RepositoryUserControl.Commands.CopyWorktreePaths.Execute(worktrees);
				});
			}
		}

		private bool IsTruncated(FolderSidebarItem section)
		{
			return !_nonTruncatedItems.Contains(section.Title);
		}

		private void UpdateFilter(string filterString)
		{
			Reload(_repositoryData, forceRefresh: false, filterString);
			SidebarTreeView.FilterString = filterString;
		}

		private SidebarGroupItem CreateSidebarGroupItem(SidebarGroupItem.Group sidebarGroup, string name = null)
		{
			return new SidebarGroupItem(Preferences.PreferencesLocalization.Current(sidebarGroup.ToString()), null, sidebarGroup, this);
		}

		private void SidebarTreeView_MouseDown(object sender, global::Avalonia.Input.PointerPressedEventArgs e)
		{
			Point position = e.GetPosition(SidebarTreeView);
			if (SidebarTreeView.GetObjectAtPoint<TreeViewControlItem>(position) is MultiselectionTreeViewItem { IsSelected: not false })
			{
				SidebarTreeView_SelectionChanged(this, e);
			}
		}

		private void SidebarTreeView_SelectionChanged(object sender, EventArgs e)
		{
			if (_updateRepositoryDataInProgress || _selectionInProgress)
			{
				return;
			}
			RepositoryUserControl.ActivateRevisionView();
			SidebarItem[] array = SidebarTreeView.SelectedItems.CompactMap((object x) => x as SidebarItem);
			MultiselectionTreeViewItem[] items = array;
			items.RefreshSelectionType();
			if (array.Length < 1)
			{
				return;
			}
			if (array[0] is StashSidebarItem stashSidebarItem)
			{
				RepositoryUserControl.SelectRevision(stashSidebarItem.Stash.Sha);
			}
			else if (array[0] is ReferenceSidebarItem)
			{
				RepositoryUserControl.SelectRevisions(array.CompactMapStruct((SidebarItem x) => (x as ReferenceSidebarItem)?.Reference.Sha), fetchIfNeeded: true);
			}
			else if (array[0] is WorktreeSidebarItem worktreeSidebarItem)
			{
				Sha? sha = WorktreeSha(worktreeSidebarItem.Worktree);
				if (sha.HasValue)
				{
					Sha valueOrDefault = sha.GetValueOrDefault();
					RepositoryUserControl.SelectRevisions(new Sha[1] { valueOrDefault }, fetchIfNeeded: true);
				}
			}
			else if (array[0] is MainWorktreeSidebarItem mainWorktreeSidebarItem)
			{
				Sha? sha = WorktreeSha(mainWorktreeSidebarItem.Worktree);
				if (sha.HasValue)
				{
					Sha valueOrDefault2 = sha.GetValueOrDefault();
					RepositoryUserControl.SelectRevisions(new Sha[1] { valueOrDefault2 }, fetchIfNeeded: true);
				}
			}
		}

		private Sha? WorktreeSha(Worktree worktree)
		{
			ForkPlus.Git.Reference reference = IReadOnlyListExtensions.FirstItem(_repositoryData.References.Items, (ForkPlus.Git.Reference x) => x.FullReference == worktree.HeadString);
			if (reference == null)
			{
				return Sha.Parse(worktree.HeadString);
			}
			return reference.Sha;
		}

		private void ReferenceSortOrderChanged(object sender, EventArgs args)
		{
			Reload(_repositoryData, forceRefresh: true, SidebarTreeView.FilterString);
		}

		private void Reload(RepositoryData newRepositoryData, bool forceRefresh, string sidebarFilterString)
		{
			RepositoryData repositoryData = _repositoryData;
			if (!forceRefresh && sidebarFilterString == SidebarTreeView.FilterString && repositoryData.References == newRepositoryData.References && repositoryData.UpstreamStatus == newRepositoryData.UpstreamStatus && repositoryData.Stashes == newRepositoryData.Stashes && repositoryData.Remotes == newRepositoryData.Remotes && repositoryData.Submodules == newRepositoryData.Submodules && repositoryData.Worktrees == newRepositoryData.Worktrees)
			{
				return;
			}
			UpdateVisibleTabs(newRepositoryData);
			bool sidebarFilterEnabled = !string.IsNullOrEmpty(sidebarFilterString);
			using (SidebarTreeView.LockUpdates())
			{
				_updateRepositoryDataInProgress = true;
				UpdateSidebarItems(repositoryData, newRepositoryData, sidebarFilterEnabled, forceRefresh);
				ExpandedTreeViewElement[] expandedSidebarItems = RepositoryUserControl.GitModule.Settings.ExpandedSidebarItems;
				if (expandedSidebarItems != null)
				{
					SidebarTreeView.SetExpandedItems(expandedSidebarItems);
				}
				else
				{
					_pinned.IsExpanded = true;
					_branches.IsExpanded = true;
					_remotes.IsExpanded = true;
					_stashes.IsExpanded = true;
				}
				if (_shouldExpandWorktrees)
				{
					_worktrees.IsExpanded = true;
					foreach (MultiselectionTreeViewItem child in _worktrees.Children)
					{
						child.IsExpanded = true;
					}
				}
				if (repositoryData != null && repositoryData.References.ActiveBranch != newRepositoryData?.References.ActiveBranch)
				{
					RevealActiveBranch();
				}
				_updateRepositoryDataInProgress = false;
			}
			SidebarTreeView.Refilter();
			_repositoryData = newRepositoryData;
			if (repositoryData == null && _root.Children.FirstOrDefault() is SidebarGroupItem node)
			{
				SidebarTreeView.ScrollIntoView(node);
			}
		}

		private void UpdateVisibleTabs(RepositoryData repositoryData)
		{
			// Migration note：防御 null（WPF 原版在此依赖初始化时序保证非空；Avalonia XAML populate
			// 期间事件可能早于数据就绪触发，见 TabControl_SelectionChanged 处注释）。
			if (repositoryData == null)
			{
				return;
			}
			Remote[] array = repositoryData.Remotes.Items.Filter((Remote x) => x.Account != null).ToArray();
			if (array.Length != 0)
			{
				Remote remote = array[0];
				ServiceRadioButton.Show();
				ServiceRadioButton.Content = remote.IconGeometry;
				ServiceTabItem.SetServices(array);
			}
			else
			{
				if (ServiceTabItem.IsSelected)
				{
					BranchesTabItem.IsSelected = true;
				}
				ServiceRadioButton.Collapse();
			}
		}

		private void UpdateSidebarItems(RepositoryData oldRepositoryData, RepositoryData repositoryData, bool sidebarFilterEnabled, bool forceRefresh = false)
		{
			_submodules.Children.Clear();
			Func<SidebarItem, SidebarItem, bool> predicate = ComparerFor(ForkPlusSettings.Default.LocalBranchSortOrder);
			Func<SidebarItem, SidebarItem, bool> predicate2 = ComparerFor(ForkPlusSettings.Default.RemoteBranchSortOrder);
			Func<SidebarItem, SidebarItem, bool> predicate3 = ComparerFor(ForkPlusSettings.Default.TagSortOrder);
			Diff(oldRepositoryData.Remotes.Items, repositoryData.Remotes.Items, _remoteComparer, forceRefresh: false, out var removed, out var added);
			Remote[] array = removed;
			foreach (Remote other in array)
			{
				foreach (MultiselectionTreeViewItem child in _remotes.Children)
				{
					if ((child as RemoteSidebarItem).Remote.DataEquals(other))
					{
						_remotes.Children.Remove(child);
						break;
					}
				}
			}
			array = added;
			foreach (Remote remote in array)
			{
				InsertItem(_remotes, new FilterableRemoteSidebarItem(remote.Name, _remotes, remote, this), ByTypeThenByTitlePredicate);
			}
			RepositoryReferences references = repositoryData.References;
			bool flag = removed.Length != 0 && added.Length != 0;
			Diff(oldRepositoryData.References.Pinned, references.Pinned, _referenceComparer, forceRefresh || flag, out var removed2, out var added2);
			ForkPlus.Git.Reference[] array2 = removed2;
			foreach (ForkPlus.Git.Reference reference in array2)
			{
				RemoveItemWithReference(reference, _pinned, reference.Name);
			}
			array2 = added2;
			foreach (ForkPlus.Git.Reference reference2 in array2)
			{
				LocalBranch localBranch2 = reference2 as LocalBranch;
				if (localBranch2 != null)
				{
					AddItem(reference2.Name, _pinned, (string name) => new LocalBranchSidebarItem(this, name, _branches, localBranch2), ByTypeThenByTitlePredicate, filterableFolder: false);
					continue;
				}
				if (reference2 is RemoteBranch remoteBranch)
				{
					AddRemoteBranchItem(repositoryData, _pinned, remoteBranch, ByTypeThenByTitlePredicate, filterableFolder: false);
					continue;
				}
				Tag tag2 = reference2 as Tag;
				if (tag2 != null)
				{
					AddItem(reference2.Name, _pinned, (string name) => new TagSidebarItem(name, _tags, tag2), ByTypeThenByTitlePredicate, filterableFolder: false);
				}
			}
			if (_branches.Children.FirstOrDefault((MultiselectionTreeViewItem x) => x is TruncateSidebarItem) is TruncateSidebarItem item)
			{
				_branches.Children.Remove(item);
			}
			bool truncate = ForkPlusSettings.Default.LocalBranchSortOrder == ReferenceSortOrder.RecentlyUsed && IsTruncated(_branches) && !sidebarFilterEnabled;
			LocalBranch[] localBranches = GetLocalBranches(references, truncate);
			array2 = _oldLocalBranches;
			ForkPlus.Git.Reference[] old = array2;
			array2 = localBranches;
			Diff(old, array2, _referenceComparer, forceRefresh, out var removed3, out var added3);
			array2 = removed3;
			foreach (ForkPlus.Git.Reference reference3 in array2)
			{
				RemoveItemWithReference(reference3, _branches, reference3.Name);
			}
			array2 = added3;
			foreach (ForkPlus.Git.Reference reference4 in array2)
			{
				LocalBranch localBranch = reference4 as LocalBranch;
				if (localBranch != null)
				{
					AddItem(reference4.Name, _branches, (string name) => new LocalBranchSidebarItem(this, name, _branches, localBranch), predicate);
				}
			}
			if (ForkPlusSettings.Default.LocalBranchSortOrder == ReferenceSortOrder.RecentlyUsed && references.LocalBranches.Length > 20)
			{
				string title = Preferences.PreferencesLocalization.Current(IsTruncated(_branches) ? $"Show all local branches ({references.LocalBranches.Length})" : "Show less");
				_branches.Children.Insert(_branches.Children.Count, new TruncateSidebarItem(title, _branches));
			}
			array2 = oldRepositoryData.References.RemoteBranches;
			ForkPlus.Git.Reference[] old2 = array2;
			array2 = references.RemoteBranches;
			Diff(old2, array2, _referenceComparer, forceRefresh || flag, out var removed4, out var added4);
			array2 = removed4;
			foreach (ForkPlus.Git.Reference reference5 in array2)
			{
				RemoveRemoteBranchItem(reference5 as RemoteBranch, _remotes);
			}
			array2 = added4;
			for (int i = 0; i < array2.Length; i++)
			{
				if (array2[i] is RemoteBranch remoteBranch2)
				{
					AddRemoteBranchItem(repositoryData, _remotes, remoteBranch2, predicate2);
				}
			}
			if (_tags.Children.FirstOrDefault((MultiselectionTreeViewItem x) => x is TruncateSidebarItem) is TruncateSidebarItem item2)
			{
				_tags.Children.Remove(item2);
			}
			bool truncate2 = ForkPlusSettings.Default.TagSortOrder == ReferenceSortOrder.RecentlyUsed && IsTruncated(_tags) && !sidebarFilterEnabled;
			Tag[] tags = GetTags(references, truncate2);
			array2 = _oldTags;
			ForkPlus.Git.Reference[] old3 = array2;
			array2 = tags;
			Diff(old3, array2, _referenceComparer, forceRefresh, out var removed5, out var added5);
			array2 = removed5;
			foreach (ForkPlus.Git.Reference reference6 in array2)
			{
				RemoveItemWithReference(reference6, _tags, reference6.Name);
			}
			array2 = added5;
			foreach (ForkPlus.Git.Reference reference7 in array2)
			{
				Tag tag = reference7 as Tag;
				if (tag != null)
				{
					AddItem(reference7.Name, _tags, (string name) => new TagSidebarItem(name, _tags, tag), predicate3);
				}
			}
			if (ForkPlusSettings.Default.TagSortOrder == ReferenceSortOrder.RecentlyUsed && references.Tags.Length > 20)
			{
				string title2 = Preferences.PreferencesLocalization.Current(IsTruncated(_tags) ? $"Show all tags ({references.Tags.Length})" : "Show less");
				_tags.Children.Insert(_tags.Children.Count, new TruncateSidebarItem(title2, _tags));
			}
			RepositoryWorktrees worktrees = repositoryData.Worktrees;
			Worktree[] items = worktrees.Items;
			if (worktrees.MainWorktree.HasValue || items.Length > 0)
			{
				_worktrees.Children.Clear();
				Worktree? mainWorktree = worktrees.MainWorktree;
				SidebarItem sidebarItem = _worktrees;
				if (mainWorktree.HasValue)
				{
					Worktree valueOrDefault = mainWorktree.GetValueOrDefault();
					if (!valueOrDefault.IsActive)
					{
						MainWorktreeSidebarItem mainWorktreeSidebarItem = new MainWorktreeSidebarItem(valueOrDefault.FriendlyName, _worktrees, valueOrDefault, this);
						_worktrees.Children.Add(mainWorktreeSidebarItem);
						sidebarItem = mainWorktreeSidebarItem;
					}
				}
				Worktree[] array3 = items;
				for (int i = 0; i < array3.Length; i++)
				{
					Worktree worktree = array3[i];
					string text = worktree.FriendlyName;
					mainWorktree = items.FirstItemStruct((Worktree x) => x.Path != worktree.Path && x.FriendlyName == worktree.FriendlyName);
					if (mainWorktree.HasValue)
					{
						Worktree valueOrDefault2 = mainWorktree.GetValueOrDefault();
						string item3 = PathHelper.FindFirstDifferentComponent(worktree.Path, valueOrDefault2.Path).Item1;
						if (item3 != null)
						{
							text = text + " (" + item3 + ")";
						}
					}
					sidebarItem.Children.Add(new WorktreeSidebarItem(text, sidebarItem, worktree));
				}
				if (!_root.Children.AnyItem((MultiselectionTreeViewItem x) => x == _worktrees))
				{
					_root.Children.Insert(0, _worktrees);
					_shouldExpandWorktrees = true;
				}
			}
			else if (_root.Children.AnyItem((MultiselectionTreeViewItem x) => x == _worktrees))
			{
				_worktrees.Children.Clear();
				_root.Children.Remove(_worktrees);
			}
			int index = (_root.Children.AnyItem((MultiselectionTreeViewItem x) => x == _worktrees) ? 1 : 0);
			bool flag2 = _root.Children.AnyItem((MultiselectionTreeViewItem x) => x == _pinned);
			if (_pinned.Children.Count > 0)
			{
				if (!flag2)
				{
					_root.Children.Insert(index, _pinned);
				}
			}
			else if (flag2)
			{
				_root.Children.Remove(_pinned);
			}
			UpdateUpstreamStatus(_pinned.Children, repositoryData);
			UpdateUpstreamStatus(_branches.Children, repositoryData);
			UpdateFilterState(_pinned.Children, repositoryData.References);
			UpdateFilterState(_branches.Children, repositoryData.References);
			UpdateFilterState(_remotes.Children, repositoryData.References);
			UpdateFilterState(_tags.Children, repositoryData.References);
			UpdatePinnedStatus(_pinned.Children, repositoryData.References);
			UpdatePinnedStatus(_branches.Children, repositoryData.References);
			UpdatePinnedStatus(_remotes.Children, repositoryData.References);
			UpdatePinnedStatus(_tags.Children, repositoryData.References);
			bool flag3 = IsTruncated(_stashes) && !sidebarFilterEnabled;
			if (oldRepositoryData.Stashes != repositoryData.Stashes || flag3 != _oldTruncateStashes)
			{
				_stashes.Children.Clear();
				StashRevision[] stashes = GetStashes(repositoryData.Stashes, flag3);
				foreach (StashRevision stashRevision in stashes)
				{
					_stashes.Children.Add(new StashSidebarItem(stashRevision.Message, _stashes, stashRevision));
				}
				if (repositoryData.Stashes.Items.Length > 20)
				{
					string title3 = Preferences.PreferencesLocalization.Current(IsTruncated(_stashes) ? $"Show all stashes ({repositoryData.Stashes.Items.Length})" : "Show less");
					_stashes.Children.Insert(_stashes.Children.Count, new TruncateSidebarItem(title3, _stashes));
				}
			}
			Submodule[] items2 = repositoryData.Submodules.Items;
			foreach (Submodule submodule in items2)
			{
				AddItem(submodule.Path, _submodules, (string name) => new SubmoduleSidebarItem(name, _submodules, submodule), ByTypeThenByTitlePredicate, filterableFolder: false);
			}
			_oldLocalBranches = localBranches;
			_oldTags = tags;
			_oldTruncateStashes = flag3;
		}

		private StashRevision[] GetStashes(RepositoryStashes stashes, bool truncate)
		{
			if (truncate)
			{
				return stashes.Items.Subsequence(0, 20);
			}
			return stashes.Items;
		}

		private Tag[] GetTags(RepositoryReferences references, bool truncate)
		{
			IComparer<ForkPlus.Git.Reference> comparer = ReferenceComparerFor(ForkPlusSettings.Default.TagSortOrder);
			Tag[] array = references.Tags.CopyArray();
			ForkPlus.Git.Reference[] array2 = array;
			Array.Sort(array2, comparer);
			if (truncate)
			{
				return array.Subsequence(0, 20);
			}
			return array;
		}

		private static LocalBranch[] GetLocalBranches(RepositoryReferences references, bool truncate)
		{
			IComparer<ForkPlus.Git.Reference> comparer = ReferenceComparerFor(ForkPlusSettings.Default.LocalBranchSortOrder);
			LocalBranch[] array = references.LocalBranches.CopyArray();
			ForkPlus.Git.Reference[] array2 = array;
			Array.Sort(array2, comparer);
			if (truncate)
			{
				return array.Subsequence(0, 20);
			}
			return array;
		}

		private static void UpdateFilterState(MultiselectionTreeViewItemCollection children, RepositoryReferences references)
		{
			foreach (MultiselectionTreeViewItem child in children)
			{
				if (child is ReferenceSidebarItem referenceSidebarItem)
				{
					referenceSidebarItem.FilterState = GetFilterState(references, referenceSidebarItem.Reference);
				}
				else if (child is FolderSidebarItem folderSidebarItem)
				{
					if (child is FilterableFolderSidebarItem { FullReference: var fullReference } filterableFolderSidebarItem)
					{
						filterableFolderSidebarItem.FilterState = GetFilterState(references, fullReference);
					}
					else if (child is FilterableRemoteSidebarItem filterableRemoteSidebarItem)
					{
						filterableRemoteSidebarItem.FilterState = GetFilterState(references, filterableRemoteSidebarItem.FullReference);
					}
					UpdateFilterState(folderSidebarItem.Children, references);
				}
			}
		}

		private static void UpdatePinnedStatus(MultiselectionTreeViewItemCollection children, RepositoryReferences references)
		{
			foreach (MultiselectionTreeViewItem child in children)
			{
				if (child is ReferenceSidebarItem referenceSidebarItem)
				{
					referenceSidebarItem.Pinned = references.IsPinned(referenceSidebarItem.Reference);
				}
				else if (child is FolderSidebarItem folderSidebarItem)
				{
					UpdatePinnedStatus(folderSidebarItem.Children, references);
				}
			}
		}

		private static void UpdateUpstreamStatus(MultiselectionTreeViewItemCollection children, RepositoryData repositoryData)
		{
			foreach (MultiselectionTreeViewItem child in children)
			{
				if (child is LocalBranchSidebarItem localBranchSidebarItem)
				{
					localBranchSidebarItem.UpstreamStatus = repositoryData.UpstreamStatus.GetUpstreamStatus(localBranchSidebarItem.LocalBranch);
				}
				else if (child is FolderSidebarItem folderSidebarItem)
				{
					UpdateUpstreamStatus(folderSidebarItem.Children, repositoryData);
				}
			}
		}

		private void AddItem(string name, FolderSidebarItem root, Func<string, SidebarItem> createSidebarItem, Func<SidebarItem, SidebarItem, bool> predicate, bool filterableFolder = true)
		{
			FolderSidebarItem parent = root;
			string[] array = name.Split('/');
			int num = array.Length - 1;
			for (int i = 0; i < num; i++)
			{
				parent = FindOrCreateFolder(parent, array[i], predicate, filterableFolder);
			}
			string arg = array[num];
			SidebarItem item = createSidebarItem(arg);
			InsertItem(parent, item, predicate);
		}

		private void InsertItem(FolderSidebarItem parent, SidebarItem item, Func<SidebarItem, SidebarItem, bool> predicate)
		{
			int index = BinarySearch(parent.Children, item, predicate);
			parent.Children.Insert(index, item);
		}

		private LocalBranchSidebarItem FindActiveBranchItem(FolderSidebarItem parent)
		{
			foreach (MultiselectionTreeViewItem child in parent.Children)
			{
				if (child is LocalBranchSidebarItem localBranchSidebarItem)
				{
					if (localBranchSidebarItem.LocalBranch.IsActive)
					{
						return localBranchSidebarItem;
					}
				}
				else if (child is FolderSidebarItem parent2)
				{
					LocalBranchSidebarItem localBranchSidebarItem2 = FindActiveBranchItem(parent2);
					if (localBranchSidebarItem2 != null)
					{
						return localBranchSidebarItem2;
					}
				}
			}
			return null;
		}

		private static void RemoveItemWithReference(ForkPlus.Git.Reference reference, FolderSidebarItem root, string name)
		{
			FolderSidebarItem folderSidebarItem = root;
			string[] array = name.Split('/');
			int num = array.Length - 1;
			for (int i = 0; i < num; i++)
			{
				folderSidebarItem = FindFolder(folderSidebarItem, array[i]);
				if (folderSidebarItem == null)
				{
					Log.Error("Can't find parent folder for '" + name + "'");
					return;
				}
			}
			foreach (MultiselectionTreeViewItem child in folderSidebarItem.Children)
			{
				if (child is ReferenceSidebarItem && (child as ReferenceSidebarItem).Reference.ReferenceEquals(reference))
				{
					RemoveItemAndEmptyParents(root, folderSidebarItem, child);
					folderSidebarItem.Children.Remove(child);
					break;
				}
			}
		}

		private static void RemoveItemAndEmptyParents(FolderSidebarItem root, FolderSidebarItem parent, MultiselectionTreeViewItem item)
		{
			parent.Children.Remove(item);
			if (parent != root && parent.Children.Count == 0 && parent.Parent is FolderSidebarItem)
			{
				RemoveItemAndEmptyParents(root, parent.ParentItem as FolderSidebarItem, parent);
			}
		}

		private void RemoveRemoteBranchItem(RemoteBranch remoteBranch, FolderSidebarItem parent)
		{
			foreach (MultiselectionTreeViewItem child in parent.Children)
			{
				if (child is FolderSidebarItem folderSidebarItem && child.Title == remoteBranch.Remote)
				{
					RemoveItemWithReference(remoteBranch, folderSidebarItem, remoteBranch.ShortName);
					if (parent == _pinned && folderSidebarItem.Children.Count == 0)
					{
						_pinned.Children.Remove(folderSidebarItem);
					}
					break;
				}
			}
		}

		[Null]
		private static FolderSidebarItem FindFolder(FolderSidebarItem parent, string title)
		{
			if (parent.Children.FirstOrDefault((MultiselectionTreeViewItem x) => x.Title == title && x is FolderSidebarItem) is FolderSidebarItem result)
			{
				return result;
			}
			return null;
		}

		private FolderSidebarItem FindOrCreateFolder(FolderSidebarItem parent, string title, Func<SidebarItem, SidebarItem, bool> predicate, bool filterableFolder)
		{
			if (parent.Children.FirstOrDefault((MultiselectionTreeViewItem x) => x.Title == title && x is FolderSidebarItem) is FolderSidebarItem result)
			{
				return result;
			}
			FolderSidebarItem folderSidebarItem = (filterableFolder ? new FilterableFolderSidebarItem(title, parent, this) : new FolderSidebarItem(title, parent, this));
			int index = BinarySearch(parent.Children, folderSidebarItem, predicate);
			parent.Children.Insert(index, folderSidebarItem);
			return folderSidebarItem;
		}

		private static int BinarySearch(MultiselectionTreeViewItemCollection items, SidebarItem item, Func<SidebarItem, SidebarItem, bool> predicate)
		{
			int num = 0;
			int num2 = items.Count;
			while (num != num2)
			{
				int num3 = (num + num2) / 2;
				if (predicate(items[num3] as SidebarItem, item))
				{
					num = num3 + 1;
				}
				else
				{
					num2 = num3;
				}
			}
			return num;
		}

		private static Func<SidebarItem, SidebarItem, bool> ComparerFor(ReferenceSortOrder sortOrder)
		{
			return sortOrder switch
			{
				ReferenceSortOrder.Alphabetically => ByTypeThenByTitlePredicate, 
				ReferenceSortOrder.AlphabeticallyBackward => ByTypeThenByTitleBackwardPredicate, 
				ReferenceSortOrder.RecentlyUsed => ByTypeThenByDatePredicate, 
				_ => ByTypeThenByTitlePredicate, 
			};
		}

		private static bool ByTypeThenByTitlePredicate(SidebarItem l, SidebarItem r)
		{
			if (l is FolderSidebarItem == r is FolderSidebarItem)
			{
				return NaturalStringComparer.Instance.Compare(l.Title, r.Title) < 0;
			}
			return l is FolderSidebarItem;
		}

		private static bool ByTypeThenByTitleBackwardPredicate(SidebarItem l, SidebarItem r)
		{
			if (l is FolderSidebarItem == r is FolderSidebarItem)
			{
				return NaturalStringComparer.Instance.Compare(l.Title, r.Title) >= 0;
			}
			return l is FolderSidebarItem;
		}

		private static bool ByTypeThenByDatePredicate(SidebarItem l, SidebarItem r)
		{
			if (l is ReferenceSidebarItem referenceSidebarItem && r is ReferenceSidebarItem referenceSidebarItem2)
			{
				return referenceSidebarItem.Reference.CommitterDate.CompareTo(referenceSidebarItem2.Reference.CommitterDate) > 0;
			}
			if (l is FolderSidebarItem == r is FolderSidebarItem)
			{
				return NaturalStringComparer.Instance.Compare(l.Title, r.Title) < 0;
			}
			return l is FolderSidebarItem;
		}

		private static ReferenceFilterState GetFilterState(RepositoryReferences references, ForkPlus.Git.Reference reference)
		{
			return GetFilterState(references, reference.FullReference);
		}

		private static ReferenceFilterState GetFilterState(RepositoryReferences references, string fullReference)
		{
			return references.GetFilterState(fullReference);
		}

		private void AddRemoteBranchItem(RepositoryData repositoryData, FolderSidebarItem remotes, RemoteBranch remoteBranch, Func<SidebarItem, SidebarItem, bool> predicate, bool filterableFolder = true)
		{
			foreach (MultiselectionTreeViewItem child in remotes.Children)
			{
				FolderSidebarItem folderItem = child as FolderSidebarItem;
				if (folderItem != null && folderItem.Title == remoteBranch.Remote)
				{
					AddItem(remoteBranch.ShortName, folderItem, (string name) => new RemoteBranchSidebarItem(this, name, folderItem, remoteBranch), predicate, filterableFolder);
					return;
				}
			}
			Remote[] items = repositoryData.Remotes.Items;
			foreach (Remote remote in items)
			{
				if (remote.Name == remoteBranch.Remote)
				{
					RemoteSidebarItem remoteItem = (filterableFolder ? new FilterableRemoteSidebarItem(remote.Name, remotes, remote, this) : new RemoteSidebarItem(remote.Name, remotes, remote, this));
					remotes.Children.Add(remoteItem);
					AddItem(remoteBranch.ShortName, remoteItem, (string name) => new RemoteBranchSidebarItem(this, name, remoteItem, remoteBranch), predicate, filterableFolder);
					break;
				}
			}
		}

		private void SidebarTreeView_MouseDoubleClick(object sender, global::Avalonia.Input.TappedEventArgs e)
		{
			if (e.IsClickedOnScrollbar())
			{
				return;
			}
			MultiselectionTreeViewItem lastClickedItem = SidebarTreeView.LastClickedItem;
			// 修复（2026-09-09，"双击'显示所有标签/分支/贮藏'弹出检出弹窗"）：
			// TruncateSidebarItem 不可选中（IsFocusable=false），双击它时 SelectedItem 仍是
			// 之前选中的分支/标签/贮藏，下方 if 链会误触发"检出"弹窗。超链接项双击应只切换
			// 截断（与单击一致），绝不应检出。这里在进入检出逻辑前拦截（对齐 WPF 原版）。
			if (lastClickedItem is TruncateSidebarItem { Parent: FolderSidebarItem parent })
			{
				ToggleTruncate(parent);
				e.Handled = true;
				return;
			}
			if (lastClickedItem != null && lastClickedItem.ShowExpander)
			{
				lastClickedItem.IsExpanded = !lastClickedItem.IsExpanded;
				return;
			}
			RepositoryUserControl repositoryUserControl = RepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = RepositoryUserControl.GitModule;
			if (gitModule != null)
			{
				if (SidebarTreeView.SelectedItem is SubmoduleSidebarItem submoduleSidebarItem)
				{
					RepositoryUserControl.Commands.OpenSubmodule.Execute(repositoryUserControl, gitModule, new Submodule[1] { submoduleSidebarItem.Submodule });
					e.Handled = true;
				}
				else if (SidebarTreeView.SelectedItem is WorktreeSidebarItem worktreeSidebarItem)
				{
					RepositoryUserControl.Commands.OpenWorktree.Execute(repositoryUserControl, gitModule, new Worktree[1] { worktreeSidebarItem.Worktree });
					e.Handled = true;
				}
				else if (SidebarTreeView.SelectedItem is LocalBranchSidebarItem { LocalBranch: var localBranch })
				{
					RepositoryUserControl.Commands.ShowCheckoutBranchWindow.Execute(repositoryUserControl, localBranch);
				}
				else if (SidebarTreeView.SelectedItem is RemoteBranchSidebarItem remoteBranchSidebarItem)
				{
					RemoteBranch branch = remoteBranchSidebarItem.Reference as RemoteBranch;
					RepositoryUserControl.Commands.ShowCheckoutBranchWindow.Execute(repositoryUserControl, branch);
				}
				else if (SidebarTreeView.SelectedItem is TagSidebarItem tagSidebarItem)
				{
					RepositoryUserControl.Commands.ShowCheckoutRevisionWindow.Execute(repositoryUserControl, tagSidebarItem.Reference, tagSidebarItem.Reference.Sha);
				}
				else if (SidebarTreeView.SelectedItem is StashSidebarItem stashSidebarItem)
				{
					RepositoryUserControl.Commands.ShowApplyStashWindow.Execute(repositoryUserControl, stashSidebarItem.Stash);
				}
			}
		}

		private IEnumerable<Control> CreateLocalBranchDropContextMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, LocalBranch destinationBranch, Branch sourceBranch)
		{
			yield return RepositoryUserControl.Commands.ShowMergeBranchWindow.CreateMenuItem("Merge '" + sourceBranch.Name + "' into " + destinationBranch.Name + "...", delegate
			{
				SidebarTreeView.ContextMenu.Close();
				RepositoryUserControl.Commands.ShowMergeBranchWindow.Execute(repositoryUserControl, sourceBranch, destinationBranch);
			});
			LocalBranch sourceLocalBranch = sourceBranch as LocalBranch;
			if (sourceLocalBranch != null)
			{
				yield return RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Rebase '" + sourceLocalBranch.Name + "' on '" + destinationBranch.Name + "...", delegate
				{
					SidebarTreeView.ContextMenu.Close();
					RepositoryUserControl.Commands.ShowRebaseBranchWindow.Execute(repositoryUserControl, sourceLocalBranch, destinationBranch);
				});
				yield return RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Interactively Rebase '" + sourceLocalBranch.Name + "' on '" + destinationBranch.Name + "...", delegate
				{
					SidebarTreeView.ContextMenu.Close();
					RepositoryUserControl.Commands.ShowInteractiveRebaseWindow.Execute(repositoryUserControl, gitModule, sourceLocalBranch, destinationBranch);
				});
			}
		}

		private IEnumerable<Control> CreateRemoteBranchDropContextMenuItems(RepositoryUserControl repositoryUserControl, GitModule gitModule, RemoteBranch destinationBranch, LocalBranch sourceBranch)
		{
			yield return RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Rebase '" + sourceBranch.Name + "' on '" + destinationBranch.Name + "...", delegate
			{
				SidebarTreeView.ContextMenu.Close();
				RepositoryUserControl.Commands.ShowRebaseBranchWindow.Execute(repositoryUserControl, sourceBranch, destinationBranch);
			});
			yield return RepositoryUserControl.Commands.ShowRebaseBranchWindow.CreateMenuItem("Interactively Rebase '" + sourceBranch.Name + "' on '" + destinationBranch.Name + "...", delegate
			{
				SidebarTreeView.ContextMenu.Close();
				RepositoryUserControl.Commands.ShowInteractiveRebaseWindow.Execute(repositoryUserControl, gitModule, sourceBranch, destinationBranch);
			});
		}

		private static void Diff<T>([Null] T[] old, T[] @new, IEqualityComparer<T> comparer, bool forceRefresh, out T[] removed, out T[] added)
		{
			if (forceRefresh)
			{
				removed = old ?? new T[0];
				added = @new;
				return;
			}
			HashSet<T> oldEntries = new HashSet<T>(old ?? new T[0], comparer);
			HashSet<T> newEntries = new HashSet<T>(@new, comparer);
			removed = oldEntries.Where((T x) => !newEntries.Contains(x)).ToArray();
			added = newEntries.Where((T x) => !oldEntries.Contains(x)).ToArray();
		}

		private static IComparer<ForkPlus.Git.Reference> ReferenceComparerFor(ReferenceSortOrder sortOrder)
		{
			return sortOrder switch
			{
				ReferenceSortOrder.Alphabetically => new ReferenceByTypeThenByTitleComparer(), 
				ReferenceSortOrder.AlphabeticallyBackward => new ReferenceByTypeThenByTitleBackwardComparer(), 
				ReferenceSortOrder.RecentlyUsed => new ReferenceByTypeThenByDateComparer(), 
				_ => new ReferenceByTypeThenByTitleComparer(), 
			};
		}

		private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			// Migration note：WPF 下 TabControl 首次选卡发生在 Load 之后（命名字段已全部赋值）；
			// Avalonia 的 SelectingItemsControl 在 EndInit（XamlIlPopulate 过程中，axaml:100）就
			// 初始化选区并触发 SelectionChanged——此时 ServiceTabItem/ServiceRadioButton 等
			// x:Name 字段尚未赋值 → UpdateVisibleTabs 内 NRE 崩掉整个开仓链路。
			// 此早期触发无业务意义（_repositoryData 还是 Empty，无远端），直接跳过；
			// 真实数据到达后 UpdateRepositoryData 会再调 UpdateVisibleTabs。
			if (ServiceTabItem == null || ServiceRadioButton == null || BranchesTabItem == null || _repositoryData == null)
			{
				return;
			}
			SearchTabItem searchTabItem = e.AddedItems.FirstItem<SearchTabItem>();
			if (searchTabItem != null)
			{
				searchTabItem?.OnActivated();
			}
			else
			{
				IssuesTabItem issuesTabItem = e.AddedItems.FirstItem<IssuesTabItem>();
				if (issuesTabItem != null)
				{
					issuesTabItem?.OnActivated();
				}
			}
			UpdateVisibleTabs(_repositoryData);
		}

		private void RepositoryParentNameTextBlock_RequestNavigate(object sender, RequestNavigateEventArgs e)
		{
			if (RepositoryUserControl.ParentRepositoryName != null)
			{
				string text = RepositoryUserControl.GitModule?.ParentRepoPath;
				if (text != null)
				{
					(global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow.Activate();
					Application.Current?.TabManager()?.OpenRepository(text);
				}
			}
		}

	}
}
