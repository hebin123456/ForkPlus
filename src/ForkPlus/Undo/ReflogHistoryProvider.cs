using System;
using System.Linq;
using System.Collections.Generic;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Undo
{
	/// <summary>Read Git's per-worktree HEAD log independently of the session undo stack.</summary>
	public class ReflogHistoryProvider
	{
		public const int DefaultMaxCount = 200;

		public List<ReflogEntry> ReadHeadReflog(GitModule module, int maxCount = DefaultMaxCount)
		{
			var read = Read(module, maxCount);
			return read.Succeeded ? read.Result : [];
		}

		internal GitCommandResult<List<ReflogEntry>> Read(GitModule module, int maxCount, int skip = 0)
		{
			List<ReflogEntry> entries = [];
			if (module == null || maxCount <= 0 || skip < 0) return GitCommandResult<List<ReflogEntry>>.Success(entries);
			try
			{
				// %ci belongs to the commit. %gD with --date=unix dates the actual HEAD movement.
				var git = new GitRequest(module);
				var result = git.Command("reflog", "show", "--date=unix", "--no-color",
					"--format=%H%x00%gs%x00%s%x00%gD", $"--skip={skip}", $"--max-count={maxCount}", "HEAD", "--").Execute(silent: true);
				if (!result.Success)
				{
					// A repository before its first commit has no HEAD log yet.
					var head = git.Command("rev-parse", "-q", "--verify", "HEAD").Execute(silent: true);
					if (head.ExitCode != 1 || !git.Command("symbolic-ref", "-q", "HEAD").Execute(silent: true).Success)
						return GitCommandResult<List<ReflogEntry>>.Failure(result.ToGitCommandError());
				}
				else
				{
					var lines = result.Stdout.Split('\n');
					for (int i = 0; i < lines.Length; i++)
						if (ParseLine(lines[i].TrimEnd('\r'), skip + i) is { } entry) entries.Add(entry);
				}
				return GitCommandResult<List<ReflogEntry>>.Success(entries);
			}
			catch (Exception ex) { return GitCommandResult<List<ReflogEntry>>.Failure(ex); }
		}

		// Keep a one-event lookahead. A changed page boundary must never silently splice two histories.
		internal static bool SameEvent(ReflogEntry left, ReflogEntry right) =>
			left != null && right != null && left.Index == right.Index && left.Sha == right.Sha &&
			left.TimestampUtc == right.TimestampUtc && left.ReflogSubject == right.ReflogSubject;

		/// <summary>解析单行 reflog 输出。失败返回 null。internal 供单元测试直接调用。</summary>
		internal static ReflogEntry ParseLine(string line, int index)
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				return null;
			}
			string[] parts = line.Split('\0');
			if (parts.Length < 1 || !ReflogEntry.ValidSha(parts[0]))
			{
				return null;
			}
			ReflogEntry entry = new ReflogEntry
			{
				Sha = parts[0],
				ReflogSubject = parts.Length > 1 ? parts[1] : "",
				CommitSubject = parts.Length > 2 ? parts[2] : "",
				Index = index
			};
			// v3.4.0：解析 %ci（committer date iso，形如 "2026-07-19 10:00:00 +0800"）
			if (parts.Length > 3 && !string.IsNullOrWhiteSpace(parts[3]))
			{
				var selector = parts[3];
				int start = selector.LastIndexOf("@{", StringComparison.Ordinal);
				if (start >= 0 && selector.EndsWith('}') && long.TryParse(selector[(start + 2)..^1], out long seconds))
				{
					if (seconds is >= -62135596800 and <= 253402300799)
						entry.TimestampUtc = DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
				}
				else entry.TimestampUtc = ParseIsoDate(selector);
			}
			return entry;
		}

		/// <summary>
		/// 解析 git %ci 输出（形如 "2026-07-19 10:00:00 +0800"）为 UTC DateTime。
		/// 失败返回 null。
		/// </summary>
		private static DateTime? ParseIsoDate(string s)
		{
			try
			{
				// DateTime.Parse 支持 "yyyy-MM-dd HH:mm:ss zz" 格式
				DateTime local = DateTime.Parse(s, null, System.Globalization.DateTimeStyles.AssumeLocal);
				return local.ToUniversalTime();
			}
			catch
			{
				return null;
			}
		}
	}

	/// <summary>reflog 单条记录。</summary>
	public sealed class ReflogEntry
	{
		/// <summary>commit sha（40 字符）。</summary>
		public string Sha { get; set; }

		internal static bool ValidSha(string sha) => sha?.Length == 40 && sha.All(char.IsAsciiHexDigit);

		/// <summary>reflog subject，例如 "commit: fix: bug" / "reset: moving to HEAD~1" / "checkout: moving from main to feature/x"。</summary>
		public string ReflogSubject { get; set; }

		/// <summary>commit 自身的 subject（first line）。checkout/reset 类操作可能为空。</summary>
		public string CommitSubject { get; set; }

		/// <summary>reflog 索引（HEAD@{N}）。0 = 最近一次。</summary>
		public int Index { get; set; }

		/// <summary>v3.4.0：reflog 记录时间（UTC）。可能为 null（解析失败或老格式）。</summary>
		public DateTime? TimestampUtc { get; set; }
	}
}
