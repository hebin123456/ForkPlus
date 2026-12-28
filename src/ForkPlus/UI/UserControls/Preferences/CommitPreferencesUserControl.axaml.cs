using System;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;

namespace ForkPlus.UI.UserControls.Preferences
{
	public partial class CommitPreferencesUserControl : UserControl
	{
		private bool _initialized;

		public CommitPreferencesUserControl()
		{
			InitializeComponent();
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
		}

		public void Initialize()
		{
			SystemComboBoxItem.Content = PreferencesLocalization.FormatCurrent("System ({0})", CultureInfo.InstalledUICulture.Name);
			switch (ForkPlusSettings.Default.CommitSpellCheckingMode)
			{
			case CommitSpellCheckingMode.Disable:
				CommintSpellCheckingComboBox.SelectedItem = DisableComboBoxItem;
				break;
			case CommitSpellCheckingMode.System:
				CommintSpellCheckingComboBox.SelectedItem = SystemComboBoxItem;
				break;
			case CommitSpellCheckingMode.English:
				CommintSpellCheckingComboBox.SelectedItem = EnglishComboBoxItem;
				break;
			}
			CommitSubjectLowLimitTextBox.Text = ForkPlusSettings.Default.CommitSubjectLowLimit.ToString();
			CommitSubjectHighLimitTextBox.Text = ForkPlusSettings.Default.CommitSubjectHighLimit.ToString();
			PageGuideLinePositionTextBox.Text = ForkPlusSettings.Default.PageGuideLinePosition.ToString();
			CommitMessageRegexTextBox.Text = ForkPlusSettings.Default.CommitMessageRegex;
			UpdateRegexHint(_commitRule, CommitMessageRegexTextBox, CommitRegexHint);
			// WS：全局默认签名开关。真实状态存 git config --global commit.gpgsign（而非 ForkPlusSettings），
			// 与单仓库开关（--local）同一存储，local 覆盖 global 的语义由 git 保证。
			_initialized = true;
			LoadSigningDefaultAsync();
		}

		private async void LoadSigningDefaultAsync()
		{
			SignByDefaultCheckBox.IsEnabled = false;
			try
			{
				var result = await Task.Run(() => new GetCommitSigningGitCommand().ExecuteGlobal());
				SignByDefaultCheckBox.IsChecked = result.Succeeded && result.Result;
				SignByDefaultCheckBox.IsEnabled = true;
			}
			catch (Exception ex)
			{
				Log.Error("Failed to load global Git signing setting", ex);
			}
		}

		private void PageGuideLinePositionTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (_initialized)
			{
				if (!int.TryParse(PageGuideLinePositionTextBox.Text, out var result))
				{
					result = 72;
				}
				ForkPlusSettings.Default.PageGuideLinePosition = result;
				NotificationCenter.Current.RaisePageGuideLinePositionChanged(this, result);
			}
		}

		private void CommintSpellCheckingComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (_initialized)
			{
				ComboBoxItem comboBoxItem = CommintSpellCheckingComboBox.SelectedItem as ComboBoxItem;
				if (comboBoxItem == DisableComboBoxItem)
				{
					ForkPlusSettings.Default.CommitSpellCheckingMode = CommitSpellCheckingMode.Disable;
					NotificationCenter.Current.RaiseCommitSpellCheckingModeChanged(this, CommitSpellCheckingMode.Disable);
				}
				else if (comboBoxItem == SystemComboBoxItem)
				{
					ForkPlusSettings.Default.CommitSpellCheckingMode = CommitSpellCheckingMode.System;
					NotificationCenter.Current.RaiseCommitSpellCheckingModeChanged(this, CommitSpellCheckingMode.System);
				}
				else if (comboBoxItem == EnglishComboBoxItem)
				{
					ForkPlusSettings.Default.CommitSpellCheckingMode = CommitSpellCheckingMode.English;
					NotificationCenter.Current.RaiseCommitSpellCheckingModeChanged(this, CommitSpellCheckingMode.English);
				}
			}
		}

		private void CommitSubjectLowLimitTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!int.TryParse(CommitSubjectLowLimitTextBox.Text, out var result))
			{
				result = 50;
			}
			ForkPlusSettings.Default.CommitSubjectLowLimit = result;
			NotificationCenter.Current.RaiseCommitSubjectLowLimitChanged(this, result);
		}

		private void CommitSubjectHighLimitTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!int.TryParse(CommitSubjectHighLimitTextBox.Text, out var result))
			{
				result = 70;
			}
			ForkPlusSettings.Default.CommitSubjectHighLimit = result;
			NotificationCenter.Current.RaiseCommitSubjectHighLimitChanged(this, result);
		}

		private readonly CommitMessageRule _commitRule = new();

		internal static void UpdateRegexHint(CommitMessageRule rule, TextBox input, TextBlock hint)
		{
			if (hint == null)
				return;

			hint.IsVisible = input.IsEnabled;
			hint.Text = PreferencesLocalization.Current("Go regexp · One LF separates title and body. Use (?s) to let . match newlines.");
			rule.Schedule(input.IsEnabled ? input.Text : null, null, error => hint.Text = error);
		}

		private void CommitMessageRegexTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (_initialized)
			{
				if (ForkPlusSettings.Default.CommitMessageRegex != (CommitMessageRegexTextBox.Text ?? ""))
				{
					ForkPlusSettings.Default.CommitMessageRegex = CommitMessageRegexTextBox.Text ?? "";
					NotificationCenter.Current.RaiseCommitMessageRuleChanged(this, null);
				}
				UpdateRegexHint(_commitRule, CommitMessageRegexTextBox, CommitRegexHint);
			}
		}

		private void SignByDefaultCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (_initialized && SignByDefaultCheckBox.IsEnabled)
			{
				new SetCommitSigningGitCommand().ExecuteGlobal(SignByDefaultCheckBox.IsChecked.GetValueOrDefault());
			}
		}

	}
}
