using System;
using System.IO;
using System.Linq;
using System.Text;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class SelectedFileOperationTests : IDisposable
	{
		private readonly string _root;
		private readonly GitModule _repo;
		private const string Literal = "[ab].txt";

		public SelectedFileOperationTests()
		{
			HeadlessAppBootstrap.EnsureStarted();
			_root = TestRepoFactory.CreateBasic();
			_repo = new GitModule(_root, Path.Combine(_root, ".git"), null, null);
			File.WriteAllText(Path.Combine(_root, Literal), "before");
			Git("--literal-pathspecs add -- [ab].txt");
			Git("commit -qm fixture");
			File.WriteAllText(Path.Combine(_root, Literal), "after");
			File.WriteAllText(Path.Combine(_root, "a.txt"), "unrelated");
		}

		public void Dispose() => TestRepoFactory.Cleanup(_root);
		private string Git(string command) => TestRepoFactory.GitOutput(_root, command).Trim();
		private ChangedFile FileChange(string path) => new ChangedFile(path, StatusType.None, StatusType.Modified);
		private string Contents(string path) => File.ReadAllText(Path.Combine(_root, path));

		[Fact]
		public void RestoreOnlyChangesTheSelectedPathInIndexAndWorktree()
		{
			Git("add a.txt");
			var result = new ResetFilesAtRevisionGitCommand().Execute(_repo, new[] { FileChange(Literal) }, "HEAD", new JobMonitor());
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.Equal("before", Contents(Literal));
			Assert.Equal("unrelated", Contents("a.txt"));
			Assert.Equal("unrelated", Git("show :a.txt"));
		}

		[Fact]
		public void RestoreRemovesTrackedFilesAbsentFromTargetAndAcceptsSpaces()
		{
			Git("mv b.txt \"file with spaces\"");
			var files = new[] { FileChange("file with spaces"), FileChange("b.txt"), FileChange(Literal) };
			var result = new ResetFilesAtRevisionGitCommand().Execute(_repo, files, "HEAD~", new JobMonitor());
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.True(File.Exists(Path.Combine(_root, "b.txt")));
			Assert.False(File.Exists(Path.Combine(_root, "file with spaces")));
			Assert.False(File.Exists(Path.Combine(_root, Literal)));
			Assert.Equal("unrelated", Contents("a.txt"));
		}

		[Fact]
		public void RestoreHandlesLargeSelectionsAndLeadingDashes()
		{
			var paths = Enumerable.Range(0, 500).Select(i => $"-测试 {i:D4} {new string('x', 65)}.txt").ToArray();
			foreach (var file in paths)
				File.WriteAllText(Path.Combine(_root, file), "new");
			Git("add .");
			var result = new ResetFilesAtRevisionGitCommand().Execute(_repo, paths.Select(FileChange).ToArray(), "HEAD", new JobMonitor());
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.All(paths, file => Assert.False(File.Exists(Path.Combine(_root, file))));
			Assert.Equal("unrelated", Contents("a.txt"));
			Assert.Equal("after", Contents(Literal));
		}

		[Fact]
		public void GitRequestDrainsOutputWhileSendingLargeInput()
		{
			var input = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("a.txt\0", 32000)));
			var request = new GitRequest(_repo).Command("check-attr", "-z", "--stdin", "dummy").Stdin(input);
			var result = request.Execute(new JobMonitor(), appendOutput: false);
			Assert.True(result.Success, result.Stderr);
			Assert.Equal(32000, result.Stdout.Split("a.txt\0dummy\0", StringSplitOptions.None).Length - 1);
			var binary = request.ExecuteBinary();
			Assert.True(binary.Success, binary.Stderr);
			Assert.Equal(result.Stdout, Encoding.UTF8.GetString(binary.Stdout.ToArray()));
		}

		[Fact]
		public void PartialStashIsLiteralAndEmptySelectionDoesNothing()
		{
			var command = new SaveStashGitCommand();
			var result = command.Execute(_repo, "partial", new[] { FileChange(Literal) }, new JobMonitor());
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.Equal("before", Contents(Literal));
			Assert.Equal("unrelated", Contents("a.txt"));
			Assert.Equal(Literal, Git("stash show --name-only"));
			command.Execute(_repo, "empty", Array.Empty<ChangedFile>(), new JobMonitor());
			Assert.Equal("unrelated", Contents("a.txt"));
		}

		[Fact]
		public void PartialStashIncludesBothNamesOfARenameWithSpaces()
		{
			Git("mv b.txt \"old name.txt\"");
			Git("commit -qm setup");
			Git("mv \"old name.txt\" \"new name.txt\"");
			var rename = new ChangedFile("new name.txt", StatusType.Renamed, StatusType.None, "old name.txt");
			var result = new SaveStashGitCommand().Execute(_repo, "rename test", new[] { rename }, new JobMonitor());
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.True(File.Exists(Path.Combine(_root, "old name.txt")));
			Assert.False(File.Exists(Path.Combine(_root, "new name.txt")));
			Assert.Equal("unrelated", Contents("a.txt"));
			Assert.Equal("hello world", Git("show \"stash:new name.txt\""));
		}

		[Fact]
		public void CopyDoesNotUnstageItsIndependentlyModifiedSource()
		{
			Git("add a.txt");
			Git("--literal-pathspecs add -- [ab].txt");
			var copy = new ChangedFile(Literal, StatusType.Copied, StatusType.None, "a.txt");
			var result = new UnstageGitCommand().Execute(_repo, new[] { copy }, new JobMonitor());
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.Equal("a.txt", Git("diff --cached --name-only"));
		}

		[Fact]
		public void UntrackAndResolveDoNotModifySiblings()
		{
			var resolve = new ResolveMergeConflictGitCommand().Execute(_repo, FileChange(Literal), "resolved");
			Assert.True(resolve.Succeeded);
			Assert.Equal(Literal, Git("diff --cached --name-only"));
			var untrack = new UntrackFilesGitCommand().Execute(_repo, new[] { Literal }, new JobMonitor());
			Assert.True(untrack.Succeeded);
			Assert.Equal("a.txt", Git("ls-files a.txt"));
			Assert.Equal("", Git("--literal-pathspecs ls-files -- [ab].txt"));
		}

		[Fact]
		public void FailedUntrackDoesNotPretendToIgnoreAFile()
		{
			Git("add a.txt");
			File.WriteAllText(Path.Combine(_root, "a.txt"), "third version");
			var result = new IgnoreFilesGitCommand().Execute(_repo, "a.txt", new JobMonitor());
			Assert.False(result.Succeeded);
			Assert.False(File.Exists(Path.Combine(_root, ".gitignore")));
			Assert.Equal("unrelated", Git("show :a.txt"));
			Assert.Equal("third version", Contents("a.txt"));
		}

		[Fact]
		public void IgnoreUsesRawUnicodeNamesEvenWhenGitQuotesPaths()
		{
			const string name = "测试 文件.tmp";
			Git("config core.quotePath true");
			File.WriteAllText(Path.Combine(_root, name), "test");
			Git("add -- *.tmp");
			var matches = new GetFilesToIgnoreGitCommand().Execute(_repo, new[] { "*.tmp" }, false);
			Assert.Equal(name, Assert.Single(matches.Result));
			Assert.True(new IgnoreFilesGitCommand().Execute(_repo, "*.tmp", new JobMonitor()).Succeeded);
			Assert.Equal("", Git("ls-files -- *.tmp"));
			Assert.Equal("test", Contents(name));
		}
	}
}
