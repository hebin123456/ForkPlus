using Avalonia.Input;
using ForkPlus.Git;

namespace ForkPlus.UI.Commands
{
	public class OpenRepositoryInDefaultShellToolCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Open Git Bash";

		public KeyGesture Shortcut => null;

		public KeyGesture SecondaryShortcut => null;

		public void Execute([Null] GitModule gitModule)
		{
			if (gitModule != null)
			{
				Execute(gitModule.Path);
			}
		}

		public void Execute(string path)
		{
			ExternalToolLauncher.OpenTerminal(new ShellTool.Default(), path);
		}
	}
}
