using Avalonia.Controls;
using Avalonia.Interactivity;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class RepositoryHealthWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		public RepositoryHealthWindow(RepositoryUserControl repositoryUserControl)
		{
			_repositoryUserControl = repositoryUserControl;
			base.ShowLogo = false;
			base.ShowHeader = false;
			InitializeComponent();
			base.ShowCancelButton = false;
			base.SubmitButtonTitle = PreferencesLocalization.Current("Close");
			ResizeMode = ResizeMode.CanResizeWithGrip;
			RepositoryNameTextBlock.Text = repositoryUserControl.GitModule?.Path;
			base.Loaded += Refresh_Click;
			base.Closed += (_, _) => RepositoryHealthUserControl.StopAnalysis();
		}

		private void Refresh_Click(object sender, RoutedEventArgs e)
		{
			RefreshButton.IsEnabled = false;
			RepositoryHealthUserControl.ShowHealth(_repositoryUserControl, () => RefreshButton.IsEnabled = true);
		}
	}
}
