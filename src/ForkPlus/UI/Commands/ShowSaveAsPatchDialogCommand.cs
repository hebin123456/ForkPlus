using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;

namespace ForkPlus.UI.Commands
{
	public class ShowSaveAsPatchDialogCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Save as Patch…";

		public KeyGesture Shortcut => null;

		public KeyGesture SecondaryShortcut => null;

		public async void Execute(RepositoryUserControl repositoryUserControl, GitModule gitModule, ChangedFile[] changedFiles, bool amend)
		{
			HashSet<ChangedFile> source = new HashSet<ChangedFile>(changedFiles.Where((ChangedFile x) => !x.IsDirectory));
			if (source.Count == 0)
			{
				return;
			}
			string initialDirectory = ForkPlusSettings.Default.RecentPatchDirectory ?? global::ForkPlus.RepositoryManager.Instance.DefaultSourceDir();
			string defaultFileName = gitModule.RepositoryName + "-" + DateTime.Now.ToString("HH-mm-ss");
			if (OpenDialog.SelectPatchSaveLocation(MainWindow.Instance, "Save patch as...", initialDirectory, defaultFileName, out var filePath))
			{
				await SavePatchAsync(repositoryUserControl, gitModule, source.ToArray(), amend, filePath);
			}
		}

		internal static Task SavePatchAsync(RepositoryUserControl repositoryUserControl, GitModule gitModule,
			ChangedFile[] changedFiles, bool amend, string filePath)
		{
			return PatchProgressWindow.RunAsync(repositoryUserControl, filePath, progress =>
			{
				var patch = new CreatePatchGitCommand().Execute(gitModule, changedFiles, amend, progress);
				if (!patch.Succeeded) return GitCommandResult.Failure(patch.Error);
				File.WriteAllText(filePath, patch.Result);
				return GitCommandResult.Success();
			});
		}
	}
}
