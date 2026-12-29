using System.IO;
using System.Linq;
using Avalonia.Input;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Commands.RepositoryManager
{
	public class RemoveRepositoryCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Remove...";

		public KeyGesture Shortcut { get; } = new KeyGesture(Key.Delete);


		public KeyGesture SecondaryShortcut => null;

		public void Execute(RepositoryManagerUserControl repositoryManager, RepositoryManagerTreeViewItem[] items)
		{
			if (items.Length == 0 || items.Any(item => item.Parent != items[0].Parent || item.GetType() != items[0].GetType()))
			{
				return;
			}
			if (items[0] is RepositoryManagerRepositoryItem)
			{
				string[] repositoriesToDelete = items.CompactMap((RepositoryManagerTreeViewItem x) => (x as RepositoryManagerRepositoryItem)?.Repository.Path);
				if (repositoriesToDelete.Length == 0 || !RepositoryPromptConfirmation(repositoriesToDelete))
					return;
				ForkPlus.RepositoryManager.Instance.DeleteRepositories(repositoriesToDelete);
				ForkPlus.RepositoryManager.Instance.Save();
			}
			else
			{
				if (items[0] is not RepositoryManagerRepositoryFolderItem selected || repositoryManager.IsFiltering) return;
				string[] foldersToDelete = items.CompactMap((RepositoryManagerTreeViewItem x) => x as RepositoryManagerRepositoryFolderItem).Map((RepositoryManagerRepositoryFolderItem x) => RelativePath(x));
				string source = selected.Ancestors().OfType<RepositoryManagerSourceDirectoryItem>().FirstOrDefault()?.SourceDir;
				source ??= ForkPlus.RepositoryManager.Instance.SourceDirs.SingleItem();
				if (source == null || !DirectoryPromptConfirmation(foldersToDelete.Map(path => Path.Combine(source, path)))) return;
				ForkPlus.RepositoryManager.Instance.DeleteFolders(foldersToDelete, source);
				ForkPlus.RepositoryManager.Instance.Save();
			}
			repositoryManager.Refresh();
			repositoryManager.SelectFirstRepository();
		}

		private bool RepositoryPromptConfirmation(string[] paths)
		{
			int count = paths.Length;
			string title = ((count == 1) ? Translate("Do you want to remove the selected repository from ForkPlus?") : string.Format(Translate("Do you want to remove {0} selected repositories from ForkPlus?"), count));
			string description = ((count == 1) ? Translate("The repository will remain on disk") : Translate("The repositories will remain on disk"));
			return new MessageBoxWindow(title, description, Translate("Remove"), Translate("Cancel"), showCancelButton: true, 560.0).WithTargets(paths).ShowDialog().GetValueOrDefault();
		}

		private bool DirectoryPromptConfirmation(string[] paths)
		{
			return new MessageBoxWindow(Translate("Do you want to remove the selected folders from ForkPlus?"), Translate("Included repositories will be removed from ForkPlus.") + " " + Translate("The repositories will remain on disk"), Translate("Remove"), Translate("Cancel"), showCancelButton: true, 560.0).WithTargets(paths).ShowDialog().GetValueOrDefault();
		}

		private static string RelativePath(RepositoryManagerRepositoryFolderItem item)
		{
			return Path.Combine(item.Ancestors().OfType<RepositoryManagerRepositoryFolderItem>()
				.Reverse().Select(f => f.Title).Append(item.Title).ToArray());
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
