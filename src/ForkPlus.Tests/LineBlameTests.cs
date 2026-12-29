using System;
using System.IO;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Controls.Editor.Diff.LineBlame;
using Xunit;

namespace ForkPlus.Tests
{
	public class LineBlameTests
	{
		[Fact]
		public void WorkingTreeInfo_CarriesStagedAndUntrackedFlags()
		{
			LineBlameInfo staged = LineBlameInfo.WorkingTree(isStaged: true, isUntracked: false, oldRevisionSpec: null);
			Assert.Equal(LineBlameMode.WorkingTree, staged.Mode);
			Assert.True(staged.IsStaged);
			Assert.False(staged.IsUntracked);
			Assert.Null(staged.NewRevisionSpec);

			LineBlameInfo untracked = LineBlameInfo.WorkingTree(isStaged: false, isUntracked: true, oldRevisionSpec: "HEAD~1");
			Assert.True(untracked.IsUntracked);
			Assert.Equal("HEAD~1", untracked.OldRevisionSpec);

			LineBlameInfo revision = LineBlameInfo.Revision("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb");
			Assert.Equal(LineBlameMode.Revision, revision.Mode);
			Assert.Equal("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", revision.NewRevisionSpec);
			Assert.Equal("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", revision.OldRevisionSpec);
		}

		[Fact]
		public void OldRevisionSpec_FallsBackToParentOrHead()
		{
			string repo = TestRepoFactory.CreateClean();
			try
			{
				GitModule module = new GitModule(repo, Path.Combine(repo, ".git"), null, null);
				LineBlameInfo revision = LineBlameInfo.Revision("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", null);
				LineBlameContext context = new LineBlameContext(module, null, "a.txt", null, revision);
				Assert.Equal("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa~1", context.GetOldRevisionSpec());

				LineBlameInfo worktree = LineBlameInfo.WorkingTree(isStaged: false, isUntracked: false, oldRevisionSpec: null);
				LineBlameContext worktreeContext = new LineBlameContext(module, null, "a.txt", null, worktree);
				Assert.Equal("HEAD", worktreeContext.GetOldRevisionSpec());
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		[Fact]
		public void TryFindChunk_LocatesContainingLineWithBinarySearch()
		{
			GetBlameGitCommand.BlameChunk chunk1 = CreateChunk(1, 3, Sha.Zero);
			GetBlameGitCommand.BlameChunk chunk2 = CreateChunk(4, 2, ParseSha("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"));
			GetBlameGitCommand.BlameChunk[] chunks = new[] { chunk1, chunk2 };

			Assert.True(LineBlameContext.TryFindChunk(chunks, 2, out GetBlameGitCommand.BlameChunk found));
			Assert.Equal(1, found.LineNumber);
			Assert.True(LineBlameContext.TryFindChunk(chunks, 4, out found));
			Assert.Equal(4, found.LineNumber);
			Assert.False(LineBlameContext.TryFindChunk(chunks, 6, out _));
			Assert.False(LineBlameContext.TryFindChunk(null, 1, out _));
			Assert.False(LineBlameContext.TryFindChunk(new GetBlameGitCommand.BlameChunk[0], 1, out _));
		}

		[Fact]
		public void Blame_WorktreeShowsUncommittedLines_HeadDoesNot()
		{
			string repo = TestRepoFactory.CreateWorkingDir();
			try
			{
				GitModule module = new GitModule(repo, Path.Combine(repo, ".git"), null, null);

				GitCommandResult<GetBlameGitCommand.BlameChunk[]> headResult =
					new GetBlameGitCommand().Execute(module, "a.txt", "HEAD");
				Assert.True(headResult.Succeeded, headResult.Error?.ToString());
				Assert.True(LineBlameContext.TryFindChunk(headResult.Result, 1, out GetBlameGitCommand.BlameChunk headLine));
				Assert.Equal("Test", headLine.Revision.Author.Name);
				Assert.Equal(3, headLine.LineCount);

				GitCommandResult<GetBlameGitCommand.BlameChunk[]> worktreeResult =
					new GetBlameGitCommand().Execute(module, "a.txt", null);
				Assert.True(worktreeResult.Succeeded, worktreeResult.Error?.ToString());
				Assert.True(LineBlameContext.TryFindChunk(worktreeResult.Result, 5, out GetBlameGitCommand.BlameChunk uncommittedLine), "工作区追加行应能找到 blame 块");
				Assert.Equal(Sha.Zero, uncommittedLine.Revision.Sha);
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		[Fact]
		public void LineHistory_ReturnsCommitForLine()
		{
			string repo = TestRepoFactory.CreateWorkingDir();
			try
			{
				GitModule module = new GitModule(repo, Path.Combine(repo, ".git"), null, null);
				GitCommandResult<(RevisionWithFiles[], string[])> result =
					new GetFileHistoryGitCommand().Execute(module, "a.txt", new Range(1, 1), null);
				Assert.True(result.Succeeded, result.Error?.ToString());
				Assert.NotEmpty(result.Result.Item1);
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		[Fact]
		public void MissingLineHistory_IsEmptyButInvalidRevisionsAreErrors()
		{
			string repo = TestRepoFactory.CreateWorkingDir();
			try
			{
				var module = new GitModule(repo, Path.Combine(repo, ".git"), null, null);
				var query = new GetFileHistoryGitCommand();
				const string path = "publish/win-x64/Docs/gitmm.ja.md";
				Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(repo, path)));
				File.WriteAllText(Path.Combine(repo, path), "new file");
				foreach (var item in new[] { (path, new Range(42, 56)), ("a.txt", new Range(5, 5)), ("a.txt", Range.Zero) })
				{
					var history = query.Execute(module, item.Item1, item.Item2, null);
					Assert.True(history.Succeeded, history.Error?.ToString());
					Assert.Empty(history.Result.Item1);
					Assert.Empty(history.Result.Item2);
				}
				var file = query.Execute(module, Array.Empty<Submodule>(), path, null);
				Assert.True(file.Succeeded, file.Error?.ToString());
				Assert.Empty(file.Result);
				Assert.False(query.Execute(module, "a.txt", new Range(1, 1), Sha.Zero).Succeeded);
				Assert.False(query.ExecuteAtRevision(module, "a.txt", new Range(1, 1), "--all").Succeeded);
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		[Fact]
		public void HistoryBeforeRenameOrDelete_UsesParentAndOriginalPath()
		{
			string repo = TestRepoFactory.CreateClean();
			try
			{
				const string oldPath = "original [1].txt";
				File.WriteAllText(Path.Combine(repo, oldPath), "first\nsecond\n");
				TestRepoFactory.GitOutput(repo, "add -- .");
				TestRepoFactory.GitOutput(repo, "commit -m original");
				string original = TestRepoFactory.GitOutput(repo, "rev-parse HEAD").Trim();
				TestRepoFactory.GitOutput(repo, "mv \"original [1].txt\" new.txt");
				TestRepoFactory.GitOutput(repo, "commit -m renamed");
				string renamed = TestRepoFactory.GitOutput(repo, "rev-parse HEAD").Trim();
				TestRepoFactory.GitOutput(repo, "rm new.txt");
				TestRepoFactory.GitOutput(repo, "commit -m deleted");
				var module = new GitModule(repo, Path.Combine(repo, ".git"), null, null);
				var query = new GetFileHistoryGitCommand();
				var history = query.ExecuteAtRevision(module, oldPath, new Range(2, 2), renamed + "~1");
				Assert.True(history.Succeeded, history.Error?.ToString());
				Assert.Equal(original, Assert.Single(history.Result.Item1).Sha.ToString());
				Assert.Contains("second", Assert.Single(history.Result.Item2));
				var deleted = query.ExecuteAtRevision(module, "new.txt", new Range(1, 1), "HEAD~1");
				Assert.True(deleted.Succeeded, deleted.Error?.ToString());
				Assert.NotEmpty(deleted.Result.Item1);
				var file = query.Execute(module, Array.Empty<Submodule>(), oldPath, ParseSha(original));
				Assert.True(file.Succeeded, file.Error?.ToString());
				Assert.Equal(original, Assert.Single(file.Result).Sha.ToString());
			}
			finally
			{
				TestRepoFactory.Cleanup(repo);
			}
		}

		private static GetBlameGitCommand.BlameChunk CreateChunk(int lineNumber, int lineCount, Sha sha)
		{
			Revision revision = new Revision(sha, new RevisionHeader(new UserIdentity("Test", "test@example.com"), DateTime.Now, "subject", hasBody: false));
			return new GetBlameGitCommand.BlameChunk(lineNumber, lineCount, revision);
		}

		private static Sha ParseSha(string value)
		{
			Assert.True(Sha.TryParse(value, out Sha sha));
			return sha;
		}
	}
}
