using Avalonia.Input;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;

namespace ForkPlus.UI.Commands
{
	public class OpenRepositoryCommand : IUICommand, IForkPlusCommand
	{
		public static CommandDescriptor[] PublicCommands = new CommandDescriptor[1]
		{
			new CommandDescriptor("Open Repository...", new Argument[0], delegate
			{
				MainWindow.Commands.OpenRepository.Execute();
			})
		};

		public string Title => "Open Repository...";

		public KeyGesture Shortcut { get; } = new KeyGesture(Key.O, global::Avalonia.Input.KeyModifiers.Control);


		public KeyGesture SecondaryShortcut => null;

		public void Execute()
		{
			string initialDirectory = ForkPlus.RepositoryManager.Instance.DefaultSourceDir();
			if (OpenDialog.SelectDirectory(MainWindow.Instance, Title, initialDirectory, out var directoryPath))
				OpenDirectory(MainWindow.Instance.TabManager, directoryPath);
		}

		// Prompt only for an explicit user action, never on background/session restore.
		internal static void OpenDirectory(TabManager tabs, string path)
		{
			if (tabs == null || !System.IO.Directory.Exists(path) || tabs.TryOpenRepository(path, out var error)) return;
			if (error is not GitCommandError.NotFound)
			{
				new ErrorWindow(null, error).ShowDialog();
				return;
			}

			var dialog = new OpenRepositoryAlertWindow(path);
			if (!dialog.ShowDialog().GetValueOrDefault()) return;
			if (dialog.InitializeHere)
			{
				var result = new InitRepositoryGitCommand().Execute(path);
				if (!result.Succeeded) new ErrorWindow(null, result.Error).ShowDialog();
				else tabs.OpenRepository(path);
				return;
			}
			if (dialog.SelectedPaths.Length > 0) tabs.OpenRepositories(dialog.SelectedPaths);
		}
	}
}
