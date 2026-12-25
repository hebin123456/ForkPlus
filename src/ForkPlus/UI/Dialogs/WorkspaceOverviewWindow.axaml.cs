using System;
using System.Collections.Concurrent;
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
	internal sealed class WorkspaceRow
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

		internal WorkspaceRow(WorkspaceStatus status, string active)
		{
			Status = status;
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
			bool worktrees, Func<string, bool, bool> openEntry)
		{
			ShowLogo = ShowHeader = ShowFooter = false;
			InitializeComponent();
			CanResize = true;
			_open = open;
			_mm = mm;
			_active = active == null ? null : System.IO.Path.TrimEndingDirectorySeparator(active);
			_openEntry = openEntry;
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
			ScopeBox.SelectionChanged += (_, _) => StartScan();
			SearchBox.TextChanged += (_, _) =>
			{
				SearchHint.IsVisible = string.IsNullOrEmpty(SearchBox.Text);
				ClearButton.IsVisible = !SearchHint.IsVisible;
				RenderRows();
			};
			foreach (string key in new[] { "Repositories", "Changes", "Conflicts", "Ahead / behind", "Unavailable" })
				AddFilter(Current(key));
			Opened += (_, _) => { SearchBox.Focus(); StartScan(); };
			Closed += (_, _) => StopScan();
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
					_results.Add(new WorkspaceRow(result, _active));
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
			Rows.ItemsSource = visible;
			Rows.SelectedItem = visible.FirstOrDefault(row => WorkspaceScanner.PathComparer.Equals(row.Path, _preferred))
				?? visible.FirstOrDefault();
			_rendering = false;
			if (_scan == null && Rows.SelectedItem != null)
				Rows.ScrollIntoView(Rows.SelectedItem);
			UpdateDetails();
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
			DetailsText.Text = selected?.Details ?? " ";
			CopyButton.IsEnabled = selected != null;
			OpenButton.IsEnabled = selected?.Status.CanOpen == true;
			CopyButton.Content = Current("Copy Path");
		}

		private void Refresh_Click(object sender, RoutedEventArgs e)
		{
			if (_scan != null) _scan.Cancel();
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
			if (!row.Status.CanOpen) return;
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
			else if (e.Key == Key.F5 && _scan == null) StartScan();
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
