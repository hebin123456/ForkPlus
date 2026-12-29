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
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class SaveSnapshotWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;
		private readonly GitModule _module;

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && _module != null
			&& _module == _repositoryUserControl?.GitModule && _repositoryUserControl.RepositoryData?.References != null;

		public SaveSnapshotWindow(RepositoryUserControl repositoryUserControl)
		{
			InitializeComponent();
			base.DialogTitle = Translate("Save snapshot");
			base.DialogDescription = Translate("Save your local changes to a new stash, but keep them in the working directory");
			base.SubmitButtonTitle = Translate("Save Snapshot");
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl.GitModule;
			var branch = repositoryUserControl.RepositoryData?.References?.ActiveBranch;
			GitPointView.IsVisible = BranchLabel.IsVisible = branch != null;
			if (branch != null) GitPointView.Value = branch;
			StashMessageTextBox.Placeholder = Translate("Stash message (optional)");
			StageNewFilesCheckBox.IsChecked = ForkPlusSettings.Default.SaveStash_StageNewFiles;
			// InitializeComponent 期间 AddCommandPreview 已执行，但此时控件尚未赋值，
			// 导致首次 RefreshCommandPreview 返回 null 折叠了预览。此处补刷一次以显示默认命令。
			RefreshCommandPreview();
		}

		protected override string GetCommandPreview()
		{
			if (_module == null) return null;
			// This is a non-destructive snapshot. A normal stash push would also
			// remove changes from the working tree and therefore is not equivalent.
			string message = StashMessageTextBox.Text;
			string create = "git stash create " + (string.IsNullOrWhiteSpace(message) ? "<message>" : message.Quotify());
			string stage = StageNewFilesCheckBox.IsChecked == true ? "git add -- <new-files>\n" : "";
			return stage + create + "\ngit stash store <snapshot-id>";
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			var gitModule = _module;
			var repositoryReferences = _repositoryUserControl.RepositoryData.References;
			bool stageNewFiles = StageNewFilesCheckBox.IsChecked.GetValueOrDefault();
			string stashMessage = (string.IsNullOrWhiteSpace(StashMessageTextBox.Text) ? null : StashMessageTextBox.Text);
			string sourceString = repositoryReferences.ActiveBranch?.Name ?? repositoryReferences.HeadSha?.ToAbbreviatedString() ?? "";
			ForkPlusSettings.Default.SaveStash_StageNewFiles = stageNewFiles;
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, "Stashing...");
			_repositoryUserControl.JobQueue.Add(Translate("Stash snapshot"), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new SaveWorkingDirectoryAsStashGitCommand().Execute(gitModule, stashMessage, stageNewFiles, sourceString, monitor);
				base.Dispatcher.Post(delegate
				{
					Close(result);
				});
			}, JobFlags.SaveToLog);
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		private void StashMessageTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			RefreshCommandPreview();
		}

		private void StageNewFilesCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshCommandPreview();
		}

	}
}
