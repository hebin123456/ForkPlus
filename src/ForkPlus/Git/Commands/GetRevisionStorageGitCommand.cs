using System;
using System.Collections.Generic;
using ForkPlus.Biturbo;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;

namespace ForkPlus.Git.Commands
{
	public class GetRevisionStorageGitCommand
	{
		public GitCommandResult<RevisionStorage> Execute(GitModule gitModule, ReferenceStorage references, bool topoOrder, bool reflog, int skipPages, int minPagesCount, IReadOnlyList<Sha> requiredShas, long timestamp, CommitGraphCache commitGraphCache, JobMonitor monitor)
	{
		// 空仓库快速路径：刚 git init 完毕的仓库没有 commits，HEAD 是 symref 指向未创建的
		// refs/heads/master。此时 btTipsArray 要么为空，要么只含 Sha.Zero（unborn branch），
		// bt_get_commits 对这种 tips 的处理行为不确定（可能死循环或永久阻塞）。
		// 直接返回空 RevisionStorage 跳过原生调用，git status 仍能正常显示 untracked 文件。
		// v2.1.4 修订：RefreshRepositoryReferencesGitCommand 现在为空仓库构建含 unborn branch
		// 的 ReferenceStorage（refs=["refs/heads/master"], shas=[Sha.Zero]），所以 LocalBranches.Length
		// 可能是 1（unborn）或 0（HEAD 读取失败 fallback）。HeadSha 保持 null。这里两种情况都要放行。
		if (references.RemoteBranches.Length == 0
			&& references.Tags.Length == 0
			&& !references.HeadSha.HasValue
			&& references.LocalBranches.Length <= 1
			&& requiredShas.Count == 0)
		{
			return GitCommandResult<RevisionStorage>.Success(new RevisionStorage(new Sha[0], new Sha[0], new int[0], false, timestamp));
		}
		Benchmarker benchmarker = new Benchmarker("bt_get_commits");
			string path = gitModule.GitDir();
			List<BtOid> list = new List<BtOid>(references.LocalBranches.Length + references.RemoteBranches.Length + references.Tags.Length + 1);
			for (int i = references.LocalBranches.Start; i < references.LocalBranches.End; i++)
			{
				list.Add(references.Shas[i].ToBtOid());
			}
			for (int j = references.RemoteBranches.Start; j < references.RemoteBranches.End; j++)
			{
				if (!references.Refs[j].EndsWith("/HEAD"))
				{
					list.Add(references.Shas[j].ToBtOid());
				}
			}
			for (int k = references.Tags.Start; k < references.Tags.End; k++)
			{
				list.Add(references.Shas[k].ToBtOid());
			}
			Sha? headSha = references.HeadSha;
			if (headSha.HasValue)
			{
				Sha valueOrDefault = headSha.GetValueOrDefault();
				list.Add(valueOrDefault.ToBtOid());
			}
			if (reflog)
			{
				GitRequestResult gitRequestResult = new GitRequest(gitModule).Command("reflog", "--all", "--format=%H").ExecuteBt();
				if (!gitRequestResult.Success)
				{
					return GitCommandResult<RevisionStorage>.Failure(gitRequestResult.ToGitCommandError());
				}
				string[] array = gitRequestResult.Stdout.Split(Consts.Chars.NewLine, StringSplitOptions.RemoveEmptyEntries);
				for (int l = 0; l < array.Length; l++)
				{
					BtOid? btOid = Sha.Parse(array[l])?.ToBtOid();
					if (btOid.HasValue)
					{
						BtOid valueOrDefault2 = btOid.GetValueOrDefault();
						list.Add(valueOrDefault2);
					}
				}
			}
			BtOid[] btTipsArray = list.ToArray();
			BtOid[] btRequiredOids = requiredShas.Map((Sha x) => x.ToBtOid());
			BtCommitGraphCache commitGraphCacheHandle = commitGraphCache.Handle;
			bool dateOrder = !topoOrder;
			int revisionPageSize = 10000;
			_ = commitGraphCache.Handle;
			BtCancellationToken btCancellationToken = Bt.bt_new_cancellation_token();
			monitor.SetCancellationAction(delegate
			{
				Bt.bt_cancel_cancellation_token(ref btCancellationToken);
			});
			GitCommandResult<RevisionStorage> result = BtRequest.Run(() => default(BtCommitStorage), delegate(ref BtCommitStorage x)
			{
				return Bt.bt_get_commits(path, btTipsArray, btTipsArray.Length, dateOrder, revisionPageSize, skipPages, minPagesCount, btRequiredOids, btRequiredOids.Length, ref commitGraphCacheHandle, ref btCancellationToken, ref x);
			}, delegate(ref BtCommitStorage x)
			{
				return IntoRevisionStorage(ref x, timestamp);
			}, delegate(ref BtCommitStorage x)
			{
				Bt.bt_release_commit_storage(ref x);
			});
			monitor.SetCancellationAction(null);
			Bt.bt_release_cancellation_token(ref btCancellationToken);
			benchmarker.ReportElapsed();
			return result;
		}

		public GitCommandResult<RevisionStorage> FetchUntil(GitModule gitModule, RevisionStorage revisionStorage, ReferenceStorage references, bool topoOrder, bool reflog, Sha[] requiredShas, CommitGraphCache commitGraphCache, JobMonitor monitor)
		{
			if (!revisionStorage.HasMore)
			{
				return GitCommandResult<RevisionStorage>.Failure(new GitCommandError.Bug("fetch exhausted revisions"));
			}
			GitCommandResult<RevisionStorage> gitCommandResult = Execute(gitModule, references, topoOrder, reflog, revisionStorage.PageCount(), 1, requiredShas, revisionStorage.Timestamp, commitGraphCache, monitor);
			if (!gitCommandResult.Succeeded)
			{
				return gitCommandResult;
			}
			return revisionStorage.Extend(gitCommandResult.Result);
		}

		public GitCommandResult<RevisionStorage> FetchNextPage(GitModule gitModule, RevisionStorage revisionStorage, ReferenceStorage references, bool topoOrder, bool reflog, CommitGraphCache commitGraphCache, JobMonitor monitor)
		{
			if (!revisionStorage.HasMore)
			{
				return GitCommandResult<RevisionStorage>.Failure(new GitCommandError.Bug("fetch exhausted revisions"));
			}
			GitCommandResult<RevisionStorage> gitCommandResult = Execute(gitModule, references, topoOrder, reflog, revisionStorage.PageCount(), 1, new Sha[0], revisionStorage.Timestamp, commitGraphCache, monitor);
			if (!gitCommandResult.Succeeded)
			{
				return gitCommandResult;
			}
			return revisionStorage.Extend(gitCommandResult.Result);
		}

		public GitCommandResult<RevisionStorage> Execute(GitModule gitModule, Sha sha)
		{
			string path = gitModule.GitDir();
			BtOid btOid = sha.ToBtOid();
			long timestamp = DateTime.UtcNow.MillisecondsSince1970();
			using CommitGraphCache commitGraphCache = new CommitGraphCache(gitModule);
			BtCommitGraphCache btCommitGraphCache = commitGraphCache.Handle;
			return BtRequest.Run(() => default(BtCommitStorage), delegate(ref BtCommitStorage x)
			{
				return Bt.bt_get_commit_subgraph(path, ref btOid, ref btCommitGraphCache, ref x);
			}, delegate(ref BtCommitStorage x)
			{
				return IntoRevisionStorage(ref x, timestamp);
			}, delegate(ref BtCommitStorage x)
			{
				Bt.bt_release_commit_storage(ref x);
			});
		}

		public GitCommandResult<RevisionStorage> Execute(GitModule gitModule, CommitGraphCache commitGraphCache, Sha src, Sha dst)
		{
			string path = gitModule.GitDir();
			BtOid srcBtOid = src.ToBtOid();
			BtOid dstBtOid = dst.ToBtOid();
			BtCommitGraphCache btCommitGraphCache = commitGraphCache.Handle;
			long timestamp = DateTime.UtcNow.MillisecondsSince1970();
			return BtRequest.Run(() => default(BtCommitStorage), delegate(ref BtCommitStorage x)
			{
				return Bt.bt_get_commit_subgraph_2(path, ref srcBtOid, ref dstBtOid, ref btCommitGraphCache, ref x);
			}, delegate(ref BtCommitStorage x)
			{
				return IntoRevisionStorage(ref x, timestamp);
			}, delegate(ref BtCommitStorage x)
			{
				Bt.bt_release_commit_storage(ref x);
			});
		}

		// v4.0.6 改 internal：回归测试直测索引校验（native 返回异常索引时降级为命令
		// 失败而非 IndexOutOfRangeException 崩溃——见下方校验循环注释）。
		internal static GitCommandResult<RevisionStorage> IntoRevisionStorage(ref BtCommitStorage btCommitStorage, long timestamp)
		{
			var oids = btCommitStorage.oids.GetStructArray(btCommitStorage.oids_len, (BtOid btOid) => btOid.ToSha());
			var indexes = btCommitStorage.indexes.GetUInt32Array(btCommitStorage.indexes_len);
			// Each commit is followed by its parents up to the next commit.
			// Validate the complete layout before calculating array lengths or offsets.
			if (indexes.Length == 0 && oids.Length != 0)
				return GitCommandResult<RevisionStorage>.Failure(new GitCommandError.Bug("bt_get_commits returned oids without indexes"));
			for (int i = 0; i < indexes.Length; i++)
			{
				if (indexes[i] >= oids.Length)
					return GitCommandResult<RevisionStorage>.Failure(new GitCommandError.Bug($"bt_get_commits returned indexes[{i}]={indexes[i]} out of range for {oids.Length} oids"));
				if (i == 0 ? indexes[i] != 0 : indexes[i] <= indexes[i - 1])
					return GitCommandResult<RevisionStorage>.Failure(new GitCommandError.Bug($"bt_get_commits returned invalid commit boundary at indexes[{i}]={indexes[i]}"));
			}

			var shas = new Sha[indexes.Length];
			var parents = new Sha[oids.Length - indexes.Length];
			var offsets = new int[indexes.Length];
			for (int i = 0; i < indexes.Length; i++)
			{
				int start = (int)indexes[i];
				int end = i + 1 == indexes.Length ? oids.Length : (int)indexes[i + 1];
				shas[i] = oids[start];
				offsets[i] = start - i;
				int count = end - start - 1;
				if (count == 1) parents[offsets[i]] = oids[start + 1];
				else if (count > 1) Array.Copy(oids, start + 1, parents, offsets[i], count);
			}
			return GitCommandResult<RevisionStorage>.Success(new RevisionStorage(shas, parents, offsets, btCommitStorage.has_more != 0, timestamp));
		}
	}
}
