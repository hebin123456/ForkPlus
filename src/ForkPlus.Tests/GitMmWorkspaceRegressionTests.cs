using System;
using System.IO;
using System.Linq;
using ForkPlus.Git.Commands;
using ForkPlus.UI.UserControls;
using Newtonsoft.Json.Linq;
using Xunit;
using GitMmSettings = ForkPlus.Settings.ForkPlusSettings.GitMmSettings;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class GitMmWorkspaceRegressionTests
	{
		[Fact]
		public void FilteredTabReorderPreservesHiddenSlotsAndSelection()
		{
			string root = Path.GetFullPath("workspace");
			var workspace = new GitMmWorkspaceItem(root);
			var items = Enumerable.Range(0, 5).Select(i => new GitMmSubrepoItem(Path.Combine(root, $"repo{i}"), root, false)).ToArray();
			workspace.Subrepos = items.ToList();
			workspace.SelectedSubrepo = items[3];
			workspace.ReorderVisibleSubrepos(new[] { items[3], items[1] });
			Assert.Equal(new[] { items[0], items[3], items[2], items[1], items[4] }, workspace.Subrepos);
			Assert.Same(items[3], workspace.SelectedSubrepo);
		}

		[Fact]
		public void RestoresUploadLinksSavedAsWindowsPaths()
		{
			var obj = new JObject { ["UploadLinksByWorkspace"] = new JObject { ["ws"] = new JArray(@"https:\\example.com\Team\Review") } };
			Assert.Equal(new[] { "https://example.com/Team/Review" }, GitMmSettings.Coder.Decode(obj).GetUploadLinks("ws"));
		}

		[Fact]
		public void UploadUrlsRoundTripIncludingCaseSensitivePathsAndTrailingSlashes()
		{
			var urls = new[] { "https://example.com/Review/", "https://example.com/review/", "https://example.com/abc?key=AbC" };
			var obj = new JObject { ["UploadLinksByWorkspace"] = new JObject { ["ws"] = new JArray(urls) } };
			var settings = GitMmSettings.Coder.Decode(obj);
			var restored = GitMmSettings.Coder.Decode((JObject)GitMmSettings.Coder.Encode(settings));
			Assert.Equal(urls, restored.GetUploadLinks("ws"));
		}

		[Fact]
		public void HideAllRoundTripsSeparatelyFromUnfilteredWorkspace()
		{
			var obj = new JObject { ["VisibleSubrepos"] = new JObject { ["ws"] = new JArray() } };
			var settings = GitMmSettings.Coder.Decode(obj);
			var restored = GitMmSettings.Coder.Decode((JObject)GitMmSettings.Coder.Encode(settings));
			Assert.Null(restored.GetVisibleSubrepos("other"));
			Assert.Equal(Array.Empty<string>(), restored.GetVisibleSubrepos("ws"));
		}

		[Fact]
		public void RepositoryPreviewCountsRenameOnceAndExcludesUntrackedFiles()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = TestRepoFactory.CreateGitMmWorkspace();
			try
			{
				string repo = Path.Combine(root, "repoA");
				TestRepoFactory.GitOutput(repo, "mv a.txt renamed.txt");
				File.WriteAllText(Path.Combine(repo, "untracked.txt"), "new");
				var opened = new OpenGitRepositoryGitCommand().Execute(repo);
				Assert.True(opened.Succeeded);
				var result = new GetChangedFilesCountGitCommand().Execute(opened.Result);
				Assert.True(result.Succeeded);
				Assert.Equal(1, result.Result);
			}
			finally
			{
				TestRepoFactory.Cleanup(root);
			}
		}
	}
}
