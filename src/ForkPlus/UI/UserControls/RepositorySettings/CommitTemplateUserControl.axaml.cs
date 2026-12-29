using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.UserControls.RepositorySettings
{
	public partial class CommitTemplateUserControl : UserControl
	{
		private GitModule _gitModule;

		private string _loadedTemplate;

		private string _localTemplatePath;

		private bool _updateInProgress;

		public CommitTemplateUserControl()
		{
			InitializeComponent();
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
		}

		public void Initialize(GitModule gitModule)
		{
			_gitModule = gitModule;
			Refresh();
		}

		public void Save()
		{
			// TextChanged can arrive after Refresh, or after a fast click on Close.
			// Compare the editor with the loaded value at the point of saving.
			string text = CommitTemplateTextBox.Text ?? string.Empty;
			if (UseGlobalCommitTemplateCheckBox.IsChecked == true || text == _loadedTemplate)
				return;

			var result = new SetLocalCommitTemplateGitCommand().Execute(_gitModule, _localTemplatePath, Normalize(text));
			if (result.Succeeded)
				_loadedTemplate = text;
		}

		private static string Normalize(string text) => (text ?? string.Empty).Replace("\r\n", "\n");

		private void UseGlobalCommitTemplateCheckbox_Changed(object sender, RoutedEventArgs e)
		{
			if (_updateInProgress || _gitModule == null) return;
			if (UseGlobalCommitTemplateCheckBox.IsChecked == true)
			{
				new UnsetLocalCommitTemplateGitCommand().Execute(_gitModule);
			}
			else
			{
				// The path currently shown belongs to the global template. Copy just
				// its contents into this repository's own file and configure --local.
				new SetLocalCommitTemplateGitCommand().Execute(_gitModule, null, Normalize(CommitTemplateTextBox.Text));
			}
			Refresh();
		}

		private void AddSignedOffMessageCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (!_updateInProgress)
			{
				_gitModule.Settings.SignOff = AddSignedOffMessageCheckBox.IsChecked.GetValueOrDefault();
				_gitModule.Settings.Save();
			}
		}

		private readonly CommitMessageRule _commitRule = new();

		private void SkipCommitMessageCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (!_updateInProgress)
			{
				bool skip = SkipCommitMessageCheckBox.IsChecked.GetValueOrDefault();
				_gitModule.Settings.SkipCommitMessage = skip;
				_gitModule.Settings.Save();
				CommitMessageRegexTextBox.IsEnabled = !skip;
				NotificationCenter.Current.RaiseCommitMessageRuleChanged(this, _gitModule);
				CommitPreferencesUserControl.UpdateRegexHint(_commitRule, CommitMessageRegexTextBox, CommitRegexHint);
			}
		}

		private void CommitMessageRegexTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!_updateInProgress && _gitModule != null)
			{
				string pattern = CommitMessageRegexTextBox.Text ?? "";
				if (pattern == (_gitModule.Settings.CommitMessageRegex ?? "")) return;
				_gitModule.Settings.CommitMessageRegex = pattern;
				NotificationCenter.Current.RaiseCommitMessageRuleChanged(this, _gitModule);
				CommitPreferencesUserControl.UpdateRegexHint(_commitRule, CommitMessageRegexTextBox, CommitRegexHint);
				_gitModule.Settings.Save();
			}
		}

		private void Refresh()
		{
			_updateInProgress = true;
			AddSignedOffMessageCheckBox.IsChecked = _gitModule.Settings.SignOff;
			bool skip = _gitModule.Settings.SkipCommitMessage;
			SkipCommitMessageCheckBox.IsChecked = skip;
			CommitMessageRegexTextBox.Text = _gitModule.Settings.CommitMessageRegex ?? "";
			CommitMessageRegexTextBox.IsEnabled = !skip;
			CommitPreferencesUserControl.UpdateRegexHint(_commitRule, CommitMessageRegexTextBox, CommitRegexHint);
			var reader = new GetCommitTemplateGitCommand();
			var local = reader.Execute(_gitModule, GitConfigLocation.Local);
			var template = local.Succeeded ? local : reader.Execute(_gitModule, GitConfigLocation.Global);
			_localTemplatePath = local.Succeeded ? local.Result.Path : null;
			UseGlobalCommitTemplateCheckBox.IsChecked = !local.Succeeded;
			CommitTemplateTextBox.IsEnabled = local.Succeeded;
			CommitTemplateTextBox.IsVisible = template.Succeeded;
			EmptyTemplateHint.IsVisible = !template.Succeeded;
			CommitTemplatePathTextBlock.Text = template.Succeeded ? PathHelper.NormalizeUnix(template.Result.Path) : string.Empty;
			CommitTemplatePathTextBlock.IsVisible = template.Succeeded;
			CommitTemplateTextBox.Text = template.Succeeded ? template.Result.StringValue : string.Empty;
			_loadedTemplate = CommitTemplateTextBox.Text ?? string.Empty;
			_updateInProgress = false;
		}
	}
}
