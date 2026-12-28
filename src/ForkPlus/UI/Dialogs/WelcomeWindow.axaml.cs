using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class WelcomeWindow : ForkPlusDialogWindow
	{
		private readonly Func<Task<GitCommandResult<UserIdentity>>> _readIdentity;
		private readonly Func<UserIdentity, GitCommandResult> _writeIdentity;
		private UserIdentity _original;
		private CancellationTokenSource _scan;
		private bool _edited;
		private bool _saving;

		private string UserName => UserNameTextBox?.Text?.Trim() ?? "";
		private string Email => EmailNameTextBox?.Text?.Trim() ?? "";
		private string SourceFolder => DefaultCloneDirectoryTextBox?.Text?.Trim() ?? "";
		private bool IncompleteIdentity => (UserName.Length == 0) != (Email.Length == 0);
		private bool HasFolder => SourceFolder.Length > 0 &&
			!SourceFolder.Equals(@"C:\", StringComparison.OrdinalIgnoreCase);

		protected override bool IsSubmitAllowed => HasFolder && !IncompleteIdentity;

		public WelcomeWindow() : this(new GetGlobalUserIdentityGitCommand().ExecuteAsync, new SetGlobalUserIdentityGitCommand().Execute) { }

		internal WelcomeWindow(Func<Task<GitCommandResult<UserIdentity>>> readIdentity, Func<UserIdentity, GitCommandResult> writeIdentity)
		{
			_readIdentity = readIdentity;
			_writeIdentity = writeIdentity;
			ShowHeader = ShowLogo = false;
			InitializeComponent();
			Title = T("Welcome to ForkPlus");
			SubmitButtonTitle = T("Finish");
			AutomationProperties.SetName(BrowseButton, T("Select location"));
			AutomationProperties.SetName(UserNameTextBox, T("User name:"));
			AutomationProperties.SetName(EmailNameTextBox, T("Email:"));
			AutomationProperties.SetName(DefaultCloneDirectoryTextBox, T("Default source folder:"));
			DefaultCloneDirectoryTextBox.Text = SystemEnvironment.UserProfileDirectory;
			UserNameTextBox.TextChanging += (_, _) => _edited = true;
			EmailNameTextBox.TextChanging += (_, _) => _edited = true;
			Opened += LoadIdentity;
		}

		private async void LoadIdentity(object sender, EventArgs e)
		{
			Opened -= LoadIdentity;
			try
			{
				var result = await _readIdentity();
				if (!IsVisible || !result.Succeeded || result.Result == null) return;
				_original = result.Result;
				// Slow Git processes must not replace an in-progress form, even if a field was cleared.
				if (_edited || IsOperationInProgress || UserName.Length > 0 || Email.Length > 0) return;
				UserNameTextBox.Text = _original.Name ?? "";
				EmailNameTextBox.Text = _original.Email ?? "";
			}
			catch (Exception ex)
			{
				Log.Error("Failed to read global Git identity", ex);
			}
		}

		private void FieldChanged(object sender, TextChangedEventArgs e)
		{
			if (SetupWarning == null) return;
			ShowMessage(IncompleteIdentity ? T("Enter both a name and an email, or clear both fields.") :
				HasFolder ? "" : T("Choose an existing project folder."));
			UpdateSubmitButton();
		}

		private void ShowMessage(string message)
		{
			SetupMessage.Text = message;
			SetupWarning.IsVisible = !string.IsNullOrWhiteSpace(message);
		}

		protected override async void OnSubmit()
		{
			if (IsOperationInProgress || !IsSubmitAllowed) return;
			string name = UserName, email = Email, folder = SourceFolder;
			var manager = RepositoryManager.Instance;
			byte depth = manager.ScanDepth;
			bool invalidFolder = false;
			using var scan = new CancellationTokenSource();
			_scan = scan;
			SetStatus(ForkPlusDialogStatus.InProgress, T("Looking for repositories…"));
			SetupFields.IsEnabled = false;
			ShowMessage("");
			try
			{
				// Avoid blocking the UI on network drives while typing. Don't change the saved list
				// until the scan and any requested Git configuration changes have both succeeded.
				var paths = await Task.Run(() => Directory.Exists(folder)
					? RescanUserRepositoriesCommand.ScanFolder(folder, scan.Token, depth).Repositories.Select(r => r.Path).ToArray()
					: null, scan.Token);
				if (scan.IsCancellationRequested || !IsVisible) return;
				if (paths == null)
				{
					invalidFolder = true;
					ShowMessage(T("Choose an existing project folder."));
					return;
				}
				_saving = true;
				Footer.CancelButton.IsEnabled = false;
				if (name.Length > 0 && (name != _original?.Name || email != _original?.Email))
				{
					var identity = new UserIdentity(name, email);
					var result = await Task.Run(() => _writeIdentity(identity));
					if (!result.Succeeded)
					{
						ShowMessage(T("Could not save your settings. Check write access and try again."));
						return;
					}
					_original = identity;
				}
				manager.SetSourceDirs(new[] { folder });
				manager.RemoveAll();
				manager.AddRepositories(paths);
				manager.Save();
				ForkPlusSettings.Default.Guid = Guid.NewGuid().ToString();
				ForkPlusSettings.Default.Save();
				_saving = false;
				CloseWithOk();
			}
			catch (OperationCanceledException) when (scan.IsCancellationRequested) { }
			catch (Exception ex)
			{
				Log.Error("Failed to finish first-run setup", ex);
				ShowMessage(T("Could not save your settings. Check write access and try again."));
			}
			finally
			{
				_scan = null;
				_saving = false;
				SetStatus(ForkPlusDialogStatus.None, "");
				SetupFields.IsEnabled = true;
				Footer.CancelButton.IsEnabled = true;
				if (invalidFolder && IsVisible)
					DefaultCloneDirectoryTextBox.Focus();
			}
		}

		protected override void OnClosing(WindowClosingEventArgs e)
		{
			base.OnClosing(e);
			if (_saving) e.Cancel = true;
			else if (!e.Cancel) _scan?.Cancel();
		}

		private void BrowseButton_Click(object sender, RoutedEventArgs e)
		{
			string initialDirectory = HasFolder ? SourceFolder : SystemEnvironment.UserProfileDirectory;
			if (OpenDialog.SelectDirectory(this, T("Select location"), initialDirectory, out var path))
			{
				DefaultCloneDirectoryTextBox.Text = path;
				DefaultCloneDirectoryTextBox.Focus();
			}
		}

		private static string T(string text) => PreferencesLocalization.Current(text);
	}
}
