using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using ForkPlus.Git.Commands;
using ForkPlus.UI.WpfCompat;
using static ForkPlus.UI.UserControls.Preferences.PreferencesLocalization;

namespace ForkPlus.UI.Dialogs
{
	public partial class SparseCheckoutWindow : CustomWindow
	{
		private readonly string _path;
		private readonly HashSet<string> _chosen = new(StringComparer.Ordinal);
		private readonly CancellationTokenSource _lifetime = new();
		private int _searchVersion;
		private SparseCheckout.Snapshot _snapshot;
		private SparseCheckout.Preview _preview;
		private bool _busy, _writing;
		internal bool Modified { get; private set; }

		internal SparseCheckoutWindow(string path)
		{
			InitializeComponent();
			_path = Root.Text = path;
			ToolTip.SetTip(Root, path);
			Heading.Text = Title = Current("Sparse checkout");
			Help.Text = Current("Choose folders to keep. Root files and files in parent folders stay visible. Each list shows up to 100 examples.");
			Search.Placeholder = Current("Search");
			Reload.Content = Current("Refresh");
			Reset.Content = Current("Clear");
			Restore.Content = Current("Restore full checkout");
			Apply.Content = Current("Apply");
			Done.Content = Current("Close");
			Review.Content = Current("Preview checkout");
			Folders.ItemTemplate = new FuncDataTemplate<string>((folder, _) =>
			{
				if (folder == null) return new TextBlock();
				var box = new CheckBox { IsChecked = _chosen.Contains(folder), Content = new TextBlock { Text = folder, Margin = new Avalonia.Thickness(6, 0, 0, 0) }, Tag = folder, HorizontalAlignment = HorizontalAlignment.Stretch };
				box.IsCheckedChanged += (_, _) =>
				{
					if (box.IsChecked == true) _chosen.Add(folder);
					else _chosen.Remove(folder);
					InvalidatePreview();
					if (SelectedOnly.IsChecked == true) RestartSearch();
				};
				return box;
			});
			Search.TextChanged += (_, _) => RestartSearch();
			SelectedOnly.IsCheckedChanged += (_, _) => Filter();
			Reset.Click += (_, _) =>
			{
				_chosen.Clear();
				SelectedOnly.IsChecked = false;
				Search.Text = "";
				InvalidatePreview();
				Filter();
			};
			Reload.Click += async (_, _) => await RefreshAsync();
			Review.Click += async (_, _) => await PreviewAsync();
			Apply.Click += async (_, _) => await SubmitAsync(false);
			Restore.Click += async (_, _) => await SubmitAsync(true);
			Done.Click += (_, _) => Close();
			Closing += (_, e) => { if (_writing) e.Cancel = true; };
			Closed += (_, _) => { _searchVersion++; _lifetime.Cancel(); _lifetime.Dispose(); };
			Opened += async (_, _) => await RefreshAsync();
			InvalidatePreview();
		}

		private async void RestartSearch()
		{
			int version = ++_searchVersion;
			await Task.Delay(150);
			if (version == _searchVersion) Filter();
		}

		private async void Filter()
		{
			int version = ++_searchVersion;
			var folders = _snapshot?.Directories;
			string query = Search.Text?.Trim() ?? "";
			Folders.ItemsSource = null;
			if (folders == null) return;
			if (SelectedOnly.IsChecked == true) folders = _chosen.Order(StringComparer.Ordinal).ToArray();
			if (query.Length != 0)
				folders = await Task.Run(() => folders.Where(x => x.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray());
			if (version == _searchVersion) Folders.ItemsSource = folders;
		}

		private void SetBusy(bool busy)
		{
			_busy = busy;
			Picker.IsEnabled = !busy && _snapshot != null;
			Reload.IsEnabled = !busy;
			Done.IsEnabled = !_writing;
			Review.IsEnabled = !busy && _chosen.Count > 0;
			Apply.IsEnabled = !busy && _preview != null && _snapshot?.Blocked == null;
			Restore.IsVisible = _snapshot?.Enabled == true;
			Restore.IsEnabled = !busy && _snapshot?.Blocked == null;
			SelectedOnly.Content = FormatCurrent("Selected folders ({0})", _chosen.Count);
		}

		private void InvalidatePreview()
		{
			ToolTip.SetTip(Notice, null);
			_preview = null;
			Kept.ItemsSource = HiddenFiles.ItemsSource = null;
			KeepHeading.Text = Current("Files to keep");
			HideHeading.Text = Current("Files to hide");
			Notice.Text = _snapshot?.Blocked != null ? Current(_snapshot.Blocked) : "";
			SetBusy(_busy);
		}

		private async Task RefreshAsync()
		{
			var token = _lifetime.Token;
			_snapshot = null;
			_chosen.Clear();
			InvalidatePreview();
			Filter();
			SetBusy(true);
			Notice.Text = Current("Loading...");
			try
			{
				var source = await Task.Run(() => SparseCheckout.ReadAsync(_path, token), token);
				if (token.IsCancellationRequested) return;
				_snapshot = source;
				_chosen.UnionWith(source.Current);
				Search.Text = "";
				SelectedOnly.IsChecked = false;
				Filter();
				InvalidatePreview();
				if (source.Blocked == null) Notice.Text = Current("Files") + " · " + source.Files.Length;
			}
			catch (Exception ex) { ShowError(ex, token); }
			finally { if (!token.IsCancellationRequested) SetBusy(false); }
		}

		private async Task PreviewAsync()
		{
			var token = _lifetime.Token;
			var selected = _chosen.ToArray();
			InvalidatePreview();
			SetBusy(true);
			Notice.Text = Current("Loading...");
			try
			{
				var preview = await Task.Run(() => SparseCheckout.PreviewAsync(_snapshot, selected, token), token);
				if (token.IsCancellationRequested) return;
				_preview = preview;
				Kept.ItemsSource = preview.Included;
				HiddenFiles.ItemsSource = preview.Excluded;
				KeepHeading.Text += "   ·   " + preview.Kept;
				HideHeading.Text += "   ·   " + (_snapshot.Files.Length - preview.Kept);
				Notice.Text = _snapshot.Blocked == null ? Current("Preview only. No files have changed.") : Current(_snapshot.Blocked);
			}
			catch (Exception ex) { ShowError(ex, token); }
			finally { if (!token.IsCancellationRequested) SetBusy(false); }
		}

		private void ShowError(Exception ex, CancellationToken token)
		{
			if (!token.IsCancellationRequested)
				Notice.Text = Current(ex is OperationCanceledException ? "Timed out" :
					ex is IOException { Message: SparseCheckout.Unsupported } ? SparseCheckout.Unsupported : SparseCheckout.Failed);
		}

		private async Task SubmitAsync(bool restore)
		{
			var plan = restore ? null : _preview;
			if (_busy || _snapshot == null || (!restore && plan == null)) return;
			var rows = new List<KeyValuePair<string, string>> { new(Current("Worktree"), _path) };
			if (!restore)
			{
				rows.Add(new(KeepHeading.Text, string.Join("\n", plan.Selected.Take(100))));
				rows.Add(new(HideHeading.Text, string.Join("\n", plan.Excluded)));
			}
			string action = restore ? "Restore full checkout" : "Apply";
			string command = restore ? "git sparse-checkout disable" : "git sparse-checkout set --cone --stdin";
			if (new GitWorkflowWindow("Sparse checkout", Current("This changes files in the current worktree.") +
				Environment.NewLine + command, rows, action).ShowDialog() != true) return;
			var token = _lifetime.Token;
			_writing = true;
			SetBusy(true);
			Notice.Text = Current("Loading...");
			bool success = false;
			try
			{
				var outcome = await Task.Run(() => SparseCheckout.ApplyAsync(_snapshot, plan, token), token);
				success = outcome.Error == null;
				Modified |= success || outcome.Error == SparseCheckout.Failed;
				if (!success)
				{
					InvalidatePreview();
					Notice.Text = Current(outcome.Error) + (outcome.File == null ? "" : "  " + outcome.File);
					ToolTip.SetTip(Notice, Notice.Text);
				}
			}
			catch (Exception ex) { Modified = true; InvalidatePreview(); ShowError(ex, token); }
			finally { _writing = false; SetBusy(false); }
			if (success) Close();
		}
	}
}
