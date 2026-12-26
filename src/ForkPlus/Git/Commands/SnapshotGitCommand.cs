using System;
using System.IO;
using System.Linq;
using System.Text;
using ForkPlus.Git.Interaction;
using ForkPlus.Undo;

namespace ForkPlus.Git.Commands
{
	/// <summary>Capture HEAD, index and worktree without changing refs/stash or staging new files.</summary>
	public class SnapshotGitCommand
	{
		internal static GitCommandResult<UndoEntry> Position(GitModule module, string operationName)
		{
			var git = new GitRequest(module);
			var head = git.Command("rev-parse", "--verify", "HEAD^{commit}").Execute(silent: true);
			if (!head.Success) return GitCommandResult<UndoEntry>.Failure(head.ToGitCommandError());
			// --short can disambiguate a tag with the same name as "heads/main".
			var branch = git.Command("symbolic-ref", "-q", "HEAD").Execute(silent: true);
			const string prefix = "refs/heads/";
			if (branch.ExitCode != 1 && (!branch.Success || !branch.Stdout.StartsWith(prefix, StringComparison.Ordinal)))
				return GitCommandResult<UndoEntry>.Failure(branch.ToGitCommandError());
			string name = branch.Success ? branch.Stdout[prefix.Length..].TrimEnd() : null;
			return GitCommandResult<UndoEntry>.Success(new UndoEntry(head.Stdout.Trim(), name, operationName, DateTime.UtcNow));
		}

		public GitCommandResult<UndoEntry> Execute(GitModule gitModule, string operationName = "")
		{
			if (gitModule == null) return GitCommandResult<UndoEntry>.Failure(new ArgumentNullException(nameof(gitModule)));
			var position = Position(gitModule, operationName);
			if (!position.Succeeded) return position;
			var entry = position.Result;
			try
			{
				var git = new GitRequest(gitModule);
				var tracked = git.Command(new GitCommand(ReliableGitFlags.Prefix, "stash", "create")).Execute(silent: true);
				if (!tracked.Success) return GitCommandResult<UndoEntry>.Failure(tracked.ToGitCommandError());
				string stash = tracked.Stdout.Trim();
				var others = git.Command(new GitCommand(ReliableGitFlags.Prefix, "ls-files", "--others", "--exclude-standard", "-z")).Execute(silent: true);
				if (!others.Success) return GitCommandResult<UndoEntry>.Failure(others.ToGitCommandError());
				if (others.Stdout.Length != 0)
				{
					// Git reports nested repositories as directories. Never recurse into them.
					string paths = others.Stdout;
					if (paths.Contains("/\0", StringComparison.Ordinal))
						paths = string.Concat(paths.Split('\0', StringSplitOptions.RemoveEmptyEntries)
							.Where(p => !p.EndsWith('/')).Select(p => p + "\0"));
					if (paths.Length != 0)
					{
						var combined = IncludeUntracked(git, entry.HeadSha, stash, paths);
						if (!combined.Succeeded) return GitCommandResult<UndoEntry>.Failure(combined.Error);
						stash = combined.Result;
					}
				}
				return GitCommandResult<UndoEntry>.Success(new UndoEntry(entry.HeadSha, entry.CurrentBranchName,
					operationName, entry.TimestampUtc, stash.Length == 0 ? null : stash));
			}
			catch (Exception ex) { return GitCommandResult<UndoEntry>.Failure(ex); }
		}

		// "stash create" only accepts a message. Build the same third parent as
		// "stash push -u" using an isolated index so user files and staging stay put.
		private static GitCommandResult<string> IncludeUntracked(GitRequest git, string head, string tracked, string paths)
		{
			var temp = Directory.CreateTempSubdirectory("forkplus-undo-");
			try
			{
				var isolated = git.Env([("GIT_INDEX_FILE", Path.Combine(temp.FullName, "index"))]);
				var add = isolated.Command(new GitCommand(ReliableGitFlags.Prefix, "-c", "core.splitIndex=false",
					"update-index", "--add", "-z", "--stdin")).Stdin(Encoding.UTF8.GetBytes(paths)).Execute(silent: true);
				if (!add.Success) return GitCommandResult<string>.Failure(add.ToGitCommandError());
				var tree = isolated.Command("write-tree").Execute(silent: true);
				if (!tree.Success) return GitCommandResult<string>.Failure(tree.ToGitCommandError());

				// Internal, unreachable commits also work before the user configures an identity.
				var commit = git.Env([("GIT_AUTHOR_NAME", "ForkPlus"), ("GIT_AUTHOR_EMAIL", "undo@localhost"),
					("GIT_COMMITTER_NAME", "ForkPlus"), ("GIT_COMMITTER_EMAIL", "undo@localhost")]);
				var files = commit.Command("commit-tree", tree.Stdout.Trim(), "-m", "untracked").Execute(silent: true);
				if (!files.Success) return GitCommandResult<string>.Failure(files.ToGitCommandError());
				string indexParent = tracked + "^2";
				if (tracked.Length == 0)
				{
					var index = commit.Command("commit-tree", head + "^{tree}", "-p", head, "-m", "index").Execute(silent: true);
					if (!index.Success) return GitCommandResult<string>.Failure(index.ToGitCommandError());
					indexParent = index.Stdout.Trim();
				}
				var worktree = (tracked.Length == 0 ? head : tracked) + "^{tree}";
				var snapshot = commit.Command("commit-tree", worktree, "-p", head, "-p", indexParent,
					"-p", files.Stdout.Trim(), "-m", "ForkPlus-Undo").Execute(silent: true);
				return snapshot.Success ? GitCommandResult<string>.Success(snapshot.Stdout.Trim())
					: GitCommandResult<string>.Failure(snapshot.ToGitCommandError());
			}
			finally { temp.Delete(recursive: true); }
		}
	}
}
