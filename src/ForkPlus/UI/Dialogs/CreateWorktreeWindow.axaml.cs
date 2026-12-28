using System;
using System.ComponentModel;
using System.IO;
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
	public partial class CreateWorktreeWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly GitModule _gitModule;

		private readonly RepositoryWorktrees _worktrees;

		private readonly RepositoryReferences _repositoryReferences;

		private string _worktreesContainerPath;

		protected override bool IsSubmitAllowed
		{
			get
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				string branchName = BranchNameTextBox.Text;
				if (string.IsNullOrEmpty(branchName))
				{
					return false;
				}
				string text = ReferenceNameValidator.Validate(branchName);
				if (text != null)
				{
					SetStatus(ForkPlusDialogStatus.Warning, text);
					return false;
				}
				string key = "refs/heads/" + branchName;
				if (_worktrees.WorktreesByFullReference.ContainsKey(key))
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Worktree '" + branchName + "' already exists");
					return false;
				}
				if (_repositoryReferences.LocalBranches.AnyItem((LocalBranch x) => x.Name.ToLower() == branchName.ToLower()))
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Branch '" + branchName + "' already exists");
					return false;
				}
				if (LocalBranchesComboBox.SelectedItem is not LocalBranch || string.IsNullOrWhiteSpace(PathTextBox.Text))
				{
					return false;
				}
				return true;
			}
		}

		public CreateWorktreeWindow(RepositoryUserControl repositoryUserControl, LocalBranch startBranch)
		{
			_repositoryUserControl = repositoryUserControl;
			_gitModule = repositoryUserControl.GitModule;
			_worktrees = repositoryUserControl.RepositoryData.Worktrees;
			_repositoryReferences = repositoryUserControl.RepositoryData.References;
			string directoryName = Path.GetDirectoryName(_gitModule.CommonGitDir);
			_worktreesContainerPath = Path.Combine(Path.GetDirectoryName(directoryName), Path.GetFileName(directoryName) + "-worktrees");
			InitializeComponent();
			base.DialogTitle = Translate("Create Worktree");
			base.DialogDescription = Translate("Create branch and checkout it in a separate worktree");
			base.SubmitButtonTitle = Translate("Create");
			LocalBranchesComboBox.ItemsSource = _repositoryReferences.LocalBranches;
			LocalBranchesComboBox.SelectedItem = startBranch;
			LocalBranchesComboBox.SelectionChanged += (_, _) =>
			{
				UpdateSubmitButton();
				RefreshCommandPreview();
			};
			ReferenceTextBox branchNameTextBox = BranchNameTextBox;
			ForkPlus.Git.Reference[] references = _repositoryReferences.Items.CompactMap((ForkPlus.Git.Reference x) => x as LocalBranch);
			branchNameTextBox.SetAutocompleteProvider(new ReferenceNameAutocompleteProvider(references));
			RefreshPath();
			UpdateSubmitButton();
			Loaded += delegate { BranchNameTextBox.Focus(); };
			RefreshCommandPreview();
		}

		protected override string GetCommandPreview()
		{
			if (LocalBranchesComboBox.SelectedItem is not LocalBranch start)
				return null;
			string branch = BranchNameTextBox.Text;
			string path = PathHelper.NormalizeUnix(PathTextBox.Text?.Trim() ?? "");
			if (string.IsNullOrWhiteSpace(branch) || string.IsNullOrEmpty(path))
				return null;

			string quotedPath = path.Contains(' ') ? "\"" + path + "\"" : path;
			return $"git worktree add -b {branch} {quotedPath} {start.Sha}";
		}

		protected override void OnSubmit()
		{
			if (LocalBranchesComboBox.SelectedItem is not LocalBranch selectedBranch)
				return;
			string branchName = BranchNameTextBox.Text;
			string worktreePath = PathHelper.NormalizeUnix(PathTextBox.Text.Trim());
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, Translate("Creating worktree..."));
			_repositoryUserControl.JobQueue.Add(Translate("Create Worktree"), delegate(JobMonitor monitor)
			{
				GitCommandResult createWorktreeResult = new AddWorktreeGitCommand().Execute(_gitModule, worktreePath, branchName, selectedBranch.Sha, monitor);
				if (!createWorktreeResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						// Keep the draft for retry. A failure after Git created a ref
						// must never trigger automatic branch removal.
						if (!IsVisible) return;
						if (createWorktreeResult.Error is GitCommandError.Cancelled)
						{
							Close(createWorktreeResult);
							return;
						}
						EnableEditableControls();
						string reason = createWorktreeResult.Error?.FriendlyDescription;
						SetStatus(ForkPlusDialogStatus.Error, string.IsNullOrWhiteSpace(reason)
							? Translate("Create worktree failed") : CommandPreviewRedaction.ForDisplay(reason));
					});
				}
				else
				{
					GitCommandResult<GitModule> openWorktreeResult = new OpenGitRepositoryGitCommand().Execute(worktreePath);
					if (!openWorktreeResult.Succeeded)
					{
						base.Dispatcher.Post(delegate
						{
							Close(openWorktreeResult.ToGitCommandResult());
						});
					}
					else
					{
						GitModule result = openWorktreeResult.Result;
						if (submodulesToUpdate.Length > 0)
						{
							base.Dispatcher.Post(delegate
							{
								SetStatus(ForkPlusDialogStatus.InProgress, Translate("Updating submodules..."));
							});
							GitCommandResult updateSubmodulesResult = UpdateSubmodules(result, submodulesToUpdate, _gitModule.CommonGitDir, monitor);
							if (!updateSubmodulesResult.Succeeded)
							{
								base.Dispatcher.Post(delegate
								{
									Close(updateSubmodulesResult);
								});
								return;
							}
						}
						base.Dispatcher.Post(delegate
						{
							MainWindow.Instance.TabManager.OpenRepository(worktreePath);
							Close(createWorktreeResult);
						});
					}
				}
			});
		}

		private void BranchName_TextChanged(object sender, TextChangedEventArgs e)
	{
		RefreshPath();
		UpdateSubmitButton();
		RefreshCommandPreview();
	}

	private void PathTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		UpdateSubmitButton();
		RefreshCommandPreview();
	}

		private void BrowseButton_Click(object sender, RoutedEventArgs e)
		{
			string initialDirectory = (Directory.Exists(_worktreesContainerPath) ? _worktreesContainerPath : Path.GetDirectoryName(_worktreesContainerPath));
			if (OpenDialog.SelectDirectory(this, "Select location", initialDirectory, out var directoryPath))
			{
				_worktreesContainerPath = directoryPath;
				RefreshPath();
				UpdateSubmitButton();
			}
		}

		private void RefreshPath()
		{
			string text = BranchNameTextBox.Text.Replace('/', '-');
			if (!string.IsNullOrEmpty(text))
			{
				PathTextBox.Text = Path.Combine(_worktreesContainerPath, text);
			}
			else
			{
				PathTextBox.Text = _worktreesContainerPath;
			}
		}

		private static GitCommandResult UpdateSubmodules(GitModule gitModule, SubmodulesToUpdate submodulesToUpdate, string referenceGitDir, JobMonitor monitor)
		{
			GitCommandResult gitCommandResult = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor, referenceGitDir);
			if (!gitCommandResult.Succeeded && gitCommandResult.Error is GitCommandError.UnsafeRepository unsafeRepository)
			{
				GitCommandResult gitCommandResult2 = new AddRepositoryToSafeDirectoriesListGitCommand().Execute(unsafeRepository.ProposedRepositoryPath);
				if (!gitCommandResult2.Succeeded)
				{
					return gitCommandResult2;
				}
				return new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor, referenceGitDir);
			}
			return gitCommandResult;
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
