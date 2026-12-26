// Copy to src/ForkPlus.Tests/ for a local run, then remove the copy.
// Set MEASURE642 to an absolute output file. See docs/performance-6.4.2.md.
using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class WorkspaceBench642
	{
		private void Sample(string name, Action action)
		{
			action();
			var times = new double[15];
			var bytes = new long[times.Length];
			for (int i = 0; i < times.Length; i++)
			{
				long before = GC.GetAllocatedBytesForCurrentThread();
				var t = Stopwatch.GetTimestamp();
				action();
				times[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
				bytes[i] = GC.GetAllocatedBytesForCurrentThread() - before;
			}
			Array.Sort(times); Array.Sort(bytes);
			File.AppendAllText(Environment.GetEnvironmentVariable("MEASURE642"), $"{name}: p50 {times[7]:F2} ms, median {bytes[7]} bytes\n");
		}

		[Fact]
		public void OpenWorkspace()
		{
			var output = Environment.GetEnvironmentVariable("MEASURE642");
			if (string.IsNullOrEmpty(output)) return;
			var source = TestRepoFactory.CreateBasic();
			try
			{
				var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
				foreach (int count in new[] { 10, 100, 500 })
				{
					string root = Directory.CreateTempSubdirectory().FullName;
					try
					{
						Directory.CreateDirectory(Path.Combine(root, ".mm"));
						for (int i = 0; i < count; i++)
							foreach (string file in files)
							{
								var target = Path.Combine(root, $"repo{i:D4}", Path.GetRelativePath(source, file));
								Directory.CreateDirectory(Path.GetDirectoryName(target));
								File.Copy(file, target);
							}
						HeadlessAppBootstrap.Run(() =>
						{
							var window = E2eMainWindowHarness.CreateWindow();
							try
							{
								var watch = Stopwatch.StartNew();
								Assert.True(window.TabManager.OpenRepository(root));
								var mm = window.TabManager.ActiveGitMmUserControl;
								Assert.True(UiClick.WaitFor(() => mm.SubreposTabControl.Items.Count == count, 60000));
								var items = mm.SubreposTabControl.Items.Cast<TabItem>().Select(x => (GitMmSubrepoItem)x.Tag).ToArray();
								long tabs = watch.ElapsedMilliseconds;
								Assert.True(UiClick.WaitFor(() => items.Any(x => x.RuntimeStateUpdatedAtUtc.HasValue), 60000));
								long first = watch.ElapsedMilliseconds;
								Assert.True(UiClick.WaitFor(() => items.All(x => x.RuntimeStateUpdatedAtUtc.HasValue), 90000));
								File.AppendAllText(output, $"MM open {count}: tabs {tabs} ms, first {first} ms, all {watch.ElapsedMilliseconds} ms\n");
							}
							finally
							{
								E2eMainWindowHarness.CloseRepositoryTab(window, root);
								Assert.All(HeadlessAppBootstrap.TakeCapturedErrorDialogs(), text => Assert.Contains("git-mm", text));
							}
						});
					}
					finally { TestRepoFactory.Cleanup(root); }
				}
			}
			finally { TestRepoFactory.Cleanup(source); }
		}

		[Fact]
		public void Measure()
		{
			if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MEASURE642"))) return;
			var root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				Directory.CreateDirectory(Path.Combine(root, ".mm"));
				int previous = 0;
				foreach (int count in new[] { 10, 100, 500 })
				{
					for (int i = previous; i < count; i++)
					{
						string repo = Path.Combine(root, $"repo{i:D4}");
						Directory.CreateDirectory(Path.Combine(repo, ".git"));
						for (int j = 0; j < 12; j++)
							Directory.CreateDirectory(Path.Combine(repo,"src", $"component{j}", "lib"));
					}
					previous = count;
					Sample($"MM {count}", () => Assert.Equal(count, GitMmUserControl.CountSubrepos(root)));
				}
				HeadlessAppBootstrap.Run(() =>
				{
					var tasks = new ChangeTasks();
					var groups = Enumerable.Range(0, 20).Select(i => tasks.Create($"Feature {i}")).ToArray();
					var changes = Enumerable.Range(0,10000).Select(i =>
					{
						string path = $"src/Package{i%100:D2}/Class{i:D5}.cs";
						if (i % 4 != 0) tasks.Move(path, groups[i%20]);
						return new ChangedFile(path, default, default, ChangeType.Modified, false, oldPath:null);
					}).ToArray();
					var dialog = new ChangeTasksWindow(tasks, changes, null, Array.Empty<string>());
					try
					{
						dialog.Show();
						Dispatcher.UIThread.RunJobs();
						Sample("search 10k x 6", () =>
						{
							foreach (string s in new[]{"Class0","Class00","Class001","Class0012","Class00123",""})
							{
								dialog.Search.Text = s;
								Dispatcher.UIThread.RunJobs();
							}
							Assert.Equal(10000, dialog.Files.ItemCount);
						});
						Sample("burst 10k x 6 + clear", () =>
						{
							foreach (string s in new[]{"F","Fe","Fea","Feat","Featu","Feature 1",""}) dialog.Search.Text = s;
							Dispatcher.UIThread.RunJobs();
							Assert.Equal(10000, dialog.Files.ItemCount);
						});
					}
					finally {dialog.Close();}
				});
			}
			finally {TestRepoFactory.Cleanup(root);}
		}
	}
}
