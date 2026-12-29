using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class ApplyPatchWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;
		private readonly GitModule _module;
		private readonly byte[] _patchData;
		private int _checkVersion;
		private string _lastPath;
		private bool _ready;
		private bool _applying;

		private string FilePath => PathTextBox.Text?.Trim() ?? string.Empty;
		private bool CreateCommits => CreateCommitsCheckBox.IsVisible && CreateCommitsCheckBox.IsChecked == true;
		protected override bool IsSubmitAllowed => _ready && !_applying && base.IsSubmitAllowed &&
			_module != null && _repositoryUserControl.GitModule == _module && (_patchData != null || FilePath == _lastPath);

		public ApplyPatchWindow(RepositoryUserControl repositoryUserControl, string patchPath)
			: this(repositoryUserControl, patchPath ?? string.Empty, null)
		{
		}

		public ApplyPatchWindow(RepositoryUserControl repositoryUserControl, byte[] patchData)
			: this(repositoryUserControl, string.Empty, patchData ?? Array.Empty<byte>())
		{
		}

		private ApplyPatchWindow(RepositoryUserControl repositoryUserControl, string path, byte[] data)
		{
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl.GitModule;
			_patchData = data;
			InitializeComponent();
			DialogTitle = Translate("Apply Patch");
			SubmitButtonTitle = Translate("Apply");
			if (data == null)
			{
				DialogDescription = Translate("Select patch to apply");
				PathTextBox.Text = path;
				PathTextBox.SelectAll();
			}
			else
			{
				DialogDescription = Translate("Apply patch from clipboard") + " · " + FileHelper.GetReadableFileSize(data.LongLength, false);
				LocationLabel.IsVisible = PathTextBox.IsVisible = BrowseButton.IsVisible = false;
				Grid.SetColumn(CreateCommitsCheckBox, 0);
				Grid.SetColumnSpan(CreateCommitsCheckBox, 3);
				CreateCommitsCheckBox.Margin = default;
				SourcePanel.IsVisible = false;
			}
			Closed += (_, _) => _checkVersion++;
			CheckPatch(debounce: false);
		}

		protected override string GetCommandPreview()
		{
			if (CreateCommitsCheckBox == null) return null;
			string command = CreateCommits ? "git am" : "git apply";
			if (_patchData != null) return command;
			string filePath = FilePath;
			if (filePath.Length == 0) return null;
			return command + " " + (filePath.Contains(' ') ? "\"" + filePath + "\"" : filePath);
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			bool createCommits = CreateCommits;
			string path = FilePath;
			_applying = true;
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, Translate("Applying patch..."));
			_repositoryUserControl.JobQueue.Add(Translate("Apply patch"), monitor =>
			{
				GitCommandResult result;
				try
				{
					if (_patchData != null)
						result = createCommits ? new AmGitCommand().Execute(_module, _patchData, monitor)
							: new ApplyPatchGitCommand().Execute(_module, _patchData, monitor);
					else
						result = createCommits ? new AmGitCommand().Execute(_module, path, monitor)
							: new ApplyPatchGitCommand().Execute(_module, path, monitor);
				}
				catch (Exception ex)
				{
					result = GitCommandResult.Failure(ex);
				}
				Dispatcher.Post(() => Close(result));
			});
		}

		private void BrowseButton_Click(object sender, RoutedEventArgs e)
		{
			string directory = ForkPlusSettings.Default.RecentPatchDirectory ?? RepositoryManager.Instance.DefaultSourceDir();
			if (!OpenDialog.SelectFile(this, Translate("Select patch"), directory, "Git Patch", "*.*", out var path)) return;
			PathTextBox.Text = path;
			PathTextBox.Focus();
			PathTextBox.SelectAll();
			// Choosing the same file again also rechecks its contents.
			CheckPatch(debounce: false);
		}

		private void PathTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			// Avalonia can post a delayed empty change for the hidden clipboard input.
			if (_patchData == null && !_applying && _lastPath != FilePath)
				CheckPatch(debounce: true);
		}

		private void CreateCommitsCheckBox_Changed(object sender, RoutedEventArgs e) => RefreshCommandPreview();

		private async void CheckPatch(bool debounce)
		{
			int version = ++_checkVersion;
			string path = _lastPath = FilePath;
			_ready = false;
			CreateCommitsCheckBox.IsVisible = false;
			CreateCommitsCheckBox.IsChecked = false;
			RefreshCommandPreview();
			UpdateSubmitButton();
			if (_patchData is { Length: 0 } || (_patchData == null && path.Length == 0))
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				return;
			}

			SetStatus(ForkPlusDialogStatus.InProgress, Translate("Checking... Please wait."));
			try
			{
				if (debounce) await Task.Delay(140);
				if (version != _checkVersion) return;
				var check = await Task.Run(() =>
				{
					bool header = _patchData == null ? HasCommitHeader(path) : _patchData.AsSpan().StartsWith("From "u8);
					var command = new ApplyPatchTestGitCommand();
					var result = _patchData == null ? command.Execute(_module, path) : command.Execute(_module, _patchData);
					return (header, result);
				});
				if (version != _checkVersion || _module != _repositoryUserControl.GitModule) return;
				CreateCommitsCheckBox.IsVisible = check.header;
				SourcePanel.IsVisible = _patchData == null || check.header;
				_ready = check.result.Succeeded;
				bool clean = _ready && check.result.Result == ApplyPatchTestGitCommand.TestResult.Success;
				SetStatus(clean ? ForkPlusDialogStatus.Success : ForkPlusDialogStatus.Warning,
					Translate(clean ? "Patch can be applied without conflicts" : "Patch will cause conflicts"));
				UpdateSubmitButton();
				RefreshCommandPreview();
			}
			catch (Exception ex)
			{
				if (version != _checkVersion) return;
				_ready = false;
				SetStatus(ForkPlusDialogStatus.Warning, ex.Message);
				UpdateSubmitButton();
			}
		}

		private static bool HasCommitHeader(string path)
		{
			// Only the mail header prefix is needed, even for a large binary patch.
			using var reader = new StreamReader(path);
			Span<char> prefix = stackalloc char[5];
			return reader.ReadBlock(prefix) == prefix.Length && prefix.SequenceEqual("From ");
		}

		private static string Translate(string text) => PreferencesLocalization.Current(text);
	}
}
