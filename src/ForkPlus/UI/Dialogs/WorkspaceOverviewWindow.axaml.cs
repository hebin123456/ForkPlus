using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using ForkPlus.UI.WpfCompat;
using Avalonia.Threading;
using ForkPlus.Git.Commands;
using static ForkPlus.UI.UserControls.Preferences.PreferencesLocalization;

namespace ForkPlus.UI.Dialogs
{
	internal sealed class WorkspaceRow : INotifyPropertyChanged
	{
		internal WorkspaceStatus Status { get; }
		public string Name { get; }
		public string Path => Status.Entry.Path;
		public string Branch { get; }
		public string Revision { get; }
		public string State { get; }
		public string Sync { get; }
		public string TrackingBranch => Status.Upstream ?? "";
		public string Details { get; }
		public bool Warning => !Status.CanOpen || Status.Conflicts > 0;
		public bool Clean => !Warning && Status.Changed == 0;
		public bool Dirty => !Warning && Status.Changed > 0;

		public event PropertyChangedEventHandler PropertyChanged;
		private bool _marked;
		public bool Marked
		{
			get => _marked;
			set
			{
				if (_marked == value || !CanMark) return;
				_marked = value;
				PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Marked)));
			}
		}

		public bool CanMark { get; private set; }
		public bool Available => Status.CanOpen;
		internal WorkspaceFetchState FetchState { get; private set; }
		public bool Retryable => WorkspaceFetch.CanRetry(FetchState);
		public string FetchLabel => FetchState switch
		{
			WorkspaceFetchState.Queued => Current("Queued"),
			WorkspaceFetchState.Fetching => Current("Fetching..."),
			WorkspaceFetchState.Fetched => Current("Fetched"),
			WorkspaceFetchState.NoRemotes => Current("No remotes"),
			WorkspaceFetchState.Stopped => Current("Stopped"),
			WorkspaceFetchState.None => "—",
			_ => Current("Fetch failed")
		};

		public string FetchHint => FetchState switch
		{
			WorkspaceFetchState.Authentication => Current("Check credentials and repository access."),
			WorkspaceFetchState.Network => Current("Check the network and remote address."),
			WorkspaceFetchState.Rejected => Current("Remote references could not be updated."),
			WorkspaceFetchState.Timeout => Current("Timed out"),
			WorkspaceFetchState.Unavailable => Current("Repository unavailable"),
			WorkspaceFetchState.Failed => Current("Open the repository and fetch to see details."),
			_ => FetchLabel
		};

		internal void SetBatchState(WorkspaceFetchState state, bool busy)
		{
			FetchState = state;
			CanMark = !busy && Status.CanOpen;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
		}

		internal WorkspaceRow(WorkspaceStatus status, string active)
		{
			Status = status;
			CanMark = status.CanOpen;
			var entry = status.Entry;
			Name = entry.Name;
			if (WorkspaceScanner.PathComparer.Equals(entry.Path, active))
				Name += "  ·  " + Current("Current");
			if (entry.IsLocked)
				Name += "  ·  " + Current("Locked");
			Branch = status.Branch == "(detached)" ? Current("Detached HEAD") : status.Branch ?? "—";
			Revision = status.Commit == "(initial)" ? Current("No commits yet") : status.Commit?[..Math.Min(8, status.Commit.Length)] ?? "";
			State = entry.IsPrunable ? Current("Prunable") : entry.IsBare ? Current("Bare repository") :
				status.Error != null ? Current(status.Error) : status.Conflicts != 0 ? FormatCurrent("Conflicts: {0}", status.Conflicts) :
				status.Changed > 0 ? FormatCurrent("Changes: {0}", status.Changed) : Current("Clean");
			Sync = !status.CanOpen ? "—" : status.Upstream == null ? Current("No upstream") :
				!status.HasTrackingCounts ? Current("Unavailable") : $"↑ {status.Ahead}    ↓ {status.Behind}";
			Details = status.CanOpen
				? FormatCurrent("Staged {0}    Unstaged {1}    Untracked {2}    Conflicts {3}",
					status.Staged, status.Unstaged, status.Untracked, status.Conflicts)
				: State + "    " + entry.Path;
		}
	}

	public partial class WorkspaceOverviewWindow : ForkPlusDialogWindow
	{
		private readonly WorkspaceEntry[] _open;
		private readonly WorkspaceEntry[] _mm;
		private readonly string _active;
		private readonly Func<string, bool, bool> _openEntry;
		private readonly List<WorkspaceRow> _results = new();
		private readonly List<TextBlock> _counts = new();
		private readonly List<Border> _markers = new();
		private readonly object _worktreeScope;
		private readonly object _mmScope;
		private CancellationTokenSource _scan;
		private int _total;
		private int _filter;
		private string _message;
		private string _preferred;
		private bool _rendering;

		internal WorkspaceOverviewWindow(WorkspaceEntry[] open, string active, WorkspaceEntry[] mm,
			bool worktrees, Func<string, bool, bool> openEntry, Action<HashSet<string>> invalidate = null)
		{
			ShowLogo = ShowHeader = ShowFooter = false;
			InitializeComponent();
			CanResize = true;
			_open = open;
			_mm = mm;
			_active = active == null ? null : System.IO.Path.TrimEndingDirectorySeparator(active);
			_openEntry = openEntry;
			_invalidate = invalidate;
			Title = Current("Workspace Overview");
			ScopeBox.Items.Add(Current("Open repositories"));
			if (active != null)
			{
				_worktreeScope = Current("Worktrees");
				ScopeBox.Items.Add(_worktreeScope);
			}
			if (mm != null)
			{
				_mmScope = Current("Git MM subrepositories");
				ScopeBox.Items.Add(_mmScope);
			}
			ScopeBox.SelectedItem = (worktrees ? _worktreeScope : _mmScope) ?? ScopeBox.Items[0];
			ScopeBox.SelectionChanged += (_, _) =>
			{
				_fetchHistory.Clear();
				FetchSummary.Text = FetchHelp;
				StartScan();
			};
			FetchSummary.Text = FetchHelp;
			SearchBox.TextChanged += (_, _) =>
			{
				SearchHint.IsVisible = string.IsNullOrEmpty(SearchBox.Text);
				ClearButton.IsVisible = !SearchHint.IsVisible;
				RenderRows();
			};
			foreach (string key in new[] { "Repositories", "Changes", "Conflicts", "Ahead / behind", "Unavailable" })
				AddFilter(Current(key));
			Opened += (_, _) => { SearchBox.Focus(); StartScan(); };
			Closed += (_, _) =>
			{
				_closed = true;
				_fetch?.Cancel();
				StopScan();
			};
		}

		private void AddFilter(string label)
		{
			int index = _counts.Count;
			var value = new TextBlock { FontSize = 21, FontWeight = FontWeight.SemiBold, Text = "0" };
			var stack = new StackPanel { Spacing = 3 };
			stack.Children.Add(value);
			stack.Children.Add(new TextBlock { Text = label, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
			var button = new Button
			{
				HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
				Padding = new Thickness(12, 6), Content = stack, MinHeight = 64, Margin = new Thickness(0)
			};
			button.Click += (_, _) => { _filter = index; RenderRows(); };
			var border = new Border { Child = button, Margin = new Thickness(4, 0), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(0, 0, 0, 3) };
			Filters.Children.Add(border);
			_counts.Add(value);
			_markers.Add(border);
		}

		private void StopScan()
		{
			var work = _scan;
			_scan = null;
			work?.Cancel();
		}

		private async void StartScan()
		{
			if (_closed || _fetch != null) return;
			StopScan();
			using var work = new CancellationTokenSource();
			_scan = work;
			_message = null;
			_preferred = (Rows.SelectedItem as WorkspaceRow)?.Path ?? _active;
			_total = 0;
			_results.Clear();
			RefreshButton.Content = Current("Stop");
			RenderRows();
			var queue = new ConcurrentQueue<WorkspaceStatus>();
			var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
			void Drain()
			{
				if (_scan != work || queue.IsEmpty) return;
				while (queue.TryDequeue(out var result))
				{
					var row = new WorkspaceRow(result, _active);
					row.SetBatchState(_fetchHistory.GetValueOrDefault(row.Path), false);
					row.PropertyChanged += RowChanged;
					_results.Add(row);
				}
				RenderRows();
			}
			timer.Tick += (_, _) => Drain();
			try
			{
				IEnumerable<WorkspaceEntry> entries = ScopeBox.SelectedItem == _mmScope ? _mm : _open;
				if (ScopeBox.SelectedItem == _worktreeScope)
					entries = await Task.Run(() => WorkspaceScanner.WorktreesAsync(_active, work.Token), work.Token);
				if (_scan != work) return;
				var targets = entries.DistinctBy(x => x.Path, WorkspaceScanner.PathComparer).ToArray();
				_total = targets.Length;
				timer.Start();
				await WorkspaceScanner.ScanAsync(targets, queue.Enqueue, work.Token);
			}
			catch (OperationCanceledException)
			{
				if (_scan == work)
					_message = Current(work.IsCancellationRequested ? "Stopped" : "Timed out");
			}
			catch (Exception ex)
			{
				Log.Warn("Workspace scan failed: " + ex.Message);
				if (_scan == work) _message = Current("Status unavailable");
			}
			finally
			{
				timer.Stop();
				if (_scan == work)
				{
					Drain();
					_scan = null;
					RefreshButton.Content = Current("Refresh");
					RenderRows();
				}
			}
		}

		private static bool Includes(WorkspaceStatus status, int filter) => filter switch
		{
			1 => status.Changed > 0,
			2 => status.Conflicts > 0,
			3 => status.Ahead != 0 || status.Behind != 0,
			4 => !status.CanOpen,
			_ => true
		};

		private void RenderRows()
		{
			for (int i = 0; i < _counts.Count; i++)
			{
				_counts[i].Text = _results.Count(row => Includes(row.Status, i)).ToString();
				_markers[i].BorderBrush = i == _filter ? Application.Current.TryFindResource("AccentBrush") as IBrush : null;
			}
			string search = SearchBox.Text?.Trim();
			var visible = _results.Where(row => Includes(row.Status, _filter) && row.Status.Matches(search))
				.OrderBy(row => row.Status.Priority).ThenBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(row => row.Path, WorkspaceScanner.PathComparer).ToArray();
			_rendering = true;
			foreach (var row in _results)
				if (row.Marked && (!Includes(row.Status, _filter) || !row.Status.Matches(search)))
					row.Marked = false;
			_visible = visible;
			Rows.ItemsSource = visible;
			Rows.SelectedItem = visible.FirstOrDefault(row => WorkspaceScanner.PathComparer.Equals(row.Path, _preferred))
				?? visible.FirstOrDefault();
			_rendering = false;
			if (_scan == null && Rows.SelectedItem != null)
				Rows.ScrollIntoView(Rows.SelectedItem);
			UpdateDetails();
			UpdateBatchButtons();
			EmptyText.IsVisible = visible.Length == 0;
			EmptyText.Text = _scan != null ? Current("Scanning...") : _message ??
				Current(_results.Count == 0 ? "No repositories" : "No matching repositories");
			ProgressText.Text = _scan != null ? $"{Current("Scanning...")}  {_results.Count} / {_total}" :
				_message != null ? $"{_message}  {_results.Count} / {_total}" : $"{visible.Length} / {_results.Count}";
		}

		private void Rows_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (_rendering) return;
			if (Rows.SelectedItem is WorkspaceRow row)
				_preferred = row.Path;
			UpdateDetails();
		}

		private void UpdateDetails()
		{
			var selected = Rows.SelectedItem as WorkspaceRow;
			DetailsText.Text = selected?.Retryable == true ? selected.FetchHint + "    " + selected.Details : selected?.Details ?? " ";
			ToolTip.SetTip(DetailsText, DetailsText.Text);
			CopyButton.IsEnabled = selected != null;
			OpenButton.IsEnabled = _fetch == null && selected?.Status.CanOpen == true;
			CopyButton.Content = Current("Copy Path");
		}

		private readonly Action<HashSet<string>> _invalidate;
		private readonly Dictionary<string, WorkspaceFetchState> _fetchHistory = new(WorkspaceScanner.PathComparer);
		private WorkspaceRow[] _visible = Array.Empty<WorkspaceRow>();
		private CancellationTokenSource _fetch;
		private bool _closed;
		private static string FetchHelp => Current("Refresh checks local status. Fetch updates all remotes of checked repositories without merging.");

		private void RowChanged(object sender, PropertyChangedEventArgs e)
		{
			if (!_rendering && e.PropertyName == nameof(WorkspaceRow.Marked))
				UpdateBatchButtons();
		}

		private void SelectVisible_Click(object sender, RoutedEventArgs e)
		{
			if (_fetch != null) return;
			bool mark = _visible.Any(row => row.CanMark && !row.Marked);
			_rendering = true;
			foreach (var row in _visible) row.Marked = mark;
			_rendering = false;
			UpdateBatchButtons();
		}

		private void UpdateBatchButtons()
		{
			int eligible = _visible.Count(r => r.Status.CanOpen);
			int marked = _visible.Count(r => r.Marked);
			int failed = _visible.Count(r => r.Retryable && r.Status.CanOpen);
			bool idle = _scan == null && _fetch == null;
			SelectVisible.IsEnabled = idle && eligible > 0;
			SelectVisible.IsChecked = marked == 0 ? false : marked == eligible ? true : null;
			FetchButton.Content = FormatCurrent("Fetch selected ({0})", marked);
			FetchButton.IsEnabled = idle && marked > 0;
			ToolTip.SetTip(FetchButton, FetchHelp);
			RetryButton.IsVisible = failed > 0 && idle;
			RetryButton.Content = FormatCurrent("Retry failed ({0})", failed);
		}

		private void Fetch_Click(object sender, RoutedEventArgs e) => RunBatch(false);
		private void Retry_Click(object sender, RoutedEventArgs e) => RunBatch(true);

		private async void RunBatch(bool retry)
		{
			if (_closed || _scan != null || _fetch != null) return;
			var targets = _visible.Where(r => r.Status.CanOpen && (retry ? r.Retryable : r.Marked))
				.ToDictionary(r => r.Path, WorkspaceScanner.PathComparer);
			if (targets.Count == 0) return;

			using var work = new CancellationTokenSource();
			_fetch = work;
			ScopeBox.IsEnabled = Filters.IsEnabled = SearchBox.IsEnabled = ClearButton.IsEnabled = false;
			RefreshButton.Content = Current("Stop");
			foreach (var row in _results)
				row.SetBatchState(targets.ContainsKey(row.Path) ? WorkspaceFetchState.Queued : row.FetchState, true);
			UpdateDetails();
			UpdateBatchButtons();
			FetchSummary.Text = FetchHelp;

			var refreshed = new ConcurrentDictionary<string, WorkspaceStatus>(WorkspaceScanner.PathComparer);
			var pending = new ConcurrentQueue<(WorkspaceEntry entry, WorkspaceFetchState state, string common)>();
			var changed = new HashSet<string>(WorkspaceScanner.PathComparer);
			int finished = 0;
			bool rescanning = false;
			void Drain()
			{
				if (rescanning) return;
				while (pending.TryDequeue(out var update))
				{
					var row = targets[update.entry.Path];
					if (update.state != WorkspaceFetchState.Fetching) finished++;
					if (update.common != null && update.state is not (WorkspaceFetchState.NoRemotes or WorkspaceFetchState.Fetching))
					{
						changed.Add(update.common);
						changed.Add(row.Path);
					}
					if (!_closed) row.SetBatchState(update.state, true);
				}
				if (!_closed)
					ProgressText.Text = $"{Current("Fetching...")}  {finished} / {targets.Count}";
			}
			var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
			timer.Tick += (_, _) => Drain();
			try
			{
				Drain();
				timer.Start();
				await WorkspaceFetch.RunAsync(targets.Values.Select(row => row.Status.Entry),
					(entry, state, common) => pending.Enqueue((entry, state, common)), work.Token);
				Drain();
				if (!_closed && changed.Count > 0)
				{
					// Re-read only the affected rows, including sibling worktrees that
					// share the updated remote-tracking refs but have a different HEAD.
					rescanning = true;
					ProgressText.Text = Current("Scanning...");
					var affected = _results.Where(r => changed.Contains(r.Path) || changed.Contains(r.Status.CommonDirectory))
						.Select(r => r.Status.Entry).ToArray();
					await WorkspaceScanner.ScanAsync(affected, s => refreshed[s.Entry.Path] = s, work.Token);
				}
			}
			catch (OperationCanceledException) when (work.IsCancellationRequested) { }
			catch (Exception ex)
			{
				Log.Warn("Workspace fetch failed: " + ex.GetType().Name);
			}
			finally
			{
				timer.Stop();
				Drain();
				_fetch = null;
			}

			if (changed.Count > 0)
			{
				foreach (var path in refreshed.Keys) changed.Add(path);
				_invalidate?.Invoke(changed);
			}
			if (_closed) return;
			int fetched = 0, skipped = 0, failed = 0, stopped = 0;
			foreach (var row in targets.Values)
			{
				var state = row.FetchState;
				if (state is WorkspaceFetchState.Queued or WorkspaceFetchState.Fetching)
					state = work.IsCancellationRequested ? WorkspaceFetchState.Stopped : WorkspaceFetchState.Failed;
				_fetchHistory[row.Path] = state;
				if (state == WorkspaceFetchState.Fetched) fetched++;
				else if (state == WorkspaceFetchState.NoRemotes) skipped++;
				else if (state == WorkspaceFetchState.Stopped) stopped++;
				else failed++;
			}
			FetchSummary.Text = FormatCurrent("Fetched {0}   Failed {1}   No remotes {2}   Stopped {3}", fetched, failed, skipped, stopped);
			if (work.IsCancellationRequested)
				FetchSummary.Text += "   " + Current("Refresh to check the latest status.");
			for (int i = 0; i < _results.Count; i++)
			{
				var row = _results[i];
				if (refreshed.TryGetValue(row.Path, out var status))
				{
					row = new WorkspaceRow(status, _active);
					row.PropertyChanged += RowChanged;
					_results[i] = row;
				}
				row.SetBatchState(_fetchHistory.GetValueOrDefault(row.Path), false);
				row.Marked = false;
			}
			RefreshButton.Content = Current("Refresh");
			ScopeBox.IsEnabled = Filters.IsEnabled = SearchBox.IsEnabled = ClearButton.IsEnabled = true;
			RenderRows();
		}

		private void Refresh_Click(object sender, RoutedEventArgs e)
		{
			if (_fetch != null) _fetch.Cancel();
			else if (_scan != null) _scan.Cancel();
			else StartScan();
		}

		private async void Copy_Click(object sender, RoutedEventArgs e)
		{
			if (Rows.SelectedItem is not WorkspaceRow row) return;
			try
			{
				await Clipboard.SetTextAsync(row.Path);
				if (Rows.SelectedItem == row) CopyButton.Content = Current("Copied");
			}
			catch (Exception)
			{
				CopyButton.Content = Current("Copy failed");
			}
		}

		private void Row_DoubleTapped(object sender, TappedEventArgs e)
		{
			if (sender is Control { DataContext: WorkspaceRow row }) Open(row);
		}

		private void Open_Click(object sender, RoutedEventArgs e)
		{
			if (Rows.SelectedItem is WorkspaceRow row) Open(row);
		}

		private void Open(WorkspaceRow row)
		{
			if (_fetch != null || !row.Status.CanOpen) return;
			try
			{
				if (_openEntry(row.Path, ScopeBox.SelectedItem == _mmScope))
				{
					Close();
					return;
				}
			}
			catch (Exception ex)
			{
				Log.Error("Cannot open workspace entry", ex);
			}
			DetailsText.Text = Current("Repository unavailable") + "    " + row.Path;
		}

		private void Clear_Click(object sender, RoutedEventArgs e)
		{
			SearchBox.Text = "";
			SearchBox.Focus();
		}

		private void Close_Click(object sender, RoutedEventArgs e) => Close();

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Key == Key.Escape) Close();
			else if (e.Key == Key.F5 && _scan == null && _fetch == null) StartScan();
			else if (e.Key == Key.F && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
			{
				SearchBox.Focus();
				SearchBox.SelectAll();
			}
			else if (e.Key == Key.Enter && (SearchBox.IsFocused || Rows.IsKeyboardFocusWithin))
				Open_Click(this, e);
			else { base.OnKeyDown(e); return; }
			e.Handled = true;
		}
	}
}
