using System;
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
	public class BisectCommand : IUICommand, IForkPlusCommand
	{
		public static CommandDescriptor[] PublicCommands = new CommandDescriptor[1]
		{
			new CommandDescriptor("Bisect", new Argument[0], delegate(object[] arguments, RepositoryUserControl repositoryUserControl)
			{
				if (repositoryUserControl.GitModule != null)
				{
					RepositoryUserControl.Commands.Bisect.Execute(repositoryUserControl, BisectGitCommand.BisectCommand.Start);
				}
			})
		};

		public string Title => "Bisect";

		public KeyGesture Shortcut => null;

		public KeyGesture SecondaryShortcut => null;

		public void Execute(RepositoryUserControl repositoryUserControl, BisectGitCommand.BisectCommand bisectCommand, string resetWhenFound = null)
		{
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			SubmodulesToUpdate submodulesToUpdate = repositoryUserControl.SubmodulesToUpdate();
			repositoryUserControl.JobQueue.Add(string.Format(Translate("Bisect: {0}"), Translate(GetBisectCommandName(bisectCommand))), delegate(JobMonitor monitor)
			{
				GitCommandResult bisectResult = PerformBisect(gitModule, bisectCommand, submodulesToUpdate, monitor, resetWhenFound);
				repositoryUserControl.Dispatcher.Post(delegate
				{
					if (!bisectResult.Succeeded)
					{
						// 修复（2026-09-10，"二分查找找到首个 bad commit 时弹错误窗"）：
					// git bisect 缩到唯一提交时输出 "<sha> is the first bad commit" 并退出码 0（成功），
					// 但 BisectGitCommand 把它当 Failure 返回（借 ErrorWindow 展示结果）。这会让用户
					// 误以为 bisect 出错（红色错误图标）。这里识别该完成分支，改用 MessageBoxWindow
					// 信息窗展示结果（无错误图标），其余真正的失败仍走 ErrorWindow。
					// 判定走 BisectGitCommand.IsFirstBadCommitConclusion：git ≥2.55 收敛输出给术语
					// 加单引号（"is the first 'bad' commit"），≤2.54 无引号——两代格式都识别，
					// 否则新版 git 上收敛会被误当普通成功、信息窗不弹。
					if (bisectResult.Error is GitCommandError.GitError gitError
						&& !string.IsNullOrEmpty(gitError.FullOutput)
						&& BisectGitCommand.IsFirstBadCommitConclusion(gitError.FullOutput))
						{
							new MessageBoxWindow(Translate("Bisect"), gitError.FullOutput, "OK", showCancelButton: false, showWarningIcon: true).ShowDialog();
						}
						else
						{
							new ErrorWindow(repositoryUserControl, bisectResult.Error).ShowDialog();
						}
					}
					repositoryUserControl.InvalidateAndRefresh(SubDomain.Status | SubDomain.Head | SubDomain.References, new RevisionSelector.Head());
				});
			});
		}

		private static GitCommandResult PerformBisect(GitModule gitModule, BisectGitCommand.BisectCommand bisectCommand, SubmodulesToUpdate submodulesToUpdate, JobMonitor monitor, string resetWhenFound)
		{
			GitCommandResult gitCommandResult = new BisectGitCommand().Execute(gitModule, bisectCommand, monitor, resetWhenFound);
			if (!gitCommandResult.Succeeded)
			{
				return gitCommandResult;
			}
			if (submodulesToUpdate.Length > 0)
			{
				GitCommandResult gitCommandResult2 = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
				if (!gitCommandResult2.Succeeded)
				{
					return gitCommandResult2;
				}
			}
			return gitCommandResult;
		}

		private static string GetBisectCommandName(BisectGitCommand.BisectCommand bisectCommand)
		{
			return bisectCommand switch
			{
				BisectGitCommand.BisectCommand.Start => "start", 
				BisectGitCommand.BisectCommand.Skip => "skip", 
				BisectGitCommand.BisectCommand.Reset => "reset", 
				BisectGitCommand.BisectCommand.Bad => "bad", 
				BisectGitCommand.BisectCommand.Good => "good", 
				_ => throw new Exception(), 
			};
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
