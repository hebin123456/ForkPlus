using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Services;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class MessageDialogTests
	{
		[Fact]
		public void LongMessageScrollsToTheLastLineWithoutMovingTitleOrActions()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				string body = string.Join("\n", Enumerable.Range(1, 28).Select(i => $"src/Workspace{i:00}.axaml"));
				var dialog = new MessageBoxWindow("Workspace", body, "Continue", width: 460, showWarningIcon: true);
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();

					var title = UiClick.Find<ScrollViewer>(dialog, "MessageTitleScrollViewer");
					var viewport = UiClick.Find<ScrollViewer>(dialog, "MessageScrollViewer");
					var text = Assert.IsType<SelectableTextBlock>(viewport.Content);
					Assert.Equal(body, text.Text);
					Assert.True(viewport.Extent.Height > viewport.Viewport.Height);
					Assert.Null(UiClick.TryFind<Button>(dialog, "CommandPreviewCopyButton"));
					var footer = UiClick.Find<ForkPlusDialogFooter>(dialog);
					var titlePosition = title.TranslatePoint(default, dialog).Value;
					var submitPosition = footer.SubmitButton.TranslatePoint(default, dialog).Value;
					Assert.True(submitPosition.Y + footer.SubmitButton.Bounds.Height <= dialog.Bounds.Height);
					Assert.True(footer.CancelButton.IsVisible && footer.SubmitButton.IsDefault);

					viewport.Offset = new Vector(0, viewport.Extent.Height);
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();
					Assert.True(viewport.Offset.Y > 0);
					Assert.True(text.TranslatePoint(new Point(0, text.Bounds.Height), viewport).Value.Y <= viewport.Bounds.Height + 1);
					Assert.Equal(titlePosition, title.TranslatePoint(default, dialog).Value);
					Assert.Equal(submitPosition, footer.SubmitButton.TranslatePoint(default, dialog).Value);
					UiClick.Click(footer.CancelButton);
					Assert.False(dialog.IsVisible);
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}

		[Fact]
		public void ErrorCopyUsesTheDisplayedTextAndKeepsTheWindowOpen()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				const string output = "error: unable to merge\n    src/Workspace.cs\nAborting";
				var dialog = new ErrorWindow(output);
				HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(true);
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.True(dialog.MessageTextBox.IsReadOnly);
					Assert.Equal(output, dialog.MessageTextBox.Text);
					UiClick.Click(dialog.CopyErrorButton);
					Dispatcher.UIThread.RunJobs();
					Assert.Equal(output, ServiceLocator.Clipboard.GetText());
					Assert.Equal(E2eMainWindowHarness.Tr("Copied"), UiClick.ContentText(dialog.CopyErrorButton));
					Assert.True(dialog.IsVisible);
					Assert.False(dialog.FirstButton.IsVisible);
				}
				finally
				{
					dialog.Close();
					HeadlessAppBootstrap.SetErrorDialogWatchdogSuspended(false);
				}
			});
		}

		[Fact]
		public void SharedCommandDoesNotOptInToTrustAndLongTitlesRemainReachable()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var dialog = new RunSharedCustomCommandConfirmationWindow(string.Concat(Enumerable.Repeat("workspace/", 80)));
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					dialog.UpdateLayout();
					var title = UiClick.Find<ScrollViewer>(dialog, "MessageTitleScrollViewer");
					Assert.True(title.Extent.Height > title.Viewport.Height);
					Assert.False(dialog.TrustThisRepository);
					Assert.True(dialog.TrustThisRepositoryCheckBox.IsVisible);
					Assert.True(UiClick.Find<ForkPlusDialogFooter>(dialog).SubmitButton.IsEnabled);
				}
				finally { dialog.Close(); }
			});
		}

		[Fact]
		public void GitMmGuidanceKeepsTheWorkspaceDefaultAndRespectsSingleRepositoryChoice()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var pull = new MmSubrepoPullGuidanceWindow("/projects/atlas");
				var push = new MmSubrepoPushGuidanceWindow("/projects/atlas");
				try
				{
					pull.Show();
					push.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.True(pull.UseMmSync);
					Assert.True(push.UseMmUpload);
					pull.SinglePullRadioButton.IsChecked = true;
					push.SinglePushRadioButton.IsChecked = true;
					Dispatcher.UIThread.RunJobs();
					Assert.False(pull.UseMmSync);
					Assert.False(push.UseMmUpload);
				}
				finally
				{
					push.Close();
					pull.Close();
				}
			});
		}

		[Fact]
		public void DestructiveConfirmationsPreserveTheirCommandPreview()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var dialog = new DeleteSubmoduleWindow(null, new Submodule("lib/shared code", true));
				try
				{
					dialog.Show();
					Dispatcher.UIThread.RunJobs();
					var preview = UiClick.Find<TextBlock>(dialog, "CommandPreviewTextBlock");
					Assert.Contains("git submodule deinit", preview.Text);
					Assert.Contains("\"lib/shared code\"", preview.Text);
					Assert.True(UiClick.Find<Button>(dialog, "CommandPreviewCopyButton").IsVisible);
					UiClick.Click(UiClick.Find<ForkPlusDialogFooter>(dialog).CancelButton);
					Assert.False(dialog.IsVisible);
				}
				finally { if (dialog.IsVisible) dialog.Close(); }
			});
		}
	}
}
