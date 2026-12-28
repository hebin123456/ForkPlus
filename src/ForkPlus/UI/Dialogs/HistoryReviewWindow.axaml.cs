using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input.Platform;
using ForkPlus.Git.Commands;
using ForkPlus.UI.WpfCompat;
using static ForkPlus.UI.UserControls.Preferences.PreferencesLocalization;

namespace ForkPlus.UI.Dialogs
{
	public partial class HistoryReviewWindow : CustomWindow
	{
		private readonly CancellationTokenSource _lifetime = new();
		private readonly string _path, _from, _to;
		private string _output;

		internal HistoryReviewWindow(string path, string from, string to = null)
		{
			InitializeComponent();
			_path = path;
			_from = from;
			_to = to;
			Title = Heading.Text = Current(to == null ? "Merge resolution" : "Compare patches");
			Ranges.IsVisible = to != null;
			OldLabel.Text = Current("Old range");
			NewLabel.Text = Current("New range");
			Hint.Text = to == null ? from + Environment.NewLine + Current("Reconstructed with Git. The original merge strategy may differ.")
				: Current("Check both base..tip ranges. Git estimates matches.   = unchanged    ! modified    < old only    > new only");
			Compare.Content = Current("Compare");
			Compare.Click += async (_, _) => await LoadAsync(false);
			Done.Content = Current("Close");
			Done.Click += (_, _) => Close();
			CopyButton.Content = Current("Copy");
			CopyButton.Click += async (_, _) =>
			{
				if (_output == null || Clipboard == null) return;
				try { await Clipboard.SetTextAsync(_output); Status.Text = Current("Copied"); }
				catch (Exception) { Status.Text = Current("Copy failed"); }
			};
			Lines.ItemTemplate = new FuncDataTemplate<string>((line, _) =>
			{
				if (line == null) return new TextBlock();
				var text = new TextBlock { Text = line, FontFamily = FontConstants.MonospaceFontFamily, FontSize = 13,
					Padding = new Thickness(10, 2), MinHeight = 20 };
				// In range-diff a leading "-:" is a missing old index, not a deleted line.
				bool header = to != null && !line.StartsWith("    ", StringComparison.Ordinal);
				string content = to != null && !header ? line[4..] : line;
				string color = header
					? line.Contains(" > ") ? "Diff.Added" : line.Contains(" < ") ? "Diff.Removed" : null
					: content.StartsWith('+') ? "Diff.Added" : content.StartsWith('-') ? "Diff.Removed" : null;
				if (color != null)
				{
					text.SetResourceReference(TextBlock.BackgroundProperty, color);
					text.SetResourceReference(TextBlock.ForegroundProperty, color + ".Foreground");
				}
				else if (header || content.StartsWith("@@", StringComparison.Ordinal) || content.StartsWith("diff --git ", StringComparison.Ordinal))
					text.SetResourceReference(TextBlock.ForegroundProperty, "LinkTextBrush");
				return text;
			});
			foreach (var box in new[] { OldBase, OldTip, NewBase, NewTip })
				box.TextChanging += (_, _) => { if (Ranges.IsEnabled) Clear(); };
			Opened += async (_, _) => await LoadAsync(true);
			Closed += (_, _) => { _lifetime.Cancel(); _lifetime.Dispose(); };
		}

		private void Clear()
		{
			_output = null;
			CopyButton.IsEnabled = false;
			Lines.ItemsSource = null;
			Notice.Text = Status.Text = "";
		}

		private async Task LoadAsync(bool initial)
		{
			var token = _lifetime.Token;
			Clear();
			Ranges.IsEnabled = false;
			Notice.Text = Current("Loading...");
			try
			{
				string output, error = null;
				if (_to == null)
					output = await Task.Run(() => HistoryReview.Resolution(_path, _from, token), token);
				else
				{
					if (initial)
					{
						OldTip.Text = _from;
						NewTip.Text = _to;
						var common = await Task.Run(() => HistoryReview.CommonBase(_path, _from, _to, token), token);
						token.ThrowIfCancellationRequested();
						OldBase.Text = NewBase.Text = common ?? "";
					}
					var a = OldBase.Text;
					var b = OldTip.Text;
					var c = NewBase.Text;
					var d = NewTip.Text;
					(output, error) = await Task.Run(() => HistoryReview.Compare(_path, a, b, c, d, token), token);
				}
				token.ThrowIfCancellationRequested();
				Notice.Text = output == null ? Current(error ?? HistoryReview.Unavailable) :
					output.Length == 0 ? Current("No additional resolution changes") : "";
				if (string.IsNullOrEmpty(output)) return;
				if (output.Length > HistoryReview.Limit)
				{
					output = output[..HistoryReview.Limit];
					Status.Text = Current("Preview truncated");
				}
				_output = output;
				Lines.ItemsSource = output.ReplaceLineEndings("\n").Split('\n');
				Lines.ScrollIntoView(0);
				CopyButton.IsEnabled = true;
			}
			catch (Exception ex)
			{
				if (!token.IsCancellationRequested)
					Notice.Text = Current(ex is OperationCanceledException ? "Timed out" : HistoryReview.Unavailable);
			}
			finally { if (!token.IsCancellationRequested) Ranges.IsEnabled = true; }
		}
	}
}
