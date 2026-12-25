using System;
using System.Collections.Generic;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Threading;

namespace ForkPlus.UI.Commands
{
	public class RefreshFileStatusCommand
	{
		public void Execute(CommitUserControl commitUserControl, RepositoryUserControl repositoryUserControl, string[] pathsToRefresh)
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
			RepositoryStatus oldRepositoryStatus = repositoryUserControl.RepositoryStatus;
			if (oldRepositoryStatus == null || pathsToRefresh.Length == 0)
			{
				return;
			}
			bool showIgnored = commitUserControl.ShowIgnoredFiles;
			repositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("Refresh working directory"), delegate(JobMonitor monitor)
			{
				GitCommandResult<RepositoryStatus> response = Execute(gitModule, repositoryData, oldRepositoryStatus, pathsToRefresh, showIgnored, monitor);
				repositoryUserControl.Dispatcher.Post(delegate
				{
					if (repositoryUserControl.GitModule != gitModule || monitor.IsCanceled)
						return;
					if (repositoryUserControl.RepositoryStatus != oldRepositoryStatus || commitUserControl.ShowIgnoredFiles != showIgnored)
					{
						repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
						return;
					}
					if (!response.Succeeded)
					{
						new ErrorWindow(repositoryUserControl, response.Error).ShowDialog();
						SubDomain subdomains = SubDomain.Status;
						repositoryUserControl.InvalidateAndRefresh(subdomains, null, RepositoryViewMode.CommitViewMode);
					}
					else
					{
						repositoryUserControl.UpdateRepositoryStatus(response.Result);
					}
				});
			}, JobFlags.Hidden, showMessageWhenDone: false);
		}

		public GitCommandResult<RepositoryStatus> Execute(GitModule gitModule, RepositoryData repositoryData, RepositoryStatus repositoryStatus, string[] pathsToRefresh, bool showIgnoredFiles, JobMonitor monitor)
		{
			if (pathsToRefresh.Length == 0)
			{
				return GitCommandResult<RepositoryStatus>.Success(repositoryStatus);
			}
			GitCommandResult<ChangedFilesCollection> gitCommandResult = new GetChangedFilesGitCommand().Execute(gitModule, pathsToRefresh, repositoryData.Submodules.Items, showIgnoredFiles);
			if (!gitCommandResult.Succeeded)
			{
				return GitCommandResult<RepositoryStatus>.Failure(gitCommandResult.Error);
			}
			ChangedFilesCollection result = gitCommandResult.Result;
			Consolidate(repositoryStatus.ChangedFiles, pathsToRefresh, result.ChangedFiles, out var resultChangedFiles, out var resultChangedFilesCount, monitor);
			return GitCommandResult<RepositoryStatus>.Success(new RepositoryStatus(repositoryStatus.RepositoryState, resultChangedFilesCount, resultChangedFiles));
		}

		private static void Consolidate(ChangedFile[] old, string[] requestedPaths, ChangedFile[] refreshed, out ChangedFile[] resultChangedFiles, out int resultChangedFilesCount, JobMonitor monitor)
		{
			var requested = new HashSet<string>(requestedPaths, StringComparer.Ordinal);
			var merged = ChangedFilesCollection.MergeSorted(old, refreshed, file => !requested.Contains(file.Path));
			resultChangedFiles = merged.ChangedFiles;
			resultChangedFilesCount = merged.FilesCount;
			monitor.AppendOutputLine($"Refreshed {requested.Count} paths, {merged.FilesCount} changed files");
		}
	}
}
