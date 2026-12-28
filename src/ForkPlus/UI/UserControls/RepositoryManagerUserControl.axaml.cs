using System;
using ForkPlus.UI.WpfCompat;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using ForkPlus.Git.Commands;
using System.IO;
using System.Threading;
using Avalonia.Automation;
using Avalonia.Interactivity;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class RepositoryManagerUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		public static readonly RepositoryManagerUserControlCommands Commands = new RepositoryManagerUserControlCommands();

		private bool _handleExpandEvents = true;

		private readonly Dictionary<string, RepositoryManagerRepositoryItem> _rows = new(WorkspaceScanner.PathComparer);
		private CancellationTokenSource _validation;
		private string _beforeFilter;
		private bool _beforeRecent;
		private bool _restoreSearchFocus;
		internal bool IsFiltering => !string.IsNullOrEmpty(RepositoriesTreeView.FilterString);

		private readonly RepositoryManagerTreeViewItem _root;

		private readonly RepositoryManagerTreeViewItem _repositories;

		private readonly RepositoryManagerTreeViewItem _recent;

		public RepositoryManagerRepositoryItem SelectedRepository => RepositoriesTreeView.SelectedItem as RepositoryManagerRepositoryItem;

		public RepositoryManagerTreeViewItem[] SelectedItems
		{
			get
			{
				IList selectedItems = RepositoriesTreeView.SelectedItems;
				List<RepositoryManagerTreeViewItem> list = new List<RepositoryManagerTreeViewItem>(selectedItems.Count);
				foreach (object item2 in selectedItems)
				{
					if (item2 is RepositoryManagerTreeViewItem item)
					{
						list.Add(item);
					}
				}
				return list.ToArray();
			}
		}

		public RepositoryManagerUserControl() : this(true) { }

		internal RepositoryManagerUserControl(bool rescanSources)
		{
			InitializeComponent();
			RepositoryDetailsUserControl.RepositoryManagerUserControl = this;
			RepositoriesTreeView.AllowDragDrop = true;
			_root = new RepositoryManagerTreeViewItem(null)
			{
				Title = string.Empty
			};
			_recent = new RepositoryManagerSectionItem(_root, "Recent");
			_repositories = new RepositoryManagerRepositorySectionItem(_root, "Repositories", this);
			_root.IsExpanded = true;
			_recent.IsExpanded = true;
			_repositories.IsExpanded = true;
			_root.Children.Add(_recent);
			_root.Children.Add(_repositories);
			RepositoriesTreeView.RootItem = _root;
			RepositoriesTreeView.SizeChanged += delegate
			{
				ScheduleStretchRepositoryTreeItems();
			};
			RepositoriesTreeView.RememberExpandedItems = true;
			RepositoryActions.SizeChanged += (_, _) => UpdateActionLabels();
			SizeChanged += (_, e) => RepositoryManagerGrid.ColumnDefinitions[0].MaxWidth = Math.Max(200, e.NewSize.Width - 338);
			RepositoryFilter.GotFocus += (_, _) => _restoreSearchFocus = true;
			RepositoriesTreeView.GotFocus += (_, _) => _restoreSearchFocus = false;
			RepositoryDetailsUserControl.GotFocus += (_, _) => _restoreSearchFocus = false;
			RepositoriesTreeView.ContainerPrepared += (_, e) =>
			{
				if (e.Container is TreeViewControlItem row) StretchRepositoryTreeItem(row);
			};
			ApplyLocalization();
			Refresh(restoreSelection: false);
			base.Loaded += delegate
			{
				RestoreTreeViewColumnWidth();
				if (_validation == null || _validation.IsCancellationRequested) ValidateRows();
				ScheduleStretchRepositoryTreeItems();
				if (SelectedRepository == null) SelectFirstMatch();
				if (IsFiltering && _restoreSearchFocus) RepositoryFilter.Focus();
			};
			DetachedFromVisualTree += (_, _) => _validation?.Cancel();
			GridSplitter.DragCompleted += delegate
			{
				SaveTreeViewColumnWidth();
			};
			RepositoriesTreeView.AddCommandBinding(Commands.OpenRepository.CreateShortcutCommandBinding(delegate
			{
				Commands.OpenRepository.Execute(SelectedRepository?.Repository);
			}));
			RepositoriesTreeView.AddCommandBinding(Commands.RenameRepository.CreateShortcutCommandBinding(delegate
			{
				if (SelectedItems.Length == 1 && SelectedItems[0] is RepositoryManagerRepositoryItem itemToRename)
				{
					Commands.RenameRepository.Execute(itemToRename);
				}
			}));
			RepositoriesTreeView.AddCommandBinding(Commands.RemoveRepository.CreateShortcutCommandBinding(delegate
			{
				var items = SelectedItems;
				if (items.Length > 0 && (items[0] is RepositoryManagerRepositoryItem ||
					!IsFiltering && items[0] is RepositoryManagerRepositoryFolderItem) && SameType(items) && SameParent(items))
				{
					Commands.RemoveRepository.Execute(this, items);
				}
			}));
			RepositoriesTreeView.ContextRequested += (_, e) => e.Handled = true;
			RepositoriesTreeView.AddHandler(InputElement.PointerPressedEvent, new EventHandler<PointerPressedEventArgs>(RepositoriesTreeView_ContextMenuPointerPressed), global::Avalonia.Interactivity.RoutingStrategies.Tunnel | global::Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
			WeakEventManager<NotificationCenter, EventArgs<string>>.AddHandler(NotificationCenter.Current, "RepositoryNameChanged", RepositoryNameChanged);
			WeakEventManager<NotificationCenter, EventArgs<RepositoryManager.Repository>>.AddHandler(NotificationCenter.Current, "RepositoryColorChanged", RepositoryColorChanged);
			WeakEventManager<NotificationCenter, EventArgs>.AddHandler(NotificationCenter.Current, "RepositoryManagerRepositoriesUpdated", RepositoriesChanged);
			if (rescanSources && RepositoryManager.Instance.SourceDirs.Length > 0)
				Task.Run(() => new RescanUserRepositoriesCommand().Execute(this));
		}

		public void ApplyLocalization()
		{
			RepositoryManagerTitleTextBlock.Text = T("Repository Manager");
			static double Label(Button action, TextBlock text, string caption, string description)
			{
				text.Text = T(caption);
				string title = T(description).TrimEnd('.');
				AutomationProperties.SetName(action, title);
				ToolTip.SetTip(action, title);
				return new global::Avalonia.Media.FormattedText(text.Text, System.Globalization.CultureInfo.CurrentUICulture,
					global::Avalonia.Media.FlowDirection.LeftToRight, new global::Avalonia.Media.Typeface(text.FontFamily), 12, global::Avalonia.Media.Brushes.Black).Width;
			}
			var open = Label(OpenAction, OpenLabel, "Open", "Open Repository...");
			var clone = Label(CloneAction, CloneLabel, "Clone", "Clone...");
			var create = Label(CreateAction, CreateLabel, "Create", "Init New Repository...");
			_minActionWidth = 34 + Math.Max(open, Math.Max(clone, create));
			UpdateActionLabels();
			RepositoryFilter.Placeholder = T("Search by repository name or path");
			AutomationProperties.SetName(RepositoryFilter, RepositoryFilter.Placeholder);
			AutomationProperties.SetName(ClearFilterButton, T("Clear repository filter"));
			ToolTip.SetTip(ClearFilterButton, T("Clear repository filter"));
			_recent.Title = T("Recent");
			_repositories.Title = T("Repositories");
			UpdateResults();
			RepositoryDetailsUserControl.ApplyLocalization();
		}

		private static string T(string text) => PreferencesLocalization.Current(text);

		private double _minActionWidth;

		private void UpdateActionLabels()
		{
			double width = (RepositoryActions.Bounds.Width - 10) / 3;
			bool show = width <= 0 || width >= _minActionWidth;
			OpenLabel.IsVisible = CloneLabel.IsVisible = CreateLabel.IsVisible = show;
		}

		private void OpenRepository_Click(object sender, RoutedEventArgs e) => MainWindow.Commands.OpenRepository.Execute();
		private void CloneRepository_Click(object sender, RoutedEventArgs e) => MainWindow.Commands.ShowCloneWindow.Execute();
		private void CreateRepository_Click(object sender, RoutedEventArgs e) => MainWindow.Commands.ShowCreateRepositoryWindow.Execute();

		public void Refresh(bool restoreSelection = true)
		{
			_validation?.Cancel();
			string path = restoreSelection ? SelectedRepository?.Path : null;
			bool recent = SelectedRepository?.Parent == _recent;
			var manager = RepositoryManager.Instance;
			var repositories = manager.Repositories;
			_handleExpandEvents = false;
			try
			{
				RepositoriesTreeView.SelectedItems.Clear();
				RepositoriesTreeView.LastClickedItem = null;
				_recent.Children.Clear();
				_repositories.Children.Clear();
				_rows.Clear();
				CreateRepositoryItems(repositories, manager.SourceDirs);
				RepositoriesTreeView.SetExpandedItems(ForkPlusSettings.Default.RepositoryManagerTreeViewExpandedItems);
				if (IsFiltering)
				{
					RepositoriesTreeView.Refilter();
					_root.ExpandAllChildren();
				}
				UpdateResults();
				if (!SelectPath(path, recent) && (IsFiltering || restoreSelection && IsLoaded))
					SelectFirstMatch();
				if (SelectedRepository == null) RepositoryDetailsUserControl.ShowDetails(null);
			}
			finally
			{
				_handleExpandEvents = true;
			}
			ScheduleStretchRepositoryTreeItems();
			if (IsLoaded) ValidateRows();
		}

		private void UpdateResults()
		{
			int total = _rows.Count;
			int count = IsFiltering ? _rows.Values.Count(row => !row.IsHidden) : total;
			RepositoryCount.Text = IsFiltering ? $"{count} / {total}" : total.ToString();
			_recent.IsHidden = IsFiltering || _recent.Children.Count == 0;
			ClearFilterButton.IsVisible = !string.IsNullOrEmpty(RepositoryFilter.Text);
			FallbackView.IsVisible = count == 0;
			RepositoriesTreeView.IsVisible = count > 0;
			FallbackMessage.Text = T(IsFiltering ? "No matching repositories" : "Drop repository here to add");
			FallbackAction.IsVisible = IsFiltering;
			FallbackAction.Content = T("Clear repository filter");
		}

		private void ClearFilter(object sender, RoutedEventArgs e)
		{
			RepositoryFilter.Text = "";
			ApplyFilter();
			RepositoryFilter.Focus();
		}

		internal void FocusFilter()
		{
			RepositoryFilter.Focus();
			RepositoryFilter.SelectAll();
		}

		private void FilterChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

		private void ApplyFilter()
		{
			string filter = PathHelper.Normalize(RepositoryFilter.Text?.Trim() ?? "");
			if (string.Equals(filter, RepositoriesTreeView.FilterString ?? "", StringComparison.Ordinal))
			{
				ClearFilterButton.IsVisible = !string.IsNullOrEmpty(RepositoryFilter.Text);
				return;
			}
			if (!IsFiltering)
			{
				_beforeFilter = SelectedRepository?.Path;
				_beforeRecent = SelectedRepository?.Parent == _recent;
			}
			string preferred = filter.Length == 0 ? _beforeFilter : SelectedRepository?.Path;
			_handleExpandEvents = false;
			try
			{
				RepositoriesTreeView.SelectedItems.Clear();
				RepositoriesTreeView.LastClickedItem = null;
				RepositoriesTreeView.FilterString = filter;
				UpdateResults();
				if (!SelectPath(preferred, !IsFiltering && _beforeRecent)) SelectFirstMatch();
			}
			finally { _handleExpandEvents = true; }
		}

		private void FilterKeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Down or Key.Up or Key.Enter)) return;
			e.Handled = true;
			// TextChanged is posted. Flush pending edits before resolving an Enter press.
			ApplyFilter();
			if (e.Key == Key.Enter)
			{
				if (SelectedRepository != null && !SelectedRepository.IsHidden)
					Commands.OpenRepository.Execute(SelectedRepository.Repository);
				return;
			}
			int delta = e.Key == Key.Down ? 1 : -1;
			var tree = RepositoriesTreeView;
			for (int i = tree.SelectedIndex < 0 ? (delta > 0 ? 0 : tree.Items.Count - 1) : tree.SelectedIndex + delta;
				i >= 0 && i < tree.Items.Count; i += delta)
			{
				if (tree.Items[i] is not RepositoryManagerRepositoryItem row) continue;
				tree.SelectedItem = row;
				tree.ScrollIntoView(row);
				break;
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (!e.Handled && e.Key == Key.F && e.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control))
			{
				FocusFilter();
				e.Handled = true;
			}
			else if (!e.Handled && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None &&
				!string.IsNullOrEmpty(RepositoryFilter.Text) && SelectedRepository?.IsInEditMode != true)
			{
				ClearFilter(this, e);
				e.Handled = true;
			}
			else base.OnKeyDown(e);
		}

		private void ScheduleStretchRepositoryTreeItems()
		{
			Dispatcher.UIThread.Post(() =>
			{
				foreach (var item in RepositoriesTreeView.GetRealizedContainers().OfType<TreeViewControlItem>())
					StretchRepositoryTreeItem(item);
			}, DispatcherPriority.Background);
		}

		private void StretchRepositoryTreeItem(TreeViewControlItem item)
		{
			double width = RepositoriesTreeView.Bounds.Width - 4;
			if (width <= 0) return;
			if (Math.Abs(item.MinWidth - width) > 0.5) item.MinWidth = width;
			if (double.IsNaN(item.Width) || Math.Abs(item.Width - width) > 0.5) item.Width = width;
		}

		private void CreateRepositoryItems(RepositoryManager.Repository[] repositories, string[] sources)
		{
			var order = NumericIgnoreCaseStringComparer.Comparer;
			var roots = new Dictionary<string, RepositoryManagerTreeViewItem>(WorkspaceScanner.PathComparer);
			if (sources.Length > 1)
			{
				var sorted = sources.OrderBy(s => s, order).ToArray();
				foreach (var (sourceDir, title) in sorted.Zip(RemoveCommonPrefix(sorted)))
				{
					var source = new RepositoryManagerSourceDirectoryItem(this, title, sourceDir, _repositories);
					if (roots.TryAdd(sourceDir, source)) _repositories.Children.Add(source);
				}
			}
			var duplicates = repositories.GroupBy(r => r.Name(), StringComparer.OrdinalIgnoreCase)
				.Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
			var workspaces = (ForkPlusSettings.Default.GitMm.Workspaces ?? Array.Empty<string>())
				.Where(s => !string.IsNullOrWhiteSpace(s)).Select(PathHelper.Normalize).ToHashSet(WorkspaceScanner.PathComparer);
			foreach (var repository in repositories.OrderBy(r => r.Name(), order).ThenBy(r => r.Path, StringComparer.Ordinal))
			{
				if (_rows.ContainsKey(repository.Path)) continue;
				var location = RepositoryManager.Locate(repository.Path, sources);
				RepositoryManagerTreeViewItem parent = _repositories;
				if (location.Source != null && roots.TryGetValue(location.Source, out var root)) parent = root;
				if (location.Folder != null)
					foreach (string part in location.Folder.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
						parent = FindOrCreateFolder(parent, part);
				string hint = duplicates.Contains(repository.Name()) ? Path.GetFileName(Path.GetDirectoryName(repository.Path)) : null;
				var row = new RepositoryManagerRepositoryItem(repository, parent, workspaces.Contains(repository.Path), false, hint);
				_rows.Add(repository.Path, row);
				parent.Children.Add(row);
			}
			foreach (var row in _rows.Values.Where(r => r.Repository.Opened.HasValue)
				.OrderByDescending(r => r.Repository.Opened).Take(5))
				_recent.Children.Add(new RepositoryManagerRepositoryItem(row.Repository, _recent, row.IsGitMmWorkspace, true, row.FolderHint));
		}

		private async void ValidateRows()
		{
			using var request = _validation = new CancellationTokenSource();
			try
			{
				// Never probe a filesystem from the layout or filter paths. Work through recent
				// repositories first and share each result between its two visible rows.
				var recent = _recent.Children.OfType<RepositoryManagerRepositoryItem>()
					.ToDictionary(row => row.Path, WorkspaceScanner.PathComparer);
				string[] paths = recent.Keys.Concat(_rows.Keys).Distinct(WorkspaceScanner.PathComparer).ToArray();
				string[] known = (ForkPlusSettings.Default.GitMm.Workspaces ?? Array.Empty<string>()).ToArray();
				string active = ForkPlusSettings.Default.GitMm.ActiveWorkspace;
				var manager = RepositoryManager.Instance;
				var ignored = manager.Ignore.ToHashSet(WorkspaceScanner.PathComparer);
				if (known.Length > 0)
				{
					var workspaces = await Task.Run(() => known.Where(path => !request.IsCancellationRequested &&
						!string.IsNullOrWhiteSpace(path) && !ignored.Contains(PathHelper.Normalize(path)) &&
						GitMmUserControl.IsGitMmWorkspace(path)).ToArray(), request.Token);
					if (request.IsCancellationRequested) return;
					int count = manager.Repositories.Length;
					manager.AddRepositories(workspaces);
					bool changed = count != manager.Repositories.Length;
					if (workspaces.Contains(active, WorkspaceScanner.PathComparer) &&
						manager.FindRepository(active)?.Opened == null)
					{
						manager.AddOrUpdateLastOpened(active);
						changed = true;
					}
					if (changed)
					{
						manager.Save();
						Refresh();
						return;
					}
				}
				foreach (var batch in paths.Chunk(32))
				{
					var results = await Task.Run(() => batch.Select(path =>
					{
						request.Token.ThrowIfCancellationRequested();
						bool mm = GitMmUserControl.IsGitMmWorkspace(path);
						bool valid = mm || new ValidateRepositoryPathGitCommand().Execute(path) != RepositoryValidState.Invalid;
						return (path, mm, valid);
					}).ToArray(), request.Token);
					if (request.IsCancellationRequested) return;
					bool labelsChanged = false;
					foreach (var (path, mm, valid) in results)
					{
						var row = _rows[path];
						labelsChanged |= row.IsGitMmWorkspace != mm;
						row.SetValidation(mm, valid);
						if (recent.TryGetValue(path, out var copy)) copy.SetValidation(mm, valid);
					}
					if (labelsChanged && IsFiltering)
					{
						RepositoriesTreeView.Refilter();
						UpdateResults();
						if (SelectedRepository == null || SelectedRepository.IsHidden) SelectFirstMatch();
					}
				}
			}
			catch (OperationCanceledException) when (request.IsCancellationRequested) { }
			catch (Exception ex) { Log.Error("Failed to validate repository list", ex); }
			finally
			{
				if (_validation == request) _validation = null;
			}
		}

		internal void UpdatePathStatus(string path, bool workspace, bool valid)
		{
			if (!_rows.TryGetValue(path, out var row)) return;
			row.SetValidation(workspace, valid);
			foreach (var item in _recent.Children.OfType<RepositoryManagerRepositoryItem>())
				if (WorkspaceScanner.PathComparer.Equals(item.Path, path)) item.SetValidation(workspace, valid);
		}

		public void OnDirectoryItemIsExpandedChanged()
		{
			if (_handleExpandEvents && !IsFiltering)
			{
				ForkPlusSettings.Default.RepositoryManagerTreeViewExpandedItems = RepositoriesTreeView.GetExpandedItems();
			}
		}

		protected void OnDrop(DragEventArgs e)
		{
			e.Handled = true;
			if (e.WpfData().GetData(DataFormats.FileDrop) is string[] source)
			{
				string[] paths = source.CompactMap((string path) => (GitMmUserControl.IsGitMmWorkspace(path) || new ValidateRepositoryPathGitCommand().Execute(path) == RepositoryValidState.ValidRepository) ? path : null);
				RepositoryManager.Instance.AddRepositories(paths);
				RepositoryManager.Instance.Save();
				Refresh();
			}
		}

		private RepositoryManagerRepositoryFolderItem FindOrCreateFolder(RepositoryManagerTreeViewItem parent, string folderName)
		{
			int num = parent.Children.BinarySearchBy(x =>
			{
				if (x is RepositoryManagerSourceDirectoryItem) return -1;
				if (x is not RepositoryManagerRepositoryFolderItem) return 1;
				int order = NumericIgnoreCaseStringComparer.Comparer.Compare(x.Title, folderName);
				return order != 0 ? order : Math.Sign(WorkspaceScanner.PathComparer.Compare(x.Title, folderName));
			});
			if (num >= 0)
			{
				return (RepositoryManagerRepositoryFolderItem)parent.Children[num];
			}
			RepositoryManagerRepositoryFolderItem repositoryManagerRepositoryFolderItem = new RepositoryManagerRepositoryFolderItem(this, folderName, parent);
			parent.Children.Insert(~num, repositoryManagerRepositoryFolderItem);
			return repositoryManagerRepositoryFolderItem;
		}

		private void RepositoryNameChanged(object sender, EventArgs<string> e)
		{
			Refresh();
			RepositoryDetailsUserControl.RefreshRepositoryName();
		}

		private void RepositoryColorChanged(object sender, EventArgs<RepositoryManager.Repository> e)
		{
			Refresh();
		}

		private void RepositoriesChanged(object sender, EventArgs e)
		{
			Refresh();
		}

		private void RepositoriesListBox_ContextMenuOpening(object sender, global::Avalonia.Input.ContextRequestedEventArgs e)
		{
			Point point;
			if (!TrySelectContextMenuTarget(e.Source, e.TryGetPosition(RepositoriesTreeView, out point) ? point : (Point?)null) || !SetRepositoriesContextMenuItems())
			{
				e.Handled = true;
				RepositoriesTreeView.ContextMenu.Close();
			}
		}

		private void RepositoriesTreeView_ContextMenuPointerPressed(object sender, PointerPressedEventArgs e)
		{
			if (!e.GetCurrentPoint(RepositoriesTreeView).Properties.IsRightButtonPressed)
			{
				return;
			}

			e.Handled = true;
			RepositoriesTreeView.ContextMenu?.Close();
			if (!TrySelectContextMenuTarget(e.Source, e.GetPosition(RepositoriesTreeView)) || !SetRepositoriesContextMenuItems())
			{
				RepositoriesTreeView.ContextMenu?.Close();
				return;
			}
			global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AttachAutoDismiss(RepositoriesTreeView.ContextMenu, RepositoriesTreeView);
			RepositoriesTreeView.ContextMenu.Open();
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
				container = RepositoriesTreeView.GetContainerAtPoint<TreeViewControlItem>(position.Value);
			}
			if (container?.Node is not RepositoryManagerTreeViewItem item)
			{
				return false;
			}

			RepositoriesTreeView.LastClickedItem = item;
			if (!RepositoriesTreeView.SelectedItems.Contains(item))
			{
				RepositoriesTreeView.SelectedItems.Clear();
				RepositoriesTreeView.SelectedItems.Add(item);
				RepositoriesTreeView.SelectedItem = item;
			}
			return true;
		}

		private bool SetRepositoriesContextMenuItems()
		{
			RepositoryManagerTreeViewItem[] array = ClickedItems(RepositoriesTreeView);
			if (array.Length == 0 || IsFiltering && array.Any(x => x is not RepositoryManagerRepositoryItem) || array.ContainsItem((RepositoryManagerTreeViewItem x) => x is RepositoryManagerSectionItem repositoryManagerSectionItem && repositoryManagerSectionItem == _recent))
			{
				return false;
			}

			RepositoriesTreeView.ContextMenu.SetItems(CreateRepositoryContextMenuItems(array));
			return RepositoriesTreeView.ContextMenu.Items.Count > 0;
		}

		private void RepositoriesListBox_MouseDoubleClick(object sender, global::Avalonia.Input.TappedEventArgs e)
		{
			if (!TrySelectContextMenuTarget(e.Source, e.GetPosition(RepositoriesTreeView))) return;
			MultiselectionTreeViewItem lastClickedItem = RepositoriesTreeView.LastClickedItem;
			if (lastClickedItem is RepositoryManagerRepositoryItem repositoryManagerRepositoryItem)
			{
				e.Handled = true;
				Commands.OpenRepository.Execute(repositoryManagerRepositoryItem.Repository);
			}
			else if (lastClickedItem is RepositoryManagerRepositoryFolderItem repositoryManagerRepositoryFolderItem)
			{
				e.Handled = true;
				repositoryManagerRepositoryFolderItem.IsExpanded = !repositoryManagerRepositoryFolderItem.IsExpanded;
			}
			else if (lastClickedItem is RepositoryManagerSectionItem repositoryManagerSectionItem)
			{
				e.Handled = true;
				repositoryManagerSectionItem.IsExpanded = !repositoryManagerSectionItem.IsExpanded;
			}
		}

		private void RepositoriesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			e.Handled = true;
			MultiselectionTreeViewItem[] items = RepositoriesTreeView.SelectedItems.CompactMap((object x) => x as RepositoryManagerRepositoryItem);
			items.RefreshSelectionType();
			RepositoryDetailsUserControl.ShowDetails(SelectedRepository?.Repository);
		}

		public void SelectRepositoryWithPath(string path)
		{
			if (!SelectPath(path, false) && IsFiltering && !string.IsNullOrWhiteSpace(path) &&
				_rows.ContainsKey(PathHelper.Normalize(path)))
			{
				RepositoryFilter.Text = "";
				ApplyFilter();
				SelectPath(path, false);
			}
		}

		public void SelectFirstRepository() => SelectFirstMatch();

		private void SelectFirstMatch()
		{
			var row = RepositoriesTreeView.Items.OfType<RepositoryManagerRepositoryItem>().FirstOrDefault()
				?? _rows.Values.FirstOrDefault(item => !item.IsHidden);
			SelectRow(row);
		}

		private bool SelectPath(string path, bool recent)
		{
			if (string.IsNullOrWhiteSpace(path)) return false;
			path = PathHelper.Normalize(path);
			if (recent && !IsFiltering)
			{
				var copy = _recent.Children.OfType<RepositoryManagerRepositoryItem>()
					.FirstOrDefault(item => WorkspaceScanner.PathComparer.Equals(item.Path, path));
				if (copy != null) { SelectRow(copy); return true; }
			}
			if (!_rows.TryGetValue(path, out var row) || row.IsHidden) return false;
			SelectRow(row);
			return true;
		}

		private void SelectRow(RepositoryManagerRepositoryItem row)
		{
			if (row != null)
				foreach (var parent in row.Ancestors().Reverse()) parent.IsExpanded = true;
			RepositoriesTreeView.SelectedItem = row;
			if (row != null) RepositoriesTreeView.ScrollIntoView(row);
		}

		private static RepositoryManagerTreeViewItem[] ClickedItems(MultiselectionTreeView treeView)
		{
			if (!(treeView.LastClickedItem is RepositoryManagerTreeViewItem repositoryManagerTreeViewItem))
			{
				return new RepositoryManagerTreeViewItem[0];
			}
			if (treeView.SelectedItems.Contains(repositoryManagerTreeViewItem))
			{
				return treeView.SelectedItems.CompactMap((object x) => x as RepositoryManagerTreeViewItem);
			}
			return new RepositoryManagerTreeViewItem[1] { repositoryManagerTreeViewItem };
		}

		private IEnumerable<Control> CreateRepositoryContextMenuItems(RepositoryManagerTreeViewItem[] selectedItems)
		{
			if (selectedItems.Length == 1)
			{
				RepositoryManagerTreeViewItem selectedItem = selectedItems[0];
				if (selectedItem is RepositoryManagerRepositoryItem repositoryItem)
				{
					yield return Commands.OpenRepository.CreateMenuItem(delegate
					{
						Commands.OpenRepository.Execute(repositoryItem.Repository);
					});
					yield return MainWindow.Commands.OpenRepositoryInFileExplorer.CreateMenuItem(delegate
					{
						MainWindow.Commands.OpenRepositoryInFileExplorer.Execute(repositoryItem.Repository.Path);
					});
					yield return new Separator();
					yield return Commands.RenameRepository.CreateMenuItem("Rename Repository", delegate
					{
						Commands.RenameRepository.Execute(repositoryItem);
					});
					yield return Commands.RemoveRepository.CreateMenuItem(delegate
					{
						Commands.RemoveRepository.Execute(this, selectedItems);
					});
				}
				else if (selectedItem is RepositoryManagerRepositoryFolderItem folder)
				{
					List<string> repositories = new List<string>();
					GetNestedRepos(folder, repositories);
					if (repositories.Count > 0)
					{
						yield return Commands.OpenRepositoriesCommand.CreateMenuItem($"Open All ({repositories.Count})", delegate
						{
							Commands.OpenRepositoriesCommand.Execute(repositories);
						});
						yield return new Separator();
					}
					yield return Commands.RemoveRepository.CreateMenuItem(delegate
					{
						Commands.RemoveRepository.Execute(this, selectedItems);
					});
				}
			}
			else if (selectedItems.Length > 1 && SameType(selectedItems) && SameParent(selectedItems))
			{
				yield return Commands.RemoveRepository.CreateMenuItem(delegate
				{
					Commands.RemoveRepository.Execute(this, selectedItems);
				});
			}

			yield return new Separator();
			yield return Commands.RescanRepositories.CreateMenuItem(delegate
			{
				Commands.RescanRepositories.Execute(this);
			});

			if (selectedItems.Length == 1 && selectedItems[0] is RepositoryManagerRepositoryItem repositoryItemForColors)
			{
				yield return new Separator();
				yield return CreateRepositoryColorsMenuItem(repositoryItemForColors.Repository);
			}
		}

		private static void GetNestedRepos(RepositoryManagerRepositoryFolderItem folder, List<string> result)
		{
			foreach (MultiselectionTreeViewItem child in folder.Children)
			{
				if (child is RepositoryManagerRepositoryFolderItem folder2)
				{
					GetNestedRepos(folder2, result);
				}
				else if (child is RepositoryManagerRepositoryItem repositoryManagerRepositoryItem)
				{
					result.Add(repositoryManagerRepositoryItem.Repository.Path);
				}
			}
		}

		private static Control CreateRepositoryColorsMenuItem(RepositoryManager.Repository repository)
		{
			return global::ForkPlus.UI.WpfCompat.StyleCompat.WithStyle(new MenuItem
			{
				Header = new RepositoryColorsUserControl(repository)			},global::ForkPlus.UI.Theme.CustomContentMenuItemStyle
);
		}

		private static bool SameType(RepositoryManagerTreeViewItem[] items)
		{
			RepositoryManagerTreeViewItem repositoryManagerTreeViewItem = items.FirstItem();
			if (repositoryManagerTreeViewItem == null)
			{
				return true;
			}
			bool flag = repositoryManagerTreeViewItem is RepositoryManagerRepositoryFolderItem;
			for (int i = 1; i < items.Length; i++)
			{
				if (!(items[i] is RepositoryManagerRepositoryFolderItem) && flag)
				{
					return false;
				}
				if (!(items[i] is RepositoryManagerRepositoryItem) && !flag)
				{
					return false;
				}
			}
			return true;
		}

		private static bool SameParent(RepositoryManagerTreeViewItem[] items)
		{
			RepositoryManagerTreeViewItem repositoryManagerTreeViewItem = items.FirstItem()?.Parent;
			for (int i = 0; i < items.Length; i++)
			{
				if (items[i].Parent != repositoryManagerTreeViewItem)
				{
					return false;
				}
			}
			return true;
		}

		private void RestoreTreeViewColumnWidth()
		{
			double repositoryManagerTreeViewColumnWidth = ForkPlusSettings.Default.RepositoryManagerTreeViewColumnWidth;
			RepositoryManagerGrid.ColumnDefinitions[0].Width = new GridLength(repositoryManagerTreeViewColumnWidth, GridUnitType.Pixel);
		}

		private void SaveTreeViewColumnWidth()
		{
			double value = RepositoryManagerGrid.ColumnDefinitions[0].Width.Value;
			ForkPlusSettings.Default.RepositoryManagerTreeViewColumnWidth = value;
			ForkPlusSettings.Default.Save();
		}

		private string[] RemoveCommonPrefix(string[] paths)
		{
			if (paths.Length <= 1)
			{
				return paths;
			}
			string[][] array = paths.Map(x => PathHelper.Normalize(x).TrimEnd(Path.DirectorySeparatorChar).Split(Path.DirectorySeparatorChar));
			int num = ((array.Length != 0) ? array.Map((string[] x) => x.Length).Min() : 0);
			int commonPrefixLength = 0;
			for (int i = 0; i < num; i++)
			{
				string component = array[0][i];
				if (!array.AllItems((string[] x) => x[i] == component))
				{
					break;
				}
				commonPrefixLength = i + 1;
			}
			if (commonPrefixLength <= 0)
			{
				return paths;
			}
			return array.Map(delegate(string[] components)
			{
				string[] array2 = components.SkipFirst(commonPrefixLength);
				return (array2.Length != 0) ? array2.Joined("/") : (components.LastItem() ?? "");
			});
		}

	}
}
