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
using ForkPlus.Settings;
using ForkPlus.Jobs;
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
		public bool Available => Status.CanFetch;
		internal WorkspaceFetchState FetchState { get; private set; }
		public bool Retryable => WorkspaceFetch.CanRetry(FetchState);
		public bool Failed => Retryable || FetchState == WorkspaceFetchState.PullFailed;
		public string FetchLabel => FetchState switch
		{
			WorkspaceFetchState.Queued => Current("Queued"),
			WorkspaceFetchState.Fetching => Current("Fetching..."),
			WorkspaceFetchState.Fetched => Current("Fetched"),
			WorkspaceFetchState.Pulled => Current("Fast-forwarded"),
			WorkspaceFetchState.PullFailed => Current("Pull failed"),
			WorkspaceFetchState.Current => Current("Already up to date"),
			WorkspaceFetchState.Skipped => Current("Skipped"),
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
			WorkspaceFetchState.PullFailed => Current("Pull failed") + " · " + Current("Refresh to check the latest status."),
			WorkspaceFetchState.Failed => Current("Open the repository and fetch to see details."),
			_ => FetchLabel
		};

		internal void SetBatchState(WorkspaceFetchState state, bool busy)
		{
			FetchState = state;
			CanMark = !busy && Status.CanFetch;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
		}

		internal WorkspaceRow(WorkspaceStatus status, string active)
		{
			Status = status;
			CanMark = status.CanFetch;
			var entry = status.Entry;
			Name = entry.Name;
			if (WorkspaceScanner.PathComparer.Equals(entry.Path, active))
				Name += "  ·  " + Current("Current");
			if (entry.IsLocked)
				Name += "  ·  " + Current("Locked");
			Branch = status.Branch == "(detached)" ? Current("Detached HEAD") : status.Branch ?? "—";
			Revision = status.Commit == "(initial)" ? Current("No commits yet") : status.Commit?[..Math.Min(8, status.Commit.Length)] ?? "";
			State = status.IsGitMmRoot ? "Git MM" : entry.IsPrunable ? Current("Prunable") : entry.IsBare ? Current("Bare repository") :
				status.Error != null ? Current(status.Error) : status.Conflicts != 0 ? FormatCurrent("Conflicts: {0}", status.Conflicts) :
				status.Changed > 0 ? FormatCurrent("Changes: {0}", status.Changed) : Current("Clean");
			Sync = !status.CanFetch ? "—" : status.Upstream == null ? Current("No upstream") :
				!status.HasTrackingCounts ? Current("Unavailable") : $"↑ {status.Ahead}    ↓ {status.Behind}";
			Details = status.CanFetch
				? FormatCurrent("Staged {0}    Unstaged {1}    Untracked {2}    Conflicts {3}",
					status.Staged, status.Unstaged, status.Untracked, status.Conflicts)
				: State + "    " + entry.Path;
		}
	}

	public partial class WorkspaceOverviewControl : UserControl
	{
		private readonly Func<WorkspaceEntry[]> _open;
		private readonly Workspace _workspace;
		private readonly object _memberScope;
		private readonly Action _close;
		private readonly JobQueue _jobs;
		private WorkspaceEntry[] _mm;
		private string _active;
		private readonly Func<string, bool, bool> _openEntry;
		private readonly List<WorkspaceRow> _results = new();
		private readonly List<TextBlock> _counts = new();
		private readonly List<Border> _markers = new();
		private object _worktreeScope;
		private object _mmScope;
		private CancellationTokenSource _scan;
		private int _total;
		private int _filter;
		private string _message;
		private string _preferred;
		private bool _rendering;
		private bool _loadedOnce;
		private readonly HashSet<string> _dirty = new(WorkspaceScanner.PathComparer);

		internal WorkspaceOverviewControl(Func<WorkspaceEntry[]> open, string active, WorkspaceEntry[] mm,
			bool worktrees, Func<string, bool, bool> openEntry, Action<HashSet<string>, IReadOnlyDictionary<string, WorkspaceStatus>> invalidate, Action close,
			Workspace workspace = null, JobQueue jobs = null)
		{
			InitializeComponent();
			_workspace = workspace;
			if (_workspace != null) _fetchHistory = _workspace.LastFetch;
			UserControls.Preferences.PreferencesLocalization.ApplyCurrent(this);
			_jobs = jobs;
			_close = close;
			CloseButton.IsVisible = _workspace == null;
			_open = open;
			_openEntry = openEntry;
			_invalidate = invalidate;
			if (_workspace != null) _memberScope = Current("Workspace members");
			UpdateContext(active, mm, worktrees);
			FetchSummary.Text = FetchHelp;
			SearchBox.TextChanged += (_, _) =>
			{
				SearchHint.IsVisible = string.IsNullOrEmpty(SearchBox.Text);
				ClearButton.IsVisible = !SearchHint.IsVisible;
				RenderRows();
			};
			foreach (string key in new[] { "Repositories", "Changes", "Conflicts", "Ahead / behind", "Unavailable" })
				AddFilter(Current(key));
			if (_workspace != null)
				WeakEventManager<NotificationCenter, EventArgs<UserControls.RepositoryUserControl>>.AddHandler(
					NotificationCenter.Current, nameof(NotificationCenter.RepositoryStatusUpdated), RepositoryUpdated);
			Loaded += (_, _) =>
			{
				SearchBox.Focus();
				if (_scan != null || _fetch != null) return;
				bool changed = ScopeBox.SelectedIndex == 0 && !new HashSet<string>(
					_open().Select(e => e.Path), WorkspaceScanner.PathComparer).SetEquals(_results.Select(r => r.Path));
				if (!_loadedOnce || changed) StartScan();
				else RefreshDirty();
			};
		}

		private void RepositoryUpdated(object sender, EventArgs<UserControls.RepositoryUserControl> args)
		{
			string path = args.Value?.GitModule?.Path;
			if (_closed || path == null || !_loadedOnce) return;
			_dirty.Add(System.IO.Path.TrimEndingDirectorySeparator(path));
			if (IsLoaded && IsEffectivelyVisible) RefreshDirty();
		}

		private async void RefreshDirty()
		{
			if (_closed || !IsLoaded || !IsEffectivelyVisible || _scan != null || _fetch != null || _dirty.Count == 0) return;
			var targets = _results.Where(row => _dirty.Contains(row.Path)).Select(row => row.Status.Entry).ToArray();
			_dirty.Clear();
			if (targets.Length == 0) return;
			using var work = new CancellationTokenSource();
			_scan = work;
			UpdateBatchButtons();
			try
			{
				var updates = new ConcurrentDictionary<string, WorkspaceStatus>(WorkspaceScanner.PathComparer);
				await WorkspaceScanner.ScanAsync(targets, status => updates[status.Entry.Path] = status, work.Token);
				if (_scan != work) return;
				for (int i = 0; i < _results.Count; i++)
				{
					var previous = _results[i];
					if (!updates.TryGetValue(previous.Path, out var status)) continue;
					var row = new WorkspaceRow(status, _active) { Marked = previous.Marked };
					row.SetBatchState(previous.FetchState, false);
					row.PropertyChanged += RowChanged;
					_results[i] = row;
				}
			}
			catch (OperationCanceledException) { }
			catch (Exception ex) { Log.Warn("Workspace update failed: " + ex.GetType().Name); }
			finally
			{
				if (_scan == work)
				{
					_scan = null;
					RenderRows();
					RefreshDirty();
				}
			}
		}

		internal bool UpdateContext(string active, WorkspaceEntry[] mm, bool worktrees)
		{
			if (_fetch != null || _closed) return false;
			StopScan();
			_loadedOnce = false;
			_mm = mm;
			_active = active == null ? null : System.IO.Path.TrimEndingDirectorySeparator(active);
			ScopeBox.SelectionChanged -= ScopeChanged;
			ScopeBox.Items.Clear();
			ScopeBox.Items.Add(Current("Open repositories"));
			_worktreeScope = active == null ? null : Current("Worktrees");
			_mmScope = mm == null ? null : Current("Git MM subrepositories");
			if (_worktreeScope != null) ScopeBox.Items.Add(_worktreeScope);
			if (_mmScope != null) ScopeBox.Items.Add(_mmScope);
			if (_memberScope != null) ScopeBox.Items.Add(_memberScope);
			ScopeBox.SelectedItem = (worktrees ? _worktreeScope : _mmScope) ??
				(_workspace?.Members.Length > 0 ? _memberScope : ScopeBox.Items[0]);
			ScopeBox.SelectionChanged += ScopeChanged;
			if (IsLoaded) StartScan();
			return true;
		}

		private void ScopeChanged(object sender, SelectionChangedEventArgs e)
		{
			FetchSummary.Text = FetchHelp;
			StartScan();
		}

		internal void Detach()
		{
			_closed = true;
			if (_jobs == null) _fetch?.Cancel();
			StopScan();
		}

		private void Membership_Click(object sender, RoutedEventArgs e)
		{
			if (_workspace == null || _fetch != null || Rows.SelectedItem is not WorkspaceRow row) return;
			_workspace.SetMembership(row.Path, !_workspace.ContainsMember(row.Path));
			ForkPlusSettings.Default.Save();
			if (ScopeBox.SelectedItem == _memberScope) StartScan();
			else UpdateDetails();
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
			_loadedOnce = true;
			_dirty.Clear();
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
				IEnumerable<WorkspaceEntry> entries = ScopeBox.SelectedItem == _mmScope ? _mm :
					ScopeBox.SelectedItem == _memberScope ? _workspace.Members.Select(path => new WorkspaceEntry(path)) : _open();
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
					RefreshDirty();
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
			DetailsText.Text = selected?.Failed == true ? selected.FetchHint + "    " + selected.Details : selected?.Details ?? " ";
			ToolTip.SetTip(DetailsText, DetailsText.Text);
			MembershipButton.IsVisible = _workspace != null && selected != null;
			if (MembershipButton.IsVisible)
			{
				bool member = _workspace.ContainsMember(selected.Path);
				MembershipButton.Content = Current(member ? "Remove from workspace" : "Add to workspace");
				MembershipButton.IsEnabled = _fetch == null && (member || selected.Status.CanOpen);
			}
			WorktreeActions.IsVisible = selected != null && _worktreeScope != null &&
				ScopeBox.SelectedItem == _worktreeScope && !selected.Status.Entry.IsMain && !selected.Status.Entry.IsBare;
			WorktreeActions.IsEnabled = _scan == null && _fetch == null;
			if (WorktreeActions.IsVisible)
			{
				var tree = selected.Status.Entry;
				if (LockReason.Tag != tree)
				{
					LockReason.Tag = tree;
					LockReason.Text = tree.LockReason ?? "";
				}
				LockReason.PlaceholderText = Current("Lock reason (optional)");
				LockReason.IsReadOnly = tree.IsLocked;
				LockButton.Content = Current(tree.IsLocked ? "Unlock" : "Lock");
				LockButton.IsVisible = tree.IsLocked || selected.Status.CanOpen;
				LockReason.IsVisible = LockButton.IsVisible;
				RepairButton.IsVisible = !selected.Status.CanOpen;
			}
			CopyButton.IsEnabled = selected != null;
			OpenButton.IsEnabled = selected?.Status.CanOpen == true;
			CopyButton.Content = Current("Copy Path");
		}

		private readonly Action<HashSet<string>, IReadOnlyDictionary<string, WorkspaceStatus>> _invalidate;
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
			int eligible = _visible.Count(r => r.Status.CanFetch);
			int marked = _visible.Count(r => r.Marked);
			int failed = _visible.Count(r => r.Retryable && r.Status.CanFetch);
			bool idle = _scan == null && _fetch == null;
			SelectVisible.IsEnabled = idle && eligible > 0;
			SelectVisible.IsChecked = marked == 0 ? false : marked == eligible ? true : null;
			WorktreeActions.IsEnabled = idle;
			PullButton.Content = FormatCurrent("Fast-forward ({0})", marked);
			PullButton.IsEnabled = idle && marked > 0;
			ToolTip.SetTip(PullButton, Current("Preview selected repositories. Only clean branches that can fast-forward will be updated."));
			FetchButton.Content = FormatCurrent("Fetch selected ({0})", marked);
			FetchButton.IsEnabled = idle && marked > 0;
			ToolTip.SetTip(FetchButton, FetchHelp);
			RetryButton.IsVisible = failed > 0 && idle;
			RetryButton.Content = FormatCurrent("Retry failed ({0})", failed);
		}

		private void Lock_Click(object sender, RoutedEventArgs e) => ManageWorktree(false);
		private void Repair_Click(object sender, RoutedEventArgs e) => ManageWorktree(true);

		private async void ManageWorktree(bool repair)
		{
			if (_closed || _scan != null || _fetch != null || ScopeBox.SelectedItem != _worktreeScope || Rows.SelectedItem is not WorkspaceRow row) return;
			var entry = row.Status.Entry;
			var root = _active;
			string reason = LockReason.Text?.Trim();
			string destination = null;
			if (repair && !OpenDialog.SelectDirectory(TopLevel.GetTopLevel(this) as Window,
				"Repair worktree...", root, out destination)) return;
			if (_closed || _scan != null || _fetch != null || Rows.SelectedItem != row) return;
			using var work = new CancellationTokenSource();
			_scan = work;
			UpdateBatchButtons();
			ScopeBox.IsEnabled = false;
			RefreshButton.Content = Current("Stop");
			bool changed = false;
			try
			{
				if (repair && !await Task.Run(() => WorkspaceOperations.CanRepair(new WorkspaceEntry(root).ResolveCommonDirectory(), entry.Path, destination)))
				{
					if (_scan == work) FetchSummary.Text = Current("Select the moved folder for this worktree.");
					return;
				}
				if (_scan != work || _closed || work.IsCancellationRequested || Rows.SelectedItem != row) return;
				string action = repair ? "repair" : entry.IsLocked ? "unlock" : "lock";
				string target = destination ?? entry.Path;
				string args = action == "lock" && !string.IsNullOrEmpty(reason) ? " --reason " + reason.Quotify() : "";
				var rows = new[] { new KeyValuePair<string, string>(entry.Path, "git worktree " + action + args + " -- " + target.Quotify()) };
				if (new GitWorkflowWindow("Worktrees", root, rows, repair ? "Repair" : entry.IsLocked ? "Unlock" : "Lock").ShowDialog() != true
					|| _scan != work || _closed) return;
				changed = await Task.Run(() => WorkspaceOperations.ChangeWorktreeAsync(root, entry, destination, reason, work.Token));
				if (_scan == work) FetchSummary.Text = changed ? FetchHelp : Current("Worktree operation failed. Refresh and verify the path.");
			}
			catch (Exception)
			{
				if (_scan == work) FetchSummary.Text = Current("Worktree operation failed. Refresh and verify the path.");
			}
			finally
			{
				ScopeBox.IsEnabled = true;
				if (_scan == work)
				{
					_scan = null;
					RefreshButton.Content = Current("Refresh");
					UpdateBatchButtons();
					if (changed)
					{
						_invalidate?.Invoke(new HashSet<string>(WorkspaceScanner.PathComparer) { root, destination ?? entry.Path },
							new Dictionary<string, WorkspaceStatus>());
						StartScan();
					}
				}
			}
		}

		private async void Pull_Click(object sender, RoutedEventArgs e)
		{
			if (_closed || _scan != null || _fetch != null) return;
			var selected = _visible.Where(row => row.Marked && row.Status.CanFetch).ToArray();
			if (selected.Length == 0) return;
			using var work = new CancellationTokenSource();
			_scan = work;
			UpdateBatchButtons();
			RefreshButton.Content = Current("Stop");
			ScopeBox.IsEnabled = Filters.IsEnabled = SearchBox.IsEnabled = ClearButton.IsEnabled = Rows.IsEnabled = false;
			FetchSummary.Text = Current("Scanning...");
			var plans = new ConcurrentDictionary<string, WorkspaceOperations.PullPlan>(WorkspaceScanner.PathComparer);
			bool approved = false;
			try
			{
				await Parallel.ForEachAsync(selected, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = work.Token },
					async (row, ct) =>
					{
						try { plans[row.Path] = await WorkspaceOperations.PlanAsync(row.Status.Entry, ct); }
						catch (Exception ex) when (!ct.IsCancellationRequested && ex is OperationCanceledException
							or System.IO.IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
						{
							plans[row.Path] = new(null, null, null, null, null, null, "Status unavailable");
						}
					});
				if (_closed || _scan != work || work.IsCancellationRequested) return;
				int ready = plans.Values.Count(p => p.Skip == null);
				var rows = selected.Select(row =>
				{
					var plan = plans[row.Path];
					string result = plan.Skip == null ? plan.Branch + " ← " + plan.Upstream : Current("Skipped") + " · " + Current(plan.Skip);
					return new KeyValuePair<string, string>(row.Name + "    " + result, row.Path);
				});
				approved = new GitWorkflowWindow("Workspace Overview",
					Current("Preview selected repositories. Only clean branches that can fast-forward will be updated."),
					rows, ready == 0 ? null : FormatCurrent("Fast-forward ({0})", ready)).ShowDialog() == true && ready > 0;
			}
			catch (OperationCanceledException) { }
			catch (Exception ex) { Log.Warn("Pull preview: " + ex.GetType().Name); FetchSummary.Text = Current("Status unavailable"); }
			finally
			{
				ScopeBox.IsEnabled = Filters.IsEnabled = SearchBox.IsEnabled = ClearButton.IsEnabled = Rows.IsEnabled = true;
				if (_scan == work)
				{
					_scan = null;
					RefreshButton.Content = Current("Refresh");
					if (FetchSummary.Text == Current("Scanning...")) FetchSummary.Text = FetchHelp;
					UpdateBatchButtons();
					if (approved && !work.IsCancellationRequested && !_closed) RunBatch(false, plans);
					else RefreshDirty();
				}
			}
		}

		private KeyValuePair<string, string>[] _report = [];
		private string _reportSummary;

		private void Report_Click(object sender, RoutedEventArgs e)
		{
			if (_report.Length > 0)
				new GitWorkflowWindow("Batch report", _reportSummary, _report, searchable: true).ShowDialog();
		}

		private void Fetch_Click(object sender, RoutedEventArgs e) => RunBatch(false);
		private void Retry_Click(object sender, RoutedEventArgs e) => RunBatch(true);

		private async void RunBatch(bool retry, IReadOnlyDictionary<string, WorkspaceOperations.PullPlan> pulls = null)
		{
			if (_closed || _scan != null || _fetch != null) return;
			var targets = _visible.Where(r => r.Status.CanFetch && (pulls != null ? pulls.ContainsKey(r.Path) : retry ? r.Retryable : r.Marked))
				.ToDictionary(r => r.Path, WorkspaceScanner.PathComparer);
			if (targets.Count == 0) return;
			if (_workspace != null && pulls == null)
			{
				var rows = targets.Values.Select(row => new KeyValuePair<string, string>(row.Name, row.Path));
				if (new GitWorkflowWindow("Workspace Overview", FetchHelp, rows,
					FormatCurrent("Fetch selected ({0})", targets.Count)).ShowDialog() != true || _closed) return;
			}

			using var work = new CancellationTokenSource();
			_fetch = work;
			ReportButton.IsVisible = false;
			var details = new ConcurrentDictionary<string, (string Reason, string Tip)>(WorkspaceScanner.PathComparer);
			void Detail(WorkspaceEntry entry, string reason, string tip) => details[entry.Path] = (reason, tip);
			ScopeBox.IsEnabled = Filters.IsEnabled = SearchBox.IsEnabled = ClearButton.IsEnabled = false;
			RefreshButton.Content = Current("Stop");
			foreach (var row in _results)
				row.SetBatchState(targets.ContainsKey(row.Path) ? WorkspaceFetchState.Queued : row.FetchState, true);
			UpdateDetails();
			UpdateBatchButtons();
			FetchSummary.Text = pulls == null ? FetchHelp : Current("Pulling...");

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
					row.SetBatchState(update.state, true);
				}
				if (!_closed)
					ProgressText.Text = $"{Current(pulls == null ? "Fetching..." : "Pulling...")}  {finished} / {targets.Count}";
			}
			var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
			timer.Tick += (_, _) => Drain();
			try
			{
				Drain();
				timer.Start();
				var entries = targets.Values.Select(row => row.Status.Entry).ToArray();
				void Publish(WorkspaceEntry entry, WorkspaceFetchState state, string common) =>
					pending.Enqueue((entry, state, common));
				if (_jobs == null) await WorkspaceFetch.RunAsync(entries, Publish, work.Token, pulls, Detail);
				else await WorkspaceFetch.ScheduleAsync(_jobs, entries, Publish, work, pulls, Detail);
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
				_invalidate?.Invoke(changed, refreshed);
			}
			int fetched = 0, skipped = 0, failed = 0, stopped = 0;
			var report = new List<KeyValuePair<string, string>>(targets.Count);
			static string Short(string sha) => sha is { Length: >= 8 } ? sha[..8] : "—";
			foreach (var row in targets.Values)
			{
				var state = row.FetchState;
				if (state is WorkspaceFetchState.Queued or WorkspaceFetchState.Fetching)
					state = work.IsCancellationRequested ? WorkspaceFetchState.Stopped : WorkspaceFetchState.Failed;
				// Preserve specific failure categories before the row switches to the general pull retry state.
				row.SetBatchState(state, true);
				var result = row.FetchHint;
				string revision = "";
				if (pulls != null)
				{
					var plan = pulls[row.Path];
					var detail = details.GetValueOrDefault(row.Path);
					if (detail.Reason != null) result += " · " + Current(detail.Reason);
					revision = "    " + (plan.Branch ?? "—") + "    " + Short(plan.Commit);
					if (detail.Tip != null) revision += " → " + Short(detail.Tip);
				}
				report.Add(new(row.Name + "   ·   " + result, row.Path + revision));
				if (pulls != null && WorkspaceFetch.CanRetry(state)) state = WorkspaceFetchState.PullFailed;
				_fetchHistory[row.Path] = state;
				if (state is WorkspaceFetchState.Fetched or WorkspaceFetchState.Pulled or WorkspaceFetchState.Current) fetched++;
				else if (state is WorkspaceFetchState.NoRemotes or WorkspaceFetchState.Skipped) skipped++;
				else if (state == WorkspaceFetchState.Stopped) stopped++;
				else failed++;
			}
			if (_closed) return;
			FetchSummary.Text = FormatCurrent(pulls == null ? "Fetched {0}   Failed {1}   No remotes {2}   Stopped {3}" :
				"Completed {0}   Failed {1}   Skipped {2}   Stopped {3}. Failed repositories remain checked.", fetched, failed, skipped, stopped);
			if (work.IsCancellationRequested)
				FetchSummary.Text += "   " + Current("Refresh to check the latest status.");
			_report = report.ToArray();
			_reportSummary = FetchSummary.Text;
			ReportButton.Content = Current("Batch report");
			ReportButton.IsVisible = true;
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
				row.Marked = pulls != null && targets.ContainsKey(row.Path) && row.FetchState == WorkspaceFetchState.PullFailed;
			}
			RefreshButton.Content = Current("Refresh");
			ScopeBox.IsEnabled = Filters.IsEnabled = SearchBox.IsEnabled = ClearButton.IsEnabled = true;
			RenderRows();
			RefreshDirty();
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
				await TopLevel.GetTopLevel(this).Clipboard.SetTextAsync(row.Path);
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
			if (!row.Status.CanOpen) return;
			// A path removed since the last scan must not resolve to its parent.
			if (row.Status.IsGitMmRoot ? !UserControls.GitMmUserControl.IsGitMmWorkspace(row.Path) :
				!System.IO.Directory.Exists(System.IO.Path.Combine(row.Path, ".git")) && !System.IO.File.Exists(System.IO.Path.Combine(row.Path, ".git")))
			{
				DetailsText.Text = Current("Repository unavailable") + "    " + row.Path;
				return;
			}
			try
			{
				if (_openEntry(row.Path, ScopeBox.SelectedItem == _mmScope))
				{
					if (_workspace == null) _close();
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

		private void Close_Click(object sender, RoutedEventArgs e) => _close();

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Key == Key.Escape && _workspace == null) _close();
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
