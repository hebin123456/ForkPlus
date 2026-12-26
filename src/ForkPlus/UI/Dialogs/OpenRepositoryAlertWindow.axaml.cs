using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using ForkPlus.UI.Commands;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class OpenRepositoryAlertWindow : ForkPlusDialogWindow
	{
		private readonly string _directory;
		private CancellationTokenSource _scan;
		private bool _showingResults;
		internal bool InitializeHere { get; private set; }
		internal string[] SelectedPaths { get; private set; } = Array.Empty<string>();
		private static string T(string key) => PreferencesLocalization.Current(key);

		public OpenRepositoryAlertWindow(string repositoryDirectory)
		{
			InitializeComponent();
			_directory = repositoryDirectory;
			ShowLogo = false;
			DialogTitle = T("Scan for repositories?");
			DialogDescription = T("This folder is not a repository. Scan its subfolders for Git and Git MM repositories?");
			FolderPath.Text = repositoryDirectory;
			ToolTip.SetTip(FolderPath, repositoryDirectory);
			Notice.Text = T("Git MM workspaces are listed once, without their child repositories.");
			SubmitButtonTitle = T("Scan folder");
			FirstButton.Content = T("Initialize git repository here");
			FirstButton.Click += (_, _) =>
			{
				if (_scan != null || _showingResults) return;
				InitializeHere = true;
				CloseWithOk();
			};
			Closed += (_, _) => _scan?.Cancel();
			ToggleAll.Click += (_, _) =>
			{
				if (Results.SelectedItems.Count == Results.ItemCount) Results.UnselectAll();
				else Results.SelectAll();
			};
			Results.SelectionChanged += (_, _) => UpdateSelection();
		}

		private void UpdateSelection()
		{
			int count = Results.SelectedItems.Count;
			ToggleAll.Content = T(count == Results.ItemCount ? "Clear selection" : "Select All");
			SelectedCount.Text = PreferencesLocalization.FormatCurrent("Selected {0} of {1}", count, Results.ItemCount);
			UpdateSubmitButton();
		}

		protected override bool IsSubmitAllowed => _scan == null && (!_showingResults || Results.SelectedItems.Count > 0);

		protected override async void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			if (_showingResults)
			{
				SelectedPaths = Results.SelectedItems.Cast<string>().ToArray();
				CloseWithOk();
				return;
			}

			using var scan = _scan = new CancellationTokenSource();
			FirstButton.IsVisible = false;
			Notice.Text = T("Scanning repositories...");
			UpdateSubmitButton();
			try
			{
				var (found, skipped) = await Task.Run(() => RescanUserRepositoriesCommand.ScanFolder(_directory, scan.Token), scan.Token);
				if (scan.IsCancellationRequested || !IsVisible) return;
				Notice.Text = found.Count == 0 ? T("No repositories found") : T("Git MM workspaces are listed once, without their child repositories.");
				if (skipped > 0) Notice.Text += "  " + PreferencesLocalization.FormatCurrent("Skipped {0} unreadable folders.", skipped);
				if (found.Count == 0) return;

				_showingResults = true;
				DialogTitle = T("Select repositories to open");
				DialogDescription = T("Select one or more repositories. Each opens in its own tab.");
				SubmitButtonTitle = T("Open");
				var kinds = found.ToDictionary(item => item.Path, item => item.Kind);
				Results.ItemTemplate = new FuncDataTemplate<string>((path, _) =>
				{
					if (path == null) return new TextBlock();
					var row = new StackPanel { Margin = new Thickness(4), Spacing = 2 };
					string name = Path.GetFileName(path);
					string relative = Path.GetRelativePath(_directory, path);
					row.Children.Add(new TextBlock { Text = name + "   ·   " + T(kinds[path]), FontWeight = FontWeight.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
					if (relative != name)
						row.Children.Add(new TextBlock { Text = relative, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
					ToolTip.SetTip(row, path);
					return row;
				});
				Results.ItemsSource = found.Select(item => item.Path).ToArray();
				Actions.IsVisible = Results.IsVisible = true;
				if (found.Count == 1) Results.SelectedIndex = 0;
				UpdateSelection();
			}
			catch (OperationCanceledException) when (scan.IsCancellationRequested) { }
			catch (Exception ex)
			{
				Log.Error("Repository scan failed", ex);
				if (IsVisible) Notice.Text = ex.Message;
			}
			finally
			{
				_scan = null;
				FirstButton.IsVisible = !_showingResults;
				UpdateSubmitButton();
			}
		}
	}
}
