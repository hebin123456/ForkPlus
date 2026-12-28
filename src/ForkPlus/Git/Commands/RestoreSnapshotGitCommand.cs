using System;
using System.IO;
using System.Linq;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Undo;

namespace ForkPlus.Git.Commands
{
	/// <summary>Restore the original HEAD mode, commit, index and working files in that order.</summary>
	public class RestoreSnapshotGitCommand
	{
		private static GitCommandResult Validate(GitModule gitModule, UndoEntry target, UndoEntry current)
		{
			if (gitModule == null || target?.HeadSha == null || !Sha.TryParse(target.HeadSha, out _))
				return GitCommandResult.Failure(new GitCommandError.GenericError("Invalid undo target"));
			var git = new GitRequest(gitModule);
			var head = git.Command("cat-file", "-e", target.HeadSha + "^{commit}").Execute(silent: true);
			if (!head.Success) return GitCommandResult.Failure(head.ToGitCommandError());
			if (!string.IsNullOrEmpty(target.CurrentBranchName))
			{
				// Never let checkout guess a remote branch or interpret a deleted branch as a file.
				var branch = git.Command("show-ref", "--verify", ("refs/heads/" + target.CurrentBranchName).EscapeQuotes().Quotify()).Execute(silent: true);
				if (!branch.Success) return GitCommandResult.Failure(branch.ToGitCommandError());
				if (target.CurrentBranchName != current.CurrentBranchName &&
					!branch.Stdout.StartsWith(target.HeadSha + " ", StringComparison.Ordinal))
					return GitCommandResult.Failure(new GitCommandError.GenericError("The target branch changed after the snapshot."));
			}
			if (!string.IsNullOrEmpty(target.PreOperationStashSha))
			{
				var stash = target.PreOperationStashSha;
				if (!Sha.TryParse(stash, out _)) return GitCommandResult.Failure(new GitCommandError.GenericError("Invalid undo snapshot"));
				var parents = git.Command("rev-parse", stash + "^1", stash + "^2").Execute(silent: true);
				if (!parents.Success) return GitCommandResult.Failure(parents.ToGitCommandError());
				if (!parents.Stdout.StartsWith(target.HeadSha, StringComparison.Ordinal))
					return GitCommandResult.Failure(new GitCommandError.GenericError("Undo snapshot does not match HEAD"));
			}
			return GitCommandResult.Success();
		}

		internal static GitCommandResult<bool> IsDirty(GitModule module)
		{
			// Ignore status.showUntrackedFiles=no, including when checking after an auto-stash.
			var status = new GitRequest(module).Command(new GitCommand(ReliableGitFlags.Prefix,
				"status", "--porcelain", "--untracked-files=normal")).Execute(silent: true);
			return status.Success ? GitCommandResult<bool>.Success(!string.IsNullOrEmpty(status.Stdout))
				: GitCommandResult<bool>.Failure(status.ToGitCommandError());
		}

		internal static GitCommandResult Changed() => GitCommandResult.Failure(new GitCommandError.GenericError(
			PreferencesLocalization.Current("History changed. Refresh and check HEAD before restoring.")));

		private static GitCommandResult CheckOperation(GitModule module)
		{
			string dir = module.GitDir();
			string[] states = ["MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "rebase-merge", "rebase-apply", "sequencer", "BISECT_START"];
			if (states.Any(state => Path.Exists(Path.Combine(dir, state))))
				return GitCommandResult.Failure(new GitCommandError.GenericError(
					PreferencesLocalization.Current("Finish or abort the current Git operation first.")));
			return GitCommandResult.Success();
		}

		// Pin the commit itself. A later checkout or a shifted reflog cannot redirect recovery.
		internal static GitCommandResult CreateRecoveryBranch(GitModule module, string sha, string name, JobMonitor monitor)
		{
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			if (!ReflogEntry.ValidSha(sha)) return Changed();
			if (string.IsNullOrWhiteSpace(name) || name.StartsWith('-') || name.Contains('"') ||
				name.Contains('\\') || name.Any(char.IsControl) || name == "HEAD" ||
				!new GitRequest(module).Command("check-ref-format", ("refs/heads/" + name).Quotify()).Execute(silent: true).Success)
				return GitCommandResult.Failure(new GitCommandError.GenericError(PreferencesLocalization.Current("Invalid branch name")));
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			// git branch without -f refuses existing refs atomically and does not touch the index.
			return new CreateNewBranchGitCommand().Execute(module, name, false, new SymbolicReference(sha), monitor);
		}

		internal static GitCommandResult Jump(GitModule module, UndoEntry expected, ReflogEntry target, JobMonitor monitor)
		{
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			if (expected == null || target == null || target.Index < 0 || !ReflogEntry.ValidSha(target.Sha) ||
				expected.HeadSha == target.Sha) return Changed();
			var valid = CheckOperation(module);
			if (!valid.Succeeded) return valid;
			var dirty = IsDirty(module);
			if (!dirty.Succeeded) return dirty.ToGitCommandResult();
			if (dirty.Result) return GitCommandResult.Failure(new GitCommandError.GenericError(
				PreferencesLocalization.Current("Commit or stash all changes, including untracked files, before jumping.")));
			var git = new GitRequest(module);
			var selector = git.Command("rev-parse", "--verify", $"HEAD@{{{target.Index}}}").Execute(silent: true);
			if (!selector.Success || selector.Stdout.Trim() != target.Sha) return Changed();
			var position = SnapshotGitCommand.Position(module, expected.OperationName);
			if (!position.Succeeded) return position.ToGitCommandResult();
			if (!expected.SamePosition(position.Result)) return Changed();
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			var reset = git.Command(new GitCommand(ReliableGitFlags.Prefix, "reset", "--keep", target.Sha)).Execute(monitor);
			return reset.Success ? GitCommandResult.Success() : GitCommandResult.Failure(reset.ToGitCommandError());
		}

		// The job holds the history gate. Recheck after any UI confirmations.
		// Keep the original history in place until all local steps have succeeded.
		internal GitCommandResult RestoreHistory(GitModule module, UndoRedoStack history, UndoEntry target,
			UndoEntry expected, bool stashFirst, JobMonitor monitor)
		{
			if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			if (!history.Matches(expected) || (!history.AvailableUndos.Contains(target) && !history.RedoHistory.Contains(target)))
				return Changed();
			var operation = CheckOperation(module);
			if (!operation.Succeeded) return operation;
			var valid = Validate(module, target, expected);
			if (!valid.Succeeded) return valid;
			var position = SnapshotGitCommand.Position(module, target.OperationName);
			if (!position.Succeeded) return position.ToGitCommandResult();
			var current = position.Result;
			if (current.HeadSha != expected.HeadSha || current.CurrentBranchName != expected.CurrentBranchName)
				return GitCommandResult.Failure(new GitCommandError.GenericError("HEAD changed while waiting for confirmation"));

			if (stashFirst)
			{
				var git = new GitRequest(module);
				var previous = git.Command("rev-parse", "--verify", "-q", "refs/stash").Execute(silent: true);
				if (previous.ExitCode != 0 && previous.ExitCode != 1)
					return GitCommandResult.Failure(previous.ToGitCommandError());
				var message = PreferencesLocalization.FormatCurrent("Auto-stash before {0}", expected.OperationName);
				var saved = git.Command(new GitCommand(ReliableGitFlags.Prefix, "stash", "push", "--include-untracked",
					"--message", message.EscapeQuotes().Quotify())).Execute(monitor);
				if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
				if (!saved.Success) return GitCommandResult.Failure(saved.ToGitCommandError());
				var after = git.Command("rev-parse", "--verify", "refs/stash").Execute(silent: true);
				if (!after.Success) return GitCommandResult.Failure(after.ToGitCommandError());
				if (after.Stdout == previous.Stdout)
					return GitCommandResult.Failure(new GitCommandError.GenericError("Could not verify the new stash"));
				current = new UndoEntry(current.HeadSha, current.CurrentBranchName, target.OperationName,
					current.TimestampUtc, after.Stdout.Trim());
			}

			// A failed status query or remaining files must not be treated as clean.
			var dirty = IsDirty(module);
			if (!dirty.Succeeded) return dirty.ToGitCommandResult();
			if (dirty.Result)
				return GitCommandResult.Failure(new GitCommandError.GenericError("Working tree changed before restore"));
			var result = Execute(module, target, monitor, current);
			if (result.Succeeded) history.CommitRestore(target, current);
			return result;
		}

		public GitCommandResult Execute(GitModule gitModule, UndoEntry target, JobMonitor monitor) =>
			Execute(gitModule, target, monitor, null);

		private GitCommandResult Execute(GitModule gitModule, UndoEntry target, JobMonitor monitor, UndoEntry expected)
		{
			if (monitor?.IsCanceled == true) return GitCommandResult.Failure(new GitCommandError.Cancelled());
			if (gitModule == null || target == null)
				return GitCommandResult.Failure(new GitCommandError.GenericError("Invalid undo target"));
			var position = SnapshotGitCommand.Position(gitModule, target.OperationName);
			if (!position.Succeeded) return position.ToGitCommandResult();
			var current = position.Result;
			if (expected != null && !expected.SamePosition(current)) return Changed();
			var valid = Validate(gitModule, target, current);
			if (!valid.Succeeded) return valid;
			var git = new GitRequest(gitModule);
			GitCommandResult Run(params string[] arguments)
			{
				if (monitor?.IsCanceled == true) return GitCommandResult.Failure(new GitCommandError.Cancelled());
				var result = git.Command(new GitCommand(ReliableGitFlags.Prefix, arguments)).Execute(monitor);
				if (monitor?.IsCanceled == true) return GitCommandResult.Failure(new GitCommandError.Cancelled());
				return result.Success ? GitCommandResult.Success() : GitCommandResult.Failure(result.ToGitCommandError());
			}

			if (string.IsNullOrEmpty(target.CurrentBranchName))
			{
				if (!string.IsNullOrEmpty(current.CurrentBranchName) || current.HeadSha != target.HeadSha)
				{
					var detach = Run("checkout", "--detach", target.HeadSha);
					if (!detach.Succeeded) return detach;
				}
			}
			else
			{
				if (current.CurrentBranchName != target.CurrentBranchName)
				{
					monitor?.Update(0, PreferencesLocalization.FormatCurrent("Checking out '{0}'...", target.CurrentBranchName));
					var checkout = Run("checkout", "--no-guess", target.CurrentBranchName.EscapeQuotes().Quotify(), "--");
					if (!checkout.Succeeded) return checkout;
					position = SnapshotGitCommand.Position(gitModule, target.OperationName);
					if (!position.Succeeded) return position.ToGitCommandResult();
					current = position.Result;
					if (current.CurrentBranchName != target.CurrentBranchName || current.HeadSha != target.HeadSha)
						return GitCommandResult.Failure(new GitCommandError.GenericError("Unexpected branch after checkout"));
				}
				if (current.HeadSha != target.HeadSha)
				{
					monitor?.Update(0.5, PreferencesLocalization.FormatCurrent("Resetting HEAD to {0}...", target.HeadSha[..7]));
					var reset = Run("reset", "--keep", target.HeadSha);
					if (!reset.Succeeded) return reset;
				}
			}

			if (!string.IsNullOrEmpty(target.PreOperationStashSha))
			{
				monitor?.Update(0.8, PreferencesLocalization.FormatCurrent("Restoring working tree..."));
				var apply = Run("stash", "apply", "--index", target.PreOperationStashSha);
				if (!apply.Succeeded) return apply;
			}
			monitor?.Success(PreferencesLocalization.Current("snapshot restored"));
			return GitCommandResult.Success();
		}
	}
}
