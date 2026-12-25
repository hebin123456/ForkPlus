using System;

namespace ForkPlus.Git.Interaction
{
	public class GitRequestResult : ShellRequestResult
	{
		public string Stdout { get; }

		public GitRequestResult(int exitCode, string stdout, string stderr)
			: base(exitCode, stderr)
		{
			Stdout = stdout;
		}

		// git diff --numstat 的前两列是行数，二进制文件用 "-" 表示。
		internal (int added, int deleted) ParseNumStat()
		{
			int added = 0;
			int deleted = 0;
			foreach (ReadOnlySpan<char> line in Stdout.AsSpan().EnumerateLines())
			{
				int first = line.IndexOf('\t');
				if (first < 0)
				{
					continue;
				}
				ReadOnlySpan<char> rest = line[(first + 1)..];
				int second = rest.IndexOf('\t');
				if (int.TryParse(line[..first], out int fileAdded))
				{
					added += fileAdded;
				}
				if (int.TryParse(second < 0 ? rest : rest[..second], out int fileDeleted))
				{
					deleted += fileDeleted;
				}
			}
			return (added, deleted);
		}

		public override string FullReadableOutput()
		{
			if (!string.IsNullOrWhiteSpace(Stdout) && !string.IsNullOrWhiteSpace(base.Stderr))
			{
				return Stdout + "\n" + base.Stderr;
			}
			if (!string.IsNullOrWhiteSpace(Stdout))
			{
				return Stdout;
			}
			return base.FullReadableOutput();
		}
	}
}
