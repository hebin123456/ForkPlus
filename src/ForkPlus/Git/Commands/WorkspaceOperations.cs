using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	internal static class WorkspaceOperations
	{
		// The gitfile in the new directory must point to this exact missing registration.
		// Never repair a different member of the same shared repository.
		internal static bool CanRepair(string common, string missing, string destination)
		{
			if (string.IsNullOrEmpty(common) || Directory.Exists(missing) || File.Exists(missing)
				|| !Directory.Exists(destination)) return false;
			try
			{
				var dirs = new ReadGitDirectoryGitCommand().Execute(destination);
				if (!dirs.Succeeded || dirs.Result.worktreeGitDir == null) return false;
				string admin = Path.GetFullPath(dirs.Result.worktreeGitDir);
				var equal = WorkspaceScanner.PathComparer;
				if (!equal.Equals(Path.GetDirectoryName(admin), Path.Combine(common, "worktrees")) ||
					!equal.Equals(Path.TrimEndingDirectorySeparator(dirs.Result.commonGitDir), common) ||
					new DirectoryInfo(admin).LinkTarget != null || new FileInfo(Path.Combine(destination, ".git")).LinkTarget != null)
					return false;
				string original = File.ReadAllText(Path.Combine(admin, "gitdir")).TrimEnd('\r', '\n');
				return equal.Equals(Path.GetFullPath(original, admin), Path.Combine(missing, ".git"));
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
		}

		internal static async Task<bool> ChangeWorktreeAsync(string root, WorkspaceEntry selected,
			string destination, string reason, CancellationToken token)
		{
			string common = new WorkspaceEntry(root).ResolveCommonDirectory();
			if (selected.IsMain || selected.IsBare || common == null) return false;
			using var gate = await FetchGate.EnterAsync(common, token);
			var current = (await WorkspaceScanner.WorktreesAsync(root, token))
				.SingleOrDefault(e => WorkspaceScanner.PathComparer.Equals(e.Path, selected.Path));
			if (current == null || current.IsMain || current.IsBare || current.IsLocked != selected.IsLocked ||
				current.LockReason != selected.LockReason || current.IsPrunable != selected.IsPrunable ||
				!WorkspaceScanner.PathComparer.Equals(new WorkspaceEntry(root).ResolveCommonDirectory(), common)) return false;
			GitCommand command;
			if (destination != null)
			{
				if (!CanRepair(common, selected.Path, destination)) return false;
				command = new GitCommand("worktree", "repair", "--", destination);
			}
			else if (selected.IsLocked)
				command = new GitCommand("worktree", "unlock", "--", selected.Path);
			else
			{
				if (current.IsPrunable || !WorkspaceScanner.PathComparer.Equals(current.ResolveCommonDirectory(), common)) return false;
				command = new GitCommand("worktree", "lock");
				if (!string.IsNullOrWhiteSpace(reason)) command.Add("--reason", reason.Trim());
				command.Add("--", selected.Path);
			}
			if ((await WorkspaceFetch.GitAsync(root, command, token, raw: true)).ExitCode != 0) return false;
			var updated = (await WorkspaceScanner.WorktreesAsync(root, token))
				.SingleOrDefault(e => WorkspaceScanner.PathComparer.Equals(e.Path, destination ?? selected.Path));
			return updated != null && (destination != null ? !updated.IsPrunable : updated.IsLocked != selected.IsLocked);
		}

		internal static bool OperationInProgress(string git) =>
			new[] { "rebase-merge", "rebase-apply", "sequencer", "MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "BISECT_START", "index.lock" }
				.Any(marker => Path.Exists(Path.Combine(git, marker)));

		internal sealed record PullPlan(string Common, string Branch, string Commit, string Upstream,
			string Remote, string RemoteRef, string Skip);

		internal static async Task<PullPlan> PlanAsync(WorkspaceEntry entry, CancellationToken token)
		{
			string path = entry.Path;
			var state = await WorkspaceScanner.ReadStatusAsync(entry, token, strict: true);
			PullPlan Skip(string reason) => new(state.CommonDirectory, state.Branch, state.Commit, state.Upstream, null, null, reason);
			if (!state.CanFetch || Directory.Exists(Path.Combine(path, ".mm")) || Directory.Exists(Path.Combine(path, ".repo")))
				return Skip("Repository unavailable");
			if (state.Branch == "(detached)") return Skip("Detached HEAD");
			if (state.Conflicts != 0) return Skip("Conflicts");
			if (state.Changed != 0) return Skip("Local changes");
			if (!state.HasTrackingCounts || string.IsNullOrEmpty(state.Upstream)) return Skip("No upstream");
			if (state.Ahead > 0 && state.Behind > 0) return Skip("History diverged or was rewritten");
			var dirs = new ReadGitDirectoryGitCommand().Execute(path);
			if (!dirs.Succeeded) return Skip("Repository unavailable");
			string git = dirs.Result.worktreeGitDir ?? dirs.Result.commonGitDir;
			if (OperationInProgress(git)) return Skip("Resolve unfinished operations before syncing.");

			var info = await WorkspaceFetch.GitAsync(path, new GitCommand("for-each-ref",
				"--format=%(refname)%00%(objectname)%00%(upstream)%00%(upstream:remotename)%00%(upstream:remoteref)",
				"refs/heads/" + state.Branch), token, raw: true);
			var fields = info.Output.TrimEnd('\r', '\n').Split('\0');
			if (info.ExitCode != 0 || fields.Length != 5 || fields[0] != "refs/heads/" + state.Branch ||
				fields[1] != state.Commit || !fields[2].StartsWith("refs/remotes/", StringComparison.Ordinal) ||
				string.IsNullOrEmpty(fields[3]) || fields[3] == "." || !fields[4].StartsWith("refs/heads/", StringComparison.Ordinal))
				return Skip("No upstream");
			return new(state.CommonDirectory, state.Branch, state.Commit, fields[2], fields[3], fields[4], null);
		}

		// Run under the same per-common-directory gate as Fetch. Pin the merge to a
		// verified object, never merge FETCH_HEAD or a branch chosen by pull config.
		internal static async Task<WorkspaceFetchState> PullAsync(WorkspaceEntry entry, PullPlan plan, CancellationToken token,
			Action<WorkspaceEntry, string, string> detail = null)
		{
			WorkspaceFetchState Skip(string reason)
			{
				detail?.Invoke(entry, reason ?? "Repository changed after preview", null);
				return WorkspaceFetchState.Skipped;
			}
			if (plan.Skip != null) return Skip(plan.Skip);
			var current = await PlanAsync(entry, token);
			if (current != plan) return Skip(current.Skip);
			string path = entry.Path;
			var fetch = await WorkspaceFetch.GitAsync(path, new GitCommand(App.OverrideCredentialHelperBt,
				"fetch", "--quiet", "--no-tags", "--no-prune", "--no-prune-tags", "--no-write-fetch-head",
				"--no-recurse-submodules", "--refmap=", "--", plan.Remote, plan.RemoteRef + ":" + plan.Upstream), token, raw: true);
			if (fetch.ExitCode != 0) return WorkspaceFetch.Classify(fetch.Error);
			var tip = await WorkspaceFetch.GitAsync(path, new GitCommand("rev-parse", "--verify", plan.Upstream + "^{commit}"), token, raw: true);
			string target = tip.Output.Trim();
			if (tip.ExitCode != 0 || target.Length is not (40 or 64) || !target.All(Uri.IsHexDigit))
				return WorkspaceFetchState.Failed;
			current = await PlanAsync(entry, token);
			if (current != plan) return Skip(current.Skip);
			if (target == plan.Commit) return WorkspaceFetchState.Current;
			// One ancestry check distinguishes a fast-forward from a local-only lead.
			var mergeBase = await WorkspaceFetch.GitAsync(path, new GitCommand("merge-base", plan.Commit, target), token, raw: true);
			if (mergeBase.ExitCode != 0) return mergeBase.ExitCode == 1 ? Skip("History diverged or was rewritten") : WorkspaceFetchState.Failed;
			string ancestor = mergeBase.Output.Trim();
			if (ancestor == target) return WorkspaceFetchState.Current;
			if (ancestor != plan.Commit) return Skip("History diverged or was rewritten");
			token.ThrowIfCancellationRequested();
			// Don't interrupt checkout halfway through index/worktree updates when Stop is pressed.
			var merge = await WorkspaceFetch.GitAsync(path, new GitCommand("-c", "submodule.recurse=false",
				"-c", "branch." + plan.Branch + ".mergeOptions=", "merge", "--ff-only", "--no-autostash",
				"--no-overwrite-ignore", "--no-squash", "--no-edit", "--", target), CancellationToken.None, raw: true);
			if (merge.ExitCode == 0) detail?.Invoke(entry, null, target);
			return merge.ExitCode == 0 ? WorkspaceFetchState.Pulled : WorkspaceFetchState.Failed;
		}
	}
}
