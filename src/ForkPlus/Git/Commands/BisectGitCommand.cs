using System;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class BisectGitCommand
	{
		public enum BisectCommand
		{
			Start,
			Skip,
			Reset,
			Good,
			Bad
		}

		public GitCommandResult Execute(GitModule gitModule, BisectCommand bisectCommand, JobMonitor monitor, string resetWhenFound = null)
		{
			// 修复（2026-09-11，"好和坏可以同时选中"）：git 对"同一提交既标记好又标记坏"的行为是
			// 先落库再报错——bisect start 后首个标记（good 或 bad）HEAD 不动（git 等待另一基准），
			// 此时通知条上点另一个标记 = 同一提交标记好+坏：`git bisect bad` 会先写 refs/bisect/bad、
			// 再以退出码 1 输出 "<sha> was both good and bad"（git 2.34/2.50 实证）；双标记一旦落库，
			// 后续所有 bisect 命令（good/bad/skip）全部卡死在同一个报错上，只有 reset 能救。
			// 通知条的 Good/Bad 按钮先后都可点（"可以同时选中"的入口），这里在执行 good/bad 前
			// 预检：当前 HEAD 已带相反标记时，直接返回 git 同款错误（经 BisectCommand 弹 ErrorWindow
			// 提示"不能同时标记好和坏"），不执行命令——既给出 git 的提示，又不毒化 bisect 会话。
			if (bisectCommand == BisectCommand.Good || bisectCommand == BisectCommand.Bad)
			{
				string oppositeMarkConflict = FindOppositeMarkConflict(gitModule, bisectCommand);
				if (oppositeMarkConflict != null)
				{
					return GitCommandResult.Failure(new GitCommandError.GitError(oppositeMarkConflict, string.Empty));
				}
			}
			var command = new GitCommand("bisect", GetBisectCommandName(bisectCommand));
			if (resetWhenFound != null)
			{
				if (bisectCommand != BisectCommand.Start || resetWhenFound is not ("original" or "found") || !GitWorkflowCommands.Supported)
					return GitCommandResult.Failure(new GitCommandError.GenericError("git bisect --reset-when-found"));
				command.Add("--reset-when-found=" + resetWhenFound);
			}
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(command).ExecuteBt(monitor);
			if (!gitRequestResult.Success)
			{
				return GitCommandResult.Failure(gitRequestResult.ToGitCommandError());
			}
			if (IsFirstBadCommitConclusion(gitRequestResult.Stdout))
			{
				return GitCommandResult.Failure(new GitCommandError.GitError(gitRequestResult.Stdout));
			}
			return GitCommandResult.Success();
		}

		// ==== git 版本兼容口径（v4.0.12，CI bisect E2E 失败根因）====
		// git 2.55.0（2026 起；CI ubuntu-latest 已预装，本地沙箱仍 2.34.1）bisect 收敛输出给
		// 术语加单引号，以下三个判定集中维护两代格式，收敛检测（本类 Execute）、收敛信息窗
		// 分流（BisectCommand）、活动日志着色（GitOutputColorizer）、E2E 测试的收敛轮询/断言
		//（NotificationBarBisectTests）全部共用，杜绝口径再次漂移：
		//   stdout（bisect.c）："&lt;sha&gt; is the first 'bad' commit"（≤2.54 无引号）
		//   BISECT_LOG（builtin/bisect.c）："# first 'bad' commit: [&lt;sha&gt;] &lt;subject&gt;"（≤2.54 无引号）
		// 其余 bisect 输出（"# good:"/"# bad:" 标记行、Bisecting 进度行）两版格式一致，无需兼容。

		/// <summary>判断 git bisect 输出是否为"找到首个坏提交"的收敛结论（两代格式）。</summary>
		public static bool IsFirstBadCommitConclusion(string output)
		{
			return !string.IsNullOrEmpty(output)
				&& (output.Contains("is the first bad commit") || output.Contains("is the first 'bad' commit"));
		}

		/// <summary>判断 BISECT_LOG 文本是否已写入收敛结论行（两代格式）。</summary>
		public static bool LogHasFirstBadCommitConclusion(string logText)
		{
			return !string.IsNullOrEmpty(logText)
				&& (logText.Contains("# first bad commit:") || logText.Contains("# first 'bad' commit:"));
		}

		/// <summary>判断 BISECT_LOG 收敛结论行是否指向指定提交（两代格式，含完整 [sha] 段）。</summary>
		public static bool LogConcludesFirstBadCommitIs(string logText, string sha)
		{
			if (string.IsNullOrEmpty(logText) || string.IsNullOrEmpty(sha))
			{
				return false;
			}
			return logText.Contains("# first bad commit: [" + sha + "]")
				|| logText.Contains("# first 'bad' commit: [" + sha + "]");
		}

		/// <summary>good↔bad 互斥预检：当前 HEAD 是否已带相反的 bisect 标记。
		/// 冲突时返回 git 同款错误文案（"<sha> was both good and bad"，与 git bisect 自身
		/// 报错逐字一致），否则返回 null。git 侧标记形态（builtin bisect）：好 =
		/// refs/bisect/good-&lt;sha&gt;（旧术语 old-），可多个；坏 = refs/bisect/bad（旧术语
		/// new），单个。good/bad 无参调用标记的就是当前检出的提交（= rev-parse HEAD）。
		/// 预检读的是 git 实时状态（refs/bisect/*），不受 UI 刷新滞后影响——UI 侧
		/// RepositoryReferences 是异步刷新的，快速连点时会漏判。</summary>
		private static string FindOppositeMarkConflict(GitModule gitModule, BisectCommand bisectCommand)
		{
			try
			{
				GitRequestResult headResult = new GitRequest(gitModule).Command("rev-parse", "HEAD").Execute(silent: true);
				if (!headResult.Success || !Sha.TryParse(headResult.Stdout.Trim(), out Sha headSha))
				{
					return null;
				}
				GitRequestResult refsResult = new GitRequest(gitModule)
				// 修复（2026-09-11，本预检首版漏判的根因）：GitCommand.Add 拼参数不做引号转义
				//（ArgumentsString 直接空格连接），而预检走 Execute(bool) 重载——该重载用
				// ProcessStartInfo.Arguments 整串，.NET 在 Unix 上按空白（空格/Tab）分词：
				// format 里无论用空格还是裸 tab 分隔字段，都会被拆成 "--format=%(refname)" +
				// 模式 "%(objectname)" 两个参数——git 实际只输出 refname，解析恒取不到第二段、
				// 预检恒漏判（E2E 实证：BISECT_LOG 被写入双标记、refs 输出只有 refname 一列）。
				// 修法对齐库内同路径惯例（GetRecentReferencesGitCommand）：format 整段加引号，
				// 引号内 tab 不参与分词，git 收到单一参数 "%(refname)\t%(objectname)"。
				.Command("for-each-ref", "refs/bisect/", "--format=\"%(refname)\t%(objectname)\"")
				.Execute(silent: true);
			if (!refsResult.Success)
			{
				return null;
			}
			string[] lines = refsResult.Stdout.Split(new char[1] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < lines.Length; i++)
			{
				string[] array = lines[i].Trim().Split('\t');
					if (array.Length != 2 || !Sha.TryParse(array[1], out Sha refSha) || !(refSha == headSha))
					{
						continue;
					}
					bool isGoodMark = array[0].StartsWith("refs/bisect/good-") || array[0].StartsWith("refs/bisect/old-");
					bool isBadMark = array[0] == "refs/bisect/bad" || array[0] == "refs/bisect/new";
					if ((bisectCommand == BisectCommand.Bad && isGoodMark) || (bisectCommand == BisectCommand.Good && isBadMark))
					{
						return headSha.ToString() + " was both good and bad";
					}
				}
				return null;
			}
			catch (Exception)
			{
				// 预检自身异常不拦截（保守放行，交给 git 原有报错路径）
				return null;
			}
		}

		private static string GetBisectCommandName(BisectCommand bisectCommand)
		{
			return bisectCommand switch
			{
				BisectCommand.Start => "start", 
				BisectCommand.Skip => "skip", 
				BisectCommand.Reset => "reset", 
				BisectCommand.Bad => "bad", 
				BisectCommand.Good => "good", 
				_ => throw new Exception(), 
			};
		}
	}
}
