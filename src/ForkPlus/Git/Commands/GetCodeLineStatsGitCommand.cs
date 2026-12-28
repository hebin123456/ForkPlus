using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	/// <summary>
	/// 代码行数统计命令。spawn tokei（Windows: tokei.exe / Unix: tokei）扫描仓库得到按语言聚合的 code/comments/blanks。
	///
	/// 仅空 ref 表示当前工作区。所有显式引用（包括当前分支和 HEAD）均统计已提交快照。
	/// </summary>
	public class GetCodeLineStatsGitCommand
	{
		/// <summary>tokei 可执行文件名（与 ForkPlus 同目录，由构建期 RestoreTokei 拉取）。
		/// Migration note：原版硬编码 "tokei.exe"（Windows-only）。tokei 上游按平台发布产物：
		/// Windows 是 tokei.exe，Linux/macOS 是无扩展名的 tokei——Unix 下找 "tokei.exe" 恒落空，
		/// 统计页在三平台构建里只有 Windows 能用。按当前平台取名。</summary>
		private static readonly string TokeiExeName = OperatingSystem.IsWindows() ? "tokei.exe" : "tokei";

		/// <summary>单次 tokei 进程执行的超时（毫秒）。大仓库也基本在 10s 内完成。</summary>
		private const int TimeoutMs = 60_000;

		/// <summary>查找 tokei 路径。优先 ForkPlus 同目录（构建期拉取的副本），
		/// 再退化到 PATH（用户系统自装的 tokei，如 cargo install / 系统包管理器）。</summary>
		[Null]
		private static string ResolveTokeiPath()
		{
			return ResolveTokeiPath(App.InstanceDirectory, Environment.GetEnvironmentVariable("PATH"));
		}

		/// <summary>可测重载：instanceDirectory 为 bundled 查找目录（ForkPlus 可执行文件所在目录），
		/// pathEnv 为 PATH 环境变量原始内容（参数注入而非读进程环境，测试无需污染全局）。
		/// Migration note（2026-09-04，"linux版本提示 tokei not found"）：注释一直声称
		/// "再退化到 PATH"但实现从未做——bundled 缺失（旧产物/自建时下载失败）时即使系统
		/// 装了 tokei 也直接报 not found。本轮真正实现 PATH 扫描回退。</summary>
		[Null]
		internal static string ResolveTokeiPath(string instanceDirectory, [Null] string pathEnv)
		{
			try
			{
				string bundled = Path.Combine(instanceDirectory, TokeiExeName);
				if (File.Exists(bundled))
				{
					return bundled;
				}
			}
			catch (Exception ex)
			{
				Log.Error("Failed to resolve bundled tokei path", ex);
			}
			// PATH 回退：逐目录探测 &lt;dir&gt;/tokei(.exe)。Unix 上要求可执行位——
			// PATH 里无执行位的同名文件（如解压丢了权限位）spawn 会 Permission denied，
			// 跳过继续找下一个目录；Windows 无执行位概念，存在即可。
			if (!string.IsNullOrEmpty(pathEnv))
			{
				foreach (string rawDir in pathEnv.Split(Path.PathSeparator))
				{
					string dir = rawDir?.Trim();
					if (string.IsNullOrEmpty(dir))
					{
						continue;
					}
					try
					{
						string candidate = Path.Combine(dir, TokeiExeName);
						if (File.Exists(candidate) && IsExecutableFile(candidate))
						{
							return candidate;
						}
					}
					catch (Exception ex)
					{
						Log.Warn("Failed to probe tokei candidate in PATH dir " + dir, ex);
					}
				}
			}
			return null;
		}

		/// <summary>PATH 候选文件的可执行性检查（bundled 副本不走此检查——
		/// EnsureExecutableBit 会补权限位，PATH 上的是系统装的，不该也没权限去改）。</summary>
		private static bool IsExecutableFile(string path)
		{
			if (OperatingSystem.IsWindows())
			{
				return true;
			}
			try
			{
				return (File.GetUnixFileMode(path) & System.IO.UnixFileMode.UserExecute) != 0;
			}
			catch
			{
				return false;
			}
		}

		/// <summary>Unix 下确保 tokei 有可执行位（best-effort）。
		/// Migration note：MSBuild Copy / tar 打包 / 用户手动解压任何一环都可能丢权限位，
		/// spawn 无执行位的文件会报 Permission denied。Windows 无此概念，直接跳过。
		/// 失败只记日志不阻断——spawn 自身失败时会有更具体的错误返回 UI。</summary>
		private static void EnsureExecutableBit(string tokeiPath)
		{
			if (OperatingSystem.IsWindows())
			{
				return;
			}
			try
			{
				System.IO.UnixFileMode mode = File.GetUnixFileMode(tokeiPath);
				System.IO.UnixFileMode wanted = mode | System.IO.UnixFileMode.UserExecute | System.IO.UnixFileMode.GroupExecute | System.IO.UnixFileMode.OtherExecute;
				if (wanted != mode)
				{
					File.SetUnixFileMode(tokeiPath, wanted);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to ensure execute bit on " + tokeiPath, ex);
			}
		}

		/// <summary>统计当前工作区或指定 ref 的代码行数。</summary>
		/// <param name="gitModule">仓库模块。</param>
		/// <param name="refSpec">目标 ref。null/空表示工作区 snapshot；否则是分支名/tag/sha。</param>
		/// <param name="monitor">可选的 JobMonitor（用于进度/取消）。</param>
		/// <param name="excludePatterns">临时排除的 glob 模式列表（透传给 tokei -e，语义同 .gitignore）。
		/// null 或空则不排除任何内容。不持久化，由 UI 调用方按需传入。</param>
		public GitCommandResult<CodeLineStats> Execute(GitModule gitModule, [Null] string refSpec, [Null] JobMonitor monitor = null, [Null] IList<string> excludePatterns = null)
		{
			string tokeiExe = ResolveTokeiPath();
			if (tokeiExe == null || !File.Exists(tokeiExe))
			{
				// 2026-09-04（"linux版本提示 tokei not found"）：消息带上实际查找位置与自救
				// 指引——旧产物/自建下载失败时 bundled 缺失，用户按提示放一份 tokei 或装到
				// PATH（本轮起 PATH 副本可用）即可恢复，不必重下整个应用。
				return GitCommandResult<CodeLineStats>.Failure(new GitCommandError.GenericError(
					"tokei not found. Searched next to the ForkPlus executable ("
					+ (App.InstanceDirectory ?? "(unknown)")
					+ ") and all PATH directories. Fix: download tokei for your platform from "
					+ "https://github.com/XAMPPRocky/tokei/releases and place '" + TokeiExeName
					+ "' next to the ForkPlus executable, or install tokei on PATH. "
					+ "Code line statistics unavailable."));
			}
			EnsureExecutableBit(tokeiExe);

			return CountSnapshot(gitModule, refSpec, monitor, path => RunTokei(tokeiExe, path, refSpec, excludePatterns));
		}

		internal static GitCommandResult<CodeLineStats> CountSnapshot(GitModule gitModule, [Null] string refSpec,
			[Null] JobMonitor monitor, Func<string, GitCommandResult<CodeLineStats>> scan)
		{
			if (monitor?.IsCanceled == true)
				return GitCommandResult<CodeLineStats>.Failure(new GitCommandError.Cancelled());
			if (string.IsNullOrEmpty(refSpec))
			{
				monitor?.Update(0, "Running tokei on workspace...");
				return scan(gitModule.Path);
			}

			// A checked-out commit is still a valid archive source. A dirty workspace
			// must never stand in for a branch, tag or SHA, even when it points to HEAD.
			monitor?.Update(0, "Exporting '" + refSpec + "' via git archive...");
			string tempDir = null;
			try
			{
				tempDir = Directory.CreateTempSubdirectory("fpt_").FullName;
				string zipFile = Path.Combine(tempDir, "export.zip");
				string snapshot = Path.Combine(tempDir, "snapshot");
				var archive = new GitRequest(gitModule)
					.Command("archive", "--format=zip", "-o", zipFile.Quotify(), "--", refSpec.Quotify())
					.Execute(monitor, silent: true);
				if (monitor?.IsCanceled == true)
					return GitCommandResult<CodeLineStats>.Failure(new GitCommandError.Cancelled());
				if (!archive.Success)
					return GitCommandResult<CodeLineStats>.Failure(archive.ToGitCommandError());

				// .NET 10 handles long paths, native directory separators and containment checks.
				ZipFile.ExtractToDirectory(zipFile, snapshot);
				if (monitor?.IsCanceled == true)
					return GitCommandResult<CodeLineStats>.Failure(new GitCommandError.Cancelled());
				monitor?.Update(0.5, "Running tokei on '" + refSpec + "'...");
				return scan(snapshot);
			}
			catch (Exception ex)
			{
				Log.Error("Failed to export code statistics snapshot", ex);
				return GitCommandResult<CodeLineStats>.Failure(ex);
			}
			finally
			{
				if (tempDir != null)
				{
					try { Directory.Delete(tempDir, recursive: true); }
					catch (Exception ex) { Log.Warn("Failed to clean temp tokei dir: " + tempDir, ex); }
				}
			}
		}

		/// <summary>spawn tokei.exe --output json，解析 JSON 返回。</summary>
		/// <param name="excludePatterns">透传 tokei -e 的 glob 排除模式；null/空则不追加 -e。</param>
		private GitCommandResult<CodeLineStats> RunTokei(string tokeiExe, string workingDir, [Null] string refSpec, [Null] IList<string> excludePatterns)
		{
			Process process = new Process();
			try
			{
				// 用 ArgumentList 逐个追加参数，避免手动拼接时 glob 里的空格/引号被 shell 解析出错。
				// .NET Core 3+ / .NET 10 支持 ProcessStartInfo.ArgumentList。
				process.StartInfo = new ProcessStartInfo
				{
					FileName = tokeiExe,
					WorkingDirectory = workingDir,
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					CreateNoWindow = true,
					StandardOutputEncoding = System.Text.Encoding.UTF8
				};
				process.StartInfo.ArgumentList.Add("--output");
				process.StartInfo.ArgumentList.Add("json");
				if (excludePatterns != null)
				{
					foreach (string raw in excludePatterns)
					{
						if (string.IsNullOrWhiteSpace(raw))
						{
							continue;
						}
						string pattern = raw.Trim();
						process.StartInfo.ArgumentList.Add("-e");
						process.StartInfo.ArgumentList.Add(pattern);
					}
				}
				using var use = RepositoryUse.TryEnter(workingDir) ?? throw new IOException("Repository is busy");
				process.Start();
				// Read both streams asynchronously so a blocked read cannot bypass the timeout.
				var stdoutTask = process.StandardOutput.ReadToEndAsync();
				var stderrTask = process.StandardError.ReadToEndAsync();
				if (!process.WaitForExit(TimeoutMs))
				{
					try { process.Kill(entireProcessTree: true); } catch { }
					return GitCommandResult<CodeLineStats>.Failure(new GitCommandError.GenericError("tokei timed out after " + (TimeoutMs / 1000) + "s"));
				}
				string stdout = stdoutTask.GetAwaiter().GetResult();
				string stderr = stderrTask.GetAwaiter().GetResult();
				if (process.ExitCode != 0)
				{
					Log.Warn("tokei exited with code " + process.ExitCode + ": " + stderr);
					// tokei 对空目录返回 0 但输出 {} 或无输出；非零退出通常是参数错误或仓库异常
					return GitCommandResult<CodeLineStats>.Failure(new GitCommandError.GenericError("tokei failed (exit " + process.ExitCode + "): " + stderr));
				}
				CodeLineStats stats = CodeLineStats.FromTokeiJson(refSpec, stdout);
				return GitCommandResult<CodeLineStats>.Success(stats);
			}
			catch (Exception ex)
			{
				Log.Error("Failed to run tokei", ex);
				return GitCommandResult<CodeLineStats>.Failure(ex);
			}
			finally
			{
				process?.Dispose();
			}
		}
	}
}
