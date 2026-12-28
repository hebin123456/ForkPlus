using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	// WS2.1 删除本地分支安全预览：统计只在该分支、不在任何其他本地/远程分支的提交数。
	// 命令：rev-list --count <branch> --not --exclude=<branchName> --branches --remotes
	// 注意：--branches/--remotes 的 --exclude 匹配的是去掉 refs/heads//refs/remotes/ 前缀的
	// 短名（传 full ref 不生效，探针实证返回恒为 0），因此从 full ref 推导短名作 exclude。
	public class GetBranchUniqueCommitsGitCommand
	{
		// Positives are the complete selection. Negate only refs that survive deletion:
		// two selected branches can share a commit that neither owns individually.
		internal static async Task<(int Count, string Preview)> SelectionAsync(string path, string[] refs,
			string[] removedRemotes, bool preview, CancellationToken token)
		{
			if (refs.Length == 0 || refs.Any(r => !r.StartsWith("refs/heads/", StringComparison.Ordinal)))
				throw new ArgumentException(nameof(refs));
			var command = preview ? new GitCommand("log", "--no-show-signature", "--no-notes", "--format=%h %s", "-z", "-30")
				: new GitCommand("rev-list", "--count");
			command.AddRange(refs);
			command.Add("--not");
			foreach (string name in refs) command.Add("--exclude=" + name["refs/heads/".Length..]);
			command.Add("--branches");
			if (removedRemotes.Length > 0)
			{
				var removed = new HashSet<string>(removedRemotes, StringComparer.Ordinal);
				// origin/HEAD is usually a symbolic alias. Once its target is removed it
				// no longer protects a commit. Independent refs at the same SHA still do.
				var aliases = new GitCommand("for-each-ref", "--format=%(symref)%09%(refname)", "refs/remotes/");
				if (await WorkspaceScanner.ReadAsync(path, aliases, field =>
				{
					int tab = field.IndexOf('\t');
					if (tab > 0 && removed.Contains(field[..tab].ToString()))
						removed.Add(field[(tab + 1)..].ToString());
				}, token, legacyLines: true) != 0)
					throw new IOException("Remote branch preview failed");
				foreach (string name in removed)
					if (name.StartsWith("refs/remotes/", StringComparison.Ordinal))
						command.Add("--exclude=" + name["refs/remotes/".Length..]);
			}
			command.Add("--remotes", "--");
			var lines = new List<string>();
			if (await WorkspaceScanner.ReadAsync(path, command, line => lines.Add(line.ToString()), token, legacyLines: !preview) != 0)
				throw new IOException("Branch preview failed");
			return preview ? (lines.Count, string.Join("\n", lines)) : (int.Parse(lines.Single()), null);
		}

		public GitCommandResult<int> Execute(GitModule gitModule, string branchFullRef)
		{
			string branchName = branchFullRef;
			if (branchName != null && branchName.StartsWith("refs/heads/", StringComparison.Ordinal))
			{
				branchName = branchName.Substring("refs/heads/".Length);
			}
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command("rev-list", "--count", branchFullRef, "--not", "--exclude=" + branchName, "--branches", "--remotes").Execute();
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<int>.Failure(gitRequestResult.ToGitCommandError());
			}
			string text = gitRequestResult.Stdout.Trim();
			if (int.TryParse(text, out var result))
			{
				return GitCommandResult<int>.Success(result);
			}
			return GitCommandResult<int>.Failure(new GitCommandError.ParseError("Cannot parse '" + text + "'"));
		}
	}
}
