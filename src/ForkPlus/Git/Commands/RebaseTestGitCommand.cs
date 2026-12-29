using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class RebaseTestGitCommand
	{
		public enum TestResult
		{
			Success,
			Conflict,
			Unknown
		}

		public GitCommandResult<TestResult> Execute(GitModule gitModule, Reference src, string dst)
		{
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command("merge-base", src.FullReference, dst).Execute();
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<TestResult>.Success(TestResult.Unknown);
			}
			Sha? sha = Sha.Parse(gitRequestResult.Stdout.Trim());
			return sha.HasValue
				? Preview(gitModule, sha.Value, src, dst, null)
				: GitCommandResult<TestResult>.Success(TestResult.Unknown);
		}

		// The window also needs this merge base to find dependent branches.
		internal GitCommandResult<TestResult> Preview(GitModule gitModule, Sha mergeBase, Reference src, string dst, JobMonitor monitor)
		{
			if (monitor?.IsCanceled == true)
				return GitCommandResult<TestResult>.Success(TestResult.Unknown);
			if (src.Sha == mergeBase)
				return GitCommandResult<TestResult>.Success(TestResult.Success);

			return GitCapabilities.SupportsReplay()
				? ExecuteWithReplay(gitModule, mergeBase, src, dst, monitor)
				: ExecuteWithMergeTree(gitModule, mergeBase, src, dst, monitor);
		}

		/// <summary>git ≥2.44：replay 逐提交精确重放预演。</summary>
		private static GitCommandResult<TestResult> ExecuteWithReplay(GitModule gitModule, Sha mergeBase, Reference src, string dst, JobMonitor monitor)
		{
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command("replay", "--onto", dst, mergeBase.ToString() + ".." + src.Sha).Execute(monitor, appendOutput: false);
			if (!gitRequestResult.Success)
			{
				if (gitRequestResult.Stderr.Trim() == "")
				{
					return GitCommandResult<TestResult>.Success(TestResult.Conflict);
				}
				return GitCommandResult<TestResult>.Failure(gitRequestResult.ToGitCommandError());
			}
			return GitCommandResult<TestResult>.Success(TestResult.Success);
		}

		/// <summary>git &lt;2.44 降级：旧式三参数 merge-tree 模拟把 src 树合到 dst 树
		/// （base=merge-base），stdout 含冲突标记判 Conflict。与 CherryPickTestGitCommand /
		/// RevertTestGitCommand 的检测方案一致（该命令自 git 1.4 时代可用）。</summary>
		private static GitCommandResult<TestResult> ExecuteWithMergeTree(GitModule gitModule, Sha mergeBase, Reference src, string dst, JobMonitor monitor)
		{
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command("merge-tree", mergeBase.ToString(), dst, src.Sha.ToString()).Execute(monitor, appendOutput: false);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<TestResult>.Success(TestResult.Unknown);
			}
			string stdout = gitRequestResult.Stdout;
			if (stdout.Contains("+>>>>>>>") || stdout.Contains("+<<<<<<<")
				|| stdout.Contains("->>>>>>>") || stdout.Contains("-<<<<<<<"))
			{
				return GitCommandResult<TestResult>.Success(TestResult.Conflict);
			}
			return GitCommandResult<TestResult>.Success(TestResult.Success);
		}
	}
}
