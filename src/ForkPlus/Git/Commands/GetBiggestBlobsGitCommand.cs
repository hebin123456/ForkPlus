using System;
using System.Collections.Generic;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	// WS4 仓库健康仪表盘：仓库历史中最大的 N 个 blob（体积降序）。
	// 两条 git 命令组合，均不走 stdin（GitRequest 不写不关 stdin 时 git 会等 EOF 挂起）：
	//   1) cat-file --batch-all-objects [--unordered] --batch-check=%(objectname),%(objecttype),%(objectsize)
	//      枚举仓库全部对象（pack + loose，含不可达对象）。格式用逗号分隔——GitRequest 经
	//      ProcessStartInfo.Arguments 原样拼接参数串，含空格的参数会被拆成多个 argv。
	//      只保留 type=blob 的行，逐行解析时在内存里维护 Top-N 降序列表（插入排序，N≤10）。
	//   2) rev-list --objects --all 输出 "<sha> <path>" 行，只为 Top-N 的 sha 记录首个出现的
	//      路径（未被任何引用可达的 blob 拿不到路径，回退 abbreviated sha）。
	// 大仓性能考量：cat-file 的 stdout 随对象数线性增长（百万对象 ≈ 数十 MB 字符串），由
	// GitRequestResult 整体缓冲——解析阶段用 Span 逐行 + Top-N 小列表，额外内存
	// O(N)；--unordered 跳过 git 端的输出排序（结果本来就按体积重排）。
	public class GetBiggestBlobsGitCommand
	{
		public const int DefaultMaxCount = 10;

		public GitCommandResult<(string Path, long Size)[]> Execute(GitModule gitModule, int maxCount = DefaultMaxCount)
		{
			var blobs = ExecuteWithIds(gitModule, maxCount);
			return blobs.Succeeded
				? GitCommandResult<(string, long)[]>.Success(Array.ConvertAll(blobs.Result, b => (b.Path ?? b.Id[..10], b.Size)))
				: GitCommandResult<(string, long)[]>.Failure(blobs.Error);
		}

		internal GitCommandResult<(string Path, long Size, string Id)[]> ExecuteWithIds(GitModule gitModule, int maxCount)
		{
			if (maxCount <= 0)
			{
				maxCount = DefaultMaxCount;
			}
			GitRequestResult batchResult = new GitRequest(gitModule)
				.Command("cat-file", "--batch-all-objects", "--unordered", "--batch-check=%(objectname),%(objecttype),%(objectsize)")
				.Execute();
			if (!batchResult.Success)
			{
				return GitCommandResult<(string Path, long Size, string Id)[]>.Failure(batchResult.ToGitCommandError());
			}
			List<(string Sha, long Size)> biggest = ReadBiggestBlobs(batchResult.Stdout, maxCount);
			if (biggest.Count == 0)
			{
				return GitCommandResult<(string Path, long Size, string Id)[]>.Success(Array.Empty<(string, long, string)>());
			}
			Dictionary<string, string> pathsBySha = ReadPathsForShas(gitModule, biggest);
			var result = new (string, long, string)[biggest.Count];
			for (int i = 0; i < biggest.Count; i++)
			{
				var (sha, size) = biggest[i];
				result[i] = (pathsBySha[sha], size, sha);
			}
			return GitCommandResult<(string Path, long Size, string Id)[]>.Success(result);
		}

		/// <summary>流式解析 cat-file --batch-check 输出，维护 Top-N blob 降序列表。</summary>
		private static List<(string Sha, long Size)> ReadBiggestBlobs(string stdout, int maxCount)
		{
			List<(string Sha, long Size)> biggest = new List<(string, long)>(maxCount + 1);
			foreach (var line in stdout.AsSpan().EnumerateLines())
			{
				int split = line.IndexOf(",blob,", StringComparison.Ordinal);
				if (split <= 0 || !long.TryParse(line[(split + 6)..], out long size))
					continue;
				if (biggest.Count < maxCount || size > biggest[^1].Size)
					InsertSorted(biggest, (line[..split].ToString(), size), maxCount);
			}
			return biggest;
		}

		/// <summary>按体积降序插入，超出 maxCount 时丢弃尾部。N≤10，插入排序足够。</summary>
		private static void InsertSorted(List<(string Sha, long Size)> list, (string Sha, long Size) item, int maxCount)
		{
			int index = list.Count;
			for (int i = 0; i < list.Count; i++)
			{
				if (item.Size > list[i].Size)
				{
					index = i;
					break;
				}
			}
			if (index < maxCount)
			{
				list.Insert(index, item);
				if (list.Count > maxCount)
				{
					list.RemoveAt(list.Count - 1);
				}
			}
		}

		/// <summary>rev-list --objects --all 建立 sha→路径映射，只保留 Top-N 关心的 sha。</summary>
		private static Dictionary<string, string> ReadPathsForShas(GitModule gitModule, List<(string Sha, long Size)> biggest)
		{
			Dictionary<string, string> pathsBySha = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (var (sha, _) in biggest)
			{
				pathsBySha[sha] = null;
			}
			GitRequestResult revListResult = new GitRequest(gitModule).Command("-c", "core.quotePath=false", "rev-list", "--objects", "--all").Execute();
			if (!revListResult.Success)
			{
				return pathsBySha;
			}
			var lookup = pathsBySha.GetAlternateLookup<ReadOnlySpan<char>>();
			int remaining = pathsBySha.Count;
			foreach (var line in revListResult.Stdout.AsSpan().EnumerateLines())
			{
				int space = line.IndexOf(' ');
				if (space < 1 || space + 1 == line.Length) continue;
				var sha = line[..space];
				if (lookup.TryGetValue(sha, out string existing) && existing == null)
				{
					lookup[sha] = line[(space + 1)..].ToString();
					if (--remaining == 0) break;
				}
			}
			return pathsBySha;
		}
	}
}
