using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitFlowInitWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repository;

		protected override bool IsSubmitAllowed
		{
			get
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				var error = ValidationError();
				if (error != null)
				{
					SetStatus(ForkPlusDialogStatus.Warning, error);
					return false;
				}
				return true;
			}
		}

		private string ValidationError()
		{
			if (_gitModule == null || _repository?.GitModule != _gitModule)
				return "Repository changed. Reopen the dialog.";
			if (string.IsNullOrEmpty(MasterBranchTextBox.Text)) return "Production branch name can't be empty";
			if (string.IsNullOrEmpty(DevelopBranchTextBox.Text)) return "Development branch name can't be empty";
			if (MasterBranchTextBox.Text == DevelopBranchTextBox.Text)
				return "Use different production and development branches.";
			if (string.IsNullOrEmpty(FeaturePrefixTextBox.Text)) return "Feature branch prefix can't be empty";
			if (string.IsNullOrEmpty(ReleasePrefixTextBox.Text)) return "Release branch prefix can't be empty";
			if (string.IsNullOrEmpty(HotfixPrefixTextBox.Text)) return "Hotfix branch prefix can't be empty";

			return ReferenceNameValidator.Validate(MasterBranchTextBox.Text)
				?? ReferenceNameValidator.Validate(DevelopBranchTextBox.Text)
				?? ReferenceNameValidator.ValidateGitFlow(FeaturePrefixTextBox.Text)
				?? ReferenceNameValidator.ValidateGitFlow(ReleasePrefixTextBox.Text)
				?? ReferenceNameValidator.ValidateGitFlow(HotfixPrefixTextBox.Text)
				?? ReferenceNameValidator.ValidateGitFlow(VersionTagPrefixTextBox.Text);
		}

		public GitFlowInitWindow(GitModule gitModule)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule) { }

		internal GitFlowInitWindow(RepositoryUserControl repository, GitModule gitModule)
		{
			_repository = repository;
			_gitModule = gitModule;
			InitializeComponent();
			base.DialogTitle = Translate("Initialize Git Flow");
			base.DialogDescription = Translate("Start using Git Flow by initializing it inside an existing git repository");
			base.SubmitButtonTitle = Translate("Initialize Git Flow");
			MasterBranchTextBox.Text = MainBranch() ?? "master";
			DevelopBranchTextBox.Text = "develop";
			FeaturePrefixTextBox.Text = "feature/";
			ReleasePrefixTextBox.Text = "release/";
			HotfixPrefixTextBox.Text = "hotfix/";
			RefreshCommandPreview();
		}

		protected override string GetCommandPreview()
		{
			if (ValidationError() != null)
			{
				return null;
			}
			return "git flow init -d";
		}

		protected override void OnSubmit()
		{
			if (_repository?.GitModule != _gitModule || _gitModule == null)
			{
				SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
				return;
			}
			if (!IsSubmitAllowed)
			{
				return;
			}
			GitFlowSettings gitFlowSettings = new GitFlowSettings(MasterBranchTextBox.Text, DevelopBranchTextBox.Text, FeaturePrefixTextBox.Text, ReleasePrefixTextBox.Text, HotfixPrefixTextBox.Text, VersionTagPrefixTextBox.Text);
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, Translate("Initializing Git Flow..."));
			_repository.JobQueue.Add(Translate("Initialize Git Flow"), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new InitGitFlowGitCommand().Execute(_gitModule, gitFlowSettings, monitor);
				base.Dispatcher.Post(delegate
				{
					Close(result);
				});
			}, JobFlags.SaveToLog);
		}

		private void MasterBranchTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void DevelopBranchTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void FeatureName_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void FeaturePrefixTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void ReleasePrefixTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void HotfixPrefixTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void VersionTagPrefixTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		[Null]
		private string MainBranch()
		{
			return _repository?.RepositoryData?.References?.LocalBranches?.FirstItem(x => x.Name == "main")?.Name;
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
