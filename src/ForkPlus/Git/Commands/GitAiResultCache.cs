using System;
using System.Collections.Generic;

namespace ForkPlus.Git.Commands
{
	/// <summary>
	/// git-ai 查询结果的进程内 LRU 缓存。
	/// <para>
	/// 每次 git-ai 调用都要 spawn 进程（首次还要冷启动 daemon），秒级耗时；
	/// 而同一提交的行级归属、同一区间的统计结果是 immutable 的，缓存命中可做到零开销。
	/// 这直接消除两类重复开销：
	/// </para>
	/// <list type="bullet">
	/// <item>同一提交反复打开 Blame 不再重复跑 git-ai diff</item>
	/// <item>每次打开统计页 / 切回同一区间不再重复跑 git-ai stats</item>
	/// </list>
	/// <para>
	/// 失败结果一律不缓存——可能是 daemon 冷启动等瞬时原因，值得下次重试；
	/// 归属信息以 notes 版本隔离，未初始化 notes 时直接查询，
	/// 避免在没用 git-ai 的仓库上每次都白跑一遍。
	/// </para>
	/// </summary>
	internal static class GitAiResultCache
	{
		/// <summary>每张缓存表的最大条目数。归属/统计对象都不大，64 条足够覆盖常用的浏览回溯。</summary>
		private const int MaxEntries = 64;

		private static readonly object Lock = new object();

		private static readonly LinkedList<Entry> DiffEntries = new LinkedList<Entry>();

		private static readonly LinkedList<Entry> StatsEntries = new LinkedList<Entry>();

		private sealed class Entry
		{
			public string Key;

			public object Value;
		}

		/// <summary>取缓存的 git-ai diff 归属。未命中返回 null。</summary>
		[Null]
		public static GitAiDiffAttribution GetDiffAttribution(string repoPath, string sha)
		{
			return (GitAiDiffAttribution)Get(DiffEntries, BuildKey(repoPath, sha));
		}

		/// <summary>缓存 git-ai diff 归属（含空结果）。</summary>
		public static void PutDiffAttribution(string repoPath, string sha, GitAiDiffAttribution value)
		{
			if (value != null)
			{
				Put(DiffEntries, BuildKey(repoPath, sha), value);
			}
		}

		/// <summary>取缓存的 git-ai 统计。未命中返回 null。</summary>
		[Null]
		public static GitAiStats GetStats(string repoPath, string revSpec)
		{
			return (GitAiStats)Get(StatsEntries, BuildKey(repoPath, revSpec));
		}

		/// <summary>缓存 git-ai 统计。</summary>
		public static void PutStats(string repoPath, string revSpec, GitAiStats value)
		{
			if (value != null)
			{
				Put(StatsEntries, BuildKey(repoPath, revSpec), value);
			}
		}

		[Null]
		private static object Get(LinkedList<Entry> entries, string key)
		{
			lock (Lock)
			{
				for (LinkedListNode<Entry> node = entries.First; node != null; node = node.Next)
				{
					if (string.Equals(node.Value.Key, key, StringComparison.Ordinal))
					{
						// 命中后移到队首（LRU）
						if (node != entries.First)
						{
							entries.Remove(node);
							entries.AddFirst(node);
						}
						return node.Value.Value;
					}
				}
			}
			return null;
		}

		private static void Put(LinkedList<Entry> entries, string key, object value)
		{
			lock (Lock)
			{
				for (LinkedListNode<Entry> node = entries.First; node != null; node = node.Next)
				{
					if (string.Equals(node.Value.Key, key, StringComparison.Ordinal))
					{
						node.Value.Value = value;
						if (node != entries.First)
						{
							entries.Remove(node);
							entries.AddFirst(node);
						}
						return;
					}
				}
				entries.AddFirst(new Entry
				{
					Key = key,
					Value = value
				});
				while (entries.Count > MaxEntries)
				{
					entries.RemoveLast();
				}
			}
		}

		// Resolve the notes tip before consulting either cache. Notes can arrive
		// after a commit, including on another linked working tree.
		internal static string Snapshot(GitModule module, string executable, string target)
		{
			if (target == null || !System.Text.RegularExpressions.Regex.IsMatch(target,
				@"\A(?:[0-9a-f]{40}|[0-9a-f]{64})(?:\.\.(?:[0-9a-f]{40}|[0-9a-f]{64}))?\z"))
				return null;
			try
			{
				var notes = new Interaction.GitRequest(module)
					.Command("rev-parse", "--verify", "--quiet", "refs/notes/ai").Execute(silent: true);
				if (!notes.Success || string.IsNullOrWhiteSpace(notes.Stdout)) return null;
				var file = new System.IO.FileInfo(executable);
				return string.Join("\0", target, notes.Stdout.Trim(), file.FullName, file.LastWriteTimeUtc.Ticks.ToString());
			}
			catch (Exception ex)
			{
				Log.Warn("Cannot identify git-ai cache version: " + ex.Message);
				return null;
			}
		}

		private static string BuildKey(string repoPath, string id)
		{
			// Case folding is unsafe on case-sensitive volumes, including opt-in
			// Windows directories. An extra miss is preferable to mixing repositories.
			return (repoPath ?? "") + "\0" + (id ?? "");
		}
	}
}
