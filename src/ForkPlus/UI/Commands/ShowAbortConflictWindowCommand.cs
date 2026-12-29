using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Commands.LeanBranching;
using ForkPlus.Jobs;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Threading;

namespace ForkPlus.UI.Commands
{
	public class ShowAbortConflictWindowCommand : IForkPlusCommand
	{
		public void Execute(RepositoryUserControl repositoryUserControl)
		{
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			RepositoryStatus repositoryStatus = repositoryUserControl.RepositoryStatus;
			if (repositoryStatus == null)
			{
				return;
			}
			var state = repositoryStatus.RepositoryState;
			string title;
			string action;
			string warning = "Changes made while resolving conflicts will be lost.";
			System.Func<GitModule, GitCommandResult> abort;
			switch (state)
			{
				case RepositoryState.MergeInProgress:
					title = "Do you want to abort the merge?";
					action = "Abort merge";
					abort = new AbortMergeGitCommand().Execute;
					break;
				case RepositoryState.RebaseInProgress:
					title = "Do you want to abort the rebase?";
					warning = "Git will return to the original branch and discard changes made during the rebase.";
					action = "Abort rebase";
					abort = new AbortRebaseGitCommand().Execute;
					break;
				case RepositoryState.CherryPickInProgress:
				case RepositoryState.SequencerInProgress:
					// CHERRY_PICK_HEAD can coexist with a sequencer. reset --merge
					// would leave successful picks from the same sequence on HEAD.
					title = "Do you want to abort cherry-pick?";
					warning = "This cancels the entire cherry-pick, including commits already applied in this sequence.";
					action = "Abort cherry-pick";
					abort = new AbortCherryPickGitCommand().Execute;
					break;
				case RepositoryState.RevertInProgress:
					title = "Do you want to abort revert?";
					action = "Abort revert";
					abort = new AbortRevertGitCommand().Execute;
					break;
				case RepositoryState.AmInProgress:
					title = "Do you want to abort applying patches?";
					action = "Abort AM";
					abort = new AbortAmGitCommand().Execute;
					break;
				case RepositoryState.UnmergedIndex:
					title = "Discard conflict resolutions?";
					action = "Discard changes";
					abort = new AbortMergeGitCommand().Execute;
					break;
				case RepositoryState.SquashInProgress:
					title = "Abort the squash merge?";
					action = "Abort merge";
					abort = new AbortMergeGitCommand().Execute;
					break;
				case RepositoryState.BisectInProgress:
					RepositoryUserControl.Commands.Bisect.Execute(repositoryUserControl, BisectGitCommand.BisectCommand.Reset);
					return;
				default:
					Log.Error($"Abort for repository state '{state?.GetType()}' cannot be handled.");
					return;
			}

			var confirm = new MessageBoxWindow(title, warning, action).AsDestructive();
			if (confirm.ShowDialog() != true || gitModule != repositoryUserControl.GitModule ||
				state.GetType() != repositoryUserControl.RepositoryStatus?.RepositoryState?.GetType())
				return;

			var submodules = repositoryUserControl.SubmodulesToUpdate();
			var result = abort(gitModule);
			if (!result.Succeeded)
			{
				// A failed abort must not erase the user's draft or start a submodule update.
				new ErrorWindow(repositoryUserControl, result.Error).ShowDialog();
				return;
			}
			if (state is RepositoryState.RebaseInProgress && LeanBranching.IsSyncInProgress(gitModule))
				LeanBranching.AbortSync(gitModule);
			gitModule.Settings.DraftMessage = "";
			gitModule.Settings.Save();
			UpdateSubmodulesAndRefresh(repositoryUserControl, submodules,
				SubDomain.Status | SubDomain.Revisions | SubDomain.Head | SubDomain.References);
		}

		private void UpdateSubmodulesAndRefresh(RepositoryUserControl repositoryUserControl, SubmodulesToUpdate submodulesToUpdate, SubDomain subdomainToRefresh)
		{
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			if (submodulesToUpdate.Length == 0)
			{
				repositoryUserControl.InvalidateAndRefresh(subdomainToRefresh);
				return;
			}
			repositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("Updating submodules..."), delegate(JobMonitor monitor)
			{
				GitCommandResult updateSubmodulesResult = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
				repositoryUserControl.Dispatcher.Post(delegate
				{
					repositoryUserControl.InvalidateAndRefresh(subdomainToRefresh);
					if (!updateSubmodulesResult.Succeeded)
					{
						new ErrorWindow(repositoryUserControl, updateSubmodulesResult.Error).ShowDialog();
					}
				});
			});
		}
	}
}
