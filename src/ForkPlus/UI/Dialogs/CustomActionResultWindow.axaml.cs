using Avalonia.Interactivity;
using ForkPlus.Services;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class CustomActionResultWindow : ForkPlusDialogWindow
	{
		public CustomActionResultWindow(string customActionName, string output)
		{
			InitializeComponent();
			DialogTitle = PreferencesLocalization.Current("Command Output");
			DialogDescription = string.IsNullOrEmpty(customActionName) ? null
				: PreferencesLocalization.FormatCurrent("{0} completed", customActionName);
			bool hasOutput = !string.IsNullOrWhiteSpace(output);
			OutputTextBox.Text = hasOutput ? output : PreferencesLocalization.Current("No command output");
			OutputTextBox.CaretIndex = 0;
			CopyOutputButton.Content = PreferencesLocalization.Current("Copy");
			CopyOutputButton.IsEnabled = hasOutput;
			CancelButtonTitle = PreferencesLocalization.Current("Close");
			ShowSubmitButton = false;
			if (!hasOutput || output.Length < 125)
			{
				Width = 530;
				Height = 245;
			}
		}

		private void CopyOutput_Click(object sender, RoutedEventArgs e)
		{
			ServiceLocator.Clipboard.SetText(OutputTextBox.Text);
			CopyOutputButton.Content = PreferencesLocalization.Current("Copied");
		}
	}
}
