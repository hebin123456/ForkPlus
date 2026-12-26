using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using Xunit;
using Result = ForkPlus.Git.Commands.MergeBranchTestGitCommand.TestResult;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class MergePreviewTests
	{
		[Theory]
		[InlineData("binary", true)]
		[InlineData("modify-delete", true)]
		[InlineData("rename-rename", true)]
		[InlineData("file-directory", true)]
		[InlineData("text", true)]
		[InlineData("add-add", true)]
		[InlineData("marker", false)]
		[InlineData("clean", false)]
		public async Task MatchesActualMergeWithoutTouchingWorktree(string scenario, bool conflict)
		{
			string root = TestRepoFactory.CreateClean();
			string Git(string args) => TestRepoFactory.GitOutput(root, args).Trim();
			void Write(string name, string data) => File.WriteAllText(Path.Combine(root, name), data);
			void Commit(string name) { Git("add -A"); Git("commit -qm " + name); }
			void Edit(bool ours)
			{
				string side = ours ? "ours" : "theirs";
				switch (scenario)
				{
					case "binary": Write("image.bin", "\0" + side); break;
					case "modify-delete":
						if (ours) Git("rm a.txt");
						else Write("a.txt", side);
						break;
					case "rename-rename": Git("mv a.txt " + side); break;
					case "file-directory":
						if (ours) Write("node", side);
						else { Directory.CreateDirectory(Path.Combine(root, "node")); Write("node/item", side); }
						break;
					case "text": Write("a.txt", side); break;
					case "add-add": Write("same file.txt", side); break;
					case "marker": Write(side, "<<<<<<< example\n"); break;
					default: Write(side, side); break;
				}
				Commit(side);
			}
			try
			{
				Write("image.bin", "\0base");
				Commit("base");
				Git("branch topic");
				Edit(true);
				string destination = Git("rev-parse HEAD");
				Git("switch -q topic");
				Edit(false);
				string source = Git("rev-parse HEAD");
				Git("switch -q main");
				var preview = await MergeBranchTestGitCommand.PreviewAsync(root, source, destination, default);
				Assert.Equal(conflict ? Result.Conflict : Result.Success, preview.Result);
				if (conflict) Assert.NotEmpty(preview.Paths);
				if (scenario == "add-add") Assert.Equal("same file.txt", Assert.Single(preview.Paths));
				Assert.Empty(Git("status --porcelain"));
				Assert.Equal(destination, Git("rev-parse HEAD"));
				string output = TestRepoFactory.GitOutputOrNull(root, "merge --no-ff --no-commit topic");
				Assert.Equal(conflict, output == null);
				Assert.Equal(conflict, Git("ls-files -u").Length > 0);
			}
			finally { TestRepoFactory.Cleanup(root); }
		}

		[Fact]
		public async Task MissingCommitAndStaleTipsNeverYieldClean()
		{
			string path = TestRepoFactory.CreateClean();
			try
			{
				var sha = Sha.Parse(TestRepoFactory.GitOutput(path, "rev-parse HEAD").Trim()).Value;
				var origin = new LocalBranch(sha, "refs/heads/main", "main", true, null, DateTime.Now);
				Assert.True(await MergeBranchTestGitCommand.StillCurrentAsync(path, origin, origin, default));
				TestRepoFactory.GitOutput(path, "commit --allow-empty -qm moved");
				Assert.False(await MergeBranchTestGitCommand.StillCurrentAsync(path, origin, origin, default));
				Assert.Equal(Result.Unknown, (await MergeBranchTestGitCommand.PreviewAsync(path,
					new string('1', 40), sha.ToString(), default)).Result);
				await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
					MergeBranchTestGitCommand.PreviewAsync(path, sha.ToString(), sha.ToString(), new CancellationToken(true)));
			}
			finally { TestRepoFactory.Cleanup(path); }
		}
	}
}
