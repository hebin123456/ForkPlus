using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.WpfCompat;

namespace ForkPlus.UI.Dialogs
{
	public partial class PatchProgressWindow : ForkPlusDialogWindow
	{
		public PatchProgressWindow()
		{
			ShowFooter = false;
			InitializeComponent();
			DialogTitle = PreferencesLocalization.Current("Save as Patch…");
			ProgressText.Text = PreferencesLocalization.Current("Generating...");
		}

		public void UpdateProgress(int index, int total)
		{
			Progress.IsIndeterminate = total <= 0;
			FileCount.IsVisible = total > 0;
			if (total <= 0) return;
			Progress.Maximum = total;
			Progress.Value = Math.Clamp(index, 0, total);
			FileCount.Text = $"{Progress.Value} / {total}";
		}

		public void SetFilePath(string filePath) => FilePathTextBlock.Text = filePath;

		// Both working-copy and stash exports report success only after the file
		// has been written. Close the progress modal before opening an error.
		internal static async Task RunAsync(RepositoryUserControl repository, string filePath,
			Func<Action<int, int>, GitCommandResult> export)
		{
			var owner = TopLevel.GetTopLevel(repository) as Window ?? MainWindow.Instance;
			var progress = new PatchProgressWindow();
			progress.SetFilePath(filePath);
			var dialogTask = progress.ShowDialog(owner);
			GitCommandResult result;
			try
			{
				result = await Task.Run(() => export((index, total) =>
					Dispatcher.UIThread.Post(() =>
					{
						if (progress.IsVisible) progress.UpdateProgress(index, total);
					})));
			}
			catch (Exception ex)
			{
				Log.Error("Failed to save patch to '" + filePath + "'", ex);
				result = GitCommandResult.Failure(ex);
			}
			finally
			{
				if (progress.IsVisible) progress.Close();
				await dialogTask;
			}

			if (result.Succeeded)
			{
				ForkPlusSettings.Default.RecentPatchDirectory = Path.GetDirectoryName(filePath);
				return;
			}

			ShowExportError(owner, repository, filePath, result.Error);
		}

		internal static void ShowExportError(Window owner, RepositoryUserControl repository, string filePath, GitCommandError failure)
		{
			var error = failure is GitCommandError.UnknownException writeError
				? new ErrorWindow(PreferencesLocalization.FormatCurrent("Could not save the patch to {0}.", filePath)
					+ Environment.NewLine + writeError.Exception.Message)
				: new ErrorWindow(repository, failure);
			error.SetOwnerCompat(owner);
			error.ShowDialog();
		}
	}
}
