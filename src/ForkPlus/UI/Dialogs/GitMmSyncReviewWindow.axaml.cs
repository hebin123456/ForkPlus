using System;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitMmSyncReviewWindow : ForkPlusDialogWindow
	{
		private static string T(string text) => PreferencesLocalization.Current(text);
		private readonly SyncChange[] _rows;
		private readonly bool _report;
		private readonly bool _forced;
		private CancellationTokenSource _details;
		internal RevisionDiffTarget.Range Comparison { get; private set; }
		internal string OpenPath { get; private set; }

		internal GitMmSyncReviewWindow(string root, string[] args, SyncChange[] rows, string outcome = null)
		{
			InitializeComponent();
			ShowLogo = false;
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
			Search.PlaceholderText = T("Search");
			Attention.Content = T(_report ? "Changes and warnings" : "Needs attention");
			HiddenOnly.Content = T("Hidden") + " (" + rows.Count(x => x.Current.Hidden) + ")";
			Search.TextChanged += (_, _) => Filter();
			Attention.IsCheckedChanged += (_, _) => Filter();
			HiddenOnly.IsCheckedChanged += (_, _) => Filter();
			Compare.Content = T("Compare");
			Compare.Click += (_, _) =>
			{
				if (Repositories.SelectedItem is not SyncChange { Moved: true } item ||
					Sha.Parse(item.Before.Head) is not Sha from || Sha.Parse(item.After.Head) is not Sha to) return;
				Comparison = new RevisionDiffTarget.Range(to, from);
				OpenPath = item.Current.Path;
				OnCancel();
			};
			OpenRepo.Content = T("Open Repository");
			OpenRepo.Click += (_, _) =>
			{
				if (Repositories.SelectedItem is not SyncChange item) return;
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
			Repositories.SelectionChanged += (_, _) => SelectRepository();
			Closed += (_, _) => _details?.Cancel();
			Filter();
		}

		protected override bool IsSubmitAllowed => !_report && (!_forced || Acknowledge?.IsChecked == true);
		protected override void OnSubmit()
		{
			if (IsSubmitAllowed) base.OnSubmit();
		}

		private void Filter()
		{
			var items = _rows.Where(x => (x.Current.Status.Matches(Search.Text) || x.Before?.Status.Matches(Search.Text) == true)
				&& (HiddenOnly.IsChecked != true || x.Current.Hidden)
				&& (Attention.IsChecked != true || x.Current.Attention || (_report && (x.Changed || x.Unknown)))).ToArray();
			Repositories.ItemsSource = items;
			Repositories.SelectedIndex = items.Length > 0 ? 0 : -1;
			if (items.Length == 0) SelectRepository();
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
