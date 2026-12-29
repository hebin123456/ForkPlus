using Avalonia.Controls;
using ForkPlus.Git;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class RepositorySettingsWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;

		private readonly RepositoryData _repositoryData;

		public RepositorySettingsWindow(GitModule gitModule, RepositoryData repositoryData)
		{
			_gitModule = gitModule;
			_repositoryData = repositoryData;
			base.ShowLogo = false;
			base.ShowHeader = false;
			InitializeComponent();
			base.ShowCancelButton = false;
			base.SubmitButtonTitle = PreferencesLocalization.Current("Close");
			RepositoryNameText.Text = gitModule.RepositoryName;
			RepositoryPathText.Text = gitModule.Path;
			ToolTip.SetTip(RepositoryNameText, gitModule.RepositoryName);
			ToolTip.SetTip(RepositoryPathText, gitModule.Path);
			Initialize();
		}

		public void Initialize()
		{
			GeneralUserControl.Initialize(_gitModule, _repositoryData);
			IssueTrackerUserControl.Initialize(this, _gitModule);
			CommitTemplateUserControl.Initialize(_gitModule);
			CustomCommandsUserControl.InitializeLocal(this, _gitModule, _repositoryData);
		}

		protected override void OnClosing(global::Avalonia.Controls.WindowClosingEventArgs e)
		{
			base.OnClosing(e);
			// Both the footer and the title-bar close button arrive here.
			if (e.Cancel) return;
			GeneralUserControl.Save();
			IssueTrackerUserControl.Save();
			CommitTemplateUserControl.Save();
			CustomCommandsUserControl.Save();
		}

	}
}
