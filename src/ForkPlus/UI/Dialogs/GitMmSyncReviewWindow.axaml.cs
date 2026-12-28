using System;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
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
		private readonly SyncChange[] _rows;
		private readonly string _root;
		private readonly string[] _args;
		private bool _updating;
		private string _preferredPath;
		private string _searchText;
		private SyncChange _shown;
		internal string[] SyncRequest { get; private set; }
		internal (string Query, string Selected, bool Attention, bool Hidden, bool Inspect) ViewState =>
			(Search.Text, _preferredPath, Attention.IsChecked == true, HiddenOnly.IsChecked == true, InspectOnly.IsChecked == true);
		private readonly bool _report;
		private readonly bool _forced;
		private CancellationTokenSource _details;
		internal RevisionDiffTarget.Range Comparison { get; private set; }
		internal string OpenPath { get; private set; }

		internal GitMmSyncReviewWindow(string root, string[] args, SyncChange[] rows, string outcome = null)
		{
			ShowLogo = false;
			InitializeComponent();
			_root = root;
			_args = args;
			_rows = rows;
			_report = outcome != null;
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
			Compare.Click += (_, _) =>
			{
				if (Search.Text != _searchText || Repositories.SelectedItem is not SyncChange { Moved: true } item ||
					Sha.Parse(item.Before.Head) is not Sha from || Sha.Parse(item.After.Head) is not Sha to) return;
				Comparison = new RevisionDiffTarget.Range(to, from);
				OpenPath = item.Current.Path;
				OnCancel();
			};
			SyncOne.Content = T("Sync only this project…");
			SyncOne.Click += (_, _) =>
			{
				if (!_report || Search.Text != _searchText || Repositories.SelectedItem is not SyncChange row) return;
				SyncRequest = GitMmSyncReview.SelectedSync(_root, _args, row);
				if (SyncRequest != null) OnCancel();
			};
			OpenRepo.Content = T("Open Repository");
			OpenRepo.Click += (_, _) =>
			{
				if (Search.Text != _searchText || Repositories.SelectedItem is not SyncChange { After.Unavailable: false } item) return;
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
			Closed += (_, _) => _details?.Cancel();
			Filter();
		}

		internal void RestoreView((string Query, string Selected, bool Attention, bool Hidden, bool Inspect) state)
		{
			_updating = true;
			Search.Text = state.Query;
			_preferredPath = state.Selected;
			Attention.IsChecked = state.Attention;
			HiddenOnly.IsChecked = state.Hidden;
			InspectOnly.IsChecked = state.Inspect;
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
			var items = _rows.Where(x => (x.Current.Status.Matches(query) || x.Before?.Status.Matches(query) == true)
				&& (InspectOnly.IsChecked != true || x.NeedsInspection)
				&& (HiddenOnly.IsChecked != true || x.Current.Hidden)
				&& (Attention.IsChecked != true || x.Current.Attention || (_report && (x.Changed || x.Unknown)))).ToArray();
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
				if (item.StateChanged) delta += "  ·  " + T("Local state changed");
				state = delta + "  ·  " + state;
			}
			return state + (s.Hidden ? "  ·  " + T("Hidden") : "");
		}

		private async void SelectRepository()
		{
			_details?.Cancel();
			_shown = Repositories.SelectedItem as SyncChange;
			SyncOne.IsVisible = _report && GitMmSyncReview.SelectedSync(_root, _args, _shown) != null;
			DetailsScroll.Offset = default;
			RepoName.Text = Summary.Text = Changes.Text = "";
			Compare.IsVisible = false;
			OpenRepo.IsEnabled = false;
			if (Repositories.SelectedItem is not SyncChange item)
			{
				RepoName.Text = T("No repositories found");
				return;
			}
			var status = item.Current.Status;
			RepoName.Text = status.Entry.Name + "  ·  " + (status.Branch ?? "—");
			OpenRepo.IsEnabled = item.After != null && !item.After.Unavailable;
			Summary.Text = Label(item) + Environment.NewLine + item.Current.Path + Environment.NewLine;
			string Describe(SyncSnapshot snapshot)
			{
				if (snapshot == null) return "—";
				var s = snapshot.Status;
				if (snapshot.Unavailable) return T("Unavailable");
				return (s.Branch ?? "—") + "  ·  " + (snapshot.Head ?? "—") + Environment.NewLine +
					PreferencesLocalization.FormatCurrent("Staged {0}    Unstaged {1}    Untracked {2}    Conflicts {3}",
						s.Staged, s.Unstaged, s.Untracked, s.Conflicts) +
					(snapshot.Operation == null ? "" : "  ·  " + snapshot.Operation);
			}
			if (_report) Summary.Text += T("Before sync") + "   " + Describe(item.Before) + Environment.NewLine +
				Environment.NewLine + T("After sync") + "   ";
			Summary.Text += Describe(item.After);
			if (item.After == null) return;
			if (status.Error != null) Summary.Text += Environment.NewLine + T(status.Error);
			if (item.Current.InProgress)
				Summary.Text += Environment.NewLine + T("Resolve unfinished operations before syncing.");
			if (!_report || !item.Moved) return;
			Changes.Text = T("Loading...");
			using var request = new CancellationTokenSource();
			_details = request;
			try
			{
				var comparison = await System.Threading.Tasks.Task.Run(() => GitMmSyncReview.CompareAsync(item, request.Token));
				if (request.IsCancellationRequested) return;
				if (comparison == null) Changes.Text = T("Comparison unavailable");
				else
				{
					Compare.IsVisible = item.Before.Head.Length == 40 && item.After.Head.Length == 40;
					string commits = comparison.FastForward ?
						T("New commits (up to 50)") + Environment.NewLine + string.Join(Environment.NewLine, comparison.Commits)
						: T("History diverged or was rewritten");
					Changes.Text = commits + Environment.NewLine + Environment.NewLine + T("Changed files") + " · " +
						comparison.FileCount + Environment.NewLine + string.Join(Environment.NewLine, comparison.Files) +
						(comparison.FileCount > comparison.Files.Length ? Environment.NewLine + "…" : "");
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
