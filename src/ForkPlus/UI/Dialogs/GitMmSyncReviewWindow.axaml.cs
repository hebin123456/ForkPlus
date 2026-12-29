using System;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitMmSyncReviewWindow : ForkPlusDialogWindow
	{
		private static string T(string text) => PreferencesLocalization.Current(text);
		private SyncChange[] _rows;
		private bool _archived;
		private bool _readFailed;
		private CancellationTokenSource _reading;
		internal Guid? SelectedRunId { get; private set; }
		private readonly string _root;
		private readonly string[] _args;
		private bool _updating;
		private string _preferredPath;
		private string _searchText;
		private SyncChange _shown;
		internal string[] SyncRequest { get; private set; }
		internal (string Query, string Selected, bool Attention, bool Hidden, bool Inspect, bool Changed) ViewState =>
			(Search.Text, _preferredPath, Attention.IsChecked == true, HiddenOnly.IsChecked == true, InspectOnly.IsChecked == true, ChangedOnly.IsChecked == true);
		private readonly bool _report;
		private readonly bool _forced;
		private CancellationTokenSource _details;
		internal RevisionDiffTarget.Range Comparison { get; private set; }
		internal string ComparisonFile { get; private set; }
		internal string OpenPath { get; private set; }

		internal GitMmSyncReviewWindow(string root, string[] args, SyncChange[] rows, string outcome = null)
		{
			ShowLogo = false;
			InitializeComponent();
			_root = root;
			_args = args;
			_rows = rows;
			_report = outcome != null;
			VersionCard.Classes.Set("recordedVersions", _report);
			_forced = !_report && GitMmSyncReview.IsForced(args);
			DialogTitle = T(_report ? "Sync report" : "Review sync") + "   ·   " + rows.Length;
			DialogDescription = _report ? outcome + "  ·  " + T("HEAD changed") + " " + rows.Count(x => x.Moved)
				+ "  ·  " + T("Local state changed") + " " + rows.Count(x => x.StateChanged)
				: T("Needs attention") + " " + rows.Count(x => x.Current.Attention) + "  ·  " +
					T("Local scan only. The manifest may include other projects.");
			Command.Text = CommandPreviewRedaction.ForDisplay(root + Environment.NewLine + GitMmCommandPreviewHelper.Format(args));
			ToolTip.SetTip(Command, Command.Text);
			ShowSubmitButton = !_report;
			SubmitButtonTitle = T(_forced ? "Force sync" : "Sync");
			CancelButtonTitle = T(_report ? "Close" : "Cancel");
			Acknowledge.IsVisible = _forced;
			Warning.Text = T("I understand that forced sync may reset files or delete projects with local changes.");
			Acknowledge.IsCheckedChanged += (_, _) => UpdateSubmitButton();
			ScopeNote.Text = T(_report
				? "The exit code is for the whole command. Local changes do not identify which projects failed."
				: GitMmSyncReview.SelectedPath(args) != null
					? "Only this project will be synced. Force options are off."
					: "Filters change the list only. Sync runs the command above.");
			Search.Placeholder = T("Search name, path, branch or commit");
			Attention.Content = T(_report ? "Changes and warnings" : "Needs attention");
			HiddenOnly.Content = T("Hidden") + " (" + rows.Count(x => x.Current.Hidden) + ")";
			InspectOnly.Content = T("Check issues") + " (" + rows.Count(x => x.NeedsInspection) + ")";
			InspectOnly.IsVisible = _report;
			InspectOnly.IsCheckedChanged += (_, _) => Filter();
			Search.TextChanged += (_, _) => { if (Search.Text != _searchText) Filter(); };
			Search.KeyDown += (_, e) =>
			{
				if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Enter or Key.Down or Key.Up)) return;
				e.Handled = true;
				if (Search.Text != _searchText) Filter();
				if (Repositories.ItemCount == 0) return;
				if (e.Key == Key.Enter) Repositories.Focus();
				else Repositories.SelectedIndex = Math.Clamp(Repositories.SelectedIndex + (e.Key == Key.Up ? -1 : 1), 0, Repositories.ItemCount - 1);
				Repositories.ScrollIntoView(Repositories.SelectedIndex);
			};
			Attention.IsCheckedChanged += (_, _) => Filter();
			HiddenOnly.IsCheckedChanged += (_, _) => Filter();
			Compare.Content = T("Compare");
			Compare.Click += (_, _) => OpenComparison(null);
			SyncOne.Content = T("Sync only this project…");
			SyncOne.Click += (_, _) =>
			{
				if (!_report || _archived || Search.Text != _searchText || Repositories.SelectedItem is not SyncChange row) return;
				SyncRequest = GitMmSyncReview.SelectedSync(_root, _args, row);
				if (SyncRequest != null) OnCancel();
			};
			OpenRepo.Content = T("Open Repository");
			OpenRepo.Click += (_, _) =>
			{
				if (!OpenRepo.IsEnabled || Search.Text != _searchText || Repositories.SelectedItem is not SyncChange { After.Unavailable: false } item) return;
				OpenPath = item.Current.Path;
				OnCancel();
			};
			Repositories.ItemTemplate = new FuncDataTemplate<SyncChange>((item, _) =>
			{
				if (item == null) return new TextBlock();
				var panel = new StackPanel { Margin = new Thickness(3), Spacing = 3 };
				panel.Children.Add(new TextBlock { Text = item.Current.Status.Entry.Name, FontWeight = FontWeight.SemiBold,
					TextTrimming = TextTrimming.CharacterEllipsis });
				panel.Children.Add(new TextBlock { Text = Label(item), FontSize = 12, TextWrapping = TextWrapping.Wrap });
				return panel;
			});
			Repositories.SelectionChanged += (_, _) =>
			{
				if (_updating) return;
				if (Repositories.SelectedItem is SyncChange selected) _preferredPath = selected.Current.Path;
				SelectRepository();
			};
			Closed += (_, _) => { _reading?.Cancel(); _details?.Cancel(); };
			Filter();
		}

		internal static string Outcome(GitMmSyncRun run) =>
			T(run.ResultKey) + "  ·  " + PreferencesLocalization.FormatCurrent("Exit code: {0}", run.ExitCode);

		private sealed record RunLabel(string Time, string Command, string Count, string Result, bool Failed)
		{
			public override string ToString() => $"{Time} · {Command} · {Count} · {Result}";
		}

		internal void EnableHistory(GitMmSyncHistory history, GitMmSyncRun[] runs, GitMmSyncRun live, Guid? selected, bool saved)
		{
			if (!_report || runs.Length == 0) return;
			var liveRows = _rows;
			HistoryBar.IsVisible = true;
			Attention.Content = T("Local changes");
			HistoryLabel.Text = T("Sync history");
			AutomationProperties.SetName(RunPicker, HistoryLabel.Text);
			ToolTip.SetTip(RunPicker, PreferencesLocalization.FormatCurrent("Last {0} syncs in this workspace", GitMmSyncHistory.Limit));
			ChangedOnly.IsVisible = true;
			ChangedOnly.Content = T("Changed only");
			ChangedOnly.IsCheckedChanged += (_, _) => Filter();
			RunPicker.ItemsSource = runs.Select(x => new RunLabel(x.Completed.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
				"git mm " + x.Command, $"{x.Changed}/{x.Total}", T(x.Canceled ? "Canceled" : x.ExitCode == 0 ? "Done" : "Failed"),
				!x.Canceled && x.ExitCode != 0)).ToArray();
			RunPicker.SelectionChanged += (_, _) =>
			{
				int index = RunPicker.SelectedIndex;
				if (index >= 0 && index < runs.Length)
					ShowRun(history, runs[index], runs[index].Id == live?.Id ? liveRows : null, saved);
			};
			RunPicker.SelectedIndex = Math.Max(0, Array.FindIndex(runs, run => run.Id == selected));
		}

		private async void ShowRun(GitMmSyncHistory history, GitMmSyncRun run, SyncChange[] liveRows, bool saved)
		{
			_reading?.Cancel();
			_reading = null;
			_readFailed = false;
			SelectedRunId = run.Id;
			_archived = liveRows == null;
			CommandPreview.IsVisible = !_archived;
			ScopeNote.Text = T(_archived ? "Saved local observations. Select a repository to compare the recorded commits."
				: !saved ? "This report is available only until the workspace closes."
				: "The exit code is for the whole command. Local changes do not identify which projects failed.");
			DialogTitle = T("Sync report") + "   ·   " +
				PreferencesLocalization.FormatCurrent("{0}/{1} repositories changed", run.Changed, run.Total);
			DialogDescription = Outcome(run);
			_updating = true;
			ChangedOnly.IsChecked = run.Changed > 0;
			Attention.IsChecked = HiddenOnly.IsChecked = InspectOnly.IsChecked = false;
			Search.Text = "";
			_updating = false;
			if (_archived)
			{
				// Clear the old selection before any asynchronous read. A late response
				// must never install another run's files, revision range or actions.
				using var request = new CancellationTokenSource();
				_reading = request;
				SetReportRows([]);
				try
				{
					var archived = await System.Threading.Tasks.Task.Run(() => history.Read(run, request.Token));
					if (request.IsCancellationRequested) return;
					_readFailed = archived == null;
					liveRows = archived ?? [];
				}
				catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
				finally { if (_reading == request) _reading = null; }
			}
			if (!_readFailed)
				DialogDescription = Outcome(run) + "  ·  " + T("HEAD changed") + " " + liveRows.Count(x => x.Moved)
					+ "  ·  " + T("Local state changed") + " " + liveRows.Count(x => x.StateChanged);
			SetReportRows(liveRows);
		}

		private void SetReportRows(SyncChange[] rows)
		{
			_rows = rows;
			HiddenOnly.Content = T("Hidden") + " (" + rows.Count(x => x.Current.Hidden) + ")";
			InspectOnly.Content = T("Check issues") + " (" + rows.Count(x => x.NeedsInspection) + ")";
			Filter();
		}

		internal void RestoreView((string Query, string Selected, bool Attention, bool Hidden, bool Inspect, bool Changed) state)
		{
			_updating = true;
			Search.Text = state.Query;
			_preferredPath = state.Selected;
			Attention.IsChecked = state.Attention;
			HiddenOnly.IsChecked = state.Hidden;
			InspectOnly.IsChecked = state.Inspect;
			ChangedOnly.IsChecked = state.Changed;
			_updating = false;
			Filter();
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (!e.Handled && e.Key == Key.F && e.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control))
			{
				Search.Focus();
				Search.SelectAll();
				e.Handled = true;
			}
			else if (!e.Handled && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && !string.IsNullOrEmpty(Search.Text))
			{
				Search.Text = "";
				Search.Focus();
				e.Handled = true;
			}
			else base.OnKeyDown(e);
		}

		protected override bool IsSubmitAllowed => !_report && Search?.Text == _searchText && (!_forced || Acknowledge?.IsChecked == true) &&
			(Repositories?.ItemCount > 0 || (string.IsNullOrWhiteSpace(Search?.Text) &&
				Attention?.IsChecked != true && HiddenOnly?.IsChecked != true));
		protected override void OnSubmit()
		{
			if (IsSubmitAllowed) base.OnSubmit();
		}

		private void Filter()
		{
			if (_updating) return;
			_searchText = Search.Text;
			string query = _searchText?.Trim();
			bool history = HistoryBar.IsVisible;
			var items = _rows.Where(x => (x.Current.Status.Matches(query) || x.Before?.Status.Matches(query) == true)
				&& (ChangedOnly.IsChecked != true || x.Changed)
				&& (InspectOnly.IsChecked != true || x.NeedsInspection)
				&& (HiddenOnly.IsChecked != true || x.Current.Hidden)
				&& (Attention.IsChecked != true || (history ? x.Current.Status.Changed > 0 :
					x.Current.Attention || (_report && (x.Changed || x.Unknown))))).ToArray();
			var selected = items.FirstOrDefault(x => WorkspaceScanner.PathComparer.Equals(x.Current.Path, _preferredPath))
				?? items.FirstOrDefault();
			_preferredPath ??= selected?.Current.Path;
			_updating = true;
			try
			{
				Repositories.ItemsSource = items;
				Repositories.SelectedItem = selected;
				if (selected != null) Repositories.ScrollIntoView(selected);
			}
			finally { _updating = false; }
			VisibleCount.Text = $"{items.Length} / {_rows.Length}";
			UpdateSubmitButton();
			if (selected == null || !ReferenceEquals(selected, _shown)) SelectRepository();
		}

		private string Label(SyncChange item)
		{
			var s = item.Current;
			string state = s.Unavailable ? T("Unavailable") : s.InProgress ? "⚠ " + (s.Operation ?? T("Conflicts"))
				: s.Status.Changed > 0 ? T("Local changes") + " · " + s.Status.Changed : T("Clean");
			if (_report)
			{
				if (item.After == null) return T("No longer detected");
				string delta = item.Unknown ? T("Unknown") : item.Before == null ? T("Newly detected")
					: item.Moved ? T("HEAD changed") : T("HEAD unchanged");
				if (item.Before?.Status.Branch is string from && s.Status.Branch is string to && from != to)
					delta = from + " → " + to;
				else if (!item.Moved && item.TrackingChanged && item.Before.Status.HasTrackingCounts && s.Status.HasTrackingCounts &&
					item.Before.Status.Upstream == s.Status.Upstream)
				{
					var old = item.Before.Status;
					delta = string.Join("  ·  ", new[] {
						old.Ahead != s.Status.Ahead ? T("Ahead") + $" {old.Ahead} → {s.Status.Ahead}" : null,
						old.Behind != s.Status.Behind ? T("Behind") + $" {old.Behind} → {s.Status.Behind}" : null
					}.Where(x => x != null));
				}
				else if (item.StateChanged) delta += "  ·  " + T("Local state changed");
				state = s.Attention ? delta + "  ·  " + state : delta;
			}
			return state + (s.Hidden ? "  ·  " + T("Hidden") : "");
		}

		private sealed record FileLabel(ChangedFile File)
		{
			public string Path => File.Path;
			public string DisplayPath => File.OldPath == null ? Path : File.OldPath + " → " + Path;
			public bool Added => File.Status == StatusType.Added;
			public bool Deleted => File.Status == StatusType.Deleted;
			public string Kind => T(File.Status switch
			{
				StatusType.Added => "Added", StatusType.Deleted => "Deleted", StatusType.Modified => "Modified",
				StatusType.TypeChanged => "Type changed", StatusType.Renamed => "Rename", StatusType.Copied => "Copy",
				_ => "Unknown"
			});
			public string Hint => T("Compare") + "  ·  " + Kind + "   " + DisplayPath;
		}

		private void File_Click(object sender, RoutedEventArgs e)
		{
			if (sender is Button { DataContext: FileLabel file } && FileRows.Items.Contains(file))
				OpenComparison(file.Path);
		}

		private void OpenComparison(string file)
		{
			if (!Compare.IsVisible || Search.Text != _searchText || Repositories.SelectedItem is not SyncChange { Moved: true } item ||
				Sha.Parse(item.Before.Head) is not Sha from || Sha.Parse(item.After.Head) is not Sha to) return;
			Comparison = new RevisionDiffTarget.Range(to, from);
			ComparisonFile = file;
			OpenPath = item.Current.Path;
			OnCancel();
		}

		private async void SelectRepository()
		{
			_details?.Cancel();
			_shown = Repositories.SelectedItem as SyncChange;
			SyncOne.IsVisible = _report && !_archived && GitMmSyncReview.SelectedSync(_root, _args, _shown) != null;
			DetailsScroll.Offset = default;
			RepoName.Text = Summary.Text = Changes.Text = Commits.Text = StateNote.Text = "";
			FileRows.ItemsSource = null;
			FileRows.IsVisible = false;
			Changes.IsVisible = true;
			ToolTip.SetTip(RepoName, null);
			VersionCard.IsVisible = StateNote.IsVisible = CommitPanel.IsVisible = FileHeading.IsVisible = false;
			Compare.IsVisible = false;
			OpenRepo.IsEnabled = false;
			if (Repositories.SelectedItem is not SyncChange item)
			{
				RepoName.Text = T(_reading != null ? "Loading..." :
					_readFailed ? "This sync report is unavailable." : "No repositories found");
				return;
			}
			var status = item.Current.Status;
			RepoName.Text = _report ? status.Entry.Name : status.Entry.Name + "  ·  " + (status.Branch ?? "—");
			ToolTip.SetTip(RepoName, item.Current.Path);
			OpenRepo.IsEnabled = !_archived && item.After is { Unavailable: false };
			VersionCard.IsVisible = true;
			string Version(SyncSnapshot snapshot, bool shorten)
			{
				if (snapshot == null) return "—";
				if (snapshot.Unavailable) return T("Unavailable");
				string sha = snapshot.Head;
				if (shorten && sha != null) sha = sha[..8];
				return (sha ?? "—") + "   ·   " + (snapshot.Status.Branch ?? "—");
			}
			string LocalState(SyncSnapshot snapshot)
			{
				if (snapshot == null) return "—";
				if (snapshot.Unavailable) return T("Unavailable");
				var s = snapshot.Status;
				return (!snapshot.Attention ? T("Working tree clean") :
					PreferencesLocalization.FormatCurrent("Staged {0}    Unstaged {1}    Untracked {2}    Conflicts {3}",
						s.Staged, s.Unstaged, s.Untracked, s.Conflicts)) +
					(snapshot.Operation == null ? "" : "  ·  " + snapshot.Operation);
			}
			if (_report)
			{
				string Range(bool shorten) => T("Before sync") + "    " + Version(item.Before, shorten) + Environment.NewLine +
					T("After sync") + "    " + Version(item.After, shorten);
				Summary.Text = Range(true);
				ToolTip.SetTip(Summary, Range(false));
				if (item.Before?.Attention == true || item.After?.Attention == true)
					StateNote.Text = T("Before sync") + "   " + LocalState(item.Before) + Environment.NewLine +
						T("After sync") + "   " + LocalState(item.After);
				else if (!item.Moved && !item.TrackingChanged) StateNote.Text = Label(item);
				if (item.TrackingChanged)
				{
					string Tracking(WorkspaceStatus s) => (s.Upstream ?? T("No upstream")) + (!s.HasTrackingCounts ? "" :
						"   ·   " + PreferencesLocalization.FormatCurrent("Ahead: {0}", s.Ahead) + "   " +
						PreferencesLocalization.FormatCurrent("Behind: {0}", s.Behind));
					StateNote.Text += Environment.NewLine + T("Before sync") + "   " + Tracking(item.Before.Status) +
						Environment.NewLine + T("After sync") + "   " + Tracking(item.After.Status);
				}
			}
			else
			{
				Summary.Text = Label(item) + Environment.NewLine + item.Current.Path + Environment.NewLine +
					Version(item.After, false) + Environment.NewLine + LocalState(item.After);
			}
			if (status.Error != null) StateNote.Text += Environment.NewLine + T(status.Error);
			if (item.After?.InProgress == true && !_archived)
				StateNote.Text += Environment.NewLine + T("Resolve unfinished operations before syncing.");
			StateNote.Text = StateNote.Text.Trim();
			StateNote.IsVisible = StateNote.Text.Length > 0;
			if (!_report || item.After is not { Unavailable: false } || (!_archived && !item.Moved)) return;

			using var request = new CancellationTokenSource();
			_details = request;
			try
			{
				if (_archived)
				{
					// A missing worktree must not make Git fall back to the workspace parent.
					string marker = Path.Combine(item.Current.Path, ".git");
					bool present = await System.Threading.Tasks.Task.Run(() => Directory.Exists(marker) || File.Exists(marker));
					if (request.IsCancellationRequested) return;
					OpenRepo.IsEnabled = present;
					if (!present)
					{
						Changes.Text = T("Repository unavailable");
						return;
					}
					if (!item.Moved) return;
				}
				Changes.Text = T("Loading...");
				var comparison = await System.Threading.Tasks.Task.Run(() => GitMmSyncReview.CompareAsync(item, request.Token));
				if (request.IsCancellationRequested) return;
				if (comparison == null) Changes.Text = T("Comparison unavailable");
				else
				{
					Compare.IsVisible = item.Before.Head.Length == 40 && item.After.Head.Length == 40;
					CommitPanel.IsVisible = true;
					CommitHeading.Text = comparison.FastForward ? T("New commits (up to 50)") : T("History diverged or was rewritten");
					Commits.Text = string.Join(Environment.NewLine, comparison.Commits);
					Commits.IsVisible = comparison.Commits.Length > 0;
					FileHeading.IsVisible = true;
					FileHeading.Text = T("Changed files") + "  ·  " + comparison.FileCount;
					var files = comparison.Files.Select(x => new FileLabel(x)).ToArray();
					bool more = comparison.FileCount > files.Length;
					if (Compare.IsVisible)
					{
						FileRows.ItemsSource = files;
						FileRows.IsVisible = files.Length > 0;
						Changes.IsVisible = more;
						Changes.Text = more ? "…" : "";
					}
					else
					{
						// The detached viewer currently accepts SHA-1 IDs only.
						Changes.Text = string.Join(Environment.NewLine, files.Select(x => x.Kind + "   " + x.DisplayPath)) +
							(more ? Environment.NewLine + "…" : "");
					}
				}
			}
			catch (Exception)
			{
				if (!request.IsCancellationRequested) Changes.Text = T("Comparison unavailable");
			}
			finally { if (_details == request) _details = null; }
		}
	}
}
