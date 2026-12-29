using System;
using System.IO;
using Avalonia;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus.UI.Commands.RepositoryManager
{
	public class OpenRepositoryCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Open";

		public KeyGesture Shortcut { get; } = new KeyGesture(Key.Return);


		public KeyGesture SecondaryShortcut => null;

		public void Execute(ForkPlus.RepositoryManager.Repository? repository)
		{
			if (!repository.HasValue)
			{
				return;
			}
			TabManager tabManager = Application.Current.TabManager();
			if (tabManager == null)
			{
				return;
			}
			try
			{
				if (!Directory.Exists(repository.Value.Path))
				{
					DeleteRepository(repository.Value);
					Application.Current.TabManager()?.ActiveRepositoryManager?.Refresh();
					return;
				}
			}
			catch (Exception ex)
			{
				Log.Error("Failed to remove invalid repo entry", ex);
			}
			global::ForkPlus.UI.Commands.OpenRepositoryCommand.OpenDirectory(tabManager, repository.Value.Path);
		}

		public void Execute([Null] ForkPlusSettings.RepositoryManagerSettings.Repository repository)
		{
			if (repository == null)
			{
				return;
			}
			TabManager tabManager = Application.Current.TabManager();
			if (tabManager == null)
			{
				return;
			}
			try
			{
				if (!Directory.Exists(repository.Path))
				{
					DeleteRepository(repository);
					Application.Current.TabManager()?.ActiveRepositoryManager?.Refresh();
					return;
				}
			}
			catch (Exception ex)
			{
				Log.Error("Failed to remove invalid repo entry", ex);
			}
			global::ForkPlus.UI.Commands.OpenRepositoryCommand.OpenDirectory(tabManager, repository.Path);
		}

		private void DeleteRepository(ForkPlusSettings.RepositoryManagerSettings.Repository repositoryToDelete)
		{
			if (new MessageBoxWindow("Repository Not Found", PreferencesLocalization.FormatCurrent("It looks like '{0}' was deleted or moved. Do you want to remove the reference from ForkPlus?", repositoryToDelete.Name), "Remove").ShowDialog().GetValueOrDefault())
			{
				ForkPlus.RepositoryManager.Instance.DeleteRepositories(new[] { repositoryToDelete.Path });
				ForkPlus.RepositoryManager.Instance.Save();
			}
		}

		private void DeleteRepository(ForkPlus.RepositoryManager.Repository repositoryToDelete)
		{
			if (new MessageBoxWindow("Repository Not Found", PreferencesLocalization.FormatCurrent("It looks like '{0}' was deleted or moved. Do you want to remove the reference from ForkPlus?", repositoryToDelete.Name()), "Remove").ShowDialog().GetValueOrDefault())
			{
				ForkPlus.RepositoryManager.Instance.DeleteRepositories(new[] { repositoryToDelete.Path });
				ForkPlus.RepositoryManager.Instance.Save();
			}
		}
	}
}
