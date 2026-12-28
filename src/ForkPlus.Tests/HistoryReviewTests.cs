using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ForkPlus.Git;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using Xunit;
using static ForkPlus.Tests.TestRepoFactory;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class HistoryReviewTests
	{
		[Fact]
		public void RevisionDetails_OpensResolutionForTwoParentsOnly()
		{
			string repo = CreateConflict();
			try
			{
				File.WriteAllText(Path.Combine(repo, "conflicted.txt"), "resolved\n");
				GitOutput(repo, "add conflicted.txt");
				GitOutput(repo, "commit -qm reviewed");
				var merge = Sha.Parse(GitOutput(repo, "rev-parse HEAD").Trim()).Value;
				var parent = Sha.Parse(GitOutput(repo, "rev-parse HEAD^").Trim()).Value;
				HeadlessAppBootstrap.Run(() =>
				{
					var control = E2eMainWindowHarness.OpenRepository(repo, out var window);
					HistoryReviewWindow opened = null;
					using var handler = Window.WindowOpenedEvent.AddClassHandler<HistoryReviewWindow>((review, _) => opened = review);
					try
					{
						var details = control.Content.RevisionDetails;
						details.ShowRevisionDetails(new RevisionDiffTarget.Revision(merge));
						Assert.True(UiClick.WaitFor(() => details.ResolutionButton.IsVisible));
						UiClick.Click(details.ResolutionButton);
						Assert.True(UiClick.WaitFor(() => opened?.CopyButton.IsEnabled == true));
						opened.Close();
						opened = null;
						details.ShowRevisionDetails(new RevisionDiffTarget.Revision(parent));
						Assert.True(UiClick.WaitFor(() => details.FullRevisionDetails?.RevisionDetails?.Sha == parent));
						Assert.False(details.ResolutionButton.IsVisible);
					}
					finally
					{
						opened?.Close();
						E2eMainWindowHarness.CloseRepositoryTab(window, repo);
					}
				});
			}
			finally { Cleanup(repo); }
		}

		[Fact]
		public async Task MergeAndPatches_AreReadOnlyAndValidateRanges()
		{
			HeadlessAppBootstrap.EnsureStarted();
			string repo = CreateConflict();
			try
			{
				File.WriteAllText(Path.Combine(repo, "conflicted.txt"), "reviewed\n");
				GitOutput(repo, "add conflicted.txt");
				GitOutput(repo, "commit -qm reviewed");
				string Id(string rev) => GitOutput(repo, "rev-parse " + rev).Trim();
				string head = Id("HEAD"), oldTip = Id("HEAD^1"), newTip = Id("HEAD^2");
				var common = await HistoryReview.CommonBase(repo, oldTip, newTip, default);
				Assert.Equal(Id("HEAD~2"), common);
				Assert.Null(await HistoryReview.Resolution(repo, oldTip, default));
				var diff = await HistoryReview.Resolution(repo, head, default);
				Assert.Contains("+reviewed", diff);
				Assert.Contains("-<<<<<<<", diff);
				var series = await HistoryReview.Compare(repo, common, oldTip, common, newTip, default);
				Assert.Null(series.Error);
				Assert.Contains("ours change", series.Output);
				Assert.Contains("theirs change", series.Output);
				var invalid = await HistoryReview.Compare(repo, "--help", "HEAD", common, newTip, default);
				Assert.Equal(HistoryReview.InvalidRange, invalid.Error);
				Assert.Equal(HistoryReview.InvalidRange, (await HistoryReview.Compare(repo, oldTip, oldTip, common, newTip, default)).Error);
				await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
					HistoryReview.Resolution(repo, head, new CancellationToken(true)));
				HeadlessAppBootstrap.Run(() =>
				{
					foreach (bool compare in new[] { false, true })
					{
						var dialog = compare ? new HistoryReviewWindow(repo, oldTip, newTip) : new HistoryReviewWindow(repo, head);
						dialog.Show();
						try
						{
							Assert.True(UiClick.WaitFor(() => dialog.CopyButton.IsEnabled), dialog.Notice.Text);
							Assert.Equal(compare, dialog.Ranges.IsVisible);
							Assert.True(dialog.Lines.ItemCount > 0);
							ScreenshotHelper.Snap(dialog, compare ? "patches" : "resolution", "history-review");
							if (compare)
							{
								Assert.Equal(common, dialog.NewBase.Text);
								dialog.NewBase.Text = "--invalid";
								Assert.False(dialog.CopyButton.IsEnabled);
								UiClick.Click(dialog.Compare);
								Assert.True(UiClick.WaitFor(() => dialog.Ranges.IsEnabled));
								Assert.Equal(0, dialog.Lines.ItemCount);
							}
						}
						finally { dialog.Close(); }
					}
				});
				Assert.Equal(head, Id("HEAD"));
				Assert.Empty(GitOutput(repo, "status --porcelain"));
			}
			finally { Cleanup(repo); }
		}
	}
}
