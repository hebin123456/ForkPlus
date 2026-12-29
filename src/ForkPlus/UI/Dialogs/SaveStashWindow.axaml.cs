using System;
using System.ComponentModel;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class SaveStashWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repositoryUserControl;

		private bool HasRepository => _gitModule != null && ReferenceEquals(_repositoryUserControl?.GitModule, _gitModule);

		protected override bool IsSubmitAllowed => HasRepository && base.IsSubmitAllowed;

		protected override string GetCommandPreview()
		{
			bool stageNewFiles = StageNewFilesCheckBox.IsChecked.GetValueOrDefault();
			string stashMessage = StashMessageTextBox.Text;
			System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string> { "git", "stash", "push" };
			if (!string.IsNullOrWhiteSpace(stashMessage))
			{
				parts.Add("-m");
				parts.Add("\"" + stashMessage + "\"");
			}
			if (stageNewFiles)
			{
				parts.Add("--include-untracked");
			}
			return string.Join(" ", parts);
		}

		public SaveStashWindow(GitModule gitModule)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule)
		{
		}

		public SaveStashWindow(RepositoryUserControl repositoryUserControl, GitModule gitModule)
		{
			_repositoryUserControl = repositoryUserControl;
			_gitModule = gitModule;
			InitializeComponent();
			base.DialogTitle = Translate("Save stash");
			base.DialogDescription = Translate("Save your local changes to a new stash");
			base.SubmitButtonTitle = Translate("Save Stash");
			StashMessageTextBox.Placeholder = Translate("Stash message (optional)");
			StageNewFilesCheckBox.IsChecked = ForkPlusSettings.Default.SaveStash_StageNewFiles;
			AiGenerateStashNameButton.RefreshVisibility();
			global::Avalonia.Controls.ToolTip.SetTip(AiGenerateStashNameButton,Translate("Use AI to generate a stash message"));
		}

		private void AiGenerateStashNameButton_Click(object sender, RoutedEventArgs e)
		{
			AiStashMessageHelper.Generate(this, _gitModule, AiGenerateStashNameButton, StashMessageTextBox);
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			bool stageNewFiles = StageNewFilesCheckBox.IsChecked.GetValueOrDefault();
			string stashMessage = (string.IsNullOrWhiteSpace(StashMessageTextBox.Text) ? null : StashMessageTextBox.Text);
			ForkPlusSettings.Default.SaveStash_StageNewFiles = stageNewFiles;
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, "Stashing...");
			_repositoryUserControl.AddUndoable(Translate("Stash local changes"), delegate(JobMonitor monitor)
		{
			GitCommandResult<bool> result = new SaveStashGitCommand().Execute(_gitModule, stashMessage, stageNewFiles, monitor);
			GitCommandResult finalResult = result.Succeeded ? GitCommandResult.Success() : GitCommandResult.Failure(result.Error);
			base.Dispatcher.Post(delegate
			{
				Close(finalResult);
			});
			return finalResult;
		}, JobFlags.SaveToLog);
	}

		private void StashMessageTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			RefreshCommandPreview();
		}

		private void CheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshCommandPreview();
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
