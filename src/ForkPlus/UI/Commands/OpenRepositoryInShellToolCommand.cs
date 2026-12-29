using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;

namespace ForkPlus.UI.Commands
{
	public class OpenRepositoryInShellToolCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Open In " + ForkPlusSettings.Default.ShellTool.DisplayName;

		public KeyGesture Shortcut { get; } = new KeyGesture(Key.T, global::Avalonia.Input.KeyModifiers.Alt | global::Avalonia.Input.KeyModifiers.Control);


		public KeyGesture SecondaryShortcut => null;

		public static CommandDescriptor[] PublicCommands => new CommandDescriptor[1]
		{
			new CommandDescriptor("Open In " + ForkPlusSettings.Default.ShellTool.DisplayName, new Argument[0], delegate(object[] arguments, RepositoryUserControl repositoryUserControl)
			{
				GitModule gitModule = repositoryUserControl.GitModule;
				if (gitModule != null)
				{
					MainWindow.Commands.OpenRepositoryInShellTool.Execute(gitModule);
				}
			})
		};

		public void Execute(GitModule gitModule)
		{
			Execute(gitModule.Path);
		}

		public void Execute(string path)
		{
			ExternalToolLauncher.OpenTerminal(ForkPlusSettings.Default.ShellTool, path);
		}
	}
}
