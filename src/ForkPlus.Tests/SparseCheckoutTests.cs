using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using Xunit;
using static ForkPlus.Tests.TestRepoFactory;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class SparseCheckoutTests
	{
		private const string Folder = "src/应用 A";
		private static string MakeRepo()
		{
			string path = CreateClean();
			foreach (var file in new[] { "src/base.cs", Folder + "/app.cs", "src/tools/tool.cs", "docs/notes.md" })
			{
				var full = Path.Combine(path, file);
				Directory.CreateDirectory(Path.GetDirectoryName(full));
				File.WriteAllText(full, file);
			}
			File.WriteAllText(Path.Combine(path, ".gitignore"), "*.bin\n");
			GitOutput(path, "add --all");
			GitOutput(path, "commit -qm layout");
			return path;
		}

		[Fact]
		public async Task Preview_StreamsLargeIndexAndLimitsSamples()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string repo = MakeRepo();
			try
			{
				var state = await SparseCheckout.ReadAsync(repo, default);
				string[] files = Enumerable.Range(0, 100000).Select(i =>
					i % 2 == 0 ? "docs/file " + i : Folder + "/app " + i).ToArray();
				var plan = await SparseCheckout.PreviewAsync(state with { Files = files }, [Folder], default);
				Assert.Equal(50000, plan.Kept);
				Assert.Equal(100, plan.Included.Length);
				Assert.Equal(100, plan.Excluded.Length);
				Assert.All(plan.Included, f => Assert.StartsWith(Folder + "/", f));
				Assert.All(plan.Excluded, f => Assert.StartsWith("docs/", f));
			}
			finally { Cleanup(repo); }
		}

		[Fact]
		public async Task ConePreview_GuardsLocalFilesAndRestores()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string repo = MakeRepo();
			try
			{
				var before = await SparseCheckout.ReadAsync(repo, default);
				Assert.False(before.Enabled);
				Assert.Null(before.Blocked);
				Assert.Contains("src", before.Directories);
				var preview = await SparseCheckout.PreviewAsync(before, [Folder], default);
				Assert.Equal(4, preview.Kept);
				Assert.Contains("src/base.cs", preview.Included);
				Assert.Contains("docs/notes.md", preview.Excluded);
				Assert.Contains("src/tools/tool.cs", preview.Excluded);
				Assert.False((await SparseCheckout.ReadAsync(repo, default)).Enabled);
				await Assert.ThrowsAsync<IOException>(() => SparseCheckout.PreviewAsync(before, ["../other"], default));
				await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
					SparseCheckout.PreviewAsync(before, [Folder], new CancellationToken(true)));

				string ignored = Path.Combine(repo, "docs", "cache.bin");
				File.WriteAllText(ignored, "local");
				var risk = await SparseCheckout.ApplyAsync(before, preview, default);
				Assert.Equal(SparseCheckout.Ignored, risk.Error);
				Assert.Equal("local", File.ReadAllText(ignored));
				File.Delete(ignored);
				string notes = Path.Combine(repo, "docs", "notes.md");
				File.WriteAllText(notes, "unsaved");
				Assert.Equal(SparseCheckout.Dirty, (await SparseCheckout.ApplyAsync(before, preview, default)).Error);
				Assert.Equal("unsaved", File.ReadAllText(notes));
				GitOutput(repo, "restore docs/notes.md");
				Assert.Null((await SparseCheckout.ApplyAsync(before, preview, default)).Error);
				var sparse = await SparseCheckout.ReadAsync(repo, default);
				Assert.True(sparse.Enabled);
				Assert.Equal(new[] { Folder }, sparse.Current);
				Assert.False(File.Exists(notes));
				Assert.True(File.Exists(Path.Combine(repo, "src/base.cs")));
				Assert.True(File.Exists(Path.Combine(repo, Folder, "app.cs")));
				Assert.Equal(SparseCheckout.Changed, (await SparseCheckout.ApplyAsync(before, preview, default)).Error);
				Assert.Null((await SparseCheckout.ApplyAsync(sparse, null, default)).Error);
				Assert.True(File.Exists(notes));
				Assert.Empty(GitOutput(repo, "status --porcelain"));
				Assert.False((await SparseCheckout.ReadAsync(repo, default)).Enabled);
				GitOutput(repo, "commit --allow-empty -qm moved");
				Assert.Equal(SparseCheckout.Changed, (await SparseCheckout.ApplyAsync(before, preview, default)).Error);
			}
			finally { Cleanup(repo); }
		}

		[Fact]
		public async Task LinkedTree_LeavesPrimaryUntouchedAndRejectsNonConeRules()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string repo = MakeRepo();
			try
			{
				GitOutput(repo, "worktree add -q -b linked linked");
				var work = Path.Combine(repo, "linked");
				var initial = await SparseCheckout.ReadAsync(work, default);
				var plan = await SparseCheckout.PreviewAsync(initial, ["docs"], default);
				Assert.Null((await SparseCheckout.ApplyAsync(initial, plan, default)).Error);
				Assert.False(File.Exists(Path.Combine(work, "src/base.cs")));
				Assert.True(File.Exists(Path.Combine(repo, "src/base.cs")));
				Assert.False((await SparseCheckout.ReadAsync(repo, default)).Enabled);
				GitOutput(work, "sparse-checkout set --no-cone /docs/");
				await Assert.ThrowsAsync<IOException>(() => SparseCheckout.ReadAsync(work, default));
			}
			finally { Cleanup(repo); }
		}

		[Fact]
		public void Picker_FilterKeepsSelectionAndCancelDoesNotWrite()
		{
			string repo = MakeRepo();
			try
			{
				HeadlessAppBootstrap.Run(() =>
				{
					var dialog = new SparseCheckoutWindow(repo);
					bool approve = false;
					int confirmations = 0;
					using var handler = Window.WindowOpenedEvent.AddClassHandler<GitWorkflowWindow>((w, _) =>
						Dispatcher.UIThread.Post(() => { confirmations++; w.Close(approve); }));
					dialog.Show();
					try
					{
						Assert.True(UiClick.WaitFor(() => dialog.Folders.ItemCount == 4), dialog.Notice.Text);
						CheckBox Box() => dialog.Folders.GetVisualDescendants().OfType<CheckBox>().Single(b => b.Tag as string == Folder);
						Assert.True(UiClick.WaitFor(() => dialog.Folders.GetVisualDescendants().OfType<CheckBox>().Count() == 4));
						Box().IsChecked = true;
						dialog.Search.Text = "docs";
						Assert.True(UiClick.WaitFor(() => dialog.Folders.ItemCount == 1));
						dialog.Search.Text = "";
						Assert.True(UiClick.WaitFor(() => dialog.Folders.ItemCount == 4));
						UiClick.Click(dialog.Review);
						Assert.True(UiClick.WaitFor(() => dialog.Apply.IsEnabled), dialog.Notice.Text);
						Assert.Equal(2, dialog.HiddenFiles.ItemCount);
						ScreenshotHelper.Snap(dialog, "preview", "sparse-checkout");
						UiClick.Click(dialog.Apply);
						Assert.Equal(1, confirmations);
						Assert.True(File.Exists(Path.Combine(repo, "docs/notes.md")));
						Box().IsChecked = false;
						Assert.False(dialog.Apply.IsEnabled);
						Box().IsChecked = true;
						UiClick.Click(dialog.Review);
						Assert.True(UiClick.WaitFor(() => dialog.Apply.IsEnabled));
						approve = true;
						UiClick.Click(dialog.Apply);
						Assert.True(UiClick.WaitFor(() => !dialog.IsVisible), dialog.Notice.Text);
						Assert.True(dialog.Modified);
						Assert.False(File.Exists(Path.Combine(repo, "docs/notes.md")));
					}
					finally { if (dialog.IsVisible) dialog.Close(); }
				});
			}
			finally { Cleanup(repo); }
		}
	}
}
