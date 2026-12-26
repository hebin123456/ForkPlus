using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ForkPlus.Biturbo;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class RevisionOrderTests
	{
		[Fact]
		public void ChangingSortOrderWithUnchangedRefsReordersTheCachedGraph()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string repo = TestRepoFactory.CreateEmpty();
			var settings = ForkPlusSettings.Default;
			var original = settings.RevisionSortOrder;
			try
			{
				string tree = TestRepoFactory.GitOutput(repo, "write-tree").Trim();
				string Commit(int time, params string[] parents)
				{
					var info = new ProcessStartInfo("git", $"commit-tree {tree} -m c{time}" + string.Concat(parents.Select(p => " -p " + p)))
					{
						WorkingDirectory = repo,
						UseShellExecute = false,
						RedirectStandardOutput = true,
						RedirectStandardError = true
					};
					info.Environment["GIT_COMMITTER_DATE"] = $"@{1700000000 + time} +0000";
					info.Environment["GIT_AUTHOR_DATE"] = $"@{1700000000 - time} +0000";
					using var process = Process.Start(info);
					string id = process.StandardOutput.ReadToEnd().Trim();
					string error = process.StandardError.ReadToEnd();
					process.WaitForExit();
					Assert.True(process.ExitCode == 0, error);
					return id;
				}

				string root = Commit(1);
				string left = Commit(4, Commit(2, root));
				string right = Commit(5, Commit(3, root));
				string merge = Commit(6, left, right);
				string abandoned = Commit(7, root);
				TestRepoFactory.GitOutput(repo, $"update-ref --create-reflog HEAD {abandoned}");
				TestRepoFactory.GitOutput(repo, $"update-ref HEAD {merge}");
				string[] expected = TestRepoFactory.GitOutput(repo, "log --date-order --format=%H HEAD")
					.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

				var module = new GitModule(repo, Path.Combine(repo, ".git"), null, null);
				using var cache = new CommitGraphCache(module);
				RepositoryData previous = null;
				string[] Read(RevisionSortOrder order, bool reflog = false)
				{
					settings.RevisionSortOrder = order;
					var result = new RefreshRepositoryDataGitCommand().Execute(module, reflog, previous,
						Array.Empty<Sha>(), previous == null ? SubDomain.All : SubDomain.DefaultRefresh, new JobMonitor(), cache);
					Assert.True(result.Succeeded);
					previous = result.Result;
					Assert.Equal(order, previous.SortOrder);
					Assert.Equal(reflog, previous.Reflog);
					var storage = previous.RevisionStorage;
					return Enumerable.Range(0, storage.Count).Select(i => storage.GetSha(i).ToString()).ToArray();
				}

				string[] topo = Read(RevisionSortOrder.Topo);
				Assert.False(expected.SequenceEqual(topo));
				Assert.Equal(expected, Read(RevisionSortOrder.Date));
				var dates = previous.RevisionStorage;
				Assert.Equal(expected, Read(RevisionSortOrder.Date));
				Assert.Same(dates, previous.RevisionStorage);
				Assert.Equal(topo, Read(RevisionSortOrder.Topo));
				Assert.Contains(abandoned, Read(RevisionSortOrder.Topo, reflog: true));
				Assert.Equal(topo, Read(RevisionSortOrder.Topo));
			}
			finally
			{
				settings.RevisionSortOrder = original;
				TestRepoFactory.Cleanup(repo);
			}
		}
	}
}
