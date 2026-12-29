using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.WpfCompat;
using ForkPlus.Settings;
using ForkPlus.Services;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Interactivity;

namespace ForkPlus.UI.Dialogs
{
	public partial class ErrorWindow : ForkPlusDialogWindow
	{
		[Null]
		private readonly RepositoryUserControl _repositoryUserControl;

		private Action _recover;

		[Null]
		private GitCommandError GitCommandError { get; }

		public ErrorWindow()
		{
			InitializeComponent();
			base.DialogTitle = Translate("Git Error");
			base.DialogDescription = Translate("An unexpected error occured while performing the git request");
			base.CancelButtonTitle = Translate("Close");
			base.ShowSubmitButton = false;
			base.ShowWarningIcon = true;
			// TextBox 方案：确保 Git 错误内容始终可读（不依赖 AvaloniaEdit 主题/模板）。
		}

		public ErrorWindow(string message)
			: this()
		{
			// File, plugin and external-tool errors do not imply a Git failure.
			DialogTitle = Translate("Error");
			DialogDescription = null;
			SetOutput(message);
		}

		internal static ErrorWindow ForExternalTool(string target, Exception failure = null, bool canConfigure = true)
		{
			// Show the program and OS reason once. The full stack stays in the log.
			string details = string.IsNullOrWhiteSpace(target) ? Translate("No program path is configured.") : target;
			if (!string.IsNullOrWhiteSpace(failure?.Message))
				details = failure.Message.Contains(details, StringComparison.Ordinal)
					? failure.Message : details + Environment.NewLine + failure.Message;
			if (failure == null)
				return ToolError("External tool not found", canConfigure
					? "Check the configured path or install the program."
					: "Check whether the program is still installed.", details, canConfigure);

			var dialog = ToolError("Could not start the external tool",
				"Check the program path and your permission to run it.", details, canConfigure);
			// Leave room for the OS reason below the path when the localized
			// heading and suggestion both wrap at the minimum width.
			dialog.MinHeight = Math.Max(dialog.MinHeight, canConfigure ? 304 : 256);
			return dialog;
		}

		internal static ErrorWindow ForMissingTerminal()
		{
			return ToolError("No terminal emulator found",
				"Install one of these programs or choose a terminal in Preferences.",
				string.Join(", ", ShellTool.UnixTerminalEmulatorCandidates), true);
		}

		private static ErrorWindow ToolError(string title, string suggestion, string details, bool canConfigure)
		{
			var dialog = new ErrorWindow { DialogTitle = Translate(title), DialogDescription = Translate(suggestion) };
			// File and repository editors are auto-detected. Only diff, merge
			// and shell programs can be changed on the Integration page.
			if (canConfigure)
			{
				dialog.OutputTitle.Text = Translate("Details");
				dialog.SetRecovery(Translate("Open Preferences"), () => dialog.OpenPreferences(p => p.IntegrationTabItem));
			}
			dialog.SetOutput(details);
			dialog.MinHeight = Math.Max(dialog.MinHeight, canConfigure ? 280 : 232);
			dialog.Width = Math.Max(dialog.Width, 520);
			if (details.Length <= 100 && details.AsSpan().Count('\n') <= 1)
				dialog.MessageTextBox.VerticalContentAlignment = VerticalAlignment.Center;
			return dialog;
		}

		internal ErrorWindow([Null] RepositoryUserControl repository, GitCommandError error, [Null] string operationHint)
			: this(repository, error)
		{
			// Keep the original diagnostic, title and recovery action when one
			// step succeeded before another failed.
			if (!string.IsNullOrWhiteSpace(operationHint))
				DialogDescription = operationHint;
		}

		public ErrorWindow([Null] RepositoryUserControl repositoryUserControl, GitCommandError gitCommandError)
			: this()
		{
			_repositoryUserControl = repositoryUserControl;
			GitCommandError = gitCommandError;
			bool hasRepository = repositoryUserControl?.GitModule != null;
			string text = gitCommandError?.FriendlyDescription;
			switch (gitCommandError)
			{
				case GitCommandError.AutomaticMergeFailed:
					DialogTitle = Translate("Merge Conflict");
					DialogDescription = Translate("Automatic merge failed. Fix conflicts and then commit the result");
					ShowWarningIcon = false;
					break;
				case GitCommandError.TagMismatch mismatch:
					if (hasRepository && mismatch.Remote != null)
						SetRecovery(Translate("Force Fetch"), () => ForceFetch(mismatch.Remote));
					break;
				case GitCommandError.RepositoryIsLocked locked:
					DialogTitle = Translate("Git index locked");
					DialogDescription = Translate(hasRepository
						? "Wait for Git to finish. Only remove the lock if no Git process is running."
						: locked.FriendlyDescription);
					text = locked.FullOutput;
					if (hasRepository)
						SetRecovery(Translate("Remove .git/index.lock"), RemoveLockIndexFile);
					break;
				case GitCommandError.LfsFileIsLocked lfs:
					if (hasRepository && lfs.Paths?.Count > 0)
					{
						string label = lfs.Paths.Count > 1
							? string.Format(Translate("Force Unlock {0} Files"), lfs.Paths.Count)
							: Translate("Force Unlock");
						SetRecovery(label, () => ForceUnlock(lfs.Paths));
					}
					break;
				case GitCommandError.LineEndingSafetyRejected rejected:
					text = rejected.FullOutput;
					MinHeight = 310;
					DialogTitle = Translate("Line Ending Check Failed");
					DialogDescription = Translate("Git refused to stage because the files' line endings would be normalized. Staging only normalizes the committed content — your working files are not modified");
					if (hasRepository && rejected.Files?.Length > 0)
						SetRecovery(Translate("Allow Conversion and Stage"), () => RetryStageAllowingConversion(rejected.Files));
					break;
				case GitCommandError.PatchDoesNotApply:
					DialogTitle = Translate("Cannot apply patch");
					DialogDescription = Translate("Try turning off “Ignore whitespace” and apply the patch again.");
					break;
				case GitCommandError.UnsafeRepository unsafeRepo:
					if (!string.IsNullOrWhiteSpace(unsafeRepo.ProposedRepositoryPath) && !string.IsNullOrWhiteSpace(unsafeRepo.RepositoryPath))
						SetRecovery(Translate("Mark repository as safe"), () => AddRepositoryToSafeDirectoriesList(unsafeRepo));
					break;
				case GitCommandError.MergeUnrelatedHistory merge:
					if (hasRepository && repositoryUserControl.RepositoryData != null && merge.Source != null)
						SetRecovery(Translate("Merge unrelated history"), () => MergeUnrelatedHistory(merge.Source, merge.MergeType));
					break;
				case GitCommandError.GitError gitError:
					var auth = gitError as GitCommandError.AuthenticationFailed ?? GitCommandError.AuthenticationFailed.Test(gitError.Stderr);
					if (auth != null)
					{
						DialogTitle = Translate(auth.ErrorKind == GitCommandError.AuthenticationFailed.Kind.Generic
							? "Authentication failed" : "Repository not found");
						DialogDescription = Translate(auth.ErrorKind == GitCommandError.AuthenticationFailed.Kind.Generic
							? "Check the saved credentials for this host." : "Check the repository address and your account's access.");
						SetRecovery(Translate("Credentials"), () => OpenPreferences(p => p.CredentialsTabItem));
					}
					break;
				case GitCommandError.CommitFailed commit:
					DialogTitle = Translate("Commit failed");
					DialogDescription = null;
					text = commit.Stderr;
					if (hasRepository && repositoryUserControl.RepositoryData?.GitConfig is { } config &&
						HasSkippableHooks(repositoryUserControl.GitModule, config))
					{
						DialogDescription = Translate("Check the output before retrying without verification.");
						SetRecovery(Translate("Skip pre-commit hooks and commit"),
							() => CommitWithoutHooksAndClose(commit.Amend, commit.CommitAndPush, commit.Message));
					}
					break;
			}
			// 兜底：gitError.FullOutput/StdErr 为空时 FriendlyDescription 也会为空，
			// 造成“Git Error”窗口完全没有内容。
			if (string.IsNullOrWhiteSpace(text))
			{
				if (gitCommandError is GitCommandError.GitError ge)
				{
					text =
						(!string.IsNullOrWhiteSpace(ge.FullOutput) ? ge.FullOutput :
						(!string.IsNullOrWhiteSpace(ge.Stderr) ? ge.Stderr : null));
				}
			}
			SetOutput(text);
		}

		private void SetOutput(string text)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				text = Translate("No error details were returned.");
				if (GitCommandError != null) text += Environment.NewLine + GitCommandError.GetType().Name;
			}
			MessageTextBox.Text = text;
			// Start at the first diagnostic line, not the bottom of a long trace.
			MessageTextBox.CaretIndex = 0;
			bool plain = GitCommandError == null;
			if (!FirstButton.IsVisible)
			{
				// No recovery action: keep Copy next to Close. This gives even a
				// one-line error enough space, with no redundant "Details" header.
				OutputToolbar.Children.Remove(CopyErrorButton);
				OutputToolbar.IsVisible = false;
				CopyErrorButton.Content = Translate("Copy");
				CopyErrorButton.Margin = default;
				CopyErrorButton.MinWidth = 88;
				CopyErrorButton.MinHeight = 34;
				CopyErrorButton.Padding = new Thickness(15, 5);
				CopyErrorButton.HorizontalAlignment = HorizontalAlignment.Left;
				FooterAction = CopyErrorButton;
				MessageTextBox.Background = Brushes.Transparent;
				MessageTextBox.Padding = default;
				OutputPanel.Padding = new Thickness(12, 9);
			}
			if (plain && text.Length <= 160 && text.AsSpan().Count('\n') <= 2)
			{
				MinHeight = 214;
				Height = text.Length <= 65 && !text.Contains('\n') ? 214 : 250;
				Width = text.Length <= 65 ? 480 : 560;
				MessageTextBox.FontFamily = FontFamily;
				if (text.Length < 32 && !text.Contains('\n')) MessageTextBox.VerticalContentAlignment = VerticalAlignment.Center;
			}
			else if (text.Length < 260 && text.AsSpan().Count('\n') < 6)
			{
				Height = FirstButton.IsVisible ? 310 : 276;
				if (FirstButton.IsVisible && text.Length <= 115 && !text.Contains('\n'))
				{
					Width = 560;
					Height = MinHeight;
				}
			}
		}

		private void CopyError_Click(object sender, RoutedEventArgs e)
		{
			if (string.IsNullOrEmpty(MessageTextBox.Text)) return;
			ServiceLocator.Clipboard.SetText(MessageTextBox.Text);
			CopyErrorButton.Content = Translate("Copied");
		}

		// Keep the visible label and the actual action together. A detached repository
		// or an incomplete error must never leave a dead button in the footer.
		private void SetRecovery(string label, Action recover)
		{
			// Leave two lines for translated recovery labels at the minimum width.
			MinHeight = Math.Max(MinHeight, 280);
			_recover = recover;
			FirstButton.Content = label;
			FirstButton.Show();
		}

		private void FirstButton_Click(object sender, RoutedEventArgs e)
		{
			_recover?.Invoke();
		}

		// v5.2.4：换行符安全检查被拒后的"允许转换并暂存"——一次性 -c core.safecrlf=false
		// 重跑本次 git add（进程级参数，不写任何 git 配置文件）。仿 ForceFetch 模式：
		// 立即关闭错误窗口，job 后台执行，失败时另弹错误窗（避免模态嵌套）。
		private void RetryStageAllowingConversion(ChangedFile[] files)
		{
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			if (repositoryUserControl == null || files == null || files.Length < 1)
			{
				Close();
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				Close();
				return;
			}
			int fileCount = files.Length;
			string stageName = ((fileCount > 1)
				? string.Format(Translate("Stage {0} Files"), fileCount)
				: string.Format(Translate("Stage {0} File"), fileCount));
			repositoryUserControl.JobQueue.Add(stageName, delegate(JobMonitor monitor)
			{
				GitCommandResult stageResult = new StageFileGitCommand().Execute(gitModule, files, monitor, bypassSafecrlf: true);
				base.Dispatcher.Post(delegate
				{
					if (!stageResult.Succeeded && !(stageResult.Error is GitCommandError.Cancelled))
					{
						new ErrorWindow(repositoryUserControl, stageResult.Error).ShowDialog();
					}
					repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
				});
			}, JobFlags.Default, showMessageWhenDone: false);
			Close();
		}

		private void RemoveLockIndexFile()
		{
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule != null)
			{
				try
				{
					File.Delete(Path.Combine(gitModule.GitDir(), "index.lock"));
				}
				catch (Exception ex)
				{
					Log.Warn("Failed to delete 'index.lock' file", ex);
					SetOutput(ex.Message);
					CopyErrorButton.Content = Translate("Copy");
					return;
				}
				Close();
			}
		}

		private void OpenPreferences(Func<PreferencesWindow, TabItem> page)
		{
			if (Owner is PreferencesWindow parent)
			{
				parent.SettingsSearch.Text = string.Empty;
				parent.PreferencesTabControl.SelectedItem = page(parent);
				Close();
				return;
			}

			var preferences = new PreferencesWindow();
			preferences.PreferencesTabControl.SelectedItem = page(preferences);
			preferences.SetOwnerCompat(this);
			preferences.ShowDialog();
		}

		private void AddRepositoryToSafeDirectoriesList(GitCommandError.UnsafeRepository unsafeRepositoryError)
		{
			GitCommandResult gitCommandResult = new AddRepositoryToSafeDirectoriesListGitCommand().Execute(unsafeRepositoryError.ProposedRepositoryPath);
			if (!gitCommandResult.Succeeded)
			{
				new ErrorWindow(null, gitCommandResult.Error).ShowDialog();
				return;
			}
			if (MainWindow.Instance.TabManager.OpenRepository(unsafeRepositoryError.RepositoryPath))
			{
				MainWindow.ActiveRepositoryUserControl?.InvalidateAndRefresh(SubDomain.All);
			}
			Close();
		}

		private void CommitWithoutHooksAndClose(bool amend, bool commitAndPush, string message)
		{
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			string name = Translate(amend ? "Amend" : "Commit");
			repositoryUserControl.JobQueue.Add(name, delegate(JobMonitor monitor)
			{
				GitCommandResult gitResult = new CommitGitCommand().Execute(gitModule, message, amend, commitAndPush, monitor, noVerify: true);
				repositoryUserControl.Dispatcher.Post(delegate
				{
					monitor.Update(0.0, Translate("Done"));
					if (gitResult.Succeeded)
					{
						repositoryUserControl.UncheckAmendCheckBox();
						repositoryUserControl.EraseSavedCommitMessage();
						if (commitAndPush)
						{
							MainWindow.Commands.QuickPush.Execute(repositoryUserControl);
						}
					}
					repositoryUserControl.InvalidateAndRefresh(SubDomain.Status | SubDomain.Revisions | SubDomain.Head | SubDomain.References);
					Close(gitResult);
				});
			}, JobFlags.Default, showMessageWhenDone: false);
		}

		private void ForceFetch(Remote remote)
		{
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			bool tags = true;
			bool force = true;
			repositoryUserControl.JobQueue.Add(Translate("Force Fetch"), delegate(JobMonitor monitor)
			{
				GitCommandResult fetchResult = new FetchGitCommand().Execute(gitModule, remote, fetchAllRemotes: false, monitor, noPrompt: false, tags, force);
				base.Dispatcher.Post(delegate
				{
					if (!fetchResult.Succeeded && !(fetchResult.Error is GitCommandError.Cancelled))
					{
						new ErrorWindow(repositoryUserControl, fetchResult.Error).ShowDialog();
					}
					repositoryUserControl.InvalidateAndRefresh(SubDomain.Revisions | SubDomain.References);
				});
			});
			Close();
		}

		private void ForceUnlock(IReadOnlyList<string> paths)
		{
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			DisableEditableControls();
			bool force = true;
			repositoryUserControl.JobQueue.Add(Translate("Force LFS Unlock"), delegate(JobMonitor monitor)
			{
				GitCommandResult unlockResult = new GitLfsUnlockGitCommand().Execute(gitModule, paths, monitor, force);
				base.Dispatcher.Post(delegate
				{
					EnableEditableControls();
					SetStatus(ForkPlusDialogStatus.None, "");
					if (!unlockResult.Succeeded && !(unlockResult.Error is GitCommandError.Cancelled))
					{
						new ErrorWindow(repositoryUserControl, unlockResult.Error).ShowDialog();
					}
					Close();
				});
			});
		}

		private void MergeUnrelatedHistory(ForkPlus.Git.Reference source, MergeType mergeType)
		{
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			RepositoryData repositoryData = repositoryUserControl.RepositoryData;
			if (repositoryData == null)
			{
				return;
			}
			bool mergeUnrelatedHistory = true;
			repositoryUserControl.JobQueue.Add(string.Format(Translate("Merge unrelated '{0}'"), source.Name), delegate(JobMonitor monitor)
			{
				GitCommandResult mergeUnrelatedHistoryResult = new MergeGitCommand().Execute(gitModule, source, mergeType, repositoryData.References, monitor, mergeUnrelatedHistory);
				base.Dispatcher.Post(delegate
				{
					if (!mergeUnrelatedHistoryResult.Succeeded)
					{
						new ErrorWindow(repositoryUserControl, mergeUnrelatedHistoryResult.Error).ShowDialog();
					}
					repositoryUserControl.InvalidateAndRefresh(SubDomain.All);
				});
			});
			Close();
		}

		private static bool HasSkippableHooks(GitModule gitModule, GitConfig gitConfig)
		{
			string hooksPath = GetGitConfigHooksPath(gitModule, gitConfig) ?? gitModule.HooksDirectoryPath();
			// --no-verify bypasses these two hooks only.
			return HookExists(hooksPath, "pre-commit") || HookExists(hooksPath, "commit-msg");
		}

		[Null]
		private static string GetGitConfigHooksPath(GitModule gitModule, GitConfig gitConfig)
		{
			GitConfig.Section[] sections = gitConfig.Sections;
			for (int i = 0; i < sections.Length; i++)
			{
				GitConfig.Section section = sections[i];
				if (section.Name != "core")
				{
					continue;
				}
				GitConfig.Variable[] variables = section.Variables;
				for (int j = 0; j < variables.Length; j++)
				{
					GitConfig.Variable variable = variables[j];
					if (!(variable.Name != "hooksPath"))
					{
						string value = variable.Value;
						if (!Path.IsPathRooted(value))
						{
							return PathHelper.Normalize(Path.GetFullPath(gitModule.MakePath(value)));
						}
						return PathHelper.Normalize(value);
					}
				}
			}
			return null;
		}

		private static bool HookExists(string hooksPath, string hookName)
		{
			return File.Exists(Path.Combine(hooksPath, hookName));
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
