using System;
using System.Collections.Generic;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	public class GetFileHistoryGitCommand
	{
		public GitCommandResult<RevisionWithFiles[]> Execute(GitModule gitModule, Submodule[] submodules, string filePath, Sha? parentSha)
		{
			GitCommand gitCommand = new GitCommand("-c", "core.quotePath=false", "--literal-pathspecs", "log", "--no-show-signature", "--name-status", "--follow", "--pretty=format:" + RevisionParser.Format);
			if (parentSha.HasValue)
			{
				gitCommand.Add(parentSha.Value.ToString());
			}
			gitCommand.Add("--");
			gitCommand.Add(filePath.Quotify());
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(gitCommand).Execute();
			if (!gitRequestResult.Success)
			{
				return GitCommandResult<RevisionWithFiles[]>.Failure(new GitCommandError.GitError(gitRequestResult.Stderr));
			}
			if (string.IsNullOrWhiteSpace(gitRequestResult.Stdout))
			{
				return GitCommandResult<RevisionWithFiles[]>.Success(Array.Empty<RevisionWithFiles>());
			}
			// Windows 上 git 输出使用 \r\n 行尾，需统一为 \n，否则 Sha.TryParse 会因行尾残留 \r
			// 而失败（40 字符 sha 变成 41 字符），导致 "Cannot parse revision" 错误。
			string[] array = gitRequestResult.Stdout.Replace("\r\n", "\n").Split(Consts.Chars.NewLine);
			List<RevisionWithFiles> list = new List<RevisionWithFiles>(array.Length / 6);
			for (int i = 0; i < array.Length; i++)
			{
				RevisionWithFiles revisionWithFiles = RevisionParser.ParseRevisionWithFiles(array, submodules, ref i);
				if (revisionWithFiles == null)
				{
					return GitCommandResult<RevisionWithFiles[]>.Failure(new GitCommandError.ParseError("Cannot parse revision"));
				}
				list.Add(revisionWithFiles);
			}
			return GitCommandResult<RevisionWithFiles[]>.Success(list.ToArray());
		}

		public GitCommandResult<(RevisionWithFiles[], string[])> Execute(GitModule gitModule, string filePath, Range lineRange, Sha? sha)
		{
			return ExecuteAtRevision(gitModule, filePath, lineRange, sha?.ToString());
		}

		internal GitCommandResult<(RevisionWithFiles[], string[])> ExecuteAtRevision(GitModule gitModule, string filePath, Range lineRange, string revisionSpec)
		{
			// Line numbers are one-based and inclusive. A selection without committed
			// lines has no valid -L argument, including a new file starting at @@ -0,0.
			if (lineRange.Start < 1 || lineRange.End < lineRange.Start)
			{
				return EmptyLineHistory();
			}
			// -L 语法为 start,end:file。GitRequest 以参数数组传给子进程（不经 shell），
			// 参数内的引号会被 git 当作路径的一部分（"There is no path \"a.txt\" in the commit"），
			// 因此这里直接传原始路径，含空格的路径由参数数组天然保留为一个参数。
			string file = filePath ?? "";
			GitCommand gitCommand = new GitCommand("-c", "core.quotepath=false", "log", "--no-show-signature", "--pretty=format:--ForkRevisionHeaderStart--%n" + RevisionParser.Format + "%n--ForkRevisionHeaderEnd--", "-L", $"{lineRange.Start},{lineRange.End}:{file}");
			if (!string.IsNullOrEmpty(revisionSpec))
			{
				// Old sides can refer to the first parent. Do not silently use HEAD for SHA~1.
				string basis = revisionSpec.EndsWith("~1", StringComparison.Ordinal) ? revisionSpec[..^2] : revisionSpec;
				if (basis != "HEAD" && (basis.Length != 40 || !Sha.TryParse(basis, out _)))
				{
					return GitCommandResult<(RevisionWithFiles[], string[])>.Failure(new GitCommandError.ParseError("Invalid history revision"));
				}
				gitCommand.Add(revisionSpec);
			}
			GitRequestResult gitRequestResult = new GitRequest(gitModule).Command(gitCommand).ExecuteBt();
			if (!gitRequestResult.Success)
			{
				// A file may have been deleted, moved or shortened since the diff was
				// displayed. Only classify these specific Git diagnostics as an empty result.
				foreach (string message in gitRequestResult.Stderr.Split('\n'))
				{
					if ((message.StartsWith("fatal: There is no path ", StringComparison.Ordinal) &&
						message.TrimEnd().EndsWith(" in the commit", StringComparison.Ordinal)) ||
						(message.StartsWith("fatal: file ", StringComparison.Ordinal) && message.Contains(" has only ", StringComparison.Ordinal)))
					{
						return EmptyLineHistory();
					}
				}
				return GitCommandResult<(RevisionWithFiles[], string[])>.Failure(gitRequestResult.ToGitCommandError());
			}
			// Windows 上 git 输出使用 \r\n 行尾，需统一为 \n，否则 IndexOf 查找标记
			// （如 "--ForkRevisionHeaderStart--\n"）会失败，导致解析不出任何 revision。
			string stdout = gitRequestResult.Stdout.Replace("\r\n", "\n");
			List<RevisionWithFiles> list = new List<RevisionWithFiles>(4);
			List<string> list2 = new List<string>(4);
			int num = stdout.IndexOf("--ForkRevisionHeaderStart--\n", StringComparison.Ordinal);
			num = ((num != -1) ? (num + "--ForkRevisionHeaderStart--\n".Length) : stdout.Length);
			while (num < stdout.Length)
			{
				int num2 = stdout.IndexOf("--ForkRevisionHeaderEnd--\n", num, StringComparison.Ordinal);
				if (num2 == -1)
				{
					break;
				}
				string text = stdout.Substring(num, num2 - num);
				string[] lines = text.Split('\n');
				int i = 0;
				Revision revision = RevisionParser.ParseRevision(lines, ref i);
				if (revision == null)
				{
					return GitCommandResult<(RevisionWithFiles[], string[])>.Failure(new ParseException("Failed to parse revision in '" + text + "'"));
				}
				RevisionWithFiles item = new RevisionWithFiles(revision, new ChangedFile[0]);
				int num3 = num2 + "--ForkRevisionHeaderEnd--\n".Length;
				int num4 = stdout.IndexOf("\n--ForkRevisionHeaderStart--\n", num3, StringComparison.Ordinal);
				if (num4 != -1)
				{
					list.Add(item);
					list2.Add(stdout.Substring(num3, num4 - num3));
					num = num4 + "\n--ForkRevisionHeaderStart--\n".Length;
				}
				else
				{
					list.Add(item);
					list2.Add(stdout.Substring(num3));
					num = stdout.Length;
				}
			}
			return GitCommandResult<(RevisionWithFiles[], string[])>.Success((list.ToArray(), list2.ToArray()));
		}

		private static GitCommandResult<(RevisionWithFiles[], string[])> EmptyLineHistory()
			=> GitCommandResult<(RevisionWithFiles[], string[])>.Success((Array.Empty<RevisionWithFiles>(), Array.Empty<string>()));
	}
}
