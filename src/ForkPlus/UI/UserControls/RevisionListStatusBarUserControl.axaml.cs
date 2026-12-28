using System;
using ForkPlus.UI.WpfCompat;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;

namespace ForkPlus.UI.UserControls
{
	public partial class RevisionListStatusBarUserControl : UserControl
	{

		public RepositoryUserControl RepositoryUserControl { get; set; }

		public RevisionListStatusBarUserControl()
		{
			InitializeComponent();
			WeakEventManager<NotificationCenter, RepositoryDataUpdatedEventArgs>.AddHandler(NotificationCenter.Current, "RepositoryDataUpdated", RepositoryDataUpdated);
		}

		private void RepositoryDataUpdated(object sender, RepositoryDataUpdatedEventArgs args)
		{
			if (args.RepositoryUserControl != RepositoryUserControl)
			{
				return;
			}
			Refresh();
		}

		internal void Refresh()
		{
			RepositoryData repositoryData = RepositoryUserControl?.RepositoryData;
			if (repositoryData != null)
			{
				if (repositoryData.Reflog)
				{
					HeaderTextBlock.Text = Translate("Reflog mode enabled");
					StatusBarButton.Content = Translate("Exit");
					ReferencesTextBlock.Text = "";
					this.Show();
				}
				else if (repositoryData.References.FilterReferences.Length != 0)
				{
					HeaderTextBlock.Text = Translate("Filtered by:");
					ReferencesTextBlock.Text = string.Join(", ", repositoryData.References.FilterReferences.Select(ToFriendlyName));
					StatusBarButton.Content = Translate("Clear filter");
					this.Show();
				}
				else
				{
					this.Collapse();
				}
			}
		}

		private string ToFriendlyName(string fullReference)
		{
			fullReference = fullReference.Replace("refs/heads/", "");
			fullReference = fullReference.Replace("refs/remotes/", "");
			fullReference = fullReference.Replace("refs/tags/", "");
			if (fullReference.EndsWith("/"))
			{
				return "'" + fullReference + "*'";
			}
			return "'" + fullReference + "'";
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		private void StatusBarButton_Click(object sender, RoutedEventArgs e)
		{
			RepositoryUserControl repositoryUserControl = RepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			RepositoryData repositoryData = repositoryUserControl.RepositoryData;
			if (repositoryData != null)
			{
				if (repositoryData.Reflog)
				{
					RepositoryUserControl.Commands.ToggleShowReflogInRevisionList.Execute();
				}
				else
				{
					RepositoryUserControl.Commands.UpdateReferenceFilter.ClearFilter(repositoryUserControl);
				}
			}
		}

	}
}
