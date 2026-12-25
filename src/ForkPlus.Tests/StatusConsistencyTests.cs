using System;
using System.IO;
using System.Linq;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.Commands;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class StatusConsistencyTests : IDisposable
	{
		private readonly string _root;
		private readonly GitModule _repo;

		public StatusConsistencyTests()
		{
			HeadlessAppBootstrap.EnsureStarted();
			_root = TestRepoFactory.CreateBasic();
			_repo = new GitModule(_root, Path.Combine(_root, ".git"), null, null);
		}

		public void Dispose() => TestRepoFactory.Cleanup(_root);

		private void Git(string command) => TestRepoFactory.GitOutput(_root, command);

		private ChangedFilesCollection Read(params string[] paths)
		{
			var command = new GetChangedFilesGitCommand();
			var result = paths.Length == 0 ? command.Execute(_repo) : command.Execute(_repo, paths, null, false);
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			return result.Result;
		}

		[Fact]
		public void PartialReadKeepsIntentToAdd()
		{
			File.WriteAllText(Path.Combine(_root, "pending.txt"), "new");
			Git("add -N pending.txt");
			var pending = Assert.Single(Read("pending.txt").ChangedFiles);
			Assert.Equal(StatusType.Added, pending.WorkingDirectoryStatus);
			Assert.False(pending.Staged);
		}

		[Fact]
		public void WorkingTreeRenameKeepsBothNamesWithoutParsingSourceAsStatus()
		{
			Git("config status.renames true");
			Git("mv b.txt \" M source.txt\"");
			Git("commit -m source");
			File.Move(Path.Combine(_root, " M source.txt"), Path.Combine(_root, "dest.txt"));
			Git("add -N dest.txt");
			foreach (var result in new[] { Read(), Read("a.txt", " M source.txt", "dest.txt") })
			{
				Assert.Equal(2, result.FilesCount);
				Assert.Equal(2, result.ChangedFiles.Length);
				var rename = Assert.Single(result.ChangedFiles, x => x.Path == "dest.txt");
				Assert.Equal(" M source.txt", rename.OldPath);
				Assert.Equal(ChangeType.Renamed, rename.ChangeType);
				Assert.False(rename.Staged);
			}
			var file = Assert.Single(Read().ChangedFiles, f => f.Path == "dest.txt");
			Assert.True(new StageFileGitCommand().Execute(_repo, new[] { file }, new JobMonitor()).Succeeded);
			var staged = Assert.Single(Read().ChangedFiles, f => f.Staged);
			Assert.Equal(ChangeType.Renamed, staged.ChangeType);
			Assert.Equal(" M source.txt", staged.OldPath);
		}

		[Fact]
		public void ExactRefreshDoesNotMatchAnotherPathAsAGlob()
		{
			const string path = "[ab].txt";
			File.WriteAllText(Path.Combine(_root, path), "literal");
			Assert.Equal(path, Assert.Single(Read(path).ChangedFiles).Path);
		}

		[Fact]
		public void StageAndUnstageLiteralFileDoNotAffectMatchingSibling()
		{
			const string path = "[ab].txt";
			File.WriteAllText(Path.Combine(_root, path), "initial");
			Git("add -- \"[ab].txt\"");
			Git("commit -m initial");
			File.AppendAllText(Path.Combine(_root, "a.txt"), "sibling");
			File.AppendAllText(Path.Combine(_root, path), "literal");
			var file = Assert.Single(Read(path).ChangedFiles);
			Assert.True(new StageFileGitCommand().Execute(_repo, new[] { file }, new JobMonitor()).Succeeded);
			Assert.Equal(path, Assert.Single(Read().ChangedFiles, f => f.Staged).Path);
			Git("add a.txt");
			file = Assert.Single(Read(path).ChangedFiles);
			Assert.True(new UnstageGitCommand().Execute(_repo, new[] { file }, new JobMonitor()).Succeeded);
			Assert.Equal("a.txt", Assert.Single(Read().ChangedFiles, f => f.Staged).Path);
		}

		[Fact]
		public void TrackedOnlyRefreshReplacesStaleUntrackedEntry()
		{
			File.WriteAllText(Path.Combine(_root, "fresh.txt"), "new");
			File.WriteAllText(Path.Combine(_root, "other.txt"), "other");
			var old = Read();
			Git("add fresh.txt");
			var result = new GetRepositoryStatusGitCommand().Execute(_repo, null,
				new RepositoryStatus(new RepositoryState.OK(), old.FilesCount, old.ChangedFiles),
				false, false, SubDomain.ChangedFiles, new JobMonitor());
			Assert.True(result.Succeeded);
			Assert.True(Assert.Single(result.Result.ChangedFiles, f => f.Path == "fresh.txt").Staged);
			Assert.False(Assert.Single(result.Result.ChangedFiles, f => f.Path == "other.txt").Tracked);
		}

		[Fact]
		public void ScopedRefreshRetainsUnrelatedFilesAndCountsBothSidesOnce()
		{
			var old = Read();
			File.AppendAllText(Path.Combine(_root, "b.txt"), "staged\n");
			Git("add b.txt");
			File.AppendAllText(Path.Combine(_root, "b.txt"), "more\n");
			var result = new RefreshFileStatusCommand().Execute(_repo, RepositoryData.Empty,
				new RepositoryStatus(new RepositoryState.OK(), old.FilesCount, old.ChangedFiles),
				new[] { "b.txt", "b.txt" }, false, new JobMonitor());
			Assert.True(result.Succeeded);
			Assert.Equal(2, result.Result.FilesCount);
			Assert.Equal(new[] { "a.txt", "b.txt", "b.txt" }, result.Result.ChangedFiles.Select(f => f.Path));
			Assert.Equal(new[] { false, false, true }, result.Result.ChangedFiles.Select(f => f.Staged));
		}
	}
}
