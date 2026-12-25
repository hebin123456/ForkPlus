using System;
using System.IO;
using ForkPlus.Git.Interaction;
using ForkPlus.Shell.Interaction;

namespace ForkPlus.Git.Commands
{
	/// <summary>
	/// 执行 <c>git-ai diff &lt;sha&gt; --json</c> 获取单个提交的行级 AI 归属数据。
	/// 用于 Blame 窗口给该提交新增的行打 AI 徽标（agent tool / model）。
	/// git-ai 未安装或该提交无 AI 归属时按需返回空结果，不报错。
	/// </summary>
	public class GetGitAiDiffAttributionGitCommand
	{
		/// <summary>
		/// git-ai diff 超时（毫秒）。单提交归属本应亚秒级完成；超时通常意味着
		/// daemon 冷启动卡住或异常，此时放弃归属（Blame 先正常显示），不再拖住整个 blame 流程。
		/// </summary>
		private const int TimeoutMilliseconds = 15000;

		/// <summary>
		/// 获取指定提交的 AI 归属。命中同一 notes 版本的非空归属时复用结果。
		/// </summary>
		/// <param name="gitModule">仓库模块。</param>
		/// <param name="sha">提交 sha。</param>
		/// <param name="gitAiPath">git-ai 可执行文件路径（App.GitAiPath），null 表示未安装。</param>
		public GitCommandResult<GitAiDiffAttribution> Execute(GitModule gitModule, Sha sha, [Null] string gitAiPath)
		{
			if (gitAiPath == null || !File.Exists(gitAiPath))
			{
				return GitCommandResult<GitAiDiffAttribution>.Success(GitAiDiffAttribution.Empty);
			}
			string shaText = sha.ToString();
			var key = GitAiResultCache.Snapshot(gitModule, gitAiPath, shaText);
			var cached = key == null ? null : GitAiResultCache.GetDiffAttribution(gitModule.Path, key);
			if (cached != null)
			{
				return GitCommandResult<GitAiDiffAttribution>.Success(cached);
			}
			try
			{
				GitRequestResult result = new ShellRequest(gitModule.Path, gitAiPath, new string[3] { "diff", shaText, "--json" }).Execute(TimeoutMilliseconds);
				if (!result.Success)
				{
					return GitCommandResult<GitAiDiffAttribution>.Failure(new GitCommandError.GenericError(
						GetGitAiStatsGitCommand.IsGitProxyForwardingSymptom(result.Stderr)
							? "git-ai proxy" : "git-ai diff failed"));
				}
				if (string.IsNullOrWhiteSpace(result.Stdout))
					throw new FormatException("git-ai diff returned empty output");
				var attribution = GitAiDiffAttribution.Decode(result.Stdout);
				if (key != null && !attribution.IsEmpty)
					GitAiResultCache.PutDiffAttribution(gitModule.Path, key, attribution);
				return GitCommandResult<GitAiDiffAttribution>.Success(attribution);
			}
			catch (Exception ex)
			{
				Log.Error("Failed to get git-ai diff attribution for '" + shaText + "'", ex);
				return GitCommandResult<GitAiDiffAttribution>.Failure(new GitCommandError.GenericError("git-ai diff JSON"));
			}
		}
	}
}
