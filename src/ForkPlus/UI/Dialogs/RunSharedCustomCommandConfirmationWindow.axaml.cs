using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class RunSharedCustomCommandConfirmationWindow : ForkPlusDialogWindow
	{

		public bool TrustThisRepository => TrustThisRepositoryCheckBox.IsChecked.GetValueOrDefault();

		public RunSharedCustomCommandConfirmationWindow(string repositoryName)
		{
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.FormatCurrent("The custom command has come from the '{0}' repository", repositoryName);
			base.DialogDescription = PreferencesLocalization.Current("You should only run custom commands from trustworthy repositories. Do you really want to run it?");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Run");
			base.CancelButtonTitle = PreferencesLocalization.Current("Cancel");
			base.ShowCancelButton = true;
			base.ShowWarningIcon = true;
			TrustThisRepositoryCheckBox.Content = PreferencesLocalization.FormatCurrent("Trust custom commands in '{0}'", repositoryName);
		}

	}
}
