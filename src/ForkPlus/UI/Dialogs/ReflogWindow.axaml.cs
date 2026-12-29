using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Media;
using ForkPlus.Jobs;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.WpfCompat;
using ForkPlus.Undo;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace ForkPlus.UI.Dialogs
{
	public partial class ReflogWindow : CustomWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;
		private readonly GitModule _module;
		private const int PageSize = ReflogHistoryProvider.DefaultMaxCount;
		private readonly List<ReflogViewItem> _items = [];
		private readonly AvaloniaList<ReflogViewItem> _visible = [];
		private readonly Dictionary<string, int> _lanes = new(StringComparer.Ordinal);
		private readonly HashSet<string> _usedKeys = [];
		private Dictionary<string, UndoIndexEntry> _index;
		private ReflogEntry _next;
		private UndoEntry _position;
		private int _lane;
		private JobMonitor _preview;
		private bool _busy;
		private bool _closed;

		public ReflogWindow(RepositoryUserControl repositoryUserControl)
		{
			InitializeComponent();
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl?.GitModule;
			Title = Tr("Reflog");
			PatchesButton.Content = Tr("Compare patches");
			HeaderTitle.Text = Tr("Reflog History");
			RepoTitle.Text = repositoryUserControl?.RepositoryName;
			IndexHeader.Text = "HEAD / SHA";
			OperationHeader.Text = Tr("Operation") + " / " + Tr("Commit Subject");
			TimeHeader.Text = Tr("Time");
			RefreshButton.Content = Tr("Refresh");
			MoreButton.Content = Tr("Load more");
			Tracks.Content = Tr("HEAD tracks");
			ToolTip.SetTip(Tracks, Tr("Curves show checkouts. Gaps indicate hidden events."));
			BranchButton.Content = Tr("Create recovery branch");
			PreviewButton.Content = Tr("Preview changes");
			CreateButton.Content = Tr("Create");
			ToolTip.SetTip(CommitCount, Tr("− Only on current HEAD    + Only on target"));
			ToolTip.SetTip(FileCount, Tr("A Added    D Deleted    M Modified    T Type changed"));
			JumpButton.Content = Tr("Jump to...");
			CopyButton.Content = Tr("Copy SHA");
			SearchBox.Placeholder = Tr("Search loaded history by operation, commit, SHA or HEAD@{n}");
			TimelineLegendText.Text = Tr("Accent dots are operations performed in ForkPlus; gray dots are other reflog entries.");
			ToolTip.SetTip(IndexedOnly, TimelineLegendText.Text);
			ToolTip.SetTip(TimelineLegendText, TimelineLegendText.Text);
			ReflogListView.ContainerPrepared += (_, args) =>
			{
				args.Container.SizeChanged += RowSizeChanged;
				AlignHeader(args.Container);
			};
			ReflogListView.ContainerClearing += (_, args) => args.Container.SizeChanged -= RowSizeChanged;
			ReflogListView.SizeChanged += OnTimelineResized;
			TimelineArea.SizeChanged += (_, _) => ArrangePreview();
			AddHandler(InputElement.KeyDownEvent, HandleShortcut, RoutingStrategies.Tunnel);
			Closed += (_, _) => { _closed = true; _preview?.Cancel(); };
			Loaded += (_, _) => LoadReflog();
		}

		private static string Tr(string key) => PreferencesLocalization.Current(key);
		private ReflogViewItem Selected => ReflogListView.SelectedItem as ReflogViewItem;

		private void SetBusy(bool busy)
		{
			_busy = busy;
			ReflogListView.IsEnabled = RefreshButton.IsEnabled = MoreButton.IsEnabled = SearchBox.IsEnabled = IndexedOnly.IsEnabled = Tracks.IsEnabled = !busy;
			UpdateDetails();
		}

		private async void LoadReflog(bool append = false)
		{
			if (_closed || _busy || (append && _next == null)) return;
			SetBusy(true);
			var previous = Selected;
			int skip = append ? _items.Count : 0;
			if (!append)
			{
				HidePanels();
				_position = null;
				_next = null;
				_items.Clear();
				_usedKeys.Clear();
				_lanes.Clear();
				_lane = 0;
				HeadText.Text = StatusText.Text = "";
				MoreButton.IsVisible = false;
				ReflogListView.ItemsSource = null;
				EmptyText.Text = Tr("Loading...");
			}
			else StatusText.Text = Tr("Loading...");
			try
			{
				if (_module == null || _module != _repositoryUserControl.GitModule)
					throw new InvalidOperationException(Tr("No active repository."));
				var data = await Task.Run(() =>
				{
					var log = new ReflogHistoryProvider().Read(_module, PageSize + 1, skip);
					if (!log.Succeeded) throw new InvalidOperationException(log.Error.FriendlyDescription);
					var entries = log.Result;
					var position = entries.Count == 0 ? null : SnapshotGitCommand.Position(_module, "");
					if (position?.Succeeded == false) throw new InvalidOperationException(position.Error.FriendlyDescription);
					return (entries, position: position?.Result, index: append ? _index : new UndoIndexStore(_module).Load());
				});
				if (_closed) return;
				if (_module != _repositoryUserControl.GitModule) throw new InvalidOperationException(Tr("No active repository."));
				if (append && (_position == null || !_position.SamePosition(data.position) ||
					!ReflogHistoryProvider.SameEvent(_next, data.entries.FirstOrDefault())))
				{
					// Keep the displayed page intact. Never merge shifted selectors with it.
					MoreButton.IsVisible = false;
					_position = null;
					HidePanels();
					throw new InvalidOperationException(Tr("History changed. Refresh and check HEAD before restoring."));
				}
				_position = data.position;
				_index = data.index;
				if (_position != null)
					HeadText.Text = (_position.CurrentBranchName ?? "HEAD") + "  ·  " + _position.HeadSha[..8];
				_next = data.entries.Count > PageSize ? data.entries[PageSize] : null;
				if (_next != null) data.entries.RemoveAt(PageSize);
				var page = BuildViewItems(data.entries, _index, _usedKeys);
				foreach (var item in page)
				{
					item.Lane = _lane;
					_lane = PreviousLane(item.RawReflogSubject);
					item.OlderLane = _lane;
				}
				_items.AddRange(page);
				MoreButton.IsVisible = _next != null;
				Filter(previous, append ? page : null);
			}
			catch (Exception ex)
			{
				if (_closed) return;
				if (append) StatusText.Text = ex.Message;
				else EmptyText.Text = ex.Message;
			}
			finally { if (!_closed) SetBusy(false); }
		}

		// Trace HEAD in reverse order. A checkout changes tracks, even when both refs point
		// to one commit. No parent links are inferred from adjacent events or repeated SHAs.
		private int PreviousLane(string subject)
		{
			const string prefix = "checkout: moving from ";
			if (!subject.StartsWith(prefix, StringComparison.Ordinal)) return _lane;
			int separator = subject.IndexOf(" to ", prefix.Length, StringComparison.Ordinal);
			if (separator <= prefix.Length) return _lane;
			string from = subject[prefix.Length..separator], to = subject[(separator + 4)..];
			if (from == to || to.Length == 0) return _lane;
			_lanes[to] = _lane;
			if (!_lanes.TryGetValue(from, out int other) || other == _lane) other = (_lane + 1) % 3;
			_lanes[from] = other;
			return other;
		}

		internal static List<ReflogViewItem> BuildViewItems(List<ReflogEntry> reflog, Dictionary<string, UndoIndexEntry> index, HashSet<string> used = null)
		{
			List<ReflogViewItem> items = new(reflog.Count);
			used ??= [];
			for (int i = 0; i < reflog.Count; i++)
			{
				var entry = reflog[i];
				string key = entry.TimestampUtc is DateTime time
					? UndoIndexEntry.EventKey(entry.Sha, time, entry.ReflogSubject) : entry.Sha;
				// Old SHA-only records described the pre-operation state. Never infer a new event from them.
				UndoIndexEntry match = null;
				if (entry.TimestampUtc.HasValue && index != null && index.TryGetValue(key, out var candidate) && used.Add(key))
					match = candidate;
				bool hit = !string.IsNullOrWhiteSpace(match?.OperationName);
				items.Add(new ReflogViewItem(entry, hit ? match.OperationName : entry.ReflogSubject, hit, i == 0, i == reflog.Count - 1));
			}
			return items;
		}

		private void Filter(ReflogViewItem previous, List<ReflogViewItem> appended = null)
		{
			string query = SearchBox.Text?.Trim() ?? "";
			bool Matches(string text) => text?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
			bool indexed = IndexedOnly.IsChecked == true;
			bool tracks = Tracks.IsChecked == true;
			var source = appended ?? _items;
			var matches = !indexed && query.Length == 0 ? source : source.Where(item => (!indexed || item.IsIndexedOperation) &&
				(query.Length == 0 || Matches(item.OperationName) || Matches(item.RawReflogSubject) ||
				 Matches(item.CommitSubject) || Matches(item.Sha) || Matches(item.IndexDisplay))).ToList();
			ReflogViewItem Row(ReflogViewItem item, bool first, bool last) =>
				new(item.Entry, item.OperationName, item.IsIndexedOperation, first, last)
				{
					Lane = tracks ? item.Lane : 0, OlderLane = tracks ? item.OlderLane : 0
				};

			// Apply the current filter only to the new page. Reconnect one edge at the boundary.
			if (appended == null) _visible.Clear();
			bool connect = _visible.Count > 0 && matches.Count > 0 && _visible[^1].Index + 1 == matches[0].Index;
			if (connect)
			{
				var tail = _visible[^1];
				_visible[^1] = Row(tail, tail.IsFirst, false);
			}
			var rows = new List<ReflogViewItem>(matches.Count);
			for (int i = 0; i < matches.Count; i++)
			{
				var item = matches[i];
				bool first = i == 0 ? !connect : matches[i - 1].Index + 1 != item.Index;
				bool last = i == matches.Count - 1 || matches[i + 1].Index != item.Index + 1;
				rows.Add(Row(item, first, last));
			}
			_visible.AddRange(rows);
			ReflogListView.ItemsSource = _visible;
			if (previous != null && previous != Selected)
				ReflogListView.SelectedItem = _visible.FirstOrDefault(item => ReflogHistoryProvider.SameEvent(previous.Entry, item.Entry));
			EmptyText.Text = _items.Count == 0 ? Tr("Reflog is empty.") : _visible.Count == 0 ? Tr("No matches") : "";
			StatusText.Text = _visible.Count == _items.Count ? PreferencesLocalization.FormatCurrent("{0} entries loaded.", _items.Count)
				: $"{_visible.Count} / {_items.Count}";
			UpdateDetails();
		}

		private void UpdateDetails()
		{
			var selected = Selected;
			CopyButton.IsEnabled = !_busy && selected != null;
			BranchButton.IsEnabled = CopyButton.IsEnabled;
			BranchPanel.IsEnabled = !_busy;
			JumpButton.IsEnabled = CopyButton.IsEnabled && _position != null && selected.Sha != _position.HeadSha;
			PatchesButton.IsEnabled = PreviewButton.IsEnabled = JumpButton.IsEnabled;
			TargetText.Text = selected == null ? Tr("Select an entry to inspect the target commit.")
				: $"{selected.IndexDisplay}  ·  {selected.Sha}";
			DetailText.IsVisible = selected != null;
			DetailText.Text = selected == null ? "" : $"{selected.TimeDisplay}   {selected.RawReflogSubject}";
			ToolTip.SetTip(TargetText, TargetText.Text);
			ToolTip.SetTip(DetailText, DetailText.Text);
		}

		private void SearchChanged(object sender, TextChangedEventArgs e) { if (!_busy && _items.Count > 0) Filter(Selected); }
		private void FilterChanged(object sender, RoutedEventArgs e) { if (!_busy && _items.Count > 0) Filter(Selected); }
		private void RefreshButton_Click(object sender, RoutedEventArgs e) => LoadReflog();
		private void MoreClicked(object sender, RoutedEventArgs e) => LoadReflog(true);

		private void ReflogListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			HidePanels();
			UpdateDetails();
		}

		private void HidePanels()
		{
			_preview?.Cancel();
			_preview = null;
			PreviewPanel.IsVisible = BranchPanel.IsVisible = false;
			PreviewCommits.ItemsSource = PreviewFiles.ItemsSource = null;
			PreviewButton.Content = Tr("Preview changes");
			BranchButton.Content = Tr("Create recovery branch");
		}

		private async void PatchesClicked(object sender, RoutedEventArgs e)
		{
			if (PatchesButton.IsEnabled && Selected != null && _position != null && _module == _repositoryUserControl.GitModule)
				await new HistoryReviewWindow(_module.Path, Selected.Sha, _position.HeadSha).ShowDialog(this);
		}

		private async void PreviewClicked(object sender, RoutedEventArgs e)
		{
			var selected = Selected;
			var position = _position;
			bool close = PreviewPanel.IsVisible;
			HidePanels();
			if (close || selected == null || position == null || _busy || _module != _repositoryUserControl.GitModule) return;
			PreviewPanel.IsVisible = true;
			ArrangePreview();
			PreviewButton.Content = Tr("Close preview");
			CommitCount.Text = Tr("Loading...");
			FileCount.Text = "";
			var monitor = _preview = new JobMonitor();
			try
			{
				var diff = await Task.Run(() => ReflogComparison.Read(_module, position.HeadSha, selected.Sha, monitor));
				if (_closed || monitor != _preview) return;
				string summary = PreferencesLocalization.FormatCurrent("Commits  −{0}  +{1}", diff.Removed, diff.Added);
				if (diff.Removed + diff.Added > diff.Commits.Count)
					summary += "  ·  " + PreferencesLocalization.FormatCurrent("First {0}", diff.Commits.Count);
				CommitCount.Text = summary;
				FileCount.Text = PreferencesLocalization.FormatCurrent("Files ({0})", diff.Files.Count)
					+ $"   {position.HeadSha[..8]} → {selected.ShaDisplay}";
				PreviewCommits.ItemsSource = diff.Commits;
				PreviewFiles.ItemsSource = diff.Files;
			}
			catch (Exception ex)
			{
				if (!_closed && monitor == _preview)
				{
					CommitCount.Text = Tr("Preview changes");
					PreviewCommits.ItemsSource = new[] { ex.Message };
				}
			}
			finally { if (monitor == _preview) _preview = null; }
		}

		private void BranchClicked(object sender, RoutedEventArgs e)
		{
			bool close = BranchPanel.IsVisible;
			HidePanels();
			if (close || Selected == null || _busy || _module != _repositoryUserControl.GitModule) return;
			BranchPanel.IsVisible = true;
			BranchButton.Content = Tr("Cancel");
			BranchHint.Text = PreferencesLocalization.FormatCurrent(
				"Create a local branch at {0} without switching branches or changing files.", Selected.ShaDisplay);
			BranchName.Text = "recovery/" + Selected.ShaDisplay;
			BranchName.Focus();
			BranchName.SelectAll();
		}

		private void CreateClicked(object sender, RoutedEventArgs e)
		{
			if (_closed || _busy || Selected == null || !BranchPanel.IsVisible) return;
			string name = BranchName.Text?.Trim();
			SetBusy(true);
			_repositoryUserControl.CreateRecoveryBranch(_module, Selected.Sha, name, result =>
			{
				if (_closed) return;
				SetBusy(false);
				if (result.Succeeded)
				{
					HidePanels();
					StatusText.Text = PreferencesLocalization.FormatCurrent("Created branch {0}", name);
				}
				else BranchHint.Text = result.Error.FriendlyDescription;
			});
		}

		private async void CopyClicked(object sender, RoutedEventArgs e)
		{
			if (Selected == null || Clipboard == null) return;
			try { await Clipboard.SetTextAsync(Selected.Sha); StatusText.Text = Tr("Copied"); }
			catch (Exception ex) { StatusText.Text = ex.Message; }
		}

		private void ReflogListView_MouseDoubleClick(object sender, TappedEventArgs e)
		{
			if (Selected != null && e.Source is Control source && source.DataContext == Selected)
				JumpToSelected();
		}

		private void JumpButton_Click(object sender, RoutedEventArgs e) => JumpToSelected();

		private void JumpToSelected()
		{
			var selected = Selected;
			var position = _position;
			if (!JumpButton.IsEnabled || selected == null || position == null || _module != _repositoryUserControl.GitModule) return;
			var message = PreferencesLocalization.FormatCurrent(
				"Move {0} from {1} to {2} ({3})?\n\nIndex and working tree must be clean. Only the local branch or detached HEAD and local files will change.",
				position.CurrentBranchName ?? "HEAD", position.HeadSha[..8], selected.ShaDisplay, selected.IndexDisplay);
			var confirm = new MessageBoxWindow(Tr("Jump to Reflog Entry"), message, Tr("Jump"), Tr("Cancel"), true, 550.0);
			confirm.SetOwnerCompat(this);
			if (!confirm.ShowDialog().GetValueOrDefault() || _closed || _busy || selected != Selected || position != _position) return;
			HidePanels();
			SetBusy(true);
			_repositoryUserControl.JumpToReflog(_module, position, selected.Entry, result =>
			{
				if (_closed) return;
				SetBusy(false);
				if (result.Succeeded) LoadReflog();
				else
				{
					_position = null;
					MoreButton.IsVisible = false;
					UpdateDetails();
					var error = new MessageBoxWindow(Title, result.Error.FriendlyDescription, Tr("OK"), "", false, 550.0, showWarningIcon: true);
					error.SetOwnerCompat(this);
					error.ShowDialog();
				}
			});
		}

		private void HandleShortcut(object sender, KeyEventArgs e)
		{
			if (_closed || _busy) return;
			if (e.Key == Key.F && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
			{
				SearchBox.FocusAndSelectAllText();
			}
			else if (e.KeyModifiers != KeyModifiers.None) return;
			else if (e.Key == Key.F5) LoadReflog();
			else if (e.Key == Key.Escape && (PreviewPanel.IsVisible || BranchPanel.IsVisible))
			{
				var origin = BranchPanel.IsVisible ? BranchButton : PreviewButton;
				HidePanels();
				origin.Focus();
			}
			else if (e.Key == Key.Escape && !string.IsNullOrEmpty(SearchBox.Text))
			{
				SearchBox.Clear();
				SearchBox.Focus();
			}
			else return;
			e.Handled = true;
		}

		private bool? _previewBesideList;

		private void ArrangePreview()
		{
			if (!PreviewPanel.IsVisible || TimelineArea.Bounds.Height <= 0) return;
			bool beside = TimelineArea.Bounds.Width >= 1080 && TimelineArea.Bounds.Height >= 315;
			PreviewPanel.Height = beside ? double.NaN : Math.Clamp(Math.Round(TimelineArea.Bounds.Height * 0.36), 94, 176);
			PreviewPanel.Width = beside ? Math.Clamp(Math.Round(TimelineArea.Bounds.Width * 0.33), 345, 500) : double.NaN;
			if (_previewBesideList == beside) return;
			_previewBesideList = beside;
			PreviewPanel.Margin = new Thickness(beside ? 12 : 0, 0, 0, 10);
			Grid.SetRow(PreviewPanel, beside ? 0 : 2);
			Grid.SetRowSpan(PreviewPanel, beside ? 2 : 1);
			Grid.SetColumn(PreviewPanel, beside ? 1 : 0);
			PreviewGrid.RowDefinitions = new RowDefinitions(beside ? "*,*" : "*");
			PreviewGrid.ColumnDefinitions = new ColumnDefinitions(beside ? "*" : "*,*");
			Grid.SetColumn(PreviewFileGroup, beside ? 0 : 1);
			Grid.SetRow(PreviewFileGroup, beside ? 1 : 0);
		}

		private void OnTimelineResized(object sender, SizeChangedEventArgs e)
		{
			AlignHeader(ReflogListView.GetRealizedContainers().FirstOrDefault());
			// Expanding the preview can hide the current target. Avoid scrolling back
			// to an old selection if the user already scrolled away from it.
			if (e.NewSize.Height >= e.PreviousSize.Height || Selected is not { } selected ||
				ReflogListView.ContainerFromItem(selected) is not Control row ||
				row.TranslatePoint(default, ReflogListView) is not Point position ||
				position.Y < 0 || position.Y >= e.PreviousSize.Height ||
				position.Y + row.Bounds.Height <= e.NewSize.Height) return;
			ReflogListView.ScrollIntoView(selected);
		}

		private void RowSizeChanged(object sender, SizeChangedEventArgs e) => AlignHeader(sender as Control);

		// Rows share a width. Only the list, scrollbar and recycled row sizes
		// affect the table header. Scrolling and unrelated layout passes do not.
		private void AlignHeader(Control container)
		{
			if (container == null || container.Bounds.Width <= 0 || ReflogListView.Bounds.Width <= 0 ||
				container.TranslatePoint(default, ReflogListView) is not Point origin) return;
			var margin = new Thickness(origin.X + 6, 0,
				Math.Max(0, ReflogListView.Bounds.Width - origin.X - container.Bounds.Width) + 6, 0);
			if (HeaderColumns.Margin != margin) HeaderColumns.Margin = margin;
		}

	}

	public sealed class ReflogViewItem
	{
		private readonly ReflogEntry _entry;

		/// <summary>
		/// isIndexedOperation/isFirst/isLast 带默认值：两参构造保持 v3.4.0 既有语义
		/// （未命中索引的中间时间线条目），既有调用方与单测无需改动。
		/// </summary>
		public ReflogViewItem(ReflogEntry entry, string operationName, bool isIndexedOperation = false, bool isFirst = false, bool isLast = false)
		{
			_entry = entry;
			OperationName = operationName ?? "";
			IsIndexedOperation = isIndexedOperation;
			IsFirst = isFirst;
			IsLast = isLast;
		}

		internal ReflogEntry Entry => _entry;
		internal int Lane { get; set; }
		internal int OlderLane { get; set; }
		public bool AlternateTrack => Lane == 1;
		public bool ThirdTrack => Lane == 2;
		public double NodeX => 12 + Lane * 17;
		public double DotLeft => NodeX - (IsIndexedOperation ? 5 : 4);

		// Shared by virtualized rows. At most 3 × 3 × 4 paths, independent of history length.
		private static readonly Dictionary<(int, int, bool, bool), Geometry> Paths = new();
		public Geometry TrackPath
		{
			get
			{
				var key = (Lane, OlderLane, IsFirst, IsLast);
				if (Paths.TryGetValue(key, out var path)) return path;
				int x = (int)NodeX, end = 12 + OlderLane * 17;
				string data = IsFirst ? $"M{x},26" : $"M{x},0 L{x},26";
				if (!IsLast) data += $" C{x},39 {end},39 {end},52";
				return Paths[key] = Geometry.Parse(data);
			}
		}
		public string Sha => _entry.Sha ?? "";

		/// <summary>reflog 索引（HEAD@{N} 的 N）。JumpToSelected 用它生成操作名。</summary>
		public int Index => _entry.Index;

		/// <summary>WS9：sha 命中 UndoIndexStore（ForkPlus 记录过的操作）。
		/// true = 时间线 Accent 高亮节点 + 操作名加粗；false = 灰色节点 + 原生 reflog 消息。</summary>
		public bool IsIndexedOperation { get; }

		/// <summary>WS9：是否为时间线首条（最近一次操作）。首条上方不画竖线。</summary>
		public bool IsFirst { get; }

		/// <summary>WS9：是否为时间线末条（最旧加载到的操作）。末条下方不画竖线。</summary>
		public bool IsLast { get; }

		/// <summary>时间线竖线上半段可见性（首条为 false，避免线超出时间线顶端）。</summary>
		public bool TimelineShowTopLine => !IsFirst;

		/// <summary>时间线竖线下半段可见性（末条为 false，避免线超出时间线底端）。</summary>
		public bool TimelineShowBottomLine => !IsLast;

		public string IndexDisplay => "HEAD@{" + _entry.Index + "}";

		public string ShaDisplay => string.IsNullOrEmpty(_entry.Sha) ? "" : _entry.Sha.Substring(0, Math.Min(8, _entry.Sha.Length));

		/// <summary>行内主文案。命中索引时为 UI 友好操作名（XAML 中加粗显示）；未命中为原始 reflog 动作。</summary>
		public string OperationName { get; }

		// Avoid repeating the same subject on both lines.
		public string OperationDisplay => !IsIndexedOperation && CommitSubject.Length > 0 &&
			OperationName == "commit: " + CommitSubject ? PreferencesLocalization.Current("Commit") : OperationName;

		public string RawReflogSubject => _entry.ReflogSubject ?? "";

		public string CommitSubject => _entry.CommitSubject ?? "";

		/// <summary>绝对本地时间（悬停提示用；也是无时间戳/时钟偏斜时的回退显示）。</summary>
		public string TimeDisplay => _entry.TimestampUtc.HasValue
			? _entry.TimestampUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
			: "";

		/// <summary>
		/// WS9：相对时间（如 "3 minutes ago"，复用 DateTimeHelper.ToRelativeString 的本地化）。
		/// 时间戳缺失返回空；时间戳在未来（时钟偏斜，ToRelativeString 会产生负数）时回退绝对时间。
		/// </summary>
		public string RelativeTimeDisplay
		{
			get
			{
				if (!_entry.TimestampUtc.HasValue)
				{
					return "";
				}
				DateTime local = _entry.TimestampUtc.Value.ToLocalTime();
				if (local > DateTime.Now)
				{
					return TimeDisplay;
				}
				return DateTimeHelper.ToRelativeString(local);
			}
		}

		/// <summary>行悬停提示：操作名 +（命中时的）原始 reflog 消息 + 绝对本地时间。</summary>
		public string TooltipText
		{
			get
			{
				string text = OperationName;
				if (IsIndexedOperation && !string.IsNullOrEmpty(RawReflogSubject))
				{
					text += "\n" + RawReflogSubject;
				}
				if (!string.IsNullOrEmpty(TimeDisplay))
				{
					text += "\n" + TimeDisplay;
				}
				return text;
			}
		}
	}
}
