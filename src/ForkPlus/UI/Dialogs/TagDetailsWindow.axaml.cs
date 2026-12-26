using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using ForkPlus.Settings;

namespace ForkPlus.UI.Dialogs
{
	public partial class TagDetailsWindow : ForkPlusDialogWindow
	{

		public TagDetailsWindow(GitModule gitModule, Tag tag)
		{
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Tag Details");
			base.DialogDescription = "";
			base.ShowSubmitButton = false;
			base.CancelButtonTitle = PreferencesLocalization.Current("Close");
			GitPointView.Value = tag;
			var result = new GetTagMessageGitCommand().Execute(gitModule, tag.Name);
			var details = result.Succeeded ? result.Result : default;
			TaggerAvatarImage.UserIdentity = details.Tagger;
			TaggerTextBlock.Text = details.Tagger?.Name ?? "";
			TaggerEmailTextBlock.Text = details.Tagger?.Email ?? "";
			TaggerDateTextBlock.Text = details.TaggerDate == default ? "" : details.TaggerDate.ToString(Consts.FullDateTimeFormat);
			TagDetailsTextBox.Text = result.Succeeded ? details.Message : result.Error.FriendlyDescription;
		}
	}
}
