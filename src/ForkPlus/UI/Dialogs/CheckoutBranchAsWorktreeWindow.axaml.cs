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
	public partial class CheckoutBranchAsWorktreeWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly GitModule _gitModule;

		private readonly LocalBranch _branch;

		private readonly RepositoryWorktrees _worktrees;

		private string _worktreesContainerPath;

		private string TargetPath => PathTextBox?.Text?.Trim();

		private string OccupiedPath()
		{
			var data = _repositoryUserControl.RepositoryData;
			// The main worktree is omitted until the first linked worktree exists.
			if (data?.References?.ActiveBranch?.FullReference == _branch.FullReference)
				return _gitModule.Path;
			var worktrees = data?.Worktrees ?? _worktrees;
			return worktrees != null && worktrees.WorktreesByFullReference.TryGetValue(_branch.FullReference, out var tree)
				? tree.Path : null;
		}

		protected override bool IsSubmitAllowed
		{
			get
			{
				if (!base.IsSubmitAllowed) return false;
				if (_gitModule == null || _repositoryUserControl?.GitModule != _gitModule)
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
					return false;
				}
				var occupied = OccupiedPath();
				if (occupied != null)
				{
					SetStatus(ForkPlusDialogStatus.Warning, PreferencesLocalization.FormatCurrent("This branch is already checked out at '{0}'.", occupied));
					return false;
				}
				if (PathTextBox?.IsReadOnly == true)
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
					return false;
				}
				SetStatus(ForkPlusDialogStatus.None, null);
				return !string.IsNullOrWhiteSpace(TargetPath);
			}
		}

		public CheckoutBranchAsWorktreeWindow(RepositoryUserControl repositoryUserControl, LocalBranch branch)
		{
			_repositoryUserControl = repositoryUserControl;
			_branch = branch;
			_gitModule = repositoryUserControl.GitModule;
			_worktrees = repositoryUserControl.RepositoryData.Worktrees;
			string directoryName = Path.GetDirectoryName(_gitModule.CommonGitDir);
			_worktreesContainerPath = Path.Combine(Path.GetDirectoryName(directoryName) ?? directoryName, Path.GetFileName(directoryName) + "-worktrees");
			InitializeComponent();
			base.DialogTitle = Translate("Checkout Branch as Worktree");
			base.DialogDescription = Translate("Checkout branch in separate worktree");
			base.SubmitButtonTitle = Translate("Create");
			GitPointView.Value = branch;
			string occupied = OccupiedPath();
			if (occupied == null)
			{
				RefreshPath();
			}
			else
			{
				PathTextBox.IsReadOnly = true;
				PathTextBox.Text = occupied;
				BrowseButton.IsVisible = LocationHint.IsVisible = false;
			}
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		protected override string GetCommandPreview()
		{
			if (!IsSubmitAllowed || _branch == null) return null;
			string path = PathHelper.NormalizeUnix(TargetPath);
			return "git worktree add " + path.Quotify() + " " + _branch.Name;
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			GitModule gitModule = _gitModule;
			string worktreePath = PathHelper.NormalizeUnix(TargetPath);
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, Translate("Creating worktree..."));
			_repositoryUserControl.JobQueue.Add(Translate("Checkout Branch As Worktree"), delegate(JobMonitor monitor)
			{
				GitCommandResult checkoutBranchAsWorktreeResult = new AddWorktreeGitCommand().Execute(_gitModule, worktreePath, _branch.Name, monitor);
				if (!checkoutBranchAsWorktreeResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						Close(checkoutBranchAsWorktreeResult);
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
							GitCommandResult updateSubmodulesResult = UpdateSubmodules(result, submodulesToUpdate, gitModule.CommonGitDir, monitor);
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
							Close(checkoutBranchAsWorktreeResult);
						});
					}
				}
			});
		}

		private void BrowseButton_Click(object sender, RoutedEventArgs e)
		{
			string initialDirectory = (Directory.Exists(_worktreesContainerPath) ? _worktreesContainerPath : Path.GetDirectoryName(_worktreesContainerPath));
			if (OpenDialog.SelectDirectory(this, "Select location", initialDirectory, out var directoryPath))
			{
				_worktreesContainerPath = directoryPath;
				RefreshPath();
				UpdateSubmitButton();
				RefreshCommandPreview();
			}
		}

		private void PathTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void RefreshPath()
		{
			string path = _branch.Name.Replace('/', '-');
			PathTextBox.Text = Path.Combine(_worktreesContainerPath, path);
			PathTextBox.CaretIndex = PathTextBox.Text.Length;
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
