using System;
using System.IO;
using System.Collections.Generic;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.UI.Dialogs;
using Xunit;
using static ForkPlus.Tests.TestRepoFactory;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class GitWorkflowTests
	{
		[Fact]
		public void Resolved_RejectsMarkers_AndLeavesUnrelatedChangesUnstaged()
		{
			HeadlessAppBootstrap.EnsureStarted();
			if (!GitWorkflowCommands.Supported) return;
			string root = CreateConflict();
			try
			{
				var module = new OpenGitRepositoryGitCommand().Execute(root).Result;
				var paths = new[] { "conflicted.txt" };
				File.WriteAllText(Path.Combine(root, "ordinary.txt"), "local\n");
				Assert.False(GitWorkflowCommands.StageResolved(module, paths, new JobMonitor()).Succeeded);
				Assert.NotEmpty(GitOutput(root, "ls-files -u"));
				File.WriteAllText(Path.Combine(root, "conflicted.txt"), "resolved\n");
				var result = GitWorkflowCommands.StageResolved(module, paths, new JobMonitor());
				Assert.True(result.Succeeded, result.Succeeded ? null : result.Error.FriendlyDescription);
				Assert.Empty(GitOutput(root, "ls-files -u"));
				Assert.Equal("conflicted.txt", GitOutput(root, "diff --cached --name-only").Trim());
				Assert.Contains("?? ordinary.txt", GitOutput(root, "status --short"));
			}
			finally { Cleanup(root); }
		}

		[Fact]
		public void DirectoriesAndReadOnlyPreview_HonorLinkedWorktrees()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = CreateWithWorktree();
			string parent = Path.GetDirectoryName(root);
			try
			{
				string linked = Path.Combine(parent, "parent-worktrees", "wt-one");
				var module = new OpenGitRepositoryGitCommand().Execute(linked).Result;
				var dirs = GitWorkflowCommands.WorktreeDirectories(module);
				Assert.Equal(Path.GetFullPath(module.CommonGitDir), dirs.Common);
				Assert.Equal(Path.GetFullPath(module.GitDir()), dirs.Private);
				Assert.NotEqual(dirs.Common, dirs.Private);
				if (!GitWorkflowCommands.Supported) return;
				GitOutput(root, "remote add origin ../upstream");
				GitOutput(root, "update-ref refs/remotes/origin/main main");
				GitOutput(root, "branch --set-upstream-to=origin/main feature/one");
				GitOutput(root, "branch --set-upstream-to=origin/main feature/two");
				string before = GitOutput(root, "show-ref");
				var preview = GitWorkflowCommands.MergedCandidates(module);
				Assert.True(preview.Succeeded);
				Assert.Contains("refs/heads/feature/two", preview.Result);
				Assert.DoesNotContain("refs/heads/feature/one", preview.Result);
				Assert.Equal(before, GitOutput(root, "show-ref"));
			}
			finally { Cleanup(parent); }
		}

		[Theory]
		[InlineData("original")]
		[InlineData("found")]
		public void BisectAutomaticReset_ReturnsToRequestedRevision(string mode)
		{
			HeadlessAppBootstrap.EnsureStarted();
			if (!GitWorkflowCommands.Supported) return;
			string root = CreateBasic();
			try
			{
				GitOutput(root, "restore a.txt");
				var module = new OpenGitRepositoryGitCommand().Execute(root).Result;
				string original = GitOutput(root, "rev-parse HEAD").Trim();
				string bad = GitOutput(root, "rev-parse HEAD~1").Trim();
				var start = new BisectGitCommand().Execute(module, BisectGitCommand.BisectCommand.Start, new JobMonitor(), mode);
				Assert.True(start.Succeeded);
				GitOutput(root, "bisect bad " + bad);
				GitOutput(root, "bisect good " + bad + "~1");
				Assert.Equal(mode == "found" ? bad : original, GitOutput(root, "rev-parse HEAD").Trim());
				Assert.False(File.Exists(Path.Combine(root, ".git", "BISECT_START")));
			}
			finally { Cleanup(root); }
		}

		[Fact]
		public void WorkflowPreviewDisplaysPaths()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var window = new GitWorkflowWindow("Worktree directories", "example",
					new Dictionary<string, string> { ["Git directory"] = "/test/中文 path/.git" });
				try
				{
					window.Show();
					Assert.True(UiClick.WaitFor(() => window.ItemsList.Items.Count == 1 && window.ItemsList.Bounds.Height > 0));
				}
				finally { window.Close(); }
			});
		}
	}
}
