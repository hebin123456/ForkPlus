using System;
using ForkPlus.UI.WpfCompat;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Helpers;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;

namespace ForkPlus.UI.UserControls
{
	public partial class StageFileUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		public EventHandler<FileListEventArgs> SelectionChanged;

		public EventHandler<EventArgs> StagedFilesItemSourceChanged;

		public EventHandler<EventArgs> ShowDiffPopup;

		private static readonly string StageAllIconName;

		private static readonly string UnstageAllIconName;

		private bool _stopHandlingSelectionEvents;

		private (string Path, ChangeType Change)[] _lastUnstaged;
		private (string Path, ChangeType Change)[] _lastStaged;

		private readonly DelayedAction<string> _refreshFilterAction;

		public ChangedFile[] AllUnstagedFiles => UnstagedFilesFileListUserControl.Items;

		public ChangedFile[] AllStagedFiles => StagedFilesFileListUserControl.Items;

		public ChangedFile[] ExpandedUnstagedFiles => UnstagedFilesFileListUserControl.ExpandedItems;

		public ChangedFile[] ExpandedStagedFiles => StagedFilesFileListUserControl.ExpandedItems;

		public ChangedFile[] ExpandedSelectedUnstagedFiles => UnstagedFilesFileListUserControl.ExpandedSelectedItems;

		public ChangedFile[] ExpandedSelectedStagedFiles => StagedFilesFileListUserControl.ExpandedSelectedItems;

		public ChangedFile[] SelectedUnstagedFiles => UnstagedFilesFileListUserControl.SelectedItems;

		public ChangedFile[] SelectedStagedFiles => StagedFilesFileListUserControl.SelectedItems;

		public int UnstagedItemsCount { get; private set; }

		public int StagedItemsCount { get; private set; }

		public bool ContainsUnmergedItems { get; private set; }

		public FileListMode FileListsMode
		{
			get
			{
				return UnstagedFilesFileListUserControl.Mode;
			}
			set
			{
				UnstagedFilesFileListUserControl.Mode = value;
				StagedFilesFileListUserControl.Mode = value;
				UnstagedFilesFileListUserControl.Refresh();
				StagedFilesFileListUserControl.Refresh();
			}
		}

		public bool Enabled
		{
			get
			{
				if (UnstagedFilesFileListUserControl.IsEnabled)
				{
					return StagedFilesFileListUserControl.IsEnabled;
				}
				return false;
			}
			set
			{
				UnstagedFilesFileListUserControl.IsEnabled = value;
				StagedFilesFileListUserControl.IsEnabled = value;
				RefreshStageAllButton();
				RefreshStageButtons();
			}
		}

		public bool IsStagedListSelected => StagedFilesFileListUserControl.TreeView.SelectedItems.Count > 0;

		public bool IsUnstagedListSelected => UnstagedFilesFileListUserControl.TreeView.SelectedItems.Count > 0;

		internal bool IsTaskFiltered { get; set; }

		public bool IsFiltered => string.IsNullOrEmpty(FilterTextBox.FilterRequest);

		public event EventHandler Unstage;

		public event EventHandler Stage;

		public event EventHandler StageAll;

		public event EventHandler UnstageAll;

		public event EventHandler<ContextMenu> UnstagedFilesContextMenuOpening;

		public event EventHandler<ContextMenu> StagedFilesContextMenuOpening;

		public event EventHandler<ContextMenu> FileListSettingsMenuOpened;

		static StageFileUserControl()
		{
			StageAllIconName = "StageAllIcon";
			UnstageAllIconName = "UnstageAllIcon";
			// Migration note：WPF TabNavigationProperty.OverrideMetadata(Local) → 改构造函数 KeyboardNavigation.SetTabNavigation(this, Local)（Avalonia OverrideMetadata 为私有）。
		}

		public StageFileUserControl()

		{
			InitializeComponent();
			Preferences.PreferencesLocalization.PreserveText(UnstagedTotal, StagedTotal);
			ApplyLocalization();
			_refreshFilterAction = new DelayedAction<string>(UpdateFilter, 0.1);
			UnstagedFilesFileListUserControl.TreeView.AllowDragDrop = true;
			FileListUserControl unstagedFilesFileListUserControl = UnstagedFilesFileListUserControl;
			unstagedFilesFileListUserControl.SelectionChanged = (EventHandler<FileListEventArgs>)Delegate.Combine(unstagedFilesFileListUserControl.SelectionChanged, new EventHandler<FileListEventArgs>(UnstageFilesFileListUserControl_SelectionChanged));
			FileListUserControl unstagedFilesFileListUserControl2 = UnstagedFilesFileListUserControl;
			unstagedFilesFileListUserControl2.ItemDoubleClick = (EventHandler<FileListEventArgs>)Delegate.Combine(unstagedFilesFileListUserControl2.ItemDoubleClick, new EventHandler<FileListEventArgs>(UnstageFilesFileListUserControl_ItemDoubleClick));
			FileListUserControl unstagedFilesFileListUserControl3 = UnstagedFilesFileListUserControl;
			unstagedFilesFileListUserControl3.ItemsDrop = (EventHandler<FileListTreeView.DropEventArgs>)Delegate.Combine(unstagedFilesFileListUserControl3.ItemsDrop, new EventHandler<FileListTreeView.DropEventArgs>(UnstageFilesFileListUserControl_ItemsDrop));
			StagedFilesFileListUserControl.TreeView.AllowDragDrop = true;
			FileListUserControl stagedFilesFileListUserControl = StagedFilesFileListUserControl;
			stagedFilesFileListUserControl.SelectionChanged = (EventHandler<FileListEventArgs>)Delegate.Combine(stagedFilesFileListUserControl.SelectionChanged, new EventHandler<FileListEventArgs>(StageFilesFileListUserControl_SelectionChanged));
			FileListUserControl stagedFilesFileListUserControl2 = StagedFilesFileListUserControl;
			stagedFilesFileListUserControl2.ItemDoubleClick = (EventHandler<FileListEventArgs>)Delegate.Combine(stagedFilesFileListUserControl2.ItemDoubleClick, new EventHandler<FileListEventArgs>(StageFilesFileListUserControl_ItemDoubleClick));
			FileListUserControl stagedFilesFileListUserControl3 = StagedFilesFileListUserControl;
			stagedFilesFileListUserControl3.ItemsDrop = (EventHandler<FileListTreeView.DropEventArgs>)Delegate.Combine(stagedFilesFileListUserControl3.ItemsDrop, new EventHandler<FileListTreeView.DropEventArgs>(StageFilesFileListUserControl_ItemsDrop));
			RefreshFileListMode();
			WeakEventManager<NotificationCenter, EventArgs<FileListMode>>.AddHandler(NotificationCenter.Current,"FileListModeChanged",delegate
(object sender, global::System.EventArgs e)			{
				RefreshFileListMode();
			});
			StageButton.Click += StageButton_Click;
			UnstageButton.Click += UnstageButton_Click;
			base.AddHandler(global::Avalonia.Input.InputElement.KeyDownEvent,delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.F && Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.LeftShift))
				{
					FilterTextBox.ShowWithAnimation();
					e.Handled = true;
				}
				else if (e.Key == Key.Escape)
				{
					FilterTextBox.HideWithAnimation();
				}
			},global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
			UnstagedFilesFileListUserControl.AddHandler(global::Avalonia.Input.InputElement.KeyDownEvent,delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.Space && !Keyboard.IsKeyDown(Key.LeftCtrl))
				{
					e.Handled = true;
					ShowDiffPopup?.Invoke(this, EventArgs.Empty);
				}
			},global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
			StagedFilesFileListUserControl.AddHandler(global::Avalonia.Input.InputElement.KeyDownEvent,delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.Space && !Keyboard.IsKeyDown(Key.LeftCtrl))
				{
					e.Handled = true;
					ShowDiffPopup?.Invoke(this, EventArgs.Empty);
				}
			},global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
			UnstagedFilesFileListUserControl.TreeView.AddHandler(
				InputElement.PointerPressedEvent,
				new EventHandler<PointerPressedEventArgs>(UnstagedFilesFileListUserControl_ContextMenuPointerPressed),
				global::Avalonia.Interactivity.RoutingStrategies.Tunnel | global::Avalonia.Interactivity.RoutingStrategies.Bubble,
				handledEventsToo: true);
			StagedFilesFileListUserControl.TreeView.AddHandler(
				InputElement.PointerPressedEvent,
				new EventHandler<PointerPressedEventArgs>(StagedFilesFileListUserControl_ContextMenuPointerPressed),
				global::Avalonia.Interactivity.RoutingStrategies.Tunnel | global::Avalonia.Interactivity.RoutingStrategies.Bubble,
				handledEventsToo: true);
			FilterTextBox.FilterRequestChanged += delegate
			{
				_refreshFilterAction.InvokeWithDelay(FilterTextBox.FilterRequest);
			};
		}

		public void SetData(ChangedFile[] unstagedFiles, ChangedFile[] stagedFiles, bool selectFirstAvailableFile = true)
		{
			// v3.10.2：移除 5000 文件数阈值，有多少加载多少，大列表同样自动选中首个文件。
			UnstagedFilesFileListUserControl.SetItemSource(unstagedFiles, forceRefresh: false, unstagedFiles.Length != 0);
			StagedFilesFileListUserControl.SetItemSource(stagedFiles, forceRefresh: false, stagedFiles.Length != 0);
			ContainsUnmergedItems = unstagedFiles.Any((ChangedFile x) => x.ChangeType == ChangeType.Unmerged);
			RaiseListDataChangedIfNeeded(unstagedFiles, stagedFiles);
			if (selectFirstAvailableFile)
			{
				RefreshSelection();
			}
			RefreshStageAllButton();
			RefreshStageButtons();
		}

		public async Task SetDataAsync(ChangedFile[] unstagedFiles, ChangedFile[] stagedFiles, bool selectFirstAvailableFile = true)
		{
			await UnstagedFilesFileListUserControl.SetItemSourceAsync(unstagedFiles, forceRefresh: false, unstagedFiles.Length != 0);
			await StagedFilesFileListUserControl.SetItemSourceAsync(stagedFiles, forceRefresh: false, stagedFiles.Length != 0);
			ContainsUnmergedItems = unstagedFiles.Any((ChangedFile x) => x.ChangeType == ChangeType.Unmerged);
			RaiseListDataChangedIfNeeded(unstagedFiles, stagedFiles);
			if (selectFirstAvailableFile)
			{
				RefreshSelection();
			}
			RefreshStageAllButton();
			RefreshStageButtons();
		}

		// Compare exact file identities without allocating a concatenated string for
		// the whole workspace. Filenames can themselves contain the old separators.
		private void RaiseListDataChangedIfNeeded(ChangedFile[] unstagedFiles, ChangedFile[] stagedFiles)
		{
			if (UnstagedItemsCount != unstagedFiles.Length)
				UnstagedTotal.Text = unstagedFiles.Length.ToString();
			if (StagedItemsCount != stagedFiles.Length)
				StagedTotal.Text = stagedFiles.Length.ToString();
			UnstagedItemsCount = unstagedFiles.Length;
			StagedItemsCount = stagedFiles.Length;
			bool changed = UpdateSnapshot(ref _lastUnstaged, unstagedFiles);
			changed |= UpdateSnapshot(ref _lastStaged, stagedFiles);
			if (changed)
				StagedFilesItemSourceChanged?.Invoke(this, EventArgs.Empty);
		}

		internal static bool UpdateSnapshot(ref (string Path, ChangeType Change)[] snapshot, ChangedFile[] files)
		{
			bool changed = snapshot == null || snapshot.Length != files.Length;
			if (changed)
				snapshot = new (string, ChangeType)[files.Length];

			for (int i = 0; i < files.Length; i++)
			{
				var file = files[i];
				if (snapshot[i].Change == file.ChangeType && snapshot[i].Path == file.Path)
					continue;
				snapshot[i] = (file.Path, file.ChangeType);
				changed = true;
			}
			return changed;
		}

		public void ApplyLocalization()
		{
			string language = ForkPlusSettings.Default.UiLanguage;
			UnstagedTitleTextBlock.Text = Preferences.PreferencesLocalization.Translate("Unstaged", language);
			StagedTitleTextBlock.Text = Preferences.PreferencesLocalization.Translate("Staged", language);
			FilterTextBox.Placeholder = Preferences.PreferencesLocalization.Translate("Filter", language);
		}

		public void RefreshStageAllButton()
		{
			if (UnstagedFilesFileListUserControl.ContainsVisibleItems)
			{
				StageAllButton.IsEnabled = Enabled;
				global::Avalonia.Controls.ToolTip.SetTip(StageAllButton,Preferences.PreferencesLocalization.Translate("Stage All", ForkPlusSettings.Default.UiLanguage));
				StageAllButtonIcon.SetResourceReference(Image.SourceProperty, StageAllIconName);
			}
			else if (!IsTaskFiltered && StagedFilesFileListUserControl.ContainsVisibleItems)
			{
				StageAllButton.IsEnabled = Enabled;
				global::Avalonia.Controls.ToolTip.SetTip(StageAllButton,Preferences.PreferencesLocalization.Translate("Unstage All", ForkPlusSettings.Default.UiLanguage));
				StageAllButtonIcon.SetResourceReference(Image.SourceProperty, UnstageAllIconName);
			}
			else
			{
				StageAllButton.Disable();
			}
		}

		public void RefreshStageButtons()
		{
			StagedHeading.Classes.Set("current", IsStagedListSelected);
			UnstagedHeading.Classes.Set("current", IsUnstagedListSelected);
			if (KeyboardHelper.IsShiftDown)
			{
				StageButton.Content = Preferences.PreferencesLocalization.Translate("Stage All", ForkPlusSettings.Default.UiLanguage);
				UnstageButton.Content = Preferences.PreferencesLocalization.Translate("Unstage All", ForkPlusSettings.Default.UiLanguage);
				Button stageButton = StageButton;
				int isEnabled;
				if (Enabled)
				{
					ChangedFile[] items = UnstagedFilesFileListUserControl.Items;
					isEnabled = ((((items != null && items.Length != 0) ? 1 : 0) > (false ? 1 : 0)) ? 1 : 0);
				}
				else
				{
					isEnabled = 0;
				}
				stageButton.IsEnabled = (byte)isEnabled != 0;
				Button unstageButton = UnstageButton;
				int isEnabled2;
				if (Enabled)
				{
					ChangedFile[] items2 = StagedFilesFileListUserControl.Items;
					isEnabled2 = ((((items2 != null && items2.Length != 0) ? 1 : 0) > (false ? 1 : 0)) ? 1 : 0);
				}
				else
				{
					isEnabled2 = 0;
				}
				unstageButton.IsEnabled = (byte)isEnabled2 != 0;
			}
			else
			{
			StageButton.Content = Preferences.PreferencesLocalization.Translate("Stage", ForkPlusSettings.Default.UiLanguage);
		UnstageButton.Content = Preferences.PreferencesLocalization.Translate("Unstage", ForkPlusSettings.Default.UiLanguage);
		// v3.8.1：开启"显示完整工作目录"时，选中全是未变更文件则 Stage 按钮置灰（只读）
		// 修复（2026-09-10，"未暂存区选中文件夹时右上角 Stage 按钮点不动"）：
		// 此前条件含 !x.IsDirectory，选中文件夹（目录）时直接置灰。但 StageSelectedFiles 走
		// ExpandedSelectedUnstagedFiles 把目录展开成其内文件再暂存——目录本就是可暂存单元，
		// 不应置灰。UnstageButton 那侧用 SelectedItems.Length != 0（含目录）就启用，两侧应一致。
		// 改为：选中目录（无论 ChangeType）或非目录且非 Unchanged 的文件，都启用 Stage 按钮。
		StageButton.IsEnabled = Enabled && UnstagedFilesFileListUserControl.SelectedItems.Any((ChangedFile x) => x.IsDirectory || x.ChangeType != ChangeType.Unchanged);
		UnstageButton.IsEnabled = Enabled && StagedFilesFileListUserControl.SelectedItems.Length != 0;
		}
		}

		public void FocusActiveListView()
		{
			if (UnstagedFilesFileListUserControl.SelectedItems.Length != 0)
			{
				UnstagedFilesFileListUserControl.FocusSelectedElement();
			}
			else if (StagedFilesFileListUserControl.SelectedItems.Length != 0)
			{
				StagedFilesFileListUserControl.FocusSelectedElement();
			}
		}

		public void SelectNext()
		{
			if (IsStagedListSelected)
			{
				StagedFilesFileListUserControl.SelectNextFile();
			}
			else if (IsUnstagedListSelected)
			{
				UnstagedFilesFileListUserControl.SelectNextFile();
			}
		}

		public void SelectPrevious()
		{
			if (IsStagedListSelected)
			{
				StagedFilesFileListUserControl.SelectPreviousFile();
			}
			else if (IsUnstagedListSelected)
			{
				UnstagedFilesFileListUserControl.SelectPreviousFile();
			}
		}

		private void RefreshSelection()
		{
			if (UnstagedFilesFileListUserControl.SelectedItems.Length == 0 && StagedFilesFileListUserControl.SelectedItems.Length == 0)
			{
				if (UnstagedFilesFileListUserControl.Items.Length != 0 && UnstagedFilesFileListUserControl.SelectFirstAvailableFile())
				{
					UnstagedFilesFileListUserControl.FocusSelectedElement();
				}
				else if (StagedFilesFileListUserControl.Items.Length != 0 && StagedFilesFileListUserControl.SelectFirstAvailableFile())
				{
					StagedFilesFileListUserControl.FocusSelectedElement();
				}
			}
		}

		private void StageFilesFileListUserControl_SelectionChanged(object sender, FileListEventArgs arg)
		{
			if (!_stopHandlingSelectionEvents)
			{
				_stopHandlingSelectionEvents = true;
				UnstagedFilesFileListUserControl.ClearSelection();
				_stopHandlingSelectionEvents = false;
				SelectionChanged?.Invoke(this, arg);
				RefreshStageButtons();
			}
		}

		private void StageFilesFileListUserControl_ItemDoubleClick(object sender, FileListEventArgs arg)
		{
			this.Unstage?.Invoke(this, EventArgs.Empty);
		}

		private void StageFilesFileListUserControl_ItemsDrop(object sender, FileListTreeView.DropEventArgs arg)
		{
			this.Stage?.Invoke(this, EventArgs.Empty);
		}

		private void UnstageFilesFileListUserControl_SelectionChanged(object sender, FileListEventArgs arg)
		{
			if (!_stopHandlingSelectionEvents)
			{
				_stopHandlingSelectionEvents = true;
				StagedFilesFileListUserControl.ClearSelection();
				_stopHandlingSelectionEvents = false;
				SelectionChanged?.Invoke(this, arg);
				RefreshStageButtons();
			}
		}

		private void UnstageFilesFileListUserControl_ItemDoubleClick(object sender, FileListEventArgs arg)
		{
			this.Stage?.Invoke(this, EventArgs.Empty);
		}

		private void UnstageFilesFileListUserControl_ItemsDrop(object sender, FileListTreeView.DropEventArgs arg)
		{
			this.Unstage?.Invoke(this, EventArgs.Empty);
		}

		private void StageButton_Click(object sender, RoutedEventArgs e)
		{
			if (KeyboardHelper.IsShiftDown)
			{
				this.StageAll?.Invoke(this, EventArgs.Empty);
			}
			else
			{
				this.Stage?.Invoke(this, EventArgs.Empty);
			}
		}

		private void UnstageButton_Click(object sender, RoutedEventArgs e)
		{
			if (KeyboardHelper.IsShiftDown)
			{
				this.UnstageAll?.Invoke(this, EventArgs.Empty);
			}
			else
			{
				this.Unstage?.Invoke(this, EventArgs.Empty);
			}
		}

		private void UnstagedFilesFileListUserControl_ContextMenuOpening(object sender, global::Avalonia.Input.ContextRequestedEventArgs e)
		{
			Point point;
			Point? position = e.TryGetPosition(UnstagedFilesFileListUserControl.TreeView, out point) ? point : null;
			if (OpenFileListContextMenu(UnstagedFilesFileListUserControl, e.Source, position, UnstagedFilesContextMenuOpening))
			{
				e.Handled = true;
				return;
			}
			e.Handled = true;
			UnstagedFilesFileListUserControl.ContextMenu?.Close();
		}

		private void StagedFilesFileListUserControl_ContextMenuOpening(object sender, global::Avalonia.Input.ContextRequestedEventArgs e)
		{
			Point point;
			Point? position = e.TryGetPosition(StagedFilesFileListUserControl.TreeView, out point) ? point : null;
			if (OpenFileListContextMenu(StagedFilesFileListUserControl, e.Source, position, StagedFilesContextMenuOpening))
			{
				e.Handled = true;
				return;
			}
			e.Handled = true;
			StagedFilesFileListUserControl.ContextMenu?.Close();
		}

		private void UnstagedFilesFileListUserControl_ContextMenuPointerPressed(object sender, PointerPressedEventArgs e)
		{
			if (!IsRightButtonPress(e, UnstagedFilesFileListUserControl.TreeView))
			{
				return;
			}
			e.Handled = true;
			UnstagedFilesFileListUserControl.ContextMenu?.Close();
			if (!OpenFileListContextMenu(UnstagedFilesFileListUserControl, e.Source, e.GetPosition(UnstagedFilesFileListUserControl.TreeView), UnstagedFilesContextMenuOpening))
			{
				UnstagedFilesFileListUserControl.ContextMenu?.Close();
			}
		}

		private void StagedFilesFileListUserControl_ContextMenuPointerPressed(object sender, PointerPressedEventArgs e)
		{
			if (!IsRightButtonPress(e, StagedFilesFileListUserControl.TreeView))
			{
				return;
			}
			e.Handled = true;
			StagedFilesFileListUserControl.ContextMenu?.Close();
			if (!OpenFileListContextMenu(StagedFilesFileListUserControl, e.Source, e.GetPosition(StagedFilesFileListUserControl.TreeView), StagedFilesContextMenuOpening))
			{
				StagedFilesFileListUserControl.ContextMenu?.Close();
			}
		}

		private void FileListSettingsDropdownButton_ContextMenuOpened(object sender, RoutedEventArgs e)
		{
			this.FileListSettingsMenuOpened?.Invoke(this, FileListSettingsDropdownButton.ContextMenu);
		}

		private void UnstagedFilesFileListUserControl_ColumnHeaderSizeChanged(object sender, EventArgs e)
		{
			StagedFilesFileListUserControl.RestoreGridViewColumnWidth();
		}

		private void StagedFilesFileListUserControl_ColumnHeaderSizeChanged(object sender, EventArgs e)
		{
			UnstagedFilesFileListUserControl.RestoreGridViewColumnWidth();
		}

		private void RefreshFileListMode()
		{
			FileListsMode = ForkPlusSettings.Default.FileListMode;
		}

		public void RefreshUnstagedStatusLabel(bool hideUntrackedFiles, bool showIgnoredFiles)
		{
			if (hideUntrackedFiles)
			{
				UnstagedStatusTextBlock.Text = Preferences.PreferencesLocalization.Current("untracked files hidden");
			}
			else if (showIgnoredFiles)
			{
				UnstagedStatusTextBlock.Text = Preferences.PreferencesLocalization.Current("ignored files included");
			}
			else
			{
				UnstagedStatusTextBlock.Text = string.Empty;
			}
		}

		private bool OpenFileListContextMenu(FileListUserControl fileList, object source, Point? position, EventHandler<ContextMenu> opening)
		{
			if (!TrySelectContextMenuTarget(fileList, source, position))
			{
				return false;
			}
			ContextMenu contextMenu = fileList.ContextMenu;
			if (contextMenu == null)
			{
				return false;
			}
			opening?.Invoke(this, contextMenu);
			if (contextMenu.Items.Count == 0)
			{
				return false;
			}
			contextMenu.PlacementTarget = fileList.TreeView;
			global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AttachAutoDismiss(contextMenu, fileList.TreeView);
			contextMenu.Open();
			return true;
		}

		private static bool TrySelectContextMenuTarget(FileListUserControl fileList, object source, Point? position)
		{
			TreeViewControlItem container = FindVisualAncestorOrSelf<TreeViewControlItem>(source as global::Avalonia.Visual);
			if (container == null && position.HasValue)
			{
				container = fileList.TreeView.GetContainerAtPoint<TreeViewControlItem>(position.Value);
			}
			if (container?.DataContext is not MultiselectionTreeViewItem item)
			{
				return false;
			}
			if (item.IsSelected)
			{
				return true;
			}
			fileList.TreeView.SelectedItems.Clear();
			fileList.TreeView.SelectedItems.Add(item);
			fileList.TreeView.SelectedItem = item;
			return true;
		}

		private static bool IsRightButtonPress(PointerPressedEventArgs e, Control relativeTo)
		{
			PointerPointProperties properties = e.GetCurrentPoint(relativeTo).Properties;
			return properties.IsRightButtonPressed || properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed;
		}

		private static T FindVisualAncestorOrSelf<T>(global::Avalonia.Visual visual) where T : class
		{
			for (global::Avalonia.Visual current = visual; current != null; current = global::Avalonia.VisualTree.VisualExtensions.GetVisualParent(current))
			{
				if (current is T match)
				{
					return match;
				}
			}
			return null;
		}

		private void StageAllButton_Click(object sender, RoutedEventArgs e)
		{
			if (UnstagedFilesFileListUserControl.ContainsVisibleItems)
			{
				this.StageAll?.Invoke(this, EventArgs.Empty);
				RefreshStageAllButton();
			}
			else if (!IsTaskFiltered && StagedFilesFileListUserControl.ContainsVisibleItems)
			{
				this.UnstageAll?.Invoke(this, EventArgs.Empty);
				RefreshStageAllButton();
			}
		}

		private void ShowDiffPopupButton_Click(object sender, RoutedEventArgs e)
		{
			ShowDiffPopup?.Invoke(this, EventArgs.Empty);
		}

		private void FilterButton_Click(object sender, RoutedEventArgs e)
		{
			if (FilterTextBox.IsAnimationPlaceholderVisible)
			{
				FilterTextBox.HideWithAnimation();
			}
			else
			{
				FilterTextBox.ShowWithAnimation();
			}
		}

		private void UpdateFilter(string filterString)
		{
			UnstagedFilesFileListUserControl.FilterString = filterString;
			StagedFilesFileListUserControl.FilterString = filterString;
			RefreshStageAllButton();
		}

	}
}
