using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using Newtonsoft.Json.Linq;
using Xunit;
using static ForkPlus.Tests.TestRepoFactory;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class AttributionRecoveryTests
	{
		[Fact]
		public void MergeStats_UseAnAncestorBoundaryInsteadOfTruncatingTheSideBranch()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = CreateClean();
			try
			{
				GitOutput(root, "checkout -qb side");
				GitOutput(root, "commit --allow-empty -qm side-1");
				GitOutput(root, "commit --allow-empty -qm side-2");
				GitOutput(root, "checkout -q main");
				GitOutput(root, "commit --allow-empty -qm primary");
				string primary = GitOutput(root, "rev-parse HEAD").Trim();
				GitOutput(root, "merge --no-ff -qm merge side");
				var module = new OpenGitRepositoryGitCommand().Execute(root).Result;
				string range = StatisticsUserControl.ResolveAiRevSpec(module, 1);
				Assert.Equal(primary + ".." + GitOutput(root, "rev-parse HEAD").Trim(), range);
				Assert.Equal("3", GitOutput(root, "rev-list --count " + range).Trim());
			}
			finally { Cleanup(root); }
		}

		[Fact]
		public void GitMmSkipsNestedRepositoriesWhileCountingFilesAndTrackedSubmodules()
		{
			Assert.Equal((2, 0, false), GetChangedFilesCountGitCommand.SummarizeStatus("?? vendor/\0?? file.txt\0 M tracked\0"));
		}

		[Fact]
		public void TimeRange_FrozenTipAndUpdatedNotesUseSeparateCacheEntries()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string root = CreateBasic();
			try
			{
				var module = new OpenGitRepositoryGitCommand().Execute(root).Result;
				string head = GitOutput(root, "rev-parse HEAD").Trim();
				string range = StatisticsUserControl.ResolveAiRevSpec(module, 2);
				Assert.EndsWith(".." + head, range);
				Assert.Equal("2", GitOutput(root, "rev-list --count " + range).Trim());
				string old = StatisticsUserControl.ResolveAiRevSpec(module, -1);
				GitOutput(root, "commit -qam changed");
				Assert.NotEqual(old, StatisticsUserControl.ResolveAiRevSpec(module, -1));
				Assert.Null(GitAiResultCache.Snapshot(module, App.GitPath, range));
				GitOutput(root, "notes --ref=ai add -m first");
				string key = GitAiResultCache.Snapshot(module, App.GitPath, range);
				Assert.NotNull(key);
				GitOutput(root, "notes --ref=ai add -f -m second");
				Assert.NotEqual(key, GitAiResultCache.Snapshot(module, App.GitPath, range));
				Assert.Null(GitAiResultCache.Snapshot(module, App.GitPath, "HEAD"));
				GitAiResultCache.PutStats(root + "/Case", key, GitAiStats.Decode("{\"ai_additions\":2}"));
				Assert.Null(GitAiResultCache.GetStats(root + "/case", key));
				Assert.Throws<FormatException>(() => GitAiStats.Decode("{\"error\":\"oops\"}"));
			}
			finally { Cleanup(root); }
		}

		[Fact]
		public async Task Checkpoint_OptInAndOnlyAppliedPaths_NoConversationContent()
		{
			if (OperatingSystem.IsWindows()) return;
			HeadlessAppBootstrap.EnsureStarted();
			string root = CreateBasic();
			var settings = ForkPlusSettings.Default;
			var saved = (settings.GitAiInstancePath, settings.AiAttributionEnabled, settings.AiCheckpointReportingEnabled);
			try
			{
				var module = new OpenGitRepositoryGitCommand().Execute(root).Result;
				var cli = Path.Combine(root, "git-ai");
				var events = Path.Combine(root, "events");
				File.WriteAllText(cli, "#!/bin/sh\n[ \"$*\" = 'checkpoint agent-v1 --hook-input stdin' ] || exit 1\ncat >> events\necho >> events\n");
				File.SetUnixFileMode(cli, UnixFileMode.UserRead | UnixFileMode.UserExecute);
				settings.GitAiInstancePath = cli;
				settings.AiAttributionEnabled = true;
				settings.AiCheckpointReportingEnabled = false;
				string[] files = { "a.txt", "b.txt", "../outside", ".env", ".git/config", "secret.key" };
				Assert.Null(await GitAiCheckpointShellCommand.BeginAsync(module, "fixture", "session", files));
				Assert.False(File.Exists(events));
				settings.AiCheckpointReportingEnabled = true;
				var report = await GitAiCheckpointShellCommand.BeginAsync(module, "fixture", "session", files);
				Assert.NotNull(report);
				File.AppendAllText(Path.Combine(root, "a.txt"), "ai addition");
				Assert.True(await report(new[] { "a.txt", "unrelated.txt", ".env" }));
				var rows = File.ReadAllLines(events).Where(s => s.Length > 0).Select(JObject.Parse).ToArray();
				Assert.Equal(2, rows.Length);
				Assert.Equal("human", (string)rows[0]["type"]);
				Assert.Equal(new[] { "a.txt", "b.txt" }, rows[0]["will_edit_filepaths"].ToObject<string[]>());
				Assert.Equal("ai_agent", (string)rows[1]["type"]);
				Assert.Equal(new[] { "a.txt" }, rows[1]["edited_filepaths"].ToObject<string[]>());
				Assert.Empty((JArray)rows[1]["transcript"]["messages"]);
			}
			finally
			{
				(settings.GitAiInstancePath, settings.AiAttributionEnabled, settings.AiCheckpointReportingEnabled) = saved;
				Cleanup(root);
			}
		}
	}
}
