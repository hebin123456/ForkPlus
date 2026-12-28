using System;
using System.IO;
using System.IO.Compression;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	/// <summary>
	/// 把一次提交的完整文件树导出到目标目录（git archive --format=zip）。
	/// 供"用外部比对工具比较两个提交的完整文件树"功能使用。
	/// 与代码统计共用 .NET 的跨平台解压逻辑，保留目录层级并检查条目路径。
	/// </summary>
	public class ExportRevisionTreeGitCommand
	{
		public GitCommandResult<string> Execute(GitModule gitModule, Sha sha, string destinationDir, JobMonitor monitor)
		{
			Log.Info("Export revision tree of " + sha.ToAbbreviatedString() + " to " + destinationDir);
			try
			{
				Directory.CreateDirectory(destinationDir);
			}
			catch (Exception ex)
			{
				Log.Error("Failed to create directory at '" + destinationDir + "'", ex);
				return GitCommandResult<string>.Failure(ex);
			}
			string zipFile = Path.Combine(Path.GetDirectoryName(destinationDir), "tree_export_" + Guid.NewGuid().ToString("N") + ".zip");
			zipFile = Path.GetFullPath(zipFile);
			try
			{
				GitRequestResult archiveResult = new GitRequest(gitModule).Command("-c", "core.quotePath=false", "archive", "--format=zip", "-o", zipFile.Quotify(), sha.ToString()).Execute(monitor, silent: true);
				if (!archiveResult.Success || archiveResult.ExitCode != 0)
				{
					string stderr = archiveResult.Stderr ?? "";
					Log.Warn("git archive failed: " + stderr);
					return GitCommandResult<string>.Failure(archiveResult.ToGitCommandError());
				}
				if (monitor != null && monitor.IsCanceled)
				{
					return GitCommandResult<string>.Failure(new GitCommandError.GenericError("canceled"));
				}
				try
				{
					ZipFile.ExtractToDirectory(zipFile, destinationDir, overwriteFiles: true);
				}
				catch (Exception ex2)
				{
					Log.Error("zip extract failed", ex2);
					return GitCommandResult<string>.Failure(new GitCommandError.GenericError("zip extract failed: " + ex2.Message));
				}
				return GitCommandResult<string>.Success(destinationDir);
			}
			finally
			{
				try
				{
					if (File.Exists(zipFile))
					{
						File.Delete(zipFile);
					}
				}
				catch
				{
				}
			}
		}
	}
}
