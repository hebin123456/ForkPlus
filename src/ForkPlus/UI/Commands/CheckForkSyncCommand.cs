using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Threading;

namespace ForkPlus.UI.Commands
{
	/// <summary>
	/// 远端同步冲突预检命令：
	/// 1. 用户从二级菜单选择一个远端分支（或回退到本地分支同名）；
	/// 2. 立即弹出 <see cref="ForkSyncCheckWindow"/> 显示"检测中"，避免用户以为没反应；
	/// 3. 通过 JobQueue 后台执行 <see cref="CheckForkSyncStatusGitCommand"/>（含 fetch）；
	/// 4. 检测完成后调 <see cref="ForkSyncCheckWindow.UpdateResult"/> 刷新三态结果。
	/// </summary>
	public class CheckForkSyncCommand : IUICommand, IForkPlusCommand
	{
		public string Title => "Check Remote Sync...";

		public KeyGesture Shortcut => null;

		public KeyGesture SecondaryShortcut => null;

		/// <summary>
		/// 旧入口：默认用本地分支名作为 upstream 目标分支名（fork 工作流约定同名）。
		/// 保留以兼容现有调用点，新代码应优先用 <see cref="Execute(RepositoryUserControl, LocalBranch, RemoteBranch)"/>。
		/// </summary>
		public void Execute(RepositoryUserControl repositoryUserControl, LocalBranch localBranch)
		{
			Execute(repositoryUserControl, localBranch, null);
		}

		/// <summary>
		/// 新入口：用户已从二级菜单选定远端分支 <paramref name="remoteBranch"/>（含远端名与分支名）。
		/// 传 null 时回退到用本地分支名在 upstream 远端查找（旧行为）。
		/// 立即弹框显示"检测中"，后台检测完成后更新结果。
		/// </summary>
		public void Execute(RepositoryUserControl repositoryUserControl, LocalBranch localBranch, RemoteBranch remoteBranch)
		{
			RepositoryData repositoryData = repositoryUserControl?.RepositoryData;
			if (repositoryData?.Remotes?.Items == null || repositoryData.Remotes.Items.Length == 0)
			{
				new MessageBoxWindow("Remote Sync Status", "No remotes configured. Please add an upstream remote first.", "OK", showCancelButton: false, showWarningIcon: true).ShowDialog();
				return;
			}

			// 确定目标远端与目标分支名：优先用用户选定的 remoteBranch，否则回退到 upstream 远端 + 本地分支同名
			Remote upstreamRemote;
			string upstreamBranchName;
			if (remoteBranch != null)
			{
				upstreamRemote = FindRemoteByName(repositoryData.Remotes.Items, remoteBranch.Remote);
				upstreamBranchName = remoteBranch.ShortName;
				if (upstreamRemote == null)
				{
					new MessageBoxWindow("Remote Sync Status", "No remotes configured. Please add an upstream remote first.", "OK", showCancelButton: false, showWarningIcon: true).ShowDialog();
					return;
				}
			}
			else
			{
				upstreamRemote = FindUpstreamRemote(repositoryData.Remotes.Items);
				if (upstreamRemote == null)
				{
					new MessageBoxWindow("Remote Sync Status", "No 'upstream' remote found. Please add a remote named 'upstream' pointing to the main repository.", "OK", showCancelButton: false, showWarningIcon: true).ShowDialog();
					return;
				}
				upstreamBranchName = localBranch?.Name;
			}

			if (localBranch == null)
			{
				localBranch = repositoryData.References.ActiveBranch;
			}
			if (localBranch == null)
			{
				new MessageBoxWindow("Remote Sync Status", "No active branch to check.", "OK", showCancelButton: false, showWarningIcon: true).ShowDialog();
				return;
			}

			// 确保远端分支名非空（remoteBranch 为 null 且 localBranch.Name 为空时）
			if (string.IsNullOrWhiteSpace(upstreamBranchName))
			{
				upstreamBranchName = localBranch.Name;
			}

			GitModule gitModule = repositoryUserControl.GitModule;
			Remote capturedUpstream = upstreamRemote;
			LocalBranch capturedBranch = localBranch;
			string capturedBranchName = upstreamBranchName;

			// 立即弹框显示"检测中"，让用户知道操作已触发，避免以为没反应。
			// 用 ShowDialog（模态）保持交互一致性；JobQueue 在后台线程跑检测，
			// 完成后通过 Dispatcher.Async 回调更新窗口内容（模态窗口不阻塞 Dispatcher 回调）。
			ForkSyncCheckWindow window = new ForkSyncCheckWindow(
				repositoryUserControl, capturedUpstream, capturedBranch, capturedBranchName, null);

			bool finished = false;
			var job = repositoryUserControl.JobQueue.Add(
				PreferencesLocalization.FormatCurrent("Checking remote sync: {0}/{1}", capturedUpstream.Name, capturedBranchName),
				delegate(JobMonitor monitor)
				{
					GitCommandResult<ForkSyncStatus> result;
					try
					{
						result = new CheckForkSyncStatusGitCommand().Execute(
							gitModule, capturedUpstream, capturedBranch, capturedBranchName, monitor);
					}
					catch (System.Exception ex)
					{
						result = GitCommandResult<ForkSyncStatus>.Failure(ex);
					}

					repositoryUserControl.Dispatcher.Post(delegate
					{
						finished = true;
						if (!window.IsVisible) return;
						if (monitor.IsCanceled || gitModule != repositoryUserControl.GitModule ||
							(!result.Succeeded && result.Error is GitCommandError.Cancelled))
						{
							window.Close();
							return;
						}
						if (!result.Succeeded)
						{
							window.Close();
							new ErrorWindow(repositoryUserControl, result.Error).ShowDialog();
							return;
						}
						repositoryUserControl.InvalidateAndRefresh(SubDomain.Revisions | SubDomain.References);
						window.UpdateResult(result.Result);
					});
				}, JobFlags.SaveToLog);

			window.Closed += (_, _) =>
			{
				if (!finished && job.Status != JobStatus.Finished)
					job.Monitor.Cancel();
			};
			window.ShowDialog();
		}

		/// <summary>
		/// 查找 upstream 远端：优先返回名为 "upstream" 的远端；
		/// 若不存在，且只有一个非 origin 远端，也返回它（兼容自定义命名）。
		/// </summary>
		internal static Remote FindUpstreamRemote(Remote[] remotes)
		{
			foreach (Remote r in remotes)
			{
				if (r.Name == "upstream")
				{
					return r;
				}
			}
			// 兼容：没有显式命名为 upstream，但存在多个远端时，挑出第一个非 origin 的
			Remote fallback = null;
			int nonOriginCount = 0;
			foreach (Remote r in remotes)
			{
				if (r.Name != "origin")
				{
					fallback = r;
					nonOriginCount++;
				}
			}
			return nonOriginCount == 1 ? fallback : null;
		}

		/// <summary>按名称精确查找远端（用于二级菜单选定的远端分支反查远端对象）。</summary>
		internal static Remote FindRemoteByName(Remote[] remotes, string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return null;
			}
			foreach (Remote r in remotes)
			{
				if (r.Name == name)
				{
					return r;
				}
			}
			return null;
		}
	}
}
