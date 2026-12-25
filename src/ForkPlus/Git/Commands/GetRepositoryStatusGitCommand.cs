using System;
using System.Collections.Generic;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class GetRepositoryStatusGitCommand
	{
		public GitCommandResult<RepositoryStatus> Execute(GitModule gitModule, Submodule[] submodules, RepositoryStatus oldRepositoryStatus, bool excludeUntrackedFiles, bool includeIgnoredFiles, SubDomain subdomainsToReload, JobMonitor cancellationToken)
		{
			Benchmarker benchmarker = new Benchmarker("GetRepositoryStatusGitCommand");
			bool reuseUntracked = oldRepositoryStatus != null && !excludeUntrackedFiles &&
				(subdomainsToReload & SubDomain.UntrackedChangedFiles) == 0;
			var read = new GetChangedFilesGitCommand().Execute(gitModule, submodules, excludeUntrackedFiles || reuseUntracked, includeIgnoredFiles);
			if (!read.Succeeded)
				return GitCommandResult<RepositoryStatus>.Failure(read.Error);
			if (cancellationToken.IsCanceled)
				return GitCommandResult<RepositoryStatus>.Failure(new GitCommandError.Cancelled());

			var changes = reuseUntracked
				? ChangedFilesCollection.MergeSorted(oldRepositoryStatus.ChangedFiles, read.Result.ChangedFiles,
					file => !file.Tracked && (includeIgnoredFiles || file.ChangeType != ChangeType.Ignored))
				: read.Result;
			RepositoryState repositoryState;
			if (oldRepositoryStatus == null || (subdomainsToReload & SubDomain.State) != 0)
			{
				GitCommandResult<RepositoryState> gitCommandResult3 = new GetRepositoryStateGitCommand().Execute(gitModule, changes.ChangedFiles);
				if (!gitCommandResult3.Succeeded)
				{
					return GitCommandResult<RepositoryStatus>.Failure(gitCommandResult3.Error);
				}
				repositoryState = gitCommandResult3.Result;
			}
			else
			{
				repositoryState = oldRepositoryStatus.RepositoryState;
			}
			if (cancellationToken.IsCanceled)
			{
				return GitCommandResult<RepositoryStatus>.Failure(new GitCommandError.Cancelled());
			}
			RepositoryStatus result2 = new RepositoryStatus(repositoryState, changes.FilesCount, changes.ChangedFiles);
			benchmarker.ReportElapsed();
			return GitCommandResult<RepositoryStatus>.Success(result2);
		}

		private static bool ChangedFilesAreEqual(ChangedFilesCollection current, ChangedFile[] oldChangedFiles, int oldChangedFilesCount)
		{
			if (current.FilesCount != oldChangedFilesCount)
			{
				Log.Debug("Detected changed changed files.");
				return false;
			}
			if (current.ChangedFiles.Length != oldChangedFiles.Length)
			{
				Log.Debug("Detected changed changed files.");
				return false;
			}
			for (int i = 0; i < current.ChangedFiles.Length; i++)
			{
				if (!current.ChangedFiles[i].ChangedFileEquals(oldChangedFiles[i]))
				{
					Log.Debug("Detected changed changed file.");
					return false;
				}
			}
			return true;
		}

		private static bool RepositoryStatesAreEqual(RepositoryState repositoryState, RepositoryState oldRepositoryState)
		{
			if (repositoryState is RepositoryState.OK && oldRepositoryState is RepositoryState.OK)
			{
				return true;
			}
			if (repositoryState is RepositoryState.MergeInProgress mergeInProgress && oldRepositoryState is RepositoryState.MergeInProgress mergeInProgress2)
			{
				if (mergeInProgress.Local.ReferenceEquals(mergeInProgress2.Local) && mergeInProgress.Remote.ReferenceEquals(mergeInProgress2.Remote))
				{
					return UnmergedFilesAreEqual(mergeInProgress.UnmergedFiles, mergeInProgress2.UnmergedFiles);
				}
				return false;
			}
			if (repositoryState is RepositoryState.CherryPickInProgress cherryPickInProgress && oldRepositoryState is RepositoryState.CherryPickInProgress cherryPickInProgress2)
			{
				if (UnmergedFilesAreEqual(cherryPickInProgress.UnmergedFiles, cherryPickInProgress2.UnmergedFiles) && cherryPickInProgress.Head.ReferenceEquals(cherryPickInProgress2.Head))
				{
					return cherryPickInProgress.CherryPickHead.ReferenceEquals(cherryPickInProgress2.CherryPickHead);
				}
				return false;
			}
			if (repositoryState is RepositoryState.RevertInProgress revertInProgress && oldRepositoryState is RepositoryState.RevertInProgress revertInProgress2)
			{
				if (revertInProgress.RevertHead == revertInProgress2.RevertHead)
				{
					return UnmergedFilesAreEqual(revertInProgress.UnmergedFiles, revertInProgress2.UnmergedFiles);
				}
				return false;
			}
			if (repositoryState is RepositoryState.RebaseInProgress rebaseInProgress && oldRepositoryState is RepositoryState.RebaseInProgress rebaseInProgress2)
			{
				if (rebaseInProgress.Local.ReferenceEquals(rebaseInProgress2.Local) && rebaseInProgress.Remote.ReferenceEquals(rebaseInProgress2.Remote) && rebaseInProgress.Done == rebaseInProgress2.Done && rebaseInProgress.Total == rebaseInProgress2.Total)
				{
					return UnmergedFilesAreEqual(rebaseInProgress.UnmergedFiles, rebaseInProgress2.UnmergedFiles);
				}
				return false;
			}
			if (repositoryState is RepositoryState.SquashInProgress squashInProgress && oldRepositoryState is RepositoryState.SquashInProgress squashInProgress2)
			{
				return UnmergedFilesAreEqual(squashInProgress.UnmergedFiles, squashInProgress2.UnmergedFiles);
			}
			if (repositoryState is RepositoryState.UnmergedIndex unmergedIndex && oldRepositoryState is RepositoryState.UnmergedIndex unmergedIndex2)
			{
				return UnmergedFilesAreEqual(unmergedIndex.UnmergedFiles, unmergedIndex2.UnmergedFiles);
			}
			return false;
		}

		private static bool UnmergedFilesAreEqual(IReadOnlyList<ChangedFile> current, IReadOnlyList<ChangedFile> old)
		{
			if (current == null)
			{
				if (old == null)
				{
					return true;
				}
				return false;
			}
			if (old == null)
			{
				return false;
			}
			if (current.Count != old.Count)
			{
				Log.Debug("Detected change in unmerged files.");
				return false;
			}
			for (int i = 0; i < current.Count; i++)
			{
				if (!current[i].ChangedFileEquals(old[i]))
				{
					Log.Debug("Detected change in unmerged files.");
					return false;
				}
			}
			return true;
		}
	}
}
