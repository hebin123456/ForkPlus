using System;
using System.Collections.Generic;
using System.Linq;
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
		private List<ReflogViewItem> _items = [];
		private UndoEntry _position;
		private int _limit = ReflogHistoryProvider.DefaultMaxCount;
		private bool _busy;
		private bool _closed;

		public ReflogWindow(RepositoryUserControl repositoryUserControl)
		{
			InitializeComponent();
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl?.GitModule;
			Title = Tr("Reflog");
			HeaderTitle.Text = Tr("Reflog History");
			RepoTitle.Text = repositoryUserControl?.RepositoryName;
			IndexHeader.Text = "HEAD / SHA";
			OperationHeader.Text = Tr("Operation") + " / " + Tr("Commit Subject");
			TimeHeader.Text = Tr("Time");
			RefreshButton.Content = Tr("Refresh");
			MoreButton.Content = Tr("Load more");
			JumpButton.Content = Tr("Jump to...");
			CopyButton.Content = Tr("Copy SHA");
			SearchBox.Placeholder = Tr("Search loaded history by operation, commit, SHA or HEAD@{n}");
			TimelineLegendText.Text = Tr("Accent dots are operations performed in ForkPlus; gray dots are other reflog entries.");
			ToolTip.SetTip(IndexedOnly, TimelineLegendText.Text);
			ToolTip.SetTip(TimelineLegendText, TimelineLegendText.Text);
			ReflogListView.LayoutUpdated += ReflogListView_LayoutUpdated;
			Closed += (_, _) => _closed = true;
			Loaded += (_, _) => LoadReflog();
		}

		private static string Tr(string key) => PreferencesLocalization.Current(key);
		private ReflogViewItem Selected => ReflogListView.SelectedItem as ReflogViewItem;

		private void SetBusy(bool busy)
		{
			_busy = busy;
			RefreshButton.IsEnabled = MoreButton.IsEnabled = SearchBox.IsEnabled = IndexedOnly.IsEnabled = !busy;
			UpdateDetails();
		}

		private async void LoadReflog()
		{
			if (_closed || _busy) return;
			SetBusy(true);
			var previous = Selected;
			_position = null;
			_items = [];
			HeadText.Text = StatusText.Text = "";
			MoreButton.IsVisible = false;
			ReflogListView.ItemsSource = null;
			EmptyText.Text = Tr("Loading...");
			try
			{
				if (_module == null || _module != _repositoryUserControl.GitModule)
				{
					EmptyText.Text = Tr("No active repository.");
					return;
				}
				int limit = _limit;
				var data = await System.Threading.Tasks.Task.Run(() =>
				{
					var log = new ReflogHistoryProvider().Read(_module, limit + 1);
					if (!log.Succeeded) throw new InvalidOperationException(log.Error.FriendlyDescription);
					var entries = log.Result;
					bool more = entries.Count > limit;
					if (more) entries.RemoveAt(limit);
					var position = entries.Count == 0 ? null : SnapshotGitCommand.Position(_module, "");
					if (position?.Succeeded == false) throw new InvalidOperationException(position.Error.FriendlyDescription);
					return (items: BuildViewItems(entries, new UndoIndexStore(_module).Load()), position: position?.Result, more);
				});
				if (_closed) return;
				if (_module != _repositoryUserControl.GitModule) { EmptyText.Text = Tr("No active repository."); return; }
				_position = data.position;
				if (_position != null)
					HeadText.Text = (_position.CurrentBranchName ?? "HEAD") + "  ·  " + _position.HeadSha[..8];
				_items = data.items;
				MoreButton.IsVisible = data.more;
				Filter(previous);
			}
			catch (Exception ex) { if (!_closed) EmptyText.Text = ex.Message; }
			finally { if (!_closed) SetBusy(false); }
		}

		internal static List<ReflogViewItem> BuildViewItems(List<ReflogEntry> reflog, Dictionary<string, UndoIndexEntry> index)
		{
			List<ReflogViewItem> items = new(reflog.Count);
			HashSet<string> used = [];
			for (int i = 0; i < reflog.Count; i++)
			{
				var entry = reflog[i];
				string key = entry.TimestampUtc is DateTime time
					? UndoIndexEntry.EventKey(entry.Sha, time, entry.ReflogSubject) : entry.Sha;
				// Old SHA-only records described the pre-operation state. Never infer a new event from them.
				UndoIndexEntry match = null;
				if (entry.TimestampUtc.HasValue && index != null && used.Add(key)) index.TryGetValue(key, out match);
				bool hit = !string.IsNullOrWhiteSpace(match?.OperationName);
				items.Add(new ReflogViewItem(entry, hit ? match.OperationName : entry.ReflogSubject, hit, i == 0, i == reflog.Count - 1));
			}
			return items;
		}

		private void Filter(ReflogViewItem previous)
		{
			string query = SearchBox.Text?.Trim() ?? "";
			bool Matches(string text) => text?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
			bool indexed = IndexedOnly.IsChecked == true;
			var visible = !indexed && query.Length == 0 ? _items : _items.Where(item => (!indexed || item.IsIndexedOperation) &&
				(query.Length == 0 || Matches(item.OperationName) || Matches(item.RawReflogSubject) ||
				 Matches(item.CommitSubject) || Matches(item.Sha) || Matches(item.IndexDisplay))).ToList();
			for (int i = 0; i < visible.Count; i++)
			{
				var item = visible[i];
				bool first = i == 0, last = i == visible.Count - 1;
				if (first != item.IsFirst || last != item.IsLast)
					visible[i] = new ReflogViewItem(item.Entry, item.OperationName, item.IsIndexedOperation, first, last);
			}
			ReflogListView.ItemsSource = visible;
			ReflogListView.SelectedItem = previous == null ? null : visible.FirstOrDefault(item =>
				item.Index == previous.Index && item.Sha == previous.Sha && item.Entry.TimestampUtc == previous.Entry.TimestampUtc &&
				item.RawReflogSubject == previous.RawReflogSubject);
			EmptyText.Text = _items.Count == 0 ? Tr("Reflog is empty.") : visible.Count == 0 ? Tr("No matches") : "";
			StatusText.Text = visible.Count == _items.Count ? PreferencesLocalization.FormatCurrent("{0} entries loaded.", _items.Count)
				: $"{visible.Count} / {_items.Count}";
			UpdateDetails();
		}

		private void UpdateDetails()
		{
			var selected = Selected;
			CopyButton.IsEnabled = !_busy && selected != null;
			JumpButton.IsEnabled = CopyButton.IsEnabled && _position != null && selected.Sha != _position.HeadSha;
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
		private void MoreClicked(object sender, RoutedEventArgs e)
		{
			_limit += ReflogHistoryProvider.DefaultMaxCount;
			LoadReflog();
		}

		private void ReflogListView_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateDetails();

		private async void CopyClicked(object sender, RoutedEventArgs e)
		{
			if (Selected == null || Clipboard == null) return;
			try { await Clipboard.SetTextAsync(Selected.Sha); StatusText.Text = Tr("Copied"); }
			catch (Exception ex) { StatusText.Text = ex.Message; }
		}

		private void ReflogListView_MouseDoubleClick(object sender, TappedEventArgs e)
		{
			if (e.Source is Control source && source.DataContext == Selected) JumpToSelected();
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
			SetBusy(true);
			_repositoryUserControl.JumpToReflog(_module, position, selected.Entry, result =>
			{
				if (_closed) return;
				SetBusy(false);
				if (result.Succeeded) LoadReflog();
				else
				{
					_position = null;
					UpdateDetails();
					var error = new MessageBoxWindow(Title, result.Error.FriendlyDescription, Tr("OK"), "", false, 550.0);
					error.SetOwnerCompat(this);
					error.ShowDialog();
				}
			});
		}
		private void ReflogListView_LayoutUpdated(object sender, EventArgs e)
		{
			global::Avalonia.Controls.Control container = ReflogListView.GetRealizedContainers().FirstOrDefault();
			if (container == null)
			{
				return;
			}
			global::Avalonia.Matrix? matrix = container.TransformToVisual(ReflogListView);
			global::Avalonia.Point origin = matrix.HasValue ? new global::Avalonia.Point(matrix.Value.M31, matrix.Value.M32) : new global::Avalonia.Point();
			global::Avalonia.Thickness target = new global::Avalonia.Thickness(
				origin.X + 6.0,
				0.0,
				ReflogListView.Bounds.Width - (origin.X + container.Bounds.Width) + 6.0,
				6.0);
			if (HeaderColumns.Margin != target)
			{
				HeaderColumns.Margin = target;
			}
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
