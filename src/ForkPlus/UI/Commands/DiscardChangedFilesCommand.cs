using System.Collections.Generic;
using System.Linq;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Threading;

namespace ForkPlus.UI.Commands
{
	public class DiscardChangedFilesCommand : IUICommand, IForkPlusCommand
	{
		private class ChangedFileComparer : IEqualityComparer<ChangedFile>
		{
			public bool Equals(ChangedFile x, ChangedFile y)
			{
				return x.Path == y.Path;
			}

			public int GetHashCode(ChangedFile obj)
			{
				return obj.Path.GetHashCode();
			}
		}

		private class SubmoduleComparer : IEqualityComparer<Submodule>
		{
			public bool Equals(Submodule x, Submodule y)
			{
				return x.Path == y.Path;
			}

			public int GetHashCode(Submodule obj)
			{
				return obj.Path.GetHashCode();
			}
		}

		public string Title => "Discard changes...";

		public KeyGesture Shortcut { get; } = new KeyGesture(Key.Delete);


		public KeyGesture SecondaryShortcut { get; } = new KeyGesture(Key.D, global::Avalonia.Input.KeyModifiers.Control | global::Avalonia.Input.KeyModifiers.Shift);


		public void Execute(CommitUserControl commitUserControl, RepositoryUserControl repositoryUserControl, ChangedFile[] changedFiles)
		{
			if (changedFiles.Length == 0)
			{
				return;
			}
			HashSet<Submodule> hashSet = new HashSet<Submodule>(new SubmoduleComparer());
			HashSet<ChangedFile> hashSet2 = new HashSet<ChangedFile>(new ChangedFileComparer());
			foreach (ChangedFile changedFile in changedFiles)
			{
				if (!changedFile.IsDirectory)
				{
					if (changedFile is SubmoduleChangedFile submoduleChangedFile)
					{
						hashSet.Add(submoduleChangedFile.Submodule);
					}
					else
					{
						hashSet2.Add(changedFile);
					}
				}
			}
			if (hashSet2.Count > 0)
			{
				// WS2.3：MessageBox 确认替换为自定义对话框（分组列出将丢弃的子仓/普通文件）。
				// 确认语义不变：确认后执行原丢弃逻辑，取消则不动作。按钮文案仍按原始
				// changedFiles 的去重路径数计算（与原 MessageBox 一致，含目录条目）。
				DiscardChangesWindow discardChangesWindow = new DiscardChangesWindow(hashSet2.ToArray(), hashSet.ToArray(), CreateButtonTitle(changedFiles));
				if (discardChangesWindow.ShowDialog().GetValueOrDefault())
				{
					DiscardFiles(commitUserControl, repositoryUserControl, hashSet2.ToArray(), hashSet.ToArray());
				}
			}
			else if (hashSet.Count > 0)
			{
				new DiscardSubmoduleChangesCommand().Execute(commitUserControl, repositoryUserControl, hashSet.ToArray());
			}
		}

		private void DiscardFiles(CommitUserControl commitUserControl, RepositoryUserControl repositoryUserControl, ChangedFile[] changedFiles, Submodule[] submodules)
		{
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
			RepositoryStatus repositoryStatus = repositoryUserControl.RepositoryStatus;
			if (repositoryStatus == null || commitUserControl.StageJob != null)
			{
				return;
			}
			bool showIgnoredFiles = commitUserControl.ShowIgnoredFiles;
			// An unborn branch has no base for a stash. Offer a deliberate opt-out.
			bool noHead = ForkPlusSettings.Default.UndoRedoEnabled && !repositoryData.References.HeadSha.HasValue;
			if (noHead && !new MessageBoxWindow(Translate("Discard Changes"),
				Translate("This branch has no commits. Discard without an undo snapshot?"),
				Translate("Discard"), Translate("Cancel"), showCancelButton: true)
				.WithTargets(changedFiles.Select(x => x.Path).Concat(submodules.Select(x => x.Path)).ToArray())
				.AsDestructive().ShowDialog().GetValueOrDefault()) return;
			void Unlock(GitCommandError error)
			{
				commitUserControl.Dispatcher.Post(() =>
				{
					commitUserControl.StageJob = null;
					commitUserControl.RefreshStageControls();
					commitUserControl.UpdateCommitSection(updateWarningMessage: false);
					if (error != null) new ErrorWindow(repositoryUserControl, error).ShowDialog();
				});
			}
			// v3.4.0 Layer 2：discard 走 AddUndoable，操作前抓工作区快照（stash create），
			// Undo 时 stash apply --index 恢复被丢弃的变更
			commitUserControl.StageJob = repositoryUserControl.AddUndoable(Translate("Discard Changes"), delegate(JobMonitor monitor)
			{
				GitCommandResult discardResult = new DiscardFileChangesGitCommand().Execute(gitModule, changedFiles.ToArray(), monitor);
			if (!discardResult.Succeeded)
			{
				commitUserControl.Dispatcher.Post(delegate
				{
					// v3.10.2 修复：StageJob 重置与 UI 解锁必须无条件执行（与 ToggleFileStageCommand 同因）。
					commitUserControl.StageJob = null;
					commitUserControl.RefreshStageControls();
					commitUserControl.UpdateCommitSection(updateWarningMessage: false);
					if (monitor.IsCanceled)
					{
						SubDomain subdomains = SubDomain.Status;
						repositoryUserControl.InvalidateAndRefresh(subdomains, null, RepositoryViewMode.CommitViewMode);
					}
					else
					{
						new ErrorWindow(repositoryUserControl, discardResult.Error).ShowDialog();
					}
				});
			}
			else
			{
				string[] array = changedFiles.Map((ChangedFile x) => x.Path);
				if (ExceedLength(array))
				{
					commitUserControl.Dispatcher.Post(delegate
					{
						commitUserControl.StageJob = null;
						commitUserControl.RefreshStageControls();
						commitUserControl.UpdateCommitSection(updateWarningMessage: false);
						SubDomain subdomains = SubDomain.Status;
						repositoryUserControl.InvalidateAndRefresh(subdomains, null, RepositoryViewMode.CommitViewMode);
					});
				}
				else
				{
					GitCommandResult<RepositoryStatus> refreshFileResponse = new RefreshFileStatusCommand().Execute(gitModule, repositoryData, repositoryStatus, array, showIgnoredFiles, monitor);
					commitUserControl.Dispatcher.Post(delegate
					{
						commitUserControl.StageJob = null;
						commitUserControl.RefreshStageControls();
						commitUserControl.UpdateCommitSection(updateWarningMessage: false);
						if (monitor.IsCanceled || !refreshFileResponse.Succeeded)
						{
							if (!monitor.IsCanceled && !refreshFileResponse.Succeeded)
							{
								new ErrorWindow(repositoryUserControl, refreshFileResponse.Error).ShowDialog();
							}
							SubDomain subdomains2 = SubDomain.Status;
							repositoryUserControl.InvalidateAndRefresh(subdomains2, null, RepositoryViewMode.CommitViewMode);
							if (!monitor.IsCanceled)
							{
								new DiscardSubmoduleChangesCommand().Execute(commitUserControl, repositoryUserControl, submodules);
							}
						}
						else
					{
						// v4.0.1 修复：丢弃 .gitignore 后忽略规则变化会影响其他文件的
						// untracked/ignored 状态；增量刷新（RefreshFileStatusCommand 只
						// 刷新被丢弃路径）会让未暂存区残留过期条目，因此丢弃集合里
						// 含 .gitignore 时改为全量刷新 Status。
						if (MayChangeIgnoreRules(array))
						{
							SubDomain subdomains3 = SubDomain.Status;
							repositoryUserControl.InvalidateAndRefresh(subdomains3, null, RepositoryViewMode.CommitViewMode);
						}
						else
						{
							repositoryUserControl.UpdateRepositoryStatus(refreshFileResponse.Result);
						}
						new DiscardSubmoduleChangesCommand().Execute(commitUserControl, repositoryUserControl, submodules);
					}
					});
				}
			}
				return discardResult;
			}, JobFlags.SaveToLog | JobFlags.ShowOnToolbar, onSnapshotFailure: noHead ? null : Unlock,
				onCancelled: () => Unlock(null));
			commitUserControl.RefreshStageControls();
			commitUserControl.UpdateCommitSection(updateWarningMessage: false);
		}

		private static string CreateButtonTitle(ChangedFile[] changedFiles)
		{
			HashSet<string> hashSet = new HashSet<string>();
			for (int i = 0; i < changedFiles.Length; i++)
			{
				hashSet.Add(changedFiles[i].Path);
			}
			if (hashSet.Count <= 1)
			{
				return Translate("Discard");
			}
			return string.Format(Translate("Discard Changes in {0} Files"), hashSet.Count);
		}

		private static bool ExceedLength(string[] paths)
		{
			int num = 0;
			foreach (string text in paths)
			{
				num += text.Length + 1;
				if (num > Consts.Env.ArgumentLengthLimit)
				{
					return true;
				}
			}
			return false;
		}

		// v4.0.1：判断丢弃集合是否包含 .gitignore（仓库根或任意子目录）。
		// 丢弃 .gitignore 会改变忽略规则，间接影响其他文件的 untracked/ignored 状态。
		private static bool MayChangeIgnoreRules(string[] paths)
		{
			foreach (string path in paths)
			{
				string normalizedPath = PathHelper.NormalizeUnix(path);
				if (normalizedPath == ".gitignore" || normalizedPath.EndsWith("/.gitignore"))
				{
					return true;
				}
			}
			return false;
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
