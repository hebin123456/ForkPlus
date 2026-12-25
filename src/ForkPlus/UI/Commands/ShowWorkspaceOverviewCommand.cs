using Avalonia.Input;
using ForkPlus.UI.UserControls;

namespace ForkPlus.UI.Commands
{
	public class ShowWorkspaceOverviewCommand : IUICommand, IForkPlusCommand
	{
		public static readonly CommandDescriptor[] PublicCommands =
		{
			new CommandDescriptor("Workspace Overview...", new Argument[0],
				delegate(object[] args, RepositoryUserControl repository) { MainWindow.Commands.ShowWorkspaceOverview.Execute(); })
		};

		public string Title => "Workspace Overview...";
		public KeyGesture Shortcut => null;
		public KeyGesture SecondaryShortcut => null;

		public void Execute(bool worktrees = false)
		{
			MainWindow.Instance.TabManager.ShowWorkspaceOverview(worktrees);
		}
	}
}
